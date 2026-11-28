# Testing and evidence

## Commands

```sh
npm run test             # interface tests
npm run test:platform    # platform script tests
npm run test:sidecar     # host tests over PKForge, generated fixtures
npm run test:ipc         # real host process
npm run verify           # all of the above plus build and Rust
```

PKForge's own suites run from `upstream/PKForge` with `DOTNET_ROLL_FORWARD=Major`; use `-c Release` for Engine tests.

Sync tests never contact Google: host tests simulate two devices over an in-memory remote, and the Rust end-to-end test runs the real host process and request code against a stand-in server on 127.0.0.1. It needs the host built (`dotnet test` or `dotnet build services/Atlas.Sidecar` first, as `npm run verify` does).

## Evidence ladder

1. Registry/compile evidence.
2. Parser acceptance of generated or authorized bytes.
3. Read inspection with checksum/layout assertions.
4. Managed-copy serialization with exact invariant assertions.
5. External-file write with backup, replacement, and interruption recovery.
6. Actual target game/emulator load and normal save.
7. Deposit/withdrawal ownership and no-duplication verification.
8. Cross-generation conversion and restored-history verification.

Each format records separate `unsupported`, `experimental`, `gameplay verified`, `native read verified`, `native write verified`, `transfer verified`, and `enhanced rendering verified` states. Higher levels are never inferred from lower ones.

## Fixture and integrity rules

- Use generated or explicitly authorized disposable saves with checksums/provenance recorded.
- Confirm party and unrelated bytes remain unchanged for any write path.
- Exercise preview nonmutation, cancellation, stale hashes, occupied slots, lock enforcement, duplicate/replay requests, migration, startup recovery, and process interruption.
- Run `git diff --check`, inspect the staged diff, and scan the intended commit for credentials, ROMs, keys, personal databases/saves, build output, and unlicensed assets.
- At meaningful UI milestones, launch the native app and inspect the supported resolutions and input modes in `UI_DESIGN.md`.

## Current verified baseline

See `PROGRESS.md`.
