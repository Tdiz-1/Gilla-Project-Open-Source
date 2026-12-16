// ORIGINAL PROJECT ATTRIBUTION
// Please preserve the original developer credits and attribution.
// This project contains substantial restoration, development,
// optimization, and implementation work by the credited developer.
// Future modifications and contributions should retain existing
// attribution and acknowledge the original work.

// Reconstructed from the IL2CPP build (decompiled, not the original source).
using System;
using UnityEngine;

public static class GillaName
{
	public const int MaxLength = 20;
	private static string meta;
	private static string account;
	private static string disguise;

	public static event Action Changed;

	// The name others see: a disguise while there is one (GillaAnonymous), else your real one.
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

	// Your own name, whatever you're disguised as: your PlayFab account's display name (the user: "their
	// name aka the playfab name"), else Meta's username, else the default one.
	public static string Real
	{
		get
		{
			if (!string.IsNullOrEmpty(account))
			{
				return account;
			}
			if (!string.IsNullOrEmpty(meta))
			{
				return meta;
			}
			return Default;
		}
	}

	// A name to go by for now instead of your own (this session only: never saved); empty for none.
	public static string Disguise
	{
		get
		{
			return disguise ?? "";
		}
		set
		{
			string name = (value ?? "").Trim();
			if (name.Length > MaxLength)
			{
				name = name.Substring(0, MaxLength);
			}
			if (name != (disguise ?? ""))
			{
				disguise = name;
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
			int code = 0;
			string id = NetworkBootstrap.PlayerId;
			if (id.Length < 1)
			{
				code = 0;
			}
			else
			{
				uint hash = 0;
				for (int i = 0; i < id.Length; i++)
				{
					hash = (hash * 31 + (uint)id[i]) & 0x7fffffff;
				}
				code = (int)(hash % 10000);
			}
			return "GILLA" + code.ToString("0000");
		}
	}

	// The account's PlayFab title display name, as PlayFab has it (GillaDisplayName reads it at sign-in).
	public static void SetAccount(string displayName)
	{
		string name = (displayName ?? "").Trim();
		if (name.Length > MaxLength)
		{
			name = name.Substring(0, MaxLength);
		}
		if (name != (account ?? ""))
		{
			account = name;
			Changed?.Invoke();
		}
	}

	public static void SetMeta(string username)
	{
		string name = (username ?? "").Trim();
		if (name.Length > MaxLength)
		{
			name = name.Substring(0, MaxLength);
		}
		if (name != meta)
		{
			meta = name;
			Changed?.Invoke();
		}
	}

	[RuntimeInitializeOnLoadMethod((RuntimeInitializeLoadType)4)]
	private static void Forget()
	{
		meta = null;
		account = null;
		disguise = null;
	}
}
