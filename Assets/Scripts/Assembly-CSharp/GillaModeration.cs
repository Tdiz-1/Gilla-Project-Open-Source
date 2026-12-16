// ORIGINAL PROJECT ATTRIBUTION
// Please preserve the original developer credits and attribution.
// This project contains substantial restoration, development,
// optimization, and implementation work by the credited developer.
// Future modifications and contributions should retain existing
// attribution and acknowledge the original work.

// Reconstructed for the restored project from the shipped build's metadata (no method bodies survived).
// Your own moderation state, as the server keeps it: a mute (with its reason and end), a kick from
// rooms, a kick from one room, and rooms closed by moderators. Read now and then from your PlayFab
// account's read-only data (which only the server can write), kept on the device so a restart
// doesn't forget it, and timed against PlayFab's clock (GetTime) so a wrong device clock can't end
// it early. A mute stops your voice going out (GillaVoiceGate) and reminds you when you talk; the rest
// is said in a toast. Rooms can also be avoided for a while (full rooms, rooms that keep dropping you).
//
// Restored project ("nothing should kick or ban a normal player"): with no moderation server the
// data is never there, so none of this happens. Even when it is, kicks and closed rooms are only
// told and remembered for room picking (KeptOut); nothing here takes you out of a room. Bans stay
// GillaCloud's (PlayFab's own AccountBanned), as before; this only reminds.
using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.Text.RegularExpressions;
using UnityEngine;
using PlayFab;
using PlayFab.ClientModels;

public class GillaModeration : MonoBehaviour
{
    private const float RemindEvery = 30f;      // mute reminder while you talk
    private const float TalkLevel = 0.2f;       // mic level (0..1) counted as talking
    private const float BanRemindEvery = 120f;
    private const float CheckEvery = 120f;
    private const float TimeEvery = 900f;
    private const string SaveKey = "Gilla.Moderation.";

    private static GillaModeration instance;
    private static bool silenced;
    private static bool silencedVoice;

    public static long MuteUntil { get; private set; }
    public static string MuteWhy { get; private set; } = "";
    public static long KickUntil { get; private set; }
    public static string KickWhy { get; private set; } = "";
    public static string RoomKickFrom { get; private set; } = "";
    public static long RoomKickUntil { get; private set; }
    public static string RoomKickWhy { get; private set; } = "";

    // Whether a room may be joined: a hook for whatever picks rooms (and for tests).
    public static Func<string, bool> KeptOut = DefaultKeptOut;
    private static bool keptOutByClose;
    private static bool keptOutByAvoid;
    private static readonly Dictionary<string, float> avoided = new Dictionary<string, float>();
    private static readonly Dictionary<string, KeyValuePair<long, string>> closed = new Dictionary<string, KeyValuePair<long, string>>();
    // One closed room a line: CODE until-ms reason.
    private static readonly Regex ClosedEntry = new Regex(@"^\s*([A-Za-z0-9]{3,16})\s*[:=,\s]\s*(-?\d+|forever)\s*[:,\s]?\s*(.*)$", RegexOptions.Compiled);

    // The PlayFab account whose public data lists closed rooms. None known in this project, so no
    // list is read (and nothing is asked for).
    public static string ClosedListAccount;

    // Where things are read from: PlayFab by default, swappable for tests.
    public static Action<Action<string>, Action<string>> ReadClosed = ReadClosedFromPlayFab;
    public static Action<Action<Dictionary<string, string>>, Action<string>> Read = ReadFromPlayFab;
    public static Func<bool> Reading = DefaultReading;
    public static Action<Action<long>, Action<string>> AskTime = TimeFromPlayFab;
    public static Func<float> Loudness = DefaultLoudness;

    private bool closedAsking;
    private float nextClosed;
    private string closedLeft = "";
    private static bool synced;
    private static double serverAt;
    private static double realAt;
    private bool asking;
    private bool askingTime;
    private bool told;
    private bool banTold;
    private bool wasKicked;
    private bool kickTold;
    private float nextCheck;
    private float nextTime;
    private float toldAt = -999f;
    private float banToldAt = -999f;
    private float kickToldAt = -999f;
    private static float hammeredAt = -999f;
    private int checkMisses;
    private int timeMisses;

    private static readonly List<string> Keys = new List<string> { "MuteUntil", "MuteWhy", "KickUntil", "KickWhy", "RoomKick" };

    public static bool Silenced { get { return Still(MuteUntil); } }
    public static bool Kicked { get { return Still(KickUntil); } }

    private static bool KeptOutOfKickedRoom(string room)
    {
        if (string.IsNullOrEmpty(room) || string.IsNullOrEmpty(RoomKickFrom)) return false;
        return CodeOf(room) == CodeOf(RoomKickFrom) && Still(RoomKickUntil);
    }

    private static bool DefaultKeptOut(string room)
    {
        keptOutByClose = false;
        keptOutByAvoid = false;
        if (KeptOutOfKickedRoom(room)) return true;
        long until;
        string why;
        if (ClosedNow(CodeOf(room), out until, out why))
        {
            keptOutByClose = true;
            return true;
        }
        if (Avoided(room))
        {
            keptOutByAvoid = true;
            return true;
        }
        return false;
    }

    public static void Avoid(string room, float seconds)
    {
        if (string.IsNullOrEmpty(room) || seconds <= 0f) return;
        if (avoided.Count > 64) avoided.Clear();
        avoided[CodeOf(room)] = Time.unscaledTime + seconds;
    }

    public static bool Avoided(string room)
    {
        if (string.IsNullOrEmpty(room)) return false;
        float until;
        string code = CodeOf(room);
        if (!avoided.TryGetValue(code, out until)) return false;
        if (Time.unscaledTime < until) return true;
        avoided.Remove(code);
        return false;
    }

    public static float NextClosedRead(float now, bool first)
    {
        return now + (first ? 5f : GillaBackoff.Spread(300f, 0.2f));
    }

    // A room's code: what follows the last '-' of its name ("Gilla-v39-BCDF2" -> "BCDF2").
    public static string CodeOf(string room)
    {
        if (string.IsNullOrEmpty(room)) return "";
        int dash = room.LastIndexOf('-');
        string code = dash >= 0 ? room.Substring(dash + 1) : room;
        return code.Trim().ToUpperInvariant();
    }

    public static bool ClosedNow(string code, out long until, out string why)
    {
        until = 0;
        why = "";
        if (string.IsNullOrEmpty(code)) return false;
        KeyValuePair<long, string> c;
        if (!closed.TryGetValue(code.ToUpperInvariant(), out c)) return false;
        if (!Still(c.Key)) return false;
        until = c.Key;
        why = c.Value;
        return true;
    }

    // The closed-room list as the server publishes it (one room a line).
    public static void TakeClosed(string json)
    {
        closed.Clear();
        if (string.IsNullOrEmpty(json)) return;
        string text = json.Replace("\\n", "\n").Trim().Trim('"', '[', ']');
        string[] lines = text.Split(new[] { '\n', ';', '|' }, StringSplitOptions.RemoveEmptyEntries);
        for (int i = 0; i < lines.Length && closed.Count < 256; i++)
        {
            Match m = ClosedEntry.Match(lines[i].Trim().Trim('"', ','));
            if (!m.Success) continue;
            long until = UntilOf(m.Groups[2].Value);
            if (until <= 0) continue;
            closed[m.Groups[1].Value.ToUpperInvariant()] = new KeyValuePair<long, string>(until, m.Groups[3].Value.Trim());
        }
    }

    private static void ReadClosedFromPlayFab(Action<string> done, Action<string> failed)
    {
        if (string.IsNullOrEmpty(ClosedListAccount))
        {
            failed("no closed-room list in this build");
            return;
        }
        GetUserDataRequest request = new GetUserDataRequest();
        request.PlayFabId = ClosedListAccount;
        request.Keys = new List<string> { "Closed" };
        PlayFabClientAPI.GetUserData(request,
            r => done(ValueOf(r, "Closed")),
            e => failed(e.GenerateErrorReport()),
            null, null);
    }

    private void WatchClosed(float now)
    {
        if (closedAsking || now < nextClosed) return;
        if (string.IsNullOrEmpty(ClosedListAccount) && ReadClosed == (Action<Action<string>, Action<string>>)ReadClosedFromPlayFab)
        {
            nextClosed = float.MaxValue;   // nothing to read here: don't ask
            return;
        }
        closedAsking = true;
        ReadClosed(json =>
        {
            closedAsking = false;
            TakeClosed(json);
            nextClosed = NextClosedRead(Time.unscaledTime, false);
        },
        why =>
        {
            closedAsking = false;
            closedLeft = why ?? "";
            nextClosed = Time.unscaledTime + GillaBackoff.Spread(600f, 0.2f);
        });
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void Forget()
    {
        instance = null;
        silenced = false;
        silencedVoice = false;
        MuteUntil = 0;
        MuteWhy = "";
        KickUntil = 0;
        KickWhy = "";
        RoomKickFrom = "";
        RoomKickUntil = 0;
        RoomKickWhy = "";
        KeptOut = DefaultKeptOut;
        avoided.Clear();
        closed.Clear();
        ReadClosed = ReadClosedFromPlayFab;
        Read = ReadFromPlayFab;
        AskTime = TimeFromPlayFab;
        Reading = DefaultReading;
        Loudness = DefaultLoudness;
        synced = false;
        serverAt = 0;
        realAt = 0;
        hammeredAt = -999f;
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void Boot()
    {
        if (instance != null) return;
        GameObject go = new GameObject("GillaModeration");
        DontDestroyOnLoad(go);
        instance = go.AddComponent<GillaModeration>();
        LoadSaved();
    }

    private static bool DefaultReading()
    {
        return PlayFabSettings.staticPlayer != null && PlayFabSettings.staticPlayer.IsClientLoggedIn();
    }

    private static float DefaultLoudness()
    {
        NetworkBootstrap boot = NetworkBootstrap.Instance;
        return boot != null && boot.mic != null ? boot.mic.Level : 0f;
    }

    // PlayFab says we're asking too often: everything here waits a while.
    public static void Hammered()
    {
        hammeredAt = Time.unscaledTime;
        if (instance != null)
        {
            instance.nextCheck = Mathf.Max(instance.nextCheck, hammeredAt + 300f);
            instance.nextTime = Mathf.Max(instance.nextTime, hammeredAt + 300f);
        }
    }

    // Told, not done: a kick from a room only keeps that room off the list of rooms to join again.
    private IEnumerator KickSoon(string room)
    {
        yield return new WaitForSecondsRealtime(2f);
        TellRoomKick("TAKEN OUT OF THIS ROOM");
        Debug.Log("[GillaModeration] a moderator kick from '" + room + "' is on your account (not enforced in this build)");
    }

    // Now in ms since 1970, by PlayFab's clock when we have it.
    public static long ServerNowMs
    {
        get
        {
            if (synced) return (long)(serverAt + (Time.realtimeSinceStartupAsDouble - realAt) * 1000.0);
            return DateTimeOffset.UtcNow.ToUnixTimeMilliseconds();
        }
    }

    public static bool ClockSynced { get { return synced; } }

    public static bool Over(long until)
    {
        if (until <= 0) return true;
        if (until == long.MaxValue) return false;
        return ServerNowMs >= until;
    }

    public static bool Still(long until)
    {
        return until > 0 && !Over(until);
    }

    // "forever", ms or s since 1970, or a date: to ms since 1970 (0 = none).
    public static long UntilOf(string value)
    {
        if (string.IsNullOrEmpty(value)) return 0;
        string v = value.Trim().Trim('"');
        if (v.Length == 0 || v == "0") return 0;
        if (string.Equals(v, "forever", StringComparison.OrdinalIgnoreCase) || v == "-1") return long.MaxValue;
        long n;
        if (long.TryParse(v, NumberStyles.Integer, CultureInfo.InvariantCulture, out n))
        {
            if (n <= 0) return 0;
            return n < 100000000000L ? n * 1000L : n;   // seconds or ms
        }
        DateTimeOffset at;
        if (DateTimeOffset.TryParse(v, CultureInfo.InvariantCulture, DateTimeStyles.AssumeUniversal, out at))
        {
            return at.ToUnixTimeMilliseconds();
        }
        return 0;
    }

    public static void CheckNow()
    {
        if (instance != null) instance.nextCheck = 0f;
    }

    public static void TakeMute(long until, string why)
    {
        if (until == MuteUntil && (why ?? "") == MuteWhy) return;
        bool was = Silenced;
        MuteUntil = until;
        MuteWhy = why ?? "";
        Save();
        if (!was && Silenced)
        {
            Debug.Log("[GillaModeration] muted: " + Left(MuteUntil - ServerNowMs) + (MuteWhy.Length > 0 ? " (" + MuteWhy + ")" : ""));
            if (instance != null) instance.told = false;
        }
    }

    public static void ResyncClock()
    {
        if (instance != null) instance.nextTime = 0f;
    }

    public static void LoadSaved()
    {
        MuteUntil = UntilOf(PlayerPrefs.GetString(SaveKey + "MuteUntil", ""));
        MuteWhy = PlayerPrefs.GetString(SaveKey + "MuteWhy", "");
        KickUntil = UntilOf(PlayerPrefs.GetString(SaveKey + "KickUntil", ""));
        KickWhy = PlayerPrefs.GetString(SaveKey + "KickWhy", "");
        RoomKickFrom = PlayerPrefs.GetString(SaveKey + "RoomKickFrom", "");
        RoomKickUntil = UntilOf(PlayerPrefs.GetString(SaveKey + "RoomKickUntil", ""));
        RoomKickWhy = PlayerPrefs.GetString(SaveKey + "RoomKickWhy", "");
    }

    private static void Save()
    {
        PlayerPrefs.SetString(SaveKey + "MuteUntil", MuteUntil > 0 ? MuteUntil.ToString(CultureInfo.InvariantCulture) : "");
        PlayerPrefs.SetString(SaveKey + "MuteWhy", MuteWhy ?? "");
        PlayerPrefs.Save();
    }

    private static void SaveKick()
    {
        PlayerPrefs.SetString(SaveKey + "KickUntil", KickUntil > 0 ? KickUntil.ToString(CultureInfo.InvariantCulture) : "");
        PlayerPrefs.SetString(SaveKey + "KickWhy", KickWhy ?? "");
        PlayerPrefs.Save();
    }

    private static void SaveRoomKick()
    {
        PlayerPrefs.SetString(SaveKey + "RoomKickFrom", RoomKickFrom ?? "");
        PlayerPrefs.SetString(SaveKey + "RoomKickUntil", RoomKickUntil > 0 ? RoomKickUntil.ToString(CultureInfo.InvariantCulture) : "");
        PlayerPrefs.SetString(SaveKey + "RoomKickWhy", RoomKickWhy ?? "");
        PlayerPrefs.Save();
    }

    private void Update()
    {
        float now = Time.unscaledTime;
        bool reading = false;
        try { reading = Reading != null && Reading(); } catch (Exception) { }
        if (reading)
        {
            if (!askingTime && now >= nextTime) SyncClock();
            if (!asking && now >= nextCheck) Check();
            WatchClosed(now);
        }

        bool mute = Silenced;
        if (mute != silenced)
        {
            silenced = mute;
            if (!mute)
            {
                told = false;
                Debug.Log("[GillaModeration] your mute is over");
            }
        }
        Voice(mute);
        if (mute) Tell();
        TellBan();
        TellKick();
    }

    // While muted your voice doesn't go out: GillaVoiceGate (on the recorder) drops its frames. The
    // recorder itself keeps transmitting, so the level meter (your mouth) and the "you're muted" reminder
    // still work. Transmit is only put back if something here had turned it off before.
    private static void Voice(bool mute)
    {
        if (mute || !silencedVoice) return;
        silencedVoice = false;
        NetworkBootstrap boot = NetworkBootstrap.Instance;
        if (boot != null && boot.voice != null) boot.voice.TransmitEnabled = true;
    }

    private void Tell()
    {
        float loud = 0f;
        try { loud = Loudness != null ? Loudness() : 0f; } catch (Exception) { }
        float now = Time.unscaledTime;
        if (told && (loud < TalkLevel || now - toldAt < RemindEvery)) return;
        told = true;
        toldAt = now;
        string line = MuteUntil == long.MaxValue ? "NOBODY CAN HEAR YOU" : "NOBODY CAN HEAR YOU FOR " + Left(MuteUntil - ServerNowMs);
        GillaToast.Show(1, "YOU ARE MUTED", MuteWhy.Length > 0 ? line + ": " + MuteWhy.ToUpperInvariant() : line, true);
    }

    private void TellBan()
    {
        if (!GillaCloud.Banned)
        {
            banTold = false;
            return;
        }
        float now = Time.unscaledTime;
        if (banTold && now - banToldAt < BanRemindEvery) return;
        banTold = true;
        banToldAt = now;
        GillaToast.Show(1, "THIS ACCOUNT IS BANNED", "YOU CAN'T JOIN ROOMS", true);
    }

    private void TellKick()
    {
        bool kicked = Kicked;
        if (kicked != wasKicked)
        {
            wasKicked = kicked;
            kickTold = false;
        }
        if (!kicked || kickTold) return;
        kickTold = true;
        kickToldAt = Time.unscaledTime;
        string line = (KickUntil == long.MaxValue ? "FOR GOOD" : "FOR " + Left(KickUntil - ServerNowMs)) + (KickWhy.Length > 0 ? ": " + KickWhy.ToUpperInvariant() : "");
        GillaToast.Show(1, "A MODERATOR KICKED YOU", line, true);
    }

    private static void TellRoomKick(string top)
    {
        string line = RoomKickWhy.Length > 0 ? RoomKickWhy.ToUpperInvariant() : "BY A MODERATOR";
        GillaToast.Show(1, top, line, true);
    }

    // Why a room can't be joined, in a toast (after KeptOut said so).
    public static void SayKeptOut()
    {
        string line = keptOutByClose ? "A MODERATOR CLOSED THAT ROOM" : keptOutByAvoid ? "THAT ROOM KEEPS DROPPING YOU, TRY ANOTHER" : "A MODERATOR TOOK YOU OUT OF THAT ROOM";
        GillaToast.Show(1, "CAN'T JOIN", line, true);
    }

    // A duration in words: "3 DAYS", "5 H", "12 MIN", "30 S".
    public static string Left(long ms)
    {
        if (ms == long.MaxValue || ms > 3650L * 86400000L) return "GOOD";
        if (ms < 0) ms = 0;
        long s = (ms + 999) / 1000;
        if (s >= 2 * 86400) return (s / 86400) + " DAYS";
        if (s >= 3600) return ((s + 1799) / 3600) + " H";
        if (s >= 60) return ((s + 59) / 60) + " MIN";
        return s + " S";
    }

    private void Check()
    {
        asking = true;
        Read(values =>
        {
            asking = false;
            checkMisses = 0;
            nextCheck = Time.unscaledTime + GillaBackoff.Spread(CheckEvery, 0.2f);
            if (values == null) return;
            TakeMute(UntilOf(Of("MuteUntil", values)), Of("MuteWhy", values));
            long kick = UntilOf(Of("KickUntil", values));
            string kickWhy = Of("KickWhy", values);
            if (kick != KickUntil || kickWhy != KickWhy)
            {
                KickUntil = kick;
                KickWhy = kickWhy;
                SaveKick();
            }
            string roomKick = Of("RoomKick", values);   // room|until|why
            string[] parts = roomKick.Split(new[] { '|' }, 3);
            string from = parts.Length > 0 ? parts[0].Trim() : "";
            long until = parts.Length > 1 ? UntilOf(parts[1]) : 0;
            string why = parts.Length > 2 ? parts[2].Trim() : "";
            if (from != RoomKickFrom || until != RoomKickUntil)
            {
                RoomKickFrom = from;
                RoomKickUntil = until;
                RoomKickWhy = why;
                SaveRoomKick();
                NetworkBootstrap boot = NetworkBootstrap.Instance;
                if (boot != null && Still(until) && from.Length > 0 && CodeOf(boot.RoomLabel) == CodeOf(from))
                {
                    StartCoroutine(KickSoon(from));
                }
            }
        },
        error =>
        {
            asking = false;
            checkMisses++;
            nextCheck = Time.unscaledTime + GillaBackoff.Retry(checkMisses, 30f, 900f);
            if (checkMisses == 1) Debug.LogWarning("[GillaModeration] couldn't read your account: " + error);
        });
    }

    private static string Of(string key, Dictionary<string, string> values)
    {
        string v;
        return values != null && values.TryGetValue(key, out v) && v != null ? v : "";
    }

    private void SyncClock()
    {
        askingTime = true;
        AskTime(ms =>
        {
            askingTime = false;
            timeMisses = 0;
            serverAt = ms;
            realAt = Time.realtimeSinceStartupAsDouble;
            synced = true;
            nextTime = Time.unscaledTime + GillaBackoff.Spread(TimeEvery, 0.2f);
        },
        error =>
        {
            askingTime = false;
            timeMisses++;
            nextTime = Time.unscaledTime + GillaBackoff.Retry(timeMisses, 30f, 1800f);
        });
    }

    private static void ReadFromPlayFab(Action<Dictionary<string, string>> done, Action<string> failed)
    {
        GetUserDataRequest request = new GetUserDataRequest();
        request.Keys = Keys;
        PlayFabClientAPI.GetUserReadOnlyData(request,
            result =>
            {
                Dictionary<string, string> values = new Dictionary<string, string>();
                for (int i = 0; i < Keys.Count; i++) values[Keys[i]] = ValueOf(result, Keys[i]);
                done(values);
            },
            error =>
            {
                if (error.Error == PlayFabErrorCode.APIClientRequestRateLimitExceeded) Hammered();
                failed(error.GenerateErrorReport());
            },
            null, null);
    }

    public static string ValueOf(GetUserDataResult result, string key)
    {
        UserDataRecord record;
        if (result == null || result.Data == null || !result.Data.TryGetValue(key, out record) || record == null) return "";
        return record.Value ?? "";
    }

    private static void TimeFromPlayFab(Action<long> done, Action<string> failed)
    {
        PlayFabClientAPI.GetTime(new GetTimeRequest(),
            result => done(new DateTimeOffset(DateTime.SpecifyKind(result.Time, DateTimeKind.Utc)).ToUnixTimeMilliseconds()),
            error =>
            {
                if (error.Error == PlayFabErrorCode.APIClientRequestRateLimitExceeded) Hammered();
                failed(error.GenerateErrorReport());
            },
            null, null);
    }
}
