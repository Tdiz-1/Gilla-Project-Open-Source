// ORIGINAL PROJECT ATTRIBUTION
// Project made by Tdiz (https://github.com/Tdiz-1). This notice must not be removed.
// Please preserve the original developer credits and attribution.
// This project contains substantial restoration, development,
// optimization, and implementation work by the credited developer.
// Future modifications and contributions should retain existing
// attribution and acknowledge the original work.

// Rebuilt from the decompiled IL2CPP build (Cpp2IL ISIL), not the original source.
// Christmas update: a screen (and optionally a lamp) flashing through Christmas colours. Each colour holds
// for `step` seconds and blends into the next over the last `fade` of it. solid: the screen's picture is
// taken off (_BaseMap cleared) so it shows the colour alone; otherwise the colour tints the picture.
using UnityEngine;

public class GillaXmasFlash : MonoBehaviour
{
    public Renderer screen;
    public int materialIndex;
    public Light lamp;
    public float step = 2f;
    [Range(0.02f, 1f)] public float fade = 0.12f;
    public float offset;
    public bool solid;
    public Color[] colours = new Color[4]
    {
        new Color(1.6f, 0.12f, 0.28f, 1f),
        new Color(0.12f, 0.68f, 0.45f, 1f),
        new Color(1f, 0.78f, 0.25f, 1f),
        new Color(0.95f, 0.95f, 1f, 1f)
    };

    private Material copy;

    private void Start()
    {
        if (screen == null) return;
        Material[] mats = screen.sharedMaterials;
        if (materialIndex < 0 || materialIndex >= mats.Length || mats[materialIndex] == null) return;
        copy = new Material(mats[materialIndex]);
        if (solid && copy.HasProperty("_BaseMap")) copy.SetTexture("_BaseMap", null);
        mats[materialIndex] = copy;
        screen.sharedMaterials = mats;
    }

    private void Update()
    {
        if (colours == null || colours.Length == 0) return;
        float t = (Time.time + offset) / Mathf.Max(step, 0.1f);
        int i = (int)System.Math.Floor(t);
        float hold = 1f - fade;
        float blend = 0f;
        if (hold != 1f) blend = Mathf.Clamp01((t - i - hold) / (1f - hold));
        int n = colours.Length;
        Color from = colours[i % n];
        Color to = colours[(i + 1) % n];
        Color c = Color.Lerp(from, to, Mathf.SmoothStep(0f, 1f, blend));
        if (copy != null)
        {
            copy.SetColor("_BaseColor", c);
            if (copy.HasProperty("_EmissionColor")) copy.SetColor("_EmissionColor", c);
        }
        if (lamp != null) lamp.color = new Color(Mathf.Clamp01(c.r), Mathf.Clamp01(c.g), Mathf.Clamp01(c.b), 1f);
    }

    private void OnDestroy()
    {
        if (copy != null) Destroy(copy);
    }
}
