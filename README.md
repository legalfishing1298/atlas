# Atlas

Current UI direction: a temporary integration workbench. Previous mockups and navigation requirements are superseded; see [interface direction](docs/INTERFACE_DIRECTION.md).

Every Pokémon. Every generation. One home.

Atlas is a local-first desktop Pokémon preservation application under development. **This is the foundation milestone, not a production save-transfer tool.**

Implemented: a native Tauri/React application with five destinations, persistent 30-slot Atlas boxes, create/rename/delete-empty-box operations, occupied-slot rendering, favorites, enforced protection locks and in-Atlas moves, current and lifetime LivingDex views, light/dark/system themes, a SQLite integrity audit, verified standalone collection-backup export, and official-game save import through PKHeX.Core. Import is reviewed before committing an exact managed copy and immutable initial backup. For Emerald, the user reviews a boxed Pokémon and its destination before applying a deposit: one validated native record is removed from the managed working copy, the serialized result is reparsed, the lossless record receives a permanent UUID and Atlas slot, and all database changes commit transactionally. Successful deposits register species/forms for the lifetime LivingDex while current membership remains derived from active Atlas locations. The original disk file is never changed and party Pokémon are never exposed. User-selected local PNG and GLB packs provide offline sprites and animated models with honest fallbacks.

All official games named in the specification have explicit registry entries. Emerald has a synthetic byte-level import-and-deposit fixture; other parser-enabled official formats are restricted to inspection and exact-copy import. Gameplay verification remains pending. Legends: Z-A Switch 2 Edition equivalence and all four ROM-hack candidates remain unsupported or unverified. Writes to original/external saves, native-save linking/refresh/export/restore, collection-backup restore/import, withdrawals, cross-generation transfers, Google Drive sync and bundled Pokémon artwork remain unavailable. No real personal save was modified in development.

## Develop

Prerequisites: Node 24+, npm, Rust/Cargo, .NET SDK 11.0.100, and platform Tauri build tools. On this Apple Silicon Mac, these have been installed and verified. See [BUILD](docs/BUILD.md).

```sh
npm ci
npm run dev
```

The launcher publishes a self-contained .NET sidecar then starts Tauri and Vite. Development data and dependency caches live in `.local/`; debug builds are visibly labeled and never use production collections. The browser preview alone cannot access the native database.

```sh
npm run build          # native release bundle (unsigned)
npm run build:debug    # native debug bundle, isolated workspace data
npm run build:steamos  # Linux x64 AppImage; must run on a native Linux x64 host
npm run verify         # UI, C#, and Rust tests
```

Read [PROGRESS](docs/PROGRESS.md), [COMPATIBILITY](docs/COMPATIBILITY.md), [SECURITY](docs/SECURITY.md), and the supplied [SPECIFICATION](docs/SPECIFICATION.md) before further work. Licensing and asset redistribution remain release gates; nothing has been published.
