//! A new game's first save stays in `new-games/` until it is added. This lists the ones still
//! waiting and reopens their review. Nothing here adds, changes or removes a save.
use crate::{call, game_library, Backend};
use base64::Engine;
use serde_json::{json, Value};
use std::{
    fs,
    path::{Path, PathBuf},
};

/// Left in a new-game folder once its save has been added.
const ADDED: &str = "added";

/// Folder names are the game id's first twelve characters and the start time in milliseconds.
fn started(game_id: &str, name: &str) -> Option<u64> {
    let time = name.strip_prefix(game_id.get(..12)?)?.strip_prefix('-')?;
    if time.is_empty() || !time.bytes().all(|b| b.is_ascii_digit()) { return None; }
    time.parse().ok()
}

/// This game's folders that hold a save never added, newest first.
fn waiting(data: &Path, game_id: &str) -> Vec<(String, u64)> {
    let Ok(entries) = fs::read_dir(data.join("new-games")) else { return vec![] };
    let mut found: Vec<(String, u64)> = entries.flatten().filter_map(|entry| {
        let name = entry.file_name().into_string().ok()?;
        let time = started(game_id, &name)?;
        let save = entry.path().join("game.sav");
        let kept = fs::metadata(&save).is_ok_and(|m| m.is_file() && m.len() > 0);
        (kept && !entry.path().join(ADDED).exists()).then_some((name, time))
    }).collect();
    found.sort_by(|a, b| b.1.cmp(&a.1));
    found
}

/// Records that the save at `save` was added. Anything outside `new-games/` is left alone.
pub(crate) fn mark_added(data: &Path, save: &Path) {
    if let Some(folder) = save.parent().filter(|f| f.parent() == Some(data.join("new-games").as_path())) {
        // If this fails, the host still reports the file as already held and it is not offered.
        let _ = fs::write(folder.join(ADDED), b"");
    }
}

/// The name an export offers for a new game's save.
pub(crate) fn save_name(console: &str, game: &str) -> String {
    match console {
        // Dolphin reads .gci, and a game's name may hold a colon.
        "GameCube" => format!("{}.gci", game.split(':').next().unwrap_or(game)),
        // Names with a colon are not file names everywhere.
        "Nintendo Switch" => format!("{}.sav", game.replace(':', "")),
        _ => format!("{game}.sav"),
    }
}

/// Saves from this game's new playthroughs that Atlas does not hold yet.
#[tauri::command]
pub async fn new_game_saves(backend: tauri::State<'_, Backend>, game_id: String) -> Result<Vec<Value>, String> {
    let registered = game_library::find(&backend.directory, &game_id)?;
    let mut saves = vec![];
    for (folder, time) in waiting(&backend.directory, registered.id()) {
        let path = backend.directory.join("new-games").join(&folder).join("game.sav");
        let Ok(bytes) = crate::read_stable(&path) else { continue };
        let payload = json!({"bytes": base64::engine::general_purpose::STANDARD.encode(&bytes)});
        // A file the host cannot read as a save, or already holds, is not offered.
        let Ok(preview) = call(&backend, "inspect_save", payload).await else { continue };
        if preview["duplicate"] == false {
            saves.push(json!({"id": folder, "started": time, "trainer": preview["review"]["trainer"]}));
        }
    }
    Ok(saves)
}

/// Reopens the same review a new game's save got when the emulator closed.
#[tauri::command]
pub async fn review_new_game_save(backend: tauri::State<'_, Backend>, game_id: String, id: String) -> Result<Value, String> {
    let registered = game_library::find(&backend.directory, &game_id)?;
    // Not while a game runs: its new save may still be being written.
    let _running = backend.playing.try_lock().map_err(|_| "Quit the running game first.")?;
    // Only a folder found for this game can be named; the page never supplies a path.
    if !waiting(&backend.directory, registered.id()).iter().any(|(folder, _)| *folder == id) {
        return Err("That save is no longer waiting.".into());
    }
    let game = registered.pokemon_game().ok_or("Atlas doesn’t recognise this game yet.")?;
    let path: PathBuf = backend.directory.join("new-games").join(&id).join("game.sav");
    crate::stage_import(&backend, path, save_name(registered.console(), game), Some(registered.path().to_path_buf())).await
}

#[cfg(test)]
mod tests {
    use super::*;

    #[test]
    fn only_this_games_unadded_saves_are_waiting() {
        let data = std::env::temp_dir().join(format!("atlas-waiting-{}", std::process::id()));
        let _ = fs::remove_dir_all(&data);
        let id = "abcdef012345ffff";
        let make = |name: &str, bytes: &[u8]| {
            let folder = data.join("new-games").join(name);
            fs::create_dir_all(&folder).unwrap();
            fs::write(folder.join("game.sav"), bytes).unwrap();
            folder.join("game.sav")
        };
        assert!(waiting(&data, id).is_empty());
        let older = make("abcdef012345-100", b"stand-in");
        make("abcdef012345-200", b"stand-in");
        make("abcdef012345-300", b""); // nothing was saved
        make("abcdef012345-4x", b"stand-in");
        make("999999999999-500", b"stand-in"); // another game
        assert_eq!(waiting(&data, id), vec![("abcdef012345-200".into(), 200), ("abcdef012345-100".into(), 100)]);
        mark_added(&data, &older);
        assert_eq!(waiting(&data, id), vec![("abcdef012345-200".into(), 200)]);
        assert_eq!(fs::read(&older).unwrap(), b"stand-in");
        // A file chosen from elsewhere gets no marker beside it.
        let elsewhere = data.join("elsewhere");
        fs::create_dir_all(&elsewhere).unwrap();
        mark_added(&data, &elsewhere.join("game.sav"));
        assert!(!elsewhere.join(ADDED).exists());
        fs::remove_dir_all(data).unwrap();
    }

    #[test]
    fn export_names_suit_each_console() {
        assert_eq!(save_name("Game Boy Advance", "FireRed"), "FireRed.sav");
        assert_eq!(save_name("GameCube", "XD: Gale of Darkness"), "XD.gci");
        assert_eq!(save_name("Nintendo Switch", "Let's Go: Pikachu"), "Let's Go Pikachu.sav");
    }
}
