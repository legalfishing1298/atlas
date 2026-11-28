using System.Text.Json;
using Atlas.Sidecar;
using PKForge.Engine;
using PKHeX.Core;
using Xunit;

namespace Atlas.Sidecar.Tests;

/// <summary>Disposable generated Gen 1 saves. None of this is gameplay evidence.</summary>
public sealed class GameBoyTests : IDisposable
{
    private readonly string root = Directory.CreateTempSubdirectory("atlas-gb-").FullName;
    public void Dispose() => Directory.Delete(root, true);
    private static JsonElement J(object value) => JsonSerializer.SerializeToElement(value, new JsonSerializerOptions(JsonSerializerDefaults.Web));

    /// <summary>Box 1 holds <paramref name="count"/> records. A real cartridge sets the "boxes initialised" flag the first time the player changes boxes.</summary>
    private static byte[] Gen1(int count, bool changedBoxes)
    {
        using var blank = new SaveEngine().OpenBlankSession(1);
        for (var slot = 0; slot < count; slot++)
        {
            var mon = new PK1 { Species = 133, CurrentLevel = (byte)(12 + slot), Move1 = 33, OriginalTrainerName = "ASH", TID16 = (ushort)(1234 + slot), Nickname = "EEVEE" };
            var record = new byte[mon.SIZE_STORED];
            mon.WriteDecryptedDataStored(record);
            Assert.True(blank.ImportSlot(0, slot, record, "pk1"));
        }
        var bytes = blank.Serialize().ToArray();
        if (!changedBoxes) return bytes;
        Assert.True(SaveUtil.TryGetSaveFile(bytes, out var save));
        ((SAV1)save!).BoxesInitialized = true;
        return save.Write().ToArray();
    }

    private static (string Id, string Hash) Import(AtlasHost host, byte[] bytes)
    {
        var id = J(host.ImportSave("gb", bytes, "gb.sav")).GetProperty("saves")[0].GetProperty("id").GetString()!;
        return (id, J(host.ReadSave(id)).GetProperty("hash").GetString()!);
    }
    private static int Boxed(AtlasHost host, string id) => J(host.ReadSave(id)).GetProperty("boxes").EnumerateArray().Sum(b => b.GetProperty("pokemon").GetArrayLength());
    private static int Held(AtlasHost host, string list) => J(host.State()).GetProperty(list) is var value && list == "bank" ? value.GetProperty("entries").GetArrayLength() : value.GetArrayLength();

    [Theory, InlineData("deposit"), InlineData("release")]
    public async Task AMoveTheSaveWouldNotKeepIsRefusedAndChangesNothing(string kind)
    {
        using var host = new AtlasHost(root);
        var (id, hash) = Import(host, Gen1(1, changedBoxes: false));
        TransferMove[] moves = [new(kind, 0, 0)];

        var preview = Assert.Throws<InvalidOperationException>(() => host.PreviewBatch(id, hash, moves));
        Assert.Contains("change boxes once", preview.Message);
        await Assert.ThrowsAsync<InvalidOperationException>(() => host.ApplyBatchAsync(Guid.NewGuid().ToString("D"), id, hash, moves));

        Assert.Equal(hash, J(host.ReadSave(id)).GetProperty("hash").GetString());
        Assert.Equal(1, Boxed(host, id));
        Assert.Equal(0, Held(host, "bank"));
        Assert.Equal(0, Held(host, "released"));
    }

    [Theory]
    [InlineData(1, true)]
    [InlineData(2, false)]
    public async Task AGen1DepositAndReturnKeepExactlyOneCopy(int count, bool changedBoxes)
    {
        using var host = new AtlasHost(root);
        var (id, hash) = Import(host, Gen1(count, changedBoxes));

        await host.DepositAsync(Guid.NewGuid().ToString("D"), id, 0, 0, hash);
        Assert.Equal(count - 1, Boxed(host, id));
        var bankId = J(host.State()).GetProperty("bank").GetProperty("entries")[0].GetProperty("id").GetGuid();

        // Game Boy boxes are lists: the next free place is after the last Pokémon.
        await host.WithdrawAsync(Guid.NewGuid().ToString("D"), bankId, id, 0, count - 1, J(host.ReadSave(id)).GetProperty("hash").GetString()!);
        Assert.Equal(count, Boxed(host, id));
        Assert.Equal(0, Held(host, "bank"));
    }
}
