// Minimal IMGUI window: one tab per installed group, one row per slot.
// Strings are plain ASCII (the default IMGUI font lacks many glyphs).

using System;
using System.Collections.Generic;
using UnityEngine;

namespace ELK
{
	public class ElkWindow : MonoBehaviour
	{
		public static Action OnClosed;

		private static ElkWindow instance;

		// GUILayout.Window takes the rect's height as a minimum: it grows to
		// fit the contents (no ScrollView) and never shrinks. Every tab thus
		// gets the height of the tallest one seen; the measuring pass below
		// shows each tab once, off screen, before the window appears.
		private Rect windowRect = new Rect(200, 100, 660, 100);

		// Measuring pass at open: each installed tab is drawn for a few
		// frames off screen (the rect GUILayout.Window returns lags the
		// drawn layout), then the first tab and the real position return.
		private const float OffScreenX = -10000f;
		private const int FramesPerTab = 3;
		private List<string> measureTabs;
		private int measureFrames;
		private float shownX;
		private string activeGroupId = ElkGroups.Global;
		private string capturingSlotId;
		private string lastCaptureSlotId;
		private readonly List<string> lastConflicts = new List<string>();

		private const float LabelWidth = 170f;
		private const float SetButtonWidth = 72f;
		private const float MapButtonWidth = 46f;
		private const float BindWidth = 170f;

		public static void Open()
		{
			if (instance != null)
				return;
			GameObject go = new GameObject("ElkWindow");
			instance = go.AddComponent<ElkWindow>();
			instance.StartMeasuring();
		}

		private void StartMeasuring()
		{
			measureTabs = new List<string>();
			for (int i = 0; i < ElkGroups.All.Count; i++)
			{
				if (ElkGroups.All[i].IsInstalled)
					measureTabs.Add(ElkGroups.All[i].id);
			}
			measureFrames = 0;
			shownX = windowRect.x;
			windowRect.x = OffScreenX;
			activeGroupId = measureTabs[0];
		}

		public void Update()
		{
			if (measureTabs == null)
				return;
			measureFrames++;
			int tab = measureFrames / FramesPerTab;
			if (tab < measureTabs.Count)
			{
				activeGroupId = measureTabs[tab];
				return;
			}
			activeGroupId = measureTabs[0];
			windowRect.x = shownX;
			measureTabs = null;
		}

		public static void Close()
		{
			if (instance == null)
				return;
			Destroy(instance.gameObject);
		}

		public void OnDestroy()
		{
			if (instance == this)
			{
				instance = null;
			}
			ElkCapture.ForceCancel();
			if (OnClosed != null)
			{
				OnClosed();
			}
		}

		public void OnGUI()
		{
			windowRect = GUILayout.Window(GetInstanceID(), windowRect, DrawWindow, "ELK - Extended Logic Keys");
		}

		private void DrawWindow(int id)
		{
			// Width pinned to what a row needs (170+72+46+170+85+65 plus IMGUI
			// spacing), so it never changes with the text above the rows.
			GUILayout.BeginVertical(GUILayout.Width(635));

			DrawTabs();
			// The ELK tab holds only the two set-switching hotkeys: no
			// per-tab hotkeys switch there (that is what "enabled" in
			// ELK.cfg is for) and nothing to assign to a set.
			if (activeGroupId != ElkGroups.Global)
			{
				DrawGroupHotkeysToggle();
			}

			if (!AnyBoundIn(activeGroupId))
			{
				GUILayout.Label("No hotkeys configured yet. Click Capture or install a preset.");
			}

			if (ElkCapture.IsCapturing)
			{
				GUILayout.Label("Capturing: press a key or combo to bind it - Delete clears it, Esc cancels.");
			}

			if (activeGroupId == ElkGroups.Global)
			{
				DrawSetsOptions();
				DrawDevices();
			}
			else if (activeGroupId == ElkGroups.Squad)
			{
				DrawSasAutoEngageToggle();
			}
			else if (activeGroupId == ElkGroups.Maneuver)
			{
				DrawManeuverOptions();
			}
			else if (activeGroupId == ElkGroups.AtmosphereAutopilot)
			{
				DrawAaOptions();
			}
			else if (activeGroupId == ElkGroups.MechJeb2)
			{
				DrawMjOptions();
			}

			DrawSetAllRows();
			DrawMapAllRows();

			string lastSection = null;
			for (int i = 0; i < ElkSlots.All.Count; i++)
			{
				// A slot gated on an add-on of the tab's mod (APR on the AA
				// tab) is hidden while that add-on is absent; its binding
				// stays in the cfg.
				ElkSlot slot = ElkSlots.All[i];
				if (slot.group == activeGroupId && slot.IsAvailable)
				{
					if (slot.section != null && slot.section != lastSection)
					{
						GUILayout.Space(4);
						GUILayout.Label("--- " + slot.section + " ---");
					}
					lastSection = slot.section;
					DrawSlotRow(slot);
				}
			}

			GUILayout.EndVertical();

			if (GUILayout.Button("Close"))
			{
				Close();
			}

			GUI.DragWindow();
		}

		/// <summary>One toggle button per installed group; absent mods are listed in one
		/// line. Blocked during a capture.</summary>
		private void DrawTabs()
		{
			List<ElkGroup> shown = new List<ElkGroup>();
			List<string> missing = new List<string>();
			for (int i = 0; i < ElkGroups.All.Count; i++)
			{
				ElkGroup group = ElkGroups.All[i];
				if (group.IsInstalled)
					shown.Add(group);
				else
					missing.Add(group.tabLabel);
			}

			GUI.enabled = !ElkCapture.IsCapturing;
			GUILayout.BeginHorizontal();
			for (int i = 0; i < shown.Count; i++)
			{
				bool active = activeGroupId == shown[i].id;
				if (GUILayout.Toggle(active, shown[i].tabLabel, GUI.skin.button) && !active)
				{
					activeGroupId = shown[i].id;
				}
			}
			GUILayout.EndHorizontal();
			GUI.enabled = true;

			if (missing.Count > 0)
			{
				GUILayout.Label("Not installed: " + string.Join(", ", missing.ToArray()));
			}
			GUILayout.Space(4);
		}

		/// <summary>Per-tab master switch ("hotkeys" in the tab's cfg): off hibernates the
		/// tab's slots and any interaction with that mod; bindings stay on disk.
		/// Committed on click.</summary>
		private void DrawGroupHotkeysToggle()
		{
			bool enabled = ElkConfig.GroupHotkeysEnabled(activeGroupId);
			GUI.enabled = !ElkCapture.IsCapturing;
			bool wanted = GUILayout.Toggle(enabled, " Hotkeys of this tab enabled");
			GUI.enabled = true;
			if (wanted != enabled)
			{
				ElkConfig.SetGroupHotkeys(activeGroupId, wanted);
			}
			if (!wanted)
			{
				GUILayout.Label("Off: the bindings below are kept but do nothing.");
			}
			GUILayout.Space(6);
		}

		// ELK tab: key sets. The list is committed as typed (blanks and
		// duplicates ignored on read); the default set steps like SET_NEXT/PREV.
		private string setsText;

		private void DrawSetsOptions()
		{
			GUI.enabled = !ElkCapture.IsCapturing;

			// Master switch: the "enabled" value of ELK.cfg. Off, ElkAddon
			// fires nothing at all, in every tab and set.
			bool enabledNow = ElkConfig.Enabled;
			bool enabledWanted = GUILayout.Toggle(enabledNow, " Mod enabled (every hotkey of every tab)");
			if (enabledWanted != enabledNow)
			{
				ElkConfig.SetEnabled(enabledWanted);
			}
			if (!enabledWanted)
			{
				GUILayout.Label("Off: no hotkey fires until this is switched back on.");
			}

			// "log" of ELK.cfg: per-press and result lines in KSP.log.
			// Warnings and the per-scene summary are written anyway.
			bool logNow = ElkLog.Enabled;
			bool logWanted = GUILayout.Toggle(logNow, " Write key presses and results to KSP.log (warnings always)");
			if (logWanted != logNow)
			{
				ElkConfig.SetBool(ElkGroups.Global, ElkLog.OptLog, logWanted);
			}
			GUILayout.Space(6);

			if (setsText == null)
			{
				string raw = ElkConfig.GetOption(ElkGroups.Global, ElkSets.OptSets);
				setsText = (raw == null) ? "" : raw;
			}
			GUILayout.BeginHorizontal();
			GUILayout.Label("Key sets (comma-separated, empty = off)", GUILayout.Width(250));
			string edited = GUILayout.TextField(setsText, 120);
			GUILayout.EndHorizontal();
			if (edited != setsText)
			{
				setsText = edited;
				ElkConfig.SetOption(ElkGroups.Global, ElkSets.OptSets, edited);
			}

			if (ElkSets.Enabled)
			{
				bool perVessel = ElkSets.PerVessel;
				bool wanted = GUILayout.Toggle(perVessel, " Remember the active set per vessel (saved with the game)");
				if (wanted != perVessel)
				{
					ElkConfig.SetBool(ElkGroups.Global, ElkSets.OptPerVessel, wanted);
				}

				GUILayout.BeginHorizontal();
				GUILayout.Label((perVessel ? "Default set for new vessels: " : "Active set: ") + ElkSets.GlobalActive, GUILayout.Width(300));
				if (GUILayout.Button("<", GUILayout.Width(30)))
				{
					ElkSets.Step(null, -1);
				}
				if (GUILayout.Button(">", GUILayout.Width(30)))
				{
					ElkSets.Step(null, 1);
				}
				GUILayout.EndHorizontal();

				List<string> setNames = ElkSets.Names;
				for (int i = 0; i < setNames.Count; i++)
				{
					bool off = ElkSets.DisengageOnExit(setNames[i]);
					bool wantOff = GUILayout.Toggle(off, " Leaving set '" + setNames[i] + "' switches off what its keys control");
					if (wantOff != off)
					{
						ElkSets.SetDisengageOnExit(setNames[i], wantOff);
					}
				}
				GUILayout.Label("A slot marked 'always' works in every set; the others only in their own set.");
			}
			GUI.enabled = true;
			GUILayout.Space(6);
		}

		// ELK tab: joysticks known by name (DEVICES node): editable label,
		// full name, current position, Forget.
		private readonly Dictionary<int, string> deviceLabelText = new Dictionary<int, string>();

		private void DrawDevices()
		{
			List<ElkJoysticks.Device> devices = ElkJoysticks.Devices;
			if (devices.Count == 0)
				return;
			GUI.enabled = !ElkCapture.IsCapturing;
			GUILayout.Label("Joysticks known by name (a captured joystick button follows its device, not its number):");
			int forget = 0;
			for (int i = 0; i < devices.Count; i++)
			{
				ElkJoysticks.Device d = devices[i];
				string text;
				if (!deviceLabelText.TryGetValue(d.index, out text))
				{
					text = d.label;
					deviceLabelText[d.index] = text;
				}
				GUILayout.BeginHorizontal();
				string edited = GUILayout.TextField(text, ElkJoysticks.MaxLabelLength, GUILayout.Width(85));
				if (edited != text)
				{
					deviceLabelText[d.index] = edited;
					ElkJoysticks.SetLabel(d.index, edited);
				}
				GUILayout.Label("Joystick" + d.index + " = " + d.name, GUILayout.Width(330));
				GUILayout.Label(ElkJoysticks.Status(d), GUILayout.Width(100));
				if (GUILayout.Button("Forget", GUILayout.Width(60)))
				{
					forget = d.index;
				}
				GUILayout.EndHorizontal();
			}
			if (forget != 0)
			{
				deviceLabelText.Remove(forget);
				ElkJoysticks.Forget(forget);
			}
			GUI.enabled = true;
			GUILayout.Space(6);
		}

		/// <summary>Bulk assignment of every slot of the tab to one set (or to 'always'); shown only while sets are in use.</summary>
		private void DrawSetAllRows()
		{
			if (!ElkSets.Enabled || activeGroupId == ElkGroups.Global)
				return;
			GUI.enabled = !ElkCapture.IsCapturing;
			GUILayout.BeginHorizontal();
			GUILayout.Label("Set all rows to:", GUILayout.Width(110));
			List<string> choices = SetChoices();
			for (int i = 0; i < choices.Count; i++)
			{
				if (GUILayout.Button(ElkSets.DisplayName(choices[i]), GUILayout.Width(SetButtonWidth)))
				{
					for (int s = 0; s < ElkSlots.All.Count; s++)
					{
						if (ElkSlots.All[s].group == activeGroupId)
							ElkConfig.SetSlotSet(ElkSlots.All[s].id, choices[i]);
					}
				}
			}
			GUILayout.FlexibleSpace();
			GUILayout.EndHorizontal();
			GUI.enabled = true;
			GUILayout.Space(4);
		}

		/// <summary>Bulk switch of the map view flag for every slot of the tab. Not in the ELK tab: set switching always works in map view.</summary>
		private void DrawMapAllRows()
		{
			if (activeGroupId == ElkGroups.Global)
				return;
			GUI.enabled = !ElkCapture.IsCapturing;
			GUILayout.BeginHorizontal();
			GUILayout.Label("Map view, all rows:", GUILayout.Width(130));
			bool on = GUILayout.Button("On", GUILayout.Width(MapButtonWidth));
			bool off = GUILayout.Button("Off", GUILayout.Width(MapButtonWidth));
			GUILayout.Label("(Map = the key also works in map view)");
			GUILayout.FlexibleSpace();
			GUILayout.EndHorizontal();
			GUI.enabled = true;
			if (on || off)
			{
				for (int s = 0; s < ElkSlots.All.Count; s++)
				{
					if (ElkSlots.All[s].group == activeGroupId)
						ElkConfig.SetSlotMap(ElkSlots.All[s].id, on);
				}
			}
			GUILayout.Space(4);
		}

		private static List<string> SetChoices()
		{
			List<string> choices = new List<string>();
			choices.Add("");
			choices.AddRange(ElkSets.Names);
			return choices;
		}

		private static bool AnyBoundIn(string groupId)
		{
			for (int i = 0; i < ElkSlots.All.Count; i++)
			{
				ElkSlot slot = ElkSlots.All[i];
				if (slot.group != groupId)
					continue;
				ElkBind bind;
				if (ElkConfig.Binds.TryGetValue(slot.id, out bind) && bind != null && !bind.IsNone)
					return true;
			}
			return false;
		}

		/// <summary>The Squad tab's options: SAS auto-engage, navball, gear and lights resync.
		/// Committed on click, like a capture.</summary>
		/// <summary>Maneuver tab: where NODE_ADD puts a new node (node_add_at), one button
		/// cycling the three values; committed on click.</summary>
		private string addSecondsText;

		private void DrawManeuverOptions()
		{
			string current = ElkNodes.AddAt;
			GUILayout.BeginHorizontal();
			GUILayout.Label("New node at:", GUILayout.Width(LabelWidth));
			GUI.enabled = !ElkCapture.IsCapturing;
			string label = current == ElkNodes.AddAtApoapsis ? "Apoapsis"
				: current == ElkNodes.AddAtPeriapsis ? "Periapsis"
				: current == ElkNodes.AddAtTime ? "In time below" : "Next apsis";
			if (GUILayout.Button(label, GUILayout.Width(BindWidth)))
			{
				int next = (Array.IndexOf(ElkNodes.AddAtValues, current) + 1) % ElkNodes.AddAtValues.Length;
				ElkConfig.SetOption(ElkGroups.Maneuver, ElkNodes.OptAddAt, ElkNodes.AddAtValues[next]);
			}
			// node_add_seconds: saved as soon as the text is a valid number >= 1,
			// like the AA step fields.
			GUILayout.Space(10);
			GUILayout.Label("Time:", GUILayout.Width(38));
			if (addSecondsText == null)
				addSecondsText = ElkNodes.AddSeconds.ToString("0.##", System.Globalization.CultureInfo.InvariantCulture);
			string typed = GUILayout.TextField(addSecondsText, 8, GUILayout.Width(60));
			if (typed != addSecondsText)
			{
				addSecondsText = typed;
				float value;
				if (float.TryParse(typed, System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out value) && value >= 1f)
					ElkConfig.SetFloat(ElkGroups.Maneuver, ElkNodes.OptAddSeconds, value);
			}
			GUILayout.Label("s");
			GUI.enabled = true;
			GUILayout.FlexibleSpace();
			GUILayout.EndHorizontal();
			GUILayout.Label("No apsis ahead: the time above; never within 10 s of SOI change, atmosphere or impact.");
			GUILayout.Label("Keys work in map view, on the node open in the editor; step = its precision slider.");
			GUILayout.Space(6);
		}

		private void DrawSasAutoEngageToggle()
		{
			GUI.enabled = !ElkCapture.IsCapturing;
			// Leading space: IMGUI draws the toggle's label flush against
			// its checkbox otherwise.
			bool wanted = GUILayout.Toggle(ElkConfig.SasAutoEngage,
				" Vector key also switch SAS on");
			GUI.enabled = true;
			if (wanted != ElkConfig.SasAutoEngage)
			{
				ElkConfig.SetSasAutoEngage(wanted);
			}

			GUI.enabled = !ElkCapture.IsCapturing;
			bool wantedNavball = GUILayout.Toggle(ElkConfig.SasNavball,
				" Vector key also shows the navball if hidden");
			GUI.enabled = true;
			if (wantedNavball != ElkConfig.SasNavball)
			{
				ElkConfig.SetSasNavball(wantedNavball);
			}

			GUI.enabled = !ElkCapture.IsCapturing;
			bool wantedResync = GUILayout.Toggle(ElkConfig.GearResync,
				" Gear key resends the command if GEAR already shows it");
			GUI.enabled = true;
			if (wantedResync != ElkConfig.GearResync)
			{
				ElkConfig.SetGearResync(wantedResync);
			}

			GUI.enabled = !ElkCapture.IsCapturing;
			bool wantedLightsResync = GUILayout.Toggle(ElkConfig.LightsResync,
				" Lights key resends the command if LIGHTS already shows it");
			GUI.enabled = true;
			if (wantedLightsResync != ElkConfig.LightsResync)
			{
				ElkConfig.SetLightsResync(wantedLightsResync);
			}
			GUILayout.Space(6);
		}

		// AtmosphereAutopilot tab: checkboxes, step fields (committed once the
		// text parses to a new value) and Import / Export / Restore with the
		// last report underneath.
		private readonly Dictionary<string, string> aaStepText = new Dictionary<string, string>();
		private readonly List<string> aaReport = new List<string>();
		private string aaReportGroupId;

		private void DrawAaOptions()
		{
			GUI.enabled = !ElkCapture.IsCapturing;

			DrawBoolOption(ElkGroups.AtmosphereAutopilot, ElkAaBridge.OptAutoEngage, true,
				" Cruise, FBW and GND keys also switch the autopilot on");
			DrawBoolOption(ElkGroups.AtmosphereAutopilot, ElkAaBridge.OptAutoShow, false,
				" Also open the AA window when switching it on");

			GUILayout.BeginHorizontal();
			DrawStepField(ElkGroups.AtmosphereAutopilot, "V/S step", ElkAaBridge.OptVsStep, 1f);
			DrawStepField(ElkGroups.AtmosphereAutopilot, "ALT step", ElkAaBridge.OptAltStep, 50f);
			DrawStepField(ElkGroups.AtmosphereAutopilot, "HDG step", ElkAaBridge.OptHdgStep, 1f);
			DrawStepField(ElkGroups.AtmosphereAutopilot, "SPD step", ElkAaBridge.OptSpdStep, 5f);
			GUILayout.FlexibleSpace();
			GUILayout.EndHorizontal();

			bool hotkeysOn = ElkConfig.GroupHotkeysEnabled(ElkGroups.AtmosphereAutopilot);
			GUI.enabled = !ElkCapture.IsCapturing && hotkeysOn;
			GUILayout.BeginHorizontal();
			if (GUILayout.Button("Import from AA", GUILayout.Width(130)))
			{
				SetAaReport(ElkAaKeys.Import());
			}
			if (GUILayout.Button("Export to AA", GUILayout.Width(130)))
			{
				SetAaReport(ElkAaKeys.Export());
			}
			if (GUILayout.Button(ElkAaKeys.BackupExists ? "Restore AA keys" : "Reset AA keys", GUILayout.Width(130)))
			{
				SetAaReport(ElkAaKeys.Restore());
			}
			GUILayout.EndHorizontal();
			GUI.enabled = true;
			GUILayout.Label("Import moves AA's own keys into the slots below and clears them in AA; Export does the reverse.");

			if (aaReportGroupId == activeGroupId)
			{
				for (int i = 0; i < aaReport.Count; i++)
				{
					GUILayout.Label(aaReport[i]);
				}
			}
			GUILayout.Space(6);
		}

		private void SetAaReport(List<string> lines)
		{
			aaReport.Clear();
			aaReport.AddRange(lines);
			aaReportGroupId = activeGroupId;
		}

		private void DrawBoolOption(string groupId, string key, bool fallback, string label)
		{
			bool current = ElkConfig.GetBool(groupId, key, fallback);
			bool wanted = GUILayout.Toggle(current, label);
			if (wanted != current)
			{
				ElkConfig.SetBool(groupId, key, wanted);
			}
		}

		private void DrawStepField(string groupId, string label, string key, float fallback)
		{
			float current = ElkConfig.GetFloat(groupId, key, fallback);
			string text;
			if (!aaStepText.TryGetValue(key, out text))
			{
				text = current.ToString("G", System.Globalization.CultureInfo.InvariantCulture);
				aaStepText[key] = text;
			}
			GUILayout.Label(label, GUILayout.Width(65));
			string edited = GUILayout.TextField(text, 8, GUILayout.Width(55));
			if (edited != text)
			{
				aaStepText[key] = edited;
				float parsed;
				if (float.TryParse(edited, System.Globalization.NumberStyles.Float,
					System.Globalization.CultureInfo.InvariantCulture, out parsed) && parsed != current)
				{
					ElkConfig.SetFloat(groupId, key, parsed);
				}
			}
			GUILayout.Space(8);
		}

		// MechJeb2 tab: two checkboxes, the Translatron speed step, and Copy
		// from/to SAS (stock SAS slots <-> SmartASS slots, same meaning; the
		// source is never cleared - with key sets both copies coexist).
		private readonly List<string> mjReport = new List<string>();

		private void DrawMjOptions()
		{
			GUI.enabled = !ElkCapture.IsCapturing;

			DrawBoolOption(ElkGroups.MechJeb2, ElkMjBridge.OptAutoEngage, true,
				" Translatron speed and Kill H/S keys also switch it on (Keep vertical)");
			DrawBoolOption(ElkGroups.MechJeb2, ElkMjBridge.OptAutoShow, false,
				" Also open the MechJeb window of the module a key drives");
			DrawBoolOption(ElkGroups.MechJeb2, ElkMjBridge.OptNavball, false,
				" SmartASS key also shows the navball if hidden");

			GUILayout.BeginHorizontal();
			DrawStepField(ElkGroups.MechJeb2, "Speed step", ElkMjBridge.OptTransStep, 1f);
			GUILayout.Label("m/s (Translatron: Speed +/-step)");
			GUILayout.FlexibleSpace();
			GUILayout.EndHorizontal();

			bool hotkeysOn = ElkConfig.GroupHotkeysEnabled(ElkGroups.MechJeb2);
			GUI.enabled = !ElkCapture.IsCapturing && hotkeysOn;
			GUILayout.BeginHorizontal();
			if (GUILayout.Button("Copy from SAS", GUILayout.Width(130)))
			{
				mjReport.Clear();
				mjReport.AddRange(ElkConfig.CopyBinds(ElkSlots.SasToSmartAss, false, "SAS", "SmartASS"));
			}
			if (GUILayout.Button("Copy to SAS", GUILayout.Width(130)))
			{
				mjReport.Clear();
				mjReport.AddRange(ElkConfig.CopyBinds(ElkSlots.SasToSmartAss, true, "SmartASS", "SAS"));
			}
			GUILayout.EndHorizontal();
			GUI.enabled = true;
			GUILayout.Label("Copies the 10 stock SAS keys onto the matching SmartASS slots (or back); the source keeps its keys.");
			for (int i = 0; i < mjReport.Count; i++)
			{
				GUILayout.Label(mjReport[i]);
			}
			GUILayout.Space(6);
		}

		private void DrawSlotRow(ElkSlot slot)
		{
			ElkBind bind;
			if (!ElkConfig.Binds.TryGetValue(slot.id, out bind) || bind == null)
			{
				bind = new ElkBind();
			}

			GUILayout.BeginHorizontal();
			GUILayout.Label(slot.displayName, GUILayout.Width(LabelWidth));

			if (ElkSets.Enabled)
			{
				DrawSetButton(slot);
			}
			DrawMapButton(slot);

			bool isCapturingThisRow = capturingSlotId == slot.id && ElkCapture.IsCapturing;
			string bindLabel = isCapturingThisRow ? "Press a key..." : bind.Describe();
			GUILayout.Label(bindLabel, GUILayout.Width(BindWidth));

			GUI.enabled = !ElkCapture.IsCapturing;
			if (GUILayout.Button("Capture", GUILayout.Width(85)))
			{
				BeginCapture(slot.id);
			}
			if (GUILayout.Button("Clear", GUILayout.Width(65)))
			{
				CommitClear(slot.id);
			}
			GUI.enabled = true;

			GUILayout.EndHorizontal();

			if (lastCaptureSlotId == slot.id && lastConflicts.Count > 0)
			{
				for (int i = 0; i < lastConflicts.Count; i++)
				{
					GUILayout.Label("  [!] also bound to: " + lastConflicts[i]);
				}
			}
		}

		/// <summary>One small button showing the slot's set; a click cycles always -> set 1 -> set 2 ... The set-switching slots themselves are always-on by nature and get a fixed label.</summary>
		private void DrawSetButton(ElkSlot slot)
		{
			if (slot.group == ElkGroups.Global)
			{
				GUILayout.Label("always", GUILayout.Width(SetButtonWidth));
				return;
			}
			string current = ElkSets.SetOf(slot.id);
			GUI.enabled = !ElkCapture.IsCapturing;
			if (GUILayout.Button(ElkSets.DisplayName(current), GUILayout.Width(SetButtonWidth)))
			{
				List<string> choices = SetChoices();
				int index = choices.IndexOf(current);
				string next = choices[(index + 1) % choices.Count];
				ElkConfig.SetSlotSet(slot.id, next);
			}
			GUI.enabled = true;
		}

		/// <summary>Button-styled toggle, pressed = the slot also fires in map view. The set-switching slots always do and get a fixed label.</summary>
		private void DrawMapButton(ElkSlot slot)
		{
			if (slot.group == ElkGroups.Global)
			{
				GUILayout.Label("in map", GUILayout.Width(MapButtonWidth));
				return;
			}
			bool current = ElkConfig.GetSlotMap(slot.id);
			GUI.enabled = !ElkCapture.IsCapturing;
			bool wanted = GUILayout.Toggle(current, "Map", GUI.skin.button, GUILayout.Width(MapButtonWidth));
			GUI.enabled = true;
			if (wanted != current)
			{
				ElkConfig.SetSlotMap(slot.id, wanted);
			}
		}

		private void BeginCapture(string slotId)
		{
			capturingSlotId = slotId;
			ElkCapture.Begin(
				delegate(ElkBind captured) { OnCaptured(slotId, captured); },
				delegate { OnCancelled(); },
				delegate { CommitClear(slotId); });
		}

		private void OnCaptured(string slotId, ElkBind bind)
		{
			capturingSlotId = null;
			lastCaptureSlotId = slotId;
			lastConflicts.Clear();
			lastConflicts.AddRange(ElkConflicts.Describe(bind, slotId, ElkConfig.Binds));
			ElkConfig.SetBind(slotId, bind);
		}

		private void OnCancelled()
		{
			capturingSlotId = null;
		}

		private void CommitClear(string slotId)
		{
			capturingSlotId = null;
			lastCaptureSlotId = null;
			lastConflicts.Clear();
			ElkConfig.SetBind(slotId, new ElkBind());
		}
	}
}
