using System.Text.Json;

namespace Atlas.Mobile;

/// <summary>A file the system picker handed over: Atlas's own temporary copy (the original is never opened for writing).</summary>
/// <param name="Original">True for a folder iOS lets Atlas read in place: it is the player's own, never moved or deleted.</param>
public sealed record PickedFile(string Path, string Name, bool Original = false);

/// <summary>What only the device can do: show the system document picker and the export sheet.</summary>
public interface IDevice
{
    /// <summary>Lets the user choose one file; null when they cancel.</summary>
    Task<PickedFile?> PickFileAsync(string purpose);
    /// <summary>Offers a finished file to save in Files; true only after the user saved it.</summary>
    Task<bool> ExportAsync(string file);
    /// <summary>Whether an emulator built into the app plays this game format ("gba", "gb", "gbc", "nds").</summary>
    bool CanPlay(string format);
    /// <summary>
    /// Plays a game until the player stops; returns the final in-game save memory, or null when the game has none.
    /// While playing, the device keeps a safety copy at <c>checkpoint</c> (a private session file).
    /// </summary>
    /// <param name="save">The save to play from, or null for a new game.</param>
    Task<byte[]?> PlayAsync(string gamePath, string title, string checkpoint, byte[]? save = null);
    /// <summary>Switch engine setup: keys present and the installed firmware version ("" when none).</summary>
    (bool Keys, string Firmware) SwitchStatus() => (false, "");
    /// <summary>Copies the player's own prod.keys into the Switch engine's folder.</summary>
    void ImportSwitchKeys(string path) => throw new InvalidOperationException("Switch is not available on this device.");
    /// <summary>Installs the player's own firmware (a folder of .nca files or a .zip) into the Switch engine. Returns the engine's error, or null.</summary>
    string? InstallSwitchFirmware(string path) => "Switch is not available on this device.";
}

/// <summary>
/// The Tauri commands of apps/desktop/src-tauri/src/main.rs that the page calls, answered in process for iPhone.
/// Anything this device cannot do (emulators, sprite folders, folder scans) is refused, never simulated.
/// </summary>
public sealed class MobileCommands(HostGateway host, ArtStore art, GameLibrary library, IDevice device)
{
    private sealed record Pending(string Token, string Filename, byte[] Bytes, string? UpdateSaveId, string? ExpectedHash, string? GameId = null);

    private static List<string> SaveIds(JsonElement state) => state.ValueKind == JsonValueKind.Object && state.TryGetProperty("saves", out var saves)
        ? saves.EnumerateArray().Select(s => s.GetProperty("id").GetString()!).ToList() : [];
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
            case "game_library": await LinkSavesAsync(); return library.List();
            case "add_game": return await AddGameAsync();
            // mGBA and melonDS are compiled into the app; the device says which formats it can play.
            case "emulator_status":
                var mgba = device.CanPlay("gba");
                return new { available = mgba, name = "mGBA", adapters = new object[] { new { name = "mGBA", available = mgba, path = mgba ? "Built in" : null }, new { name = "melonDS", available = device.CanPlay("nds"), path = (string?)null }, new { name = "Azahar", available = device.CanPlay("3ds"), path = (string?)null }, new { name = "Dolphin", available = device.CanPlay("iso"), path = (string?)null }, new { name = "Eden", available = device.CanPlay("nsp"), path = (string?)null } } };
            // The iPhone's Switch engine is MeloNX's Ryujinx; the page's Switch setup names it Eden, as on desktop.
            case "eden_status":
                var (keys, firmware) = device.SwitchStatus();
                return new { keys, firmware = firmware.Length > 0 ? 1 : 0, firmwareVersion = firmware, profile = true };
            case "import_eden_keys": return await ImportSwitchAsync("keys");
            case "import_eden_firmware": return await ImportSwitchAsync("firmware");
            case "play_new": return await PlayNewAsync(Text("gameId"));
            // The page asks for these before the library, so saves are linked here too.
            case "games": await LinkSavesAsync(); return Games();
            case "choose_rom": return await ChooseGameAsync(Text("saveId"));
            case "play": return await PlaySaveAsync(Text("saveId"));
            case "finish_session": return await host.CallAsync("session_finish", new { saveId = Text("saveId") });
            case "discard_session": return await host.CallAsync("session_discard", new { saveId = Text("saveId") });
            default: throw new InvalidOperationException(Unavailable);
        }
    }

    private static readonly string[] RomExtensions = ["nds", "gba", "gb", "gbc", "3ds", "cci", "cxi", "cia", "iso", "gcm", "rvz", "wia", "gcz", "ciso", "tgc", "nsp", "xci"];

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
    /// <summary>Saves imported from elsewhere join the game file they belong to, instead of the game appearing twice.</summary>
    private async Task LinkSavesAsync()
    {
        var state = await host.CallAsync("state", new { });
        if (state.ValueKind != JsonValueKind.Object || !state.TryGetProperty("saves", out var saves)) return;
        library.LinkUnlinked(saves.EnumerateArray().Select(s => (s.GetProperty("id").GetString()!,
            s.TryGetProperty("game", out var g) && g.ValueKind == JsonValueKind.String ? g.GetString() : null)));
    }

    /// <summary>
    /// Desktop's choose_rom: the player picks the game file for a save in Files. It is added to the library like Add Game and
    /// linked only when it is the same game as the save.
    /// </summary>
    private async Task<object?> ChooseGameAsync(string saveId)
    {
        var state = await host.CallAsync("state", new { });
        var save = state.GetProperty("saves").EnumerateArray().FirstOrDefault(s => s.GetProperty("id").GetString() == saveId);
        if (save.ValueKind != JsonValueKind.Object) throw new InvalidOperationException("That save no longer exists.");
        var file = await device.PickFileAsync("game");
        if (file is null) return false;
        RegisteredGame game;
        try { game = await Task.Run(() => library.Add(file.Path)); }
        finally { try { File.Delete(file.Path); } catch (IOException) { } }
        var saveGame = save.TryGetProperty("game", out var g) && g.ValueKind == JsonValueKind.String ? g.GetString() : null;
        var name = GameLibrary.PokemonGame(game);
        if (saveGame is null || name is null || !GameLibrary.SameGame(saveGame, name))
            throw new InvalidOperationException($"That file is {name ?? game.Title}, but this save is {saveGame ?? "another game"}. It was added to your games; choose the matching file for this save.");
        library.Link(saveId, game.Id);
        return true;
    }

    /// <summary>Desktop's games command: the game file each linked save plays from.</summary>
    private Dictionary<string, object> Games()
    {
        var games = library.Read().ToDictionary(g => g.Id);
        return library.Links().Where(l => games.ContainsKey(l.Value)).ToDictionary(l => l.Key, l => (object)new
        {
            file = Path.GetFileName(games[l.Value].Path), found = File.Exists(games[l.Value].Path), lastPlayed = (long?)null,
        });
    }

    /// <summary>
    /// Desktop's play: the host opens a session holding a copy of the save, the game runs from it, and whatever the game
    /// saved comes back through session_finish's checks. A save the checks refuse stays in the session until the player
    /// decides (finish_session or discard_session).
    /// </summary>
    private async Task<object?> PlaySaveAsync(string saveId)
    {
        var gameId = library.Links().GetValueOrDefault(saveId) ?? throw new InvalidOperationException("Choose the game file first.");
        var game = library.Read().FirstOrDefault(g => g.Id == gameId) ?? throw new InvalidOperationException("That game is no longer in the library.");
        if (!File.Exists(game.Path)) throw new InvalidOperationException("This game's file is missing. Add it again.");
        if (!device.CanPlay(game.Format)) throw new InvalidOperationException(Unavailable);
        if (game.Format is "nsp" or "xci") throw new InvalidOperationException("On iPhone, Switch games can only start a new game for now.");
        var session = await host.CallAsync("session_start", new { saveId });
        var savePath = session.GetProperty("savePath").GetString()!;
        var played = await device.PlayAsync(game.Path, GameLibrary.PokemonGame(game) ?? game.Title, savePath, await File.ReadAllBytesAsync(savePath));
        if (played is not null && !IsBlank(played))
        {
            await File.WriteAllBytesAsync(savePath + ".tmp", played);
            File.Move(savePath + ".tmp", savePath, true);
        }
        return await host.CallAsync("session_finish", new { saveId });
    }

    private async Task<object?> ConfirmImportAsync(string token, string name)
    {
        if (name.Length > 240) throw new InvalidOperationException("Use a playthrough name of 1–60 characters.");
        var prepared = pending is { } p && p.Token == token && p.UpdateSaveId is null ? p
            : throw new InvalidOperationException("This import review expired. Choose the save again.");
        var before = SaveIds(await host.CallAsync("state", new { }));
        var state = await host.CallAsync("import_save", new { name, filename = prepared.Filename, bytes = Convert.ToBase64String(prepared.Bytes) });
        // A new playthrough plays from the game it started from; another save joins its game if the library has one.
        if (prepared.GameId is { } gameId && SaveIds(state).Except(before).ToList() is [var added]) library.Link(added, gameId);
        pending = null;
        await LinkSavesAsync();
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

    /// <summary>
    /// Desktop's play_new: a library game with no save runs in a private folder under new-games/. What it saved comes
    /// back as the same review as Import a Save and is added only after confirm_save_import. The played file stays in
    /// new-games/ either way, so cancelling the review never loses progress.
    /// </summary>
    private async Task<object?> PlayNewAsync(string gameId)
    {
        var game = library.Read().FirstOrDefault(g => g.Id == gameId) ?? throw new InvalidOperationException("That game is no longer in the library.");
        if (!File.Exists(game.Path)) throw new InvalidOperationException("This game's file is missing. Add it again.");
        if (!device.CanPlay(game.Format)) throw new InvalidOperationException(Unavailable);
        pending = null;
        var session = Path.Combine(host.Directory, "new-games", $"{game.Id[..12]}-{DateTime.UtcNow:yyyyMMddHHmmss}");
        Directory.CreateDirectory(session);
        var checkpoint = Path.Combine(session, "game.sav");
        var played = await device.PlayAsync(game.Path, GameLibrary.PokemonGame(game) ?? game.Title, checkpoint);
        played ??= File.Exists(checkpoint) ? await File.ReadAllBytesAsync(checkpoint) : null;
        if (played is null || IsBlank(played))
        {
            try { Directory.Delete(session, true); } catch (IOException) { }
            return new { outcome = "none" };
        }
        await File.WriteAllBytesAsync(checkpoint, played);
        var preview = await host.CallAsync("inspect_save", new { bytes = Convert.ToBase64String(played) });
        var filename = CleanName($"{GameLibrary.PokemonGame(game) ?? game.Title}.sav");
        var token = Token();
        pending = new Pending(token, filename, played, null, null, game.Id);
        return new { outcome = "saved", import = new { token, filename, review = preview.GetProperty("review"), duplicate = preview.GetProperty("duplicate") } };
    }

    /// <summary>Save memory the game never wrote: still erased flash (0xFF) or zeroed SRAM.</summary>
    public static bool IsBlank(byte[] save) => save.All(b => b == 0xFF) || save.All(b => b == 0);

    /// <summary>The player's own keys or firmware, picked in Files; the system's copy is deleted afterwards.</summary>
    private async Task<object?> ImportSwitchAsync(string what)
    {
        if (!device.CanPlay("nsp")) throw new InvalidOperationException(Unavailable);
        var file = await device.PickFileAsync(what == "keys" ? "Switch keys" : "Switch firmware");
        if (file is null) return false;
        try
        {
            if (what == "keys")
            {
                if (!file.Name.Equals("prod.keys", StringComparison.OrdinalIgnoreCase)) throw new InvalidOperationException("Choose the prod.keys file from your own console.");
                device.ImportSwitchKeys(file.Path);
            }
            else
            {
                if (!Directory.Exists(file.Path) && !file.Name.EndsWith(".zip", StringComparison.OrdinalIgnoreCase))
                    throw new InvalidOperationException("Choose the folder of firmware files (.nca) from your own console, or a .zip of it.");
                if (await Task.Run(() => device.InstallSwitchFirmware(file.Path)) is { } error) throw new InvalidOperationException(error);
            }
            return true;
        }
        finally { if (!file.Original) try { File.Delete(file.Path); } catch (IOException) { } }
    }

    private async Task<object?> AddGameAsync()
    {
        var file = await device.PickFileAsync("game");
        if (file is null) return null;
        try { return await Task.Run(() => library.Add(file.Path)); }
        finally { try { File.Delete(file.Path); } catch (IOException) { } }
    }
}
