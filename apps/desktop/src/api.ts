import { invoke, isTauri } from '@tauri-apps/api/core';

export type Save = { id: string; name: string; game: string | null; generation: number | null; trainer: string | null };
export type BankEntry = { id: string; box: number; slot: number; speciesName: string; nickname: string; level: number; shiny: boolean; generation: number; sourceName: string };
export type State = { saves: Save[]; bank: { boxCount: number; entries: BankEntry[] }; needsAttention: boolean };
export type Pokemon = { slot: number; speciesName: string; nickname: string; level: number; shiny: boolean; originalTrainer: string };
export type SaveBox = { index: number; name: string; slotCount: number; pokemon: Pokemon[] };
export type SaveContents = { saveId: string; hash: string; readOnlyReason: string | null; boxes: SaveBox[] };
export type Backup = { backupId: string; createdUtc: string; changeDescription: string | null };
type Reviewed = { operationId: string; saveId: string; box: number; slot: number; expectedHash: string; speciesName: string; nickname: string };
export type DepositPlan = Reviewed & { level: number };
export type WithdrawPlan = Reviewed & { bankId: string; changes: string[]; warnings: string[]; backwards: boolean; legality: string; legalityLines: string[] };
export type ImportPreview = { token: string; filename: string; duplicate: boolean; review: { gameName: string; trainer: string } };

export function request<T>(method: string, payload: object = {}): Promise<T> {
  if (!isTauri()) return Promise.reject(new Error('Open Atlas with npm run dev. The browser cannot reach your collection.'));
  return invoke<T>('atlas_request', { method, payload });
}
export const prepareImport = () => invoke<ImportPreview | null>('prepare_save_import');
export const confirmImport = (token: string, name: string) => invoke<State>('confirm_save_import', { token, name });
export const cancelImport = (token: string) => invoke<void>('cancel_save_import', { token });
