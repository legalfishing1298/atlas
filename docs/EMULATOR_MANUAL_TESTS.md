# Emulator manual tests

## melonDS — experimental macOS adapter

Automated evidence: ten Rust tests pass, including header checksum and executable
bounds rejection, save/game mismatch rejection, isolated configuration paths,
paired-save adapter selection and unchanged mGBA launch arguments.
Configuration was checked against melonDS 1.1 source (portable directory,
melonDS.toml, Instance0.SaveFilePath). This is ready for a manual session test
with an already trusted melonDS 1.1 bundle, not a claim of verified gameplay.

Installation blocker: the Homebrew melonds cask is disabled as of 2026-09-01
because the binary fails Gatekeeper checks. Atlas must not disable Gatekeeper,
remove quarantine, or silently run an untrusted release. Automatic installation
is not implemented pending an acceptable official distribution or source-build route.

1. Use disposable copies of a supported DS game and its native save. Import the
   save, choose the .nds game, and launch. Expect melonDS fullscreen and your
   existing progress. Supported game-code families: Diamond/Pearl/Platinum,
   HeartGold/SoulSilver, Black/White and Black 2/White 2.
2. Save normally in game and close melonDS normally. Expect Atlas's existing
   PKForge update/reconciliation result. Reopen and confirm progress persisted.
3. Verify the original ROM/save and unrelated melonDS configuration are unchanged.
   Runtime config lives under the Atlas session runtime/portable directory.
4. Try a different title's ROM, truncated ROM or damaged header. Expect rejection
   before gameplay. A checksum is structural evidence, not hack/region authenticity.
5. If melonDS crashes, expect a retained session requiring explicit finish/discard.
   Do not discard until any desired played progress is recovered.
6. Check touch input, both screens, keyboard/controller mapping and fullscreen.
   Controller auto-configuration is not implemented; the private configuration
   currently starts with upstream defaults.

Current limits: macOS only for isolated launch, .nds only, manual installation,
no automatic firmware provisioning, no FullDex, no archive extraction. Imported
native save parsing remains PKForge's responsibility; save states are not imported.

## mGBA regression check

Choose an existing GB/GBC/GBA playthrough, launch, save normally and close.
Expect the previous save-return flow and unchanged mGBA arguments. Check paired
titles such as FireRed / LeafGreen still allow the matching ROM.
