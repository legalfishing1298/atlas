import assert from 'node:assert/strict';
import { spawnSync } from 'node:child_process';
import { mkdtempSync, readFileSync, rmSync } from 'node:fs';
import { tmpdir } from 'node:os';
import { resolve, join } from 'node:path';
import { test } from 'node:test';

const root = resolve(import.meta.dirname, '..');

test('real sidecar processes review, commit and retry a synthetic managed deposit', () => {
  const directory = mkdtempSync(join(tmpdir(), 'atlas-ipc-test-'));
  const fixture = join(directory, 'synthetic-emerald.sav');
  const environment = {
    ...process.env,
    DOTNET_CLI_TELEMETRY_OPTOUT: '1',
    ATLAS_ENVIRONMENT: 'development',
    ATLAS_DATA_DIR: join(directory, 'collection'),
  };
  try {
    // Fixture creation is confined to the test assembly; no production generator exists.
    const generate = spawnSync('dotnet', ['test', 'tests/Atlas.Sidecar.Tests', '--no-restore',
      '--filter', 'FullyQualifiedName~ReaderNeverExposesParty'], {
      cwd: root, env: { ...environment, ATLAS_TEST_FIXTURE_OUTPUT: fixture }, encoding: 'utf8', timeout: 120_000,
    });
    assert.equal(generate.status, 0, generate.stderr + generate.stdout);
    const bytes = readFileSync(fixture).toString('base64');
    function invoke(method, payload = {}) {
      const process = spawnSync('dotnet', ['services/Atlas.Sidecar/bin/Debug/net11.0/Atlas.Sidecar.dll'], {
        cwd: root, env: environment, encoding: 'utf8', timeout: 30_000,
        input: JSON.stringify({ version: 1, method, payload }) + '\n',
      });
      assert.equal(process.error, undefined);
      const response = JSON.parse(process.stdout.trim());
      assert.equal(response.version, 1);
      assert.equal(process.status, response.ok ? 0 : 1, process.stderr);
      return response;
    }
    const imported = invoke('import_save', { name: 'Isolated IPC fixture', bytes, filename: 'synthetic-emerald.sav' });
    assert.equal(imported.ok, true);
    const save = imported.result.saves[0];
    const inspection = invoke('save_detail', { id: save.id });
    assert.equal(inspection.result.review.boxed, 1); // Party Pikachu is never surfaced.
    const comparison = { saveId: save.id, backupId: inspection.result.backups[0].id, expectedHash: save.hash };
    assert.deepEqual(invoke('compare_save_backup', comparison).result.slots, []);
    const originalState = invoke('state').result;
    const preview = invoke('preview_deposit', { saveId: save.id, sourceBox: 0, sourceSlot: 0, expectedHash: save.hash });
    assert.equal(preview.ok, true, preview.error);
    assert.deepEqual(invoke('state').result, originalState);
    const plan = preview.result;
    const committed = invoke('deposit_pokemon', plan);
    assert.equal(committed.ok, true, committed.error);
    assert.equal(committed.result.storedCount, 1);
    assert.equal(committed.result.saves[0].boxed, 0);
    assert.equal(committed.result.transactions[0].id, plan.operationId);
    assert.equal(committed.result.transactions[0].status, 'committed');
    assert.deepEqual(invoke('deposit_pokemon', plan).result, committed.result);
    assert.equal(invoke('deposit_pokemon', { ...plan, sourceSlot: 1 }).ok, false);
    assert.equal(invoke('preview_deposit', { saveId: save.id, sourceBox: 0, sourceSlot: 0, expectedHash: save.hash }).ok, false);
    assert.equal(invoke('compare_save_backup', comparison).ok, false);
    const latest = { ...comparison, expectedHash: committed.result.saves[0].hash };
    assert.equal(invoke('compare_save_backup', { ...latest, backupId: 'missing' }).ok, false);
    const diff = invoke('compare_save_backup', latest).result;
    assert.equal(diff.slots.length, 1);
    assert.deepEqual(diff.slots[0], { box: 0, slot: 0, before: inspection.result.review.boxes[0].pokemon[0], after: null });
    assert.equal(diff.before.boxed, 1);
    assert.equal(diff.after.boxed, 0);
    assert.deepEqual(invoke('state').result, committed.result);
    assert.equal(invoke('audit').result.healthy, true);
  } finally {
    // Only this test's uniquely created scratch directory is removed.
    rmSync(directory, { recursive: true, force: true });
  }
});
