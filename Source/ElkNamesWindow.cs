// "Key names" window, opened from the ELK tab: joysticks known by name
// (label, device, where it is now, Forget) and the player's names of the
// keys and combinations bound to ELK slots. Own height and ScrollView, so it
// never enters the main window's tab measuring. Text fields are committed on
// Enter or when they lose focus, never per character.

using System;
using System.Collections.Generic;
using UnityEngine;

namespace ELK
{
	public class ElkNamesWindow : MonoBehaviour
	{
		private static ElkNamesWindow instance;

		private Rect windowRect = new Rect(880, 100, 600, 0);
		private Vector2 scroll;
		private const float MaxScrollHeight = 420f;
		private const float RowHeight = 25f;

		private const float KeyWidth = 175f;
		private const float NameWidth = 160f;
		private const float UsedByWidth = 195f;
		private const float DeviceNameWidth = 300f;

		// Edit buffers by control name; a control without a buffer shows the
		// saved value. Dropped whenever the saved data changes underneath.
		private readonly Dictionary<string, string> buffers = new Dictionary<string, string>();
		private int seenDeviceRevision = -1;
		private int seenNameRevision = -1;
		private const string DevicePrefix = "elk-dev-";
		private const string KeyPrefix = "elk-key-";

		// Commit targets of the controls drawn this frame: control name ->
		// what saving that buffer means.
		private readonly Dictionary<string, Func<string, string>> committers = new Dictionary<string, Func<string, string>>();
		private string lastFocused = "";
		private string message;

		// Escape in a text field cancels the edit; UISpaceCenter would also
		// open the pause menu on its key-up unless KSC_UI is locked then,
		// hence a lock while a field is focused, released one frame after
		// Escape's key-up (same race as ElkCapture).
		private const string LockId = "ELK_names_edit";
		private bool lockHeld;
		private bool editing;
		private int releaseAfterFrame = -1;

		public static bool IsOpen
		{
			get { return instance != null; }
		}

		/// <summary>Does nothing while KRILL is installed: the names are frozen.</summary>
		public static void Open()
		{
			if (instance != null || ElkInputNames.Frozen)
				return;
			GameObject go = new GameObject("ElkNamesWindow");
			instance = go.AddComponent<ElkNamesWindow>();
		}

		public static void Close()
		{
			if (instance == null)
				return;
			Destroy(instance.gameObject);
		}

		public static void Toggle()
		{
			if (instance == null)
				Open();
			else
				Close();
		}

		public void OnDestroy()
		{
			if (instance == this)
				instance = null;
			CommitAll();
			if (lockHeld)
				InputLockManager.RemoveControlLock(LockId);
		}

		public void Update()
		{
			if (editing)
			{
				if (!lockHeld)
				{
					InputLockManager.SetControlLock(ControlTypes.KSC_UI, LockId);
					lockHeld = true;
				}
				releaseAfterFrame = -1;
				return;
			}
			if (!lockHeld)
				return;
			if (Input.GetKeyUp(KeyCode.Escape))
			{
				releaseAfterFrame = Time.frameCount;
				return;
			}
			if (Input.GetKey(KeyCode.Escape) || (releaseAfterFrame >= 0 && Time.frameCount <= releaseAfterFrame))
				return;
			InputLockManager.RemoveControlLock(LockId);
			lockHeld = false;
			releaseAfterFrame = -1;
		}

		public void OnGUI()
		{
			// Height 0 in the Layout event only: GUILayout.Window takes the
			// rect's height as a minimum, so the window fits its contents every
			// frame, while the other events (mouse, Repaint) keep the height
			// Layout computed instead of a zero-height rect.
			if (Event.current.type == EventType.Layout)
				windowRect.height = 0;
			windowRect = GUILayout.Window(GetInstanceID(), windowRect, DrawWindow, "ELK - Key names");
		}

		private void DrawWindow(int id)
		{
			if (seenDeviceRevision != ElkJoysticks.Revision || seenNameRevision != ElkInputNames.Revision)
			{
				seenDeviceRevision = ElkJoysticks.Revision;
				seenNameRevision = ElkInputNames.Revision;
				buffers.Clear();
			}
			HandleKeys();
			committers.Clear();

			List<ElkJoysticks.Device> devices = ElkJoysticks.Devices;
			List<KeyRow> rows = BuildRows();
			float wanted = (devices.Count + rows.Count + 4) * RowHeight + 40f;

			GUILayout.BeginVertical(GUILayout.Width(575));
			GUI.enabled = !ElkCapture.IsCapturing;
			// No horizontal scrollbar: the rows are sized to fit next to the
			// vertical one.
			scroll = GUILayout.BeginScrollView(scroll, false, false, GUIStyle.none, GUI.skin.verticalScrollbar, GUILayout.Height(Mathf.Min(wanted, MaxScrollHeight)));
			DrawDevices(devices);
			GUILayout.Space(8);
			DrawKeys(rows);
			GUILayout.EndScrollView();
			GUI.enabled = true;

			if (ElkCapture.IsCapturing)
			{
				GUILayout.Label("Locked while a key is being captured.");
			}
			if (!string.IsNullOrEmpty(message))
			{
				GUILayout.Label(message);
			}
			GUILayout.Label("Enter or leaving a field saves it, Esc cancels. An empty name removes it.");
			GUILayout.EndVertical();

			if (GUILayout.Button("Close"))
			{
				Close();
			}

			// A click inside the window that no control used (empty space)
			// leaves the field: IMGUI keeps keyboard focus there otherwise, and
			// TrackFocus would never see the field lose it. Not used here, so
			// DragWindow still gets it.
			if (Event.current.type == EventType.MouseDown && IsOurs(GUI.GetNameOfFocusedControl()))
			{
				GUIUtility.keyboardControl = 0;
			}

			TrackFocus();
			GUI.DragWindow();
		}

		// ---- field commit ----------------------------------------------

		/// <summary>Enter commits the focused field, Escape drops its buffer; both seen before the TextField can eat them.</summary>
		private void HandleKeys()
		{
			Event e = Event.current;
			if (e.type != EventType.KeyDown)
				return;
			string focused = GUI.GetNameOfFocusedControl();
			if (!IsOurs(focused))
				return;
			if (e.keyCode == KeyCode.Return || e.keyCode == KeyCode.KeypadEnter)
			{
				Commit(focused);
				GUIUtility.keyboardControl = 0;
				e.Use();
			}
			else if (e.keyCode == KeyCode.Escape)
			{
				buffers.Remove(focused);
				message = null;
				GUIUtility.keyboardControl = 0;
				e.Use();
			}
		}

		/// <summary>A field that loses focus with a pending buffer is committed.</summary>
		private void TrackFocus()
		{
			if (Event.current.type != EventType.Repaint)
				return;
			string focused = GUI.GetNameOfFocusedControl();
			if (focused != lastFocused && buffers.ContainsKey(lastFocused))
			{
				Commit(lastFocused);
			}
			lastFocused = focused;
			editing = IsOurs(focused);
		}

		private static bool IsOurs(string control)
		{
			return !string.IsNullOrEmpty(control) && (control.StartsWith(DevicePrefix, StringComparison.Ordinal) || control.StartsWith(KeyPrefix, StringComparison.Ordinal));
		}

		private void Commit(string control)
		{
			string text;
			Func<string, string> save;
			if (!buffers.TryGetValue(control, out text))
				return;
			buffers.Remove(control);
			if (!committers.TryGetValue(control, out save))
				return;
			string why = save(text);
			message = why == null ? null : "Not saved: " + why + ".";
		}

		private void CommitAll()
		{
			List<string> pending = new List<string>(buffers.Keys);
			for (int i = 0; i < pending.Count; i++)
			{
				Commit(pending[i]);
			}
		}

		/// <summary>One committed text field; placeholder: grey text shown while the field is empty and not focused.</summary>
		private void Field(string control, string saved, int maxLength, float width, string placeholder, Func<string, string> save)
		{
			committers[control] = save;
			string shown;
			if (!buffers.TryGetValue(control, out shown))
				shown = saved;
			GUI.SetNextControlName(control);
			string edited = GUILayout.TextField(shown, maxLength, GUILayout.Width(width));
			if (edited != shown)
			{
				buffers[control] = edited;
			}
			if (edited.Length == 0 && !string.IsNullOrEmpty(placeholder) && Event.current.type == EventType.Repaint
				&& GUI.GetNameOfFocusedControl() != control)
			{
				Color old = GUI.color;
				GUI.color = new Color(1f, 1f, 1f, 0.45f);
				GUI.Label(GUILayoutUtility.GetLastRect(), " " + placeholder);
				GUI.color = old;
			}
		}

		// ---- controllers -----------------------------------------------

		private void DrawDevices(List<ElkJoysticks.Device> devices)
		{
			GUILayout.Label("Controllers (a captured joystick button follows its device, not its number):");
			if (devices.Count == 0)
			{
				GUILayout.Label("  None yet: capture a joystick button to register its device.");
				return;
			}
			int forget = 0;
			for (int i = 0; i < devices.Count; i++)
			{
				ElkJoysticks.Device d = devices[i];
				int index = d.index;
				GUILayout.BeginHorizontal();
				Field(DevicePrefix + index, d.label, ElkJoysticks.MaxLabelLength, 85f, null,
					delegate(string text) { return ElkJoysticks.SetLabel(index, text.Trim(), DateTime.UtcNow.Ticks); });
				GUILayout.Label("Joystick" + d.index + " = " + d.name, GUILayout.Width(DeviceNameWidth));
				GUILayout.Label(ElkJoysticks.Status(d), GUILayout.Width(95));
				if (GUILayout.Button("Forget", GUILayout.Width(55)))
				{
					forget = d.index;
				}
				GUILayout.EndHorizontal();
			}
			if (forget != 0)
			{
				buffers.Remove(DevicePrefix + forget);
				ElkJoysticks.Forget(forget);
			}
		}

		// ---- keys ------------------------------------------------------

		private class KeyRow
		{
			public string key;          // shared form, null = cannot be named
			public string raw;          // real key text
			public ElkBind bind;        // the key itself, for the composed name
			public readonly List<string> usedBy = new List<string>();
			public readonly List<string> partOf = new List<string>();
		}

		/// <summary>One row per distinct key or combination bound to a slot of an installed tab, plus one per joystick button that only appears inside a combination.</summary>
		private static List<KeyRow> BuildRows()
		{
			List<KeyRow> rows = new List<KeyRow>();
			Dictionary<string, KeyRow> byId = new Dictionary<string, KeyRow>();
			List<ElkBind> combos = new List<ElkBind>();
			List<string> comboSlots = new List<string>();
			for (int i = 0; i < ElkSlots.All.Count; i++)
			{
				ElkSlot slot = ElkSlots.All[i];
				ElkGroup group = ElkGroups.Find(slot.group);
				ElkBind bind;
				if (group == null || !group.IsInstalled || !slot.IsAvailable
					|| !ElkConfig.Binds.TryGetValue(slot.id, out bind) || bind == null || bind.IsNone)
					continue;
				KeyRow row = RowFor(rows, byId, ElkInputNames.KeyOf(bind), bind.ToKeySpec(), bind);
				row.usedBy.Add(slot.id);
				if (bind.modifiers.Count > 0)
				{
					combos.Add(bind);
					comboSlots.Add(slot.id);
				}
			}
			for (int c = 0; c < combos.Count; c++)
			{
				ElkBind bind = combos[c];
				List<KeyCode> codes = new List<KeyCode>(bind.modifiers);
				codes.Add(bind.primary);
				for (int k = 0; k < codes.Count; k++)
				{
					if (!ElkJoysticks.IsAnyButton(codes[k]))
						continue;
					ElkBind alone = new ElkBind();
					alone.primary = codes[k];
					KeyRow row = RowFor(rows, byId, ElkInputNames.KeyOf(codes[k]), alone.ToKeySpec(), alone);
					if (!row.partOf.Contains(comboSlots[c]))
						row.partOf.Add(comboSlots[c]);
				}
			}
			return rows;
		}

		private static KeyRow RowFor(List<KeyRow> rows, Dictionary<string, KeyRow> byId, string key, string spec, ElkBind bind)
		{
			string id = key != null ? "k:" + key : "s:" + spec;
			KeyRow row;
			if (byId.TryGetValue(id, out row))
				return row;
			row = new KeyRow();
			row.key = key;
			row.raw = bind.Describe();
			row.bind = bind;
			byId[id] = row;
			rows.Add(row);
			return row;
		}

		private void DrawKeys(List<KeyRow> rows)
		{
			GUILayout.Label("Keys bound in ELK (a name replaces the key in the rows; up to " + ElkInputNames.MaxNameLength + " characters):");
			if (rows.Count == 0)
			{
				GUILayout.Label("  No key bound yet.");
				return;
			}
			for (int i = 0; i < rows.Count; i++)
			{
				KeyRow row = rows[i];
				GUILayout.BeginHorizontal();
				GUILayout.Label(row.raw, GUILayout.Width(KeyWidth));
				if (row.key == null)
				{
					GUILayout.Label("not renamable", GUILayout.Width(NameWidth));
				}
				else
				{
					string key = row.key;
					string saved = ElkInputNames.NameOf(key);
					Field(KeyPrefix + key.Replace(ElkInputNames.Separator, '+'), saved == null ? "" : saved, ElkInputNames.MaxNameLength, NameWidth,
						Composed(row), delegate(string text) { return ElkInputNames.Set(key, text); });
				}
				GUILayout.Label(UsedBy(row), GUILayout.Width(UsedByWidth));
				GUILayout.EndHorizontal();
			}
		}

		/// <summary>What the rows show for this key when it has no own name: composed from its parts' names, or the real key.</summary>
		private static string Composed(KeyRow row)
		{
			return ElkInputNames.DisplayName(row.bind);
		}

		private static string UsedBy(KeyRow row)
		{
			string text = string.Join(", ", row.usedBy.ToArray());
			if (row.partOf.Count > 0)
				text += (text.Length > 0 ? "; " : "") + "part of " + string.Join(", ", row.partOf.ToArray());
			return text;
		}
	}
}
