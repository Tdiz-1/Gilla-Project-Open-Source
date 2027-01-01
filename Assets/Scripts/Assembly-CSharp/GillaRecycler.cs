// ORIGINAL PROJECT ATTRIBUTION
// Project made by Tdiz (https://github.com/Tdiz-1). This notice must not be removed.
// Please preserve the original developer credits and attribution.
// This project contains substantial restoration, development,
// optimization, and implementation work by the credited developer.
// Future modifications and contributions should retain existing
// attribution and acknowledge the original work.

// Rebuilt from the decompiled build (IL2CPP ISIL), not the original source.
// The recycler: what's thrown in its mouth (or lands on its lip) is pulled down between its rollers and
// paid for in bolts (PlayFab bolts, through Coins.AddBolts).
//
// TUNING WHAT IT PAYS: the recycler holds no price table of its own. A thing pays its own GillaItem.coins
// (the `coins` field on that item's prefab, default 5 in GillaItem.cs; a backpack adds its contents' bolts,
// GillaBackpack.cs). GillaBoltShop.SellBack (shop price x SellsBack 0.35) is only what the shop *says* a
// recycler pays back; nothing in this project copies it onto GillaItem.coins.
// The "PAYS IN BOLTS" list on its screen is GillaItemDirector.Prices() (only what it shows, not what it pays).
//
// An item that's live in a room is "held": its bolts are paid only once the room has been sure for a while
// that it's gone (ConfirmPaid, run by a small hidden HeldWatcher). Bodies and torn parts are eaten too
// (GillaRecycler.Bodies.cs) but are worth no bolts.
using System.Collections.Generic;
using System.Linq;
using Fusion;
using UnityEngine;

[ExecuteAlways]
public partial class GillaRecycler : MonoBehaviour
{
    private class Going
    {
        public GillaItem item;
        public float t;
        public Vector3 from;
        public Vector3 size;
        public Vector3 spin;
        public Quaternion turn;
        public bool moves;
    }

    private class Eaten
    {
        public GillaCorpse body;
        public int part;
        public Transform thing;
        public float t;
        public float takes;
        public Vector3 from;
        public Vector3 size;
        public Vector3 spin;
        public Quaternion turn;
    }

    // A live item's bolts, waiting till the room is sure it's gone (ConfirmPaid).
    private class Paying
    {
        public string label;
        public int coins;
        public NetworkRunner runner;
        public int fromTick;
        public GillaItemNet net;
        public int eats;
        public GillaRecycler from;
    }

    // Runs ConfirmPaid every frame, recycler or not (made by Hold, kept across scenes).
    private class HeldWatcher : MonoBehaviour
    {
        private void Update()
        {
            ConfirmPaid();
        }
    }

    [Header("Parts (GillaSetup.Recycler builds them)")]
    [Tooltip("The screen: a quad, its front -Z, scaled to the screen's size.")]
    public Renderer screen;
    [Tooltip("The space in its mouth that swallows what goes in: a box, this transform's scale its size.")]
    public Transform mouth;
    [Tooltip("The space over its lip, sloping into its mouth: what lands on it goes in too (a box, as Mouth).")]
    public Transform lip;
    [Tooltip("Where what it swallows is pulled down to: between the rollers' tops.")]
    public Transform nip;
    [Tooltip("The way its front faces, in its own frame (its model's forward).")]
    public Vector3 front = Vector3.forward;
    [Tooltip("What turns in its mouth (the two rollers, the back wall's gears), each round its axis (in its own frame) at its rate, for one of a roller's turns.")]
    public Transform[] spinners = new Transform[0];
    public Vector3[] axes = new Vector3[0];
    public float[] rates = new float[0];
    [Tooltip("Its body, and which of its materials is its lamps' (the beacon's and the panel's).")]
    public Renderer body;
    public int lampSlot = -1;
    [Tooltip("The beacon's light, on while it works.")]
    public Light beacon;
    [Tooltip("Assets/Gilla/Fonts: the title's (PixelOperatorHB8), everything else's (GillaLCD).")]
    public TextAsset titleFont;
    [Tooltip("Assets/Gilla/Fonts: the title's (PixelOperatorHB8), everything else's (GillaLCD).")]
    public TextAsset textFont;
    [Tooltip("It boots when your head comes this close (m), and goes dark past WakeRange + 2.")]
    public float wakeRange = 6f;
    [Tooltip("The rollers' turn idling and working (degrees a second).")]
    public float idleSpeed = 30f;
    [Tooltip("The rollers' turn idling and working (degrees a second).")]
    public float workSpeed = 380f;
    [Header("Sounds")]
    public AudioClip hum;
    public AudioClip[] grind;
    public AudioClip[] crunch;
    public AudioClip coinSound;
    public AudioClip sparkleSound;
    public AudioClip tickSound;
    public AudioClip bootSound;
    public AudioClip offSound;

    private static readonly int BaseMap;
    private static readonly int BaseColor;
    private static readonly RectInt PriceRect;
    private static readonly RectInt WalletRect;
    private static readonly RectInt MainRect;
    private static readonly Color32 Black;
    private static readonly Color32 Scan;
    private static readonly Color32 Green;
    private static readonly Color32 Dim;
    private static readonly Color32 Dark;
    private static readonly Color32 Yellow;
    private static readonly Color32[] GreenText;
    private static readonly Color32[] DimText;
    private static readonly Color32[] BoltText;
    private static readonly List<GillaRecycler> all;
    private readonly List<Going> going = new List<Going>();
    private readonly List<Eaten> eating = new List<Eaten>();
    private readonly Dictionary<(int, int), float> toldAt = new Dictionary<(int, int), float>();
    private float nextBodyLook;
    private static GillaGoreAssets gore;
    private readonly Queue<(string label, int coins, bool mine, bool held)> waiting = new Queue<(string label, int coins, bool mine, bool held)>();
    private static readonly List<Paying> confirming;
    private static HeldWatcher heldWatcher;
    private int heldCoins;
    private int heldShown;
    private int lastHeld = -1;
    private readonly List<(string label, int coins, string icon)> log = new List<(string label, int coins, string icon)>();
    private readonly Dictionary<string, int> kinds = new Dictionary<string, int>();
    private readonly List<string> unpaid = new List<string>();
    private bool mine;
    private int total;
    private int paidOut;
    private float shown = -1f;
    private float paidAt = -1f;
    private float countedF;
    private float tickIn;
    private int counted;
    private float work;
    private float turned;
    private float awake;
    private float flash;
    private float nextDraw;
    private float wetAt = -10f;
    private bool wanted;
    private bool dirty = true;
    private Texture2D tex;
    private Color32[] px;
    private MaterialPropertyBlock block;
    private MaterialPropertyBlock lampBlock;
    private ScreenFont title;
    private ScreenFont text;
    private AudioSource humming;
    private AudioSource grinding;
    private int grindClip = -1;
    private float crunchedAt = -10f;
    private float chimedAt = -10f;
    private ParticleSystem sparks;
    private Quaternion[] rest;
    private Color lampColour = new Color(0.12f, 0.55f, 0.2f, 1f);
    private int lastBalance = -1;
    private int lastOwed = -1;
    private (string label, int coins)[] prices = new (string label, int coins)[0];
    private static readonly Dictionary<string, (string[] rows, Color32 l, Color32 m, Color32 d)> Icons;

    private static Color32 C(byte r, byte g, byte b)
    {
        return new Color32(r, g, b, 255);
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ForgetHeld()
    {
        confirming.Clear();
        heldWatcher = null;
    }

    // A live item's bolts, held till the room's sure it's gone; the watcher that pays them made once.
    private static void Hold(Paying p)
    {
        confirming.Add(p);
        if (heldWatcher != null)
        {
            return;
        }
        GameObject go = new GameObject("GillaRecyclerHeld");
        go.hideFlags = HideFlags.HideInHierarchy;
        Object.DontDestroyOnLoad(go);
        heldWatcher = go.AddComponent<HeldWatcher>();
    }

    // Bolts held for you (all the recyclers'), not paid yet.
    public static int Holding
    {
        get
        {
            int n = 0;
            foreach (Paying p in confirming)
            {
                n += p.coins;
            }
            return n;
        }
    }

    // Of them, this recycler's.
    private int HeldHere
    {
        get
        {
            int n = 0;
            foreach (Paying p in confirming)
            {
                if (p.from == this)
                {
                    n += p.coins;
                }
            }
            return n;
        }
    }

    private void OnEnable()
    {
        if (!all.Contains(this))
        {
            all.Add(this);
            all.Sort((a, b) => string.CompareOrdinal(a.name, b.name));
        }
        if (Application.isPlaying)
        {
            return;
        }
        if (screen == null)
        {
            return;
        }
        // in the editor: its screen drawn dark, as a preview
        Texture2D t = new Texture2D(512, 256, TextureFormat.RGBA32, true);
        t.filterMode = FilterMode.Point;
        t.wrapMode = TextureWrapMode.Clamp;
        t.name = "GillaRecycle";
        t.hideFlags = HideFlags.DontSave;
        tex = t;
        px = new Color32[131072];
        if (titleFont != null)
        {
            title = new ScreenFont(titleFont.text);
        }
        if (textFont != null)
        {
            text = new ScreenFont(textFont.text);
        }
        awake = 0f;
        Draw();
    }

    private void Start()
    {
        if (!Application.isPlaying)
        {
            return;
        }
        Texture2D t = new Texture2D(512, 256, TextureFormat.RGBA32, true);
        t.filterMode = FilterMode.Point;
        t.wrapMode = TextureWrapMode.Clamp;
        t.name = "GillaRecycle";
        tex = t;
        px = new Color32[131072];
        if (titleFont != null)
        {
            title = new ScreenFont(titleFont.text);
        }
        if (textFont != null)
        {
            text = new ScreenFont(textFont.text);
        }
        rest = spinners.Select(s => s != null ? s.localRotation : Quaternion.identity).ToArray();
        if (body != null && lampSlot >= 0 && lampSlot < body.sharedMaterials.Length && body.sharedMaterials[lampSlot] != null)
        {
            lampColour = body.sharedMaterials[lampSlot].GetColor(BaseColor);
        }
        // The price list on its screen: the director's (GillaItemDirector.Prices), else the dearest five
        // kinds of item about (each kind's own coins).
        if (GillaItemDirector.Instance != null)
        {
            prices = GillaItemDirector.Instance.Prices().Take(5).ToArray(); // the box fits five rows, as the build shows
        }
        else
        {
            prices = GillaItem.All
                .Where(i => !i.keeps && i.recycles)
                .GroupBy(i => i.label)
                .Select(g => (g.Key, g.First().coins))
                .OrderByDescending(p => p.Item2)
                .ThenBy(p => p.Item1)
                .Take(5)
                .ToArray();
        }
        if (hum != null)
        {
            humming = gameObject.AddComponent<AudioSource>();
            humming.clip = hum;
            GillaAudioVolume.Route(humming);
            humming.loop = true;
            humming.volume = 0.12f;
            humming.spatialBlend = 1f;
            humming.minDistance = 1.2f;
            humming.maxDistance = 14f;
            humming.rolloffMode = AudioRolloffMode.Linear;
            humming.dopplerLevel = 0f;
            humming.Play();
        }
        Draw();
    }

    private void Update()
    {
        if (!Application.isPlaying)
        {
            return;
        }
        float dt = Time.deltaTime;
        Wake(dt);
        Swallow();
        SwallowBodies();
        GoDown(dt);
        Chew(dt);
        Grind();
        Count(dt);
        Spin(dt);
        Lamps(dt);
        if (Coins.Bolts != lastBalance || GillaCloud.OwedBolts != lastOwed || Holding != lastHeld)
        {
            lastBalance = Coins.Bolts;
            lastOwed = GillaCloud.OwedBolts;
            lastHeld = Holding;
            dirty = true;
        }
        bool animating;
        if (awake > 0f && awake < 1f)
        {
            animating = true;
        }
        else if (shown >= 0f)
        {
            animating = true;
        }
        else
        {
            animating = wanted && awake >= 1f;
        }
        if (!(animating | dirty))
        {
            return;
        }
        if (Time.time < nextDraw)
        {
            return;
        }
        nextDraw = Time.time + 0.1f;
        Draw();
    }

    public Vector3 Front
    {
        get { return transform.TransformDirection(front).normalized; }
    }

    private void OnDisable()
    {
        all.Remove(this);
    }

    public static GillaRecycler Number(int i)
    {
        if (i >= 0 && i < all.Count)
        {
            return all[i];
        }
        return null;
    }

    public (string label, int coins) Last
    {
        get
        {
            if (log.Count < 1)
            {
                return default;
            }
            return (log[0].label, log[0].coins);
        }
    }

    // Whether a batch is up on its screen.
    public bool Showing
    {
        get { return shown >= 0f; }
    }

    // The wallet's note: bolts held for you (saving), else what the server still owes.
    public static string OwedNote
    {
        get
        {
            if (Holding > 0)
            {
                return "+" + Holding.ToString("N0") + " SAVING...";
            }
            int owed = GillaCloud.OwedBolts;
            if (owed < 1)
            {
                return null;
            }
            return owed.ToString("N0") + " SAVING...";
        }
    }

    public static bool Inside(Transform box, Vector3 p)
    {
        if (box == null)
        {
            return false;
        }
        Vector3 l = box.InverseTransformPoint(p);
        return Mathf.Abs(l.x) <= 0.5f && Mathf.Abs(l.y) <= 0.5f && Mathf.Abs(l.z) <= 0.5f;
    }

    // What's yours, loose (not kept, recyclable, not gone, not swallowed, in no hand, not worn) and in its
    // mouth or on its lip: swallowed, told to the room, and pulled down.
    private void Swallow()
    {
        foreach (GillaItem item in GillaItem.All)
        {
            if (item == null || item.keeps || !item.recycles || item.Gone || item.Swallowed || item.Hand >= 0 || item.Worn)
            {
                continue;
            }
            if (!item.Mine)
            {
                continue;
            }
            if (!Inside(mouth, item.transform.position) && !Inside(lip, item.transform.position))
            {
                continue;
            }
            item.Swallow(all.IndexOf(this));
            Begin(item, true);
        }
    }

    // Someone else's thing that went in here (GillaItemNet tells): shown going down, not moved.
    public void Watch(GillaItem item)
    {
        if (going.Exists(g => g.item == item))
        {
            return;
        }
        Begin(item, false);
    }

    private void Begin(GillaItem item, bool moves)
    {
        Going g = new Going();
        g.item = item;
        g.from = item.transform.position;
        g.turn = item.transform.rotation;
        g.size = item.transform.localScale;
        g.spin = Random.onUnitSphere * Random.Range(220f, 420f);
        g.moves = moves;
        going.Add(g);
        dirty = true;
    }

    private void GoDown(float dt)
    {
        for (int index = going.Count - 1; index >= 0; index--)
        {
            Going g = going[index];
            if (g.item == null)
            {
                going.RemoveAt(index);
                continue;
            }
            g.t += dt / 0.65f;
            // RECOVERY: unsure — the build eases k once more past the smoothstep; read as a plain smoothstep
            float k = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(g.t));
            Transform target = nip != null ? nip : mouth;
            Vector3 at = target.position;
            if (g.moves)
            {
                Transform tr = g.item.transform;
                tr.position = Vector3.Lerp(g.from, at, k) + Random.insideUnitSphere * (k * 0.012f);
                tr.rotation = Quaternion.Euler(g.spin * g.t) * g.turn;
                tr.localScale = g.size * (1f - 0.88f * Mathf.Min(k * k, 1f));
            }
            if (k > 0.35f)
            {
                Spark(at, dt);
            }
            if (g.t < 1f)
            {
                continue;
            }
            going.RemoveAt(index);
            GillaItem item = g.item;
            GillaItemNet net = item.Net;
            bool live = net != null && net.Live;
            if (g.moves && net != null && live)
            {
                // another player took it over before it was out: not ours to recycle
                if (net.Object == null || !net.Object.HasStateAuthority)
                {
                    continue;
                }
            }
            if (g.moves)
            {
                item.Recycle();
            }
            if (g.moves && live && item.PaysMe)
            {
                // live in a room: paid once the room's sure it's gone (ConfirmPaid)
                Paying p = new Paying();
                p.label = item.label;
                p.coins = item.coins;
                p.runner = net.Runner;
                p.fromTick = net.Runner != null ? net.Runner.LatestServerTick.Raw : 0;
                p.net = net;
                p.eats = net.Swallows;
                p.from = this;
                Hold(p);
                waiting.Enqueue((item.label, item.coins, true, true));
            }
            else
            {
                waiting.Enqueue((item.label, item.coins, item.PaysMe, false));
            }
            if (crunch != null && crunch.Length != 0 && Time.time - crunchedAt >= 0.6f)
            {
                crunchedAt = Time.time;
                Sfx.Play(crunch, at, 0.4f, 0.9f, 1.1f);
            }
        }
        float goal;
        float rate;
        if (going.Count < 1 && eating.Count < 1)
        {
            rate = 1.2f;
            goal = (shown >= 1f || shown < 0f) ? 0f : 0.45f;
        }
        else
        {
            rate = 4f;
            goal = 1f;
        }
        work = Mathf.MoveTowards(work, goal, rate * dt);
    }

    private void Spin(float dt)
    {
        float w = Mathf.Clamp01(work);
        turned = Mathf.Repeat(turned + (idleSpeed + (workSpeed - idleSpeed) * w) * dt, 36000f);
        for (int i = 0; i < spinners.Length && i < axes.Length && i < rates.Length; i++)
        {
            if (spinners[i] != null)
            {
                spinners[i].localRotation = rest[i] * Quaternion.AngleAxis(turned * rates[i], axes[i]);
            }
        }
        if (humming != null)
        {
            humming.pitch = 0.92f + 0.38f * Mathf.Clamp01(work);
        }
    }

    private void Lamps(float dt)
    {
        flash = Mathf.MoveTowards(flash, 0f, dt * 1.5f);
        float pulse = 0.7f + 0.3f * Mathf.Sin(Time.time * 1.6f);
        float blink = Mathf.PingPong(Time.time * 6f, 1f);
        float level = Mathf.Lerp(pulse, 0.9f + blink * 2.3f, Mathf.Clamp01(work)) + flash * 3f;
        if (body != null && lampSlot >= 0)
        {
            if (lampBlock == null)
            {
                lampBlock = new MaterialPropertyBlock();
            }
            body.GetPropertyBlock(lampBlock, lampSlot);
            lampBlock.SetColor(BaseColor, lampColour * level);
            body.SetPropertyBlock(lampBlock, lampSlot);
        }
        if (beacon == null)
        {
            return;
        }
        beacon.intensity = Mathf.Max(level - 0.8f, 0f) * 0.9f;
        beacon.enabled = beacon.intensity > 0.02f;
    }

    // It boots when your head's near (or it's busy), and goes dark when you're gone.
    private void Wake(float dt)
    {
        Transform head = Camera.main != null ? Camera.main.transform : null;
        float dist = head != null && screen != null ? Vector3.Distance(head.position, screen.transform.position) : 99f;
        bool want;
        if (dist < wakeRange)
        {
            want = true;
        }
        else if (wanted && dist < wakeRange + 2f)
        {
            want = true;
        }
        else if (going.Count > 0 || eating.Count > 0)
        {
            want = true;
        }
        else
        {
            want = shown >= 0f;
        }
        if (want != wanted)
        {
            wanted = want;
            Play(want ? bootSound : offSound, 0.35f);
        }
        float before = awake;
        awake = Mathf.MoveTowards(awake, wanted ? 1f : 0f, dt / (wanted ? 0.7f : 0.25f));
        if (awake != before)
        {
            dirty = true;
        }
    }

    private void Spark(Vector3 at, float dt)
    {
        if (sparks == null)
        {
            sparks = MakeSparks();
        }
        if (sparks == null)
        {
            return;
        }
        ParticleSystem.EmitParams emit = new ParticleSystem.EmitParams();
        Vector3 f = Front;
        Vector3 side = Vector3.Cross(Vector3.up, f);
        if (Random.value >= dt * 60f)
        {
            return;
        }
        int count = Random.Range(1, 4);
        for (int i = 0; i < count; i++)
        {
            float s = Random.Range(-0.3f, 0.3f);
            emit.position = at + side * s + Vector3.up * 0.06f;
            emit.velocity = Vector3.up * Random.Range(0.8f, 2.4f) + f * Random.Range(0.3f, 1.6f) + side * Random.Range(-0.8f, 0.8f);
            emit.startLifetime = Random.Range(0.3f, 0.7f);
            emit.startSize = Random.Range(0.012f, 0.025f);
            sparks.Emit(emit, 1);
        }
    }
}
