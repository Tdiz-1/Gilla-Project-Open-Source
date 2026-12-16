// ORIGINAL PROJECT ATTRIBUTION
// Please preserve the original developer credits and attribution.
// This project contains substantial restoration, development,
// optimization, and implementation work by the credited developer.
// Future modifications and contributions should retain existing
// attribution and acknowledge the original work.

// Restored for the rebuilt project from the shipped build's metadata (no method bodies survived).
// The gate on your own voice, on the voice recorder's object: Photon tells it when the recorder
// makes its local voice (PhotonVoiceCreated) and it adds a last step to that voice's pipeline,
// after the level meter and voice detector, which lets frames through only while you may be heard:
// not while a moderator has muted you (GillaModeration) and not while push to talk is on and A
// isn't held (GillaPushToTalk). Dropped frames never reach the encoder, so nobody hears them, but
// the mic keeps running: your mouth still moves for you and the mute reminder still hears you.
//
// After the gate, the last minute of your own voice as it went out is kept for voice reports (KeepFloat /
// KeepShort into GillaVoiceRecall.Self: in memory only, nothing leaves the headset from here).
using System.Threading;
using Photon.Voice;
using Photon.Voice.Unity;
using UnityEngine;

public class GillaVoiceGate : MonoBehaviour
{
    private static int dropped;
    private static volatile bool open = true;
    private bool inVoice;
    private Recorder recorder;
    private bool restarted;

    // Frames held back since the start (any thread may read it).
    public static int Dropped { get { return dropped; } }

    // Whether your voice may go out now (as the gate last saw it, on the main thread).
    public static bool Open { get { return open; } }

    public bool InVoice { get { return inVoice; } }

    // Puts the gate on a recorder's object (once).
    public static GillaVoiceGate On(Recorder rec)
    {
        if (rec == null) return null;
        GillaVoiceGate gate = rec.GetComponent<GillaVoiceGate>();
        if (gate == null) gate = rec.gameObject.AddComponent<GillaVoiceGate>();
        return gate;
    }

    private void Start()
    {
        recorder = GetComponent<Recorder>();
        Refresh();
        // Came after the recorder made its voice: have it make a new one, so the gate is in it.
        if (recorder != null && !inVoice && !restarted && recorder.LevelMeter != null)
        {
            restarted = true;
            recorder.RestartRecording();
        }
    }

    private void Update()
    {
        Refresh();
    }

    private static void Refresh()
    {
        bool silenced = false;
        try { silenced = GillaModeration.Silenced; } catch (System.Exception) { }
        open = !silenced && !GillaPushToTalk.Muted && GillaVoiceChat.On;   // VOICE CHAT off (computer): nothing goes out
    }

    // Unity message sent by Recorder.
    private void PhotonVoiceCreated(PhotonVoiceCreatedParams p)
    {
        if (p == null || p.Voice == null) return;
        Refresh();
        int rate = p.Voice.Info.SamplingRate;
        int channels = p.Voice.Info.Channels;
        LocalVoiceAudioFloat f = p.Voice as LocalVoiceAudioFloat;
        if (f != null)
        {
            f.AddPostProcessor(new Drop<float>());
            f.AddPostProcessor(new KeepFloat(rate, channels));
            inVoice = true;
            return;
        }
        LocalVoiceAudioShort s = p.Voice as LocalVoiceAudioShort;
        if (s != null)
        {
            s.AddPostProcessor(new Drop<short>());
            s.AddPostProcessor(new KeepShort(rate, channels));
            inVoice = true;
            return;
        }
        Debug.LogWarning("[GillaVoiceGate] the recorder's voice is of a kind the gate can't hold back: " + p.Voice.GetType().Name);
    }

    // Unity message sent by Recorder.
    private void PhotonVoiceRemoved()
    {
        inVoice = false;
    }

    // On the encoder's thread: the frame, or nothing while you mayn't be heard.
    public static T[] Through<T>(T[] frame)
    {
        if (open) return frame;
        Interlocked.Increment(ref dropped);
        return null;
    }

    // On the encoder's thread, after the gate: what went out is kept (GillaVoiceRecall.Self), unchanged.
    private class KeepFloat : IProcessor<float>
    {
        private readonly int rate;
        private readonly int channels;
        private readonly GillaVoiceRecall.Recording to;

        public KeepFloat(int rate, int channels)
        {
            this.rate = rate;
            this.channels = channels;
            to = GillaVoiceRecall.Self;
        }

        public float[] Process(float[] buf)
        {
            if (buf != null && to != null)
            {
                try { to.Add(buf, rate, channels); } catch (System.Exception) { }
            }
            return buf;
        }

        public void Dispose()
        {
        }
    }

    private class KeepShort : IProcessor<short>
    {
        private readonly int rate;
        private readonly int channels;
        private readonly GillaVoiceRecall.Recording to;
        private float[] f;

        public KeepShort(int rate, int channels)
        {
            this.rate = rate;
            this.channels = channels;
            to = GillaVoiceRecall.Self;
        }

        public short[] Process(short[] buf)
        {
            if (buf != null && to != null)
            {
                if (f == null || f.Length != buf.Length) f = new float[buf.Length];
                for (int i = 0; i < buf.Length; i++) f[i] = buf[i] / 32768f;
                try { to.Add(f, rate, channels); } catch (System.Exception) { }
            }
            return buf;
        }

        public void Dispose()
        {
        }
    }

    private class Drop<T> : IProcessor<T>
    {
        public T[] Process(T[] buf)
        {
            return Through(buf);
        }

        public void Dispose()
        {
        }
    }
}
