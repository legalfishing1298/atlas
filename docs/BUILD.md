# Build and verification

Atlas currently requires Node 24+, npm, Rust/Cargo, .NET SDK 11.0.100 and Tauri's native platform prerequisites. The verified development host is Apple Silicon macOS with Apple Command Line Tools. Other targets remain untested; see [STEAMOS](STEAMOS.md) for the prepared but hardware-unverified Linux x64 AppImage path.

Install the pinned JavaScript dependencies with `npm ci`. NuGet and Cargo dependencies are pinned by their lockfiles. `npm run dev` publishes the self-contained sidecar, starts the local Vite server and launches Tauri. Debug data defaults to `.local/development` and the interface labels it as isolated development data.

`npm run build:debug` produces a development macOS bundle under `apps/desktop/src-tauri/target/debug/bundle/macos/Atlas.app`. `npm run build` produces the current platform's release bundle. These builds are unsigned and are not distribution artifacts.

On a native Linux x64 build host, `npm run build:steamos` publishes the self-contained `linux-x64` sidecar and requests an AppImage. The command refuses cross-builds and non-x64 Linux hosts so an incorrectly labeled Deck package cannot be produced accidentally.

`npm run verify` runs the UI suite, frontend production build, C# suite and Rust suite using workspace-local dependency caches. The C# test runner may need permission to open a loopback socket. Save tests use temporary databases and generated native bytes only; they never scan or modify personal saves.

Verification runs UI, platform-script, frontend build, C#, real sidecar IPC and Rust suites. `npm run test:ipc` invokes a test-only synthetic fixture generator and runs requests through separate compiled sidecar processes in a uniquely allocated temporary directory, then removes that test directory. It exercises managed import, nonmutating review, commit, exact retry, rejection and audit without accessing personal saves. Computer Use checks are performed separately against the native debug bundle. Linux packaging and Steam Deck hardware remain unverified until run on their native target.

PKForge is a submodule: clone with `--recurse-submodules`, or run `git submodule update --init --recursive` after checkout.
