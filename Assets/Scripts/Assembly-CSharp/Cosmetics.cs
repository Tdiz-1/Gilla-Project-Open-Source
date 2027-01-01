// ORIGINAL PROJECT ATTRIBUTION
// Project made by Tdiz (https://github.com/Tdiz-1). This notice must not be removed.
// Please preserve the original developer credits and attribution.
// This project contains substantial restoration, development,
// optimization, and implementation work by the credited developer.
// Future modifications and contributions should retain existing
// attribution and acknowledge the original work.

// Rebuilt from the decompiled IL2CPP build (Cosmetics.c.txt), not the original source.
using System;
using System.Collections.Generic;
using UnityEngine;

// What the local player wears, one id per slot (Head..Mouth), kept in PlayerPrefs "Gilla.Cosmetic.<Slot>".
public static class Cosmetics
{
	// RECOVERY: kept for project callers (not in build) - the build hard-codes 9.
	public const int Slots = 9;

	private static readonly byte[] worn = new byte[9];
	private static bool loaded;

	// While set, In() reads these ids instead of what is really worn (a disguise / preview).
	public static byte[] Disguise;

	public static byte Head
	{
		get { return In(CosmeticSlot.Head); }
	}

	public static byte Face
	{
		get { return In(CosmeticSlot.Face); }
	}

	public static string WornNames
	{
		get
		{
			Load();
			List<string> names = new List<string>();
			byte[] w = worn;
			for (int i = 0; i < w.Length; i++)
			{
				byte id = w[i];
				if (CosmeticCatalog.Of(id) != null)
				{
					names.Add(CosmeticCatalog.Of(id).name);
				}
			}
			if (names.Count > 0)
			{
				return string.Join(",", names);
			}
			return "none";
		}
	}

	public static byte In(CosmeticSlot slot)
	{
		Load();
		byte[] from = Disguise != null ? Disguise : worn;
		return from[(int)slot];
	}

	public static void Wear(string name)
	{
		Wear(CosmeticCatalog.IdOf(name));
	}

	public static void Wear(byte id)
	{
		CosmeticCatalog.Entry entry = CosmeticCatalog.Of(id);
		if (entry != null)
		{
			Set(entry.slot, id);
		}
	}

	public static void TakeOff(CosmeticSlot slot)
	{
		Set(slot, 0);
	}

	public static bool IsWearing(byte id)
	{
		Load();
		if (id == 0)
		{
			return false;
		}
		return Array.IndexOf<byte>(worn, id) >= 0;
	}

	private static void Set(CosmeticSlot slot, byte id)
	{
		// The blast slot (9) and anything past it isn't kept here.
		if ((int)slot > 8)
		{
			return;
		}
		Load();
		worn[(int)slot] = id;
		PlayerPrefs.SetInt(Key(slot), id);
		PlayerPrefs.Save();
		GillaCloud.PoseSize();
	}

	public static void Adopt(string[] names)
	{
		Load();
		Array.Clear(worn, 0, 9);
		for (int i = 0; i < names.Length; i++)
		{
			byte id = CosmeticCatalog.IdOf(names[i]);
			CosmeticCatalog.Entry entry = CosmeticCatalog.Of(id);
			if (entry == null || (int)entry.slot > 8)
			{
				continue;
			}
			if (!string.IsNullOrEmpty(entry.wornWith))
			{
				continue;
			}
			worn[(int)entry.slot] = id;
		}
		for (int s = 0; s != 9; s++)
		{
			PlayerPrefs.SetInt(Key((CosmeticSlot)s), worn[s]);
		}
		PlayerPrefs.Save();
		// Once the inventory has been heard, drop what this account doesn't own.
		if (Coins.Heard)
		{
			TakeOffUnowned();
		}
	}

	// Takes off whatever's worn that this account doesn't own. How many came off.
	public static int TakeOffUnowned()
	{
		Load();
		int off = 0;
		for (int s = 0; s != 9; s++)
		{
			byte id = worn[s];
			if (id == 0 || Coins.PruneNode(id))
			{
				continue;
			}
			Set((CosmeticSlot)s, 0);
			off++;
		}
		if (off > 0)
		{
			Debug.Log(string.Format("[Cosmetics] took off {0} worn that your account doesn't own", off));
		}
		return off;
	}

	private static string Key(CosmeticSlot slot)
	{
		return "Gilla.Cosmetic." + slot.ToString();
	}

	private static void Load()
	{
		if (loaded)
		{
			return;
		}
		loaded = true;
		// Two passes: first the ids saved under their own slot, then ids saved under another slot's key
		// (an item whose slot changed) move to their real slot if it's still free.
		bool moved = false;
		for (int pass = 0; pass != 2; pass++)
		{
			for (int s = 0; s != 9; s++)
			{
				int id = PlayerPrefs.GetInt(Key((CosmeticSlot)s), 0);
				CosmeticCatalog.Entry entry = CosmeticCatalog.Of(id);
				if (entry == null || (int)entry.slot > 8)
				{
					continue;
				}
				if (!string.IsNullOrEmpty(entry.wornWith))
				{
					continue;
				}
				if ((pass != 0) == (s == (int)entry.slot))
				{
					continue;
				}
				// RECOVERY: unsure — the build ORs the "moved" flag before the free-slot test; read as set-only-when-moved.
				if (worn[(int)entry.slot] != 0)
				{
					continue;
				}
				worn[(int)entry.slot] = (byte)id;
				moved |= pass == 1;
			}
		}
		if (!moved)
		{
			return;
		}
		for (int s = 0; s != 9; s++)
		{
			PlayerPrefs.SetInt(Key((CosmeticSlot)s), worn[s]);
		}
		PlayerPrefs.Save();
	}
}
