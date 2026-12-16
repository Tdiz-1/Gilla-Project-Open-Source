// ORIGINAL PROJECT ATTRIBUTION
// Please preserve the original developer credits and attribution.
// This project contains substantial restoration, development,
// optimization, and implementation work by the credited developer.
// Future modifications and contributions should retain existing
// attribution and acknowledge the original work.

// Restored for the rebuilt project from the shipped build's metadata (no method bodies survived).
// Voice reports: a report of a player for something said (the leaderboard's HATE SPEECH and TOXIC
// BEHAVIOUR, GillaLeaderboard.VoiceReason) goes with the last seconds of their voice
// (GillaVoiceRecall). The build posted the clip and its Meta to a voice server of its own (its address
// in the title's Title Data, Address), signed with your PlayFab session ticket so the server can tell
// who's reporting; the same server answered GillaVoiceChecks.
//
// This project (reports go through the PlayFab CloudScript reportPlayer, which posts them to the
// moderators' Discord): Report, the leaderboard's SendVoice, sends the report there as always
// (GillaCloud.Reported) with a short summary of the voice added to its comment: how long they talked
// in what's kept, in how many bursts, how loud, when they were last heard, and who else was talking.
// The clip itself stays on the reporter's headset (Application.persistentDataPath/VoiceReports, the
// newest few only, deleted after two weeks): CloudScript can't post a file to Discord, and the
// webhook's address must never be in the game. Audio only goes anywhere once UploadAudio is turned on
// AND Title Data names a voice server (https, never a Discord webhook: Title Data is readable by
// every player): TODO(voice-upload) below.
using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;
using System.Threading;
using PlayFab;
using PlayFab.ClientModels;
using UnityEngine;
using UnityEngine.Networking;

public static class GillaVoiceReports
{
    // The Title Data key naming the voice server (an https address).
    public const string Address = "VoiceReports";
    public const float ClipSeconds = 30f;       // how much of their voice goes with a report
    private const float ReadEvery = 600f;
    private const float ReadAgain = 120f;
    private const int Timeout = 20;
    private const int KeepClips = 5;
    private const int KeepDays = 14;
    private const int MostSummary = 200;
    private const string Folder = "VoiceReports";

    // TODO(voice-upload): set UploadByDefault (or UploadAudio at run time) and put a voice server's https
    // address in Title Data under Address to post voice clips: report clips to <server>/report,
    // GillaVoiceChecks' hello / check to <server>/hello and <server>/check. Off (as shipped here): no Title
    // Data is read, nothing is posted, report clips stay on the headset. Players should be told (GillaTerms)
    // before this is turned on.
    private const bool UploadByDefault = false;
    public static bool UploadAudio = UploadByDefault;

    private static string url;
    private static bool asking;
    private static float readAt = -1f;

    // The last report's voice summary and kept clip (for tests and the log).
    public static string LastSummary { get; private set; }
    public static string LastClip { get; private set; }

    [Serializable]
    public class Meta
    {
        public int v = 1;
        public string reported;      // their account
        public string uid;           // their voice user
        public string name;
        public string reason;
        public string room;
        public string label;
        public int build;
        public float seconds;        // length of the clip
        public float ago;            // how long before the report the clip ends
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void Forget()
    {
        url = null;
        asking = false;
        readAt = -1f;
        LastSummary = null;
        LastClip = null;
        UploadAudio = UploadByDefault;
    }

    // There's a voice server to post to (and posting is on). Reads Title Data now and then (main thread).
    public static bool On
    {
        get
        {
            if (!UploadAudio) return false;
            float now = Time.realtimeSinceStartup;
            if (readAt < 0f || now - readAt > (url == null ? ReadAgain : ReadEvery)) Refresh();
            return Where() != null;
        }
    }

    private static string Where()
    {
        return UploadAudio ? url : null;
    }

    // Reads the voice server's address from Title Data (signed in only).
    public static void Refresh()
    {
        if (asking || !UploadAudio) return;
        if (PlayFabSettings.staticPlayer == null || !PlayFabSettings.staticPlayer.IsClientLoggedIn()) return;
        asking = true;
        readAt = Time.realtimeSinceStartup;
        try
        {
            PlayFabClientAPI.GetTitleData(new GetTitleDataRequest { Keys = new List<string> { Address } },
                r =>
                {
                    asking = false;
                    readAt = Time.realtimeSinceStartup;
                    string got = null;
                    if (r != null && r.Data != null) r.Data.TryGetValue(Address, out got);
                    string was = url;
                    url = Usable(got);
                    if (url != was)
                    {
                        Debug.Log(url != null ? "[GillaVoiceReports] voice server: " + url
                            : "[GillaVoiceReports] no usable voice server in Title Data (" + Address + ")");
                    }
                },
                e =>
                {
                    asking = false;
                    readAt = Time.realtimeSinceStartup;
                },
                null, null);
        }
        catch (Exception e)
        {
            asking = false;
            Debug.LogWarning("[GillaVoiceReports] couldn't read Title Data: " + e.Message);
        }
    }

    // The address as it'll be used (https, no trailing slash), or null when it can't be: never a Discord
    // webhook (Title Data is every player's to read, and anyone could post to it).
    public static string Usable(string address)
    {
        if (string.IsNullOrEmpty(address)) return null;
        string a = address.Trim().Trim('"').TrimEnd('/');
        Uri uri;
        if (!Uri.TryCreate(a, UriKind.Absolute, out uri)) return null;
        bool local = uri.IsLoopback;
        if (uri.Scheme != Uri.UriSchemeHttps && !(local && Application.isEditor && uri.Scheme == Uri.UriSchemeHttp)) return null;
        string host = uri.Host.ToLowerInvariant();
        if (host.EndsWith("discord.com") || host.EndsWith("discordapp.com")) return null;
        if (uri.AbsolutePath.IndexOf("webhook", StringComparison.OrdinalIgnoreCase) >= 0) return null;
        if (!string.IsNullOrEmpty(uri.UserInfo)) return null;
        return a;
    }

    // The voice server's address for that path, or null when there's no server.
    public static string At(string path)
    {
        string w = Where();
        if (w == null) return null;
        return string.IsNullOrEmpty(path) ? w : w + "/" + path.TrimStart('/');
    }

    // Your PlayFab session ticket ("" when not signed in): the voice server checks it with PlayFab.
    public static string Ticket
    {
        get
        {
            PlayFabAuthenticationContext p = PlayFabSettings.staticPlayer;
            if (p == null || !p.IsClientLoggedIn()) return "";
            return p.ClientSessionTicket ?? "";
        }
    }

    // POSTs body to the voice server's path; done(ok, HTTP code, answer or error).
    public static IEnumerator Post(string path, byte[] body, Dictionary<string, string> headers, Action<bool, long, string> done)
    {
        string at = At(path);
        if (at == null)
        {
            Done(done, false, 0, "no voice server");
            yield break;
        }
        UnityWebRequest req = new UnityWebRequest(at, UnityWebRequest.kHttpVerbPOST);
        try
        {
            req.uploadHandler = new UploadHandlerRaw(body ?? new byte[0]);
            req.downloadHandler = new DownloadHandlerBuffer();
            req.timeout = Timeout;
            string type = "application/json";
            if (headers != null)
            {
                foreach (KeyValuePair<string, string> kv in headers)
                {
                    if (string.IsNullOrEmpty(kv.Key) || kv.Value == null) continue;
                    if (string.Equals(kv.Key, "Content-Type", StringComparison.OrdinalIgnoreCase)) type = kv.Value;
                    else req.SetRequestHeader(kv.Key, kv.Value);
                }
            }
            req.uploadHandler.contentType = type;
            req.SetRequestHeader("Content-Type", type);
            string ticket = Ticket;
            if (ticket.Length > 0) req.SetRequestHeader("X-Authorization", ticket);
            yield return req.SendWebRequest();
            bool ok = req.result == UnityWebRequest.Result.Success;
            string said = req.downloadHandler != null ? req.downloadHandler.text : null;
            Done(done, ok, req.responseCode, ok ? said : (req.error ?? said ?? ""));
        }
        finally
        {
            req.Dispose();
        }
    }

    // POSTs a report's clip and its Meta to the voice server (multipart: "meta" JSON, "voice" WAV).
    public static IEnumerator Send(byte[] wav, Meta meta, Action<bool, string> done)
    {
        string at = At("report");
        if (at == null || wav == null || meta == null)
        {
            Done(done, false, at == null ? "no voice server" : "nothing to send");
            yield break;
        }
        List<IMultipartFormSection> form = new List<IMultipartFormSection>();
        form.Add(new MultipartFormDataSection("meta", JsonUtility.ToJson(meta), "application/json"));
        form.Add(new MultipartFormFileSection("voice", wav, "voice.wav", "audio/wav"));
        UnityWebRequest req = UnityWebRequest.Post(at, form);
        try
        {
            req.timeout = Timeout * 2;
            string ticket = Ticket;
            if (ticket.Length > 0) req.SetRequestHeader("X-Authorization", ticket);
            yield return req.SendWebRequest();
            bool ok = req.result == UnityWebRequest.Result.Success;
            Done(done, ok, ok ? null : (req.responseCode > 0 ? "HTTP " + req.responseCode : req.error));
        }
        finally
        {
            req.Dispose();
        }
    }

    private static void Done(Action<bool, long, string> done, bool ok, long code, string said)
    {
        if (done == null) return;
        try { done(ok, code, said); }
        catch (Exception e) { Debug.LogWarning("[GillaVoiceReports] " + e.Message); }
    }

    private static void Done(Action<bool, string> done, bool ok, string why)
    {
        if (done == null) return;
        try { done(ok, why); }
        catch (Exception e) { Debug.LogWarning("[GillaVoiceReports] " + e.Message); }
    }

    // ---- the leaderboard's report with voice (GillaLeaderboard.SendVoice) ----

    // Sends the report (reportPlayer) with a summary of their voice, keeps the clip on the headset (or,
    // uploads on, posts it), and says done(true). False when there's no voice user to go by: the
    // leaderboard sends it as a plain report then.
    public static bool Report(GillaLeaderboard.Row who, int reason, string comment, Action<bool, string> done)
    {
        if (string.IsNullOrEmpty(who.id) || string.IsNullOrEmpty(who.uid)) return false;
        string summary;
        try
        {
            string reasonText = reason >= 0 && reason < GillaLeaderboard.Reasons.Length ? GillaLeaderboard.Reasons[reason] : "";
            GillaVoiceRecall.Recording rec = GillaVoiceRecall.Find(who.uid);
            byte[] wav = null;
            float newest = 0f;
            if (rec != null && rec.Talked > 0)
            {
                newest = rec.Ago;
                wav = rec.Wav(ClipSeconds, null, newest);
            }
            Meta meta = new Meta();
            meta.reported = who.id;
            meta.uid = who.uid;
            meta.name = who.name;
            meta.reason = reasonText;
            meta.room = RoomName();
            meta.label = RoomLabel();
            meta.build = BuildCode();
            meta.seconds = wav != null ? (wav.Length - 44) / 2f / GillaVoiceRecall.LowRate : 0f;
            meta.ago = wav != null && newest < float.MaxValue ? newest : 0f;
            string clip = "";
            if (wav != null)
            {
                if (On)
                {
                    GillaVoiceChecks.Run(Send(wav, meta, (ok, why) =>
                    {
                        if (ok) Debug.Log("[GillaVoiceReports] " + meta.name + "'s voice went to the voice server");
                        else Debug.LogWarning("[GillaVoiceReports] " + meta.name + "'s voice didn't go to the voice server: " + why);
                    }));
                    clip = "clip to voice server";
                }
                else
                {
                    LastClip = Keep(wav, meta);
                    clip = LastClip != null ? "clip kept on reporter's headset" : "";
                }
            }
            summary = Summary(who.uid, ClipSeconds);
            if (clip.Length > 0) summary += "; " + clip;
            if (summary.Length > MostSummary) summary = summary.Substring(0, MostSummary);
            LastSummary = summary;
            string room = NetworkBootstrap.Instance != null ? NetworkBootstrap.Instance.RoomLabel : "";
            // the voice's summary goes as the report's own voice field (CloudScript reportPlayer: "Voice")
            GillaCloud.Reported(who.id, who.name, reasonText, comment ?? "", room, summary);
        }
        catch (Exception e)
        {
            Debug.LogWarning("[GillaVoiceReports] the voice couldn't go with the report: " + e.Message);
            return false;
        }
        Debug.Log("[GillaVoiceReports] report of " + who.name + " with " + summary);
        Done(done, true, null);
        return true;
    }

    // What's kept of that voice user's voice (the newest seconds of it), and who else was talking, in a line.
    public static string Summary(string user, float seconds)
    {
        StringBuilder sb = new StringBuilder(160);
        GillaVoiceRecall.Recording rec = GillaVoiceRecall.Find(user);
        GillaVoiceRecall.Heard h = rec != null ? rec.Look(seconds) : new GillaVoiceRecall.Heard();
        if (rec == null || h.talk < 0.1f)
        {
            sb.Append("voice: not heard from them");
            if (rec != null && h.sinceTalk < float.MaxValue) sb.Append(" (last ").Append(Secs(h.sinceTalk)).Append(" ago)");
        }
        else
        {
            sb.Append("voice: ").Append(Secs(h.talk)).Append(" talk in ").Append(Secs(h.held)).Append(" kept, ")
              .Append(h.bursts).Append(h.bursts == 1 ? " burst" : " bursts").Append(" (max ").Append(Secs(h.longest)).Append("), peak ")
              .Append(Mathf.RoundToInt(h.peak * 100f).ToString(CultureInfo.InvariantCulture)).Append('%');
            if (h.loud >= 0.1f) sb.Append(", loud ").Append(Secs(h.loud));
            sb.Append(", last ").Append(Secs(h.sinceTalk)).Append(" ago");
        }
        // who else was talking
        List<KeyValuePair<string, float>> others = new List<KeyValuePair<string, float>>();
        foreach (string u in GillaVoiceRecall.Users)
        {
            if (u == user) continue;
            GillaVoiceRecall.Recording r = GillaVoiceRecall.Find(u);
            if (r == null || r.Talked <= 0) continue;
            float talk = r.Look(seconds).talk;
            if (talk >= 0.5f) others.Add(new KeyValuePair<string, float>(u, talk));
        }
        if (others.Count > 0)
        {
            others.Sort((a, b) => b.Value.CompareTo(a.Value));
            sb.Append("; others: ");
            for (int i = 0; i < others.Count && i < 3; i++)
            {
                if (i > 0) sb.Append(", ");
                sb.Append(GillaBotReport.Clean(NameOf(others[i].Key), 16)).Append(' ').Append(Secs(others[i].Value));
            }
            if (others.Count > 3) sb.Append(" +").Append(others.Count - 3);
        }
        return sb.ToString();
    }

    private static string Secs(float s)
    {
        if (s >= float.MaxValue || float.IsNaN(s)) return "?";
        if (s >= 120f) return Mathf.RoundToInt(s / 60f).ToString(CultureInfo.InvariantCulture) + "m";
        if (s >= 10f) return Mathf.RoundToInt(s).ToString(CultureInfo.InvariantCulture) + "s";
        return s.ToString("0.0", CultureInfo.InvariantCulture) + "s";
    }

    // The name of whoever's ape that voice user owns ("someone" when none is).
    private static string NameOf(string user)
    {
        foreach (NetworkApe ape in NetworkApe.All)
        {
            if (ape == null || ape.Object == null || !ape.Object.IsValid || ape.Object.Runner == null) continue;
            string uid = null;
            try { uid = ape.Object.Runner.GetPlayerUserId(ape.Object.StateAuthority); } catch (Exception) { }
            if (uid == user)
            {
                string n = ape.PlayerName;
                return string.IsNullOrEmpty(n) ? "someone" : n;
            }
        }
        return "someone";
    }

    private static string RoomName()
    {
        NetworkBootstrap boot = NetworkBootstrap.Instance;
        if (boot == null || boot.Runner == null || !boot.Runner.IsRunning) return "";
        try
        {
            return boot.Runner.SessionInfo != null && boot.Runner.SessionInfo.IsValid ? boot.Runner.SessionInfo.Name ?? "" : "";
        }
        catch (Exception)
        {
            return "";
        }
    }

    private static string RoomLabel()
    {
        NetworkBootstrap boot = NetworkBootstrap.Instance;
        return boot != null ? boot.RoomLabel ?? "" : "";
    }

    private static int BuildCode()
    {
        try { return GillaIntegrity.Build != null ? GillaIntegrity.Build.code : 0; }
        catch (Exception) { return 0; }
    }

    // Context for GillaVoiceChecks' Meta.
    internal static void Where(out string room, out string label, out int build)
    {
        room = RoomName();
        label = RoomLabel();
        build = BuildCode();
    }

    // Keeps a report's clip (and its Meta beside it) on the headset; the path, or null.
    private static string Keep(byte[] wav, Meta meta)
    {
        string dir;
        try { dir = Path.Combine(Application.persistentDataPath, Folder); }
        catch (Exception) { return null; }
        string stamp = DateTime.UtcNow.ToString("yyyyMMdd-HHmmss", CultureInfo.InvariantCulture);
        string file = Path.Combine(dir, stamp + "-" + Safe(meta.reported) + ".wav");
        string json = JsonUtility.ToJson(meta, true);
        ThreadPool.QueueUserWorkItem(_ =>
        {
            try
            {
                Directory.CreateDirectory(dir);
                File.WriteAllBytes(file, wav);
                File.WriteAllText(Path.ChangeExtension(file, ".json"), json);
                Trim(dir);
            }
            catch (Exception e)
            {
                Debug.LogWarning("[GillaVoiceReports] couldn't keep the clip: " + e.Message);
            }
        });
        return file;
    }

    // Forgets kept clips that are too old (at start; off the main thread).
    internal static void TrimKept()
    {
        string dir;
        try { dir = Path.Combine(Application.persistentDataPath, Folder); }
        catch (Exception) { return; }
        ThreadPool.QueueUserWorkItem(_ =>
        {
            try { if (Directory.Exists(dir)) Trim(dir); }
            catch (Exception) { }
        });
    }

    private static void Trim(string dir)
    {
        string[] clips = Directory.GetFiles(dir, "*.wav");
        Array.Sort(clips, StringComparer.Ordinal);          // oldest first (they start with the time)
        DateTime old = DateTime.UtcNow.AddDays(-KeepDays);
        for (int i = 0; i < clips.Length; i++)
        {
            bool tooMany = i < clips.Length - KeepClips;
            bool tooOld = File.GetLastWriteTimeUtc(clips[i]) < old;
            if (!tooMany && !tooOld) continue;
            try
            {
                File.Delete(clips[i]);
                string meta = Path.ChangeExtension(clips[i], ".json");
                if (File.Exists(meta)) File.Delete(meta);
            }
            catch (Exception) { }
        }
    }

    private static string Safe(string id)
    {
        if (string.IsNullOrEmpty(id)) return "someone";
        StringBuilder sb = new StringBuilder(Math.Min(id.Length, 32));
        for (int i = 0; i < id.Length && sb.Length < 32; i++)
        {
            char c = id[i];
            if ((c >= '0' && c <= '9') || (c >= 'a' && c <= 'z') || (c >= 'A' && c <= 'Z') || c == '-' || c == '_') sb.Append(c);
        }
        return sb.Length > 0 ? sb.ToString() : "someone";
    }
}
