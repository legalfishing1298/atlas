using PKHeX.Core;

namespace Atlas.Sidecar;

public record GameCompatibility(
    string Id,
    string Name,
    string Platform,
    string Format,
    string Detection,
    string Read,
    string NativeWrite,
    string Transfer,
    string Gameplay,
    string Evidence,
    string Limitations);

public record DetectedGame(string Id, string Name, string Platform, string Format, string SupportState, string Evidence, string Limitations);

public static class GameCompatibilityRegistry
{
    private const string ParserEvidence = "PKHeX.Core parser is wired behind Atlas checksum, box-layout, exact-copy, and party-exclusion gates; no authorized native fixture has been exercised in Atlas.";
    private const string ParserLimits = "Read-only managed-copy inspection only. Region/revision coverage, native writes, transfer semantics, and gameplay loading are unverified.";
    private const string Disabled = "disabled";

    private static GameCompatibility Official(string id, string name, string platform, string format, bool fixtureTested = false, string limitations = ParserLimits) =>
        new(id, name, platform, format, "parser-enabled", fixtureTested ? "fixture-tested-read-only" : "parser-enabled-read-only", Disabled, Disabled, fixtureTested ? "not-tested" : "not-tested",
            fixtureTested ? "Synthetic full-size Emerald sector fixture: checksum, review, exact-byte preservation, duplicate rejection, boxed-record enumeration, and party exclusion." : ParserEvidence,
            limitations);

    private static GameCompatibility Unsupported(string id, string name, string platform, string format, string limitations) =>
        new(id, name, platform, format, "unsupported", "unsupported", Disabled, Disabled, "not-tested", "No Atlas format/version fixture or dedicated adapter evidence.", limitations);

    public static readonly IReadOnlyList<GameCompatibility> Targets =
    [
        Official("red", "Pokémon Red", "Game Boy", "SAV1"),
        Official("green", "Pokémon Green", "Game Boy", "SAV1", limitations: "PKHeX's version ID is shared with international Blue in some saves; Atlas reports the regional ambiguity. " + ParserLimits),
        Official("blue", "Pokémon Blue", "Game Boy", "SAV1", limitations: "Japanese Blue and international Blue use different version identifiers; Atlas preserves and reports the parsed identity. " + ParserLimits),
        Official("yellow", "Pokémon Yellow", "Game Boy", "SAV1"),
        Official("gold", "Pokémon Gold", "Game Boy Color", "SAV2"),
        Official("silver", "Pokémon Silver", "Game Boy Color", "SAV2"),
        Official("crystal", "Pokémon Crystal", "Game Boy Color", "SAV2"),
        Official("ruby", "Pokémon Ruby", "Game Boy Advance", "SAV3RS"),
        Official("sapphire", "Pokémon Sapphire", "Game Boy Advance", "SAV3RS"),
        Official("emerald", "Pokémon Emerald", "Game Boy Advance", "SAV3E", true),
        Official("firered", "Pokémon FireRed", "Game Boy Advance", "SAV3FRLG"),
        Official("leafgreen", "Pokémon LeafGreen", "Game Boy Advance", "SAV3FRLG"),
        Official("colosseum", "Pokémon Colosseum", "GameCube", "SAV3Colosseum/GCI"),
        Official("xd", "Pokémon XD: Gale of Darkness", "GameCube", "SAV3XD/GCI"),
        Official("diamond", "Pokémon Diamond", "Nintendo DS", "SAV4DP"),
        Official("pearl", "Pokémon Pearl", "Nintendo DS", "SAV4DP"),
        Official("platinum", "Pokémon Platinum", "Nintendo DS", "SAV4Pt"),
        Official("heartgold", "Pokémon HeartGold", "Nintendo DS", "SAV4HGSS"),
        Official("soulsilver", "Pokémon SoulSilver", "Nintendo DS", "SAV4HGSS"),
        Official("black", "Pokémon Black", "Nintendo DS", "SAV5BW"),
        Official("white", "Pokémon White", "Nintendo DS", "SAV5BW"),
        Official("black2", "Pokémon Black 2", "Nintendo DS", "SAV5B2W2"),
        Official("white2", "Pokémon White 2", "Nintendo DS", "SAV5B2W2"),
        Official("x", "Pokémon X", "Nintendo 3DS", "SAV6XY"),
        Official("y", "Pokémon Y", "Nintendo 3DS", "SAV6XY"),
        Official("omega-ruby", "Pokémon Omega Ruby", "Nintendo 3DS", "SAV6AO"),
        Official("alpha-sapphire", "Pokémon Alpha Sapphire", "Nintendo 3DS", "SAV6AO"),
        Official("sun", "Pokémon Sun", "Nintendo 3DS", "SAV7SM"),
        Official("moon", "Pokémon Moon", "Nintendo 3DS", "SAV7SM"),
        Official("ultra-sun", "Pokémon Ultra Sun", "Nintendo 3DS", "SAV7USUM"),
        Official("ultra-moon", "Pokémon Ultra Moon", "Nintendo 3DS", "SAV7USUM"),
        Official("lets-go-pikachu", "Pokémon: Let's Go, Pikachu!", "Nintendo Switch", "SAV7b"),
        Official("lets-go-eevee", "Pokémon: Let's Go, Eevee!", "Nintendo Switch", "SAV7b"),
        Official("sword", "Pokémon Sword", "Nintendo Switch", "SAV8SWSH"),
        Official("shield", "Pokémon Shield", "Nintendo Switch", "SAV8SWSH"),
        Official("brilliant-diamond", "Pokémon Brilliant Diamond", "Nintendo Switch", "SAV8BS"),
        Official("shining-pearl", "Pokémon Shining Pearl", "Nintendo Switch", "SAV8BS"),
        Official("legends-arceus", "Pokémon Legends: Arceus", "Nintendo Switch", "SAV8LA"),
        Official("scarlet", "Pokémon Scarlet", "Nintendo Switch", "SAV9SV"),
        Official("violet", "Pokémon Violet", "Nintendo Switch", "SAV9SV"),
        Official("legends-za", "Pokémon Legends: Z-A", "Nintendo Switch", "SAV9ZA", limitations: "Atlas cannot establish standard versus Switch 2 Edition equivalence from parser success. Edition and DLC are reported as unverified. " + ParserLimits),
        Unsupported("legends-za-switch2", "Pokémon Legends: Z-A — Nintendo Switch 2 Edition", "Nintendo Switch 2", "SAV9ZA (edition relationship unverified)", "Do not assume interchangeability with the Nintendo Switch edition. Dedicated physical-console fixture and gameplay evidence are required."),
        Unsupported("crystal-clear", "Pokémon Crystal Clear", "ROM hack candidate", "custom/unknown", "Exact release, structures, checksums, IDs, and gameplay compatibility are unverified."),
        Unsupported("frlg-plus", "FireRed & LeafGreen Plus", "ROM hack candidate", "custom/unknown", "Exact release, structures, checksums, IDs, and gameplay compatibility are unverified."),
        Unsupported("renegade-platinum-classic", "Renegade Platinum Classic", "ROM hack candidate", "custom/unknown", "Exact release, structures, checksums, IDs, and gameplay compatibility are unverified."),
        Unsupported("blaze-black2-redux-classic", "Blaze Black 2 Redux Classic", "ROM hack candidate", "custom/unknown", "Exact release, structures, checksums, IDs, and gameplay compatibility are unverified."),
    ];

    private static readonly HashSet<string> AllowedSaveTypes =
    [
        "SAV1", "SAV2", "SAV3RS", "SAV3E", "SAV3FRLG", "SAV3Colosseum", "SAV3XD",
        "SAV4DP", "SAV4Pt", "SAV4HGSS", "SAV5BW", "SAV5B2W2", "SAV6XY", "SAV6AO",
        "SAV7SM", "SAV7USUM", "SAV7b", "SAV8SWSH", "SAV8BS", "SAV8LA", "SAV9SV", "SAV9ZA"
    ];

    public static DetectedGame Resolve(SaveFile save)
    {
        var type = save.GetType().Name;
        if (!AllowedSaveTypes.Contains(type))
            throw new InvalidOperationException("This decoded container is not one of Atlas's target game save formats. Nothing was imported.");

        if (ResolveAmbiguousFamily(save.Version, type) is { } family)
            return family;
        var (id, name) = ResolveIdentity(save.Version, type);
        var target = Targets.FirstOrDefault(x => x.Id == id)
            ?? throw new InvalidOperationException("The save format was recognized, but its game version is ambiguous or outside the Atlas target registry.");
        var state = target.Id == "emerald" ? "fixture-tested-read-only"
            : target.Id == "legends-za" ? "edition-unverified-read-only"
            : "parser-enabled-read-only";
        return new(target.Id, name ?? target.Name, target.Platform, type, state, target.Evidence, target.Limitations);
    }

    private static DetectedGame? ResolveAmbiguousFamily(GameVersion version, string type)
    {
        // These are PKHeX grouping identifiers, not errors. Several older save formats do not
        // persist enough information to distinguish the paired retail titles safely.
        return (type, version) switch
        {
            ("SAV1", GameVersion.RB or GameVersion.RBY) => Family("red-blue", "Pokémon Red / Blue (exact version unavailable)", "Game Boy", type),
            ("SAV2", GameVersion.GS or GameVersion.GSC) => Family("gold-silver", "Pokémon Gold / Silver (exact version unavailable)", "Game Boy Color", type),
            ("SAV3RS", GameVersion.RS or GameVersion.RSE) => Family("ruby-sapphire", "Pokémon Ruby / Sapphire (exact version unavailable)", "Game Boy Advance", type),
            // SAV3FRLG initializes loaded bytes as FR because the native structure does not identify the pair.
            ("SAV3FRLG", _) => Family("firered-leafgreen", "Pokémon FireRed / LeafGreen (exact version unavailable)", "Game Boy Advance", type),
            ("SAV4DP", GameVersion.DP or GameVersion.DPPt) => Family("diamond-pearl", "Pokémon Diamond / Pearl (exact version unavailable)", "Nintendo DS", type),
            ("SAV4HGSS", GameVersion.HGSS) => Family("heartgold-soulsilver", "Pokémon HeartGold / SoulSilver (exact version unavailable)", "Nintendo DS", type),
            ("SAV5BW", GameVersion.BW) => Family("black-white", "Pokémon Black / White (exact version unavailable)", "Nintendo DS", type),
            ("SAV5B2W2", GameVersion.B2W2) => Family("black2-white2", "Pokémon Black 2 / White 2 (exact version unavailable)", "Nintendo DS", type),
            ("SAV6XY", GameVersion.XY) => Family("x-y", "Pokémon X / Y (exact version unavailable)", "Nintendo 3DS", type),
            ("SAV6AO", GameVersion.ORAS) => Family("omega-ruby-alpha-sapphire", "Pokémon Omega Ruby / Alpha Sapphire (exact version unavailable)", "Nintendo 3DS", type),
            ("SAV7SM", GameVersion.SM) => Family("sun-moon", "Pokémon Sun / Moon (exact version unavailable)", "Nintendo 3DS", type),
            ("SAV7USUM", GameVersion.USUM) => Family("ultra-sun-ultra-moon", "Pokémon Ultra Sun / Ultra Moon (exact version unavailable)", "Nintendo 3DS", type),
            ("SAV7b", GameVersion.GG) => Family("lets-go-pikachu-eevee", "Pokémon: Let's Go, Pikachu! / Eevee! (exact version unavailable)", "Nintendo Switch", type),
            ("SAV8SWSH", GameVersion.SWSH) => Family("sword-shield", "Pokémon Sword / Shield (exact version unavailable)", "Nintendo Switch", type),
            ("SAV8BS", GameVersion.BDSP) => Family("brilliant-diamond-shining-pearl", "Pokémon Brilliant Diamond / Shining Pearl (exact version unavailable)", "Nintendo Switch", type),
            ("SAV9SV", GameVersion.SV) => Family("scarlet-violet", "Pokémon Scarlet / Violet (exact version unavailable)", "Nintendo Switch", type),
            _ => null,
        };
    }

    private static DetectedGame Family(string id, string name, string platform, string format) => new(
        id, name, platform, format, "game-pair-ambiguous-read-only", ParserEvidence,
        "PKHeX recognized the official save family, but the native bytes did not establish one exact paired title. Atlas preserves the save without guessing. " + ParserLimits);

    private static (string Id, string? Name) ResolveIdentity(GameVersion version, string type) => version switch
    {
        GameVersion.RD => ("red", null),
        GameVersion.GN => ("green", "Pokémon Green (Japan) / Blue (international)"),
        GameVersion.BU => ("blue", "Pokémon Blue (Japan)"),
        GameVersion.YW => ("yellow", null),
        GameVersion.GD => ("gold", null), GameVersion.SI => ("silver", null), GameVersion.C => ("crystal", null),
        GameVersion.R => ("ruby", null), GameVersion.S => ("sapphire", null), GameVersion.E => ("emerald", null),
        GameVersion.FR => ("firered", null), GameVersion.LG => ("leafgreen", null),
        GameVersion.COLO => ("colosseum", null), GameVersion.XD => ("xd", null),
        GameVersion.CXD when type == "SAV3Colosseum" => ("colosseum", null),
        GameVersion.CXD when type == "SAV3XD" => ("xd", null),
        GameVersion.D => ("diamond", null), GameVersion.P => ("pearl", null), GameVersion.Pt => ("platinum", null),
        GameVersion.HG => ("heartgold", null), GameVersion.SS => ("soulsilver", null),
        GameVersion.B => ("black", null), GameVersion.W => ("white", null), GameVersion.B2 => ("black2", null), GameVersion.W2 => ("white2", null),
        GameVersion.X => ("x", null), GameVersion.Y => ("y", null), GameVersion.OR => ("omega-ruby", null), GameVersion.AS => ("alpha-sapphire", null),
        GameVersion.SN => ("sun", null), GameVersion.MN => ("moon", null), GameVersion.US => ("ultra-sun", null), GameVersion.UM => ("ultra-moon", null),
        GameVersion.GP => ("lets-go-pikachu", null), GameVersion.GE => ("lets-go-eevee", null),
        GameVersion.SW => ("sword", null), GameVersion.SH => ("shield", null), GameVersion.BD => ("brilliant-diamond", null), GameVersion.SP => ("shining-pearl", null),
        GameVersion.PLA => ("legends-arceus", null), GameVersion.SL => ("scarlet", null), GameVersion.VL => ("violet", null), GameVersion.ZA => ("legends-za", "Pokémon Legends: Z-A (edition unverified)"),
        _ => throw new InvalidOperationException("The save structure is known, but Atlas could not determine one exact target game version. Nothing was imported."),
    };
}
