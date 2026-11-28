using System.Text.Json;

namespace Atlas.Mobile;

/// <summary>A file the system picker handed over: Atlas's own temporary copy (the original is never opened for writing).</summary>
public sealed record PickedFile(string Path, string Name);

/// <summary>What only the device can do: show the system document picker and the export sheet.</summary>
public interface IDevice
{
    /// <summary>Lets the user choose one file; null when they cancel.</summary>
    Task<PickedFile?> PickFileAsync(string purpose);
    /// <summary>Offers a finished file to save in Files; true only after the user saved it.</summary>
    Task<bool> ExportAsync(string file);
}

/// <summary>
/// The Tauri commands of apps/desktop/src-tauri/src/main.rs that the page calls, answered in process for iPhone.
/// Anything this device cannot do (emulators, sprite folders, folder scans) is refused, never simulated.
/// </summary>
public sealed class MobileCommands(HostGateway host, ArtStore art, GameLibrary library, IDevice device)
{
    private sealed record Pending(string Token, string Filename, byte[] Bytes, string? UpdateSaveId, string? ExpectedHash);
    private Pending? pending;
    private int nextToken;
    public const string Unavailable = "This isn’t available on iPhone yet.";

    public async Task<object?> DispatchAsync(string command, JsonElement args)
    {
        string Text(string name) => args.TryGetProperty(name, out var v) && v.ValueKind == JsonValueKind.String ? v.GetString()! : "";
        int Number(string name) => args.TryGetProperty(name, out var v) && v.TryGetInt32(out var n) ? n : 0;
        bool Flag(string name) => args.TryGetProperty(name, out var v) && v.ValueKind == JsonValueKind.True;
        switch (command)
        {
            case "atlas_request":
                return await host.PageRequestAsync(Text("method"), args.TryGetProperty("payload", out var payload) ? payload : default);
            case "prepare_save_import": return await PrepareImportAsync();
            case "confirm_save_import": return await ConfirmImportAsync(Text("token"), Text("name"));
            case "cancel_save_import": if (pending?.Token == Text("token")) pending = null; return null;
            case "prepare_save_update": return await PrepareUpdateAsync(Text("saveId"));
            case "confirm_save_update": return await ConfirmUpdateAsync(Text("token"));
            case "export_save": return await ExportAsync(Text("saveId"), Text("suggestedName"));
            case "sprite_pack_status": return art.SpritePackStatus();
            case "pokemon_sprite": return art.PokemonSprite(Number("species"), Number("form"), Flag("shiny"), Number("gender"));
            case "pokesprite_icon": return art.PokeSpriteIcon(Text("kind"), Text("key"));
            case "game_icon": return art.GameIcon(Text("game"));
            case "game_library": return library.List();
            case "add_game": return await AddGameAsync();
            // No emulator runs on iPhone yet: report that honestly so Play stays unavailable.
            case "emulator_status":
                return new { available = false, name = "mGBA", adapters = new object[] { new { name = "mGBA", available = false, path = (string?)null }, new { name = "melonDS", available = false, path = (string?)null } } };
            // Desktop maps managed saves to game files for Play; nothing plays on iPhone yet.
            case "games": return new Dictionary<string, object>();
            default: throw new InvalidOperationException(Unavailable);
        }
    }

    private static readonly string[] RomExtensions = ["nds", "gba", "gb", "gbc", "3ds", "cci", "cxi", "cia", "iso", "gcm", "rvz", "nsp", "xci"];

    /// <summary>The checks main.rs makes before the host sees a chosen save (reject_rom_as_save, NAX0, 16 MiB).</summary>
    public static byte[] ReadSave(PickedFile file)
    {
        var extension = Path.GetExtension(file.Name).TrimStart('.');
        if (RomExtensions.Any(e => e.Equals(extension, StringComparison.OrdinalIgnoreCase)))
            throw new InvalidOperationException("You selected a game ROM or package. Import a Save takes the game's in-game save file (.sav). Add a game file with Add Game instead.");
        var info = new FileInfo(file.Path);
        if (!info.Exists) throw new InvalidOperationException("Cannot read the selected save.");
        if (info.Length > 16_777_216) throw new InvalidOperationException("This file exceeds the 16 MiB native-save limit. Choose the game's in-game save file.");
        var bytes = File.ReadAllBytes(file.Path);
        if (bytes.Length >= 0x24 && bytes.AsSpan(0x20, 4).SequenceEqual("NAX0"u8))
            throw new InvalidOperationException("This is an encrypted Nintendo Switch SD-card NAX0 container, not a directly importable Pokémon save. Export the game's decrypted main save file with JKSV or Checkpoint, then import that main file.");
        return bytes;
    }

    private static string CleanName(string name) => new string(name.Where(c => !char.IsControl(c)).Take(255).ToArray());

    /// <summary>Reads the picked copy, then deletes it: Atlas keeps only the bytes it reviewed.</summary>
    private async Task<(PickedFile File, byte[] Bytes)?> PickSaveAsync(string purpose)
    {
        var file = await device.PickFileAsync(purpose);
        if (file is null) return null;
        try { return (file, ReadSave(file)); }
        finally { try { File.Delete(file.Path); } catch (IOException) { } }
    }

    private string Token() => Interlocked.Increment(ref nextToken).ToString();

    private async Task<object?> PrepareImportAsync()
    {
        pending = null;
        if (await PickSaveAsync("save") is not var (file, bytes)) return null;
        var preview = await host.CallAsync("inspect_save", new { bytes = Convert.ToBase64String(bytes) });
        var filename = CleanName(file.Name);
        var token = Token();
        pending = new Pending(token, filename, bytes, null, null);
        return new { token, filename, review = preview.GetProperty("review"), duplicate = preview.GetProperty("duplicate") };
    }

    /// <summary>
    /// Imports exactly the bytes that were reviewed. iOS gives Atlas a snapshot copy, so (unlike the desktop) there is no
    /// original to re-read here; the reviewed snapshot is what the host receives.
    /// </summary>
    private async Task<object?> ConfirmImportAsync(string token, string name)
    {
        if (name.Length > 240) throw new InvalidOperationException("Use a playthrough name of 1–60 characters.");
        var prepared = pending is { } p && p.Token == token && p.UpdateSaveId is null ? p
            : throw new InvalidOperationException("This import review expired. Choose the save again.");
        var state = await host.CallAsync("import_save", new { name, filename = prepared.Filename, bytes = Convert.ToBase64String(prepared.Bytes) });
        pending = null;
        return state;
    }

    private async Task<object?> PrepareUpdateAsync(string saveId)
    {
        pending = null;
        if (await PickSaveAsync("update") is not var (file, bytes)) return null;
        var preview = await host.CallAsync("preview_update", new { saveId, bytes = Convert.ToBase64String(bytes) });
        var expected = preview.TryGetProperty("expectedHash", out var hash) ? hash.GetString() : null;
        if (string.IsNullOrEmpty(expected)) throw new InvalidOperationException("The update review was incomplete.");
        var filename = CleanName(file.Name);
        var token = Token();
        pending = new Pending(token, filename, bytes, saveId, expected);
        return new { token, filename, missing = preview.GetProperty("missing"), boxedBefore = preview.GetProperty("boxedBefore"), boxedAfter = preview.GetProperty("boxedAfter") };
    }

    private async Task<object?> ConfirmUpdateAsync(string token)
    {
        var prepared = pending is { } p && p.Token == token && p.UpdateSaveId is not null ? p
            : throw new InvalidOperationException("This update review expired. Choose the file again.");
        var state = await host.CallAsync("update_save", new { saveId = prepared.UpdateSaveId, expectedHash = prepared.ExpectedHash, bytes = Convert.ToBase64String(prepared.Bytes) });
        pending = null;
        return state;
    }

    /// <summary>
    /// The host writes and hash-verifies a new file in a private staging folder; the user then saves it where they like.
    /// Success is reported only after the export sheet says it was saved.
    /// </summary>
    private async Task<object?> ExportAsync(string saveId, string suggestedName)
    {
        var name = new string(suggestedName.Where(c => !char.IsControl(c) && c is not ('/' or '\\' or ':')).Take(120).ToArray()).Trim();
        if (name.Length == 0 || name.StartsWith('.')) name = "Atlas save.sav";
        var staging = Path.Combine(Path.GetTempPath(), "atlas-export", Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(staging);
        try
        {
            var path = Path.Combine(staging, name);
            await host.CallAsync("export_save", new { saveId, path });
            return await device.ExportAsync(path) ? new { filename = name } : null;
        }
        finally { try { Directory.Delete(staging, true); } catch (IOException) { } }
    }

    private async Task<object?> AddGameAsync()
    {
        var file = await device.PickFileAsync("game");
        if (file is null) return null;
        try { return await Task.Run(() => library.Add(file.Path)); }
        finally { try { File.Delete(file.Path); } catch (IOException) { } }
    }
}
