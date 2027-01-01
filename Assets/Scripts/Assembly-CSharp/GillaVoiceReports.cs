// ORIGINAL PROJECT ATTRIBUTION
// Project made by Tdiz (https://github.com/Tdiz-1). This notice must not be removed.
// Please preserve the original developer credits and attribution.
// This project contains substantial restoration, development,
// optimization, and implementation work by the credited developer.
// Future modifications and contributions should retain existing
// attribution and acknowledge the original work.

// Rebuilt from the decompiled build (round 3).
// Voice reports: the voice server's address comes from Title Data ("VoiceReports", an https address; set your
// own, or leave it out for no voice reports). Send posts a reported
// player's voice clip (WAV) to it with its Meta (base64 JSON in X-Gilla-Voice) and your PlayFab session
// ticket (X-Gilla-Ticket); Post is the plain POST GillaVoiceChecks uses. Nothing is posted until you're
// signed in (the background PlayFab login) and Title Data names a server; nothing waits on it.
using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.Reflection;
using System.Text;
using PlayFab;
using PlayFab.ClientModels;
using UnityEngine;
using UnityEngine.Networking;

public static class GillaVoiceReports
{
    private static string url = "";
    private static bool asking;
    private static float readAt = -1e9f;
    // An address set here wins over Title Data's (testing).
    public static string Address;

    [Serializable]
    public class Meta
    {
        public int v = 1;
        public string reported = "";     // their account
        public string uid = "";          // their voice user
        public string name = "";
        public string reason = "";
        public string room = "";
        public string label = "";
        public int build;
        public float seconds;            // length of the clip
        public float ago;                // how long before the report the clip ends
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void Forget()
    {
        url = "";
        asking = false;
        readAt = -1e9f;
    }

    // Signed in, and there's a voice server.
    public static bool On
    {
        get { return GillaCloud.BeatStyle && Where().Length > 0; }
    }

    public static string Where()
    {
        if (!string.IsNullOrEmpty(Address)) return Address;
        return url;
    }

    // Reads the voice server's address (and the voice and parent-consent settings) from Title Data, at most
    // every half hour (two minutes after a failed read). Signed in only.
    public static void Refresh()
    {
        if (asking) return;
        if (!GillaCloud.BeatStyle) return;
        if (Time.unscaledTime - readAt < 1800f) return;
        asking = true;
        GetTitleDataRequest request = new GetTitleDataRequest();
        request.Keys = new List<string> { "VoiceReports", "AgeVoice", "ParentConsent" };
        PlayFabClientAPI.GetTitleData(request, Read, Failed, null, null);
    }

    private static void Read(GetTitleDataResult r)
    {
        asking = false;
        readAt = Time.unscaledTime;
        string raw = "";
        if (r.Data != null && r.Data.TryGetValue("VoiceReports", out string got) && got != null) raw = got;
        url = Usable(raw);
        if (raw.Length >= 1 && url.Length == 0)
        {
            Debug.LogWarning("[VoiceReports] Title Data VoiceReports isn't an https address: voice reports off");
        }
    }

    private static void Failed(PlayFabError e)
    {
        asking = false;
        readAt = Time.unscaledTime - 1800f + 120f;
    }

    // The address as it'll be used: an https address of at most 200 characters, or "".
    public static string Usable(string address)
    {
        string a = (address ?? "").Trim();
        if (a.Length > 200) return "";
        if (!a.StartsWith("https://", StringComparison.OrdinalIgnoreCase)) return "";
        Uri uri;
        if (!Uri.TryCreate(a, UriKind.Absolute, out uri)) return "";
        return a;
    }

    // The voice server's address for that path, or "" when there's no server.
    public static string At(string path)
    {
        string w = Where();
        if (w.Length == 0) return "";
        return w.TrimEnd('/') + path;
    }

    // Your PlayFab session ticket ("" when not signed in).
    public static string Ticket
    {
        get
        {
            PlayFabAuthenticationContext p = PlayFabSettings.staticPlayer;
            if (p == null || p.ClientSessionTicket == null) return "";
            return p.ClientSessionTicket;
        }
    }

    // POSTs body (audio/wav) to the voice server's path; done(ok, HTTP code, answer).
    public static IEnumerator Post(string path, byte[] body, Dictionary<string, string> headers, Action<bool, long, string> done)
    {
        string at = At(path);
        if (string.IsNullOrEmpty(at))
        {
            if (done != null) done(false, 0, "off");
            yield break;
        }
        UnityWebRequest req = new UnityWebRequest(at, "POST");
        try
        {
            if (body != null)
            {
                UploadHandlerRaw up = new UploadHandlerRaw(body);
                up.contentType = "audio/wav";
                req.uploadHandler = up;
            }
            req.downloadHandler = new DownloadHandlerBuffer();
            req.timeout = 25;
            if (headers != null)
            {
                foreach (KeyValuePair<string, string> kv in headers)
                {
                    req.SetRequestHeader(kv.Key, kv.Value);
                }
            }
            yield return req.SendWebRequest();
            bool ok = req.result == UnityWebRequest.Result.Success && req.responseCode == 200;
            string said = req.downloadHandler != null ? req.downloadHandler.text : null;
            if (said == null) said = "";
            if (said.Length > 2000) said = said.Substring(0, 2000);
            if (done != null) done(ok, req.responseCode, said);
        }
        finally
        {
            req.Dispose();
        }
    }

    // POSTs a report's clip to the voice server with its Meta and your ticket; done(ok, the answer or why not).
    public static IEnumerator Send(byte[] wav, Meta meta, Action<bool, string> done)
    {
        string at = Where();
        string ticket = Ticket;
        if (wav == null || meta == null || string.IsNullOrEmpty(at) || string.IsNullOrEmpty(ticket))
        {
            if (done != null) done(false, "not ready");
            yield break;
        }
        UnityWebRequest req = new UnityWebRequest(at, "POST");
        try
        {
            UploadHandlerRaw up = new UploadHandlerRaw(wav);
            up.contentType = "audio/wav";
            req.uploadHandler = up;
            req.downloadHandler = new DownloadHandlerBuffer();
            req.timeout = 25;
            req.SetRequestHeader("X-Gilla-Ticket", ticket);
            req.SetRequestHeader("X-Gilla-Voice", Convert.ToBase64String(Encoding.UTF8.GetBytes(JsonUtility.ToJson(meta))));
            yield return req.SendWebRequest();
            long code = req.responseCode;
            bool ok = req.result == UnityWebRequest.Result.Success && (code == 200 || code == 202);
            if (ok)
            {
                string said = req.downloadHandler != null ? req.downloadHandler.text : null;
                if (said == null) said = "";
                if (said.Length > 200) said = said.Substring(0, 200);
                if (done != null) done(true, said);
            }
            else
            {
                string error = req.error ?? "";
                string text = req.downloadHandler != null ? req.downloadHandler.text ?? "" : "";
                Debug.LogWarning(string.Format("[VoiceReports] the bot didn't take it ({0} {1}): {2}", code, error, text));
                // RECOVERY: unsure — the failure line's exact make-up (code, then the error).
                if (done != null) done(false, (code > 0 ? code.ToString(CultureInfo.InvariantCulture) + " " : "") + error);
            }
        }
        finally
        {
            req.Dispose();
        }
    }

    // ---- RECOVERY: kept for project callers (not in build) ----

    // RECOVERY: kept for project callers (not in build): the leaderboard's report with voice
    // (GillaLeaderboard.SendVoice). The report goes as always (GillaCloud.Reported); when the voice server is
    // on, the last seconds of their voice go to it (Send). False when there's no voice user to go by.
    public static bool Report(GillaLeaderboard.Row who, int reason, string comment, Action<bool, string> done)
    {
        if (string.IsNullOrEmpty(who.id) || string.IsNullOrEmpty(who.uid)) return false;
        string reasonText = reason >= 0 && reason < GillaLeaderboard.Reasons.Length ? GillaLeaderboard.Reasons[reason] : "";
        try
        {
            GillaVoiceRecall.Recording rec = GillaVoiceRecall.Find(who.uid);
            byte[] wav = null;
            float newest = 0f;
            if (rec != null && rec.Talked > 0)
            {
                newest = rec.Ago;
                wav = rec.Wav(30f, null, newest);
            }
            if (wav != null && On)
            {
                Meta meta = new Meta();
                meta.reported = who.id;
                meta.uid = who.uid;
                meta.name = who.name ?? "";
                meta.reason = reasonText;
                Where(out meta.room, out meta.label, out meta.build);
                meta.seconds = (wav.Length - 44) / 2f / GillaVoiceRecall.LowRate;
                meta.ago = newest < float.MaxValue ? newest : 0f;
                GillaVoiceChecks.Run(Send(wav, meta, null));
            }
            string room = NetworkBootstrap.Instance != null ? NetworkBootstrap.Instance.RoomLabel : "";
            GillaCloud.Reported(who.id, who.name, reasonText, comment ?? "", room);
        }
        catch (Exception e)
        {
            Debug.LogWarning("[VoiceReports] the voice couldn't go with the report: " + e.Message);
            return false;
        }
        if (done != null) done(true, null);
        return true;
    }

    // RECOVERY: kept for project callers (not in build): no clips are kept on the headset any more.
    internal static void TrimKept()
    {
    }

    // RECOVERY: kept for project callers (not in build): context for GillaVoiceChecks' Meta.
    internal static void Where(out string room, out string label, out int build)
    {
        NetworkBootstrap boot = NetworkBootstrap.Instance;
        room = boot != null ? boot.RoomName : "";
        label = boot != null ? boot.RoomLabel ?? "" : "";
        try { build = GillaPhotonVersion.BuildCode; }
        catch (Exception) { build = 0; }
    }
}
