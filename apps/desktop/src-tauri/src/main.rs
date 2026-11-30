#![cfg_attr(not(debug_assertions), windows_subsystem = "windows")]
use base64::Engine;
use serde::Serialize;
use serde_json::{json, Value};
use std::{
    path::{Path, PathBuf},
    process::Stdio,
    sync::atomic::{AtomicU64, Ordering},
    time::Duration,
};
mod launcher;
mod dolphin;
mod azahar;
mod eden;
mod new_games;
mod pokesprite;
mod game_library;
mod setup;
mod emulator_install;
use tauri::Manager;
use tokio::{io::AsyncWriteExt, process::Command, sync::Mutex};

/// Artwork shipped with this private build (`art/`), used when the user has none of their own.
static BUNDLED_ART: std::sync::OnceLock<PathBuf> = std::sync::OnceLock::new();

struct Backend {
    directory: PathBuf,
    executable: PathBuf,
    gate: Mutex<()>,
    pending: Mutex<Option<PendingImport>>,
    next_token: AtomicU64,
    /// Held while a game runs: one at a time.
    playing: Mutex<()>,
    /// Files the last setup scan found; the page refers to them by id only.
    scan: Mutex<Vec<setup::Found>>,
}
struct PendingImport {
    /// Set when the file replaces an existing managed save: its id and the reviewed hash.
    update: Option<(String, String)>,
    token: String,
    path: PathBuf,
    filename: String,
    bytes: Vec<u8>,
    /// A new playthrough's game file, linked to the save once it is imported.
    rom: Option<PathBuf>,
}
#[derive(Serialize)]
#[serde(rename_all = "camelCase")]
struct SpritePackStatus {
    configured: bool,
    name: Option<String>,
}
#[derive(Serialize)]
#[serde(rename_all = "camelCase")]
struct VisualAsset {
    source: String,
    exact: bool,
}
const METHODS: &[&str] = &[
    "state",
    // Atlas-only notes about a Pokémon; the host refuses moves of protected ones.
    "pokemon_notes",
    "set_pokemon_notes",
    // Read-only: one Pokémon wherever it is, with its observed journey.
    "pokemon_profile",
    // Read-only per-game evidence (Codex); informational, never enables actions.
    "compatibility",
    "read_save",
    "preview_batch",
    "apply_batch",
    "backups",
    // Restoring a backup: previewed by the host, refused if it would duplicate or drop a Pokémon, journaled.
    "preview_restore",
    "restore_backup",
    // Historical key-item events: fixed list, reviewed, backed up and journaled. No arbitrary flags or items.
    "events",
    "activate_event",
    "bank_detail",
    // Recoverable release: Bank to Released, back, or emptied for good. Each is journaled; none edits a Pokémon.
    "release_bank",
    "restore_released",
    "purge_released",
];
fn allowed_method(method: &str) -> bool {
    METHODS.contains(&method)
}

async fn call(backend: &Backend, method: &str, payload: Value) -> Result<Value, String> {
    let _guard = backend.gate.lock().await;
    let request = serde_json::to_vec(&json!({"version":1,"method":method,"payload":payload}))
        .map_err(|e| e.to_string())?;
    let mut child = Command::new(&backend.executable)
        .env("ATLAS_DATA_DIR", &backend.directory)
        .env(
            "ATLAS_ENVIRONMENT",
            if cfg!(debug_assertions) {
                "development"
            } else {
                "production"
            },
        )
        .env(
            "DOTNET_BUNDLE_EXTRACT_BASE_DIR",
            backend.directory.join("runtime"),
        )
        .stdin(Stdio::piped())
        .stdout(Stdio::piped())
        .stderr(Stdio::piped())
        .kill_on_drop(true)
        .spawn()
        .map_err(|e| format!("Atlas service could not start: {e}"))?;
    let mut stdin = child
        .stdin
        .take()
        .ok_or("Atlas service input unavailable")?;
    stdin.write_all(&request).await.map_err(|e| e.to_string())?;
    stdin.write_all(b"\n").await.map_err(|e| e.to_string())?;
    drop(stdin);
    let output = tokio::time::timeout(Duration::from_secs(45), child.wait_with_output())
        .await
        .map_err(|_| "Atlas service timed out. No native saves were written.")?
        .map_err(|e| e.to_string())?;
    let response: Value = serde_json::from_slice(&output.stdout)
        .map_err(|_| "Atlas service returned an invalid response")?;
    if response["version"] != 1 {
        return Err("Atlas service protocol mismatch".into());
    }
    if response["ok"] != true {
        return Err(response["error"]
            .as_str()
            .unwrap_or("Atlas service failed")
            .to_owned());
    }
    if !output.status.success() {
        return Err("Atlas service exited unexpectedly".into());
    }
    Ok(response["result"].clone())
}
#[tauri::command]
async fn atlas_request(
    backend: tauri::State<'_, Backend>,
    method: String,
    payload: Value,
) -> Result<Value, String> {
    if !allowed_method(&method) {
        return Err("Operation not permitted".into());
    }
    if payload.to_string().len() > 4096 {
        return Err("Request too large".into());
    }
    call(&backend, &method, payload).await
}
// Read the selected file twice to detect changes without writing or retaining an open handle.
fn read_stable(path: &Path) -> Result<Vec<u8>, String> {
    reject_rom_as_save(path)?;
    use std::io::Read;
    fn read_once(path: &Path) -> Result<Vec<u8>, String> {
        let mut file =
            std::fs::File::open(path).map_err(|e| format!("Cannot read the selected save: {e}"))?;
        let before = file.metadata().map_err(|e| e.to_string())?;
        if !before.is_file() {
            return Err("Choose one regular native save file".into());
        }
        if before.len() > 16_777_216 {
            return Err("This file exceeds the 16 MiB native-save limit. Add Game currently imports saved progress, not a game ROM. Choose the game's in-game save file.".into());
        }
        let mut bytes = Vec::new();
        (&mut file)
            .take(16_777_217)
            .read_to_end(&mut bytes)
            .map_err(|e| e.to_string())?;
        let after = file.metadata().map_err(|e| e.to_string())?;
        if bytes.len() > 16_777_216
            || before.len() != after.len()
            || before.modified().ok() != after.modified().ok()
        {
            return Err(
                "The save changed while being read. Close the game and choose it again.".into(),
            );
        }
        Ok(bytes)
    }
    let bytes = read_once(path)?;
    if bytes != read_once(path)? {
        return Err(
            "The save changed while being read. Close the game and choose it again.".into(),
        );
    }
    Ok(bytes)
}
fn reject_rom_as_save(path: &Path) -> Result<(), String> {
    if path.extension().and_then(|e| e.to_str()).is_some_and(|e|
        ["nds", "gba", "gb", "gbc", "3ds", "cci", "cxi", "cia", "iso", "gcm", "rvz", "wia", "gcz", "ciso", "tgc", "nsp", "xci"]
            .iter().any(|rom| e.eq_ignore_ascii_case(rom))) {
        return Err("You selected a game ROM or package. Add Game currently imports native saved progress. For Nintendo DS, select the in-game .sav file first, then choose the matching .nds ROM on the game page. Starting a new playthrough from a ROM alone is not implemented yet.".into());
    }
    Ok(())
}
fn unchanged(expected: &[u8], current: &[u8]) -> Result<(), String> {
    if expected != current {
        return Err("The save changed after review. Cancel and choose it again to review the latest version. Nothing was imported.".into());
    }
    Ok(())
}
fn reject_non_game_container(path: &Path) -> Result<(), String> {
    use std::io::Read;
    let mut file = std::fs::File::open(path).map_err(|e| format!("Cannot read the selected save: {e}"))?;
    let mut header = [0u8; 0x28];
    let read = file.read(&mut header).map_err(|e| format!("Cannot inspect the selected save: {e}"))?;
    if read >= 0x24 && &header[0x20..0x24] == b"NAX0" {
        let filename = path.file_name().and_then(|name| name.to_str()).unwrap_or_default();
        if filename == "8000000000000124" {
            return Err("This is Nintendo Switch NAX0 system metadata, not a Pokémon game save. 8000000000000124 is the NCM installed-content index. Export the Pokémon game's decrypted main save file with JKSV or Checkpoint, then import that main file. Atlas does not need or store console keys.".into());
        }
        return Err("This is an encrypted Nintendo Switch SD-card NAX0 container, not a directly importable Pokémon save. Export the game's decrypted main save file with JKSV or Checkpoint, then import that main file. Atlas does not need or store console keys.".into());
    }
    Ok(())
}
#[tauri::command]
async fn prepare_save_import(backend: tauri::State<'_, Backend>) -> Result<Option<Value>, String> {
    let mut pending = backend.pending.lock().await;
    *pending = None;
    let chosen = rfd::AsyncFileDialog::new()
        .set_title("Choose one native save — original stays untouched")
        .pick_file()
        .await;
    let Some(file) = chosen else {
        return Ok(None);
    };
    let path = file.path().to_path_buf();
    reject_non_game_container(&path)?;
    let read_path = path.clone();
    let bytes = tauri::async_runtime::spawn_blocking(move || read_stable(&read_path))
        .await
        .map_err(|e| e.to_string())??;
    let preview = call(
        &backend,
        "inspect_save",
        json!({"bytes":base64::engine::general_purpose::STANDARD.encode(&bytes)}),
    )
    .await?;
    let token = backend
        .next_token
        .fetch_add(1, Ordering::Relaxed)
        .to_string();
    let filename: String = file
        .file_name()
        .chars()
        .filter(|c| !c.is_control())
        .take(255)
        .collect();
    let result = json!({"token":token,"filename":filename,"review":preview["review"],"duplicate":preview["duplicate"]});
    *pending = Some(PendingImport {
        update: None,
        token,
        path,
        filename,
        bytes,
        rom: None,
    });
    Ok(Some(result))
}
#[tauri::command]
async fn cancel_save_import(
    backend: tauri::State<'_, Backend>,
    token: String,
) -> Result<(), String> {
    let mut pending = backend.pending.lock().await;
    if pending.as_ref().is_some_and(|p| p.token == token) {
        *pending = None;
    }
    Ok(())
}
#[tauri::command]
async fn confirm_save_import(
    backend: tauri::State<'_, Backend>,
    token: String,
    name: String,
) -> Result<Value, String> {
    if name.len() > 240 {
        return Err("Use a playthrough name of 1–60 characters.".into());
    }
    let mut pending = backend.pending.lock().await;
    let prepared = pending
        .as_ref()
        .filter(|p| p.token == token && p.update.is_none())
        .ok_or("This import review expired. Choose the save again.")?;
    let path = prepared.path.clone();
    let current = tauri::async_runtime::spawn_blocking(move || read_stable(&path))
        .await
        .map_err(|e| e.to_string())??;
    unchanged(&prepared.bytes, &current)?;
    let before = match prepared.rom { Some(_) => save_ids(&call(&backend, "state", json!({})).await?), None => vec![] };
    let state = call(&backend, "import_save", json!({"name":name,"filename":prepared.filename,"bytes":base64::engine::general_purpose::STANDARD.encode(&prepared.bytes)})).await?;
    // A new playthrough keeps playing from the game file it started from.
    if let Some(rom) = &prepared.rom {
        if let [added] = save_ids(&state).into_iter().filter(|id| !before.contains(id)).collect::<Vec<_>>().as_slice() {
            launcher::link(&backend.directory, added, rom)?;
            // The save is committed either way; a 3DS card that cannot be moved stays in the new-game folder.
            let _ = azahar::adopt(&prepared.path, &backend.directory, added);
            let _ = eden::adopt(&prepared.path, &backend.directory, added);
        }
        new_games::mark_added(&backend.directory, &prepared.path);
    }
    *pending = None;
    Ok(state)
}
fn save_ids(state: &Value) -> Vec<String> {
    state["saves"].as_array().map(|saves| saves.iter().filter_map(|s| s["id"].as_str().map(str::to_owned)).collect()).unwrap_or_default()
}
/// Reviews a save Atlas found itself (a new playthrough's first save) exactly like a chosen file.
pub(crate) async fn stage_import(backend: &Backend, path: PathBuf, filename: String, rom: Option<PathBuf>) -> Result<Value, String> {
    let mut pending = backend.pending.lock().await;
    *pending = None;
    let read_path = path.clone();
    let bytes = tauri::async_runtime::spawn_blocking(move || read_stable(&read_path)).await.map_err(|e| e.to_string())??;
    let preview = call(backend, "inspect_save", json!({"bytes":base64::engine::general_purpose::STANDARD.encode(&bytes)})).await?;
    let token = backend.next_token.fetch_add(1, Ordering::Relaxed).to_string();
    let result = json!({"token":token,"filename":filename,"review":preview["review"],"duplicate":preview["duplicate"]});
    *pending = Some(PendingImport { update: None, token, path, filename, bytes, rom });
    Ok(result)
}
/// Choose a played copy of a managed save and ask the host what replacing it would change.
#[tauri::command]
async fn prepare_save_update(
    backend: tauri::State<'_, Backend>,
    save_id: String,
) -> Result<Option<Value>, String> {
    let mut pending = backend.pending.lock().await;
    *pending = None;
    let Some(file) = rfd::AsyncFileDialog::new()
        .set_title("Choose the newer copy of this save")
        .pick_file()
        .await
    else {
        return Ok(None);
    };
    let path = file.path().to_path_buf();
    reject_non_game_container(&path)?;
    let read_path = path.clone();
    let bytes = tauri::async_runtime::spawn_blocking(move || read_stable(&read_path))
        .await
        .map_err(|e| e.to_string())??;
    let preview = call(
        &backend,
        "preview_update",
        json!({"saveId":save_id,"bytes":base64::engine::general_purpose::STANDARD.encode(&bytes)}),
    )
    .await?;
    let expected = preview["expectedHash"].as_str().ok_or("The update review was incomplete.")?.to_owned();
    let token = backend.next_token.fetch_add(1, Ordering::Relaxed).to_string();
    let filename: String = file.file_name().chars().filter(|c| !c.is_control()).take(255).collect();
    let result = json!({"token":token,"filename":filename,"missing":preview["missing"],"boxedBefore":preview["boxedBefore"],"boxedAfter":preview["boxedAfter"]});
    *pending = Some(PendingImport {
        update: Some((save_id, expected)),
        token,
        path,
        filename,
        bytes,
        rom: None,
    });
    Ok(Some(result))
}
#[tauri::command]
async fn confirm_save_update(
    backend: tauri::State<'_, Backend>,
    token: String,
) -> Result<Value, String> {
    let mut pending = backend.pending.lock().await;
    let prepared = pending
        .as_ref()
        .filter(|p| p.token == token)
        .ok_or("This update review expired. Choose the file again.")?;
    let (save_id, expected) = prepared.update.clone().ok_or("This update review expired. Choose the file again.")?;
    let path = prepared.path.clone();
    let current = tauri::async_runtime::spawn_blocking(move || read_stable(&path))
        .await
        .map_err(|e| e.to_string())??;
    unchanged(&prepared.bytes, &current)?;
    let state = call(&backend, "update_save", json!({"saveId":save_id,"expectedHash":expected,"bytes":base64::engine::general_purpose::STANDARD.encode(&prepared.bytes)})).await?;
    *pending = None;
    Ok(state)
}
/// The frontend names only a managed save; the destination comes from the system dialog.
#[tauri::command]
async fn export_save(
    backend: tauri::State<'_, Backend>,
    save_id: String,
    suggested_name: String,
) -> Result<Option<Value>, String> {
    let name: String = suggested_name
        .chars()
        .filter(|c| !c.is_control() && !matches!(c, '/' | '\\' | ':'))
        .take(120)
        .collect();
    let Some(file) = rfd::AsyncFileDialog::new()
        .set_title("Export a new save file")
        .set_file_name(name)
        .save_file()
        .await
    else {
        return Ok(None);
    };
    let path = file.path().to_str().ok_or("That folder name is not supported.")?.to_owned();
    call(&backend, "export_save", json!({"saveId":save_id,"path":path})).await.map(Some)
}
/// "240px-Let's_Go_Eevee_Icon.jpg" and "Let's Go, Eevee!" both reduce to "letsgoeevee".
fn icon_key(name: &str) -> String {
    let name = name.to_ascii_lowercase();
    let name = name.strip_prefix("240px-").unwrap_or(&name);
    let name = name.strip_suffix("_icon").unwrap_or(name);
    name.chars().filter(char::is_ascii_alphanumeric).collect()
}
/// A game icon the user installed in Atlas's own data. Atlas ships none.
fn read_game_icon(directory: &Path, game: &str) -> Option<String> {
    // A save that fits either of a pair is named for both; use the first with an icon.
    let wanted: Vec<String> = game.split('/').map(|g| icon_key(g.trim())).filter(|k| !k.is_empty()).collect();
    let files: Vec<PathBuf> = std::fs::read_dir(directory.join("game-icons")).ok()?.filter_map(|e| e.ok().map(|e| e.path())).collect();
    let path = wanted.iter().find_map(|key| {
        files.iter().find(|p| p.file_stem().and_then(|s| s.to_str()).is_some_and(|s| &icon_key(s) == key))
    })?;
    if std::fs::metadata(path).ok()?.len() > 1_048_576 {
        return None;
    }
    let bytes = std::fs::read(path).ok()?;
    let kind = if bytes.starts_with(&[0x89, b'P', b'N', b'G']) {
        "png"
    } else if bytes.starts_with(&[0xFF, 0xD8, 0xFF]) {
        "jpeg"
    } else {
        return None;
    };
    Some(format!("data:image/{kind};base64,{}", base64::engine::general_purpose::STANDARD.encode(bytes)))
}
#[tauri::command]
fn game_icon(backend: tauri::State<'_, Backend>, game: String) -> Option<String> {
    read_game_icon(&backend.directory, &game).or_else(|| BUNDLED_ART.get().and_then(|art| read_game_icon(art, &game)))
}
fn sprite_config_path(directory: &Path) -> PathBuf {
    directory.join("device-config").join("sprite-pack.json")
}
fn locate_pokemon_sprite_root(selected: &Path) -> Option<PathBuf> {
    let candidates = [
        selected.to_path_buf(),
        selected.join("pokemon"),
        selected.join("sprites").join("pokemon"),
        selected.join("sprites").join("pokemon").join("other").join("home"),
    ];
    candidates.into_iter().find(|root| root.join("1.png").is_file())
}
/// A folder the user chose, else a pack installed in Atlas's own data (never shipped with Atlas).
fn load_sprite_root(directory: &Path) -> Option<PathBuf> {
    chosen_sprite_root(directory)
        .or_else(|| locate_pokemon_sprite_root(&directory.join("sprites")))
        .or_else(|| BUNDLED_ART.get().and_then(|art| locate_pokemon_sprite_root(&art.join("sprites"))))
}
fn chosen_sprite_root(directory: &Path) -> Option<PathBuf> {
    let bytes = std::fs::read(sprite_config_path(directory)).ok()?;
    let stored: String = serde_json::from_slice(&bytes).ok()?;
    let root = PathBuf::from(stored);
    (root.join("1.png").is_file()).then_some(root)
}
fn sprite_status(directory: &Path) -> SpritePackStatus {
    let root = load_sprite_root(directory);
    SpritePackStatus {
        configured: root.is_some(),
        name: root.and_then(|path| path.parent().and_then(Path::file_name).map(|name| name.to_string_lossy().into_owned())),
    }
}
#[tauri::command]
async fn configure_sprite_pack(backend: tauri::State<'_, Backend>) -> Result<Option<SpritePackStatus>, String> {
    let selected = rfd::AsyncFileDialog::new()
        .set_title("Choose a local Pokémon sprite pack")
        .pick_folder()
        .await;
    let Some(selected) = selected else { return Ok(None); };
    let root = locate_pokemon_sprite_root(selected.path()).ok_or(
        "No supported sprite layout was found. Choose a PokeAPI-style folder containing sprites/pokemon/1.png (or choose the pokemon folder itself).",
    )?;
    let root = root.canonicalize().map_err(|e| format!("Sprite pack could not be opened: {e}"))?;
    let config = sprite_config_path(&backend.directory);
    if let Some(parent) = config.parent() {
        std::fs::create_dir_all(parent).map_err(|e| format!("Sprite pack setting could not be stored: {e}"))?;
    }
    // Written as a single path: the format load_sprite_root reads.
    let encoded = serde_json::to_vec(&root.to_string_lossy()).map_err(|e| e.to_string())?;
    std::fs::write(config, encoded).map_err(|e| format!("Sprite pack setting could not be stored: {e}"))?;
    Ok(Some(sprite_status(&backend.directory)))
}
#[tauri::command]
fn sprite_pack_status(backend: tauri::State<'_, Backend>) -> SpritePackStatus {
    sprite_status(&backend.directory)
}
fn read_sprite(directory: &Path, species: u16, form: u8, shiny: bool, gender: u8) -> Result<Option<VisualAsset>, String> {
    if species == 0 || species > 2000 { return Ok(None); }
    let Some(root) = load_sprite_root(directory) else { return Ok(None); };
    let category_root = if shiny { root.join("shiny") } else { root };
    let mut candidates: Vec<(PathBuf, bool)> = Vec::new();
    if form != 0 {
        for name in [format!("{species}-form-{form}.png"), format!("{species}-{form}.png"), format!("{species}_{form}.png")] {
            if gender == 1 { candidates.push((category_root.join("female").join(&name), true)); }
            candidates.push((category_root.join(name), true));
        }
    }
    // Packs only provide a female file when the species has a visible gender difference.
    // Prefer it when present; otherwise the shared base sprite is the exact appearance.
    if gender == 1 { candidates.push((category_root.join("female").join(format!("{species}.png")), form == 0)); }
    candidates.push((category_root.join(format!("{species}.png")), form == 0));
    let Some((path, exact)) = candidates.into_iter().find(|(path, _)| path.is_file()) else { return Ok(None); };
    let bytes = std::fs::read(path).map_err(|e| format!("Sprite could not be read: {e}"))?;
    if bytes.len() > 1_048_576 || !bytes.starts_with(&[0x89, b'P', b'N', b'G', 0x0D, 0x0A, 0x1A, 0x0A]) {
        return Err("Sprite must be a PNG no larger than 1 MiB.".into());
    }
    Ok(Some(VisualAsset { source: format!("data:image/png;base64,{}", base64::engine::general_purpose::STANDARD.encode(bytes)), exact }))
}
/// A mapped PokéSprite icon (box sprite, ribbon, mark, origin symbol, ball or item), or null when PokéSprite has none.
#[tauri::command]
async fn pokesprite_icon(kind: String, key: String) -> Result<Option<String>, String> {
    let Some(art) = BUNDLED_ART.get().cloned() else { return Ok(None); };
    tauri::async_runtime::spawn_blocking(move || pokesprite::read(&art, &kind, &key)).await.map_err(|e| e.to_string())
}
#[tauri::command]
async fn pokemon_sprite(
    backend: tauri::State<'_, Backend>, species: u16, form: u8, shiny: bool, gender: u8,
) -> Result<Option<VisualAsset>, String> {
    let directory = backend.directory.clone();
    tauri::async_runtime::spawn_blocking(move || read_sprite(&directory, species, form, shiny, gender))
        .await.map_err(|e| e.to_string())?
}
fn main() {
    tauri::Builder::default()
        .setup(|app| {
            let directory = if cfg!(debug_assertions) {
                std::env::var_os("ATLAS_DATA_DIR")
                    .map(PathBuf::from)
                    .unwrap_or(
                        PathBuf::from(env!("CARGO_MANIFEST_DIR"))
                            .join("../../../.local/development"),
                    )
            } else {
                app.path().app_data_dir()?.join("collections/default")
            };
            let executable_name = if cfg!(windows) {
                "Atlas.Sidecar.exe"
            } else {
                "Atlas.Sidecar"
            };
            let executable = if cfg!(debug_assertions) {
                PathBuf::from(env!("CARGO_MANIFEST_DIR"))
                    .join("sidecar")
                    .join(executable_name)
            } else {
                app.path()
                    .resource_dir()?
                    .join("sidecar")
                    .join(executable_name)
            };
            let art = if cfg!(debug_assertions) {
                PathBuf::from(env!("CARGO_MANIFEST_DIR")).join("../../../art")
            } else {
                app.path().resource_dir()?.join("art")
            };
            let _ = BUNDLED_ART.set(art);
            app.manage(Backend {
                playing: Mutex::new(()),
                scan: Mutex::new(Vec::new()),
                directory,
                executable,
                gate: Mutex::new(()),
                pending: Mutex::new(None),
                next_token: AtomicU64::new(1),
            });
            Ok(())
        })
        // Game files dropped on the window come straight from the system, never as paths from the page.
        .on_window_event(|window, event| {
            use tauri::{DragDropEvent, Emitter, WindowEvent};
            let WindowEvent::DragDrop(drop) = event else { return };
            match drop {
                DragDropEvent::Enter { .. } => { let _ = window.emit("atlas:drop-hover", true); }
                DragDropEvent::Leave => { let _ = window.emit("atlas:drop-hover", false); }
                DragDropEvent::Drop { paths, .. } => {
                    let _ = window.emit("atlas:drop-hover", false);
                    let (window, paths) = (window.clone(), paths.clone());
                    tauri::async_runtime::spawn(async move {
                        let backend = window.state::<Backend>();
                        let directory = backend.directory.clone();
                        let _guard = backend.gate.lock().await;
                        let result = tauri::async_runtime::spawn_blocking(move || game_library::register_paths(&directory, &paths)).await;
                        let (added, errors) = result.unwrap_or_else(|e| (vec![], vec![e.to_string()]));
                        let _ = window.emit("atlas:games-added", json!({"added": added, "errors": errors}));
                    });
                }
                _ => {}
            }
        })
        .invoke_handler(tauri::generate_handler![
            atlas_request,
            prepare_save_import,
            confirm_save_import,
            cancel_save_import,
            export_save,
            prepare_save_update,
            confirm_save_update,
            configure_sprite_pack,
            sprite_pack_status,
            pokemon_sprite,
            pokesprite_icon,
            game_icon,
            launcher::emulator_status,
            launcher::locate_emulator,
            launcher::games,
            game_library::add_game,
            game_library::game_library,
            launcher::choose_rom,
            launcher::play,
            launcher::play_new,
            new_games::new_game_saves,
            new_games::review_new_game_save,
            launcher::eden_status,
            launcher::import_eden_keys,
            launcher::import_eden_firmware,
            launcher::open_eden,
            launcher::finish_session,
            launcher::discard_session,
            setup::setup_status,
            setup::finish_setup,
            setup::open_download_page,
            setup::scan_folder,
            setup::add_scanned_games,
            setup::review_scanned_save,
            emulator_install::emulator_download_plan,
            emulator_install::download_emulator,
        ])
        .run(tauri::generate_context!())
        .expect("Atlas desktop failed to start");
}
#[cfg(test)]
mod tests {
    use super::*;
    #[test]
    fn game_icons_match_by_name_and_only_serve_images() {
        let root = std::env::temp_dir().join(format!("atlas-icon-test-{}", std::process::id()));
        let icons = root.join("game-icons");
        std::fs::create_dir_all(&icons).unwrap();
        std::fs::write(icons.join("240px-FireRed_Icon.jpg"), [0xFF, 0xD8, 0xFF, 0]).unwrap();
        std::fs::write(icons.join("Black_2_Icon.png"), [0x89, b'P', b'N', b'G']).unwrap();
        std::fs::write(icons.join("Black_Icon.png"), b"not an image").unwrap();
        assert!(read_game_icon(&root, "FireRed / LeafGreen").unwrap().starts_with("data:image/jpeg"));
        assert!(read_game_icon(&root, "Black 2").unwrap().starts_with("data:image/png"));
        assert!(read_game_icon(&root, "Black").is_none());
        assert!(read_game_icon(&root, "Emerald").is_none());
        assert!(read_game_icon(&root, "../secret").is_none());
        std::fs::remove_dir_all(root).unwrap();
    }
    #[test]
    fn bundled_emerald_icon_is_found() {
        let art = PathBuf::from(env!("CARGO_MANIFEST_DIR")).join("../../../art");
        assert!(read_game_icon(&art, "Emerald").unwrap().starts_with("data:image/jpeg"));
    }
    #[test]
    fn stale_source_is_rejected() {
        assert!(unchanged(b"original", b"changed").is_err());
        assert!(unchanged(b"original", b"original").is_ok());
    }
    #[test]
    fn stable_read_is_bounded_and_preserves_original() {
        let path = std::env::temp_dir().join(format!("atlas-read-test-{}", std::process::id()));
        std::fs::write(&path, b"test-only bytes").unwrap();
        assert_eq!(read_stable(&path).unwrap(), b"test-only bytes");
        assert_eq!(std::fs::read(&path).unwrap(), b"test-only bytes");
        std::fs::File::create(&path)
            .unwrap()
            .set_len(16_777_217)
            .unwrap();
        assert!(read_stable(&path).is_err());
        std::fs::remove_file(&path).unwrap();
        assert!(read_stable(&path).is_err());
    }
    #[test]
    fn rom_selection_explains_save_import_before_size_check() {
        // No ROM contents are needed or read to reject this mistaken selection.
        let error = read_stable(Path::new("selected-game.NDS")).unwrap_err();
        assert!(error.contains("game ROM"));
        assert!(error.contains(".sav"));
        assert!(!error.contains("16 MiB"));
        assert!(reject_rom_as_save(Path::new("main")).is_ok());
        assert!(reject_rom_as_save(Path::new("progress.sav")).is_ok());
    }
    #[test]
    fn switch_sd_nax0_is_identified_before_native_save_parsing() {
        let root = std::env::temp_dir().join(format!("atlas-nax0-test-{}", std::process::id()));
        std::fs::create_dir_all(&root).unwrap();
        let path = root.join("8000000000000124");
        let mut bytes = vec![0u8; 0x28];
        bytes[0x20..0x24].copy_from_slice(b"NAX0");
        std::fs::write(&path, bytes).unwrap();
        let error = reject_non_game_container(&path).unwrap_err();
        assert!(error.contains("NCM installed-content index"));
        assert!(error.contains("decrypted main save file"));
        std::fs::remove_dir_all(root).unwrap();
    }
    #[test]
    fn commands_are_narrowly_scoped() {
        for forbidden in [
            "import_save",
            "inspect_save",
            "transfer",
            "shell",
            "read_file",
            "write_file",
            "generate_pokemon",
            "export_save",
            "preview_update",
            "update_save",
            "session_start",
            "session_finish",
            "session_discard",
        ] {
            assert!(!allowed_method(forbidden));
        }
        assert!(allowed_method("state"));
        assert!(allowed_method("read_save"));
        assert!(allowed_method("backups"));
        assert!(allowed_method("preview_restore"));
        assert!(allowed_method("restore_backup"));
        assert!(allowed_method("events"));
        assert!(allowed_method("activate_event"));
        assert!(allowed_method("preview_batch"));
        assert!(allowed_method("apply_batch"));
        assert!(allowed_method("bank_detail"));
        assert!(allowed_method("release_bank"));
        assert!(allowed_method("restore_released"));
        assert!(allowed_method("purge_released"));
        assert!(allowed_method("pokemon_notes"));
        assert!(allowed_method("pokemon_profile"));
        assert!(allowed_method("set_pokemon_notes"));
        assert!(allowed_method("compatibility"));
    }
    #[test]
    fn sprite_lookup_marks_base_artwork_used_for_an_unmapped_form() {
        let root = std::env::temp_dir().join(format!("atlas-sprite-test-{}", std::process::id()));
        let pokemon = root.join("pack").join("sprites").join("pokemon");
        std::fs::create_dir_all(pokemon.join("shiny")).unwrap();
        let png = [0x89, b'P', b'N', b'G', 0x0D, 0x0A, 0x1A, 0x0A];
        std::fs::write(pokemon.join("1.png"), png).unwrap();
        std::fs::write(pokemon.join("shiny").join("1.png"), png).unwrap();
        let found = locate_pokemon_sprite_root(&root.join("pack")).unwrap();
        assert_eq!(found, pokemon);
        std::fs::create_dir_all(root.join("data").join("device-config")).unwrap();
        std::fs::write(sprite_config_path(&root.join("data")), serde_json::to_vec(&found.to_string_lossy()).unwrap()).unwrap();
        assert!(read_sprite(&root.join("data"), 1, 0, false, 0).unwrap().is_some());
        assert!(read_sprite(&root.join("data"), 1, 0, true, 0).unwrap().is_some());
        assert!(!read_sprite(&root.join("data"), 1, 1, false, 0).unwrap().unwrap().exact);
        assert!(read_sprite(&root.join("data"), 1, 0, false, 1).unwrap().is_some());
        std::fs::remove_dir_all(root).unwrap();
    }
}
