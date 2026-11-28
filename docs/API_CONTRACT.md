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


# Game library and new playthroughs (Tauri commands)

- `add_game()` opens the system picker and returns the registered game or null. One file per game: a second file of a game already in the library is refused unless the kept file is missing, in which case it is replaced. `game_library()` lists registered games, each with `game` (the Pokémon game its header identifies, or null), `found` (file still present) and `saves` (managed save ids that play from this file).
- `play_new(gameId)` runs a recognised, installed game with no save in a private folder under `new-games/`. Result `{outcome:"none"}` when the game saved nothing (the folder is removed), or `{outcome:"saved", import}` where `import` is the same review as `prepare_save_import`. Nothing is added until `confirm_save_import(token, name)`, which then links the new save to the game file. The played file stays in `new-games/` either way.
- Files dropped on the window are read by Rust from the system drop event (the page never passes a path) and registered with the same header checks. The host emits `atlas:drop-hover` (boolean) and `atlas:games-added` (`{added, errors}`).

# Pokémon facts

`read_save` box entries and `bank_detail` include read-only `types`, `ball`, `originGame`, `metLocation`, `metLevel`, `metDate` (empty when the format has no date), `fatefulEncounter`, `ribbons` and `marks` (counts of earned ones), decoded by PKForge. They are display facts; transfer decisions still come from `preview_batch`.

# Atlas notes

`pokemon_notes {atlasId}` returns `{favorite, protected, notes, tags, teams}` for a known identity. `set_pokemon_notes {atlasId, notes}` validates and stores them (Atlas data only). A protected Pokémon's deposit or withdrawal is refused in `preview_batch` and `apply_batch`. Boxed save records include `atlasId` (null when unknown or ambiguous) and `protected`; Bank entries include `protected`.

`pokemon_profile {atlasId}` returns the Pokémon's facts plus `where`, `stats`, `abilityEffect`, `moveDetails`, `ribbonList` (`earned`, `count`, `obtainable`), `journey` (observed steps only) and `notes`. Errors when Atlas does not know the identity or cannot find it exactly once in its save.
