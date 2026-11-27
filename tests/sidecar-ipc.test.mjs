import assert from 'node:assert/strict';
import { spawnSync } from 'node:child_process';
import { mkdtempSync, readFileSync, rmSync } from 'node:fs';
import { tmpdir } from 'node:os';
import { join, resolve } from 'node:path';
import { test } from 'node:test';

const root = resolve(import.meta.dirname, '..');

test('the host process reviews, commits and retries a deposit and withdrawal', () => {
  const directory = mkdtempSync(join(tmpdir(), 'atlas-ipc-test-'));
  const fixture = join(directory, 'synthetic-emerald.sav');
  const environment = { ...process.env, DOTNET_CLI_TELEMETRY_OPTOUT: '1', ATLAS_DATA_DIR: join(directory, 'data') };
  try {
    const generate = spawnSync('dotnet', ['test', 'tests/Atlas.Sidecar.Tests', '--no-restore',
      '--filter', 'FullyQualifiedName~ExportsGeneratedFixtureOnRequest'],
    { cwd: root, env: { ...environment, ATLAS_TEST_FIXTURE_OUTPUT: fixture }, encoding: 'utf8', timeout: 180_000 });
    assert.equal(generate.status, 0, generate.stderr + generate.stdout);
    const call = (method, payload = {}) => {
      const run = spawnSync('dotnet', ['services/Atlas.Sidecar/bin/Debug/net11.0/Atlas.Sidecar.dll'], {
        cwd: root, env: environment, encoding: 'utf8', timeout: 30_000,
        input: JSON.stringify({ version: 1, method, payload }) + '\n',
      });
      const response = JSON.parse(run.stdout.trim());
      assert.equal(response.ok, true, response.error);
      return response.result;
    };
    const bytes = readFileSync(fixture).toString('base64');
    assert.equal(call('inspect_save', { bytes }).duplicate, false);
    const saveId = call('import_save', { name: 'IPC fixture', bytes, filename: 'synthetic-emerald.sav' }).saves[0].id;
    const hash = () => call('read_save', { saveId }).hash;
    const plan = call('preview_deposit', { saveId, box: 0, slot: 0, expectedHash: hash() });
    assert.equal(call('state').bank.entries.length, 0);
    const deposited = call('deposit', plan);
    assert.equal(deposited.bank.entries.length, 1);
    assert.deepEqual(call('deposit', plan).bank, deposited.bank);
    const back = call('preview_withdraw', { bankId: deposited.bank.entries[0].id, saveId, box: 0, slot: 0, expectedHash: hash() });
    assert.equal(call('withdraw', back).bank.entries.length, 0);
    assert.equal(call('backups', { saveId }).length, 2);
  } finally {
    rmSync(directory, { recursive: true, force: true });
  }
});
