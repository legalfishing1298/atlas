# Transfer safety gate

Current managed-deposit support is restricted to Emerald (`SAV3E`), the sole format with end-to-end synthetic deposit fixtures. Other registered formats remain read-only. This restriction is enforced in the sidecar, not only in the interface. It does not certify actual gameplay loading or official legality.

The desktop uses `preview_deposit` with the inspected source hash to construct a nonmutating plan: source slot, exact destination, native Pokémon summary, resulting save hash and unique operation ID. No save, snapshot, ownership, backup, journal or event is inserted by planning. If no existing slot is free, create a box before review. Cancel discards the plan. Apply sends the exact source hash, source/destination and operation ID. The service revalidates the source and destination, reconstructs the mutation and commits through the durable journal. Missing review fields, stale saves and occupied destinations fail closed.

The operation ID is the journal primary key. An exact committed retry returns the current collection without repeating mutation, even after another deposit or organization change. Reusing that ID for different arguments is rejected. Aborted/conflicting operations require review again. These guarantees apply to managed SQLite copies only; they are not an identity matcher or an external-file transaction protocol.

External-save transfer commands fail closed in this milestone. UI Apply Transfers is disabled. Native file writes, generation and arbitrary filesystem commands are not exposed. A narrowly scoped local-storage deposit is committed. The preserved uncommitted withdrawal prototype performs the inverse against the same in-database Emerald managed copy, but is available only through the sidecar/DevTools evaluation path. Neither operation writes the user's original file or establishes emulator/console write safety.

Before implementing a first real route: obtain authorized fixture copies; record checksums, version and provenance; prove party/unrelated-byte preservation; implement nonmutating plans, stale-file/access/game-closure validation, protected identity fields, durable backups/journal, temp serialization/reparse, verified replacement, DB reconciliation, interruption recovery and idempotency. No multi-resource atomicity claim based on SQLite alone.

Maintain immutable original bytes, one active logical location, conservative identity matching, game profiles and archived fields. Reject ambiguous/duplicate identity rather than silently claiming copies. Preserve shininess/gender; no improvements, arbitrary editing, manual awards or generated production Pokémon. Import alone does not deposit; a user must explicitly choose Store in Atlas. Transfer staging does not write. These are implementation requirements, not claims of external transfer compatibility.

## Product transfer and preservation rules (targets, not implemented unless stated above)

- Preserve shininess, gender, original trainer and encounter, genetic attributes, original Poké Ball, game-specific movesets, Hyper Training, Nature/Mint, ribbons, marks, Tera type, Alpha status, Gigantamax factor and alternative training systems; archive what an older game cannot hold and restore it on return.
- Generation I/II conversion prioritizes shininess when choosing DVs and blocks if mandatory identity attributes cannot be kept.
- Repeated transfers never grant unearned training. Unsupported held items go to escrow. Trade evolutions are optional and explicit. Running games block transfers.
- Technically compatible routes outside Pokémon HOME may be offered, clearly separated from official legality. Never falsify encounter data or provenance.
- ROM-hack initial targets: Crystal Clear, FireRed & LeafGreen Plus, Renegade Platinum Classic, Blaze Black 2 Redux Classic. Verify exact versions; ROM-hack provenance is permanent.
- The backend, not only the UI, blocks generation, stat editing, shiny toggles, cloning, item creation, encounter manipulation, legalization and manual ribbons.
