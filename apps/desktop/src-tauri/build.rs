fn main() {
    // The owner's Google "Desktop app" client, built in so that signing in is one button. The file is
    // gitignored; without it Settings → Sync asks for the file instead. Google does not treat a desktop
    // client's secret as confidential, but it identifies the owner's project, so it stays out of Git.
    println!("cargo:rerun-if-changed=google-client.json");
    if let Ok(text) = std::fs::read_to_string("google-client.json") {
        // An environment value is one line; JSON does not need its line breaks.
        println!("cargo:rustc-env=ATLAS_GOOGLE_CLIENT={}", text.replace(['\r', '\n'], " "));
    }
    tauri_build::build()
}
