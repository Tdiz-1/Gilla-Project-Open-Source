// ORIGINAL PROJECT ATTRIBUTION
// Project made by Tdiz (https://github.com/Tdiz-1). This notice must not be removed.
// Please preserve the original developer credits and attribution.
// This project contains substantial restoration, development,
// optimization, and implementation work by the credited developer.
// Future modifications and contributions should retain existing
// attribution and acknowledge the original work.

// Rebuilt from the decompiled build (IL2CPP ISIL / ARM64 of GillaVoiceGate), not the original source.
// The gate on your own voice, on the voice recorder's object: Photon tells it when the recorder makes its
// local voice (PhotonVoiceCreated) and it adds two last steps to that voice's pipeline. The first (Drop)
// lets frames through only while you may be heard: not while a moderator has muted you
// (GillaModeration.ReachDrift), not while push to talk is on and A isn't held (GillaPushToTalk.Muted), and
// not while voice chat is off for you (GillaVoiceChat.Off). Dropped frames never reach the encoder, but the
// mic keeps running. The second (KeepFloat / KeepShort) keeps what went out in GillaVoiceRecall.Self for
// voice reports (in memory only).
using System.Threading;
using Photon.Voice;
using Photon.Voice.Unity;
using UnityEngine;

public class GillaVoiceGate : MonoBehaviour
{
    private static int dropped;
    private bool inVoice;

    // Frames held back since the start (any thread may read it).
    public static int Dropped { get { return dropped; } }

    private void Start()
    {
        Recorder recorder = GetComponent<Recorder>();
        // Came after the recorder made its voice: have it make a new one, so the gate is in it.
        if (!inVoice && recorder != null && recorder.IsCurrentlyTransmitting)
        {
            recorder.RestartRecording();
        }
    }

    // Unity message sent by Recorder.
    private void PhotonVoiceCreated(PhotonVoiceCreatedParams p)
    {
        if (p == null) return;
        IAudioDesc desc = p.AudioDesc;
        int rate = desc != null ? desc.SamplingRate : 0;
        int channels = desc != null ? desc.Channels : 0;
        if (channels < 1) channels = 1;
        LocalVoiceFramed<float> f = p.Voice as LocalVoiceFramed<float>;
        if (f != null)
        {
            f.AddPostProcessor(new IProcessor<float>[] { new Drop<float>(), new KeepFloat(rate, channels) });
            inVoice = true;
            return;
        }
        LocalVoiceFramed<short> s = p.Voice as LocalVoiceFramed<short>;
        if (s != null)
        {
            s.AddPostProcessor(new IProcessor<short>[] { new Drop<short>(), new KeepShort(rate, channels) });
            inVoice = true;
            return;
        }
        Debug.LogWarning("[GillaVoiceGate] a voice it can't sit on: " + (p.Voice != null ? p.Voice.GetType().Name : "none"));
    }

    // Unity message sent by Recorder.
    private void PhotonVoiceRemoved()
    {
        inVoice = false;
    }

    // On the encoder's thread: the frame, or nothing while you mayn't be heard.
    public static T[] Through<T>(T[] frame)
    {
        if (GillaModeration.ReachDrift || GillaPushToTalk.Muted || GillaVoiceChat.Off)
        {
            Interlocked.Increment(ref dropped);
            return null;
        }
        return frame;
    }

    // On the encoder's thread, after the gate: what went out is kept (GillaVoiceRecall.Self), unchanged.
    private class KeepFloat : IProcessor<float>
    {
        private readonly int rate;
        private readonly int channels;
        private readonly GillaVoiceRecall.Recording to;

        public KeepFloat(int rate, int channels)
        {
            to = GillaVoiceRecall.Self;
            this.rate = rate;
            this.channels = channels;
        }

        public float[] Process(float[] buf)
        {
            if (buf != null && rate >= 1 && to != null)
            {
                to.Add(buf, rate, channels);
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
            to = GillaVoiceRecall.Self;
            this.rate = rate;
            this.channels = channels;
        }

        public short[] Process(short[] buf)
        {
            if (buf != null && rate >= 1)
            {
                if (f == null || f.Length != buf.Length) f = new float[buf.Length];
                for (int i = 0; i < buf.Length; i++) f[i] = buf[i] / 32768f;
                if (to != null) to.Add(f, rate, channels);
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
