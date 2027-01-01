// ORIGINAL PROJECT ATTRIBUTION
// Project made by Tdiz (https://github.com/Tdiz-1). This notice must not be removed.
// Please preserve the original developer credits and attribution.
// This project contains substantial restoration, development,
// optimization, and implementation work by the credited developer.
// Future modifications and contributions should retain existing
// attribution and acknowledge the original work.

// Editor-only test (never in a build): photographs every stand in Main through its act, so what the stands do can be
// looked at frame by frame. Enters Play offline and muted, switches every GillaPlaces place on (so the BE THE MONSTER
// lobby's and Sandbox's stands run too), and for each stand (StandShow, or an Animator under a stand / preview spot)
// keeps a camera on it from the front and three-quarters (drawn every frame, so the stand keeps posing; only that
// stand is drawn, so its neighbours don't block it), saving one sheet per stand: front row and three-quarter row,
// a picture every half second. Nothing is saved to the scene.
// Menu: Gilla/Tests/Stand Shots (muted, offline). Batch (no -quit): -executeMethod GillaStandShots.Run
//   [-gillaShotDir <folder>] [-gillaShotOnly <name part>] [-gillaShotClose] (a close-up of the chest and arms, bigger,
//   from the front and both three-quarters: to see the hands) [-gillaShotFrames <n>] [-gillaShotStep <seconds>]
//   [-gillaShotPoses] (StandShow stands only: the frames spread evenly through one loop of the act, each posed
//   exactly with PoseAt instead of waited for). -gillaShotOnly takes several name parts split by '|'.
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering.Universal;
using UnityEngine.SceneManagement;

[InitializeOnLoad]
public static class GillaStandShots
{
    private const string OnKey = "GillaStandShots.on";
    private const string DirKey = "GillaStandShots.dir";
    private const string OnlyKey = "GillaStandShots.only";
    private const string CloseKey = "GillaStandShots.close";
    private const string FramesKey = "GillaStandShots.frames";
    private const string StepKey = "GillaStandShots.step";
    private const string PosesKey = "GillaStandShots.poses";
    private static bool Poses;
    private static int W = 200;
    private static int H = 260;
    private static int Rows = 2;
    private static bool Close;
    private static int Frames = 12;
    private static float Step = 0.5f;
    private const int Solo = 31;   // the layer a stand is drawn on alone
    private const float Warm = 4f;

    private sealed class Target
    {
        public string name;
        public Transform root;
        public Renderer[] renderers;
        public RenderTexture front;
        public RenderTexture side;
        public RenderTexture other;
        public Texture2D sheet;
        public int[] layers;
        public StandShow show;
    }

    private static List<Target> targets;
    private static Camera cam;
    private static float startAt = -1f;
    private static int shot;
    private static bool done;

    static GillaStandShots()
    {
        EditorApplication.update += Tick;
        if (SessionState.GetBool(OnKey, false))
        {
            NetworkBootstrap.TestStayOffline = true;
        }
    }

    [MenuItem("Gilla/Tests/Stand Shots (muted, offline)")]
    public static void Run()
    {
        EditorUtility.audioMasterMute = true;
        string dir = Arg("-gillaShotDir") ?? Path.GetFullPath("Temp/GillaStandShots");
        SessionState.SetBool(OnKey, true);
        SessionState.SetString(DirKey, dir);
        SessionState.SetString(OnlyKey, Arg("-gillaShotOnly") ?? "");
        SessionState.SetBool(CloseKey, System.Array.IndexOf(System.Environment.GetCommandLineArgs(), "-gillaShotClose") >= 0);
        SessionState.SetBool(PosesKey, System.Array.IndexOf(System.Environment.GetCommandLineArgs(), "-gillaShotPoses") >= 0);
        int frames;
        SessionState.SetInt(FramesKey, int.TryParse(Arg("-gillaShotFrames"), out frames) ? frames : 12);
        float step;
        SessionState.SetFloat(StepKey, float.TryParse(Arg("-gillaShotStep"), System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out step) ? step : 0.5f);
        NetworkBootstrap.TestStayOffline = true;
        EditorSceneManager.OpenScene("Assets/Scenes/Main.unity", OpenSceneMode.Single);
        EditorApplication.EnterPlaymode();
    }

    private static string Arg(string name)
    {
        string[] a = System.Environment.GetCommandLineArgs();
        for (int i = 0; i < a.Length - 1; i++)
        {
            if (a[i] == name) return a[i + 1];
        }
        return null;
    }

    private static void Tick()
    {
        if (!SessionState.GetBool(OnKey, false) || !EditorApplication.isPlaying || done) return;
        EditorUtility.audioMasterMute = true;
        if (SceneManager.GetActiveScene().name != "Main") return;
        if (startAt < 0f)
        {
            startAt = Time.time;
            return;
        }
        if (targets == null)
        {
            if (Time.time - startAt < Warm) return;
            Setup();
            startAt = Time.time;
            shot = 0;
            if (Poses)
            {
                // each frame posed exactly, one after another, all in this tick
                System.Reflection.FieldInfo loopField = typeof(StandShow).GetField("loop", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Public);
                // fully faded in, as a stand is once it has been looked at for a moment
                System.Reflection.FieldInfo softenField = typeof(StandShow).GetField("soften", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic);
                for (int f = 0; f < Frames; f++)
                {
                    foreach (Target t in targets)
                    {
                        if (t.show == null) continue;
                        t.show.PoseAt(0f);
                        if (softenField != null) softenField.SetValue(t.show, 1f);
                        if (f == 0) Debug.Log("[StandShots] BODY " + t.show.name);   // the rebuilt StandShow has no DescribeBody (an editor-only helper)
                        float len = loopField != null ? (float)loopField.GetValue(t.show) : 8f;
                        t.show.PoseAt(len * f / Frames);
                        Draw(t);
                        Grab(t, f);
                    }
                }
                Finish();
                return;
            }
        }
        // drawn every frame: a stand only poses while one of its renderers is being drawn
        foreach (Target t in targets) Draw(t);
        if (Time.time - startAt >= shot * Step)
        {
            foreach (Target t in targets) Grab(t, shot);
            shot++;
            if (shot >= Frames) Finish();
        }
    }

    private static void Setup()
    {
        // every place on, and GillaPlaces stopped so it doesn't switch them back off
        GillaPlaces places = Object.FindAnyObjectByType<GillaPlaces>(FindObjectsInactive.Include);
        if (places != null)
        {
            places.enabled = false;
            foreach (GillaPlaces.Place p in places.places)
            {
                foreach (GameObject go in p.roots)
                {
                    if (go != null && !go.activeSelf) go.SetActive(true);
                }
            }
        }
        string only = SessionState.GetString(OnlyKey, "");
        Close = SessionState.GetBool(CloseKey, false);
        Frames = Mathf.Clamp(SessionState.GetInt(FramesKey, 12), 1, 40);
        Step = Mathf.Max(0.05f, SessionState.GetFloat(StepKey, 0.5f));
        W = Close ? 300 : 200;
        H = Close ? 300 : 260;
        Rows = Close ? 3 : 2;
        Poses = SessionState.GetBool(PosesKey, false);
        targets = new List<Target>();
        HashSet<Transform> roots = new HashSet<Transform>();
        foreach (StandShow s in Object.FindObjectsByType<StandShow>(FindObjectsInactive.Exclude, FindObjectsSortMode.None))
        {
            roots.Add(s.transform);
        }
        foreach (Animator a in Object.FindObjectsByType<Animator>(FindObjectsInactive.Exclude, FindObjectsSortMode.None))
        {
            string p = PathOf(a.transform);
            if (!p.Contains("Stand") && !p.Contains("PreviewSpot")) continue;
            if (a.GetComponentInParent<StandShow>() != null) continue;
            roots.Add(a.transform.parent != null ? a.transform.parent : a.transform);
        }
        foreach (Transform r in roots)
        {
            string name = PathOf(r);
            if (only.Length > 0 && System.Array.TrueForAll(only.Split('|'), o => !name.Contains(o))) continue;
            StandShow show = r.GetComponent<StandShow>();
            if (Poses && show == null) continue;
            Target t = new Target { name = name, root = r, renderers = r.GetComponentsInChildren<Renderer>(false), show = show };
            if (Poses)
            {
                // several poses drawn in one frame: the skinned meshes re-skinned for each drawing, not once a frame
                foreach (Renderer x in t.renderers)
                {
                    SkinnedMeshRenderer smr = x as SkinnedMeshRenderer;
                    if (smr != null) smr.forceMatrixRecalculationPerRender = true;
                }
            }
            t.front = new RenderTexture(W, H, 24, RenderTextureFormat.ARGB32);
            t.side = new RenderTexture(W, H, 24, RenderTextureFormat.ARGB32);
            t.other = new RenderTexture(W, H, 24, RenderTextureFormat.ARGB32);
            t.front.antiAliasing = 4;
            t.side.antiAliasing = 4;
            t.other.antiAliasing = 4;
            t.sheet = new Texture2D(W * Frames, H * Rows, TextureFormat.RGB24, false);
            targets.Add(t);
        }
        targets.Sort((x, y) => string.CompareOrdinal(x.name, y.name));

        GameObject camGo = new GameObject("GillaStandShots Camera");
        cam = camGo.AddComponent<Camera>();
        UniversalAdditionalCameraData data = camGo.AddComponent<UniversalAdditionalCameraData>();
        data.renderPostProcessing = false;
        cam.enabled = false;
        cam.fieldOfView = 30f;
        cam.nearClipPlane = 0.05f;
        cam.farClipPlane = 60f;
        cam.cullingMask = 1 << Solo;
        cam.clearFlags = CameraClearFlags.SolidColor;
        cam.backgroundColor = new Color(0.18f, 0.2f, 0.24f);
        Debug.Log("[StandShots] " + targets.Count + " stands: " + string.Join(" | ", targets.ConvertAll(x => x.name)));
        // what each stand's Animator is doing (a stand frozen in its bind pose: no clip playing)
        foreach (Target t in targets)
        {
            foreach (Animator a in t.root.GetComponentsInChildren<Animator>(true))
            {
                string clips = "";
                if (a.isActiveAndEnabled && a.runtimeAnimatorController != null && a.layerCount > 0)
                {
                    foreach (AnimatorClipInfo c in a.GetCurrentAnimatorClipInfo(0))
                    {
                        clips += (c.clip != null ? c.clip.name + "(" + c.clip.length.ToString("0.00") + "s, " + (c.clip.isHumanMotion ? "human" : "generic") + ")" : "null") + " ";
                    }
                }
                Debug.Log("[StandShots] ANIM " + PathOf(a.transform) + " enabled=" + a.isActiveAndEnabled
                    + " ctrl=" + (a.runtimeAnimatorController != null ? a.runtimeAnimatorController.name + " (" + AssetDatabase.GetAssetPath(a.runtimeAnimatorController) + ")" : "none")
                    + " avatar=" + (a.avatar != null ? a.avatar.name + " valid=" + a.avatar.isValid + " human=" + a.avatar.isHuman + " (" + AssetDatabase.GetAssetPath(a.avatar) + ")" : "none")
                    + " init=" + a.isInitialized + " cull=" + a.cullingMode + " speed=" + a.speed + " rootMotion=" + a.applyRootMotion
                    + " clips=[" + clips + "] allClips=" + (a.runtimeAnimatorController != null ? a.runtimeAnimatorController.animationClips.Length : 0));
                // how many of each clip's curves find their bone under this Animator
                if (a.runtimeAnimatorController != null)
                {
                    HashSet<AnimationClip> seen = new HashSet<AnimationClip>();
                    foreach (AnimationClip c in a.runtimeAnimatorController.animationClips)
                    {
                        if (c == null || !seen.Add(c)) continue;
                        EditorCurveBinding[] bs = AnimationUtility.GetCurveBindings(c);
                        int hit = 0;
                        string miss = "";
                        HashSet<string> missed = new HashSet<string>();
                        foreach (EditorCurveBinding b in bs)
                        {
                            if (a.transform.Find(b.path) != null || b.path.Length == 0) hit++;
                            else if (missed.Add(b.path) && missed.Count <= 3) miss += " " + b.path;
                        }
                        Debug.Log("[StandShots] CLIP " + c.name + " (" + AssetDatabase.GetAssetPath(c) + ") bound " + hit + "/" + bs.Length + (missed.Count > 0 ? " missing " + missed.Count + " paths, e.g." + miss : ""));
                    }
                }
            }
        }
    }

    // Frames the stand from where it faces (its forward, level) and from its right.
    private static void Draw(Target t)
    {
        if (t.root == null) return;
        Bounds b = new Bounds(t.root.position, Vector3.one * 0.3f);
        bool any = false;
        foreach (Renderer r in t.renderers)
        {
            if (r == null || !r.enabled || !r.gameObject.activeInHierarchy) continue;
            if (r is ParticleSystemRenderer || r is TrailRenderer || r is LineRenderer) continue;
            if (!any) { b = r.bounds; any = true; }
            else b.Encapsulate(r.bounds);
        }
        if (b.size.magnitude > 8f) b = new Bounds(t.root.position + Vector3.up * 0.8f, new Vector3(1.6f, 2.2f, 1.6f));
        Vector3 fwd = Vector3.ProjectOnPlane(t.root.forward, Vector3.up);
        if (fwd.sqrMagnitude < 1e-4f) fwd = Vector3.forward;
        fwd.Normalize();
        Vector3 right = Vector3.Cross(Vector3.up, fwd);
        float radius = Mathf.Max(0.4f, b.extents.magnitude);
        float dist = radius / Mathf.Sin(cam.fieldOfView * 0.5f * Mathf.Deg2Rad) * 0.95f;
        Vector3 at = b.center;
        if (Close)
        {
            // the chest and arms: the top half of the figure, from nearer
            at += Vector3.up * b.extents.y * 0.25f;
            dist *= 0.62f;
        }
        // only this stand on the camera's layer while it's drawn
        if (t.layers == null || t.layers.Length != t.renderers.Length) t.layers = new int[t.renderers.Length];
        for (int i = 0; i < t.renderers.Length; i++)
        {
            if (t.renderers[i] == null) continue;
            t.layers[i] = t.renderers[i].gameObject.layer;
            t.renderers[i].gameObject.layer = Solo;
        }
        Shoot(at, fwd, dist, t.front);
        Shoot(at, (fwd + right).normalized, dist, t.side);
        if (Rows > 2) Shoot(at, (fwd - right).normalized, dist, t.other);
        for (int i = 0; i < t.renderers.Length; i++)
        {
            if (t.renderers[i] != null) t.renderers[i].gameObject.layer = t.layers[i];
        }
    }

    private static void Shoot(Vector3 at, Vector3 from, float dist, RenderTexture rt)
    {
        cam.transform.position = at + from * dist + Vector3.up * dist * 0.08f;
        cam.transform.LookAt(at);
        cam.aspect = (float)W / H;
        cam.targetTexture = rt;
        cam.Render();
        cam.targetTexture = null;
    }

    private static void Grab(Target t, int frame)
    {
        Copy(t.front, t.sheet, frame * W, H * (Rows - 1));
        Copy(t.side, t.sheet, frame * W, H * (Rows - 2));
        if (Rows > 2) Copy(t.other, t.sheet, frame * W, 0);
    }

    private static void Copy(RenderTexture rt, Texture2D sheet, int x, int y)
    {
        RenderTexture keep = RenderTexture.active;
        RenderTexture.active = rt;
        sheet.ReadPixels(new Rect(0, 0, W, H), x, y, false);
        RenderTexture.active = keep;
    }

    private static void Finish()
    {
        done = true;
        string dir = SessionState.GetString(DirKey, Path.GetFullPath("Temp/GillaStandShots"));
        Directory.CreateDirectory(dir);
        for (int n = 0; n < targets.Count; n++)
        {
            Target t = targets[n];
            t.sheet.Apply(false);
            string file = Path.Combine(dir, n.ToString("00") + "_" + Safe(t.name) + ".png");
            File.WriteAllBytes(file, t.sheet.EncodeToPNG());
        }
        Debug.Log("[StandShots] DONE " + targets.Count + " sheets in " + dir);
        SessionState.SetBool(OnKey, false);
        if (Application.isBatchMode)
        {
            EditorApplication.Exit(0);
        }
        else
        {
            EditorApplication.ExitPlaymode();
        }
    }

    private static string Safe(string path)
    {
        string[] parts = path.Split('/');
        int from = Mathf.Max(0, parts.Length - 3);
        string s = string.Join("_", parts, from, parts.Length - from);
        foreach (char c in Path.GetInvalidFileNameChars()) s = s.Replace(c, '-');
        return s.Replace(' ', '-');
    }

    private static string PathOf(Transform t)
    {
        string s = t.name;
        while (t.parent != null)
        {
            t = t.parent;
            s = t.name + "/" + s;
        }
        return s;
    }
}
