using System.Text.Json;

namespace Atlas.Mobile;

/// <summary>
/// Bundled art (all of <c>art/</c>, private use; see art/README.md), read with the desktop's rules:
/// <c>pokesprite.rs</c> (PokéSprite through map.json only), <c>read_sprite</c> and <c>read_game_icon</c> in main.rs.
/// Every file is returned as a data URI; paths that leave the art folder or are not images are refused.
/// </summary>
public sealed class ArtStore(string artRoot)
{
    private readonly Lazy<JsonElement?> map = new(() =>
    {
        try { return JsonDocument.Parse(File.ReadAllBytes(Path.Combine(artRoot, "pokesprite", "map.json"))).RootElement.Clone(); }
        catch (IOException) { return null; }
    });

    private static string? Text(JsonElement? value) => value is { ValueKind: JsonValueKind.String } v ? v.GetString() : null;
    private static JsonElement? Get(JsonElement? value, string name) =>
        value is { ValueKind: JsonValueKind.Object } v && v.TryGetProperty(name, out var child) ? child : null;

    /// <summary>The file map.json names for this identifier, relative to art/pokesprite; same cases as pokesprite::resolve.</summary>
    public static string? Resolve(JsonElement map, string kind, string key)
    {
        switch (kind)
        {
            case "pokemon":
                var parts = key.Split(':');
                if (parts.Length < 3) return null;
                var entry = Get(Get(map, "species"), parts[0]);
                var slug = Text(Get(entry, "slug"));
                if (slug is null) return null;
                var female = parts[2] == "1" && Get(entry, "female") is { ValueKind: JsonValueKind.True };
                return $"pokemon/{(parts[1] == "1" ? "shiny/" : "")}{(female ? "female/" : "")}{slug}.png";
            case "ribbon":
                var split = key.IndexOf(':');
                var ribbon = Get(Get(map, "ribbons"), split < 0 ? key : key[..split]);
                return split < 0 ? Text(Get(ribbon, "file")) : Text(Get(Get(Get(ribbon, "tiers"), key[(split + 1)..]), "file"));
            case "origin": return Text(Get(Get(Get(map, "origins"), key), "file"));
            case "ball": return Text(Get(Get(map, "balls"), key));
            case "item": return Text(Get(Get(map, "items"), key));
            default: return null;
        }
    }

    public string? PokeSpriteIcon(string kind, string key)
    {
        if (map.Value is not { } m || Resolve(m, kind, key) is not { } relative) return null;
        if (!Contained(relative) || !relative.EndsWith(".png", StringComparison.Ordinal)) return null;
        return DataUri(Path.Combine(artRoot, "pokesprite", relative), 262_144);
    }

    /// <summary>The bundled PokeAPI-style sprite folder (art/sprites/pokemon), as the desktop's load_sprite_root finds it.</summary>
    public string? SpriteRoot =>
        new[] { "", "pokemon", "sprites/pokemon", "sprites/pokemon/other/home" }
            .Select(sub => Path.Combine(artRoot, "sprites", sub))
            .FirstOrDefault(root => File.Exists(Path.Combine(root, "1.png")));

    public object SpritePackStatus()
    {
        var root = SpriteRoot;
        return new { configured = root is not null, name = root is null ? null : Path.GetFileName(Path.GetDirectoryName(root)) };
    }

    /// <summary>Same candidates and exactness as read_sprite in main.rs.</summary>
    public object? PokemonSprite(int species, int form, bool shiny, int gender)
    {
        if (species is <= 0 or > 2000 || SpriteRoot is not { } root) return null;
        var folder = shiny ? Path.Combine(root, "shiny") : root;
        var candidates = new List<(string Path, bool Exact)>();
        if (form != 0)
            foreach (var name in new[] { $"{species}-form-{form}.png", $"{species}-{form}.png", $"{species}_{form}.png" })
            {
                if (gender == 1) candidates.Add((Path.Combine(folder, "female", name), true));
                candidates.Add((Path.Combine(folder, name), true));
            }
        if (gender == 1) candidates.Add((Path.Combine(folder, "female", $"{species}.png"), form == 0));
        candidates.Add((Path.Combine(folder, $"{species}.png"), form == 0));
        foreach (var (path, exact) in candidates)
            if (File.Exists(path))
                return DataUri(path, 1_048_576) is { } source && source.StartsWith("data:image/png", StringComparison.Ordinal) ? new { source, exact }
                    : throw new InvalidOperationException("Sprite must be a PNG no larger than 1 MiB.");
        return null;
    }

    /// <summary>"240px-Let's_Go_Eevee_Icon.jpg" and "Let's Go, Eevee!" both reduce to "letsgoeevee" (icon_key in main.rs).</summary>
    public static string IconKey(string name)
    {
        name = name.ToLowerInvariant();
        if (name.StartsWith("240px-", StringComparison.Ordinal)) name = name[6..];
        if (name.EndsWith("_icon", StringComparison.Ordinal)) name = name[..^5];
        return new string(name.Where(c => c is (>= 'a' and <= 'z') or (>= '0' and <= '9')).ToArray());
    }

    public string? GameIcon(string game)
    {
        var folder = Path.Combine(artRoot, "game-icons");
        if (!System.IO.Directory.Exists(folder)) return null;
        var files = System.IO.Directory.GetFiles(folder);
        // A save that fits either of a pair is named for both; use the first with an icon.
        foreach (var key in game.Split('/').Select(g => IconKey(g.Trim())).Where(k => k.Length > 0))
            if (files.FirstOrDefault(f => IconKey(Path.GetFileNameWithoutExtension(f)) == key) is { } file)
                return DataUri(file, 1_048_576);
        return null;
    }

    private static bool Contained(string relative) =>
        !Path.IsPathRooted(relative) && relative.Split('/').All(part => part.Length > 0 && part != "." && part != "..");

    private static string? DataUri(string path, long limit)
    {
        var info = new FileInfo(path);
        if (!info.Exists || info.Length > limit) return null;
        var bytes = File.ReadAllBytes(path);
        var kind = bytes.AsSpan().StartsWith((byte[])[0x89, (byte)'P', (byte)'N', (byte)'G']) ? "png"
            : bytes.AsSpan().StartsWith((byte[])[0xFF, 0xD8, 0xFF]) ? "jpeg" : null;
        return kind is null ? null : $"data:image/{kind};base64,{Convert.ToBase64String(bytes)}";
    }
}
