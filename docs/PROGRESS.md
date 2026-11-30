# Progress

## Backup restore without duplication (2026-11-29)

Branch `claude/backup-restore` (from `main`). Roadmap item 2. A save's Saves tab now lists each backup with Restore…. The host previews it first (`preview_restore`, writes nothing), then `restore_backup` writes the backup's bytes as a journaled `backup-restore` operation through PKForge's whole-file path, which backs up the current copy first, so a restore can itself be undone. PKForge's backup store checks the hash when the backup is read.

A restore is refused when: the backup belongs to another save; the save is in a game session or the journal has a conflict; the save already matches; a Pokémon in the backup is now in the Bank, Released, released for good, or recorded in another save that still holds it (it would be owned twice); or a Pokémon Atlas placed in this save after the backup is not in it (it would be lost; move it to the Bank first). A retry after a lost response is a no-op. Interrupted restores settle from the file on disk, like updates.

Fixed in passing: updating from a played file that still holds a Pokémon you released in Atlas now gives a clear refusal (before, it failed looking up a save that does not exist).

Files: `services/Atlas.Sidecar/AtlasHost.cs`, allowlists in `apps/desktop/src-tauri/src/main.rs` and `apps/ios/Atlas.Mobile/HostGateway.cs`, `apps/desktop/src/{api.ts,screens/Game.tsx,App.test.tsx}`, tests `tests/Atlas.Sidecar.Tests/RestoreTests.cs`.

Verified: `npm run verify` (interface 49, host 65, iPhone host 33, Rust 55), generated saves only.

**Not verified:** not looked at on screen or in the native app; no real save; no iPhone screen for it (the iPhone host allows the commands). Pokémon caught in game after a backup, which Atlas never recorded, are replaced without a per-Pokémon warning (the dialog shows the boxed counts). Restoring a backup from before an event does not clear the event's history, so the event still cannot be activated again.

Next: decide the backward-transfer rule (owner's call), then the visual check of import and withdrawal.

## Steam Deck build on GitHub Actions (2026-11-29)

Branch `claude/steamdeck-build` (from `main`, PR #22). The owner asked for a Steam Deck version and chose GitHub Actions to build it, since `npm run build:steamos` needs a Linux x64 host. `.github/workflows/steam-deck.yml` runs on Ubuntu 22.04 (Tauri's AppImage baseline) for pull requests, pushes to `main` and on demand: `npm run verify`, then `npm run build:steamos`, keeping `Atlas_0.1.0_amd64.AppImage` (150 MB, includes the sidecar and `art/`) as a 14-day private workflow artifact, never a public release. `docs/STEAMOS.md` now explains downloading, installing, Add to Steam and 14 test steps on the Deck.

Two setup tests in `App.test.tsx` failed on later GitHub runs: the emulator install test clicked Next before the emulator list loaded (Next is disabled until then), and its leftover one-time "Offline" mock leaked into the first-run test. The test now waits for Next to be enabled and the first-run test resets the mock (reproduced by delaying the list: old test fails, new passes). This is likely the "melonDS setup test flake" noted earlier.

Verified: first GitHub run passed in 13 minutes (interface 48, platform and IPC tests, host 58, iPhone host 33, Rust 54, AppImage built). **Not verified:** the AppImage has not been downloaded or started anywhere; nothing has run on a Deck. Rust file dialogs use GTK (`rfd` default), which may not open in Gaming Mode; switching to the XDG portal is the likely fix if step 10 fails.

Next: the owner runs the test steps in `docs/STEAMOS.md` on their Deck and reports results.

## Game banners and Game Boy icons (2026-11-29)

Branch `claude/game-banners` (stacked on `claude/console-ui`, PR #20; merge that first). The owner listed SteamGridDB assets for banners and Game Boy icons, replacing the drawn scenery they found AI-looking.

Done: 38 banners in `art/game-banners` (resized to 1920x620 JPEG), 7 icons in `art/game-icons` (Red, Blue, Yellow, Gold, Silver, Crystal, Green), creators and sources in `docs/ASSET_SOURCES.md`. One table (`apps/desktop/src/gameArt.ts`) maps all 40 games to banner, crop and icon; "XD" is accepted as an alias. Banners show on Home and game/new-game pages. The drawn landscape is removed; "Living scenery" now describes only motion. Games without a banner show their colour and cover artwork. iPhone packaging copies banners once (through the web build).

Missing: **Sword and Shield banners** (assets 70573, 70574 were removed from SteamGridDB after a DMCA notice; nothing substituted). Ruby, Sapphire, Colosseum and XD have no icon (none was listed). Green's icon is stored but not wired: Japanese Green saves read as "Red / Blue".

Notes: Brilliant Diamond and Shining Pearl banners are minimalist uploads (a ball shape on black). The request asked to keep the "Apple Games/Arcade-inspired design"; the current console design from PR #20 was kept. The desktop bundle carries banners twice (web build and `art/` resources, about 7 MB extra).

Verified: `npm run verify` (interface 48, host 58, iPhone host 33, Rust 55). In a browser with stand-in data: all 40 banner crops at desktop width, Home at 1280x800 light, a game page dark, Home at 390px, a sample of icons. **Not verified:** the native app, an iPhone build or device, crops of individual banners at narrow widths, controller.

Next: owner reviews crops in the app; supply Sword and Shield banners if wanted.

## Atlas OS: console-style interface (2026-11-29)

Branch `claude/console-ui` (from `main`). Owner: the interface "reeks of AI"; make it feel like a console's OS, more playful and colourful. The sidebar became a status bar with a clock and a floating dock of coloured section bubbles; every section has its own colour on the wallpaper, title, tabs, chips and boxes; Home became a console home menu (spotlight follows the game you point at, game carousel, action bubbles, Bank meadow); Nunito is bundled as the interface font. No behaviour changed: same sections, names, controller L1/R1 and data. Follow-up (owner: "more cheeky bits, more handheld", then "the UI of the DS, not the shape"): a first try added a top-screen bezel, hinge, grilles and a power light; those were removed. Now: pixel font for labels, clock and date, a drifting grid wallpaper, blinking corner cursors on the chosen tile and box cell, stylus-tap sparkles, text-box tips and notices with a blinking ▼, rotating true tips on Home, and L/R shoulder buttons on the dock (checked in the browser). Later the owner asked to drop the tip box and the blurred banner: banners now show official artwork of each game's cover Pokémon (33 files from PokeAPI's sprites into `art/banners`, sources in `ASSET_SOURCES.md`) over the drawn landscape; Bulbagarden logos could not be downloaded (403), so titles stay text. The commit with the bezel briefly failed 5 setup tests because the R button was named "Next section"; it is now "R, following section" and all 43 pass.

Files: `apps/desktop/src/{styles.css,main.tsx,App.tsx,shell/Sidebar.tsx,screens/Home.tsx}`, `apps/desktop/package.json`, `package-lock.json`, `docs/{DESIGN.md,UI_DESIGN.md,THIRD_PARTY_NOTICES.md}`.

Verified: interface tests 43/43 (a first run failed the two melonDS setup tests, the same flake noted below; the re-run passed); Home, Games, Pokémon and Transfer at 1280x800 light and dark and Home at 700px in a browser with stand-in data. **Not verified:** the native app, Steam Deck/controller focus on the new dock and carousel, iPhone safe areas, and inner screens (game page, profile, setup, settings, events) were only covered by the shared styles, not looked at. `npm run verify` not run (interface-only change).

Next: owner looks at it in the app; then polish the inner screens in the same style.

## Event Center: historical ticket events (2026-11-29)

Branch `claude/event-center` (from `main`). The owner asked for the Event Center, which starts roadmap item 11.

Done: the Events screen lists a save's ticket events (PKForge `KeyItemEventService`: Crystal GS Ball, Gen 3 tickets, Gen 4 key items, Liberty Pass, ORAS Eon Ticket). Activating asks first, then the host writes only Atlas's managed copy, after a PKForge backup, as a journaled and recoverable `event` operation; it reopens the bytes first and refuses if the event does not read as ready or any Pokémon record differs. Refused: stale review, a save in a game session, an event already present, partly present, used or completed, or activated by Atlas before in that save. Azure Flute is listed as never released and cannot be activated. History is kept per save and says the event was recreated by Atlas. No Pokémon is created.

Files: `services/Atlas.Sidecar/{Events,AtlasHost,Storage}.cs`, `apps/desktop/src/{api.ts,App.tsx,styles.css,shell/Sidebar.tsx,screens/{Events,Library,Planned}.tsx}`, allowlists in `src-tauri/src/main.rs` and `apps/ios/Atlas.Mobile/HostGateway.cs`, tests `EventTests.cs`, `Events.test.tsx`.

Verified: `npm run verify` (interface 43, host 58, iPhone host 33, Rust 55); the screen at 1280x800 dark in a browser with stand-in data. One first run of the interface tests failed two unrelated setup tests; two later runs passed.

**Not verified:** no game has been played with an activated event, no real save, not in the native app or on iPhone, light mode and small windows. Generated host coverage is Emerald, Platinum, Black, Omega Ruby and Crystal; Ruby/Sapphire, FireRed/LeafGreen, Diamond/Pearl and HeartGold/SoulSilver rely on PKForge's tests. The wording about how and where each event was originally distributed was written from general knowledge and needs checking against a source. Region and revision are not checked beyond the save type. Diamond/Pearl Oak's Letter writes one variable fewer than Platinum (upstream could not source it).

Limits: undo is a backup restore (Saves tab), no Mystery Gift cards, no Gen 7+ events.

Next: owner plays one activated event on a copy of a save; then Mystery Gift cards (PKForge `MysteryGiftSlotService`) if wanted.

## A moved game file no longer lists the game twice (2026-11-29)

Branch `claude/moved-game-files` (from `main`). Owner report: Pokémon Black appeared twice after its file moved. `saves_using` only matched saves to files that still existed, so a missing file showed as a second game with no save. A missing file now keeps its saves, and when the library record moves to a new file (re-added, or chosen on the game page) saves linked to the old path follow. Files: `apps/desktop/src-tauri/src/{launcher.rs,game_library.rs}`. Verified: `npm run verify`, Rust tests with generated headers. Not checked in the app.

## Eden multicore tip on Apple Silicon (2026-11-29)

Branch `claude/eden-multicore-tip`. The owner's Eden v0.2.1 crashed loading Legends: Z-A on an M2 Mac: `assert !is_executing`, then SIGSEGV in dynarmic's translator, matching eden-emulator/Issue-Reports#636 (open). Turning off Multicore CPU Emulation fixed it (owner confirmed). Settings > Emulation > Switch setup now says so on Apple Silicon Macs; Atlas does not change the setting. Remove or revisit the tip when the pinned Eden version changes.

Verified: `npm run verify` (interface 41, host 49, iPhone host 33, Rust 55). The tip was not looked at on screen.

## Desktop parity with iPhone, and Codex's interface checks (2026-11-29)

Branch `claude/desktop-parity` (from `claude/ios-emulators`). Owner request: everything on iPhone also on desktop, except what only makes sense on a phone, then merge all pull requests.

Added to desktop: Switch firmware from a `.zip` (a second button, since system dialogs cannot offer a folder or a file at once; unpacked into a scratch folder that is removed, links refused); a new game whose save memory was never written (all `0xFF` or zero) reports no save; a game file chosen for a save also joins the library, unless it already holds another file of that game.

Left on iPhone only: touch controls, the sideways Screens layouts (melonDS and Azahar have their own on desktop), JIT/StikDebug notices, reading the installed Switch firmware version (desktop shows the file count), and the Files picker and export sheet.

Brought in `codex/interface-checks` (was uncommitted; copied, that worktree is untouched): setup shows loading and a Retry action and holds Next until its check succeeds; narrow and short windows wrap and scroll. Where its text and tests predated one-click install, the newer wording was kept.

Verified: `npm run verify` (interface 39, host 49, iPhone host 33, Rust 55, IPC and platform tests), generated stand-ins only. **Not verified:** nothing was checked on screen or in the native app; no real firmware `.zip`; `.zip` unpacking on Windows and Linux; the iPhone app was not rebuilt.

## Every GameCube disc format (2026-11-29)

Owner request. Colosseum and XD are recognised in all formats Dolphin opens for GameCube: `.iso`, `.gcm` and `.nkit.iso` (plain), `.rvz` and `.wia` (header at 0x58), and now `.ciso` (block 0 at 0x8000), `.tgc` (after its own header) and `.gcz` (block 0 decompressed with zlib; `flate2` is now a direct dependency, already in the lock through tauri). On the Mac (`dolphin::disc_in`, used by the library, Play and setup's folder scan) and on iPhone (`GameLibrary.DiscHeader`, also used by the Dolphin core for the save's region). Verified with generated headers in each format: Rust 54, iPhone host 33. Not verified with real disc images in the new formats.

## One entry per game: imported saves join their game file; Play on iPhone (2026-11-29)

Branch `claude/ios-emulators`. Owner request: an imported save should appear under its game, not as a second version of it. On the Mac (`launcher::link_unlinked`, run when the library is listed) and on iPhone (`GameLibrary.LinkUnlinked`, after imports and when listing), a save that plays from no game file is linked to the one library game for the same game (names compared loosely: "FireRed / LeafGreen", "XD" and "XD: Gale of Darkness"). Two files for that game, or none, leave it unlinked. iPhone keeps links in `device-config/save-games.json`; a new playthrough links to the game it started from.

iPhone now plays a linked save (`play`): the host opens a session with a copy of the save, the game runs from it, and the result returns through `session_finish` (refused results stay open for `finish_session`/`discard_session`). Switch saves still only start new games on iPhone. Sideways two-screen layouts (Screens button: side by side, large top, large touch screen) and a touch-mapping fix for letterboxed lower screens are in the same build.

Verified: `npm run verify` (interface 36, host 49, iPhone host 30 with two new linking tests, Rust 53). Not verified on the phone: the layouts, touch, Play of a linked 3DS save (an imported 3DS save from elsewhere may lack the game's format record).

## iPhone 3DS crash (2026-11-29)

The owner's first 3DS run on the phone crashed (report `Atlas.iOS-2026-11-28-212858.ips`, iOS 27.2.1, from the build without the memory entitlement). `SIGSEGV` at an address outside every mapped region, on several `SwRenderer workers` threads at once, inside Azahar's software rasterizer while the main thread waited in `retro_run`. So the game was running and Atlas's options worked (the software renderer was chosen); the fault is in the prebuilt core, which is stripped, so the function is unknown. The core offers only Software and Vulkan.

Owner chose Vulkan. `apps/ios/Atlas.iOS/Emulation/LibretroVulkan.cs` is the frontend half of libretro's Vulkan rendering (hardware render callback, context negotiation versions 1 and 2, render interface version 5) over the MoltenVK that ships inside `RyujinxLibrary.framework`. Each frame Atlas submits the core's command buffers and waits, copies the image to a CPU buffer and shows it through the same two-screen split. Azahar now asks for Vulkan when MoltenVK is in the build, otherwise software. Builds and passes `npm run verify`; **not run on the phone** (it was not reachable over the cable). On the phone (2026-11-29): Azahar chose Vulkan (`citra_graphics_api = Vulkan`), the device came from the core's negotiation, and X booted to its save check, which said the save was corrupted. Cause: the crashed software session had created a save, and Atlas moved only `main` aside, leaving the game's format record. Fixed: a new game sets the whole title folder aside. Core folders also moved from Documents (shown in Files) to Library/Application Support. Not yet verified: a new game reaching gameplay, picture correctness, speed, a save coming back.

## iPhone Switch: built into the app, not yet run (2026-11-29)

Branch `claude/ios-emulators`. Owner chose MeloNX (Ryujinx for iOS, GPL-3.0) for Switch; Eden has no iOS build. Done without the phone, so **nothing Switch-related has run on a device.**

- `apps/ios/ryujinx/build.sh` fetches MeloNX at commit `23e5e6e6` into `.local/vendor/MeloNX`, builds `Ryujinx.Library` (NativeAOT, ios-arm64) with .NET 11 rolling forward from MeloNX's .NET 10 pin, and wraps it as `RyujinxLibrary.framework` with MeloNX's iOS `libMoltenVK.dylib` beside it (the engine loads it by name from its own folder). Run it once before a device build; the app build includes the framework only when it exists.
- `apps/ios/Atlas.iOS/Emulation/SwitchPlayer.cs`: the engine's C interface, a field-for-field copy of its `OptionsNative` with MeloNX's defaults, a `CAMetalLayer` view, Atlas's touch controls as a Pro Controller (the D-pad also tilts the left stick), Done calls `stop_emulation`. Landscape only.
- Switch setup on iPhone reuses the Settings section: Add keys (`prod.keys` into the engine's `Documents/system`) and Add firmware (a `.zip`, through the engine's `install_firmware`). The engine keeps its data in Documents, which Files shows.
- Library: `.nsp`/`.xci` recognised by header and the game's name or title ID in the file name (as desktop). Start New Game only; afterwards Atlas takes the one save file named for the game (`main`, `savedata.bin`, `SaveData.bin`) written under `bis/user/save/*/0/` during the session, then the usual review.
- Entitlement `com.apple.developer.kernel.increased-memory-limit` (`Atlas.iOS/Entitlements.plist`); the free profile accepted it (now valid to 2026-12-06).
- Build fix: mGBA and melonDS libraries are now built when missing (the target also runs before `ResolveNativeReferences`).

Verified: `npm run verify` (interface 36, host 49, iPhone host 29 with a Switch file-name test, Rust 52); device build signed with the engine and entitlements; simulator build. **Not verified:** JIT through StikDebug on iOS 27; that the engine starts, finds MoltenVK, draws to the layer, takes input or plays sound; firmware `.zip` install; where saves land; in-game videos (MeloNX's FFmpeg libraries are not bundled).

JIT on TXM devices (2026-11-29): MeloNX's engine gets JIT memory through `BreakpointJIT.framework` (MeloNX's, now bundled and linked) and the debugger's script, and reads `HAS_TXM` and `DUAL_MAPPED_JIT` from the environment once. Atlas now sets them as MeloNX does (iOS 27: TXM on A13 and later), preloads MoltenVK by full path, and checks `CS_DEBUGGED` plus `init_dualmapping` before starting; without JIT the player explains and starts nothing. StikDebug must run MeloNX's script for Atlas's bundle ID.

Owner's phone (2026-11-29): StikDebug 3.2.2 is sideloaded under the owner's free Apple ID as `io.github.legalfishing1298.stikdebug` (re-signed from the GitHub release, checksum checked) and paired with iDevice Pair. SDL3 and FFmpeg from MeloNX are bundled (the engine aborted without SDL3 and without `SDL_SetMainReady`). Keys and firmware (a folder, read in place) are installed. JIT worked once the owner turned on Airplane Mode before enabling it in StikDebug. The JIT message now says which check failed.

First Switch runs (Legends: Z-A, 2026-11-29): the owner's first `prod.keys` lacked `key_area_key_application_16` (older than the firmware; redumped). StikDebug runs `universal.js` for an app only when it is assigned (long-press the app, Assign Script); without it the engine hung at the JIT allocation. With it, JIT memory, Vulkan on the A20 Pro GPU (MoltenVK 1.4) and the swapchain all start, then the first guest thread faults: `SIGBUS`, instruction abort (translation fault) executing JIT code in a 128 MiB shared region whose pages are `---/rwx`; reported by Atlas's CoreCLR handler. Unknown whether Ryujinx's own fault handler should have taken it (two runtimes in one process) or the page was never prepared. Done before the game window exists crashes inside the engine (`WindowBase.Exit`, `Device` is null). Atlas's console is kept in `Library/Caches/console.log`.

Comparison (2026-11-29): the official MeloNX 2.5 (codeberg.org/Altrew/MeloNX release, re-signed as `io.github.legalfishing1298.melonx` with the increased memory limit only) also fails on the owner's phone: it aborts on an engine exception about 11 s after opening, before the game starts, and writes no log. MeloNX's last source is from July, before iOS 27. Atlas with the software page table (memory mode 0) did not fault but returned at once with no engine log; reverted to host mapped (2).

**Switch on iPhone is paused.** Everything Atlas-side is built (engine, player, JIT setup, SDL, keys and firmware, library, saves). Resume when MeloNX or StikDebug ships support for iOS 27 on A20; first check whether the official MeloNX runs a game.

## iPhone: 3DS and GameCube cores, first install on the owner's phone (2026-11-28, not yet played)

Branch `claude/ios-emulators` (from `claude/recover-new-game`). Owner request: every emulator in the iPhone app.

- Installed on the owner's iPhone 18 Pro Max (iOS 27.2.1) with a free Apple ID. Signing was set up from the command line: a throwaway project in `.local/signing` built with `xcodebuild -allowProvisioningUpdates -allowProvisioningDeviceRegistration` made the certificate and the 7-day profile (expires 2026-12-05). Atlas opens and stays running.
- Atlas is now a small libretro frontend (`apps/ios/Atlas.iOS/Emulation/LibretroCores.cs`): software rendering, legacy core options, joypad and pointer input. Cores are bundled as signed frameworks.
- 3DS: Azahar's official iOS core 2127.0.1 (`apps/ios/azahar/fetch.sh`, GitHub SHA-256). Both screens, touch on the lower one; the save is `main` on the emulated SD card, as on desktop.
- GameCube: libretro's Dolphin iOS nightly plus Dolphin's `Sys` folder (`apps/ios/dolphin/fetch.sh`, sums recorded here, since the buildbot keeps only the latest). Software renderer and cached interpreter; slot A as a GCI folder; the save is the disc's one `.gci`.
- The iPhone library recognises decrypted X to Ultra Moon files and Colosseum/XD discs (up to 4 GiB and 2 GiB). Add Game offers them only when the core is in the build (not in the simulator).
- Switch: not possible yet. Eden has no working iOS build and no libretro core exists.

Verified: `npm run verify` (interface 36, host 49, iPhone host 28 with a new 3DS/GameCube header test, Rust 52); device build signed and installed. **Not verified:** no 3DS or GameCube game has been run; speed (both run without JIT, Dolphin with its software renderer, likely slow); whether Azahar's software renderer is chosen; where each core actually puts its SD card or memory card; whether Dolphin honours the GCI-folder setting; sound; controls by eye. Logs start with `[Atlas player]`.

Next: owner adds a decrypted 3DS game and a Colosseum/XD disc on the phone and tries Start New Game; fix from the device log.

## One-click install for all five emulators (2026-11-28, no real install yet)

Branch `claude/recover-new-game` (PR 13, based on `feature/eden`). Owner decision: setup installs the emulators itself, Eden included (this replaces "Atlas neither links to nor downloads Eden"). Setup > Emulators has Download on each and Install all, with one confirmation listing every file, source, size and check. macOS and Windows: pinned files for mGBA, melonDS, Dolphin, Azahar and Eden. Linux/Steam Deck: Flathub for all but Eden, which is an AppImage in the user's folder (its Flatpak is not wired for Atlas's private folder). Linux without Flatpak has no Dolphin download. Quarantine and never-overwrite are unchanged.

Verified: `npm run verify` (interface 36, host 49, iPhone host 27, Rust 52). **Not verified:** no emulator was actually downloaded or installed; unpacking the Azahar, Dolphin and Eden packages, Windows, Linux, Steam Deck and the screen by eye are all unchecked. Eden and Dolphin Windows are checked by size only. Nintendo had Eden's GitHub releases removed (DMCA, 2026): review before wider distribution. Codex's `codex/interface-checks` also edits `Setup.tsx`; expect a conflict.

iPhone: not possible to download emulators (iOS forbids it); cores must be compiled in.

**Found on macOS:** Eden installs but macOS says it is "damaged". The release is ad-hoc signed and its seal fails (`CFBundleExecutable` is empty), and Atlas keeps the quarantine mark, so there is no "Open Anyway". Atlas does not remove the mark; whether to is the owner's choice. The install message now says this. Development builds keep data in each worktree's `.local/development`, so removing a worktree removes its collection, keys and saves.

Next: owner decides about Eden's quarantine mark, then opens each app once and plays.

## A cancelled new game's save can be reviewed again (2026-11-28)

Branch `claude/recover-new-game`, cut from `feature/eden` (which is not merged), so merge Eden first. Cancelling a new game's first-save review used to leave the file in `new-games/` with no way back. The game's page now lists "Saves not added yet" with Review…, which reopens the usual Add save review. Only that game's folders are offered; saves Atlas already holds, empty files and files it cannot read are left out. Nothing is added until confirmed, and no file is removed. A 3DS or Switch save added this way keeps its card, as before.

Files: `apps/desktop/src-tauri/src/{new_games.rs,launcher.rs,main.rs}`, `apps/desktop/src/{api.ts,App.tsx,App.test.tsx,screens/{WaitingSaves,NewGame,Game}.tsx}`.

Verified: `npm run verify` (interface 35, host 49, iPhone host 27, Rust 52), generated stand-ins only. The first-run setup interface test failed once during a full run and passed in later runs. **Not verified:** the list on screen or in the native app, and a real new game cancelled and reviewed again. There is no way to remove a listed save yet.

Next: owner tries it with a new game (start, save, quit, cancel, Review…).

## Handoff: Eden adapter for the Switch games (2026-11-28, experimental)

**Branch:** `feature/eden`, cut from `main` after pull request 12. Pushed, not merged, no pull request. Worktree used: `.local/worktrees/emulator-expansion`.

**Done.** Owner decision: the player may add keys and firmware from their own console. Atlas runs a private Eden (copy of the app on macOS and Windows; its own folder on Linux) under the Atlas data folder. Settings > Emulation has Add keys (`prod.keys`, plus `title.keys` beside it), Add firmware (folder of `.nca`), and Open Eden (makes the profile; map controls; install game updates). Keys and firmware are only copied there: never downloaded, shown, logged, exported or synced. Atlas neither links to nor downloads Eden. Each playthrough has its own save folder; the main save file goes in before play and returns through the usual session checks. Covers Let's Go, Sword/Shield, BD/SP, Legends: Arceus, Scarlet/Violet and Z-A. Switch game files cannot be read inside, so `.nsp`/`.xci` are recognised by game name or title ID in the file name; a new game is confirmed by which title saves.

Files: `apps/desktop/src-tauri/src/{eden.rs,launcher.rs,azahar.rs,game_library.rs,setup.rs,main.rs}`, `apps/desktop/src/{games.ts,api.ts,App.tsx,screens/{EdenSetup,Preferences,AddGame,Library,Setup}.tsx}` and tests.

**Verified:** `npm run verify` (interface 34, host 49, iPhone host 27, Rust 50), generated stand-ins only, including a stand-in program in place of Eden.

**Not verified:**
- Eden has never been run with this: no launch, keys, firmware, profile, save loading, new game, controls or gameplay, on any system. The screens were not looked at.
- Title IDs for Sword and Violet are from memory; Shield was confirmed on Nintendo's shop page, the rest from a summarised reading of switchbrew's title list.
- Save file names (`savedata.bin`, `SaveData.bin`, `main`) are not checked against a running game. Games with backup files keep them in the playthrough folder; Atlas manages only the main file.
- Transfers for Switch games: only Brilliant Diamond has generated-save coverage.
- iPhone: the Switch row is hidden by the existing filter, but the iPhone app was not built.
- Nintendo had Eden's GitHub releases repository taken down (DMCA, 2026). Review before wider distribution.

Eden facts used (read from source tag `v0.2.1`, git.eden-emu.dev): portable `user` folder beside the program or in the working directory (macOS changes to the app's folder); `config/qt-config.ini` `[Data%20Storage] save_directory`; saves at `<save_directory>/user/save/0000000000000000/<profile id reversed, hex>/<title id>/`; profile in `nand/system/save/8000000000000010/su/avators/profiles.dat`; firmware in `nand/system/Contents/registered`; arguments `-f -g <game>`.

**Next step for Eden compatibility:** the owner runs it once on macOS with their own keys, firmware and one game, using a copy of a save: Add keys, Add firmware, Open Eden and quit, then Start New Game and, separately, an imported save. Check that the save appears where `eden.rs` expects it. Fix from what is seen, confirm the Sword and Violet title IDs, then record the steps in `EMULATOR_MANUAL_TESTS.md` and update `UPSTREAM.md`, `SECURITY.md`, `COMPATIBILITY.md`, `ROADMAP.md` and `README.md`, which have **not** been updated for Eden yet.

## Dolphin, Azahar and the iPhone app combined (2026-11-28)

`main` (pull request 11) merged into `feature/ios-app` before merging pull request 10. On iPhone the GameCube and 3DS rows are hidden and their saves read "Play not on iPhone yet". Verified: `npm run verify` (interface 32/32, host 49/49, iPhone host 27/27, Rust 44/44) and catalog 3/3. The iPhone app itself was not rebuilt or run after combining.

## iPhone: melonDS built in, phone layout fixes (2026-11-28)

Branch `feature/ios-app` (PR 10). melonDS 1.1 (new submodule `upstream/melonDS`, GPL-3.0, unmodified) is compiled into the iPhone app with its interpreter only (iOS forbids JIT) and Atlas's own C front end (`apps/ios/melonds`). The player now drives either core through `IGameCore`: DS shows both screens (stacked upright, side by side sideways), the lower one takes touch, and the pad has X/Y. Controls have a faint dark backing so they read on bright scenes; upright, they sit in a reserved area below the picture. Also: game page panels and the Home banner stack on phone widths, iOS no longer zooms the page when a search field is focused, the iPhone never says an emulator is "not installed", and the iPhone app starts without the desktop setup wizard (nothing in it applies on iPhone).

Verified: bridge 27/27 (new: DS identified and played through the same review; per-format emulator report), interface 28/28, `npm run verify`; simulator: generated header-only DS file starts with both screens and Done adds nothing; LeafGreen still plays. melonDS builds for `ios-arm64`.

**Real DS game (owner-supplied Pokémon Black, Japanese DSi-enhanced, copy in the simulator, with authorization):** boots through the 3D intro and title on both screens, Start/A/D-pad drive the menus, New Game reaches Professor Juniper; **the owner confirmed lower-screen touch works**; 59–60 frames per second in the simulator (debug-build log `[Atlas player] … frames/s`).

Not verified: DS speed on a real iPhone (interpreter, phone CPU), DS sound, a DS in-game save coming back through review.

## iPhone app, first milestone (2026-11-28)

Branch `feature/ios-app`. Owner request: Atlas on their own iPhone, installed from Xcode with a free Apple ID. Decision (recorded in `UPSTREAM.md`): a .NET for iOS app (UIKit + WKWebView), not MAUI and not Tauri iOS. The desktop interface is reused unchanged except for a native bridge in `api.ts` (desktop still uses Tauri `invoke`) and honest iPhone wording (no setup wizard or fullscreen toggle; Atlas keeps its own copy of a game, since iOS opens only copies).

Files: `apps/ios/{Atlas.Mobile,Atlas.iOS,mgba}`, `tests/Atlas.Mobile.Tests`, `upstream/mgba` (new submodule, 0.10.5), `apps/desktop/src/{api.ts,api.test.ts,App.tsx,games.ts,screens/AddGame.tsx,screens/Preferences.tsx}`, `scripts/verify.mjs`, `package.json`.

Runs in the iOS 27.2 simulator (iPhone 17), checked on screen with generated fixtures: the interface loads from the app bundle; Import a Save through the Files picker (review first, nothing added before Add; cancelling adds nothing); boxes read by PKForge in process; deposit, withdraw and release each after the host's review, with backups and journal entries on disk; bundled cover art and PokéSprite icons; Add Game identifies a FireRed header and the owner's LeafGreen. **Gameplay:** with the owner's authorization, their LeafGreen ROM (a copy in the simulator) ran on the built-in mGBA: intro, title, Start and A verified with the touch controls; full-height picture with see-through controls; Done with no in-game save added nothing.

Verified: interface 28/28 (4 new bridge tests), iPhone bridge 26/26 over the real host (import, read, deposit, withdraw, release, export only after saving, update, refused methods, game library, new game save reviewed before it is added), `npm run verify`. mGBA's core also compiles for a device (`ios-arm64`).

Not verified: anything on a real iPhone (signing, Release AOT with PKHeX reflection, speed, sound); sound in the simulator (not audible to the agent); an in-game save from a new game coming back through review on screen (unit-tested only); Export and Update from file on screen. Startup takes about 10–15 s in the Debug simulator build with a blank screen.

Gaps: Play for an imported save is refused on iPhone (needs host sessions like desktop, next); DS (melonDS) not built in; no game controller support in the player; no save states; the interface is the desktop layout (works best in landscape); a game's file is copied into Atlas's data (iOS requires it).

Next: owner installs on the phone (`apps/ios/README.md`); then Play for imported saves through `session_start`/`session_finish`, melonDS, controllers, and a phone layout.

## Azahar adapter for Pokémon X to Ultra Moon (2026-11-28, experimental)

Branch `feature/emulator-expansion`, requested by the owner.

Decrypted 3DS game files (`.3ds`, `.cci`, `.cxi`) can be added to the library; encrypted files and other 3DS games are refused, and Atlas handles no keys. Atlas runs a private Azahar (a copy of the app on macOS and Windows; its own folder on Linux) whose settings keep mapped controls and point at an SD card per playthrough. The save goes onto that card as `main` and comes back through the usual session checks. A different save already on the card is kept under `previous`. A new game's card, including what the game formats itself, stays with the playthrough once the save is added. Atlas finds or locates Azahar and links to its site; it does not download it.

Files: `apps/desktop/src-tauri/src/{azahar.rs,launcher.rs,game_library.rs,setup.rs,main.rs}`, `apps/desktop/src/{games.ts,games.test.ts,api.ts,App.tsx,screens/{AddGame,Library,Preferences}.tsx}`.

Verified: `npm run verify`, interface 27/27, host 49/49, Rust 44/44, including a stand-in program that reads the private settings and writes to the card. Generated headers and saves only.

**Not verified: Azahar itself has never been run with this.** The main open risk: for a save imported from elsewhere, Atlas puts `main` on a card the game never formatted (no format record beside it). Whether each game then loads it is unknown; Atlas's copy is not at risk, because anything the game does returns through the same checks. Also unchecked: controllers, Windows, Linux, Steam Deck, the screens by eye. The iPhone branch needs to hide the 3DS row when merged.

Limits: the save must be a decrypted `main` (as Checkpoint or JKSV export it); ORAS and later extra data stays on the card and is not in Atlas's backups; large 3DS files are identified by their first 16 MiB and length.

Next: owner's Azahar and Dolphin tests.

## Dolphin adapter for Colosseum and XD (2026-11-28, experimental)

Branch `feature/emulator-expansion`. Owner chose Dolphin as the next emulator.

Colosseum and XD disc images (`.iso`, `.gcm`, `.rvz`, `.wia`) can be added to the library; `.gci` saves are found by setup's folder scan. Play and Start New Game run Dolphin on the disc where it is, with an Atlas-owned Dolphin settings folder (controls mapped there are kept) and a memory card folder per session. The save goes onto that card, and afterwards comes back through the same checks as every session. A different region, a save that is not a `.gci`, or a card with a missing, doubled or half-written save changes nothing. Atlas finds or locates Dolphin and links to its site; it does not download it. The player's own Dolphin settings and cards are not read.

Files: `apps/desktop/src-tauri/src/{dolphin.rs,launcher.rs,game_library.rs,setup.rs,main.rs}`, `apps/desktop/src/{games.ts,games.test.ts,api.ts,App.tsx,App.test.tsx,screens/{AddGame,Library,Preferences,Setup}.tsx}`.

Verified: `npm run verify`, interface 26/26, Rust 35/35 including a stand-in program that writes to the session card. Generated disc headers and saves only.

**Not verified: Dolphin itself has never been run with this.** No disc, no gameplay, no controller, no Windows, Linux or Steam Deck, and the interface was not looked at on screen. Follow `EMULATOR_MANUAL_TESTS.md` before calling it working. Quit Dolphin (not just the game) to return to Atlas. The iPhone branch needs to hide the GameCube row when merged.

Next: owner's Dolphin test, then Azahar if wanted.

## Save format coverage and a Gen 1 duplication fix (2026-11-28)

Branch `feature/emulator-expansion`, from `origin/main`.

**Fault fixed:** in Red, Blue and Yellow, a deposit or release that emptied the current box reported success while the Pokémon stayed in the save, if the player had never changed boxes in game (PKHeX does not write that list; see `UPSTREAM.md`). That left two copies. The host now reopens the bytes it is about to write, counts boxed Pokémon and refuses the move if the count is wrong, for every format. If a Pokémon was deposited from or released from a Red/Blue/Yellow save before this fix, check that save for it.

**Coverage:** new generated-fixture tests deposit, return, export and reopen Crystal, Colosseum and XD (`.gci`), Black, Black 2, X, Omega Ruby, Sun, Ultra Sun and Brilliant Diamond, plus Gen 1. The compatibility catalog marks these as verified on generated saves only. Not covered: Sword/Shield, Legends: Arceus, Scarlet/Violet, Legends: Z-A and Let's Go (generated blanks cannot be reopened), Gold/Silver, and moves between these games.

Files: `services/Atlas.Sidecar/{AtlasHost,CompatibilityCatalog}.cs`, `tests/Atlas.Sidecar.Tests/{FormatTests,GameBoyTests}.cs`, `tests/Atlas.Compatibility.Tests/CatalogTests.cs`.

Verified: host 49/49, catalog 3/3, `npm run verify`. With the new check removed, both Gen 1 refusal tests fail. No gameplay validation and no real save used.

Next: the owner chose Dolphin (above).

## Denser, more colourful Home with cover-art banner (2026-11-28)

Branch `feature/home-color`. Owner request: less open space, more colour, real art in the top element. The banner now uses the featured game's own cover from `art/game-icons` (blurred background plus a sharp tilted cover), falling back to the drawn landscape when a game has none; no new artwork was added (no map art exists in the repository). The greeting and playthrough dots moved into the banner; the library sits in a tinted panel beside the Bank and colour-coded quick actions; the featured game's colour washes the top of the page. Verified: interface 24/24, `npm run verify`; browser check at 1280×800, light and dark, Emerald (photo cover) and HeartGold (pixel cover). Not checked in the native window.

## Release, restore and empty (2026-11-28)

Branch `feature/release-pokemon`. Owner decisions: releases are recoverable, and work from the Bank and from save boxes. Release buttons are on the Pokémon screen's inspector, the Pokémon profile and the Transfer summary; the Pokémon screen's Released filter lists released Pokémon with Restore to the Bank and Delete for good (confirmed, cannot be undone). Save releases are previewed by the host and applied as the exact reviewed request, with a backup; nothing changes before Release is pressed. Protected Pokémon cannot be released.

Files: `services/Atlas.Sidecar/{AtlasHost,Identities}.cs`, `apps/desktop/src-tauri/src/main.rs` (allowlist), `apps/desktop/src/{release.tsx,api.ts,screens/Collection.tsx,screens/Profile.tsx,screens/Transfer.tsx,screens/Library.tsx}`.

Verified: host 35/35 (new: Bank release recoverable until emptied, protected refused, retry idempotent, purged Pokémon refused if it reappears; save release reviewed, backed up and restorable; interrupted save release and Bank release each end with exactly one copy), interface 24/24 (new: Bank release only after confirming, restore; save release applies the reviewed request), `npm run verify`.

Needs the owner's validation: releasing from a real save, then playing that save to confirm the Pokémon is gone in game and the save loads normally; restoring and moving it back. Releasing from a Gen 1–2 save (list-packed boxes) relies on PKForge's slot release order and has fixture coverage only for Gen 3.

## PokéSprite icons, ribbons, marks and origin (2026-11-28)

Branch `feature/wireframe-ui` (PR 5). Bundled PokéSprite `c5aaa61` under `art/pokesprite` with the owner's authorization, through `scripts/pokesprite-import.mjs` (explicit `map.json`). Box grids, Home, LivingDex and game pages use PokéSprite box icons for base forms and fall back to the sprite folder's exact file, then the name. The profile shows origin game, origin mark and current location as separate rows; earned ribbons and marks with names, descriptions and mark titles; the affixed title ("Leafy the Peckish"); ball and held-item icons. The Pokémon inspector and the Transfer summary show the same in compact form.

Backend (read-only, no upstream edits): `Describe` adds `originMark` (PKHeX `OriginMarkUtil`), `ballId`, `heldItemId`, `affixedRibbon` and `earned`. Fixed two existing faults found by the new fixture test: Gen 3 held items were named from the wrong list (Leftovers showed as Chilan Berry), and PKHeX's computed Gen 3 Memory ribbon counts were counted as earned ribbons.

Verified: host 29/29 (new: origin, ball, item and ribbons from a generated Emerald record), Rust 24/24 (new: mapping and every mapped file exists), interface 22/22 (new: only held ribbons, tiers, title and origin mark shown), `npm run verify`. Browser check at 1280×800 with stand-in data.

Needs the owner's validation: real Pokémon with ribbons, marks and origin symbols from actual saves (Gen 3 contest ribbons, a Gen 6+ or HOME-era record if any), the native window, dark mode of the origin symbol, and whether box icons read well at Steam Deck size. Missing coverage is listed in `ASSET_SOURCES.md` (Gen 9, alternate forms, three origin marks, 13 newer ribbons and marks).

## Production interface from the wireframe (2026-11-28)

Branch `feature/wireframe-ui`, cut from `feature/first-run-setup` (PR 4, not yet merged) so the setup wizard is kept. Replaces the rejected cartridge look with the "Trainer's PC" system in `DESIGN.md`.

Done: compact sidebar shell; Home (time-of-day greeting, game hero scene with its cover Pokémon, playthrough dots, library row, Bank sprites, quick actions); Games (console filters, search, grid/list, sort by name or recent, favourites kept on this device); game page (hero, Overview/Saves/Activity/Compatibility tabs with export, update, backups, new playthrough, other playthroughs, the `compatibility` catalog read-only); Add Game page (browse, drop, supported consoles with real emulator state); Pokémon storage (6×5 box with sliding box switch, shiny/protected filters, sort, inspector with favourite and protect toggles through `set_pokemon_notes`, View Profile); Pokémon profile (`pokemon_profile`: overview, radar stats with IV/EV table, moves, ribbons and marks, observed journey, notes); Transfer route header, inspector with types and View Profile, Poké Ball catch only after `apply_batch` succeeds; Settings tabs; LivingDex (species held in the Bank only) and Event Center (planned, nothing activatable). Shared art in `src/art.tsx`, game data in `src/games.ts`, sidebar in `src/shell/Sidebar.tsx`.

Verified: interface tests 19/19 (two new: celebration only after commit; console filter and planned Events). Visual check in the in-app browser at 1280×800 with generated stand-in data injected at runtime (`.local/preview/mock.js`, ignored): Home, Games, game page, Add Game, Pokémon, profile and journey, Transfer (dark), Settings. Not checked: the native Tauri window, 800×600 and 1920×1080, controller input, a real drop, real sprites from a user folder.

Follow-up (same branch): Transfer can choose several Pokémon (Cmd/Ctrl/Shift-click or Select Several for touch and controller) and stages them into the next free slots, still only staging. LivingDex is now real for the Bank: nine regional tabs, progress bar, owned species in colour, missing ones faded with their number, and a region-complete badge only when every species is held. Tests 21/21; checked in the browser at 800×600, 1280×800 and 1920×1080 with stand-in data.

Not done from the directive: folders/Smart Boxes in storage, multi-select on the Pokémon screen, box wallpapers, per-game playtime (the host does not record it), historical evolution sprites in the journey (no recorded data), ribbon artwork (none with known rights; a generic award icon is used), sounds, sync animation (sync does not exist), LivingDex forms and acquisition guides.

## DS validation and lockfile resolution

Compatibility worktree: ten Rust tests pass after adding DS header checksum,
ARM executable bounds, paired-save routing and mGBA argument regression coverage.
Header identifiers are family matching, not verified hack/region/revision evidence.
Manual test steps and installation limitations are in EMULATOR_MANUAL_TESTS.md.
melonDS 1.1 portable TOML settings were checked against upstream release source.
Homebrew's macOS cask is disabled for Gatekeeper failure; installation is blocked
pending a trusted release/source-build route, not gameplay testing.

The .NET lockfile difference was restore-profile churn: restoring with osx-arm64,
PublishSingleFile=true and SelfContained=true reproduced the committed lockfile
exactly. Locked restore and subsequent no-restore build passed. No lockfile change
is needed; one existing unused-local-function warning remains.

## Codex adapter checkpoint

The compatibility worktree now routes native launch commands through mGBA and
experimental melonDS adapters. Production React/style files are untouched.
Nine Rust tests passed. macOS melonDS portable configuration, DS game-code
matching, and normal-exit reconciliation are implemented but have no installed
emulator runtime evidence yet. Do not advertise melonDS as verified gameplay.
Remaining: actual melonDS run/save test, stronger DS header validation,
installation and other-platform isolation, then Azahar.

Last updated: 2026-11-27. Branch: `rebuild/pkforge-foundation` (not merged into `main`). Previous implementation: `archive/atlas-v1`, tag `atlas-v1-final`.

## PKForge foundation (done)

Decision: reuse PKForge's Domain, Engine and Infrastructure; new desktop host and interface. A full fork was rejected because `PKForge.App` is MAUI `net10.0-android`/`android-arm64` and MAUI has no Linux target. Keeping the old Atlas backend would have meant two ownership systems and two PKHeX versions.

Files: `upstream/PKForge` (submodule `c1d12b6`), `services/Atlas.Sidecar/{AtlasHost,Storage,Program}.cs`, `tests/Atlas.Sidecar.Tests/HostTests.cs`, `apps/desktop/src/{App.tsx,api.ts,styles.css}`.

Working: import a save into a managed copy; read boxes; deposit to the PKForge Bank; withdraw into a save with a conversion preview; same-generation and Emerald→Platinum→Emerald; PKForge backups and Pokémon History; interruption recovery.

## Evidence (2026-11-27)

- Upstream, unmodified on macOS with SDK 11 (`DOTNET_ROLL_FORWARD=Major`): Domain 1436/1436; Engine 1741/1741 in Release (19 PKHeX `Debug.Fail` failures in Debug). Android app not built (no workload).
- Atlas: `npm run verify` passed (9 host, 2 interface, 2 platform, 1 process, 9 Rust). Rerun after the final label fix is part of the commit step.
- Real save: a user-supplied FireRed save was recognised and read (14 boxes, no boxed Pokémon). On a temporary copy it received a generated Eevee and released it again; the original was unchanged. The copy was deleted. Do not use the user's save again without asking.
- Native app: opened on generated data; one deposit done through the interface. Import dialog, withdrawal dialog and light mode not visually checked. No gameplay check of any written save.

## Interface (done)

`apps/desktop/src`: sidebar-free home (original SVG landscape, compass, up to three real saves, Collection/Transfer/Activity), Games, Collection with inspector and search, Transfers with drag-to-review, Activity from the journal, Settings (appearance, sprite folder, about). Gamepad module restored from the archive. Fixed a sprite-folder bug (saved and loaded in different formats); removed unused 3D model and export commands.

Verified: `npm run verify`. Native app at 1280×800 on generated data: home (dark, light), games, collection and inspector, transfers, activity, settings, sprites from a local folder, drag Bank→save (stages, then confirmed and journaled) and save→Bank (stages, cancelled). Layout only, in a browser with stand-in data: 800×600 (fixed Transfers and inspector stacking) and 1920×1080.

Not checked: Add Save file dialog and import review in the new layout, choosing a sprite folder through the dialog, controller input, 1440×900, Windows/Linux/Steam Deck, search, gameplay of written saves.

On macOS a sprite folder inside Documents set without the folder dialog was not readable.

## Permanent identity (done)

`services/Atlas.Sidecar/Identities.cs`: identity survives deposit/withdraw and Gen 3↔4 conversion; duplicates are refused; old Bank records are adopted; journal recovery reapplies it. 12 host tests.

Limits: matching depends on PKForge's soul (PID, EC, trainer, ID) plus IVs and family. Not tested with Gen 1–2, Gen 6+, ROM hacks or real gameplay changes; Gen 1–2 records changed in play would be treated as new. Copies already owned before identities existed cannot be detected retroactively. There is no manual way to resolve a refusal yet (for example after a save is replaced outside Atlas).

## Save export (done)

"Export save…" on Transfers writes the managed copy to a new, hash-verified file; existing files are always refused; an identical exported copy cannot be re-imported. Tests cover this with a generated save and an independent PKHeX parse. Button checked at 1280×800; the native save dialog itself is not exercised.

## Update from file (done)

"Update from file…" replaces the managed copy with a played one after the checks in `TRANSFER_RULES.md`, with a PKForge backup, journal recovery and a review dialog. Verified with generated saves (19 host tests, 9 interface tests). The native file dialog and review have not been exercised on screen, and no real play cycle has been tested.

Limits: daycare and other special storage are not scanned for second copies; Gen 1–2 records changed in play are not recognised; the file's trainer ID check cannot tell two playthroughs with identical name and ID apart; there is no override for a wrong refusal and no restore from backup.

## Staged transfers (done)

User feedback: sprites missing, and one Apply after moving everything. Transfers now stages moves in both directions (drag or click, undo by clicking), then reviews and applies them as one atomic operation with one backup; refused moves stay put. Local sprites are picked up from the data folder; the user's PokeAPI copy is installed in `.local/development/sprites` (not in Git). Staged moves are discarded when leaving the screen. Native HTML drag-and-drop proved unreliable in the macOS webview, so dragging uses pointer events (`src/drag.ts`), which also covers touch (untested on hardware). Verified in the native app on generated data: drags in both directions, a three-move apply, one journal entry and one backup, automatic sprites. Artwork is now bundled (see below).

## Redesign and Play (2026-11-27)

Done: Apple Games style shell (tabs, hero, game icons, Library, game page), Steam Deck controls (D-pad/A/B, L1/R1 tabs, dialog focus, input ignored while a game runs, hint bar, fullscreen toggle), and Play through mGBA 0.10.5 (installed with the user's approval). Files: `apps/desktop/src-tauri/src/launcher.rs`, host session methods in `AtlasHost.cs`, `apps/desktop/src/{App.tsx,art.tsx,screens}`.

Flow: user picks their own game file (header must match the save) → host locks the save and writes a session copy → mGBA runs fullscreen with its save path in that folder → on quit the host checks the played save like "Update from file"; refusals are kept for the user to retry or set aside.

Verified: `npm run verify`; mGBA writes its save where directed (generated test ROM); new home screen in the native app. **User confirmed (2026-11-27):** Play from Atlas ran their FireRed game on macOS and loaded their save. The user then confirmed the full round trip: progress saved in game returned to Atlas.

**Not verified:** controller hardware, fullscreen, Linux, Steam Deck, Windows. Known risks: the Gamepad API may be unavailable in the Linux webview; mGBA's controller mapping is its own; a new game with no save cannot be started yet.

## Game tiles

Home and Library show icon, game name and emulator (save name only when two share a game). Not checked on screen after this change.

## Artwork (2026-11-27)

At the owner's decision, sprites and game icons are committed in `art/` and bundled (private, non-commercial; rights unverified; keep the repository private and review before any wider release). A user-chosen or data-folder pack still takes priority. No icons exist for Emerald, Ruby, Sapphire, Red, Blue, Yellow, Gold, Silver or Crystal.

## Visual identity: Game Boy Color plastics (2026-11-27, Home only)

The user asked for a distinctive identity ("a Nintendo app made by Apple's design team") and chose the Game Boy Color Plastics direction from Impeccable's decision page. Home is rebuilt as the standard; other screens still use the old look and are next. Games are cartridges: a shell in the game's colour, grip ridges, and the real game art on the label. The featured game's cartridge sits in a slot at the top of a field in its colour, and a red power LED marks the current tab. The empty state is a blank Atlas cartridge with "Insert a game". The carousel, eyebrow label and gradient landscape are gone from Home. Backend calls are unchanged.

Files: `apps/desktop/src/{screens/Home.tsx,art.tsx,styles.css,App.test.tsx}`, `docs/DESIGN.md` (rewritten), `.impeccable/` (direction contract and design sidecar).

Verified: interface tests 13/13, type-check. Screens captured with synthetic sample data in Chrome (1280×800, 1440×900, 800×600, light and dark, empty and filled), because the debug app window could not be captured; not checked in the native window, with real data or with a controller.

## Visual identity: Library and game page (2026-11-27)

Library and the game page now use the Home world. Library is a wall of cartridges on shelves (alphabetical, with a count of games and saves); the game page uses the same field and cartridge, with plain fact rows and session notices sharing its width. Home, Library and the game page share `ConsoleField`, `GameSlot` and `AddSlot` in `art.tsx`. The old gradient landscape, app-icon tiles, pills and the drawn stand-in icons are deleted; a game without art shows its name printed on the label. The field colour now keeps the cartridge's hue (FireRed: field and shell both 21°). The "Last played" row was dropped (it repeated the field). Collection, Transfers, Activity and Settings are not yet in the new look.

Verified: interface tests 13/13, `npm run verify`; Impeccable finish review "ship" after two fix rounds. Captured in Chrome with synthetic data: 1280/1440/800, light and dark, empty, 11 saves, refused session, missing game file, controller focus. Not checked in the native window or with a real controller. Known blemish: the shelf focus ring sits close to the caption's left edge.

## Codex integration, game library and new playthroughs (2026-11-27)

Merged Codex's `codex/compatibility-registry` (6 commits: emulator adapters, experimental melonDS, compatibility catalog, header-validated game library). It existed only locally; its one uncommitted line (making `validate_nds_header` visible) was needed to compile and is committed separately. Codex's worktree at `.local/worktrees/compatibility` is left untouched.

Add Game now registers a game file (system picker or dropping files on the window) without needing a save. Library and Home list game files with no save beside playthroughs. A game page for such a file offers Start New Game: the emulator runs in `new-games/<id>-<time>/` with no save; when you quit, a save the game wrote is reviewed like Import Save and added only after you confirm, then linked to its game file. If the game saved nothing, nothing is added. Import a Save stays a separate action. Settings lists mGBA and melonDS separately.

Files: `apps/desktop/src-tauri/src/{launcher.rs,game_library.rs,main.rs}`, `tauri.conf.json` (window file drop on), `apps/desktop/src/{api.ts,art.tsx,App.tsx,screens/*}`.

Verified: Rust 13/13 (new: game-to-save linking; Platinum identified from its header), interface 15/15 (new: add a game without inventing a save; new playthrough added only after review), compatibility catalog 3/3, `npm run verify`. **Not verified:** a real new game in mGBA or melonDS, the drop on a real window, and whether turning on window file drop affects Transfers dragging (it uses pointer events, so it should not).

Gaps: the compatibility catalog is not wired; region/hack identification relies on header codes only.

Design: the user rejected the Game Boy Color cartridge look. Superseded on 2026-11-28 by the wireframe-based production interface above.

## Transfer page Pokémon summary (2026-11-27)

Selecting a Pokémon on Transfers (save or Bank) shows a compact summary: sprite, name, species, level, gender, type, nature, ability, held item, Poké Ball, Original Trainer, origin game, met location, level and date, moves, ribbon and mark counts, and fateful encounter. Below it, the host's own dry run (`preview_batch`, which writes nothing) of moving it now: whether it can move, changes, warnings, backward-transfer and legality notes. Withdrawals are checked against the first free slot of the shown box. The host's Pokémon description gains `types`, `ball`, `originGame`, `metLocation`, `metLevel`, `metDate`, `fatefulEncounter`, `ribbons`, `marks`, read through PKForge (`GetMetInfo`, `GetRibbons`); formats without them report empty values, never guesses.

Verified: host 26/26 (new: summary facts on a generated Emerald Eevee), interface 16/16 (new: summary and dry run; staging adds no call). Not checked on screen. Not built yet: protection status (no protection feature exists), the full profile page and double-click to open it, multi-select batch summary.

## Atlas notes and protection (2026-11-27)

Each permanent Atlas Pokémon can carry Atlas-only notes in `pokemon-notes.json`, keyed by identity and separate from native data: favourite, protected, notes (up to 2,000 characters), tags and teams (up to 20 each, 30 characters, duplicates merged). Host methods `pokemon_notes` and `set_pokemon_notes` (allowlisted in Rust, with Codex's read-only `compatibility`). The transfer planner refuses deposits and withdrawals of a protected Pokémon with a clear reason, so protection holds whatever the interface does. Boxed save records now carry `atlasId` (only when exactly one identity matches) and `protected`; Bank entries carry `protected`. The Transfers summary shows "Protected from moves". No interface for editing notes yet: it belongs on the profile page, which waits for a design direction.

Verified: host 27/27 (new: protection blocks preview and withdraw, save unchanged; notes cleaned and validated; notes survive leaving and re-entering a save), Rust 13/13, interface 16/16.

## Pokémon profile data (2026-11-27, backend only)

Host method `pokemon_profile {atlasId}` (allowlisted) returns one permanent Pokémon wherever it is now (Bank, or found in its save by fingerprint; if a save no longer holds it exactly once, it says so instead of guessing). It includes the summary facts, current stats, ability effect text, moves with type, category, power, accuracy, PP and effect (PKForge's `MonInfoService` and `DexFacts`), every ribbon and mark the format supports with earned, count and whether this Pokémon can still earn it (PKForge `GetRibbons` and `GetObtainableRibbonMaxima`), the journey Atlas observed (first registration, then committed deposits and withdrawals with save and game names) and Atlas notes. TypeScript type `PokemonProfile`. No profile page yet: it waits for a design direction.

Verified: host 28/28 (new: profile from Bank and from a save after withdrawal, journey steps, move details, unknown id refused).

Gaps: no ribbon descriptions or requirements (PKForge and PKHeX carry names only; a sourced dataset is needed, not invented text); no archived or historical attributes from PKForge's Pokémon History yet; evolutions, level milestones and ribbon events are not recorded as journey steps (Atlas only records its own moves; detecting them needs before/after comparison on save updates); radar chart and Ribbon Master progress are interface work.

## melonDS on every desktop platform (2026-11-28)

melonDS sessions now run isolated on macOS, Windows, Linux and Steam Deck (previously macOS only), with the same private-configuration rule per platform (see EMULATOR_MANUAL_TESTS.md). Discovery adds the Flathub app (`net.kuribo64.melonDS`) and a user-chosen location (Settings > melonDS > Locate…, stored in `device-config/emulators.json`, validated as melonDS). Upstream facts recorded in UPSTREAM.md. Branch `feature/melonds-everywhere`.

Verified: Rust 15/15 (new: located melonDS found and other programs refused; Linux settings stay in the session), interface 16/16, `npm run verify`. **Blocker:** melonDS is not installed here (the Homebrew cask is disabled for failing Gatekeeper), so no session has run on any platform; the owner installs it from the official site and runs the manual steps.

## First-run setup (2026-11-28)

An EmuDeck-style setup opens on first run (and from Settings > Setup > Run setup…): 1) emulators: mGBA and melonDS with purpose, Ready/Not found and path, how each is isolated, a Download page button (official site, opened in the browser), Locate… (now mGBA as well as melonDS) and Flatpak/Gatekeeper notes; 2) games and saves: choose a folder, Atlas lists game files (game library header checks) and saves (by extension and size, not opened), the user ticks games to add and reviews each save through the existing import review; 3) Finish setup (`device-config/setup.json`). Nothing is downloaded, installed or added without the user. The screen uses existing plain styles only (design parked).

Update (same day, user feedback with EmuDeck screenshots): setup is now a step wizard (Device → Emulators → Games and saves → Done, Back/Next) with selectable tiles; the detected device is preselected and only changes install guidance. Settings has Go to setup as its first row. Emulators can be downloaded from setup (user request): `emulator_install.rs` fetches only pinned official release files (mGBA 0.10.5, melonDS 1.1) or installs from Flathub, after the user confirms file, source and size; exact size and (melonDS) SHA-256 are checked, nothing is overwritten, and macOS keeps the quarantine mark so Gatekeeper still checks on first open. Rust 22/22 (new: pinned files only, wrong size/checksum refused, install from a locally built disk image and zip keeps quarantine and never overwrites). Not yet run against the real downloads; mGBA publishes no checksums.

Files: `apps/desktop/src-tauri/src/{setup.rs,emulator_install.rs,launcher.rs,game_library.rs,main.rs}`, `apps/desktop/src/{api.ts,App.tsx,App.test.tsx,screens/Setup.tsx,screens/Preferences.tsx}`. Branch `feature/first-run-setup`, cut from `feature/melonds-everywhere` (PR #3) because Locate… exists only there; it rebases onto `main` once PR #3 lands.

Verified: Rust 19/19 (new: scan lists games and saves, adds nothing, skips links, hidden folders and Atlas's data, leaves the save's bytes and date unchanged; scan ids resolve only to their kind; Steam Deck from os-release; setup report has official pages and honest isolation; mGBA located and melonDS refused as mGBA), interface 17/17 (new: first run, only the Pokémon game ticked, add and import only after confirming, finish), `npm run verify`. Both download pages answered 200 on 2026-11-28.

**Not verified:** the setup screen in the native window, the folder picker, opening the browser, real SteamOS detection, controllers. Isolation is unchanged (mGBA uses the user's own settings with a redirected save folder; melonDS sessions get private settings). melonDS controller mappings are not kept between sessions.

## One file per game (2026-11-27)

The game library keeps one file per game: adding a second Pokémon Black (any dump, region or revision Atlas identifies as Black) is refused with "Pokémon Black is already in your Library (file)". The same file chosen again still relinks it. If the kept file has gone missing, a new copy replaces that record. Unrecognised games are compared by console and header game code (title for Game Boy). Duplicates added before this rule are left as they are. Branch `feature/one-copy-per-game`. Verified: Rust 13/13 (extended library test), `npm run verify`.

## Known gaps

- Interface gaps: no full Pokémon profile (double-click), multi-select, folders, filters/sorting, LivingDex, playthroughs.
- Backward conversion can rewrite met location/origin where the older format cannot hold them. PKForge reports it as a warning; decide whether Atlas allows it.
- PKForge.Engine references Auto Legality Mod. The host exposes none of it, but it ships in the binary.
- Pinned/noted backups, restore, ROM hacks, LivingDex, item bank, trade evolutions are not wired up.
- SteamOS packaging not re-tested.
- Licensing: PKForge is GPL-3.0-or-later. Atlas needs a matching license and source offer before any distribution.

## Next

Gameplay check of a new FireRed playthrough by the owner; then dedicated Pokémon profiles (with double-click from Transfers), ribbons and journey, and multi-select on Transfers. Then merge to `main` (with approval), a Steam Deck build and a hardware check.

# Codex compatibility milestone — 2026-11-27

Isolated branch: `codex/compatibility-registry`, based on Claude's `f9cc001`.
Added a read-only machine-readable catalog for 45 targets with 14 independent
capabilities per game. No UI or upstream engine changes. Tests verify coverage,
evidence boundaries and response isolation. Production Rust allowlist integration
is intentionally handed to Claude in FRONTEND_HANDOFF.md. Next: expand generated
native-save round trips beyond Emerald/Platinum using the pinned PKForge engine.
Full host regression was not rerun for this isolated catalog milestone.

