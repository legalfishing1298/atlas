---
name: Atlas
description: Play. Collect. Transfer. Anywhere.
colors:
  ground: "#f6f4f1"
  ground-dark: "#15141a"
  sidebar: "#efece7"
  sidebar-dark: "#1b1a21"
  surface: "#ffffff"
  surface-dark: "#211f27"
  fill: "#ebe8e3"
  fill-dark: "#2b2932"
  ink: "#1d1b20"
  ink-dark: "#f3f1f5"
  muted: "#6b6770"
  muted-dark: "#a7a2ad"
  line: "#e3dfd9"
  line-dark: "#2f2c36"
  pokeball-red: "#d6334a"
  pokeball-red-dark: "#ff5f72"
  ok: "#2c8a4f"
  danger: "#c2182b"
  shiny-gold: "#c98a00"
  focus: "#2f6fd0"
typography:
  page-title: { fontSize: "24px", fontWeight: 700, letterSpacing: "-0.02em" }
  hero-title: { fontSize: "clamp(26px, 3vw, 36px)", fontWeight: 750, letterSpacing: "-0.025em" }
  section: { fontSize: "17px", fontWeight: 650 }
  body: { fontFamily: "-apple-system, BlinkMacSystemFont, Segoe UI, system-ui, sans-serif", fontSize: "14px", lineHeight: 1.45 }
  caption: { fontSize: "12px" }
rounded: { s: "8px", m: "12px", l: "16px", xl: "22px", pill: "999px" }
motion: { fast: "120ms", base: "200ms", slow: "320ms", ease: "cubic-bezier(.2,.8,.2,1)", spring: "cubic-bezier(.34,1.56,.64,1)" }
---

# Design System: Atlas

**2026-11-29: "Atlas OS" supersedes the sidebar and the neutral palette below.** The owner found the Trainer's PC look generic ("reeks of AI") and asked for a console operating system, more playful and colourful. Changes: no sidebar; a sticky status bar (logo, a pill naming the current section, sync, clock) and a floating dock of round section bubbles (pastel at rest, solid and lifted when current). Each section has a colour (`--c-home` blue, games orange, Pokémon red, transfer teal, LivingDex green, events purple, activity pink, settings slate) that tints the dotted wallpaper, page-title dot, tabs, chips, selection and box backgrounds; Poké Ball red stays the primary-button colour. Type is Nunito Variable (bundled OFL font) at heavier weights. Buttons are pills with a small bottom shadow that presses down. Home: spotlight banner for the game being pointed at (hover, focus or controller) over a wallpaper in that game's colour; a carousel of large framed tiles where the selected one lifts with a pulsing ring; round action bubbles; the Bank meadow with a scalloped grass edge and bobbing sprites. Handheld software details (owner, same day: "think the UI of the DS, not the shape"): Pixelify Sans (bundled OFL pixel font) for the status bar, clock and date, section labels, page titles, dock labels, tabs and tips; Nunito stays for body text. A slowly drifting grid wallpaper in the section (or selected game) colour; a status bar with a coloured bottom rule; ▶ before section headings and a blinking square before page titles; a blinking corner cursor around the chosen game tile and box cell; a small ring-and-star sparkle where you tap or click; tips and notices as bordered text boxes with a blinking ▼; L and R shoulder buttons on the dock that step through sections. No device shapes (bezels, hinges, speaker grilles). Banners (also 2026-11-29, replaces the drawn landscape, which the owner found AI-looking): each game's image from `art/game-banners`, cropped (never stretched) with a per-game focus point in `gameArt.ts`, and a dark shade on the left (from the bottom on narrow windows) for the title. Without a banner: the game's colour and cover artwork. The tip box was removed at the owner's request. Light (cool white) and dark (deep indigo) both have their own values. The rules below (confirmed celebrations, honest sections, real art) still apply; the One Accent Rule is replaced by section colours.

Established 2026-11-28 from the owner's wireframe (`assets/atlas wireframe ui ex.png`) and production directive. Supersedes the Game Boy Color cartridge world, which the owner rejected. Tokens live at the top of `apps/desktop/src/styles.css`; drawings in `src/art.tsx`; game colours and honest state lines in `src/games.ts`.

## North star: "Trainer's PC"

Nintendo personality, Apple execution. A calm, warm desktop app — paper-toned ground, a compact sidebar, system type — where the colour and the joy come from the games and the Pokémon themselves: each game's scene in its own palette, sprites that hop when chosen, a Poké Ball that clicks shut only when the host has committed a transfer. Playful in detail, mature in structure.

## Layout

- **Compact sidebar** (212px, icons only below 1000px): Home, Games, Pokémon, Transfer, LivingDex, Events, Activity, Settings, and a sync indicator at the foot. This replaces the earlier no-sidebar rule at the owner's direction. Planned sections say "Planned" in the sidebar and never show working controls.
- **Content column** max 1180px, 32px padding, 18px between blocks; Home is denser (14px), with the greeting inside the banner and the library beside a Bank and quick-actions column. Inner screens (game, add game, profile) have a quiet back link above the content.
- **Boxes** are always six by five; their width follows window height so five rows fit at 1280×800. Pokémon pairs the box with a 300px inspector; Transfer shows source and Bank side by side with a "From → To" route above.

## Colour

- **Poké Ball red** is the one accent: primary buttons, the current sidebar item (red text on an 11% red tint), the tab underline, selection rings, staged arrivals, stat bars.
- **Game colour** (`games.ts`, accent + deep per game) appears in that game's banner and composed cover and, on Home (owner request 2026-11-28: more colour, less open space), as a soft wash behind the page and the library panel. It never tints buttons or text.
- **Section colours** on Home's quick actions: red for moving Pokémon, green for the Bank, blue for importing.
- **Type colours** appear only on type chips and move chips, white text.
- **Shiny gold** marks shiny Pokémon, earned ribbons and success bursts. **Focus** is a blue ring, kept distinct from red selection.
- Dark appearance has its own steps of every token (not an inversion). Light, dark and system are all supported.

## Signature details

- **Banner art (superseded, see above):** when the game has cover art in `art/game-icons`, the banner uses it: blurred across the background and shown sharp, slightly tilted, beside the title (pixel art stays pixel-sharp). Otherwise the hero scene: an original landscape (sky for the time of day, drifting clouds, hills in the game's colour, water glints, pixel grass) with the game's cover Pokémon drawn from the sprite files. The Living scenery setting turns the ambient motion off.
- **Covers:** the bundled game icon when there is one; otherwise a composed cover from the game's colour, its cover Pokémon and its name. Never another game's art.
- **Poké Ball** (`PokeBall`): `rock` while working (dialogs, loading), `catch` with a small gold burst after a confirmed transfer. Not used as a spinner everywhere.
- **Sprites:** hop on selection, idle wiggle on hover, settle into staged slots, lift when dragged. Shiny sprites carry a glinting ✦. Protected Pokémon show a small lock; protecting latches it.
- **Empty states:** a small picture and one useful line — a handheld for no games, a sleeping Poké Ball for an empty Bank, a beating heart for no favourites.
- **LivingDex:** missing species are greyscale at 28% opacity with their number; held species settle in colour. A region badge appears only when every species is in the Bank.
- **Profile:** type-tinted header with a faint Poké Ball outline, radar of the six stats on a shared ceiling (≥200) so shapes compare, earned ribbons shining in gold and unearned ones faded, and a journey timeline of observed steps only.

## Motion

Ordinary transitions 120–200ms on the shared easing; small spring for hops, hearts and locks; box switching slides 24px in the direction of travel over 220ms. Ambient scene motion is optional. `prefers-reduced-motion` stops all animation.

## Rules

- **The Confirmed Celebration Rule.** Success animation follows only a host-confirmed result. Staging uses dashed outlines, never success styling.
- **The Honest Section Rule.** Planned features (Events, sync, sounds, more emulators) are labelled and have no working-looking controls.
- **The Real Art Rule.** Pokémon and game imagery comes only from the user's sprite folder or the bundled `art/` folder (private use, see `AGENTS.md`). No invented artwork stands in for a Pokémon or a game.
- **The One Accent Rule.** Red marks action and selection; game and type colours stay in their own objects.
- Avoid: cards nested in cards, badges everywhere, gradient text, eyebrow labels, explanatory paragraphs, oversized headings.
