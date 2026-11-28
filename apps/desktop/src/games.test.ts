import { expect, test } from 'vitest';
import { consoleOf, emulatorFor, runnable } from './games';

test('Colosseum and XD play only through Dolphin, and say so when it is missing', () => {
  const none = { mgba: true, melonds: true };
  for (const game of ['Colosseum', 'XD: Gale of Darkness']) {
    expect(consoleOf(game)).toBe('GC');
    expect(emulatorFor(game, none)).toBe('Dolphin not installed');
    expect(runnable(emulatorFor(game, none))).toBe(false);
    expect(emulatorFor(game, { ...none, dolphin: true })).toBe('Dolphin (experimental)');
    expect(runnable(emulatorFor(game, { ...none, dolphin: true }))).toBe(true);
  }
  expect(emulatorFor('Sword', { ...none, dolphin: true })).toBe('No emulator yet');
});

test('3DS games play only through Azahar', () => {
  const none = { mgba: true, melonds: true };
  expect(consoleOf('Ultra Moon')).toBe('3DS');
  expect(emulatorFor('Ultra Moon', none)).toBe('Azahar not installed');
  expect(runnable(emulatorFor('Y', { ...none, azahar: true }))).toBe(true);
});
