// ORIGINAL PROJECT ATTRIBUTION
// Please preserve the original developer credits and attribution.
// This project contains substantial restoration, development,
// optimization, and implementation work by the credited developer.
// Future modifications and contributions should retain existing
// attribution and acknowledge the original work.

// Restored for the rebuilt project from the shipped build's metadata (no method bodies survived).
// The LIV camera: a camcorder you pick up off the base desk (a GillaItem, local to you) that films
// through LIV (LCK). Its touch screen (Gilla/LivScreen: the page it draws over LIV's live picture)
// has the keys:
//   SELFIE / FIRST / THIRD   what it films: its own lens (the screen-side one, or flipped, the back
//                            one), your eyes, or a camera following you (behind you, or flipped, in
//                            front looking back);
//   FOV- / FOV+              the lens's field of view, per mode;
//   ROW- / ROW+              the second row: how far the third-person camera follows, otherwise how
//                            smooth the lens moves;
//   PORTRAIT, MIC, FLIP, QUALITY (the video's size, GillaLckQuality), PHOTO, REC,
//   LIVE (made on the screen at start-up: the model has no key there) - going live through LIV.
// It rests in a dock (the base desk's seat, or a mode lobby's GillaLivDock). X on the left controller:
//  - on its stand and not filming, X does nothing: it stays there showing GILLACAM / PICK ME UP TO FILM
//    (you pick it up to film);
//  - while it films (REC or live), a tap hides it (it keeps filming) and the next tap shows it again;
//    on its stand it hides and shows right there, and put back on its stand it always shows;
//  - otherwise (off its stand, not filming): a tap brings it to you, a tap by you hides it, a tap while
//    it's hidden brings it back; held, it goes home.
// Its screen, as the shipped GillaCAM's: SELFIE / 1ST PERSON / 3RD PERSON and STREAM along the top, PREVIEW
// over the picture, FOV and SMOOTH (DISTANCE in third person) steppers and PORTRAIT OFF / ON on the right,
// MIC, FLIP, the quality (e.g. SD 30 over 720P30), PHOTO and REC along the foot.
// Let go of it and it stays in the air where you left it; let go of it by its dock and it docks.
// The others see it in your hand or where you left it (ForOthers -> NetworkApe -> GillaLivCameraRemote).
//
// LIV here is LCK 1.4.7 with tv.liv.lck-streaming, the shipped build's set:
//  - LIV's services come from its DI container (LckServiceInitializer.ConfigureServices with the
//    quality asset, the first time the camera wakes); the lens is an ILckCamera and the screen an
//    ILckMonitor, both registered with LckMediator;
//  - recording, photos, quality (a recording and a streaming size per option), portrait, the mic
//    and the live preview are ILckService's;
//  - going live is LIV's own flow, through ILckCore (the steps of StreamStep): checking the LIV
//    account, a login code to enter in LIV Hub, waiting while the user picks where to stream, then
//    ILckService.StartStreaming / StopStreaming. Trouble (no backend, too many requests, a missing
//    tracking id...) is said on the screen and tried again later, as LIV's own controller does;
//  - head-locked things pinned to the lens (Pin) are drawn into LIV's picture by a render pass of
//    the lens's own (LensHud); things for your eyes only (EyesOnly) are left out of it.
// If LIV can't start, the camera still shows its own preview and saves photos itself (GillaGallery),
// and refuses REC and LIVE with the reason.
using System;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using Liv.Lck;
using Liv.Lck.Core;
using Liv.Lck.DependencyInjection;
using Liv.Lck.Recorder;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.RenderGraphModule;
using UnityEngine.Rendering.Universal;
using UnityEngine.XR;

[DefaultExecutionOrder(-50)]
public class GillaLivCamera : MonoBehaviour, ILckMonitor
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
    public int screenSlot = 2;
    public int tallySlot = 6;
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
    public PressKey[] keys = new PressKey[0];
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
    private const int W = 320;
    private const int H = 200;
    public static readonly RectInt Preview = new RectInt(4, 30, 208, 117);
    public static readonly RectInt PortraitPreview = new RectInt(75, 30, 66, 117);
    public static readonly Dictionary<string, RectInt> Buttons = new Dictionary<string, RectInt>
    {
        { "SELFIE", new RectInt(4, 4, 67, 22) },
        { "FIRST", new RectInt(73, 4, 69, 22) },
        { "THIRD", new RectInt(144, 4, 68, 22) },
        { "FOV-", new RectInt(216, 42, 30, 28) },
        { "FOV+", new RectInt(286, 42, 30, 28) },
        { "ROW-", new RectInt(216, 98, 30, 28) },
        { "ROW+", new RectInt(286, 98, 30, 28) },
        { "PORTRAIT", new RectInt(216, 129, 100, 20) },
        { "MIC", new RectInt(4, 152, 50, 44) },
        { "FLIP", new RectInt(58, 152, 50, 44) },
        { "QUALITY", new RectInt(112, 152, 50, 44) },
        { "PHOTO", new RectInt(166, 152, 46, 44) },
        { "REC", new RectInt(216, 152, 100, 44) },
        { "LIVE", new RectInt(216, 4, 100, 22) }
    };
    private static readonly string[] ButtonIds = new string[] { "SELFIE", "FIRST", "THIRD", "FOV-", "FOV+", "ROW-", "ROW+", "PORTRAIT", "MIC", "FLIP", "QUALITY", "PHOTO", "REC", "LIVE" };

    private const string Prefs = "Gilla.LivCam.";
    private const float FlyFor = 0.4f;
    private const float HoldXFor = 0.9f;
    private const float DockReach = 0.15f;
    private const float FarAway = 40f;
    private const float LensFps = 30f;
    private const float LoginLasts = 15f * 60f;

    public static Func<bool> StartForTest;
    public static Func<bool> StopForTest;
    public static Func<bool> RecordingForTest;
    // Tests stand in for LIV's account services and for its streamer.
    public static ILckCore CoreForTest;
    public static Func<bool> LiveForTest;

    private static readonly int BaseMap = Shader.PropertyToID("_BaseMap");
    private static readonly int PreviewTex = Shader.PropertyToID("_Preview");
    private static readonly int PreviewOn = Shader.PropertyToID("_PreviewOn");
    private static readonly int PreviewBox = Shader.PropertyToID("_PreviewBox");
    private static readonly int BaseColor = Shader.PropertyToID("_BaseColor");
    private static readonly int EmissionColor = Shader.PropertyToID("_EmissionColor");

    private static readonly Color32[] Silver = new Color32[] { C(236, 238, 244), C(170, 174, 186) };
    private static readonly Color32[] Milk = new Color32[] { C(255, 255, 255), C(225, 225, 232) };
    private static readonly Color32[] Orange = new Color32[] { C(255, 214, 120), C(255, 140, 30) };
    private static readonly Color32[] Lime = new Color32[] { C(170, 255, 140), C(60, 215, 60) };
    private static readonly Color32[] Grey = new Color32[] { C(200, 198, 205), C(150, 150, 158) };
    private static readonly Color32[] Dim = new Color32[] { C(130, 130, 138), C(96, 96, 104) };
    private static readonly Color32[] Red = new Color32[] { C(255, 140, 120), C(235, 40, 30) };
    private static readonly Color32 Shadow = new Color32(0, 0, 0, 200);
    private static readonly Color32 Clear = new Color32(0, 0, 0, 0);
    private static readonly Color32 ButtonFill = G(30);
    private static readonly Color32 ButtonLit = G(78);
    private static readonly Color32 PickedFill = C(130, 66, 12);
    private static readonly Color32 TabPicked = G(72);
    private static readonly Color32 Dash = G(200);
    private static readonly Color32 RecFill = C(165, 22, 16);
    private static readonly Color32 Band = G(10);

    private static readonly List<Renderer> eyesOnly = new List<Renderer>();
    private static readonly List<Renderer> pinned = new List<Renderer>();
    private static int lensHudDrawn;
    private static FieldInfo bornY;
    private static bool bornYLooked;

    private ILckService service;
    private ILckCore core;
    private float serviceTriedAt = -999f;
    private string trouble = "";
    private float savingSince;
    private float startingSince;
    private float recordingSince;
    private GillaItem item;
    private Rigidbody rb;
    private GillaLivLens lens;
    private bool docked;
    private bool awake;
    private bool wasHeld;
    private bool hooked;
    private bool monitorOn;
    private bool activeSet;
    private bool presetDone;
    private bool dirty = true;
    private int dockedIn = -1;
    private float farSince = -1f;
    private float noticeUntil;
    private float flashUntil;
    private float pressedUntil;
    private float nextDraw;
    private float nextLensFrame;
    private float usedAt;
    private string notice = "";
    private string pressedId = "";
    private Color32[] noticeColours = Milk;
    private Mode mode = Mode.Selfie;
    private readonly int[] fov = new int[] { 70, 90, 80 };
    private readonly int[] smooth = new int[] { 2, 5, 4 };
    private float distance = 1.5f;
    private bool selfieBack;
    private bool thirdFront;
    private bool mic = true;
    private bool portrait;
    private List<QualityOption> options;
    private int qualityAt;
    private Vector3 lensPos;
    private Quaternion lensRot = Quaternion.identity;
    private bool lensPlaced;
    private RenderTexture seen;
    private RenderTexture own;
    private Texture2D tex;
    private Color32[] px;
    private string shown;
    private ScreenFont title;
    private ScreenFont text;
    private MaterialPropertyBlock screenBlock;
    private MaterialPropertyBlock tallyBlock;
    private readonly List<Action> later = new List<Action>();
    private readonly List<Action> running = new List<Action>();
    private bool equipped;
    private bool hidden;
    private bool xWas;
    private bool xSpoilt;
    private bool recNow;
    private float xDownAt;
    private Renderer[] hiddenLooks = new Renderer[0];
    private readonly List<Renderer> hiddenWere = new List<Renderer>();
    private int firstPersonLayer = 9;
    private int mirrorOnlyLayer = 10;
    private int rigLayer = 8;
    private bool flying;
    private bool flyHome;
    private float flyT;
    private Vector3 flyFrom;
    private Vector3 flyTo;
    private Quaternion flyFromTurn;
    private Quaternion flyToTurn;
    private Vector3 homePos;
    private Quaternion homeRot;
    private Color tallyOff = new Color(0.3f, 0.03f, 0.02f, 1f);
    private Color tallyGlowOff = new Color(0.175f, 0.015f, 0.01f, 1f);
    private bool lampLit;
    private bool lampSet;
    private RectInt picture;
    private readonly List<bool> eyesWere = new List<bool>();
    private readonly List<bool> pinnedWere = new List<bool>();
    private LensHud lensHud;
    private Camera eyesCam;
    private bool monitorRegistered;
    private string trackSet = "";
    private bool streamNow;
    private StreamStep streamStep = StreamStep.Off;
    private string streamCode = "";
    private string streamTrouble = "";
    private string streamHint = "";
    private string streamDetail = "";
    private bool setupWanted;
    private CancellationTokenSource setupStop;
    private float liveSince;
    private float retryAt;
    private string awayWords = "";

    private static Color32 C(byte r, byte g, byte b)
    {
        return new Color32(r, g, b, 255);
    }

    private static Color32 G(byte v)
    {
        return new Color32(v, v, v, 255);
    }

    public bool Docked { get { return docked; } }
    public bool IsAwake { get { return awake; } }
    public bool Hidden { get { return hidden; } }
    public bool Equipped { get { return equipped; } }
    public static GillaLivCamera Yours { get; private set; }
    public Mode Filming { get { return mode; } }
    public bool Flipped { get { return mode == Mode.ThirdPerson ? thirdFront : mode == Mode.Selfie && selfieBack; } }
    public int Fov { get { return fov[(int)mode]; } }
    public float Distance { get { return distance; } }
    public int Smoothing { get { return smooth[(int)mode]; } }
    public bool Mic { get { return mic; } }
    public bool Portrait { get { return portrait; } }
    public RectInt Picture { get { return picture; } }
    public bool MadeKeys { get; private set; }
    public string QualityName
    {
        get
        {
            if (options == null || options.Count == 0) return "";
            string n = options[Mathf.Clamp(qualityAt, 0, options.Count - 1)].Name;
            return string.IsNullOrEmpty(n) ? (qualityAt + 1).ToString() : n.ToUpperInvariant();
        }
    }
    // The quality's picture size and rate, as its key shows it under the name: 720P30, 1080P60...
    public string QualitySize
    {
        get
        {
            if (options == null || options.Count == 0) return "";
            QualityOption q = options[Mathf.Clamp(qualityAt, 0, options.Count - 1)];
            CameraTrackDescriptor d = q.RecordingCameraTrackDescriptor;
            uint w = d.CameraResolutionDescriptor.Width;
            uint h = d.CameraResolutionDescriptor.Height;
            if (w < 16 || h < 16) return "";
            return Math.Min(w, h) + "P" + (d.Framerate > 0 ? d.Framerate : 30);
        }
    }
    public bool Recording { get { return recNow; } }
    public static bool Saving { get { return Yours != null && Yours.savingSince > 0f; } }
    public static bool Starting { get { return Yours != null && Yours.startingSince > 0f; } }
    public string Notice { get { return Time.time < noticeUntil ? notice : ""; } }
    public GillaLivLens Lens { get { return lens; } }
    public RenderTexture PreviewTexture { get { return UsingLiv ? LivView : own; } }
    public Texture2D Page { get { return tex; } }
    public string Trouble { get { return trouble; } }
    public string LastSaved { get; private set; } = "";
    public int PhotosSaved { get; private set; }
    public int VideosSaved { get; private set; }
    public int PressesRefused { get; private set; }
    public string LastRefusal { get; private set; } = "";
    public StreamStep Stream { get { return streamStep; } }
    public string StreamCode { get { return streamCode; } }
    public string StreamTrouble { get { return streamTrouble; } }
    public string StreamHint { get { return streamHint; } }
    public string StreamDetail { get { return streamDetail; } }
    public bool Streaming { get { return streamNow; } }
    public static int LensHudDrawn { get { return lensHudDrawn; } }

    // LIV films on the headset (Vulkan or GLES3) and on Windows (D3D11, Vulkan, GL core).
    public static bool CanRecordHere
    {
        get
        {
            GraphicsDeviceType api = SystemInfo.graphicsDeviceType;
            switch (Application.platform)
            {
                case RuntimePlatform.Android:
                    return api == GraphicsDeviceType.Vulkan || api == GraphicsDeviceType.OpenGLES3;
                case RuntimePlatform.WindowsPlayer:
                case RuntimePlatform.WindowsEditor:
                    return api == GraphicsDeviceType.Direct3D11 || api == GraphicsDeviceType.Vulkan || api == GraphicsDeviceType.OpenGLCore;
            }
            return false;
        }
    }

    public virtual string MonitorId { get { return "GillaLivCamera" + GetInstanceID(); } }

    // LIV films through our lens (it switches the lens on and off itself).
    private bool UsingLiv { get { return service != null && activeSet; } }

    // What LIV films into: as it hands it to the screen (the monitor), else as it hands it to the lens.
    private RenderTexture LivView
    {
        get
        {
            if (seen != null) return seen;
            return lens != null ? lens.Target : null;
        }
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void Fresh()
    {
        Yours = null;
        eyesOnly.Clear();
        pinned.Clear();
        lensHudDrawn = 0;
        StartForTest = null;
        StopForTest = null;
        RecordingForTest = null;
        CoreForTest = null;
        LiveForTest = null;
    }

    // ---------------------------------------------------------------- setting up

    private void Awake()
    {
        item = GetComponent<GillaItem>();
        rb = GetComponent<Rigidbody>();
        if (item != null)
        {
            item.keeps = true;      // no tidy-up and no recycler takes it: it goes home instead
            item.recycles = false;
        }
        if (Yours == null) Yours = this;
        homePos = transform.position;
        homeRot = transform.rotation;
        screenBlock = new MaterialPropertyBlock();
        tallyBlock = new MaterialPropertyBlock();
        int l;
        if ((l = LayerMask.NameToLayer("FirstPerson")) >= 0) firstPersonLayer = l;
        if ((l = LayerMask.NameToLayer("MirrorOnly")) >= 0) mirrorOnlyLayer = l;
        if ((l = LayerMask.NameToLayer("PlayerRig")) >= 0) rigLayer = l;
        if (body != null)
        {
            Material[] mats = body.sharedMaterials;
            if (tallySlot >= 0 && tallySlot < mats.Length && mats[tallySlot] != null)
            {
                if (mats[tallySlot].HasProperty(BaseColor)) tallyOff = mats[tallySlot].GetColor(BaseColor);
                if (mats[tallySlot].HasProperty(EmissionColor)) tallyGlowOff = mats[tallySlot].GetColor(EmissionColor);
            }
        }
        title = titleFont != null ? new ScreenFont(titleFont.text) : null;
        text = textFont != null ? new ScreenFont(textFont.text) : null;
        Load();
        options = QualityOptions();
        if (qualityAt < 0 || qualityAt >= options.Count) qualityAt = DefaultQuality(options);
        AddMissingKeys();
        hiddenLooks = GetComponentsInChildren<Renderer>(true);
        if (keys != null)
        {
            Func<PressKey, int, bool> allow = AllowPress;
            FieldInfo allowField = typeof(PressKey).GetField("Allow", BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);
            for (int i = 0; i < keys.Length; i++)
            {
                if (keys[i] == null) continue;
                keys[i].Pressed += OnKey;
                // A newer PressKey asks its owner before it counts a press (the build's): give it ours.
                if (allowField != null && allowField.FieldType == typeof(Func<PressKey, int, bool>))
                {
                    allowField.SetValue(keys[i], allow);
                }
            }
        }
    }

    private void Start()
    {
        Dock();
        Redraw(true);
    }

    // The screen is LIV's monitor while the camera is about (as LIV's own LckMonitor does).
    private void OnEnable()
    {
        RenderPipelineManager.beginCameraRendering += BeforeCamera;
        RenderPipelineManager.endCameraRendering += AfterCamera;
        LckMonoBehaviourMediator.OnApplicationLifecycleEvent += Lifecycle;
        if (!monitorRegistered && CanRecordHere)
        {
            try
            {
                LckMediator.RegisterMonitor(this);
                monitorRegistered = true;
            }
            catch (Exception e)
            {
                Debug.LogWarning("[GillaLivCamera] LIV didn't take the screen: " + e.Message);
            }
        }
    }

    private void OnDisable()
    {
        RenderPipelineManager.beginCameraRendering -= BeforeCamera;
        RenderPipelineManager.endCameraRendering -= AfterCamera;
        LckMonoBehaviourMediator.OnApplicationLifecycleEvent -= Lifecycle;
        if (monitorRegistered)
        {
            monitorRegistered = false;
            try { LckMediator.UnregisterMonitor(this); } catch (Exception) { }
        }
        StopSetup(false);
    }

    private void OnDestroy()
    {
        if (keys != null)
        {
            for (int i = 0; i < keys.Length; i++)
            {
                if (keys[i] != null) keys[i].Pressed -= OnKey;
            }
        }
        if (service != null)
        {
            try
            {
                LckResult<bool> live = service.IsStreaming();
                if (live != null && live.Success && live.Result) service.StopStreaming();
            }
            catch (Exception) { }
        }
        Hook(false);
        if (setupStop != null)
        {
            setupStop.Cancel();
            setupStop.Dispose();
            setupStop = null;
        }
        if (lens != null) Destroy(lens.gameObject);
        if (own != null)
        {
            own.Release();
            Destroy(own);
        }
        if (tex != null) Destroy(tex);
        // LIV's services belong to its container (it lives on, DontDestroyOnLoad, and disposes them).
        service = null;
        core = null;
        if (Yours == this) Yours = null;
    }

    private void Load()
    {
        mode = (Mode)Mathf.Clamp(PlayerPrefs.GetInt(Prefs + "Mode", 0), 0, 2);
        for (int i = 0; i < 3; i++)
        {
            fov[i] = Mathf.Clamp(PlayerPrefs.GetInt(Prefs + "Fov" + i, fov[i]), 30, 120);
            smooth[i] = Mathf.Clamp(PlayerPrefs.GetInt(Prefs + "Smooth" + i, smooth[i]), 0, 10);
        }
        distance = Mathf.Clamp(PlayerPrefs.GetFloat(Prefs + "Distance", distance), 0.5f, 4f);
        selfieBack = PlayerPrefs.GetInt(Prefs + "SelfieBack", 0) == 1;
        thirdFront = PlayerPrefs.GetInt(Prefs + "ThirdFront", 0) == 1;
        mic = PlayerPrefs.GetInt(Prefs + "Mic", 1) == 1;
        portrait = PlayerPrefs.GetInt(Prefs + "Portrait", 0) == 1;
        qualityAt = PlayerPrefs.GetInt(Prefs + "Quality", -1);
    }

    private void Save()
    {
        PlayerPrefs.SetInt(Prefs + "Mode", (int)mode);
        for (int i = 0; i < 3; i++)
        {
            PlayerPrefs.SetInt(Prefs + "Fov" + i, fov[i]);
            PlayerPrefs.SetInt(Prefs + "Smooth" + i, smooth[i]);
        }
        PlayerPrefs.SetFloat(Prefs + "Distance", distance);
        PlayerPrefs.SetInt(Prefs + "SelfieBack", selfieBack ? 1 : 0);
        PlayerPrefs.SetInt(Prefs + "ThirdFront", thirdFront ? 1 : 0);
        PlayerPrefs.SetInt(Prefs + "Mic", mic ? 1 : 0);
        PlayerPrefs.SetInt(Prefs + "Portrait", portrait ? 1 : 0);
        PlayerPrefs.SetInt(Prefs + "Quality", qualityAt);
        PlayerPrefs.Save();
    }

    // The quality asset's sizes for this headset (each a recording and a streaming size). This
    // project's asset came back without its data, so LIV's own defaults stand in while it's empty.
    private List<QualityOption> QualityOptions()
    {
        return new List<QualityOption>(new Qualities(quality).GetQualityOptionsForSystem());
    }

    // What LIV is configured with: the asset when it has options here, else LIV's package defaults
    // (LIV can't start its output at all from an empty list).
    private sealed class Qualities : ILckQualityConfig
    {
        private readonly LckQualityConfig asset;

        public Qualities(LckQualityConfig asset)
        {
            this.asset = asset;
        }

        public List<QualityOption> GetQualityOptionsForSystem()
        {
            List<QualityOption> got = null;
            if (asset != null)
            {
                try { got = asset.GetQualityOptionsForSystem(); }
                catch (Exception) { got = null; }
            }
            if (got != null && got.Count > 0 && got.Exists(o => o.IsDefault) && got.TrueForAll(o => Usable(o.RecordingCameraTrackDescriptor)))
            {
                return got;
            }
            bool quest2 = Quest2();
            uint fps = Application.platform == RuntimePlatform.Android ? 30u : 60u;
            return new List<QualityOption>
            {
                new QualityOption("SD", quest2, Desc(1280, 720, quest2 ? 6500000u : 7500000u, 30), Desc(1280, 720, 2500000u, 30)),
                new QualityOption("HD", !quest2, Desc(1920, 1080, quest2 ? 10000000u : 12000000u, fps), Desc(1920, 1080, 4500000u, fps))
            };
        }

        private static CameraTrackDescriptor Desc(uint w, uint h, uint bitrate, uint fps)
        {
            return new CameraTrackDescriptor(new CameraResolutionDescriptor(w, h), bitrate, fps, 192000);
        }

        // As LIV tells its headsets apart (Build.DEVICE): the Quest 2 is "hollywood".
        private static bool Quest2()
        {
#if UNITY_ANDROID && !UNITY_EDITOR
            try
            {
                using (AndroidJavaClass build = new AndroidJavaClass("android.os.Build"))
                {
                    return build.GetStatic<string>("DEVICE") == "hollywood";
                }
            }
            catch (Exception)
            {
                return false;
            }
#else
            return false;
#endif
        }
    }

    private static bool Usable(CameraTrackDescriptor d)
    {
        return d.CameraResolutionDescriptor.Width >= 16 && d.CameraResolutionDescriptor.Height >= 16 && d.Bitrate > 0 && d.Framerate > 0 && d.AudioBitrate > 0;
    }

    private static int DefaultQuality(List<QualityOption> list)
    {
        for (int i = 0; i < list.Count; i++)
        {
            if (list[i].IsDefault) return i;
        }
        return 0;
    }

    // The chosen option's size for recording (streaming: its streaming size), turned to the screen.
    private CameraTrackDescriptor Track(bool streaming = false)
    {
        QualityOption q = options[Mathf.Clamp(qualityAt, 0, options.Count - 1)];
        CameraTrackDescriptor d = streaming ? q.StreamingCameraTrackDescriptor : q.RecordingCameraTrackDescriptor;
        if (streaming && !Usable(d)) d = q.RecordingCameraTrackDescriptor;
        if (d.CameraResolutionDescriptor.Width < 16 || d.CameraResolutionDescriptor.Height < 16)
        {
            d.CameraResolutionDescriptor = new CameraResolutionDescriptor(1280, 720);
        }
        if (d.Framerate == 0) d.Framerate = 30;
        if (d.Bitrate == 0) d.Bitrate = streaming ? 2500000u : 6500000u;
        if (d.AudioBitrate == 0) d.AudioBitrate = 192000;
        return Oriented(d, portrait);
    }

    private static string TrackKey(CameraTrackDescriptor d)
    {
        return d.CameraResolutionDescriptor.Width + "x" + d.CameraResolutionDescriptor.Height + "@" + d.Framerate + "/" + d.Bitrate + "/" + d.AudioBitrate;
    }

    private static CameraTrackDescriptor Oriented(CameraTrackDescriptor d, bool tall)
    {
        uint w = d.CameraResolutionDescriptor.Width;
        uint h = d.CameraResolutionDescriptor.Height;
        if (tall != (h > w))
        {
            d.CameraResolutionDescriptor = new CameraResolutionDescriptor(h, w);
        }
        return d;
    }

    // Keys the scene lacks (a button with no key on the model) are made on the screen where it shows.
    private void AddMissingKeys()
    {
        List<PressKey> list = new List<PressKey>();
        if (keys != null)
        {
            for (int i = 0; i < keys.Length; i++)
            {
                if (keys[i] != null) list.Add(keys[i]);
            }
        }
        PressKey like = list.Count > 0 ? list[0] : null;
        Transform bl = transform.Find("ScreenBL");
        Transform tl = transform.Find("ScreenTL");
        Transform tr = transform.Find("ScreenTR");
        bool made = false;
        for (int i = 0; i < ButtonIds.Length; i++)
        {
            string id = ButtonIds[i];
            if (list.Exists(k => k.id == id)) continue;
            if (like == null || bl == null || tl == null || tr == null) continue;
            Vector2 m = Middle(id);
            Vector3 across = tr.localPosition - tl.localPosition;
            Vector3 up = tl.localPosition - bl.localPosition;
            GameObject go = new GameObject("Key " + id);
            go.layer = like.gameObject.layer;
            go.transform.SetParent(transform, false);
            go.transform.localPosition = bl.localPosition + across * m.x + up * m.y;
            go.transform.localRotation = like.transform.localRotation;
            BoxCollider box = go.AddComponent<BoxCollider>();
            BoxCollider likeBox = like.GetComponent<BoxCollider>();
            RectInt r = Buttons[id];
            Vector3 size = likeBox != null ? likeBox.size : new Vector3(0.03f, 0.02f, 0.03f);
            size.x = across.magnitude * r.width / W;
            size.z = up.magnitude * r.height / H;
            box.size = size;
            box.center = likeBox != null ? likeBox.center : new Vector3(0f, -0.01f, 0f);
            box.isTrigger = likeBox != null && likeBox.isTrigger;
            PressKey k2 = go.AddComponent<PressKey>();
            k2.id = id;
            k2.fingertips = like.fingertips;
            k2.fingerRadius = like.fingerRadius;
            k2.hover = like.hover;
            k2.travel = 0f;
            k2.caps = new Renderer[0];
            list.Add(k2);
            made = true;
        }
        keys = list.ToArray();
        MadeKeys = made;
    }

    private static int Index(string id)
    {
        return Array.IndexOf(ButtonIds, id);
    }

    // A button's middle in the screen's UVs (0,0 bottom left).
    private static Vector2 Middle(string id)
    {
        RectInt r;
        if (!Buttons.TryGetValue(id, out r)) return new Vector2(0.5f, 0.5f);
        return new Vector2((r.x + r.width * 0.5f) / W, 1f - (r.y + r.height * 0.5f) / H);
    }

    // ---------------------------------------------------------------- where it is

    private struct Seat
    {
        public Vector3 at;
        public Quaternion turn;
        public int id;
    }

    // The dock of the game you're in (Don't Splash's, Be The Monster's, the Sandbox's lobby dock), else the base
    // desk's seat (the regular game, or a game whose lobby has no dock). A docked camera follows it when you
    // change games (Update); one you have out stays with you.
    private Seat SeatHere()
    {
        NetworkBootstrap boot = NetworkBootstrap.Instance;
        GillaLivDock d = boot != null ? GillaLivDock.DockFor(boot.Kind) : null;
        if (d != null)
        {
            return SeatOf(d.seat, d.seatAim, d.seatUp, d.GetInstanceID());
        }
        if (seat != null) return SeatOf(seat, seatAim, seatUp, 0);
        return new Seat { at = homePos, turn = homeRot, id = 0 };
    }

    private static Seat SeatOf(Transform s, Transform aim, Transform up, int id)
    {
        Quaternion turn = s.rotation;
        if (aim != null && up != null)
        {
            Vector3 f = aim.position - s.position;
            Vector3 u = up.position - s.position;
            if (f.sqrMagnitude > 1e-8f && u.sqrMagnitude > 1e-8f) turn = Quaternion.LookRotation(f, u);
        }
        return new Seat { at = s.position, turn = turn, id = id };
    }

    public void Dock()
    {
        if (item != null && item.Hand >= 0) GillaHands.Drop(item);
        Seat s = SeatHere();
        Hover();
        transform.SetPositionAndRotation(s.at, s.turn);
        docked = true;
        dockedIn = s.id;
        flying = false;
        equipped = false;
        farSince = -1f;
        if (hidden) Showing(true);
        KeepFound();
        if (!recNow && !streamNow && !StepsOpen()) SetAwake(false);
        dirty = true;
    }

    private void Hover()
    {
        if (rb == null) return;
        if (!rb.isKinematic)
        {
            rb.linearVelocity = Vector3.zero;
            rb.angularVelocity = Vector3.zero;
        }
        rb.isKinematic = true;
        rb.interpolation = RigidbodyInterpolation.None;
    }

    // GillaItem throws away an item that's fallen 30 m below where it began; the camera may well be
    // put down deep in a cave, so its start moves with it.
    private void KeepFound()
    {
        if (item == null) return;
        if (!bornYLooked)
        {
            bornYLooked = true;
            bornY = typeof(GillaItem).GetField("bornY", BindingFlags.Instance | BindingFlags.NonPublic);
        }
        if (bornY != null && bornY.FieldType == typeof(float))
        {
            try { bornY.SetValue(item, transform.position.y); } catch (Exception) { }
        }
    }

    private static Transform Head()
    {
        NetworkBootstrap boot = NetworkBootstrap.Instance;
        if (boot != null && boot.head != null) return boot.head;
        Camera c = Camera.main;
        return c != null ? c.transform : null;
    }

    // Comes to float in front of you, its screen to your face.
    public void ComeToYou(bool now)
    {
        Transform head = Head();
        if (head == null) return;
        if (item != null && item.Hand >= 0) return;
        Vector3 flat = head.forward;
        flat.y = 0f;
        if (flat.sqrMagnitude < 1e-4f) flat = head.up;
        flat.Normalize();
        Vector3 to = head.position + flat * 0.42f + Vector3.down * 0.14f;
        Quaternion turn = Quaternion.LookRotation(head.position - to, Vector3.up);
        if (hidden) Showing(true);
        docked = false;
        equipped = true;
        Yours = this;
        SetAwake(true);
        Hover();
        if (now)
        {
            flying = false;
            transform.SetPositionAndRotation(to, turn);
            KeepFound();
            return;
        }
        FlyTo(to, turn, false);
    }

    public void GoHome()
    {
        if (item != null && item.Hand >= 0) GillaHands.Drop(item);
        if (hidden) Showing(true);
        Seat s = SeatHere();
        Hover();
        FlyTo(s.at, s.turn, true);
    }

    private void FlyTo(Vector3 to, Quaternion turn, bool home)
    {
        flyFrom = transform.position;
        flyFromTurn = transform.rotation;
        flyTo = to;
        flyToTurn = turn;
        flyT = 0f;
        flyHome = home;
        flying = true;
        docked = false;
    }

    private void Fly()
    {
        flyT += Time.deltaTime / FlyFor;
        float t = Mathf.Clamp01(flyT);
        t = t * t * (3f - 2f * t);
        transform.SetPositionAndRotation(Vector3.LerpUnclamped(flyFrom, flyTo, t), Quaternion.SlerpUnclamped(flyFromTurn, flyToTurn, t));
        if (flyT < 1f) return;
        flying = false;
        if (flyHome)
        {
            Dock();
        }
        else
        {
            KeepFound();
        }
    }

    // ---------------------------------------------------------------- every frame

    private void Update()
    {
        float now = Time.time;
        RunLater();
        bool held = item != null && item.Hand >= 0;
        if (held)
        {
            if (!wasHeld) PickedUp();
            flying = false;
            farSince = -1f;
        }
        else if (wasHeld)
        {
            LetGo();
        }
        wasHeld = held;
        if (flying)
        {
            Fly();
        }
        else if (docked)
        {
            Seat s = SeatHere();
            if (s.id != dockedIn) Dock();
        }
        else if (!held && !hidden)
        {
            WatchFar(now);
        }
        bool x;
        float grip;
        ReadLeft(out x, out grip);
        XInput(x, grip);
        bool rec = false;
        if (RecordingForTest != null)
        {
            try { rec = RecordingForTest(); } catch (Exception) { }
        }
        else if (service != null)
        {
            try
            {
                LckResult<bool> r = service.IsRecording();
                rec = r != null && r.Success && r.Result;
            }
            catch (Exception) { rec = false; }
        }
        if (rec != recNow)
        {
            recNow = rec;
            dirty = true;
            if (!rec) recordingSince = 0f;
            else if (recordingSince <= 0f) recordingSince = now;
        }
        bool live = false;
        if (LiveForTest != null)
        {
            live = streamStep == StreamStep.Live;
        }
        else if (service != null)
        {
            try
            {
                LckResult<bool> r = service.IsStreaming();
                live = r != null && r.Success && r.Result;
            }
            catch (Exception) { live = false; }
        }
        if (live != streamNow)
        {
            streamNow = live;
            dirty = true;
            if (live && liveSince <= 0f) liveSince = now;
            if (!live && streamStep == StreamStep.Live && startingSince <= 0f) Step(StreamStep.Ready);
        }
        // Hidden on its stand and it's stopped filming (stopped, out of space, the headset slept): it shows
        // again, since X does nothing there now.
        if (docked && hidden && !recNow && !streamNow && startingSince <= 0f) Showing(true);
        if (startingSince > 0f && now - startingSince > 15f)
        {
            startingSince = 0f;
            Say("LIV DIDN'T START", Red, 2.5f);
        }
        if (savingSince > 0f && now - savingSince > 120f) savingSince = 0f;
        if (awake && !recNow && !streamNow && !StepsOpen() && docked && now - usedAt > 20f) SetAwake(false);
        if (awake) DriveOwnLens(now);
        Tally(recNow || streamNow);
        if (dirty || now >= nextDraw)
        {
            nextDraw = now + (recNow || streamNow || StepsOpen() || Time.time < noticeUntil ? 0.25f : 0.5f);
            Redraw(false);
        }
    }

    private void PickedUp()
    {
        docked = false;
        flying = false;
        equipped = true;
        Yours = this;
        usedAt = Time.time;
        SetAwake(true);
    }

    // Let go: it docks if it's by its dock, otherwise it stays in the air where it was left.
    private void LetGo()
    {
        Seat s = SeatHere();
        if ((transform.position - s.at).magnitude < DockReach)
        {
            Dock();
            return;
        }
        Hover();
        KeepFound();
        usedAt = Time.time;
    }

    private void WatchFar(float now)
    {
        Transform head = Head();
        if (head == null) return;
        if ((head.position - transform.position).sqrMagnitude < FarAway * FarAway)
        {
            farSince = -1f;
            return;
        }
        if (farSince < 0f)
        {
            farSince = now;
            return;
        }
        // Left far off: it goes home, unless it's filming there.
        if (now - farSince > 3f)
        {
            farSince = -1f;
            if (!recNow && !streamNow) GoHome();
        }
    }

    private static void ReadLeft(out bool x, out float grip)
    {
        x = false;
        grip = 0f;
        if (!XRSettings.isDeviceActive) return;
        InputDevice device = InputDevices.GetDeviceAtXRNode(XRNode.LeftHand);
        if (!device.isValid) return;
        device.TryGetFeatureValue(CommonUsages.primaryButton, out x);
        device.TryGetFeatureValue(CommonUsages.grip, out grip);
    }

    // X: a tap brings it to you, or hides / shows it; held, it goes home. Not with a grip squeezed
    // (that's someone else's), nor as the monster (X is its way back), nor in the freecam.
    private void XInput(bool down, float grip)
    {
        float now = Time.unscaledTime;
        if (down && !xWas)
        {
            xDownAt = now;
            xSpoilt = grip > 0.5f || MonsterPlayer.IsMonster || GillaFreecam.On || (KillCam.Local != null && KillCam.Local.Busy);
        }
        if (down && grip > 0.5f) xSpoilt = true;
        if (down && !xSpoilt && now - xDownAt >= HoldXFor)
        {
            xSpoilt = true;
            // on its stand it's home already: holding X there does nothing
            if (!docked) GoHome();
        }
        if (!down && xWas && !xSpoilt && now - xDownAt < HoldXFor)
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
        bool filming = recNow || streamNow;
        // On its stand and not filming: X does nothing (pick it up to film).
        if (docked && !filming)
        {
            if (hidden) Showing(true);
            return;
        }
        usedAt = Time.time;
        // Filming on its stand: X hides it and shows it again, right there.
        if (docked)
        {
            if (hidden) Showing(true);
            else Hide();
            return;
        }
        if (hidden)
        {
            Show();
            return;
        }
        Transform head = Head();
        bool near = head != null && (head.position - transform.position).sqrMagnitude < 1.5f * 1.5f;
        if (docked || flying || !near)
        {
            ComeToYou(false);
            return;
        }
        Hide();
    }

    // Out of sight (it keeps filming): nobody sees it, nothing touches it.
    private void Hide()
    {
        if (item != null && item.Hand >= 0) GillaHands.Drop(item);
        Showing(false);
        Say("HIDDEN", Silver, 2f);
    }

    private void Show()
    {
        Showing(true);
        ComeToYou(false);
    }

    private void Showing(bool on)
    {
        if (hidden == !on) return;
        hidden = !on;
        if (!on)
        {
            hiddenWere.Clear();
            for (int i = 0; i < hiddenLooks.Length; i++)
            {
                Renderer r = hiddenLooks[i];
                if (r == null || !r.enabled) continue;
                hiddenWere.Add(r);
                r.enabled = false;
            }
        }
        else
        {
            for (int i = 0; i < hiddenWere.Count; i++)
            {
                if (hiddenWere[i] != null) hiddenWere[i].enabled = true;
            }
            hiddenWere.Clear();
        }
        if (item != null && item.Colliders != null)
        {
            Collider[] cols = item.Colliders;
            for (int i = 0; i < cols.Length; i++)
            {
                if (cols[i] != null) cols[i].enabled = on;
            }
        }
        if (keys != null)
        {
            for (int i = 0; i < keys.Length; i++)
            {
                if (keys[i] != null) keys[i].enabled = on;
            }
        }
        dirty = true;
    }

    // ---------------------------------------------------------------- LIV

    private void SetAwake(bool on)
    {
        if (awake == on) return;
        awake = on;
        dirty = true;
        if (on)
        {
            usedAt = Time.time;
            lensPlaced = false;
            Ready();
            return;
        }
        if (service != null)
        {
            try { service.SetPreviewActive(false); } catch (Exception) { }
        }
        if (lens != null && !UsingLiv) lens.DeactivateCamera();
    }

    // LIV's service from its DI container, configured with the quality asset the first time (unless
    // something else in the game already has: then that one is used).
    private ILckService Service()
    {
        if (service != null) return service;
        if (!CanRecordHere)
        {
            trouble = "LIV DOESN'T WORK HERE";
            return null;
        }
        if (Time.unscaledTime - serviceTriedAt < 30f) return null;
        serviceTriedAt = Time.unscaledTime;
        try
        {
            LckDiContainer container = LckDiContainer.Instance;
            if (!container.HasService<ILckService>())
            {
                LckServiceInitializer.ConfigureServices(container, new Qualities(quality));
            }
            service = container.GetService<ILckService>();
            if (service == null)
            {
                trouble = "LIV DIDN'T START";
                Debug.LogWarning("[GillaLivCamera] LIV didn't start: its container has no service");
            }
        }
        catch (Exception e)
        {
            service = null;
            trouble = "LIV DIDN'T START";
            Debug.LogWarning("[GillaLivCamera] LIV didn't start: " + e.Message);
        }
        if (service != null) trouble = "";
        return service;
    }

    // LIV's account services (logging in, where to stream), from the same container.
    private ILckCore Core()
    {
        if (CoreForTest != null) return CoreForTest;
        if (core != null) return core;
        if (Service() == null) return null;
        try { core = LckDiContainer.Instance.GetService<ILckCore>(); }
        catch (Exception e)
        {
            core = null;
            Debug.LogWarning("[GillaLivCamera] LIV's account services didn't start: " + e.Message);
        }
        return core;
    }

    // Awake: the lens, the screen as LIV's monitor, LIV itself and the lens as its camera.
    private void Ready()
    {
        if (lens == null) lens = GillaLivLens.Make();
        ILckService s = Service();
        if (s == null) return;
        if (!lens.Registered)
        {
            if (trouble.Length == 0) trouble = "LIV CAN'T SEE THE LENS";
            return;
        }
        Hook(true);
        try
        {
            if (!activeSet)
            {
                LckResult r = s.SetActiveCamera(lens.CameraId, monitorRegistered ? MonitorId : null);
                activeSet = r != null && r.Success;
                if (!activeSet) trouble = Short(r, "LIV");
            }
            if (!presetDone)
            {
                presetDone = true;
                if (!recNow) SetTrack(s);
                s.SetMicrophoneCaptureActive(false);
                if (startSound != null) s.PreloadDiscreetAudio(startSound, 1f);
                if (saveSound != null) s.PreloadDiscreetAudio(saveSound, 1f);
                if (shutterSound != null) s.PreloadDiscreetAudio(shutterSound, 1f);
            }
            s.SetPreviewActive(true);
            monitorOn = true;
        }
        catch (Exception e)
        {
            trouble = "LIV ISN'T READY";
            Debug.LogWarning("[GillaLivCamera] LIV setup failed: " + e.Message);
        }
    }

    private void Hook(bool on)
    {
        if (service == null || hooked == on) return;
        hooked = on;
        try
        {
            if (on)
            {
                service.OnRecordingStarted += Started;
                service.OnRecordingStopped += Stopped;
                service.OnRecordingSaved += Saved;
                service.OnPhotoSaved += PhotoSaved;
                service.OnLowStorageSpace += LowStorage;
                service.OnStreamingStarted += StreamStarted;
                service.OnStreamingStopped += StreamStopped;
            }
            else
            {
                service.OnRecordingStarted -= Started;
                service.OnRecordingStopped -= Stopped;
                service.OnRecordingSaved -= Saved;
                service.OnPhotoSaved -= PhotoSaved;
                service.OnLowStorageSpace -= LowStorage;
                service.OnStreamingStarted -= StreamStarted;
                service.OnStreamingStopped -= StreamStopped;
            }
        }
        catch (Exception) { }
    }

    // LIV may call from its own threads: what it says is acted on in the next Update.
    private void Later(Action a)
    {
        lock (later) later.Add(a);
    }

    private void RunLater()
    {
        lock (later)
        {
            if (later.Count == 0) return;
            running.AddRange(later);
            later.Clear();
        }
        for (int i = 0; i < running.Count; i++)
        {
            try { running[i](); }
            catch (Exception e) { Debug.LogException(e); }
        }
        running.Clear();
    }

    private void Started(LckResult r) { Later(() => WasStarted(Ok(r), r != null ? Short(r, "REC") : "")); }
    private void Stopped(LckResult r) { Later(() => WasStopped(Ok(r), r != null ? Short(r, "STOP") : "")); }
    private void Saved(LckResult<RecordingData> r)
    {
        bool ok = r != null && r.Success;
        string where = ok ? r.Result.RecordingFilePath : (r != null ? LivWords(r.Message) : "");
        Later(() => WasSaved(ok, where));
    }

    private void WasStarted(bool ok, string why)
    {
        startingSince = 0f;
        dirty = true;
        if (ok)
        {
            recordingSince = Time.time;
            Sound(startSound);
            Say("RECORDING", Red, 1.5f);
            return;
        }
        SetMic(false);
        Refuse(why.Length > 0 ? why : "REC FAILED");
    }

    private void WasStopped(bool ok, string why)
    {
        recordingSince = 0f;
        SetMic(false);
        dirty = true;
        if (ok)
        {
            SavingNow();
            Say("SAVING...", Orange, 3f);
            return;
        }
        savingSince = 0f;
        Say(why.Length > 0 ? why : "STOP FAILED", Red, 2.5f);
    }

    private void WasSaved(bool ok, string where)
    {
        savingSince = 0f;
        dirty = true;
        if (ok)
        {
            VideosSaved++;
            LastSaved = where ?? "";
            Sound(saveSound);
            Say("SAVED TO THE GALLERY", Lime, 2.5f);
            Debug.Log("[GillaLivCamera] video saved: " + LastSaved);
            return;
        }
        Say("COULDN'T SAVE IT", Red, 3f);
    }

    private static void SavingNow()
    {
        if (Yours != null) Yours.savingSince = Time.time;
    }

    public void StartedForTest(bool ok) { WasStarted(ok, ok ? "" : "REC FAILED"); }
    public void StoppedForTest(bool ok) { WasStopped(ok, ok ? "" : "STOP FAILED"); }
    public void SavedForTest(bool ok) { WasSaved(ok, ok ? "test.mp4" : ""); }

    private void PhotoSaved(LckResult r)
    {
        bool ok = Ok(r);
        Later(() =>
        {
            dirty = true;
            if (ok)
            {
                PhotosSaved++;
                Say("PHOTO SAVED", Lime, 1.5f);
            }
            else
            {
                Say("PHOTO FAILED", Red, 2f);
            }
        });
    }

    private void LowStorage(LckResult r)
    {
        Later(() =>
        {
            SetMic(false);
            Say("NO SPACE LEFT: STOPPED", Red, 4f);
        });
    }

    private static string Short(LckResult r, string doing)
    {
        if (r == null) return doing + " FAILED";
        if (r.Success) return "";
        if (r.Error.HasValue)
        {
            switch (r.Error.Value)
            {
                case LckError.NotEnoughStorageSpace: return "NO SPACE LEFT";
                case LckError.MicrophonePermissionDenied: return "MIC NOT ALLOWED";
                case LckError.CaptureAlreadyStarted: return "ALREADY FILMING";
                case LckError.NotCurrentlyRecording: return "NOT RECORDING";
                case LckError.CantEditSettingsWhileCapturing: return "STOP FILMING FIRST";
                case LckError.UnsupportedGraphicsApi:
                case LckError.UnsupportedPlatform: return "LIV DOESN'T WORK HERE";
                case LckError.ServiceNotCreated:
                case LckError.ServiceDisposed: return "LIV ISN'T RUNNING";
                case LckError.CameraIdNotFound: return "LIV CAN'T SEE THE LENS";
                case LckError.FailedToCopyRecordingToGallery:
                case LckError.FailedToCopyPhotoToGallery: return "COULDN'T SAVE IT";
                case LckError.StreamerNotImplemented: return "LIV CAN'T STREAM IN THIS BUILD";
                case LckError.StreamingError: return "STREAM FAILED";
                case LckError.EncodingError: return "LIV'S ENCODER FAILED";
            }
        }
        return doing + " FAILED";
    }

    private static bool Ok(LckResult r)
    {
        return r != null && r.Success;
    }

    // A message of LIV's, fit for the screen: capitals, short.
    public static string LivWords(string s)
    {
        if (string.IsNullOrEmpty(s)) return "";
        StringBuilder sb = new StringBuilder();
        bool space = false;
        foreach (char ch in s.ToUpperInvariant())
        {
            if ((ch >= 'A' && ch <= 'Z') || (ch >= '0' && ch <= '9') || ch == '\'' || ch == '-' || ch == ':' || ch == '.' || ch == '!')
            {
                if (space && sb.Length > 0) sb.Append(' ');
                sb.Append(ch);
                space = false;
            }
            else
            {
                space = true;
            }
            if (sb.Length >= 28) break;
        }
        return sb.ToString();
    }

    private void SetMic(bool on)
    {
        if (service == null) return;
        try { service.SetMicrophoneCaptureActive(on); } catch (Exception) { }
    }

    private void Sound(AudioClip clip)
    {
        if (clip == null) return;
        if (service != null)
        {
            try
            {
                LckResult r = service.PlayDiscreetAudioClip(clip);
                if (r != null && r.Success) return;
            }
            catch (Exception) { }
        }
        AudioSource.PlayClipAtPoint(clip, transform.position, 0.6f);
    }

    // ILckMonitor: LIV hands the screen what the lens films.
    public virtual void SetRenderTexture(RenderTexture renderTexture)
    {
        seen = renderTexture;
        dirty = true;
    }

    // Without LIV the camera films for itself, LIV's way: the lens is on for one frame in each 1/30 s.
    private void DriveOwnLens(float now)
    {
        if (lens == null || UsingLiv) return;
        int w = portrait ? 360 : 640;
        int h = portrait ? 640 : 360;
        if (own == null || own.width != w || own.height != h)
        {
            if (own != null)
            {
                lens.DeactivateCamera();
                own.Release();
                Destroy(own);
            }
            own = GillaLivLens.TargetLike(w, h);
            dirty = true;
        }
        if (now >= nextLensFrame)
        {
            nextLensFrame = now + 1f / LensFps;
            lens.ActivateCamera(own);
        }
        else
        {
            lens.DeactivateCamera();
        }
    }

    // From LIV's mediator, on the main thread. A system pause (headset off, guardian, app in the
    // background) stops what's filming, as LIV advises (its encoder may not survive it); the stream
    // setup's polling waits through a pause and while the headset lies still, and goes on after.
    private void Lifecycle(LckMonoBehaviourMediator.ApplicationLifecycleEventType e)
    {
        try
        {
            switch (e)
            {
                case LckMonoBehaviourMediator.ApplicationLifecycleEventType.Quit:
                    StopForAway(true);
                    StopSetup(false);
                    break;
                case LckMonoBehaviourMediator.ApplicationLifecycleEventType.Pause:
                    StopForAway(false);
                    PauseSetup();
                    break;
                case LckMonoBehaviourMediator.ApplicationLifecycleEventType.Resume:
                case LckMonoBehaviourMediator.ApplicationLifecycleEventType.HMDActive:
                    ResumeSetup();
                    if (awayWords.Length > 0)
                    {
                        Say(awayWords, Orange, 4f);
                        awayWords = "";
                    }
                    break;
                case LckMonoBehaviourMediator.ApplicationLifecycleEventType.HMDIdle:
                    PauseSetup();
                    break;
            }
        }
        catch (Exception ex)
        {
            Debug.LogWarning("[GillaLivCamera] " + ex.Message);
        }
    }

    // The game's going away (or paused): a recording stops so it can still be saved, a stream ends.
    private void StopForAway(bool quitting)
    {
        if (service == null) return;
        bool stopped = false;
        if (recNow)
        {
            try { service.StopRecording(); stopped = true; } catch (Exception) { }
        }
        if (streamNow)
        {
            try { service.StopStreaming(); stopped = true; } catch (Exception) { }
        }
        if (!stopped) return;
        SetMic(false);
        awayWords = quitting ? "STOPPED: GAME CLOSING" : "STOPPED WHILE YOU WERE AWAY";
        Say(awayWords, Orange, 4f);
        if (quitting) GillaGallery.WaitForHandOff(GillaGallery.HandedOff, 500);
    }

    // ---------------------------------------------------------------- the others

    // What the others are told about it: (state, where, turned), as GillaLivCameraRemote reads it.
    public (byte state, Vector3 at, Quaternion turn) ForOthers()
    {
        if (docked || hidden || !isActiveAndEnabled) return (0, Vector3.zero, Quaternion.identity);
        byte state = GillaLivCameraRemote.Free;
        Vector3 at = transform.position;
        Quaternion turn = transform.rotation;
        int hand = item != null ? item.Hand : -1;
        NetworkBootstrap boot = NetworkBootstrap.Instance;
        Transform h = null;
        if (boot != null)
        {
            if (hand == 0) h = boot.leftHand;
            else if (hand == 1) h = boot.rightHand;
        }
        if (h != null)
        {
            state = hand == 0 ? GillaLivCameraRemote.InLeft : GillaLivCameraRemote.InRight;
            at = h.InverseTransformPoint(transform.position);
            turn = Quaternion.Inverse(h.rotation) * transform.rotation;
        }
        if (recNow) state |= GillaLivCameraRemote.Recording;
        if (streamNow) state |= GillaLivCameraRemote.Live;
        if (awake) state |= GillaLivCameraRemote.Awake;
        return (state, at, turn);
    }

    // ---------------------------------------------------------------- the lens's picture

    // Kept out of the LIV picture (head-locked things, like the mic icon); shown to your eyes only.
    public static void EyesOnly(Renderer r)
    {
        if (r == null || eyesOnly.Contains(r)) return;
        pinned.Remove(r);
        eyesOnly.Add(r);
    }

    // Pinned to the lens: shown in the LIV picture as it sits in front of your eyes (a head-locked
    // notice reads in the recording too), instead of floating at your head.
    public static void Pin(Renderer r)
    {
        if (r == null || pinned.Contains(r)) return;
        eyesOnly.Remove(r);
        pinned.Add(r);
    }

    public static void Unpin(Renderer r)
    {
        eyesOnly.Remove(r);
        pinned.Remove(r);
    }

    // Before the lens films a frame: what's for your eyes only is left out, and what's pinned to the
    // lens is left out where it is (at your head) and drawn by LensHud as it sits before your eyes.
    private void BeforeCamera(ScriptableRenderContext context, Camera c)
    {
        if (lens == null || c == null || c != lens.Cam) return;
        eyesWere.Clear();
        for (int i = eyesOnly.Count - 1; i >= 0; i--)
        {
            if (eyesOnly[i] == null) eyesOnly.RemoveAt(i);
        }
        for (int i = 0; i < eyesOnly.Count; i++)
        {
            eyesWere.Add(eyesOnly[i].forceRenderingOff);
            eyesOnly[i].forceRenderingOff = true;
        }
        for (int i = pinned.Count - 1; i >= 0; i--)
        {
            if (pinned[i] == null) pinned.RemoveAt(i);
        }
        pinnedWere.Clear();
        if (pinned.Count == 0) return;
        if (eyesCam == null || !eyesCam.isActiveAndEnabled) eyesCam = Camera.main;
        if (lensHud == null) lensHud = new LensHud();
        bool any = eyesCam != null && lensHud.Gather(c.transform, eyesCam.transform, pinned);
        for (int i = 0; i < pinned.Count; i++)
        {
            pinnedWere.Add(pinned[i].forceRenderingOff);
            pinned[i].forceRenderingOff = true;
        }
        if (!any) return;
        UniversalAdditionalCameraData data = lens.Data;
        ScriptableRenderer renderer = data != null ? data.scriptableRenderer : null;
        if (renderer != null) renderer.EnqueuePass(lensHud);
    }

    private void AfterCamera(ScriptableRenderContext context, Camera c)
    {
        if (lens == null || c == null || c != lens.Cam) return;
        for (int i = 0; i < eyesOnly.Count && i < eyesWere.Count; i++)
        {
            if (eyesOnly[i] != null) eyesOnly[i].forceRenderingOff = eyesWere[i];
        }
        for (int i = 0; i < pinned.Count && i < pinnedWere.Count; i++)
        {
            if (pinned[i] != null) pinned[i].forceRenderingOff = pinnedWere[i];
        }
        eyesWere.Clear();
        pinnedWere.Clear();
        if (lensHud != null) lensHudDrawn = lensHud.Drawn;
    }

    // The lens's own pass: the pinned renderers' meshes, drawn after the scene's transparents, each
    // where it would be before the lens if the lens were your eyes (with its own property block).
    private sealed class LensHud : ScriptableRenderPass
    {
        private readonly List<Draw> draws = new List<Draw>();
        private int count;
        public int Drawn;

        private sealed class Draw
        {
            public Mesh mesh;
            public Material material;
            public int sub;
            public Matrix4x4 at;
            public MaterialPropertyBlock block = new MaterialPropertyBlock();
        }

        private sealed class PassData
        {
            public List<Draw> draws;
            public int count;
        }

        public LensHud()
        {
            renderPassEvent = RenderPassEvent.AfterRenderingTransparents;
        }

        public bool Gather(Transform lens, Transform eyes, List<Renderer> from)
        {
            count = 0;
            Matrix4x4 toLens = Matrix4x4.TRS(lens.position, lens.rotation, Vector3.one) * Matrix4x4.TRS(eyes.position, eyes.rotation, Vector3.one).inverse;
            for (int i = 0; i < from.Count; i++)
            {
                Renderer r = from[i];
                if (r == null || !r.enabled || !r.gameObject.activeInHierarchy) continue;
                MeshFilter mf = r.GetComponent<MeshFilter>();
                Mesh mesh = mf != null ? mf.sharedMesh : null;
                Material[] mats = r.sharedMaterials;
                if (mesh == null || mats == null || mats.Length == 0) continue;
                Matrix4x4 at = toLens * r.localToWorldMatrix;
                for (int s = 0; s < mesh.subMeshCount; s++)
                {
                    Material m = mats[Mathf.Min(s, mats.Length - 1)];
                    if (m == null) continue;
                    if (count == draws.Count) draws.Add(new Draw());
                    Draw d = draws[count++];
                    d.mesh = mesh;
                    d.material = m;
                    d.sub = s;
                    d.at = at;
                    d.block.Clear();
                    if (r.HasPropertyBlock()) r.GetPropertyBlock(d.block);
                }
            }
            if (count == 0) Drawn = 0;
            return count > 0;
        }

        public override void RecordRenderGraph(RenderGraph renderGraph, ContextContainer frameData)
        {
            if (count == 0) return;
            UniversalResourceData res = frameData.Get<UniversalResourceData>();
            if (res == null || !res.activeColorTexture.IsValid()) return;
            using (IRasterRenderGraphBuilder builder = renderGraph.AddRasterRenderPass<PassData>("GillaLivLensHud", out PassData data))
            {
                data.draws = draws;
                data.count = count;
                builder.SetRenderAttachment(res.activeColorTexture, 0, AccessFlags.Write);
                if (res.activeDepthTexture.IsValid()) builder.SetRenderAttachmentDepth(res.activeDepthTexture, AccessFlags.Write);
                builder.AllowPassCulling(false);
                builder.SetRenderFunc((PassData p, RasterGraphContext ctx) =>
                {
                    for (int i = 0; i < p.count; i++)
                    {
                        Draw d = p.draws[i];
                        ctx.cmd.DrawMesh(d.mesh, d.at, d.material, d.sub, 0, d.block);
                    }
                });
            }
            Drawn = count;
        }
    }

    private void LateUpdate()
    {
        if (lens == null || !awake || lens.Cam == null) return;
        Transform head = Head();
        Vector3 want;
        Quaternion turn;
        switch (mode)
        {
            case Mode.FirstPerson:
                if (head == null) return;
                want = head.position;
                turn = head.rotation;
                break;
            case Mode.ThirdPerson:
                if (head == null) return;
                {
                    Vector3 flat = head.forward;
                    flat.y = 0f;
                    if (flat.sqrMagnitude < 1e-4f) flat = Vector3.forward;
                    flat.Normalize();
                    Vector3 way = (thirdFront ? flat : -flat) * distance + Vector3.up * (0.2f + 0.15f * distance);
                    float reach = way.magnitude;
                    RaycastHit hit;
                    if (Physics.SphereCast(head.position, 0.12f, way / reach, out hit, reach, Solid(), QueryTriggerInteraction.Ignore))
                    {
                        reach = Mathf.Max(0.25f, hit.distance - 0.05f);
                    }
                    want = head.position + way.normalized * reach;
                    Vector3 look = head.position + Vector3.down * 0.1f - want;
                    turn = Quaternion.LookRotation(look.sqrMagnitude > 1e-6f ? look : flat, Vector3.up);
                }
                break;
            default:
                {
                    Transform eye = selfieBack ? lensEye : selfieEye;
                    Transform aim = selfieBack ? lensAim : selfieAim;
                    if (eye == null) eye = transform;
                    want = eye.position;
                    Vector3 f = aim != null ? aim.position - eye.position : (selfieBack ? -transform.forward : transform.forward);
                    Vector3 up = upMark != null ? upMark.position - transform.position : transform.up;
                    turn = Quaternion.LookRotation(f.sqrMagnitude > 1e-8f ? f : transform.forward, up.sqrMagnitude > 1e-8f ? up : transform.up);
                }
                break;
        }
        int s = smooth[(int)mode];
        if (!lensPlaced || s <= 0 || (want - lensPos).sqrMagnitude > 9f)
        {
            lensPos = want;
            lensRot = turn;
            lensPlaced = true;
        }
        else
        {
            float k = 1f - Mathf.Exp(-Time.deltaTime * 60f / (1f + 1.6f * s));
            lensPos = Vector3.Lerp(lensPos, want, k);
            lensRot = Quaternion.Slerp(lensRot, turn, k);
        }
        Camera cam = lens.Cam;
        cam.transform.SetPositionAndRotation(lensPos, lensRot);
        cam.fieldOfView = LensFov();
        int hide = 1 << rigLayer;
        hide |= mode == Mode.FirstPerson ? 1 << mirrorOnlyLayer : 1 << firstPersonLayer;
        cam.cullingMask = ~hide;
    }

    public float LensFov()
    {
        return fov[(int)mode];
    }

    private static int Solid()
    {
        return ~LayerMask.GetMask(new string[] { "PlayerRig", "FirstPerson", "MirrorOnly", "Buttons", "Apes", "Ignore Raycast", "Water", "UI" });
    }

    // ---------------------------------------------------------------- keys

    private void OnKey(PressKey key)
    {
        if (key == null) return;
        int hand = Meant(key);
        if (!AllowPress(key, hand)) return;
        Press(key.id);
    }

    // Which hand pressed it: the fingertip nearest the key, if one is on it (-1: the mouse).
    private int Meant(PressKey key)
    {
        Transform[] tips = key.fingertips;
        if (tips == null) return -1;
        int best = -1;
        float bestD = 0.05f * 0.05f;
        Vector3 at = key.transform.position;
        for (int i = 0; i < tips.Length && i < 2; i++)
        {
            if (tips[i] == null) continue;
            float d = (tips[i].position - at).sqrMagnitude;
            if (d < bestD)
            {
                bestD = d;
                best = i;
            }
        }
        return best;
    }

    // Not the fingers of the hand that holds it (they lie on its edge), and not while it's hidden.
    private bool AllowPress(PressKey key, int hand)
    {
        if (hidden) return Refuse("");
        if (hand >= 0 && item != null && item.Hand == hand) return Refuse("");
        return true;
    }

    private bool Refuse(string why)
    {
        PressesRefused++;
        LastRefusal = why ?? "";
        if (!string.IsNullOrEmpty(why)) Say(why, Red, 2f);
        return false;
    }

    public void Press(string id)
    {
        if (string.IsNullOrEmpty(id)) return;
        usedAt = Time.time;
        pressedId = id;
        pressedUntil = Time.time + 0.18f;
        dirty = true;
        bool wasAwake = awake;
        SetAwake(true);
        switch (id)
        {
            case "SELFIE": Switch(Mode.Selfie); break;
            case "FIRST": Switch(Mode.FirstPerson); break;
            case "THIRD": Switch(Mode.ThirdPerson); break;
            case "FOV-": fov[(int)mode] = Mathf.Clamp(fov[(int)mode] - 5, 30, 120); Save(); break;
            case "FOV+": fov[(int)mode] = Mathf.Clamp(fov[(int)mode] + 5, 30, 120); Save(); break;
            case "ROW-": Row(-1); break;
            case "ROW+": Row(1); break;
            case "PORTRAIT": Orient(!portrait); break;
            case "MIC":
                mic = !mic;
                if (mic && !GillaMic.Allowed) GillaMic.AskOnce();
                if (recNow) SetMic(mic && GillaMic.Allowed);
                Save();
                Say(mic ? "MIC ON" : "MIC OFF", mic ? Lime : Silver, 1.2f);
                break;
            case "FLIP":
                if (mode == Mode.Selfie) selfieBack = !selfieBack;
                else if (mode == Mode.ThirdPerson) thirdFront = !thirdFront;
                else
                {
                    Refuse("NOTHING TO FLIP");
                    break;
                }
                lensPlaced = false;
                Save();
                break;
            case "QUALITY": NextQuality(); break;
            case "PHOTO": Photo(); break;
            case "REC": Record(); break;
            case "LIVE":
            case "STREAM": StreamPressed(); break;
        }
        if (!wasAwake && id != "REC" && id != "PHOTO") Say("GILLACAM ON", Lime, 1f);
    }

    private void Row(int by)
    {
        if (mode == Mode.ThirdPerson)
        {
            distance = Mathf.Clamp(distance + 0.25f * by, 0.5f, 4f);
        }
        else
        {
            smooth[(int)mode] = Mathf.Clamp(smooth[(int)mode] + by, 0, 10);
        }
        Save();
    }

    private void Switch(Mode to)
    {
        if (mode == to) return;
        mode = to;
        lensPlaced = false;
        Save();
        Say(to == Mode.Selfie ? "SELFIE" : to == Mode.FirstPerson ? "FIRST PERSON" : "THIRD PERSON", Orange, 1f);
    }

    private void Orient(bool tall)
    {
        if (recNow || streamNow)
        {
            Refuse("STOP FILMING FIRST");
            return;
        }
        portrait = tall;
        Save();
        ApplyTrack();
        Say(tall ? "PORTRAIT" : "LANDSCAPE", Orange, 1f);
    }

    private void NextQuality()
    {
        if (recNow || streamNow)
        {
            Refuse("STOP FILMING FIRST");
            return;
        }
        if (options == null || options.Count == 0) return;
        qualityAt = (qualityAt + 1) % options.Count;
        Save();
        ApplyTrack();
        Say(QualityName, Orange, 1f);
    }

    private void ApplyTrack()
    {
        if (service == null || recNow || streamNow) return;
        LckResult r = SetTrack(service);
        if (r != null && !r.Success) Say(Short(r, "QUALITY"), Red, 2f);
        dirty = true;
    }

    // The video's sizes, rates and bitrates to LIV, recording's and streaming's (both turned to the
    // screen), only when they change: LIV makes its texture anew each time.
    private LckResult SetTrack(ILckService s)
    {
        CameraTrackDescriptor rec = Track(false);
        CameraTrackDescriptor live = Track(true);
        string k = TrackKey(rec) + "|" + TrackKey(live);
        if (k == trackSet) return null;
        try
        {
            LckResult r = s.SetTrackDescriptor(LckCaptureType.Streaming, live);
            if (r != null && r.Success) r = s.SetTrackDescriptor(LckCaptureType.Recording, rec);
            if (r != null && r.Success) trackSet = k;
            return r;
        }
        catch (Exception)
        {
            return null;
        }
    }

    private void Photo()
    {
        if (service != null && activeSet)
        {
            LckResult r = null;
            try { r = service.CapturePhoto(); } catch (Exception) { r = null; }
            if (!Ok(r))
            {
                Refuse(Short(r, "PHOTO"));
                return;
            }
            Sound(shutterSound);
            flashUntil = Time.time + 0.15f;
            return;
        }
        if (own != null && own.IsCreated())
        {
            OwnPhoto();
            return;
        }
        Refuse(trouble.Length > 0 ? trouble : "LIV ISN'T READY");
    }

    // Without LIV: the lens's own picture, as a JPG, into the gallery.
    private void OwnPhoto()
    {
        Texture2D shot = null;
        RenderTexture was = RenderTexture.active;
        try
        {
            shot = new Texture2D(own.width, own.height, TextureFormat.RGB24, false);
            RenderTexture.active = own;
            shot.ReadPixels(new Rect(0, 0, own.width, own.height), 0, 0, false);
            shot.Apply(false);
            RenderTexture.active = was;
            byte[] jpg = shot.EncodeToJPG(92);
            string dir = GillaGallery.Halfway;
            Directory.CreateDirectory(dir);
            string file = Path.Combine(dir, GillaGallery.Prefix + "_" + DateTime.Now.ToString("yyyy-MM-dd_HH-mm-ss-fff") + ".jpg");
            File.WriteAllBytes(file, jpg);
            Sound(shutterSound);
            flashUntil = Time.time + 0.15f;
            GillaGallery.Save(file, GillaGallery.Album, (ok, where) => Later(() =>
            {
                dirty = true;
                if (ok)
                {
                    PhotosSaved++;
                    LastSaved = where ?? "";
                    Say("PHOTO SAVED", Lime, 1.5f);
                }
                else
                {
                    Say("PHOTO FAILED", Red, 2f);
                }
            }));
        }
        catch (Exception e)
        {
            RenderTexture.active = was;
            Refuse("PHOTO FAILED");
            Debug.LogWarning("[GillaLivCamera] photo failed: " + e.Message);
        }
        finally
        {
            if (shot != null) Destroy(shot);
        }
    }

    private void Record()
    {
        if (recNow)
        {
            bool stopped;
            if (StopForTest != null)
            {
                stopped = StopForTest();
            }
            else
            {
                LckResult r = null;
                try { r = service != null ? service.StopRecording() : null; } catch (Exception) { r = null; }
                stopped = Ok(r);
                if (!stopped) Refuse(Short(r, "STOP"));
            }
            if (stopped) Say("STOPPING...", Orange, 2f);
            return;
        }
        if (streamNow || streamStep == StreamStep.Live) { Refuse("END THE STREAM FIRST"); return; }
        if (Saving) { Refuse("WAIT: STILL SAVING"); return; }
        if (Starting) return;
        if (StartForTest != null)
        {
            if (StartForTest()) startingSince = Time.time;
            else Refuse("REC FAILED");
            return;
        }
        if (!CanRecordHere) { Refuse("LIV DOESN'T WORK HERE"); return; }
        ILckService s = Service();
        if (s == null || !activeSet)
        {
            Refuse(trouble.Length > 0 ? trouble : "LIV ISN'T READY");
            return;
        }
        try
        {
            SetTrack(s);
            bool micOn = mic && GillaMic.Allowed;
            if (mic && !micOn) GillaMic.AskOnce();
            s.SetMicrophoneCaptureActive(micOn);
            LckResult r = s.StartRecording();
            if (!Ok(r))
            {
                SetMic(false);
                Refuse(Short(r, "REC"));
                return;
            }
            startingSince = Time.time;
            Say("STARTING...", Orange, 2f);
        }
        catch (Exception e)
        {
            SetMic(false);
            Refuse("REC FAILED");
            Debug.LogWarning("[GillaLivCamera] recording didn't start: " + e.Message);
        }
    }

    // ---------------------------------------------------------------- going live (LIV's flow)

    // LIVE: sets streaming up (the first time, or after trouble), goes live once it's ready, ends a
    // stream, or cancels a setup that's under way.
    private void StreamPressed()
    {
        if (!CanRecordHere)
        {
            Refuse("LIV DOESN'T WORK HERE");
            return;
        }
        if (recNow || Starting)
        {
            Refuse("STOP RECORDING FIRST");
            return;
        }
        if (streamNow || streamStep == StreamStep.Live)
        {
            bool stopped;
            if (LiveForTest != null)
            {
                stopped = true;
                Later(() => WasStreamStopped(true, ""));
            }
            else
            {
                LckResult r = null;
                try { r = service != null ? service.StopStreaming() : null; } catch (Exception) { r = null; }
                stopped = Ok(r);
                if (!stopped) Refuse(Short(r, "STOP"));
            }
            if (stopped) Say("ENDING THE STREAM...", Orange, 2f);
            return;
        }
        switch (streamStep)
        {
            case StreamStep.Ready:
                _ = GoLive(Fresh(true));
                break;
            case StreamStep.Off:
            case StreamStep.Trouble:
                SetUp();
                break;
            default:
                StopSetup(true);
                Say("STREAM SETUP CANCELLED", Silver, 1.5f);
                break;
        }
    }

    // From the top: is this headset logged in to LIV, and has its user picked where to stream?
    private void SetUp()
    {
        ILckCore c = Core();
        if (c == null)
        {
            Step(StreamStep.Trouble);
            streamTrouble = trouble.Length > 0 ? trouble : "LIV ISN'T RUNNING";
            streamHint = "PRESS LIVE TO TRY AGAIN";
            streamDetail = "";
            return;
        }
        CancellationToken stop = Fresh(true);
        Step(StreamStep.Checking);
        _ = CheckStream(stop);
    }

    // A new run of the setup's polling (the last one stops); wanted: it should come back after a pause.
    private CancellationToken Fresh(bool wanted)
    {
        if (setupStop != null)
        {
            setupStop.Cancel();
            setupStop.Dispose();
        }
        setupStop = new CancellationTokenSource();
        setupWanted = wanted;
        return setupStop.Token;
    }

    // Stops the polling; forget: and leaves the steps (back to Off).
    private void StopSetup(bool forget)
    {
        Fresh(false);
        if (forget && streamStep != StreamStep.Live && streamStep != StreamStep.Ready)
        {
            Step(StreamStep.Off);
        }
    }

    // A pause, or the headset lying still: the polling stops, and is wanted again after.
    private void PauseSetup()
    {
        if (setupStop == null) return;
        bool wanted = setupWanted;
        Fresh(wanted);
    }

    private void ResumeSetup()
    {
        if (!setupWanted || !StepsOpen()) return;
        CancellationToken stop = Fresh(true);
        Step(StreamStep.Checking);
        _ = CheckStream(stop);
    }

    // Waits, false if the setup was stopped meanwhile (never throws).
    private static async Task<bool> Wait(int ms, CancellationToken stop)
    {
        if (stop.IsCancellationRequested) return false;
        try
        {
            await Task.Delay(Mathf.Max(1, ms), stop);
            return !stop.IsCancellationRequested;
        }
        catch (OperationCanceledException)
        {
            return false;
        }
    }

    private bool Gone(CancellationToken stop)
    {
        return stop.IsCancellationRequested || this == null;
    }

    // As LIV's GetCurrentState: logged in and configured -> Ready; logged in -> Pick; not -> Code.
    private async Task CheckStream(CancellationToken stop)
    {
        try
        {
            ILckCore c = Core();
            if (c == null) return;
            Result<bool> r = await c.HasUserConfiguredStreaming();
            if (Gone(stop)) return;
            if (r != null && r.IsOk)
            {
                if (r.Ok)
                {
                    Step(StreamStep.Ready);
                    Say("READY: PRESS LIVE TO GO LIVE", Lime, 4f);
                }
                else
                {
                    Step(StreamStep.Pick);
                    _ = WaitForPick(stop);
                }
                return;
            }
            if (r != null && r.Err == CoreError.UserNotLoggedIn)
            {
                Step(StreamStep.Code);
                _ = ShowCode(stop);
                return;
            }
            await StreamFailedFrom(r != null ? r.Err : CoreError.InternalError, r != null ? r.Message : "", stop);
        }
        catch (Exception e)
        {
            if (!Gone(stop)) StreamFailed(CoreError.InternalError, e.Message, 10f);
        }
    }

    // As LIV's ShowCodeState: a login code to enter in LIV Hub ("ABC-DEF").
    private async Task ShowCode(CancellationToken stop)
    {
        try
        {
            ILckCore c = Core();
            if (c == null) return;
            streamCode = "";
            while (!Gone(stop))
            {
                Result<string> r = await c.StartLoginAttemptAsync();
                if (Gone(stop)) return;
                if (r != null && r.IsOk && !string.IsNullOrEmpty(r.Ok))
                {
                    string code = r.Ok.Trim().ToUpperInvariant();
                    streamCode = code.Length > 3 && code.IndexOf('-') < 0 ? code.Insert(3, "-") : code;
                    dirty = true;
                    _ = WaitForLogin(stop);
                    return;
                }
                CoreError? e = r != null ? r.Err : CoreError.InternalError;
                if (e == CoreError.LoginAttemptExpired)
                {
                    Expired();
                    return;
                }
                if (e != CoreError.UserNotLoggedIn && e != CoreError.StreamingProviderError && r != null && !r.IsOk)
                {
                    await StreamFailedFrom(e, r.Message, stop);
                    return;
                }
                if (!await Wait(3000, stop)) return;
            }
        }
        catch (Exception e)
        {
            if (!Gone(stop)) StreamFailed(CoreError.InternalError, e.Message, 10f);
        }
    }

    // As LIV's WaitForUserToPairTablet: till the code's been entered (15 minutes at most).
    private async Task WaitForLogin(CancellationToken stop)
    {
        try
        {
            ILckCore c = Core();
            if (c == null) return;
            float since = Time.realtimeSinceStartup;
            int inside = 0;
            while (!Gone(stop))
            {
                if (Time.realtimeSinceStartup - since >= LoginLasts)
                {
                    Expired();
                    return;
                }
                Result<bool> r = await c.CheckLoginCompletedAsync();
                if (Gone(stop)) return;
                if (r != null && r.IsOk)
                {
                    inside = 0;
                    if (r.Ok)
                    {
                        Step(StreamStep.Pick);
                        _ = WaitForPick(stop);
                        return;
                    }
                }
                else
                {
                    CoreError? e = r != null ? r.Err : CoreError.InternalError;
                    if (e == CoreError.InternalError)
                    {
                        if (++inside >= 3)
                        {
                            Expired();
                            return;
                        }
                    }
                    else if (e == CoreError.LoginAttemptExpired)
                    {
                        Expired();
                        return;
                    }
                    else if (e != CoreError.UserNotLoggedIn && e != CoreError.StreamingProviderError)
                    {
                        await StreamFailedFrom(e, r != null ? r.Message : "", stop);
                        return;
                    }
                }
                if (!await Wait(2500, stop)) return;
            }
        }
        catch (Exception e)
        {
            if (!Gone(stop)) StreamFailed(CoreError.InternalError, e.Message, 10f);
        }
    }

    // As LIV's WaitingForConfigureState: logged in, till the user's picked where to stream in LIV Hub.
    private async Task WaitForPick(CancellationToken stop)
    {
        try
        {
            ILckCore c = Core();
            if (c == null) return;
            while (!Gone(stop))
            {
                Result<bool> r = await c.HasUserConfiguredStreaming();
                if (Gone(stop)) return;
                if (r != null && r.IsOk)
                {
                    if (r.Ok)
                    {
                        Step(StreamStep.Ready);
                        Say("READY: PRESS LIVE TO GO LIVE", Lime, 4f);
                        return;
                    }
                }
                else if (r != null && r.Err == CoreError.UserNotLoggedIn)
                {
                    Step(StreamStep.Code);
                    _ = ShowCode(stop);
                    return;
                }
                else
                {
                    await StreamFailedFrom(r != null ? r.Err : CoreError.InternalError, r != null ? r.Message : "", stop);
                    return;
                }
                if (!await Wait(2500, stop)) return;
            }
        }
        catch (Exception e)
        {
            if (!Gone(stop)) StreamFailed(CoreError.InternalError, e.Message, 10f);
        }
    }

    // As LIV's StartStreamIfNoLivHubChanges: still configured? then LIV goes live.
    private async Task GoLive(CancellationToken stop)
    {
        try
        {
            ILckService s = Service();
            ILckCore c = Core();
            if (s == null || c == null || !activeSet)
            {
                StartFailed(trouble.Length > 0 ? trouble : "LIV ISN'T READY");
                return;
            }
            Say("GOING LIVE...", Orange, 3f);
            Result<bool> r = await c.HasUserConfiguredStreaming();
            if (Gone(stop)) return;
            if (r == null || !r.IsOk || !r.Ok)
            {
                if (r != null && !r.IsOk && r.Err != CoreError.UserNotLoggedIn)
                {
                    await StreamFailedFrom(r.Err, r.Message, stop);
                    return;
                }
                SetUp();
                return;
            }
            if (recNow)
            {
                StartFailed("STOP RECORDING FIRST");
                return;
            }
            SetTrack(s);
            bool micOn = mic && GillaMic.Allowed;
            if (mic && !micOn) GillaMic.AskOnce();
            SetMic(micOn);
            if (LiveForTest != null)
            {
                bool ok = LiveForTest();
                Later(() => WasStreamStarted(ok, ok ? "" : "STREAM FAILED"));
                return;
            }
            LckResult started = s.StartStreaming();
            if (!Ok(started))
            {
                SetMic(false);
                StartFailed(Short(started, "LIVE"));
                return;
            }
            startingSince = Time.time;
        }
        catch (Exception e)
        {
            SetMic(false);
            StartFailed("STREAM FAILED");
            Debug.LogWarning("[GillaLivCamera] going live failed: " + e.Message);
        }
    }

    private void StreamStarted(LckResult r)
    {
        bool ok = Ok(r);
        string why = r != null ? LivWords(r.Message) : "";
        Later(() => WasStreamStarted(ok, why));
    }

    private void WasStreamStarted(bool ok, string why)
    {
        startingSince = 0f;
        dirty = true;
        if (ok)
        {
            Step(StreamStep.Live);
            liveSince = Time.time;
            Sound(startSound);
            Say("YOU'RE LIVE", Red, 2f);
            return;
        }
        SetMic(false);
        string said = "";
        try
        {
            ILckCore c = Core();
            if (c != null) said = LivWords(c.GetLastStreamingError());
        }
        catch (Exception) { }
        StartFailed(said.Length > 0 ? said : why.Length > 0 ? why : "STREAM FAILED");
    }

    // Going live didn't happen: still set up, so LIVE tries again.
    private void StartFailed(string message)
    {
        startingSince = 0f;
        Step(StreamStep.Ready);
        var said = StartTrouble(message);
        Say(said.words, Red, 4f);
        streamHint = said.hint;
    }

    // What to say when going live fails, and what to do about it.
    public static (string words, string hint) StartTrouble(string message)
    {
        string m = LivWords(message);
        if (m.Length == 0) m = "STREAM FAILED";
        string low = (message ?? "").ToLowerInvariant();
        if (low.Contains("subscri")) return ("STREAMING NEEDS LIV SUB", "SUBSCRIBE IN LIV HUB");
        if (low.Contains("key") || low.Contains("auth") || low.Contains("token")) return (m, "RECONNECT YOUR ACCOUNT IN LIV HUB");
        if (low.Contains("network") || low.Contains("connect") || low.Contains("timeout")) return (m, "CHECK THE HEADSET'S WI-FI");
        return (m, "PRESS LIVE TO TRY AGAIN");
    }

    private void StreamStopped(LckResult r)
    {
        bool ok = Ok(r);
        string why = r != null ? LivWords(r.Message) : "";
        Later(() => WasStreamStopped(ok, why));
    }

    private void WasStreamStopped(bool ok, string why)
    {
        startingSince = 0f;
        liveSince = 0f;
        SetMic(false);
        dirty = true;
        // Back to recording's sizes for the preview (as LIV's tablet does on leaving its stream page).
        if (service != null)
        {
            try { service.SetActiveCaptureType(LckCaptureType.Recording); } catch (Exception) { }
        }
        if (streamStep == StreamStep.Live) Step(StreamStep.Ready);
        Say(ok ? "STREAM ENDED" : (why.Length > 0 ? why : "THE STREAM STOPPED"), ok ? Silver : Red, 3f);
    }

    // The login code ran out before it was entered: the setup ends.
    private void Expired()
    {
        StopSetup(true);
        Say("THE CODE RAN OUT: PRESS LIVE AGAIN", Orange, 4f);
    }

    // LIV's account services said no: say why, wait as long as it asks, and look again.
    private async Task StreamFailedFrom(CoreError? e, string message, CancellationToken stop)
    {
        float wait = 10f;
        string said = message;
        switch (e)
        {
            case CoreError.RateLimiterBackoff:
                wait = 10f;
                try
                {
                    ILckCore c = Core();
                    Result<float> left = c != null ? await c.GetRemainingBackoffTimeSeconds() : null;
                    if (left != null && left.IsOk) wait = Mathf.Max(3f, (float)Math.Truncate(left.Ok));
                }
                catch (Exception) { }
                break;
            case CoreError.ServiceUnavailable:
            case CoreError.InternalError:
                wait = 10f;
                break;
            case CoreError.InvalidArgument:
                wait = 7f;
                break;
            case CoreError.MissingTrackingId:
            case CoreError.InvalidTrackingId:
                wait = 30f;
                break;
            case CoreError.StreamingProviderError:
                wait = 5f;
                try
                {
                    ILckCore c = Core();
                    string last = c != null ? c.GetLastStreamingError() : null;
                    if (!string.IsNullOrEmpty(last)) said = last;
                }
                catch (Exception) { }
                break;
            case CoreError.LoginAttemptExpired:
                Expired();
                return;
            case CoreError.UserNotLoggedIn:
                wait = 1f;
                break;
        }
        if (Gone(stop)) return;
        StreamFailed(e, said, wait);
        if (await Wait(Mathf.RoundToInt(wait * 1000f), stop))
        {
            Step(StreamStep.Checking);
            _ = CheckStream(stop);
        }
    }

    private void StreamFailed(CoreError? e, string message, float wait)
    {
        Step(StreamStep.Trouble);
        retryAt = Time.time + wait;
        switch (e)
        {
            case CoreError.RateLimiterBackoff:
                streamTrouble = "LIV IS BUSY";
                streamHint = "TOO MANY TRIES: WAITING";
                break;
            case CoreError.ServiceUnavailable:
                streamTrouble = "CAN'T REACH LIV";
                streamHint = "CHECK THE HEADSET'S WI-FI";
                break;
            case CoreError.MissingTrackingId:
            case CoreError.InvalidTrackingId:
                streamTrouble = "THIS GAME'S LIV ID IS WRONG";
                streamHint = "LCKSETTINGS: TRACKING ID";
                break;
            case CoreError.InvalidArgument:
                streamTrouble = "LIV DIDN'T UNDERSTAND";
                streamHint = "TRYING AGAIN";
                break;
            case CoreError.StreamingProviderError:
                streamTrouble = "THE STREAM SITE SAID NO";
                streamHint = "CHECK YOUR STREAM IN LIV HUB";
                break;
            default:
                streamTrouble = "LIV HAD A PROBLEM";
                streamHint = "TRYING AGAIN";
                break;
        }
        streamDetail = LivWords(message);
        Debug.Log("[GillaLivCamera] streaming setup: " + e + " " + message);
    }

    private void Step(StreamStep to)
    {
        if (streamStep == to) return;
        streamStep = to;
        if (to != StreamStep.Code) streamCode = to == StreamStep.Pick || to == StreamStep.Ready || to == StreamStep.Live ? "" : streamCode;
        if (to != StreamStep.Trouble)
        {
            streamTrouble = "";
            streamDetail = "";
            if (to != StreamStep.Ready) streamHint = "";
        }
        dirty = true;
    }

    // The steps' page is over the picture while LIV's being set up.
    private bool StepsOpen()
    {
        return streamStep == StreamStep.Checking || streamStep == StreamStep.Code || streamStep == StreamStep.Pick || streamStep == StreamStep.Trouble;
    }

    private string StreamTime()
    {
        if (!streamNow && streamStep != StreamStep.Live) return "";
        if (service != null)
        {
            try
            {
                LckResult<TimeSpan> d = service.GetStreamDuration();
                if (d != null && d.Success) return Seconds(d.Result);
            }
            catch (Exception) { }
        }
        return Seconds(TimeSpan.FromSeconds(liveSince > 0f ? Time.time - liveSince : 0f));
    }

    private void Say(string words, Color32[] colours, float seconds)
    {
        notice = words ?? "";
        noticeColours = colours ?? Milk;
        noticeUntil = Time.time + seconds;
        dirty = true;
    }

    // ---------------------------------------------------------------- the screen

    private void Tally(bool recording)
    {
        if (body == null || tallySlot < 0 || tallySlot >= body.sharedMaterials.Length) return;
        bool lit = recording && (Time.time % 1f) < 0.7f;
        if (lampSet && lit == lampLit) return;
        lampSet = true;
        lampLit = lit;
        body.GetPropertyBlock(tallyBlock, tallySlot);
        tallyBlock.SetColor(BaseColor, lit ? new Color(1f, 0.12f, 0.08f, 1f) : tallyOff);
        tallyBlock.SetColor(EmissionColor, lit ? new Color(4f, 0.35f, 0.2f, 1f) : tallyGlowOff);
        body.SetPropertyBlock(tallyBlock, tallySlot);
    }

    private string Seconds(TimeSpan t)
    {
        int s = Mathf.Max(0, (int)t.TotalSeconds);
        return (s / 60).ToString("00") + ":" + (s % 60).ToString("00");
    }

    private string RecTime()
    {
        if (!recNow) return "";
        if (service != null)
        {
            try
            {
                LckResult<TimeSpan> d = service.GetRecordingDuration();
                if (d != null && d.Success) return Seconds(d.Result);
            }
            catch (Exception) { }
        }
        return Seconds(TimeSpan.FromSeconds(recordingSince > 0f ? Time.time - recordingSince : 0f));
    }

    private void Redraw()
    {
        Redraw(true);
    }

    private void Redraw(bool force)
    {
        dirty = false;
        float now = Time.time;
        bool blink = ((int)(now * 2f) & 1) == 0;
        bool flash = now < flashUntil;
        string pressed = now < pressedUntil ? pressedId : "";
        string time = RecTime();
        RenderTexture view = PreviewTexture;
        string key = string.Concat(new string[]
        {
            awake ? "A" : "a", hidden ? "H" : "h", ((int)mode).ToString(), Fov.ToString(), Smoothing.ToString(), distance.ToString("0.00"),
            mic ? "M" : "m", Flipped ? "F" : "f", qualityAt.ToString(), portrait ? "P" : "p", recNow ? "R" : "r", time,
            recNow && blink ? "B" : "b", Saving ? "S" : "s", Notice, pressed, flash ? "!" : ".", trouble,
            view != null ? view.GetInstanceID().ToString() + "x" + view.width : "-",
            ((int)streamStep).ToString(), streamNow ? "L" : "l", StreamTime(), streamCode, streamTrouble, streamHint, streamDetail,
            streamStep == StreamStep.Trouble ? Mathf.CeilToInt(Mathf.Max(0f, retryAt - now)).ToString() : "",
            StepsOpen() && blink ? "b" : "B"
        });
        if (!force && key == shown && tex != null) return;
        shown = key;
        if (tex == null)
        {
            tex = new Texture2D(W, H, TextureFormat.RGBA32, false);
            tex.name = "GillaLivCamera";
            tex.filterMode = FilterMode.Point;
            tex.wrapMode = TextureWrapMode.Clamp;
            px = new Color32[W * H];
        }
        bool live = awake && view != null;
        if (awake) DrawCamera(live, recNow, time, blink, pressed, flash);
        else DrawStandby();
        tex.SetPixels32(px);
        tex.Apply(false);
        ToScreen(live && !hidden, view);
    }

    private void ToScreen(bool live, RenderTexture view)
    {
        if (body == null || screenSlot < 0 || screenSlot >= body.sharedMaterials.Length) return;
        body.GetPropertyBlock(screenBlock, screenSlot);
        screenBlock.SetTexture(BaseMap, tex);
        screenBlock.SetTexture(PreviewTex, view != null ? (Texture)view : Texture2D.blackTexture);
        screenBlock.SetFloat(PreviewOn, live ? 1f : 0f);
        RectInt b = picture;
        screenBlock.SetVector(PreviewBox, new Vector4((float)b.x / W, 1f - (float)(b.y + b.height) / H, (float)(b.x + b.width) / W, 1f - (float)b.y / H));
        body.SetPropertyBlock(screenBlock, screenSlot);
    }

    // The picture's box: the preview's, narrowed to the video's shape.
    private RectInt Fit(RectInt box, RenderTexture view)
    {
        float aspect;
        if (view != null && view.height > 0) aspect = (float)view.width / view.height;
        else aspect = portrait ? 9f / 16f : 16f / 9f;
        float boxAspect = (float)box.width / box.height;
        if (aspect > boxAspect)
        {
            int h = Mathf.Max(1, Mathf.RoundToInt(box.width / aspect));
            return new RectInt(box.x, box.y + (box.height - h) / 2, box.width, h);
        }
        int w = Mathf.Max(1, Mathf.RoundToInt(box.height * aspect));
        return new RectInt(box.x + (box.width - w) / 2, box.y, w, box.height);
    }

    private void Fill(int x, int y, int w, int h, Color32 c)
    {
        PixelFont.Fill(px, W, H, x, y, w, h, c);
    }

    // On its stand (or put down asleep): GillaCAM, PICK ME UP TO FILM, and where the videos go.
    private void DrawStandby()
    {
        picture = new RectInt(0, 0, 0, 0);
        Fill(0, 0, W, H, Band);
        Dashed(6, 6, W - 12, H - 12, Dash);
        int logo = title != null && title.Measure("GillaCAM", 3) <= W - 40 ? 3 : 2;
        Line(title, W / 2, 50, "GillaCAM", new ScreenFont.Style { scale = logo, slant = 0.25f, colours = Silver, shadow = Shadow }, true);
        Line(title, W / 2, 100, "PICK ME UP TO FILM", new ScreenFont.Style { scale = 1, colours = Lime, shadow = Shadow }, true);
        Line(title, W / 2, 116, "VIDEOS AND PHOTOS GO TO", new ScreenFont.Style { scale = 1, colours = Orange, shadow = Shadow }, true);
        Line(title, W / 2, 128, "YOUR HEADSET'S GALLERY", new ScreenFont.Style { scale = 1, colours = Orange, shadow = Shadow }, true);
        if (trouble.Length > 0)
        {
            Line(text, W / 2, 164, trouble, new ScreenFont.Style { scale = 1, colours = Red }, true);
        }
        else if (Saving)
        {
            Line(text, W / 2, 164, "SAVING...", new ScreenFont.Style { scale = 1, colours = Orange }, true);
        }
    }

    // A dotted frame (two on, two off).
    private void Dashed(int x, int y, int w, int h, Color32 colour)
    {
        for (int i = 0; i < w; i += 4)
        {
            int n = Mathf.Min(2, w - i);
            Fill(x + i, y, n, 1, colour);
            Fill(x + i, y + h - 1, n, 1, colour);
        }
        for (int i = 0; i < h; i += 4)
        {
            int n = Mathf.Min(2, h - i);
            Fill(x, y + i, 1, n, colour);
            Fill(x + w - 1, y + i, 1, n, colour);
        }
    }

    private void DrawCamera(bool live, bool recording, string time, bool blink, string pressed, bool flash)
    {
        Fill(0, 0, W, H, Band);
        RectInt box = Fit(portrait ? PortraitPreview : Preview, PreviewTexture);
        picture = box;
        Fill(Preview.x - 1, Preview.y - 1, Preview.width + 2, Preview.height + 2, G(0));
        if (live && !flash) Fill(box.x, box.y, box.width, box.height, Clear);
        else if (flash) Fill(box.x, box.y, box.width, box.height, G(255));
        else
        {
            Fill(box.x, box.y, box.width, box.height, G(16));
            Line(text, box.x + box.width / 2, box.y + box.height / 2 - 4, trouble.Length > 0 ? trouble : "STARTING LENS...", new ScreenFont.Style { scale = 1, colours = trouble.Length > 0 ? Red : Grey }, true);
        }
        // the three modes
        DrawTab("SELFIE", "SELFIE", mode == Mode.Selfie, pressed);
        DrawTab("FIRST", "1ST PERSON", mode == Mode.FirstPerson, pressed);
        DrawTab("THIRD", "3RD PERSON", mode == Mode.ThirdPerson, pressed);
        // going live, top right
        DrawLiveKey(blink, pressed);
        // what it's doing, over the picture's top left
        if (recording)
        {
            if (blink) Round(Preview.x + 9, Preview.y + 8, 4);
            Line(title, Preview.x + 17, Preview.y + 3, "REC " + time, new ScreenFont.Style { scale = 1, colours = Red, shadow = Shadow }, false);
        }
        else if (Saving)
        {
            Line(title, Preview.x + 5, Preview.y + 3, "SAVING", new ScreenFont.Style { scale = 1, colours = Orange, shadow = Shadow }, false);
        }
        else if (live && !flash && !hidden)
        {
            // PREVIEW, green on a dark tag, over the picture's top left
            int tagW = Measure(title, "PREVIEW", 1) + 6;
            Fill(box.x, box.y, tagW, 12, new Color32(24, 24, 26, 230));
            Line(title, box.x + 3, box.y + 2, "PREVIEW", new ScreenFont.Style { scale = 1, colours = Lime, shadow = Shadow }, false);
        }
        // the two rows
        Stepper(0, Fov.ToString(), pressed);
        Stepper(1, mode == Mode.ThirdPerson ? distance.ToString("0.00") + "M" : Smoothing.ToString(), pressed);
        RectInt p = Buttons["PORTRAIT"];
        Button(p, ButtonFill, pressed == "PORTRAIT");
        Label(p, portrait ? "PORTRAIT ON" : "PORTRAIT OFF", portrait ? Orange : Milk);
        // the foot: MIC (green while it's on), FLIP (nothing to flip in first person), the quality, PHOTO, REC
        Foot(0, "MIC", mic ? "ON" : "OFF", mic ? Lime : Grey, mic ? Milk : Dim, pressed);
        bool canFlip = mode != Mode.FirstPerson;
        string flip = mode == Mode.Selfie ? (selfieBack ? "BACK" : "FRONT") : mode == Mode.ThirdPerson ? (thirdFront ? "FRONT" : "BEHIND") : "-";
        Foot(1, "FLIP", flip, canFlip ? Milk : Dim, canFlip ? Milk : Dim, pressed);
        string size = QualitySize;
        Foot(2, QualityName.Length > 0 ? QualityName : "QUALITY", size.Length > 0 ? size : "-", Milk, Milk, pressed);
        RectInt ph = Buttons["PHOTO"];
        Button(ph, ButtonFill, pressed == "PHOTO");
        Label(ph, "PHOTO", Milk);
        RectInt rec = Buttons["REC"];
        Button(rec, recording ? RecFill : ButtonFill, pressed == "REC");
        // a red square and REC; filming, a white square (blinking) and STOP
        int sq = 12;
        int sqX = rec.x + 12;
        int sqY = rec.y + (rec.height - sq) / 2;
        if (!recording) Fill(sqX, sqY, sq, sq, Red[1]);
        else if (blink) Fill(sqX, sqY, sq, sq, G(240));
        string recWord = recording ? "STOP" : "REC";
        int recScale = title != null && title.Measure(recWord, 2) <= rec.width - (sqX - rec.x) - sq - 8 ? 2 : 1;
        int textMid = (sqX + sq + rec.x + rec.width) / 2;
        Line(title, textMid, TextY(title, recScale, rec.y, rec.height), recWord, new ScreenFont.Style { scale = recScale, colours = recording ? Milk : Red, shadow = Shadow }, true);
        // LIV's setup steps, over the picture while it's set up
        if (StepsOpen()) DrawStreamSteps(blink);
        // what it says, over the picture
        string said = Notice;
        if (said.Length > 0)
        {
            int y = box.y + box.height - 14;
            int wdt = Measure(text, said, 1) + 8;
            int x0 = box.x + box.width / 2 - wdt / 2;
            Fill(Mathf.Max(Preview.x, x0), y - 2, Mathf.Min(wdt, Preview.width), 12, new Color32(0, 0, 0, 170));
            Line(text, box.x + box.width / 2, y, said, new ScreenFont.Style { scale = 1, colours = noticeColours, shadow = Shadow }, true);
        }
        if (hidden)
        {
            Line(text, Preview.x + 4, Preview.y + Preview.height - 12, "HIDDEN", new ScreenFont.Style { scale = 1, colours = Silver, shadow = Shadow }, false);
        }
    }

    // LIVE: GO LIVE when ready, LIVE and the time while live, SETUP... while it's set up.
    private void DrawLiveKey(bool blink, string pressed)
    {
        RectInt b = Buttons["LIVE"];
        bool live = streamNow || streamStep == StreamStep.Live;
        Color32 fill = live ? RecFill : streamStep == StreamStep.Ready ? PickedFill : ButtonFill;
        Button(b, fill, pressed == "LIVE");
        string label;
        Color32[] colours = Milk;
        if (live)
        {
            if (blink) Round(b.x + 10, b.y + b.height / 2, 4);
            label = "LIVE " + StreamTime();
        }
        else if (streamStep == StreamStep.Ready) label = "GO LIVE";
        else if (streamStep == StreamStep.Trouble)
        {
            label = "STREAM: TROUBLE";
            colours = Red;
        }
        else if (StepsOpen()) label = "SETTING UP";
        else label = "STREAM";
        Label(new RectInt(b.x + (live ? 10 : 0), b.y, b.width - (live ? 10 : 0), b.height), label, colours);
    }

    // The setup's page, over the picture: what LIV is doing, the code to enter, or what went wrong.
    private void DrawStreamSteps(bool blink)
    {
        RectInt a = Preview;
        Fill(a.x, a.y, a.width, a.height, G(12));
        Outline(a.x, a.y, a.width, a.height, G(54));
        int cx = a.x + a.width / 2;
        Line(title, cx, a.y + 6, "GO LIVE WITH LIV", new ScreenFont.Style { scale = 1, colours = Orange, shadow = Shadow }, true);
        ScreenFont.Style body = new ScreenFont.Style { scale = 1, colours = Milk };
        ScreenFont.Style dim = new ScreenFont.Style { scale = 1, colours = Grey };
        switch (streamStep)
        {
            case StreamStep.Checking:
                Line(text, cx, a.y + 44, "LOOKING FOR YOUR LIV ACCOUNT" + (blink ? "..." : ""), body, true);
                break;
            case StreamStep.Code:
                Line(text, cx, a.y + 26, "LINK THIS HEADSET TO LIV:", body, true);
                Line(text, cx, a.y + 38, "ENTER THIS CODE IN LIV HUB", dim, true);
                if (streamCode.Length > 0)
                {
                    Line(title, cx, a.y + 56, streamCode, new ScreenFont.Style { scale = 3, colours = Lime, shadow = Shadow }, true);
                }
                else
                {
                    Line(text, cx, a.y + 62, "GETTING A CODE" + (blink ? "..." : ""), dim, true);
                }
                Line(text, cx, a.y + 100, "STREAM: CANCEL", dim, true);
                break;
            case StreamStep.Pick:
                Line(text, cx, a.y + 30, "LINKED!", new ScreenFont.Style { scale = 1, colours = Lime }, true);
                Line(text, cx, a.y + 46, "NOW PICK WHERE TO STREAM", body, true);
                Line(text, cx, a.y + 58, "IN LIV HUB" + (blink ? "..." : ""), body, true);
                Line(text, cx, a.y + 100, "STREAM: CANCEL", dim, true);
                break;
            case StreamStep.Trouble:
                Line(text, cx, a.y + 28, streamTrouble, new ScreenFont.Style { scale = 1, colours = Red }, true);
                Line(text, cx, a.y + 44, streamHint, body, true);
                if (streamDetail.Length > 0) Line(text, cx, a.y + 60, streamDetail, dim, true);
                int left = Mathf.CeilToInt(Mathf.Max(0f, retryAt - Time.time));
                Line(text, cx, a.y + 84, setupWanted && left > 0 ? "TRYING AGAIN IN " + left + "S" : "STREAM: TRY AGAIN", dim, true);
                break;
        }
    }

    private void DrawTab(string id, string label, bool picked, string pressed)
    {
        RectInt b = Buttons[id];
        Button(b, picked ? TabPicked : ButtonFill, pressed == id);
        Label(b, label, picked ? Milk : Grey);
    }

    // A key's word in the middle of its box: GillaOS's letters if they fit, the LCD's (bold) if not.
    private void Label(RectInt b, string word, Color32[] colours)
    {
        bool big = title != null && title.Measure(word, 1) <= b.width - 6;
        ScreenFont f = big ? title : text;
        Line(f, b.x + b.width / 2, TextY(f, 1, b.y, b.height), word, new ScreenFont.Style { scale = 1, bold = !big, colours = colours, shadow = Shadow }, true);
    }

    private void Button(RectInt box, Color32 fill, bool down)
    {
        Fill(box.x, box.y, box.width, box.height, down ? ButtonLit : fill);
        Outline(box.x, box.y, box.width, box.height, down ? G(200) : G(64));
    }

    private void Outline(int x, int y, int w, int h, Color32 colour)
    {
        Fill(x, y, w, 1, colour);
        Fill(x, y + h - 1, w, 1, colour);
        Fill(x, y, 1, h, colour);
        Fill(x + w - 1, y, 1, h, colour);
    }

    // A row on the right: its name, its -, its value and its +.
    private void Stepper(int i, string value, string pressed)
    {
        string minus = i == 0 ? "FOV-" : "ROW-";
        string plus = i == 0 ? "FOV+" : "ROW+";
        RectInt a = Buttons[minus];
        RectInt b = Buttons[plus];
        string name = i == 0 ? "FOV" : mode == Mode.ThirdPerson ? "DISTANCE" : "SMOOTH";
        Line(title, (a.x + b.x + b.width) / 2, a.y - 11, name, new ScreenFont.Style { scale = 1, colours = Orange, shadow = Shadow }, true);
        Button(a, ButtonFill, pressed == minus);
        Button(b, ButtonFill, pressed == plus);
        Line(title, a.x + a.width / 2, TextY(title, 2, a.y, a.height), "-", new ScreenFont.Style { scale = 2, colours = Milk }, true);
        Line(title, b.x + b.width / 2, TextY(title, 2, b.y, b.height), "+", new ScreenFont.Style { scale = 2, colours = Milk }, true);
        // the value in its own box between them: big if it fits
        int vx = a.x + a.width + 2;
        int vw = b.x - 2 - vx;
        Fill(vx, a.y, vw, a.height, ButtonFill);
        Outline(vx, a.y, vw, a.height, G(64));
        ScreenFont vf = title;
        int vs = 2;
        if (title == null || title.Measure(value, 2) > vw - 4) vs = 1;
        if (vs == 1 && (title == null || title.Measure(value, 1) > vw - 4)) vf = text;
        Line(vf, vx + vw / 2, TextY(vf, vs, a.y, a.height), value, new ScreenFont.Style { scale = vs, colours = Milk, shadow = Shadow }, true);
    }

    // A key along the foot: its name over its value (MIC / ON, FLIP / FRONT, SD 30 / 720P30).
    private void Foot(int i, string name, string value, Color32[] nameColours, Color32[] valueColours, string pressed)
    {
        string id = i == 0 ? "MIC" : i == 1 ? "FLIP" : "QUALITY";
        RectInt b = Buttons[id];
        Button(b, ButtonFill, pressed == id);
        Label(new RectInt(b.x, b.y + 6, b.width, 14), name, nameColours);
        ScreenFont vf = title != null && title.Measure(value, 1) <= b.width - 6 ? title : text;
        Line(vf, b.x + b.width / 2, b.y + 25, value, new ScreenFont.Style { scale = 1, colours = valueColours, shadow = Shadow }, true);
    }

    private void Round(int x, int y, int size)
    {
        int r2 = size * size;
        for (int dy = -size; dy <= size; dy++)
        {
            for (int dx = -size; dx <= size; dx++)
            {
                if (dx * dx + dy * dy > r2) continue;
                int xx = x + dx;
                int yy = y + dy;
                if (xx < 0 || yy < 0 || xx >= W || yy >= H) continue;
                px[(H - 1 - yy) * W + xx] = Red[1];
            }
        }
    }

    private void DrawCameraIcon(int cx, int cy)
    {
        Fill(cx - 9, cy - 5, 18, 11, G(220));
        Fill(cx - 4, cy - 8, 8, 3, G(220));
        Fill(cx - 3, cy - 2, 6, 5, G(40));
    }

    private static int Measure(ScreenFont font, string s, int scale)
    {
        return font != null ? font.Measure(s, scale) : PixelFont.Measure(s, scale);
    }

    // The y to draw a line at so its capitals sit in the middle of a box.
    private static int TextY(ScreenFont font, int scale, int boxY, int boxH)
    {
        if (font == null) return boxY + (boxH - 7 * scale) / 2;
        int cap = font.cap * scale;
        int above = (font.ascent - font.cap) * scale;
        return boxY + (boxH - cap) / 2 - above;
    }

    private int Line(ScreenFont font, int x, int y, string line, ScreenFont.Style style, bool centred)
    {
        if (string.IsNullOrEmpty(line)) return 0;
        if (style.colours == null) style.colours = Milk;
        if (font == null)
        {
            int scale = Mathf.Max(1, style.scale);
            int w = PixelFont.Measure(line, scale);
            PixelFont.Draw(px, W, H, centred ? x - w / 2 : x, y, line, style.colours[style.colours.Length - 1], scale);
            return w;
        }
        return centred ? font.DrawCentred(px, W, H, x, y, line, style) : font.Draw(px, W, H, x, y, line, style);
    }
}
