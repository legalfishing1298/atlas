namespace Atlas.iOS.Emulation;

/// <summary>The buttons the touch controls offer; each core maps them to its own input.</summary>
public enum GameButton { A, B, X, Y, L, R, Start, Select, Up, Down, Left, Right }

/// <summary>One screen of the last frame, as RGBA bytes.</summary>
public sealed record GameScreen(byte[] Rgba, int Width, int Height);

/// <summary>An emulator compiled into the app (mGBA, melonDS), driven one frame at a time from the main thread.</summary>
public interface IGameCore
{
    int SampleRate { get; }
    bool HasTouch { get; }
    bool HasXY { get; }
    AudioRing Audio { get; }
    /// <summary>Screens in display order (DS: top, then the touch screen).</summary>
    IReadOnlyList<GameScreen> Screens { get; }
    /// <summary>Starts the game file at <paramref name="gamePath"/>; 3DS games are too large to read into memory.</summary>
    void Load(string gamePath, byte[]? save, string scratch);
    void RunFrame();
    void SetButton(GameButton button, bool down);
    /// <summary>Touch on the last screen, in its own pixels.</summary>
    void SetTouch(bool down, int x, int y);
    /// <summary>A copy of the in-game save memory now, or null when the game has none.</summary>
    byte[]? SaveMemory();
    void Unload();
}

/// <summary>A small lock-protected ring of stereo samples between a core (writer) and the audio queue (reader).</summary>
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
