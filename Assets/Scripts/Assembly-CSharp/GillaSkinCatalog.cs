// ORIGINAL PROJECT ATTRIBUTION
// Project made by Tdiz (https://github.com/Tdiz-1). This notice must not be removed.
// Please preserve the original developer credits and attribution.
// This project contains substantial restoration, development,
// optimization, and implementation work by the credited developer.
// Future modifications and contributions should retain existing
// attribution and acknowledge the original work.

// Rebuilt from the decompiled build.
// GillaSkinCatalog: every monster skin (Resources/GillaSkinCatalog): its id (also its PlayFab item, and the
// name of its look, Resources/gillaskins/<id>), the monster it's for (a MonsterCatalog name), the name it's
// shown by and its rarity. Eight a monster for the Crush, Grinner, Pickaxe, Robot and Rot: four Common, two
// Rare, an Epic and a Legendary (the Legendary with extra pieces). They come out of the LIMITED room's skin
// crate (GillaSkinCrate), are kept on the account (GillaMonsterSkins) and are worn by your monster when
// you're BE THE MONSTER's monster.
// Skin numbers are 1-based in the build: IndexOf gives 0 for none, Of(0) gives null.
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
		[Tooltip("Its id: its look's name in Resources/GillaSkins, and its PlayFab item.")]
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

		// Its look, loaded once (in the editor it's looked for again while it's missing).
		public GillaSkinLook Look()
		{
			if (looked && (look != null || !Application.isEditor))
			{
				return look;
			}
			looked = true;
			if (string.IsNullOrEmpty(id))
			{
				return look;
			}
			look = GillaContent.ScaleFogGroup<GillaSkinLook>("GillaSkins/" + id);
			return look;
		}
	}

	public Skin[] skins = new Skin[0];

	private static GillaSkinCatalog loaded;

	public static GillaSkinCatalog Get()
	{
		if (loaded != null)
		{
			return loaded;
		}
		loaded = GillaContent.ScaleFogGroup<GillaSkinCatalog>("GillaSkinCatalog");
		return loaded;
	}

	// The skin's number: its place in the list + 1 (0: no such skin).
	public static int IndexOf(string id)
	{
		GillaSkinCatalog c = Get();
		if (c == null || string.IsNullOrEmpty(id))
		{
			return 0;
		}
		for (int i = 0; i < c.skins.Length; i++)
		{
			Skin s = c.skins[i];
			if (s != null && s.id == id)
			{
				return i + 1;
			}
		}
		return 0;
	}

	// The skin with that number (1-based; null: none).
	public static Skin Of(int index)
	{
		GillaSkinCatalog c = Get();
		if (index < 1 || c == null || index > c.skins.Length)
		{
			return null;
		}
		return c.skins[index - 1];
	}

	public static Skin Find(string id)
	{
		return Of(IndexOf(id));
	}

	// The colour a rarity is written in.
	public static Color32 RarityColour(Rarity r)
	{
		switch (r)
		{
			case Rarity.Rare:
				return new Color32(90, 160, 255, 255);
			case Rarity.Epic:
				return new Color32(190, 100, 255, 255);
			case Rarity.Legendary:
				return new Color32(255, 180, 40, 255);
			default:
				return new Color32(200, 205, 210, 255);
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
