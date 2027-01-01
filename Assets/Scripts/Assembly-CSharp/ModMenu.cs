// ORIGINAL PROJECT ATTRIBUTION
// Project made by Tdiz (https://github.com/Tdiz-1). This notice must not be removed.
// Please preserve the original developer credits and attribution.
// This project contains substantial restoration, development,
// optimization, and implementation work by the credited developer.
// Future modifications and contributions should retain existing
// attribution and acknowledge the original work.

// Reconstructed from the IL2CPP build (decompiled, not the original source).
// The mod menu: the owner's hand menu (Kind.Owner), the sold boards (size, OP, punch, teleport) beside it or on
// their own, and the moderator board. This file: every field (the build's names, types and starting values, from
// its .ctor/.cctor), the nested types, and the menu's life (Boot, AttachIfOwner, Awake, Start, Leave, OnDestroy).
using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
using UnityEngine.SceneManagement;
using GorillaLocomotion;
using Object = UnityEngine.Object;

[DefaultExecutionOrder(60)]
public partial class ModMenu : MonoBehaviour
{
    public enum Kind
    {
        Owner = 0,
        Size = 1,
        OP = 2,
        SizeAndOP = 3,
        Punch = 4,
        Moderator = 5,
        Teleport = 6
    }

    private class Item
    {
        public string label;
        public Func<bool> on;
        public Func<string> value;
        public Action press;
        public bool repeats;
        public Func<bool> locked;
        public string lockNote;
    }

    private class Page
    {
        public string title;
        public readonly List<Item> items = new List<Item>();
    }

    private class Hit
    {
        public RectTransform rt;
        public Image bg;
        public Text label;
        public Vector2 size;
        public Vector2 basePos;
        public Action act;
        public float pressT;
        public float hoverT;
        public bool hovered;
    }

    private class Row : Hit
    {
        public Item item;
        public Text value;
        public Text arrow;
        public Image track;
        public Image knob;
        public Image glow;
        public Image[] box;
        public Color offCol;
        public Color onCol;
        public float knobT;
        public Image[] lockIcon;
        public Text lockNote;
    }

    private enum Place
    {
        Held = 0,
        Palm = 1,
        PalmFlipped = 2,
        BackOfHand = 3,
        BesideHand = 4
    }

    private class Marker
    {
        public LineRenderer box;
        public TextMesh label;
        public CharacterController cc;
    }

    // ---- moderator board (its steps and players are ModMenu.Moderator.cs's ModStep / ModPlayer) ----
    public static readonly ValueTuple<string, int>[] ModTimes = new ValueTuple<string, int>[]
    {
        ("5 MINUTES", 5), ("15 MINUTES", 15), ("1 HOUR", 60), ("6 HOURS", 360), ("1 DAY", 1440), ("7 DAYS", 10080)
    };
    public static readonly ValueTuple<string, int>[] ModBanDays = new ValueTuple<string, int>[]
    {
        ("1 DAY", 1440), ("2 DAYS", 2880), ("3 DAYS", 4320), ("4 DAYS", 5760), ("5 DAYS", 7200), ("6 DAYS", 8640), ("7 DAYS", 10080)
    };
    public static readonly string[] ModReasons = new string[]
    {
        "HATE SPEECH", "CHEATING", "TOXIC BEHAVIOUR", "HARASSMENT", "SPAMMING", "BAD NAME"
    };
    public static readonly ValueTuple<string, int>[] CloseTimes = new ValueTuple<string, int>[]
    {
        ("30 MINUTES", 30), ("1 HOUR", 60), ("6 HOURS", 360), ("1 DAY", 1440)
    };
    public static Func<bool> ModOwnerNow = () => ModMenuAccess.RowRing;
    public static Action<string, int, string, Action<bool, string>> ModCloseSend = GillaCloud.StretchSwing;
    public static Func<List<ModPlayer>> ModPlayersNow = PlayersInRoom;
    public static Action<string, string, int, string, string, Action<bool, string>> ModSend = GillaCloud.FadePhase;
    public static Action<string, string, int, string, string, Action<bool, string, string>> ModSendRaw = GillaCloud.QueuePath;
    private ModStep modStep;
    private ModPlayer modWho;
    private string modWhat = "";
    private string modWhy = "";
    private string modListed = "";
    private string modRoom = "";
    private string modRoomCode = "";
    private int modMinutes;
    private int modFrom;
    private bool modSending;
    private float modListAt;

    private static Kind making;
    private bool leaving;
    private bool wasOff;
    private NetworkBootstrap.Lobby? game;

    [Header("Which menu")]
    public Kind kind;
    [Tooltip("A shop menu's stand: its board stands here (its face out along this transform's -Z), up while you're near.")]
    public Transform stand;
    [Tooltip("A shop menu's board: how wide it is (m), and how near your head must be for it to be up (m).")]
    public float standWidth = 0.46f;
    public float standReach = 2.4f;
    [Header("Menu")]
    [Tooltip("Your right index fingertip, this far (m) out from the controller along where it points (when the ape's own isn't to be had).")]
    public float fingerLength = 0.07f;
    [Tooltip("A press counts this far (m) in front of a row's face, and this far behind it.")]
    public float pressReach = 0.022f;
    public float pressThrough = 0.03f;
    [Tooltip("Seconds before another row can be pressed.")]
    public float pressCooldown = 0.22f;
    [Tooltip("Played on a press (empty: borrowed from one of the map's own buttons).")]
    public AudioClip click;
    [Header("Mods")]
    [Tooltip("Speed boost: the jump multiplier and the cap on launch speed are multiplied by these.")]
    public float boostMultiplier = 1.3f;
    public float boostMaxJump = 1.6f;
    [Tooltip("Super jump: the same, multiplied again.")]
    public float superJump = 1.8f;
    public float superMaxJump = 2.2f;
    [Tooltip("Low gravity: this much of the gravity there was.")]
    public float lowGravity = 0.35f;
    [Tooltip("Long arms: your hands reach this much further (m), and the most an arm can stretch grows by this much.")]
    public float longArmReach = 0.28f;
    public float longArmStretch = 0.6f;
    [Tooltip("Platforms: how wide each one is (m).")]
    public float platformSize = 0.32f;
    public Color monsterColour = new Color(1f, 0.18f, 0.12f, 1f);
    public Color playerColour = new Color(0.25f, 0.85f, 1f, 1f);

    // RECOVERY: kept for project callers (not in build) — the build inlined these numbers (ModMenu.part5/part6).
    private const int SpawnMask = -1797;
    private const int ItemsAtMost = 150;

    private float W = 640f;
    private static readonly float FullH = 849f;
    private float H = FullH;
    private static readonly Color OpLitBand = new Color(0.34f, 0.06f, 0.12f, 1f);
    public static readonly Color OpGlow = new Color(0.86f, 0.06f, 0.13f, 1f);
    public static readonly Color OpGlow2 = new Color(0.95f, 0.32f, 0.62f, 1f);
    private static readonly Color SimpleOff = new Color(0.078431375f, 0.078431375f, 0.078431375f, 1f);
    private static readonly Color SimpleOn = GreyOf(GillaBoardLook.PickedBand.r);
    private static readonly Color SimpleBox = new Color(0.47058824f, 0.47058824f, 0.47058824f, 1f);
    private static readonly Color SimpleBoxOn = GreyOf(GillaBoardLook.Solid.r);
    private static readonly Color SimpleWhere = new Color(0.74509805f, 0.74509805f, 0.74509805f, 1f);
    private ModMenu host;
    private bool extra;
    private static ModMenu makingHost;
    private readonly List<Item> simpleItems = new List<Item>();
    private bool opLook;
    private bool teleLook;
    private bool showSize;
    private bool swapping;
    private Outline titleRim;
    private Image frameDots;
    private Image wash;
    private Sprite dotsSprite;
    private Hit swapKey;
    private Sprite backSprite;
    private Font titleFont;
    private Font bodyFont;
    private Sprite square;
    private Color Accent;
    private Color AccentHot;
    private static readonly Color KnobOff = new Color(0.43137255f, 0.43137255f, 0.43137255f, 1f);
    private static readonly Color TextDim = new Color(1f, 1f, 1f, 0.55f);
    private static readonly Color DotOff = new Color(1f, 1f, 1f, 0.16f);
    private static readonly Quaternion AimFromGrip = Quaternion.Euler(60f, 0f, 0f);
    private readonly List<Page> pages = new List<Page>();
    private readonly List<Row> rows = new List<Row>();
    private readonly List<Image> dots = new List<Image>();
    private Hit prev;
    private Hit next;
    private int page;
    private Canvas canvas;
    private Transform root;
    private Text pageText;
    private Text countText;
    private Text footText;
    private Transform cursor;
    private Font font;
    private Sprite rounded;
    private Sprite circle;
    private Sprite soft;
    private Material unlitMat;
    private AudioSource sound;
    private bool shown;
    private bool closing;
    private float anim;
    private float closeAt;
    private float slide;
    private int slideDir = 1;
    private Hit lastTouched;
    private float nextPress;
    private string toast = "";
    private float toastUntil;
    private Transform apeTip;
    private Player gt;
    private Rigidbody body;
    private Vector3 spawnPos;
    private Quaternion spawnRot;
    private static readonly string[] PlaceNames = new string[] { "HELD", "PALM", "PALM (FLIPPED)", "BACK OF HAND", "BESIDE HAND" };
    private Place place;
    private float sizeM;
    private float upM;
    private float outM;
    private float turnDeg;
    private float flySpeed;
    // RECOVERY: unsure — the build fills these from static array data the dump can't show; the project's values kept.
    public static readonly float[] SoldSizes = new float[] { 0.5f, 0.75f, 1f, 1.25f, 1.5f };
    private static readonly ValueTuple<string, float>[] OwnerSizes = new ValueTuple<string, float>[]
    {
        ("TINY", 0.1f), ("MINI", 0.25f), ("SMALL", 0.5f), ("SHORT", 0.75f), ("NORMAL", 1f), ("BIG", 1.5f), ("GIANT", 2f)
    };
    // The teleport board's places: name, toast, where you land, which way you face, the level it needs.
    private static readonly ValueTuple<string, string, Vector3, Vector3, int>[] TeleportPlaces = new ValueTuple<string, string, Vector3, Vector3, int>[]
    {
        ("Spawn", "BACK AT SPAWN", Vector3.zero, Vector3.forward, 0),
        ("Backrooms", "AT THE BACKROOMS", new Vector3(-50.4f, -4.4f, 96.5f), Vector3.left, 0),
        ("Caves", "AT THE CAVES", new Vector3(58f, -4.38f, 72.3f), Vector3.back, 0),
        ("Deep Mines", "AT THE DEEP MINES", new Vector3(66f, -14.49f, -1f), Vector3.back, 20),
        ("Ember Mines", "AT THE EMBER MINES", new Vector3(112.58f, -87.22f, -49.73f), new Vector3(0.54f, 0f, -0.84f), 100),
    };
    private static readonly Color TeleGreen = new Color(0.16862746f, 1f, 0.22352941f, 1f);
    private static readonly Color TeleBox = new Color(0.14117648f, 0.8392157f, 0.19607843f, 1f);
    private static readonly Color TeleRow = new Color(0.023529412f, 0.15686275f, 0.039215688f, 1f);
    private static readonly Color TeleWhere = new Color(0.76862746f, 0.9254902f, 0.78431374f, 1f);
    private static readonly Color32 TeleSlabMid = new Color32(14, 74, 20, 255);
    private static readonly Color32 TeleSlabEdge = new Color32(5, 30, 8, 255);
    private static readonly Color TeleLockedRow = new Color(0.007843138f, 0.047058824f, 0.015686275f, 1f);
    private static readonly Color TeleLockedBox = new Color(0.0627451f, 0.29803923f, 0.08627451f, 1f);
    private static readonly Color TeleLockedWords = new Color(0.40784314f, 0.5019608f, 0.41568628f, 1f);
    private static readonly Color LockGold = new Color(0.9411765f, 0.7137255f, 0.1882353f, 1f);
    private Renderer[] hiddenToy;
    private static readonly List<ModMenu> rowBoards = new List<ModMenu>();
    private float nextRepeat;
    private Hit clicked;
    private bool fly;
    private bool fastFly;
    private bool speed;
    private bool superJumpOn;
    private bool longArms;
    private bool hover;
    private bool noclip;
    private bool floating;
    private bool savedUseGravity;
    private float baseJump;
    private float baseMaxJump;
    private float savedArmLength;
    private Vector3 savedLeftOffset;
    private Vector3 savedRightOffset;
    private LayerMask savedLayers;
    private readonly List<Collider> offColliders = new List<Collider>();
    private bool hadLongArms;
    private bool hadNoclip;
    private int gravityMode;
    private int gravityNow;
    private Vector3 savedGravity;
    private Vector3? checkpoint;
    private int playerCursor;
    private bool platforms;
    private Material platformMat;
    private Transform platL;
    private Transform platR;
    private readonly List<GameObject> dropped = new List<GameObject>();
    private bool monsterEsp;
    private bool playerEsp;
    private bool tracers;
    private Material espMat;
    private readonly Dictionary<Object, Marker> markers = new Dictionary<Object, Marker>();
    private readonly Dictionary<Object, LineRenderer> lines = new Dictionary<Object, LineRenderer>();
    private readonly List<Object> gone = new List<Object>();
    private readonly HashSet<Object> seen = new HashSet<Object>();
    private readonly Vector3[] corners = new Vector3[16];

    // The .cctor's SimpleOn / SimpleBoxOn: a board-look byte as an opaque grey.
    private static Color GreyOf(byte v)
    {
        float f = v / 255f;
        return new Color(f, f, f, 1f);
    }

    // The sold boards are the simple look; the owner's hand menu and the moderator board aren't.
    private bool Simple { get { return kind != Kind.Owner && kind != Kind.Moderator; } }

    public bool IsExtraBoard { get { return extra; } }

    // An extra board hung beside the owner's own menu.
    private bool OwnersSide { get { return extra && host != null && host.kind == Kind.Owner; } }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void Boot()
    {
        MonsterBrain.Frozen = false; // build: MonsterBrain.FrozenHere
        NetworkApe.InvisibleHere = false;
        SceneManager.sceneLoaded -= OnSceneLoaded;
        SceneManager.sceneLoaded += OnSceneLoaded;
        AttachIfOwner();
    }

    private static void OnSceneLoaded(Scene scene, LoadSceneMode mode)
    {
        AttachIfOwner();
    }

    // Puts the menu you may have on your rig (and the boards that go beside it), and takes off the ones you mayn't.
    public static void AttachIfOwner()
    {
        Player player = Player.Instance != null ? Player.Instance : Object.FindAnyObjectByType<Player>();
        if (player == null) return;

        Kind? menu = ModMenuAccess.HintStripe;
        ModMenu[] comps = player.GetComponents<ModMenu>();
        ModMenu main = null;
        for (int i = 0; i < comps.Length; i++)
        {
            ModMenu m = comps[i];
            if (m.leaving || m.extra) continue;
            if (menu.HasValue && m.kind == menu.Value && main == null)
            {
                main = m;
                continue;
            }
            m.Leave();
        }
        if (main == null && menu.HasValue)
        {
            making = menu.Value;
            makingHost = null;
            main = player.gameObject.AddComponent<ModMenu>();
        }

        // RECOVERY: unsure — the order of the five side kinds comes from static array data the dump can't show.
        Kind[] sides = new Kind[] { Kind.Size, Kind.OP, Kind.Punch, Kind.Moderator, Kind.Teleport };
        for (int s = 0; s < sides.Length; s++)
        {
            Kind k = sides[s];
            if (main != null && main.kind == k) continue;
            bool want = main != null && ModMenuAccess.PlaceThumb(k);
            ModMenu[] all = player.GetComponents<ModMenu>();
            bool found = false;
            for (int i = 0; i < all.Length; i++)
            {
                ModMenu m = all[i];
                if (m.leaving || !m.extra || m.kind != k) continue;
                if (want && !found && m.host == main)
                {
                    found = true;
                    continue;
                }
                m.Leave();
            }
            if (want && !found)
            {
                makingHost = main;
                making = k;
                player.gameObject.AddComponent<ModMenu>();
                makingHost = null;
            }
        }
    }

    private void Leave()
    {
        leaving = true;
        if (!extra)
        {
            AllOff();
            NormalSize();
        }
        else
        {
            Hide();
            if (kind == Kind.Punch)
            {
                MonsterPlayer.MenuPunches = false;
            }
            else if (!OwnersSide && host != null)
            {
                if (kind == Kind.OP) host.OpModsOff();
                else if (kind == Kind.Size) NormalSize();
            }
        }
        Destroy(this);
    }

    private static void NormalSize()
    {
        if (MonsterPlayer.Local == null) return;
        if (Mathf.Approximately(MonsterPlayer.ApeSize, 1f)) return;
        MonsterPlayer.Local.SetApeSize(1f, false);
    }

    private static Color Grey(int v)
    {
        float f = v / 255f;
        return new Color(f, f, f, 1f);
    }

    private void LoadPlacement()
    {
        int hold = PlayerPrefs.GetInt("Gilla.ModMenu.Hold", 0);
        place = (Place)(hold < 0 ? 0 : Mathf.Min(hold, PlaceNames.Length - 1));
        sizeM = PlayerPrefs.GetFloat("Gilla.ModMenu.Fit", 0.26f);
        upM = PlayerPrefs.GetFloat("Gilla.ModMenu.Up", 0.03f);
        outM = PlayerPrefs.GetFloat("Gilla.ModMenu.Out", 0.05f);
        turnDeg = PlayerPrefs.GetFloat("Gilla.ModMenu.Turn", 0f);
        flySpeed = PlayerPrefs.GetFloat("Gilla.ModMenu.FlySpeed", 9f);
    }

    private void SavePlacement()
    {
        PlayerPrefs.SetInt("Gilla.ModMenu.Hold", (int)place);
        PlayerPrefs.SetFloat("Gilla.ModMenu.Fit", sizeM);
        PlayerPrefs.SetFloat("Gilla.ModMenu.Up", upM);
        PlayerPrefs.SetFloat("Gilla.ModMenu.Out", outM);
        PlayerPrefs.SetFloat("Gilla.ModMenu.Turn", turnDeg);
        PlayerPrefs.SetFloat("Gilla.ModMenu.FlySpeed", flySpeed);
        PlayerPrefs.Save();
    }

    private void Awake()
    {
        host = makingHost;
        kind = making;
        extra = host != null;
        bool ok;
        if (extra)
        {
            ok = ModMenuAccess.PlaceThumb(kind);
        }
        else
        {
            Kind? menu = ModMenuAccess.HintStripe;
            ok = menu.HasValue && kind == menu.Value;
        }
        if (!ok)
        {
            Destroy(this);
            return;
        }
        SetLook();
        gt = GetComponent<Player>();
        body = GetComponent<Rigidbody>();
        spawnPos = transform.position;
        spawnRot = transform.rotation;
        LoadPlacement();
    }

    private void SetLook()
    {
        float f = GillaBoardLook.Solid.r / 255f;
        Accent = new Color(f, f, f, 1f);
        AccentHot = new Color(1f, 1f, 1f, 1f);
    }

    private void Start()
    {
        if (gt == null && stand != null)
        {
            gt = Player.Instance != null ? Player.Instance : Object.FindAnyObjectByType<Player>();
            if (gt != null)
            {
                body = gt.GetComponent<Rigidbody>();
                spawnPos = gt.transform.position;
                spawnRot = gt.transform.rotation;
            }
        }
        if (gt == null)
        {
            Destroy(this);
            return;
        }
        baseJump = gt.jumpMultiplier;
        baseMaxJump = gt.maxJumpSpeed;
        MonsterPlayer.RigChanging += RigChanging;
        MonsterPlayer.RigChanged += RigChanged;
        font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
        Font title = Resources.Load<Font>("Fonts/Gilla_PixelOperator8Bold");
        Font words = Resources.Load<Font>("Fonts/Gilla_PixelOperatorBold");
        titleFont = title != null ? title : font;
        Font.textureRebuilt += PointLetters;
        bodyFont = words != null ? words : font;
        showSize = PlayerPrefs.GetInt("Gilla.ModMenu.ShowSize", 0) == 1;
        Shader shader = Shader.Find("Universal Render Pipeline/Unlit");
        if (shader != null)
        {
            unlitMat = new Material(shader);
            unlitMat.name = "ModMenu";
        }
        BuildPages();
        if (pages.Count == 0) AddPage("MOVEMENT");
        BuildBoard();
        GameObject go = new GameObject("ModMenu Click");
        sound = go.AddComponent<AudioSource>();
        GillaAudioVolume.Route(sound, GillaAudioVolume.Kind.Sfx);
        sound.playOnAwake = false;
        sound.spatialBlend = 0f;
        if (click == null) click = BorrowClick();
        apeTip = BorrowFingertip();
        ShowPage();
        root.gameObject.SetActive(false);
        cursor.gameObject.SetActive(false);
        if (stand == null)
        {
            Debug.Log("[ModMenu] ready: hold Y (left controller) to open" + (Application.isEditor ? ", or M in the editor" : ""));
        }
    }

    // A press sound off one of the map's own buttons (a mode button's, else a door button's).
    private static AudioClip BorrowClick()
    {
        GillaModeButton mode = Object.FindAnyObjectByType<GillaModeButton>(FindObjectsInactive.Include);
        if (mode != null && mode.clickSounds != null)
        {
            for (int i = 0; i < mode.clickSounds.Length; i++)
                if (mode.clickSounds[i] != null) return mode.clickSounds[i];
        }
        GillaDoorButton door = Object.FindAnyObjectByType<GillaDoorButton>(FindObjectsInactive.Include);
        if (door != null && door.clickSounds != null)
        {
            for (int i = 0; i < door.clickSounds.Length; i++)
                if (door.clickSounds[i] != null) return door.clickSounds[i];
        }
        return null;
    }

    // The ape's right index fingertip, off a keyboard's (or the cosmetics terminal's) fingertip list.
    private static Transform BorrowFingertip()
    {
        PressKey key = Object.FindAnyObjectByType<PressKey>(FindObjectsInactive.Include);
        if (key != null && key.fingertips != null && key.fingertips.Length >= 2 && key.fingertips[1] != null)
            return key.fingertips[1];
        CosmeticTerminal shop = Object.FindAnyObjectByType<CosmeticTerminal>(FindObjectsInactive.Include);
        if (shop != null && shop.fingertips != null && shop.fingertips.Length >= 2 && shop.fingertips[1] != null)
            return shop.fingertips[1];
        return null;
    }

    private void OnDisable()
    {
        if (extra) Hide();
        else AllOff();
    }

    private void Hide()
    {
        if (root != null)
        {
            shown = false;
            root.gameObject.SetActive(false);
        }
        if (cursor != null) cursor.gameObject.SetActive(false);
    }

    private void OnDestroy()
    {
        Font.textureRebuilt -= PointLetters;
        MonsterPlayer.RigChanging -= RigChanging;
        MonsterPlayer.RigChanged -= RigChanged;
        if (extra) Hide();
        else AllOff();
        if (root != null) Destroy(root.gameObject);
        if (cursor != null) Destroy(cursor.gameObject);
        if (sound != null) Destroy(sound.gameObject);
        if (unlitMat != null) Destroy(unlitMat);
        if (espMat != null) Destroy(espMat);
        if (platformMat != null) Destroy(platformMat);
        Sprite[] made = new Sprite[] { rounded, circle, soft, square, backSprite, dotsSprite };
        for (int i = 0; i < made.Length; i++)
        {
            Sprite s = made[i];
            if (s == null) continue;
            Destroy(s.texture);
            Destroy(s);
        }
    }
}
