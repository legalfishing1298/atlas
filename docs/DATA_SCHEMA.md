# Data layout (`$ATLAS_DATA_DIR/core`)

- `saves.json`, `saves/{id}.sav` (managed working copies), `originals/{id}.sav` (untouched import).
- `bank/`, `backups/`, `pokemon-history/`: PKForge's own formats (`backups` keeps 10 versions).
- `native/{sha256}.bin`: immutable copy of every moved record.
- `identities.json`: permanent Atlas identities: fingerprints of every observed form (PKForge soul + IVs + evolution family; exact bytes for Gen 1–2 and unparsed hacks), one logical location, first original. A match already in the Bank, recorded in another save, ambiguous, or already present in a destination is refused.
- Game icons: `$ATLAS_DATA_DIR/game-icons`, matched by file name (e.g. `FireRed_Icon.png`); drawn Atlas art otherwise. Falls back to bundled `art/game-icons`.
- Sprites: a user-chosen folder, else `$ATLAS_DATA_DIR/sprites` if present, else bundled `art/sprites`.
- A batch is one journal entry listing its moves; older single-move entries still load.
- `journal/{operationId}.json`: `prepared`, `committed`, `aborted` or `conflict`.

Recovery compares the save hash with the journal's before/after hashes and makes the Bank match; anything else is a conflict that pauses transfers. The old SQLite collection is not read or migrated.

`sync/` (this device only, never uploaded): `state.json` (device id and name, last agreed version, collection id, main device), `backups/` (`before-*` last 10, `conflict-*` all), `applying.atlas.zip` while a replace is in progress. A snapshot is a zip of `manifest.json` (`atlas-collection`, version 1, paths with SHA-256) and the files listed in `SYNC.md`. In Drive each version is one file with `appProperties` `atlas`, `content`, `writer`, `wn`, `set` (collection id), `p0`–`p7` (parents) and `kept`.
