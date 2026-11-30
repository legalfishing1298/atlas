//! Pokémon Colosseum and XD in Dolphin. A GameCube save is one `.gci` file in a memory card folder,
//! so a session gets its own card folder: the save goes in before Dolphin starts and is brought
//! back to `game.sav` afterwards. Facts checked against Dolphin's source (docs/UPSTREAM.md).
use sha2::{Digest, Sha256};
use std::{fs, path::{Path, PathBuf}, time::{SystemTime, UNIX_EPOCH}};

/// The GameCube games Atlas plays: the first three letters of the disc's game code.
const TITLES: [(&str, &str); 2] = [("GC6", "Colosseum"), ("GXX", "XD: Gale of Darkness")];
const DISC_MAGIC: [u8; 4] = [0xC2, 0x33, 0x9F, 0x3D];
const GCI_HEADER: usize = 0x40;
const BLOCK: usize = 0x2000;
/// A full GameCube disc is just under 1.4 GiB.
pub(crate) const MAX_DISC: u64 = 2 * 1024 * 1024 * 1024;

pub(crate) struct Disc {
    pub code: String,
    pub title: String,
    pub revision: u8,
    pub format: &'static str,
}

pub(crate) fn game_for(code: &str) -> Option<&'static str> {
    // Only the regions PKHeX recognises in a save: USA, Europe and Japan.
    if code.len() != 4 || !matches!(code.as_bytes()[3], b'E' | b'P' | b'J') { return None; }
    TITLES.iter().find(|t| code.starts_with(t.0)).map(|t| t.1)
}

/// Every disc image Dolphin opens for GameCube games, as file extensions.
pub(crate) const EXTENSIONS: [&str; 7] = ["iso", "gcm", "rvz", "wia", "gcz", "ciso", "tgc"];

const GCZ_MAGIC: [u8; 4] = 0xB10B_C001u32.to_le_bytes();
const TGC_MAGIC: [u8; 4] = 0xAE0F_38A2u32.to_be_bytes();

/// Reads a Colosseum or XD disc header from a plain image (.iso, .gcm, .nkit.iso) or from the copy of it that
/// RVZ and WIA files keep uncompressed at 0x58. Anything else is not one of these discs.
pub(crate) fn disc(header: &[u8]) -> Option<Disc> {
    if header.len() < 0x80 { return None; }
    let (start, format) = match &header[..4] {
        b"RVZ\x01" => (0x58, "rvz"),
        b"WIA\x01" => (0x58, "wia"),
        _ => (0, "iso"),
    };
    parse(header.get(start..start + 0x60)?, format)
}

/// The same for formats whose disc header is further in (Dolphin's CISOBlob, TGCBlob, CompressedBlob):
/// CISO keeps block 0 at 0x8000 when its map has it, TGC wraps the image after its own header, and GCZ
/// compresses each block with zlib unless the block pointer's top bit marks it stored.
pub(crate) fn disc_in(file: &mut (impl std::io::Read + std::io::Seek), header: &[u8]) -> Option<Disc> {
    use std::io::{Read, SeekFrom};
    if let Some(found) = disc(header) { return Some(found); }
    let mut read_at = |offset: u64, length: usize| -> Option<Vec<u8>> {
        let mut bytes = vec![0u8; length];
        file.seek(SeekFrom::Start(offset)).ok()?;
        file.read_exact(&mut bytes).ok()?;
        Some(bytes)
    };
    let u32le = |b: &[u8], at: usize| u32::from_le_bytes(b[at..at + 4].try_into().unwrap());
    let found = match header.get(..4)? {
        b"CISO" if header.get(8) == Some(&1) => parse(&read_at(0x8000, 0x60)?, "ciso"),
        magic if magic == TGC_MAGIC => {
            let start = u32::from_be_bytes(header[8..12].try_into().unwrap()) as u64;
            parse(&read_at(start, 0x60)?, "tgc")
        }
        magic if magic == GCZ_MAGIC => {
            let (block_size, blocks) = (u32le(header, 24) as usize, u32le(header, 28) as u64);
            if blocks == 0 || block_size < 0x60 || block_size > 64 * 1024 * 1024 { return None; }
            let pointers = read_at(32, 16)?;
            let first = u64::from_le_bytes(pointers[..8].try_into().unwrap());
            let data = 32 + blocks * 12; // after the block pointers (8 bytes each) and hashes (4 bytes each)
            let offset = data + (first & !(1 << 63));
            let disc = if first & (1 << 63) != 0 { read_at(offset, 0x60)? } else {
                let next = if blocks > 1 { u64::from_le_bytes(pointers[8..16].try_into().unwrap()) & !(1 << 63) } else { u64::from_le_bytes(header[8..16].try_into().unwrap()) };
                let length = (next.checked_sub(first)? as usize).min(block_size * 2);
                let mut out = vec![0u8; 0x60];
                flate2::read::ZlibDecoder::new(&read_at(offset, length)?[..]).read_exact(&mut out).ok()?;
                out
            };
            parse(&disc, "gcz")
        }
        _ => None,
    };
    let _ = file.seek(SeekFrom::Start(header.len() as u64));
    found
}

fn parse(disc: &[u8], format: &'static str) -> Option<Disc> {
    if disc.len() < 0x60 || disc[0x1C..0x20] != DISC_MAGIC { return None; }
    let code = std::str::from_utf8(&disc[..4]).ok()?.to_owned();
    game_for(&code)?;
    let title: String = disc[0x20..].iter().take_while(|&&b| b != 0)
        .map(|&b| if b.is_ascii_graphic() || b == b' ' { b as char } else { '?' }).collect();
    Some(Disc { code, title: title.trim().to_owned(), revision: disc[7], format })
}

fn marker(session: &Path) -> PathBuf { session.join("gamecube.json") }
fn card(session: &Path) -> PathBuf { session.join("card") }

/// The game code of a whole `.gci` save file, or None when the bytes are not one.
fn gci_code(bytes: &[u8]) -> Option<&str> {
    if bytes.len() <= GCI_HEADER { return None; }
    let blocks = u16::from_be_bytes([bytes[0x38], bytes[0x39]]) as usize;
    if blocks == 0 || bytes.len() != GCI_HEADER + blocks * BLOCK { return None; }
    std::str::from_utf8(&bytes[..4]).ok()
}
/// The name the card knows a save by.
fn card_name(bytes: &[u8]) -> &[u8] { &bytes[0x08..0x28] }

/// Prepares the session's memory card for one disc. With a `game.sav` (an existing playthrough) the
/// card holds a copy of it; without one the card is empty, for a new game.
pub(crate) fn prepare(session: &Path, disc_code: &str) -> Result<(), String> {
    let save = match fs::read(session.join("game.sav")) {
        Ok(bytes) => Some(bytes),
        Err(e) if e.kind() == std::io::ErrorKind::NotFound => None,
        Err(e) => return Err(format!("Atlas could not read the session save: {e}")),
    };
    if let Some(bytes) = &save {
        let code = gci_code(bytes).ok_or("Dolphin needs the .gci save file. Export it from Dolphin’s Memory Card Manager and add that file to Atlas.")?;
        if code != disc_code {
            return Err(format!("This save is for game code {code}, but the disc is {disc_code}. Choose the disc from the same region."));
        }
    }
    // A card left from an earlier, closed session is set aside, never deleted.
    set_aside(session)?;
    let cards = card(session);
    fs::create_dir_all(&cards).map_err(|e| format!("Atlas could not prepare the memory card: {e}"))?;
    if let Some(bytes) = &save {
        fs::write(cards.join("atlas.gci"), bytes).map_err(|e| format!("Atlas could not prepare the memory card: {e}"))?;
    }
    let record = serde_json::json!({"code": disc_code, "before": save.as_deref().map(digest)});
    fs::write(marker(session), record.to_string()).map_err(|e| e.to_string())
}

fn digest(bytes: &[u8]) -> String { Sha256::digest(bytes).iter().map(|b| format!("{b:02x}")).collect() }

/// Keeps a session's card where it can be found, and forgets that it belongs to a session.
pub(crate) fn set_aside(session: &Path) -> Result<(), String> {
    let cards = card(session);
    if cards.exists() {
        let stamp = SystemTime::now().duration_since(UNIX_EPOCH).map(|d| d.as_nanos()).unwrap_or(0);
        fs::rename(&cards, session.join(format!("card-{stamp}"))).map_err(|e| format!("Atlas could not set the old memory card aside: {e}"))?;
    }
    match fs::remove_file(marker(session)) {
        Err(e) if e.kind() != std::io::ErrorKind::NotFound => Err(e.to_string()),
        _ => Ok(()),
    }
}

/// Brings the save Dolphin left on the session's card back to `game.sav`. Does nothing for sessions
/// that are not GameCube sessions. Ambiguity is refused and leaves every file where it is.
pub(crate) fn collect(session: &Path) -> Result<(), String> {
    let text = match fs::read(marker(session)) {
        Ok(text) => text,
        Err(e) if e.kind() == std::io::ErrorKind::NotFound => return Ok(()),
        Err(e) => return Err(e.to_string()),
    };
    let record: serde_json::Value = serde_json::from_slice(&text).map_err(|_| "Atlas could not read this session’s memory card record.")?;
    let code = record["code"].as_str().ok_or("Atlas could not read this session’s memory card record.")?.to_owned();
    let target = session.join("game.sav");
    let before = fs::read(&target).ok();
    let mut found = vec![];
    for entry in fs::read_dir(card(session)).map_err(|e| format!("The session’s memory card could not be read: {e}"))? {
        let path = entry.map_err(|e| e.to_string())?.path();
        if !path.extension().is_some_and(|e| e.eq_ignore_ascii_case("gci")) { continue; }
        let bytes = fs::read(&path).map_err(|e| format!("The memory card save could not be read: {e}"))?;
        // A half-written file is not the right length for its own header.
        match gci_code(&bytes) {
            Some(found_code) if found_code == code => {}
            Some(_) => continue,
            None if bytes.starts_with(code.as_bytes()) => return Err("The save on the memory card is incomplete. Nothing was changed.".into()),
            None => continue,
        }
        if before.as_ref().is_some_and(|old| card_name(old) != card_name(&bytes)) { continue; }
        found.push(bytes);
    }
    match (found.len(), before) {
        (1, before) => {
            if before.as_ref() == found.first() { return Ok(()); }
            // The card only speaks for the save it was made from.
            if before.as_deref().map(digest) != record["before"].as_str().map(str::to_owned) { return Ok(()); }
            let temporary = session.join("game.sav.tmp");
            fs::write(&temporary, &found[0]).map_err(|e| e.to_string())?;
            fs::File::open(&temporary).and_then(|f| f.sync_all()).map_err(|e| e.to_string())?;
            fs::rename(temporary, target).map_err(|e| e.to_string())
        }
        // A new game that never saved.
        (0, None) => Ok(()),
        (0, Some(_)) => Err("The memory card no longer holds this save. Atlas’s copy was not changed.".into()),
        _ => Err("The memory card holds more than one save for this game. Atlas’s copy was not changed.".into()),
    }
}

/// Removes the session's card once its save has been accepted into Atlas.
pub(crate) fn clear(session: &Path) {
    if marker(session).exists() {
        let _ = fs::remove_dir_all(card(session));
        let _ = fs::remove_file(marker(session));
    }
}

/// Atlas keeps one Dolphin user folder of its own, so controls mapped there last between sessions
/// and the player's own Dolphin settings are never read or changed. The card slot is reset to
/// Dolphin's default (a memory card folder) so the session's card is always the one in use.
pub(crate) fn user_folder(data: &Path) -> Result<PathBuf, String> {
    let user = data.join("emulators").join("dolphin");
    fs::create_dir_all(user.join("Config")).map_err(|e| format!("Atlas could not prepare Dolphin’s settings folder: {e}"))?;
    let settings = user.join("Config/Dolphin.ini");
    if let Ok(text) = fs::read_to_string(&settings) {
        let kept: String = text.lines().filter(|l| l.split('=').next().map_or(true, |k| k.trim() != "SlotA"))
            .map(|l| format!("{l}\n")).collect();
        if kept != text { fs::write(&settings, kept).map_err(|e| e.to_string())?; }
    }
    Ok(user)
}

/// Dolphin's arguments for one session. Settings given with `-C` apply to this run only.
pub(crate) fn args(disc: &Path, session: &Path, user: &Path) -> Result<Vec<String>, String> {
    let cards = card(session).display().to_string();
    // Dolphin cuts a `-C` value at the next '='.
    if cards.contains('=') { return Err("Atlas’s data folder path contains “=”, which Dolphin cannot be given.".into()); }
    let mut args = vec!["-u".to_string(), user.display().to_string()];
    for setting in [
        format!("Dolphin.Core.GCIFolderAPathOverride={cards}"),
        "Dolphin.Display.Fullscreen=True".into(),
        // A fresh user folder would otherwise ask about statistics and offer updates.
        "Dolphin.Analytics.PermissionAsked=True".into(),
        "Dolphin.Analytics.Enabled=False".into(),
        "Dolphin.AutoUpdate.UpdateTrack=".into(),
    ] {
        args.push("-C".into());
        args.push(setting);
    }
    args.push("-e".into());
    args.push(disc.display().to_string());
    Ok(args)
}

#[cfg(test)]
pub(crate) mod tests {
    use super::*;

    /// A generated header only: no game data.
    pub(crate) fn iso(code: &[u8; 4]) -> Vec<u8> {
        let mut bytes = vec![0u8; 0x200];
        bytes[..4].copy_from_slice(code);
        bytes[4..6].copy_from_slice(b"01");
        bytes[0x1C..0x20].copy_from_slice(&DISC_MAGIC);
        bytes[0x20..0x2A].copy_from_slice(b"TEST TITLE");
        bytes
    }
    pub(crate) fn gci(code: &[u8; 4], fill: u8) -> Vec<u8> {
        let mut bytes = vec![0u8; GCI_HEADER + 2 * BLOCK];
        bytes[..4].copy_from_slice(code);
        bytes[0x08..0x0C].copy_from_slice(b"save");
        bytes[0x38..0x3A].copy_from_slice(&2u16.to_be_bytes());
        bytes[GCI_HEADER..].fill(fill);
        bytes
    }
    fn folder(name: &str) -> PathBuf {
        let root = std::env::temp_dir().join(format!("atlas-dolphin-{name}-{}", std::process::id()));
        let _ = fs::remove_dir_all(&root);
        fs::create_dir_all(&root).unwrap();
        root
    }

    #[test]
    fn only_colosseum_and_xd_discs_are_recognised_plain_or_compressed() {
        let plain = disc(&iso(b"GC6E")).unwrap();
        assert_eq!((plain.code.as_str(), plain.format, plain.title.as_str()), ("GC6E", "iso", "TEST TITLE"));
        assert_eq!(game_for("GC6E"), Some("Colosseum"));
        assert_eq!(game_for("GXXP"), Some("XD: Gale of Darkness"));
        let mut rvz = vec![0u8; 0x160];
        rvz[..4].copy_from_slice(b"RVZ\x01");
        rvz[0x58..0xB8].copy_from_slice(&iso(b"GXXJ")[..0x60]);
        assert_eq!(disc(&rvz).map(|d| (d.code, d.format)), Some(("GXXJ".to_string(), "rvz")));
        assert!(disc(&iso(b"GZLE")).is_none());
        assert!(disc(&iso(b"GC6K")).is_none());
        let mut wrong = iso(b"GC6E");
        wrong[0x1C] = 0;
        assert!(disc(&wrong).is_none());
        assert!(disc(&rvz[..0x70]).is_none());
    }

    /// Generated headers in each wrapped format; nothing else of a disc is present.
    #[test]
    fn colosseum_and_xd_are_found_inside_ciso_tgc_and_gcz() {
        use std::io::{Cursor, Write};
        let inner = iso(b"GC6E");
        let mut ciso = vec![0u8; 0x8000];
        ciso[..4].copy_from_slice(b"CISO");
        ciso[4..8].copy_from_slice(&0x20_0000u32.to_le_bytes());
        ciso[8] = 1;
        ciso.extend_from_slice(&inner);
        let mut tgc = vec![0u8; 0x8000];
        tgc[..4].copy_from_slice(&TGC_MAGIC);
        tgc[8..12].copy_from_slice(&0x8000u32.to_be_bytes());
        tgc.extend_from_slice(&inner);
        let mut z = flate2::write::ZlibEncoder::new(Vec::new(), flate2::Compression::default());
        z.write_all(&inner).unwrap();
        let block = z.finish().unwrap();
        let mut gcz = vec![0u8; 32];
        gcz[..4].copy_from_slice(&GCZ_MAGIC);
        gcz[8..16].copy_from_slice(&(block.len() as u64).to_le_bytes());
        gcz[16..24].copy_from_slice(&(inner.len() as u64).to_le_bytes());
        gcz[24..28].copy_from_slice(&0x4000u32.to_le_bytes());
        gcz[28..32].copy_from_slice(&1u32.to_le_bytes());
        gcz.extend_from_slice(&0u64.to_le_bytes()); // block 0 at the start of the data, compressed
        gcz.extend_from_slice(&0u32.to_le_bytes()); // its hash (unchecked here)
        gcz.extend_from_slice(&block);
        gcz.resize(0x400, 0);
        for (bytes, format) in [(ciso, "ciso"), (tgc, "tgc"), (gcz, "gcz")] {
            let header = bytes[..0x160].to_vec();
            let found = disc_in(&mut Cursor::new(bytes), &header).unwrap();
            assert_eq!((found.code.as_str(), found.format), ("GC6E", format));
        }
        let mut other = vec![0u8; 0x400];
        other[..4].copy_from_slice(b"CISO"); // block 0 missing from the map
        assert!(disc_in(&mut Cursor::new(other.clone()), &other[..0x160]).is_none());
    }

    #[test]
    fn a_session_card_holds_the_save_and_brings_the_played_one_back() {
        let session = folder("round");
        let before = gci(b"GC6E", 1);
        fs::write(session.join("game.sav"), &before).unwrap();
        prepare(&session, "GC6E").unwrap();
        assert_eq!(fs::read(session.join("card/atlas.gci")).unwrap(), before);
        // Nothing played: unchanged. Another game's save on the card is ignored.
        fs::write(session.join("card/other.gci"), gci(b"GZLE", 9)).unwrap();
        collect(&session).unwrap();
        assert_eq!(fs::read(session.join("game.sav")).unwrap(), before);
        let played = gci(b"GC6E", 2);
        fs::write(session.join("card/atlas.gci"), &played).unwrap();
        collect(&session).unwrap();
        assert_eq!(fs::read(session.join("game.sav")).unwrap(), played);
        clear(&session);
        assert!(!session.join("card").exists());
        collect(&session).unwrap(); // no longer a GameCube session
        fs::remove_dir_all(session).unwrap();
    }

    #[test]
    fn a_missing_doubled_or_half_written_card_save_changes_nothing() {
        let session = folder("refuse");
        let before = gci(b"GXXE", 1);
        fs::write(session.join("game.sav"), &before).unwrap();
        prepare(&session, "GXXE").unwrap();
        let on_card = session.join("card/atlas.gci");
        fs::write(&on_card, &gci(b"GXXE", 2)[..GCI_HEADER + 100]).unwrap();
        assert!(collect(&session).unwrap_err().contains("incomplete"));
        fs::remove_file(&on_card).unwrap();
        assert!(collect(&session).unwrap_err().contains("no longer holds"));
        fs::write(&on_card, gci(b"GXXE", 2)).unwrap();
        fs::write(session.join("card/copy.gci"), gci(b"GXXE", 3)).unwrap();
        assert!(collect(&session).unwrap_err().contains("more than one"));
        assert_eq!(fs::read(session.join("game.sav")).unwrap(), before);
        // The next launch keeps what was on the old card.
        prepare(&session, "GXXE").unwrap();
        let aside = fs::read_dir(&session).unwrap().flatten().find(|e| e.file_name().to_string_lossy().starts_with("card-")).unwrap();
        assert!(aside.path().join("copy.gci").is_file());
        fs::remove_dir_all(session).unwrap();
    }

    #[test]
    fn an_old_card_never_replaces_a_newer_session_save() {
        let session = folder("stale");
        fs::write(session.join("game.sav"), gci(b"GC6E", 1)).unwrap();
        prepare(&session, "GC6E").unwrap();
        fs::write(session.join("card/atlas.gci"), gci(b"GC6E", 2)).unwrap();
        // A later session wrote its own save and stopped before making a card.
        fs::write(session.join("game.sav"), gci(b"GC6E", 3)).unwrap();
        collect(&session).unwrap();
        assert_eq!(fs::read(session.join("game.sav")).unwrap(), gci(b"GC6E", 3));
        // Discarding sets the card aside, so it can no longer be collected.
        set_aside(&session).unwrap();
        assert!(!marker(&session).exists() && !session.join("card").exists());
        collect(&session).unwrap();
        fs::remove_dir_all(session).unwrap();
    }

    #[test]
    fn a_new_game_starts_with_an_empty_card_and_takes_its_first_save() {
        let session = folder("new");
        prepare(&session, "GC6P").unwrap();
        collect(&session).unwrap();
        assert!(!session.join("game.sav").exists());
        fs::write(session.join("card/01-GC6P-save.gci"), gci(b"GC6P", 4)).unwrap();
        collect(&session).unwrap();
        assert_eq!(fs::read(session.join("game.sav")).unwrap(), gci(b"GC6P", 4));
        fs::remove_dir_all(session).unwrap();
    }

    #[test]
    fn another_region_or_a_save_without_its_card_header_is_refused_before_launch() {
        let session = folder("region");
        fs::write(session.join("game.sav"), gci(b"GC6P", 1)).unwrap();
        assert!(prepare(&session, "GC6E").unwrap_err().contains("same region"));
        fs::write(session.join("game.sav"), vec![0u8; 0x60000]).unwrap();
        assert!(prepare(&session, "GC6E").unwrap_err().contains(".gci"));
        assert!(!session.join("card").exists());
        fs::remove_dir_all(session).unwrap();
    }

    #[test]
    fn dolphin_gets_its_own_settings_folder_and_the_sessions_card() {
        let data = folder("user");
        let user = user_folder(&data).unwrap();
        fs::write(user.join("Config/Dolphin.ini"), "[Core]\nSlotA = 1\nSlotB = 255\n").unwrap();
        user_folder(&data).unwrap();
        assert_eq!(fs::read_to_string(user.join("Config/Dolphin.ini")).unwrap(), "[Core]\nSlotB = 255\n");
        let session = data.join("sessions/one");
        let args = args(Path::new("/games/colosseum.rvz"), &session, &user).unwrap();
        assert_eq!(args[0], "-u");
        assert!(args[1].starts_with(&data.display().to_string()));
        assert!(args.contains(&format!("Dolphin.Core.GCIFolderAPathOverride={}", session.join("card").display())));
        assert_eq!(&args[args.len() - 2..], ["-e", "/games/colosseum.rvz"]);
        assert!(super::args(Path::new("/d.iso"), Path::new("/a=b"), &user).is_err());
        fs::remove_dir_all(data).unwrap();
    }
}
