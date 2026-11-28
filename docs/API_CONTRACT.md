# Host contract

One JSON line `{version:1, method, payload}` → `{version:1, ok, result | error}`. Data lives in `$ATLAS_DATA_DIR/core`. Types: `apps/desktop/src/api.ts`.

| Method | Payload → result |
|---|---|
| `state` | → saves, bank (boxes, entries), recent operations, `needsAttention` |
| `inspect_save` / `import_save` | `{bytes}` / `{name, bytes, filename}` (Rust import commands only) |
| `read_save` | `{saveId}` → hash, read-only reason, boxes. Party is never returned |
| `backups` | `{saveId}` → list |
| `preview_update` / `update_save` | Native commands only: replace a managed copy with a chosen played file after review (`prepare_save_update`, `confirm_save_update`) |
| `export_save` | Native command only: the system dialog picks a path; existing files and Atlas's data folder are refused; the new file is hash-verified |
| `preview_batch` | `{saveId, expectedHash, moves[]}` → per-move refusal, changes, warnings, legality; writes nothing |
| `apply_batch` | `{operationId, saveId, expectedHash, moves[]}` → state; all moves in one write, or none |
| `session_start` / `session_finish` / `session_discard` | Native launcher only. A session locks its save against moves, export and update |
| `bank_detail` | `{bankId}` → read-only facts, IVs/EVs, moves, `atlasId`, observed `journey` |

Sprites come from the native `configure_sprite_pack` / `sprite_pack_status` / `pokemon_sprite` commands, reading only the user-chosen folder.

Committed operation IDs are idempotent; reuse with different arguments fails. Stale hashes, occupied slots, unwritable layouts and unresolved conflicts fail closed. A client never infers success from a timeout. Error codes and progress events are not yet defined.
# Compatibility catalog

The read-only sidecar command `compatibility` returns schema version 1 and per-game
capability evidence. See [FRONTEND_HANDOFF.md](FRONTEND_HANDOFF.md) for result fields,
limitations and the pending production allowlist integration.

