// ORIGINAL PROJECT ATTRIBUTION
// Please preserve the original developer credits and attribution.
// This project contains substantial restoration, development,
// optimization, and implementation work by the credited developer.
// Future modifications and contributions should retain existing
// attribution and acknowledge the original work.

// Restored for the rebuilt project from the shipped build's metadata (no method bodies survived).
// The last minute of everyone's voice, in memory only, so a voice report can carry what was said:
// one Recording per voice user (the voice room's user id, which is the game's: the leaderboard's
// Row.uid), plus Self, your own voice as it went out (after the gate: what others really heard).
// Each Recording is a ring of 8 kHz mono mu-law (one byte a sample, about 480 KB for a minute): frames
// come in on Photon's decoder / encoder threads, are mixed down to mono, low-passed and resampled,
// and written into the ring under the Recording's lock. Long silence isn't kept (a short pause
// between bursts is), so the ring holds talk. Clip / Wav turn the newest part of it into a plain
// 16-bit PCM WAV; Look sums it up (how long they talked, how loud, how many bursts) for reports.
// Recordings of players whose voice is gone are kept a couple of minutes (a report right after
// someone leaves still has them), then forgotten (Prune). Nothing here leaves the headset.
//
// Feeding it: GillaVoiceClient.Recall links every remote voice (RemoteVoiceAdded) and GillaVoiceGate keeps
// your own (KeepFloat / KeepShort), as in the build. Pump (run by GillaVoiceChecks every frame) also
// follows the room's voice client and Listens to every remote voice, for voices from before either was
// listening. Listen is once per link, so both may call it.
using System;
using System.Collections.Generic;
using System.Threading;
using Photon.Voice;
using Photon.Voice.Unity;
using UnityEngine;

public static class GillaVoiceRecall
{
    public const int LowRate = 8000;              // what the ring keeps, samples a second
    public const float KeepSeconds = 60f;         // how much of each voice is kept
    private const float KeepGoneSeconds = 120f;   // a voice that's gone is kept this long
    private const float KeepIdleSeconds = 600f;   // nothing heard from it this long: forgotten anyway
    private const int MostUsers = 32;
    private const float TalkLevel = 0.01f;        // RMS counted as talking (about -40 dBFS)
    private const float LoudLevel = 0.25f;        // RMS counted as loud (about -12 dBFS)
    private const float QuietKept = 0.4f;         // quiet in a row kept before it's skipped (s)
    private const float PauseKept = 0.25f;        // silence put between two bursts (s)
    private const float PruneEvery = 2f;
    private const long TicksPerSecond = TimeSpan.TicksPerSecond;
    private const byte Silence = 0xFF;            // mu-law zero

    private static readonly Dictionary<string, Recording> kept = new Dictionary<string, Recording>();
    private static Recording self;
    private static readonly HashSet<RemoteVoiceLink> links = new HashSet<RemoteVoiceLink>();
    private static GillaVoiceClient hooked;
    private static float nextPrune;

    // What a Recording holds, summed up (Look).
    public struct Heard
    {
        public float held;        // seconds held
        public float talk;        // seconds of it talking
        public float loud;        // seconds of it loud
        public float peak;        // the loudest sample, 0..1
        public float longest;     // the longest burst of talk (s)
        public int bursts;        // bursts of talk
        public float sinceTalk;   // seconds since they last talked (any time, not just what's held)
    }

    public sealed class Recording
    {
        private readonly object gate = new object();
        private byte[] ring;
        private int head;
        private int count;
        private long talked;            // ticks of talk, all told
        private long lastTalk;          // when they last talked (UTC ticks)
        private double at;              // when the newest sample was written (UTC seconds)
        private float last;             // the last frame's RMS
        private float low;              // the low-pass's state
        private int lowRate = LowRate;
        private float lowIn;            // resampling phase
        private int quiet = int.MaxValue / 2;   // quiet samples written in a row
        private float[] mono;
        private int voices;
        private long gone;

        public Recording()
        {
            gone = Now;
        }

        // A voice of theirs was linked (one more stream feeding this).
        internal void Linked()
        {
            Interlocked.Increment(ref voices);
            Interlocked.Exchange(ref gone, 0L);
        }

        // One of their voices went away.
        public void Unlinked()
        {
            if (Interlocked.Decrement(ref voices) <= 0)
            {
                Interlocked.Exchange(ref voices, 0);
                Interlocked.Exchange(ref gone, Now);
            }
        }

        // When the last of their voices went (UTC ticks), 0 while one is still linked.
        public long GoneTicks { get { return Interlocked.Read(ref gone); } }

        public int Voices { get { return voices; } }

        // Memory held by the ring.
        public int Bytes { get { byte[] r = ring; return r != null ? r.Length : 0; } }

        // Seconds of voice held.
        public float Seconds { get { return (float)count / lowRate; } }

        // Ticks of talk heard from them, all told.
        public long Talked { get { return Interlocked.Read(ref talked); } }

        // The last frame's loudness (RMS, 0..1).
        public float Level { get { return last; } }

        // Seconds since the newest sample was written (a very large number when there's none).
        public float Ago
        {
            get
            {
                double a;
                lock (gate) a = at;
                if (a <= 0) return float.MaxValue;
                return Mathf.Max(0f, (float)(NowSeconds - a));
            }
        }

        // Seconds since they last talked (a very large number when they never have).
        public float SinceTalk
        {
            get
            {
                long t = Interlocked.Read(ref lastTalk);
                if (t <= 0) return float.MaxValue;
                return Mathf.Max(0f, (float)((Now - t) / (double)TicksPerSecond));
            }
        }

        // A frame of their voice (interleaved samples, -1..1), on any thread.
        public void Add(float[] frame, int rate, int channels)
        {
            if (frame == null || frame.Length == 0 || rate <= 0) return;
            if (channels < 1) channels = 1;
            int n = frame.Length / channels;
            if (n <= 0) return;
            lock (gate)
            {
                if (ring == null) ring = new byte[Mathf.CeilToInt(KeepSeconds * lowRate)];
                if (mono == null || mono.Length < n) mono = new float[n];
                double sum = 0;
                for (int i = 0; i < n; i++)
                {
                    float s = 0f;
                    int o = i * channels;
                    for (int c = 0; c < channels; c++) s += frame[o + c];
                    s /= channels;
                    if (float.IsNaN(s) || float.IsInfinity(s)) s = 0f;
                    mono[i] = s;
                    sum += s * s;
                }
                float rms = (float)Math.Sqrt(sum / n);
                last = rms;
                long now = Now;
                double nowS = now / (double)TicksPerSecond;
                double frameS = (double)n / rate;
                bool talking = rms >= TalkLevel;
                if (talking)
                {
                    talked += (long)(frameS * TicksPerSecond);
                    lastTalk = now;
                }
                int quietKept = (int)(QuietKept * lowRate);
                // A pause since the last frame (their voice detector stopped sending): a short silence,
                // so two bursts don't run into each other, but not the whole pause.
                if (count > 0 && at > 0 && nowS - at > frameS + 0.2 && quiet < quietKept)
                {
                    int pause = Mathf.Min((int)((nowS - at) * lowRate), (int)(PauseKept * lowRate));
                    for (int i = 0; i < pause; i++) Put(Silence);
                    quiet += pause;
                }
                if (talking)
                {
                    quiet = 0;
                }
                else if (quiet >= quietKept)
                {
                    at = nowS;     // still quiet: not kept
                    return;
                }
                float step = (float)lowRate / rate;
                // one pole low-pass at about 3.4 kHz ahead of the resampling (fewer aliases)
                float a = 1f - Mathf.Exp(-2f * Mathf.PI * 3400f / rate);
                if (!(a > 0f && a <= 1f)) a = 1f;
                for (int i = 0; i < n; i++)
                {
                    low += a * (mono[i] - low);
                    lowIn += step;
                    while (lowIn >= 1f)
                    {
                        lowIn -= 1f;
                        Put(MuLaw(low));
                        if (!talking) quiet++;
                    }
                }
                if (float.IsNaN(low)) low = 0f;
                at = nowS;
            }
        }

        private void Put(byte b)
        {
            ring[head] = b;
            head++;
            if (head >= ring.Length) head = 0;
            if (count < ring.Length) count++;
        }

        // The newest held samples: up to seconds of them (null: all), ending ago seconds before now (null: the newest).
        private byte[] Take(float? seconds, float? ago, float newest)
        {
            lock (gate)
            {
                if (ring == null || count == 0) return null;
                int skip = 0;
                if (ago.HasValue)
                {
                    float back = ago.Value - Mathf.Max(0f, newest);
                    if (back > 0f) skip = (int)Mathf.Min(back * lowRate, count);
                }
                if (skip >= count) return null;
                int avail = count - skip;
                int n = avail;
                if (seconds.HasValue)
                {
                    float s = seconds.Value;
                    if (!(s > 0f)) return null;
                    n = (int)Mathf.Min(s * lowRate, avail);
                }
                if (n <= 0) return null;
                int len = ring.Length;
                int end = head - skip;
                if (end < 0) end += len;
                int start = end - n;
                if (start < 0) start += len;
                byte[] got = new byte[n];
                int first = Mathf.Min(n, len - start);
                Buffer.BlockCopy(ring, start, got, 0, first);
                if (first < n) Buffer.BlockCopy(ring, 0, got, first, n - first);
                return got;
            }
        }

        // The newest of their voice as a WAV (16 bit mono at LowRate), null when there's none.
        public byte[] Wav(float? seconds, float? ago)
        {
            return Wav(seconds, ago, Ago);
        }

        // As Wav(seconds, ago), newest being how long ago the newest held sample was written.
        public byte[] Wav(float? seconds, float? ago, float newest)
        {
            byte[] mu = Take(seconds, ago, newest);
            if (mu == null) return null;
            byte[] wav = new byte[44 + mu.Length * 2];
            for (int i = 0; i < mu.Length; i++)
            {
                short s = FromMuLaw(mu[i]);
                wav[44 + i * 2] = (byte)(s & 0xFF);
                wav[45 + i * 2] = (byte)((s >> 8) & 0xFF);
            }
            WavHeader(wav, mu.Length, lowRate);
            return wav;
        }

        // What's held (the newest seconds of it, null: all), summed up.
        public Heard Look(float? seconds)
        {
            Heard h = new Heard();
            h.sinceTalk = SinceTalk;
            byte[] mu = Take(seconds, null, 0f);
            if (mu == null) return h;
            h.held = (float)mu.Length / lowRate;
            int block = Mathf.Max(1, lowRate / 50);           // 20 ms
            int pauseBlocks = 15;                              // 300 ms of quiet ends a burst
            int run = 0;
            int gap = pauseBlocks;
            int talkBlocks = 0;
            int loudBlocks = 0;
            int longest = 0;
            int peak = 0;
            for (int b = 0; b < mu.Length; b += block)
            {
                int e = Mathf.Min(mu.Length, b + block);
                double sum = 0;
                for (int i = b; i < e; i++)
                {
                    int s = FromMuLaw(mu[i]);
                    int abs = s < 0 ? -s : s;
                    if (abs > peak) peak = abs;
                    double f = s / 32768.0;
                    sum += f * f;
                }
                float rms = (float)Math.Sqrt(sum / Mathf.Max(1, e - b));
                if (rms >= TalkLevel)
                {
                    talkBlocks++;
                    if (rms >= LoudLevel) loudBlocks++;
                    if (gap >= pauseBlocks)
                    {
                        h.bursts++;
                        run = 0;
                    }
                    run += 1 + (gap < pauseBlocks ? gap : 0);
                    gap = 0;
                    if (run > longest) longest = run;
                }
                else
                {
                    gap++;
                }
            }
            float blockS = (float)block / lowRate;
            h.talk = talkBlocks * blockS;
            h.loud = loudBlocks * blockS;
            h.longest = longest * blockS;
            h.peak = Mathf.Clamp01(peak / 32767f);
            return h;
        }
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    public static void Forget()
    {
        kept.Clear();
        self = null;
        lock (links) links.Clear();
        if (hooked != null)
        {
            try { hooked.RemoteVoiceAdded -= Added; } catch (Exception) { }
        }
        hooked = null;
        nextPrune = 0f;
    }

    // Your own voice, as it went out.
    public static Recording Self
    {
        get
        {
            if (self == null)
            {
                self = new Recording();
                self.Linked();
            }
            return self;
        }
    }

    // That voice user's Recording, made if there's none (main thread).
    public static Recording Track(string user)
    {
        string key = string.IsNullOrEmpty(user) ? "?" : user;
        Recording r;
        if (kept.TryGetValue(key, out r) && r != null) return r;
        if (kept.Count >= MostUsers) Prune(Now);
        if (kept.Count >= MostUsers) DropOldest();
        r = new Recording();
        kept[key] = r;
        return r;
    }

    // That voice user's Recording, if there is one (main thread).
    public static Recording Find(string user)
    {
        if (string.IsNullOrEmpty(user)) return null;
        Recording r;
        return kept.TryGetValue(user, out r) ? r : null;
    }

    // Every voice user with a Recording (a copy; main thread).
    public static List<string> Users
    {
        get { return new List<string>(kept.Keys); }
    }

    // The newest of that user's voice as a WAV, null when there's none.
    public static byte[] Clip(string user, float? seconds, float? ago)
    {
        Recording r = Find(user);
        return r != null ? r.Wav(seconds, ago) : null;
    }

    // Seconds of that user's voice held.
    public static float Seconds(string user)
    {
        Recording r = Find(user);
        return r != null ? r.Seconds : 0f;
    }

    public static int Count { get { return kept.Count; } }

    public static long BytesHeld
    {
        get
        {
            long n = self != null ? self.Bytes : 0;
            foreach (KeyValuePair<string, Recording> kv in kept) if (kv.Value != null) n += kv.Value.Bytes;
            return n;
        }
    }

    // Forgets the voices that have been gone for a while (now: UTC ticks; main thread).
    public static void Prune(long now)
    {
        List<string> drop = null;
        foreach (KeyValuePair<string, Recording> kv in kept)
        {
            Recording r = kv.Value;
            bool old;
            if (r == null)
            {
                old = true;
            }
            else
            {
                long g = r.GoneTicks;
                old = r.Voices <= 0 && g > 0 && now - g > (long)(KeepGoneSeconds * TicksPerSecond);
                if (!old && r.Ago != float.MaxValue && r.Ago > KeepIdleSeconds && r.Voices <= 0) old = true;
            }
            if (old) (drop ?? (drop = new List<string>())).Add(kv.Key);
        }
        if (drop != null) for (int i = 0; i < drop.Count; i++) kept.Remove(drop[i]);
    }

    // Full: the one heard from longest ago goes, one whose voice is gone before one still linked.
    private static void DropOldest()
    {
        string oldest = null;
        bool oldestGone = false;
        float most = -1f;
        foreach (KeyValuePair<string, Recording> kv in kept)
        {
            Recording r = kv.Value;
            bool isGone = r == null || r.Voices <= 0;
            float ago = r != null ? r.Ago : float.MaxValue;
            if (oldest == null || (isGone && !oldestGone) || (isGone == oldestGone && ago > most))
            {
                oldest = kv.Key;
                oldestGone = isGone;
                most = ago;
            }
        }
        if (oldest != null) kept.Remove(oldest);
    }

    // Keeps a remote voice (once per link): its frames go into its user's Recording till it's removed.
    public static Recording Listen(RemoteVoiceLink link, string user)
    {
        if (link == null) return null;
        lock (links)
        {
            if (!links.Add(link)) return Find(string.IsNullOrEmpty(user) ? "p#" + link.PlayerId : user);
        }
        Recording rec = Track(string.IsNullOrEmpty(user) ? "p#" + link.PlayerId : user);
        rec.Linked();
        int rate = link.VoiceInfo.SamplingRate;
        int channels = link.VoiceInfo.Channels;
        Action<FrameOut<float>> frames = f =>
        {
            if (f != null) rec.Add(f.Buf, rate, channels);
        };
        link.FloatFrameDecoded += frames;
        bool removed = false;
        link.RemoteVoiceRemoved += () =>
        {
            if (removed) return;
            removed = true;
            link.FloatFrameDecoded -= frames;
            rec.Unlinked();
            lock (links) links.Remove(link);
        };
        return rec;
    }

    // The voices the client already has. Photon Voice only makes its CachedRemoteVoices public in the editor, so
    // builds read the list behind it (the same in the editor, so what you test there is what a build does).
    private static System.Reflection.FieldInfo voicesField;
    private static bool voicesLooked;

    private static List<RemoteVoiceLink> VoicesIn(GillaVoiceClient c)
    {
        if (!voicesLooked)
        {
            voicesLooked = true;
            voicesField = typeof(Photon.Voice.Unity.VoiceConnection).GetField("cachedRemoteVoices",
                System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance);
            if (voicesField == null) Debug.LogWarning("[GillaVoiceRecall] Photon Voice has no cachedRemoteVoices: voices already in the room are picked up as they speak");
        }
        return voicesField != null ? voicesField.GetValue(c) as List<RemoteVoiceLink> : null;
    }

    // Each frame (GillaVoiceChecks): follows the room's voice client and forgets who's long gone.
    public static void Pump()
    {
        GillaVoiceClient c = GillaVoiceClient.Current;
        if (c != hooked)
        {
            if (hooked != null)
            {
                try { hooked.RemoteVoiceAdded -= Added; } catch (Exception) { }
            }
            hooked = c;
            // links already kept stay kept (GillaVoiceClient.Recall may have them): Listen is once per link
            if (c != null)
            {
                c.RemoteVoiceAdded += Added;
                try
                {
                    List<RemoteVoiceLink> already = VoicesIn(c);
                    if (already != null) for (int i = 0; i < already.Count; i++) Added(already[i]);
                }
                catch (Exception e)
                {
                    Debug.LogWarning("[GillaVoiceRecall] couldn't look at the voices already in the room: " + e.Message);
                }
            }
        }
        float t = Time.unscaledTime;
        if (t >= nextPrune)
        {
            nextPrune = t + PruneEvery;
            Prune(Now);
        }
    }

    private static void Added(RemoteVoiceLink link)
    {
        if (link == null) return;
        try
        {
            Listen(link, VoiceUser(link.PlayerId));
        }
        catch (Exception e)
        {
            Debug.LogWarning("[GillaVoiceRecall] couldn't keep a voice: " + e.Message);
        }
    }

    // The voice player's user id, as the voice room publishes it ("" when unknown).
    private static string VoiceUser(int voicePlayer)
    {
        GillaVoiceClient c = hooked;
        if (c == null || c.Client == null) return "";
        Photon.Realtime.Room room = c.Client.CurrentRoom;
        if (room == null) return "";
        Photon.Realtime.Player p = room.GetPlayer(voicePlayer);
        return p != null && p.UserId != null ? p.UserId : "";
    }

    private static long Now { get { return DateTime.UtcNow.Ticks; } }

    private static double NowSeconds { get { return DateTime.UtcNow.Ticks / (double)TicksPerSecond; } }

    // G.711 mu-law, from -1..1.
    public static byte MuLaw(float v)
    {
        const int Bias = 0x84;
        const int Clip = 32635;
        if (float.IsNaN(v)) v = 0f;
        if (v > 1f) v = 1f;
        else if (v < -1f) v = -1f;
        int s = (int)(v * 32767f);
        int sign = 0;
        if (s < 0)
        {
            sign = 0x80;
            s = -s;
        }
        if (s > Clip) s = Clip;
        s += Bias;
        int exponent = 7;
        for (int mask = 0x4000; (s & mask) == 0 && exponent > 0; mask >>= 1) exponent--;
        int mantissa = (s >> (exponent + 3)) & 0x0F;
        return (byte)~(sign | (exponent << 4) | mantissa);
    }

    // G.711 mu-law, to 16 bit.
    public static short FromMuLaw(byte u)
    {
        const int Bias = 0x84;
        int x = ~u & 0xFF;
        int sign = x & 0x80;
        int exponent = (x >> 4) & 0x07;
        int mantissa = x & 0x0F;
        int sample = (((mantissa << 3) + Bias) << exponent) - Bias;
        return (short)(sign != 0 ? -sample : sample);
    }

    // The 44 byte RIFF header of a 16 bit mono PCM WAV, at the start of wav.
    public static void WavHeader(byte[] wav, int samples, int rate)
    {
        if (wav == null || wav.Length < 44) return;
        int data = samples * 2;
        Text(0, "RIFF");
        Int(4, 36 + data);
        Text(8, "WAVE");
        Text(12, "fmt ");
        Int(16, 16);
        Short(20, 1);           // PCM
        Short(22, 1);           // mono
        Int(24, rate);
        Int(28, rate * 2);      // bytes a second
        Short(32, 2);           // bytes a sample
        Short(34, 16);          // bits a sample
        Text(36, "data");
        Int(40, data);

        void Text(int at, string s)
        {
            for (int i = 0; i < s.Length; i++) wav[at + i] = (byte)s[i];
        }

        void Int(int at, int v)
        {
            wav[at] = (byte)(v & 0xFF);
            wav[at + 1] = (byte)((v >> 8) & 0xFF);
            wav[at + 2] = (byte)((v >> 16) & 0xFF);
            wav[at + 3] = (byte)((v >> 24) & 0xFF);
        }

        void Short(int at, int v)
        {
            wav[at] = (byte)(v & 0xFF);
            wav[at + 1] = (byte)((v >> 8) & 0xFF);
        }
    }
}
