// ORIGINAL PROJECT ATTRIBUTION
// Please preserve the original developer credits and attribution.
// This project contains substantial restoration, development,
// optimization, and implementation work by the credited developer.
// Future modifications and contributions should retain existing
// attribution and acknowledge the original work.

// Christmas update: strings of bulbs (Gilla/Bulb materials named Bulb<Colour>) that twinkle in turn,
// breathe softly, and optionally change colour; a tree's star glows with them.
using System.Collections.Generic;
using UnityEngine;

public class GillaTwinkle : MonoBehaviour
{
    public bool changeColours;
    [Tooltip("Seconds between one colour lighting up and the next")]
    public float step = 2f;
    [Range(0.05f, 1f)] public float fade = 0.2f;
    [Range(0f, 0.5f)] public float breathe = 0.14f;

    private static readonly string[] Order = { "Red", "Amber", "Green", "Blue", "Pink" };
    private static readonly Color[] Glows =
    {
        new Color(1f, 0.02f, 0.02f, 1f), new Color(1f, 0.5f, 0f, 1f), new Color(0.02f, 1f, 0.12f, 1f),
        new Color(0.05f, 0.22f, 1f, 1f), new Color(0.86f, 0.1f, 1f, 1f),
    };
    private static readonly int BaseColor = Shader.PropertyToID("_BaseColor");
    private static readonly int EmissionColor = Shader.PropertyToID("_EmissionColor");

    private readonly List<(Material mat, int colour, float phase)> bulbs = new List<(Material, int, float)>();
    private readonly List<Material> made = new List<Material>();
    private Material star;
    private Color starColour;

    public static Color Glow(string name)
    {
        if (!string.IsNullOrEmpty(name))
        {
            for (int i = 0; i < Order.Length; i++)
            {
                if (name.IndexOf(Order[i], System.StringComparison.OrdinalIgnoreCase) >= 0) return Glows[i];
            }
        }
        return new Color(1f, 0.55f, 0.12f, 1f);
    }

    private static int ColourOf(string name)
    {
        for (int i = 0; i < Order.Length; i++)
        {
            if (name.IndexOf(Order[i], System.StringComparison.OrdinalIgnoreCase) >= 0) return i;
        }
        return -1;
    }

    private void Start()
    {
        // One copy per bulb material per string, so each string keeps its own rhythm and others stay shared.
        var copies = new Dictionary<Material, Material>();
        Renderer[] rs = GetComponentsInChildren<Renderer>(true);
        int n = 0;
        foreach (Renderer r in rs)
        {
            if (r is ParticleSystemRenderer) continue;
            Material[] mats = r.sharedMaterials;
            bool changed = false;
            for (int i = 0; i < mats.Length; i++)
            {
                Material m = mats[i];
                if (m == null) continue;
                string nm = m.name;
                if (nm.IndexOf("Star", System.StringComparison.OrdinalIgnoreCase) >= 0 && m.HasProperty(EmissionColor) || nm.IndexOf("Star", System.StringComparison.OrdinalIgnoreCase) >= 0 && m.HasProperty(BaseColor) && nm.IndexOf("Bulb", System.StringComparison.OrdinalIgnoreCase) < 0)
                {
                    if (star == null)
                    {
                        star = new Material(m) { name = m.name + " (twinkle)" };
                        made.Add(star);
                        starColour = star.HasProperty(EmissionColor) ? star.GetColor(EmissionColor) : star.GetColor(BaseColor);
                    }
                    mats[i] = star; changed = true;
                    continue;
                }
                if (nm.IndexOf("Bulb", System.StringComparison.OrdinalIgnoreCase) < 0 || !m.HasProperty(BaseColor)) continue;
                int c = ColourOf(nm);
                if (c < 0) continue;
                if (!copies.TryGetValue(m, out Material copy))
                {
                    copy = new Material(m) { name = m.name + " (twinkle)" };
                    copies[m] = copy;
                    made.Add(copy);
                    bulbs.Add((copy, c, (n++ * 0.37f + c * 0.21f) % 1f));
                }
                mats[i] = copy; changed = true;
            }
            if (changed) r.sharedMaterials = mats;
        }
        if (bulbs.Count == 0 && star == null) enabled = false;
    }

    private void Update()
    {
        float t = Time.time;
        float s = Mathf.Max(0.1f, step);
        float lit = t / s;                     // which colour's turn
        int turn = Mathf.FloorToInt(lit);
        float into = lit - turn;
        float f = Mathf.Max(0.05f, fade);
        for (int i = 0; i < bulbs.Count; i++)
        {
            var b = bulbs[i];
            int colour = changeColours ? (b.colour + turn) % Order.Length : b.colour;
            Color target = Glows[colour];
            if (changeColours && into < f)
            {
                Color was = Glows[(b.colour + turn + Order.Length - 1) % Order.Length];
                target = Color.Lerp(was, target, into / f);
            }
            // The colour whose turn it is shines brightest; the rest rest a little lower and breathe.
            bool mine = (turn % Order.Length) == b.colour;
            float up = mine ? Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(into / f)) * Mathf.SmoothStep(0f, 1f, Mathf.Clamp01((1f - into) / f)) : 0f;
            float breath = 1f - breathe * (0.5f + 0.5f * Mathf.Sin((t * 0.9f + b.phase) * Mathf.PI * 2f));
            float k = Mathf.Lerp(0.72f, 1f, up) * breath;
            b.mat.SetColor(BaseColor, target * k);
        }
        if (star != null)
        {
            float k = 1f - breathe * 0.5f * (0.5f + 0.5f * Mathf.Sin(t * 1.3f * Mathf.PI));
            if (star.HasProperty(EmissionColor)) star.SetColor(EmissionColor, starColour * k);
            else star.SetColor(BaseColor, starColour * k);
        }
    }

    private void OnDestroy()
    {
        for (int i = 0; i < made.Count; i++)
        {
            if (made[i] != null) Destroy(made[i]);
        }
        made.Clear();
        bulbs.Clear();
    }
}
