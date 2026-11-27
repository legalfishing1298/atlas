import { invoke, isTauri } from "@tauri-apps/api/core";
export type Box = { id: string; name: string; position: number; count: number };
export type Save = {
  id: string;
  name: string;
  game: string;
  trainer: string;
  hash: string;
  boxed: number;
  importedAt: string;
  sourceFilename?: string;
};
export type GameCompatibility = {
  id: string;
  name: string;
  platform: string;
  format: string;
  detection: string;
  read: string;
  nativeWrite: string;
  transfer: string;
  gameplay: string;
  evidence: string;
  limitations: string;
};
export type Preferences = {
  theme: "light" | "dark" | "system";
  density: "comfortable" | "compact";
  spriteSize: "small" | "medium" | "large";
  performanceMode: "balanced" | "battery";
};
export type StoredPokemon = BoxedPokemon & {
  id: string;
  boxId: string;
  sourceSaveId: string;
  sourceSaveName: string;
  sourceBox: number;
  sourceSlot: number;
  originGame: string;
  nativeFormat: string;
  depositedAt: string;
  favorite: number;
  locked: number;
};
export type DexRegistration = {
  species: number;
  form: number;
  speciesName: string;
  firstPokemonId: string;
  firstObservedAt: string;
  eligibility: "pending" | "official" | "unofficial";
};
export type TransactionRecord = {
  id: string;
  operation: "deposit";
  status: "prepared" | "committed" | "aborted" | "conflict";
  sourceSaveId: string;
  sourceHash: string;
  targetHash: string;
  pokemonHash: string;
  pokemonId: string;
  sourceBox: number;
  sourceSlot: number;
  targetBoxId: string;
  targetSlot: number;
  detail: string;
  preparedAt: string;
  completedAt: string | null;
};
export type WithdrawalRecord = {
  id: string;
  operation: "withdraw";
  status: "prepared" | "committed" | "aborted" | "conflict";
  saveId: string;
  sourceHash: string;
  targetHash: string;
  pokemonHash: string;
  pokemonId: string;
  targetBox: number;
  targetSlot: number;
  atlasBoxId: string;
  atlasSlot: number;
  detail: string;
  preparedAt: string;
  completedAt: string | null;
};
export type Collection = {
  protocolVersion: 1;
  development: boolean;
  boxes: Box[];
  saves: Save[];
  compatibility: GameCompatibility[];
  preferences: Preferences;
  storedCount: number;
  storedPokemon: StoredPokemon[];
  dexRegistrations: DexRegistration[];
  transactions: TransactionRecord[];
  withdrawals: WithdrawalRecord[];
  capabilities: {
    saveInspection: boolean;
    storage: boolean;
    recovery: boolean;
    nativeWrites: boolean;
    transfers: boolean;
    cloud: boolean;
  };
};
export type Audit = {
  checkedAt: string;
  checkedSnapshots: number;
  healthy: boolean;
  findings: string[];
};
export async function request<T>(
  method: string,
  payload: object = {},
): Promise<T> {
  if (!isTauri())
    throw new Error(
      "Open Atlas with npm run dev to connect to your local collection. The browser preview cannot access collection data.",
    );
  return invoke<T>("atlas_request", { method, payload });
}
export type BoxedPokemon = {
  slot: number;
  species: number;
  speciesName: string;
  nickname: string;
  level: number;
  form: number;
  shiny: boolean;
  gender: number;
  isEgg: boolean;
  checksumValid: boolean;
};
export type NativeBox = {
  index: number;
  name: string;
  pokemon: BoxedPokemon[];
};
export type SaveReview = {
  game: string;
  gameName: string;
  platform: string;
  format: string;
  versionCode: string;
  supportState: string;
  evidence: string;
  limitations: string;
  generation: number;
  context: string;
  language: string;
  maxSpecies: number;
  nativeCapacity: number;
  pokedexSeen: number | null;
  pokedexCaught: number | null;
  trainer: string;
  trainerId: number;
  secretId: number;
  playTime: string;
  boxed: number;
  boxCount: number;
  slotsPerBox: number;
  hash: string;
  byteLength: number;
  boxes: NativeBox[];
  invalidRecords: number;
};
export type ImportPreview = {
  token: string;
  filename: string;
  review: SaveReview;
  duplicate: boolean;
};
export type SaveDetail = {
  review: SaveReview;
  backups: { id: string; hash: string; reason: string; createdAt: string }[];
};
export type DepositPreview = {
  operationId: string;
  saveId: string;
  sourceBox: number;
  sourceSlot: number;
  expectedHash: string;
  boxId: string;
  slot: number;
  boxName: string;
  pokemon: BoxedPokemon;
  resultHash: string;
  warning: string;
};
export type WithdrawPreview = {
  operationId: string;
  pokemonId: string;
  saveId: string;
  saveName: string;
  atlasBoxId: string;
  atlasSlot: number;
  targetBox: number;
  targetSlot: number;
  expectedHash: string;
  pokemon: BoxedPokemon;
  resultHash: string;
  warning: string;
};
export const prepareSaveImport = (): Promise<ImportPreview | null> =>
  invoke("prepare_save_import");
export const confirmSaveImport = (
  token: string,
  name: string,
): Promise<Collection> => invoke("confirm_save_import", { token, name });
export const cancelSaveImport = (token: string): Promise<void> =>
  invoke("cancel_save_import", { token });
export type CollectionBackup = {
  filename: string;
  bytes: number;
  sha256: string;
  createdAt: string;
};
export const exportCollectionBackup = (): Promise<CollectionBackup | null> =>
  invoke("export_collection_backup");
export type SpritePackStatus = { configured: boolean; name: string | null };
export type VisualAsset = { source: string; exact: boolean };
export const configureSpritePack = (): Promise<SpritePackStatus | null> =>
  invoke("configure_sprite_pack");
export const getSpritePackStatus = (): Promise<SpritePackStatus> =>
  invoke("sprite_pack_status");
export const getPokemonSprite = (
  pokemon: Pick<BoxedPokemon, "species" | "form" | "shiny" | "gender">,
): Promise<VisualAsset | null> => invoke("pokemon_sprite", pokemon);
export const configureModelPack = (): Promise<SpritePackStatus | null> =>
  invoke("configure_model_pack");
export const getModelPackStatus = (): Promise<SpritePackStatus> =>
  invoke("model_pack_status");
export const getPokemonModel = (
  pokemon: Pick<
    BoxedPokemon,
    "species" | "speciesName" | "form" | "shiny" | "gender"
  >,
): Promise<VisualAsset | null> => invoke("pokemon_model", pokemon);
export function validBoxName(name: string) {
  return (
    name.trim().length > 0 &&
    name.trim().length <= 60 &&
    !/[\u0000-\u001f\u007f]/u.test(name)
  );
}
