// ORIGINAL PROJECT ATTRIBUTION
// Please preserve the original developer credits and attribution.
// This project contains substantial restoration, development,
// optimization, and implementation work by the credited developer.
// Future modifications and contributions should retain existing
// attribution and acknowledge the original work.

// Reconstructed for the restored project from the shipped build's metadata (no method bodies survived).
// Notices when you've been stuck out of rooms for a while (signing in failing, rooms not joining)
// and, once, says why and at which step; then says again when you got back in and how long it took.
// Reports are scrubbed of anything that looks like an ID, address or e-mail before they go anywhere.
//
// Restored project: there is no report server (the shipped game's was its own), so unless TestUrl
// is set a report is only written to the log. It never retries in a loop: at most a few reports a
// session, each at most once.
using System;
using System.Collections;
using System.Collections.Generic;
using System.Text;
using System.Text.RegularExpressions;
using UnityEngine;
using UnityEngine.Networking;

public class GillaOfflineReport : MonoBehaviour
{
    private const float OutFor = 60f;      // stuck this long before it's worth a report
    private const int MostOut = 3;
    private const int MostBack = 3;
    private const float LookEvery = 1f;

    // Where reports go (tests, or a server of your own). None in this build.
    public static string TestUrl;

    public static string LastSent { get; private set; } = "";

    private static GillaOfflineReport instance;
    private readonly Decider decider = new Decider();
    private float nextLook;

    [Serializable]
    private class Body
    {
        public string offline;
        public string step;
        public string build;
        public int secs;
        public bool back;
        public string detail;
    }

    public class Report
    {
        public string Offline;
        public string Step;
        public int Secs;
        public bool Back;
    }

    // Decides, from what NetworkBootstrap shows each second, when there's something to report.
    public class Decider
    {
        private float outSince = -1f;
        private float lastLook = -1f;
        private string why;
        private string whyStep;
        private string told;
        private string toldStep;
        private int outSent;
        private int backSent;
        private readonly HashSet<string> sent = new HashSet<string>();

        public Report Step(bool inRoom, string shown, string step, bool skip, float now)
        {
            // A long gap (the headset slept, the app was paused): the time out doesn't count.
            if (lastLook >= 0f && now - lastLook > 30f && outSince >= 0f) outSince = now;
            lastLook = now;
            if (inRoom)
            {
                Report back = null;
                if (told != null && backSent < MostBack)
                {
                    backSent++;
                    back = new Report { Offline = told, Step = toldStep, Secs = Mathf0(now - outSince), Back = true };
                }
                Restart();
                return back;
            }
            if (skip)
            {
                Restart();
                return null;
            }
            if (outSince < 0f) outSince = now;
            if (!Waiting(shown) || why == null)
            {
                why = shown ?? "";
                whyStep = step ?? "";
            }
            if (told != null || outSent >= MostOut || now - outSince < OutFor) return null;
            if (Waiting(why)) return null;
            string key = why + "|" + whyStep;
            if (!sent.Add(key)) return null;
            told = why;
            toldStep = whyStep;
            outSent++;
            return new Report { Offline = why, Step = whyStep, Secs = Mathf0(now - outSince), Back = false };
        }

        // Shown while things are still on their way, not a reason for being out.
        public static bool Waiting(string reason)
        {
            if (string.IsNullOrEmpty(reason)) return true;
            string r = reason.ToUpperInvariant();
            return r.Contains("JOINING") || r.Contains("CONNECTING") || r.Contains("SIGNING IN") || r.Contains("WAITING");
        }

        private void Restart()
        {
            outSince = -1f;
            why = null;
            whyStep = null;
            told = null;
            toldStep = null;
        }

        private static int Mathf0(float secs)
        {
            return secs <= 0f ? 0 : Mathf.RoundToInt(secs);
        }
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void Forget()
    {
        instance = null;
        LastSent = "";
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void Boot()
    {
        Make();
    }

    public static GillaOfflineReport Make()
    {
        if (instance != null) return instance;
        GameObject go = new GameObject("GillaOfflineReport");
        DontDestroyOnLoad(go);
        instance = go.AddComponent<GillaOfflineReport>();
        return instance;
    }

    private void Update()
    {
        float now = Time.unscaledTime;
        if (now < nextLook) return;
        nextLook = now + LookEvery;
        NetworkBootstrap boot = NetworkBootstrap.Instance;
        if (boot == null) return;   // not in the lobby (the loading screen): nothing to say
        bool inRoom = !boot.Joining && boot.Runner != null && boot.Runner.IsRunning;
        string shown = boot.Joining ? "JOINING" : boot.RoomLabel;
        // You left on purpose, or the account can't play: not something to report.
        bool skip = shown == "NOT CONNECTED" || shown == "AWAY" || shown == "KICKED" || GillaCloud.Banned || GillaIdle.Away;
        Report r = decider.Step(inRoom, shown, StepNow(boot), skip, now);
        if (r != null) StartCoroutine(Send(r));
    }

    // Where getting into a room is up to.
    private static string StepNow(NetworkBootstrap boot)
    {
        if (Application.internetReachability == NetworkReachability.NotReachable) return "no internet";
        if (!GillaCloud.SignedIn)
        {
            return string.IsNullOrEmpty(GillaCloud.Problem) ? "signing in" : "sign-in failed";
        }
        if (boot.Joining) return "joining";
        if (boot.Runner == null) return "no room yet";
        return boot.Runner.IsRunning ? "in a room" : "room ended";
    }

    private static string DetailNow(Report r)
    {
        StringBuilder sb = new StringBuilder();
        string why = NetworkBootstrap.Instance != null ? NetworkBootstrap.Instance.OfflineWhy : "";
        if (!string.IsNullOrEmpty(why)) sb.Append("shown: ").Append(why).Append("; ");
        if (!string.IsNullOrEmpty(GillaCloud.Problem)) sb.Append("sign-in: ").Append(GillaCloud.Problem).Append("; ");
        if (!string.IsNullOrEmpty(GillaNetWatch.LastWhy)) sb.Append("last room: ").Append(GillaNetWatch.LastWhy).Append("; ");
        if (!string.IsNullOrEmpty(GillaPlayFabRoute.LastWhy)) sb.Append("playfab: ").Append(GillaPlayFabRoute.LastWhy).Append(" via ").Append(GillaPlayFabRoute.Via).Append("; ");
        sb.Append("net: ").Append(Application.internetReachability);
        string s = sb.ToString();
        return s.Length > 400 ? s.Substring(0, 400) : s;
    }

    private static readonly Regex Private = new Regex(
        @"[\w.+-]+@[\w-]+\.[\w.]+|\b\d{1,3}(\.\d{1,3}){3}\b|\b[0-9A-Fa-f]{12,}\b|\b[0-9a-f]{8}-[0-9a-f]{4}-[0-9a-f]{4}-[0-9a-f]{4}-[0-9a-f]{12}\b|\b\d{9,}\b",
        RegexOptions.Compiled);

    // Takes out e-mails, IP addresses, long hex/number IDs and GUIDs.
    public static string Scrub(string s)
    {
        if (string.IsNullOrEmpty(s)) return "";
        return Private.Replace(s, m => new string('*', Mathf.Min(m.Value.Length, 8)));
    }

    private IEnumerator Send(Report r)
    {
        Body b = new Body();
        b.offline = Scrub(r.Offline);
        b.step = Scrub(r.Step);
        b.build = GillaIntegrity.Build != null ? GillaIntegrity.Build.code.ToString() : Application.version;
        b.secs = r.Secs;
        b.back = r.Back;
        b.detail = Scrub(DetailNow(r));
        string body = JsonUtility.ToJson(b);
        string summary = (r.Back ? "back in after " : "out for ") + r.Secs + " s: " + b.offline + " (" + b.step + ")";
        List<string> ways = new List<string>();
        if (!string.IsNullOrEmpty(TestUrl)) ways.Add(TestUrl);
        if (ways.Count == 0)
        {
            LastSent = summary;
            Debug.Log("[GillaOfflineReport] " + summary + " - " + b.detail);
            yield break;
        }
        for (int i = 0; i < ways.Count; i++)
        {
            UnityWebRequest request = new UnityWebRequest(ways[i], "POST");
            try
            {
                request.uploadHandler = new UploadHandlerRaw(Encoding.UTF8.GetBytes(body));
                request.downloadHandler = new DownloadHandlerBuffer();
                request.SetRequestHeader("Content-Type", "application/json");
                request.timeout = 10;
                yield return request.SendWebRequest();
                if (request.result == UnityWebRequest.Result.Success)
                {
                    LastSent = summary;
                    yield break;
                }
            }
            finally
            {
                request.Dispose();
            }
        }
        Debug.Log("[GillaOfflineReport] couldn't send: " + summary);
    }
}
