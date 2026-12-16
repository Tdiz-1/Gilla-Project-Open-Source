// ORIGINAL PROJECT ATTRIBUTION
// Please preserve the original developer credits and attribution.
// This project contains substantial restoration, development,
// optimization, and implementation work by the credited developer.
// Future modifications and contributions should retain existing
// attribution and acknowledge the original work.

// Reconstructed from the IL2CPP build (decompiled, not the original source).
using System;
using UnityEngine;

public static partial class ModMenuAccess
{
    public const string Item = "ModMenu";
    public const string SizeItem = "SizeMenu";
    public const string OpItem = "OPMenu";
    public const string PunchItem = "PunchMenu";
    // Owners by Meta user name: none (the original game's owner was here). Admins are the server's list now
    // (CloudScript ROOT_ADMINS / "GillaAdmins": GillaCloud.AskAdmin -> SetAdmin).
    public static readonly string[] OwnerNames = new string[0];
    private static string hand;
    private const string OwnerEquipKey = "Gilla.ModMenu.OwnerEquipped.";
    private const string EquipKey = "Gilla.ModMenu.Equipped.";

    public static string MetaUserName { get; set; }
    public static bool Granted { get; private set; }
    public static bool HasSize { get; private set; }
    public static bool HasOp { get; private set; }
    public static bool HasPunch { get; private set; }
    // The server's staff lists (GillaCloud.AskAdmin): owner or dev (the owner menu), any staff (the staff menu).
    public static bool ServerAdmin { get; private set; }
    public static bool ServerStaff { get; private set; }

    // The owner menu: only an account on the server's owner/dev list (ServerAdmin) or one that owns the
    // "ModMenu" item. Not everyone in the editor (the user, 2026-11-30: "other players have it and only my
    // playfab account should have it"): the project's shared, so the editor is just another player.
    public static bool IsOwner
    {
        get
        {
            if (ServerAdmin || Granted) return true;
            return IsOwnerName(MetaUserName);
        }
    }

    // The owner menu is on for this headset other than as the editor's testing one (an owned "ModMenu", a
    // name): the server's told, and bans an account that isn't on its admin list.
    public static bool OwnerMenuOnHeadset
    {
        get { return Granted || IsOwnerName(MetaUserName); }
    }

    // A staff menu is on for this headset other than the editor's testing owner menu: told to the server too.
    public static bool StaffMenuOnHeadset
    {
        get { return HasModerator; }
    }

    public static void SetRoles(bool ownerMenu, bool staffMenu)
    {
        if (ServerAdmin == ownerMenu && ServerStaff == staffMenu) return;
        ServerAdmin = ownerMenu;
        ServerStaff = staffMenu;
        ModMenu.AttachIfOwner();   // the owner menu, the staff menu and its stand follow
    }

    public static bool IsRealOwner
    {
        get
        {
            if (ServerAdmin) return true;
            return IsOwnerName(MetaUserName);
        }
    }

    public static ModMenu.Kind? Menu
    {
        get
        {
            if (OwnerHere) return ModMenu.Kind.Owner;
            return KindOf(BoughtOn());
        }
    }

    public static ModMenu.Kind? KindOf(string item)
    {
        if (item == "SizeMenu") return ModMenu.Kind.Size;
        if (item == "OPMenu") return ModMenu.Kind.OP;
        if (item == "PunchMenu") return ModMenu.Kind.Punch;
        if (item == TeleportItem) return ModMenu.Kind.Teleport;
        if (item == ModeratorItem) return ModMenu.Kind.Moderator;
        return null;
    }

    public static string ItemOf(string sku)
    {
        if (sku == "gilla_size_menu") return "SizeMenu";
        if (sku == "gilla_op_menu") return "OPMenu";
        if (sku == "gilla_punch_menu") return "PunchMenu";
        if (sku == "gilla_teleport_menu") return TeleportItem;
        return null;
    }

    private static string BoughtOn()
    {
        if (hand != null && Here(hand) && Equipped(hand))
        {
            return hand;
        }
        hand = null;
        string[] items = new string[] { ModeratorItem, "OPMenu", "SizeMenu", "PunchMenu", TeleportItem };
        foreach (string item in items)
        {
            if (Here(item) && Equipped(item))
            {
                hand = item;
                return item;
            }
        }
        return null;
    }

    public static bool SideBoard(ModMenu.Kind kind)
    {
        string item = ItemFor(kind);
        if (item != null)
        {
            if (OwnerHere) return OwnerEquipped(item);
            if (Here(item) && Equipped(item))
            {
                return BoughtOn() != item;
            }
        }
        return false;
    }

    public static string ItemFor(ModMenu.Kind kind)
    {
        if (kind == ModMenu.Kind.Size) return "SizeMenu";
        if (kind == ModMenu.Kind.OP) return "OPMenu";
        if (kind == ModMenu.Kind.Punch) return "PunchMenu";
        if (kind == ModMenu.Kind.Teleport) return TeleportItem;
        if (kind == ModMenu.Kind.Moderator) return ModeratorItem;
        return null;
    }

    private static bool OwnerHere { get { return IsOwner; } }
    private static bool SizeHere { get { return HasSize; } }
    private static bool OpHere { get { return HasOp; } }
    private static bool PunchHere { get { return HasPunch; } }

    private static bool Here(string item)
    {
        if (item == "SizeMenu") return SizeHere;
        if (item == "OPMenu") return OpHere;
        if (item == "PunchMenu") return PunchHere;
        if (item == TeleportItem) return TeleportHere;
        if (item == ModeratorItem) return ModeratorHere;
        return false;
    }

    public static bool HasOwnerMenu { get { return OwnerHere; } }

    public static bool OwnerEquipped(string item)
    {
        return PlayerPrefs.GetInt(OwnerEquipKey + item, 0) == 1;
    }

    public static void SetOwnerEquipped(string item, bool on)
    {
        if (!string.IsNullOrEmpty(item))
        {
            if (OwnerEquipped(item) != on)
            {
                string key = OwnerEquipKey + item;
                string word = on ? " put on" : " taken off";
                PlayerPrefs.SetInt(key, on ? 1 : 0);
                PlayerPrefs.Save();
                Debug.Log("[ModMenu] " + item + word + " beside the owner's menu");
                ModMenu.AttachIfOwner();
                return;
            }
        }
    }

    public static bool OwnerHasOp
    {
        get
        {
            if (OwnerHere) return OwnerEquipped("OPMenu");
            return false;
        }
    }

    public static bool OwnerHasSize
    {
        get
        {
            if (OwnerHere) return OwnerEquipped("SizeMenu");
            return false;
        }
    }

    public static bool OwnerHasPunch
    {
        get
        {
            if (OwnerHere) return OwnerEquipped("PunchMenu");
            return false;
        }
    }

    public static bool OwnerHas(ModMenu.Kind kind)
    {
        if (OwnerHere) return SideBoard(kind);
        return false;
    }

    public static bool Worn(string item)
    {
        if (OwnerHere) return OwnerEquipped(item);
        if (Here(item)) return Equipped(item);
        return false;
    }

    public static void SetWorn(string item, bool on)
    {
        if (OwnerHere)
        {
            SetOwnerEquipped(item, on);
            return;
        }
        SetEquipped(item, on);
    }

    public static bool Equipped(string item)
    {
        return PlayerPrefs.GetInt(EquipKey + item, 1) == 1;
    }

    public static void SetEquipped(string item, bool on)
    {
        if (!string.IsNullOrEmpty(item))
        {
            if (Equipped(item) != on)
            {
                string key = EquipKey + item;
                string word = on ? " equipped" : " unequipped";
                PlayerPrefs.SetInt(key, on ? 1 : 0);
                PlayerPrefs.Save();
                Debug.Log("[ModMenu] " + item + word);
            }
        }
        ModMenu.AttachIfOwner();
    }

    public static bool OffHere(ModMenu.Kind kind)
    {
        // The moderators' menu is for keeping every room in order, so it works in all of them.
        if (kind != ModMenu.Kind.Owner && kind != ModMenu.Kind.Moderator)
        {
            if (NetworkBootstrap.Instance != null)
            {
                return NetworkBootstrap.Instance.Kind != NetworkBootstrap.Lobby.Regular;
            }
        }
        return false;
    }

    public static bool Owns(string item)
    {
        if (string.IsNullOrEmpty(item)) return false;
        if (!OwnerHere) return Here(item);
        return true;
    }

    public static bool MenuWorksHere
    {
        get
        {
            ModMenu.Kind? menu = Menu;
            if (!menu.HasValue) return false;
            return !OffHere(menu.Value);
        }
    }

    public static void Adopt(string[] owned)
    {
        AdoptModerator(owned);
        AdoptTeleport(owned);
        bool owner = Has(owned, "ModMenu");
        bool size = Has(owned, "SizeMenu");
        bool op = Has(owned, "OPMenu");
        bool punch = Has(owned, "PunchMenu");
        if (owner == Granted && size == HasSize && op == HasOp && punch == HasPunch)
        {
            return;
        }
        Granted = owner;
        HasSize = size;
        HasOp = op;
        HasPunch = punch;
        Debug.Log(string.Concat(new string[]
        {
            "[ModMenu] the server says your account has: ",
            owner ? "owner " : "",
            size ? "size " : "",
            op ? "op " : "",
            punch ? "punch " : "",
            (!owner && !size && !op && !punch) ? "no " : "",
            "menu"
        }));
        ModMenu.AttachIfOwner();
        RestorePunching();
        if (owner)
        {
            GillaCloud.AskAdmin();   // the owner menu's on here: the server checks its admin list
        }
    }

    private static bool Has(string[] owned, string item)
    {
        if (owned == null) return false;
        return Array.IndexOf<string>(owned, item) >= 0;
    }

    private static bool IsOwnerName(string name)
    {
        if (!string.IsNullOrEmpty(name))
        {
            for (int i = 0; i < OwnerNames.Length; i++)
            {
                string owner = OwnerNames[i];
                if (!string.IsNullOrEmpty(owner))
                {
                    if (string.Equals(owner.Trim(), name.Trim(), StringComparison.OrdinalIgnoreCase))
                    {
                        return true;
                    }
                }
            }
        }
        return false;
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void Forget()
    {
        HasPunch = false;
        HasOp = false;
        HasSize = false;
        hand = null;
        Granted = false;
        ServerAdmin = false;
        ServerStaff = false;
        HasModerator = false;
        HasTeleport = false;
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void Report()
    {
        string id = NetworkBootstrap.PlayerId;
        Debug.Log(string.Format("[ModMenu] player id {0}, owner: {1}", id, IsOwner));
    }
}
