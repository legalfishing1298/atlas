# Asset sources and rights

The user supplied Atlas compass branding and layout references. `docs/references/README.md` says which references are current and which are obsolete; source images supplied by the user also live under untracked `assets/`. Tauri platform icons were generated from the supplied Atlas mark. Reference mockups are not runtime backgrounds.

Atlas production direction is 2D-only. Do not download, bundle, or implement Pokémon 3D model libraries or animated model viewers. Existing experimental local GLB support is legacy code to remove during Phase 3; its presence is not a product requirement or redistribution approval.

PokeSprite and PokeAPI sprites are candidates for exact 2D species/form/gender/shiny coverage. Existing PKForge, PKVault, and OpenHome mappings may help with identifiers. A public repository or software license does not establish rights to redistribute Pokémon artwork. Before bundling any pack, record exact source/version, files/hashes, license/rights statement, attribution, coverage gaps, and release decision.

**Owner decision, 2026-11-27:** Pokémon sprites and the owner's game icon set are committed under `art/` and bundled into builds, for private non-commercial use. Rights are unverified; see `art/README.md`. This supersedes statements below that no artwork is bundled.

Current builds bundle Atlas branding and open-source UI dependencies only; no Pokémon sprite, game-art, ROM, sound, or model pack is approved for public distribution. User-selected local art remains device-local, is not copied into collection data or cloud sync, and falls back honestly when an exact variant is absent.
