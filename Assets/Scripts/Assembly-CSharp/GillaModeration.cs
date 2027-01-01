// ORIGINAL PROJECT ATTRIBUTION
// Project made by Tdiz (https://github.com/Tdiz-1). This notice must not be removed.
// Please preserve the original developer credits and attribution.
// This project contains substantial restoration, development,
// optimization, and implementation work by the credited developer.
// Future modifications and contributions should retain existing
// attribution and acknowledge the original work.

// Rebuilt from the decompiled build (round 3).
// Your own moderation state, as the server keeps it in your PlayFab account's read-only data (only the server
// can write it): a mute, a kick from rooms, a kick from one room, and a ban ("v1:<ms>" or "v1:perm").
// Read once PlayFab's clock is known (GetTime), again about a minute later each time, kept on the device so a
// restart doesn't forget it, and timed against PlayFab's clock so a wrong device clock can't end it early.
//  * A mute: your voice stops going out (GillaVoiceGate reads Silenced) and you're reminded when you talk.
//  * A kick from rooms: out of the room (NetworkBootstrap.Kick) and in none till it's over.
//  * A kick from one room: on to another room, and kept out of that one (KeptOut).
//  * A ban: handed to GillaCloud (HoldFrameStripe), which takes you out and keeps you out.
//  * Rooms moderators closed: a list on the moderators' account ("ClosedCodes"), read every few minutes;
//    you're taken out of a closed room and kept out of it.
// Rooms can also be avoided for a while (rooms that keep dropping players).
// Nothing is read without the PlayFab sign-in (Reading): no PlayFab id means nothing is held against you.
// The build's method names are obfuscated; the real bodies are here under those names, with the original
// names kept as thin wrappers where other files use them.
using System;
using System.Collections;
using System.Collections.Generic;
using System.Text.RegularExpressions;
using UnityEngine;
using PlayFab;
using PlayFab.ClientModels;

public class GillaModeration : MonoBehaviour
{
    // ---- tuning (the build's values) ----
    // The mute reminder at most every 50 s while you talk louder than 0.35; the kick and ban reminders every 60 s.
    public static float dustBar = 50f;
    public static float outerSpot = 0.35f;
    public static float cornerArm = 60f;

    // The moderators' account whose read-only data lists the closed rooms: the PlayFab ID of your own
    // moderators' account (the CloudScript's CLOSED_LIST_ACCOUNT, the same id). Empty: no closed-room list.
    // OPEN SOURCE: the owner's account id was here; set your own.
    public static string ClosedListAccount = "";

    private static GillaModeration instance;

    // Muted now (as Update last worked it out).
    private static bool iconBlur;
    // Why KeptOut last said no (for DropBand).
    private static bool byClose;
    private static bool byAvoid;
    // Avoided rooms: until (realtime).
    private static readonly Dictionary<string, float> avoidUntil = new Dictionary<string, float>();
    // Closed codes: until (ms) and why.
    private static readonly Dictionary<string, ValueTuple<long, string>> closedCodes = new Dictionary<string, ValueTuple<long, string>>();
    // The closed list as the server writes it: {"CODE":[until-ms,"why"], ...}.
    private static readonly Regex closedLine = new Regex("\"([A-Z0-9]{1,10})\"\\s*:\\s*\\[\\s*(\\d+)\\s*,\\s*\"((?:[^\"\\\\]|\\\\.)*)\"\\s*\\]");
    private static readonly string[] accountKeys = { "Muted", "MutedWhy", "Banned", "BannedWhy", "Kicked", "KickedWhy", "RoomKicked", "RoomKickedFrom", "RoomKickedWhy" };

    // PlayFab's clock: its time (ms) at a moment of the realtime clock.
    private static bool driftKnob;
    private static double serverAt;
    private static double realAt;
    // When the room you're in was joined (NoteElbow): a room kick that soon after waits a moment first.
    private static float echoSpot = -1000f;

    // Where things come from (swappable).
    private static Func<string, bool> pullGroup = PullGroup;
    private static Action<Action<Dictionary<string, string>>, Action<string>> readAccount = AlignTimer;
    private static Action<Action<string>, Action<string>> readClosed = TrimSheenBeat;
    private static Func<bool> reading = () => GillaCloud.BeatStyle;
    private static Action<Action<long>, Action<string>> askTime = PackCorner;
    private static Func<float> loudness = MicLoudness;

    private bool flareSwing;
    private float lensGauge = -1f;
    private string nextSway = "";
    private bool pulseFog;
    private bool reachNode;
    private bool warmLoop;
    private bool pivotPair;
    private bool stepArea;
    private bool armOutline;
    private float arcPath;
    private float farBand;
    private float phaseMeter;
    private float ringDepth;
    private float beatBounds;

    // ---- your state ----

    // Muted until (ms since 1970; 0: not muted) and why.
    public static long BarPace { get; private set; }
    public static string PhaseGrip { get; private set; } = "";
    // Kicked from rooms until, and why.
    public static long StripWave { get; private set; }
    public static string WarmOutline { get; private set; } = "";
    // Kicked from one room (its name) until, and why.
    public static long FadeList { get; private set; }
    public static string BeatRatio { get; private set; } = "";
    public static string SlotSwing { get; private set; } = "";

    // Muted now.
    public static bool ReachDrift { get { return iconBlur; } }
    // Kicked from rooms now.
    public static bool BlurCycle { get { return AnchorTotal(StripWave); } }
    // PlayFab's clock is known.
    public static bool LineGrain { get { return driftKnob; } }

    // Now in ms since 1970, by PlayFab's clock when it's known.
    public static long DriftNoise
    {
        get
        {
            if (driftKnob) return (long)(serverAt + (Time.realtimeSinceStartupAsDouble - realAt) * 1000.0);
            return DateTimeOffset.UtcNow.ToUnixTimeMilliseconds();
        }
    }

    // Over (only once PlayFab's clock is known, so a wrong device clock can't end anything early).
    public static bool WeighSpot(long arc)
    {
        if (!driftKnob)
        {
            if (IsReading()) return false;
            // OWNER: no sign-in (kept off on purpose). The build waits for PlayFab's clock, which needs the
            // PlayFab sign-in; without it a kick kept on the device would never end and that room could never be
            // joined again. Without a PlayFab id the device clock ends it.
            return DateTimeOffset.UtcNow.ToUnixTimeMilliseconds() >= arc;
        }
        return DriftNoise >= arc;
    }

    // Still on.
    public static bool AnchorTotal(long arc)
    {
        return arc != 0 && !WeighSpot(arc);
    }

    // "v1:<ms>" / "v1:perm" to ms since 1970 (perm: long.MaxValue; 0: none).
    public static long MirrorHint(string ring)
    {
        if (string.IsNullOrEmpty(ring) || !ring.StartsWith("v1:", StringComparison.Ordinal)) return 0;
        string v = ring.Substring(3);
        if (v == "perm") return long.MaxValue;
        long n;
        return long.TryParse(v, out n) ? n : 0;
    }

    // A room's code: what follows its last '-' ("Gilla-v39-BCDF2" -> "BCDF2").
    public static string FoldDust(string size)
    {
        if (string.IsNullOrEmpty(size)) return "";
        int dash = size.LastIndexOf('-');
        if (dash >= 0) size = size.Substring(dash + 1);
        return size.ToUpperInvariant();
    }

    // Whether a room code is closed now, till when and why.
    public static bool SmoothStack(string ring, out long slot, out string cell)
    {
        slot = 0;
        cell = "";
        if (string.IsNullOrEmpty(ring)) return false;
        ValueTuple<long, string> c;
        if (!closedCodes.TryGetValue(ring.ToUpperInvariant(), out c)) return false;
        if (WeighSpot(c.Item1)) return false;
        slot = c.Item1;
        cell = c.Item2;
        return true;
    }

    // Whether a room may not be joined (the room you were kicked from, a closed code, an avoided room).
    private static bool PullGroup(string span)
    {
        if (string.IsNullOrEmpty(span)) return false;
        if (span == BeatRatio && AnchorTotal(FadeList))
        {
            byClose = false;
            return true;
        }
        long until;
        string why;
        if (SmoothStack(FoldDust(span), out until, out why))
        {
            byClose = true;
            return true;
        }
        if (PoseReach(span))
        {
            byClose = false;
            byAvoid = true;
            return true;
        }
        return false;
    }

    // Keep out of a room for a while.
    public static void RollWave(string size, float line)
    {
        if (string.IsNullOrEmpty(size)) return;
        avoidUntil[size] = Time.realtimeSinceStartup + line;
        Debug.LogWarning(string.Format("[GillaModeration] kept out of '{0}' for {1:0} min", size, line / 60f));
    }

    public static bool PoseReach(string beat)
    {
        if (string.IsNullOrEmpty(beat)) return false;
        float until;
        if (!avoidUntil.TryGetValue(beat, out until)) return false;
        return until > Time.realtimeSinceStartup;
    }

    // Why a room can't be joined, on the HUD (after KeptOut said so).
    public static void DropBand()
    {
        if (byAvoid)
        {
            byAvoid = false;
            if (GillaHud.Instance != null) GillaHud.Instance.Alert("THAT LOBBY KEEPS DROPPING PLAYERS", "TRY ANOTHER CODE", 4f);
            return;
        }
        if (byClose)
        {
            if (GillaHud.Instance != null) GillaHud.Instance.Alert("THAT LOBBY IS CLOSED", "A MODERATOR CLOSED IT", 4f);
            return;
        }
        ThinWeight("KICKED FROM THAT LOBBY");
    }

    // The room kick on the HUD.
    private static void ThinWeight(string tile)
    {
        GillaHud hud = GillaHud.Instance;
        if (hud == null) return;
        hud.Alert(tile, "CAN'T GO BACK FOR " + BlendFrameDial(FadeList - DriftNoise), 4f);
        if (string.IsNullOrEmpty(SlotSwing)) return;
        hud.Alert("REASON", SlotSwing.ToUpperInvariant(), 5f);
    }

    // A duration: "2D 3H", "5H 12M", "12M" (whole minutes, rounded up, at least 1).
    public static string BlendFrameDial(long layer)
    {
        long minutes = Math.Max(1L, (layer + 59999L) / 60000L);
        long days = minutes / 1440L;
        long hours = (minutes % 1440L) / 60L;
        long mins = minutes % 60L;
        if (minutes >= 1440L) return days.ToString() + "D" + (hours > 0 ? " " + hours.ToString() + "H" : "");
        if (minutes >= 60L) return hours.ToString() + "H" + (mins > 0 ? " " + mins.ToString() + "M" : "");
        return mins.ToString() + "M";
    }

    // The closed list (the server's JSON object) taken in.
    private static void PullPhase(string slot)
    {
        closedCodes.Clear();
        if (string.IsNullOrEmpty(slot)) return;
        foreach (Match m in closedLine.Matches(slot))
        {
            long until;
            if (!long.TryParse(m.Groups[2].Value, out until)) continue;
            string why = m.Groups[3].Value.Replace("\\\"", "\"").Replace("\\\\", "\\");
            closedCodes[m.Groups[1].Value] = new ValueTuple<long, string>(until, why);
        }
    }

    // One key of a GetUserReadOnlyData result (null: none).
    private static string PullBeam(GetUserDataResult rows, string layer)
    {
        if (rows == null || rows.Data == null) return null;
        UserDataRecord record;
        if (!rows.Data.TryGetValue(layer, out record) || record == null) return null;
        return record.Value;
    }

    // ---- life ----

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void Forget()
    {
        instance = null;
        iconBlur = false;
        BarPace = 0;
        PhaseGrip = "";
        StripWave = 0;
        WarmOutline = "";
        BeatRatio = "";
        FadeList = 0;
        SlotSwing = "";
        pullGroup = PullGroup;
        readClosed = TrimSheenBeat;
        closedCodes.Clear();
        avoidUntil.Clear();
        readAccount = AlignTimer;
        reading = () => GillaCloud.BeatStyle;
        askTime = PackCorner;
        loudness = MicLoudness;
        dustBar = 50f;
        outerSpot = 0.35f;
        cornerArm = 60f;
        driftKnob = false;
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void Boot()
    {
        GameObject go = new GameObject("GillaModeration");
        DontDestroyOnLoad(go);
        instance = go.AddComponent<GillaModeration>();
        SampleMist();
    }

    private static float MicLoudness()
    {
        NetworkBootstrap boot = NetworkBootstrap.Instance;
        if (boot == null || boot.mic == null) return 0f;
        return boot.mic.Level;
    }

    private static bool IsReading()
    {
        return reading != null && reading();
    }

    // What's kept on the device, back after a restart.
    public static void SampleMist()
    {
        long until;
        string why;
        Split(PlayerPrefs.GetString("Gilla.VoiceMute", ""), out until, out why);
        BarPace = until;
        PhaseGrip = why;
        Split(PlayerPrefs.GetString("Gilla.Kick", ""), out until, out why);
        StripWave = until;
        WarmOutline = why;
        string kept = PlayerPrefs.GetString("Gilla.RoomKick", "") ?? "";
        string[] parts = kept.Split(new[] { '|' }, 3);
        long n;
        if (parts.Length == 3 && long.TryParse(parts[0], out n) && n > 0)
        {
            FadeList = n;
            BeatRatio = parts[1];
            SlotSwing = parts[2];
        }
        else
        {
            FadeList = 0;
            BeatRatio = "";
            SlotSwing = "";
        }
        if (instance != null)
        {
            instance.armOutline = false;
            instance.warmLoop = false;
        }
    }

    // "until|why".
    private static void Split(string kept, out long until, out string why)
    {
        until = 0;
        why = "";
        if (string.IsNullOrEmpty(kept)) return;
        int bar = kept.IndexOf('|');
        if (bar < 0) return;
        long n;
        if (!long.TryParse(kept.Substring(0, bar), out n) || n <= 0) return;
        until = n;
        why = kept.Substring(bar + 1);
    }

    // Kept: the mute.
    private static void DrawPhase()
    {
        if (BarPace >= 1) PlayerPrefs.SetString("Gilla.VoiceMute", BarPace.ToString() + "|" + PhaseGrip);
        else PlayerPrefs.DeleteKey("Gilla.VoiceMute");
        PlayerPrefs.Save();
    }

    // Kept: the kick.
    private static void LevelRippleMesh()
    {
        if (StripWave >= 1) PlayerPrefs.SetString("Gilla.Kick", StripWave.ToString() + "|" + WarmOutline);
        else PlayerPrefs.DeleteKey("Gilla.Kick");
        PlayerPrefs.Save();
    }

    // Kept: the room kick.
    private static void GrowGapStripe()
    {
        if (FadeList >= 1) PlayerPrefs.SetString("Gilla.RoomKick", FadeList.ToString() + "|" + BeatRatio + "|" + SlotSwing);
        else PlayerPrefs.DeleteKey("Gilla.RoomKick");
        PlayerPrefs.Save();
    }

    // Read your account and the closed list again now.
    public static void GrowBorder()
    {
        if (instance == null) return;
        instance.arcPath = 0f;
        instance.lensGauge = 0f;
    }

    // Ask PlayFab's time again.
    public static void BuildLensThumb()
    {
        driftKnob = false;
        if (instance != null) instance.farBand = 0f;
    }

    // The room you're in was just joined.
    public static void NoteElbow()
    {
        echoSpot = Time.unscaledTime;
    }

    private void OnApplicationPause(bool paused)
    {
        if (paused || !driftKnob || reachNode) return;
        if (!IsReading()) return;
        ShiftBar();
    }

    private void Update()
    {
        float now = Time.unscaledTime;
        if (IsReading())
        {
            if (!driftKnob && !reachNode && now >= farBand) ShiftBar();
            if (!pulseFog && now >= arcPath && driftKnob) OffsetTiles();
        }
        AnchorGrid(now);
        GillaHud hud = GillaHud.Instance;
        NetworkBootstrap boot = NetworkBootstrap.Instance;

        // The mute.
        bool muted = driftKnob ? BarPace > DriftNoise : iconBlur;
        bool muteOn = muted;
        if (iconBlur != muted)
        {
            iconBlur = muted;
            if (muted)
            {
                warmLoop = false;
            }
            else
            {
                if (BarPace != 0)
                {
                    BarPace = 0;
                    PhaseGrip = "";
                    DrawPhase();
                }
                if (warmLoop && hud != null) hud.Show("YOU CAN TALK AGAIN", "YOUR MUTE IS OVER");
                warmLoop = false;
            }
        }
        if (muteOn && !GillaCloud.WristGrid)
        {
            if (!warmLoop || (SafeLoudness() >= outerSpot && now - phaseMeter >= dustBar)) RestPair();
        }

        // The kick from rooms.
        bool kicked = driftKnob ? StripWave > DriftNoise : stepArea;
        bool kickOn = kicked;
        if (stepArea != kicked)
        {
            stepArea = kicked;
            if (kicked)
            {
                armOutline = false;
                if (boot != null) boot.Kick();
            }
            else
            {
                if (StripWave != 0)
                {
                    StripWave = 0;
                    WarmOutline = "";
                    LevelRippleMesh();
                }
                if (armOutline && hud != null) hud.Show("YOUR KICK IS OVER", "BACK INTO A ROOM");
                armOutline = false;
                if (boot != null && !GillaCloud.WristGrid) boot.JoinRoom("");
            }
        }
        if (kickOn && !GillaCloud.WristGrid)
        {
            if (!armOutline || now - beatBounds >= cornerArm) PoseTable();
        }

        // The kick from one room, once it's over.
        if (FadeList != 0 && WeighSpot(FadeList))
        {
            FadeList = 0;
            SlotSwing = "";
            BeatRatio = "";
            GrowGapStripe();
        }

        // The ban (GillaCloud's).
        if (!GillaCloud.WristGrid)
        {
            pivotPair = false;
            return;
        }
        if (!GillaCloud.LeanIndex && GillaCloud.FadeWeight >= 1 && WeighSpot(GillaCloud.FadeWeight))
        {
            GillaCloud.SettleBatch();
            if (hud != null) hud.Show("YOUR BAN IS OVER", "WELCOME BACK");
            pivotPair = false;
            return;
        }
        if (!pivotPair || now - ringDepth >= cornerArm) BlendBar();
    }

    private static float SafeLoudness()
    {
        return loudness != null ? loudness() : 0f;
    }

    // The mute reminder.
    private void RestPair()
    {
        GillaHud hud = GillaHud.Instance;
        if (hud == null) return;
        hud.Alert("YOU'RE MUTED", "CAN'T TALK FOR " + BlendFrameDial(BarPace - DriftNoise), 4f);
        if (!string.IsNullOrEmpty(PhaseGrip)) hud.Alert("REASON", PhaseGrip.ToUpperInvariant(), 5f);
        warmLoop = true;
        phaseMeter = Time.unscaledTime;
    }

    // The kick reminder.
    private void PoseTable()
    {
        GillaHud hud = GillaHud.Instance;
        if (hud == null) return;
        hud.Alert("YOU WERE KICKED", "NO ROOMS FOR " + BlendFrameDial(StripWave - DriftNoise), 4f);
        if (!string.IsNullOrEmpty(WarmOutline)) hud.Alert("REASON", WarmOutline.ToUpperInvariant(), 5f);
        armOutline = true;
        beatBounds = Time.unscaledTime;
    }

    // The ban reminder.
    private void BlendBar()
    {
        GillaHud hud = GillaHud.Instance;
        if (hud == null) return;
        string line;
        if (GillaCloud.LeanIndex) line = "PERMANENTLY";
        else if (GillaCloud.FadeWeight > 0) line = "FOR " + BlendFrameDial(GillaCloud.FadeWeight - DriftNoise);
        else line = "FROM PLAYING ONLINE";
        hud.Alert("YOU'RE BANNED", line, 4f);
        if (!string.IsNullOrEmpty(GillaCloud.PadStripe)) hud.Alert("REASON", GillaCloud.PadStripe.ToUpperInvariant(), 5f);
        pivotPair = true;
        ringDepth = Time.unscaledTime;
    }

    // ---- reading ----

    // Your account.
    private void OffsetTiles()
    {
        pulseFog = true;
        readAccount(TookAccount, AccountFailed);
    }

    private void AccountFailed(string dot)
    {
        pulseFog = false;
        arcPath = Time.unscaledTime + GillaBackoff.Sooner(60f, 0.2f);
        if (dot == "AccountBanned")
        {
            GillaCloud.HoldFrameStripe(0, false, "");
            return;
        }
        Debug.LogWarning("[GillaModeration] couldn't read your account: " + dot);
    }

    private static string WarmHandle(string key, Dictionary<string, string> frame)
    {
        string v;
        if (frame == null || !frame.TryGetValue(key, out v)) return null;
        return v;
    }

    private void TookAccount(Dictionary<string, string> frame)
    {
        pulseFog = false;
        arcPath = Time.unscaledTime + GillaBackoff.Sooner(60f, 0.2f);

        // The ban: GillaCloud's to carry out. None (or one that's over) leaves things as they are.
        long ban = MirrorHint(WarmHandle("Banned", frame));
        if (ban == long.MaxValue) GillaCloud.HoldFrameStripe(0, true, (WarmHandle("BannedWhy", frame) ?? "").Trim());
        else if (ban > DriftNoise) GillaCloud.HoldFrameStripe(ban, false, (WarmHandle("BannedWhy", frame) ?? "").Trim());

        // The kick from rooms ("perm" isn't one).
        long kick = MirrorHint(WarmHandle("Kicked", frame));
        if (kick == long.MaxValue) kick = 0;
        string kickWhy = kick > 0 ? (WarmHandle("KickedWhy", frame) ?? "").Trim() : "";
        if (kick != StripWave || kickWhy != WarmOutline)
        {
            if (kick > DriftNoise && (kick > StripWave || kickWhy != WarmOutline)) armOutline = false;
            StripWave = kick;
            WarmOutline = kickWhy;
            LevelRippleMesh();
        }

        // The kick from one room (only while it's on, and from a room).
        long roomUntil = MirrorHint(WarmHandle("RoomKicked", frame));
        string from = (WarmHandle("RoomKickedFrom", frame) ?? "").Trim();
        string roomWhy = "";
        bool fresh = false;
        if (roomUntil == long.MaxValue || roomUntil <= DriftNoise || from.Length == 0)
        {
            roomUntil = 0;
            from = "";
        }
        else
        {
            roomWhy = (WarmHandle("RoomKickedWhy", frame) ?? "").Trim();
            fresh = true;
        }
        if (roomUntil != FadeList || from != BeatRatio || roomWhy != SlotSwing)
        {
            FadeList = roomUntil;
            BeatRatio = from;
            SlotSwing = roomWhy;
            GrowGapStripe();
            NetworkBootstrap boot = NetworkBootstrap.Instance;
            if (fresh && boot != null && boot.RoomName == from)
            {
                if (Time.unscaledTime - echoSpot < 20f)
                {
                    // Just joined: a moment first.
                    echoSpot = -1000f;
                    GillaBanHammer.RoundChunk();
                    StartCoroutine(HideTiles(from));
                }
                else
                {
                    boot.KickFromRoom();
                }
                ThinWeight("KICKED FROM THE LOBBY");
            }
        }

        // The mute ("perm" isn't one).
        long mute = MirrorHint(WarmHandle("Muted", frame));
        if (mute == long.MaxValue) mute = 0;
        bool muteSet = mute > 0;
        string muteWhy = muteSet ? (WarmHandle("MutedWhy", frame) ?? "").Trim() : "";
        if (mute == BarPace && muteWhy == PhaseGrip) return;
        if (muteSet && (mute > BarPace || muteWhy != PhaseGrip)) warmLoop = false;
        BarPace = mute;
        PhaseGrip = muteWhy;
        DrawPhase();
    }

    // A room kick soon after joining: out a moment later, if still in that room.
    private IEnumerator HideTiles(string line)
    {
        yield return new WaitForSecondsRealtime(1.6f);
        NetworkBootstrap boot = NetworkBootstrap.Instance;
        if (boot != null && boot.RoomName == line) boot.KickFromRoom();
    }

    // The closed rooms: read every few minutes, and out of the room you're in if it's closed.
    private void AnchorGrid(float span)
    {
        NetworkBootstrap boot = NetworkBootstrap.Instance;
        string room = boot != null ? boot.RoomName : "";
        if (string.IsNullOrEmpty(room)) return;
        if (lensGauge < 0f) lensGauge = UnityEngine.Random.Range(0f, 300f) + span;
        if (IsReading() && !flareSwing && span >= lensGauge)
        {
            flareSwing = true;
            lensGauge = UnityEngine.Random.Range(0.75f, 1.25f) * 300f + span;
            readClosed(json =>
            {
                flareSwing = false;
                PullPhase(json);
            },
            why => flareSwing = false);
        }
        if (room == nextSway) return;
        long until;
        string reason;
        if (!SmoothStack(FoldDust(room), out until, out reason)) return;
        nextSway = room;
        Debug.LogWarning("[GillaModeration] '" + room + "' was closed by a moderator: on to another room");
        boot.LeaveClosedRoom(room);
        GillaHud hud = GillaHud.Instance;
        if (hud == null) return;
        hud.Alert("THIS LOBBY WAS CLOSED", "CAN'T GO BACK FOR " + BlendFrameDial(until - DriftNoise), 4f);
        if (string.IsNullOrEmpty(reason)) return;
        hud.Alert("REASON", reason.ToUpperInvariant(), 5f);
    }

    // PlayFab's time.
    private void ShiftBar()
    {
        reachNode = true;
        askTime(ms =>
        {
            reachNode = false;
            serverAt = ms;
            realAt = Time.realtimeSinceStartupAsDouble;
            driftKnob = true;
        },
        why =>
        {
            reachNode = false;
            farBand = Time.unscaledTime + GillaBackoff.Spread(30f, 0.25f);
            Debug.LogWarning("[GillaModeration] couldn't get PlayFab's time: " + why);
        });
    }

    // ---- PlayFab ----

    private static void AlignTimer(Action<Dictionary<string, string>> arc, Action<string> ratio)
    {
        GetUserDataRequest request = new GetUserDataRequest { Keys = new List<string>(accountKeys) };
        PlayFabClientAPI.GetUserReadOnlyData(request,
            result =>
            {
                Dictionary<string, string> values = new Dictionary<string, string>();
                foreach (string key in accountKeys)
                {
                    string v = PullBeam(result, key);
                    if (v != null) values[key] = v;
                }
                arc(values);
            },
            error => ratio(error.Error == PlayFabErrorCode.AccountBanned ? "AccountBanned" : error.GenerateErrorReport()));
    }

    private static void PackCorner(Action<long> phase, Action<string> beat)
    {
        PlayFabClientAPI.GetTime(new GetTimeRequest(),
            result =>
            {
                DateTime t = result.Time;
                if (t.Kind == DateTimeKind.Local) t = t.ToUniversalTime();
                else if (t.Kind != DateTimeKind.Utc) t = DateTime.SpecifyKind(t, DateTimeKind.Utc);
                phase(new DateTimeOffset(t).ToUnixTimeMilliseconds());
            },
            error => beat(error.GenerateErrorReport()));
    }

    private static void TrimSheenBeat(Action<string> index, Action<string> range)
    {
        if (string.IsNullOrEmpty(ClosedListAccount))
        {
            index("");
            return;
        }
        GetUserDataRequest request = new GetUserDataRequest
        {
            PlayFabId = ClosedListAccount,
            Keys = new List<string> { "ClosedCodes" }
        };
        PlayFabClientAPI.GetUserReadOnlyData(request,
            result => index(PullBeam(result, "ClosedCodes") ?? ""),
            error => range(error.ErrorMessage ?? error.Error.ToString()));
    }

    // ---- the original names other files use ----

    // The readable names other files use, over the build's obfuscated ones.
    public static Func<string, bool> KeptOut { get { return pullGroup; } }
    public static bool Silenced { get { return ReachDrift; } }
    public static bool Kicked { get { return BlurCycle; } }
    public static long KickUntil { get { return StripWave; } }
    public static string KickWhy { get { return WarmOutline; } }
    public static long ServerNowMs { get { return DriftNoise; } }
    public static bool ClockSynced { get { return LineGrain; } }
    public static bool Still(long until) { return AnchorTotal(until); }
    public static long UntilOf(string value) { return MirrorHint(value); }
    public static string Left(long ms) { return BlendFrameDial(ms); }
    public static string ValueOf(GetUserDataResult result, string key) { return PullBeam(result, key); }
    public static void Avoid(string room, float seconds) { RollWave(room, seconds); }
    public static bool Avoided(string room) { return PoseReach(room); }
    public static void CheckNow() { GrowBorder(); }
    public static void SayKeptOut() { DropBand(); }
    // (PlayFab said too many calls: the next account read waits at least a minute)
    public static void Hammered()
    {
        if (instance == null) return;
        instance.arcPath = Mathf.Max(instance.arcPath, Time.unscaledTime + 60f);
    }
}
