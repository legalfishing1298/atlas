# Atlas product

**Play. Collect. Transfer. Anywhere.**

Atlas is intended to become a premium cross-platform Pokémon gaming, collection, transfer, and preservation application. It should combine PKForge-class management, FullDex-style enhanced gameplay, EmuDeck-like setup, and safe Google Drive handoff while remaining simple on the surface.

<!-- impeccable:product-schema 1 -->

## Platform

web

A desktop app: a web interface inside a Tauri shell.

## Users

The owner and their friends: private, non-commercial use by people who bring their own games, playing and managing boxed Pokémon on desktop and Steam Deck. Public distribution is not a current goal.

## Positioning

One local-first app for playing, collecting and moving boxed Pokémon, where every ownership change is verified, backed up, journaled and recoverable, and each Pokémon keeps one permanent identity.

## Operating context

Mouse, keyboard, touch or controller, from a desktop window to a 1280×800 Steam Deck screen. Users supply their own games and saves; saving happens normally in game.

## Accessibility and inclusion

No formal standard is claimed and no extra needs are known. The baseline is the focus, reduced motion, contrast and coarse-pointer rules in `UI_DESIGN.md`.

## Product principles

- Local-first: Atlas works without an account or network connection.
- Integration-first: reuse verified libraries, executables, portable modules, or focused forks before creating new engines.
- Preservation-first: original native records, identity, provenance, historical attributes, and recoverability outrank convenience.
- Honest evidence: parser support is not write support; serialization is not gameplay validation; technical compatibility is not official legality.
- Consumer interface: ordinary workflows hide emulator and format complexity while errors and irreversible effects remain explicit.
- Legitimate play: Atlas manages legitimately obtained Pokémon and user-provided games. It is not a cheat or generation tool.

## Core experience

A user can import a game, let Atlas configure or reuse a compatible emulator, play it, save normally, and continue the verified native save on another device. Boxed Pokémon can be deposited into permanent Atlas storage and later staged into a compatible destination save with clear conversion and item handling. Every ownership-changing operation is backed up, journaled, validated, and recoverable.

Atlas eventually includes:

- A game library, named playthroughs, emulator adapters, normal saving, backups, and device handoff.
- Permanent 30-slot boxes, folders, Smart Boxes, search, filters, favorites, locks, teams, escrow, and recoverable trash.
- Compact and detailed read-only Pokémon profiles with exact native facts, IV/EV data, ribbons, traits, compatibility, and observed journey history.
- Staged side-by-side transfers, mixed-batch compatibility, archived/restored attributes, and explicit confirmation.
- Current and lifetime LivingDex views, official and unofficial categories, missing-entry acquisition information, and ribbon tracking.
- Optional Google Drive synchronization of versioned collection/save data, not ROMs, binaries, credentials, assets, or device paths.

## Gameplay

Games launch directly from Atlas (fullscreen, borderless, original or enhanced display, controller, fast-forward, resolution), with a minimal overlay where possible: Resume, Display, Controls, Exit, Return to Atlas. No permanent Atlas navigation during play. Users save normally in-game; Atlas never pretends to force a native save. Enhanced rendering (true widescreen, expanded view, DS layouts) is enabled only for verified game revisions, distinguished from stretching, scaling or higher internal resolution, and keeps original modes. Emulators are installed on demand from verified official releases, existing installs are reused, Atlas configuration stays isolated, and users supply their own games and system files. Setup covers discovery, controller and graphics defaults, save paths, Steam shortcuts and Steam Deck Gaming Mode.

## Saves, backups and sync

- Individual import, managed copies or linking existing emulator saves; unlimited named playthroughs; export, comparison, restore, notes, pins, branching and corruption detection. Imported originals are preserved by default.
- Keep 10 recent local and 5 recent cloud backups per synchronized playthrough, plus pinned backups. Never prune the only recoverable copy.
- Device handoff: retrieve latest verified save → confirm playthrough access → launch → save in-game → exit → verify flush → back up → reconcile identities and observed achievements → sync. Manual refresh covers external play.
- Google Drive: browser sign-in, narrowest practical scope, visible Atlas folder, automatic plus Sync Now, per-playthrough controls, versioned records, one authoritative ownership writer, both versions kept on conflict. Restrict ownership changes when coordination cannot be guaranteed. Atlas works fully without an account.

## Collections and history

LivingDex: national, regional, shiny, form, shiny form, gender difference, Alpha, Gigantamax, Poké Ball, Ribbon Master and custom challenges. One Pokémon may satisfy several categories. Only currently deposited eligible Pokémon count toward current official completion; lifetime progress is separate; released Pokémon drop out. ROM-hack Pokémon live in separate unofficial collections. Also: reserved slots, automatic organization, notes, tags, and per-Pokémon passports built only from observed events (games, transfers, evolutions, levels, training, ribbons, marks).

Possible later features, after the core: Poképark, Pokéwalker, Hall of Fame history, Nuzlocke tracking.

## Safety and ownership

Only boxed Pokémon are eligible. Atlas must not expose party data, modify a running game, or write an external save without proving stable access and safe flush semantics. Native in-game saves are authoritative; emulator save states are not universal native saves.

Each Pokémon has one permanent Atlas identity and one active logical location. The original native bytes and game-specific attributes remain archived. Unsupported held items use escrow. Attributes that cannot exist in an older game may be archived and restored later, but Atlas never invents provenance, training, dates, awards, species, gender, shininess, or permanent forms to force a route.

## Scope and platforms

Immediate desktop targets are macOS, Windows, Linux, and SteamOS/Steam Deck. Android, iOS, and iPadOS are long-term clients and may require different emulator/runtime integrations. Support is advertised only at the evidence level recorded in `COMPATIBILITY.md`.

## Non-goals

- Original emulator development.
- A competing Pokémon parser/conversion engine when a suitable upstream implementation exists.
- Arbitrary save editing, Pokémon generation, cloning, legalization, or cheat menus.
- 3D Pokémon collection models or animated model viewers. Atlas uses consistent 2D sprites/artwork.
- ROM, key, firmware, BIOS, personal-save, or unauthorized-art distribution.
- Fabricated game libraries, owned Pokémon, activity, achievements, or backend success.
