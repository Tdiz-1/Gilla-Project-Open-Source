// ORIGINAL PROJECT ATTRIBUTION
// Project made by Tdiz (https://github.com/Tdiz-1). This notice must not be removed.
// Please preserve the original developer credits and attribution.
// This project contains substantial restoration, development,
// optimization, and implementation work by the credited developer.
// Future modifications and contributions should retain existing
// attribution and acknowledge the original work.

// Rebuilt from the decompiled build (IL2CPP ISIL / ARM64 of MicLevel), not the original source.
// How loud you are into the microphone, for the mouth and the face (Level, smoothed; RawLevel; Db). It records
// the headset mic into a looping one-second clip and measures the last sampleWindow samples each frame. It
// tries the next sample rate when the mic stalls or won't start, asks for the permission once a run, and lets
// the mic go while VOICE CHAT is off (State VoiceOff). ExternalLevel / externalOnly let the voice recorder
// feed it instead (NetworkBootstrap: the Quest lets one thing record at a time). V on the keyboard fakes talking.
using System;
using UnityEngine;
using UnityEngine.Android;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.Controls;

public class MicLevel : MonoBehaviour
{
    public enum MicState
    {
        Starting = 0,
        NoPermission = 1,
        NoDevice = 2,
        StartFailed = 3,
        Stalled = 4,
        SilentInput = 5,
        Running = 6,
        VoiceOff = 7
    }

    [Header("Range (dBFS)")]
    [Tooltip("Below this you count as silent. The Quest mic runs quiet, hence the low floor.")]
    public float minDb = -58f;
    [Tooltip("At this and above the face is at full stretch (shouting).")]
    public float maxDb = -20f;
    [Header("Response")]
    [Tooltip("How fast the face opens when you start talking.")]
    public float attack = 25f;
    [Tooltip("How fast it settles back when you stop.")]
    public float release = 8f;
    public int sampleWindow = 512;
    [Header("Testing without a mic")]
    public bool useKeyboardFallback = true;
    public KeyCode testKey = KeyCode.V;
    public float ExternalLevel = -1f;
    public bool externalOnly;
    private AudioClip clip;
    private string device;
    private float[] buffer;
    private int lastPos = -1;
    private float posStuckFor;
    private float retryIn;
    private int rateIndex;
    private float zeroFor;
    private KeyCode mappedFrom = (KeyCode)(-1);
    private Key mappedKey = Key.V;

    // The rates tried in turn (the first is the output rate) when the mic won't start or stalls.
    private static readonly int[] Rates = { 0, 48000, 44100, 16000 };

    public float Level { get; private set; }
    public float RawLevel { get; private set; }
    public float Db { get; private set; }
    public MicState State { get; private set; }

    // Testing only (nothing in the build reads it).
    public static bool TestDenied;
    private static bool asked;

    // VOICE CHAT is off for you: the mic isn't read at all.
    public static bool VoiceOff { get { return !GillaVoiceChat.On; } }

    // Recording is allowed.
    public static bool Allowed { get { return GillaMic.Allowed; } }

    // How many times the microphone has been asked for this run (at most once: AskOnce).
    public static int Asks { get; private set; }

    public static void AskOnce()
    {
        if (asked || Allowed)
        {
            return;
        }
        asked = true;
        Asks = Asks + 1;
        GillaMic.AskOnce();
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void Forget()
    {
        asked = false;
        Asks = 0;
        TestDenied = false;
    }

    private void Awake()
    {
        buffer = new float[Mathf.Max(sampleWindow, 64)];
    }

    private void Start()
    {
        TryStartMic();
    }

    public void Restart()
    {
        externalOnly = false;
        ExternalLevel = -1f;
        TryStartMic();
    }

    private void TryStartMic()
    {
        if (VoiceOff)
        {
            Hush();
            return;
        }
        StopMic();
        if (externalOnly)
        {
            retryIn = 0f;
            State = MicState.Running;
            return;
        }
        if (!Allowed)
        {
            State = MicState.NoPermission;
            AskOnce();
            retryIn = 1f;
            return;
        }
        string[] devices = Microphone.devices;
        if (devices == null || devices.Length == 0)
        {
            State = MicState.NoDevice;
            retryIn = 2f;
            Debug.LogWarning("[MicLevel] no microphone device");
            return;
        }
        device = devices[0];
        int minFreq;
        int maxFreq;
        Microphone.GetDeviceCaps(device, out minFreq, out maxFreq);
        int[] rates = (int[])Rates.Clone();
        rates[0] = AudioSettings.outputSampleRate;
        int frequency = rates[rateIndex % rates.Length];
        if ((minFreq | maxFreq) != 0)
        {
            int f = frequency < maxFreq ? frequency : maxFreq;
            frequency = frequency < minFreq ? minFreq : f;
        }
        clip = Microphone.Start(device, true, 1, frequency);
        if (clip == null)
        {
            State = MicState.StartFailed;
            retryIn = 2f;
            rateIndex++;
            Debug.LogWarning(string.Format("[MicLevel] Microphone.Start failed on '{0}' at {1}Hz (caps {2}-{3})", device, frequency, minFreq, maxFreq));
            return;
        }
        lastPos = -1;
        posStuckFor = 0f;
        State = MicState.Running;
        Debug.Log(string.Format("[MicLevel] listening on '{0}' at {1}Hz (caps {2}-{3}, sys {4})", new object[] { device, frequency, minFreq, maxFreq, AudioSettings.outputSampleRate }));
    }

    private void StopMic()
    {
        if (clip != null && !string.IsNullOrEmpty(device) && Microphone.IsRecording(device))
        {
            Microphone.End(device);
        }
        clip = null;
    }

    // VOICE CHAT off: the mic is let go and every level reads silent.
    private void Hush()
    {
        StopMic();
        if (State != MicState.VoiceOff)
        {
            Debug.Log("[MicLevel] voice chat is off: the mic isn't read");
        }
        zeroFor = 0f;
        lastPos = -1;
        Db = -80f;
        State = MicState.VoiceOff;
        posStuckFor = 0f;
        retryIn = 0f;
        Level = 0f;
        RawLevel = 0f;
    }

    private void Update()
    {
        if (VoiceOff)
        {
            Hush();
            return;
        }
        // VOICE CHAT back on: start the mic again.
        if (State == MicState.VoiceOff)
        {
            TryStartMic();
        }
        float dt = Time.deltaTime;
        if (dt <= 0f)
        {
            return;
        }
        if (externalOnly)
        {
            if (clip != null)
            {
                StopMic();
            }
            RawLevel = Mathf.Clamp01(ExternalLevel);
        }
        else if (ExternalLevel >= 0f)
        {
            RawLevel = Mathf.Clamp01(ExternalLevel);
        }
        else
        {
            if (retryIn > 0f)
            {
                retryIn -= dt;
                if (retryIn <= 0f)
                {
                    TryStartMic();
                }
            }
            if (clip != null)
            {
                int pos = Microphone.GetPosition(device);
                if (pos == lastPos)
                {
                    posStuckFor += dt;
                    if (posStuckFor > 2f)
                    {
                        State = MicState.Stalled;
                        Debug.LogWarning("[MicLevel] microphone is not delivering samples - trying the next sample rate");
                        rateIndex++;
                        // one 8-byte store in the build: posStuckFor = 0, retryIn = 1
                        posStuckFor = 0f;
                        retryIn = 1f;
                    }
                }
                else
                {
                    lastPos = pos;
                    posStuckFor = 0f;
                    if (State == MicState.Stalled)
                    {
                        State = MicState.Running;
                    }
                }
                if (pos >= buffer.Length)
                {
                    clip.GetData(buffer, pos - buffer.Length);
                    float sum = 0f;
                    for (int i = 0; i < buffer.Length; i++)
                    {
                        sum += buffer[i] * buffer[i];
                    }
                    float rms = Mathf.Sqrt(sum / buffer.Length);
                    float db = Mathf.Log10(Mathf.Max(rms, 1e-07f)) * 20f;
                    Db = db;
                    RawLevel = minDb != maxDb ? Mathf.Clamp01((db - minDb) / (maxDb - minDb)) : 0f;
                    if (rms >= 1e-06f)
                    {
                        zeroFor = 0f;
                        if (State == MicState.SilentInput)
                        {
                            State = MicState.Running;
                        }
                    }
                    else
                    {
                        zeroFor += dt;
                        if (zeroFor > 3f && State == MicState.Running)
                        {
                            State = MicState.SilentInput;
                        }
                    }
                }
            }
            else
            {
                RawLevel = 0f;
            }
            if (useKeyboardFallback)
            {
                Keyboard keyboard = Keyboard.current;
                if (keyboard != null)
                {
                    KeyControl key = keyboard[TestKeyMapped];
                    if (key.isPressed)
                    {
                        float wave = Mathf.Sin(Time.time * 7f) * 0.5f + 0.5f;
                        RawLevel = Mathf.Max(RawLevel, wave);
                    }
                }
            }
        }
        float level = Level;
        float target = RawLevel;
        float rate = target > level ? attack : release;
        float k = Mathf.Clamp01(1f - Mathf.Exp(-(rate * dt)));
        Level = level + (target - level) * k;
    }

    private Key TestKeyMapped
    {
        get
        {
            if (testKey != mappedFrom)
            {
                mappedFrom = testKey;
                if (!Enum.TryParse<Key>(testKey.ToString(), out mappedKey))
                {
                    mappedKey = Key.V;
                }
            }
            return mappedKey;
        }
    }

    private void OnDisable()
    {
        StopMic();
    }

    private void OnApplicationFocus(bool focused)
    {
        if (focused && isActiveAndEnabled && !externalOnly)
        {
            TryStartMic();
        }
    }
}
