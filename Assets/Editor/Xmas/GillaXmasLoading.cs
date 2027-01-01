// ORIGINAL PROJECT ATTRIBUTION
// Project made by Tdiz (https://github.com/Tdiz-1). This notice must not be removed.
// Please preserve the original developer credits and attribution.
// This project contains substantial restoration, development,
// optimization, and implementation work by the credited developer.
// Future modifications and contributions should retain existing
// attribution and acknowledge the original work.

// Christmas update: the loading screen (Assets/Scenes/Loading.unity) set up the way the Christmas build has it:
// GillaLoading's Christmas mode on, the Christmas head (Gilla_LoadingHeadXmas) and intro (Gilla_LoadingIntroXmas)
// given to it to swap in, and a Snow quad on the panel (Gilla_LoadingSnow, the Christmas build's place and size).
// The usual head and intro stay on the picture and the intro source, so switching Christmas off (GillaSeason or the
// christmas box) brings the usual screen back. Run again and it changes nothing more. Never touches the lighting.
//
// Also GillaXmasIntegrate.Run (batch): the loading screen, then the main scene's Christmas dressing and stand
// fixes, saved, with the editor's audio muted throughout.
using System;
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;

public static class GillaXmasLoading
{
    public const string LoadingScene = "Assets/Scenes/Loading.unity";
    private const string HeadPath = "Assets/Xmas/Material/Gilla_LoadingHeadXmas.mat";
    private const string IntroPath = "Assets/Xmas/AudioClip/Gilla_LoadingIntroXmas.ogg";
    private const string SnowPath = "Assets/Xmas/Material/Gilla_LoadingSnow.mat";

    [MenuItem("Gilla/Xmas/Set Up Christmas Loading Screen")]
    public static void Menu()
    {
        if (EditorApplication.isPlaying) { Debug.LogError("[Xmas] not in play mode"); return; }
        if (SceneManager.GetActiveScene().path != LoadingScene)
        {
            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
            EditorSceneManager.OpenScene(LoadingScene, OpenSceneMode.Single);
        }
        Apply(false);
    }

    public static bool Apply(bool save)
    {
        Scene scene = SceneManager.GetActiveScene();
        if (scene.path != LoadingScene) { Debug.LogError("[Xmas] open " + LoadingScene + " first"); return false; }
        GillaLoading loading = UnityEngine.Object.FindFirstObjectByType<GillaLoading>(FindObjectsInactive.Include);
        if (loading == null) { Debug.LogError("[Xmas] no GillaLoading in " + LoadingScene); return false; }
        var head = AssetDatabase.LoadAssetAtPath<Material>(HeadPath);
        var intro = AssetDatabase.LoadAssetAtPath<AudioClip>(IntroPath);
        var snowMat = AssetDatabase.LoadAssetAtPath<Material>(SnowPath);
        if (head == null || intro == null || snowMat == null)
        {
            Debug.LogError("[Xmas] missing " + (head == null ? HeadPath + " " : "") + (intro == null ? IntroPath + " " : "") + (snowMat == null ? SnowPath : ""));
            return false;
        }
        if (loading.panel == null) { Debug.LogError("[Xmas] GillaLoading has no panel"); return false; }

        Transform snow = loading.panel.Find("Snow");
        if (snow == null)
        {
            var go = new GameObject("Snow");
            go.layer = loading.panel.gameObject.layer;
            snow = go.transform;
            snow.SetParent(loading.panel, false);
            go.AddComponent<MeshFilter>().sharedMesh = Resources.GetBuiltinResource<Mesh>("Quad.fbx");
            go.AddComponent<MeshRenderer>();
        }
        // the Christmas build's: just in front of the head, wider than it
        snow.localPosition = new Vector3(0f, 0f, -0.05f);
        snow.localRotation = Quaternion.identity;
        snow.localScale = new Vector3(3.84f, 3.2f, 1f);
        var r = snow.GetComponent<MeshRenderer>();
        r.sharedMaterial = snowMat;
        r.shadowCastingMode = ShadowCastingMode.Off;
        r.receiveShadows = false;
        r.lightProbeUsage = LightProbeUsage.Off;
        r.reflectionProbeUsage = ReflectionProbeUsage.Off;
        r.enabled = false;   // GillaLoading shows it at Christmas
        GameObjectUtility.SetStaticEditorFlags(snow.gameObject, 0);

        var so = new SerializedObject(loading);
        so.FindProperty("christmas").boolValue = true;
        so.FindProperty("snow").objectReferenceValue = r;
        so.FindProperty("christmasPicture").objectReferenceValue = head;
        so.FindProperty("christmasIntro").objectReferenceValue = intro;
        so.ApplyModifiedPropertiesWithoutUndo();

        // the intro plays once, when GillaLoading asks: never by itself, never looping
        if (loading.intro != null)
        {
            loading.intro.playOnAwake = false;
            loading.intro.loop = false;
        }
        EditorSceneManager.MarkSceneDirty(scene);
        Debug.Log("[Xmas] loading screen: Christmas on, head " + head.name + ", intro " + intro.name + ", snow quad on " + loading.panel.name);
        if (save) EditorSceneManager.SaveScene(scene);
        return true;
    }
}

public static class GillaXmasIntegrate
{
    // Batch: -executeMethod GillaXmasIntegrate.Run. The loading screen, then the main scene (Christmas dressing,
    // the bundle screens, the stand fixes), each saved. Audio muted. No lighting is baked.
    public static void Run()
    {
        EditorUtility.audioMasterMute = true;
        try
        {
            EditorSceneManager.OpenScene(GillaXmasLoading.LoadingScene, OpenSceneMode.Single);
            GillaXmasLoading.Apply(true);

            EditorSceneManager.OpenScene(GillaXmasPlace.ScenePath, OpenSceneMode.Single);
            GillaXmasPlace.BuildLightmapUVs();
            GillaXmasPlace.Place(false);
            GillaStandFixes.Apply();
            Scene main = SceneManager.GetActiveScene();
            EditorSceneManager.MarkSceneDirty(main);
            EditorSceneManager.SaveScene(main);
            long size = new FileInfo(GillaXmasPlace.ScenePath).Length;
            Debug.Log("[Xmas] integrate: saved " + GillaXmasPlace.ScenePath + " (" + (size / (1024f * 1024f)).ToString("0.0") + " MB)");
        }
        catch (Exception e)
        {
            Debug.LogException(e);
            EditorApplication.Exit(1);
        }
    }
}

public static class GillaXmasAssets
{
    public const string KillFadePath = "Assets/Resources/GillaKillFade.mat";

    // The kill cam's fade (KillCam.BuildFade loads it from Resources): URP Unlit, see-through, black, drawn over
    // everything and from inside (the sphere's round your head). A real asset so the shader variant ships.
    [MenuItem("Gilla/Xmas/Make Kill Cam Fade Material")]
    public static void MakeKillFade()
    {
        Shader shader = Shader.Find("Universal Render Pipeline/Unlit");
        if (shader == null) { Debug.LogError("[Xmas] no URP Unlit shader"); return; }
        Material m = AssetDatabase.LoadAssetAtPath<Material>(KillFadePath);
        bool made = m == null;
        if (made) m = new Material(shader) { name = "GillaKillFade" };
        else m.shader = shader;
        m.SetFloat("_Surface", 1f);
        m.SetFloat("_Blend", 0f);
        m.SetFloat("_Cull", 0f);
        m.SetFloat("_ZTest", 8f);
        m.SetFloat("_SrcBlend", 5f);
        m.SetFloat("_DstBlend", 10f);
        m.SetFloat("_ZWrite", 0f);
        m.SetColor("_BaseColor", new Color(0f, 0f, 0f, 0f));
        m.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
        m.SetOverrideTag("RenderType", "Transparent");
        m.renderQueue = 5000;
        if (made) AssetDatabase.CreateAsset(m, KillFadePath);
        EditorUtility.SetDirty(m);
        AssetDatabase.SaveAssets();
        Debug.Log("[Xmas] kill cam fade material: " + KillFadePath + (made ? " (made)" : " (updated)"));
    }

    // Batch: the fade material, then the PlayFab catalog JSON written again from the game's catalog (it exits).
    public static void Run()
    {
        EditorUtility.audioMasterMute = true;
        MakeKillFade();
        GillaPlayFabCatalogExport.ExportBatch();
    }
}
