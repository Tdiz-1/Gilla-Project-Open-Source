// ORIGINAL PROJECT ATTRIBUTION
// Please preserve the original developer credits and attribution.
// This project contains substantial restoration, development,
// optimization, and implementation work by the credited developer.
// Future modifications and contributions should retain existing
// attribution and acknowledge the original work.

// MonsterOnShow: a monster model on a stand (the shop's and BE THE MONSTER's lobby's). One that's
// coming soon (MonsterChoice.Soon) is shown the way the shop's coming-soon stands show theirs: in
// glowing dots (the nearest coming-soon stand's dots material, GillaSoonDots, made red), or just
// reddened where there are no dots to borrow. A monster you can have is left as it is.
using System.Collections.Generic;
using UnityEngine;

public class MonsterOnShow : MonoBehaviour
{
    private static readonly Color Soon = new Color(1f, 0.16f, 0.1f, 1f);
    private static readonly int BaseColor = Shader.PropertyToID("_BaseColor");
    private static readonly int ColorId = Shader.PropertyToID("_Color");
    private const string DotsShader = "Gilla/DotGlow";
    private static Material soonDots;
    private Material madeDots;

    private string MonsterName
    {
        get
        {
            string n = gameObject.name;
            if (n.StartsWith("Monster "))
            {
                n = n.Substring(8);
            }
            return n;
        }
    }

    private void Awake()
    {
        if (MonsterChoice.ComingSoon(MonsterName))
        {
            Dotted();
        }
    }

    private void Dotted()
    {
        Material dots = NearestDots();
        Renderer[] rs = GetComponentsInChildren<Renderer>(true);
        if (dots == null)
        {
            foreach (Renderer r in rs)
            {
                Redden(r);
            }
            return;
        }
        if (madeDots == null)
        {
            madeDots = new Material(dots);
            madeDots.name = "GillaSoonDots";
            if (madeDots.HasProperty(ColorId))
            {
                Color c = madeDots.GetColor(ColorId);
                float bright = Mathf.Max(1f, Mathf.Max(c.r, Mathf.Max(c.g, c.b)));
                madeDots.SetColor(ColorId, Soon * bright);
            }
        }
        foreach (Renderer r in rs)
        {
            Material[] mats = r.sharedMaterials;
            for (int i = 0; i < mats.Length; i++)
            {
                mats[i] = madeDots;
            }
            r.sharedMaterials = mats;
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        }
    }

    // The coming-soon stands' dots (Stand N/Coming Soon/Dots), the nearest one's.
    private Material NearestDots()
    {
        if (soonDots != null)
        {
            return soonDots;
        }
        Material best = null;
        float bestD = float.MaxValue;
        Renderer[] all = FindObjectsByType<Renderer>(FindObjectsInactive.Exclude, FindObjectsSortMode.None);
        foreach (Renderer r in all)
        {
            if (r == null || r.transform.IsChildOf(transform))
            {
                continue;
            }
            Material m = r.sharedMaterial;
            if (m == null || m.shader == null || m.shader.name != DotsShader)
            {
                continue;
            }
            if (!InSoon(r.transform))
            {
                continue;
            }
            float d = (r.transform.position - transform.position).sqrMagnitude;
            if (d < bestD)
            {
                bestD = d;
                best = m;
            }
        }
        soonDots = best;
        return best;
    }

    private static bool InSoon(Transform t)
    {
        for (int i = 0; t != null && i < 8; i++, t = t.parent)
        {
            if (t.name == "Coming Soon" || t.name == "Dots")
            {
                return true;
            }
        }
        return false;
    }

    private static void Redden(Renderer r)
    {
        if (r == null)
        {
            return;
        }
        MaterialPropertyBlock block = new MaterialPropertyBlock();
        r.GetPropertyBlock(block);
        block.SetColor(BaseColor, Soon);
        block.SetColor(ColorId, Soon);
        r.SetPropertyBlock(block);
    }

    private void OnDestroy()
    {
        if (madeDots != null)
        {
            Destroy(madeDots);
        }
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void Forget()
    {
        soonDots = null;
    }
}
