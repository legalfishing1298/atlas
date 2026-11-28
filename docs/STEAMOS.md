# SteamOS / Steam Deck preparation

Status: build-target and interaction preparation only. Atlas has not yet been built or exercised on real Steam Deck LCD/OLED hardware, SteamOS Desktop Mode, Gaming Mode, or EmuDeck. Do not describe the port as tested yet.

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
- Keyboard, mouse and touchscreen behavior remain available. Reduced-motion preferences remain honored.
- Settings offers Balanced and Battery Saver 3D modes. Battery Saver pauses animation, removes dynamic model shadows and lazy-loads GLBs; every mode pauses rendering when the viewer is hidden or off-screen.
- The AppImage includes the self-contained .NET sidecar; an ordinary user should not need a separate .NET installation.

## Hardware acceptance checklist

Before calling the port usable, verify on both Desktop Mode and Gaming Mode: first launch and writable app-data location; file/folder portals; managed save import; sprite/model folder selection; backup export; controller focus across all enabled controls; on-screen keyboard; suspend/resume; 3D WebKitGPU behavior; offline relaunch; AppImage executable bit; Add to Steam; Steam Input glyph/mapping behavior; and performance/thermals at 1280×800. Atlas's first-run setup finds Flathub installs of mGBA (`io.mgba.mGBA`) and melonDS (`net.kuribo64.melonDS`), shows the `flatpak install flathub …` command and detects SteamOS from `/etc/os-release` (untested on a Deck). EmuDeck's own installs, Flatpak packaging of Atlas, Steam artwork and installer automation remain separate work.
