// ORIGINAL PROJECT ATTRIBUTION
// Please preserve the original developer credits and attribution.
// This project contains substantial restoration, development,
// optimization, and implementation work by the credited developer.
// Future modifications and contributions should retain existing
// attribution and acknowledge the original work.

// Reconstructed for the restored project from the shipped build's metadata (no method bodies survived).
// A stash (the recycler's cousin, GillaSetup.Stash builds it): drop a thing of yours in its hopper and it's
// kept for you (GillaStashSave: every stash is the same stash, yours, kept between rooms); a backpack goes
// in with what's in it. Its screen (poked with your index fingertips) shows what you've kept, a tile
// for each kind of thing; pick one and hold the button and one comes out of the bay low on its front.
// Nothing's made from nothing: a networked thing only counts as kept once it's gone from the room
// (Owed, watched even after you've left the stash), and a thing taken out is out of the stash first
// (back in if it couldn't be made).
using System;
using System.Collections.Generic;
using Fusion;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.Rendering;
using UnityEngine.XR;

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
        public int goneTick = -1;
        public float since;
    }

    private class OwedWatcher : MonoBehaviour
    {
        private void Update()
        {
            Confirm();
        }
    }

    private class Tile
    {
        public GameObject root;
        public GameObject model;
        public string label;
        public float pop;
        public float k;
        public float kV;
        public Vector2 lean;
        public Vector2 leanV;
    }

    [Header("Parts (GillaSetup.Stash builds them)")]
    [Tooltip("The screen: a quad, its front -Z, scaled to the screen's size.")]
    public Renderer screen;
    [Tooltip("The space in its hopper that takes what's dropped in: a box, this transform's scale its size.")]
    public Transform hopper;
    [Tooltip("Where what goes in is drawn down to.")]
    public Transform chute;
    [Tooltip("Where what's ejected comes from: the bay low on its front (it's pushed out of it, onto the floor in front).")]
    public Transform tray;
    [Tooltip("Its body, and which of its materials is its lamp's.")]
    public Renderer body;
    public int lampSlot = 6;
    [Tooltip("The points that poke its screen (the first-person ape's index fingertips).")]
    public Transform[] fingertips = new Transform[0];
    [Tooltip("Assets/Gilla/Fonts: the title's (PixelOperatorHB8), everything else's (GillaLCD).")]
    public TextAsset titleFont;
    [Tooltip("Assets/Gilla/Fonts: the title's (PixelOperatorHB8), everything else's (GillaLCD).")]
    public TextAsset textFont;
    [Tooltip("It boots when your head comes this close (m) in front of it, and goes dark past WakeRange + 1.")]
    public float wakeRange = 2.6f;
    [Tooltip("Between one eject and the next (s).")]
    public float ejectEvery = 0.9f;
    [Header("Sounds")]
    public AudioClip[] putInSounds;
    public AudioClip storedSound;
    public AudioClip ejectSound;
    public AudioClip denySound;
    public AudioClip clickSound;
    public AudioClip hoverSound;
    public AudioClip fillSound;
    public AudioClip bootSound;
    public AudioClip offSound;

    // The screen's pixels (its quad is 0.6 x 0.29 m), laid out as the other Gilla boards are (GillaBoardLook):
    // the title and what's kept at the top, the tiles on the left, what's picked and EJECT on the right.
    private const int W = 512;
    private const int H = 248;
    private const int Cols = 4;
    private const int Rows = 2;
    private const int PerPage = Cols * Rows;
    private const int TileW = 78;
    private const int TileH = 96;
    private const int GapX = 6;
    private const int GapY = 6;
    private const int GridX = 12;
    private const int GridY = 42;
    private const int ModelH = 56;
    private const float GoesDownFor = 0.6f;
    private const float ComesOutFor = 0.55f;
    private const float HoldFor = 0.6f;
    private const float TouchDepth = 0.012f;
    private const float HoverDepth = 0.06f;
    // A desktop hand (GorillaSim's click mode) is put a little past what's clicked.
    private const float DeskDepth = 0.12f;
    private const int EatsFrom = 200;
    private const float OwedGiveUp = 15f;
    private const int TrayHolds = 3;

    private static readonly RectInt PrevRect = new RectInt(332, 9, 20, 18);
    private static readonly RectInt PageRect = new RectInt(354, 9, 48, 18);
    private static readonly RectInt NextRect = new RectInt(404, 9, 20, 18);
    private static readonly RectInt InfoRect = new RectInt(352, 42, 148, 118);
    private static readonly RectInt BarRect = new RectInt(352, 166, 148, 5);
    private static readonly RectInt ButtonRect = new RectInt(352, 175, 148, 54);
    private static readonly RectInt BannerRect = new RectInt(352, 231, 148, 12);
    private static readonly int BaseMap = Shader.PropertyToID("_BaseMap");
    private static readonly int MainTex = Shader.PropertyToID("_MainTex");
    private static readonly int BaseColor = Shader.PropertyToID("_BaseColor");
    private static readonly int ColorId = Shader.PropertyToID("_Color");
    private static readonly Color32 Black = new Color32(6, 6, 6, 255);
    private static readonly Color32 Scan = new Color32(13, 13, 13, 255);
    private static readonly Color32 Line = GillaBoardLook.Solid;
    private static readonly Color32 Dim = new Color32(96, 96, 96, 255);
    private static readonly Color32 Dark = new Color32(40, 40, 40, 255);
    private static readonly Color32 Bright = new Color32(255, 255, 255, 255);
    private static readonly Color32 Warn = new Color32(220, 70, 60, 255);
    private static readonly Color32 Grey = new Color32(70, 70, 70, 255);
    private static readonly Color32[] Plain = GillaBoardLook.Soft;
    private static readonly Color32[] Picked = GillaBoardLook.White;
    private static readonly Color32[] DimText = GillaBoardLook.Dim;
    private static readonly Color32[] Warning = { new Color32(255, 150, 140, 255), new Color32(220, 70, 60, 255) };
    private static readonly Color32[] DarkText = { new Color32(70, 70, 70, 255), new Color32(70, 70, 70, 255) };
    private static readonly Color32[] BoltText = { new Color32(250, 252, 255, 255), new Color32(200, 210, 222, 255) };
    private static readonly Color32 CountTag = new Color32(120, 120, 120, 255);
    private static readonly Color32 CountTagPicked = GillaBoardLook.Solid;

    private static readonly List<Owed> owed = new List<Owed>();
    private static OwedWatcher watcher;
    private static readonly List<GillaStash> All = new List<GillaStash>();
    private static readonly Dictionary<string, GameObject> prefabs = new Dictionary<string, GameObject>();
    private static float prefabsAt = -100f;
    private static GillaItemDirector prefabsFrom;
    public static bool OfflineForTest;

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
    private float clunkedAt = -100f;
    private float deniedAt = -100f;
    private bool wanted;
    private bool mouseDown;
    private bool dirty = true;
    private string banner;
    private string hovered;
    private string pressedThing;
    private bool bannerBad;
    private Vector3 overAt;
    private bool[] down = new bool[0];
    private string[] downOn = new string[0];
    private Color lampColour = Color.black;
    private float drawnAt = -100f;

    private static Color32 C(byte r, byte g, byte b)
    {
        return new Color32(r, g, b, 255);
    }

    // Things kept but not yet counted (their network objects aren't gone yet).
    public static int OwedCount
    {
        get { return owed.Count; }
    }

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
        All.Clear();
        prefabs.Clear();
        prefabsAt = -100f;
        prefabsFrom = null;
        OfflineForTest = false;
    }

    // What's owed is kept once its thing is gone from the room.
    private static void Confirm()
    {
        for (int i = owed.Count - 1; i >= 0; i--)
        {
            Owed o = owed[i];
            bool gone;
            NetworkObject obj = null;
            if (o.runner == null || !o.runner.IsRunning)
            {
                gone = true;
            }
            else
            {
                gone = !o.runner.TryFindObject(o.id, out obj) || obj == null;
            }
            // the room has it going into a stash for you: kept (and it's taken off the room)
            bool stashed = !gone && o.net != null && o.net.StashedFor(o.me, o.eats);
            if (gone || stashed)
            {
                if (o.goneTick < 0 && o.runner != null && o.runner.IsRunning) o.goneTick = o.runner.Tick;
                owed.RemoveAt(i);
                Keep(o.labels);
                if (stashed && obj != null && obj.HasStateAuthority)
                {
                    try
                    {
                        o.net.RemoveFromRoom();
                    }
                    catch (Exception e)
                    {
                        Debug.LogWarning("[GillaStash] couldn't take a kept thing off the room: " + e.Message);
                    }
                }
                continue;
            }
            if (Time.unscaledTime - o.since > OwedGiveUp && obj != null && obj.HasStateAuthority)
            {
                // It should have gone by now: take it off the room ourselves (counted next time round).
                try
                {
                    o.runner.Despawn(obj);
                }
                catch (Exception)
                {
                    owed.RemoveAt(i);
                }
            }
            else if (Time.unscaledTime - o.since > OwedGiveUp * 2f)
            {
                owed.RemoveAt(i);
                // never taken as the stash's: turned away, it's back in the world (out of a stash's front)
                if (o.item != null)
                {
                    GillaStash near = NearestTo(o.item.transform.position);
                    if (near != null) o.item.transform.position = near.Ahead() + Vector3.up * 0.1f;
                    o.item.Unstashed();
                    if (o.net != null) o.net.ThrownHere();
                }
                Debug.LogWarning("[GillaStash] a thing put in never left the room: not kept, given back");
            }
        }
    }

    private static void Keep(List<string> labels)
    {
        if (labels == null) return;
        int kept = 0;
        for (int i = 0; i < labels.Count; i++)
        {
            if (GillaStashSave.Add(labels[i])) kept++;
        }
        if (kept < labels.Count) Debug.LogWarning("[GillaStash] " + (labels.Count - kept) + " of " + labels.Count + " things didn't fit");
        foreach (GillaStash s in All)
        {
            if (s != null) s.Stored();
        }
    }

    // A thing's prefab by its label (what the director makes, what the shops sell).
    public static GameObject PrefabOf(string label)
    {
        if (string.IsNullOrEmpty(label)) return null;
        Learn();
        GameObject p;
        return prefabs.TryGetValue(label, out p) && p != null ? p : null;
    }

    private static void Learn()
    {
        GillaItemDirector director = GillaItemDirector.Instance;
        if (director == prefabsFrom && Time.unscaledTime - prefabsAt < 10f && prefabs.Count > 0) return;
        prefabsFrom = director;
        prefabsAt = Time.unscaledTime;
        prefabs.Clear();
        void Add(GameObject p)
        {
            if (p == null) return;
            GillaItem gi = p.GetComponent<GillaItem>();
            if (gi == null || string.IsNullOrEmpty(gi.label) || prefabs.ContainsKey(gi.label)) return;
            prefabs[gi.label] = p;
        }
        if (director != null && director.kinds != null)
        {
            foreach (GillaItemDirector.Kind k in director.kinds)
            {
                if (k != null) Add(k.prefab);
            }
        }
        GillaSpawnables sp = GillaSpawnables.Get();
        if (sp != null)
        {
            Add(sp.dynamite);
            Add(sp.egg);
            Add(sp.bearTrap);
            Add(sp.pickaxe);
            Add(sp.tablet);
            Add(sp.woodPickaxe);
            Add(sp.metalPickaxe);
            Add(sp.backpack);
            Add(sp.obsidianPickaxe);
            Add(sp.tacticalBackpack);
        }
    }

    // It keeps this: a thing a recycler would take, that it can make again, and all that's in it.
    public static bool Takes(GillaItem item)
    {
        if (item == null || item.keeps || !item.recycles || item.Gone || item.Swallowed) return false;
        if (PrefabOf(item.label) == null) return false;
        List<string> all = Contents(item);
        for (int i = 1; i < all.Count; i++)
        {
            if (PrefabOf(all[i]) == null) return false;
        }
        return true;
    }

    private static bool OnNetwork(GillaItem item)
    {
        return item != null && item.Net != null && item.Net.Live;
    }

    // The thing's label, and those of what's in it (a backpack's).
    private static List<string> Contents(GillaItem item)
    {
        List<string> labels = new List<string>();
        if (item == null) return labels;
        labels.Add(item.label);
        GillaBackpack bag = item.GetComponent<GillaBackpack>();
        if (bag != null)
        {
            for (int i = 0; i < bag.Count; i++)
            {
                string l = bag.LabelAt(i);
                if (!string.IsNullOrEmpty(l)) labels.Add(l);
            }
        }
        return labels;
    }

    private void OnEnable()
    {
        if (!All.Contains(this)) All.Add(this);
        GillaStashSave.Changed += OnChanged;
        dirty = true;
    }

    private void OnDisable()
    {
        All.Remove(this);
        GillaStashSave.Changed -= OnChanged;
        for (int i = 0; i < coming.Count; i++)
        {
            if (coming[i].item != null) LetGo(coming[i], false);
        }
        coming.Clear();
    }

    private void OnChanged()
    {
        dirty = true;
        if (selected != null && GillaStashSave.CountOf(selected) <= 0)
        {
            selected = null;
        }
    }

    private void Start()
    {
        title = titleFont != null ? new ScreenFont(titleFont.text) : null;
        text = textFont != null ? new ScreenFont(textFont.text) : null;
        tex = new Texture2D(W, H, TextureFormat.RGBA32, false);
        tex.filterMode = FilterMode.Point;
        tex.wrapMode = TextureWrapMode.Clamp;
        tex.name = "GillaStash";
        px = new Color32[W * H];
        block = new MaterialPropertyBlock();
        lampBlock = new MaterialPropertyBlock();
        int n = fingertips != null ? fingertips.Length : 0;
        down = new bool[n];
        downOn = new string[n];
        if (screen != null)
        {
            GameObject root = new GameObject("StashTiles");
            tileRoot = root.transform;
            tileRoot.SetParent(transform, false);
        }
        Draw();
    }

    private void OnDestroy()
    {
        if (tex != null) Destroy(tex);
    }

    private void Update()
    {
        float dt = Time.deltaTime;
        if (dt <= 0f) return;
        GillaStashSave.Tick();
        Wake(dt);
        Take();
        GoDown(dt);
        PushOut(dt);
        if (awake > 0.01f)
        {
            Fix();
            Touch(dt);
        }
        ShowTiles(dt);
        Lamps(dt);
        pressFlash = Mathf.Max(0f, pressFlash - dt * 4f);
        flash = Mathf.Max(0f, flash - dt * 2f);
        if (banner != null && Time.time > bannerUntil)
        {
            banner = null;
            dirty = true;
        }
        bool moving = holdFill > 0f || pressFlash > 0f || flash > 0f || (awake > 0f && awake < 1f);
        if (dirty || (moving && Time.time - drawnAt > 0.05f)) Draw();
    }

    // It boots as your head comes near its front, and goes dark once you're well away.
    private void Wake(float dt)
    {
        Camera cam = Camera.main;
        bool near = false;
        bool far = true;
        if (cam != null)
        {
            Vector3 head = cam.transform.position;
            Vector3 at = screen != null ? screen.transform.position : transform.position;
            Vector3 d = head - at;
            Vector3 frontWay = screen != null ? -screen.transform.forward : transform.forward;
            float dist = d.magnitude;
            near = dist <= wakeRange && Vector3.Dot(d, frontWay) > -0.2f;
            far = dist > wakeRange + 1f;
        }
        if (near && !wanted)
        {
            wanted = true;
            Play(bootSound, 0.5f);
            dirty = true;
        }
        else if (far && wanted)
        {
            wanted = false;
            Play(offSound, 0.4f);
            dirty = true;
            holdFill = 0f;
            pressedThing = null;
        }
        float was = awake;
        awake = Mathf.MoveTowards(awake, wanted ? 1f : 0f, dt * (wanted ? 2.5f : 1.5f));
        if (was != awake) dirty = true;
    }

    // Things of yours in the hopper go down into it.
    private void Take()
    {
        if (hopper == null) return;
        refused.RemoveWhere(i => i == null || !InHopper(i));
        for (int n = GillaItem.All.Count - 1; n >= 0; n--)
        {
            if (n >= GillaItem.All.Count) continue;
            GillaItem i = GillaItem.All[n];
            if (i == null || i.Hand >= 0 || i.Gone || i.Swallowed || i.Pinned || !i.Mine || refused.Contains(i)) continue;
            if (!InHopper(i)) continue;
            GillaBackpack bag = i.GetComponent<GillaBackpack>();
            if (bag != null && bag.OnABack) continue;
            if (!Takes(i))
            {
                refused.Add(i);
                Say("IT CAN'T KEEP THAT", true);
                Play(denySound, 0.7f);
                Push(i);
                continue;
            }
            List<string> labels = Contents(i);
            if (!GillaStashSave.Fits(labels.Count + Owing()) || !RoomForEach(labels))
            {
                refused.Add(i);
                Say("YOUR STASH IS FULL", true);
                Play(denySound, 0.7f);
                Push(i);
                continue;
            }
            Going g = new Going();
            g.item = i;
            g.t = 0f;
            g.from = i.transform.position;
            g.size = i.transform.localScale;
            g.turn = i.transform.rotation;
            g.spin = UnityEngine.Random.onUnitSphere * UnityEngine.Random.Range(200f, 380f);
            g.labels = labels;
            g.me = NetworkApe.Local != null && NetworkApe.Local.Object != null ? NetworkApe.Local.Object.StateAuthority : PlayerRef.None;
            // how many times it had been eaten as it went in: the room has it as a stash's, paid to you,
            // once it's been eaten once more by a stash (GillaItemNet.StashedFor)
            g.eats = i.Net != null ? i.Net.Swallows : 0;
            i.Swallow(GillaItemNet.InStash);
            going.Add(g);
            Sfx.Play(putInSounds, i.transform.position, 0.75f, 0.94f, 1.06f);
            work = 1f;
            dirty = true;
        }
    }

    private int Owing()
    {
        int n = 0;
        for (int i = 0; i < owed.Count; i++) n += owed[i].labels != null ? owed[i].labels.Count : 0;
        foreach (GillaStash s in All)
        {
            if (s == null) continue;
            for (int i = 0; i < s.going.Count; i++) n += s.going[i].labels != null ? s.going[i].labels.Count : 0;
        }
        return n;
    }

    // No more of any one thing than the stash keeps of one (counting what's on its way in).
    private static bool RoomForEach(List<string> labels)
    {
        Dictionary<string, int> n = new Dictionary<string, int>();
        void Count(List<string> ls)
        {
            if (ls == null) return;
            for (int i = 0; i < ls.Count; i++)
            {
                int c;
                n.TryGetValue(ls[i], out c);
                n[ls[i]] = c + 1;
            }
        }
        Count(labels);
        for (int i = 0; i < owed.Count; i++) Count(owed[i].labels);
        foreach (GillaStash s in All)
        {
            if (s == null) continue;
            for (int i = 0; i < s.going.Count; i++) Count(s.going[i].labels);
        }
        foreach (KeyValuePair<string, int> kv in n)
        {
            if (GillaStashSave.CountOf(kv.Key) + kv.Value > GillaStashSave.MostOfOne) return false;
        }
        return true;
    }

    private bool InHopper(GillaItem item)
    {
        return item != null && InSpace(item.transform.position);
    }

    private bool InSpace(Vector3 p)
    {
        if (hopper == null) return false;
        Vector3 l = hopper.InverseTransformPoint(p);
        return Mathf.Abs(l.x) <= 0.5f && Mathf.Abs(l.y) <= 0.5f && Mathf.Abs(l.z) <= 0.5f;
    }

    private void GoDown(float dt)
    {
        for (int n = going.Count - 1; n >= 0; n--)
        {
            Going g = going[n];
            if (g.item == null)
            {
                going.RemoveAt(n);
                continue;
            }
            g.t += dt / GoesDownFor;
            float k = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(g.t));
            Vector3 to = chute != null ? chute.position : transform.position;
            Transform t = g.item.transform;
            t.position = Vector3.Lerp(g.from, to, k);
            t.rotation = Quaternion.Euler(g.spin * g.t) * g.turn;
            t.localScale = g.size * (1f - 0.85f * k * k);
            if (g.t < 1f) continue;
            going.RemoveAt(n);
            GillaItem item = g.item;
            if (OnNetwork(item) && !OfflineForTest)
            {
                Owed o = new Owed();
                o.labels = g.labels;
                o.runner = item.Net.Runner;
                o.item = item;
                o.net = item.Net;
                o.id = item.Net.Object.Id;
                o.me = g.me;
                o.eats = g.eats;
                o.since = Time.unscaledTime;
                item.Stashed();   // out of sight here (the room has it as a stash's already)
                Owe(o);
            }
            else
            {
                item.Recycle();
                Destroy(item.gameObject);
                Keep(g.labels);
            }
        }
        work = Mathf.MoveTowards(work, going.Count > 0 ? 1f : 0f, dt * 2f);
    }

    private void Stored()
    {
        flash = 1f;
        clunkedAt = Time.time;
        Play(storedSound, 0.7f);
        dirty = true;
    }

    // Takes one of what's picked out of the stash and out of the bay. False when it can't.
    public bool Eject()
    {
        if (Time.time < nextEject) return false;
        if (string.IsNullOrEmpty(selected) || GillaStashSave.CountOf(selected) <= 0)
        {
            Say("PICK SOMETHING FIRST", true);
            Play(denySound, 0.7f);
            return false;
        }
        if (TrayFull())
        {
            Say("TAKE WHAT'S OUT FIRST", true);
            Play(denySound, 0.7f);
            return false;
        }
        string label = selected;
        if (!GillaStashSave.Take(label))
        {
            Play(denySound, 0.7f);
            return false;
        }
        string why;
        if (!Spawn(label, out why))
        {
            GillaStashSave.Add(label);
            Say(why, true);
            Play(denySound, 0.7f);
            return false;
        }
        nextEject = Time.time + ejectEvery;
        Play(ejectSound, 0.8f);
        Say(label + " OUT", false);
        if (GillaStashSave.CountOf(label) <= 0) selected = null;
        dirty = true;
        return true;
    }

    private bool TrayFull()
    {
        if (tray == null) return false;
        int n = coming.Count;
        Vector3 at = Ahead();
        for (int i = 0; i < GillaItem.All.Count; i++)
        {
            GillaItem item = GillaItem.All[i];
            if (item == null || item.Gone || item.Swallowed || item.Hand >= 0) continue;
            if (coming.Exists(c => c.item == item)) continue;
            Vector3 p = item.transform.position;
            if ((p - at).sqrMagnitude < 0.3f * 0.3f || (p - tray.position).sqrMagnitude < 0.25f * 0.25f) n++;
        }
        return n >= TrayHolds;
    }

    // Where what comes out ends up: on the floor out of its front.
    private Vector3 Ahead()
    {
        Vector3 from = tray != null ? tray.position : transform.position;
        Vector3 way = Vector3.ProjectOnPlane(transform.forward, Vector3.up);
        if (way.sqrMagnitude < 1e-6f) way = Vector3.forward;
        return from + way.normalized * 0.3f;
    }

    public Vector3 OutOfItsFront
    {
        get { return Ahead(); }
    }

    private bool Spawn(string label, out string why)
    {
        why = null;
        GameObject prefab = PrefabOf(label);
        if (prefab == null)
        {
            why = "IT CAN'T MAKE THAT HERE";
            return false;
        }
        Vector3 at = chute != null ? chute.position : (tray != null ? tray.position : transform.position + Vector3.up);
        if (tray != null) at = Vector3.Lerp(at, tray.position, 0.5f);
        Quaternion turn = Quaternion.LookRotation(transform.right, Vector3.up);
        GillaItem made = null;
        NetworkBootstrap boot = NetworkBootstrap.Instance;
        NetworkRunner runner = boot != null ? boot.Runner : null;
        if (runner != null && runner.IsRunning && !OfflineForTest)
        {
            if (boot.Joining)
            {
                why = "STILL JOINING - TRY AGAIN";
                return false;
            }
            NetworkObject net;
            if (!prefab.TryGetComponent<NetworkObject>(out net))
            {
                why = "THAT DIDN'T WORK";
                return false;
            }
            NetworkObject o = null;
            try
            {
                o = runner.Spawn(net, at, turn, null, (r, s) =>
                {
                    Rigidbody b = s.GetComponent<Rigidbody>();
                    if (b != null) b.isKinematic = true;
                });
            }
            catch (Exception e)
            {
                Debug.LogWarning("[GillaStash] couldn't make " + label + ": " + e.Message);
            }
            if (o == null)
            {
                why = "THAT DIDN'T WORK";
                return false;
            }
            made = o.GetComponent<GillaItem>();
        }
        else
        {
            GameObject go = Instantiate(prefab, at, turn);
            go.name = prefab.name;
            made = go.GetComponent<GillaItem>();
        }
        if (made != null)
        {
            Coming c = new Coming();
            c.item = made;
            c.from = at;
            c.to = Ahead() + Vector3.up * 0.05f;
            c.t = 0f;
            c.seconds = ComesOutFor;
            made.Pinned = true;
            if (made.Body != null) made.Body.isKinematic = true;
            coming.Add(c);
        }
        return true;
    }

    // A thing it won't take is nudged back out of the hopper.
    private void Push(GillaItem item)
    {
        if (item == null || item.Body == null || item.Body.isKinematic) return;
        Vector3 way = Vector3.ProjectOnPlane(transform.forward, Vector3.up).normalized + Vector3.up * 1.2f;
        item.Body.linearVelocity = way * 1.6f;
    }

    private static Bounds WholeOf(GillaItem item)
    {
        bool any = false;
        Bounds b = new Bounds(item.transform.position, Vector3.zero);
        void Add(Bounds x)
        {
            if (!any)
            {
                b = x;
                any = true;
            }
            else
            {
                b.Encapsulate(x);
            }
        }
        foreach (Renderer r in item.GetComponentsInChildren<Renderer>())
        {
            if (r != null && r.enabled) Add(r.bounds);
        }
        return b;
    }

    private static float Reach(Bounds b, Vector3 dir)
    {
        Vector3 e = b.extents;
        return Mathf.Abs(dir.x) * e.x + Mathf.Abs(dir.y) * e.y + Mathf.Abs(dir.z) * e.z;
    }

    private void PushOut(float dt)
    {
        for (int n = coming.Count - 1; n >= 0; n--)
        {
            Coming c = coming[n];
            if (c.item == null || c.item.Gone || c.item.Swallowed)
            {
                coming.RemoveAt(n);
                continue;
            }
            if (c.item.Hand >= 0)
            {
                // Taken from the bay before it was all the way out.
                coming.RemoveAt(n);
                c.item.Pinned = false;
                continue;
            }
            c.t += dt / Mathf.Max(0.05f, c.seconds);
            float k = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(c.t));
            Vector3 way = (c.to - c.from);
            Bounds b = WholeOf(c.item);
            float lift = way.sqrMagnitude > 1e-6f ? Reach(b, Vector3.up) * 0.5f : 0f;
            c.item.transform.position = Vector3.Lerp(c.from, c.to + Vector3.up * lift, k);
            if (c.t < 1f) continue;
            coming.RemoveAt(n);
            LetGo(c, true);
        }
    }

    // The stash nearest a point (null: none).
    private static GillaStash NearestTo(Vector3 at)
    {
        GillaStash best = null;
        float bestD = float.MaxValue;
        foreach (GillaStash s in All)
        {
            if (s == null) continue;
            float d = (s.transform.position - at).sqrMagnitude;
            if (d < bestD)
            {
                bestD = d;
                best = s;
            }
        }
        return best;
    }

    private void LetGo(Coming c, bool pop)
    {
        GillaItem item = c.item;
        if (item == null) return;
        item.Pinned = false;
        // out of the bay: it's fresh from here (lost from here, lying untouched from now)
        if (item.Net != null) item.Net.ThrownHere();
        if (item.Body != null && item.Mine)
        {
            item.Body.isKinematic = false;
            item.Body.WakeUp();
            if (pop)
            {
                Vector3 way = Vector3.ProjectOnPlane(transform.forward, Vector3.up).normalized;
                item.Body.linearVelocity = way * 0.5f + Vector3.down * 0.2f;
            }
        }
    }

    // What's kept, by label, in the order it was first kept.
    private static List<string> Kinds()
    {
        List<string> labels = new List<string>();
        IReadOnlyList<(string label, int count)> items = GillaStashSave.Items;
        for (int i = 0; i < items.Count; i++)
        {
            if (items[i].count > 0) labels.Add(items[i].label);
        }
        return labels;
    }

    private int Pages
    {
        get { return Mathf.Max(1, (Kinds().Count + PerPage - 1) / PerPage); }
    }

    // Keeps the page and the pick to what there is; remakes the tiles when that's changed.
    private void Fix()
    {
        List<string> kinds = Kinds();
        int pages = Mathf.Max(1, (kinds.Count + PerPage - 1) / PerPage);
        if (page >= pages) page = pages - 1;
        if (page < 0) page = 0;
        if (selected != null && !kinds.Contains(selected)) selected = null;
        if (page != shownPage || kinds.Count != shownCount || TilesWrong(kinds))
        {
            shownPage = page;
            shownCount = kinds.Count;
            MakeTiles();
            dirty = true;
        }
    }

    private bool TilesWrong(List<string> kinds)
    {
        int first = page * PerPage;
        int n = Mathf.Clamp(kinds.Count - first, 0, PerPage);
        if (tiles.Count != n) return true;
        for (int i = 0; i < n; i++)
        {
            if (tiles[i].label != kinds[first + i]) return true;
        }
        return false;
    }

    private void MakeTiles()
    {
        for (int i = 0; i < tiles.Count; i++)
        {
            if (tiles[i].root != null) Destroy(tiles[i].root);
        }
        tiles.Clear();
        List<string> kinds = Kinds();
        int first = page * PerPage;
        for (int i = 0; i < PerPage && first + i < kinds.Count; i++)
        {
            tiles.Add(MakeTile(i, kinds[first + i]));
        }
    }

    private Tile MakeTile(int i, string label)
    {
        Tile t = new Tile();
        t.label = label;
        t.pop = 0f;
        t.k = 0f;
        if (tileRoot == null || screen == null) return t;
        t.root = new GameObject("Tile " + label);
        t.root.transform.SetParent(tileRoot, false);
        GameObject prefab = PrefabOf(label);
        if (prefab != null)
        {
            t.model = Looks(prefab);
            if (t.model != null)
            {
                // Made at the origin, unturned: its renderers' bounds are its own. Scaled to sit in its
                // tile, its middle on the tile's.
                Bounds b = new Bounds(Vector3.zero, Vector3.zero);
                bool any = false;
                foreach (Renderer r in t.model.GetComponentsInChildren<Renderer>())
                {
                    if (!any)
                    {
                        b = r.bounds;
                        any = true;
                    }
                    else
                    {
                        b.Encapsulate(r.bounds);
                    }
                }
                Vector2 size = Size;
                float room = Mathf.Min(size.x * (TileW - 16) / W, size.y * (ModelH - 6) / H);
                float biggest = any ? Mathf.Max(b.size.x, Mathf.Max(b.size.y, b.size.z)) : 0.1f;
                float s = biggest > 1e-4f ? room / biggest : 1f;
                GameObject holder = new GameObject("Model");
                holder.transform.SetParent(t.root.transform, false);
                t.model.transform.SetParent(holder.transform, false);
                t.model.transform.localPosition = any ? -b.center : Vector3.zero;
                holder.transform.localScale = Vector3.one * s;
            }
        }
        t.root.transform.position = ModelAt(i);
        return t;
    }

    // A thing's look, for its tile: its meshes and materials, nothing else of it.
    private static GameObject Looks(GameObject prefab)
    {
        GameObject root = new GameObject(prefab.name + " (look)");
        Transform top = prefab.transform;
        void Copy(Transform from, Mesh mesh, Material[] mats, Transform under)
        {
            GameObject go = new GameObject(from.name);
            go.transform.SetParent(under, false);
            Matrix4x4 m = top.worldToLocalMatrix * from.localToWorldMatrix;
            go.transform.localPosition = m.MultiplyPoint3x4(Vector3.zero);
            go.transform.localRotation = Quaternion.Inverse(top.rotation) * from.rotation;
            go.transform.localScale = Vector3.Scale(from.lossyScale, new Vector3(1f / Mathf.Max(1e-4f, top.lossyScale.x), 1f / Mathf.Max(1e-4f, top.lossyScale.y), 1f / Mathf.Max(1e-4f, top.lossyScale.z)));
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            MeshRenderer r = go.AddComponent<MeshRenderer>();
            r.sharedMaterials = mats;
            r.shadowCastingMode = ShadowCastingMode.Off;
            r.receiveShadows = false;
        }
        foreach (MeshFilter mf in prefab.GetComponentsInChildren<MeshFilter>(true))
        {
            MeshRenderer mr = mf.GetComponent<MeshRenderer>();
            if (mf.sharedMesh == null || mr == null) continue;
            Copy(mf.transform, mf.sharedMesh, mr.sharedMaterials, root.transform);
        }
        return root;
    }

    private void ShowTiles(float dt)
    {
        bool on = awake > 0.5f;
        for (int i = 0; i < tiles.Count; i++)
        {
            Tile t = tiles[i];
            if (t.root == null) continue;
            if (t.root.activeSelf != on) t.root.SetActive(on);
            if (!on) continue;
            bool sel = t.label == selected;
            bool hov = hovered == "tile:" + i;
            Spring(ref t.k, ref t.kV, sel ? 1f : (hov ? 0.4f : 0f), 18f, 0.55f, dt);
            Vector2 leanTo = hov ? new Vector2(Mathf.Sin(Time.time * 2f), Mathf.Cos(Time.time * 1.7f)) * 6f : Vector2.zero;
            Spring2(ref t.lean, ref t.leanV, leanTo, 9f, 0.6f, dt);
            if (t.pop < 1f) dirty = true;   // its box grows in with it
            t.pop = Mathf.Min(1f, t.pop + dt * 3f);
            float grow = Elastic(t.pop) * (1f + 0.25f * t.k);
            t.root.transform.position = ModelAt(i) - (screen != null ? screen.transform.forward : Vector3.zero) * (0.02f * t.k);
            Quaternion face = screen != null ? Quaternion.LookRotation(-screen.transform.forward, screen.transform.up) : Quaternion.identity;
            t.root.transform.rotation = face * Quaternion.Euler(t.lean.y, Time.time * (sel ? 60f : 20f) + i * 37f, t.lean.x);
            t.root.transform.localScale = Vector3.one * Mathf.Max(0.001f, grow);
        }
    }

    // A tile's model's place: over its tile, above its name, out from the screen.
    private Vector3 ModelAt(int i)
    {
        RectInt r = TileRect(i);
        Vector2 middle = new Vector2(r.x + r.width * 0.5f, r.y + 4 + ModelH * 0.5f);
        Vector3 local = ToLocal(middle);
        if (screen == null) return transform.position;
        return screen.transform.TransformPoint(local) - screen.transform.forward * 0.035f;
    }

    // What pokes its screen: your index fingertips (VR); with no headset, also your hands (GorillaSim's click
    // mode puts the nearer one on what's clicked) and the mouse, as GillaBoltShop has it. A tile or a page
    // arrow acts as it's poked; the button acts while it's held.
    private void Touch(float dt)
    {
        if (screen == null) return;
        int tips = fingertips != null ? fingertips.Length : 0;
        int deskL = tips;
        int deskR = tips + 1;
        int mouse = tips + 2;
        if (down.Length != tips + 3)
        {
            down = new bool[tips + 3];
            downOn = new string[tips + 3];
        }
        string hover = null;
        bool holding = false;
        bool desk = !XRSettings.isDeviceActive;
        bool mouseOn = desk && Mouse.current != null && Camera.main != null && !GillaFreecam.On;

        // The mouse first: while it's down on the screen, the desktop hands it moves there don't count twice.
        bool mouseOnScreen = false;
        if (mouseOn)
        {
            Ray ray = Camera.main.ScreenPointToRay(Mouse.current.position.ReadValue());
            Plane plane = new Plane(-screen.transform.forward, screen.transform.position);
            bool pressed = Mouse.current.leftButton.isPressed;
            float enter;
            string thing = null;
            if (plane.Raycast(ray, out enter) && enter < 6f)
            {
                Vector3 point = ray.GetPoint(enter);
                Vector3 local = screen.transform.InverseTransformPoint(point);
                if (Mathf.Abs(local.x) <= 0.5f && Mathf.Abs(local.y) <= 0.5f)
                {
                    mouseOnScreen = true;
                    thing = Hit(ToPixel(local));
                    if (thing != null)
                    {
                        hover = thing;
                        overAt = point;
                    }
                }
            }
            Poke(mouse, pressed && mouseOnScreen, pressed && !mouseDown, thing, dt, ref holding);
            mouseDown = pressed;
        }
        else
        {
            mouseDown = false;
            Poke(mouse, false, false, null, dt, ref holding);
        }

        for (int f = 0; f < tips + 2; f++)
        {
            Transform tipT = null;
            float deepest = 0.05f;
            if (f < tips)
            {
                tipT = fingertips[f];
                if (tipT != null && !tipT.gameObject.activeInHierarchy) tipT = null;
            }
            else if (desk && !(mouseOnScreen && mouseDown))
            {
                GorillaLocomotion.Player gt = GorillaLocomotion.Player.Instance;
                if (gt != null) tipT = f == deskL ? gt.leftHandTransform : gt.rightHandTransform;
                deepest = DeskDepth;
            }
            if (tipT == null)
            {
                Poke(f, false, false, null, dt, ref holding);
                continue;
            }
            Vector3 local = screen.transform.InverseTransformPoint(tipT.position);
            float front = -local.z * Mathf.Abs(screen.transform.lossyScale.z);
            bool over = Mathf.Abs(local.x) <= 0.5f && Mathf.Abs(local.y) <= 0.5f;
            bool touching = over && front <= TouchDepth && front > -deepest;
            bool near = over && front <= HoverDepth && front > -deepest;
            string thing = over ? Hit(ToPixel(local)) : null;
            if (near && thing != null && hover == null)
            {
                hover = thing;
                overAt = tipT.position;
            }
            Poke(f, touching, touching && !down[f], thing, dt, ref holding);
        }
        if (!holding && holdFill > 0f)
        {
            holdFill = Mathf.MoveTowards(holdFill, 0f, dt * 3f);
            if (holdFill <= 0f) pressedThing = null;
            dirty = true;
        }
        if (hover != hovered)
        {
            if (hover != null && hover.StartsWith("tile:", StringComparison.Ordinal)) Play(hoverSound, 0.25f);
            hovered = hover;
            dirty = true;
        }
    }

    // One poker (a fingertip, a desktop hand, the mouse): touching now or not, just come down or not, on what.
    private void Poke(int p, bool touching, bool came, string thing, float dt, ref bool holding)
    {
        if (p < 0 || p >= down.Length) return;
        if (!touching)
        {
            down[p] = false;
            downOn[p] = null;
            return;
        }
        if (came || !down[p])
        {
            down[p] = true;
            downOn[p] = thing;
            // Something else already pressing it (the mouse and the hand it moves there): once.
            bool already = false;
            for (int q = 0; q < down.Length; q++)
            {
                if (q != p && down[q] && downOn[q] == thing) already = true;
            }
            if (thing != null && !already) Press(thing, Finger(p));
        }
        if (down[p] && downOn[p] == "button" && thing == "button" && !holding)
        {
            holding = true;
            Hold(dt, Finger(p));
        }
    }

    // A fingertip's hand for its buzz (0 left, 1 right); the desktop's pokers have none.
    private int Finger(int p)
    {
        int tips = fingertips != null ? fingertips.Length : 0;
        return p < tips ? p : -1;
    }

    private string Hit(Vector2Int at)
    {
        for (int i = 0; i < tiles.Count; i++)
        {
            if (Inside(TileRect(i), at)) return "tile:" + i;
        }
        if (Pages > 1)
        {
            if (Inside(PrevRect, at)) return "prev";
            if (Inside(NextRect, at)) return "next";
        }
        if (Inside(ButtonRect, at) || Inside(BarRect, at)) return "button";
        return null;
    }

    private void Press(string thing, int finger)
    {
        pressFlash = 1f;
        dirty = true;
        Buzz(finger, 0.3f, 0.04f);
        if (thing.StartsWith("tile:", StringComparison.Ordinal))
        {
            int i;
            if (int.TryParse(thing.Substring(5), out i)) Pick(page * PerPage + i);
            Play(clickSound, 0.5f);
            return;
        }
        if (thing == "prev")
        {
            Turn(-1);
            Play(clickSound, 0.5f);
            return;
        }
        if (thing == "next")
        {
            Turn(1);
            Play(clickSound, 0.5f);
            return;
        }
        if (thing == "button")
        {
            pressedThing = thing;
            if (string.IsNullOrEmpty(selected))
            {
                Say("PICK SOMETHING FIRST", true);
                Play(denySound, 0.6f);
                return;
            }
            Play(fillSound, 0.5f);
        }
    }

    // Picks the i-th kind of thing kept (over all pages).
    public void Pick(int i)
    {
        List<string> kinds = Kinds();
        if (i < 0 || i >= kinds.Count) return;
        selected = kinds[i];
        page = i / PerPage;
        banner = null;
        dirty = true;
    }

    public void PickLabel(string label)
    {
        List<string> kinds = Kinds();
        int i = kinds.IndexOf(label);
        if (i >= 0) Pick(i);
    }

    public void Turn(int by)
    {
        int pages = Pages;
        page = ((page + by) % pages + pages) % pages;
        dirty = true;
    }

    // The button held: it fills, then takes one out (and another every ejectEvery while it's held).
    private void Hold(float dt, int finger)
    {
        if (string.IsNullOrEmpty(selected)) return;
        if (holdFill < 1f)
        {
            holdFill = Mathf.Min(1f, holdFill + dt / HoldFor);
            dirty = true;
            if (holdFill >= 1f)
            {
                if (Eject()) Buzz(finger, 0.6f, 0.08f);
                else holdFill = 0f;
            }
            return;
        }
        if (Time.time >= nextEject)
        {
            if (Eject()) Buzz(finger, 0.6f, 0.08f);
            else holdFill = 0f;
        }
    }

    private void Say(string s, bool bad)
    {
        banner = s;
        bannerBad = bad;
        bannerUntil = Time.time + 2.5f;
        if (bad) deniedAt = Time.time;
        dirty = true;
    }

    private void Play(AudioClip clip, float volume)
    {
        if (clip == null) return;
        Vector3 at = screen != null ? screen.transform.position : transform.position;
        Sfx.Play(new AudioClip[] { clip }, at, volume, 0.97f, 1.03f);
    }

    private static void Buzz(int finger, float strength, float seconds)
    {
        if (finger < 0) return;
        UnityEngine.XR.InputDevice d = InputDevices.GetDeviceAtXRNode(finger == 0 ? XRNode.LeftHand : XRNode.RightHand);
        if (d.isValid) d.SendHapticImpulse(0, strength, seconds);
    }

    // Its lamp: dim while it's on, bright as it keeps something, red as it says no, amber as one comes out.
    private void Lamps(float dt)
    {
        if (body == null || lampBlock == null) return;
        Material[] mats = body.sharedMaterials;
        if (lampSlot < 0 || mats == null || lampSlot >= mats.Length) return;
        Color target;
        if (Time.time - deniedAt < 0.6f) target = new Color(1f, 0.15f, 0.1f);
        else if (Time.time - clunkedAt < 0.6f || work > 0.5f) target = new Color(0.3f, 1f, 0.6f);
        else if (coming.Count > 0 || holdFill > 0f) target = new Color(1f, 0.7f, 0.2f);
        else target = awake > 0.5f ? new Color(0.1f, 0.45f, 0.25f) : new Color(0.03f, 0.08f, 0.05f);
        Color was = lampColour;
        lampColour = Color.Lerp(lampColour, target, 1f - Mathf.Exp(-dt * 10f));
        if ((was - lampColour).maxColorComponent < 0.002f) return;
        body.GetPropertyBlock(lampBlock, lampSlot);
        lampBlock.SetColor(BaseColor, lampColour);
        lampBlock.SetColor(ColorId, lampColour);
        body.SetPropertyBlock(lampBlock, lampSlot);
    }

    private static void Spring(ref float p, ref float v, float target, float w, float z, float dt)
    {
        float a = w * w * (target - p) - 2f * z * w * v;
        v += a * dt;
        p += v * dt;
    }

    private static void Spring2(ref Vector2 p, ref Vector2 v, Vector2 target, float w, float z, float dt)
    {
        Vector2 a = w * w * (target - p) - 2f * z * w * v;
        v += a * dt;
        p += v * dt;
    }

    private static float Elastic(float k)
    {
        k = Mathf.Clamp01(k);
        if (k >= 1f) return 1f;
        return Mathf.Pow(2f, -10f * k) * Mathf.Sin((k * 10f - 0.75f) * (2f * Mathf.PI / 3f)) + 1f;
    }

    private void Draw()
    {
        dirty = false;
        drawnAt = Time.time;
        if (px == null || tex == null) return;
        GillaBoardLook.Clear(px, W, H);
        if (awake >= 1f)
        {
            DrawUi();
        }
        else
        {
            // Asleep: its name, dark; booting, the board wipes down over it.
            Text(title, W / 2, H / 2 - 12, "STASH", new Color32[] { Dark, Dark }, 3, true);
            if (awake > 0f)
            {
                int top = Mathf.RoundToInt(Mathf.SmoothStep(0f, 1f, awake) * H);
                DrawUi();
                for (int y = top; y < H; y++)
                {
                    Color32 c = (y & 1) == 0 ? Black : Scan;
                    int row = (H - 1 - y) * W;
                    for (int x = 0; x < W; x++) px[row + x] = c;
                }
                FillRect(new RectInt(0, Mathf.Min(top, H - 2), W, 2), Line);
            }
        }
        tex.SetPixels32(px);
        tex.Apply(false);
        if (screen != null)
        {
            if (block == null) block = new MaterialPropertyBlock();   // also after a script reload during Play
            screen.GetPropertyBlock(block);
            block.SetTexture(BaseMap, tex);
            block.SetTexture(MainTex, tex);
            block.SetColor(BaseColor, Color.white);
            block.SetColor(ColorId, Color.white);
            screen.SetPropertyBlock(block);
        }
    }

    private void DrawUi()
    {
        GillaBoardLook.Frame(px, W, H, 3);

        // The top: STASH, whose it is, the pages (when there's more than one), and how full it is.
        Text(title, 12, 10, "STASH", Picked, 2, false);
        int tw = Measure(title, "STASH", 2);
        Text(text, 12 + tw + 10, 16, "YOURS ALONE, KEPT FOR NEXT TIME", DimText, 1, false);
        int pages = Pages;
        if (pages > 1)
        {
            bool prevHot = hovered == "prev";
            bool nextHot = hovered == "next";
            if (pressFlash > 0f && pressedThing == "prev") FillRect(PrevRect, Dim);
            else if (prevHot) FillRect(PrevRect, Dark);
            if (pressFlash > 0f && pressedThing == "next") FillRect(NextRect, Dim);
            else if (nextHot) FillRect(NextRect, Dark);
            Outline(PrevRect, prevHot ? Bright : Line);
            Outline(NextRect, nextHot ? Bright : Line);
            Text(text, PrevRect.x + PrevRect.width / 2, PrevRect.y + 5, "<", prevHot ? Picked : Plain, 1, true);
            Text(text, NextRect.x + NextRect.width / 2, NextRect.y + 5, ">", nextHot ? Picked : Plain, 1, true);
            Text(text, PageRect.x + PageRect.width / 2, PageRect.y + 5, (page + 1) + " OF " + pages, Plain, 1, true);
        }
        string count = GillaStashSave.Count + "/" + GillaStashSave.Most;
        int cw = Measure(text, count, 2);
        Text(text, W - 12 - cw, 10, count, GillaStashSave.Fits(1) ? Picked : Warning, 2, false);
        GillaBoardLook.Rule(px, W, H, 10, W - 11, 34);

        // The tiles: one for each kind of thing kept.
        List<string> kinds = Kinds();
        if (kinds.Count == 0)
        {
            int cx = GridX + (Cols * (TileW + GapX) - GapX) / 2;
            Text(text, cx, 120, OwedCount > 0 || going.Count > 0 ? "KEEPING..." : "NOTHING KEPT YET", Plain, 1, true);
            Text(text, cx, 134, "DROP THINGS IN THE TOP", DimText, 1, true);
        }
        for (int i = 0; i < tiles.Count; i++) DrawTile(i);

        // What's picked: its name, how many you have, what a recycler pays for one.
        Outline(InfoRect, Line);
        int ix = InfoRect.x + 7;
        int iy = InfoRect.y + 7;
        int iw = InfoRect.width - 14;
        bool picked = !string.IsNullOrEmpty(selected) && GillaStashSave.CountOf(selected) > 0;
        if (picked)
        {
            foreach (string l in WrapAll(selected, iw, title, 2, 2))
            {
                Text(title, ix, iy, l, Picked, 2, false);
                iy += 18;
            }
            iy += 3;
            Text(text, ix, iy, "YOU HAVE " + GillaStashSave.CountOf(selected), Plain, 1, false);
            iy += 22;
            Text(text, ix, iy, "RECYCLES FOR", DimText, 1, false);
            iy += 13;
            BoltIcon(ix, iy + 1, 2);
            Text(text, ix + 20, iy, RecyclesFor(selected).ToString("N0"), BoltText, 2, false);
        }
        else
        {
            Text(title, ix, iy, "PICK ONE", DimText, 2, false);
            iy += 24;
            string help = kinds.Count > 0 ? "POKE A TILE TO PICK WHAT COMES OUT" : "WHAT YOU DROP IN THE TOP IS KEPT HERE FOR YOU";
            foreach (string l in WrapAll(help, iw, text, 1, 4))
            {
                Text(text, ix, iy, l, DimText, 1, false);
                iy += 11;
            }
        }

        // The hold bar, and EJECT.
        Outline(BarRect, picked ? Dim : Dark);
        if (picked && holdFill > 0f)
        {
            FillRect(new RectInt(BarRect.x + 1, BarRect.y + 1, Mathf.RoundToInt(Mathf.Clamp01(holdFill) * (BarRect.width - 2)), BarRect.height - 2), Bright);
        }
        bool hot = hovered == "button";
        if (picked && (hot || holdFill > 0f)) FillRect(new RectInt(ButtonRect.x + 1, ButtonRect.y + 1, ButtonRect.width - 2, ButtonRect.height - 2), Dark);
        Outline(ButtonRect, picked ? (hot ? Bright : Line) : Grey);
        Outline(new RectInt(ButtonRect.x + 2, ButtonRect.y + 2, ButtonRect.width - 4, ButtonRect.height - 4), picked ? Dim : Dark);
        int bx = ButtonRect.x + ButtonRect.width / 2;
        Text(title, bx, ButtonRect.y + 6, "EJECT", picked ? Picked : DarkText, 3, true);
        Text(text, bx, ButtonRect.y + 33, "HOLD", picked ? Plain : DarkText, 1, true);
        Text(text, bx, ButtonRect.y + 43, "PUTS IT OUT FRONT", picked ? DimText : DarkText, 1, true);

        // What it says.
        if (banner != null)
        {
            Text(text, BannerRect.x + BannerRect.width / 2, BannerRect.y + 2, Fit(banner, BannerRect.width, 1), bannerBad ? Warning : Plain, 1, true);
        }
    }

    // What a recycler pays for one of these (its item's bolts).
    private static int RecyclesFor(string label)
    {
        GameObject p = PrefabOf(label);
        GillaItem gi = p != null ? p.GetComponent<GillaItem>() : null;
        return gi != null && gi.recycles ? Mathf.Max(0, gi.coins) : 0;
    }

    private static Color32[] About(string label)
    {
        GameObject p = PrefabOf(label);
        return p != null ? Plain : DimText;
    }

    private void DrawTile(int i)
    {
        Tile t = tiles[i];
        RectInt r = TileRect(i);
        bool sel = t.label == selected;
        bool hov = hovered == "tile:" + i;
        if (pressFlash > 0f && pressedThing == "tile:" + i) FillRect(new RectInt(r.x + 1, r.y + 1, r.width - 2, r.height - 2), Dark);
        TileOutline(r, Elastic(t.pop), sel, hov);
        int cx = r.x + r.width / 2;
        if (t.model == null) Text(text, cx, r.y + 4 + ModelH / 2 - 3, "?", DimText, 1, true);
        // Its name, and how many are kept.
        Text(text, cx, r.y + ModelH + 8, Fit(t.label, r.width - 6, 1), sel ? Picked : About(t.label), 1, true);
        string n = "x" + GillaStashSave.CountOf(t.label);
        int tagW = Measure(text, n, 1) + 10;
        RectInt tag = new RectInt(cx - tagW / 2, r.y + ModelH + 20, tagW, 13);
        Outline(tag, sel ? CountTagPicked : CountTag);
        Text(text, cx, tag.y + 3, n, sel ? Picked : Plain, 1, true);
    }

    private void TileOutline(RectInt r, float k, bool sel, bool hover)
    {
        Color32 c = sel ? Bright : (hover ? Line : Dim);
        int hw = Mathf.RoundToInt(r.width * 0.5f * Mathf.Clamp01(k));
        int hh = Mathf.RoundToInt(r.height * 0.5f * Mathf.Clamp01(k));
        int bw = hw * 2;
        int bh = hh * 2;
        if (bw <= 1 || bh <= 1) return;
        RectInt box = new RectInt(r.x + r.width / 2 - hw, r.y + r.height / 2 - hh, bw, bh);
        Outline(box, c);
        if (sel)
        {
            // The picked one's outline is thicker and brighter.
            Outline(new RectInt(box.x + 1, box.y + 1, box.width - 2, box.height - 2), Bright);
            Outline(new RectInt(box.x + 2, box.y + 2, box.width - 4, box.height - 4), Line);
        }
    }

    // Word-wrapped to this width (at most this many lines; the last cut to fit).
    private List<string> WrapAll(string s, int width, ScreenFont font, int scale, int most)
    {
        List<string> lines = new List<string>();
        if (string.IsNullOrEmpty(s)) return lines;
        string cur = "";
        foreach (string w in s.Split(' '))
        {
            string tryLine = cur.Length == 0 ? w : cur + " " + w;
            if (cur.Length > 0 && Measure(font, tryLine, scale) > width)
            {
                lines.Add(cur);
                cur = w;
            }
            else
            {
                cur = tryLine;
            }
        }
        if (cur.Length > 0) lines.Add(cur);
        if (lines.Count > most) lines.RemoveRange(most, lines.Count - most);
        for (int i = 0; i < lines.Count; i++)
        {
            while (lines[i].Length >= 2 && Measure(font, lines[i], scale) > width) lines[i] = lines[i].Substring(0, lines[i].Length - 1);
        }
        return lines;
    }

    private static int Measure(ScreenFont font, string s, int scale)
    {
        if (string.IsNullOrEmpty(s)) return 0;
        if (font != null) return font.Measure(s, scale);
        return PixelFont.Measure(s, scale);
    }

    private List<string> Wrap(string s, int width)
    {
        List<string> lines = new List<string>();
        if (string.IsNullOrEmpty(s)) return lines;
        string[] words = s.Split(' ');
        string line = "";
        for (int i = 0; i < words.Length; i++)
        {
            string tryLine = line.Length == 0 ? words[i] : line + " " + words[i];
            int w = Measure(text, tryLine, 1);
            if (w > width && line.Length > 0)
            {
                lines.Add(line);
                line = words[i];
            }
            else
            {
                line = tryLine;
            }
        }
        if (line.Length > 0) lines.Add(line);
        return lines;
    }

    private string Fit(string s, int width, int scale)
    {
        if (string.IsNullOrEmpty(s)) return s;
        if (Measure(text, s, scale) <= width) return s;
        string t = s;
        while (t.Length > 1 && Measure(text, t + ".", scale) > width) t = t.Substring(0, t.Length - 1);
        return t + ".";
    }

    private void BoltIcon(int x, int y, int scale)
    {
        string[] rows = { "..###..", ".#####.", "##LLL##", "#LL.LL#", "##LLL##", ".#####.", "..###.." };
        Color32 edge = C(150, 160, 170);
        Color32 face = C(215, 225, 232);
        for (int row = 0; row < rows.Length; row++)
        {
            for (int i = 0; i < rows[row].Length; i++)
            {
                char ch = rows[row][i];
                if (ch == '.') continue;
                FillRect(new RectInt(x + i * scale, y + row * scale, scale, scale), ch == '#' ? edge : face);
            }
        }
    }

    private void Text(ScreenFont font, int x, int y, string s, Color32[] colours, int scale, bool centred)
    {
        if (string.IsNullOrEmpty(s) || px == null) return;
        if (font == null)
        {
            int w = PixelFont.Measure(s, scale);
            PixelFont.Draw(px, W, H, centred ? x - w / 2 : x, y, s, colours[0], scale);
            return;
        }
        ScreenFont.Style style = new ScreenFont.Style { scale = scale, colours = colours };
        if (centred) font.DrawCentred(px, W, H, x, y, s, style);
        else font.Draw(px, W, H, x, y, s, style);
    }

    private void Set(int x, int y, Color32 c)
    {
        if (x < 0 || y < 0 || x >= W || y >= H) return;
        px[x + (H - 1 - y) * W] = c;
    }

    private void FillRect(RectInt r, Color32 c)
    {
        for (int y = r.yMin; y < r.yMax; y++)
        {
            for (int x = r.xMin; x < r.xMax; x++) Set(x, y, c);
        }
    }

    private void Outline(RectInt r, Color32 c)
    {
        for (int x = r.xMin; x < r.xMax; x++)
        {
            Set(x, r.yMin, c);
            Set(x, r.yMax - 1, c);
        }
        for (int y = r.yMin; y < r.yMax; y++)
        {
            Set(r.xMin, y, c);
            Set(r.xMax - 1, y, c);
        }
    }

    // A tile's box, by its place on the page (left to right, top row first).
    private static RectInt TileRect(int i)
    {
        int slot = i % PerPage;
        return new RectInt(GridX + (slot % Cols) * (TileW + GapX), GridY + (slot / Cols) * (TileH + GapY), TileW, TileH);
    }

    private static bool Inside(RectInt r, Vector2Int p)
    {
        return p.x >= r.xMin && p.x < r.xMax && p.y >= r.yMin && p.y < r.yMax;
    }

    // The screen's size (m).
    private Vector2 Size
    {
        get
        {
            if (screen == null) return new Vector2(0.6f, 0.29f);
            Vector3 s = screen.transform.lossyScale;
            return new Vector2(Mathf.Abs(s.x), Mathf.Abs(s.y));
        }
    }

    // Quad space (x, y in -0.5..0.5, front -Z) to the screen's pixels (from its top left), and back.
    private Vector2Int ToPixel(Vector3 local)
    {
        return new Vector2Int(Mathf.FloorToInt((local.x + 0.5f) * W), Mathf.FloorToInt((0.5f - local.y) * H));
    }

    private Vector3 ToLocal(Vector2 p)
    {
        return new Vector3(p.x / W - 0.5f, 0.5f - p.y / H, 0f);
    }

    public string Selected
    {
        get { return selected; }
    }

    public string Banner
    {
        get { return banner; }
    }

    public bool IsOn
    {
        get { return awake > 0.5f; }
    }

    public int Page
    {
        get { return page; }
    }

    public int TileCount
    {
        get { return tiles.Count; }
    }

    // Where a tile's middle is on the screen (world), for a finger to poke.
    public Vector3 TileAt(int i)
    {
        RectInt r = TileRect(i);
        Vector3 local = ToLocal(new Vector2(r.x + r.width * 0.5f, r.y + r.height * 0.5f));
        return screen != null ? screen.transform.TransformPoint(local) : transform.position;
    }

    public Vector3 ButtonAt
    {
        get
        {
            Vector3 local = ToLocal(new Vector2(ButtonRect.x + ButtonRect.width * 0.5f, ButtonRect.y + ButtonRect.height * 0.5f));
            return screen != null ? screen.transform.TransformPoint(local) : transform.position;
        }
    }

    public int GoingIn
    {
        get { return going.Count; }
    }

    public int ComingOut
    {
        get { return coming.Count; }
    }

    public GameObject ModelOf(int i)
    {
        return i >= 0 && i < tiles.Count ? tiles[i].model : null;
    }
}
