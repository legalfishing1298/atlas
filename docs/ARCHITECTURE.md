# Architecture

## Current implementation

```text
React/TypeScript UI (apps/desktop)
        │ narrow Tauri commands
Tauri/Rust native shell
        │ JSON-line protocol v1; serialized short-lived process
C#/.NET sidecar (services/Atlas.Sidecar)
        │
PKHeX.Core + SQLite collection
```

`apps/desktop` is the production client. Rust owns stable file reads, native dialogs, local asset folder selection, process limits, and the sidecar allowlist. The sidecar is authoritative for parsing, collection policy, ownership, journals, persistence, and audits. `tools/devtools` is an isolated development harness using the real sidecar; it must not become a competing backend or production interface.

The current database is local and single-writer. Content-addressed immutable snapshots retain imported saves and native Pokémon records. Physical Atlas locations are separate from individual identity. Managed deposit changes, ownership, LivingDex observation, events, backups, and journal completion use SQLite transactions. This atomicity does not prove external-file save safety.

See `API_CONTRACT.md` and `DATA_SCHEMA.md` for exact boundaries.

## Target internal systems

- **Atlas Core:** Pokémon identity, storage, native processing, transfers, provenance, compatibility, and preservation. PKForge is the preferred foundation pending verification.
- **Atlas Play:** emulator adapters, FullDex enhancements where verified, game sessions, graphics, and controls.
- **Atlas Setup:** discovery, installation/configuration, hardware defaults, and Steam integration inspired by EmuDeck.
- **Atlas Saves:** playthroughs, native saves, backups, comparison, conflict recovery, and export.
- **Atlas Sync:** Google Drive versioning, device handoff, and ownership-writer coordination.
- **Atlas Assets:** versioned rights-reviewed 2D sprites, game art, ribbons/items, and metadata.
- **Atlas Interface:** one responsive consumer application over typed capabilities.

These are coherent internal boundaries, not user-managed applications. Prefer a portable .NET library or typed local sidecar for adopted PKForge code. Do not rewrite working C# merely to match Rust/TypeScript, and do not maintain multiple authoritative Pokémon engines.

## Emulator adapter contract (planned)

One interface per emulator, implementing applicable capabilities: installation detection, install, version, update, launch, isolated configuration, native save location, display and controller settings, process monitoring, session lifecycle, safe save flush, and error reporting. Verify integrity of downloads; never overwrite a user's existing configuration without authorization. Mobile cannot be assumed to support desktop subprocesses.

## Future transaction boundary

Any external save mutation needs a multi-resource protocol beyond SQLite: verify the game is closed and file stable; create and validate backup; build nonmutating plan; serialize to a temporary target; reparse and compare invariants; durably prepare operation; atomically replace where supported; verify on disk; reconcile ownership; complete journal; recover idempotently after interruption. Ambiguous evidence becomes a conflict, never silent success.

Cloud synchronization must exchange immutable/versioned records rather than a live SQLite file. One authoritative writer coordinates ownership-changing operations; conflicting gameplay progress is preserved as both versions.
