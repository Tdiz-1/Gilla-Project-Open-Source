// ORIGINAL PROJECT ATTRIBUTION
// Project made by Tdiz (https://github.com/Tdiz-1). This notice must not be removed.
// Please preserve the original developer credits and attribution.
// This project contains substantial restoration, development,
// optimization, and implementation work by the credited developer.
// Future modifications and contributions should retain existing
// attribution and acknowledge the original work.

// Rebuilt from the decompiled build (IL2CPP ISIL / ARM64 of GillaMicIcon), not the original source.
// A little crossed-out microphone low in the left of your view (GillaPushToTalk shows and hides it). Head-locked like the HUD (Gilla/Hud, through _BaseMap and _Alpha), drawn here pixel by
// pixel (20x20), and kept out of the LIV camera's picture (EyesOnly). Hidden while the parent screen is up.
using UnityEngine;
using UnityEngine.Rendering;

public static class GillaMicIcon
{
    private static readonly int BaseMap = Shader.PropertyToID("_BaseMap");
    private static readonly int Alpha = Shader.PropertyToID("_Alpha");
    private static Renderer icon;
    private static Camera on;
    private static Texture2D tex;
    private static MaterialPropertyBlock block;

    public static bool Shown { get { return icon != null && icon.enabled; } }

    public static Renderer Icon { get { return icon; } }

    // RECOVERY: unsure — the build's Forget is private and called by nothing, so it's read as a load hook.
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void Forget()
    {
        icon = null;
        on = null;
        tex = null;
        block = null;
    }

    public static void Show(bool shown)
    {
        Camera cam = Camera.main;
        // a new camera: made again on it
        if (icon != null && on != cam)
        {
            Object.Destroy(icon.gameObject);
            icon = null;
        }
        if (!shown)
        {
            if (icon != null && icon.enabled) icon.enabled = false;
            return;
        }
        if (icon == null && !Make(cam)) return;
        if (!icon.enabled) icon.enabled = true;
    }

    private static bool Make(Camera cam)
    {
        if (cam == null) return false;
        Material material = null;
        if (GillaHud.Instance != null) material = GillaHud.Instance.material;
        if (material == null)
        {
            Shader shader = Shader.Find("Gilla/Hud");
            if (shader == null) return false;
            material = new Material(shader);
            material.name = "GillaMicIcon";
        }
        GameObject go = GameObject.CreatePrimitive(PrimitiveType.Quad);
        go.name = "GillaMicIcon";
        Object.Destroy(go.GetComponent<Collider>());
        go.transform.SetParent(cam.transform, false);
        go.transform.localPosition = new Vector3(-0.3f, -0.32f, 1.1f);
        go.transform.localRotation = Quaternion.LookRotation(new Vector3(-0.3f, -0.32f, 1.1f), Vector3.up);
        go.transform.localScale = new Vector3(0.055f, 0.055f, 1f);
        icon = go.GetComponent<Renderer>();
        GillaLivCamera.EyesOnly(icon);
        icon.sharedMaterial = material;
        icon.shadowCastingMode = ShadowCastingMode.Off;
        icon.receiveShadows = false;
        icon.enabled = false;
        on = cam;
        if (tex == null) tex = Draw();
        if (block == null) block = new MaterialPropertyBlock();
        icon.GetPropertyBlock(block);
        block.SetTexture(BaseMap, tex);
        block.SetFloat(Alpha, 1f);
        icon.SetPropertyBlock(block);
        return true;
    }

    // A white microphone (capsule, cradle, stand, foot), struck through in red, with a dark edge.
    private static Texture2D Draw()
    {
        Color32[] px = new Color32[400];
        for (int i = 0; i < px.Length; i++) px[i] = default(Color32);
        Color32 white = new Color32(240, 240, 240, 255);
        Color32 red = new Color32(235, 50, 40, 255);
        // capsule, its corners cut
        for (int y = 2; y <= 10; y++)
        {
            for (int x = 7; x <= 12; x++)
            {
                if ((y | 8) == 10 && (x == 7 || x == 12)) continue;
                Put(x, y, white, px);
            }
        }
        // cradle
        for (int y = 7; y <= 12; y++)
        {
            Put(5, y, white, px);
            Put(14, y, white, px);
        }
        for (int x = 6; x <= 13; x++) Put(x, 13, white, px);
        // stand and foot
        for (int y = 14; y <= 15; y++)
        {
            Put(9, y, white, px);
            Put(10, y, white, px);
        }
        for (int x = 6; x <= 13; x++) Put(x, 16, white, px);
        // the stroke through it
        for (int x = 16, y = 2; x != 0; x--, y++)
        {
            Put(x, y, red, px);
            Put(x + 1, y, red, px);
        }
        // a dark edge round what's drawn
        Color32[] was = (Color32[])px.Clone();
        Color32 edge = new Color32(16, 16, 16, 230);
        for (int row = 0; row < 20; row++)
        {
            for (int col = 0; col < 20; col++)
            {
                if (was[row * 20 + col].a != 0) continue;
                bool near = false;
                for (int dy = -1; dy <= 1 && !near; dy++)
                {
                    for (int dx = -1; dx <= 1 && !near; dx++)
                    {
                        int r = row + dy;
                        int c = col + dx;
                        near = r <= 19 && c <= 19 && r >= 0 && c >= 0 && was[r * 20 + c].a == 255;
                    }
                }
                if (near) px[row * 20 + col] = edge;
            }
        }
        Texture2D t = new Texture2D(20, 20, TextureFormat.RGBA32, false);
        t.filterMode = FilterMode.Point;
        t.wrapMode = TextureWrapMode.Clamp;
        t.name = "GillaMicIcon";
        t.SetPixels32(px);
        t.Apply(false);
        return t;
    }

    // y counts down from the top.
    private static void Put(int x, int y, Color32 c, Color32[] px)
    {
        if (y > 19 || x > 19 || (x | y) < 0) return;
        px[(19 - y) * 20 + x] = c;
    }
}
