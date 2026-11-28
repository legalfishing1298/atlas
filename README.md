# Atlas

**Play. Collect. Transfer. Anywhere.**

Atlas is a local-first, cross-platform Pokémon gameplay, collection, transfer, and preservation application under active development. It is not yet a production save-transfer tool.

Atlas is built on [PKForge](https://github.com/sofianeelhor/PKForge) (GPL-3.0-or-later). It imports a managed copy of a save, shows its boxes, moves Pokémon to and from a Bank with conversion previews, and keeps backups. Original files are never written. See [progress](docs/PROGRESS.md).

## Get the code

```sh
git clone --recurse-submodules https://github.com/legalfishing1298/atlas.git
```

## Develop

Prerequisites: Node 24+, npm, Rust/Cargo, .NET SDK 11.0.100, and Tauri platform prerequisites.

```sh
npm ci
npm run dev
npm run verify
```

Development data and dependency caches live under ignored `.local/`. The browser preview cannot access the native database.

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

No ROMs, console keys, firmware or personal saves are included. This private repository carries Pokémon artwork in `art/` for non-commercial use among friends; see `art/README.md` before sharing anything further. Licensing, artwork rights, packaging, and actual gameplay/native-write validation remain release gates.
