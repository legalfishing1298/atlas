using PKForge.Engine;
using PKHeX.Core;

namespace Atlas.Sidecar;

/// <summary>How one native record can be recognised again. Built from PKForge's own matching facts.</summary>
public sealed record Fingerprint(string? Soul, int[] Ivs, int Family, bool Shedinja, string Sha256)
{
    public static Fingerprint Of(byte[] data, string? format)
    {
        var sha = Hash.Of(data);
        // Formats without a PID (Gen 1-2), and hack records PKForge cannot parse, match only byte for byte.
        if (EntityBytes.Parse(data, format) is not { Species: > 0, Format: >= 3 } pk)
            return new(null, [], 0, false, sha);
        Span<int> ivs = stackalloc int[6];
        pk.GetIVs(ivs);
        var family = EvolutionTree.GetEvolutionTree(pk.Context).GetBaseSpeciesForm(pk.Species, pk.Form).Species;
        return new(PokemonHistoryService.Soul(pk), ivs.ToArray(), family, pk.Species == (ushort)PKHeX.Core.Species.Shedinja, sha);
    }

    // Ninjask and Shedinja share PID, trainer and IVs, yet are two Pokémon.
    public bool Matches(Fingerprint other) => Sha256 == other.Sha256 ||
        (Soul is not null && Soul == other.Soul && Family == other.Family && Shedinja == other.Shedinja && Ivs.SequenceEqual(other.Ivs));
}

/// <summary>Where an identity currently is. Exactly one logical location.</summary>
public sealed record Location(string Kind, Guid? BankId = null, string? SaveId = null)
{
    public static Location Bank(Guid id) => new("bank", BankId: id);
    public static Location Save(string id) => new("save", SaveId: id);
    /// <summary>Released by the player, kept in Atlas's Released store until restored or emptied.</summary>
    public static Location Released(Guid id) => new("released", BankId: id);
    /// <summary>Released and then emptied from Released. The identity stays so the same Pokémon is not taken in again unnoticed.</summary>
    public static Location Gone() => new("gone");
}

/// <summary>A permanent Atlas Pokémon. PKForge's Bank ids change with every deposit; this does not.</summary>
public sealed record Identity(Guid Id, List<Fingerprint> Prints, Location Location, string OriginalSha256, DateTimeOffset FirstSeenAt);

public sealed class IdentityRegistry(string path)
{
    public List<Identity> All() => Json.Read<List<Identity>>(path) ?? [];

    public Identity? InReleased(Guid releasedId) => All().FirstOrDefault(i => i.Location.Kind == "released" && i.Location.BankId == releasedId);

    public Identity? InBank(Guid bankId) => All().FirstOrDefault(i => i.Location.Kind == "bank" && i.Location.BankId == bankId);

    public IEnumerable<Identity> Matching(Fingerprint print) => All().Where(i => i.Prints.Any(p => p.Matches(print)));

    /// <summary>Idempotent: recovery may apply the same committed move again.</summary>
    public void Apply(Guid id, Fingerprint print, Location location)
    {
        var all = All();
        var index = all.FindIndex(i => i.Id == id);
        var identity = index >= 0 ? all[index] : new Identity(id, [], location, print.Sha256, DateTimeOffset.UtcNow);
        if (!identity.Prints.Any(p => p.Sha256 == print.Sha256)) identity.Prints.Add(print);
        identity = identity with { Location = location };
        if (index >= 0) all[index] = identity; else all.Add(identity);
        Json.Write(path, all);
    }
}
