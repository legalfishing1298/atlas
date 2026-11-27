using System.Security.Cryptography;
using System.Text.Json;
using Microsoft.Data.Sqlite;
using PKHeX.Core;

namespace Atlas.Sidecar;

public sealed class CollectionStore : IDisposable
{
    private readonly SqliteConnection db;
    private readonly string databasePath;
    public CollectionStore(string directory)
    {
        Directory.CreateDirectory(directory);
        databasePath = Path.Combine(directory, "collection.db");
        db = new SqliteConnection(new SqliteConnectionStringBuilder { DataSource = databasePath, ForeignKeys = true, Pooling = false }.ToString());
        db.Open();
        Execute("PRAGMA journal_mode=WAL; PRAGMA synchronous=FULL; PRAGMA busy_timeout=5000;");
        var version = Convert.ToInt32(Scalar("PRAGMA user_version"));
        if (version > 8) throw new InvalidOperationException("This collection requires a newer Atlas version.");
        if (version == 0)
        {
            using var tx = db.BeginTransaction();
            Execute("""
                CREATE TABLE boxes(id TEXT PRIMARY KEY, name TEXT NOT NULL CHECK(length(trim(name)) BETWEEN 1 AND 60), position INTEGER NOT NULL UNIQUE);
                CREATE TABLE preferences(key TEXT PRIMARY KEY, value TEXT NOT NULL);
                CREATE TABLE snapshots(hash TEXT PRIMARY KEY, data BLOB NOT NULL, created_at TEXT NOT NULL);
                CREATE TABLE saves(id TEXT PRIMARY KEY, name TEXT NOT NULL, game TEXT NOT NULL, trainer TEXT NOT NULL, hash TEXT NOT NULL UNIQUE REFERENCES snapshots(hash), boxed INTEGER NOT NULL, imported_at TEXT NOT NULL);
                CREATE TABLE individuals(id TEXT PRIMARY KEY, original_hash TEXT NOT NULL REFERENCES snapshots(hash), provenance TEXT NOT NULL CHECK(provenance IN ('official','unofficial','unknown')), quarantined INTEGER NOT NULL DEFAULT 1 CHECK(quarantined IN (0,1)));
                CREATE TABLE locations(pokemon_id TEXT PRIMARY KEY REFERENCES individuals(id), kind TEXT NOT NULL CHECK(kind IN ('atlas','save','pending','conflict','trash','released')), box_id TEXT REFERENCES boxes(id), slot INTEGER CHECK(slot BETWEEN 0 AND 29), save_id TEXT REFERENCES saves(id), CHECK((kind='atlas' AND box_id IS NOT NULL AND slot IS NOT NULL AND save_id IS NULL) OR (kind='save' AND save_id IS NOT NULL AND box_id IS NULL AND slot IS NULL) OR (kind NOT IN ('atlas','save') AND box_id IS NULL AND slot IS NULL AND save_id IS NULL)), UNIQUE(box_id,slot));
                CREATE TABLE events(id INTEGER PRIMARY KEY AUTOINCREMENT, kind TEXT NOT NULL, detail TEXT NOT NULL, created_at TEXT NOT NULL);
                CREATE TRIGGER snapshots_immutable BEFORE UPDATE ON snapshots BEGIN SELECT RAISE(ABORT,'Native snapshots are immutable'); END;
                CREATE TRIGGER events_immutable BEFORE UPDATE ON events BEGIN SELECT RAISE(ABORT,'Events are append-only'); END;
                CREATE TRIGGER events_no_delete BEFORE DELETE ON events BEGIN SELECT RAISE(ABORT,'Events are append-only'); END;
                INSERT INTO boxes VALUES('box-1','Box 1',0);
                INSERT INTO preferences VALUES('theme','system'),('density','comfortable'),('spriteSize','medium');
                PRAGMA user_version=1;
                """, tx);
            tx.Commit();
        }
        if (version < 2)
        {
            // Back up the old database using SQLite's online backup API, including WAL state.
            if (version == 1)
            {
                var backupPath = Path.Combine(directory, "before-v2-" + Guid.NewGuid().ToString("N") + ".db");
                using var backup = new SqliteConnection(new SqliteConnectionStringBuilder { DataSource = backupPath, Pooling = false }.ToString());
                backup.Open(); db.BackupDatabase(backup);
                using var check = backup.CreateCommand(); check.CommandText = "PRAGMA integrity_check";
                if (Convert.ToString(check.ExecuteScalar()) != "ok") throw new InvalidOperationException("Migration backup verification failed. Collection was not changed.");
            }
            using var tx = db.BeginTransaction();
            Execute("""
                ALTER TABLE saves ADD COLUMN source_filename TEXT NOT NULL DEFAULT '';
                CREATE TABLE save_backups(id TEXT PRIMARY KEY, save_id TEXT NOT NULL REFERENCES saves(id), hash TEXT NOT NULL REFERENCES snapshots(hash), reason TEXT NOT NULL, created_at TEXT NOT NULL, UNIQUE(save_id,hash));
                INSERT INTO save_backups SELECT id, id, hash, 'Initial import', imported_at FROM saves;
                PRAGMA user_version=2;
                """, tx);
            tx.Commit();
        }
        if (version < 3)
        {
            using var tx = db.BeginTransaction();
            Execute("""
                ALTER TABLE individuals ADD COLUMN species INTEGER NOT NULL DEFAULT 0 CHECK(species BETWEEN 0 AND 2000);
                ALTER TABLE individuals ADD COLUMN species_name TEXT NOT NULL DEFAULT '';
                ALTER TABLE individuals ADD COLUMN nickname TEXT NOT NULL DEFAULT '';
                ALTER TABLE individuals ADD COLUMN level INTEGER NOT NULL DEFAULT 0 CHECK(level BETWEEN 0 AND 100);
                ALTER TABLE individuals ADD COLUMN form INTEGER NOT NULL DEFAULT 0 CHECK(form BETWEEN 0 AND 255);
                ALTER TABLE individuals ADD COLUMN shiny INTEGER NOT NULL DEFAULT 0 CHECK(shiny IN (0,1));
                ALTER TABLE individuals ADD COLUMN gender INTEGER NOT NULL DEFAULT 2 CHECK(gender BETWEEN 0 AND 2);
                ALTER TABLE individuals ADD COLUMN is_egg INTEGER NOT NULL DEFAULT 0 CHECK(is_egg IN (0,1));
                ALTER TABLE individuals ADD COLUMN checksum_valid INTEGER NOT NULL DEFAULT 0 CHECK(checksum_valid IN (0,1));
                ALTER TABLE individuals ADD COLUMN native_format TEXT NOT NULL DEFAULT '';
                ALTER TABLE individuals ADD COLUMN source_save_id TEXT REFERENCES saves(id);
                ALTER TABLE individuals ADD COLUMN source_box INTEGER;
                ALTER TABLE individuals ADD COLUMN source_slot INTEGER;
                ALTER TABLE individuals ADD COLUMN deposited_at TEXT NOT NULL DEFAULT '';
                ALTER TABLE individuals ADD COLUMN favorite INTEGER NOT NULL DEFAULT 0 CHECK(favorite IN (0,1));
                ALTER TABLE individuals ADD COLUMN locked INTEGER NOT NULL DEFAULT 0 CHECK(locked IN (0,1));
                CREATE UNIQUE INDEX individuals_source_position ON individuals(source_save_id,source_box,source_slot) WHERE source_save_id IS NOT NULL;
                PRAGMA user_version=3;
                """, tx);
            tx.Commit();
        }
        if (version < 4)
        {
            using var tx = db.BeginTransaction();
            Execute("""
                CREATE TABLE dex_registrations(
                    species INTEGER NOT NULL CHECK(species BETWEEN 1 AND 2000),
                    form INTEGER NOT NULL CHECK(form BETWEEN 0 AND 255),
                    species_name TEXT NOT NULL,
                    first_pokemon_id TEXT NOT NULL,
                    first_observed_at TEXT NOT NULL,
                    eligibility TEXT NOT NULL DEFAULT 'pending' CHECK(eligibility IN ('pending','official','unofficial')),
                    PRIMARY KEY(species,form)
                );
                INSERT OR IGNORE INTO dex_registrations(species,form,species_name,first_pokemon_id,first_observed_at)
                SELECT species,form,max(species_name),min(id),min(deposited_at)
                FROM individuals
                WHERE species > 0 AND checksum_valid=1
                GROUP BY species,form;
                PRAGMA user_version=4;
                """, tx);
            tx.Commit();
        }
        if (version < 5)
        {
            using var tx = db.BeginTransaction();
            Execute("""
                INSERT OR IGNORE INTO preferences(key,value) VALUES('performanceMode','balanced');
                PRAGMA user_version=5;
                """, tx);
            tx.Commit();
        }
        if (version < 6)
        {
            if (version > 0)
            {
                var backupPath = Path.Combine(directory, "before-v6-" + Guid.NewGuid().ToString("N") + ".db");
                using var backup = new SqliteConnection(new SqliteConnectionStringBuilder { DataSource = backupPath, Pooling = false }.ToString());
                backup.Open(); db.BackupDatabase(backup);
                using var check = backup.CreateCommand(); check.CommandText = "PRAGMA integrity_check";
                if (Convert.ToString(check.ExecuteScalar()) != "ok") throw new InvalidOperationException("Migration backup verification failed.");
            }
            using var tx = db.BeginTransaction();
            Execute("""
                CREATE TABLE transaction_journal(
                    id TEXT PRIMARY KEY,
                    operation TEXT NOT NULL CHECK(operation IN ('deposit')),
                    status TEXT NOT NULL CHECK(status IN ('prepared','committed','aborted','conflict')),
                    source_save_id TEXT NOT NULL REFERENCES saves(id),
                    source_hash TEXT NOT NULL REFERENCES snapshots(hash),
                    target_hash TEXT NOT NULL,
                    pokemon_hash TEXT NOT NULL,
                    pokemon_id TEXT NOT NULL,
                    source_box INTEGER NOT NULL,
                    source_slot INTEGER NOT NULL,
                    target_box_id TEXT NOT NULL,
                    target_slot INTEGER NOT NULL CHECK(target_slot BETWEEN 0 AND 29),
                    detail TEXT NOT NULL,
                    prepared_at TEXT NOT NULL,
                    completed_at TEXT,
                    CHECK((status='prepared' AND completed_at IS NULL) OR (status<>'prepared' AND completed_at IS NOT NULL))
                );
                CREATE UNIQUE INDEX transaction_journal_pokemon ON transaction_journal(pokemon_id);
                CREATE TRIGGER transaction_journal_no_delete BEFORE DELETE ON transaction_journal BEGIN SELECT RAISE(ABORT,'Transaction journals cannot be deleted'); END;
                ALTER TABLE individuals ADD COLUMN transaction_id TEXT REFERENCES transaction_journal(id);
                CREATE UNIQUE INDEX individuals_transaction ON individuals(transaction_id) WHERE transaction_id IS NOT NULL;
                PRAGMA user_version=6;
                """, tx);
            tx.Commit();
        }
        if (version < 7)
        {
            // Withdrawals get their own journal rather than rebuilding
            // transaction_journal, whose CHECK constraint only allows deposits and
            // which is referenced by individuals.transaction_id. Rebuilding that
            // table under foreign keys would either fail or orphan the link.
            if (version > 0)
            {
                var backupPath = Path.Combine(directory, "before-v7-" + Guid.NewGuid().ToString("N") + ".db");
                using var backup = new SqliteConnection(new SqliteConnectionStringBuilder { DataSource = backupPath, Pooling = false }.ToString());
                backup.Open(); db.BackupDatabase(backup);
                using var check = backup.CreateCommand(); check.CommandText = "PRAGMA integrity_check";
                if (Convert.ToString(check.ExecuteScalar()) != "ok") throw new InvalidOperationException("Migration backup verification failed.");
            }
            using var tx = db.BeginTransaction();
            Execute("""
                CREATE TABLE withdraw_journal(
                    id TEXT PRIMARY KEY,
                    operation TEXT NOT NULL DEFAULT 'withdraw' CHECK(operation='withdraw'),
                    status TEXT NOT NULL CHECK(status IN ('prepared','committed','aborted','conflict')),
                    save_id TEXT NOT NULL REFERENCES saves(id),
                    source_hash TEXT NOT NULL REFERENCES snapshots(hash),
                    target_hash TEXT NOT NULL,
                    pokemon_hash TEXT NOT NULL,
                    pokemon_id TEXT NOT NULL,
                    target_box INTEGER NOT NULL CHECK(target_box BETWEEN 0 AND 63),
                    target_slot INTEGER NOT NULL CHECK(target_slot BETWEEN 0 AND 999),
                    atlas_box_id TEXT NOT NULL,
                    atlas_slot INTEGER NOT NULL CHECK(atlas_slot BETWEEN 0 AND 29),
                    detail TEXT NOT NULL,
                    prepared_at TEXT NOT NULL,
                    completed_at TEXT,
                    CHECK((status='prepared' AND completed_at IS NULL) OR (status<>'prepared' AND completed_at IS NOT NULL))
                );
                CREATE UNIQUE INDEX withdraw_journal_pokemon ON withdraw_journal(pokemon_id);
                CREATE TRIGGER withdraw_journal_no_delete BEFORE DELETE ON withdraw_journal BEGIN SELECT RAISE(ABORT,'Transaction journals cannot be deleted'); END;
                PRAGMA user_version=7;
                """, tx);
            tx.Commit();
        }
        if (version < 8)
        {
            // An identity now survives withdrawal, so it can appear in several
            // journals and be deposited from a previously used source slot.
            if (version > 0)
            {
                var backupPath = Path.Combine(directory, "before-v8-" + Guid.NewGuid().ToString("N") + ".db");
                using var backup = new SqliteConnection(new SqliteConnectionStringBuilder { DataSource = backupPath, Pooling = false }.ToString());
                backup.Open(); db.BackupDatabase(backup);
                using var check = backup.CreateCommand(); check.CommandText = "PRAGMA integrity_check";
                if (Convert.ToString(check.ExecuteScalar()) != "ok") throw new InvalidOperationException("Migration backup verification failed.");
            }
            using var tx = db.BeginTransaction();
            Execute("""
                DROP INDEX IF EXISTS withdraw_journal_pokemon;
                DROP INDEX IF EXISTS transaction_journal_pokemon;
                DROP INDEX IF EXISTS individuals_source_position;
                PRAGMA user_version=8;
                """, tx);
            tx.Commit();
        }
        RecoverPreparedTransactions();
        RecoverPreparedWithdrawals();
    }

    public object Dispatch(string method, JsonElement p) => method switch
    {
        "state" => State(),
        "create_box" => CreateBox(p.GetProperty("name").GetString() ?? ""),
        "rename_box" => RenameBox(p.GetProperty("id").GetString() ?? "", p.GetProperty("name").GetString() ?? ""),
        "delete_box" => DeleteBox(p.GetProperty("id").GetString() ?? ""),
        "preferences" => SetPreference(p.GetProperty("key").GetString() ?? "", p.GetProperty("value").GetString() ?? ""),
        "audit" => Audit(),
        "export_collection" => ExportCollection(p.GetProperty("path").GetString() ?? ""),
        "inspect_save" => PreviewSave(Convert.FromBase64String(p.GetProperty("bytes").GetString() ?? "")),
        "compare_save_backup" => CompareSaveBackup(p.GetProperty("saveId").GetString() ?? "", p.GetProperty("backupId").GetString() ?? "", p.GetProperty("expectedHash").GetString() ?? ""),
        "save_detail" => SaveDetail(p.GetProperty("id").GetString() ?? ""),
        "import_save" => ImportSave(p.GetProperty("name").GetString() ?? "", Convert.FromBase64String(p.GetProperty("bytes").GetString() ?? ""), p.TryGetProperty("filename", out var filename) ? filename.GetString() ?? "" : ""),
        "preview_deposit" => DepositPokemon(
            p.GetProperty("saveId").GetString() ?? "",
            p.GetProperty("sourceBox").GetInt32(),
            p.GetProperty("sourceSlot").GetInt32(),
            p.TryGetProperty("boxId", out var boxId) ? boxId.GetString() : null,
            p.TryGetProperty("slot", out var slot) ? slot.GetInt32() : null,
            RequiredHash(p), previewOnly: true),
        "deposit_pokemon" => CommitReviewedDeposit(p),
        "preview_withdraw" => WithdrawPokemon(
            p.GetProperty("pokemonId").GetString() ?? "",
            p.GetProperty("saveId").GetString() ?? "",
            p.GetProperty("targetBox").GetInt32(),
            p.GetProperty("targetSlot").GetInt32(),
            RequiredHash(p), previewOnly: true),
        "withdraw_pokemon" => CommitReviewedWithdraw(p),
        "move_pokemon" => MovePokemon(p.GetProperty("id").GetString() ?? "", p.GetProperty("boxId").GetString() ?? "", p.GetProperty("slot").GetInt32()),
        "set_pokemon_flags" => SetPokemonFlags(
            p.GetProperty("id").GetString() ?? "",
            p.GetProperty("favorite").GetBoolean(),
            p.GetProperty("locked").GetBoolean()),
        _ => throw new InvalidOperationException("This operation is unavailable. Native writes and transfers are disabled.")
    };

    public object State() => new
    {
        protocolVersion = 1,
        development = Environment.GetEnvironmentVariable("ATLAS_ENVIRONMENT") == "development",
        boxes = Rows("SELECT id,name,position,(SELECT count(*) FROM locations WHERE box_id=boxes.id) AS count FROM boxes ORDER BY position"),
        saves = Rows("SELECT id,name,game,trainer,hash,boxed,imported_at AS importedAt,source_filename AS sourceFilename FROM saves ORDER BY imported_at DESC"),
        compatibility = GameCompatibilityRegistry.Targets,
        preferences = Rows("SELECT key,value FROM preferences").ToDictionary(r => (string)r["key"], r => (string)r["value"]),
        storedCount = Convert.ToInt32(Scalar("SELECT count(*) FROM locations WHERE kind='atlas'")),
        storedPokemon = Rows("""
            SELECT individuals.id,locations.box_id AS boxId,locations.slot,
                   individuals.species,individuals.species_name AS speciesName,individuals.nickname,
                   individuals.level,individuals.form,individuals.shiny,individuals.gender,
                   individuals.is_egg AS isEgg,individuals.checksum_valid AS checksumValid,
                   individuals.native_format AS nativeFormat,individuals.deposited_at AS depositedAt,
                   individuals.favorite,individuals.locked,individuals.source_save_id AS sourceSaveId,
                   individuals.source_box AS sourceBox,individuals.source_slot AS sourceSlot,
                   saves.name AS sourceSaveName,saves.game AS originGame
            FROM individuals
            JOIN locations ON locations.pokemon_id=individuals.id AND locations.kind='atlas'
            LEFT JOIN saves ON saves.id=individuals.source_save_id
            ORDER BY locations.box_id,locations.slot
            """),
        dexRegistrations = Rows("SELECT species,form,species_name AS speciesName,first_pokemon_id AS firstPokemonId,first_observed_at AS firstObservedAt,eligibility FROM dex_registrations ORDER BY species,form"),
        transactions = Rows("""
            SELECT id,operation,status,source_save_id AS sourceSaveId,source_hash AS sourceHash,
                   target_hash AS targetHash,pokemon_hash AS pokemonHash,pokemon_id AS pokemonId,
                   source_box AS sourceBox,source_slot AS sourceSlot,target_box_id AS targetBoxId,
                   target_slot AS targetSlot,detail,prepared_at AS preparedAt,completed_at AS completedAt
            FROM transaction_journal ORDER BY prepared_at DESC LIMIT 100
            """),
        withdrawals = Rows("""
            SELECT id,operation,status,save_id AS saveId,source_hash AS sourceHash,target_hash AS targetHash,
                   pokemon_hash AS pokemonHash,pokemon_id AS pokemonId,target_box AS targetBox,target_slot AS targetSlot,
                   atlas_box_id AS atlasBoxId,atlas_slot AS atlasSlot,detail,prepared_at AS preparedAt,completed_at AS completedAt
            FROM withdraw_journal ORDER BY prepared_at DESC LIMIT 100
            """),
        capabilities = new { saveInspection = true, storage = true, recovery = true, nativeWrites = false, transfers = false, cloud = false },
    };

    public object CreateBox(string name)
    {
        name = ValidName(name);
        using var tx = db.BeginTransaction();
        Execute("INSERT INTO boxes VALUES($id,$name,(SELECT coalesce(max(position),-1)+1 FROM boxes))", tx, ("$id", Guid.NewGuid().ToString()), ("$name", name));
        tx.Commit();
        return State();
    }
    public object RenameBox(string id, string name)
    {
        name = ValidName(name);
        if (Execute("UPDATE boxes SET name=$name WHERE id=$id", null, ("$name", name), ("$id", id)) != 1)
            throw new InvalidOperationException("Box no longer exists. Refresh the collection.");
        return State();
    }
    public object DeleteBox(string id)
    {
        using var tx = db.BeginTransaction();
        if (Convert.ToInt32(Scalar("SELECT count(*) FROM boxes", tx)) <= 1) throw new InvalidOperationException("Keep at least one box in the collection.");
        if (Execute("DELETE FROM boxes WHERE id=$id AND NOT EXISTS(SELECT 1 FROM locations WHERE box_id=$id)", tx, ("$id", id)) != 1)
            throw new InvalidOperationException("Only an existing empty box can be deleted.");
        tx.Commit();
        return State();
    }
    public object SetPreference(string key, string value)
    {
        var allowed = key switch
        {
            "theme" => new[] { "system", "light", "dark" },
            "density" => ["comfortable", "compact"],
            "spriteSize" => ["small", "medium", "large"],
            "performanceMode" => ["balanced", "battery"],
            _ => [],
        };
        if (!allowed.Contains(value)) throw new InvalidOperationException("Unsupported preference.");
        Execute("UPDATE preferences SET value=$value WHERE key=$key", null, ("$value", value), ("$key", key));
        return State();
    }

    public static SaveInspection Inspect(byte[] bytes)
    {
        var review = SaveReader.Read(bytes);
        return new(review.Game, review.Trainer, review.Boxed, review.Hash);
    }
    public object PreviewSave(byte[] bytes)
    {
        var review = SaveReader.Read(bytes);
        var duplicate = Convert.ToInt32(Scalar("SELECT count(*) FROM saves WHERE hash=$hash OR EXISTS(SELECT 1 FROM save_backups WHERE hash=$hash)", null, ("$hash", review.Hash))) != 0;
        return new { review, duplicate };
    }
    public object SaveDetail(string id)
    {
        byte[] bytes; string hash;
        using (var cmd = Command("SELECT snapshots.data,saves.hash FROM saves JOIN snapshots ON snapshots.hash=saves.hash WHERE saves.id=$id", null, ("$id", id)))
        using (var reader = cmd.ExecuteReader())
        {
            if (!reader.Read()) throw new InvalidOperationException("Save no longer exists or its snapshot is missing.");
            bytes = (byte[])reader[0]; hash = reader.GetString(1);
        }
        if (Convert.ToHexStringLower(SHA256.HashData(bytes)) != hash) throw new InvalidOperationException("Stored save integrity check failed. No data was changed.");
        var backups = new List<object>();
        using (var cmd = Command("SELECT id,hash,reason,created_at FROM save_backups WHERE save_id=$id ORDER BY created_at DESC", null, ("$id", id)))
        using (var reader = cmd.ExecuteReader())
            while (reader.Read()) backups.Add(new { id = reader.GetString(0), hash = reader.GetString(1), reason = reader.GetString(2), createdAt = reader.GetString(3) });
        return new { review = SaveReader.Read(bytes), backups };
    }
    public object CompareSaveBackup(string saveId, string backupId, string expectedHash)
    {
        // One SELECT pins both versions to the same SQLite read snapshot.
        using var cmd = Command("""
            SELECT s.hash, current.data, b.hash, previous.data
            FROM saves s JOIN save_backups b ON b.save_id=s.id
            JOIN snapshots current ON current.hash=s.hash
            JOIN snapshots previous ON previous.hash=b.hash
            WHERE s.id=$save AND b.id=$backup
            """, null, ("$save", saveId), ("$backup", backupId));
        using var reader = cmd.ExecuteReader();
        if (!reader.Read()) throw new InvalidOperationException("Backup unavailable for this playthrough.");
        if (reader.GetString(0) != expectedHash) throw new InvalidOperationException("The managed save changed. Reopen the playthrough to compare it.");
        var current = SaveReader.Read((byte[])reader[1]);
        var previous = SaveReader.Read((byte[])reader[3]);
        if (current.Hash != expectedHash || previous.Hash != reader.GetString(2))
            throw new InvalidOperationException("Snapshot integrity check failed.");
        if (previous.Game != current.Game || previous.Format != current.Format ||
            previous.BoxCount != current.BoxCount || previous.SlotsPerBox != current.SlotsPerBox)
            throw new InvalidOperationException("The snapshots have incompatible game or box layouts.");

        var slots = new List<object>();
        foreach (var box in current.Boxes)
        {
            var before = previous.Boxes[box.Index].Pokemon.ToDictionary(p => p.Slot);
            var after = box.Pokemon.ToDictionary(p => p.Slot);
            foreach (var slot in before.Keys.Union(after.Keys).Order())
            {
                var oldRecord = before.GetValueOrDefault(slot);
                var newRecord = after.GetValueOrDefault(slot);
                if (oldRecord != newRecord)
                    slots.Add(new { box = box.Index, slot, before = oldRecord, after = newRecord });
            }
        }
        static object Progress(SaveReview save) => new { save.Trainer, save.TrainerId, save.SecretId, save.PlayTime, save.PokedexSeen, save.PokedexCaught, save.Boxed };
        return new { slots, before = Progress(previous), after = Progress(current) };
    }
    public object ImportSave(string name, byte[] bytes, string filename = "")
    {
        name = ValidName(name);
        filename = new string(filename.Where(c => !char.IsControl(c)).Take(255).ToArray());
        // Preserve exact original input even if an upstream reader mutates its input buffer.
        var inspection = Inspect(bytes.ToArray());
        var hash = Convert.ToHexStringLower(SHA256.HashData(bytes));
        using var tx = db.BeginTransaction();
        if (Convert.ToInt32(Scalar("SELECT count(*) FROM saves WHERE hash=$hash OR EXISTS(SELECT 1 FROM save_backups WHERE hash=$hash)", tx, ("$hash", hash))) != 0)
            throw new InvalidOperationException("This exact save is already in the library. It was not imported twice.");
        var now = DateTimeOffset.UtcNow.ToString("O");
        var id = Guid.NewGuid().ToString();
        Execute("INSERT OR IGNORE INTO snapshots VALUES($hash,$data,$now)", tx, ("$hash", hash), ("$data", bytes), ("$now", now));
        Execute("INSERT INTO saves(id,name,game,trainer,hash,boxed,imported_at,source_filename) VALUES($id,$name,$game,$trainer,$hash,$boxed,$now,$filename)", tx,
            ("$id", id), ("$name", name), ("$game", inspection.Game), ("$trainer", inspection.Trainer), ("$hash", hash), ("$boxed", inspection.Boxed), ("$now", now), ("$filename", filename));
        Execute("INSERT INTO save_backups VALUES($backup,$id,$hash,'Initial import',$now)", tx, ("$backup", Guid.NewGuid().ToString()), ("$id", id), ("$hash", hash), ("$now", now));
        Execute("INSERT INTO events(kind,detail,created_at) VALUES('save_inspected',$detail,$now)", tx, ("$detail", JsonSerializer.Serialize(new { hash, inspection.Game, inspection.Boxed })), ("$now", now));
        tx.Commit();
        return State();
    }
    private static string RequiredHash(JsonElement p)
    {
        if (!p.TryGetProperty("expectedHash", out var property) || property.ValueKind != JsonValueKind.String)
            throw new InvalidOperationException("Review this deposit before applying it.");
        var hash = property.GetString() ?? "";
        if (hash.Length != 64 || hash.Any(c => !char.IsAsciiHexDigit(c)))
            throw new InvalidOperationException("A valid reviewed save hash is required.");
        return hash.ToLowerInvariant();
    }
    private object CommitReviewedDeposit(JsonElement p)
    {
        var hash = RequiredHash(p);
        if (!p.TryGetProperty("operationId", out var operation) || !Guid.TryParse(operation.GetString(), out var id))
            throw new InvalidOperationException("A reviewed operation ID is required.");
        var saveId = p.GetProperty("saveId").GetString() ?? "";
        var sourceBox = p.GetProperty("sourceBox").GetInt32();
        var sourceSlot = p.GetProperty("sourceSlot").GetInt32();
        var boxId = p.GetProperty("boxId").GetString() ?? "";
        var slot = p.GetProperty("slot").GetInt32();
        if (string.IsNullOrWhiteSpace(boxId) || slot is < 0 or > 29)
            throw new InvalidOperationException("Review an existing destination box and slot first.");
        using (var cmd = Command("SELECT source_save_id,source_hash,source_box,source_slot,target_box_id,target_slot,status FROM transaction_journal WHERE id=$id", null, ("$id", id.ToString())))
        using (var reader = cmd.ExecuteReader())
        {
            if (reader.Read())
            {
                if (reader.GetString(0) != saveId || reader.GetString(1) != hash || reader.GetInt32(2) != sourceBox ||
                    reader.GetInt32(3) != sourceSlot || reader.GetString(4) != boxId || reader.GetInt32(5) != slot)
                    throw new InvalidOperationException("This operation ID belongs to a different deposit. Review again.");
                if (reader.GetString(6) != "committed")
                    throw new InvalidOperationException("This operation did not commit. Check recovery status and review again.");
                // A lost response can be retried, even after subsequent save changes or box moves.
                reader.Close();
                return State();
            }
        }
        return DepositPokemon(saveId, sourceBox, sourceSlot, boxId, slot, hash, id.ToString());
    }
    public object DepositPokemon(string saveId, int sourceBox, int sourceSlot, string? requestedBoxId = null, int? requestedSlot = null,
        string? expectedHash = null, string? operationId = null, bool previewOnly = false)
    {
        if (Convert.ToInt32(Scalar("SELECT count(*) FROM transaction_journal WHERE status='conflict'")) != 0 ||
            Convert.ToInt32(Scalar("SELECT count(*) FROM withdraw_journal WHERE status='conflict'")) != 0)
            throw new InvalidOperationException("Resolve transaction recovery conflicts before depositing Pokémon.");
        byte[] currentBytes;
        string currentHash;
        using (var cmd = Command("SELECT snapshots.data,saves.hash FROM saves JOIN snapshots ON snapshots.hash=saves.hash WHERE saves.id=$id", null, ("$id", saveId)))
        using (var reader = cmd.ExecuteReader())
        {
            if (!reader.Read()) throw new InvalidOperationException("The managed save copy no longer exists.");
            currentBytes = (byte[])reader[0]; currentHash = reader.GetString(1);
        }
        if (Convert.ToHexStringLower(SHA256.HashData(currentBytes)) != currentHash)
            throw new InvalidOperationException("The managed save copy failed its integrity check. Nothing was changed.");
        if (expectedHash != null && expectedHash != currentHash)
            throw new InvalidOperationException("The managed save changed after inspection. Reload it and review the deposit again.");

        var before = SaveReader.Read(currentBytes);
        if (sourceBox < 0 || sourceBox >= before.BoxCount || sourceSlot < 0 || sourceSlot >= before.SlotsPerBox)
            throw new InvalidOperationException("The selected native box slot is outside this save's storage layout.");
        var summary = before.Boxes[sourceBox].Pokemon.SingleOrDefault(p => p.Slot == sourceSlot)
            ?? throw new InvalidOperationException("That save slot is empty or has already been deposited.");
        if (!summary.ChecksumValid) throw new InvalidOperationException("Records that fail checksum or species validation cannot enter Atlas storage.");

        var editable = SaveReader.OpenManagedCopy(currentBytes);
        if (editable.IsBoxSlotLocked(sourceBox, sourceSlot) || editable.IsBoxSlotOverwriteProtected(sourceBox, sourceSlot))
            throw new InvalidOperationException("This game marks the selected native slot as protected. Atlas did not change it.");
        var entity = editable.GetBoxSlotAtIndex(sourceBox, sourceSlot);
        var entityBytes = entity.Data.ToArray();
        var entityHash = Convert.ToHexStringLower(SHA256.HashData(entityBytes));
        editable.SetBoxSlotAtIndex(editable.BlankPKM, sourceBox, sourceSlot);
        var updatedBytes = editable.Write().ToArray();
        var after = SaveReader.Read(updatedBytes);
        if (after.Game != before.Game || after.Boxed != before.Boxed - 1 || after.Boxes[sourceBox].Pokemon.Any(p => p.Slot == sourceSlot))
            throw new InvalidOperationException("Atlas could not verify a one-slot managed-copy update. Nothing was changed.");
        var updatedHash = Convert.ToHexStringLower(SHA256.HashData(updatedBytes));
        var now = DateTimeOffset.UtcNow.ToString("O");
        var transactionId = operationId ?? Guid.NewGuid().ToString();
        var returning = new List<string>();
        using (var cmd = Command("""
            SELECT individuals.id FROM individuals JOIN locations ON locations.pokemon_id=individuals.id
            WHERE locations.kind='save' AND locations.save_id=$save AND individuals.original_hash=$hash
            """, null, ("$save", saveId), ("$hash", entityHash)))
        using (var reader = cmd.ExecuteReader())
            while (reader.Read()) returning.Add(reader.GetString(0));
        if (returning.Count > 1)
            throw new InvalidOperationException("Atlas cannot tell which identity this record belongs to. Nothing was changed.");
        var isReturning = returning.Count == 1;
        var pokemonId = isReturning ? returning[0] : Guid.NewGuid().ToString();
        var target = PlanTargetSlot(requestedBoxId, requestedSlot);
        if (previewOnly)
        {
            if (target.CreateBox)
                throw new InvalidOperationException("Atlas storage is full. Create an empty box and review again.");
            return new { operationId = transactionId, saveId, sourceBox, sourceSlot, expectedHash = currentHash,
                boxId = target.BoxId, slot = target.Slot,
                boxName = Convert.ToString(Scalar("SELECT name FROM boxes WHERE id=$id", null, ("$id", target.BoxId))),
                pokemon = summary, resultHash = updatedHash,
                warning = "Managed copy only. Original file unchanged. Structural validation is not gameplay or legitimacy evidence." };
        }
        var journalDetail = JsonSerializer.Serialize(new
        {
            transactionId,
            pokemonId,
            saveId,
            sourceBox,
            sourceSlot,
            targetBoxId = target.BoxId,
            targetSlot = target.Slot,
            sourceHash = currentHash,
            targetHash = updatedHash,
            pokemonHash = entityHash,
        });

        using (var prepare = db.BeginTransaction())
        {
            Execute("INSERT OR IGNORE INTO save_backups VALUES($id,$save,$hash,'Before deposit',$now)", prepare,
                ("$id", Guid.NewGuid().ToString()), ("$save", saveId), ("$hash", currentHash), ("$now", now));
            Execute("""
                INSERT INTO transaction_journal(
                    id,operation,status,source_save_id,source_hash,target_hash,pokemon_hash,pokemon_id,
                    source_box,source_slot,target_box_id,target_slot,detail,prepared_at,completed_at)
                VALUES($id,'deposit','prepared',$save,$sourceHash,$targetHash,$pokemonHash,$pokemonId,
                       $sourceBox,$sourceSlot,$targetBox,$targetSlot,$detail,$now,NULL)
                """, prepare,
                ("$id", transactionId), ("$save", saveId), ("$sourceHash", currentHash), ("$targetHash", updatedHash),
                ("$pokemonHash", entityHash), ("$pokemonId", pokemonId), ("$sourceBox", sourceBox), ("$sourceSlot", sourceSlot),
                ("$targetBox", target.BoxId), ("$targetSlot", target.Slot), ("$detail", journalDetail), ("$now", now));
            prepare.Commit();
        }

        try
        {
            using var tx = db.BeginTransaction();
            if (target.CreateBox)
                Execute("INSERT INTO boxes(id,name,position) VALUES($id,$name,(SELECT coalesce(max(position),-1)+1 FROM boxes))", tx,
                    ("$id", target.BoxId), ("$name", target.BoxName));
            if (Convert.ToInt32(Scalar("SELECT count(*) FROM boxes WHERE id=$id", tx, ("$id", target.BoxId))) != 1 ||
                Convert.ToInt32(Scalar("SELECT count(*) FROM locations WHERE box_id=$id AND slot=$slot", tx, ("$id", target.BoxId), ("$slot", target.Slot))) != 0)
                throw new InvalidOperationException("The Atlas destination changed while the deposit was being prepared. Nothing was committed.");
            Execute("INSERT OR IGNORE INTO snapshots VALUES($hash,$data,$now)", tx, ("$hash", entityHash), ("$data", entityBytes), ("$now", now));
            Execute("INSERT OR IGNORE INTO snapshots VALUES($hash,$data,$now)", tx, ("$hash", updatedHash), ("$data", updatedBytes), ("$now", now));
            Execute("UPDATE saves SET hash=$hash,boxed=$boxed WHERE id=$id AND hash=$old", tx,
                ("$hash", updatedHash), ("$boxed", after.Boxed), ("$id", saveId), ("$old", currentHash));
            if (Convert.ToInt32(Scalar("SELECT changes()", tx)) != 1)
                throw new InvalidOperationException("The managed save changed while the deposit was being prepared. Nothing was committed.");
            if (isReturning)
            {
                // Identity, provenance, original record and user flags are kept.
                Execute("UPDATE individuals SET source_save_id=$save,source_box=$sourceBox,source_slot=$sourceSlot,deposited_at=$now,transaction_id=$transaction WHERE id=$id", tx,
                    ("$save", saveId), ("$sourceBox", sourceBox), ("$sourceSlot", sourceSlot), ("$now", now), ("$transaction", transactionId), ("$id", pokemonId));
                if (Execute("UPDATE locations SET kind='atlas',box_id=$box,slot=$slot,save_id=NULL WHERE pokemon_id=$id AND kind='save' AND save_id=$save", tx,
                        ("$box", target.BoxId), ("$slot", target.Slot), ("$id", pokemonId), ("$save", saveId)) != 1)
                    throw new InvalidOperationException("The recorded location changed while the deposit was being prepared. Nothing was committed.");
            }
            else
            {
                Execute("""
                    INSERT INTO individuals(id,original_hash,provenance,quarantined,species,species_name,nickname,level,form,shiny,gender,is_egg,checksum_valid,native_format,source_save_id,source_box,source_slot,deposited_at,transaction_id)
                    VALUES($id,$hash,'unknown',0,$species,$speciesName,$nickname,$level,$form,$shiny,$gender,$egg,1,$format,$save,$sourceBox,$sourceSlot,$now,$transaction)
                    """, tx,
                    ("$id", pokemonId), ("$hash", entityHash), ("$species", summary.Species), ("$speciesName", summary.SpeciesName),
                    ("$nickname", summary.Nickname), ("$level", summary.Level), ("$form", summary.Form), ("$shiny", summary.Shiny ? 1 : 0),
                    ("$gender", summary.Gender), ("$egg", summary.IsEgg ? 1 : 0), ("$format", before.Format), ("$save", saveId),
                    ("$sourceBox", sourceBox), ("$sourceSlot", sourceSlot), ("$now", now), ("$transaction", transactionId));
                Execute("INSERT INTO locations(pokemon_id,kind,box_id,slot,save_id) VALUES($id,'atlas',$box,$slot,NULL)", tx,
                    ("$id", pokemonId), ("$box", target.BoxId), ("$slot", target.Slot));
            }
            Execute("""
                INSERT OR IGNORE INTO dex_registrations(species,form,species_name,first_pokemon_id,first_observed_at,eligibility)
                VALUES($species,$form,$speciesName,$id,$now,'pending')
                """, tx, ("$species", summary.Species), ("$form", summary.Form), ("$speciesName", summary.SpeciesName), ("$id", pokemonId), ("$now", now));
            Execute("INSERT INTO events(kind,detail,created_at) VALUES('deposit',$detail,$now)", tx, ("$detail", journalDetail), ("$now", now));
            if (Execute("UPDATE transaction_journal SET status='committed',completed_at=$now WHERE id=$id AND status='prepared'", tx,
                    ("$now", now), ("$id", transactionId)) != 1)
                throw new InvalidOperationException("The deposit journal is unavailable. Nothing was committed.");
            tx.Commit();
        }
        catch
        {
            CompletePreparedTransaction(transactionId, "aborted", "Deposit preparation failed before the ownership change committed.");
            throw;
        }
        return State();
    }
    private object CommitReviewedWithdraw(JsonElement p)
    {
        var hash = RequiredHash(p);
        if (!p.TryGetProperty("operationId", out var operation) || !Guid.TryParse(operation.GetString(), out var id))
            throw new InvalidOperationException("A reviewed operation ID is required.");
        var pokemonId = p.GetProperty("pokemonId").GetString() ?? "";
        var saveId = p.GetProperty("saveId").GetString() ?? "";
        var targetBox = p.GetProperty("targetBox").GetInt32();
        var targetSlot = p.GetProperty("targetSlot").GetInt32();
        using (var cmd = Command("SELECT pokemon_id,save_id,source_hash,target_box,target_slot,status FROM withdraw_journal WHERE id=$id", null, ("$id", id.ToString())))
        using (var reader = cmd.ExecuteReader())
        {
            if (reader.Read())
            {
                if (reader.GetString(0) != pokemonId || reader.GetString(1) != saveId || reader.GetString(2) != hash ||
                    reader.GetInt32(3) != targetBox || reader.GetInt32(4) != targetSlot)
                    throw new InvalidOperationException("This operation ID belongs to a different withdrawal. Review again.");
                if (reader.GetString(5) != "committed")
                    throw new InvalidOperationException("This operation did not commit. Check recovery status and review again.");
                reader.Close();
                return State();
            }
        }
        return WithdrawPokemon(pokemonId, saveId, targetBox, targetSlot, hash, id.ToString());
    }
    public object WithdrawPokemon(string pokemonId, string saveId, int targetBox, int targetSlot,
        string? expectedHash = null, string? operationId = null, bool previewOnly = false)
    {
        if (Convert.ToInt32(Scalar("SELECT count(*) FROM transaction_journal WHERE status='conflict'")) != 0 ||
            Convert.ToInt32(Scalar("SELECT count(*) FROM withdraw_journal WHERE status='conflict'")) != 0)
            throw new InvalidOperationException("Resolve transaction recovery conflicts before withdrawing Pokémon.");

        string originalHash, nativeFormat, atlasBoxId, speciesName, nickname;
        int atlasSlot, species, level, form, gender, shiny, isEgg;
        using (var cmd = Command("""
            SELECT individuals.original_hash, individuals.native_format, locations.box_id, locations.slot,
                   individuals.species, individuals.species_name, individuals.nickname, individuals.level,
                   individuals.form, individuals.shiny, individuals.gender, individuals.is_egg, individuals.locked
            FROM individuals JOIN locations ON locations.pokemon_id=individuals.id
            WHERE individuals.id=$id AND locations.kind='atlas'
            """, null, ("$id", pokemonId)))
        using (var reader = cmd.ExecuteReader())
        {
            if (!reader.Read()) throw new InvalidOperationException("That Pokémon is not in Atlas storage.");
            originalHash = reader.GetString(0); nativeFormat = reader.GetString(1);
            atlasBoxId = reader.GetString(2); atlasSlot = reader.GetInt32(3);
            species = reader.GetInt32(4); speciesName = reader.GetString(5); nickname = reader.GetString(6);
            level = reader.GetInt32(7); form = reader.GetInt32(8); shiny = reader.GetInt32(9);
            gender = reader.GetInt32(10); isEgg = reader.GetInt32(11);
            if (reader.GetInt32(12) != 0) throw new InvalidOperationException("This Pokémon is locked. Unlock it in Atlas before withdrawing.");
        }

        byte[] entityBytes;
        using (var cmd = Command("SELECT data FROM snapshots WHERE hash=$hash", null, ("$hash", originalHash)))
        using (var reader = cmd.ExecuteReader())
        {
            if (!reader.Read()) throw new InvalidOperationException("The preserved native record is missing. Nothing was changed.");
            entityBytes = (byte[])reader[0];
        }
        if (Convert.ToHexStringLower(SHA256.HashData(entityBytes)) != originalHash)
            throw new InvalidOperationException("The preserved native record failed its integrity check. Nothing was changed.");

        byte[] currentBytes;
        string currentHash;
        using (var cmd = Command("SELECT snapshots.data,saves.hash FROM saves JOIN snapshots ON snapshots.hash=saves.hash WHERE saves.id=$id", null, ("$id", saveId)))
        using (var reader = cmd.ExecuteReader())
        {
            if (!reader.Read()) throw new InvalidOperationException("The managed save copy no longer exists.");
            currentBytes = (byte[])reader[0]; currentHash = reader.GetString(1);
        }
        if (Convert.ToHexStringLower(SHA256.HashData(currentBytes)) != currentHash)
            throw new InvalidOperationException("The managed save copy failed its integrity check. Nothing was changed.");
        if (expectedHash != null && expectedHash != currentHash)
            throw new InvalidOperationException("The managed save changed after inspection. Reload it and review the withdrawal again.");

        var before = SaveReader.Read(currentBytes);
        var saveName = Convert.ToString(Scalar("SELECT name FROM saves WHERE id=$id", null, ("$id", saveId)))!;
        if (before.Format != nativeFormat)
            throw new InvalidOperationException($"Cross-format withdrawal is not implemented. This Pokémon is {nativeFormat}; the destination save is {before.Format}. Read-only inspection remains available.");
        if (targetBox < 0 || targetBox >= before.BoxCount || targetSlot < 0 || targetSlot >= before.SlotsPerBox)
            throw new InvalidOperationException("The selected destination slot is outside this save's storage layout.");
        if (before.Boxes[targetBox].Pokemon.Any(p => p.Slot == targetSlot))
            throw new InvalidOperationException("That save slot is already occupied.");

        var editable = SaveReader.OpenManagedCopy(currentBytes);
        if (editable.IsBoxSlotLocked(targetBox, targetSlot) || editable.IsBoxSlotOverwriteProtected(targetBox, targetSlot))
            throw new InvalidOperationException("This game marks the destination slot as protected. Atlas did not change it.");
        var pk = EntityFormat.GetFromBytes(entityBytes.AsMemory(), editable.Context)
            ?? throw new InvalidOperationException("The preserved native record could not be decoded for this save.");
        // No import adaptation: the preserved record must not be rewritten.
        editable.SetBoxSlotAtIndex(pk, targetBox, targetSlot, EntityImportSettings.None);
        var updatedBytes = editable.Write().ToArray();
        var after = SaveReader.Read(updatedBytes);
        if (after.Game != before.Game || after.Boxed != before.Boxed + 1 ||
            !after.Boxes[targetBox].Pokemon.Any(p => p.Slot == targetSlot))
            throw new InvalidOperationException("Atlas could not verify a one-slot managed-copy withdrawal. Nothing was changed.");
        if (!SaveReader.OpenManagedCopy(updatedBytes).GetBoxSlotAtIndex(targetBox, targetSlot).Data.ToArray().AsSpan().SequenceEqual(entityBytes))
            throw new InvalidOperationException("The written record would differ from the preserved original. Nothing was changed.");
        var updatedHash = Convert.ToHexStringLower(SHA256.HashData(updatedBytes));
        var now = DateTimeOffset.UtcNow.ToString("O");
        var transactionId = operationId ?? Guid.NewGuid().ToString();
        var summary = new BoxedPokemon(targetSlot, species, speciesName, nickname, level, form, shiny != 0, gender, isEgg != 0, true);
        if (previewOnly)
        {
            return new
            {
                operationId = transactionId, pokemonId, saveId, saveName, atlasBoxId, atlasSlot, targetBox, targetSlot,
                expectedHash = currentHash, pokemon = summary, resultHash = updatedHash,
                warning = "Managed copy only. Original file unchanged. Structural validation is not gameplay or legitimacy evidence.",
            };
        }
        var journalDetail = JsonSerializer.Serialize(new
        {
            transactionId, pokemonId, saveId, atlasBoxId, atlasSlot, targetBox, targetSlot,
            sourceHash = currentHash, targetHash = updatedHash, pokemonHash = originalHash,
        });

        using (var prepare = db.BeginTransaction())
        {
            Execute("INSERT OR IGNORE INTO save_backups VALUES($id,$save,$hash,'Before withdrawal',$now)", prepare,
                ("$id", Guid.NewGuid().ToString()), ("$save", saveId), ("$hash", currentHash), ("$now", now));
            Execute("""
                INSERT INTO withdraw_journal(
                    id,operation,status,save_id,source_hash,target_hash,pokemon_hash,pokemon_id,
                    target_box,target_slot,atlas_box_id,atlas_slot,detail,prepared_at,completed_at)
                VALUES($id,'withdraw','prepared',$save,$sourceHash,$targetHash,$pokemonHash,$pokemonId,
                       $targetBox,$targetSlot,$atlasBox,$atlasSlot,$detail,$now,NULL)
                """, prepare,
                ("$id", transactionId), ("$save", saveId), ("$sourceHash", currentHash), ("$targetHash", updatedHash),
                ("$pokemonHash", originalHash), ("$pokemonId", pokemonId), ("$targetBox", targetBox),
                ("$targetSlot", targetSlot), ("$atlasBox", atlasBoxId), ("$atlasSlot", atlasSlot),
                ("$detail", journalDetail), ("$now", now));
            prepare.Commit();
        }

        try
        {
            using var tx = db.BeginTransaction();
            if (Convert.ToInt32(Scalar("""
                SELECT count(*) FROM individuals JOIN locations ON locations.pokemon_id=individuals.id
                WHERE individuals.id=$id AND individuals.locked=0 AND locations.kind='atlas' AND locations.box_id=$box AND locations.slot=$slot
                """, tx, ("$id", pokemonId), ("$box", atlasBoxId), ("$slot", atlasSlot))) != 1)
                throw new InvalidOperationException("The Atlas location changed while the withdrawal was being prepared. Nothing was committed.");
            Execute("INSERT OR IGNORE INTO snapshots VALUES($hash,$data,$now)", tx, ("$hash", updatedHash), ("$data", updatedBytes), ("$now", now));
            Execute("UPDATE saves SET hash=$hash,boxed=$boxed WHERE id=$id AND hash=$old", tx,
                ("$hash", updatedHash), ("$boxed", after.Boxed), ("$id", saveId), ("$old", currentHash));
            if (Convert.ToInt32(Scalar("SELECT changes()", tx)) != 1)
                throw new InvalidOperationException("The managed save changed while the withdrawal was being prepared. Nothing was committed.");
            // The identity stays; only its one logical location moves.
            if (Execute("UPDATE locations SET kind='save',box_id=NULL,slot=NULL,save_id=$save WHERE pokemon_id=$id AND kind='atlas'", tx,
                    ("$save", saveId), ("$id", pokemonId)) != 1)
                throw new InvalidOperationException("The Atlas location changed while the withdrawal was being prepared. Nothing was committed.");
            Execute("INSERT INTO events(kind,detail,created_at) VALUES('withdraw',$detail,$now)", tx, ("$detail", journalDetail), ("$now", now));
            if (Execute("UPDATE withdraw_journal SET status='committed',completed_at=$now WHERE id=$id AND status='prepared'", tx,
                    ("$now", now), ("$id", transactionId)) != 1)
                throw new InvalidOperationException("The withdrawal journal is unavailable. Nothing was committed.");
            tx.Commit();
        }
        catch
        {
            CompletePreparedWithdrawal(transactionId, "aborted", "Withdrawal preparation failed before the ownership change committed.");
            throw;
        }
        return State();
    }
    private void CompletePreparedWithdrawal(string id, string status, string recoveryNote)
    {
        var now = DateTimeOffset.UtcNow.ToString("O");
        using var tx = db.BeginTransaction();
        if (Execute("UPDATE withdraw_journal SET status=$status,completed_at=$now WHERE id=$id AND status='prepared'", tx,
                ("$status", status), ("$now", now), ("$id", id)) == 1)
            Execute("INSERT INTO events(kind,detail,created_at) VALUES('recovery',$detail,$now)", tx,
                ("$detail", JsonSerializer.Serialize(new { transactionId = id, status, recoveryNote })), ("$now", now));
        tx.Commit();
    }
    private void RecoverPreparedWithdrawals()
    {
        var pending = new List<(string Id, string SaveId, string SourceHash, string PokemonId)>();
        using (var cmd = Command("SELECT id,save_id,source_hash,pokemon_id FROM withdraw_journal WHERE status='prepared'", null))
        using (var reader = cmd.ExecuteReader())
            while (reader.Read()) pending.Add((reader.GetString(0), reader.GetString(1), reader.GetString(2), reader.GetString(3)));
        foreach (var operation in pending)
        {
            using var tx = db.BeginTransaction();
            var currentHash = Convert.ToString(Scalar("SELECT hash FROM saves WHERE id=$id", tx, ("$id", operation.SaveId)));
            var stillStored = Convert.ToInt32(Scalar("SELECT count(*) FROM locations WHERE pokemon_id=$id AND kind='atlas'", tx, ("$id", operation.PokemonId))) != 0;
            // Unchanged save plus an Atlas location means nothing happened.
            var status = currentHash == operation.SourceHash && stillStored ? "aborted" : "conflict";
            var now = DateTimeOffset.UtcNow.ToString("O");
            if (Execute("UPDATE withdraw_journal SET status=$status,completed_at=$now WHERE id=$id AND status='prepared'", tx,
                ("$status", status), ("$now", now), ("$id", operation.Id)) == 1)
                Execute("INSERT INTO events(kind,detail,created_at) VALUES('recovery',$detail,$now)", tx,
                    ("$detail", JsonSerializer.Serialize(new { transactionId = operation.Id, status, recoveryNote = "Startup reconciliation; conflicting evidence requires manual review." })), ("$now", now));
            tx.Commit();
        }
    }
    public object MovePokemon(string id, string boxId, int slot)
    {
        if (slot is < 0 or > 29) throw new InvalidOperationException("Choose a destination slot from 1 to 30.");
        using var tx = db.BeginTransaction();
        if (Convert.ToInt32(Scalar("SELECT count(*) FROM boxes WHERE id=$id", tx, ("$id", boxId))) != 1)
            throw new InvalidOperationException("The destination box no longer exists.");
        if (Convert.ToInt32(Scalar("SELECT count(*) FROM individuals JOIN locations ON locations.pokemon_id=individuals.id WHERE individuals.id=$id AND locations.kind='atlas' AND individuals.locked=0", tx, ("$id", id))) != 1)
            throw new InvalidOperationException("This Pokémon is unavailable or locked.");
        if (Convert.ToInt32(Scalar("SELECT count(*) FROM locations WHERE box_id=$box AND slot=$slot AND pokemon_id<>$id", tx, ("$box", boxId), ("$slot", slot), ("$id", id))) != 0)
            throw new InvalidOperationException("That Atlas slot is already occupied.");
        Execute("UPDATE locations SET box_id=$box,slot=$slot WHERE pokemon_id=$id AND kind='atlas'", tx, ("$box", boxId), ("$slot", slot), ("$id", id));
        var now = DateTimeOffset.UtcNow.ToString("O");
        Execute("INSERT INTO events(kind,detail,created_at) VALUES('move',$detail,$now)", tx,
            ("$detail", JsonSerializer.Serialize(new { pokemonId = id, boxId, slot })), ("$now", now));
        tx.Commit();
        return State();
    }
    public object SetPokemonFlags(string id, bool favorite, bool locked)
    {
        using var tx = db.BeginTransaction();
        if (Execute("""
            UPDATE individuals
            SET favorite=$favorite,locked=$locked
            WHERE id=$id AND EXISTS(
                SELECT 1 FROM locations WHERE pokemon_id=$id AND kind='atlas'
            )
            """, tx, ("$favorite", favorite ? 1 : 0), ("$locked", locked ? 1 : 0), ("$id", id)) != 1)
            throw new InvalidOperationException("This Pokémon is no longer available in Atlas storage.");
        var now = DateTimeOffset.UtcNow.ToString("O");
        Execute("INSERT INTO events(kind,detail,created_at) VALUES('metadata',$detail,$now)", tx,
            ("$detail", JsonSerializer.Serialize(new { pokemonId = id, favorite, locked })), ("$now", now));
        tx.Commit();
        return State();
    }
    private TargetPlan PlanTargetSlot(string? requestedBoxId, int? requestedSlot)
    {
        if (!string.IsNullOrWhiteSpace(requestedBoxId) || requestedSlot.HasValue)
        {
            if (string.IsNullOrWhiteSpace(requestedBoxId) || !requestedSlot.HasValue || requestedSlot is < 0 or > 29)
                throw new InvalidOperationException("Choose both a destination box and an open slot from 1 to 30.");
            if (Convert.ToInt32(Scalar("SELECT count(*) FROM boxes WHERE id=$id", null, ("$id", requestedBoxId!))) != 1)
                throw new InvalidOperationException("The destination box no longer exists.");
            if (Convert.ToInt32(Scalar("SELECT count(*) FROM locations WHERE box_id=$id AND slot=$slot", null, ("$id", requestedBoxId!), ("$slot", requestedSlot!.Value))) != 0)
                throw new InvalidOperationException("That Atlas slot is already occupied.");
            return new(requestedBoxId!, requestedSlot.Value, false, "");
        }
        using (var cmd = Command("""
            SELECT boxes.id,slots.value
            FROM boxes
            JOIN (SELECT 0 value UNION ALL SELECT 1 UNION ALL SELECT 2 UNION ALL SELECT 3 UNION ALL SELECT 4 UNION ALL SELECT 5 UNION ALL SELECT 6 UNION ALL SELECT 7 UNION ALL SELECT 8 UNION ALL SELECT 9 UNION ALL SELECT 10 UNION ALL SELECT 11 UNION ALL SELECT 12 UNION ALL SELECT 13 UNION ALL SELECT 14 UNION ALL SELECT 15 UNION ALL SELECT 16 UNION ALL SELECT 17 UNION ALL SELECT 18 UNION ALL SELECT 19 UNION ALL SELECT 20 UNION ALL SELECT 21 UNION ALL SELECT 22 UNION ALL SELECT 23 UNION ALL SELECT 24 UNION ALL SELECT 25 UNION ALL SELECT 26 UNION ALL SELECT 27 UNION ALL SELECT 28 UNION ALL SELECT 29) slots
            LEFT JOIN locations ON locations.box_id=boxes.id AND locations.slot=slots.value
            WHERE locations.pokemon_id IS NULL
            ORDER BY boxes.position,slots.value LIMIT 1
            """, null))
        using (var reader = cmd.ExecuteReader())
            if (reader.Read()) return new(reader.GetString(0), reader.GetInt32(1), false, "");
        var count = Convert.ToInt32(Scalar("SELECT count(*) FROM boxes"));
        var id = Guid.NewGuid().ToString();
        return new(id, 0, true, $"Box {count + 1}");
    }
    private void CompletePreparedTransaction(string id, string status, string recoveryNote)
    {
        var now = DateTimeOffset.UtcNow.ToString("O");
        using var tx = db.BeginTransaction();
        if (Execute("UPDATE transaction_journal SET status=$status,completed_at=$now WHERE id=$id AND status='prepared'", tx,
                ("$status", status), ("$now", now), ("$id", id)) == 1)
            Execute("INSERT INTO events(kind,detail,created_at) VALUES('recovery',$detail,$now)", tx,
                ("$detail", JsonSerializer.Serialize(new { transactionId = id, status, recoveryNote })), ("$now", now));
        tx.Commit();
    }
    private void RecoverPreparedTransactions()
    {
        var pending = new List<(string Id, string SaveId, string SourceHash, string TargetHash, string PokemonId)>();
        using (var cmd = Command("SELECT id,source_save_id,source_hash,target_hash,pokemon_id FROM transaction_journal WHERE status='prepared'", null))
        using (var reader = cmd.ExecuteReader())
            while (reader.Read()) pending.Add((reader.GetString(0), reader.GetString(1), reader.GetString(2), reader.GetString(3), reader.GetString(4)));
        foreach (var operation in pending)
        {
            // Serialize observation and recovery against an overlapping sidecar commit.
            using var tx = db.BeginTransaction();
            var currentHash = Convert.ToString(Scalar("SELECT hash FROM saves WHERE id=$id", tx, ("$id", operation.SaveId)));
            var individualExists = Convert.ToInt32(Scalar("SELECT count(*) FROM individuals WHERE id=$id", tx, ("$id", operation.PokemonId))) != 0;
            var status = currentHash == operation.SourceHash && !individualExists ? "aborted" : "conflict";
            var now = DateTimeOffset.UtcNow.ToString("O");
            if (Execute("UPDATE transaction_journal SET status=$status,completed_at=$now WHERE id=$id AND status='prepared'", tx,
                ("$status", status), ("$now", now), ("$id", operation.Id)) == 1)
                Execute("INSERT INTO events(kind,detail,created_at) VALUES('recovery',$detail,$now)", tx,
                    ("$detail", JsonSerializer.Serialize(new { transactionId = operation.Id, status, recoveryNote = "Startup reconciliation; conflicting evidence requires manual review." })), ("$now", now));
            tx.Commit();
        }
    }
    public object Audit()
    {
        var findings = new List<string>();
        var integrity = Convert.ToString(Scalar("PRAGMA integrity_check"));
        if (integrity != "ok") findings.Add("SQLite integrity check: " + integrity);
        if (Rows("PRAGMA foreign_key_check").Count > 0) findings.Add("Broken database references.");
        if (Convert.ToInt32(Scalar("SELECT count(*) FROM individuals WHERE id NOT IN (SELECT pokemon_id FROM locations)")) > 0) findings.Add("Individuals without a logical location.");
        var pendingTransactions = Convert.ToInt32(Scalar("SELECT count(*) FROM transaction_journal WHERE status='prepared'"));
        if (pendingTransactions > 0) findings.Add($"Unfinished transaction journals: {pendingTransactions}.");
        var transactionConflicts = Convert.ToInt32(Scalar("SELECT count(*) FROM transaction_journal WHERE status='conflict'"));
        if (transactionConflicts > 0) findings.Add($"Transaction recovery conflicts requiring review: {transactionConflicts}.");
        var pendingWithdrawals = Convert.ToInt32(Scalar("SELECT count(*) FROM withdraw_journal WHERE status='prepared'"));
        if (pendingWithdrawals > 0) findings.Add($"Unfinished withdrawal journals: {pendingWithdrawals}.");
        var withdrawalConflicts = Convert.ToInt32(Scalar("SELECT count(*) FROM withdraw_journal WHERE status='conflict'"));
        if (withdrawalConflicts > 0) findings.Add($"Withdrawal recovery conflicts requiring review: {withdrawalConflicts}.");
        using var command = db.CreateCommand(); command.CommandText = "SELECT hash,data FROM snapshots";
        using var reader = command.ExecuteReader();
        var checkedSnapshots = 0;
        while (reader.Read())
        {
            checkedSnapshots++;
            if (reader.GetString(0) != Convert.ToHexStringLower(SHA256.HashData((byte[])reader[1]))) findings.Add("Snapshot hash mismatch: " + reader.GetString(0));
        }
        return new { checkedAt = DateTimeOffset.UtcNow.ToString("O"), checkedSnapshots, findings, healthy = findings.Count == 0 };
    }
    public object ExportCollection(string destination)
    {
        if (string.IsNullOrWhiteSpace(destination)) throw new InvalidOperationException("Choose a destination for the collection backup.");
        var path = Path.GetFullPath(destination);
        if (string.Equals(path, Path.GetFullPath(databasePath), StringComparison.OrdinalIgnoreCase))
            throw new InvalidOperationException("Choose a destination outside Atlas's live collection database.");
        var parent = Path.GetDirectoryName(path);
        if (string.IsNullOrEmpty(parent) || !Directory.Exists(parent))
            throw new InvalidOperationException("The backup destination folder is unavailable.");
        var temporary = Path.Combine(parent, $".{Path.GetFileName(path)}.{Guid.NewGuid():N}.tmp");
        try
        {
            using (var backup = new SqliteConnection(new SqliteConnectionStringBuilder { DataSource = temporary, ForeignKeys = true, Pooling = false }.ToString()))
            {
                backup.Open();
                db.BackupDatabase(backup);
                using var integrity = backup.CreateCommand();
                integrity.CommandText = "PRAGMA integrity_check";
                if (Convert.ToString(integrity.ExecuteScalar()) != "ok")
                    throw new InvalidOperationException("The collection backup failed SQLite integrity verification. The destination was not changed.");
                integrity.CommandText = "PRAGMA foreign_key_check";
                using var foreignKeys = integrity.ExecuteReader();
                if (foreignKeys.Read())
                    throw new InvalidOperationException("The collection backup contains broken references. The destination was not changed.");
            }
            using (var stream = new FileStream(temporary, FileMode.Open, FileAccess.ReadWrite, FileShare.None)) stream.Flush(true);
            var bytes = new FileInfo(temporary).Length;
            string hash;
            using (var stream = File.OpenRead(temporary)) hash = Convert.ToHexStringLower(SHA256.HashData(stream));
            File.Move(temporary, path, true);
            return new { filename = Path.GetFileName(path), bytes, sha256 = hash, createdAt = DateTimeOffset.UtcNow.ToString("O") };
        }
        finally
        {
            if (File.Exists(temporary)) File.Delete(temporary);
        }
    }
    private static string ValidName(string name)
    {
        name = name.Trim();
        if (name.Length is < 1 or > 60 || name.Any(char.IsControl)) throw new InvalidOperationException("Use a name of 1–60 characters without control characters.");
        return name;
    }
    private SqliteCommand Command(string sql, SqliteTransaction? tx, params (string, object)[] args)
    {
        var cmd = db.CreateCommand(); cmd.CommandText = sql; cmd.Transaction = tx;
        foreach (var (key, value) in args) cmd.Parameters.AddWithValue(key, value);
        return cmd;
    }
    private int Execute(string sql, SqliteTransaction? tx = null, params (string, object)[] args) { using var cmd = Command(sql, tx, args); return cmd.ExecuteNonQuery(); }
    private object? Scalar(string sql, SqliteTransaction? tx = null, params (string, object)[] args) { using var cmd = Command(sql, tx, args); return cmd.ExecuteScalar(); }
    private List<Dictionary<string, object>> Rows(string sql)
    {
        using var cmd = Command(sql, null); using var reader = cmd.ExecuteReader(); var rows = new List<Dictionary<string, object>>();
        while (reader.Read()) { var row = new Dictionary<string, object>(); for (var i = 0; i < reader.FieldCount; i++) row[reader.GetName(i)] = reader.GetValue(i); rows.Add(row); }
        return rows;
    }
    public void Dispose() => db.Dispose();
}
public record SaveInspection(string Game, string Trainer, int Boxed, string Hash);
internal record TargetPlan(string BoxId, int Slot, bool CreateBox, string BoxName);
