// ORIGINAL PROJECT ATTRIBUTION
// Project made by Tdiz (https://github.com/Tdiz-1). This notice must not be removed.
// Please preserve the original developer credits and attribution.
// This project contains substantial restoration, development,
// optimization, and implementation work by the credited developer.
// Future modifications and contributions should retain existing
// attribution and acknowledge the original work.

// Rebuilt from the decompiled build (GillaStash's method bodies, read back from the shipped game).
// A stash (the recycler's cousin, GillaSetup.Stash builds it): drop a thing of yours in its hopper and it's
// kept for you (GillaStashSave: every stash is the same stash, yours, kept between rooms); a backpack goes
// in with what's in it. Its screen (poked with your index fingertips) shows what you've kept, a tile
// for each kind of thing; pick one and hold the button and one comes out of the bay low on its front.
// Nothing's made from nothing: a networked thing only counts as kept once it's gone from the room
// (Owed, watched even after you've left the stash), and a thing taken out is out of the stash first
// (back in if it couldn't be made).
using System;
using System.Collections.Generic;
using System.Linq;
using Fusion;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.Rendering;
using UnityEngine.XR;
using InputDevice = UnityEngine.XR.InputDevice;

[ExecuteAlways]
public class GillaStash : MonoBehaviour
{
    private class Coming
    {
        public GillaItem item;
        public Vector3 from;
        public Vector3 to;
        public float t;
        public float seconds;
    }

    private class Going
    {
        public GillaItem item;
        public float t;
        public Vector3 from;
        public Vector3 size;
        public Vector3 spin;
        public Quaternion turn;
        public List<string> labels;
        public PlayerRef me;
        public int eats;
        public List<int> proofs;
    }

    private class Owed
    {
        public List<string> labels;
        public NetworkRunner runner;
        public GillaItem item;
        public GillaItemNet net;
        public NetworkId id;
        public PlayerRef me;
        public int eats;
        public List<int> proofs;
        public int goneTick = -1;
    }

    // Keeps the owed list watched after every stash has gone (a scene change, say).
    private class OwedWatcher : MonoBehaviour
    {
        private void Update()
        {
            Confirm();
            GillaStashSave.Tick();
        }
    }

    private class Tile
    {
        public GameObject root;
        public GameObject model;
        public string label;
        public float pop;
        public float k = 1f;
        public float kV;
        public Vector2 lean;
        public Vector2 leanV;
    }

    public Renderer screen;
    public Transform hopper;
    public Transform chute;
    public Transform tray;
    public Renderer body;
    public int lampSlot = -1;
    public Transform[] fingertips = new Transform[0];
    public TextAsset titleFont;
    public TextAsset textFont;
    public float wakeRange = 2.6f;
    public float ejectEvery = 0.9f;
    public AudioClip[] putInSounds;
    public AudioClip storedSound;
    public AudioClip ejectSound;
    public AudioClip denySound;
    public AudioClip clickSound;
    public AudioClip hoverSound;
    public AudioClip fillSound;
    public AudioClip bootSound;
    public AudioClip offSound;

    private const int W = 512;
    private const int H = 288;
    private const int PerPage = 6;

    private static readonly RectInt InfoRect = new RectInt(318, 30, 184, 104);
    private static readonly RectInt PageRect = new RectInt(318, 140, 184, 30);
    private static readonly RectInt ButtonRect = new RectInt(318, 176, 184, 100);
    private static readonly RectInt PrevRect = new RectInt(318, 140, 44, 30);
    private static readonly RectInt NextRect = new RectInt(458, 140, 44, 30);
    private static readonly int BaseMap = Shader.PropertyToID("_BaseMap");
    private static readonly int BaseColor = Shader.PropertyToID("_BaseColor");
    private static readonly Color32 Black = C(6, 6, 6);
    private static readonly Color32 Scan = C(13, 13, 13);
    private static readonly Color32 Line = GillaBoardLook.Solid;
    private static readonly Color32 Dim = C(96, 96, 96);
    private static readonly Color32 Dark = C(40, 40, 40);
    private static readonly Color32 Bright = C(255, 255, 255);
    private static readonly Color32 Warn = C(150, 150, 150);
    private static readonly Color32[] Plain = GillaBoardLook.Soft;
    private static readonly Color32[] Picked = GillaBoardLook.White;
    private static readonly Color32[] DimText = GillaBoardLook.Dim;
    private static readonly Color32[] Warning = GillaBoardLook.Dim;
    private static readonly Color32[] DarkText = new Color32[] { C(6, 6, 6), C(6, 6, 6) };
    private static readonly Color32[] BoltText = new Color32[] { C(240, 246, 252), C(160, 182, 205) };
    private static readonly Color32 CountTag = C(196, 210, 222);
    private static readonly Color32 CountTagPicked = C(236, 244, 250);

    private static readonly List<Owed> owed = new List<Owed>();
    private int shownOwed = -1;
    private static OwedWatcher watcher;

    public static readonly List<GillaStash> All = new List<GillaStash>();

    private readonly List<Going> going = new List<Going>();
    private readonly List<Coming> coming = new List<Coming>();
    private readonly HashSet<GillaItem> refused = new HashSet<GillaItem>();
    private readonly List<Tile> tiles = new List<Tile>();
    private Texture2D tex;
    private Color32[] px;
    private MaterialPropertyBlock block;
    private MaterialPropertyBlock lampBlock;
    private ScreenFont title;
    private ScreenFont text;
    private Transform tileRoot;
    private string selected;
    private int page;
    private int shownPage = -1;
    private int shownCount = -1;
    private float awake;
    private float holdFill;
    private float nextEject;
    private float pressFlash;
    private float bannerUntil;
    private float work;
    private float flash;
    private float clunkedAt = -9f;
    private float deniedAt = -9f;
    private bool wanted;
    private bool mouseDown;
    private bool dirty = true;
    private string banner;
    private string hovered = "";
    private string pressedThing = "";
    private bool bannerBad;
    private Vector3 overAt;
    private readonly bool[] down = new bool[2];
    private readonly string[] downOn = new string[] { "", "" };
    private Color lampColour = new Color(0.12f, 0.55f, 0.2f, 1f);

    private static readonly Dictionary<string, GameObject> prefabs = new Dictionary<string, GameObject>();
    private static float prefabsAt = -1f;

    private readonly Dictionary<GillaItem, float> letGoOver = new Dictionary<GillaItem, float>();
    private readonly List<GillaItem> letGoDone = new List<GillaItem>();
    private string ejecting;

    public static bool OfflineForTest;

    private static int OwedCount
    {
        get
        {
            int n = 0;
            for (int i = 0; i < owed.Count; i++)
            {
                n += owed[i].labels.Count;
            }
            return n;
        }
    }

    // Things put in that aren't kept yet (still waiting to be sure they've gone from the room).
    public static int Saving => OwedCount;

    private int Pages => Mathf.Max(1, (Kinds().Count + PerPage - 1) / PerPage);

    private Vector2 Size
    {
        get
        {
            if (screen != null)
            {
                Vector3 s = screen.transform.lossyScale;
                return new Vector2(s.x, s.y);
            }
            return Vector2.one;
        }
    }

    public string Selected => selected;

    public string Banner => Time.time - bannerUntil < 0f ? banner : null;

    public bool IsOn => awake >= 1f;

    public int Page => page;

    public int TileCount => tiles.Count;

    public Vector3 ButtonAt
    {
        get
        {
            if (tileRoot != null)
            {
                // RECOVERY: unsure — the build's centre sum is cut short in the decompile; the button's middle is used.
                Vector2 p = new Vector2(ButtonRect.x + ButtonRect.width * 0.5f, ButtonRect.y + ButtonRect.height * 0.5f);
                return tileRoot.TransformPoint(ToLocal(p));
            }
            return transform.position;
        }
    }

    public int GoingIn => going.Count;

    public int ComingOut => coming.Count;

    public Vector3 OutOfItsFront => Ahead();

    private static Color32 C(byte r, byte g, byte b)
    {
        return new Color32(r, g, b, 255);
    }

    // ---------------------------------------------------------------- owed (networked things going in)

    private static void Owe(Owed o)
    {
        owed.Add(o);
        if (watcher == null)
        {
            GameObject go = new GameObject("GillaStashOwed");
            go.hideFlags = HideFlags.HideInHierarchy;
            DontDestroyOnLoad(go);
            watcher = go.AddComponent<OwedWatcher>();
        }
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ForgetOwed()
    {
        owed.Clear();
        watcher = null;
    }

    private static void Confirm()
    {
        for (int i = owed.Count - 1; i >= 0; i--)
        {
            Owed o = owed[i];
            if (o.runner == null || !o.runner.IsRunning)
            {
                Debug.LogWarning("[GillaStash] " + string.Join(", ", o.labels) + " not put on: its room went before it was sure they'd gone from it");
                owed.RemoveAt(i);
                continue;
            }
            if (o.net != null && o.net.Live && !o.net.StashedFor(o.me, o.eats))
            {
                Debug.LogWarning("[GillaStash] " + string.Join(", ", o.labels) + " not put on: another player took it over before it was out of the room");
                if (o.item != null)
                {
                    o.item.Unstashed();
                }
                owed.RemoveAt(i);
                continue;
            }
            int tick = o.runner.LatestServerTick.Raw;
            if (o.goneTick < 0)
            {
                o.goneTick = tick;
                continue;
            }
            if (RoomWord.CameBack(o.runner))
            {
                o.goneTick = tick;
                continue;
            }
            if ((tick - o.goneTick) * o.runner.DeltaTime < RoomWord.Sure(o.runner))
            {
                continue;
            }
            owed.RemoveAt(i);
            if (o.runner.TryFindObject(o.id, out NetworkObject obj) && obj != null)
            {
                Debug.LogWarning("[GillaStash] " + string.Join(", ", o.labels) + " not put on: it's still in the room");
                continue;
            }
            foreach (string label in o.labels)
            {
                GillaStashSave.Add(label);
            }
            if (o.proofs != null)
            {
                foreach (int proof in o.proofs)
                {
                    GillaCloud.SeekWaveMargin(proof);
                }
            }
        }
    }

    // ---------------------------------------------------------------- what can be made

    public static GameObject PrefabOf(string label)
    {
        if (string.IsNullOrEmpty(label))
        {
            return null;
        }
        if (prefabs.Count == 0 || (!prefabs.ContainsKey(label) && Time.unscaledTime - prefabsAt > 5f))
        {
            Learn();
        }
        return prefabs.TryGetValue(label, out GameObject p) ? p : null;
    }

    private static void Learn()
    {
        prefabsAt = Time.unscaledTime;
        GillaItemDirector director = GillaItemDirector.Instance;
        if (director != null)
        {
            if (director.kinds != null)
            {
                for (int i = 0; i < director.kinds.Length; i++)
                {
                    if (director.kinds[i] != null)
                    {
                        Add(director.kinds[i].prefab);
                    }
                }
            }
            if (director.spots != null)
            {
                for (int i = 0; i < director.spots.Length; i++)
                {
                    if (director.spots[i] != null && director.spots[i].kind != null)
                    {
                        Add(director.spots[i].kind.prefab);
                    }
                }
            }
        }
        GillaSpawnables made = GillaSpawnables.Get();
        if (made != null)
        {
            Add(made.egg);
            Add(made.bearTrap);
            Add(made.dynamite);
            Add(made.woodPickaxe);
            Add(made.metalPickaxe);
            Add(made.backpack);
            Add(made.obsidianPickaxe);
            Add(made.emberPickaxe);
            Add(made.tacticalBackpack);
            Add(made.tablet);
        }

        static void Add(GameObject p)
        {
            if (p == null || !p.TryGetComponent(out GillaItem item) || item.keeps || string.IsNullOrEmpty(item.label))
            {
                return;
            }
            if (!prefabs.ContainsKey(item.label))
            {
                prefabs[item.label] = p;
            }
        }
    }

    public static bool Takes(GillaItem item)
    {
        if (item == null || item.keeps || item.Floats || item.StaffOnly || item.Gone)
        {
            return false;
        }
        if (PrefabOf(item.label) == null)
        {
            return false;
        }
        if (item.TryGetComponent(out GillaDynamite d) && (d.IsLit || d.IsBlown))
        {
            return false;
        }
        if (item.TryGetComponent(out GillaBearTrap trap) && trap.Spent)
        {
            return false;
        }
        return true;
    }

    private static bool OnNetwork(GillaItem item)
    {
        if (OfflineForTest)
        {
            return false;
        }
        return item.Net != null && item.Net.Live;
    }

    // What's in a backpack going in (not the backpack itself).
    private static List<string> Contents(GillaItem item)
    {
        List<string> list = new List<string>();
        if (item != null && item.TryGetComponent(out GillaBackpack pack) && pack != null)
        {
            for (int i = 0; i < pack.Count; i++)
            {
                string label = pack.LabelAt(i);
                if (!string.IsNullOrEmpty(label) && PrefabOf(label) != null)
                {
                    list.Add(label);
                }
            }
        }
        return list;
    }

    private static string WhyNotInside(GillaBackpack pack)
    {
        if (pack.LitInside)
        {
            return "LIT DYNAMITE IN IT";
        }
        return null;
    }

    private static List<int> ProofsOf(GillaItem item, GillaBackpack pack)
    {
        List<int> proofs = null;
        if (item.Net != null && item.Net.Live && item != null && GillaBoltShop.NumberedKindOf(item.label) != null && OwnProof(item))
        {
            proofs = new List<int> { item.Net.ProofNumberNow };
        }
        if (pack != null && pack.Count >= 1)
        {
            string me = GillaCloud.CornerArm;
            proofs ??= new List<int>();
            pack.NumbersOf(me, proofs);
        }
        return proofs;
    }

    private void Refuse(GillaItem item, string why)
    {
        refused.Add(item);
        banner = why;
        bannerBad = true;
        dirty = true;
        bannerUntil = Time.time + 2.5f;
        if (Time.time - deniedAt >= 0.5f)
        {
            deniedAt = Time.time;
            Play(denySound, 0.7f);
        }
    }

    // ---------------------------------------------------------------- life

    private void OnEnable()
    {
        if (!All.Contains(this))
        {
            All.Add(this);
        }
        title = titleFont != null ? new ScreenFont(titleFont.text) : null;
        text = textFont != null ? new ScreenFont(textFont.text) : null;
        if (screen == null)
        {
            return;
        }
        tex = new Texture2D(W, H, TextureFormat.RGBA32, true);
        tex.filterMode = FilterMode.Point;
        tex.wrapMode = TextureWrapMode.Clamp;
        tex.name = "GillaStash";
        tex.hideFlags = Application.isPlaying ? HideFlags.None : HideFlags.DontSave;
        px = new Color32[W * H];
        awake = 0f;
        Draw();
        if (!Application.isPlaying)
        {
            return;
        }
        GillaStashSave.Changed += OnChanged;
    }

    private void OnDisable()
    {
        All.Remove(this);
        GillaStashSave.Changed -= OnChanged;
        foreach (Coming c in coming)
        {
            LetGo(c, false);
        }
        coming.Clear();
    }

    private void OnChanged()
    {
        dirty = true;
    }

    private void Start()
    {
        if (!Application.isPlaying || screen == null)
        {
            return;
        }
        if (fingertips == null || fingertips.Length == 0)
        {
            PressKey[] keys = FindObjectsByType<PressKey>(FindObjectsSortMode.InstanceID);
            foreach (PressKey k in keys)
            {
                if (k.fingertips != null && k.fingertips.Length != 0)
                {
                    fingertips = k.fingertips;
                    break;
                }
            }
        }
        if (body != null && lampSlot >= 0 && lampSlot < body.sharedMaterials.Length && body.sharedMaterials[lampSlot] != null)
        {
            lampColour = body.sharedMaterials[lampSlot].GetColor(BaseColor);
        }
        tileRoot = new GameObject("StashTiles").transform;
        tileRoot.SetParent(transform, false);
        tileRoot.SetPositionAndRotation(screen.transform.position, screen.transform.rotation);
        Vector3 s = transform.lossyScale;
        tileRoot.localScale = new Vector3(1f / Mathf.Max(Mathf.Abs(s.x), 1e-4f), 1f / Mathf.Max(Mathf.Abs(s.y), 1e-4f), 1f / Mathf.Max(Mathf.Abs(s.z), 1e-4f));
        Draw();
    }

    private void Update()
    {
        if (!Application.isPlaying || px == null)
        {
            return;
        }
        float dt = Time.deltaTime;
        GillaStashSave.Tick();
        Wake(dt);
        Take();
        GoDown(dt);
        PushOut(dt);
        if (awake >= 1f)
        {
            Touch(dt);
        }
        if (pressFlash > 0f)
        {
            pressFlash -= dt;
            dirty = true;
        }
        if (banner != null && Time.time >= bannerUntil)
        {
            banner = null;
            dirty = true;
        }
        if (GillaStashSave.Count != shownCount)
        {
            shownCount = GillaStashSave.Count;
            Fix();
            dirty = true;
        }
        if (OwedCount != shownOwed)
        {
            shownOwed = OwedCount;
            dirty = true;
        }
        ShowTiles(dt);
        Lamps(dt);
        if (dirty)
        {
            Draw();
        }
    }

    // On when someone's in front of it, close.
    private void Wake(float dt)
    {
        Transform head = Camera.main != null ? Camera.main.transform : null;
        bool want = false;
        if (head != null && screen != null)
        {
            Vector3 d = head.position - screen.transform.position;
            float front = -Vector3.Dot(d, screen.transform.forward);
            if (front > 0.1f)
            {
                float dist = d.magnitude;
                want = dist < wakeRange || (wanted && dist < wakeRange + 1f) || going.Count > 0;
            }
            else
            {
                want = going.Count > 0;
            }
        }
        if (wanted != want)
        {
            wanted = want;
            Play(want ? bootSound : offSound, 0.5f);
            if (want)
            {
                for (int i = 0; i < tiles.Count; i++)
                {
                    tiles[i].pop = i * -0.12f;
                }
            }
            else
            {
                holdFill = 0f;
            }
        }
        float was = awake;
        awake = Mathf.MoveTowards(awake, wanted ? 1f : 0f, dt / (wanted ? 0.7f : 0.25f));
        if (awake != was)
        {
            dirty = true;
        }
    }

    // ---------------------------------------------------------------- going in

    private void Take()
    {
        if (hopper == null)
        {
            return;
        }
        if (refused.Count > 0)
        {
            refused.RemoveWhere(i => i == null || i.Hand >= 0 || (!InHopper(i) && !OverMouth(i.transform.position)));
        }
        ForgetLetGo();
        foreach (GillaItem i in GillaItem.All)
        {
            if (i == null || i.Swallowed || i.Gone || i.Hand >= 0 || i.Worn || !i.Mine || !i.HeldLastByMe || refused.Contains(i))
            {
                continue;
            }
            if (!letGoOver.ContainsKey(i) && !InHopper(i))
            {
                continue;
            }
            if (!Takes(i))
            {
                Refuse(i, "CAN'T STASH THAT");
                continue;
            }
            if (!OnNetwork(i))
            {
                refused.Add(i);
                Say("ONLY IN A ROOM", true);
                if (Time.time - deniedAt >= 0.5f)
                {
                    deniedAt = Time.time;
                    Play(denySound, 0.7f);
                }
                continue;
            }
            if (i.TryGetComponent(out GillaBackpack pack) && pack != null)
            {
                if (pack.Settling)
                {
                    continue;
                }
                string why = WhyNotInside(pack);
                if (why != null)
                {
                    Refuse(i, why);
                    continue;
                }
            }
            List<string> contents = Contents(i);
            if (!GillaStashSave.Fits(contents.Count + OwedCount + 1))
            {
                refused.Add(i);
                Say(contents.Count > 0 ? "STASH FULL" : "YOUR STASH IS FULL", true);
                if (Time.time - deniedAt >= 0.5f)
                {
                    deniedAt = Time.time;
                    Play(denySound, 0.7f);
                }
                continue;
            }
            List<string> labels = new List<string>(contents);
            labels.Add(i.label);
            List<int> proofs = ProofsOf(i, pack);
            letGoOver.Remove(i);
            i.Swallow(-1);
            GillaItemNet net = i.Net;
            bool live = net != null && net.Live;
            Going g = new Going
            {
                item = i,
                from = i.transform.position,
                turn = i.transform.rotation,
                size = i.transform.localScale,
                spin = UnityEngine.Random.onUnitSphere * UnityEngine.Random.Range(90f, 200f),
                labels = labels,
                me = live ? net.Runner.LocalPlayer : PlayerRef.None,
                eats = live ? net.Swallows : 0,
                proofs = proofs
            };
            going.Add(g);
            selected = i.label;
            page = Mathf.Max(0, Kinds().IndexOf(i.label)) / PerPage;
            Say(contents.Count > 0 ? i.label + " AND " + contents.Count + " IN IT STASHED" : i.label + " STASHED", false);
            if (Time.time - clunkedAt >= 0.25f)
            {
                clunkedAt = Time.time;
                if (putInSounds != null && putInSounds.Length != 0)
                {
                    Sfx.Play(putInSounds, hopper.position, 0.7f, 0.9f, 1.1f);
                }
                Play(storedSound, 0.55f);
            }
            flash = 1f;
            dirty = true;
        }
    }

    private bool InHopper(GillaItem item)
    {
        if (hopper == null || item == null)
        {
            return false;
        }
        Vector3 p = item.transform.position;
        if ((p - hopper.position).sqrMagnitude > 2.25f)
        {
            return false;
        }
        if (InSpace(p))
        {
            return true;
        }
        bool any = false;
        Bounds b = default;
        if (item.Colliders != null)
        {
            foreach (Collider c in item.Colliders)
            {
                if (c == null || !c.enabled)
                {
                    continue;
                }
                if (!any)
                {
                    b = c.bounds;
                    any = true;
                }
                else
                {
                    b.Encapsulate(c.bounds);
                }
            }
        }
        if (!any)
        {
            return false;
        }
        if (InSpace(b.center))
        {
            return true;
        }
        return TouchesMouth(item);
    }

    // A thing let go of over a stash's mouth (from a hand, slowly): it's taken even if it bounces off the rim.
    public static bool LetGoOver(GillaItem item, Vector3 hand, Vector3 velocity)
    {
        if (item == null || item.Bound || item.Floats)
        {
            return false;
        }
        if (velocity.sqrMagnitude > 9f)
        {
            return false;
        }
        foreach (GillaStash s in All)
        {
            if (s != null && s.OverMouth(hand))
            {
                s.refused.Remove(item);
                s.letGoOver[item] = Time.time;
                return true;
            }
        }
        return false;
    }

    private void ForgetLetGo()
    {
        if (letGoOver.Count == 0)
        {
            return;
        }
        letGoDone.Clear();
        foreach (KeyValuePair<GillaItem, float> kv in letGoOver)
        {
            GillaItem i = kv.Key;
            if (i == null || i.Hand >= 0 || i.Swallowed || i.Gone || refused.Contains(i) || Time.time - kv.Value > 4f)
            {
                letGoDone.Add(i);
            }
        }
        foreach (GillaItem i in letGoDone)
        {
            letGoOver.Remove(i);
        }
    }

    private bool OverMouth(Vector3 p)
    {
        if (hopper == null)
        {
            return false;
        }
        Vector3 l = hopper.InverseTransformPoint(p);
        Vector3 s = hopper.lossyScale;
        float sx = Mathf.Max(Mathf.Abs(s.x), 1e-4f);
        float sy = Mathf.Max(Mathf.Abs(s.y), 1e-4f);
        float sz = Mathf.Max(Mathf.Abs(s.z), 1e-4f);
        return Mathf.Abs(l.x) <= 0.03f / sx + 0.5f && Mathf.Abs(l.z) <= 0.03f / sz + 0.5f
            && l.y <= 0.45f / sy + 0.5f && l.y >= -0.12f / sy - 0.5f;
    }

    private bool TouchesMouth(GillaItem item)
    {
        if (item.Colliders == null)
        {
            return false;
        }
        Vector3 mouth = hopper.TransformPoint(0f, 0.5f, 0f);
        foreach (Collider c in item.Colliders)
        {
            if (c == null || !c.enabled)
            {
                continue;
            }
            if (c is MeshCollider mc && !mc.convex)
            {
                continue;
            }
            Vector3 q = c.ClosestPoint(mouth);
            if (InSpace(q) && hopper.InverseTransformPoint(q).y >= 0f)
            {
                return true;
            }
        }
        return false;
    }

    private bool InSpace(Vector3 p)
    {
        Vector3 l = hopper.InverseTransformPoint(p);
        float sy = Mathf.Max(Mathf.Abs(hopper.lossyScale.y), 1e-4f);
        return Mathf.Abs(l.x) <= 0.5f && Mathf.Abs(l.z) <= 0.5f && l.y <= 0.5f + 0.2f / sy && l.y >= -0.5f - 0.12f / sy;
    }

    private void GoDown(float dt)
    {
        for (int i = going.Count - 1; i >= 0; i--)
        {
            Going g = going[i];
            if (g.item == null)
            {
                going.RemoveAt(i);
                continue;
            }
            GillaItemNet net = g.item.Net;
            if (!OfflineForTest && net != null && net.Live && !net.StashedFor(g.me, g.eats))
            {
                g.item.Unstashed();
                going.RemoveAt(i);
                continue;
            }
            g.t += dt * 2f;
            float k = Mathf.Clamp01(g.t);
            Vector3 to = chute != null ? chute.position : hopper.position + Vector3.down * 0.3f;
            float e = Mathf.SmoothStep(0f, 1f, k);
            Transform t = g.item.transform;
            t.position = Vector3.Lerp(g.from, to, e);
            t.rotation = Quaternion.Euler(g.spin * g.t) * g.turn;
            t.localScale = g.size * (1f - 0.8f * Mathf.Min(1f, e * e));
            if (g.t < 1f)
            {
                continue;
            }
            going.RemoveAt(i);
            if (OfflineForTest || (net != null && net.Live))
            {
                g.item.Recycle();
                if (OfflineForTest || net == null)
                {
                    foreach (string label in g.labels)
                    {
                        GillaStashSave.Add(label);
                    }
                }
                else
                {
                    Owe(new Owed
                    {
                        labels = g.labels,
                        runner = net.Runner,
                        item = g.item,
                        net = net,
                        id = net.Object.Id,
                        me = g.me,
                        eats = g.eats,
                        proofs = g.proofs
                    });
                }
            }
        }
        work = Mathf.MoveTowards(work, going.Count > 0 ? 1f : 0f, (going.Count > 0 ? 4f : 1.5f) * dt);
    }

    // ---------------------------------------------------------------- coming out

    public bool Eject()
    {
        if (Time.time < nextEject || string.IsNullOrEmpty(selected) || ejecting != null)
        {
            return false;
        }
        nextEject = Time.time + ejectEvery;
        string label = selected;
        if (GillaStashSave.CountOf(label) <= 0)
        {
            Fix();
            return false;
        }
        if (TrayFull())
        {
            banner = "PICK UP WHAT CAME OUT FIRST";
            bannerBad = true;
            dirty = true;
            bannerUntil = Time.time + 2.5f;
            Play(denySound, 0.7f);
            return false;
        }
        if (!CanMake(label, out string why))
        {
            Say(why, true);
            Play(denySound, 0.7f);
            return false;
        }
        string notReady = GillaStashSave.NotReady;
        if (notReady != null)
        {
            Say(notReady, true);
            Play(denySound, 0.7f);
            return false;
        }
        ejecting = label;
        Say("EJECTING " + label + "...", false);
        if (!OfflineForTest)
        {
            string kind = GillaBoltShop.NumberedKindOf(label);
            // RECOVERY: unsure — the build tests an unnamed GillaCloud getter here; taken as BeatStyle (signed in).
            // OWNER: no sign-in (kept off on purpose) — not signed in just takes the local stash path below.
            if (kind != null && GillaCloud.BeatStyle)
            {
                if (GillaCloud.SlideCurve(kind, (refusedWhy, number) => Numbered(label, refusedWhy, number)))
                {
                    return true;
                }
                ejecting = null;
                Say("CAN'T REACH YOUR ACCOUNT", true);
                Play(denySound, 0.7f);
                return false;
            }
        }
        if (GillaStashSave.TakeConfirmed(label, ok => Ejected(label, ok, 0)))
        {
            return true;
        }
        ejecting = null;
        Fix();
        return false;
    }

    private static bool OwnProof(GillaItem item)
    {
        return item != null && item.Net != null && item.Net.ProofNumberNow >= 1
            && string.Equals(item.Net.ProofBuyerNow, GillaCloud.CornerArm, StringComparison.Ordinal);
    }

    // The server's answer to taking a bought thing out of the stash.
    private void Numbered(string label, string refused, int number)
    {
        if (this == null)
        {
            if (string.IsNullOrEmpty(refused) && number >= 1)
            {
                GillaCloud.SeekWaveMargin(number);
            }
            return;
        }
        if (string.IsNullOrEmpty(refused))
        {
            if (GillaStashSave.TakeConfirmed(label, ok => Ejected(label, ok, number)))
            {
                return;
            }
            GillaCloud.SeekWaveMargin(number);
            ejecting = null;
            Fix();
            return;
        }
        ejecting = null;
        if (refused == "none-stashed")
        {
            GillaStashSave.Take(label);
            banner = "THAT " + label + " CAN'T COME OUT";
        }
        else
        {
            banner = "CAN'T REACH YOUR ACCOUNT";
        }
        bannerBad = true;
        bannerUntil = Time.time + 2.5f;
        dirty = true;
        Play(denySound, 0.7f);
        Fix();
    }

    private void Ejected(string label, bool ok, int number)
    {
        ejecting = null;
        if (this == null)
        {
            if (ok)
            {
                GillaStashSave.Add(label);
            }
            if (number >= 1)
            {
                GillaCloud.SeekWaveMargin(number);
            }
            return;
        }
        if (!ok)
        {
            if (number >= 1)
            {
                GillaCloud.SeekWaveMargin(number);
            }
            banner = "CAN'T REACH YOUR ACCOUNT";
            bannerBad = true;
            bannerUntil = Time.time + 2.5f;
            dirty = true;
            Play(denySound, 0.7f);
            Fix();
            return;
        }
        if (Spawn(label, number, out string why))
        {
            banner = label + " EJECTED";
            bannerBad = false;
            bannerUntil = Time.time + 2.5f;
            dirty = true;
            Play(ejectSound, 0.8f);
            Tile tile = tiles.FirstOrDefault(x => x.label == label);
            if (tile != null)
            {
                tile.kV += 12f;
            }
            flash = 1f;
            Fix();
            return;
        }
        GillaStashSave.Add(label);
        if (number >= 1)
        {
            GillaCloud.SeekWaveMargin(number);
        }
        banner = why;
        bannerBad = true;
        bannerUntil = Time.time + 2.5f;
        dirty = true;
        Play(denySound, 0.7f);
        Fix();
    }

    private bool CanMake(string label, out string why)
    {
        why = null;
        if (PrefabOf(label) == null)
        {
            why = "CAN'T MAKE THAT HERE";
            return false;
        }
        NetworkBootstrap boot = NetworkBootstrap.Instance;
        NetworkRunner runner = boot != null ? boot.Runner : null;
        if (runner != null && runner.IsRunning && !OfflineForTest)
        {
            // RECOVERY: unsure — the build reads a private NetworkBootstrap flag (PadPalm); taken as Joining.
            if (boot.Joining)
            {
                why = "STILL JOINING - TRY AGAIN";
            }
            else if (GillaItem.NoItemsForYou)
            {
                why = "NO ITEMS IN " + LobbyText(boot.Kind);
            }
            else if (RoomWord.CutOff(runner))
            {
                why = "CONNECTION LOST - TRY AGAIN";
            }
        }
        else if (!OfflineForTest)
        {
            why = "ONLY IN A ROOM";
        }
        return why == null;
    }

    // Three or more of yours lying in the bay already.
    private bool TrayFull()
    {
        if (tray == null)
        {
            return false;
        }
        float s = Mathf.Abs(transform.lossyScale.x);
        Vector3 fwd = Ahead();
        Vector3 side = Vector3.Cross(Vector3.up, fwd);
        int n = coming.Count;
        foreach (GillaItem i in GillaItem.All)
        {
            if (i == null || i.Gone || i.Swallowed || i.Hand >= 0)
            {
                continue;
            }
            if (coming.Exists(c => c.item == i))
            {
                continue;
            }
            Vector3 d = i.transform.position - tray.position;
            // RECOVERY: unsure — the height test reads oddly in the decompile; taken as within a metre of the bay.
            if (Mathf.Abs(d.y) >= 1f)
            {
                continue;
            }
            float along = Vector3.Dot(fwd, d);
            if (along <= 0f || along >= 1.6f * s)
            {
                continue;
            }
            if (Mathf.Abs(Vector3.Dot(side, d)) >= 0.75f * s)
            {
                continue;
            }
            n++;
        }
        return n > 2;
    }

    // Out of the bay: away from the tray's back, flat.
    private Vector3 Ahead()
    {
        Vector3 f = tray != null ? -tray.forward : transform.forward;
        f = Vector3.ProjectOnPlane(f, Vector3.up);
        if (f.sqrMagnitude > 1e-6f)
        {
            return f.normalized;
        }
        return transform.forward;
    }

    private bool Spawn(string label, int number, out string why)
    {
        why = null;
        GameObject prefab = PrefabOf(label);
        if (prefab == null)
        {
            why = "CAN'T MAKE THAT HERE";
            return false;
        }
        Vector3 at = tray != null ? tray.position : transform.position + Vector3.up;
        Vector3 fwd = Ahead();
        Quaternion turn = Quaternion.LookRotation(Vector3.Cross(Vector3.up, fwd), Vector3.up);
        if (label.EndsWith("BACKPACK"))
        {
            turn = Quaternion.LookRotation(fwd, Vector3.up);
        }
        NetworkBootstrap boot = NetworkBootstrap.Instance;
        NetworkRunner runner = boot != null ? boot.Runner : null;
        GameObject made;
        if (runner != null && runner.IsRunning && !OfflineForTest)
        {
            if (boot.Joining)
            {
                why = "STILL JOINING - TRY AGAIN";
                return false;
            }
            if (!prefab.TryGetComponent(out NetworkObject no))
            {
                why = "THAT DIDN'T WORK";
                return false;
            }
            NetworkRunner.OnBeforeSpawned before = null;
            if (number >= 1)
            {
                before = (r, o) =>
                {
                    if (o.TryGetComponent(out GillaItemNet n))
                    {
                        n.SetProof(number, GillaCloud.CornerArm);
                    }
                };
            }
            NetworkObject spawned = runner.Spawn(no, at, turn, null, GillaItemNet.MadeOre(-1, before), NetworkSpawnFlags.SharedModeStateAuthLocalPlayer);
            if (spawned == null)
            {
                why = "THAT DIDN'T WORK";
                return false;
            }
            made = spawned.gameObject;
        }
        else if (OfflineForTest)
        {
            made = Instantiate(prefab, at, turn);
            made.name = prefab.name;
        }
        else
        {
            why = "ONLY IN A ROOM";
            return false;
        }
        if (made != null && made.TryGetComponent(out GillaItem item))
        {
            Push(item);
        }
        return true;
    }

    // Sits a made thing in the bay (turned side on if it's too wide) and starts it sliding out.
    private void Push(GillaItem item)
    {
        if (item == null || item.Body == null || tray == null)
        {
            return;
        }
        float s = Mathf.Abs(transform.lossyScale.x);
        Vector3 fwd = Ahead();
        Vector3 side = Vector3.Cross(Vector3.up, fwd);
        Vector3 at = tray.position;
        Physics.SyncTransforms();
        Bounds b = WholeOf(item);
        float across = Reach(b, side);
        if (across * 2f > 0.46f * s && Reach(b, fwd) < across)
        {
            item.transform.rotation = Quaternion.AngleAxis(90f, Vector3.up) * item.transform.rotation;
            Physics.SyncTransforms();
            b = WholeOf(item);
        }
        // RECOVERY: unsure — the placement sums are partly lost in the decompile; this keeps the build's
        // numbers (bay from 0.06 behind the tray to 0.2 ahead, a 0.01 margin, centred if it doesn't fit).
        float depth = Reach(b, fwd);
        float back = Vector3.Dot(at, fwd) - 0.06f * s;
        float front = Vector3.Dot(at, fwd) + 0.2f * s;
        float want = depth * 2f + 0.01f * s > front - back ? (front + back) * 0.5f : back + 0.01f * s + depth;
        Vector3 move = fwd * (want - Vector3.Dot(b.center, fwd))
            + side * (Vector3.Dot(at, side) - Vector3.Dot(b.center, side))
            + Vector3.up * (at.y - b.min.y);
        item.transform.position += move;
        float lead = Vector3.Dot(b.center + move - at, fwd) + depth;
        float dist = Mathf.Max(0.05f * s, 0.26f * s - lead);
        item.Pinned = true;
        item.Body.isKinematic = true;
        item.Body.interpolation = RigidbodyInterpolation.None;
        Vector3 from = item.transform.position;
        coming.Add(new Coming
        {
            item = item,
            from = from,
            to = from + fwd * dist,
            seconds = dist / 1.2f
        });
    }

    private static Bounds WholeOf(GillaItem item)
    {
        Bounds whole = new Bounds(item.transform.position, Vector3.zero);
        bool any = false;
        if (item.Colliders != null)
        {
            foreach (Collider c in item.Colliders)
            {
                if (c != null && c.enabled)
                {
                    Add(c.bounds);
                }
            }
        }
        foreach (Renderer r in item.GetComponentsInChildren<Renderer>())
        {
            if (r != null && r.enabled && !(r is ParticleSystemRenderer))
            {
                Add(r.bounds);
            }
        }
        return whole;

        void Add(Bounds x)
        {
            if (!any)
            {
                whole = x;
                any = true;
            }
            else
            {
                whole.Encapsulate(x);
            }
        }
    }

    private static float Reach(Bounds b, Vector3 dir)
    {
        return Mathf.Abs(dir.x) * b.extents.x + Mathf.Abs(dir.y) * b.extents.y + Mathf.Abs(dir.z) * b.extents.z;
    }

    private void PushOut(float dt)
    {
        for (int i = coming.Count - 1; i >= 0; i--)
        {
            Coming c = coming[i];
            GillaItem it = c.item;
            if (it == null)
            {
                coming.RemoveAt(i);
                continue;
            }
            if (it.Gone || it.Swallowed || it.Hand >= 0 || !it.Mine)
            {
                LetGo(c, false);
                coming.RemoveAt(i);
                continue;
            }
            c.t += dt / Mathf.Max(c.seconds, 0.02f);
            it.transform.position = c.from + (c.to - c.from) * Mathf.Clamp01(c.t);
            if (c.t < 1f)
            {
                continue;
            }
            LetGo(c, true);
            coming.RemoveAt(i);
        }
    }

    private void LetGo(Coming c, bool pop)
    {
        GillaItem it = c.item;
        if (it == null)
        {
            return;
        }
        it.Pinned = false;
        if (it.Hand >= 0 || it.Gone || it.Swallowed || !it.Mine)
        {
            return;
        }
        Vector3 flat = new Vector3(c.to.x - c.from.x, 0f, c.to.z - c.from.z).normalized;
        Vector3 velocity;
        Vector3 spin;
        if (pop)
        {
            Vector3 side = Vector3.Cross(Vector3.up, flat);
            velocity = flat + Vector3.up * 0.8f + side * UnityEngine.Random.Range(-0.12f, 0.12f);
            spin = UnityEngine.Random.insideUnitSphere * 2f;
        }
        else
        {
            velocity = Vector3.zero;
            spin = Vector3.zero;
        }
        it.Release(velocity, spin);
    }

    // ---------------------------------------------------------------- tiles

    private static List<string> Kinds()
    {
        return GillaStashSave.Items.Select(x => x.label).ToList();
    }

    private void Fix()
    {
        List<string> kinds = Kinds();
        if (selected != null && !kinds.Contains(selected))
        {
            selected = null;
        }
        page = Mathf.Clamp(page, 0, Pages - 1);
        if (selected == null && kinds.Count > 0)
        {
            // RECOVERY: unsure — the build picks the page's first kind; past the end it falls back to the last.
            selected = kinds[Mathf.Min(page * PerPage, kinds.Count - 1)];
        }
        MakeTiles();
        dirty = true;
    }

    private void MakeTiles()
    {
        if (tileRoot == null)
        {
            return;
        }
        List<string> want = Kinds().Skip(page * PerPage).Take(PerPage).ToList();
        if (shownPage == page && tiles.Count == want.Count && tiles.Select(t => t.label).SequenceEqual(want))
        {
            return;
        }
        shownPage = page;
        foreach (Tile t in tiles)
        {
            if (t.root != null)
            {
                Destroy(t.root);
            }
        }
        tiles.Clear();
        for (int i = 0; i < want.Count; i++)
        {
            tiles.Add(MakeTile(i, want[i]));
        }
    }

    private Tile MakeTile(int i, string label)
    {
        Tile t = new Tile();
        t.root = new GameObject("Tile" + i);
        t.label = label;
        t.pop = awake < 1f ? i * -0.12f : 1f;
        t.root.transform.SetParent(tileRoot, false);
        t.root.transform.localPosition = ModelAt(i);
        GameObject prefab = PrefabOf(label);
        if (prefab != null)
        {
            GameObject look = Looks(prefab);
            if (look != null)
            {
                Renderer[] rs = look.GetComponentsInChildren<Renderer>();
                float scale = 1f;
                Vector3 offset = Vector3.zero;
                if (rs.Length != 0 && rs[0] != null)
                {
                    Bounds b = rs[0].bounds;
                    for (int r = 1; r < rs.Length; r++)
                    {
                        if (rs[r] != null)
                        {
                            b.Encapsulate(rs[r].bounds);
                        }
                    }
                    Vector3 size = b.size;
                    float most = new float[] { size.x, size.y, size.z, 0.01f }.Max();
                    scale = 0.08f / most;
                    offset = look.transform.position - b.center;
                }
                GameObject spinner = new GameObject("Spin");
                spinner.transform.SetParent(t.root.transform, false);
                GameObject model = new GameObject("Model");
                model.transform.SetParent(spinner.transform, false);
                look.transform.SetParent(model.transform, false);
                look.transform.localRotation = Quaternion.identity;
                look.transform.localScale = Vector3.one * scale;
                look.transform.localPosition = offset * scale;
                if (label.EndsWith("PICKAXE"))
                {
                    model.transform.localRotation = Quaternion.Euler(0f, 0f, -35f);
                }
                t.model = spinner;
            }
        }
        t.root.SetActive(awake >= 1f);
        return t;
    }

    // A copy of how a thing looks (its meshes only: nothing that does anything).
    private static GameObject Looks(GameObject prefab)
    {
        if (prefab == null)
        {
            return null;
        }
        GameObject root = new GameObject(prefab.name + " (looks)");
        Transform top = prefab.transform;
        foreach (MeshFilter f in prefab.GetComponentsInChildren<MeshFilter>(true))
        {
            MeshRenderer r = f.GetComponent<MeshRenderer>();
            if (r == null || f.sharedMesh == null || !r.enabled || !r.gameObject.activeSelf || r.gameObject.name == "Wet")
            {
                continue;
            }
            Copy(f.transform, f.sharedMesh, r.sharedMaterials);
        }
        foreach (SkinnedMeshRenderer s in prefab.GetComponentsInChildren<SkinnedMeshRenderer>(true))
        {
            if (s.sharedMesh != null && s.enabled)
            {
                Copy(s.transform, s.sharedMesh, s.sharedMaterials);
            }
        }
        return root;

        void Copy(Transform from, Mesh mesh, Material[] mats)
        {
            GameObject go = new GameObject(from.name);
            go.transform.SetParent(root.transform, false);
            go.transform.localPosition = top.InverseTransformPoint(from.position);
            go.transform.localRotation = Quaternion.Inverse(top.rotation) * from.rotation;
            Vector3 scale = Vector3.one;
            for (Transform t = from; t != null && t != top; t = t.parent)
            {
                scale = Vector3.Scale(scale, t.localScale);
            }
            go.transform.localScale = scale;
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            MeshRenderer mr = go.AddComponent<MeshRenderer>();
            mr.sharedMaterials = mats;
            mr.shadowCastingMode = ShadowCastingMode.Off;
        }
    }

    private void ShowTiles(float dt)
    {
        float step = Mathf.Min(dt, 0.05f);
        for (int i = 0; i < tiles.Count; i++)
        {
            Tile t = tiles[i];
            bool on = awake >= 1f;
            if (t.root.activeSelf != on)
            {
                t.root.SetActive(on);
            }
            if (!on)
            {
                continue;
            }
            if (t.pop < 1f)
            {
                dirty = true;
            }
            t.pop = Mathf.Min(1f, t.pop + dt / 1.2f);
            bool hov = hovered == "tile" + i;
            bool sel = selected == t.label;
            float target = sel ? 1.18f : (hov ? 1.1f : 1f);
            // the build's Spring, inlined (w 13, z 0.45)
            t.kV += step * ((t.k - target) * -169f + t.kV * -11.7f);
            t.k += step * t.kV;
            Vector2 lean = Vector2.zero;
            if (hov)
            {
                Vector3 at = ModelAt(i);
                Vector2 size = Size;
                lean = new Vector2(Mathf.Clamp((overAt.x - at.x) / (size.x * 0.08f), -1f, 1f), Mathf.Clamp((overAt.y - at.y) / (size.y * 0.15f), -1f, 1f));
            }
            Spring2(ref t.lean, ref t.leanV, lean, 11f, 0.5f, dt);
            float bob = sel ? Mathf.Sin(Time.time * 3f + i) * 0.004f : 0f;
            t.root.transform.localPosition = ModelAt(i) + new Vector3(0f, bob, 0f);
            t.root.transform.localRotation = Quaternion.Euler(t.lean.y * 18f - 22f, 0f, t.lean.x * -18f);
            t.root.transform.localScale = Vector3.one * Elastic(t.pop) * t.k;
            if (t.model != null)
            {
                t.model.transform.Rotate(0f, (hov ? 140f : (sel ? 80f : 40f)) * dt, 0f, Space.Self);
            }
        }
    }

    private Vector3 ModelAt(int i)
    {
        Vector3 p = ToLocal(new Vector2((i % 3) * 102 + 10 + 48, (i / 3) * 126 + 30 + 44));
        p.z = -0.035f;
        return p;
    }

    // ---------------------------------------------------------------- touch

    private void Touch(float dt)
    {
        string over = "";
        for (int f = 0; f < fingertips.Length && f < 2; f++)
        {
            Transform tip = fingertips[f];
            if (tip == null || tileRoot == null)
            {
                continue;
            }
            Vector3 l = tileRoot.InverseTransformPoint(tip.position);
            string thing = Hit(ToPixel(l));
            bool touching = l.z > -0.015f && thing.Length > 0 && l.z < 0.03f;
            if (l.z > -0.08f && l.z < 0.03f && thing.Length >= 1)
            {
                over = thing;
                overAt = l;
            }
            if (touching)
            {
                if (!down[f] || (thing != downOn[f] && thing != "eject"))
                {
                    Press(thing, f);
                }
                if (thing == "eject")
                {
                    Hold(dt, f);
                }
            }
            down[f] = touching;
            downOn[f] = touching ? thing : "";
        }
        if (!XRSettings.isDeviceActive && Mouse.current != null && Camera.main != null && tileRoot != null)
        {
            Camera cam = Camera.main;
            Ray ray = cam.ScreenPointToRay(Mouse.current.position.ReadValue());
            Vector3 n = -tileRoot.forward.normalized;
            Vector3 p0 = tileRoot.position;
            bool pressed = Mouse.current.leftButton.isPressed;
            float denom = Vector3.Dot(ray.direction, n);
            if (!Mathf.Approximately(denom, 0f))
            {
                float t = (Vector3.Dot(p0, n) - Vector3.Dot(ray.origin, n)) / denom;
                if (t > 0f && t < 6f)
                {
                    Vector3 l = tileRoot.InverseTransformPoint(ray.origin + ray.direction * t);
                    string thing = Hit(ToPixel(l));
                    if (thing.Length >= 1)
                    {
                        over = thing;
                        overAt = l;
                    }
                    if (pressed)
                    {
                        if (!mouseDown && thing.Length >= 1)
                        {
                            Press(thing, -1);
                        }
                        if (thing == "eject")
                        {
                            Hold(dt, -1);
                        }
                    }
                }
            }
            mouseDown = pressed;
        }
        if (!down[0] && !down[1] && !mouseDown && holdFill > 0f)
        {
            holdFill = Mathf.MoveTowards(holdFill, 0f, dt * 3f);
            dirty = true;
        }
        if (over != hovered)
        {
            if (over.StartsWith("tile"))
            {
                Play(hoverSound, 0.25f);
            }
            hovered = over;
            dirty = true;
        }
    }

    private string Hit(Vector2Int at)
    {
        for (int i = 0; i < tiles.Count; i++)
        {
            if (Inside(TileRect(i), at))
            {
                return "tile" + i;
            }
        }
        if (Pages >= 2 && Inside(PrevRect, at))
        {
            return "prev";
        }
        if (Pages >= 2 && Inside(NextRect, at))
        {
            return "next";
        }
        if (Inside(ButtonRect, at))
        {
            return "eject";
        }
        return "";
    }

    private void Press(string thing, int finger)
    {
        pressedThing = thing;
        dirty = true;
        pressFlash = 0.15f;
        if (finger >= 0)
        {
            InputDevice hand = InputDevices.GetDeviceAtXRNode(finger == 0 ? XRNode.LeftHand : XRNode.RightHand);
            hand.SendHapticImpulse(0u, 0.35f, 0.04f);
        }
        if (thing == "eject")
        {
            return;
        }
        Play(clickSound, 0.8f);
        if (thing.StartsWith("tile"))
        {
            Pick(int.Parse(thing.Substring(4)));
        }
        else if (thing == "prev")
        {
            Turn(-1);
        }
        else if (thing == "next")
        {
            Turn(1);
        }
    }

    public void Pick(int i)
    {
        if (i < 0 || i >= tiles.Count)
        {
            return;
        }
        tiles[i].kV += 9f;
        if (selected != tiles[i].label)
        {
            holdFill = 0f;
        }
        selected = tiles[i].label;
        banner = null;
        dirty = true;
    }

    public void Turn(int by)
    {
        int pages = Pages;
        page = ((page + by) % pages + pages) % pages;
        List<string> kinds = Kinds();
        if (page * PerPage < kinds.Count)
        {
            selected = kinds[page * PerPage];
        }
        holdFill = 0f;
        MakeTiles();
        dirty = true;
    }

    // Holding the button fills it; full, one comes out.
    private void Hold(float dt, int finger)
    {
        if (string.IsNullOrEmpty(selected) || GillaStashSave.CountOf(selected) < 1 || Time.time < nextEject)
        {
            return;
        }
        float was = holdFill;
        holdFill = Mathf.Min(1f, holdFill + dt / 0.6f);
        if (was == 0f)
        {
            Play(fillSound, 0.5f);
        }
        if (finger >= 0)
        {
            InputDevice hand = InputDevices.GetDeviceAtXRNode(finger == 0 ? XRNode.LeftHand : XRNode.RightHand);
            hand.SendHapticImpulse(0u, 0.1f + holdFill * 0.3f, dt * 1.5f);
        }
        dirty = true;
        if (was >= 1f || holdFill < 1f)
        {
            return;
        }
        Eject();
        holdFill = 0f;
    }

    private void Say(string s, bool bad)
    {
        banner = s;
        bannerBad = bad;
        dirty = true;
        bannerUntil = Time.time + 2.5f;
    }

    private void Play(AudioClip clip, float volume)
    {
        if (clip == null || screen == null)
        {
            return;
        }
        Sfx.Play(new AudioClip[] { clip }, screen.transform.position, volume, 0.97f, 1.03f);
    }

    // The lamp glows slow when idle, blinks while something's going down, flashes when one's taken.
    private void Lamps(float dt)
    {
        flash = Mathf.MoveTowards(flash, 0f, dt * 1.5f);
        if (body == null || lampSlot < 0)
        {
            return;
        }
        float idle = 0.7f + Mathf.Sin(Time.time * 1.6f) * 0.3f;
        float f = Time.time * 6f;
        float blink = Mathf.Clamp01(1f - Mathf.Abs(Mathf.Clamp(f - Mathf.Floor(f * 0.5f) * 2f, 0f, 2f) - 1f));
        float busy = 0.9f + blink * 2.3f;
        float k = idle + (busy - idle) * Mathf.Clamp01(work) + flash * 3f;
        lampBlock ??= new MaterialPropertyBlock();
        body.GetPropertyBlock(lampBlock, lampSlot);
        lampBlock.SetColor(BaseColor, lampColour * k);
        body.SetPropertyBlock(lampBlock, lampSlot);
    }

    private static void Spring(ref float p, ref float v, float target, float w, float z, float dt)
    {
        float step = Mathf.Min(dt, 0.05f);
        v += step * (-2f * z * w * v - w * w * (p - target));
        p += step * v;
    }

    private static void Spring2(ref Vector2 p, ref Vector2 v, Vector2 target, float w, float z, float dt)
    {
        float step = Mathf.Min(dt, 0.05f);
        v += step * (-2f * z * w * v - w * w * (p - target));
        p += step * v;
    }

    private static float Elastic(float k)
    {
        if (k <= 0f)
        {
            return 0f;
        }
        if (k >= 1f)
        {
            return 1f;
        }
        return Mathf.Pow(2f, -10f * k) * Mathf.Sin((k * 10f - 0.75f) * 2.094395f) + 1f;
    }

    // ---------------------------------------------------------------- screen

    private void Draw()
    {
        dirty = false;
        if (px == null || tex == null || screen == null)
        {
            return;
        }
        GillaBoardLook.Clear(px, W, H);
        if (awake < 1f)
        {
            Text(title, 256, 132, "STASH", new Color32[] { Dark, Dark }, 3, true);
            if (awake > 0f)
            {
                float a = Mathf.Clamp01(awake);
                float e = a * a * (3f - 2f * a);
                // RECOVERY: unsure — the build rounds through an unnamed helper; taken as RoundToInt.
                int edge = Mathf.RoundToInt(e * H);
                DrawUi();
                for (int y = edge; y < H; y++)
                {
                    Color32 c = (y & 1) == 0 ? Black : Scan;
                    int row = (H - 1 - y) * W;
                    for (int x = 0; x < W; x++)
                    {
                        px[row + x] = c;
                    }
                }
                FillRect(new RectInt(0, Mathf.Min(edge, H - 2), W, 2), Line);
            }
        }
        else
        {
            DrawUi();
        }
        tex.SetPixels32(px);
        tex.Apply(true);
        block ??= new MaterialPropertyBlock();
        screen.GetPropertyBlock(block);
        block.SetTexture(BaseMap, tex);
        screen.SetPropertyBlock(block);
    }

    private void DrawUi()
    {
        GillaBoardLook.Frame(px, W, H, 3);
        Text(title, 10, 6, "STASH", Plain, 2);
        int tw = title != null ? title.Measure("STASH", 2) : 80;
        Text(text, tw + 22, 11, "SAVES BETWEEN GAMES", DimText, 1);
        int count = GillaStashSave.Count;
        string have = count + "/" + 40;
        int cw = text != null ? text.Measure(have, 2) : 40;
        Text(text, 502 - cw, 7, have, count > 39 ? Warning : Plain, 2);
        int owing = OwedCount;
        if (owing >= 1)
        {
            string saving = "+" + owing + " SAVING";
            int sw = text != null ? text.Measure(saving, 1) : 60;
            Text(text, 492 - (cw + sw), 11, saving, DimText, 1);
        }

        if (Kinds().Count == 0)
        {
            Outline(new RectInt(10, 30, 300, 246), Dark);
            Text(title, 160, 119, "EMPTY", Plain, 2, true);
            Text(text, 160, 155, "DROP THINGS IN THE TOP", Plain, 1, true);
            Text(text, 160, 169, "TO KEEP THEM HERE", DimText, 1, true);
        }
        else
        {
            for (int i = 0; i < tiles.Count; i++)
            {
                DrawTile(i);
            }
        }

        Outline(InfoRect, Dim);
        Outline(new RectInt(InfoRect.x + 3, InfoRect.y + 3, InfoRect.width, InfoRect.height), Dark);
        int many = 0;
        if (selected != null)
        {
            many = GillaStashSave.CountOf(selected);
        }
        if (selected != null && many >= 1)
        {
            Text(text, InfoRect.x + 8, InfoRect.y + 8, Fit(selected, InfoRect.width - 16, 2), Picked, 2);
            Text(text, InfoRect.x + 8, InfoRect.y + 32, "YOU HAVE " + many, Plain, 1);
            (string line1, string line2, int bolts) = About(selected);
            if (line1 != null)
            {
                Text(text, InfoRect.x + 8, InfoRect.y + 46, line1, Plain, 1);
            }
            if (line2 != null)
            {
                Text(text, InfoRect.x + 8, InfoRect.y + 58, line2, Plain, 1);
            }
            if (bolts >= 1)
            {
                Text(text, InfoRect.x + 8, InfoRect.y + 76, "RECYCLES FOR", DimText, 1);
                BoltIcon(InfoRect.x + 8, InfoRect.y + 88, 1);
                Text(text, InfoRect.x + 20, InfoRect.y + 88, bolts.ToString("N0"), BoltText, 1);
            }
            else
            {
                Text(text, InfoRect.x + 8, InfoRect.y + 80, "POPS OUT OF THE BAY", DimText, 1);
            }
        }
        else
        {
            many = 0;
            Text(text, InfoRect.x + 8, InfoRect.y + 10, "PUT THINGS IN", Picked, 1);
            Text(text, InfoRect.x + 8, InfoRect.y + 24, "THROUGH THE TOP.", Plain, 1);
            Text(text, InfoRect.x + 8, InfoRect.y + 44, "PICK ONE HERE AND", Plain, 1);
            Text(text, InfoRect.x + 8, InfoRect.y + 58, "HOLD EJECT TO TAKE", Plain, 1);
            Text(text, InfoRect.x + 8, InfoRect.y + 72, "IT OUT AGAIN.", Plain, 1);
        }

        if (Pages >= 2)
        {
            Outline(PageRect, Dark);
            (RectInt r, string label, string id)[] buttons = new (RectInt, string, string)[]
            {
                (PrevRect, "<", "prev"),
                (NextRect, ">", "next")
            };
            for (int b = 0; b < buttons.Length; b++)
            {
                (RectInt r, string label, string id) = buttons[b];
                bool hov = hovered == id;
                if (pressFlash > 0f && pressedThing == id)
                {
                    FillRect(new RectInt(r.x + 1, r.y + 1, r.width - 2, r.height - 2), Dark);
                }
                Outline(r, hov ? Bright : Line);
                Text(title, r.x + r.width / 2, r.y + 7, label, hov ? Picked : Plain, 2, true);
            }
            Text(text, PageRect.x + PageRect.width / 2, PageRect.y + 11, "PAGE " + (page + 1) + "/" + Pages, Plain, 1, true);
        }

        bool can = selected != null && many > 0;
        bool pressing = (down[0] && downOn[0] == "eject") || (down[1] && downOn[1] == "eject") || (mouseDown && hovered == "eject");
        RectInt button = pressing ? new RectInt(ButtonRect.x + 2, ButtonRect.y + 2, ButtonRect.width - 2, ButtonRect.height - 2) : ButtonRect;
        if (can)
        {
            if (holdFill > 0f)
            {
                FillRect(new RectInt(button.x, button.y, Mathf.RoundToInt(holdFill * button.width), button.height), Dim);
            }
            Outline(button, Line);
        }
        else
        {
            Outline(button, Warn);
        }
        Outline(new RectInt(button.x + 2, button.y + 2, button.width - 4, button.height - 4), can ? Dim : Dark);
        int mid = button.x + button.width / 2;
        Text(title, mid, button.y + 24, "EJECT", can ? Plain : Warning, 2, true);
        if (can)
        {
            Text(text, mid, button.y + 56, "HOLD", Plain, 1, true);
            Text(text, mid, button.y + 72, "POPS OUT OF THE BAY", DimText, 1, true);
        }
        else
        {
            Text(text, mid, button.y + 56, count == 0 ? "NOTHING STASHED" : "PICK SOMETHING", Warning, 1, true);
        }

        if (banner != null)
        {
            RectInt r = new RectInt(20, 142, 280, 24);
            FillRect(r, Black);
            Outline(r, bannerBad ? Warn : Line);
            Text(text, 160, 148, Fit(banner, 270, 1), bannerBad ? Warning : Picked, 1, true);
        }
    }

    // What the bolt shop says about a kind of thing, and what it recycles for.
    private static (string, string, int) About(string label)
    {
        int bolts = 0;
        GameObject prefab = PrefabOf(label);
        if (prefab != null && prefab.TryGetComponent(out GillaItem item) && item != null && item.recycles && !item.keeps)
        {
            bolts = item.coins;
        }
        foreach (GillaBoltShop.Item i in GillaBoltShop.Known)
        {
            if (i != null && i.label == label)
            {
                return (i.line1, i.line2, bolts);
            }
        }
        return (null, null, bolts);
    }

    private void DrawTile(int i)
    {
        Tile t = tiles[i];
        int x0 = (i % 3) * 102;
        int y0 = (i / 3) * 126;
        float e = Elastic(t.pop);
        bool sel = selected == t.label;
        bool hov = hovered == "tile" + i;
        if (pressFlash > 0f && pressedThing == "tile" + i)
        {
            FillRect(new RectInt(x0 + 11, y0 + 31, 94, 118), Dark);
        }
        TileOutline(new RectInt(x0 + 10, y0 + 30, 96, 120), e, sel, hov);
        if (e < 0.5f)
        {
            return;
        }
        string[] lines = Wrap(t.label, 90);
        int cx = x0 + 58;
        for (int j = 0; j < lines.Length; j++)
        {
            Text(text, cx, (y0 + 128) - (lines.Length - 1 - j) * 9, lines[j], sel ? Picked : Plain, 1, true);
        }
        string many = "X" + GillaStashSave.CountOf(t.label);
        int w = text != null ? text.Measure(many, 1) + 8 : 30;
        int left = cx - w / 2;
        FillRect(new RectInt(left, y0 + 138, w, 10), sel ? CountTagPicked : CountTag);
        Text(text, left + 4, y0 + 140, many, DarkText, 1);
    }

    // A tile's frame, grown from its middle as it pops in, with corner marks.
    private void TileOutline(RectInt r, float k, bool sel, bool hover)
    {
        Color32 c = sel ? Bright : (hover ? Line : Dim);
        int hw = Mathf.RoundToInt(r.width * 0.5f * Mathf.Clamp01(k));
        int hh = Mathf.RoundToInt(r.height * 0.5f * Mathf.Clamp01(k));
        int w = hw * 2;
        int h = hh * 2;
        if (w - 2 < 0 || h - 2 < 0)
        {
            return;
        }
        int x = r.x + r.width / 2 - hw;
        int y = r.y + r.height / 2 - hh;
        Outline(new RectInt(x, y, w, h), c);
        if (sel)
        {
            Outline(new RectInt(x + 1, y + 1, w - 2, h - 2), Bright);
        }
        int x2 = Mathf.Max(x, x + w) - 1;
        int y2 = Mathf.Max(y, y + h) - 1;
        (int, int, int, int)[] corners = new (int, int, int, int)[]
        {
            (x, y, 1, 1),
            (x2, y, -1, 1),
            (x, y2, 1, -1),
            (x2, y2, -1, -1)
        };
        Color32 mark = sel ? Bright : Line;
        foreach ((int cx, int cy, int dx, int dy) in corners)
        {
            for (int n = 0; n < 5; n++)
            {
                Set(cx + n * dx, cy, mark);
                Set(cx, cy + n * dy, mark);
            }
        }
    }

    private string[] Wrap(string s, int width)
    {
        if (text == null || text.Measure(s, 1) <= width)
        {
            return new string[] { s };
        }
        List<string> lines = new List<string>();
        string line = "";
        foreach (string word in s.Split(' '))
        {
            string test = line.Length == 0 ? word : line + " " + word;
            if (line.Length >= 1 && text.Measure(test, 1) > width)
            {
                lines.Add(line);
                line = word;
            }
            else
            {
                line = test;
            }
        }
        if (line.Length >= 1)
        {
            lines.Add(line);
        }
        return lines.ToArray();
    }

    private string Fit(string s, int width, int scale)
    {
        if (text == null || string.IsNullOrEmpty(s))
        {
            return s;
        }
        while (s.Length >= 2 && text.Measure(s, scale) > width)
        {
            s = s.Substring(0, s.Length - 1);
        }
        return s;
    }

    private void BoltIcon(int x, int y, int scale)
    {
        string[] rows = new string[]
        {
            "..###..",
            ".#####.",
            "##LLL##",
            "#LL.LL#",
            "##LLL##",
            ".#####.",
            "..###.."
        };
        Color32 edge = new Color32(150, 160, 170, 255);
        Color32 face = new Color32(215, 225, 232, 255);
        for (int r = 0; r < 7; r++)
        {
            for (int c = 0; c < 7; c++)
            {
                char ch = rows[r][c];
                if (ch == '.')
                {
                    continue;
                }
                FillRect(new RectInt(x + c * scale, y + r * scale, scale, scale), ch == '#' ? edge : face);
            }
        }
    }

    private void Text(ScreenFont font, int x, int y, string s, Color32[] colours, int scale, bool centred = false)
    {
        if (font == null || string.IsNullOrEmpty(s))
        {
            return;
        }
        ScreenFont.Style style = new ScreenFont.Style { scale = scale, colours = colours };
        if (centred)
        {
            font.DrawCentred(px, W, H, x, y, s, style);
        }
        else
        {
            font.Draw(px, W, H, x, y, s, style);
        }
    }

    // Screen pixels count down from the top.
    private void Set(int x, int y, Color32 c)
    {
        if (x < 0 || y < 0 || x > W - 1 || y > H - 1 || px == null)
        {
            return;
        }
        px[(H - 1 - y) * W + x] = c;
    }

    private void FillRect(RectInt r, Color32 c)
    {
        for (int y = r.y; y < r.y + r.height; y++)
        {
            for (int x = r.x; x < r.x + r.width; x++)
            {
                Set(x, y, c);
            }
        }
    }

    private void Outline(RectInt r, Color32 c)
    {
        for (int x = r.x; x < r.x + r.width; x++)
        {
            Set(x, r.y, c);
            Set(x, r.y + r.height - 1, c);
        }
        for (int y = r.y; y < r.y + r.height; y++)
        {
            Set(r.x, y, c);
            Set(r.x + r.width - 1, y, c);
        }
    }

    private static RectInt TileRect(int i)
    {
        return new RectInt(10 + (i % 3) * 102, 30 + (i / 3) * 126, 96, 120);
    }

    private static bool Inside(RectInt r, Vector2Int p)
    {
        return p.x >= r.x && p.x < r.x + r.width && p.y >= r.y && p.y < r.y + r.height;
    }

    private Vector2Int ToPixel(Vector3 local)
    {
        Vector2 s = Size;
        return new Vector2Int(Mathf.FloorToInt((local.x / s.x + 0.5f) * W), Mathf.FloorToInt((0.5f - local.y / s.y) * H));
    }

    private Vector3 ToLocal(Vector2 p)
    {
        Vector2 s = Size;
        return new Vector3(((p.x + 0.5f) / W - 0.5f) * s.x, ((p.y + 0.5f) / -H + 0.5f) * s.y, 0f);
    }

    // Where a tile's thing sits, in the world (for hands and tests).
    public Vector3 TileAt(int i)
    {
        if (tileRoot != null)
        {
            return tileRoot.TransformPoint(ToLocal(new Vector2((i % 3) * 102 + 10 + 48, (i / 3) * 126 + 30 + 60)));
        }
        return transform.position;
    }

    public GameObject ModelOf(int i)
    {
        if (i < 0 || i >= tiles.Count)
        {
            return null;
        }
        return tiles[i].model;
    }

    public void PickLabel(string label)
    {
        int at = Kinds().IndexOf(label);
        if (at < 0)
        {
            return;
        }
        selected = label;
        page = at / PerPage;
        MakeTiles();
        dirty = true;
    }

    // STAND-IN for NetworkBootstrap.CenterArmBuffer (the lobby's name; not in this project).
    private static string LobbyText(NetworkBootstrap.Lobby kind)
    {
        return NetworkBootstrap.LabelOf(kind);
    }

    // STAND-IN for the build's GillaRoomWord (not in this project): whether the room has gone quiet
    // (no new server tick for over half a second) and come back, and how long it takes to be sure.
    private static class RoomWord
    {
        private static NetworkRunner seen;
        private static int lookedFrame = -1;
        private static int lastTick;
        private static float lastHeardAt;
        private static bool cameBack;

        private static void Look(NetworkRunner r)
        {
            if (Time.frameCount == lookedFrame)
            {
                return;
            }
            lookedFrame = Time.frameCount;
            cameBack = false;
            if (!r.IsRunning)
            {
                return;
            }
            int tick = r.LatestServerTick.Raw;
            if (r != seen)
            {
                seen = r;
                lastTick = tick;
                lastHeardAt = Time.unscaledTime;
                return;
            }
            if (tick == lastTick)
            {
                return;
            }
            if (Time.unscaledTime - lastHeardAt > 0.5f)
            {
                cameBack = true;
            }
            lastTick = tick;
            lastHeardAt = Time.unscaledTime;
        }

        public static bool CameBack(NetworkRunner r)
        {
            if (r == null || !r.IsRunning)
            {
                return false;
            }
            Look(r);
            return cameBack;
        }

        // Gone quiet: no new server tick for over half a second.
        public static bool CutOff(NetworkRunner r)
        {
            if (r == null || !r.IsRunning)
            {
                return false;
            }
            Look(r);
            return Time.unscaledTime - lastHeardAt > 0.5f;
        }

        // seconds: the room's timeout (at least 10), and three more
        public static float Sure(NetworkRunner r)
        {
            return Mathf.Max((float)r.Config.Network.ConnectionTimeout, 10f) + 3f;
        }
    }
}
