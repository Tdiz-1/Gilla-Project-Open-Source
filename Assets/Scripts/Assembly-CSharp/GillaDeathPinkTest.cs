// ORIGINAL PROJECT ATTRIBUTION
// Project made by Tdiz (https://github.com/Tdiz-1). This notice must not be removed.
// Please preserve the original developer credits and attribution.
// This project contains substantial restoration, development,
// optimization, and implementation work by the credited developer.
// Future modifications and contributions should retain existing
// attribution and acknowledge the original work.

// Editor-only test (never in a build): you die six ways, one after another, through the game's own KillCam (head
// torn off, blown apart, cut in two by a door, both arms torn then the head, and twice more so the oldest bodies
// are cleared away), each through to being back on your feet, and every renderer that would draw pink (an empty
// material slot, a destroyed material, a shader that can't draw) is logged "[DeathPink] ..." with when it showed.
// What was already like that before the first death isn't counted. Started by GillaDeathPink.Run
// (Assets/Editor/Xmas): offline, audio muted.
#if UNITY_EDITOR
using System.Collections;
using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

public class GillaDeathPinkTest : MonoBehaviour
{
    public const string RunKey = "GillaDeathPink.run";
    public const string DoneKey = "GillaDeathPink.done";

    private readonly HashSet<string> before = new HashSet<string>();
    private readonly HashSet<string> told = new HashSet<string>();
    private string now = "before";
    private float since;
    private int found;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    private static void Hook()
    {
        if (!SessionState.GetBool(RunKey, false)) return;
        NetworkBootstrap.TestStayOffline = true;
        AudioListener.volume = 0f;
        EditorUtility.audioMasterMute = true;
        var go = new GameObject("GillaDeathPinkTest");
        DontDestroyOnLoad(go);
        go.AddComponent<GillaDeathPinkTest>();
    }

    private static void Log(string s) { Debug.Log("[DeathPink] " + s); }

    private IEnumerator Start()
    {
        float until = Time.realtimeSinceStartup + 60f;
        while ((KillCam.Local == null || KillCam.Local.head == null) && Time.realtimeSinceStartup < until) yield return null;
        if (KillCam.Local == null)
        {
            Log("FAIL no local player came");
            Finish();
            yield break;
        }
        yield return new WaitForSeconds(4f);
        Scan(true);
        Log("before dying: " + before.Count + " renderer slots already empty or unable to draw (not counted)");

        string[] ways = { "head torn off", "blown apart", "cut in two by a door", "arms torn, then the head", "head torn off again", "blown apart again" };
        for (int w = 0; w < ways.Length; w++)
        {
            KillCam k = KillCam.Local;
            if (k == null) break;
            now = ways[w];
            since = Time.time;
            Log("dying: " + now);
            Vector3 head = k.head.position;
            switch (w)
            {
                case 1:
                case 5:
                    k.Blasted(Vector3.up * 3f + k.head.forward * 2f, 99, true);
                    break;
                case 2:
                    k.CutByDoor(Vector3.right, Vector3.Dot(Vector3.right, head + Vector3.down * 0.35f), 0);
                    k.Die(false);
                    break;
                case 3:
                    k.TearArm(ApePart.ArmL);
                    yield return Watch(0.6f);
                    k.TearArm(ApePart.ArmR);
                    yield return Watch(0.6f);
                    k.Die(true);
                    break;
                default:
                    k.Die(true);
                    break;
            }
            // through the kill cam, the fade and back on your feet
            float give = Time.time + 25f;
            yield return Watch(1f);
            while (k != null && k.Busy && Time.time < give)
            {
                Scan(false);
                yield return new WaitForSeconds(0.2f);
            }
            Log("back after " + (Time.time - since).ToString("0.0") + " s" + (k != null && k.Busy ? " (still busy: gave up waiting)" : ""));
            now = ways[w] + ", after";
            yield return Watch(3f);
        }
        Log("DONE " + found + " renderer slots drew pink");
        Finish();
    }

    private IEnumerator Watch(float seconds)
    {
        float end = Time.time + seconds;
        while (Time.time < end)
        {
            Scan(false);
            yield return new WaitForSeconds(0.2f);
        }
    }

    private void Scan(bool baseline)
    {
        foreach (Renderer r in FindObjectsByType<Renderer>(FindObjectsInactive.Exclude, FindObjectsSortMode.None))
        {
            if (r == null || !r.enabled) continue;
            Material[] mats = r.sharedMaterials;
            var ps = r as ParticleSystemRenderer;
            for (int i = 0; i < mats.Length; i++)
            {
                if (ps != null && i > 0) continue;   // a particle system's second slot is its trail's: empty when it has none
                Material m = mats[i];
                string why = null;
                if (ReferenceEquals(m, null)) why = "empty slot";
                else if (m == null) why = "destroyed material";
                else if (m.shader == null) why = "no shader";
                else if (m.shader.name == "Hidden/InternalErrorShader" || m.shader.name.Contains("FallbackError")) why = "error shader (" + m.shader.name + ")";
                else if (!m.shader.isSupported) why = "shader can't draw (" + m.shader.name + ")";
                if (why == null) continue;
                string key = r.GetInstanceID() + "/" + i + "/" + why;
                if (baseline)
                {
                    before.Add(key);
                    continue;
                }
                if (before.Contains(key) || !told.Add(key)) continue;
                found++;
                string mat = ReferenceEquals(m, null) ? "-" : (m == null ? "(destroyed)" : m.name);
                Log("PINK " + Path(r.transform) + " [" + r.GetType().Name + " slot " + i + " of " + mats.Length + "]: " + why
                    + ", material " + mat + "; " + now + " +" + (Time.time - since).ToString("0.0") + " s");
            }
        }
    }

    private static string Path(Transform t)
    {
        string p = t.name;
        for (Transform u = t.parent; u != null; u = u.parent) p = u.name + "/" + p;
        return p;
    }

    private void Finish()
    {
        SessionState.SetBool(RunKey, false);
        SessionState.SetBool(DoneKey, true);
    }
}
#endif
