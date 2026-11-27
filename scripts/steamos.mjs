import { spawnSync } from "node:child_process";
import { resolve } from "node:path";
import { requireSteamOsBuildHost } from "./platform.mjs";

try {
  requireSteamOsBuildHost();
} catch (error) {
  console.error(error.message);
  process.exit(1);
}

const launcher = resolve(import.meta.dirname, "desktop.mjs");
const result = spawnSync(
  process.execPath,
  [launcher, "build", "--bundles", "appimage"],
  { stdio: "inherit" },
);
if (result.error) throw result.error;
process.exit(result.status ?? 1);
