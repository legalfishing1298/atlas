#!/bin/sh
# Builds libatlas_melonds.a (melonDS core + teakra + Atlas's front end, merged) for iossimulator-arm64 or ios-arm64.
# Output: .local/build/melonds-<runtime>/libatlas_melonds.a (ignored by Git). Needs Xcode and CMake.
set -eu
runtime="${1:?usage: build.sh iossimulator-arm64|ios-arm64}"
here="$(cd "$(dirname "$0")" && pwd)"
root="$(cd "$here/../../.." && pwd)"
case "$runtime" in
  iossimulator-arm64) sysroot=iphonesimulator ;;
  ios-arm64) sysroot=iphoneos ;;
  *) echo "Unsupported runtime $runtime" >&2; exit 2 ;;
esac
out="$root/.local/build/melonds-$runtime"
cmake -S "$here" -B "$out/cmake" -DCMAKE_SYSTEM_NAME=iOS -DCMAKE_OSX_SYSROOT="$sysroot" -DCMAKE_OSX_ARCHITECTURES=arm64 \
  -DCMAKE_OSX_DEPLOYMENT_TARGET=17.0 -DCMAKE_BUILD_TYPE=Release > "$out.configure.log" 2>&1
cmake --build "$out/cmake" --target atlas_melonds core teakra -j 8 > "$out.build.log"
libtool -static -o "$out/libatlas_melonds.a" \
  "$(find "$out/cmake" -name libatlas_melonds.a | head -1)" "$(find "$out/cmake" -name libcore.a | head -1)" \
  "$(find "$out/cmake" -name libteakra.a | head -1)" 2> "$out.libtool.log"
echo "$out/libatlas_melonds.a"
