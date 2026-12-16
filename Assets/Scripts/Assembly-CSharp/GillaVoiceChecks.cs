// ORIGINAL PROJECT ATTRIBUTION
// Please preserve the original developer credits and attribution.
// This project contains substantial restoration, development,
// optimization, and implementation work by the credited developer.
// Future modifications and contributions should retain existing
// attribution and acknowledge the original work.

// Restored for the rebuilt project from the shipped build's metadata (no method bodies survived).
// Voice checks: the build's voice server could listen to a little of what players say, so voice abuse
// gets caught without anyone having to report it. Every so often (every) this says hello to the voice
// server (GillaVoiceReports' server, your PlayFab ticket on it) and is told how to go on: a token to
// send with, a chance of sending each chunk of your talk (rate), how long a chunk is (chunk), when to
// say hello again, whether you're watched for a while (then every chunk you talk in goes), and whether
// the server is busy. Each chunk of time you talked in the room, a roll (ShouldSend) decides whether its
// clip of your own voice (GillaVoiceRecall.Self: only what others heard, after the gate) is sent.
// Sent / Caught count the clips sent and the ones the server heard something in.
//
// Safe here: it's GillaVoiceReports.On or nothing (uploads off by default, see TODO(voice-upload) there,
// and a voice server in Title Data), so as shipped no hello is said and nothing of your voice is sent.
// Nothing here punishes: if the server says you're muted, GillaModeration is asked to read your account
// again (the mute is the server's to put on your account; nothing here kicks, bans or mutes).
// It also runs GillaVoiceRecall.Pump every frame, so the recall follows the room's voice for reports.
// Made at start (Boot): one, kept across scenes.
using System;
using System.Collections;
using System.Collections.Generic;
using System.Text;
using UnityEngine;

public class GillaVoiceChecks : MonoBehaviour
{
    private const float FirstHello = 10f;
    private const float DefaultEvery = 300f;
    private const float DefaultChunk = 10f;

    private static GillaVoiceChecks instance;
    // The roll for each chunk, 0..1 (tests may set it).
    public static Func<float> Roll = () => UnityEngine.Random.value;
    private static string token;
    private static long tokenUntil;
    private static bool watched;
    private static long watchUntil;
    private static float rate;
    private static float chunk = DefaultChunk;
    private static float every = DefaultEvery;
    private float nextHello = FirstHello;
    private bool asking;
    private bool sending;
    private long decidedAt;
    private int fails;
    private bool told;

    [Serializable]
    private class Meta
    {
        public string kind;
        public string room;
        public string label;
        public int build;
    }

    [Serializable]
    private class Answer
    {
        public bool ok;
        public bool watch;          // you're watched: every chunk you talk in is sent
        public bool heard;          // the server heard something in the clip
        public bool muted;          // the server has muted you (on your account)
        public bool busy;           // the server is busy: send nothing for a while
        public long watchUntil;
        public long until;          // the mute's end
        public long tokenUntil;
        public float rate = -1f;
        public float chunk;
        public float every;
        public int minutes;         // the mute's length
        public string token;
        public string reason;
    }

    // Clips of your voice sent, and the ones the server heard something in.
    public static int Sent { get; private set; }
    public static int Caught { get; private set; }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void Forget()
    {
        Sent = 0;
        Caught = 0;
        Roll = () => UnityEngine.Random.value;
        token = null;
        tokenUntil = 0;
        watched = false;
        watchUntil = 0;
        rate = 0f;
        chunk = DefaultChunk;
        every = DefaultEvery;
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void Boot()
    {
        if (instance != null) return;
        GameObject go = new GameObject("GillaVoiceChecks");
        DontDestroyOnLoad(go);
        instance = go.AddComponent<GillaVoiceChecks>();
        GillaVoiceReports.TrimKept();
    }

    // Runs a coroutine on the checks' object (made if there's none yet).
    public static void Run(IEnumerator routine)
    {
        if (routine == null || !Application.isPlaying) return;
        if (instance == null) Boot();
        if (instance != null) instance.StartCoroutine(routine);
    }

    // The chance of sending a chunk you talked in, 0..1.
    public static float Rate { get { return Mathf.Clamp01(rate); } }

    // Whether the server is watching you now.
    public static bool Watched { get { return watched && (watchUntil <= 0 || NowMs < watchUntil); } }

    private static long NowMs { get { return GillaModeration.ServerNowMs; } }

    // Whether a chunk goes: always while watched, else when the roll is under the rate.
    public static bool ShouldSend(bool watchedNow, float rateNow, float roll)
    {
        if (watchedNow) return true;
        if (!(rateNow > 0f)) return false;
        return roll < rateNow;
    }

    private void Awake()
    {
        if (instance != null && instance != this)
        {
            Destroy(this);
            return;
        }
        instance = this;
    }

    private void OnDestroy()
    {
        if (instance == this) instance = null;
    }

    private void Update()
    {
        try
        {
            GillaVoiceRecall.Pump();
        }
        catch (Exception e)
        {
            if (!told)
            {
                told = true;
                Debug.LogWarning("[GillaVoiceChecks] the voice recall couldn't follow the room's voice: " + e.Message);
            }
        }
        if (!GillaVoiceReports.On) return;
        float t = Time.unscaledTime;
        if (!asking && t >= nextHello && GillaVoiceReports.Ticket.Length > 0)
        {
            StartCoroutine(Hello());
        }
        if (sending || !InRoom()) return;
        long now = NowMs;
        if (string.IsNullOrEmpty(token) || (tokenUntil > 0 && now >= tokenUntil)) return;
        float c = Mathf.Clamp(chunk, 3f, 30f);
        if (now - decidedAt < (long)(c * 1000f)) return;
        decidedAt = now;
        GillaVoiceRecall.Recording me = GillaVoiceRecall.Self;
        if (me == null || me.SinceTalk > c || me.Seconds < 1f) return;     // you didn't talk in this chunk
        float roll = 1f;
        try { roll = Roll != null ? Roll() : 1f; } catch (Exception) { }
        bool watchedNow = Watched;
        if (!ShouldSend(watchedNow, Rate, roll)) return;
        byte[] wav = me.Wav(c, null);
        if (wav == null) return;
        StartCoroutine(Send(wav, watchedNow ? "watched" : "sampled"));
    }

    private static bool InRoom()
    {
        NetworkBootstrap boot = NetworkBootstrap.Instance;
        return boot != null && boot.Runner != null && boot.Runner.IsRunning;
    }

    private static byte[] MetaOf(string kind)
    {
        Meta m = new Meta();
        m.kind = kind;
        GillaVoiceReports.Where(out m.room, out m.label, out m.build);
        return Encoding.UTF8.GetBytes(JsonUtility.ToJson(m));
    }

    private IEnumerator Hello()
    {
        asking = true;
        bool ok = false;
        long code = 0;
        string said = null;
        Dictionary<string, string> headers = new Dictionary<string, string> { { "Content-Type", "application/json" } };
        yield return GillaVoiceReports.Post("hello", MetaOf("hello"), headers, (o, c, s) =>
        {
            ok = o;
            code = c;
            said = s;
        });
        asking = false;
        Answer a = ok ? Take(said) : null;
        if (a == null || !a.ok)
        {
            fails++;
            nextHello = Time.unscaledTime + GillaBackoff.Retry(fails, 60f, 1800f);
            if (fails == 1)
            {
                Debug.LogWarning("[GillaVoiceChecks] the voice server didn't answer hello (" + code + "): "
                    + GillaBotReport.Clean(a != null ? a.reason : said, 120));
            }
            yield break;
        }
        fails = 0;
        nextHello = Time.unscaledTime + GillaBackoff.Spread(Mathf.Clamp(every, 30f, 3600f), 0.1f);
    }

    private IEnumerator Send(byte[] wav, string kind)
    {
        sending = true;
        bool ok = false;
        long code = 0;
        string said = null;
        Dictionary<string, string> headers = new Dictionary<string, string>
        {
            { "Content-Type", "audio/wav" },
            { "X-Gilla-Token", token ?? "" },
            { "X-Gilla-Meta", Convert.ToBase64String(MetaOf(kind)) }
        };
        yield return GillaVoiceReports.Post("check", wav, headers, (o, c, s) =>
        {
            ok = o;
            code = c;
            said = s;
        });
        sending = false;
        if (!ok)
        {
            if (code == 401 || code == 403)
            {
                token = null;               // the token's no good: hello again for a new one
                nextHello = Time.unscaledTime;
            }
            else if (code == 429 || code >= 500)
            {
                decidedAt = NowMs + (long)(Mathf.Clamp(every, 30f, 3600f) * 1000f);
            }
            yield break;
        }
        Sent = Sent + 1;
        Take(said);
    }

    // The server's answer (null when it isn't one), taken in.
    private Answer Take(string json)
    {
        if (string.IsNullOrEmpty(json)) return null;
        Answer a = null;
        try { a = JsonUtility.FromJson<Answer>(json); }
        catch (Exception) { }
        if (a == null || !a.ok) return a;
        long now = NowMs;
        if (!string.IsNullOrEmpty(a.token))
        {
            token = a.token;
            tokenUntil = a.tokenUntil > 0 ? a.tokenUntil : now + 30L * 60000L;
        }
        watched = a.watch;
        watchUntil = a.watch ? a.watchUntil : 0;
        if (a.rate >= 0f && !float.IsNaN(a.rate)) rate = Mathf.Clamp01(a.rate);
        if (a.chunk > 0f) chunk = Mathf.Clamp(a.chunk, 3f, 30f);
        if (a.every > 0f) every = Mathf.Clamp(a.every, 30f, 3600f);
        if (a.busy) decidedAt = now + (long)(Mathf.Clamp(every, 30f, 3600f) * 1000f);
        if (a.heard)
        {
            Caught = Caught + 1;
            Debug.Log("[GillaVoiceChecks] the voice server heard something in a clip"
                + (string.IsNullOrEmpty(a.reason) ? "" : ": " + GillaBotReport.Clean(a.reason, 120)));
        }
        if (a.muted)
        {
            string left = a.until > 0 ? GillaModeration.Left(a.until - now) : a.minutes > 0 ? a.minutes + " min" : "?";
            Debug.Log("[GillaVoiceChecks] the voice server says you're muted (" + left + "): reading your account again");
            GillaModeration.CheckNow();
        }
        return a;
    }
}
