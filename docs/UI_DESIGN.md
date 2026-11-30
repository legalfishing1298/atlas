# Production interface direction

## Atlas OS: console home menu (2026-11-29, supersedes conflicting text below)

The owner said the sidebar design "reeks of AI" and asked for a console operating system feel, more playful and colourful. The sidebar is replaced by a status bar (logo, current section, sync, clock) and a floating dock of round section bubbles, each section with its own colour; L1/R1 still step through the sections. Home is a console home menu: a spotlight banner for the game under the pointer, focus or controller, a carousel of large game tiles, round action bubbles, and the Bank meadow. The wallpaper takes the selected game's colour on Home and the section colour elsewhere. Type is Nunito (bundled, OFL). `DESIGN.md` has the details.

## Production direction (2026-11-28, supersedes conflicting text below)

The owner's wireframe (`assets/atlas wireframe ui ex.png`) and production directive replace the sidebar-free rule: Atlas uses a compact sidebar with Home, Games, Pokémon, Transfer, LivingDex, Events, Activity and Settings. Influences: Pokémon HOME (storage), Playnite (library), Apple Arcade (artwork), EmuDeck (setup). The visual world is "Trainer's PC" in `DESIGN.md`. Wireframe games, Pokémon and statistics are illustrative only. Keyboard, controller (L1/R1 step through sections), touch, light/dark/system and reduced motion remain required.

## Visual identity (2026-11-27, supersedes conflicting text below)

The visual world is **Game Boy Color plastics**, recorded in `DESIGN.md`, which is authoritative for colour, type, shape and components. The layout rules below (top tabs, no permanent sidebar, Steam Deck controls, asset policy) still apply; the Apple Games styling they describe is retired.

## Layout direction (2026-11-27)

The user rejected the light, card-light home and asked for the style of Apple's Games app on macOS: centered pill tabs (Home, Library, Collection, Transfers, Activity), cloud and settings buttons top right, a large cinematic hero with the featured game and Play, and a row of rounded game app icons on the home screen. No Pokémon collection strip on Home (removed at the user's request). It must be easy to use on Steam Deck: controller navigation, 1280×800, large targets, fullscreen. Still no permanent sidebar. Game icons and hero art are original Atlas artwork, never official art.

Current references are the compass mark (`apps/desktop/public/atlas-logo.png`) and the app layout overview (see `references/README.md`). Treat them as direction, not pixel specifications. The overview shows a sidebar on inner screens; the written rule below (no permanent sidebar by default) takes precedence. Mockup games, Pokémon and statistics are illustrative, never seed data. These supersede the old letter-A brand, permanent-sidebar homepage, crowded dashboard concepts, and all 3D collection requirements.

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

## Design influences

Record patterns here once; do not re-research them each session.

| Source | Take |
|---|---|
| Apple Arcade | Homepage, game library, recent games, imagery, spacing, Play buttons |
| Apple Photos/Finder/Music/System Settings, ChatGPT, [Apple HIG](https://developer.apple.com/design/human-interface-guidelines/) | Typography, neutral surfaces, simple navigation, contextual controls, progressive disclosure, Settings layout |
| PKForge | Functional reference for banking, transfers, LivingDex, items, backups |
| OpenHome | Box navigation, selection, drag-and-drop, organization |
| PKHeX | Informational depth of profiles, not its visual style or editing |
| PKVault | Storage, LivingDex, linked Pokémon, backups |
| FullDex | Game library, enhanced gameplay, controller navigation |

## Screen details

- Native system fonts through system APIs; never redistribute proprietary font files.
- Homepage landscape fades into the interface and contains no embedded text. Sync is a small cloud indicator (pending changes, errors, last sync, Sync Now on click), never a large tile or primary destination.
- Collection: single click opens the compact inspector, double click the full profile. Subtle markers for shiny, favorite and special traits.
- Profile sections: Overview; Stats and training (exact IVs/EVs plus a visualization); Moves; Ribbons and marks; Special traits; Game-specific attributes; Transfer compatibility; Lifetime journey; Advanced read-only data.
- Transfers: compatible members of a mixed batch proceed; incompatible ones stay untouched. Show required move replacements and held-item handling.
- Settings includes Google Drive, game folders and the items listed above; technical diagnostics stay separate.
- Launch and inspect the app at meaningful visual milestones; do not redesign finished screens without a concrete reason.
