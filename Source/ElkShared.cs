// Public, read-only entry points for other mods, called by reflection (no
// compile-time reference needed): common types only. Contract shared with
// KRILL (same author). Every method loads ELK's data first if no ELK scene
// has done it yet, never calls another mod, and turns its own exceptions into
// one warning and an empty list. Signatures never change once released;
// methods may be added.

using System;
using System.Collections.Generic;
using System.Globalization;
using UnityEngine;

namespace ELK
{
	public static class ElkShared
	{
		/// <summary>What in ELK fires with this combination? primary and modifiers are physical codes (modifiers may be empty, never null). Only ELK's own slots that can fire (mod enabled, tab hotkeys on, mod of the slot installed) are compared, with the nested-modifiers rule; a slot in a key set is always reported, with its set. Ready labels such as "ELK 'SAS_PROGRADE' (LeftAlt+Y)"; empty list = nothing.</summary>
		public static List<string> DescribeBindsOn(KeyCode primary, KeyCode[] modifiers)
		{
			List<string> hits = new List<string>();
			try
			{
				ElkConfig.EnsureLoaded();
				if (!ElkConfig.Enabled || primary == KeyCode.None)
					return hits;
				ElkBind asked = new ElkBind();
				asked.primary = primary;
				if (modifiers != null)
					asked.modifiers.AddRange(modifiers);
				for (int i = 0; i < ElkSlots.All.Count; i++)
				{
					ElkSlot slot = ElkSlots.All[i];
					ElkBind bind;
					if (!ElkConfig.Binds.TryGetValue(slot.id, out bind) || bind == null || bind.IsNone)
						continue;
					if (!ElkConfig.GroupHotkeysEnabled(slot.group) || !slot.IsAvailable)
						continue;
					ElkBind physical = bind.ToPhysical();
					if (physical == null || !asked.ConflictsWith(physical))
						continue;
					hits.Add("ELK '" + slot.id + "' (" + ElkInputNames.DisplayName(bind) + ")" + SetSuffix(slot.id));
				}
			}
			catch (Exception e)
			{
				Debug.LogWarning("[ELK] ElkShared.DescribeBindsOn failed: " + e.Message);
				hits.Clear();
			}
			return hits;
		}

		/// <summary>Every slot with a bind that has the shared key form, whether it can fire now or not: {key, use}. key = elements joined with '\n' (modifiers sorted ordinally, primary last; "B&lt;n&gt;@&lt;device name&gt;" for a joystick button); use = "ELK 'SLOT_ID'", plus ", set 'name'" for a slot in a key set.</summary>
		public static List<string[]> ExportBinds()
		{
			List<string[]> list = new List<string[]>();
			try
			{
				ElkConfig.EnsureLoaded();
				for (int i = 0; i < ElkSlots.All.Count; i++)
				{
					ElkSlot slot = ElkSlots.All[i];
					ElkBind bind;
					if (!ElkConfig.Binds.TryGetValue(slot.id, out bind) || bind == null || bind.IsNone)
						continue;
					string key = ElkInputNames.KeyOf(bind);
					if (key == null)
						continue;
					list.Add(new string[] { key, "ELK '" + slot.id + "'" + SetSuffix(slot.id) });
				}
			}
			catch (Exception e)
			{
				Debug.LogWarning("[ELK] ElkShared.ExportBinds failed: " + e.Message);
				list.Clear();
			}
			return list;
		}

		/// <summary>ELK's saved names, also while KRILL is installed: {type, key, name, date}. "device": key = device name, name = label, date 0 = automatic; "input": key = combination in the shared form ('\n'-joined), name = the player's name, "" = removed. date = UTC ticks of the change, invariant text.</summary>
		public static List<string[]> ExportNames()
		{
			List<string[]> list = new List<string[]>();
			try
			{
				ElkConfig.EnsureLoaded();
				List<ElkJoysticks.Device> devices = ElkJoysticks.Devices;
				for (int i = 0; i < devices.Count; i++)
				{
					list.Add(new string[] { "device", devices[i].name, devices[i].label, devices[i].date.ToString(CultureInfo.InvariantCulture) });
				}
				List<ElkInputNames.Entry> entries = ElkInputNames.AllEntries();
				for (int i = 0; i < entries.Count; i++)
				{
					list.Add(new string[] { "input", string.Join(ElkInputNames.Separator.ToString(), entries[i].elements), entries[i].name, entries[i].date.ToString(CultureInfo.InvariantCulture) });
				}
			}
			catch (Exception e)
			{
				Debug.LogWarning("[ELK] ElkShared.ExportNames failed: " + e.Message);
				list.Clear();
			}
			return list;
		}

		private static string SetSuffix(string slotId)
		{
			string set = ElkSets.SetOf(slotId);
			return set.Length > 0 ? ", set '" + set + "'" : "";
		}
	}
}
