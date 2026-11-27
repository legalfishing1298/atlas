> **Interface override (2026-11-27):** [INTERFACE_DIRECTION.md](INTERFACE_DIRECTION.md) supersedes prior visual/navigation requirements. Product functionality and safety requirements remain.

# Architecture — foundation milestone

- `apps/desktop`: React/TypeScript/Vite development workbench with replaceable navigation and review components; Tauri 2 Rust shell. No fabricated collection data.
- `services/Atlas.Sidecar`: C#/.NET executable owns persistence and PKHeX inspection. Self-contained single-file publish includes native SQLite libraries (runtime extracts only under the collection's `runtime` directory).
- `tests/Atlas.Sidecar.Tests`: xUnit isolated temporary DBs and synthetic native bytes. No fixture generator exists in production code.
- `scripts/platform.mjs`: fail-closed host-to-.NET-RID mapping. SteamOS packaging accepts native Linux x64 only and requests an AppImage; actual Deck runtime evidence is tracked separately.
- `docs/references`: supplied design references, unchanged. `SPECIFICATION.md` is the supplied master prompt, preserved as product requirements, not an expansion of user authorization.

Protocol version 1: one JSON-line request/response per child process. Rust serializes requests with a mutex; sidecar uses SQLite transactions and constraints. Frontend allowlist: state, save detail, box create/rename/delete, preferences and audit. Import has dedicated prepare/confirm/cancel native commands and no frontend arbitrary-path or byte argument. Prepared bytes live in Rust memory behind an opaque token and are discarded on cancellation or successful commit. No frontend shell/fs capability. Sidecar executable is fixed by the bundle, never provided by UI. File and request sizes and sidecar completion are bounded. No network server in packaged runtime.

Migration 1 creates initial empty Box 1. Migration 2 adds source filenames and save backup records; an existing v1 database is copied and integrity-checked before migration. SQLite WAL + FULL synchronous, foreign keys and version check. Snapshot data, save index, initial backup and event commit in one SQLite transaction: there are no native-file writes in this milestone. Future filesystem/native transfer protocol must be separately designed; SQLite atomicity does not establish native-save atomicity.

Debug data: `.local/development`, or explicit `ATLAS_DATA_DIR` override. Release: OS app data / `collections/default`; environment path override deliberately ignored. Debug and release may share WebView cache but not database roots. No dev Pokémon are seeded.

Current design decisions: use semantic CSS rather than add Tailwind/Motion before needed; per-request sidecar keeps shutdown/recovery straightforward. The UI uses DOM spatial navigation over the standard Gamepad API rather than a platform-specific controller service, preserving keyboard/touch access and keeping Steam Input remapping external. Long-lived streaming/cancellation will be needed for larger workloads. Names/boxes are unpaginated at this early stage. Identity matching, withdrawal and cross-game transfer adapters remain outstanding.

Schema v6 adds durable managed-deposit journaling and startup reconciliation. `preview_deposit` is an allowlisted nonmutating operation requiring the inspected source hash. `deposit_pokemon` requires an operation ID, reviewed source hash and exact destination; unreviewed legacy payloads are rejected. A matching committed ID is an idempotent acknowledgment, not another write. The same reviewed request is retained by the frontend after uncertain responses. See TRANSFER_RULES.md for scope and DATA_SCHEMA.md for persistence. The generic C# deposit helper remains available for isolated unit fixtures; production calls enter through the validated dispatch boundary.
