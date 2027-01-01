// ORIGINAL PROJECT ATTRIBUTION
// Project made by Tdiz (https://github.com/Tdiz-1). This notice must not be removed.
// Please preserve the original developer credits and attribution.
// This project contains substantial restoration, development,
// optimization, and implementation work by the credited developer.
// Future modifications and contributions should retain existing
// attribution and acknowledge the original work.

#if UNITY_EDITOR
// Editor-only test (never in a build): finds what draws walls wrong. In Play mode (offline, muted) it faces the nearest
// wall in several areas and photographs it six ways: as it is, without lightmaps, and in URP's debug views (lighting
// only, lighting without normal maps, tangent-space normals, albedo). It logs the wall's renderer, material, shader,
// keywords and lightmap. Run it on both platforms to compare. Started by GillaShaderDiag (Assets/Editor/Xmas). Nothing
// is saved to the scene. (2026-12-16 it found the Android normal map encoding: see GillaNormalMapSetup.)
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Text;
using UnityEditor;
using UnityEngine;
using UnityEngine.SceneManagement;

public class GillaShaderDiagTest : MonoBehaviour
{
    public const string RunKey = "GillaShaderDiag.run";
    public const string OutKey = "GillaShaderDiag.out";
    public const string DoneKey = "GillaShaderDiag.done";

    private static readonly string[] Areas =
    {
        "Gilla_NewBase/ModeLobby", "Gilla_NewBase/ShopWings", "Gilla_NewBase/SandboxMap", "Gilla_NewBase/ModeMap",
        "Gilla_NewBase/Tunnels", "Gilla_NewBase/SplashMap",
    };
    private static readonly string[] Ways = { "as is", "no lightmaps", "lighting only", "lighting without normal maps", "normals (tangent space)", "albedo" };

    private string dir;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    private static void Hook()
    {
        if (!SessionState.GetBool(RunKey, false)) return;
        NetworkBootstrap.TestStayOffline = true;
        AudioListener.volume = 0f;
        EditorUtility.audioMasterMute = true;
        var go = new GameObject("GillaShaderDiagTest");
        DontDestroyOnLoad(go);
        go.AddComponent<GillaShaderDiagTest>();
    }

    private static void Log(string s) { Debug.Log("[ShaderDiag] " + s); }

    private IEnumerator Start()
    {
        dir = SessionState.GetString(OutKey, "");
        Directory.CreateDirectory(dir);
        float until = Time.realtimeSinceStartup + 60f;
        while (!SceneManager.GetSceneByName(GillaUpdateLighting.SceneName).isLoaded && Time.realtimeSinceStartup < until) yield return null;
        yield return new WaitForSecondsRealtime(6f);
        Log("platform " + EditorUserBuildSettings.activeBuildTarget + ", graphics " + SystemInfo.graphicsDeviceType + ", colour space " + QualitySettings.activeColorSpace
            + ", quality " + QualitySettings.names[QualitySettings.GetQualityLevel()] + ", pipeline " + (QualitySettings.renderPipeline != null ? QualitySettings.renderPipeline.name : "default")
            + ", lightmaps " + LightmapSettings.lightmaps.Length + " mode " + LightmapSettings.lightmapsMode + ", shadowmask mode " + QualitySettings.shadowmaskMode
            + ", snow amount " + Shader.GetGlobalFloat("_GillaSnowTexAmount") + " walls " + Shader.GetGlobalFloat("_GillaSnowTexWalls") + " colour " + Shader.GetGlobalColor("_GillaSnowTexColor")
            + ", update lighting: " + GillaUpdateLighting.LastReport);
        var lm = new StringBuilder();
        LightmapData[] maps = LightmapSettings.lightmaps;
        for (int i = 0; i < maps.Length; i++)
        {
            Texture2D c = maps[i].lightmapColor, d = maps[i].lightmapDir, m = maps[i].shadowMask;
            lm.Append(" [" + i + "] " + (c != null ? c.name + " " + c.format + " " + c.width : "none") + (d != null ? " dir " + d.format : "") + (m != null ? " mask " + m.name + " " + m.format : ""));
        }
        Log("lightmap slots:" + lm);
        Scene main = SceneManager.GetSceneByName(GillaUpdateLighting.SceneName);
        GillaUpdateLighting.Table t = GillaUpdateLighting.Table.Load();
        if (t != null && main.isLoaded)
        {
            GillaUpdateLighting.Result r = GillaUpdateLighting.Match(main, t);
            foreach (string area in Areas)
            {
                Light pick = Spot(r, t, area);
                if (pick == null) { Log(area + ": no lamp of the update's here"); continue; }
                yield return Shoot(area, pick);
            }
        }
        Log("DONE pictures in " + dir);
        SessionState.SetBool(RunKey, false);
        SessionState.SetBool(DoneKey, true);
        EditorApplication.ExitPlaymode();
    }

    private static Light Spot(GillaUpdateLighting.Result r, GillaUpdateLighting.Table t, string area)
    {
        var lamps = new List<int>();
        for (int i = 0; i < r.lights.Length; i++)
        {
            int e = r.lightEntry[i];
            if (t.lBaked[e] && t.Strings[t.lPath[e]].StartsWith(area + "/")) lamps.Add(i);
        }
        if (lamps.Count == 0) return null;
        var xs = new List<float>(); var ys = new List<float>(); var zs = new List<float>();
        foreach (int i in lamps) { Vector3 p = r.lights[i].transform.position; xs.Add(p.x); ys.Add(p.y); zs.Add(p.z); }
        xs.Sort(); ys.Sort(); zs.Sort();
        var mid = new Vector3(xs[xs.Count / 2], ys[ys.Count / 2], zs[zs.Count / 2]);
        Light best = null; float bd = float.MaxValue;
        foreach (int i in lamps)
        {
            float d = (r.lights[i].transform.position - mid).sqrMagnitude;
            if (d < bd) { bd = d; best = r.lights[i]; }
        }
        return best;
    }

    private IEnumerator Shoot(string area, Light lamp)
    {
        var shown = new List<GameObject>();
        for (Transform up = lamp.transform; up != null; up = up.parent)
        {
            if (!up.gameObject.activeSelf) { up.gameObject.SetActive(true); shown.Add(up.gameObject); }
        }
        yield return null;
        yield return null;
        Vector3 at = lamp.transform.position + Vector3.down * 1.0f;
        if (Physics.Raycast(lamp.transform.position + Vector3.down * 0.3f, Vector3.down, out RaycastHit floor, 8f, ~0, QueryTriggerInteraction.Ignore))
        {
            at = floor.point + Vector3.up * 1.6f;
        }
        // face the nearest wall (between 1.5 and 12 m) of the four ways round
        float yaw = 0f, best = float.MaxValue;
        RaycastHit wall = default(RaycastHit);
        for (int k = 0; k < 8; k++)
        {
            Vector3 way = Quaternion.Euler(0f, k * 45f, 0f) * Vector3.forward;
            if (Physics.Raycast(at, way, out RaycastHit h, 12f, ~0, QueryTriggerInteraction.Ignore) && h.distance > 1.5f && h.distance < best)
            {
                best = h.distance; yaw = k * 45f; wall = h;
            }
        }
        var go = new GameObject("ShaderDiagCam");
        Camera cam = go.AddComponent<Camera>();
        Camera mainCam = Camera.main;
        if (mainCam != null) { cam.cullingMask = mainCam.cullingMask; cam.clearFlags = mainCam.clearFlags; cam.backgroundColor = mainCam.backgroundColor; }
        cam.fieldOfView = 75f;
        cam.nearClipPlane = 0.05f;
        cam.farClipPlane = 200f;
        go.transform.SetPositionAndRotation(at, Quaternion.Euler(8f, yaw, 0f));
        Describe(area, at, yaw, wall);

        const int W = 480, H = 360;
        var rt = new RenderTexture(W, H, 24, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB);
        var big = new Texture2D(W * 3, H * 2, TextureFormat.RGB24, false);
        for (int v = 0; v < Ways.Length; v++)
        {
            var undo = new List<System.Action>();
            var dbg = UnityEngine.Rendering.Universal.UniversalRenderPipelineDebugDisplaySettings.Instance;
            if (v == 1) Off_Lightmaps(undo);
            if (v == 2) dbg.lightingSettings.lightingDebugMode = UnityEngine.Rendering.Universal.DebugLightingMode.LightingWithNormalMaps;
            if (v == 3) dbg.lightingSettings.lightingDebugMode = UnityEngine.Rendering.Universal.DebugLightingMode.LightingWithoutNormalMaps;
            if (v == 4) dbg.materialSettings.materialDebugMode = UnityEngine.Rendering.Universal.DebugMaterialMode.NormalTangentSpace;
            if (v == 5) dbg.materialSettings.materialDebugMode = UnityEngine.Rendering.Universal.DebugMaterialMode.Albedo;
            undo.Add(() =>
            {
                dbg.lightingSettings.lightingDebugMode = UnityEngine.Rendering.Universal.DebugLightingMode.None;
                dbg.lightingSettings.lightingFeatureFlags = UnityEngine.Rendering.Universal.DebugLightingFeatureFlags.None;
                dbg.materialSettings.materialDebugMode = UnityEngine.Rendering.Universal.DebugMaterialMode.None;
            });
            yield return null;
            cam.targetTexture = rt;
            cam.Render();
            var was = RenderTexture.active;
            RenderTexture.active = rt;
            big.ReadPixels(new Rect(0, 0, W, H), (v % 3) * W, (1 - v / 3) * H);
            RenderTexture.active = was;
            for (int i = undo.Count - 1; i >= 0; i--) undo[i]();
            yield return null;
        }
        big.Apply();
        cam.targetTexture = null;
        File.WriteAllBytes(Path.Combine(dir, area.Replace("/", "_") + ".png"), big.EncodeToPNG());
        Destroy(big);
        rt.Release();
        Destroy(rt);
        Destroy(go);
        foreach (GameObject g in shown) g.SetActive(false);
    }

    private static void Describe(string area, Vector3 at, float yaw, RaycastHit wall)
    {
        var sb = new StringBuilder(area + ": from " + at.ToString("F1") + " facing " + yaw + "°");
        Renderer r = wall.collider != null ? wall.collider.GetComponentInParent<Renderer>() : null;
        if (r == null && wall.collider != null) r = wall.collider.GetComponent<Renderer>();
        if (r == null)
        {
            Log(sb + ", the wall's collider has no renderer (" + (wall.collider != null ? wall.collider.name : "nothing hit") + ")");
            return;
        }
        sb.Append(", wall " + PathOf(r.transform) + " at " + wall.distance.ToString("F1") + " m");
        sb.Append(", lightmap " + r.lightmapIndex + " " + r.lightmapScaleOffset.ToString("F3") + ", static-batched " + r.isPartOfStaticBatch);
        if (r is MeshRenderer mr) sb.Append(", receiveGI " + mr.receiveGI);
        sb.Append(", static flags " + GameObjectUtility.GetStaticEditorFlags(r.gameObject));
        foreach (Material m in r.sharedMaterials)
        {
            if (m == null) continue;
            sb.Append(" | material " + m.name + " shader " + (m.shader != null ? m.shader.name : "none") + " keywords [" + string.Join(" ", m.shaderKeywords) + "]");
            if (m.HasProperty("_BaseMap") && m.GetTexture("_BaseMap") is Texture2D b) sb.Append(" base " + b.name + " " + b.format);
        }
        Log(sb.ToString());
    }

    private static string PathOf(Transform t)
    {
        string p = t.name;
        for (Transform u = t.parent; u != null; u = u.parent) p = u.name + "/" + p;
        return p;
    }

    private static void Off_Directional(List<System.Action> undo)
    {
        LightmapsMode was = LightmapSettings.lightmapsMode;
        LightmapSettings.lightmapsMode = LightmapsMode.NonDirectional;
        undo.Add(() => LightmapSettings.lightmapsMode = was);
    }

    private static void On_ContributeGI(List<System.Action> undo)
    {
        var rs = FindObjectsByType<MeshRenderer>(FindObjectsSortMode.None);
        var was = new StaticEditorFlags[rs.Length];
        for (int i = 0; i < rs.Length; i++)
        {
            was[i] = GameObjectUtility.GetStaticEditorFlags(rs[i].gameObject);
            if (rs[i].lightmapIndex >= 0 && rs[i].lightmapIndex < 0xFFFE)
            {
                GameObjectUtility.SetStaticEditorFlags(rs[i].gameObject, was[i] | StaticEditorFlags.ContributeGI);
            }
        }
        undo.Add(() => { for (int i = 0; i < rs.Length; i++) if (rs[i] != null) GameObjectUtility.SetStaticEditorFlags(rs[i].gameObject, was[i]); });
    }

    private static void Off_Snow(List<System.Action> undo)
    {
        float a = Shader.GetGlobalFloat("_GillaSnowTexAmount"), w = Shader.GetGlobalFloat("_GillaSnowTexWalls");
        Shader.SetGlobalFloat("_GillaSnowTexAmount", 0f);
        Shader.SetGlobalFloat("_GillaSnowTexWalls", 0f);
        undo.Add(() => { Shader.SetGlobalFloat("_GillaSnowTexAmount", a); Shader.SetGlobalFloat("_GillaSnowTexWalls", w); });
    }

    private static void Off_Lightmaps(List<System.Action> undo)
    {
        var rs = FindObjectsByType<MeshRenderer>(FindObjectsSortMode.None);
        var idx = new int[rs.Length];
        for (int i = 0; i < rs.Length; i++) { idx[i] = rs[i].lightmapIndex; if (idx[i] >= 0 && idx[i] < 0xFFFE) rs[i].lightmapIndex = -1; }
        undo.Add(() => { for (int i = 0; i < rs.Length; i++) if (rs[i] != null && idx[i] >= 0 && idx[i] < 0xFFFE) rs[i].lightmapIndex = idx[i]; });
    }

    private static void Off_Masks(List<System.Action> undo)
    {
        LightmapData[] was = LightmapSettings.lightmaps;
        var now = new LightmapData[was.Length];
        for (int i = 0; i < was.Length; i++)
        {
            now[i] = new LightmapData { lightmapColor = was[i].lightmapColor, lightmapDir = was[i].lightmapDir, shadowMask = null };
        }
        LightmapSettings.lightmaps = now;
        var ls = FindObjectsByType<Light>(FindObjectsSortMode.None);
        var outs = new LightBakingOutput[ls.Length];
        for (int i = 0; i < ls.Length; i++)
        {
            outs[i] = ls[i].bakingOutput;
            if (outs[i].lightmapBakeType == LightmapBakeType.Mixed)
            {
                LightBakingOutput o = outs[i];
                o.occlusionMaskChannel = -1;
                o.probeOcclusionLightIndex = -1;
                ls[i].bakingOutput = o;
            }
        }
        undo.Add(() =>
        {
            LightmapSettings.lightmaps = was;
            for (int i = 0; i < ls.Length; i++) if (ls[i] != null) ls[i].bakingOutput = outs[i];
        });
    }

    private static void Off_LiveShadows(List<System.Action> undo)
    {
        var ls = FindObjectsByType<Light>(FindObjectsSortMode.None);
        var was = new LightShadows[ls.Length];
        for (int i = 0; i < ls.Length; i++) { was[i] = ls[i].shadows; ls[i].shadows = LightShadows.None; }
        undo.Add(() => { for (int i = 0; i < ls.Length; i++) if (ls[i] != null) ls[i].shadows = was[i]; });
    }
}
#endif
