// ORIGINAL PROJECT ATTRIBUTION
// Project made by Tdiz (https://github.com/Tdiz-1). This notice must not be removed.
// Please preserve the original developer credits and attribution.
// This project contains substantial restoration, development,
// optimization, and implementation work by the credited developer.
// Future modifications and contributions should retain existing
// attribution and acknowledge the original work.

// RECOVERED: rebuilt from the decompiled build (IL2CPP ISIL of GillaPvpBlasts), not the original source.
// The PvP blast cosmetics (CosmeticSlot.Blast) sold in the store: each blast's cosmetic name and its
// store sku, and the one you picked to wear on your barrels' blasts (saved in PlayerPrefs).
using UnityEngine;

public static class GillaPvpBlasts
{
	// name, sku
	private static readonly string[,] Sold = new string[,]
	{
		{ "BlastElectric", "gilla_blast_electric" },
		{ "BlastIce", "gilla_blast_ice" },
		{ "BlastHole", "gilla_blast_hole" },
		{ "BlastNuke", "gilla_blast_nuke" },
		{ "BlastBanana", "gilla_blast_banana" },
		{ "BlastSlime", "gilla_blast_slime" },
		{ "BlastFireworks", "gilla_blast_fireworks" },
		{ "BlastBats", "gilla_blast_bats" },
		{ "BlastGlitch", "gilla_blast_glitch" },
		{ "BlastTornado", "gilla_blast_tornado" }
	};

	private const string PickedKey = "Gilla.PvpBlast";

	public static string[] Skus
	{
		get
		{
			string[] skus = new string[Sold.GetLength(0)];
			for (int i = 0; i < skus.Length; i++)
			{
				skus[i] = Sold[i, 1];
			}
			return skus;
		}
	}

	public static string SkuOf(string name)
	{
		for (int i = 0; i < Sold.GetLength(0); i++)
		{
			if (Sold[i, 0] == name)
			{
				return Sold[i, 1];
			}
		}
		return null;
	}

	public static string NameOfSku(string sku)
	{
		for (int i = 0; i < Sold.GetLength(0); i++)
		{
			if (Sold[i, 1] == sku)
			{
				return Sold[i, 0];
			}
		}
		return null;
	}

	public static bool IsSku(string sku)
	{
		return NameOfSku(sku) != null;
	}

	public static bool IsBlast(byte id)
	{
		CosmeticCatalog.Entry e = CosmeticCatalog.Of(id);
		return e != null && e.slot == CosmeticSlot.Blast;
	}

	// The blast you picked (0: the normal blast).
	public static byte Picked
	{
		get
		{
			string name = PlayerPrefs.GetString(PickedKey, "");
			if (name.Length < 1)
			{
				return 0;
			}
			return CosmeticCatalog.IdOf(name);
		}
	}

	// The picked blast, if it's a blast and still yours; else 0.
	public static byte Mine
	{
		get
		{
			byte picked = Picked;
			if (!IsBlast(picked))
			{
				return 0;
			}
			return Coins.PruneNode(picked) ? picked : (byte)0;
		}
	}

	public static void Pick(byte id)
	{
		PlayerPrefs.SetString(PickedKey, IsBlast(id) ? CosmeticCatalog.Of(id).name : "");
		PlayerPrefs.Save();
	}
}
