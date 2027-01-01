// ORIGINAL PROJECT ATTRIBUTION
// Project made by Tdiz (https://github.com/Tdiz-1). This notice must not be removed.
// Please preserve the original developer credits and attribution.
// This project contains substantial restoration, development,
// optimization, and implementation work by the credited developer.
// Future modifications and contributions should retain existing
// attribution and acknowledge the original work.

// Rebuilt from the decompiled build (round 3).
// Fades the other players out of view (GillaServerPanel drives it once a frame: Step, and Release when it's put away).
// Each remote ape the "gone" test picks fades in over 0.45 s and back over 0.35 s. Its renderers that can dissolve
// (plain mesh / skinned renderers, no text, every material opaque: below queue 2450) wear a fade copy of their
// materials ("<name> (fade)": the fade material with the own texture and colour) with "_PanelFade" set to the amount;
// the rest are just switched off once the amount passes 0.4 (all of them at 1). Its renderers are looked up again
// every half second. Back at 0 everything is put back as it was.
using System;
using System.Collections.Generic;
using UnityEngine;

public static class GillaFadeOthers
{
    private sealed class Part
    {
        public Renderer r;

        public Material[] own;

        public Material[] worn;

        public bool hid;

        public bool dissolves;
    }

    private sealed class Faded
    {
        public float amount;

        public float nextLook;

        public readonly List<Part> parts = new List<Part>();
    }

    private static readonly int FadeId = Shader.PropertyToID("_PanelFade");

    private static readonly int BaseMapId = Shader.PropertyToID("_BaseMap");

    private static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");

    private static readonly int MainTexId = Shader.PropertyToID("_MainTex");

    private static readonly int ColorId = Shader.PropertyToID("_Color");

    private static readonly Dictionary<NetworkApe, Faded> faded = new Dictionary<NetworkApe, Faded>();

    private static readonly Dictionary<Material, Material> fades = new Dictionary<Material, Material>();

    private static readonly List<Renderer> found = new List<Renderer>();

    private static readonly List<NetworkApe> over = new List<NetworkApe>();

    private static MaterialPropertyBlock block;

    // Seconds to fade fully out (index 0: going) and back in (index 1: coming back).
    private static readonly float[] FadeTimes = { 0.45f, 0.35f };

    // Past this a renderer that can't dissolve is switched off.
    private const float HideFrom = 0.4f;

    // Fade copies kept about while nothing's faded, before they're all let go.
    private const int MostFades = 512;

    public static bool Any => faded.Count > 0;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void Forget()
    {
        faded.Clear();
        fades.Clear();
    }

    // One frame: who's to be faded ("gone"; nobody without a fade material), and the fade moved on by dt.
    public static void Step(Material fade, Func<NetworkApe, bool> gone, float dt)
    {
        foreach (NetworkApe ape in NetworkApe.All)
        {
            if (ape == null || ape.IsLocal)
            {
                continue;
            }
            bool going = fade != null && gone(ape);
            if (!faded.TryGetValue(ape, out Faded f))
            {
                if (!going)
                {
                    continue;
                }
                f = new Faded();
                faded[ape] = f;
            }
            float to = going ? 1f : 0f;
            float step = dt / FadeTimes[going ? 0 : 1];
            f.amount = Mathf.Abs(to - f.amount) > step ? f.amount + (to - f.amount < 0f ? -step : step) : to;
        }

        over.Clear();
        foreach (KeyValuePair<NetworkApe, Faded> pair in faded)
        {
            NetworkApe ape = pair.Key;
            Faded f = pair.Value;
            if (ape == null || !NetworkApe.All.Contains(ape))
            {
                foreach (Part p in f.parts)
                {
                    Restore(p);
                }
                over.Add(ape);
                continue;
            }
            if (Time.unscaledTime >= f.nextLook)
            {
                Look(ape, f);
                f.nextLook = Time.unscaledTime + 0.5f;
            }
            foreach (Part p in f.parts)
            {
                Apply(p, f.amount, fade);
            }
            if (f.amount <= 0f)
            {
                foreach (Part p in f.parts)
                {
                    Restore(p);
                }
                over.Add(ape);
            }
        }
        foreach (NetworkApe ape in over)
        {
            faded.Remove(ape);
        }
        if (faded.Count == 0 && fades.Count > MostFades)
        {
            ClearFades();
        }
    }

    // Everyone put back as they were.
    public static void Release()
    {
        foreach (Faded f in faded.Values)
        {
            foreach (Part p in f.parts)
            {
                Restore(p);
            }
        }
        faded.Clear();
    }

    // The ape's renderers again: the gone ones dropped, new ones added.
    private static void Look(NetworkApe ape, Faded f)
    {
        f.parts.RemoveAll(p => p.r == null);
        ape.GetComponentsInChildren(true, found);
        foreach (Renderer r in found)
        {
            if (r == null)
            {
                continue;
            }
            if (f.parts.Exists(p => p.r == r))
            {
                continue;
            }
            f.parts.Add(new Part
            {
                r = r,
                dissolves = Dissolves(r)
            });
        }
    }

    // Whether a renderer can wear the fade: a mesh or skinned renderer, no text, every material opaque.
    private static bool Dissolves(Renderer r)
    {
        if ((object)r == null)
        {
            return false;
        }
        if (!(r is MeshRenderer) && !(r is SkinnedMeshRenderer))
        {
            return false;
        }
        if (r.GetComponent<TextMesh>() != null)
        {
            return false;
        }
        Material[] mats = r.sharedMaterials;
        for (int i = 0; i < mats.Length; i++)
        {
            if (mats[i] == null || mats[i].renderQueue >= 2450)
            {
                return false;
            }
        }
        return true;
    }

    private static void Apply(Part p, float amount, Material fade)
    {
        Renderer r = p.r;
        if (r == null)
        {
            return;
        }
        if (amount >= 1f || (amount >= HideFrom && !p.dissolves))
        {
            TakeOff(p);
            if (!r.forceRenderingOff)
            {
                r.forceRenderingOff = true;
                p.hid = true;
            }
            return;
        }
        if (p.hid)
        {
            r.forceRenderingOff = false;
            p.hid = false;
        }
        if (amount <= 0f || !p.dissolves || fade == null)
        {
            TakeOff(p);
            return;
        }
        PutOn(p, fade);
        if (block == null)
        {
            block = new MaterialPropertyBlock();
        }
        r.GetPropertyBlock(block);
        block.SetFloat(FadeId, amount);
        r.SetPropertyBlock(block);
    }

    private static void Restore(Part p)
    {
        TakeOff(p);
        if (p.hid && p.r != null)
        {
            p.r.forceRenderingOff = false;
        }
        p.hid = false;
    }

    // The renderer into its fade copies (unless it's wearing them already).
    private static void PutOn(Part p, Material fade)
    {
        Material[] now = p.r.sharedMaterials;
        if (p.worn != null && Same(now, p.worn))
        {
            return;
        }
        p.own = now;
        p.worn = new Material[now.Length];
        for (int i = 0; i < now.Length; i++)
        {
            p.worn[i] = FadeOf(now[i], fade);
        }
        p.r.sharedMaterials = p.worn;
    }

    // Its own materials back, if it's still wearing the fade ones.
    private static void TakeOff(Part p)
    {
        if (p.worn == null)
        {
            return;
        }
        if (p.r != null && Same(p.r.sharedMaterials, p.worn))
        {
            p.r.sharedMaterials = p.own;
        }
        p.worn = null;
        p.own = null;
    }

    private static bool Same(Material[] a, Material[] b)
    {
        if (a.Length != b.Length)
        {
            return false;
        }
        for (int i = 0; i < a.Length; i++)
        {
            if (a[i] != b[i])
            {
                return false;
            }
        }
        return true;
    }

    // A material's fade copy (made once): the fade material with its texture (scale, offset) and colour.
    private static Material FadeOf(Material own, Material fade)
    {
        if (own == null)
        {
            return fade;
        }
        if (fades.TryGetValue(own, out Material made) && made != null)
        {
            return made;
        }
        made = new Material(fade);
        made.name = own.name + " (fade)";
        made.hideFlags = HideFlags.DontSave;
        int tex = own.HasProperty(BaseMapId) ? BaseMapId : (own.HasProperty(MainTexId) ? MainTexId : -1);
        if (tex != -1 && own.GetTexture(tex) != null)
        {
            made.SetTexture(BaseMapId, own.GetTexture(tex));
            made.SetTextureScale(BaseMapId, own.GetTextureScale(tex));
            made.SetTextureOffset(BaseMapId, own.GetTextureOffset(tex));
        }
        Color colour;
        if (own.HasProperty(BaseColorId))
        {
            colour = own.GetColor(BaseColorId);
        }
        else if (own.HasProperty(ColorId))
        {
            colour = own.GetColor(ColorId);
        }
        else
        {
            colour = new Color(1f, 1f, 1f, 1f);
        }
        made.SetColor(BaseColorId, colour);
        fades[own] = made;
        return made;
    }

    private static void ClearFades()
    {
        foreach (Material m in fades.Values)
        {
            if (m != null)
            {
                UnityEngine.Object.Destroy(m);
            }
        }
        fades.Clear();
    }
}
