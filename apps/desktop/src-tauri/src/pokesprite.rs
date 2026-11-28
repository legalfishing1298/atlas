//! PokéSprite icons bundled in `art/pokesprite` (private use; see art/README.md). Every file is reached through the
//! explicit identifiers in `map.json`, which `scripts/pokesprite-import.mjs` writes; nothing is looked up by guesswork.
use base64::Engine;
use serde_json::Value;
use std::path::{Component, Path, PathBuf};
use std::sync::OnceLock;

static MAP: OnceLock<Option<Value>> = OnceLock::new();

fn load(root: &Path) -> Option<Value> {
    serde_json::from_slice(&std::fs::read(root.join("map.json")).ok()?).ok()
}

/// The file `map.json` names for this identifier, relative to `art/pokesprite`, or None when PokéSprite has none.
/// kind: "pokemon" (key `species:shiny:gender`, base form only), "ribbon" (PKHeX ribbon property, or `RibbonCountG3Cool:2`
/// for one tier of a Gen 3 contest count), "origin" (PKHeX OriginMark name), "ball" (PKHeX Ball value), "item" (national item index).
pub fn resolve(map: &Value, kind: &str, key: &str) -> Option<String> {
    let text = |v: &Value| v.as_str().map(str::to_owned);
    match kind {
        "pokemon" => {
            let mut parts = key.split(':');
            let (species, shiny, gender) = (parts.next()?, parts.next()? == "1", parts.next()?);
            let entry = map.get("species")?.get(species)?;
            let slug = entry.get("slug")?.as_str()?;
            // A female file exists only for species whose appearance differs; otherwise the shared icon is exact.
            let female = gender == "1" && entry.get("female").and_then(Value::as_bool).unwrap_or(false);
            Some(format!("pokemon/{}{}{slug}.png", if shiny { "shiny/" } else { "" }, if female { "female/" } else { "" }))
        }
        "ribbon" => {
            let (id, tier) = key.split_once(':').map_or((key, None), |(id, tier)| (id, Some(tier)));
            let entry = map.get("ribbons")?.get(id)?;
            match tier { Some(t) => text(entry.get("tiers")?.get(t)?.get("file")?), None => text(entry.get("file")?) }
        }
        "origin" => text(map.get("origins")?.get(key)?.get("file")?),
        "ball" => text(map.get("balls")?.get(key)?),
        "item" => text(map.get("items")?.get(key)?),
        _ => None,
    }
}

/// Reads one mapped icon as a data URI. Paths that leave the folder or are not PNG files are refused.
pub fn read(art: &Path, kind: &str, key: &str) -> Option<String> {
    let root = art.join("pokesprite");
    let map = MAP.get_or_init(|| load(&root)).as_ref()?;
    let relative = PathBuf::from(resolve(map, kind, key)?);
    if !relative.components().all(|c| matches!(c, Component::Normal(_))) || relative.extension()? != "png" { return None; }
    let bytes = std::fs::read(root.join(relative)).ok()?;
    if bytes.len() > 262_144 || !bytes.starts_with(&[0x89, b'P', b'N', b'G']) { return None; }
    Some(format!("data:image/png;base64,{}", base64::engine::general_purpose::STANDARD.encode(bytes)))
}

#[cfg(test)]
mod tests {
    use super::*;
    fn map() -> Value { load(&PathBuf::from(env!("CARGO_MANIFEST_DIR")).join("../../../art/pokesprite")).expect("art/pokesprite/map.json") }

    #[test]
    fn identifiers_map_to_the_right_files() {
        let map = map();
        assert_eq!(resolve(&map, "pokemon", "25:0:0").as_deref(), Some("pokemon/pikachu.png"));
        assert_eq!(resolve(&map, "pokemon", "25:1:1").as_deref(), Some("pokemon/shiny/female/pikachu.png"));
        // No visible gender difference: the female uses the shared icon.
        assert_eq!(resolve(&map, "pokemon", "133:0:1").as_deref(), Some("pokemon/eevee.png"));
        // Gen 9 is not in the pinned PokéSprite revision.
        assert_eq!(resolve(&map, "pokemon", "906:0:0"), None);
        assert_eq!(resolve(&map, "ribbon", "RibbonG3BeautyMaster").as_deref(), Some("ribbon/beauty-ribbon-master-hoenn.png"));
        assert_eq!(resolve(&map, "ribbon", "RibbonCountG3Cool:4").as_deref(), Some("ribbon/cool-ribbon-master-hoenn.png"));
        assert_eq!(resolve(&map, "ribbon", "RibbonMarkLunchtime").as_deref(), Some("mark/lunchtime-mark.png"));
        assert_eq!(resolve(&map, "origin", "GameBoy").as_deref(), Some("origin/game-boy.png"));
        assert_eq!(resolve(&map, "origin", "Gen8Galar").as_deref(), Some("origin/galar.png"));
        assert_eq!(resolve(&map, "origin", "Gen9Paldea"), None);
        assert_eq!(resolve(&map, "ball", "4").as_deref(), Some("ball/poke.png"));
        assert_eq!(resolve(&map, "item", "234").as_deref(), Some("item/hold-item/leftovers.png"));
        assert_eq!(resolve(&map, "ribbon", "../secret"), None);
    }

    #[test]
    fn every_mapped_file_exists() {
        let root = PathBuf::from(env!("CARGO_MANIFEST_DIR")).join("../../../art/pokesprite");
        let map = map();
        let mut files = vec![];
        for (_, v) in map["ribbons"].as_object().unwrap() {
            if let Some(f) = v["file"].as_str() { files.push(f.to_owned()); }
            if let Some(t) = v["tiers"].as_object() { files.extend(t.values().map(|x| x["file"].as_str().unwrap().to_owned())); }
        }
        files.extend(map["origins"].as_object().unwrap().values().map(|v| v["file"].as_str().unwrap().to_owned()));
        for key in ["balls", "items"] { files.extend(map[key].as_object().unwrap().values().map(|v| v.as_str().unwrap().to_owned())); }
        for (dex, _) in map["species"].as_object().unwrap() { files.push(resolve(&map, "pokemon", &format!("{dex}:1:1")).unwrap()); }
        let missing: Vec<_> = files.iter().filter(|f| !root.join(f).is_file()).collect();
        assert!(missing.is_empty(), "{missing:?}");
    }
}
