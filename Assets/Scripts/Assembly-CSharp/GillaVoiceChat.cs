// ORIGINAL PROJECT ATTRIBUTION
// Project made by Tdiz (https://github.com/Tdiz-1). This notice must not be removed.
// Please preserve the original developer credits and attribution.
// This project contains substantial restoration, development,
// optimization, and implementation work by the credited developer.
// Future modifications and contributions should retain existing
// attribution and acknowledge the original work.

// Rebuilt from the decompiled build (method by method).
// VOICE CHAT on the computer's SETTINGS page, kept on the device. Off: you hear nobody's voice and nobody
// hears yours (GillaVoiceClient leaves the voice room, GillaVoiceGate holds your frames back). It starts on.
// OPEN SOURCE: the build's start by Meta age group (GillaAge) and the parental-consent lock (GillaParentConsent)
// are gone with Meta; there is no account age here.
using UnityEngine;

public static class GillaVoiceChat
{
    private class Watcher : MonoBehaviour
    {
        private void Update()
        {
            GillaVoiceReports.Refresh();
        }
    }

    private const string Key = "Gilla.VoiceChat.none";

    private static bool loaded;
    private static int choice;          // 0 not chosen (on), 1 on, 2 off
    private static volatile bool on = true;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void Forget()
    {
        loaded = false;
        choice = 0;
        on = true;
    }

    public static bool On
    {
        get
        {
            Step();
            return on;
        }
    }

    // Any thread: the last Step's answer.
    public static bool Off { get { return !on; } }

    // Off by your choice (shown as off).
    public static bool ShownOff { get { return !on; } }

    public static bool CanSwitch { get { return true; } }

    public static string Label
    {
        get { return On ? "ON" : "OFF"; }
    }

    // Main thread: reads your saved choice.
    public static void Step()
    {
        if (!loaded)
        {
            loaded = true;
            choice = Mathf.Clamp(PlayerPrefs.GetInt(Key, 0), 0, 2);
        }
        bool now = choice != 2;
        if (on != now)
        {
            Debug.Log("[VoiceChat] voice chat is " + (now ? "on" : "off"));
        }
        on = now;
    }

    public static bool Set(bool want)
    {
        Step();
        choice = want ? 1 : 2;
        PlayerPrefs.SetInt(Key, choice);
        PlayerPrefs.Save();
        Step();
        Say(want ? "VOICE CHAT IS ON" : "VOICE CHAT IS OFF",
            want ? "PLAYERS IN YOUR ROOM CAN HEAR YOU" : "YOU WON'T HEAR ANYONE, AND NOBODY HEARS YOU");
        return true;
    }

    private static void Say(string top, string bottom)
    {
        GillaHud hud = GillaHud.Instance;
        if (hud != null) hud.Note(top, bottom, 6f);
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void Boot()
    {
        if (UnityEngine.Object.FindAnyObjectByType<Watcher>() != null) return;
        GameObject go = new GameObject("GillaVoiceChat");
        go.hideFlags = HideFlags.HideInHierarchy;
        UnityEngine.Object.DontDestroyOnLoad(go);
        go.AddComponent<Watcher>();
    }
}
