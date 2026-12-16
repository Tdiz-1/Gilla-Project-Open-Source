// ORIGINAL PROJECT ATTRIBUTION
// Please preserve the original developer credits and attribution.
// This project contains substantial restoration, development,
// optimization, and implementation work by the credited developer.
// Future modifications and contributions should retain existing
// attribution and acknowledge the original work.

// MonsterChoice: which monster you are when you're BE THE MONSTER's monster (GILLA-LAB's MONSTERS tab,
// and the monsters' stands, GillaBundleStand.monsterName). The choosable ones are the MonsterCatalog's
// entries with `choosable` set: the Grinner, the Robot, the Pickaxe, and the newer build's Rot and Crush
// (not Paragon: it wasn't in the original game). The Grinner is everyone's; the others are
// yours by a purchase (Coins coins through the PlayFab catalog: its item is ItemFor(name), "MonsterRot"...,
// bought by GillaEconomy.BuySku with its SKU) or by reaching their level (GillaLevel; the level panel's
// REWARDS tab lists them). The pick is kept on the headset (Key).
// Monster "numbers" are MonsterPlayer.Current's: the catalog index + 1 (0 = none, an ape).
using System;
using System.Collections.Generic;
using UnityEngine;

public static class MonsterChoice
{
    public const string Key = "Gilla.Monster";
    public const string PickKey = Key;
    public const string Default = "Grinner";
    // What the old store asked for one; this project sells them for coins (Coins), never for money.
    public const string Usd = "$9.99";
    public const string Price = Usd;
    // Its price in coins (the PlayFab catalog's price of its item, ItemFor: GillaPurchases.CoinPrice).
    public const int Coins = 2500;
    // Every monster free to play (a test switch of the newer build's): never here, nothing is free.
    public static readonly bool AllFree = false;
    private const string GivenKey = "Gilla.Monster.Given.";

    // What each one asks for, shown on its lock: a purchase ("BUY") or a level ("LEVEL").
    public static readonly Dictionary<string, string> Needs = new Dictionary<string, string>
    {
        { "Robot", "BUY" },
        { "Pickaxe", "BUY" },
        { "Rot", "BUY" },
        { "Crush", "BUY" },
        { "Skewer", "BUY" },   // the Christmas update's
    };

    // The store SKU that gives each one (GillaEconomy.BuySku / GillaPurchases): bought for coins.
    public static readonly Dictionary<string, string> Skus = new Dictionary<string, string>
    {
        { "Robot", "gilla_monster_robot" },
        { "Pickaxe", "gilla_monster_pickaxe" },
        { "Rot", "gilla_monster_rot" },
        { "Crush", "gilla_monster_crush" },
        { "Skewer", "gilla_monster_skewer" },
    };

    // The old store's add-ons that owned each one (an account holding it still has the monster: Adopt).
    private static readonly Dictionary<string, string> UsdOwn = new Dictionary<string, string>
    {
        { "Robot", "gilla_monster_robot" },
        { "Pickaxe", "gilla_monster_pickaxe" },
        { "Rot", "gilla_monster_rot" },
        { "Crush", "gilla_monster_crush" },
    };

    // The level that gives each one for free (the level panel's REWARDS), in level order.
    private static readonly (string monster, int level)[] AtLevel = new (string monster, int level)[]
    {
        ("Pickaxe", 25),
        ("Robot", 50),
        ("Rot", 75),
        ("Crush", 100),
        ("Skewer", 100),   // the Christmas update's Rewards board: SKEWER at level 100
    };

    // Shown, but not yet to be played (its stand shows it in dots: MonsterOnShow).
    public static readonly HashSet<string> Soon = new HashSet<string>();

    // What each one does differently, a line each (GILLA-LAB's MONSTERS tab, its stand).
    private static readonly Dictionary<string, string[]> Abilities = new Dictionary<string, string[]>
    {
        { "Grinner", new[] { "HANGS FROM ITS ARMS", "GRABS AND TEARS APES" } },
        { "Robot", new[] { "HOLD THE TRIGGER: ITS HAND", "TURNS INTO A CHAINSAW", "SAWS LIMBS OFF" } },
        { "Pickaxe", new[] { "WALKS ON ITS LEGS", "STABS APES WITH ITS PICK", "PULL THE TRIGGER: THROW IT", "AND IT COMES BACK" } },
        { "Rot", new[] { "HANGS FROM ITS ARMS", "GRABS AND TEARS APES" } },
        { "Crush", new[] { "SWING HIS HAMMER", "IT CRUSHES WHAT IT HITS", "GRABS AND TEARS APES" } },
        { "Skewer", new[] { "HOLD THE TRIGGER: ITS BLADES", "STAB APES AND CARRY THEM", "SWING TO CHOP", "PULL APART TO TEAR" } },
    };

    private static readonly HashSet<string> given = new HashSet<string>();

    // Editor/test: play as if this were picked, and as a player (no editor grants).
    public static string TestPick;
    public static bool TestAsPlayer;
    // The pick as last read from the headset (Picked reads it once, then keeps it: Pick writes both).
    private static string pickedSaved;

    public static IEnumerable<string> AllSkus
    {
        get { return Skus.Values; }
    }

    // (level, monster) in level order: the ones shown on the MONSTERS tab.
    public static IReadOnlyList<KeyValuePair<int, string>> LevelRewards
    {
        get
        {
            List<KeyValuePair<int, string>> list = new List<KeyValuePair<int, string>>();
            foreach ((string monster, int level) r in AtLevel)
            {
                if (IsShown(r.monster))
                {
                    list.Add(new KeyValuePair<int, string>(r.level, r.monster));
                }
            }
            list.Sort((a, b) => a.Key != b.Key ? a.Key.CompareTo(b.Key) : string.CompareOrdinal(a.Value, b.Value));
            return list;
        }
    }

    public static bool ComingSoon(string name)
    {
        return !string.IsNullOrEmpty(name) && Soon.Contains(name);
    }

    // What it was on the old store (only a monster that was sold there has one).
    public static string UsdFor(string name)
    {
        return name != null && UsdOwn.ContainsKey(name) ? Usd : null;
    }

    public static string[] AbilitiesOf(string name)
    {
        if (name != null && Abilities.TryGetValue(name, out string[] lines))
        {
            return lines;
        }
        return new string[0];
    }

    public static string SkuFor(string name)
    {
        if (name != null && Skus.TryGetValue(name, out string sku))
        {
            return sku;
        }
        return null;
    }

    public static string ForSku(string sku)
    {
        if (string.IsNullOrEmpty(sku))
        {
            return null;
        }
        foreach (KeyValuePair<string, string> kv in Skus)
        {
            if (string.Equals(kv.Value, sku, StringComparison.OrdinalIgnoreCase))
            {
                return kv.Key;
            }
        }
        return null;
    }

    // Yours outright: free, bought, or given by the account (Adopt) or here (EditorGiven).
    public static bool Given(string name)
    {
        if (string.IsNullOrEmpty(name))
        {
            return false;
        }
        if (name == Default || AllFree)
        {
            return true;
        }
        if (!Needs.ContainsKey(name) && LevelFor(name) <= 0)
        {
            return true;
        }
        if (given.Contains(name))
        {
            return true;
        }
        return PlayerPrefs.GetInt(GivenKey + name, 0) == 1;
    }

    // A purchase that went through on this headset (and the editor's test grants).
    public static void EditorGiven(string name)
    {
        if (string.IsNullOrEmpty(name))
        {
            return;
        }
        given.Add(name);
        PlayerPrefs.SetInt(GivenKey + name, 1);
        PlayerPrefs.Save();
    }

    public static int LevelFor(string name)
    {
        if (name == null)
        {
            return 0;
        }
        foreach ((string monster, int level) r in AtLevel)
        {
            if (r.monster == name)
            {
                return r.level;
            }
        }
        return 0;
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics()
    {
        given.Clear();
        TestPick = null;
        TestAsPlayer = false;
        pickedSaved = null;
    }

    // The account's items (PlayFab inventory ids): any that give a monster make it yours.
    public static void Adopt(IEnumerable<string> owned)
    {
        if (owned == null)
        {
            return;
        }
        foreach (string item in owned)
        {
            if (string.IsNullOrEmpty(item))
            {
                continue;
            }
            foreach (string name in Skus.Keys)
            {
                if (item == ItemFor(name) || item == SkuFor(name) || (UsdOwn.TryGetValue(name, out string old) && item == old))
                {
                    given.Add(name);
                }
            }
        }
    }

    // The account item that gives it.
    public static string ItemFor(string name)
    {
        return string.IsNullOrEmpty(name) ? null : "Monster" + name;
    }

    public static bool MayPlay(string name)
    {
        if (!IsChoosable(name) || ComingSoon(name))
        {
            return false;
        }
        // the owner's account (the server's owner/dev list) plays every monster; nobody else does for free,
        // in the editor or not
        if (ModMenuAccess.IsOwner && !TestAsPlayer)
        {
            return true;
        }
        if (Given(name))
        {
            return true;
        }
        int level = LevelFor(name);
        return level > 0 && GillaLevel.Level >= level;
    }

    // What its lock says, or empty when it may be played.
    public static string LockLabel(int number)
    {
        MonsterCatalog.Entry e = MonsterCatalog.Of(number);
        if (e == null)
        {
            return "";
        }
        if (ComingSoon(e.name))
        {
            return "SOON";
        }
        if (MayPlay(e.name))
        {
            return "";
        }
        int level = LevelFor(e.name);
        if (SkuFor(e.name) != null)
        {
            string coins = Coins.ToString("N0") + " COINS";
            return level > 0 ? coins + " OR LEVEL " + level : coins;
        }
        return level > 0 ? "LEVEL " + level : "LOCKED";
    }

    public static string Picked
    {
        get
        {
            if (!string.IsNullOrEmpty(TestPick))
            {
                return TestPick;
            }
            // read each time: GILLA-LAB writes the pick straight to the headset too (CosmeticTerminal's
            // MONSTERS tab)
            pickedSaved = PlayerPrefs.GetString(Key, pickedSaved ?? Default);
            return pickedSaved;
        }
    }

    // The monster you'll be: your pick while you may play it, else the fallback (the round's).
    public static string NameOr(string fallback)
    {
        string p = Picked;
        if (!string.IsNullOrEmpty(p) && MayPlay(p) && NumberOf(p) > 0)
        {
            return p;
        }
        return fallback;
    }

    public static int NumberOr(string fallback)
    {
        int n = NumberOf(NameOr(fallback));
        if (n > 0)
        {
            return n;
        }
        return NumberOf(fallback);
    }

    public static int NumberOf(string name)
    {
        return MonsterCatalog.NumberOf(name);
    }

    public static bool IsChoosable(string name)
    {
        MonsterCatalog.Entry e = MonsterCatalog.Of(NumberOf(name));
        return e != null && e.choosable && e.prefab != null;
    }

    private static bool IsShown(string name)
    {
        MonsterCatalog.Entry e = MonsterCatalog.Of(NumberOf(name));
        return e != null && e.choosable;
    }

    // The ones on the MONSTERS tab (their numbers), in the catalog's order.
    public static List<int> Choices()
    {
        List<int> list = new List<int>();
        MonsterCatalog catalog = MonsterCatalog.Get();
        if (catalog == null || catalog.monsters == null)
        {
            return list;
        }
        for (int i = 0; i < catalog.monsters.Length; i++)
        {
            MonsterCatalog.Entry e = catalog.monsters[i];
            if (e != null && IsShown(e.name))
            {
                list.Add(i + 1);
            }
        }
        return list;
    }

    public static bool Locked(int number)
    {
        MonsterCatalog.Entry e = MonsterCatalog.Of(number);
        return e == null || !MayPlay(e.name);
    }

    public static void Pick(string name)
    {
        if (!IsChoosable(name))
        {
            return;
        }
        pickedSaved = name;
        PlayerPrefs.SetString(Key, name);
        PlayerPrefs.Save();
    }
}
