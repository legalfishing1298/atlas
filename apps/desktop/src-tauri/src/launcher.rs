//! Launches a user-chosen game in an installed mGBA. The save travels through the host's
//! session (see the sidecar); this file only handles game files and the emulator process.
use crate::{call, Backend};
use serde_json::{json, Value};
use std::{
    collections::BTreeMap,
    io::Read,
    path::{Path, PathBuf},
    time::{SystemTime, UNIX_EPOCH},
};

const MAX_ROM: u64 = 32 * 1024 * 1024;

#[derive(serde::Serialize, serde::Deserialize, Clone, Default)]
#[serde(rename_all = "camelCase")]
pub struct GameFile {
    path: String,
    last_played: Option<u64>,
}

fn config_path(directory: &Path) -> PathBuf {
    directory.join("device-config").join("games.json")
}
fn load_games(directory: &Path) -> BTreeMap<String, GameFile> {
    std::fs::read(config_path(directory))
        .ok()
        .and_then(|bytes| serde_json::from_slice(&bytes).ok())
        .unwrap_or_default()
}
fn store_games(directory: &Path, games: &BTreeMap<String, GameFile>) -> Result<(), String> {
    let path = config_path(directory);
    std::fs::create_dir_all(path.parent().expect("config has a parent")).map_err(|e| e.to_string())?;
    let temporary = path.with_extension("tmp");
    std::fs::write(&temporary, serde_json::to_vec(games).map_err(|e| e.to_string())?).map_err(|e| e.to_string())?;
    std::fs::rename(&temporary, &path).map_err(|e| e.to_string())
}

/// Where mGBA is installed, if it is. Atlas never downloads or modifies it.
pub fn find_emulator() -> Option<(PathBuf, Vec<String>)> {
    let mut candidates: Vec<PathBuf> = Vec::new();
    if cfg!(target_os = "macos") {
        candidates.push("/Applications/mGBA.app/Contents/MacOS/mGBA".into());
        if let Some(home) = std::env::var_os("HOME") {
            candidates.push(PathBuf::from(home).join("Applications/mGBA.app/Contents/MacOS/mGBA"));
        }
    } else if cfg!(windows) {
        candidates.push(r"C:\Program Files\mGBA\mGBA.exe".into());
    } else {
        candidates.extend(["/usr/bin/mgba-qt", "/usr/local/bin/mgba-qt"].map(PathBuf::from));
    }
    if let Some(found) = candidates.into_iter().find(|p| p.is_file()) {
        return Some((found, Vec::new()));
    }
    // Steam Deck installs mGBA as a flatpak. Not yet verified on hardware.
    let flatpak = Path::new("/usr/bin/flatpak");
    let installed = ["/var/lib/flatpak/app/io.mgba.mGBA".into(), std::env::var_os("HOME").map(|h| PathBuf::from(h).join(".local/share/flatpak/app/io.mgba.mGBA")).unwrap_or_default()]
        .iter()
        .any(|p: &PathBuf| p.is_dir());
    (cfg!(target_os = "linux") && flatpak.is_file() && installed).then(|| (flatpak.to_path_buf(), vec!["run".into(), "io.mgba.mGBA".into()]))
}

/// Refuses a game file that does not belong to the save, which a game would treat as corrupt.
fn check_rom(path: &Path, game: &str) -> Result<&'static str, String> {
    // A save that fits either version of a pair is named for both ("FireRed / LeafGreen").
    if game.contains('/') {
        let mut failure = String::new();
        for name in game.split('/').map(str::trim) {
            match check_rom(path, name) {
                Ok(extension) => return Ok(extension),
                Err(error) => failure = error,
            }
        }
        return Err(failure);
    }
    let extension = path.extension().and_then(|e| e.to_str()).unwrap_or("").to_ascii_lowercase();
    let (expected, code): (&'static str, Option<&[u8]>) = match game {
        "FireRed" => ("gba", Some(b"BPR")),
        "LeafGreen" => ("gba", Some(b"BPG")),
        "Emerald" => ("gba", Some(b"BPE")),
        "Ruby" => ("gba", Some(b"AXV")),
        "Sapphire" => ("gba", Some(b"AXP")),
        "Red" | "Blue" | "Yellow" => ("gb", None),
        "Gold" | "Silver" | "Crystal" => ("gbc", None),
        _ => return Err(format!("Atlas can’t play {game} yet. Only Game Boy, Color and Advance games are supported.")),
    };
    // Original Game Boy dumps use either extension.
    let fits = if code.is_some() { extension == "gba" } else { extension == "gb" || extension == "gbc" };
    if !fits {
        return Err(format!("Choose a .{expected} game file for {game}."));
    }
    let file = std::fs::File::open(path).map_err(|e| format!("The game file could not be opened: {e}"))?;
    let metadata = file.metadata().map_err(|e| e.to_string())?;
    if !metadata.is_file() || metadata.len() < 0x150 || metadata.len() > MAX_ROM {
        return Err("That is not a usable game file.".into());
    }
    if let Some(code) = code {
        let mut header = [0u8; 0xB0];
        (&file).read_exact(&mut header).map_err(|e| e.to_string())?;
        if &header[0xAC..0xAF] != code {
            return Err(format!("That game file is not {game}."));
        }
        return Ok("gba");
    }
    Ok(if extension == "gb" { "gb" } else { "gbc" })
}

async fn game_name(backend: &Backend, save_id: &str) -> Result<String, String> {
    let state = call(backend, "state", json!({})).await?;
    state["saves"]
        .as_array()
        .and_then(|saves| saves.iter().find(|s| s["id"] == save_id))
        .and_then(|s| s["game"].as_str())
        .map(str::to_owned)
        .ok_or_else(|| "That save no longer exists.".into())
}

#[tauri::command]
pub fn emulator_status() -> Value {
    json!({"available": find_emulator().is_some(), "name": "mGBA"})
}

#[tauri::command]
pub fn games(backend: tauri::State<'_, Backend>) -> Value {
    let games = load_games(&backend.directory);
    games
        .iter()
        .map(|(id, game)| {
            let path = Path::new(&game.path);
            (id.clone(), json!({"file": path.file_name().and_then(|n| n.to_str()), "found": path.is_file(), "lastPlayed": game.last_played}))
        })
        .collect::<serde_json::Map<_, _>>()
        .into()
}

/// The frontend names only a save; the game file comes from the system dialog.
#[tauri::command]
pub async fn choose_rom(backend: tauri::State<'_, Backend>, save_id: String) -> Result<bool, String> {
    let game = game_name(&backend, &save_id).await?;
    let Some(file) = rfd::AsyncFileDialog::new()
        .set_title(format!("Choose your {game} game file"))
        .add_filter("Game Boy games", &["gba", "gb", "gbc"])
        .pick_file()
        .await
    else {
        return Ok(false);
    };
    check_rom(file.path(), &game)?;
    let mut games = load_games(&backend.directory);
    let path = file.path().to_str().ok_or("That folder name is not supported.")?.to_owned();
    games.entry(save_id).or_default().path = path;
    store_games(&backend.directory, &games)?;
    Ok(true)
}

/// Runs the game until the emulator quits, then brings the save back.
#[tauri::command]
pub async fn play(backend: tauri::State<'_, Backend>, save_id: String) -> Result<Value, String> {
    let (emulator, prefix) = find_emulator().ok_or("mGBA is not installed.")?;
    let game = game_name(&backend, &save_id).await?;
    let source = load_games(&backend.directory)
        .get(&save_id)
        .map(|g| PathBuf::from(&g.path))
        .ok_or("Choose the game file first.")?;
    let extension = check_rom(&source, &game)?;
    let _running = backend.playing.try_lock().map_err(|_| "A game is already running.")?;

    let session = call(&backend, "session_start", json!({"saveId": save_id})).await?;
    let folder = PathBuf::from(session["folder"].as_str().ok_or("The game session could not be prepared.")?);
    // mGBA keeps the save beside the game under the same name, so it gets its own copy of both.
    let rom = folder.join(format!("game.{extension}"));
    let launched = match std::fs::copy(&source, &rom) {
        Ok(_) => {
            let mut command = tokio::process::Command::new(&emulator);
            if let [run, app] = prefix.as_slice() {
                // The flatpak sandbox must be allowed to see the session folder.
                command.arg(run).arg(format!("--filesystem={}", folder.display())).arg(app);
            }
            command
                .arg("-f")
                .arg("-C")
                .arg(format!("savegamePath={}", folder.display()))
                .arg(&rom)
                .status()
                .await
                .map_err(|e| format!("mGBA could not be started: {e}"))
        }
        Err(e) => Err(format!("The game file could not be copied: {e}")),
    };
    let _ = std::fs::remove_file(&rom);
    let mut games = load_games(&backend.directory);
    if let Some(entry) = games.get_mut(&save_id) {
        entry.last_played = SystemTime::now().duration_since(UNIX_EPOCH).ok().map(|d| d.as_millis() as u64);
        store_games(&backend.directory, &games)?;
    }
    // Always settle the session: whatever the emulator saved is checked, never assumed.
    let result = call(&backend, "session_finish", json!({"saveId": save_id})).await?;
    launched.map(|_| result)
}

/// For a session left open by a crash, or one whose save was refused.
#[tauri::command]
pub async fn finish_session(backend: tauri::State<'_, Backend>, save_id: String) -> Result<Value, String> {
    let _running = backend.playing.try_lock().map_err(|_| "Quit the running game first.")?;
    call(&backend, "session_finish", json!({"saveId": save_id})).await
}
#[tauri::command]
pub async fn discard_session(backend: tauri::State<'_, Backend>, save_id: String) -> Result<Value, String> {
    let _running = backend.playing.try_lock().map_err(|_| "Quit the running game first.")?;
    call(&backend, "session_discard", json!({"saveId": save_id})).await
}

#[cfg(test)]
mod tests {
    use super::*;

    #[test]
    fn a_game_file_must_belong_to_the_save() {
        let root = std::env::temp_dir().join(format!("atlas-rom-test-{}", std::process::id()));
        std::fs::create_dir_all(&root).unwrap();
        let mut bytes = vec![0u8; 0x200];
        bytes[0xAC..0xB0].copy_from_slice(b"BPRE");
        let rom = root.join("test.gba");
        std::fs::write(&rom, &bytes).unwrap();
        assert_eq!(check_rom(&rom, "FireRed").unwrap(), "gba");
        assert!(check_rom(&rom, "Emerald").unwrap_err().contains("not Emerald"));
        assert!(check_rom(&rom, "Platinum").unwrap_err().contains("can’t play"));
        assert!(check_rom(&rom, "Red").is_err());
        assert_eq!(check_rom(&rom, "FireRed / LeafGreen").unwrap(), "gba");
        assert!(check_rom(&rom, "Ruby / Sapphire").is_err());
        std::fs::remove_dir_all(root).unwrap();
    }
}
