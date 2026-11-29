using System.Runtime.InteropServices;
using System.Text;

namespace Atlas.iOS.Emulation;

/// <summary>
/// Atlas as a small libretro frontend for prebuilt cores bundled in the app (apps/ios/azahar, apps/ios/dolphin). Cores
/// draw in software, or through Vulkan (LibretroVulkan) where the core opts in; iOS gives the app no JIT. The cores keep
/// their own folders in the app's private Library; the save goes in before play and is read back from where the core keeps it.
/// </summary>
public abstract unsafe class LibretroCore : IGameCore
{
    private static LibretroCore? current;

    private nint library;
    private delegate* unmanaged<void> deinit, run, unloadGame;

    [StructLayout(LayoutKind.Sequential)] private struct GameInfo { public byte* Path; public void* Data; public nuint Size; public byte* Meta; }
    [StructLayout(LayoutKind.Sequential)] private struct Variable { public byte* Key; public byte* Value; }
    [StructLayout(LayoutKind.Sequential)]
    private struct AvInfo
    {
        public uint BaseWidth, BaseHeight, MaxWidth, MaxHeight; public float Aspect;
        public double Fps, SampleRate;
    }

    private readonly Dictionary<string, nint> values = [];
    private readonly List<nint> strings = [];
    private nint systemDir, saveDir;
    private int pixelFormat; // 0 = 0RGB1555, 1 = XRGB8888, 2 = RGB565
    private bool loaded;
    private LibretroVulkan? vulkan;
    private LibretroVulkan.HwRenderCallback* hw;
    /// <summary>Whether this core may draw through Vulkan (MoltenVK) instead of its software renderer.</summary>
    protected virtual bool UsesVulkan => false;
    protected uint Buttons;
    protected bool Touching;
    protected int TouchX, TouchY, FrameWidth = 1, FrameHeight = 1;

    public int SampleRate { get; private set; } = 32000;
    public AudioRing Audio { get; private set; } = new(32000);
    public abstract bool HasTouch { get; }
    public abstract bool HasXY { get; }
    public abstract IReadOnlyList<GameScreen> Screens { get; }

    /// <summary>The core's binary inside the app's Frameworks folder.</summary>
    protected abstract string Binary { get; }
    /// <summary>Settings Atlas picks from what the core offers; anything else keeps the core's default.</summary>
    protected abstract (string Key, string[] Prefer)[] Wanted { get; }
    protected abstract string Name { get; }
    /// <summary>Before the core starts: identify the game, prepare folders. <paramref name="home"/> is the core's own folder.</summary>
    protected abstract void Prepare(string gamePath, byte[]? save, string home, string system, string saves);
    /// <summary>After the game is loaded, before its first frame.</summary>
    protected virtual void Started(byte[]? save) { }
    public abstract byte[]? SaveMemory();
    /// <summary>Splits one frame from the core into <see cref="Screens"/>.</summary>
    protected abstract void Present(byte* data, int width, int height, int pitch);
    /// <summary>Pointer position (device 6) for the touch, in −0x7FFF…0x7FFF across the whole frame.</summary>
    protected virtual (short X, short Y) Pointer() => (0, 0);
    /// <summary>libretro joypad id for a button, or −1. Default: B, Y, Select, Start, Up, Down, Left, Right, A, X, L, R.</summary>
    protected virtual int Id(GameButton button) => button switch
    {
        GameButton.B => 0, GameButton.Y => 1, GameButton.Select => 2, GameButton.Start => 3, GameButton.Up => 4, GameButton.Down => 5,
        GameButton.Left => 6, GameButton.Right => 7, GameButton.A => 8, GameButton.X => 9, GameButton.L => 10, GameButton.R => 11, _ => -1,
    };

    protected static string? Locate(string binary)
    {
        var bundle = Foundation.NSBundle.MainBundle;
        foreach (var folder in new[] { bundle.PrivateFrameworksPath, bundle.BundlePath })
        {
            if (folder is null) continue;
            var path = Path.Combine(folder, binary);
            if (File.Exists(path)) return path;
        }
        return null;
    }

    /// <summary>Persistent and private to the app (Library/Application Support), so not shown or editable in Files.</summary>
    protected static string Home(string name) =>
        Path.Combine(Foundation.NSFileManager.DefaultManager.GetUrls(Foundation.NSSearchPathDirectory.ApplicationSupportDirectory, Foundation.NSSearchPathDomain.User)[0].Path!, "Atlas", "cores", name);

    private nint Export(string name) => NativeLibrary.GetExport(library, name);

    public void Load(string gamePath, byte[]? save, string scratch)
    {
        if (loaded || current is not null) throw new InvalidOperationException("A game is already running.");
        var located = Locate(Binary) ?? throw new InvalidOperationException($"This Atlas build has no {Name} core.");
        var home = Home(Name);
        string system = Path.Combine(home, "system"), saves = Path.Combine(home, "saves");
        Directory.CreateDirectory(system); Directory.CreateDirectory(saves);
        Prepare(gamePath, save, home, system, saves);

        library = NativeLibrary.Load(located);
        var setEnvironment = (delegate* unmanaged<delegate* unmanaged<uint, void*, byte>, void>)Export("retro_set_environment");
        var setVideo = (delegate* unmanaged<delegate* unmanaged<void*, uint, uint, nuint, void>, void>)Export("retro_set_video_refresh");
        var setSample = (delegate* unmanaged<delegate* unmanaged<short, short, void>, void>)Export("retro_set_audio_sample");
        var setBatch = (delegate* unmanaged<delegate* unmanaged<short*, nuint, nuint>, void>)Export("retro_set_audio_sample_batch");
        var setPoll = (delegate* unmanaged<delegate* unmanaged<void>, void>)Export("retro_set_input_poll");
        var setInput = (delegate* unmanaged<delegate* unmanaged<uint, uint, uint, uint, short>, void>)Export("retro_set_input_state");
        var init = (delegate* unmanaged<void>)Export("retro_init");
        var loadGame = (delegate* unmanaged<GameInfo*, byte>)Export("retro_load_game");
        var avInfo = (delegate* unmanaged<AvInfo*, void>)Export("retro_get_system_av_info");
        deinit = (delegate* unmanaged<void>)Export("retro_deinit");
        run = (delegate* unmanaged<void>)Export("retro_run");
        unloadGame = (delegate* unmanaged<void>)Export("retro_unload_game");

        systemDir = Utf8(system); saveDir = Utf8(saves);
        current = this;
        setEnvironment(&Environment);
        setVideo(&Video); setSample(&Sample); setBatch(&Batch); setPoll(&Poll); setInput(&Input);
        init();
        var info = new GameInfo { Path = (byte*)Utf8(gamePath) };
        if (loadGame(&info) == 0) { Unload(); throw new InvalidOperationException($"{Name} could not start this game."); }
        loaded = true;
        if (hw != null)
        {
            // The core asked for Vulkan while loading: make the device, then let it set up its renderer.
            vulkan ??= new LibretroVulkan();
            vulkan.Create();
            pixelFormat = 1; // read-back frames are 0xAARRGGBB
            if (hw->ContextReset != 0) ((delegate* unmanaged<void>)hw->ContextReset)();
        }
        AvInfo av;
        avInfo(&av);
        if (av.SampleRate > 8000) { SampleRate = (int)Math.Round(av.SampleRate); Audio = new AudioRing(SampleRate); }
        Started(save);
        Console.WriteLine($"[Atlas player] {Name} started, {av.BaseWidth}×{av.BaseHeight} at {av.Fps:F1} fps, sound {SampleRate} Hz");
    }

    public void SetButton(GameButton button, bool down)
    {
        var id = Id(button);
        if (id < 0) return;
        if (down) Buttons |= 1u << id; else Buttons &= ~(1u << id);
    }

    public virtual void SetTouch(bool down, int x, int y) { Touching = down; TouchX = x; TouchY = y; }

    public void RunFrame() { if (loaded) run(); }

    public void Unload()
    {
        if (library != 0)
        {
            if (loaded) unloadGame();
            if (hw != null && hw->ContextDestroy != 0 && vulkan is not null) ((delegate* unmanaged<void>)hw->ContextDestroy)();
            deinit();
            vulkan?.Dispose(); vulkan = null; hw = null;
            NativeLibrary.Free(library);
            library = 0;
        }
        loaded = false; current = null; Buttons = 0; Touching = false; Audio.Clear();
        foreach (var s in strings) Marshal.FreeCoTaskMem(s);
        strings.Clear(); values.Clear();
    }

    protected bool Loaded => loaded;

    private nint Utf8(string text) { var p = Marshal.StringToCoTaskMemUTF8(text); strings.Add(p); return p; }

    /// <summary>A legacy option is "Description; first|second|…", the first being the default.</summary>
    private void Offer(string key, string definition)
    {
        var choices = definition.Contains(';') ? definition[(definition.IndexOf(';') + 1)..].Trim().Split('|') : [];
        if (choices.Length == 0) return;
        var chosen = choices[0];
        foreach (var (wanted, prefer) in Wanted)
            if (wanted == key)
                foreach (var p in prefer)
                {
                    var match = choices.FirstOrDefault(c => c.Contains(p, StringComparison.OrdinalIgnoreCase));
                    if (match is not null) { chosen = match; break; }
                }
        values[key] = Utf8(chosen);
        Console.WriteLine($"[Atlas player] {key} = {chosen} (of {string.Join(", ", choices)})");
    }

    /// <summary>Copies one region of a frame into an RGBA screen.</summary>
    protected void Copy(byte* source, int pitch, int x0, int y0, GameScreen target)
    {
        fixed (byte* o = target.Rgba)
            for (var y = 0; y < target.Height; y++)
            {
                var row = source + (y0 + y) * pitch;
                var output = o + y * target.Width * 4;
                for (var x = 0; x < target.Width; x++, output += 4)
                {
                    uint r, g, b;
                    if (pixelFormat == 1) { var p = ((uint*)row)[x0 + x]; r = (p >> 16) & 0xff; g = (p >> 8) & 0xff; b = p & 0xff; }
                    else if (pixelFormat == 2) { var p = ((ushort*)row)[x0 + x]; r = (uint)((p >> 11) & 31) * 255 / 31; g = (uint)((p >> 5) & 63) * 255 / 63; b = (uint)(p & 31) * 255 / 31; }
                    else { var p = ((ushort*)row)[x0 + x]; r = (uint)((p >> 10) & 31) * 255 / 31; g = (uint)((p >> 5) & 31) * 255 / 31; b = (uint)(p & 31) * 255 / 31; }
                    output[0] = (byte)r; output[1] = (byte)g; output[2] = (byte)b; output[3] = 255;
                }
            }
    }

    // ---------- callbacks from the core ----------

    [UnmanagedCallersOnly]
    private static byte Environment(uint command, void* data)
    {
        var core = current;
        if (core is null) return 0;
        switch (command & 0xFFFF)
        {
            case 3: *(byte*)data = 1; return 1; // GET_CAN_DUPE
            case 9: *(nint*)data = core.systemDir; return 1; // GET_SYSTEM_DIRECTORY
            case 31: *(nint*)data = core.saveDir; return 1; // GET_SAVE_DIRECTORY
            case 10: // SET_PIXEL_FORMAT
                var format = *(int*)data;
                if (format is < 0 or > 2) return 0;
                core.pixelFormat = format; return 1;
            case 14: // SET_HW_RENDER: Vulkan only, and only for cores that use it; others fall back to software
                var callback = (LibretroVulkan.HwRenderCallback*)data;
                if (!core.UsesVulkan || callback->ContextType != 6) return 0;
                core.hw = callback; return 1;
            case 56: if (!core.UsesVulkan) return 0; *(uint*)data = 6; return 1; // GET_PREFERRED_HW_RENDER: Vulkan
            case 73: // GET_HW_RENDER_CONTEXT_NEGOTIATION_INTERFACE_SUPPORT: Vulkan negotiation up to version 2
                if (!core.UsesVulkan || ((int*)data)[0] != 0) return 0;
                ((uint*)data)[1] = 2; return 1;
            case 43: // SET_HW_RENDER_CONTEXT_NEGOTIATION_INTERFACE
                if (!core.UsesVulkan || ((int*)data)[0] != 0) return 0;
                core.vulkan ??= new LibretroVulkan();
                core.vulkan.Negotiate((LibretroVulkan.Negotiation*)data); return 1;
            case 41: // GET_HW_RENDER_INTERFACE
                if (core.vulkan is null || core.vulkan.Interface == 0) return 0;
                *(nint*)data = core.vulkan.Interface; return 1;
            case 52: *(uint*)data = 0; return 1; // GET_CORE_OPTIONS_VERSION: legacy variables only
            case 16: // SET_VARIABLES
                for (var v = (Variable*)data; v->Key != null; v++)
                    core.Offer(Marshal.PtrToStringUTF8((nint)v->Key)!, Marshal.PtrToStringUTF8((nint)v->Value) ?? "");
                return 1;
            case 15: // GET_VARIABLE
                var variable = (Variable*)data;
                var key = Marshal.PtrToStringUTF8((nint)variable->Key) ?? "";
                if (!core.values.TryGetValue(key, out var value)) return 0;
                variable->Value = (byte*)value; return 1;
            case 17: *(byte*)data = 0; return 1; // GET_VARIABLE_UPDATE
            case 1: case 8: case 11: case 35: case 36: case 44: return 1; // rotation, performance, descriptors, controllers, memory maps, achievements
            default: return 0;
        }
    }

    [UnmanagedCallersOnly]
    private static void Video(void* data, uint width, uint height, nuint pitch)
    {
        var core = current;
        if (core is null || data == null || width == 0 || height == 0) return; // null: the core repeated the last frame
        core.FrameWidth = (int)width; core.FrameHeight = (int)height;
        if (data == (void*)-1) // RETRO_HW_FRAME_BUFFER_VALID: the frame is on the GPU
        {
            var frame = core.vulkan?.ReadBack((int)width, (int)height);
            if (frame is null) return;
            fixed (byte* f = frame) core.Present(f, (int)width, (int)height, (int)width * 4);
            return;
        }
        core.Present((byte*)data, (int)width, (int)height, (int)pitch);
    }

    [UnmanagedCallersOnly]
    private static void Sample(short left, short right)
    {
        var pair = stackalloc short[2] { left, right };
        current?.Audio.Write(pair, 1);
    }

    [UnmanagedCallersOnly]
    private static nuint Batch(short* data, nuint frames) { current?.Audio.Write(data, (int)frames); return frames; }

    [UnmanagedCallersOnly]
    private static void Poll() { }

    [UnmanagedCallersOnly]
    private static short Input(uint port, uint device, uint index, uint id)
    {
        var core = current;
        if (core is null || port != 0) return 0;
        if (device == 1) return (short)(id == 256 ? core.Buttons : (core.Buttons >> (int)id) & 1); // 256: the whole bitmask
        if (device != 6 || index != 0) return 0;
        var (x, y) = core.Pointer();
        return id switch { 0 => x, 1 => y, 2 => (short)(core.Touching ? 1 : 0), _ => 0 };
    }
}

/// <summary>
/// Azahar (3DS), from Azahar's official libretro core for iOS (apps/ios/azahar/fetch.sh pins it). The save is the game's
/// <c>main</c> file on the emulated SD card, as on desktop (azahar.rs).
/// </summary>
public sealed unsafe class AzaharCore : LibretroCore
{
    private const string File = "AzaharLibretro.framework/AzaharLibretro";
    private ulong title;
    private string? savePath, saves;
    private GameScreen top = new(new byte[400 * 240 * 4], 400, 240), bottom = new(new byte[320 * 240 * 4], 320, 240);

    public static bool Available => Locate(File) is not null;
    public override bool HasTouch => true;
    public override bool HasXY => true;
    public override IReadOnlyList<GameScreen> Screens => [top, bottom];
    protected override string Binary => File;
    protected override string Name => "Azahar";
    /// <summary>Vulkan through MoltenVK when the build has it: Azahar's software renderer crashed on the owner's phone.</summary>
    protected override bool UsesVulkan => LibretroVulkan.Library is not null;
    protected override (string Key, string[] Prefer)[] Wanted =>
    [
        ("citra_graphics_api", UsesVulkan ? ["vulkan"] : ["software"]),
        ("citra_use_hw_shader", UsesVulkan ? ["enabled"] : ["disabled"]),
        ("citra_use_libretro_save_path", ["libretro", "enabled"]),
        ("citra_use_virtual_sd", ["enabled"]),
        ("citra_layout_option", ["default", "top"]),
        ("citra_swap_screen", ["top", "disabled"]),
        ("citra_enable_touch_touchscreen", ["enabled"]),
        ("citra_enable_mouse_touchscreen", ["disabled"]),
        ("citra_resolution_factor", ["1x", "1"]),
        ("citra_is_new_3ds", ["old", "disabled"]),
    ];

    protected override void Prepare(string gamePath, byte[]? save, string home, string system, string saves)
    {
        title = ReadTitle(gamePath);
        this.saves = saves;
    }

    /// <summary>Title ID of the game partition (azahar.rs inspect): a card image lists it at 0x120, in 0x200-byte units.</summary>
    private static ulong ReadTitle(string gamePath)
    {
        using var file = System.IO.File.OpenRead(gamePath);
        var outer = new byte[0x200];
        file.ReadExactly(outer);
        long start = Encoding.ASCII.GetString(outer, 0x100, 4) == "NCSD" ? BitConverter.ToUInt32(outer, 0x120) * 0x200L : 0;
        var game = new byte[0x200];
        file.Position = start;
        file.ReadExactly(game);
        if (Encoding.ASCII.GetString(game, 0x100, 4) != "NCCH") throw new InvalidOperationException("That is not a 3DS game file.");
        return BitConverter.ToUInt64(game, 0x118);
    }

    /// <summary>The emulated SD card exists once the game is loaded; the game opens its save only after it boots.</summary>
    protected override void Started(byte[]? save)
    {
        var documents = System.Environment.GetFolderPath(System.Environment.SpecialFolder.MyDocuments);
        string[] roots = [.. Directory.EnumerateDirectories(saves!, "sdmc", SearchOption.AllDirectories),
            Path.Combine(documents, "Azahar", "sdmc"), Path.Combine(documents, "Citra", "sdmc")];
        var root = roots.FirstOrDefault(Directory.Exists) ?? Path.Combine(saves!, "sdmc");
        savePath = Path.Combine(root, "Nintendo 3DS", new string('0', 32), new string('0', 32), "title",
            (title >> 32).ToString("x8"), (title & 0xFFFF_FFFF).ToString("x8"), "data", "00000001", "main");
        Console.WriteLine($"[Atlas player] 3DS save at {savePath}");
        // A new game needs no save at all for this title: moving only `main` aside leaves the game's format record behind,
        // and the game then reports its save as corrupted. The whole title folder is set aside, never deleted.
        var titleFolder = Path.GetDirectoryName(Path.GetDirectoryName(Path.GetDirectoryName(savePath)!)!)!;
        if (save is null)
        {
            if (Directory.Exists(titleFolder)) Directory.Move(titleFolder, $"{titleFolder}.previous-{DateTime.UtcNow:yyyyMMddHHmmss}");
            return;
        }
        // A different save already there is kept beside it, never lost.
        if (System.IO.File.Exists(savePath))
        {
            if (save is not null && System.IO.File.ReadAllBytes(savePath).AsSpan().SequenceEqual(save)) return;
            System.IO.File.Move(savePath, $"{savePath}.previous-{DateTime.UtcNow:yyyyMMddHHmmss}");
        }
        if (save is null) return;
        Directory.CreateDirectory(Path.GetDirectoryName(savePath)!);
        System.IO.File.WriteAllBytes(savePath + ".tmp", save);
        System.IO.File.Move(savePath + ".tmp", savePath);
    }

    public override byte[]? SaveMemory() => Loaded && savePath is not null && System.IO.File.Exists(savePath) ? System.IO.File.ReadAllBytes(savePath) : null;

    public override void SetTouch(bool down, int x, int y) => base.SetTouch(down, Math.Clamp(x, 0, bottom.Width - 1), Math.Clamp(y, 0, bottom.Height - 1));

    /// <summary>Default layout: the 400-wide top screen above the 320-wide touch screen, centred, each half the height.</summary>
    protected override void Present(byte* data, int width, int height, int pitch)
    {
        int half = height / 2, bw = Math.Min(width, 320 * Math.Max(1, width / 400)), bx = (width - bw) / 2;
        if (top.Width != width || top.Height != half) top = new GameScreen(new byte[width * half * 4], width, half);
        if (bottom.Width != bw || bottom.Height != half) bottom = new GameScreen(new byte[bw * half * 4], bw, half);
        Copy(data, pitch, 0, 0, top);
        Copy(data, pitch, bx, half, bottom);
    }

    protected override (short X, short Y) Pointer()
    {
        int half = FrameHeight / 2, bx = (FrameWidth - bottom.Width) / 2;
        return ((short)((bx + TouchX + 0.5) * 0xFFFE / FrameWidth - 0x7FFF), (short)((half + TouchY + 0.5) * 0xFFFE / FrameHeight - 0x7FFF));
    }
}

/// <summary>
/// Dolphin (GameCube: Colosseum and XD), from libretro's Dolphin core for iOS with Dolphin's Sys folder beside it
/// (apps/ios/dolphin/fetch.sh pins both). Software renderer and cached interpreter, so expect it to run slowly. The save is
/// the game's .gci file, kept in a GCI-folder memory card in slot A, as on desktop (dolphin.rs).
/// </summary>
public sealed unsafe class DolphinCore : LibretroCore
{
    private const string File = "DolphinLibretro.framework/DolphinLibretro";
    private string code = "", card = "";
    private GameScreen screen = new(new byte[640 * 480 * 4], 640, 480);

    public static bool Available => Locate(File) is not null;
    public override bool HasTouch => false;
    public override bool HasXY => true;
    public override IReadOnlyList<GameScreen> Screens => [screen];
    protected override string Binary => File;
    protected override string Name => "Dolphin";
    protected override (string Key, string[] Prefer)[] Wanted =>
    [
        ("dolphin_renderer", ["software"]),
        ("dolphin_cpu_core", ["cached interpreter", "interpreter"]),
        ("dolphin_fastmem", ["disabled"]),
        ("dolphin_fastmem_arena", ["disabled"]),
        ("dolphin_dsp_jit", ["disabled"]),
        ("dolphin_dsp_hle", ["enabled"]),
        ("dolphin_skip_gc_bios", ["enabled"]),
        ("dolphin_efb_scale", ["x1", "1"]),
        ("dolphin_save_load_settings", ["enabled"]),
        ("dolphin_osd_enabled", ["disabled"]),
    ];

    /// <summary>GameCube has no Select: it is Z (R1). L and R are the analogue triggers (L2, R2).</summary>
    protected override int Id(GameButton button) => button switch
    {
        GameButton.Select => 11, GameButton.L => 12, GameButton.R => 13, _ => base.Id(button),
    };

    protected override void Prepare(string gamePath, byte[]? save, string home, string system, string saves)
    {
        code = ReadCode(gamePath);
        if (save is not null && (save.Length <= 0x40 || Encoding.ASCII.GetString(save, 0, 4) != code))
            throw new InvalidOperationException($"This save is not a .gci for this disc ({code}). Choose the disc from the same region.");
        // Dolphin's Sys folder ships inside the app; the core reads it from the system folder.
        var sys = Path.Combine(system, "dolphin-emu", "Sys");
        var bundled = Path.Combine(Foundation.NSBundle.MainBundle.BundlePath, "dolphin-emu", "Sys");
        if (!Directory.Exists(sys) && Directory.Exists(bundled)) CopyFolder(bundled, sys);
        var region = code[3] switch { 'P' => "EUR", 'J' => "JAP", _ => "USA" };
        // Slot A is a GCI folder; the setting goes where either kind of user folder the core might use will find it.
        foreach (var user in new[] { Path.Combine(saves, "dolphin-emu", "User"), Path.Combine(system, "dolphin-emu", "User") })
        {
            Directory.CreateDirectory(Path.Combine(user, "Config"));
            var ini = Path.Combine(user, "Config", "Dolphin.ini");
            var text = System.IO.File.Exists(ini) ? System.IO.File.ReadAllText(ini) : "";
            if (!text.Contains("SlotA = 8")) System.IO.File.WriteAllText(ini, text.Contains("[Core]") ? text.Replace("[Core]", "[Core]\nSlotA = 8") : text + "\n[Core]\nSlotA = 8\n");
        }
        card = Path.Combine(saves, "dolphin-emu", "User", "GC", region, "Card A");
        // Another game's or an earlier playthrough's files are moved aside, never deleted.
        if (Directory.Exists(card) && Directory.EnumerateFiles(card, "*.gci").Any())
            Directory.Move(card, $"{card}.previous-{DateTime.UtcNow:yyyyMMddHHmmss}");
        Directory.CreateDirectory(card);
        if (save is not null) System.IO.File.WriteAllBytes(Path.Combine(card, "atlas.gci"), save);
    }

    private static void CopyFolder(string from, string to)
    {
        Directory.CreateDirectory(to);
        foreach (var f in Directory.EnumerateFiles(from)) System.IO.File.Copy(f, Path.Combine(to, Path.GetFileName(f)), true);
        foreach (var d in Directory.EnumerateDirectories(from)) CopyFolder(d, Path.Combine(to, Path.GetFileName(d)));
    }

    /// <summary>The disc's game code (dolphin.rs disc): after a 0x58-byte RVZ or WIA header, else at the start.</summary>
    private static string ReadCode(string gamePath)
    {
        using var file = System.IO.File.OpenRead(gamePath);
        var header = new byte[0xB8];
        file.ReadExactly(header);
        var start = header.AsSpan(0, 4).SequenceEqual("RVZ\x01"u8) || header.AsSpan(0, 4).SequenceEqual("WIA\x01"u8) ? 0x58 : 0;
        return Encoding.ASCII.GetString(header, start, 4);
    }

    /// <summary>The one .gci on the card that belongs to this disc. Two or more is ambiguous and returns nothing.</summary>
    public override byte[]? SaveMemory()
    {
        if (!Loaded || !Directory.Exists(card)) return null;
        var mine = Directory.EnumerateFiles(card, "*.gci").Select(System.IO.File.ReadAllBytes)
            .Where(b => b.Length > 0x40 && Encoding.ASCII.GetString(b, 0, 4) == code).ToList();
        return mine.Count == 1 ? mine[0] : null;
    }

    protected override void Present(byte* data, int width, int height, int pitch)
    {
        if (screen.Width != width || screen.Height != height) screen = new GameScreen(new byte[width * height * 4], width, height);
        Copy(data, pitch, 0, 0, screen);
    }
}
