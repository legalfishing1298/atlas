import assert from "node:assert/strict";
import test from "node:test";
import {
  requireSteamOsBuildHost,
  runtimeIdentifier,
} from "../scripts/platform.mjs";

test("maps supported desktop hosts to exact .NET runtime identifiers", () => {
  assert.equal(runtimeIdentifier("linux", "x64"), "linux-x64");
  assert.equal(runtimeIdentifier("darwin", "arm64"), "osx-arm64");
  assert.equal(runtimeIdentifier("win32", "x64"), "win-x64");
  assert.throws(
    () => runtimeIdentifier("freebsd", "x64"),
    /Unsupported Atlas build host/,
  );
  assert.throws(
    () => runtimeIdentifier("linux", "riscv64"),
    /Unsupported Atlas build host/,
  );
});

test("allows SteamOS packaging only on its native x64 Linux build host", () => {
  assert.doesNotThrow(() => requireSteamOsBuildHost("linux", "x64"));
  assert.throws(
    () => requireSteamOsBuildHost("darwin", "arm64"),
    /Linux x64 host/,
  );
  assert.throws(
    () => requireSteamOsBuildHost("linux", "arm64"),
    /Linux x64 host/,
  );
});
