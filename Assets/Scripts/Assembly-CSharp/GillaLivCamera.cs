// ORIGINAL PROJECT ATTRIBUTION
// Please preserve the original developer credits and attribution.
// This project contains substantial restoration, development,
// optimization, and implementation work by the credited developer.
// Future modifications and contributions should retain existing
// attribution and acknowledge the original work.

// Rebuilt from the decompiled build (GillaLivCamera: fields, state, docking, flying to you, X button,
// showing/hiding, LIV start-up and its events). The rest of the class is in GillaLivCamera.Use.cs
// (keys, presses, photo/REC, render hooks), GillaLivCamera.Stream.cs (LateUpdate, going live, LensHud)
// and GillaLivCamera.Screen.cs (the screen page).
//
// The LIV camera: a camcorder you pick up off the base desk (a GillaItem, local to you) that films
// through LIV (LCK). It rests in a dock (its own seat, or the nearest switched-on GillaLivDock).
// X on the left controller, tapped while you own it: brings it to you from its dock or from hiding,
// otherwise hides it (hidden it keeps filming). Let go of it near its seat and it docks. It docks itself
// again when you change place (GillaPlaces) or walk away from it (25 m), unless it's filming.
using System;
using System.Collections.Generic;
using System.Threading;
using Liv.Lck;
using Liv.Lck.Core;
using Liv.Lck.DependencyInjection;
using Liv.Lck.Settings;
using UnityEngine;
using UnityEngine.InputSystem.Controls;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.XR;

[DefaultExecutionOrder(-50)]
public partial class GillaLivCamera : MonoBehaviour, ILckMonitor
{
    public enum Mode
    {
        Selfie,
        FirstPerson,
        ThirdPerson
    }

    public enum StreamStep
    {
        Off,
        Checking,
        Code,
        Pick,
        Ready,
        Live,
        Trouble
    }

    [Tooltip("Its mesh: the screen and the tally lamps are among its materials (screenSlot, tallySlot).")]
    public Renderer body;
    public int screenSlot = -1;
    public int tallySlot = -1;
    [Tooltip("Where its two lenses are and where each looks (the model's empties), and which way is its up.")]
    public Transform selfieEye;
    [Tooltip("Where its two lenses are and where each looks (the model's empties), and which way is its up.")]
    public Transform selfieAim;
    [Tooltip("Where its two lenses are and where each looks (the model's empties), and which way is its up.")]
    public Transform lensEye;
    [Tooltip("Where its two lenses are and where each looks (the model's empties), and which way is its up.")]
    public Transform lensAim;
    [Tooltip("Where its two lenses are and where each looks (the model's empties), and which way is its up.")]
    public Transform upMark;
    [Tooltip("Where it rests in its dock, and how it's turned there (the dock's empties: its front toward SeatAim, its top toward SeatUp). The base desk's: a mode's lobby has its own (GillaLivDock).")]
    public Transform seat;
    [Tooltip("Where it rests in its dock, and how it's turned there (the dock's empties: its front toward SeatAim, its top toward SeatUp). The base desk's: a mode's lobby has its own (GillaLivDock).")]
    public Transform seatAim;
    [Tooltip("Where it rests in its dock, and how it's turned there (the dock's empties: its front toward SeatAim, its top toward SeatUp). The base desk's: a mode's lobby has its own (GillaLivDock).")]
    public Transform seatUp;
    [Tooltip("The touch screen's buttons, by id (Buttons).")]
    public PressKey[] keys;
    [Tooltip("Assets/Gilla/Fonts: GillaOS's (PixelOperatorHB8), and everything else's (GillaLCD).")]
    public TextAsset titleFont;
    [Tooltip("Assets/Gilla/Fonts: GillaOS's (PixelOperatorHB8), and everything else's (GillaLCD).")]
    public TextAsset textFont;
    [Tooltip("The video's sizes on each headset (Assets/Gilla/LIV/GillaLckQuality.asset).")]
    public LckQualityConfig quality;
    [Tooltip("LIV's own sounds (its package's Art/Audio).")]
    public AudioClip startSound;
    [Tooltip("LIV's own sounds (its package's Art/Audio).")]
    public AudioClip saveSound;
    [Tooltip("LIV's own sounds (its package's Art/Audio).")]
    public AudioClip shutterSound;


    // The screen's page, 320 x 200 (the screen is 16:10), y down; the boxes match the keys on the model.
    // RECOVERY: kept for the screen code (W/H are literals in the build, not fields).
    private const int W = 320;
    private const int H = 200;
    public static readonly RectInt Preview = new RectInt(4, 30, 208, 117);
    public static readonly RectInt PortraitPreview = new RectInt(75, 30, 66, 117);
    public static readonly (string id, RectInt box)[] Buttons = new (string, RectInt)[]
    {
        ("SELFIE", new RectInt(4, 4, 67, 22)),
        ("FIRST", new RectInt(73, 4, 69, 22)),
        ("THIRD", new RectInt(144, 4, 68, 22)),
        ("FOV-", new RectInt(216, 42, 30, 28)),
        ("FOV+", new RectInt(286, 42, 30, 28)),
        ("ROW-", new RectInt(216, 98, 30, 28)),
        ("ROW+", new RectInt(286, 98, 30, 28)),
        ("MIC", new RectInt(4, 152, 50, 44)),
        ("FLIP", new RectInt(58, 152, 50, 44)),
        ("QUALITY", new RectInt(112, 152, 50, 44)),
        ("PHOTO", new RectInt(166, 152, 46, 44)),
        ("REC", new RectInt(216, 152, 100, 44)),
        ("PORTRAIT", new RectInt(216, 129, 100, 20)),
        ("STREAM", new RectInt(216, 4, 100, 22))
    };

    // Tests stand in for LIV's recorder, its account services and its streamer.
    public static Func<bool> StartForTest;
    public static Func<bool> StopForTest;
    public static bool? RecordingForTest;
    public static ILckCore CoreForTest;
    public static bool? LiveForTest;

    private static readonly int BaseMap = Shader.PropertyToID("_BaseMap");
    private static readonly int PreviewTex = Shader.PropertyToID("_Preview");
    private static readonly int PreviewOn = Shader.PropertyToID("_PreviewOn");
    private static readonly int PreviewBox = Shader.PropertyToID("_PreviewBox");
    private static readonly int BaseColor = Shader.PropertyToID("_BaseColor");

    // LIV's service is one for the whole game (started once, the first time a camera wakes).
    private static ILckService service;
    private static string trouble;
    private static bool started;
    private static float savingSince = -1f;
    private static float savingFor;
    private static float startingSince = 0f;
    private static float recordingSince = 0f;

    private GillaItem item;
    private GillaLivLens lens;
    private bool docked = true;
    private bool awake;
    private bool wasHeld;
    private bool hooked;
    private bool monitorOn;
    private bool activeSet;
    private bool presetDone;
    private bool dirty = true;
    private int startedIn = -1;
    private float farSince = -1f;
    private float noticeUntil;
    private float flashUntil;
    private float pressedUntil;
    private float nextDraw;
    private string notice;
    private string pressedId;
    private Color32[] noticeColours;
    private Mode mode;
    // RECOVERY: unsure - the build copies the three FOVs from a constant array the dump doesn't show.
    private readonly int[] fov = new int[] { 70, 90, 80 };
    private readonly int[] smooth = new int[] { 1, 3, 0 };
    private float distance = 2f;
    private bool selfieBack;
    private bool thirdFront = true;
    private bool mic = true;
    private bool portrait;
    private List<QualityOption> options;
    private int qualityAt;
    private Vector3 deviceFront;
    private Vector3 deviceUp;
    private Vector3 lensPos;
    private Quaternion lensRot;
    private bool lensPlaced;
    private RenderTexture seen;
    private Texture2D tex;
    private Color32[] px;
    private string shown;
    private ScreenFont title;
    private ScreenFont text;
    private MaterialPropertyBlock screenBlock;
    private MaterialPropertyBlock tallyBlock;
    private readonly Queue<Action> later = new Queue<Action>();
    // RECOVERY: unsure - the trail's second size comes from a constant the dump doesn't show (trailTime has 10).
    private readonly Vector3[,] tipTrail = new Vector3[2, 10];
    private readonly float[] trailTime = new float[10];
    private int trailHead = -1;
    private int trailCount;
    private Transform[] tips;
    private Rigidbody you;
    private Transform[] apeTips;
    private Transform[] monsterTips;
    private bool onMonster;
    private bool testTips;
    private float flyT = -1f;
    private bool equipped;
    private bool hidden;
    private bool xWas;
    private bool xSpoilt;
    private bool recNow;
    private bool streamNow;
    private float xDownAt;
    private readonly List<Renderer> hiddenLooks = new List<Renderer>();
    private static readonly List<InputDevice> lefts = new List<InputDevice>();
    private Camera eyesCam;
    private UniversalAdditionalCameraData eyesData;
    private Vector3 thirdOffset;
    private Renderer[] ownLooks;
    private static int solidMask;
    private static int firstPersonLayer = -2;
    private static int mirrorOnlyLayer = -1;
    private static int rigLayer = -1;
    private Vector3 flyFrom;
    private Vector3 flyTo;
    private Quaternion flyFromTurn;
    private Quaternion flyToTurn;

    private static readonly Color32[] Silver = new Color32[] { C(255, 255, 255), G(200), G(140) };
    private static readonly Color32[] Milk = new Color32[] { C(255, 255, 255), G(205) };
    private static readonly Color32[] Orange = new Color32[] { C(255, 190, 105), C(240, 120, 25) };
    private static readonly Color32[] Lime = new Color32[] { C(140, 255, 110), C(40, 215, 40) };
    private static readonly Color32[] Grey = new Color32[] { G(200), G(170) };
    private static readonly Color32[] Dim = new Color32[] { G(124), G(94) };
    private static readonly Color32[] Red = new Color32[] { C(255, 110, 95), C(225, 35, 25) };
    private static readonly Color32 Shadow = G(48);
    private static readonly Color32 Clear = default(Color32);
    private static readonly Color32 ButtonFill = G(22);
    private static readonly Color32 ButtonLit = G(70);
    private static readonly Color32 PickedFill = G(56);
    private static readonly Color32 RecFill = C(150, 14, 10);
    private static readonly Color32 Band = new Color32(0, 0, 0, 170);

    private int dockedIn = -1;
    private static readonly List<Renderer> pinned = new List<Renderer>();
    private LensHud lensHud;
    private readonly PressKey[] poked = new PressKey[2];
    private StreamStep streamStep;
    private string streamCode;
    private string streamTrouble;
    private string streamHint;
    private string streamDetail;
    private bool setupWanted;
    private CancellationTokenSource setupStop;
    private ILckCore core;
    private float liveSince = -1f;
    private bool livDown;
    private string awayWords;

    public bool Docked { get { return docked; } }
    public bool IsAwake { get { return awake; } }
    public bool Hidden { get { return hidden; } }
    public bool Equipped { get { return equipped; } }
    public static GillaLivCamera Yours { get; private set; }
    public Mode Filming { get { return mode; } }
    public bool Flipped { get { return mode == Mode.ThirdPerson ? !thirdFront : selfieBack; } }
    public int Fov { get { return fov[(int)mode]; } }
    public float Distance { get { return distance; } }
    public int Smoothing { get { return mode == Mode.ThirdPerson ? 0 : smooth[(int)mode]; } }
    public bool Mic { get { return mic; } }
    public bool Portrait { get { return portrait; } }
    public RectInt Picture { get { return portrait ? PortraitPreview : Preview; } }
    public bool MadeKeys { get; private set; }

    public string QualityName
    {
        get
        {
            if (options != null && options.Count > 0) return options[qualityAt].Name;
            return "";
        }
    }

    public bool Recording
    {
        get
        {
            if (RecordingForTest.HasValue) return RecordingForTest.GetValueOrDefault();
            if (service == null) return false;
            return Ok(service.IsRecording());
        }
    }

    public static bool Saving
    {
        get { return savingSince >= 0f && Time.unscaledTime - savingSince < savingFor; }
    }

    public static bool Starting
    {
        get { return startingSince >= 0f && Time.unscaledTime - startingSince < 5f; }
    }

    public string Notice { get { return Time.unscaledTime - noticeUntil < 0f ? notice : ""; } }
    public GillaLivLens Lens { get { return lens; } }
    public RenderTexture PreviewTexture { get { return seen; } }
    public Texture2D Page { get { return tex; } }
    public string Trouble { get { return trouble; } }
    public string LastSaved { get; private set; }
    public int PhotosSaved { get; private set; }
    public int VideosSaved { get; private set; }
    public int PressesRefused { get; private set; }
    public string LastRefusal { get; private set; }
    public StreamStep Stream { get { return streamStep; } }
    public string StreamCode { get { return streamCode; } }
    public bool LivDown { get { return livDown; } }
    public string StreamTrouble { get { return streamTrouble; } }
    public string StreamHint { get { return streamHint; } }
    public string StreamDetail { get { return streamDetail; } }

    public bool Streaming
    {
        get
        {
            if (LiveForTest.HasValue) return LiveForTest.GetValueOrDefault();
            if (service == null) return false;
            return Ok(service.IsStreaming());
        }
    }

    // Only where LIV's encoder works: Quest (Vulkan / GLES3) and Windows (D3D11 / Vulkan / OpenGL core).
    public static bool CanRecordHere
    {
        get
        {
            GraphicsDeviceType api = SystemInfo.graphicsDeviceType;
            RuntimePlatform p = Application.platform;
            if (p == RuntimePlatform.WindowsPlayer || p == RuntimePlatform.WindowsEditor)
                return api == GraphicsDeviceType.Vulkan || api == GraphicsDeviceType.Direct3D11 || api == GraphicsDeviceType.OpenGLCore;
            if (p == RuntimePlatform.Android)
                return api == GraphicsDeviceType.Vulkan || api == GraphicsDeviceType.OpenGLES3;
            return false;
        }
    }

    // The screen LIV draws into (ILckMonitor).
    public string MonitorId { get { return "GillaLivScreen"; } }

    public static int LensHudDrawn { get { return LensHud.Drawn; } }

    private static Color32 C(byte r, byte g, byte b)
    {
        return new Color32(r, g, b, 255);
    }

    private static Color32 G(byte v)
    {
        return new Color32(v, v, v, 255);
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void Fresh()
    {
        service = null;
        trouble = null;
        started = false;
        Yours = null;
        startingSince = 0f;
        recordingSince = 0f;
        savingSince = -1f;
        pinned.Clear();
    }

    private void Awake()
    {
        // It's loose in the world (not under the desk), so it stays where it's left.
        if (Application.isPlaying && transform.parent != null) transform.SetParent(null, true);
        item = GetComponent<GillaItem>();
        if (item != null)
        {
            item.Floats = true;
            item.Passes = true;
            item.ForMonsters = true;
        }
        Vector3 at = transform.position;
        // Which way the device faces and which way is its top, in its own space.
        if (selfieEye != null && selfieAim != null)
            deviceFront = transform.InverseTransformDirection(selfieAim.position - selfieEye.position).normalized;
        if (upMark != null)
            deviceUp = transform.InverseTransformDirection(upMark.position - at).normalized;
        if (deviceFront == Vector3.zero) deviceFront = Vector3.forward;
        if (deviceUp == Vector3.zero) deviceUp = Vector3.up;
        if (Application.isPlaying) AddMissingKeys();
        if (keys != null && keys.Length > 0 && keys[0] != null) apeTips = keys[0].fingertips;
        ownLooks = GetComponentsInChildren<Renderer>(true);
        if (Application.isPlaying)
        {
            transform.SetParent(null, true);
            Dock();
        }
        Yours = this;
    }

    // The model has no key for a button the screen has (e.g. STREAM): make one, placed and sized from the
    // SELFIE, MIC and REC keys (page position -> the keys' local space).
    private void AddMissingKeys()
    {
        if (keys == null) return;
        Dictionary<string, PressKey> byId = new Dictionary<string, PressKey>();
        foreach (PressKey k in keys)
        {
            if (k != null && !string.IsNullOrEmpty(k.id)) byId[k.id] = k;
        }
        List<PressKey> made = new List<PressKey>();
        foreach ((string id, RectInt box) in Buttons)
        {
            if (byId.ContainsKey(id)) continue;
            if (!byId.TryGetValue("SELFIE", out PressKey a)) return;
            if (!byId.TryGetValue("MIC", out PressKey b)) return;
            if (!byId.TryGetValue("REC", out PressKey c)) return;
            Vector2 ma = Middle("SELFIE");
            Vector2 mb = Middle("MIC");
            Vector2 mc = Middle("REC");
            Vector3 pa = a.transform.localPosition;
            Vector3 pb = b.transform.localPosition;
            Vector3 pc = c.transform.localPosition;
            Vector2 d1 = mb - ma;
            Vector2 d2 = mc - ma;
            float det = d1.x * d2.y - d1.y * d2.x;
            if (Mathf.Abs(det) < 1f) return;
            Transform parent = a.transform.parent;
            GameObject from = a.gameObject;
            Vector2 m = box.center - ma;
            float u = (m.x * d2.y - m.y * d2.x) / det;
            float v = (d1.x * m.y - d1.y * m.x) / det;
            Vector3 local = pa + (pb - pa) * u + (pc - pa) * v;
            Vector3 where = parent.TransformPoint(local);
            Quaternion turn = parent.rotation * a.transform.localRotation;
            GameObject go = Instantiate(from, where, turn, parent);
            PressKey key = go.GetComponent<PressKey>();
            key.name = "Key " + id;
            key.id = id;
            BoxCollider boxFrom = a.GetComponent<BoxCollider>();
            BoxCollider boxTo = key.GetComponent<BoxCollider>();
            if (boxFrom != null && boxTo != null)
            {
                RectInt like = Buttons[Index("SELFIE")].box;
                Vector3 size = boxFrom.size;
                boxTo.size = new Vector3(size.x * box.width / like.width, size.y * box.height / like.height, size.z);
            }
            made.Add(key);
        }
        if (made.Count == 0) return;
        List<PressKey> all = new List<PressKey>(keys);
        all.AddRange(made);
        keys = all.ToArray();
        MadeKeys = true;
    }

    private static int Index(string id)
    {
        for (int i = 0; i < Buttons.Length; i++)
        {
            if (Buttons[i].id == id) return i;
        }
        return -1;
    }

    private static Vector2 Middle(string id)
    {
        return Buttons[Index(id)].box.center;
    }

    private void OnDestroy()
    {
        if (Yours == this) Yours = null;
        Hook(false);
        if (monitorOn && ReferenceEquals(LckMediator.GetMonitorById("GillaLivScreen"), this)) LckMediator.UnregisterMonitor(this);
        if (lens != null) Destroy(lens.gameObject);
        if (service != null && Recording) service.StopRecording();
        if (service != null && Streaming && !LiveForTest.HasValue) service.StopStreaming();
        StopSetup(true);
        if (tex != null) Destroy(tex);
    }

    // Back in its dock: its seat turned the dock's way.
    public void Dock()
    {
        if (hidden)
        {
            hidden = false;
            Showing(true);
            shown = null;
            dirty = true;
        }
        (Transform s, Transform aim, Transform up) = SeatHere();
        if (s != null && aim != null && up != null)
        {
            Quaternion seatTurn = Quaternion.LookRotation(aim.position - s.position, up.position - s.position);
            Quaternion own = Quaternion.LookRotation(deviceFront, deviceUp);
            transform.SetPositionAndRotation(s.position, seatTurn * Quaternion.Inverse(own));
        }
        docked = true;
        dockedIn = GillaPlaces.Current;
        farSince = -1f;
    }

    // The nearest dock to your eyes: its own (if switched on) or a switched-on GillaLivDock.
    private (Transform, Transform, Transform) SeatHere()
    {
        Vector3 eyes = Vector3.zero;
        Camera main = Camera.main;
        if (main != null) eyes = main.transform.position;
        Transform s = seat;
        Transform aim = seatAim;
        Transform up = seatUp;
        float best = float.MaxValue;
        if (seat != null && seat.gameObject.activeInHierarchy) best = (seat.position - eyes).sqrMagnitude;
        foreach (GillaLivDock d in GillaLivDock.On)
        {
            if (d == null || d.seat == null || d.seatAim == null || d.seatUp == null) continue;
            float far = (d.seat.position - eyes).sqrMagnitude;
            if (far < best)
            {
                best = far;
                s = d.seat;
                aim = d.seatAim;
                up = d.seatUp;
            }
        }
        return (s, aim, up);
    }

    // Fly to just in front of your eyes, a little low, looking back at you (now: be there at once).
    public void ComeToYou(bool now = false)
    {
        Camera main = Camera.main;
        if (main == null) return;
        if (item != null && item.Hand >= 0) return;
        Transform head = main.transform;
        Vector3 ahead = Vector3.ProjectOnPlane(head.forward, Vector3.up);
        if (ahead.sqrMagnitude < 0.0001f) ahead = Vector3.ProjectOnPlane(head.up, Vector3.up);
        ahead = ahead.normalized;
        float scale = Mathf.Max(head.lossyScale.y, 1f);
        Vector3 to = head.position + ahead * 0.5f * scale - Vector3.up * 0.15f * scale;
        Vector3 eyes = head.position;
        Vector3 way = to - eyes;
        float reach = way.magnitude;
        Vector3 dir = way.normalized;
        if (Physics.SphereCast(eyes, 0.15f, dir, out RaycastHit hit, reach, Solid(), QueryTriggerInteraction.Ignore))
            to = head.position + dir * Mathf.Max(hit.distance - 0.05f, 0.2f);
        flyTo = to;
        flyToTurn = Quaternion.LookRotation(head.position - to, Vector3.up) * Quaternion.Inverse(Quaternion.LookRotation(deviceFront, deviceUp));
        if (now)
        {
            flyFrom = flyTo;
            flyFromTurn = flyToTurn;
        }
        else
        {
            flyFrom = transform.position;
            flyFromTurn = transform.rotation;
        }
        flyT = 0f;
        docked = false;
        farSince = -1f;
        startedIn = GillaPlaces.Current;
        dirty = true;
    }

    private void Fly()
    {
        if (flyT < 0f) return;
        if (item != null && item.Hand >= 0)
        {
            flyT = -1f;
            return;
        }
        flyT = Mathf.Min(flyT + Time.unscaledDeltaTime / 0.3f, 1f);
        float e = flyT * flyT * (3f - 2f * flyT);
        transform.SetPositionAndRotation(Vector3.Lerp(flyFrom, flyTo, e), Quaternion.Slerp(flyFromTurn, flyToTurn, e));
        if (flyT >= 1f) flyT = -1f;
    }

    public void GoHome()
    {
        if (item != null && item.Hand >= 0) GillaHands.Drop(item);
        Dock();
    }

    private void Update()
    {
        FollowMonsterTips();
        Trace();
        // Run what LIV's callbacks left for the main thread.
        while (true)
        {
            Action a;
            lock (later)
            {
                if (later.Count == 0) break;
                a = later.Dequeue();
            }
            a();
        }
        if (XRSettings.isDeviceActive)
        {
            ReadLeft(out bool x, out float grip);
            XInput(x, grip);
        }
        Fly();
        bool held = item != null && item.Hand >= 0;
        if (held)
        {
            docked = false;
            equipped = true;
        }
        else if (wasHeld)
        {
            LetGo();
        }
        wasHeld = held;
        recNow = Recording;
        streamNow = Streaming;
        if (streamStep == StreamStep.Live && !streamNow) streamStep = StreamStep.Ready;
        bool filming = recNow || streamNow;
        Transform head = Camera.main != null ? Camera.main.transform : null;
        float away = 0f;
        if (head != null) away = Vector3.Distance(head.position, transform.position);
        bool moved = startedIn >= 0 && GillaPlaces.Current >= 0 && GillaPlaces.Current != startedIn;
        // On its stand and you went somewhere else: it follows to that place's dock.
        if (docked && !filming && GillaPlaces.Current >= 0 && GillaPlaces.Current != dockedIn) Dock();
        bool on;
        if (held || docked || filming)
        {
            farSince = -1f;
            if (filming) on = true;
            else on = WantsAwake(held, away);
        }
        else
        {
            if (away > 25f || moved)
            {
                if (farSince < 0f) farSince = Time.unscaledTime;
                else if (moved && equipped)
                {
                    // You went to another place with it: it comes along.
                    if (Time.unscaledTime - farSince > 0.3f) ComeToYou(true);
                }
                else if (Time.unscaledTime - farSince > 2f)
                {
                    Dock();
                }
            }
            else
            {
                farSince = -1f;
            }
            on = WantsAwake(held, away);
        }
        if (awake != on) SetAwake(on);
        bool show = awake && !hidden;
        if (keys != null)
        {
            for (int i = 0; i < keys.Length; i++)
            {
                PressKey k = keys[i];
                if (k != null && k.gameObject.activeSelf != show) k.gameObject.SetActive(show);
            }
        }
        if (!hidden)
        {
            Tally(filming);
            Redraw();
        }
    }

    // Awake (its screen on, LIV ready) when it's out of its dock and shown, and you're within 8 m or hold it.
    // (The build inlines this; a helper here for the two places that use it.)
    private bool WantsAwake(bool held, float away)
    {
        if (docked || hidden) return false;
        return away < 8f || held;
    }

    private void LetGo()
    {
        startedIn = GillaPlaces.Current;
        if (hidden) return;
        Transform s = SeatHere().Item1;
        if (s != null && (transform.position - s.position).sqrMagnitude < 0.0625f)
        {
            equipped = false;
            Dock();
        }
    }

    // X (primary button) and the grip on the left controller, from XR input and from the Input System.
    private static void ReadLeft(out bool x, out float grip)
    {
        x = false;
        grip = 0f;
        lefts.Clear();
        InputDevices.GetDevicesWithCharacteristics(InputDeviceCharacteristics.Left | InputDeviceCharacteristics.Controller, lefts);
        foreach (InputDevice d in lefts)
        {
            if (!d.isValid) continue;
            if (d.TryGetFeatureValue(CommonUsages.primaryButton, out bool b) && b) x = true;
            if (d.TryGetFeatureValue(CommonUsages.grip, out float g) && g > grip) grip = g;
        }
        UnityEngine.InputSystem.XR.XRController left = UnityEngine.InputSystem.XR.XRController.leftHand;
        if (left == null) return;
        ButtonControl button = left.TryGetChildControl<ButtonControl>("primaryButton");
        if (button != null && button.isPressed) x = true;
        AxisControl axis = left.TryGetChildControl<AxisControl>("grip");
        if (axis != null)
        {
            float g = axis.ReadValue();
            if (g > grip) grip = g;
        }
    }

    // A tap of X (down and up within half a second, not while gripping) is TapX.
    private void XInput(bool down, float grip)
    {
        if (down)
        {
            if (!xWas)
            {
                xSpoilt = grip >= 0.5f;
                xDownAt = Time.unscaledTime;
            }
            else if (grip >= 0.5f)
            {
                xSpoilt = true;
            }
        }
        else if (xWas && !xSpoilt && Time.unscaledTime - xDownAt <= 0.5f)
        {
            TapX();
        }
        xWas = down;
    }

    public void XInputForTest(bool down, float grip)
    {
        XInput(down, grip);
    }

    public void TapX()
    {
        if (!equipped) return;
        if (hidden)
        {
            hidden = false;
            Showing(true);
            shown = null;
            dirty = true;
            ComeToYou(false);
        }
        else if (docked)
        {
            ComeToYou(false);
        }
        else
        {
            Hide();
        }
        InputDevice left = InputDevices.GetDeviceAtXRNode(XRNode.LeftHand);
        if (left.isValid) left.SendHapticImpulse(0u, 0.35f, 0.05f);
    }

    private void Hide()
    {
        if (item != null && item.Hand >= 0) GillaHands.Drop(item);
        flyT = -1f;
        hidden = true;
        Showing(false);
    }

    private void Show()
    {
        hidden = false;
        Showing(true);
        shown = null;
        dirty = true;
    }

    // Hidden: its renderers off (remembering which were on), and the item can't be grabbed.
    private void Showing(bool on)
    {
        if (on)
        {
            foreach (Renderer r in hiddenLooks)
            {
                if (r != null) r.enabled = true;
            }
            hiddenLooks.Clear();
        }
        else
        {
            hiddenLooks.Clear();
            foreach (Renderer r in GetComponentsInChildren<Renderer>())
            {
                if (r != null && r.enabled)
                {
                    r.enabled = false;
                    hiddenLooks.Add(r);
                }
            }
        }
        if (item == null) return;
        item.enabled = on;
        Collider[] colliders = item.Colliders;
        if (colliders == null) return;
        foreach (Collider c in colliders)
        {
            if (c != null) c.enabled = on;
        }
    }

    private void SetAwake(bool on)
    {
        awake = on;
        dirty = true;
        if (on && Service() != null) Ready();
        if (service != null && !Recording && !Streaming) service.SetPreviewActive(on);
        if (on)
        {
            ResumeSetup();
        }
        else
        {
            lensPlaced = false;
            StopSetup(false);
        }
    }

    // LIV's services, started (with our quality list) the first time a camera wakes.
    private ILckService Service()
    {
        if (service != null) return service;
        if (started) return service;
        started = true;
        try
        {
            LckDiContainer container = LckDiContainer.Instance;
            if (!container.HasService<ILckService>()) LckServiceInitializer.ConfigureServices(container, quality, null);
            service = container.GetService<ILckService>();
            if (service == null) trouble = "LIV DIDN'T START";
        }
        catch (Exception e)
        {
            trouble = "LIV DIDN'T START";
            Debug.LogWarning("[GillaLivCamera] LIV's camera didn't start: " + e.Message);
        }
        return service;
    }

    // Our lens and screen into LIV, its events hooked, and (once) its sound, quality and sounds set.
    private void Ready()
    {
        if (lens == null)
        {
            lens = GillaLivLens.Make();
            lensPlaced = false;
        }
        if (!monitorOn)
        {
            monitorOn = true;
            if (LckMediator.GetMonitorById("GillaLivScreen") == null) LckMediator.RegisterMonitor(this);
        }
        if (!activeSet)
        {
            LckResult r = service.SetActiveCamera("GillaLivLens", "GillaLivScreen");
            activeSet = r.Success;
            if (!activeSet) Debug.LogWarning("[GillaLivCamera] LIV wouldn't take its lens: " + r.Message);
        }
        Hook(true);
        if (presetDone) return;
        presetDone = true;
        service.SetGameAudioCaptureActive(true);
        // RECOVERY: the build sets limiter type 2, which this LCK package's enum doesn't name.
        LckSettings.Instance.AudioLimiter = (LckSettings.LimiterType)2;
        service.SetMicrophoneCaptureActive(mic);
        if (quality != null) options = quality.GetQualityOptionsForSystem();
        qualityAt = Picked(options, PlayerPrefs.GetString("GillaLivQuality", ""));
        if (Recording || Starting)
        {
            AsLivHasIt();
        }
        else if (!Apply(qualityAt, portrait))
        {
            service.SetCameraOrientation(portrait ? LckCameraOrientation.Portrait : LckCameraOrientation.Landscape);
        }
        AudioClip[] sounds = new AudioClip[] { startSound, saveSound, shutterSound };
        foreach (AudioClip clip in sounds)
        {
            if (clip != null) service.PreloadDiscreetAudio(clip, 0.6f, false);
        }
    }

    private void Hook(bool on)
    {
        if (service == null || hooked == on) return;
        hooked = on;
        if (on) service.OnRecordingStarted += Started; else service.OnRecordingStarted -= Started;
        if (on) service.OnRecordingStopped += Stopped; else service.OnRecordingStopped -= Stopped;
        if (on) service.OnRecordingSaved += Saved; else service.OnRecordingSaved -= Saved;
        if (on) service.OnPhotoSaved += PhotoSaved; else service.OnPhotoSaved -= PhotoSaved;
        if (on) service.OnLowStorageSpace += LowStorage; else service.OnLowStorageSpace -= LowStorage;
        if (on) service.OnStreamingStarted += StreamStarted; else service.OnStreamingStarted -= StreamStarted;
        if (on) service.OnStreamingStopped += StreamStopped; else service.OnStreamingStopped -= StreamStopped;
        if (on) LckMonoBehaviourMediator.OnApplicationLifecycleEvent += Lifecycle;
        else LckMonoBehaviourMediator.OnApplicationLifecycleEvent -= Lifecycle;
    }

    private void OnEnable()
    {
        RenderPipelineManager.beginCameraRendering += BeforeCamera;
        RenderPipelineManager.endCameraRendering += AfterCamera;
        if (keys == null) return;
        foreach (PressKey k in keys)
        {
            if (k == null) continue;
            k.Pressed += OnKey;
            k.Allow = AllowPress;
        }
    }

    private void OnDisable()
    {
        RenderPipelineManager.beginCameraRendering -= BeforeCamera;
        RenderPipelineManager.endCameraRendering -= AfterCamera;
        if (lens != null) AfterCamera(default(ScriptableRenderContext), lens.Cam);
        if (keys == null) return;
        foreach (PressKey k in keys)
        {
            if (k == null) continue;
            k.Pressed -= OnKey;
            k.Allow = null;
        }
    }
}
