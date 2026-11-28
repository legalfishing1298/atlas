import { expect, test, vi } from 'vitest';
import { consoleOf, emulatorFor, runnable } from './games';
import * as api from './api';

test('Colosseum and XD play only through Dolphin, and say so when it is missing', () => {
  const none = { mgba: true, melonds: true };
  for (const game of ['Colosseum', 'XD: Gale of Darkness']) {
    expect(consoleOf(game)).toBe('GC');
    expect(emulatorFor(game, none)).toBe('Dolphin not installed');
    expect(runnable(emulatorFor(game, none))).toBe(false);
    expect(emulatorFor(game, { ...none, dolphin: true })).toBe('Dolphin (experimental)');
    expect(runnable(emulatorFor(game, { ...none, dolphin: true }))).toBe(true);
  }
  expect(emulatorFor('Battle Revolution', { ...none, dolphin: true })).toBe('No emulator yet');
});

test('3DS games play only through Azahar', () => {
  const none = { mgba: true, melonds: true };
  expect(consoleOf('Ultra Moon')).toBe('3DS');
  expect(emulatorFor('Ultra Moon', none)).toBe('Azahar not installed');
  expect(runnable(emulatorFor('Y', { ...none, azahar: true }))).toBe(true);
});

test('on iPhone a missing emulator is never presented as something to install', () => {
  const native = vi.spyOn(api, 'isNative').mockReturnValue(true);
  for (const game of ['Colosseum', 'Ultra Sun']) expect(emulatorFor(game, { mgba: true, melonds: false })).toBe('Play not on iPhone yet');
  native.mockRestore();
});

test('every Switch game is played through Eden, whatever its punctuation', () => {
  const none = { mgba: true, melonds: true };
  for (const game of ["Let's Go, Pikachu!", 'Sword', 'Brilliant Diamond', 'Legends: Arceus', 'Violet', 'Legends: Z-A']) {
    expect(consoleOf(game)).toBe('Switch');
    expect(emulatorFor(game, none)).toBe('Eden not installed');
    expect(runnable(emulatorFor(game, { ...none, eden: true }))).toBe(true);
  }
});
