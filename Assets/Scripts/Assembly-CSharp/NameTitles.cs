// ORIGINAL PROJECT ATTRIBUTION
// Please preserve the original developer credits and attribution.
// This project contains substantial restoration, development,
// optimization, and implementation work by the credited developer.
// Future modifications and contributions should retain existing
// attribution and acknowledge the original work.

// Reconstructed from the IL2CPP build (decompiled, not the original source).
using System;
using UnityEngine;

public static partial class NameTitles
{
    public const int None = 0;
    public const int Owner = 1;
    public const int Creator = 2;
    public const int Beta = 3;
    public const int Vip = 4;
    public const int Dev = 5;
    public const int Moderator = 6;
    public const int Admin = 7;

    // The account items that give each title (the last two: the server's moderator item and its owner-menu grant).
    public static readonly string[] Items = new string[] { "OwnerTag", "CreatorTag", "BetaTag", "VipTag", "DevTag", "Moderator", "ModMenu" };
    private static readonly bool[] given = new bool[Items.Length];
    // The staff titles the server's roles give (GillaCloud.AskAdmin -> SetRoles): OWNER, DEV, MODERATOR, ADMIN.
    private static readonly bool[] roleGiven = new bool[Items.Length];

    public static bool IsStaff(int id)
    {
        return id == Owner || id == Dev || id == Moderator || id == Admin;
    }

    // An owner may wear every staff title; a dev DEV, an admin ADMIN, a moderator MODERATOR.
    public static void SetRoles(string[] roles)
    {
        bool owner = roles != null && Array.IndexOf(roles, "owner") >= 0;
        bool dev = roles != null && Array.IndexOf(roles, "dev") >= 0;
        bool admin = roles != null && Array.IndexOf(roles, "admin") >= 0;
        bool mod = roles != null && Array.IndexOf(roles, "moderator") >= 0;
        Array.Clear(roleGiven, 0, roleGiven.Length);
        roleGiven[Owner - 1] = owner;
        roleGiven[Dev - 1] = owner || dev;
        roleGiven[Admin - 1] = owner || admin;
        roleGiven[Moderator - 1] = owner || mod;
        GiveModerator();
        GiveAdmin();
    }
    public static bool TestAsPlayer;
    public static readonly (string label, Color32 colour)[] All = new (string label, Color32 colour)[]
    {
        ("OWNER", new Color32(0xff, 0x22, 0x2c, 0xff)),
        ("CONTENT CREATOR", new Color32(0xff, 0x38, 0xc4, 0xff)),
        ("BETA", new Color32(0xbe, 0x8c, 0xff, 0xff)),
        ("VIP", new Color32(0xff, 0xc8, 0x14, 0xff)),
        ("DEV", new Color32(0x6e, 0xc3, 0xff, 0xff)),
        ("MODERATOR", new Color32(0x3c, 0xdc, 0x6e, 0xff)),
        ("ADMIN", new Color32(0xff, 0x50, 0x1e, 0xff)),
    };
    public static readonly string[] Creators = new string[0];
    private const string Key = "Gilla.Title";
    private static int worn = -1;
    public const string VipKey = "Gilla.TitleVipGiven";

    public static void Adopt(string[] owned)
    {
        for (int i = 0; i < given.Length; i++)
        {
            // staff titles come from the server's roles only (SetRoles), never from an item
            given[i] = !IsStaff(i + 1) && owned != null && Array.IndexOf(owned, Items[i]) >= 0;
        }
        GiveVip();
    }

    public static bool Given(int id)
    {
        if (0 < id && id <= given.Length)
        {
            return given[id - 1] || roleGiven[id - 1];
        }
        return false;
    }

    public static int Count
    {
        get { return All.Length; }
    }

    public static string Label(int id)
    {
        if (0 < id && id <= All.Length)
        {
            return All[id - 1].label;
        }
        return "";
    }

    public static Color32 Colour(int id)
    {
        if (0 < id && id <= All.Length)
        {
            return All[id - 1].colour;
        }
        return new Color32(255, 255, 255, 255);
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
        if (id <= 0 || All.Length < id)
        {
            return false;
        }
        // Only what the account really has (no editor shortcut): owned tag items, VIP's bundle, the server's
        // staff roles. Other players' games check the same on the server's published list.
        if (Given(id))
        {
            return true;
        }

        if (id == Creator)
        {
            return Array.Exists(Creators, n =>
            {
                if (string.IsNullOrEmpty(n))
                {
                    return false;
                }
                return string.Equals(n.Trim(), (ModMenuAccess.MetaUserName ?? "").Trim(), StringComparison.OrdinalIgnoreCase);
            });
        }
        if (id == Vip)
        {
            CosmeticCatalog.Bundle b = CosmeticCatalog.BundleNamed("VIP");
            if (b != null)
            {
                return Coins.OwnsAll(b);
            }
            return false;
        }
        return false;
    }

    public static bool OwnsVip
    {
        get
        {
            if (Given(4))
            {
                return true;
            }
            CosmeticCatalog.Bundle b = CosmeticCatalog.BundleNamed("VIP");
            if (b != null)
            {
                return Coins.OwnsAll(b);
            }
            return false;
        }
    }

    public static void GiveVip()
    {
        if (PlayerPrefs.GetInt(VipKey, 0) != 1)
        {
            if (OwnsVip)
            {
                PlayerPrefs.SetInt(VipKey, 1);
                if (Worn != 0)
                {
                    if (MayWear(Worn))
                    {
                        PlayerPrefs.Save();
                        return;
                    }
                }
                Wear(4);
            }
        }
    }

    [RuntimeInitializeOnLoadMethod((RuntimeInitializeLoadType)0)]
    private static void WatchForVip()
    {
        Coins.Changed -= GiveVip;
        Coins.Changed += GiveVip;
        GiveVip();
    }

    [RuntimeInitializeOnLoadMethod((RuntimeInitializeLoadType)4)]
    private static void Forget()
    {
        worn = -1;
        Array.Clear(given, 0, given.Length);
        TestAsPlayer = false;
    }
}
