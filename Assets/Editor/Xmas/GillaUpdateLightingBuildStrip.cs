// ORIGINAL PROJECT ATTRIBUTION
// Project made by Tdiz (https://github.com/Tdiz-1). This notice must not be removed.
// Please preserve the original developer credits and attribution.
// This project contains substantial restoration, development,
// optimization, and implementation work by the credited developer.
// Future modifications and contributions should retain existing
// attribution and acknowledge the original work.

// Christmas update: keeps the old Bakery lightmaps that nothing uses out of the build (Quest memory). With the update's
// lighting on (GillaUpdateLighting), most of Main's 66 Bakery lightmaps are never shown: only the objects that keep
// their own lighting (their mesh isn't the update's, or they aren't in the update) still use theirs. When Main is
// processed for a build, this finds those objects the same way GillaUpdateLighting does at runtime and empties the
// slots of every other lightmap in Bakery's storage on that built copy. The list keeps its length, so every index
// stays valid; Bakery's loader skips empty slots and GillaUpdateLighting then lights everything as before. Lightmaps
// nothing else references are then left out of the build. Two other lists name them on that copy and are emptied too:
// Bakery's editor-only per-sector copies of its lists (storage.sectors), and the scene's own lightmap list
// (LightmapSettings.lightmaps): Bakery's loader runs in the editor as well, so when the build opens Main that list
// already holds all 66, and the build saves the list as it is. With only the storage stripped, 65 of 66 still went in
// (the APK of 12-16 08:08 had all 69 in its scene list) and the game loaded every one of them. The dropped ones' slots
// there are blanked, not removed, so every object's lightmap index still points at the same slot (the kept ones'
// lighting is unchanged; GillaUpdateLighting relights the rest and warns if a kept object finds its slot empty).
// Main.unity, LightingData.asset, Bakery's data and the editor are not touched
// (a build never saves the scenes it processes), and Play in the editor isn't either (only the test below strips there).
// Off when GillaUpdateLighting is off or its table/lightmaps are missing (then Bakery's lighting is used, all of it).
// Not dropped: the 3 lightmaps and the old probes inside Unity's LightingData.asset (it also holds the reflection
// probes and ambient, so it's kept whole).
// Test (muted, offline, two Play runs, no save): -executeMethod GillaUpdateLightingBuildStrip.RunTest
using System;
using System.Collections.Generic;
using System.IO;
using System.Text.RegularExpressions;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

[InitializeOnLoad]
public class GillaUpdateLightingBuildStrip : IProcessSceneWithReport
{
    public static bool Enabled = true;
    public const string PlayKey = "GillaStripTest.strip";   // strip in Play too (the test only)
    private const string StepKey = "GillaStripTest.step";
    private const string DirKey = "GillaStripTest.dir";
    private const string StartedKey = "GillaStripTest.startedAt";
    private const string SummaryKey = "GillaStripTest.summary";
    private const string Tag = "[UpdateLightingStrip] ";

    public int callbackOrder { get { return 100; } }

    static GillaUpdateLightingBuildStrip()
    {
        EditorApplication.update += Watch;
    }

    public void OnProcessScene(Scene scene, BuildReport report)
    {
        if (!Enabled || !GillaUpdateLighting.On || scene.name != GillaUpdateLighting.SceneName)
        {
            return;
        }
        if (report == null && !SessionState.GetBool(PlayKey, false))
        {
            return;   // Play in the editor: left as it is
        }
        ftLightmapsStorage storage = FindStorage(scene);
        var bakery = new HashSet<Texture2D>();
        if (storage != null && storage.maps != null)
        {
            foreach (Texture2D t in storage.maps) if (t != null) bakery.Add(t);
        }
        LightmapData[] now = LightmapSettings.lightmaps;
        int already = 0;
        foreach (LightmapData d in now) if (d != null && d.lightmapColor != null && bakery.Contains(d.lightmapColor)) already++;
        HashSet<Texture2D> before = BakeryTextures(storage);
        string s = Strip(scene);
        if (report != null && storage != null && storage.sectors != null && storage.sectors.Count > 0)
        {
            // editor-only data (Bakery's sectors), but the build still packs the lightmaps it names: not on the built copy
            int sectors = storage.sectors.Count;
            storage.sectors.Clear();
            s += "; emptied Bakery's " + sectors + " editor-only sector lists on the built copy (they named every lightmap)";
        }
        if (report != null)
        {
            // the scene's own lightmap list: Bakery filled it when the build opened Main, and the build saves it as it is
            var dropped = new HashSet<Texture2D>(before);
            dropped.ExceptWith(BakeryTextures(storage));
            s += "; " + BlankDropped(dropped);
        }
        if (report == null && storage != null && already > 0)
        {
            // Play test only: in the editor Bakery has already loaded its lightmaps by now (a build has them too: see BlankDropped).
            // Load them again as a build would: the scene's own (Unity) lightmaps, then Bakery's loader on the stripped list.
            var unity = new List<LightmapData>();
            foreach (LightmapData d in now) if (d == null || d.lightmapColor == null || !bakery.Contains(d.lightmapColor)) unity.Add(d);
            LightmapSettings.lightmaps = unity.ToArray();
            ftLightmaps.RefreshScene(scene, storage, false, true, false);
            s += "; Bakery had already loaded " + already + " of its lightmaps (editor Play): reloaded from the stripped list after the scene's own "
                + unity.Count + ", now " + LightmapSettings.lightmaps.Length + " lightmaps";
        }
        Debug.Log(Tag + (report == null ? "(Play test) " : "") + s);
        if (report == null)
        {
            SessionState.SetString(SummaryKey, s);
        }
    }

    // every lightmap (colour, direction, mask) Bakery's storage still names
    private static HashSet<Texture2D> BakeryTextures(ftLightmapsStorage storage)
    {
        var all = new HashSet<Texture2D>();
        if (storage == null) return all;
        foreach (List<Texture2D> list in new[] { storage.maps, storage.dirMaps, storage.masks })
        {
            if (list == null) continue;
            foreach (Texture2D t in list) if (t != null) all.Add(t);
        }
        return all;
    }

    // blanks the slots of the scene's own lightmap list that hold a dropped lightmap (the list keeps its length, so
    // every object's lightmap index stays put); returns what it did
    private static string BlankDropped(HashSet<Texture2D> dropped)
    {
        LightmapData[] maps = LightmapSettings.lightmaps;
        int slots = 0, colour = 0;
        if (dropped.Count > 0)
        {
            for (int i = 0; i < maps.Length; i++)
            {
                LightmapData d = maps[i];
                if (d == null) continue;
                bool hit = false;
                if (d.lightmapColor != null && dropped.Contains(d.lightmapColor)) { d.lightmapColor = null; colour++; hit = true; }
                if (d.lightmapDir != null && dropped.Contains(d.lightmapDir)) { d.lightmapDir = null; hit = true; }
                if (d.shadowMask != null && dropped.Contains(d.shadowMask)) { d.shadowMask = null; hit = true; }
                if (hit) slots++;
            }
            if (slots > 0) LightmapSettings.lightmaps = maps;
        }
        int left = 0;
        foreach (LightmapData d in LightmapSettings.lightmaps) if (d != null && d.lightmapColor != null) left++;
        return "blanked " + slots + " of the " + maps.Length + " slots in the scene's own lightmap list (" + colour
            + " dropped lightmaps were in it: Bakery filled it when the build opened Main), " + left + " lightmaps left in it";
    }

    // empties the unused slots on this (processed, never saved) copy of the scene; returns what it did
    private static ftLightmapsStorage FindStorage(Scene scene)
    {
        foreach (GameObject root in scene.GetRootGameObjects())
        {
            ftLightmapsStorage storage = root.GetComponent<ftLightmapsStorage>();
            if (storage != null) return storage;
        }
        return null;
    }

    public static string Strip(Scene scene)
    {
        ftLightmapsStorage storage = FindStorage(scene);
        if (storage == null || storage.maps == null || storage.maps.Count == 0)
        {
            return "no Bakery lightmaps in " + scene.name + ": nothing to drop";
        }
        GillaUpdateLighting.Table t = GillaUpdateLighting.Table.Load();
        if (t == null || Resources.Load<Texture2D>(GillaUpdateLighting.Folder + "/Lightmap-0_comp_light") == null)
        {
            return "the update's lighting isn't there (table or lightmaps missing): all of Bakery's lightmaps kept";
        }
        GillaUpdateLighting.Result r = GillaUpdateLighting.Match(scene, t);
        var covered = new HashSet<Renderer>();
        var keep = new HashSet<Renderer>();
        for (int i = 0; i < r.renderers.Length; i++)
        {
            covered.Add(r.renderers[i]);
            if (!r.Placed(t, i)) keep.Add(r.renderers[i]);
        }
        foreach (MeshRenderer m in r.unlit) covered.Add(m);
        foreach (MeshRenderer m in r.own) { covered.Add(m); keep.Add(m); }

        int count = storage.maps.Count;
        bool[] used = new bool[count];
        int users = 0;
        int n = Math.Min(storage.bakedRenderers.Count, storage.bakedIDs.Count);
        for (int j = 0; j < n; j++)
        {
            Renderer br = storage.bakedRenderers[j];
            int id = storage.bakedIDs[j];
            if (br == null || id < 0 || id >= count) continue;
            // kept objects, and anything GillaUpdateLighting doesn't handle (not a MeshRenderer it sees), keep their map
            if (keep.Contains(br) || !covered.Contains(br))
            {
                if (!used[id]) users++;
                used[id] = true;
            }
        }

        long droppedBytes = 0, keptBytes = 0;
        int dropped = 0, kept = 0;
        var names = new List<string>();
        var formats = new Dictionary<string, int>();
        for (int k = 0; k < count; k++)
        {
            Texture2D tex = storage.maps[k];
            if (tex == null) continue;
            string format;
            long b = AndroidBytes(tex, out format);
            formats[format] = formats.TryGetValue(format, out int c) ? c + 1 : 1;
            if (used[k])
            {
                kept++;
                keptBytes += b;
                continue;
            }
            dropped++;
            droppedBytes += b;
            names.Add(Regex.Replace(tex.name, "^Main_LMA?|_final$", ""));
            storage.maps[k] = null;
            if (storage.masks != null && storage.masks.Count > k) storage.masks[k] = null;
            if (storage.dirMaps != null && storage.dirMaps.Count > k) storage.dirMaps[k] = null;
        }
        var fm = new List<string>();
        foreach (var kv in formats) fm.Add(kv.Value + " " + kv.Key);
        return "dropped " + dropped + " of " + count + " Bakery lightmaps (about " + (droppedBytes / 1048576.0).ToString("0.0")
            + " MB on Android) that nothing uses with the update's lighting; kept " + kept + " (" + (keptBytes / 1048576.0).ToString("0.0")
            + " MB) for the " + keep.Count + " objects that keep their own lighting; Android formats: " + string.Join(", ", fm)
            + "; dropped: LMA" + string.Join(" ", names);
    }

    // the memory the texture takes on Android (its import settings for that platform), mips included
    public static long AndroidBytes(Texture2D tex, out string format)
    {
        var imp = AssetImporter.GetAtPath(AssetDatabase.GetAssetPath(tex)) as TextureImporter;
        if (imp == null)
        {
            format = tex.format.ToString();
            return UnityEngine.Profiling.Profiler.GetRuntimeMemorySizeLong(tex);
        }
        TextureImporterPlatformSettings ps = imp.GetPlatformTextureSettings("Android");
        int max = ps.overridden ? ps.maxTextureSize : imp.maxTextureSize;
        TextureImporterFormat f = ps.overridden && ps.format != TextureImporterFormat.Automatic ? ps.format : imp.GetAutomaticFormat("Android");
        imp.GetSourceTextureWidthAndHeight(out int w, out int h);
        while (w > max || h > max)
        {
            w = Math.Max(1, w / 2);
            h = Math.Max(1, h / 2);
        }
        format = f + " " + w + "x" + h;
        return Bytes(f, w, h, imp.mipmapEnabled);
    }

    private static long Bytes(TextureImporterFormat f, int w, int h, bool mips)
    {
        string n = f.ToString();
        int bx = 1, by = 1, bb = 4;
        Match astc = Regex.Match(n, @"ASTC.*?(\d+)x(\d+)");
        if (astc.Success) { bx = int.Parse(astc.Groups[1].Value); by = int.Parse(astc.Groups[2].Value); bb = 16; }
        else if (n.StartsWith("ETC2_RGBA8") || n == "DXT5" || n.StartsWith("BC7") || n.StartsWith("BC6H") || n.StartsWith("BC5") || n.StartsWith("EAC_RG")) { bx = 4; by = 4; bb = 16; }
        else if (n.StartsWith("ETC") || n == "DXT1" || n.StartsWith("BC4") || n.StartsWith("EAC_R")) { bx = 4; by = 4; bb = 8; }
        else if (n == "RGBAFloat") bb = 16;
        else if (n == "RGBAHalf") bb = 8;
        else if (n == "RGB24") bb = 3;
        else if (n == "RGB16" || n == "RGBA16" || n == "ARGB16" || n == "RHalf" || n == "R16") bb = 2;
        else if (n == "Alpha8" || n == "R8") bb = 1;
        long total = 0;
        while (true)
        {
            total += (long)((w + bx - 1) / bx) * ((h + by - 1) / by) * bb;
            if (!mips || (w == 1 && h == 1)) break;
            w = Math.Max(1, w / 2);
            h = Math.Max(1, h / 2);
        }
        return total;
    }

    // ---- test: Play without and with the strip, compare every renderer's lightmap --------------------------------

    public static void RunTest()
    {
        EditorUtility.audioMasterMute = true;
        string root = "TestRecordings/UpdateLightingStrip";
        string[] args = Environment.GetCommandLineArgs();
        for (int i = 0; i < args.Length - 1; i++)
        {
            if (args[i] == "-gillaStripOut") root = args[i + 1];
        }
        string dir = Path.GetFullPath(root);
        Directory.CreateDirectory(dir);
        SessionState.SetString(DirKey, dir);
        SessionState.SetString(SummaryKey, "");
        Play(1);
    }
    // Play starts on an empty scene and Main is loaded into it (as the game does on Quest), so the lightmaps Unity and
    // Bakery load come from Main alone; opening Main and pressing Play would keep the ones loaded in edit mode

    private static void Play(int step)
    {
        EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
        SessionState.SetInt(StepKey, step);
        SessionState.SetBool(PlayKey, step == 2);
        SessionState.SetString(GillaUpdateLightingStripTest.OutKey, Path.Combine(SessionState.GetString(DirKey, ""), step == 1 ? "plain.txt" : "stripped.txt"));
        SessionState.SetBool(GillaUpdateLightingStripTest.RunKey, true);
        SessionState.SetBool(GillaUpdateLightingStripTest.DoneKey, false);
        SessionState.SetFloat(StartedKey, (float)EditorApplication.timeSinceStartup);
        EditorApplication.EnterPlaymode();
    }

    private static void Watch()
    {
        int step = SessionState.GetInt(StepKey, 0);
        if (step == 0) return;
        if (EditorApplication.timeSinceStartup - SessionState.GetFloat(StartedKey, 0f) > 600)
        {
            Debug.LogError(Tag + "TEST FAIL took too long");
            Finish(1);
            return;
        }
        if (!SessionState.GetBool(GillaUpdateLightingStripTest.DoneKey, false) || EditorApplication.isPlayingOrWillChangePlaymode) return;
        SessionState.SetBool(GillaUpdateLightingStripTest.DoneKey, false);
        if (step == 1)
        {
            SessionState.SetInt(StepKey, -1);
            EditorApplication.delayCall += () => Play(2);
            return;
        }
        if (step == 2)
        {
            Finish(Compare());
        }
    }

    private static void Finish(int problems)
    {
        SessionState.SetInt(StepKey, 0);
        SessionState.SetBool(PlayKey, false);
        SessionState.SetBool(GillaUpdateLightingStripTest.RunKey, false);
        if (EditorApplication.isPlaying) EditorApplication.ExitPlaymode();
        Debug.Log(Tag + "TEST DONE " + problems + " problems (nothing saved)");
        if (Application.isBatchMode) EditorApplication.Exit(problems == 0 ? 0 : 1);
    }

    private static int Loaded(string report)
    {
        Match m = Regex.Match(report, @"old lightmaps loaded at start: (\d+)");
        return m.Success ? int.Parse(m.Groups[1].Value) : -1;
    }

    private static int Compare()
    {
        int problems = 0;
        string dir = SessionState.GetString(DirKey, "");
        string summary = SessionState.GetString(SummaryKey, "");
        if (string.IsNullOrEmpty(summary)) { Debug.LogError(Tag + "TEST FAIL the strip didn't run in the second Play"); problems++; }
        else Debug.Log(Tag + "TEST strip: " + summary);
        string[] a = File.ReadAllLines(Path.Combine(dir, "plain.txt"));
        string[] b = File.ReadAllLines(Path.Combine(dir, "stripped.txt"));
        Debug.Log(Tag + "TEST plain:    " + a[0].Substring(a[0].IndexOf("old lightmaps loaded") >= 0 ? a[0].IndexOf("old lightmaps loaded") : 0) + " | " + a[1]);
        Debug.Log(Tag + "TEST stripped: " + b[0].Substring(b[0].IndexOf("old lightmaps loaded") >= 0 ? b[0].IndexOf("old lightmaps loaded") : 0) + " | " + b[1]);
        var ra = new List<string>(); var rb = new List<string>(); var ma = new List<string>(); var mb = new List<string>();
        foreach (string l in a) { if (l.StartsWith("r ")) ra.Add(l); else if (l.StartsWith("map ")) ma.Add(l); }
        foreach (string l in b) { if (l.StartsWith("r ")) rb.Add(l); else if (l.StartsWith("map ")) mb.Add(l); }
        int diff = 0, lit = 0, oldLit = 0;
        var first = new List<string>();
        for (int i = 0; i < Math.Min(ra.Count, rb.Count); i++)
        {
            string[] pa = ra[i].Split(' ');
            if (pa.Length > 4 && pa[4] != "-") { lit++; if (int.Parse(pa[2]) >= 24) oldLit++; }   // after the update's 24: old ones kept
            if (ra[i] == rb[i]) continue;
            diff++;
            if (first.Count < 8) first.Add(ra[i] + "  ->  " + rb[i]);
        }
        int mapDiff = 0;
        for (int i = 0; i < Math.Max(ma.Count, mb.Count); i++)
        {
            if (i >= ma.Count || i >= mb.Count || ma[i] != mb[i]) mapDiff++;
        }
        Debug.Log(Tag + "TEST renderers: " + ra.Count + " / " + rb.Count + ", lit " + lit + " (" + oldLit + " on an old lightmap); differing " + diff
            + "; lightmap list entries differing " + mapDiff + " of " + ma.Count + (first.Count > 0 ? "\n" + string.Join("\n", first) : ""));
        if (ra.Count != rb.Count || diff > 0 || mapDiff > 0) { Debug.LogError(Tag + "TEST FAIL the stripped Play isn't lit the same"); problems++; }
        if (b[0].Contains("WARNING")) { Debug.LogError(Tag + "TEST FAIL objects lost their old lightmap"); problems++; }
        int la = Loaded(a[0]), lb = Loaded(b[0]);
        Debug.Log(Tag + "TEST old lightmaps loaded when Main started: " + la + " without the strip, " + lb + " with it");
        if (la < 0 || lb < 0 || lb >= la) { Debug.LogError(Tag + "TEST FAIL the strip didn't stop any old lightmap loading"); problems++; }
        return problems;
    }
}
