using System.Text.Json;
using Atlas.Sidecar;
using PKForge.Engine;
using PKHeX.Core;
using Xunit;

namespace Atlas.Sidecar.Tests;

/// <summary>Generated blank saves only. None of this shows that a game honours an event.</summary>
public sealed class EventTests : IDisposable
{
    private readonly string root = Directory.CreateTempSubdirectory("atlas-events-").FullName;
    private AtlasHost Open() => new(root);
    private static JsonElement J(object value) => JsonSerializer.SerializeToElement(value, new JsonSerializerOptions(JsonSerializerDefaults.Web));
    private static string NewId() => Guid.NewGuid().ToString("D");
    public void Dispose() => Directory.Delete(root, true);

    private static string Import(AtlasHost host, GameVersion version)
    {
        var bytes = version is GameVersion.E or GameVersion.Pt
            ? HostTests.Fixture(version, withEevee: true)
            : FormatTests.Fixture(version);
        return J(host.ImportSave("generated", bytes, "generated.sav")).GetProperty("saves")[0].GetProperty("id").GetString()!;
    }

    private static JsonElement Event(AtlasHost host, string saveId, string id) =>
        J(host.Events(saveId)).GetProperty("events").EnumerateArray().Single(e => e.GetProperty("id").GetString() == id);
    private static string HashOf(AtlasHost host, string saveId) => J(host.Events(saveId)).GetProperty("hash").GetString()!;

    [Fact] public async Task ActivatingBacksUpRecordsAndNeverRepeats()
    {
        using var host = Open();
        var saveId = Import(host, GameVersion.E);
        Assert.Equal(JsonValueKind.Null, Event(host, saveId, "e-aurora").GetProperty("refusal").ValueKind);
        var hash = HashOf(host, saveId);
        Assert.Equal(hash, HashOf(host, saveId)); // listing writes nothing

        var operation = NewId();
        await host.ActivateEventAsync(operation, saveId, "e-aurora", hash);
        var after = HashOf(host, saveId);
        Assert.NotEqual(hash, after);
        await host.ActivateEventAsync(operation, saveId, "e-aurora", hash); // a retry repeats nothing
        Assert.Equal(after, HashOf(host, saveId));

        Assert.Equal("Enabled", Event(host, saveId, "e-aurora").GetProperty("state").GetString());
        await Assert.ThrowsAsync<InvalidOperationException>(() => host.ActivateEventAsync(NewId(), saveId, "e-aurora", after));
        Assert.Equal("e-aurora", J(host.Events(saveId)).GetProperty("history").EnumerateArray().Single().GetProperty("eventId").GetString());
        Assert.Equal(1, J(await host.BackupsAsync(saveId)).GetArrayLength());
        var logged = J(host.State()).GetProperty("operations").EnumerateArray().Single();
        Assert.Equal("event", logged.GetProperty("kind").GetString());
        Assert.Equal("Aurora Ticket", logged.GetProperty("eventTitle").GetString());
    }

    [Fact] public async Task RefusesStaleUnknownUnreleasedAndPlayingRequests()
    {
        using var host = Open();
        var saveId = Import(host, GameVersion.Pt);
        var hash = HashOf(host, saveId);
        await Assert.ThrowsAsync<InvalidOperationException>(() => host.ActivateEventAsync(NewId(), saveId, "pt-member", new string('0', 64)));
        await Assert.ThrowsAsync<InvalidOperationException>(() => host.ActivateEventAsync(NewId(), saveId, "e-aurora", hash));
        await Assert.ThrowsAsync<InvalidOperationException>(() => host.ActivateEventAsync(NewId(), saveId, "pt-azure", hash));
        host.StartSession(saveId);
        await Assert.ThrowsAsync<InvalidOperationException>(() => host.ActivateEventAsync(NewId(), saveId, "pt-member", hash));
        Assert.Equal(hash, HashOf(host, saveId));
        Assert.Empty(J(host.State()).GetProperty("operations").EnumerateArray());
    }

    // Ruby, FireRed, Diamond and HeartGold have no generated save Atlas can import; PKForge's own tests cover their flags.
    [Theory]
    [InlineData(GameVersion.E)] [InlineData(GameVersion.Pt)] [InlineData(GameVersion.B)] [InlineData(GameVersion.OR)] [InlineData(GameVersion.C)]
    public async Task EveryOfferedEventActivatesOnAGeneratedSave(GameVersion version)
    {
        using var host = Open();
        var saveId = Import(host, version);
        var offered = J(host.Events(saveId)).GetProperty("events").EnumerateArray()
            .Where(e => e.GetProperty("distributed").GetBoolean()).Select(e => e.GetProperty("id").GetString()!).ToList();
        Assert.NotEmpty(offered);
        foreach (var id in offered)
        {
            await host.ActivateEventAsync(NewId(), saveId, id, HashOf(host, saveId));
            Assert.Equal("Enabled", Event(host, saveId, id).GetProperty("state").GetString());
        }
    }

    [Theory] [InlineData(true)] [InlineData(false)]
    public async Task AnInterruptedActivationSettlesFromTheSaveOnDisk(bool written)
    {
        string saveId, journal;
        var operation = NewId();
        byte[] before;
        using (var host = Open())
        {
            saveId = Import(host, GameVersion.E);
            before = File.ReadAllBytes(Path.Combine(root, "saves", saveId + ".sav"));
            await host.ActivateEventAsync(operation, saveId, "e-mystic", HashOf(host, saveId));
            journal = Path.Combine(root, "journal", operation + ".json");
        }
        // Rewind to a crash: the journal still says "prepared", with or without the write.
        File.WriteAllText(journal, File.ReadAllText(journal).Replace("\"committed\"", "\"prepared\""));
        if (!written) File.WriteAllBytes(Path.Combine(root, "saves", saveId + ".sav"), before);
        using var reopened = Open();
        Assert.Equal(written ? 1 : 0, J(reopened.Events(saveId)).GetProperty("history").GetArrayLength());
        Assert.Equal(written ? "Enabled" : "NotEnabled", Event(reopened, saveId, "e-mystic").GetProperty("state").GetString());
    }
}
