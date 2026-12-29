==============================================================================
 ELK - Extended Logic Keys
 Configurable hotkeys for functions that don't have any.
==============================================================================

ELK assigns hotkeys to functions KSP leaves unbound: toggling Brakes, and
setting a specific SAS autopilot mode (Stability Assist, Prograde/Retrograde,
Normal/Anti-normal, Radial in/out, Target/Anti-target, Maneuver node). With
the mod installed it also offers hotkeys for AtmosphereAutopilot,
Approach Autopilot (formerly AtmosphereApproach), MechJeb2, NavUtilities
(NavInstruments Continued) and SCANsat.
Keys can be grouped into "key sets" that rotate with one press, so the same
keypad drives the stock SAS on a rocket and Cruise Flight on a plane. An
optional in-game toolbar (Space Center only) lets you assign keys by
pressing them, instead of hand-editing a config file.

Every hotkey calls the same API the corresponding UI element calls - stock
or the mod's own - so the flight UI, the PAW, the mod's windows and any
other mod reading that state all stay in sync. Other mods are reached at
runtime by reflection: none of them is required or bundled, and a mod that
is not installed simply has no tab.


------------------------------------------------------------------------------
 INSTALLATION
------------------------------------------------------------------------------

Copy the ELK folder from this zip into your KSP GameData folder, so you end
up with:

    GameData/ELK/Plugins/ELK.dll
    GameData/ELK/PluginData/ELK.cfg
    GameData/ELK/PluginData/ELK_Squad.cfg
    GameData/ELK/PluginData/ELK_Maneuver.cfg
    GameData/ELK/Textures/

The optional toolbar additionally needs ToolbarControl and
ClickThroughBlocker. They are not in the ELK zip: install them from
their own releases (links at the end of this file), unless you already have
them. CKAN installs them for you.

If you'd rather not have the toolbar at all, you can skip both dependencies:
set "toolbar = false" in ELK.cfg and bind your keys by hand.

Upgrading from 1.0.x: the stock keys of your old ELK.cfg are copied into
the new ELK_Squad.cfg on the first launch; nothing is lost.

Built and tested against KSP 1.12.5. No mod dependency for the hotkeys.


------------------------------------------------------------------------------
 QUICK START
------------------------------------------------------------------------------

Every hotkey ships EMPTY. This is deliberate: ELK never picks a default for
you, so a fresh install can never collide with a binding you already use
elsewhere. Nothing happens until you assign a key.

  1. Launch KSP and go to the Space Center.
  2. Click the ELK button in the toolbar.
  3. Pick the tab (Squad for the stock keys; one tab per installed mod).
  4. Click "Capture" next to a function, then press the key (or combo) you
     want - it is bound the instant you press it.
  5. Repeat for any other function you want a key for. That's it.

In the toolbar window:

  Capture ..... press the key to bind; it is saved immediately
  Clear ....... removes a binding (so does pressing Delete mid-capture)
  Esc ......... cancels a capture without changing anything
  Map ......... the hotkey also works in map view (on by default for the
                SAS modes)
  [set] ....... with key sets on: the set the row belongs to (cycles)

  "hotkeys" checkbox (every tab but ELK): switches that whole tab off while
  keeping its keys.

A non-blocking warning appears under a row if the key you just picked is also
used by another ELK slot that can be active at the same time, by a KRILL
binding (when KRILL is installed), by a stock keybinding, or by one of
AtmosphereAutopilot's own hotkeys. It is advisory only. See "A note about Brakes" below for the one case where it really
matters.

The button is in the Space Center scene only: ELK's hotkeys are global player
bindings with nothing vessel, part, or flight-specific about them, so the
button doesn't clutter Flight/VAB/SPH/Tracking Station.


------------------------------------------------------------------------------
 HOTKEYS
------------------------------------------------------------------------------

Squad (stock)
    Brakes toggle; gear down / up and lights on / off (like the GEAR and
    LIGHTS buttons of the flight UI; gear_resync and lights_resync, default
    off, resend the command when the GEAR / LIGHTS light already shows it;
    a part in that group whose action does not follow on/off flips on
    every resend); the 10 SAS modes.
    An SAS key switches SAS on first if needed (sas_autoengage) and brings
    back a hidden navball (sas_navball).

Maneuver (stock maneuver node editor, map view only)
    Each key presses the editor's own button: add a node (node_add_at:
    next_apsis, apoapsis, periapsis, or time = node_add_seconds ahead,
    default 60; after the last node if there are some; no apsis ahead =
    that time ahead; never later than 10 s before an SOI change,
    atmosphere entry or impact), delete, next / previous node, warp to node; one step
    of prograde, retrograde, normal, anti-normal, radial in / out; time
    + / -; orbit next / previous; precision step larger / smaller (the
    step of the burn and time keys). Burn and time keys repeat while held.
    Burn, time and orbit keys act on the node open in the editor: with
    none open, a message and nothing else.

AtmosphereAutopilot
    Master switch, show/hide window, select Cruise Flight / Standard FBW,
    FD key; Cruise Flight Level / Heading / Waypoint, V/S and ALT hold,
    vertical motion, ALT <-> V/S, keys input mode, V/S / ALT / HDG bug
    up/down (steps configurable), "ALT bug = current altitude, hold
    engaged", "HDG bug = current heading, heading hold"; FBW Moderation /
    Rocket mode / Coordinated turn; speed control and speed setpoint
    up/down (step in the unit shown in AA, Mach x 0.01); thrust balancing.
    With Approach Autopilot (or AtmosphereApproach) installed: APR
    arm/disarm; with both, the key goes to AtmosphereApproach. With
    Approach Autopilot 1.2.0 or later: GND assist on/off, GND track here.
    Import from AA / Export to AA / Restore AA keys move AA's own hotkeys
    to ELK and back, so nothing fires twice.

MechJeb2 (three tabs)
    SmartASS Off / Kill rotation / Prograde / Retrograde / Normal+- /
    Radial+- / Node / Target+-; Translatron Off / Keep vertical / Keep
    surface / Keep orbital / speed 0 / speed +- step / Kill H/S / PANIC;
    Land somewhere / at KSC / at target / abort; Ascent autopilot;
    Execute or abort node; show/hide menu. Copy from SAS / Copy to SAS
    mirror the 10 SAS keys onto SmartASS or back.
    MJ Planner tab: one key per Maneuver Planner operation (circularize,
    change Ap / Pe / both / SMA / eccentricity, resonant orbit,
    inclination, LAN, apsis longitude, Hohmann, match planes / velocities,
    intercept, fine tune approach, transfer to planet, return from moon),
    like its "Create node" button, with the values set in the planner
    window (kept by MechJeb for the game session only). Always a new node
    after the last one; MechJeb's error text on screen if it cannot.

NavUtilities
    HSI window on/off.

SCANsat
    Small map / Big map / Zoom map / Planetary overlay / Instruments
    windows on/off, like SCANsat's toolbar menu. The zoom map opens on the
    vessel; its own lock and auto-refresh buttons keep it there.

The slot ids (node names in the cfg files) are listed in README.md on the
project page.

KEY SETS: name some sets in ELK.cfg ("sets = Stock, MechJeb, AA"), give
each hotkey a set (or leave it "always"), and rotate with the SET_NEXT /
SET_PREV hotkeys of the ELK tab; an on-screen message shows the new set.
The same physical key can then drive the stock SAS in one set and a mod in
the next. Each vessel remembers its own set in the save game
(sets_per_vessel), and leaving a set switches off what its keys control
(sets_disengage), so the next set never fights it. With "sets" empty,
every hotkey is simply always active.


------------------------------------------------------------------------------
 CONFIGURATION FILES
------------------------------------------------------------------------------

All in GameData/ELK/PluginData/, re-read every time you enter Flight or the
Space Center, so no game restart is needed after an edit.

    ELK.cfg                       global options, SET_NEXT / SET_PREV,
                                  known joysticks and key names (DEVICES,
                                  INPUT_NAMES, written by ELK)
    ELK_Squad.cfg                 stock hotkeys, sas_autoengage, sas_navball
    ELK_Maneuver.cfg              maneuver node keys, node_add_at,
                                  node_add_seconds
    ELK_AtmosphereAutopilot.cfg   created when AA is detected
    ELK_MechJeb2.cfg              created when MechJeb2 is detected
    ELK_NavUtilities.cfg          created when NavUtilities is detected
    ELK_SCANsat.cfg               created when SCANsat is detected

The mod files are created with every key empty and never deleted. Each
hotkey is a node like:

    SAS_PROGRADE
    {
        key = LeftAlt+Keypad8     the hotkey
        set =                     key set; empty = always
        map = true                also fires in map view
    }

ELK.cfg options:
  enabled = false        disables every hotkey.
  toolbar = false        hides the Space Center button/window entirely, so
                         ToolbarControl/ClickThroughBlocker are not needed.
  log = false            no key-press / result lines in KSP.log; warnings,
                         errors and one summary line per scene stay.
  sets, active_set, sets_per_vessel, sets_disengage   see KEY SETS above
                         and the comments in the file.

Per-tab options (each has a checkbox or a field in its tab):
  hotkeys = false        switches off every hotkey of that tab, keys kept.
                         ELK_MechJeb2.cfg holds three tabs: hotkeys,
                         hotkeys_MechJeb2Plus, hotkeys_MechJeb2Planner.
  sas_autoengage = true  an SAS mode key pressed while SAS is OFF switches
                         SAS on and selects that mode in one press; false:
                         SAS keys only change mode while SAS is already on.
                         Either way a mode key does nothing when the mode
                         itself is not available (Maneuver with no node,
                         Target with nothing targeted).
  sas_navball = true     an SAS mode key brings back a hidden navball.
  aa_autoengage = true   a Cruise/FBW key switches AA on with that
                         controller first; false: only acts while it flies.
                         The GND keys switch the AA master on.
  aa_autoshow = false    open the AA window when a key switches it on.
  aa_vs_step = 1, aa_alt_step = 50, aa_hdg_step = 1   bug encoder steps.
  aa_spd_step = 5   speed setpoint step, unit shown in AA (Mach: x 0.01).
  mj_autoengage = true   a Translatron speed key switches it on (Keep
                         vertical) first.
  mj_autoshow = false    open the MechJeb module's window when a key acts.
  mj_trans_step = 1      Translatron speed step, m/s.
  mj_navball = false     SmartASS keys bring back a hidden navball.

KEY FORMAT: optional modifiers separated by "+", then the main key, all
literal UnityEngine.KeyCode names - for example:

    key = Y
    key = LeftAlt+Y
    key = LeftControl+LeftShift+G

A key captured through the toolbar is written back in this exact format, so
both ways of setting a key stay compatible with each other. Joystick
buttons follow the device, not its number (Windows renumbers joysticks
between launches): a captured button is tied to the device's name in the
DEVICES node of ELK.cfg, shows in the window as "<label>.B10", and fires
on that device wherever it sits.

KEY NAMES: the "Key names..." button in the ELK tab opens a window where you
can give any key or combination your own name (up to 20 characters, e.g.
LeftShift+F7 -> Lasers) and edit the label of each joystick. The key column
and the conflict warnings show the names; the cfg files and KSP.log keep the
real keys. Enter or leaving the field saves, Esc cancels.
With KRILL 0.4.0 or later installed (same author), keys and joysticks are
named in KRILL's window instead: ELK shows KRILL's names, names already
given in ELK move there, and removing KRILL keeps them all. An older KRILL
has no window for naming keys: update it.

Each node name and each brace must be on its own line: stock KSP's config
parser does not handle inline "NODE { key = X }" syntax.

QUICK EXAMPLE: examples/numpad-sas.cfg on the project page puts every SAS
mode on the numeric keypad, laid out like the navball. Close KSP, paste its
nodes over the matching ones in GameData/ELK/PluginData/ELK_Squad.cfg, and
relaunch.


------------------------------------------------------------------------------
 A NOTE ABOUT BRAKES
------------------------------------------------------------------------------

Do NOT use whatever key is bound to the stock Brakes action
(Settings > Input > BRAKES, "B" by default) as BRAKES_TOGGLE's key, not even
with a modifier. Any combo containing B can only ever disengage the brakes,
never re-engage them. Pick a key with no stock binding at all and the
conflict goes away entirely.

There is no BRAKES_ON / BRAKES_OFF on purpose: stock B already sets the
brakes on when pressed and off when released, so "off" is a tap of B and
an "on" key would be BRAKES_TOGGLE without the release.

The toolbar's conflict warning checks every stock keybinding and flags this
collision live. A key typed by hand into the cfg does not get that check
until you open the toolbar once.


------------------------------------------------------------------------------
 TROUBLESHOOTING
------------------------------------------------------------------------------

Nothing happens when I press my key
    Check that the key is written in the right PluginData file, that
    "enabled = true" in ELK.cfg and "hotkeys = true" in that file, that the
    slot's key set is the active one (the on-screen message after
    SET_NEXT tells you), and that no other mod grabs the same key first.
    Every press ELK acts on is logged as "[ELK] <slot> fired" in
    Player.log, and every press it ignores says why: a press stopped by
    the game's input lock names the lock ("not fired, input locked by").

My key does nothing in map view
    Switch its "map" flag on (the Map button on its row).

No toolbar button in the Space Center
    The toolbar needs both ToolbarControl and ClickThroughBlocker installed,
    and "toolbar = true" in ELK.cfg. It never appears in any other scene.

A mod's tab is missing
    The mod's DLL is not loaded; the window lists it after "Not installed".
    Its cfg file and keys are kept for when it is back.

My edits to a cfg don't stick
    The toolbar rewrites the file when it captures or clears a key. Edit the
    cfg with KSP closed, or use the toolbar - not both at once.


------------------------------------------------------------------------------
 SENDING LOGS AND SCREENSHOTS
------------------------------------------------------------------------------

If a bug is hard to describe, files help more than words. Zip them and
upload the archive here - no account needed:

    https://www.dropbox.com/request/3yix5g4b6kxagxwebn10

Name the zip ELK_<issue number or forum nick>.zip (for example
ELK_issue12.zip or ELK_forum-yournick.zip) and mention it in your issue or
forum post.

Useful files, in order of importance:

- KSP.log, in the KSP folder (ELK's lines start with [ELK]; keep
  "log = true" in ELK.cfg, the default, so key presses are logged too);
- Player.log:
    Windows: %USERPROFILE%\AppData\LocalLow\Squad\Kerbal Space Program\Player.log
    Linux:   ~/.config/unity3d/Squad/Kerbal Space Program/Player.log
    macOS:   ~/Library/Logs/Squad/Kerbal Space Program/Player.log
- the whole GameData/ELK/PluginData/ folder (ELK.cfg and every ELK_*.cfg:
  your keys and options);
- GameData/AtmosphereAutopilot/Global_settings.txt, when the problem
  involves the AtmosphereAutopilot tab or AA's own hotkeys;
- screenshots (F1, saved in Screenshots/), for instance of the ELK window;
- the save (saves/<name>/persistent.sfs), if the problem involves key sets
  remembered per vessel.

Please reproduce the problem in a fresh game session first, then quit KSP
before zipping, so the logs are complete.

Privacy: logs contain the paths of your KSP install, which on Windows
usually include your user name. Edit them out if you prefer; it does not
affect the diagnosis. Dropbox asks for a name and an email before
uploading: a nickname is fine. Files are deleted once the issue is closed.


------------------------------------------------------------------------------
 LICENSE AND LINKS
------------------------------------------------------------------------------

Code, configs and documentation: MIT - see LICENSE.txt in this folder.
Toolbar icons: CC BY-SA 4.0 - see Textures/LICENSE.txt.

Source, changelog and issue tracker:
    https://github.com/Rjoande/ELK

Dependencies (toolbar only; installed by CKAN, not in the ELK zip):
    ToolbarControl        https://github.com/linuxgurugamer/ToolbarControl
    ClickThroughBlocker   https://github.com/linuxgurugamer/ClickThroughBlocker

Optional, never required or bundled, reached by reflection:
    AtmosphereAutopilot   https://github.com/Boris-Barboris/AtmosphereAutopilot
    Approach Autopilot    https://github.com/Rjoande/ApproachAutopilot
    MechJeb2              https://github.com/MuMech/MechJeb2
    NavInstruments Cont.  https://github.com/linuxgurugamer/NavInstruments
    SCANsat               https://github.com/KSPModStewards/SCANsat
    KRILL                 https://github.com/Rjoande/KRILL

ELK succeeds KSP-Stock-Brake-Toggle (same author, now archived), which
contributed the brake-toggle slot. The SAS hotkeys are a fresh
implementation, not a fork of the older GPL-3.0 SASHotkeys.

Author: Rjoande. Built with the help of Claude Code.
