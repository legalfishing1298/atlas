# Progress

## Managed save and backup comparison

Games can compare a selected backup with the inspected managed save. Both versions are read together and verified against stored hashes. The comparison reports occupied slots whose inspected fields differ and changes in trainer IDs, trainer name, play time, Pokédex counts and boxed totals. It does not infer identity across slots or compare moves, awards, or party data. The subprocess test compares synthetic Emerald before and after a deposit and checks stale requests and unchanged collection state.

## 2026-11-27 — reviewed deposits and request replay protection

Added a separate nonmutating deposit preview and explicit Apply/Cancel dialog. The preview is tied to the inspected save hash and a specific existing Atlas destination. Commit requires those fields plus an operation UUID, revalidates state and uses that UUID as the journal key. Exact committed retries return current collection state without replaying the deposit; mismatched UUID reuse, stale source hashes and occupied destinations are rejected. The UI retains the same plan on uncertain responses and can retry it without claiming success. The old unreviewed IPC payload now fails closed.

Restricted managed-copy deposits to Emerald until other formats have write-path evidence. Synthetic Ruby/Sapphire bytes are explicitly tested as read-only. Existing records are retained. This corrects the earlier parser-wide managed-deposit enablement; parsing alone was insufficient evidence under the master prompt.

Evidence: synthetic fixtures test preview nonmutation, cancellation, stale review, destination collision, committed retry after process/database reopen and after later operations, altered-request rejection and interrupted UI responses. `npm run test:ipc` generates a fixture exclusively in the test assembly and executes the actual sidecar in separate processes for import, inspection, preview, apply, retry, rejection and audit. It is included in `npm run verify`. No personal saves or actual game loading are used; cross-generation and external-file writes remain disabled.

## 2026-11-27 — managed deposit journal

Schema v6 adds durable prepared/committed/aborted/conflict deposit records, preserves each pre-deposit managed snapshot as a backup, and links newly deposited individuals to their transaction. Ownership, managed-save mutation and journal completion commit together in SQLite. Startup reconciles unfinished plans without replaying transfers; contradictions become audit findings and block further deposits. The Integration workbench exposes recent transaction states. Migration takes an integrity-checked database backup.

Added tests for injected ownership-insert failure (save and ownership roll back) and repeated startup recovery (one recovery event, unchanged save). This is a managed SQLite-copy protocol, not external-file transaction safety. Actual process-kill/power-loss tests, conflict resolution, identity reconciliation, external writes and gameplay validation remain outstanding. No personal saves used.

## 2026-11-27 — integration workbench reset

Replaced decorative styles and sidebar with a minimal workflow header and new stylesheet. Removed game-art presentation. Added separately replaceable navigation and integration evidence components, using service-reported capability flags and game registry statuses. Existing import, storage, LivingDex, backup and settings operations retain the typed IPC boundary and unchanged backend. Final interface design remains open; earlier visual/navigation requirements are superseded by INTERFACE_DIRECTION.md. Transfers, gameplay writes and Drive are not newly enabled.

Baseline verification: 25 frontend tests, 2 platform tests, 20 C# tests and 9 Rust tests passed; frontend production build passed. The initial sandboxed .NET attempt was blocked by its local test socket; rerun with permitted socket access passed. No personal saves accessed. GitHub remote is missing in both local repositories, and the connected account did not list Atlas; existing repository URL requested before any push.

## 2026-11-26 — persistent favorites and protection

Implemented favorite and protection controls for deposited Pokémon. Both flags persist in SQLite, update through a narrowly allowlisted IPC operation and create append-only metadata events. Box slots show compact favorite/protection indicators and expose the state in accessible labels; the inspector provides explicit toggle controls. Protection is enforced by the sidecar: a protected individual cannot be moved even if a client bypasses the disabled UI, and must be explicitly unlocked first. Automated coverage verifies UI requests, protected movement state, backend enforcement and persistence across database reopen.

## 2026-11-26 — Steam Deck build and input preparation

Added a fail-closed Linux x64 packaging path for SteamOS. Runtime identifier selection now rejects unsupported operating-system/architecture combinations instead of silently treating them as x64, and `npm run build:steamos` refuses cross-building before publishing the self-contained `linux-x64` sidecar and requesting a Tauri AppImage. Platform-script tests cover macOS, Windows, Linux and failure cases. Native Linux and Deck hardware execution remain explicitly unverified.

Added standard Gamepad API spatial navigation for D-pad/left stick, A/select and B/back, with visible controller focus and contextual hints after controller input. A dedicated short 1280×800 layout collapses navigation, increases coarse-pointer targets and presents selected Box details as a dismissible overlay rather than squeezing the desktop three-panel layout. The SteamOS guide records native build prerequisites and the Desktop/Gaming Mode hardware acceptance checklist. No emulator discovery or Steam integration is claimed.

Added a persisted 3D performance preference with Balanced and Battery Saver modes. Balanced mode plays the safest discovered idle clip only while the selected model is visible and the app is active. Battery Saver disables continuous model animation, removes dynamic shadows and lazy-loads the selected GLB. Both modes pause the viewer when it leaves the viewport, the app is hidden or the component unmounts. Schema v5 migrates existing collections to Balanced without changing any save or Pokémon data; frontend and sidecar tests cover playback suspension and preference persistence.

## 2026-11-26 — verified collection backup export

Added the first independent recovery artifact for Atlas storage. Settings now exports a complete standalone `.atlas` SQLite backup through a native save dialog. The sidecar uses SQLite's online backup API so WAL state is captured consistently, validates `integrity_check` and foreign keys, flushes a same-directory temporary file, computes SHA-256, and atomically replaces only the user-selected destination. The live database and all original or external game saves remain untouched.

The generic frontend method allowlist cannot invoke the filesystem-writing export operation; only the bounded native dialog path can pass a destination to the sidecar. Automated coverage opens the exported artifact, verifies its hash and confirms that managed saves, deposited individuals and lifetime registrations are present. Collection-backup restore/import and native-save export/restore remain disabled.

## 2026-11-25 — current and lifetime LivingDex

Replaced the LivingDex placeholder with a working collection view driven only by successful Atlas deposits. Schema v4 adds a durable species/form first-observed registration in the same transaction that creates an individual and Atlas location, and migrates valid existing deposits without creating additional owned Pokémon. Current membership is derived from active Atlas locations; the lifetime view retains observation history independently of future withdrawals. Save imports alone still do not count.

The UI provides Current/Lifetime segmented views, current and lifetime counts, shiny-species count, species/form cards, search by name/nickname/National Dex number, and direct navigation from a current representative to its exact box slot. Lifetime-only cards are visibly historical and non-actionable. Atlas intentionally does not estimate completion until the species/form metadata registry is verified, and registration is explicitly not presented as proof of legality or gameplay authenticity. Automated coverage verifies deposit registration and current LivingDex navigation.

## 2026-11-25 — spatial UI overhaul

Reworked the complete desktop visual system around a quieter macOS-style workspace while preserving the five-destination information architecture and all storage/save behavior. Atlas now uses a translucent navigation rail, a rounded contained workspace, layered neutral surfaces, stronger typography, consistent native-feeling controls, softer selection states and responsive three-pane collection cards. The Boxes view gives the folder list, grid and inspector distinct but related surfaces; occupied slots have clearer depth and identity while empty slots recede. The selected-Pokémon inspector has a dedicated visual stage and a compact metadata/action hierarchy.

Games now presents imported playthroughs as responsive artwork cards, save inspection uses a unified grid/inspector workspace, Transfers uses balanced source/destination surfaces, and Settings uses calm grouped preference sections. Light and dark tokens, focus visibility, reduced-motion behavior, compact density and narrower-window breakpoints remain supported. The rebuilt native app was visually inspected across Boxes, Games, Transfers and Settings; the frontend suite remains green.

## 2026-11-25 — functional local Atlas storage

Implemented the first real collection-storage workflow. A user can select a valid boxed Pokémon in an imported managed save and explicitly choose **Store in Atlas**. The sidecar integrity-checks the current content-addressed save, rejects protected or invalid slots, captures the lossless native Pokémon bytes, clears exactly one managed-copy slot through pinned PKHeX.Core, serializes and reparses the result, and requires the boxed count to decrease by exactly one before committing. The immutable initial import remains referenced as a backup; the user's original disk file is never opened for writing. The updated managed snapshot, permanent Pokémon UUID, source provenance, 30-slot Atlas location and append-only event commit in one SQLite transaction.

Boxes now render occupied slots with connected sprites, expose stored details and models, track real counts, and move Pokémon between open slots/boxes with collision and lock checks. Full boxes automatically create the next physical box. Duplicate re-import checks include historical initial backups, preventing the original pre-deposit save from being imported again as another claim. Schema v3 migrations preserve earlier collections. Automated evidence covers managed-copy deposit, immutable backup retention, duplicate rejection, persistence, occupied-slot protection, in-Atlas movement and frontend deposit wiring. This is local managed-copy storage, not verified writing to emulator/console saves; withdrawals and cross-game transfers remain disabled.

The desktop IPC allowlist explicitly exposes only the two new bounded storage methods (`deposit_pokemon` and `move_pokemon`); arbitrary import, filesystem, shell, generation and transfer methods remain rejected. A regression test prevents these storage methods from being accidentally blocked again.

## 2026-11-25 — layered animated-model providers

Replaced the single model-folder assumption with a device-local layered provider list. Atlas accepts numeric and bounded species-name GLB layouts, inspects each exact candidate's embedded glTF animation array, and prefers an exact animated model over an exact static model across every connected pack. If no animated exact candidate exists, the earlier exact static model and 2D fallback behavior remain available. Settings now adds model packs instead of silently replacing the active pack. Rust coverage verifies animation-aware ranking, legacy single-path configuration, exact-form boundaries, and safe filename normalization.

For local development only, audited and connected a 94 MiB Gen-1 override in the ignored `.local` asset area: 152 GLBs, 152 with embedded animation, 4,560 clips total, and an `Idle` clip in every file. Meowth now resolves to a 30-clip GLB while the existing 974-model pack continues to cover later species. These third-party Pokémon assets are not bundled, committed, uploaded, synchronized, or represented as having distribution rights; production still requires a rights review and user-provided local packs where redistribution permission is unclear.

## 2026-11-25 — Switch SD-card container identification

Inspected the user-supplied `/Nintendo/save/8000000000000124` read-only. Its `NAX0` magic at offset `0x20`, 21,413,888-byte size, and exact system filename identify it as the console-encrypted NCM installed-content index, not a Pokémon title save. Added native preflight detection before the ordinary 16 MiB gate so this file now receives a precise explanation and a safe export workflow instead of a generic unsupported/oversize error. Actual Switch Pokémon support continues to accept PKHeX-compatible decrypted game `main` files; Atlas does not request or retain device keys. Native test coverage exercises the exact filename and signature.

## 2026-11-25 — selected-Pokémon 3D viewer and visible asset state

Implemented the previously missing local GLB pipeline. Settings can connect common `models/opt/regular`, `regular`, or direct numeric GLB layouts. The native layer validates bounded species/form inputs, GLB headers, and a 32 MiB limit, then loads only the selected Pokémon. The save inspector renders an animated model with rotation and zoom through a pinned, lazy-loaded `<model-viewer>`/Three.js runtime. It falls back to the locally resolved sprite and then a labeled identity; if neither visual pack is connected, the inspector says so and links directly to asset settings instead of failing silently. No Pokémon models were bundled or downloaded.

## 2026-11-25 — local sprite-pack rendering

Added an explicit, offline sprite source for imported save boxes without redistributing third-party artwork. Settings can connect a PokeAPI-style local directory; the native layer stores its canonical path in device-local configuration and resolves base, shiny, female, and shiny/female PNGs. Rendering works for any supported save game whose decoded Pokémon has a matching national species file. Exact variants are required: missing art, eggs, invalid records, and nonzero forms remain clearly labeled in text rather than displaying a misleading substitute. Pack changes clear the successful-image cache.

The native loader bounds species identifiers, uses computed paths, enforces the PNG signature and a 1 MiB per-file limit, and returns local data URLs permitted by the tightened CSP. UI coverage verifies resolved sprites preserve slot accessibility; Rust coverage verifies layout discovery, normal and shiny reads, and refusal to substitute missing form or female variants. No Pokémon art was downloaded, copied into Atlas, bundled, uploaded, or synchronized. See `ASSET_SOURCES.md` for the rights boundary and supported folder layout.

## 2026-11-25 — reviewed Emerald save import

Implemented a complete, deliberately narrow import workflow for one native Emerald file:

1. Native single-file selection; no directories, archives, individual Pokémon files or batch import.
2. Stable double-read, 16 MiB limit, PKHeX type detection, Emerald allowlist and save checksum validation.
3. Non-persistent review with filename, trainer, play time, boxed count, content hash and a user-selected playthrough name.
4. Source reread and exact-byte comparison immediately before confirmation.
5. Atomic SQLite commit of immutable snapshot, managed save, initial backup record and append-only event.
6. Games library and read-only box browser for all 14 boxes; party Pokémon are never enumerated or displayed.
7. Stored Pokémon and LivingDex remain unchanged because import does not deposit or create individual ownership rows.

Evidence: the save importer now has an executable 46-target compatibility registry covering every official game, the distinct Switch 2 Edition target, and the four ROM-hack candidates in the master specification. Official PKHeX save classes are parser-enabled for exact-copy read-only inspection; non-target decoded containers fail closed. PKHeX internal version validation is enforced. Legitimate PKHeX grouping identifiers—including Red/Blue, Gold/Silver, Ruby/Sapphire and Diamond/Pearl—now resolve to explicit paired-game identities instead of being rejected. FireRed/LeafGreen loaded bytes are no longer mislabeled from PKHeX's default FireRed value. Registry/type resolution is tested for those ambiguous older families plus HeartGold, Ultra Sun, Sword and Legends: Z-A, and tests assert all 22 enabled concrete save classes exist in the pinned PKHeX.Core package. The UI displays the complete registry, detected platform/format/version, generation/context/language, native capacity, species ceiling, optional Pokédex progress, evidence/limitations, and variable native box sizes. Existing tests cover invalid/corrupt/duplicate input, exact-byte preservation, party exclusion, preview cancellation/non-persistence, stale-source rejection, backup-failure rollback, schema migration backup, ownership constraints and frontend error states. The rebuilt native UI was inspected with Computer Use and visibly exposed all 46 targets. The earlier import run exercised a test-only synthetic Emerald file through review, confirmation, box browsing, initial backup details and zero Atlas deposits.

Limitations: no real or personal save was used; no emulator/game load was tested. Only synthetic Emerald native bytes are verified end to end. Other official games are parser-enabled read-only but still require authorized native fixtures across region/revision/container variants. Switch 2 Edition equivalence and ROM hacks remain unsupported or unverified. Import does not yet link, refresh, compare, export or restore saves. The initial backup is a logical record referencing the same immutable snapshot and does not replace independent collection backup/export. Every native write remains disabled.

Next safe work: add authorized byte fixtures for the registered official families, prioritizing HeartGold, Ultra Sun, Sword/Shield and both Legends: Z-A editions; verify emulator/container variants and actual gameplay separately; then add unchanged-copy export, independent collection backup/export, and read-only comparison/refresh. A recovery journal is required before any native write, deposit, or withdrawal can be enabled.

Post-reset verification: all 26 frontend tests pass and the web production build passes. Workbench CSS decreased from 46.40 kB to 8.28 kB. Light/dark disconnected-service screens inspected at 1280×800 using installed Chrome; connected native-screen visual verification remains pending. Default Playwright browser was absent, so installed Chrome was used. Existing C# (20), Rust (9), and platform (2) suites passed before the presentation-only changes. Files moved into `pkatlas` during this session; work continued there and a repository-local ignore file now excludes dependencies, generated builds, local data and unused third-party game artwork.
