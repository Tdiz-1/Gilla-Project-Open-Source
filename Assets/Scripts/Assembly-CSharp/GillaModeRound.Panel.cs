// ORIGINAL PROJECT ATTRIBUTION
// Project made by Tdiz (https://github.com/Tdiz-1). This notice must not be removed.
// Please preserve the original developer credits and attribution.
// This project contains substantial restoration, development,
// optimization, and implementation work by the credited developer.
// Future modifications and contributions should retain existing
// attribution and acknowledge the original work.

// Rebuilt from the decompiled build (IL2CPP ISIL / ARM64), not the original source.
// The server panel's side of the round (GillaServerPanel is the panel itself). It works in any room that
// isn't one of the game's public rooms (PanelRoom). A VIP (GillaServerPanel.IsVip) takes it while it's
// free or its holder's gone (what 0); then only the holder (PanelBy) sets: 1 give it up, 2 the map (0 the
// vote, n map n-1), 3 the mode (0 the vote, n mode n-1), 4 the hunt's minutes (0..30), 5 pick who as a
// monster (always leaving an ape), 6 unpick who, 7 every pick off, 8 the announcer off (value 1), 9 start now.
// The networked members are in GillaModeRound.cs (the build's order).
using System.Collections.Generic;
using System.Linq;
using Fusion;
using UnityEngine;

public partial class GillaModeRound
{
    // What RPC_Panel asks for (the build's numbers; GillaServerPanel sends them).
    public const byte AskTake = 0;
    public const byte AskGiveUp = 1;
    public const byte AskMap = 2;
    public const byte AskMode = 3;
    public const byte AskMinutes = 4;
    public const byte AskPick = 5;
    public const byte AskUnpick = 6;
    public const byte AskDraw = 7;
    public const byte AskQuiet = 8;
    public const byte AskStart = 9;
    // RECOVERY: kept for project callers (not in build): GillaServerPanel.ForceTake (the owner's menu's TAKE
    // CONTROL) -- staff take the panel from whoever has it (still only where the panel works, PanelRoom).
    public const byte AskForce = 10;

    // Whether runner's room is one the panel works in: a named room that isn't one of the game's public ones.
    public static bool PanelRoom(NetworkRunner runner)
    {
        if (runner == null || !runner.IsRunning)
        {
            return false;
        }
        string room = RoomName(runner);
        if (room.Length < 1)
        {
            return false;
        }
        return !NetworkBootstrap.IsGamesPublicRoom(room);
    }

    public bool PanelOn
    {
        get { return PanelRoom(Runner); }
    }

    // The map the panel set (-1: the players vote).
    public int PanelMapNow
    {
        get
        {
            if (PanelOn && PanelMap != 0 && PanelMap <= 5)
            {
                return PanelMap - 1;
            }
            return -1;
        }
    }

    // The mode the panel set (-1: the players pick).
    public int PanelModeNow
    {
        get
        {
            if (PanelOn && PanelMode != 0 && PanelMode <= 4)
            {
                return PanelMode - 1;
            }
            return -1;
        }
    }

    // The hunt's minutes the panel set (0: the usual length).
    public int PanelMinutesNow
    {
        get
        {
            if (PanelOn && PanelMinutes >= 1 && PanelMinutes <= 30)
            {
                return PanelMinutes;
            }
            return 0;
        }
    }

    // How many in the room the panel picked as the next monsters.
    public int PanelPicked
    {
        get
        {
            if (!PanelOn)
            {
                return 0;
            }
            return PanelMonsters.Count(_get_PanelPicked_b__143_0);
        }
    }

    // Whether the panel picked p as one of the next monsters.
    public bool PanelPicks(PlayerRef p)
    {
        return PanelOn && PanelMonsters.ContainsKey(p) && InRoom(p);
    }

    // The announcer's off (the panel's ANNOUNCER button): no sonar pings, no hunt clock on the HUD.
    public bool AnnouncerOff
    {
        get { return PanelOn && PanelQuiet == 1; }
    }

    [Rpc(RpcSources.All, RpcTargets.StateAuthority)]
    public void RPC_Panel(byte what, byte value, PlayerRef who, RpcInfo info = default)
    {
        if (!PanelOn)
        {
            return;
        }
        PlayerRef from = info.Source;
        if (what == AskTake)
        {
            if (PanelBy != PlayerRef.None && InRoom(PanelBy))
            {
                return;
            }
            if (!GillaServerPanel.IsVip(Runner, from))
            {
                return;
            }
            PanelBy = from;
            return;
        }
        if (what == AskForce)
        {
            // RECOVERY: kept for project callers (not in build)
            if (StaffSender(from))
            {
                PanelBy = from;
            }
            return;
        }
        if (from != PanelBy)
        {
            return;
        }
        switch (what)
        {
            case AskGiveUp:
                PanelBy = PlayerRef.None;
                break;
            case AskMap:
                if (value <= 5) PanelMap = value;
                break;
            case AskMode:
                if (value <= 4) PanelMode = value;
                break;
            case AskMinutes:
                if (value <= 30) PanelMinutes = value;
                break;
            case AskPick:
                if (InRoom(who) && !PanelMonsters.ContainsKey(who) && PanelPicked < Runner.ActivePlayers.Count() - 1)
                {
                    PanelMonsters.Set(who, 1);
                }
                break;
            case AskUnpick:
                PanelMonsters.Remove(who);
                break;
            case AskDraw:
                PanelMonsters.Clear();
                break;
            case AskQuiet:
                if (value <= 1) PanelQuiet = value;
                break;
            case AskStart:
                StartNow();
                break;
        }
    }

    // RECOVERY: kept for project callers (not in build): whether whoever sent it is staff (the owner's menu):
    // yourself on the server's admin list, anyone else when their published list says owner or dev.
    private bool StaffSender(PlayerRef from)
    {
        if (Runner != null && from == Runner.LocalPlayer)
        {
            return GillaServerPanel.YouAreStaff;
        }
        NetworkApe ape = NetworkApe.Find(from);
        return ape != null && GillaOwned.IsStaff(ape.AccountId) == true;
    }

    private bool _get_PanelPicked_b__143_0(KeyValuePair<PlayerRef, byte> kv)
    {
        return InRoom(kv.Key);
    }
}
