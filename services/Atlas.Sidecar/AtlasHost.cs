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
public sealed partial class AtlasHost : IDisposable
{
    private const int Slots = IBankService.SlotsPerBox;
    private readonly string root;
    private readonly FileStream gate;
    private readonly ManagedSaveAccess access;
    private readonly SaveEngine engine;
    private readonly FileBankService bank;
    /// <summary>Pokémon the player released: PKForge's own Bank store, used as a recycle bin until restored or emptied.</summary>
    private readonly FileBankService released;
    private readonly FileBackupService backups;
    private readonly SafeSaveWriter writer;
    private readonly IdentityRegistry identities;
    private readonly MetadataStore notes;
    private readonly TransferPreviewService previews = new(new LegalityService());

    public AtlasHost(string directory)
    {
        root = Path.GetFullPath(directory);
        foreach (var name in new[] { "saves", "originals", "native", "journal", "sessions" }) Directory.CreateDirectory(Path.Combine(root, name));
        gate = new FileStream(Path.Combine(root, ".lock"), FileMode.OpenOrCreate, FileAccess.ReadWrite, FileShare.None);
        var history = new FilePokemonHistoryStore(Path.Combine(root, FilePokemonHistoryStore.Folder));
        access = new ManagedSaveAccess(Path.Combine(root, "saves"));
        engine = new SaveEngine { History = () => history };
        bank = new FileBankService(Path.Combine(root, "bank"));
        released = new FileBankService(Path.Combine(root, "released"));
        backups = new FileBackupService(Path.Combine(root, "backups"), maxVersions: 10);
        writer = new SafeSaveWriter(engine, backups, access);
        identities = new IdentityRegistry(Path.Combine(root, "identities.json"));
        notes = new MetadataStore(Path.Combine(root, "pokemon-notes.json"));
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
            "compatibility" => CompatibilityCatalog.Read(),
            "inspect_save" => PreviewSave(p.GetProperty("bytes").GetBytesFromBase64()),
            "import_save" => ImportSave(Text("name"), p.GetProperty("bytes").GetBytesFromBase64(), Text("filename")),
            "read_save" => ReadSave(Text("saveId")),
            "session_start" => StartSession(Text("saveId")),
            "session_finish" => await FinishSessionAsync(Text("saveId")),
            "session_discard" => DiscardSession(Text("saveId")),
            "preview_batch" => PreviewBatch(Text("saveId"), Text("expectedHash"), Moves(p)),
            "apply_batch" => await ApplyBatchAsync(Text("operationId"), Text("saveId"), Text("expectedHash"), Moves(p)),
            "backups" => await BackupsAsync(Text("saveId")),
            "preview_restore" => await PreviewRestoreAsync(Text("saveId"), Text("backupId")),
            "restore_backup" => await RestoreBackupAsync(Text("saveId"), Text("backupId"), Text("expectedHash")),
            "events" => Events(Text("saveId")),
            "activate_event" => await ActivateEventAsync(Text("operationId"), Text("saveId"), Text("eventId"), Text("expectedHash")),
            "release_bank" => ReleaseFromBank(Text("operationId"), Ids(p, "bankIds")),
            "restore_released" => RestoreReleased(Text("operationId"), Ids(p, "releasedIds")),
            "purge_released" => PurgeReleased(Text("operationId"), Ids(p, "releasedIds")),
            "bank_detail" => BankDetail(p.GetProperty("bankId").GetGuid()),
            "pokemon_notes" => PokemonNotesFor(p.GetProperty("atlasId").GetGuid()),
            "pokemon_profile" => PokemonProfile(p.GetProperty("atlasId").GetGuid()),
            "set_pokemon_notes" => SetPokemonNotes(p.GetProperty("atlasId").GetGuid(),
                p.GetProperty("notes").Deserialize<PokemonNotes>(new JsonSerializerOptions(JsonSerializerDefaults.Web)) ?? new()),
            "export_save" => ExportSave(Text("saveId"), Text("path")),
            "preview_update" => PreviewUpdate(Text("saveId"), p.GetProperty("bytes").GetBytesFromBase64()),
            "update_save" => await UpdateSaveAsync(Text("saveId"), p.GetProperty("bytes").GetBytesFromBase64(), Text("expectedHash")),
            _ => throw new InvalidOperationException("This operation is unavailable."),
        };
    }

    private static List<Guid> Ids(JsonElement p, string name) => p.GetProperty(name).EnumerateArray().Select(e => e.GetGuid()).ToList();

    private static List<TransferMove> Moves(JsonElement p) =>
        p.GetProperty("moves").Deserialize<List<TransferMove>>(new JsonSerializerOptions(JsonSerializerDefaults.Web)) ?? [];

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
            return new { s.Id, s.Name, s.Filename, session = ReadSession(s.Id)?.Status, game = description?.GameName, generation = description?.Generation, trainer = description?.TrainerName };
        }).ToList(),
        bank = new
        {
            boxCount = bank.BoxCount,
            entries = bank.GetAll().Select(e => new
            {
                e.Id, atlasId = identities.InBank(e.Id)?.Id, @protected = identities.InBank(e.Id) is { } known && notes.IsProtected(known.Id), e.Box, e.Slot, e.Info.Species, speciesName = SpeciesName(e.Info.Species), e.Info.Nickname,
                e.Info.Level, e.Info.Shiny, e.Info.Form, e.Info.Generation, e.Info.Format, e.Info.SourceName,
                gender = e.Info.Traits?.Female == true ? 1 : 0, e.AddedUtc,
            }).ToList(),
        },
        released = released.GetAll().Select(e => new
        {
            e.Id, atlasId = identities.InReleased(e.Id)?.Id, e.Info.Species, speciesName = SpeciesName(e.Info.Species), e.Info.Nickname,
            e.Info.Level, e.Info.Shiny, e.Info.Form, e.Info.Generation, e.Info.SourceName, gender = e.Info.Traits?.Female == true ? 1 : 0,
            releasedUtc = e.AddedUtc,
        }).OrderByDescending(e => e.releasedUtc).ToList(),
        operations = History().OrderByDescending(h => h.Operation.At).Take(50).Select(h => new
        {
            id = $"{h.Operation.Id}:{h.Index}", kind = h.Move?.Kind ?? h.Operation.Kind, h.Operation.Status, h.Operation.At,
            speciesName = h.Move is { Species: > 0 } m ? SpeciesName(m.Species) : "Pokémon",
            saveName = Saves().FirstOrDefault(s => s.Id == h.Operation.SaveId)?.Name,
            eventTitle = h.Operation.Event is { } id ? EventTitle(id) : null,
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

    /// <summary>One line per moved Pokémon; an update is a single line without one.</summary>
    private IEnumerable<(Operation Operation, MoveRecord? Move, int Index)> History() => Journal().SelectMany(o =>
        o.Items() is { Count: > 0 } moves
            ? moves.Select((m, i) => (o, (MoveRecord?)m, i))
            : [(o, (MoveRecord?)null, 0)]);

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
            pokemon = g.Where(s => s.Species is > 0).Select(s => WithIdentity(session, s.Box, s.Slot)).ToList(),
        }).ToList();
        return new { saveId, hash = sha, readOnlyReason = writer.WhyWritesAreRefused(saveId, snapshot), boxes };
    }

    /// <summary>The record's facts plus its Atlas identity, when exactly one identity matches it.</summary>
    private Dictionary<string, object?> WithIdentity(ISaveEngineSession session, int box, int slot)
    {
        var facts = JsonSerializer.SerializeToElement(Describe(session, box, slot), new JsonSerializerOptions(JsonSerializerDefaults.Web))
            .Deserialize<Dictionary<string, object?>>()!;
        var export = session.ExportSlot(box, slot);
        var matches = identities.Matching(Fingerprint.Of(export.Data, export.Format)).Take(2).ToList();
        var id = matches.Count == 1 ? matches[0].Id : (Guid?)null;
        facts["atlasId"] = id?.ToString();
        facts["protected"] = id is { } known && notes.IsProtected(known);
        return facts;
    }

    private static PKHeX.Core.PKM? Native(ISaveEngineSession session, int box, int slot) =>
        Optional(() => { var export = session.ExportSlot(box, slot); return EntityBytes.Parse(export.Data, export.Format); });

    /// <summary>
    /// Only ribbons the record actually stores. PKHeX also exposes computed ones on old formats (Gen 3's Contest and Battle
    /// Memory counts, which the games award only on transfer to Gen 6); showing those as earned would invent history.
    /// </summary>
    private static IReadOnlyList<RibbonEntry> Stored(PKHeX.Core.PKM? native, IReadOnlyList<RibbonEntry> ribbons) =>
        native is null ? ribbons : ribbons.Where(r => native.GetType().GetProperty(r.Id)?.CanWrite ?? true).ToList();

    private static string Named(IReadOnlyList<string> names, int id) => id > 0 && id < names.Count ? names[id] : "";

    private static T? Optional<T>(Func<T> read) where T : class
    {
        // Older formats have no met block or ribbons; that is shown as unknown, never guessed.
        try { return read(); } catch (Exception e) when (e is NotSupportedException or InvalidOperationException or ArgumentException) { return null; }
    }

    /// <summary>Read-only facts PKForge decodes for one record. Nothing here changes the record.</summary>
    private static object Describe(ISaveEngineSession session, int box, int slot)
    {
        var d = session.ReadEntity(box, slot);
        var strings = PKHeX.Core.GameInfo.GetStrings("en");
        var met = Optional(() => session.GetMetInfo(box, slot));
        // The native record itself, parsed by PKHeX, for facts PKForge's summary does not carry. Read only.
        var native = Native(session, box, slot);
        var awards = Stored(native, Optional(() => session.GetRibbons(box, slot)) ?? []);
        var affixed = Optional(() => session.GetAffixedRibbon(box, slot));
        static string At(IReadOnlyList<string> names, int id) => id >= 0 && id < names.Count ? names[id] : "";
        return new
        {
            d.Slot, d.Species, speciesName = d.SpeciesName, nickname = d.Nickname.Trim(), d.Level, d.Form, shiny = d.IsShiny,
            d.Gender, d.OriginalTrainer, ivs = d.IVs, evs = d.EVs,
            nature = d.Nature >= 0 && d.Nature < strings.Natures.Count ? strings.Natures[d.Nature] : "",
            ability = d.AbilityName ?? Named(strings.Ability, d.Ability),
            // Named by the national item index: Gen 3 records number items differently, and PKHeX converts them.
            item = Named(strings.Item, native?.SpriteItem ?? d.HeldItem),
            moves = new[] { d.Move1, d.Move2, d.Move3, d.Move4 }.Select((id, i) => d.MoveNames?[i] ?? Named(strings.Move, id))
                .Where(name => name.Length > 0).ToList(),
            types = (d.Types ?? []).Select(t => At(strings.Types, t)).Where(t => t.Length > 0).Distinct().ToList(),
            ball = Named(strings.balllist, d.Ball),
            originGame = met?.VersionName ?? "",
            metLocation = met?.MetLocationName ?? "",
            metLevel = met?.MetLevel ?? 0,
            metDate = met is { SupportsMetDate: true } ? met.MetDate : "",
            fatefulEncounter = met?.Fateful ?? false,
            ribbons = awards.Count(r => !r.IsMark && r.Value > 0),
            marks = awards.Count(r => r.IsMark && r.Value > 0),
            // Which ones, for icons in compact summaries: PKHeX property name and, for counted ribbons, the count.
            earned = awards.Where(r => r.Value > 0).Select(r => new { id = r.Id, isMark = r.IsMark, count = r.MaxValue > 1 ? r.Value : (int?)null }).ToList(),
            // PKHeX's own origin mark (the symbol the games show), from the record's version and flags, never from where it is now.
            originMark = native is null ? "" : PKHeX.Core.OriginMarkUtil.GetOriginMark(native) is var mark and not PKHeX.Core.OriginMark.None ? mark.ToString() : "",
            ballId = d.Ball,
            // National item index, the same numbering in every format (Gen 3 items are converted by PKHeX).
            heldItemId = native?.SpriteItem ?? 0,
            // The ribbon or mark shown as a title (Gen 8+), as a PKHeX ribbon property name.
            affixedRibbon = affixed is { Supported: true, SelectedIndex: >= 0 } a ? $"Ribbon{(PKHeX.Core.RibbonIndex)a.SelectedIndex}" : null,
        };
    }

    // ---------- Atlas notes ----------

    /// <summary>Atlas metadata for a known identity; never stored in, or derived from changes to, native data.</summary>
    public PokemonNotes PokemonNotesFor(Guid atlasId) =>
        identities.All().Any(i => i.Id == atlasId) ? notes.Get(atlasId) : throw new InvalidOperationException("Atlas does not know that Pokémon.");

    public PokemonNotes SetPokemonNotes(Guid atlasId, PokemonNotes value)
    {
        PokemonNotesFor(atlasId);
        return notes.Set(atlasId, value);
    }

    private sealed record ProfileMove(int Id, string Name, string Type, string Category, int Power, int Accuracy, int PP, string Effect);
    private sealed record ProfileRibbon(string Id, string Name, bool IsMark, bool Earned, int? Count, bool Obtainable);
    private sealed record JourneyStep(DateTimeOffset At, string Kind, string? SaveName, string? Game);

    /// <summary>
    /// Everything Atlas can show about one permanent Pokémon, wherever it is now. Read-only: the record is
    /// decoded by PKForge from its current location; the journey is only what Atlas itself observed.
    /// </summary>
    public object PokemonProfile(Guid atlasId)
    {
        var identity = identities.All().FirstOrDefault(i => i.Id == atlasId) ?? throw new InvalidOperationException("Atlas does not know that Pokémon.");
        ISaveEngineSession session;
        int box = 0, slot = 0;
        string where;
        // Where it is, so the interface offers the right action (release from the Bank or a save, or restore).
        object place;
        if (identity.Location.Kind == "gone") throw new InvalidOperationException("This Pokémon was released from Atlas for good.");
        if (identity.Location.Kind is "bank" or "released")
        {
            var store = identity.Location.Kind == "bank" ? bank : released;
            var entry = store.GetAll().FirstOrDefault(e => e.Id == identity.Location.BankId) ?? throw new InvalidOperationException("That Pokémon is not where Atlas recorded it.");
            session = engine.OpenEntitySession(store.GetData(entry.Id), entry.Info.SourceName, entry.Info.Format)
                ?? throw new InvalidOperationException("This record cannot be shown in detail.");
            where = identity.Location.Kind == "bank" ? $"Atlas Bank, box {entry.Box + 1}" : "Released (can be restored)";
            place = new { kind = identity.Location.Kind, id = entry.Id };
        }
        else
        {
            var save = Find(identity.Location.SaveId ?? "");
            session = engine.OpenSession(Current(save.Id).Bytes, save.Filename);
            var found = session.Snapshot.Slots.Where(s => s.Box >= 0 && s.Species is > 0).Where(s =>
            {
                var export = session.ExportSlot(s.Box, s.Slot);
                var print = Fingerprint.Of(export.Data, export.Format);
                return identity.Prints.Any(p => p.Matches(print));
            }).Take(2).ToList();
            // Played elsewhere, released or traded since: say so rather than show the wrong record.
            if (found.Count != 1) { session.Dispose(); throw new InvalidOperationException($"Atlas can’t find this Pokémon in {save.Name} right now."); }
            (box, slot) = (found[0].Box, found[0].Slot);
            where = $"{save.Name}, box {box + 1}";
            place = new { kind = "save", saveId = save.Id, box, slot, hash = Current(save.Id).Sha256 };
        }
        using (session)
        {
            var d = session.ReadEntity(box, slot);
            var strings = PKHeX.Core.GameInfo.GetStrings("en");
            static string At(IReadOnlyList<string> names, int id) => id >= 0 && id < names.Count ? names[id] : "";
            var info = new MonInfoService();
            var moves = new[] { d.Move1, d.Move2, d.Move3, d.Move4 }.Where(m => m > 0).Select((m, i) =>
                info.GetMove(session, m) is { } move
                    ? new ProfileMove(m, d.MoveNames?[i] ?? Named(strings.Move, m), At(strings.Types, move.Type), move.Category.ToString(), move.Power, move.Accuracy, move.PP, move.Effect)
                    : new ProfileMove(m, d.MoveNames?[i] ?? Named(strings.Move, m), "", "", 0, 0, 0, "")).ToList();
            var obtainable = Optional(() => session.GetObtainableRibbonMaxima(box, slot)) ?? new Dictionary<string, int>();
            var ribbons = Stored(Native(session, box, slot), Optional(() => session.GetRibbons(box, slot)) ?? [])
                .Select(r => new ProfileRibbon(r.Id, r.Name, r.IsMark, r.Value > 0, r.MaxValue > 1 ? r.Value : null, obtainable.ContainsKey(r.Id))).ToList();
            var saves = Saves();
            var games = new Dictionary<string, string?>();
            string? GameOf(string saveId)
            {
                if (games.TryGetValue(saveId, out var known)) return known;
                var save = saves.FirstOrDefault(x => x.Id == saveId);
                try { return games[saveId] = save is null ? null : engine.TryDescribe(Current(saveId).Bytes, save.Filename)?.GameName; }
                catch (Exception e) when (e is IOException or InvalidOperationException) { return games[saveId] = null; }
            }
            var journey = new List<JourneyStep> { new(identity.FirstSeenAt, "registered", null, null) };
            journey.AddRange(History().Where(h => h.Move?.IdentityId == atlasId && h.Operation.Status == "committed").OrderBy(h => h.Operation.At)
                .Select(h => new JourneyStep(h.Operation.At, h.Move!.Kind, saves.FirstOrDefault(x => x.Id == h.Operation.SaveId)?.Name, GameOf(h.Operation.SaveId))));
            var json = JsonSerializer.SerializeToNode(Describe(session, box, slot), new JsonSerializerOptions(JsonSerializerDefaults.Web))!.AsObject();
            var web = new JsonSerializerOptions(JsonSerializerDefaults.Web);
            json["atlasId"] = atlasId.ToString();
            json["where"] = where;
            json["place"] = JsonSerializer.SerializeToNode(place, web);
            json["stats"] = JsonSerializer.SerializeToNode(d.Stats ?? [], web);
            json["abilityEffect"] = PKForge.Domain.DexFacts.Ability(d.Ability) ?? "";
            json["moveDetails"] = JsonSerializer.SerializeToNode(moves, web);
            json["ribbonList"] = JsonSerializer.SerializeToNode(ribbons, web);
            json["journey"] = JsonSerializer.SerializeToNode(journey, web);
            json["notes"] = JsonSerializer.SerializeToNode(notes.Get(atlasId), web);
            return json;
        }
    }

    private void RequireUnprotected(Guid atlasId, string name)
    {
        if (notes.IsProtected(atlasId)) throw new InvalidOperationException($"{name} is protected in Atlas. Turn off protection to move it.");
    }

    /// <summary>Read-only facts about a banked record, decoded by PKForge.</summary>
    public object BankDetail(Guid bankId)
    {
        var entry = bank.GetAll().FirstOrDefault(e => e.Id == bankId) ?? throw new InvalidOperationException("That Pokémon is not in the Bank.");
        using var session = engine.OpenEntitySession(bank.GetData(bankId), entry.Info.SourceName, entry.Info.Format)
            ?? throw new InvalidOperationException("This record cannot be shown in detail.");
        var facts = Describe(session, 0, 0);
        var identity = identities.InBank(bankId);
        // The journey is only what Atlas itself observed.
        var journey = History().Where(h => identity is not null && h.Move?.IdentityId == identity.Id && h.Operation.Status == "committed")
            .OrderBy(h => h.Operation.At)
            .Select(h => new { h.Operation.At, h.Move!.Kind, saveName = Saves().FirstOrDefault(s => s.Id == h.Operation.SaveId)?.Name }).ToList();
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
        RequireNotPlaying(saveId);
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

    private UpdatePlan PlanUpdate(string saveId, byte[] bytes, bool restoring = false)
    {
        RequireNoConflict();
        RequireNotPlaying(saveId);
        var save = Find(saveId);
        var (current, currentSha) = Current(saveId);
        var incoming = Describe(bytes, save.Filename);
        var held = Describe(current, save.Filename);
        if (incoming.GameName != held.GameName || incoming.Generation != held.Generation ||
            incoming.TrainerName != held.TrainerName || incoming.TrainerId != held.TrainerId)
            throw new InvalidOperationException("This file is from a different game or trainer. Add it as a new save instead.");
        var sha = Hash.Of(bytes);
        if (sha == currentSha) throw new InvalidOperationException(restoring ? "The save already matches this backup." : "Atlas already has exactly this save.");
        if (Saves().Any(s => s.Id != saveId && (s.OriginalSha256 == sha || Current(s.Id).Sha256 == sha)))
            throw new InvalidOperationException("Atlas already holds this file as another save.");

        var records = Records(bytes, save.Filename);
        var elsewhere = new Dictionary<string, List<(int Box, int Species, Fingerprint Print)>>();
        foreach (var identity in identities.All())
        {
            var found = records.FirstOrDefault(r => identity.Prints.Any(p => p.Matches(r.Print)));
            if (found.Print is null) continue;
            var name = SpeciesName(found.Species);
            switch (identity.Location.Kind)
            {
                case "bank":
                    throw new InvalidOperationException($"{name} is in the Atlas Bank but also in this file. It looks like an older save, so nothing was changed.");
                case "released":
                    throw new InvalidOperationException($"You released {name} in Atlas, but it is also in this file. Restore it from Released instead; nothing was changed.");
                case "gone":
                    throw new InvalidOperationException($"You released {name} from Atlas for good, but it is also in this file, so nothing was changed.");
            }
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
        // A restore must not drop a Pokémon Atlas placed in this save after the backup was made.
        if (restoring && missing.Count > 0)
            throw new InvalidOperationException($"{string.Join(", ", missing)} came into this save after this backup was made and would be lost. Move {(missing.Count == 1 ? "it" : "them")} to the Bank first; nothing was changed.");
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

    // ---------- restoring a backup ----------

    /// <summary>A backup of this save, read through PKForge, which refuses one whose bytes no longer match its hash.</summary>
    private async Task<(BackupInfo Info, byte[] Bytes)> BackupOf(string saveId, string backupId)
    {
        Find(saveId);
        var info = (await backups.ListAsync()).FirstOrDefault(b => b.BackupId == backupId && b.DocumentId == saveId)
            ?? throw new InvalidOperationException("That backup does not belong to this save.");
        return (info, (await backups.ReadAsync(backupId)).ToArray());
    }

    /// <summary>
    /// Writes nothing. A restore follows the same checks as an update from a played file, and also
    /// refuses to drop a Pokémon Atlas put in this save after the backup.
    /// </summary>
    public async Task<object> PreviewRestoreAsync(string saveId, string backupId)
    {
        var (info, bytes) = await BackupOf(saveId, backupId);
        var plan = PlanUpdate(saveId, bytes, restoring: true);
        return new { saveId, backupId, expectedHash = plan.BeforeSha, info.CreatedUtc, info.ChangeDescription, plan.BoxedBefore, plan.BoxedAfter };
    }

    public async Task<object> RestoreBackupAsync(string saveId, string backupId, string expectedHash)
    {
        var (_, bytes) = await BackupOf(saveId, backupId);
        // A retry after a lost response finds the backup already in place.
        if (Current(saveId).Sha256 == Hash.Of(bytes)) return State();
        var plan = PlanUpdate(saveId, bytes, restoring: true);
        if (plan.BeforeSha != expectedHash) throw new InvalidOperationException("The save changed after you looked at it. Review the restore again.");
        var operation = new Operation(Guid.NewGuid().ToString("D"), "backup-restore", "prepared", saveId, -1, -1, plan.BeforeSha, plan.AfterSha,
            plan.AfterSha, null, null, -1, -1, DateTimeOffset.UtcNow);
        Record(operation);
        try
        {
            // The current copy is backed up first, so a restore can itself be undone.
            await writer.WriteScopedAsync(saveId, plan.Before, bytes, WriteScope.Everything, "Before restore");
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

    // ---------- play sessions ----------

    private sealed record Session(string Status, string BeforeSha256, DateTimeOffset StartedAt);

    private string SessionFolder(string saveId) => Path.Combine(root, "sessions", Find(saveId).Id);
    private Session? ReadSession(string saveId) => Json.Read<Session>(Path.Combine(root, "sessions", saveId, "session.json"));

    /// <summary>A running or unreturned game owns its save: nothing else may change or copy it.</summary>
    private void RequireNotPlaying(string saveId)
    {
        if (ReadSession(Find(saveId).Id) is not null)
            throw new InvalidOperationException("This save is in use by a game. Quit the game, or finish its session on the game’s page.");
    }

    /// <summary>Puts a copy of the save where the emulator will read and write it.</summary>
    public object StartSession(string saveId)
    {
        RequireNoConflict();
        RequireNotPlaying(saveId);
        var (bytes, sha) = Current(saveId);
        var folder = SessionFolder(saveId);
        Directory.CreateDirectory(folder);
        var savePath = Path.Combine(folder, "game.sav");
        AtomicFile.Write(savePath, bytes);
        Json.Write(Path.Combine(folder, "session.json"), new Session("playing", sha, DateTimeOffset.UtcNow));
        return new { folder, savePath };
    }

    /// <summary>
    /// Brings the emulator's save back through the same checks as an update from file. A save that
    /// cannot be accepted stays in the session folder, with the session open, until the user decides.
    /// </summary>
    public async Task<object> FinishSessionAsync(string saveId)
    {
        var session = ReadSession(Find(saveId).Id) ?? throw new InvalidOperationException("This save has no open game session.");
        var folder = SessionFolder(saveId);
        var marker = Path.Combine(folder, "session.json");
        var savePath = Path.Combine(folder, "game.sav");
        var played = File.Exists(savePath) ? File.ReadAllBytes(savePath) : null;
        var current = Current(saveId).Sha256;
        if (played is null || Hash.Of(played) == session.BeforeSha256 || Hash.Of(played) == current)
        {
            File.Delete(marker);
            return new { outcome = "unchanged", missing = Array.Empty<string>(), message = (string?)null, state = State() };
        }
        try
        {
            if (current != session.BeforeSha256) throw new InvalidOperationException("Atlas’s copy changed while the game was open.");
            File.Delete(marker); // the lock lifts only for this update
            var missing = PlanUpdate(saveId, played).Missing;
            await UpdateSaveAsync(saveId, played, current);
            return new { outcome = "updated", missing = missing.ToArray(), message = (string?)null, state = State() };
        }
        catch (Exception error) when (error is InvalidOperationException or IOException)
        {
            Json.Write(marker, session with { Status = "refused" });
            return new { outcome = "refused", missing = Array.Empty<string>(), message = (string?)error.Message, state = State() };
        }
    }

    /// <summary>Closes a session without taking its save. The played file is kept, never deleted.</summary>
    public object DiscardSession(string saveId)
    {
        _ = ReadSession(Find(saveId).Id) ?? throw new InvalidOperationException("This save has no open game session.");
        var folder = SessionFolder(saveId);
        var savePath = Path.Combine(folder, "game.sav");
        if (File.Exists(savePath))
        {
            var kept = Path.Combine(root, "sessions", "kept");
            Directory.CreateDirectory(kept);
            File.Move(savePath, Path.Combine(kept, $"{saveId}-{DateTimeOffset.UtcNow:yyyyMMdd-HHmmss-fff}.sav"));
        }
        File.Delete(Path.Combine(folder, "session.json"));
        return State();
    }

    // ---------- planning ----------

    private void RequireNoConflict()
    {
        if (Journal().Any(o => o.Status == "conflict"))
            throw new InvalidOperationException("An earlier operation was interrupted in a way Atlas cannot resolve. Transfers are paused.");
    }

    private (int Box, int Slot) BankPlace(TransferMove move, HashSet<(int, int)> used)
    {
        if (move.BankBox >= 0 || move.BankSlot >= 0)
        {
            if (move.BankBox < 0 || move.BankBox >= bank.BoxCount || move.BankSlot is < 0 or >= Slots)
                throw new InvalidOperationException("That Bank slot does not exist.");
            if (bank.LockedBoxes.Contains(move.BankBox)) throw new InvalidOperationException("That Bank box is locked.");
            return used.Add((move.BankBox, move.BankSlot)) ? (move.BankBox, move.BankSlot)
                : throw new InvalidOperationException("That Bank slot is occupied.");
        }
        for (var box = 0; box < bank.BoxCount; box++)
            for (var slot = 0; slot < Slots; slot++)
                if (!bank.LockedBoxes.Contains(box) && used.Add((box, slot))) return (box, slot);
        throw new InvalidOperationException("The Bank is full.");
    }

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
        if (location.Kind == "released")
            throw new InvalidOperationException("You released this Pokémon in Atlas. Restore it from Released instead of storing another copy.");
        if (location.Kind == "gone")
            throw new InvalidOperationException("You released this Pokémon from Atlas for good, so this copy was not stored.");
        if (location.SaveId != saveId)
            throw new InvalidOperationException($"Atlas recorded this Pokémon in “{Saves().FirstOrDefault(s => s.Id == location.SaveId)?.Name}”. This copy was not stored, to avoid owning it twice.");
        return (matches[0].Id, true);
    }

    /// <summary>The outcome planned for one requested move; <see cref="Refusal"/> means it will not happen.</summary>
    private sealed class Planned(TransferMove move)
    {
        public TransferMove Move { get; } = move;
        public string? Refusal { get; set; }
        public int Species { get; set; }
        public string Nickname { get; set; } = "";
        public bool Returning { get; set; }
        public TransferPreview? Preview { get; set; }
        public MoveRecord? Record { get; set; }
        public byte[] Data { get; set; } = [];
        public BankEntryInfo? Info { get; set; }
    }

    private sealed record Batch(ISaveEngineSession Session, SaveSnapshot Before, string BeforeSha, byte[] Candidate, List<Planned> Items) : IDisposable
    {
        public void Dispose() => Session.Dispose();
    }

    /// <summary>
    /// Applies the moves to an in-memory session: every deposit first (so their slots free up),
    /// then withdrawals. A refused move is left out; the others still proceed.
    /// </summary>
    private Batch Plan(string saveId, string expectedHash, IReadOnlyList<TransferMove> moves)
    {
        RequireNoConflict();
        RequireNotPlaying(saveId);
        if (moves.Count is 0 or > 200) throw new InvalidOperationException("Choose between 1 and 200 moves.");
        var session = Open(saveId, expectedHash, out var bytes);
        try
        {
            var before = session.Snapshot;
            if (writer.WhyWritesAreRefused(saveId, before) is { } refusal) throw new InvalidOperationException(refusal);
            var items = moves.Select(m => new Planned(m)).ToList();
            var bankSlots = bank.GetAll().Select(e => (e.Box, e.Slot)).ToHashSet();
            var leaving = new HashSet<(int, int)>();
            var arriving = new List<Fingerprint>();

            // A release leaves the save like a deposit, but goes to Released instead of the Bank.
            foreach (var item in items.Where(i => i.Move.Kind is "deposit" or "release"))
            {
                var m = item.Move;
                try
                {
                    RequireBoxSlot(session, m.Box, m.Slot);
                    if (session.ReadEntity(m.Box, m.Slot).IsEmpty || leaving.Contains((m.Box, m.Slot)))
                        throw new InvalidOperationException("That slot is empty.");
                    var export = session.ExportSlot(m.Box, m.Slot);
                    var info = engine.TryDescribeEntity(export.Data, Find(saveId).Name, export.Format)
                        ?? throw new InvalidOperationException("PKForge cannot describe this record, so it stays where it is.");
                    info = info with { Format = export.Format ?? info.Format };
                    (item.Species, item.Nickname) = (info.Species, info.Nickname.Trim());
                    var print = Fingerprint.Of(export.Data, info.Format);
                    if (arriving.Any(p => p.Matches(print)))
                        throw new InvalidOperationException("A copy of this Pokémon is already part of these moves.");
                    var (identityId, returning) = Recognise(print, saveId);
                    RequireUnprotected(identityId, item.Nickname.Length > 0 ? item.Nickname : SpeciesName(item.Species));
                    var (bankBox, bankSlot) = m.Kind == "release" ? (-1, -1) : BankPlace(m, bankSlots);
                    leaving.Add((m.Box, m.Slot));
                    arriving.Add(print);
                    (item.Returning, item.Data, item.Info) = (returning, export.Data, info);
                    item.Record = new MoveRecord(m.Kind, m.Box, m.Slot, null, bankBox, bankSlot, Hash.Of(export.Data), info.Format, info.Species, identityId, print);
                }
                catch (InvalidOperationException error) { item.Refusal = error.Message; }
            }
            // PKForge's release order keeps list-packed (Gen 1-2) boxes correct.
            SlotReleases.ReleaseAll(session, leaving.ToList());

            var taken = new HashSet<Guid>();
            foreach (var item in items.Where(i => i.Move.Kind is not ("deposit" or "release")))
            {
                var m = item.Move;
                try
                {
                    if (m.Kind != "withdraw") throw new InvalidOperationException("Unknown move.");
                    var entry = bank.GetAll().FirstOrDefault(e => e.Id == m.BankId) ?? throw new InvalidOperationException("That Pokémon is not in the Bank.");
                    (item.Species, item.Nickname) = (entry.Info.Species, entry.Info.Nickname.Trim());
                    if (!taken.Add(entry.Id)) throw new InvalidOperationException("That Pokémon is already part of these moves.");
                    var data = bank.GetData(entry.Id);
                    var identity = identities.InBank(entry.Id) ?? throw new InvalidOperationException("Atlas has no identity for this record, so it stays in the Bank.");
                    RequireUnprotected(identity.Id, item.Nickname.Length > 0 ? item.Nickname : SpeciesName(item.Species));
                    RequireBoxSlot(session, m.Box, m.Slot);
                    if (!session.ReadEntity(m.Box, m.Slot).IsEmpty) throw new InvalidOperationException("That slot is occupied.");
                    var name = item.Nickname.Length > 0 ? item.Nickname : SpeciesName(item.Species);
                    using (var scratch = engine.OpenSession(session.Serialize().ToArray(), Find(saveId).Filename))
                        item.Preview = previews.Preview(scratch, m.Box, m.Slot, data, entry.Info.Format)
                            ?? throw new InvalidOperationException(TransferCompatibility.ExplainRefusal(data, name, before.Format, before.Generation, Find(saveId).Name, entry.Info.Format)
                                ?? $"{name} can't go to that game.");
                    // A save that already holds this Pokémon must not receive a second one.
                    foreach (var other in session.Snapshot.Slots.Where(s => s.Box >= 0 && s.Species is > 0))
                    {
                        var present = session.ExportSlot(other.Box, other.Slot);
                        var print = Fingerprint.Of(present.Data, present.Format);
                        if (identity.Prints.Any(p => p.Matches(print)))
                            throw new InvalidOperationException($"{name} already appears to be in this save (box {other.Box + 1}, slot {other.Slot + 1}).");
                    }
                    if (!BankTransfers.TryImport(session, m.Box, m.Slot, data, out var rejected, entry.Info.Format))
                        throw new InvalidOperationException(rejected ?? $"{name} can't go to that game.");
                    var landed = session.ExportSlot(m.Box, m.Slot);
                    item.Data = data;
                    item.Record = new MoveRecord("withdraw", m.Box, m.Slot, entry.Id, entry.Box, entry.Slot, Hash.Of(data), entry.Info.Format,
                        entry.Info.Species, identity.Id, Fingerprint.Of(landed.Data, landed.Format));
                }
                catch (InvalidOperationException error) { item.Refusal = error.Message; }
            }
            var candidate = session.Serialize().ToArray();
            RequireWritten(saveId, before, bytes, candidate, items);
            return new Batch(session, before, Hash.Of(bytes), candidate, items);
        }
        catch
        {
            session.Dispose();
            throw;
        }
    }

    /// <summary>
    /// Reopens the bytes about to be written and counts the boxed Pokémon. A move the file does not
    /// actually carry would leave one Pokémon in two places, or in none. PKHeX does this for Gen 1:
    /// emptying the current box is not written until the player has changed boxes once in game.
    /// </summary>
    private void RequireWritten(string saveId, SaveSnapshot before, byte[] original, byte[] candidate, List<Planned> items)
    {
        var filename = Find(saveId).Filename;
        int Boxed(byte[] bytes) => Records(bytes, filename).Count(r => r.Box >= 0);
        var change = items.Sum(i => i.Record?.Kind switch { null => 0, "withdraw" => 1, _ => -1 });
        if (Boxed(candidate) == Boxed(original) + change) return;
        throw new InvalidOperationException("Atlas couldn’t write this move into the save correctly, so nothing was changed." +
            (before.Generation == 1 ? " In Red, Blue and Yellow, change boxes once at a PC, save the game, then use Update from file." : ""));
    }

    private object Review(Planned item) => new
    {
        move = item.Move, speciesName = item.Species > 0 ? SpeciesName(item.Species) : "Pokémon", nickname = item.Nickname,
        refusal = item.Refusal, returning = item.Returning,
        changes = item.Preview?.Changes ?? [], warnings = item.Preview?.Warnings ?? [], backwards = item.Preview?.Backwards ?? false,
        legality = item.Preview?.Legality.ToString(),
    };

    public object PreviewBatch(string saveId, string expectedHash, IReadOnlyList<TransferMove> moves)
    {
        using var batch = Plan(saveId, expectedHash, moves); // never committed: nothing is written
        return new { operationId = Guid.NewGuid().ToString("D"), saveId, expectedHash, items = batch.Items.Select(Review).ToList() };
    }

    // ---------- committing ----------

    private List<Operation> Journal() => Directory.GetFiles(Path.Combine(root, "journal"), "*.json")
        .Select(path => Json.Read<Operation>(path)!).ToList();

    private void Record(Operation operation) => Json.Write(Path.Combine(root, "journal", operation.Id + ".json"), operation);

    /// <summary>True when this exact request already committed, so a retry repeats nothing.</summary>
    private bool AlreadyCommitted(string operationId, string saveId, string expectedHash, IReadOnlyList<TransferMove> moves)
    {
        if (!Guid.TryParse(operationId, out _)) throw new InvalidOperationException("A reviewed operation ID is required.");
        var previous = Journal().FirstOrDefault(o => o.Id == operationId);
        if (previous is null) return false;
        var done = previous.Items();
        bool Same(TransferMove m) => done.Any(r => r.Kind == m.Kind && r.Box == m.Box && r.Slot == m.Slot &&
            (m.Kind != "withdraw" || r.BankId == m.BankId) &&
            (m.Kind is not ("deposit" or "release") || m.BankBox < 0 || (r.BankBox == m.BankBox && r.BankSlot == m.BankSlot)));
        if (previous.SaveId != saveId || previous.BeforeSha256 != expectedHash || done.Count != moves.Count || !moves.All(Same))
            throw new InvalidOperationException("This operation ID belongs to a different request. Review again.");
        return previous.Status == "committed" ? true : throw new InvalidOperationException("This operation did not commit. Review again.");
    }

    private void KeepNative(byte[] data)
    {
        var path = Path.Combine(root, "native", Hash.Of(data) + ".bin");
        if (!File.Exists(path)) AtomicFile.Write(path, data);
    }

    /// <summary>All accepted moves as one operation: one journal, one save write, one backup.</summary>
    public async Task<object> ApplyBatchAsync(string operationId, string saveId, string expectedHash, IReadOnlyList<TransferMove> moves)
    {
        if (AlreadyCommitted(operationId, saveId, expectedHash, moves)) return State();
        using var batch = Plan(saveId, expectedHash, moves);
        if (batch.Items.FirstOrDefault(i => i.Refusal is not null) is { } refused)
            throw new InvalidOperationException(refused.Refusal);
        foreach (var item in batch.Items) KeepNative(item.Data);
        var records = batch.Items.Select(i => i.Record!).ToList();
        var operation = new Operation(operationId, "batch", "prepared", saveId, -1, -1, batch.BeforeSha, Hash.Of(batch.Candidate),
            "", null, null, -1, -1, DateTimeOffset.UtcNow, Moves: records);
        Record(operation);

        var deposits = batch.Items.Where(i => i.Record!.Kind == "deposit").ToList();
        var releases = batch.Items.Where(i => i.Record!.Kind == "release").ToList();
        var withdrawn = records.Where(r => r.Kind == "withdraw").Select(r => r.BankId!.Value).ToList();
        var scope = WriteScope.Only(records.Select(r => new SlotRef(r.Box, r.Slot)).ToArray());
        IReadOnlyList<BankEntry> added = [], set = [];
        // PKForge's move order: deliver to the destinations, then release the sources, undoing on failure.
        var outcome = await BankTransfers.MoveAsync(records.Count, "their destinations",
            async () =>
            {
                added = bank.AddMany(deposits.Select(d => new BankDeposit(d.Data, d.Info!, d.Record!.BankBox, d.Record.BankSlot)).ToList());
                try { set = released.AddMany(releases.Select(d => new BankDeposit(d.Data, d.Info!)).ToList()); }
                catch { bank.RemoveMany(added.Select(e => e.Id).ToList()); throw; }
                try { await writer.WriteScopedAsync(saveId, batch.Before, batch.Candidate, scope, releases.Count > 0 ? "Before release" : "Before transfer"); }
                catch
                {
                    bank.RemoveMany(added.Select(e => e.Id).ToList());
                    released.RemoveMany(set.Select(e => e.Id).ToList());
                    throw;
                }
                return null;
            },
            () =>
            {
                bank.RemoveMany(withdrawn);
                return Task.FromResult<string?>(null);
            },
            async () =>
            {
                await access.WriteAtomicallyAsync(saveId, batch.Before.OriginalBytes);
                bank.RemoveMany(added.Select(e => e.Id).ToList());
                released.RemoveMany(set.Select(e => e.Id).ToList());
                return null;
            });
        if (!outcome.Success)
        {
            Record(operation with { Status = outcome.Duplicated ? "conflict" : "aborted" });
            throw new InvalidOperationException(outcome.Message);
        }
        int next = 0, nextReleased = 0;
        records = records.Select(r => r.Kind switch
        {
            "deposit" => r with { BankId = added[next++].Id },
            "release" => r with { BankId = set[nextReleased++].Id },
            _ => r,
        }).ToList();
        // Identity is applied before the journal closes, so recovery can repeat it.
        Remember(saveId, records);
        Record(operation with { Status = "committed", Moves = records });
        batch.Session.CommitHistory(); // PKForge's rule: history is recorded only once the save is written.
        return State();
    }

    private void Remember(string saveId, IEnumerable<MoveRecord> records)
    {
        foreach (var r in records)
            if (r.Print is { } print)
                identities.Apply(r.IdentityId, print, r.Kind switch
                {
                    "deposit" or "restore" => Location.Bank(r.BankId!.Value),
                    "release" => Location.Released(r.BankId!.Value),
                    "purge" => Location.Gone(),
                    _ => Location.Save(saveId),
                });
    }

    // Single moves are batches of one.
    private TransferMove Withdrawal(Guid bankId, int box, int slot) => new("withdraw", box, slot, bankId);

    private object PreviewOne(string saveId, string expectedHash, TransferMove move, Guid? bankId)
    {
        using var batch = Plan(saveId, expectedHash, [move]);
        var item = batch.Items[0];
        if (item.Refusal is not null) throw new InvalidOperationException(item.Refusal);
        return new
        {
            operationId = Guid.NewGuid().ToString("D"), saveId, box = move.Box, slot = move.Slot, expectedHash, bankId,
            speciesName = SpeciesName(item.Species), nickname = item.Nickname, returning = item.Returning,
            changes = item.Preview?.Changes, warnings = item.Preview?.Warnings, backwards = item.Preview?.Backwards ?? false,
        };
    }

    public object PreviewDeposit(string saveId, int box, int slot, string expectedHash) =>
        PreviewOne(saveId, expectedHash, new TransferMove("deposit", box, slot), null);

    public object PreviewWithdraw(Guid bankId, string saveId, int box, int slot, string expectedHash) =>
        PreviewOne(saveId, expectedHash, Withdrawal(bankId, box, slot), bankId);

    public Task<object> DepositAsync(string operationId, string saveId, int box, int slot, string expectedHash) =>
        ApplyBatchAsync(operationId, saveId, expectedHash, [new TransferMove("deposit", box, slot)]);

    public Task<object> WithdrawAsync(string operationId, Guid bankId, string saveId, int box, int slot, string expectedHash) =>
        ApplyBatchAsync(operationId, saveId, expectedHash, [Withdrawal(bankId, box, slot)]);

    // ---------- releasing ----------

    private object StoreOperation(string operationId, string kind, IReadOnlyList<Guid> ids, FileBankService from, FileBankService? to,
        Func<Guid, Identity?> owner, Func<Guid, Location> where, string verb)
    {
        if (!Guid.TryParse(operationId, out _)) throw new InvalidOperationException("A reviewed operation ID is required.");
        if (Journal().FirstOrDefault(o => o.Id == operationId) is { } previous)
            return previous.Status == "committed" && previous.Kind == kind ? State() : throw new InvalidOperationException("This operation did not commit. Review again.");
        RequireNoConflict();
        if (ids.Count is 0 or > 200 || ids.Distinct().Count() != ids.Count) throw new InvalidOperationException("Choose between 1 and 200 different Pokémon.");
        var records = new List<MoveRecord>();
        var moving = new List<(BankEntry Entry, byte[] Data)>();
        foreach (var id in ids)
        {
            var entry = from.GetAll().FirstOrDefault(e => e.Id == id) ?? throw new InvalidOperationException("That Pokémon is not there any more. Reload and try again.");
            var identity = owner(id) ?? throw new InvalidOperationException("Atlas has no identity for this record, so it stays where it is.");
            RequireUnprotected(identity.Id, entry.Info.Nickname.Trim().Length > 0 ? entry.Info.Nickname.Trim() : SpeciesName(entry.Info.Species));
            var data = from.GetData(id);
            KeepNative(data);
            records.Add(new MoveRecord(kind, -1, -1, id, entry.Box, entry.Slot, Hash.Of(data), entry.Info.Format, entry.Info.Species, identity.Id, Fingerprint.Of(data, entry.Info.Format)));
            moving.Add((entry, data));
        }
        var operation = new Operation(operationId, kind, "prepared", "", -1, -1, "", "", "", null, null, -1, -1, DateTimeOffset.UtcNow, Moves: records);
        Record(operation);
        // Copy first, then remove: an interruption can leave a Pokémon in both places (resolved by recovery), never in neither.
        var placed = to?.AddMany(moving.Select(m => new BankDeposit(m.Data, m.Entry.Info)).ToList()) ?? [];
        from.RemoveMany(ids);
        var done = records.Select((r, i) => to is null ? r : r with { BankId = placed[i].Id }).ToList();
        foreach (var r in done) identities.Apply(r.IdentityId, r.Print!, to is null ? Location.Gone() : where(r.BankId!.Value));
        Record(operation with { Status = "committed", Moves = done });
        return State();
    }

    /// <summary>Bank to Released. Recoverable until Released is emptied.</summary>
    public object ReleaseFromBank(string operationId, IReadOnlyList<Guid> bankIds) =>
        StoreOperation(operationId, "bank-release", bankIds, bank, released, id => identities.InBank(id), Location.Released, "released");

    /// <summary>Released back to the Bank, in the first free slots.</summary>
    public object RestoreReleased(string operationId, IReadOnlyList<Guid> releasedIds) =>
        StoreOperation(operationId, "restore", releasedIds, released, bank, id => identities.InReleased(id), Location.Bank, "restored");

    /// <summary>Removes released Pokémon from Atlas for good. The native bytes stay in Atlas's native archive, as for every move.</summary>
    public object PurgeReleased(string operationId, IReadOnlyList<Guid> releasedIds) =>
        StoreOperation(operationId, "purge", releasedIds, released, null, id => identities.InReleased(id), _ => Location.Gone(), "emptied");

    /// <summary>
    /// An interrupted move between the Bank and Released: copied but not yet removed finishes forward;
    /// not yet copied changes nothing. A purge that was journaled finishes.
    /// </summary>
    private void RecoverStoreMove(Operation operation)
    {
        var (from, to) = operation.Kind switch { "bank-release" => (bank, released), "restore" => (released, bank), _ => (released, (FileBankService?)null) };
        var records = operation.Items().ToList();
        if (to is not null)
        {
            var copies = records.Select(r => to.GetAll().FirstOrDefault(e => Hash.Of(to.GetData(e.Id)) == r.PokemonSha256)).ToList();
            if (copies.Any(c => c is null))
            {
                // Not every copy landed: undo the ones that did, leave the originals.
                to.RemoveMany(copies.Where(c => c is not null).Select(c => c!.Id).ToList());
                foreach (var r in records.Where(r => from.GetAll().Any(e => e.Id == r.BankId)))
                    identities.Apply(r.IdentityId, r.Print!, operation.Kind == "restore" ? Location.Released(r.BankId!.Value) : Location.Bank(r.BankId!.Value));
                Record(operation with { Status = "aborted" });
                return;
            }
            records = records.Select((r, i) => r with { BankId = copies[i]!.Id }).ToList();
        }
        from.RemoveMany(operation.Items().Where(r => from.GetAll().Any(e => e.Id == r.BankId)).Select(r => r.BankId!.Value).ToList());
        foreach (var r in records)
            identities.Apply(r.IdentityId, r.Print!, to is null ? Location.Gone() : operation.Kind == "restore" ? Location.Bank(r.BankId!.Value) : Location.Released(r.BankId!.Value));
        Record(operation with { Status = "committed", Moves = records });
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
            if (operation.Kind is "bank-release" or "restore" or "purge") { RecoverStoreMove(operation); continue; }
            var sha = Current(operation.SaveId).Sha256;
            var written = sha == operation.AfterSha256;
            if (!written && sha != operation.BeforeSha256) { Record(operation with { Status = "conflict" }); continue; }
            if (operation.Kind == "event") { Record(operation with { Status = written ? "committed" : "aborted" }); continue; }
            if (operation.Kind is "update" or "backup-restore")
            {
                if (written) Observe(operation.SaveId);
                Record(operation with { Status = written ? "committed" : "aborted" });
                continue;
            }
            FileBankService StoreOf(MoveRecord r) => r.Kind == "release" ? released : bank;
            var found = operation.Items().Select(r => (Move: r, Entry: StoreOf(r).GetAll().FirstOrDefault(e =>
                (r.BankId is { } id ? e.Id == id : r.Kind == "release" ? Hash.Of(StoreOf(r).GetData(e.Id)) == r.PokemonSha256 : e.Box == r.BankBox && e.Slot == r.BankSlot)
                && Hash.Of(StoreOf(r).GetData(e.Id)) == r.PokemonSha256))).ToList();
            // Decide before changing anything: a record that should still be in the Bank or Released must be there.
            if (found.Any(f => f.Entry is null && (f.Move.Kind is "deposit" or "release") == written))
            {
                Record(operation with { Status = "conflict" });
                continue;
            }
            // Written: withdrawn records leave the Bank. Not written: deposited and released ones leave their store.
            bank.RemoveMany(found.Where(f => f.Entry is not null && f.Move.Kind != "release" && (f.Move.Kind == "withdraw") == written).Select(f => f.Entry!.Id).ToList());
            released.RemoveMany(found.Where(f => f.Entry is not null && f.Move.Kind == "release" && !written).Select(f => f.Entry!.Id).ToList());
            var records = found.Select(f => f.Move with { BankId = f.Move.BankId ?? f.Entry?.Id }).ToList();
            if (written) Remember(operation.SaveId, records.Where(r => r.Kind == "withdraw" || r.BankId is not null));
            Record(operation with { Status = written ? "committed" : "aborted", Moves = records });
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
