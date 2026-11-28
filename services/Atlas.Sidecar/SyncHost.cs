using System.Text.Json;

namespace Atlas.Sidecar;

/// <summary>
/// One snapshot as the remote store describes it. <see cref="Writer"/> is the main device at that point;
/// <see cref="Kept"/> marks a version the user set aside in a conflict, never the newest again.
/// <see cref="Collection"/> is shared by every version descended from one first upload.
/// </summary>
public sealed record RemoteSnapshot(
    string Id, List<string> Parents, string Content, string Writer, string WriterName, DateTimeOffset CreatedAt, bool Kept = false, string Collection = "");

/// <summary>What this device last agreed on with the remote store.</summary>
public sealed record SyncState(
    string DeviceId, string DeviceName, bool Enabled = false, string? BaseId = null, string? BaseContent = null,
    DateTimeOffset? BaseCreatedAt = null, string? Writer = null, string? WriterName = null, DateTimeOffset? LastSyncedAt = null,
    string? Collection = null);

/// <summary>
/// What the caller must do next. <c>upload</c>: export, upload as a child of <see cref="Parents"/> with
/// <see cref="Writer"/>, mark <see cref="Keep"/> as kept, report with sync_synced. <c>download</c>: fetch
/// <see cref="Target"/> and sync_apply it. <c>conflict</c>: ask the user. Nothing else may be assumed.
/// </summary>
public sealed record SyncPlan(
    string Action, string Content, RemoteSnapshot? Target = null, List<string>? Parents = null, List<string>? Keep = null,
    string? Writer = null, string? WriterName = null, string? Reason = null, List<RemoteSnapshot>? Heads = null, string? Collection = null)
{
    public List<string> Parents { get; init; } = Parents ?? [];
    public List<string> Keep { get; init; } = Keep ?? [];
    public List<RemoteSnapshot> Heads { get; init; } = Heads ?? [];
}

/// <summary>
/// Whole-collection sync decisions and application (docs/SYNC.md). The host never talks to a network:
/// the caller lists, uploads and downloads snapshot files.
/// </summary>
public sealed partial class AtlasHost
{
    /// <summary>Operations that change the collection. Only the main device may run them while sync is on.</summary>
    private static readonly HashSet<string> Changing =
    [
        "import_save", "apply_batch", "update_save", "session_start", "release_bank", "restore_released",
        "purge_released", "set_pokemon_notes",
    ];

    private const int KeptBackups = 10;

    private string SyncFolder => Path.Combine(root, "sync");
    private string Pending => Path.Combine(SyncFolder, "applying.atlas.zip");

    private SyncState ReadSyncState()
    {
        var path = Path.Combine(SyncFolder, "state.json");
        if (Json.Read<SyncState>(path) is { } state) return state;
        state = new SyncState(Guid.NewGuid().ToString("N"), "This device");
        Store(state);
        return state;
    }

    private void Store(SyncState state)
    {
        Directory.CreateDirectory(SyncFolder);
        Json.Write(Path.Combine(SyncFolder, "state.json"), state);
    }

    private static bool IsFollower(SyncState state) => state.Enabled && state.Writer is not null && state.Writer != state.DeviceId;

    private void RequireMainDevice(string method)
    {
        if (!Changing.Contains(method) || !File.Exists(Path.Combine(SyncFolder, "state.json"))) return;
        var state = ReadSyncState();
        if (IsFollower(state))
            throw new InvalidOperationException(
                $"“{state.WriterName}” is the main device for this synced collection, so this device is read-only. " +
                "To change it here, sync and choose “Make this the main device” in Settings → Sync.");
    }

    /// <summary>An empty collection can be replaced by Drive's without asking.</summary>
    private bool IsEmptyCollection() =>
        Saves().Count == 0 && bank.GetAll().Count == 0 && released.GetAll().Count == 0 && identities.All().Count == 0;

    private SortedDictionary<string, byte[]> SyncableCollection()
    {
        if (Journal().Any(o => o.Status is not ("committed" or "aborted")))
            throw new InvalidOperationException("An earlier operation was interrupted. Sync is paused until it is resolved.");
        if (Saves().Any(s => ReadSession(s.Id) is not null))
            throw new InvalidOperationException("A game session is open. Finish it before syncing.");
        return SyncBundle.Collect(root);
    }

    public object SyncStatus()
    {
        var state = ReadSyncState();
        // Hashing the collection is needed only to say whether something is waiting to go up.
        var waiting = state.Enabled && SyncBundle.ContentHash(SyncBundle.Collect(root)) != state.BaseContent;
        return new
        {
            connected = state.Enabled,
            state.DeviceName,
            readOnly = IsFollower(state),
            mainDevice = state.Enabled && state.Writer == state.DeviceId,
            mainDeviceName = state.Enabled ? state.WriterName : null,
            localChanges = waiting,
            state.LastSyncedAt,
        };
    }

    public object SyncEnable(string deviceName)
    {
        deviceName = deviceName.Trim();
        // Remote stores limit property sizes in bytes.
        if (deviceName.Length is 0 or > 30 || System.Text.Encoding.UTF8.GetByteCount(deviceName) > 120 || deviceName.Any(char.IsControl))
            throw new InvalidOperationException("Name this device using 1 to 30 characters.");
        Store(ReadSyncState() with { Enabled = true, DeviceName = deviceName });
        return SyncStatus();
    }

    /// <summary>The device is writable again. What it last agreed on is kept, so later changes meet Drive as a conflict.</summary>
    public object SyncDisable()
    {
        Store(ReadSyncState() with { Enabled = false });
        return SyncStatus();
    }

    private SyncState Agreed(RemoteSnapshot snapshot, string content)
    {
        var state = ReadSyncState() with
        {
            BaseId = snapshot.Id, BaseContent = content, BaseCreatedAt = snapshot.CreatedAt,
            Writer = snapshot.Writer, WriterName = snapshot.WriterName, LastSyncedAt = DateTimeOffset.UtcNow,
            Collection = snapshot.Collection,
        };
        Store(state);
        return state;
    }

    private static List<RemoteSnapshot> HeadsOf(IReadOnlyList<RemoteSnapshot> snapshots)
    {
        var replaced = snapshots.SelectMany(s => s.Parents).ToHashSet();
        // A version set aside stays excluded after the one that replaced it is pruned.
        return snapshots.Where(s => !s.Kept && !replaced.Contains(s.Id)).OrderByDescending(s => s.CreatedAt).ToList();
    }

    /// <param name="claim">Make this the main device, once up to date.</param>
    /// <param name="resolve">The user's answer to a conflict: <c>local</c>, or the id of the Drive version to use.</param>
    public SyncPlan PlanSync(IReadOnlyList<RemoteSnapshot> snapshots, bool claim = false, string? resolve = null)
    {
        var state = ReadSyncState();
        if (!state.Enabled) throw new InvalidOperationException("Sync is not connected.");
        if (snapshots.Select(s => s.Id).Distinct().Count() != snapshots.Count)
            throw new InvalidOperationException("Drive lists the same version twice. Nothing was changed.");
        var content = SyncBundle.ContentHash(SyncableCollection());
        var heads = HeadsOf(snapshots);

        SyncPlan Upload(IEnumerable<string> parents, string writer, string writerName, IEnumerable<string>? keep = null) =>
            new("upload", content, Parents: parents.ToList(), Keep: keep?.ToList(), Writer: writer, WriterName: writerName,
                Collection: heads.FirstOrDefault()?.Collection ?? state.Collection ?? Guid.NewGuid().ToString("N"));
        SyncPlan Mine(IEnumerable<string> parents, IEnumerable<string>? keep = null) =>
            Upload(parents, state.DeviceId, state.DeviceName, keep);

        var plan = Decide();
        if (resolve is null) return plan;
        if (plan.Action != "conflict") throw new InvalidOperationException("There is no longer a conflict. Sync again.");
        var ids = heads.Select(h => h.Id).ToList();
        if (resolve == "local") return Mine(ids, ids);
        var chosen = heads.FirstOrDefault(h => h.Id == resolve)
            ?? throw new InvalidOperationException("That version changed. Sync again and choose again.");
        // With two newest versions, the caller then records the choice as a new version replacing both.
        return new SyncPlan("download", content, chosen, ids.Count > 1 ? ids : null, ids.Where(i => i != chosen.Id).ToList(),
            chosen.Writer, chosen.WriterName, Collection: chosen.Collection);

        SyncPlan Decide()
        {
            SyncPlan Conflict(string reason) => new("conflict", content, Reason: reason, Heads: heads);
            var changed = state.BaseContent is null ? !IsEmptyCollection() : content != state.BaseContent;

            if (snapshots.Count == 0)
                return state.BaseId is null ? Mine([]) : Conflict("Drive no longer holds any Atlas version.");
            if (heads.Count != 1) return Conflict("Two devices uploaded different versions.");

            var head = heads[0];
            var claiming = claim && head.Writer != state.DeviceId;
            if (head.Content == content)
            {
                // Equal collections agree, whatever happened before (including an upload that was not recorded).
                Agreed(head, content);
                return claiming ? Mine([head.Id]) : new SyncPlan("upToDate", content);
            }
            if (state.BaseId is null)
                return IsEmptyCollection()
                    ? new SyncPlan("download", content, head)
                    : Conflict("This device and Drive each already hold a collection.");
            // Another Google account, or a Drive that was emptied and filled again: never followed silently.
            if (head.Collection != state.Collection) return Conflict("Drive holds a different collection from the one this device synced.");
            if (head.Id == state.BaseId)
            {
                if (!changed) return claiming ? Mine([head.Id]) : new SyncPlan("upToDate", content);
                return state.Writer == state.DeviceId
                    ? Mine([head.Id])
                    : Conflict("This device changed while another device is the main one.");
            }
            if (head.CreatedAt < state.BaseCreatedAt)
                return Conflict("Drive's newest version is older than the one this device last synced.");
            return changed ? Conflict("This device and Drive both changed.") : new SyncPlan("download", content, head);
        }
    }

    /// <summary>Writes the current collection to <paramref name="path"/> for upload.</summary>
    public object ExportSync(string path)
    {
        var files = SyncableCollection();
        SyncBundle.Validate(files, engine);
        SyncBundle.Write(path, files);
        return new { content = SyncBundle.ContentHash(files) };
    }

    /// <summary>The caller uploaded a snapshot of this device's collection and Drive confirmed it.</summary>
    public object SyncUploaded(RemoteSnapshot snapshot)
    {
        // Changes made since the export stay "local changes" and go up next time.
        Agreed(snapshot, snapshot.Content);
        return SyncStatus();
    }

    /// <summary>
    /// Replaces this device's collection with a downloaded snapshot: validated, only if nothing changed here
    /// since the decision, backed up first, and finished on the next start if interrupted.
    /// </summary>
    public object ApplySync(string path, RemoteSnapshot snapshot, string expectedContent, bool conflict)
    {
        if (!ReadSyncState().Enabled) throw new InvalidOperationException("Sync is not connected.");
        var current = SyncableCollection();
        if (SyncBundle.ContentHash(current) != expectedContent)
            throw new InvalidOperationException("Your collection changed while syncing. Nothing was replaced; sync again.");
        var incoming = SyncBundle.Read(path);
        if (SyncBundle.ContentHash(incoming) != snapshot.Content)
            throw new InvalidOperationException("The downloaded version is not the one Drive described. Nothing was replaced.");
        SyncBundle.Validate(incoming, engine);

        Backup(current, conflict);
        SyncBundle.Write(Pending, incoming);
        FinishApply();
        OpenStores();
        Agreed(snapshot, snapshot.Content);
        return SyncStatus();
    }

    private void Backup(SortedDictionary<string, byte[]> files, bool conflict)
    {
        if (files.Count == 0) return;
        var folder = Path.Combine(SyncFolder, "backups");
        var kind = conflict ? "conflict" : "before";
        var path = Path.Combine(folder, $"{kind}-{DateTimeOffset.UtcNow:yyyyMMdd-HHmmss-fff}-{Guid.NewGuid():N}.atlas.zip");
        SyncBundle.Write(path, files);
        if (SyncBundle.ContentHash(SyncBundle.Read(path)) != SyncBundle.ContentHash(files))
            throw new InvalidOperationException("The backup did not verify. Nothing was replaced.");
        // Conflict backups hold a version the user set aside; they are never pruned.
        foreach (var old in Directory.GetFiles(folder, "before-*.atlas.zip").Order(StringComparer.Ordinal).Reverse().Skip(KeptBackups))
            File.Delete(old);
    }

    /// <summary>Also run on start, before anything reads the collection.</summary>
    private void FinishApply()
    {
        if (!File.Exists(Pending)) return;
        SyncBundle.Replace(root, SyncBundle.Read(Pending));
        File.Delete(Pending);
    }

    private static RemoteSnapshot Snapshot(JsonElement p, string name) =>
        p.GetProperty(name).Deserialize<RemoteSnapshot>(new JsonSerializerOptions(JsonSerializerDefaults.Web))
            ?? throw new InvalidOperationException("That version is not described.");

    /// <summary>Called by the desktop shell only; none of these is on the interface's allowlist.</summary>
    private object DispatchSync(string method, JsonElement p) => method switch
    {
        "sync_status" => SyncStatus(),
        "sync_enable" => SyncEnable(p.GetProperty("deviceName").GetString() ?? ""),
        "sync_disable" => SyncDisable(),
        "sync_plan" => PlanSync(
            p.GetProperty("snapshots").Deserialize<List<RemoteSnapshot>>(new JsonSerializerOptions(JsonSerializerDefaults.Web)) ?? [],
            p.TryGetProperty("claim", out var claim) && claim.GetBoolean(),
            p.TryGetProperty("resolve", out var resolve) ? resolve.GetString() : null),
        "sync_export" => ExportSync(p.GetProperty("path").GetString() ?? ""),
        "sync_uploaded" => SyncUploaded(Snapshot(p, "snapshot")),
        "sync_apply" => ApplySync(p.GetProperty("path").GetString() ?? "", Snapshot(p, "snapshot"),
            p.GetProperty("expectedContent").GetString() ?? "", p.GetProperty("conflict").GetBoolean()),
        _ => throw new InvalidOperationException("This operation is unavailable."),
    };
}
