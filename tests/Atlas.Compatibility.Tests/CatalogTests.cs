using Atlas.Sidecar;
using Xunit;

public class CatalogTests
{
    [Fact] public void EveryTargetHasIndependentEvidence()
    {
        var games = CompatibilityCatalog.Read().Games;
        Assert.Equal(45, games.Count);
        Assert.Equal(games.Count, games.Select(g => g.Id).Distinct().Count());
        Assert.All(games, g => {
            Assert.Equal(14, g.Capabilities.Count);
            Assert.All(g.Capabilities.Values.Where(e => e.Status == "verified"), e => Assert.NotNull(e.LastVerified));
            Assert.Equal("unsupported", g.Capabilities["externalWrite"].Status);
        });
    }
    [Fact] public void ParserAvailabilityNeverBecomesGameplayEvidence()
    {
        var games = CompatibilityCatalog.Read().Games;
        Assert.Single(games, g => g.Capabilities["launch"].Status == "verified");
        // Generated Sword/Shield or Scarlet/Violet blanks cannot be reopened, so they claim nothing.
        Assert.All(games.Where(g => g.Name is "Sword" or "Shield" or "Scarlet" or "Violet"), g => Assert.Equal("planned", g.Capabilities["read"].Status));
        Assert.All(games.Where(g => g.RomHack), g => Assert.Equal("planned", g.Capabilities["read"].Status));
        Assert.All(games, g => Assert.Equal("unsupported", g.Capabilities["enhancedRendering"].Status));
    }
    [Fact] public void CallerMutationDoesNotChangeFutureResponses()
    {
        var first = CompatibilityCatalog.Read();
        first.Games[0].EmulatorCandidates[0] = "changed";
        Assert.Equal("SameBoy", CompatibilityCatalog.Read().Games[0].EmulatorCandidates[0]);
    }
}
