// Slot groups: one tab in the window and one cfg file in PluginData each
// (Global, Squad, one per supported mod), with optional installed probe,
// conflict scanner and option defaults.

using System;
using System.Collections.Generic;

namespace ELK
{
	public class ElkGroup
	{
		public readonly string id;
		public readonly string tabLabel;
		public readonly string cfgFileName;

		/// <summary>Null for the two stock groups (always present); otherwise a cheap, cached probe.</summary>
		public readonly Func<bool> installed;

		/// <summary>Optional: describes the mod's own native hotkeys that share a candidate's primary key (see ElkConflicts). Null = the mod has none.</summary>
		public readonly Func<ElkBind, List<string>> conflicts;

		/// <summary>Option key/value pairs written into the group's generated cfg template (null = none). Read back through ElkConfig.GetBool/GetFloat.</summary>
		public readonly KeyValuePair<string, string>[] defaultOptions;

		public ElkGroup(string id, string tabLabel, string cfgFileName, Func<bool> installed,
			Func<ElkBind, List<string>> conflicts, KeyValuePair<string, string>[] defaultOptions)
		{
			this.id = id;
			this.tabLabel = tabLabel;
			this.cfgFileName = cfgFileName;
			this.installed = installed;
			this.conflicts = conflicts;
			this.defaultOptions = defaultOptions;
		}

		/// <summary>Global, Squad and Maneuver: shipped files, no mod behind them.</summary>
		public bool IsStock
		{
			get { return installed == null; }
		}

		public bool IsInstalled
		{
			get { return installed == null || installed(); }
		}
	}

	public static class ElkGroups
	{
		public const string Global = "Global";
		public const string Squad = "Squad";
		public const string Maneuver = "Maneuver";
		public const string AtmosphereAutopilot = "AtmosphereAutopilot";
		public const string MechJeb2 = "MechJeb2";
		public const string MechJeb2Plus = "MechJeb2Plus";
		public const string MechJeb2Planner = "MechJeb2Planner";
		public const string NavUtilities = "NavUtilities";
		public const string SCANsat = "SCANsat";

		public static readonly List<ElkGroup> All = new List<ElkGroup>
		{
			new ElkGroup(Global, "ELK", "ELK.cfg", null, null, null),
			new ElkGroup(Squad, "Squad", "ELK_Squad.cfg", null, null, null),
			// Stock maneuver node editor (ElkNodes); shipped like ELK_Squad.cfg.
			new ElkGroup(Maneuver, "Maneuver", "ELK_Maneuver.cfg", null, null,
				new KeyValuePair<string, string>[]
				{
					new KeyValuePair<string, string>(ElkNodes.OptAddAt, ElkNodes.AddAtNextApsis),
					new KeyValuePair<string, string>(ElkNodes.OptAddSeconds, "60"),
				}),
			new ElkGroup(AtmosphereAutopilot, "AtmosphereAutopilot", "ELK_AtmosphereAutopilot.cfg",
				ElkAaBridge.IsInstalled, ElkAaKeys.DescribeConflicts,
				new KeyValuePair<string, string>[]
				{
					new KeyValuePair<string, string>(ElkAaBridge.OptAutoEngage, "true"),
					new KeyValuePair<string, string>(ElkAaBridge.OptAutoShow, "false"),
					new KeyValuePair<string, string>(ElkAaBridge.OptVsStep, "1"),
					new KeyValuePair<string, string>(ElkAaBridge.OptAltStep, "50"),
					new KeyValuePair<string, string>(ElkAaBridge.OptHdgStep, "1"),
					new KeyValuePair<string, string>(ElkAaBridge.OptSpdStep, "5"),
				}),
			// Three tabs, ONE file (ELK_MechJeb2.cfg): the plain tab carries the
			// options and the conflict scanner, the "+" and planner tabs only
			// their slots. Each tab has its own on/off value in the file
			// ("hotkeys", "hotkeys_MechJeb2Plus", "hotkeys_MechJeb2Planner").
			new ElkGroup(MechJeb2, "MechJeb2", "ELK_MechJeb2.cfg",
				ElkMjBridge.IsInstalled, ElkMjBridge.DescribeConflicts,
				new KeyValuePair<string, string>[]
				{
					new KeyValuePair<string, string>(ElkMjBridge.OptAutoEngage, "true"),
					new KeyValuePair<string, string>(ElkMjBridge.OptAutoShow, "false"),
					new KeyValuePair<string, string>(ElkMjBridge.OptTransStep, "1"),
					new KeyValuePair<string, string>(ElkMjBridge.OptNavball, "false"),
				}),
			new ElkGroup(MechJeb2Plus, "MechJeb2+", "ELK_MechJeb2.cfg", ElkMjBridge.IsInstalled, null, null),
			new ElkGroup(MechJeb2Planner, "MJ Planner", "ELK_MechJeb2.cfg", ElkMjBridge.IsInstalled, null, null),
			new ElkGroup(NavUtilities, "NavUtilities", "ELK_NavUtilities.cfg", ElkNavBridge.IsInstalled, null, null),
			// SCANsat has no native hotkeys and no ELK options for now.
			new ElkGroup(SCANsat, "SCANsat", "ELK_SCANsat.cfg", ElkScanBridge.IsInstalled, null, null),
		};

		public static ElkGroup Find(string id)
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
