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

## Priority candidates

### PKForge / PKForge-PKHeX

- Sources: `https://github.com/sofianeelhor/PKForge`, `https://github.com/sofianeelhor/PKForge-PKHeX`
- Intended use: authoritative Pokémon domain, storage, native processing, conversions, transfers, backups, LivingDex, item bank, ROM-hack adapters.
- Investigation target: `PKForge.Domain`, `PKForge.Engine`, `PKForge.Infrastructure`, tests, submodules, and pinned PKHeX fork; isolate portable code from MAUI/Android services.
- Status: not cloned, built, tested, or integrated in this checkout. License and current revision must be verified before adoption.

### FullDex

- Source: `https://github.com/mamesj/fulldex`
- Intended use: enhanced GBA/DS and verified 3DS gameplay, contextual screen layouts, controller/session patterns.
- Status: design reference only; current availability, code boundaries, supported revisions, build, runtime behavior, and license are unverified.

### EmuDeck

- Source: `https://github.com/EmuDeck/emudeck`
- Intended use: setup/discovery/configuration/Steam Deck workflow reference.
- Status: reference only; Atlas will use adapters and will not overwrite existing configs without authorization.

## Supplementary preservation candidates

| Project | Intended contribution | Atlas status |
|---|---|---|
| OpenHome | Permanent identity, native preservation, historical restoration, cross-generation concepts | Reference only; revision/license/build unverified. |
| PKVault | Desktop storage, linked variants, items, backups, transfers | Reference only; revision/license/build unverified. |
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

## Asset candidates

Evaluate PokeSprite and PokeAPI sprites for exact 2D variant coverage and redistribution rights. Existing PKForge/PKVault/OpenHome mappings may inform identifiers. No provider is approved for bundling yet. See `ASSET_SOURCES.md`.
