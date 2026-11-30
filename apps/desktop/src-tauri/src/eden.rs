//! The Switch Pokémon games in Eden. Atlas runs its own private Eden whose keys and firmware are
//! files the player chooses: Atlas supplies none, downloads none and never sends them anywhere
//! (they are not part of any export or sync). Each playthrough has its own save folder; the main
//! save file goes in before Eden starts and comes back to `game.sav` afterwards.
//! Facts checked against Eden's source (docs/UPSTREAM.md).
use crate::azahar::{private_runtime, replace, set_ini};
use sha2::{Digest, Sha256};
use std::{fs, io::Read, path::{Path, PathBuf}, time::{SystemTime, UNIX_EPOCH}};

/// A Switch game card holds at most 32 GB; dumps with updates can be larger.
pub(crate) const MAX_ROM: u64 = 64 * 1024 * 1024 * 1024;
const MAX_SAVE: usize = 16 * 1024 * 1024;

/// Title ID, game (PKHeX's name) and the file inside the game's save folder that Atlas manages.
const TITLES: [(u64, &str, &str); 10] = [
    (0x0100_03F0_03A3_4000, "Let's Go, Pikachu!", "savedata.bin"),
    (0x0100_1870_03A3_6000, "Let's Go, Eevee!", "savedata.bin"),
    (0x0100_ABF0_0896_8000, "Sword", "main"),
    (0x0100_8DB0_08C2_C000, "Shield", "main"),
    (0x0100_0000_11D9_0000, "Brilliant Diamond", "SaveData.bin"),
    (0x0100_18E0_11D9_2000, "Shining Pearl", "SaveData.bin"),
    (0x0100_1F50_10DF_A000, "Legends: Arceus", "main"),
    (0x0100_A3D0_08C5_C000, "Scarlet", "main"),
    (0x0100_8F60_08C5_E000, "Violet", "main"),
    (0x0100_F430_08C4_4000, "Legends: Z-A", "main"),
];

fn plain(text: &str) -> String { text.chars().filter(char::is_ascii_alphanumeric).collect::<String>().to_ascii_lowercase() }

pub(crate) fn title_for(game: &str) -> Option<u64> {
    TITLES.iter().find(|t| plain(t.1) == plain(game)).map(|t| t.0)
}
pub(crate) fn supports(game: &str) -> bool { title_for(game).is_some() }
fn managed(title: u64) -> Option<&'static str> { TITLES.iter().find(|t| t.0 == title).map(|t| t.2) }

/// Switch game files are encrypted, so Atlas goes by the file's name: the game's name or title ID.
/// A name that fits none, or more than one, is refused. What the game saves is what proves it.
pub(crate) fn game_from_filename(name: &str) -> Option<&'static str> {
    let plain_name = plain(name);
    let mut found = TITLES.iter().filter(|t| plain_name.contains(&format!("{:016x}", t.0)) || plain_name.contains(&plain(t.1)));
    match (found.next(), found.next()) { (Some(t), None) => Some(t.1), _ => None }
}

/// "nsp" or "xci" from a game file's first bytes.
pub(crate) fn format_of(header: &[u8]) -> Option<&'static str> {
    if header.starts_with(b"PFS0") { Some("nsp") }
    else if header.get(0x100..0x104) == Some(b"HEAD".as_slice()) { Some("xci") }
    else { None }
}

fn base(data: &Path) -> PathBuf { data.join("emulators/eden") }
/// The folder Eden treats as home: its `user` folder holds keys, firmware, settings and profile.
fn home(data: &Path) -> PathBuf {
    if cfg!(target_os = "macos") || cfg!(windows) { base(data).join("app") } else { base(data) }
}
fn user(data: &Path) -> PathBuf { home(data).join("user") }
fn firmware_folder(data: &Path) -> PathBuf { user(data).join("nand/system/Contents/registered") }
/// The save folder that belongs to one playthrough, kept between sessions.
pub(crate) fn card_for(data: &Path, save_id: &str) -> PathBuf { base(data).join("cards").join(save_id) }

/// The profile Eden made in Atlas's own folder, as it names save folders: the ID's bytes reversed.
fn profile(data: &Path) -> Option<String> {
    let mut bytes = Vec::new();
    fs::File::open(user(data).join("nand/system/save/8000000000000010/su/avators/profiles.dat")).ok()?
        .take(0x1000).read_to_end(&mut bytes).ok()?;
    // 0x10 bytes of padding, then 0xC8-byte users; an unused slot has an all-zero ID.
    let id = bytes.get(0x10..).and_then(|rest| rest.chunks_exact(0xC8).map(|u| &u[..16]).find(|id| id.iter().any(|&b| b != 0)))?;
    Some(id.iter().rev().map(|b| format!("{b:02X}")).collect())
}

pub(crate) struct Status { pub keys: bool, pub firmware: usize, pub profile: bool }
pub(crate) fn status(data: &Path) -> Status {
    let firmware = fs::read_dir(firmware_folder(data)).map(|d| d.flatten()
        .filter(|e| e.path().extension().is_some_and(|x| x == "nca")).count()).unwrap_or(0);
    Status { keys: user(data).join("keys/prod.keys").is_file(), firmware, profile: profile(data).is_some() }
}

/// A key file is lines of `name = hexadecimal`. Its values are never kept, shown or logged.
fn looks_like_keys(path: &Path) -> bool {
    let mut text = String::new();
    if fs::File::open(path).and_then(|f| f.take(1024 * 1024 + 1).read_to_string(&mut text)).is_err() || text.len() > 1024 * 1024 { return false; }
    let mut pairs = 0;
    for line in text.lines().map(str::trim).filter(|l| !l.is_empty() && !l.starts_with([';', '#'])) {
        let Some((name, value)) = line.split_once('=') else { return false };
        let value = value.trim();
        if name.trim().is_empty() || value.is_empty() || !value.bytes().all(|b| b.is_ascii_hexdigit()) { return false; }
        pairs += 1;
    }
    pairs > 0
}

fn private(path: &Path) {
    #[cfg(unix)]
    { use std::os::unix::fs::PermissionsExt; let _ = fs::set_permissions(path, fs::Permissions::from_mode(0o600)); }
    #[cfg(not(unix))] let _ = path;
}

/// Copies the player's chosen `prod.keys`, and `title.keys` beside it if there is one, into Atlas's Eden.
pub(crate) fn import_keys(data: &Path, chosen: &Path) -> Result<(), String> {
    if chosen.file_name().and_then(|n| n.to_str()) != Some("prod.keys") || !looks_like_keys(chosen) {
        return Err("Choose the prod.keys file you made from your own console.".into());
    }
    let folder = user(data).join("keys");
    let failed = |e: std::io::Error| format!("The keys could not be copied: {e}");
    fs::create_dir_all(&folder).map_err(failed)?;
    let title = chosen.with_file_name("title.keys");
    for source in [Some(chosen.to_path_buf()), Some(title).filter(|t| t.is_file() && looks_like_keys(t))].into_iter().flatten() {
        let target = folder.join(source.file_name().expect("a key file has a name"));
        fs::copy(&source, &target).map_err(failed)?;
        private(&target);
    }
    Ok(())
}

/// Installs the `.nca` files of a firmware folder the player chose, replacing what was there only
/// once every file has been copied.
pub(crate) fn import_firmware(data: &Path, chosen: &Path) -> Result<usize, String> {
    let failed = |e: std::io::Error| format!("The firmware could not be copied: {e}");
    let files: Vec<PathBuf> = fs::read_dir(chosen).map_err(failed)?.flatten().map(|e| e.path())
        .filter(|p| p.is_file() && p.extension().is_some_and(|x| x.eq_ignore_ascii_case("nca"))).collect();
    if files.is_empty() { return Err("That folder holds no firmware (.nca) files.".into()); }
    let target = firmware_folder(data);
    let (incoming, old) = (target.with_extension("incoming"), target.with_extension("previous"));
    if incoming.exists() { fs::remove_dir_all(&incoming).map_err(failed)?; }
    fs::create_dir_all(&incoming).map_err(failed)?;
    for file in &files { fs::copy(file, incoming.join(file.file_name().expect("a listed file has a name"))).map_err(failed)?; }
    if old.exists() { fs::remove_dir_all(&old).map_err(failed)?; }
    if target.exists() { fs::rename(&target, &old).map_err(failed)?; }
    fs::rename(&incoming, &target).map_err(failed)?;
    Ok(files.len())
}

/// The same from a .zip of that folder: unpacked into a scratch folder that is removed afterwards.
pub(crate) fn import_firmware_zip(data: &Path, chosen: &Path) -> Result<usize, String> {
    let work = base(data).join("firmware-unpack");
    let failed = |e: std::io::Error| format!("The firmware could not be unpacked: {e}");
    if work.exists() { fs::remove_dir_all(&work).map_err(failed)?; }
    fs::create_dir_all(&work).map_err(failed)?;
    let result = crate::emulator_install::unzip(chosen, &work).and_then(|()| {
        let folder = firmware_inside(&work, 3)?.ok_or("That .zip holds no firmware (.nca) files.")?;
        import_firmware(data, &folder)
    });
    let _ = fs::remove_dir_all(&work);
    result
}

/// The folder in an unpacked .zip that holds the `.nca` files. Links are refused: they could point anywhere.
fn firmware_inside(folder: &Path, depth: usize) -> Result<Option<PathBuf>, String> {
    let mut entries = Vec::new();
    for entry in fs::read_dir(folder).map_err(|e| e.to_string())?.flatten() {
        let kind = entry.file_type().map_err(|e| e.to_string())?;
        if kind.is_symlink() { return Err("That .zip holds links, not just firmware files.".into()); }
        entries.push((entry.path(), kind.is_dir()));
    }
    if entries.iter().any(|(p, dir)| !dir && p.extension().is_some_and(|x| x.eq_ignore_ascii_case("nca"))) { return Ok(Some(folder.to_path_buf())); }
    if depth > 0 {
        for (path, _) in entries.iter().filter(|(_, dir)| *dir) {
            if let Some(found) = firmware_inside(path, depth - 1)? { return Ok(Some(found)); }
        }
    }
    Ok(None)
}

/// The private program and the folder to run it in.
pub(crate) fn runtime(data: &Path, installed: &Path) -> Result<(PathBuf, PathBuf), String> {
    private_runtime(home(data), installed, "Eden", "eden")
}

/// Whether a game can be started: Eden needs the player's keys, firmware and a profile.
pub(crate) fn ready(data: &Path) -> Result<(), String> {
    let status = status(data);
    if !status.keys { return Err("Add your prod.keys in Settings > Emulation first.".into()); }
    if status.firmware == 0 { return Err("Add your firmware folder in Settings > Emulation first.".into()); }
    if !status.profile { return Err("Open Eden once from Settings > Emulation, then quit it, so it can make its player profile.".into()); }
    Ok(())
}

/// Points Atlas's Eden settings at a playthrough's save folder, leaving every other setting.
pub(crate) fn point_at(data: &Path, card: &Path) -> Result<(), String> {
    fs::create_dir_all(card).map_err(|e| format!("Atlas could not prepare the save folder: {e}"))?;
    let config = user(data).join("config");
    fs::create_dir_all(&config).map_err(|e| format!("Atlas could not prepare Eden’s settings folder: {e}"))?;
    let file = config.join("qt-config.ini");
    let text = match fs::read_to_string(&file) {
        Ok(text) => text,
        Err(e) if e.kind() == std::io::ErrorKind::NotFound => String::new(),
        Err(e) => return Err(format!("Atlas could not read Eden’s settings: {e}")),
    };
    // Eden strips quotes and folds "//", so the path is written bare with forward slashes.
    let folder = card.display().to_string().replace('\\', "/");
    if folder.contains('"') || folder.contains("//") { return Err("Atlas’s data folder path can’t be given to Eden.".into()); }
    replace(&file, set_ini(&text, "Data%20Storage", &[("save_directory", folder)]).as_bytes(), &config)
}

fn save_path(card: &Path, profile: &str, title: u64) -> Option<PathBuf> {
    Some(card.join("user/save/0000000000000000").join(profile).join(format!("{title:016X}")).join(managed(title)?))
}
fn marker(session: &Path) -> PathBuf { session.join("eden.json") }
fn digest(bytes: &[u8]) -> String { Sha256::digest(bytes).iter().map(|b| format!("{b:02x}")).collect() }
fn read_optional(path: &Path) -> Result<Option<Vec<u8>>, String> {
    let mut bytes = Vec::new();
    match fs::File::open(path) {
        Ok(file) => {
            file.take(MAX_SAVE as u64 + 1).read_to_end(&mut bytes).map_err(|e| format!("Atlas could not read the Switch save: {e}"))?;
            if bytes.len() > MAX_SAVE { return Err("The Switch save is larger than Atlas accepts.".into()); }
            Ok(Some(bytes))
        }
        Err(e) if e.kind() == std::io::ErrorKind::NotFound => Ok(None),
        Err(e) => Err(format!("Atlas could not read the Switch save: {e}")),
    }
}

/// Prepares a playthrough's save folder. With a `game.sav` the game's save file receives it, keeping
/// a differing one under `previous`. Without one (a new game) the folder starts empty.
pub(crate) fn prepare(data: &Path, session: &Path, card: &Path, game: Option<&str>) -> Result<(), String> {
    let profile = profile(data).ok_or("Open Eden once from Settings > Emulation first.")?;
    let make = |path: &Path| fs::create_dir_all(path).map_err(|e| format!("Atlas could not prepare the save folder: {e}"));
    let save = read_optional(&session.join("game.sav"))?;
    make(card)?;
    let title = game.and_then(title_for);
    if let Some(bytes) = &save {
        let title = title.ok_or("Atlas can’t play that Switch game.")?;
        if bytes.is_empty() { return Err("This save file is empty.".into()); }
        let main = save_path(card, &profile, title).ok_or("Atlas can’t play that Switch game.")?;
        let held = read_optional(&main)?;
        if held.as_ref() != Some(bytes) {
            if let Some(old) = held {
                let previous = card.join("previous");
                make(&previous)?;
                let stamp = SystemTime::now().duration_since(UNIX_EPOCH).map(|d| d.as_nanos()).unwrap_or(0);
                replace(&previous.join(format!("save-{stamp}")), &old, card)?;
            }
            make(main.parent().expect("the save has a folder"))?;
            replace(&main, bytes, card)?;
        }
    }
    let record = serde_json::json!({"card": card, "profile": profile, "title": save.as_ref().and(title), "before": save.as_deref().map(digest)});
    fs::write(marker(session), record.to_string()).map_err(|e| e.to_string())
}

/// Brings the game's save back to `game.sav`. Does nothing for sessions that are not Eden sessions.
pub(crate) fn collect(session: &Path) -> Result<(), String> {
    let Some(text) = read_optional(&marker(session))? else { return Ok(()) };
    let unreadable = "Atlas could not read this session’s save folder record.";
    let record: serde_json::Value = serde_json::from_slice(&text).map_err(|_| unreadable)?;
    let card = PathBuf::from(record["card"].as_str().ok_or(unreadable)?);
    let profile = record["profile"].as_str().ok_or(unreadable)?;
    let target = session.join("game.sav");
    let before = read_optional(&target)?;
    // A new game may have saved under any of the known titles; exactly one is the answer.
    let titles: Vec<u64> = match record["title"].as_u64() { Some(t) => vec![t], None => TITLES.iter().map(|t| t.0).collect() };
    let mut found = vec![];
    for title in titles {
        if let Some(bytes) = read_optional(&save_path(&card, profile, title).ok_or(unreadable)?)? { found.push(bytes); }
    }
    if found.len() > 1 { return Err("The game wrote saves for more than one title. Nothing was changed.".into()); }
    let Some(played) = found.pop() else {
        return match before { None => Ok(()), Some(_) => Err("The save folder no longer holds this save. Atlas’s copy was not changed.".into()) };
    };
    if before.as_ref() == Some(&played) { return Ok(()); }
    if played.is_empty() { return Err("The Switch save is empty. Atlas’s copy was not changed.".into()); }
    // The folder only speaks for the save it was given.
    if before.as_deref().map(digest) != record["before"].as_str().map(str::to_owned) { return Ok(()); }
    replace(&target, &played, session)
}

pub(crate) fn release(session: &Path) { let _ = fs::remove_file(marker(session)); }

/// After a new game's save is added to Atlas, its save folder becomes that playthrough's.
pub(crate) fn adopt(save: &Path, data: &Path, save_id: &str) -> Result<(), String> {
    let Some(folder) = save.parent() else { return Ok(()) };
    let (played, card) = (folder.join("switch"), card_for(data, save_id));
    if !marker(folder).is_file() || !played.is_dir() || card.exists() { return Ok(()); }
    fs::create_dir_all(card.parent().expect("cards have a parent"))
        .and_then(|_| fs::rename(played, card))
        .map_err(|e| format!("The save was added, but its folder could not be kept: {e}"))?;
    release(folder);
    Ok(())
}

#[cfg(test)]
pub(crate) mod tests {
    use super::*;

    fn folder(name: &str) -> PathBuf {
        let root = std::env::temp_dir().join(format!("atlas-eden-{name}-{}", std::process::id()));
        let _ = fs::remove_dir_all(&root);
        fs::create_dir_all(root.join("session")).unwrap();
        root
    }
    /// Stand-ins only: no real key, firmware or profile.
    pub(crate) fn set_up(data: &Path) {
        let user = user(data);
        fs::create_dir_all(user.join("keys")).unwrap();
        fs::write(user.join("keys/prod.keys"), "not_a_key = 00\n").unwrap();
        fs::create_dir_all(firmware_folder(data)).unwrap();
        fs::write(firmware_folder(data).join("fake.nca"), b"x").unwrap();
        let avators = user.join("nand/system/save/8000000000000010/su/avators");
        fs::create_dir_all(&avators).unwrap();
        let mut profiles = vec![0u8; 0x650];
        for i in 0..16 { profiles[0x10 + i] = i as u8; }
        fs::write(avators.join("profiles.dat"), profiles).unwrap();
    }
    const PROFILE: &str = "0F0E0D0C0B0A09080706050403020100";

    #[test]
    fn games_are_known_by_name_or_title_id_and_ambiguity_is_refused() {
        assert_eq!(game_from_filename("Pokemon Brilliant Diamond [v0].nsp"), Some("Brilliant Diamond"));
        assert_eq!(game_from_filename("game [0100A3D008C5C000].xci"), Some("Scarlet"));
        assert_eq!(game_from_filename("Pokemon Legends Arceus.xci"), Some("Legends: Arceus"));
        assert_eq!(game_from_filename("sword shield.xci"), None);
        assert_eq!(game_from_filename("some other game.nsp"), None);
        assert!(supports("Let's Go, Pikachu!") && supports("Legends: Z-A") && !supports("Platinum"));
        assert_eq!(format_of(b"PFS0rest"), Some("nsp"));
        let mut card = vec![0u8; 0x200];
        card[0x100..0x104].copy_from_slice(b"HEAD");
        assert_eq!((format_of(&card), format_of(&[0u8; 0x200])), (Some("xci"), None));
    }

    #[test]
    fn only_a_chosen_key_file_and_firmware_folder_are_copied_in() {
        let root = folder("import");
        let (data, chosen) = (root.join("data"), root.join("mine"));
        fs::create_dir_all(chosen.join("firmware")).unwrap();
        assert!(ready(&data).unwrap_err().contains("prod.keys"));
        fs::write(chosen.join("other.txt"), "a = 00").unwrap();
        assert!(import_keys(&data, &chosen.join("other.txt")).is_err());
        fs::write(chosen.join("prod.keys"), "just some words").unwrap();
        assert!(import_keys(&data, &chosen.join("prod.keys")).is_err());
        fs::write(chosen.join("prod.keys"), "; stand-in\nnot_a_key = 00ff\n").unwrap();
        fs::write(chosen.join("title.keys"), "00 = 11\n").unwrap();
        fs::write(chosen.join("unrelated"), "x").unwrap();
        import_keys(&data, &chosen.join("prod.keys")).unwrap();
        let held: Vec<_> = fs::read_dir(user(&data).join("keys")).unwrap().flatten().map(|e| e.file_name()).collect();
        assert_eq!(held.len(), 2);
        assert!(ready(&data).unwrap_err().contains("firmware"));
        assert!(import_firmware(&data, &chosen.join("firmware")).is_err());
        fs::write(chosen.join("firmware/a.nca"), b"x").unwrap();
        fs::write(chosen.join("firmware/notes.txt"), b"x").unwrap();
        assert_eq!(import_firmware(&data, &chosen.join("firmware")).unwrap(), 1);
        assert_eq!(import_firmware(&data, &chosen.join("firmware")).unwrap(), 1);
        assert!(ready(&data).unwrap_err().contains("Open Eden once"));
        #[cfg(target_os = "macos")]
        {
            let zip = chosen.join("firmware.zip");
            let pack = |zip: &Path| assert!(std::process::Command::new("/usr/bin/ditto")
                .args(["-c", "-k", "--keepParent"]).arg(chosen.join("firmware")).arg(zip).status().unwrap().success());
            pack(&zip);
            assert_eq!(import_firmware_zip(&data, &zip).unwrap(), 1);
            assert!(!base(&data).join("firmware-unpack").exists());
            std::os::unix::fs::symlink("/etc/hosts", chosen.join("firmware/link.nca")).unwrap();
            let linked = chosen.join("linked.zip");
            pack(&linked);
            assert!(import_firmware_zip(&data, &linked).unwrap_err().contains("links"));
        }
        set_up(&data);
        ready(&data).unwrap();
        assert_eq!(profile(&data).as_deref(), Some(PROFILE));
        fs::remove_dir_all(root).unwrap();
    }

    #[test]
    fn a_playthroughs_folder_receives_the_save_and_returns_the_played_one() {
        let root = folder("round");
        let (data, session, card) = (root.join("data"), root.join("session"), root.join("card"));
        set_up(&data);
        fs::write(session.join("game.sav"), [1u8; 64]).unwrap();
        prepare(&data, &session, &card, Some("Brilliant Diamond")).unwrap();
        let main = card.join("user/save/0000000000000000").join(PROFILE).join("0100000011D90000/SaveData.bin");
        assert_eq!(fs::read(&main).unwrap(), [1u8; 64]);
        collect(&session).unwrap();
        fs::write(&main, [2u8; 80]).unwrap(); // Switch saves may change size
        collect(&session).unwrap();
        assert_eq!(fs::read(session.join("game.sav")).unwrap(), [2u8; 80]);
        release(&session);
        fs::write(session.join("game.sav"), [3u8; 64]).unwrap();
        prepare(&data, &session, &card, Some("Brilliant Diamond")).unwrap();
        assert_eq!(fs::read_dir(card.join("previous")).unwrap().count(), 1);
        fs::remove_file(&main).unwrap();
        assert!(collect(&session).unwrap_err().contains("no longer holds"));
        assert_eq!(fs::read(session.join("game.sav")).unwrap(), [3u8; 64]);
        fs::remove_dir_all(root).unwrap();
    }

    #[test]
    fn a_new_game_is_identified_by_what_it_saves_and_keeps_its_folder() {
        let root = folder("new");
        let (data, session) = (root.join("data"), root.join("session"));
        set_up(&data);
        let card = session.join("switch");
        prepare(&data, &session, &card, None).unwrap();
        collect(&session).unwrap();
        assert!(!session.join("game.sav").exists());
        let saves = card.join("user/save/0000000000000000").join(PROFILE);
        for title in ["0100ABF008968000", "01008DB008C2C000"] {
            fs::create_dir_all(saves.join(title)).unwrap();
            fs::write(saves.join(title).join("main"), [4u8; 32]).unwrap();
        }
        assert!(collect(&session).unwrap_err().contains("more than one"));
        fs::remove_dir_all(saves.join("01008DB008C2C000")).unwrap();
        collect(&session).unwrap();
        assert_eq!(fs::read(session.join("game.sav")).unwrap(), [4u8; 32]);
        adopt(&session.join("game.sav"), &data, "ab-1").unwrap();
        assert!(card_for(&data, "ab-1").is_dir() && !card.exists());
        fs::remove_dir_all(root).unwrap();
    }

    #[test]
    fn eden_settings_point_at_the_playthrough_and_keep_the_rest() {
        let root = folder("ini");
        let (data, card) = (root.join("data"), root.join("my card"));
        let config = user(&data).join("config");
        fs::create_dir_all(&config).unwrap();
        fs::write(config.join("qt-config.ini"), "[Controls]\nplayer_0_button_a=x\n[Data%20Storage]\nsave_directory\\default=true\nsave_directory=\n").unwrap();
        point_at(&data, &card).unwrap();
        let text = fs::read_to_string(config.join("qt-config.ini")).unwrap();
        assert!(text.contains("player_0_button_a=x"));
        assert!(text.contains(&format!("save_directory\\default=false\nsave_directory={}\n", card.display())));
        assert_eq!(text.matches("save_directory=").count(), 1);
        fs::remove_dir_all(root).unwrap();
    }
}
