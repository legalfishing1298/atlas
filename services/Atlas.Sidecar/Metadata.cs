namespace Atlas.Sidecar;

/// <summary>Atlas's own notes about one permanent Pokémon. Native records are never changed by these.</summary>
public sealed record PokemonNotes(bool Favorite = false, bool Protected = false, string Notes = "", List<string>? Tags = null, List<string>? Teams = null)
{
    public List<string> Tags { get; init; } = Tags ?? [];
    public List<string> Teams { get; init; } = Teams ?? [];
}

public sealed class MetadataStore(string path)
{
    private Dictionary<Guid, PokemonNotes> All() => Json.Read<Dictionary<Guid, PokemonNotes>>(path) ?? [];

    public PokemonNotes Get(Guid identityId) => All().GetValueOrDefault(identityId) ?? new();

    public bool IsProtected(Guid identityId) => Get(identityId).Protected;

    public PokemonNotes Set(Guid identityId, PokemonNotes notes)
    {
        static List<string> Clean(IEnumerable<string> names, string kind) =>
            names.Select(n => n.Trim()).Where(n => n.Length > 0).Distinct(StringComparer.OrdinalIgnoreCase).ToList() is var list
            && list.Count <= 20 && list.All(n => n.Length <= 30) ? list
            : throw new InvalidOperationException($"Use up to 20 {kind}, each up to 30 characters.");
        if (notes.Notes.Length > 2000) throw new InvalidOperationException("Notes can be up to 2,000 characters.");
        var cleaned = notes with { Notes = notes.Notes.Trim(), Tags = Clean(notes.Tags, "tags"), Teams = Clean(notes.Teams, "teams") };
        var all = All();
        all[identityId] = cleaned;
        Json.Write(path, all);
        return cleaned;
    }
}
