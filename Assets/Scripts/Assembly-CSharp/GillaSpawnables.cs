// ORIGINAL PROJECT ATTRIBUTION
// Project made by Tdiz (https://github.com/Tdiz-1). This notice must not be removed.
// Please preserve the original developer credits and attribution.
// This project contains substantial restoration, development,
// optimization, and implementation work by the credited developer.
// Future modifications and contributions should retain existing
// attribution and acknowledge the original work.

// Reconstructed from the IL2CPP build (decompiled, not the original source); updated to the newer build's
// layout: the tablet (GillaTablet) and the sandbox props are serialized now, and the obsidian pickaxe, the
// tactical backpack and the Pickaxe monster's own pick (MonsterPick) are in it.
// What's made where (the bolt shop's tray, GillaBoltShop.PrefabOf; the stash, GillaStash.PrefabOf; the
// owner menu's SPAWN page): the prefabs by what they are. Resources/GillaSpawnables.
using System;
using UnityEngine;

public class GillaSpawnables : ScriptableObject
{
	public GameObject dynamite;
	public GameObject dummy;
	public GameObject egg;
	public GameObject bearTrap;
	public GameObject pickaxe;
	// The tablet: its screen's a map of the floor round it (Gilla_Item_Tablet, GillaTablet).
	public GameObject tablet;
	public GameObject woodPickaxe;
	public GameObject metalPickaxe;
	public GameObject backpack;
	// One hit to an ore, sparks flying (Gilla_Item_ObsidianPickaxe, GillaMinePick).
	public GameObject obsidianPickaxe;
	public GameObject emberPickaxe;   // from the build (the bolt shop's EMBER PICKAXE)
	// Holds 100 crystals and nuggets (Gilla_Item_TacticalBackpack, GillaBackpack).
	public GameObject tacticalBackpack;
	// The owner-only items, from the build (Gilla_Item_Glock / Pogo / Grenade / Forklift).
	public GameObject glock;
	public GameObject pogo;
	public GameObject grenade;
	public GameObject forklift;
	// The Pickaxe monster's pick, in a monster player's hand (Gilla_Item_MonsterPick: MonsterPick, a
	// fierce GillaPickaxe). Never sold, never recycled.
	public GameObject monsterPick;
	// The sandbox room's props (GillaSandboxProp prefabs, by their kind).
	public GameObject[] sandboxProps = new GameObject[0];
	private static GillaSpawnables loaded;

	// A sandbox prop's prefab by its kind (its name, without "Gilla_Prop_"/"Prop_"/"Gilla_Sandbox", case
	// aside), or null.
	public GameObject SandboxProp(string kind)
	{
		if (string.IsNullOrEmpty(kind) || sandboxProps == null)
		{
			return null;
		}
		for (int i = 0; i < sandboxProps.Length; i++)
		{
			GameObject p = sandboxProps[i];
			if (p == null)
			{
				continue;
			}
			string n = p.name;
			if (n.StartsWith("Gilla_Prop_", StringComparison.OrdinalIgnoreCase)) n = n.Substring(11);
			else if (n.StartsWith("Gilla_Sandbox", StringComparison.OrdinalIgnoreCase)) n = n.Substring(13);
			else if (n.StartsWith("Prop_", StringComparison.OrdinalIgnoreCase)) n = n.Substring(5);
			if (string.Equals(n, kind, StringComparison.OrdinalIgnoreCase) || string.Equals(p.name, kind, StringComparison.OrdinalIgnoreCase))
			{
				return p;
			}
		}
		return null;
	}

	// Everything it can make that a GillaItem is (for looking one up by its label).
	public GameObject[] Items
	{
		get
		{
			return new GameObject[]
			{
				dynamite, dummy, egg, bearTrap, pickaxe, tablet, woodPickaxe, metalPickaxe, backpack,
				obsidianPickaxe, tacticalBackpack, monsterPick,
			};
		}
	}

	public static GillaSpawnables Get()
	{
		if (loaded == null)
		{
			loaded = Resources.Load<GillaSpawnables>("GillaSpawnables");
		}
		return loaded;
	}
}
