// Maneuver tab: stock maneuver node editor from keys. Every slot presses the
// editor's own button (Button.onClick.Invoke), after the checks a click would
// meet; NODE_ADD calls what the orbit's "Add maneuver" menu entry calls.
// Verified on the KSP 1.12.5 decompiled source (ManeuverNodeEditorManager,
// ManeuverNodeEditorTabVectorHandles, PatchedConicRenderer, Orbit).

using System;
using System.Reflection;
using UnityEngine;
using UnityEngine.UI;

namespace ELK
{
	public static class ElkNodes
	{
		public const string OptAddAt = "node_add_at";
		public const string AddAtNextApsis = "next_apsis";
		public const string AddAtApoapsis = "apoapsis";
		public const string AddAtPeriapsis = "periapsis";
		public const string AddAtTime = "time";
		public static readonly string[] AddAtValues = { AddAtNextApsis, AddAtApoapsis, AddAtPeriapsis, AddAtTime };
		public const string OptAddSeconds = "node_add_seconds";
		public const float DefaultAddSeconds = 60f;

		/// <summary>node_add_at of ELK_Maneuver.cfg; anything unknown reads as next_apsis.</summary>
		public static string AddAt
		{
			get
			{
				string raw = ElkConfig.GetOption(ElkGroups.Maneuver, OptAddAt);
				raw = (raw == null) ? "" : raw.Trim().ToLowerInvariant();
				return Array.IndexOf(AddAtValues, raw) >= 0 ? raw : AddAtNextApsis;
			}
		}

		// Private serialized members of ManeuverNodeEditorTabVectorHandles,
		// read by name (the editor exposes no API for them).
		public const string Prograde = "progradeVectorHandle";
		public const string Retrograde = "retrogradeVectorHandle";
		public const string Normal = "normalVectorHandle";
		public const string AntiNormal = "antiNormalVectorHandle";
		public const string RadialIn = "radialInVectorHandle";
		public const string RadialOut = "radialOutVectorHandle";
		public const string TimeUp = "timeStepUp";
		public const string TimeDown = "timeStepDown";
		public const string OrbitNext = "nextOrbitButton";
		public const string OrbitPrev = "prevOrbitButton";
		private const string PrecisionSliderField = "precisionSlider";

		private const float MessageSeconds = 3f;

		private static void Message(string text)
		{
			ScreenMessages.PostScreenMessage(text, MessageSeconds, ScreenMessageStyle.UPPER_CENTER);
		}

		/// <summary>The editor exists in flight; its buttons work in map view only
		/// (UpdateButtonAvailability makes them all non-interactable outside it).</summary>
		private static ManeuverNodeEditorManager Editor(string slotId)
		{
			if (!MapView.MapIsEnabled)
			{
				ElkLog.Info("[ELK] " + slotId + ": maneuver editor works in map view only, ignored");
				return null;
			}
			ManeuverNodeEditorManager editor = ManeuverNodeEditorManager.Instance;
			if (editor == null)
				ElkLog.Info("[ELK] " + slotId + ": maneuver editor not found, ignored");
			return editor;
		}

		/// <summary>The vector handles tab instance the editor built (setupAllTabs), once its
		/// Start has wired the buttons (mannodeEditorManager set there); null otherwise.</summary>
		private static ManeuverNodeEditorTabVectorHandles HandlesTab(ManeuverNodeEditorManager editor, string slotId)
		{
			ManeuverNodeEditorTabVectorHandles tab = FindHandlesTab(editor);
			if (tab == null || tab.mannodeEditorManager == null)
			{
				ElkLog.Info("[ELK] " + slotId + ": vector handles tab of the maneuver editor not ready, ignored");
				return null;
			}
			return tab;
		}

		private static ManeuverNodeEditorTabVectorHandles FindHandlesTab(ManeuverNodeEditorManager editor)
		{
			if (editor.LeftTabs != null)
			{
				for (int i = 0; i < editor.LeftTabs.Count; i++)
				{
					ManeuverNodeEditorTabVectorHandles tab = editor.LeftTabs[i] as ManeuverNodeEditorTabVectorHandles;
					if (tab != null)
						return tab;
				}
			}
			if (editor.RightTabs != null)
			{
				for (int i = 0; i < editor.RightTabs.Count; i++)
				{
					ManeuverNodeEditorTabVectorHandles tab = editor.RightTabs[i] as ManeuverNodeEditorTabVectorHandles;
					if (tab != null)
						return tab;
				}
			}
			return null;
		}

		private static T PrivateField<T>(object owner, string name) where T : class
		{
			FieldInfo field = owner.GetType().GetField(name, BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public);
			if (field == null)
			{
				Debug.LogWarning("[ELK] maneuver editor: field " + name + " not found");
				return null;
			}
			return field.GetValue(owner) as T;
		}

		/// <summary>A click: nothing when the button is greyed out, like the UI.</summary>
		private static void Press(Button button, string slotId)
		{
			if (button == null)
				return;
			if (!button.interactable)
			{
				ElkLog.Info("[ELK] " + slotId + ": editor button not available now, ignored");
				return;
			}
			button.onClick.Invoke();
		}

		// ---- node list: the editor's own buttons ----

		public static void Delete(Vessel vessel)
		{
			ManeuverNodeEditorManager editor = Editor("NODE_DELETE");
			if (editor != null)
				Press(editor.deleteNodeButton, "NODE_DELETE");
		}

		/// <summary>After the last node the stock button deselects (editor back to info mode); from none it opens the first.</summary>
		public static void Next(Vessel vessel)
		{
			ManeuverNodeEditorManager editor = Editor("NODE_NEXT");
			if (editor != null)
				Press(editor.nextNodeButton, "NODE_NEXT");
		}

		public static void Prev(Vessel vessel)
		{
			ManeuverNodeEditorManager editor = Editor("NODE_PREV");
			if (editor != null)
				Press(editor.prevNodeButton, "NODE_PREV");
		}

		/// <summary>Stock enables it only with the first node selected.</summary>
		public static void Warp(Vessel vessel)
		{
			ManeuverNodeEditorManager editor = Editor("NODE_WARP");
			if (editor != null)
				Press(editor.warpToNextNodeButton, "NODE_WARP");
		}

		// ---- vector handles tab: burn, time, orbit, step ----

		/// <summary>One button of the vector handles tab. These act on the node open in the
		/// editor and never open one: with none open, nothing but a message.</summary>
		public static Action<Vessel> HandleButton(string slotId, string fieldName)
		{
			return delegate(Vessel vessel)
			{
				ManeuverNodeEditorManager editor = Editor(slotId);
				if (editor == null)
					return;
				ManeuverNode node = editor.SelectedManeuverNode;
				if (node == null || node.attachedGizmo == null)
				{
					Message("ELK: no maneuver node selected");
					ElkLog.Info("[ELK] " + slotId + ": no maneuver node open in the editor, ignored");
					return;
				}
				ManeuverNodeEditorTabVectorHandles tab = HandlesTab(editor, slotId);
				if (tab == null || !tab.IsTabInteractable())
					return;
				Press(PrivateField<Button>(tab, fieldName), slotId);
			};
		}

		/// <summary>Precision slider one notch up or down (clamped), as dragging it would:
		/// its onValueChanged sets the step of the handles and time buttons.</summary>
		public static Action<Vessel> StepSlider(string slotId, int notches)
		{
			return delegate(Vessel vessel)
			{
				ManeuverNodeEditorManager editor = Editor(slotId);
				if (editor == null)
					return;
				ManeuverNodeEditorTabVectorHandles tab = HandlesTab(editor, slotId);
				if (tab == null || !tab.IsTabInteractable())
					return;
				Slider slider = PrivateField<Slider>(tab, PrecisionSliderField);
				if (slider == null)
					return;
				slider.value = Mathf.Clamp(slider.value + notches, slider.minValue, slider.maxValue);
			};
		}

		// ---- creating a node ----

		/// <summary>node_add_seconds: delay of the "time" mode and of every fallback (min 1 s).</summary>
		public static float AddSeconds
		{
			get { return Mathf.Max(1f, ElkConfig.GetFloat(ElkGroups.Maneuver, OptAddSeconds, DefaultAddSeconds)); }
		}

		/// <summary>New node at the next apsis (node_add_at: next_apsis, apoapsis, periapsis) or
		/// node_add_seconds ahead (time); with nodes already planned, on the conic after the last
		/// one and counted from its time. An apsis missing (hyperbola, periapsis passed) or past
		/// the limit falls back to the time mode. Nothing goes past the limit, SOI change or
		/// atmosphere entry (surface if none): a later time is pulled LimitMarginSeconds before
		/// it. Created by PatchedConicRenderer.AddManeuverNode, as the orbit's "Add maneuver"
		/// menu entry does, which also opens it in the editor.</summary>
		public static void Add(Vessel vessel)
		{
			if (!MapView.MapIsEnabled)
			{
				ElkLog.Info("[ELK] NODE_ADD: maneuver nodes are added in map view only, ignored");
				return;
			}
			PatchedConicSolver solver = vessel.patchedConicSolver;
			PatchedConicRenderer renderer = vessel.patchedConicRenderer;
			if (solver == null || renderer == null)
			{
				ElkLog.Info("[ELK] NODE_ADD: no patched conics for this vessel, ignored");
				return;
			}
			// Same lock and message as the stock menu entry (AddManeuver.OnSelect).
			if (!InputLockManager.IsUnlocked(ControlTypes.MANNODE_ADDEDIT))
			{
				ScreenMessages.PostScreenMessage(KSP.Localization.Localizer.Format("#autoLOC_465476"), 3f, ScreenMessageStyle.UPPER_CENTER);
				return;
			}

			Orbit orbit = vessel.orbit;
			double after = Planetarium.GetUniversalTime();
			if (solver.maneuverNodes.Count > 0)
			{
				ManeuverNode last = solver.maneuverNodes[solver.maneuverNodes.Count - 1];
				if (last.nextPatch == null)
				{
					ElkLog.Info("[ELK] NODE_ADD: last node has no following conic yet, ignored");
					return;
				}
				orbit = last.nextPatch;
				after = last.UT;
			}

			string limitName;
			double limit = Limit(orbit, after, out limitName);
			if (limit - after < LimitMarginSeconds)
			{
				Message("ELK: too close to " + limitName + " for a new node");
				ElkLog.Info("[ELK] NODE_ADD: " + limitName + " in " + (limit - after).ToString("F0") + " s, no node");
				return;
			}
			double latest = limit - LimitMarginSeconds;

			string at = AddAt;
			double ut = double.NaN;
			string where = null;
			if (at != AddAtTime)
			{
				double ap = Apsis(orbit, after, true, latest);
				double pe = Apsis(orbit, after, false, latest);
				if (at == AddAtApoapsis)
					ut = ap;
				else if (at == AddAtPeriapsis)
					ut = pe;
				else if (double.IsNaN(ap))
					ut = pe;
				else if (double.IsNaN(pe))
					ut = ap;
				else
					ut = Math.Min(ap, pe);
				if (!double.IsNaN(ut))
					where = (ut == ap) ? "apoapsis" : "periapsis";
			}
			if (double.IsNaN(ut))
			{
				float seconds = AddSeconds;
				ut = after + seconds;
				where = seconds.ToString("F0") + " s ahead" + (at == AddAtTime ? "" : " (no " + (at == AddAtNextApsis ? "apsis" : at) + " before " + limitName + ")");
				if (ut > latest)
				{
					ut = latest;
					where = LimitMarginSeconds.ToString("F0") + " s before " + limitName;
				}
			}
			renderer.AddManeuverNode(ut);
			ElkLog.Info("[ELK] NODE_ADD: node at " + where + ", in " + (ut - Planetarium.GetUniversalTime()).ToString("F0") + " s");
		}

		/// <summary>Seconds a node keeps from the limit of its conic.</summary>
		private const double LimitMarginSeconds = 10.0;

		/// <summary>When this conic stops being useful after `after`: its end (SOI escape or
		/// encounter; stock never ends a patch at an impact) or, whichever comes first, the
		/// descent through the top of the atmosphere, or through sea level on an airless body
		/// (stock patches never flag an impact, so ELK computes it). +Infinity if neither.</summary>
		private static double Limit(Orbit orbit, double after, out string name)
		{
			double limit = double.PositiveInfinity;
			name = "the end of this orbit";
			if (orbit.patchEndTransition == Orbit.PatchTransitionType.ESCAPE || orbit.patchEndTransition == Orbit.PatchTransitionType.ENCOUNTER)
			{
				limit = orbit.EndUT;
				name = "the SOI change";
			}
			CelestialBody body = orbit.referenceBody;
			if (body == null)
				return limit;
			bool air = body.atmosphere && body.atmosphereDepth > 0.0;
			double radius = body.Radius + (air ? body.atmosphereDepth : 0.0);
			if (orbit.PeR >= radius)
				return limit;
			string surfaceName = air ? "atmosphere entry" : "impact";
			// Whole ellipse inside that radius: already there.
			if (orbit.eccentricity < 1.0 && orbit.ApR <= radius)
			{
				name = surfaceName;
				return after;
			}
			// Inbound crossing (2pi - outbound true anomaly; also right on a hyperbola, where
			// it may lie in the past: then there is no descent ahead).
			double down = orbit.TimeOfTrueAnomaly(2.0 * Math.PI - orbit.TrueAnomalyAtRadius(radius), after);
			if (!double.IsNaN(down) && down > after && down < limit)
			{
				limit = down;
				name = surfaceName;
			}
			return limit;
		}

		/// <summary>Time of the next apoapsis/periapsis after `after` on this conic, NaN when there
		/// is none before `latest`: no apoapsis on a hyperbola (stock returns `after`), a
		/// periapsis already passed, or one past the limit.</summary>
		private static double Apsis(Orbit orbit, double after, bool apoapsis, double latest)
		{
			if (apoapsis && orbit.eccentricity >= 1.0)
				return double.NaN;
			double t = apoapsis ? orbit.GetNextApoapsisTime(after) : orbit.GetNextPeriapsisTime(after);
			if (double.IsNaN(t) || double.IsInfinity(t) || t <= after || t > latest)
				return double.NaN;
			return t;
		}
	}
}
