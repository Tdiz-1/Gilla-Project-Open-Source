// ORIGINAL PROJECT ATTRIBUTION
// Project made by Tdiz (https://github.com/Tdiz-1). This notice must not be removed.
// Please preserve the original developer credits and attribution.
// This project contains substantial restoration, development,
// optimization, and implementation work by the credited developer.
// Future modifications and contributions should retain existing
// attribution and acknowledge the original work.

// Rebuilt from the decompiled build (round 3).
// Christmas update: frost and snowflakes dressing a window pane (GillaGlass). The pane learns about them
// (Dress/Undress) so it can print the flat ones onto its shards; those vanish at once when it breaks,
// the rest fade out, and all fade back in once the pane has grown back.
using UnityEngine;

public class GillaGlassDressing : MonoBehaviour
{
    public GillaGlass glass;

    private static readonly int ColorId = Shader.PropertyToID("_BaseColor");
    private Renderer[] parts;
    private Color[] colors;
    private MaterialPropertyBlock block;
    private bool gone;
    private float age = -1f;

    public Renderer[] Parts => parts;

    private void Awake()
    {
        parts = GetComponentsInChildren<Renderer>(true);
        colors = new Color[parts.Length];
        for (int i = 0; i < parts.Length; i++)
        {
            Material m = parts[i] != null ? parts[i].sharedMaterial : null;
            colors[i] = m != null && m.HasProperty(ColorId) ? m.GetColor(ColorId) : Color.white;
        }
    }

    private void OnEnable()
    {
        if (glass != null)
        {
            glass.Dress(this);
        }
    }

    private void OnDisable()
    {
        if (glass != null)
        {
            glass.Undress(this);
        }
    }

    private void LateUpdate()
    {
        if (glass == null) return;
        bool broken = glass.IsBroken;
        if (gone != broken)
        {
            gone = broken;
            age = 0f;
            if (broken)
            {
                // The ones printed onto the shards go at once (the shards carry them now).
                for (int i = 0; i < parts.Length; i++)
                {
                    Renderer r = parts[i];
                    if (r != null && glass.Printed(r))
                    {
                        r.enabled = false;
                    }
                }
            }
            else
            {
                Show(true);
            }
        }
        if (age < 0f) return;
        age += Time.deltaTime;
        float k = gone ? 1f - age / 0.3f : age / 0.4f;
        if (k <= 0f)
        {
            Show(false);
            Settle();
        }
        else if (k >= 1f)
        {
            Settle();
        }
        else
        {
            Fade(k);
        }
    }

    private void Show(bool on)
    {
        for (int i = 0; i < parts.Length; i++)
        {
            if (parts[i] != null)
            {
                parts[i].enabled = on;
            }
        }
    }

    private void Settle()
    {
        age = -1f;
        for (int i = 0; i < parts.Length; i++)
        {
            if (parts[i] != null)
            {
                parts[i].SetPropertyBlock(null);
            }
        }
    }

    private void Fade(float k)
    {
        if (block == null)
        {
            block = new MaterialPropertyBlock();
        }
        for (int i = 0; i < parts.Length; i++)
        {
            Renderer r = parts[i];
            if (r == null) continue;
            Color c = colors[i];
            c.a *= k;
            block.Clear();
            block.SetColor(ColorId, c);
            r.SetPropertyBlock(block);
        }
    }
}
