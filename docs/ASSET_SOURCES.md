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

## SteamGridDB banners and Game Boy icons (2026-11-29)

**Owner decision, 2026-11-29:** banners and icons listed by the owner from SteamGridDB, under the private, non-commercial exception in `art/README.md`. These are community uploads built on Nintendo / Creatures / GAME FREAK / The Pokémon Company artwork. No redistribution licence is claimed for any of them; do not publish.

Banners (`art/game-banners/<slug>.jpg`) were resized to 1920×620 (some from 3840×1240), flattened and saved as JPEG quality 86. Icons (`art/game-icons/<Name>_Icon.png`) are the original 512×512 files. `Green_Icon.png` is stored but unused: Atlas does not recognise Green separately.

**Missing:** Sword (asset 70573) and Shield (70574) banners. SteamGridDB serves a placeholder saying they were removed after a DMCA takedown notice. Nothing was substituted.

| File | Creator | SteamGridDB game | Source page | Original file |
|---|---|---|---|---|
| `game-banners/red.jpg` | MoriyaFaith | Pokémon Red Version | https://www.steamgriddb.com/hero/19479 | https://cdn2.steamgriddb.com/hero/84d2f3b46b8baf9d28b497f803e7f46d.png |
| `game-banners/blue.jpg` | MoriyaFaith | Pokémon Blue Version | https://www.steamgriddb.com/hero/19477 | https://cdn2.steamgriddb.com/hero/6efbed44e61eea6d89186f42d1935c82.png |
| `game-banners/yellow.jpg` | MoriyaFaith | Pokémon Yellow Version | https://www.steamgriddb.com/hero/19476 | https://cdn2.steamgriddb.com/hero/4123de1fe8a9630ecd3fbcabaaa95189.png |
| `game-banners/gold.jpg` | Phanpy100 | Pokémon Gold Version | https://www.steamgriddb.com/hero/12326 | https://cdn2.steamgriddb.com/hero/0b896b55f96acbc46c6a443acd5da879.png |
| `game-banners/silver.jpg` | Phanpy100 | Pokémon Silver Version | https://www.steamgriddb.com/hero/12323 | https://cdn2.steamgriddb.com/hero/ae6e334f62fb5d989398deed87568c94.png |
| `game-banners/crystal.jpg` | Bun | Pokémon Crystal Version | https://www.steamgriddb.com/hero/15909 | https://cdn2.steamgriddb.com/hero/ad67121c769f2435b84cb30f1086a520.png |
| `game-banners/ruby.jpg` | David0Mario | Pokémon Ruby Version | https://www.steamgriddb.com/hero/60513 | https://cdn2.steamgriddb.com/hero/8b7cdbd7faa3bbe65b8499c8f0cf2436.png |
| `game-banners/sapphire.jpg` | David0Mario | Pokémon Sapphire Version | https://www.steamgriddb.com/hero/60512 | https://cdn2.steamgriddb.com/hero/847180330e07c93237a52b9e01057785.png |
| `game-banners/emerald.jpg` | Sredleg | Pokémon Emerald Version | https://www.steamgriddb.com/hero/18798 | https://cdn2.steamgriddb.com/hero/66bd939ad7010829ab65a6aaf28c9a96.png |
| `game-banners/firered.jpg` | ProtonProp | Pokémon FireRed Version | https://www.steamgriddb.com/hero/91048 | https://cdn2.steamgriddb.com/hero/10a0cc32eb176605f18b9e925052ebe4.png |
| `game-banners/leafgreen.jpg` | egg64 | Pokémon LeafGreen Version | https://www.steamgriddb.com/hero/86813 | https://cdn2.steamgriddb.com/hero/0c68e92eff53aeb6f9bf6d3b045e4731.png |
| `game-banners/colosseum.jpg` | MoriyaFaith | Pokémon Colosseum | https://www.steamgriddb.com/hero/11749 | https://cdn2.steamgriddb.com/hero/191b624691ab236e4958bcac976a1de6.png |
| `game-banners/xd.jpg` | Julia | Pokémon XD: Gale of Darkness | https://www.steamgriddb.com/hero/15166 | https://cdn2.steamgriddb.com/hero/1b8df7db8a335c9096e43973615601d8.png |
| `game-banners/diamond.jpg` | nschlichtmann | Pokémon Diamond Version | https://www.steamgriddb.com/hero/87339 | https://cdn2.steamgriddb.com/hero/16e704fc7e065ca1db88ce5778d4e639.png |
| `game-banners/pearl.jpg` | nschlichtmann | Pokémon Pearl Version | https://www.steamgriddb.com/hero/87375 | https://cdn2.steamgriddb.com/hero/89cc93edb310fe26b81e6e56003f33ff.png |
| `game-banners/platinum.jpg` | Julia | Pokémon Platinum Version | https://www.steamgriddb.com/hero/15113 | https://cdn2.steamgriddb.com/hero/15fd459bc66aa8401543d8f4d1d80d97.png |
| `game-banners/heartgold.jpg` | Bun | Pokémon HeartGold Version | https://www.steamgriddb.com/hero/65532 | https://cdn2.steamgriddb.com/hero/55eeef96455fd12f5a17132d7c54d08b.png |
| `game-banners/soulsilver.jpg` | Bun | Pokémon SoulSilver Version | https://www.steamgriddb.com/hero/65533 | https://cdn2.steamgriddb.com/hero/b43a5e5173829680413743204b70d55d.png |
| `game-banners/black.jpg` | nschlichtmann | Pokémon Black Version | https://www.steamgriddb.com/hero/87330 | https://cdn2.steamgriddb.com/hero/c441bb7fef78f56bde133edf8d55ae4f.png |
| `game-banners/white.jpg` | nschlichtmann | Pokémon White Version | https://www.steamgriddb.com/hero/87431 | https://cdn2.steamgriddb.com/hero/86bc54c80f654ef8bb66274febd8f6fe.png |
| `game-banners/black-2.jpg` | nschlichtmann | Pokémon Black Version 2 | https://www.steamgriddb.com/hero/87332 | https://cdn2.steamgriddb.com/hero/ef064726074fe8679c08168a11f3c35d.png |
| `game-banners/white-2.jpg` | nschlichtmann | Pokémon White Version 2 | https://www.steamgriddb.com/hero/87432 | https://cdn2.steamgriddb.com/hero/4098a6fa3f800d3f07e6b20eb8e5740f.png |
| `game-banners/x.jpg` | Drybonesbabe | Pokémon X | https://www.steamgriddb.com/hero/89206 | https://cdn2.steamgriddb.com/hero/53fff04f95749464651e24ef46cd4102.png |
| `game-banners/y.jpg` | Drybonesbabe | Pokémon Y | https://www.steamgriddb.com/hero/89205 | https://cdn2.steamgriddb.com/hero/2e0cb8691cfa3182d396c22e8986ad97.png |
| `game-banners/omega-ruby.jpg` | dorski | Pokémon Omega Ruby | https://www.steamgriddb.com/hero/69859 | https://cdn2.steamgriddb.com/hero/fb1c3097ebe18d4a4d36e2861df804bc.png |
| `game-banners/alpha-sapphire.jpg` | nschlichtmann | Pokémon Alpha Sapphire | https://www.steamgriddb.com/hero/87022 | https://cdn2.steamgriddb.com/hero/b84c6232ab788c77d7b4dc45213c4b5d.png |
| `game-banners/sun.jpg` | lontanadascienza | Pokémon Sun | https://www.steamgriddb.com/hero/5964 | https://cdn2.steamgriddb.com/hero/c67ba7c4c5c0cd4cc3e3a7146fe5c015.png |
| `game-banners/moon.jpg` | lontanadascienza | Pokémon Moon | https://www.steamgriddb.com/hero/5963 | https://cdn2.steamgriddb.com/hero/680390c55bbd9ce416d1d69a9ab4760d.png |
| `game-banners/ultra-sun.jpg` | o0oMaRcUs | Pokémon Ultra Sun | https://www.steamgriddb.com/hero/70451 | https://cdn2.steamgriddb.com/hero/76d38aa88f8a943a758349ddf3b5cde9.png |
| `game-banners/ultra-moon.jpg` | o0oMaRcUs | Pokémon Ultra Moon | https://www.steamgriddb.com/hero/70448 | https://cdn2.steamgriddb.com/hero/d5612ae711234116d9ece9e2309fad5a.png |
| `game-banners/lets-go-pikachu.jpg` | bjdealey | Pokémon: Let's Go, Pikachu! | https://www.steamgriddb.com/hero/98146 | https://cdn2.steamgriddb.com/hero/10fb29e5a07decb5ebd8b9438abf6b14.png |
| `game-banners/lets-go-eevee.jpg` | bjdealey | Pokémon: Let's Go, Eevee! | https://www.steamgriddb.com/hero/98147 | https://cdn2.steamgriddb.com/hero/315b51f3e629135ec802c552ed375175.png |
| `game-banners/brilliant-diamond.jpg` | ryhibs | Pokémon Brilliant Diamond | https://www.steamgriddb.com/hero/43659 | https://cdn2.steamgriddb.com/hero/0006246bee639c7a7b11a08e34dd3cc6.png |
| `game-banners/shining-pearl.jpg` | ryhibs | Pokémon Shining Pearl | https://www.steamgriddb.com/hero/43664 | https://cdn2.steamgriddb.com/hero/3ca11bf25d70249efaa8defbad073898.png |
| `game-banners/legends-arceus.jpg` | Hexprian | Pokémon Legends: Arceus | https://www.steamgriddb.com/hero/47308 | https://cdn2.steamgriddb.com/hero/7fe6a2549dd3c145826cec43c82231f2.png |
| `game-banners/scarlet.jpg` | bjdealey | Pokémon Scarlet | https://www.steamgriddb.com/hero/98134 | https://cdn2.steamgriddb.com/hero/ecf5c73c84137bb3f0331fb346c23477.png |
| `game-banners/violet.jpg` | bjdealey | Pokémon Violet | https://www.steamgriddb.com/hero/98135 | https://cdn2.steamgriddb.com/hero/411e1a58352bba7808f023f69932736c.png |
| `game-banners/legends-z-a.jpg` | ASR-94 | Pokémon Legends: Z-A | https://www.steamgriddb.com/hero/142656 | https://cdn2.steamgriddb.com/hero/ab2278997d80b51d040fd4b96843ced3.png |
| `game-icons/Red_Icon.png` | chickenish | Pokémon Red Version | https://www.steamgriddb.com/icon/21516 | https://cdn2.steamgriddb.com/icon/e64860da9a6248363a016357d47bd65f.png |
| `game-icons/Blue_Icon.png` | chickenish | Pokémon Blue Version | https://www.steamgriddb.com/icon/23729 | https://cdn2.steamgriddb.com/icon/ad59ae2c6077196b68ff0c94a09fed73.png |
| `game-icons/Yellow_Icon.png` | chickenish | Pokémon Yellow Version | https://www.steamgriddb.com/icon/23748 | https://cdn2.steamgriddb.com/icon/d8bc5c8da5d7b391e11ab6e14b1df1e5.png |
| `game-icons/Gold_Icon.png` | chickenish | Pokémon Gold Version | https://www.steamgriddb.com/icon/23724 | https://cdn2.steamgriddb.com/icon/409cc060198690137a12782c09282608.png |
| `game-icons/Silver_Icon.png` | chickenish | Pokémon Silver Version | https://www.steamgriddb.com/icon/23727 | https://cdn2.steamgriddb.com/icon/15b16cf1aa29a55a67eeeb7dc6e5f686.png |
| `game-icons/Crystal_Icon.png` | chickenish | Pokémon Crystal Version | https://www.steamgriddb.com/icon/23749 | https://cdn2.steamgriddb.com/icon/9bd96e176bbedf4d017f4b438bd613e3.png |
| `game-icons/Green_Icon.png` | chickenish | Pokémon Green Version | https://www.steamgriddb.com/icon/23746 | https://cdn2.steamgriddb.com/icon/5a0de25c4bcaa248ec1765bcb0863712.png |
