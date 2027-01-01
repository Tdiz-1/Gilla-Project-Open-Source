// ORIGINAL PROJECT ATTRIBUTION
// Project made by Tdiz (https://github.com/Tdiz-1). This notice must not be removed.
// Please preserve the original developer credits and attribution.
// This project contains substantial restoration, development,
// optimization, and implementation work by the credited developer.
// Future modifications and contributions should retain existing
// attribution and acknowledge the original work.

// Pink guard (Christmas fix): a renderer drawing with a destroyed or missing material shows Unity's error pink.
// Players saw pink when dying. A dying run-through in the editor showed none: every gore material is there and
// draws, so what's left is a material destroyed while a piece or body still uses it (a body cleared, a respawn's
// wounds wiped), which only happens with the bodies and other players of a real game. So around every death
// (KillCam.Dying) and every respawn (KillCam.Died) the renderers are looked over a few times; a slot like that
// gets flesh (a particle system: GillaParticleMaterial's), and it's logged "[PinkGuard] ..." with what it was on,
// so logcat names it. Costs a look over the renderers six times a death, while the screen's fading.
using System;
using System.Collections;
using UnityEngine;

public class GillaPinkGuard : MonoBehaviour
{
    private static readonly float[] AfterDying = { 0.4f, 1.6f, 3.5f };
    private static readonly float[] AfterBack = { 0.1f, 1.2f, 3f };
    private static GillaPinkGuard guard;
    private int told;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void Make()
    {
        if (guard != null) return;
        var go = new GameObject("GillaPinkGuard");
        DontDestroyOnLoad(go);
        guard = go.AddComponent<GillaPinkGuard>();
    }

    private void OnEnable()
    {
        KillCam.Dying += OnDying;
        KillCam.Died += OnBack;
    }

    private void OnDisable()
    {
        KillCam.Dying -= OnDying;
        KillCam.Died -= OnBack;
    }

    private void OnDying()
    {
        StartCoroutine(Looks(AfterDying, "dying"));
    }

    private void OnBack()
    {
        StartCoroutine(Looks(AfterBack, "back"));
    }

    private IEnumerator Looks(float[] at, string when)
    {
        float was = 0f;
        foreach (float t in at)
        {
            yield return new WaitForSeconds(t - was);
            was = t;
            Look(when + " +" + t.ToString("0.0") + "s");
        }
    }

    // Every renderer: a slot with no material, or a destroyed one, gets one that draws (a shader that can't draw
    // is only told).
    public void Look(string when)
    {
        Renderer[] all = FindObjectsByType<Renderer>(FindObjectsSortMode.None);
        for (int r = 0; r < all.Length; r++)
        {
            Renderer rend = all[r];
            if (rend == null || !rend.enabled) continue;
            Material[] mats = rend.sharedMaterials;
            bool particles = rend is ParticleSystemRenderer;
            bool changed = false;
            for (int i = 0; i < mats.Length; i++)
            {
                if (particles && i > 0) break;   // a particle system's second slot is its trail's: empty with none
                Material m = mats[i];
                bool empty = ReferenceEquals(m, null);
                bool gone = !empty && m == null;
                bool cant = !empty && !gone && (m.shader == null || !m.shader.isSupported);
                if (!empty && !gone && !cant) continue;
                if (cant)
                {
                    // only told: it isn't swapped (it may be something that's meant to be hidden this way)
                    if (told < 40)
                    {
                        told++;
                        Debug.LogWarning("[PinkGuard] " + When(when) + " " + Path(rend.transform) + " (" + rend.GetType().Name + " slot " + i
                            + "): its shader can't draw (" + (m.shader != null ? m.shader.name : "none") + "), left as it is");
                    }
                    continue;
                }
                Material use = particles || rend is TrailRenderer || rend is LineRenderer ? GillaParticleMaterial.Or(null) : Dismemberment.Flesh;
                if (use == null) use = GillaParticleMaterial.Or(null);
                if (use == null) continue;
                mats[i] = use;
                changed = true;
                if (told < 40)
                {
                    told++;
                    Debug.LogWarning("[PinkGuard] " + When(when) + " " + Path(rend.transform) + " (" + rend.GetType().Name + " slot " + i + "): "
                        + (empty ? "no material" : "its material was destroyed")
                        + " -> " + use.name);
                }
            }
            if (changed)
            {
                rend.sharedMaterials = mats;
            }
        }
    }

    private static string When(string when)
    {
        return "[" + when + "]";
    }

    private static string Path(Transform t)
    {
        string p = t.name;
        Transform u = t.parent;
        for (int depth = 0; u != null && depth < 6; depth++, u = u.parent) p = u.name + "/" + p;
        return p;
    }
}
