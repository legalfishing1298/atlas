# Upstream integration index

Record exact revision, license, relevant source locations, tests, integration method, modifications, platforms, and limitations before adopting code. “Candidate” means no Atlas support claim.

## Adopted

### PKHeX.Core

- Source: `https://github.com/kwsch/PKHeX`
- Atlas dependency: NuGet `PKHeX.Core` `26.10.18`, locked in both sidecar projects.
- Used by: `services/Atlas.Sidecar/SaveReader.cs`, `GameCompatibility.cs`, and managed Emerald deposit/withdrawal prototype logic in `CollectionStore.cs`.
- Verified locally: explicit save-type registry; generated Emerald read/deposit fixtures; managed-copy reserialization and hash checks; package compiles on .NET 11.
- Limitations: parser support is broader than fixture evidence. Only Emerald managed-copy mutation is enabled. No gameplay or external-file write certification. PKForge may require a different pinned fork/version.
- License: reported GPL-3.0-or-later; release compliance remains a gate.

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

### PKForge / PKForge-PKHeX

- Sources: `https://github.com/sofianeelhor/PKForge`, `https://github.com/sofianeelhor/PKForge-PKHeX`
- Intended use: authoritative Pokémon domain, storage, native processing, conversions, transfers, backups, LivingDex, item bank, ROM-hack adapters.
- Investigation target: `PKForge.Domain`, `PKForge.Engine`, `PKForge.Infrastructure`, tests, submodules, and pinned PKHeX fork; isolate portable code from MAUI/Android services.
- Layout: `src/` has `PKForge.Domain`, `Engine`, `Infrastructure`, `App`, `Chrome`, `AutoMod`; `tests/` has Domain and Engine tests. Target frameworks seen: `net10.0` and `net10.0-android` (Atlas uses .NET 11).
- Submodules (not initialized): `external/PKHeX` → `sofianeelhor/PKForge-PKHeX` (pinned `0ef324a7`), `external/PKHeX-Plugins` → `santacrab2/PKHeX-Plugins` (pinned `8e80759a`).
- **Policy conflict to design around:** PKForge ships Auto Legality Mod and editing ("HaX") features. Atlas must exclude `AutoMod`/editing paths and enforce restrictions in its own backend; evaluate PKForge's "Hardcore" mode as input only.
- Docs: `https://github.com/sofianeelhor/PKForge/wiki`; video reference `https://www.youtube.com/watch?v=WDF9JV2Vye0` (not watched).
- Status: cloned only; not built, tested, or integrated.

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
