# Architecture

```text
React UI (apps/desktop) → Tauri/Rust shell (allowlist, dialogs, one process per request)
  → Atlas host (services/Atlas.Sidecar, net11.0, JSON-line protocol v1)
    → PKForge.Domain / Engine / Infrastructure (upstream/PKForge, net10.0, unmodified)
      → PKForge's PKHeX fork
```

## Reused from PKForge

`SaveEngine`/`SaveEngineSession` (parse, export, release, import), `CrossFormatConverter`, `TransferPreviewService`, `BankTransfers`, `FileBankService`, `FilePokemonHistoryStore`, `SafeSaveWriter`, `FileBackupService`, `AtomicFile`.

## Added by Atlas

`ManagedSaveAccess` (only Atlas's copies are writable; ids are GUIDs, never paths), preview/confirm requests tied to the save hash, operation journal with startup recovery (PKForge's two-step move is not crash-safe), immutable native copies, one process lock. No generation or editing methods exist in the protocol.

## Options considered

| | A: fork whole app | B: portable backend (chosen) | C: add parts to old Atlas |
|---|---|---|---|
| Desktop/SteamOS | No (Android MAUI) | Yes | Yes |
| Reuse | Everything, Android only | Domain, Engine, Infrastructure and their tests | Partial |
| Effort to working app | Very high (platform rewrite) | Low | Medium, with two engines |
| Mobile later | Android | Libraries reusable on .NET; iOS needs its own host | Same as B |

## Planned

Emulator adapters (detect, install, version, launch, isolated config, save location, controls, process/session, safe flush, errors), external-write transaction (closed game, stable file, backup, temp serialize, reparse, replace, verify, reconcile, recover), sync of immutable versioned records with one ownership writer.
