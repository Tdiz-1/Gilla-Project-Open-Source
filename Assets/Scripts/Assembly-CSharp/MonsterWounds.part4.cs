// ORIGINAL PROJECT ATTRIBUTION
// Project made by Tdiz (https://github.com/Tdiz-1). This notice must not be removed.
// Please preserve the original developer credits and attribution.
// This project contains substantial restoration, development,
// optimization, and implementation work by the credited developer.
// Future modifications and contributions should retain existing
// attribution and acknowledge the original work.

// Rebuilt from the decompiled IL2CPP build (Cpp2IL ISIL), not the original source.
using UnityEngine;

public partial class MonsterWounds : MonoBehaviour
{
    // Died's later step (the build's <Died>b__106_0): a burst of blood out of its middle, and a low wet crunch.
    private void DiedLater()
    {
        if (this == null)
        {
            return;
        }
        Dismemberment tearing = Tearing();
        Vector3 at = brain != null ? brain.Middle : transform.position;
        if (tearing != null)
        {
            Blood.Burst(at, Vector3.up + transform.forward * 0.3f, tearing.bloodMaterial, 0.9f);
        }
        GillaGoreAssets assets = Resources.Load<GillaGoreAssets>("GillaGore");
        if (assets != null)
        {
            Sfx.Play(assets.punchSounds, at, 1f, 0.6f, 0.75f);
        }
    }
}
