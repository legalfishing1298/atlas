# Progress

Last updated: 2026-11-27. Current branch: `main`, published to `origin`.

## Managed-copy withdrawal — 2026-11-27

Done: reviewed Emerald withdrawal in the production app (`workbench/WithdrawReview.tsx`, inspector button "Return to a save"), Tauri allowlist and types, schema v8, audit and startup recovery, smoke coverage. Fixed prototype defects: withdrawal deleted the identity record; an aborted withdrawal blocked retries; the record was written with default import settings. Main files: `services/Atlas.Sidecar/CollectionStore.cs`, its tests, `apps/desktop/src`, `tools/devtools`.

Verified: `npm run verify` (32 frontend, 2 platform, 34 .NET, 1 IPC, 9 Rust) and `npm run devtools:smoke`. **Not verified:** the native app and new dialog were not launched or viewed; no gameplay; no external write. Launching it migrates the local collection to v8 (a backup is made first).

Outstanding: depositing from a second imported save that holds a byte-identical record still creates a second identity (pre-existing; should be rejected). Records withdrawn by the old prototype in local test databases had their identity deleted and are not restored. Error codes and progress events are undefined.

## Recovery checkpoint — 2026-11-27 (verified in this checkout)

- Authoritative project: `~/Developer/Atlas`. Older copy `~/Documents/Codex/atlas/pkatlas` (HEAD `a288edb`) has the same source apart from older docs. `~/Documents/GitHub/pkatlas` holds only an initial commit. Nothing was deleted. The outer `~/Documents/Codex/atlas` also holds ignored `.local` data not compared or migrated.
- `npm run verify` passed (29 frontend, 2 platform, 29 .NET, 1 IPC, 9 Rust), as did `npm run devtools:smoke` and `npm run build:debug`. The native app was not launched or visually checked.
- GitHub verified: account `legalfishing1298`, private repository `https://github.com/legalfishing1298/atlas` with admin permission; fetch and push work. This repository commits with that account's `noreply` address.
- History: no save/ROM/key extensions or common token patterns found by name/pattern scan. Older commits carry the `BenDoesStuff` name; history includes UI mockups showing Pokémon artwork, so keep the repository private until rights are reviewed.
- Visual references are indexed in `docs/references/README.md`; the layout overview is still local only.
- Product, UI, transfer, upstream, parity and contributor docs were reconciled with the user's full directive; PKForge is cloned but not built, and its AutoMod/editing features conflict with Atlas restrictions.
- Production UI still contains 3D model viewer code and the `three` dependency.

## Phase 2 — permanent context

Permanent project documentation has been consolidated into `AGENTS.md` and the focused documents linked from the README. The earlier monolithic specification and temporary interface override are now historical pointers; current product, UI, architecture, safety, upstream, test, and roadmap requirements have one primary home.

Project location is `/Users/benjaminstilwell/Developer/Atlas`. `origin` is the new private repository; `old-origin` preserves the previous `BenDoesStuff/pkatlas` reference. The only listed worktree is this checkout.

## Committed working foundation

- Tauri/React native desktop shell and replaceable integration workbench.
- C# sidecar using PKHeX.Core `26.10.18` and SQLite.
- Explicit official-game read registry with honest per-format evidence; only generated Emerald has managed mutation fixtures.
- Stable reviewed import of one native file into an exact managed copy; original path is not retained and source is not modified.
- Persistent 30-slot boxes, moves, favorites, backend-enforced locks, and basic current/lifetime LivingDex registration.
- Reviewed/idempotent Emerald managed deposit with schema v6 journal, pre-change backup, startup reconciliation, and no party exposure.
- Save/backup comparison, integrity audit, and verified standalone `.atlas` collection export.
- Development-only real-sidecar DevTools and subprocess IPC smoke coverage.
- Prepared SteamOS x64 build/controller layout; no Steam Deck hardware verification.

Last committed full baseline recorded by `a288edb`: 29 frontend, 2 platform, 26 .NET, 1 IPC, and 9 Rust tests passed. No personal save was accessed.

## Known gaps and next task

Next: launch the app to check the withdrawal dialog and decide on the duplicate-record rule, then the Phase 3 production UI foundation. PKForge, FullDex, emulator adapters, external native writes, cross-generation transfers, Drive, collection restore, and real gameplay remain unintegrated or unverified. `codex/recovery-withdrawal-prototype` is the superseded original prototype, kept until the user approves removal.
