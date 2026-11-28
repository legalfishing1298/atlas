# Compatibility catalog handoff

Branch: codex/compatibility-registry. No production UI files changed.

Sidecar protocol command: `compatibility`, payload `{}`, read-only.
Result: `{ schemaVersion: 1, games: Game[] }`.
Each game has id, name, generation, console, region, revision, romHack,
emulatorCandidates, capabilities, verifiedOperatingSystems and knownIssues.
Each capability is `{status, basis, lastVerified?}`; current statuses are
planned, unsupported and verified. Verification is scoped by basis, never a
blanket claim for a generation, region, revision or operating system.

Capabilities distinguish identification, emulator availability, launch, discovery,
import, read, managed write, external write, deposit, withdrawal, forward/backward
transfer, historical preservation and enhanced rendering.

Claude: add `compatibility` to the Rust read-only method allowlist and define the
TypeScript result type before invoking it through the production interface.
No confirmation or progress events are needed for this read operation. The usual
sidecar error envelope applies. This catalog is informational; existing transfer
validation remains authoritative. Do not enable actions solely from its statuses.

45 targets cover the requested official titles and four hacks. Unverified revisions,
DLC, platforms and hacks remain explicit. FullDex and external replacement remain
unsupported. Existing fixture evidence is attributed to earlier tests, not new
gameplay tests.
