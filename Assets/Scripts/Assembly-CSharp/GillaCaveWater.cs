// ORIGINAL PROJECT ATTRIBUTION
// Project made by Tdiz (https://github.com/Tdiz-1). This notice must not be removed.
// Please preserve the original developer credits and attribution.
// This project contains substantial restoration, development,
// optimization, and implementation work by the credited developer.
// Future modifications and contributions should retain existing
// attribution and acknowledge the original work.

// Rebuilt from the decompiled build (round 3).
// A cave's water: boxes of it (in this object's space; their tops the surface). In it you're slowed
// (glide while slow, drag once near Swim Most), held floating with your eyes near the surface, and your
// hands swim you (a hand pushed through the water, palm first, pushes you the other way). You splash
// going in, your hands dip and pull rings, and other players' apes do the same. With your head under,
// the view goes murky (the veil, the water's air, drifting specks and bubbles) and what you hear is
// muffled. Part of it can be kept for players of a level (keepOut): a lower one, or a monster, is sent
// back (back, facing backFacing). A spring (springs) takes you back to the first pool.
// Items in the water float or sink by what they are (SinksFor): their colliders are measured once into
// boxes, and each box's corners are lifted by how deep under the surface they are.
// Every cave's water is listed (all), so anything can ask whether a point's in water (Wet) or over it
// (Over): the monsters keep out of it by that.
using System;
using System.Collections.Generic;
using GorillaLocomotion;
using UnityEngine;
using UnityEngine.XR;

[DefaultExecutionOrder(150)]
public class GillaCaveWater : MonoBehaviour
{
    [Serializable]
    public struct Water
    {
        public string name;
        [Tooltip("Its corners (this object's space): the top's the surface.")]
        public Vector3 min;
        public Vector3 max;
        [Tooltip("Its own colour, for its splashes (alpha 0: Splash Colour).")]
        public Color colour;
    }

    // What's seen of another player's ape in the water (their splashes, strokes and wake).
    private class Other
    {
        public Vector3 head;
        public Vector3 left;
        public Vector3 right;
        public bool headIn;
        public bool leftIn;
        public bool rightIn;
        public bool had;
        public float nextWake;
        public float nextRing;
        public float nextSwish;
    }

    // An item in the water, measured once: its colliders as boxes (in its body's space).
    private class Afloat
    {
        public Vector3 min;
        public Vector3 max;
        public Vector3 last;
        public float sinks;
        public float calm;
        public bool wet;
        public bool hadLast;
        public Vector3[] mid;
        public Vector3[] ax;
        public Vector3[] ay;
        public Vector3[] az;
        public float[] share;
    }

    private static readonly Dictionary<GillaItem, Afloat> afloat = new Dictionary<GillaItem, Afloat>();
    private static readonly List<GillaItem> stale = new List<GillaItem>();

    // How heavy for its size each kind of thing is (water 1): the first whose name is in the label.
    private static readonly (string, float)[] Stuff =
    {
        ("GOLD BAR", 19f),
        ("WOOD", 0.7f),
        ("BACKPACK", 0.55f),
        ("BASKETBALL", 0.12f),
        ("CRATE", 0.45f),
        ("RED DRUM", 0.75f),
        ("DRUM", 0.3f),
        ("KEYCARD", 0.9f),
        ("DYNAMITE", 0.85f),
        ("BALLOON", 0.97f),
        ("EGG", 1.08f),
        ("TABLET", 1.6f),
        ("FUSE", 2f),
        ("CRYSTAL", 2.6f),
        ("DIAMOND", 3.5f),
        ("EMERALD", 2.8f),
        ("CYANITE", 3.6f),
        ("COPPER", 4.5f),
        ("SILVER", 5f),
        ("GOLD", 8f),
        ("BEAR TRAP", 7.8f),
        ("BOLT", 7.8f),
        ("COG", 7.8f),
        ("PLATE", 7.8f),
        ("PICKAXE", 3f),
    };

    [Tooltip("The water, boxes in this object's space (the first that holds a point is its water).")]
    public Water[] water = new Water[0];
    [Tooltip("Where only players of Level or more may go, this object's space (none: anyone).")]
    public Bounds[] keepOut = new Bounds[0];
    [Tooltip("The least level let in.")]
    public int level = 20;
    [Tooltip("Where you're sent back to (feet, this object's space), and facing.")]
    public Vector3 back;
    public Vector3 backFacing = Vector3.forward;
    [Tooltip("Springs welling up from the bed (this object's space): one takes you back up.")]
    public Bounds[] springs = new Bounds[0];
    [Header("You in the water")]
    [Tooltip("How fast it takes your speed away while you're slow (per second, plus this much more a m/s).")]
    public float glide = 0.5f;
    public float glideFast = 0.1f;
    [Tooltip("The same once you're near Swim Most.")]
    public float drag = 1.7f;
    public float dragFast = 0.5f;
    [Tooltip("How fast your going up and down settles near where you float (per second).")]
    public float settle = 3f;
    [Tooltip("How much of a stroke you get; strokes slower than Stroke From (m/s) don't count.")]
    public float stroke = 3f;
    public float strokeFrom = 0.35f;
    [Tooltip("The fastest you swim (m/s).")]
    public float swimMost = 4f;
    [Tooltip("Where you float: your eyes this far over the surface (m); and how much over gravity it lifts you.")]
    public float floatAt = 0.25f;
    public float lift = 0.15f;
    [Header("Under it")]
    public Color murk = new Color(0.004f, 0.014f, 0.04f, 1f);
    public float murkDensity = 0.3f;
    [Tooltip("Over your view with your head under.")]
    public Color tint = new Color(0f, 0.025f, 0.08f, 0.55f);
    public Material speckMaterial;
    public Color speckColour = new Color(0.55f, 1.2f, 1.25f, 0.9f);
    public Color bubbleColour = new Color(0.8f, 1.1f, 1.3f, 0.8f);
    [Tooltip("Going in (one at random).")]
    public AudioClip[] splashSounds = new AudioClip[0];
    [Tooltip("A hand going in.")]
    public AudioClip[] dipSounds = new AudioClip[0];
    [Header("Splashes and rings")]
    [Tooltip("The splash's lumps of water, and its drops (meshes the particles are drawn as).")]
    public Mesh splashBall;
    public Mesh splashDrop;
    public Material splashMaterial;
    public Color splashColour = new Color(0.4f, 0.75f, 0.8f, 1f);
    [Tooltip("A hand pulling through the water.")]
    public AudioClip[] strokeSounds = new AudioClip[0];
    [Tooltip("Where water pours into it (a fall's foot, this object's space): rings and spray there while you're near.")]
    public Vector3[] pours = new Vector3[0];

    public static int Splashed { get; private set; }
    public static int Rippled { get; private set; }
    public static int Stroked { get; private set; }
    public static int Buzzed { get; private set; }

    // Apes treated as other players' (tests).
    public static readonly List<NetworkApe> TestOthers = new List<NetworkApe>();

    // When you were last sent back out; when a spring last took you.
    public static float SentBackAt { get; private set; } = -100f;
    public static float SprungAt { get; private set; } = -100f;

    public bool HeadUnder { get; private set; }
    public bool Swimming { get; private set; }

    // The water you're swimming in.
    private static GillaCaveWater wetIn;

    private readonly bool[] wasIn = new bool[3];
    private readonly Vector3[] lastRel = new Vector3[2];
    private readonly bool[] hadRel = new bool[2];
    private float sentAt = -100f;
    private Rigidbody body;
    private Renderer veil;
    private Material veilMat;
    private AudioLowPassFilter muffle;
    private ParticleSystem specks;
    private ParticleSystem bubbles;
    private GillaAtmosphere.Air under;
    // RECOVERY: unsure — set in the build's constructor but never read (its desk let-in is compiled out).
#pragma warning disable CS0414
    private float letInNoted = -100f;
#pragma warning restore CS0414
    private readonly Vector3[] lastHand = new Vector3[2];
    private readonly bool[] hadHand = new bool[2];
    private readonly float[] lastTop = new float[2];
    private readonly int[] lastIn = { -1, -1 };
    private readonly float[] nextBuzz = new float[2];
    private readonly float[] nextSwish = new float[2];
    private readonly float[] nextRing = new float[2];
    private float nextWake;
    private float nextPour;
    private ParticleSystem splashBalls;
    private ParticleSystem splashDrops;
    private bool splashTried;
    private readonly Dictionary<NetworkApe, Other> others = new Dictionary<NetworkApe, Other>();

    // Every cave water there is (for Wet and Over).
    private static readonly List<GillaCaveWater> all = new List<GillaCaveWater>();

    private static Texture2D openWater;

    // How heavy for its size an item is, by its label (water 1; unknown: 2.5).
    public static float SinksFor(string label)
    {
        if (string.IsNullOrEmpty(label)) return 2.5f;
        string up = label.ToUpperInvariant();
        for (int i = 0; i < Stuff.Length; i++)
        {
            if (up.Contains(Stuff[i].Item1)) return Stuff[i].Item2;
        }
        return 2.5f;
    }

    // Items in the water: splashing in, then floating (only the ones this player runs).
    private void FixedUpdate()
    {
        if (water == null || water.Length == 0) return;
        float dt = Time.fixedDeltaTime;
        if (dt <= 0f) return;
        List<GillaItem> items = GillaItem.All;
        for (int i = 0; i < items.Count; i++)
        {
            GillaItem item = items[i];
            if (item == null || item.Body == null) continue;
            Vector3 c = item.Body.worldCenterOfMass;
            int w = WaterAt(c, -1f, out float top);
            afloat.TryGetValue(item, out Afloat a);
            if (w < 0)
            {
                if (a != null)
                {
                    a.wet = false;
                    a.hadLast = false;
                    a.calm = 0f;
                }
                continue;
            }
            if (a == null)
            {
                a = Measure(item);
                afloat[item] = a;
            }
            ItemSplash(item, a, c, top, w, dt);
            if (!item.Mine || item.Body.isKinematic || item.Hand >= 0 || item.Floats || item.Gone || item.Swallowed)
            {
                a.calm = 0f;
                continue;
            }
            Float(item, a, top, dt);
        }
        if (afloat.Count > 128)
        {
            stale.Clear();
            foreach (KeyValuePair<GillaItem, Afloat> kv in afloat)
            {
                if (kv.Key == null) stale.Add(kv.Key);
            }
            for (int i = 0; i < stale.Count; i++)
            {
                afloat.Remove(stale[i]);
            }
        }
    }

    // An item's colliders as boxes in its body's space: middles, axes (full sizes) and each one's share of
    // the volume, and the bounds of them all.
    private static Afloat Measure(GillaItem item)
    {
        Afloat a = new Afloat();
        a.sinks = SinksFor(item.label);
        Transform bodyT = item.Body.transform;
        List<Vector3> mids = new List<Vector3>();
        List<Vector3> axes = new List<Vector3>();
        List<float> shares = new List<float>();
        bool any = false;
        Collider[] cols = item.Colliders;
        if (cols != null)
        {
            for (int i = 0; i < cols.Length; i++)
            {
                Collider col = cols[i];
                if (col == null) continue;
                Vector3 cc;
                Vector3 h;
                float fill;
                if (col is BoxCollider box)
                {
                    cc = box.center;
                    h = box.size * 0.5f;
                    fill = 1f;
                }
                else if (col is SphereCollider sphere)
                {
                    cc = sphere.center;
                    h = Vector3.one * sphere.radius;
                    fill = 0.52f;
                }
                else if (col is CapsuleCollider capsule)
                {
                    cc = capsule.center;
                    Vector3 ext = Vector3.one * (capsule.radius * 2f);
                    ext[capsule.direction] = Mathf.Max(capsule.height, capsule.radius * 2f);
                    h = ext * 0.5f;
                    fill = 0.7f;
                }
                else if (col is MeshCollider mesh)
                {
                    if (mesh.sharedMesh == null) continue;
                    Bounds b = mesh.sharedMesh.bounds;
                    cc = b.center;
                    h = b.extents;
                    fill = 0.6f;
                }
                else
                {
                    continue;
                }
                Transform colT = col.transform;
                Vector3 ax = colT.TransformVector(new Vector3(h.x * 2f, 0f, 0f));
                Vector3 ay = colT.TransformVector(new Vector3(0f, h.y * 2f, 0f));
                Vector3 az = colT.TransformVector(new Vector3(0f, 0f, h.z * 2f));
                mids.Add(bodyT.InverseTransformPoint(colT.TransformPoint(cc)));
                axes.Add(bodyT.InverseTransformVector(ax));
                axes.Add(bodyT.InverseTransformVector(ay));
                axes.Add(bodyT.InverseTransformVector(az));
                shares.Add(Mathf.Max(ax.magnitude * ay.magnitude * az.magnitude * fill, 1e-7f));
                for (int k = 0; k < 8; k++)
                {
                    Vector3 local = cc + new Vector3((k & 1) != 0 ? h.x : -h.x, (k & 2) != 0 ? h.y : -h.y, k < 4 ? -h.z : h.z);
                    Vector3 p = bodyT.InverseTransformPoint(colT.TransformPoint(local));
                    if (!any)
                    {
                        a.min = p;
                        a.max = p;
                        any = true;
                    }
                    else
                    {
                        a.min = Vector3.Min(a.min, p);
                        a.max = Vector3.Max(a.max, p);
                    }
                }
            }
        }
        if (!any)
        {
            a.min = Vector3.one * -0.05f;
            a.max = Vector3.one * 0.05f;
            mids.Add(Vector3.zero);
            axes.Add(Vector3.right * 0.1f);
            axes.Add(Vector3.up * 0.1f);
            axes.Add(Vector3.forward * 0.1f);
            shares.Add(1f);
        }
        float total = 0f;
        for (int i = 0; i < shares.Count; i++)
        {
            total += Mathf.Abs(shares[i]);
        }
        int n = mids.Count;
        a.mid = mids.ToArray();
        a.ax = new Vector3[n];
        a.ay = new Vector3[n];
        a.az = new Vector3[n];
        a.share = new float[n];
        for (int i = 0; i < n; i++)
        {
            a.ax[i] = axes[i * 3];
            a.ay[i] = axes[i * 3 + 1];
            a.az[i] = axes[i * 3 + 2];
            a.share[i] = Mathf.Abs(shares[i]) / total;
        }
        return a;
    }

    // A box's corner k as -1/+1 a side.
    // RECOVERY: unsure — in the build but not called by anything in it.
    private static Vector3 Corner(int k)
    {
        return new Vector3((k & 1) == 0 ? -1f : 1f, (k & 2) == 0 ? -1f : 1f, (k & 4) == 0 ? -1f : 1f);
    }

    // Lifts each box's corners by how far under the surface they are (all of it under: its weight over how
    // heavy it is for its size), dragging them through the water; it settles and sleeps once still.
    private static void Float(GillaItem item, Afloat a, float top, float dt)
    {
        Rigidbody rb = item.Body;
        if (rb.IsSleeping()) return;
        Transform t = rb.transform;
        float mass = rb.mass;
        Vector3 g = Physics.gravity;
        float up = -g.y * mass / Mathf.Max(a.sinks, 0.05f);
        float perCorner = up * 0.125f;
        float dragK = mass * 0.5f;
        float sum = 0f;
        for (int i = 0; i < a.mid.Length; i++)
        {
            Vector3 axw = t.TransformVector(a.ax[i]);
            Vector3 ayw = t.TransformVector(a.ay[i]);
            Vector3 azw = t.TransformVector(a.az[i]);
            float depth = Mathf.Max((Mathf.Abs(axw.y) + Mathf.Abs(ayw.y) + Mathf.Abs(azw.y)) * 0.5f, 0.03f);
            Vector3 cw = t.TransformPoint(a.mid[i]);
            for (int k = 0; k < 8; k++)
            {
                float sx = (k & 1) != 0 ? 1f : -1f;
                float sy = (k & 2) != 0 ? 1f : -1f;
                float sz = k < 4 ? -1f : 1f;
                Vector3 p = cw + (axw * sx + ayw * sy + azw * sz) * 0.25f;
                float sub = Mathf.Clamp01((top - p.y) / depth + 0.5f);
                float f = sub * a.share[i];
                if (f > 0f)
                {
                    Vector3 v = rb.GetPointVelocity(p);
                    Vector3 force = Vector3.up * (perCorner * f) - new Vector3(v.x, v.y * 1.6f, v.z) * (dragK * f);
                    rb.AddForceAtPosition(force, p);
                    sum += f;
                }
            }
        }
        float s = sum * 0.125f;
        if (s <= 0f)
        {
            a.calm = 0f;
            return;
        }
        rb.AddTorque(-rb.angularVelocity * (s * 3f), ForceMode.Acceleration);
        if (rb.linearVelocity.sqrMagnitude < 0.0009f && rb.angularVelocity.sqrMagnitude < 0.01f)
        {
            a.calm += dt;
            if (a.calm >= 0.6f)
            {
                rb.linearVelocity = Vector3.zero;
                rb.angularVelocity = Vector3.zero;
                rb.Sleep();
            }
        }
        else
        {
            a.calm = 0f;
        }
    }

    // An item dropping in (not held) splashes, by how big it is and how hard it fell.
    private void ItemSplash(GillaItem item, Afloat a, Vector3 c, float top, int w, float dt)
    {
        if (c.y < top && a.hadLast && !a.wet && item.Hand < 0)
        {
            float fall = (a.last.y - c.y) / dt;
            if (fall > 0.8f)
            {
                Vector3 size = Vector3.Scale(a.max - a.min, item.Body.transform.lossyScale);
                float big = Mathf.Clamp(size.magnitude * 2f, 0.35f, 1.4f);
                float s = big * Mathf.Clamp01(fall / 7f);
                Vector3 at = new Vector3(c.x, top, c.z);
                Splash(at, Mathf.Clamp01(s + 0.15f), w, false, big);
                Ripple(at, Mathf.Clamp01(s + 0.2f), false);
                AudioClip[] clips = big > 0.8f ? splashSounds : dipSounds;
                Sfx.Play(clips, at, Mathf.Clamp01(s) * 0.55f + 0.25f, 0.9f, 1.15f);
            }
        }
        a.last = c;
        a.hadLast = true;
        a.wet = c.y < top;
    }

    // You're swimming in a cave's water.
    public static bool InWater => wetIn != null;

    private void OnDisable()
    {
        Surface();
    }

    private void Awake()
    {
        if (!all.Contains(this)) all.Add(this);
    }

    // Whether p (world) is in any cave's water, at least `below` under its surface; top is that
    // water's surface (world height) there.
    public static bool Wet(Vector3 p, float below, out float top)
    {
        top = 0f;
        for (int i = 0; i < all.Count; i++)
        {
            GillaCaveWater c = all[i];
            if (c == null) continue;
            if (c.WaterAt(p, below, out top) >= 0) return true;
        }
        return false;
    }

    public static bool Wet(Vector3 p, float below)
    {
        return Wet(p, below, out float _);
    }

    // Whether p (world) is over any cave's water: inside its edges, from its floor to `above` over its surface.
    public static bool Over(Vector3 p, float above)
    {
        for (int i = 0; i < all.Count; i++)
        {
            GillaCaveWater c = all[i];
            if (c == null) continue;
            Vector3 q = c.transform.InverseTransformPoint(p);
            Water[] boxes = c.water;
            if (boxes == null) continue;
            for (int k = 0; k < boxes.Length; k++)
            {
                Water w = boxes[k];
                if (q.x >= w.min.x && q.x <= w.max.x && q.z >= w.min.z && q.z <= w.max.z && q.y >= w.min.y && q.y <= w.max.y + above)
                {
                    return true;
                }
            }
        }
        return false;
    }

    // In a spring (where water wells up from the bed).
    public bool InSpring(Vector3 world)
    {
        if (springs == null || springs.Length == 0) return false;
        Vector3 p = transform.InverseTransformPoint(world);
        for (int i = 0; i < springs.Length; i++)
        {
            if (springs[i].Contains(p)) return true;
        }
        return false;
    }

    // Out of it: everything that goes with being in it, off.
    private void Surface()
    {
        if (HeadUnder) GillaAtmosphere.Underwater = null;
        HeadUnder = false;
        Swimming = false;
        if (wetIn == this) wetIn = null;
        if (veil != null) veil.enabled = false;
        if (muffle != null) muffle.cutoffFrequency = 22000f;
        if (specks != null && specks.isPlaying) specks.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
        if (bubbles != null && bubbles.isPlaying) bubbles.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
    }

    private void LateUpdate()
    {
        Player gt = Player.Instance;
        if (gt == null || gt.headCollider == null || gt.bodyCollider == null || water == null || water.Length == 0
            || (KillCam.Local != null && KillCam.Local.Busy))
        {
            Surface();
            return;
        }
        float dt = Time.deltaTime;
        if (dt <= 0f) return;
        Vector3 eyes = gt.headCollider.transform.position;
        CapsuleCollider capsule = gt.bodyCollider;
        Transform bodyT = capsule.transform;
        Vector3 feet = bodyT.TransformPoint(capsule.center) - bodyT.up * (capsule.height * 0.5f * capsule.transform.lossyScale.y);
        int headW = WaterAt(eyes, 0f, out float headTop);
        int feetW = WaterAt(feet, 0.05f, out float feetTop);
        bool inWater = headW >= 0 || feetW >= 0;
        WatchOthers(eyes, dt);
        bool monster = MonsterPlayer.IsMonster;
        // (The build's desk let-in, LetInAtTheDesk, is always false there, so it adds nothing here.)
        bool sendBack = (inWater || KeptOut(eyes)) && (monster || GillaLevel.Level < level);
        if (sendBack)
        {
            if (Time.time < sentAt + 1f) return;
            float now = Time.time;
            SentBackAt = now;
            Vector3 at = feetW >= 0 ? new Vector3(feet.x, feetTop, feet.z) : eyes;
            sentAt = now;
            Sfx.Play(splashSounds, at, 0.8f, 0.95f, 1.05f);
            Surface();
            GillaTeleport.To(transform.TransformPoint(back), transform.TransformDirection(backFacing));
            GillaHud hud = GillaHud.Instance;
            if (monster && hud != null)
            {
                hud.Alert("MONSTERS CAN'T SWIM", "BE THE APE TO GO IN", 3f);
            }
            else if (hud != null)
            {
                hud.Alert("LEVEL " + level.ToString() + " REQUIRED", "YOU'RE LEVEL " + GillaLevel.Level.ToString(), 3f);
            }
            for (int i = 0; i < wasIn.Length; i++) wasIn[i] = false;
            hadRel[0] = false;
            hadRel[1] = false;
            return;
        }
        if (InSpring(eyes) && Time.time >= SprungAt + 2f)
        {
            SprungAt = Time.time;
            Sfx.Play(splashSounds, eyes, 0.9f, 0.85f, 0.95f);
            Surface();
            Vector3 to = transform.TransformPoint(back);
            GillaMineZones.Prepare(to);
            GillaTeleport.To(to, transform.TransformDirection(backFacing));
            Sfx.Play(splashSounds, to, 0.7f, 1f, 1.1f);
            GillaHud hud = GillaHud.Instance;
            if (hud != null) hud.Show("THE SPRING TOOK YOU UP", "BACK AT THE FIRST POOL");
            for (int i = 0; i < wasIn.Length; i++) wasIn[i] = false;
            hadRel[0] = false;
            hadRel[1] = false;
            return;
        }

        // Your hands.
        Vector3 left = gt.leftHandFollower.position;
        Vector3 right = gt.rightHandFollower.position;
        float leftTop = 0f;
        float rightTop = 0f;
        int leftW = gt.leftHandDisabled ? -1 : WaterAt(left, 0f, out leftTop);
        int rightW = gt.rightHandDisabled ? -1 : WaterAt(right, 0f, out rightTop);
        Vector3 leftVel = HandVelocity(0, left, dt);
        Vector3 rightVel = HandVelocity(1, right, dt);
        if (body == null) body = gt.GetComponent<Rigidbody>();

        // Going in.
        float hard = body != null ? Mathf.Clamp01(body.linearVelocity.y * -0.25f) : 0f;
        if (feetW >= 0 && !wasIn[0])
        {
            Vector3 at = new Vector3(feet.x, feetTop, feet.z);
            Sfx.Play(splashSounds, at, Mathf.Clamp01(hard) * 0.55f + 0.45f, 0.9f, 1.1f);
            float s = body != null ? Mathf.Clamp01((-1f - body.linearVelocity.y) / 11f) : 0f;
            Splash(at, s * 0.7f + 0.3f, feetW, true, s * 0.8f + 1f);
            Ripple(at, Mathf.Min(s, 1f) * 0.65f + 0.35f);
            float m = Mathf.Min(s, 1f);
            Buzz(XRNode.LeftHand, m * 0.6f + 0.2f, m * 0.15f + 0.05f);
            Buzz(XRNode.RightHand, m * 0.6f + 0.2f, m * 0.15f + 0.05f);
        }
        if (leftW >= 0 && !wasIn[1])
        {
            Sfx.Play(dipSounds, left, 0.5f, 0.9f, 1.15f);
            HandIn(0, left, leftVel, leftTop, leftW);
        }
        if (rightW >= 0 && !wasIn[2])
        {
            Sfx.Play(dipSounds, right, 0.5f, 0.9f, 1.15f);
            HandIn(1, right, rightVel, rightTop, rightW);
        }
        if (leftW < 0 && wasIn[1]) HandOut(0, left, leftVel);
        if (rightW < 0 && wasIn[2]) HandOut(1, right, rightVel);
        if (leftW >= 0)
        {
            lastTop[0] = leftTop;
            lastIn[0] = leftW;
        }
        if (rightW >= 0)
        {
            lastTop[1] = rightTop;
            lastIn[1] = rightW;
        }
        wasIn[0] = feetW >= 0;
        wasIn[1] = leftW >= 0;
        wasIn[2] = rightW >= 0;
        Pour(eyes);

        if (inWater)
        {
            Swimming = body != null && !body.isKinematic && !gt.disableMovement;
            wetIn = this;
        }
        else
        {
            Swimming = false;
            if (wetIn == this) wetIn = null;
        }

        if (Swimming)
        {
            Vector3 v = body.linearVelocity;
            float top = headW >= 0 ? headTop : feetTop;
            float d = eyes.y - top;
            // Held up: gravity taken off (and a little more) while your eyes are under where you float.
            float sub = Mathf.Clamp01((floatAt + 0.5f - d) * 2f);
            v -= Physics.gravity * (dt * (sub * (lift + 1f)));
            float speed = v.magnitude;
            Vector3 leftPalm = gt.leftHandTransform != null ? gt.leftHandTransform.right : Vector3.zero;
            Vector3 rightPalm = gt.rightHandTransform != null ? -gt.rightHandTransform.right : Vector3.zero;
            bool leftWet = leftW >= 0 && !gt.wasLeftHandTouching;
            float leftPush = Stroke(0, left, leftPalm, leftWet, gt.transform.position, dt, ref v);
            bool rightWet = rightW >= 0 && !gt.wasRightHandTouching;
            float rightPush = Stroke(1, right, rightPalm, rightWet, gt.transform.position, dt, ref v);
            float most = Mathf.Max(speed, swimMost);
            if (v.magnitude > most) v = v.normalized * most;
            v *= Mathf.Exp(-Slowing(v.magnitude) * dt);
            if (Mathf.Abs(d - floatAt) < 0.5f) v.y *= Mathf.Exp(-settle * dt);
            body.linearVelocity = v;
            StrokeFelt(0, left, leftPush, leftTop, leftW);
            StrokeFelt(1, right, rightPush, rightTop, rightW);
            Wake(eyes, top, v);
        }
        else
        {
            hadRel[0] = false;
            hadRel[1] = false;
        }

        // Your head under: the water's air.
        if (headW >= 0)
        {
            if (!HeadUnder)
            {
                under = new GillaAtmosphere.Air
                {
                    name = "under the water",
                    fog = murk,
                    density = murkDensity,
                    sky = RenderSettings.ambientSkyColor,
                    equator = RenderSettings.ambientEquatorColor,
                    ground = RenderSettings.ambientGroundColor,
                };
            }
            GillaAtmosphere.Underwater = under;
        }
        else if (HeadUnder)
        {
            GillaAtmosphere.Underwater = null;
        }
        HeadUnder = headW >= 0;
        Veil(HeadUnder, gt.headCollider.transform);
    }

    // How much the water takes your speed away (per second): glide while slow, drag from a metre a
    // second under Swim Most.
    public float Slowing(float speed)
    {
        float s = Mathf.SmoothStep(0f, 1f, (speed - (swimMost - 1f)) * 0.5f);
        return Mathf.Lerp(glide + glideFast * speed, drag + dragFast * speed, s);
    }

    // A hand pulled through the water (relative to you), palm first, pushes you the other way; how hard
    // it pushed (0: no stroke).
    private float Stroke(int i, Vector3 at, Vector3 palm, bool wet, Vector3 player, float dt, ref Vector3 v)
    {
        Vector3 rel = at - player;
        if (!wet || !hadRel[i])
        {
            lastRel[i] = rel;
            hadRel[i] = wet;
            return 0f;
        }
        Vector3 prev = lastRel[i];
        lastRel[i] = rel;
        Vector3 d = rel - prev;
        if (d.magnitude > 0.4f) return 0f;
        if (palm.sqrMagnitude < 0.25f) return 0f;
        palm = palm.normalized;
        Vector3 hv = d / dt;
        if (hv.sqrMagnitude > 36f) hv = hv.normalized * 6f;
        float push = Vector3.Dot(hv, palm) - strokeFrom;
        if (push <= 0f) return 0f;
        float amount = Mathf.Min(push / 1.5f, 1.5f) * (push * stroke) * dt;
        v -= palm * amount;
        return push;
    }

    // A hand's speed through the world (a jump of 0.4 m or more between frames: none), at most 6 m/s.
    private Vector3 HandVelocity(int i, Vector3 at, float dt)
    {
        Vector3 vel = Vector3.zero;
        if (hadHand[i])
        {
            Vector3 d = at - lastHand[i];
            if (d.magnitude < 0.4f) vel = d / dt;
        }
        lastHand[i] = at;
        hadHand[i] = true;
        if (vel.sqrMagnitude > 36f) vel = vel.normalized * 6f;
        return vel;
    }

    // A hand going in: a ring, a splash if it's fast, and a buzz.
    private void HandIn(int i, Vector3 at, Vector3 vel, float top, int w)
    {
        float speed = vel.magnitude;
        float s = Mathf.Min(speed / 5f, 1f);
        Vector3 on = new Vector3(at.x, top, at.z);
        Ripple(on, s * 0.47f + 0.18f);
        if (speed > 0.8f) Splash(on, s * 0.45f + 0.1f, w, true, 1f);
        Buzz(i == 0 ? XRNode.LeftHand : XRNode.RightHand, s * 0.4f + 0.1f, 0.04f);
    }

    // A hand coming out fast: a ring and a splash where it left the water.
    private void HandOut(int i, Vector3 at, Vector3 vel)
    {
        float speed = vel.magnitude;
        if (speed < 1.5f) return;
        if (lastIn[i] < 0) return;
        float top = lastTop[i];
        float s = speed / 5f;
        Vector3 on = new Vector3(at.x, top, at.z);
        Ripple(on, s > 1f ? 0.35f : s * 0.25f + 0.1f);
        Splash(on, s > 1f ? 0.3f : s * 0.22f + 0.08f, lastIn[i], true, 1f);
    }

    // A stroke felt (a buzz), heard (a swish) and seen (rings, and spray with the hand near the top).
    private void StrokeFelt(int i, Vector3 at, float push, float top, int w)
    {
        if (push <= 0f) return;
        float s = Mathf.Clamp01(push / 2.5f);
        if (Time.time >= nextBuzz[i])
        {
            Buzz(i == 0 ? XRNode.LeftHand : XRNode.RightHand, Mathf.Clamp01(s) * 0.3f + 0.05f, 0.08f);
            nextBuzz[i] = Time.time + 0.07f;
        }
        if (push > 0.8f && Time.time >= nextSwish[i] && strokeSounds != null && strokeSounds.Length != 0)
        {
            Sfx.Play(strokeSounds, at, Mathf.Clamp01(s) * 0.37f + 0.18f, 0.9f, 1.15f);
            Stroked++;
            nextSwish[i] = Time.time + 0.32f;
        }
        float depth = top - at.y;
        if (depth < 0.45f && Time.time >= nextRing[i])
        {
            Vector3 on = new Vector3(at.x, top, at.z);
            Ripple(on, Mathf.Clamp01(s) * 0.32f + 0.18f);
            if (push > 1.5f && depth < 0.15f) Splash(on, Mathf.Clamp01(s) * 0.2f + 0.1f, w, true, 1f);
            nextRing[i] = Time.time + 0.1f;
        }
    }

    // Swimming along at the surface leaves rings ahead of your head.
    private void Wake(Vector3 head, float top, Vector3 v)
    {
        float speed = new Vector2(v.x, v.z).magnitude;
        if (speed < 0.6f || head.y - top > 1f || head.y < top - 0.3f) return;
        if (Time.time < nextWake) return;
        float s = speed / 3f;
        Vector3 at = new Vector3(head.x, top, head.z) + new Vector3(v.x, 0f, v.z) / speed * 0.3f;
        Ripple(at, s > 1f ? 0.45f : s * 0.3f + 0.15f);
        nextWake = Time.time + 0.22f;
    }

    // Where water pours in (within 30 m of you): rings, and now and then spray.
    private void Pour(Vector3 head)
    {
        if (pours == null || pours.Length == 0) return;
        if (Time.time < nextPour) return;
        nextPour = Time.time + 0.12f;
        for (int i = 0; i < pours.Length; i++)
        {
            Vector3 w = transform.TransformPoint(pours[i]);
            if ((w - head).sqrMagnitude > 900f) continue;
            Vector2 c = UnityEngine.Random.insideUnitCircle;
            float r = UnityEngine.Random.Range(0.3f, 0.5f);
            Vector3 at = new Vector3(w.x + c.x * 0.7f, w.y, w.z + c.y * 0.7f);
            Ripple(at, r, false);
            if (UnityEngine.Random.value < 0.4f)
            {
                float size = UnityEngine.Random.Range(0.2f, 0.35f);
                int into = WaterAt(at + Vector3.down * 0.2f, 0f, out float _);
                Splash(at, size, into, false, 1f);
            }
        }
    }

    // Other players' apes in the water (and the test ones); the dead ones forgotten now and then.
    private void WatchOthers(Vector3 you, float dt)
    {
        foreach (NetworkApe a in NetworkApe.All)
        {
            Watch(a, you, dt);
        }
        foreach (NetworkApe a in TestOthers)
        {
            Watch(a, you, dt);
        }
        if (others.Count > 0 && Time.frameCount % 300 == 0)
        {
            List<NetworkApe> dead = new List<NetworkApe>();
            foreach (KeyValuePair<NetworkApe, Other> kv in others)
            {
                if (kv.Key == null) dead.Add(kv.Key);
            }
            foreach (NetworkApe a in dead)
            {
                others.Remove(a);
            }
        }
    }

    // Another player's ape (within 40 m): its body going in, its hands' dips and strokes, its wake.
    private void Watch(NetworkApe a, Vector3 you, float dt)
    {
        if (a == null || a.head == null || !a.isActiveAndEnabled || a.IsLocal) return;
        Vector3 h = a.head.position;
        if (!others.TryGetValue(a, out Other o))
        {
            o = new Other();
            others[a] = o;
        }
        if (dt <= 0f || (h - you).sqrMagnitude > 1600f)
        {
            o.had = false;
            return;
        }
        Vector3 l = a.leftHand != null ? a.leftHand.position : h;
        Vector3 r = a.rightHand != null ? a.rightHand.position : h;
        int headW = WaterAt(h + Vector3.down * 0.9f, 0f, out float headTop);
        int leftW = WaterAt(l, 0f, out float leftTop);
        int rightW = WaterAt(r, 0f, out float rightTop);
        if (o.had && (h - o.head).sqrMagnitude < 1f)
        {
            Vector3 hv = (h - o.head) / dt;
            if (headW >= 0 && !o.headIn)
            {
                float s = Mathf.Clamp01((-1f - hv.y) / 11f);
                Vector3 at = new Vector3(h.x, headTop, h.z);
                Splash(at, s * 0.7f + 0.3f, headW, true, s * 0.8f + 1f);
                Ripple(at, Mathf.Min(s, 1f) * 0.65f + 0.35f);
                Sfx.Play(splashSounds, at, Mathf.Min(s, 1f) * 0.55f + 0.45f, 0.9f, 1.1f);
            }
            OtherHand(o, l, (l - o.left) / dt, hv, leftW >= 0, o.leftIn, leftTop, leftW);
            OtherHand(o, r, (r - o.right) / dt, hv, rightW >= 0, o.rightIn, rightTop, rightW);
            Vector3 flat = new Vector3(hv.x, 0f, hv.z);
            if (headW >= 0 && flat.magnitude > 0.6f && h.y - headTop < 1.2f && Time.time >= o.nextWake)
            {
                float s = flat.magnitude / 3f;
                Ripple(new Vector3(h.x, headTop, h.z), s < 0f ? 0.15f : (s > 1f ? 0.45f : s * 0.3f + 0.15f));
                o.nextWake = Time.time + 0.25f;
            }
        }
        o.head = h;
        o.left = l;
        o.right = r;
        o.headIn = headW >= 0;
        o.leftIn = leftW >= 0;
        o.rightIn = rightW >= 0;
        o.had = true;
    }

    // Another ape's hand: going in (a dip, a ring, a splash if fast), or pulling through the water
    // (relative to its head: rings near the top, and a swish).
    private void OtherHand(Other o, Vector3 at, Vector3 vel, Vector3 headVel, bool wet, bool wasWet, float top, int w)
    {
        if (!wet) return;
        float speed = vel.magnitude;
        float s = Mathf.Min(speed / 5f, 1f);
        if (!wasWet)
        {
            Sfx.Play(dipSounds, at, 0.35f, 0.9f, 1.15f);
            Vector3 on = new Vector3(at.x, top, at.z);
            Ripple(on, s * 0.48f + 0.12f);
            if (speed > 0.8f) Splash(on, s * 0.45f + 0.1f, w, true, 1f);
            return;
        }
        float push = Mathf.Min((vel - headVel).magnitude, 6f) - strokeFrom;
        if (push <= 0.6f) return;
        if (top - at.y < 0.45f && Time.time >= o.nextRing)
        {
            float t = push / 2.5f;
            Ripple(new Vector3(at.x, top, at.z), t < 0f ? 0.1f : (t > 1f ? 0.4f : t * 0.3f + 0.1f));
            o.nextRing = Time.time + 0.15f;
        }
        if (push > 0.8f && Time.time >= o.nextSwish)
        {
            float t = push / 2.5f;
            Sfx.Play(strokeSounds, at, t < 0f ? 0.12f : (t > 1f ? 0.35f : t * 0.23f + 0.12f), 0.9f, 1.15f);
            o.nextSwish = Time.time + 0.45f;
        }
    }

    // A splash: lumps of water and drops (the water's own colour, else Splash Colour).
    private void Splash(Vector3 at, float strength, int w, bool count = true, float size = 1f)
    {
        if (strength <= 0.05f || !SplashReady()) return;
        float s = Mathf.Clamp01(strength);
        Color c = splashColour;
        if (w >= 0 && w < water.Length && water[w].colour.a > 0f) c = water[w].colour;
        Burst(splashBalls, at, s, Mathf.RoundToInt((Mathf.Clamp01(s) * 14f + 2f) * size), 0.07f, 0.22f, new Color(c.r, c.g, c.b, 0.75f), size);
        Color drops = new Color(c.r + (1f - c.r) * 0.35f, c.g + (1f - c.g) * 0.35f, c.b + (1f - c.b) * 0.35f, 1f);
        Burst(splashDrops, at, s, Mathf.RoundToInt((Mathf.Clamp01(s) * 30f + 4f) * size), 0.03f, 0.1f, drops, size);
        if (count) Splashed++;
    }

    // The splash's particle systems, made the first time (with no meshes or material: none).
    private bool SplashReady()
    {
        if (splashBalls != null) return true;
        if (splashTried) return false;
        if (splashBall == null || splashDrop == null || splashMaterial == null) return false;
        splashTried = true;
        splashBalls = SplashSystem("CaveWaterSplashBalls", splashBall);
        splashDrops = SplashSystem("CaveWaterSplashDrops", splashDrop);
        return splashBalls != null;
    }

    private ParticleSystem SplashSystem(string name, Mesh mesh)
    {
        GameObject go = new GameObject(name);
        go.transform.SetParent(transform, false);
        ParticleSystem ps = go.AddComponent<ParticleSystem>();
        ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
        ParticleSystem.MainModule main = ps.main;
        main.loop = false;
        main.playOnAwake = false;
        main.simulationSpace = ParticleSystemSimulationSpace.World;
        main.gravityModifier = 1f;
        main.maxParticles = 120;
        main.startRotation3D = false;
        ParticleSystem.EmissionModule emission = ps.emission;
        emission.enabled = false;
        ParticleSystem.ShapeModule shape = ps.shape;
        shape.enabled = false;
        ParticleSystemRenderer r = go.GetComponent<ParticleSystemRenderer>();
        r.renderMode = ParticleSystemRenderMode.Mesh;
        r.mesh = mesh;
        r.sharedMaterial = splashMaterial;
        r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        r.receiveShadows = false;
        r.alignment = ParticleSystemRenderSpace.World;
        return ps;
    }

    // `count` bits of a splash thrown up and out from round `at` (higher and wider the stronger).
    private static void Burst(ParticleSystem ps, Vector3 at, float strength, int count, float small, float big, Color colour, float size = 1f)
    {
        if (ps == null) return;
        Vector2 speedRange;
        float m;
        if (strength < 0f)
        {
            speedRange = new Vector2(0.7f, 1.6f) * size;
            m = 0f;
        }
        else
        {
            m = Mathf.Min(strength, 1f);
            speedRange = (new Vector2(1.5f, 3.4f) * m + new Vector2(0.7f, 1.6f)) * size;
        }
        if (count < 1) return;
        float spread = (m * 0.38f + 0.12f) * size;
        float grow = strength < 0f ? 0.8f : Mathf.Min(strength, 1f) * 0.35f + 0.8f;
        for (int i = 0; i < count; i++)
        {
            Vector2 c = UnityEngine.Random.insideUnitCircle;
            float r = UnityEngine.Random.Range(0.45f, 1f);
            ParticleSystem.EmitParams e = new ParticleSystem.EmitParams();
            e.position = new Vector3(at.x + c.x * spread, at.y, at.z + c.y * spread);
            float up = r * speedRange.y;
            e.velocity = new Vector3(c.x * speedRange.x, up, c.y * speedRange.x);
            e.startSize = UnityEngine.Random.Range(small, big) * grow;
            e.startLifetime = up * 2f / 9.81f;
            e.rotation3D = new Vector3(0f, UnityEngine.Random.Range(0f, 360f), 0f);
            e.startColor = colour;
            ps.Emit(e, 1);
        }
    }

    // A ring on the water (GillaWaterSim's waves).
    private static void Ripple(Vector3 at, float strength, bool count = true)
    {
        GillaWaterSim.Drop(at, strength);
        if (count) Rippled++;
    }

    private static void Buzz(XRNode hand, float strength, float seconds)
    {
        InputDevices.GetDeviceAtXRNode(hand).SendHapticImpulse(0u, Mathf.Clamp01(strength), seconds);
        Buzzed++;
    }

    // GillaWaterSim's solid map for a box of cave water: 3x3, open in the middle, rock all round (stretched
    // over three times the box, so the box's sides hold the water still).
    public static Texture2D OpenWater
    {
        get
        {
            if (openWater != null) return openWater;
            openWater = new Texture2D(3, 3, TextureFormat.RGBA32, false, true);
            openWater.name = "GillaCaveOpenWater";
            openWater.filterMode = FilterMode.Point;
            openWater.wrapMode = TextureWrapMode.Clamp;
            Color32[] px = new Color32[9];
            for (int i = 0; i < px.Length; i++)
            {
                px[i] = new Color32(0, 0, 0, 255);
            }
            px[4] = new Color32(255, 255, 255, 255);
            openWater.SetPixels32(px);
            openWater.Apply(false, true);
            return openWater;
        }
    }

    // For GillaWaterSim: the box of water at your eye (or the nearest within 3 m round and 6 m over or
    // under it), as OpenWater's rect: its corner (x, z) a box out, then 1 / three boxes.
    public bool WaveArea(Vector3 eye, out Vector4 rect)
    {
        rect = Vector4.zero;
        if (water == null || water.Length == 0 || !isActiveAndEnabled) return false;
        Vector3 q = transform.InverseTransformPoint(eye);
        int best = -1;
        float bestD = float.MaxValue;
        for (int i = 0; i < water.Length; i++)
        {
            Water box = water[i];
            if (q.x < box.min.x - 3f || q.x > box.max.x + 3f || q.z < box.min.z - 3f || q.z > box.max.z + 3f) continue;
            bool inXZ = q.x >= box.min.x && q.x <= box.max.x && q.z >= box.min.z && q.z <= box.max.z;
            bool inY = q.y > box.min.y && q.y < box.max.y;
            float dy = Mathf.Abs(q.y - box.max.y);
            if (dy > 6f && !inY) continue;
            float d = (inXZ ? 0f : 3f) + (inY ? 0f : dy);
            if (d < bestD)
            {
                bestD = d;
                best = i;
            }
        }
        if (best < 0) return false;
        Vector3 a = transform.TransformPoint(water[best].min);
        Vector3 b = transform.TransformPoint(water[best].max);
        Vector2 lo = new Vector2(Mathf.Min(a.x, b.x), Mathf.Min(a.z, b.z));
        Vector2 hi = new Vector2(Mathf.Max(a.x, b.x), Mathf.Max(a.z, b.z));
        Vector2 size = Vector2.Max(hi - lo, new Vector2(0.5f, 0.5f));
        rect = new Vector4(lo.x - size.x, lo.y - size.y, 1f / (3f * size.x), 1f / (3f * size.y));
        return true;
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void Forget()
    {
        Splashed = 0;
        Rippled = 0;
        Stroked = 0;
        Buzzed = 0;
        TestOthers.Clear();
    }

    // Which water holds p (world; at least `below` under its surface), and its surface (world height);
    // -1 for none.
    private int WaterAt(Vector3 p, float below, out float top)
    {
        top = 0f;
        if (water == null) return -1;
        Vector3 q = transform.InverseTransformPoint(p);
        for (int i = 0; i < water.Length; i++)
        {
            Water w = water[i];
            if (q.x < w.min.x || q.x > w.max.x || q.z < w.min.z || q.z > w.max.z || q.y < w.min.y) continue;
            if (q.y <= w.max.y - below)
            {
                top = transform.TransformPoint(new Vector3(q.x, w.max.y, q.z)).y;
                return i;
            }
        }
        return -1;
    }

    // RECOVERY: unsure — the build's body is just `return false`; its metadata still holds the editor-only
    // strings " GATE SKIPPED" and "EDITOR TEST: ON THE HEADSET IT HOLDS", so an editor-only let-in was
    // compiled out of it. Not made up here.
    private static bool LetInAtTheDesk()
    {
        return false;
    }

    // In the kept part (any keepOut box).
    private bool KeptOut(Vector3 p)
    {
        if (keepOut == null) return false;
        Vector3 q = transform.InverseTransformPoint(p);
        for (int i = 0; i < keepOut.Length; i++)
        {
            if (keepOut[i].Contains(q)) return true;
        }
        return false;
    }

    // With your head under: the tinted veil round it, what you hear muffled, and the specks and bubbles.
    private void Veil(bool on, Transform head)
    {
        if (veil == null && on)
        {
            GameObject go = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            go.name = "UnderTheCaveWater";
            Destroy(go.GetComponent<Collider>());
            go.transform.SetParent(head, false);
            go.transform.localScale = Vector3.one * 0.32f;
            go.layer = head.gameObject.layer;
            Shader shader = Shader.Find("Gilla/Veil");
            if (shader == null) shader = Shader.Find("Universal Render Pipeline/Unlit");
            veilMat = new Material(shader);
            veilMat.SetFloat("_Surface", 1f);
            veilMat.SetFloat("_Cull", 0f);
            veilMat.SetFloat("_ZTest", 8f);
            veilMat.SetInt("_SrcBlend", 5);
            veilMat.SetInt("_DstBlend", 10);
            veilMat.SetInt("_ZWrite", 0);
            veilMat.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            veilMat.renderQueue = 4990;
            veilMat.SetColor("_BaseColor", tint);
            veil = go.GetComponent<MeshRenderer>();
            veil.sharedMaterial = veilMat;
            veil.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        }
        if (veil != null) veil.enabled = on;
        if (muffle == null && on)
        {
            AudioListener listener = FindAnyObjectByType<AudioListener>();
            if (listener != null && !listener.TryGetComponent(out muffle))
            {
                muffle = listener.gameObject.AddComponent<AudioLowPassFilter>();
            }
        }
        if (muffle != null && (on || muffle.cutoffFrequency < 22000f))
        {
            muffle.cutoffFrequency = on ? 900f : 22000f;
        }
        Specks(on, head);
    }

    // The specks drifting round your head under the water, and your bubbles rising.
    private void Specks(bool on, Transform head)
    {
        if (specks == null && on && speckMaterial != null)
        {
            specks = Drift("UnderTheCaveWaterSpecks", head, speckColour,
                new ParticleSystem.MinMaxCurve(3f, 5.5f), new ParticleSystem.MinMaxCurve(0f, 0.05f),
                new ParticleSystem.MinMaxCurve(0.022f, 0.05f), 420, 85f, 2.6f, 0f);
            bubbles = Drift("UnderTheCaveWaterBubbles", head, bubbleColour,
                new ParticleSystem.MinMaxCurve(1.8f, 3.2f), new ParticleSystem.MinMaxCurve(0.25f, 0.6f),
                new ParticleSystem.MinMaxCurve(0.012f, 0.032f), 90, 22f, 1.6f, -0.04f);
            ParticleSystem.ShapeModule shape = bubbles.shape;
            shape.rotation = new Vector3(-90f, 0f, 0f);
            shape.shapeType = ParticleSystemShapeType.Cone;
            shape.angle = 12f;
            ParticleSystem.NoiseModule noise = bubbles.noise;
            noise.enabled = true;
            noise.strength = 0.15f;
            noise.frequency = 1.2f;
            noise.quality = ParticleSystemNoiseQuality.Low;
        }
        ParticleSystem[] both = { specks, bubbles };
        for (int i = 0; i < both.Length; i++)
        {
            ParticleSystem p = both[i];
            if (p == null) continue;
            if (on)
            {
                if (!p.isPlaying) p.Play();
            }
            else if (p.isPlaying)
            {
                p.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            }
        }
    }

    private ParticleSystem Drift(string name, Transform head, Color colour, ParticleSystem.MinMaxCurve life, ParticleSystem.MinMaxCurve speed, ParticleSystem.MinMaxCurve size, int most, float rate, float radius, float gravity)
    {
        GameObject go = new GameObject(name);
        go.transform.SetParent(head, false);
        go.layer = head.gameObject.layer;
        ParticleSystem ps = go.AddComponent<ParticleSystem>();
        ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
        ParticleSystem.MainModule main = ps.main;
        main.loop = true;
        main.playOnAwake = false;
        main.startLifetime = life;
        main.startSpeed = speed;
        main.startSize = size;
        main.startColor = colour;
        main.gravityModifier = gravity;
        main.simulationSpace = ParticleSystemSimulationSpace.World;
        main.maxParticles = most;
        ParticleSystem.EmissionModule emission = ps.emission;
        emission.rateOverTime = rate;
        ParticleSystem.ShapeModule shape = ps.shape;
        shape.shapeType = ParticleSystemShapeType.Sphere;
        shape.radius = radius;
        ParticleSystem.ColorOverLifetimeModule fade = ps.colorOverLifetime;
        fade.enabled = true;
        Gradient g = new Gradient();
        GradientColorKey[] colours =
        {
            new GradientColorKey(new Color(1f, 1f, 1f, 1f), 0f),
            new GradientColorKey(new Color(1f, 1f, 1f, 1f), 1f),
        };
        GradientAlphaKey[] alphas =
        {
            new GradientAlphaKey(0f, 0f),
            new GradientAlphaKey(1f, 0.2f),
            new GradientAlphaKey(1f, 0.75f),
            new GradientAlphaKey(0f, 1f),
        };
        g.SetKeys(colours, alphas);
        fade.color = new ParticleSystem.MinMaxGradient(g);
        ParticleSystemRenderer r = go.GetComponent<ParticleSystemRenderer>();
        r.sharedMaterial = speckMaterial;
        r.renderMode = ParticleSystemRenderMode.Billboard;
        r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        r.receiveShadows = false;
        return ps;
    }

    private void OnDestroy()
    {
        all.Remove(this);
        if (veilMat != null) Destroy(veilMat);
        if (veil != null) Destroy(veil.gameObject);
        if (specks != null) Destroy(specks.gameObject);
        if (bubbles != null) Destroy(bubbles.gameObject);
        if (splashBalls != null) Destroy(splashBalls.gameObject);
        if (splashDrops != null) Destroy(splashDrops.gameObject);
        if (wetIn == this) wetIn = null;
    }
}
