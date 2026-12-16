// ORIGINAL PROJECT ATTRIBUTION
// Please preserve the original developer credits and attribution.
// This project contains substantial restoration, development,
// optimization, and implementation work by the credited developer.
// Future modifications and contributions should retain existing
// attribution and acknowledge the original work.

// Restored for the rebuilt project from the shipped build's metadata (no method bodies survived).
// A little microphone low in the corner of your view while you're heard on push to talk
// (GillaPushToTalk shows and hides it). Head-locked like the HUD (Gilla/Hud, through _BaseMap and
// _Alpha), drawn here pixel by pixel, and kept out of the LIV camera's picture (EyesOnly).
using UnityEngine;
using UnityEngine.Rendering;

public static class GillaMicIcon
{
    private const int Size = 32;
    private static readonly int BaseMap = Shader.PropertyToID("_BaseMap");
    private static readonly int Alpha = Shader.PropertyToID("_Alpha");
    private static Renderer icon;
    private static Camera on;
    private static Texture2D tex;
    private static MaterialPropertyBlock block;
    private static Material own;
    private static float triedAt = -999f;

    public static bool Shown { get { return icon != null && icon.enabled; } }

    public static Renderer Icon { get { return icon; } }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void Forget()
    {
        icon = null;
        on = null;
        tex = null;
        block = null;
        own = null;
        triedAt = -999f;
    }

    public static void Show(bool shown)
    {
        if (!shown)
        {
            if (icon != null) icon.enabled = false;
            return;
        }
        Camera cam = Camera.main;
        if (cam == null) return;
        if (icon == null || on != cam)
        {
            if (Time.unscaledTime - triedAt < 2f) return;
            triedAt = Time.unscaledTime;
            if (!Make(cam)) return;
        }
        icon.GetPropertyBlock(block);
        block.SetTexture(BaseMap, tex);
        block.SetFloat(Alpha, 0.9f);
        icon.SetPropertyBlock(block);
        icon.enabled = true;
    }

    private static bool Make(Camera cam)
    {
        Material material = null;
        GillaHud hud = GillaHud.Instance;
        if (hud != null) material = hud.material;
        if (material == null)
        {
            if (own == null)
            {
                Shader shader = Shader.Find("Gilla/Hud");
                if (shader == null) return false;
                own = new Material(shader);
                own.name = "GillaMicIcon";
            }
            material = own;
        }
        if (icon != null)
        {
            GillaLivCamera.Unpin(icon);
            Object.Destroy(icon.gameObject);
            icon = null;
        }
        GameObject go = GameObject.CreatePrimitive(PrimitiveType.Quad);
        go.name = "GillaMicIcon";
        Collider c = go.GetComponent<Collider>();
        if (c != null) Object.Destroy(c);
        Transform t = go.transform;
        t.SetParent(cam.transform, false);
        Vector3 at = new Vector3(0.3f, -0.26f, 1.05f);
        t.localPosition = at;
        t.localRotation = Quaternion.LookRotation(at, Vector3.up);
        t.localScale = new Vector3(0.055f, 0.055f, 1f);
        Renderer r = go.GetComponent<Renderer>();
        r.sharedMaterial = material;
        r.shadowCastingMode = ShadowCastingMode.Off;
        r.receiveShadows = false;
        r.enabled = false;
        if (tex == null) tex = Draw();
        if (block == null) block = new MaterialPropertyBlock();
        icon = r;
        on = cam;
        GillaLivCamera.EyesOnly(r);
        return true;
    }

    // A microphone: a rounded capsule on a cradle and a stand, white with a dark edge.
    private static Texture2D Draw()
    {
        Color32[] px = new Color32[Size * Size];
        Color32 white = new Color32(250, 250, 250, 255);
        Color32 lime = new Color32(120, 245, 110, 255);
        Color32 edge = new Color32(10, 10, 10, 200);
        // capsule: x 12..19, y 4..19 (y down), rounded ends
        for (int y = 3; y <= 20; y++)
        {
            for (int x = 11; x <= 20; x++)
            {
                float cx = Mathf.Clamp(y, 7.5f, 15.5f);
                float dx = x - 15.5f;
                float dy = y - cx;
                float d = dx * dx + dy * dy;
                if (d <= 16f) Put(x, y, lime, px);
                else if (d <= 24f) Put(x, y, edge, px);
            }
        }
        // cradle: a U around the capsule
        for (int y = 12; y <= 24; y++)
        {
            for (int x = 7; x <= 24; x++)
            {
                float dx = x - 15.5f;
                float dy = Mathf.Max(0f, y - 15.5f);
                float d = Mathf.Sqrt(dx * dx + dy * dy);
                if (d >= 7.2f && d <= 9f && (y >= 15 || Mathf.Abs(dx) >= 7.2f)) Put(x, y, white, px);
            }
        }
        // stand and foot
        for (int y = 25; y <= 27; y++) { Put(15, y, white, px); Put(16, y, white, px); }
        for (int x = 10; x <= 21; x++) { Put(x, 28, white, px); Put(x, 29, white, px); }
        Texture2D t = new Texture2D(Size, Size, TextureFormat.RGBA32, false);
        t.name = "GillaMicIcon";
        t.filterMode = FilterMode.Bilinear;
        t.wrapMode = TextureWrapMode.Clamp;
        t.SetPixels32(px);
        t.Apply(false, true);
        return t;
    }

    // y counts down from the top, as on every Gilla screen.
    private static void Put(int x, int y, Color32 c, Color32[] px)
    {
        if (x < 0 || y < 0 || x >= Size || y >= Size) return;
        px[(Size - 1 - y) * Size + x] = c;
    }
}
