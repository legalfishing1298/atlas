//! Device-local ROM registration, independent of native saves and Pokémon ownership.
use crate::{azahar, Backend, dolphin, eden, launcher::validate_nds_header};
use serde::{Deserialize, Serialize};
use sha2::{Digest, Sha256};
use std::{fs, io::Read, path::{Path, PathBuf}};

const MAX_GAME: u64 = 512 * 1024 * 1024;
const LARGE_SAMPLE: u64 = 16 * 1024 * 1024;
#[derive(Clone, Debug, Serialize, Deserialize)]
#[serde(rename_all = "camelCase")]
pub struct RegisteredGame {
    id: String,
    title: String,
    console: String,
    format: String,
    game_code: String,
    revision: u8,
    bytes: u64,
    path: PathBuf,
}

fn printable(bytes: &[u8]) -> String {
    bytes.iter().take_while(|&&b| b != 0).map(|&b|
        if b.is_ascii_graphic() || b == b' ' { b as char } else { '?' }).collect::<String>().trim().to_owned()
}

pub(crate) fn inspect(path: &Path) -> Result<RegisteredGame, String> {
    let path = path.canonicalize().map_err(|e| e.to_string())?;
    let mut file = fs::File::open(&path).map_err(|e| e.to_string())?;
    let metadata = file.metadata().map_err(|e| e.to_string())?;
    if !metadata.is_file() || !(0x160..=eden::MAX_ROM).contains(&metadata.len()) {
        return Err("Choose a regular game file Atlas supports.".into());
    }
    let mut header = [0u8; 0x160];
    file.read_exact(&mut header).map_err(|e| e.to_string())?;
    let disc = dolphin::disc_in(&mut file, &header);
    let cartridge = if azahar::is_3ds(&header) {
        let rom = azahar::inspect(&mut file)?;
        // Back to just after the header, where hashing continues.
        std::io::Seek::seek(&mut file, std::io::SeekFrom::Start(header.len() as u64)).map_err(|e| e.to_string())?;
        Some(rom)
    } else { None };
    let switch = eden::format_of(&header);
    let limit = if switch.is_some() { eden::MAX_ROM } else if cartridge.is_some() { azahar::MAX_ROM } else if disc.is_some() { dolphin::MAX_DISC } else { MAX_GAME };
    if metadata.len() > limit {
        return Err("Choose a regular GB/GBC/GBA/DS game file no larger than 512 MiB.".into());
    }
    let large = cartridge.is_some() || switch.is_some();
    let (console, format, title, code, revision) = if let Some(format) = switch {
        let name = path.file_stem().and_then(|n| n.to_str()).unwrap_or("");
        let game = eden::game_from_filename(name)
            .ok_or("Switch game files can’t be read inside. Put the Pokémon game’s name (or title ID) in the file name, one game only.")?;
        ("Nintendo Switch", format, game.to_owned(), String::new(), 0)
    } else if let Some(rom) = cartridge {
        let name = azahar::game_for(rom.title).unwrap_or("3DS game");
        ("Nintendo 3DS", rom.format, name.to_owned(), format!("{:016X}", rom.title), rom.revision)
    } else if let Some(disc) = disc {
        ("GameCube", disc.format, disc.title, disc.code, disc.revision)
    } else if validate_nds_header(&header, metadata.len()).is_ok() {
        ("Nintendo DS", "nds", printable(&header[..12]), printable(&header[12..16]), header[0x1e])
    } else if header[0xb2] == 0x96 && metadata.len() <= 32 * 1024 * 1024
        && header[0xa0..0xbd].iter().fold(0u8, |v, b| v.wrapping_sub(*b)).wrapping_sub(0x19) == header[0xbd] {
        ("Game Boy Advance", "gba", printable(&header[0xa0..0xac]), printable(&header[0xac..0xb0]), header[0xbc])
    } else if metadata.len() <= 8 * 1024 * 1024 &&
        header[0x134..0x14d].iter().fold(0u8, |v, b| v.wrapping_sub(*b).wrapping_sub(1)) == header[0x14d] {
        let color = header[0x143] & 0x80 != 0;
        (if color { "Game Boy Color" } else { "Game Boy" }, if color { "gbc" } else { "gb" },
            printable(&header[0x134..if color { 0x143 } else { 0x144 }]), String::new(), header[0x14c])
    } else {
        return Err("No supported game header was found. Choose an unpacked GB/GBC/GBA/DS ROM, a decrypted 3DS game (.3ds, .cci, .cxi) or a Colosseum or XD disc image (.iso, .gcm, .rvz, .wia, .gcz, .ciso, .tgc), not a save, archive or emulator state.".into());
    };
    if title.is_empty() { return Err("The game header has no title.".into()); }
    let mut hash = Sha256::new();
    hash.update(header);
    let mut count = header.len() as u64;
    let mut buffer = [0u8; 64 * 1024];
    loop {
        let n = file.read(&mut buffer).map_err(|e| e.to_string())?;
        if n == 0 { break; }
        count += n as u64;
        if count > limit { return Err("The game changed or is too large.".into()); }
        hash.update(&buffer[..n]);
        // A 3DS card can be 4 GiB: its first 16 MiB and its length identify it.
        if large && count >= LARGE_SAMPLE { break; }
    }
    let after = file.metadata().map_err(|e| e.to_string())?;
    if large { hash.update(metadata.len().to_le_bytes()); count = metadata.len().max(count); }
    if count != metadata.len() || after.len() != metadata.len() || after.modified().ok() != metadata.modified().ok() {
        return Err("The game changed while being inspected. Try again after the copy finishes.".into());
    }
    let id = hash.finalize().iter().map(|b| format!("{b:02x}")).collect::<String>();
    Ok(RegisteredGame { id, title, console: console.into(),
        format: format.into(), game_code: code, revision, bytes: count, path })
}
impl RegisteredGame {
    pub(crate) fn title(&self) -> &str { &self.title }
    pub(crate) fn console(&self) -> &str { &self.console }
    pub(crate) fn path(&self) -> &Path { &self.path }
    pub(crate) fn id(&self) -> &str { &self.id }
    /// The Pokémon game this file is, from its header, in the names the emulator adapters use.
    pub(crate) fn pokemon_game(&self) -> Option<&'static str> {
        let code = self.game_code.get(..3).unwrap_or("");
        Some(match (self.format.as_str(), code, self.title.as_str()) {
            ("gba", "BPR", _) => "FireRed", ("gba", "BPG", _) => "LeafGreen", ("gba", "BPE", _) => "Emerald",
            ("gba", "AXV", _) => "Ruby", ("gba", "AXP", _) => "Sapphire",
            ("nds", "ADA", _) => "Diamond", ("nds", "APA", _) => "Pearl", ("nds", "CPU", _) => "Platinum",
            ("nds", "IPK", _) => "HeartGold", ("nds", "IPG", _) => "SoulSilver", ("nds", "IRB", _) => "Black",
            ("nds", "IRA", _) => "White", ("nds", "IRE", _) => "Black 2", ("nds", "IRD", _) => "White 2",
            ("gb" | "gbc", _, "POKEMON RED") => "Red", ("gb" | "gbc", _, "POKEMON BLUE") => "Blue",
            ("gb" | "gbc", _, t) if t.starts_with("POKEMON YELLOW") => "Yellow",
            ("gb" | "gbc", _, "POKEMON_GLD") => "Gold", ("gb" | "gbc", _, "POKEMON_SLV") => "Silver",
            ("gb" | "gbc", _, t) if t.starts_with("PM_CRYSTAL") => "Crystal",
            ("iso" | "rvz" | "wia" | "gcz" | "ciso" | "tgc", _, _) => dolphin::game_for(&self.game_code)?,
            ("nsp" | "xci", _, title) => eden::game_from_filename(title)?,
            ("cci" | "cxi", _, _) => azahar::game_for(u64::from_str_radix(&self.game_code, 16).ok()?)?,
            _ => return None,
        })
    }
}
pub(crate) fn find(root: &Path, id: &str) -> Result<RegisteredGame, String> {
    read(root)?.into_iter().find(|g| g.id == id).ok_or_else(|| "That game is no longer in the library.".into())
}
/// Registers files the user dropped on the window; each is checked like a chosen file.
pub(crate) fn register_paths(root: &Path, paths: &[PathBuf]) -> (Vec<RegisteredGame>, Vec<String>) {
    let (mut added, mut errors) = (vec![], vec![]);
    for path in paths {
        let name = path.file_name().and_then(|n| n.to_str()).unwrap_or("A file").to_owned();
        match inspect(path).and_then(|game| register(root, game)) {
            Ok(game) => added.push(game),
            Err(error) => errors.push(format!("{name}: {error}")),
        }
    }
    (added, errors)
}
fn registry(root: &Path) -> PathBuf { root.join("device-config/rom-library.json") }
pub(crate) fn read(root: &Path) -> Result<Vec<RegisteredGame>, String> {
    match fs::read(registry(root)) {
        Ok(bytes) => serde_json::from_slice(&bytes).map_err(|e| format!("Game library could not be read: {e}")),
        Err(e) if e.kind() == std::io::ErrorKind::NotFound => Ok(vec![]),
        Err(e) => Err(e.to_string()),
    }
}
impl RegisteredGame {
    /// What makes two files "the same game" for the one-copy rule: the Pokémon game when Atlas
    /// recognises it, else the header's console and game code (or title, for Game Boy).
    fn kind(&self) -> String {
        match self.pokemon_game() {
            Some(game) => game.to_owned(),
            None if !self.game_code.is_empty() => format!("{}:{}", self.format, self.game_code),
            None => format!("{}:{}", self.format, self.title),
        }
    }
    fn display_name(&self) -> String {
        self.pokemon_game().map_or_else(|| self.title.clone(), |game| format!("Pokémon {game}"))
    }
}
pub(crate) fn register(root: &Path, game: RegisteredGame) -> Result<RegisteredGame, String> {
    let mut games = read(root)?;
    let mut moved_from = None;
    // Same content at a new location relinks one record, never duplicates the library.
    if let Some(existing) = games.iter_mut().find(|g| g.id == game.id) {
        moved_from = Some(std::mem::replace(existing, game.clone()).path);
    }
    // One file per game. A copy whose file has gone missing may be replaced, or it could never be fixed.
    else if let Some(index) = games.iter().position(|g| g.kind() == game.kind()) {
        let existing = &games[index];
        if existing.path.is_file() {
            let file = existing.path.file_name().and_then(|n| n.to_str()).unwrap_or("another file");
            return Err(format!("{} is already in your Library ({file}).", existing.display_name()));
        }
        moved_from = Some(std::mem::replace(&mut games[index], game.clone()).path);
    }
    else { games.push(game.clone()); }
    let path = registry(root);
    fs::create_dir_all(path.parent().unwrap()).map_err(|e| e.to_string())?;
    let temporary = path.with_extension("tmp");
    fs::write(&temporary, serde_json::to_vec_pretty(&games).map_err(|e| e.to_string())?).map_err(|e| e.to_string())?;
    fs::rename(temporary, path).map_err(|e| e.to_string())?;
    if let Some(old) = moved_from.filter(|old| *old != game.path) {
        crate::launcher::repoint(root, &old, &game.path)?;
    }
    Ok(game)
}
#[tauri::command]
pub async fn add_game(backend: tauri::State<'_, Backend>) -> Result<Option<RegisteredGame>, String> {
    let Some(file) = rfd::AsyncFileDialog::new().set_title("Add a game ROM — no save required")
        .pick_file().await else { return Ok(None); };
    let path = file.path().to_path_buf();
    let game = tauri::async_runtime::spawn_blocking(move || inspect(&path)).await.map_err(|e| e.to_string())??;
    let _guard = backend.gate.lock().await;
    register(&backend.directory, game).map(Some)
}
#[tauri::command]
pub async fn game_library(backend: tauri::State<'_, Backend>) -> Result<Vec<serde_json::Value>, String> {
    // A save imported from elsewhere joins the game file it belongs to, instead of the game appearing twice.
    if let Ok(state) = crate::call(&backend, "state", serde_json::json!({})).await {
        crate::launcher::link_unlinked(&backend.directory, &state)?;
    }
    let _guard = backend.gate.lock().await;
    let games = read(&backend.directory)?;
    // Each game names what it is and which managed saves already play from this file.
    Ok(games.into_iter().map(|game| {
        let mut value = serde_json::to_value(&game).unwrap_or_default();
        value["game"] = game.pokemon_game().into();
        value["found"] = game.path.is_file().into();
        value["saves"] = crate::launcher::saves_using(&backend.directory, &game.path).into();
        value
    }).collect())
}

#[cfg(test)]
mod tests {
    use super::*;
    #[test]
    fn a_colosseum_disc_registers_and_other_gamecube_discs_do_not() {
        let root = std::env::temp_dir().join(format!("atlas-library-gc-{}", std::process::id()));
        fs::create_dir_all(&root).unwrap();
        let disc = root.join("colosseum.iso");
        fs::write(&disc, dolphin::tests::iso(b"GC6E")).unwrap();
        let game = inspect(&disc).unwrap();
        assert_eq!((game.console(), game.pokemon_game()), ("GameCube", Some("Colosseum")));
        fs::write(&disc, dolphin::tests::iso(b"GZLE")).unwrap();
        assert!(inspect(&disc).is_err());
        fs::remove_dir_all(root).unwrap();
    }
    #[test]
    fn a_decrypted_3ds_game_registers_and_an_encrypted_one_is_refused() {
        let root = std::env::temp_dir().join(format!("atlas-library-3ds-{}", std::process::id()));
        fs::create_dir_all(&root).unwrap();
        let rom = root.join("ultra.3ds");
        fs::write(&rom, azahar::tests::rom(0x0004_0000_001B_5000, true)).unwrap();
        let game = inspect(&rom).unwrap();
        assert_eq!((game.console(), game.pokemon_game()), ("Nintendo 3DS", Some("Ultra Sun")));
        // Larger than the sampled part: still read, still the same identity each time.
        fs::OpenOptions::new().write(true).open(&rom).unwrap().set_len(LARGE_SAMPLE + 4096).unwrap();
        assert_eq!(inspect(&rom).unwrap().id(), inspect(&rom).unwrap().id());
        assert_ne!(inspect(&rom).unwrap().id(), game.id());
        fs::write(&rom, azahar::tests::rom(0x0004_0000_001B_5000, false)).unwrap();
        assert!(inspect(&rom).err().unwrap().contains("encrypted"));
        fs::remove_dir_all(root).unwrap();
    }
    #[test]
    fn registers_large_ds_rom_without_save_and_deduplicates() {
        let root = std::env::temp_dir().join(format!("atlas-library-{}", std::process::id()));
        fs::create_dir_all(&root).unwrap();
        let rom = root.join("misleading.sav");
        let mut header = [0u8; 0x160];
        header[..12].copy_from_slice(b"POKEMON PLAT");
        header[12..16].copy_from_slice(b"CPUE");
        for (offset, value) in [(0x20,0x160u32),(0x2c,0x20),(0x30,0x180),(0x3c,0x20)] {
            header[offset..offset+4].copy_from_slice(&value.to_le_bytes());
        }
        let mut crc = 0xffffu16;
        for &byte in &header[..0x15e] {
            crc ^= byte as u16;
            for _ in 0..8 { crc = if crc & 1 != 0 { (crc >> 1) ^ 0xa001 } else { crc >> 1 }; }
        }
        header[0x15e..0x160].copy_from_slice(&crc.to_le_bytes());
        fs::write(&rom, header).unwrap();
        fs::OpenOptions::new().write(true).open(&rom).unwrap().set_len(32*1024*1024).unwrap();
        let game = inspect(&rom).unwrap();
        assert_eq!(game.format, "nds");
        assert_eq!(game.bytes, 32*1024*1024);
        register(&root, game.clone()).unwrap();
        register(&root, game).unwrap();
        assert_eq!(read(&root).unwrap().len(), 1);
        assert_eq!(read(&root).unwrap()[0].pokemon_game(), Some("Platinum"));
        assert!(!root.join("saves").exists());
        // A different file of the same game is refused while the first one is still there...
        let other = root.join("platinum-copy.nds");
        fs::write(&other, header).unwrap();
        fs::OpenOptions::new().write(true).open(&other).unwrap().set_len(32*1024*1024 + 512).unwrap();
        let copy = inspect(&other).unwrap();
        let refused = register(&root, copy.clone()).err().unwrap();
        assert!(refused.contains("Pokémon Platinum is already in your Library"), "{refused}");
        assert_eq!(read(&root).unwrap().len(), 1);
        // ...and replaces it once that file is gone, keeping one record.
        fs::remove_file(&rom).unwrap();
        // Meanwhile the save that played from it still belongs to that one record, not a second entry.
        let old = read(&root).unwrap()[0].path.clone();
        crate::launcher::link(&root, "s1", &old).unwrap();
        assert_eq!(crate::launcher::saves_using(&root, &old), vec!["s1".to_string()]);
        register(&root, copy.clone()).unwrap();
        let games = read(&root).unwrap();
        assert_eq!(games.len(), 1);
        assert_eq!(games[0].id, copy.id);
        // The save follows the game to its new file.
        assert_eq!(crate::launcher::saves_using(&root, &games[0].path), vec!["s1".to_string()]);
        assert!(crate::launcher::saves_using(&root, &old).is_empty());
        // The same content moved elsewhere takes its save along too.
        let moved = root.join("moved.nds");
        fs::rename(&other, &moved).unwrap();
        register(&root, inspect(&moved).unwrap()).unwrap();
        let games = read(&root).unwrap();
        assert_eq!(crate::launcher::saves_using(&root, &games[0].path), vec!["s1".to_string()]);
        fs::write(&rom, b"not a game").unwrap();
        assert!(inspect(&rom).is_err());
        fs::remove_dir_all(root).unwrap();
    }
}
