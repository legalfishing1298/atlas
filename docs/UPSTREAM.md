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

### Google Drive sync libraries (2026-11-28)

- `oauth2` 5 (MIT/Apache-2.0): authorization code with PKCE and refresh. `reqwest` 0.12 with rustls (MIT/Apache-2.0): Drive v3 REST, a handful of requests, no generated client. `keyring` 3 (MIT/Apache-2.0): macOS Keychain, Windows Credential Manager, Linux Secret Service. Versions pinned in `Cargo.lock`. Windows and Linux builds not yet compiled with them.
- `Google.Apis.Drive.v3` (.NET) not used: the host stays network-free and dependency-free so the iPhone build compiles it.
- PKForge `FolderMirrorSync`/`DataArchive`: unsuitable for ownership (see `PKFORGE_PARITY.md`). Delta, EmuSync and RomM were not examined; they sync files, not an ownership ledger.
- Google docs checked 2026-11-28 (native-app OAuth, Drive scopes, token expiry): loopback plus PKCE supported for Desktop clients; `drive.file` non-sensitive; refresh tokens expire after 7 days while an External app is in Testing.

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
