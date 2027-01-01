// ORIGINAL PROJECT ATTRIBUTION
// Project made by Tdiz (https://github.com/Tdiz-1). This notice must not be removed.
// Please preserve the original developer credits and attribution.
// This project contains substantial restoration, development,
// optimization, and implementation work by the credited developer.
// Future modifications and contributions should retain existing
// attribution and acknowledge the original work.

// Rebuilt from the decompiled IL2CPP build (cpp2il ISIL).
// Which button shapeshifts (a monster player back to an ape and on): Y on the left controller by
// default, or A on the right one. Kept on the device. Down() is whether the chosen button is held now;
// with no headset on, M on the keyboard.
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.XR;

public static class GillaShapeshiftButton
{
    private const string Key = "Gilla.ShapeshiftButton";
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
            if (a == value) return;
            a = value;
            PlayerPrefs.SetInt(Key, value ? 1 : 0);
            PlayerPrefs.Save();
        }
    }

    // As the settings show it.
    public static string Name
    {
        get { return UseA ? "A" : "Y"; }
    }

    public static bool Down()
    {
        bool useA = UseA;
        if (useA
            ? GillaSticks.Button(XRNode.RightHand, UnityEngine.XR.CommonUsages.primaryButton, "primaryButton")
            : GillaSticks.Button(XRNode.LeftHand, UnityEngine.XR.CommonUsages.secondaryButton, "secondaryButton"))
        {
            return true;
        }
        Keyboard keyboard = Keyboard.current;
        if (XRSettings.isDeviceActive || keyboard == null) return false;
        return keyboard.mKey.isPressed;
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
    }
}
