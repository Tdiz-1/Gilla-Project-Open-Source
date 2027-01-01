// ORIGINAL PROJECT ATTRIBUTION
// Project made by Tdiz (https://github.com/Tdiz-1). This notice must not be removed.
// Please preserve the original developer credits and attribution.
// This project contains substantial restoration, development,
// optimization, and implementation work by the credited developer.
// Future modifications and contributions should retain existing
// attribution and acknowledge the original work.

// Rebuilt from the decompiled IL2CPP build (cpp2il ISIL), method by method.
// MonsterChoice: which monster you are when you're BE THE MONSTER's monster (GILLA-LAB's MONSTERS tab,
// and the monsters' stands). The choosable ones are the MonsterCatalog's entries with `choosable` set.
// The Grinner is everyone's; the others are yours by their account item (Needs: "MonsterRobot"..., read
// from the PlayFab inventory by Adopt; bought for coins with the SKU, Skus) or by reaching their level
// (AtLevel, GillaLevel). The pick is kept on the headset ("Gilla.Monster").
// Monster "numbers" are MonsterPlayer.Current's: the catalog index + 1 (0 = none, an ape).
// Unreleased: monsters left out of a build (none now); TestAsBuild treats the editor as a build.
using System.Collections.Generic;
using UnityEngine;

public static class MonsterChoice
{
    // What another player's ape says about the monster it shows (NetworkApe.MonsterVouch): whether their
    // account may play it.
    public enum Vouch : byte
    {
        CantCheck = 0,
        NotKnown = 1,
        No = 2,
        Yes = 3,
    }

    private const string Key = "Gilla.Monster";
    // Its price in coins on the stands (GillaPurchases.CoinPrice).
    // RECOVERY: kept for project callers (not in build: the build's price comes from the PlayFab catalog).
    public const int Coins = 2500;

    // The account item that makes each one yours.
    private static readonly Dictionary<string, string> Needs = new Dictionary<string, string>
    {
        { "Robot", "MonsterRobot" },
        { "Pickaxe", "MonsterPickaxe" },
        { "Rot", "MonsterRot" },
        { "Crush", "MonsterCrush" },
        { "Skewer", "MonsterSkewer" },
        { "Auger", "MonsterAuger" },
        { "Grapple", "MonsterGrapple" },
        { "Brute", "MonsterBrute" },
    };

    // The store SKU that gives each one (GillaPurchases): bought for coins.
    private static readonly Dictionary<string, string> Skus = new Dictionary<string, string>
    {
        { "Robot", "gilla_monster_robot" },
        { "Rot", "gilla_monster_rot" },
        { "Crush", "gilla_monster_crush" },
        { "Pickaxe", "gilla_monster_pickaxe" },
        { "Skewer", "gilla_monster_skewer" },
        { "Auger", "gilla_monster_auger" },
        { "Grapple", "gilla_monster_grapple" },
        { "Brute", "gilla_monster_brute" },
    };

    // The level that gives each one for free (the level panel's REWARDS), in level order.
    private static readonly (string, int)[] AtLevel = new (string, int)[]
    {
        ("Robot", 20),
        ("Rot", 40),
        ("Crush", 60),
        ("Pickaxe", 80),
        ("Skewer", 100),
        ("Auger", 120),
        ("Grapple", 140),
        ("Brute", 160),
    };

    // Shown, but not yet to be played (its stand shows it in dots: MonsterOnShow).
    private static readonly HashSet<string> Soon = new HashSet<string>();
    // Left out of a build (out of the editor, or with TestAsBuild): not sold, not given, not played.
    public static readonly string[] Unreleased = new string[0];
    public static bool TestAsBuild;

    // What it was on the old store, where it's not the usual $9.99.
    private static readonly Dictionary<string, string> UsdOwn = new Dictionary<string, string>
    {
        { "Pickaxe", "$11.99" },
    };

    // What each one does differently, a line each (GILLA-LAB's MONSTERS tab, its stand).
    private static readonly Dictionary<string, string[]> Abilities = new Dictionary<string, string[]>
    {
        // RECOVERY: unsure - this first key's string slot is mis-resolved in the dump; "CHAINSAW HAND" is the Robot's.
        { "Robot", new[] { "CHAINSAW HAND" } },
        { "Pickaxe", new[] { "WALKS ON TWO LEGS", "PICKAXE FOR AN ARM" } },
        { "Rot", new[] { "BITES HEADS OFF" } },
        { "Crush", new[] { "HAMMER FOR AN ARM", "SMASHES GILLAS TO PIECES" } },
        { "Skewer", new[] { "BLADES OUT OF ITS HANDS", "RIPS GILLAS IN HALF" } },
        { "Auger", new[] { "DRILL FOR A HAND", "DRILLS RIGHT THROUGH GILLAS" } },
        { "Grapple", new[] { "GRAPPLING HOOK ARM", "REELS GILLAS IN" } },
        { "Brute", new[] { "SQUEEZES GILLAS TO BITS", "PUNCHES GILLAS APART" } },
    };

    private static (string, int)[] shownRewards;
    // The account items you hold that give a monster (Needs' values).
    private static readonly HashSet<string> given = new HashSet<string>();

    // Editor/test: play as if this were picked, and as a player (no editor grants).
    public static string TestPick;
    public static bool TestAsPlayer;
    // The pick as read from the headset once (Pick writes both).
    private static string pickedSaved;

    private static bool OutOfBuild
    {
        get { return TestAsBuild || !Application.isEditor; }
    }

    public static bool IsUnreleased(string name)
    {
        if (!OutOfBuild || string.IsNullOrEmpty(name))
        {
            return false;
        }
        return System.Array.IndexOf(Unreleased, name) >= 0;
    }

    public static bool ComingSoon(string name)
    {
        if (string.IsNullOrEmpty(name))
        {
            return false;
        }
        return Soon.Contains(name);
    }

    // What it was on the old store.
    public static string UsdFor(string name)
    {
        string usd;
        if (string.IsNullOrEmpty(name) || !UsdOwn.TryGetValue(name, out usd))
        {
            return "$9.99";
        }
        return usd;
    }

    public static string[] AbilitiesOf(string name)
    {
        string[] lines;
        if (!string.IsNullOrEmpty(name) && Abilities.TryGetValue(name, out lines))
        {
            return lines;
        }
        return new string[0];
    }

    public static string SkuFor(string name)
    {
        string sku;
        if (string.IsNullOrEmpty(name) || IsUnreleased(name) || !Skus.TryGetValue(name, out sku))
        {
            return null;
        }
        return sku;
    }

    public static IEnumerable<string> AllSkus
    {
        get
        {
            foreach (KeyValuePair<string, string> kv in Skus)
            {
                if (!IsUnreleased(kv.Key))
                {
                    yield return kv.Value;
                }
            }
        }
    }

    public static string ForSku(string sku)
    {
        foreach (KeyValuePair<string, string> kv in Skus)
        {
            if (kv.Value == sku && !IsUnreleased(kv.Key))
            {
                return kv.Key;
            }
        }
        return null;
    }

    // Yours by the account: you hold its item.
    public static bool Given(string name)
    {
        string item = ItemFor(name);
        if (item == null)
        {
            return false;
        }
        return given.Contains(item);
    }

    // A purchase that went through here (and the editor's test grants), until the account's items come.
    public static void EditorGiven(string name)
    {
        string item = ItemFor(name);
        if (item != null)
        {
            given.Add(item);
        }
    }

    // (monster, level) in level order, less any left out of this build.
    public static IReadOnlyList<(string, int)> LevelRewards
    {
        get
        {
            if (Unreleased.Length == 0 || !OutOfBuild)
            {
                return AtLevel;
            }
            if (shownRewards == null)
            {
                shownRewards = System.Array.FindAll(AtLevel, r => !IsUnreleased(r.Item1));
            }
            return shownRewards;
        }
    }

    public static int LevelFor(string name)
    {
        if (IsUnreleased(name))
        {
            return 0;
        }
        for (int i = 0; i < AtLevel.Length; i++)
        {
            if (AtLevel[i].Item1 == name)
            {
                return AtLevel[i].Item2;
            }
        }
        return 0;
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics()
    {
        TestPick = null;
        shownRewards = null;
        TestAsPlayer = false;
        TestAsBuild = false;
        given.Clear();
        pickedSaved = null;
    }

    // The account's items (the PlayFab inventory): the ones that give a monster make it yours. PlayFab's
    // reading stays as it was; with no sign-in there are no items, and only the free and level monsters
    // are yours (a missing sign-in never stops you playing).
    public static void Adopt(string[] owned)
    {
        given.Clear();
        if (owned == null)
        {
            return;
        }
        foreach (string item in Needs.Values)
        {
            if (System.Array.IndexOf(owned, item) >= 0)
            {
                given.Add(item);
            }
        }
    }

    // The account item that gives it (null for a free one).
    public static string ItemFor(string name)
    {
        string item;
        if (string.IsNullOrEmpty(name) || IsUnreleased(name) || !Needs.TryGetValue(name, out item))
        {
            return null;
        }
        return item;
    }

    public static bool MayPlay(string name)
    {
        if (ComingSoon(name) || IsUnreleased(name))
        {
            return false;
        }
        string item = ItemFor(name);
        int level = LevelFor(name);
        // free
        if (item == null && level == 0)
        {
            return true;
        }
        // the editor plays every monster (unless testing as a player)
        if (Application.isEditor && !TestAsPlayer)
        {
            return true;
        }
        if (level >= 1)
        {
            bool reached = GillaLevel.Level >= level;
            if (item == null || reached)
            {
                return reached;
            }
        }
        else if (item == null)
        {
            return false;
        }
        return given.Contains(item);
    }

    // What its lock says: the level that gives it, else LOCKED.
    public static string LockLabel(int number)
    {
        MonsterCatalog.Entry e = MonsterCatalog.Of(number);
        if (e != null)
        {
            int level = LevelFor(e.name);
            if (level >= 1 && GillaLevel.Level < level)
            {
                return "LEVEL " + level.ToString();
            }
        }
        return "LOCKED";
    }

    // Your pick while you may choose it, else null.
    public static string Picked
    {
        get
        {
            string p = TestPick;
            if (p == null)
            {
                p = pickedSaved;
                if (p == null)
                {
                    p = PlayerPrefs.GetString(Key, "");
                    pickedSaved = p;
                }
            }
            return IsChoosable(p) ? p : null;
        }
    }

    // The monster you'll be: your pick, else the fallback (the round's).
    public static string NameOr(string fallback)
    {
        string p = Picked;
        return p != null ? p : fallback;
    }

    public static int NumberOr(string fallback)
    {
        return NumberOf(NameOr(fallback));
    }

    public static int NumberOf(string name)
    {
        MonsterCatalog catalog = MonsterCatalog.Get();
        if (catalog == null || string.IsNullOrEmpty(name))
        {
            return 0;
        }
        for (int i = 0; i < catalog.monsters.Length; i++)
        {
            MonsterCatalog.Entry e = catalog.monsters[i];
            if (e != null && e.name == name)
            {
                return i + 1;
            }
        }
        return 0;
    }

    public static bool IsChoosable(string name)
    {
        return IsShown(name) && MayPlay(name);
    }

    private static bool IsShown(string name)
    {
        MonsterCatalog.Entry e = MonsterCatalog.Of(NumberOf(name));
        return e != null && e.choosable && e.prefab != null && !ComingSoon(name);
    }

    // The ones on the MONSTERS tab (their numbers), in the catalog's order.
    public static List<int> Choices()
    {
        List<int> list = new List<int>();
        MonsterCatalog catalog = MonsterCatalog.Get();
        if (catalog == null)
        {
            return list;
        }
        for (int i = 0; i < catalog.monsters.Length; i++)
        {
            MonsterCatalog.Entry e = catalog.monsters[i];
            if (e != null && e.choosable && e.prefab != null && !ComingSoon(e.name))
            {
                list.Add(i + 1);
            }
        }
        return list;
    }

    public static bool Locked(int number)
    {
        MonsterCatalog.Entry e = MonsterCatalog.Of(number);
        return e != null && !MayPlay(e.name);
    }

    public static void Pick(string name)
    {
        if (!IsChoosable(name))
        {
            return;
        }
        if (TestPick != null)
        {
            TestPick = name;
            return;
        }
        PlayerPrefs.SetString(Key, name);
        PlayerPrefs.Save();
        pickedSaved = name;
    }

    // What this headset can say about another player's monster: CantCheck when we can't read accounts at
    // all (checking: our own items read; bound: theirs to compare), NotKnown with no list, else whether
    // their items hold its item.
    public static Vouch VouchOf(string name, bool checking, bool bound, ICollection<string> list)
    {
        if (!checking)
        {
            return Vouch.CantCheck;
        }
        if (!bound || list == null)
        {
            return Vouch.NotKnown;
        }
        string item = ItemFor(name);
        if (item == null)
        {
            return Vouch.No;
        }
        return list.Contains(item) ? Vouch.Yes : Vouch.No;
    }

    // Whether another player's ape may be shown as this monster here.
    public static bool OthersMayShow(string name, bool choosable, bool owner, Vouch vouch)
    {
        if (string.IsNullOrEmpty(name))
        {
            return false;
        }
        if (owner)
        {
            return true;
        }
        // OWNER: no sign-in (kept off on purpose) - when accounts can't be checked (no sign-in), every
        // monster shows, as in the build; a missing sign-in never hides one.
        if (vouch == Vouch.CantCheck)
        {
            return true;
        }
        if (!choosable || ComingSoon(name))
        {
            return false;
        }
        if (ItemFor(name) == null && LevelFor(name) == 0)
        {
            return true;
        }
        return vouch == Vouch.Yes;
    }
}
