import { useEffect, useState } from 'react';
import { newGameSaves, type LibraryGame, type WaitingSave } from '../api';

/** Saves from new playthroughs that were never added, each with a way back to its review. */
export function WaitingSaves({ rom, busy, review }: {
  rom: LibraryGame; busy: boolean; review: (id: string) => void;
}) {
  const [saves, setSaves] = useState<WaitingSave[]>([]);
  // Read again after each task: a game just played, or a save just added, changes the list.
  useEffect(() => {
    if (busy) return;
    let current = true;
    void Promise.resolve(newGameSaves(rom.id)).then(found => { if (current) setSaves(found ?? []); }, () => { if (current) setSaves([]); });
    return () => { current = false; };
  }, [rom.id, busy]);
  if (saves.length === 0) return null;
  return <section>
    <h2>Saves not added yet</h2>
    <ul className="list">
      {saves.map(s => <li key={s.id}>
        <span><strong>Trainer {s.trainer}</strong><small>New game started {new Date(s.started).toLocaleString()}</small></span>
        <button disabled={busy} onClick={() => review(s.id)}>Review…</button>
      </li>)}
    </ul>
  </section>;
}
