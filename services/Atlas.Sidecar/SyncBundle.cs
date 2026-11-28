using System.IO.Compression;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;
using PKForge.Engine;
using PKForge.Infrastructure;

namespace Atlas.Sidecar;

/// <summary>
/// One whole collection as one file (docs/SYNC.md). Only the names listed here can ever be read from
/// Atlas's data folder or written into it, so game files and anything device-specific cannot travel.
/// PKForge's FolderMirrorSync and DataArchive are not used: both merge, which can bring back a Pokémon
/// that was moved elsewhere.
/// </summary>
public static partial class SyncBundle
{
    private const string ManifestName = "manifest.json";
    private const string Format = "atlas-collection";
    private const int MaxFiles = 50_000;
    private const int MaxFileBytes = 16 * 1024 * 1024;
    private const long MaxTotalBytes = 256L * 1024 * 1024;

    private static readonly string[] Folders = ["saves", "originals", "bank", "released", "native", "journal", "pokemon-history"];
    private static readonly string[] RootFiles = ["saves.json", "identities.json", "pokemon-notes.json"];

    private const string Guid36 = "[0-9a-f]{8}-[0-9a-f]{4}-[0-9a-f]{4}-[0-9a-f]{4}-[0-9a-f]{12}";

    [GeneratedRegex(@"\A(?:saves\.json|identities\.json|pokemon-notes\.json" +
        @"|(?:saves|originals)/" + Guid36 + @"\.sav" +
        @"|(?:bank|released)/(?:index\.json|box-names\.json|box-wallpapers\.json|[0-9a-f]{32}\.bin)" +
        @"|native/[0-9a-f]{64}\.bin" +
        @"|journal/[0-9a-fA-F{}()\-]{32,38}\.json" +
        @"|pokemon-history/[0-9a-f]{20}\.json)\z")]
    private static partial Regex Allowed();

    private sealed record Entry(string Path, string Sha256, long Length);
    private sealed record Manifest(string Format, int Version, List<Entry> Files);

    private static readonly JsonSerializerOptions Options = new(JsonSerializerDefaults.Web);

    /// <summary>The synced files as they are now, by their name inside the data folder.</summary>
    public static SortedDictionary<string, byte[]> Collect(string root)
    {
        var files = new SortedDictionary<string, byte[]>(StringComparer.Ordinal);
        foreach (var name in Names(root)) files[name] = File.ReadAllBytes(Path.Combine(root, name));
        return files;
    }

    private static IEnumerable<string> Names(string root)
    {
        foreach (var name in RootFiles)
            if (File.Exists(Path.Combine(root, name))) yield return name;
        foreach (var folder in Folders)
        {
            var directory = Path.Combine(root, folder);
            if (!Directory.Exists(directory)) continue;
            foreach (var path in Directory.EnumerateFiles(directory))
            {
                var name = folder + "/" + Path.GetFileName(path);
                if (Allowed().IsMatch(name)) yield return name;
            }
        }
    }

    /// <summary>Identifies a collection by its files, independent of how the snapshot was compressed.</summary>
    public static string ContentHash(IReadOnlyDictionary<string, byte[]> files) =>
        Hash.Of(Encoding.UTF8.GetBytes(string.Concat(files.OrderBy(f => f.Key, StringComparer.Ordinal)
            .Select(f => $"{f.Key}\t{Hash.Of(f.Value)}\n"))));

    public static void Write(string path, IReadOnlyDictionary<string, byte[]> files)
    {
        using var buffer = new MemoryStream();
        using (var zip = new ZipArchive(buffer, ZipArchiveMode.Create, leaveOpen: true))
        {
            var manifest = new Manifest(Format, 1, files.Select(f => new Entry(f.Key, Hash.Of(f.Value), f.Value.Length)).ToList());
            using (var stream = zip.CreateEntry(ManifestName).Open()) JsonSerializer.Serialize(stream, manifest, Options);
            foreach (var (name, bytes) in files)
            {
                using var stream = zip.CreateEntry(name).Open();
                stream.Write(bytes);
            }
        }
        AtomicFile.Write(path, buffer.ToArray());
    }

    /// <summary>Reads a snapshot, refusing anything that is not exactly what its manifest and the allowlist describe.</summary>
    public static SortedDictionary<string, byte[]> Read(string path)
    {
        try
        {
            using var zip = ZipFile.OpenRead(path);
            var manifestEntry = zip.GetEntry(ManifestName) ?? throw Invalid("it has no manifest");
            var manifest = JsonSerializer.Deserialize<Manifest>(Bytes(manifestEntry), Options);
            if (manifest is not { Format: Format, Files: not null }) throw Invalid("it is not an Atlas collection");
            if (manifest.Version != 1) throw Invalid("it was made by a newer Atlas. Update Atlas on this device");
            if (manifest.Files.Count > MaxFiles || zip.Entries.Count != manifest.Files.Count + 1) throw Invalid("its file list does not match");
            var files = new SortedDictionary<string, byte[]>(StringComparer.Ordinal);
            var total = 0L;
            foreach (var listed in manifest.Files)
            {
                if (listed.Path is null || !Allowed().IsMatch(listed.Path)) throw Invalid("it holds a file Atlas does not sync");
                var entry = zip.GetEntry(listed.Path) ?? throw Invalid("a listed file is missing");
                var bytes = Bytes(entry);
                if (bytes.LongLength != listed.Length || Hash.Of(bytes) != listed.Sha256) throw Invalid("a file does not match its checksum");
                if ((total += bytes.LongLength) > MaxTotalBytes) throw Invalid("it is too large");
                if (!files.TryAdd(listed.Path, bytes)) throw Invalid("a file is listed twice");
            }
            return files;
        }
        catch (Exception error) when (error is InvalidDataException or JsonException)
        {
            throw Invalid("it is damaged");
        }
    }

    private static InvalidOperationException Invalid(string why) => new($"Atlas did not accept this snapshot: {why}.");

    // The declared length is not trusted: reading stops at the limit.
    private static byte[] Bytes(ZipArchiveEntry entry)
    {
        using var stream = entry.Open();
        using var buffer = new MemoryStream();
        var chunk = new byte[81920];
        for (int read; (read = stream.Read(chunk)) > 0;)
        {
            if (buffer.Length + read > MaxFileBytes) throw Invalid("a file in it is too large");
            buffer.Write(chunk, 0, read);
        }
        return buffer.ToArray();
    }

    /// <summary>
    /// The same checks before an upload and before a download is applied: saves are saves, records match the
    /// index that owns them, and every Pokémon has at most one place.
    /// </summary>
    public static void Validate(IReadOnlyDictionary<string, byte[]> files, SaveEngine engine)
    {
        T? Parse<T>(string name)
        {
            try { return files.TryGetValue(name, out var bytes) ? JsonSerializer.Deserialize<T>(bytes, Options) : default; }
            catch (JsonException) { throw Invalid($"{name} is damaged"); }
        }

        var saves = Parse<List<ManagedSave>>("saves.json") ?? [];
        var expected = saves.SelectMany(s => new[] { $"saves/{s.Id}.sav", $"originals/{s.Id}.sav" }).ToHashSet(StringComparer.Ordinal);
        var present = files.Keys.Where(k => k.EndsWith(".sav", StringComparison.Ordinal)).ToHashSet(StringComparer.Ordinal);
        if (saves.Select(s => s.Id).Distinct().Count() != saves.Count || !expected.SetEquals(present))
            throw Invalid("its saves do not match its save list");
        foreach (var save in saves)
        {
            if (save.Filename is null || save.Filename != Path.GetFileName(save.Filename)) throw Invalid("a save has an unexpected name");
            foreach (var name in new[] { $"saves/{save.Id}.sav", $"originals/{save.Id}.sav" })
                if (engine.TryDescribe(files[name], save.Filename) is null) throw Invalid("a file in it is not a Pokémon save");
        }

        // Records are single Pokémon: a size limit keeps anything else out of their slots.
        if (files.Any(f => f.Key.EndsWith(".bin", StringComparison.Ordinal) && f.Value.Length > 4096))
            throw Invalid("a Pokémon record is too large");
        if (files.Any(f => f.Key.StartsWith("native/", StringComparison.Ordinal) && f.Key != $"native/{Hash.Of(f.Value)}.bin"))
            throw Invalid("an archived record does not match its name");

        var stores = new Dictionary<string, HashSet<Guid>>();
        foreach (var store in new[] { "bank", "released" })
        {
            var index = Parse<StoreIndex>($"{store}/index.json");
            var ids = index?.Entries?.Select(e => e.Id).ToList() ?? [];
            if (ids.Distinct().Count() != ids.Count || ids.Any(id => !files.ContainsKey($"{store}/{id:N}.bin")))
                throw Invalid($"its {store} records do not match its index");
            stores[store] = ids.ToHashSet();
        }

        var identities = Parse<List<Identity>>("identities.json") ?? [];
        if (identities.Select(i => i.Id).Distinct().Count() != identities.Count) throw Invalid("a Pokémon is listed twice");
        var held = new HashSet<(string, Guid)>();
        foreach (var identity in identities)
        {
            var place = identity.Location;
            var sound = place?.Kind switch
            {
                "bank" or "released" => place.BankId is { } id && stores[place.Kind].Contains(id) && held.Add((place.Kind, id)),
                "save" => saves.Any(s => s.Id == place.SaveId),
                "gone" => true,
                _ => false,
            };
            if (!sound) throw Invalid("a Pokémon's recorded place does not match the collection");
        }

        foreach (var name in files.Keys.Where(k => k.StartsWith("journal/", StringComparison.Ordinal)))
            if (Parse<Operation>(name) is not { Status: "committed" or "aborted" })
                throw Invalid("it holds an unfinished operation");
    }

    private sealed record StoreEntry(Guid Id);
    private sealed record StoreIndex(List<StoreEntry>? Entries);

    /// <summary>
    /// Makes the data folder's synced files exactly these. Repeatable, so an interrupted run is finished by
    /// running it again with the same snapshot.
    /// </summary>
    public static void Replace(string root, IReadOnlyDictionary<string, byte[]> files)
    {
        foreach (var (name, bytes) in files) AtomicFile.Write(Path.Combine(root, name), bytes);
        foreach (var name in Names(root).Where(n => !files.ContainsKey(n)).ToList()) File.Delete(Path.Combine(root, name));
        // PKForge falls back to the previous index when the current one cannot be read; it describes the old collection.
        foreach (var store in new[] { "bank", "released" })
            File.Delete(Path.Combine(root, store, "index.json.bak"));
    }
}
