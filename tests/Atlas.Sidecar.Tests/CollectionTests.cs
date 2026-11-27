using System.Security.Cryptography;
using System.Text.Json;
using Atlas.Sidecar;
using Microsoft.Data.Sqlite;
using PKHeX.Core;
using Xunit;

namespace Atlas.Tests;
public sealed class CollectionTests : IDisposable
{
    private readonly string root = Path.Combine(Path.GetTempPath(), "atlas-tests-" + Guid.NewGuid());
    private static JsonElement Json(object value) => JsonSerializer.SerializeToElement(value, new JsonSerializerOptions(JsonSerializerDefaults.Web));
    private CollectionStore Open() => new(root);
    [Fact] public void ProductionStartsEmptyAndPersistenceSurvivesReopen()
    {
        using (var store = Open())
        {
            var state = Json(store.State());
            Assert.Equal(0, state.GetProperty("storedCount").GetInt32());
            Assert.Empty(state.GetProperty("saves").EnumerateArray());
            Assert.False(state.GetProperty("capabilities").GetProperty("nativeWrites").GetBoolean());
            Assert.Equal("balanced", state.GetProperty("preferences").GetProperty("performanceMode").GetString());
            store.CreateBox("Johto"); store.SetPreference("theme", "dark"); store.SetPreference("performanceMode", "battery");
        }
        using var reopened = Open(); var persisted = Json(reopened.State());
        Assert.Equal(2, persisted.GetProperty("boxes").GetArrayLength());
        Assert.Equal("dark", persisted.GetProperty("preferences").GetProperty("theme").GetString());
        Assert.Equal("battery", persisted.GetProperty("preferences").GetProperty("performanceMode").GetString());
    }
    [Fact] public void CannotDeleteLastBoxAndNamesAreValidated()
    {
        using var store = Open();
        Assert.Throws<InvalidOperationException>(() => store.DeleteBox("box-1"));
        Assert.Throws<InvalidOperationException>(() => store.CreateBox("   "));
        Assert.Throws<InvalidOperationException>(() => store.CreateBox("abc\nxyz"));
        Assert.Throws<InvalidOperationException>(() => store.CreateBox(new string('a', 61)));
        store.CreateBox("Travel"); store.DeleteBox("box-1");
        Assert.Single(Json(store.State()).GetProperty("boxes").EnumerateArray());
    }
    [Fact] public void UnknownAndTransferOperationsFailClosed()
    {
        using var store = Open();
        foreach (var op in new[] { "transfer", "deposit", "withdraw", "generate_pokemon", "write_save" })
            Assert.Throws<InvalidOperationException>(() => store.Dispatch(op, Json(new { })));
        Assert.Throws<InvalidOperationException>(() => store.SetPreference("theme", "invalid"));
        Assert.Throws<InvalidOperationException>(() => store.SetPreference("performanceMode", "maximum"));
    }
    [Fact] public void InvalidSaveLeavesLibraryAndSnapshotsEmpty()
    {
        using var store = Open();
        var zero = Assert.Throws<InvalidOperationException>(() => store.ImportSave("Invalid", new byte[512]));
        Assert.Contains("every byte is 00", zero.Message);
        var erased = Assert.Throws<InvalidOperationException>(() => store.ImportSave("Erased", Enumerable.Repeat((byte)0xff, 0x20000).ToArray()));
        Assert.Contains("every byte is FF", erased.Message);
        Assert.Throws<InvalidOperationException>(() => store.ImportSave("Entity", new byte[80]));
        Assert.Empty(Json(store.State()).GetProperty("saves").EnumerateArray());
        Assert.Equal(0, Json(store.Audit()).GetProperty("checkedSnapshots").GetInt32());
    }
    [Fact] public void SyntheticEmeraldReadPreservesBytesAndDoesNotDeposit()
    {
        var save = SyntheticEmerald(); save.OT = "TEST";
        var pokemon = new PK3 { Species = 133, PID = 123456, TID16 = 111, SID16 = 222, OriginalTrainerName = "TEST" };
        pokemon.RefreshChecksum();
        save.SetBoxSlotAtIndex(pokemon, 0, 0);
        var bytes = save.Write().ToArray(); var original = bytes.ToArray();
        using var store = Open(); store.ImportSave("Synthetic Emerald", bytes);
        Assert.Equal(original, bytes);
        var state = Json(store.State());
        Assert.Equal(0, state.GetProperty("storedCount").GetInt32());
        var imported = Assert.Single(state.GetProperty("saves").EnumerateArray());
        Assert.Equal(1, imported.GetProperty("boxed").GetInt32());
        Assert.Equal("emerald", imported.GetProperty("game").GetString());
        Assert.Throws<InvalidOperationException>(() => store.ImportSave("Duplicate", bytes));
        Assert.Single(Json(store.State()).GetProperty("saves").EnumerateArray());
        Assert.True(Json(store.Audit()).GetProperty("healthy").GetBoolean());
    }
    [Fact] public void ManagedCopyDepositPopulatesAtlasStorageAndPreservesOriginalBackup()
    {
        var native = SyntheticEmerald(); native.OT = "TEST";
        var pokemon = new PK3 { Species = 133, PID = 123456, TID16 = 111, SID16 = 222, OriginalTrainerName = "TEST", Nickname = "KEEPER" };
        pokemon.RefreshChecksum(); native.SetBoxSlotAtIndex(pokemon, 0, 4);
        var original = native.Write().ToArray();
        using var store = Open();
        store.ImportSave("Managed Emerald", original.ToArray(), "emerald.sav");
        var imported = Json(store.State()).GetProperty("saves")[0];
        var saveId = imported.GetProperty("id").GetString()!;

        var deposited = Json(store.DepositPokemon(saveId, 0, 4));
        Assert.Equal(1, deposited.GetProperty("storedCount").GetInt32());
        var stored = Assert.Single(deposited.GetProperty("storedPokemon").EnumerateArray());
        Assert.Equal("Eevee", stored.GetProperty("speciesName").GetString());
        Assert.Equal("KEEPER", stored.GetProperty("nickname").GetString());
        Assert.Equal(0, stored.GetProperty("slot").GetInt32());
        var registration = Assert.Single(deposited.GetProperty("dexRegistrations").EnumerateArray());
        Assert.Equal(133, registration.GetProperty("species").GetInt32());
        Assert.Equal("Eevee", registration.GetProperty("speciesName").GetString());
        Assert.Equal(0, deposited.GetProperty("saves")[0].GetProperty("boxed").GetInt32());

        var detail = Json(store.SaveDetail(saveId));
        Assert.Empty(detail.GetProperty("review").GetProperty("boxes")[0].GetProperty("pokemon").EnumerateArray());
        Assert.Single(detail.GetProperty("backups").EnumerateArray());
        Assert.Throws<InvalidOperationException>(() => store.DepositPokemon(saveId, 0, 4));
        Assert.True(Json(store.PreviewSave(original)).GetProperty("duplicate").GetBoolean());
        Assert.True(Json(store.Audit()).GetProperty("healthy").GetBoolean());
    }
    [Fact] public void ManagedCopyWithdrawalRestoresTheExactNativeRecordAndIsIdempotent()
    {
        var native = SyntheticEmerald(); native.OT = "TEST";
        var pokemon = new PK3 { Species = 133, PID = 123456, TID16 = 111, SID16 = 222, OriginalTrainerName = "TEST", Nickname = "KEEPER" };
        pokemon.RefreshChecksum(); native.SetBoxSlotAtIndex(pokemon, 0, 4);
        var originalRecord = pokemon.Data.ToArray();
        using var store = Open();
        store.ImportSave("Round trip", native.Write().ToArray(), "emerald.sav");
        var state = Json(store.State());
        var saveId = state.GetProperty("saves")[0].GetProperty("id").GetString()!;
        var boxId = state.GetProperty("boxes")[0].GetProperty("id").GetString()!;
        state = Json(store.DepositPokemon(saveId, 0, 4, boxId, 0));
        var pokemonId = Assert.Single(state.GetProperty("storedPokemon").EnumerateArray()).GetProperty("id").GetString()!;
        Assert.Equal(0, state.GetProperty("saves")[0].GetProperty("boxed").GetInt32());

        var currentHash = Json(store.SaveDetail(saveId)).GetProperty("review").GetProperty("hash").GetString()!;
        var beforePreview = Json(store.State());
        var plan = Json(store.WithdrawPokemon(pokemonId, saveId, 0, 4, currentHash, previewOnly: true));
        Assert.Equal(pokemonId, plan.GetProperty("pokemonId").GetString());
        Assert.Equal(133, plan.GetProperty("pokemon").GetProperty("species").GetInt32());
        Assert.Equal(beforePreview.GetProperty("storedCount").GetInt32(), Json(store.State()).GetProperty("storedCount").GetInt32());

        var withdrawn = Json(store.Dispatch("withdraw_pokemon", plan));
        Assert.Equal(0, withdrawn.GetProperty("storedCount").GetInt32());
        Assert.Equal(1, withdrawn.GetProperty("saves")[0].GetProperty("boxed").GetInt32());
        Assert.Equal("committed", withdrawn.GetProperty("withdrawals")[0].GetProperty("status").GetString());
        Assert.Equal(withdrawn.GetRawText(), Json(store.Dispatch("withdraw_pokemon", plan)).GetRawText());

        var restored = Assert.Single(Json(store.SaveDetail(saveId)).GetProperty("review").GetProperty("boxes")[0].GetProperty("pokemon").EnumerateArray());
        Assert.Equal(4, restored.GetProperty("slot").GetInt32());
        Assert.Equal(133, restored.GetProperty("species").GetInt32());
        Assert.Equal("KEEPER", restored.GetProperty("nickname").GetString());

        // The preserved record, not a regenerated one, must be written back.
        using var connection = new SqliteConnection($"Data Source={Path.Combine(root, "collection.db")}");
        connection.Open();
        using var command = connection.CreateCommand();
        command.CommandText = "SELECT snapshots.data FROM saves JOIN snapshots ON snapshots.hash=saves.hash WHERE saves.id=$id";
        command.Parameters.AddWithValue("$id", saveId);
        var managed = SaveUtil.GetSaveFile(((byte[])command.ExecuteScalar()!).AsMemory())!;
        Assert.Equal(originalRecord, managed.GetBoxSlotAtIndex(0, 4).Data.ToArray());
        Assert.True(Json(store.Audit()).GetProperty("healthy").GetBoolean());
    }
    [Fact] public void WithdrawalRequiresAtlasOwnershipAnUnlockedRecordAndAnEmptySlot()
    {
        var native = SyntheticEmerald();
        var first = new PK3 { Species = 133, PID = 2001, TID16 = 111, OriginalTrainerName = "TEST" }; first.RefreshChecksum();
        var second = new PK3 { Species = 25, PID = 2002, TID16 = 111, OriginalTrainerName = "TEST" }; second.RefreshChecksum();
        native.SetBoxSlotAtIndex(first, 0, 0); native.SetBoxSlotAtIndex(second, 0, 1);
        using var store = Open();
        store.ImportSave("Guard test", native.Write().ToArray());
        var state = Json(store.State());
        var saveId = state.GetProperty("saves")[0].GetProperty("id").GetString()!;
        var boxId = state.GetProperty("boxes")[0].GetProperty("id").GetString()!;
        state = Json(store.DepositPokemon(saveId, 0, 0, boxId, 0));
        var pokemonId = state.GetProperty("storedPokemon")[0].GetProperty("id").GetString()!;
        var hash = Json(store.SaveDetail(saveId)).GetProperty("review").GetProperty("hash").GetString()!;

        Assert.Throws<InvalidOperationException>(() => store.WithdrawPokemon("missing", saveId, 0, 0, hash, previewOnly: true));
        // Slot 1 still holds the second native record.
        Assert.Throws<InvalidOperationException>(() => store.WithdrawPokemon(pokemonId, saveId, 0, 1, hash, previewOnly: true));
        store.SetPokemonFlags(pokemonId, false, true);
        var locked = Assert.Throws<InvalidOperationException>(() => store.WithdrawPokemon(pokemonId, saveId, 0, 0, hash, previewOnly: true));
        Assert.Contains("locked", locked.Message);
    }
    [Fact] public void StartupAbortsUnappliedWithdrawalOnceWithoutChangingSave()
    {
        string hash, pokemonId;
        using (var store = Open())
        {
            var native = SyntheticEmerald();
            var pokemon = new PK3 { Species = 133, PID = 3001, TID16 = 111, OriginalTrainerName = "TEST" }; pokemon.RefreshChecksum();
            native.SetBoxSlotAtIndex(pokemon, 0, 0);
            store.ImportSave("Interrupted withdrawal", native.Write().ToArray());
            var state = Json(store.State());
            var saveId = state.GetProperty("saves")[0].GetProperty("id").GetString()!;
            var boxId = state.GetProperty("boxes")[0].GetProperty("id").GetString()!;
            state = Json(store.DepositPokemon(saveId, 0, 0, boxId, 0));
            pokemonId = state.GetProperty("storedPokemon")[0].GetProperty("id").GetString()!;
            hash = Json(store.SaveDetail(saveId)).GetProperty("review").GetProperty("hash").GetString()!;
        }
        using (var connection = new SqliteConnection($"Data Source={Path.Combine(root, "collection.db")}"))
        {
            connection.Open();
            using var command = connection.CreateCommand();
            command.CommandText = """
                INSERT INTO withdraw_journal(id,operation,status,save_id,source_hash,target_hash,pokemon_hash,pokemon_id,target_box,target_slot,atlas_box_id,atlas_slot,detail,prepared_at,completed_at)
                SELECT 'interrupted-withdraw','withdraw','prepared',id,hash,'future','entity',$pokemon,0,0,'box-1',0,'{}','now',NULL FROM saves;
                """;
            command.Parameters.AddWithValue("$pokemon", pokemonId);
            command.ExecuteNonQuery();
        }
        for (var reopen = 0; reopen < 2; reopen++)
        {
            using var store = Open();
            var state = Json(store.State());
            Assert.Equal(hash, state.GetProperty("saves")[0].GetProperty("hash").GetString());
            Assert.Equal("aborted", state.GetProperty("withdrawals")[0].GetProperty("status").GetString());
            Assert.Equal(1, state.GetProperty("storedCount").GetInt32());
        }
    }
    private (string SaveId, string PokemonId, string BoxId) DepositOne(CollectionStore store)
    {
        var native = SyntheticEmerald();
        var pokemon = new PK3 { Species = 133, PID = 4001, TID16 = 111, OriginalTrainerName = "TEST" }; pokemon.RefreshChecksum();
        native.SetBoxSlotAtIndex(pokemon, 0, 0);
        store.ImportSave("Identity", native.Write().ToArray());
        var state = Json(store.State());
        var saveId = state.GetProperty("saves")[0].GetProperty("id").GetString()!;
        var boxId = state.GetProperty("boxes")[0].GetProperty("id").GetString()!;
        state = Json(store.DepositPokemon(saveId, 0, 0, boxId, 0));
        return (saveId, state.GetProperty("storedPokemon")[0].GetProperty("id").GetString()!, boxId);
    }
    private static string SaveHash(CollectionStore store, string saveId) =>
        Json(store.SaveDetail(saveId)).GetProperty("review").GetProperty("hash").GetString()!;
    private JsonElement Withdraw(CollectionStore store, string pokemonId, string saveId, int slot) =>
        Json(store.Dispatch("withdraw_pokemon",
            Json(store.WithdrawPokemon(pokemonId, saveId, 0, slot, SaveHash(store, saveId), previewOnly: true))));
    private object? Sql(string sql)
    {
        using var connection = new SqliteConnection($"Data Source={Path.Combine(root, "collection.db")}"); connection.Open();
        using var command = connection.CreateCommand(); command.CommandText = sql;
        return command.ExecuteScalar();
    }
    [Fact] public void IdentityAndFlagsSurviveRepeatedWithdrawAndDeposit()
    {
        using var store = Open();
        var (saveId, pokemonId, boxId) = DepositOne(store);
        store.SetPokemonFlags(pokemonId, true, false);
        for (var round = 0; round < 2; round++)
        {
            // Alternate slots so a previously used source position is reused.
            Withdraw(store, pokemonId, saveId, round);
            Assert.Equal("save", Sql($"SELECT kind FROM locations WHERE pokemon_id='{pokemonId}'"));
            var state = Json(store.DepositPokemon(saveId, 0, round, boxId, 0));
            var stored = Assert.Single(state.GetProperty("storedPokemon").EnumerateArray());
            Assert.Equal(pokemonId, stored.GetProperty("id").GetString());
            Assert.Equal(1, stored.GetProperty("favorite").GetInt32());
        }
        Withdraw(store, pokemonId, saveId, 0);
        store.DepositPokemon(saveId, 0, 0, boxId, 0);
        Assert.Equal(1L, Sql("SELECT count(*) FROM individuals"));
        Assert.True(Json(store.Audit()).GetProperty("healthy").GetBoolean());
    }
    [Fact] public void FailedWithdrawalRollsBackAndCanBeReviewedAgain()
    {
        using var store = Open();
        var (saveId, pokemonId, _) = DepositOne(store);
        var hash = SaveHash(store, saveId);
        Sql("CREATE TRIGGER fail_move BEFORE UPDATE ON locations BEGIN SELECT RAISE(ABORT,'Injected failure'); END");
        Assert.Throws<SqliteException>(() => Withdraw(store, pokemonId, saveId, 0));
        var state = Json(store.State());
        Assert.Equal(hash, SaveHash(store, saveId));
        Assert.Equal(1, state.GetProperty("storedCount").GetInt32());
        Assert.Equal("aborted", state.GetProperty("withdrawals")[0].GetProperty("status").GetString());
        Sql("DROP TRIGGER fail_move");
        Assert.Equal(0, Withdraw(store, pokemonId, saveId, 0).GetProperty("storedCount").GetInt32());
        Assert.True(Json(store.Audit()).GetProperty("healthy").GetBoolean());
    }
    [Fact] public void StaleOrUnreviewedWithdrawalCannotChangeOwnership()
    {
        using var store = Open();
        var (saveId, pokemonId, _) = DepositOne(store);
        Assert.Throws<InvalidOperationException>(() => store.Dispatch("preview_withdraw", Json(new { pokemonId, saveId, targetBox = 0, targetSlot = 0 })));
        Assert.Throws<InvalidOperationException>(() => store.WithdrawPokemon(pokemonId, saveId, 0, 0, new string('0', 64)));
        Assert.Throws<InvalidOperationException>(() => store.Dispatch("withdraw_pokemon",
            Json(new { pokemonId, saveId, targetBox = 0, targetSlot = 0, expectedHash = SaveHash(store, saveId) })));
        Assert.Equal(1, Json(store.State()).GetProperty("storedCount").GetInt32());
        Assert.Empty(Json(store.State()).GetProperty("withdrawals").EnumerateArray());
    }
    [Fact] public void UnresolvedWithdrawalIsReportedAndConflictBlocksOwnershipChanges()
    {
        string saveId, pokemonId;
        using (var store = Open())
        {
            (saveId, pokemonId, _) = DepositOne(store);
            // Source hash differs from the current save: the outcome is ambiguous.
            Sql($"""
                INSERT INTO withdraw_journal SELECT 'ambiguous','withdraw','prepared','{saveId}',original_hash,'future','entity',id,0,0,'box-1',0,'detail','now',NULL
                FROM individuals WHERE id='{pokemonId}'
                """);
            var pending = Json(store.Audit());
            Assert.False(pending.GetProperty("healthy").GetBoolean());
            Assert.Contains("Unfinished withdrawal", pending.GetProperty("findings")[0].GetString());
        }
        using var reopened = Open();
        Assert.Equal("conflict", Json(reopened.State()).GetProperty("withdrawals")[0].GetProperty("status").GetString());
        Assert.Contains("Withdrawal recovery conflicts", Json(reopened.Audit()).GetProperty("findings")[0].GetString());
        Assert.Throws<InvalidOperationException>(() => reopened.WithdrawPokemon(pokemonId, saveId, 0, 0, previewOnly: true));
        Assert.Throws<InvalidOperationException>(() => reopened.DepositPokemon(saveId, 0, 0));
    }
    [Fact] public void VersionSevenCollectionUpgradesWithVerifiedBackup()
    {
        using (var store = Open()) DepositOne(store);
        Sql("CREATE UNIQUE INDEX withdraw_journal_pokemon ON withdraw_journal(pokemon_id); CREATE UNIQUE INDEX transaction_journal_pokemon ON transaction_journal(pokemon_id); PRAGMA user_version=7");
        using var upgraded = Open();
        Assert.Equal(8L, Sql("PRAGMA user_version"));
        Assert.Equal(0L, Sql("SELECT count(*) FROM sqlite_master WHERE name IN ('withdraw_journal_pokemon','transaction_journal_pokemon','individuals_source_position')"));
        Assert.Single(Directory.GetFiles(root, "before-v8-*.db"));
        Assert.Equal(1, Json(upgraded.State()).GetProperty("storedCount").GetInt32());
        Assert.True(Json(upgraded.Audit()).GetProperty("healthy").GetBoolean());
    }
    [Fact] public void CollectionBackupIsACompleteVerifiedStandaloneDatabase()
    {
        var native = SyntheticEmerald(); native.OT = "BACKUP";
        var pokemon = new PK3 { Species = 25, PID = 54321, TID16 = 77, OriginalTrainerName = "BACKUP", Nickname = "SPARK" };
        pokemon.RefreshChecksum(); native.SetBoxSlotAtIndex(pokemon, 0, 3);
        using var store = Open();
        store.ImportSave("Recovery test", native.Write().ToArray(), "recovery.sav");
        var saveId = Json(store.State()).GetProperty("saves")[0].GetProperty("id").GetString()!;
        store.DepositPokemon(saveId, 0, 3);
        var destination = Path.Combine(root, "exports", "Atlas Recovery.atlas");
        Directory.CreateDirectory(Path.GetDirectoryName(destination)!);

        var result = Json(store.ExportCollection(destination));
        Assert.Equal("Atlas Recovery.atlas", result.GetProperty("filename").GetString());
        Assert.True(result.GetProperty("bytes").GetInt64() > 0);
        Assert.Equal(Convert.ToHexStringLower(SHA256.HashData(File.ReadAllBytes(destination))), result.GetProperty("sha256").GetString());
        using var backup = new SqliteConnection($"Data Source={destination};Foreign Keys=True"); backup.Open();
        using var command = backup.CreateCommand();
        command.CommandText = "PRAGMA integrity_check"; Assert.Equal("ok", command.ExecuteScalar());
        command.CommandText = "SELECT count(*) FROM individuals"; Assert.Equal(1L, command.ExecuteScalar());
        command.CommandText = "SELECT count(*) FROM saves"; Assert.Equal(1L, command.ExecuteScalar());
        command.CommandText = "SELECT count(*) FROM dex_registrations"; Assert.Equal(1L, command.ExecuteScalar());
        Assert.Throws<InvalidOperationException>(() => store.ExportCollection(Path.Combine(root, "collection.db")));
    }
    private (string SaveId, string Hash) ImportDepositFixture(CollectionStore store)
    {
        var native = SyntheticEmerald();
        for (var slot = 0; slot < 2; slot++)
        {
            var pokemon = new PK3 { Species = 133, PID = (uint)(123456 + slot), TID16 = 111, OriginalTrainerName = "TEST" };
            pokemon.RefreshChecksum(); native.SetBoxSlotAtIndex(pokemon, 0, slot);
        }
        store.ImportSave("Review fixture", native.Write().ToArray());
        var save = Json(store.State()).GetProperty("saves")[0];
        return (save.GetProperty("id").GetString()!, save.GetProperty("hash").GetString()!);
    }
    [Fact] public void ReadableRubySapphireRemainsBlockedForManagedDeposit()
    {
        var bytes = new SAV3RS(SyntheticGen3Sectors().AsMemory()).Write().ToArray();
        Assert.Equal("ruby-sapphire", SaveReader.Read(bytes).Game);
        var error = Assert.Throws<InvalidOperationException>(() => SaveReader.OpenManagedCopy(bytes));
        Assert.Contains("not verified", error.Message);
    }
    [Fact] public void DepositReviewIsNonmutatingAndCommittedRetryIsIdempotentAfterReopen()
    {
        JsonElement plan;
        string pokemonId;
        using (var store = Open())
        {
            var (saveId, hash) = ImportDepositFixture(store);
            var initial = Json(store.State()).GetRawText();
            var snapshotCount = Json(store.Audit()).GetProperty("checkedSnapshots").GetInt32();
            plan = Json(store.Dispatch("preview_deposit", Json(new { saveId, sourceBox = 0, sourceSlot = 0, expectedHash = hash })));
            Assert.Equal(hash, plan.GetProperty("expectedHash").GetString());
            Assert.Equal(initial, Json(store.State()).GetRawText());
            Assert.Equal(snapshotCount, Json(store.Audit()).GetProperty("checkedSnapshots").GetInt32());
            var result = Json(store.Dispatch("deposit_pokemon", plan));
            pokemonId = result.GetProperty("storedPokemon")[0].GetProperty("id").GetString()!;
            // A later unrelated operation must not make a lost-response retry repeat ownership changes.
            store.DepositPokemon(saveId, 0, 1);
            store.MovePokemon(pokemonId, "box-1", 9);
        }
        using var reopened = Open();
        var beforeRetry = Json(reopened.State()).GetRawText();
        var retry = Json(reopened.Dispatch("deposit_pokemon", plan));
        Assert.Equal(beforeRetry, retry.GetRawText());
        Assert.Equal(2, retry.GetProperty("storedCount").GetInt32());
        Assert.Equal(9, retry.GetProperty("storedPokemon").EnumerateArray().Single(p => p.GetProperty("id").GetString() == pokemonId).GetProperty("slot").GetInt32());
        var altered = Json(new { operationId = plan.GetProperty("operationId").GetString(), saveId = plan.GetProperty("saveId").GetString(),
            expectedHash = plan.GetProperty("expectedHash").GetString(), sourceBox = 0, sourceSlot = 1, boxId = "box-1", slot = 0 });
        Assert.Throws<InvalidOperationException>(() => reopened.Dispatch("deposit_pokemon", altered));
    }
    [Fact] public void StaleDepositReviewAndLegacyIpcCannotChangeOwnership()
    {
        using var store = Open(); var (saveId, hash) = ImportDepositFixture(store);
        var plan = Json(store.Dispatch("preview_deposit", Json(new { saveId, sourceBox = 0, sourceSlot = 0, expectedHash = hash })));
        store.DepositPokemon(saveId, 0, 1);
        var initial = Json(store.State()).GetRawText();
        var error = Assert.Throws<InvalidOperationException>(() => store.Dispatch("deposit_pokemon", plan));
        Assert.Contains("changed after inspection", error.Message);
        Assert.Throws<InvalidOperationException>(() => store.Dispatch("deposit_pokemon", Json(new { saveId, sourceBox = 0, sourceSlot = 0 })));
        Assert.Equal(initial, Json(store.State()).GetRawText());
    }
    [Fact] public void OccupiedReviewedDestinationIsRejectedWithoutMovingSource()
    {
        using var store = Open(); var (saveId, _) = ImportDepositFixture(store);
        store.DepositPokemon(saveId, 0, 1);
        var state = Json(store.State());
        var plan = Json(store.Dispatch("preview_deposit", Json(new { saveId, sourceBox = 0, sourceSlot = 0,
            expectedHash = state.GetProperty("saves")[0].GetProperty("hash").GetString() })));
        store.MovePokemon(state.GetProperty("storedPokemon")[0].GetProperty("id").GetString()!, "box-1", plan.GetProperty("slot").GetInt32());
        var initial = Json(store.State()).GetRawText();
        Assert.Throws<InvalidOperationException>(() => store.Dispatch("deposit_pokemon", plan));
        Assert.Equal(initial, Json(store.State()).GetRawText());
    }
    [Fact] public void FailedOwnershipInsertRollsBackSaveAndKeepsAbortedJournal()
    {
        var native = SyntheticEmerald();
        var pokemon = new PK3 { Species = 133, PID = 123456, TID16 = 111, OriginalTrainerName = "TEST" };
        pokemon.RefreshChecksum(); native.SetBoxSlotAtIndex(pokemon, 0, 0);
        using var store = Open(); store.ImportSave("Failure", native.Write().ToArray());
        var initial = Json(store.State()).GetProperty("saves")[0];
        var id = initial.GetProperty("id").GetString()!;
        using var connection = new SqliteConnection($"Data Source={Path.Combine(root, "collection.db")}"); connection.Open();
        using var command = connection.CreateCommand();
        command.CommandText = "CREATE TRIGGER fail_location BEFORE INSERT ON locations BEGIN SELECT RAISE(ABORT,'Injected failure'); END";
        command.ExecuteNonQuery();
        Assert.Throws<SqliteException>(() => store.DepositPokemon(id, 0, 0));
        var state = Json(store.State());
        Assert.Equal(initial.GetProperty("hash").GetString(), state.GetProperty("saves")[0].GetProperty("hash").GetString());
        Assert.Equal(0, state.GetProperty("storedCount").GetInt32());
        Assert.Empty(state.GetProperty("dexRegistrations").EnumerateArray());
        Assert.Equal("aborted", Assert.Single(state.GetProperty("transactions").EnumerateArray()).GetProperty("status").GetString());
        Assert.True(Json(store.Audit()).GetProperty("healthy").GetBoolean());
    }
    [Fact] public void StartupAbortsUnappliedPlanOnceWithoutChangingSave()
    {
        string hash;
        using (var store = Open())
        {
            store.ImportSave("Interrupted", SyntheticEmerald().Write().ToArray());
            hash = Json(store.State()).GetProperty("saves")[0].GetProperty("hash").GetString()!;
        }
        using (var connection = new SqliteConnection($"Data Source={Path.Combine(root, "collection.db")}"))
        {
            connection.Open(); using var command = connection.CreateCommand();
            command.CommandText = """
                INSERT INTO transaction_journal
                SELECT 'interrupted','deposit','prepared',id,hash,'future','entity','planned',0,0,'box-1',0,'{}','now',NULL FROM saves;
                """;
            command.ExecuteNonQuery();
        }
        for (var reopen = 0; reopen < 2; reopen++)
        {
            using var store = Open(); var state = Json(store.State());
            Assert.Equal(hash, state.GetProperty("saves")[0].GetProperty("hash").GetString());
            Assert.Equal("aborted", state.GetProperty("transactions")[0].GetProperty("status").GetString());
            Assert.Equal(0, state.GetProperty("storedCount").GetInt32());
        }
        using var db = new SqliteConnection($"Data Source={Path.Combine(root, "collection.db")}"); db.Open();
        using var count = db.CreateCommand(); count.CommandText = "SELECT count(*) FROM events WHERE kind='recovery'";
        Assert.Equal(1L, count.ExecuteScalar());
    }
    [Fact] public void StoredPokemonCanMoveOnlyToAnOpenAtlasSlot()
    {
        var native = SyntheticEmerald();
        var first = new PK3 { Species = 133, PID = 1001, TID16 = 111, OriginalTrainerName = "TEST" }; first.RefreshChecksum();
        var second = new PK3 { Species = 25, PID = 1002, TID16 = 111, OriginalTrainerName = "TEST" }; second.RefreshChecksum();
        native.SetBoxSlotAtIndex(first, 0, 0); native.SetBoxSlotAtIndex(second, 0, 1);
        using var store = Open(); store.ImportSave("Move test", native.Write().ToArray());
        var state = Json(store.State()); var saveId = state.GetProperty("saves")[0].GetProperty("id").GetString()!;
        state = Json(store.DepositPokemon(saveId, 0, 0));
        state = Json(store.DepositPokemon(saveId, 0, 1));
        var records = state.GetProperty("storedPokemon").EnumerateArray().ToArray();
        var boxId = state.GetProperty("boxes")[0].GetProperty("id").GetString()!;
        store.MovePokemon(records[0].GetProperty("id").GetString()!, boxId, 8);
        Assert.Throws<InvalidOperationException>(() => store.MovePokemon(records[1].GetProperty("id").GetString()!, boxId, 8));
        var moved = Json(store.State()).GetProperty("storedPokemon").EnumerateArray().Single(p => p.GetProperty("id").GetString() == records[0].GetProperty("id").GetString());
        Assert.Equal(8, moved.GetProperty("slot").GetInt32());
    }
    [Fact] public void FavoriteAndProtectionFlagsPersistAndProtectionBlocksMovement()
    {
        var native = SyntheticEmerald();
        var pokemon = new PK3 { Species = 52, PID = 8001, TID16 = 111, OriginalTrainerName = "TEST" }; pokemon.RefreshChecksum();
        native.SetBoxSlotAtIndex(pokemon, 0, 0);
        using (var store = Open())
        {
            store.ImportSave("Protected", native.Write().ToArray());
            var saveId = Json(store.State()).GetProperty("saves")[0].GetProperty("id").GetString()!;
            var state = Json(store.DepositPokemon(saveId, 0, 0));
            var stored = state.GetProperty("storedPokemon")[0];
            var id = stored.GetProperty("id").GetString()!;
            var boxId = stored.GetProperty("boxId").GetString()!;
            state = Json(store.SetPokemonFlags(id, true, true));
            stored = state.GetProperty("storedPokemon")[0];
            Assert.Equal(1, stored.GetProperty("favorite").GetInt32());
            Assert.Equal(1, stored.GetProperty("locked").GetInt32());
            Assert.Throws<InvalidOperationException>(() => store.MovePokemon(id, boxId, 2));
        }
        using var reopened = Open();
        var persisted = Json(reopened.State()).GetProperty("storedPokemon")[0];
        Assert.Equal(1, persisted.GetProperty("favorite").GetInt32());
        Assert.Equal(1, persisted.GetProperty("locked").GetInt32());
    }
    [Fact] public void CorruptNativeSaveIsRejected()
    {
        var bytes = SyntheticEmerald().Write().ToArray(); bytes[0] ^= 0xff;
        using var store = Open();
        Assert.Throws<InvalidOperationException>(() => store.ImportSave("Corrupt", bytes));
        Assert.Empty(Json(store.State()).GetProperty("saves").EnumerateArray());
    }
    [Fact] public void DatabaseProtectsOwnershipAndImmutableEvidence()
    {
        using var store = Open();
        using var db = new SqliteConnection($"Data Source={Path.Combine(root, "collection.db")};Foreign Keys=True"); db.Open();
        void Sql(string sql) { using var command = db.CreateCommand(); command.CommandText = sql; command.ExecuteNonQuery(); }
        Sql("INSERT INTO snapshots VALUES('test',x'01','now'); INSERT INTO individuals(id,original_hash,provenance,quarantined) VALUES('one','test','unknown',1); INSERT INTO individuals(id,original_hash,provenance,quarantined) VALUES('two','test','unknown',1); INSERT INTO locations VALUES('one','atlas','box-1',0,NULL)");
        Assert.Throws<SqliteException>(() => Sql("INSERT INTO locations VALUES('two','atlas','box-1',0,NULL)"));
        Assert.Throws<SqliteException>(() => Sql("INSERT INTO locations VALUES('one','trash',NULL,NULL,NULL)"));
        Assert.Throws<SqliteException>(() => Sql("INSERT INTO locations VALUES('two','atlas','box-1',30,NULL)"));
        Assert.Throws<SqliteException>(() => Sql("UPDATE snapshots SET data=x'02'"));
        Assert.Throws<InvalidOperationException>(() => store.DeleteBox("box-1"));
        Assert.False(Json(store.Audit()).GetProperty("healthy").GetBoolean());
    }
    [Fact] public void FutureSchemaRefusesToOpen()
    {
        using (var store = Open()) { }
        using (var db = new SqliteConnection($"Data Source={Path.Combine(root, "collection.db")}")) { db.Open(); using var command = db.CreateCommand(); command.CommandText = "PRAGMA user_version=999"; command.ExecuteNonQuery(); }
        Assert.Throws<InvalidOperationException>(() => Open());
    }
    [Fact] public void PreviewDoesNotPersistAnythingAndDetailSurvivesReopen()
    {
        var native = SyntheticEmerald(); native.OT = "TEST";
        var pokemon = new PK3 { Species = 133, PID = 123456, TID16 = 111, OriginalTrainerName = "TEST" };
        pokemon.RefreshChecksum(); native.SetBoxSlotAtIndex(pokemon, 0, 2);
        var bytes = native.Write().ToArray(); var original = bytes.ToArray();
        string id;
        using (var store = Open())
        {
            var preview = Json(store.PreviewSave(bytes));
            Assert.False(preview.GetProperty("duplicate").GetBoolean());
            Assert.Equal("TEST", preview.GetProperty("review").GetProperty("trainer").GetString());
            Assert.Equal(14, preview.GetProperty("review").GetProperty("boxes").GetArrayLength());
            Assert.Empty(Json(store.State()).GetProperty("saves").EnumerateArray());
            Assert.Equal(0, Json(store.Audit()).GetProperty("checkedSnapshots").GetInt32());
            store.ImportSave("My Hoenn journey", bytes, "test-emerald.sav");
            var imported = Json(store.State()).GetProperty("saves")[0];
            id = imported.GetProperty("id").GetString()!;
            Assert.Equal("test-emerald.sav", imported.GetProperty("sourceFilename").GetString());
            Assert.True(Json(store.PreviewSave(bytes)).GetProperty("duplicate").GetBoolean());
        }
        using var reopened = Open();
        var detail = Json(reopened.SaveDetail(id));
        var record = Assert.Single(detail.GetProperty("review").GetProperty("boxes")[0].GetProperty("pokemon").EnumerateArray());
        Assert.Equal(2, record.GetProperty("slot").GetInt32());
        Assert.Equal("Eevee", record.GetProperty("speciesName").GetString());
        Assert.Single(detail.GetProperty("backups").EnumerateArray());
        Assert.Equal(original, bytes);
        Assert.Equal(0, Json(reopened.State()).GetProperty("storedCount").GetInt32());
        Assert.Throws<InvalidOperationException>(() => reopened.SaveDetail("missing"));
    }
    [Fact] public void FailedBackupInsertRollsBackEntireImport()
    {
        using var store = Open();
        using var connection = new SqliteConnection($"Data Source={Path.Combine(root, "collection.db")}"); connection.Open();
        using var command = connection.CreateCommand();
        command.CommandText = "CREATE TRIGGER simulate_backup_failure BEFORE INSERT ON save_backups BEGIN SELECT RAISE(ABORT,'Simulated failure'); END"; command.ExecuteNonQuery();
        Assert.Throws<SqliteException>(() => store.ImportSave("Failure test", SyntheticEmerald().Write().ToArray()));
        Assert.Empty(Json(store.State()).GetProperty("saves").EnumerateArray());
        Assert.Equal(0, Json(store.Audit()).GetProperty("checkedSnapshots").GetInt32());
        command.CommandText = "SELECT count(*) FROM events"; Assert.Equal(0L, command.ExecuteScalar());
    }
    [Fact] public void MigrationPreservesVersionOneLibraryAndCreatesVerifiedBackup()
    {
        string id;
        using (var store = Open())
        {
            store.ImportSave("Legacy", SyntheticEmerald().Write().ToArray());
            id = Json(store.State()).GetProperty("saves")[0].GetProperty("id").GetString()!;
        }
        using (var connection = new SqliteConnection($"Data Source={Path.Combine(root, "collection.db")}"))
        {
            connection.Open(); using var command = connection.CreateCommand();
            command.CommandText = """
                DROP TABLE locations;
                DROP TABLE individuals;
                DROP TABLE transaction_journal;
                DROP TABLE withdraw_journal;
                DROP TABLE dex_registrations;
                DROP TABLE save_backups;
                ALTER TABLE saves DROP COLUMN source_filename;
                CREATE TABLE individuals(id TEXT PRIMARY KEY, original_hash TEXT NOT NULL REFERENCES snapshots(hash), provenance TEXT NOT NULL CHECK(provenance IN ('official','unofficial','unknown')), quarantined INTEGER NOT NULL DEFAULT 1 CHECK(quarantined IN (0,1)));
                CREATE TABLE locations(pokemon_id TEXT PRIMARY KEY REFERENCES individuals(id), kind TEXT NOT NULL CHECK(kind IN ('atlas','save','pending','conflict','trash','released')), box_id TEXT REFERENCES boxes(id), slot INTEGER CHECK(slot BETWEEN 0 AND 29), save_id TEXT REFERENCES saves(id), CHECK((kind='atlas' AND box_id IS NOT NULL AND slot IS NOT NULL AND save_id IS NULL) OR (kind='save' AND save_id IS NOT NULL AND box_id IS NULL AND slot IS NULL) OR (kind NOT IN ('atlas','save') AND box_id IS NULL AND slot IS NULL AND save_id IS NULL)), UNIQUE(box_id,slot));
                PRAGMA user_version=1;
                """; command.ExecuteNonQuery();
        }
        using var migrated = Open();
        Assert.Single(Json(migrated.SaveDetail(id)).GetProperty("backups").EnumerateArray());
        Assert.Equal("Legacy", Json(migrated.State()).GetProperty("saves")[0].GetProperty("name").GetString());
        var backup = Assert.Single(Directory.GetFiles(root, "before-v2-*.db"));
        using var db = new SqliteConnection($"Data Source={backup}"); db.Open();
        using var check = db.CreateCommand(); check.CommandText = "PRAGMA integrity_check"; Assert.Equal("ok", check.ExecuteScalar());
        check.CommandText = "PRAGMA user_version"; Assert.Equal(1L, check.ExecuteScalar());
    }
    [Fact] public void ReaderNeverExposesParty()
    {
        var save = SyntheticEmerald();
        var boxPokemon = new PK3 { Species = 133, PID = 123456, TID16 = 111, OriginalTrainerName = "TEST" }; boxPokemon.RefreshChecksum();
        save.SetBoxSlotAtIndex(boxPokemon, 0, 0);
        var partyPokemon = new PK3 { Species = 25, PID = 999, TID16 = 111, OriginalTrainerName = "TEST" }; partyPokemon.RefreshChecksum();
        save.SetPartySlotAtIndex(partyPokemon, 0);
        var review = SaveReader.Read(save.Write().ToArray());
        Assert.Equal(1, review.Boxed);
        Assert.Equal("emerald", review.Game);
        Assert.Equal(3, review.Generation);
        Assert.Equal("SAV3E", review.Format);
        Assert.Equal(420, review.NativeCapacity);
        Assert.Equal(386, review.MaxSpecies);
        Assert.Equal("E", review.VersionCode);
        Assert.DoesNotContain(review.Boxes.SelectMany(b => b.Pokemon), p => p.Species == 25);
        var bytes = save.Write().ToArray();
        // Optional fixture output exists only in this test assembly, never in the shipped sidecar.
        var fixtureOutput = Environment.GetEnvironmentVariable("ATLAS_TEST_FIXTURE_OUTPUT");
        if (!string.IsNullOrEmpty(fixtureOutput)) File.WriteAllBytes(fixtureOutput, bytes);
    }
    [Fact] public void CompatibilityRegistryCoversEveryMasterPromptTargetAndKeepsWritesDisabled()
    {
        var expected = new[]
        {
            "red", "green", "blue", "yellow", "gold", "silver", "crystal", "ruby", "sapphire", "emerald", "firered", "leafgreen",
            "colosseum", "xd", "diamond", "pearl", "platinum", "heartgold", "soulsilver", "black", "white", "black2", "white2",
            "x", "y", "omega-ruby", "alpha-sapphire", "sun", "moon", "ultra-sun", "ultra-moon", "lets-go-pikachu", "lets-go-eevee",
            "sword", "shield", "brilliant-diamond", "shining-pearl", "legends-arceus", "scarlet", "violet", "legends-za", "legends-za-switch2",
            "crystal-clear", "frlg-plus", "renegade-platinum-classic", "blaze-black2-redux-classic"
        };
        Assert.Equal(expected.Order(), GameCompatibilityRegistry.Targets.Select(x => x.Id).Order());
        Assert.All(GameCompatibilityRegistry.Targets, target =>
        {
            Assert.Equal("disabled", target.NativeWrite);
            Assert.Equal("disabled", target.Transfer);
        });
        Assert.Equal("fixture-tested-read-only", GameCompatibilityRegistry.Targets.Single(x => x.Id == "emerald").Read);
        Assert.Equal("unsupported", GameCompatibilityRegistry.Targets.Single(x => x.Id == "legends-za-switch2").Read);
        Assert.All(GameCompatibilityRegistry.Targets.Where(x => x.Platform == "ROM hack candidate"), target => Assert.Equal("unsupported", target.Read));
    }
    [Fact] public void RepresentativeGenerationParserTypesResolveToExactRegistryEntries()
    {
        SaveFile[] saves =
        [
            new SAV4HGSS { Version = GameVersion.HG },
            new SAV7USUM { Version = GameVersion.US },
            new SAV8SWSH { Version = GameVersion.SW },
            new SAV9ZA { Version = GameVersion.ZA },
        ];
        var expected = new[] { "heartgold", "ultra-sun", "sword", "legends-za" };
        for (var i = 0; i < saves.Length; i++)
            Assert.Equal(expected[i], GameCompatibilityRegistry.Resolve(saves[i]).Id);
    }
    [Fact] public void EveryEnabledFormatFamilyExistsInPinnedPkhexCore()
    {
        var names = new[]
        {
            "SAV1", "SAV2", "SAV3RS", "SAV3E", "SAV3FRLG", "SAV3Colosseum", "SAV3XD",
            "SAV4DP", "SAV4Pt", "SAV4HGSS", "SAV5BW", "SAV5B2W2", "SAV6XY", "SAV6AO",
            "SAV7SM", "SAV7USUM", "SAV7b", "SAV8SWSH", "SAV8BS", "SAV8LA", "SAV9SV", "SAV9ZA"
        };
        var assembly = typeof(SaveFile).Assembly;
        Assert.All(names, name => Assert.NotNull(assembly.GetType("PKHeX.Core." + name)));
        Assert.Equal(names.Length, names.Distinct().Count());
    }
    [Fact] public void PkhexGroupedGameVersionsImportAsHonestFamiliesInsteadOfFailingOrGuessing()
    {
        SaveFile[] saves =
        [
            new SAV1(LanguageID.English, GameVersion.RB),
            new SAV2(LanguageID.English, GameVersion.GS),
            new SAV3RS(),
            new SAV3FRLG(),
            new SAV4DP(),
        ];
        var expected = new[] { "red-blue", "gold-silver", "ruby-sapphire", "firered-leafgreen", "diamond-pearl" };
        for (var i = 0; i < saves.Length; i++)
        {
            var detected = GameCompatibilityRegistry.Resolve(saves[i]);
            Assert.Equal(expected[i], detected.Id);
            Assert.Equal("game-pair-ambiguous-read-only", detected.SupportState);
            Assert.Contains("without guessing", detected.Limitations);
        }
    }
    private static byte[] SyntheticGen3Sectors()
    {
        // Synthetic sector layout, never a gameplay or legality fixture.
        var data = new byte[0x20000];
        for (var group = 0; group < 2; group++)
            for (var sector = 0; sector < 14; sector++)
            {
                var offset = group * 0xE000 + sector * 0x1000;
                System.Buffers.Binary.BinaryPrimitives.WriteUInt16LittleEndian(data.AsSpan(offset + 0xFF4), (ushort)sector);
                System.Buffers.Binary.BinaryPrimitives.WriteUInt32LittleEndian(data.AsSpan(offset + 0xFF8), 0x08012025);
            }
        data[6] = data[7] = 0xff; // International trainer-name padding.
        return data;
    }
    private static SAV3E SyntheticEmerald()
    {
        var save = new SAV3E(SyntheticGen3Sectors().AsMemory());
        save.Small[0xAC] = 2; // Nonzero Emerald encryption-key discriminator.
        save.Small[0x890] = 1; // Emerald small-block extent; not gameplay evidence.
        return save;
    }
    public void Dispose() { SqliteConnection.ClearAllPools(); if (Directory.Exists(root)) Directory.Delete(root, true); }
}
