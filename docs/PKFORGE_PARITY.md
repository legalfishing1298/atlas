# PKForge parity (`c1d12b6`)

Paths are under `upstream/PKForge/src`. "Wired" means reachable in Atlas and tested.

| Capability | Upstream | Atlas status |
|---|---|---|
| Save parsing | `PKForge.Engine/SaveEngine.cs`, `SaveEngineSession.cs` | Wired |
| Bank | `Infrastructure/FileBankService.cs`, `Engine/BankTransfers.cs` | Wired (deposit, withdraw) |
| Forward/backward conversion and preview | `Engine/CrossFormatConverter.cs`, `TransferPreviewService.cs`, `TransferCompatibility.cs` | Wired; only Gen 3↔3/4 tested |
| Attribute preservation | `Engine/PokemonHistoryService.cs`, `Infrastructure/FilePokemonHistoryStore.cs` | Wired; exact field restoration not yet asserted |
| Safe writes and backups | `Infrastructure/SafeSaveWriter.cs`, `FileBackupService.cs` | Wired; restore/pin not exposed |
| ROM hacks | `Engine/{RadicalRed,Unbound,Expansion,...}` | Present, untested; the four named targets need verification |
| LivingDex Autopilot | `Engine/LivingDexAutopilotEngine.cs`, `Domain/LivingDexAutopilot.cs` | Not wired (contains generation; review restrictions) |
| Item Bank | `Engine/ItemBankService.cs`, `Infrastructure/ItemBankStore.cs` | Not wired |
| Trade evolutions | `Engine/EvolutionService.cs` | Not wired |
| Folder mirror sync and data archive | `Infrastructure/FolderMirrorSync.cs`, `MirrorSources.cs`, `DataArchive.cs` | Examined, not used: per-file merge and Bank union can restore a Pokémon moved elsewhere, and neither covers Atlas saves, identities or journal (`SYNC.md`) |
| Emulator save discovery | `Domain/EmulatorDetection.cs`, `Infrastructure/EmulatorSaveHeuristics.cs` | Not wired |
| Ribbons, encounters, organization | `Engine/MonFieldService.cs`, `EncounterLookupService.cs`, `BoxLayoutService.cs` | Not wired; editing paths must stay excluded |
| Editing, generation, legalizer | `Engine/LegalizerService.cs`, `EventDatabaseService.cs` | Deliberately never exposed |
