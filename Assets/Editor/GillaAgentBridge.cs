// ORIGINAL PROJECT ATTRIBUTION
// Please preserve the original developer credits and attribution.
// This project contains substantial restoration, development,
// optimization, and implementation work by the credited developer.
// Future modifications and contributions should retain existing
// attribution and acknowledge the original work.

// A small bridge so the import tool (Claude, working outside Unity) can drive the open editor while the
// restore is being done: it reads commands from Temp/GillaBridge/cmd.txt and writes what happened to
// Temp/GillaBridge/out_<id>.txt. It does nothing unless Temp/GillaBridge/enabled exists (delete that file,
// or this script, to switch it off; Temp/ is cleared when Unity closes anyway).
// Commands, one a line after the id line:
//   refresh            import changed files (and compile)
//   menu <path>        run a menu item
//   play <seconds>     enter Play mode, stop after that long; the console during it goes to the out file
//   save               back up Main.unity to Temp/GillaBridge, then save the open scenes
//   open <scene path>  open a scene (asks nothing: unsaved changes in the open one are kept by saving it first only if "save" ran)
using System;
using System.IO;
using System.Linq;
using System.Text;
using UnityEditor;
using UnityEditor.Compilation;
using UnityEditor.SceneManagement;
using UnityEngine;

[InitializeOnLoad]
public static class GillaAgentBridge
{
    private const string Dir = "Temp/GillaBridge";

    // An object's place in the scene (its parents' names and its own, slash between).
    private static string PathOf(Transform t)
    {
        string s = t != null ? t.name : "";
        for (Transform p = t != null ? t.parent : null; p != null; p = p.parent) s = p.name + "/" + s;
        return s;
    }
    private static double nextTick;

    static GillaAgentBridge()
    {
        EditorApplication.update += Tick;
        Application.logMessageReceivedThreaded += OnLog;
        CompilationPipeline.assemblyCompilationFinished += OnCompiled;
        EditorApplication.playModeStateChanged += OnPlayMode;
    }

    private static bool On { get { return File.Exists(Path.Combine(Dir, "enabled")); } }

    private static void Append(string file, string text)
    {
        try { Directory.CreateDirectory(Dir); File.AppendAllText(Path.Combine(Dir, file), text); } catch (Exception) { }
    }

    private static void OnLog(string msg, string stack, LogType type)
    {
        if (!On) return;
        string line = "[" + DateTime.Now.ToString("HH:mm:ss") + "] " + type + ": " + msg +
                      (type == LogType.Error || type == LogType.Exception ? "\n" + stack : "") + "\n";
        Append("console.txt", line);
        string playId = SessionState.GetString("GillaBridge.playId", "");
        if (playId != "") Append("out_" + playId + ".txt", line);
    }

    private static void OnCompiled(string assembly, CompilerMessage[] messages)
    {
        if (!On) return;
        var sb = new StringBuilder();
        int errors = messages.Count(m => m.type == CompilerMessageType.Error);
        sb.AppendLine("[" + DateTime.Now.ToString("HH:mm:ss") + "] " + Path.GetFileName(assembly) + ": " + errors + " errors");
        foreach (CompilerMessage m in messages.Where(m => m.type == CompilerMessageType.Error).Take(80))
            sb.AppendLine("  " + m.message);
        Append("compile.txt", sb.ToString());
    }

    private static void OnPlayMode(PlayModeStateChange s)
    {
        if (!On) return;
        string playId = SessionState.GetString("GillaBridge.playId", "");
        if (playId == "") return;
        Append("out_" + playId + ".txt", "== " + s + "\n");
        if (s == PlayModeStateChange.EnteredEditMode || s == PlayModeStateChange.EnteredPlayMode)
        {
            staticAt = null;
            killTestStarted = false;
        }
        if (s == PlayModeStateChange.EnteredEditMode)
        {
            SessionState.SetString("GillaBridge.playId", "");
            Append("out_" + playId + ".txt", "== done\n");
        }
    }

    // Play mode: where each watched object is, if its controller is on and grounded, and what's under it.
    // "statics": every lightmapped (Contribute GI) renderer's place at the start; any that moves is told once.
    private static System.Collections.Generic.Dictionary<Renderer, Vector3> staticAt;
    private static System.Collections.Generic.HashSet<Renderer> toldMoved;

    private static int staticWait;
    private static bool killTestStarted;

    private static void WatchStatics()
    {
        if (staticAt == null && ++staticWait < 6) return;   // a few seconds in: places switched on, settled
        if (staticAt == null)
        {
            staticWait = 0;
            staticAt = new System.Collections.Generic.Dictionary<Renderer, Vector3>();
            toldMoved = new System.Collections.Generic.HashSet<Renderer>();
            foreach (Renderer r in UnityEngine.Object.FindObjectsByType<Renderer>(FindObjectsInactive.Exclude, FindObjectsSortMode.None))
                if ((GameObjectUtility.GetStaticEditorFlags(r.gameObject) & StaticEditorFlags.ContributeGI) != 0) staticAt[r] = r.transform.position;
            Debug.Log("[Watch] watching " + staticAt.Count + " lightmapped renderers for movement");
            return;
        }
        int moved = 0;
        foreach (var kv in staticAt)
        {
            if (kv.Key == null || toldMoved.Contains(kv.Key)) continue;
            if ((kv.Key.transform.position - kv.Value).sqrMagnitude > 0.0004f)
            {
                toldMoved.Add(kv.Key);
                if (++moved <= 20) Debug.Log("[Watch] STATIC MOVED: " + PathOf(kv.Key.transform) + " by " + (kv.Key.transform.position - kv.Value).magnitude.ToString("F2") + " m");
            }
        }
    }

    private static void Watch(string part)
    {
        GillaCaveSwitch.Held = SessionState.GetBool("GillaBridge.cave", false);
        if (part == "statics") { WatchStatics(); return; }
        if (part == "monsters" || part == "respawn" || part == "props" || part == "names" || part == "ore" || part == "sawlag")
        {
            GillaMonsterKillTest.Run = part;
            if (UnityEngine.Object.FindAnyObjectByType<GillaMonsterKillTest>() == null && !killTestStarted)
            {
                killTestStarted = true;
                new GameObject("GillaMonsterKillTest").AddComponent<GillaMonsterKillTest>();
            }
            return;
        }
        var sb = new StringBuilder();
        foreach (CharacterController cc in UnityEngine.Object.FindObjectsByType<CharacterController>(FindObjectsInactive.Include, FindObjectsSortMode.None))
        {
            if (cc == null || !cc.name.Contains(part)) continue;
            Vector3 p = cc.transform.position;
            RaycastHit hit;
            string under = Physics.Raycast(p + Vector3.up * 1f, Vector3.down, out hit, 6f, ~0, QueryTriggerInteraction.Ignore)
                ? PathOf(hit.collider.transform) + " y " + hit.point.y.ToString("F2") : "nothing within 5 m";
            sb.Append("[Watch] ").Append(cc.name).Append(" at ").Append(p.ToString("F2"))
              .Append(cc.gameObject.activeInHierarchy ? "" : " (inactive)").Append(cc.enabled ? "" : " cc OFF")
              .Append(cc.isGrounded ? " grounded" : " in air").Append(" layer ").Append(cc.gameObject.layer)
              .Append(" | under: ").Append(under);
            foreach (MonoBehaviour mb in cc.GetComponents<MonoBehaviour>())
                if (mb != null && !mb.enabled) sb.Append(" | off: ").Append(mb.GetType().Name);
            sb.Append("\n");
        }
        var floor = GameObject.Find("Gilla_NewBase/BaseCave/DeepMines/DeepMinesShell/Cave_blackdeep_1_2_0");
        if (floor == null) sb.Append("[Watch] floor piece not found (inactive?)\n");
        else
        {
            var mc = floor.GetComponent<MeshCollider>();
            sb.Append("[Watch] floor: active ").Append(floor.activeInHierarchy).Append(", collider ")
              .Append(mc == null ? "none" : (mc.enabled ? "on" : "OFF") + (mc.sharedMesh == null ? " NO MESH" : " mesh " + mc.sharedMesh.name + " readable " + mc.sharedMesh.isReadable))
              .Append(", layer ").Append(floor.layer).Append("\n");
        }
        if (sb.Length > 0) Debug.Log(sb.ToString().TrimEnd());
    }

    private static void Tick()
    {
        if (EditorApplication.timeSinceStartup < nextTick) return;
        nextTick = EditorApplication.timeSinceStartup + 1.0;
        if (!On) return;
        try { File.WriteAllText(Path.Combine(Dir, "heartbeat.txt"), DateTime.Now.ToString("o") + (EditorApplication.isPlaying ? " playing" : "") + (EditorApplication.isCompiling ? " compiling" : "")); } catch (Exception) { }
        string playId = SessionState.GetString("GillaBridge.playId", "");
        if (playId != "")
        {
            string watch = SessionState.GetString("GillaBridge.watch", "");
            if (EditorApplication.isPlaying && watch != "")
            {
                try { Watch(watch); } catch (Exception e) { Debug.Log("[Watch] failed: " + e.Message); }
            }
            if (EditorApplication.isPlaying && EditorApplication.timeSinceStartup > SessionState.GetFloat("GillaBridge.playUntil", 0f))
                EditorApplication.isPlaying = false;
            return;
        }
        if (EditorApplication.isCompiling || EditorApplication.isUpdating || EditorApplication.isPlayingOrWillChangePlaymode) return;
        string cmdFile = Path.Combine(Dir, "cmd.txt");
        if (!File.Exists(cmdFile)) return;
        string[] lines;
        try { lines = File.ReadAllLines(cmdFile); File.Delete(cmdFile); } catch (Exception) { return; }
        if (lines.Length == 0) return;
        string id = lines[0].Trim();
        string outFile = "out_" + id + ".txt";
        foreach (string raw in lines.Skip(1))
        {
            string line = raw.Trim();
            if (line == "") continue;
            string verb = line.Split(' ')[0];
            string arg = line.Length > verb.Length ? line.Substring(verb.Length + 1).Trim() : "";
            Append(outFile, "> " + line + "\n");
            try
            {
                switch (verb)
                {
                    case "refresh":
                        AssetDatabase.Refresh(ImportAssetOptions.ForceSynchronousImport);
                        Append(outFile, "refreshed\n");
                        break;
                    case "menu":
                        Append(outFile, (EditorApplication.ExecuteMenuItem(arg) ? "ran " : "no menu item ") + arg + "\n");
                        break;
                    case "save":
                        Directory.CreateDirectory(Dir);
                        File.Copy("Assets/Scenes/Main.unity", Path.Combine(Dir, "Main_backup_" + DateTime.Now.ToString("HHmmss") + ".unity"), true);
                        Append(outFile, (EditorSceneManager.SaveOpenScenes() ? "saved" : "save failed") + "\n");
                        break;
                    case "ray":
                    {
                        // ray x y z: what's under that point (edit mode physics), and the nearest navmesh spot
                        string[] p = arg.Split(' ');
                        var at = new Vector3(float.Parse(p[0]), float.Parse(p[1]), float.Parse(p[2]));
                        Physics.SyncTransforms();
                        var sb = new StringBuilder();
                        foreach (RaycastHit h in Physics.RaycastAll(at + Vector3.up * 3f, Vector3.down, 30f, ~0, QueryTriggerInteraction.Ignore).OrderBy(h => h.distance))
                            sb.AppendLine("  hit " + PathOf(h.collider.transform) + " at y " + h.point.y.ToString("F2") + (h.collider.enabled ? "" : " (off)"));
                        UnityEngine.AI.NavMeshHit nh;
                        sb.AppendLine(UnityEngine.AI.NavMesh.SamplePosition(at, out nh, 5f, ~0) ? "  navmesh at " + nh.position.ToString("F2") : "  no navmesh within 5 m");
                        Append(outFile, sb.Length > 0 ? sb.ToString() : "  nothing\n");
                        break;
                    }
                    case "column":
                    {
                        // column x z: every hit straight down there (what the light probe placer sees)
                        string[] p = arg.Split(' ');
                        float cx = float.Parse(p[0]), cz = float.Parse(p[1]);
                        Physics.SyncTransforms();
                        bool back = Physics.queriesHitBackfaces;
                        Physics.queriesHitBackfaces = false;
                        var sb = new StringBuilder();
                        foreach (RaycastHit h in Physics.RaycastAll(new Vector3(cx, 200f, cz), Vector3.down, 400f, ~0, QueryTriggerInteraction.Ignore).OrderBy(h => h.distance))
                            sb.AppendLine("  y " + h.point.y.ToString("F2") + " normal.y " + h.normal.y.ToString("F2") + " " + PathOf(h.collider.transform) +
                                          (GameObjectUtility.GetStaticEditorFlags(h.collider.gameObject) == 0 ? " (NOT static)" : "") + " " + h.collider.GetType().Name);
                        Physics.queriesHitBackfaces = true;
                        foreach (RaycastHit h in Physics.RaycastAll(new Vector3(cx, 0.6f, cz), Vector3.up, 30f, ~0, QueryTriggerInteraction.Ignore).OrderBy(h => h.distance))
                            sb.AppendLine("  up from 0.6: " + h.distance.ToString("F2") + " m " + (Vector3.Dot(h.normal, Vector3.up) > 0 ? "BACKFACE " : "") + PathOf(h.collider.transform));
                        Physics.queriesHitBackfaces = back;
                        Append(outFile, sb.Length > 0 ? sb.ToString() : "  nothing\n");
                        break;
                    }
                    case "open":
                        EditorSceneManager.OpenScene(arg, OpenSceneMode.Single);
                        Append(outFile, "opened " + arg + "\n");
                        break;
                    case "play":
                        float secs;
                        // play <seconds> [watch <name part>]: the watch logs those objects each second
                        string[] pa = arg.Split(' ');
                        SessionState.SetString("GillaBridge.watch", pa.Length >= 3 && pa[1] == "watch" ? pa[2] : "");
                        // ... [cave]: hold the cave under the dig site on (as if someone were down there)
                        SessionState.SetBool("GillaBridge.cave", pa.Length >= 4 && pa[3] == "cave");
                        if (!float.TryParse(pa[0], out secs)) secs = 20f;
                        SessionState.SetString("GillaBridge.playId", id);
                        SessionState.SetFloat("GillaBridge.playUntil", (float)EditorApplication.timeSinceStartup + secs + 15f);
                        EditorApplication.isPlaying = true;
                        return;   // the rest of the lines are dropped while playing
                    default:
                        Append(outFile, "unknown command\n");
                        break;
                }
            }
            catch (Exception e)
            {
                Append(outFile, "failed: " + e + "\n");
            }
        }
        Append(outFile, "== done\n");
    }
}
