// KRILL (same author): when installed, keys and joysticks are named in KRILL.
// ELK's renaming is frozen (Key names window shut, Set/SetLabel refuse) and
// ELK copies KRILL's names into ELK.cfg (date rule: latest wins) when its
// window opens, when a scene is left and when KSP quits; it always shows its
// own copy. KRILL imports ELK's names by itself (ElkShared.ExportNames).
// KRILL.KrillShared is used by reflection, each method off on its own when
// missing (older KRILL): no compile-time reference.

using System;
using System.Collections.Generic;
using System.Reflection;
using UnityEngine;

namespace ELK
{
	public static class ElkKrillBridge
	{
		private const string DllName = "KRILL";
		private const string SharedType = "KRILL.KrillShared";

		private static bool probed;
		private static bool installed;

		private static bool resolved;
		private static MethodInfo exportNames;
		private static MethodInfo describeBindsOn;

		private static bool subscribed;
		private static readonly SceneListener sceneListener = new SceneListener();

		/// <summary>True if KRILL.dll is loaded. Cached: the loaded assemblies never change during a session.</summary>
		public static bool IsInstalled()
		{
			if (!probed)
			{
				installed = ElkReflection.FindAssembly(DllName) != null;
				probed = true;
				if (installed)
					Debug.Log("[ELK] KRILL detected: keys and joysticks are named in KRILL; ELK shows KRILL's names, copied when its window opens or a scene changes");
			}
			return installed;
		}

		// One lookup per session. A KRILL without KrillShared (or without a
		// method) is an older version: the matching feature is silently off.
		private static void Resolve()
		{
			if (resolved)
				return;
			resolved = true;
			if (!IsInstalled())
				return;
			try
			{
				Assembly assembly = ElkReflection.FindAssembly(DllName);
				Type type = (assembly == null) ? null : assembly.GetType(SharedType, false);
				if (type == null)
				{
					Debug.Log("[ELK] KRILL has no " + SharedType + " (older version): names and conflict warnings are not shared");
					return;
				}
				BindingFlags flags = BindingFlags.Public | BindingFlags.Static;
				exportNames = type.GetMethod("ExportNames", flags, null, Type.EmptyTypes, null);
				describeBindsOn = type.GetMethod("DescribeBindsOn", flags, null, new Type[] { typeof(KeyCode), typeof(KeyCode[]) }, null);
				if (exportNames != null && exportNames.ReturnType != typeof(List<string[]>))
					exportNames = null;
				if (describeBindsOn != null && describeBindsOn.ReturnType != typeof(List<string>))
					describeBindsOn = null;
				Debug.Log("[ELK] KRILL shared methods: ExportNames " + (exportNames != null ? "found" : "missing")
					+ ", DescribeBindsOn " + (describeBindsOn != null ? "found" : "missing"));
			}
			catch (Exception e)
			{
				Debug.LogWarning("[ELK] KRILL shared methods lookup failed: " + e.Message);
				exportNames = null;
				describeBindsOn = null;
			}
		}

		/// <summary>KRILL's bindings that fire with this physical combination, as ready labels; empty if KRILL or the method is missing.</summary>
		public static List<string> DescribeBindsOn(ElkBind physical)
		{
			Resolve();
			List<string> hits = new List<string>();
			if (describeBindsOn == null || physical == null || physical.IsNone)
				return hits;
			try
			{
				List<string> answer = (List<string>)describeBindsOn.Invoke(null, new object[] { physical.primary, physical.modifiers.ToArray() });
				if (answer != null)
					hits.AddRange(answer);
			}
			catch (Exception e)
			{
				Debug.LogWarning("[ELK] KRILL DescribeBindsOn failed: " + Inner(e).Message);
			}
			return hits;
		}

		/// <summary>Copies KRILL's names into ELK.cfg (INPUT_NAMES, labels of the DEVICES ELK knows): an entry applies only if strictly newer, is saved with the received date, an empty name removes. Nothing applied = nothing written. why: for the log line.</summary>
		public static void ImportNames(string why)
		{
			Resolve();
			if (exportNames == null)
				return;
			try
			{
				List<string[]> received = (List<string[]>)exportNames.Invoke(null, null);
				if (received == null || received.Count == 0)
					return;
				// Loaded before anything is saved: a save on empty lists would
				// wipe DEVICES (KSP closed from the main menu, for one).
				ElkConfig.EnsureLoaded();
				List<string[]> labels = new List<string[]>();
				int names = 0;
				for (int i = 0; i < received.Count; i++)
				{
					string[] entry = received[i];
					if (entry == null || entry.Length < 4 || entry[1] == null)
						continue;
					if (entry[0] == "device")
					{
						labels.Add(new string[] { entry[1], entry[2], entry[3] });
					}
					else if (entry[0] == "input")
					{
						long date;
						if (long.TryParse(entry[3], System.Globalization.NumberStyles.Integer, System.Globalization.CultureInfo.InvariantCulture, out date)
							&& ElkInputNames.Apply(entry[1], entry[2], date))
							names++;
					}
				}
				if (names > 0)
					ElkConfig.SaveInputNames();
				int applied = ElkJoysticks.ImportLabels(labels);
				if (names > 0 || applied > 0)
					Debug.Log("[ELK] names imported from KRILL (" + why + "): " + names + " key name(s), " + applied + " joystick label(s)");
			}
			catch (Exception e)
			{
				Debug.LogWarning("[ELK] import of KRILL's names failed (" + why + "): " + Inner(e).Message);
			}
		}

		/// <summary>Once per session: imports KRILL's names on every scene exit from the Space Center, the editors, flight and the tracking station, and when KSP quits without a scene change. No per-frame work.</summary>
		public static void Subscribe()
		{
			if (subscribed)
				return;
			subscribed = true;
			Application.quitting += OnQuitting;
			GameEvents.onGameSceneLoadRequested.Add(sceneListener.OnSceneLoadRequested);
		}

		// KSP's events reject static methods: EvtDelegate's constructor reads
		// evt.Target.GetType(), and Target is null for a static method
		// (NullReferenceException inside Add). Hence an instance, never a
		// MonoBehaviour: it has to outlive every scene.
		private sealed class SceneListener
		{
			public void OnSceneLoadRequested(GameScenes target)
			{
				GameScenes from = HighLogic.LoadedScene;
				if (from != GameScenes.SPACECENTER && from != GameScenes.EDITOR && from != GameScenes.FLIGHT && from != GameScenes.TRACKSTATION)
					return;
				if (IsInstalled())
					ImportNames("leaving " + from);
			}
		}

		private static void OnQuitting()
		{
			if (IsInstalled())
				ImportNames("quitting");
		}

		private static Exception Inner(Exception e)
		{
			TargetInvocationException tie = e as TargetInvocationException;
			return (tie != null && tie.InnerException != null) ? tie.InnerException : e;
		}
	}
}
