# Compatibility evidence

Experimental DS launcher: macOS melonDS adapter uses .nds game-code checks,
header CRC and executable bounds, private portable configuration and existing
PKForge save-session reconciliation. Ten Rust tests pass; manual gameplay
verification is pending. Automatic installation and controller setup remain
unimplemented. See EMULATOR_MANUAL_TESTS.md; do not label DS gameplay verified.

PKForge parses many formats and hacks; Atlas claims only what it has tested itself.

| Game | Read | Write (managed copy) | Transfer | Gameplay |
|---|---|---|---|---|
| Emerald (generated fixture) | Tested | Tested | Tested with generated Platinum and a FireRed copy | Not tested |
| Platinum (synthetic partitions) | Tested | Tested | Emerald→Platinum→Emerald | Not tested |
| FireRed (one real save) | Tested | Tested on a temporary copy | Received and deposited a generated record | Not tested |
| Everything else, incl. ROM hacks | Untested in Atlas | Untested | Untested | Untested |

Generated saves, same game only (2026-11-28): deposit, return, export and reopen pass for Red/Blue (Gen 1), Crystal, Colosseum, XD, Black, Black 2, X, Omega Ruby, Sun, Ultra Sun and Brilliant Diamond. This says nothing about gameplay or about moving between games. Sword/Shield, Legends: Arceus, Scarlet/Violet, Legends: Z-A and Let's Go have no coverage.

Dolphin (Colosseum, XD): adapter built and unit-tested with generated headers and a stand-in program. Dolphin has never been run with it, so launch and gameplay are unverified.

Azahar (X to Ultra Moon): adapter built and unit-tested with generated headers and a stand-in program. Azahar has never been run with it, so launch, loading an imported save and gameplay are unverified.

Red, Blue and Yellow: emptying the current box is refused until the player has changed boxes once in game and saved.

Play: FireRed launched from Atlas in mGBA on macOS and loaded the save (user report, 2026-11-27); in-game progress returned to Atlas (user report). Other games untested. External/original save writing and enhanced rendering: not supported. "Legal" from PKForge's check is not proof of official legitimacy.
