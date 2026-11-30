using System.Text.Json;
using Atlas.Sidecar;
using PKHeX.Core;
using Xunit;

namespace Atlas.Sidecar.Tests;

/// <summary>Restoring a backup without duplicating or dropping a Pokémon. Generated saves only.</summary>
public sealed class RestoreTests : IDisposable
{
    private readonly string root = Directory.CreateTempSubdirectory("atlas-restore-").FullName;
    private AtlasHost Open() => new(root);
    private static JsonElement J(object value) => JsonSerializer.SerializeToElement(value, new JsonSerializerOptions(JsonSerializerDefaults.Web));
    public void Dispose() => Directory.Delete(root, true);

    private static string Import(AtlasHost host, string name, byte[] bytes) =>
        J(host.ImportSave(name, bytes, name + ".sav")).GetProperty("saves").EnumerateArray()
            .Single(s => s.GetProperty("name").GetString() == name).GetProperty("id").GetString()!;
    private static string HashOf(AtlasHost host, string saveId) => J(host.ReadSave(saveId)).GetProperty("hash").GetString()!;
    private static JsonElement Bank(AtlasHost host) => J(host.State()).GetProperty("bank").GetProperty("entries");
    private static string NewId() => Guid.NewGuid().ToString("D");
    private byte[] CopyOf(string saveId) => File.ReadAllBytes(Path.Combine(root, "saves", saveId + ".sav"));
    private static async Task<List<JsonElement>> Backups(AtlasHost host, string saveId) => J(await host.BackupsAsync(saveId)).EnumerateArray().ToList();
    /// <summary>The backup made right before the most recent change.</summary>
    private static async Task<string> Latest(AtlasHost host, string saveId) => (await Backups(host, saveId))[0].GetProperty("backupId").GetString()!;
    private static byte[] Emptied(byte[] bytes)
    {
        var save = Assert.IsType<SAV3E>(SaveUtil.GetSaveFile(bytes.ToArray().AsMemory()));
        save.SetBoxSlotAtIndex(save.BlankPKM, 0, 0, EntityImportSettings.None);
        return save.Write().ToArray();
    }

    [Fact] public async Task ARestoreBringsBackTheBackupAndCanItselfBeUndone()
    {
        using var host = Open();
        var original = HostTests.Fixture(GameVersion.E, true);
        var saveId = Import(host, "emerald", original);
        var played = Emptied(CopyOf(saveId));
        await host.UpdateSaveAsync(saveId, played, HashOf(host, saveId));
        var backupId = await Latest(host, saveId);

        var preview = J(await host.PreviewRestoreAsync(saveId, backupId));
        Assert.Equal(0, preview.GetProperty("boxedBefore").GetInt32());
        Assert.Equal(1, preview.GetProperty("boxedAfter").GetInt32());
        var hash = preview.GetProperty("expectedHash").GetString()!;
        await Assert.ThrowsAsync<InvalidOperationException>(() => host.RestoreBackupAsync(saveId, backupId, new string('0', 64)));
        var count = (await Backups(host, saveId)).Count;
        await host.RestoreBackupAsync(saveId, backupId, hash);
        await host.RestoreBackupAsync(saveId, backupId, hash);
        Assert.Equal(CopyOf(saveId), original);
        Assert.Equal(count + 1, (await Backups(host, saveId)).Count);
        Assert.Contains("already matches", (await Assert.ThrowsAsync<InvalidOperationException>(() => host.PreviewRestoreAsync(saveId, backupId))).Message);

        // The restore's own backup holds the played copy.
        var undo = await Latest(host, saveId);
        await host.RestoreBackupAsync(saveId, undo, J(await host.PreviewRestoreAsync(saveId, undo)).GetProperty("expectedHash").GetString()!);
        Assert.Equal(played, CopyOf(saveId));
    }

    [Fact] public async Task ABackupCannotBringBackAPokemonNowInTheBank()
    {
        using var host = Open();
        var saveId = Import(host, "emerald", HostTests.Fixture(GameVersion.E, true));
        await host.DepositAsync(NewId(), saveId, 0, 0, HashOf(host, saveId));
        var held = CopyOf(saveId);
        var backupId = await Latest(host, saveId);
        Assert.Contains("Atlas Bank", (await Assert.ThrowsAsync<InvalidOperationException>(() => host.PreviewRestoreAsync(saveId, backupId))).Message);
        Assert.Contains("Atlas Bank", (await Assert.ThrowsAsync<InvalidOperationException>(() => host.RestoreBackupAsync(saveId, backupId, HashOf(host, saveId)))).Message);
        Assert.Equal(held, CopyOf(saveId));
        Assert.Single(Bank(host).EnumerateArray());
    }

    [Fact] public async Task ABackupCannotDropAPokemonWithdrawnAfterIt()
    {
        using var host = Open();
        var saveId = Import(host, "emerald", HostTests.Fixture(GameVersion.E, true));
        await host.DepositAsync(NewId(), saveId, 0, 0, HashOf(host, saveId));
        await host.WithdrawAsync(NewId(), Bank(host)[0].GetProperty("id").GetGuid(), saveId, 0, 0, HashOf(host, saveId));
        var held = CopyOf(saveId);
        var backupId = await Latest(host, saveId);
        var refused = await Assert.ThrowsAsync<InvalidOperationException>(() => host.PreviewRestoreAsync(saveId, backupId));
        Assert.Contains("Eevee", refused.Message);
        Assert.Contains("would be lost", refused.Message);
        Assert.Equal(held, CopyOf(saveId));
    }

    [Fact] public async Task ABackupCannotBringBackAReleasedPokemon()
    {
        using var host = Open();
        var saveId = Import(host, "emerald", HostTests.Fixture(GameVersion.E, true));
        await host.ApplyBatchAsync(NewId(), saveId, HashOf(host, saveId), [new TransferMove("release", 0, 0)]);
        var backupId = await Latest(host, saveId);
        Assert.Contains("Released", (await Assert.ThrowsAsync<InvalidOperationException>(() => host.PreviewRestoreAsync(saveId, backupId))).Message);
        // A played file holding it is refused the same way, instead of failing on a missing save.
        var older = HostTests.Fixture(GameVersion.E, true);
        older[0x1F800] ^= 0xff;
        Assert.Contains("Released", Assert.Throws<InvalidOperationException>(() => host.PreviewUpdate(saveId, older)).Message);
    }

    [Fact] public async Task AnotherSavesBackupIsRefused()
    {
        using var host = Open();
        var first = Import(host, "first", HostTests.Fixture(GameVersion.E, true));
        var secondBytes = HostTests.Fixture(GameVersion.E, false);
        secondBytes[0x1F800] ^= 0xff;
        var second = Import(host, "second", secondBytes);
        await host.UpdateSaveAsync(first, Emptied(CopyOf(first)), HashOf(host, first));
        var backupId = await Latest(host, first);
        Assert.Contains("does not belong", (await Assert.ThrowsAsync<InvalidOperationException>(() => host.PreviewRestoreAsync(second, backupId))).Message);
    }

    [Theory, InlineData(true), InlineData(false)]
    public async Task AnInterruptedRestoreSettlesFromTheSaveOnDisk(bool written)
    {
        string saveId;
        byte[] played;
        using (var host = Open())
        {
            saveId = Import(host, "emerald", HostTests.Fixture(GameVersion.E, true));
            played = Emptied(CopyOf(saveId));
            await host.UpdateSaveAsync(saveId, played, HashOf(host, saveId));
            var backupId = await Latest(host, saveId);
            await host.RestoreBackupAsync(saveId, backupId, HashOf(host, saveId));
        }
        var journal = Directory.GetFiles(Path.Combine(root, "journal"))
            .Single(f => File.ReadAllText(f).Contains("\"backup-restore\""));
        File.WriteAllText(journal, File.ReadAllText(journal).Replace("\"committed\"", "\"prepared\""));
        if (!written) File.WriteAllBytes(Path.Combine(root, "saves", saveId + ".sav"), played);
        using var reopened = Open();
        var operation = J(reopened.State()).GetProperty("operations").EnumerateArray().Single(o => o.GetProperty("kind").GetString() == "backup-restore");
        Assert.Equal(written ? "committed" : "aborted", operation.GetProperty("status").GetString());
        Assert.False(J(reopened.State()).GetProperty("needsAttention").GetBoolean());
    }
}
