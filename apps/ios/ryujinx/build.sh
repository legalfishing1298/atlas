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
dotnet publish "$source/src/Ryujinx.Library" -c Release -r ios-arm64 -o "$root/.local/build/ryujinx-ios-arm64"
echo "$root/.local/build/ryujinx-ios-arm64/Ryujinx.Library.dylib"
