# Data layout (`$ATLAS_DATA_DIR/core`)

- `saves.json`, `saves/{id}.sav` (managed working copies), `originals/{id}.sav` (untouched import).
- `bank/`, `backups/`, `pokemon-history/`: PKForge's own formats (`backups` keeps 10 versions).
- `native/{sha256}.bin`: immutable copy of every moved record.
- `journal/{operationId}.json`: `prepared`, `committed`, `aborted` or `conflict`.

Recovery compares the save hash with the journal's before/after hashes and makes the Bank match; anything else is a conflict that pauses transfers. The old SQLite collection is not read or migrated.
