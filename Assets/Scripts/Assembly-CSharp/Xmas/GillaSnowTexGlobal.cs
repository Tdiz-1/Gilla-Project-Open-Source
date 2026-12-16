// ORIGINAL PROJECT ATTRIBUTION
// Please preserve the original developer credits and attribution.
// This project contains substantial restoration, development,
// optimization, and implementation work by the credited developer.
// Future modifications and contributions should retain existing
// attribution and acknowledge the original work.

// Christmas update: the snow and frost laid over the whole map by Gilla/LitSnowTex (its globals live here).
// amount: snow on what faces up; walls: frost on what faces sideways; lighter in the places named.
using UnityEngine;

[ExecuteAlways]
public class GillaSnowTexGlobal : MonoBehaviour
{
    [Range(0f, 1f)] public float amount = 0.45f;
    [Range(0f, 1f)] public float walls = 0.12f;
    public float scale = 8f;
    public Color colour = new Color(0.9f, 0.94f, 1f, 1f);
    public Texture2D mask;
    [Tooltip("Places (GillaPlaces names) where the snow is lighter")]
    public string[] lighterIn = new string[0];
    [Range(0f, 1f)] public float lighterAmount = 0.25f;
    [Range(0f, 1f)] public float lighterWalls = 0.06f;

    private string placeSeen;
    private bool lighter;

    private static readonly int Amount = Shader.PropertyToID("_GillaSnowAmount");
    private static readonly int Walls = Shader.PropertyToID("_GillaSnowWalls");
    private static readonly int Scale = Shader.PropertyToID("_GillaSnowScale");
    private static readonly int Colour = Shader.PropertyToID("_GillaSnowColour");
    private static readonly int Mask = Shader.PropertyToID("_GillaSnowMask");

    private void OnEnable() { placeSeen = null; Apply(); }
    private void OnValidate() { Apply(); }

    private void OnDisable()
    {
        Shader.SetGlobalFloat(Amount, 0f);
        Shader.SetGlobalFloat(Walls, 0f);
    }

    private void Update()
    {
        if (!Application.isPlaying) return;
        string here = GillaPlaces.CurrentName;
        if (here == placeSeen) return;
        placeSeen = here;
        bool now = false;
        if (!string.IsNullOrEmpty(here) && lighterIn != null)
        {
            for (int i = 0; i < lighterIn.Length; i++)
            {
                if (lighterIn[i] == here) { now = true; break; }
            }
        }
        if (now != lighter)
        {
            lighter = now;
            Apply();
        }
    }

    private void Apply()
    {
        Shader.SetGlobalFloat(Amount, lighter ? lighterAmount : amount);
        Shader.SetGlobalFloat(Walls, lighter ? lighterWalls : walls);
        Shader.SetGlobalFloat(Scale, Mathf.Max(0.01f, scale));
        Shader.SetGlobalColor(Colour, colour);
        Shader.SetGlobalTexture(Mask, mask != null ? (Texture)mask : Texture2D.whiteTexture);
    }
}
