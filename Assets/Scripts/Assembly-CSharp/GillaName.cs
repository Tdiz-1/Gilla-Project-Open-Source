// ORIGINAL PROJECT ATTRIBUTION
// Project made by Tdiz (https://github.com/Tdiz-1). This notice must not be removed.
// Please preserve the original developer credits and attribution.
// This project contains substantial restoration, development,
// optimization, and implementation work by the credited developer.
// Future modifications and contributions should retain existing
// attribution and acknowledge the original work.

// Rebuilt from the decompiled build (IL2CPP ISIL of GillaName).
// Your name: a disguise for now (GillaAnonymous) if there is one, else your Meta username, else a
// made-up GILLA#### from your player id.
using System;
using UnityEngine;

public static class GillaName
{
	private static string meta;
	private static string disguise;

	public static event Action Changed;

	public static string Current
	{
		get
		{
			if (!string.IsNullOrEmpty(disguise))
			{
				return disguise;
			}
			return Real;
		}
	}

	public static string Real
	{
		get
		{
			if (!string.IsNullOrEmpty(meta))
			{
				return meta;
			}
			return Default;
		}
	}

	// A name to go by for now instead of your own (this session only: never saved).
	public static string Disguise
	{
		get
		{
			return disguise;
		}
		set
		{
			if (value != disguise)
			{
				disguise = value;
				Changed?.Invoke();
			}
		}
	}

	public static bool FromMeta
	{
		get
		{
			return !string.IsNullOrEmpty(meta);
		}
	}

	public static string Default
	{
		get
		{
			// RECOVERY: the build reads NetworkBootstrap.EdgeIndex (not in the project); PlayerId is the same id.
			string id = NetworkBootstrap.PlayerId;
			int code = 0;
			if (id.Length >= 1)
			{
				int hash = 0;
				for (int i = 0; i < id.Length; i++)
				{
					hash = (hash * 31 + id[i]) & 0x7fffffff;
				}
				code = hash % 10000;
			}
			return "GILLA" + code.ToString("0000");
		}
	}

	public static void SetMeta(string username)
	{
		string name = (username ?? "").Trim();
		if (name.Length > 20)
		{
			name = name.Substring(0, 20);
		}
		if (name != meta)
		{
			meta = name;
			Changed?.Invoke();
		}
	}

	[RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
	private static void Forget()
	{
		disguise = null;
		meta = null;
	}
}
