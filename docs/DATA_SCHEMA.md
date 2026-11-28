# Data layout (`$ATLAS_DATA_DIR/core`)

- `saves.json`, `saves/{id}.sav` (managed working copies), `originals/{id}.sav` (untouched import).
- `bank/`, `backups/`, `pokemon-history/`: PKForge's own formats (`backups` keeps 10 versions).
- `native/{sha256}.bin`: immutable copy of every moved record.
- `identities.json`: permanent Atlas identities: fingerprints of every observed form (PKForge soul + IVs + evolution family; exact bytes for Gen 1–2 and unparsed hacks), one logical location, first original. A match already in the Bank, recorded in another save, ambiguous, or already present in a destination is refused.
- Sprites: a user-chosen folder, else `$ATLAS_DATA_DIR/sprites` if present. Never shipped or committed.
- A batch is one journal entry listing its moves; older single-move entries still load.
- `journal/{operationId}.json`: `prepared`, `committed`, `aborted` or `conflict`.

Recovery compares the save hash with the journal's before/after hashes and makes the Bank match; anything else is a conflict that pauses transfers. The old SQLite collection is not read or migrated.
