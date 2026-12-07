// MechJeb2 by reflection only. Layer 1: the [KSPAction] methods of MechJebCore
// by name; layer 2: modules of the master core (SmartASS, Translatron,
// Landing, Node, Maneuver Planner) with the same gates as MechJeb's UI.
// Verified on 2.15.3.0.

using System;
using System.Collections;
using System.Collections.Generic;
using System.Reflection;
using UnityEngine;

namespace ELK
{
	public static class ElkMjBridge
	{
		private const string ModLabel = "MechJeb2";
		private const string DllName = "MechJeb2";
		private const string Ns = "MuMech.";

		public const string OptAutoEngage = "mj_autoengage";
		public const string OptAutoShow = "mj_autoshow";
		public const string OptTransStep = "mj_trans_step";
		public const string OptNavball = "mj_navball";

		private const string SmartAssModule = "MechJebModuleSmartASS";
		private const string SmartAssOffAction = "OnDeactivateSmartASSAction";

		private static bool installChecked;
		private static bool installed;
		private static Assembly assembly;

		private static bool resolved;
		private static bool ready;

		private static Type coreType;
		private static MethodInfo getMasterMechJeb;        // static VesselExtensions.GetMasterMechJeb(Vessel)
		private static MethodInfo getComputerModuleByName; // MechJebCore.GetComputerModule(string)
		private static FieldInfo coreThrust;
		private static FieldInfo coreLanding;
		private static FieldInfo coreNode;
		private static FieldInfo coreTarget;
		private static PropertyInfo coreAscent;            // MechJebCore.Ascent
		private static PropertyInfo moduleEnabled;         // ComputerModule.Enabled
		private static FieldInfo displayHidden;            // DisplayModule.Hidden

		private static FieldInfo sassMode;
		private static FieldInfo sassTarget;
		private static MethodInfo sassEngage;
		private static object sassModeTarget;              // Mode.TARGET
		private static object sassTargetNode;              // Target.NODE
		private static object sassTargetPlus;              // Target.TARGET_PLUS
		private static object sassTargetMinus;             // Target.TARGET_MINUS

		private static MethodInfo transSetMode;            // Translatron.SetMode(TMode)
		private static PropertyInfo thrustTmode;           // ThrustController.Tmode
		private static FieldInfo thrustTransSpdAct;
		private static FieldInfo thrustTransKillH;         // ThrustController.TransKillH
		private static FieldInfo transSpd;                 // Translatron.trans_spd (EditableDouble)
		private static PropertyInfo editableVal;           // EditableDoubleMult.Val
		private static object tmodeOff;
		private static object tmodeKeepVertical;
		private static object tmodeKeepSurface;
		private static object tmodeKeepOrbital;

		private static PropertyInfo targetNormalExists;
		private static PropertyInfo targetPositionExists;
		private static MethodInfo landingLandAtTarget;     // LandAtPositionTarget(object)
		private static MethodInfo landingStop;             // StopLanding()
		private static MethodInfo nodeExecuteOne;          // ExecuteOneNode(object)
		private static MethodInfo nodeAbort;               // Abort()
		private static MethodInfo menuShowHide;            // MechJebModuleMenu.ShowHideWindow()

		private static FieldInfo plannerOperations;        // static MechJebModuleManeuverPlanner._operation (Operation[])
		private static MethodInfo operationMakeNodes;      // Operation.MakeNodes(Orbit, double, MechJebModuleTargetController)
		private static MethodInfo operationError;          // Operation.GetErrorMessage()
		private static FieldInfo maneuverDv;               // ManeuverParameters.dV
		private static FieldInfo maneuverUt;               // ManeuverParameters.UT
		private static MethodInfo placeManeuverNode;       // static VesselExtensions.PlaceManeuverNode(Vessel, Orbit, Vector3d, double)
		private static FieldInfo aerobrakeNode;            // MechJebModuleLandingPredictions.aerobrakeNode
		private static readonly Dictionary<string, object> operations = new Dictionary<string, object>();

		private static readonly Dictionary<string, MethodInfo> actions = new Dictionary<string, MethodInfo>();

		private static bool warnedNoCore;
		private static bool warnedInvoke;

		// ---- options ----

		public static bool AutoEngage
		{
			get { return ElkConfig.GetBool(ElkGroups.MechJeb2, OptAutoEngage, true); }
		}

		public static bool AutoShow
		{
			get { return ElkConfig.GetBool(ElkGroups.MechJeb2, OptAutoShow, false); }
		}

		/// <summary>When true, a SmartASS key that engages a vector also brings back a hidden navball (see ElkNavball).</summary>
		public static bool Navball
		{
			get { return ElkConfig.GetBool(ElkGroups.MechJeb2, OptNavball, false); }
		}

		public static float TransStep
		{
			get { return ElkConfig.GetFloat(ElkGroups.MechJeb2, OptTransStep, 1f); }
		}

		/// <summary>True if MechJeb2.dll is loaded. Cheap after the first call; drives the window tabs and the cfg creation.</summary>
		public static bool IsInstalled()
		{
			if (!installChecked)
			{
				installChecked = true;
				assembly = ElkReflection.FindAssembly(DllName);
				installed = assembly != null;
			}
			return installed;
		}

		// ---- resolution ----

		// Every public action calls this first: cached members (targetNormalExists, sassTarget*,
		// tmode*...) are passed as arguments to helpers and evaluated before those resolve, so
		// the very first MechJeb key of a session would otherwise get null.
		private static void Resolve()
		{
			if (resolved)
				return;
			resolved = true;
			if (!IsInstalled())
				return;

			const BindingFlags pubInst = BindingFlags.Public | BindingFlags.Instance;
			const BindingFlags pubStatic = BindingFlags.Public | BindingFlags.Static;

			coreType = ElkReflection.FindType(assembly, Ns + "MechJebCore", ModLabel);
			Type vesselExt = ElkReflection.FindType(assembly, Ns + "VesselExtensions", ModLabel);
			Type computerModule = ElkReflection.FindType(assembly, Ns + "ComputerModule", ModLabel);
			Type displayModule = ElkReflection.FindType(assembly, Ns + "DisplayModule", ModLabel);
			Type sassType = ElkReflection.FindType(assembly, Ns + "MechJebModuleSmartASS", ModLabel);
			Type transType = ElkReflection.FindType(assembly, Ns + "MechJebModuleTranslatron", ModLabel);
			Type thrustType = ElkReflection.FindType(assembly, Ns + "MechJebModuleThrustController", ModLabel);
			Type targetType = ElkReflection.FindType(assembly, Ns + "MechJebModuleTargetController", ModLabel);
			Type landingType = ElkReflection.FindType(assembly, Ns + "MechJebModuleLandingAutopilot", ModLabel);
			Type nodeType = ElkReflection.FindType(assembly, Ns + "MechJebModuleNodeExecutor", ModLabel);
			Type menuType = ElkReflection.FindType(assembly, Ns + "MechJebModuleMenu", ModLabel);

			getMasterMechJeb = ElkReflection.FindMethod(vesselExt, "GetMasterMechJeb", pubStatic, new Type[] { typeof(Vessel) }, ModLabel);
			getComputerModuleByName = ElkReflection.FindMethod(coreType, "GetComputerModule", pubInst, new Type[] { typeof(string) }, ModLabel);
			coreThrust = ElkReflection.FindField(coreType, "Thrust", pubInst, ModLabel);
			coreLanding = ElkReflection.FindField(coreType, "Landing", pubInst, ModLabel);
			coreNode = ElkReflection.FindField(coreType, "Node", pubInst, ModLabel);
			coreTarget = ElkReflection.FindField(coreType, "Target", pubInst, ModLabel);
			coreAscent = ElkReflection.FindProperty(coreType, "Ascent", pubInst, ModLabel);
			moduleEnabled = ElkReflection.FindProperty(computerModule, "Enabled", pubInst, ModLabel);
			displayHidden = ElkReflection.FindField(displayModule, "Hidden", pubInst, ModLabel);

			sassMode = ElkReflection.FindField(sassType, "mode", pubInst, ModLabel);
			sassTarget = ElkReflection.FindField(sassType, "target", pubInst, ModLabel);
			sassEngage = ElkReflection.FindMethod(sassType, "Engage", pubInst, new Type[] { typeof(bool) }, ModLabel);
			Type modeEnum = ElkReflection.FindNestedType(sassType, "Mode", ModLabel);
			Type targetEnum = ElkReflection.FindNestedType(sassType, "Target", ModLabel);
			sassModeTarget = ParseEnum(modeEnum, "TARGET");
			sassTargetNode = ParseEnum(targetEnum, "NODE");
			sassTargetPlus = ParseEnum(targetEnum, "TARGET_PLUS");
			sassTargetMinus = ParseEnum(targetEnum, "TARGET_MINUS");

			Type tmodeEnum = ElkReflection.FindNestedType(thrustType, "TMode", ModLabel);
			transSetMode = (tmodeEnum == null) ? null
				: ElkReflection.FindMethod(transType, "SetMode", pubInst, new Type[] { tmodeEnum }, ModLabel);
			thrustTmode = ElkReflection.FindProperty(thrustType, "Tmode", pubInst, ModLabel);
			thrustTransSpdAct = ElkReflection.FindField(thrustType, "TransSpdAct", pubInst, ModLabel);
			thrustTransKillH = ElkReflection.FindField(thrustType, "TransKillH", pubInst, ModLabel);
			transSpd = ElkReflection.FindField(transType, "trans_spd", pubInst, ModLabel);
			Type editableType = ElkReflection.FindType(assembly, Ns + "EditableDoubleMult", ModLabel);
			editableVal = ElkReflection.FindProperty(editableType, "Val", pubInst, ModLabel);
			tmodeOff = ParseEnum(tmodeEnum, "OFF");
			tmodeKeepVertical = ParseEnum(tmodeEnum, "KEEP_VERTICAL");
			tmodeKeepSurface = ParseEnum(tmodeEnum, "KEEP_SURFACE");
			tmodeKeepOrbital = ParseEnum(tmodeEnum, "KEEP_ORBITAL");

			targetNormalExists = ElkReflection.FindProperty(targetType, "NormalTargetExists", pubInst, ModLabel);
			targetPositionExists = ElkReflection.FindProperty(targetType, "PositionTargetExists", pubInst, ModLabel);
			landingLandAtTarget = ElkReflection.FindMethod(landingType, "LandAtPositionTarget", pubInst, new Type[] { typeof(object) }, ModLabel);
			landingStop = ElkReflection.FindMethod(landingType, "StopLanding", pubInst, Type.EmptyTypes, ModLabel);
			nodeExecuteOne = ElkReflection.FindMethod(nodeType, "ExecuteOneNode", pubInst, new Type[] { typeof(object) }, ModLabel);
			nodeAbort = ElkReflection.FindMethod(nodeType, "Abort", pubInst, Type.EmptyTypes, ModLabel);
			menuShowHide = ElkReflection.FindMethod(menuType, "ShowHideWindow", pubInst, Type.EmptyTypes, ModLabel);

			Type plannerType = ElkReflection.FindType(assembly, Ns + "MechJebModuleManeuverPlanner", ModLabel);
			Type operationType = ElkReflection.FindType(assembly, Ns + "Operation", ModLabel);
			Type maneuverType = ElkReflection.FindType(assembly, Ns + "ManeuverParameters", ModLabel);
			Type predictionsType = ElkReflection.FindType(assembly, Ns + "MechJebModuleLandingPredictions", ModLabel);
			plannerOperations = ElkReflection.FindField(plannerType, "_operation", BindingFlags.NonPublic | BindingFlags.Static, ModLabel);
			operationMakeNodes = (targetType == null) ? null
				: ElkReflection.FindMethod(operationType, "MakeNodes", pubInst, new Type[] { typeof(Orbit), typeof(double), targetType }, ModLabel);
			operationError = ElkReflection.FindMethod(operationType, "GetErrorMessage", pubInst, Type.EmptyTypes, ModLabel);
			maneuverDv = ElkReflection.FindField(maneuverType, "dV", pubInst, ModLabel);
			maneuverUt = ElkReflection.FindField(maneuverType, "UT", pubInst, ModLabel);
			placeManeuverNode = ElkReflection.FindMethod(vesselExt, "PlaceManeuverNode", pubStatic,
				new Type[] { typeof(Vessel), typeof(Orbit), typeof(Vector3d), typeof(double) }, ModLabel);
			aerobrakeNode = ElkReflection.FindField(predictionsType, "aerobrakeNode", pubInst, ModLabel);

			string[] actionNames =
			{
				"OnOrbitProgradeAction", "OnOrbitRetrogradeAction", "OnOrbitNormalAction", "OnOrbitAntinormalAction",
				"OnOrbitRadialInAction", "OnOrbitRadialOutAction", "OnKillRotationAction", "OnDeactivateSmartASSAction",
				"OnLandsomewhereAction", "OnLandTargetAction", "OnPanicAction", "OnTranslatronOffAction",
				"OnTranslatronKeepVertAction", "OnAscentAPToggleAction",
			};
			int actionsFound = 0;
			for (int i = 0; i < actionNames.Length; i++)
			{
				MethodInfo m = ElkReflection.FindMethod(coreType, actionNames[i], pubInst, new Type[] { typeof(KSPActionParam) }, ModLabel);
				actions[actionNames[i]] = m;
				if (m != null)
					actionsFound++;
			}

			ready = coreType != null;
			object[] members =
			{
				getMasterMechJeb, getComputerModuleByName, coreThrust, coreLanding, coreNode, coreTarget, coreAscent, moduleEnabled, displayHidden,
				sassMode, sassTarget, sassEngage, sassModeTarget, sassTargetNode, sassTargetPlus, sassTargetMinus,
				transSetMode, thrustTmode, thrustTransSpdAct, thrustTransKillH, transSpd, editableVal, tmodeOff, tmodeKeepVertical, tmodeKeepSurface, tmodeKeepOrbital,
				targetNormalExists, targetPositionExists, landingLandAtTarget, landingStop, nodeExecuteOne, nodeAbort, menuShowHide,
				plannerOperations, operationMakeNodes, operationError, maneuverDv, maneuverUt, placeManeuverNode, aerobrakeNode,
			};
			int found = 0;
			for (int i = 0; i < members.Length; i++)
			{
				if (members[i] != null)
					found++;
			}
			ElkLog.Info("[ELK] " + ModLabel + " bridge: " + actionsFound + "/" + actionNames.Length + " actions, "
				+ found + "/" + members.Length + " members resolved, core " + (ready ? "active" : "disabled"));
		}

		private static object ParseEnum(Type enumType, string name)
		{
			if (enumType == null)
				return null;
			try
			{
				return Enum.Parse(enumType, name);
			}
			catch (Exception e)
			{
				Debug.LogWarning("[ELK] " + ModLabel + ": enum value " + enumType.Name + "." + name + " missing: " + e.Message);
				return null;
			}
		}

		// ---- layer 1: the KSPActions, on any MechJebCore part of the active vessel ----

		/// <summary>Any MechJebCore PartModule on this vessel, or null (no MechJeb aboard: deliberate no-op).</summary>
		private static object AnyCore(Vessel vessel)
		{
			Resolve();
			if (!ready || vessel == null)
				return null;
			List<Part> parts = vessel.parts;
			for (int p = 0; p < parts.Count; p++)
			{
				PartModuleList modules = parts[p].Modules;
				for (int m = 0; m < modules.Count; m++)
				{
					PartModule module = modules[m];
					if (module != null && coreType.IsInstanceOfType(module))
						return module;
				}
			}
			if (!warnedNoCore)
			{
				warnedNoCore = true;
				Debug.LogWarning("[ELK] " + ModLabel + ": no MechJeb on the active vessel, hotkey ignored (muted from now on)");
			}
			return null;
		}

		/// <summary>Runs one of MechJebCore's own action-group methods, vessel-wide through MechJeb's master core; with mj_autoshow, opens the window of the module it drives.</summary>
		public static void FireAction(Vessel vessel, string actionName)
		{
			Resolve();
			if (!FireAction(vessel, actionName, AutoShow))
				return;
			// mj_navball: a SmartASS vector (not Off) reopens the navball. Engaged is
			// read from MechJeb's own gate: SmartASS module exists and is not Hidden.
			if (Navball && actionName != SmartAssOffAction && WindowFor(actionName) == SmartAssModule
				&& VisibleModule(Master(vessel), SmartAssModule) != null)
			{
				ElkNavball.Show();
			}
		}

		/// <summary>True if the action was invoked without throwing.</summary>
		private static bool FireAction(Vessel vessel, string actionName, bool show)
		{
			object core = AnyCore(vessel);
			if (core == null)
				return false;
			MethodInfo action;
			if (!actions.TryGetValue(actionName, out action) || action == null)
				return false;
			try
			{
				action.Invoke(core, new object[] { new KSPActionParam(KSPActionGroup.None, KSPActionType.Activate) });
			}
			catch (Exception e)
			{
				WarnInvoke(actionName, e);
				return false;
			}
			if (show)
			{
				Show(VisibleModule(Master(vessel), WindowFor(actionName)));
			}
			return true;
		}

		// ---- `off` actions for sets_disengage: switch off, never open a window ----

		public static void SmartAssOff(Vessel vessel) { Resolve(); FireAction(vessel, SmartAssOffAction, false); }
		public static void TransOff(Vessel vessel) { Resolve(); FireAction(vessel, "OnTranslatronOffAction", false); }

		/// <summary>Abort the node executor; no-op when it is not running.</summary>
		public static void NodeAbort(Vessel vessel)
		{
			Resolve();
			object master = Master(vessel);
			object node = CoreField(master, coreNode);
			if (node == null || nodeAbort == null || !IsEnabled(node))
				return;
			try
			{
				nodeAbort.Invoke(node, null);
			}
			catch (Exception e)
			{
				WarnInvoke("Abort", e);
			}
		}

		/// <summary>Ascent autopilot off if it is running (MechJeb's toggle action, guarded by Enabled so it never switches it on).</summary>
		public static void AscentOff(Vessel vessel)
		{
			Resolve();
			object master = Master(vessel);
			if (master == null || coreAscent == null)
				return;
			object ascent;
			try
			{
				ascent = coreAscent.GetValue(master, null);
			}
			catch (Exception e)
			{
				WarnInvoke("Ascent", e);
				return;
			}
			if (ascent == null || !IsEnabled(ascent))
				return;
			FireAction(vessel, "OnAscentAPToggleAction", false);
		}

		/// <summary>The display module whose window shows what an action just did.</summary>
		private static string WindowFor(string actionName)
		{
			if (actionName.StartsWith("OnOrbit") || actionName == "OnKillRotationAction" || actionName == SmartAssOffAction)
				return SmartAssModule;
			if (actionName.StartsWith("OnTranslatron") || actionName == "OnPanicAction")
				return "MechJebModuleTranslatron";
			if (actionName.StartsWith("OnLand"))
				return "MechJebModuleLandingGuidance";
			if (actionName.StartsWith("OnAscent"))
				return "MechJebModuleAscentMenu";
			return "";
		}

		// ---- layer 2: modules of the master core ----

		private static object Master(Vessel vessel)
		{
			Resolve();
			if (!ready || getMasterMechJeb == null || vessel == null)
				return null;
			object master;
			try
			{
				master = getMasterMechJeb.Invoke(null, new object[] { vessel });
			}
			catch (Exception e)
			{
				WarnInvoke("GetMasterMechJeb", e);
				return null;
			}
			if (master == null && !warnedNoCore)
			{
				warnedNoCore = true;
				Debug.LogWarning("[ELK] " + ModLabel + ": no MechJeb on the active vessel, hotkey ignored (muted from now on)");
			}
			return master;
		}

		/// <summary>A display module of the master core by type name, unless it is Hidden (locked in career) - MechJeb's own actions refuse those too.</summary>
		private static object VisibleModule(object master, string typeName)
		{
			if (master == null || getComputerModuleByName == null)
				return null;
			try
			{
				object module = getComputerModuleByName.Invoke(master, new object[] { typeName });
				if (module == null)
					return null;
				if (displayHidden != null && displayHidden.DeclaringType.IsInstanceOfType(module) && (bool)displayHidden.GetValue(module))
					return null;
				return module;
			}
			catch (Exception e)
			{
				WarnInvoke(typeName, e);
				return null;
			}
		}

		private static object CoreField(object master, FieldInfo field)
		{
			if (master == null || field == null)
				return null;
			try
			{
				return field.GetValue(master);
			}
			catch (Exception e)
			{
				WarnInvoke(field.Name, e);
				return null;
			}
		}

		private static bool IsEnabled(object module)
		{
			if (module == null || moduleEnabled == null)
				return false;
			try
			{
				return (bool)moduleEnabled.GetValue(module, null);
			}
			catch (Exception e)
			{
				WarnInvoke("Enabled", e);
				return false;
			}
		}

		/// <summary>mj_autoshow: opens the module's window (DisplayModule.Enabled = true) if it is closed.</summary>
		private static void Show(object module)
		{
			if (!AutoShow || module == null || moduleEnabled == null || IsEnabled(module))
				return;
			try
			{
				moduleEnabled.SetValue(module, true, null);
			}
			catch (Exception e)
			{
				WarnInvoke("Enabled set", e);
			}
		}

		// SmartASS: NODE (top row, any mode) and TARGET_PLUS/MINUS (Mode.TARGET).
		private static void SmartAss(Vessel vessel, object target, bool needTargetMode)
		{
			object master = Master(vessel);
			object sass = VisibleModule(master, SmartAssModule);
			if (sass == null || sassTarget == null || sassEngage == null || target == null)
				return;
			try
			{
				if (needTargetMode)
				{
					if (sassMode == null || sassModeTarget == null)
						return;
					sassMode.SetValue(sass, sassModeTarget);
				}
				sassTarget.SetValue(sass, target);
				sassEngage.Invoke(sass, new object[] { true });
			}
			catch (Exception e)
			{
				WarnInvoke("SmartASS engage", e);
				return;
			}
			Show(sass);
			if (Navball)
			{
				ElkNavball.Show();
			}
		}

		/// <summary>SmartASS NODE: only with a planned maneuver node (the button MechJeb shows only with patched conics unlocked).</summary>
		public static void SmartAssNode(Vessel vessel)
		{
			Resolve();
			if (vessel.patchedConicSolver == null || vessel.patchedConicSolver.maneuverNodes.Count == 0)
				return;
			SmartAss(vessel, sassTargetNode, false);
		}

		private static bool TargetFlag(Vessel vessel, PropertyInfo flag)
		{
			object master = Master(vessel);
			object target = CoreField(master, coreTarget);
			if (target == null || flag == null)
				return false;
			try
			{
				return (bool)flag.GetValue(target, null);
			}
			catch (Exception e)
			{
				WarnInvoke(flag.Name, e);
				return false;
			}
		}

		/// <summary>SmartASS TARGET+/-: only with a vessel or body targeted (Mode.TARGET shows nothing otherwise).</summary>
		public static void SmartAssTargetPlus(Vessel vessel)
		{
			Resolve();
			if (TargetFlag(vessel, targetNormalExists))
				SmartAss(vessel, sassTargetPlus, true);
		}

		public static void SmartAssTargetMinus(Vessel vessel)
		{
			Resolve();
			if (TargetFlag(vessel, targetNormalExists))
				SmartAss(vessel, sassTargetMinus, true);
		}

		// Translatron
		private static object Translatron(Vessel vessel, out object thrust)
		{
			object master = Master(vessel);
			thrust = CoreField(master, coreThrust);
			return VisibleModule(master, "MechJebModuleTranslatron");
		}

		private static void TransSetMode(object translatron, object mode)
		{
			if (translatron == null || transSetMode == null || mode == null)
				return;
			try
			{
				transSetMode.Invoke(translatron, new object[] { mode });
			}
			catch (Exception e)
			{
				WarnInvoke("Translatron.SetMode", e);
			}
		}

		public static void TransKeepSurface(Vessel vessel)
		{
			Resolve();
			object thrust;
			object translatron = Translatron(vessel, out thrust);
			TransSetMode(translatron, tmodeKeepSurface);
			Show(translatron);
		}

		public static void TransKeepOrbital(Vessel vessel)
		{
			Resolve();
			object thrust;
			object translatron = Translatron(vessel, out thrust);
			TransSetMode(translatron, tmodeKeepOrbital);
			Show(translatron);
		}

		/// <summary>Window +/0/- buttons: trans_spd gets delta (or absolute), then is copied
		/// into TransSpdAct. Translatron OFF: mj_autoengage engages KEEP_VERTICAL,
		/// else no-op.</summary>
		private static void TransSpeed(Vessel vessel, bool relative, double delta, double absolute)
		{
			object thrust;
			object translatron = Translatron(vessel, out thrust);
			if (translatron == null || thrust == null || thrustTmode == null || thrustTransSpdAct == null
				|| transSpd == null || editableVal == null || tmodeOff == null)
				return;
			try
			{
				object mode = thrustTmode.GetValue(thrust, null);
				if (tmodeOff.Equals(mode))
				{
					if (!AutoEngage)
						return;
					TransSetMode(translatron, tmodeKeepVertical);
				}
				object box = transSpd.GetValue(translatron);
				if (box == null)
					return;
				double value = relative ? (double)editableVal.GetValue(box, null) + delta : absolute;
				editableVal.SetValue(box, value, null);
				thrustTransSpdAct.SetValue(thrust, (float)value);
			}
			catch (Exception e)
			{
				WarnInvoke("trans_spd", e);
				return;
			}
			Show(translatron);
		}

		public static void TransSpeedUp(Vessel vessel) { Resolve(); TransSpeed(vessel, true, TransStep, 0.0); }
		public static void TransSpeedDown(Vessel vessel) { Resolve(); TransSpeed(vessel, true, -TransStep, 0.0); }
		/// <summary>The window's "0" button; not MechJeb's OnTranslatronZeroSpeedAction, which writes TransSpdAct only.</summary>
		public static void TransZero(Vessel vessel) { Resolve(); TransSpeed(vessel, false, 0.0, 0.0); }

		/// <summary>Kill H/S: flips the flag like MechJeb's action. Translatron OFF with
		/// mj_autoengage: engage KEEP_VERTICAL and switch the flag ON (the flag only
		/// acts in KEEP_VERTICAL).</summary>
		public static void TransKillHToggle(Vessel vessel)
		{
			Resolve();
			object thrust;
			object translatron = Translatron(vessel, out thrust);
			if (translatron == null || thrust == null || thrustTmode == null || thrustTransKillH == null || tmodeOff == null)
				return;
			try
			{
				bool on = !(bool)thrustTransKillH.GetValue(thrust);
				if (tmodeOff.Equals(thrustTmode.GetValue(thrust, null)) && AutoEngage)
				{
					TransSetMode(translatron, tmodeKeepVertical);
					on = true;
				}
				thrustTransKillH.SetValue(thrust, on);
			}
			catch (Exception e)
			{
				WarnInvoke("TransKillH", e);
				return;
			}
			Show(translatron);
		}

		// Landing autopilot
		/// <summary>Land at the current position target: same gates as MechJeb's button (a position target set, vessel not landed).</summary>
		public static void LandAtTarget(Vessel vessel)
		{
			Resolve();
			if (vessel.LandedOrSplashed || !TargetFlag(vessel, targetPositionExists))
				return;
			object master = Master(vessel);
			object landing = CoreField(master, coreLanding);
			object guidance = VisibleModule(master, "MechJebModuleLandingGuidance");
			if (landing == null || guidance == null || landingLandAtTarget == null)
				return;
			try
			{
				landingLandAtTarget.Invoke(landing, new object[] { guidance });
			}
			catch (Exception e)
			{
				WarnInvoke("LandAtPositionTarget", e);
				return;
			}
			Show(guidance);
		}

		/// <summary>Abort the landing autopilot; no-op when it is not running.</summary>
		public static void LandAbort(Vessel vessel)
		{
			Resolve();
			object master = Master(vessel);
			object landing = CoreField(master, coreLanding);
			if (landing == null || landingStop == null || !IsEnabled(landing))
				return;
			try
			{
				landingStop.Invoke(landing, null);
			}
			catch (Exception e)
			{
				WarnInvoke("StopLanding", e);
			}
		}

		// Node executor: what MechJeb's own "Execute Next Node" toolbar button does.
		public static void NodeExecuteToggle(Vessel vessel)
		{
			Resolve();
			object master = Master(vessel);
			object node = CoreField(master, coreNode);
			if (node == null || nodeExecuteOne == null || nodeAbort == null)
				return;
			try
			{
				if (IsEnabled(node))
				{
					nodeAbort.Invoke(node, null);
					return;
				}
				if (vessel.patchedConicSolver == null || vessel.patchedConicSolver.maneuverNodes.Count == 0)
					return;
				if (vessel.patchedConicSolver.maneuverNodes[0].DeltaV.magnitude <= 0.0001)
				{
					ScreenMessages.PostScreenMessage("Maneuver burn vector not set", 3f, ScreenMessageStyle.UPPER_CENTER);
					return;
				}
				object planner = VisibleModule(master, "MechJebModuleManeuverPlanner");
				if (planner == null)
					return;
				nodeExecuteOne.Invoke(node, new object[] { planner });
				Show(planner);
			}
			catch (Exception e)
			{
				WarnInvoke("node executor", e);
			}
		}

		/// <summary>Show/hide MechJeb's master menu window.</summary>
		public static void MenuToggle(Vessel vessel)
		{
			Resolve();
			object master = Master(vessel);
			object menu = VisibleModule(master, "MechJebModuleMenu");
			if (menu == null || menuShowHide == null)
				return;
			try
			{
				menuShowHide.Invoke(menu, null);
			}
			catch (Exception e)
			{
				WarnInvoke("ShowHideWindow", e);
			}
		}

		/// <summary>Native MechJeb hotkey (MechJebCore.Update): Ctrl+V pastes a custom window from the clipboard.</summary>
		public static List<string> DescribeConflicts(ElkBind candidate)
		{
			List<string> hits = new List<string>();
			if (candidate != null && candidate.primary == KeyCode.V)
				hits.Add("MechJeb2 'paste custom window' (Ctrl+V)");
			return hits;
		}

		// ---- Maneuver Planner: one operation per slot ----

		/// <summary>
		/// The planner's "Create node" for one fixed operation (MuMech type name), in
		/// "create new" mode: after the last node (MechJeb's aerobrake prediction node
		/// excluded) on its next patch, else on the current orbit now. Parameters and
		/// time reference are the planner window's: MechJeb keeps one static instance
		/// per operation type, shared by every vessel, never saved (session only).
		/// MakeNodes catches its own exceptions and leaves the text in GetErrorMessage.
		/// </summary>
		public static void PlanOperation(Vessel vessel, string operationTypeName)
		{
			Resolve();
			object master = Master(vessel);
			if (master == null || operationMakeNodes == null || operationError == null || placeManeuverNode == null
				|| maneuverDv == null || maneuverUt == null || vessel.patchedConicSolver == null)
				return;
			if (VisibleModule(master, "MechJebModuleManeuverPlanner") == null)
			{
				ElkLog.Info("[ELK] " + ModLabel + ": maneuver planner not available (hidden or missing), " + operationTypeName + " ignored");
				return;
			}
			object operation = FindOperation(operationTypeName);
			object target = CoreField(master, coreTarget);
			if (operation == null || target == null)
				return;
			try
			{
				Orbit orbit = vessel.orbit;
				double ut = Planetarium.GetUniversalTime();
				ManeuverNode last = LastPlannerNode(vessel, master);
				if (last != null)
				{
					orbit = last.nextPatch;
					ut = last.UT;
				}

				IList nodes = operationMakeNodes.Invoke(operation, new object[] { orbit, ut, target }) as IList;
				if (nodes == null)
				{
					string error = operationError.Invoke(operation, null) as string;
					if (string.IsNullOrEmpty(error))
						error = "no node created";
					ScreenMessages.PostScreenMessage("MJ planner: " + error, 4f, ScreenMessageStyle.UPPER_CENTER);
					ElkLog.Info("[ELK] " + ModLabel + ": " + operationTypeName + " made no node: " + error);
					return;
				}
				for (int i = 0; i < nodes.Count; i++)
				{
					Vector3d dV = (Vector3d)maneuverDv.GetValue(nodes[i]);
					double nodeUt = (double)maneuverUt.GetValue(nodes[i]);
					placeManeuverNode.Invoke(null, new object[] { vessel, orbit, dV, nodeUt });
				}
				ElkLog.Info("[ELK] " + ModLabel + ": " + operationTypeName + " placed " + nodes.Count + " node(s)");
			}
			catch (Exception e)
			{
				WarnInvoke("maneuver planner " + operationTypeName, e);
			}
		}

		/// <summary>The planner's shared instance of an operation type, cached by full name; null (one warning) if absent.</summary>
		private static object FindOperation(string typeName)
		{
			string fullName = Ns + typeName;
			object cached;
			if (operations.TryGetValue(fullName, out cached))
				return cached;
			object found = null;
			if (plannerOperations != null)
			{
				try
				{
					IList all = plannerOperations.GetValue(null) as IList;
					if (all != null)
					{
						for (int i = 0; i < all.Count; i++)
						{
							if (all[i] != null && all[i].GetType().FullName == fullName)
							{
								found = all[i];
								break;
							}
						}
					}
				}
				catch (Exception e)
				{
					WarnInvoke("planner operations", e);
				}
			}
			if (found == null)
				Debug.LogWarning("[ELK] " + ModLabel + ": planner operation " + fullName + " not found, hotkey is a no-op");
			operations[fullName] = found;
			return found;
		}

		/// <summary>Last node of the vessel as the planner window counts them (MechJebModuleManeuverPlanner.GetManeuverNodes): the landing predictor's aerobrake node is not one of them.</summary>
		private static ManeuverNode LastPlannerNode(Vessel vessel, object master)
		{
			List<ManeuverNode> all = vessel.patchedConicSolver.maneuverNodes;
			object aerobrake = null;
			if (aerobrakeNode != null && getComputerModuleByName != null)
			{
				object predictions = getComputerModuleByName.Invoke(master, new object[] { "MechJebModuleLandingPredictions" });
				if (predictions != null)
					aerobrake = aerobrakeNode.GetValue(predictions);
			}
			for (int i = all.Count - 1; i >= 0; i--)
			{
				if (!ReferenceEquals(all[i], aerobrake))
					return all[i];
			}
			return null;
		}

		private static void WarnInvoke(string what, Exception e)
		{
			if (warnedInvoke)
				return;
			warnedInvoke = true;
			Debug.LogWarning("[ELK] " + ModLabel + ": " + what + " failed, further errors muted: " + e);
		}
	}
}
