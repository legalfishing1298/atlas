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

Play: FireRed launched from Atlas in mGBA on macOS and loaded the save (user report, 2026-11-27); in-game progress returned to Atlas (user report). Other games untested. External/original save writing and enhanced rendering: not supported. "Legal" from PKForge's check is not proof of official legitimacy.
