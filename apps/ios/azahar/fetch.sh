#!/bin/sh
# Fetches Azahar's official libretro core for iPhone (2127.0.1, GPL-2.0) and checks it against the SHA-256 GitHub
# publishes for the release. Output: .local/build/azahar-ios-arm64/AzaharLibretro.framework (ignored by Git), the
# unchanged core wrapped as a framework so the app build signs and bundles it.
# Device builds only: Azahar publishes no core for the iOS simulator.
set -eu
here="$(cd "$(dirname "$0")" && pwd)"
root="$(cd "$here/../../.." && pwd)"
out="$root/.local/build/azahar-ios-arm64"
url="https://github.com/azahar-emu/azahar/releases/download/2127.0.1/azahar-libretro-ios-arm64-2127.0.1.zip"
sha="b05098a2266f037c52a10018a8485e8fce063d47b324ff90122f6957018575e9"
mkdir -p "$out"
work="$(mktemp -d)"
trap 'rm -rf "$work"' EXIT
curl -fsSL --proto =https --proto-redir =https -o "$work/core.zip" "$url"
echo "$sha  $work/core.zip" | shasum -a 256 -c - >/dev/null
ditto -x -k "$work/core.zip" "$work/x"
fw="$work/AzaharLibretro.framework"
mkdir -p "$fw"
cp "$work/x/azahar_libretro.dylib" "$fw/AzaharLibretro"
install_name_tool -id @rpath/AzaharLibretro.framework/AzaharLibretro "$fw/AzaharLibretro" 2>/dev/null
cat > "$fw/Info.plist" <<PLIST
<?xml version="1.0" encoding="UTF-8"?>
<!DOCTYPE plist PUBLIC "-//Apple//DTD PLIST 1.0//EN" "http://www.apple.com/DTDs/PropertyList-1.0.dtd">
<plist version="1.0"><dict>
<key>CFBundleExecutable</key><string>AzaharLibretro</string>
<key>CFBundleIdentifier</key><string>io.github.legalfishing1298.atlas.azahar</string>
<key>CFBundlePackageType</key><string>FMWK</string>
<key>CFBundleShortVersionString</key><string>2127.0.1</string>
<key>CFBundleVersion</key><string>2127.0.1</string>
<key>MinimumOSVersion</key><string>17.0</string>
</dict></plist>
PLIST
rm -rf "$out/AzaharLibretro.framework"
mv "$fw" "$out/AzaharLibretro.framework"
echo "$out/AzaharLibretro.framework"
