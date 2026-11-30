# Third-party registry and release notices

This file is a working compliance index, not legal advice and not yet a distribution-ready notices bundle. Exact adopted revisions, license texts, modifications, and source-offer obligations must be completed before release. See `UPSTREAM.md` for engineering status.

## Currently used

| Component | Purpose | Version/source | License status |
|---|---|---|---|
| PKForge (Domain, Engine, Infrastructure) | Pokémon processing, bank, transfers, backups | submodule `c1d12b6` | GPL-3.0-or-later; Atlas distribution must comply. |
| PKForge-PKHeX | Native formats | submodule `0ef324a7` | GPLv3. |
| PKHeX-Plugins (compiled via PKForge.AutoMod) | Referenced by PKForge.Engine; not exposed | submodule `8e80759a` | MIT. |
| Tauri | Desktop shell | Cargo lockfile | Include exact locked crates and licenses in generated release inventory. |
| React, Vite, Vitest and JS dependencies | UI/build/test | `package-lock.json` | Generate exact production dependency notice inventory before release. |
| mGBA (iPhone app only) | GB/GBC/GBA core compiled into the iOS app | submodule `upstream/mgba` 0.10.5 | MPL-2.0; source files unmodified; provide source and license with any build given to others. |
| melonDS (iPhone app only) | Nintendo DS core compiled into the iOS app | submodule `upstream/melonDS` 1.1 | GPL-3.0; source files unmodified; Atlas's front end is `apps/ios/melonds`. Builds given to others must come with source. |
| Lucide React | Interface icons | `package-lock.json` | Preserve package license/attribution. |
| Pixelify Sans (`@fontsource/pixelify-sans`) | Pixel typeface for labels, bundled with the app | 5.3.0 | SIL Open Font License 1.1; keep the license with the font. |
| Nunito (`@fontsource-variable/nunito`) | Interface typeface, bundled with the app | 5.3.0 | SIL Open Font License 1.1; redistribution allowed, keep the license with the font. |

## Candidate upstream projects

PKForge, PKForge-PKHeX, FullDex, OpenHome, PKVault, PkManager, OpenHomeNX, EmuDeck, emulator projects, and sprite providers are references or candidates unless `UPSTREAM.md` explicitly says code has been adopted. Repository availability is not permission to combine, redistribute, or ship assets.

## Artwork and game data

Pokémon sprites, models, game artwork, logos, sounds, ROMs, firmware, BIOS files, and keys have rights independent of software source licenses. Atlas bundles its own branding and, by owner decision for private use only, Pokémon artwork in `art/` (rights unverified; see `art/README.md`). The production direction is 2D-only; no Pokémon 3D model pack may be downloaded or bundled for Atlas. User-selected local assets remain device-local and are not evidence of redistribution rights.

## PokéSprite

Icons in `art/pokesprite` come from PokéSprite (<https://github.com/msikma/pokesprite>), MIT License for its code and data (see `art/pokesprite/LICENSE-code.md`). The images themselves are © Nintendo / Creatures Inc. / GAME FREAK inc. / The Pokémon Company, bundled only by owner decision for private non-commercial use; see `ASSET_SOURCES.md`.
