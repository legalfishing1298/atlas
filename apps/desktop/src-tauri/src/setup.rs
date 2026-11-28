//! First-run setup: find the emulators, then bring in games and saves from a folder the user chooses.
//! Nothing here installs software or adds anything by itself. Games go through the game library's
//! header checks; saves go through the same review-then-confirm import as a chosen file.
use crate::{game_library, launcher, Backend};
use serde::Serialize;
use serde_json::{json, Value};
use std::{fs, path::{Path, PathBuf}};

const MAX_DEPTH: usize = 6;
const MAX_ENTRIES: usize = 20_000;
const MAX_CANDIDATES: usize = 200;
const GAME_EXTENSIONS: [&str; 13] = ["gb", "gbc", "gba", "nds", "iso", "gcm", "rvz", "wia", "3ds", "cci", "cxi", "nsp", "xci"];
/// Native save files emulators write. Content is only read when the user asks to review one.
const SAVE_EXTENSIONS: [&str; 4] = ["sav", "srm", "dsv", "gci"];
/// Smallest Pokémon save (Game Boy, 32 KiB) to the largest DS save (512 KiB) plus emulator footers.
const SAVE_SIZES: std::ops::RangeInclusive<u64> = 32 * 1024..=512 * 1024 + 1024;

/// A file the scan found. The page only ever sees the id; the path stays here.
#[derive(Clone, Debug)]
pub(crate) struct Found {
    id: String,
    path: PathBuf,
    kind: Kind,
    /// For a save: the one game file with the same name in the same folder, if any.
    beside: Option<PathBuf>,
}
#[derive(Clone, PartialEq, Eq, PartialOrd, Ord, Debug)]
enum Kind { Game, Save }

#[derive(Serialize, Default, Debug)]
#[serde(rename_all = "camelCase")]
pub(crate) struct Scan {
    folder: String,
    games: Vec<Value>,
    saves: Vec<Value>,
    skipped: Vec<String>,
    /// True when the folder was larger than the scan limits and some files were not looked at.
    truncated: bool,
    #[serde(skip)]
    found: Vec<Found>,
}

fn setup_file(directory: &Path) -> PathBuf { directory.join("device-config/setup.json") }

/// True on SteamOS (Steam Deck), from /etc/os-release.
fn steam_deck(os_release: &str) -> bool {
    os_release.lines().any(|l| matches!(l.trim(), "ID=steamos" | "ID=\"steamos\"" | "VARIANT_ID=steamdeck" | "VARIANT_ID=\"steamdeck\""))
}

fn relative(root: &Path, path: &Path) -> String {
    path.strip_prefix(root).unwrap_or(path).display().to_string()
}

/// Walks `root` without following links, skipping hidden folders, app bundles and Atlas's own data
/// (managed copies must never be offered back as new saves). Game files are checked by header
/// (reading only); saves are listed by name and size and are not opened.
pub(crate) fn scan(root: &Path, atlas_data: &Path) -> Result<Scan, String> {
    let root = root.canonicalize().map_err(|e| format!("That folder could not be opened: {e}"))?;
    let atlas_data = atlas_data.canonicalize().unwrap_or_else(|_| atlas_data.to_path_buf());
    if root.starts_with(&atlas_data) {
        return Err("Choose a folder outside Atlas's own data.".into());
    }
    let library: Vec<String> = game_library::read(&atlas_data).unwrap_or_default().iter().map(|g| g.id().to_owned()).collect();
    let mut scan = Scan { folder: root.display().to_string(), ..Default::default() };
    let (mut stack, mut seen) = (vec![(root.clone(), 0usize)], 0usize);
    let mut files = vec![];
    while let Some((dir, depth)) = stack.pop() {
        let Ok(entries) = fs::read_dir(&dir) else { scan.skipped.push(format!("{}: could not be read", relative(&root, &dir))); continue };
        let mut entries: Vec<_> = entries.flatten().collect();
        entries.sort_by_key(|e| e.file_name());
        for entry in entries {
            seen += 1;
            if seen > MAX_ENTRIES { scan.truncated = true; break; }
            let path = entry.path();
            let name = entry.file_name().to_string_lossy().into_owned();
            let Ok(meta) = fs::symlink_metadata(&path) else { continue };
            if meta.file_type().is_symlink() || name.starts_with('.') { continue; }
            if meta.is_dir() {
                if path.starts_with(&atlas_data) || name.ends_with(".app") { continue; }
                if depth + 1 < MAX_DEPTH { stack.push((path, depth + 1)); } else { scan.truncated = true; }
                continue;
            }
            if !meta.is_file() { continue; }
            let extension = path.extension().and_then(|e| e.to_str()).unwrap_or("").to_ascii_lowercase();
            if GAME_EXTENSIONS.contains(&extension.as_str()) { files.push((path, Kind::Game, meta.len())); }
            else if SAVE_EXTENSIONS.contains(&extension.as_str()) {
                if SAVE_SIZES.contains(&meta.len()) { files.push((path, Kind::Save, meta.len())); }
                else { scan.skipped.push(format!("{}: not the size of a Pokémon save", relative(&root, &path))); }
            }
        }
        if scan.truncated && seen > MAX_ENTRIES { break; }
    }
    files.sort();
    if files.len() > MAX_CANDIDATES { files.truncate(MAX_CANDIDATES); scan.truncated = true; }
    // Game files first, so a save can be matched with the game beside it.
    let mut games: Vec<(PathBuf, game_library::RegisteredGame)> = vec![];
    for (path, kind, _) in files.iter().filter(|f| f.1 == Kind::Game) {
        match game_library::inspect(path) {
            Ok(game) => {
                let id = format!("g{}", scan.found.len());
                scan.games.push(json!({
                    "id": id, "file": relative(&root, path), "title": game.title(), "console": game.console(),
                    "game": game.pokemon_game(), "inLibrary": library.iter().any(|l| l == game.id()),
                }));
                scan.found.push(Found { id, path: path.clone(), kind: kind.clone(), beside: None });
                games.push((path.clone(), game));
            }
            Err(error) => scan.skipped.push(format!("{}: {error}", relative(&root, path))),
        }
    }
    for (path, kind, bytes) in files.iter().filter(|f| f.1 == Kind::Save) {
        let id = format!("s{}", scan.found.len());
        let beside = beside_game(path, &games);
        scan.saves.push(json!({"id": id, "file": relative(&root, path), "bytes": bytes,
            "besideGame": beside.map(|g| g.pokemon_game().unwrap_or(g.title()))}));
        scan.found.push(Found { id, path: path.clone(), kind: kind.clone(), beside: beside.map(|g| g.path().to_path_buf()) });
    }
    Ok(scan)
}

/// The game file next to a save with the same name ("Platinum.nds" beside "Platinum.sav"), as emulators lay them out.
fn beside_game<'a>(save: &Path, games: &'a [(PathBuf, game_library::RegisteredGame)]) -> Option<&'a game_library::RegisteredGame> {
    let mut matching = games.iter().filter(|(p, _)| p.parent() == save.parent() && p.file_stem() == save.file_stem());
    match (matching.next(), matching.next()) { (Some((_, g)), None) => Some(g), _ => None }
}

#[tauri::command]
pub fn setup_status(backend: tauri::State<'_, Backend>) -> Value {
    let done: Option<Value> = fs::read(setup_file(&backend.directory)).ok().and_then(|b| serde_json::from_slice(&b).ok());
    let platform = if cfg!(target_os = "macos") { "macos" } else if cfg!(windows) { "windows" } else { "linux" };
    let deck = cfg!(target_os = "linux") && fs::read_to_string("/etc/os-release").is_ok_and(|t| steam_deck(&t));
    json!({"completed": done.is_some(), "platform": platform, "steamDeck": deck,
        "emulators": launcher::setup_report(&backend.directory)})
}

#[tauri::command]
pub async fn finish_setup(backend: tauri::State<'_, Backend>) -> Result<(), String> {
    let _guard = backend.gate.lock().await;
    let path = setup_file(&backend.directory);
    fs::create_dir_all(path.parent().unwrap()).map_err(|e| e.to_string())?;
    let at = std::time::SystemTime::now().duration_since(std::time::UNIX_EPOCH).map(|d| d.as_millis() as u64).unwrap_or(0);
    let temporary = path.with_extension("tmp");
    fs::write(&temporary, json!({"completedAt": at}).to_string()).map_err(|e| e.to_string())?;
    fs::rename(temporary, path).map_err(|e| e.to_string())
}

/// Opens the emulator's official download page in the user's browser. The address is Atlas's own,
/// never one from the page; Atlas downloads and installs nothing.
#[tauri::command]
pub fn open_download_page(name: String) -> Result<(), String> {
    let url = launcher::download_page(&name).ok_or("Atlas has no download page for that.")?;
    let opener = if cfg!(target_os = "macos") { "open" } else if cfg!(windows) { "explorer" } else { "xdg-open" };
    std::process::Command::new(opener).arg(url).spawn().map(|_| ()).map_err(|e| format!("Could not open {url}: {e}"))
}

/// The user picks a folder; Atlas lists what it recognises there and adds nothing yet.
#[tauri::command]
pub async fn scan_folder(backend: tauri::State<'_, Backend>) -> Result<Option<Scan>, String> {
    let Some(folder) = rfd::AsyncFileDialog::new().set_title("Choose a folder with your games and saves").pick_folder().await
        else { return Ok(None) };
    let (root, data) = (folder.path().to_path_buf(), backend.directory.clone());
    let result = tauri::async_runtime::spawn_blocking(move || scan(&root, &data)).await.map_err(|e| e.to_string())??;
    *backend.scan.lock().await = result.found.clone();
    Ok(Some(result))
}

fn found(list: &[Found], id: &str, kind: Kind) -> Result<Found, String> {
    list.iter().find(|f| f.id == id && f.kind == kind).cloned().ok_or_else(|| "Scan the folder again.".into())
}

/// Registers the game files the user ticked, each re-checked exactly like Add Game.
#[tauri::command]
pub async fn add_scanned_games(backend: tauri::State<'_, Backend>, ids: Vec<String>) -> Result<Value, String> {
    let list = backend.scan.lock().await.clone();
    let paths = ids.iter().map(|id| found(&list, id, Kind::Game).map(|f| f.path)).collect::<Result<Vec<_>, _>>()?;
    let directory = backend.directory.clone();
    let _guard = backend.gate.lock().await;
    let (added, errors) = tauri::async_runtime::spawn_blocking(move || game_library::register_paths(&directory, &paths))
        .await.map_err(|e| e.to_string())?;
    Ok(json!({"added": added, "errors": errors}))
}

/// Reviews one found save like Import a Save: PKForge inspects a stable copy in memory, the original is
/// never changed, and nothing is added until `confirm_save_import`. A save beside its own game file is
/// linked to it after import, but only when PKForge says the save is that game.
#[tauri::command]
pub async fn review_scanned_save(backend: tauri::State<'_, Backend>, id: String) -> Result<Value, String> {
    let list = backend.scan.lock().await.clone();
    let Found { path, beside, .. } = found(&list, &id, Kind::Save)?;
    crate::reject_non_game_container(&path)?;
    // The game beside it is checked again now, in case it changed since the scan.
    let beside = match beside {
        Some(game) => tauri::async_runtime::spawn_blocking(move || game_library::inspect(&game).ok()).await.map_err(|e| e.to_string())?,
        None => None,
    };
    let filename: String = path.file_name().and_then(|n| n.to_str()).unwrap_or("save.sav").chars().filter(|c| !c.is_control()).take(255).collect();
    let review = crate::stage_import(&backend, path, filename, beside.as_ref().map(|g| g.path().to_path_buf())).await?;
    let fits = beside.as_ref().and_then(|g| g.pokemon_game()).is_some_and(|game|
        review["review"]["gameName"].as_str().is_some_and(|n| n.split('/').any(|part| part.trim() == game)));
    if !fits {
        if let Some(pending) = backend.pending.lock().await.as_mut() { pending.rom = None; }
    }
    Ok(review)
}

#[cfg(test)]
mod tests {
    use super::*;

    fn gba(code: &[u8; 4]) -> Vec<u8> {
        let mut rom = vec![0u8; 0x400];
        rom[0xa0..0xac].copy_from_slice(b"POKEMON FIRE");
        rom[0xac..0xb0].copy_from_slice(code);
        rom[0xb2] = 0x96;
        rom[0xbd] = rom[0xa0..0xbd].iter().fold(0u8, |v, b| v.wrapping_sub(*b)).wrapping_sub(0x19);
        rom
    }

    #[test]
    fn scan_offers_games_and_saves_but_adds_and_opens_nothing() {
        let root = std::env::temp_dir().join(format!("atlas-scan-{}", std::process::id()));
        let _ = fs::remove_dir_all(&root);
        let (games, data) = (root.join("Games"), root.join("AtlasData"));
        fs::create_dir_all(games.join("GBA/.hidden")).unwrap();
        fs::create_dir_all(data.join("saves")).unwrap();
        fs::write(games.join("GBA/FireRed.gba"), gba(b"BPRE")).unwrap();
        let save = games.join("GBA/FireRed.sav");
        fs::write(&save, vec![0xffu8; 128 * 1024]).unwrap();
        fs::write(games.join("GBA/notes.sav"), b"tiny").unwrap();
        fs::write(games.join("GBA/broken.gba"), vec![0u8; 0x400]).unwrap();
        fs::write(games.join("GBA/.hidden/Hidden.gba"), gba(b"BPEE")).unwrap();
        fs::write(data.join("saves/managed.sav"), vec![0u8; 128 * 1024]).unwrap();
        #[cfg(unix)] std::os::unix::fs::symlink(&data, games.join("link")).unwrap();
        let before = fs::read(&save).unwrap();
        let modified = fs::metadata(&save).unwrap().modified().unwrap();

        let result = scan(&games, &data).unwrap();
        assert_eq!(result.games.len(), 1, "{:?}", result);
        assert_eq!(result.games[0]["game"], "FireRed");
        assert_eq!(result.games[0]["inLibrary"], false);
        assert_eq!(result.saves.len(), 1);
        assert_eq!(result.saves[0]["besideGame"], "FireRed");
        let save_found = result.found.iter().find(|f| f.kind == Kind::Save).unwrap();
        assert_eq!(save_found.beside.as_deref(), Some(games.join("GBA/FireRed.gba").canonicalize().unwrap().as_path()));
        assert!(result.skipped.iter().any(|s| s.contains("broken.gba")));
        assert!(result.skipped.iter().any(|s| s.contains("notes.sav")));
        assert!(result.found.iter().all(|f| !f.path.starts_with(data.canonicalize().unwrap())));
        // Scanning registers nothing and leaves the save exactly as it was.
        assert!(game_library::read(&data).unwrap().is_empty());
        assert_eq!(fs::read(&save).unwrap(), before);
        assert_eq!(fs::metadata(&save).unwrap().modified().unwrap(), modified);
                // Atlas's own data folder can never be scanned for "new" saves.
        assert!(scan(&data, &data).is_err());
        assert!(scan(&data.join("saves"), &data).is_err());
        fs::remove_dir_all(root).unwrap();
    }

    #[test]
    fn scanned_game_ids_only_resolve_to_their_kind() {
        let list = vec![Found { id: "g0".into(), path: "/a.gba".into(), kind: Kind::Game, beside: None },
            Found { id: "s1".into(), path: "/a.sav".into(), kind: Kind::Save, beside: Some("/a.gba".into()) }];
        assert!(found(&list, "g0", Kind::Game).is_ok());
        assert!(found(&list, "g0", Kind::Save).is_err());
        assert!(found(&list, "s1", Kind::Game).is_err());
        assert!(found(&list, "../etc", Kind::Save).is_err());
    }

    #[test]
    fn steam_deck_is_recognised_from_os_release() {
        assert!(steam_deck("NAME=\"SteamOS\"\nID=steamos\nVARIANT_ID=steamdeck\n"));
        assert!(!steam_deck("NAME=Ubuntu\nID=ubuntu\nID_LIKE=debian\n"));
    }

    #[test]
    fn setup_reports_every_adapter_with_an_official_page_and_honest_isolation() {
        let root = std::env::temp_dir().join(format!("atlas-setup-report-{}", std::process::id()));
        let report = launcher::setup_report(&root);
        assert_eq!(report.iter().map(|r| r["name"].as_str().unwrap()).collect::<Vec<_>>(), ["mGBA", "melonDS", "Dolphin", "Azahar", "Eden"]);
        for r in &report {
            let url = r["downloadUrl"].as_str().unwrap();
            assert!(url.starts_with("https://") || (url.is_empty() && r["name"] == "Eden"));
            assert_eq!(r["fullscreen"], true);
            assert_eq!(r["located"], false);
        }
        assert!(report[0]["isolation"].as_str().unwrap().contains("your own mGBA settings"));
        assert!(report[1]["isolation"].as_str().unwrap().contains("Private settings"));
        assert_eq!(report[1]["gameplayVerifiedOn"], json!([]));
        assert_eq!(report[2]["gameplayVerifiedOn"], json!([]));
        assert_eq!(report[2]["downloadable"], false);
        assert_eq!((&report[3]["downloadable"], &report[3]["gameplayVerifiedOn"]), (&json!(false), &json!([])));
        assert_eq!(launcher::download_page("melonDS"), Some("https://melonds.kuribo64.net/downloads.php"));
        assert!(launcher::download_page("https://evil.example").is_none());
        assert!(launcher::download_page("Eden").is_none());
    }
}
