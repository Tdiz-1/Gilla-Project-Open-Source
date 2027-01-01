// ORIGINAL PROJECT ATTRIBUTION
// Project made by Tdiz (https://github.com/Tdiz-1). This notice must not be removed.
// Please preserve the original developer credits and attribution.
// This project contains substantial restoration, development,
// optimization, and implementation work by the credited developer.
// Future modifications and contributions should retain existing
// attribution and acknowledge the original work.

// Christmas update: checks Main's occlusion culling where players are. For each place (GillaPlaces: only that place
// switched on, as in the game) it stands a camera at floor points inside it, looks four ways, and draws every object in
// its own colour twice: occlusion off (what's really in view) and on. An object in view that the occlusion data hides
// is wrongly culled (it would pop out or leave a hole). See-through things (glass, water, cutouts) are left out of the
// picture so whatever's behind them counts as in view. Muted; nothing is saved: Main is reopened afterwards.
// GillaOcclusionBake bakes Main's occlusion and runs this check on the result.
// Menu: Gilla/Xmas/Check Occlusion Culling (Main). Batch: -executeMethod GillaOcclusionVerify.Run
using System;
using System.Collections.Generic;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering.Universal;
using UnityEngine.SceneManagement;

public static class GillaOcclusionVerify
{
    private const int Size = 256;
    // Logs every view's counts in this place (name part; empty: none), to tell a camera spot that sees almost nothing
    // from objects hidden everywhere.
    internal static string LogViewsIn = "";
    // The last check's wrongly culled count per place.
    internal static readonly Dictionary<string, int> LastByPlace = new Dictionary<string, int>();
    // Only checks places whose name contains one of these ('|' between; empty: every place).
    internal static string OnlyPlace = "";
    private const int PointsPerPlace = 64;   // dense enough to catch what a player sees vanish
    private const int MinPixels = 6;
    private static readonly float[] Yaws = { 0f, 90f, 180f, 270f };

    private struct Miss
    {
        public string name;
        public int pixels;
        public Vector3 at;
        public float yaw;
    }

    [MenuItem("Gilla/Xmas/Check Occlusion Culling (Main)")]
    public static void Run()
    {
        EditorUtility.audioMasterMute = true;
        if (!Application.isBatchMode && !EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
        EditorSceneManager.OpenScene(MainPath, OpenSceneMode.Single);
        try
        {
            Check();
        }
        finally
        {
            EditorSceneManager.OpenScene(MainPath, OpenSceneMode.Single);   // drop the id colours unsaved
        }
    }

    private const string MainPath = "Assets/Scenes/Main.unity";

    // The number of wrongly culled objects over every place (-1: no places). Changes the open scene (id colours).
    internal static int Check()
    {
        GillaPlaces places = UnityEngine.Object.FindAnyObjectByType<GillaPlaces>(FindObjectsInactive.Include);
        if (places == null || places.places == null || places.places.Length == 0)
        {
            Debug.LogError("[OccCheck] FAIL no GillaPlaces in Main");
            return -1;
        }

        // every mesh in its own colour; see-through ones and particles/lines out of the picture
        Shader unlit = Shader.Find("Universal Render Pipeline/Unlit");
        Material idMat = new Material(unlit);
        // counts the meshes each render draws (see GillaOcclusionCount.shader), drawn again over each mesh's last part
        Shader countShader = Shader.Find("Hidden/GillaOcclusionCount");
        countMat = countShader != null && countShader.isSupported ? new Material(countShader) { renderQueue = 3000 } : null;
        Debug.Log("[OccCheck] mesh counter " + (countMat != null ? "on" : "off (" + (countShader == null ? "no shader" : "shader not supported") + ")"));
        bool wasAsync = ShaderUtil.allowAsyncCompilation;
        ShaderUtil.allowAsyncCompilation = false;   // a shader still compiling draws as a stand-in that counts nothing
        List<Renderer> ids = new List<Renderer> { null };
        MaterialPropertyBlock mpb = new MaterialPropertyBlock();
        int seeThrough = 0;
        foreach (Renderer r in UnityEngine.Object.FindObjectsByType<Renderer>(FindObjectsInactive.Include, FindObjectsSortMode.None))
        {
            if (!(r is MeshRenderer) && !(r is SkinnedMeshRenderer))
            {
                r.enabled = false;
                continue;
            }
            if (!r.enabled) continue;
            if (SeeThrough(r))
            {
                r.enabled = false;
                seeThrough++;
                continue;
            }
            int id = ids.Count;
            ids.Add(r);
            int parts = Mathf.Max(1, r.sharedMaterials.Length);
            Material[] mats = new Material[parts + (countMat != null ? 1 : 0)];
            for (int i = 0; i < parts; i++) mats[i] = idMat;
            if (countMat != null) mats[parts] = countMat;
            r.sharedMaterials = mats;
            mpb.Clear();
            mpb.SetColor("_BaseColor", Encode(id));
            mpb.SetFloat("_Id", id);
            r.SetPropertyBlock(mpb);
        }
        RenderSettings.fog = false;

        GameObject camGo = new GameObject("GillaOcclusionVerify Camera");
        Camera cam = camGo.AddComponent<Camera>();
        UniversalAdditionalCameraData data = camGo.AddComponent<UniversalAdditionalCameraData>();
        data.renderPostProcessing = false;
        data.antialiasing = AntialiasingMode.None;
        data.renderShadows = false;
        cam.fieldOfView = 100f;
        cam.aspect = 1f;
        cam.nearClipPlane = 0.05f;
        cam.farClipPlane = 2000f;
        cam.clearFlags = CameraClearFlags.SolidColor;
        cam.backgroundColor = Color.black;
        cam.allowHDR = false;
        cam.allowMSAA = false;
        RenderTexture rt = new RenderTexture(Size, Size, 24, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB);
        rt.antiAliasing = 1;
        rt.Create();
        cam.targetTexture = rt;
        Texture2D tex = new Texture2D(Size, Size, TextureFormat.RGBA32, false, false);
        Shader.SetGlobalFloat(CountOn, 0f);

        Debug.Log("[OccCheck] " + (ids.Count - 1) + " meshes drawn in id colours, " + seeThrough + " see-through left out");
        int totalViews = 0;
        int totalMissing = 0;
        LastByPlace.Clear();
        int unknown = 0;
        for (int p = 0; p < places.places.Length; p++)
        {
            GillaPlaces.Place place = places.places[p];
            if (OnlyPlace.Length > 0 && System.Array.FindIndex(OnlyPlace.Split('|'), s => place.name.Contains(s)) < 0) continue;
            Show(places, p);
            Physics.SyncTransforms();
            List<Vector3> points = Points(place.area, PointsPerPlace, 1234 + p);
            Dictionary<Renderer, Miss> misses = new Dictionary<Renderer, Miss>();
            int views = 0;
            int seenOff = 0;
            long drawnOff = 0, drawnOn = 0;
            foreach (Vector3 at in points)
            {
                foreach (float yaw in Yaws)
                {
                    cam.transform.SetPositionAndRotation(at, Quaternion.Euler(0f, yaw, 0f));
                    cam.useOcclusionCulling = false;
                    Dictionary<int, int> off = Shot(cam, rt, tex, ids.Count, ref unknown);
                    drawnOff += Drawn(cam, rt, tex);
                    cam.useOcclusionCulling = true;
                    Dictionary<int, int> on = Shot(cam, rt, tex, ids.Count, ref unknown);
                    drawnOn += Drawn(cam, rt, tex);
                    views++;
                    seenOff += off.Count;
                    if (LogViewsIn.Length > 0 && place.name.Contains(LogViewsIn))
                    {
                        int big = 0, gone = 0;
                        foreach (KeyValuePair<int, int> kv in off)
                        {
                            if (kv.Value < MinPixels) continue;
                            big++;
                            if (!on.ContainsKey(kv.Key)) gone++;
                        }
                        Debug.Log("[OccCheck] VIEW " + place.name + " " + at.ToString("F1") + " yaw " + yaw + ": " + big + " in view, " + on.Count + " drawn with occlusion, " + gone + " hidden");
                    }
                    foreach (KeyValuePair<int, int> kv in off)
                    {
                        if (kv.Value < MinPixels || on.ContainsKey(kv.Key)) continue;
                        Renderer r = ids[kv.Key];
                        Miss old;
                        if (misses.TryGetValue(r, out old) && old.pixels >= kv.Value) continue;
                        misses[r] = new Miss { name = PathOf(r.transform), pixels = kv.Value, at = at, yaw = yaw };
                    }
                }
            }
            totalViews += views;
            totalMissing += misses.Count;
            LastByPlace[place.name] = misses.Count;
            StringBuilder b = new StringBuilder();
            b.Append("[OccCheck] place " + place.name + ": " + points.Count + " points, " + views + " views, " + (views > 0 ? seenOff / views : 0) + " objects in view on average, " + misses.Count + " wrongly culled" + (drawnOff > 0 && drawnOn < drawnOff ? "; meshes drawn " + (drawnOff / views) + " a view with occlusion off, " + (drawnOn / views) + " on (" + (100 - 100 * drawnOn / drawnOff) + "% fewer)" : "; meshes drawn n/a (" + drawnOff + "/" + drawnOn + ")"));
            List<Miss> list = new List<Miss>(misses.Values);
            list.Sort((x, y) => y.pixels.CompareTo(x.pixels));
            for (int i = 0; i < list.Count && i < 12; i++)
            {
                b.Append("\n    " + list[i].name + " (" + list[i].pixels + " px, from " + list[i].at.ToString("F1") + " looking " + list[i].yaw + ")");
            }
            Debug.Log(b.ToString());
        }
        Debug.Log("[OccCheck] DONE " + totalViews + " views, " + totalMissing + " wrongly culled objects" + (unknown > 0 ? " (" + unknown + " unreadable pixels)" : ""));
        RenderTexture.active = null;
        cam.targetTexture = null;
        ShaderUtil.allowAsyncCompilation = wasAsync;
        return totalMissing;
    }

    // Only that place on (and the one out with it), as GillaPlaces does in the game.
    internal static void Show(GillaPlaces places, int p)
    {
        int with = places.places[p].with;
        for (int pass = 0; pass < 2; pass++)
        {
            for (int i = 0; i < places.places.Length; i++)
            {
                bool value = i == p || i == with;
                if ((pass != 1) != value) continue;
                foreach (GameObject go in places.places[i].roots)
                {
                    if (go != null && go.activeSelf != value) go.SetActive(value);
                }
            }
        }
    }

    // Standing points (eye height over a floor, room to stand) inside the place, spread out, from a fixed seed.
    internal static List<Vector3> Points(Bounds area, int count, int seed)
    {
        System.Random rnd = new System.Random(seed);
        List<Vector3> found = new List<Vector3>();
        for (int tries = 0; tries < count * 60 && found.Count < count; tries++)
        {
            float x = Mathf.Lerp(area.min.x, area.max.x, (float)rnd.NextDouble());
            float z = Mathf.Lerp(area.min.z, area.max.z, (float)rnd.NextDouble());
            RaycastHit[] hits = Physics.RaycastAll(new Vector3(x, area.max.y + 2f, z), Vector3.down, area.size.y + 4f, ~0, QueryTriggerInteraction.Ignore);
            List<Vector3> stands = new List<Vector3>();
            foreach (RaycastHit h in hits)
            {
                if (h.normal.y < 0.7f) continue;
                Vector3 eye = h.point + Vector3.up * 1.3f;
                if (!area.Contains(eye)) continue;
                if (Physics.CheckSphere(eye, 0.3f, ~0, QueryTriggerInteraction.Ignore)) continue;
                if (Physics.Raycast(h.point + Vector3.up * 0.05f, Vector3.up, 1.2f, ~0, QueryTriggerInteraction.Ignore)) continue;
                bool near = false;
                foreach (Vector3 f in found) if ((f - eye).sqrMagnitude < 9f) { near = true; break; }
                if (!near) stands.Add(eye);
            }
            if (stands.Count > 0) found.Add(stands[rnd.Next(stands.Count)]);
        }
        return found;
    }

    private static Material countMat;
    internal static bool CountMeshes = true;   // count the meshes drawn (a second render a view)
    private static readonly int CountOn = Shader.PropertyToID("_GillaOccCountOn");

    // How many meshes the camera draws from here (gets past the culling), seen or hidden behind others: each puts a
    // pure white pixel in its own slot (an id colour is never pure white). 0 without the counter.
    private static int Drawn(Camera cam, RenderTexture rt, Texture2D tex)
    {
        if (countMat == null || !CountMeshes) return 0;
        Shader.SetGlobalFloat(CountOn, 1f);
        cam.Render();
        Shader.SetGlobalFloat(CountOn, 0f);
        RenderTexture.active = rt;
        tex.ReadPixels(new Rect(0, 0, Size, Size), 0, 0, false);
        tex.Apply(false);
        Color32[] px = tex.GetPixels32();
        int n = 0;
        for (int i = 0; i < px.Length; i++)
        {
            if (px[i].r == 255 && px[i].g == 255 && px[i].b == 255) n++;
        }
        return n;
    }

    private static Dictionary<int, int> Shot(Camera cam, RenderTexture rt, Texture2D tex, int idCount, ref int unknown)
    {
        cam.Render();
        RenderTexture.active = rt;
        tex.ReadPixels(new Rect(0, 0, Size, Size), 0, 0, false);
        tex.Apply(false);
        Color32[] px = tex.GetPixels32();
        Dictionary<int, int> seen = new Dictionary<int, int>();
        for (int i = 0; i < px.Length; i++)
        {
            Color32 c = px[i];
            if (c.r < 2 && c.g < 2 && c.b < 2) continue;   // background
            int id = (c.r / 4) | ((c.g / 4) << 6) | ((c.b / 4) << 12);
            if (id <= 0 || id >= idCount) { unknown++; continue; }
            int n;
            seen.TryGetValue(id, out n);
            seen[id] = n + 1;
        }
        return seen;
    }

    // 6 bits a channel, each in the middle of its step (k * 4 + 2) so a rounding either way still reads back.
    private static Color Encode(int id)
    {
        int r = id & 63;
        int g = (id >> 6) & 63;
        int b = (id >> 12) & 63;
        return new Color32((byte)(r * 4 + 2), (byte)(g * 4 + 2), (byte)(b * 4 + 2), 255);
    }

    // Whether you can see through it (glass, water, fences, leaves, anything blended or alpha-cut).
    private static bool SeeThrough(Renderer r)
    {
        foreach (Material m in r.sharedMaterials)
        {
            if (m == null) continue;
            if (m.renderQueue >= 2450) return true;
            if (m.IsKeywordEnabled("_ALPHATEST_ON") || m.IsKeywordEnabled("_SURFACE_TYPE_TRANSPARENT") || m.IsKeywordEnabled("_ALPHABLEND_ON") || m.IsKeywordEnabled("_ALPHAPREMULTIPLY_ON")) return true;
            if (m.HasProperty("_AlphaClip") && m.GetFloat("_AlphaClip") > 0.5f) return true;
            if (m.HasProperty("_Surface") && m.GetFloat("_Surface") > 0.5f) return true;
            string s = (m.shader != null ? m.shader.name : "").ToLowerInvariant() + " " + m.name.ToLowerInvariant();
            if (s.Contains("transparent") || s.Contains("cutout") || s.Contains("glass") || s.Contains("water") || s.Contains("fade")
                || s.Contains("leaf") || s.Contains("leaves") || s.Contains("foliage") || s.Contains("grass") || s.Contains("fence")
                || s.Contains("particle") || s.Contains("additive") || s.Contains("hologram") || s.Contains("liquid")) return true;
        }
        return false;
    }

    private static string PathOf(Transform t)
    {
        string s = t.name;
        for (int i = 0; i < 4 && t.parent != null; i++)
        {
            t = t.parent;
            s = t.name + "/" + s;
        }
        return s;
    }
}
