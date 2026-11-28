using System.IO.Compression;
using System.Text.Json;
using Atlas.Sidecar;
using PKHeX.Core;
using Xunit;

namespace Atlas.Sidecar.Tests;

/// <summary>Two "devices" and an in-memory stand-in for Drive. Nothing here talks to a network.</summary>
public sealed partial class HostTests
{
    private sealed class Remote
    {
        public List<RemoteSnapshot> Snapshots { get; } = [];
        public Dictionary<string, byte[]> Files { get; } = [];
        private DateTimeOffset clock = new(2026, 1, 1, 0, 0, 0, TimeSpan.Zero);

        public RemoteSnapshot Add(string path, SyncPlan plan, string content)
        {
            var snapshot = new RemoteSnapshot(Guid.NewGuid().ToString("N"), plan.Parents, content, plan.Writer!, plan.WriterName!, clock = clock.AddMinutes(1), Collection: plan.Collection!);
            Snapshots.Add(snapshot);
            for (var i = 0; i < Snapshots.Count; i++)
                if (plan.Keep.Contains(Snapshots[i].Id)) Snapshots[i] = Snapshots[i] with { Kept = true };
            Files[snapshot.Id] = File.ReadAllBytes(path);
            return snapshot;
        }
    }

    private sealed class Device : IDisposable
    {
        private readonly string folder = Directory.CreateTempSubdirectory("atlas-sync-").FullName;
        public string Data => Path.Combine(folder, "core");
        public AtlasHost Host { get; private set; }
        public Device(string name) { Host = new AtlasHost(Data); Host.SyncEnable(name); }
        public string Temp() => Path.Combine(folder, Guid.NewGuid().ToString("N") + ".zip");
        public void Restart() { Host.Dispose(); Host = new AtlasHost(Data); }
        public void Dispose() { Host.Dispose(); Directory.Delete(folder, true); }

        /// <summary>What the desktop shell does with a plan.</summary>
        public SyncPlan Sync(Remote remote, bool claim = false, string? resolve = null)
        {
            var plan = Host.PlanSync(remote.Snapshots, claim, resolve);
            if (plan.Action == "upload") Upload(remote, plan);
            if (plan.Action == "download")
            {
                var path = Temp();
                File.WriteAllBytes(path, remote.Files[plan.Target!.Id]);
                Host.ApplySync(path, plan.Target, plan.Content, resolve is not null);
                if (plan.Parents.Count > 1) Upload(remote, plan);
            }
            return plan;
        }

        public RemoteSnapshot Upload(Remote remote, SyncPlan plan)
        {
            var path = Temp();
            var content = J(Host.ExportSync(path)).GetProperty("content").GetString()!;
            var snapshot = remote.Add(path, plan, content);
            Host.SyncUploaded(snapshot);
            return snapshot;
        }

        public JsonElement Status() => J(Host.SyncStatus());
        public bool ReadOnly => Status().GetProperty("readOnly").GetBoolean();
        public string SaveId => J(Host.State()).GetProperty("saves")[0].GetProperty("id").GetString()!;
        public Task<object> Dispatch(string method, object payload) => Host.DispatchAsync(method, J(payload));
    }

    private static string ImportEevee(AtlasHost host) => Import(host, "emerald", Fixture(GameVersion.E, true));

    /// <summary>A holds a save and is the main device; B has followed it.</summary>
    private static (Device A, Device B, Remote Remote) Paired()
    {
        var (a, b, remote) = (new Device("Desktop"), new Device("Deck"), new Remote());
        ImportEevee(a.Host);
        a.Sync(remote);
        b.Sync(remote);
        return (a, b, remote);
    }

    [Fact] public async Task ASecondDeviceReceivesTheCollectionOnceAndIsReadOnly()
    {
        var (a, b, remote) = Paired();
        using var _a = a; using var _b = b;
        Assert.Single(remote.Snapshots);
        Assert.Equal(1, Count(b.Host, b.SaveId));
        Assert.True(b.ReadOnly);
        Assert.False(a.ReadOnly);
        // Reading changes nothing, so neither side has anything to send.
        b.Host.ReadSave(b.SaveId);
        Assert.Equal("upToDate", a.Sync(remote).Action);
        Assert.Equal("upToDate", b.Sync(remote).Action);

        var refused = await Assert.ThrowsAsync<InvalidOperationException>(() => b.Dispatch("apply_batch", new
        {
            operationId = NewId(), saveId = b.SaveId, expectedHash = HashOf(b.Host, b.SaveId), moves = new[] { new TransferMove("deposit", 0, 0) },
        }));
        Assert.Contains("read-only", refused.Message);
        await Assert.ThrowsAsync<InvalidOperationException>(() => b.Dispatch("session_start", new { saveId = b.SaveId }));
        Assert.Equal(1, Count(b.Host, b.SaveId));
    }

    [Fact] public async Task ADepositFollowsToTheOtherDeviceWithoutASecondCopy()
    {
        var (a, b, remote) = Paired();
        using var _a = a; using var _b = b;
        await Deposit(a.Host, a.SaveId);
        Assert.Equal("upload", a.Sync(remote).Action);
        Assert.Equal("download", b.Sync(remote).Action);
        Assert.Equal(0, Count(b.Host, b.SaveId));
        Assert.Equal(1, Bank(b.Host).GetArrayLength());
        Assert.Single(Directory.GetFiles(Path.Combine(b.Data, "sync", "backups"), "before-*"));
    }

    [Fact] public async Task TheMainDeviceRoleMovesOnlyWhenAsked()
    {
        var (a, b, remote) = Paired();
        using var _a = a; using var _b = b;
        Assert.Equal("upload", b.Sync(remote, claim: true).Action);
        Assert.False(b.ReadOnly);
        Assert.Equal("upToDate", a.Sync(remote).Action);
        Assert.True(a.ReadOnly);
        await Deposit(b.Host, b.SaveId);
        b.Sync(remote);
        Assert.Equal("download", a.Sync(remote).Action);
        Assert.Equal(1, Bank(a.Host).GetArrayLength());
    }

    [Theory, InlineData(true), InlineData(false)]
    public async Task DivergedDevicesAreAConflictUntilTheUserChooses(bool keepLocal)
    {
        var (a, b, remote) = Paired();
        using var _a = a; using var _b = b;
        b.Sync(remote, claim: true);
        // A has not seen the takeover and changes offline; B changes too.
        await Deposit(a.Host, a.SaveId);
        b.Host.SetPokemonNotes(Guid.Parse(AtlasIdOf(b.Host, b.SaveId)), new PokemonNotes(Favorite: true));
        b.Sync(remote);
        var plan = a.Host.PlanSync(remote.Snapshots);
        Assert.Equal("conflict", plan.Action);
        Assert.Equal(1, Bank(a.Host).GetArrayLength());
        Assert.Equal(3, remote.Snapshots.Count);

        var theirs = plan.Heads.Single();
        a.Sync(remote, resolve: keepLocal ? "local" : theirs.Id);
        b.Sync(remote);
        var banked = keepLocal ? 1 : 0;
        foreach (var device in new[] { a, b })
        {
            // Exactly one logical copy, wherever the chosen version had it.
            Assert.Equal(banked, Bank(device.Host).GetArrayLength());
            Assert.Equal(1 - banked, Count(device.Host, device.SaveId));
        }
        if (!keepLocal) Assert.Single(Directory.GetFiles(Path.Combine(a.Data, "sync", "backups"), "conflict-*"));
    }

    private static string AtlasIdOf(AtlasHost host, string saveId)
    {
        // The identity exists only once Atlas has moved the Pokémon; move it out and back.
        var deposit = Deposit(host, saveId).GetAwaiter().GetResult();
        var id = Bank(host)[0].GetProperty("atlasId").GetString()!;
        host.WithdrawAsync(NewId(), deposit, saveId, 0, 0, HashOf(host, saveId)).GetAwaiter().GetResult();
        return id;
    }

    [Fact] public async Task TwoUploadsAtOnceAreAConflictAndTheChoiceReplacesBoth()
    {
        var (a, b, remote) = Paired();
        using var _a = a; using var _b = b;
        // Both claim and upload against the same newest version, as a race would.
        var plan = b.Host.PlanSync(remote.Snapshots, claim: true);
        await Deposit(a.Host, a.SaveId);
        var mine = a.Host.PlanSync(remote.Snapshots);
        a.Upload(remote, mine);
        b.Upload(remote, plan);
        var conflict = a.Host.PlanSync(remote.Snapshots);
        Assert.Equal("conflict", conflict.Action);
        Assert.Equal(2, conflict.Heads.Count);

        var other = conflict.Heads.Single(h => h.Content != conflict.Content);
        a.Sync(remote, resolve: other.Id);
        Assert.Equal("upToDate", a.Sync(remote).Action);
        Assert.Equal("upToDate", b.Sync(remote).Action);
        Assert.Equal(0, Bank(a.Host).GetArrayLength());
        // Pruning later removes the versions that replaced it; the one set aside stays set aside.
        var aside = remote.Snapshots.Single(s => s.Kept);
        await Deposit(b.Host, b.SaveId); // the main device after the choice
        b.Sync(remote);
        remote.Snapshots.RemoveAll(s => s.Id != aside.Id && s.Id != remote.Snapshots[^1].Id);
        Assert.Equal("download", a.Sync(remote).Action);
        Assert.Equal("upToDate", a.Sync(remote).Action);
    }

    [Fact] public void TwoCollectionsAreNeverMergedOnFirstConnection()
    {
        using var a = new Device("Desktop");
        using var b = new Device("Deck");
        var remote = new Remote();
        ImportEevee(a.Host);
        Import(b.Host, "platinum", Fixture(GameVersion.Pt, true));
        a.Sync(remote);
        Assert.Equal("conflict", b.Sync(remote).Action);
        Assert.Single(J(b.Host.State()).GetProperty("saves").EnumerateArray());
        Assert.False(b.ReadOnly);
    }

    [Fact] public async Task AnOlderOrEmptiedDriveIsNeverAppliedSilently()
    {
        var (a, b, remote) = Paired();
        using var _a = a; using var _b = b;
        await Deposit(a.Host, a.SaveId);
        a.Sync(remote);
        b.Sync(remote);
        remote.Snapshots.RemoveAt(1); // someone deleted the newest version in Drive
        Assert.Equal("conflict", b.Sync(remote).Action);
        remote.Snapshots.Clear();
        Assert.Equal("conflict", b.Sync(remote).Action);
        Assert.Equal(1, Bank(b.Host).GetArrayLength());
    }

    [Fact] public void AnotherAccountsCollectionIsNeverFollowedSilently()
    {
        var (a, b, _) = Paired();
        using var _a = a; using var _b = b;
        using var c = new Device("Other");
        var other = new Remote();
        var path = c.Temp();
        c.Host.ExportSync(path);
        for (var i = 0; i < 5; i++) other.Add(path, new SyncPlan("upload", "", Writer: "x", WriterName: "Other", Collection: "elsewhere"), "different");
        var newest = other.Snapshots[^1] with { Parents = other.Snapshots.SkipLast(1).Select(s => s.Id).ToList(), CreatedAt = DateTimeOffset.MaxValue };
        other.Snapshots[^1] = newest;
        Assert.Equal("conflict", b.Sync(other).Action);
        Assert.Single(J(b.Host.State()).GetProperty("saves").EnumerateArray());
    }

    [Fact] public async Task ReconnectingAfterOfflineChangesOnAFollowerIsAConflict()
    {
        var (a, b, remote) = Paired();
        using var _a = a; using var _b = b;
        b.Host.SyncDisable();
        await Deposit(b.Host, b.SaveId);
        b.Host.SyncEnable("Deck");
        Assert.Equal("conflict", b.Sync(remote).Action);
        Assert.Single(remote.Snapshots);
    }

    [Fact] public void AnUploadThatWasNotRecordedIsRecognised()
    {
        using var a = new Device("Desktop");
        var remote = new Remote();
        ImportEevee(a.Host);
        var path = a.Temp();
        var content = J(a.Host.ExportSync(path)).GetProperty("content").GetString()!;
        remote.Add(path, a.Host.PlanSync(remote.Snapshots), content); // the app stops here
        a.Restart();
        Assert.Equal("upToDate", a.Sync(remote).Action);
        Assert.Single(remote.Snapshots);
    }

    [Fact] public async Task AnInterruptedReplaceFinishesOnTheNextStart()
    {
        var (a, b, remote) = Paired();
        using var _a = a; using var _b = b;
        await Deposit(a.Host, a.SaveId);
        a.Sync(remote);
        // The marker is written, then the app stops part way through copying.
        var pending = Path.Combine(b.Data, "sync", "applying.atlas.zip");
        File.WriteAllBytes(pending, remote.Files[remote.Snapshots[^1].Id]);
        File.Delete(Path.Combine(b.Data, "identities.json"));
        b.Restart();
        Assert.False(File.Exists(pending));
        Assert.Equal(1, Bank(b.Host).GetArrayLength());
        Assert.Equal(0, Count(b.Host, b.SaveId));
        Assert.Equal("upToDate", b.Sync(remote).Action);
    }

    [Fact] public async Task NothingIsReplacedIfTheCollectionChangedOrTheDownloadIsWrong()
    {
        var (a, b, remote) = Paired();
        using var _a = a; using var _b = b;
        await Deposit(a.Host, a.SaveId);
        a.Sync(remote);
        var plan = b.Host.PlanSync(remote.Snapshots);
        var path = b.Temp();

        File.WriteAllBytes(path, remote.Files[remote.Snapshots[0].Id]); // not the version described
        Assert.Throws<InvalidOperationException>(() => b.Host.ApplySync(path, plan.Target!, plan.Content, false));
        File.WriteAllBytes(path, remote.Files[plan.Target!.Id][..200]); // truncated
        Assert.Throws<InvalidOperationException>(() => b.Host.ApplySync(path, plan.Target!, plan.Content, false));
        File.WriteAllBytes(path, remote.Files[plan.Target!.Id]);
        Assert.Throws<InvalidOperationException>(() => b.Host.ApplySync(path, plan.Target!, "stale", false));
        Assert.Equal(0, Bank(b.Host).GetArrayLength());
        Assert.Equal(1, Count(b.Host, b.SaveId));
    }

    [Fact] public void SnapshotsHoldOnlyTheCollectionAndRejectAnythingElse()
    {
        using var a = new Device("Desktop");
        ImportEevee(a.Host);
        // Things that must never travel, even if they end up inside the data folder.
        File.WriteAllBytes(Path.Combine(a.Data, "saves", "game.gba"), new byte[64]);
        File.WriteAllText(Path.Combine(a.Data, "games.json"), "{\"path\":\"/home/someone/rom.gba\"}");
        File.WriteAllText(Path.Combine(a.Data, "native", "prod.keys"), "key");
        var path = a.Temp();
        a.Host.ExportSync(path);
        using (var zip = ZipFile.OpenRead(path))
            Assert.All(zip.Entries, e => Assert.Matches(@"^(manifest\.json|saves\.json|(saves|originals)/[0-9a-f-]{36}\.sav)$", e.FullName));

        var files = SyncBundle.Read(path);
        files["../escape"] = [1];
        SyncBundle.Write(path, files);
        Assert.Throws<InvalidOperationException>(() => SyncBundle.Read(path));
        files.Remove("../escape");

        // A game file wearing a save's name is refused.
        var save = files.Keys.First(k => k.StartsWith("saves/", StringComparison.Ordinal));
        files[save] = new byte[4096];
        Assert.Throws<InvalidOperationException>(() => SyncBundle.Validate(files, new PKForge.Engine.SaveEngine()));
    }

    [Fact] public void SyncWaitsForAnOpenGameSession()
    {
        using var a = new Device("Desktop");
        ImportEevee(a.Host);
        a.Host.StartSession(a.SaveId);
        Assert.Throws<InvalidOperationException>(() => a.Host.PlanSync([]));
        Assert.Throws<InvalidOperationException>(() => a.Host.ExportSync(a.Temp()));
    }

    [Fact] public async Task ReleasedPokemonAndNotesTravel()
    {
        var (a, b, remote) = Paired();
        using var _a = a; using var _b = b;
        var bankId = await Deposit(a.Host, a.SaveId);
        var atlasId = Bank(a.Host)[0].GetProperty("atlasId").GetGuid();
        a.Host.SetPokemonNotes(atlasId, new PokemonNotes(Notes: "Kept"));
        a.Host.ReleaseFromBank(NewId(), [bankId]);
        a.Sync(remote);
        b.Sync(remote);
        Assert.Equal(1, J(b.Host.State()).GetProperty("released").GetArrayLength());
        Assert.Equal("Kept", b.Host.PokemonNotesFor(atlasId).Notes);
    }
}
