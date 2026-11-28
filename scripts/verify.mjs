import { spawnSync } from "node:child_process";
import { mkdirSync } from "node:fs";
import { resolve } from "node:path";

const root = resolve(import.meta.dirname, "..");
const environment = {
  ...process.env,
  DOTNET_CLI_TELEMETRY_OPTOUT: "1",
  DOTNET_SKIP_FIRST_TIME_EXPERIENCE: "1",
  DOTNET_GENERATE_ASPNET_CERTIFICATE: "false",
  DOTNET_CLI_HOME: resolve(root, ".local/dotnet"),
  CARGO_HOME: resolve(root, ".local/cargo"),
};

mkdirSync(environment.DOTNET_CLI_HOME, { recursive: true });

// tauri.conf.json declares `sidecar/` as a bundled resource. That directory is a
// gitignored publish artifact, so a clean clone or worktree has no such path and
// tauri-build fails with "resource path `sidecar` doesn't exist" before any Rust
// test runs. Tests do not execute the sidecar, so an empty placeholder is enough.
mkdirSync(resolve(root, "apps/desktop/src-tauri/sidecar"), { recursive: true });

function run(command, args) {
  const result = spawnSync(command, args, {
    cwd: root,
    env: environment,
    stdio: "inherit",
    shell: process.platform === "win32",
  });
  if (result.error) throw result.error;
  if (result.status !== 0) process.exit(result.status ?? 1);
}

run("npm", ["test"]);
run("npm", ["run", "test:platform"]);
run("npm", ["run", "build:web"]);
run("dotnet", ["test", "tests/Atlas.Sidecar.Tests", "--no-restore"]);
// The iPhone host bridge (apps/ios/Atlas.Mobile) runs on the Mac; building the iOS app itself needs Xcode (npm run build:ios).
run("dotnet", ["test", "tests/Atlas.Mobile.Tests"]);
run("npm", ["run", "test:ipc"]);
run("cargo", [
  "test",
  "--manifest-path",
  "apps/desktop/src-tauri/Cargo.toml",
  "--locked",
]);
