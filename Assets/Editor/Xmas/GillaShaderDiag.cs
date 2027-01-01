// ORIGINAL PROJECT ATTRIBUTION
// Project made by Tdiz (https://github.com/Tdiz-1). This notice must not be removed.
// Please preserve the original developer credits and attribution.
// This project contains substantial restoration, development,
// optimization, and implementation work by the credited developer.
// Future modifications and contributions should retain existing
// attribution and acknowledge the original work.

// Runs GillaShaderDiagTest in Play mode (offline, muted): six pictures of a wall per area (as is, no lightmaps and
// URP debug views) and what the wall is drawn with, to find what draws walls wrong. Pictures go to
// TestRecordings/ShaderDiag, or to the folder after -gillaDiagOut. Capture and Defines (below) compare the platforms.
// Batch (no -quit, no -nographics): -executeMethod GillaShaderDiag.Run
using System;
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

[InitializeOnLoad]
public static class GillaShaderDiag
{
    static GillaShaderDiag()
    {
        EditorApplication.update += Watch;
    }

    [MenuItem("Gilla/Xmas/Lighting/Blotchy Walls: Diagnose (muted)")]
    public static void Menu() { Begin(false); }

    public static void Run() { Begin(true); }

    // Batch: -executeMethod GillaShaderDiag.Capture -quit -gillaDiagOut <folder>. Copies an update lightmap as the GPU
    // sees it (colour and the RGBM multiplier in alpha) to PNGs named after the active platform, to compare platforms.
    public static void Capture()
    {
        string root = "TestRecordings/ShaderDiag";
        string[] args = Environment.GetCommandLineArgs();
        for (int i = 0; i < args.Length - 1; i++) if (args[i] == "-gillaDiagOut") root = args[i + 1];
        Directory.CreateDirectory(root);
        string target = EditorUserBuildSettings.activeBuildTarget.ToString();
        foreach (string path in new[] { "Assets/Texture2D/concrete_wall_003_nor_gl_2k.png", "Assets/Texture2D/Bricks024_2K-PNG_NormalGL.png" })
        {
            string name = Path.GetFileNameWithoutExtension(path);
            var tex = AssetDatabase.LoadAssetAtPath<Texture2D>(path);
            if (tex == null) { Debug.LogError("[ShaderDiag] no " + name); continue; }
            var rt = RenderTexture.GetTemporary(tex.width, tex.height, 0, RenderTextureFormat.ARGB32, RenderTextureReadWrite.Linear);
            Graphics.Blit(tex, rt);
            var was = RenderTexture.active;
            RenderTexture.active = rt;
            var read = new Texture2D(tex.width, tex.height, TextureFormat.RGBA32, false, true);
            read.ReadPixels(new Rect(0, 0, tex.width, tex.height), 0, 0);
            read.Apply();
            RenderTexture.active = was;
            RenderTexture.ReleaseTemporary(rt);
            Color32[] px = read.GetPixels32();
            var rgb = new Texture2D(tex.width, tex.height, TextureFormat.RGB24, false, true);
            var a = new Texture2D(tex.width, tex.height, TextureFormat.RGB24, false, true);
            var prgb = new Color32[px.Length]; var pa = new Color32[px.Length];
            long sumA = 0; int distinctA = 0; var seen = new bool[256];
            for (int i = 0; i < px.Length; i++)
            {
                prgb[i] = new Color32(px[i].r, px[i].g, px[i].b, 255);
                pa[i] = new Color32(px[i].a, px[i].a, px[i].a, 255);
                sumA += px[i].a;
                if (!seen[px[i].a]) { seen[px[i].a] = true; distinctA++; }
            }
            rgb.SetPixels32(prgb); rgb.Apply(); a.SetPixels32(pa); a.Apply();
            File.WriteAllBytes(Path.Combine(root, target + "_" + name + "_rgb.png"), rgb.EncodeToPNG());
            File.WriteAllBytes(Path.Combine(root, target + "_" + name + "_alpha.png"), a.EncodeToPNG());
            Debug.Log("[ShaderDiag] capture " + target + " " + name + ": format " + tex.format + " graphicsFormat " + tex.graphicsFormat
                + " sRGB " + tex.isDataSRGB + ", mean r " + Mean(px, 0) + " g " + Mean(px, 1) + " b " + Mean(px, 2) + ", alpha mean " + (sumA / (double)px.Length).ToString("F1") + ", distinct alpha values " + distinctA);
        }
    }

    private static string Mean(Color32[] px, int c)
    {
        long s = 0;
        for (int i = 0; i < px.Length; i++) s += c == 0 ? px[i].r : c == 1 ? px[i].g : px[i].b;
        return (s / (double)px.Length).ToString("F1");
    }

    // Batch: -executeMethod GillaShaderDiag.Defines -quit. Logs the lightmap-encoding define each platform's shaders get.
    public static void Defines()
    {
        var pairs = new (UnityEditor.Rendering.ShaderCompilerPlatform, BuildTarget)[]
        {
            (UnityEditor.Rendering.ShaderCompilerPlatform.D3D, BuildTarget.StandaloneWindows64),
            (UnityEditor.Rendering.ShaderCompilerPlatform.D3D, BuildTarget.Android),
            (UnityEditor.Rendering.ShaderCompilerPlatform.Vulkan, BuildTarget.Android),
            (UnityEditor.Rendering.ShaderCompilerPlatform.GLES3x, BuildTarget.Android),
        };
        foreach (var p in pairs)
        {
            string defs = string.Join(" ", ShaderUtil.GetShaderPlatformKeywordsForBuildTarget(p.Item1, p.Item2));
            Debug.Log("[ShaderDiag] defines " + p.Item1 + " for " + p.Item2 + ": " + defs);
        }
    }

    private static void Begin(bool quitAfter)
    {
        EditorUtility.audioMasterMute = true;
        EditorSceneManager.OpenScene("Assets/Scenes/Main.unity", OpenSceneMode.Single);
        string root = "TestRecordings/ShaderDiag";
        string[] args = Environment.GetCommandLineArgs();
        for (int i = 0; i < args.Length - 1; i++)
        {
            if (args[i] == "-gillaDiagOut") root = args[i + 1];
        }
        string dir = Path.GetFullPath(root);
        if (Directory.Exists(dir)) Directory.Delete(dir, true);
        SessionState.SetString(GillaShaderDiagTest.OutKey, dir);
        SessionState.SetBool(GillaShaderDiagTest.RunKey, true);
        SessionState.SetBool(GillaShaderDiagTest.DoneKey, false);
        SessionState.SetBool("GillaShaderDiag.quit", quitAfter);
        SessionState.SetFloat("GillaShaderDiag.startedAt", (float)EditorApplication.timeSinceStartup);
        EditorApplication.EnterPlaymode();
    }

    private static void Watch()
    {
        bool running = SessionState.GetBool(GillaShaderDiagTest.RunKey, false);
        if (running && EditorApplication.timeSinceStartup - SessionState.GetFloat("GillaShaderDiag.startedAt", 0f) > 600)
        {
            Debug.LogError("[ShaderDiag] FAIL took too long: stopping");
            SessionState.SetBool(GillaShaderDiagTest.RunKey, false);
            SessionState.SetBool(GillaShaderDiagTest.DoneKey, true);
            if (EditorApplication.isPlaying) EditorApplication.ExitPlaymode();
            return;
        }
        if (SessionState.GetBool(GillaShaderDiagTest.DoneKey, false) && !EditorApplication.isPlayingOrWillChangePlaymode)
        {
            SessionState.SetBool(GillaShaderDiagTest.DoneKey, false);
            if (SessionState.GetBool("GillaShaderDiag.quit", false))
            {
                SessionState.SetBool("GillaShaderDiag.quit", false);
                EditorApplication.Exit(0);
            }
        }
    }
}
