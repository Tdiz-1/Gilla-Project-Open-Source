// ORIGINAL PROJECT ATTRIBUTION
// Project made by Tdiz (https://github.com/Tdiz-1). This notice must not be removed.
// Please preserve the original developer credits and attribution.
// This project contains substantial restoration, development,
// optimization, and implementation work by the credited developer.
// Future modifications and contributions should retain existing
// attribution and acknowledge the original work.

// Christmas update: the update's own baked lighting in the Scene view too, not only in Play (GillaUpdateLighting does
// Play and the headset). When Main is open in the editor (not playing), this applies the same lighting the same way:
// the update's lightmaps and probes, each found object on its patch, the update's baked lamps marked baked, the rest
// as GillaUpdateLighting describes. It's a preview only: nothing is written to the scene. Before every save the
// scene's own (Bakery) values are put back, and after the save the preview goes on again, so Main.unity on disk keeps
// Bakery's lighting. Only values that still hold the preview's are put back; anything you or Bakery changed since
// stays as you left it.
// It steps aside for Play (Play applies its own at load), for script reloads, and for any bake (Bakery's or Unity's):
// after a bake it starts again from the fresh result. Bakery puts its own non-directional mode back on hierarchy
// changes and its lightmaps back now and then; this puts the update's back (checked twice a second).
// Never in batch mode, so batch tools that open and save Main (map sync, checks) see the scene's own lighting.
// Menu: Gilla/Xmas/Lighting/Update Lightmaps in Scene View (on by default; the choice is kept per machine).
// Note: an object duplicated while the preview is on copies the update's lightmap placement.
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Reflection;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using Debug = UnityEngine.Debug;

[InitializeOnLoad]
public static class GillaUpdateLightingSceneView
{
    private const string Tag = "[UpdateLightingSceneView] ";
    private const string PrefKey = "Gilla.UpdateLighting.SceneView";
    private const string MenuPath = "Gilla/Xmas/Lighting/Update Lightmaps in Scene View";
    // the update's probes in the Scene view too (objects the update doesn't lightmap are lit by them)
    public static bool ProbesInSceneView = true;

    private static Preview current;
    private static int waitUpdates;
    private static double nextCheck;
    private static bool baking;

    public static bool Enabled
    {
        get { return EditorPrefs.GetBool(PrefKey, true); }
        set { EditorPrefs.SetBool(PrefKey, value); }
    }

    static GillaUpdateLightingSceneView()
    {
        if (Application.isBatchMode)
        {
            return;
        }
        EditorSceneManager.sceneOpened += (scene, mode) => Schedule();
        EditorSceneManager.sceneClosing += (scene, removing) => { if (current != null && current.scene == scene) Stop(); };
        EditorSceneManager.sceneSaving += (scene, path) => { if (current != null && current.scene == scene) current.Restore(); };
        EditorSceneManager.sceneSaved += scene => { if (current != null && current.scene == scene && !baking) current.Apply(); };
        EditorApplication.playModeStateChanged += PlayMode;
        AssemblyReloadEvents.beforeAssemblyReload += Stop;
        EditorApplication.hierarchyChanged += () => { if (current != null) EditorApplication.delayCall += KeepMode; };
        EditorApplication.update += Tick;
        Lightmapping.bakeStarted += BakeStarted;
        Lightmapping.bakeCompleted += BakeDone;
        HookBakery();
        Schedule();
    }

    [MenuItem(MenuPath, false, 20)]
    private static void Toggle()
    {
        Enabled = !Enabled;
        baking = false;
        if (Enabled)
        {
            Schedule();
        }
        else
        {
            Stop();
            Debug.Log(Tag + "off: the Scene view shows the scene's own (Bakery) lighting");
        }
    }

    [MenuItem(MenuPath, true)]
    private static bool ToggleValidate()
    {
        Menu.SetChecked(MenuPath, Enabled);
        return !EditorApplication.isPlaying;
    }

    private static void PlayMode(PlayModeStateChange change)
    {
        if (change == PlayModeStateChange.ExitingEditMode)
        {
            Stop();   // Play starts from the scene as it is on disk; GillaUpdateLighting applies at load
        }
        else if (change == PlayModeStateChange.EnteredEditMode)
        {
            Schedule();
        }
    }

    private static void BakeStarted()
    {
        baking = true;
        Stop();
    }

    private static void BakeDone()
    {
        baking = false;
        Schedule();
    }

    // Bakery's own bake events (its editor assembly is looked up by name, so there's no hard dependency on it)
    private static void HookBakery()
    {
        foreach (Assembly a in AppDomain.CurrentDomain.GetAssemblies())
        {
            Type t = a.GetType("ftRenderLightmap", false);
            if (t == null)
            {
                continue;
            }
            EventInfo pre = t.GetEvent("OnPreFullRender", BindingFlags.Public | BindingFlags.Static);
            EventInfo done = t.GetEvent("OnFinishedFullRender", BindingFlags.Public | BindingFlags.Static);
            if (pre != null && pre.EventHandlerType == typeof(EventHandler))
            {
                pre.AddEventHandler(null, new EventHandler((o, e) => BakeStarted()));
            }
            if (done != null && done.EventHandlerType == typeof(EventHandler))
            {
                done.AddEventHandler(null, new EventHandler((o, e) => BakeDone()));
            }
            return;
        }
    }

    private static void Schedule()
    {
        waitUpdates = 3;   // after Bakery's edit-mode Start, which comes an update after the scene opens
    }

    private static void KeepMode()
    {
        if (current != null && current.applied)
        {
            current.session.KeepMode();
        }
    }

    private static void Tick()
    {
        if (!Enabled || baking || EditorApplication.isPlayingOrWillChangePlaymode || EditorApplication.isCompiling)
        {
            return;
        }
        if (waitUpdates > 0)
        {
            if (--waitUpdates == 0)
            {
                Refresh();
            }
            return;
        }
        if (current == null || !current.applied)
        {
            return;
        }
        if (!current.scene.isLoaded)
        {
            current = null;
            return;
        }
        current.session.KeepMode();
        if (EditorApplication.timeSinceStartup < nextCheck)
        {
            return;
        }
        nextCheck = EditorApplication.timeSinceStartup + 0.5;
        if (!current.MapsOurs())
        {
            Refresh();   // the scene's own lightmaps were put back (Bakery refresh, new bake): start again from them
        }
    }

    // start (or start again) on the loaded Main scene
    private static void Refresh()
    {
        Stop();
        Scene main = default(Scene);
        for (int i = 0; i < SceneManager.sceneCount; i++)
        {
            Scene s = SceneManager.GetSceneAt(i);
            if (s.isLoaded && s.name == GillaUpdateLighting.SceneName)
            {
                main = s;
            }
        }
        if (!main.IsValid())
        {
            return;
        }
        Stopwatch w = Stopwatch.StartNew();
        current = Preview.Start(main, ProbesInSceneView);
        if (current != null)
        {
            Debug.Log(Tag + "Scene view: " + current.session.Describe() + "; " + w.ElapsedMilliseconds + " ms (preview only, not saved; menu Gilla/Xmas/Lighting to turn off)");
        }
    }

    private static void Stop()
    {
        if (current != null)
        {
            current.Restore();
            current = null;
        }
    }

    private static bool Same(LightBakingOutput a, LightBakingOutput b)
    {
        return a.probeOcclusionLightIndex == b.probeOcclusionLightIndex && a.occlusionMaskChannel == b.occlusionMaskChannel
            && a.lightmapBakeType == b.lightmapBakeType && a.mixedLightingMode == b.mixedLightingMode && a.isBaked == b.isBaked;
    }

    // the preview on one scene: what each touched object had before (the scene's own) and what the preview set
    public sealed class Preview
    {
        public Scene scene;
        public GillaUpdateLighting.Session session;
        public bool applied;
        private MeshRenderer[] rs;
        private int[] ownIndex, setIndex;
        private Vector4[] ownSt, setSt;
        private Light[] ls;
        private LightBakingOutput[] ownOut, setOut;
        private LightmapData[] ownMaps;
        private LightmapsMode ownMode;
        private LightProbes ownProbes;

        public static Preview Start(Scene scene, bool withProbes)
        {
            GillaUpdateLighting.Session s = GillaUpdateLighting.Session.Begin(scene, withProbes);
            if (s == null)
            {
                return null;
            }
            Preview p = new Preview();
            p.scene = scene;
            p.session = s;
            HashSet<MeshRenderer> seen = new HashSet<MeshRenderer>();
            List<MeshRenderer> list = new List<MeshRenderer>();
            foreach (MeshRenderer[] group in new[] { s.result.renderers, s.result.unlit, s.result.kept })
            {
                foreach (MeshRenderer r in group)
                {
                    if (r != null && seen.Add(r))
                    {
                        list.Add(r);
                    }
                }
            }
            p.rs = list.ToArray();
            p.ownIndex = new int[p.rs.Length];
            p.ownSt = new Vector4[p.rs.Length];
            p.setIndex = new int[p.rs.Length];
            p.setSt = new Vector4[p.rs.Length];
            for (int i = 0; i < p.rs.Length; i++)
            {
                p.ownIndex[i] = p.rs[i].lightmapIndex;
                p.ownSt[i] = p.rs[i].lightmapScaleOffset;
            }
            p.ls = s.result.lights;
            p.ownOut = new LightBakingOutput[p.ls.Length];
            p.setOut = new LightBakingOutput[p.ls.Length];
            for (int i = 0; i < p.ls.Length; i++)
            {
                if (p.ls[i] != null)
                {
                    p.ownOut[i] = p.ls[i].bakingOutput;
                }
            }
            p.ownMaps = LightmapSettings.lightmaps;
            p.ownMode = LightmapSettings.lightmapsMode;
            p.ownProbes = LightmapSettings.lightProbes;
            p.Apply();
            return p;
        }

        public bool MapsOurs()
        {
            LightmapData[] now = LightmapSettings.lightmaps;
            return now.Length == session.maps.Length && now.Length > 0 && now[0].lightmapColor == session.maps[0].lightmapColor;
        }

        public void Apply()
        {
            session.Apply();
            for (int i = 0; i < rs.Length; i++)
            {
                if (rs[i] != null)
                {
                    setIndex[i] = rs[i].lightmapIndex;
                    setSt[i] = rs[i].lightmapScaleOffset;
                }
            }
            for (int i = 0; i < ls.Length; i++)
            {
                if (ls[i] != null)
                {
                    setOut[i] = ls[i].bakingOutput;
                }
            }
            applied = true;
            SceneView.RepaintAll();
        }

        // the scene's own values back, on every object that still has the preview's
        public void Restore()
        {
            if (!applied)
            {
                return;
            }
            for (int i = 0; i < rs.Length; i++)
            {
                MeshRenderer r = rs[i];
                if (r == null || r.lightmapIndex != setIndex[i] || r.lightmapScaleOffset != setSt[i])
                {
                    continue;
                }
                r.lightmapIndex = ownIndex[i];
                r.lightmapScaleOffset = ownSt[i];
            }
            for (int i = 0; i < ls.Length; i++)
            {
                Light l = ls[i];
                if (l != null && Same(l.bakingOutput, setOut[i]))
                {
                    l.bakingOutput = ownOut[i];
                }
            }
            if (MapsOurs())
            {
                LightmapSettings.lightmaps = ownMaps;
                LightmapSettings.lightmapsMode = ownMode;
            }
            if (session.probes != null && LightmapSettings.lightProbes == session.probes)
            {
                LightmapSettings.lightProbes = ownProbes;
            }
            applied = false;
            SceneView.RepaintAll();
        }

        // how many touched objects differ from the scene's own values right now (0 after Restore)
        public int Differences()
        {
            int n = 0;
            for (int i = 0; i < rs.Length; i++)
            {
                if (rs[i] != null && (rs[i].lightmapIndex != ownIndex[i] || rs[i].lightmapScaleOffset != ownSt[i]))
                {
                    n++;
                }
            }
            for (int i = 0; i < ls.Length; i++)
            {
                if (ls[i] != null && !Same(ls[i].bakingOutput, ownOut[i]))
                {
                    n++;
                }
            }
            return n;
        }
    }

    // Batch test (opens Main, never saves it): -executeMethod GillaUpdateLightingSceneView.Test
    public static void Test()
    {
        int problems = 0;
        Scene scene = EditorSceneManager.OpenScene("Assets/Scenes/Main.unity", OpenSceneMode.Single);
        UnityEngine.Object lda = Lightmapping.lightingDataAsset;
        LightProbes probesBefore = LightmapSettings.lightProbes;
        int mapsBefore = LightmapSettings.lightmaps.Length;
        LightmapsMode modeBefore = LightmapSettings.lightmapsMode;
        Debug.Log(Tag + "TEST before: " + mapsBefore + " lightmaps, mode " + modeBefore + ", probes " + (probesBefore != null ? probesBefore.count : 0)
            + "; scene dirty " + scene.isDirty + ", lighting data dirty " + (lda != null && EditorUtility.IsDirty(lda)));

        Stopwatch w = Stopwatch.StartNew();
        Preview p = Preview.Start(scene, ProbesInSceneView);
        if (p == null)
        {
            Debug.LogError(Tag + "TEST FAIL the preview didn't start");
            EditorApplication.Exit(1);
            return;
        }
        Debug.Log(Tag + "TEST on: " + p.session.Describe() + "; " + w.ElapsedMilliseconds + " ms");
        Debug.Log(Tag + "TEST on: " + LightmapSettings.lightmaps.Length + " lightmaps, mode " + LightmapSettings.lightmapsMode + ", probes "
            + (LightmapSettings.lightProbes != null ? LightmapSettings.lightProbes.count : 0) + "; objects changed " + p.Differences()
            + "; scene dirty " + scene.isDirty + ", lighting data dirty " + (lda != null && EditorUtility.IsDirty(lda))
            + ", old probes dirty " + (probesBefore != null && EditorUtility.IsDirty(probesBefore)));
        if (!p.MapsOurs()) { Debug.LogError(Tag + "TEST FAIL the update's lightmaps aren't on"); problems++; }
        if (scene.isDirty) { Debug.LogWarning(Tag + "TEST note: the preview marks the scene modified"); }
        if (lda != null && EditorUtility.IsDirty(lda)) { Debug.LogError(Tag + "TEST FAIL the scene's lighting data asset is marked modified"); problems++; }

        // Bakery's hierarchy hook puts non-directional back: the preview's check puts the update's mode back
        LightmapSettings.lightmapsMode = LightmapsMode.NonDirectional;
        p.session.KeepMode();
        if (LightmapSettings.lightmapsMode != (LightmapsMode)p.session.table.Mode) { Debug.LogError(Tag + "TEST FAIL mode not kept"); problems++; }

        // what a save does: restore, (write), apply again
        p.Restore();
        int diff = p.Differences();
        bool back = LightmapSettings.lightmaps.Length == mapsBefore && LightmapSettings.lightmapsMode == modeBefore && LightmapSettings.lightProbes == probesBefore;
        Debug.Log(Tag + "TEST restored: objects still different " + diff + ", lightmaps/mode/probes back " + back);
        if (diff != 0 || !back) { Debug.LogError(Tag + "TEST FAIL restore didn't put the scene's own lighting back"); problems++; }

        // a real save (a copy in Temp, never Main.unity) with the save hooks, compared with Main.unity on disk
        p.Apply();
        EditorSceneManager.SceneSavingCallback saving = (s, path) => { if (s == scene) p.Restore(); };
        EditorSceneManager.SceneSavedCallback saved = s => { if (s == scene) p.Apply(); };
        EditorSceneManager.sceneSaving += saving;
        EditorSceneManager.sceneSaved += saved;
        string copy = "Temp/GillaSceneViewSaveTest.unity";
        try
        {
            bool ok = EditorSceneManager.SaveScene(scene, copy, true);
            Debug.Log(Tag + "TEST saved a copy: " + ok + "; preview on again after the save " + p.MapsOurs());
            if (ok)
            {
                string[] a = System.IO.File.ReadAllLines("Assets/Scenes/Main.unity");
                string[] b = System.IO.File.ReadAllLines(copy);
                int lines = 0, lm = 0;
                List<string> first = new List<string>();
                for (int i = 0; i < Math.Min(a.Length, b.Length); i++)
                {
                    if (a[i] == b[i]) continue;
                    lines++;
                    if (a[i].Contains("m_Lightmap") || a[i].Contains("m_BakingOutput") || a[i].Contains("isBaked") || a[i].Contains("lightmapBakeType")) lm++;
                    if (first.Count < 6) first.Add(i + 1 + ": " + a[i].Trim() + " -> " + b[i].Trim());
                }
                Debug.Log(Tag + "TEST copy vs Main.unity: " + a.Length + " / " + b.Length + " lines, " + lines + " differ (" + lm + " lighting lines)"
                    + (first.Count > 0 ? ": " + string.Join(" | ", first) : ""));
                if (lm > 0) { Debug.LogError(Tag + "TEST FAIL the saved scene has the preview's lighting in it"); problems++; }
                System.IO.File.Delete(copy);
            }
        }
        catch (Exception ex)
        {
            Debug.LogWarning(Tag + "TEST couldn't save a copy: " + ex.Message);
        }
        EditorSceneManager.sceneSaving -= saving;
        EditorSceneManager.sceneSaved -= saved;
        p.Restore();
        Debug.Log(Tag + "TEST DONE " + problems + " problems (Main.unity not saved)");
        EditorApplication.Exit(problems == 0 ? 0 : 1);
    }
}
