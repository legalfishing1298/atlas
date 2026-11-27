# Progress

Last updated: 2026-11-27. Current branch: `main`, published to `origin`; the withdrawal prototype is still uncommitted on `main` and backed up on `codex/recovery-withdrawal-prototype`.

## Recovery checkpoint — 2026-11-27 (verified in this checkout)

- Authoritative project: `~/Developer/Atlas`. Older copy `~/Documents/Codex/atlas/pkatlas` (HEAD `a288edb`) has the same source apart from older docs. `~/Documents/GitHub/pkatlas` holds only an initial commit. Nothing was deleted. The outer `~/Documents/Codex/atlas` also holds ignored `.local` data not compared or migrated.
- `npm run verify` passed (29 frontend, 2 platform, 29 .NET, 1 IPC, 9 Rust), as did `npm run devtools:smoke` and `npm run build:debug`. The native app was not launched or visually checked.
- GitHub verified: account `legalfishing1298`, private repository `https://github.com/legalfishing1298/atlas` with admin permission; fetch and push work. This repository commits with that account's `noreply` address.
- History: no save/ROM/key extensions or common token patterns found by name/pattern scan. Older commits carry the `BenDoesStuff` name; history includes UI mockups showing Pokémon artwork, so keep the repository private until rights are reviewed.
- Current visual references are the untracked `assets/` images (compass, layout overview). `docs/references/01–04` show the obsolete A logo and 3D models despite `UI_DESIGN.md` pointing at them. A standalone homepage reference was not found.
- Production UI still contains 3D model viewer code and the `three` dependency.
- Upstream clones exist under `.local/upstream` (PKForge `c1d12b6`, submodules not initialized; PKHeX, PKVault, OpenHome, FullDex, Delta), so "not cloned" statements in `UPSTREAM.md` are stale. None is built or integrated.

## Phase 2 — permanent context

Permanent project documentation has been consolidated into `AGENTS.md` and the focused documents linked from the README. The earlier monolithic specification and temporary interface override are now historical pointers; current product, UI, architecture, safety, upstream, test, and roadmap requirements have one primary home.

Project location is `/Users/benjaminstilwell/Developer/Atlas`. `origin` is the new private repository; `old-origin` preserves the previous `BenDoesStuff/pkatlas` reference. The only listed worktree is this checkout.

## Preserved withdrawal prototype

The prototype remains uncommitted on `main` in exactly these pre-existing paths:

- `services/Atlas.Sidecar/CollectionStore.cs`
- `tests/Atlas.Sidecar.Tests/CollectionTests.cs`
- `tools/devtools/public/app.js`
- `tools/devtools/public/index.html`

An independent recovery branch, `codex/recovery-withdrawal-prototype` at `617ebf3`, contains the same tracked four-file diff relative to `main`. Untracked user-supplied visual references remain under `assets/` and were not added to a commit.

The prototype adds schema v7 `withdraw_journal`, same-format Emerald managed-copy preview/commit, lock/occupied-slot/stale-hash checks, ownership deletion in the same database transaction, idempotent operation IDs, startup reconciliation, focused tests, and a DevTools evaluation surface. It does **not** enter the production Tauri allowlist or TypeScript types, does not write an original/external save, and leaves `nativeWrites`/`transfers` capabilities false. Audit currently checks deposit journals but not withdrawal journal states; that is a hardening item.

Verification with the preserved prototype on 2026-11-27:

- `npm run test:sidecar`: 29 passed, 0 failed.
- `npm run devtools:smoke`: passed existing fixture/import/deposit/retry/audit flow.
- NuGet vulnerability lookup warned because the service index was unavailable; package restore/test execution still completed.
- The smoke script does not yet execute the withdrawal flow.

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

Immediate next task is withdrawal prototype hardening described in `ROADMAP.md`: audit coverage, recovery/conflict and migration tests, production typed contract/review UI, full `npm run verify`, and a promotion decision. Phase 3 production UI foundation follows. PKForge, FullDex, emulator adapters, external native writes, cross-generation transfers, Drive, collection restore, and real gameplay remain unintegrated or unverified.
