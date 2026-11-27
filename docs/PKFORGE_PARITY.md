# PKForge parity ledger

This is an investigation queue, not a claim that PKForge or Atlas currently supports every listed feature. PKForge `c1d12b6` is cloned (details in `UPSTREAM.md`) but not yet inspected feature by feature, built, or tested. Fill exact upstream commit and source symbols only after inspecting the isolated clone; do not repeatedly research features already indexed here.

| Capability | Priority | Upstream location/evidence | Portable reuse decision | Atlas status |
|---|---:|---|---|---|
| Permanent Pokémon Bank and box organization | P0 | Pending inspection | Pending | Atlas has basic 30-slot boxes only. |
| Native save import and emulator discovery | P0 | Pending inspection | Pending | Exact managed-copy import exists; discovery absent. |
| Save backup, compare, restore | P0 | Pending inspection | Pending | Initial/pre-deposit backups and basic compare exist; restore absent. |
| Forward/backward transfers | P0 | Pending inspection | Pending | No cross-generation route. |
| Historical attribute preservation/restoration | P0 | Pending inspection | Pending | Original native record retained; broader profiles absent. |
| Conversion preview and compatibility | P0 | Pending inspection | Pending | Same-format Emerald managed previews only. |
| Duplicate/ownership prevention and recovery | P0 | Pending inspection | Pending | Deposit and withdrawal journals for Emerald managed copies. |
| Item Bank / held-item escrow | P1 | Pending inspection | Pending | Not modeled. |
| Trade evolutions | P1 | Pending inspection | Pending | Not implemented. |
| LivingDex / autopilot | P1 | Pending inspection | Pending | Basic current/lifetime registration only. |
| Filters, Smart Boxes, automatic organization | P1 | Pending inspection | Pending | Not implemented. |
| Ribbon tracking and encounter guides | P1 | Pending inspection | Pending | Not implemented. |
| ROM-hack adapters | P1 | Pending inspection | Pending | Four named targets are explicitly unsupported. |
| Controller navigation | P1 | Pending inspection | Compare only | Current UI has generic Gamepad API navigation. |
| Restricted ("Hardcore") mode and exclusion of editing/AutoMod | P0 | README mentions HaX and Hardcore; sources pending | Evaluate | Atlas exposes no editing. |
| Pokéwalker, Poképark, Hall of Fame, Nuzlocke | P2 | Pending inspection | Future evaluation | Not prioritized. |

## Adoption acceptance criteria

1. Record the exact PKForge and PKForge-PKHeX commits, submodules, licenses, and build prerequisites.
2. Build and run relevant upstream tests without modifying this production checkout.
3. Identify portable domain/engine/infrastructure boundaries and every platform-specific dependency.
4. Reconcile PKForge’s pinned PKHeX with Atlas `26.10.18`; do not run two competing format engines.
5. Prove one typed sidecar/shared-library integration using disposable fixtures.
6. Enforce Atlas restrictions in the backend: no generation, arbitrary edits, cloning, legalization, item creation, or fabricated provenance.
7. Update this table with exact source files/types/methods, test commands/results, limitations, and final reuse decision.
