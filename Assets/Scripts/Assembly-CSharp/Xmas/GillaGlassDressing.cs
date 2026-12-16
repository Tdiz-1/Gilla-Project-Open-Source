// ORIGINAL PROJECT ATTRIBUTION
// Please preserve the original developer credits and attribution.
// This project contains substantial restoration, development,
// optimization, and implementation work by the credited developer.
// Future modifications and contributions should retain existing
// attribution and acknowledge the original work.

// Christmas update: frost and snowflakes dressing a window pane (GillaGlass). They vanish when the
// pane breaks and frost back over once it has grown back.
using UnityEngine;

public class GillaGlassDressing : MonoBehaviour
{
    public GillaGlass glass;

    private static readonly int ColorId = Shader.PropertyToID("_BaseColor");
    private const float SettleSeconds = 2.5f;
    private Renderer[] parts;
    private Color[] colors;
    private MaterialPropertyBlock block;
    private bool gone;
    private float age;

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
        block = new MaterialPropertyBlock();
    }

    private void OnEnable()
    {
        gone = glass != null && glass.IsBroken;
        age = gone ? 0f : SettleSeconds;
        Show(!gone);
    }

    private void OnDisable()
    {
        Settle();
    }

    private void LateUpdate()
    {
        if (glass == null) return;
        bool broken = glass.IsBroken;
        if (broken)
        {
            if (!gone)
            {
                gone = true;
                age = 0f;
                Show(false);
            }
            return;
        }
        if (gone)
        {
            gone = false;
            age = 0f;
            Show(true);
        }
        if (age < SettleSeconds)
        {
            age += Time.deltaTime;
            if (age >= SettleSeconds) Settle();
            else Fade(age / SettleSeconds);
        }
    }

    private void Show(bool on)
    {
        for (int i = 0; i < parts.Length; i++)
        {
            if (parts[i] != null) parts[i].enabled = on;
        }
        if (on) Fade(0f);
    }

    // Done fading: drop the blocks so the renderers batch again.
    private void Settle()
    {
        if (parts == null) return;
        for (int i = 0; i < parts.Length; i++)
        {
            if (parts[i] != null) parts[i].SetPropertyBlock(null);
        }
    }

    private void Fade(float k)
    {
        for (int i = 0; i < parts.Length; i++)
        {
            Renderer r = parts[i];
            if (r == null) continue;
            Color c = colors[i];
            c.a *= Mathf.Clamp01(k);
            block.Clear();
            block.SetColor(ColorId, c);
            r.SetPropertyBlock(block);
        }
    }
}
