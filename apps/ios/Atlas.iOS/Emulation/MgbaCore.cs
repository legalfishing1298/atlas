using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;

namespace Atlas.iOS.Emulation;

/// <summary>
/// mGBA 0.10.5's own libretro core (upstream/mgba, MPL-2.0), statically linked into the app (apps/ios/mgba builds it).
/// One game at a time, driven from the main thread. Nothing here reads or writes Atlas's collection: the caller gets the
/// in-game save memory and decides what to do with it.
/// </summary>
public static unsafe class MgbaCore
{
    private const string Lib = "__Internal";
    public const int SampleRate = 32768;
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

    /// <summary>Joypad buttons in libretro order (RETRO_DEVICE_ID_JOYPAD_*).</summary>
    public enum Button { B = 0, Select = 2, Start = 3, Up = 4, Down = 5, Left = 6, Right = 7, A = 8, L = 10, R = 11 }

    private static int pressed;
    private static IntPtr systemDirectory;
    private static GCHandle rom;
    private static IntPtr romPath;
    private static bool loaded;

    /// <summary>The latest frame as RGBA bytes (width × height × 4), redrawn by the core during <see cref="RunFrame"/>.</summary>
    public static byte[] Frame { get; private set; } = [];
    public static int Width { get; private set; }
    public static int Height { get; private set; }
    /// <summary>Interleaved stereo 16-bit samples produced by the core, consumed by the audio output.</summary>
    public static readonly AudioRing Audio = new(SampleRate);

    public static void SetButton(Button button, bool down)
    {
        var bit = 1 << (int)button;
        if (down) pressed |= bit; else pressed &= ~bit;
    }

    public static void Load(byte[] game, string name, string scratch)
    {
        if (loaded) throw new InvalidOperationException("A game is already running.");
        Directory.CreateDirectory(scratch);
        systemDirectory = Marshal.StringToCoTaskMemUTF8(scratch);
        romPath = Marshal.StringToCoTaskMemUTF8(Path.Combine(scratch, name));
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
    }

    public static void RunFrame() { if (loaded) retro_run(); }

    /// <summary>A copy of the game's save memory as the core holds it now, or null when the game has none.</summary>
    public static byte[]? SaveMemory()
    {
        if (!loaded) return null;
        var size = (int)retro_get_memory_size(0);
        var data = retro_get_memory_data(0);
        if (size <= 0 || data == IntPtr.Zero) return null;
        var copy = new byte[size];
        Marshal.Copy(data, copy, 0, size);
        return copy;
    }

    public static void Unload()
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

/// <summary>A small lock-protected ring of stereo samples between the core (writer) and the audio queue (reader).</summary>
public sealed unsafe class AudioRing(int sampleRate)
{
    private readonly short[] buffer = new short[sampleRate / 2 * 2]; // half a second of stereo
    private int read, count;
    private readonly object gate = new();

    public void Write(short* samples, int frames)
    {
        lock (gate)
            for (var i = 0; i < frames * 2; i++)
            {
                if (count == buffer.Length) { read = (read + 1) % buffer.Length; count--; } // drop the oldest when full
                buffer[(read + count) % buffer.Length] = samples[i];
                count++;
            }
    }

    /// <summary>Fills <paramref name="target"/> with stereo samples, padding with silence when the core is behind.</summary>
    public void Read(Span<short> target)
    {
        lock (gate)
            for (var i = 0; i < target.Length; i++)
            {
                if (count == 0) { target[i] = 0; continue; }
                target[i] = buffer[read];
                read = (read + 1) % buffer.Length; count--;
            }
    }

    public void Clear() { lock (gate) { read = 0; count = 0; } }
}
