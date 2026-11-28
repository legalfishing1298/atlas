using System.Security.Cryptography;
using System.Text.Json;

namespace Atlas.Mobile;

/// <summary>A registered game file, in the shape apps/desktop/src-tauri/src/game_library.rs stores and the page reads.</summary>
public sealed record RegisteredGame(string Id, string Title, string Console, string Format, string GameCode, int Revision, long Bytes, string Path);

/// <summary>
/// The desktop game library's header rules (game_library.rs <c>inspect</c>, launcher.rs <c>validate_nds_header</c>), for
/// files the user picks on iPhone. iOS hands Atlas a copy, so the game is kept inside Atlas's own data under its hash.
/// </summary>
public sealed class GameLibrary(string dataDirectory)
{
    public const long MaxGame = 512L * 1024 * 1024;
    private string Registry => System.IO.Path.Combine(dataDirectory, "device-config", "rom-library.json");
    private string Games => System.IO.Path.Combine(dataDirectory, "games");

    private static string Printable(ReadOnlySpan<byte> bytes)
    {
        var chars = new List<char>();
        foreach (var b in bytes) { if (b == 0) break; chars.Add(b is >= 0x21 and <= 0x7e or 0x20 ? (char)b : '?'); }
        return new string(chars.ToArray()).Trim();
    }

    public static bool ValidNdsHeader(ReadOnlySpan<byte> header, long size)
    {
        ushort crc = 0xffff;
        foreach (var b in header[..0x15e]) { crc ^= b; for (var i = 0; i < 8; i++) crc = (ushort)((crc & 1) != 0 ? (crc >> 1) ^ 0xa001 : crc >> 1); }
        if (crc != BitConverter.ToUInt16(header[0x15e..0x160])) return false;
        foreach (var (offset, length) in new[] { (0x20, 0x2c), (0x30, 0x3c) })
        {
            long start = BitConverter.ToUInt32(header[offset..(offset + 4)]), bytes = BitConverter.ToUInt32(header[length..(length + 4)]);
            if (start < 0x160 || bytes == 0 || start + bytes > size) return false;
        }
        foreach (var b in header[12..16]) if (!char.IsAsciiLetterOrDigit((char)b)) return false;
        return true;
    }

    /// <summary>Identifies a game from its header, or explains why it is not one Atlas can register.</summary>
    public static (string Console, string Format, string Title, string Code, int Revision) Identify(ReadOnlySpan<byte> header, long size)
    {
        if (size < 0x160 || size > MaxGame) throw new InvalidOperationException("Choose a regular GB/GBC/GBA/DS game file no larger than 512 MiB.");
        (string, string, string, string, int) found;
        byte gbaSum = 0; foreach (var b in header[0xa0..0xbd]) gbaSum -= b;
        byte gbSum = 0; foreach (var b in header[0x134..0x14d]) gbSum = (byte)(gbSum - b - 1);
        if (ValidNdsHeader(header, size)) found = ("Nintendo DS", "nds", Printable(header[..12]), Printable(header[12..16]), header[0x1e]);
        else if (header[0xb2] == 0x96 && size <= 32 * 1024 * 1024 && (byte)(gbaSum - 0x19) == header[0xbd])
            found = ("Game Boy Advance", "gba", Printable(header[0xa0..0xac]), Printable(header[0xac..0xb0]), header[0xbc]);
        else if (size <= 8 * 1024 * 1024 && gbSum == header[0x14d])
        {
            var color = (header[0x143] & 0x80) != 0;
            found = (color ? "Game Boy Color" : "Game Boy", color ? "gbc" : "gb", Printable(header[0x134..(color ? 0x143 : 0x144)]), "", header[0x14c]);
        }
        else throw new InvalidOperationException("No supported game header was found. Choose an unpacked GB/GBC/GBA/DS ROM, not a save, archive or emulator state.");
        if (found.Item3.Length == 0) throw new InvalidOperationException("The game header has no title.");
        return found;
    }

    /// <summary>The Pokémon game a header names (RegisteredGame::pokemon_game), or null.</summary>
    public static string? PokemonGame(RegisteredGame game)
    {
        var code = game.GameCode.Length >= 3 ? game.GameCode[..3] : "";
        return (game.Format, code, game.Title) switch
        {
            ("gba", "BPR", _) => "FireRed", ("gba", "BPG", _) => "LeafGreen", ("gba", "BPE", _) => "Emerald",
            ("gba", "AXV", _) => "Ruby", ("gba", "AXP", _) => "Sapphire",
            ("nds", "ADA", _) => "Diamond", ("nds", "APA", _) => "Pearl", ("nds", "CPU", _) => "Platinum",
            ("nds", "IPK", _) => "HeartGold", ("nds", "IPG", _) => "SoulSilver", ("nds", "IRB", _) => "Black",
            ("nds", "IRA", _) => "White", ("nds", "IRE", _) => "Black 2", ("nds", "IRD", _) => "White 2",
            ("gb" or "gbc", _, "POKEMON RED") => "Red", ("gb" or "gbc", _, "POKEMON BLUE") => "Blue",
            ("gb" or "gbc", _, var t) when t.StartsWith("POKEMON YELLOW", StringComparison.Ordinal) => "Yellow",
            ("gb" or "gbc", _, "POKEMON_GLD") => "Gold", ("gb" or "gbc", _, "POKEMON_SLV") => "Silver",
            ("gb" or "gbc", _, var t) when t.StartsWith("PM_CRYSTAL", StringComparison.Ordinal) => "Crystal",
            _ => null,
        };
    }

    /// <summary>
    /// The library with each game's full path. iOS may move the app's data folder between installs, so the file stores
    /// only the name inside games/; older absolute entries are re-rooted the same way.
    /// </summary>
    public List<RegisteredGame> Read()
    {
        if (!File.Exists(Registry)) return [];
        var stored = JsonSerializer.Deserialize<List<RegisteredGame>>(File.ReadAllBytes(Registry), HostGateway.Json) ?? [];
        return stored.Select(g => g with { Path = System.IO.Path.Combine(Games, System.IO.Path.GetFileName(g.Path)) }).ToList();
    }

    /// <summary>The page's LibraryGame list. No save plays from a game on iPhone until in-app gameplay exists.</summary>
    public IEnumerable<object> List() => Read().Select(g => new
    {
        g.Id, g.Title, g.Console, g.Format, g.GameCode, g.Revision, g.Bytes, path = System.IO.Path.GetFileName(g.Path),
        game = PokemonGame(g), found = File.Exists(g.Path), saves = Array.Empty<string>(),
    });

    /// <summary>
    /// Checks and keeps a picked game file. <paramref name="incoming"/> is the system's private copy; it is moved into
    /// Atlas's games folder only after its header checks pass. Same content registers once.
    /// </summary>
    public RegisteredGame Add(string incoming)
    {
        var info = new FileInfo(incoming);
        if (!info.Exists) throw new InvalidOperationException("The chosen game could not be read.");
        var size = info.Length;
        var header = new byte[0x160];
        string id;
        using (var stream = File.OpenRead(incoming))
        {
            if (size < 0x160) throw new InvalidOperationException("Choose a regular GB/GBC/GBA/DS game file no larger than 512 MiB.");
            stream.ReadExactly(header);
            Identify(header, size);
            stream.Position = 0;
            id = Convert.ToHexStringLower(SHA256.HashData(stream));
        }
        var (console, format, title, code, revision) = Identify(header, size);
        System.IO.Directory.CreateDirectory(Games);
        var kept = System.IO.Path.Combine(Games, $"{id}.{format}");
        if (!File.Exists(kept)) { var temporary = kept + ".tmp"; File.Copy(incoming, temporary, true); File.Move(temporary, kept); }
        var game = new RegisteredGame(id, title, console, format, code, revision, size, kept);
        var games = Read();
        var at = games.FindIndex(g => g.Id == id);
        if (at >= 0) games[at] = game; else games.Add(game);
        System.IO.Directory.CreateDirectory(System.IO.Path.GetDirectoryName(Registry)!);
        var staged = Registry + ".tmp";
        var relative = games.Select(g => g with { Path = "games/" + System.IO.Path.GetFileName(g.Path) }).ToList();
        File.WriteAllBytes(staged, JsonSerializer.SerializeToUtf8Bytes(relative, new JsonSerializerOptions(HostGateway.Json) { WriteIndented = true }));
        File.Move(staged, Registry, true);
        return game;
    }
}
