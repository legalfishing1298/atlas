# Upstream integration index

Record exact revision, license, relevant source locations, tests, integration method, modifications, platforms, and limitations before adopting code. “Candidate” means no Atlas support claim.

## Adopted

### PKForge (Atlas Core)

- `https://github.com/sofianeelhor/PKForge` at `c1d12b6` (v3.2.0), submodule `upstream/PKForge`; GPL-3.0-or-later.
- Its submodules: `PKForge-PKHeX` `0ef324a7` (GPLv3), `PKHeX-Plugins` `8e80759a` (MIT).
- Method: project references to Domain, Engine, Infrastructure; no local modifications. Android `App` and `Chrome` not built.
- Tests: see `PROGRESS.md`. Desktop gaps filled by Atlas: save file access, crash recovery.
- Upstream app orchestration to consult before writing similar code: `src/PKForge.App/Services/TransferService.cs`, `MauiProgram.cs` (service wiring).

### mGBA (external emulator)

- `https://mgba.io`, 0.10.5, MPL-2.0. Installed on the development Mac via Homebrew cask (notarized). Not bundled or modified.
- Method: `launcher.rs` runs `mGBA -f -C savegamePath=<session> <session>/game.<ext>`. Save location behavior verified with a generated ROM. Linux paths and flatpak are written but untested.

### mGBA core, compiled into the iPhone app

- `https://github.com/mgba-emu/mgba` tag `0.10.5` (`26b7884`), submodule `upstream/mgba`, MPL-2.0, unmodified. Owner approved downloading the source (2026-11-28).
- Method: its own libretro front end (`src/platform/libretro`, built with `BUILD_LIBRETRO`, RGB565, `MINIMAL_CORE=2`) archived as a static library by `apps/ios/mgba` (CMake 4 needs `-DCMAKE_POLICY_VERSION_MINIMUM=3.5`; feature switches are directory properties, copied onto the static target). Called through P/Invoke `__Internal` from `apps/ios/Atlas.iOS/Emulation/MgbaCore.cs`. Built for `iossimulator-arm64` and `ios-arm64`. Uses mGBA's built-in BIOS; no BIOS is shipped.
- Libretro facts used: `need_fullpath` false (game passed in memory); save memory via `retro_get_memory_data(RETRO_MEMORY_SAVE_RAM)`, filled with 0xFF until the game writes; size is 128 KiB while the save type is autodetecting; audio 32768 Hz stereo.
- No official mGBA iOS app exists. iOS forbids downloading or executing emulator code, so an emulator has to be compiled into the app.

### gilrs (controller input on Linux)

- `gilrs` 0.11.2 from crates.io (`gilrs-core` 0.6.8), Apache-2.0 or MIT; Linux-only dependency of `apps/desktop/src-tauri`.
- Why: the owner's first Steam Deck run (2026-11-29) had no controller navigation. WebKitGTK may be built without the Gamepad API, so the host reads evdev controllers (including Steam Input's virtual pad) and sends Standard Gamepad layout state to the page (`gamepad_native.rs`). Needs `libudev` at build time (`libudev-dev`).
- Not verified on a Deck yet.

## iPhone shell decision (2026-11-28)

- Chosen: **.NET for iOS (UIKit) with a WKWebView.** Atlas's host and PKForge (net10.0 libraries) are referenced directly, on the same runtime and trimming approach PKForge.App uses for Android (`linker.xml` keeps PKHeX.Core whole; `UseInterpreter` for code AOT cannot pre-compile). The React interface is served from the bundle through an `atlas://` scheme handler; commands use a `WKScriptMessageHandlerWithReply`.
- MAUI on iOS (PKForge's own shell) was not needed: Atlas's interface is web, so MAUI would add only a layout layer and a larger workload (`maui-ios`).
- Tauri 2 iOS plus a NativeAOT .NET library was rejected: two runtimes and an FFI layer, NativeAOT trimming risk with PKHeX's resource and reflection use, and `rustup` iOS targets (Homebrew Rust has none). The Rust commands it would reuse are small and were ported to C# with the same rules (art lookups, game header checks).
- Workload: `ios` 27.2.11039 for SDK 11.0.100, about 650 MB download (net11 and net10 packs). A first install left out the net11 packs; `dotnet workload repair` fetched them.

### melonDS core, compiled into the iPhone app (2026-11-28)

- `https://github.com/melonDS-emu/melonDS` tag `1.1` (`b86390e`), submodule `upstream/melonDS`, GPL-3.0, unmodified. Same version desktop installs.
- melonDS has no libretro front end. Atlas's own (`apps/ios/melonds/AtlasMelonDS.cpp`) implements `src/Platform.h` (files, threads, semaphores, mutexes, clocks; save, firmware, wireless, camera, microphone, AAC and add-on hooks are no-ops) and drives `melonDS::NDS`: `NDSCart::ParseROM` with optional SRAM in `NDSCartArgs`, `SetNDSCart`, `Reset`, `SetupDirectBoot`, `RTC.SetDateTime` from the device clock, `Start`; per frame `SetKeyMask` (active low, bits A B Select Start Right Left Up Down R L X Y), `TouchScreen`/`ReleaseScreen` in 256×192 pixels, `RunFrame`; screens from `GPU.Framebuffer[GPU.FrontBuffer][0|1]` (0xAARRGGBB); audio `SPU.ReadOutput` at the requested rate (48 kHz); save `GetNDSSave`/`GetNDSSaveLength`.
- Build: core with `ENABLE_JIT`, `ENABLE_OGLRENDERER`, `ENABLE_GDBSTUB`, `BUILD_QT_SDL` off (software renderer, interpreter); `teakra` and the front end merged by `libtool`. FreeBIOS and generated firmware (melonDS defaults); no BIOS or firmware is shipped. Both cores bundle `blip_buf`; melonDS's copy is renamed with compile definitions so the two static libraries link together.
- Verified: builds for `iossimulator-arm64` and `ios-arm64`; a generated header-only DS file starts and Done adds nothing; the owner's Pokémon Black (DSi-enhanced cartridge, run in DS mode) boots, renders 3D on both screens, takes buttons and touch, and runs at 59–60 frames per second in the simulator. Interpreter speed on a phone is unknown.
- Other routes seen, not used: Delta (AGPLv3, research clone above) ships a melonDS core on iOS; RetroArch's App Store build bundles libretro cores.

## Local research clones

Isolated under ignored `.local/upstream/` (a fresh clone of Atlas does not have them). Recorded 2026-11-27. License column is from each repository's license file or README, not a compatibility review. Nothing here is built, tested or integrated.

| Clone | Commit | License |
|---|---|---|
| PKForge | `c1d12b6d1b02` (v3.2.0) | GPLv3 file; README says GPLv3 or later |
| PKHeX | `a5311f9f55a8` | GPLv3 file |
| PKVault | `17fe85b13a94` (v2.5.3) | GPLv3; image directories carry separate Pokémon copyright notices |
| OpenHome | `b7d7caac40f0` | GPLv3 file |
| FullDex | `8810412024be` | GPLv3 file, plus NOTICE and font license |
| Delta | `8d768919b1fb` | AGPLv3 |

## Priority candidates

### FullDex

- Source: `https://github.com/mamesj/fulldex`
- Intended use: enhanced GBA/DS and verified 3DS gameplay, contextual screen layouts, controller/session patterns.
- Status: cloned (see above); code boundaries, supported game revisions, build and runtime behavior are unverified.

### EmuDeck

- Source: `https://github.com/EmuDeck/emudeck`
- Intended use: setup/discovery/configuration/Steam Deck workflow reference.
- Status: reference only; Atlas will use adapters and will not overwrite existing configs without authorization.

## Supplementary preservation candidates

| Project | Intended contribution | Atlas status |
|---|---|---|
| OpenHome | Permanent identity, native preservation, historical restoration, cross-generation concepts | Cloned; build unverified. |
| PKVault | Desktop storage, linked variants, items, backups, transfers | Cloned; build unverified. |
| PkManager | Management/emulation/native-save integration | Research candidate. |
| OpenHomeNX | Bank, launcher, and multi-device architecture | Repository availability must be verified. |

Avoid multiple authoritative Pokémon engines. Supplement PKForge only where evidence shows a gap or materially stronger implementation.

## Emulator candidates

| Platform | Preferred candidates | Status |
|---|---|---|
| GB/GBC | SameBoy; mGBA fallback evaluation | No adapter implemented. |
| GBA | FullDex enhanced; mGBA standard/fallback | No adapter implemented. |
| DS | FullDex enhanced; melonDS standard/fallback | No adapter implemented. |
| 3DS | Azahar; verified FullDex option | No adapter implemented. |
| N64 | Mupen64Plus-Next / Mupen64Plus | Lower-priority research. |
| GameCube/Wii | Dolphin | No adapter implemented. |
| Wii U | Cemu | Lower-priority research. |
| Switch | Eden and Ryubing interchangeable adapters | Compatibility targets only; repositories/releases/license must be reverified. |

Each adapter must eventually cover detection, installation/update where permitted, launch, isolated configuration, native save path, controls/display, process lifecycle, safe flush, and errors. Switch 2 remains experimental until a suitable runtime and native-save path are demonstrated.

## Source locations (unverified candidates)

| Project | URL |
|---|---|
| SameBoy / mGBA | `github.com/LIJI32/SameBoy`, `github.com/mgba-emu/mgba` |
| melonDS / Azahar | `github.com/melonDS-emu/melonDS`, `github.com/azahar-emu/azahar` |
| Mupen64Plus | `github.com/libretro/mupen64plus-libretro-nx`, `github.com/mupen64plus` |
| Dolphin / Cemu | `github.com/dolphin-emu/dolphin`, `github.com/cemu-project/Cemu` |
| Eden / Ryubing | `git.eden-emu.dev/eden-emu/eden` (mirror candidate `github.com/eden-emulator/mirror`), `github.com/Ryubing` |
| Setup references | `github.com/EmuDeck/emudeck`, `github.com/libretro/RetroArch`, `retrodeck.net`, `es-de.org` |
| Sync references | Delta, FullDex, `github.com/rommapp/romm`, `github.com/emu-sync/EmuSync` |
| Management references | `github.com/fmangela/pkmanager`, `github.com/JostenSyon/OpenHomeNX` |
| Sprites | `github.com/msikma/pokesprite`, `github.com/PokeAPI/sprites` |

Target titles: GB/GBC Red–Crystal; GBA Ruby–LeafGreen and hacks; DS Diamond–Black 2/White 2 and hacks; 3DS X–Ultra Moon; N64 Stadium, Stadium 2, Snap; GameCube Colosseum, XD, Box; Wii Battle Revolution, PokéPark; Wii U Pokkén; Switch Let's Go through Legends: Z-A. These are targets, not support claims. Distinguish Switch releases from Switch 2 editions.

Never push Atlas changes to an upstream project.

## Asset candidates

Evaluate PokeSprite and PokeAPI sprites for exact 2D variant coverage and redistribution rights. Existing PKForge/PKVault/OpenHome mappings may inform identifiers. No provider is approved for bundling yet. See `ASSET_SOURCES.md`.

## Emulator downloads (GitHub releases API, 2026-11-28)

- mGBA 0.10.5 (`mgba-emu/mgba`): `mGBA-0.10.5-macos.dmg` 33,363,374 B, `mGBA-0.10.5-win64-installer.exe` 16,612,388 B, `mGBA-0.10.5-appimage-x64.appimage` 25,208,000 B. No `digest` is published for these assets (only for some console builds), so Atlas checks exact size and HTTPS origin only. The owner's installed mGBA.app is a universal binary.
- melonDS 1.1 (`melonDS-emu/melonDS`): `melonDS-1.1-macOS-universal.zip`, `-windows-x86_64.zip`, `-appimage-x86_64.zip`, each with a published SHA-256 (pinned in `emulator_install.rs`). Archive layouts were not inspected; Atlas searches the unpacked folder for the program.
- Flathub ids: `io.mgba.mGBA`, `net.kuribo64.melonDS`.

## PKHeX Gen 1 box writing (found 2026-11-28, fork `0ef324a7`)

`SAV1.GetFinalData` calls `PokeList1.MergeSingles` with `isDestInitialized: false` until the cartridge's "has changed boxes" bit is set; for an emptied box that returns without writing, for both the bank copy and the current-box buffer, so the old record survives. Gen 2 (`PokeList2`) was not affected in the generated test. Atlas does not edit upstream: `AtlasHost.RequireWritten` refuses any move whose written bytes do not hold the expected number of boxed records. Not reported upstream.

## Dolphin adapter (source `44a1e006d`, read 2026-11-28; never run by Atlas)

GPL-2.0-or-later; not bundled, modified or downloaded. Facts used by `src-tauri/src/dolphin.rs`:

- `Core.GCIFolderAPathOverride` (`HW/EXI/EXI_DeviceMemoryCard.cpp`) is used verbatim as slot A's folder, without a region subfolder, and created if missing.
- `-C <System>.<Section>.<Key>=<Value>` (`UICommon/CommandLineParse.cpp`) applies to that run only and cuts the value at a second `=`. The main system is `Dolphin`.
- Slot A defaults to a GCI memory card folder (`Core.SlotA`). The enum value differs between versions, so Atlas removes a changed `SlotA` line from its own `Dolphin.ini` rather than passing a number.
- `HW/GCMemcard/GCMemcardDirectory.cpp`: a save is a 0x40-byte header plus 0x2000-byte blocks (count at 0x38, big-endian), rewritten in place without an atomic rename; new saves are named from the header; a save deleted in game is renamed `.gci.deleted`.
- Disc header: game code at 0, magic `C2339F3D` at 0x1C, title at 0x20. RVZ/WIA keep a copy at 0x58 (`DiscIO/WIABlob.h`).
- `-b` hides the main window, which would leave no way to map controls, so Atlas does not pass it.

## Azahar adapter (tag `2127.0.1`, `fd4c9abd9`, read 2026-11-28; never run by Atlas)

GPL-2.0-or-later; not bundled, modified or downloaded. Facts used by `src-tauri/src/azahar.rs`:

- User folder (`src/common/file_util.cpp`, `citra_qt.cpp`): a `user` folder beside the program (Windows) or in the working directory (Linux; macOS after it changes to the folder holding the app) replaces the player's own.
- `config/qt-config.ini`, group `Data%20Storage`: `use_custom_storage` and `sdmc_directory` move the SD card; a key with `\default=true` is ignored; the folder must exist. An empty `nand_directory` is ignored.
- Save path (`core/file_sys/archive_source_sd_savedata.cpp`): `Nintendo 3DS/<32 zeros>/<32 zeros>/title/<high>/<low>/data/00000001/main`. A missing folder reads as not formatted. The 16-byte `00000001.metadata` beside it is written when a game formats its save and read by `GetFormatInfo`; Atlas never invents one.
- Save secure values are stubs (`secure_value_backend.cpp`), so a replaced `main` is not rejected by them.
- Command line: `-f`, then the game file last.
- Game headers: `NCSD`/`NCCH` at 0x100, program ID at NCCH+0x118, no-crypto flag bit 2 of NCCH+0x18F.
- Title IDs for X to Ultra Moon cross-checked against `gist.github.com/Bl4ckSh4rk/256ed3b857c9677310837d5180121f35` (community list). `main` sizes are PKHeX's.

## Emulator facts for later adapters (source read 2026-11-28, nothing integrated or run)

- Cemu latest release v2.6; Mupen64Plus latest 2.6.0. Neither plays a game whose Pokémon storage Atlas could move, apart from N64 Pokémon Stadium.

## melonDS (read 2026-11-28, master: Config.cpp, CLI.cpp, Platform.cpp, EmuInstance.cpp, main.cpp, SaveManager.cpp)

- Config: `melonDS.toml` in `emuDirectory`. A folder named `portable` next to the executable (macOS: next to the `.app` bundle) makes that folder `emuDirectory`. Otherwise `QStandardPaths::ConfigLocation/melonDS` (Linux: honours `XDG_CONFIG_HOME`); Windows `WIN32_PORTABLE` builds use the program folder.
- Saves: `Instance0.SaveFilePath` (empty means beside the ROM); file is ROM base name + `.sav` (instance 0 has no suffix). Savestates `Instance0.SavestatePath`, `.ml0`–`.ml9`.
- CLI: positional NDS ROM (then optional GBA ROM), `-f/--fullscreen`, `-b/--boot auto|always|never`, archive options when built with archive support.
- BIOS/firmware: built-in FreeBIOS and generated firmware unless `Emu.ExternalBIOSEnable`; `Emu.DirectBoot` defaults to true.
- Save writing: the core requests a flush; a SaveManager thread writes about 2 s after the last request (100 ms poll), overwriting the file in place; it flushes again when destroyed (emulator closing).

## PokéSprite and PKHeX display facts (2026-11-28)

- PokéSprite `c5aaa61` adopted for bundled icons (see `ASSET_SOURCES.md`). Its `data/pokemon.json`, `data/misc.json` and `data/item-map.json` supply the identifiers; Atlas maps them once in `scripts/pokesprite-import.mjs`. Contest ribbons are mapped by rule, because names alone matched Gen 3/4 Master ribbons to the Gen 6 art.
- Origin symbol: PKHeX `OriginMarkUtil.GetOriginMark(PKM)` (PKHeX.Core/PKM/Enums/OriginMark.cs) on the record parsed with PKForge's `EntityBytes.Parse(session.ExportSlot(...))`. Title: PKForge `ISaveEngineSession.GetAffixedRibbon`. Ball: PKForge's entity summary. Item index: PKHeX `PKM.SpriteItem`, the national index; Gen 3 `HeldItem` is the Gen 3 index.
- PKHeX `RibbonInfo.GetRibbonInfo` also returns read-only computed properties on PK3 (`RibbonCountMemoryContest`, `RibbonCountMemoryBattle`), which predict the Gen 6 Memory ribbons. Atlas keeps only writable (stored) ribbon properties.
- No upstream files were changed.

## Dolphin, Azahar and Eden downloads (2026-11-28)

Azahar 2127.0.1: GitHub release assets and digests. Eden v0.2.1: `stable.eden-emu.dev`, linked from the release notes on `git.eden-emu.dev`; no checksums published, sizes read from the server. Dolphin 2609b: `dl.dolphin-emu.org`; version, macOS address and SHA-256 from Homebrew's `dolphin` cask (dolphin-emu.org refused an automated request). Pins live in `emulator_install.rs` and need updating by hand.

## Event Center (2026-11-29)

Investigated PKForge `c1d12b6`. `KeyItemEventService` already writes the item and distribution flags for the retail Gen 2-6 ticket events, citing PKHeX labels and pret disassemblies, with upstream round-trip tests: reused unchanged. `MysteryGiftSlotService` can place a real wonder card for in-game pickup (candidate for later). `EventDatabaseService.Receive` writes a gift Pokémon straight into a box and is not exposed. `EventResetService` re-arms one-time encounters and is not exposed.
