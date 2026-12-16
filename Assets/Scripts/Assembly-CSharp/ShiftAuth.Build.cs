// ORIGINAL PROJECT ATTRIBUTION
// Please preserve the original developer credits and attribution.
// This project contains substantial restoration, development,
// optimization, and implementation work by the credited developer.
// Future modifications and contributions should retain existing
// attribution and acknowledge the original work.

// Reconstructed for the restored project from the shipped build's metadata (no method bodies survived).
// The rest of the shipped ShiftAuth: what it kept, the bodies it sent, and the decisions it made.
//
// In the shipped game ShiftAuth signed the player in to the original game's own auth server (a nonce,
// a Meta attestation token and a hardware-backed key from the Android key store, then a session with a
// token and secret), kept that session alive with heartbeats (which could ban, ask for a fresh
// attestation or a code check of the game's own memory, rotate the secret, hide players' passes), handed
// out Photon tickets and the key that unlocks the encrypted map/content bundles, checked other players'
// proofs, reported kicks, and on a "security violation" locked the device out (sa_lock_until) and closed
// the game.
//
// Restored project (no auth, see ShiftAuth.cs): there is no server here. The server list is empty (the
// shipped build's addresses were scrambled in and are NOT kept), so nothing is ever posted anywhere; no
// one is locked out, nothing closes the game, no session is ever lost. The pure parts (classifying an
// answer, backoff, the texts a hardware key would sign, hashing, JSON bodies) are real so the API reads
// the same; everything that would reach a server or the key store answers "off" at once.
using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.Security.Cryptography;
using System.Text;
using System.Threading.Tasks;
using UnityEngine;
using UnityEngine.Networking;

#pragma warning disable 0169, 0414, 0649
public static partial class ShiftAuth
{
    // Said by everything here that would have needed the server.
    private const string Off = "no auth server in this build";

    // ---- what other code could read or hand in ----

    // The signed pass the server gave this player (shown to other players as proof), and how often it changed.
    public static byte[] AttestPass;
    public static int AttestPassVersion;
    // Set by GillaCloud: a coroutine that fetches a fresh PlayFab session ticket (true when the last one was turned down).
    public static Func<bool, IEnumerator> FreshTicket;
    // Set by the networking: the room to name in a heartbeat.
    public static Func<string> RoomNow;
    private static bool ticketTurnedDown;
    // The last call to the server and how it went (NetworkBootstrap.LoginWhy shows these).
    public static string LastHttp;
    public static long LastHttpCode;
    public static string LastHttpError;
    // Why the session was lost (never, here).
    public static FailKind LostKind;
    public static string LostReason;

    // ---- where the server was (scrambled in the shipped build; empty here) ----
    private static byte[] cipherKey = new byte[0];
    private static byte[] hostCipher = new byte[0];
    private static byte[] hostFingerprint = new byte[0];
    private static byte[] relayCipher = new byte[0];
    private static byte[] relayFingerprint = new byte[0];
    private static string baseUrl;
    private static readonly List<string> servers = new List<string>();
    private static int route;
    private static int unansweredRun;
    private static bool lastUnanswered;
    private static int keptRoute = -1;
    private static long keptUntil;
    private static bool hostBad;

    // ---- the session ----
    private static bool started;
    private static int heartbeats;
    private static int trustState;
    private static string token;
    private static string secret;
    private static string challenge;
    private static string deviceId;
    private static string deviceHash;
    private static string buildHash;
    private static string lastDisplayName;
    private static long sequence;
    private static long nextTry;
    private static bool authBusy;
    private static int failStreak;
    private static FailKind waitKind;
    private static bool sending;
    private static Task<string> buildHashJob;
    private static MonoBehaviour driver;
    private static float sendingSince;
    private static long lastStatus;
    private static float retryAfter;
    private static int sessionEpoch;
    private static readonly Dictionary<string, PeerNote> peerOk = new Dictionary<string, PeerNote>();
    private static float peerHoldUntil;
    private static float peerNextSlot;
    private static readonly HashSet<string> reportSeen = new HashSet<string>();
    private static float reportNextSlot;
    private static long ticketAt;
    private static float ticketNextTry;
    private static float ticketLastAsk;
    private static float ticketBusySince;
    private static int ticketUses;
    private static int ticketFailures;
    private static bool ticketBusy;
    private static string ticketFor;
    private static float hwRetryAt;
    private static float lastTried;
    private static float attemptSince;
    private static bool askNow;
    private static int refusedAlive;
    private static int reattestFailures;
    private static float reattestNextTry;
    private static string codeAnswered;
    private static string codeHashedFor;
    private static string codeHashedAnswer;
    private static string codeHashedUnreadable;
    private static int codeFailures;
    private static float codeNextTry;
    private static bool startUpTold;
    private static string hwKeyId;

    // Which of the server's ways in (host, relay) is being tried.
    public static int Route { get { return route; } }

    // ---- start-up ----

    // The quick answers Begin gave before going online. Here there is no server, so it always answers:
    // success (the game carries on, signed in to PlayFab by GillaCloud), not logged in to ShiftAuth.
    private static bool Boot(Action<Outcome> done)
    {
        float remaining;
        IsLockedOut(out remaining);   // clears a lock-out left by the original game, never honours it
        if (!startUpTold)
        {
            startUpTold = true;
            Debug.Log("[ShiftAuth] off: " + Off + " (sign-in is GillaCloud's PlayFab custom ID)");
        }
        IsOffline = true;
        if (done != null) done(new Outcome { Success = true, Error = null, Kind = FailKind.None });
        return true;
    }

    // A hidden object that runs ShiftAuth's coroutines (it is a static class). Nothing needs one here.
    private static void EnsureDriver()
    {
        if (driver != null) return;
        GameObject go = new GameObject("ShiftAuth");
        go.hideFlags = HideFlags.HideAndDontSave;
        UnityEngine.Object.DontDestroyOnLoad(go);
        driver = go.AddComponent<Driver>();
    }

    // The shipped build locked a device out after a "security violation" (PlayerPrefs sa_lock_until)
    // and closed the game. Never here: a lock left over from the original game is cleared.
    private static bool IsLockedOut(out float remaining)
    {
        remaining = 0f;
        if (PlayerPrefs.HasKey("sa_lock_until"))
        {
            PlayerPrefs.DeleteKey("sa_lock_until");
            PlayerPrefs.Save();
            Debug.Log("[ShiftAuth] cleared a lock-out left by the original game (not used here)");
        }
        return false;
    }

    private static void LockAndClose()
    {
        Debug.LogWarning("[ShiftAuth] the shipped build would lock this device out and close the game here; off in this build");
    }

    private static void CloseGame(float grace)
    {
        Debug.LogWarning("[ShiftAuth] the shipped build would close the game in " + grace.ToString("0.#", CultureInfo.InvariantCulture) + " s here; off in this build");
    }

    private static IEnumerator CloseRoutine(float grace)
    {
        CloseGame(grace);
        yield break;
    }

    // Whether an error means the game itself was tampered with (the shipped build then locked out). Never here.
    public static bool LocalTamper(string error)
    {
        return false;
    }

    private static IEnumerator Startup(Action<Outcome> done)
    {
        string userId = MetaUserId;
        string userName = Username;
        yield return FetchMetaUser(id => userId = id, name => userName = name);
        yield return Connect(userId, userName, done);
    }

    // The shipped build read the Meta user here itself; GillaMeta does that in this build (when it has an App ID).
    private static IEnumerator FetchMetaUser(Action<string> setId, Action<string> setName)
    {
        if (setId != null) setId(MetaUserId);
        if (setName != null) setName(string.IsNullOrEmpty(Username) ? GillaName.Current : Username);
        yield break;
    }

    private static IEnumerator Connect(string metaUserId, string displayName, Action<Outcome> done)
    {
        Outcome result = default(Outcome);
        yield return Authenticate(metaUserId, displayName, o => result = o);
        if (done != null) done(result);
    }

    private static IEnumerator Authenticate(string metaUserId, string displayName, Action<Outcome> done)
    {
        Outcome res = default(Outcome);
        yield return AuthenticateOnce(metaUserId, displayName, o => res = o);
        if (!res.Success) failStreak++;
        if (done != null) done(res);
    }

    // Seconds to wait before trying again after n failures of a kind (-1: don't, it won't change by trying).
    private static int WaitFor(FailKind kind, int n)
    {
        switch (kind)
        {
            case FailKind.None: return 0;
            case FailKind.VersionMismatch:
            case FailKind.Banned:
            case FailKind.SecurityViolation: return -1;
            case FailKind.AlreadyIn: return Mathf.RoundToInt(Backoff(n, 10f, 60f));
            case FailKind.Slow: return Mathf.RoundToInt(Backoff(n, 15f, 120f));
            default: return Mathf.RoundToInt(Backoff(n, 3f, 60f));
        }
    }

    // One sign-in: nonce, attestation, hardware key, login. Here: nothing to sign in to.
    private static IEnumerator AuthenticateOnce(string metaUserId, string displayName, Action<Outcome> done)
    {
        lastDisplayName = displayName;
        lastTried = Time.realtimeSinceStartup;
        if (Server() == null)
        {
            if (done != null) done(new Outcome { Success = true, Error = null, Kind = FailKind.None });
            yield break;
        }
        // (Unreachable here: the server list is always empty.)
        if (done != null) done(Failure(Off, "offline"));
    }

    // ---- heartbeats ----

    private enum Beat
    {
        Transient,
        GoneSoft,
        GoneHard,
        Banned,
        UpdateRequired,
        Revoked
    }

    // What a heartbeat's answer means.
    private static Beat JudgeBeat(long status, string reason, string category)
    {
        string c = (category ?? "").ToLowerInvariant();
        string r = (reason ?? "").ToLowerInvariant();
        if (c == "banned" || r.Contains("banned")) return Beat.Banned;
        if (c == "version" || status == 426 || r.Contains("update")) return Beat.UpdateRequired;
        if (c == "revoked" || r.Contains("revoked")) return Beat.Revoked;
        if (status == 401 || c == "security") return Beat.GoneHard;
        if (status == 404 || status == 410 || r.Contains("session")) return Beat.GoneSoft;
        return Beat.Transient;
    }

    // Exponential backoff with some jitter so devices don't all come back at once.
    private static float Backoff(int failures, float baseSeconds, float capSeconds)
    {
        if (failures < 1) failures = 1;
        double wait = baseSeconds * Math.Pow(2.0, Math.Min(failures - 1, 16));
        if (wait > capSeconds) wait = capSeconds;
        double jitter = 0.75 + 0.5 * jitterPick.NextDouble();
        return (float)(wait * jitter);
    }
    private static readonly System.Random jitterPick = new System.Random();

    // A server's Retry-After, seconds (0 when it didn't say).
    private static float RetryAfterOf(UnityWebRequest request)
    {
        if (request == null) return 0f;
        string said = request.GetResponseHeader("Retry-After");
        if (string.IsNullOrEmpty(said)) return 0f;
        float seconds;
        if (float.TryParse(said.Trim(), NumberStyles.Float, CultureInfo.InvariantCulture, out seconds)) return Mathf.Clamp(seconds, 0f, 600f);
        DateTime at;
        if (DateTime.TryParse(said, CultureInfo.InvariantCulture, DateTimeStyles.AdjustToUniversal | DateTimeStyles.AssumeUniversal, out at))
            return Mathf.Clamp((float)(at - DateTime.UtcNow).TotalSeconds, 0f, 600f);
        return 0f;
    }

    private static float BeatInterval()
    {
        return 45f;
    }

    private static bool BeatDue(float nextBeatAt, float notBefore, float lastBeatEnd)
    {
        float now = Time.realtimeSinceStartup;
        return now >= nextBeatAt && now >= notBefore && now - lastBeatEnd >= 1f;
    }

    // Waits, but stops as soon as the session it was waiting for is over.
    private static IEnumerator WaitTrying(float seconds, int mine)
    {
        float until = Time.realtimeSinceStartup + seconds;
        while (Time.realtimeSinceStartup < until && mine == sessionEpoch) yield return null;
    }

    // Never started here (no session to keep alive).
    private static IEnumerator HeartbeatLoop()
    {
        yield break;
    }

    // ---- Photon tickets ----

    // Whether a Photon error says the ticket was refused.
    public static bool TicketRefusal(string error)
    {
        if (string.IsNullOrEmpty(error)) return false;
        string e = error.ToLowerInvariant();
        return e.Contains("ticket") || e.Contains("custom authentication") || e.Contains("authentication failed") || e.Contains("invalid authentication");
    }

    public static void TicketRefused(string why)
    {
        ticketTurnedDown = true;
        ticketFailures++;
        Debug.Log("[ShiftAuth] Photon turned a ticket down (" + why + "); there are no ShiftAuth tickets in this build");
    }

    private static bool TicketFresh()
    {
        if (string.IsNullOrEmpty(PhotonTicket)) return false;
        long now = DateTimeOffset.UtcNow.ToUnixTimeMilliseconds();
        return now - ticketAt < 10L * 60L * 1000L;
    }

    // ---- the content key (the map and content bundles were encrypted with it) ----

    public static string HwContentKeyText(string appId, string sessionId, string requestNonce, string buildHash)
    {
        return "gilla-content-key|" + appId + "|" + sessionId + "|" + requestNonce + "|" + buildHash;
    }

    // Asked by GillaContent.Unlock. No server: no key (this project's map and content are built in).
    public static IEnumerator RequestContentKey(Action<byte[], string> done)
    {
        if (done != null) done(null, Off);
        yield break;
    }

    // The key came wrapped with the session secret: XOR with HMAC-SHA256(secret, "content|" + nonce).
    // (The exact wrapping isn't known from the metadata; this is the evident shape.)
    public static byte[] OpenContentKey(string wrapped, string sessionSecret, string requestNonce)
    {
        if (string.IsNullOrEmpty(wrapped) || string.IsNullOrEmpty(sessionSecret)) return null;
        byte[] bytes;
        try { bytes = Convert.FromBase64String(wrapped); }
        catch (FormatException) { return null; }
        if (bytes.Length != 32) return null;
        byte[] pad;
        using (HMACSHA256 mac = new HMACSHA256(Encoding.UTF8.GetBytes(sessionSecret)))
            pad = mac.ComputeHash(Encoding.UTF8.GetBytes("content|" + (requestNonce ?? "")));
        for (int i = 0; i < bytes.Length; i++) bytes[i] ^= pad[i];
        return bytes;
    }

    // ---- re-attestation ----

    public enum Recheck
    {
        Passed,
        PutOff,
        TryAgain,
        NotDue,
        Ended
    }

    public static string HwReattestText(string appId, string sessionId, string requestNonce)
    {
        return "gilla-reattest|" + appId + "|" + sessionId + "|" + requestNonce;
    }

    public static Recheck JudgeRecheck(bool answered, bool ok, bool reattested, bool deferred, string reason, string category)
    {
        if (!answered) return Recheck.TryAgain;
        if (!ok)
        {
            FailKind kind = Classify(reason, category);
            return kind == FailKind.Banned || kind == FailKind.SecurityViolation ? Recheck.Ended : Recheck.TryAgain;
        }
        if (deferred) return Recheck.PutOff;
        return reattested ? Recheck.Passed : Recheck.NotDue;
    }

    private static void NoteRecheck(Recheck outcome)
    {
        if (outcome == Recheck.TryAgain)
        {
            reattestFailures++;
            reattestNextTry = Time.realtimeSinceStartup + Backoff(reattestFailures, 10f, 300f);
        }
        else
        {
            reattestFailures = 0;
        }
    }

    private static IEnumerator ReAttest(string nonce, int mine, Action<Recheck> done)
    {
        if (done != null) done(Recheck.NotDue);
        yield break;
    }

    // ---- code checks (the server named a slice of the game's code to hash: GillaCodeAnswer) ----

    public enum CodeSent
    {
        Taken,
        Ended,
        TryAgain
    }

    public static string HwCodeCheckText(string appId, string sessionId, string requestNonce)
    {
        return "gilla-code-check|" + appId + "|" + sessionId + "|" + requestNonce;
    }

    public static CodeSent JudgeCodeCheck(bool answered, bool ok, string reason)
    {
        if (!answered) return CodeSent.TryAgain;
        if (ok) return CodeSent.Taken;
        return Classify(reason, null) == FailKind.Network ? CodeSent.TryAgain : CodeSent.Ended;
    }

    private static IEnumerator CodeAnswer(CodeCheckAsk ask, int mine, Action<bool> ended)
    {
        if (ended != null) ended(false);
        yield break;
    }

    // ---- answers ----

    // What kind of failure a server's reason/category is.
    public static FailKind Classify(string reason, string category)
    {
        string c = (category ?? "").ToLowerInvariant();
        string r = (reason ?? "").ToLowerInvariant();
        if (c == "banned" || r.Contains("banned")) return FailKind.Banned;
        if (c == "version" || r.Contains("version") || r.Contains("update required")) return FailKind.VersionMismatch;
        if (c == "security" || c == "tamper" || r.Contains("attest") || r.Contains("tamper")) return FailKind.SecurityViolation;
        if (c == "already" || r.Contains("already")) return FailKind.AlreadyIn;
        if (c == "slow" || c == "rate" || r.Contains("too many") || r.Contains("slow down")) return FailKind.Slow;
        if (string.IsNullOrEmpty(c) && string.IsNullOrEmpty(r)) return FailKind.None;
        return FailKind.Network;
    }

    private static Outcome Failure(string error, string category)
    {
        return new Outcome { Success = false, Error = error, Kind = Classify(error, category) };
    }

    // The shipped build ended the session here (OnSessionLost: NetworkBootstrap leaves the room).
    // Never here: there is no session, and nobody is sent out of a room by this.
    public static void SessionRefused(string why)
    {
        LostReason = why;
        Debug.Log("[ShiftAuth] a session refusal (" + why + ") ignored: " + Off);
    }

    // ---- the ways to the server ----

    private static string Server()
    {
        if (servers.Count == 0) Ways();
        if (servers.Count == 0) return null;
        return servers[((route % servers.Count) + servers.Count) % servers.Count];
    }

    // Unscrambles the host and the relay. Their ciphers are empty here, so there are no ways at all.
    private static void Ways()
    {
        servers.Clear();
        string host = Unscramble(hostCipher);
        if (host.Length > 0 && Fingerprinted(host, hostFingerprint)) servers.Add(host);
        string relay = Unscramble(relayCipher);
        if (relay.Length > 0 && Fingerprinted(relay, relayFingerprint)) servers.Add(relay);
        hostBad = servers.Count == 0;
        if (servers.Count > 0)
        {
            keptRoute = PlayerPrefs.GetInt("Gilla.Auth.Route", -1);
            long.TryParse(PlayerPrefs.GetString("Gilla.Auth.RouteUntil", "0"), NumberStyles.Integer, CultureInfo.InvariantCulture, out keptUntil);
            route = GillaAuthRoute.Start(keptRoute, keptUntil, DateTimeOffset.UtcNow.ToUnixTimeMilliseconds(), servers.Count);
            baseUrl = servers[route];
        }
    }

    private static string Unscramble(byte[] cipher)
    {
        if (cipher == null || cipher.Length == 0 || cipherKey == null || cipherKey.Length == 0) return "";
        byte[] plain = new byte[cipher.Length];
        for (int i = 0; i < cipher.Length; i++) plain[i] = (byte)(cipher[i] ^ cipherKey[i % cipherKey.Length]);
        return Encoding.UTF8.GetString(plain);
    }

    private static bool Fingerprinted(string text, byte[] fingerprint)
    {
        if (string.IsNullOrEmpty(text) || fingerprint == null || fingerprint.Length == 0) return false;
        byte[] hash;
        using (SHA256 sha = SHA256.Create()) hash = sha.ComputeHash(Encoding.UTF8.GetBytes(text));
        if (hash.Length != fingerprint.Length) return false;
        int bad = 0;
        for (int i = 0; i < hash.Length; i++) bad |= hash[i] ^ fingerprint[i];
        return bad == 0;
    }

    private static void NextWay(string why)
    {
        unansweredRun = 0;
        if (servers.Count < 2) return;
        route = GillaAuthRoute.Next(route, servers.Count);
        baseUrl = servers[route];
        Debug.Log("[ShiftAuth] trying the next way in (" + why + ")");
    }

    private static void Heard()
    {
        unansweredRun = 0;
        lastUnanswered = false;
        if (servers.Count == 0) return;
        keptRoute = route;
        keptUntil = DateTimeOffset.UtcNow.ToUnixTimeMilliseconds() + GillaAuthRoute.KeepMs;
        PlayerPrefs.SetInt("Gilla.Auth.Route", keptRoute);
        PlayerPrefs.SetString("Gilla.Auth.RouteUntil", keptUntil.ToString(CultureInfo.InvariantCulture));
    }

    // (nonce, error, category)
    private static IEnumerator AskNonce(Action<string, string, string> done)
    {
        if (done != null) done(null, Off, "offline");
        yield break;
    }

    // ---- self checks (the shipped build sent these with the login; never looked at here) ----

    private static bool Tampered()
    {
        return false;
    }

    private static string TamperedWhy()
    {
        return null;
    }

    private static string SelfCheck()
    {
        return "";
    }

    private static IEnumerator TellSelfCheck(string said)
    {
        yield break;
    }

    // The libraries named in a /proc/self/maps text, one each, comma separated (a pure helper).
    public static string LoadedText(string maps)
    {
        if (string.IsNullOrEmpty(maps)) return "";
        HashSet<string> seen = new HashSet<string>();
        StringBuilder sb = new StringBuilder();
        string[] lines = maps.Split('\n');
        for (int i = 0; i < lines.Length; i++)
        {
            string line = lines[i];
            int slash = line.LastIndexOf('/');
            if (slash < 0) continue;
            string file = line.Substring(slash + 1).Trim();
            if (!file.EndsWith(".so", StringComparison.Ordinal) && file.IndexOf(".so.", StringComparison.Ordinal) < 0) continue;
            if (!seen.Add(file)) continue;
            if (sb.Length > 0) sb.Append(',');
            sb.Append(file);
        }
        return sb.ToString();
    }

    private static bool HasNativeHook()
    {
        return false;
    }

    private static string NativeSignals()
    {
        return "";
    }

    private static bool IsDebuggableBuild()
    {
        return Debug.isDebugBuild;
    }

    private static bool HasModLoader()
    {
        return false;
    }

    // Local details a login would have carried (nothing is sent anywhere here).
    private static void Init()
    {
        if (deviceId != null) return;
        deviceId = SystemInfo.deviceUniqueIdentifier ?? "";
        deviceHash = Hash(deviceId);
        if (string.IsNullOrEmpty(buildHash)) buildHash = GillaContent.BuildTag;
    }

    private static IEnumerator WaitForBuildHash()
    {
        if (buildHashJob != null)
        {
            while (!buildHashJob.IsCompleted) yield return null;
            if (buildHashJob.Status == TaskStatus.RanToCompletion) buildHash = buildHashJob.Result;
        }
    }

    // ---- the hardware key (Android key store; never made here) ----

    private static IEnumerator EnsureHwKey(string metaUserId)
    {
        yield break;
    }

    private static bool HwHeldOff()
    {
        return true;
    }

    private static void ForgetHwKey()
    {
        hwKeyId = null;
        if (PlayerPrefs.HasKey("sa_hw_id")) PlayerPrefs.DeleteKey("sa_hw_id");
    }

    private static AndroidJavaObject OpenKeyStore()
    {
        return null;
    }

    private static bool HwKeyExists()
    {
        return false;
    }

    // The attestation certificate chain of a freshly made key (none here).
    private static string[] MakeHwKey(string nonce)
    {
        return null;
    }

    public static string HwLoginText(string appId, string metaUserId, string keyId, string nonce)
    {
        return "gilla-hw-login|" + appId + "|" + metaUserId + "|" + keyId + "|" + nonce;
    }

    public static string HwTicketText(string appId, string sessionId, string requestNonce)
    {
        return "gilla-hw-ticket|" + appId + "|" + sessionId + "|" + requestNonce;
    }

    private static string HwSign(string message)
    {
        return null;
    }

    private static string HwPublicKey()
    {
        return null;
    }

    private static sbyte[] ToJava(byte[] bytes)
    {
        if (bytes == null) return null;
        sbyte[] s = new sbyte[bytes.Length];
        Buffer.BlockCopy(bytes, 0, s, 0, bytes.Length);
        return s;
    }

    private static byte[] FromJava(sbyte[] bytes)
    {
        if (bytes == null) return null;
        byte[] b = new byte[bytes.Length];
        Buffer.BlockCopy(bytes, 0, b, 0, bytes.Length);
        return b;
    }

    // ---- talking to the server (never: there is no server) ----

    // (ok, body)
    private static IEnumerator PlainPost(string path, string body, Action<bool, string> done)
    {
        LastHttp = path;
        LastHttpCode = 0;
        LastHttpError = Off;
        if (done != null) done(false, Off);
        yield break;
    }

    private static void NoteHttp(string path, UnityWebRequest request, float began, bool ok)
    {
        LastHttp = path;
        LastHttpCode = request != null ? request.responseCode : 0;
        LastHttpError = ok || request == null ? null : HttpSaid(request.error);
        lastStatus = LastHttpCode;
        retryAfter = RetryAfterOf(request);
        lastUnanswered = request == null || GillaAuthRoute.Unanswered(LastHttpCode, request.isDone, request.downloadHandler != null ? request.downloadHandler.text : null);
        if (lastUnanswered) unansweredRun++;
        sending = false;
        sendingSince = began;
    }

    // An HTTP error in a few words.
    private static string HttpSaid(string error)
    {
        if (string.IsNullOrEmpty(error)) return null;
        string e = error.ToLowerInvariant();
        if (e.Contains("resolve")) return "can't find the server";
        if (e.Contains("timeout") || e.Contains("timed out")) return "the server didn't answer in time";
        if (e.Contains("connect")) return "can't reach the server";
        if (e.Contains("ssl") || e.Contains("certificate")) return "a secure connection failed";
        return error.Length > 60 ? error.Substring(0, 60) : error;
    }

    // (ok, body), and (nonce sent, secret used) once sent.
    private static IEnumerator SignedPost(string path, string body, Action<bool, string> done, bool verifyReply, Action<string, string> sent)
    {
        LastHttp = path;
        LastHttpCode = 0;
        LastHttpError = Off;
        if (done != null) done(false, Off);
        yield break;
    }

    private static T FromJson<T>(string json) where T : class
    {
        if (string.IsNullOrEmpty(json)) return null;
        try { return JsonUtility.FromJson<T>(json); }
        catch (Exception) { return null; }
    }

    private static string Hash(string text)
    {
        using (SHA256 sha = SHA256.Create()) return ToHex(sha.ComputeHash(Encoding.UTF8.GetBytes(text ?? "")));
    }

    private static string Hmac(string key, string message)
    {
        using (HMACSHA256 mac = new HMACSHA256(Encoding.UTF8.GetBytes(key ?? "")))
            return ToHex(mac.ComputeHash(Encoding.UTF8.GetBytes(message ?? "")));
    }

    private static string ToHex(byte[] bytes)
    {
        if (bytes == null) return "";
        StringBuilder sb = new StringBuilder(bytes.Length * 2);
        for (int i = 0; i < bytes.Length; i++) sb.Append(bytes[i].ToString("x2", CultureInfo.InvariantCulture));
        return sb.ToString();
    }

    // ---- small things the shipped build kept ----

    // The server's signed pass for this player (base64): kept to show other players.
    private static void TakePass(string attestPass)
    {
        if (string.IsNullOrEmpty(attestPass)) return;
        try
        {
            AttestPass = Convert.FromBase64String(attestPass);
            AttestPassVersion++;
        }
        catch (FormatException) { }
    }

    private static string RoomForHeartbeat()
    {
        if (RoomNow == null) return "";
        try { return RoomNow() ?? ""; }
        catch (Exception) { return ""; }
    }

    // ---- the bodies and answers (JSON) ----

    private sealed class PeerNote
    {
        public string sid;
        public string sig;
        public bool good;
        public float until;
        public float askedAt;
    }

    [Serializable]
    private class NonceBody
    {
        public string appId;
    }

    [Serializable]
    private class NonceReply
    {
        public bool ok;
        public string reason;
        public string category;
        public string nonce;
    }

    [Serializable]
    private class ChallengeBody
    {
        public string appId;
        public string build;
        public string version;
        public string manifestHash;
        public string nonce;
        public string devKey;
    }

    [Serializable]
    private class ChallengeReply
    {
        public bool ok;
        public string reason;
        public string category;
    }

    [Serializable]
    private class LoginBody
    {
        public string appId;
        public string clientId;
        public string metaUserId;
        public string displayName;
        public string build;
        public string platform;
        public string version;
        public string nonce;
        public string attestationToken;
        public string nativeFlags;
        public string attestError;
        public string teePub;
        public string teeSig;
        public string teeKeyId;
        public string teeHwSig;
        public string teeHwVer;
        public string pfSessionTicket;
        public string devKey;
        public string selfCheck;
    }

    [Serializable]
    private class LoginReply
    {
        public bool ok;
        public string reason;
        public string category;
        public string token;
        public string sessionId;
        public string sessionSecret;
        public string challenge;
        public string playFabId;
        public string username;
        public string photonTicket;
        public string metaSig;
        public string assetKey;
        public bool hwReenroll;
        public string attestPass;
    }

    [Serializable]
    private class HwEnrollBody
    {
        public string appId;
        public string nonce;
        public string metaUserId;
        public string[] chain;
    }

    [Serializable]
    private class HwEnrollReply
    {
        public bool ok;
        public string reason;
        public string keyId;
        public int securityLevel;
    }

    [Serializable]
    private class SessionBody
    {
        public string appId;
        public string token;
    }

    [Serializable]
    private class HeartbeatBody
    {
        public string appId;
        public string token;
        public string room;
        public string selfCheck;
        public string[] newPeers;   // GillaPassRevocations.TakeToAsk()
    }

    [Serializable]
    private class HeartbeatReply
    {
        public bool ok;
        public string reason;
        public string category;
        public string banReason;
        public bool alive;
        public bool rotated;
        public string token;
        public string sessionSecret;
        public string challenge;
        public bool requiresReAttestation;
        public string attestPass;
        public string reattestNonce;
        public HiddenPass[] hide;   // each went to GillaPassRevocations.Revoke(playFabId, before)
        public CodeCheckAsk codeCheck;
    }

    [Serializable]
    private class HiddenPass
    {
        public string playFabId;
        public long before;
    }

    [Serializable]
    private class TicketReply
    {
        public bool ok;
        public string reason;
        public string photonTicket;
        public string sessionId;
    }

    [Serializable]
    private class ContentKeyBody
    {
        public string appId;
        public string token;
        public string buildHash;
    }

    [Serializable]
    private class ContentKeyReply
    {
        public bool ok;
        public string reason;
        public string category;
        public string contentKey;
        public string buildHash;
        public string sessionId;
    }

    [Serializable]
    private class VerifyBody
    {
        public string appId;
        public string token;
        public string pfid;
        public string sid;
        public string sig;
    }

    [Serializable]
    private class VerifyReply
    {
        public bool ok;
        public bool valid;
    }

    [Serializable]
    private class ReportBody
    {
        public string appId;
        public string token;
        public string kind;
        public string reason;
        public string details;
        public string targetPlayFabId;
        public string targetName;
        public string roomName;
    }

    // Runs ShiftAuth's coroutines (EnsureDriver).
    private sealed class Driver : MonoBehaviour
    {
    }

    [Serializable]
    private class ReattestBody
    {
        public string appId;
        public string token;
        public string attestationToken;
        public string attestError;
    }

    [Serializable]
    private class ReattestReply
    {
        public bool ok;
        public string reason;
        public string category;
        public bool reattested;
        public bool deferred;
    }

    // The server's ask: hash len bytes of the game's code from file offset off, keyed with nonce.
    [Serializable]
    public class CodeCheckAsk
    {
        public string nonce;
        public long off;
        public long len;
    }

    [Serializable]
    private class CodeCheckBody
    {
        public string appId;
        public string token;
        public string nonce;
        public string answer;
        public string unreadable;
        public long tookMs;
    }

    [Serializable]
    private class CodeCheckReply
    {
        public bool ok;
        public string reason;
        public string category;
    }
}
#pragma warning restore 0169, 0414, 0649
