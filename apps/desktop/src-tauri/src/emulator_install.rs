//! Downloads an emulator from its official release when the user asks for it in setup.
//! Only the pinned files below can be fetched (their address, size and, where the project
//! publishes one, SHA-256 are part of Atlas). The user confirms each download after seeing the
//! file, source and size. Nothing is overwritten. On macOS the download keeps the quarantine mark,
//! so Gatekeeper still checks the app the first time the user opens it; Atlas never removes it.
use crate::{launcher, Backend};
use serde_json::{json, Value};
use sha2::{Digest, Sha256};
use std::{fs, io::Read, path::{Path, PathBuf}, process::Command};

#[derive(Clone, Copy, Debug, PartialEq)]
enum Package { Dmg, Zip, Installer, AppImage }

#[derive(Clone, Copy, Debug)]
struct Release {
    emulator: &'static str,
    version: &'static str,
    os: &'static str,
    file: &'static str,
    bytes: u64,
    /// Published by GitHub for the asset; mGBA 0.10.5's desktop files have none.
    sha256: Option<&'static str>,
    package: Package,
    url: &'static str,
}

/// Addresses, sizes and digests as read on 2026-11-28: mGBA, melonDS and Azahar from their GitHub
/// releases; Eden from its release server (sizes only, none published); Dolphin from dl.dolphin-emu.org,
/// with the macOS SHA-256 as recorded by Homebrew's cask.
const RELEASES: &[Release] = &[
    Release { emulator: "mGBA", version: "0.10.5", os: "macos", file: "mGBA-0.10.5-macos.dmg", bytes: 33_363_374, sha256: None, package: Package::Dmg,
        url: "https://github.com/mgba-emu/mgba/releases/download/0.10.5/mGBA-0.10.5-macos.dmg" },
    Release { emulator: "mGBA", version: "0.10.5", os: "windows", file: "mGBA-0.10.5-win64-installer.exe", bytes: 16_612_388, sha256: None, package: Package::Installer,
        url: "https://github.com/mgba-emu/mgba/releases/download/0.10.5/mGBA-0.10.5-win64-installer.exe" },
    Release { emulator: "mGBA", version: "0.10.5", os: "linux", file: "mGBA-0.10.5-appimage-x64.appimage", bytes: 25_208_000, sha256: None, package: Package::AppImage,
        url: "https://github.com/mgba-emu/mgba/releases/download/0.10.5/mGBA-0.10.5-appimage-x64.appimage" },
    Release { emulator: "melonDS", version: "1.1", os: "macos", file: "melonDS-1.1-macOS-universal.zip", bytes: 24_378_474,
        sha256: Some("79843a5e5cab93188bd11942bff5440b9505ee91c6f526f7e90c22e3cff6718d"), package: Package::Zip,
        url: "https://github.com/melonDS-emu/melonDS/releases/download/1.1/melonDS-1.1-macOS-universal.zip" },
    Release { emulator: "melonDS", version: "1.1", os: "windows", file: "melonDS-1.1-windows-x86_64.zip", bytes: 19_484_283,
        sha256: Some("9f3f8a244103be20b5b657af5b0ed1b2a66bb20a7181476a6d294c9a53d4f8c8"), package: Package::Zip,
        url: "https://github.com/melonDS-emu/melonDS/releases/download/1.1/melonDS-1.1-windows-x86_64.zip" },
    Release { emulator: "melonDS", version: "1.1", os: "linux", file: "melonDS-1.1-appimage-x86_64.zip", bytes: 34_289_284,
        sha256: Some("bf377420a2e95f2cd2cdda17d5372b51c2534f858b038db9ec6d129554875124"), package: Package::Zip,
        url: "https://github.com/melonDS-emu/melonDS/releases/download/1.1/melonDS-1.1-appimage-x86_64.zip" },
    Release { emulator: "Azahar", version: "2127.0.1", os: "macos", file: "azahar-macos-universal-2127.0.1.zip", bytes: 129_467_282, sha256: Some("0ac504d8e04ba16b9b4ea9cdc5128f74ca7793f6977dbaf5d7c2a0c3e8cc9c1f"), package: Package::Zip,
        url: "https://github.com/azahar-emu/azahar/releases/download/2127.0.1/azahar-macos-universal-2127.0.1.zip" },
    Release { emulator: "Azahar", version: "2127.0.1", os: "windows", file: "azahar-windows-msvc-2127.0.1.zip", bytes: 53_741_164, sha256: Some("0ea6107f54d0a16390bd520a3626b5bb89f1b07ab6d2e9c1d1e8d95e484c837e"), package: Package::Zip,
        url: "https://github.com/azahar-emu/azahar/releases/download/2127.0.1/azahar-windows-msvc-2127.0.1.zip" },
    Release { emulator: "Azahar", version: "2127.0.1", os: "linux", file: "azahar.AppImage", bytes: 135_604_728, sha256: Some("496501b49b6b90b474047bb70de218e704e3681e42884e015be40001efb99442"), package: Package::AppImage,
        url: "https://github.com/azahar-emu/azahar/releases/download/2127.0.1/azahar.AppImage" },
    Release { emulator: "Dolphin", version: "2609b", os: "macos", file: "dolphin-2609b-universal.dmg", bytes: 43_433_850, sha256: Some("d7a3464ae2b71106e9bce9f53dfdbf5a6a3df2637ee8f3f78234f77653eb0a64"), package: Package::Dmg,
        url: "https://dl.dolphin-emu.org/releases/2609b/dolphin-2609b-universal.dmg" },
    Release { emulator: "Dolphin", version: "2609b", os: "windows", file: "dolphin-2609b-x64.7z", bytes: 20_028_240, sha256: None, package: Package::Zip,
        url: "https://dl.dolphin-emu.org/releases/2609b/dolphin-2609b-x64.7z" },
    Release { emulator: "Eden", version: "v0.2.1", os: "macos", file: "Eden-macOS-v0.2.1.dmg", bytes: 24_259_461, sha256: None, package: Package::Dmg,
        url: "https://stable.eden-emu.dev/v0.2.1/Eden-macOS-v0.2.1.dmg" },
    Release { emulator: "Eden", version: "v0.2.1", os: "windows", file: "Eden-Windows-v0.2.1-amd64-msvc-standard.zip", bytes: 31_319_001, sha256: None, package: Package::Zip,
        url: "https://stable.eden-emu.dev/v0.2.1/Eden-Windows-v0.2.1-amd64-msvc-standard.zip" },
    Release { emulator: "Eden", version: "v0.2.1", os: "linux", file: "Eden-Linux-v0.2.1-amd64-gcc-standard.AppImage", bytes: 70_220_957, sha256: None, package: Package::AppImage,
        url: "https://stable.eden-emu.dev/v0.2.1/Eden-Linux-v0.2.1-amd64-gcc-standard.AppImage" },
];
/// Eden is not here: Atlas runs it from its own folder, which the Flatpak sandbox is not set up for.
const FLATHUB: [(&str, &str); 4] = [("mGBA", "io.mgba.mGBA"), ("melonDS", "net.kuribo64.melonDS"),
    ("Dolphin", "org.DolphinEmu.dolphin-emu"), ("Azahar", "org.azahar_emu.Azahar")];
fn flathub_id(name: &str) -> Option<&'static str> { FLATHUB.iter().find(|f| f.0 == name).map(|f| f.1) }

fn os() -> &'static str { if cfg!(target_os = "macos") { "macos" } else if cfg!(windows) { "windows" } else { "linux" } }
fn flatpak() -> Option<PathBuf> {
    (cfg!(target_os = "linux")).then(|| PathBuf::from("/usr/bin/flatpak")).filter(|p| p.is_file())
}
fn home() -> PathBuf { std::env::var_os(if cfg!(windows) { "USERPROFILE" } else { "HOME" }).map(PathBuf::from).unwrap_or_default() }

/// Where a download installs: the user's own Applications folder, LocalAppData programs, or ~/.local/share.
fn destination(release: &Release, home: &Path) -> PathBuf {
    match (release.os, release.emulator) {
        ("macos", name) => home.join("Applications").join(format!("{name}.app")),
        ("windows", "mGBA") => PathBuf::from(r"C:\Program Files\mGBA"),
        ("windows", name) => std::env::var_os("LOCALAPPDATA").map(PathBuf::from).unwrap_or_else(|| home.join("AppData/Local")).join("Programs").join(name),
        (_, name) => home.join(".local/share/atlas-emulators").join(name),
    }
}

/// What a download would do, for the user to confirm. Linux with Flatpak installs from Flathub instead.
fn plan_for(name: &str, os: &str, flatpak: bool, home: &Path) -> Result<Value, String> {
    if let Some(id) = flathub_id(name).filter(|_| os == "linux" && flatpak) {
        return Ok(json!({"name": name, "method": "flatpak", "file": id, "source": format!("Flathub ({id})"),
            "command": format!("flatpak install --user -y --noninteractive flathub {id}"), "bytes": null, "check": "Flathub's own signature checks"}));
    }
    let release = RELEASES.iter().find(|r| r.emulator == name && r.os == os).ok_or("Atlas has no download for this emulator on this system.")?;
    Ok(json!({"name": name, "method": "download", "file": release.file, "version": release.version, "source": release.url,
        "bytes": release.bytes, "destination": destination(release, home).display().to_string(),
        "check": if release.sha256.is_some() { "SHA-256 recorded for this release" } else { "Exact size only: Atlas has no checksum for this file" },
        "installer": release.package == Package::Installer}))
}

/// Size, then checksum when one is published. Anything else is deleted and refused.
fn verify(file: &Path, release: &Release) -> Result<(), String> {
    let mut input = fs::File::open(file).map_err(|e| e.to_string())?;
    let (mut hash, mut count, mut buffer) = (Sha256::new(), 0u64, vec![0u8; 1 << 16]);
    loop {
        let n = input.read(&mut buffer).map_err(|e| e.to_string())?;
        if n == 0 { break; }
        count += n as u64;
        hash.update(&buffer[..n]);
    }
    if count != release.bytes { return Err(format!("The download is {count} bytes, not the {} expected. Nothing was installed.", release.bytes)); }
    let actual = hash.finalize().iter().map(|b| format!("{b:02x}")).collect::<String>();
    if release.sha256.is_some_and(|expected| expected != actual) { return Err("The download's checksum does not match the release. Nothing was installed.".into()); }
    Ok(())
}

fn run(command: &mut Command, what: &str) -> Result<(), String> {
    let output = command.stdin(std::process::Stdio::null()).output().map_err(|e| format!("{what} could not run: {e}"))?;
    if output.status.success() { Ok(()) } else { Err(failure(what, &output.stderr)) }
}
/// The program's own last error line, so the user sees why (for example "curl: (6) Could not resolve host").
fn failure(what: &str, stderr: &[u8]) -> String {
    let text = String::from_utf8_lossy(stderr);
    match text.lines().map(str::trim).filter(|l| !l.is_empty()).last() {
        Some(line) => format!("{what} failed: {}", line.chars().take(300).collect::<String>()),
        None => format!("{what} failed."),
    }
}
/// Flathub for the current user only: a system-wide install needs an administrator password,
/// which a non-interactive install cannot ask for (SteamOS's `deck` user has none by default).
const FLATHUB_REPO: &str = "https://dl.flathub.org/repo/flathub.flatpakrepo";
fn flatpak_install(flatpak: &Path, id: &str) -> Result<(), String> {
    run(crate::host_env::command(flatpak).args(["remote-add", "--user", "--if-not-exists", "flathub", FLATHUB_REPO]), "Adding Flathub")?;
    run(crate::host_env::command(flatpak).args(["install", "--user", "-y", "--noninteractive", "flathub", id]), "Installing from Flathub")
}
/// Marks a file as downloaded from the internet, as a browser would, so Gatekeeper checks it on first open.
fn quarantine(path: &Path) -> Result<(), String> {
    let stamp = std::time::SystemTime::now().duration_since(std::time::UNIX_EPOCH).map(|d| d.as_secs()).unwrap_or(0);
    run(crate::host_env::command("/usr/bin/xattr").arg("-w").arg("com.apple.quarantine").arg(format!("0081;{stamp:x};Atlas;")).arg(path), "Marking the download")
}
/// The first entry inside `root` (searching a few levels down) that `wanted` accepts.
fn find_inside(root: &Path, wanted: &dyn Fn(&Path) -> bool) -> Option<PathBuf> {
    let mut stack = vec![(root.to_path_buf(), 0)];
    while let Some((dir, depth)) = stack.pop() {
        for entry in fs::read_dir(&dir).ok()?.flatten() {
            let path = entry.path();
            if wanted(&path) { return Some(path); }
            if depth < 3 && path.is_dir() && path.extension().is_none_or(|e| e != "app") { stack.push((path, depth + 1)); }
        }
    }
    None
}

/// Unpacks a .zip with the system's own tool.
pub(crate) fn unzip(file: &Path, into: &Path) -> Result<(), String> {
    if cfg!(target_os = "macos") { run(crate::host_env::command("/usr/bin/ditto").args(["-x", "-k"]).arg(file).arg(into), "Unpacking") }
    else if cfg!(windows) { run(crate::host_env::command("tar").arg("-xf").arg(file).arg("-C").arg(into), "Unpacking") }
    else { run(crate::host_env::command("unzip").arg("-q").arg(file).arg("-d").arg(into), "Unpacking") }
}

/// Unpacks a verified download into its destination and returns what to record as the emulator's location.
fn install(release: &Release, file: &Path, work: &Path, target: &Path) -> Result<Option<PathBuf>, String> {
    if target.exists() { return Err(format!("{} already exists. Atlas never overwrites it; use Locate… instead.", target.display())); }
    let unpacked = work.join("unpacked");
    fs::create_dir_all(&unpacked).map_err(|e| e.to_string())?;
    match release.package {
        Package::Dmg => {
            quarantine(file)?;
            let mount = work.join("mount");
            fs::create_dir_all(&mount).map_err(|e| e.to_string())?;
            run(crate::host_env::command("/usr/bin/hdiutil").args(["attach", "-nobrowse", "-readonly", "-noautoopen", "-mountpoint"]).arg(&mount).arg(file), "Opening the disk image")?;
            let app = find_inside(&mount, &|p| p.extension().is_some_and(|e| e == "app"));
            let copied = app.ok_or("The disk image has no app in it.".to_string()).and_then(|app| {
                fs::create_dir_all(target.parent().unwrap()).map_err(|e| e.to_string())?;
                run(crate::host_env::command("/usr/bin/ditto").arg(&app).arg(target), "Copying the app")
            });
            let _ = crate::host_env::command("/usr/bin/hdiutil").args(["detach", "-quiet"]).arg(&mount).status();
            copied?;
            quarantine(target)?;
            Ok(Some(target.to_path_buf()))
        }
        Package::Zip => {
            if cfg!(target_os = "macos") { quarantine(file)?; }
            unzip(file, &unpacked)?;
            let name = release.emulator.to_ascii_lowercase();
            let kind = |p: &Path, file: &str| match release.os { "macos" => file.ends_with(".app"), "windows" => file.ends_with(".exe"), _ => p.is_file() };
            let lower = |p: &Path| p.file_name().and_then(|n| n.to_str()).unwrap_or("").to_ascii_lowercase();
            let exact = find_inside(&unpacked, &|p| kind(p, &lower(p)) && p.file_stem().is_some_and(|s| s.eq_ignore_ascii_case(&name)));
            let found = exact.or_else(|| find_inside(&unpacked, &|p| lower(p).contains(&name) && kind(p, &lower(p)))).ok_or("The download does not contain the expected program.")?;
            if release.os == "macos" {
                fs::create_dir_all(target.parent().unwrap()).map_err(|e| e.to_string())?;
                run(crate::host_env::command("/usr/bin/ditto").arg(&found).arg(target), "Copying the app")?;
                quarantine(target)?;
                return Ok(Some(target.to_path_buf()));
            }
            // Windows and Linux: keep the whole unpacked folder (DLLs, resources) at the destination.
            let folder = if found.parent() == Some(unpacked.as_path()) { unpacked.clone() } else { found.parent().unwrap().to_path_buf() };
            fs::create_dir_all(target.parent().unwrap()).map_err(|e| e.to_string())?;
            fs::rename(&folder, target).map_err(|e| format!("Could not move the program into place: {e}"))?;
            let program = target.join(found.file_name().unwrap());
            #[cfg(unix)] { use std::os::unix::fs::PermissionsExt; let _ = fs::set_permissions(&program, fs::Permissions::from_mode(0o755)); }
            Ok(Some(program))
        }
        Package::AppImage => {
            fs::create_dir_all(target).map_err(|e| e.to_string())?;
            let program = target.join(release.file);
            fs::copy(file, &program).map_err(|e| e.to_string())?;
            #[cfg(unix)] { use std::os::unix::fs::PermissionsExt; let _ = fs::set_permissions(&program, fs::Permissions::from_mode(0o755)); }
            Ok(Some(program))
        }
        // The official installer opens for the user to finish; Windows' own checks apply to it.
        Package::Installer => {
            let keep = work.parent().unwrap().join(release.file);
            fs::rename(file, &keep).map_err(|e| e.to_string())?;
            crate::host_env::command(&keep).spawn().map_err(|e| format!("The installer could not be opened: {e}"))?;
            Ok(None)
        }
    }
}

#[tauri::command]
pub fn emulator_download_plan(backend: tauri::State<'_, Backend>, name: String) -> Result<Value, String> {
    if launcher::is_available(&backend.directory, &name) { return Err(format!("{name} is already installed.")); }
    plan_for(&name, os(), flatpak().is_some(), &home())
}

/// Runs the download the user confirmed. Success is reported only after the emulator is found where it was put.
#[tauri::command]
pub async fn download_emulator(backend: tauri::State<'_, Backend>, name: String) -> Result<Value, String> {
    if launcher::is_available(&backend.directory, &name) { return Err(format!("{name} is already installed.")); }
    let _one = backend.playing.try_lock().map_err(|_| "Wait until the running game or download finishes.")?;
    let directory = backend.directory.clone();
    tauri::async_runtime::spawn_blocking(move || -> Result<Value, String> {
        if let (Some(id), Some(flatpak)) = (flathub_id(&name), flatpak()) {
            flatpak_install(&flatpak, id)?;
        } else {
            let release = *RELEASES.iter().find(|r| r.emulator == name && r.os == os()).ok_or("Atlas has no download for this emulator on this system.")?;
            let work = directory.join("downloads").join(format!("{}-{}", release.emulator, std::process::id()));
            let _ = fs::remove_dir_all(&work);
            fs::create_dir_all(&work).map_err(|e| e.to_string())?;
            let file = work.join(release.file);
            let fetched = run(crate::host_env::command(if cfg!(windows) { "curl.exe" } else { "curl" })
                .args(["-fsSL", "--proto", "=https", "--proto-redir", "=https", "--max-filesize"]).arg((release.bytes + 1).to_string())
                .arg("-o").arg(&file).arg(release.url), "Downloading")
                .and_then(|_| verify(&file, &release))
                .and_then(|_| install(&release, &file, &work, &destination(&release, &home())));
            let _ = fs::remove_dir_all(&work);
            let located = fetched?;
            match located {
                Some(path) => launcher::remember_location(&directory, release.emulator, &path)?,
                None => return Ok(json!({"installed": false, "message": format!("The {} installer is open. Finish installing, then press Check again.", release.emulator)})),
            }
        }
        if !launcher::is_available(&directory, &name) { return Err(format!("{name} was downloaded but Atlas cannot find it. Use Locate….")); }
        Ok(json!({"installed": true, "message": if os() == "macos" && name == "Eden" {
            // Eden 0.2.1's app signature does not verify, so macOS offers no "open anyway" for it.
            "Eden is installed in your Applications folder, but macOS will call it damaged: this release’s signature does not verify. Atlas leaves macOS’s check on.".to_string()
        } else if os() == "macos" {
            format!("{name} is installed in your Applications folder. Open it once from Finder and allow it if macOS asks; Atlas leaves that check on.")
        } else { format!("{name} is installed.") }}))
    }).await.map_err(|e| e.to_string())?
}

#[cfg(test)]
mod tests {
    #[test]
    fn failures_carry_the_programs_last_error_line() {
        assert_eq!(super::failure("Downloading", b"progress\ncurl: (6) Could not resolve host: example.test\n\n"),
            "Downloading failed: curl: (6) Could not resolve host: example.test");
        assert_eq!(super::failure("Unpacking", b""), "Unpacking failed.");
    }

    use super::*;

    #[test]
    fn only_pinned_official_files_can_be_downloaded() {
        let official = ["https://github.com/mgba-emu/mgba/releases/download/", "https://github.com/melonDS-emu/melonDS/releases/download/",
            "https://github.com/azahar-emu/azahar/releases/download/", "https://dl.dolphin-emu.org/releases/", "https://stable.eden-emu.dev/"];
        for r in RELEASES {
            assert!(official.iter().any(|o| r.url.starts_with(o)) && r.url.ends_with(r.file));
            assert!(r.sha256.is_none_or(|h| h.len() == 64));
        }
        // Every emulator has a download on macOS and Windows.
        for name in ["mGBA", "melonDS", "Dolphin", "Azahar", "Eden"] {
            for os in ["macos", "windows"] { assert!(plan_for(name, os, false, Path::new("/h")).is_ok(), "{name} {os}"); }
            assert!(plan_for(name, "linux", true, Path::new("/h")).is_ok(), "{name} linux");
        }
        assert_eq!(plan_for("Eden", "linux", true, Path::new("/h")).unwrap()["method"], "download");
        // melonDS and Azahar publish checksums; where there is none the plan says so.
        assert!(RELEASES.iter().filter(|r| r.emulator == "melonDS" || r.emulator == "Azahar").all(|r| r.sha256.is_some()));
        let home = Path::new("/Users/someone");
        let plan = plan_for("melonDS", "macos", false, home).unwrap();
        assert_eq!(plan["destination"], "/Users/someone/Applications/melonDS.app");
        assert_eq!(plan["bytes"], 24_378_474);
        assert!(plan_for("mGBA", "macos", false, home).unwrap()["check"].as_str().unwrap().contains("Exact size only"));
        assert_eq!(plan_for("melonDS", "linux", true, home).unwrap()["method"], "flatpak");
        assert!(plan_for("https://evil.example/x.dmg", "macos", false, home).is_err());
    }

    #[test]
    fn a_wrong_size_or_checksum_is_refused() {
        let root = std::env::temp_dir().join(format!("atlas-verify-{}", std::process::id()));
        fs::create_dir_all(&root).unwrap();
        let file = root.join("x.zip");
        fs::write(&file, b"hello").unwrap();
        let mut release = RELEASES[3];
        release.bytes = 5;
        release.sha256 = Some("2cf24dba5fb0a30e26e83b2ac5b9e29e1b161e5c1fa7425e73043362938b9824");
        assert!(verify(&file, &release).is_ok());
        release.sha256 = Some("0000000000000000000000000000000000000000000000000000000000000000");
        assert!(verify(&file, &release).unwrap_err().contains("checksum"));
        release.bytes = 6;
        assert!(verify(&file, &release).unwrap_err().contains("bytes"));
        fs::remove_dir_all(root).unwrap();
    }

    /// Builds a disk image and a zip locally (nothing is downloaded) and installs from each.
    #[cfg(target_os = "macos")]
    #[test]
    fn installs_from_a_disk_image_and_a_zip_keeping_quarantine_and_never_overwriting() {
        let root = std::env::temp_dir().join(format!("atlas-install-{}", std::process::id()));
        let _ = fs::remove_dir_all(&root);
        let source = root.join("source");
        fs::create_dir_all(source.join("mGBA.app/Contents/MacOS")).unwrap();
        fs::write(source.join("mGBA.app/Contents/MacOS/mGBA"), b"x").unwrap();
        let dmg = root.join("mGBA.dmg");
        assert!(crate::host_env::command("/usr/bin/hdiutil").args(["create", "-quiet", "-fs", "HFS+", "-srcfolder"]).arg(&source).arg(&dmg).status().unwrap().success());
        let target = root.join("Applications/mGBA.app");
        let work = root.join("work");
        let release = RELEASES[0];
        assert_eq!(install(&release, &dmg, &work, &target).unwrap(), Some(target.clone()));
        assert!(target.join("Contents/MacOS/mGBA").is_file());
        let attr = crate::host_env::command("/usr/bin/xattr").arg("-p").arg("com.apple.quarantine").arg(&target).output().unwrap();
        assert!(String::from_utf8_lossy(&attr.stdout).contains("Atlas"));
        assert!(install(&release, &dmg, &root.join("work2"), &target).unwrap_err().contains("never overwrites"));

        fs::create_dir_all(source.join("melon/melonDS.app/Contents/MacOS")).unwrap();
        fs::write(source.join("melon/melonDS.app/Contents/MacOS/melonDS"), b"x").unwrap();
        let zip = root.join("melonDS.zip");
        assert!(crate::host_env::command("/usr/bin/ditto").args(["-c", "-k"]).arg(source.join("melon")).arg(&zip).status().unwrap().success());
        let melon = root.join("Applications/melonDS.app");
        assert_eq!(install(&RELEASES[3], &zip, &root.join("work3"), &melon).unwrap(), Some(melon.clone()));
        assert!(melon.join("Contents/MacOS/melonDS").is_file());
        fs::remove_dir_all(root).unwrap();
    }
}
