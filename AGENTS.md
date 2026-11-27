# Atlas contributor instructions

Atlas is a local-first Pokémon gameplay, collection, transfer, and preservation app. Read only the documents relevant to the current milestone; start with `docs/PROGRESS.md` and `docs/ROADMAP.md`.

## Non-negotiable boundaries

- Never access or modify a personal save, ROM, collection, key, firmware, credential, or cloud account without explicit authorization. Tests use disposable generated fixtures.
- Never distribute ROMs, keys, firmware, personal saves, or Pokémon artwork without verified redistribution rights.
- Party Pokémon are out of scope. Only boxed Pokémon may be displayed or transferred.
- A drag or preview only stages work. Do not report success before the backend verifies and commits it.
- Preserve immutable native data, permanent Atlas identity, provenance, backups, and one active logical location. Reject ambiguity rather than duplicate ownership.
- No arbitrary Pokémon generation/editing, cloning, legalization, shiny toggles, item generation, or invented history.
- Do not enable original/external save writes without documented transaction design, disposable fixtures, interruption recovery, and gameplay validation.
- Production UI and DevTools must use the same backend. DevTools is temporary and must never simulate unavailable capabilities.
- Use established upstream libraries and adapters before writing replacements. Record every investigation in `docs/UPSTREAM.md` or `docs/PKFORGE_PARITY.md`.
- Preserve unrelated and uncommitted work. Never use destructive Git operations. Use a separate branch/worktree for concurrent agents.

## Architecture

- `apps/desktop`: React/TypeScript production UI in a Tauri shell.
- `services/Atlas.Sidecar`: authoritative C#/.NET Pokémon processing and SQLite persistence.
- `tools/devtools`: development-only frontend using the real sidecar.
- Backend policy and data integrity belong in C# (or an adopted upstream engine), not UI code.
- Rust owns narrow native capabilities such as file dialogs, stable file reads, and process isolation.
- The frontend receives typed, honest capability/evidence states through the documented protocol.

## Efficiency and communication

- Search for specific files and symbols; reuse `docs/UPSTREAM.md` and `PKFORGE_PARITY.md` before reopening upstream trees. Keep terminal output short; do not retry identical failing commands.
- Use medium reasoning by default; low for styling/docs/Git, high for PKForge, save processing, transfers, sync conflicts and architecture. Say so if the user should change the setting.
- Avoid parallel agents, broad re-reviews and repeated screenshots without need. Never trade away testing or save integrity to save tokens.
- Report briefly: done, test results, decisions, blockers, next milestone. The user is learning Git; explain Git actions plainly.
- Suggest a fresh conversation when context grows large.

## Git and GitHub

- `origin` is the private `legalfishing1298/atlas`. `old-origin` is inaccessible history; do not push there or to any upstream project.
- After each verified milestone: review, test, check for sensitive files, update docs, commit, push, and confirm the remote commit. Report push/auth failures immediately.
- No force pushes or history rewrites without explicit approval.

## Working method

1. Read `docs/PROGRESS.md`, then the task-specific document.
2. Search targeted files/symbols; avoid generated output, binaries, dependency trees, and repeated upstream scans.
3. Make one focused milestone with no unrelated rewrite.
4. Run targeted tests, then `npm run verify` at integration milestones.
5. Update `PROGRESS.md` (work, files, verification, test results, branch, issues, next task), `ROADMAP.md`, compatibility/evidence, and upstream records when facts change.
6. Review the diff and sensitive-file boundary before committing. Push only verified milestones and distinguish local work from published work.

Build commands and test tiers are in `docs/TESTING.md`. Product requirements are in `docs/PRODUCT.md`; UI direction in `docs/UI_DESIGN.md`; safety and transfer rules in `docs/SECURITY.md` and `docs/TRANSFER_RULES.md`.
