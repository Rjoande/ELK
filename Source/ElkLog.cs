// Informational log lines, switchable with "log" in ELK.cfg (checkbox in the
// ELK tab). Warnings and errors always go through Debug.LogWarning/LogError,
// and so do the per-scene summary and file creation lines (ElkConfig): what
// a bug report needs is written even with the switch off.

using UnityEngine;

namespace ELK
{
	public static class ElkLog
	{
		public const string OptLog = "log";

		public static bool Enabled
		{
			get { return ElkConfig.GetBool(ElkGroups.Global, OptLog, true); }
		}

		public static void Info(string message)
		{
			if (Enabled)
				Debug.Log(message);
		}
	}
}
