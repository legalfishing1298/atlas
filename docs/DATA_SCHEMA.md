# Data schema

Current schema is v8. Every existing nonzero database receives an integrity-checked `before-vN-<uuid>.db` copy before relevant migrations; newer schemas are refused.

## Core tables

- `boxes`: physical 30-slot Atlas boxes with stable ID, name, and order.
- `preferences`: allowlisted local UI settings.
- `snapshots`: immutable content-addressed save or native Pokémon bytes keyed by SHA-256.
- `saves`: imported managed copies pointing to a current snapshot. These are not active emulator saves.
- `save_backups`: named references to immutable snapshots, including import and pre-operation states.
- `individuals`: permanent deposited-Pokémon UUID, immutable original native record, source facts, display metadata, favorite, and lock.
- `locations`: one logical location per individual; Atlas locations enforce one occupied box slot.
- `dex_registrations`: lifetime first-observed species/form from a successful deposit. Current membership is derived from active Atlas locations.
- `events`: append-only observed import/deposit/withdrawal/organization/recovery metadata.

## Transaction journals

Schema v6 `transaction_journal` records Emerald managed deposits with prepared/committed/aborted/conflict state, source/result hashes, exact locations, Pokémon hash/UUID, detail, and timestamps. Preparation retains the pre-deposit backup. Startup never replays a prepared transfer; it marks safely untouched evidence aborted and contradictory evidence conflict.

Schema v7 adds a separate `withdraw_journal` (the deposit table constrains operation type and is referenced by individuals). It records managed save, source/result hashes, Pokémon/native hash, destination slot, former Atlas slot, and status. A committed withdrawal keeps the individual and moves its location to `kind='save'`. It does not write external files.

Schema v8 drops the unique journal-by-Pokémon indexes and the unique source-position index, so one identity can be withdrawn, redeposited, or retried after an abort.

## Not yet modeled

Full identity reconciliation, game-specific historical profiles, external-file journals, item escrow, tags/teams/ribbons, Smart Boxes, trash/release recovery, collection-backup restore, playthrough switching, emulator sessions, and sync. Future schema must preserve immutable bytes and one logical owner rather than treating branches/backups as claimable copies.
