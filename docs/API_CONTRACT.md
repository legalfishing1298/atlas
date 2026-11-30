# Host contract

The iPhone app answers the same Tauri command names in process (`apps/ios/Atlas.Mobile/MobileCommands.cs`): the page posts `{command, args}` to `webkit.messageHandlers.atlas` and gets `{ok, result | error}`. `atlas_request` keeps the desktop allowlist and 4 KiB limit. Desktop-only commands (setup, emulator downloads, sprite folders, folder scans, Play for an imported save) are refused on iPhone. `emulator_status` reports mGBA as built in; `play_new` runs a library game in the built-in player and returns the same `{outcome}` as desktop.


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

# First-run setup (Tauri commands)

- `setup_status()` → `{completed, platform: "macos"|"windows"|"linux", steamDeck, emulators[]}`. Each emulator: `name`, `purpose`, `consoles`, `extensions`, `available`, `path` ("Flatpak" for Flatpak installs), `located` (a user-chosen location is stored), `downloadUrl` (official page), `flatpak` (Flathub id), `fullscreen`, `controller`, `isolation` (plain statements of what the adapter does) and `gameplayVerifiedOn` (platforms with owner-confirmed play). `completed` is false until `finish_setup()` writes `device-config/setup.json`.
- `open_download_page(name)` opens the official page for `mGBA` or `melonDS` in the browser. The address is Atlas's constant; Atlas never downloads, installs or clears quarantine.
- `emulator_download_plan(name)` → what a download would do, for the user to confirm: `method` (`download`, or `flatpak` on Linux with Flatpak), `file`, `version`, `source` (the official GitHub release URL), `bytes`, `destination`, `check` (SHA-256 or size only), `installer` (Windows mGBA opens its official installer). Refused when the emulator is already found.
- `download_emulator(name)` runs it: only the release files pinned in `emulator_install.rs` (mGBA 0.10.5, melonDS 1.1) over HTTPS from github.com, or `flatpak install flathub <id>`. The size must match exactly, and the SHA-256 too where the release publishes one; nothing is overwritten; on macOS the app keeps the quarantine mark so Gatekeeper checks it on first open. Returns `{installed, message}` only after discovery finds the emulator (or the installer has been opened).
- `locate_emulator(name)` now accepts `mGBA` as well as `melonDS`; the chosen program must be named for that emulator. A located program takes priority over the standard places.
- `scan_folder()` opens a folder picker and lists, without adding anything: `games` (`id`, `file` relative to the folder, `title`, `console`, `game`, `inLibrary`) checked by the game library's header rules; `saves` (`id`, `file`, `bytes`, `besideGame`) by extension (`.sav`, `.srm`, `.dsv`) and size only (not opened); `skipped` reasons; `truncated` past the limits (depth 6, 20,000 entries, 200 candidates). Links, hidden folders, app bundles and Atlas's data folder are never scanned. Paths stay in Rust; the page only gets ids, valid until the next scan.
- `add_scanned_games(ids)` registers the ticked games exactly like Add Game (re-checked, one record per file content) → `{added, errors}`.
- `review_scanned_save(id)` → the same review as `prepare_save_import`; add it with `confirm_save_import(token, name)` or drop it with `cancel_save_import`. When a game file with the same name sits beside the save and PKForge says the save is that game, the imported save is linked to it.

# Display facts and PokéSprite icons

Boxed save records, `bank_detail` and `pokemon_profile` also include `originMark` (PKHeX `OriginMark` name, empty when the games show none; never derived from the record's current game), `ballId`, `heldItemId` (national item index), `affixedRibbon` (PKHeX ribbon property shown as a title, or null) and `earned` (`{id, isMark, count}` for each ribbon or mark the record stores). Ribbon lists contain only stored properties; PKHeX's computed Gen 3 Memory ribbon counts are excluded. `item` is named by the national index, which fixes Gen 3 item names.

Native command `pokesprite_icon(kind, key)` returns a data URI or null. Kinds: `pokemon` (`species:shiny:female`, base form only), `ribbon` (PKHeX property, or `RibbonCountG3Cool:2` for one tier), `origin`, `ball`, `item`. Paths come only from `art/pokesprite/map.json`.

# Releasing Pokémon (recoverable)

- A save release is a batch move `{kind:"release", box, slot}` through `preview_batch` and `apply_batch`: the same review, single scoped write, backup, journal and interruption recovery as a deposit, but the record goes to Atlas's Released store (`released/`, a PKForge `FileBankService`) instead of the Bank. Protected Pokémon are refused.
- `release_bank {operationId, bankIds[]}` moves Bank records to Released; `restore_released {operationId, releasedIds[]}` moves them back to the first free Bank slots; `purge_released {operationId, releasedIds[]}` removes them from Atlas for good. Each is journaled (kinds `bank-release`, `restore`, `purge`), copies before removing, is idempotent per operation id, and is finished or undone by recovery.
- Identity locations gain `released` and `gone`. A record matching a released identity is refused with "Restore it from Released"; one matching a purged identity is refused rather than taken in as new.
- `state.released` lists released Pokémon. `pokemon_profile` includes `place` (`bank`/`released` with id, or `save` with saveId, box, slot and hash) and opens released Pokémon.
- `events {saveId}` returns `{saveId, hash, events[], history[]}` and writes nothing. Each event has `refusal` (null when it can be activated). `activate_event {operationId, saveId, eventId, expectedHash}` backs up and writes the managed copy, journaled as kind `event`, idempotent per operation id.
