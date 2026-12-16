// ORIGINAL PROJECT ATTRIBUTION
// Please preserve the original developer credits and attribution.
// This project contains substantial restoration, development,
// optimization, and implementation work by the credited developer.
// Future modifications and contributions should retain existing
// attribution and acknowledge the original work.

// Restored from the shipped build's metadata (NetworkBootstrap's members; no method bodies survived).
// Room codes and words: a private room carried to another lobby (Carried / CarriedTo), codes as shown
// and said, and why you're not in a room, in words for the computer and the HUD (OfflineWhy,
// JoinWhy, LoginWhy...).
using System;
using System.Text;
using UnityEngine;
using Fusion;

public partial class NetworkBootstrap
{
    private const char CarryMark = '_';

    private string signInSaid = "";
    private string signInWhy = "";
    private static string loginWhy = "";
    private string joinWhy = "";
    private string carrying;
    private Lobby carryingHome;

    public static string LoginWhyNow { get { return loginWhy ?? ""; } }
    public static string LoginDetail { get; private set; } = "";
    public string JoinDetail { get; private set; } = "";

    // The mark a private room's code gets when it's carried to a lobby ("" for the regular game's).
    private static string Carried(Lobby kind)
    {
        switch (kind)
        {
            case Lobby.Monster: return CarryMark + "M";
            case Lobby.Splash: return CarryMark + "S";
            case Lobby.Sandbox: return CarryMark + "X";
        }
        return "";
    }

    // The lobby a code was carried to, from its mark (none: it isn't carried).
    private static Lobby? CarriedKind(string code)
    {
        if (string.IsNullOrEmpty(code) || code.Length < 3 || code[code.Length - 2] != CarryMark) return null;
        switch (code[code.Length - 1])
        {
            case 'M': return Lobby.Monster;
            case 'S': return Lobby.Splash;
            case 'X': return Lobby.Sandbox;
        }
        return null;
    }

    // A code as players see it (without the carried mark).
    public static string Shown(string code)
    {
        if (string.IsNullOrEmpty(code)) return "";
        return CarriedKind(code).HasValue ? code.Substring(0, code.Length - 2) : code;
    }

    // A code with its lobby, for messages: "ABCD (BE THE MONSTER)".
    public static string Said(string code, Lobby kind)
    {
        string shown = Shown(code);
        if (shown.Length == 0) shown = "A PUBLIC ROOM";
        return kind == Lobby.Regular ? shown : shown + " (" + LabelOf(kind) + ")";
    }

    // A code as you'd say it out loud: letter by letter, and where.
    public static string Spoken(string code, Lobby kind)
    {
        string shown = Shown(code);
        StringBuilder sb = new StringBuilder();
        for (int i = 0; i < shown.Length; i++)
        {
            if (i > 0) sb.Append(' ');
            sb.Append(shown[i]);
        }
        if (sb.Length == 0) sb.Append("A PUBLIC ROOM");
        return sb.Append(" IN ").Append(PlaceOf(kind)).ToString();
    }

    private static string DefaultPrefix
    {
        get { return "Gilla" + RoomTag + "-v" + RoomVersion + "-"; }
    }

    // Whether a session is one of the game's public rooms (its prefix and a public code).
    public static bool IsGamesPublicRoom(string session)
    {
        if (string.IsNullOrEmpty(session)) return false;
        string prefix = Instance != null ? Instance.Prefix : DefaultPrefix;
        if (!session.StartsWith(prefix, StringComparison.Ordinal)) return false;
        string code = session.Substring(prefix.Length);
        if (code.Length != PublicCodeLength) return false;
        for (int i = 0; i < code.Length; i++)
        {
            if (CodeChars.IndexOf(code[i]) < 0) return false;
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
        if (runner == null || !runner.IsRunning || IsPublicRoom) return "";
        return kind == carryingHome ? carrying : carrying + Carried(kind);
    }

    // Notes the private room you're in, so its code can go with you to the other lobbies.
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

    private Lobby HomeOf(Lobby otherwise)
    {
        return string.IsNullOrEmpty(carrying) ? otherwise : carryingHome;
    }

    public static string PlaceOf(Lobby kind)
    {
        switch (kind)
        {
            case Lobby.Monster: return "BE THE MONSTER";
            case Lobby.Splash: return "DON'T SPLASH";
            case Lobby.Sandbox: return "THE SANDBOX";
        }
        return "THE BASE";
    }

    // Why you're not in a room, in words ("" when you are).
    public string OfflineWhy
    {
        get
        {
            if (Joining) return rejoining ? "RECONNECTING..." : "JOINING...";
            if (runner != null && runner.IsRunning) return "";
            if (GillaCloud.Banned) return BanSaid();
            if (GillaModeration.Kicked) return KickSaid();
            if (Application.internetReachability == NetworkReachability.NotReachable) return "NO INTERNET";
            if (GillaIdle.Away) return "AWAY: MOVE TO COME BACK";
            if (rejoining) return "RECONNECTING SOON";
            if (RoomLabel == "NOT CONNECTED") return "NOT CONNECTED: JOIN A ROOM AT THE COMPUTER";
            if (!string.IsNullOrEmpty(joinWhy)) return joinWhy;
            string signing = SigningInWhy();
            if (signing.Length > 0) return signing;
            return "NOT IN A ROOM";
        }
    }

    // Signing in, in words (rooms don't need it here: only said while it's going wrong).
    private static string SigningInWhy()
    {
        if (GillaCloud.SignedIn || string.IsNullOrEmpty(GillaCloud.Problem)) return "";
        return SignInWhy(GillaCloud.Problem);
    }

    public static string BanSaid()
    {
        string s = "THIS ACCOUNT IS BANNED";
        if (GillaCloud.BanForever)
        {
            s += " FOR GOOD";
        }
        else if (GillaCloud.BanUntil > 0)
        {
            s += " FOR " + GillaModeration.Left(GillaCloud.BanUntil - GillaModeration.ServerNowMs);
        }
        if (!string.IsNullOrEmpty(GillaCloud.BanWhy))
        {
            s += ": " + Words(GillaCloud.BanWhy, 40);
        }
        return s;
    }

    private static string KickSaid()
    {
        string s = "A MODERATOR KICKED YOU " + (GillaModeration.KickUntil == long.MaxValue ? "FOR GOOD" : "FOR " + GillaModeration.Left(GillaModeration.KickUntil - GillaModeration.ServerNowMs));
        if (!string.IsNullOrEmpty(GillaModeration.KickWhy))
        {
            s += ": " + Words(GillaModeration.KickWhy, 40);
        }
        return s;
    }

    public static string SignInWhy(string problem)
    {
        if (string.IsNullOrEmpty(problem)) return "";
        string reach = ReachWhy(problem);
        return reach.Length > 0 ? reach : "COULDN'T SIGN IN: " + Words(problem, 30);
    }

    // A connection problem in words ("" when it isn't one).
    private static string ReachWhy(string p)
    {
        if (string.IsNullOrEmpty(p)) return "";
        if (Application.internetReachability == NetworkReachability.NotReachable) return "NO INTERNET";
        if (Has(p, "resolve") || Has(p, "dns") || Has(p, "host")) return "CAN'T FIND THE SERVER: CHECK YOUR INTERNET";
        if (Has(p, "ssl") || Has(p, "certificate") || Has(p, "tls")) return "SECURE CONNECTION FAILED: CHECK YOUR HEADSET'S DATE AND TIME";
        if (Has(p, "timeout") || Has(p, "timed out")) return "THE SERVER DIDN'T ANSWER";
        if (Has(p, "refused") || Has(p, "unreachable") || Has(p, "connection")) return "CAN'T REACH THE SERVER";
        return "";
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ForgetWhy()
    {
        loginWhy = "";
        LoginDetail = "";
    }

    // What signing in (ShiftAuth) came to; never run in this project.
    public static void NoteLogin(ShiftAuth.Outcome outcome)
    {
        if (outcome.Success)
        {
            loginWhy = "";
            LoginDetail = "";
            return;
        }
        loginWhy = LoginWhy(outcome.Kind, outcome.Error, 0, "");
        LoginDetail = outcome.Error ?? "";
    }

    public static string LoginWhy(ShiftAuth.FailKind kind, string error, long httpCode, string httpError)
    {
        switch (kind)
        {
            case ShiftAuth.FailKind.None:
                return "";
            case ShiftAuth.FailKind.Network:
                return LoginReachWhy(httpCode, string.IsNullOrEmpty(httpError) ? error : httpError);
            case ShiftAuth.FailKind.VersionMismatch:
                return "UPDATE THE GAME TO PLAY ONLINE";
            case ShiftAuth.FailKind.SecurityViolation:
                return "THE GAME COULDN'T CHECK THIS HEADSET";
            case ShiftAuth.FailKind.Banned:
                return BanSaid();
            case ShiftAuth.FailKind.AlreadyIn:
                return "YOU'RE ALREADY PLAYING ON ANOTHER HEADSET";
            case ShiftAuth.FailKind.Slow:
                return "SIGNING IN IS SLOW: TRYING AGAIN";
        }
        return Words(error, 40);
    }

    private static string LoginReachWhy(long code, string error)
    {
        if (code == 429) return "TOO MANY TRIES: WAITING A MOMENT";
        if (code == 401 || code == 403) return "SIGN-IN REFUSED";
        if (code >= 500) return "THE SERVER IS DOWN: TRYING AGAIN";
        string reach = ReachWhy(error);
        return reach.Length > 0 ? reach : "COULDN'T REACH THE SERVER";
    }

    // Something said, made fit for a screen: capitals, printable, at most most letters.
    private static string Words(string said, int most)
    {
        if (string.IsNullOrEmpty(said)) return "";
        StringBuilder sb = new StringBuilder(Mathf.Min(said.Length, most + 3));
        bool space = false;
        for (int i = 0; i < said.Length && sb.Length < most; i++)
        {
            char c = said[i];
            if (char.IsWhiteSpace(c) || char.IsControl(c))
            {
                space = sb.Length > 0;
                continue;
            }
            if (c > 126) continue;
            if (space)
            {
                sb.Append(' ');
                space = false;
            }
            sb.Append(char.ToUpperInvariant(c));
        }
        string s = sb.ToString();
        return s.Length >= most && said.Length > most ? s + "..." : s;
    }

    // Why a room couldn't be joined, in words.
    public static string JoinWhy(ShutdownReason reason, string message)
    {
        switch (reason)
        {
            case ShutdownReason.GameIsFull: return "ROOM FULL";
            case ShutdownReason.GameClosed: return "THAT ROOM IS CLOSED";
            case ShutdownReason.GameNotFound: return "NO SUCH ROOM";
            case ShutdownReason.MaxCcuReached: return "SERVER FULL: TOO MANY PLAYERS ONLINE";
            case ShutdownReason.InvalidAuthentication:
            case ShutdownReason.CustomAuthenticationFailed:
            case ShutdownReason.AuthenticationTicketExpired: return "THE ROOM SERVER REFUSED YOU";
            case ShutdownReason.PhotonCloudTimeout:
            case ShutdownReason.ConnectionTimeout:
            case ShutdownReason.OperationTimeout: return "THE ROOM SERVER DIDN'T ANSWER";
            case ShutdownReason.ConnectionRefused: return "CAN'T REACH THE ROOM SERVER";
            case ShutdownReason.InvalidRegion: return "THE ROOM SERVER'S REGION IS WRONG";
            case ShutdownReason.DisconnectedByPluginLogic: return "THE ROOM SENT YOU AWAY";
            case ShutdownReason.IncompatibleConfiguration: return "UPDATE THE GAME TO PLAY ONLINE";
        }
        string reach = ReachWhy(message);
        if (reach.Length > 0) return reach;
        string said = Words(message, 40);
        return said.Length > 0 ? said : Words(reason.ToString(), 40);
    }

    private static bool Has(string text, string word)
    {
        return !string.IsNullOrEmpty(text) && !string.IsNullOrEmpty(word) && text.IndexOf(word, StringComparison.OrdinalIgnoreCase) >= 0;
    }
}
