using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;

namespace Atlas.iOS.Emulation;

/// <summary>
/// mGBA 0.10.5's own libretro core (upstream/mgba, MPL-2.0), statically linked into the app (apps/ios/mgba builds it).
/// One game at a time (its callbacks are static), driven from the main thread. Nothing here reads or writes Atlas's collection: the caller gets the
/// in-game save memory and decides what to do with it.
/// </summary>
public sealed unsafe class MgbaCore : IGameCore
{
    private const string Lib = "__Internal";
    private const int MgbaSampleRate = 32768;
    [StructLayout(LayoutKind.Sequential)]
    private struct GameInfo { public IntPtr Path; public IntPtr Data; public nuint Size; public IntPtr Meta; }

    [DllImport(Lib)] private static extern void retro_init();
    [DllImport(Lib)] private static extern void retro_deinit();
    [DllImport(Lib)] [return: MarshalAs(UnmanagedType.I1)] private static extern bool retro_load_game(GameInfo* game);
    [DllImport(Lib)] private static extern void retro_unload_game();
    [DllImport(Lib)] private static extern void retro_run();
    [DllImport(Lib)] private static extern IntPtr retro_get_memory_data(uint id);
    [DllImport(Lib)] private static extern nuint retro_get_memory_size(uint id);
    [DllImport(Lib)] private static extern void retro_set_environment(delegate* unmanaged<uint, IntPtr, byte> callback);
    [DllImport(Lib)] private static extern void retro_set_video_refresh(delegate* unmanaged<IntPtr, uint, uint, nuint, void> callback);
    [DllImport(Lib)] private static extern void retro_set_audio_sample(delegate* unmanaged<short, short, void> callback);
    [DllImport(Lib)] private static extern void retro_set_audio_sample_batch(delegate* unmanaged<short*, nuint, nuint> callback);
    [DllImport(Lib)] private static extern void retro_set_input_poll(delegate* unmanaged<void> callback);
    [DllImport(Lib)] private static extern void retro_set_input_state(delegate* unmanaged<uint, uint, uint, uint, short> callback);

    /// <summary>libretro joypad ids (RETRO_DEVICE_ID_JOYPAD_*) for Atlas's buttons; X and Y do not exist on these handhelds.</summary>
    private static int Id(GameButton button) => button switch
    {
        GameButton.B => 0, GameButton.Select => 2, GameButton.Start => 3, GameButton.Up => 4, GameButton.Down => 5,
        GameButton.Left => 6, GameButton.Right => 7, GameButton.A => 8, GameButton.L => 10, GameButton.R => 11, _ => -1,
    };
    public int SampleRate => MgbaSampleRate;
    public bool HasTouch => false;
    public bool HasXY => false;
    AudioRing IGameCore.Audio => Audio;
    public IReadOnlyList<GameScreen> Screens => Frame.Length > 0 ? [new GameScreen(Frame, Width, Height)] : [];
    public void SetTouch(bool down, int x, int y) { }

    private static int pressed;
    private static IntPtr systemDirectory;
    private static GCHandle rom;
    private static IntPtr romPath;
    private static bool loaded;

    /// <summary>The latest frame as RGBA bytes (width × height × 4), redrawn by the core during <see cref="RunFrame"/>.</summary>
    private static byte[] Frame { get; set; } = [];
    private static int Width { get; set; }
    private static int Height { get; set; }
    /// <summary>Interleaved stereo 16-bit samples produced by the core, consumed by the audio output.</summary>
    private static readonly AudioRing Audio = new(MgbaSampleRate);

    public void SetButton(GameButton button, bool down)
    {
        if (Id(button) is var id && id < 0) return;
        var bit = 1 << id;
        if (down) pressed |= bit; else pressed &= ~bit;
    }

    public void Load(string gamePath, byte[]? save, string scratch)
    {
        var game = File.ReadAllBytes(gamePath);
        if (loaded) throw new InvalidOperationException("A game is already running.");
        Directory.CreateDirectory(scratch);
        systemDirectory = Marshal.StringToCoTaskMemUTF8(scratch);
        romPath = Marshal.StringToCoTaskMemUTF8(Path.Combine(scratch, "game.gba"));
        retro_set_environment(&Environment);
        retro_set_video_refresh(&Video);
        retro_set_audio_sample(&Sample);
        retro_set_audio_sample_batch(&Samples);
        retro_set_input_poll(&Poll);
        retro_set_input_state(&State);
        retro_init();
        rom = GCHandle.Alloc(game, GCHandleType.Pinned);
        var info = new GameInfo { Path = romPath, Data = rom.AddrOfPinnedObject(), Size = (nuint)game.Length };
        if (!retro_load_game(&info))
        {
            Release();
            throw new InvalidOperationException("mGBA could not start this game.");
        }
        loaded = true;
        // A save being continued goes into the core's save memory before the first frame.
        if (save is { Length: > 0 } && retro_get_memory_data(0) is var memory && memory != IntPtr.Zero)
            Marshal.Copy(save, 0, memory, Math.Min(save.Length, (int)retro_get_memory_size(0)));
    }

    public void RunFrame() { if (loaded) retro_run(); }

    /// <summary>A copy of the game's save memory as the core holds it now, or null when the game has none.</summary>
    public byte[]? SaveMemory()
    {
        if (!loaded) return null;
        var size = (int)retro_get_memory_size(0);
        var data = retro_get_memory_data(0);
        if (size <= 0 || data == IntPtr.Zero) return null;
        var copy = new byte[size];
        Marshal.Copy(data, copy, 0, size);
        return copy;
    }

    public void Unload()
    {
        if (loaded) { retro_unload_game(); retro_deinit(); loaded = false; }
        Release();
    }

    private static void Release()
    {
        if (rom.IsAllocated) rom.Free();
        if (systemDirectory != IntPtr.Zero) { Marshal.FreeCoTaskMem(systemDirectory); systemDirectory = IntPtr.Zero; }
        if (romPath != IntPtr.Zero) { Marshal.FreeCoTaskMem(romPath); romPath = IntPtr.Zero; }
        pressed = 0;
        Audio.Clear();
    }

    // ---------- callbacks from the core (main thread, inside retro_run) ----------

    [UnmanagedCallersOnly]
    private static byte Environment(uint command, IntPtr data)
    {
        switch (command)
        {
            case 9: // GET_SYSTEM_DIRECTORY: a private scratch folder (no BIOS there, so mGBA uses its built-in one)
            case 31: // GET_SAVE_DIRECTORY
                *(IntPtr*)data = systemDirectory;
                return 1;
            case 10: // SET_PIXEL_FORMAT: this build of the core always asks for RGB565
                return *(int*)data == 2 ? (byte)1 : (byte)0;
            case 17: // GET_VARIABLE_UPDATE
                *(byte*)data = 0;
                return 1;
            default:
                return 0; // options, logging, rumble, sensors, bitmasks: not offered, so the core uses its defaults
        }
    }

    [UnmanagedCallersOnly]
    private static void Video(IntPtr data, uint width, uint height, nuint pitch)
    {
        if (data == IntPtr.Zero) return; // duplicate frame
        int w = (int)width, h = (int)height;
        if (Frame.Length != w * h * 4) { Frame = new byte[w * h * 4]; Width = w; Height = h; }
        var source = (byte*)data;
        fixed (byte* target = Frame)
            for (var y = 0; y < h; y++)
            {
                var row = (ushort*)(source + y * (long)pitch);
                var o = target + y * w * 4;
                for (var x = 0; x < w; x++)
                {
                    var p = row[x];
                    int r = (p >> 11) & 0x1f, g = (p >> 5) & 0x3f, b = p & 0x1f;
                    o[0] = (byte)((r << 3) | (r >> 2)); o[1] = (byte)((g << 2) | (g >> 4)); o[2] = (byte)((b << 3) | (b >> 2)); o[3] = 255;
                    o += 4;
                }
            }
    }

    [UnmanagedCallersOnly] private static void Sample(short left, short right) { short* pair = stackalloc short[2] { left, right }; Audio.Write(pair, 1); }
    [UnmanagedCallersOnly] private static nuint Samples(short* data, nuint frames) { Audio.Write(data, (int)frames); return frames; }
    [UnmanagedCallersOnly] private static void Poll() { }
    [UnmanagedCallersOnly]
    private static short State(uint port, uint device, uint index, uint id) =>
        port == 0 && device == 1 && id < 16 && (pressed & (1 << (int)id)) != 0 ? (short)1 : (short)0;
}
