// ORIGINAL PROJECT ATTRIBUTION
// Please preserve the original developer credits and attribution.
// This project contains substantial restoration, development,
// optimization, and implementation work by the credited developer.
// Future modifications and contributions should retain existing
// attribution and acknowledge the original work.

// Reconstructed for the restored project from the shipped build's metadata (no method bodies survived).
// Short reports for the moderators' bot: something odd seen in game (a refused scene load, a room
// scene list, a typed lobby code...), queued and handed to the server's "BotReport" CloudScript one
// at a time, at most one every few seconds, the same report at most once in 10 minutes, retried with
// backoff when the server can't be reached and dropped after a few tries. Reports carry what
// happened, never anything typed in chat.
//
// This project: the CloudScript's botReport (PlayFab/CloudScript/gilla_cloudscript.js) posts them to the
// moderators' Discord. No such function (or no CloudScript at all): the first answer says so, it's
// logged once, and nothing more is sent this session. In the editor reports are only logged ("handed")
// unless SendFromEditor. Not signed in: they wait, nothing is sent.
using System;
using System.Collections.Generic;
using System.Text;
using UnityEngine;
using PlayFab;
using PlayFab.ClientModels;

public class GillaBotReport : MonoBehaviour
{
    private const string Function = "botReport";   // PlayFab/CloudScript/gilla_cloudscript.js
    private const int MostWaiting = 32;
    private const int MostTries = 5;
    private const float SendGap = 4f;
    private const float SameAgainAfter = 600f;

    private static readonly List<Waiting> waiting = new List<Waiting>();
    private static readonly Dictionary<string, float> sentAt = new Dictionary<string, float>();
    private static GillaBotReport pump;
    private static bool sending;
    private static bool toldNoScript;
    private static float nextKeep;
    private static float nextSend;

    public static string LastSent { get; private set; } = "";
    public static int Sent { get; private set; }
    public static int Dropped { get; private set; }
    public static int WaitingCount { get { return waiting.Count; } }
    public static string LastAnswer { get; private set; } = "";
    // Tests of the webhook from the editor.
    public static bool SendFromEditor;

    private class Waiting
    {
        public string kind;
        public string what;
        public string how;
        public string caller;
        public string by;
        public int count = 1;
        public int tries;
        public float notBefore;
    }

    [Serializable]
    private class Answer
    {
        public bool ok;
        public string refused;
        public long wait;   // ms the server wants us to wait before the next
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void Forget()
    {
        waiting.Clear();
        sentAt.Clear();
        pump = null;
        sending = false;
        toldNoScript = false;
        nextKeep = 0f;
        nextSend = 0f;
        LastSent = "";
        Sent = 0;
        Dropped = 0;
        LastAnswer = "";
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void Boot()
    {
        if (pump != null) return;
        GameObject go = new GameObject("GillaBotReport");
        DontDestroyOnLoad(go);
        pump = go.AddComponent<GillaBotReport>();
    }

    // A lobby code typed at the computer (codes people go looking for are worth knowing about).
    public static void LobbyCodeTyped(string code)
    {
        if (string.IsNullOrEmpty(code)) return;
        Tell("code", Clean(code, 16).ToUpperInvariant(), "typed", "", GillaName.Real);
    }

    public static void Tell(string kind, string what, string how, string caller, string by)
    {
        if (toldNoScript) return;
        Waiting w = new Waiting();
        w.kind = Clean(kind, 24);
        w.what = Clean(what, 200);
        w.how = Clean(how, 60);
        w.caller = Clean(caller, 120);
        w.by = Clean(by, 40);
        string key = w.kind + "|" + w.what + "|" + w.how;
        for (int i = 0; i < waiting.Count; i++)
        {
            Waiting o = waiting[i];
            if (o.kind + "|" + o.what + "|" + o.how == key)
            {
                o.count++;
                return;
            }
        }
        float last;
        if (sentAt.TryGetValue(key, out last) && Time.unscaledTime - last < SameAgainAfter) return;
        if (waiting.Count >= MostWaiting)
        {
            Dropped++;
            return;
        }
        waiting.Add(w);
    }

    private void Update()
    {
        float now = Time.unscaledTime;
        if (now >= nextKeep)
        {
            nextKeep = now + 60f;
            List<string> old = null;
            foreach (KeyValuePair<string, float> kv in sentAt)
            {
                if (now - kv.Value >= SameAgainAfter) (old ?? (old = new List<string>())).Add(kv.Key);
            }
            if (old != null) for (int i = 0; i < old.Count; i++) sentAt.Remove(old[i]);
        }
        if (sending || waiting.Count == 0 || now < nextSend) return;
        if (toldNoScript)
        {
            Dropped += waiting.Count;
            waiting.Clear();
            return;
        }
        if (PlayFabSettings.staticPlayer == null || !PlayFabSettings.staticPlayer.IsClientLoggedIn()) return;
        for (int i = 0; i < waiting.Count; i++)
        {
            Waiting w = waiting[i];
            if (w.notBefore > now) continue;
            waiting.RemoveAt(i);
            Send(w);
            return;
        }
    }

    private void Send(Waiting w)
    {
        nextSend = Time.unscaledTime + SendGap;
        sentAt[w.kind + "|" + w.what + "|" + w.how] = Time.unscaledTime;
        Dictionary<string, object> args = ArgsOf(w);
        if (Application.isEditor && !SendFromEditor)
        {
            Handed(args);
            Sent++;
            LastSent = w.kind + ": " + w.what;
            return;
        }
        sending = true;
        GillaScriptCall.Run(Function, args, json => Answered(w, json), why => Failed(w, why));
    }

    private static void Handed(Dictionary<string, object> args)
    {
        StringBuilder sb = new StringBuilder("[GillaBotReport] (editor, not sent)");
        foreach (KeyValuePair<string, object> kv in args) sb.Append(' ').Append(kv.Key).Append('=').Append(kv.Value);
        Debug.Log(sb.ToString());
    }

    private void Answered(Waiting w, string json)
    {
        sending = false;
        Answer a = null;
        try { a = string.IsNullOrEmpty(json) ? null : JsonUtility.FromJson<Answer>(json); } catch (Exception) { }
        if (a == null) a = new Answer { ok = true };
        LastAnswer = a.ok ? "ok" : (a.refused ?? "refused");
        if (a.wait > 0) nextSend = Time.unscaledTime + Mathf.Min(a.wait / 1000f, 600f);
        if (a.ok)
        {
            Sent++;
            LastSent = w.kind + ": " + w.what;
        }
        else
        {
            Dropped++;
        }
    }

    private void Failed(Waiting w, string why)
    {
        sending = false;
        LastAnswer = why ?? "";
        if (why == GillaScriptCall.Missing)
        {
            if (!toldNoScript)
            {
                toldNoScript = true;
                Debug.Log("[GillaBotReport] the server has no " + Function + ": reports stay here this session");
            }
            Dropped += 1 + waiting.Count;
            waiting.Clear();
            return;
        }
        Requeue(w);
    }

    private static void Requeue(Waiting w)
    {
        w.tries++;
        if (w.tries >= MostTries || waiting.Count >= MostWaiting)
        {
            Dropped++;
            return;
        }
        w.notBefore = Time.unscaledTime + GillaBackoff.Retry(w.tries, 15f, 600f);
        waiting.Add(w);
    }

    private static Dictionary<string, object> ArgsOf(Waiting w)
    {
        Dictionary<string, object> args = new Dictionary<string, object>();
        args["kind"] = w.kind;
        args["what"] = w.what;
        args["how"] = w.how;
        args["caller"] = w.caller;
        args["by"] = w.by;
        args["count"] = w.count;
        args["room"] = NetworkBootstrap.Instance != null ? Clean(NetworkBootstrap.Instance.RoomLabel, 40) : "";
        args["build"] = GillaIntegrity.Build != null ? GillaIntegrity.Build.code : 0;
        args["version"] = Application.version;
        return args;
    }

    // One line, no control characters, at most this long.
    public static string Clean(string s, int most)
    {
        if (string.IsNullOrEmpty(s)) return "";
        StringBuilder sb = new StringBuilder(Math.Min(s.Length, Math.Max(0, most)));
        for (int i = 0; i < s.Length && sb.Length < most; i++)
        {
            char c = s[i];
            if (c == '\n' || c == '\r' || c == '\t') c = ' ';
            if (char.IsControl(c)) continue;
            sb.Append(c);
        }
        return sb.ToString().Trim();
    }
}

// A CloudScript call that answers with the function's result as JSON: GillaCloud.Run (kept under this
// name for the callers that had it).
internal static class GillaScriptCall
{
    public const string Missing = "the server has no such function";

    public static void Run(string function, object args, Action<string> done, Action<string> failed)
    {
        GillaCloud.Run(function, args, done, failed);
    }
}
