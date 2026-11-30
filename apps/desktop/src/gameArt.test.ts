import { describe, expect, it } from 'vitest';
import { bannerFor, coverArt, GAME_ART } from './gameArt';
import { knownLook, LOOKS } from './games';

// File names only (the globs are not loaded).
const names = (found: Record<string, unknown>) => Object.keys(found).map(path => path.split('/').pop()!);
const BANNER_FILES = names(import.meta.glob('../../../art/game-banners/*'));
const ICON_FILES = names(import.meta.glob('../../../art/game-icons/*', { query: '?url' }));
/** The host's icon matching (icon_key in main.rs, IconKey in ArtStore.cs). */
const iconKey = (file: string) => file.replace(/\.[^.]+$/, '').toLowerCase().replace(/^240px-/, '').replace(/_icon$/, '').replace(/[^a-z0-9]/g, '');

describe('game artwork', () => {
  it('maps every recognised game, and only those', () => {
    expect(Object.keys(GAME_ART).sort()).toEqual(Object.keys(LOOKS).sort());
    expect(Object.keys(GAME_ART)).toHaveLength(40);
  });
  it('has a banner file for every game except Sword and Shield', () => {
    const present = BANNER_FILES;
    for (const [game, art] of Object.entries(GAME_ART)) {
      if (game === 'Sword' || game === 'Shield') { expect(bannerFor(game)).toBeUndefined(); expect(coverArt(game)).toBeTruthy(); continue; }
      expect(present, game).toContain(`${art.banner}.jpg`);
      expect(bannerFor(game)?.src, game).toBeTruthy();
    }
  });
  it('names icon files the host will find', () => {
    const present = ICON_FILES;
    for (const [game, art] of Object.entries(GAME_ART)) {
      if (!art.icon) { expect(['Ruby', 'Sapphire', 'Colosseum', 'XD: Gale of Darkness']).toContain(game); continue; }
      expect(present, game).toContain(art.icon);
      expect(iconKey(art.icon), game).toBe(iconKey(`${game}.png`));
    }
  });
  it('handles the names Atlas uses', () => {
    expect(bannerFor('FireRed / LeafGreen')).toEqual(bannerFor('FireRed'));
    expect(bannerFor('Red / Blue')).toEqual(bannerFor('Red'));
    expect(bannerFor('XD')).toEqual(bannerFor('XD: Gale of Darkness'));
    expect(bannerFor("Let's Go, Pikachu!")).toEqual(bannerFor("Let's Go Pikachu"));
    expect(bannerFor('Legends: Z-A')).toBeTruthy();
    expect(knownLook('XD')).toBe(LOOKS['XD: Gale of Darkness']);
  });
  it('has nothing for unknown games or Green', () => {
    expect(bannerFor('Green')).toBeUndefined();
    expect(bannerFor('Unbound')).toBeUndefined();
    expect(bannerFor(null)).toBeUndefined();
  });
});
