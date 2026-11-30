/**
 * One table for each recognised game's artwork. Banners are bundled with the interface (works offline, desktop and
 * iPhone); icons stay in art/game-icons and are served by the host, so a user's own icon set still wins.
 * Sources and creators: docs/ASSET_SOURCES.md.
 */
import { gameKey, lookFor } from './games';

export type GameArt = {
  /** File name in art/game-banners, without .jpg. Absent when Atlas has no banner. */
  banner?: string;
  /** CSS object-position: which part of the banner survives cropping. */
  focus?: string;
  /** File name in art/game-icons. Absent when Atlas has no icon. */
  icon?: string;
};
const a = (banner: string | undefined, focus: string, icon?: string): GameArt => ({ banner, focus, icon });

export const GAME_ART: Record<string, GameArt> = {
  Red: a('red', '85% 40%', 'Red_Icon.png'), Blue: a('blue', '85% 35%', 'Blue_Icon.png'), Yellow: a('yellow', '90% 45%', 'Yellow_Icon.png'),
  Gold: a('gold', '50% 50%', 'Gold_Icon.png'), Silver: a('silver', '50% 50%', 'Silver_Icon.png'), Crystal: a('crystal', '50% 50%', 'Crystal_Icon.png'),
  Ruby: a('ruby', '75% 45%'), Sapphire: a('sapphire', '75% 45%'), Emerald: a('emerald', '70% 35%', 'Emerald_Icon.jpg'),
  FireRed: a('firered', '50% 25%', '240px-FireRed_Icon.jpg'), LeafGreen: a('leafgreen', '60% 55%', '240px-LeafGreen_Icon.jpg'),
  Colosseum: a('colosseum', '50% 55%'), 'XD: Gale of Darkness': a('xd', '80% 35%'),
  Diamond: a('diamond', '65% 20%', 'Diamond_icon.png'), Pearl: a('pearl', '75% 25%', 'Pearl_icon.png'), Platinum: a('platinum', '50% 25%', 'Platinum_icon.png'),
  HeartGold: a('heartgold', '20% 30%', 'HeartGold_Icon.png'), SoulSilver: a('soulsilver', '80% 35%', 'SoulSilver_Icon.png'),
  Black: a('black', '65% 40%', 'Black_Icon.png'), White: a('white', '65% 40%', 'White_Icon.png'),
  'Black 2': a('black-2', '60% 15%', 'Black_2_Icon.png'), 'White 2': a('white-2', '50% 15%', 'White_2_Icon.png'),
  X: a('x', '50% 30%', 'X_icon.png'), Y: a('y', '55% 35%', 'Y_icon.png'),
  'Omega Ruby': a('omega-ruby', '65% 20%', 'Omega_Ruby_icon.png'), 'Alpha Sapphire': a('alpha-sapphire', '55% 25%', 'Alpha_Sapphire_icon.png'),
  Sun: a('sun', '55% 30%', 'Sun_icon.png'), Moon: a('moon', '65% 35%', 'Moon_icon.png'),
  'Ultra Sun': a('ultra-sun', '60% 40%', 'Ultra_Sun_icon.png'), 'Ultra Moon': a('ultra-moon', '70% 40%', 'Ultra_Moon_icon.png'),
  "Let's Go Pikachu": a('lets-go-pikachu', '45% 30%', "240px-Let's_Go_Pikachu_Icon.jpg"), "Let's Go Eevee": a('lets-go-eevee', '60% 25%', "240px-Let's_Go_Eevee_Icon.jpg"),
  // Sword and Shield: the listed SteamGridDB banners were removed after a takedown notice.
  Sword: a(undefined, '', '240px-Sword_Icon.jpg'), Shield: a(undefined, '', '240px-Shield_Icon.jpg'),
  'Brilliant Diamond': a('brilliant-diamond', '90% 100%', '240px-Brilliant_Diamond_Icon.jpg'), 'Shining Pearl': a('shining-pearl', '90% 100%', '240px-Shining_Pearl_Icon.jpg'),
  'Legends Arceus': a('legends-arceus', '50% 45%', '240px-Legends_Arceus_Icon.jpg'),
  Scarlet: a('scarlet', '50% 45%', '240px-Scarlet_Icon.jpg'), Violet: a('violet', '50% 35%', '240px-Violet_Icon.jpg'),
  'Legends Z-A': a('legends-z-a', '50% 15%', '240px-Legends_Z-A_Icon.jpg'),
};

const BY_KEY = new Map(Object.entries(GAME_ART).map(([name, art]) => [gameKey(name), art]));
const BANNERS = import.meta.glob('../../../art/game-banners/*.jpg', { eager: true, query: '?url', import: 'default' }) as Record<string, string>;
// Official artwork of cover Pokémon (art/banners, from PokeAPI): stands in where there is no banner.
const COVER_ART = import.meta.glob('../../../art/banners/*.png', { eager: true, query: '?url', import: 'default' }) as Record<string, string>;
const COVER_FORMS: Record<string, number> = { sword: 10188, shield: 10189 };

/** The game's banner and how to crop it, or undefined for unknown games and missing banners. */
export const bannerFor = (game: string | null | undefined) => {
  const entry = BY_KEY.get(gameKey(game));
  const src = entry?.banner ? BANNERS[`../../../art/game-banners/${entry.banner}.jpg`] : undefined;
  return src ? { src, focus: entry!.focus! } : undefined;
};
/** The cover Pokémon's artwork, for games without a banner. */
export const coverArt = (game: string | null | undefined) => {
  const id = COVER_FORMS[gameKey(game)] ?? lookFor(game).mascot;
  return id ? COVER_ART[`../../../art/banners/${id}.png`] : undefined;
};
