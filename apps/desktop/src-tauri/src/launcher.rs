//! Launches user-chosen games through small per-emulator adapters. The save travels through the host's
//! session (see the sidecar); this file only handles game files and the emulator process.
use crate::{azahar, call, dolphin, eden, Backend};
use serde_json::{json, Value};
use std::{
    collections::BTreeMap,
    io::Read,
    path::{Path, PathBuf},
    time::{SystemTime, UNIX_EPOCH},
};
use std::fs;

const MAX_ROM: u64 = 32 * 1024 * 1024;

/// Small adapter boundary: each emulator owns discovery, accepted launchable
/// formats, argument construction and session save placement.
#[derive(Clone, Copy, Debug, PartialEq, Eq)]
enum EmulatorKind { Mgba, MelonDs, Dolphin, Azahar, Eden }

#[derive(Clone, Copy)]
pub(crate) struct EmulatorAdapter {
    kind: EmulatorKind,
    name: &'static str,
    consoles: &'static [&'static str],
    extensions: &'static [&'static str],
    save_extension: &'static str,
}

const MGBA: EmulatorAdapter = EmulatorAdapter {
    kind: EmulatorKind::Mgba, name: "mGBA", consoles: &["Game Boy", "Game Boy Color", "Game Boy Advance"],
    extensions: &["gb", "gbc", "gba"], save_extension: "sav",
};
const MELONDS: EmulatorAdapter = EmulatorAdapter {
    kind: EmulatorKind::MelonDs, name: "melonDS", consoles: &["Nintendo DS"],
    extensions: &["nds"], save_extension: "sav",
};

const DOLPHIN: EmulatorAdapter = EmulatorAdapter {
    kind: EmulatorKind::Dolphin, name: "Dolphin", consoles: &["GameCube"],
    extensions: &dolphin::EXTENSIONS, save_extension: "gci",
};

const AZAHAR: EmulatorAdapter = EmulatorAdapter {
    kind: EmulatorKind::Azahar, name: "Azahar", consoles: &["Nintendo 3DS"],
    extensions: &["3ds", "cci", "cxi"], save_extension: "main",
};

const EDEN: EmulatorAdapter = EmulatorAdapter {
    kind: EmulatorKind::Eden, name: "Eden", consoles: &["Nintendo Switch"],
    extensions: &["nsp", "xci"], save_extension: "main",
};

pub(crate) const ADAPTERS: [EmulatorAdapter; 5] = [MGBA, MELONDS, DOLPHIN, AZAHAR, EDEN];

impl EmulatorAdapter {
    fn discover(self, directory: &Path) -> Option<(PathBuf, Vec<String>)> {
        // A location the user chose wins over the standard places.
        let chosen = chosen_path(directory, self.name).and_then(|p| located_executable(&p, self.name).ok()).map(|p| (p, Vec::new()));
        chosen.or_else(|| match self.kind {
            EmulatorKind::Mgba => find_mgba(),
            EmulatorKind::MelonDs => find_melonds(),
            EmulatorKind::Dolphin => find_dolphin(),
            EmulatorKind::Azahar => find_azahar(),
            EmulatorKind::Eden => find_eden(),
        })
    }
    fn args(self, rom: &Path, session: &Path) -> Vec<String> {
        match self.kind {
            EmulatorKind::Mgba => vec!["-f".into(), "-C".into(), format!("savegamePath={}", session.display()), rom.display().to_string()],
            // melonDS desktop CLI accepts a positional ROM. Its SaveFilePath is
            // configured in melonDS.toml; isolated config/session behavior is not
            // yet safe to claim until the installed build's config is managed.
            EmulatorKind::MelonDs => vec!["-f".into(), rom.display().to_string()],
            // Dolphin's arguments also name its settings folder; see `dolphin::args`.
            EmulatorKind::Dolphin => Vec::new(),
            EmulatorKind::Azahar => vec!["-f".into(), rom.display().to_string()],
            EmulatorKind::Eden => vec!["-f".into(), "-g".into(), rom.display().to_string()],
        }
    }

    fn supported_game(self, game: &str) -> bool {
        match self.kind {
            EmulatorKind::Mgba => ["FireRed", "LeafGreen", "Emerald", "Ruby", "Sapphire", "Red", "Blue", "Yellow", "Gold", "Silver", "Crystal"].contains(&game),
            EmulatorKind::MelonDs => ["Diamond", "Pearl", "Platinum", "HeartGold", "SoulSilver", "Black", "White", "Black 2", "White 2"].contains(&game),
            EmulatorKind::Dolphin => ["Colosseum", "XD: Gale of Darkness"].contains(&game),
            EmulatorKind::Azahar => ["X", "Y", "Omega Ruby", "Alpha Sapphire", "Sun", "Moon", "Ultra Sun", "Ultra Moon"].contains(&game),
            EmulatorKind::Eden => eden::supports(game),
        }
    }
}

fn adapter_for(game: &str) -> Option<&'static EmulatorAdapter> {
    if game.contains('/') {
        let mut names = game.split('/').map(str::trim);
        let first = adapter_for(names.next()?)?;
        return names.all(|n| adapter_for(n).is_some_and(|a| a.kind == first.kind)).then_some(first);
    }
    if MGBA.supported_game(game) { Some(&MGBA) }
    else if MELONDS.supported_game(game) { Some(&MELONDS) }
    else if DOLPHIN.supported_game(game) { Some(&DOLPHIN) }
    else if AZAHAR.supported_game(game) { Some(&AZAHAR) }
    else if EDEN.supported_game(game) { Some(&EDEN) }
    else { None }
}

fn melonds_config(folder: &Path) -> Result<PathBuf, String> {
    // macOS and Windows: melonDS uses a "portable" folder next to its app or executable.
    melonds_config_in(folder, &folder.join("runtime").join("portable"))
}
/// Writes the session's melonDS.toml into `config_root`. Only the save and savestate folders are
/// set; everything else keeps upstream defaults, including its built-in BIOS and firmware.
fn melonds_config_in(folder: &Path, config_root: &Path) -> Result<PathBuf, String> {
    fs::create_dir_all(config_root).map_err(|e| format!("Could not create isolated melonDS configuration: {e}"))?;
    let config = config_root.join("melonDS.toml");
    let contents = format!("[Instance0]\nSaveFilePath = {}\nSavestatePath = {}\nEnableCheats = false\n",
        serde_json::to_string(&folder.to_string_lossy()).map_err(|e| e.to_string())?,
        serde_json::to_string(&folder.join("states").to_string_lossy()).map_err(|e| e.to_string())?);
    fs::write(&config, contents).map_err(|e| format!("Could not prepare melonDS session configuration: {e}"))?;
    Ok(config_root.to_path_buf())
}

/// An emulator the user pointed Atlas at, wherever it is installed.
fn chosen_path(directory: &Path, name: &str) -> Option<PathBuf> {
    let text = fs::read(directory.join("device-config/emulators.json")).ok()?;
    let chosen: BTreeMap<String, String> = serde_json::from_slice(&text).ok()?;
    chosen.get(name).map(PathBuf::from)
}
/// The emulator's executable inside what the user chose: an .app bundle on macOS, else the program itself.
/// `program` is the adapter name ("mGBA", "melonDS"); anything not named for it is refused.
fn located_executable(chosen: &Path, program: &str) -> Result<PathBuf, String> {
    // Azahar's program inside its macOS app is named in lower case.
    let inside = match program { "Azahar" => "azahar", "Eden" => "eden", other => other };
    let exe = if chosen.extension().is_some_and(|e| e == "app") { chosen.join("Contents/MacOS").join(inside) } else { chosen.to_path_buf() };
    let name = exe.file_name().and_then(|n| n.to_str()).unwrap_or("").to_ascii_lowercase();
    // On Linux a program called exactly "dolphin" is KDE's file manager, not the emulator.
    let file_manager = cfg!(target_os = "linux") && program == "Dolphin" && name == "dolphin";
    if !exe.is_file() || file_manager || !name.contains(&program.to_ascii_lowercase()) {
        return Err(if cfg!(target_os = "macos") { format!("Choose {program}.app.") } else { format!("Choose the {program} program.") });
    }
    Ok(exe)
}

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

fn find_mgba() -> Option<(PathBuf, Vec<String>)> {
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

fn find_melonds() -> Option<(PathBuf, Vec<String>)> {
    let home = std::env::var_os("HOME").map(PathBuf::from).unwrap_or_default();
    let candidates: Vec<PathBuf> = if cfg!(target_os = "macos") {
        vec!["/Applications/melonDS.app/Contents/MacOS/melonDS".into(), home.join("Applications/melonDS.app/Contents/MacOS/melonDS")]
    } else if cfg!(windows) { vec![r"C:\Program Files\melonDS\melonDS.exe".into()] }
    else { vec!["/usr/bin/melonDS".into(), "/usr/bin/melonds".into(), "/usr/local/bin/melonDS".into(), "/usr/local/bin/melonds".into()] };
    if let Some(found) = candidates.into_iter().find(|p| p.is_file()) { return Some((found, Vec::new())); }
    // Steam Deck and most Linux desktops install melonDS from Flathub. Not yet verified on hardware.
    let flatpak = Path::new("/usr/bin/flatpak");
    let installed = [PathBuf::from("/var/lib/flatpak/app/net.kuribo64.melonDS"), home.join(".local/share/flatpak/app/net.kuribo64.melonDS")]
        .iter().any(|p| p.is_dir());
    (cfg!(target_os = "linux") && flatpak.is_file() && installed).then(|| (flatpak.to_path_buf(), vec!["run".into(), "net.kuribo64.melonDS".into()]))
}

fn find_dolphin() -> Option<(PathBuf, Vec<String>)> {
    let home = std::env::var_os("HOME").map(PathBuf::from).unwrap_or_default();
    let candidates: Vec<PathBuf> = if cfg!(target_os = "macos") {
        vec!["/Applications/Dolphin.app/Contents/MacOS/Dolphin".into(), home.join("Applications/Dolphin.app/Contents/MacOS/Dolphin")]
    } else if cfg!(windows) { vec![r"C:\Program Files\Dolphin\Dolphin.exe".into(), r"C:\Program Files\Dolphin-x64\Dolphin.exe".into()] }
    else { ["/usr/bin/dolphin-emu", "/usr/games/dolphin-emu", "/usr/local/bin/dolphin-emu"].map(PathBuf::from).to_vec() };
    if let Some(found) = candidates.into_iter().find(|p| p.is_file()) { return Some((found, Vec::new())); }
    // Not yet verified on SteamOS hardware.
    let flatpak = Path::new("/usr/bin/flatpak");
    let installed = [PathBuf::from("/var/lib/flatpak/app/org.DolphinEmu.dolphin-emu"), home.join(".local/share/flatpak/app/org.DolphinEmu.dolphin-emu")]
        .iter().any(|p| p.is_dir());
    (cfg!(target_os = "linux") && flatpak.is_file() && installed).then(|| (flatpak.to_path_buf(), vec!["run".into(), "org.DolphinEmu.dolphin-emu".into()]))
}

fn find_azahar() -> Option<(PathBuf, Vec<String>)> {
    let home = std::env::var_os("HOME").map(PathBuf::from).unwrap_or_default();
    let candidates: Vec<PathBuf> = if cfg!(target_os = "macos") {
        vec!["/Applications/Azahar.app/Contents/MacOS/azahar".into(), home.join("Applications/Azahar.app/Contents/MacOS/azahar")]
    } else if cfg!(windows) { vec![r"C:\Program Files\Azahar\azahar.exe".into()] }
    else { ["/usr/bin/azahar", "/usr/local/bin/azahar"].map(PathBuf::from).to_vec() };
    if let Some(found) = candidates.into_iter().find(|p| p.is_file()) { return Some((found, Vec::new())); }
    // Not yet verified on SteamOS hardware.
    let flatpak = Path::new("/usr/bin/flatpak");
    let installed = [PathBuf::from("/var/lib/flatpak/app/org.azahar_emu.Azahar"), home.join(".local/share/flatpak/app/org.azahar_emu.Azahar")]
        .iter().any(|p| p.is_dir());
    (cfg!(target_os = "linux") && flatpak.is_file() && installed).then(|| (flatpak.to_path_buf(), vec!["run".into(), "org.azahar_emu.Azahar".into()]))
}

fn find_eden() -> Option<(PathBuf, Vec<String>)> {
    let home = std::env::var_os("HOME").map(PathBuf::from).unwrap_or_default();
    let candidates: Vec<PathBuf> = if cfg!(target_os = "macos") {
        vec!["/Applications/Eden.app/Contents/MacOS/eden".into(), home.join("Applications/Eden.app/Contents/MacOS/eden")]
    } else if cfg!(windows) { vec![r"C:\Program Files\Eden\eden.exe".into()] }
    else { ["/usr/bin/eden", "/usr/local/bin/eden"].map(PathBuf::from).to_vec() };
    candidates.into_iter().find(|p| p.is_file()).map(|p| (p, Vec::new()))
}

pub(crate) fn validate_nds_header(header: &[u8; 0x160], file_size: u64) -> Result<(), String> {
    let mut crc = 0xffffu16;
    for &byte in &header[..0x15e] {
        crc ^= byte as u16;
        for _ in 0..8 { crc = if crc & 1 != 0 { (crc >> 1) ^ 0xa001 } else { crc >> 1 }; }
    }
    if crc != u16::from_le_bytes([header[0x15e], header[0x15f]]) {
        return Err("Nintendo DS header checksum is invalid.".into());
    }
    for (offset, length) in [(0x20, 0x2c), (0x30, 0x3c)] {
        let start = u32::from_le_bytes(header[offset..offset+4].try_into().unwrap()) as u64;
        let size = u32::from_le_bytes(header[length..length+4].try_into().unwrap()) as u64;
        if start < 0x160 || size == 0 || start + size > file_size {
            return Err("Nintendo DS executable region is missing or truncated.".into());
        }
    }
    if !header[12..16].iter().all(u8::is_ascii_alphanumeric) {
        return Err("Nintendo DS game identifier is invalid.".into());
    }
    Ok(())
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
    if let Some(adapter) = adapter_for(game) {
        if !adapter.extensions.contains(&extension.as_str()) {
            return Err(format!("Choose one of these {} game files: .{}.", adapter.name, adapter.extensions.join(", .")));
        }
        let metadata = std::fs::metadata(path).map_err(|e| format!("The game file could not be opened: {e}"))?;
        let limit = match adapter.kind {
            EmulatorKind::Eden => eden::MAX_ROM,
            EmulatorKind::Dolphin => dolphin::MAX_DISC,
            EmulatorKind::Azahar => azahar::MAX_ROM,
            _ => 512 * 1024 * 1024,
        };
        if !metadata.is_file() || metadata.len() < 0x160 || metadata.len() > limit {
            return Err("That is not a usable game file.".into());
        }
        if adapter.kind == EmulatorKind::MelonDs {
            let mut header = [0u8; 0x160];
            std::fs::File::open(path).and_then(|mut f| f.read_exact(&mut header)).map_err(|e| format!("Could not read Nintendo DS header: {e}"))?;
            validate_nds_header(&header, metadata.len())?;
            let title = String::from_utf8_lossy(&header[0..12]).trim_matches(char::from(0)).trim().to_ascii_uppercase();
            let code = String::from_utf8_lossy(&header[12..16]).to_ascii_uppercase();
            let matches = match game {
                "Diamond" => code.starts_with("ADA"), "Pearl" => code.starts_with("APA"),
                "Platinum" => code.starts_with("CPU"), "HeartGold" => code.starts_with("IPK"),
                "SoulSilver" => code.starts_with("IPG"), "Black" => code.starts_with("IRB"),
                "White" => code.starts_with("IRA"), "Black 2" => code.starts_with("IRE"),
                "White 2" => code.starts_with("IRD"), _ => false,
            };
            if !matches { return Err(format!("The Nintendo DS game code {code} does not identify {game} (title: {title}).")); }
            return Ok("nds");
        }
        if adapter.kind == EmulatorKind::Eden {
            // Encrypted: only the kind of file can be checked. What the game saves is what proves it.
            let mut header = [0u8; 0x160];
            std::fs::File::open(path).and_then(|mut f| f.read_exact(&mut header)).map_err(|e| format!("Could not read the Switch game file: {e}"))?;
            return eden::format_of(&header).ok_or_else(|| "That is not a Switch .nsp or .xci game file.".into());
        }
        if adapter.kind == EmulatorKind::Azahar {
            let rom = read_3ds(path)?;
            if azahar::game_for(rom.title) != Some(game) {
                return Err(format!("That game file is not {game}."));
            }
            return Ok(rom.format);
        }
        if adapter.kind == EmulatorKind::Dolphin {
            let disc = read_disc(path)?;
            if dolphin::game_for(&disc.code) != Some(game) {
                return Err(format!("That disc is not {game}."));
            }
            return Ok(disc.format);
        }
    }
    let (expected, code): (&'static str, Option<&[u8]>) = match game {
        "FireRed" => ("gba", Some(b"BPR")),
        "LeafGreen" => ("gba", Some(b"BPG")),
        "Emerald" => ("gba", Some(b"BPE")),
        "Ruby" => ("gba", Some(b"AXV")),
        "Sapphire" => ("gba", Some(b"AXP")),
        "Red" | "Blue" | "Yellow" => ("gb", None),
        "Gold" | "Silver" | "Crystal" => ("gbc", None),
        _ => return Err(format!("Atlas can’t play {game} yet.")),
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

fn read_disc(path: &Path) -> Result<dolphin::Disc, String> {
    let mut header = [0u8; 0x160];
    let mut file = std::fs::File::open(path).map_err(|e| format!("Could not read the GameCube disc header: {e}"))?;
    file.read_exact(&mut header).map_err(|e| format!("Could not read the GameCube disc header: {e}"))?;
    dolphin::disc_in(&mut file, &header).ok_or_else(|| "That is not a Pokémon Colosseum or XD disc image.".into())
}

/// Runs Dolphin on the disc where it is (a disc image is large and never written to), with the
/// session's own memory card.
async fn launch_dolphin(emulator: &Path, prefix: &[String], source: &Path, folder: &Path, data: &Path) -> Result<(), String> {
    let user = dolphin::user_folder(data)?;
    let mut command = crate::host_env::tokio_command(emulator);
    if let [run, app] = prefix {
        // The flatpak sandbox must be allowed to see the session, Atlas's Dolphin folder and the disc.
        command.arg(run).arg(format!("--filesystem={}", folder.display())).arg(format!("--filesystem={}", user.display()));
        if let Some(discs) = source.parent() { command.arg(format!("--filesystem={}:ro", discs.display())); }
        command.arg(app);
    }
    command.args(dolphin::args(source, folder, &user)?).current_dir(folder);
    match command.status().await {
        Err(error) => Err(format!("Dolphin could not be started: {error}")),
        Ok(status) if !status.success() => Err("Dolphin exited unsuccessfully. The session’s memory card is kept for explicit recovery.".into()),
        Ok(_) => Ok(()),
    }
}

fn read_3ds(path: &Path) -> Result<azahar::Rom, String> {
    let mut file = std::fs::File::open(path).map_err(|e| format!("The game file could not be opened: {e}"))?;
    azahar::inspect(&mut file)
}

/// Runs a private Azahar on the game where it is, with the playthrough's SD card.
async fn launch_azahar(emulator: &Path, prefix: &[String], source: &Path, card: &Path, data: &Path) -> Result<(), String> {
    let (installed, data_folder) = (emulator.to_path_buf(), data.to_path_buf());
    // The first launch copies the application, which takes a moment.
    let (program, home) = tauri::async_runtime::spawn_blocking(move || azahar::runtime(&data_folder, &installed))
        .await.map_err(|e| e.to_string())??;
    azahar::point_at(&home, card)?;
    let mut command = crate::host_env::tokio_command(program);
    if let [run, app] = prefix {
        // The flatpak sandbox must see Atlas's Azahar folder, the card and the game, and start in the folder.
        command.arg(run).arg(format!("--cwd={}", home.display())).arg(format!("--filesystem={}", home.display()))
            .arg(format!("--filesystem={}", card.display()));
        if let Some(games) = source.parent() { command.arg(format!("--filesystem={}:ro", games.display())); }
        command.arg(app);
    }
    command.args(AZAHAR.args(source, card)).current_dir(&home);
    match command.status().await {
        Err(error) => Err(format!("Azahar could not be started: {error}")),
        Ok(status) if !status.success() => Err("Azahar exited unsuccessfully. The session is kept for explicit recovery.".into()),
        Ok(_) => Ok(()),
    }
}

/// Runs Atlas's private Eden. With no game it opens Eden by itself, for the player's setup.
async fn launch_eden(emulator: &Path, source: Option<&Path>, card: &Path, data: &Path) -> Result<(), String> {
    let (installed, data_folder) = (emulator.to_path_buf(), data.to_path_buf());
    let (program, home) = tauri::async_runtime::spawn_blocking(move || eden::runtime(&data_folder, &installed))
        .await.map_err(|e| e.to_string())??;
    eden::point_at(data, card)?;
    let mut command = crate::host_env::tokio_command(program);
    if let Some(source) = source { command.args(EDEN.args(source, card)); }
    match command.current_dir(&home).status().await {
        Err(error) => Err(format!("Eden could not be started: {error}")),
        Ok(status) if !status.success() => Err("Eden exited unsuccessfully. The session is kept for explicit recovery.".into()),
        Ok(_) => Ok(()),
    }
}

/// What Atlas's Eden still needs before it can play.
#[tauri::command]
pub fn eden_status(backend: tauri::State<'_, Backend>) -> Value {
    let status = eden::status(&backend.directory);
    // Eden v0.2.1's CPU recompiler can crash with multicore emulation on Apple Silicon
    // (eden-emulator/Issue-Reports#636), so the page says how to turn it off. Atlas leaves the setting alone.
    json!({"keys": status.keys, "firmware": status.firmware, "profile": status.profile,
        "appleSilicon": cfg!(all(target_os = "macos", target_arch = "aarch64"))})
}
/// The player picks their own prod.keys; the page never sees a path or a key.
#[tauri::command]
pub async fn import_eden_keys(backend: tauri::State<'_, Backend>) -> Result<bool, String> {
    let Some(file) = rfd::AsyncFileDialog::new().set_title("Choose prod.keys from your own console").pick_file().await else { return Ok(false) };
    let _running = backend.playing.try_lock().map_err(|_| "Quit the running game first.")?;
    eden::import_keys(&backend.directory, file.path())?;
    Ok(true)
}
#[tauri::command]
pub async fn import_eden_firmware(backend: tauri::State<'_, Backend>, zip: Option<bool>) -> Result<bool, String> {
    let zip = zip == Some(true);
    let dialog = rfd::AsyncFileDialog::new();
    // System dialogs can't offer "a folder or a .zip" at once, so the page asks which.
    let chosen = if zip {
        dialog.set_title("Choose a .zip of the firmware from your own console").add_filter("Zip", &["zip"]).pick_file().await
    } else {
        dialog.set_title("Choose the folder of firmware files from your own console").pick_folder().await
    };
    let Some(chosen) = chosen else { return Ok(false) };
    let _running = backend.playing.try_lock().map_err(|_| "Quit the running game first.")?;
    let (data, chosen) = (backend.directory.clone(), chosen.path().to_path_buf());
    let import = if zip { eden::import_firmware_zip } else { eden::import_firmware };
    tauri::async_runtime::spawn_blocking(move || import(&data, &chosen)).await.map_err(|e| e.to_string())??;
    Ok(true)
}
/// Opens Atlas's Eden without a game: to make its profile, map controls or install a game update.
#[tauri::command]
pub async fn open_eden(backend: tauri::State<'_, Backend>) -> Result<(), String> {
    let (emulator, _) = EDEN.discover(&backend.directory).ok_or("Eden is not installed.")?;
    let _running = backend.playing.try_lock().map_err(|_| "A game is already running.")?;
    // Saves made while setting up go to a folder of their own, never into a playthrough.
    launch_eden(&emulator, None, &backend.directory.join("emulators/eden/setup-saves"), &backend.directory).await
}

/// Emulators that keep saves on a card of their own: bring what they wrote back to `game.sav`.
/// Each does nothing for a session that is not its own.
fn bring_back(session: &Path) -> Result<(), String> {
    dolphin::collect(session)?;
    azahar::collect(session)?;
    eden::collect(session)
}
/// The session's save has been accepted into Atlas.
fn accepted(session: &Path) {
    dolphin::clear(session);
    azahar::release(session);
    eden::release(session);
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
pub fn emulator_status(backend: tauri::State<'_, Backend>) -> Value {
    json!({"available": MGBA.discover(&backend.directory).is_some(), "name": "mGBA",
        "adapters": (ADAPTERS.iter().map(|a| json!({
            "name": a.name, "available": a.discover(&backend.directory).is_some(),
            "consoles": a.consoles, "extensions": a.extensions, "nativeSaveExtension": a.save_extension,
            "sessionVerified": a.kind == EmulatorKind::Mgba,
            "path": a.discover(&backend.directory).map(|(p, args)| if args.is_empty() { p.display().to_string() } else { "Flatpak".into() }),
            "installation": "manual", "shutdown": "exit emulator normally after saving in game"
        })).collect::<Vec<_>>())})
}

/// Official download pages and Flathub ids. Downloads themselves are pinned in `emulator_install`.
const DOWNLOADS: [(&str, &str, &str, &str); 5] = [
    ("mGBA", "https://mgba.io/downloads.html", "io.mgba.mGBA", "Game Boy, Game Boy Color and Game Boy Advance: Red to Crystal, Ruby to Emerald."),
    ("melonDS", "https://melonds.kuribo64.net/downloads.php", "net.kuribo64.melonDS", "Nintendo DS: Diamond to Black 2 and White 2. Experimental in Atlas."),
    ("Dolphin", "https://dolphin-emu.org/download/", "org.DolphinEmu.dolphin-emu", "GameCube: Pokémon Colosseum and XD. Experimental in Atlas."),
    ("Azahar", "https://azahar-emu.org/", "org.azahar_emu.Azahar", "Nintendo 3DS: X to Ultra Moon, from your own decrypted game files. Experimental in Atlas."),
    // No page link: Atlas offers only the pinned download.
    ("Eden", "", "", "Nintendo Switch: Let's Go to Legends: Z-A, with keys and firmware from your own console. Experimental in Atlas."),
];
pub(crate) fn download_page(name: &str) -> Option<&'static str> {
    DOWNLOADS.iter().find(|d| d.0 == name && !d.1.is_empty()).map(|d| d.1)
}

/// What the setup flow shows for each emulator: what it is for, whether Atlas finds it, where to get it,
/// and how Atlas runs it. Claims stay at what the code does; gameplay verification is reported separately.
pub(crate) fn setup_report(directory: &Path) -> Vec<Value> {
    ADAPTERS.iter().map(|a| {
        let (_, url, flatpak, purpose) = DOWNLOADS.iter().find(|d| d.0 == a.name).copied().unwrap_or_default();
        let found = a.discover(directory);
        let (controller, isolation) = match a.kind {
            EmulatorKind::Mgba => ("Uses the controls you set in mGBA itself.",
                "Uses your own mGBA settings; Atlas only points its save folder at the session."),
            EmulatorKind::MelonDs => ("Each session starts from melonDS's default controls; map a controller in melonDS's own settings during play (not kept between sessions yet).",
                "Private settings per session: Atlas never reads or changes your own melonDS settings."),
            EmulatorKind::Dolphin => ("Starts from Dolphin's default controls. Map a controller once in the Dolphin window Atlas opens; it is kept for Atlas sessions. Quit Dolphin when you finish.",
                "Atlas has its own Dolphin settings folder and a memory card per session: your own Dolphin settings and cards are never read or changed."),
            EmulatorKind::Azahar => ("Starts from Azahar's default controls. Map a controller once in the Azahar window Atlas opens; it is kept for Atlas sessions. Quit Azahar when you finish.",
                "Atlas runs its own copy of Azahar with its own settings and an SD card per playthrough: your own Azahar settings and saves are never read or changed. Atlas holds no keys; game files must already be decrypted."),
            EmulatorKind::Eden => ("Starts from Eden's default controls. Open Eden from Settings to map a controller; it is kept for Atlas sessions. Quit Eden when you finish.",
                "Atlas runs its own copy of Eden with its own settings and a save folder per playthrough. In Settings > Emulation, add prod.keys and firmware from your own console: Atlas copies them into that private Eden and never shares them."),
        };
        json!({
            "name": a.name, "purpose": purpose, "consoles": a.consoles, "extensions": a.extensions,
            "available": found.is_some(),
            "path": found.as_ref().map(|(p, args)| if args.is_empty() { p.display().to_string() } else { "Flatpak".into() }),
            "located": chosen_path(directory, a.name).is_some(),
            "downloadUrl": url, "flatpak": flatpak,
            "downloadable": true,
            // Every adapter asks for fullscreen.
            "fullscreen": true,
            "controller": controller, "isolation": isolation,
            // Only the owner's FireRed round trip on macOS (2026-11-27) is gameplay evidence so far.
            "gameplayVerifiedOn": if a.kind == EmulatorKind::Mgba { vec!["macOS"] } else { Vec::<&str>::new() },
        })
    }).collect()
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

/// Lets the user point Atlas at mGBA or melonDS installed anywhere. Atlas only records the location.
#[tauri::command]
pub async fn locate_emulator(backend: tauri::State<'_, Backend>, name: String) -> Result<bool, String> {
    let adapter = ADAPTERS.iter().find(|a| a.name == name).ok_or("Atlas has no emulator by that name.")?;
    let mut dialog = rfd::AsyncFileDialog::new().set_title(format!("Locate {}", adapter.name));
    if cfg!(target_os = "macos") { dialog = dialog.add_filter(adapter.name, &["app"]).set_directory("/Applications"); }
    let Some(file) = dialog.pick_file().await else { return Ok(false) };
    let chosen = file.path().to_path_buf();
    located_executable(&chosen, adapter.name)?;
    remember_location(&backend.directory, adapter.name, &chosen)?;
    Ok(true)
}
/// Records where an emulator is, after checking it is that emulator. Used by Locate… and by downloads.
pub(crate) fn remember_location(directory: &Path, name: &str, chosen: &Path) -> Result<(), String> {
    located_executable(chosen, name)?;
    let path = directory.join("device-config/emulators.json");
    let mut all: BTreeMap<String, String> = fs::read(&path).ok().and_then(|t| serde_json::from_slice(&t).ok()).unwrap_or_default();
    all.insert(name.to_owned(), chosen.to_str().ok_or("That folder name is not supported.")?.to_owned());
    fs::create_dir_all(path.parent().unwrap()).map_err(|e| e.to_string())?;
    let temporary = path.with_extension("tmp");
    fs::write(&temporary, serde_json::to_vec_pretty(&all).map_err(|e| e.to_string())?).map_err(|e| e.to_string())?;
    fs::rename(temporary, path).map_err(|e| e.to_string())
}
pub(crate) fn is_available(directory: &Path, name: &str) -> bool {
    ADAPTERS.iter().any(|a| a.name == name && a.discover(directory).is_some())
}

/// The frontend names only a save; the game file comes from the system dialog.
#[tauri::command]
pub async fn choose_rom(backend: tauri::State<'_, Backend>, save_id: String) -> Result<bool, String> {
    let game = game_name(&backend, &save_id).await?;
    let adapter = adapter_for(&game).ok_or(format!("Atlas cannot launch {game} yet."))?;
    let Some(file) = rfd::AsyncFileDialog::new()
        .set_title(format!("Choose your {game} game file"))
        .add_filter(adapter.name, adapter.extensions)
        .pick_file()
        .await
    else {
        return Ok(false);
    };
    check_rom(file.path(), &game)?;
    // The chosen file also joins the library, as on iPhone. A library that already holds another file of
    // this game keeps it (one file per game); the save still plays from the one chosen here.
    let chosen = file.path().to_path_buf();
    if let Ok(Ok(entry)) = tauri::async_runtime::spawn_blocking(move || crate::game_library::inspect(&chosen)).await {
        let _guard = backend.gate.lock().await;
        let _ = crate::game_library::register(&backend.directory, entry);
    }
    let mut games = load_games(&backend.directory);
    let path = file.path().to_str().ok_or("That folder name is not supported.")?.to_owned();
    games.entry(save_id).or_default().path = path;
    store_games(&backend.directory, &games)?;
    Ok(true)
}

/// Links a managed save to the game file it plays from.
pub(crate) fn link(directory: &Path, save_id: &str, rom: &Path) -> Result<(), String> {
    let mut games = load_games(directory);
    let entry = games.entry(save_id.to_owned()).or_default();
    entry.path = rom.to_str().ok_or("That folder name is not supported.")?.to_owned();
    entry.last_played = SystemTime::now().duration_since(UNIX_EPOCH).ok().map(|d| d.as_millis() as u64);
    store_games(directory, &games)
}
/// Whether a save named for `save_game` ("X", or a pair such as "FireRed / LeafGreen") is for the game `game`.
pub(crate) fn same_game(save_game: &str, game: &str) -> bool {
    let plain = |t: &str| t.chars().filter(char::is_ascii_alphanumeric).collect::<String>().to_ascii_lowercase();
    let game = plain(game);
    // Names differ a little between PKHeX and Atlas ("XD" and "XD: Gale of Darkness"), so a shared start counts.
    save_game.split('/').map(plain).any(|s| !s.is_empty() && (s == game || game.starts_with(&s) || s.starts_with(&game)))
}

/// Links every save that plays from no game file yet to the one library game for the same game. When the library holds
/// two files for that game, or none, the save is left for the player to choose. Returns how many were linked.
pub(crate) fn link_unlinked(directory: &Path, state: &Value) -> Result<usize, String> {
    let linked = load_games(directory);
    let library = crate::game_library::read(directory)?;
    let mut count = 0;
    for save in state["saves"].as_array().into_iter().flatten() {
        let (Some(id), Some(game)) = (save["id"].as_str(), save["game"].as_str()) else { continue };
        if linked.get(id).is_some_and(|g| !g.path.is_empty()) { continue; }
        let matching: Vec<_> = library.iter().filter(|g| g.pokemon_game().is_some_and(|name| same_game(game, name))).collect();
        if let [only] = matching.as_slice() { link(directory, id, only.path())?; count += 1; }
    }
    Ok(count)
}

/// A file's real location, or the recorded path when the file has been moved or its drive is away.
fn located(path: &Path) -> PathBuf {
    path.canonicalize().unwrap_or_else(|_| path.to_path_buf())
}

/// Managed saves already linked to this game file. A missing file keeps its saves, so the game is not listed twice.
pub(crate) fn saves_using(directory: &Path, rom: &Path) -> Vec<String> {
    let rom = located(rom);
    load_games(directory).into_iter()
        .filter(|(_, g)| !g.path.is_empty() && located(Path::new(&g.path)) == rom)
        .map(|(id, _)| id).collect()
}

/// The library's file for a game moved from `old` to `new`: saves that played from it follow.
pub(crate) fn repoint(directory: &Path, old: &Path, new: &Path) -> Result<(), String> {
    let new = new.to_str().ok_or("That folder name is not supported.")?;
    let mut games = load_games(directory);
    let moved = saves_using(directory, old);
    if moved.is_empty() { return Ok(()); }
    for id in moved {
        if let Some(game) = games.get_mut(&id) { game.path = new.to_owned(); }
    }
    store_games(directory, &games)
}

/// Copies the game into the session folder and runs it until the emulator quits.
/// The emulator writes its native save as game.sav in that folder.
async fn launch(adapter: EmulatorAdapter, emulator: &Path, prefix: &[String], source: &Path, folder: &Path, game: &str, extension: &str) -> Result<(), String> {
    let rom = folder.join(format!("game.{extension}"));
    if adapter.kind == EmulatorKind::MelonDs {
        // Every session gets a private melonDS configuration; the user's own settings are never read or changed.
        std::fs::copy(source, &rom).map_err(|e| format!("The game file could not be copied: {e}"))?;
        check_rom(&rom, game)?;
        let runtime = folder.join("runtime");
        let mut command = if cfg!(target_os = "macos") {
            melonds_config(folder)?;
            let bundle = emulator.parent().and_then(Path::parent).and_then(Path::parent)
                .filter(|p| p.extension().is_some_and(|e| e == "app"))
                .ok_or("melonDS must be installed as a macOS application bundle.")?;
            let isolated_bundle = runtime.join("melonDS.app");
            let copied = crate::host_env::tokio_command("/usr/bin/ditto")
                .arg(bundle).arg(&isolated_bundle).status().await.map_err(|e| e.to_string())?;
            if !copied.success() { return Err("Could not prepare the private melonDS runtime. Session retained for recovery.".into()); }
            crate::host_env::tokio_command(isolated_bundle.join("Contents/MacOS/melonDS"))
        } else if cfg!(windows) {
            // A private copy of the program with a portable folder beside it. Portable builds read the
            // program's own folder instead, so the configuration is written to both.
            melonds_config(folder)?;
            melonds_config_in(folder, &runtime)?;
            let private = runtime.join("melonDS.exe");
            std::fs::copy(emulator, &private).map_err(|e| format!("Could not prepare the private melonDS runtime: {e}"))?;
            crate::host_env::tokio_command(private)
        } else {
            // Linux and Steam Deck: melonDS keeps its settings in XDG_CONFIG_HOME/melonDS.
            let config_home = runtime.join("config");
            melonds_config_in(folder, &config_home.join("melonDS"))?;
            let mut command = crate::host_env::tokio_command(emulator);
            if let [run, app] = prefix {
                command.arg(run).arg(format!("--filesystem={}", folder.display()))
                    .arg(format!("--env=XDG_CONFIG_HOME={}", config_home.display())).arg(app);
            } else {
                command.env("XDG_CONFIG_HOME", &config_home);
            }
            command
        };
        if cfg!(target_os = "macos") || cfg!(windows) { command.args(prefix); }
        command.args(adapter.args(&rom, folder)).current_dir(folder);
        // melonDS writes the save about two seconds after the game does, and again as it closes.
        return match command.status().await {
            Err(error) => Err(format!("melonDS could not be started: {error}")),
            Ok(status) if !status.success() => Err("melonDS exited unsuccessfully. The session save is retained for explicit recovery.".into()),
            Ok(_) => Ok(()),
        };
    }
    let launched = match std::fs::copy(source, &rom) {
        Ok(_) => {
            let mut command = crate::host_env::tokio_command(emulator);
            if let [run, app] = prefix {
                // The flatpak sandbox must be allowed to see the session folder.
                command.arg(run).arg(format!("--filesystem={}", folder.display())).arg(app);
            }
            command.args(adapter.args(&rom, folder)).status().await
                .map(|_| ()).map_err(|e| format!("mGBA could not be started: {e}"))
        }
        Err(e) => Err(format!("The game file could not be copied: {e}")),
    };
    let _ = std::fs::remove_file(&rom);
    launched
}

/// Runs the game until the emulator quits, then brings the save back.
#[tauri::command]
pub async fn play(backend: tauri::State<'_, Backend>, save_id: String) -> Result<Value, String> {
    let game = game_name(&backend, &save_id).await?;
    let adapter = *adapter_for(&game).ok_or(format!("Atlas cannot launch {game} yet."))?;
    let (emulator, prefix) = adapter.discover(&backend.directory).ok_or(format!("{} is not installed.", adapter.name))?;
    let source = load_games(&backend.directory)
        .get(&save_id)
        .map(|g| PathBuf::from(&g.path))
        .ok_or("Choose the game file first.")?;
    let extension = check_rom(&source, &game)?;
    let disc = if adapter.kind == EmulatorKind::Dolphin { Some(read_disc(&source)?) } else { None };
    let cartridge = if adapter.kind == EmulatorKind::Azahar { Some(read_3ds(&source)?) } else { None };
    let _running = backend.playing.try_lock().map_err(|_| "A game is already running.")?;
    if adapter.kind == EmulatorKind::Eden { eden::ready(&backend.directory)?; }

    let session = call(&backend, "session_start", json!({"saveId": save_id})).await?;
    let folder = PathBuf::from(session["folder"].as_str().ok_or("The game session could not be prepared.")?);
    let card = if adapter.kind == EmulatorKind::Eden { eden::card_for(&backend.directory, &save_id) }
        else { azahar::card_for(&backend.directory, &save_id) };
    let prepared = match (&disc, &cartridge) {
        (Some(disc), _) => dolphin::prepare(&folder, &disc.code),
        (_, Some(rom)) => azahar::prepare(&folder, &card, rom.title),
        _ if adapter.kind == EmulatorKind::Eden => eden::prepare(&backend.directory, &folder, &card, Some(&game)),
        _ => Ok(()),
    };
    if let Err(error) = prepared {
        // Nothing ran and the session save is untouched, so the session closes as unchanged.
        call(&backend, "session_finish", json!({"saveId": save_id})).await?;
        return Err(error);
    }
    let launched = match adapter.kind {
        EmulatorKind::Dolphin => launch_dolphin(&emulator, &prefix, &source, &folder, &backend.directory).await,
        EmulatorKind::Azahar => launch_azahar(&emulator, &prefix, &source, &card, &backend.directory).await,
        EmulatorKind::Eden => launch_eden(&emulator, Some(&source), &card, &backend.directory).await,
        _ => launch(adapter, &emulator, &prefix, &source, &folder, &game, extension).await,
    };
    // Other emulators' failures keep the session open for explicit recovery; mGBA's save is always checked.
    if adapter.kind != EmulatorKind::Mgba { launched.clone()?; }
    bring_back(&folder)?;
    let mut games = load_games(&backend.directory);
    if let Some(entry) = games.get_mut(&save_id) {
        entry.last_played = SystemTime::now().duration_since(UNIX_EPOCH).ok().map(|d| d.as_millis() as u64);
        store_games(&backend.directory, &games)?;
    }
    // Always settle the session: whatever the emulator saved is checked, never assumed.
    let result = call(&backend, "session_finish", json!({"saveId": save_id})).await?;
    if result["outcome"] != "refused" { accepted(&folder); }
    launched.map(|_| result)
}

/// Starts a game from the library with no save. Whatever the game saves comes back as an
/// import review; nothing is added to Atlas until the user confirms it.
#[tauri::command]
pub async fn play_new(backend: tauri::State<'_, Backend>, game_id: String) -> Result<Value, String> {
    let registered = crate::game_library::find(&backend.directory, &game_id)?;
    let game = registered.pokemon_game().ok_or("Atlas doesn’t recognise this game yet.")?;
    let adapter = *adapter_for(game).ok_or(format!("Atlas cannot launch {game} yet."))?;
    let (emulator, prefix) = adapter.discover(&backend.directory).ok_or(format!("{} is not installed.", adapter.name))?;
    let source = registered.path().to_path_buf();
    let extension = check_rom(&source, game)?;
    let _running = backend.playing.try_lock().map_err(|_| "A game is already running.")?;
    if adapter.kind == EmulatorKind::Eden { eden::ready(&backend.directory)?; }
    let started = SystemTime::now().duration_since(UNIX_EPOCH).map(|d| d.as_millis()).unwrap_or(0);
    let folder = backend.directory.join("new-games").join(format!("{}-{started}", &registered.id()[..12]));
    fs::create_dir_all(&folder).map_err(|e| format!("The new game folder could not be created: {e}"))?;
    if adapter.kind == EmulatorKind::Dolphin {
        let disc = read_disc(&source)?;
        dolphin::prepare(&folder, &disc.code)?;
        launch_dolphin(&emulator, &prefix, &source, &folder, &backend.directory).await?;
        dolphin::collect(&folder)?;
    } else if adapter.kind == EmulatorKind::Azahar {
        let card = folder.join("sdmc");
        azahar::prepare(&folder, &card, read_3ds(&source)?.title)?;
        launch_azahar(&emulator, &prefix, &source, &card, &backend.directory).await?;
        azahar::collect(&folder)?;
    } else if adapter.kind == EmulatorKind::Eden {
        let card = folder.join("switch");
        eden::prepare(&backend.directory, &folder, &card, None)?;
        launch_eden(&emulator, Some(&source), &card, &backend.directory).await?;
        eden::collect(&folder)?;
    } else {
        launch(adapter, &emulator, &prefix, &source, &folder, game, extension).await?;
    }
    let _ = fs::remove_dir_all(folder.join("runtime"));
    let save = folder.join("game.sav");
    if !fs::metadata(&save).is_ok_and(|m| m.is_file() && m.len() > 0) || is_blank(&save) {
        let _ = fs::remove_dir_all(&folder);
        return Ok(json!({"outcome": "none"}));
    }
    // The played file stays in Atlas's data folder whatever the user decides.
    let save_name = crate::new_games::save_name(registered.console(), game);
    let review = crate::stage_import(&backend, save, save_name, Some(source)).await?;
    Ok(json!({"outcome": "saved", "import": review}))
}

/// Save memory the game never wrote: still erased flash (0xFF) or zeroed SRAM (as on iPhone).
fn is_blank(save: &Path) -> bool {
    // No real save is anywhere near this large and uniform; larger files are left for the host to judge.
    if !fs::metadata(save).is_ok_and(|m| m.len() <= 16 * 1024 * 1024) { return false; }
    fs::read(save).is_ok_and(|b| b.iter().all(|&v| v == 0xFF) || b.iter().all(|&v| v == 0))
}

/// For a session left open by a crash, or one whose save was refused.
#[tauri::command]
pub async fn finish_session(backend: tauri::State<'_, Backend>, save_id: String) -> Result<Value, String> {
    let _running = backend.playing.try_lock().map_err(|_| "Quit the running game first.")?;
    let folder = session_folder(&backend.directory, &save_id)?;
    bring_back(&folder)?;
    let result = call(&backend, "session_finish", json!({"saveId": save_id})).await?;
    if result["outcome"] != "refused" { accepted(&folder); }
    Ok(result)
}
/// Where the host keeps a save's session. Only a save id can name one.
fn session_folder(data: &Path, save_id: &str) -> Result<PathBuf, String> {
    if save_id.is_empty() || !save_id.bytes().all(|b| b.is_ascii_hexdigit() || b == b'-') {
        return Err("That save no longer exists.".into());
    }
    Ok(data.join("sessions").join(save_id))
}
#[tauri::command]
pub async fn discard_session(backend: tauri::State<'_, Backend>, save_id: String) -> Result<Value, String> {
    let _running = backend.playing.try_lock().map_err(|_| "Quit the running game first.")?;
    // Keep the played save with the discarded session if it can be told apart; the card stays either way.
    let folder = session_folder(&backend.directory, &save_id)?;
    let _ = bring_back(&folder);
    let state = call(&backend, "session_discard", json!({"saveId": save_id})).await?;
    dolphin::set_aside(&folder)?;
    azahar::release(&folder);
    eden::release(&folder);
    Ok(state)
}

#[cfg(test)]
mod tests {
    use super::*;

    fn checksum_nds(bytes: &mut [u8]) {
        let mut crc = 0xffffu16;
        for &byte in &bytes[..0x15e] {
            crc ^= byte as u16;
            for _ in 0..8 { crc = if crc & 1 != 0 { (crc >> 1) ^ 0xa001 } else { crc >> 1 }; }
        }
        bytes[0x15e..0x160].copy_from_slice(&crc.to_le_bytes());
    }

    #[test]
    fn a_located_melonds_is_found_and_anything_else_refused() {
        let root = std::env::temp_dir().join(format!("atlas-locate-{}", std::process::id()));
        let bundle = root.join("Somewhere/melonDS.app");
        std::fs::create_dir_all(bundle.join("Contents/MacOS")).unwrap();
        std::fs::write(bundle.join("Contents/MacOS/melonDS"), b"x").unwrap();
        assert_eq!(located_executable(&bundle, "melonDS").unwrap(), bundle.join("Contents/MacOS/melonDS"));
        let program = root.join("melonDS-x86_64.AppImage");
        std::fs::write(&program, b"x").unwrap();
        assert!(located_executable(&program, "melonDS").is_ok());
        std::fs::write(root.join("mGBA"), b"x").unwrap();
        assert!(located_executable(&root.join("mGBA"), "melonDS").is_err());
        assert!(located_executable(&root.join("Empty.app"), "melonDS").is_err());
        // A chosen location is read back by name; nothing chosen means the standard places.
        assert!(chosen_path(&root, "melonDS").is_none());
        std::fs::create_dir_all(root.join("device-config")).unwrap();
        std::fs::write(root.join("device-config/emulators.json"), format!("{{\"melonDS\": {:?}}}", bundle.to_str().unwrap())).unwrap();
        assert_eq!(chosen_path(&root, "melonDS"), Some(bundle.clone()));
        assert_eq!(MELONDS.discover(&root).unwrap().0, bundle.join("Contents/MacOS/melonDS"));
        // mGBA can be located the same way, and melonDS is not accepted as mGBA.
        let mgba = root.join("Elsewhere/mGBA.app");
        std::fs::create_dir_all(mgba.join("Contents/MacOS")).unwrap();
        std::fs::write(mgba.join("Contents/MacOS/mGBA"), b"x").unwrap();
        assert!(located_executable(&mgba, "mGBA").is_ok());
        assert!(located_executable(&bundle, "mGBA").is_err());
        std::fs::write(root.join("device-config/emulators.json"), format!("{{\"mGBA\": {:?}}}", mgba.to_str().unwrap())).unwrap();
        assert_eq!(MGBA.discover(&root).unwrap().0, mgba.join("Contents/MacOS/mGBA"));
        std::fs::remove_dir_all(root).unwrap();
    }
    #[test]
    fn linux_melonds_settings_stay_inside_the_session() {
        let root = std::env::temp_dir().join(format!("atlas-xdg-{}", std::process::id()));
        let config = melonds_config_in(&root, &root.join("runtime/config/melonDS")).unwrap();
        let text = std::fs::read_to_string(config.join("melonDS.toml")).unwrap();
        assert!(text.starts_with("[Instance0]"));
        assert!(text.contains(&serde_json::to_string(&root.to_string_lossy()).unwrap()));
        assert!(config.starts_with(&root));
        std::fs::remove_dir_all(root).unwrap();
    }
    #[test]
    fn only_untouched_save_memory_is_blank() {
        let file = std::env::temp_dir().join(format!("atlas-blank-{}", std::process::id()));
        for (bytes, blank) in [(vec![0xFF; 64], true), (vec![0; 64], true), (vec![0xFF, 0, 1], false)] {
            fs::write(&file, bytes).unwrap();
            assert_eq!(is_blank(&file), blank);
        }
        fs::remove_file(file).unwrap();
    }

    #[test]
    fn saves_match_their_game_by_name() {
        assert!(same_game("FireRed / LeafGreen", "LeafGreen"));
        assert!(same_game("XD", "XD: Gale of Darkness"));
        assert!(same_game("X", "X"));
        assert!(!same_game("Y", "X"));
        assert!(!same_game("Emerald", "Ruby"));
    }

    #[test]
    fn a_new_playthrough_links_its_save_to_the_game_file() {
        let root = std::env::temp_dir().join(format!("atlas-link-{}", std::process::id()));
        std::fs::create_dir_all(&root).unwrap();
        let rom = root.join("emerald.gba");
        std::fs::write(&rom, b"rom").unwrap();
        assert!(saves_using(&root, &rom).is_empty());
        link(&root, "s1", &rom).unwrap();
        assert_eq!(saves_using(&root, &rom), vec!["s1".to_string()]);
        assert!(load_games(&root)["s1"].last_played.is_some());
        // A different file with the same name elsewhere is not the same game file.
        let other = root.join("copy");
        std::fs::create_dir_all(&other).unwrap();
        std::fs::write(other.join("emerald.gba"), b"rom").unwrap();
        assert!(saves_using(&root, &other.join("emerald.gba")).is_empty());
        std::fs::remove_dir_all(root).unwrap();
    }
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
        assert!(check_rom(&rom, "Platinum").is_err());
        assert!(check_rom(&rom, "Red").is_err());
        assert_eq!(check_rom(&rom, "FireRed / LeafGreen").unwrap(), "gba");
        assert!(check_rom(&rom, "Ruby / Sapphire").is_err());
        std::fs::remove_dir_all(root).unwrap();
    }

    #[test]
    fn melon_ds_identifies_rom_from_header_not_filename() {
        let root = std::env::temp_dir().join(format!("atlas-nds-test-{}", std::process::id()));
        std::fs::create_dir_all(&root).unwrap();
        let mut bytes = vec![0u8; 0x200];
        bytes[0..12].copy_from_slice(b"POKEMON PLAT");
        bytes[12..16].copy_from_slice(b"CPUE");
        bytes[0x20..0x24].copy_from_slice(&0x160u32.to_le_bytes());
        bytes[0x2c..0x30].copy_from_slice(&0x20u32.to_le_bytes());
        bytes[0x30..0x34].copy_from_slice(&0x180u32.to_le_bytes());
        bytes[0x3c..0x40].copy_from_slice(&0x20u32.to_le_bytes());
        checksum_nds(&mut bytes);
        let rom = root.join("anything.nds"); std::fs::write(&rom, &bytes).unwrap();
        assert_eq!(check_rom(&rom, "Platinum").unwrap(), "nds");
        assert!(check_rom(&rom, "Diamond").is_err());
        assert!(MELONDS.extensions.contains(&"nds"));
        bytes[0] ^= 1;
        std::fs::write(&rom, &bytes).unwrap();
        assert!(check_rom(&rom, "Platinum").unwrap_err().contains("checksum"));
        checksum_nds(&mut bytes);
        std::fs::write(&rom, &bytes[..0x180]).unwrap();
        assert!(check_rom(&rom, "Platinum").unwrap_err().contains("truncated"));
        std::fs::remove_dir_all(root).unwrap();
    }

    #[test]
    fn adapters_preserve_paired_saves_and_mgba_arguments() {
        assert_eq!(adapter_for("FireRed / LeafGreen").unwrap().kind, EmulatorKind::Mgba);
        assert_eq!(adapter_for("HeartGold / SoulSilver").unwrap().kind, EmulatorKind::MelonDs);
        assert!(adapter_for("Emerald / Platinum").is_none());
        assert_eq!(MGBA.args(Path::new("/session/game.gba"), Path::new("/session")),
            vec!["-f", "-C", "savegamePath=/session", "/session/game.gba"]);
        assert_eq!(MELONDS.args(Path::new("/session/game.nds"), Path::new("/session")),
            vec!["-f", "/session/game.nds"]);
    }

    #[test]
    fn azahar_plays_only_the_game_that_matches_the_save() {
        let root = std::env::temp_dir().join(format!("atlas-3ds-rom-{}", std::process::id()));
        std::fs::create_dir_all(&root).unwrap();
        let rom = root.join("x.3ds");
        std::fs::write(&rom, azahar::tests::rom(0x0004_0000_0005_5D00, true)).unwrap();
        assert_eq!(adapter_for("X").unwrap().kind, EmulatorKind::Azahar);
        assert_eq!(check_rom(&rom, "X").unwrap(), "cci");
        assert!(check_rom(&rom, "Y").unwrap_err().contains("not Y"));
        let app = root.join("Azahar.app");
        std::fs::create_dir_all(app.join("Contents/MacOS")).unwrap();
        std::fs::write(app.join("Contents/MacOS/azahar"), b"x").unwrap();
        assert!(located_executable(&app, "Azahar").is_ok());
        std::fs::remove_dir_all(root).unwrap();
    }
    /// A stand-in program plays Azahar's part: it finds the SD card in the private settings and writes there.
    #[cfg(unix)]
    #[test]
    fn an_azahar_session_runs_on_the_playthroughs_card_and_returns_the_save() {
        use std::os::unix::fs::PermissionsExt;
        let root = std::env::temp_dir().join(format!("atlas-3ds-run-{}", std::process::id()));
        let _ = std::fs::remove_dir_all(&root);
        let (session, data) = (root.join("sessions/one"), root.join("data"));
        std::fs::create_dir_all(&session).unwrap();
        let card = azahar::card_for(&data, "one");
        let rom = root.join("x.3ds");
        std::fs::write(&rom, azahar::tests::rom(0x0004_0000_0005_5D00, true)).unwrap();
        std::fs::write(session.join("game.sav"), vec![1u8; 0x65600]).unwrap();
        std::fs::write(root.join("played"), vec![2u8; 0x65600]).unwrap();
        // Shaped like an installed app, so macOS makes its private copy.
        let program = root.join("Azahar.app/Contents/MacOS/azahar");
        std::fs::create_dir_all(program.parent().unwrap()).unwrap();
        std::fs::write(&program, format!("#!/bin/sh\ncard=$(sed -n 's/^sdmc_directory=\"\\(.*\\)\"$/\\1/p' user/config/qt-config.ini)\n[ \"$1\" = -f ] && cp '{}' \"$(find \"$card\" -name main -path '*00000001*')\"\n", root.join("played").display())).unwrap();
        std::fs::set_permissions(&program, std::fs::Permissions::from_mode(0o755)).unwrap();
        azahar::prepare(&session, &card, 0x0004_0000_0005_5D00).unwrap();
        tauri::async_runtime::block_on(launch_azahar(&program, &[], &rom, &card, &data)).unwrap();
        bring_back(&session).unwrap();
        assert_eq!(std::fs::read(session.join("game.sav")).unwrap(), vec![2u8; 0x65600]);
        assert!(data.join("emulators/azahar").is_dir());
        std::fs::remove_dir_all(root).unwrap();
    }

    /// A stand-in program plays Eden's part: it reads the save folder from the private settings.
    #[cfg(unix)]
    #[test]
    fn an_eden_session_runs_on_the_playthroughs_folder_and_returns_the_save() {
        use std::os::unix::fs::PermissionsExt;
        let root = std::env::temp_dir().join(format!("atlas-switch-run-{}", std::process::id()));
        let _ = std::fs::remove_dir_all(&root);
        let (session, data) = (root.join("sessions/one"), root.join("data"));
        std::fs::create_dir_all(&session).unwrap();
        let card = eden::card_for(&data, "one");
        let rom = root.join("Pokemon Violet.xci");
        let mut header = vec![0u8; 0x200];
        header[0x100..0x104].copy_from_slice(b"HEAD");
        std::fs::write(&rom, header).unwrap();
        assert_eq!(adapter_for("Violet").unwrap().kind, EmulatorKind::Eden);
        assert_eq!(adapter_for("Legends: Arceus").unwrap().kind, EmulatorKind::Eden);
        assert_eq!(check_rom(&rom, "Violet").unwrap(), "xci");
        eden::tests::set_up(&data);
        std::fs::write(session.join("game.sav"), [1u8; 64]).unwrap();
        std::fs::write(root.join("played"), [2u8; 64]).unwrap();
        let program = root.join("Eden.app/Contents/MacOS/eden");
        std::fs::create_dir_all(program.parent().unwrap()).unwrap();
        std::fs::write(&program, format!("#!/bin/sh\ncard=$(sed -n 's/^save_directory=//p' user/config/qt-config.ini)\n[ \"$2\" = -g ] && cp '{}' \"$(find \"$card\" -name main)\"\n", root.join("played").display())).unwrap();
        std::fs::set_permissions(&program, std::fs::Permissions::from_mode(0o755)).unwrap();
        eden::prepare(&data, &session, &card, Some("Violet")).unwrap();
        tauri::async_runtime::block_on(launch_eden(&program, Some(&rom), &card, &data)).unwrap();
        bring_back(&session).unwrap();
        assert_eq!(std::fs::read(session.join("game.sav")).unwrap(), [2u8; 64]);
        std::fs::remove_dir_all(root).unwrap();
    }

    #[test]
    fn dolphin_plays_only_the_disc_that_matches_the_save() {
        let root = std::env::temp_dir().join(format!("atlas-gc-rom-{}", std::process::id()));
        std::fs::create_dir_all(&root).unwrap();
        let disc = root.join("disc.iso");
        std::fs::write(&disc, dolphin::tests::iso(b"GXXE")).unwrap();
        assert_eq!(adapter_for("XD: Gale of Darkness").unwrap().kind, EmulatorKind::Dolphin);
        assert_eq!(check_rom(&disc, "XD: Gale of Darkness").unwrap(), "iso");
        assert!(check_rom(&disc, "Colosseum").unwrap_err().contains("not Colosseum"));
        assert!(check_rom(&disc, "Emerald").is_err());
        assert!(session_folder(&root, "../other").is_err());
        assert!(session_folder(&root, "0f3a-9c").is_ok());
        std::fs::remove_dir_all(root).unwrap();
    }
    /// A stand-in program plays Dolphin's part: it writes to the memory card folder it is given.
    #[cfg(unix)]
    #[test]
    fn a_dolphin_session_runs_on_its_own_card_and_returns_the_save() {
        use std::os::unix::fs::PermissionsExt;
        let root = std::env::temp_dir().join(format!("atlas-gc-run-{}", std::process::id()));
        let session = root.join("sessions/one");
        std::fs::create_dir_all(&session).unwrap();
        let disc = root.join("disc.iso");
        std::fs::write(&disc, dolphin::tests::iso(b"GC6E")).unwrap();
        std::fs::write(session.join("game.sav"), dolphin::tests::gci(b"GC6E", 1)).unwrap();
        std::fs::write(root.join("played.gci"), dolphin::tests::gci(b"GC6E", 2)).unwrap();
        let program = root.join("Dolphin");
        std::fs::write(&program, format!("#!/bin/sh\nfor a in \"$@\"; do case \"$a\" in Dolphin.Core.GCIFolderAPathOverride=*) cp '{}' \"${{a#*=}}/atlas.gci\";; esac; done\n", root.join("played.gci").display())).unwrap();
        std::fs::set_permissions(&program, std::fs::Permissions::from_mode(0o755)).unwrap();
        dolphin::prepare(&session, "GC6E").unwrap();
        tauri::async_runtime::block_on(launch_dolphin(&program, &[], &disc, &session, &root)).unwrap();
        dolphin::collect(&session).unwrap();
        assert_eq!(std::fs::read(session.join("game.sav")).unwrap(), dolphin::tests::gci(b"GC6E", 2));
        std::fs::remove_dir_all(root).unwrap();
    }

    #[test]
    fn melon_ds_config_and_save_directory_are_session_local() {
        let root = std::env::temp_dir().join(format!("atlas-melonds-config-{}", std::process::id()));
        let first = melonds_config(&root.join("one")).unwrap();
        let second = melonds_config(&root.join("two")).unwrap();
        assert_ne!(first, second);
        let text = std::fs::read_to_string(first.join("melonDS.toml")).unwrap();
        assert!(text.contains("SaveFilePath"));
        assert!(root.join("one/runtime/portable").is_dir());
        std::fs::remove_dir_all(root).unwrap();
    }
}
