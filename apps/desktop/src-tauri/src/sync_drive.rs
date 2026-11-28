//! The few Drive v3 requests sync needs. Carries files; decides nothing (the host does).

use reqwest::{header, Client, RequestBuilder, Response, StatusCode, Url};
use serde::{Deserialize, Serialize};
use serde_json::{json, Value};
use sha2::{Digest, Sha256};
use std::{collections::HashMap, time::Duration};

pub(crate) const API: &str = "https://www.googleapis.com/drive/v3";
pub(crate) const UPLOAD: &str = "https://www.googleapis.com/upload/drive/v3";
const FOLDER_TYPE: &str = "application/vnd.google-apps.folder";
const MAX_DOWNLOAD: usize = 300 * 1024 * 1024;
const MAX_PARENTS: usize = 8;

/// One collection version in Drive. The host reads this shape (`RemoteSnapshot`).
#[derive(Clone, Debug, PartialEq, Serialize, Deserialize)]
#[serde(rename_all = "camelCase")]
pub(crate) struct Snapshot {
    pub id: String,
    pub parents: Vec<String>,
    pub content: String,
    pub writer: String,
    pub writer_name: String,
    pub created_at: String,
    #[serde(default)]
    pub kept: bool,
    pub collection: String,
}

#[derive(Deserialize)]
#[serde(rename_all = "camelCase")]
struct DriveFile {
    id: String,
    #[serde(default)]
    created_time: String,
    #[serde(default)]
    app_properties: HashMap<String, String>,
    #[serde(default)]
    size: Option<String>,
    #[serde(default)]
    sha256_checksum: Option<String>,
}

#[derive(Deserialize)]
#[serde(rename_all = "camelCase")]
struct FileList {
    #[serde(default)]
    files: Vec<DriveFile>,
    next_page_token: Option<String>,
}

pub(crate) struct Drive {
    http: Client,
    api: String,
    upload: String,
    token: String,
}

impl Drive {
    pub fn new(token: String) -> Result<Self, String> {
        Self::at(API, UPLOAD, token)
    }

    pub fn at(api: &str, upload: &str, token: String) -> Result<Self, String> {
        let http = Client::builder()
            .connect_timeout(Duration::from_secs(20))
            .timeout(Duration::from_secs(300))
            // The token is only ever sent to the address asked for.
            .redirect(reqwest::redirect::Policy::none())
            .build()
            .map_err(|e| e.to_string())?;
        Ok(Self { http, api: api.into(), upload: upload.into(), token })
    }

    async fn send(&self, request: RequestBuilder) -> Result<Response, String> {
        let response = request
            .bearer_auth(&self.token)
            .send()
            .await
            .map_err(|e| format!("Google Drive could not be reached: {}", e.without_url()))?;
        match response.status() {
            status if status.is_success() => Ok(response),
            StatusCode::UNAUTHORIZED => Err("Google ended the sign-in. Sign in again in Settings → Sync.".into()),
            status => {
                let body: Value = response.json().await.unwrap_or_default();
                let message = body["error"]["message"].as_str().unwrap_or("no details");
                Err(format!("Google Drive refused the request ({status}): {message}"))
            }
        }
    }

    async fn json<T: serde::de::DeserializeOwned>(&self, request: RequestBuilder) -> Result<T, String> {
        self.send(request)
            .await?
            .json()
            .await
            .map_err(|_| "Google Drive returned an unreadable reply".to_string())
    }

    async fn find(&self, query: &str) -> Result<Vec<DriveFile>, String> {
        let mut found = Vec::new();
        let mut page: Option<String> = None;
        loop {
            let mut url = Url::parse(&format!("{}/files", self.api)).map_err(|e| e.to_string())?;
            url.query_pairs_mut()
                .append_pair("q", query)
                .append_pair("spaces", "drive")
                .append_pair("pageSize", "100")
                .append_pair("fields", "nextPageToken,files(id,createdTime,appProperties)");
            if let Some(token) = &page {
                url.query_pairs_mut().append_pair("pageToken", token);
            }
            let list: FileList = self.json(self.http.get(url)).await?;
            found.extend(list.files);
            page = list.next_page_token;
            if page.is_none() {
                return Ok(found);
            }
            if found.len() > 10_000 {
                return Err("Google Drive listed too many files".into());
            }
        }
    }

    pub async fn list(&self) -> Result<Vec<Snapshot>, String> {
        let files = self
            .find("appProperties has { key='atlas' and value='snapshot' } and trashed = false")
            .await?;
        files.into_iter().map(snapshot_of).collect()
    }

    /// The visible "Atlas" folder, made on first use.
    async fn folder(&self) -> Result<String, String> {
        let query = format!(
            "mimeType = '{FOLDER_TYPE}' and appProperties has {{ key='atlas' and value='folder' }} and trashed = false"
        );
        if let Some(folder) = self.find(&query).await?.into_iter().next() {
            return Ok(folder.id);
        }
        let made: DriveFile = self
            .json(self.http.post(format!("{}/files?fields=id", self.api)).json(&json!({
                "name": "Atlas", "mimeType": FOLDER_TYPE, "appProperties": {"atlas": "folder"}
            })))
            .await?;
        Ok(made.id)
    }

    /// A resumable upload: Drive creates the file only once every byte has arrived.
    pub async fn upload(&self, name: &str, bytes: Vec<u8>, mut wanted: Snapshot) -> Result<Snapshot, String> {
        if wanted.parents.len() > MAX_PARENTS {
            return Err("Drive holds too many competing versions".into());
        }
        let mut properties = json!({
            "atlas": "snapshot", "content": wanted.content, "writer": wanted.writer, "wn": wanted.writer_name,
            "set": wanted.collection
        });
        for (index, parent) in wanted.parents.iter().enumerate() {
            properties[format!("p{index}")] = json!(parent);
        }
        let folder = self.folder().await?;
        let started = self
            .send(
                self.http
                    .post(format!("{}/files?uploadType=resumable&fields=id,createdTime,size,sha256Checksum", self.upload))
                    .header("X-Upload-Content-Type", "application/zip")
                    .header("X-Upload-Content-Length", bytes.len())
                    .json(&json!({"name": name, "parents": [folder], "mimeType": "application/zip", "appProperties": properties})),
            )
            .await?;
        let session = started
            .headers()
            .get(header::LOCATION)
            .and_then(|v| v.to_str().ok())
            .and_then(|v| Url::parse(v).ok())
            .ok_or("Google Drive did not start the upload")?;
        let expected = Url::parse(&self.upload).map_err(|e| e.to_string())?;
        if session.origin() != expected.origin() {
            return Err("Google Drive directed the upload somewhere unexpected".into());
        }
        let length = bytes.len().to_string();
        let sha: String = Sha256::digest(&bytes).iter().map(|b| format!("{b:02x}")).collect();
        let file: DriveFile = self.json(self.http.put(session).body(bytes)).await?;
        if file.size.as_deref().is_some_and(|s| s != length) || file.sha256_checksum.as_deref().is_some_and(|s| s != sha) {
            let _ = self.trash(&file.id).await;
            return Err("The uploaded copy did not verify. It was moved to Drive's trash.".into());
        }
        wanted.id = file.id;
        wanted.created_at = file.created_time;
        wanted.kept = false;
        Ok(wanted)
    }

    pub async fn download(&self, id: &str) -> Result<Vec<u8>, String> {
        let mut response = self.send(self.http.get(self.file(id, "?alt=media")?)).await?;
        let mut bytes = Vec::new();
        while let Some(chunk) = response.chunk().await.map_err(|e| format!("The download stopped: {}", e.without_url()))? {
            if bytes.len() + chunk.len() > MAX_DOWNLOAD {
                return Err("That version is too large".into());
            }
            bytes.extend_from_slice(&chunk);
        }
        Ok(bytes)
    }

    fn file(&self, id: &str, query: &str) -> Result<String, String> {
        // Ids come from Drive's own listing; this keeps one from changing the request path.
        if id.is_empty() || !id.chars().all(|c| c.is_ascii_alphanumeric() || c == '-' || c == '_') {
            return Err("Google Drive returned an unexpected file id".into());
        }
        Ok(format!("{}/files/{id}{query}", self.api))
    }

    pub async fn keep(&self, id: &str) -> Result<(), String> {
        let url = self.file(id, "")?;
        self.send(self.http.patch(url).json(&json!({"appProperties": {"kept": "1"}}))).await.map(drop)
    }

    /// Drive's trash, never permanent deletion.
    pub async fn trash(&self, id: &str) -> Result<(), String> {
        let url = self.file(id, "")?;
        self.send(self.http.patch(url).json(&json!({"trashed": true}))).await.map(drop)
    }
}

fn snapshot_of(file: DriveFile) -> Result<Snapshot, String> {
    let properties = &file.app_properties;
    let read = |key: &str| {
        properties
            .get(key)
            .cloned()
            .ok_or_else(|| "An Atlas version in Drive is missing its details. Nothing was changed.".to_string())
    };
    Ok(Snapshot {
        parents: (0..MAX_PARENTS).filter_map(|i| properties.get(&format!("p{i}")).cloned()).collect(),
        content: read("content")?,
        writer: read("writer")?,
        writer_name: read("wn")?,
        kept: properties.contains_key("kept"),
        collection: read("set")?,
        id: file.id,
        created_at: file.created_time,
    })
}
