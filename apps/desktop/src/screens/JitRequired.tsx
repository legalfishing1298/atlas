import { Zap } from 'lucide-react';
import { isNative } from '../api';
import { consoleOf } from '../games';

/** On iPhone a Switch game runs only with JIT, which StikDebug grants when it opens Atlas. Elsewhere this shows nothing. */
export function needsJit(game: string | null | undefined) {
  return isNative() && consoleOf(game) === 'Switch';
}

/** A tag for the game's banner. */
export function JitTag({ game }: { game: string | null | undefined }) {
  if (!needsJit(game)) return null;
  return <span className="jit-tag"><Zap size={13} aria-hidden="true" /> JIT required</span>;
}

/** What to do before pressing Play, under the banner. */
export function JitNotice({ game }: { game: string | null | undefined }) {
  if (!needsJit(game)) return null;
  return <section className="notice" role="note" aria-label="JIT required">
    <p><strong>JIT required.</strong> Switch games run only when Atlas was opened from StikDebug with JIT on:
      turn on LocalDevVPN (and Airplane Mode if JIT will not attach), then open Atlas from StikDebug, with
      universal.js assigned to Atlas. Opening Atlas from the Home Screen leaves JIT off.</p>
  </section>;
}
