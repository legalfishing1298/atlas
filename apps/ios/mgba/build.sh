#!/bin/sh
# Builds libatlas_mgba.a from upstream/mgba for one Apple runtime: iossimulator-arm64 or ios-arm64.
# Output: .local/build/mgba-<runtime>/libatlas_mgba.a (ignored by Git). Needs Xcode and CMake (brew install cmake).
set -eu
runtime="${1:?usage: build.sh iossimulator-arm64|ios-arm64}"
here="$(cd "$(dirname "$0")" && pwd)"
root="$(cd "$here/../../.." && pwd)"
case "$runtime" in
  iossimulator-arm64) sysroot=iphonesimulator ;;
  ios-arm64) sysroot=iphoneos ;;
  *) echo "Unsupported runtime $runtime" >&2; exit 2 ;;
esac
out="$root/.local/build/mgba-$runtime"
mkdir -p "$out"
cmake -S "$here" -B "$out" -DCMAKE_POLICY_VERSION_MINIMUM=3.5 -DCMAKE_SYSTEM_NAME=iOS \
  -DCMAKE_OSX_SYSROOT="$sysroot" -DCMAKE_OSX_ARCHITECTURES=arm64 -DCMAKE_OSX_DEPLOYMENT_TARGET=17.0 \
  -DCMAKE_BUILD_TYPE=Release > "$out.configure.log" 2>&1
cmake --build "$out" --target atlas_mgba -j 8 > "$out.build.log"
echo "$out/libatlas_mgba.a"
