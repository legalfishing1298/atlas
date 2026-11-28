# Compatibility catalog handoff

**Status (Claude, 2026-11-27):** merged into `rebuild/pkforge-foundation`. `add_game` and `game_library` are wired to Add Game and the Library; `play_new` now bootstraps a new playthrough (see API_CONTRACT.md). Still open: the `compatibility` sidecar command is not yet in the Rust read-only allowlist or the interface.

## Real game adder (independent of saved progress)

Call Tauri `invoke("add_game")` from Add Game, replacing the current
`prepare_save_import` call. It opens the native file picker and returns null on
cancel or a RegisteredGame: id (SHA-256), title (header text), console, format,
gameCode, revision, bytes, path. Call `invoke("game_library")` to list registered
games independently of saves. Keep Import Save as a separate action.

GB/GBC/GBA/DS headers and checksums identify the format independently of filename;
DS executable bounds are also checked. A 512 MiB game ceiling replaces the save
importer's unrelated 16 MiB limit for this path. Imports link the selected file
and store device-local metadata, without copying ROMs or creating fake saves.
Identical content deduplicates by SHA-256; selecting a moved copy relinks it.
Corrupt registry data reports an error instead of overwriting the library.

This supplies library registration only: launching a brand-new playthrough still
needs a save/session bootstrap path. Existing play(saveId) requires a managed
native save. Do not feed ROM-library IDs to that command or label all registered
formats playable. Region/hack authenticity and archives remain unverified.

## Emulator adapter checkpoint

Existing choose_rom/play commands now select mGBA or melonDS from the managed
save's game name. emulator_status retains its existing top-level mGBA fields
and adds an adapters array (name, available, consoles, extensions,
nativeSaveExtension, sessionVerified, installation, shutdown).
melonDS is experimental: macOS launch copies the app into the session runtime
directory with a portable/melonDS.toml containing Instance0 save paths.
It uses the existing game.sav session and PKForge reconciliation on normal exit.
Failed process exits retain the session for explicit recovery.
Other OS launch paths fail before opening a session until isolation is implemented.
DS detection currently checks game-code families only; it does not authenticate
ROM hashes, hacks, regional coverage or full ROM integrity. Archives unsupported.
Installation remains manual. No installed melonDS bundle was found for a runtime
check; nine Rust tests pass but gameplay/save flushing remain unverified.

Branch: codex/compatibility-registry. No production UI files changed.

Sidecar protocol command: `compatibility`, payload `{}`, read-only.
Result: `{ schemaVersion: 1, games: Game[] }`.
Each game has id, name, generation, console, region, revision, romHack,
emulatorCandidates, capabilities, verifiedOperatingSystems and knownIssues.
Each capability is `{status, basis, lastVerified?}`; current statuses are
planned, unsupported and verified. Verification is scoped by basis, never a
blanket claim for a generation, region, revision or operating system.

Capabilities distinguish identification, emulator availability, launch, discovery,
import, read, managed write, external write, deposit, withdrawal, forward/backward
transfer, historical preservation and enhanced rendering.

Claude: add `compatibility` to the Rust read-only method allowlist and define the
TypeScript result type before invoking it through the production interface.
No confirmation or progress events are needed for this read operation. The usual
sidecar error envelope applies. This catalog is informational; existing transfer
validation remains authoritative. Do not enable actions solely from its statuses.

45 targets cover the requested official titles and four hacks. Unverified revisions,
DLC, platforms and hacks remain explicit. FullDex and external replacement remain
unsupported. Existing fixture evidence is attributed to earlier tests, not new
gameplay tests.
