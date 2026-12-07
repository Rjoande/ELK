// Single registry of every hotkey slot (see CONTRIBUTING.md). `off` = what
// "switched off" means for a set change; `mapDefault` = fires in map view
// when the cfg is silent. Third-party slots call a bridge by reflection.

using System;
using System.Collections.Generic;
using UnityEngine;

namespace ELK
{
	public class ElkSlot
	{
		public readonly string id;
		public readonly string displayName;
		public readonly Action<Vessel> fire;

		/// <summary>One of the ElkGroups ids: the window tab and the cfg file this slot belongs to.</summary>
		public readonly string group;

		/// <summary>Null for stock; otherwise the bridge's cached "mod installed" probe.</summary>
		public readonly Func<bool> available;

		/// <summary>Switches off what this slot controls when its key set is left (sets_disengage); null = nothing to switch off.</summary>
		public readonly Action<Vessel> off;

		/// <summary>Whether the slot fires in map view when its cfg node has no "map" value.</summary>
		public bool mapDefault;

		/// <summary>Heading drawn above the slot's row when it differs from the previous visible row's; null = none.</summary>
		public string section;

		/// <summary>Fires again while its key stays held (ElkAddon: after a delay, at a fixed interval).</summary>
		public bool repeat;

		public ElkSlot(string id, string displayName, Action<Vessel> fire)
			: this(id, displayName, fire, ElkGroups.Squad, null, null)
		{
		}

		public ElkSlot(string id, string displayName, Action<Vessel> fire, Action<Vessel> off)
			: this(id, displayName, fire, ElkGroups.Squad, null, off)
		{
		}

		public ElkSlot(string id, string displayName, Action<Vessel> fire, string group, Func<bool> available)
			: this(id, displayName, fire, group, available, null)
		{
		}

		public ElkSlot(string id, string displayName, Action<Vessel> fire, string group, Func<bool> available, Action<Vessel> off)
		{
			this.id = id;
			this.displayName = displayName;
			this.fire = fire;
			this.group = group;
			this.available = available;
			this.off = off;
		}

		public bool IsAvailable
		{
			get { return available == null || available(); }
		}
	}

	public static class ElkSlots
	{
		public static readonly List<ElkSlot> All = new List<ElkSlot>
		{
			// --- Global (ELK.cfg): key-set switching, always active by nature ---
			// No-op while no set is declared in ELK.cfg (see ElkSets).
			new ElkSlot("SET_NEXT", "Key set: next", FireSetNext, ElkGroups.Global, null),
			new ElkSlot("SET_PREV", "Key set: previous", FireSetPrev, ElkGroups.Global, null),

			// --- Squad (ELK_Squad.cfg): stock functions ---
			new ElkSlot("BRAKES_TOGGLE", "Brakes: toggle", FireBrakesToggle, FireBrakesOff),
			// No BRAKES_ON / BRAKES_OFF on purpose: stock B already does
			// SetGroup(Brakes, true) on key-down and false on key-up (verified
			// decompiled, FlightInputHandler), so "off" is a tap of B and an
			// "on" key would only be BRAKES_TOGGLE that cannot release.

			// Gear and lights: SetGroup(group, state) is what the flight UI's
			// GEAR / LIGHTS buttons call (ActionGroupToggleButton.SetToggle).
			// With the group already in the requested state SetGroup is a
			// no-op, even when a part was moved from its PAW (the PAW never
			// updates the group); gear_resync / lights_resync cover that.
			// No `off`: leaving a key set never raises the gear or kills the lights.
			new ElkSlot("GEAR_DOWN", "Gear: down", GearSlot(true)),
			new ElkSlot("GEAR_UP", "Gear: up", GearSlot(false)),
			new ElkSlot("LIGHTS_ON", "Lights: on", LightsSlot(true)),
			new ElkSlot("LIGHTS_OFF", "Lights: off", LightsSlot(false)),

			new ElkSlot("SAS_STABILITY", "SAS: Stability Assist", SasSlot(VesselAutopilot.AutopilotMode.StabilityAssist), FireSasOff) { mapDefault = true },
			new ElkSlot("SAS_PROGRADE", "SAS: Prograde", SasSlot(VesselAutopilot.AutopilotMode.Prograde), FireSasOff) { mapDefault = true },
			new ElkSlot("SAS_RETROGRADE", "SAS: Retrograde", SasSlot(VesselAutopilot.AutopilotMode.Retrograde), FireSasOff) { mapDefault = true },
			new ElkSlot("SAS_NORMAL", "SAS: Normal", SasSlot(VesselAutopilot.AutopilotMode.Normal), FireSasOff) { mapDefault = true },
			new ElkSlot("SAS_ANTINORMAL", "SAS: Anti-normal", SasSlot(VesselAutopilot.AutopilotMode.Antinormal), FireSasOff) { mapDefault = true },
			// Stock's RadialIn/RadialOut are inverted relative to the navball (RadialIn
			// faces vessel.upAxis, verified decompiled), so each slot maps to the
			// opposite enum value.
			new ElkSlot("SAS_RADIAL_IN", "SAS: Radial in", SasSlot(VesselAutopilot.AutopilotMode.RadialOut), FireSasOff) { mapDefault = true },
			new ElkSlot("SAS_RADIAL_OUT", "SAS: Radial out", SasSlot(VesselAutopilot.AutopilotMode.RadialIn), FireSasOff) { mapDefault = true },
			new ElkSlot("SAS_TARGET", "SAS: Target", SasSlot(VesselAutopilot.AutopilotMode.Target), FireSasOff) { mapDefault = true },
			new ElkSlot("SAS_ANTITARGET", "SAS: Anti-target", SasSlot(VesselAutopilot.AutopilotMode.AntiTarget), FireSasOff) { mapDefault = true },
			new ElkSlot("SAS_MANEUVER", "SAS: Maneuver node", SasSlot(VesselAutopilot.AutopilotMode.Maneuver), FireSasOff) { mapDefault = true },

			// --- Maneuver (ELK_Maneuver.cfg): stock maneuver node editor, map view only ---
			// Each presses the editor's own button (ElkNodes). Burn, time and
			// orbit keys act on the node open in the editor and never open
			// one: with none open, a message and nothing else. No `off`.
			NodeSlot("NODE_ADD", "Node: add at apsis", ElkNodes.Add, NodeSection),
			NodeSlot("NODE_DELETE", "Node: delete", ElkNodes.Delete, NodeSection),
			NodeSlot("NODE_NEXT", "Node: next", ElkNodes.Next, NodeSection),
			NodeSlot("NODE_PREV", "Node: previous", ElkNodes.Prev, NodeSection),
			NodeSlot("NODE_WARP", "Node: warp to", ElkNodes.Warp, NodeSection),  // stock: first node selected only
			NodeHandle("NODE_PROGRADE", "Prograde +", ElkNodes.Prograde, BurnSection, true),
			NodeHandle("NODE_RETROGRADE", "Retrograde +", ElkNodes.Retrograde, BurnSection, true),
			NodeHandle("NODE_NORMAL", "Normal +", ElkNodes.Normal, BurnSection, true),
			NodeHandle("NODE_ANTINORMAL", "Anti-normal +", ElkNodes.AntiNormal, BurnSection, true),
			NodeHandle("NODE_RADIAL_IN", "Radial in +", ElkNodes.RadialIn, BurnSection, true),
			NodeHandle("NODE_RADIAL_OUT", "Radial out +", ElkNodes.RadialOut, BurnSection, true),
			NodeHandle("NODE_TIME_UP", "Time +", ElkNodes.TimeUp, TimeSection, true),
			NodeHandle("NODE_TIME_DOWN", "Time -", ElkNodes.TimeDown, TimeSection, true),
			NodeHandle("NODE_ORBIT_NEXT", "Orbit: next", ElkNodes.OrbitNext, TimeSection, false),
			NodeHandle("NODE_ORBIT_PREV", "Orbit: previous", ElkNodes.OrbitPrev, TimeSection, false),
			NodeSlot("NODE_STEP_UP", "Step: larger", ElkNodes.StepSlider("NODE_STEP_UP", 1), StepSection),
			NodeSlot("NODE_STEP_DOWN", "Step: smaller", ElkNodes.StepSlider("NODE_STEP_DOWN", -1), StepSection),

			// --- AtmosphereAutopilot --- All through ElkAaBridge; no-op when AA is
			// absent or has no module map yet. aa_autoengage applies to Cruise and FBW
			// keys; select, FD and APR always switch on; the rest need an existing module.
			new ElkSlot("AA_MASTER_TOGGLE", "AA: Master switch", ElkAaBridge.ToggleMaster, ElkGroups.AtmosphereAutopilot, ElkAaBridge.IsInstalled, ElkAaBridge.MasterOff),
			new ElkSlot("AA_FD_TOGGLE", "AA: FD (Cruise <-> FBW)", ElkAaBridge.ToggleFd, ElkGroups.AtmosphereAutopilot, ElkAaBridge.IsInstalled, ElkAaBridge.MasterOff),
			new ElkSlot("AA_GUI_TOGGLE", "AA: Show/hide window", ElkAaBridge.ToggleGui, ElkGroups.AtmosphereAutopilot, ElkAaBridge.IsInstalled, ElkAaBridge.MasterOff),
			new ElkSlot("AA_SELECT_FBW", "AA: Standard FBW", ElkAaBridge.SelectFbw, ElkGroups.AtmosphereAutopilot, ElkAaBridge.IsInstalled, ElkAaBridge.MasterOff),
			new ElkSlot("AA_SELECT_CRUISE", "AA: Cruise Flight", ElkAaBridge.SelectCruise, ElkGroups.AtmosphereAutopilot, ElkAaBridge.IsInstalled, ElkAaBridge.MasterOff),
			new ElkSlot("AA_CF_LEVEL", "CF: Level (LVL)", ElkAaBridge.CruiseLevel, ElkGroups.AtmosphereAutopilot, ElkAaBridge.IsInstalled, ElkAaBridge.MasterOff),
			// Heading hold is refused by AA itself beyond 80 deg of latitude.
			new ElkSlot("AA_CF_HEADING", "CF: Heading (HDG)", ElkAaBridge.CruiseHeading, ElkGroups.AtmosphereAutopilot, ElkAaBridge.IsInstalled, ElkAaBridge.MasterOff),
			new ElkSlot("AA_CF_WAYPOINT", "CF: Waypoint (NAV)", ElkAaBridge.CruiseWaypoint, ElkGroups.AtmosphereAutopilot, ElkAaBridge.IsInstalled, ElkAaBridge.MasterOff),
			new ElkSlot("AA_CF_VS_TOGGLE", "CF: V/S engage/disengage", ElkAaBridge.CruiseVsToggle, ElkGroups.AtmosphereAutopilot, ElkAaBridge.IsInstalled, ElkAaBridge.MasterOff),
			new ElkSlot("AA_CF_ALT_TOGGLE", "CF: ALT engage/disengage", ElkAaBridge.CruiseAltToggle, ElkGroups.AtmosphereAutopilot, ElkAaBridge.IsInstalled, ElkAaBridge.MasterOff),
			new ElkSlot("AA_CF_VERTICAL_TOGGLE", "CF: Vertical motion on/off", ElkAaBridge.CruiseVerticalToggle, ElkGroups.AtmosphereAutopilot, ElkAaBridge.IsInstalled, ElkAaBridge.MasterOff),
			new ElkSlot("AA_CF_SETPOINT_TYPE_TOGGLE", "CF: ALT <-> V/S-FPA", ElkAaBridge.CruiseSetpointTypeToggle, ElkGroups.AtmosphereAutopilot, ElkAaBridge.IsInstalled, ElkAaBridge.MasterOff),
			new ElkSlot("AA_CF_KEYS_MODE_TOGGLE", "CF: Keys input mode", ElkAaBridge.CruiseKeysModeToggle, ElkGroups.AtmosphereAutopilot, ElkAaBridge.IsInstalled, ElkAaBridge.MasterOff),
			new ElkSlot("AA_CF_VS_UP", "CF: V/S bug up", ElkAaBridge.CruiseVsUp, ElkGroups.AtmosphereAutopilot, ElkAaBridge.IsInstalled, ElkAaBridge.MasterOff),
			new ElkSlot("AA_CF_VS_DOWN", "CF: V/S bug down", ElkAaBridge.CruiseVsDown, ElkGroups.AtmosphereAutopilot, ElkAaBridge.IsInstalled, ElkAaBridge.MasterOff),
			new ElkSlot("AA_CF_ALT_UP", "CF: ALT bug up", ElkAaBridge.CruiseAltUp, ElkGroups.AtmosphereAutopilot, ElkAaBridge.IsInstalled, ElkAaBridge.MasterOff),
			new ElkSlot("AA_CF_ALT_DOWN", "CF: ALT bug down", ElkAaBridge.CruiseAltDown, ElkGroups.AtmosphereAutopilot, ElkAaBridge.IsInstalled, ElkAaBridge.MasterOff),
			new ElkSlot("AA_CF_ALT_SYNC", "CF: ALT bug = current", ElkAaBridge.CruiseAltSync, ElkGroups.AtmosphereAutopilot, ElkAaBridge.IsInstalled, ElkAaBridge.MasterOff),
			new ElkSlot("AA_CF_HDG_UP", "CF: HDG bug up", ElkAaBridge.CruiseHdgUp, ElkGroups.AtmosphereAutopilot, ElkAaBridge.IsInstalled, ElkAaBridge.MasterOff),
			new ElkSlot("AA_CF_HDG_DOWN", "CF: HDG bug down", ElkAaBridge.CruiseHdgDown, ElkGroups.AtmosphereAutopilot, ElkAaBridge.IsInstalled, ElkAaBridge.MasterOff),
			new ElkSlot("AA_CF_HDG_SYNC", "CF: HDG bug = current", ElkAaBridge.CruiseHdgSync, ElkGroups.AtmosphereAutopilot, ElkAaBridge.IsInstalled, ElkAaBridge.MasterOff),
			new ElkSlot("AA_FBW_MODERATION", "FBW: Moderation", ElkAaBridge.FbwModeration, ElkGroups.AtmosphereAutopilot, ElkAaBridge.IsInstalled, ElkAaBridge.MasterOff),
			new ElkSlot("AA_FBW_ROCKET", "FBW: Rocket mode", ElkAaBridge.FbwRocketMode, ElkGroups.AtmosphereAutopilot, ElkAaBridge.IsInstalled, ElkAaBridge.MasterOff),
			new ElkSlot("AA_FBW_COORD_TURN", "FBW: Coordinated turn", ElkAaBridge.FbwCoordTurn, ElkGroups.AtmosphereAutopilot, ElkAaBridge.IsInstalled, ElkAaBridge.MasterOff),
			// Flag only: takes effect while a controller using the thrust
			// controller is active (AA's own rule), silent otherwise.
			new ElkSlot("AA_SPEED_CONTROL", "AA: Speed control", ElkAaBridge.SpeedControlToggle, ElkGroups.AtmosphereAutopilot, ElkAaBridge.IsInstalled, ElkAaBridge.MasterOff),
			// Speed setpoint by aa_spd_step in the unit shown in AA's window
			// (Mach: step * 0.01), also with speed control off (preset). AA has
			// no native key for this. No-op until the thrust controller exists.
			new ElkSlot("AA_SPD_UP", "AA: SPD bug up", ElkAaBridge.SpeedBugUp, ElkGroups.AtmosphereAutopilot, ElkAaBridge.IsInstalled, ElkAaBridge.MasterOff),
			new ElkSlot("AA_SPD_DOWN", "AA: SPD bug down", ElkAaBridge.SpeedBugDown, ElkGroups.AtmosphereAutopilot, ElkAaBridge.IsInstalled, ElkAaBridge.MasterOff),
			new ElkSlot("AA_THRUST_BALANCING", "AA: Thrust balancing", ElkAaBridge.ThrustBalancingToggle, ElkGroups.AtmosphereAutopilot, ElkAaBridge.IsInstalled, ElkAaBridge.MasterOff),
			// AtmosphereApproach / ApproachAutopilot (AA add-on, same code
			// under its old and new name): row shown only with either DLL
			// loaded. Flips Armed only, like AAPR's own hotkey (no controller
			// selection); arming without a tuned runway is refused by AAPR.
			new ElkSlot("AA_APR_TOGGLE", "APR: Arm/disarm", ElkAaBridge.ApproachArmToggle, ElkGroups.AtmosphereAutopilot, ElkAaBridge.IsApproachInstalled, ElkAaBridge.ApproachDisarm),
			// Ground assist of ApproachAutopilot 1.2.0+ (rows hidden with an
			// older add-on), same calls as its own hotkeys. No-op until the
			// Approach controller exists. Track here is refused, with the
			// add-on's own message, while the assist or the AA master is off,
			// APR is flying or the vessel is not on its wheels.
			new ElkSlot("AA_GND_TOGGLE", "GND: Assist on/off", ElkAaBridge.GroundAssistToggle, ElkGroups.AtmosphereAutopilot, ElkAaBridge.IsGroundAssistInstalled, ElkAaBridge.GroundAssistOff),
			new ElkSlot("AA_GND_TRACK", "GND: Track here", ElkAaBridge.GroundTrackHere, ElkGroups.AtmosphereAutopilot, ElkAaBridge.IsGroundAssistInstalled),

			// --- MechJeb2, tab 1: MechJeb's own action-group actions, by name ---
			// No-op without MechJeb aboard or while the module is Hidden.
			new ElkSlot("MJ_SASS_OFF", "SmartASS: Off", MjAction("OnDeactivateSmartASSAction"), ElkGroups.MechJeb2, ElkMjBridge.IsInstalled, ElkMjBridge.SmartAssOff),
			new ElkSlot("MJ_SASS_KILLROT", "SmartASS: Kill rotation", MjAction("OnKillRotationAction"), ElkGroups.MechJeb2, ElkMjBridge.IsInstalled, ElkMjBridge.SmartAssOff),
			new ElkSlot("MJ_SASS_PROGRADE", "SmartASS: Prograde", MjAction("OnOrbitProgradeAction"), ElkGroups.MechJeb2, ElkMjBridge.IsInstalled, ElkMjBridge.SmartAssOff),
			new ElkSlot("MJ_SASS_RETROGRADE", "SmartASS: Retrograde", MjAction("OnOrbitRetrogradeAction"), ElkGroups.MechJeb2, ElkMjBridge.IsInstalled, ElkMjBridge.SmartAssOff),
			new ElkSlot("MJ_SASS_NORMAL_PLUS", "SmartASS: Normal+", MjAction("OnOrbitNormalAction"), ElkGroups.MechJeb2, ElkMjBridge.IsInstalled, ElkMjBridge.SmartAssOff),
			new ElkSlot("MJ_SASS_NORMAL_MINUS", "SmartASS: Normal-", MjAction("OnOrbitAntinormalAction"), ElkGroups.MechJeb2, ElkMjBridge.IsInstalled, ElkMjBridge.SmartAssOff),
			// MechJeb's RADIAL_PLUS points away from the body, RADIAL_MINUS
			// towards it (no stock-style inversion here).
			new ElkSlot("MJ_SASS_RADIAL_PLUS", "SmartASS: Radial+", MjAction("OnOrbitRadialOutAction"), ElkGroups.MechJeb2, ElkMjBridge.IsInstalled, ElkMjBridge.SmartAssOff),
			new ElkSlot("MJ_SASS_RADIAL_MINUS", "SmartASS: Radial-", MjAction("OnOrbitRadialInAction"), ElkGroups.MechJeb2, ElkMjBridge.IsInstalled, ElkMjBridge.SmartAssOff),
			new ElkSlot("MJ_TRANS_OFF", "Translatron: Off", MjAction("OnTranslatronOffAction"), ElkGroups.MechJeb2, ElkMjBridge.IsInstalled, ElkMjBridge.TransOff),
			new ElkSlot("MJ_TRANS_KEEP_VERT", "Translatron: Keep vertical", MjAction("OnTranslatronKeepVertAction"), ElkGroups.MechJeb2, ElkMjBridge.IsInstalled, ElkMjBridge.TransOff),
			new ElkSlot("MJ_TRANS_ZERO", "Translatron: Speed = 0", ElkMjBridge.TransZero, ElkGroups.MechJeb2, ElkMjBridge.IsInstalled, ElkMjBridge.TransOff),  // the window's "0" button: box + setpoint, unlike MechJeb's own action
			new ElkSlot("MJ_TRANS_KILLH_TOGGLE", "Translatron: Kill H/S", ElkMjBridge.TransKillHToggle, ElkGroups.MechJeb2, ElkMjBridge.IsInstalled, ElkMjBridge.TransOff),  // bridge, not MechJeb's action: honours mj_autoengage
			new ElkSlot("MJ_PANIC", "Translatron: PANIC", MjAction("OnPanicAction"), ElkGroups.MechJeb2, ElkMjBridge.IsInstalled),
			new ElkSlot("MJ_LAND_SOMEWHERE", "Landing: Land somewhere", MjAction("OnLandsomewhereAction"), ElkGroups.MechJeb2, ElkMjBridge.IsInstalled, ElkMjBridge.LandAbort),
			new ElkSlot("MJ_LAND_KSC", "Landing: Land at KSC", MjAction("OnLandTargetAction"), ElkGroups.MechJeb2, ElkMjBridge.IsInstalled, ElkMjBridge.LandAbort),
			new ElkSlot("MJ_ASCENT_TOGGLE", "Ascent: Autopilot on/off", MjAction("OnAscentAPToggleAction"), ElkGroups.MechJeb2, ElkMjBridge.IsInstalled, ElkMjBridge.AscentOff),

			// --- MechJeb2, tab 2 ("+") --- Gates as in MechJeb's windows: NODE needs a
			// node, TARGET+/- a target, Land at target a position target and a vessel
			// not landed, Abort a running landing, Execute a node with a burn vector.
			new ElkSlot("MJ_SASS_NODE", "SmartASS: Node", ElkMjBridge.SmartAssNode, ElkGroups.MechJeb2Plus, ElkMjBridge.IsInstalled, ElkMjBridge.SmartAssOff),
			new ElkSlot("MJ_SASS_TARGET_PLUS", "SmartASS: Target+", ElkMjBridge.SmartAssTargetPlus, ElkGroups.MechJeb2Plus, ElkMjBridge.IsInstalled, ElkMjBridge.SmartAssOff),
			new ElkSlot("MJ_SASS_TARGET_MINUS", "SmartASS: Target-", ElkMjBridge.SmartAssTargetMinus, ElkGroups.MechJeb2Plus, ElkMjBridge.IsInstalled, ElkMjBridge.SmartAssOff),
			new ElkSlot("MJ_TRANS_KEEP_SURF", "Translatron: Keep surface", ElkMjBridge.TransKeepSurface, ElkGroups.MechJeb2Plus, ElkMjBridge.IsInstalled, ElkMjBridge.TransOff),
			new ElkSlot("MJ_TRANS_KEEP_ORBIT", "Translatron: Keep orbital", ElkMjBridge.TransKeepOrbital, ElkGroups.MechJeb2Plus, ElkMjBridge.IsInstalled, ElkMjBridge.TransOff),
			new ElkSlot("MJ_TRANS_SPEED_UP", "Translatron: Speed +step", ElkMjBridge.TransSpeedUp, ElkGroups.MechJeb2Plus, ElkMjBridge.IsInstalled, ElkMjBridge.TransOff),
			new ElkSlot("MJ_TRANS_SPEED_DOWN", "Translatron: Speed -step", ElkMjBridge.TransSpeedDown, ElkGroups.MechJeb2Plus, ElkMjBridge.IsInstalled, ElkMjBridge.TransOff),
			new ElkSlot("MJ_LAND_TARGET", "Landing: Land at target", ElkMjBridge.LandAtTarget, ElkGroups.MechJeb2Plus, ElkMjBridge.IsInstalled, ElkMjBridge.LandAbort),
			new ElkSlot("MJ_LAND_ABORT", "Landing: Abort", ElkMjBridge.LandAbort, ElkGroups.MechJeb2Plus, ElkMjBridge.IsInstalled),
			new ElkSlot("MJ_NODE_EXECUTE_TOGGLE", "Node: Execute / abort", ElkMjBridge.NodeExecuteToggle, ElkGroups.MechJeb2Plus, ElkMjBridge.IsInstalled, ElkMjBridge.NodeAbort),
			new ElkSlot("MJ_MENU_TOGGLE", "MechJeb: Show/hide menu", ElkMjBridge.MenuToggle, ElkGroups.MechJeb2Plus, ElkMjBridge.IsInstalled),

			// --- MechJeb2, tab 3 (Maneuver Planner) --- Each is the planner's
			// "Create node" for one operation with the window's parameters and
			// time reference (session only: MechJeb never saves them), always a
			// new node after the last one. A failure (e.g. no target) shows
			// MechJeb's own error text; no-op if the planner is hidden (career).
			// "advanced transfer" is left out: its node exists only after the
			// porkchop search started from the window. No `off`: makes nodes.
			MjPlan("MJ_PLAN_CIRCULARIZE", "Circularize", "OperationCircularize", PlanShape),
			MjPlan("MJ_PLAN_APOAPSIS", "Change Ap", "OperationApoapsis", PlanShape),
			MjPlan("MJ_PLAN_PERIAPSIS", "Change Pe", "OperationPeriapsis", PlanShape),
			MjPlan("MJ_PLAN_PE_AP", "Change Pe and Ap", "OperationEllipticize", PlanShape),
			MjPlan("MJ_PLAN_SEMI_MAJOR", "Change SMA", "OperationSemiMajor", PlanShape),
			MjPlan("MJ_PLAN_ECCENTRICITY", "Change eccentricity", "OperationEccentricity", PlanShape),
			MjPlan("MJ_PLAN_RESONANT", "Resonant orbit", "OperationResonantOrbit", PlanShape),
			MjPlan("MJ_PLAN_INCLINATION", "Change inclination", "OperationInclination", PlanOrientation),
			MjPlan("MJ_PLAN_LAN", "Change LAN", "OperationLan", PlanOrientation),
			MjPlan("MJ_PLAN_APSIS_LONGITUDE", "Change apsis longitude", "OperationLongitude", PlanOrientation),
			MjPlan("MJ_PLAN_HOHMANN", "Hohmann to target", "OperationGeneric", PlanTarget),
			MjPlan("MJ_PLAN_MATCH_PLANES", "Match planes", "OperationPlane", PlanTarget),
			MjPlan("MJ_PLAN_MATCH_VELOCITIES", "Match velocities", "OperationKillRelVel", PlanTarget),
			MjPlan("MJ_PLAN_INTERCEPT", "Intercept at time", "OperationLambert", PlanTarget),
			MjPlan("MJ_PLAN_FINE_TUNE", "Fine tune approach", "OperationCourseCorrection", PlanTarget),
			MjPlan("MJ_PLAN_INTERPLANETARY", "Transfer to planet", "OperationInterplanetaryTransfer", PlanTransfer),
			MjPlan("MJ_PLAN_MOON_RETURN", "Return from moon", "OperationMoonReturn", PlanTransfer),

			// --- NavUtilities --- Like a left click on its toolbar button (HSI
			// window); no-op if its Flight addon is not awake.
			new ElkSlot("NAV_HSI_TOGGLE", "NavUtilities: HSI window", FireNavHsiToggle, ElkGroups.NavUtilities, ElkNavBridge.IsInstalled),

			// --- SCANsat --- Each toggles one window like its toolbar button or
			// toolbar menu entry; no-op before SCANsat has created its flight UI.
			// No `off`: windows only, nothing to switch off on a set change.
			// Zoom map opens centred on the vessel (as from the toolbar menu);
			// SCANsat's own Vessel Lock and auto-refresh buttons keep it there.
			new ElkSlot("SCAN_SMALL_MAP_TOGGLE", "Small map", ElkScanBridge.ToggleSmallMap, ElkGroups.SCANsat, ElkScanBridge.IsInstalled) { mapDefault = true },
			new ElkSlot("SCAN_BIG_MAP_TOGGLE", "Big map", ElkScanBridge.ToggleBigMap, ElkGroups.SCANsat, ElkScanBridge.IsInstalled) { mapDefault = true },
			new ElkSlot("SCAN_ZOOM_MAP_TOGGLE", "Zoom map", ElkScanBridge.ToggleZoomMap, ElkGroups.SCANsat, ElkScanBridge.IsInstalled) { mapDefault = true },
			new ElkSlot("SCAN_OVERLAY_TOGGLE", "Planetary overlay", ElkScanBridge.ToggleOverlay, ElkGroups.SCANsat, ElkScanBridge.IsInstalled) { mapDefault = true },
			new ElkSlot("SCAN_INSTRUMENTS_TOGGLE", "Instruments", ElkScanBridge.ToggleInstruments, ElkGroups.SCANsat, ElkScanBridge.IsInstalled) { mapDefault = true },
		};

		/// <summary>Stock SAS slot -> SmartASS slot with the same meaning (Copy from/to SAS in the MechJeb2 tab). Radial follows the navball on both sides.</summary>
		public static readonly string[,] SasToSmartAss =
		{
			{ "SAS_STABILITY", "MJ_SASS_KILLROT" },
			{ "SAS_PROGRADE", "MJ_SASS_PROGRADE" },
			{ "SAS_RETROGRADE", "MJ_SASS_RETROGRADE" },
			{ "SAS_NORMAL", "MJ_SASS_NORMAL_PLUS" },
			{ "SAS_ANTINORMAL", "MJ_SASS_NORMAL_MINUS" },
			{ "SAS_RADIAL_IN", "MJ_SASS_RADIAL_MINUS" },
			{ "SAS_RADIAL_OUT", "MJ_SASS_RADIAL_PLUS" },
			{ "SAS_TARGET", "MJ_SASS_TARGET_PLUS" },
			{ "SAS_ANTITARGET", "MJ_SASS_TARGET_MINUS" },
			{ "SAS_MANEUVER", "MJ_SASS_NODE" },
		};

		private static Action<Vessel> MjAction(string actionName)
		{
			return delegate(Vessel vessel) { ElkMjBridge.FireAction(vessel, actionName); };
		}

		private const string NodeSection = "Node";
		private const string BurnSection = "Burn";
		private const string TimeSection = "Time and orbit";
		private const string StepSection = "Precision step";

		/// <summary>A Maneuver tab slot: fires in map view by default (the editor works there only).</summary>
		private static ElkSlot NodeSlot(string id, string displayName, Action<Vessel> fire, string section)
		{
			ElkSlot slot = new ElkSlot(id, displayName, fire, ElkGroups.Maneuver, null);
			slot.mapDefault = true;
			slot.section = section;
			return slot;
		}

		/// <summary>A button of the editor's vector handles tab, optionally repeating while held.</summary>
		private static ElkSlot NodeHandle(string id, string displayName, string buttonField, string section, bool repeat)
		{
			ElkSlot slot = NodeSlot(id, displayName, ElkNodes.HandleButton(id, buttonField), section);
			slot.repeat = repeat;
			return slot;
		}

		private const string PlanShape = "Orbit shape";
		private const string PlanOrientation = "Orbit orientation";
		private const string PlanTarget = "Target";
		private const string PlanTransfer = "Transfer";

		/// <summary>A Maneuver Planner slot: one MuMech operation type, fires in map view by default.</summary>
		private static ElkSlot MjPlan(string id, string displayName, string operationTypeName, string section)
		{
			Action<Vessel> fire = delegate(Vessel vessel) { ElkMjBridge.PlanOperation(vessel, operationTypeName); };
			ElkSlot slot = new ElkSlot(id, displayName, fire, ElkGroups.MechJeb2Planner, ElkMjBridge.IsInstalled);
			slot.mapDefault = true;
			slot.section = section;
			return slot;
		}

		private static void FireSetNext(Vessel vessel)
		{
			ElkSets.Step(vessel, 1);
		}

		private static void FireSetPrev(Vessel vessel)
		{
			ElkSets.Step(vessel, -1);
		}

		private static void FireBrakesToggle(Vessel vessel)
		{
			vessel.ActionGroups.ToggleGroup(KSPActionGroup.Brakes);
		}

		// `off` of the stock slots: the same flips as the B and T keys. Clearing
		// SAS makes VesselAutopilot.Update() call Disable() later in the frame.
		private static void FireBrakesOff(Vessel vessel)
		{
			vessel.ActionGroups.SetGroup(KSPActionGroup.Brakes, false);
		}

		private static void FireSasOff(Vessel vessel)
		{
			vessel.ActionGroups.SetGroup(KSPActionGroup.SAS, false);
		}

		private static Action<Vessel> GearSlot(bool down)
		{
			return delegate(Vessel vessel)
			{
				ActionGroupList groups = vessel.ActionGroups;
				if (groups[KSPActionGroup.Gear] != down)
				{
					groups.SetGroup(KSPActionGroup.Gear, down);
					return;
				}

				// State already matches: deliberate no-op, like the GEAR
				// button, unless gear_resync is on. ModuleWheelDeployment
				// deploys on Activate only from retracted/retracting and
				// retracts on Deactivate only from deployed/deploying, so parts
				// already there are untouched. Verified decompiled.
				if (ElkConfig.GearResync)
				{
					ResendGroup(vessel, KSPActionGroup.Gear, down);
				}
			};
		}

		private static Action<Vessel> LightsSlot(bool on)
		{
			return delegate(Vessel vessel)
			{
				ActionGroupList groups = vessel.ActionGroups;
				if (groups[KSPActionGroup.Light] != on)
				{
					groups.SetGroup(KSPActionGroup.Light, on);
				}
				else if (ElkConfig.LightsResync)
				{
					// ModuleLight.SetLightState(true) on a lit lamp only restarts
					// its blink phase, not the fade. Verified decompiled.
					ResendGroup(vessel, KSPActionGroup.Light, on);
				}

				// On EVA the LIGHTS button also calls ToggleLamp(): the helmet
				// lamp is not in the action group. Verified decompiled.
				if (vessel.isEVA && vessel.evaController != null && vessel.evaController.lampOn != on)
				{
					vessel.evaController.ToggleLamp();
				}
			};
		}

		/// <summary>Sends Activate (on) or Deactivate to every action of the group without flipping its state: the same action list and parameter ActionGroupList.ToggleGroup() builds, cooldown honoured. Verified decompiled.</summary>
		private static void ResendGroup(Vessel vessel, KSPActionGroup group, bool on)
		{
			if (vessel.ActionGroups.CooldownTimeRemaining(group) > 0.0)
				return;

			int overrideGroup = 0;
			bool overrideDefault = false;
			if (GameSettings.ADDITIONAL_ACTION_GROUPS)
			{
				overrideGroup = vessel.GroupOverride;
				if (overrideGroup > 0 && overrideGroup <= vessel.OverrideDefault.Length)
				{
					overrideDefault = vessel.OverrideDefault[overrideGroup - 1];
				}
			}
			KSPActionParam param = new KSPActionParam(group,
				on ? KSPActionType.Activate : KSPActionType.Deactivate);
			List<BaseAction> actions = BaseAction.CreateActionList(vessel.parts, group, overrideGroup, overrideDefault, true);
			for (int i = 0; i < actions.Count; i++)
			{
				actions[i].Invoke(param);
			}
			ElkLog.Info("[ELK] " + group + " resync: " + param.type + " resent to " + actions.Count + " actions");
		}

		private static void FireNavHsiToggle(Vessel vessel)
		{
			ElkNavBridge.ToggleHsi();
		}

		private static Action<Vessel> SasSlot(VesselAutopilot.AutopilotMode mode)
		{
			return delegate(Vessel vessel)
			{
				bool sasOn = vessel.ActionGroups[KSPActionGroup.SAS];

				// With SAS off, a mode key is only meaningful if we are
				// allowed to switch SAS on for the player ("as if T had been
				// pressed first"); otherwise the press is a deliberate no-op.
				if (!sasOn && !ElkConfig.SasAutoEngage)
					return;

				// CanSetMode() first, before touching the action group: a
				// Maneuver/Target key with nothing selected must not engage
				// SAS as a side effect of doing nothing else.
				if (!vessel.Autopilot.CanSetMode(mode))
					return;

				if (!sasOn)
				{
					vessel.ActionGroups.SetGroup(KSPActionGroup.SAS, true);
				}

				// The !Enabled half matters: SetGroup() only flips the flag and
				// VesselAutopilot.Update() later calls Enable() = StabilityAssist, so Mode
				// equal to the request must still call Enable(mode). Verified decompiled.
				if (!vessel.Autopilot.Enabled || vessel.Autopilot.Mode != mode)
				{
					vessel.Autopilot.Enable(mode);
				}

				// Only reached when the key did select a mode: a press that
				// no-ops above leaves a hidden navball hidden.
				if (ElkConfig.SasNavball)
				{
					ElkNavball.Show();
				}
			};
		}

		/// <summary>The slot with this id, or null.</summary>
		public static ElkSlot Find(string id)
		{
			for (int i = 0; i < All.Count; i++)
			{
				if (All[i].id == id)
					return All[i];
			}
			return null;
		}
	}
}
