# Roadmap

Status labels: **current**, **next**, **planned**, **research**, **blocked**. A phase is complete only when its real backend path, UI, tests, integrity handling, documentation, commit, and remote publication are verified.

1. **Phases 0–2 — recovery, location, GitHub, permanent context (done 2026-11-27):** see `PROGRESS.md`.
2. **Managed-copy withdrawal (done 2026-11-27, native screen not yet visually checked):** audit, recovery, schema v8, identity retention, smoke coverage, typed contract and review dialog. Next small follow-ups: visual check, and reject deposits whose identical record already has an identity elsewhere.
3. **Phase 3 — production UI foundation (next):** central design tokens, compass branding, sidebar-free Home, Games, Collection, and staged Transfers shells backed by honest capability states. Remove obsolete 3D model UI and preserve useful backend workflows.
4. **Phase 4 — PKForge adoption (research):** clone with submodules into isolated upstream research, record exact revision/license, build portable components, run upstream tests, determine PKHeX version compatibility, and prove a typed integration before replacing current logic.
5. **Phase 5 — Emerald gameplay (planned):** import game, detect/install or reuse emulator through an adapter, launch actual play, save normally, close safely, verify flush, create backup. FullDex enhancement only with verified game/revision support.
6. **Phase 6 — first complete transfer (planned):** disposable Emerald saves; read boxes, deposit, withdraw, export/write through a safe external-file transaction, load in game, prove ownership/no duplication, and test interruption recovery.
7. **Phase 7 — cross-generation transfer (planned):** adopt verified PKForge conversion, preview changes, preserve/restore attributes, escrow items, and test representative forward/backward routes.
8. **Phase 8 — emulator expansion (planned):** FullDex GBA/DS, SameBoy/mGBA, Azahar, Dolphin, interchangeable Switch adapters, then lower-priority consoles.
9. **Phase 9 — Google Drive (research):** browser OAuth, narrow permissions, immutable/versioned data, conflict preservation, authoritative ownership writer, per-playthrough controls, and device handoff.
10. **Phase 10 — advanced collection (planned):** LivingDex categories, Smart Boxes, ribbons, item escrow, lifetime history, teams, and recoverable trash.
11. **Phase 11 — refinement/releases (planned):** Steam Deck hardware validation, accessibility/responsiveness, more formats/hacks, signed installers, GitHub Actions (tests, quality, platform builds, packaging), verified releases (Windows, macOS Intel/Apple Silicon, Linux, Steam Deck, Android; iOS signing separately), and later mobile investigation.

Cross-cutting release gates: licensing/source obligations; artwork redistribution; signed packaging; sensitive-file review; disaster recovery; format-specific native read/write/gameplay evidence; and no unsupported compatibility claims.
