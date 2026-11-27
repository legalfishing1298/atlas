// End-to-end smoke test for Atlas DevTools.
//
// Spawns the DevTools bridge on an isolated port and data directory, then drives
// the real sidecar through the same HTTP surface the browser uses:
//   fixture -> import -> inspect -> preview -> apply -> retry -> withdraw -> redeposit -> audit
//
// Run with: npm run devtools:smoke

import assert from "node:assert/strict";
import { spawn } from "node:child_process";
import { mkdtempSync, rmSync } from "node:fs";
import { tmpdir } from "node:os";
import { join, resolve } from "node:path";

const root = resolve(import.meta.dirname, "../..");
const port = 4300 + Math.floor(Math.random() * 90);
const dataDir = mkdtempSync(join(tmpdir(), "atlas-devtools-smoke-"));
const base = `http://127.0.0.1:${port}`;

const server = spawn(process.execPath, [join(import.meta.dirname, "server.mjs")], {
  cwd: root,
  env: { ...process.env, ATLAS_DEVTOOLS_PORT: String(port), ATLAS_DEVTOOLS_DATA: dataDir },
  stdio: ["ignore", "pipe", "pipe"],
});
let serverOutput = "";
server.stdout.on("data", (d) => (serverOutput += d));
server.stderr.on("data", (d) => (serverOutput += d));

async function waitForHealth() {
  for (let attempt = 0; attempt < 60; attempt += 1) {
    try {
      const response = await fetch(`${base}/api/health`);
      if (response.ok) return await response.json();
    } catch {
      // Not listening yet.
    }
    await new Promise((r) => setTimeout(r, 250));
  }
  throw new Error(`DevTools server did not start.\n${serverOutput}`);
}

async function call(method, payload = {}) {
  const response = await fetch(`${base}/api/call`, {
    method: "POST",
    headers: { "content-type": "application/json" },
    body: JSON.stringify({ method, payload }),
  });
  const body = await response.json();
  assert.equal(response.ok, true, body.error);
  assert.equal(body.ok, true, body.error);
  return body.result;
}

try {
  const health = await waitForHealth();
  console.log(`health            ok (sidecar=${health.sidecar})`);

  const fixture = await fetch(`${base}/api/fixture`, { method: "POST" }).then((r) => r.json());
  assert.equal(fixture.ok, true, fixture.error);
  assert.ok(fixture.bytes.length > 1000, "fixture should be a real save-sized payload");
  console.log(`fixture           ${fixture.filename} (${fixture.bytes.length} base64 chars)`);

  const imported = await call("import_save", {
    name: "Smoke test Emerald",
    bytes: fixture.bytes,
    filename: fixture.filename,
  });
  assert.equal(imported.saves.length, 1);
  assert.equal(imported.saves[0].boxed, 1);
  const save = imported.saves[0];
  console.log(`import            ok (boxed=${save.boxed})`);

  const detail = await call("save_detail", { id: save.id });
  assert.equal(detail.review.boxed, 1);
  assert.equal(detail.review.boxes[0].pokemon.length, 1, "party Pikachu must not be surfaced");
  assert.equal(detail.backups.length, 1, "initial backup required");
  console.log(`inspect           ok (${detail.review.gameName}, boxes=${detail.review.boxCount})`);

  const before = await call("state");
  const plan = await call("preview_deposit", {
    saveId: save.id,
    sourceBox: 0,
    sourceSlot: 0,
    boxId: before.boxes[0].id,
    slot: 0,
    expectedHash: save.hash,
  });
  assert.equal((await call("state")).storedCount, before.storedCount, "preview must not mutate");
  console.log(`preview           ok (${plan.pokemon.speciesName} -> ${plan.boxName} slot ${plan.slot})`);

  const committed = await call("deposit_pokemon", plan);
  assert.equal(committed.storedCount, 1);
  assert.equal(committed.saves[0].boxed, 0);
  assert.equal(committed.transactions[0].id, plan.operationId);
  assert.equal(committed.transactions[0].status, "committed");
  console.log(`apply             ok (stored=${committed.storedCount}, journal=${committed.transactions[0].status})`);

  const retried = await call("deposit_pokemon", plan);
  assert.deepEqual(retried, committed, "an exact retry must be idempotent");
  console.log("retry             ok (idempotent, no second mutation)");

  let rejected = false;
  try {
    await call("deposit_pokemon", { ...plan, sourceSlot: 1 });
  } catch {
    rejected = true;
  }
  assert.equal(rejected, true, "a mismatched retry must fail closed");
  console.log("reuse guard       ok (mismatched operation rejected)");

  const identity = committed.storedPokemon[0].id;
  const emptied = await call("save_detail", { id: save.id });
  const withdrawPlan = await call("preview_withdraw", {
    pokemonId: identity,
    saveId: save.id,
    targetBox: 0,
    targetSlot: 0,
    expectedHash: emptied.review.hash,
  });
  assert.equal((await call("state")).storedCount, 1, "withdraw preview must not mutate");
  const withdrawn = await call("withdraw_pokemon", withdrawPlan);
  assert.equal(withdrawn.storedCount, 0);
  assert.equal(withdrawn.saves[0].boxed, 1);
  assert.equal(withdrawn.withdrawals[0].status, "committed");
  assert.deepEqual(await call("withdraw_pokemon", withdrawPlan), withdrawn, "withdraw retry must be idempotent");
  console.log("withdraw          ok (preview, apply, retry)");

  const refilled = await call("save_detail", { id: save.id });
  const redeposit = await call("preview_deposit", {
    saveId: save.id,
    sourceBox: 0,
    sourceSlot: 0,
    expectedHash: refilled.review.hash,
  });
  const returned = await call("deposit_pokemon", redeposit);
  assert.equal(returned.storedPokemon[0].id, identity, "identity must survive the round trip");
  console.log("round trip        ok (same Atlas identity)");

  const audit = await call("audit");
  assert.equal(audit.healthy, true, audit.findings.join("; "));
  console.log(`audit             ok (${audit.checkedSnapshots} snapshots)`);

  const log = await fetch(`${base}/api/log`).then((r) => r.json());
  assert.ok(log.entries.length >= 5, "bridge should log every call");
  console.log(`diagnostics       ok (${log.entries.length} entries)`);

  console.log("\nAll DevTools smoke checks passed.");
} finally {
  server.kill("SIGTERM");
  rmSync(dataDir, { recursive: true, force: true });
}
