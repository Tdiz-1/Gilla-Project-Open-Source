// ORIGINAL PROJECT ATTRIBUTION
// Project made by Tdiz (https://github.com/Tdiz-1). This notice must not be removed.
// Please preserve the original developer credits and attribution.
// This project contains substantial restoration, development,
// optimization, and implementation work by the credited developer.
// Future modifications and contributions should retain existing
// attribution and acknowledge the original work.

// One plain particle material (URP Particles/Unlit, alpha blended, tinted by the particle's colour) for
// anything made at runtime that has no material of its own: trails, gore chunks and drops, snow puffs.
// It lives in Resources so it ships in every build: a material made with Shader.Find can be stripped
// (and draws pink) on Quest.
using UnityEngine;

public static class GillaParticleMaterial
{
    private static Material shared;

    public static Material Get()
    {
        if (shared != null) return shared;
        shared = Resources.Load<Material>("GillaParticleUnlit");
        if (shared == null)
        {
            Shader sh = Shader.Find("Universal Render Pipeline/Particles/Unlit");
            if (sh == null) sh = Shader.Find("Universal Render Pipeline/Unlit");
            if (sh != null) shared = new Material(sh) { name = "GillaParticleUnlit (made)" };
        }
        return shared;
    }

    // m if it's a material that will draw, else the plain one.
    public static Material Or(Material m)
    {
        return m != null && m.shader != null && m.shader.isSupported ? m : Get();
    }
}
