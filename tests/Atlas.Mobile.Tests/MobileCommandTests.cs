using System.Text.Json;
using Xunit;

namespace Atlas.Mobile.Tests;

/// <summary>The iPhone command bridge over the real host and PKForge, with generated saves and a fake picker.</summary>
public sealed class MobileCommandTests : IDisposable
{
    private readonly string root = Directory.CreateTempSubdirectory("atlas-mobile-").FullName;
    private readonly FakeDevice device = new();
    private readonly MobileCommands commands;
    private static readonly string Art = Path.GetFullPath(Path.Combine(AppContext.BaseDirectory, "../../../../../art"));

    public MobileCommandTests()
    {
        var data = Path.Combine(root, "data");
        commands = new MobileCommands(new HostGateway(data), new ArtStore(Art), new GameLibrary(data), device);
    }
    public void Dispose() => Directory.Delete(root, true);

    private sealed class FakeDevice : IDevice
    {
        public Queue<PickedFile?> Picks { get; } = new();
        public bool SaveExport { get; set; }
        public byte[]? Exported { get; private set; }
        public string? ExportPath { get; private set; }
        public Task<PickedFile?> PickFileAsync(string purpose) => Task.FromResult(Picks.Dequeue());
        public Task<bool> ExportAsync(string file) { ExportPath = file; Exported = File.ReadAllBytes(file); return Task.FromResult(SaveExport); }
        public bool Emulator { get; set; } = true;
        public byte[]? PlayedSave { get; set; }
        public string? Checkpoint { get; private set; }
        public bool DsBuiltIn { get; set; } = true;
        public bool CanPlay(string format) => Emulator && (format is "gba" or "gb" or "gbc" || (format == "nds" && DsBuiltIn));
        public byte[]? StartedWith { get; private set; }
        public Task<byte[]?> PlayAsync(string gamePath, string title, string checkpoint, byte[]? save = null) { Checkpoint = checkpoint; StartedWith = save; return Task.FromResult(PlayedSave); }
    }

    /// <summary>Like the system picker: a private copy of the chosen file.</summary>
    private PickedFile Pick(string name, byte[] bytes)
    {
        var path = Path.Combine(root, "inbox-" + Guid.NewGuid().ToString("N"));
        File.WriteAllBytes(path, bytes);
        var file = new PickedFile(path, name);
        device.Picks.Enqueue(file);
        return file;
    }

    private static JsonElement J(object? value) => JsonSerializer.SerializeToElement(value, HostGateway.Json);
    private async Task<JsonElement> Run(string command, object? args = null) => J(await commands.DispatchAsync(command, J(args ?? new { })));
    private Task<JsonElement> Page(string method, object? payload = null) => Run("atlas_request", new { method, payload = payload ?? new { } });

    private async Task<string> ImportEmerald()
    {
        var picked = Pick("emerald.sav", Fixtures.Emerald(true));
        var review = await Run("prepare_save_import");
        Assert.False(File.Exists(picked.Path)); // the picked copy is not kept
        Assert.Empty((await Page("state")).GetProperty("saves").EnumerateArray()); // nothing before confirming
        var state = await Run("confirm_save_import", new { token = review.GetProperty("token").GetString(), name = "Emerald" });
        return state.GetProperty("saves")[0].GetProperty("id").GetString()!;
    }

    private async Task<JsonElement> Apply(string saveId, object move)
    {
        var hash = (await Page("read_save", new { saveId })).GetProperty("hash").GetString()!;
        var plan = await Page("preview_batch", new { saveId, expectedHash = hash, moves = new[] { move } });
        Assert.All(plan.GetProperty("items").EnumerateArray(), i => Assert.Equal(JsonValueKind.Null, i.GetProperty("refusal").ValueKind));
        return await Page("apply_batch", new { operationId = plan.GetProperty("operationId").GetString(), saveId, expectedHash = hash, moves = new[] { move } });
    }

    private async Task<int> Boxed(string saveId) =>
        (await Page("read_save", new { saveId })).GetProperty("boxes").EnumerateArray().Sum(b => b.GetProperty("pokemon").GetArrayLength());

    [Fact]
    public async Task ImportReadDepositWithdrawAndReleaseThroughTheBridge()
    {
        var saveId = await ImportEmerald();
        var boxes = await Page("read_save", new { saveId });
        Assert.Equal("Eevee", boxes.GetProperty("boxes")[0].GetProperty("pokemon")[0].GetProperty("speciesName").GetString());

        var deposited = await Apply(saveId, new { kind = "deposit", box = 0, slot = 0 });
        var bankId = deposited.GetProperty("bank").GetProperty("entries")[0].GetProperty("id").GetString();
        Assert.Equal(0, await Boxed(saveId));

        await Apply(saveId, new { kind = "withdraw", box = 0, slot = 0, bankId });
        Assert.Equal(1, await Boxed(saveId));
        Assert.Empty((await Page("state")).GetProperty("bank").GetProperty("entries").EnumerateArray());

        var released = await Apply(saveId, new { kind = "release", box = 0, slot = 0 });
        Assert.Equal(0, await Boxed(saveId));
        Assert.Single(released.GetProperty("released").EnumerateArray());
    }

    [Fact]
    public async Task CancellingThePickerChangesNothing()
    {
        device.Picks.Enqueue(null);
        Assert.Equal(JsonValueKind.Null, (await Run("prepare_save_import")).ValueKind);
        Assert.Empty((await Page("state")).GetProperty("saves").EnumerateArray());
    }

    [Fact]
    public async Task AGameFileChosenAsASaveIsRefusedAndNotKept()
    {
        var picked = Pick("firered.gba", Fixtures.FireRedHeader());
        await Assert.ThrowsAsync<InvalidOperationException>(() => Run("prepare_save_import"));
        Assert.False(File.Exists(picked.Path));
    }

    [Fact]
    public async Task AnExpiredOrForeignReviewTokenImportsNothing()
    {
        Pick("emerald.sav", Fixtures.Emerald(true));
        var token = (await Run("prepare_save_import")).GetProperty("token").GetString();
        await Run("cancel_save_import", new { token });
        await Assert.ThrowsAsync<InvalidOperationException>(() => Run("confirm_save_import", new { token, name = "Emerald" }));
        Assert.Empty((await Page("state")).GetProperty("saves").EnumerateArray());
    }

    [Theory]
    [InlineData("inspect_save")] [InlineData("import_save")] [InlineData("export_save")] [InlineData("update_save")]
    [InlineData("session_start")] [InlineData("unknown")]
    public async Task ThePageCannotNameNativeOnlyMethods(string method) =>
        Assert.Equal("Operation not permitted", (await Assert.ThrowsAsync<InvalidOperationException>(() => Page(method))).Message);

    [Fact]
    public async Task OversizedPageRequestsAreRefused() =>
        await Assert.ThrowsAsync<InvalidOperationException>(() => Page("pokemon_notes", new { atlasId = new string('a', 5000) }));

    [Theory]
    [InlineData("configure_sprite_pack")] [InlineData("scan_folder")] [InlineData("download_emulator")]
    public async Task DesktopOnlyCommandsAreRefusedNotSimulated(string command) =>
        Assert.Equal(MobileCommands.Unavailable, (await Assert.ThrowsAsync<InvalidOperationException>(() => Run(command))).Message);

    private async Task<string> AddFireRed()
    {
        Pick("firered.gba", Fixtures.FireRedHeader());
        return (await Run("add_game")).GetProperty("id").GetString()!;
    }

    [Fact]
    public async Task ANewGameThatNeverSavedAddsNothing()
    {
        var gameId = await AddFireRed();
        device.PlayedSave = Enumerable.Repeat((byte)0xFF, 0x20000).ToArray();
        Assert.Equal("none", (await Run("play_new", new { gameId })).GetProperty("outcome").GetString());
        Assert.False(Directory.Exists(Path.GetDirectoryName(device.Checkpoint)));
        Assert.Empty((await Page("state")).GetProperty("saves").EnumerateArray());
    }

    [Fact]
    public async Task ANewGamesSaveIsReviewedAndKeptBeforeItIsAdded()
    {
        var gameId = await AddFireRed();
        device.PlayedSave = Fixtures.Emerald(true);
        var result = await Run("play_new", new { gameId });
        Assert.Equal("saved", result.GetProperty("outcome").GetString());
        Assert.Equal(Fixtures.Emerald(true), File.ReadAllBytes(device.Checkpoint!)); // kept even if the review is cancelled
        Assert.Empty((await Page("state")).GetProperty("saves").EnumerateArray());
        var token = result.GetProperty("import").GetProperty("token").GetString();
        var state = await Run("confirm_save_import", new { token, name = "New FireRed" });
        Assert.Single(state.GetProperty("saves").EnumerateArray());
    }

    private static byte[] EmeraldHeader(byte revision = 0)
    {
        var rom = new byte[0x400];
        "POKEMON EMER"u8.CopyTo(rom.AsSpan(0xa0));
        "BPEE"u8.CopyTo(rom.AsSpan(0xac));
        rom[0xb2] = 0x96;
        rom[0xbc] = revision;
        byte sum = 0; foreach (var b in rom.AsSpan(0xa0, 0x1d)) sum -= b;
        rom[0xbd] = (byte)(sum - 0x19);
        return rom;
    }

    [Fact]
    public async Task AnImportedSaveJoinsItsGameAndPlaysFromIt()
    {
        Pick("emerald.gba", EmeraldHeader());
        var gameId = (await Run("add_game")).GetProperty("id").GetString();
        var saveId = await ImportEmerald();
        var game = Assert.Single((await Run("game_library")).EnumerateArray());
        Assert.Equal(saveId, Assert.Single(game.GetProperty("saves").EnumerateArray()).GetString()); // one entry, not two
        Assert.True((await Run("games")).GetProperty(saveId).GetProperty("found").GetBoolean());
        device.PlayedSave = null; // the game was quit without saving
        var result = await Run("play", new { saveId });
        Assert.Equal(Fixtures.Emerald(true), device.StartedWith); // it played from the save, not a new game
        Assert.Equal("unchanged", result.GetProperty("outcome").GetString());
    }

    [Fact]
    public async Task ASaveIsNotGuessedOntoOneOfTwoCopiesOfItsGame()
    {
        Pick("emerald.gba", EmeraldHeader());
        await Run("add_game");
        Pick("emerald rev1.gba", EmeraldHeader(1));
        await Run("add_game");
        await ImportEmerald();
        Assert.All((await Run("game_library")).EnumerateArray(), g => Assert.Empty(g.GetProperty("saves").EnumerateArray()));
    }

    [Fact]
    public async Task ASaveIsLinkedBeforeThePageAsksWhichFilesItHas()
    {
        Pick("emerald.gba", EmeraldHeader());
        await Run("add_game");
        var saveId = await ImportEmerald();
        File.Delete(Path.Combine(root, "data", "device-config", "save-games.json")); // as on an install before links existed
        Assert.True((await Run("games")).GetProperty(saveId).GetProperty("found").GetBoolean());
    }

    [Fact]
    public async Task ChoosingAGameFileLinksOnlyTheSameGame()
    {
        Pick("emerald.gba", EmeraldHeader());
        await Run("add_game");
        Pick("emerald rev1.gba", EmeraldHeader(1));
        await Run("add_game");
        var saveId = await ImportEmerald(); // two copies: not linked by itself
        Pick("firered.gba", Fixtures.FireRedHeader());
        Assert.Contains("FireRed", (await Assert.ThrowsAsync<InvalidOperationException>(() => Run("choose_rom", new { saveId }))).Message);
        Pick("emerald.gba", EmeraldHeader());
        Assert.True((await Run("choose_rom", new { saveId })).GetBoolean());
        Assert.True((await Run("games")).GetProperty(saveId).GetProperty("found").GetBoolean());
    }

    [Fact]
    public async Task WithoutABuiltInEmulatorNothingPlays()
    {
        var gameId = await AddFireRed();
        device.Emulator = false;
        Assert.False((await Run("emulator_status")).GetProperty("available").GetBoolean());
        await Assert.ThrowsAsync<InvalidOperationException>(() => Run("play_new", new { gameId }));
    }

    [Fact]
    public async Task BuiltInEmulatorsAreReportedPerFormat()
    {
        var status = await Run("emulator_status");
        Assert.True(status.GetProperty("available").GetBoolean());
        Assert.True(status.GetProperty("adapters")[1].GetProperty("available").GetBoolean()); // melonDS
        device.DsBuiltIn = false;
        Assert.False((await Run("emulator_status")).GetProperty("adapters")[1].GetProperty("available").GetBoolean());
    }

    [Fact]
    public async Task ADsGameIsIdentifiedAndPlaysThroughTheSameReview()
    {
        Pick("platinum.nds", Fixtures.PlatinumHeader());
        var gameId = (await Run("add_game")).GetProperty("id").GetString();
        Assert.Equal("Platinum", Assert.Single((await Run("game_library")).EnumerateArray()).GetProperty("game").GetString());
        device.PlayedSave = Enumerable.Repeat((byte)0xFF, 0x80000).ToArray();
        Assert.Equal("none", (await Run("play_new", new { gameId })).GetProperty("outcome").GetString());
        Assert.Empty((await Page("state")).GetProperty("saves").EnumerateArray());
    }

    [Fact]
    public async Task NoEmulatorIsReported()
    {
        device.Emulator = false;
        var status = await Run("emulator_status");
        Assert.False(status.GetProperty("available").GetBoolean());
        Assert.All(status.GetProperty("adapters").EnumerateArray(), a => Assert.False(a.GetProperty("available").GetBoolean()));
    }

    [Fact]
    public async Task ExportSucceedsOnlyAfterTheUserSavesIt()
    {
        var saveId = await ImportEmerald();
        device.SaveExport = false;
        Assert.Equal(JsonValueKind.Null, (await Run("export_save", new { saveId, suggestedName = "Emerald.sav" })).ValueKind);
        device.SaveExport = true;
        var result = await Run("export_save", new { saveId, suggestedName = "My/Emer:ald.sav" });
        Assert.Equal("MyEmerald.sav", result.GetProperty("filename").GetString());
        Assert.Equal(Fixtures.Emerald(true).Length, device.Exported!.Length);
        Assert.False(File.Exists(device.ExportPath)); // the staged copy is removed once the sheet closes
        Assert.Equal("Atlas save.sav", Path.GetFileName((await Run("export_save", new { saveId, suggestedName = "..sav" })).GetProperty("filename").GetString()));
    }

    [Fact]
    public async Task UpdateReplacesTheCopyOnlyAfterConfirming()
    {
        var saveId = await ImportEmerald();
        Pick("emerald-played.sav", Fixtures.Emerald(false));
        var review = await Run("prepare_save_update", new { saveId });
        Assert.Equal(1, await Boxed(saveId));
        Assert.Equal(1, review.GetProperty("boxedBefore").GetInt32());
        Assert.Equal(0, review.GetProperty("boxedAfter").GetInt32());
        await Run("confirm_save_update", new { token = review.GetProperty("token").GetString() });
        Assert.Equal(0, await Boxed(saveId));
    }

    [Fact]
    public async Task GamesAreCheckedKeptOnceAndIdentified()
    {
        Pick("Pokemon FireRed.gba", Fixtures.FireRedHeader());
        Pick("copy.gba", Fixtures.FireRedHeader());
        Pick("notes.txt", "hello"u8.ToArray());
        var first = await Run("add_game");
        await Run("add_game");
        await Assert.ThrowsAsync<InvalidOperationException>(() => Run("add_game"));
        var library = await Run("game_library");
        var game = Assert.Single(library.EnumerateArray());
        Assert.Equal("FireRed", game.GetProperty("game").GetString());
        Assert.Equal(first.GetProperty("id").GetString(), game.GetProperty("id").GetString());
        Assert.True(game.GetProperty("found").GetBoolean());
        Assert.Empty(game.GetProperty("saves").EnumerateArray());
        // The registry names files inside Atlas's data only, so a moved app container still finds them.
        Assert.DoesNotContain(root, File.ReadAllText(Path.Combine(root, "data", "device-config", "rom-library.json")));
    }

    [Fact]
    public async Task BundledArtIsServedFromTheMapOnly()
    {
        Assert.StartsWith("data:image/png;base64,", (await Run("pokesprite_icon", new { kind = "pokemon", key = "25:0:0" })).GetString());
        Assert.Equal(JsonValueKind.Null, (await Run("pokesprite_icon", new { kind = "pokemon", key = "906:0:0" })).ValueKind);
        Assert.Equal(JsonValueKind.Null, (await Run("pokesprite_icon", new { kind = "../map", key = "x" })).ValueKind);
        Assert.StartsWith("data:image/", (await Run("game_icon", new { game = "FireRed / LeafGreen" })).GetString());
        var sprite = await Run("pokemon_sprite", new { species = 133, form = 0, shiny = false, gender = 0 });
        Assert.True(sprite.GetProperty("exact").GetBoolean());
        Assert.True((await Run("sprite_pack_status")).GetProperty("configured").GetBoolean());
    }

    [Fact]
    public void PokeSpriteResolvesLikeTheDesktop()
    {
        var map = JsonDocument.Parse(File.ReadAllBytes(Path.Combine(Art, "pokesprite", "map.json"))).RootElement;
        Assert.Equal("pokemon/shiny/female/pikachu.png", ArtStore.Resolve(map, "pokemon", "25:1:1"));
        Assert.Equal("pokemon/eevee.png", ArtStore.Resolve(map, "pokemon", "133:0:1"));
        Assert.Equal("ribbon/cool-ribbon-master-hoenn.png", ArtStore.Resolve(map, "ribbon", "RibbonCountG3Cool:4"));
        Assert.Equal("origin/galar.png", ArtStore.Resolve(map, "origin", "Gen8Galar"));
        Assert.Equal("letsgoeevee", ArtStore.IconKey("240px-Let's_Go_Eevee_Icon"));
    }

    /// <summary>Writes the generated files used for the simulator check when ATLAS_FIXTURE_OUT is set; otherwise does nothing.</summary>
    [Fact]
    public void WritesSimulatorFixturesOnRequest()
    {
        if (Environment.GetEnvironmentVariable("ATLAS_FIXTURE_OUT") is not { Length: > 0 } output) return;
        Directory.CreateDirectory(output);
        File.WriteAllBytes(Path.Combine(output, "Generated Emerald.sav"), Fixtures.Emerald(true));
        File.WriteAllBytes(Path.Combine(output, "Generated FireRed header.gba"), Fixtures.FireRedHeader());
        File.WriteAllBytes(Path.Combine(output, "Generated Platinum header.nds"), Fixtures.PlatinumHeader());
    }

    /// <summary>Generated headers only: a decrypted 3DS card image and a GameCube disc, no game data.</summary>
    [Fact]
    public void Recognises_3DS_and_GameCube_games_from_their_headers_only()
    {
        var library = new GameLibrary(Path.Combine(root, "library"));
        var card = new byte[0x4400];
        "NCSD"u8.CopyTo(card.AsSpan(0x100));
        BitConverter.GetBytes(0x20u).CopyTo(card, 0x120); // game partition at 0x20 * 0x200
        "NCCH"u8.CopyTo(card.AsSpan(0x4000 + 0x100));
        BitConverter.GetBytes(0x0004_0000_0005_5D00ul).CopyTo(card, 0x4000 + 0x118);
        card[0x4000 + 0x18F] = 0x04; // not encrypted
        var file = Path.Combine(root, "x.3ds");
        File.WriteAllBytes(file, card);
        var x = library.Add(file);
        Assert.Equal(("Nintendo 3DS", "3ds", "X"), (x.Console, x.Format, GameLibrary.PokemonGame(x)));
        card[0x4000 + 0x18F] = 0;
        File.WriteAllBytes(file, card);
        Assert.Contains("encrypted", Assert.Throws<InvalidOperationException>(() => library.Add(file)).Message);

        var disc = new byte[0x2000];
        "GXXE01"u8.CopyTo(disc);
        new byte[] { 0xC2, 0x33, 0x9F, 0x3D }.CopyTo(disc, 0x1C);
        "Pokemon XD"u8.CopyTo(disc.AsSpan(0x20));
        var iso = Path.Combine(root, "xd.iso");
        File.WriteAllBytes(iso, disc);
        var xd = library.Add(iso);
        Assert.Equal(("GameCube", "iso", "XD: Gale of Darkness"), (xd.Console, xd.Format, GameLibrary.PokemonGame(xd)));
        "GZLE01"u8.CopyTo(disc);
        File.WriteAllBytes(iso, disc);
        Assert.Contains("Colosseum and XD", Assert.Throws<InvalidOperationException>(() => library.Add(iso)).Message);
    }

    /// <summary>Generated headers in each wrapped GameCube format (dolphin.rs disc_in); nothing else of a disc.</summary>
    [Fact]
    public void Colosseum_and_XD_are_found_in_every_GameCube_disc_format()
    {
        var inner = new byte[0x200];
        "GC6E01"u8.CopyTo(inner);
        new byte[] { 0xC2, 0x33, 0x9F, 0x3D }.CopyTo(inner, 0x1C);
        "Pokemon Colosseum"u8.CopyTo(inner.AsSpan(0x20));
        var ciso = new byte[0x8000];
        "CISO"u8.CopyTo(ciso);
        ciso[8] = 1;
        var tgc = new byte[0x8000];
        new byte[] { 0xAE, 0x0F, 0x38, 0xA2 }.CopyTo(tgc, 0);
        System.Buffers.Binary.BinaryPrimitives.WriteUInt32BigEndian(tgc.AsSpan(8), 0x8000);
        var packed = new MemoryStream();
        using (var z = new System.IO.Compression.ZLibStream(packed, System.IO.Compression.CompressionLevel.Optimal, true)) z.Write(inner);
        var block = packed.ToArray();
        var gcz = new byte[32];
        BitConverter.GetBytes(0xB10BC001u).CopyTo(gcz, 0);
        BitConverter.GetBytes((ulong)block.Length).CopyTo(gcz, 8);
        BitConverter.GetBytes((ulong)inner.Length).CopyTo(gcz, 16);
        BitConverter.GetBytes(0x4000u).CopyTo(gcz, 24);
        BitConverter.GetBytes(1u).CopyTo(gcz, 28);
        var files = new (string Name, byte[] Bytes, string Format)[]
        {
            ("colosseum.ciso", [.. ciso, .. inner], "ciso"),
            ("colosseum.tgc", [.. tgc, .. inner], "tgc"),
            ("colosseum.gcz", [.. gcz, .. new byte[12], .. block, .. new byte[0x200]], "gcz"),
        };
        foreach (var (name, bytes, format) in files)
        {
            var library = new GameLibrary(Path.Combine(root, "gc-" + format));
            var file = Path.Combine(root, name);
            File.WriteAllBytes(file, bytes);
            var game = library.Add(file);
            Assert.Equal((format, "Colosseum"), (game.Format, GameLibrary.PokemonGame(game)));
        }
    }

    /// <summary>A generated NSP header only: the game comes from the file name, as on desktop (eden.rs).</summary>
    [Fact]
    public void Recognises_a_Switch_game_by_its_file_name()
    {
        var library = new GameLibrary(Path.Combine(root, "switch"));
        var nsp = new byte[0x400];
        "PFS0"u8.CopyTo(nsp);
        var file = Path.Combine(root, "Pokemon Shield [0100ABF008968000].nsp"); // Sword's title ID, Shield's name: ambiguous
        File.WriteAllBytes(file, nsp);
        Assert.Contains("one game only", Assert.Throws<InvalidOperationException>(() => library.Add(file)).Message);
        file = Path.Combine(root, "Pokemon Shield.nsp");
        File.WriteAllBytes(file, nsp);
        var shield = library.Add(file);
        Assert.Equal(("Nintendo Switch", "nsp", "Shield"), (shield.Console, shield.Format, GameLibrary.PokemonGame(shield)));
        Assert.Equal("main", GameLibrary.SwitchSaveFile("Shield"));
        Assert.Equal("SaveData.bin", GameLibrary.SwitchSaveFile("Brilliant Diamond"));
    }
}
