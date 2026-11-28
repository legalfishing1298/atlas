# Security and data boundaries

Never read a personal save, ROM or key without explicit authorization; tests use generated fixtures.

Import is an explicit single-file choice. Rust rejects encrypted Switch containers and oversized or unstable files, shows a review, rereads and compares before handing bytes to the host. The source path is not kept and the source is never written. The host addresses saves only by GUID inside its data folder. Party records are never returned or addressable. Play uses only a user-chosen game file whose header matches the save, runs a temporary copy, and checks the returned save before accepting it. Export is a dedicated native command: the frontend names a managed save, the system dialog chooses the destination, and the host refuses any existing file. The frontend can call only allowlisted methods and cannot choose paths. No telemetry. The only network calls are the ones the user asks for: official emulator downloads and, once connected, Google Drive sync.

PKForge validates candidates, refuses suspicious layouts, backs up and writes atomically. Atlas journals ownership moves and recovers on startup. Neither is a sandbox against malicious files or proof of legitimate gameplay.

Before release: parser fuzzing, protocol tests, signed binaries, disaster-recovery drills, removal of unused legacy native commands, license review. Do not enable external save writes yet.

## Google Drive sync

Optional and off until the user connects their own OAuth client (`SYNC.md`). Scope `drive.file` only. Client details and refresh token are kept in the operating system's credential store, access tokens in memory; nothing about the account is written to Atlas's folders or the repository. The host builds and accepts snapshots from an allowlist of file names, verifies checksums, requires every save to parse, and makes no network calls. The page can only start the five `sync_*` commands; it never sees tokens, paths or snapshot contents. Snapshots are not encrypted beyond Google's storage. Not yet run against real Google Drive.
