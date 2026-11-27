import { spawnSync } from "node:child_process";
import { mkdirSync } from "node:fs";
import { resolve } from "node:path";
import { runtimeIdentifier } from "./platform.mjs";
const root = resolve(import.meta.dirname, "..");
const rid = runtimeIdentifier();
const env = {
  ...process.env,
  DOTNET_CLI_TELEMETRY_OPTOUT: "1",
  DOTNET_SKIP_FIRST_TIME_EXPERIENCE: "1",
  DOTNET_GENERATE_ASPNET_CERTIFICATE: "false",
  DOTNET_CLI_HOME: resolve(root, ".local/dotnet"),
  CARGO_HOME: resolve(root, ".local/cargo"),
};
mkdirSync(env.DOTNET_CLI_HOME, { recursive: true });
function run(command, args, cwd = root) {
  const result = spawnSync(command, args, {
    cwd,
    env,
    stdio: "inherit",
    shell: process.platform === "win32",
  });
  if (result.error) throw result.error;
  if (result.status !== 0) process.exit(result.status ?? 1);
}
run("dotnet", [
  "publish",
  "services/Atlas.Sidecar",
  "-c",
  "Release",
  "-r",
  rid,
  "--self-contained",
  "true",
  "-p:PublishSingleFile=true",
  "-p:IncludeNativeLibrariesForSelfExtract=true",
  "-o",
  "apps/desktop/src-tauri/sidecar",
]);
if (process.argv[2] !== "sidecar")
  run(
    "npm",
    ["run", "tauri", "--", process.argv[2] ?? "dev", ...process.argv.slice(3)],
    resolve(root, "apps/desktop"),
  );
