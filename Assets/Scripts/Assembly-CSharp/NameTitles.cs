// ORIGINAL PROJECT ATTRIBUTION
// Project made by Tdiz (https://github.com/Tdiz-1). This notice must not be removed.
// Please preserve the original developer credits and attribution.
// This project contains substantial restoration, development,
// optimization, and implementation work by the credited developer.
// Future modifications and contributions should retain existing
// attribution and acknowledge the original work.

// Rebuilt from the decompiled IL2CPP build (NameTitles.c.txt), not the original source.
using System;
using UnityEngine;

public static partial class NameTitles
{
    // RECOVERY: kept for project callers (not in build) - the title ids.
    public const int None = 0;
    public const int Owner = 1;
    public const int Creator = 2;
    public const int Beta = 3;
    public const int Vip = 4;
    public const int Dev = 5;
    public const int Moderator = 6;
    public const int Admin = 7;

    // The account items that give each title.
    public static readonly string[] Items = new string[] { "OwnerTag", "CreatorTag", "BetaTag", "VipTag", "DevTag", "ModeratorTag", "AdminTag" };
    private static readonly bool[] given = new bool[Items.Length];
    // Wear every title as an ordinary player would (the editor otherwise may wear them all).
    public static bool TestAsPlayer;
    public static readonly (string label, Color32 colour)[] All = new (string label, Color32 colour)[]
    {
        ("OWNER", new Color32(0xff, 0x22, 0x2c, 0xff)),
        ("CONTENT CREATOR", new Color32(0xff, 0x38, 0xc4, 0xff)),
        ("BETA", new Color32(0xbe, 0x8c, 0xff, 0xff)),
        ("VIP", new Color32(0xff, 0xc8, 0x14, 0xff)),
        ("DEV", new Color32(0x6e, 0xc3, 0xff, 0xff)),
        ("MODERATOR", new Color32(0x0d, 0xff, 0xc3, 0xff)),
        ("ADMIN", new Color32(0x8e, 0x08, 0x08, 0xff)),
    };
    private const string Key = "Gilla.Title";
    private static int worn = -1;
    public const string VipKey = "Gilla.TitleVipGiven";

    public static void Adopt(string[] owned)
    {
        for (int i = 0; i < given.Length; i++)
        {
            given[i] = owned != null && Array.IndexOf(owned, Items[i]) >= 0;
        }
        GiveVip();
        GiveModerator();
        GiveAdmin();
    }

    public static bool Given(int id)
    {
        if (id < 1 || given.Length < id)
        {
            return false;
        }
        return given[id - 1];
    }

    public static int Count
    {
        get { return All.Length; }
    }

    public static string Label(int id)
    {
        if (id < 1 || All.Length < id)
        {
            return "";
        }
        return All[id - 1].label;
    }

    public static Color32 Colour(int id)
    {
        if (id < 1 || All.Length < id)
        {
            return new Color32(255, 255, 255, 255);
        }
        return All[id - 1].colour;
    }

    public static Color32 Light(int id)
    {
        if (id == Admin)
        {
            return AdminLight;
        }
        Color32 c = Colour(id);
        return new Color32(
            (byte)(int)(c.r + (255 - c.r) * 0.62f),
            (byte)(int)(c.g + (255 - c.g) * 0.62f),
            (byte)(int)(c.b + (255 - c.b) * 0.62f),
            (byte)(int)(c.a + (255 - c.a) * 0.62f));
    }

    public static int Worn
    {
        get
        {
            if (worn < 0)
            {
                int v = PlayerPrefs.GetInt(Key, 0);
                worn = v < 0 ? 0 : Mathf.Min(v, All.Length);
            }
            return worn;
        }
    }

    public static int Shown
    {
        get
        {
            if (MayWear(Worn))
            {
                return Worn;
            }
            return 0;
        }
    }

    public static void Wear(int id)
    {
        worn = id < 0 ? 0 : Mathf.Min(id, All.Length);
        PlayerPrefs.SetInt(Key, worn);
        PlayerPrefs.Save();
    }

    public static bool MayWear(int id)
    {
        if (id < 1 || All.Length < id)
        {
            return false;
        }
        // The editor may wear every title, unless testing as an ordinary player.
        if (Application.isEditor && !TestAsPlayer)
        {
            return true;
        }
        if (Given(id))
        {
            return true;
        }
        if (OwnersWear(id))
        {
            return OwnerMenuOn() && !TestAsPlayer;
        }
        if (id == Vip)
        {
            CosmeticCatalog.Bundle b = CosmeticCatalog.BundleNamed("VIP");
            if (b == null)
            {
                return false;
            }
            return Coins.TurnCurve(b);
        }
        // OPEN SOURCE: the build also let listed Meta user names wear CREATOR; here it's only given by the server.
        return false;
    }

    // The build's ModMenuAccess.WaveKnob: the owner menu's on (the server's list says owner) or this is the editor.
    private static bool OwnerMenuOn()
    {
        return ModMenuAccess.WaveKnob;
    }

    public static bool OwnsVip
    {
        get
        {
            if (Given(Vip))
            {
                return true;
            }
            CosmeticCatalog.Bundle b = CosmeticCatalog.BundleNamed("VIP");
            if (b == null)
            {
                return false;
            }
            return Coins.TurnCurve(b);
        }
    }

    // The first time the account has VIP, its title goes on (unless one you may wear already is).
    public static void GiveVip()
    {
        if (PlayerPrefs.GetInt(VipKey, 0) == 1)
        {
            return;
        }
        if (!OwnsVip)
        {
            return;
        }
        PlayerPrefs.SetInt(VipKey, 1);
        if (Worn != 0 && MayWear(Worn))
        {
            PlayerPrefs.Save();
            return;
        }
        Wear(Vip);
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void WatchForVip()
    {
        Coins.Changed -= GiveVip;
        Coins.Changed += GiveVip;
        GiveVip();
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void Forget()
    {
        worn = -1;
        Array.Clear(given, 0, given.Length);
        TestAsPlayer = false;
    }
}
