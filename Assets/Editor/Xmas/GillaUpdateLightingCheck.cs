// ORIGINAL PROJECT ATTRIBUTION
// Project made by Tdiz (https://github.com/Tdiz-1). This notice must not be removed.
// Please preserve the original developer credits and attribution.
// This project contains substantial restoration, development,
// optimization, and implementation work by the credited developer.
// Future modifications and contributions should retain existing
// attribution and acknowledge the original work.

// Christmas update: checks GillaUpdateLighting (the update's own lightmaps, put on at Play/load) without changing
// anything: the table, the 24 lightmaps and the probes load, and how many of the update's lightmapped objects and
// lamps are found in Main (by name + position), with what's left over by area. Also says whether this platform
// static-batches (batched objects can't take a new lightmap placement in Play in the editor; the Quest build has it
// off). Menu: Gilla > Xmas > Lighting > Update Lightmaps: Check.   Batch: -executeMethod GillaUpdateLightingCheck.Run
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using Debug = UnityEngine.Debug;

public static class GillaUpdateLightingCheck
{
    private const string Tag = "[UpdateLightingCheck] ";

    [MenuItem("Gilla/Xmas/Lighting/Update Lightmaps: Check")]
    public static void Menu()
    {
        Scene s = SceneManager.GetActiveScene();
        if (s.name != GillaUpdateLighting.SceneName)
        {
            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
            EditorSceneManager.OpenScene("Assets/Scenes/Main.unity", OpenSceneMode.Single);
        }
        Check();
    }

    public static void Run()
    {
        EditorUtility.audioMasterMute = true;
        EditorSceneManager.OpenScene("Assets/Scenes/Main.unity", OpenSceneMode.Single);
        Check();
    }

    private static void Check()
    {
        int problems = 0;
        Stopwatch w = Stopwatch.StartNew();
        GillaUpdateLighting.Table t = GillaUpdateLighting.Table.Load();
        if (t == null)
        {
            Debug.LogError(Tag + "FAIL no table at Resources/" + GillaUpdateLighting.Folder + "/GillaUpdateLighting.bytes");
            return;
        }
        Debug.Log(Tag + "table: " + t.RendererCount + " lightmapped objects, " + t.LightCount + " lamps, " + t.Slots + " lightmaps, " + (t.Mode == (int)LightmapsMode.CombinedDirectional ? "directional" : "non-directional") + " (" + w.ElapsedMilliseconds + " ms)");

        long bytes = 0;
        var formats = new Dictionary<string, int>();
        for (int i = 0; i < t.Slots; i++)
        {
            foreach (string kind in new[] { "light", "dir" })
            {
                Texture2D tex = Resources.Load<Texture2D>(GillaUpdateLighting.Folder + "/Lightmap-" + i + "_comp_" + kind);
                if (tex == null) { Debug.LogError(Tag + "FAIL missing Lightmap-" + i + "_comp_" + kind); problems++; continue; }
                string f = kind + " " + tex.format + " " + tex.width + "x" + tex.height;
                formats[f] = formats.TryGetValue(f, out int n) ? n + 1 : 1;
                bytes += UnityEngine.Profiling.Profiler.GetRuntimeMemorySizeLong(tex);
            }
        }
        Debug.Log(Tag + "lightmaps: " + string.Join(", ", formats.Select(kv => kv.Value + " " + kv.Key)) + "; in memory here " + (bytes / 1048576.0).ToString("0.0") + " MB");

        w.Restart();
        LightProbes probes = Resources.Load<LightProbes>(GillaUpdateLighting.Folder + "/LightProbes");
        if (probes == null) { Debug.LogError(Tag + "FAIL the light probes don't load"); problems++; }
        else Debug.Log(Tag + "probes: " + probes.count + " probes, " + probes.cellCount + " cells, loaded in " + w.ElapsedMilliseconds + " ms");

        w.Restart();
        Scene scene = SceneManager.GetActiveScene();
        GillaUpdateLighting.Result r = GillaUpdateLighting.Match(scene, t);
        Debug.Log(Tag + "match: " + r.renderers.Length + " of " + t.RendererCount + " lightmapped objects found ("
            + (100.0 * r.renderers.Length / t.RendererCount).ToString("0.0") + "%; " + r.keptMesh + " of them keep their own lighting, their mesh here isn't the update's; " + r.meshChanged + " of those changed since the fit), "
            + r.others.Length + " of ours aren't in the update's lightmapped list: " + r.unlit.Length + " the update has unlit ("
            + r.unlitLit + " on a lightmap now, taken off in Play), " + r.own.Length + " not in the update (" + r.ownLit
            + " on a lightmap now, kept in Play); the table lists " + t.uName.Length + " unlit objects; lamps " + r.lights.Length + " of " + t.LightCount + " found (" + r.lightsBaked
            + " baked), " + r.otherLights.Length + " of ours not in the update (" + r.otherLights.Count(l => l.enabled && l.gameObject.activeInHierarchy)
            + " of those switched on); " + w.ElapsedMilliseconds + " ms");

        var changed = new List<string>();
        for (int i = 0; i < r.renderers.Length && changed.Count < 12; i++)
        {
            int e = r.entry[i];
            if (r.meshOk[i] || t.rLightmap[e] < 0) continue;
            MeshFilter mf = r.renderers[i].GetComponent<MeshFilter>();
            Mesh mesh = mf != null ? mf.sharedMesh : null;
            changed.Add(PathOf(r.renderers[i].transform) + " (now " + (mesh != null ? mesh.name + ", " + mesh.vertexCount + " vertices" : "no mesh")
                + "; fitted to " + t.Strings[t.rMeshName[e]] + ", " + t.rMeshVerts[e] + ")");
        }
        if (changed.Count > 0) Debug.Log(Tag + "mesh changed since the fit (these keep their own lighting): " + string.Join("; ", changed));
        var missing = new Dictionary<string, int>();
        for (int i = 0; i < t.RendererCount; i++)
        {
            if (r.rendererUsed[i]) continue;
            string a = Area(t.Strings[t.rPath[i]]);
            missing[a] = missing.TryGetValue(a, out int n) ? n + 1 : 1;
        }
        Debug.Log(Tag + "the update's objects not found here, by area: " + Top(missing));
        var ours = new Dictionary<string, int>();
        foreach (MeshRenderer m in r.own)
        {
            string a = Area(PathOf(m.transform));
            ours[a] = ours.TryGetValue(a, out int n) ? n + 1 : 1;
        }
        Debug.Log(Tag + "ours not in the update at all (keep their own lighting in Play), by area: " + Top(ours));
        var lampsMissing = new Dictionary<string, int>();
        for (int i = 0; i < t.LightCount; i++)
        {
            if (r.lightUsed[i]) continue;
            string a = Area(t.Strings[t.lPath[i]]);
            lampsMissing[a] = lampsMissing.TryGetValue(a, out int n) ? n + 1 : 1;
        }
        Debug.Log(Tag + "the update's lamps not found here, by area: " + Top(lampsMissing));

        string ps = File.ReadAllText("ProjectSettings/ProjectSettings.asset");
        Match android = Regex.Match(ps, @"m_BuildTarget: Android\s+m_StaticBatching: (\d)");
        Match standalone = Regex.Match(ps, @"m_BuildTarget: Standalone\s+m_StaticBatching: (\d)");
        Debug.Log(Tag + "static batching: Android " + (android.Success ? (android.Groups[1].Value == "1" ? "on" : "off") : "default (on)")
            + ", Windows " + (standalone.Success ? (standalone.Groups[1].Value == "1" ? "on" : "off") : "default (on)")
            + "; editor platform " + EditorUserBuildSettings.activeBuildTarget);

        if (r.renderers.Length < t.RendererCount * 0.9) { Debug.LogError(Tag + "FAIL under 90% of the update's lightmapped objects found"); problems++; }
        Debug.Log(Tag + "DONE " + problems + " problems");
    }

    private static string Area(string path)
    {
        string[] p = path.Split('/');
        return p.Length > 1 ? p[0] + "/" + p[1] : p[0];
    }

    private static string PathOf(Transform t)
    {
        string p = t.name;
        for (Transform up = t.parent; up != null; up = up.parent) p = up.name + "/" + p;
        return p;
    }

    private static string Top(Dictionary<string, int> d)
    {
        return d.Count == 0 ? "none" : string.Join(", ", d.OrderByDescending(kv => kv.Value).Take(14).Select(kv => kv.Key + " " + kv.Value));
    }
}
