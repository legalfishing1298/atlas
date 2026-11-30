# SteamOS / Steam Deck preparation

Status: the AppImage is built on GitHub Actions (see below); nothing has yet been run on a Deck. It has not been exercised on real Steam Deck LCD/OLED hardware, SteamOS Desktop Mode, Gaming Mode, or EmuDeck. Do not describe the port as tested yet.

## Getting the AppImage

GitHub builds it: `.github/workflows/steam-deck.yml` runs on every pull request, on pushes to `main` and on demand (Actions > Steam Deck build > Run workflow). It runs `npm run verify` on Ubuntu 22.04 and then `npm run build:steamos`. The AppImage is kept for 14 days as the run's `atlas-steam-deck-appimage` artifact. It contains `art/`, so it stays inside the private repository: share it only with friends, never as a public release.

```sh
gh run download --repo legalfishing1298/atlas --name atlas-steam-deck-appimage
```

## Installing on the Deck

1. Hold the power button > Switch to Desktop.
2. Open the repository's Actions page in the browser, choose the latest green Steam Deck build and download `atlas-steam-deck-appimage` (a zip). Extract it into a folder such as `~/Applications`.
3. Right-click `Atlas_*.AppImage` > Properties > Permissions > tick "Is executable". Double-click to launch.
4. To use it in Gaming Mode: open Steam in Desktop Mode > Games > Add a Non-Steam Game > Browse… > choose the AppImage. Then Return to Gaming Mode; it is in the Library under Non-Steam.

Install mGBA and melonDS from Discover (Flathub) or through Atlas's setup.

## Test steps on the Deck

Write down what happened for each step (works / broken + what you saw). Use a disposable or backed-up copy of a save, not your only copy.

Desktop Mode:
1. Launch: the window opens at 1280×800, first-run setup appears, and it says Steam Deck.
2. Setup > Emulators: mGBA and melonDS show as found after installing them from Flathub.
3. Setup > Games and saves: Choose a folder opens a folder picker; the scan lists your games and saves.
4. Import one save through the review and confirm it shows in its box.
5. Quit and relaunch: the save and box are still there (app data persisted).
6. Export a backup and confirm the file appears where you chose.
7. Play a Game Boy Advance game through mGBA; quit it and check Atlas picked up the session.

Gaming Mode (launched from Steam):
8. The D-pad/left stick move focus, A selects, B goes back, L1/R1 switch sections, and the controller hints appear.
9. Steam + X opens the on-screen keyboard in a search or text field.
10. Folder/file pickers open and can be used with the controller or touchscreen.
11. The 3D viewer works in Balanced and Battery Saver; note fan noise and battery drain over ~10 minutes.
12. Launching mGBA or melonDS from Atlas shows the game, its controls work, and quitting returns to Atlas.
13. Press the power button to sleep, wake the Deck, and check Atlas still responds.
14. Turn off Wi-Fi and relaunch: Atlas opens and works offline.

## Build target

Steam Deck is Linux x64. `npm run build:steamos` intentionally runs only on a native Linux x64 host, publishes the .NET sidecar for `linux-x64`, and asks Tauri to create an AppImage. Unsupported hosts and architectures fail instead of silently producing a mislabeled x64 sidecar.

Build on the oldest supported Linux base rather than on SteamOS itself. Tauri recommends Ubuntu 22.04 or Debian 12 as WebKitGTK 4.1-capable AppImage baselines; a newer build host can raise the required glibc version. Install Node 24, Rust, .NET SDK 11 and the current [Tauri Linux prerequisites](https://v2.tauri.app/start/prerequisites/), then run:

```sh
npm ci
npm run verify
npm run build:steamos
```

Expected artifact: `apps/desktop/src-tauri/target/release/bundle/appimage/Atlas_*.AppImage`. Tauri's [AppImage guidance](https://v2.tauri.app/distribute/appimage/) explains that AppImages run without a package-manager installation after being marked executable. Atlas does not currently bundle media frameworks because cries/audio are not implemented.

## Current handheld behavior

- A dedicated 1280×800/short-window layout collapses primary navigation to icons, keeps 6×5 storage usable, increases coarse-pointer targets and opens selected Pokémon details as a dismissible overlay.
- Standard Gamepad API mapping supports D-pad or left stick spatial focus, A/primary select and B/secondary back. Controller hints appear only after controller input.
- On Linux the host also reads controllers itself (gilrs, `gamepad_native.rs`) and uses that only when the webview reports no controller and Atlas has focus, since WebKitGTK may lack the Gamepad API. Arrow keys move focus and Escape goes back, which covers Steam's Desktop Mode layout (D-pad as arrow keys, A as Enter, B as Escape).
- Programs Atlas starts (flatpak, curl, unzip, xdg-open, emulators) get the AppImage's own library and data paths removed from their environment (`host_env.rs`), so they run with the system's libraries.
- Flathub emulators install for the current user (`flatpak install --user`, after `flatpak remote-add --user --if-not-exists flathub`): a system-wide install needs an administrator password that Atlas cannot ask for. Install errors now include the program's own last error line.
- Keyboard, mouse and touchscreen behavior remain available. Reduced-motion preferences remain honored.
- Settings offers Balanced and Battery Saver 3D modes. Battery Saver pauses animation, removes dynamic model shadows and lazy-loads GLBs; every mode pauses rendering when the viewer is hidden or off-screen.
- The AppImage includes the self-contained .NET sidecar; an ordinary user should not need a separate .NET installation.

## Hardware acceptance checklist

Before calling the port usable, verify on both Desktop Mode and Gaming Mode: first launch and writable app-data location; file/folder portals; managed save import; sprite/model folder selection; backup export; controller focus across all enabled controls; on-screen keyboard; suspend/resume; 3D WebKitGPU behavior; offline relaunch; AppImage executable bit; Add to Steam; Steam Input glyph/mapping behavior; and performance/thermals at 1280×800. Atlas's first-run setup finds Flathub installs of mGBA (`io.mgba.mGBA`) and melonDS (`net.kuribo64.melonDS`), shows the `flatpak install flathub …` command and detects SteamOS from `/etc/os-release` (untested on a Deck). EmuDeck's own installs, Flatpak packaging of Atlas, Steam artwork and installer automation remain separate work.
