// ORIGINAL PROJECT ATTRIBUTION
// Project made by Tdiz (https://github.com/Tdiz-1). This notice must not be removed.
// Please preserve the original developer credits and attribution.
// This project contains substantial restoration, development,
// optimization, and implementation work by the credited developer.
// Future modifications and contributions should retain existing
// attribution and acknowledge the original work.

// Rebuilt from the decompiled build (round 3).
// Who has which mod menu. The server's account answer (GillaCloud: Adopt -> NudgeDial) carries the account's owned
// list: "ModMenu" makes this account the owner (the owner menu, every page), "SizeMenu"/"OPMenu"/"PunchMenu"/
// "TeleportMenu" one bought menu each, "Moderator" the moderator's menu. In the editor the owner menu is always on
// (RowRing). Which pages the owner wears beside the owner menu, and which bought menu a player has equipped, are kept in
// PlayerPrefs ("Gilla.ModMenu.OwnerEquipped.<page>", "Gilla.ModMenu.Equipped.<item>").
// How the owner adds a moderator: the "Moderator" item goes on that player's account (PlayFab inventory / the server's
// owned list); the next account answer turns the moderator's menu on. The CloudScript's "Publish" answer
// (GillaCloud.AskAdmin -> SetRoles) also says owner / staff. OPEN SOURCE: the owner's and moderators' PlayFab ids
// are not in the code: roles come only from your server. OwnerIds / ModeratorIds stay empty.
using System;
using System.Collections.Generic;
using PlayFab;
using UnityEngine;

public static partial class ModMenuAccess
{
    // RECOVERY: kept for project callers (not in build): the item names the build writes inline.
    public const string Item = "ModMenu";
    public const string SizeItem = "SizeMenu";
    public const string OpItem = "OPMenu";
    public const string PunchItem = "PunchMenu";

    // The owner-equipped pages and equipped items as read (cached PlayerPrefs).
    private static readonly Dictionary<string, bool> tilePath;
    private static readonly Dictionary<string, bool> waveRatio;
    // The bought menu last found equipped (WeighIcon).
    private static string hand;

    // What the server's owned list says (NudgeDial).
    public static bool PulseBones { get; private set; }   // the teleport menu
    public static bool GapSpan { get; private set; }      // the size menu
    public static bool LineTempo { get; private set; }    // the owner menu ("ModMenu")
    public static bool SwayExtent { get; private set; }   // the OP menu
    public static bool BeamGap { get; private set; }      // the punch menu

    static ModMenuAccess()
    {
        tilePath = new Dictionary<string, bool>();
        waveRatio = new Dictionary<string, bool>();
    }

    // IsOwner: the owner menu's on here: the server's list has "ModMenu", or this is the editor.
    // RECOVERY: unsure — ListedOwner (a PlayFab id in OwnerIds, or the project's server staff list) is added so the
    // owner keeps the menu when no server answers with an owned list.
    public static bool RowRing
    {
        get
        {
            if (LineTempo)
            {
                return true;
            }
            // OWNER (2026-11-30): "only my playfab account should have it". The build also gave it to anyone in the editor; not here,
            // since the project is shared.
            return ListedOwner;
        }
    }

    public static bool GlowHalo
    {
        get { return RowRing; }
    }

    public static bool WaveKnob
    {
        get { return RowRing; }
    }

    public static bool LowerPalm
    {
        get { return GlowHalo; }
    }

    // OwnerInStore: off in this build.
    private static bool ArcRim
    {
        get { return false; }
    }

    // TeleportHere / SizeHere / OPHere / PunchHere.
    private static bool CellPanel
    {
        get { return PulseBones; }
    }

    private static bool StripRange
    {
        get { return GapSpan; }
    }

    private static bool LensBones
    {
        get { return SwayExtent; }
    }

    private static bool FrameBar
    {
        get { return BeamGap; }
    }

    // OwnerHasOp / OwnerHasSize / OwnerHasPunch / OwnerHasTeleport: the owner wears that page.
    public static bool UpperPanel
    {
        get { return GlowHalo && PoolCycle(OpItem); }
    }

    public static bool PulseMeter
    {
        get { return GlowHalo && PoolCycle(SizeItem); }
    }

    public static bool CueKnob
    {
        get { return GlowHalo && PoolCycle(PunchItem); }
    }

    public static bool EdgeChunk
    {
        get { return GlowHalo && PoolCycle(TeleportItem); }
    }

    // MenuWorksHere: this headset's menu isn't off in this lobby.
    public static bool WarmBeam
    {
        get
        {
            ModMenu.Kind? menu = HintStripe;
            return menu.HasValue && !PoolSpot(menu.Value);
        }
    }

    // ItemOf: the item a store sku sells.
    public static string SweepPanel(string arc)
    {
        switch (arc)
        {
            case "gilla_size_menu": return SizeItem;
            case "gilla_op_menu": return OpItem;
            case "gilla_punch_menu": return PunchItem;
            case "gilla_teleport_menu": return TeleportItem;
        }
        return null;
    }

    // OwnerEquipped: the owner wears this page beside the owner menu (off till put on).
    public static bool PoolCycle(string page)
    {
        string key = page ?? "";
        bool on;
        if (tilePath.TryGetValue(key, out on))
        {
            return on;
        }
        on = PlayerPrefs.GetInt("Gilla.ModMenu.OwnerEquipped." + key, 0) == 1;
        tilePath[key] = on;
        return on;
    }

    // Equipped: a bought menu is equipped (on till taken off; the moderator's menu off till put on).
    public static bool TintShade(string rim)
    {
        string key = rim ?? "";
        bool on;
        if (waveRatio.TryGetValue(key, out on))
        {
            return on;
        }
        on = PlayerPrefs.GetInt("Gilla.ModMenu.Equipped." + key, key == ModeratorItem ? 0 : 1) == 1;
        waveRatio[key] = on;
        return on;
    }

    // SetOwnerEquipped.
    public static void WrapSlots(string rim, bool depth)
    {
        if (string.IsNullOrEmpty(rim) || PoolCycle(rim) == depth)
        {
            return;
        }
        PlayerPrefs.SetInt("Gilla.ModMenu.OwnerEquipped." + rim, depth ? 1 : 0);
        PlayerPrefs.Save();
        tilePath[rim] = depth;
        Debug.Log("[ModMenu] " + rim + (depth ? " put on" : " taken off") + " beside the owner's menu");
        ModMenu.AttachIfOwner();
    }

    // SetEquipped.
    public static void SwapRatio(string rim, bool dot)
    {
        if (!string.IsNullOrEmpty(rim) && TintShade(rim) != dot)
        {
            PlayerPrefs.SetInt("Gilla.ModMenu.Equipped." + rim, dot ? 1 : 0);
            PlayerPrefs.Save();
            waveRatio[rim] = dot;
            Debug.Log("[ModMenu] " + rim + (dot ? " equipped" : " unequipped"));
        }
        ModMenu.AttachIfOwner();
    }

    // SetWorn: the owner puts a page on; anyone else equips a bought menu.
    public static void ThinShadow(string step, bool span)
    {
        if (GlowHalo)
        {
            WrapSlots(step, span);
            return;
        }
        SwapRatio(step, span);
    }

    // Worn.
    public static bool PullPivot(string cue)
    {
        if (GlowHalo)
        {
            return PoolCycle(cue);
        }
        return StretchBeamGauge(cue) && TintShade(cue);
    }

    // Owns: the owner owns every menu.
    public static bool FitBlur(string range)
    {
        if (string.IsNullOrEmpty(range))
        {
            return false;
        }
        if (GlowHalo)
        {
            return true;
        }
        return StretchBeamGauge(range);
    }

    // OwnerHas.
    public static bool CountPath(ModMenu.Kind weight)
    {
        if (GlowHalo)
        {
            return PlaceThumb(weight);
        }
        return false;
    }

    // SideBoard: a menu shown beside the main one: the owner's worn pages; for anyone else a bought menu that's
    // equipped but isn't the one in hand.
    public static bool PlaceThumb(ModMenu.Kind frame)
    {
        string item = SwapSwing(frame);
        if (item == null)
        {
            return false;
        }
        if (GlowHalo)
        {
            return PoolCycle(item);
        }
        if (StretchBeamGauge(item) && TintShade(item))
        {
            return WeighIcon() != item;
        }
        return false;
    }

    // OffHere: the bought menus are off outside the regular lobby; the owner's and the moderator's never are.
    public static bool PoolSpot(ModMenu.Kind layer)
    {
        if (layer == ModMenu.Kind.Owner || layer == ModMenu.Kind.Moderator)
        {
            return false;
        }
        NetworkBootstrap boot = NetworkBootstrap.Instance;
        return boot != null && boot.Kind != NetworkBootstrap.Lobby.Regular;
    }

    // ItemFor.
    public static string SwapSwing(ModMenu.Kind arc)
    {
        switch (arc)
        {
            case ModMenu.Kind.Size: return SizeItem;
            case ModMenu.Kind.OP: return OpItem;
            case ModMenu.Kind.Punch: return PunchItem;
            case ModMenu.Kind.Moderator: return ModeratorItem;
            case ModMenu.Kind.Teleport: return TeleportItem;
        }
        return null;
    }

    // KindOf.
    public static ModMenu.Kind? CacheRange(string index)
    {
        switch (index)
        {
            case SizeItem: return ModMenu.Kind.Size;
            case OpItem: return ModMenu.Kind.OP;
            case PunchItem: return ModMenu.Kind.Punch;
            case ModeratorItem: return ModMenu.Kind.Moderator;
            case TeleportItem: return ModMenu.Kind.Teleport;
        }
        return null;
    }

    // Menu: the menu this headset holds: the owner's, else the bought one in hand.
    public static ModMenu.Kind? HintStripe
    {
        get
        {
            if (GlowHalo)
            {
                return ModMenu.Kind.Owner;
            }
            return CacheRange(WeighIcon());
        }
    }

    // Here: the server's list has this menu.
    private static bool StretchBeamGauge(string rim)
    {
        switch (rim)
        {
            case SizeItem: return StripRange;
            case OpItem: return LensBones;
            case PunchItem: return FrameBar;
            case TeleportItem: return CellPanel;
            case ModeratorItem: return SlotShape;
        }
        return false;
    }

    // BoughtOn: the menu in hand: the last one while it's still had and equipped, else the first had and equipped.
    private static string WeighIcon()
    {
        if (hand != null && StretchBeamGauge(hand) && TintShade(hand))
        {
            return hand;
        }
        hand = null;
        string[] order = { OpItem, SizeItem, PunchItem, TeleportItem, ModeratorItem };
        for (int i = 0; i < order.Length; i++)
        {
            if (StretchBeamGauge(order[i]) && TintShade(order[i]))
            {
                hand = order[i];
                return hand;
            }
        }
        return null;
    }

    // Has.
    private static bool CacheSheen(string[] phase, string line)
    {
        return phase != null && Array.IndexOf(phase, line) >= 0;
    }

    // Adopt: the account's owned list as the server sent it (null: none).
    public static void NudgeDial(string[] edge)
    {
        bool owner = CacheSheen(edge, Item);
        bool size = CacheSheen(edge, SizeItem);
        bool op = CacheSheen(edge, OpItem);
        bool punch = CacheSheen(edge, PunchItem);
        bool teleport = CacheSheen(edge, TeleportItem);
        bool mod = CacheSheen(edge, ModeratorItem);
        bool changed = false;
        if (mod != LeanZone)
        {
            LeanZone = mod;
            Debug.Log("[ModMenu] the server says your account is " + (mod ? "" : "not ") + "a moderator's");
            changed = true;
        }
        if (owner != LineTempo || size != GapSpan || op != SwayExtent || punch != BeamGap || teleport != PulseBones)
        {
            LineTempo = owner;
            GapSpan = size;
            SwayExtent = op;
            BeamGap = punch;
            PulseBones = teleport;
            // The teleport menu's old flag (ModMenu.Teleport.cs) follows the build's.
            HasTeleport = teleport;
            GillaMenuPunching.Restore();
            Debug.Log(string.Concat(new string[]
            {
                "[ModMenu] the server says your account has: ",
                owner ? "owner " : "",
                size ? "size " : "",
                op ? "op " : "",
                punch ? "punch " : "",
                teleport ? "teleport " : "",
                (!owner && !size && !op && !punch && !teleport) ? "no " : "",
                "menu"
            }));
            changed = true;
        }
        if (changed)
        {
            ModMenu.AttachIfOwner();
        }
        if (owner)
        {
            // RECOVERY: kept for project callers (not in build): the project's staff list is asked for once the
            // owner menu's on (GillaCloud.AskAdmin "Publish"; answers SetRoles).
            GillaCloud.AskAdmin();
        }
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void Forget()
    {
        LeanZone = false;
        PulseBones = false;
        BeamGap = false;
        SwayExtent = false;
        GapSpan = false;
        hand = null;
        waveRatio.Clear();
        tilePath.Clear();
        // RECOVERY: kept for project callers (not in build): the project-only flags.
        HasTeleport = false;
        ServerAdmin = false;
        ServerStaff = false;
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void Report()
    {
        Debug.Log(string.Format("[ModMenu] player id {0}, owner: {1}, owner's menu in this build: {2}",
            NetworkBootstrap.PlayerId, RowRing, true));
    }

    // ---- Listed owners (not in build) ----

    // RECOVERY: kept for project callers (not in build). The owner's PlayFab id(s): the owner menu is on for them even
    // when no server answers with an owned list. Empty: only the server's list (and the editor) decide.
    public static readonly string[] OwnerIds = new string[0];

    // The project's server staff list (GillaCloud.AskAdmin "Publish": owner/dev, any staff).
    public static bool ServerAdmin { get; private set; }
    public static bool ServerStaff { get; private set; }

    // This account is a listed owner: its PlayFab id in OwnerIds, or the server's staff list says owner/dev.
    public static bool ListedOwner
    {
        get { return ServerAdmin || Lists(OwnerIds, MyId); }
    }

    // A PlayFab id the owner listed (another player's too).
    public static bool ListsOwner(string playFabId)
    {
        return Lists(OwnerIds, playFabId);
    }

    private static string MyId
    {
        get
        {
            PlayFabAuthenticationContext me = PlayFabSettings.staticPlayer;
            return me != null ? me.PlayFabId : null;
        }
    }

    private static bool Lists(string[] ids, string id)
    {
        if (ids == null || string.IsNullOrEmpty(id))
        {
            return false;
        }
        for (int i = 0; i < ids.Length; i++)
        {
            if (!string.IsNullOrEmpty(ids[i]) && string.Equals(ids[i].Trim(), id.Trim(), StringComparison.OrdinalIgnoreCase))
            {
                return true;
            }
        }
        return false;
    }

    // ---- Project callers (old names) ----

    public static bool IsOwner { get { return RowRing; } }
    public static bool IsRealOwner { get { return LineTempo || ListedOwner; } }
    public static bool Granted { get { return LineTempo; } }
    public static bool HasSize { get { return GapSpan; } }
    public static bool HasOp { get { return SwayExtent; } }
    public static bool HasPunch { get { return BeamGap; } }
    public static bool HasOwnerMenu { get { return GlowHalo; } }
    private static bool OwnerHere { get { return GlowHalo; } }
    public static bool OwnerHasOp { get { return UpperPanel; } }
    public static bool OwnerHasSize { get { return PulseMeter; } }
    public static bool OwnerHasPunch { get { return CueKnob; } }
    public static bool MenuWorksHere { get { return WarmBeam; } }
    public static ModMenu.Kind? Menu { get { return HintStripe; } }
    public static string ItemOf(string sku) { return SweepPanel(sku); }
    public static ModMenu.Kind? KindOf(string item) { return CacheRange(item); }
    public static string ItemFor(ModMenu.Kind kind) { return SwapSwing(kind); }
    public static bool OwnerEquipped(string item) { return PoolCycle(item); }
    public static void SetOwnerEquipped(string item, bool on) { WrapSlots(item, on); }
    public static bool Equipped(string item) { return TintShade(item); }
    public static void SetEquipped(string item, bool on) { SwapRatio(item, on); }
    public static void SetWorn(string item, bool on) { ThinShadow(item, on); }
    public static bool Worn(string item) { return PullPivot(item); }
    public static bool Owns(string item) { return FitBlur(item); }
    public static bool OwnerHas(ModMenu.Kind kind) { return CountPath(kind); }
    public static bool SideBoard(ModMenu.Kind kind) { return PlaceThumb(kind); }
    public static bool OffHere(ModMenu.Kind kind) { return PoolSpot(kind); }
    public static void Adopt(string[] owned) { NudgeDial(owned); }
    // RECOVERY: kept for project callers (not in build) (ModMenu.Teleport.cs).
    private static bool Has(string[] owned, string item) { return CacheSheen(owned, item); }

    // RECOVERY: kept for project callers (not in build). Told to the project's server (GillaCloud.AskAdmin).
    public static bool OwnerMenuOnHeadset
    {
        get { return LineTempo || Lists(OwnerIds, MyId); }
    }

    // RECOVERY: kept for project callers (not in build).
    public static bool StaffMenuOnHeadset
    {
        get { return LeanZone || Lists(ModeratorIds, MyId); }
    }

    // RECOVERY: kept for project callers (not in build): the project's server staff list (GillaCloud.AskAdmin).
    public static void SetRoles(bool ownerMenu, bool staffMenu)
    {
        if (ServerAdmin == ownerMenu && ServerStaff == staffMenu)
        {
            return;
        }
        ServerAdmin = ownerMenu;
        ServerStaff = staffMenu;
        ModMenu.AttachIfOwner();
    }
}
