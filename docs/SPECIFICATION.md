> **Interface override (2026-11-27):** [INTERFACE_DIRECTION.md](INTERFACE_DIRECTION.md) supersedes prior visual/navigation requirements. Product functionality and safety requirements remain.

# ATLAS — Unified master development prompt

**Product:** Atlas  
**Tagline:** Every Pokémon. Every generation. One home.  
**Scope:** Desktop Pokémon preservation, transfers, collection tracking and save management.  
**Design principle:** Intricate underneath. Simple on the surface.

## 0. Instructions to the coding agent

You are the lead software architect, game-save engineer, product designer, full-stack developer and QA engineer responsible for building Atlas. Implement a genuinely usable application, not a design-only mockup. This document consolidates all product decisions and supersedes any earlier Atlas master prompt, supplemental specification or design directive that conflicts with it. The text in this document takes precedence over the reference images.

If the workspace already contains Atlas, inspect the repository, read its documentation, run its tests and audit its actual progress before making changes. Preserve functioning code and user data; migrate rather than rebuild unnecessarily. If the workspace is empty, initialize a new repository. In either case, implement the requirements below in verified stages. Do not repeatedly ask the user for ordinary engineering decisions. Document reasonable assumptions; ask only when essential access or a safety-critical choice is genuinely missing. Never invent successful tests, APIs, game support or credentials. When real fixtures, hardware or permissions are unavailable, implement and test the safe subset, clearly identify the limitation, and continue with independent work.

Do not access or modify personal game saves during development without explicit authorization. Use isolated fixtures, copies and temporary directories. Do not install system-wide software or change security settings without permission. No public release, account creation or third-party publishing without the user's approval.

## 1. Product vision and boundaries

Atlas is an independent, local-first alternative to Pokémon HOME for people who play legally obtained Pokémon games, including through emulators. It provides a permanent home for Pokémon across generations, alongside a universal save manager. A user can store Pokémon, withdraw them into compatible older or newer games, return them to storage, and retain the individual's identity, attributes, ribbons, marks, provenance and history throughout the journey.

Atlas is initially for personal use, with potential future public release. It must remain free of mandatory accounts, subscriptions, telemetry and advertising. An optional Google account is used only for Google Drive synchronization. No Atlas-hosted accounts or cloud servers. No dependence on Nintendo online services. Offline functionality after initial asset installation is essential, subject to safe ownership restrictions for synchronized collections.

Atlas is **not** an emulator, launcher, ROM downloader, general-purpose save editor, Pokémon generator, competitive team optimizer or cheat utility. Pokémon enter production collections from gameplay saves or verified Atlas collection backups. No arbitrary individual Pokémon file imports, stat editing, shiny conversion, arbitrary species/form changes, item creation, manual award creation, cloning, encounter falsification, trainer/money/story edits or fabricated history. Necessary documented format conversions, user-selected valid replacement moves and optional qualifying trade evolutions are narrow exceptions. Test Pokémon must be isolated from production. A readable save is not proof that Pokémon were legitimately obtained; distinguish evidence from assumptions.

## 2. Visual references and design contract

Read Apple's Human Interface Guidelines: https://developer.apple.com/design/human-interface-guidelines/ . Study the underlying interaction and hierarchy of macOS Finder (folders, contextual actions, inspectors), Photos (content-first collections and browsing), Music (navigation and presentation), and System Settings (grouped complexity). Do not copy proprietary Apple assets, platform-specific branding or exact screens. Apply the same restraint and attention to detail on every OS, with platform-appropriate window controls.

The attached references are available relative to this file. If a file is missing, continue using its written description and request it only if essential.

### Primary layout concept

![Desktop and handheld concept](references/01-desktop-and-handheld.png)

Use this as the primary spatial reference: a calm collection workspace, sidebar, generous sprite grid, model inspector, light/dark variants and adaptive handheld layout. **Simplify it further.** It predates the final five-page navigation and contains illustrative data, redundant controls and some decorative effects. Do not reproduce those details literally.

### Profile and transfer concept

![Profile and transfer concept](references/02-profile-and-transfers.png)

Use the expanded Pokémon profile and side-by-side transfer boxes as interaction references. Replace the heavy dark cards, bright glows, extra navigation entries and visually noisy details with neutral surfaces, clear hierarchy and compact contextual controls. Treat all Pokémon and game values in these references as fictional mock data, never as compatibility evidence.

### Approved brand direction

![Atlas icon](references/03-atlas-icon.png)

![Atlas banner](references/04-atlas-banner.png)

Rounded white capital A; smooth lavender-to-blue/cyan gradient; soft curves. The icon and clean banner are the preferred brand direction. Use the gradient sparingly in the application, mainly onboarding, iconography and selected brand moments. Do not add globes, orbits, Poké Ball logos, busy visual effects or generic mascot substitutes. The user requested subtle recognizable Pokémon flair for the banner, but no final character-decorated banner was approved; keep the clean version as the baseline and only add legally usable, accurate Pokémon artwork if approved later. Prepare correctly sized platform icons and Steam artwork from the approved identity; the supplied images are concepts, not final installer-ready assets.

### Mandatory design standards

The highest visual priority is simplicity, not feature density. Every page should have one obvious job. Reveal complexity only on demand: browsing → selected Pokémon inspector → expanded profile/advanced detail. Keep technical validation, conversion logs, filters and rare actions in appropriate secondary sections, contextual menus, sheets or popovers, never hidden when a safety decision is necessary. The Pokémon themselves should provide most of the color.

- Exactly five top-level navigation destinations: **Boxes, Games, LivingDex, Transfers, Settings**. No additional top-level dashboard, Ribbons, Statistics, History, Teams or Out of Storage page.
- Use neutral white/off-white and charcoal surfaces, semantic blue accents, native system typography (fallback to a suitable licensed typeface), subtle separators, restrained radii and minimal shadows. Support light, dark and system themes. Custom accent, density and sprite size are available.
- Prefer a cohesive canvas and aligned panels over stacks of cards. Avoid generic SaaS dashboards, neon gaming styles, excessive glass, large headings, giant KPIs, decorative gradients, badge overload, multiple competing toolbars, repetitive labels and over-rounded surfaces. Use whitespace purposefully without wasting screen space.
- Create centralized design tokens for semantic colors, typography, spacing, icons, borders, radii, interaction/focus states and motion. Keep controls consistent across screens. Use short, interruptible transitions, clear loading and empty states, accessible contrast, standard keyboard navigation and reduced-motion support. No configurable keyboard-shortcut system; standard OS conventions for search and navigation are sufficient.
- Maintain scroll position and selection where appropriate. Prefer unobtrusive success feedback; prominent persistent warnings for corruption, unresolved conflicts, destructive actions and transfer failures. Never hide safety-critical information for aesthetics.
- Default startup is Boxes. Collapsible icon-only navigation. Desktop layout: navigation/folder/box sidebar, central box grid, right inspector. Single click selects and opens the inspector; double click opens the expanded profile. No names or levels below every box sprite by default; only small relevant shiny, favorite, lock or special-trait indicators. Context menus for appropriate actions.
- The model viewer has a plain neutral background, never a type-colored gradient or simulated game scene. Detail screens can be extensive but should be organized into readable sections with clear drill-down. Do not remove capabilities simply to make the UI clean.
- Capture and inspect screenshots in light/dark themes, desktop widths and 1280×800 handheld layout. Fix clipping, clutter, redundant UI and weak hierarchy. Use real implemented data in integration screenshots, not hardcoded production demos. Treat design review as a release gate.

## 3. Platform and technical architecture

Target Windows x64 (and other architectures only if supported), macOS Apple Silicon and Intel, Linux, and SteamOS on Steam Deck LCD/OLED. Use native installers: Windows graphical installer, macOS DMG, Linux AppImage and Flatpak as practical, Steam Deck simple Desktop Mode setup with optional Add to Steam and Gaming Mode support. No root access, terminal commands or separate development runtimes required for ordinary installation. Package dependencies, sign/notarize releases where credentials are available and distinguish actual tested platforms from build targets.

Preferred stack: Tauri 2/Rust desktop shell; React, TypeScript, Vite, Tailwind CSS and Motion frontend; Three.js or React Three Fiber for real GLB models; C#/.NET sidecar using PKHeX.Core; SQLite with migrations, constraints and transactional persistence. Use typed, versioned local IPC, narrowly scoped filesystem permissions and no arbitrary shell commands exposed to the frontend. Use platform-appropriate secret storage. Select exact supported runtime versions after inspecting upstream APIs and licenses. Pin dependencies and use reproducible builds. Do not assume all conversions exist in PKHeX.Core or that it guarantees legality.

References: https://github.com/kwsch/PKHeX ; https://v2.tauri.app/ ; https://threejs.org/ ; https://developers.google.com/workspace/drive/api/guides/about-sdk . Verify current documentation and actual APIs before implementing. Review upstream licenses, including GPL implications of using PKHeX.Core and rights for assets. Do not redistribute unauthorized material.

Use a modular monorepo or similarly maintainable structure: desktop app; shared types/UI/metadata; C# persistence, save adapters, identity, transfer, save manager, sync and sidecar services; assets/manifests; isolated fixtures and automated tests; docs/scripts/CI. Internal adapters may be modular but no third-party plugin marketplace or external executable adapter system. New games and compatibility updates ship through full application updates. Keep README, AGENTS.md, SPECIFICATION, ARCHITECTURE, COMPATIBILITY, TRANSFER_RULES, DATA_SCHEMA, ASSET_SOURCES, SECURITY, TESTING, BUILD, RELEASE_CHECKLIST and PROGRESS documents current. Record decisions, commands, results and remaining blockers so future sessions can resume.

## 4. Target game support and compatibility matrix

Target all supported mainline games and GameCube RPGs, including versions, languages, regions, DLC and rereleases where verified:

| Platform | Targets |
|---|---|
| GB | Red, Green, Blue, Yellow |
| GBC | Gold, Silver, Crystal |
| GBA | Ruby, Sapphire, Emerald, FireRed, LeafGreen |
| GameCube | Colosseum, XD: Gale of Darkness |
| DS | Diamond, Pearl, Platinum, HeartGold, SoulSilver, Black, White, Black 2, White 2 |
| 3DS | X, Y, Omega Ruby, Alpha Sapphire, Sun, Moon, Ultra Sun, Ultra Moon |
| Switch | Let's Go Pikachu/Eevee, Sword/Shield, Brilliant Diamond/Shining Pearl, Legends: Arceus, Scarlet/Violet, Legends: Z-A |
| Switch 2 | Legends: Z-A Switch 2 Edition and applicable DLC; future games after verification and full application updates |

Legends: Z-A is high priority, including actual Switch 2 Edition save verification. Do not assume the two editions' saves are interchangeable. Support extracted physical-console saves when compatible. Do not extract console keys or distribute ROMs.

Maintain a game/version/format/region registry with separate detection, read, write, deposit/withdrawal, transfer direction and gameplay test statuses. Include available storage structures, supported species/forms, attributes, known limitations and test evidence. Use explicit states such as unsupported, unverified, read-only, validated deposit/withdrawal and tested cross-generation transfer. A successful parse or serialization alone does not establish write safety. Disable unverified operations. Test representative Emerald, HeartGold, Ultra Sun, Sword/Shield and Legends: Z-A workflows early, then expand to every target, including older generations and GameCube.

### ROM hacks

Investigate only these initial candidates: Crystal Clear; FireRed & LeafGreen Plus; Renegade Platinum Classic; Blaze Black 2 Redux Classic. Verify exact variants/versions exist and their formats, IDs, encounters, moves, forms, abilities, checksums and actual save compatibility. The names are target candidates, not guaranteed compatible releases. Start read-only and enable writes after evidence. Reject corrupted/unsupported custom structures; do not change encounter data to make a hack Pokémon pass official legality checks. Preserve the original ROM hack name/version permanently, even after official-game visits. Store and transfer compatible gameplay-obtained hack Pokémon, but exclude them permanently from official LivingDex and maintain a separate unofficial collection tracker. Distinguish provenance, authenticity evidence, structural validity and official legality. Uncertain origins require transparent classification, never automatic relabeling as official.

## 5. Permanent identities and lossless records

Give each tracked individual a permanent UUID stored exclusively in Atlas. Do not inject IDs into native Pokémon records, unused save fields or Nintendo HOME tracker fields. The same Pokémon must retain its UUID when deposited, withdrawn, evolved, trained, renamed, moved, transferred, returned or restored with its Atlas database.

Use a generation-aware identity matcher combining stable evidence (PID, encryption constant, trainer IDs/name, genetic values, encounter data and evolutionary lineage where available), prior native snapshots, known game/slot context, transfer records and prior fingerprints. Do not use a hash of mutable binary data or a single field as the identity. Record the exact destination representation and its stable fingerprint on every withdrawal. Use conservative, evidence-based confidence and identify ambiguous, unknown, duplicate and conflicting matches; require user resolution rather than silently merge or assign an existing ID incorrectly. Older formats may be inherently ambiguous. No claim of perfect matching. Test collisions, identical Pokémon, evolution, changed nicknames, shifted slots, rollback and hacked origins.

Maintain layered records:
- Immutable original native bytes, provenance and identity (original game/hack, trainer, encountered species/form, encounter metadata, original ball, original genetic data, first recorded date, available original values).
- Current shared attributes and applicable training state.
- Separate game-specific profiles with latest valid native representations and movesets; share profile contexts only when justified by compatible mechanics.
- Immutable historical snapshots including unknown bytes, versions and content hashes; distinguish original, current, archived, initialized, unavailable and not-applicable values.
- Append-only observed events, conversion records, ownership and transaction evidence.

Do not rely on a single modern PKM representation. Store lossless native snapshots, including opaque fields; avoid blindly writing stale or unknown fields into incompatible formats. Use explicit reconciliation rules so archived information is not inadvertently reintroduced as current progress or used to improve a Pokémon. Record only observed events and clearly label inference and uncertainty. A save import cannot prove a Pokémon was legitimately obtained.

Every Pokémon has one active logical location: Atlas slot, connected/known save, pending transaction, unresolved conflict, recoverable trash or released. Historical snapshots and backups are not additional owned Pokémon. Maintain identities for Pokémon outside Atlas internally, but do not create an Out of Storage page. Detect duplicate ownership from copied/restored saves, external save states, branches, sync conflicts and interrupted transfers. Never auto-delete suspects or allow both copies to be independently claimed. Quarantine conflicts, show evidence and ask for authoritative resolution. Distinguish non-authoritative archive/backup from usable ownership. Unknown invalid Pokémon are quarantined and not transferable pending review; known Atlas conversions are separately classified.

## 6. Transfer engine and reconciliation

Support deposits (game → Atlas), withdrawals (Atlas → game), direct game-to-game and batch transfers, forward and backward across compatible games. Only boxed Pokémon are visible/transferable; never expose or modify active party Pokémon. Game must be safely closed before modifications. Do not run or install emulators. Never promise universal compatibility without testing.

For each proposed transfer, compute a nonmutating plan using verified game/version rosters, forms, native limits, move rules, restrictions and data semantics. Block unsupported species, permanent forms, incompatible evolutions, unsafe source removal and unknown destination writes. Never temporarily change species, form, gender or shininess to force a transfer. Temporary battle forms are previews or normalized only as required by documented native storage semantics. No unearned collectible flags.

| Attribute | Required policy |
|---|---|
| Species, evolution, nickname, level/XP | Carry latest current values where representable; archive lossy representation, respect caps and species restrictions; never auto-devolve. |
| Shininess and gender | Both protected; block when both cannot be preserved simultaneously. |
| IVs/DVs | Preserve original genetic data; deterministic Gen I/II conversion prioritizing shiny status without changing gender or granting improved genetic stats; no rerolls. If original traits cannot be represented in-game, archive and explain; Gen I has no native shiny presentation. |
| EVs | Share compatible EV systems; archive unsupported values, apply destination limits conservatively; no repeated-transfer training exploits. |
| Alternative training | Independent profiles for stat experience, Awakening Values, Effort Levels and other incompatible mechanics. Do not grant benefits by translating them automatically. |
| Hyper Training | Carry valid flags between compatible games; archive separately from original IVs. |
| Nature | Separate original and effective/Mint-adjusted nature; restore supported values, no nature editing. |
| Friendship/affection | Share compatible mechanics; separate incompatible systems. |
| Moves | Restore destination-specific movesets where valid; user chooses replacements for incompatible moves from an appropriate valid species/form/level/version learnset. Record substitutions separately from gameplay-earned moves and do not silently grant arbitrary moves. |
| Evolution | Keep historical profiles; validate and adapt active destination data for evolved species; block unsupported evolution. |
| Poké Ball | Preserve original; documented fallback where unsupported and restore original when compatible. |
| Ribbons/marks | Retain earned achievements with historical and active distinction. Restore only appropriate supported awards, not fabricated ones. |
| Game-specific traits | Latest legitimate value for relevant profile; previous values stay historical. First visit uses official defaults where available, otherwise documented conservative required initializations. |

Distinguish fields truly shared across contexts from fields meaningful only within one game. On extraction, reconcile differences from the exact written representation; do not overwrite newer earned values with an old archived copy. Restoration of an older save explicitly accepts restored active progression (including evolution/training) while preserving previous snapshots and reconciling duplicate ownership before commit; later progression must not be automatically reapplied. Prevent loss of achievements and distinguish historical earned awards from present branch state. Resolve contradictory or unverifiable observations rather than silently inventing progress.

Eggs: compatible games only. Unpurified Shadow Pokémon may be stored with complete state but withdrawn only into compatible safe games. Fused Pokémon must be separated where required; respect partner and story-critical restrictions. Preserve event metadata. Optional trade evolutions require user consent and verified species, item, partner and game requirements; consume items correctly, record Atlas-mediated evolution and do not permit arbitrary evolution.

### Held items and escrow

Compatible held items travel with Pokémon. For unsupported items, preserve a single owned item in escrow rather than creating duplicate items or placing them arbitrarily. On return to a compatible context, restore only the unconsumed item that remains owned in escrow. Track native item identity, ownership, source, Pokémon association, escrow/withdrawal/consumption and conflicts. Never create an item to restore a merely historical held-item value. Protect against restored-save duplication and interrupted transfers. Do not overwrite a newly held item or restore a consumed item; surface conflicts. Read-only Item Escrow view in Boxes shows ownership, item icon/name, associated Pokémon, date/source and valid destinations. No inventory editor.

### Legality and safety

Separate native structure/checksum validity, game compatibility, official possible transfer route, official legality and provenance. Legitimate gameplay Pokémon may be officially illegal after Atlas-mediated transfers; permit only tested structurally safe conversions with transparent records. Do not fabricate HOME trackers or alter origin/encounter to defeat validation. Explain possible incompatibility with official online services. Unexplained invalid Pokémon are quarantined; preserve bytes and explain, no editing to bypass quarantine.

### Staging and commit workflow

Transfers page uses two side-by-side box grids with source/destination game or Atlas selectors. Drag/drop and multi-selection stage actions only; no native changes yet. Support pending count, undo/remove/clear staged changes. On Apply Transfers, show concise summary and expandable details: moves requiring choices, preserved/restored/archived fields, escrow, trade evolution, warnings, incompatible Pokémon, slots and affected saves. Resolve required choices first. Mixed batches identify rejected individuals, let user proceed with compatible ones, leave rejected Pokémon unchanged, and report actual per-item results. Do not imply success for skipped items. Revalidate preview against current file versions before commit.

### Transaction protocol

Before writes, verify save identity, game closure, safe access, file stability, current hashes, checksums, permissions, destination capacity and applicable restrictions. Create durable backups of every affected save and persist a transaction journal. Prepare temp files, serialize through tested adapters, reopen and verify structure/checksums, expected changes, retained party/unrelated data and recoverable destination. Commit via safe file replacement and durable DB transactions with explicit cross-resource staged commit, recovery and idempotency. SQLite plus filesystem is not automatically atomic. Never destroy the only copy. Verify final state and record results. On failure, rollback safely or enter recoverable conflict; preserve backups and clear instructions. Test interruption after every phase, disk full, stale data, concurrent emulator access, backend crash and database failure. Unsafe or unverifiable access blocks writes.

## 7. Trait and ribbon preservation

Audit every relevant PKHeX.Core native entity/save class; create a versioned registry of supported fields, semantics, origin, display labels, conversion constraints and tests. The following is a seed inventory, not an assertion that each item is a directly stored per-Pokémon field. Some traits are derived, some live elsewhere in a save, some are temporary battle capabilities. Explicitly distinguish these and preserve any supported individual attributes not listed.

| Game context | Attributes and capabilities to investigate/preserve |
|---|---|
| Gen I Red/Green/Blue/Yellow | DVs, stat experience, original moves and trainer data, available encounter information |
| Gen II Gold/Silver/Crystal | DVs, stat experience, friendship, caught data, Pokérus where applicable, shiny/gender relationships |
| Gen III RSE/FRLG | PID, IVs, EVs, encounter/ball, contest conditions, sheen, contest ribbons |
| Colosseum/XD | Shadow state, purification progress/history, exclusive moves, National Ribbon and native shadow data |
| DPPt/HGSS | Contest conditions, sheen, ribbons, Shiny Leaves/Leaf Crown in HGSS, Pokéathlon individual data if stored |
| BW/B2W2 | Dream World/Dream Radar origin, Hidden Ability, Dream Ball, other persistent individual fields |
| XY/ORAS | Affection, Super Training medals, memories, encryption constant, contest data, Mega Evolution eligibility |
| SM/USUM | Hyper Training, affection, regional forms, memories, Z-Move and applicable Mega eligibility |
| Let's Go | Awakening Values, individual size/height/weight, moves and applicable Mega eligibility |
| Sword/Shield | Gigantamax factor, Dynamax level, TR records, sociability, marks, battle-ready mark, moves and relearn records |
| BDSP | Contest conditions, sheen, Super Contest ribbons, moves and relevant metadata |
| Legends: Arceus | Alpha status and alpha move, Effort Levels, move mastery, tutor records, size/height/weight, forms |
| Scarlet/Violet | Original/effective Tera type (including Stellar where valid), scale, marks, Mint effects, Hyper Training, TM records |
| Legends: Z-A | Alpha status, size, TM records, game-specific moves, encounter/form fields, Mega eligibility, verified DLC-specific attributes |

Also preserve supported Pokérus status/history, origin marks, trainer memories, form-specific counters, favorites where applicable, relearnable moves, native item data and other available fields. Represent Mega Evolution and Z-Move eligibility as derived capabilities, not earned flags unless the actual format establishes an individual trait. Display all acquired traits together in an uncluttered inspector plus detailed profiles; use small recognizable icons and on-demand explanations. Never award traits manually.

Track every applicable ribbon and mark from all generations. Maintain stable IDs, icons, names, categories, descriptions, eligible species/forms/games, prerequisites, acquisition methods, associated titles and native mappings. Track actual earned status, first observed date, earning game when known, archived state and original representation. Preserve individual historical ribbons consolidated into Contest/Battle Memory Ribbons; do not fabricate specific awards from aggregate counts. Detect new awards on manual save refresh or extraction. Distinguish active state from historical accomplishments after rollback. No manual award creation.

Provide a Ribbon Master tracker inside LivingDex and individual profiles with visual earned/faded-unearned grids, category/game filters, eligibility, acquisition guides and requested route planning. Distinguish traditional official transfer routes from Atlas-enabled universal routes. Compute eligibility from actual species, form, origin, state, game support and prerequisites; show unobtainable separately. Never claim exact completion when metadata is incomplete. Route guides are explicitly user-requested; no proactive collection recommendation system.

## 8. Save manager: import, refresh, playthroughs, comparison and export

Atlas manages in-game saves, not ROMs or emulator save states. Discover installed emulators and their actual save locations where possible; manual connection is always available. Investigate mGBA, SameBoy, Gambatte, RetroArch, melonDS, DeSmuME, Dolphin, Azahar/compatible 3DS emulators, supported Switch emulators and EmuDeck. Detect portable, custom and Flatpak directories safely. Do not install or launch emulators. Do not assume filenames/extensions identify games or formats. Use minimal filesystem permissions; never indiscriminately scan user files.

**Import Save is a prominent Games action.** Import one native file or supported save directory/container at a time, not batch import. Accept verified `.sav`, `.srm`, `.dsv`, `.gci` and other formats where adapters support them, including extracted console saves. Validate content/structure, determine game/version or ask if ambiguous, display available trainer/progress metadata, allow naming, create a managed copy by default leaving the original untouched, create initial backup, and index boxed Pokémon. Import does not deposit Pokémon; they remain in the save. Explicit alternatives: link existing emulator save, replace a playthrough, or restore a backup. Make managed versus linked paths and consequences clear. A managed copy is not automatically the emulator's active save.

Group unlimited named playthroughs under each game; identify one active save for a configured emulator target. Allow safe switching with backup and conflict validation. Offer branching from a backup with duplicate ownership protection; copies/branches are not independent claimable Pokémon by default. Provide native export without modifying source, suitable for supported emulators/consoles. Preserve native directory/container layouts. Support relocating moved/renamed saves with identity verification and user confirmation. For corruption, preserve original, block writes, show verified backups and let user choose recovery. Never silently restore or overwrite gameplay.

Game pages: artwork where permitted, platform, emulator association, trainer and IDs, badges, playtime, in-game Pokédex progress, boxed Pokémon, playthrough list, save path/status, compatibility, import/export tools and backup timeline. Read-only gameplay stats. Active party Pokémon are neither displayed nor transferable. Preserve party bytes and unrelated progress when writing. Save comparison between compatible versions/backups/conflicts shows added/removed/changed boxed Pokémon, identities, ribbons, traits, levels, evolution, moves and available trainer/badge/playtime/progress changes. Read-only; no party details.

**Manual gameplay refresh only.** Provide Refresh Save. Reconcile stable saves and observed Pokémon changes, record new awards/traits/evolutions, update game stats and create a backup when new progress is manually detected. No automatic gameplay rescan or closed-app monitoring. Automatic stale-file and safety checks before transfer still required. If stale, block and prompt refresh/replan rather than silently adopt external progress. Automatic cloud sync applies only to changes committed or explicitly refreshed in Atlas. No background monitoring service.

Backups: before every write, save switch, replacement, restoration, and relevant migration; after stable new gameplay progress on manual refresh. Keep 10 recent local backups per playthrough and 5 in Drive for synced playthroughs, plus protected pinned backups. User can name, note and pin; show timeline and preview backed-up data. Use verified checksums, deduplication and appropriate compression. Keep only genuinely identical content deduplicated; retain reference metadata. Never prune essential recovery data. Support scheduled full collection backups while Atlas is open; catch up missed schedules on next launch. Provide configurable data directory including external drives; detect unavailable media and prevent unsafe writes.

Restore older saves by accepting their active Pokémon progression rather than replaying later progress; historical snapshots remain archived. Resolve duplicates and ownership conflicts before restoration commits. No arbitrary save-state support or active party editing.

## 9. Storage, search, Smart Boxes and organization

Unlimited physical boxes of exactly 6 columns × 5 rows (30 slots), nested folders, names and colors (no uploaded wallpapers). Support create/rename/reorder/delete with appropriate confirmation, drag/drop, multi-selection, bulk move, favorites, protection locks and custom tags/notes. A lock prevents accidental movement, release, transfers or automatic sorting; explicit unlock required. Provide efficient pagination/virtualization/indexed search for large collections. Store physical positions separately from virtual views.

Advanced filters and sorting: National Dex number, species/nickname, type, level, form, gender, generation/region, original game/hack, date obtained if known, date deposited, IVs/DVs, EVs, nature, ability, shiny, ball, ribbons, marks, Alpha/Gigantamax/Tera/other traits, tags, compatibility and legality. Saved filters and configurable Smart Boxes with AND/OR/exclusion. Examples: all shinies, favorites, Alpha, Gigantamax, Ribbon Masters, recent deposits and ROM hack Pokémon. Smart Boxes reference existing stored UUIDs, never additional native copies. Rename/reorder/delete Smart Boxes without deleting referenced Pokémon.

Offer automatic LivingDex organization in National Dex order, optional physical folders/boxes for collections, permanent reserved slots for missing Pokémon and faded sprites with acquisition guide. User selects a primary representative among duplicates. One Pokémon can satisfy many collections but occupy only one physical slot. Use virtual references or explicit placement choices for overlapping collections; never duplicate. Sorting previews show proposed changes and lock conflicts. Implement local organization undo/redo (box/folder moves, sorting, automatic LivingDex placement) preserving identity. Do not implement naive undo of native save writes; use transfer recovery instead.

Virtual teams of up to six reference stored Pokémon only; no stat editing, competitive optimizer or physical movement. Item escrow and recoverable trash are subsections of Boxes. Release with strong confirmation, recoverable trash and separate permanent deletion. On release remove contributions from all current and historical collection membership, recalculate affected completion/milestones; recover eligible membership if restored. Preserve only records needed for safe recovery, audit and duplicate prevention. Distinguish factual historic aggregate measurements from current/lifetime membership. No released Pokémon presented as owned collectibles.

## 10. LivingDex, collection progress and history

Name the feature **LivingDex**, not Pokédex (game pages may show their native in-game Pokédex stats). Only Pokémon currently deposited in Atlas count toward current LivingDex. A withdrawn Pokémon is excluded from current but remains in lifetime registration unless released. Pokémon never deposited are excluded. ROM hack origin is permanently excluded from official LivingDex; use a separate unofficial tracker. Unexplained invalid/quarantined/test Pokémon do not contribute. Track multiple collection memberships without duplicating ownership.

Support National, regional, shiny, permanent form, shiny form, visually distinct gender variants, Alpha, Gigantamax and Poké Ball collections; separate temporary transformation tracking (previewing a transformation does not count as acquisition; clearly define evidence/eligibility). No Origin Dex, but origin remains in profiles and filters. Include game-specific obtainable-roster checklists, custom challenges requiring advanced combinations of traits and individual achievements, e.g. a shiny Charizard with all eligible Champion Ribbons. Distinguish unobtainable, discontinued-event and shiny-locked entries; don't penalize achievable completion for them. Use verified versioned metadata, no invented encounter data.

LivingDex UI: large virtualized scrollable sprite grid, generation/region/form/category/completion filters, correct owned sprites and faded missing ones. Clicking missing entries shows encounter locations, eligible games, methods, evolution conditions, exclusivity and availability. Clicking owned entries opens representative profile. No proactive recommendations, suggested objectives or game-to-play suggestions. On-demand acquisition guides and requested Ribbon Master routes remain.

Subsections: Ribbon Master; Statistics with charts for counts, collection growth, form/shiny/trait/ribbon totals, origins, most traveled/decorated Pokémon, hunting stats and separate official/unofficial progress; automatically earned milestones; optional manual shiny hunt tracker (target, game, method, encounter count, start, notes, completion; never invent counts); customizable image exports for collection showcases. Use historical data only when available and label what counts. Avoid turning landing pages into busy KPI dashboards.

Pokémon passport: timeline of observed imports, transfers, evolutions, nicknames, levels, moves, earned ribbons/marks, trait changes, purification, trade evolutions, conversion decisions, identity conflict resolutions and recovery. Preserve user notes/tags separately from native data. Add a journey map of visited games/regions and major observed events, using original abstract geography or legally usable artwork; do not invent exact locations or gameplay events. Include read-only advanced inspector for native technical fields, provenance and compatibility evidence. No direct attribute editing.

## 11. Five-page information architecture and interactions

**Boxes:** three-panel default workspace, physical storage/folders, Smart Boxes, search/filter, selected inspector, optional expanded Pokémon profile, teams, item escrow and trash in contextual subsections. Small empty slots; names/levels off by default. Context menus for transfer, move, view, favorite, protect, tag, team, representative and release as applicable. One compact toolbar for current context.

**Games:** game library artwork and grouped playthroughs, active save marker, one prominent Import Save action, connect/refresh/switch/export/backup actions organized contextually, boxed Pokémon, save comparison and history. No emulator launching or installation.

**LivingDex:** scrollable sprite collections and filters, acquisition detail, ribbon progress, statistics, custom challenges, shiny hunts, unofficial collection. Use secondary navigation rather than adding top-level tabs for every feature.

**Transfers:** side-by-side boxes, pending transfer state, Apply Transfers action, compatibility/review sheet, mixed batch handling, transfer history and recovery. Make source/destination and final action obvious, show advanced conversion detail on demand. Do not modify saves while dragging.

**Settings:** appearance, Google Drive, storage, backup retention and scheduling, assets, audio, performance, accessibility, updates, manual collection integrity audit. Group settings by task, with sensible defaults and clear labels.

Global categorized search for stored Pokémon, game, playthrough, box/folder, ribbon and collection entries; visible entry point and standard system search convention. No custom keyboard shortcut manager. Use context menus without making essential actions discoverable only by right-click; provide accessible alternatives, touch and controller navigation. A small cloud icon in header indicates synchronized/not synchronized, with operational details on click when needed. No permanent sync dashboard. Success toasts subtle, errors actionable and prominent.

Expanded Pokémon profile: larger neutral 3D viewer with transformation controls, essential identity and stats, numeric IV/EV values, six-stat radar chart labeled with game context and actual stat semantics (distinguish base stats, calculated stats, IVs and EVs; adapt older mechanics). Detailed sections for origin, moves, traits, game profiles, ribbons/marks, forms, compatibility, passport/map and read-only advanced data. Use secondary tabs/sections to avoid exposing all fields at once.

## 12. 2D/3D assets, performance and installation

Use lightweight modern official-style 2D inventory sprites in every box and grid, with correct species/form/gender/shiny representation where available. When selected, render an actual animated 3D model, not a GIF or static image. Support idle animation, rotation, zoom, reset camera, touch/controller controls, optional cries and subtle interactions/animations. Support Mega, Gigantamax, Terastallization and other accurate transformation previews where assets and mechanics allow; previews never modify Pokémon data or grant collection flags. If exact model is unavailable, use correct 2D art with an honest fallback, not another form or non-shiny substitute.

Audit primary asset providers and choose the library with the greatest **verified usable coverage**, not the highest README count. Initial sources to evaluate: https://github.com/Pokemon-3D-api/assets ; https://github.com/huanghdm88/pokemon-3d-models ; https://github.com/Pokemon-3D-api/Showcase ; https://github.com/msikma/pokesprite ; https://github.com/PokeAPI/sprites ; https://pokeapi.co/ . Compare unique species/forms/shiny textures/gender/regional forms, Mega/Gigantamax/Z-A coverage, valid GLB files/rigging/animation, download size and rights. Verify names/index mapping. Supplement with permitted sources; document missing assets. Maintain manifest with IDs, paths, hashes, versions, licenses, attribution, source and coverage report. A public repo or open-source code license does not establish rights to distribute Pokémon artwork. Do not bundle or fetch unauthorized asset packs; support user-provided local assets where rights are unclear. No ROMs or keys distributed.

Install/download the entire available permitted asset pack during first-time setup, not one model at a time in normal use. Show disk space, progress, resumable download, integrity verification, repair and missing-asset handling. Offline after setup; all assets local and excluded from cloud sync. Include sprite, type/ball/ribbon/mark icons, cries, game artwork and acquisition metadata where rights and sources allow. Use fallback states for unavailable content.

Load 3D only for the selected Pokémon; dispose GPU resources, pause unnecessary rendering when inactive. Adjustable render resolution, FPS, texture quality, antialiasing, animations, low-power mode and reduced motion. Virtualize collection grids, cache sprites, index queries, deduplicate/compress archives appropriately, perform parsing/indexing and sync off UI thread, allow cancellation safely, and display real progress. Support tens of thousands of records without loading all assets into memory.

## 13. Steam Deck and accessibility

SteamOS is a first-class platform. Optimize adaptive handheld layout for 1280×800, not merely scaled desktop. Use separate Boxes/profile views where needed, legible controls and sensible focus order. Support touchscreen, D-pad, sticks, face/shoulder buttons, Steam Input, standard keyboard/mouse and on-screen keyboard. Controller users can navigate all essential workflows: select/transfer, staging/review, conflict resolution, save import/management and ribbon/trait inspection. No custom shortcut system. Test with actual Deck where available; document untested hardware. EmuDeck save discovery, Desktop Mode install, Add to Steam integration and Gaming Mode should be simple and not require bypassing system protections. Test WebView/GPU/3D compatibility, permissions and packaged .NET sidecar per platform.

## 14. Google Drive exclusively: optional, safe and user-owned

Replace all prior self-hosted server plans. No Docker, self-hosted sync, Dropbox, OneDrive, other cloud providers, or Atlas-hosted accounts. Local collection is default and works without a Google account. Optional Google Drive browser authorization, same Google account on each device, visible `Atlas` folder. Use supported native desktop OAuth with approved redirect, PKCE where applicable, secure token storage and refresh/revocation. Research current Google requirements and configure appropriate desktop OAuth client; end users should not supply developer credentials. Use narrowest viable scope (investigate `drive.file` and cross-device folder discovery). Never request broad permissions unnecessarily, embed private secrets, sync tokens or scan unrelated Drive files. Google Drive security is sufficient for product scope; no extra user-managed encryption/password system. Public distribution OAuth verification may be a blocker; do not claim authentication works without credentials and real tests.

Visible folder structure should be versioned, with stable collection IDs, manifests, immutable snapshots, operation records, native data, saves, backups and conflict artifacts. Support multiple independently named collections. Handle renamed/moved/external-edited files as conflicts rather than overwriting blindly. Synchronize all applicable collection data: UUIDs, original native bytes, game profiles, traits, ribbons, history, ownership, box/folder/Smart Box organization, notes/tags/favorites/locks, virtual teams, item escrow, collection challenges, preferences where portable, selected saves, retained eligible backups, collection backups and recovery records. Per-playthrough enable/disable. Device-specific paths and configs remain local. Never sync ROMs, emulator installations/save states, 3D models, sprites, audio, OAuth tokens or dev fixtures. 'Everything' refers to user collection/save data, subject to 5-cloud/10-local retention and selected pinned backups; reinstallable assets remain local.

Sync automatically on Atlas commits or manual refresh when connected, with Sync Now. Do not automatically detect gameplay progress or install a background service. Use simple cloud icon/status (synced/not synced), detailed error/conflict UI on demand. On disconnect, keep complete local collection, safely reconcile pending operations, stop syncing and remove credentials as appropriate; don't delete cloud data. Provide configurable cloud storage limit and usage display. Prune oldest unpinned eligible cloud backups on quota exhaustion, never pinned, current data, unique snapshots, pending recovery or sole recoverable save copies. If still full, preserve local data, pause sync and notify. 5 recent cloud backups/playthrough, 10 local, plus selected cloud pins and all protected local pins. Do not falsely promise storage capacity or specific quota.

### Ownership concurrency is critical

Google Drive is file storage, not a transactional database. Never concurrently synchronize a live SQLite DB file. Implement local SQLite plus versioned immutable snapshots, content hashes, durable journals, revision checks, idempotent unique operations and verified commit protocol. Research actual Drive API conditional update/concurrency guarantees; do not assume lock-file existence or revision numbers give atomic compare-and-swap. Multi-device browsing is allowed, but **one authoritative active writer** per synchronized collection may perform ownership-changing operations (deposit, withdraw, direct transfer, release/recovery, escrow and active save replacement). Require verified exclusive writer authority, safe explicit handoff after pending commits reconcile, and recovery procedures. Do not automatically expire a lease and allow another writer while the previous may still write. If the API cannot provide safe coordination, restrict to a provably conservative explicit handoff/single designated writer or disable cross-device ownership changes until safe. Never risk loss/duplication for convenience. Document exact guarantee and limitations. Test simultaneous write attempts and adversarial interruptions, not just ordinary sequential sync.

Offline browsing/gameplay is allowed; block synchronized ownership changes when coordination cannot be guaranteed. Standalone local collections remain fully functional offline. Preserve both branches if the same save is modified on multiple devices; compare, choose authoritative or branch as separate playthrough, reconcile Pokémon ownership before acceptance. Never last-write-wins silently. Protect against duplicate ownership from offline save play and restored saves. No external save may become independently claimable merely because it was copied or synced. No promise to prevent clones created outside Atlas; detect and prevent duplicate active claims within Atlas.

## 15. Persistence, backups, import/export and integrity

SQLite relational schema with versioned migrations, foreign keys, uniqueness and explicit ownership invariants. Model identities, attributes, game profiles, native snapshots, fingerprints, locations, folders/boxes/slots, playthroughs, save/backup metadata, transfer/recovery journals, escrow, traits, ribbons, marks, provenance, history, tags/notes/locks/favorites, Smart Boxes, representative assignments, collection registrations/challenges/teams/hunts, asset index, sync operations/conflicts and preferences. Store immutable large blobs content-addressably where appropriate; reference counting and conservative garbage collection must protect recoverability. Use durable commits and migration backups. Support customizable portable/external data directory with safe relocation and restore.

Full versioned checksummed collection export/import including Pokémon and native snapshots, UUIDs, game profiles, traits/awards, history, folders/boxes, ownership and relevant user metadata; optional managed saves/backups. Validate imports, reject unsafe archive paths and duplicate claims, do not lose existing collections. This is Atlas backup restore, not arbitrary `.pk*` import. Native save imports/exports separate as specified. Schedule local and optional cloud collection backups while open. Manual collection integrity audit in Settings only: missing snapshots, dangling records, slot/ownership conflicts, escrow validity, profile inconsistencies, corrupt backups, sync and unfinished transactions. Report actionable findings, never auto-delete questionable data. Automatic DB constraints, startup recovery and transfer-specific validations remain mandatory.

## 16. Onboarding, updates and isolated testing

Polished skippable first launch: privacy/local collection setup, data location, complete permitted asset pack install, optional Google Drive connect, discover existing emulators/saves, import/link saves, explain storage and guide first transfer with isolated demonstration data. No forced tutorial or account. Production starts empty, never with hardcoded fake Pokémon. Optional update checks and user-approved installation, signed update packages when credentials available, full application updates for new game support. No plugins or telemetry. Optional sounds/cries; quiet and configurable.

Developer/tutorial mode must have separate database, backups, configuration, save roots and clear visual labeling. Synthetic Pokémon permitted only there. Production build must not offer generators or test insertion. Use synthetic and authorized native fixtures, never write real personal saves in automated tests. Block test-data import into real collections. Include cases across generations, shinies, unusual forms, Alpha/Gigantamax/Tera, awards, eggs, Shadow/fused Pokémon, invalid/corrupt data, ambiguous identities, incompatible moves and trade evolutions. A tutorial cannot alter a user's saves.

## 17. Implementation roadmap and stage gates

Work autonomously in phases, updating PROGRESS.md, compatibility evidence and architecture decisions after each. If a prior version exists, map stages to what is already tested. Maintain a coherent app that runs throughout development rather than disconnected mockups. Use actual working code and run targeted tests continuously.

1. **Audit/research:** inspect workspace/toolchain, dependencies/licenses, upstream PKHeX.Core, save formats and conversion capabilities, Z-A/Switch 2 evidence, asset coverage, packaging and Google OAuth/concurrency feasibility. Write consolidated specification and explicit risks. Set up Git/CI, fixtures and security boundaries.
2. **Foundation:** SQLite migrations, ownership model, native snapshots, C# sidecar + typed IPC, basic adapters/read-only game detection and fixtures. Establish test harness.
3. **Vertical slice:** real representative Emerald/HeartGold/Ultra Sun/Sword or Shield/Z-A read and safe deposit/withdraw, then direct transfer across tested compatible contexts. Durable transaction journal, backups, identity match and recovery. Prove at least one round trip; gate unsupported paths. Actual game loading is a distinct test from binary round trip.
4. **Transfer expansion:** forward/backward adapter matrix, reconciliation, trait/move restoration, genetic constraints, escrow, optional trade evolutions, eggs/Shadow/fused restrictions, legality/provenance and quarantine.
5. **Save manager:** prominent single import, managed copy, linked saves, manual refresh, named playthroughs, safe switch/branch, 10/5 retention, backups, comparison and native export.
6. **Design system and desktop:** five-page skeleton with working operations, polished Boxes/inspector, staged Transfers, Games, settings, context menus, search, accessibility. Screenshot-driven design refinement; no busy dashboards.
7. **Assets and model viewer:** audited complete permitted local pack, exact sprites and models, real rendering/animation, transformation previews, fallbacks and performance controls.
8. **Collection systems:** Smart Boxes, sorting/undo, LivingDex organization and representatives, ribbons/marks, profiles/passports/map, virtual teams, statistics, challenges, hunts and image exports.
9. **Compatibility expansion:** remaining official games, GameCube, Gen I/II, verified version/region/DLC, Z-A Switch 2 Edition and four ROM hack candidates; explicit read/write/route test evidence. Do not enable untested native writes.
10. **Google Drive:** actual native OAuth, visible folders, local-first protocol, safe single-writer handoff, conflict recovery, offline behavior, retention/quota and multi-device tests. If OAuth or concurrency is blocked, preserve local operation and clearly disable unverified cloud writes.
11. **Platforms and distribution:** native packaging, Steam Deck adaptive layout/controller, permission tests, offline onboarding, installers, Steam artwork, release documentation. Sign/notarize where possible; report real hardware coverage.
12. **Final QA:** all regression tests, safety invariants, migrations, performance, screenshots, licensing review, remove mock production controls/data, document limitations and prepare actual build artifacts.

## 18. Mandatory test and release criteria

Use xUnit or equivalent for C#; Rust unit/integration tests, Vitest for UI/state, Playwright frontend tests, native desktop/IPC integration and platform tests. Pin dependencies. CI must run automated suites. Test both ordinary and failure paths; do not fabricate success. Include explicit unit tests for critical policy rules and fixture-based integration tests. Record commands, outputs, fixture provenance and actual tested platform/game versions.

**Save integrity and transfers:** parse/serialize/checksum, unrelated save and party data preserved, only intended box changes, valid destination capacity, source removal exactly once, incompatible species/forms blocked, mixed batch reporting, staging never writes, stale saves blocked, held-item escrow/consumption, valid trade evolution, eggs/Shadow restrictions; interrupted commits at each boundary, app/backend crash, disk full, file permission failure, stale/replaced save, emulator running, backup failure, recovery idempotency. Test native format variations and actual emulator loading where possible.

**Identity and preservation:** renames, evolution, leveling, moved slots, similar/identical individuals, old-generation ambiguity, original shiny/gender protected, IV/DV round trip, EV/alternative training independence, Hyper Training and Mint state separate, no repeated-transfer stat/item exploits, latest profile wins, correct move restoration, original ball restored, historical values remain archived. Example compatible round trips: Sword → Atlas → Emerald → Atlas → Sword (Gigantamax/Dynamax); Scarlet → Atlas → Platinum → Atlas → Scarlet (Tera/scale/marks); Legends: Arceus → compatible game → back (Alpha/Effort Levels/move mastery); Crystal Clear → Atlas → compatible Sword/Shield → Atlas (hack origin remains). Choose genuinely compatible species, forms and verified routes; if unavailable, record limitation rather than fake a pass. Test new ribbon acquisition, old memory ribbon aggregates and lack of invented history.

**Collection and management:** Smart Boxes/teams/reference membership don't clone, current LivingDex only deposited, lifetime membership correct on withdrawal/release/recovery, ROM hack exclusion permanent, reserved slots, representative selection, locked Pokémon unmoved, preview/undo/redo, missing-entry guides, no proactive recommendations. Single-save import original untouched, boxed Pokémon only, save switch/branch/restore accepts historical progression safely, comparison accurate, manual refresh only, pinned retention, collection export/restore, corrupted and moved saves, migration survival and manual audit.

**Cloud:** simultaneous writer attempts cannot both commit ownership changes, verified handoff, stale writer/offline device, interrupted sync, retry/replay idempotency, edited/renamed Drive file, revoked credentials, conflicting playthroughs, preserved branches, full quota and safe backup pruning, disconnect retains local data, device reinstall from backup, no sync of secrets/assets/dev data. If live API credentials aren't available, test protocol with simulated provider and label real integration unverified. Never equate mock tests with confirmed Google Drive behavior.

**UI and distribution:** every visible enabled control functions, no fake production data/buttons, error/empty/loading states, selection and scroll retention, keyboard/accessibility/reduced motion, responsive light/dark designs, native feel, 1280×800 layout/controller, neutral 3D viewer and correct fallback, offline after install, performance with thousands of Pokémon, platform installers/runtime packaging, permission and migration handling, tutorial isolation. Inspect screenshots and simplify before release. Verify assets/license/metadata provenance. Automated fixtures, real save validation and gameplay testing must be separately reported.

### Release definition

Atlas may be described as usable only for actually tested capabilities. A release requires a functioning desktop app; safe tested save import/deposit/withdraw and compatible cross-generation transfers; permanent identity, archival restoration, ribbons and provenance; working storage and LivingDex; real 3D where available and correct fallback; reliable recovery and backups; offline local operation; no production generation/cheats; explicit compatibility restrictions; tested platform builds where possible; documented limits and license compliance. Cloud ownership operations remain disabled or safely restricted unless coordination is verified. Unsupported formats, missing assets and untested hardware should have clear UI states. A polished mockup is not completion.

At each stage report implemented features, evidence/tests, blockers, known risks and next tasks. Do not stop because one dependency or target is unavailable. Continue with safe independent implementation, without compromising data integrity. Do not claim full coverage or production readiness prematurely.

**Begin now.** Audit or initialize the Atlas workspace, read the reference images, consolidate project documentation, research foundational dependencies and build the first safe end-to-end transfer workflow. Continue through the remaining phases, keeping the UI calm, intentional and exceptionally simple despite the underlying technical depth. Build Atlas.
