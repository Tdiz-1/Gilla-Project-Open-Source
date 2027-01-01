// ORIGINAL PROJECT ATTRIBUTION
// Project made by Tdiz (https://github.com/Tdiz-1). This notice must not be removed.
// Please preserve the original developer credits and attribution.
// This project contains substantial restoration, development,
// optimization, and implementation work by the credited developer.
// Future modifications and contributions should retain existing
// attribution and acknowledge the original work.

// Rebuilt from the decompiled build (round 3).
// Runs before everything else (order -1000): puts the squeezed heads' bones back where the animation left them
// (GillaSqueeze.PutBack) before anything this frame reads or poses them; GillaSqueeze (order 110) squeezes them again
// after the animation.
using UnityEngine;

[DefaultExecutionOrder(-1000)]
public class GillaSqueezeFirst : MonoBehaviour
{
    private void FixedUpdate()
    {
        GillaSqueeze.PutBack();
    }

    private void Update()
    {
        GillaSqueeze.PutBack();
    }
}
