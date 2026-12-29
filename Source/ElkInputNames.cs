// Player-chosen names of keys and key combinations ("LeftShift+F7" ->
// "Lasers"), kept in the INPUT_NAMES node of ELK.cfg under the key form
// shared with KRILL: one element per key, modifiers first (ordinal string
// order), primary last; a key is its KeyCode name, a button of a joystick
// known by name is "B<n>@<device name>" (n 0-based, as in JoystickKButtonN).

using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;
using UnityEngine;

namespace ELK
{
	public static class ElkInputNames
	{
		public const string NodeName = "INPUT_NAMES";
		public const int MaxNameLength = 20;

		/// <summary>Separator of the elements of a key in memory (and in the exchange with KRILL); never written to a cfg, where each element is its own "key =" value.</summary>
		public const char Separator = '\n';

		public class Entry
		{
			public string[] elements;
			public string name;
			public long date;
		}

		// Keyed by the elements joined with Separator. Entries with an empty
		// name are kept: a removal is a dated change like any other.
		private static readonly Dictionary<string, Entry> entries = new Dictionary<string, Entry>();
		private static readonly List<string> order = new List<string>();

		/// <summary>Bumped on every change (load, set): windows drop their edit buffers when it moves.</summary>
		public static int Revision { get; private set; }

		// ---- INPUT_NAMES node ------------------------------------------

		public static void Load(ConfigNode elkNode)
		{
			entries.Clear();
			order.Clear();
			Revision++;
			ConfigNode node = (elkNode == null) ? null : elkNode.GetNode(NodeName);
			if (node == null)
				return;
			ConfigNode[] items = node.GetNodes("INPUT");
			int named = 0;
			for (int i = 0; i < items.Length; i++)
			{
				string[] elements = items[i].GetValues("key");
				string key = Canonical(elements);
				string name = items[i].GetValue("name");
				name = (name == null) ? "" : name.Trim();
				long date;
				if (key == null || !long.TryParse(items[i].GetValue("date"), NumberStyles.Integer, CultureInfo.InvariantCulture, out date) || date < 0)
				{
					Debug.LogWarning("[ELK] INPUT_NAMES: entry " + i + " ignored (one or more valid key values and a date are required)");
					continue;
				}
				if (name.Length > 0 && WhyInvalid(name) != null)
				{
					Debug.LogWarning("[ELK] INPUT_NAMES: entry " + i + " ignored: " + WhyInvalid(name));
					continue;
				}
				Put(key, name, date);
				if (name.Length > 0)
					named++;
			}
			if (named > 0)
				ElkLog.Info("[ELK] key names: " + named);
		}

		public static void Save(ConfigNode elkNode)
		{
			elkNode.RemoveNodes(NodeName);
			if (order.Count == 0)
				return;
			ConfigNode node = elkNode.AddNode(NodeName);
			for (int i = 0; i < order.Count; i++)
			{
				Entry e = entries[order[i]];
				ConfigNode item = node.AddNode("INPUT");
				for (int k = 0; k < e.elements.Length; k++)
				{
					item.AddValue("key", e.elements[k]);
				}
				item.AddValue("name", e.name);
				item.AddValue("date", e.date.ToString(CultureInfo.InvariantCulture));
			}
		}

		private static void Put(string key, string name, long date)
		{
			Entry e;
			if (!entries.TryGetValue(key, out e))
			{
				e = new Entry();
				e.elements = key.Split(Separator);
				entries[key] = e;
				order.Add(key);
			}
			e.name = name;
			e.date = date;
		}

		// ---- shared key form -------------------------------------------

		/// <summary>One element of the shared form for a logical code; null if it has none (a button of a joystick known only by number, or of "any joystick").</summary>
		public static string ElementOf(KeyCode logical)
		{
			if (logical == KeyCode.None)
				return null;
			if (ElkJoysticks.IsSpecificButton(logical))
			{
				ElkJoysticks.Device d = ElkJoysticks.ByIndex(ElkJoysticks.JoystickOf(logical));
				return d == null ? null : "B" + ElkJoysticks.ButtonOf(logical) + "@" + d.name;
			}
			if (ElkJoysticks.IsAnyButton(logical))
				return null;
			return logical.ToString();
		}

		/// <summary>Shared-form key of a whole bind; null if the bind is empty or one of its codes has no shared form.</summary>
		public static string KeyOf(ElkBind bind)
		{
			if (bind == null || bind.IsNone)
				return null;
			string[] elements = new string[bind.modifiers.Count + 1];
			for (int i = 0; i < bind.modifiers.Count; i++)
			{
				elements[i] = ElementOf(bind.modifiers[i]);
				if (elements[i] == null)
					return null;
			}
			elements[elements.Length - 1] = ElementOf(bind.primary);
			if (elements[elements.Length - 1] == null)
				return null;
			return Canonical(elements);
		}

		/// <summary>Key of one code alone (a single-element key); null if it has no shared form.</summary>
		public static string KeyOf(KeyCode logical)
		{
			return ElementOf(logical);
		}

		/// <summary>Elements in the shared order (modifiers sorted ordinally, primary last) joined with Separator; null if empty or an element is blank or holds the separator.</summary>
		public static string Canonical(string[] elements)
		{
			if (elements == null || elements.Length == 0)
				return null;
			for (int i = 0; i < elements.Length; i++)
			{
				if (string.IsNullOrEmpty(elements[i]) || elements[i].Trim().Length == 0 || elements[i].IndexOf(Separator) >= 0)
					return null;
			}
			string[] mods = new string[elements.Length - 1];
			Array.Copy(elements, mods, mods.Length);
			Array.Sort(mods, StringComparer.Ordinal);
			StringBuilder sb = new StringBuilder();
			for (int i = 0; i < mods.Length; i++)
			{
				sb.Append(mods[i]).Append(Separator);
			}
			sb.Append(elements[elements.Length - 1]);
			return sb.ToString();
		}

		// ---- names -----------------------------------------------------

		/// <summary>Null if name is acceptable (already trimmed): at most 20 characters, no braces, no "//", no control characters (all of which break a KSP cfg).</summary>
		public static string WhyInvalid(string name)
		{
			if (name.Length > MaxNameLength)
				return "a key name is at most " + MaxNameLength + " characters";
			if (name.IndexOf('{') >= 0 || name.IndexOf('}') >= 0 || name.Contains("//"))
				return "a key name cannot contain {, } or //";
			for (int i = 0; i < name.Length; i++)
			{
				if (char.IsControl(name[i]))
					return "a key name cannot contain control characters";
			}
			return null;
		}

		/// <summary>True while KRILL is installed: keys are named in KRILL, ELK's names change only by ElkKrillBridge.ImportNames (Set refuses, the Key names window stays shut).</summary>
		public static bool Frozen
		{
			get { return ElkKrillBridge.IsInstalled(); }
		}

		/// <summary>The player's name for a key, null if none (or removed). With KRILL installed: the copy of KRILL's names from the last import.</summary>
		public static string NameOf(string key)
		{
			Entry e;
			if (key == null || !entries.TryGetValue(key, out e) || e.name.Length == 0)
				return null;
			return e.name;
		}

		/// <summary>Names (or removes, with "") a key as the player's change of now and saves ELK.cfg. Returns null on success or nothing to change, else why nothing was written.</summary>
		public static string Set(string key, string name)
		{
			if (Frozen)
				return "key names come from KRILL while it is installed";
			if (key == null)
				return "this key cannot be named (joystick known by number only)";
			name = (name == null) ? "" : name.Trim();
			if (name.Length > 0)
			{
				string why = WhyInvalid(name);
				if (why != null)
					return why;
			}
			Entry e;
			bool exists = entries.TryGetValue(key, out e);
			if ((exists ? e.name : "") == name)
				return null;
			Put(key, name, DateTime.UtcNow.Ticks);
			Revision++;
			ElkConfig.SaveInputNames();
			ElkLog.Info("[ELK] key " + key.Replace(Separator, '+') + (name.Length == 0 ? " name removed" : " named '" + name + "'"));
			return null;
		}

		/// <summary>Every saved entry, removals included (empty name), in cfg order: for ElkShared.ExportNames. Read-only use.</summary>
		public static List<Entry> AllEntries()
		{
			List<Entry> list = new List<Entry>(order.Count);
			for (int i = 0; i < order.Count; i++)
			{
				list.Add(entries[order[i]]);
			}
			return list;
		}

		/// <summary>Import of one entry received from KRILL (key in shared form, elements joined with Separator): applied only if its date is strictly newer than the local one (missing = oldest), saved with the received date, "" removes. Does not save the file: the caller saves once (SaveInputNames). Returns true if applied.</summary>
		public static bool Apply(string key, string name, long date)
		{
			string canonical = (key == null) ? null : Canonical(key.Split(Separator));
			if (canonical == null || date < 0)
				return false;
			name = (name == null) ? "" : name.Trim();
			if (name.Length > 0 && WhyInvalid(name) != null)
			{
				Debug.LogWarning("[ELK] name from KRILL for " + canonical.Replace(Separator, '+') + " ignored: " + WhyInvalid(name));
				return false;
			}
			Entry e;
			if (entries.TryGetValue(canonical, out e) && date <= e.date)
				return false;
			Put(canonical, name, date);
			Revision++;
			return true;
		}

		// ---- display ---------------------------------------------------

		/// <summary>Window text of a bind: the combination's own name if it has one, otherwise each key's own name or its usual text, joined with '+'.</summary>
		public static string DisplayName(ElkBind bind)
		{
			if (bind == null || bind.IsNone)
				return "-";
			string own = NameOf(KeyOf(bind));
			if (own != null)
				return own;
			StringBuilder sb = new StringBuilder();
			for (int i = 0; i < bind.modifiers.Count; i++)
			{
				sb.Append(CodeName(bind.modifiers[i])).Append('+');
			}
			sb.Append(CodeName(bind.primary));
			return sb.ToString();
		}

		private static string CodeName(KeyCode logical)
		{
			string own = NameOf(KeyOf(logical));
			return own != null ? own : ElkJoysticks.Describe(logical);
		}

		/// <summary>Name with the real key in brackets, "Lasers (VKBsim.B10)", or just the real key when nothing is named: for conflict warnings and reports.</summary>
		public static string DisplayWithKey(ElkBind bind)
		{
			string raw = (bind == null) ? "-" : bind.Describe();
			string shown = DisplayName(bind);
			return shown == raw ? raw : shown + " (" + raw + ")";
		}
	}
}
