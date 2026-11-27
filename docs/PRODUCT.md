# Atlas product

**Play. Collect. Transfer. Anywhere.**

Atlas is intended to become a premium cross-platform Pokémon gaming, collection, transfer, and preservation application. It should combine PKForge-class management, FullDex-style enhanced gameplay, EmuDeck-like setup, and safe Google Drive handoff while remaining simple on the surface.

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
