// ORIGINAL PROJECT ATTRIBUTION
// Please preserve the original developer credits and attribution.
// This project contains substantial restoration, development,
// optimization, and implementation work by the credited developer.
// Future modifications and contributions should retain existing
// attribution and acknowledge the original work.

// Reconstructed from the IL2CPP build (decompiled, not the original source).
using UnityEngine;

public partial class ApeColor : MonoBehaviour
{
    public Renderer body;
    [Tooltip("The other body pieces (dismemberment parts): they share the same coloured material.")]
    public Renderer[] parts;
    public int materialIndex;
    public Texture2D tintTexture;
    public Color furColor = new Color(0.298f, 0.585f, 0.155f, 1f);
    private static Color32[] source;
    private static Texture2D sourceTex;
    private Texture2D tex;
    private Material mat;

    private void Start()
    {
        if (mat == null)
        {
            SetColor(furColor);
        }
    }

    private void MakeMaterial()
    {
        Material[] materials = body.materials;
        mat = materials[materialIndex];
        if (parts != null)
        {
            for (int i = 0; i < parts.Length; i++)
            {
                Renderer part = parts[i];
                if (part == null) continue;
                Material[] shared = part.sharedMaterials;
                if (materialIndex < shared.Length)
                {
                    shared[materialIndex] = mat;
                    part.sharedMaterials = shared;
                }
            }
        }
    }

    public void SetColorCode(int r, int g, int b)
    {
        r = Mathf.Max(Mathf.Min(r, 9), 0);
        g = Mathf.Max(Mathf.Min(g, 9), 0);
        b = Mathf.Max(Mathf.Min(b, 9), 0);
        SetColor(new Color(r / 9f, g / 9f, b / 9f, 1f));
    }

    public bool SetColorHex(string hex)
    {
        Color c;
        if (!hex.StartsWith("#"))
        {
            hex = "#" + hex;
        }
        bool ok = ColorUtility.TryParseHtmlString(hex, out c);
        if (ok)
        {
            SetColor(c);
        }
        return ok;
    }

    public void SetColor(Color c)
    {
        furColor = c;
        if (mat == null)
        {
            MakeMaterial();
        }
        // The fur texture is made in LateUpdate (one rebuild a frame however often it's told), or now
        // when this isn't running (an inactive copy, or before the game starts).
        if (!isActiveAndEnabled || !Application.isPlaying)
        {
            Make(c);
        }
    }

    private void OnDestroy()
    {
        Release();
        tex = null;
        if (mat != null)
        {
            Destroy(mat);
        }
    }
}
