// ORIGINAL PROJECT ATTRIBUTION
// Please preserve the original developer credits and attribution.
// This project contains substantial restoration, development,
// optimization, and implementation work by the credited developer.
// Future modifications and contributions should retain existing
// attribution and acknowledge the original work.

// Shipped-build addition to ModMenu (its ModMenu.Moderator.cs): the moderators' menu.
// A paged board like the owner's, titled MODERATOR MENU, that walks a moderator through one call:
// pick a player in the room, what to do (mute, kick, ban, kick from this room, or lift what's on
// them), for how long, why, then a last look before it's sent. The call goes to the server, which
// checks that the caller really is a moderator and does it; the menu only asks and shows the answer.
// Nothing is done to anyone here. The menu itself only exists for accounts the server made
// moderators (ModMenuAccess.IsModerator), so for everyone else none of this runs.
using System;
using System.Collections.Generic;
using UnityEngine;
using Fusion;

public partial class ModMenu
{
    private enum ModStep
    {
        Players = 0,
        Action = 1,
        Time = 2,
        Reason = 3,
        Confirm = 4
    }

    public struct ModPlayer
    {
        public string name;
        public string account;
        public NetworkApe ape;
    }

    // How long a call lasts, in minutes (0: for good), and the reasons a moderator can give.
    private static readonly int[] ModTimes = new int[] { 10, 60, 360, 1440, 10080, 0 };
    private static readonly string[] ModReasons = new string[] { "BAD LANGUAGE", "BULLYING", "CHEATING", "SPAMMING", "BAD NAME", "TOO YOUNG" };
    // Who's in the room now (swappable for tests).
    public static Func<List<ModPlayer>> ModPlayersNow = PlayersInRoom;
    // Sends a call: (account, what, minutes, why, room, done(sent, what the server said)).
    public static Action<string, string, int, string, string, Action<bool, string>> ModSend = ModActOnServer;

    private const float ModListEvery = 1f;
    private const int ModRows = 7;      // rows on a page

    private ModStep modStep;
    private ModPlayer modWho;
    private string modWhat = "";
    private string modWhy = "";
    private string modListed = "";
    private string modRoom;
    private string modRoomCode = "";
    private int modMinutes;
    private int modFrom;
    private bool modSending;
    private float modListAt;
    private NetworkBootstrap.Lobby? game;

    // Everyone in the room but you, by name.
    private static List<ModPlayer> PlayersInRoom()
    {
        List<ModPlayer> list = new List<ModPlayer>();
        List<NetworkApe> all = NetworkApe.All;
        for (int i = 0; i < all.Count; i++)
        {
            NetworkApe ape = all[i];
            if (ape == null || ape == NetworkApe.Local) continue;
            if (ape.Object == null || !ape.Object.IsValid) continue;
            ModPlayer p;
            p.ape = ape;
            p.account = ape.AccountId ?? "";
            string name = ape.PlayerName;
            p.name = string.IsNullOrEmpty(name) ? "UNNAMED" : name.Trim().ToUpperInvariant();
            list.Add(p);
        }
        list.Sort((x, y) => string.CompareOrdinal(x.name, y.name));
        return list;
    }

    // The moderators' page: it starts on the players.
    private void ModeratorPage()
    {
        AddPage("PLAYERS");
        modStep = ModStep.Players;
        modFrom = 0;
        ModGo(ModStep.Players);
    }

    // The menu came up: a new room starts over; a pick whose player has gone starts over too.
    private void ModOpened()
    {
        NetworkBootstrap net = Net;
        string room = "";
        if (net != null && net.Runner != null && net.Runner.IsRunning && net.Runner.SessionInfo != null)
        {
            room = net.Runner.SessionInfo.Name ?? "";
        }
        if (room != modRoom)
        {
            modRoom = room;
            modRoomCode = net != null && room.Length > 0 ? net.RoomLabel : "";
            game = net != null && room.Length > 0 ? (NetworkBootstrap.Lobby?)net.Kind : null;
            modFrom = 0;
            modStep = ModStep.Players;
        }
        if (modSending)
        {
            return;
        }
        if (modStep != ModStep.Players && !StillHere(modWho))
        {
            Toast("THEY LEFT THE ROOM");
            modStep = ModStep.Players;
        }
        ModGo(modStep);
    }

    // While it's up: the players' page follows who comes and goes.
    private void ModTick()
    {
        if (modSending || pages.Count == 0)
        {
            return;
        }
        float now = Time.unscaledTime;
        if (now < modListAt + ModListEvery)
        {
            return;
        }
        modListAt = now;
        List<ModPlayer> players = ModPlayersNow != null ? ModPlayersNow() : new List<ModPlayer>();
        if (modStep == ModStep.Players)
        {
            if (Listed(players) != modListed)
            {
                ModGo(ModStep.Players);
            }
        }
        else if (!StillHere(modWho))
        {
            Toast("THEY LEFT THE ROOM");
            ModGo(ModStep.Players);
        }
    }

    // A list's names and accounts, to tell when it changes.
    private static string Listed(List<ModPlayer> players)
    {
        if (players == null || players.Count == 0)
        {
            return "";
        }
        System.Text.StringBuilder sb = new System.Text.StringBuilder();
        for (int i = 0; i < players.Count; i++)
        {
            sb.Append(players[i].name).Append('\u0001').Append(players[i].account).Append('\u0002');
        }
        return sb.ToString();
    }

    private static bool StillHere(ModPlayer who)
    {
        return who.ape != null && who.ape.Object != null && who.ape.Object.IsValid && NetworkApe.All.Contains(who.ape);
    }

    // Fills the page for a step.
    private void ModGo(ModStep step)
    {
        if (pages.Count == 0)
        {
            return;
        }
        modStep = step;
        Page p = pages[0];
        p.items.Clear();
        switch (step)
        {
            case ModStep.Players:
            {
                List<ModPlayer> players = ModPlayersNow != null ? ModPlayersNow() : new List<ModPlayer>();
                modListed = Listed(players);
                modListAt = Time.unscaledTime;
                p.title = "PICK A PLAYER";
                int per = players.Count > ModRows ? ModRows - 1 : ModRows;
                if (modFrom >= players.Count || modFrom < 0)
                {
                    modFrom = 0;
                }
                int end = Mathf.Min(players.Count, modFrom + per);
                for (int i = modFrom; i < end; i++)
                {
                    ModPlayer who = players[i];
                    Action(p, Fit(who.name), () =>
                    {
                        modWho = who;
                        modWhat = "";
                        modWhy = "";
                        modMinutes = 0;
                        ModGo(ModStep.Action);
                    }, null);
                }
                if (players.Count > per)
                {
                    int lots = (players.Count + per - 1) / per;
                    int at = modFrom / per + 1;
                    Action(p, "MORE PLAYERS", () =>
                    {
                        modFrom += per;
                        if (modFrom >= players.Count) modFrom = 0;
                        ModGo(ModStep.Players);
                    }, () => at + " / " + lots);
                }
                if (players.Count == 0)
                {
                    Setting(p, "NOBODY ELSE IS HERE", () => "", () => { });
                }
                break;
            }
            case ModStep.Action:
                p.title = Fit(modWho.name);
                Action(p, "MUTE", () => { modWhat = "mute"; ModGo(ModStep.Time); }, null);
                Action(p, "KICK", () => { modWhat = "kick"; ModGo(ModStep.Time); }, null);
                Action(p, "BAN", () => { modWhat = "ban"; ModGo(ModStep.Time); }, null);
                Action(p, "KICK FROM THIS ROOM", KickFromLobby, null);
                Action(p, "LIFT IT ALL", () => { modWhat = "clear"; modMinutes = 0; modWhy = ""; ModGo(ModStep.Confirm); }, null);
                Action(p, "BACK", () => ModGo(ModStep.Players), null);
                break;
            case ModStep.Time:
                p.title = WhatLabel(modWhat) + " FOR";
                for (int i = 0; i < ModTimes.Length; i++)
                {
                    int m = ModTimes[i];
                    Action(p, TimeLabel(m), () => { modMinutes = m; ModGo(ModStep.Reason); }, null);
                }
                Action(p, "BACK", () => ModGo(ModStep.Action), null);
                break;
            case ModStep.Reason:
                p.title = "WHY?";
                for (int i = 0; i < ModReasons.Length; i++)
                {
                    string r = ModReasons[i];
                    Action(p, r, () => { modWhy = r; ModGo(ModStep.Confirm); }, null);
                }
                Action(p, "BACK", () => ModGo(modWhat == "roomkick" ? ModStep.Action : ModStep.Time), null);
                break;
            default:
                p.title = "SEND IT?";
                Setting(p, "PLAYER", () => Fit(modWho.name), () => { });
                Setting(p, "DO", () => WhatLabel(modWhat), () => { });
                if (modWhat != "clear")
                {
                    Setting(p, "FOR", () => modWhat == "roomkick" ? "THIS ROOM" : TimeLabel(modMinutes), () => { });
                    Setting(p, "WHY", () => modWhy, () => { });
                }
                Action(p, "SEND", ModSendNow, () => modSending ? "SENDING" : "");
                Action(p, "CANCEL", () => ModGo(ModStep.Players), null);
                break;
        }
        page = 0;
        ShowPage();
    }

    // Out of this room only: no time to pick, it lasts while the room does.
    private void KickFromLobby()
    {
        modWhat = "roomkick";
        modMinutes = 0;
        if (string.IsNullOrEmpty(modRoomCode))
        {
            Toast("YOU'RE NOT IN A ROOM");
            return;
        }
        ModGo(ModStep.Reason);
    }

    private void ModSendNow()
    {
        if (modSending)
        {
            return;
        }
        if (!StillHere(modWho))
        {
            Toast("THEY LEFT THE ROOM");
            ModGo(ModStep.Players);
            return;
        }
        if (string.IsNullOrEmpty(modWho.account))
        {
            Toast("THEY HAVE NO ACCOUNT YET");
            return;
        }
        if (!ModMenuAccess.IsModerator || ModSend == null)
        {
            Toast("ONLY FOR MODERATORS");
            return;
        }
        string what = modWhat;
        ModPlayer who = modWho;
        int minutes = modMinutes;
        string room = what == "roomkick" ? modRoomCode : modRoom;
        modSending = true;
        Toast("SENDING...");
        ModSend(who.account, what, minutes, modWhy, room ?? "", (done, said) =>
        {
            modSending = false;
            if (this == null)
            {
                return;
            }
            if (done)
            {
                string line = WhatDone(what) + " " + Fit(who.name);
                if (what != "clear" && what != "roomkick")
                {
                    line += " - " + TimeLabel(minutes);
                }
                Toast(line);
                Debug.Log("[ModMenu] moderator call sent: " + what + " " + who.account + " " + minutes + " min (" + modWhy + ")");
                ModGo(ModStep.Players);
                return;
            }
            Toast(string.IsNullOrEmpty(said) ? "THE SERVER DIDN'T ANSWER" : said.ToUpperInvariant());
        });
    }

    // The server's moderation call: GillaCloud.ModAct (CloudScript "ModAct", which checks the caller and
    // says no to anyone it doesn't know as staff); with no ModAct on the server, the older "Admin" call.
    private static void ModActOnServer(string player, string action, int minutes, string reason, string room, Action<bool, string> done)
    {
        GillaCloud.ModAct(player, action, minutes, reason, room, (ok, said) =>
        {
            if (ok || said != "NO MODERATION ON THIS SERVER")
            {
                if (done != null) done(ok, said);
                return;
            }
            AdminOnServer(player, action, minutes, reason, room, done);
        });
    }

    private static void AdminOnServer(string player, string action, int minutes, string reason, string room, Action<bool, string> done)
    {
        Dictionary<string, object> args = new Dictionary<string, object>();
        args["minutes"] = minutes;
        args["reason"] = reason ?? "";
        args["room"] = room ?? "";
        args["by"] = "moderator";
        GillaCloud.Admin(action, player, args,
            reply =>
            {
                if (done == null) return;
                if (reply != null && !string.IsNullOrEmpty(reply.refused)) done(false, reply.refused);
                else done(true, "");
            },
            why =>
            {
                if (done != null) done(false, "the server didn't answer");
            });
    }

    private static string TimeLabel(int minutes)
    {
        if (minutes <= 0) return "FOR GOOD";
        if (minutes < 60) return minutes + " MIN";
        if (minutes < 1440)
        {
            int h = minutes / 60;
            return h + (h == 1 ? " HOUR" : " HOURS");
        }
        if (minutes < 10080)
        {
            int d = minutes / 1440;
            return d + (d == 1 ? " DAY" : " DAYS");
        }
        int w = minutes / 10080;
        return w + (w == 1 ? " WEEK" : " WEEKS");
    }

    private static string WhatLabel(string what)
    {
        switch (what)
        {
            case "mute": return "MUTE";
            case "kick": return "KICK";
            case "ban": return "BAN";
            case "roomkick": return "KICK FROM ROOM";
            case "clear": return "LIFT IT ALL";
        }
        return "";
    }

    private static string WhatDone(string what)
    {
        switch (what)
        {
            case "mute": return "MUTED";
            case "kick": return "KICKED";
            case "ban": return "BANNED";
            case "roomkick": return "KICKED FROM THE ROOM:";
            case "clear": return "LIFTED IT ALL FROM";
        }
        return "SENT:";
    }

    private static string Fit(string name)
    {
        if (string.IsNullOrEmpty(name)) return "UNNAMED";
        return name.Length > 18 ? name.Substring(0, 17) + "." : name;
    }

    // The line under the board: where you are in the call.
    private string ModFoot()
    {
        if (modSending)
        {
            return "SENDING TO THE SERVER...";
        }
        string room = string.IsNullOrEmpty(modRoomCode) ? "NO ROOM" : "ROOM " + modRoomCode;
        if (game.HasValue)
        {
            room += "  ·  " + NetworkBootstrap.LabelOf(game.Value);
        }
        switch (modStep)
        {
            case ModStep.Players: return "HOLD Y  ·  POKE A PLAYER  ·  " + room;
            case ModStep.Action: return "WHAT TO DO  ·  " + room;
            case ModStep.Time: return "HOW LONG  ·  " + room;
            case ModStep.Reason: return "WHY  ·  " + room;
        }
        return "CHECK IT, THEN SEND";
    }
}
