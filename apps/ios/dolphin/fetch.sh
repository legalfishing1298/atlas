#!/bin/sh
# Fetches libretro's Dolphin core for iPhone (GPL-2.0-or-later) and Dolphin's Sys folder from libretro's buildbot, and
# checks both against the SHA-256 Atlas recorded on 2026-11-28. The buildbot only keeps the latest nightly, so a new
# build fails the check: download it, review it, and update the sums here. Output (ignored by Git):
# .local/build/dolphin-ios-arm64/DolphinLibretro.framework and .local/build/dolphin-ios-arm64/dolphin-emu/Sys.
set -eu
here="$(cd "$(dirname "$0")" && pwd)"
root="$(cd "$here/../../.." && pwd)"
out="$root/.local/build/dolphin-ios-arm64"
core_url="https://buildbot.libretro.com/nightly/apple/ios-arm64/latest/dolphin_libretro.dylib.zip"
core_sha="7d3e403d07df52150e49583945e8cbdedf2d0b25247fd2a5a494eac749c1fad1"
sys_url="https://buildbot.libretro.com/assets/system/Dolphin.zip"
sys_sha="6697d842f51b499d1fa00bb6aa79a7094ca5990166c4a14c1d5c64aaba917c9e"
mkdir -p "$out"
work="$(mktemp -d)"
trap 'rm -rf "$work"' EXIT
curl -fsSL --proto =https --proto-redir =https -o "$work/core.zip" "$core_url"
curl -fsSL --proto =https --proto-redir =https -o "$work/sys.zip" "$sys_url"
echo "$core_sha  $work/core.zip" | shasum -a 256 -c - >/dev/null || { echo "The Dolphin core on the buildbot changed; review it and update core_sha." >&2; exit 1; }
echo "$sys_sha  $work/sys.zip" | shasum -a 256 -c - >/dev/null || { echo "Dolphin's Sys folder on the buildbot changed; review it and update sys_sha." >&2; exit 1; }
ditto -x -k "$work/core.zip" "$work/x"
ditto -x -k "$work/sys.zip" "$work/s"
fw="$work/DolphinLibretro.framework"
mkdir -p "$fw"
cp "$work/x/dolphin_libretro.dylib" "$fw/DolphinLibretro"
install_name_tool -id @rpath/DolphinLibretro.framework/DolphinLibretro "$fw/DolphinLibretro" 2>/dev/null
cat > "$fw/Info.plist" <<PLIST
<?xml version="1.0" encoding="UTF-8"?>
<!DOCTYPE plist PUBLIC "-//Apple//DTD PLIST 1.0//EN" "http://www.apple.com/DTDs/PropertyList-1.0.dtd">
<plist version="1.0"><dict>
<key>CFBundleExecutable</key><string>DolphinLibretro</string>
<key>CFBundleIdentifier</key><string>io.github.legalfishing1298.atlas.dolphin</string>
<key>CFBundlePackageType</key><string>FMWK</string>
<key>CFBundleShortVersionString</key><string>1.0</string>
<key>CFBundleVersion</key><string>1</string>
<key>MinimumOSVersion</key><string>17.0</string>
</dict></plist>
PLIST
rm -rf "$out/DolphinLibretro.framework" "$out/dolphin-emu"
mv "$fw" "$out/DolphinLibretro.framework"
mv "$work/s/dolphin-emu" "$out/dolphin-emu"
echo "$out"
