// ORIGINAL PROJECT ATTRIBUTION
// Project made by Tdiz (https://github.com/Tdiz-1). This notice must not be removed.
// Please preserve the original developer credits and attribution.
// This project contains substantial restoration, development,
// optimization, and implementation work by the credited developer.
// Future modifications and contributions should retain existing
// attribution and acknowledge the original work.

// Rebuilt from the decompiled build (round 3).
// A black curtain over the eyes while the game loads in (GillaPerformance calls Down). Down puts a small black sphere,
// drawn inside out and on top of everything ("Gilla/Veil"), on the main camera. It stays fully black until the frames
// have been calm (no frame over 1/30 s, no GillaWarmUp work, no ape colours waiting to be painted) for more than 3
// frames in a row, or 4 s have passed; then it fades out over 0.3 s and goes. WasDown is how long it was down.
using UnityEngine;

public class GillaCurtain : MonoBehaviour
{
    private static GillaCurtain here;

    private static readonly int BaseColor = Shader.PropertyToID("_BaseColor");

    private Material mat;

    private float since = -1f;

    // 1: fully black; fades to 0, then the curtain is gone.
    private float dark = 1f;

    private int calm;

    public static float WasDown { get; private set; }

    public static bool IsDown => here != null;

    public static void Down()
    {
        Camera cam = Camera.main;
        Shader shader = Shader.Find("Gilla/Veil");
        if (cam == null || shader == null)
        {
            return;
        }
        if (here != null)
        {
            Object.Destroy(here.gameObject);
        }
        GameObject go = GameObject.CreatePrimitive(PrimitiveType.Sphere);
        go.name = "GillaCurtain";
        Object.DestroyImmediate(go.GetComponent<Collider>());
        go.transform.SetParent(cam.transform, false);
        go.transform.localScale = Vector3.one * 0.3f;
        go.layer = cam.gameObject.layer;
        here = go.AddComponent<GillaCurtain>();
        Material m = new Material(shader);
        here.mat = m;
        m.SetFloat("_Surface", 1f);
        m.SetFloat("_Cull", 0f);
        m.SetFloat("_ZTest", 8f);
        m.SetInt("_SrcBlend", 5);
        m.SetInt("_DstBlend", 10);
        m.SetInt("_ZWrite", 0);
        m.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
        m.renderQueue = 5000;
        m.SetColor(BaseColor, new Color(0f, 0f, 0f, 1f));
        Renderer r = go.GetComponent<Renderer>();
        r.sharedMaterial = m;
        r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        r.receiveShadows = false;
        WasDown = 0f;
    }

    private void LateUpdate()
    {
        float now = Time.realtimeSinceStartup;
        if (since < 0f)
        {
            since = now;
            return;
        }
        if (dark >= 1f)
        {
            // Still fully down: wait for calm frames (or 4 s).
            bool busy = Time.unscaledDeltaTime > 1f / 30f || GillaWarmUp.Working || ApeColor.AnyToPaint;
            if (busy)
            {
                calm = 0;
            }
            else
            {
                calm++;
            }
            if (busy || calm <= 3)
            {
                if (now - since < 4f)
                {
                    return;
                }
            }
            WasDown = now - since;
        }
        dark += Mathf.Min(Time.unscaledDeltaTime, 1f / 30f) / -0.3f;
        if (dark <= 0f)
        {
            Object.Destroy(gameObject);
            return;
        }
        mat.SetColor(BaseColor, new Color(0f, 0f, 0f, dark));
    }

    private void OnDestroy()
    {
        if (here == this)
        {
            here = null;
        }
        if (mat != null)
        {
            Object.Destroy(mat);
        }
    }
}
