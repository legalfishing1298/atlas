//! The real host process and the real request code against a stand-in for Drive on 127.0.0.1.
//! Generated fixtures only. This is not evidence that Google behaves the same way.

use super::*;
use base64::Engine;
use sha2::{Digest, Sha256};
use std::{
    path::PathBuf,
    process::{Command, Stdio},
    sync::{Arc, Mutex as StdMutex},
};
use tokio::{
    io::{AsyncReadExt, AsyncWriteExt},
    net::TcpListener,
};

// ---------- stand-in Drive ----------

#[derive(Clone, Default)]
struct File {
    id: String,
    properties: serde_json::Map<String, Value>,
    bytes: Vec<u8>,
    folder: bool,
    trashed: bool,
    created: String,
}

#[derive(Default)]
struct Store {
    files: Vec<File>,
    pending: Vec<serde_json::Map<String, Value>>,
    next: u32,
    requests_without_token: u32,
}

impl Store {
    fn add(&mut self, mut file: File) -> Value {
        self.next += 1;
        file.id = format!("file-{}", self.next);
        file.created = format!("2026-01-01T00:{:02}:{:02}Z", self.next / 60, self.next % 60);
        let sha: String = Sha256::digest(&file.bytes).iter().map(|b| format!("{b:02x}")).collect();
        let reply = json!({"id": file.id, "createdTime": file.created, "size": file.bytes.len().to_string(), "sha256Checksum": sha});
        self.files.push(file);
        reply
    }
}

async fn serve(store: Arc<StdMutex<Store>>) -> (String, String) {
    let listener = TcpListener::bind("127.0.0.1:0").await.unwrap();
    let base = format!("http://{}", listener.local_addr().unwrap());
    let origin = base.clone();
    tokio::spawn(async move {
        loop {
            let (mut stream, _) = listener.accept().await.unwrap();
            let (store, origin) = (store.clone(), origin.clone());
            tokio::spawn(async move {
                let mut data = Vec::new();
                let mut chunk = [0; 65536];
                let (head, body) = loop {
                    let read = stream.read(&mut chunk).await.unwrap();
                    if read == 0 {
                        return;
                    }
                    data.extend_from_slice(&chunk[..read]);
                    let Some(end) = data.windows(4).position(|w| w == b"\r\n\r\n") else { continue };
                    let head = String::from_utf8_lossy(&data[..end]).to_ascii_lowercase();
                    let length: usize = head
                        .lines()
                        .find_map(|l| l.strip_prefix("content-length:"))
                        .map_or(0, |v| v.trim().parse().unwrap());
                    if data.len() >= end + 4 + length {
                        break (String::from_utf8_lossy(&data[..end]).into_owned(), data[end + 4..].to_vec());
                    }
                };
                let mut line = head.split_whitespace();
                let method = line.next().unwrap().to_owned();
                let url = reqwest::Url::parse(&format!("{origin}{}", line.next().unwrap())).unwrap();
                let authorised = head.to_ascii_lowercase().contains("authorization: bearer test-token");
                let (status, extra, reply) = {
                    let mut store = store.lock().unwrap();
                    if !authorised {
                        store.requests_without_token += 1;
                    }
                    respond(&mut store, &method, &url, &body, &origin)
                };
                let header = format!(
                    "HTTP/1.1 {status}\r\n{extra}Connection: close\r\nContent-Length: {}\r\n\r\n",
                    reply.len()
                );
                let _ = stream.write_all(header.as_bytes()).await;
                let _ = stream.write_all(&reply).await;
                let _ = stream.shutdown().await;
            });
        }
    });
    (format!("{base}/drive"), format!("{base}/upload"))
}

fn respond(store: &mut Store, method: &str, url: &reqwest::Url, body: &[u8], origin: &str) -> (&'static str, String, Vec<u8>) {
    let ok = |value: Value| ("200 OK", "Content-Type: application/json\r\n".to_string(), value.to_string().into_bytes());
    let query = |name: &str| url.query_pairs().find(|(k, _)| k == name).map(|(_, v)| v.into_owned());
    let path = url.path();
    match (method, path) {
        ("GET", "/drive/files") => {
            let folders = query("q").unwrap().contains("mimeType");
            let files: Vec<Value> = store
                .files
                .iter()
                .filter(|f| f.folder == folders && !f.trashed)
                .map(|f| json!({"id": f.id, "createdTime": f.created, "appProperties": f.properties}))
                .collect();
            ok(json!({"files": files}))
        }
        ("POST", "/drive/files") => ok(store.add(File { folder: true, ..File::default() })),
        ("POST", "/upload/files") => {
            let meta: Value = serde_json::from_slice(body).unwrap();
            store.pending.push(meta["appProperties"].as_object().unwrap().clone());
            ("200 OK", format!("Location: {origin}/upload/session/{}\r\n", store.pending.len() - 1), Vec::new())
        }
        ("PUT", _) => {
            let index: usize = path.rsplit('/').next().unwrap().parse().unwrap();
            let properties = store.pending[index].clone();
            ok(store.add(File { properties, bytes: body.to_vec(), ..File::default() }))
        }
        _ => {
            let id = path.rsplit('/').next().unwrap();
            let Some(file) = store.files.iter_mut().find(|f| f.id == id) else {
                return ("404 Not Found", String::new(), Vec::new());
            };
            if method == "GET" {
                return ("200 OK", String::new(), file.bytes.clone());
            }
            let change: Value = serde_json::from_slice(body).unwrap();
            if let Some(properties) = change["appProperties"].as_object() {
                file.properties.extend(properties.clone());
            }
            file.trashed |= change["trashed"] == true;
            ok(json!({"id": id}))
        }
    }
}

// ---------- the real host ----------

struct Device {
    data: PathBuf,
}

fn repository() -> PathBuf {
    Path::new(env!("CARGO_MANIFEST_DIR")).join("../../..")
}

impl Device {
    fn call(&self, method: &str, payload: Value) -> Result<Value, String> {
        let dll = repository().join("services/Atlas.Sidecar/bin/Debug/net11.0/Atlas.Sidecar.dll");
        assert!(dll.is_file(), "Build the host first: dotnet build services/Atlas.Sidecar");
        let mut child = Command::new("dotnet")
            .arg(dll)
            .env("ATLAS_DATA_DIR", &self.data)
            .stdin(Stdio::piped())
            .stdout(Stdio::piped())
            .spawn()
            .map_err(|e| e.to_string())?;
        use std::io::Write;
        writeln!(child.stdin.take().unwrap(), "{}", json!({"version": 1, "method": method, "payload": payload})).unwrap();
        let output = child.wait_with_output().map_err(|e| e.to_string())?;
        let reply: Value = serde_json::from_slice(&output.stdout).map_err(|e| e.to_string())?;
        if reply["ok"] == true {
            Ok(reply["result"].clone())
        } else {
            Err(reply["error"].as_str().unwrap_or("failed").to_owned())
        }
    }

    fn banked(&self) -> usize {
        self.call("state", json!({})).unwrap()["bank"]["entries"].as_array().unwrap().len()
    }
}

impl Host for Device {
    async fn ask(&self, method: &str, payload: Value) -> Result<Value, String> {
        self.call(method, payload)
    }
}

#[tokio::test(flavor = "multi_thread")]
async fn a_collection_travels_between_two_devices_through_the_request_code() {
    let root = std::env::temp_dir().join(format!("atlas-sync-e2e-{}", std::process::id()));
    let _ = std::fs::remove_dir_all(&root);
    std::fs::create_dir_all(&root).unwrap();

    let fixture = root.join("synthetic-emerald.sav");
    let generated = Command::new("dotnet")
        .args(["test", "tests/Atlas.Sidecar.Tests", "--no-restore", "--filter", "FullyQualifiedName~ExportsGeneratedFixtureOnRequest"])
        .current_dir(repository())
        .env("ATLAS_TEST_FIXTURE_OUTPUT", &fixture)
        .output()
        .unwrap();
    assert!(generated.status.success(), "{}", String::from_utf8_lossy(&generated.stdout));

    let store = Arc::new(StdMutex::new(Store::default()));
    let (api, upload) = serve(store.clone()).await;
    let drive = Drive::at(&api, &upload, "test-token".into()).unwrap();
    let (a, b) = (Device { data: root.join("a") }, Device { data: root.join("b") });
    for (device, name) in [(&a, "Desktop"), (&b, "Deck")] {
        device.call("sync_enable", json!({"deviceName": name})).unwrap();
    }
    let bytes = base64::engine::general_purpose::STANDARD.encode(std::fs::read(&fixture).unwrap());
    let imported = a.call("import_save", json!({"name": "Fixture", "bytes": bytes, "filename": "synthetic-emerald.sav"})).unwrap();
    let save = imported["saves"][0]["id"].as_str().unwrap().to_owned();

    let sync = async |device: &Device, claim: bool, resolve: Option<String>| {
        run(device, &drive, &device.data.join("transfer"), claim, resolve).await.unwrap()
    };
    assert_eq!(sync(&a, false, None).await["result"], "uploaded");
    assert_eq!(sync(&b, false, None).await["result"], "downloaded");
    assert_eq!(sync(&b, false, None).await["result"], "upToDate");

    let deposit = |device: &Device| {
        let hash = device.call("read_save", json!({"saveId": save})).unwrap()["hash"].clone();
        let moves = json!([{"kind": "deposit", "box": 0, "slot": 0}]);
        let plan = device.call("preview_batch", json!({"saveId": save, "expectedHash": hash, "moves": moves}))?;
        device.call("apply_batch", json!({"operationId": plan["operationId"], "saveId": save, "expectedHash": hash, "moves": moves}))
    };
    assert!(deposit(&b).unwrap_err().contains("read-only"));
    deposit(&a).unwrap();
    assert_eq!(sync(&a, false, None).await["result"], "uploaded");
    assert_eq!(sync(&b, false, None).await["result"], "downloaded");
    assert_eq!((a.banked(), b.banked()), (1, 1));

    // The Deck takes over.
    assert_eq!(sync(&b, true, None).await["result"], "uploaded");
    assert_eq!(sync(&a, false, None).await["result"], "upToDate");
    assert_eq!(a.call("sync_status", json!({})).unwrap()["readOnly"], true);

    // Many handovers leave a handful of versions, the rest in Drive's trash.
    for turn in 0..5 {
        let (next, last) = if turn % 2 == 0 { (&a, &b) } else { (&b, &a) };
        assert_eq!(sync(next, true, None).await["result"], "uploaded");
        assert_eq!(sync(last, false, None).await["result"], "upToDate");
    }
    let (live, trashed) = {
        let store = store.lock().unwrap();
        assert_eq!(store.requests_without_token, 0);
        assert_eq!(store.files.iter().filter(|f| f.folder).count(), 1);
        let versions: Vec<_> = store.files.iter().filter(|f| !f.folder).collect();
        (versions.iter().filter(|f| !f.trashed).count(), versions.iter().filter(|f| f.trashed).count())
    };
    assert_eq!(live, KEPT_VERSIONS);
    assert!(trashed > 0);
    std::fs::remove_dir_all(&root).unwrap();
}

#[tokio::test]
async fn drive_failures_are_reported_and_change_nothing() {
    // Nothing listens here.
    let drive = Drive::at("http://127.0.0.1:9/drive", "http://127.0.0.1:9/upload", "test-token".into()).unwrap();
    assert!(drive.list().await.unwrap_err().contains("could not be reached"));
    let store = Arc::new(StdMutex::new(Store::default()));
    let (api, upload) = serve(store).await;
    let drive = Drive::at(&api, &upload, "test-token".into()).unwrap();
    assert!(drive.download("missing").await.is_err());
    assert!(drive.download("../escape").await.unwrap_err().contains("unexpected"));
}
