# Transfer safety gate

Transfers write only Atlas's managed copies, through PKForge's safe writer, after a preview tied to the save hash, with a journal and startup recovery (`API_CONTRACT.md`, `DATA_SCHEMA.md`). Update-from-file replaces only Atlas's working copy: same game and trainer; refused if a banked Pokémon appears in it (boxes or party, party read for detection only) or if a Pokémon recorded in another save appears while that save still holds it; Pokémon Atlas moved there that are absent are listed for confirmation; current copy backed up; journaled.

Before any move is previewed or written, the host reopens the bytes it would write and refuses unless they hold exactly the expected number of boxed Pokémon.

Export writes the working copy to a new file only and never replaces any file. In-place writes to external or original saves remain disabled until a transaction design, interruption tests and in-game validation exist.

## Product transfer and preservation rules (targets, not implemented unless stated above)

- Preserve shininess, gender, original trainer and encounter, genetic attributes, original Poké Ball, game-specific movesets, Hyper Training, Nature/Mint, ribbons, marks, Tera type, Alpha status, Gigantamax factor and alternative training systems; archive what an older game cannot hold and restore it on return.
- Generation I/II conversion prioritizes shininess when choosing DVs and blocks if mandatory identity attributes cannot be kept.
- Repeated transfers never grant unearned training. Unsupported held items go to escrow. Trade evolutions are optional and explicit. Running games block transfers.
- Technically compatible routes outside Pokémon HOME may be offered, clearly separated from official legality. Never falsify encounter data or provenance.
- ROM-hack initial targets: Crystal Clear, FireRed & LeafGreen Plus, Renegade Platinum Classic, Blaze Black 2 Redux Classic. Verify exact versions; ROM-hack provenance is permanent.
- The backend, not only the UI, blocks generation, stat editing, shiny toggles, cloning, item creation, encounter manipulation, legalization and manual ribbons.

## Historical events

The Event Center activates only the host's fixed list of PKForge key-item events, on Atlas's managed copy, after confirmation, a backup and a journal entry, and only when the save holds none of that event. Boxed and party records must be byte-identical afterwards. Each event is activated at most once per save. The ticket item and its flags are the one allowed exception to the no-item-creation rule; no caller can name a flag, item or value.

## Releasing

Release is an ownership change and follows the transfer rules: a save release is reviewed by the host, written in one scoped write after a backup, journaled and recoverable. Released Pokémon are kept in Atlas's Released store with their identity until the player restores them or deletes them for good. A deleted Pokémon's identity is kept, so the same Pokémon found again in an old save is refused instead of being taken in as new. Protected Pokémon cannot be released.

