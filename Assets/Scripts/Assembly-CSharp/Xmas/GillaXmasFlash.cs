// ORIGINAL PROJECT ATTRIBUTION
// Please preserve the original developer credits and attribution.
// This project contains substantial restoration, development,
// optimization, and implementation work by the credited developer.
// Future modifications and contributions should retain existing
// attribution and acknowledge the original work.

// Christmas update: a screen (and optionally a lamp) flashing through Christmas colours.
// solid: the screen shows the colour itself; otherwise it tints the picture already there.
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
    public Color[] colours = new Color[0];

    private static readonly int BaseColor = Shader.PropertyToID("_BaseColor");
    private static readonly int ColorId = Shader.PropertyToID("_Color");
    private static readonly int EmissionColor = Shader.PropertyToID("_EmissionColor");
    private static readonly int BaseMap = Shader.PropertyToID("_BaseMap");
    private Material copy;
    private Material original;
    private Color baseWas = Color.white;
    private Color lampWas;

    private void Start()
    {
        if (screen == null || colours == null || colours.Length == 0) { enabled = false; return; }
        Material[] mats = screen.sharedMaterials;
        if (materialIndex < 0 || materialIndex >= mats.Length || mats[materialIndex] == null) { enabled = false; return; }
        original = mats[materialIndex];
        copy = new Material(original) { name = original.name + " (xmas flash)" };
        if (copy.HasProperty(BaseColor)) baseWas = copy.GetColor(BaseColor);
        else if (copy.HasProperty(ColorId)) baseWas = copy.GetColor(ColorId);
        if (solid && copy.HasProperty(BaseMap)) copy.SetTexture(BaseMap, Texture2D.whiteTexture);
        if (copy.HasProperty(EmissionColor)) copy.EnableKeyword("_EMISSION");
        mats[materialIndex] = copy;
        screen.sharedMaterials = mats;
        if (lamp != null) lampWas = lamp.color;
    }

    private void Update()
    {
        float s = Mathf.Max(0.1f, step);
        float x = (Time.time + offset) / s;
        int i = Mathf.FloorToInt(x);
        float into = x - i;
        int n = colours.Length;
        Color now = colours[((i % n) + n) % n];
        Color was = colours[(((i - 1) % n) + n) % n];
        Color c = Color.Lerp(was, now, Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(into / Mathf.Max(0.02f, fade))));
        Color shown = solid ? c : new Color(baseWas.r * c.r, baseWas.g * c.g, baseWas.b * c.b, baseWas.a);
        if (copy.HasProperty(BaseColor)) copy.SetColor(BaseColor, shown);
        else if (copy.HasProperty(ColorId)) copy.SetColor(ColorId, shown);
        if (copy.HasProperty(EmissionColor)) copy.SetColor(EmissionColor, c * (solid ? 0.8f : 0.35f));
        if (lamp != null) lamp.color = c;
    }

    private void OnDestroy()
    {
        if (screen != null && original != null)
        {
            Material[] mats = screen.sharedMaterials;
            if (materialIndex >= 0 && materialIndex < mats.Length && mats[materialIndex] == copy)
            {
                mats[materialIndex] = original;
                screen.sharedMaterials = mats;
            }
        }
        if (lamp != null) lamp.color = lampWas;
        if (copy != null) Destroy(copy);
    }
}
