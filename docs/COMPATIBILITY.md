# Compatibility evidence

Managed-copy deposit override (2026-11-27): only Emerald `SAV3E` is enabled, with synthetic fixture coverage and no gameplay certification. The older table's Deposit/withdrawal column refers to external transfers; Emerald now has reviewed in-database deposits, while withdrawals and external writes remain disabled for every format. All other registered games are read-only for managed-deposit purposes as well. `ReadableHeartGoldRemainsBlockedForManagedDeposit` checks the backend gate with generated native bytes.

Atlas now maintains an executable target registry rather than an Emerald-only allowlist. Detection is based on PKHeX.Core's decoded `SaveFile` runtime type plus its `GameVersion`, never on filename or extension alone. A registered official format is eligible only for exact-copy, read-only inspection after parser acceptance, PKHeX internal version validation, checksum validation, and bounded box-layout validation. Party slots are never enumerated.

| Games | Format family | Detection / read | Native write | Deposit / withdrawal | Gameplay |
|---|---|---|---|---|---|
| Red, Green, Blue, Yellow | `SAV1` | Parser-enabled read-only; PKHeX grouping IDs are accepted and displayed as Red/Blue when the bytes cannot establish an exact paired title; Yellow remains distinct | Disabled | Disabled | Not tested |
| Gold, Silver, Crystal | `SAV2` | Parser-enabled read-only; Gold/Silver grouping IDs are accepted without guessing; Crystal remains distinct | Disabled | Disabled | Not tested |
| Ruby, Sapphire | `SAV3RS` | Parser-enabled read-only; the native family may be reported as Ruby/Sapphire when exact identity is unavailable | Disabled | Disabled | Not tested |
| Emerald | `SAV3E` | Fixture-tested read-only with a synthetic full-size international-like sector fixture | Disabled | Disabled | Not tested |
| FireRed, LeafGreen | `SAV3FRLG` | Parser-enabled read-only; PKHeX does not derive the exact pair member from loaded native bytes, so Atlas reports FireRed/LeafGreen rather than defaulting to FireRed | Disabled | Disabled | Not tested |
| Colosseum, XD: Gale of Darkness | `SAV3Colosseum` / `SAV3XD`, including decoded GCI containers | Parser-enabled read-only | Disabled | Disabled | Not tested |
| Diamond, Pearl, Platinum, HeartGold, SoulSilver | `SAV4DP`, `SAV4Pt`, `SAV4HGSS` | Parser-enabled read-only; Diamond/Pearl and any other PKHeX grouping identifiers are accepted as honest paired-game identities | Disabled | Disabled | Not tested |
| Black, White, Black 2, White 2 | `SAV5BW`, `SAV5B2W2` | Parser-enabled read-only | Disabled | Disabled | Not tested |
| X, Y, Omega Ruby, Alpha Sapphire | `SAV6XY`, `SAV6AO` | Parser-enabled read-only | Disabled | Disabled | Not tested |
| Sun, Moon, Ultra Sun, Ultra Moon | `SAV7SM`, `SAV7USUM` | Parser-enabled read-only; exact representative type/version resolution is unit-tested for Ultra Sun | Disabled | Disabled | Not tested |
| Let's Go Pikachu, Let's Go Eevee | `SAV7b` | Parser-enabled read-only | Disabled | Disabled | Not tested |
| Sword, Shield | `SAV8SWSH` | Parser-enabled read-only; exact representative type/version resolution is unit-tested for Sword | Disabled | Disabled | Not tested |
| Brilliant Diamond, Shining Pearl | `SAV8BS` | Parser-enabled read-only | Disabled | Disabled | Not tested |
| Legends: Arceus | `SAV8LA` | Parser-enabled read-only | Disabled | Disabled | Not tested |
| Scarlet, Violet | `SAV9SV` | Parser-enabled read-only | Disabled | Disabled | Not tested |
| Legends: Z-A | `SAV9ZA` | Edition-unverified read-only; exact type/version resolution is unit-tested | Disabled | Disabled | Not tested |
| Legends: Z-A Nintendo Switch 2 Edition / applicable DLC | Relationship to `SAV9ZA` is unverified; no edition-specific compatibility claim | Disabled | Disabled | Disabled | Not tested |
| Crystal Clear; FireRed & LeafGreen Plus; Renegade Platinum Classic; Blaze Black 2 Redux Classic | Custom / unknown | Unsupported and rejected; a coincidental official-layout parse is not ROM-hack identification | Disabled | Disabled | Not tested |

Pinned PKHeX.Core: 26.10.18. Atlas accepts only the explicit mainline and GameCube save classes in the registry. PKHeX's legitimate paired-game grouping identifiers are accepted; Atlas labels them as `game-pair-ambiguous-read-only` and never invents an exact version. Bulk banks, Ranch, Stadium, Battle Revolution, demos, archives, individual Pokémon files, unknown containers, and non-target decoded types fail closed. Emulator wrapper handling is upstream parser behavior and is not claimed until each container variant has an authorized fixture.

Nintendo Switch files copied directly from `Nintendo/save` on an SD card are not Pokémon game exports. Atlas recognizes the `NAX0` header before its normal size/parser gates. In particular, `8000000000000124` is the encrypted NCM system index describing installed SD-card content, not a title's save data. It is rejected with specific guidance to export the selected game's decrypted `main` file with a save manager such as JKSV or Checkpoint. Atlas does not request, derive, distribute, or retain console keys or SD seeds.

Uniform erased SRAM images (all `FF`) and empty images (all `00`) are not game saves: they contain no sector/checksum, trainer, progress, or box data from which a game can be validated. Atlas rejects them with a specific initialization message rather than presenting them as an unsupported-game failure. A filename containing a game name is not used to fabricate the missing native identity.

Emerald's synthetic fixture covers review, checksum handling, exact-byte preservation, boxes, duplicate rejection, and party exclusion. HeartGold, Ultra Sun, Sword, and Legends: Z-A currently have registry/type resolution tests, not native-byte fixtures. All remaining official entries are parser-enabled but fixture-unverified. Parser success does not establish regional/revision coverage, legitimate provenance, official legality, serialization safety, console-edition equivalence, or game loadability.

The file dialog accepts one regular file and no directories. Atlas reads it twice for stability, retains the reviewed bytes in memory, rereads before commit, and rejects a changed source. Confirmation atomically inserts the exact immutable snapshot, save record, initial backup record, and append-only event. Imported Pokémon remain owned by their save; no `individuals` or Atlas `locations` are created.

The UI exposes this complete registry and the detected game's platform, format, raw version code, generation, entity context, language, native PC capacity, species ceiling, evidence, limitations, and explicit read state. Pokédex seen/caught totals are read through PKHeX when the format exposes a Pokédex. Slot grids use the save's native box size instead of assuming Emerald's 30-slot layout. Invalid boxed records are preserved and labeled rather than repaired. No native save writer, transfer route, emulator launch, or real personal save is used.
