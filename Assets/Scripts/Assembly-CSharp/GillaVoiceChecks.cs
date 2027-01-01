// ORIGINAL PROJECT ATTRIBUTION
// Project made by Tdiz (https://github.com/Tdiz-1). This notice must not be removed.
// Please preserve the original developer credits and attribution.
// This project contains substantial restoration, development,
// optimization, and implementation work by the credited developer.
// Future modifications and contributions should retain existing
// attribution and acknowledge the original work.

// Rebuilt from the shipped build (GillaVoiceChecks and its nested types, method for method).
// Voice spot checks: every so often (every, 900 s to start) this says hello to the voice server
// (GillaVoiceReports' server, POST <server>/hello). The hello carries the voice token it was given last time, or,
// with none (or one with under a minute left), your PlayFab ticket. The answer sets the token, a chance of sending
// each chunk you talk in (rate), the chunk's length (chunk, 30 s to start), when to say hello again (every), and
// whether you're watched (then every chunk you talk in goes). Each chunk of talk while in a room, a roll decides
// whether the newest chunk of your own voice (GillaVoiceRecall.Self) goes to POST <server>/self, with the token
// and a Meta (kind "check" or "watch", the room, its label, the build's code). If the server answers that it has
// muted you, that mute is a real moderation result and is put on your account (GillaModeration).
// Nothing is sent while your voice is off (GillaVoiceChat.Off: the age rules) or while you're muted (ReachDrift).
//
// Without a PlayFab sign-in there's no ticket: no hello, so no token and nothing is sent. That never mutes or holds
// anyone; your voice is untouched. GillaVoiceReports.On (off unless there's a voice server) gates all of it.
// Made before the first scene (Boot): one, kept across scenes.
using System;
using System.Collections;
using System.Collections.Generic;
using System.Text;
using UnityEngine;

public class GillaVoiceChecks : MonoBehaviour
{
    [Serializable]
    private class Meta
    {
        public string kind = "check";
        public string room = "";
        public string label = "";
        public int build;
    }

    [Serializable]
    private class Answer
    {
        public bool ok;
        public bool watch;
        public bool heard;
        public bool muted;
        public bool busy;
        public long watchUntil;
        public long until;
        public long tokenUntil;
        public float rate;
        public float chunk;
        public float every;
        public int minutes;
        public string token = "";
        public string reason = "";
    }

    private static GillaVoiceChecks instance;
    // The roll for each chunk, 0..1 (tests may set it).
    public static Func<float> Roll = () => UnityEngine.Random.value;
    private string token = "";
    private long tokenUntil;
    private bool watched;
    private long watchUntil;
    private float rate;
    private float chunk = 30f;
    private float every = 900f;
    private float nextHello;
    private bool asking;
    private bool sending;
    private long decidedAt;

    // Clips of your voice sent, and the ones the server heard something in (the build never counts Caught up).
    public static int Sent { get; private set; }
    public static int Caught { get; private set; }

    // The chance of sending a chunk you talk in, 0..1.
    public static float Rate { get { return instance != null ? instance.rate : 0f; } }

    // Whether the server is watching you now.
    public static bool Watched
    {
        get { return instance != null && instance.watched && instance.watchUntil > NowMs; }
    }

    private static long NowMs { get { return DateTimeOffset.UtcNow.ToUnixTimeMilliseconds(); } }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void Forget()
    {
        instance = null;
        Caught = 0;
        Sent = 0;
        Roll = () => UnityEngine.Random.value;
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    private static void Boot()
    {
        GameObject go = new GameObject("GillaVoiceChecks");
        DontDestroyOnLoad(go);
        instance = go.AddComponent<GillaVoiceChecks>();
        // RECOVERY: not in the build: the project's GillaVoiceReports keeps report clips on the device and
        // trims them here (TrimKept has no other caller).
        GillaVoiceReports.TrimKept();
    }

    // RECOVERY: not in the build: GillaVoiceReports.Report runs its upload on this object (GillaVoiceReports.cs).
    public static void Run(IEnumerator routine)
    {
        if (routine == null || !Application.isPlaying) return;
        if (instance == null) Boot();
        if (instance != null) instance.StartCoroutine(routine);
    }

    // Whether a chunk goes: always while watched, else when the roll is under the rate.
    public static bool ShouldSend(bool watchedNow, float rateNow, float roll)
    {
        if (watchedNow) return true;
        return rateNow > 0f && roll < rateNow;
    }

    private void Update()
    {
        if (!GillaVoiceReports.On) return;
        NetworkBootstrap boot = NetworkBootstrap.Instance;
        if (boot == null) return;
        // The build's NetworkBootstrap.WristDrift: the session's name, "" when not in a room.
        if (boot.RoomName.Length == 0) return;
        if (GillaVoiceChat.Off) return;
        float t = Time.unscaledTime;
        if (!asking && t >= nextHello)
        {
            StartCoroutine(Hello());
            return;
        }
        if (token.Length == 0 || sending) return;
        if (GillaModeration.ReachDrift) return;
        GillaVoiceRecall.Recording me = GillaVoiceRecall.Self;
        if (me == null) return;
        long talked = me.Talked;
        if (talked - decidedAt < (long)(chunk * 16000f)) return;
        decidedAt = talked;
        bool watchedNow = watched && watchUntil > NowMs;
        float rateNow = rate;
        float roll = Roll();
        if (!watchedNow && !(rateNow > 0f && roll < rateNow)) return;
        float seconds, ago;
        byte[] wav = me.Wav(out seconds, out ago, chunk);
        if (wav == null) return;
        StartCoroutine(Send(wav, watchedNow ? "watch" : "check"));
    }

    private IEnumerator Hello()
    {
        bool ok = false;
        long code = 0;
        string said = "";
        asking = true;
        Dictionary<string, string> headers = new Dictionary<string, string>();
        if (token.Length >= 1 && tokenUntil - NowMs > 60000)
        {
            headers["X-Gilla-Voice-Token"] = token;
        }
        else
        {
            token = "";
            string ticket = GillaVoiceReports.Ticket;
            if (ticket.Length == 0)
            {
                // Not signed in: no hello for now (try again in two minutes). Nothing is muted or held.
                asking = false;
                nextHello = Time.unscaledTime + 120f;
                yield break;
            }
            headers["X-Gilla-Ticket"] = ticket;
        }
        // GillaVoiceReports.At joins the server and the path as they are: the path carries its "/".
        yield return GillaVoiceReports.Post("/hello", null, headers, (o, c, s) =>
        {
            ok = o;
            code = c;
            said = s;
        });
        asking = false;
        if (ok)
        {
            Take(said);
            nextHello = Time.unscaledTime + GillaBackoff.Spread(every, 0.1f);
        }
        else
        {
            if (code == 401) token = "";
            nextHello = Time.unscaledTime + GillaBackoff.Spread(120f, 0.25f);
        }
    }

    private IEnumerator Send(byte[] wav, string kind)
    {
        bool ok = false;
        long code = 0;
        string said = "";
        sending = true;
        NetworkBootstrap boot = NetworkBootstrap.Instance;
        Meta meta = new Meta();
        meta.kind = kind;
        meta.room = boot != null ? boot.RoomName : "";          // the build's WristDrift
        meta.label = boot != null ? boot.RoomLabel : "";        // the build's BeatArea
        meta.build = GillaPhotonVersion.BuildCode;
        Dictionary<string, string> headers = new Dictionary<string, string>();
        headers.Add("X-Gilla-Voice-Token", token);
        headers.Add("X-Gilla-Voice", Convert.ToBase64String(Encoding.UTF8.GetBytes(JsonUtility.ToJson(meta))));
        yield return GillaVoiceReports.Post("/self", wav, headers, (o, c, s) =>
        {
            ok = o;
            code = c;
            said = s;
        });
        sending = false;
        Sent = Sent + 1;
        if (!ok)
        {
            if (code == 401)
            {
                token = "";             // the token's no good: hello again now for a new one
                nextHello = 0f;
            }
            yield break;
        }
        Answer a = Take(said);
        if (a == null || !a.muted || a.until < 1) yield break;
        // A real mute from the voice server (its moderation): it stays.
        Debug.LogWarning("[VoiceChecks] muted by a spot check: " + a.reason);
        // RECOVERY: the build calls GillaModeration.LiftOffset(a.until, a.reason) here, which keeps the mute on the
        // device (BarPace / PhaseGrip, saved as "Gilla.VoiceMute") and re-reads your account. The project's
        // GillaModeration has no LiftOffset and BarPace can't be set from here, so the account is read again, which
        // puts the server's mute on (GillaModeration.CheckNow).
        GillaModeration.CheckNow();
    }

    // The server's answer (null when it isn't one, or isn't ok), taken in.
    private Answer Take(string json)
    {
        Answer a;
        try
        {
            a = JsonUtility.FromJson<Answer>(json);
        }
        catch (Exception)
        {
            return null;
        }
        if (a == null || !a.ok) return null;
        if (!string.IsNullOrEmpty(a.token) && a.tokenUntil > NowMs)
        {
            token = a.token;
            tokenUntil = a.tokenUntil;
        }
        watched = a.watch;
        watchUntil = a.watchUntil;
        rate = a.rate < 0f ? 0f : (a.rate <= 1f ? a.rate : 1f);
        if (a.chunk > 0f) chunk = Mathf.Clamp(a.chunk, 5f, 30f);
        if (a.every > 0f) every = Mathf.Clamp(a.every, 60f, 3600f);
        return a;
    }
}
