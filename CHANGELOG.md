# Changelog

## v1.4.0

### Added
- Key names window, opened from the ELK tab: your own names for keys and combinations, shown in the key column and in conflict warnings.
- With KRILL 0.4.0 or later installed, keys and controllers are named in KRILL and ELK shows those names; names already given in ELK move to KRILL.
- Conflict warnings also show the KRILL keys bound to the same button.

### Changed
- Toolbar icons are now licensed CC BY-SA 4.0; code, configs and documentation stay MIT.
- Joystick labels moved to the Key names window and are saved on Enter or when leaving the field, not at every character.

### Fixed
- The download now includes the MIT license text, in `GameData/ELK/LICENSE.txt`.
- Renaming a joystick no longer breaks keys written by hand in the `label.Bn` form: they are rewritten with KeyCode names.

### Removed
- NumPad preset and its picture: a short text example for the SAS keys, `examples/numpad-sas.cfg`, stays on the project page.

### For modders
- `ElkShared`: public static methods to read ELK's bound keys and key names and to ask which ELK keys fire with a combination, by reflection.

## v1.3.1

### Changed
- A hotkey pressed while the game's input is locked writes the name of the lock to `KSP.log`.

### Fixed
- All hotkeys were dead in flight with Action Groups Extended installed, or with the stock staging lock (Alt+L) on.

## v1.3.0

### Added
- Maneuver tab: keys for the stock maneuver node editor in map view, from adding a node to editing it and warping to it.
- MJ Planner tab: one key per MechJeb2 Maneuver Planner operation, which creates its node without opening the planner window.
- AtmosphereAutopilot tab: ground assist on/off and "track here" keys for Approach Autopilot 1.2.0 or later.
- ELK tab: option to keep key presses out of `KSP.log`; warnings are always written.

### Changed
- MechJeb2 tabs: each of the three tabs has its own hotkeys checkbox.
- The window keeps the same height on every tab.

### Fixed
- A missing `ELK.cfg` is recreated instead of a warning at every scene change.
- No more `does not exist` warnings in `KSP.log` for the files of mods that are not installed.

## v1.2.0

### Added
- **SCANsat tab** (`ELK_SCANsat.cfg`): `SCAN_SMALL_MAP_TOGGLE`, `SCAN_BIG_MAP_TOGGLE`, `SCAN_ZOOM_MAP_TOGGLE`, `SCAN_OVERLAY_TOGGLE` and `SCAN_INSTRUMENTS_TOGGLE` open and close SCANsat's small map, big map, zoom map, planetary overlay and instruments windows, like its toolbar menu. They fire in map view by default and are not touched by a key-set change. The zoom map opens centred on the vessel.

## v1.1.4

### Changed
- **AtmosphereAutopilot tab:** keys that existed only in an unofficial AA build are no longer looked up.

## v1.1.3

### Added
- `GEAR_DOWN` / `GEAR_UP` and `LIGHTS_ON` / `LIGHTS_OFF`: set the gear or the lights to one state, like clicking the GEAR or LIGHTS button of the flight UI (stock `G` and `U` only toggle). On EVA the lights keys also switch the helmet lamp. New `gear_resync` option (default off, checkbox in the Squad tab): when the GEAR light already shows the requested state, the gear keys send the command to the gear again, which also brings back in line a leg moved from its right-click menu. `lights_resync` does the same for the lights keys.
- `AA_SPD_UP` / `AA_SPD_DOWN`: move AtmosphereAutopilot's speed setpoint by `aa_spd_step` (default 5) in the unit chosen in AA's window, Mach by step x 0.01. They also work with speed control off, to preset the speed, and never switch anything on. New `SPD step` field in the AtmosphereAutopilot tab.

### Fixed
- AtmosphereAutopilot and MechJeb2 keys: the first one pressed in a game session could do nothing (the mod's members were looked up only after the key had read them). Every key now works from the first press.

### Changed
- `slot-guide.pdf` now ships inside `GameData/ELK/` and covers every slot, tab by tab in the in-game order: key sets, brakes and SAS, then AtmosphereAutopilot (with `AA_APR_TOGGLE` for Approach Autopilot / AtmosphereApproach), MechJeb2 and NavUtilities.

## v1.1.2

### Changed
- `AA_APR_TOGGLE` also works with **Approach Autopilot**, the new name of AtmosphereApproach. If both are installed, the key goes to AtmosphereApproach, the one that stays active.

## v1.1.1

### Fixed
- `AA_APR_TOGGLE` follows the updated AtmosphereApproach: it only arms and disarms. Leaving a key set disarms an armed APR.

## v1.1.0

### Added
- **Optional mod integrations.** ELK now offers hotkeys for AtmosphereAutopilot, AtmosphereApproach, MechJeb2 and NavUtilities (NavInstruments Continued), also adding new shortcuts not included in the original mods.
- **Key sets.** Name some sets, assign each hotkey to one or leave it "always", and rotate with the new `SET_NEXT` / `SET_PREV` keys, with an on-screen message. As result, the same physical key can drive the stock SAS in one set and a mod in the next. ELK only warns about conflicts between keys that can be active together.
- **Joystick buttons follow the device**: Windows hands out joystick numbers in a different order from one launch to the next. Now a captured button is tied to the device's name (editable). Old bindings keep working by number until recaptured.

### Fixed
- `SAS_RADIAL_IN` and `SAS_RADIAL_OUT` were swapped against the navball markers; ids, labels and presets are unchanged.
- Fixed hotkeys not firing in map view.
- A hotkey cannot fire twice within 0.15 s (some controllers send one press as two).
- A joystick button is captured once, as that joystick's button, no longer paired with the generic alias.
- Two binds on the same key but with different modifiers are no longer reported as a conflict.
- **Command/Apple keys (or LWin / RWin) are no longer recorded twice** as modifiers.

## v1.0.1

### Added
- `SAS autoengage` (default `true`, with a checkbox in the toolbar window): an SAS mode hotkey pressed while SAS is off now switches SAS on and selects that mode in one press.

### Fixed
- An SAS mode hotkey pressed while SAS was off could engage SAS in *Stability Assist* instead of the requested mode.

## v1.0.0

### Added
- Keyboard toggle for stock *Brakes*, plus hotkeys for all 10 SAS autopilot modes (Stability Assist, Prograde/Retrograde, Normal/Anti-normal, Radial in/out, Target/Anti-target, Maneuver node). Each hotkey calls the same stock API the UI does, so the flight UI, the PAW and any other mod reading that state stay in sync.
- All hotkeys ship unbound, so a fresh install cannot collide with a binding already in use.
- Optional in-game toolbar (Space Center only): bind a key by pressing it, clear it, and get a non-blocking warning when the key is already used by another ELK slot or by a stock keybinding. Needs ToolbarControl and ClickThroughBlocker; `toolbar = false` drops both. Capture and conflict-detection logic ported from KRILL (same author, MIT), downgraded to C# 5 for the legacy `csc` build.
- `PluginData/ELK.cfg`, re-read on entering Flight or the Space Center, so changing a key needs no restart. A preset is just this file with the keys already filled in - see `Presets/`.
- Successor to [KSP-Stock-Brake-Toggle](https://github.com/Rjoande/KSP-Stock-Brake-Toggle) (now archived), which contributed the brake-toggle slot. SAS hotkeys are a fresh implementation, not a fork of the older GPL-3.0 [SASHotkeys](https://github.com/petersohn/SASHotkeys).
