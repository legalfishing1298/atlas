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

## Dolphin — experimental, never yet run (Colosseum and XD)

Install Dolphin from dolphin-emu.org (Steam Deck and Linux: Flathub, `org.DolphinEmu.dolphin-emu`) and open it once so the system allows it. You need your own disc image (.iso, .gcm, .rvz or .wia). Use a copy of a save, never the only one.

1. Settings > Dolphin shows Ready (or use Locate…). Add the disc image; it appears as Colosseum or XD.
2. **New game:** Start New Game. Expect Dolphin fullscreen with no statistics or update prompts. Save in game, quit **Dolphin** (not just the game). Expect the Add Save review; confirm it.
3. **Continue:** Play again. Expect your progress. Save, quit, expect "Progress saved".
4. **Existing save:** in your own Dolphin, Tools > Memory Card Manager, export the save as `.gci`. Add that file with Import a Save, choose the matching disc, Play. Expect your progress.
5. **Transfer:** move one boxed Pokémon to the Bank, play and check it is gone in game; move it back and check again.
6. Map a controller in the Dolphin window, quit, play again: the mapping should still be there.
7. Confirm your own Dolphin settings and memory cards are unchanged, and the disc image's date is unchanged.
8. Try a disc from another region than the save: expect refusal before Dolphin starts.
9. If Dolphin crashes, expect a retained session with Bring back save or Discard session.

## Azahar — experimental, never yet run (X to Ultra Moon)

Install Azahar from azahar-emu.org (Steam Deck and Linux: Flathub, `org.azahar_emu.Azahar`) and open it once so the system allows it. You need a decrypted dump of your own game (.3ds, .cci or .cxi). Use a copy of a save.

1. Settings > Azahar shows Ready (or use Locate…). Add the game file; it appears under its game name. An encrypted file is refused.
2. **New game:** Start New Game (the first launch takes longer while Atlas copies Azahar). Save in game, quit **Azahar**. Expect the Add Save review; confirm it.
3. **Continue:** Play again. Expect your progress. Save, quit, expect "Progress saved".
4. **Existing save (the least certain step):** export `main` with Checkpoint or JKSV, or copy it from your own Azahar, Import a Save, choose the game file, Play. Expect your progress. If the game says there is no save or that it is corrupt, do not save over it: quit, Discard session, and report it.
5. **Transfer:** move one boxed Pokémon to the Bank, play and check it is gone in game; move it back and check again.
6. Map a controller in Azahar, quit, play again: the mapping should still be there.
7. Confirm your own Azahar settings and saves are unchanged.
8. If Azahar crashes, expect a retained session with Bring back save or Discard session.

## First-run setup

Use a disposable folder with copies, never the only copy of a save.

1. On a fresh data folder Atlas opens Set up Atlas. Each emulator shows its purpose and Ready (with its path) or Not found. Download page opens the official site in the browser; nothing downloads by itself.
2. Locate… accepts mGBA.app / melonDS.app (or the program on Windows and Linux) from an unusual folder and refuses the other emulator. Check again shows it Ready.
3. Choose folder… on a folder with game files and saves. Expect Pokémon games ticked, other valid games unticked, broken files under Skipped, and nothing added until Add. Added games appear in Library once.
4. Review… on a save opens the usual Add save review; Add adds it (linked to the game beside it if it has the same name), cancel adds nothing. Confirm the original save's bytes and date are unchanged.
5. Finish setup; relaunch Atlas and expect Home. Settings > Setup > Run setup… reopens it.
6. Steam Deck (Desktop Mode): expect the Flatpak note; install both from Discover and expect Ready (Flatpak).

Not yet checked on any platform: the screen in the native window, the folder picker, opening the download page, and Steam Deck detection on real SteamOS.

### Downloads from setup

With an emulator not installed (or on a test account), select its tile and press Download. Expect the file name, version, GitHub source, size, destination and check method before anything happens; Cancel fetches nothing. Download: macOS installs into `~/Applications` and keeps the quarantine mark (`xattr -p com.apple.quarantine ~/Applications/melonDS.app` shows `Atlas`); open it once from Finder and allow it. Windows: melonDS unpacks to `%LOCALAPPDATA%\Programs\melonDS`; mGBA opens its official installer. Linux/Steam Deck with Flatpak: installs from Flathub. An existing destination is refused. Not yet run for real on any platform.

## Fullscreen and controllers

Both adapters start sessions with `-f` (fullscreen). mGBA uses the user's own mGBA settings, including controller mapping; only its save folder is redirected. melonDS sessions use a private configuration that starts from melonDS defaults each time, so a controller mapped during a session is not kept yet; keeping a mapping needs a session-config field for it, not yet designed. Neither has been checked with a controller.

## mGBA regression check

Choose an existing GB/GBC/GBA playthrough, launch, save normally and close.
Expect the previous save-return flow and unchanged mGBA arguments. Check paired
titles such as FireRed / LeafGreen still allow the matching ROM.
