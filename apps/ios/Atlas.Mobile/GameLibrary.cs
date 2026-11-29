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

    /// <summary>A 3DS game card holds at most 4 GiB (azahar.rs MAX_ROM).</summary>
    public const long Max3ds = 4L * 1024 * 1024 * 1024;

    /// <summary>Pokémon X to Ultra Moon by title ID (azahar.rs TITLES).</summary>
    public static readonly IReadOnlyDictionary<ulong, string> Titles3ds = new Dictionary<ulong, string>
    {
        [0x0004_0000_0005_5D00] = "X", [0x0004_0000_0005_5E00] = "Y", [0x0004_0000_0011_C400] = "Omega Ruby", [0x0004_0000_0011_C500] = "Alpha Sapphire",
        [0x0004_0000_0016_4800] = "Sun", [0x0004_0000_0017_5E00] = "Moon", [0x0004_0000_001B_5000] = "Ultra Sun", [0x0004_0000_001B_5100] = "Ultra Moon",
    };

    public static bool Is3ds(ReadOnlySpan<byte> header) => header.Length >= 0x104 && header[0x100..0x104].SequenceEqual("NCSD"u8) || header.Length >= 0x104 && header[0x100..0x104].SequenceEqual("NCCH"u8);

    /// <summary>A decrypted Pokémon X to Ultra Moon file (azahar.rs inspect): the game partition's header names the title.</summary>
    public static (string Console, string Format, string Title, string Code, int Revision) Identify3ds(Stream file)
    {
        if (file.Length > Max3ds) throw new InvalidOperationException("A 3DS game file is at most 4 GiB.");
        var outer = new byte[0x200];
        file.Position = 0; file.ReadExactly(outer);
        long start = outer.AsSpan(0x100, 4).SequenceEqual("NCSD"u8) ? BitConverter.ToUInt32(outer, 0x120) * 0x200L : 0;
        var game = new byte[0x200];
        if (start + game.Length > file.Length) throw new InvalidOperationException("The 3DS game file is truncated.");
        file.Position = start; file.ReadExactly(game);
        if (!game.AsSpan(0x100, 4).SequenceEqual("NCCH"u8)) throw new InvalidOperationException("The 3DS game file has no game partition.");
        if ((game[0x18F] & 0x04) == 0) throw new InvalidOperationException("This 3DS game file is encrypted. Atlas holds no keys: use a decrypted dump of your own game.");
        var title = BitConverter.ToUInt64(game, 0x118);
        if (!Titles3ds.TryGetValue(title, out var name)) throw new InvalidOperationException("Atlas only knows Pokémon X to Ultra Moon among 3DS games.");
        return ("Nintendo 3DS", "3ds", name, title.ToString("X16"), game[0x112]);
    }

    /// <summary>Switch games by title ID, PKHeX's name and the save file the game keeps (eden.rs TITLES).</summary>
    public static readonly (ulong Title, string Game, string File)[] SwitchTitles =
    [
        (0x0100_03F0_03A3_4000, "Let's Go, Pikachu!", "savedata.bin"), (0x0100_1870_03A3_6000, "Let's Go, Eevee!", "savedata.bin"),
        (0x0100_ABF0_0896_8000, "Sword", "main"), (0x0100_8DB0_08C2_C000, "Shield", "main"),
        (0x0100_0000_11D9_0000, "Brilliant Diamond", "SaveData.bin"), (0x0100_18E0_11D9_2000, "Shining Pearl", "SaveData.bin"),
        (0x0100_1F50_10DF_A000, "Legends: Arceus", "main"), (0x0100_A3D0_08C5_C000, "Scarlet", "main"),
        (0x0100_8F60_08C5_E000, "Violet", "main"), (0x0100_F430_08C4_4000, "Legends: Z-A", "main"),
    ];
    public const long MaxSwitch = 64L * 1024 * 1024 * 1024;
    private static string Plain(string text) => new string(text.Where(char.IsAsciiLetterOrDigit).ToArray()).ToLowerInvariant();
    public static string? SwitchSaveFile(string game) => SwitchTitles.Where(t => Plain(t.Game) == Plain(game)).Select(t => t.File).FirstOrDefault();

    /// <summary>
    /// An .nsp or .xci (eden.rs format_of and game_from_filename): Switch files cannot be read inside, so the game is the
    /// one Pokémon title named, by name or title ID, in the file name.
    /// </summary>
    public static (string Console, string Format, string Title, string Code, int Revision)? IdentifySwitch(ReadOnlySpan<byte> header, long size, string fileName)
    {
        string? format = header[..4].SequenceEqual("PFS0"u8) ? "nsp" : header.Length >= 0x104 && header[0x100..0x104].SequenceEqual("HEAD"u8) ? "xci" : null;
        if (format is null) return null;
        if (size > MaxSwitch) throw new InvalidOperationException("A Switch game file is at most 64 GiB.");
        var name = Plain(fileName);
        var found = SwitchTitles.Where(t => name.Contains(t.Title.ToString("x16")) || name.Contains(Plain(t.Game))).ToList();
        if (found.Count != 1) throw new InvalidOperationException("Switch game files can’t be read inside. Put the Pokémon game’s name (or title ID) in the file name, one game only.");
        return ("Nintendo Switch", format, found[0].Game, found[0].Title.ToString("X16"), 0);
    }

    /// <summary>A GameCube disc image is at most 2 GiB (dolphin.rs MAX_DISC).</summary>
    public const long MaxDisc = 2L * 1024 * 1024 * 1024;

    /// <summary>Every disc image Dolphin opens for GameCube games (dolphin.rs EXTENSIONS).</summary>
    public static readonly string[] DiscFormats = ["iso", "gcm", "rvz", "wia", "gcz", "ciso", "tgc"];

    /// <summary>
    /// The disc header of a GameCube image (dolphin.rs disc and disc_in): plain, or after a 0x58-byte RVZ or WIA header,
    /// in CISO block 0 at 0x8000, after a TGC header, or in GCZ block 0 (zlib unless its pointer's top bit is set).
    /// </summary>
    public static (byte[] Disc, string Format)? DiscHeader(Stream file)
    {
        byte[] Read(long offset, int length)
        {
            var bytes = new byte[length];
            file.Position = offset;
            file.ReadExactly(bytes);
            return bytes;
        }
        if (file.Length < 0xB8) return null;
        var header = Read(0, 0xB8);
        var magic = header.AsSpan(0, 4);
        if (magic.SequenceEqual("RVZ\x01"u8)) return (header[0x58..0xB8], "rvz");
        if (magic.SequenceEqual("WIA\x01"u8)) return (header[0x58..0xB8], "wia");
        if (header.AsSpan(0x1C, 4).SequenceEqual(new byte[] { 0xC2, 0x33, 0x9F, 0x3D })) return (header[..0x60], "iso");
        if (magic.SequenceEqual("CISO"u8) && header[8] == 1 && file.Length >= 0x8060) return (Read(0x8000, 0x60), "ciso");
        if (magic.SequenceEqual(new byte[] { 0xAE, 0x0F, 0x38, 0xA2 }))
        {
            long start = System.Buffers.Binary.BinaryPrimitives.ReadUInt32BigEndian(header.AsSpan(8));
            return start + 0x60 <= file.Length ? (Read(start, 0x60), "tgc") : null;
        }
        if (BitConverter.ToUInt32(header, 0) == 0xB10BC001)
        {
            var (blockSize, blocks) = (BitConverter.ToUInt32(header, 24), (long)BitConverter.ToUInt32(header, 28));
            if (blocks == 0 || blockSize < 0x60 || blockSize > 64 * 1024 * 1024) return null;
            var pointers = Read(32, 16);
            var first = BitConverter.ToUInt64(pointers, 0);
            var offset = 32 + blocks * 12 + (long)(first & ~(1UL << 63));
            if ((first & (1UL << 63)) != 0) return (Read(offset, 0x60), "gcz");
            var next = blocks > 1 ? BitConverter.ToUInt64(pointers, 8) & ~(1UL << 63) : BitConverter.ToUInt64(header, 8);
            var length = (int)Math.Min((long)(next - first), blockSize * 2L);
            using var zlib = new System.IO.Compression.ZLibStream(new MemoryStream(Read(offset, length)), System.IO.Compression.CompressionMode.Decompress);
            var disc = new byte[0x60];
            zlib.ReadExactly(disc);
            return (disc, "gcz");
        }
        return null;
    }

    /// <summary>Colosseum or XD in any GameCube disc format, or null when the file is not a GameCube disc.</summary>
    public static (string Console, string Format, string Title, string Code, int Revision)? IdentifyDisc(Stream file)
    {
        if (DiscHeader(file) is not var (disc, format) || !disc.AsSpan(0x1C, 4).SequenceEqual(new byte[] { 0xC2, 0x33, 0x9F, 0x3D })) return null;
        if (file.Length > MaxDisc) throw new InvalidOperationException("A GameCube disc image is at most 2 GiB.");
        var code = System.Text.Encoding.ASCII.GetString(disc, 0, 4);
        if (code[3] is not ('E' or 'P' or 'J') || !(code.StartsWith("GC6") || code.StartsWith("GXX")))
            throw new InvalidOperationException("Atlas only knows Pokémon Colosseum and XD among GameCube discs.");
        return ("GameCube", format, Printable(disc.AsSpan(0x20)), code, disc[7]);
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
        if (game.Format is "nsp" or "xci") return SwitchTitles.Where(t => t.Title.ToString("X16") == game.GameCode).Select(t => t.Game).FirstOrDefault();
        if (DiscFormats.Contains(game.Format)) return code == "GC6" ? "Colosseum" : code == "GXX" ? "XD: Gale of Darkness" : null;
        if (game.Format == "3ds") return ulong.TryParse(game.GameCode, System.Globalization.NumberStyles.HexNumber, null, out var t) && Titles3ds.TryGetValue(t, out var n) ? n : null;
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

    /// <summary>The page's LibraryGame list, with the managed saves that play from each game.</summary>
    public IEnumerable<object> List()
    {
        var links = Links();
        return Read().Select(g => new
        {
            g.Id, g.Title, g.Console, g.Format, g.GameCode, g.Revision, g.Bytes, path = System.IO.Path.GetFileName(g.Path),
            game = PokemonGame(g), found = File.Exists(g.Path), saves = links.Where(l => l.Value == g.Id).Select(l => l.Key).ToArray(),
        });
    }

    private string LinkFile => System.IO.Path.Combine(dataDirectory, "device-config", "save-games.json");

    /// <summary>Which library game each managed save plays from (save id → game id), as desktop's games.json does by path.</summary>
    public Dictionary<string, string> Links() =>
        File.Exists(LinkFile) ? JsonSerializer.Deserialize<Dictionary<string, string>>(File.ReadAllBytes(LinkFile)) ?? [] : [];

    public void Link(string saveId, string gameId)
    {
        var links = Links();
        links[saveId] = gameId;
        System.IO.Directory.CreateDirectory(System.IO.Path.GetDirectoryName(LinkFile)!);
        File.WriteAllBytes(LinkFile + ".tmp", JsonSerializer.SerializeToUtf8Bytes(links));
        File.Move(LinkFile + ".tmp", LinkFile, true);
    }

    /// <summary>Whether a save named for <paramref name="saveGame"/> ("X", or "FireRed / LeafGreen") is for <paramref name="game"/> (launcher.rs same_game).</summary>
    public static bool SameGame(string saveGame, string game)
    {
        var g = Plain(game);
        return saveGame.Split('/').Select(Plain).Any(s => s.Length > 0 && (s == g || g.StartsWith(s) || s.StartsWith(g)));
    }

    /// <summary>
    /// Links each save that plays from no game yet to the one library game for the same game (launcher.rs link_unlinked).
    /// Two files for that game, or none, leave it for the player.
    /// </summary>
    public int LinkUnlinked(IEnumerable<(string Id, string? Game)> saves)
    {
        var links = Links();
        var games = Read();
        var count = 0;
        foreach (var (id, game) in saves)
        {
            if (links.ContainsKey(id) || game is null) continue;
            var matching = games.Where(g => PokemonGame(g) is { } name && SameGame(game, name)).ToList();
            if (matching.Count == 1) { Link(id, matching[0].Id); count++; }
        }
        return count;
    }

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
        (string Console, string Format, string Title, string Code, int Revision) found;
        using (var stream = File.OpenRead(incoming))
        {
            if (size < 0x160) throw new InvalidOperationException("Choose a regular GB/GBC/GBA/DS game file no larger than 512 MiB.");
            stream.ReadExactly(header);
            found = Is3ds(header) ? Identify3ds(stream)
                : IdentifySwitch(header, size, System.IO.Path.GetFileNameWithoutExtension(incoming)) ?? IdentifyDisc(stream) ?? Identify(header, size);
            stream.Position = 0;
            id = Convert.ToHexStringLower(SHA256.HashData(stream));
        }
        var (console, format, title, code, revision) = found;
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
