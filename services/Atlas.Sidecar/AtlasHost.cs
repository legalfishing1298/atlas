using System.Text.Json;
using PKForge.Domain;
using PKForge.Engine;
using PKForge.Infrastructure;

namespace Atlas.Sidecar;

/// <summary>
/// Desktop host for PKForge. Parsing, banking, conversion, history, backups and safe writing are
/// PKForge's. Atlas adds managed copies, reviewed requests and interruption recovery, and exposes
/// no generation or editing operation.
/// </summary>
public sealed class AtlasHost : IDisposable
{
    private const int Slots = IBankService.SlotsPerBox;
    private readonly string root;
    private readonly FileStream gate;
    private readonly ManagedSaveAccess access;
    private readonly SaveEngine engine;
    private readonly FileBankService bank;
    private readonly FileBackupService backups;
    private readonly SafeSaveWriter writer;
    private readonly IdentityRegistry identities;
    private readonly TransferPreviewService previews = new(new LegalityService());

    public AtlasHost(string directory)
    {
        root = Path.GetFullPath(directory);
        foreach (var name in new[] { "saves", "originals", "native", "journal" }) Directory.CreateDirectory(Path.Combine(root, name));
        gate = new FileStream(Path.Combine(root, ".lock"), FileMode.OpenOrCreate, FileAccess.ReadWrite, FileShare.None);
        var history = new FilePokemonHistoryStore(Path.Combine(root, FilePokemonHistoryStore.Folder));
        access = new ManagedSaveAccess(Path.Combine(root, "saves"));
        engine = new SaveEngine { History = () => history };
        bank = new FileBankService(Path.Combine(root, "bank"));
        backups = new FileBackupService(Path.Combine(root, "backups"), maxVersions: 10);
        writer = new SafeSaveWriter(engine, backups, access);
        identities = new IdentityRegistry(Path.Combine(root, "identities.json"));
        Recover();
        AdoptUnidentified();
    }

    public async Task<object> DispatchAsync(string method, JsonElement p)
    {
        string Text(string name) => p.GetProperty(name).GetString() ?? "";
        int Number(string name) => p.GetProperty(name).GetInt32();
        return method switch
        {
            "state" => State(),
            "inspect_save" => PreviewSave(p.GetProperty("bytes").GetBytesFromBase64()),
            "import_save" => ImportSave(Text("name"), p.GetProperty("bytes").GetBytesFromBase64(), Text("filename")),
            "read_save" => ReadSave(Text("saveId")),
            "preview_deposit" => PreviewDeposit(Text("saveId"), Number("box"), Number("slot"), Text("expectedHash")),
            "deposit" => await DepositAsync(Text("operationId"), Text("saveId"), Number("box"), Number("slot"), Text("expectedHash")),
            "preview_withdraw" => PreviewWithdraw(p.GetProperty("bankId").GetGuid(), Text("saveId"), Number("box"), Number("slot"), Text("expectedHash")),
            "withdraw" => await WithdrawAsync(Text("operationId"), p.GetProperty("bankId").GetGuid(), Text("saveId"), Number("box"), Number("slot"), Text("expectedHash")),
            "backups" => await BackupsAsync(Text("saveId")),
            "bank_detail" => BankDetail(p.GetProperty("bankId").GetGuid()),
            "export_save" => ExportSave(Text("saveId"), Text("path")),
            "preview_update" => PreviewUpdate(Text("saveId"), p.GetProperty("bytes").GetBytesFromBase64()),
            "update_save" => await UpdateSaveAsync(Text("saveId"), p.GetProperty("bytes").GetBytesFromBase64(), Text("expectedHash")),
            _ => throw new InvalidOperationException("This operation is unavailable."),
        };
    }

    // ---------- reading ----------

    private List<ManagedSave> Saves() => Json.Read<List<ManagedSave>>(Path.Combine(root, "saves.json")) ?? [];

    private ManagedSave Find(string saveId) =>
        Saves().FirstOrDefault(s => s.Id == saveId) ?? throw new InvalidOperationException("That managed save no longer exists.");

    private (byte[] Bytes, string Sha256) Current(string saveId)
    {
        var bytes = File.ReadAllBytes(access.PathFor(Find(saveId).Id));
        return (bytes, Hash.Of(bytes));
    }

    private ISaveEngineSession Open(string saveId, string expectedHash, out byte[] bytes)
    {
        var (current, sha) = Current(saveId);
        if (sha != expectedHash) throw new InvalidOperationException("The save changed after you looked at it. Reload and review again.");
        bytes = current;
        return engine.OpenSession(current, Find(saveId).Filename);
    }

    private static void RequireBoxSlot(ISaveEngineSession session, int box, int slot)
    {
        // Party records use a negative box and are never addressable here.
        if (!session.Snapshot.Slots.Any(s => s.Box >= 0 && s.Box == box && s.Slot == slot))
            throw new InvalidOperationException("Choose a box slot that exists in this save.");
    }

    public object State() => new
    {
        engine = "PKForge",
        saves = Saves().Select(s =>
        {
            var bytes = File.ReadAllBytes(access.PathFor(s.Id));
            var description = engine.TryDescribe(bytes, s.Filename);
            return new { s.Id, s.Name, s.Filename, game = description?.GameName, generation = description?.Generation, trainer = description?.TrainerName };
        }).ToList(),
        bank = new
        {
            boxCount = bank.BoxCount,
            entries = bank.GetAll().Select(e => new
            {
                e.Id, atlasId = identities.InBank(e.Id)?.Id, e.Box, e.Slot, e.Info.Species, speciesName = SpeciesName(e.Info.Species), e.Info.Nickname,
                e.Info.Level, e.Info.Shiny, e.Info.Form, e.Info.Generation, e.Info.Format, e.Info.SourceName,
                gender = e.Info.Traits?.Female == true ? 1 : 0, e.AddedUtc,
            }).ToList(),
        },
        operations = Journal().OrderByDescending(o => o.At).Take(50).Select(o => new
        {
            o.Id, o.Kind, o.Status, o.At, speciesName = o.Species > 0 ? SpeciesName(o.Species) : "Pokémon",
            saveName = Saves().FirstOrDefault(s => s.Id == o.SaveId)?.Name,
        }).ToList(),
        needsAttention = Journal().Any(o => o.Status == "conflict"),
    };

    private static string SpeciesName(int species)
    {
        var names = PKHeX.Core.GameInfo.GetStrings("en").Species;
        return species >= 0 && species < names.Count ? names[species] : $"#{species}";
    }

    public object PreviewSave(byte[] bytes)
    {
        var description = Describe(bytes, null);
        var sha = Hash.Of(bytes);
        return new { review = new { description.GameName, description.Generation, trainer = description.TrainerName, hash = sha }, duplicate = AlreadyHeld(sha) };
    }

    /// <summary>An imported file, or a copy identical to what Atlas holds now (such as its own export).</summary>
    private bool AlreadyHeld(string sha) => Saves().Any(s => s.OriginalSha256 == sha || Current(s.Id).Sha256 == sha);

    private SaveDescription Describe(byte[] bytes, string? filename)
    {
        if (bytes.Length is 0 or > 16 * 1024 * 1024 || engine.TryDescribe(bytes, filename) is not { } description)
            throw new InvalidOperationException(engine.DescribeRejection(bytes) ?? "This file is not a supported Pokémon save.");
        return description;
    }

    public object ImportSave(string name, byte[] bytes, string filename)
    {
        name = name.Trim();
        if (name.Length is 0 or > 60) throw new InvalidOperationException("Name the save using 1 to 60 characters.");
        filename = Path.GetFileName(filename);
        Describe(bytes, filename);
        var sha = Hash.Of(bytes);
        var saves = Saves();
        // Importing the same file twice would let one Pokémon be owned twice.
        if (AlreadyHeld(sha)) throw new InvalidOperationException("This save is already in Atlas.");
        var save = new ManagedSave(Guid.NewGuid().ToString("D"), name, filename, sha, DateTimeOffset.UtcNow);
        AtomicFile.Write(Path.Combine(root, "originals", save.Id + ".sav"), bytes);
        AtomicFile.Write(access.PathFor(save.Id), bytes);
        Json.Write(Path.Combine(root, "saves.json"), saves.Append(save).ToList());
        return State();
    }

    public object ReadSave(string saveId)
    {
        var (bytes, sha) = Current(saveId);
        var save = Find(saveId);
        using var session = engine.OpenSession(bytes, save.Filename);
        var snapshot = session.Snapshot;
        var boxes = snapshot.Slots.Where(s => s.Box >= 0).GroupBy(s => s.Box).OrderBy(g => g.Key).Select(g => new
        {
            index = g.Key,
            name = session.SupportsBoxTools && !string.IsNullOrWhiteSpace(session.GetBoxName(g.Key)) ? session.GetBoxName(g.Key).Trim() : $"Box {g.Key + 1}",
            slotCount = g.Count(),
            pokemon = g.Where(s => s.Species is > 0).Select(s => Describe(session.ReadEntity(s.Box, s.Slot))).ToList(),
        }).ToList();
        return new { saveId, hash = sha, readOnlyReason = writer.WhyWritesAreRefused(saveId, snapshot), boxes };
    }

    private static string Named(IReadOnlyList<string> names, int id) => id > 0 && id < names.Count ? names[id] : "";

    private static object Describe(EntityDetail d)
    {
        var strings = PKHeX.Core.GameInfo.GetStrings("en");
        return new
        {
            d.Slot, d.Species, speciesName = d.SpeciesName, nickname = d.Nickname.Trim(), d.Level, d.Form, shiny = d.IsShiny,
            d.Gender, d.OriginalTrainer, ivs = d.IVs, evs = d.EVs,
            nature = d.Nature >= 0 && d.Nature < strings.Natures.Count ? strings.Natures[d.Nature] : "",
            ability = d.AbilityName ?? Named(strings.Ability, d.Ability),
            item = Named(strings.Item, d.HeldItem),
            moves = new[] { d.Move1, d.Move2, d.Move3, d.Move4 }.Select((id, i) => d.MoveNames?[i] ?? Named(strings.Move, id))
                .Where(name => name.Length > 0).ToList(),
        };
    }

    /// <summary>Read-only facts about a banked record, decoded by PKForge.</summary>
    public object BankDetail(Guid bankId)
    {
        var entry = bank.GetAll().FirstOrDefault(e => e.Id == bankId) ?? throw new InvalidOperationException("That Pokémon is not in the Bank.");
        using var session = engine.OpenEntitySession(bank.GetData(bankId), entry.Info.SourceName, entry.Info.Format)
            ?? throw new InvalidOperationException("This record cannot be shown in detail.");
        var facts = Describe(session.ReadEntity(0, 0));
        var identity = identities.InBank(bankId);
        // The journey is only what Atlas itself observed.
        var journey = Journal().Where(o => identity is not null && o.IdentityId == identity.Id && o.Status == "committed").OrderBy(o => o.At)
            .Select(o => new { o.At, o.Kind, saveName = Saves().FirstOrDefault(s => s.Id == o.SaveId)?.Name }).ToList();
        var json = JsonSerializer.SerializeToNode(facts, new JsonSerializerOptions(JsonSerializerDefaults.Web))!.AsObject();
        json["atlasId"] = identity?.Id.ToString();
        json["journey"] = JsonSerializer.SerializeToNode(journey, new JsonSerializerOptions(JsonSerializerDefaults.Web));
        return json;
    }

    public async Task<object> BackupsAsync(string saveId)
    {
        Find(saveId);
        return (await backups.ListAsync()).Where(b => b.DocumentId == saveId)
            .Select(b => new { b.BackupId, b.CreatedUtc, b.Sha256, b.ChangeDescription, b.SizeBytes }).ToList();
    }

    /// <summary>
    /// Copies Atlas's working save to a new file. Existing files are always refused, so neither
    /// the imported original nor any other save can be replaced.
    /// </summary>
    public object ExportSave(string saveId, string path)
    {
        RequireNoConflict();
        var (bytes, sha) = Current(saveId);
        if (!engine.Validate(bytes)) throw new InvalidOperationException("Atlas's copy of this save failed validation and was not exported.");
        if (!Path.IsPathFullyQualified(path)) throw new InvalidOperationException("Choose where to save the exported file.");
        path = Path.GetFullPath(path);
        if (path.StartsWith(root + Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase))
            throw new InvalidOperationException("Choose a folder outside Atlas's own data.");
        if (File.Exists(path) || Directory.Exists(path))
            throw new InvalidOperationException("That file already exists. Atlas never replaces a file; choose a new name.");
        var temporary = path + "." + Guid.NewGuid().ToString("N") + ".tmp";
        try
        {
            using (var stream = new FileStream(temporary, FileMode.CreateNew, FileAccess.Write, FileShare.None))
            {
                stream.Write(bytes);
                stream.Flush(flushToDisk: true);
            }
            if (Hash.Of(File.ReadAllBytes(temporary)) != sha) throw new InvalidOperationException("The exported copy did not verify. Nothing was saved.");
            File.Move(temporary, path, overwrite: false);
        }
        finally
        {
            if (File.Exists(temporary)) File.Delete(temporary);
        }
        return new { filename = Path.GetFileName(path), sha256 = sha, bytes = bytes.Length };
    }

    // ---------- updating from a played file ----------

    /// <summary>
    /// Every record the file holds in boxes or party. Party records are read only to detect a
    /// second copy; they are never returned, shown or moved.
    /// </summary>
    private List<(int Box, int Species, Fingerprint Print)> Records(byte[] bytes, string filename)
    {
        using var session = engine.OpenSession(bytes, filename);
        return session.Snapshot.Slots.Where(s => s.Species is > 0).Select(s =>
        {
            var record = session.ExportSlot(s.Box, s.Slot);
            return (s.Box, s.Species!.Value, Fingerprint.Of(record.Data, record.Format));
        }).ToList();
    }

    private sealed record UpdatePlan(SaveSnapshot Before, string BeforeSha, string AfterSha, List<string> Missing, int BoxedBefore, int BoxedAfter);

    private UpdatePlan PlanUpdate(string saveId, byte[] bytes)
    {
        RequireNoConflict();
        var save = Find(saveId);
        var (current, currentSha) = Current(saveId);
        var incoming = Describe(bytes, save.Filename);
        var held = Describe(current, save.Filename);
        if (incoming.GameName != held.GameName || incoming.Generation != held.Generation ||
            incoming.TrainerName != held.TrainerName || incoming.TrainerId != held.TrainerId)
            throw new InvalidOperationException("This file is from a different game or trainer. Add it as a new save instead.");
        var sha = Hash.Of(bytes);
        if (sha == currentSha) throw new InvalidOperationException("Atlas already has exactly this save.");
        if (Saves().Any(s => s.Id != saveId && (s.OriginalSha256 == sha || Current(s.Id).Sha256 == sha)))
            throw new InvalidOperationException("Atlas already holds this file as another save.");

        var records = Records(bytes, save.Filename);
        var elsewhere = new Dictionary<string, List<(int Box, int Species, Fingerprint Print)>>();
        foreach (var identity in identities.All())
        {
            var found = records.FirstOrDefault(r => identity.Prints.Any(p => p.Matches(r.Print)));
            if (found.Print is null) continue;
            if (identity.Location.Kind == "bank")
                throw new InvalidOperationException($"{SpeciesName(found.Species)} is in the Atlas Bank but also in this file. It looks like an older save, so nothing was changed.");
            var other = identity.Location.SaveId!;
            if (other == saveId) continue;
            // A trade is believable only when the save it was recorded in no longer holds it.
            if (!elsewhere.TryGetValue(other, out var theirs)) elsewhere[other] = theirs = Records(Current(other).Bytes, Find(other).Filename);
            if (theirs.Any(r => identity.Prints.Any(p => p.Matches(r.Print))))
                throw new InvalidOperationException($"{SpeciesName(found.Species)} is also in “{Find(other).Name}”. Nothing was changed, to avoid owning it twice.");
        }

        var before = Records(current, save.Filename);
        var missing = identities.All()
            .Where(i => i.Location.Kind == "save" && i.Location.SaveId == saveId)
            .Where(i => !records.Any(r => i.Prints.Any(p => p.Matches(r.Print))))
            .Select(i => before.FirstOrDefault(r => i.Prints.Any(p => p.Matches(r.Print))))
            .Where(r => r.Print is not null).Select(r => SpeciesName(r.Species)).ToList();
        using var session = engine.OpenSession(current, save.Filename);
        return new UpdatePlan(session.Snapshot, currentSha, sha, missing, before.Count(r => r.Box >= 0), records.Count(r => r.Box >= 0));
    }

    public object PreviewUpdate(string saveId, byte[] bytes)
    {
        var plan = PlanUpdate(saveId, bytes);
        return new { saveId, expectedHash = plan.BeforeSha, plan.Missing, plan.BoxedBefore, plan.BoxedAfter };
    }

    public async Task<object> UpdateSaveAsync(string saveId, byte[] bytes, string expectedHash)
    {
        // A retry after a lost response finds the file already in place.
        if (Current(saveId).Sha256 == Hash.Of(bytes)) return State();
        var plan = PlanUpdate(saveId, bytes);
        if (plan.BeforeSha != expectedHash) throw new InvalidOperationException("The save changed after you looked at it. Review the update again.");
        var operation = new Operation(Guid.NewGuid().ToString("D"), "update", "prepared", saveId, -1, -1, plan.BeforeSha, plan.AfterSha,
            plan.AfterSha, null, null, -1, -1, DateTimeOffset.UtcNow);
        Record(operation);
        try
        {
            // PKForge's whole-file path: validate, back up the current copy, write atomically.
            await writer.WriteScopedAsync(saveId, plan.Before, bytes, WriteScope.Everything, "Before update from file");
        }
        catch
        {
            if (Current(saveId).Sha256 == plan.BeforeSha) Record(operation with { Status = "aborted" });
            throw;
        }
        Observe(saveId);
        Record(operation with { Status = "committed" });
        return State();
    }

    /// <summary>Records where known Pokémon now are, and how they look after being played. Repeatable.</summary>
    private void Observe(string saveId)
    {
        var records = Records(Current(saveId).Bytes, Find(saveId).Filename);
        foreach (var identity in identities.All().Where(i => i.Location.Kind == "save"))
            if (records.FirstOrDefault(r => identity.Prints.Any(p => p.Matches(r.Print))).Print is { } print)
                identities.Apply(identity.Id, print, Location.Save(saveId));
    }

    // ---------- planning ----------

    private void RequireNoConflict()
    {
        if (Journal().Any(o => o.Status == "conflict"))
            throw new InvalidOperationException("An earlier operation was interrupted in a way Atlas cannot resolve. Transfers are paused.");
    }

    private (int Box, int Slot) FreeBankSlot()
    {
        var used = bank.GetAll().Select(e => (e.Box, e.Slot)).ToHashSet();
        for (var box = 0; box < bank.BoxCount; box++)
            for (var slot = 0; slot < Slots; slot++)
                if (!used.Contains((box, slot))) return (box, slot);
        throw new InvalidOperationException("The Bank is full.");
    }

    private sealed record DepositPlan(SaveSnapshot Before, byte[] Candidate, SlotExport Export, BankEntryInfo Info, string BeforeSha, int BankBox, int BankSlot,
        Guid IdentityId, bool Returning, Fingerprint Print);

    /// <summary>The identity a record from this save belongs to, or a new one. Ambiguity is refused.</summary>
    private (Guid Id, bool Returning) Recognise(Fingerprint print, string saveId)
    {
        var matches = identities.Matching(print).ToList();
        if (matches.Count == 0) return (Guid.NewGuid(), false);
        if (matches.Count > 1)
            throw new InvalidOperationException("Atlas cannot tell which of its Pokémon this record is, so it stays where it is.");
        var location = matches[0].Location;
        if (location.Kind == "bank")
            throw new InvalidOperationException("Atlas already holds this Pokémon in the Bank. A second copy was not stored.");
        if (location.SaveId != saveId)
            throw new InvalidOperationException($"Atlas recorded this Pokémon in “{Saves().FirstOrDefault(s => s.Id == location.SaveId)?.Name}”. This copy was not stored, to avoid owning it twice.");
        return (matches[0].Id, true);
    }

    private DepositPlan PlanDeposit(string saveId, int box, int slot, string expectedHash)
    {
        RequireNoConflict();
        using var session = Open(saveId, expectedHash, out var bytes);
        RequireBoxSlot(session, box, slot);
        var before = session.Snapshot;
        if (writer.WhyWritesAreRefused(saveId, before) is { } refusal) throw new InvalidOperationException(refusal);
        if (session.ReadEntity(box, slot).IsEmpty) throw new InvalidOperationException("That slot is empty.");
        var export = session.ExportSlot(box, slot);
        var info = engine.TryDescribeEntity(export.Data, Find(saveId).Name, export.Format)
            ?? throw new InvalidOperationException("PKForge cannot describe this record, so it stays where it is.");
        var print = Fingerprint.Of(export.Data, export.Format ?? info.Format);
        var (identityId, returning) = Recognise(print, saveId);
        session.ReleaseSlot(box, slot);
        var (bankBox, bankSlot) = FreeBankSlot();
        return new DepositPlan(before, session.Serialize().ToArray(), export, info with { Format = export.Format ?? info.Format }, Hash.Of(bytes), bankBox, bankSlot,
            identityId, returning, print);
    }

    public object PreviewDeposit(string saveId, int box, int slot, string expectedHash)
    {
        var plan = PlanDeposit(saveId, box, slot, expectedHash);
        return new
        {
            operationId = Guid.NewGuid().ToString("D"), saveId, box, slot, expectedHash,
            speciesName = SpeciesName(plan.Info.Species), nickname = plan.Info.Nickname.Trim(), plan.Info.Level, returning = plan.Returning,
            bankBox = plan.BankBox, bankSlot = plan.BankSlot,
        };
    }

    private sealed record WithdrawPlan(SaveSnapshot Before, byte[] Candidate, BankEntry Entry, byte[] Data, string BeforeSha, TransferPreview Preview, ISaveEngineSession Session,
        Guid IdentityId, Fingerprint Landed);

    private WithdrawPlan PlanWithdraw(Guid bankId, string saveId, int box, int slot, string expectedHash)
    {
        RequireNoConflict();
        var entry = bank.GetAll().FirstOrDefault(e => e.Id == bankId) ?? throw new InvalidOperationException("That Pokémon is not in the Bank.");
        var data = bank.GetData(bankId);
        var identity = identities.InBank(bankId) ?? throw new InvalidOperationException("Atlas has no identity for this record, so it stays in the Bank.");
        var session = Open(saveId, expectedHash, out var bytes);
        try
        {
            RequireBoxSlot(session, box, slot);
            var before = session.Snapshot;
            if (writer.WhyWritesAreRefused(saveId, before) is { } refusal) throw new InvalidOperationException(refusal);
            if (!session.ReadEntity(box, slot).IsEmpty) throw new InvalidOperationException("That slot is occupied.");
            var name = entry.Info.Nickname.Trim().Length > 0 ? entry.Info.Nickname.Trim() : SpeciesName(entry.Info.Species);
            using var scratch = engine.OpenSession(bytes, Find(saveId).Filename);
            var preview = previews.Preview(scratch, box, slot, data, entry.Info.Format)
                ?? throw new InvalidOperationException(TransferCompatibility.ExplainRefusal(data, name, before.Format, before.Generation, Find(saveId).Name, entry.Info.Format)
                    ?? $"{name} can't go to that game.");
            // A save that already holds this Pokémon must not receive a second one.
            foreach (var other in before.Slots.Where(s => s.Box >= 0 && s.Species is > 0))
            {
                var present = session.ExportSlot(other.Box, other.Slot);
                var print = Fingerprint.Of(present.Data, present.Format);
                if (identity.Prints.Any(p => p.Matches(print)))
                    throw new InvalidOperationException($"{name} already appears to be in this save (box {other.Box + 1}, slot {other.Slot + 1}). Nothing was moved.");
            }
            if (!BankTransfers.TryImport(session, box, slot, data, out var rejected, entry.Info.Format))
                throw new InvalidOperationException(rejected ?? $"{name} can't go to that game.");
            var landed = session.ExportSlot(box, slot);
            return new WithdrawPlan(before, session.Serialize().ToArray(), entry, data, Hash.Of(bytes), preview, session,
                identity.Id, Fingerprint.Of(landed.Data, landed.Format));
        }
        catch
        {
            session.Dispose();
            throw;
        }
    }

    public object PreviewWithdraw(Guid bankId, string saveId, int box, int slot, string expectedHash)
    {
        var plan = PlanWithdraw(bankId, saveId, box, slot, expectedHash);
        using var session = plan.Session; // never committed: a preview records no history and writes nothing
        return new
        {
            operationId = Guid.NewGuid().ToString("D"), bankId, saveId, box, slot, expectedHash,
            speciesName = SpeciesName(plan.Entry.Info.Species), nickname = plan.Entry.Info.Nickname.Trim(),
            changes = plan.Preview.Changes, warnings = plan.Preview.Warnings, backwards = plan.Preview.Backwards,
            legality = plan.Preview.Legality.ToString(), legalityLines = plan.Preview.LegalityLines,
        };
    }

    // ---------- committing ----------

    private List<Operation> Journal() => Directory.GetFiles(Path.Combine(root, "journal"), "*.json")
        .Select(path => Json.Read<Operation>(path)!).ToList();

    private void Record(Operation operation) => Json.Write(Path.Combine(root, "journal", operation.Id + ".json"), operation);

    /// <summary>True when this exact request already committed, so a retry repeats nothing.</summary>
    private bool AlreadyCommitted(string operationId, string kind, string saveId, int box, int slot, string expectedHash, Guid? bankId)
    {
        if (!Guid.TryParse(operationId, out _)) throw new InvalidOperationException("A reviewed operation ID is required.");
        var previous = Journal().FirstOrDefault(o => o.Id == operationId);
        if (previous is null) return false;
        if (previous.Kind != kind || previous.SaveId != saveId || previous.Box != box || previous.Slot != slot ||
            previous.BeforeSha256 != expectedHash || (bankId is not null && previous.BankId != bankId))
            throw new InvalidOperationException("This operation ID belongs to a different request. Review again.");
        return previous.Status == "committed" ? true : throw new InvalidOperationException("This operation did not commit. Review again.");
    }

    private void KeepNative(byte[] data)
    {
        var path = Path.Combine(root, "native", Hash.Of(data) + ".bin");
        if (!File.Exists(path)) AtomicFile.Write(path, data);
    }

    public async Task<object> DepositAsync(string operationId, string saveId, int box, int slot, string expectedHash)
    {
        if (AlreadyCommitted(operationId, "deposit", saveId, box, slot, expectedHash, null)) return State();
        var plan = PlanDeposit(saveId, box, slot, expectedHash);
        KeepNative(plan.Export.Data);
        var operation = new Operation(operationId, "deposit", "prepared", saveId, box, slot, plan.BeforeSha, Hash.Of(plan.Candidate),
            Hash.Of(plan.Export.Data), plan.Info.Format, null, plan.BankBox, plan.BankSlot, DateTimeOffset.UtcNow, plan.Info.Species,
            plan.IdentityId, plan.Print);
        Record(operation);
        var outcome = await BankTransfers.DepositAsync(bank, [new BankDeposit(plan.Export.Data, plan.Info, plan.BankBox, plan.BankSlot)], async () =>
        {
            await writer.WriteScopedAsync(saveId, plan.Before, plan.Candidate, WriteScope.Only(new SlotRef(box, slot)), "Before deposit");
            return null;
        });
        var added = bank.GetAll().FirstOrDefault(e => e.Box == plan.BankBox && e.Slot == plan.BankSlot);
        // Identity is applied before the journal closes, so recovery can repeat it.
        if (outcome.Success) identities.Apply(plan.IdentityId, plan.Print, Location.Bank(added!.Id));
        Record(operation with { Status = outcome.Success ? "committed" : outcome.Duplicated ? "conflict" : "aborted", BankId = added?.Id });
        return outcome.Success ? State() : throw new InvalidOperationException(outcome.Message);
    }

    public async Task<object> WithdrawAsync(string operationId, Guid bankId, string saveId, int box, int slot, string expectedHash)
    {
        if (AlreadyCommitted(operationId, "withdraw", saveId, box, slot, expectedHash, bankId)) return State();
        var plan = PlanWithdraw(bankId, saveId, box, slot, expectedHash);
        using var session = plan.Session;
        KeepNative(plan.Data);
        var operation = new Operation(operationId, "withdraw", "prepared", saveId, box, slot, plan.BeforeSha, Hash.Of(plan.Candidate),
            Hash.Of(plan.Data), plan.Entry.Info.Format, bankId, plan.Entry.Box, plan.Entry.Slot, DateTimeOffset.UtcNow, plan.Entry.Info.Species,
            plan.IdentityId, plan.Landed);
        Record(operation);
        var outcome = await BankTransfers.WithdrawAsync(bank, [bankId], Find(saveId).Name,
            async () =>
            {
                await writer.WriteScopedAsync(saveId, plan.Before, plan.Candidate, WriteScope.Only(new SlotRef(box, slot)), "Before withdrawal");
                return null;
            },
            async () =>
            {
                await access.WriteAtomicallyAsync(saveId, plan.Before.OriginalBytes);
                return null;
            });
        if (outcome.Success) identities.Apply(plan.IdentityId, plan.Landed, Location.Save(saveId));
        Record(operation with { Status = outcome.Success ? "committed" : outcome.Duplicated ? "conflict" : "aborted" });
        if (!outcome.Success) throw new InvalidOperationException(outcome.Message);
        session.CommitHistory(); // PKForge's rule: history is recorded only once the save is written.
        return State();
    }

    // ---------- interruption recovery ----------

    /// <summary>
    /// A crash can leave a Pokémon in both places or only journaled. The save's hash says which
    /// side of the write we are on; the Bank is then brought to match. Anything else is a conflict.
    /// </summary>
    private void Recover()
    {
        foreach (var operation in Journal().Where(o => o.Status == "prepared"))
        {
            var sha = Current(operation.SaveId).Sha256;
            var entry = bank.GetAll().FirstOrDefault(e =>
                (operation.BankId is { } id ? e.Id == id : e.Box == operation.BankBox && e.Slot == operation.BankSlot)
                && Hash.Of(bank.GetData(e.Id)) == operation.PokemonSha256);
            var written = sha == operation.AfterSha256;
            if (!written && sha != operation.BeforeSha256) { Record(operation with { Status = "conflict" }); continue; }
            if (operation.Kind == "update")
            {
                if (written) Observe(operation.SaveId);
                Record(operation with { Status = written ? "committed" : "aborted" });
                continue;
            }
            if (operation.Kind == "deposit")
            {
                if (written && entry is null) { Record(operation with { Status = "conflict" }); continue; }
                if (!written && entry is not null) bank.Remove(entry.Id);
            }
            else
            {
                if (!written && entry is null) { Record(operation with { Status = "conflict" }); continue; }
                if (written && entry is not null) bank.Remove(entry.Id);
            }
            if (written && operation.Print is { } print)
                identities.Apply(operation.IdentityId, print,
                    operation.Kind == "deposit" ? Location.Bank(entry!.Id) : Location.Save(operation.SaveId));
            Record(operation with { Status = written ? "committed" : "aborted", BankId = operation.BankId ?? entry?.Id });
        }
    }

    /// <summary>Bank records stored before identities existed get one; nothing about them is changed.</summary>
    private void AdoptUnidentified()
    {
        if (Journal().Any(o => o.Status != "committed" && o.Status != "aborted")) return;
        foreach (var entry in bank.GetAll().Where(e => identities.InBank(e.Id) is null))
            identities.Apply(Guid.NewGuid(), Fingerprint.Of(bank.GetData(entry.Id), entry.Info.Format), Location.Bank(entry.Id));
    }

    public void Dispose() => gate.Dispose();
}
