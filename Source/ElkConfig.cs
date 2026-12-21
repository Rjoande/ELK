// Static, scene-independent owner of the cfg files in PluginData (one per
// group), the slot->bind/set/map maps and the option store. Third-party cfgs
// are created empty on first detection and never deleted.

using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Reflection;
using System.Text;
using UnityEngine;

namespace ELK
{
	public static class ElkConfig
	{
		public const string Version = "1.3.1";

		private const string OptSasAutoEngage = "sas_autoengage";
		private const string OptSasNavball = "sas_navball";
		private const string OptGearResync = "gear_resync";
		private const string OptLightsResync = "lights_resync";

		// PluginData is a SIBLING of Plugins/, so the mod root is one level above
		// the assembly's directory.
		private static readonly string pluginDataDir = Path.Combine(
			Path.GetDirectoryName(Path.GetDirectoryName(Assembly.GetExecutingAssembly().Location)),
			"PluginData");

		public static bool Enabled { get; private set; }
		public static bool ToolbarEnabled { get; private set; }

		/// <summary>When true, an SAS mode hotkey switches SAS on if it is off, instead of no-opping (see ElkSlots.SasSlot). Lives in ELK_Squad.cfg; ELK.cfg's old value is the fallback for upgraded installs.</summary>
		public static bool SasAutoEngage
		{
			get { return GetBool(ElkGroups.Squad, OptSasAutoEngage, GetBool(ElkGroups.Global, OptSasAutoEngage, true)); }
		}

		/// <summary>When true, an SAS mode hotkey that selects a mode also brings back a hidden navball, in flight and in map view (see ElkNavball). Lives in ELK_Squad.cfg.</summary>
		public static bool SasNavball
		{
			get { return GetBool(ElkGroups.Squad, OptSasNavball, true); }
		}

		/// <summary>When true, a gear key whose state the GEAR group already shows resends Activate/Deactivate to the group's actions instead of no-opping (see ElkSlots.GearSlot). Lives in ELK_Squad.cfg.</summary>
		public static bool GearResync
		{
			get { return GetBool(ElkGroups.Squad, OptGearResync, false); }
		}

		/// <summary>Same as GearResync for the lights keys (see ElkSlots.LightsSlot). Lives in ELK_Squad.cfg.</summary>
		public static bool LightsResync
		{
			get { return GetBool(ElkGroups.Squad, OptLightsResync, false); }
		}

		private static readonly Dictionary<string, ElkBind> binds = new Dictionary<string, ElkBind>();

		public static Dictionary<string, ElkBind> Binds
		{
			get { return binds; }
		}

		// Key set each slot is assigned to ("" = always active), from the
		// slot node's "set" value. See ElkSets.
		private static readonly Dictionary<string, string> slotSets = new Dictionary<string, string>();

		public static string GetSlotSet(string slotId)
		{
			string set;
			return slotSets.TryGetValue(slotId, out set) ? set : "";
		}

		// Per-slot "map" value; missing = ElkSlot.mapDefault (no migration).
		private static readonly Dictionary<string, bool> slotMap = new Dictionary<string, bool>();

		public static bool GetSlotMap(string slotId)
		{
			bool map;
			if (slotMap.TryGetValue(slotId, out map))
				return map;
			ElkSlot slot = ElkSlots.Find(slotId);
			return slot != null && slot.mapDefault;
		}

		// Per-group "hotkeys" switch: false hibernates every slot of that
		// group (and, for third-party groups, every interaction with the
		// mod) while keeping the bindings on disk. Missing = true.
		private static readonly Dictionary<string, bool> groupHotkeys = new Dictionary<string, bool>();

		/// <summary>True unless the group's cfg says hotkeys = false.</summary>
		public static bool GroupHotkeysEnabled(string groupId)
		{
			bool b;
			return !groupHotkeys.TryGetValue(groupId, out b) || b;
		}

		// Every plain "key = value" of every group file, raw, keyed by group
		// then by key: the generic store behind per-mod options (steps,
		// auto-engage, sets...) so bridges never touch ConfigNode themselves.
		private static readonly Dictionary<string, Dictionary<string, string>> options = new Dictionary<string, Dictionary<string, string>>();

		public static string GetOption(string groupId, string key)
		{
			Dictionary<string, string> group;
			string value;
			if (options.TryGetValue(groupId, out group) && group.TryGetValue(key, out value))
				return value;
			return null;
		}

		public static bool GetBool(string groupId, string key, bool fallback)
		{
			bool b;
			string raw = GetOption(groupId, key);
			return (raw != null && bool.TryParse(raw, out b)) ? b : fallback;
		}

		public static float GetFloat(string groupId, string key, float fallback)
		{
			float f;
			string raw = GetOption(groupId, key);
			return (raw != null && float.TryParse(raw, NumberStyles.Float, CultureInfo.InvariantCulture, out f)) ? f : fallback;
		}

		public static void SetBool(string groupId, string key, bool value)
		{
			// Lowercase on purpose: bool.ToString() would write "True", which
			// parses back fine but reads as an outlier next to the hand-written
			// "enabled = true" / "toolbar = true" the shipped cfg already has.
			SetOption(groupId, key, value ? "true" : "false");
		}

		public static void SetFloat(string groupId, string key, float value)
		{
			SetOption(groupId, key, value.ToString("G", CultureInfo.InvariantCulture));
		}

		/// <summary>Sets an option in memory and persists it to the group's file at once (commit-on-click, like SetBind).</summary>
		public static void SetOption(string groupId, string key, string text)
		{
			ElkGroup group = ElkGroups.Find(groupId);
			if (group == null)
				return;
			Dictionary<string, string> values;
			if (!options.TryGetValue(groupId, out values))
			{
				values = new Dictionary<string, string>();
				options[groupId] = values;
			}
			values[key] = text;

			string path = PathFor(group);
			ConfigNode root;
			ConfigNode node = OpenElkNode(path, out root);
			if (node.HasValue(key))
				node.SetValue(key, text);
			else
				node.AddValue(key, text);
			root.Save(path);
		}

		/// <summary>Full path of a group's cfg file.</summary>
		public static string PathFor(ElkGroup group)
		{
			return Path.Combine(pluginDataDir, group.cfgFileName);
		}

		/// <summary>True once Load() has run in this game session: the DEVICES and INPUT_NAMES lists are only meaningful (and safe to save) after it.</summary>
		public static bool Loaded { get; private set; }

		/// <summary>Loads the cfgs unless already done: for callers that can run before any ELK scene (another mod calling ElkShared). A save on empty lists would wipe DEVICES.</summary>
		public static void EnsureLoaded()
		{
			if (!Loaded)
				Load();
		}

		public static void Load()
		{
			Enabled = true;
			ToolbarEnabled = true;
			binds.Clear();
			slotSets.Clear();
			slotMap.Clear();
			groupHotkeys.Clear();
			options.Clear();
			for (int i = 0; i < ElkSlots.All.Count; i++)
			{
				binds[ElkSlots.All[i].id] = new ElkBind();
			}

			// Joysticks known by name (DEVICES node of ELK.cfg) must be in
			// place before any group's keys are parsed: a key may be written
			// in the "label.Bn" form that needs them.
			ConfigNode globalRoot = ConfigNode.Load(PathFor(ElkGroups.Find(ElkGroups.Global)));
			ConfigNode globalNode = (globalRoot == null) ? null : globalRoot.GetNode("ELK");
			ElkJoysticks.Load(globalNode);
			ElkInputNames.Load(globalNode);

			StringBuilder summary = new StringBuilder();
			for (int g = 0; g < ElkGroups.All.Count; g++)
			{
				ElkGroup group = ElkGroups.All[g];
				string path = PathFor(group);

				bool created = false;
				if (!File.Exists(path))
				{
					if (group.id == ElkGroups.Global)
						created = WriteGlobalTemplate(group, path);
					else if (group.id == ElkGroups.Squad)
						created = WriteSquadFromLegacy(group, path);
					else if (group.IsStock || group.IsInstalled)
						created = WriteTemplate(group, path);
				}

				// ConfigNode.Load logs a warning for a missing file; the file of
				// a mod that is not installed is never created, so skip it.
				ConfigNode root = File.Exists(path) ? ConfigNode.Load(path) : null;
				ConfigNode node = (root == null) ? null : root.GetNode("ELK");
				if (node == null)
				{
					// The stock files ship with the mod, so their absence
					// is a real problem; a missing third-party file just
					// means that mod is not installed.
					if (group.IsStock)
					{
						Debug.LogWarning("[ELK] config not found or missing ELK node (" + path + "), its hotkeys unbound");
					}
					continue;
				}

				bool b;
				if (group.id == ElkGroups.Global)
				{
					if (bool.TryParse(node.GetValue("enabled"), out b)) Enabled = b;
					if (bool.TryParse(node.GetValue("toolbar"), out b)) ToolbarEnabled = b;
				}
				// Tabs sharing a file each have their own switch; a file written
				// before that has only the shared "hotkeys", inherited by all.
				string hotkeys = node.GetValue(HotkeysKey(group));
				if (hotkeys == null)
					hotkeys = node.GetValue(HotkeysShared);
				if (bool.TryParse(hotkeys, out b)) groupHotkeys[group.id] = b;

				Dictionary<string, string> values = new Dictionary<string, string>();
				for (int v = 0; v < node.values.Count; v++)
				{
					values[node.values[v].name] = node.values[v].value;
				}
				options[group.id] = values;

				int total = 0;
				int bound = 0;
				for (int i = 0; i < ElkSlots.All.Count; i++)
				{
					ElkSlot slot = ElkSlots.All[i];
					if (slot.group != group.id)
						continue;
					total++;
					ConfigNode slotNode = node.GetNode(slot.id);
					if (slotNode == null)
						continue;
					ElkBind bind = ElkBind.Parse(slotNode.GetValue("key"));
					binds[slot.id] = bind;
					if (!bind.IsNone)
						bound++;
					string set = slotNode.GetValue("set");
					slotSets[slot.id] = (set == null) ? "" : set.Trim();
					if (bool.TryParse(slotNode.GetValue("map"), out b)) slotMap[slot.id] = b;
				}
				if (summary.Length > 0)
					summary.Append(", ");
				summary.Append(group.cfgFileName).Append(' ').Append(bound).Append('/').Append(total);
				if (created)
					summary.Append(" (created)");
				if (!GroupHotkeysEnabled(group.id))
					summary.Append(" (hotkeys off)");
			}

			List<string> sets = ElkSets.Names;
			Debug.Log("[ELK] v" + Version + ": enabled=" + Enabled + " toolbar=" + ToolbarEnabled + " log=" + ElkLog.Enabled
				+ " sas_autoengage=" + SasAutoEngage
				+ " sets=" + (sets.Count == 0 ? "off" : string.Join("/", sets.ToArray()) + " default " + ElkSets.GlobalActive + (ElkSets.PerVessel ? " per vessel" : " global"))
				+ "; slots bound: " + summary);
			Loaded = true;
		}

		/// <summary>Sets a slot's bind in memory and immediately persists that slot's group file to disk (toolbar capture/clear commit — no restart needed).</summary>
		public static void SetBind(string slotId, ElkBind bind)
		{
			binds[slotId] = bind;
			SetSlotValue(slotId, "key", bind.ToKeySpec());
		}

		/// <summary>Assigns a slot to a key set ("" = always active) and persists it.</summary>
		public static void SetSlotSet(string slotId, string set)
		{
			set = (set == null) ? "" : set.Trim();
			slotSets[slotId] = set;
			SetSlotValue(slotId, "set", set);
		}

		/// <summary>Sets whether a slot also fires in map view and persists it.</summary>
		public static void SetSlotMap(string slotId, bool value)
		{
			slotMap[slotId] = value;
			SetSlotValue(slotId, "map", value ? "true" : "false");
		}

		/// <summary>Copies binds along a two-column map (reverse = right to left),
		/// overwriting the destination, never the source or key sets. Returns a report.</summary>
		public static List<string> CopyBinds(string[,] map, bool reverse, string fromLabel, string toLabel)
		{
			List<string> lines = new List<string>();
			int copied = 0;
			for (int i = 0; i < map.GetLength(0); i++)
			{
				string from = reverse ? map[i, 1] : map[i, 0];
				string to = reverse ? map[i, 0] : map[i, 1];
				ElkBind source;
				if (!binds.TryGetValue(from, out source) || source == null || source.IsNone)
					continue;
				ElkBind copy = ElkBind.Parse(source.ToKeySpec());
				ElkBind previous;
				bool overwritten = binds.TryGetValue(to, out previous) && previous != null && !previous.IsNone
					&& previous.ToKeySpec() != copy.ToKeySpec();
				SetBind(to, copy);
				copied++;
				lines.Add("  " + from + " (" + ElkInputNames.DisplayWithKey(copy) + ") -> " + to + (overwritten ? " (replaced " + ElkInputNames.DisplayWithKey(previous) + ")" : ""));
			}
			lines.Insert(0, copied == 0 ? "Nothing to copy: no " + fromLabel + " key is bound."
				: "Copied " + copied + " key(s) from " + fromLabel + " to " + toLabel + " (" + fromLabel + " unchanged):");
			return lines;
		}

		/// <summary>Rewrites the DEVICES node of ELK.cfg from ElkJoysticks' current list (called by ElkJoysticks on every change).</summary>
		public static void SaveDevices()
		{
			string path = PathFor(ElkGroups.Find(ElkGroups.Global));
			ConfigNode root;
			ConfigNode node = OpenElkNode(path, out root);
			ElkJoysticks.Save(node);
			root.Save(path);
		}

		/// <summary>Rewrites the INPUT_NAMES node of ELK.cfg from ElkInputNames (called on every change).</summary>
		public static void SaveInputNames()
		{
			string path = PathFor(ElkGroups.Find(ElkGroups.Global));
			ConfigNode root;
			ConfigNode node = OpenElkNode(path, out root);
			ElkInputNames.Save(node);
			root.Save(path);
		}

		/// <summary>After a joystick label change: every slot key of the group files written
		/// with the old "label.Bn" form is rewritten with KeyCode names from the bind
		/// in memory (parsed while the old label still existed), or it would be
		/// unparsable at the next load. A key that did not parse is left alone.</summary>
		public static void RewriteLabelKeys(string oldLabel)
		{
			List<string> files = new List<string>();
			for (int g = 0; g < ElkGroups.All.Count; g++)
			{
				ElkGroup group = ElkGroups.All[g];
				if (files.Contains(group.cfgFileName))
					continue;
				files.Add(group.cfgFileName);
				string path = PathFor(group);
				if (!File.Exists(path))
					continue;
				ConfigNode root;
				ConfigNode node = OpenElkNode(path, out root);
				int rewritten = 0;
				for (int i = 0; i < ElkSlots.All.Count; i++)
				{
					ElkSlot slot = ElkSlots.All[i];
					ElkGroup slotGroup = ElkGroups.Find(slot.group);
					if (slotGroup == null || slotGroup.cfgFileName != group.cfgFileName)
						continue;
					ConfigNode slotNode = node.GetNode(slot.id);
					string key = (slotNode == null) ? null : slotNode.GetValue("key");
					if (string.IsNullOrEmpty(key) || !HasLabelToken(key, oldLabel))
						continue;
					ElkBind bind;
					if (!binds.TryGetValue(slot.id, out bind) || bind == null || bind.IsNone)
						continue;
					slotNode.SetValue("key", bind.ToKeySpec(), true);
					rewritten++;
				}
				if (rewritten > 0)
				{
					root.Save(path);
					Debug.Log("[ELK] " + group.cfgFileName + ": " + rewritten + " key(s) written as '" + oldLabel + ".Bn' rewritten with KeyCode names");
				}
			}
		}

		private static bool HasLabelToken(string key, string label)
		{
			string[] tokens = key.Split('+');
			for (int i = 0; i < tokens.Length; i++)
			{
				if (ElkJoysticks.IsLabelToken(tokens[i], label))
					return true;
			}
			return false;
		}

		/// <summary>The mod-wide master switch ("enabled" in ELK.cfg): off, no hotkey fires anywhere; the toolbar stays so it can be switched back on.</summary>
		public static void SetEnabled(bool value)
		{
			Enabled = value;
			SetBool(ElkGroups.Global, "enabled", value);
		}

		/// <summary>Sets the SAS auto-engage option and persists it to ELK_Squad.cfg, same commit-on-click path as SetBind.</summary>
		public static void SetSasAutoEngage(bool value)
		{
			SetBool(ElkGroups.Squad, OptSasAutoEngage, value);
		}

		/// <summary>Sets the "vector key shows the navball" option and persists it to ELK_Squad.cfg.</summary>
		public static void SetSasNavball(bool value)
		{
			SetBool(ElkGroups.Squad, OptSasNavball, value);
		}

		/// <summary>Sets the gear resync option and persists it to ELK_Squad.cfg.</summary>
		public static void SetGearResync(bool value)
		{
			SetBool(ElkGroups.Squad, OptGearResync, value);
		}

		/// <summary>Sets the lights resync option and persists it to ELK_Squad.cfg.</summary>
		public static void SetLightsResync(bool value)
		{
			SetBool(ElkGroups.Squad, OptLightsResync, value);
		}

		private const string HotkeysShared = "hotkeys";

		/// <summary>Name of a tab's on/off value in its cfg: "hotkeys" for the first group of a
		/// file, "hotkeys_<id>" for the other tabs sharing that file (the MechJeb2 tabs).</summary>
		private static string HotkeysKey(ElkGroup group)
		{
			for (int i = 0; i < ElkGroups.All.Count; i++)
			{
				if (ElkGroups.All[i].cfgFileName == group.cfgFileName)
					return (ElkGroups.All[i] == group) ? HotkeysShared : HotkeysShared + "_" + group.id;
			}
			return HotkeysShared;
		}

		/// <summary>Switches one tab's hotkeys on or off in memory and persists it to its file.
		/// Tabs sharing the file keep their state: one still inheriting the shared value gets
		/// its own value written first, so changing the shared one cannot drag it along.</summary>
		public static void SetGroupHotkeys(string groupId, bool value)
		{
			ElkGroup group = ElkGroups.Find(groupId);
			if (group == null)
				return;
			for (int i = 0; i < ElkGroups.All.Count; i++)
			{
				ElkGroup sibling = ElkGroups.All[i];
				if (sibling == group || sibling.cfgFileName != group.cfgFileName)
					continue;
				string key = HotkeysKey(sibling);
				if (key != HotkeysShared && GetOption(sibling.id, key) == null)
					SetBool(sibling.id, key, GroupHotkeysEnabled(sibling.id));
			}
			groupHotkeys[groupId] = value;
			SetBool(groupId, HotkeysKey(group), value);
		}

		private static void SetSlotValue(string slotId, string valueName, string text)
		{
			ElkSlot slot = ElkSlots.Find(slotId);
			ElkGroup group = (slot == null) ? null : ElkGroups.Find(slot.group);
			if (group == null)
			{
				Debug.LogWarning("[ELK] unknown slot " + slotId + ", " + valueName + " not persisted");
				return;
			}
			string path = PathFor(group);

			ConfigNode root;
			ConfigNode node = OpenElkNode(path, out root);
			ConfigNode slotNode = node.GetNode(slotId);
			if (slotNode == null)
			{
				slotNode = node.AddNode(slotId);
			}
			if (slotNode.HasValue(valueName))
			{
				slotNode.SetValue(valueName, text);
			}
			else
			{
				slotNode.AddValue(valueName, text);
			}
			root.Save(path);
		}

		/// <summary>Writes a group's empty template (hotkeys on, the group's default options, every slot node with empty key and set). True on success.</summary>
		private static bool WriteTemplate(ElkGroup group, string path)
		{
			ConfigNode root = new ConfigNode();
			ConfigNode node = root.AddNode("ELK");
			for (int i = 0; i < ElkGroups.All.Count; i++)
			{
				if (ElkGroups.All[i].cfgFileName == group.cfgFileName)
					node.AddValue(HotkeysKey(ElkGroups.All[i]), "true");
			}
			if (group.defaultOptions != null)
			{
				for (int i = 0; i < group.defaultOptions.Length; i++)
				{
					node.AddValue(group.defaultOptions[i].Key, group.defaultOptions[i].Value);
				}
			}
			AddSlotNodes(group, node, null);
			return SaveNew(root, path, (group.IsStock ? "created " : group.tabLabel + " detected, created ") + path);
		}

		/// <summary>ELK.cfg missing (it ships with the mod): recreates it with the shipped
		/// defaults and empty SET_* keys, without the shipped comments.</summary>
		private static bool WriteGlobalTemplate(ElkGroup group, string path)
		{
			ConfigNode root = new ConfigNode();
			ConfigNode node = root.AddNode("ELK");
			node.AddValue("enabled", "true");
			node.AddValue("toolbar", "true");
			node.AddValue(ElkLog.OptLog, "true");
			node.AddValue(ElkSets.OptSets, "");
			node.AddValue(ElkSets.OptActive, "");
			node.AddValue(ElkSets.OptPerVessel, "true");
			node.AddValue(ElkSets.OptDisengage, "*");
			for (int i = 0; i < ElkSlots.All.Count; i++)
			{
				if (ElkSlots.All[i].group == group.id)
					node.AddNode(ElkSlots.All[i].id).AddValue("key", "");
			}
			return SaveNew(root, path, "created " + path + " with default options");
		}

		/// <summary>ELK_Squad.cfg missing: recreates it, carrying over the stock keys an old single-file ELK.cfg may still hold.</summary>
		private static bool WriteSquadFromLegacy(ElkGroup group, string path)
		{
			ConfigNode legacyRoot = ConfigNode.Load(PathFor(ElkGroups.Find(ElkGroups.Global)));
			ConfigNode legacy = (legacyRoot == null) ? null : legacyRoot.GetNode("ELK");

			ConfigNode root = new ConfigNode();
			ConfigNode node = root.AddNode("ELK");
			node.AddValue("hotkeys", "true");
			string sasAutoEngage = (legacy == null) ? null : legacy.GetValue(OptSasAutoEngage);
			node.AddValue(OptSasAutoEngage, string.IsNullOrEmpty(sasAutoEngage) ? "true" : sasAutoEngage.Trim());
			int migrated = AddSlotNodes(group, node, legacy);
			return SaveNew(root, path, "created " + path + (migrated > 0 ? " (" + migrated + " keys migrated from ELK.cfg)" : ""));
		}

		/// <summary>Adds one node per slot of every group sharing this group's cfg file (two tabs may share one file); keys (and sets) copied from legacyNode when it has them. Returns how many keys were copied.</summary>
		private static int AddSlotNodes(ElkGroup group, ConfigNode node, ConfigNode legacyNode)
		{
			int copied = 0;
			for (int i = 0; i < ElkSlots.All.Count; i++)
			{
				ElkSlot slot = ElkSlots.All[i];
				ElkGroup slotGroup = ElkGroups.Find(slot.group);
				if (slotGroup == null || slotGroup.cfgFileName != group.cfgFileName)
					continue;
				string key = "";
				string set = "";
				ConfigNode old = (legacyNode == null) ? null : legacyNode.GetNode(slot.id);
				if (old != null)
				{
					string oldKey = old.GetValue("key");
					if (!string.IsNullOrEmpty(oldKey))
					{
						key = oldKey.Trim();
						copied++;
					}
					string oldSet = old.GetValue("set");
					if (!string.IsNullOrEmpty(oldSet))
						set = oldSet.Trim();
				}
				ConfigNode slotNode = node.AddNode(slot.id);
				slotNode.AddValue("key", key);
				slotNode.AddValue("set", set);
				slotNode.AddValue("map", slot.mapDefault ? "true" : "false");
			}
			return copied;
		}

		private static bool SaveNew(ConfigNode root, string path, string logLine)
		{
			try
			{
				if (!Directory.Exists(pluginDataDir))
				{
					Directory.CreateDirectory(pluginDataDir);
				}
				root.Save(path);
				Debug.Log("[ELK] " + logLine);
				return true;
			}
			catch (Exception e)
			{
				Debug.LogWarning("[ELK] could not create " + path + ": " + e.Message);
				return false;
			}
		}

		/// <summary>Loads a group's cfg (creating the file's root and ELK node in memory if absent) and hands back the ELK node to write into.</summary>
		private static ConfigNode OpenElkNode(string path, out ConfigNode root)
		{
			root = ConfigNode.Load(path);
			if (root == null)
			{
				root = new ConfigNode();
			}
			ConfigNode node = root.GetNode("ELK");
			if (node == null)
			{
				node = root.AddNode("ELK");
			}
			return node;
		}
	}
}
