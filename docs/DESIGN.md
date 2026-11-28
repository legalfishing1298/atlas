---
name: Atlas
description: Play. Collect. Transfer. Anywhere.
colors:
  atomic-purple: "#6b4fa3"
  atomic-purple-dark: "#a58cf0"
  power-led: "#e0303a"
  power-led-dark: "#ff4a50"
  ground: "#f2f2f5"
  ground-dark: "#141519"
  surface: "#ffffff"
  surface-dark: "#1d1e24"
  fill: "#e6e6eb"
  fill-dark: "#2a2b32"
  ink: "#1a1b22"
  ink-dark: "#f3f3f6"
  muted: "#686a73"
  muted-dark: "#a3a4ad"
  line: "#dcdce3"
  line-dark: "#30313a"
  blank-plastic: "#c9c9cf"
  blank-plastic-dark: "#4a4b53"
  label-paper: "#f4f4f6"
  danger: "#d70015"
  danger-dark: "#ff6961"
  shiny-gold: "#d9a300"
  on-accent: "#ffffff"
typography:
  display:
    fontFamily: "-apple-system, BlinkMacSystemFont, Segoe UI, system-ui, sans-serif"
    fontSize: "clamp(28px, 3.2vw, 38px)"
    fontWeight: 650
    lineHeight: 1.1
    letterSpacing: "-0.025em"
  headline:
    fontFamily: "-apple-system, BlinkMacSystemFont, Segoe UI, system-ui, sans-serif"
    fontSize: "24px"
    fontWeight: 650
    letterSpacing: "-0.02em"
  title:
    fontFamily: "-apple-system, BlinkMacSystemFont, Segoe UI, system-ui, sans-serif"
    fontSize: "19px"
    fontWeight: 700
    letterSpacing: "-0.015em"
  body:
    fontFamily: "-apple-system, BlinkMacSystemFont, Segoe UI, system-ui, sans-serif"
    fontSize: "14px"
    lineHeight: 1.45
  caption:
    fontSize: "13px"
    fontWeight: 600
    lineHeight: 1.25
  label:
    fontSize: "12px"
  sticker:
    fontSize: "clamp(13px, 1.5vw, 19px)"
    fontWeight: 750
    lineHeight: 1.05
    letterSpacing: "-0.01em"
rounded:
  label-well: "4px"
  cart-top: "6px"
  control: "10px"
  cart-bottom: "11px"
  field-button: "12px"
  panel: "14px"
  field: "18px"
  round: "999px"
spacing:
  xs: "4px"
  sm: "8px"
  md: "14px"
  lg: "22px"
  xl: "32px"
  shelf-gap: "clamp(18px, 2.4vw, 30px)"
  field-gap: "clamp(28px, 4.5vw, 60px)"
components:
  button:
    backgroundColor: "{colors.fill}"
    textColor: "{colors.ink}"
    rounded: "{rounded.control}"
    padding: "8px 14px"
    height: "38px"
  button-primary:
    backgroundColor: "{colors.atomic-purple}"
    textColor: "{colors.on-accent}"
    rounded: "{rounded.control}"
    padding: "8px 14px"
    height: "38px"
  button-play:
    backgroundColor: "#ffffff"
    textColor: "#16171d"
    rounded: "{rounded.field-button}"
    padding: "10px 24px"
    height: "44px"
  button-on-field:
    backgroundColor: "color-mix(in srgb, #fff 16%, transparent)"
    textColor: "#ffffff"
    rounded: "{rounded.field-button}"
    padding: "10px 20px"
    height: "44px"
  button-play-disabled:
    backgroundColor: "transparent"
    textColor: "color-mix(in srgb, #fff 62%, transparent)"
  tab:
    backgroundColor: "transparent"
    textColor: "{colors.muted}"
    rounded: "{rounded.control}"
    padding: "6px 14px"
  tab-current:
    backgroundColor: "transparent"
    textColor: "{colors.ink}"
  console-field:
    rounded: "{rounded.field}"
    textColor: "#ffffff"
  console-field-vacant:
    backgroundColor: "{colors.fill}"
    textColor: "{colors.ink}"
    rounded: "{rounded.field}"
  cartridge-blank:
    backgroundColor: "{colors.blank-plastic}"
    rounded: "{rounded.cart-top}"
  sticker:
    backgroundColor: "{colors.label-paper}"
    typography: "{typography.sticker}"
  shelf-slot:
    backgroundColor: "transparent"
    rounded: "{rounded.control}"
    width: "clamp(112px, 11vw, 136px)"
  shelf-slot-wall:
    backgroundColor: "transparent"
    rounded: "{rounded.control}"
    width: "clamp(136px, 14vw, 176px)"
  page-title:
    textColor: "{colors.ink}"
    typography: "{typography.headline}"
  facts-row:
    backgroundColor: "transparent"
    textColor: "{colors.ink}"
    padding: "14px 0"
  notice:
    backgroundColor: "transparent"
    textColor: "{colors.ink}"
    padding: "14px 0"
  panel:
    backgroundColor: "{colors.surface}"
    rounded: "{rounded.panel}"
    padding: "18px"
---

# Design System: Atlas

Established on Home (`apps/desktop/src/screens/Home.tsx`) and carried to the Library (`Library.tsx`) and the game page (`Game.tsx`); these three are in the world. Collection, Transfers, Activity and Settings are not yet and are to be carried into this system; where their current code disagrees with this file, this file wins. The retired Apple Games rules (hero, pill, glass, app shell) and the Backdrop gradient are deleted from the code.

## Overview

**Creative North Star: "Game Boy Color Plastics"**

Atlas is the handheld you grew up with. Games are cartridges you pick off a shelf, not app icons in a store row. The ground is a quiet neutral, light grey or charcoal, and each game owns one solid plastic shell colour. The featured game sits in a field cast in a deeper tone of its own plastic, its cartridge half-seated in a slot along the top edge; the rest of your games stand on a shelf below.

The brief is a lovingly designed Nintendo application built by Apple's design team: Pokémon warmth with Apple restraint. Warmth comes from the plastics and the real game art on each label; restraint comes from system type, modest sizes, one accent, and no decoration that does not belong to the object. Excessive rounded cards, generic gradients, pills and badges everywhere, excessive borders, oversized headings and explanatory text are all rejected.

It must work as well with a controller on a Steam Deck at 1280×800 as with a mouse, keyboard or touch.

**Key Characteristics:**
- Neutral ground; games bring colour through their shell and label art.
- One accent, Atomic Purple, for actions and focus; a small red power LED for the current tab.
- Cartridges are the signature object: clipped corner, grip ridges, label well.
- Solid colour, no colour gradients; depth comes from the plastic, not from shadows.
- Top tabs, no permanent sidebar; light, dark and system appearance.

## Colors

A cool neutral ground, per-game solid plastics, one purple accent and one red LED. Each neutral has a `-dark` partner used in dark appearance.

### Primary
- **Atomic Purple** (`atomic-purple`): primary buttons, focus rings (3px, 4px under controller input), selection, staged arrivals, stat bars, the active round tool button, the Add a Save action on an empty console, text selection tint.

### Secondary
- **Power LED** (`power-led`): the 6px dot beneath the current tab. Nothing else.

### Tertiary
- **Game shell** (per game, not a token): every game carries a light and dark tone (`LOOKS` in `apps/desktop/src/art.tsx`). Its shell is the oklch mix of 62% light and 38% dark; the console field behind the game is that shell deepened (`oklch(from var(--shell) calc(l * .62) calc(c * .75) h)`), keeping its hue with less chroma (FireRed's field measures rgb(120, 42, 0), the same 21° hue as its shell). Webviews without relative colour fall back to the shell mixed 58% with black. Unknown games fall back to an indigo pair; a cartridge with no game uses Blank Plastic.
- **Shiny Gold** (`shiny-gold`): the shiny marker only.

### Neutral
- **Ground** (`ground`): page background and the translucent top bar.
- **Surface** (`surface`): panels, lists, dialogs, popovers.
- **Fill** (`fill`): resting buttons and inputs, hover, empty slots, the vacant console field.
- **Ink** (`ink`) and **Muted** (`muted`): primary and secondary text; Muted also for inactive tabs and shelf captions.
- **Line** (`line`): one-pixel dividers and the shelf ledge.
- **Blank Plastic** (`blank-plastic`): the empty cartridge and the Add Game cartridge.
- **Label Paper** (`label-paper`): the printed sticker on a cartridge with no art, in both appearances.
- **Danger** (`danger`): error text.

### Named Rules
**The One Accent Rule.** Atomic Purple marks actions, focus and selection. It is never decoration and never a game's colour.

**The Plastic Stays In The Plastic Rule.** A game's colour lives only in its cartridge shell and the console field it is seated in. Tabs, buttons, text and panels stay neutral.

**The Solid Shell Rule.** Shells and fields are one flat colour each. No colour gradients; the grip ridges' fine stripes are the only texture.

## Typography

**Font:** the platform's system stack. No font files are shipped.

**Character:** native, tight and modest. Size steps are small; weight and tracking do the work.

### Hierarchy
- **Display** (`display`): the game's name in the console field, on Home and the game page. The largest type in the app.
- **Headline** (`headline`): the page title on screens without a console field ("Library", "Activity"), followed on the same baseline by a Muted count.
- **Title** (`title`): section headings such as "Your games".
- **Body** (`body`): everything else, including the save and trainer line in the field.
- **Caption** (`caption`): a game's name under its cartridge on the shelf; tab labels use the body size at weight 600.
- **Label** (`label`): the single state line under a shelf game, and dense details. The state line in the field is 13px.
- **Sticker** (`sticker`): a game's name printed on its label when it has no art, coloured in the game's dark tone.

### Named Rules
**The Modest Display Rule.** Display stops at 38px. Headings never outgrow the cartridge beside them.

**The One Line Of State Rule.** A game shows one short line of state ("Played 2 hours ago", "Needs your game file", "No emulator yet"). No explanatory paragraphs.

## Layout

A single centred column (max 1200px, 32px side padding, 22px between sections; 16px padding below 900px) under a sticky three-part top bar: the mark at left, centred text tabs, round cloud and settings buttons at right.

- **Console field:** fits its contents (`width: fit-content`, `max-width: 100%`) with right padding `clamp(40px, 8vw, 120px)`; the remaining width is page ground, never dead plastic. The cartridge (`clamp(170px, 19vw, 240px)`) sits at left, hanging from the slot lip at the top edge; name, save, state and actions sit at right, vertically centred. Gap `field-gap`.
- **Shelf:** a single horizontal row of slots (`clamp(112px, 11vw, 136px)` wide) at `shelf-gap`, scrolling sideways when it overflows, ending with the Add Game cartridge. Captions sit below the ledge.
- **Page head:** the `headline` page title and, on the same baseline 12px after it, a Muted count of distinct games ("4 games"), adding the save count ("· 5 saves") only when it differs.
- **Library wall:** the shelf wraps into rows (22px between rows, `shelf-gap` between slots) of larger slots (`clamp(136px, 14vw, 176px)`), alphabetical, ending with Add Game. It never scrolls sideways.
- **Game page column:** one column that fits its widest child (`width: fit-content`, `max-width: 100%`, 22px gaps). The console field, the notice and the facts share that one measure; the field fills the column instead of fitting itself.
- **Inner screens (carried from the prior layout):** box grids six by five with width following window height so all rows fit; Collection pairs grid and 290px inspector; Transfers uses two equal columns; columns stack only below 700px.

## Elevation & Depth

Depth comes from the plastic itself, not from lifted cards. A cartridge has a 4px darker band at its base and a 1px highlight at its top edge (inset shadows); the slot lip is a darker tone of the field with a small drop. Resting panels are flat, separated by tone and a one-pixel line. A drop shadow means something floats: a popover, the apply bar, a dragged item.

### Shadow Vocabulary
- **Plastic** (`box-shadow: inset 0 -4px 0 #0002, inset 0 1px 0 #fff4`): every cartridge.
- **Slot lip** (`box-shadow: 0 3px 6px #0003`): the slot across the console field's top edge.
- **Popover** (`box-shadow: 0 14px 40px #0004`).
- **Floating bar** (`box-shadow: 0 10px 30px #0003`): the apply bar.
- **Dragged item** (`filter: drop-shadow(0 6px 10px #0005)`).

Blur appears only on the top bar.

### Named Rules
**The Lift Is A Pull Rule.** Hover or focus on a shelf cartridge raises it 8px, as if pulled out (0.35s, `cubic-bezier(.16,1,.3,1)`). The featured cartridge slides up 22px into its slot on arrival (0.6s, same curve). Reduced motion removes both.

## Shapes

Hard-edged objects with softened corners, never pillowy. The cartridge silhouette is the signature: top corners `cart-top`, bottom corners `cart-bottom`, top-right corner clipped diagonally (14% across, 9% down), aspect ratio 0.88. The label well is inset 11% from the sides and bottom and 21% from the top with `label-well` corners; grip ridges are 2px stripes across the upper band. The console field is `field`; controls are `control`; field buttons `field-button`; panels `panel`. Only the round tool buttons and the LED are circular. Dashed borders mean a staged, unconfirmed move.

## Components

### Buttons
Firm and plain.
- **Default:** `button`. **Primary:** `button-primary`. **Quiet:** transparent, gaining Fill on hover.
- **On the console field:** `button-play` (white, Play icon filled) is the one main action; `button-on-field` is the translucent secondary (26% white on hover). A disabled Play on a filled field keeps full opacity and becomes an outline (`button-play-disabled`): transparent, a 1.5px inset ring of white at 40%, label white at 62%. It is never a tint, so it never matches the filled secondary button. On a vacant field the main action is Atomic Purple. Inside a filled field, focus is a white outline for both keyboard focus and controller focus.
- **States:** disabled at 45% opacity; focus is a 3px accent outline offset 3px, 4px under controller input. Coarse pointers raise minimum height to 46px.

### Navigation
Text tabs without a track. Inactive tabs are Muted at weight 600; the current tab turns Ink and shows the Power LED beneath it. Cloud and settings are 40px round buttons at the right. L1/R1 switch tabs; a button-hint strip appears only under controller input.

### Cartridge
A game as an object: shell in the game's plastic, grip ridges, and the game's real art filling the label well. With no art, the label is a printed sticker with the game's name (`sticker`), never a stand-in drawing. A blank cartridge (Blank Plastic, faded Atlas mark) means no game; the Add Game cartridge is blank with a plus.

**The Printed Sticker Rule.** A game without art shows its name printed on a Label Paper sticker in its dark tone, never a drawing, glyph or another game's art. Every caller of the game icon must supply that printed fallback.

### Console field
The game in its own plastic. Field in a deeper tone of its plastic, slot lip along the top edge, cartridge half-seated, then name (`display`), save and trainer, one state line, and actions. On Home it is the featured game, most recently played first, with Play or Set Up and View Game; on the game page it is that game, with Play and Open Boxes. With no games (Home and Library) it is a Fill field with a blank cartridge, "Insert a game", and Add a Save.

### Shelf
Slots stand on a continuous 3px Line ledge. Each slot's ledge reaches back over the gap to the previous cartridge, so the ledge runs unbroken along a row and, on the wrapping Library wall, each row ends at its last cartridge. The shelf and wall have no side padding or negative margin; their overflow clips each row's first ledge at the cartridge edge. Slot focus rings are inset (offset -3px) for keyboard and controller focus, so they are never clipped. Caption below: game name, the save name only when needed to tell two of the same game apart, and one state line.

### Facts
The game page's details as plain rows, not a box: Muted 13px label, value, and an optional quiet action at the row's end. Rows are separated by 1px Line rules above each row and below the last; no background, border box or radius.

### Notice
A state the player must resolve (an open or refused play session), set under the field as plain text between a 1px Line rule above it and its actions below. The rule carries no accent; the notice's primary button carries the accent, beside a default button for the alternative.

### Cards / Containers
Surface, one-pixel Line border, `panel` radius. Related rows share one list with dividers rather than separate cards. Screens in the world prefer Line-ruled rows (facts, notice) to panels.

### Inputs / Fields
Fill background, no visible border, `control` radius, same height and focus as buttons.

## Do's and Don'ts

### Do:
- **Do** show every game as a cartridge in its own plastic, with its real art on the label or its name on a sticker.
- **Do** keep the ground neutral and give each game exactly one solid shell colour.
- **Do** reserve Atomic Purple for actions, focus and selection, and the Power LED for the current tab.
- **Do** keep centred top tabs with cloud and settings top right, and every action reachable by controller, keyboard and touch at 1280×800.
- **Do** show staged moves differently from confirmed ones (dashed accent for arrivals, dashed muted and faded for departures).
- **Do** honour reduced motion and provide a dark partner for every neutral.
- **Do** set details and notices as plain rows on 1px Line rules, sharing one measure with the console field above them.

### Don't:
- **Don't** add a permanent sidebar.
- **Don't** put colour gradients on shells, fields or chrome.
- **Don't** let a game's colour leak into tabs, buttons, text or panels.
- **Don't** wrap things in rounded cards, scatter pills or badges, or add borders where tone already separates.
- **Don't** grow headings past the display size, or add explanatory text, eyebrows or decoration that is not part of the cartridge, slot or shelf.
- **Don't** substitute another game's or form's art, draw a stand-in, or invent games, ownership or activity.
- **Don't** add artwork beyond the exception recorded in `AGENTS.md`.
