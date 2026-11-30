#!/bin/sh
# Builds MeloNX's Ryujinx engine (Ryujinx.Library, NativeAOT, GPL-3.0) for the iPhone at a pinned commit.
# Source: .local/vendor/MeloNX (ignored by Git). Output: .local/build/ryujinx-ios-arm64/Ryujinx.Library.dylib.
# MeloNX pins .NET 10 in global.json; Atlas's Mac has .NET 11, so the vendored copy is allowed to roll forward.
# The engine needs JIT on the phone (StikDebug); it cannot run without it.
set -eu
here="$(cd "$(dirname "$0")" && pwd)"
root="$(cd "$here/../../.." && pwd)"
source="$root/.local/vendor/MeloNX"
commit="23e5e6e6014d5ec3ec89ff1272f3bc5ffa3c3481"
if [ ! -d "$source/.git" ]; then
  mkdir -p "$source"
  git -C "$source" init -q
  git -C "$source" remote add origin https://codeberg.org/Altrew/MeloNX.git
fi
if [ "$(git -C "$source" rev-parse HEAD 2>/dev/null || true)" != "$commit" ]; then
  git -C "$source" fetch -q --depth 1 origin "$commit"
  git -C "$source" checkout -q --detach "$commit"
fi
sed -i '' 's/"latestFeature"/"latestMajor"/' "$source/global.json"
out="$root/.local/build/ryujinx-ios-arm64"
dotnet publish "$source/src/Ryujinx.Library" -c Release -r ios-arm64 -o "$out"
# The app bundles it as RyujinxLibrary.framework. The engine loads libMoltenVK.dylib by name from its own folder, so
# MeloNX's iOS build of MoltenVK goes beside it (the published copy is for macOS) and is signed here, before the app
# build signs the framework around it. CODESIGN_IDENTITY defaults to the Mac's Apple Development certificate.
fw="$out/RyujinxLibrary.framework"
rm -rf "$fw"; mkdir -p "$fw"
cp "$out/Ryujinx.Library.dylib" "$fw/RyujinxLibrary"
install_name_tool -id @rpath/RyujinxLibrary.framework/RyujinxLibrary "$fw/RyujinxLibrary"
cp "$source/src/MeloNX/MeloNX/Dependencies/libMoltenVK.dylib" "$fw/libMoltenVK.dylib"
codesign -f -s "${CODESIGN_IDENTITY:-Apple Development}" "$fw/libMoltenVK.dylib"
cat > "$fw/Info.plist" <<PLIST
<?xml version="1.0" encoding="UTF-8"?>
<!DOCTYPE plist PUBLIC "-//Apple//DTD PLIST 1.0//EN" "http://www.apple.com/DTDs/PropertyList-1.0.dtd">
<plist version="1.0"><dict>
<key>CFBundleExecutable</key><string>RyujinxLibrary</string>
<key>CFBundleIdentifier</key><string>io.github.legalfishing1298.atlas.ryujinx</string>
<key>CFBundlePackageType</key><string>FMWK</string>
<key>CFBundleShortVersionString</key><string>1.0</string>
<key>CFBundleVersion</key><string>1</string>
<key>MinimumOSVersion</key><string>17.0</string>
</dict></plist>
PLIST
# MeloNX's BreakpointJIT asks the debugger (StikDebug) for JIT memory on TXM devices; the engine loads it by name.
rm -rf "$out/BreakpointJIT.framework"
cp -R "$source/src/MeloNX/MeloNX/Dependencies/BreakpointJIT.framework" "$out/BreakpointJIT.framework"
rm -rf "$out/BreakpointJIT.framework/Headers"
# The engine loads SDL3 as @rpath/SDL3.framework/SDL3, and FFmpeg for in-game video; MeloNX ships iOS builds of them.
for name in SDL3 libavcodec libavutil libswresample; do
  rm -rf "${out:?}/${name:?}.framework"
  cp -R "$source/src/MeloNX/MeloNX/Dependencies/$name.xcframework/ios-arm64/$name.framework" "$out/$name.framework"
  rm -rf "${out:?}/${name:?}.framework/Headers" "${out:?}/${name:?}.framework/Modules"
done
echo "$fw"
