# Atlas

**Play. Collect. Transfer. Anywhere.**

Atlas is a local-first desktop app for playing, collecting, transferring and preserving Pokémon from games you own. It works without an account or a network connection.

> [!WARNING]
> Atlas is in early development and is **not yet a production save-transfer tool**. It works on managed copies of your saves and never writes to the original files. Keep your own backups.

## Features

| Area | What works today |
|---|---|
| **Game library** | Import saves as managed copies, keep multiple playthroughs, export, update from a played file, and keep backups |
| **Pokémon storage** | Browse boxes, sort and filter, favourite and protect, and view detailed profiles with stats, moves, ribbons, marks and origin |
| **Bank and transfers** | Move boxed Pokémon between saves and a permanent Bank, with a conversion preview before anything is committed |
| **Release** | Release Pokémon recoverably, then restore them to the Bank or delete them for good |
| **LivingDex** | Track the species held in your Bank across nine regions |
| **Play** | Launch games in mGBA, or in melonDS (experimental), with guided first-run setup |

Planned work includes folders and Smart Boxes, more emulators, checking Google Drive sync against a real account, Steam Deck support and signed releases. See the [roadmap](docs/ROADMAP.md).

## Safety principles

- **Originals stay untouched.** Only Atlas's own copies are writable.
- **Nothing happens by accident.** Dragging or previewing only stages a change. Success is reported after the backend verifies and commits it.
- **Recoverable by design.** Ownership changes are backed up and journaled, with recovery on startup after an interruption.
- **One Pokémon, one place.** Each keeps a permanent identity, its original native data and its provenance.
- **No cheating tools.** Atlas does not generate, clone, edit or "legalize" Pokémon.
- **Boxed Pokémon only.** Party Pokémon are never displayed or transferred.

Details are in [security](docs/SECURITY.md) and [transfer rules](docs/TRANSFER_RULES.md).

## Compatibility

PKForge can parse many formats, but Atlas only claims what it has tested itself.

| Game | Read | Write (managed copy) | Transfer | Gameplay |
|---|---|---|---|---|
| Emerald (generated fixture) | Tested | Tested | Tested | Not tested |
| Platinum (synthetic data) | Tested | Tested | Tested | Not tested |
| FireRed (one real save) | Tested | Tested on a temporary copy | Tested with a generated record | Launched in mGBA (user report) |
| Other games and ROM hacks | Untested | Untested | Untested | Untested |

macOS on Apple Silicon is the only verified platform. Windows and Linux are untested, and the [Steam Deck build](docs/STEAMOS.md) has not been tried on hardware. The full evidence record is in [compatibility](docs/COMPATIBILITY.md).

## Getting started

There are no prebuilt releases yet, so Atlas is built from source.

### Prerequisites

- [Node.js](https://nodejs.org/) 24 or later, with npm
- [Rust](https://www.rust-lang.org/tools/install) and Cargo
- [.NET SDK](https://dotnet.microsoft.com/download) 11.0.100
- [Tauri platform prerequisites](https://v2.tauri.app/start/prerequisites/)

### Install and run

Clone with submodules, because the Pokémon engine lives in one:

```bash
git clone --recurse-submodules https://github.com/legalfishing1298/atlas.git
```

```bash
cd atlas
```

```bash
npm ci
```

```bash
npm run dev
```

If you cloned without submodules, run `git submodule update --init --recursive`.

Development data and dependency caches are kept in the ignored `.local/` folder. The browser preview cannot access the native database; use the desktop window.

## Development

| Command | Purpose |
|---|---|
| `npm run dev` | Run the desktop app in development |
| `npm run verify` | Run every test suite and the frontend build |
| `npm run test` | Interface tests |
| `npm run test:sidecar` | Host tests using generated save fixtures |
| `npm run test:ipc` | Tests against the real host process |
| `npm run build:debug` | Unsigned development bundle |
| `npm run build` | Unsigned release bundle for the current platform |
| `npm run build:steamos` | AppImage (Linux x64 hosts only) |

See [build](docs/BUILD.md) and [testing](docs/TESTING.md) for more.

## Architecture

```text
React + TypeScript interface         apps/desktop
        │
Tauri / Rust shell                   apps/desktop/src-tauri
        │  JSON-line protocol
Atlas host (.NET)                    services/Atlas.Sidecar
        │
PKForge + PKHeX fork                 upstream/PKForge
```

[PKForge](https://github.com/sofianeelhor/PKForge) is the only Pokémon engine, bank, converter, history and backup implementation. Atlas adds managed save copies, reviewed requests and an operation journal, and does not modify the upstream code. See [architecture](docs/ARCHITECTURE.md).

## Documentation

- **Direction:** [product](docs/PRODUCT.md) · [roadmap](docs/ROADMAP.md) · [progress](docs/PROGRESS.md) · [UI design](docs/UI_DESIGN.md)
- **Engineering:** [architecture](docs/ARCHITECTURE.md) · [API contract](docs/API_CONTRACT.md) · [data schema](docs/DATA_SCHEMA.md) · [testing](docs/TESTING.md)
- **Safety:** [security](docs/SECURITY.md) · [transfer rules](docs/TRANSFER_RULES.md) · [compatibility](docs/COMPATIBILITY.md)
- **Upstream and rights:** [upstream index](docs/UPSTREAM.md) · [PKForge parity](docs/PKFORGE_PARITY.md) · [third-party notices](docs/THIRD_PARTY_NOTICES.md)

## Contributing

This is a private repository. Read [AGENTS.md](AGENTS.md) before making changes: it sets the safety boundaries and working method for both people and coding agents.

Work on a separate branch and open a pull request. Tests use disposable generated fixtures only. Never commit ROMs, keys, firmware or personal saves.

## Credits

- [PKForge](https://github.com/sofianeelhor/PKForge) (GPL-3.0-or-later), the foundation Atlas is built on
- [PKHeX](https://github.com/kwsch/PKHeX), through PKForge's fork
- [PokéSprite](https://github.com/msikma/pokesprite) and [PokeAPI sprites](https://github.com/PokeAPI/sprites), sources of the bundled icons and sprites
- [Tauri](https://tauri.app/), [React](https://react.dev/) and [Lucide](https://lucide.dev/)

## Legal

Atlas is an unofficial fan project. It is not affiliated with, endorsed by or sponsored by Nintendo, Creatures Inc., GAME FREAK inc. or The Pokémon Company. Pokémon and related names and artwork belong to their respective owners.

No ROMs, console keys, firmware or personal saves are included. You supply your own games.

The artwork in `art/` is included for private, non-commercial use among friends and is **not licensed for redistribution**; read [art/README.md](art/README.md). Do not make this repository public or distribute builds more widely.

Atlas does not yet have its own license file. It builds on GPL-licensed code, so licensing must be settled before any release.
