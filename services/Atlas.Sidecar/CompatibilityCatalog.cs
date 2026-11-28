namespace Atlas.Sidecar;

/// <summary>Atlas evidence, not upstream parser coverage or a transfer authorization gate.</summary>
public static class CompatibilityCatalog
{
    public sealed record Evidence(string Status, string Basis, string? LastVerified = null);
    public sealed record Game(string Id, string Name, int Generation, string Console,
        string Region, string Revision, bool RomHack, string[] EmulatorCandidates,
        IReadOnlyDictionary<string, Evidence> Capabilities, string[] VerifiedOperatingSystems,
        string[] KnownIssues);
    public sealed record Catalog(int SchemaVersion, IReadOnlyList<Game> Games);

    public static Catalog Read()
    {
        var games = new List<Game>();
        Add(1, "Game Boy", "SameBoy", "Red|Blue|Yellow");
        Add(2, "Game Boy Color", "SameBoy", "Gold|Silver|Crystal");
        Add(3, "Game Boy Advance", "mGBA", "Ruby|Sapphire|Emerald|FireRed|LeafGreen");
        Add(3, "GameCube", "Dolphin", "Colosseum|XD: Gale of Darkness|Box: Ruby & Sapphire");
        Add(4, "Nintendo DS", "melonDS", "Diamond|Pearl|Platinum|HeartGold|SoulSilver");
        Add(5, "Nintendo DS", "melonDS", "Black|White|Black 2|White 2");
        Add(6, "Nintendo 3DS", "Azahar", "X|Y|Omega Ruby|Alpha Sapphire");
        Add(7, "Nintendo 3DS", "Azahar", "Sun|Moon|Ultra Sun|Ultra Moon");
        Add(7, "Nintendo Switch", "Eden / Ryubing", "Let's Go, Pikachu!|Let's Go, Eevee!");
        Add(8, "Nintendo Switch", "Eden / Ryubing", "Sword|Shield|Brilliant Diamond|Shining Pearl|Legends: Arceus");
        Add(9, "Nintendo Switch", "Eden / Ryubing", "Scarlet|Violet|Legends: Z-A");
        Add(2, "Game Boy Color", "SameBoy", "Crystal Clear", true);
        Add(3, "Game Boy Advance", "mGBA", "FireRed & LeafGreen Plus", true);
        Add(4, "Nintendo DS", "melonDS", "Renegade Platinum Classic", true);
        Add(5, "Nintendo DS", "melonDS", "Blaze Black 2 Redux Classic", true);
        return new(1, games.AsReadOnly());

        void Add(int generation, string console, string emulator, string names, bool hack = false)
        {
            foreach (var name in names.Split('|'))
            {
                var capabilities = new Dictionary<string, Evidence>();
                foreach (var key in new[] { "identification", "emulatorAvailability", "launch", "saveDiscovery",
                    "import", "read", "managedWrite", "externalWrite", "deposit", "withdraw",
                    "forwardTransfer", "backwardTransfer", "historicalPreservation", "enhancedRendering" })
                    capabilities[key] = new("planned", "No Atlas-specific verification.");
                capabilities["externalWrite"] = new("unsupported", "Original/external save replacement is not exposed.");
                capabilities["enhancedRendering"] = new("unsupported", "FullDex has not been integrated.");
                if (!hack && name is "Emerald" or "Platinum" or "FireRed")
                {
                    var basis = name == "FireRed"
                        ? "One authorized temporary save copy; generated record. Not broad revision coverage."
                        : "Generated fixture only; no gameplay validation.";
                    foreach (var key in new[] { "identification", "import", "read", "managedWrite", "deposit", "withdraw" })
                        capabilities[key] = new("verified", basis, "2026-11-27");
                }
                if (!hack && name is "Red" or "Blue" or "Crystal" or "Colosseum" or "XD: Gale of Darkness" or "Black" or "Black 2"
                    or "X" or "Omega Ruby" or "Sun" or "Ultra Sun" or "Brilliant Diamond")
                    foreach (var key in new[] { "identification", "import", "read", "managedWrite", "deposit", "withdraw" })
                        capabilities[key] = new("verified", "Generated fixture, same game deposit and return only; no gameplay validation.", "2026-11-28");
                if (name == "Emerald")
                    capabilities["forwardTransfer"] = new("verified", "Generated Emerald to Platinum round trip.", "2026-11-27");
                if (name == "Platinum")
                    capabilities["backwardTransfer"] = new("verified", "Generated Platinum to Emerald return; origin/met fields can change.", "2026-11-27");
                if (name == "FireRed")
                    foreach (var key in new[] { "emulatorAvailability", "launch" })
                        capabilities[key] = new("verified", "User-confirmed mGBA 0.10.5 play and save return on macOS.", "2026-11-27");
                games.Add(new(string.Join("-", name.ToLowerInvariant().Split(' ', StringSplitOptions.RemoveEmptyEntries)),
                    name, generation, console, "unverified", "unverified", hack, [emulator],
                    capabilities, name == "FireRed" ? ["macOS"] : [],
                    ["Region/revision and DLC coverage unverified.",
                     "Emulator candidates do not imply installed availability.",
                     "Technical transfer compatibility is not official legality.",
                     hack ? "Exact hack version and permanent provenance integration pending." : "Other operating systems unverified."]));
            }
        }
    }
}
