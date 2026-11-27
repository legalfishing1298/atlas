# Production interface direction

The references in `docs/references` and the user-supplied compass icon establish the current visual direction. They supersede the old letter-A brand, permanent-sidebar homepage, crowded dashboard concepts, and all 3D collection requirements.

## Visual language

Atlas should feel like restrained premium consumer software: system typography, neutral surfaces, thin separators, careful spacing, consistent line icons, subtle motion, progressive disclosure, and light/dark/system appearance. Pokémon sprites and game imagery provide most color. Avoid heavy shadows, excessive cards, glass, gradients, badges, competing toolbars, and developer diagnostics in ordinary screens.

The approved mark is a rounded square with a cyan-blue-purple gradient and northeast compass needle: coral upper needle, pale lower needle, white outline. Use the supplied source asset; do not return to the letter-A logo.

## Navigation and screens

- **Home:** sidebar-free; compact window controls, cloud status, profile/settings, brand/tagline, Play a Game, fading landscape, up to three real recent games, Collection, Transfer, and Activity. A clean first-run state must not invent ownership.
- **Games:** Apple Arcade-inspired library with import, search, filters, artwork, recent play, and contextual actions. Details expose Play/Continue, playthroughs, playtime, native save import/export, backups, boxed Pokémon, and game settings. Emulator details are progressive.
- **Collection:** six-by-five boxes, empty slots, box/folder navigation, search/filter/sort, drag-and-drop, multi-select, compact inspector, contextual actions, and an expanded 2D profile. No label beneath every sprite.
- **Transfers:** source and destination side by side; dragging stages only. Show compatibility, required changes, restored/archived attributes, held-item handling, and a final backend-confirmed action.
- **LivingDex:** virtualized sprite grids, faded missing entries, category filters, acquisition detail, and separate unofficial collections.
- **Activity:** observed gameplay, deposit, withdrawal, transfer, evolution, backup, achievement, and sync events only.
- **Settings:** appearance, Drive, game folders, emulators, controllers, display, backups, storage, accessibility, updates, and About. Diagnostics remain separate.

Inner screens use back controls, Home, breadcrumbs, compact contextual toolbars, and temporary navigation where useful. Do not automatically add a permanent sidebar.

## Interaction and responsive requirements

Support mouse, keyboard, touch, and controller. Validate at 1920×1080, 1440×900, 1280×800, and smaller windows. Secondary panels collapse rather than squeeze. Focus, reduced motion, contrast, and coarse-pointer targets are first-class. Technical errors must be actionable; unavailable integrations remain visibly unavailable.

## Asset policy

Use consistent accurate 2D sprites, including exact shiny, gender, and form variants where licensed and mapped. Missing exact variants fall back honestly. Homepage landscape, game art, and Pokémon sprites are separate assets; never use a complete mockup as a background. Rights and provenance are recorded in `ASSET_SOURCES.md` and `THIRD_PARTY_NOTICES.md`.
