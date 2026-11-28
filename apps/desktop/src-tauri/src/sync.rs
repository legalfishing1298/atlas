//! Carries out what the host decides (docs/SYNC.md): list, ask, then upload or download.

use crate::{
    sync_auth,
    sync_drive::{Drive, Snapshot},
    Backend,
};
use serde_json::{json, Value};
use std::{future::Future, path::Path};
use tokio::sync::Mutex;

const KEPT_VERSIONS: usize = 5;
/// One sync, sign-in or disconnect at a time.
static BUSY: Mutex<()> = Mutex::const_new(());

pub(crate) trait Host {
    fn ask(&self, method: &str, payload: Value) -> impl Future<Output = Result<Value, String>> + Send;
}

impl Host for Backend {
    async fn ask(&self, method: &str, payload: Value) -> Result<Value, String> {
        crate::call(self, method, payload).await
    }
}

fn text(value: &Value) -> Result<String, String> {
    value.as_str().map(str::to_owned).ok_or_else(|| "Atlas service returned an invalid sync reply".into())
}

/// One round. Returns `{"result": "upToDate" | "uploaded" | "downloaded" | "conflict", ...}`.
pub(crate) async fn run(
    host: &impl Host,
    drive: &Drive,
    work: &Path,
    claim: bool,
    resolve: Option<String>,
) -> Result<Value, String> {
    std::fs::create_dir_all(work).map_err(|e| format!("Could not prepare sync: {e}"))?;
    let versions = drive.list().await?;
    let mut ask = json!({"snapshots": versions, "claim": claim});
    if let Some(choice) = &resolve {
        ask["resolve"] = json!(choice);
    }
    let plan = host.ask("sync_plan", ask).await?;
    match plan["action"].as_str() {
        Some("upToDate") => Ok(json!({"result": "upToDate"})),
        Some("conflict") => Ok(json!({"result": "conflict", "reason": plan["reason"], "versions": plan["heads"]})),
        Some("upload") => {
            upload(host, drive, work, &plan).await?;
            Ok(json!({"result": "uploaded"}))
        }
        Some("download") => {
            let target: Snapshot = serde_json::from_value(plan["target"].clone()).map_err(|e| e.to_string())?;
            let incoming = work.join("incoming.atlas.zip");
            std::fs::write(&incoming, drive.download(&target.id).await?).map_err(|e| format!("Could not keep the download: {e}"))?;
            let applied = host
                .ask(
                    "sync_apply",
                    json!({"path": incoming, "snapshot": target, "expectedContent": plan["content"], "conflict": resolve.is_some()}),
                )
                .await;
            let _ = std::fs::remove_file(&incoming);
            applied?;
            // The user chose between two uploads: record the choice so other devices follow it.
            if plan["parents"].as_array().is_some_and(|p| p.len() > 1) {
                upload(host, drive, work, &plan).await?;
            }
            Ok(json!({"result": "downloaded"}))
        }
        _ => Err("Atlas service returned an unknown sync step".into()),
    }
}

async fn upload(host: &impl Host, drive: &Drive, work: &Path, plan: &Value) -> Result<(), String> {
    let outgoing = work.join("outgoing.atlas.zip");
    let exported = host.ask("sync_export", json!({"path": outgoing})).await?;
    let bytes = std::fs::read(&outgoing).map_err(|e| format!("Could not read the collection: {e}"));
    let _ = std::fs::remove_file(&outgoing);
    let strings = |value: &Value| -> Vec<String> {
        value.as_array().into_iter().flatten().filter_map(|v| v.as_str().map(str::to_owned)).collect()
    };
    let writer_name = text(&plan["writerName"])?;
    let wanted = Snapshot {
        id: String::new(),
        parents: strings(&plan["parents"]),
        content: text(&exported["content"])?,
        writer: text(&plan["writer"])?,
        writer_name: writer_name.clone(),
        created_at: String::new(),
        kept: false,
        collection: text(&plan["collection"])?,
    };
    let seconds = std::time::SystemTime::now()
        .duration_since(std::time::UNIX_EPOCH)
        .map_or(0, |d| d.as_secs());
    let stored = drive
        .upload(&format!("Atlas collection {seconds} ({writer_name}).atlas.zip"), bytes?, wanted)
        .await?;
    for aside in strings(&plan["keep"]) {
        drive.keep(&aside).await?;
    }
    host.ask("sync_uploaded", json!({"snapshot": stored})).await?;
    // Tidying old versions can wait for next time; the sync itself has succeeded.
    let _ = prune(drive).await;
    Ok(())
}

/// Keeps the newest versions and everything set aside in a conflict.
async fn prune(drive: &Drive) -> Result<(), String> {
    let mut versions: Vec<_> = drive.list().await?.into_iter().filter(|v| !v.kept).collect();
    // Drive's RFC 3339 times in UTC sort as text.
    versions.sort_by(|a, b| b.created_at.cmp(&a.created_at));
    let referenced: std::collections::HashSet<String> = versions.iter().flat_map(|v| v.parents.clone()).collect();
    for old in versions.iter().skip(KEPT_VERSIONS).filter(|v| referenced.contains(&v.id)) {
        drive.trash(&old.id).await?;
    }
    Ok(())
}

async fn overview(backend: &Backend) -> Result<Value, String> {
    let mut status = backend.ask("sync_status", json!({})).await?;
    let built_in = sync_auth::built_in_client().is_some();
    status["builtInClient"] = json!(built_in);
    // A missing credential store is reported rather than hiding the rest.
    match (sync_auth::stored_client().await, sync_auth::signed_in().await) {
        (Ok(client), Ok(signed_in)) => {
            status["clientChosen"] = json!(built_in || client.is_some());
            status["signedIn"] = json!(signed_in);
        }
        (Err(error), _) | (_, Err(error)) => {
            status["clientChosen"] = json!(false);
            status["signedIn"] = json!(false);
            status["problem"] = json!(error);
        }
    }
    Ok(status)
}

fn open_browser(url: &str) -> Result<(), String> {
    // explorer.exe mangles addresses holding "&"; rundll32 passes them through.
    let (program, first): (&str, &[&str]) = if cfg!(target_os = "macos") {
        ("open", &[])
    } else if cfg!(windows) {
        ("rundll32", &["url.dll,FileProtocolHandler"])
    } else {
        ("xdg-open", &[])
    };
    std::process::Command::new(program)
        .args(first)
        .arg(url)
        .spawn()
        .map(|_| ())
        .map_err(|e| format!("Could not open the browser: {e}"))
}

#[tauri::command]
pub(crate) async fn sync_overview(backend: tauri::State<'_, Backend>) -> Result<Value, String> {
    overview(&backend).await
}

/// The system dialog names the file; the interface never sees its path or contents.
#[tauri::command]
pub(crate) async fn sync_choose_client(backend: tauri::State<'_, Backend>) -> Result<Value, String> {
    let _busy = BUSY.try_lock().map_err(|_| "Sync is busy.")?;
    if let Some(file) = rfd::AsyncFileDialog::new()
        .set_title("Choose your Google OAuth client file")
        .add_filter("JSON", &["json"])
        .pick_file()
        .await
    {
        let bytes = file.read().await;
        if bytes.len() > 16_384 {
            return Err("That file is too large to be an OAuth client file.".into());
        }
        let client = sync_auth::parse_client(&bytes)?;
        sync_auth::sign_out().await?;
        sync_auth::store_client(&client).await?;
    }
    overview(&backend).await
}

#[tauri::command]
pub(crate) async fn sync_connect(backend: tauri::State<'_, Backend>, device_name: String) -> Result<Value, String> {
    let _busy = BUSY.try_lock().map_err(|_| "Sync is busy.")?;
    sync_auth::sign_in(open_browser).await?;
    backend.ask("sync_enable", json!({"deviceName": device_name})).await?;
    overview(&backend).await
}

#[tauri::command]
pub(crate) async fn sync_disconnect(backend: tauri::State<'_, Backend>) -> Result<Value, String> {
    let _busy = BUSY.try_lock().map_err(|_| "Sync is busy.")?;
    sync_auth::sign_out().await?;
    backend.ask("sync_disable", json!({})).await?;
    overview(&backend).await
}

#[tauri::command]
pub(crate) async fn sync_now(
    backend: tauri::State<'_, Backend>,
    claim: bool,
    resolve: Option<String>,
) -> Result<Value, String> {
    let _busy = BUSY.try_lock().map_err(|_| "Sync is already running.")?;
    // Held so that no game can start while the collection may be replaced.
    let _no_game = backend.playing.try_lock().map_err(|_| "A game is running. Sync waits until it closes.")?;
    let drive = Drive::new(sync_auth::access_token().await?)?;
    let mut outcome = run(&*backend, &drive, &backend.directory.join("sync-transfer"), claim, resolve).await?;
    outcome["status"] = overview(&backend).await?;
    Ok(outcome)
}

#[cfg(test)]
mod tests;
