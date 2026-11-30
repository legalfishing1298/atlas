# Asset sources and rights

The user supplied Atlas compass branding and layout references. `docs/references/README.md` says which references are current and which are obsolete; source images supplied by the user also live under untracked `assets/`. Tauri platform icons were generated from the supplied Atlas mark. Reference mockups are not runtime backgrounds.

Atlas production direction is 2D-only. Do not download, bundle, or implement Pokémon 3D model libraries or animated model viewers. Existing experimental local GLB support is legacy code to remove during Phase 3; its presence is not a product requirement or redistribution approval.

PokeSprite and PokeAPI sprites are candidates for exact 2D species/form/gender/shiny coverage. Existing PKForge, PKVault, and OpenHome mappings may help with identifiers. A public repository or software license does not establish rights to redistribute Pokémon artwork. Before bundling any pack, record exact source/version, files/hashes, license/rights statement, attribution, coverage gaps, and release decision.

**iPhone app:** all of `art/` (except its README) is bundled into the iOS app under the same private-use exception (`apps/ios/Atlas.iOS/Atlas.iOS.csproj`).

**Owner decision, 2026-11-27:** Pokémon sprites and the owner's game icon set are committed under `art/` and bundled into builds, for private non-commercial use. Rights are unverified; see `art/README.md`. This supersedes statements below that no artwork is bundled.

Current builds bundle Atlas branding and open-source UI dependencies only; no Pokémon sprite, game-art, ROM, sound, or model pack is approved for public distribution. User-selected local art remains device-local, is not copied into collection data or cloud sync, and falls back honestly when an exact variant is absent.

## PokéSprite (bundled 2026-11-28)

Source <https://github.com/msikma/pokesprite>, revision `c5aaa610ff2acdf7fd8e2dccd181bca8be9fcb3e` (2022-07-22), fetched by `scripts/pokesprite-import.mjs` from a shallow sparse clone in `.local/cache/pokesprite` (ignored). Owner authorization, 2026-11-28: download and bundle PokéSprite Pokémon artwork into `art/` of this private repository for non-commercial use among friends, under the existing exception; not to be published or copied outside the repository.

- **Rights:** PokéSprite's MIT license (copied to `art/pokesprite/LICENSE-code.md`) covers its code and data files. The images are © Nintendo / Creatures Inc. / GAME FREAK inc. / The Pokémon Company and are not licensed by PokéSprite or Atlas. Attribution: "Sprites from PokéSprite by Dada78641 (msikma) and contributors."
- **Files** (`art/pokesprite`, about 12 MB, file hashes are recorded by Git): box icons for national dex 1–905, base form only, regular and shiny, female files for the 20 species with visible differences; ribbons and marks; eight origin marks (HOME style); Poké Balls; held-item icons from PokéSprite's `item-map.json` (balls and key items excluded). `map.json` holds the explicit identifier-to-file mapping, names, descriptions and mark titles.
- **Missing coverage:** Gen 9 species (906–1025); every alternate form (PKHeX form numbers are not PokéSprite form names, so forms fall back to the sprite folder's exact file or the name); origin marks for Game Boy Advance (VC3), Paldea and Z-A; ribbons and marks Hisui, TwinklingStar, ChampionPaldea, MarkJumbo, MarkMini, MarkItemfinder, MarkPartner, MarkGourmand, OnceInALifetime, MarkAlpha, MarkMightiest, MarkTitan, Partner; ribbon titles (PokéSprite has titles for marks only); held items released after 2022.


## Banner artwork (2026-11-29)

**Owner decision, 2026-11-29:** official artwork for the game banners, under the private, non-commercial exception in `art/README.md`. Rights unverified (© Nintendo / Creatures / GAME FREAK / The Pokémon Company).

- Files: `art/banners/<id>.png`, 33 PNGs, 475 px wide, 4.9 MB.
- Source: `https://raw.githubusercontent.com/PokeAPI/sprites/c0542f7c51215d9672439012838c99f520596cbd/sprites/pokemon/other/official-artwork/<id>.png` (PokeAPI/sprites at `c0542f7`, 2026-11-13). Form ids checked against `pokeapi.co/api/v2/pokemon/<id>`.
- Ids: 3 6 9 25 133 197 245 249 250 382 383 384 483 484 493 643 644 716 717 718 791 792 1007 1008, plus forms 10007 10022 10023 10077 10078 10155 10156 10188 10189.
- Game logos were not added: Bulbagarden Archives refuses scripted downloads (HTTP 403), so banner titles stay as text.
