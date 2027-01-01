// ORIGINAL PROJECT ATTRIBUTION
// Project made by Tdiz (https://github.com/Tdiz-1). This notice must not be removed.
// Please preserve the original developer credits and attribution.
// This project contains substantial restoration, development,
// optimization, and implementation work by the credited developer.
// Future modifications and contributions should retain existing
// attribution and acknowledge the original work.

#if UNITY_EDITOR
// Editor-only test (never in a build): in Play mode (offline, muted), once GillaUpdateLighting has put the update's
// lighting on, writes down every renderer's lightmap (index, patch, texture) so a run with the build-time strip of
// unused old lightmaps (GillaUpdateLightingBuildStrip) can be compared with one without. Started by
// GillaUpdateLightingBuildStrip.RunTest (Assets/Editor/Xmas). Nothing is saved to the scene.
using System.Collections;
using System.Globalization;
using System.IO;
using System.Text;
using UnityEditor;
using UnityEngine;
using UnityEngine.SceneManagement;

public class GillaUpdateLightingStripTest : MonoBehaviour
{
    public const string RunKey = "GillaStripTest.run";
    public const string OutKey = "GillaStripTest.out";
    public const string DoneKey = "GillaStripTest.done";

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    private static void Hook()
    {
        if (!SessionState.GetBool(RunKey, false)) return;
        NetworkBootstrap.TestStayOffline = true;
        AudioListener.volume = 0f;
        EditorUtility.audioMasterMute = true;
        var go = new GameObject("GillaUpdateLightingStripTest");
        DontDestroyOnLoad(go);
        go.AddComponent<GillaUpdateLightingStripTest>();
    }

    private static string Name(Texture t) { return t != null ? t.name : "none"; }

    private static string F(float v) { return v.ToString("R", CultureInfo.InvariantCulture); }

    private static string PathOf(Transform t)
    {
        string p = t.name;
        for (Transform up = t.parent; up != null; up = up.parent) p = up.name + "/" + p;
        return p;
    }

    private IEnumerator Start()
    {
        string file = SessionState.GetString(OutKey, "");
        if (!SceneManager.GetSceneByName(GillaUpdateLighting.SceneName).isLoaded)
        {
            // Play started on an empty scene: load Main into it as the game does
            UnityEditor.SceneManagement.EditorSceneManager.LoadSceneInPlayMode("Assets/Scenes/Main.unity", new LoadSceneParameters(LoadSceneMode.Single));
        }
        float until = Time.realtimeSinceStartup + 60f;
        while (!SceneManager.GetSceneByName(GillaUpdateLighting.SceneName).isLoaded && Time.realtimeSinceStartup < until) yield return null;
        yield return new WaitForSecondsRealtime(4f);
        Scene main = SceneManager.GetSceneByName(GillaUpdateLighting.SceneName);
        LightmapData[] maps = LightmapSettings.lightmaps;
        var sb = new StringBuilder();
        sb.AppendLine("report " + GillaUpdateLighting.LastReport);
        sb.AppendLine("lightmaps " + maps.Length + " mode " + LightmapSettings.lightmapsMode + " probes " + (LightmapSettings.lightProbes != null ? LightmapSettings.lightProbes.count : 0));
        for (int i = 0; i < maps.Length; i++)
        {
            sb.Append("map ").Append(i).Append(' ').Append(Name(maps[i].lightmapColor)).Append(' ').Append(Name(maps[i].lightmapDir)).AppendLine();
        }
        int n = 0;
        if (main.isLoaded)
        {
            foreach (GameObject root in main.GetRootGameObjects())
            {
                foreach (MeshRenderer r in root.GetComponentsInChildren<MeshRenderer>(true))
                {
                    int idx = r.lightmapIndex;
                    Vector4 st = r.lightmapScaleOffset;
                    string tex = idx >= 0 && idx < maps.Length ? Name(maps[idx].lightmapColor) + " " + Name(maps[idx].lightmapDir) : "-";
                    sb.Append("r ").Append(n++).Append(' ').Append(idx).Append(' ')
                        .Append(F(st.x)).Append(',').Append(F(st.y)).Append(',').Append(F(st.z)).Append(',').Append(F(st.w))
                        .Append(' ').Append(tex).Append(" | ").Append(PathOf(r.transform)).AppendLine();
                }
            }
        }
        File.WriteAllText(file, sb.ToString());
        Debug.Log("[StripTest] wrote " + n + " renderers to " + file);
        SessionState.SetBool(RunKey, false);
        SessionState.SetBool(DoneKey, true);
        EditorApplication.ExitPlaymode();
    }
}
#endif
