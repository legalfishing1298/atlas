//! Google sign-in for a desktop app: the system browser, a loopback redirect and PKCE.
//! The client details and refresh token live only in the operating system's credential store.

use oauth2::{
    basic::BasicClient, AuthType, AuthUrl, AuthorizationCode, ClientId, ClientSecret, CsrfToken, PkceCodeChallenge,
    RedirectUrl, RefreshToken, Scope, TokenResponse, TokenUrl,
};
use reqwest::Url;
use serde::{Deserialize, Serialize};
use std::time::Duration;
use tokio::{
    io::{AsyncReadExt, AsyncWriteExt},
    net::TcpListener,
};

/// Only files Atlas itself created.
pub(crate) const SCOPE: &str = "https://www.googleapis.com/auth/drive.file";
const AUTHORIZE: &str = "https://accounts.google.com/o/oauth2/v2/auth";
const TOKEN: &str = "https://oauth2.googleapis.com/token";
const REVOKE: &str = "https://oauth2.googleapis.com/revoke";
const SERVICE: &str = if cfg!(debug_assertions) { "app.atlas.local.dev" } else { "app.atlas.local" };
const CLIENT_ENTRY: &str = "google-client";
const TOKEN_ENTRY: &str = "google-refresh-token";

#[derive(Clone, Serialize, Deserialize)]
pub(crate) struct Client {
    pub client_id: String,
    pub client_secret: String,
}

/// Reads the JSON Google offers for a "Desktop app" client. Its addresses are ignored on purpose.
pub(crate) fn parse_client(bytes: &[u8]) -> Result<Client, String> {
    #[derive(Deserialize)]
    struct File {
        installed: Option<Client>,
    }
    serde_json::from_slice::<File>(bytes)
        .ok()
        .and_then(|f| f.installed)
        .filter(|c| c.client_id.ends_with(".apps.googleusercontent.com") && !c.client_secret.is_empty())
        .ok_or_else(|| "Choose the JSON file of a Google OAuth client of type “Desktop app”.".into())
}

// Credential store calls block, and on Linux talk over D-Bus: keep them off the async threads.
async fn credential<T: Send + 'static>(
    entry: &'static str,
    action: impl FnOnce(keyring::Entry) -> keyring::Result<T> + Send + 'static,
) -> Result<Option<T>, String> {
    tauri::async_runtime::spawn_blocking(move || match keyring::Entry::new(SERVICE, entry).and_then(action) {
        Ok(value) => Ok(Some(value)),
        Err(keyring::Error::NoEntry) => Ok(None),
        Err(error) => Err(format!("This computer's credential store is not available: {error}")),
    })
    .await
    .map_err(|e| e.to_string())?
}

/// The client compiled into this build, if the owner provided one (see build.rs).
pub(crate) fn built_in_client() -> Option<Client> {
    option_env!("ATLAS_GOOGLE_CLIENT").and_then(|text| parse_client(text.as_bytes()).ok())
}

/// The built-in client, else the one the user chose.
async fn current_client() -> Result<Client, String> {
    match built_in_client() {
        Some(client) => Ok(client),
        None => stored_client().await?.ok_or_else(|| "Choose your OAuth client file first.".into()),
    }
}

pub(crate) async fn stored_client() -> Result<Option<Client>, String> {
    Ok(credential(CLIENT_ENTRY, |e| e.get_password())
        .await?
        .and_then(|text| serde_json::from_str(&text).ok()))
}

pub(crate) async fn store_client(client: &Client) -> Result<(), String> {
    let text = serde_json::to_string(client).map_err(|e| e.to_string())?;
    credential(CLIENT_ENTRY, move |e| e.set_password(&text)).await.map(drop)
}

pub(crate) async fn signed_in() -> Result<bool, String> {
    Ok(credential(TOKEN_ENTRY, |e| e.get_password()).await?.is_some())
}

async fn forget_token() -> Result<(), String> {
    credential(TOKEN_ENTRY, |e| e.delete_credential()).await.map(drop)
}

fn http() -> Result<reqwest::Client, String> {
    reqwest::Client::builder()
        .timeout(Duration::from_secs(60))
        .redirect(reqwest::redirect::Policy::none())
        .build()
        .map_err(|e| e.to_string())
}

fn oauth_client(
    client: &Client,
    token_url: &str,
) -> Result<
    BasicClient<oauth2::EndpointSet, oauth2::EndpointNotSet, oauth2::EndpointNotSet, oauth2::EndpointNotSet, oauth2::EndpointSet>,
    String,
> {
    Ok(BasicClient::new(ClientId::new(client.client_id.clone()))
        .set_client_secret(ClientSecret::new(client.client_secret.clone()))
        .set_auth_uri(AuthUrl::new(AUTHORIZE.into()).map_err(|e| e.to_string())?)
        .set_token_uri(TokenUrl::new(token_url.into()).map_err(|e| e.to_string())?)
        .set_auth_type(AuthType::RequestBody))
}

/// Waits for the browser to come back, ignoring anything that does not carry this sign-in's `state`.
pub(crate) async fn receive_code(listener: TcpListener, state: &str) -> Result<String, String> {
    loop {
        let (mut stream, _) = listener.accept().await.map_err(|e| e.to_string())?;
        let mut buffer = vec![0; 8192];
        let read = match tokio::time::timeout(Duration::from_secs(5), stream.read(&mut buffer)).await {
            Ok(Ok(read)) => read,
            _ => continue,
        };
        let request = String::from_utf8_lossy(&buffer[..read]);
        let Some(url) = request
            .split_whitespace()
            .nth(1)
            .and_then(|path| Url::parse(&format!("http://127.0.0.1{path}")).ok())
        else {
            continue;
        };
        let value = |name: &str| url.query_pairs().find(|(k, _)| k == name).map(|(_, v)| v.into_owned());
        let ours = value("state").as_deref() == Some(state);
        let (status, text) = if ours { ("200 OK", "You can close this tab and return to Atlas.") } else { ("404 Not Found", "Not found") };
        let _ = stream
            .write_all(format!("HTTP/1.1 {status}\r\nContent-Type: text/plain; charset=utf-8\r\nConnection: close\r\nContent-Length: {}\r\n\r\n{text}", text.len()).as_bytes())
            .await;
        let _ = stream.shutdown().await;
        if !ours {
            continue;
        }
        return value("code").ok_or_else(|| "Google sign-in was cancelled.".into());
    }
}

/// Opens the browser, waits for the user to sign in, and stores the refresh token.
pub(crate) async fn sign_in(open: impl FnOnce(&str) -> Result<(), String>) -> Result<(), String> {
    let client = current_client().await?;
    // Fail before the browser opens if there is nowhere safe to keep the result.
    signed_in().await?;
    let listener = TcpListener::bind("127.0.0.1:0").await.map_err(|e| e.to_string())?;
    let port = listener.local_addr().map_err(|e| e.to_string())?.port();
    let oauth = oauth_client(&client, TOKEN)?
        .set_redirect_uri(RedirectUrl::new(format!("http://127.0.0.1:{port}")).map_err(|e| e.to_string())?);
    let (challenge, verifier) = PkceCodeChallenge::new_random_sha256();
    let (url, state) = oauth
        .authorize_url(CsrfToken::new_random)
        .add_scope(Scope::new(SCOPE.into()))
        .add_extra_param("access_type", "offline")
        .add_extra_param("prompt", "consent")
        .set_pkce_challenge(challenge)
        .url();
    open(url.as_str())?;
    let code = tokio::time::timeout(Duration::from_secs(300), receive_code(listener, state.secret()))
        .await
        .map_err(|_| "Sign-in was not finished within five minutes.")??;
    let token = oauth
        .exchange_code(AuthorizationCode::new(code))
        .set_pkce_verifier(verifier)
        .request_async(&http()?)
        .await
        .map_err(|_| "Google did not accept the sign-in. Check the client file and try again.")?;
    if token.scopes().is_some_and(|granted| !granted.iter().any(|s| s.as_str() == SCOPE)) {
        return Err("Atlas was not given access to its Drive files. Sign in again and allow it.".into());
    }
    let refresh = token
        .refresh_token()
        .ok_or("Google did not return a lasting sign-in. Try again.")?
        .secret()
        .clone();
    credential(TOKEN_ENTRY, move |e| e.set_password(&refresh)).await.map(drop)
}

/// A short-lived access token, kept only in memory.
pub(crate) async fn access_token() -> Result<String, String> {
    let client = current_client().await?;
    let refresh = credential(TOKEN_ENTRY, |e| e.get_password())
        .await?
        .ok_or("Sign in to Google in Settings → Sync.")?;
    match oauth_client(&client, TOKEN)?
        .exchange_refresh_token(&RefreshToken::new(refresh))
        .request_async(&http()?)
        .await
    {
        Ok(token) => Ok(token.access_token().secret().clone()),
        Err(oauth2::RequestTokenError::ServerResponse(response))
            if *response.error() == oauth2::basic::BasicErrorResponseType::InvalidGrant =>
        {
            forget_token().await?;
            Err("Google ended the sign-in. Sign in again in Settings → Sync.".into())
        }
        Err(_) => Err("Google could not be reached to renew the sign-in.".into()),
    }
}

/// Revokes at Google where possible; the local copy is removed either way.
pub(crate) async fn sign_out() -> Result<(), String> {
    if let Some(token) = credential(TOKEN_ENTRY, |e| e.get_password()).await? {
        let _ = http()?.post(REVOKE).form(&[("token", token)]).send().await;
        forget_token().await?;
    }
    Ok(())
}

#[cfg(test)]
mod tests {
    use super::*;

    #[test]
    fn only_a_desktop_client_file_is_accepted() {
        let desktop = br#"{"installed":{"client_id":"1-x.apps.googleusercontent.com","client_secret":"s","token_uri":"https://elsewhere.invalid"}}"#;
        assert_eq!(parse_client(desktop).unwrap().client_id, "1-x.apps.googleusercontent.com");
        assert!(parse_client(br#"{"web":{"client_id":"1-x.apps.googleusercontent.com","client_secret":"s"}}"#).is_err());
        assert!(parse_client(b"not json").is_err());
    }

    #[tokio::test]
    async fn only_the_reply_carrying_this_sign_ins_state_is_taken() {
        let listener = TcpListener::bind("127.0.0.1:0").await.unwrap();
        let base = format!("http://{}", listener.local_addr().unwrap());
        let waiting = tokio::spawn(async move { receive_code(listener, "mine").await });
        let forged = reqwest::get(format!("{base}/?state=other&code=forged")).await.unwrap();
        assert_eq!(forged.status(), 404);
        let real = reqwest::get(format!("{base}/?state=mine&code=real")).await.unwrap();
        assert_eq!(real.status(), 200);
        assert_eq!(waiting.await.unwrap().unwrap(), "real");
    }
}
