# Research index

Move reusable findings into `UPSTREAM.md`, `PKFORGE_PARITY.md`, `COMPATIBILITY.md`, or the relevant architecture document rather than accumulating session notes here.

Verified foundation facts:

- Tauri desktop builds on the current Apple Silicon macOS host with installed Command Line Tools.
- PKHeX.Core `26.10.18` compiles with .NET 11 and supports the current explicit read registry; generated Emerald fixtures exercise managed deposit and the preserved withdrawal prototype.
- Tauri protocol v1 uses a narrow command surface and no packaged HTTP API.
- Google Drive OAuth, writer coordination, and conflict semantics have not been implemented or verified.
- SteamOS packaging logic exists but has not been built/run on a native Linux x64 host or Steam Deck.

PKForge and other upstreams are cloned under `.local/upstream` (revisions in `UPSTREAM.md`). Next research milestone is PKForge/PKForge-PKHeX inspection and build following the acceptance criteria in `PKFORGE_PARITY.md`. FullDex and emulator investigation follows only as needed for the Emerald gameplay milestone. Record exact commits, licenses, source symbols, dependencies, commands, results, and limitations so later sessions do not repeat broad upstream reviews.
