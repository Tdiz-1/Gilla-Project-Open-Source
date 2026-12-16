// ORIGINAL PROJECT ATTRIBUTION
// Please preserve the original developer credits and attribution.
// This project contains substantial restoration, development,
// optimization, and implementation work by the credited developer.
// Future modifications and contributions should retain existing
// attribution and acknowledge the original work.

// Reconstructed for the restored project from the shipped build's metadata (no method bodies survived).
// Which button shapeshifts (a monster player back to an ape and on): X on the left controller by
// default, or A on the right one (A is also push-to-talk's, so it's a choice). Kept on the device, as
// GillaTurn keeps the turn settings. Down() is whether the chosen button is held now.
using UnityEngine;
using UnityEngine.XR;

public static class GillaShapeshiftButton
{
    private const string Key = "GillaShapeshiftA";
    private static bool loaded;
    private static bool a;

    public static bool UseA
    {
        get
        {
            Load();
            return a;
        }
        set
        {
            Load();
            a = value;
            PlayerPrefs.SetInt(Key, value ? 1 : 0);
            PlayerPrefs.Save();
        }
    }

    // As the settings show it.
    public static string Name
    {
        get { return UseA ? "A" : "X"; }
    }

    public static bool Down()
    {
        if (!XRSettings.isDeviceActive) return false;
        InputDevice device = InputDevices.GetDeviceAtXRNode(UseA ? XRNode.RightHand : XRNode.LeftHand);
        if (!device.isValid) return false;
        bool pressed;
        if (!device.TryGetFeatureValue(CommonUsages.primaryButton, out pressed)) return false;
        return pressed;
    }

    private static void Load()
    {
        if (loaded) return;
        loaded = true;
        a = PlayerPrefs.GetInt(Key, 0) == 1;
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void Forget()
    {
        loaded = false;
        a = false;
    }
}
