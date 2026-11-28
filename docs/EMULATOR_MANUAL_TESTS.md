# Emulator manual tests

## melonDS — experimental (macOS, Windows, Linux and Steam Deck)

Install melonDS yourself from the official site, melonds.kuribo64.net (Steam Deck and Linux: Flathub, `net.kuribo64.melonDS`). On macOS, open it once from Finder and approve it in System Settings > Privacy & Security; Atlas never bypasses Gatekeeper. Atlas finds melonDS in Applications, Program Files, /usr/bin or Flatpak; anywhere else, use Settings > melonDS > Locate….

Each session runs melonDS with a private configuration in the session folder: macOS a private copy of the app with a `portable` folder beside it; Windows a private copy of `melonDS.exe` with `portable/melonDS.toml` (and `melonDS.toml` for portable builds); Linux and Steam Deck `XDG_CONFIG_HOME` pointed at the session (Flatpak also gets `--filesystem` for the session folder). Only `Instance0.SaveFilePath` and `SavestatePath` are set; melonDS's built-in BIOS and firmware are used, so no system files are needed. Facts checked against melonDS master source (see UPSTREAM.md).

1. **New game:** Add Game with your DS game file, open it, Start New Game. Expect melonDS fullscreen on a new game. Save once in game, wait two seconds (melonDS writes the save about two seconds after the game does), quit melonDS normally. Expect the Add Save review; confirm it.
2. **Continue:** Play the new playthrough again. Expect your progress. Save, quit, expect "Progress saved".
3. **Existing save:** Import a Save from a disposable copy of a DS save, choose its game file, Play. Expect your progress.
4. Confirm your own melonDS settings are unchanged after a session, and the original game file and save are untouched.
5. Try a different title's game file, a truncated file or a damaged header. Expect rejection before play.
6. If melonDS crashes, expect a retained session requiring Bring back save or Discard session. Do not discard until progress is recovered.
7. Check touch input, both screens, controller mapping and fullscreen. Controller configuration starts from melonDS defaults.

Supported game families: Diamond/Pearl/Platinum, HeartGold/SoulSilver, Black/White, Black 2/White 2. Limits: .nds only, no archives, no FullDex, no automatic installation, no gameplay yet verified on any platform.

## mGBA regression check

Choose an existing GB/GBC/GBA playthrough, launch, save normally and close.
Expect the previous save-return flow and unchanged mGBA arguments. Check paired
titles such as FireRed / LeafGreen still allow the matching ROM.
