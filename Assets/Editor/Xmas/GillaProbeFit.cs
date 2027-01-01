// ORIGINAL PROJECT ATTRIBUTION
// Project made by Tdiz (https://github.com/Tdiz-1). This notice must not be removed.
// Please preserve the original developer credits and attribution.
// This project contains substantial restoration, development,
// optimization, and implementation work by the credited developer.
// Future modifications and contributions should retain existing
// attribution and acknowledge the original work.

// Christmas update: light probes that match what's around them, WITHOUT BAKING. Nothing is baked here (no lightmapper,
// no Bakery, no occlusion): the probes' values are calculated from the lightmaps that are already there.
// With Main's game lighting on (the update's lightmaps, as GillaUpdateLighting puts them on in Play and on the headset),
// it looks around from each probe (64 directions) at the lightmapped surfaces within a few metres and reads the light
// on them, decoded by Unity's own Baked Lit shader exactly as the game shows it. A probe should light an ape the way
// those surfaces are lit: the floor under it says how much light comes from above, a wall says how much comes from
// its side, and so on. Each probe's colour (its spherical harmonics) is first fitted to that at its own spot, staying
// close to the update's own value in directions where there's nothing to read; probes stuck inside walls (the update's
// black ones) are read from the nearest open spot beside them instead. Then all probes are fitted together so that what
// an ape actually gets - the blend of the probes around it - matches the surfaces around it at thousands of standing
// spots in every place (a sparse least-squares solve). Probe positions don't move.
// Then it checks: at standing points in every place (not the probes' own spots) it compares what the probes give an
// ape with the surfaces around it, before and after. The scene is never saved.
// Batch: -executeMethod GillaProbeFit.Run [-gillaProbeOut <file.bin>] (writes the fitted values, 27 floats a probe, in
//        SphericalHarmonicsL2 order r0..r8 g0..g8 b0..b8; they went into
//        Assets/Xmas/UpdateLighting/Resources/GillaUpdateLighting/LightProbes.asset's m_BakedCoefficients, nothing else
//        in it changed; the update's own values are in _Backup_PreXmas/Fixes6 at the same path)
//        -executeMethod GillaProbeFit.Check  (only measures the probes in use now)
using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.SceneManagement;

public static class GillaProbeFit
{
    private const string MainPath = "Assets/Scenes/Main.unity";
    private const int Rays = 64;
    private const float MaxDist = 6f;
    private const float Falloff = 1.5f;      // a surface 1.5 m away counts half as much as one right there
    private const float PriorL1 = 2f;        // how strongly a probe stays at the update's value (full view ~ 30)
    private const float PriorL2 = 4f;
    private const float Dark = 0.02f;
    private const int PointsPerPlace = 120;          // checking spots (their own seed: never used by the fit)
    private const int TrainPerPlace = 2500;          // spots the global fit matches
    private static readonly float[] Heights = { 0.5f, 1.2f, 1.8f };
    private static readonly float[] TrainHeights = { 0.3f, 0.9f, 1.5f, 2.1f };
    private static readonly float[] ValHeights = { 0.4f, 1.0f, 1.6f };

    private static Vector3[] dirs;
    private static Texture2D[] light;   // decoded, per lightmap slot (RGBAHalf, readable)
    private static Texture2D[] dirMap;  // raw direction maps, per slot
    private static bool directional;
    private static Dictionary<Collider, Renderer> lit;
    private static SphericalHarmonicsL2[] localFit;   // each probe fitted alone, for the report

    private struct Sample
    {
        public Vector3 n;
        public Color v;
        public float w;
    }

    [MenuItem("Gilla/Xmas/Lighting/Light Probes: Check Against Surroundings")]
    public static void Check()
    {
        Go(false);
    }

    public static void Run()
    {
        Go(true);
    }

    private static void Go(bool fit)
    {
        EditorUtility.audioMasterMute = true;
        if (!Application.isBatchMode && !EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
        bool backfaces = Physics.queriesHitBackfaces;
        bool fog = RenderSettings.fog;
        try
        {
            Work(fit);
        }
        catch (Exception e)
        {
            Debug.LogError("[ProbeFit] FAIL " + e);
        }
        finally
        {
            Physics.queriesHitBackfaces = backfaces;
            RenderSettings.fog = fog;
            light = null;
            dirMap = null;
            lit = null;
            localFit = null;
            if (!Application.isBatchMode) EditorSceneManager.OpenScene(MainPath, OpenSceneMode.Single);   // drop every change unsaved
        }
    }

    private static void Work(bool fit)
    {
        Scene scene = EditorSceneManager.OpenScene(MainPath, OpenSceneMode.Single);
        GillaPlaces places = UnityEngine.Object.FindAnyObjectByType<GillaPlaces>(FindObjectsInactive.Include);
        if (places == null) throw new Exception("no GillaPlaces in Main");
        foreach (GillaPlaces.Place p in places.places)
        {
            foreach (GameObject go in p.roots) if (go != null && !go.activeSelf) go.SetActive(true);
        }
        GillaUpdateLighting.Session session = GillaUpdateLighting.Session.Begin(scene, true);
        if (session == null || session.probes == null) throw new Exception("couldn't load the update's lighting / probes");
        session.Apply();
        LightProbes probes = session.probes;
        LightmapSettings.lightProbes = probes;
        directional = LightmapSettings.lightmapsMode == LightmapsMode.CombinedDirectional;
        SphericalHarmonicsL2[] before = probes.bakedProbes;
        Vector3[] pos = probes.positions;
        Debug.Log("[ProbeFit] " + session.Describe());
        Debug.Log("[ProbeFit] " + pos.Length + " probes, " + LightmapSettings.lightmaps.Length + " lightmaps, directional " + directional
            + "; probe 0 at " + pos[0].ToString("F2") + " r0 " + before[0][0, 0].ToString("F6") + " g0 " + before[0][1, 0].ToString("F6"));
        RenderSettings.fog = false;

        dirs = Directions(Rays);
        Decode();
        ShaderCheck(pos);
        Colliders(scene);
        Physics.queriesHitBackfaces = false;

        SphericalHarmonicsL2[] after = null;
        if (fit)
        {
            localFit = Fit(pos, before);
            after = Global(places, probes, pos, localFit);
            string outPath = Arg("-gillaProbeOut");
            if (outPath != null)
            {
                using (BinaryWriter w = new BinaryWriter(File.Create(outPath)))
                {
                    w.Write(after.Length);
                    for (int i = 0; i < after.Length; i++)
                        for (int c = 0; c < 3; c++)
                            for (int k = 0; k < 9; k++)
                                w.Write(after[i][c, k]);
                }
                Debug.Log("[ProbeFit] wrote " + after.Length + " probes to " + outPath);
            }
        }
        Measure(places, probes, before, after);
        Debug.Log("[ProbeFit] DONE");
    }

    // ---- lightmaps, decoded the way the game decodes them --------------------------------------------------------

    private static void Decode()
    {
        LightmapData[] maps = LightmapSettings.lightmaps;
        light = new Texture2D[maps.Length];
        dirMap = new Texture2D[maps.Length];
        LightmapsMode mode = LightmapSettings.lightmapsMode;
        int layer = 31;
        Vector3 at = new Vector3(0f, 20000f, 0f);
        GameObject camGo = new GameObject("GillaProbeFit Decode Camera");
        GameObject quad = new GameObject("GillaProbeFit Decode Quad");
        quad.layer = layer;
        Material mat = new Material(Shader.Find("Universal Render Pipeline/Baked Lit"));
        mat.SetColor("_BaseColor", Color.white);
        if (mat.HasProperty("_Cull")) mat.SetFloat("_Cull", 0f);
        MeshFilter mf = quad.AddComponent<MeshFilter>();
        MeshRenderer mr = quad.AddComponent<MeshRenderer>();
        mr.sharedMaterial = mat;
        mr.shadowCastingMode = ShadowCastingMode.Off;
        mr.receiveShadows = false;
        mr.lightProbeUsage = LightProbeUsage.Off;
        mr.reflectionProbeUsage = ReflectionProbeUsage.Off;
        Camera cam = camGo.AddComponent<Camera>();
        UniversalAdditionalCameraData data = camGo.AddComponent<UniversalAdditionalCameraData>();
        data.renderPostProcessing = false;
        data.antialiasing = AntialiasingMode.None;
        data.renderShadows = false;
        cam.orthographic = true;
        cam.orthographicSize = 0.5f;
        cam.nearClipPlane = 0.5f;
        cam.farClipPlane = 1.5f;
        cam.cullingMask = 1 << layer;
        cam.clearFlags = CameraClearFlags.SolidColor;
        cam.backgroundColor = Color.black;
        cam.allowHDR = true;
        cam.allowMSAA = false;
        LightmapSettings.lightmapsMode = LightmapsMode.NonDirectional;   // the colour alone; the direction is applied per surface
        long bytes = 0;
        try
        {
            for (int k = 0; k < maps.Length; k++)
            {
                Texture2D col = maps[k] != null ? maps[k].lightmapColor : null;
                if (col == null) continue;
                int w = col.width;
                int h = col.height;
                float aspect = (float)w / h;
                Mesh m = new Mesh();
                m.vertices = new[] { at, at + new Vector3(aspect, 0f, 0f), at + new Vector3(0f, 1f, 0f), at + new Vector3(aspect, 1f, 0f) };
                Vector2[] uv = { new Vector2(0f, 0f), new Vector2(1f, 0f), new Vector2(0f, 1f), new Vector2(1f, 1f) };
                m.uv = uv;
                m.uv2 = uv;
                m.normals = new[] { Vector3.back, Vector3.back, Vector3.back, Vector3.back };
                m.triangles = new[] { 0, 2, 1, 2, 3, 1 };
                m.RecalculateBounds();
                mf.sharedMesh = m;
                mr.lightmapIndex = k;
                mr.lightmapScaleOffset = new Vector4(1f, 1f, 0f, 0f);
                camGo.transform.SetPositionAndRotation(at + new Vector3(aspect * 0.5f, 0.5f, -1f), Quaternion.identity);
                cam.aspect = aspect;
                RenderTexture rt = new RenderTexture(w, h, 16, RenderTextureFormat.ARGBHalf, RenderTextureReadWrite.Linear);
                rt.antiAliasing = 1;
                rt.Create();
                cam.targetTexture = rt;
                cam.Render();
                RenderTexture.active = rt;
                Texture2D t = new Texture2D(w, h, TextureFormat.RGBAHalf, false, true);
                t.ReadPixels(new Rect(0, 0, w, h), 0, 0, false);
                t.Apply(false);
                t.wrapMode = TextureWrapMode.Clamp;
                t.filterMode = FilterMode.Bilinear;
                light[k] = t;
                bytes += (long)w * h * 8;
                RenderTexture.active = null;
                cam.targetTexture = null;
                rt.Release();
                UnityEngine.Object.DestroyImmediate(rt);
                UnityEngine.Object.DestroyImmediate(m);

                Texture2D dir = maps[k].lightmapDir;
                if (dir != null)
                {
                    RenderTexture drt = new RenderTexture(dir.width, dir.height, 0, RenderTextureFormat.ARGB32, RenderTextureReadWrite.Linear);
                    drt.Create();
                    Graphics.Blit(dir, drt);
                    RenderTexture.active = drt;
                    Texture2D d = new Texture2D(dir.width, dir.height, TextureFormat.RGBA32, false, true);
                    d.ReadPixels(new Rect(0, 0, dir.width, dir.height), 0, 0, false);
                    d.Apply(false);
                    d.wrapMode = TextureWrapMode.Clamp;
                    d.filterMode = FilterMode.Bilinear;
                    dirMap[k] = d;
                    RenderTexture.active = null;
                    drt.Release();
                    UnityEngine.Object.DestroyImmediate(drt);
                }
            }
        }
        finally
        {
            LightmapSettings.lightmapsMode = mode;
            UnityEngine.Object.DestroyImmediate(camGo);
            UnityEngine.Object.DestroyImmediate(quad);
        }
        int n = 0;
        float sum = 0f;
        for (int k = 0; k < light.Length; k++)
        {
            if (light[k] == null) continue;
            n++;
            Color c = light[k].GetPixelBilinear(0.5f, 0.5f);
            sum += Lum(c);
        }
        Debug.Log("[ProbeFit] decoded " + n + " lightmaps (" + (bytes >> 20) + " MB); brightness in their middles averages " + (n > 0 ? sum / n : 0f).ToString("F3"));
    }

    // Whether this code reads probes the way the shader does: a white Baked Lit ball lit by the probes, seen from the
    // side, against the probes' value for the side facing the camera.
    private static void ShaderCheck(Vector3[] pos)
    {
        int layer = 31;
        GameObject camGo = new GameObject("GillaProbeFit Check Camera");
        GameObject ball = GameObject.CreatePrimitive(PrimitiveType.Sphere);
        UnityEngine.Object.DestroyImmediate(ball.GetComponent<Collider>());
        ball.layer = layer;
        Material mat = new Material(Shader.Find("Universal Render Pipeline/Baked Lit"));
        mat.SetColor("_BaseColor", Color.white);
        MeshRenderer mr = ball.GetComponent<MeshRenderer>();
        mr.sharedMaterial = mat;
        mr.lightProbeUsage = LightProbeUsage.BlendProbes;
        mr.reflectionProbeUsage = ReflectionProbeUsage.Off;
        ball.transform.localScale = Vector3.one * 0.3f;
        Camera cam = camGo.AddComponent<Camera>();
        UniversalAdditionalCameraData data = camGo.AddComponent<UniversalAdditionalCameraData>();
        data.renderPostProcessing = false;
        data.antialiasing = AntialiasingMode.None;
        cam.cullingMask = 1 << layer;
        cam.clearFlags = CameraClearFlags.SolidColor;
        cam.backgroundColor = Color.black;
        cam.fieldOfView = 10f;
        cam.nearClipPlane = 0.05f;
        cam.farClipPlane = 10f;
        cam.allowHDR = true;
        RenderTexture rt = new RenderTexture(32, 32, 16, RenderTextureFormat.ARGBHalf, RenderTextureReadWrite.Linear);
        rt.Create();
        cam.targetTexture = rt;
        Texture2D t = new Texture2D(32, 32, TextureFormat.RGBAHalf, false, true);
        StringBuilder b = new StringBuilder("[ProbeFit] shader check (ball's colour / this code's):");
        System.Random rnd = new System.Random(7);
        int done = 0;
        for (int tries = 0; tries < 200 && done < 6; tries++)
        {
            Vector3 p = pos[rnd.Next(pos.Length)];
            SphericalHarmonicsL2 sh;
            LightProbes.GetInterpolatedProbe(p, null, out sh);
            Vector3 look = Quaternion.Euler(0f, 60f * done, 0f) * Vector3.forward;
            Color want = Eval(sh, -look);
            if (Lum(want) < 0.05f) continue;
            ball.transform.position = p;
            camGo.transform.SetPositionAndRotation(p - look * 3f, Quaternion.LookRotation(look));
            cam.Render();
            RenderTexture.active = rt;
            t.ReadPixels(new Rect(0, 0, 32, 32), 0, 0, false);
            t.Apply(false);
            RenderTexture.active = null;
            Color got = t.GetPixel(16, 16);
            b.Append(" " + (Lum(got) / Lum(want)).ToString("F2"));
            done++;
        }
        Debug.Log(b.ToString());
        cam.targetTexture = null;
        rt.Release();
        UnityEngine.Object.DestroyImmediate(rt);
        UnityEngine.Object.DestroyImmediate(camGo);
        UnityEngine.Object.DestroyImmediate(ball);
    }

    // ---- geometry: a mesh collider on everything drawn, the game's own colliders off -----------------------------

    private static void Colliders(Scene scene)
    {
        foreach (Collider c in UnityEngine.Object.FindObjectsByType<Collider>(FindObjectsInactive.Include, FindObjectsSortMode.None)) c.enabled = false;
        lit = new Dictionary<Collider, Renderer>();
        int all = 0;
        int noUv = 0;
        foreach (MeshRenderer r in UnityEngine.Object.FindObjectsByType<MeshRenderer>(FindObjectsInactive.Exclude, FindObjectsSortMode.None))
        {
            if (!r.enabled || r.gameObject.layer == 31) continue;
            MeshFilter f = r.GetComponent<MeshFilter>();
            Mesh mesh = f != null ? f.sharedMesh : null;
            if (mesh == null || mesh.vertexCount < 3) continue;
            MeshCollider mc = r.gameObject.AddComponent<MeshCollider>();
            mc.sharedMesh = mesh;
            mc.convex = false;
            all++;
            int li = r.lightmapIndex;
            if (li >= 0 && li < light.Length && light[li] != null)
            {
                lit[mc] = r;
                if (!mesh.HasVertexAttribute(VertexAttribute.TexCoord1) && !mesh.HasVertexAttribute(VertexAttribute.TexCoord0)) noUv++;
            }
        }
        Physics.SyncTransforms();
        Debug.Log("[ProbeFit] " + all + " meshes as colliders, " + lit.Count + " of them lightmapped" + (noUv > 0 ? " (" + noUv + " without UVs)" : ""));
    }

    // What the surfaces around a point say. inside: share of the rays whose first hit is the back of a surface (then
    // nearestBack / backDir: the closest such, to step out of it). A ray that meets the back of something stops there.
    private static readonly float[] frontDist = new float[256];
    private static readonly Sample[] frontSample = new Sample[256];
    private static readonly bool[] frontOk = new bool[256];

    private static List<Sample> Gather(Vector3 p, out float inside, out float nearestBack, out Vector3 backDir)
    {
        RaycastHit hit;
        Physics.queriesHitBackfaces = false;
        for (int i = 0; i < dirs.Length; i++)
        {
            frontDist[i] = float.MaxValue;
            frontOk[i] = false;
            if (!Physics.Raycast(p, dirs[i], out hit, MaxDist, ~0, QueryTriggerInteraction.Ignore)) continue;
            frontDist[i] = hit.distance;
            Renderer r;
            Color v;
            if (!lit.TryGetValue(hit.collider, out r) || !Read(r, hit, out v)) continue;
            float w = 1f / (1f + (hit.distance / Falloff) * (hit.distance / Falloff));
            frontSample[i] = new Sample { n = hit.normal, v = v, w = w };
            frontOk[i] = true;
        }
        Physics.queriesHitBackfaces = true;
        int hits = 0;
        int backs = 0;
        nearestBack = float.MaxValue;
        backDir = Vector3.zero;
        List<Sample> list = new List<Sample>();
        for (int i = 0; i < dirs.Length; i++)
        {
            bool any = Physics.Raycast(p, dirs[i], out hit, MaxDist, ~0, QueryTriggerInteraction.Ignore);
            if (!any && frontDist[i] == float.MaxValue) continue;
            hits++;
            if (any && hit.distance < frontDist[i] - 0.001f)
            {
                backs++;
                if (hit.distance < nearestBack)
                {
                    nearestBack = hit.distance;
                    backDir = dirs[i];
                }
                continue;
            }
            if (frontOk[i]) list.Add(frontSample[i]);
        }
        Physics.queriesHitBackfaces = false;
        inside = hits > 0 ? (float)backs / hits : 0f;
        return list;
    }

    private static bool Read(Renderer r, RaycastHit hit, out Color v)
    {
        v = Color.black;
        int k = r.lightmapIndex;
        if (k < 0 || k >= light.Length || light[k] == null) return false;
        Vector2 uv = hit.lightmapCoord;
        if (float.IsNaN(uv.x) || float.IsNaN(uv.y)) return false;
        Color c = light[k].GetPixelBilinear(uv.x, uv.y);
        if (directional && dirMap[k] != null)
        {
            Color d = dirMap[k].GetPixelBilinear(uv.x, uv.y);
            Vector3 n = hit.normal;
            float half = n.x * (d.r - 0.5f) + n.y * (d.g - 0.5f) + n.z * (d.b - 0.5f) + 0.5f;
            c *= half / Mathf.Max(1e-4f, d.a);
        }
        if (float.IsNaN(c.r) || float.IsInfinity(c.r) || c.r < 0f || c.g < 0f || c.b < 0f) return false;
        v = c;
        return true;
    }

    // ---- the fit -------------------------------------------------------------------------------------------------

    private static SphericalHarmonicsL2[] Fit(Vector3[] pos, SphericalHarmonicsL2[] before)
    {
        SphericalHarmonicsL2[] after = new SphericalHarmonicsL2[pos.Length];
        int insideN = 0, moved = 0, noData = 0, changed = 0, blackBefore = 0, blackAfter = 0;
        double sumBefore = 0, sumAfter = 0;
        float t0 = Time.realtimeSinceStartup;
        for (int i = 0; i < pos.Length; i++)
        {
            float inside, nearestBack;
            Vector3 backDir;
            Vector3 p = pos[i];
            List<Sample> s = Gather(p, out inside, out nearestBack, out backDir);
            bool weak = false;
            if (inside >= 0.4f)
            {
                insideN++;
                // read it from the open side of the nearest surface it's behind
                if (nearestBack < MaxDist)
                {
                    Vector3 q = p + backDir * (nearestBack + 0.2f);
                    float inside2, nb2;
                    Vector3 bd2;
                    List<Sample> s2 = Gather(q, out inside2, out nb2, out bd2);
                    if (inside2 < 0.4f && s2.Count > 0)
                    {
                        s = s2;
                        moved++;
                        weak = true;
                    }
                }
            }
            SphericalHarmonicsL2 prior = before[i];
            float priorLum = Lum(Eval(prior, Vector3.up)) + Lum(Eval(prior, Vector3.down));
            if (priorLum < Dark) blackBefore++;
            if (s.Count == 0)
            {
                after[i] = prior;
                noData++;
            }
            else
            {
                if (weak || priorLum < Dark)
                {
                    // the update's value is from inside the wall: start from the plain average around instead
                    Color mean = Color.black;
                    float ws = 0f;
                    foreach (Sample x in s) { mean += x.v * x.w; ws += x.w; }
                    mean /= Mathf.Max(1e-6f, ws);
                    prior = new SphericalHarmonicsL2();
                    for (int c = 0; c < 3; c++) prior[c, 0] = mean[c];
                }
                after[i] = Solve(s, prior, weak || priorLum < Dark ? 0.25f : 1f);
            }
            float a = Lum(Eval(after[i], Vector3.up)) + Lum(Eval(after[i], Vector3.down));
            float bl = Lum(Eval(before[i], Vector3.up)) + Lum(Eval(before[i], Vector3.down));
            if (a < Dark) blackAfter++;
            if (Mathf.Abs(a - bl) > 0.25f * Mathf.Max(bl, Dark)) changed++;
            sumBefore += bl;
            sumAfter += a;
            if (i % 2000 == 0) Debug.Log("[ProbeFit] fitting " + i + "/" + pos.Length + " (" + (Time.realtimeSinceStartup - t0).ToString("0") + " s)");
        }
        Debug.Log("[ProbeFit] fitted " + pos.Length + " probes: " + insideN + " inside walls/objects (" + moved + " read from the open side next to them), "
            + noData + " with nothing around to read (kept), " + changed + " changed by more than 25%; black before " + blackBefore + ", after " + blackAfter
            + "; average brightness " + (sumBefore / pos.Length).ToString("F3") + " -> " + (sumAfter / pos.Length).ToString("F3"));
        return after;
    }

    // ---- the global fit: what apes get (Unity's blend of up to 4 probes) should match their surroundings ----------

    private sealed class Spot
    {
        public double[] M = new double[81];    // sum of w b b^T over the surfaces around
        public double[] g = new double[27];    // sum of w b v (per colour)
        public int[] j;                        // the probes Unity blends here
        public double[] w;                     // and how much of each
    }

    private static SphericalHarmonicsL2[] Global(GillaPlaces places, LightProbes probes, Vector3[] pos, SphericalHarmonicsL2[] local)
    {
        float t0 = Time.realtimeSinceStartup;
        List<Vector3> pts = new List<Vector3>();
        for (int pi = 0; pi < places.places.Length; pi++) pts.AddRange(Points(places.places[pi].area, TrainPerPlace, 5000 + pi, TrainHeights));
        List<Spot> spots = new List<Spot>();
        List<Vector3> spotPos = new List<Vector3>();
        float[] basis = new float[9];
        foreach (Vector3 q in pts)
        {
            float inside, nb;
            Vector3 bd;
            List<Sample> s = Gather(q, out inside, out nb, out bd);
            if (s.Count < 8 || inside >= 0.4f) continue;
            Spot sp = new Spot();
            foreach (Sample x in s)
            {
                Basis(x.n, basis);
                for (int r = 0; r < 9; r++)
                {
                    for (int c = 0; c < 9; c++) sp.M[r * 9 + c] += x.w * basis[r] * basis[c];
                    sp.g[r] += x.w * basis[r] * x.v.r;
                    sp.g[9 + r] += x.w * basis[r] * x.v.g;
                    sp.g[18 + r] += x.w * basis[r] * x.v.b;
                }
            }
            spots.Add(sp);
            spotPos.Add(q);
        }
        Debug.Log("[ProbeFit] global fit: " + spots.Count + " standing spots with surfaces around (" + (Time.realtimeSinceStartup - t0).ToString("0") + " s)");

        // Which probes Unity blends at each spot, and how much. Unity's blend is linear in the probes' values, so the
        // probes are given made-up values and the blend is read back: four passes where each probe lights just one of
        // the 27 numbers (its group in that pass) - a probe in the blend lights its group's number in every pass, which
        // leaves a handful of candidates - then a pass of random values that tells which candidates and how much, and
        // another to check the answer.
        int n = pos.Length;
        Vector3[] at = spotPos.ToArray();
        System.Random rnd = new System.Random(12345);
        const int Passes = 4;
        int[][] group = new int[Passes][];
        List<int>[] members = new List<int>[27];
        for (int g2 = 0; g2 < 27; g2++) members[g2] = new List<int>();
        SphericalHarmonicsL2[][] got = new SphericalHarmonicsL2[Passes + 2][];
        float[][] rand = { new float[n * 27], new float[n * 27] };
        LightProbes probe = UnityEngine.Object.Instantiate(probes);
        for (int e = 0; e < Passes + 2; e++)
        {
            SphericalHarmonicsL2[] arr = new SphericalHarmonicsL2[n];
            if (e < Passes)
            {
                group[e] = new int[n];
                for (int i = 0; i < n; i++)
                {
                    int g2 = rnd.Next(27);
                    group[e][i] = g2;
                    arr[i][g2 / 9, g2 % 9] = 1f;
                    if (e == 0) members[g2].Add(i);
                }
            }
            else
            {
                for (int i = 0; i < n; i++)
                    for (int c = 0; c < 27; c++)
                    {
                        float v = (float)rnd.NextDouble();
                        rand[e - Passes][i * 27 + c] = v;
                        arr[i][c / 9, c % 9] = v;
                    }
            }
            probe.bakedProbes = arr;
            LightmapSettings.lightProbes = probe;
            got[e] = new SphericalHarmonicsL2[at.Length];
            LightProbes.CalculateInterpolatedLightAndOcclusionProbes(at, got[e], new Vector4[at.Length]);
        }
        LightmapSettings.lightProbes = probes;
        UnityEngine.Object.DestroyImmediate(probe);

        List<Spot> ok = new List<Spot>();
        int failed = 0;
        const double Eps = 1e-4;
        List<int> cand = new List<int>();
        for (int s = 0; s < spots.Count; s++)
        {
            cand.Clear();
            for (int g2 = 0; g2 < 27; g2++)
            {
                if (Math.Abs(got[0][s][g2 / 9, g2 % 9]) <= Eps) continue;
                foreach (int jj in members[g2])
                {
                    bool all = true;
                    for (int e = 1; e < Passes && all; e++)
                    {
                        int ge = group[e][jj];
                        if (Math.Abs(got[e][s][ge / 9, ge % 9]) <= Eps) all = false;
                    }
                    if (all) cand.Add(jj);
                }
            }
            int K = cand.Count;
            if (K == 0 || K > 27)
            {
                if (failed < 12) Debug.Log("[ProbeFit] blend not found at " + at[s].ToString("F2") + ": " + K + " candidates, pass sums " + PassSum(got, s, Passes));
                failed++;
                continue;
            }
            // least squares over the first random pass: 27 equations, K (at most 27) unknowns
            double[,] ata = new double[K, K];
            double[] atb = new double[K];
            for (int c = 0; c < 27; c++)
            {
                double y = got[Passes][s][c / 9, c % 9];
                for (int a = 0; a < K; a++)
                {
                    double ea = rand[0][cand[a] * 27 + c];
                    atb[a] += ea * y;
                    for (int b2 = 0; b2 < K; b2++) ata[a, b2] += ea * rand[0][cand[b2] * 27 + c];
                }
            }
            for (int a = 0; a < K; a++) ata[a, a] += 1e-9;
            double[] w = SolveDense(ata, atb);
            List<int> js = new List<int>();
            List<double> ws = new List<double>();
            for (int a = 0; a < K; a++) if (Math.Abs(w[a]) > Eps) { js.Add(cand[a]); ws.Add(w[a]); }
            double err = 0, norm = 0;
            for (int c = 0; c < 27; c++)
            {
                double pred = 0;
                for (int a = 0; a < js.Count; a++) pred += ws[a] * rand[1][js[a] * 27 + c];
                double y = got[Passes + 1][s][c / 9, c % 9];
                err += (pred - y) * (pred - y);
                norm += y * y;
            }
            if (js.Count == 0 || js.Count > 4 || err > 1e-6 * Math.Max(norm, 1e-6))
            {
                if (failed < 12)
                {
                    double sw = 0;
                    foreach (double x in ws) sw += x;
                    Debug.Log("[ProbeFit] blend not found at " + at[s].ToString("F2") + ": " + K + " candidates, " + js.Count + " kept (weights sum " + sw.ToString("F4")
                        + "), check error " + Math.Sqrt(err / Math.Max(norm, 1e-12)).ToString("E2") + ", pass sums " + PassSum(got, s, Passes)
                        );
                }
                failed++;
                continue;
            }
            spots[s].j = js.ToArray();
            spots[s].w = ws.ToArray();
            ok.Add(spots[s]);
        }
        Debug.Log("[ProbeFit] global fit: found Unity's blend at " + ok.Count + " spots (" + failed + " not found, left out) (" + (Time.realtimeSinceStartup - t0).ToString("0") + " s)");

        // How far the joint fit may move a probe from its own fit is chosen on a third set of spots (their own seed;
        // the report's spots are never used): stiffer generalises better where probes are far apart.
        List<List<Sample>> val = new List<List<Sample>>();
        List<int> valPlace = new List<int>();
        List<Vector3> valAt = new List<Vector3>();
        for (int pi = 0; pi < places.places.Length; pi++)
        {
            foreach (Vector3 q in Points(places.places[pi].area, PointsPerPlace, 7000 + pi, ValHeights))
            {
                float inside, nb;
                Vector3 bd;
                List<Sample> s = Gather(q, out inside, out nb, out bd);
                if (s.Count < 8 || inside >= 0.4f) continue;
                val.Add(s);
                valPlace.Add(pi);
                valAt.Add(q);
            }
        }
        float[] stiff = { 1f, 4f, 16f, 64f };
        SphericalHarmonicsL2[] best = null;
        float bestScore = float.MaxValue;
        float bestStiff = 0f;
        StringBuilder report = new StringBuilder("[ProbeFit] global fit stiffness (typical error on the choosing spots, per place):");
        report.Append(" alone " + Score(probes, local, val, valPlace, valAt, places.places.Length).ToString("F3") + ";");
        foreach (float st in stiff)
        {
            int smoothed;
            SphericalHarmonicsL2[] r = SolveGlobal(ok, local, n, st, out smoothed);
            float score = Score(probes, r, val, valPlace, valAt, places.places.Length);
            report.Append(" x" + st + " " + score.ToString("F3") + " (" + smoothed + " smoothed);");
            if (score < bestScore)
            {
                bestScore = score;
                best = r;
                bestStiff = st;
            }
        }
        Debug.Log(report.ToString());
        int used = 0;
        int[] touched = new int[n];
        foreach (Spot sp in ok) foreach (int jj in sp.j) touched[jj]++;
        for (int i = 0; i < n; i++) if (touched[i] > 0) used++;
        Debug.Log("[ProbeFit] global fit: stiffness x" + bestStiff + "; " + used + " probes shaped by the standing spots, the rest keep their own fit ("
            + (Time.realtimeSinceStartup - t0).ToString("0") + " s)");
        return best;
    }

    // mean over places of the median error at the choosing spots
    private static float Score(LightProbes probes, SphericalHarmonicsL2[] sh, List<List<Sample>> val, List<int> valPlace, List<Vector3> valAt, int placeCount)
    {
        LightProbes lp = UnityEngine.Object.Instantiate(probes);
        lp.bakedProbes = sh;
        LightmapSettings.lightProbes = lp;
        SphericalHarmonicsL2[] got = new SphericalHarmonicsL2[valAt.Count];
        LightProbes.CalculateInterpolatedLightAndOcclusionProbes(valAt.ToArray(), got, new Vector4[valAt.Count]);
        LightmapSettings.lightProbes = probes;
        UnityEngine.Object.DestroyImmediate(lp);
        List<float>[] per = new List<float>[placeCount];
        for (int i = 0; i < placeCount; i++) per[i] = new List<float>();
        for (int i = 0; i < val.Count; i++)
        {
            float b;
            per[valPlace[i]].Add(Error(val[i], got[i], out b));
        }
        float sum = 0f;
        int nPlaces = 0;
        for (int i = 0; i < placeCount; i++)
        {
            if (per[i].Count == 0) continue;
            sum += Median(per[i]) + 0.5f * Pct90(per[i]);
            nPlaces++;
        }
        return nPlaces > 0 ? sum / nPlaces : 0f;
    }

    // normal equations: sum over spots of W^T M W + lambda, solved by conjugate gradients per colour
    private static SphericalHarmonicsL2[] SolveGlobal(List<Spot> ok, SphericalHarmonicsL2[] local, int n, float stiffness, out int smoothed)
    {
        double[] lam = new double[9];
        for (int k = 0; k < 9; k++) lam[k] = (k < 4 ? 1.0 : 5.0) * stiffness;
        SphericalHarmonicsL2[] result = new SphericalHarmonicsL2[n];
        for (int ch = 0; ch < 3; ch++)
        {
            double[] rhs = new double[n * 9];
            double[] x = new double[n * 9];
            for (int i = 0; i < n; i++)
                for (int k = 0; k < 9; k++)
                {
                    rhs[i * 9 + k] = lam[k] * local[i][ch, k];
                    x[i * 9 + k] = local[i][ch, k];
                }
            foreach (Spot sp in ok)
                for (int a = 0; a < sp.j.Length; a++)
                    for (int k = 0; k < 9; k++) rhs[sp.j[a] * 9 + k] += sp.w[a] * sp.g[ch * 9 + k];
            Cg(ok, lam, rhs, x, n);
            for (int i = 0; i < n; i++) for (int k = 0; k < 9; k++) result[i][ch, k] = (float)x[i * 9 + k];
        }
        // never negative in any direction: the finest detail is flattened where it would dip below zero
        smoothed = 0;
        for (int i = 0; i < n; i++) if (Dering(ref result[i])) smoothed++;
        return result;
    }

    private static string PassSum(SphericalHarmonicsL2[][] got, int s, int passes)
    {
        StringBuilder b = new StringBuilder();
        for (int e = 0; e < passes; e++)
        {
            double sum = 0;
            int nz = 0;
            for (int c = 0; c < 27; c++)
            {
                double v = got[e][s][c / 9, c % 9];
                sum += v;
                if (Math.Abs(v) > 1e-4) nz++;
            }
            b.Append(sum.ToString("F4") + "/" + nz + " ");
        }
        return b.ToString();
    }

    private static void ApplyA(List<Spot> spots, double[] lam, double[] x, double[] y, int n)
    {
        for (int i = 0; i < n; i++) for (int k = 0; k < 9; k++) y[i * 9 + k] = lam[k] * x[i * 9 + k];
        double[] v = new double[9];
        double[] z = new double[9];
        foreach (Spot sp in spots)
        {
            for (int k = 0; k < 9; k++) v[k] = 0;
            for (int a = 0; a < sp.j.Length; a++)
            {
                int o = sp.j[a] * 9;
                double w = sp.w[a];
                for (int k = 0; k < 9; k++) v[k] += w * x[o + k];
            }
            for (int r = 0; r < 9; r++)
            {
                double s = 0;
                for (int c = 0; c < 9; c++) s += sp.M[r * 9 + c] * v[c];
                z[r] = s;
            }
            for (int a = 0; a < sp.j.Length; a++)
            {
                int o = sp.j[a] * 9;
                double w = sp.w[a];
                for (int k = 0; k < 9; k++) y[o + k] += w * z[k];
            }
        }
    }

    private static int Cg(List<Spot> spots, double[] lam, double[] b, double[] x, int n)
    {
        int len = n * 9;
        double[] r = new double[len], p = new double[len], ap = new double[len];
        ApplyA(spots, lam, x, ap, n);
        double rr = 0, bb = 0;
        for (int i = 0; i < len; i++) { r[i] = b[i] - ap[i]; p[i] = r[i]; rr += r[i] * r[i]; bb += b[i] * b[i]; }
        int it = 0;
        for (; it < 2000 && rr > 1e-14 * bb; it++)
        {
            ApplyA(spots, lam, p, ap, n);
            double pap = 0;
            for (int i = 0; i < len; i++) pap += p[i] * ap[i];
            if (pap <= 0) break;
            double alpha = rr / pap;
            double rr2 = 0;
            for (int i = 0; i < len; i++) { x[i] += alpha * p[i]; r[i] -= alpha * ap[i]; rr2 += r[i] * r[i]; }
            double beta = rr2 / rr;
            rr = rr2;
            for (int i = 0; i < len; i++) p[i] = r[i] + beta * p[i];
        }
        return it;
    }

    private static double[] SolveDense(double[,] A, double[] b)
    {
        int n = b.Length;
        double[,] B = new double[n, 1];
        for (int i = 0; i < n; i++) B[i, 0] = b[i];
        double[,] a = (double[,])A.Clone();
        for (int col = 0; col < n; col++)
        {
            int piv = col;
            for (int r = col + 1; r < n; r++) if (Math.Abs(a[r, col]) > Math.Abs(a[piv, col])) piv = r;
            if (piv != col)
            {
                for (int c = 0; c < n; c++) { double t = a[col, c]; a[col, c] = a[piv, c]; a[piv, c] = t; }
                double tb = B[col, 0]; B[col, 0] = B[piv, 0]; B[piv, 0] = tb;
            }
            double d = a[col, col];
            if (Math.Abs(d) < 1e-14) continue;
            for (int r = 0; r < n; r++)
            {
                if (r == col) continue;
                double f = a[r, col] / d;
                if (f == 0) continue;
                for (int c = col; c < n; c++) a[r, c] -= f * a[col, c];
                B[r, 0] -= f * B[col, 0];
            }
        }
        double[] x = new double[n];
        for (int i = 0; i < n; i++) x[i] = Math.Abs(a[i, i]) < 1e-14 ? 0 : B[i, 0] / a[i, i];
        return x;
    }

    // Least squares for the 9 coefficients of each colour: the probe's light for a surface facing n should be the light
    // on the surfaces around facing n, pulled toward the prior where there's little to read. Never negative.
    private static SphericalHarmonicsL2 Solve(List<Sample> s, SphericalHarmonicsL2 prior, float priorScale)
    {
        float l2Scale = 1f;
        SphericalHarmonicsL2 best = prior;
        for (int attempt = 0; attempt < 4; attempt++)
        {
            double[,] A = new double[9, 9];
            double[,] B = new double[9, 3];
            float[] basis = new float[9];
            foreach (Sample x in s)
            {
                Basis(x.n, basis);
                for (int r = 0; r < 9; r++)
                {
                    for (int c = 0; c < 9; c++) A[r, c] += x.w * basis[r] * basis[c];
                    B[r, 0] += x.w * basis[r] * x.v.r;
                    B[r, 1] += x.w * basis[r] * x.v.g;
                    B[r, 2] += x.w * basis[r] * x.v.b;
                }
            }
            for (int r = 0; r < 9; r++)
            {
                double lam = (r < 4 ? PriorL1 : PriorL2 * l2Scale) * priorScale;
                A[r, r] += lam;
                for (int ch = 0; ch < 3; ch++) B[r, ch] += lam * prior[ch, r];
            }
            double[,] X = GaussSolve(A, B);
            SphericalHarmonicsL2 sh = new SphericalHarmonicsL2();
            for (int ch = 0; ch < 3; ch++) for (int r = 0; r < 9; r++) sh[ch, r] = (float)X[r, ch];
            float min = float.MaxValue;
            foreach (Vector3 d in dirs)
            {
                Color e = Eval(sh, d);
                min = Mathf.Min(min, Mathf.Min(e.r, Mathf.Min(e.g, e.b)));
            }
            best = sh;
            if (min >= 0f) return sh;
            l2Scale *= 4f;
        }
        // still dips below zero somewhere: smooth it
        Dering(ref best);
        return best;
    }

    // Keeps a probe from going below zero in any direction without making it brighter: scales its finest band (L2)
    // down, then its direction band (L1), as far as needed. Returns whether it changed anything.
    private static bool Dering(ref SphericalHarmonicsL2 sh)
    {
        bool changed = false;
        for (int ch = 0; ch < 3; ch++)
        {
            if (MinDir(sh, ch, 1f, 1f) >= 0f) continue;
            changed = true;
            if (sh[ch, 0] <= 0f)
            {
                for (int k = 0; k < 9; k++) sh[ch, k] = 0f;
                continue;
            }
            if (MinDir(sh, ch, 1f, 0f) >= 0f)
            {
                float lo = 0f, hi = 1f;
                for (int it = 0; it < 20; it++) { float mid = (lo + hi) * 0.5f; if (MinDir(sh, ch, 1f, mid) >= 0f) lo = mid; else hi = mid; }
                for (int k = 4; k < 9; k++) sh[ch, k] *= lo;
                continue;
            }
            for (int k = 4; k < 9; k++) sh[ch, k] = 0f;
            float lo1 = 0f, hi1 = 1f;
            for (int it = 0; it < 20; it++) { float mid = (lo1 + hi1) * 0.5f; if (MinDir(sh, ch, mid, 0f) >= 0f) lo1 = mid; else hi1 = mid; }
            for (int k = 1; k < 4; k++) sh[ch, k] *= lo1;
        }
        return changed;
    }

    private static float MinDir(SphericalHarmonicsL2 sh, int ch, float s1, float s2)
    {
        float m = float.MaxValue;
        foreach (Vector3 d in dirs)
        {
            float x = d.x, y = d.y, z = d.z;
            float v = sh[ch, 0] + s1 * (sh[ch, 1] * y + sh[ch, 2] * z + sh[ch, 3] * x)
                + s2 * (sh[ch, 4] * x * y + sh[ch, 5] * y * z + sh[ch, 6] * (3f * z * z - 1f) + sh[ch, 7] * x * z + sh[ch, 8] * (x * x - y * y));
            if (v < m) m = v;
        }
        return m;
    }

    private static double[,] GaussSolve(double[,] A, double[,] B)
    {
        int n = 9;
        int m = B.GetLength(1);
        double[,] a = (double[,])A.Clone();
        double[,] b = (double[,])B.Clone();
        for (int col = 0; col < n; col++)
        {
            int piv = col;
            for (int r = col + 1; r < n; r++) if (Math.Abs(a[r, col]) > Math.Abs(a[piv, col])) piv = r;
            if (piv != col)
            {
                for (int c = 0; c < n; c++) { double t = a[col, c]; a[col, c] = a[piv, c]; a[piv, c] = t; }
                for (int c = 0; c < m; c++) { double t = b[col, c]; b[col, c] = b[piv, c]; b[piv, c] = t; }
            }
            double d = a[col, col];
            if (Math.Abs(d) < 1e-12) continue;
            for (int r = 0; r < n; r++)
            {
                if (r == col) continue;
                double f = a[r, col] / d;
                if (f == 0) continue;
                for (int c = col; c < n; c++) a[r, c] -= f * a[col, c];
                for (int c = 0; c < m; c++) b[r, c] -= f * b[col, c];
            }
        }
        double[,] x = new double[n, m];
        for (int r = 0; r < n; r++) for (int c = 0; c < m; c++) x[r, c] = Math.Abs(a[r, r]) < 1e-12 ? 0 : b[r, c] / a[r, r];
        return x;
    }

    // ---- checking: standing points in every place -----------------------------------------------------------------

    private static void Measure(GillaPlaces places, LightProbes probes, SphericalHarmonicsL2[] before, SphericalHarmonicsL2[] after)
    {
        LightProbes fitted = null;
        LightProbes alone = null;
        if (after != null)
        {
            fitted = UnityEngine.Object.Instantiate(probes);
            fitted.bakedProbes = after;
        }
        if (localFit != null)
        {
            alone = UnityEngine.Object.Instantiate(probes);
            alone.bakedProbes = localFit;
        }
        StringBuilder all = new StringBuilder();
        for (int pi = 0; pi < places.places.Length; pi++)
        {
            GillaPlaces.Place place = places.places[pi];
            List<Vector3> pts = Points(place.area, PointsPerPlace, 99 + pi, Heights);
            List<float> eb = new List<float>(), ea = new List<float>(), eo = new List<float>(), el = new List<float>();
            float biasB = 0f, biasA = 0f;
            int offB = 0, offA = 0, n = 0;
            foreach (Vector3 q in pts)
            {
                float inside, nb;
                Vector3 bd;
                List<Sample> s = Gather(q, out inside, out nb, out bd);
                if (s.Count < 8 || inside >= 0.4f) continue;
                n++;
                LightmapSettings.lightProbes = probes;
                SphericalHarmonicsL2 shb;
                LightProbes.GetInterpolatedProbe(q, null, out shb);
                float bias;
                float e = Error(s, shb, out bias);
                eb.Add(e);
                biasB += bias;
                float ob;
                eo.Add(Error(s, Solve(s, new SphericalHarmonicsL2(), 0.05f), out ob));
                if (e > Mathf.Log(2f)) offB++;
                if (alone != null)
                {
                    LightmapSettings.lightProbes = alone;
                    SphericalHarmonicsL2 shl;
                    LightProbes.GetInterpolatedProbe(q, null, out shl);
                    float bl2;
                    el.Add(Error(s, shl, out bl2));
                }
                if (fitted != null)
                {
                    LightmapSettings.lightProbes = fitted;
                    SphericalHarmonicsL2 sha;
                    LightProbes.GetInterpolatedProbe(q, null, out sha);
                    float e2 = Error(s, sha, out bias);
                    ea.Add(e2);
                    biasA += bias;
                    if (e2 > Mathf.Log(2f)) offA++;
                }
            }
            LightmapSettings.lightProbes = probes;
            string line = "[ProbeFit] " + place.name + ": " + n + " standing points; probes vs surroundings now: typically "
                + Pct(Median(eb)) + " off, worst tenth " + Pct(Pct90(eb)) + ", " + offB + " points off by 2x or more, overall "
                + Bias(n > 0 ? biasB / n : 0f) + " (best possible with probe lighting right at each spot: typically " + Pct(Median(eo)) + ", worst tenth " + Pct(Pct90(eo)) + ")";
            if (alone != null) line += " | each probe alone: typically " + Pct(Median(el)) + ", worst tenth " + Pct(Pct90(el));
            if (fitted != null)
            {
                line += " | fitted together: typically " + Pct(Median(ea)) + " off, worst tenth " + Pct(Pct90(ea)) + ", " + offA + " off by 2x or more, overall " + Bias(n > 0 ? biasA / n : 0f);
            }
            Debug.Log(line);
        }
        if (fitted != null) UnityEngine.Object.DestroyImmediate(fitted);
        if (alone != null) UnityEngine.Object.DestroyImmediate(alone);
    }

    // weighted mean |log(probe / surface)| over the surfaces around (brightness), and the signed mean (bias)
    private static float Error(List<Sample> s, SphericalHarmonicsL2 sh, out float bias)
    {
        double e = 0, b = 0, ws = 0;
        foreach (Sample x in s)
        {
            float want = Lum(x.v);
            float got = Lum(Eval(sh, x.n));
            float l = Mathf.Log((Mathf.Max(got, 0f) + Dark) / (want + Dark));
            e += x.w * Mathf.Abs(l);
            b += x.w * l;
            ws += x.w;
        }
        bias = ws > 0 ? (float)(b / ws) : 0f;
        return ws > 0 ? (float)(e / ws) : 0f;
    }

    private static List<Vector3> Points(Bounds area, int count, int seed, float[] heights)
    {
        System.Random rnd = new System.Random(seed);
        List<Vector3> found = new List<Vector3>();
        RaycastHit hit;
        for (int tries = 0; tries < count * 80 && found.Count < count * heights.Length; tries++)
        {
            float x = Mathf.Lerp(area.min.x, area.max.x, (float)rnd.NextDouble());
            float z = Mathf.Lerp(area.min.z, area.max.z, (float)rnd.NextDouble());
            float y = Mathf.Lerp(area.min.y, area.max.y, (float)rnd.NextDouble());
            // a floor under a random spot of the place
            if (!Physics.Raycast(new Vector3(x, y, z), Vector3.down, out hit, area.size.y, ~0, QueryTriggerInteraction.Ignore)) continue;
            if (hit.normal.y < 0.7f || !area.Contains(hit.point)) continue;
            foreach (float h in heights)
            {
                Vector3 q = hit.point + Vector3.up * h;
                if (!area.Contains(q)) continue;
                if (Physics.CheckSphere(q, 0.2f, ~0, QueryTriggerInteraction.Ignore)) continue;
                if (Physics.Raycast(hit.point + Vector3.up * 0.05f, Vector3.up, h, ~0, QueryTriggerInteraction.Ignore)) continue;
                found.Add(q);
            }
        }
        return found;
    }

    // ---- small things ---------------------------------------------------------------------------------------------

    // Unity's probe evaluation, as the shader does it (unity_SHAr..SHC from the stored coefficients).
    private static Color Eval(SphericalHarmonicsL2 sh, Vector3 n)
    {
        float x = n.x, y = n.y, z = n.z;
        float[] b = { 1f, y, z, x, x * y, y * z, 3f * z * z - 1f, x * z, x * x - y * y };
        Color c = Color.black;
        for (int ch = 0; ch < 3; ch++)
        {
            float v = 0f;
            for (int k = 0; k < 9; k++) v += sh[ch, k] * b[k];
            c[ch] = v;
        }
        c.a = 1f;
        return c;
    }

    private static void Basis(Vector3 n, float[] b)
    {
        float x = n.x, y = n.y, z = n.z;
        b[0] = 1f; b[1] = y; b[2] = z; b[3] = x; b[4] = x * y; b[5] = y * z; b[6] = 3f * z * z - 1f; b[7] = x * z; b[8] = x * x - y * y;
    }

    private static Vector3[] Directions(int n)
    {
        Vector3[] d = new Vector3[n];
        float golden = Mathf.PI * (3f - Mathf.Sqrt(5f));
        for (int i = 0; i < n; i++)
        {
            float y = 1f - 2f * (i + 0.5f) / n;
            float r = Mathf.Sqrt(Mathf.Max(0f, 1f - y * y));
            float phi = golden * i;
            d[i] = new Vector3(Mathf.Cos(phi) * r, y, Mathf.Sin(phi) * r);
        }
        return d;
    }

    private static float Lum(Color c)
    {
        return 0.2126f * c.r + 0.7152f * c.g + 0.0722f * c.b;
    }

    private static float Median(List<float> v)
    {
        if (v.Count == 0) return 0f;
        List<float> s = new List<float>(v);
        s.Sort();
        return s[s.Count / 2];
    }

    private static float Pct90(List<float> v)
    {
        if (v.Count == 0) return 0f;
        List<float> s = new List<float>(v);
        s.Sort();
        return s[Mathf.Min(s.Count - 1, (int)(s.Count * 0.9f))];
    }

    private static string Pct(float logErr)
    {
        return ((Mathf.Exp(logErr) - 1f) * 100f).ToString("0") + "%";
    }

    private static string Bias(float logBias)
    {
        float f = Mathf.Exp(logBias);
        return f >= 1f ? ((f - 1f) * 100f).ToString("0") + "% too bright" : ((1f - f) * 100f).ToString("0") + "% too dark";
    }

    private static string Arg(string name)
    {
        string[] a = Environment.GetCommandLineArgs();
        for (int i = 0; i < a.Length - 1; i++) if (a[i] == name) return a[i + 1];
        return null;
    }
}
