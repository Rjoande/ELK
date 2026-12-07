// AtmosphereAutopilot (and its approach add-on, AtmosphereApproach or ApproachAutopilot) by reflection only;
// a missing or reshaped member turns its slots into no-ops. Controllers exist
// only after the master was first switched on: activateAutopilot creates them.

using System;
using System.Collections;
using System.Reflection;
using UnityEngine;

namespace ELK
{
	public static class ElkAaBridge
	{
		private const string ModLabel = "AtmosphereAutopilot";
		private const string DllName = "AtmosphereAutopilot";
		private const string Ns = "AtmosphereAutopilot.";

		public const string OptAutoEngage = "aa_autoengage";
		public const string OptAutoShow = "aa_autoshow";
		public const string OptVsStep = "aa_vs_step";
		public const string OptAltStep = "aa_alt_step";
		public const string OptHdgStep = "aa_hdg_step";
		public const string OptSpdStep = "aa_spd_step";

		// Mach is shown with two decimals: one SPD step moves it by step * 0.01.
		private const float MachStepScale = 0.01f;

		private static bool installChecked;
		private static bool installed;
		private static Assembly assembly;

		private static bool resolved;
		private static bool ready;

		private static Type cruiseType;
		private static Type fbwType;
		private static Type ptcType;
		private static Type flightModelType;
		private static Type topType;

		private static PropertyInfo instanceProp;        // AtmosphereAutopilot.Instance
		private static MethodInfo getVesselModules;      // Instance.getVesselModules(Vessel)
		private static MethodInfo mainMenuGuiUpdate;     // Instance.mainMenuGUIUpdate()
		private static PropertyInfo activeProp;          // AutopilotModule.Active
		private static MethodInfo showGui;               // GUIWindow.ShowGUI()
		private static MethodInfo toggleGui;             // GUIWindow.ToggleGUI()
		private static MethodInfo activateAutopilot;     // TopModuleManager.activateAutopilot(Type)

		private static PropertyInfo levelFlightMode;
		private static PropertyInfo courseHoldMode;
		private static PropertyInfo waypointMode;
		private static FieldInfo verticalControl;
		private static FieldInfo heightMode;
		private static FieldInfo prevHeightMode;
		private static FieldInfo desiredCourse;
		private static FieldInfo desiredAltitude;
		private static FieldInfo desiredVertSetpoint;
		private static FieldInfo useKeys;
		private static PropertyInfo delayedValue;         // DelayedFieldFloat.Value
		private static object hmAltitude;
		private static object hmVerticalSpeed;
		private static object hmFlightPathAngle;

		private static PropertyInfo fbwModeration;
		private static PropertyInfo fbwRocketMode;
		private static PropertyInfo fbwCoordTurn;
		private static FieldInfo ptcSpeedControl;
		private static FieldInfo ptcSetpoint;            // ProgradeThrustController.setpoint (SpeedSetpoint struct)
		private static FieldInfo ptcSetpointField;       // ProgradeThrustController.setpoint_field (DelayedFieldFloat)
		private static FieldInfo spValue;                // SpeedSetpoint.value, in the unit shown
		private static FieldInfo spType;                 // SpeedSetpoint.type
		private static object stMach;                    // SpeedType.Mach
		private static FieldInfo fmBalanceEngines;
		private static MethodInfo postStatusMessage;

		// The add-on's DLL and namespace, old name first: same code under both names. With both
		// installed ApproachAutopilot disables itself (takes its controller out of AA's lists and
		// asks to delete the old folder), so the old one is the one that flies and gets the input.
		private static readonly string[] AprDllNames = { "AtmosphereApproach", "ApproachAutopilot" };
		private const string AprControllerTypeSuffix = ".ApproachController";

		private static bool aprChecked;
		private static bool aprInstalled;
		private static Assembly aprAssembly;
		private static string aprDllName;
		private static Type aprType;
		private static PropertyInfo aprArmed;            // ApproachController.Armed
		private static bool gndChecked;
		private static bool gndInstalled;
		private static PropertyInfo aprGroundAssist;     // ApproachController.GroundAssist (ApproachAutopilot >= 1.2.0)
		private static MethodInfo aprGroundTrackHere;    // ApproachController.GroundTrackHere()

		private static bool warnedNoModules;
		private static bool warnedNoController;
		private static bool warnedInvoke;

		public static Assembly Assembly
		{
			get
			{
				IsInstalled();
				return assembly;
			}
		}

		/// <summary>True if AtmosphereAutopilot.dll is loaded. Cheap after the first call; drives the window tab and the cfg creation.</summary>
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

		/// <summary>The approach add-on's assembly when loaded (it cannot load without AA), else null. ElkAaKeys scans it for its native hotkey.</summary>
		public static Assembly ApproachAssembly
		{
			get
			{
				IsApproachInstalled();
				return aprAssembly;
			}
		}

		/// <summary>Name of the approach add-on's DLL in use (AtmosphereApproach or ApproachAutopilot), else null.</summary>
		public static string ApproachName
		{
			get
			{
				IsApproachInstalled();
				return aprDllName;
			}
		}

		/// <summary>True if AtmosphereApproach.dll or ApproachAutopilot.dll is loaded: shows the APR row in the AA tab and gates its slot.</summary>
		public static bool IsApproachInstalled()
		{
			if (!aprChecked)
			{
				aprChecked = true;
				for (int i = 0; i < AprDllNames.Length && aprAssembly == null; i++)
				{
					aprAssembly = ElkReflection.FindAssembly(AprDllNames[i]);
					if (aprAssembly != null)
						aprDllName = AprDllNames[i];
				}
				aprInstalled = aprAssembly != null;
			}
			return aprInstalled;
		}

		/// <summary>True if the loaded approach add-on has the ground assist (ApproachAutopilot 1.2.0
		/// and later): shows the GND rows in the AA tab and gates their slots. Checked on the type
		/// alone, so an older add-on hides the rows instead of logging missing members.</summary>
		public static bool IsGroundAssistInstalled()
		{
			if (!gndChecked)
			{
				gndChecked = true;
				if (IsApproachInstalled())
				{
					try
					{
						Type t = aprAssembly.GetType(aprDllName + AprControllerTypeSuffix, false);
						gndInstalled = t != null
							&& t.GetProperty("GroundAssist", BindingFlags.Public | BindingFlags.Instance) != null
							&& t.GetMethod("GroundTrackHere", BindingFlags.Public | BindingFlags.Instance, null, Type.EmptyTypes, null) != null;
					}
					catch (Exception e)
					{
						Debug.LogWarning("[ELK] " + aprDllName + ": ground assist probe failed: " + e.Message);
					}
				}
			}
			return gndInstalled;
		}

		// ---- options (read live from the AA cfg through ElkConfig) ----

		public static bool AutoEngage
		{
			get { return ElkConfig.GetBool(ElkGroups.AtmosphereAutopilot, OptAutoEngage, true); }
		}

		public static bool AutoShow
		{
			get { return ElkConfig.GetBool(ElkGroups.AtmosphereAutopilot, OptAutoShow, false); }
		}

		public static float VsStep
		{
			get { return ElkConfig.GetFloat(ElkGroups.AtmosphereAutopilot, OptVsStep, 1f); }
		}

		public static float AltStep
		{
			get { return ElkConfig.GetFloat(ElkGroups.AtmosphereAutopilot, OptAltStep, 50f); }
		}

		public static float HdgStep
		{
			get { return ElkConfig.GetFloat(ElkGroups.AtmosphereAutopilot, OptHdgStep, 1f); }
		}

		public static float SpdStep
		{
			get { return ElkConfig.GetFloat(ElkGroups.AtmosphereAutopilot, OptSpdStep, 5f); }
		}

		// ---- resolution ----

		// Every public action calls this first: the types (topType, cruiseType, ptcType...)
		// are passed as arguments to Module/Existing/Engaged/Activate and evaluated before
		// those resolve, so the very first AA key of a session would otherwise get null.
		private static void Resolve()
		{
			if (resolved)
				return;
			resolved = true;
			if (!IsInstalled())
				return;

			const BindingFlags pubInst = BindingFlags.Public | BindingFlags.Instance;
			const BindingFlags anyInst = BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance;

			Type mainType = ElkReflection.FindType(assembly, Ns + "AtmosphereAutopilot", ModLabel);
			Type moduleType = ElkReflection.FindType(assembly, Ns + "AutopilotModule", ModLabel);
			Type guiWindowType = ElkReflection.FindType(assembly, Ns + "GUIWindow", ModLabel);
			Type delayedType = ElkReflection.FindType(assembly, Ns + "DelayedFieldFloat", ModLabel);
			Type messageType = ElkReflection.FindType(assembly, Ns + "MessageManager", ModLabel);
			topType = ElkReflection.FindType(assembly, Ns + "TopModuleManager", ModLabel);
			cruiseType = ElkReflection.FindType(assembly, Ns + "CruiseController", ModLabel);
			fbwType = ElkReflection.FindType(assembly, Ns + "StandardFlyByWire", ModLabel);
			ptcType = ElkReflection.FindType(assembly, Ns + "ProgradeThrustController", ModLabel);
			flightModelType = ElkReflection.FindType(assembly, Ns + "FlightModel", ModLabel);

			instanceProp = ElkReflection.FindProperty(mainType, "Instance", BindingFlags.Public | BindingFlags.Static, ModLabel);
			getVesselModules = ElkReflection.FindMethod(mainType, "getVesselModules", pubInst, new Type[] { typeof(Vessel) }, ModLabel);
			mainMenuGuiUpdate = ElkReflection.FindMethod(mainType, "mainMenuGUIUpdate", pubInst, Type.EmptyTypes, ModLabel);
			activeProp = ElkReflection.FindProperty(moduleType, "Active", pubInst, ModLabel);
			showGui = ElkReflection.FindMethod(guiWindowType, "ShowGUI", pubInst, Type.EmptyTypes, ModLabel);
			toggleGui = ElkReflection.FindMethod(guiWindowType, "ToggleGUI", pubInst, Type.EmptyTypes, ModLabel);
			activateAutopilot = ElkReflection.FindMethod(topType, "activateAutopilot", pubInst, new Type[] { typeof(Type) }, ModLabel);

			levelFlightMode = ElkReflection.FindProperty(cruiseType, "LevelFlightMode", anyInst, ModLabel);
			courseHoldMode = ElkReflection.FindProperty(cruiseType, "CourseHoldMode", anyInst, ModLabel);
			waypointMode = ElkReflection.FindProperty(cruiseType, "WaypointMode", anyInst, ModLabel);
			verticalControl = ElkReflection.FindField(cruiseType, "vertical_control", pubInst, ModLabel);
			heightMode = ElkReflection.FindField(cruiseType, "height_mode", pubInst, ModLabel);
			prevHeightMode = ElkReflection.FindField(cruiseType, "prev_height_change_mode_by_hotkey", anyInst, ModLabel);
			desiredCourse = ElkReflection.FindField(cruiseType, "desired_course", pubInst, ModLabel);
			desiredAltitude = ElkReflection.FindField(cruiseType, "desired_altitude", pubInst, ModLabel);
			desiredVertSetpoint = ElkReflection.FindField(cruiseType, "desired_vertsetpoint", pubInst, ModLabel);
			useKeys = ElkReflection.FindField(cruiseType, "use_keys", BindingFlags.Public | BindingFlags.Static, ModLabel);
			delayedValue = ElkReflection.FindProperty(delayedType, "Value", pubInst, ModLabel);
			Type heightModeType = ElkReflection.FindNestedType(cruiseType, "HeightMode", ModLabel);
			if (heightModeType != null)
			{
				hmAltitude = ParseEnum(heightModeType, "Altitude");
				hmVerticalSpeed = ParseEnum(heightModeType, "VerticalSpeed");
				hmFlightPathAngle = ParseEnum(heightModeType, "FlightPathAngle");
			}

			fbwModeration = ElkReflection.FindProperty(fbwType, "moderation_switch", pubInst, ModLabel);
			fbwRocketMode = ElkReflection.FindProperty(fbwType, "RocketMode", pubInst, ModLabel);
			fbwCoordTurn = ElkReflection.FindProperty(fbwType, "Coord_turn", pubInst, ModLabel);
			ptcSpeedControl = ElkReflection.FindField(ptcType, "spd_control_enabled", pubInst, ModLabel);
			ptcSetpoint = ElkReflection.FindField(ptcType, "setpoint", pubInst, ModLabel);
			ptcSetpointField = ElkReflection.FindField(ptcType, "setpoint_field", anyInst, ModLabel);
			Type setpointType = ElkReflection.FindType(assembly, Ns + "SpeedSetpoint", ModLabel);
			spValue = ElkReflection.FindField(setpointType, "value", pubInst, ModLabel);
			spType = ElkReflection.FindField(setpointType, "type", pubInst, ModLabel);
			Type speedTypeEnum = ElkReflection.FindType(assembly, Ns + "SpeedType", ModLabel);
			if (speedTypeEnum != null)
				stMach = ParseEnum(speedTypeEnum, "Mach");
			fmBalanceEngines = ElkReflection.FindField(flightModelType, "balance_engines", pubInst, ModLabel);
			postStatusMessage = ElkReflection.FindMethod(messageType, "post_status_message", BindingFlags.Public | BindingFlags.Static, new Type[] { typeof(string) }, ModLabel);

			ready = instanceProp != null && getVesselModules != null && activeProp != null && topType != null;
			object[] members =
			{
				instanceProp, getVesselModules, mainMenuGuiUpdate, activeProp, showGui, toggleGui, activateAutopilot,
				levelFlightMode, courseHoldMode, waypointMode, verticalControl, heightMode, prevHeightMode,
				desiredCourse, desiredAltitude, desiredVertSetpoint, useKeys, delayedValue, hmAltitude, hmVerticalSpeed, hmFlightPathAngle,
				fbwModeration, fbwRocketMode, fbwCoordTurn, ptcSpeedControl, fmBalanceEngines, postStatusMessage,
				ptcSetpoint, ptcSetpointField, spValue, spType, stMach,
				topType, cruiseType, fbwType, ptcType, flightModelType,
			};
			int found = 0;
			for (int i = 0; i < members.Length; i++)
			{
				if (members[i] != null)
					found++;
			}
			ElkLog.Info("[ELK] " + ModLabel + " bridge: " + found + "/" + members.Length + " members resolved, core " + (ready ? "active" : "disabled"));

			if (IsApproachInstalled())
			{
				aprType = ElkReflection.FindType(aprAssembly, aprDllName + AprControllerTypeSuffix, aprDllName);
				aprArmed = ElkReflection.FindProperty(aprType, "Armed", pubInst, aprDllName);
				int aprFound = (aprType != null ? 1 : 0) + (aprArmed != null ? 1 : 0);
				int aprTotal = 2;
				string gnd = "absent (add-on older than 1.2.0)";
				if (IsGroundAssistInstalled())
				{
					aprGroundAssist = ElkReflection.FindProperty(aprType, "GroundAssist", pubInst, aprDllName);
					aprGroundTrackHere = ElkReflection.FindMethod(aprType, "GroundTrackHere", pubInst, Type.EmptyTypes, aprDllName);
					aprFound += (aprGroundAssist != null ? 1 : 0) + (aprGroundTrackHere != null ? 1 : 0);
					aprTotal += 2;
					gnd = (aprGroundAssist != null && aprGroundTrackHere != null) ? "active" : "partly disabled";
				}
				ElkLog.Info("[ELK] " + aprDllName + " bridge: " + aprFound + "/" + aprTotal + " members resolved, APR hotkey " + (aprArmed != null ? "active" : "disabled") + ", GND hotkeys " + gnd);
			}
		}

		private static object ParseEnum(Type enumType, string name)
		{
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

		// ---- instance access ----

		private static object MainInstance()
		{
			try
			{
				return instanceProp.GetValue(null, null);
			}
			catch (Exception e)
			{
				WarnInvoke("Instance", e);
				return null;
			}
		}

		/// <summary>AA's module of the given type for this vessel, or null (AA not ready, vessel unknown to AA, type unresolved).</summary>
		private static object Module(Vessel vessel, Type type)
		{
			Resolve();
			if (!ready || type == null)
				return null;
			object main = MainInstance();
			if (main == null)
				return null;
			IDictionary modules;
			try
			{
				modules = getVesselModules.Invoke(main, new object[] { vessel }) as IDictionary;
			}
			catch (Exception e)
			{
				WarnInvoke("getVesselModules", e);
				return null;
			}
			if (modules == null)
			{
				// AA creates a vessel's module map on vessel switch; a
				// vessel it has never seen yet has none: deliberate no-op.
				if (!warnedNoModules)
				{
					warnedNoModules = true;
					Debug.LogWarning("[ELK] " + ModLabel + ": no module map for the active vessel yet, hotkey ignored");
				}
				return null;
			}
			return modules.Contains(type) ? modules[type] : null;
		}

		private static bool IsActive(object module)
		{
			try
			{
				return (bool)activeProp.GetValue(module, null);
			}
			catch (Exception e)
			{
				WarnInvoke("Active", e);
				return false;
			}
		}

		private static void RefreshMainMenu()
		{
			if (mainMenuGuiUpdate == null)
				return;
			object main = MainInstance();
			if (main == null)
				return;
			try
			{
				mainMenuGuiUpdate.Invoke(main, null);
			}
			catch (Exception e)
			{
				WarnInvoke("mainMenuGUIUpdate", e);
			}
		}

		private static void Show(object window)
		{
			if (window == null || showGui == null)
				return;
			try
			{
				showGui.Invoke(window, null);
			}
			catch (Exception e)
			{
				WarnInvoke("ShowGUI", e);
			}
		}

		private static void Message(string text)
		{
			if (postStatusMessage == null)
				return;
			try
			{
				postStatusMessage.Invoke(null, new object[] { text });
			}
			catch (Exception e)
			{
				WarnInvoke("post_status_message", e);
			}
		}

		/// <summary>activateAutopilot(type): switches master on and makes that controller the active one. True on success.</summary>
		private static bool Activate(Vessel vessel, Type controllerType)
		{
			object top = Module(vessel, topType);
			if (top == null || activateAutopilot == null || controllerType == null)
				return false;
			try
			{
				activateAutopilot.Invoke(top, new object[] { controllerType });
			}
			catch (Exception e)
			{
				WarnInvoke("activateAutopilot", e);
				return false;
			}
			RefreshMainMenu();
			if (AutoShow)
			{
				Show(top);
				Show(Module(vessel, controllerType));
			}
			return true;
		}

		/// <summary>The controller a slot needs, activating it first when aa_autoengage
		/// allows; null = no-op (AA absent, vessel unknown, controller off).</summary>
		private static object Engaged(Vessel vessel, Type controllerType)
		{
			bool switchedOn;
			return Engaged(vessel, controllerType, out switchedOn);
		}

		/// <summary>switchedOn: this press switched the controller on (aa_autoengage), so a toggle slot forces its "on" state instead of flipping whatever AA had saved.</summary>
		private static object Engaged(Vessel vessel, Type controllerType, out bool switchedOn)
		{
			switchedOn = false;
			object controller = Module(vessel, controllerType);
			if (controller != null && IsActive(controller))
				return controller;
			if (!AutoEngage)
				return null;
			// A null controller on a vessel AA knows means its master has
			// never been on: activateAutopilot builds the modules, so
			// look the controller up again afterwards.
			if (!Activate(vessel, controllerType))
				return null;
			switchedOn = true;
			return (controller != null) ? controller : Module(vessel, controllerType);
		}

		/// <summary>A module instance, active or not, for slots that only set a value or
		/// flag. Null (logged once) while the master has never been on.</summary>
		private static object Existing(Vessel vessel, Type type, string what)
		{
			object module = Module(vessel, type);
			if (module == null && !warnedNoController && Module(vessel, topType) != null)
			{
				warnedNoController = true;
				ElkLog.Info("[ELK] " + ModLabel + ": " + what + " not created yet (master never switched on for this vessel), hotkey ignored");
			}
			return module;
		}

		// ---- slot actions: AtmosphereApproach / ApproachAutopilot ----

		/// <summary>APR arm/disarm like AAPR's own hotkey: flips Armed on the vessel's existing
		/// Approach controller and nothing else (no selection, no master switch, so whatever is
		/// flying keeps flying until localizer capture). Ignores aa_autoengage; AAPR gates the
		/// runway itself. No-op while the controller does not exist yet (master never switched
		/// on for this vessel), like AAPR's hotkey.</summary>
		public static void ApproachArmToggle(Vessel vessel)
		{
			Resolve();
			if (!ready || aprType == null || aprArmed == null)
				return;
			object apr = Existing(vessel, aprType, "Approach controller");
			if (apr == null)
				return;
			try
			{
				bool armed = (bool)aprArmed.GetValue(apr, null);
				aprArmed.SetValue(apr, !armed, null);
			}
			catch (Exception e)
			{
				WarnInvoke("Armed", e);
			}
		}

		/// <summary>sets_disengage for APR: disarm if armed. MasterOff would not do, since an armed
		/// APR survives the master switch and switches it back on at capture.</summary>
		public static void ApproachDisarm(Vessel vessel)
		{
			Resolve();
			if (!ready || aprType == null || aprArmed == null)
				return;
			object apr = Module(vessel, aprType);
			if (apr == null)
				return;
			try
			{
				if ((bool)aprArmed.GetValue(apr, null))
					aprArmed.SetValue(apr, false, null);
			}
			catch (Exception e)
			{
				WarnInvoke("Armed", e);
			}
		}

		/// <summary>GND keys with aa_autoengage: the assist only works with the AA master on, so
		/// switch the master on as AA's own master button does (Active = true keeps the
		/// selected controller and builds the vessel's controllers the first time). No-op when
		/// the master is already on or the option is off.</summary>
		private static void MasterOnForGround(Vessel vessel)
		{
			if (!AutoEngage)
				return;
			object top = Module(vessel, topType);
			if (top == null || IsActive(top))
				return;
			try
			{
				activeProp.SetValue(top, true, null);
			}
			catch (Exception e)
			{
				WarnInvoke("Active set", e);
				return;
			}
			RefreshMainMenu();
			if (AutoShow)
				Show(top);
		}

		/// <summary>GND assist on/off like ApproachAutopilot's own hotkey: flips GroundAssist (the
		/// per-vessel switch of its Ground assist window, which posts its own message) on the
		/// vessel's Approach controller. Switching it on also switches the AA master on
		/// (MasterOnForGround), which creates the controller if the master was never on;
		/// otherwise no-op while the controller does not exist yet.</summary>
		public static void GroundAssistToggle(Vessel vessel)
		{
			Resolve();
			if (!ready || aprType == null || aprGroundAssist == null)
				return;
			try
			{
				object apr = Module(vessel, aprType);
				bool wantOn = apr == null || !(bool)aprGroundAssist.GetValue(apr, null);
				if (wantOn)
					MasterOnForGround(vessel);
				apr = Existing(vessel, aprType, "Approach controller");
				if (apr == null)
					return;
				// The setter ignores an unchanged value: a press meant as "on" never
				// switches off an assist the freshly built controller already had on.
				aprGroundAssist.SetValue(apr, wantOn, null);
			}
			catch (Exception e)
			{
				WarnInvoke("GroundAssist", e);
			}
		}

		/// <summary>sets_disengage for GND assist: switch it off if on (its setter releases a run in progress).</summary>
		public static void GroundAssistOff(Vessel vessel)
		{
			Resolve();
			if (!ready || aprType == null || aprGroundAssist == null)
				return;
			object apr = Module(vessel, aprType);
			if (apr == null)
				return;
			try
			{
				if ((bool)aprGroundAssist.GetValue(apr, null))
					aprGroundAssist.SetValue(apr, false, null);
			}
			catch (Exception e)
			{
				WarnInvoke("GroundAssist", e);
			}
		}

		/// <summary>GND track here like ApproachAutopilot's own hotkey: GroundTrackHere() on the
		/// vessel's existing Approach controller. The add-on itself refuses (with a message) when
		/// the assist is off, the master is off, APR is flying or the vessel is not on its wheels.
		/// Switches the AA master on first (MasterOnForGround).</summary>
		public static void GroundTrackHere(Vessel vessel)
		{
			Resolve();
			if (!ready || aprType == null || aprGroundTrackHere == null)
				return;
			MasterOnForGround(vessel);
			object apr = Existing(vessel, aprType, "Approach controller");
			if (apr == null)
				return;
			try
			{
				aprGroundTrackHere.Invoke(apr, null);
			}
			catch (Exception e)
			{
				WarnInvoke("GroundTrackHere", e);
			}
		}

		// ---- slot actions: manager ----

		public static void ToggleMaster(Vessel vessel)
		{
			Resolve();
			object top = Module(vessel, topType);
			if (top == null)
				return;
			bool wasActive = IsActive(top);
			try
			{
				activeProp.SetValue(top, !wasActive, null);
			}
			catch (Exception e)
			{
				WarnInvoke("Active set", e);
				return;
			}
			RefreshMainMenu();
			if (!wasActive && AutoShow)
				Show(top);
		}

		/// <summary>sets_disengage: master off, which stops every AA controller; no-op if already off.</summary>
		public static void MasterOff(Vessel vessel)
		{
			Resolve();
			object top = Module(vessel, topType);
			if (top == null || !IsActive(top))
				return;
			try
			{
				activeProp.SetValue(top, false, null);
			}
			catch (Exception e)
			{
				WarnInvoke("Active set", e);
				return;
			}
			RefreshMainMenu();
		}

		public static void ToggleGui(Vessel vessel)
		{
			Resolve();
			object top = Module(vessel, topType);
			if (top == null || toggleGui == null)
				return;
			try
			{
				toggleGui.Invoke(top, null);
			}
			catch (Exception e)
			{
				WarnInvoke("ToggleGUI", e);
			}
		}

		public static void SelectFbw(Vessel vessel)
		{
			Resolve();
			Activate(vessel, fbwType);
		}

		public static void SelectCruise(Vessel vessel)
		{
			Resolve();
			Activate(vessel, cruiseType);
		}

		/// <summary>FD key: master on = Cruise <-> Standard FBW; master off = Standard FBW
		/// (AA's default controller on a fresh vessel).</summary>
		public static void ToggleFd(Vessel vessel)
		{
			Resolve();
			object top = Module(vessel, topType);
			if (top == null)
				return;
			object cruise = Module(vessel, cruiseType);
			bool toCruise = IsActive(top) && cruise != null && !IsActive(cruise);
			Activate(vessel, toCruise ? cruiseType : fbwType);
		}

		// ---- slot actions: Cruise Flight ----

		private static void SetCruiseMode(Vessel vessel, PropertyInfo modeProp, string message)
		{
			object cruise = Engaged(vessel, cruiseType);
			if (cruise == null || modeProp == null)
				return;
			try
			{
				modeProp.SetValue(cruise, true, null);
			}
			catch (Exception e)
			{
				WarnInvoke(modeProp.Name, e);
				return;
			}
			Message(message);
			RefreshMainMenu();
		}

		public static void CruiseLevel(Vessel vessel)
		{
			Resolve();
			SetCruiseMode(vessel, levelFlightMode, "Level flight mode selected");
		}

		public static void CruiseHeading(Vessel vessel)
		{
			Resolve();
			// CourseHoldMode's setter silently refuses beyond 80 deg of
			// latitude (AA's own rule); the message still shows, as in AA.
			SetCruiseMode(vessel, courseHoldMode, "Heading hold mode selected");
		}

		public static void CruiseWaypoint(Vessel vessel)
		{
			Resolve();
			SetCruiseMode(vessel, waypointMode, "Waypoint tracking mode selected");
		}

		/// <summary>V/S and ALT keys: engage Cruise Flight's vertical control in that height mode, or disengage it if already in that mode.</summary>
		private static void CruiseHeightToggle(Vessel vessel, object mode, string engaged, string disengaged)
		{
			object cruise = Engaged(vessel, cruiseType);
			if (cruise == null || verticalControl == null || heightMode == null || mode == null)
				return;
			try
			{
				bool vertical = (bool)verticalControl.GetValue(cruise);
				object current = heightMode.GetValue(cruise);
				if (vertical && mode.Equals(current))
				{
					verticalControl.SetValue(cruise, false);
					Message(disengaged);
				}
				else
				{
					verticalControl.SetValue(cruise, true);
					heightMode.SetValue(cruise, mode);
					Message(engaged);
				}
			}
			catch (Exception e)
			{
				WarnInvoke("height toggle", e);
			}
		}

		public static void CruiseVsToggle(Vessel vessel)
		{
			Resolve();
			CruiseHeightToggle(vessel, hmVerticalSpeed, "Vertical speed control engaged", "Vertical speed control disengaged");
		}

		public static void CruiseAltToggle(Vessel vessel)
		{
			Resolve();
			CruiseHeightToggle(vessel, hmAltitude, "Altitude hold engaged", "Altitude hold disengaged");
		}

		public static void CruiseVerticalToggle(Vessel vessel)
		{
			Resolve();
			bool switchedOn;
			object cruise = Engaged(vessel, cruiseType, out switchedOn);
			if (cruise == null || verticalControl == null)
				return;
			try
			{
				// Just switched on by this press: the key means "vertical
				// motion on", not "flip whatever AA had saved".
				bool vertical = switchedOn || !(bool)verticalControl.GetValue(cruise);
				verticalControl.SetValue(cruise, vertical);
				Message(vertical ? "Vertical motion control enabled" : "Vertical motion control disabled");
			}
			catch (Exception e)
			{
				WarnInvoke("vertical_control", e);
			}
		}

		/// <summary>AA's altitude/vertical-speed key: Altitude -> last changing mode (V/S or
		/// FPA, prev_height_change_mode_by_hotkey), V/S or FPA -> Altitude.
		/// Without that private field: Altitude <-> V/S.</summary>
		public static void CruiseSetpointTypeToggle(Vessel vessel)
		{
			Resolve();
			object cruise = Engaged(vessel, cruiseType);
			if (cruise == null || heightMode == null || hmAltitude == null || hmVerticalSpeed == null)
				return;
			try
			{
				object current = heightMode.GetValue(cruise);
				object next;
				if (hmAltitude.Equals(current))
				{
					object prev = (prevHeightMode != null) ? prevHeightMode.GetValue(cruise) : null;
					next = (prev != null && (hmVerticalSpeed.Equals(prev) || (hmFlightPathAngle != null && hmFlightPathAngle.Equals(prev))))
						? prev : hmVerticalSpeed;
				}
				else
				{
					if (prevHeightMode != null)
						prevHeightMode.SetValue(cruise, current);
					next = hmAltitude;
				}
				heightMode.SetValue(cruise, next);
				if (hmAltitude.Equals(next))
					Message("Altitude control");
				else if (hmVerticalSpeed.Equals(next))
					Message("Vertical speed control");
				else
					Message("Flight path angle control");
			}
			catch (Exception e)
			{
				WarnInvoke("height_mode toggle", e);
			}
		}

		/// <summary>use_keys is a static AA preference: flipped as is, no controller involved, nothing switched on.</summary>
		public static void CruiseKeysModeToggle(Vessel vessel)
		{
			Resolve();
			if (!ready || useKeys == null)
				return;
			try
			{
				bool on = !(bool)useKeys.GetValue(null);
				useKeys.SetValue(null, on);
				Message(on ? "CF key input mode enabled" : "CF key input mode disabled");
			}
			catch (Exception e)
			{
				WarnInvoke("use_keys", e);
			}
		}

		private static bool ReadBug(object cruise, FieldInfo bugField, out object bug, out float value)
		{
			bug = null;
			value = 0f;
			if (bugField == null || delayedValue == null)
				return false;
			try
			{
				bug = bugField.GetValue(cruise);
				if (bug == null)
					return false;
				value = (float)delayedValue.GetValue(bug, null);
				return true;
			}
			catch (Exception e)
			{
				WarnInvoke(bugField.Name + " read", e);
				return false;
			}
		}

		private static void WriteBug(object bug, float value, string fieldName)
		{
			try
			{
				delayedValue.SetValue(bug, value, null);
			}
			catch (Exception e)
			{
				WarnInvoke(fieldName + " write", e);
			}
		}

		/// <summary>Bug encoders never switch anything on: the bug is preset with AA off or FBW flying, and used once Cruise Flight is.</summary>
		private static void CruiseBug(Vessel vessel, FieldInfo bugField, float delta, bool wrapCourse)
		{
			object cruise = Existing(vessel, cruiseType, "Cruise Flight");
			object bug;
			float value;
			if (cruise == null || !ReadBug(cruise, bugField, out bug, out value))
				return;
			value += delta;
			if (wrapCourse)
			{
				if (value > 360f)
					value -= 360f;
				if (value < 0f)
					value += 360f;
			}
			WriteBug(bug, value, bugField.Name);
		}

		public static void CruiseVsUp(Vessel vessel) { Resolve(); CruiseBug(vessel, desiredVertSetpoint, VsStep, false); }
		public static void CruiseVsDown(Vessel vessel) { Resolve(); CruiseBug(vessel, desiredVertSetpoint, -VsStep, false); }
		public static void CruiseAltUp(Vessel vessel) { Resolve(); CruiseBug(vessel, desiredAltitude, AltStep, false); }
		public static void CruiseAltDown(Vessel vessel) { Resolve(); CruiseBug(vessel, desiredAltitude, -AltStep, false); }
		public static void CruiseHdgUp(Vessel vessel) { Resolve(); CruiseBug(vessel, desiredCourse, HdgStep, true); }
		public static void CruiseHdgDown(Vessel vessel) { Resolve(); CruiseBug(vessel, desiredCourse, -HdgStep, true); }

		/// <summary>ALT bug = current altitude ASL, then altitude hold engaged (never
		/// disengaged: "sync" always means "hold this"). Plain encoders only move
		/// the bug.</summary>
		public static void CruiseAltSync(Vessel vessel)
		{
			Resolve();
			object cruise = Engaged(vessel, cruiseType);
			object bug;
			float value;
			if (cruise == null || !ReadBug(cruise, desiredAltitude, out bug, out value))
				return;
			WriteBug(bug, (float)vessel.altitude, "desired_altitude");
			if (verticalControl != null && heightMode != null && hmAltitude != null)
			{
				try
				{
					verticalControl.SetValue(cruise, true);
					heightMode.SetValue(cruise, hmAltitude);
				}
				catch (Exception e)
				{
					WarnInvoke("ALT sync engage", e);
				}
			}
			Message("Altitude hold engaged at current altitude");
		}

		/// <summary>HDG bug = current compass heading of the active vessel, then heading hold selected (same as the HDG mode key).</summary>
		public static void CruiseHdgSync(Vessel vessel)
		{
			Resolve();
			object cruise = Engaged(vessel, cruiseType);
			object bug;
			float value;
			if (cruise == null || !ReadBug(cruise, desiredCourse, out bug, out value))
				return;
			float heading = (float)FlightGlobals.ship_heading;
			if (heading < 0f)
				heading += 360f;
			if (heading >= 360f)
				heading -= 360f;
			WriteBug(bug, heading, "desired_course");
			if (courseHoldMode != null)
			{
				try
				{
					courseHoldMode.SetValue(cruise, true, null);
				}
				catch (Exception e)
				{
					WarnInvoke("HDG sync engage", e);
				}
			}
			Message("Heading hold engaged on current heading");
		}

		// ---- slot actions: Standard Fly-By-Wire ----

		private static void FbwToggle(Vessel vessel, PropertyInfo prop)
		{
			bool switchedOn;
			object fbw = Engaged(vessel, fbwType, out switchedOn);
			if (fbw == null || prop == null)
				return;
			try
			{
				// The setters post AA's own "enabled/disabled" message. A
				// press that switched FBW on forces the flag on rather than
				// flipping the saved value.
				bool on = switchedOn || !(bool)prop.GetValue(fbw, null);
				prop.SetValue(fbw, on, null);
			}
			catch (Exception e)
			{
				WarnInvoke(prop.Name, e);
				return;
			}
			RefreshMainMenu();
		}

		public static void FbwModeration(Vessel vessel) { Resolve(); FbwToggle(vessel, fbwModeration); }
		public static void FbwRocketMode(Vessel vessel) { Resolve(); FbwToggle(vessel, fbwRocketMode); }
		public static void FbwCoordTurn(Vessel vessel) { Resolve(); FbwToggle(vessel, fbwCoordTurn); }

		// ---- slot actions: other modules ----

		/// <summary>Speed control flag of the thrust controller; only has an effect while a controller that uses it is active (AA's own rule).</summary>
		public static void SpeedControlToggle(Vessel vessel)
		{
			Resolve();
			object ptc = Existing(vessel, ptcType, "Prograde thrust controller");
			if (ptc == null || ptcSpeedControl == null)
				return;
			try
			{
				bool on = !(bool)ptcSpeedControl.GetValue(ptc);
				ptcSpeedControl.SetValue(ptc, on);
				Message(on ? "Speed control enabled" : "Speed control disabled");
			}
			catch (Exception e)
			{
				WarnInvoke("spd_control_enabled", e);
			}
		}

		/// <summary>SPD bug encoders: move the speed setpoint of the vessel's prograde thrust
		/// controller (one per vessel, shared by Cruise, FBW, Mouse Director and AoA hold) by one
		/// step in the unit chosen in AA's window, Mach by step * 0.01; never below 0. Like the
		/// Cruise bugs they never switch anything on and work with speed control off (preset).
		/// Both copies are written, as AA's throttle-key path does: the struct the controller
		/// tracks and the window's text field, which overrides the struct while the window is open.</summary>
		private static void SpeedBug(Vessel vessel, float direction)
		{
			object ptc = Existing(vessel, ptcType, "Prograde thrust controller");
			if (ptc == null || ptcSetpoint == null || ptcSetpointField == null || spValue == null || spType == null || delayedValue == null)
				return;
			try
			{
				object setpoint = ptcSetpoint.GetValue(ptc);   // boxed copy of the struct
				object unit = spType.GetValue(setpoint);
				float step = SpdStep;
				if (stMach != null && stMach.Equals(unit))
					step *= MachStepScale;
				float value = (float)spValue.GetValue(setpoint) + direction * step;
				if (value < 0f)
					value = 0f;
				spValue.SetValue(setpoint, value);             // mutates the box, type and vessel kept
				ptcSetpoint.SetValue(ptc, setpoint);
				object field = ptcSetpointField.GetValue(ptc);
				if (field != null)
					delayedValue.SetValue(field, value, null);
			}
			catch (Exception e)
			{
				WarnInvoke("setpoint", e);
			}
		}

		public static void SpeedBugUp(Vessel vessel) { Resolve(); SpeedBug(vessel, 1f); }
		public static void SpeedBugDown(Vessel vessel) { Resolve(); SpeedBug(vessel, -1f); }

		public static void ThrustBalancingToggle(Vessel vessel)
		{
			Resolve();
			object fm = Existing(vessel, flightModelType, "Flight model");
			if (fm == null || fmBalanceEngines == null)
				return;
			try
			{
				bool on = !(bool)fmBalanceEngines.GetValue(fm);
				fmBalanceEngines.SetValue(fm, on);
				Message(on ? "Thrust balancing enabled" : "Thrust balancing disabled");
			}
			catch (Exception e)
			{
				WarnInvoke("balance_engines", e);
			}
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
