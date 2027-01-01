// ORIGINAL PROJECT ATTRIBUTION
// Project made by Tdiz (https://github.com/Tdiz-1). This notice must not be removed.
// Please preserve the original developer credits and attribution.
// This project contains substantial restoration, development,
// optimization, and implementation work by the credited developer.
// Future modifications and contributions should retain existing
// attribution and acknowledge the original work.

#if UNITY_EDITOR
// Editor-only test (never in a build): in Play mode (offline, muted), saves what the in-game screens draw as PNGs, so
// they can be checked against the real game's screenshots: the GillaOS computer (every tab), the What's New board
// (every page), GillaCAM (on its stand, and switched on), and any other screen drawn into a texture (the teleport
// menu, the level and quest boards). Started by GillaUiShots.Run (Assets/Editor/Xmas). Nothing is changed or saved.
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using UnityEditor;
using UnityEngine;

public class GillaUiShotsTest : MonoBehaviour
{
    public const string RunKey = "GillaUiShots.run";
    public const string OutKey = "GillaUiShots.out";
    public const string DoneKey = "GillaUiShots.done";
    private const BindingFlags Any = BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance | BindingFlags.Static;
    private static readonly string[] AlsoTypes = { "Teleport", "Level", "Quest", "Reward", "Board", "Menu", "Panel", "Vote", "Terminal", "Mode" };
    private string dir;
    private int saved;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    private static void Hook()
    {
        if (!SessionState.GetBool(RunKey, false)) return;
        NetworkBootstrap.TestStayOffline = true;
        AudioListener.volume = 0f;
        EditorUtility.audioMasterMute = true;
        var go = new GameObject("GillaUiShotsTest");
        DontDestroyOnLoad(go);
        go.AddComponent<GillaUiShotsTest>();
    }

    private static void Log(string s) { Debug.Log("[UiShots] " + s); }

    private IEnumerator Start()
    {
        dir = SessionState.GetString(OutKey, "");
        Directory.CreateDirectory(dir);
        float until = Time.realtimeSinceStartup + 60f;
        while (MonsterPlayer.Local == null && Time.realtimeSinceStartup < until) yield return null;
        yield return new WaitForSecondsRealtime(4f);
        yield return Computer();
        yield return Board();
        yield return Cam();
        Others();
        Log("DONE " + saved + " screens saved to " + dir);
        SessionState.SetBool(RunKey, false);
        SessionState.SetBool(DoneKey, true);
        EditorApplication.ExitPlaymode();
    }

    private void Save(Texture t, string name)
    {
        if (t == null) { Log("no texture for " + name); return; }
        Texture2D readable = t as Texture2D;
        if (readable == null || !readable.isReadable)
        {
            var rt = RenderTexture.GetTemporary(t.width, t.height, 0, RenderTextureFormat.ARGB32);
            Graphics.Blit(t, rt);
            var was = RenderTexture.active;
            RenderTexture.active = rt;
            readable = new Texture2D(t.width, t.height, TextureFormat.RGBA32, false);
            readable.ReadPixels(new Rect(0, 0, t.width, t.height), 0, 0);
            readable.Apply();
            RenderTexture.active = was;
            RenderTexture.ReleaseTemporary(rt);
        }
        // the screens are tiny (320x240): saved 3x, pixel for pixel, so they can be read
        int k = 3;
        var big = new Texture2D(readable.width * k, readable.height * k, TextureFormat.RGBA32, false);
        Color32[] src = readable.GetPixels32();
        var dst = new Color32[big.width * big.height];
        for (int y = 0; y < big.height; y++)
            for (int x = 0; x < big.width; x++)
                dst[y * big.width + x] = src[(y / k) * readable.width + x / k];
        big.SetPixels32(dst);
        big.Apply();
        File.WriteAllBytes(Path.Combine(dir, name + ".png"), big.EncodeToPNG());
        saved++;
    }

    private static object Get(object o, string field)
    {
        FieldInfo f = o.GetType().GetField(field, Any);
        return f != null ? f.GetValue(f.IsStatic ? null : o) : null;
    }

    private static void Set(object o, string field, object value)
    {
        FieldInfo f = o.GetType().GetField(field, Any);
        if (f != null) f.SetValue(f.IsStatic ? null : o, value);
    }

    private static void Call(object o, string method, params object[] args)
    {
        foreach (MethodInfo m in o.GetType().GetMethods(Any))
        {
            if (m.Name == method && m.GetParameters().Length == args.Length)
            {
                m.Invoke(m.IsStatic ? null : o, args);
                return;
            }
        }
    }

    private IEnumerator Computer()
    {
        var c = FindFirstObjectByType<GillaComputer>();
        if (c == null) { Log("no GillaComputer in the scene"); yield break; }
        string[] names = Get(c, "PageNames") as string[] ?? new[] { "0", "1", "2", "3", "4" };
        object was = Get(c, "page");
        for (int i = 0; i < names.Length; i++)
        {
            Set(c, "page", i);
            Call(c, "Redraw", true);
            yield return null;
            Save(Get(c, "tex") as Texture, "computer_" + (i + 1) + "_" + names[i]);
        }
        if (was != null) { Set(c, "page", was); Call(c, "Redraw", true); }
    }

    private IEnumerator Board()
    {
        foreach (var b in FindObjectsByType<GillaUpdateBoard>(FindObjectsSortMode.None))
        {
            PropertyInfo pages = typeof(GillaUpdateBoard).GetProperty("Pages", Any);
            int n = pages != null ? (int)pages.GetValue(b) : 1;
            for (int i = 0; i < Mathf.Max(n, 1); i++)
            {
                Set(b, "page", i);
                Call(b, "Redraw");
                yield return null;
                Save(Get(b, "tex") as Texture, "whatsnew_page" + (i + 1) + "_" + b.name);
            }
            Set(b, "page", 0);
            Call(b, "Redraw");
        }
    }

    private IEnumerator Cam()
    {
        var cam = FindFirstObjectByType<GillaLivCamera>();
        if (cam == null) { Log("no GillaLivCamera in the scene"); yield break; }
        Set(cam, "awake", false);
        Call(cam, "Redraw", true);
        yield return null;
        Save(cam.Page, "gillacam_1_on_stand");
        Set(cam, "awake", true);
        Call(cam, "Redraw", true);
        yield return null;
        Save(cam.Page, "gillacam_2_switched_on");
        Set(cam, "awake", false);
        Call(cam, "Redraw", true);
    }

    // anything else that draws its screen into a texture: the teleport menu, the level and quest boards
    private void Others()
    {
        var done = new HashSet<Texture>();
        foreach (MonoBehaviour m in FindObjectsByType<MonoBehaviour>(FindObjectsSortMode.None))
        {
            if (m == null || m is GillaComputer || m is GillaUpdateBoard || m is GillaLivCamera) continue;
            string tn = m.GetType().Name;
            bool wanted = false;
            foreach (string w in AlsoTypes) wanted |= tn.Contains(w);
            if (!wanted) continue;
            foreach (FieldInfo f in m.GetType().GetFields(BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance))
            {
                if (!typeof(Texture).IsAssignableFrom(f.FieldType)) continue;
                var t = f.GetValue(m) as Texture;
                if (t == null || done.Contains(t) || t.width > 2048) continue;
                done.Add(t);
                Save(t, "other_" + tn + "_" + m.name + "_" + f.Name);
            }
        }
    }
}
#endif
