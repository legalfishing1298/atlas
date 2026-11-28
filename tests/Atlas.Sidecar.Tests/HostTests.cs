using System.Text.Json;
using Atlas.Sidecar;
using PKHeX.Core;
using Xunit;

namespace Atlas.Sidecar.Tests;

/// <summary>Disposable generated saves only. None of this is gameplay evidence.</summary>
public sealed partial class HostTests : IDisposable
{
    private readonly string root = Directory.CreateTempSubdirectory("atlas-host-").FullName;
    private AtlasHost Open() => new(root);
    private static JsonElement J(object value) => JsonSerializer.SerializeToElement(value, new JsonSerializerOptions(JsonSerializerDefaults.Web));
    public void Dispose() => Directory.Delete(root, true);

    /// <summary>Synthetic Emerald sector layout; never a gameplay or legality fixture.</summary>
    private static SAV3E BlankEmerald()
    {
        var data = new byte[0x20000];
        for (var group = 0; group < 2; group++)
            for (var sector = 0; sector < 14; sector++)
            {
                var offset = group * 0xE000 + sector * 0x1000;
                System.Buffers.Binary.BinaryPrimitives.WriteUInt16LittleEndian(data.AsSpan(offset + 0xFF4), (ushort)sector);
                System.Buffers.Binary.BinaryPrimitives.WriteUInt32LittleEndian(data.AsSpan(offset + 0xFF8), 0x08012025);
            }
        data[6] = data[7] = 0xff;
        var save = new SAV3E(data.AsMemory());
        save.Small[0xAC] = 2;
        save.Small[0x890] = 1;
        return save;
    }

    /// <summary>Synthetic Platinum partitions with just enough footer to be recognised.</summary>
    private static SAV4Pt BlankPlatinum()
    {
        var data = new byte[0x80000];
        foreach (var partition in new[] { 0, 0x40000 })
            foreach (var (offset, length) in new[] { (partition, 0xCF2C), (partition + 0xCF2C, 0x121E4) })
            {
                System.Buffers.Binary.BinaryPrimitives.WriteUInt32LittleEndian(data.AsSpan(offset + length - 0xC), (uint)length);
                System.Buffers.Binary.BinaryPrimitives.WriteUInt32LittleEndian(data.AsSpan(offset + length - 0x8), 0x20060623);
            }
        return new SAV4Pt(data) { Language = (int)LanguageID.English, OT = "TEST" };
    }

    private static byte[] Fixture(GameVersion version, bool withEevee, Action<PKM>? tweak = null)
    {
        SaveFile save = version == GameVersion.E ? BlankEmerald() : BlankPlatinum();
        if (withEevee)
        {
            var pk = save.BlankPKM;
            pk.Species = (ushort)Species.Eevee;
            pk.PID = 123456; pk.TID16 = 111; pk.SID16 = 222;
            pk.OriginalTrainerName = "TEST"; pk.Nickname = "EEVEE"; pk.Language = (int)LanguageID.English;
            pk.Version = version; pk.CurrentLevel = 20; pk.Move1 = (ushort)Move.Tackle; pk.Move1_PP = 35; pk.Ball = 4;
            tweak?.Invoke(pk);
            pk.RefreshChecksum();
            save.SetBoxSlotAtIndex(pk, 0, 0, EntityImportSettings.None);
        }
        return save.Write().ToArray();
    }

    private static string Import(AtlasHost host, string name, byte[] bytes)
    {
        var state = J(host.ImportSave(name, bytes, name + ".sav"));
        return state.GetProperty("saves").EnumerateArray().Single(s => s.GetProperty("name").GetString() == name).GetProperty("id").GetString()!;
    }

    private static string HashOf(AtlasHost host, string saveId) => J(host.ReadSave(saveId)).GetProperty("hash").GetString()!;
    private static int Count(AtlasHost host, string saveId) => J(host.ReadSave(saveId)).GetProperty("boxes").EnumerateArray().Sum(b => b.GetProperty("pokemon").GetArrayLength());
    private static JsonElement Bank(AtlasHost host) => J(host.State()).GetProperty("bank").GetProperty("entries");
    private static string NewId() => Guid.NewGuid().ToString("D");

    private static async Task<Guid> Deposit(AtlasHost host, string saveId)
    {
        await host.DepositAsync(NewId(), saveId, 0, 0, HashOf(host, saveId));
        return Bank(host)[0].GetProperty("id").GetGuid();
    }

    [Fact] public async Task DepositAndWithdrawMoveOneRecordWithBackupsAndRetries()
    {
        using var host = Open();
        var saveId = Import(host, "emerald", Fixture(GameVersion.E, true));
        var hash = HashOf(host, saveId);
        var plan = J(host.PreviewDeposit(saveId, 0, 0, hash));
        Assert.Equal(0, Bank(host).GetArrayLength());
        Assert.Equal(hash, HashOf(host, saveId));

        var operation = plan.GetProperty("operationId").GetString()!;
        await host.DepositAsync(operation, saveId, 0, 0, hash);
        await host.DepositAsync(operation, saveId, 0, 0, hash);
        Assert.Equal(1, Bank(host).GetArrayLength());
        Assert.Equal(0, Count(host, saveId));

        var bankId = Bank(host)[0].GetProperty("id").GetGuid();
        var detail = J(host.BankDetail(bankId));
        Assert.Equal("Eevee", detail.GetProperty("speciesName").GetString());
        Assert.Equal("Tackle", detail.GetProperty("moves")[0].GetString());
        Assert.Equal(6, detail.GetProperty("ivs").GetArrayLength());
        Assert.Equal("Eevee", J(host.State()).GetProperty("operations")[0].GetProperty("speciesName").GetString());
        var before = HashOf(host, saveId);
        host.PreviewWithdraw(bankId, saveId, 0, 0, before);
        Assert.Equal(before, HashOf(host, saveId));
        await host.WithdrawAsync(NewId(), bankId, saveId, 0, 0, before);
        Assert.Equal(0, Bank(host).GetArrayLength());
        Assert.Equal(1, Count(host, saveId));
        Assert.Equal(2, J(await host.BackupsAsync(saveId)).GetArrayLength());
    }

    private static JsonElement Released(AtlasHost host) => J(host.State()).GetProperty("released");

    [Fact] public async Task ReleasingFromTheBankIsRecoverableUntilEmptied()
    {
        using var host = Open();
        var saveId = Import(host, "emerald", Fixture(GameVersion.E, true));
        var bankId = await Deposit(host, saveId);
        var atlasId = Bank(host)[0].GetProperty("atlasId").GetGuid();

        host.SetPokemonNotes(atlasId, new(Protected: true));
        Assert.Throws<InvalidOperationException>(() => host.ReleaseFromBank(NewId(), [bankId]));
        Assert.Equal(1, Bank(host).GetArrayLength());
        host.SetPokemonNotes(atlasId, new(Protected: false));

        var operation = NewId();
        host.ReleaseFromBank(operation, [bankId]);
        host.ReleaseFromBank(operation, [bankId]); // a retry repeats nothing
        Assert.Equal(0, Bank(host).GetArrayLength());
        var gone = Released(host).EnumerateArray().Single();
        Assert.Equal(atlasId, gone.GetProperty("atlasId").GetGuid());
        Assert.Equal("Released (can be restored)", J(host.PokemonProfile(atlasId)).GetProperty("where").GetString());
        Assert.Contains(J(host.PokemonProfile(atlasId)).GetProperty("journey").EnumerateArray(), s => s.GetProperty("kind").GetString() == "bank-release");

        host.RestoreReleased(NewId(), [gone.GetProperty("id").GetGuid()]);
        Assert.Equal(0, Released(host).GetArrayLength());
        Assert.Equal(atlasId, Bank(host)[0].GetProperty("atlasId").GetGuid()); // the same Pokémon, same identity

        host.ReleaseFromBank(NewId(), [Bank(host)[0].GetProperty("id").GetGuid()]);
        host.PurgeReleased(NewId(), [Released(host)[0].GetProperty("id").GetGuid()]);
        Assert.Equal(0, Released(host).GetArrayLength());
        Assert.Throws<InvalidOperationException>(() => host.PokemonProfile(atlasId));

        // An old copy of the same Pokémon is not taken in again as if new.
        var older = Import(host, "older", Fixture(GameVersion.E, true, pk => pk.CurrentLevel = 21));
        var refusal = J(host.PreviewBatch(older, HashOf(host, older), [new TransferMove("deposit", 0, 0)])).GetProperty("items")[0].GetProperty("refusal").GetString();
        Assert.Contains("released this Pokémon from Atlas for good", refusal);
    }

    [Fact] public async Task ReleasingFromASaveIsReviewedBackedUpAndRestorable()
    {
        using var host = Open();
        var saveId = Import(host, "emerald", Fixture(GameVersion.E, true));
        var hash = HashOf(host, saveId);
        var moves = new[] { new TransferMove("release", 0, 0) };
        var review = J(host.PreviewBatch(saveId, hash, moves));
        Assert.Equal(JsonValueKind.Null, review.GetProperty("items")[0].GetProperty("refusal").ValueKind);
        Assert.Equal(hash, HashOf(host, saveId)); // a preview writes nothing
        Assert.Equal(0, Released(host).GetArrayLength());

        var operation = review.GetProperty("operationId").GetString()!;
        await host.ApplyBatchAsync(operation, saveId, hash, moves);
        await host.ApplyBatchAsync(operation, saveId, hash, moves);
        Assert.Equal(0, Count(host, saveId));
        Assert.Equal(0, Bank(host).GetArrayLength());
        Assert.Equal(1, Released(host).GetArrayLength());
        Assert.Equal(1, J(await host.BackupsAsync(saveId)).GetArrayLength());

        // Restored into the Bank, from where it can go back into any save.
        host.RestoreReleased(NewId(), [Released(host)[0].GetProperty("id").GetGuid()]);
        Assert.Equal(1, Bank(host).GetArrayLength());
        Assert.Equal("Eevee", Bank(host)[0].GetProperty("speciesName").GetString());
    }

    [Fact] public async Task ProtectedPokemonStayPutAndNotesNeverTouchNativeData()
    {
        using var host = Open();
        var saveId = Import(host, "emerald", Fixture(GameVersion.E, true));
        var boxed = J(host.ReadSave(saveId)).GetProperty("boxes")[0].GetProperty("pokemon")[0];
        Assert.Equal(JsonValueKind.Null, boxed.GetProperty("atlasId").ValueKind); // not known to Atlas yet
        await host.DepositAsync(NewId(), saveId, 0, 0, HashOf(host, saveId));
        var stored = Bank(host)[0];
        var bankId = stored.GetProperty("id").GetGuid();
        var atlasId = stored.GetProperty("atlasId").GetGuid();
        var data = Convert.ToBase64String(J(host.BankDetail(bankId)).GetProperty("ivs").GetRawText().Select(c => (byte)c).ToArray());

        host.SetPokemonNotes(atlasId, new(Favorite: true, Protected: true, Notes: " First catch ", Tags: ["Shiny hunt", "shiny hunt", " "], Teams: ["Johto"]));
        var saved = host.PokemonNotesFor(atlasId);
        Assert.True(saved.Protected);
        Assert.Equal("First catch", saved.Notes);
        Assert.Equal(["Shiny hunt"], saved.Tags);
        Assert.True(Bank(host)[0].GetProperty("protected").GetBoolean());

        var hash = HashOf(host, saveId);
        var refused = J(host.PreviewBatch(saveId, hash, [new TransferMove("withdraw", 0, 0, bankId)])).GetProperty("items")[0];
        Assert.Contains("protected", refused.GetProperty("refusal").GetString());
        await Assert.ThrowsAsync<InvalidOperationException>(() => host.WithdrawAsync(NewId(), bankId, saveId, 0, 0, hash));
        Assert.Equal(1, Bank(host).GetArrayLength());
        Assert.Equal(hash, HashOf(host, saveId));
        Assert.Throws<InvalidOperationException>(() => host.SetPokemonNotes(atlasId, new(Tags: [new string('x', 31)])));
        Assert.Throws<InvalidOperationException>(() => host.PokemonNotesFor(Guid.NewGuid()));

        host.SetPokemonNotes(atlasId, saved with { Protected = false });
        await host.WithdrawAsync(NewId(), bankId, saveId, 0, 0, hash);
        var back = J(host.ReadSave(saveId)).GetProperty("boxes")[0].GetProperty("pokemon")[0];
        Assert.Equal(atlasId.ToString(), back.GetProperty("atlasId").GetString()); // the same Pokémon, its notes kept
        Assert.True(host.PokemonNotesFor(atlasId).Favorite);
        Assert.Equal(data, Convert.ToBase64String(J(host.ReadSave(saveId)).GetProperty("boxes")[0].GetProperty("pokemon")[0].GetProperty("ivs").GetRawText().Select(c => (byte)c).ToArray()));
    }

    [Fact] public async Task AProfileFollowsOnePokemonWhereverItIs()
    {
        using var host = Open();
        var saveId = Import(host, "Hoenn", Fixture(GameVersion.E, true));
        await host.DepositAsync(NewId(), saveId, 0, 0, HashOf(host, saveId));
        var atlasId = Bank(host)[0].GetProperty("atlasId").GetGuid();
        var inBank = J(host.PokemonProfile(atlasId));
        Assert.Equal("Eevee", inBank.GetProperty("speciesName").GetString());
        Assert.StartsWith("Atlas Bank", inBank.GetProperty("where").GetString());
        var tackle = inBank.GetProperty("moveDetails")[0];
        Assert.Equal("Tackle", tackle.GetProperty("name").GetString());
        Assert.Equal("Normal", tackle.GetProperty("type").GetString());
        Assert.True(tackle.GetProperty("pp").GetInt32() > 0);
        Assert.True(inBank.GetProperty("ribbonList").GetArrayLength() > 0); // Gen 3 has contest and other ribbons
        Assert.DoesNotContain(inBank.GetProperty("ribbonList").EnumerateArray(), r => r.GetProperty("earned").GetBoolean());
        var steps = inBank.GetProperty("journey").EnumerateArray().Select(j => j.GetProperty("kind").GetString()!).ToArray();
        Assert.Equal(["registered", "deposit"], steps);

        var bankId = Bank(host)[0].GetProperty("id").GetGuid();
        await host.WithdrawAsync(NewId(), bankId, saveId, 0, 0, HashOf(host, saveId));
        var inSave = J(host.PokemonProfile(atlasId));
        Assert.Equal("Hoenn, box 1", inSave.GetProperty("where").GetString());
        Assert.Equal(3, inSave.GetProperty("journey").GetArrayLength());
        Assert.Contains("Emerald", inSave.GetProperty("journey")[2].GetProperty("game").GetString());
        Assert.Throws<InvalidOperationException>(() => host.PokemonProfile(Guid.NewGuid()));
    }

    [Fact] public void BoxedPokemonCarryReadOnlySummaryFacts()
    {
        using var host = Open();
        var emerald = Import(host, "Hoenn", Fixture(GameVersion.E, true));
        var eevee = J(host.ReadSave(emerald)).GetProperty("boxes")[0].GetProperty("pokemon")[0];
        Assert.Equal(["Normal"], eevee.GetProperty("types").EnumerateArray().Select(t => t.GetString()!).ToArray());
        Assert.Equal("Poké Ball", eevee.GetProperty("ball").GetString());
        Assert.Contains("Emerald", eevee.GetProperty("originGame").GetString());
        Assert.Equal(0, eevee.GetProperty("ribbons").GetInt32());
        Assert.Equal(0, eevee.GetProperty("marks").GetInt32());
    }

    [Fact] public void OriginBallItemAndTitleComeFromTheNativeRecordOnly()
    {
        using var host = Open();
        // Generated Emerald record: Great Ball, Leftovers (Gen 3 item 200), Cool Ribbons up to Master.
        var emerald = Import(host, "Hoenn", Fixture(GameVersion.E, true, pk => { pk.Ball = 3; pk.HeldItem = 200; ((PK3)pk).RibbonCountG3Cool = 4; }));
        var eevee = J(host.ReadSave(emerald)).GetProperty("boxes")[0].GetProperty("pokemon")[0];
        // Gen 3 games show no origin symbol; Atlas must not derive one from the game it is in now.
        Assert.Equal("", eevee.GetProperty("originMark").GetString());
        Assert.Equal(3, eevee.GetProperty("ballId").GetInt32());
        Assert.Equal(234, eevee.GetProperty("heldItemId").GetInt32());
        Assert.Equal("Leftovers", eevee.GetProperty("item").GetString());
        Assert.Equal(JsonValueKind.Null, eevee.GetProperty("affixedRibbon").ValueKind);
        // Cool counts as one stored ribbon field; PKHeX's computed Contest Memory count for Gen 3 is not a ribbon it holds.
        Assert.Equal(1, eevee.GetProperty("ribbons").GetInt32());
        var earned = eevee.GetProperty("earned").EnumerateArray().Single();
        Assert.Equal("RibbonCountG3Cool", earned.GetProperty("id").GetString());
        Assert.Equal(4, earned.GetProperty("count").GetInt32());
    }

    [Fact] public async Task StaleDuplicateAndOccupiedRequestsAreRejected()
    {
        using var host = Open();
        var bytes = Fixture(GameVersion.E, true);
        var saveId = Import(host, "emerald", bytes);
        Assert.Throws<InvalidOperationException>(() => host.ImportSave("again", bytes, "again.sav"));
        await Assert.ThrowsAsync<InvalidOperationException>(() => host.DepositAsync(NewId(), saveId, 0, 0, new string('0', 64)));
        Assert.Throws<InvalidOperationException>(() => host.PreviewDeposit(saveId, -1, 0, HashOf(host, saveId)));
        Assert.Throws<InvalidOperationException>(() => host.PreviewDeposit(saveId, 0, 1, HashOf(host, saveId)));
        await Assert.ThrowsAsync<InvalidOperationException>(() => host.DispatchAsync("edit_pokemon", J(new { })));
        Assert.Equal(0, Bank(host).GetArrayLength());
    }

    [Fact] public async Task ForwardTransferThenReturnRestoresThroughPKForgeHistory()
    {
        using var host = Open();
        var emerald = Import(host, "emerald", Fixture(GameVersion.E, true));
        var platinum = Import(host, "platinum", Fixture(GameVersion.Pt, false));
        var bankId = await Deposit(host, emerald);

        var preview = J(host.PreviewWithdraw(bankId, platinum, 0, 0, HashOf(host, platinum)));
        Assert.False(preview.GetProperty("backwards").GetBoolean());
        await host.WithdrawAsync(NewId(), bankId, platinum, 0, 0, HashOf(host, platinum));
        Assert.Equal(1, Count(host, platinum));

        var returned = await Deposit(host, platinum);
        var back = J(host.PreviewWithdraw(returned, emerald, 0, 0, HashOf(host, emerald)));
        await host.WithdrawAsync(NewId(), returned, emerald, 0, 0, HashOf(host, emerald));
        var eevee = J(host.ReadSave(emerald)).GetProperty("boxes")[0].GetProperty("pokemon")[0];
        Assert.Equal((int)Species.Eevee, eevee.GetProperty("species").GetInt32());
        Assert.Equal("TEST", eevee.GetProperty("originalTrainer").GetString());
        Assert.True(Directory.GetFiles(Path.Combine(root, "pokemon-history")).Length > 0, back.ToString());
    }

    [Theory]
    [InlineData("deposit", true), InlineData("deposit", false), InlineData("withdraw", true), InlineData("withdraw", false)]
    public async Task InterruptedOperationsEndWithExactlyOneCopy(string kind, bool saveWasWritten)
    {
        string saveId, operationId = NewId();
        byte[] before;
        using (var host = Open())
        {
            saveId = Import(host, "emerald", Fixture(GameVersion.E, true));
            if (kind == "withdraw") await Deposit(host, saveId);
            before = File.ReadAllBytes(Path.Combine(root, "saves", saveId + ".sav"));
            if (kind == "deposit") await host.DepositAsync(operationId, saveId, 0, 0, HashOf(host, saveId));
            else await host.WithdrawAsync(operationId, Bank(host)[0].GetProperty("id").GetGuid(), saveId, 0, 0, HashOf(host, saveId));
        }
        // Rewind to a crash: journal still "prepared", and the Bank holds the record (both copies
        // for a written deposit or unwritten withdrawal; a leftover copy otherwise).
        var journal = Path.Combine(root, "journal", operationId + ".json");
        File.WriteAllText(journal, File.ReadAllText(journal).Replace("\"committed\"", "\"prepared\""));
        var savePath = Path.Combine(root, "saves", saveId + ".sav");
        if (!saveWasWritten) File.WriteAllBytes(savePath, before);
        var native = File.ReadAllBytes(Directory.GetFiles(Path.Combine(root, "native"))[0]);
        using (var bankOnly = new BankProbe(root))
        {
            if (bankOnly.Bank.Count == 0) bankOnly.Restore(journal, native);
        }
        using var reopened = Open();
        var state = J(reopened.State());
        Assert.False(state.GetProperty("needsAttention").GetBoolean(), state.ToString());
        Assert.All(Bank(reopened).EnumerateArray(), e => Assert.Equal(JsonValueKind.String, e.GetProperty("atlasId").ValueKind));
        Assert.Equal(1, Bank(reopened).GetArrayLength() + Count(reopened, saveId));
    }

    [Fact] public async Task UnexplainedSaveChangeBecomesAConflictAndPausesTransfers()
    {
        string saveId, operationId = NewId();
        using (var host = Open())
        {
            saveId = Import(host, "emerald", Fixture(GameVersion.E, true));
            await host.DepositAsync(operationId, saveId, 0, 0, HashOf(host, saveId));
        }
        var journal = Path.Combine(root, "journal", operationId + ".json");
        File.WriteAllText(journal, File.ReadAllText(journal).Replace("\"committed\"", "\"prepared\""));
        // Neither the planned result nor the starting bytes: one byte past the save sectors.
        var changed = File.ReadAllBytes(Path.Combine(root, "saves", saveId + ".sav"));
        changed[0x1F800] ^= 0xff;
        File.WriteAllBytes(Path.Combine(root, "saves", saveId + ".sav"), changed);
        using var reopened = Open();
        Assert.True(J(reopened.State()).GetProperty("needsAttention").GetBoolean());
        Assert.Throws<InvalidOperationException>(() => reopened.PreviewDeposit(saveId, 0, 0, HashOf(reopened, saveId)));
    }

    private static string AtlasId(AtlasHost host) => Bank(host)[0].GetProperty("atlasId").GetString()!;
    private int Identities() => JsonDocument.Parse(File.ReadAllText(Path.Combine(root, "identities.json"))).RootElement.GetArrayLength();
    private static async Task Withdraw(AtlasHost host, string saveId, int slot) =>
        await host.WithdrawAsync(NewId(), Bank(host)[0].GetProperty("id").GetGuid(), saveId, 0, slot, HashOf(host, saveId));
    /// <summary>The same record in a second, different save file.</summary>
    private static byte[] Variant(byte[] bytes) { var copy = bytes.ToArray(); copy[0x1F800] ^= 0xff; return copy; }

    [Fact] public async Task IdentitySurvivesRoundTripsAndConversion()
    {
        using var host = Open();
        var emerald = Import(host, "emerald", Fixture(GameVersion.E, true));
        var platinum = Import(host, "platinum", Fixture(GameVersion.Pt, false));
        await Deposit(host, emerald);
        var id = AtlasId(host);

        await Withdraw(host, emerald, 0);
        await Deposit(host, emerald);
        Assert.Equal(id, AtlasId(host));

        await Withdraw(host, platinum, 0);
        await Deposit(host, platinum);
        Assert.Equal(id, AtlasId(host));
        Assert.Equal(1, Identities());
        var journey = J(host.BankDetail(Bank(host)[0].GetProperty("id").GetGuid())).GetProperty("journey");
        Assert.Equal(5, journey.GetArrayLength());
        Assert.Equal("platinum", journey[4].GetProperty("saveName").GetString());
    }

    [Fact] public async Task ASecondCopyIsRefusedWhereverTheFirstIs()
    {
        using var host = Open();
        var bytes = Fixture(GameVersion.E, true);
        var first = Import(host, "first", bytes);
        var second = Import(host, "second", Variant(bytes));
        var empty = Import(host, "empty", Fixture(GameVersion.E, false));
        await Deposit(host, first);

        // Already in the Bank.
        Assert.Contains("already holds", Assert.Throws<InvalidOperationException>(() => host.PreviewDeposit(second, 0, 0, HashOf(host, second))).Message);
        // Already present in the destination.
        Assert.Contains("already appears", (await Assert.ThrowsAsync<InvalidOperationException>(() => Withdraw(host, second, 1))).Message);
        // Recorded in another save.
        await Withdraw(host, empty, 0);
        Assert.Contains("recorded this Pokémon", Assert.Throws<InvalidOperationException>(() => host.PreviewDeposit(second, 0, 0, HashOf(host, second))).Message);
        Assert.Equal(0, Bank(host).GetArrayLength());
        Assert.Equal(1, Identities());
    }

    [Fact] public async Task BankRecordsWithoutAnIdentityAreAdoptedOnce()
    {
        string saveId;
        using (var host = Open())
        {
            saveId = Import(host, "emerald", Fixture(GameVersion.E, true));
            await Deposit(host, saveId);
        }
        File.Delete(Path.Combine(root, "identities.json"));
        string id;
        using (var host = Open()) id = AtlasId(host);
        using var again = Open();
        Assert.Equal(id, AtlasId(again));
        Assert.Equal(1, Identities());
    }

    [Fact] public async Task ExportWritesAVerifiedNewFileAndNeverReplacesOne()
    {
        var outside = Directory.CreateTempSubdirectory("atlas-export-");
        try
        {
            using var host = Open();
            var original = Fixture(GameVersion.E, true);
            var saveId = Import(host, "emerald", original);
            await Deposit(host, saveId);
            var target = Path.Combine(outside.FullName, "export.sav");

            host.ExportSave(saveId, target);
            var exported = File.ReadAllBytes(target);
            Assert.Equal(File.ReadAllBytes(Path.Combine(root, "saves", saveId + ".sav")), exported);
            // An independent parser reads the file: the deposited Pokémon is gone from it.
            var parsed = SaveUtil.GetSaveFile(exported.ToArray().AsMemory());
            Assert.Equal((ushort)0, Assert.IsType<SAV3E>(parsed).GetBoxSlotAtIndex(0, 0).Species);

            File.WriteAllBytes(target, original);
            Assert.Contains("already exists", Assert.Throws<InvalidOperationException>(() => host.ExportSave(saveId, target)).Message);
            Assert.Equal(original, File.ReadAllBytes(target));
            Assert.Throws<InvalidOperationException>(() => host.ExportSave(saveId, Path.Combine(root, "saves", "x.sav")));
            Assert.Throws<InvalidOperationException>(() => host.ExportSave(saveId, "relative.sav"));
            Assert.Throws<InvalidOperationException>(() => host.ImportSave("back again", exported, "export.sav"));
            Assert.Single(Directory.GetFiles(outside.FullName));
        }
        finally { outside.Delete(true); }
    }

    private byte[] CopyOf(string saveId) => File.ReadAllBytes(Path.Combine(root, "saves", saveId + ".sav"));
    private static SAV3E Parse(byte[] bytes) => Assert.IsType<SAV3E>(SaveUtil.GetSaveFile(bytes.ToArray().AsMemory()));
    /// <summary>Stands in for gameplay: edits an exported file outside Atlas.</summary>
    private static byte[] Played(byte[] bytes, Action<SAV3E> change) { var save = Parse(bytes); change(save); return save.Write().ToArray(); }

    [Fact] public async Task UpdatingFromAPlayedFileKeepsIdentityAndBacksUpTheOldCopy()
    {
        using var host = Open();
        var saveId = Import(host, "emerald", Fixture(GameVersion.E, true));
        await Deposit(host, saveId);
        var id = AtlasId(host);
        await Withdraw(host, saveId, 0);

        var played = Played(CopyOf(saveId), save =>
        {
            var pk = save.GetBoxSlotAtIndex(0, 0); pk.CurrentLevel = 45; pk.RefreshChecksum();
            save.SetBoxSlotAtIndex(pk, 0, 5, EntityImportSettings.None);
            save.SetBoxSlotAtIndex(save.BlankPKM, 0, 0, EntityImportSettings.None);
        });
        var preview = J(host.PreviewUpdate(saveId, played));
        Assert.Empty(preview.GetProperty("missing").EnumerateArray());
        var hash = preview.GetProperty("expectedHash").GetString()!;
        await Assert.ThrowsAsync<InvalidOperationException>(() => host.UpdateSaveAsync(saveId, played, new string('0', 64)));
        var backupsBefore = J(await host.BackupsAsync(saveId)).GetArrayLength();
        await host.UpdateSaveAsync(saveId, played, hash);
        await host.UpdateSaveAsync(saveId, played, hash);
        Assert.Equal(played, CopyOf(saveId));
        Assert.Equal(backupsBefore + 1, J(await host.BackupsAsync(saveId)).GetArrayLength());

        await host.DepositAsync(NewId(), saveId, 0, 5, HashOf(host, saveId));
        Assert.Equal(id, AtlasId(host));
        Assert.Equal(1, Identities());
    }

    [Fact] public async Task AnOlderFileCannotBringBackABankedPokemon()
    {
        using var host = Open();
        var original = Fixture(GameVersion.E, true);
        var saveId = Import(host, "emerald", original);
        await Deposit(host, saveId);
        var held = CopyOf(saveId);
        // Same trainer and game; the banked record sits in a box, or in the party.
        var older = Variant(original);
        Assert.Contains("Atlas Bank", Assert.Throws<InvalidOperationException>(() => host.PreviewUpdate(saveId, older)).Message);
        var inParty = Played(original, save =>
        {
            var pk = save.GetBoxSlotAtIndex(0, 0);
            save.SetBoxSlotAtIndex(save.BlankPKM, 0, 0, EntityImportSettings.None);
            save.SetPartySlotAtIndex(pk, 0, EntityImportSettings.None);
        });
        Assert.Contains("Atlas Bank", Assert.Throws<InvalidOperationException>(() => host.PreviewUpdate(saveId, inParty)).Message);
        Assert.Equal(held, CopyOf(saveId));
    }

    [Fact] public async Task TradesAreAcceptedOnlyAfterTheSourceNoLongerHoldsThePokemon()
    {
        using var host = Open();
        var source = Import(host, "source", Fixture(GameVersion.E, true));
        var otherBytes = Variant(Fixture(GameVersion.E, false));
        var other = Import(host, "other", otherBytes);
        await Deposit(host, source);
        await Withdraw(host, source, 0);
        var record = Parse(CopyOf(source)).GetBoxSlotAtIndex(0, 0);
        var received = Played(otherBytes, save => save.SetBoxSlotAtIndex(record, 0, 0, EntityImportSettings.None));

        Assert.Contains("also in", Assert.Throws<InvalidOperationException>(() => host.PreviewUpdate(other, received)).Message);

        var sent = Played(CopyOf(source), save => save.SetBoxSlotAtIndex(save.BlankPKM, 0, 0, EntityImportSettings.None));
        var preview = J(host.PreviewUpdate(source, sent));
        Assert.Equal("Eevee", preview.GetProperty("missing")[0].GetString());
        await host.UpdateSaveAsync(source, sent, preview.GetProperty("expectedHash").GetString()!);
        await host.UpdateSaveAsync(other, received, HashOf(host, other));
        await host.DepositAsync(NewId(), other, 0, 0, HashOf(host, other));
        Assert.Equal(1, Identities());
    }

    [Theory, InlineData(true), InlineData(false)]
    public async Task AnInterruptedUpdateSettlesFromTheSaveOnDisk(bool written)
    {
        string saveId;
        byte[] before, played;
        using (var host = Open())
        {
            saveId = Import(host, "emerald", Fixture(GameVersion.E, true));
            before = CopyOf(saveId);
            played = Played(before, save => save.SetBoxSlotAtIndex(save.BlankPKM, 0, 0, EntityImportSettings.None));
            await host.UpdateSaveAsync(saveId, played, HashOf(host, saveId));
        }
        var journal = Directory.GetFiles(Path.Combine(root, "journal")).Single();
        File.WriteAllText(journal, File.ReadAllText(journal).Replace("\"committed\"", "\"prepared\""));
        if (!written) File.WriteAllBytes(Path.Combine(root, "saves", saveId + ".sav"), before);
        using var reopened = Open();
        var operation = J(reopened.State()).GetProperty("operations")[0];
        Assert.Equal(written ? "committed" : "aborted", operation.GetProperty("status").GetString());
        Assert.False(J(reopened.State()).GetProperty("needsAttention").GetBoolean());
    }

    [Fact] public void AnotherGameCannotReplaceASave()
    {
        using var host = Open();
        var saveId = Import(host, "emerald", Fixture(GameVersion.E, true));
        Assert.Contains("different game", Assert.Throws<InvalidOperationException>(() => host.PreviewUpdate(saveId, Fixture(GameVersion.Pt, false))).Message);
    }

    /// <summary>The generated Emerald with a second, different record in slot 2.</summary>
    private static byte[] TwoRecords() => Played(Fixture(GameVersion.E, true), save =>
    {
        var pk = save.GetBoxSlotAtIndex(0, 0);
        pk.Species = (ushort)Species.Pikachu; pk.PID = 9999; pk.ClearNickname(); pk.RefreshChecksum();
        save.SetBoxSlotAtIndex(pk, 0, 1, EntityImportSettings.None);
    });

    [Fact] public async Task ManyMovesApplyAsOneWriteWithOneBackup()
    {
        using var host = Open();
        var saveId = Import(host, "emerald", TwoRecords());
        var hash = HashOf(host, saveId);
        TransferMove[] store = [new("deposit", 0, 0, BankBox: 0, BankSlot: 7), new("deposit", 0, 1, BankBox: 0, BankSlot: 3)];
        var preview = J(host.PreviewBatch(saveId, hash, store));
        Assert.All(preview.GetProperty("items").EnumerateArray(), i => Assert.Equal(JsonValueKind.Null, i.GetProperty("refusal").ValueKind));
        Assert.Equal(0, Bank(host).GetArrayLength());

        var operation = preview.GetProperty("operationId").GetString()!;
        await host.ApplyBatchAsync(operation, saveId, hash, store);
        await host.ApplyBatchAsync(operation, saveId, hash, store);
        Assert.Equal(0, Count(host, saveId));
        Assert.Equal([3, 7], Bank(host).EnumerateArray().Select(e => e.GetProperty("slot").GetInt32()).Order());
        Assert.Equal(1, J(await host.BackupsAsync(saveId)).GetArrayLength());
        Assert.Equal(2, J(host.State()).GetProperty("operations").GetArrayLength());

        // Both directions at once, reusing a slot that a deposit frees.
        var eevee = Bank(host).EnumerateArray().Single(e => e.GetProperty("speciesName").GetString() == "Eevee").GetProperty("id").GetGuid();
        var pikachu = Bank(host).EnumerateArray().Single(e => e.GetProperty("speciesName").GetString() == "Pikachu").GetProperty("id").GetGuid();
        await host.WithdrawAsync(NewId(), eevee, saveId, 0, 0, HashOf(host, saveId));
        TransferMove[] swap = [new("withdraw", 0, 0, pikachu), new("deposit", 0, 0)];
        await host.ApplyBatchAsync(NewId(), saveId, HashOf(host, saveId), swap);
        Assert.Equal("Pikachu", J(host.ReadSave(saveId)).GetProperty("boxes")[0].GetProperty("pokemon")[0].GetProperty("speciesName").GetString());
        Assert.Equal("Eevee", Bank(host)[0].GetProperty("speciesName").GetString());
        Assert.Equal(2, Identities());
    }

    [Fact] public async Task ARefusedMoveStaysPutWhileTheOthersProceed()
    {
        using var host = Open();
        var saveId = Import(host, "emerald", TwoRecords());
        var hash = HashOf(host, saveId);
        TransferMove[] moves = [new("deposit", 0, 0), new("deposit", 0, 9), new("withdraw", 0, 2, Guid.NewGuid())];
        var items = J(host.PreviewBatch(saveId, hash, moves)).GetProperty("items");
        Assert.Equal(JsonValueKind.Null, items[0].GetProperty("refusal").ValueKind);
        Assert.Equal("That slot is empty.", items[1].GetProperty("refusal").GetString());
        Assert.Equal("That Pokémon is not in the Bank.", items[2].GetProperty("refusal").GetString());
        // Applying a batch that still contains a refused move changes nothing.
        await Assert.ThrowsAsync<InvalidOperationException>(() => host.ApplyBatchAsync(NewId(), saveId, hash, moves));
        Assert.Equal(hash, HashOf(host, saveId));
        await host.ApplyBatchAsync(NewId(), saveId, hash, [moves[0]]);
        Assert.Equal(1, Bank(host).GetArrayLength());
        Assert.Equal(1, Count(host, saveId));
    }

    [Theory, InlineData(true), InlineData(false)]
    public async Task AnInterruptedBatchSettlesEveryMoveTogether(bool written)
    {
        string saveId, operationId = NewId();
        byte[] before;
        using (var host = Open())
        {
            saveId = Import(host, "emerald", TwoRecords());
            before = CopyOf(saveId);
            await host.ApplyBatchAsync(operationId, saveId, HashOf(host, saveId), [new("deposit", 0, 0), new("deposit", 0, 1)]);
        }
        var journal = Path.Combine(root, "journal", operationId + ".json");
        File.WriteAllText(journal, File.ReadAllText(journal).Replace("\"committed\"", "\"prepared\""));
        if (!written) File.WriteAllBytes(Path.Combine(root, "saves", saveId + ".sav"), before);
        using var reopened = Open();
        Assert.False(J(reopened.State()).GetProperty("needsAttention").GetBoolean());
        Assert.Equal(written ? 2 : 0, Bank(reopened).GetArrayLength());
        Assert.Equal(written ? 0 : 2, Count(reopened, saveId));
    }

    private string SessionSave(string saveId) => Path.Combine(root, "sessions", saveId, "game.sav");
    private static string SessionState(AtlasHost host) => J(host.State()).GetProperty("saves")[0].GetProperty("session").GetString() ?? "none";
    private static async Task<string> Finish(AtlasHost host, string saveId) => J(await host.FinishSessionAsync(saveId)).GetProperty("outcome").GetString()!;

    [Fact] public async Task APlaySessionLocksTheSaveAndBringsPlayedProgressBack()
    {
        using var host = Open();
        var saveId = Import(host, "emerald", Fixture(GameVersion.E, true));
        host.StartSession(saveId);
        Assert.Equal(CopyOf(saveId), File.ReadAllBytes(SessionSave(saveId)));
        Assert.Equal("playing", SessionState(host));
        Assert.Throws<InvalidOperationException>(() => host.StartSession(saveId));
        Assert.Throws<InvalidOperationException>(() => host.PreviewDeposit(saveId, 0, 0, HashOf(host, saveId)));
        Assert.Throws<InvalidOperationException>(() => host.ExportSave(saveId, Path.Combine(Path.GetTempPath(), "never.sav")));

        var played = Played(CopyOf(saveId), save => { var pk = save.GetBoxSlotAtIndex(0, 0); pk.CurrentLevel = 33; pk.RefreshChecksum(); save.SetBoxSlotAtIndex(pk, 0, 0, EntityImportSettings.None); });
        File.WriteAllBytes(SessionSave(saveId), played);
        Assert.Equal("updated", await Finish(host, saveId));
        Assert.Equal(played, CopyOf(saveId));
        Assert.Equal("none", SessionState(host));

        host.StartSession(saveId);
        Assert.Equal("unchanged", await Finish(host, saveId));
    }

    [Fact] public async Task ARefusedSessionSaveIsKeptAndTheSaveStaysLockedUntilDiscarded()
    {
        using var host = Open();
        var original = Fixture(GameVersion.E, true);
        var saveId = Import(host, "emerald", original);
        await Deposit(host, saveId);
        var held = CopyOf(saveId);
        host.StartSession(saveId);
        // A restored emulator state that brings the banked Pokémon back.
        File.WriteAllBytes(SessionSave(saveId), original);
        Assert.Equal("refused", await Finish(host, saveId));
        Assert.Equal(held, CopyOf(saveId));
        Assert.Equal("refused", SessionState(host));
        Assert.Throws<InvalidOperationException>(() => host.PreviewDeposit(saveId, 0, 0, HashOf(host, saveId)));

        host.DiscardSession(saveId);
        Assert.Equal("none", SessionState(host));
        Assert.Equal(original, File.ReadAllBytes(Directory.GetFiles(Path.Combine(root, "sessions", "kept")).Single()));
        Assert.Equal(1, Bank(host).GetArrayLength());
    }

    /// <summary>Writes a generated save for out-of-process checks, only when asked by environment.</summary>
    [Fact] public void ExportsGeneratedFixtureOnRequest()
    {
        var target = Environment.GetEnvironmentVariable("ATLAS_TEST_FIXTURE_OUTPUT");
        var bytes = Fixture(GameVersion.E, true);
        if (!string.IsNullOrEmpty(target))
        {
            // A fuller box for visual checks; slot 0 stays the record the process test moves.
            var save = (SAV3E)SaveUtil.GetSaveFile(bytes.ToArray())!;
            var template = save.GetBoxSlotAtIndex(0, 0);
            var slot = 1;
            foreach (var species in new[] { Species.Bulbasaur, Species.Charmander, Species.Squirtle, Species.Pikachu, Species.Gengar, Species.Snorlax, Species.Lapras })
            {
                var pk = template.Clone();
                pk.Species = (ushort)species; pk.PID = (uint)(5000 + slot); pk.ClearNickname(); pk.RefreshChecksum();
                save.SetBoxSlotAtIndex(pk, 0, slot++, EntityImportSettings.None);
            }
            File.WriteAllBytes(target, save.Write().ToArray());
        }
        Assert.Equal(0x20000, bytes.Length);
    }

    [Theory]
    [InlineData(true), InlineData(false)]
    public async Task AnInterruptedReleaseFromASaveEndsWithExactlyOneCopy(bool saveWasWritten)
    {
        string saveId, operationId = NewId();
        byte[] before;
        using (var host = Open())
        {
            saveId = Import(host, "emerald", Fixture(GameVersion.E, true));
            before = File.ReadAllBytes(Path.Combine(root, "saves", saveId + ".sav"));
            await host.ApplyBatchAsync(operationId, saveId, HashOf(host, saveId), [new TransferMove("release", 0, 0)]);
        }
        var journal = Path.Combine(root, "journal", operationId + ".json");
        File.WriteAllText(journal, File.ReadAllText(journal).Replace("\"committed\"", "\"prepared\""));
        if (!saveWasWritten) File.WriteAllBytes(Path.Combine(root, "saves", saveId + ".sav"), before);
        using var reopened = Open();
        Assert.False(J(reopened.State()).GetProperty("needsAttention").GetBoolean());
        Assert.Equal(saveWasWritten ? 0 : 1, Count(reopened, saveId));
        Assert.Equal(saveWasWritten ? 1 : 0, Released(reopened).GetArrayLength());
    }

    [Theory]
    [InlineData(true), InlineData(false)]
    public async Task AnInterruptedReleaseFromTheBankEndsWithExactlyOneCopy(bool copied)
    {
        string operationId = NewId();
        using (var host = Open())
        {
            var saveId = Import(host, "emerald", Fixture(GameVersion.E, true));
            host.ReleaseFromBank(operationId, [await Deposit(host, saveId)]);
        }
        var journal = Path.Combine(root, "journal", operationId + ".json");
        File.WriteAllText(journal, File.ReadAllText(journal).Replace("\"committed\"", "\"prepared\""));
        // A crash before the Bank copy was removed: it is back in the Bank; before Released got its copy, Released is empty too.
        var native = File.ReadAllBytes(Directory.GetFiles(Path.Combine(root, "native"))[0]);
        var bankStore = new PKForge.Infrastructure.FileBankService(Path.Combine(root, "bank"));
        var placed = bankStore.AddMany([new PKForge.Domain.BankDeposit(native, new((int)Species.Eevee, 0, false, "EEVEE", 20, 3, "emerald"))])[0];
        var move = JsonDocument.Parse(File.ReadAllText(journal)).RootElement.GetProperty("moves")[0];
        File.WriteAllText(journal, File.ReadAllText(journal).Replace(move.GetProperty("bankId").GetString()!, placed.Id.ToString("D")));
        if (!copied)
        {
            var releasedStore = new PKForge.Infrastructure.FileBankService(Path.Combine(root, "released"));
            releasedStore.RemoveMany(releasedStore.GetAll().Select(e => e.Id).ToList());
        }
        using var reopened = Open();
        Assert.False(J(reopened.State()).GetProperty("needsAttention").GetBoolean());
        Assert.Equal(copied ? 0 : 1, Bank(reopened).GetArrayLength());
        Assert.Equal(copied ? 1 : 0, Released(reopened).GetArrayLength());
        // Wherever it ended up, it is still the one known Pokémon.
        var where = copied ? Released(reopened)[0] : Bank(reopened)[0];
        Assert.Equal(JsonValueKind.String, where.GetProperty("atlasId").ValueKind);
    }

    /// <summary>Puts a record back where a crash would have left it.</summary>
    private sealed class BankProbe(string root) : IDisposable
    {
        public PKForge.Infrastructure.FileBankService Bank { get; } = new(Path.Combine(root, "bank"));
        public void Restore(string journal, byte[] data)
        {
            var move = JsonDocument.Parse(File.ReadAllText(journal)).RootElement.GetProperty("moves")[0];
            var entry = Bank.AddMany([new PKForge.Domain.BankDeposit(data, new((int)Species.Eevee, 0, false, "EEVEE", 20, 3, "emerald"),
                move.GetProperty("bankBox").GetInt32(), move.GetProperty("bankSlot").GetInt32())])[0];
            if (move.GetProperty("kind").GetString() == "withdraw")
                File.WriteAllText(journal, File.ReadAllText(journal).Replace(move.GetProperty("bankId").GetString()!, entry.Id.ToString("D")));
        }
        public void Dispose() { }
    }
}
