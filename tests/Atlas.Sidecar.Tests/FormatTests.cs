using System.Buffers.Binary;
using System.Text.Json;
using Atlas.Sidecar;
using PKForge.Engine;
using PKHeX.Core;
using Xunit;

namespace Atlas.Sidecar.Tests;

/// <summary>
/// Deposit, return and export for later and GameCube formats, on disposable generated saves. This shows
/// Atlas and PKForge agree on the file they write; it is not evidence that a game accepts it.
/// Switch saves built from blank blocks cannot be reopened, so they have no coverage here.
/// </summary>
public sealed class FormatTests : IDisposable
{
    private readonly string root = Directory.CreateTempSubdirectory("atlas-format-").FullName;
    public void Dispose() => Directory.Delete(root, true);
    private static JsonElement J(object value) => JsonSerializer.SerializeToElement(value, new JsonSerializerOptions(JsonSerializerDefaults.Web));

    [Theory]
    [InlineData(GameVersion.C, "Crystal")]
    [InlineData(GameVersion.COLO, "Colosseum")]
    [InlineData(GameVersion.XD, "XD: Gale of Darkness")]
    [InlineData(GameVersion.B, "Black")]
    [InlineData(GameVersion.B2, "Black 2")]
    [InlineData(GameVersion.X, "X")]
    [InlineData(GameVersion.OR, "Omega Ruby")]
    [InlineData(GameVersion.SN, "Sun")]
    [InlineData(GameVersion.US, "Ultra Sun")]
    [InlineData(GameVersion.BD, "Brilliant Diamond")]
    public async Task ADepositAndReturnSurviveReopeningAndExport(GameVersion version, string game)
    {
        var bytes = Fixture(version);
        using var host = new AtlasHost(Path.Combine(root, "data"));
        Assert.Equal(game, J(host.PreviewSave(bytes)).GetProperty("review").GetProperty("gameName").GetString());
        var id = J(host.ImportSave("save", bytes, "save.sav")).GetProperty("saves")[0].GetProperty("id").GetString()!;
        string HashNow() => J(host.ReadSave(id)).GetProperty("hash").GetString()!;
        int Boxed() => J(host.ReadSave(id)).GetProperty("boxes").EnumerateArray().Sum(b => b.GetProperty("pokemon").GetArrayLength());
        JsonElement Bank() => J(host.State()).GetProperty("bank").GetProperty("entries");
        Assert.Equal(1, Boxed());

        await host.DepositAsync(Guid.NewGuid().ToString("D"), id, 0, 0, HashNow());
        Assert.Equal(0, Boxed());
        Assert.Equal(1, Bank().GetArrayLength());
        var atlasId = Bank()[0].GetProperty("atlasId").GetGuid();

        await host.WithdrawAsync(Guid.NewGuid().ToString("D"), Bank()[0].GetProperty("id").GetGuid(), id, 0, 0, HashNow());
        Assert.Equal(1, Boxed());
        Assert.Equal(0, Bank().GetArrayLength());
        var returned = J(host.ReadSave(id)).GetProperty("boxes")[0].GetProperty("pokemon")[0];
        Assert.Equal((int)Species.Eevee, returned.GetProperty("species").GetInt32());
        Assert.Equal(atlasId, returned.GetProperty("atlasId").GetGuid());

        var exported = Path.Combine(root, "exported.sav");
        host.ExportSave(id, exported);
        var written = File.ReadAllBytes(exported);
        Assert.Equal(bytes.Length, written.Length);
        // A GameCube save keeps the card's own file header.
        if (version is GameVersion.COLO or GameVersion.XD) Assert.Equal(bytes[..0x40], written[..0x40]);
        using var reopened = new SaveEngine().OpenSession(written, "exported.sav");
        Assert.Equal((int)Species.Eevee, reopened.ReadEntity(0, 0).Species);
    }

    private static void Describe(PKM pk, GameVersion version)
    {
        pk.Species = (ushort)Species.Eevee;
        pk.PID = 123456; pk.TID16 = 111; pk.SID16 = 222;
        if (pk.Format >= 6) pk.EncryptionConstant = 987654;
        pk.OriginalTrainerName = "TEST"; pk.Nickname = "EEVEE"; pk.Language = (int)LanguageID.English;
        pk.Version = version; pk.CurrentLevel = 20; pk.Move1 = (ushort)Move.Tackle; pk.Move1_PP = 35; pk.Ball = 4;
    }

    private static byte[] Record(PKM pk, GameVersion version)
    {
        Describe(pk, version);
        pk.RefreshChecksum();
        var record = new byte[pk.SIZE_STORED];
        pk.WriteDecryptedDataStored(record);
        return record;
    }

    internal static byte[] Fixture(GameVersion version)
    {
        if (version == GameVersion.C)
        {
            using var blank = new SaveEngine().OpenBlankSession(2);
            Assert.True(blank.ImportSlot(0, 0, Record(new PK2(), version), "pk2"));
            return blank.Serialize().ToArray();
        }
        if (version is GameVersion.COLO or GameVersion.XD) return GameCube(version == GameVersion.XD);

        var save = BlankSaveFile.Get(version, "TEST", LanguageID.English);
        // A new game stamps the Gen 7 Pokédex block; PKHeX's blank leaves it empty.
        if (save is SAV7 seven) BinaryPrimitives.WriteUInt32LittleEndian(seven.Zukan.Data, 0x2F120F17);
        var mon = save.BlankPKM;
        Describe(mon, version);
        mon.RefreshChecksum();
        save.SetBoxSlotAtIndex(mon, 0, 0, EntityImportSettings.None);
        var bytes = save.Write().ToArray();
        // 3DS saves are recognised by a footer mark the blank lacks.
        if (save is SAV6 or SAV7) BinaryPrimitives.WriteUInt32LittleEndian(bytes.AsSpan(bytes.Length - 0x1F0), 0x42454546);
        return bytes;
    }

    /// <summary>A .gci file as Dolphin's memory card folder holds it. Follows PKForge's own container tests.</summary>
    private static byte[] GameCube(bool xd)
    {
        var raw = new byte[xd ? XDCrypto.SAVE_SIZE : ColoCrypto.SAVE_SIZE];
        for (var index = 0; index < (xd ? 2 : 3); index++)
        {
            var slot = (xd ? XDCrypto.GetSlot(raw, index) : ColoCrypto.GetSlot(raw, index)).Span;
            BinaryPrimitives.WriteUInt32LittleEndian(slot, 0x101);
            BinaryPrimitives.WriteInt32BigEndian(slot[4..], index + 1);
            if (!xd) { ColoCrypto.SetChecksums(slot); ColoCrypto.Encrypt(slot); continue; }
            int[] offsets = [0xA8, 0xCCD8, 0x10E08, 0xA8, 0x1CA68, 0xF678, 0xA8, 0x1CB48];
            for (var i = 0; i < offsets.Length; i++)
            {
                var relative = offsets[i] - 0xA8;
                BinaryPrimitives.WriteUInt16BigEndian(slot[(0x40 + i * 4)..], (ushort)relative);
                BinaryPrimitives.WriteUInt16BigEndian(slot[(0x42 + i * 4)..], (ushort)(relative >> 16));
            }
            BinaryPrimitives.WriteUInt16BigEndian(slot[(0x20 + 5 * 2)..], 0x1774);
            BinaryPrimitives.WriteUInt16BigEndian(slot[(0x20 + 7 * 2)..], 0x2400);
            slot[0xA9] = slot[0xAA] = (byte)GCRegion.NTSC_U;
            XDCrypto.SetChecksums(slot, 0);
            XDCrypto.EncryptSlot(slot);
        }
        var file = new byte[raw.Length + 0x40];
        System.Text.Encoding.ASCII.GetBytes(xd ? "GXXE01" : "GC6E01").CopyTo(file, 0);
        raw.CopyTo(file, 0x40);
        using var session = new SaveEngine().OpenSession(file, "save.gci");
        Assert.True(session.ImportSlot(0, 0, Record(xd ? new XK3() : new CK3(), GameVersion.CXD), xd ? "xk3" : "ck3"));
        return session.Serialize().ToArray();
    }
}
