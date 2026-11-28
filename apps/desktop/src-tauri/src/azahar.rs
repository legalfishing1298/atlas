//! Pokémon X to Ultra Moon in Azahar. A 3DS game keeps its save as `main` inside an emulated SD card.
//! Atlas gives each playthrough its own card, puts the save on it before Azahar starts and brings it
//! back to `game.sav` afterwards. Facts checked against Azahar's source (docs/UPSTREAM.md).
//! Atlas holds no keys and decrypts nothing: only game files that are already decrypted are accepted.
use sha2::{Digest, Sha256};
use std::{fs, io::{Read, Seek, SeekFrom}, path::{Path, PathBuf}, time::{SystemTime, UNIX_EPOCH}};

/// A 3DS game card holds at most 4 GiB.
pub(crate) const MAX_ROM: u64 = 4 * 1024 * 1024 * 1024;

/// Title ID, game, and the size of its `main` save.
const TITLES: [(u64, &str, usize); 8] = [
    (0x0004_0000_0005_5D00, "X", 0x65600),
    (0x0004_0000_0005_5E00, "Y", 0x65600),
    (0x0004_0000_0011_C400, "Omega Ruby", 0x76000),
    (0x0004_0000_0011_C500, "Alpha Sapphire", 0x76000),
    (0x0004_0000_0016_4800, "Sun", 0x6BE00),
    (0x0004_0000_0017_5E00, "Moon", 0x6BE00),
    (0x0004_0000_001B_5000, "Ultra Sun", 0x6CC00),
    (0x0004_0000_001B_5100, "Ultra Moon", 0x6CC00),
];

pub(crate) fn game_for(title: u64) -> Option<&'static str> {
    TITLES.iter().find(|t| t.0 == title).map(|t| t.1)
}

pub(crate) struct Rom {
    pub title: u64,
    pub revision: u8,
    /// "cci" for a game card image (.3ds, .cci), "cxi" for a single partition.
    pub format: &'static str,
}

/// Whether the first bytes are those of a 3DS game file at all.
pub(crate) fn is_3ds(header: &[u8]) -> bool {
    header.len() >= 0x104 && matches!(&header[0x100..0x104], b"NCSD" | b"NCCH")
}

/// Reads a decrypted Pokémon X to Ultra Moon game file's header.
pub(crate) fn inspect(file: &mut (impl Read + Seek)) -> Result<Rom, String> {
    let mut read_at = |offset: u64, buffer: &mut [u8]| file.seek(SeekFrom::Start(offset))
        .and_then(|_| file.read_exact(buffer)).map_err(|_| "The 3DS game file is truncated.".to_string());
    let mut outer = [0u8; 0x130];
    read_at(0, &mut outer)?;
    let (start, format) = match &outer[0x100..0x104] {
        // A card image lists its partitions in 0x200-byte units; the first is the game.
        b"NCSD" => (u32::from_le_bytes(outer[0x120..0x124].try_into().unwrap()) as u64 * 0x200, "cci"),
        b"NCCH" => (0, "cxi"),
        _ => return Err("That is not a 3DS game file.".into()),
    };
    let mut game = [0u8; 0x200];
    read_at(start, &mut game)?;
    if &game[0x100..0x104] != b"NCCH" { return Err("The 3DS game file has no game partition.".into()); }
    if game[0x18F] & 0x04 == 0 {
        return Err("This 3DS game file is encrypted. Atlas holds no keys: use a decrypted dump of your own game.".into());
    }
    let title = u64::from_le_bytes(game[0x118..0x120].try_into().unwrap());
    if game_for(title).is_none() { return Err("Atlas only knows Pokémon X to Ultra Moon among 3DS games.".into()); }
    Ok(Rom { title, revision: game[0x112], format })
}

/// Where Azahar keeps one title's save on an emulated SD card.
fn save_path(card: &Path, title: u64) -> PathBuf {
    let zero = "0".repeat(32);
    card.join("Nintendo 3DS").join(&zero).join(&zero).join("title")
        .join(format!("{:08x}", title >> 32)).join(format!("{:08x}", title & 0xFFFF_FFFF))
        .join("data").join("00000001").join("main")
}
/// The SD card that belongs to one playthrough, kept between sessions.
pub(crate) fn card_for(data: &Path, save_id: &str) -> PathBuf { data.join("emulators/azahar/cards").join(save_id) }

fn marker(session: &Path) -> PathBuf { session.join("azahar.json") }
fn digest(bytes: &[u8]) -> String { Sha256::digest(bytes).iter().map(|b| format!("{b:02x}")).collect() }
fn stamp() -> u128 { SystemTime::now().duration_since(UNIX_EPOCH).map(|d| d.as_nanos()).unwrap_or(0) }
fn read_optional(path: &Path) -> Result<Option<Vec<u8>>, String> {
    match fs::read(path) {
        Ok(bytes) => Ok(Some(bytes)),
        Err(e) if e.kind() == std::io::ErrorKind::NotFound => Ok(None),
        Err(e) => Err(format!("Atlas could not read the 3DS save: {e}")),
    }
}
/// Writes through a temporary file in `scratch`, so the target is never half written.
pub(crate) fn replace(target: &Path, bytes: &[u8], scratch: &Path) -> Result<(), String> {
    let temporary = scratch.join(format!("atlas-{}.tmp", stamp()));
    fs::write(&temporary, bytes).and_then(|_| fs::File::open(&temporary)?.sync_all())
        .and_then(|_| fs::rename(&temporary, target))
        .map_err(|e| format!("Atlas could not write the 3DS save: {e}"))
}

/// Prepares a card for one title. With a `game.sav` (an existing playthrough) the card receives it;
/// without one the card holds no save, for a new game. A different save already on the card is kept
/// under `previous`, never overwritten.
pub(crate) fn prepare(session: &Path, card: &Path, title: u64) -> Result<(), String> {
    let size = TITLES.iter().find(|t| t.0 == title).map(|t| t.2).ok_or("Atlas can’t play that 3DS game.")?;
    let save = read_optional(&session.join("game.sav"))?;
    if save.as_ref().is_some_and(|s| s.len() != size) {
        return Err("This save is not the size of that game’s `main` save. Choose the game it belongs to, or export the save again.".into());
    }
    let main = save_path(card, title);
    let make = |path: &Path| fs::create_dir_all(path).map_err(|e| format!("Atlas could not prepare the SD card: {e}"));
    make(card)?;
    let held = read_optional(&main)?;
    if let Some(old) = held.as_ref().filter(|old| save.as_ref() != Some(*old)) {
        let previous = card.join("previous");
        make(&previous)?;
        replace(&previous.join(format!("main-{}", stamp())), old, card)?;
        if save.is_none() { fs::remove_file(&main).map_err(|e| e.to_string())?; }
    }
    if let Some(bytes) = save.as_ref().filter(|s| held.as_ref() != Some(*s)) {
        make(main.parent().expect("the save has a folder"))?;
        replace(&main, bytes, card)?;
    }
    let record = serde_json::json!({"card": card, "title": title, "before": save.as_deref().map(digest)});
    fs::write(marker(session), record.to_string()).map_err(|e| e.to_string())
}

/// Brings the card's save back to `game.sav`. Does nothing for sessions that are not 3DS sessions.
pub(crate) fn collect(session: &Path) -> Result<(), String> {
    let Some(text) = read_optional(&marker(session))? else { return Ok(()) };
    let unreadable = "Atlas could not read this session’s SD card record.";
    let record: serde_json::Value = serde_json::from_slice(&text).map_err(|_| unreadable)?;
    let card = PathBuf::from(record["card"].as_str().ok_or(unreadable)?);
    let title = record["title"].as_u64().ok_or(unreadable)?;
    let size = TITLES.iter().find(|t| t.0 == title).map(|t| t.2).ok_or(unreadable)?;
    let target = session.join("game.sav");
    let before = read_optional(&target)?;
    let Some(played) = read_optional(&save_path(&card, title))? else {
        // A new game that never saved is fine; a playthrough whose save vanished is not.
        return match before { None => Ok(()), Some(_) => Err("The SD card no longer holds this save. Atlas’s copy was not changed.".into()) };
    };
    if before.as_ref() == Some(&played) { return Ok(()); }
    if played.len() != size { return Err("The save on the SD card is incomplete. Atlas’s copy was not changed.".into()); }
    // The card only speaks for the save it was given.
    if before.as_deref().map(digest) != record["before"].as_str().map(str::to_owned) { return Ok(()); }
    replace(&target, &played, session)
}

/// Ends the session's claim on its card. The card itself stays with the playthrough.
pub(crate) fn release(session: &Path) { let _ = fs::remove_file(marker(session)); }

/// After a new game's save is added to Atlas, its card (with the game's own format record and extra
/// data) becomes that playthrough's card. `save` is the new game folder's `game.sav`.
pub(crate) fn adopt(save: &Path, data: &Path, save_id: &str) -> Result<(), String> {
    let Some(folder) = save.parent() else { return Ok(()) };
    let (played, card) = (folder.join("sdmc"), card_for(data, save_id));
    if !marker(folder).is_file() || !played.is_dir() || card.exists() { return Ok(()); }
    fs::create_dir_all(card.parent().expect("cards have a parent"))
        .and_then(|_| fs::rename(played, card))
        .map_err(|e| format!("The save was added, but its SD card could not be kept: {e}"))?;
    release(folder);
    Ok(())
}

/// The folder Azahar treats as home: a `user` folder here replaces the player's own settings.
fn home(data: &Path) -> PathBuf {
    let base = data.join("emulators/azahar");
    // macOS looks beside the app and Windows beside the program, so those run a private copy.
    if cfg!(target_os = "macos") || cfg!(windows) { base.join("app") } else { base }
}

fn copy_folder(from: &Path, to: &Path) -> std::io::Result<()> {
    fs::create_dir_all(to)?;
    for entry in fs::read_dir(from)? {
        let entry = entry?;
        // A portable install keeps the player's data in `user`: never read it.
        if entry.file_name().eq_ignore_ascii_case("user") { continue; }
        if entry.file_type()?.is_dir() { copy_folder(&entry.path(), &to.join(entry.file_name()))?; }
        else if entry.file_type()?.is_file() { fs::copy(entry.path(), to.join(entry.file_name()))?; }
    }
    Ok(())
}

/// The program Atlas runs and the folder it runs it from. The copy is refreshed when the installed
/// program changes; the `user` folder beside it is never touched by a refresh.
pub(crate) fn runtime(data: &Path, installed: &Path) -> Result<(PathBuf, PathBuf), String> {
    private_runtime(home(data), installed, "Azahar", "azahar")
}

/// Emulators that keep a `user` folder beside themselves run from a private copy on macOS and
/// Windows; on Linux they only need to be started in `home`. Shared with the Eden adapter.
pub(crate) fn private_runtime(home: PathBuf, installed: &Path, name: &str, mac_program: &str) -> Result<(PathBuf, PathBuf), String> {
    fs::create_dir_all(&home).map_err(|e| format!("Atlas could not prepare {name}’s folder: {e}"))?;
    if !(cfg!(target_os = "macos") || cfg!(windows)) { return Ok((installed.to_path_buf(), home)); }
    let meta = fs::metadata(installed).map_err(|e| e.to_string())?;
    let modified = meta.modified().ok().and_then(|t| t.duration_since(UNIX_EPOCH).ok()).map(|d| d.as_secs()).unwrap_or(0);
    let version = format!("{}|{}|{modified}", installed.display(), meta.len());
    let record = home.join("atlas-copy.txt");
    let app = format!("{name}.app");
    let private = if cfg!(target_os = "macos") { home.join(&app).join("Contents/MacOS").join(mac_program) }
        else { home.join(installed.file_name().ok_or("The emulator’s program has no name.")?) };
    if private.is_file() && fs::read_to_string(&record).is_ok_and(|v| v == version) { return Ok((private, home)); }
    let failed = format!("Atlas could not make its private copy of {name}.");
    let _ = fs::remove_file(&record);
    if cfg!(target_os = "macos") {
        let bundle = installed.parent().and_then(Path::parent).and_then(Path::parent)
            .filter(|p| p.extension().is_some_and(|e| e == "app"))
            .ok_or_else(|| format!("{name} must be installed as a macOS application."))?;
        let copy = home.join(&app);
        if copy.exists() { fs::remove_dir_all(&copy).map_err(|_| failed.clone())?; }
        let status = std::process::Command::new("/usr/bin/ditto").arg(bundle).arg(&copy).status().map_err(|_| failed.clone())?;
        if !status.success() { return Err(failed); }
    } else {
        copy_folder(installed.parent().ok_or_else(|| failed.clone())?, &home).map_err(|_| failed.clone())?;
    }
    fs::write(record, version).map_err(|e| e.to_string())?;
    Ok((private, home))
}

/// Sets keys in one section of a Qt settings file, leaving everything else as it was.
pub(crate) fn set_ini(text: &str, section: &str, values: &[(&str, String)]) -> String {
    let header = format!("[{section}]");
    let mine = |line: &str| line.split_once('=').is_some_and(|(key, _)| {
        let key = key.trim();
        let key = key.strip_suffix("\\default").unwrap_or(key);
        values.iter().any(|v| v.0 == key)
    });
    let block: String = values.iter().map(|(k, v)| format!("{k}\\default=false\n{k}={v}\n")).collect();
    let (mut out, mut inside, mut found) = (String::new(), false, false);
    for line in text.lines() {
        if line.starts_with('[') {
            inside = line.trim() == header;
            out.push_str(line);
            out.push('\n');
            if inside { out.push_str(&block); found = true; }
            continue;
        }
        if inside && mine(line) { continue; }
        out.push_str(line);
        out.push('\n');
    }
    if !found { out.push_str(&format!("{header}\n{block}")); }
    out
}

/// Points Atlas's private Azahar settings at this playthrough's SD card. Everything else, including
/// controls mapped in Atlas sessions, is kept.
pub(crate) fn point_at(home: &Path, card: &Path) -> Result<(), String> {
    // Azahar ignores a card folder that does not exist.
    fs::create_dir_all(card).map_err(|e| format!("Atlas could not prepare the SD card: {e}"))?;
    let config = home.join("user/config");
    fs::create_dir_all(&config).map_err(|e| format!("Atlas could not prepare Azahar’s settings folder: {e}"))?;
    let file = config.join("qt-config.ini");
    let text = match fs::read_to_string(&file) {
        Ok(text) => text,
        Err(e) if e.kind() == std::io::ErrorKind::NotFound => String::new(),
        Err(e) => return Err(format!("Atlas could not read Azahar’s settings: {e}")),
    };
    let folder = format!("{}/", card.display().to_string().replace('\\', "/"));
    let quoted = format!("\"{}\"", folder.replace('"', "\\\""));
    let next = set_ini(&text, "Data%20Storage", &[("use_virtual_sd", "true".into()), ("use_custom_storage", "true".into()), ("sdmc_directory", quoted)]);
    replace(&file, next.as_bytes(), &config)
}

#[cfg(test)]
pub(crate) mod tests {
    use super::*;
    use std::io::Cursor;

    /// A generated header only: no game data.
    pub(crate) fn rom(title: u64, decrypted: bool) -> Vec<u8> {
        let mut bytes = vec![0u8; 0x4000 + 0x200];
        bytes[0x100..0x104].copy_from_slice(b"NCSD");
        bytes[0x120..0x124].copy_from_slice(&0x20u32.to_le_bytes());
        let game = &mut bytes[0x4000..];
        game[0x100..0x104].copy_from_slice(b"NCCH");
        game[0x118..0x120].copy_from_slice(&title.to_le_bytes());
        if decrypted { game[0x18F] = 0x04; }
        bytes
    }
    const X: u64 = 0x0004_0000_0005_5D00;
    fn folder(name: &str) -> PathBuf {
        let root = std::env::temp_dir().join(format!("atlas-azahar-{name}-{}", std::process::id()));
        let _ = fs::remove_dir_all(&root);
        fs::create_dir_all(root.join("session")).unwrap();
        root
    }

    #[test]
    fn only_decrypted_pokemon_games_are_accepted() {
        let read = |bytes: Vec<u8>| inspect(&mut Cursor::new(bytes));
        let x = read(rom(X, true)).unwrap();
        assert_eq!((game_for(x.title), x.format), (Some("X"), "cci"));
        assert_eq!(read(rom(X, true)[0x4000..].to_vec()).unwrap().format, "cxi");
        assert!(read(rom(X, false)).err().unwrap().contains("encrypted"));
        assert!(read(rom(0x0004_0000_0003_0000, true)).err().unwrap().contains("only knows"));
        assert!(read(rom(X, true)[..0x4100].to_vec()).err().unwrap().contains("truncated"));
        assert!(is_3ds(&rom(X, true)) && !is_3ds(&[0u8; 0x160]));
    }

    #[test]
    fn a_playthroughs_card_receives_the_save_and_returns_the_played_one() {
        let root = folder("round");
        let (session, card) = (root.join("session"), root.join("card"));
        let (first, played) = (vec![1u8; 0x65600], vec![2u8; 0x65600]);
        fs::write(session.join("game.sav"), &first).unwrap();
        prepare(&session, &card, X).unwrap();
        let main = save_path(&card, X);
        assert!(main.ends_with("title/00040000/00055d00/data/00000001/main"));
        assert_eq!(fs::read(&main).unwrap(), first);
        collect(&session).unwrap();
        assert_eq!(fs::read(session.join("game.sav")).unwrap(), first);
        fs::write(&main, &played).unwrap();
        collect(&session).unwrap();
        assert_eq!(fs::read(session.join("game.sav")).unwrap(), played);
        release(&session);
        // Atlas's copy changed since (a transfer): the card is refreshed and its old save kept.
        let moved = vec![3u8; 0x65600];
        fs::write(session.join("game.sav"), &moved).unwrap();
        prepare(&session, &card, X).unwrap();
        assert_eq!(fs::read(&main).unwrap(), moved);
        let kept: Vec<_> = fs::read_dir(card.join("previous")).unwrap().flatten().map(|e| fs::read(e.path()).unwrap()).collect();
        assert_eq!(kept, vec![played]);
        fs::remove_dir_all(root).unwrap();
    }

    #[test]
    fn a_vanished_short_or_stale_card_save_changes_nothing() {
        let root = folder("refuse");
        let (session, card) = (root.join("session"), root.join("card"));
        let first = vec![1u8; 0x65600];
        fs::write(session.join("game.sav"), vec![0u8; 100]).unwrap();
        assert!(prepare(&session, &card, X).unwrap_err().contains("size"));
        fs::write(session.join("game.sav"), &first).unwrap();
        prepare(&session, &card, X).unwrap();
        let main = save_path(&card, X);
        fs::write(&main, [9u8; 100]).unwrap();
        assert!(collect(&session).unwrap_err().contains("incomplete"));
        fs::remove_file(&main).unwrap();
        assert!(collect(&session).unwrap_err().contains("no longer holds"));
        assert_eq!(fs::read(session.join("game.sav")).unwrap(), first);
        // A newer session save is never replaced by an older card.
        fs::write(&main, vec![2u8; 0x65600]).unwrap();
        fs::write(session.join("game.sav"), vec![3u8; 0x65600]).unwrap();
        collect(&session).unwrap();
        assert_eq!(fs::read(session.join("game.sav")).unwrap(), vec![3u8; 0x65600]);
        fs::remove_dir_all(root).unwrap();
    }

    #[test]
    fn a_new_games_card_is_kept_by_the_playthrough_it_becomes() {
        let root = folder("adopt");
        let (session, data) = (root.join("session"), root.join("data"));
        let card = session.join("sdmc");
        prepare(&session, &card, X).unwrap();
        collect(&session).unwrap();
        assert!(!session.join("game.sav").exists());
        let main = save_path(&card, X);
        fs::create_dir_all(main.parent().unwrap()).unwrap();
        fs::write(&main, vec![4u8; 0x65600]).unwrap();
        fs::write(main.parent().unwrap().with_extension("metadata"), [0u8; 16]).unwrap();
        collect(&session).unwrap();
        adopt(&session.join("game.sav"), &data, "ab-12").unwrap();
        let kept = save_path(&card_for(&data, "ab-12"), X);
        assert!(kept.is_file() && kept.parent().unwrap().with_extension("metadata").is_file());
        assert!(session.join("game.sav").is_file() && !card.exists());
        fs::remove_dir_all(root).unwrap();
    }

    #[test]
    fn private_settings_point_at_the_card_and_keep_everything_else() {
        let root = folder("ini");
        let (home, card) = (root.join("home"), root.join("card one"));
        fs::create_dir_all(home.join("user/config")).unwrap();
        let file = home.join("user/config/qt-config.ini");
        fs::write(&file, "[Controls]\nbutton_a=x\n\n[Data%20Storage]\nuse_custom_storage\\default=true\nuse_custom_storage=false\nasync_fs_operations=true\n\n[UI]\nsdmc_directory=elsewhere\n").unwrap();
        point_at(&home, &card).unwrap();
        point_at(&home, &card).unwrap();
        let text = fs::read_to_string(&file).unwrap();
        assert!(text.contains("button_a=x") && text.contains("async_fs_operations=true") && text.contains("[UI]\nsdmc_directory=elsewhere"));
        assert_eq!(text.matches("use_custom_storage=true").count(), 1);
        assert!(!text.contains("use_custom_storage=false"));
        assert!(text.contains(&format!("sdmc_directory=\"{}/\"", card.display())));
        assert!(card.is_dir());
        assert!(set_ini("", "Data%20Storage", &[("a", "1".into())]).starts_with("[Data%20Storage]\na\\default=false\na=1\n"));
        fs::remove_dir_all(root).unwrap();
    }

    #[test]
    fn the_private_copy_never_takes_the_players_portable_data() {
        let root = folder("copy");
        let install = root.join("install");
        fs::create_dir_all(install.join("user")).unwrap();
        fs::create_dir_all(install.join("plugins")).unwrap();
        fs::write(install.join("azahar.exe"), b"x").unwrap();
        fs::write(install.join("plugins/qt.dll"), b"x").unwrap();
        fs::write(install.join("user/private"), b"x").unwrap();
        copy_folder(&install, &root.join("copy")).unwrap();
        assert!(root.join("copy/azahar.exe").is_file() && root.join("copy/plugins/qt.dll").is_file());
        assert!(!root.join("copy/user").exists());
        fs::remove_dir_all(root).unwrap();
    }
}
