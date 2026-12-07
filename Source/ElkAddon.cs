// Flight-scene driver loop: fires each bound slot's action on a matching
// keypress. Logic lives in ElkConfig/ElkBind/ElkSlots.

using System.Collections.Generic;
using UnityEngine;

namespace ELK
{
	[KSPAddon(KSPAddon.Startup.Flight, false)]
	public class ElkAddon : MonoBehaviour
	{
		// Shorter than any intentional double press of a bug encoder,
		// longer than the frame or two between duplicated key-down events.
		private const float RepeatGuardSeconds = 0.15f;

		private readonly Dictionary<string, float> lastFire = new Dictionary<string, float>();

		// Repeat while held (slots with `repeat`): first repeat after the
		// delay, then one per interval while primary and modifiers stay down.
		private const float HoldDelaySeconds = 0.4f;
		private const float HoldIntervalSeconds = 0.1f;
		private readonly Dictionary<string, float> nextRepeat = new Dictionary<string, float>();
		private readonly HashSet<string> repeating = new HashSet<string>();

		public void Awake()
		{
			ElkConfig.Load();
			GameEvents.onVesselChange.Add(OnVesselChange);
		}

		public void OnDestroy()
		{
			GameEvents.onVesselChange.Remove(OnVesselChange);
		}

		// Fires on entering flight and on every vessel switch: with key sets
		// in use, tell the player which set this vessel is in.
		private void OnVesselChange(Vessel vessel)
		{
			if (ElkConfig.Enabled && ElkSets.Enabled && vessel != null)
			{
				ElkSets.Announce(ElkSets.Current(vessel));
			}
		}

		// Stock's own lock id for map view (MapView.enterMapView, reshaped
		// by NavBallToggle as the navball is shown or hidden there).
		private const string MapViewLockId = "MapView";

		// True while a text field has focus or anything else locks the keyboard.
		// In map view the always-present MapView lock is left out of the test (it
		// overlaps KEYBOARDINPUT); other locks count. Verified on KSP 1.12.5.
		private static bool KeyboardLocked(bool inMap)
		{
			if (!InputLockManager.IsLocked(ControlTypes.KEYBOARDINPUT))
				return false;
			if (!inMap)
				return true;

			ulong others = 0uL;
			foreach (KeyValuePair<string, ulong> entry in InputLockManager.lockStack)
			{
				if (entry.Key != MapViewLockId)
					others |= entry.Value;
			}
			return (others & (ulong)ControlTypes.KEYBOARDINPUT) != 0uL;
		}

		public void Update()
		{
			if (!ElkConfig.Enabled)
				return;

			if (!HighLogic.LoadedSceneIsFlight || FlightGlobals.ActiveVessel == null)
				return;

			bool inMap = MapView.MapIsEnabled;
			if (KeyboardLocked(inMap))
				return;

			Vessel vessel = FlightGlobals.ActiveVessel;
			for (int i = 0; i < ElkSlots.All.Count; i++)
			{
				ElkSlot slot = ElkSlots.All[i];
				ElkBind bind;
				if (!ElkConfig.Binds.TryGetValue(slot.id, out bind) || bind.IsNone)
					continue;
				if (!bind.Matches())
				{
					if (slot.repeat)
						RepeatIfHeld(slot, bind, vessel, inMap);
					continue;
				}
				{
					// Group switched off in its cfg (hotkeys = false), or
					// third-party slot whose mod is not installed: the bind
					// is kept but the press is a no-op.
					if (!ElkConfig.GroupHotkeysEnabled(slot.group) || !slot.IsAvailable)
						continue;
					// Slot assigned to a key set other than this vessel's
					// current one: silent, the same key may belong to
					// another slot in the active set.
					if (!ElkSets.SlotActive(slot.id, vessel))
						continue;
					// Map view: only the slots flagged for it (map = true in
					// their cfg node) fire; set switching always does.
					if (inMap && slot.group != ElkGroups.Global && !ElkConfig.GetSlotMap(slot.id))
					{
						ElkLog.Info("[ELK] " + slot.id + ": not fired in map view (map = false)");
						continue;
					}

					// Some controllers send one press as two key-downs a frame apart: a second
					// fire of the same slot within RepeatGuardSeconds is dropped (and logged).
					float now = Time.unscaledTime;
					float last;
					if (lastFire.TryGetValue(slot.id, out last) && now - last < RepeatGuardSeconds)
					{
						ElkLog.Info("[ELK] " + slot.id + ": repeat " + ((now - last) * 1000f).ToString("F0") + " ms after the last press ignored (frame " + Time.frameCount + ")");
						continue;
					}
					lastFire[slot.id] = now;
					ElkLog.Info("[ELK] " + slot.id + " fired (" + bind.Describe() + ", frame " + Time.frameCount + ")");
					slot.fire(vessel);
					if (slot.repeat)
					{
						nextRepeat[slot.id] = now + HoldDelaySeconds;
						repeating.Remove(slot.id);
					}
				}
			}
		}

		/// <summary>A pressed `repeat` slot fires again while its keys stay held. The gates
		/// passed at the press; only the map flag is checked again (map toggled mid-hold).
		/// Logged once per hold, not per repeat.</summary>
		private void RepeatIfHeld(ElkSlot slot, ElkBind bind, Vessel vessel, bool inMap)
		{
			float next;
			if (!nextRepeat.TryGetValue(slot.id, out next))
				return;
			if (!bind.Held() || (inMap && !ElkConfig.GetSlotMap(slot.id)))
			{
				nextRepeat.Remove(slot.id);
				repeating.Remove(slot.id);
				return;
			}
			float now = Time.unscaledTime;
			if (now < next)
				return;
			if (repeating.Add(slot.id))
				ElkLog.Info("[ELK] " + slot.id + ": held, repeating every " + (HoldIntervalSeconds * 1000f).ToString("F0") + " ms");
			nextRepeat[slot.id] = now + HoldIntervalSeconds;
			lastFire[slot.id] = now;
			slot.fire(vessel);
		}
	}
}
