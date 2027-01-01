// ORIGINAL PROJECT ATTRIBUTION
// Project made by Tdiz (https://github.com/Tdiz-1). This notice must not be removed.
// Please preserve the original developer credits and attribution.
// This project contains substantial restoration, development,
// optimization, and implementation work by the credited developer.
// Future modifications and contributions should retain existing
// attribution and acknowledge the original work.

// Rebuilt from the decompiled build (IL2CPP ISIL / ARM64 of GillaPushToTalk), not the original source.
// Push to talk: when it's on (a setting kept on the device, "Gilla.PushToTalk"), your voice only goes out
// while you hold A on the right controller (B on the keyboard when no headset is on). GillaVoiceGate drops
// the rest (the mic keeps running, so your mouth still moves). A hidden Watcher, made after the first scene
// loads, reads the button every frame and shows the crossed-out mic (GillaMicIcon) while nobody hears you:
// push to talk not held, muted by a moderator, the mic not allowed, or VOICE CHAT shown off.
using System;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.XR;

public static class GillaPushToTalk
{
    private const string Key = "Gilla.PushToTalk";
    private static bool loaded;
    private static bool on;
    private static bool holding;

    // Tests (and the desktop rig) may hold the button for you: set, it's used instead of the controller.
    public static bool? TestHold;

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
            PlayerPrefs.SetInt(Key, value ? 1 : 0);
            PlayerPrefs.Save();
        }
    }

    public static bool Holding { get { return holding; } }

    // Nothing goes out now because of push to talk.
    public static bool Muted { get { return on && !holding; } }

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
        Load();
        if (UnityEngine.Object.FindAnyObjectByType<Watcher>() != null) return;
        GameObject go = new GameObject("GillaPushToTalk");
        go.hideFlags = HideFlags.HideInHierarchy;
        UnityEngine.Object.DontDestroyOnLoad(go);
        go.AddComponent<Watcher>();
    }

    private static bool ReadA()
    {
        if (TestHold.HasValue) return TestHold.Value;
        if (GillaSticks.AnyController(XRNode.RightHand))
        {
            return GillaSticks.Button(XRNode.RightHand, UnityEngine.XR.CommonUsages.primaryButton, "primaryButton");
        }
        Keyboard keyboard = Keyboard.current;
        if (!XRSettings.isDeviceActive && keyboard != null)
        {
            return keyboard.bKey.isPressed;
        }
        return false;
    }

    private class Watcher : MonoBehaviour
    {
        private void Update()
        {
            holding = ReadA();
            bool unheard = Muted || GillaModeration.ReachDrift || !MicLevel.Allowed || GillaVoiceChat.ShownOff;
            GillaMicIcon.Show(unheard);
        }
    }
}
