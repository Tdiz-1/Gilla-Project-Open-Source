// ORIGINAL PROJECT ATTRIBUTION
// Project made by Tdiz (https://github.com/Tdiz-1). This notice must not be removed.
// Please preserve the original developer credits and attribution.
// This project contains substantial restoration, development,
// optimization, and implementation work by the credited developer.
// Future modifications and contributions should retain existing
// attribution and acknowledge the original work.

// Rebuilt from the decompiled IL2CPP build (Cpp2IL ISIL), not the original source.
// Christmas update: strings of bulbs (materials named Bulb<Colour>, or Bulb<Colour>Halo) that glow and
// breathe softly, each colour on its own phase, and (changeColours) step through the colours in turn; a
// tree's StarGold star shimmers towards white. Only runs while one of its renderers is on screen.
using System.Collections.Generic;
using UnityEngine;

public class GillaTwinkle : MonoBehaviour
{
    public bool changeColours;
    [Tooltip("Seconds each colour holds before the next")]
    public float step = 3f;
    [Range(0.05f, 1f)] public float fade = 0.2f;
    [Range(0f, 0.5f)] public float breathe = 0.14f;

    // The colours bulbs step through, in order.
    private static readonly string[] Order = { "BulbAmber", "BulbRed", "BulbGreen", "BulbYellow", "BulbBlue", "BulbPink" };

    private readonly List<(Material mat, int colour, float phase)> bulbs = new List<(Material mat, int colour, float phase)>();
    private Material star;
    private readonly List<Renderer> shown = new List<Renderer>();

    // The glow of a bulb or star material, by its name (white for any other).
    public static Color Glow(string name)
    {
        switch (name)
        {
            case "BulbPink": return new Color(0.86f, 0.1f, 1f, 1f);
            case "BulbGreen": return new Color(0.02f, 1f, 0.12f, 1f);
            case "BulbWhite": return new Color(0.78f, 0.88f, 1f, 1f);
            case "BulbAmber": return new Color(1f, 0.5f, 0f, 1f);
            case "BulbYellow": return new Color(1f, 0.92f, 0.04f, 1f);
            case "BulbRed": return new Color(1f, 0.02f, 0.02f, 1f);
            case "BulbBlue": return new Color(0.05f, 0.22f, 1f, 1f);
            case "StarGold": return new Color(1f, 0.78f, 0.25f, 1f);
            case "StarSilver": return new Color(0.86f, 0.92f, 1f, 1f);
        }
        return new Color(1f, 1f, 1f, 1f);
    }

    private void Start()
    {
        // One copy per bulb material (shared by this object's renderers), so each string keeps its own glow.
        Dictionary<Material, Material> copies = new Dictionary<Material, Material>();
        Renderer[] rs = GetComponentsInChildren<Renderer>(true);
        for (int r = 0; r < rs.Length; r++)
        {
            Renderer rend = rs[r];
            Material[] mats = rend.sharedMaterials;
            bool changed = false;
            for (int i = 0; i < mats.Length; i++)
            {
                Material m = mats[i];
                if (m == null) continue;
                string name = m.name.Replace(" (Instance)", "");
                string key = name.EndsWith("Halo") ? name.Substring(0, name.Length - 4) : name;
                int colour = System.Array.IndexOf(Order, key);
                if (colour < 0 && name != "StarGold") continue;
                Material copy;
                if (!copies.TryGetValue(m, out copy))
                {
                    copy = new Material(m);
                    copy.name = name;
                    copies[m] = copy;
                    if (colour >= 0) bulbs.Add((copy, colour, colour * 1.7f));
                    else star = copy;
                }
                mats[i] = copy;
                changed = true;
            }
            if (changed)
            {
                rend.sharedMaterials = mats;
                shown.Add(rend);
            }
        }
    }

    private void Update()
    {
        if (!InSight()) return;
        float t = Time.time;
        float slow = t * 1.3f;
        float slower = t * 0.47f;
        foreach (var b in bulbs)
        {
            Color c = Glow(Order[b.colour]);
            if (changeColours)
            {
                float x = t / step;
                int turn = (int)System.Math.Floor(x);
                float hold = 1f - fade;
                float blend = 0f;
                if (hold != 1f) blend = Mathf.Clamp01((x - turn - hold) / (1f - hold));
                int at = turn + b.colour;
                Color from = Glow(Order[at % Order.Length]);
                Color to = Glow(Order[(at + 1) % Order.Length]);
                c = Color.Lerp(from, to, Mathf.SmoothStep(0f, 1f, blend));
            }
            // Two slow waves on the bulb's own phase.
            float wave = 0.5f * Mathf.Sin(slow + b.phase) * Mathf.Sin(slower + b.phase * 2.3f) + 0.5f;
            float k = (1f - breathe) + wave * breathe;
            b.mat.SetColor("_BaseColor", c * k);
        }
        if (star != null)
        {
            Color gold = Glow("StarGold");
            float shimmer = Mathf.Clamp01(Mathf.Sin(t * 2.1f) * 0.15f * Mathf.Sin(t * 0.7f) + 0.15f);
            star.SetColor("_BaseColor", Color.Lerp(gold, Color.white, shimmer));
        }
    }

    // One of the bulbs' renderers is on a camera.
    private bool InSight()
    {
        foreach (Renderer r in shown)
        {
            if (r != null && r.isVisible) return true;
        }
        return false;
    }

    private void OnDestroy()
    {
        foreach (var b in bulbs)
        {
            if (b.mat != null) Destroy(b.mat);
        }
        if (star != null) Destroy(star);
    }
}
