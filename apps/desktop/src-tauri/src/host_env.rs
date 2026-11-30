//! Programs Atlas starts (flatpak, curl, unzip, xdg-open, emulators) must see the system's own
//! environment. Inside an AppImage the launcher points library, GTK, GIO and data paths at the
//! AppImage's bundled copies (under `$APPDIR`); a system program that inherits them can load the
//! wrong libraries or modules and fail. Each child process gets those entries removed.
use std::ffi::OsStr;

/// Variables only the AppImage itself should see.
const APPIMAGE_ONLY: [&str; 4] = ["APPDIR", "APPIMAGE", "ARGV0", "OWD"];

/// The changes for a child process: `None` removes the variable, `Some` replaces its value.
/// Path lists keep only their entries outside `appdir`.
pub(crate) fn cleaned(vars: impl IntoIterator<Item = (String, String)>, appdir: &str) -> Vec<(String, Option<String>)> {
    let appdir = appdir.trim_end_matches('/');
    if appdir.is_empty() { return Vec::new(); }
    let inside = |entry: &str| entry == appdir || entry.starts_with(&format!("{appdir}/"));
    vars.into_iter().filter_map(|(key, value)| {
        if APPIMAGE_ONLY.contains(&key.as_str()) { return Some((key, None)); }
        if !value.contains(appdir) { return None; }
        let kept: Vec<&str> = value.split(':').filter(|entry| !entry.is_empty() && !inside(entry)).collect();
        Some((key, (!kept.is_empty()).then(|| kept.join(":"))))
    }).collect()
}

fn changes() -> Vec<(String, Option<String>)> {
    if !cfg!(target_os = "linux") { return Vec::new(); }
    let Some(appdir) = std::env::var("APPDIR").ok().filter(|_| std::env::var_os("APPIMAGE").is_some()) else { return Vec::new() };
    cleaned(std::env::vars(), &appdir)
}

fn apply(changes: Vec<(String, Option<String>)>, mut set: impl FnMut(&str, Option<&str>)) {
    for (key, value) in &changes { set(key, value.as_deref()); }
}

/// A `std::process::Command` with the system's environment.
pub(crate) fn command(program: impl AsRef<OsStr>) -> std::process::Command {
    let mut command = std::process::Command::new(program);
    apply(changes(), |key, value| { match value { Some(v) => { command.env(key, v); } None => { command.env_remove(key); } } });
    command
}

/// A `tokio::process::Command` with the system's environment.
pub(crate) fn tokio_command(program: impl AsRef<OsStr>) -> tokio::process::Command {
    let mut command = tokio::process::Command::new(program);
    apply(changes(), |key, value| { match value { Some(v) => { command.env(key, v); } None => { command.env_remove(key); } } });
    command
}

#[cfg(test)]
mod tests {
    use super::cleaned;
    fn vars(list: &[(&str, &str)]) -> Vec<(String, String)> { list.iter().map(|(k, v)| (k.to_string(), v.to_string())).collect() }

    #[test]
    fn removes_appimage_paths_and_keeps_the_systems_own() {
        let mut changes = cleaned(vars(&[
            ("APPDIR", "/tmp/.mount_Atlas"), ("APPIMAGE", "/home/deck/Atlas.AppImage"),
            ("LD_LIBRARY_PATH", "/tmp/.mount_Atlas/usr/lib"),
            ("XDG_DATA_DIRS", "/tmp/.mount_Atlas/usr/share:/usr/local/share:/usr/share"),
            ("PATH", "/tmp/.mount_Atlas/usr/bin:/usr/bin:/bin"),
            ("GIO_EXTRA_MODULES", "/tmp/.mount_Atlas/usr/lib/gio/modules"),
            ("HOME", "/home/deck"), ("LANG", "en_US.UTF-8"),
            // A different folder that merely starts with the same text stays.
            ("OTHER", "/tmp/.mount_Atlas2/lib"),
        ]), "/tmp/.mount_Atlas/");
        changes.sort();
        assert_eq!(changes, vec![
            ("APPDIR".into(), None), ("APPIMAGE".into(), None),
            ("GIO_EXTRA_MODULES".into(), None), ("LD_LIBRARY_PATH".into(), None),
            ("OTHER".into(), Some("/tmp/.mount_Atlas2/lib".into())),
            ("PATH".into(), Some("/usr/bin:/bin".into())),
            ("XDG_DATA_DIRS".into(), Some("/usr/local/share:/usr/share".into())),
        ]);
    }

    #[test]
    fn changes_nothing_outside_an_appimage() {
        assert!(cleaned(vars(&[("PATH", "/usr/bin")]), "").is_empty());
    }
}
