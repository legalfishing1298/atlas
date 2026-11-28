# Google Drive sync

Optional. Atlas works fully without an account. Not yet run against real Google Drive; see `PROGRESS.md`.

## Unit of sync

The **whole collection**, as one immutable snapshot file. Ownership spans saves, the Bank, Released and identities, so merging files one by one could leave one Pokémon in two places. Atlas never merges.

PKForge was checked first: `FolderMirrorSync` (two-way per-file merge, conflict copies) and `DataArchive` (union import of Banks) both can bring back a Pokémon that was moved elsewhere, and neither knows Atlas's saves, identities or journal. Both are unsuitable here.

| Uploaded | Never uploaded |
|---|---|
| managed saves and their imported originals, `saves.json` | ROMs, game files, keys, firmware, BIOS |
| Bank and Released records and indexes | emulators, their settings, artwork, sprite folders |
| identities, notes, journal, native archive, Pokémon history | game-file paths or any other device path |
| | play sessions, per-save local backups, tokens |

The snapshot is built from an allowlist of names inside Atlas's data folder, and every save in it must parse as a Pokémon save, on upload and again on download.

## Parts

- **Host** (`services/Atlas.Sidecar/Sync*.cs`): builds, validates and applies snapshots and decides what to do. No network, no processes, standard library only, so the iPhone build compiles it.
- **Desktop shell** (`src-tauri/src/sync*.rs`): sign-in, token storage and Drive requests. It only carries files; it decides nothing.
- **Interface**: Settings → Sync, plus a banner for conflicts and read-only state.

## Which side wins

Each snapshot records its parent snapshot(s), a collection id shared since the first upload, a content hash and the **main device**. Each device remembers the last snapshot it agreed with.

| This device | Drive | Result |
|---|---|---|
| unchanged | unchanged | nothing |
| changed | unchanged | upload |
| unchanged | newer | back up, then replace this device's collection |
| changed | newer | **conflict**: the user picks one |
| same content | same content | nothing (also covers a crash after an upload) |
| any | two newest versions (two devices uploaded) | **conflict** |
| any | older than, or missing, what was last agreed | **conflict** |
| any | a different collection (another account) | **conflict** |
| first connection, both hold something | | **conflict** |

A conflict is never resolved automatically. Keeping this device uploads it and marks the other Drive versions as kept (never pruned). Using Drive's version first saves this device's collection to `sync/backups/conflict-*.atlas.zip` (never pruned). There is no in-app restore of either yet.

## One main device

Only the main device may change the collection (import, update, play, transfer, release, restore, notes). Other devices follow it and are read-only; the host enforces this. "Make this the main device" is allowed only when up to date. The old main device becomes read-only at its next sync; changes it made offline in the meantime show up as a conflict. The main device keeps working offline. Disconnecting sync makes a device writable again, and its later changes meet Drive as a conflict, not a merge.

Google Drive offers no locking, so two devices acting at the same moment can both upload; this is detected as two newest versions and handled as a conflict.

Per-playthrough sync switches are **not** offered: leaving one save out would break ownership across the collection.

## Interruption recovery

- Upload: a resumable upload creates the Drive file only when complete. If Atlas stops before recording it, the next sync sees identical content and adopts it.
- Download: nothing local changes until the whole file is downloaded and validated.
- Replace: the current collection is backed up, the incoming snapshot is written to `sync/applying.atlas.zip`, then copied into place. If interrupted, the next start repeats the copy (repeatable) before anything else runs. The marker is removed last.
- Sync does nothing while a game session is open or a journal entry is unresolved.
- A download is applied only if the collection is still the one the decision was based on.

## Backups

Drive keeps the 5 newest snapshots plus anything kept from a conflict; older ones go to Drive's trash, not permanent deletion. This device keeps the last 10 pre-replace backups plus all conflict backups.

## Sign-in and tokens

- The owner creates one OAuth client ("Desktop app"). Saved as `apps/desktop/src-tauri/google-client.json` (gitignored) before building, it is compiled in and sign-in is one button, for friends using that build too. Without it, Atlas asks for the downloaded JSON through a system file dialog. No client is committed. Google does not treat a desktop client's secret as confidential.
- System browser, loopback redirect on `127.0.0.1`, PKCE S256, `state` check.
- One scope: `https://www.googleapis.com/auth/drive.file` (only files Atlas created). Non-sensitive per Google. Files copied into the folder by hand are invisible to Atlas.
- Client details and refresh token live in the operating system's credential store (Keychain, Windows Credential Manager, Linux Secret Service). If none is available, sign-in fails; there is no plain-text fallback. Access tokens stay in memory.
- Disconnect revokes the token and removes it. Files stay in Drive.
- Snapshots are **not** encrypted beyond Google's own storage: anyone with access to the Google account can read the saves.

Files appear in a visible **Atlas** folder in the user's Drive.

## Setting up (the owner does this)

1. At `console.cloud.google.com`, create a project.
2. Enable **Google Drive API** for it.
3. Open **Google Auth Platform**: enter an app name and contact email, audience **External**.
4. Under **Audience**, publish the app (**In production**). Left in "Testing", Google ends the sign-in every 7 days.
5. Under **Clients**, create a client of type **Desktop app** and download its JSON.
6. Save the JSON as `apps/desktop/src-tauri/google-client.json`, build Atlas, then Settings → Sync → **Sign in with Google**.
   (In a build without it: **Choose client file…** first.)

Use the same client on every device; another project cannot see these files. Keep the JSON out of the repository.

## Not covered

iPhone/iPad sign-in and transport (the host part is reusable), automatic sync while Atlas is closed, restoring a kept version in the app, per-playthrough controls.
