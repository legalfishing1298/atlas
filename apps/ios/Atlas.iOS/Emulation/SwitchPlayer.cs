using System.Runtime.InteropServices;
using CoreAnimation;
using CoreGraphics;
using Foundation;
using Metal;
using UIKit;

namespace Atlas.iOS.Emulation;

/// <summary>
/// MeloNX's Ryujinx engine (GPL-3.0), built by apps/ios/ryujinx/build.sh and bundled as RyujinxLibrary.framework with
/// MoltenVK beside it. It needs JIT, which only a debugger such as StikDebug can grant on iPhone. The engine keeps its
/// keys, firmware and saves in the app's Documents folder (its own choice on iOS).
/// </summary>
public static unsafe class Ryujinx
{
    private const string File = "RyujinxLibrary.framework/RyujinxLibrary";
    private static nint library;
    private static bool initialised;

    public static string? Binary
    {
        get
        {
            var folder = NSBundle.MainBundle.PrivateFrameworksPath;
            var path = folder is null ? null : Path.Combine(folder, File);
            return path is not null && System.IO.File.Exists(path) ? path : null;
        }
    }
    public static bool Available => Binary is not null;
    /// <summary>The engine's own data folder: Documents on iOS (AppDataManager).</summary>
    public static string Home => System.Environment.GetFolderPath(System.Environment.SpecialFolder.MyDocuments);
    public static string KeysFolder => Path.Combine(Home, "system");

    private static nint Export(string name)
    {
        if (library == 0) library = NativeLibrary.Load(Binary ?? throw new InvalidOperationException("This Atlas build has no Switch engine."));
        return NativeLibrary.GetExport(library, name);
    }

    [DllImport("libc")] private static extern int setenv(string name, string value, int overwrite);
    [DllImport("libc")] private static extern int csops(int pid, uint ops, ulong* flags, nuint size);
    [DllImport("libc")] private static extern int getpid();
    private static nint moltenVK;

    /// <summary>
    /// Once per launch: the settings MeloNX sets before the engine starts (MeloNXApp.swift initEnvironmentVariables), then
    /// the engine sets up its folders. The engine reads its environment once, when it first runs. On iOS 27 every A13 or
    /// later chip has TXM, so JIT memory comes through BreakpointJIT and the debugger (StikDebug) rather than mmap.
    /// </summary>
    public static void Initialise()
    {
        if (initialised) return;
        if (OperatingSystem.IsIOSVersionAtLeast(26))
        {
            setenv("HAS_TXM", UIKit.UIDevice.CurrentDevice.CheckSystemVersion(27, 0) || Txm ? "1" : "0", 1);
            setenv("DUAL_MAPPED_JIT", "1", 1);
        }
        setenv("MVK_CONFIG_MAX_ACTIVE_METAL_COMMAND_BUFFERS_PER_QUEUE", "128", 1);
        if (Metal.MTLDevice.SystemDefault?.ArgumentBuffersSupport == Metal.MTLArgumentBuffersTier.Two)
            setenv("MVK_CONFIG_USE_METAL_ARGUMENT_BUFFERS", "0", 1);
        StartSdl();
        // The engine asks for libMoltenVK.dylib by name; loading it from its full path first means it is already there.
        if (moltenVK == 0 && LibretroVulkan.Library is { } vk) moltenVK = NativeLibrary.Load(vk);
        ((delegate* unmanaged<void>)Export("initialize"))();
        initialised = true;
    }

    /// <summary>
    /// SDL3 on iOS starts only after the app says its main is ready (MeloNXApp.swift init): ready, iOS event pump, audio
    /// session for playback, then events and audio. The engine's own SDL_Init fails without this.
    /// </summary>
    private static void StartSdl()
    {
        var folder = NSBundle.MainBundle.PrivateFrameworksPath;
        var path = folder is null ? null : Path.Combine(folder, "SDL3.framework", "SDL3");
        if (path is null || !System.IO.File.Exists(path)) throw new InvalidOperationException("This Atlas build has no SDL3.");
        var sdl = NativeLibrary.Load(path);
        ((delegate* unmanaged<void>)NativeLibrary.GetExport(sdl, "SDL_SetMainReady"))();
        ((delegate* unmanaged<byte, void>)NativeLibrary.GetExport(sdl, "SDL_SetiOSEventPump"))(1);
        var session = AVFoundation.AVAudioSession.SharedInstance();
        session.SetCategory(AVFoundation.AVAudioSessionCategory.Playback, AVFoundation.AVAudioSessionCategoryOptions.MixWithOthers);
        session.SetPreferredSampleRate(48000, out _);
        session.SetPreferredIOBufferDuration(0.005, out _);
        session.SetActive(true);
        if (((delegate* unmanaged<uint, byte>)NativeLibrary.GetExport(sdl, "SDL_Init"))(0x4000 | 0x10) == 0) // events, audio
        {
            var error = Marshal.PtrToStringUTF8(((delegate* unmanaged<nint>)NativeLibrary.GetExport(sdl, "SDL_GetError"))());
            Console.WriteLine($"[Atlas player] SDL3 could not start: {error}");
        }
    }

    [DllImport("libc")] private static extern int sysctlbyname(string name, byte* value, nuint* length, nint newValue, nuint newLength);

    /// <summary>iOS 26: TXM from A15 (JITChecker.swift), that is from iPhone14,x; iPads from the M2 are not told apart here.</summary>
    private static bool Txm
    {
        get
        {
            var buffer = stackalloc byte[64];
            nuint length = 64;
            if (sysctlbyname("hw.machine", buffer, &length, 0, 0) != 0) return true;
            var machine = Marshal.PtrToStringUTF8((nint)buffer) ?? "";
            if (!machine.StartsWith("iPhone")) return true;
            return int.TryParse(machine[6..].Split(',')[0], out var major) && major >= 14;
        }
    }

    /// <summary>
    /// Whether the debugger has given Atlas JIT (CS_DEBUGGED, as JITChecker.swift checks) and, on TXM devices, whether the
    /// engine could map its JIT memory through the debugger's script.
    /// </summary>
    public static bool JitEnabled() => JitProblem() is null;

    /// <summary>Null when JIT works; otherwise which check failed, for the player to see.</summary>
    public static string? JitProblem()
    {
        ulong flags = 0;
        if (csops(getpid(), 0, &flags, sizeof(ulong)) != 0 || (flags & 0x10000000) == 0)
            return "No debugger is attached, so Atlas has no JIT. Turn on LocalDevVPN, then open Atlas from StikDebug (not from the Home Screen).";
        Initialise();
        var txm = System.Environment.GetEnvironmentVariable("HAS_TXM") == "1";
        Console.WriteLine($"[Atlas player] JIT: debugger attached, TXM {txm}");
        if (!txm) return null;
        if (((delegate* unmanaged<byte>)Export("init_dualmapping"))() != 0) return null;
        return "StikDebug is attached, but it did not give Atlas JIT memory. On this iPhone StikDebug has to run a script for Atlas: in StikDebug, set Atlas's script to universal.js (or MeloNX's), then open Atlas from StikDebug again.";
    }

    public static void LoadKeys() { Initialise(); ((delegate* unmanaged<void>)Export("load_keyset"))(); }

    /// <summary>Installs firmware from a .zip or folder of .nca files. Returns the engine's error, or null.</summary>
    public static string? InstallFirmware(string path)
    {
        Initialise();
        var text = Marshal.StringToCoTaskMemUTF8(path);
        try
        {
            var error = ((delegate* unmanaged<nint, nint>)Export("install_firmware"))(text);
            if (error == 0) return null;
            var message = Marshal.PtrToStringUTF8(error);
            ((delegate* unmanaged<nint, void>)Export("free_firmware_version"))(error);
            return message ?? "The firmware could not be installed.";
        }
        finally { Marshal.FreeCoTaskMem(text); }
    }

    /// <summary>The installed firmware version, or an empty string when there is none.</summary>
    public static string FirmwareVersion()
    {
        Initialise();
        var version = ((delegate* unmanaged<nint>)Export("installed_firmware_version"))();
        if (version == 0) return "";
        var text = Marshal.PtrToStringUTF8(version) ?? "";
        ((delegate* unmanaged<nint, void>)Export("free_firmware_version"))(version);
        return text;
    }

    public static void SetWindow(nint layer) => ((delegate* unmanaged<nint, void>)Export("set_native_window"))(layer);
    public static void Stop() => ((delegate* unmanaged<void>)Export("stop_emulation"))();
    public static nint Attach(string name, nint id, int player, int controllerType)
    {
        var text = Marshal.StringToCoTaskMemUTF8(name);
        try { return ((delegate* unmanaged<nint, nint, int, int, nint>)Export("attach_gamepad"))(text, id, player, controllerType); }
        finally { Marshal.FreeCoTaskMem(text); }
    }
    public static void Button(nint id, int button, bool down) => ((delegate* unmanaged<nint, int, byte, void>)Export("set_gamepad_button_state"))(id, button, (byte)(down ? 1 : 0));
    public static void Stick(nint id, int stick, float x, float y) => ((delegate* unmanaged<nint, int, float, float, void>)Export("set_gamepad_stick_axis"))(id, stick, x, y);

    /// <summary>Runs the game until it stops. The engine frees <paramref name="options"/> and its strings.</summary>
    public static int Run(OptionsNative* options) => ((delegate* unmanaged<OptionsNative*, int>)Export("main_ryujinx_sdl"))(options);

    /// <summary>A copy the engine may free with NativeMemory.Free, as MeloNX's strdup does.</summary>
    public static byte* Text(string? text)
    {
        if (text is null) return null;
        var bytes = System.Text.Encoding.UTF8.GetBytes(text);
        var p = (byte*)NativeMemory.Alloc((nuint)bytes.Length + 1);
        bytes.CopyTo(new Span<byte>(p, bytes.Length));
        p[bytes.Length] = 0;
        return p;
    }
}

/// <summary>Field for field the engine's OptionsNative (Ryujinx.Library/Options.cs at the pinned commit); enums as their values.</summary>
[StructLayout(LayoutKind.Sequential)]
public unsafe struct OptionsNative
{
    public byte* BaseDataDir;
    public byte* UserProfile;
    public int DisplayId;
    public bool IsFullscreen;
    public bool IsExclusiveFullscreen;
    public int ExclusiveFullscreenWidth;
    public int ExclusiveFullscreenHeight;
    public byte* DeviceModel;
    public bool MemoryEnt;
    public byte* DisplayName;
    public bool OnScreenCorrespond;
    public byte* InputProfile1Name;
    public byte* InputProfile2Name;
    public byte* InputProfile3Name;
    public byte* InputProfile4Name;
    public byte* InputProfile5Name;
    public byte* InputProfile6Name;
    public byte* InputProfile7Name;
    public byte* InputProfile8Name;
    public byte* InputProfileHandheldName;
    public int ControllerType1;
    public int ControllerType2;
    public int ControllerType3;
    public int ControllerType4;
    public int ControllerType5;
    public int ControllerType6;
    public int ControllerType7;
    public int ControllerType8;
    public byte* InputId1;
    public byte* InputId2;
    public byte* InputId3;
    public byte* InputId4;
    public byte* InputId5;
    public byte* InputId6;
    public byte* InputId7;
    public byte* InputId8;
    public byte* InputIdHandheld;
    public byte* InputDSUServer1;
    public byte* InputDSUServer2;
    public byte* InputDSUServer3;
    public byte* InputDSUServer4;
    public byte* InputDSUServer5;
    public byte* InputDSUServer6;
    public byte* InputDSUServer7;
    public byte* InputDSUServer8;
    public byte* InputDSUServerHandheld;
    public bool EnableKeyboard;
    public bool EnableMouse;
    public int HideCursorMode;
    public bool ListInputProfiles;
    public bool ListInputIds;
    public bool DisablePTC;
    public bool EnableInternetAccess;
    public bool DisableFsIntegrityChecks;
    public int FsGlobalAccessLogMode;
    public bool DisableVSync;
    public int VSyncMode;
    public int CustomVSyncInterval;
    public bool DisableShaderCache;
    public bool EnableTextureRecompression;
    public bool DisableDockedMode;
    public int SystemLanguage;
    public int SystemRegion;
    public byte* SystemTimeZone;
    public long SystemTimeOffset;
    public byte MemoryManagerMode;
    public float AudioVolume;
    public bool UseHypervisor;
    public bool LdnMitm;
    public byte* MultiplayerLanInterfaceId;
    public bool DisableFileLog;
    public bool LoggingEnableDebug;
    public bool LoggingDisableStub;
    public bool LoggingDisableInfo;
    public bool LoggingDisableWarning;
    public bool LoggingEnableError;
    public bool LoggingEnableTrace;
    public bool LoggingDisableGuest;
    public bool LoggingEnableFsAccessLog;
    public int LoggingGraphicsDebugLevel;
    public float ResScale;
    public float MaxAnisotropy;
    public int AspectRatio;
    public int BackendThreading;
    public bool EnableAsyncShaderCompilation;
    public bool DisableMacroHLE;
    public byte* GraphicsShadersDumpPath;
    public int GraphicsBackend;
    public byte* PreferredGPUVendor;
    public int AntiAliasing;
    public int ScalingFilter;
    public int ScalingFilterLevel;
    public bool ExpandRAM;
    public bool IgnoreMissingServices;
    public byte* InputPath;
}

/// <summary>Atlas's touch controls driving one virtual Pro Controller in the engine.</summary>
public sealed unsafe class SwitchPad : IGameCore
{
    public readonly nint Id = (nint)NativeMemory.Alloc(1);
    private bool up, down, left, right;
    public int SampleRate => 48000;
    public bool HasTouch => false;
    public bool HasXY => true;
    public AudioRing Audio { get; } = new(48000);
    public IReadOnlyList<GameScreen> Screens => [];
    public void Load(string gamePath, byte[]? save, string scratch) { }
    public void RunFrame() { }
    public void SetTouch(bool down, int x, int y) { }
    public byte[]? SaveMemory() => null;
    public void Unload() { }

    /// <summary>GamepadButtonInputId: A 1, B 2, X 3, Y 4, L 7, R 8, D-pad 11–14, Minus 15, Plus 16.</summary>
    public void SetButton(GameButton button, bool pressed)
    {
        var id = button switch
        {
            GameButton.A => 1, GameButton.B => 2, GameButton.X => 3, GameButton.Y => 4, GameButton.L => 7, GameButton.R => 8,
            GameButton.Up => 11, GameButton.Down => 12, GameButton.Left => 13, GameButton.Right => 14, GameButton.Select => 15, GameButton.Start => 16, _ => 0,
        };
        if (id == 0) return;
        Ryujinx.Button(Id, id, pressed);
        // Most Switch Pokémon games walk with the left stick only, so the D-pad also tilts it.
        switch (button) { case GameButton.Up: up = pressed; break; case GameButton.Down: down = pressed; break; case GameButton.Left: left = pressed; break; case GameButton.Right: right = pressed; break; default: return; }
        Ryujinx.Stick(Id, 1, (right ? 1 : 0) - (left ? 1 : 0), (up ? 1 : 0) - (down ? 1 : 0));
    }
}

/// <summary>A view whose layer the engine draws into through MoltenVK.</summary>
public sealed class MetalView : UIView
{
    [Export("layerClass")] public static ObjCRuntime.Class LayerClass() => new(typeof(CAMetalLayer));
    public MetalView() { ((CAMetalLayer)Layer).Device = MTLDevice.SystemDefault; ((CAMetalLayer)Layer).PixelFormat = MTLPixelFormat.BGRA8Unorm; BackgroundColor = UIColor.Black; }
    public override void LayoutSubviews() { base.LayoutSubviews(); ((CAMetalLayer)Layer).DrawableSize = new CGSize(Bounds.Width * ContentScaleFactor, Bounds.Height * ContentScaleFactor); }
}

/// <summary>
/// Plays a Switch game full screen. The engine runs on its own thread until Done stops it; afterwards the one save file
/// the game wrote during the session is returned, read from where the engine keeps it.
/// </summary>
public sealed unsafe class SwitchPlayerViewController(string gamePath, string title, string saveFile) : UIViewController
{
    public TaskCompletionSource<byte[]?> Finished { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);
    private readonly SwitchPad pad = new();
    private readonly MetalView screen = new();
    private readonly UIButton done = UIButton.FromType(UIButtonType.System);
    private TouchPad dpad = null!, face = null!, shoulderL = null!, shoulderR = null!, menu = null!;
    private Thread? engine;
    private DateTime started;
    private bool stopping;

    public override UIInterfaceOrientationMask GetSupportedInterfaceOrientations() => UIInterfaceOrientationMask.Landscape;
    public override bool PrefersStatusBarHidden() => true;
    public override bool PrefersHomeIndicatorAutoHidden => true;

    public override void ViewDidLoad()
    {
        base.ViewDidLoad();
        View!.BackgroundColor = UIColor.Black;
        View.MultipleTouchEnabled = true;
        View.AddSubview(screen);
        dpad = TouchPad.DPad(pad); face = TouchPad.Diamond(pad);
        shoulderL = TouchPad.Single(pad, "L", GameButton.L); shoulderR = TouchPad.Single(pad, "R", GameButton.R);
        menu = TouchPad.Menu(pad);
        done.SetTitle("Done", UIControlState.Normal);
        done.SetTitleColor(UIColor.FromWhiteAlpha(1, 0.85f), UIControlState.Normal);
        done.BackgroundColor = UIColor.FromWhiteAlpha(0, 0.3f);
        done.Layer.CornerRadius = 16;
        done.AccessibilityLabel = $"Stop playing {title}";
        done.TouchUpInside += (_, _) => Stop();
        foreach (var v in new UIView[] { dpad, face, shoulderL, shoulderR, menu, done }) View.AddSubview(v);
    }

    public override void ViewDidAppear(bool animated)
    {
        base.ViewDidAppear(animated);
        if (engine is not null) return;
        Ryujinx.Initialise();
        if (Ryujinx.JitProblem() is { } problem)
        {
            // Without JIT the engine cannot run at all; nothing is started and nothing is saved.
            Console.WriteLine($"[Atlas player] JIT is off: {problem}");
            var alert = UIAlertController.Create("JIT is off", problem, UIAlertControllerStyle.Alert);
            alert.AddAction(UIAlertAction.Create("OK", UIAlertActionStyle.Default, _ => DismissViewController(true, () => Finished.TrySetResult(null))));
            PresentViewController(alert, true, null);
            return;
        }
        Ryujinx.LoadKeys();
        Ryujinx.SetWindow(screen.Layer.Handle);
        Ryujinx.Attach("Atlas", pad.Id, 0, 1); // player 1, Pro Controller
        started = DateTime.UtcNow;
        var options = (OptionsNative*)NativeMemory.AllocZeroed((nuint)sizeof(OptionsNative));
        // MeloNX's defaults (Core/Models/Options/Options.swift), handheld off, Pro Controller in player 1.
        options->InputPath = Ryujinx.Text(gamePath);
        options->DisplayName = Ryujinx.Text(title);
        options->InputId1 = Ryujinx.Text(pad.Id.ToInt64().ToString("X"));
        options->ControllerType1 = 1;
        options->ExclusiveFullscreenWidth = 1920; options->ExclusiveFullscreenHeight = 1080;
        options->MemoryEnt = true;
        options->HideCursorMode = 1;
        options->CustomVSyncInterval = 120;
        options->DisableShaderCache = true;
        options->DisableDockedMode = true;
        options->SystemLanguage = 1; // American English
        options->SystemRegion = 1; // USA
        options->SystemTimeZone = Ryujinx.Text(TimeZoneInfo.Local.Id);
        options->MemoryManagerMode = 2; // host mapped, unsafe (MeloNX); software page table (0) only returned at once
        options->AudioVolume = 1;
        options->LoggingEnableError = true; // MeloNX leaves errors off; Atlas needs them to find what failed
        options->MultiplayerLanInterfaceId = Ryujinx.Text("0");
        options->ResScale = 1; options->MaxAnisotropy = -1;
        options->AspectRatio = 1; // 16:9
        options->BackendThreading = 1; // off
        options->GraphicsBackend = 0; // Vulkan (MoltenVK)
        options->PreferredGPUVendor = Ryujinx.Text("");
        engine = new Thread(() =>
        {
            var result = -1;
            try { result = Ryujinx.Run(options); }
            catch (Exception e) { Console.WriteLine($"[Atlas player] Switch engine failed: {e}"); }
            Console.WriteLine($"[Atlas player] Switch engine stopped ({result})");
            InvokeOnMainThread(Finish);
        }, 64 * 1024 * 1024) { Name = "Ryujinx", IsBackground = true };
        engine.Start();
    }

    public override void ViewDidLayoutSubviews()
    {
        base.ViewDidLayoutSubviews();
        var b = View!.Bounds; var safe = View.SafeAreaInsets;
        var room = new CGRect(b.X + safe.Left, b.Y + safe.Top, b.Width - safe.Left - safe.Right, b.Height - safe.Top - safe.Bottom);
        var w = room.Width; var h = w * 9 / 16;
        if (h > room.Height) { h = room.Height; w = h * 16 / 9; }
        screen.Frame = new CGRect(room.X + (room.Width - w) / 2, room.Y + (room.Height - h) / 2, w, h);
        var size = (nfloat)Math.Min(150, room.Height * 0.4);
        dpad.Frame = new CGRect(room.X + 12, room.Bottom - size - 22, size, size);
        face.Frame = new CGRect(room.Right - size - 12, room.Bottom - size - 22, size, size);
        shoulderL.Frame = new CGRect(room.X + 12, room.Y + 8, 100, 38);
        shoulderR.Frame = new CGRect(room.Right - 112, room.Y + 8, 100, 38);
        menu.Frame = new CGRect(room.GetMidX() - 90, room.Bottom - 40, 180, 34);
        done.Frame = new CGRect(room.GetMidX() - 36, room.Y + 4, 72, 32);
    }

    private void Stop()
    {
        if (stopping) return;
        stopping = true;
        done.Enabled = false;
        Ryujinx.Stop(); // the engine thread returns and calls Finish
    }

    private void Finish()
    {
        var save = SwitchSaves.Written(Ryujinx.Home, saveFile, started);
        DismissViewController(true, () => Finished.TrySetResult(save));
    }
}

/// <summary>Finds the save a session wrote in the engine's save folders (bis/user/save/&lt;id&gt;/0/).</summary>
public static class SwitchSaves
{
    /// <summary>The one <paramref name="file"/> written since <paramref name="since"/>. None, or two different folders, gives null.</summary>
    public static byte[]? Written(string home, string file, DateTime since)
    {
        var root = Path.Combine(home, "bis", "user", "save");
        if (!Directory.Exists(root)) return null;
        var written = Directory.EnumerateDirectories(root)
            .Select(d => Path.Combine(d, "0", file))
            .Where(p => File.Exists(p) && File.GetLastWriteTimeUtc(p) >= since.AddSeconds(-2))
            .ToList();
        if (written.Count != 1) { Console.WriteLine($"[Atlas player] {written.Count} Switch saves named {file} changed; expected one"); return null; }
        return File.ReadAllBytes(written[0]);
    }
}
