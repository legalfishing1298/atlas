import { useState } from "react";
import { request, type BoxedPokemon, type SaveDetail } from "../api";

const progressLabels = {
  trainer: "Trainer", trainerId: "Trainer ID", secretId: "Secret ID", playTime: "Play time",
  pokedexSeen: "Pokédex seen", pokedexCaught: "Pokédex caught", boxed: "Boxed Pokémon",
};
type Progress = Record<keyof typeof progressLabels, string | number | null>;
type Difference = { slot: number; box: number; before: BoxedPokemon | null; after: BoxedPokemon | null };
type Comparison = { before: Progress; after: Progress; slots: Difference[] };

function describe(p: BoxedPokemon | null) {
  if (!p) return "Empty";
  if (!p.checksumValid) return `Unrecognized record (species ${p.species})`;
  return [p.speciesName, p.nickname, `Lv. ${p.level}`, `Form ${p.form}`,
    ["Male", "Female", "Genderless"][p.gender] ?? "Unknown gender", p.shiny && "Shiny", p.isEgg && "Egg"].filter(Boolean).join(" · ");
}

export function BackupComparison({ saveId, hash, backups }: {
  saveId: string; hash: string; backups: SaveDetail["backups"];
}) {
  const [selected, setSelected] = useState(backups[0]?.id ?? "");
  const [result, setResult] = useState<Comparison>();
  const [busy, setBusy] = useState(false);
  const [error, setError] = useState("");
  async function compare() {
    setBusy(true);
    setResult(undefined);
    setError("");
    try {
      setResult(await request<Comparison>("compare_save_backup", { saveId, backupId: selected, expectedHash: hash }));
    } catch (e) {
      setError(String(e));
    } finally {
      setBusy(false);
    }
  }
  if (!backups.length) return <p>No backups available.</p>;
  return <section aria-label="Backup comparison">
    <label>Backup <select value={selected} disabled={busy} onChange={e => {
      setSelected(e.target.value); setResult(undefined); setError("");
    }}>
      {backups.map(b => <option key={b.id} value={b.id}>{b.reason} · {new Date(b.createdAt).toLocaleString()}</option>)}
    </select></label>
    <button disabled={busy} onClick={compare}>{busy ? "Comparing…" : "Compare with managed save"}</button>
    {error && <p role="alert">{error}</p>}
    {result && <>
      <p>{result.slots.length} boxed slots with changes to inspected fields (backup → managed save).</p>
      <ul>{result.slots.map(d => <li key={d.box + "/" + d.slot}>Box {d.box + 1}, slot {d.slot + 1}: {describe(d.before)} → {describe(d.after)}</li>)}</ul>
      <dl>{(Object.keys(progressLabels) as (keyof Progress)[]).filter(k => result.before[k] !== result.after[k])
        .map(k => <div key={k}><dt>{progressLabels[k]}</dt><dd>{result.before[k] ?? "Unavailable"} → {result.after[k] ?? "Unavailable"}</dd></div>)}</dl>
    </>}
  </section>;
}
