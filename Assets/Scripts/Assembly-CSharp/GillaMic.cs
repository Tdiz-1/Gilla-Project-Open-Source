// ORIGINAL PROJECT ATTRIBUTION
// Project made by Tdiz (https://github.com/Tdiz-1). This notice must not be removed.
// Please preserve the original developer credits and attribution.
// This project contains substantial restoration, development,
// optimization, and implementation work by the credited developer.
// Future modifications and contributions should retain existing
// attribution and acknowledge the original work.

// Rebuilt from the decompiled build (IL2CPP ISIL of GillaMic), not the original source.
// The microphone permission: whether we may record (Allowed), and asking for it once a run (AskOnce: the
// voice chat's MicLevel and the LIV camera's MIC both want it). Refused for good ("don't ask again"): it's
// never asked again ("Gilla.Mic.NeverAsk"), the Quest's settings can still turn it on. Whatever is waiting
// for the mic sees Allowed turn true on its own (NetworkBootstrap, MicLevel), nothing is restarted from here.
using UnityEngine;
using UnityEngine.Android;

public static class GillaMic
{
    private const string NeverAsk = "Gilla.Mic.NeverAsk";
    private static bool asked;

    public static bool Allowed
    {
        get
        {
#if UNITY_ANDROID && !UNITY_EDITOR
            return Permission.HasUserAuthorizedPermission(Permission.Microphone);
#else
            // RECOVERY: the build is Android-only and asks the permission outright; off the headset nothing asks.
            return true;
#endif
        }
    }

    public static void AskOnce()
    {
        if (asked || Allowed) return;
        if (PlayerPrefs.GetInt(NeverAsk, 0) == 1) return;
        asked = true;
#if UNITY_ANDROID && !UNITY_EDITOR
        PermissionCallbacks told = new PermissionCallbacks();
        told.PermissionGranted += _ => Debug.Log("[Mic] allowed");
        told.PermissionDenied += _ => Debug.Log("[Mic] not allowed: asked again next time the game starts");
        told.PermissionDeniedAndDontAskAgain += _ =>
        {
            PlayerPrefs.SetInt(NeverAsk, 1);
            PlayerPrefs.Save();
            Debug.Log("[Mic] not allowed, for good: never asked again (it can be turned on in the Quest's settings)");
        };
        Permission.RequestUserPermission(Permission.Microphone, told);
#endif
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void Forget()
    {
        asked = false;
    }
}
