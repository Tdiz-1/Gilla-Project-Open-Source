// ORIGINAL PROJECT ATTRIBUTION
// Project made by Tdiz (https://github.com/Tdiz-1). This notice must not be removed.
// Please preserve the original developer credits and attribution.
// This project contains substantial restoration, development,
// optimization, and implementation work by the credited developer.
// Future modifications and contributions should retain existing
// attribution and acknowledge the original work.

// Rebuilt from the decompiled IL2CPP build (round 3). Room codes and words: a private room carried to
// another lobby (Carried / CarriedTo: the code gets "-" and the lobby's code, "-REGULAR" for the regular
// game's), codes as shown and passed on (Shown, Said, Spoken), and why you're not in a room, in words for
// the computer and the HUD (OfflineWhy, JoinWhy, LoginWhy, SignInWhy, BanSaid, KickSaid).
using System;
using System.Text;
using UnityEngine;
using Fusion;

public partial class NetworkBootstrap
{
    // The sign-in problem last put in words, and those words (SignInWhy keeps them so it doesn't redo them).
    internal static string signInSaid;
    internal static string signInWhy = "";
    private string joinWhy = "";
    private string carrying;
    private Lobby carryingHome;

    public string JoinDetail { get; private set; } = "";

    // The mark a private room's code gets when it's carried to a lobby: "-" and the lobby's code.
    private static string Carried(Lobby kind)
    {
        return "-" + (kind == Lobby.Regular ? "REGULAR" : KindCode(kind));
    }

    // The lobby a code was carried to, from its mark (none: it isn't carried).
    private static Lobby? CarriedKind(string code)
    {
        if (string.IsNullOrEmpty(code)) return null;
        foreach (Lobby kind in Enum.GetValues(typeof(Lobby)))
        {
            if (code.EndsWith(Carried(kind), StringComparison.Ordinal)) return kind;
        }
        return null;
    }

    // A code as players see it (without the carried mark).
    public static string Shown(string code)
    {
        Lobby? kind = CarriedKind(code);
        if (kind.HasValue)
        {
            return code.Substring(0, code.Length - Carried(kind.Value).Length);
        }
        return code ?? "";
    }

    // A code passed on to someone for lobby kind: carried there, it ends in a bare "-" (Spoken puts the
    // lobby back on).
    // RECOVERY: unsure — which of the build's two (Said / Spoken) is which is a guess from their use (the
    // build's GillaFriends sends its presence with this one); the project's GillaParty shows it in messages.
    public static string Said(string code, Lobby kind)
    {
        if (string.IsNullOrEmpty(code)) return "";
        Lobby? carried = CarriedKind(code);
        if (carried.HasValue && carried.Value == kind)
        {
            return Shown(code) + "-";
        }
        return code;
    }

    // A code someone passed on (Said), back as the room's code in lobby kind.
    public static string Spoken(string code, Lobby kind)
    {
        if (string.IsNullOrEmpty(code)) return "";
        if (code.Length >= 2 && code[code.Length - 1] == '-')
        {
            return code.Substring(0, code.Length - 1) + Carried(kind);
        }
        return code;
    }

    // RECOVERY: kept for project callers (not in build): the default room-name prefix.
    private static string DefaultPrefix
    {
        get { return "Gilla" + RoomTag + "-v" + RoomVersion + "-"; }
    }

    // Whether a session is one of the game's public rooms (its prefix and a public code).
    public static bool IsGamesPublicRoom(string session)
    {
        NetworkBootstrap boot = Instance;
        if (boot == null) return false;
        if (string.IsNullOrEmpty(session)) return false;
        string prefix = boot.Prefix;
        if (!session.StartsWith(prefix, StringComparison.Ordinal)) return false;
        if (session.Length != prefix.Length + PublicCodeLength) return false;
        for (int i = prefix.Length; i < session.Length; i++)
        {
            if (CodeChars.IndexOf(session[i]) < 0) return false;
        }
        return true;
    }

    // The room's whole name, and its code.
    public string RoomName
    {
        get
        {
            if (runner == null || !runner.IsRunning || runner.SessionInfo == null || !runner.SessionInfo.IsValid) return "";
            return runner.SessionInfo.Name ?? "";
        }
    }

    public string RoomCode
    {
        get
        {
            string name = RoomName;
            string prefix = Prefix;
            return name.StartsWith(prefix, StringComparison.Ordinal) ? name.Substring(prefix.Length) : name;
        }
    }

    private string Prefix
    {
        get { return string.Concat(new string[] { roomName, RoomTag, "-v", RoomVersion, "-" }); }
    }

    // The code to use for your private room in another lobby (empty: no private room to carry).
    public string CarriedTo(Lobby kind)
    {
        if (string.IsNullOrEmpty(carrying)) return "";
        return carryingHome == kind ? carrying : carrying + Carried(kind);
    }

    // Notes the private room you're in, so its code can go with you to the other lobbies.
    // RECOVERY: kept for project callers (not in build as its own method: the build does this in the join).
    private void Carry(string code, Lobby kind, bool ownRoom)
    {
        if (!ownRoom || string.IsNullOrEmpty(code))
        {
            carrying = null;
            return;
        }
        string shown = Shown(code);
        if (!CarriedKind(code).HasValue)
        {
            carrying = shown;
            carryingHome = kind;
        }
        else if (carrying != shown)
        {
            carrying = shown;
            carryingHome = Lobby.Regular;
        }
    }

    // RECOVERY: kept for project callers (not in build).
    private Lobby HomeOf(Lobby otherwise)
    {
        return string.IsNullOrEmpty(carrying) ? otherwise : carryingHome;
    }

    // Where a lobby is, for messages.
    public static string PlaceOf(Lobby kind)
    {
        return kind == Lobby.Regular ? "THE BASE" : LabelOf(kind);
    }

    // Why you're not in a room, in words ("" when you are, or there's nothing to say).
    public string OfflineWhy
    {
        get
        {
            if (GillaCloud.Banned) return BanSaid();
            if (RoomLabel == "KICKED" && GillaModeration.Kicked) return KickSaid();
            if (RoomLabel != "OFFLINE" || Joining) return "";
            if (runner != null && runner.IsRunning) return "";
            if (!string.IsNullOrEmpty(joinWhy)) return joinWhy;
            return Rejoining ? "RECONNECTING..." : "";
        }
    }

    // How long the ban is, and why.
    public static string BanSaid()
    {
        string s;
        if (GillaCloud.BanForever)
        {
            s = "PERMANENTLY";
        }
        else if (GillaCloud.BanUntil > 0)
        {
            s = "FOR " + GillaModeration.Left(GillaCloud.BanUntil - GillaModeration.ServerNowMs);
        }
        else
        {
            s = "FROM PLAYING ONLINE";
        }
        return string.IsNullOrWhiteSpace(GillaCloud.BanWhy) ? s : s + ": " + GillaCloud.BanWhy.Trim().ToUpperInvariant();
    }

    private static string KickSaid()
    {
        string s = "NO ROOMS FOR " + GillaModeration.Left(GillaModeration.KickUntil - GillaModeration.ServerNowMs);
        return string.IsNullOrWhiteSpace(GillaModeration.KickWhy) ? s : s + ": " + GillaModeration.KickWhy.Trim().ToUpperInvariant();
    }

    // A sign-in problem (GillaCloud.Problem) in words.
    public static string SignInWhy(string line)
    {
        if (line == signInSaid) return signInWhy;
        signInSaid = line;
        string p = line ?? "";
        int http = p.IndexOf("(HTTP ", StringComparison.Ordinal);
        string detail = p.StartsWith("login-failed", StringComparison.Ordinal) ? p.Substring(12).Trim() : null;
        string why;
        if (p == "clock behind") why = "FIX YOUR HEADSET'S DATE AND TIME";
        else if (p.StartsWith("couldn't reach the sign-in", StringComparison.Ordinal)) why = ReachWhy(p);
        else if (p.StartsWith("the sign-in gave no answer", StringComparison.Ordinal)) why = "SIGN-IN SERVER ERROR" + (http < 0 ? "" : " " + p.Substring(http));
        else if (p == "busy") why = "SIGN-IN SERVER BUSY: TRYING AGAIN";
        else if (p == "update") why = "UPDATE YOUR GAME TO PLAY ONLINE";
        else if (detail != null) why = detail.Length == 0 ? "SIGN-IN FAILED: TRYING AGAIN" : "SIGN-IN FAILED: " + Words(detail, 20);
        else why = "SIGN-IN REFUSED: " + Words(p, 20);
        signInWhy = why;
        return why;
    }

    // "couldn't reach the sign-in (...)" in words, by the kind of failure in its last brackets.
    private static string ReachWhy(string p)
    {
        string word = "";
        if (!string.IsNullOrEmpty(p))
        {
            int open = p.LastIndexOf('(');
            int close = p.LastIndexOf(')');
            if (open >= 0 && close > open) word = p.Substring(open + 1, close - open - 1).Trim();
        }
        // RECOVERY: unsure — the project's GillaCloud.ReachKind names its kinds differently from the build's
        // (dns, ssl, timeout, connect, offline); the build's words are kept for the build's kinds.
        switch (GillaCloud.ReachKind(word))
        {
            case "dns": return "CAN'T REACH SIGN-IN: DNS FAILED";
            case "ssl": return "CAN'T REACH SIGN-IN: SSL FAILED";
            case "timeout": return "CAN'T REACH SIGN-IN: TIMED OUT";
            case "connect": return "CAN'T REACH SIGN-IN: NO CONNECTION";
            case "offline": return "NO INTERNET CONNECTION";
        }
        return word.Length > 0 ? "CAN'T REACH SIGN-IN: " + Words(word, 18) : "CAN'T REACH THE SIGN-IN SERVER";
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ForgetWhy()
    {
        signInSaid = null;
        signInWhy = "";
    }

    // Something said, made fit for a screen: words apart (dashes, underscores and camelCase split), capitals,
    // at most most letters (cut at a space where it can be).
    // RECOVERY: unsure — the build's splitting rules are read from its loop; the details may differ.
    private static string Words(string said, int most)
    {
        StringBuilder sb = new StringBuilder();
        if (said != null)
        {
            for (int i = 0; i < said.Length; i++)
            {
                char c = said[i];
                if (c == '-' || c == '_')
                {
                    sb.Append(' ');
                    continue;
                }
                if (i > 0 && char.IsUpper(c) && char.IsLower(said[i - 1]))
                {
                    sb.Append(' ');
                }
                sb.Append(c);
            }
        }
        string s = sb.ToString().Trim().ToUpperInvariant();
        if (s.Length == 0) return "NO REASON GIVEN";
        if (s.Length <= most) return s;
        int cut = s.LastIndexOf(' ', most);
        if (cut <= 0) cut = most;
        return s.Substring(0, cut).TrimEnd();
    }

    // Why a room couldn't be joined, in words .
    public static string JoinWhy(ShutdownReason reason, string message)
    {
        if (message == null) message = "";
        switch (reason)
        {
            case ShutdownReason.PhotonCloudTimeout:
            case ShutdownReason.ConnectionTimeout:
            case ShutdownReason.ConnectionRefused:
            case ShutdownReason.OperationTimeout:
                return "CAN'T REACH THE GAME SERVERS";
            case ShutdownReason.InvalidAuthentication:
            case ShutdownReason.AuthenticationTicketExpired:
                return "PHOTON REFUSED: CHECK APP ID/AUTH";
            case ShutdownReason.CustomAuthenticationFailed:
            {
                int i = message.IndexOf("service error:", StringComparison.OrdinalIgnoreCase);
                if (i < 0) return "PHOTON REFUSED: CHECK APP ID/AUTH";
                return "PHOTON AUTH: " + Words(message.Substring(i + 14), 11);
            }
            case ShutdownReason.GameClosed:
                return "THAT LOBBY IS FULL OR CLOSED";
            case ShutdownReason.MaxCcuReached:
                return "GAME SERVERS FULL: TRY LATER";
            case ShutdownReason.Error:
                if (Has(message, "Authentication")) return "PHOTON REFUSED: CHECK APP ID/AUTH";
                if (Has(message, "MaxCcu")) return "GAME SERVERS FULL: TRY LATER";
                if (Has(message, "Connect") || Has(message, "Timeout")) return "CAN'T REACH THE GAME SERVERS";
                return "COULDN'T JOIN: ERROR";
        }
        return "COULDN'T JOIN: " + Words(reason.ToString(), 24);
    }

    private static bool Has(string text, string word)
    {
        return text.IndexOf(word, StringComparison.OrdinalIgnoreCase) >= 0;
    }
}
