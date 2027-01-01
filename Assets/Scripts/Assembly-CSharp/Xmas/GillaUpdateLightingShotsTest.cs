// ORIGINAL PROJECT ATTRIBUTION
// Project made by Tdiz (https://github.com/Tdiz-1). This notice must not be removed.
// Please preserve the original developer credits and attribution.
// This project contains substantial restoration, development,
// optimization, and implementation work by the credited developer.
// Future modifications and contributions should retain existing
// attribution and acknowledge the original work.

#if UNITY_EDITOR
// Editor-only test (never in a build): in Play mode (offline, muted), photographs one spot in each lit area of the map
// (four ways round, from head height under one of the update's lamps), so GillaUpdateLighting can be compared with
// the scene's own lighting (run once with it off). Started by GillaUpdateLightingShots (Assets/Editor/Xmas). Areas
// that are hidden until a round loads are shown while they're photographed. Nothing is saved to the scene.
using System.Collections;
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEngine;
using UnityEngine.SceneManagement;

public class GillaUpdateLightingShotsTest : MonoBehaviour
{
    public const string RunKey = "GillaLightShots.run";
    public const string OutKey = "GillaLightShots.out";
    public const string DoneKey = "GillaLightShots.done";
    public const string OldKey = "GillaLightShots.old";

    private static readonly string[] Areas =
    {
        "Gilla_NewBase/Tunnels", "Gilla_NewBase/ModeBackrooms", "Gilla_NewBase/ModeSchool", "Gilla_NewBase/ModeMap",
        "Gilla_NewBase/SplashMap", "Gilla_NewBase/BaseCave", "Gilla_NewBase/SandboxMap", "Gilla_NewBase/ModeCave",
        "Gilla_NewBase/ModeLobby", "Gilla_NewBase/ShopWings", "ShopFit/Decor", "Gilla_NewBase/DeepLift",
    };

    private string dir;
    private int saved;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    private static void Hook()
    {
        if (!SessionState.GetBool(RunKey, false)) return;
        NetworkBootstrap.TestStayOffline = true;
        AudioListener.volume = 0f;
        EditorUtility.audioMasterMute = true;
        if (SessionState.GetBool(OldKey, false)) GillaUpdateLighting.On = false;
        var go = new GameObject("GillaUpdateLightingShotsTest");
        DontDestroyOnLoad(go);
        go.AddComponent<GillaUpdateLightingShotsTest>();
    }

    private static void Log(string s) { Debug.Log("[LightShots] " + s); }

    private IEnumerator Start()
    {
        dir = SessionState.GetString(OutKey, "");
        Directory.CreateDirectory(dir);
        float until = Time.realtimeSinceStartup + 60f;
        while (!SceneManager.GetSceneByName(GillaUpdateLighting.SceneName).isLoaded && Time.realtimeSinceStartup < until) yield return null;
        yield return new WaitForSecondsRealtime(5f);
        Log("lighting: " + (GillaUpdateLighting.On ? "the update's (" + GillaUpdateLighting.LastReport + ")" : "the scene's own (GillaUpdateLighting off)")
            + "; " + LightmapSettings.lightmaps.Length + " lightmaps now, mode " + LightmapSettings.lightmapsMode
            + ", probes " + (LightmapSettings.lightProbes != null ? LightmapSettings.lightProbes.count : 0));
        Scene main = SceneManager.GetSceneByName(GillaUpdateLighting.SceneName);
        GillaUpdateLighting.Table t = GillaUpdateLighting.Table.Load();
        if (t != null && main.isLoaded)
        {
            GillaUpdateLighting.Result r = GillaUpdateLighting.Match(main, t);
            int batched = 0, wrong = 0;
            for (int i = 0; i < r.renderers.Length; i++)
            {
                MeshRenderer m = r.renderers[i];
                if (m.isPartOfStaticBatch) batched++;
                int want = t.rLightmap[r.entry[i]];
                if (GillaUpdateLighting.On && r.Placed(t, i) && m.lightmapIndex != want) wrong++;
            }
            Log("found objects static-batched: " + batched + "; on the wrong lightmap: " + wrong);
            foreach (string area in Areas)
            {
                Light pick = Spot(r, t, area);
                if (pick == null) { Log(area + ": no lamp of the update's found here"); continue; }
                yield return Shoot(area, pick);
            }
        }
        Log("DONE " + saved + " pictures saved to " + dir);
        SessionState.SetBool(RunKey, false);
        SessionState.SetBool(DoneKey, true);
        EditorApplication.ExitPlaymode();
    }

    // the update's baked lamp (found here) nearest the middle of the area's lamps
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
        // show the area (and everything above the lamp) while it's photographed
        var shown = new List<GameObject>();
        for (Transform up = lamp.transform; up != null; up = up.parent)
        {
            if (!up.gameObject.activeSelf) { up.gameObject.SetActive(true); shown.Add(up.gameObject); }
        }
        yield return null;
        yield return null;
        Vector3 at = lamp.transform.position + Vector3.down * 1.0f;
        if (Physics.Raycast(lamp.transform.position + Vector3.down * 0.3f, Vector3.down, out RaycastHit hit, 8f, ~0, QueryTriggerInteraction.Ignore))
        {
            at = hit.point + Vector3.up * 1.6f;
        }
        var go = new GameObject("LightShotsCam");
        Camera cam = go.AddComponent<Camera>();
        Camera main = Camera.main;
        if (main != null) { cam.cullingMask = main.cullingMask; cam.clearFlags = main.clearFlags; cam.backgroundColor = main.backgroundColor; }
        cam.fieldOfView = 90f;
        cam.nearClipPlane = 0.05f;
        cam.farClipPlane = 200f;
        const int W = 640, H = 480;
        var rt = new RenderTexture(W, H, 24, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB);
        var big = new Texture2D(W * 2, H * 2, TextureFormat.RGB24, false);
        for (int k = 0; k < 4; k++)
        {
            go.transform.SetPositionAndRotation(at, Quaternion.Euler(12f, k * 90f, 0f));
            cam.targetTexture = rt;
            cam.Render();
            var was = RenderTexture.active;
            RenderTexture.active = rt;
            big.ReadPixels(new Rect(0, 0, W, H), (k % 2) * W, (1 - k / 2) * H);
            RenderTexture.active = was;
        }
        big.Apply();
        cam.targetTexture = null;
        string name = area.Replace("/", "_");
        File.WriteAllBytes(Path.Combine(dir, name + ".png"), big.EncodeToPNG());
        saved++;
        Log(area + ": from " + at.ToString("F1") + " under " + lamp.name);
        Destroy(big);
        rt.Release();
        Destroy(rt);
        Destroy(go);
        foreach (GameObject g in shown) g.SetActive(false);
    }
}
#endif
