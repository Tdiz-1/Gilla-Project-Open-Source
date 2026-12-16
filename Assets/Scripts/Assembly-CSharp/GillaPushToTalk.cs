// ORIGINAL PROJECT ATTRIBUTION
// Please preserve the original developer credits and attribution.
// This project contains substantial restoration, development,
// optimization, and implementation work by the credited developer.
// Future modifications and contributions should retain existing
// attribution and acknowledge the original work.

// Restored for the rebuilt project from the shipped build's metadata (no method bodies survived).
// Push to talk: when it's on (a setting kept on the device), your voice only goes out while you
// hold A on the right controller. The gate that drops the rest is GillaVoiceGate (the mic keeps
// running, so your level meter and mouth still work); the mic icon shows while you're heard.
// A Watcher, made after the first scene loads, reads the button every frame and makes sure the
// voice recorder has its gate.
using System;
using UnityEngine;
using UnityEngine.XR;

public static class GillaPushToTalk
{
    private const string Key = "Gilla.PushToTalk";
    private static bool loaded;
    private static bool on;
    private static bool holding;

    // Tests (and the desktop rig) may hold the button for you.
    public static Func<bool> TestHold;

    public static bool On
    {
        get
        {
            Load();
            return on;
        }
        set
        {
            Load();
            if (on == value) return;
            on = value;
            PlayerPrefs.SetInt(Key, on ? 1 : 0);
            PlayerPrefs.Save();
        }
    }

    public static bool Holding { get { return holding; } }

    // Nothing goes out now because of push to talk.
    public static bool Muted { get { return On && !holding; } }

    private static void Load()
    {
        if (loaded) return;
        loaded = true;
        on = PlayerPrefs.GetInt(Key, 0) == 1;
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void Forget()
    {
        loaded = false;
        on = false;
        holding = false;
        TestHold = null;
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void Boot()
    {
        if (UnityEngine.Object.FindAnyObjectByType<Watcher>() != null) return;
        GameObject go = new GameObject("GillaPushToTalk");
        UnityEngine.Object.DontDestroyOnLoad(go);
        go.AddComponent<Watcher>();
        Load();
        GillaVoiceVolume.Ready();
    }

    private static bool ReadA()
    {
        if (!XRSettings.isDeviceActive) return false;
        InputDevice device = InputDevices.GetDeviceAtXRNode(XRNode.RightHand);
        bool pressed = false;
        if (device.isValid)
        {
            device.TryGetFeatureValue(CommonUsages.primaryButton, out pressed);
        }
        return pressed;
    }

    private class Watcher : MonoBehaviour
    {
        private UnityEngine.Object gatedFor;

        private void Update()
        {
            bool test = false;
            try { test = TestHold != null && TestHold(); } catch (Exception) { }
            holding = ReadA() || test;
            bool heard = On && holding && !GillaModeration.Silenced;
            if (heard != GillaMicIcon.Shown)
            {
                GillaMicIcon.Show(heard);
            }
            NetworkBootstrap boot = NetworkBootstrap.Instance;
            if (boot != null && boot.voice != null && gatedFor != boot.voice)
            {
                gatedFor = boot.voice;
                GillaVoiceGate.On(boot.voice);
            }
        }
    }
}
