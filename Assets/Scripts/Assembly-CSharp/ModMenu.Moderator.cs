// ORIGINAL PROJECT ATTRIBUTION
// Project made by Tdiz (https://github.com/Tdiz-1). This notice must not be removed.
// Please preserve the original developer credits and attribution.
// This project contains substantial restoration, development,
// optimization, and implementation work by the credited developer.
// Future modifications and contributions should retain existing
// attribution and acknowledge the original work.

// Rebuilt from the decompiled build (round 3): the moderators' menu (ModMenu's Kind.Moderator board).
// A paged board that walks a moderator through one call: pick a player in the room, what to do (mute, kick from the
// lobby, kick, ban, and for the owner ban forever / reset bolts + coins), for how long, why, then a last look before
// it's sent. The owner can also close the room's code for a while. The call goes to the server (ModSend / ModSendRaw /
// ModCloseSend, set up in ModMenu's static fields), which checks that the caller really is staff and does it; the menu
// only asks and shows the answer. Its fields (modStep, modWho, ..., ModTimes, ModSend, ...) are declared in ModMenu.cs.
using System;
using System.Collections.Generic;
using System.Text;
using Fusion;
using UnityEngine;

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
        public string account;      // their PlayFab account ("": none known)
        public string uid;          // their Photon user id, when the server takes it ("": no)
        public NetworkApe ape;
    }

    // Everyone in the room but you: by account, or by Photon user id when the server takes that.
    private static List<ModPlayer> PlayersInRoom()
    {
        List<ModPlayer> list = new List<ModPlayer>();
        foreach (NetworkApe ape in NetworkApe.All)
        {
            if (ape == null || ape.IsLocal)
            {
                continue;
            }
            string account = ape.ModerationId;
            string photon = ape.PhotonUser;
            if (string.IsNullOrEmpty(account) || account.StartsWith("uid:"))
            {
                account = "";
            }
            string uid = ServerTakesUid(photon) ? photon : "";
            if (account.Length < 1 && uid.Length < 1)
            {
                continue;
            }
            ModPlayer p;
            p.name = string.IsNullOrEmpty(ape.PlayerName) ? "PLAYER" : ape.PlayerName.ToUpperInvariant();
            p.account = account;
            p.uid = uid;
            p.ape = ape;
            list.Add(p);
        }
        list.Sort((x, y) => string.CompareOrdinal(x.name, y.name));
        return list;
    }

    // The moderators' board: one page, starting on the players.
    private void ModeratorPage()
    {
        pages.Add(new Page { title = "PLAYERS" });
        ModGo(ModStep.Players);
    }

    // The menu came up: back to the first players.
    private void ModOpened()
    {
        if (modSending)
        {
            return;
        }
        modFrom = 0;
        ModGo(ModStep.Players);
    }

    // While the players are up: once a second, follow who comes and goes.
    private void ModTick()
    {
        if (modStep != ModStep.Players || modSending || Time.unscaledTime < modListAt)
        {
            return;
        }
        modListAt = Time.unscaledTime + 1f;
        if (Listed(ModPlayersNow()) != modListed)
        {
            ModGo(ModStep.Players);
        }
    }

    // A list's accounts and ids, to tell when it changes.
    private static string Listed(List<ModPlayer> players)
    {
        StringBuilder sb = new StringBuilder();
        if (players != null)
        {
            foreach (ModPlayer p in players)
            {
                sb.Append(p.account).Append('/').Append(p.uid).Append(',');
            }
        }
        return sb.ToString();
    }

    // Fills the page for a step.
    private void ModGo(ModStep step)
    {
        modStep = step;
        if (pages == null || pages.Count == 0)
        {
            return;
        }
        Page p = pages[0];
        p.items.Clear();
        switch (step)
        {
            case ModStep.Players:
            {
                List<ModPlayer> players = ModPlayersNow();
                modListed = Listed(players);
                p.items.Add(new Item { label = "ANONYMOUS", on = () => GillaAnonymous.On, press = ToggleAnonymous });
                int per = 5;
                if (ModOwnerNow != null && ModOwnerNow())
                {
                    p.items.Add(new Item { label = "CLOSE THIS CODE", press = CloseThisCode });
                    per = 4;
                }
                if (modFrom >= players.Count)
                {
                    modFrom = 0;
                }
                p.title = players.Count > per
                    ? string.Format("PLAYERS {0}/{1}", modFrom / per + 1, (players.Count + per - 1) / per)
                    : "PLAYERS";
                for (int i = modFrom; i < Math.Min(players.Count, modFrom + per); i++)
                {
                    ModPlayer who = players[i];
                    p.items.Add(new Item
                    {
                        label = who.name,
                        press = () =>
                        {
                            modWho = who;
                            ModGo(ModStep.Action);
                        }
                    });
                }
                if (players.Count > per)
                {
                    p.items.Add(new Item
                    {
                        label = "MORE PLAYERS",
                        press = () =>
                        {
                            modFrom += per;
                            ModGo(ModStep.Players);
                        }
                    });
                }
                if (players.Count == 0)
                {
                    p.items.Add(new Item { label = "NO ONE ELSE IN YOUR ROOM", press = () => ModGo(ModStep.Players) });
                }
                break;
            }
            case ModStep.Action:
                p.title = modWho.name;
                p.items.Add(new Item { label = "MUTE", press = () => { modWhat = "mute"; ModGo(ModStep.Time); } });
                p.items.Add(new Item { label = "KICK FROM LOBBY", press = KickFromLobby });
                p.items.Add(new Item { label = "KICK", press = () => { modWhat = "kick"; ModGo(ModStep.Time); } });
                p.items.Add(new Item { label = "BAN", press = () => { modWhat = "ban"; ModGo(ModStep.Time); } });
                if (ModOwnerNow != null && ModOwnerNow())
                {
                    p.items.Add(new Item { label = "BAN FOREVER", press = () => { modWhat = "permban"; modMinutes = 0; ModGo(ModStep.Reason); } });
                    p.items.Add(new Item { label = "RESET BOLTS + COINS", press = () => { modWhat = "reset"; modMinutes = 0; ModGo(ModStep.Reason); } });
                }
                p.items.Add(new Item { label = "BACK", press = () => ModGo(ModStep.Players) });
                break;
            case ModStep.Time:
            {
                bool ban = modWhat == "ban";
                bool close = modWhat == "closecode";
                if (close)
                {
                    p.title = "CLOSE CODE " + modRoomCode;
                }
                else
                {
                    p.title = (ban ? "BAN " : modWhat == "mute" ? "MUTE " : "KICK ") + modWho.name;
                }
                ValueTuple<string, int>[] times = close ? CloseTimes : ban ? ModBanDays : ModTimes;
                for (int i = 0; i < times.Length; i++)
                {
                    int m = times[i].Item2;
                    p.items.Add(new Item { label = times[i].Item1, press = () => { modMinutes = m; ModGo(ModStep.Reason); } });
                }
                // A ban's days take the whole page: < goes back (ModBack).
                if (!ban)
                {
                    p.items.Add(new Item { label = "BACK", press = () => ModGo(close ? ModStep.Players : ModStep.Action) });
                }
                break;
            }
            case ModStep.Reason:
                p.title = "WHY?";
                for (int i = 0; i < ModReasons.Length; i++)
                {
                    string r = ModReasons[i];
                    p.items.Add(new Item { label = r, press = () => { modWhy = r; ModGo(ModStep.Confirm); } });
                }
                p.items.Add(new Item { label = "BACK", press = () => ModGo(ReasonBack) });
                break;
            case ModStep.Confirm:
                p.title = "SEND THIS?";
                if (modWhat == "closecode")
                {
                    p.items.Add(new Item { label = "CODE", value = () => modRoomCode, press = () => { } });
                }
                else
                {
                    p.items.Add(new Item { label = "PLAYER", value = () => modWho.name, press = () => { } });
                }
                if (modWhat == "lobbykick")
                {
                    p.items.Add(new Item { label = "KICK FROM", value = () => "LOBBY " + modRoomCode, press = () => { } });
                }
                else if (modWhat == "closecode")
                {
                    p.items.Add(new Item { label = "CLOSE FOR", value = () => TimeLabel(modMinutes), press = () => { } });
                }
                else if (modWhat == "permban")
                {
                    p.items.Add(new Item { label = "BAN FOR", value = () => "FOREVER", press = () => { } });
                }
                else if (modWhat == "reset")
                {
                    p.items.Add(new Item { label = "RESET", value = () => "BOLTS + COINS", press = () => { } });
                }
                else
                {
                    string label = modWhat == "mute" ? "MUTE FOR" : modWhat == "kick" ? "KICK FOR" : "BAN FOR";
                    p.items.Add(new Item { label = label, value = () => TimeLabel(modMinutes), press = () => { } });
                }
                p.items.Add(new Item { label = "WHY", value = () => modWhy, press = () => { } });
                p.items.Add(new Item { label = "SEND", press = ModSendNow });
                p.items.Add(new Item { label = "BACK", press = () => ModGo(ModStep.Reason) });
                break;
        }
        page = 0;
        ShowPage();
    }

    // ANONYMOUS: your name hidden from the room (GillaAnonymous), or back.
    private void ToggleAnonymous()
    {
        GillaAnonymous.Set(!GillaAnonymous.On);
        toast = GillaAnonymous.On ? "ANONYMOUS: YOU'RE " + GillaName.Current.ToUpper() : "BACK TO YOU";
        toastUntil = Time.unscaledTime + 2.2f;
    }

    // Out of this lobby only: no time to pick, it lasts while the lobby does.
    private void KickFromLobby()
    {
        NetworkBootstrap net = NetworkBootstrap.Instance;
        modRoom = net != null ? ModLobbyName(net) : "";
        if (modRoom.Length == 0)
        {
            toast = "YOU'RE NOT IN A LOBBY";
            toastUntil = Time.unscaledTime + 2.2f;
            return;
        }
        modRoomCode = ModLobbyCode(net);
        modWhat = "lobbykick";
        modMinutes = 0;
        ModGo(ModStep.Reason);
    }

    // The owner: the room's code closed for a while (nobody can join it by its code).
    private void CloseThisCode()
    {
        NetworkBootstrap net = NetworkBootstrap.Instance;
        string code = net != null ? ModLobbyName(net) : "";
        if (code.Length == 0)
        {
            toast = "YOU'RE NOT IN A LOBBY";
            toastUntil = Time.unscaledTime + 2.2f;
            return;
        }
        modRoomCode = GillaModeration.FoldDust(code);
        modWhat = "closecode";
        modWho = default(ModPlayer);
        ModGo(ModStep.Time);
    }

    // RECOVERY: stand-ins for NetworkBootstrap.WristDrift (the session's whole name, "" when not in one) and
    // NetworkBootstrap.BeatArea (the label shown for the room), which the project's NetworkBootstrap names RoomName
    // and RoomLabel.
    private static string ModLobbyName(NetworkBootstrap net)
    {
        return net.RoomName ?? "";
    }

    private static string ModLobbyCode(NetworkBootstrap net)
    {
        return net.RoomLabel ?? "";
    }

    // Where BACK goes from WHY?: to the actions for a call with no time, else to the times.
    private ModStep ReasonBack
    {
        get
        {
            if (modWhat == "lobbykick" || modWhat == "permban" || modWhat == "reset")
            {
                return ModStep.Action;
            }
            return ModStep.Time;
        }
    }

    // A code was just closed: everyone else in the room is told to look at their moderation again.
    private static void TellRoomClosed()
    {
        foreach (NetworkApe ape in NetworkApe.All)
        {
            if (ape == null || ape.IsLocal || ape.Object == null)
            {
                continue;
            }
            NetworkObject obj = ape.Object;
            // RECOVERY: unsure — the build checks obj.Runner and a runner call on obj (taken as "still exists").
            if (obj.Runner && obj.IsValid)
            {
                ape.RPC_Moderated(default(RpcInfo));
            }
        }
        GillaModeration.GrowBorder();
    }

    private void ModSendNow()
    {
        if (modSending)
        {
            return;
        }
        string what = modWhat;
        ModPlayer who = modWho;
        modSending = true;
        string why = modWhy;
        string room = what == "lobbykick" ? modRoom : "";
        string code = modRoomCode;
        int minutes = modMinutes;
        toast = "SENDING...";
        toastUntil = Time.unscaledTime + 2.2f;
        Action<bool, string> answered = (done, said) =>
        {
            if (this == null)
            {
                return;
            }
            modSending = false;
            string line;
            if (what == "lobbykick")
            {
                line = "KICKED " + who.name + " FROM THE LOBBY";
            }
            else if (what == "closecode")
            {
                line = "CLOSED CODE " + code + " FOR " + TimeLabel(minutes);
            }
            else if (what == "permban")
            {
                line = "BANNED " + who.name + " FOREVER";
            }
            else if (what == "reset")
            {
                line = "RESET " + who.name + "'S BOLTS + COINS";
            }
            else
            {
                string did = what == "mute" ? "MUTED " : what == "kick" ? "KICKED " : "BANNED ";
                line = did + who.name + " FOR " + TimeLabel(minutes);
            }
            string text = done ? line : said;
            Toast(text);
            Camera cam = Camera.main;
            Vector3 from = cam != null ? cam.transform.position : transform.position;
            GillaToast.Show(GillaToast.NearerHand(from), done ? "DONE" : "NOT DONE", text, !done);
            if (done)
            {
                if (what == "closecode")
                {
                    TellRoomClosed();
                }
                else if (who.ape != null && who.ape.Object != null && who.ape.Object.IsValid)
                {
                    // Tells them to look at their moderation now.
                    who.ape.RPC_Moderated(default(RpcInfo));
                }
            }
            modFrom = 0;
            ModGo(ModStep.Players);
        };
        if (what == "closecode")
        {
            ModCloseSend(code, minutes, why, answered);
            return;
        }
        ModSendTo(who.uid, who.account, what, minutes, why, room, ModSend, answered);
    }

    // Sends a call on a player: by Photon user id ("uid:...") when the server takes it, falling back to their account
    // when the server says it doesn't know that player; else by account.
    public static void ModSendTo(string uid, string account, string what, int minutes, string why, string room,
        Action<string, string, int, string, string, Action<bool, string>> send, Action<bool, string> done)
    {
        if (ServerTakesUid(uid))
        {
            ModSendRaw("uid:" + uid, what, minutes, why, room, (ok, said, refused) =>
            {
                if (!ok && refused == "bad-player" && !string.IsNullOrEmpty(account))
                {
                    send(account, what, minutes, why, room, done);
                    return;
                }
                done(ok, said);
            });
            return;
        }
        if (string.IsNullOrEmpty(account))
        {
            done(false, "NO ACCOUNT FOR THEM");
            return;
        }
        send(account, what, minutes, why, room, done);
    }

    // A Photon user id the server can act on: 6 to 20 hex digits.
    public static bool ServerTakesUid(string uid)
    {
        if (string.IsNullOrEmpty(uid) || (uint)(uid.Length - 6) > 14u)
        {
            return false;
        }
        for (int i = 0; i < uid.Length; i++)
        {
            char c = uid[i];
            bool hex = (c >= '0' && c <= '9') || (c >= 'A' && c <= 'F') || (c >= 'a' && c <= 'f');
            if (!hex)
            {
                return false;
            }
        }
        return true;
    }

    // A time as the lists name it, else "N MINUTES".
    private static string TimeLabel(int minutes)
    {
        for (int i = 0; i < ModTimes.Length; i++)
        {
            if (ModTimes[i].Item2 == minutes) return ModTimes[i].Item1;
        }
        for (int i = 0; i < ModBanDays.Length; i++)
        {
            if (ModBanDays[i].Item2 == minutes) return ModBanDays[i].Item1;
        }
        for (int i = 0; i < CloseTimes.Length; i++)
        {
            if (CloseTimes[i].Item2 == minutes) return CloseTimes[i].Item1;
        }
        return minutes.ToString() + " MINUTES";
    }

    // < on the moderators' board: a step back (false: nothing to go back to here).
    private bool ModBack()
    {
        if (modSending)
        {
            return false;
        }
        switch (modStep)
        {
            case ModStep.Action:
                ModGo(ModStep.Players);
                return true;
            case ModStep.Time:
                ModGo(modWhat == "closecode" ? ModStep.Players : ModStep.Action);
                return true;
            case ModStep.Reason:
                ModGo(ReasonBack);
                return true;
            case ModStep.Confirm:
                ModGo(ModStep.Reason);
                return true;
        }
        return false;
    }

    // The line under the board.
    private string ModFoot()
    {
        if (modSending)
        {
            return "SENDING...";
        }
        switch (modStep)
        {
            case ModStep.Players:
                return "PICK A PLAYER";
            case ModStep.Confirm:
                return "SEND IT, OR BACK";
            case ModStep.Time:
                return modWhat == "ban" ? "HOW MANY DAYS?  \u00B7  < TO GO BACK" : "HOLD Y  \u00B7  POKE A ROW";
        }
        return "HOLD Y  \u00B7  POKE A ROW";
    }
}
