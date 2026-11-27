# Progress

Last updated: 2026-11-27. Branch: `rebuild/pkforge-foundation` (not merged into `main`). Previous implementation: `archive/atlas-v1`, tag `atlas-v1-final`.

## PKForge foundation (done)

Decision: reuse PKForge's Domain, Engine and Infrastructure; new desktop host and interface. A full fork was rejected because `PKForge.App` is MAUI `net10.0-android`/`android-arm64` and MAUI has no Linux target. Keeping the old Atlas backend would have meant two ownership systems and two PKHeX versions.

Files: `upstream/PKForge` (submodule `c1d12b6`), `services/Atlas.Sidecar/{AtlasHost,Storage,Program}.cs`, `tests/Atlas.Sidecar.Tests/HostTests.cs`, `apps/desktop/src/{App.tsx,api.ts,styles.css}`.

Working: import a save into a managed copy; read boxes; deposit to the PKForge Bank; withdraw into a save with a conversion preview; same-generation and Emerald→Platinum→Emerald; PKForge backups and Pokémon History; interruption recovery.

## Evidence (2026-11-27)

- Upstream, unmodified on macOS with SDK 11 (`DOTNET_ROLL_FORWARD=Major`): Domain 1436/1436; Engine 1741/1741 in Release (19 PKHeX `Debug.Fail` failures in Debug). Android app not built (no workload).
- Atlas: `npm run verify` passed (9 host, 2 interface, 2 platform, 1 process, 9 Rust). Rerun after the final label fix is part of the commit step.
- Real save: a user-supplied FireRed save was recognised and read (14 boxes, no boxed Pokémon). On a temporary copy it received a generated Eevee and released it again; the original was unchanged. The copy was deleted. Do not use the user's save again without asking.
- Native app: opened on generated data; one deposit done through the interface. Import dialog, withdrawal dialog and light mode not visually checked. No gameplay check of any written save.

## Known gaps

- Interface is a plain functional screen: no homepage, hero, sprites, game library, drag-and-drop or controller support.
- Permanent Atlas identity: PKForge assigns a new Bank ID per deposit. History records link trips, but Atlas's identity rule is not yet implemented.
- Backward conversion can rewrite met location/origin where the older format cannot hold them. PKForge reports it as a warning; decide whether Atlas allows it.
- PKForge.Engine references Auto Legality Mod. The host exposes none of it, but it ships in the binary.
- Pinned/noted backups, restore, save export, ROM hacks, LivingDex, item bank, trade evolutions are not wired up.
- Rust still contains unused sprite/model/export commands from the old app. SteamOS packaging not re-tested.
- Licensing: PKForge is GPL-3.0-or-later. Atlas needs a matching license and source offer before any distribution.

## Next

Connect permanent identity and the withdrawal path's visual check, then build the Atlas interface (homepage, collection with licensed 2D sprites, transfer view) on this backend.
