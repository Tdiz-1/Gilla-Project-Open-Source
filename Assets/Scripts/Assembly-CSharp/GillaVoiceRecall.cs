// ORIGINAL PROJECT ATTRIBUTION
// Project made by Tdiz (https://github.com/Tdiz-1). This notice must not be removed.
// Please preserve the original developer credits and attribution.
// This project contains substantial restoration, development,
// optimization, and implementation work by the credited developer.
// Future modifications and contributions should retain existing
// attribution and acknowledge the original work.

// Rebuilt from the decompiled build (method by method).
// The last half minute of everyone's voice, in memory only, so a voice report can carry what was said:
// one Recording per voice user (the voice room's user id, which is the game's: the leaderboard's
// Row.uid), plus Self, your own voice as it went out (GillaVoiceGate keeps it, after the gate).
// Each Recording is a ring of 16 kHz mono mu-law (one byte a sample, 480000 bytes: 30 s). Frames come
// in on Photon's decoder / encoder threads, are mixed down to mono, low-passed (7 kHz, above 16 kHz),
// resampled and written into the ring under the Recording's lock. Silence longer than half a second
// isn't kept, so the ring holds talk. Wav turns the newest part of it into a 16-bit PCM WAV (at least
// a second of it, or nothing). Recordings whose voices are all gone are kept two minutes, and at most
// 40 are kept (the longest gone go first). Nothing here leaves the headset.
//
// Fed by GillaVoiceClient.Recall (every remote voice: Track) and GillaVoiceGate (Self). NetworkBootstrap
// lets go of everything on leaving a room (LetGo); GillaLeaderboard's voice report takes a Clip.
using System;
using System.Collections.Generic;
using UnityEngine;

public static class GillaVoiceRecall
{
    // The rate the ring keeps (samples a second).
    // RECOVERY: kept for project callers (not in build): the build writes 16000 in place.
    public const int LowRate = Rate;

    private const int Rate = 16000;
    private const int RingBytes = 480000;            // 30 s at 16 kHz
    private const long KeepGoneTicks = 1200000000L;  // 120 s
    private const int MostKept = 40;
    private const double TalkLevel = 0.003;          // RMS counted as talk
    private const double LowPass = -43982.2971502571; // -2 pi 7000 Hz

    private static readonly Dictionary<string, Recording> kept = new Dictionary<string, Recording>();
    private static Recording self;

    public sealed class Recording
    {
        private readonly object gate = new object();
        private byte[] ring;
        private int head;
        private int count;
        private long talked;     // samples written, all told
        private long lastTalk;   // when they last talked (UTC ticks), 0 never
        private double at;       // resampling phase, in input samples
        private float last;      // the last frame's last (filtered) sample
        private float low;       // the low-pass's state
        private int lowRate;     // the rate the low-pass is set for
        private float lowIn;     // the low-pass's coefficient
        private int quiet;       // quiet input samples in a row
        private float[] mono;
        private int voices;
        private long gone;

        // A voice of theirs was linked.
        internal void Linked()
        {
            lock (gate)
            {
                voices++;
                gone = 0L;
            }
        }

        // Everything held is forgotten (the ring stays allocated).
        internal void Empty()
        {
            lock (gate)
            {
                if (ring != null) Array.Clear(ring, 0, ring.Length);
                head = 0;
                count = 0;
                lastTalk = 0L;
                quiet = 0;
            }
        }

        // One of their voices went away.
        public void Unlinked()
        {
            lock (gate)
            {
                int v = voices;
                if (v - 1 >= 0)
                {
                    v--;
                    voices = v;
                }
                if (v == 0) gone = DateTime.UtcNow.Ticks;
            }
        }

        // When the last of their voices went (UTC ticks), 0 while one is still linked.
        public long GoneTicks
        {
            get { lock (gate) return gone; }
        }

        public int Bytes
        {
            get { lock (gate) return ring != null ? ring.Length : 0; }
        }

        public float Seconds
        {
            get { lock (gate) return count / 16000f; }
        }

        public long Talked
        {
            get { lock (gate) return talked; }
        }

        // RECOVERY: kept for project callers (not in build): seconds since they last talked (float.MaxValue never).
        public float Ago
        {
            get
            {
                long t;
                lock (gate) t = lastTalk;
                if (t == 0L) return float.MaxValue;
                return Mathf.Max(0f, (float)((DateTime.UtcNow.Ticks - t) / 10000000.0));
            }
        }

        // A frame of their voice (interleaved samples, -1..1), on any thread.
        public void Add(float[] frame, int rate, int channels)
        {
            if (frame == null || rate < 8000 || frame.Length == 0) return;
            int ch = Math.Max(1, channels);
            int n = frame.Length / ch;
            if (n == 0) return;
            lock (gate)
            {
                if (mono == null || n > mono.Length) mono = new float[n];
                if (lowRate != rate)
                {
                    lowRate = rate;
                    float k = 1f;
                    if (rate > 16000) k = (float)(1.0 - Math.Exp(LowPass / rate));
                    lowIn = k;
                }
                double sum = 0.0;
                for (int i = 0, j = 0; i < n; i++, j += ch)
                {
                    float s = 0f;
                    for (int c = 0; c < ch; c++) s += frame[j + c];
                    s /= ch;
                    low += (s - low) * lowIn;
                    mono[i] = low;
                    sum += (double)s * s;
                }
                double rms = Math.Sqrt(sum / n);
                if (rms < TalkLevel)
                {
                    quiet += n;
                    if (quiet > rate * 0.5f)
                    {
                        at = 0.0;
                        last = mono[n - 1];
                        return;
                    }
                }
                else
                {
                    quiet = 0;
                }
                if (ring == null) ring = new byte[RingBytes];
                double end = n - 1;
                double pos = at;
                if (pos <= end)
                {
                    double step = rate / 16000.0;
                    do
                    {
                        int i = (int)Math.Floor(pos);
                        float a = i < 0 ? last : mono[i];
                        int j = i + 1 >= n ? n - 1 : i + 1;
                        float b = mono[j];
                        ring[head] = MuLaw(a + (b - a) * (float)(pos - i));
                        head = head + 1 == ring.Length ? 0 : head + 1;
                        if (count < ring.Length) count++;
                        talked++;
                        pos = at + step;
                        at = pos;
                    }
                    while (pos <= end);
                }
                at = pos - n;
                last = mono[n - 1];
                if (rms >= TalkLevel) lastTalk = DateTime.UtcNow.Ticks;
            }
        }

        public byte[] Wav(out float seconds, out float ago)
        {
            return Wav(out seconds, out ago, 0f);
        }

        // The newest `newest` seconds held (all of it at 0) as a 16 kHz WAV; null under a second.
        public byte[] Wav(out float seconds, out float ago, float newest)
        {
            lock (gate)
            {
                int n = count;
                if (newest > 0f) n = Math.Min(n, (int)(newest * 16000f));
                seconds = n / 16000f;
                ago = lastTalk != 0L ? (float)((DateTime.UtcNow.Ticks - lastTalk) / 10000000.0) : 0f;
                if (ring == null || n < 16000) return null;
                byte[] wav = new byte[n * 2 + 44];
                WavHeader(wav, n, 16000);
                int len = ring.Length;
                int i = (head - n + len) % len;
                int o = 44;
                for (int k = 0; k < n; k++)
                {
                    short v = FromMuLaw(ring[i]);
                    wav[o] = (byte)v;
                    wav[o + 1] = (byte)(v >> 8);
                    o += 2;
                    i = i + 1 == len ? 0 : i + 1;
                }
                return wav;
            }
        }

        // RECOVERY: kept for project callers (not in build): GillaVoiceReports asks with optional lengths.
        public byte[] Wav(float? seconds, float? ago, float newest)
        {
            float s, a;
            return Wav(out s, out a, newest < float.MaxValue ? newest : 0f);
        }

        // RECOVERY: kept for project callers (not in build).
        public byte[] Wav(float? seconds, float? ago)
        {
            float s, a;
            return Wav(out s, out a, seconds ?? 0f);
        }
    }

    public static void Forget()
    {
        lock (kept)
        {
            kept.Clear();
            self = null;
        }
    }

    // Leaving the room: every voice is forgotten, and what you said is emptied.
    public static void LetGo()
    {
        lock (kept)
        {
            kept.Clear();
            if (self != null) self.Empty();
        }
    }

    public static Recording Self
    {
        get
        {
            lock (kept)
            {
                if (self == null) self = new Recording();
                return self;
            }
        }
    }

    // That voice user's Recording, made if there's none, with one more voice linked.
    public static Recording Track(string user)
    {
        if (string.IsNullOrEmpty(user)) return null;
        lock (kept)
        {
            Prune(DateTime.UtcNow.Ticks);
            Recording r;
            if (!kept.TryGetValue(user, out r))
            {
                r = new Recording();
                kept[user] = r;
            }
            r.Linked();
            return r;
        }
    }

    // RECOVERY: kept for project callers (not in build).
    public static Recording Find(string user)
    {
        if (string.IsNullOrEmpty(user)) return null;
        lock (kept)
        {
            Recording r;
            return kept.TryGetValue(user, out r) ? r : null;
        }
    }

    // All that's held of that user's voice as a WAV, null when there's none (or under a second).
    public static byte[] Clip(string user, out float seconds, out float ago)
    {
        seconds = 0f;
        ago = 0f;
        if (string.IsNullOrEmpty(user)) return null;
        Recording r;
        bool found;
        lock (kept)
        {
            Prune(DateTime.UtcNow.Ticks);
            found = kept.TryGetValue(user, out r);
        }
        if (!found) return null;
        return r.Wav(out seconds, out ago, 0f);
    }

    public static float Seconds(string user)
    {
        if (string.IsNullOrEmpty(user)) return 0f;
        lock (kept)
        {
            Recording r;
            if (!kept.TryGetValue(user, out r)) return 0f;
            return r.Seconds;
        }
    }

    public static int Count
    {
        get { lock (kept) return kept.Count; }
    }

    public static long BytesHeld
    {
        get
        {
            lock (kept)
            {
                long n = 0L;
                foreach (Recording r in kept.Values) if (r != null) n += r.Bytes;
                return n;
            }
        }
    }

    // Forgets voices gone two minutes, then the longest gone while more than 40 are kept.
    public static void Prune(long now)
    {
        lock (kept)
        {
            List<string> drop = null;
            foreach (KeyValuePair<string, Recording> kv in kept)
            {
                long g = kv.Value.GoneTicks;
                if (g != 0L && now - g > KeepGoneTicks) (drop ?? (drop = new List<string>())).Add(kv.Key);
            }
            if (drop != null) foreach (string k in drop) kept.Remove(k);
            while (kept.Count > MostKept)
            {
                string oldest = null;
                long when = long.MaxValue;
                foreach (KeyValuePair<string, Recording> kv in kept)
                {
                    long g = kv.Value.GoneTicks;
                    if (g != 0L && g < when)
                    {
                        when = g;
                        oldest = kv.Key;
                    }
                }
                if (oldest == null) break;
                kept.Remove(oldest);
            }
        }
    }

    // G.711 mu-law, from -1..1.
    public static byte MuLaw(float v)
    {
        v = Math.Max(-1f, Math.Min(1f, v));
        int s = (int)(v * 32767f);
        int sign = s < 0 ? 0x80 : 0;
        int m = s < 0 ? -s : s;
        if (m > 32635) m = 32635;
        m += 0x84;
        int exponent = 7;
        for (int mask = 0x4000; (m & mask) == 0 && exponent > 0; mask >>= 1) exponent--;
        int mantissa = (m >> (exponent + 3)) & 0x0F;
        return (byte)~(sign | (exponent << 4) | mantissa);
    }

    // G.711 mu-law, to 16 bit.
    public static short FromMuLaw(byte u)
    {
        int x = ~u & 0xFF;
        int exponent = (x >> 4) & 0x07;
        int sample = (((x & 0x0F) << 3) + 0x84) << exponent;
        return (short)((x & 0x80) != 0 ? 0x84 - sample : sample - 0x84);
    }

    // The 44 byte RIFF header of a 16 bit mono PCM WAV, at the start of wav.
    public static void WavHeader(byte[] wav, int samples, int rate)
    {
        int data = samples * 2;
        Text(0, "RIFF");
        Int(4, 36 + data);
        Text(8, "WAVE");
        Text(12, "fmt ");
        Int(16, 16);
        Short(20, 1);
        Short(22, 1);
        Int(24, rate);
        Int(28, rate * 2);
        Short(32, 2);
        Short(34, 16);
        Text(36, "data");
        Int(40, data);

        void Text(int at, string s)
        {
            for (int i = 0; i < s.Length; i++) wav[at + i] = (byte)s[i];
        }

        void Int(int at, int v)
        {
            wav[at] = (byte)v;
            wav[at + 1] = (byte)(v >> 8);
            wav[at + 2] = (byte)(v >> 16);
            wav[at + 3] = (byte)(v >> 24);
        }

        void Short(int at, int v)
        {
            wav[at] = (byte)v;
            wav[at + 1] = (byte)(v >> 8);
        }
    }
}
