// ORIGINAL PROJECT ATTRIBUTION
// Please preserve the original developer credits and attribution.
// This project contains substantial restoration, development,
// optimization, and implementation work by the credited developer.
// Future modifications and contributions should retain existing
// attribution and acknowledge the original work.

// Reconstructed for the restored project from the newer build's metadata (no method bodies survived).
// GillaSkinCatalog: every monster skin (Resources/GillaSkinCatalog): its id (also its PlayFab item, and the
// name of its look, Resources/gillaskins/<id>), the monster it's for (a MonsterCatalog name), the name it's
// shown by and its rarity. Eight a monster for the Crush, Grinner, Pickaxe, Robot and Rot: four Common, two
// Rare, an Epic and a Legendary (the Legendary with extra pieces). They come out of the LIMITED room's skin
// crate (GillaSkinCrate), are kept on the account (GillaMonsterSkins) and are worn by your monster when
// you're BE THE MONSTER's monster.
using System;
using UnityEngine;

[CreateAssetMenu(menuName = "Gilla/Monster Skin Catalog")]
public class GillaSkinCatalog : ScriptableObject
{
	public enum Rarity
	{
		Common = 0,
		Rare = 1,
		Epic = 2,
		Legendary = 3
	}

	[Serializable]
	public class Skin
	{
		[Tooltip("Its id: its look's name in Resources/gillaskins, and its PlayFab item.")]
		public string id;

		[Tooltip("The monster it's for (its MonsterCatalog name).")]
		public string monster;

		[Tooltip("What it's called on the screens.")]
		public string label;

		public Rarity rarity;

		[NonSerialized]
		private GillaSkinLook look;

		[NonSerialized]
		private bool looked;

		// Its look (loaded once; null when there's none).
		public GillaSkinLook Look()
		{
			if (!looked)
			{
				looked = true;
				look = string.IsNullOrEmpty(id) ? null : Resources.Load<GillaSkinLook>("gillaskins/" + id);
				if (look == null && !string.IsNullOrEmpty(id))
				{
					Debug.LogWarning("[GillaSkinCatalog] no look for the skin " + id + " (Resources/gillaskins/" + id + ")");
				}
			}
			return look;
		}
	}

	public Skin[] skins = new Skin[0];

	private static GillaSkinCatalog loaded;

	[RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
	private static void Forget()
	{
		loaded = null;
	}

	public static GillaSkinCatalog Get()
	{
		if (loaded == null)
		{
			loaded = Resources.Load<GillaSkinCatalog>("GillaSkinCatalog");
		}
		return loaded;
	}

	// Its place in the list (-1: no such skin).
	public static int IndexOf(string id)
	{
		GillaSkinCatalog c = Get();
		if (c == null || c.skins == null || string.IsNullOrEmpty(id))
		{
			return -1;
		}
		for (int i = 0; i < c.skins.Length; i++)
		{
			Skin s = c.skins[i];
			if (s != null && s.id == id)
			{
				return i;
			}
		}
		return -1;
	}

	// The skin at that place in the list (null: none).
	public static Skin Of(int index)
	{
		GillaSkinCatalog c = Get();
		if (c == null || c.skins == null || index < 0 || index >= c.skins.Length)
		{
			return null;
		}
		return c.skins[index];
	}

	public static Skin Find(string id)
	{
		return Of(IndexOf(id));
	}

	// The colour a rarity is written in: grey, blue, purple, gold.
	public static Color32 RarityColour(Rarity r)
	{
		switch (r)
		{
			case Rarity.Rare:
				return new Color32(72, 156, 255, 255);
			case Rarity.Epic:
				return new Color32(186, 92, 255, 255);
			case Rarity.Legendary:
				return new Color32(255, 190, 48, 255);
			default:
				return new Color32(196, 202, 210, 255);
		}
	}

	public static string RarityName(Rarity r)
	{
		switch (r)
		{
			case Rarity.Rare:
				return "RARE";
			case Rarity.Epic:
				return "EPIC";
			case Rarity.Legendary:
				return "LEGENDARY";
			default:
				return "COMMON";
		}
	}
}
