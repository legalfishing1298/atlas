using System.Runtime.InteropServices;

namespace Atlas.iOS.Emulation;

/// <summary>
/// melonDS 1.1 (upstream/melonDS, GPL-3.0), interpreter only, statically linked with Atlas's front end
/// (apps/ios/melonds/AtlasMelonDS.cpp). Built-in BIOS and generated firmware; the game starts by direct boot.
/// </summary>
public sealed unsafe class MelonCore : IGameCore
{
    private const string Lib = "__Internal";
    private const int Rate = 48000;
    [DllImport(Lib)] private static extern int amds_load(byte* rom, uint romLength, byte* save, uint saveLength, [MarshalAs(UnmanagedType.LPUTF8Str)] string scratch, int sampleRate);
    [DllImport(Lib)] private static extern void amds_run_frame(uint keys, int touching, int x, int y);
    [DllImport(Lib)] private static extern uint* amds_screen(int which);
    [DllImport(Lib)] private static extern int amds_read_audio(short* output, int maxFrames);
    [DllImport(Lib)] private static extern byte* amds_save(out uint length);
    [DllImport(Lib)] private static extern void amds_unload();

    private uint keys;
    private bool touching, loaded;
    private int touchX, touchY;
    private readonly GameScreen top = new(new byte[256 * 192 * 4], 256, 192);
    private readonly GameScreen bottom = new(new byte[256 * 192 * 4], 256, 192);
    private readonly short[] audioBuffer = new short[4096 * 2];

    public int SampleRate => Rate;
    public bool HasTouch => true;
    public bool HasXY => true;
    public AudioRing Audio { get; } = new(Rate);
    public IReadOnlyList<GameScreen> Screens => [top, bottom];

    /// <summary>DS key bits: A, B, Select, Start, Right, Left, Up, Down, R, L, X, Y.</summary>
    private static int Bit(GameButton button) => button switch
    {
        GameButton.A => 0, GameButton.B => 1, GameButton.Select => 2, GameButton.Start => 3, GameButton.Right => 4,
        GameButton.Left => 5, GameButton.Up => 6, GameButton.Down => 7, GameButton.R => 8, GameButton.L => 9,
        GameButton.X => 10, GameButton.Y => 11, _ => -1,
    };

    public void Load(string gamePath, byte[]? save, string scratch)
    {
        var game = File.ReadAllBytes(gamePath);
        if (loaded) throw new InvalidOperationException("A game is already running.");
        Directory.CreateDirectory(scratch);
        int result;
        fixed (byte* rom = game)
        fixed (byte* saved = save)
            result = amds_load(rom, (uint)game.Length, saved, (uint)(save?.Length ?? 0), scratch, Rate);
        if (result != 0) throw new InvalidOperationException("melonDS could not start this game.");
        loaded = true;
    }

    public void SetButton(GameButton button, bool down)
    {
        var bit = Bit(button);
        if (bit < 0) return;
        if (down) keys |= 1u << bit; else keys &= ~(1u << bit);
    }

    public void SetTouch(bool down, int x, int y) { touching = down; touchX = Math.Clamp(x, 0, 255); touchY = Math.Clamp(y, 0, 191); }

    public void RunFrame()
    {
        if (!loaded) return;
        amds_run_frame(keys, touching ? 1 : 0, touchX, touchY);
        Copy(amds_screen(0), top.Rgba);
        Copy(amds_screen(1), bottom.Rgba);
        fixed (short* samples = audioBuffer)
        {
            var frames = amds_read_audio(samples, audioBuffer.Length / 2);
            if (frames > 0) Audio.Write(samples, frames);
        }
    }

    /// <summary>melonDS pixels are 0xAARRGGBB words (BGRA bytes); the layer wants RGBA.</summary>
    private static void Copy(uint* source, byte[] target)
    {
        if (source == null) return;
        fixed (byte* o = target)
            for (var i = 0; i < 256 * 192; i++)
            {
                var p = source[i];
                o[i * 4] = (byte)(p >> 16); o[i * 4 + 1] = (byte)(p >> 8); o[i * 4 + 2] = (byte)p; o[i * 4 + 3] = 255;
            }
    }

    public byte[]? SaveMemory()
    {
        if (!loaded) return null;
        var data = amds_save(out var length);
        if (data == null || length == 0) return null;
        return new ReadOnlySpan<byte>(data, (int)length).ToArray();
    }

    public void Unload() { if (loaded) { amds_unload(); loaded = false; } keys = 0; touching = false; Audio.Clear(); }
}
