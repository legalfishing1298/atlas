# Development interface direction — 2026-11-27

The user's latest instruction supersedes all earlier Atlas interface specifications, mockups, navigation counts/layouts and visual implementation requirements, including those in SPECIFICATION.md. Retain the underlying product functionality, data safety and integration-first strategy. This is a temporary test workbench; the final interface is undecided.

Use plain workflow navigation, readable data and explicit errors. Prioritize actual save inspection, preservation, storage, recovery, transfers and optional synchronization. Never replace an unavailable integration with a simulated success. Gameplay validation is distinct from parser/serializer tests. Do not launch/install emulators or access personal saves without authorization.

## Boundaries

- `src/workbench/WorkbenchNavigation.tsx`: replaceable navigation, controlled by props.
- `src/workbench/IntegrationStatus.tsx`: read-only capability/evidence presentation, controlled by props; no IPC or persistence.
- `src/App.tsx`: existing workflow orchestration and operational views retained to avoid breaking integrations. This is still a large component; extract individual workflow controllers as those integrations evolve.
- `src/api.ts`: typed native service boundary. Components must not implement save conversion, ownership or filesystem policy.
- Rust and C# retain enforcement and persistence. Interface redesign must not require schema changes.
- `src/styles.css`: new minimal workbench stylesheet, replacing the previous decorative implementation.

The existing Boxes view remains the initial workflow for continuity, not a final navigation decision. Integration exposes real backend flags and per-game evidence; those flags indicate availability, not safety certification. Transfers and Drive remain unavailable in the current backend.

## Reference study

Sources reviewed on 2026-11-27, as interaction/product references only; no interface or assets copied:

- [FullDex](https://github.com/mamesj/fulldex): practical game/save/platform setup and handheld workflows. Atlas retains its existing non-launcher boundary.
- [OpenHome](https://github.com/andrewbenington/OpenHome): cross-save import/transfer workflows and explicit lossless-conversion limitations. Atlas must verify its own routes.
- [PKHeX](https://github.com/kwsch/PKHeX): detailed native save inspection and format-specific engineering. Atlas keeps read-only attributes and does not adopt editor/generator capabilities.
- [Apple HIG](https://developer.apple.com/design/human-interface-guidelines.md): clear hierarchy and accessible, predictable controls. No platform imitation or final polish phase.
- [ChatGPT](https://chatgpt.com/overview/): a focused primary workspace with secondary tools. No conversational UI or AI dependency is implied.

## GitHub

Both the workspace Git repository and nested `pkatlas` repository lacked remotes during this audit. The connected GitHub account's repository listing did not contain Atlas. The user was notified immediately and asked for the existing URL. Do not create a replacement remote repository, overwrite unrelated history or claim a push succeeded.

Follow-up: GitHub Desktop confirms `pkatlas` is a local-only repository with a Publish Repository action. Terminal Git is installed and has the existing commit identity; GitHub CLI is absent. Use GitHub Desktop's existing authentication to publish privately and push, without exposing credentials or installing system tools.
