# Testing and evidence

## Commands

```sh
npm run test             # React/Vitest suite
npm run test:platform    # platform/RID script tests
npm run test:sidecar     # C# unit/integration tests with generated fixtures
npm run test:ipc         # real sidecar subprocess protocol test
npm run devtools:smoke   # isolated real-backend harness flow
npm run build:web        # TypeScript/Vite production build
npm run verify           # UI, platform, build, C#, IPC, and Rust suites
```

The .NET test host and DevTools need loopback sockets. Dependency vulnerability lookup may warn when NuGet is unreachable; record it separately from test failures. Never substitute a personal save for a missing fixture.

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

On 2026-11-27 `npm run verify` passed (32 frontend, 2 platform, 34 .NET, 1 IPC, 9 Rust). `npm run devtools:smoke` passed deposit, withdrawal, retry and identity-preserving redeposit. None of this establishes gameplay or external-write support.
