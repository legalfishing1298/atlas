# Atlas contributor instructions

Atlas is a local-first Pokémon gameplay, collection, transfer, and preservation app. Read only the documents relevant to the current milestone; start with `docs/PROGRESS.md` and `docs/ROADMAP.md`.

## Non-negotiable boundaries

- Never access or modify a personal save, ROM, collection, key, firmware, credential, or cloud account without explicit authorization. Tests use disposable generated fixtures.
- Never distribute ROMs, keys, firmware or personal saves. Pokémon artwork needs verified redistribution rights, with one exception the owner chose on 2026-11-27: `art/` in this private repository, for non-commercial use among friends. Do not add other artwork, publish the repository or builds publicly, or copy `art/` elsewhere without asking.
- Party Pokémon are out of scope. Only boxed Pokémon may be displayed or transferred.
- A drag or preview only stages work. Do not report success before the backend verifies and commits it.
- Preserve immutable native data, permanent Atlas identity, provenance, backups, and one active logical location. Reject ambiguity rather than duplicate ownership.
- No arbitrary Pokémon generation/editing, cloning, legalization, shiny toggles, item generation, or invented history.
- Do not enable original/external save writes without documented transaction design, disposable fixtures, interruption recovery, and gameplay validation.
- The backend enforces restrictions; the UI never simulates unavailable capabilities.
- Use established upstream libraries and adapters before writing replacements. Record every investigation in `docs/UPSTREAM.md` or `docs/PKFORGE_PARITY.md`.
- Preserve unrelated and uncommitted work. Never use destructive Git operations. Use a separate branch/worktree for concurrent agents.

## Architecture

- **Build upon PKForge.** `upstream/PKForge` is a pinned submodule (with its PKHeX fork) and is the only Pokémon engine, bank, converter, history and backup implementation. Do not edit it in place or reimplement what it provides.
- `services/Atlas.Sidecar`: Atlas's desktop host over PKForge (managed copies, reviewed requests, operation journal). Never expose PKForge's generation, editing or legalization services.
- `apps/desktop`: React/TypeScript interface in a Tauri shell. Rust owns file dialogs, stable reads and the host process.
- `archive/atlas-v1` and tag `atlas-v1-final` hold the previous implementation. DevTools was retired there.
- Clone with `git clone --recurse-submodules`.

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

## Handoff between agents

Claude and Codex take turns on Atlas. Assume another agent has work in progress.

- One agent per task and per set of files. Work in your own worktree; do not edit, switch, clean or remove another one.
- Before stopping or running low on usage: commit and push, then record in `docs/PROGRESS.md` what is done, what is not verified, the branch and the next step. Mark unfinished work as unfinished (this is the one case for pushing an unverified milestone, on its own branch, never `main`).
- Before starting: read that handoff and base your branch on the pushed branch it names. Uncommitted work does not travel. In a new worktree run `git submodule update --init --recursive`.
- Name branches `claude/<task>`, `codex/<task>` or `feature/<task>`.
- Finish with a pull request. Do not merge your own; the owner has it reviewed first. Do not delete branches.

## Working method

1. Read `docs/PROGRESS.md`, then the task-specific document.
2. Search targeted files/symbols; avoid generated output, binaries, dependency trees, and repeated upstream scans.
3. Make one focused milestone with no unrelated rewrite.
4. Run targeted tests, then `npm run verify` at integration milestones.
5. Update `PROGRESS.md` (work, files, verification, test results, branch, issues, next task), `ROADMAP.md`, compatibility/evidence, and upstream records when facts change.
6. Review the diff and sensitive-file boundary before committing. Push only verified milestones and distinguish local work from published work.

Build commands and test tiers are in `docs/TESTING.md`. Product requirements are in `docs/PRODUCT.md`; UI direction in `docs/UI_DESIGN.md`; safety and transfer rules in `docs/SECURITY.md` and `docs/TRANSFER_RULES.md`.
