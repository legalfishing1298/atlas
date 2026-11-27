# Backend contract

## Runtime boundary

The packaged app uses protocol version 1 over one JSON line to one short-lived `Atlas.Sidecar` process. Requests are `{version, method, payload}`. Responses are `{version, ok, result}` or `{version, ok:false, error}`. Rust serializes calls, limits UI payloads, applies a 45-second timeout, chooses the fixed bundled executable, and exposes only allowlisted methods. No packaged HTTP server exists.

The development-only DevTools bridge invokes the same sidecar protocol against an isolated data directory. Its HTTP surface is not a production API and does not establish frontend availability.

## Current committed UI methods

| Method | Effect |
|---|---|
| `state` | Return boxes, saves, compatibility evidence, preferences, stored Pokémon, LivingDex registrations, journals, and capability flags. |
| `create_box`, `rename_box`, `delete_box` | Manage physical Atlas boxes; deletion requires empty box. |
| `preferences` | Set an allowlisted preference value. |
| `audit` | Verify SQLite, foreign keys, journals, logical locations, and content hashes. |
| `save_detail`, `compare_save_backup` | Read a managed save and compare it with a stored backup. |
| `preview_deposit` | Build a nonmutating Emerald managed-copy plan tied to a source hash and exact slot. |
| `deposit_pokemon` | Commit the reviewed deposit idempotently through its operation ID. |
| `move_pokemon`, `set_pokemon_flags` | Organize a stored Pokémon; backend enforces locks. |

Native commands outside the generic allowlist own stable save import, collection-backup export, and local visual-asset folder selection. See `SECURITY.md`.

## Uncommitted withdrawal prototype

The preserved Phase 2 work adds sidecar-only `preview_withdraw` and `withdraw_pokemon` methods plus a `withdrawals` state collection and schema v7 journal. It writes only the in-database managed save copy, requires same native format and an empty destination slot, deletes Atlas ownership only inside the verified commit, and is idempotent by operation ID. It is exposed by DevTools for evaluation but is not in the Tauri allowlist or production TypeScript contract. Capability flags remain `nativeWrites:false` and `transfers:false`.

Do not promote it until the production contract has typed request/response definitions, audit covers withdrawal journals, recovery/conflict behavior is complete, UI confirmation is accessible, and broader verification passes.

## Contract rules

- Preview methods do not mutate state and return the current expected hash plus an operation ID.
- Commit methods revalidate every reviewed field. A matching committed ID acknowledges the prior result; reuse with different arguments fails.
- Stale hashes, occupied slots, running/unstable sources, unknown formats, ambiguous identity, and recovery conflicts fail closed.
- Capability flags describe exposed backend availability, not legality or gameplay certification.
- Not yet defined, and required before long-running or emulator operations: structured error codes and progress events.
- Errors are user-safe strings; clients must not infer success from process exit, timeout, or partial state.
