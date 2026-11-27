# Atlas

**Play. Collect. Transfer. Anywhere.**

Atlas is a local-first, cross-platform Pokémon gameplay, collection, transfer, and preservation application under active development. It is not yet a production save-transfer tool.

The current committed foundation is a Tauri/React desktop workbench backed by a C#/.NET sidecar and SQLite collection. It can import exact managed copies of supported native saves for read-only inspection, manage 30-slot Atlas boxes, deposit a boxed Pokémon from a generated Emerald managed copy through a reviewed journaled transaction, compare backups, track basic current/lifetime LivingDex registration, and export a verified collection backup. Original files and party Pokémon remain untouched.

An uncommitted withdrawal prototype is intentionally preserved in the checkout and on `codex/recovery-withdrawal-prototype`. It has focused unit tests and a DevTools evaluation UI, but it is not exposed by the production Tauri/TypeScript contract and does not write original or external saves. See [progress](docs/PROGRESS.md).

## Develop

Prerequisites: Node 24+, npm, Rust/Cargo, .NET SDK 11.0.100, and Tauri platform prerequisites.

```sh
npm ci
npm run dev
npm run verify
```

Development data and dependency caches live under ignored `.local/`. The browser preview cannot access the native database. `npm run devtools` launches the development-only real-backend harness; it is not the production UI.

## Git workflow

The repository is private: <https://github.com/legalfishing1298/atlas>. Commits are local snapshots until pushed.

```sh
gh auth login
gh repo clone legalfishing1298/atlas
git pull --ff-only
git worktree add -b agent/task-name ../Atlas-agent   # separate folder for a second agent
git worktree add -b recover/name ../Atlas-old <commit> # inspect an earlier version
```

GitHub Actions and Releases are not set up yet.

## Project guide

- [AGENTS.md](AGENTS.md): permanent contributor and safety instructions.
- [Product](docs/PRODUCT.md), [UI design](docs/UI_DESIGN.md), and [architecture](docs/ARCHITECTURE.md).
- [Progress](docs/PROGRESS.md) and [roadmap](docs/ROADMAP.md) for the current handoff.
- [API contract](docs/API_CONTRACT.md), [data schema](docs/DATA_SCHEMA.md), and [transfer rules](docs/TRANSFER_RULES.md).
- [Upstream index](docs/UPSTREAM.md) and [PKForge parity](docs/PKFORGE_PARITY.md).
- [Testing](docs/TESTING.md), [compatibility](docs/COMPATIBILITY.md), [security](docs/SECURITY.md), and [third-party notices](docs/THIRD_PARTY_NOTICES.md).

No ROMs, console keys, firmware, personal saves, or Pokémon artwork are distributed. Licensing, artwork rights, packaging, and actual gameplay/native-write validation remain release gates.
