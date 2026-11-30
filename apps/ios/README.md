# Atlas for iPhone (owner's phone only)

A .NET for iOS app: Atlas's React interface (`apps/desktop/dist`) in a WKWebView, with Atlas's host and PKForge running
in the same process (`Atlas.Mobile`), and mGBA (GB/GBC/GBA) and melonDS (DS) compiled in (`mgba/`, `melonds/`). iOS allows no child processes, no downloaded
code and no JIT, so nothing is launched or downloaded at runtime. Private use only: all of `art/` is bundled.

| Folder | What it is |
|---|---|
| `Atlas.Mobile/` | Platform-independent bridge: the desktop host files (linked, unchanged), bundled art, game library, commands. Tested on the Mac by `tests/Atlas.Mobile.Tests`. |
| `Atlas.iOS/` | The app: web view, `atlas://` scheme for the bundled interface, message bridge, document picker and export sheet, player. |
| `melonds/` | Builds `upstream/melonDS` (1.1, GPL-3.0, unmodified; interpreter, software renderer) with Atlas's small front end `AtlasMelonDS.cpp`. Also run by `dotnet build` when missing. |
| `mgba/` | Builds `upstream/mgba` (0.10.5, MPL-2.0, unmodified) as a static library for one runtime. `dotnet build` runs it when the library is missing. |

## 3DS and GameCube (device builds only)

`azahar/fetch.sh` and `dolphin/fetch.sh` download and check the prebuilt libretro cores (and Dolphin's `Sys` folder) into `.local/build`. The device build runs them when missing; run `dolphin/fetch.sh` once before the first device build so its `Sys` files are bundled. Neither core exists for the simulator.

## Needs

Xcode 27 with the iOS platform, `dotnet workload install ios`, `brew install cmake`, and `npm ci` at the repository root.

## Simulator

```sh
npm run build:ios
xcrun simctl install booted apps/ios/Atlas.iOS/bin/Debug/net11.0-ios/iossimulator-arm64/Atlas.iOS.app
xcrun simctl launch booted io.github.legalfishing1298.atlas
```

Files for the picker: drop them on the Simulator window, or copy them into Files' "On My iPhone" folder.

## Your iPhone, with a free Apple ID (not yet tried)

1. Xcode > Settings > Accounts: add your Apple ID (this creates a "Personal Team").
2. Connect the iPhone by cable, tap Trust, and turn on Settings > Privacy & Security > Developer Mode (the phone restarts).
3. Free accounts cannot make a signing profile from the command line. Once per week: in Xcode, File > New > Project > iOS App,
   set Bundle Identifier to `io.github.legalfishing1298.atlas`, Team to your Personal Team, choose your iPhone and press Run.
   That makes a 7-day profile for this identifier. If Xcode says the identifier is taken, pick another and pass it below.
4. Build and install Atlas:
   ```sh
   npm run build:web
   ```
   ```sh
   dotnet build apps/ios/Atlas.iOS -c Release -r ios-arm64 -t:Run -p:CodesignKey="Apple Development"
   ```
   (add `-p:AtlasBundleId=<your identifier>` if you changed it).
5. On the phone: Settings > General > VPN & Device Management > your Apple ID > Trust.

The install stops opening after 7 days; repeat steps 3–4 to renew. Free accounts allow 3 sideloaded apps at once.
