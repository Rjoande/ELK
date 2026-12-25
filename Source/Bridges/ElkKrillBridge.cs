// KRILL (same author): when installed, it owns the key names and the joystick
// labels. ELK then freezes its own (kept in ELK.cfg, never shown or edited,
// back as they were once KRILL is removed), shows automatic joystick labels
// and offers "Import key names from KRILL" instead of the Key names window.
// Detection only, by DLL name: no KRILL member is used yet.

using UnityEngine;

namespace ELK
{
	public static class ElkKrillBridge
	{
		private const string DllName = "KRILL";

		private static bool probed;
		private static bool installed;

		/// <summary>True if KRILL.dll is loaded. Cached: the loaded assemblies never change during a session.</summary>
		public static bool IsInstalled()
		{
			if (!probed)
			{
				installed = ElkReflection.FindAssembly(DllName) != null;
				probed = true;
				if (installed)
					Debug.Log("[ELK] KRILL detected: ELK's key names and joystick labels are frozen (kept in ELK.cfg, not shown); key names come from KRILL");
			}
			return installed;
		}

		/// <summary>"Import key names from KRILL" button. Placeholder: reading KRILL's names is not implemented yet.</summary>
		public static void ImportNames()
		{
			Debug.Log("[ELK] Import key names from KRILL: not implemented yet (placeholder), nothing read");
			ScreenMessages.PostScreenMessage("ELK: importing key names from KRILL is not available yet", 4f, ScreenMessageStyle.UPPER_CENTER);
		}
	}
}
