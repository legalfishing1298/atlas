# Atlas DevTools

A development-only harness for exercising the real Atlas backend without the
production interface. It is not Atlas, and it is not shipped.

- Talks to the **real** `Atlas.Sidecar` process. There is no mock backend.
- Uses its own data directory, so it never touches `.local/development` or a
  production collection.
- Lives entirely in `tools/devtools` plus two npm scripts, so it can be deleted
  without affecting `apps/desktop` or the backend.

## Run

```sh
npm run sidecar        # publish the sidecar once (or just use the debug DLL)
npm run devtools       # http://127.0.0.1:4319
```

The bridge picks whichever sidecar artifact was built most recently — the
bundled binary or the debug DLL — and reports which one on startup. A stale
bundle cannot silently shadow newer source.

Data lives in `.local/devtools/` (gitignored):

| Path | Contents |
|---|---|
| `.local/devtools/` | collection database for the harness |
| `.local/devtools/exports/` | `.atlas` collection backups |
| `.local/devtools/fixtures/` | synthetic Emerald fixture |
| `.local/devtools/devtools.log` | one JSON line per backend call |

Override the location with `ATLAS_DEVTOOLS_DATA` and the port with
`ATLAS_DEVTOOLS_PORT`.

## Smoke test

```sh
npm run devtools:smoke
```

Spawns the bridge on an isolated port and temporary directory, then drives:

```
fixture -> import -> inspect -> preview -> apply -> idempotent retry
        -> mismatched-operation rejection -> audit -> diagnostics
```

It fails loudly if preview mutates state, if a retry writes twice, or if the
audit reports findings.

## What the harness can do today

- Import a save as an exact managed copy with an immutable initial backup
- Inspect save metadata, box layout, and boxed Pokémon
- Compare a save with any of its backups
- Create, rename, and delete empty boxes
- Move, favorite, lock, and unlock stored Pokémon
- Preview and apply an Emerald managed deposit
- Preview and apply an Emerald managed-copy withdrawal when the preserved prototype is present
- Export a standalone `.atlas` collection backup
- Run the SQLite integrity audit
- Generate a disposable synthetic Emerald fixture from the test assembly
- Read the bridge call log

## What it deliberately cannot do

These are not implemented in the backend yet, so the harness shows them as
unavailable rather than faking success:

- Withdrawals to original or external game saves (the prototype changes only Atlas's managed copy)
- Writes to external or original save files
- Cross-generation transfers
- Emulator detection, installation, configuration, or launching
- Google Drive authentication and synchronization

## Safety

- The bridge binds `127.0.0.1` only.
- `export_collection` is the only file-writing path, and the destination is
  generated inside `.local/devtools/exports`; the browser cannot choose it.
- Imports read the uploaded bytes and hand them to the sidecar; the user's
  original file is never opened for writing.
- The synthetic fixture is produced by the test assembly, not by production
  code. No personal save is required or modified.

## Removing it

Delete `tools/devtools`, remove the `devtools` and `devtools:smoke` entries from
`package.json`, and delete `.local/devtools`. Nothing else references it.
