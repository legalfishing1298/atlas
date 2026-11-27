# Third-party registry and release notices

This file is a working compliance index, not legal advice and not yet a distribution-ready notices bundle. Exact adopted revisions, license texts, modifications, and source-offer obligations must be completed before release. See `UPSTREAM.md` for engineering status.

## Currently used

| Component | Purpose | Version/source | License status |
|---|---|---|---|
| PKHeX.Core | Native save/Pokémon parsing and current managed-copy mutation | NuGet `26.10.18`; upstream `kwsch/PKHeX` | Reported GPL-3.0-or-later; final combined-work/source-distribution review required. |
| Microsoft.Data.Sqlite / SQLitePCLRaw / SQLite | Persistence | Locked package graph in sidecar | Include applicable package notices and SQLite public-domain statement. |
| Tauri | Desktop shell | Cargo lockfile | Include exact locked crates and licenses in generated release inventory. |
| React, Vite, Vitest and JS dependencies | UI/build/test | `package-lock.json` | Generate exact production dependency notice inventory before release. |
| Lucide React | Interface icons | `package-lock.json` | Preserve package license/attribution. |

## Candidate upstream projects

PKForge, PKForge-PKHeX, FullDex, OpenHome, PKVault, PkManager, OpenHomeNX, EmuDeck, emulator projects, and sprite providers are references or candidates unless `UPSTREAM.md` explicitly says code has been adopted. Repository availability is not permission to combine, redistribute, or ship assets.

## Artwork and game data

Pokémon sprites, models, game artwork, logos, sounds, ROMs, firmware, BIOS files, and keys have rights independent of software source licenses. Atlas currently bundles only user-supplied Atlas branding. The production direction is 2D-only; no Pokémon 3D model pack may be downloaded or bundled for Atlas. User-selected local assets remain device-local and are not evidence of redistribution rights.
