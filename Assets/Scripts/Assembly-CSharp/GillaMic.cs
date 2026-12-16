// ORIGINAL PROJECT ATTRIBUTION
// Please preserve the original developer credits and attribution.
// This project contains substantial restoration, development,
// optimization, and implementation work by the credited developer.
// Future modifications and contributions should retain existing
// attribution and acknowledge the original work.

// Restored for the rebuilt project from the shipped build's metadata (no method bodies survived).
// The microphone permission: whether we may record (Allowed), and asking for it once a run, not
// again and again (AskOnce: the voice chat and the LIV camera's MIC both want it). When it's given,
// the voice recorder (or, out of a room, the mouth's MicLevel) starts over so it picks the mic up.
using UnityEngine;
using UnityEngine.Android;

public static class GillaMic
{
    private static bool asked;

    // Recording is allowed: always off Android (the desktop asks nobody); on the headset, the user said yes.
    public static bool Allowed
    {
        get
        {
            if (Application.platform != RuntimePlatform.Android) return true;
            try
            {
                return Permission.HasUserAuthorizedPermission(Permission.Microphone);
            }
            catch (System.Exception)
            {
                return false;
            }
        }
    }

    public static void AskOnce()
    {
        if (asked || Allowed) return;
        asked = true;
        if (Application.platform != RuntimePlatform.Android) return;
        try
        {
            PermissionCallbacks told = new PermissionCallbacks();
            told.PermissionGranted += _ => Granted();
            told.PermissionDenied += _ => Debug.Log("[GillaMic] the microphone wasn't allowed: nobody hears you, and the LIV camera records no voice");
            told.PermissionDeniedAndDontAskAgain += _ => Debug.Log("[GillaMic] the microphone was refused for good (allow it in the headset's settings)");
            Permission.RequestUserPermission(Permission.Microphone, told);
        }
        catch (System.Exception e)
        {
            Debug.LogWarning("[GillaMic] couldn't ask for the microphone: " + e.Message);
        }
    }

    private static void Granted()
    {
        Debug.Log("[GillaMic] microphone allowed");
        NetworkBootstrap boot = NetworkBootstrap.Instance;
        if (boot == null) return;
        if (boot.voice != null)
        {
            boot.voice.RestartRecording();
        }
        if (boot.mic != null && !boot.mic.externalOnly)
        {
            boot.mic.Restart();
        }
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void Forget()
    {
        asked = false;
    }
}
