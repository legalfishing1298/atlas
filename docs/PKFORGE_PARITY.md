# PKForge parity (`c1d12b6`)

Paths are under `upstream/PKForge/src`. "Wired" means reachable in Atlas and tested.

| Capability | Upstream | Atlas status |
|---|---|---|
| Save parsing | `PKForge.Engine/SaveEngine.cs`, `SaveEngineSession.cs` | Wired |
| Bank | `Infrastructure/FileBankService.cs`, `Engine/BankTransfers.cs` | Wired (deposit, withdraw) |
| Forward/backward conversion and preview | `Engine/CrossFormatConverter.cs`, `TransferPreviewService.cs`, `TransferCompatibility.cs` | Wired; only Gen 3↔3/4 tested |
| Attribute preservation | `Engine/PokemonHistoryService.cs`, `Infrastructure/FilePokemonHistoryStore.cs` | Wired; exact field restoration not yet asserted |
| Safe writes and backups | `Infrastructure/SafeSaveWriter.cs`, `FileBackupService.cs` | Wired; restore exposed with Atlas's identity checks (PKForge's own restore has none); pin not exposed |
| ROM hacks | `Engine/{RadicalRed,Unbound,Expansion,...}` | Present, untested; the four named targets need verification |
| LivingDex Autopilot | `Engine/LivingDexAutopilotEngine.cs`, `Domain/LivingDexAutopilot.cs` | Not wired (contains generation; review restrictions) |
| Item Bank | `Engine/ItemBankService.cs`, `Infrastructure/ItemBankStore.cs` | Not wired |
| Trade evolutions | `Engine/EvolutionService.cs` | Not wired |
| Emulator save discovery | `Domain/EmulatorDetection.cs`, `Infrastructure/EmulatorSaveHeuristics.cs` | Not wired |
| Ribbons, encounters, organization | `Engine/MonFieldService.cs`, `EncounterLookupService.cs`, `BoxLayoutService.cs` | Not wired; editing paths must stay excluded |
| Key-item events | `Engine/KeyItemEventService.cs` | Wired (activate only, on managed copies); no gameplay check |
| Mystery Gift slots, gift database, event reset | `Engine/{MysteryGiftSlotService,EventDatabaseService,EventResetService}.cs` | Not wired; receiving a gift Pokémon into a box is generation and stays excluded |
| Editing, generation, legalizer | `Engine/LegalizerService.cs`, `EventDatabaseService.cs` | Deliberately never exposed |
