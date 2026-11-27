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
use tauri::Manager;
use tokio::{io::AsyncWriteExt, process::Command, sync::Mutex};

struct Backend {
    directory: PathBuf,
    executable: PathBuf,
    gate: Mutex<()>,
    pending: Mutex<Option<PendingImport>>,
    next_token: AtomicU64,
}
struct PendingImport {
    token: String,
    path: PathBuf,
    filename: String,
    bytes: Vec<u8>,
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
    "create_box",
    "rename_box",
    "delete_box",
    "preferences",
    "audit",
    "save_detail",
    "compare_save_backup",
    "preview_deposit",
    "deposit_pokemon",
    "preview_withdraw",
    "withdraw_pokemon",
    "move_pokemon",
    "set_pokemon_flags",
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
    use std::io::Read;
    fn read_once(path: &Path) -> Result<Vec<u8>, String> {
        let mut file =
            std::fs::File::open(path).map_err(|e| format!("Cannot read the selected save: {e}"))?;
        let before = file.metadata().map_err(|e| e.to_string())?;
        if !before.is_file() {
            return Err("Choose one regular native save file".into());
        }
        if before.len() > 16_777_216 {
            return Err("Save exceeds 16 MiB limit".into());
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
        token,
        path,
        filename,
        bytes,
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
        .filter(|p| p.token == token)
        .ok_or("This import review expired. Choose the save again.")?;
    let path = prepared.path.clone();
    let current = tauri::async_runtime::spawn_blocking(move || read_stable(&path))
        .await
        .map_err(|e| e.to_string())??;
    unchanged(&prepared.bytes, &current)?;
    let state = call(&backend, "import_save", json!({"name":name,"filename":prepared.filename,"bytes":base64::engine::general_purpose::STANDARD.encode(&prepared.bytes)})).await?;
    *pending = None;
    Ok(state)
}
#[tauri::command]
async fn export_collection_backup(backend: tauri::State<'_, Backend>) -> Result<Option<Value>, String> {
    let chosen = rfd::AsyncFileDialog::new()
        .set_title("Export a verified Atlas collection backup")
        .add_filter("Atlas Collection Backup", &["atlas"])
        .set_file_name("Atlas Collection Backup.atlas")
        .save_file()
        .await;
    let Some(file) = chosen else { return Ok(None); };
    let mut path = file.path().to_path_buf();
    if path.extension().is_none() { path.set_extension("atlas"); }
    let result = call(&backend, "export_collection", json!({"path":path})).await?;
    Ok(Some(result))
}
fn sprite_config_path(directory: &Path) -> PathBuf {
    directory.join("device-config").join("sprite-pack.json")
}
fn model_config_path(directory: &Path) -> PathBuf {
    directory.join("device-config").join("model-pack.json")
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
fn load_sprite_root(directory: &Path) -> Option<PathBuf> {
    let bytes = std::fs::read(sprite_config_path(directory)).ok()?;
    let stored: String = serde_json::from_slice(&bytes).ok()?;
    let root = PathBuf::from(stored);
    (root.join("1.png").is_file()).then_some(root)
}
fn locate_model_root(selected: &Path) -> Option<PathBuf> {
    let candidates = [
        selected.to_path_buf(),
        selected.join("models").join("opt"),
        selected.join("models"),
    ];
    candidates.into_iter().find(|root| {
        root.join("regular").join("1.glb").is_file()
            || root.join("1.glb").is_file()
            || (root.join("manifest.json").is_file() && root.join("MEOWTH.glb").is_file())
    })
}
fn load_model_roots(directory: &Path) -> Vec<PathBuf> {
    let Ok(bytes) = std::fs::read(model_config_path(directory)) else { return Vec::new(); };
    let stored = serde_json::from_slice::<Vec<String>>(&bytes)
        .or_else(|_| serde_json::from_slice::<String>(&bytes).map(|path| vec![path]))
        .unwrap_or_default();
    stored.into_iter().map(PathBuf::from).filter(|root| {
        root.join("regular").is_dir() || root.is_dir()
    }).collect()
}
fn sprite_status(directory: &Path) -> SpritePackStatus {
    let root = load_sprite_root(directory);
    SpritePackStatus {
        configured: root.is_some(),
        name: root.and_then(|path| path.parent().and_then(Path::file_name).map(|name| name.to_string_lossy().into_owned())),
    }
}
fn model_status(directory: &Path) -> SpritePackStatus {
    let roots = load_model_roots(directory);
    SpritePackStatus {
        configured: !roots.is_empty(),
        name: match roots.len() {
            0 => None,
            1 => roots[0].file_name().map(|name| name.to_string_lossy().into_owned()),
            count => Some(format!("{count} layered local packs")),
        },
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
    let mut roots = load_model_roots(&backend.directory);
    roots.retain(|existing| existing != &root);
    roots.insert(0, root);
    let stored: Vec<String> = roots.iter().map(|path| path.to_string_lossy().into_owned()).collect();
    let encoded = serde_json::to_vec(&stored).map_err(|e| e.to_string())?;
    std::fs::write(config, encoded).map_err(|e| format!("Sprite pack setting could not be stored: {e}"))?;
    Ok(Some(sprite_status(&backend.directory)))
}
#[tauri::command]
fn sprite_pack_status(backend: tauri::State<'_, Backend>) -> SpritePackStatus {
    sprite_status(&backend.directory)
}
#[tauri::command]
async fn configure_model_pack(backend: tauri::State<'_, Backend>) -> Result<Option<SpritePackStatus>, String> {
    let selected = rfd::AsyncFileDialog::new()
        .set_title("Choose a local Pokémon GLB model pack")
        .pick_folder()
        .await;
    let Some(selected) = selected else { return Ok(None); };
    let root = locate_model_root(selected.path()).ok_or(
        "No supported model layout was found. Choose a folder containing models/opt/regular/1.glb, regular/1.glb, or 1.glb.",
    )?;
    let root = root.canonicalize().map_err(|e| format!("Model pack could not be opened: {e}"))?;
    let config = model_config_path(&backend.directory);
    if let Some(parent) = config.parent() {
        std::fs::create_dir_all(parent).map_err(|e| format!("Model pack setting could not be stored: {e}"))?;
    }
    let encoded = serde_json::to_vec(&root.to_string_lossy()).map_err(|e| e.to_string())?;
    std::fs::write(config, encoded).map_err(|e| format!("Model pack setting could not be stored: {e}"))?;
    Ok(Some(model_status(&backend.directory)))
}
#[tauri::command]
fn model_pack_status(backend: tauri::State<'_, Backend>) -> SpritePackStatus {
    model_status(&backend.directory)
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
#[tauri::command]
async fn pokemon_sprite(
    backend: tauri::State<'_, Backend>, species: u16, form: u8, shiny: bool, gender: u8,
) -> Result<Option<VisualAsset>, String> {
    let directory = backend.directory.clone();
    tauri::async_runtime::spawn_blocking(move || read_sprite(&directory, species, form, shiny, gender))
        .await.map_err(|e| e.to_string())?
}
#[cfg(test)]
fn glb_animation_count(bytes: &[u8]) -> usize {
    if bytes.len() < 20 || &bytes[..4] != b"glTF" || &bytes[16..20] != b"JSON" { return 0; }
    let length = u32::from_le_bytes(bytes[12..16].try_into().unwrap()) as usize;
    if 20usize.checked_add(length).is_none_or(|end| end > bytes.len()) { return 0; }
    let json = &bytes[20..20 + length];
    serde_json::from_slice::<Value>(json).ok()
        .and_then(|value| value.get("animations").and_then(Value::as_array).map(Vec::len))
        .unwrap_or(0)
}
fn glb_animation_quality(bytes: &[u8]) -> u8 {
    if bytes.len() < 20 || &bytes[..4] != b"glTF" || &bytes[16..20] != b"JSON" { return 0; }
    let length = u32::from_le_bytes(bytes[12..16].try_into().unwrap()) as usize;
    if 20usize.checked_add(length).is_none_or(|end| end > bytes.len()) { return 0; }
    let Ok(value) = serde_json::from_slice::<Value>(&bytes[20..20 + length]) else { return 0; };
    let Some(animations) = value.get("animations").and_then(Value::as_array) else { return 0; };
    if animations.is_empty() { return 0; }
    let explicit_idle = animations.iter().filter_map(|animation| animation.get("name").and_then(Value::as_str))
        .any(|name| { let name = name.to_ascii_lowercase(); name.contains("idle") || name.contains("wait") });
    if explicit_idle { 2 } else { 1 }
}
fn model_name(species_name: &str) -> String {
    let mut result = String::new();
    for character in species_name.chars() {
        match character {
            '♀' => result.push_str("_F"),
            '♂' => result.push_str("_M"),
            value if value.is_ascii_alphanumeric() => result.push(value.to_ascii_uppercase()),
            ' ' | '-' => { if !result.ends_with('_') { result.push('_'); } }
            _ => {}
        }
    }
    result.trim_matches('_').to_owned()
}
fn model_candidates(root: &Path, species: u16, species_name: &str, form: u8, shiny: bool, gender: u8) -> Vec<PathBuf> {
    let category = if shiny { "shiny" } else { "regular" };
    let category_root = if root.join("regular").is_dir() {
        root.join(category)
    } else if shiny {
        root.parent().unwrap_or(root).join("shiny")
    } else {
        root.to_path_buf()
    };
    let mut candidates = Vec::new();
    if form != 0 {
        candidates.push(category_root.join(format!("{species}-{form}.glb")));
        candidates.push(category_root.join(format!("{species}_{form}.glb")));
        candidates.push(category_root.join(format!("{species}-form-{form}.glb")));
    } else {
        if gender == 1 { candidates.push(category_root.join(format!("{species}-F.glb"))); }
        if gender == 0 { candidates.push(category_root.join(format!("{species}-M.glb"))); }
        candidates.push(category_root.join(format!("{species}.glb")));
        if !shiny {
            let name = model_name(species_name);
            if !name.is_empty() { candidates.push(root.join(format!("{name}.glb"))); }
        }
    }
    candidates
}
fn read_model(directory: &Path, species: u16, species_name: &str, form: u8, shiny: bool, gender: u8) -> Result<Option<VisualAsset>, String> {
    if species == 0 || species > 2000 { return Ok(None); }
    let mut best_fallback: Option<(u8, VisualAsset)> = None;
    for root in load_model_roots(directory) {
        let Some(path) = model_candidates(&root, species, species_name, form, shiny, gender).into_iter().find(|path| path.is_file()) else { continue; };
        let metadata = std::fs::metadata(&path).map_err(|e| format!("Model could not be inspected: {e}"))?;
        if metadata.len() > 32 * 1024 * 1024 { return Err("Model must be a GLB no larger than 32 MiB.".into()); }
        let bytes = std::fs::read(path).map_err(|e| format!("Model could not be read: {e}"))?;
        if bytes.len() < 12 || &bytes[..4] != b"glTF" { return Err("Model must be a valid binary GLB file.".into()); }
        let asset = VisualAsset { source: format!("data:model/gltf-binary;base64,{}", base64::engine::general_purpose::STANDARD.encode(&bytes)), exact: true };
        let quality = glb_animation_quality(&bytes);
        if quality == 2 { return Ok(Some(asset)); }
        if best_fallback.as_ref().is_none_or(|(best, _)| quality > *best) {
            best_fallback = Some((quality, asset));
        }
    }
    Ok(best_fallback.map(|(_, asset)| asset))
}
#[tauri::command]
async fn pokemon_model(
    backend: tauri::State<'_, Backend>, species: u16, species_name: String, form: u8, shiny: bool, gender: u8,
) -> Result<Option<VisualAsset>, String> {
    let directory = backend.directory.clone();
    tauri::async_runtime::spawn_blocking(move || read_model(&directory, species, &species_name, form, shiny, gender))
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
            app.manage(Backend {
                directory,
                executable,
                gate: Mutex::new(()),
                pending: Mutex::new(None),
                next_token: AtomicU64::new(1),
            });
            Ok(())
        })
        .invoke_handler(tauri::generate_handler![
            atlas_request,
            prepare_save_import,
            confirm_save_import,
            cancel_save_import,
            export_collection_backup,
            configure_sprite_pack,
            sprite_pack_status,
            pokemon_sprite,
            configure_model_pack,
            model_pack_status,
            pokemon_model
        ])
        .run(tauri::generate_context!())
        .expect("Atlas desktop failed to start");
}
#[cfg(test)]
mod tests {
    use super::*;
    fn test_glb(animated: bool) -> Vec<u8> {
        test_glb_named(animated.then_some("Idle"))
    }
    fn test_glb_named(animation: Option<&str>) -> Vec<u8> {
        let mut json = if let Some(name) = animation {
            format!(r#"{{"asset":{{"version":"2.0"}},"animations":[{{"name":"{name}"}}]}}"#).into_bytes()
        } else { br#"{"asset":{"version":"2.0"}}"#.to_vec() };
        while json.len() % 4 != 0 { json.push(b' '); }
        let total = 20 + json.len();
        let mut bytes = Vec::with_capacity(total);
        bytes.extend_from_slice(b"glTF");
        bytes.extend_from_slice(&2u32.to_le_bytes());
        bytes.extend_from_slice(&(total as u32).to_le_bytes());
        bytes.extend_from_slice(&(json.len() as u32).to_le_bytes());
        bytes.extend_from_slice(b"JSON");
        bytes.extend_from_slice(&json);
        bytes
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
            "export_collection",
            "generate_pokemon",
        ] {
            assert!(!allowed_method(forbidden));
        }
        assert!(allowed_method("state"));
        assert!(allowed_method("audit"));
        assert!(allowed_method("deposit_pokemon"));
        assert!(allowed_method("preview_deposit"));
        assert!(allowed_method("preview_withdraw"));
        assert!(allowed_method("withdraw_pokemon"));
        assert!(allowed_method("move_pokemon"));
        assert!(allowed_method("set_pokemon_flags"));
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
    #[test]
    fn model_lookup_is_bounded_and_requires_mapped_forms() {
        let root = std::env::temp_dir().join(format!("atlas-model-test-{}", std::process::id()));
        let models = root.join("pack").join("models").join("opt");
        std::fs::create_dir_all(models.join("regular")).unwrap();
        std::fs::create_dir_all(models.join("shiny")).unwrap();
        let glb = [b'g', b'l', b'T', b'F', 2, 0, 0, 0, 12, 0, 0, 0];
        std::fs::write(models.join("regular").join("1.glb"), glb).unwrap();
        std::fs::write(models.join("shiny").join("1.glb"), glb).unwrap();
        let found = locate_model_root(&root.join("pack")).unwrap();
        assert_eq!(found, models);
        std::fs::create_dir_all(root.join("data").join("device-config")).unwrap();
        std::fs::write(model_config_path(&root.join("data")), serde_json::to_vec(&found.to_string_lossy()).unwrap()).unwrap();
        assert!(read_model(&root.join("data"), 1, "Bulbasaur", 0, false, 0).unwrap().is_some());
        assert!(read_model(&root.join("data"), 1, "Bulbasaur", 0, true, 0).unwrap().is_some());
        assert!(read_model(&root.join("data"), 1, "Bulbasaur", 1, false, 0).unwrap().is_none());
        std::fs::remove_dir_all(root).unwrap();
    }
    #[test]
    fn layered_model_lookup_prefers_an_exact_animated_glb() {
        let root = std::env::temp_dir().join(format!("atlas-layered-model-test-{}", std::process::id()));
        let static_pack = root.join("static");
        let animated_pack = root.join("animated");
        std::fs::create_dir_all(static_pack.join("regular")).unwrap();
        std::fs::create_dir_all(animated_pack.join("regular")).unwrap();
        std::fs::write(static_pack.join("regular").join("52.glb"), test_glb(false)).unwrap();
        let animated = test_glb(true);
        std::fs::write(animated_pack.join("regular").join("52.glb"), &animated).unwrap();
        let data = root.join("data");
        std::fs::create_dir_all(data.join("device-config")).unwrap();
        let paths = vec![static_pack.to_string_lossy().into_owned(), animated_pack.to_string_lossy().into_owned()];
        std::fs::write(model_config_path(&data), serde_json::to_vec(&paths).unwrap()).unwrap();
        let found = read_model(&data, 52, "Meowth", 0, false, 0).unwrap().unwrap();
        let encoded = found.source.strip_prefix("data:model/gltf-binary;base64,").unwrap();
        let selected = base64::engine::general_purpose::STANDARD.decode(encoded).unwrap();
        assert_eq!(glb_animation_count(&selected), 1);
        assert_eq!(selected, animated);
        std::fs::remove_dir_all(root).unwrap();
    }
    #[test]
    fn explicit_idle_clips_rank_above_generic_animation_clips() {
        assert_eq!(glb_animation_quality(&test_glb(false)), 0);
        assert_eq!(glb_animation_quality(&test_glb_named(Some("ArmatureAction"))), 1);
        assert_eq!(glb_animation_quality(&test_glb_named(Some("DefaultWait_loop"))), 2);
    }
    #[test]
    fn model_names_are_bounded_to_safe_pack_filenames() {
        assert_eq!(model_name("Mr. Mime"), "MR_MIME");
        assert_eq!(model_name("Farfetch'd"), "FARFETCHD");
        assert_eq!(model_name("Nidoran♀"), "NIDORAN_F");
        assert_eq!(model_name("../Meowth"), "MEOWTH");
    }
}
