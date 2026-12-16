// ORIGINAL PROJECT ATTRIBUTION
// Please preserve the original developer credits and attribution.
// This project contains substantial restoration, development,
// optimization, and implementation work by the credited developer.
// Future modifications and contributions should retain existing
// attribution and acknowledge the original work.

// Reconstructed for the restored project from the shipped build's metadata (no method bodies survived).
// A cave's water, for you: boxes of it (in this object's space, as the rest of the cave's layout: their
// tops the surface). In it you're slowed (more the faster you go), you settle and float with your eyes at
// the surface, and your hands swim you (a hand pushed through the water pushes you the other way, as a
// stroke, more with its palm flat to the stroke); you splash going in and your hands dip. With your head
// under, the view goes murky (a tinted veil, thick fog, drifting specks and your bubbles) and what you
// hear is muffled. Part of it can be kept for players of a level (keepOut): a lower one there is sent
// back (back, facing backFacing); at the desk (no headset) you're let in.
// The swim seen, heard and felt (the newer build's): splashes thrown up (Splash Ball / Splash Drop meshes)
// where you or your hands go in or come out fast, rings on the water (GillaWaterSim's waves: Drop) from
// them, from your strokes and from your wake, stroke sounds, and a buzz in your hands as they pull through
// it; the same seen and heard from other players' apes; rings spreading from the foot of a fall (Pours).
// A spring (Springs) wells up from the bed and lifts you to the surface. A water's own Colour (alpha 0:
// none) tints its splashes and the murk under it. With no water boxes nothing here happens.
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
        [Tooltip("Its own colour, for its splashes and the murk under it (alpha 0: the defaults).")]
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

    [Tooltip("The water, boxes in this object's space (the first that holds a point is its water).")]
    public Water[] water = new Water[0];
    [Tooltip("Where only players of Level or more may go, this object's space (none: anyone).")]
    public Bounds[] keepOut = new Bounds[0];
    [Tooltip("The least level let in there.")]
    public int level;
    [Tooltip("Where a lower level's sent back to (feet, this object's space), and facing.")]
    public Vector3 back;
    public Vector3 backFacing = Vector3.forward;
    [Tooltip("Springs welling up from the bed (this object's space): in one you're lifted to the surface.")]
    public Bounds[] springs = new Bounds[0];
    [Header("You in the water")]
    [Tooltip("How fast it takes your speed away while you're in it up to your body (per second); and more on top while you go faster than Swim Most.")]
    public float drag = 1.8f;
    public float dragFast = 4f;
    [Tooltip("How fast your going up and down settles (per second).")]
    public float settle = 2.5f;
    [Tooltip("How much of a stroke you get: a hand going through the water pushes you the other way, this much a second of its speed; strokes slower than Stroke From (m/s) don't count.")]
    public float stroke = 5f;
    public float strokeFrom = 0.5f;
    [Tooltip("The fastest you swim (m/s).")]
    public float swimMost = 3.5f;
    [Tooltip("Where you float: your eyes this far over the surface (m, at size 1); and how hard it lifts you there (m/s a second a metre).")]
    public float floatAt = 0.05f;
    public float lift = 14f;
    [Header("Under it")]
    public Color murk = new Color(0.05f, 0.16f, 0.18f, 1f);
    public float murkDensity = 0.45f;
    [Tooltip("Over your view with your head under.")]
    public Color tint = new Color(0.1f, 0.35f, 0.35f, 0.35f);
    public Material speckMaterial;
    public Color speckColour = new Color(0.7f, 0.8f, 0.75f, 0.5f);
    public Color bubbleColour = new Color(0.85f, 0.95f, 1f, 0.6f);
    [Tooltip("Going in (one at random).")]
    public AudioClip[] splashSounds = new AudioClip[0];
    [Tooltip("A hand going in.")]
    public AudioClip[] dipSounds = new AudioClip[0];
    [Header("Splashes and rings")]
    [Tooltip("The splash's lumps of water, and its drops (meshes the particles are drawn as; none: flat drops).")]
    public Mesh splashBall;
    public Mesh splashDrop;
    public Material splashMaterial;
    public Color splashColour = new Color(0.4f, 0.75f, 0.8f, 1f);
    [Tooltip("A hand pulling through the water.")]
    public AudioClip[] strokeSounds = new AudioClip[0];
    [Tooltip("Where water pours into it (a fall's foot, this object's space): rings and spray there while you're near.")]
    public Vector3[] pours = new Vector3[0];

    // Apes treated as other players' (tests).
    public static readonly List<NetworkApe> TestOthers = new List<NetworkApe>();

    // Every cave water there is (for Wet and Over).
    private static readonly List<GillaCaveWater> all = new List<GillaCaveWater>();

    private const float OthersWithin = 30f;
    private const float PourWithin = 30f;
    private const float WaveWithin = 16f;

    private readonly bool[] wasIn = new bool[2];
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
    private float letInNoted = -100f;
    private readonly Vector3[] lastHand = new Vector3[2];
    private readonly bool[] hadHand = new bool[2];
    private readonly float[] lastTop = new float[2];
    private readonly int[] lastIn = { -1, -1 };
    private readonly float[] nextBuzz = new float[2];
    private readonly float[] nextSwish = new float[2];
    private readonly float[] nextRing = new float[2];
    private readonly float[] nextDip = new float[2];
    private float nextWake;
    private float nextPour;
    private ParticleSystem splashBalls;
    private ParticleSystem splashDrops;
    private bool splashTried;
    private Material splashMade;
    private bool wasSprung;
    private readonly Dictionary<NetworkApe, Other> others = new Dictionary<NetworkApe, Other>();
    private readonly List<NetworkApe> gone = new List<NetworkApe>();
    private float nextForget;
    private static Texture2D openWater;

    public static int Splashed { get; private set; }
    public static int Rippled { get; private set; }
    public static int Stroked { get; private set; }
    public static int Buzzed { get; private set; }
    // When you were last sent back out of the kept part.
    public static float SentBackAt { get; private set; } = -100f;
    // When a spring last lifted you.
    public static float SprungAt { get; private set; } = -100f;
    public bool HeadUnder { get; private set; }
    public bool Swimming { get; private set; }
    // You're in a cave's water.
    public static bool InWater { get; private set; }

    // GillaWaterSim's solid map for a box of cave water: open water inside, its edge a texel of rock all
    // round (so the box's sides hold the water still and throw the rings back).
    public static Texture2D OpenWater
    {
        get
        {
            if (openWater != null) return openWater;
            const int n = 32;
            openWater = new Texture2D(n, n, TextureFormat.RGBA32, false, true);
            openWater.name = "GillaOpenWater";
            openWater.wrapMode = TextureWrapMode.Clamp;
            openWater.filterMode = FilterMode.Bilinear;
            Color32[] px = new Color32[n * n];
            for (int y = 0; y < n; y++)
            {
                for (int x = 0; x < n; x++)
                {
                    bool edge = x == 0 || y == 0 || x == n - 1 || y == n - 1;
                    byte b = edge ? (byte)0 : (byte)255;
                    px[y * n + x] = new Color32(b, b, b, 255);
                }
            }
            openWater.SetPixels32(px);
            openWater.Apply(false, true);
            return openWater;
        }
    }

    private void Awake()
    {
        if (!all.Contains(this)) all.Add(this);
    }

    private void OnDisable()
    {
        Surface();
    }

    // Whether p (world) is in any cave's water, down to `below` under its floor; top is that water's
    // surface (world height) there.
    public static bool Wet(Vector3 p, float below, out float top)
    {
        top = 0f;
        for (int i = 0; i < all.Count; i++)
        {
            GillaCaveWater c = all[i];
            if (c == null || !c.isActiveAndEnabled) continue;
            if (c.WaterAt(p, below, 0f, out top) >= 0) return true;
        }
        return false;
    }

    public static bool Wet(Vector3 p, float below)
    {
        float top;
        return Wet(p, below, out top);
    }

    // Whether p (world) is over any cave's water: inside its edges, under its surface or no more than
    // `above` over it (so a step out over the water from a bank counts, as well as one in it).
    public static bool Over(Vector3 p, float above)
    {
        float top;
        for (int i = 0; i < all.Count; i++)
        {
            GillaCaveWater c = all[i];
            if (c == null || !c.isActiveAndEnabled) continue;
            if (c.WaterAt(p, 0f, above, out top) >= 0) return true;
        }
        return false;
    }

    // Whether a world point is in this cave's water (its boxes are in this object's space).
    public bool Holds(Vector3 world)
    {
        float top;
        return WaterAt(world, 0f, out top) >= 0;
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
        if (InWater && Swimming) InWater = false;
        HeadUnder = false;
        Swimming = false;
        for (int i = 0; i < 2; i++)
        {
            wasIn[i] = false;
            hadRel[i] = false;
            hadHand[i] = false;
            lastIn[i] = -1;
        }
        wasSprung = false;
        Veil(false, null);
        Specks(false, null);
        if (muffle != null) muffle.enabled = false;
        GillaAtmosphere.Underwater = null;   // back in the space's own air
    }

    private void LateUpdate()
    {
        Player gt = Player.Instance;
        if (gt == null || water == null || water.Length == 0)
        {
            if (Swimming || HeadUnder) Surface();
            return;
        }
        Transform head = Head(gt);
        if (head == null) return;
        if (body == null) body = gt.GetComponent<Rigidbody>();
        float size = Mathf.Max(MonsterPlayer.ApeSize, 0.01f);
        float dt = Time.deltaTime;
        if (dt <= 0f) return;
        float now = Time.time;

        Vector3 eyes = head.position;
        if (KeptOut(eyes))
        {
            if (now - sentAt > 1f)
            {
                sentAt = now;
                SentBackAt = now;
                Vector3 facing = backFacing.sqrMagnitude > 1e-6f ? transform.TransformDirection(backFacing) : transform.forward;
                GillaTeleport.To(transform.TransformPoint(back), facing);
                GillaToast.Show(GillaToast.NearerHand(eyes), "NOT YET", "LEVEL " + level + " TO GO IN THERE", true);
            }
            if (Swimming || HeadUnder) Surface();
            return;
        }

        Vector3 middle = gt.bodyCollider != null ? gt.bodyCollider.bounds.center : eyes + Vector3.down * 0.4f * size;
        float top;
        int w = WaterAt(middle, 0f, out top);
        bool inBody = w >= 0;
        float headTop;
        int headW = WaterAt(eyes, 0f, out headTop);
        bool headUnder = headW >= 0 && eyes.y < headTop;
        Vector3 v = body != null ? body.linearVelocity : Vector3.zero;
        if (inBody && !Swimming)
        {
            // In: a splash as big as you came in hard, its rings, and a jolt in your hands.
            Vector3 at = new Vector3(middle.x, top, middle.z);
            float hard = Mathf.Clamp01((-v.y + 0.3f * new Vector2(v.x, v.z).magnitude) / 6f);
            Sfx.Play(splashSounds, at, 0.8f, 0.9f, 1.1f);
            Splash(at, Mathf.Max(0.35f, hard), w, true, 1.4f + hard);
            Ripple(at, 0.6f + 0.4f * hard);
            Buzz(XRNode.LeftHand, 0.3f + 0.4f * hard, 0.12f);
            Buzz(XRNode.RightHand, 0.3f + 0.4f * hard, 0.12f);
        }
        Swimming = inBody;
        InWater = inBody;
        HeadUnder = headUnder;

        bool swim = inBody && body != null && !body.isKinematic;
        if (swim)
        {
            float k = drag;
            float speed = v.magnitude;
            if (speed > swimMost) k += dragFast;
            Vector3 flat = new Vector3(v.x, 0f, v.z) * Mathf.Exp(-k * dt);
            float up = v.y * Mathf.Exp(-(k + settle) * dt);
            // Floating: held up against gravity, lifted to where the eyes sit at the surface.
            float deep = (top + floatAt * size) - eyes.y;
            up += -Physics.gravity.y * Mathf.Clamp01(0.5f + deep * 4f) * dt;
            up += Mathf.Clamp(deep, -0.5f, 0.5f) * lift * dt;
            v = new Vector3(flat.x, up, flat.z);
        }

        // Your hands: going in and out of it (splashes), and pulling through it (strokes: they swim you
        // while you're in it, and are heard and felt whenever they're in it).
        Vector3 player = gt.transform.position;
        Vector3 unused = v;
        for (int i = 0; i < 2; i++)
        {
            Vector3 at = Hand(gt, i);
            bool had = hadHand[i];
            Vector3 vel = HandVelocity(i, at, dt);
            float ht;
            int hw = WaterAt(at, 0f, out ht);
            bool wet = hw >= 0;
            if (had)
            {
                if (wet && lastIn[i] < 0) HandIn(i, at, vel, ht, hw);
                else if (!wet && lastIn[i] >= 0) HandOut(i, at, vel);
            }
            float pushed = swim ? Stroke(i, at, Palm(gt, i), wet, player, dt, ref v) : Stroke(i, at, Palm(gt, i), wet, player, dt, ref unused);
            if (pushed > 0f) StrokeFelt(i, at, pushed, wet ? ht : lastTop[i], hw);
            lastIn[i] = hw;
            if (wet) lastTop[i] = ht;
        }

        bool sprung = inBody && InSpring(middle);
        if (swim)
        {
            if (sprung)
            {
                // A spring: up to the surface, fast.
                v.y = Mathf.MoveTowards(v.y, 5f, 30f * dt);
                if (!wasSprung)
                {
                    SprungAt = now;
                    Buzz(XRNode.LeftHand, 0.25f, 0.2f);
                    Buzz(XRNode.RightHand, 0.25f, 0.2f);
                }
            }
            else if (v.magnitude > swimMost)
            {
                v = v.normalized * swimMost;
            }
            body.linearVelocity = v;
        }
        wasSprung = sprung;
        if (inBody) Wake(eyes, top, v);
        Pour(eyes);
        WatchOthers(eyes, dt);

        Veil(headUnder, head);
        Specks(headUnder, head);
        if (headUnder)
        {
            if (muffle == null)
            {
                AudioListener ears = GillaEars.Listening != null ? GillaEars.Listening : FindAnyObjectByType<AudioListener>();
                if (ears != null)
                {
                    muffle = ears.GetComponent<AudioLowPassFilter>();
                    if (muffle == null) muffle = ears.gameObject.AddComponent<AudioLowPassFilter>();
                    muffle.cutoffFrequency = 900f;
                }
            }
            if (muffle != null) muffle.enabled = true;
            Color own = headW >= 0 ? water[headW].colour : Color.clear;
            under.name = "Under water";
            under.fog = own.a > 0f ? Color.Lerp(murk, new Color(own.r * 0.06f, own.g * 0.06f, own.b * 0.06f, 1f), 0.5f) : murk;
            under.density = murkDensity;
            if (veilMat != null && own.a > 0f) veilMat.color = Color.Lerp(tint, new Color(own.r * 0.2f, own.g * 0.2f, own.b * 0.2f, tint.a), 0.4f);
            // the air your head's in: GillaAtmosphere eases its fog into the murk (and back, surfaced)
            GillaAtmosphere.Underwater = under;
        }
        else
        {
            if (GillaAtmosphere.Underwater.HasValue && GillaAtmosphere.Underwater.Value.name == under.name) GillaAtmosphere.Underwater = null;
            if (muffle != null && muffle.enabled) muffle.enabled = false;
        }
    }

    // A hand swimming: wet, its going through the water (from the body) pushes you the other way, the more
    // with its palm flat to the stroke. How hard it pulled (m/s over Stroke From), 0 for no stroke.
    private float Stroke(int i, Vector3 at, Vector3 palm, bool wet, Vector3 player, float dt, ref Vector3 v)
    {
        Vector3 rel = at - player;
        float pushed = 0f;
        if (wet && wasIn[i] && hadRel[i])
        {
            Vector3 going = (rel - lastRel[i]) / dt;
            float speed = going.magnitude;
            if (speed > strokeFrom && speed < 20f)
            {
                float flat = palm.sqrMagnitude > 0.5f ? Mathf.Lerp(0.55f, 1f, Mathf.Abs(Vector3.Dot(palm, going / speed))) : 1f;
                v -= going * ((speed - strokeFrom) / speed) * stroke * flat * dt;
                pushed = (speed - strokeFrom) * flat;
            }
        }
        wasIn[i] = wet;
        lastRel[i] = rel;
        hadRel[i] = true;
        return pushed;
    }

    // A hand's speed through the world (m/s), from where it was last frame.
    private Vector3 HandVelocity(int i, Vector3 at, float dt)
    {
        Vector3 vel = hadHand[i] && dt > 0f ? (at - lastHand[i]) / dt : Vector3.zero;
        if (vel.sqrMagnitude > 400f) vel = Vector3.zero;   // a teleport, not a hand
        lastHand[i] = at;
        hadHand[i] = true;
        return vel;
    }

    // Your hand going in: a dip, a splash as big as it came down hard, a ring, and a tap in that hand.
    private void HandIn(int i, Vector3 at, Vector3 vel, float top, int w)
    {
        Vector3 on = new Vector3(at.x, top, at.z);
        float hard = Mathf.Clamp01((Mathf.Max(0f, -vel.y) + 0.35f * new Vector2(vel.x, vel.z).magnitude) / 3f);
        float now = Time.time;
        if (hard < 0.08f || now < nextDip[i])
        {
            Ripple(on, 0.15f + hard);
            return;
        }
        nextDip[i] = now + 0.12f;
        Sfx.Play(dipSounds, on, 0.25f + 0.5f * hard, 0.9f, 1.15f);
        Splash(on, hard, w, true, 0.5f + 0.6f * hard);
        Ripple(on, 0.25f + 0.7f * hard);
        Buzz(i == 0 ? XRNode.LeftHand : XRNode.RightHand, 0.12f + 0.45f * hard, 0.04f + 0.05f * hard);
    }

    // Your hand coming out fast: water thrown off it.
    private void HandOut(int i, Vector3 at, Vector3 vel)
    {
        float hard = Mathf.Clamp01((vel.y + 0.3f * new Vector2(vel.x, vel.z).magnitude - 0.6f) / 3f);
        if (hard <= 0f) return;
        int w = lastIn[i];
        Vector3 on = new Vector3(at.x, lastTop[i], at.z);
        Splash(on, hard * 0.6f, w, false, 0.45f);
        Ripple(on, 0.2f + 0.4f * hard);
    }

    // A stroke you pulled: heard (a swish), felt (a buzz in that hand as it pulls) and seen (a ring where
    // it broke the surface).
    private void StrokeFelt(int i, Vector3 at, float push, float top, int w)
    {
        float now = Time.time;
        float hard = Mathf.Clamp01(push / 2.5f);
        XRNode node = i == 0 ? XRNode.LeftHand : XRNode.RightHand;
        if (now >= nextBuzz[i])
        {
            nextBuzz[i] = now + 0.06f;
            Buzz(node, 0.06f + 0.3f * hard, 0.05f);
        }
        if (now >= nextSwish[i] && hard > 0.2f)
        {
            nextSwish[i] = now + Mathf.Lerp(0.45f, 0.25f, hard);
            Sfx.Play(strokeSounds, at, 0.2f + 0.45f * hard, 0.85f, 1.15f);
            Stroked++;
        }
        if (now >= nextRing[i] && w >= 0 && top - at.y < 0.35f)
        {
            nextRing[i] = now + 0.2f;
            Vector3 on = new Vector3(at.x, top, at.z);
            Ripple(on, 0.15f + 0.4f * hard);
            if (hard > 0.6f) Splash(on, hard * 0.4f, w, false, 0.4f);
        }
    }

    // Your wake: swimming along the surface, rings spread behind you.
    private void Wake(Vector3 head, float top, Vector3 v)
    {
        float now = Time.time;
        float speed = new Vector2(v.x, v.z).magnitude;
        if (now < nextWake || speed < 0.6f || Mathf.Abs(head.y - top) > 0.6f) return;
        nextWake = now + Mathf.Lerp(0.45f, 0.2f, Mathf.Clamp01(speed / 3f));
        Vector3 behind = new Vector3(head.x, top, head.z) - new Vector3(v.x, 0f, v.z).normalized * 0.3f;
        Ripple(behind, 0.2f + 0.3f * Mathf.Clamp01(speed / 3f));
    }

    // The foot of a fall: rings spreading and spray thrown up while you're near.
    private void Pour(Vector3 head)
    {
        if (pours == null || pours.Length == 0) return;
        float now = Time.time;
        if (now < nextPour) return;
        nextPour = now + UnityEngine.Random.Range(0.25f, 0.45f);
        for (int i = 0; i < pours.Length; i++)
        {
            Vector3 at = transform.TransformPoint(pours[i]);
            if ((at - head).sqrMagnitude > PourWithin * PourWithin) continue;
            Vector3 hit = at + new Vector3(UnityEngine.Random.Range(-0.6f, 0.6f), 0f, UnityEngine.Random.Range(-0.6f, 0.6f));
            float top;
            int w = WaterAt(hit + Vector3.down * 0.05f, 0.5f, out top);
            Ripple(hit, UnityEngine.Random.Range(0.45f, 0.8f), false);
            Splash(hit, UnityEngine.Random.Range(0.3f, 0.55f), w, false, 1.1f);
        }
    }

    private void WatchOthers(Vector3 you, float dt)
    {
        List<NetworkApe> all = NetworkApe.All;
        for (int i = 0; i < all.Count; i++)
        {
            NetworkApe a = all[i];
            if (a == null || a.IsLocal || a.head == null) continue;
            Watch(a, you, dt);
        }
        for (int i = 0; i < TestOthers.Count; i++)
        {
            NetworkApe a = TestOthers[i];
            if (a == null || a.head == null) continue;
            Watch(a, you, dt);
        }
        if (Time.time >= nextForget && others.Count > 0)
        {
            nextForget = Time.time + 5f;
            gone.Clear();
            foreach (KeyValuePair<NetworkApe, Other> kv in others)
            {
                if (kv.Key == null || (!all.Contains(kv.Key) && !TestOthers.Contains(kv.Key))) gone.Add(kv.Key);
            }
            for (int i = 0; i < gone.Count; i++) others.Remove(gone[i]);
        }
    }

    // Another player's ape near you: their body going in (a splash), their hands going in and pulling
    // through the water (splashes, swishes, rings), and their wake.
    private void Watch(NetworkApe a, Vector3 you, float dt)
    {
        Vector3 head = a.head.position;
        Other o;
        if (!others.TryGetValue(a, out o))
        {
            o = new Other();
            others[a] = o;
        }
        if ((head - you).sqrMagnitude > OthersWithin * OthersWithin)
        {
            o.had = false;
            return;
        }
        Vector3 left = a.leftHand != null ? a.leftHand.position : head;
        Vector3 right = a.rightHand != null ? a.rightHand.position : head;
        float top;
        int w = WaterAt(head + Vector3.down * 0.45f, 0f, out top);
        bool headIn = w >= 0;
        float lt, rt;
        int lw = WaterAt(left, 0f, out lt);
        int rw = WaterAt(right, 0f, out rt);
        if (o.had && dt > 0f)
        {
            Vector3 headVel = (head - o.head) / dt;
            if (headVel.sqrMagnitude > 400f) headVel = Vector3.zero;
            if (headIn && !o.headIn)
            {
                Vector3 at = new Vector3(head.x, top, head.z);
                float hard = Mathf.Clamp01((-headVel.y + 0.3f * new Vector2(headVel.x, headVel.z).magnitude) / 6f);
                Sfx.Play(splashSounds, at, 0.7f, 0.9f, 1.1f);
                Splash(at, Mathf.Max(0.35f, hard), w, true, 1.3f + hard);
                Ripple(at, 0.6f + 0.4f * hard);
            }
            OtherHand(o, left, (left - o.left) / dt, headVel, lw >= 0, o.leftIn, lw >= 0 ? lt : top, lw);
            OtherHand(o, right, (right - o.right) / dt, headVel, rw >= 0, o.rightIn, rw >= 0 ? rt : top, rw);
            if (headIn)
            {
                float speed = new Vector2(headVel.x, headVel.z).magnitude;
                float now = Time.time;
                if (now >= o.nextWake && speed > 0.6f && speed < 20f && Mathf.Abs(head.y - top) < 0.6f)
                {
                    o.nextWake = now + 0.35f;
                    Vector3 behind = new Vector3(head.x, top, head.z) - new Vector3(headVel.x, 0f, headVel.z).normalized * 0.3f;
                    Ripple(behind, 0.2f + 0.3f * Mathf.Clamp01(speed / 3f));
                }
            }
        }
        o.head = head;
        o.left = left;
        o.right = right;
        o.headIn = headIn;
        o.leftIn = lw >= 0;
        o.rightIn = rw >= 0;
        o.had = true;
    }

    private void OtherHand(Other o, Vector3 at, Vector3 vel, Vector3 headVel, bool wet, bool wasWet, float top, int w)
    {
        if (vel.sqrMagnitude > 400f) return;
        float now = Time.time;
        if (wet && !wasWet)
        {
            Vector3 on = new Vector3(at.x, top, at.z);
            float hard = Mathf.Clamp01((Mathf.Max(0f, -vel.y) + 0.35f * new Vector2(vel.x, vel.z).magnitude) / 3f);
            if (hard >= 0.08f)
            {
                Sfx.Play(dipSounds, on, 0.2f + 0.45f * hard, 0.9f, 1.15f);
                Splash(on, hard, w, true, 0.5f + 0.6f * hard);
            }
            Ripple(on, 0.15f + 0.7f * hard);
            return;
        }
        if (!wet) return;
        // Pulling through it: relative to their body, as their own strokes are.
        float pull = (vel - headVel).magnitude - strokeFrom;
        if (pull <= 0f) return;
        float hardPull = Mathf.Clamp01(pull / 2.5f);
        if (now >= o.nextSwish && hardPull > 0.2f)
        {
            o.nextSwish = now + Mathf.Lerp(0.45f, 0.25f, hardPull);
            Sfx.Play(strokeSounds, at, 0.15f + 0.35f * hardPull, 0.85f, 1.15f);
        }
        if (now >= o.nextRing && top - at.y < 0.35f)
        {
            o.nextRing = now + 0.2f;
            Ripple(new Vector3(at.x, top, at.z), 0.15f + 0.4f * hardPull);
        }
    }

    // Water thrown up here (strength 0..1): lumps and drops in the water's colour, falling back.
    private void Splash(Vector3 at, float strength, int w, bool count = true, float size = 1f)
    {
        if (count) Splashed++;
        if (!GillaBackroomsSwitch.OnYourSide(at) || !SplashReady()) return;
        Color colour = splashColour;
        if (water != null && w >= 0 && w < water.Length && water[w].colour.a > 0f)
        {
            Color own = water[w].colour;
            colour = Color.Lerp(splashColour, new Color(own.r, own.g, own.b, splashColour.a), 0.5f);
        }
        float s = Mathf.Clamp01(strength);
        if (splashBalls != null) Burst(splashBalls, at, s, Mathf.RoundToInt(3f + 9f * s), 0.05f, 0.14f, colour, size);
        if (splashDrops != null) Burst(splashDrops, at, s, Mathf.RoundToInt(5f + 16f * s), 0.015f, 0.045f, colour, size);
    }

    private bool SplashReady()
    {
        if (splashTried) return splashBalls != null || splashDrops != null;
        splashTried = true;
        splashBalls = SplashSystem("Gilla Splash Balls", splashBall);
        splashDrops = SplashSystem("Gilla Splash Drops", splashDrop);
        return splashBalls != null || splashDrops != null;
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
        main.duration = 1f;
        main.startLifetime = 0.8f;
        main.startSpeed = 0f;
        main.gravityModifier = 1.1f;
        main.simulationSpace = ParticleSystemSimulationSpace.World;
        main.maxParticles = 256;
        main.startRotation3D = mesh != null;
        ParticleSystem.EmissionModule emission = ps.emission;
        emission.enabled = false;
        ParticleSystem.ShapeModule shape = ps.shape;
        shape.enabled = false;
        ParticleSystem.SizeOverLifetimeModule sol = ps.sizeOverLifetime;
        sol.enabled = true;
        sol.size = new ParticleSystem.MinMaxCurve(1f, new AnimationCurve(new Keyframe(0f, 1f), new Keyframe(0.7f, 0.8f), new Keyframe(1f, 0.1f)));
        ParticleSystemRenderer r = go.GetComponent<ParticleSystemRenderer>();
        if (r != null)
        {
            if (mesh != null)
            {
                r.renderMode = ParticleSystemRenderMode.Mesh;
                r.mesh = mesh;
            }
            else
            {
                r.renderMode = ParticleSystemRenderMode.Billboard;
            }
            Material m = splashMaterial;
            if (m == null)
            {
                if (splashMade == null)
                {
                    Shader sh = Shader.Find("Universal Render Pipeline/Particles/Unlit");
                    if (sh == null) sh = Shader.Find("Sprites/Default");
                    if (sh != null) splashMade = new Material(sh);
                }
                m = splashMade;
            }
            if (m != null) r.sharedMaterial = m;
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            r.receiveShadows = false;
        }
        ps.Play();
        return ps;
    }

    private static void Burst(ParticleSystem ps, Vector3 at, float strength, int count, float small, float big, Color colour, float size = 1f)
    {
        if (ps == null || count <= 0) return;
        ParticleSystem.EmitParams ep = new ParticleSystem.EmitParams();
        float up = 1.2f + 2.6f * strength;
        float outward = 0.4f + 1.4f * strength;
        for (int i = 0; i < count; i++)
        {
            Vector2 d = UnityEngine.Random.insideUnitCircle;
            ep.position = at + new Vector3(d.x, 0f, d.y) * (0.12f * size);
            Vector2 o = d.sqrMagnitude > 1e-4f ? d.normalized : UnityEngine.Random.insideUnitCircle.normalized;
            ep.velocity = Vector3.up * (up * UnityEngine.Random.Range(0.5f, 1.1f) * Mathf.Sqrt(size)) + new Vector3(o.x, 0f, o.y) * (outward * UnityEngine.Random.Range(0.3f, 1f));
            ep.startSize = UnityEngine.Random.Range(small, big) * size;
            ep.startLifetime = UnityEngine.Random.Range(0.45f, 0.9f);
            ep.startColor = colour;
            ep.rotation3D = new Vector3(UnityEngine.Random.Range(0f, 360f), UnityEngine.Random.Range(0f, 360f), UnityEngine.Random.Range(0f, 360f));
            ps.Emit(ep, 1);
        }
    }

    // A ring on the water here (GillaWaterSim's waves, while they run near you).
    private static void Ripple(Vector3 at, float strength, bool count = true)
    {
        GillaWaterSim.Drop(at, strength);
        if (count) Rippled++;
    }

    private static void Buzz(XRNode hand, float strength, float seconds)
    {
        InputDevice device = InputDevices.GetDeviceAtXRNode(hand);
        if (!device.isValid) return;
        device.SendHapticImpulse(0, Mathf.Clamp01(strength), seconds);
        Buzzed++;
    }

    // For GillaWaterSim: the box of water at your eye (or near it, within its reach), as its solid map's
    // rect (its world corner x, z, then 1 / its size), OpenWater mapping onto it.
    public bool WaveArea(Vector3 eye, out Vector4 rect)
    {
        rect = Vector4.zero;
        if (water == null || water.Length == 0) return false;
        Vector3 p = transform.InverseTransformPoint(eye);
        int best = -1;
        float bestD = WaveWithin * WaveWithin;
        for (int i = 0; i < water.Length; i++)
        {
            Water box = water[i];
            if (p.y < box.min.y - 2f || p.y > box.max.y + 8f) continue;
            float dx = Mathf.Max(0f, Mathf.Max(box.min.x - p.x, p.x - box.max.x));
            float dz = Mathf.Max(0f, Mathf.Max(box.min.z - p.z, p.z - box.max.z));
            float d = dx * dx + dz * dz + Mathf.Max(0f, p.y - box.max.y) * 0.25f;
            if (d < bestD)
            {
                bestD = d;
                best = i;
            }
        }
        if (best < 0) return false;
        Vector3 a = transform.TransformPoint(water[best].min);
        Vector3 b = transform.TransformPoint(water[best].max);
        float x0 = Mathf.Min(a.x, b.x);
        float z0 = Mathf.Min(a.z, b.z);
        float sx = Mathf.Max(Mathf.Abs(b.x - a.x), 0.01f);
        float sz = Mathf.Max(Mathf.Abs(b.z - a.z), 0.01f);
        rect = new Vector4(x0, z0, 1f / sx, 1f / sz);
        return true;
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void Forget()
    {
        InWater = false;
        SentBackAt = -100f;
        SprungAt = -100f;
        Splashed = 0;
        Rippled = 0;
        Stroked = 0;
        Buzzed = 0;
        TestOthers.Clear();
        all.Clear();
        openWater = null;
    }

    // Which water holds p (world; down to `below` under its floor), and its surface (world height); -1 for none.
    private int WaterAt(Vector3 p, float below, out float top)
    {
        return WaterAt(p, below, 0f, out top);
    }

    // The same, also counting p up to `above` over the surface.
    private int WaterAt(Vector3 p, float below, float above, out float top)
    {
        top = 0f;
        if (water == null) return -1;
        Vector3 q = transform.InverseTransformPoint(p);
        for (int i = 0; i < water.Length; i++)
        {
            Water w = water[i];
            if (q.x < w.min.x || q.x > w.max.x || q.z < w.min.z || q.z > w.max.z) continue;
            if (q.y < w.min.y - below || q.y > w.max.y + above) continue;
            top = transform.TransformPoint(new Vector3(q.x, w.max.y, q.z)).y;
            return i;
        }
        return -1;
    }

    // At the desk (testing without a headset) you're let in anywhere.
    private static bool LetInAtTheDesk()
    {
        return !XRSettings.isDeviceActive;
    }

    private bool KeptOut(Vector3 p)
    {
        if (keepOut == null || keepOut.Length == 0 || level <= 0) return false;
        Vector3 q = transform.InverseTransformPoint(p);
        bool inside = false;
        for (int i = 0; i < keepOut.Length; i++)
        {
            if (keepOut[i].Contains(q))
            {
                inside = true;
                break;
            }
        }
        if (!inside) return false;
        if (GillaLevel.Level >= level) return false;
        if (LetInAtTheDesk())
        {
            if (Time.time - letInNoted > 30f)
            {
                letInNoted = Time.time;
                Debug.Log("[GillaCaveWater] let in at the desk (level " + GillaLevel.Level + " of " + level + ")");
            }
            return false;
        }
        return true;
    }

    // The tint over your view.
    private void Veil(bool on, Transform head)
    {
        if (!on)
        {
            if (veil != null && veil.enabled) veil.enabled = false;
            return;
        }
        if (veil == null)
        {
            GameObject quad = GameObject.CreatePrimitive(PrimitiveType.Quad);
            quad.name = "Gilla Water Veil";
            Collider c = quad.GetComponent<Collider>();
            if (c != null) Destroy(c);
            Shader shader = Shader.Find("Sprites/Default");
            veilMat = new Material(shader != null ? shader : Shader.Find("Hidden/Internal-Colored"));
            veilMat.color = tint;
            veilMat.renderQueue = 4000;
            veil = quad.GetComponent<Renderer>();
            veil.sharedMaterial = veilMat;
            veil.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            veil.receiveShadows = false;
        }
        Transform t = veil.transform;
        if (t.parent != head)
        {
            t.SetParent(head, false);
            t.localPosition = new Vector3(0f, 0f, 0.12f);
            t.localRotation = Quaternion.identity;
            t.localScale = new Vector3(0.6f, 0.6f, 1f);
        }
        if (veilMat != null) veilMat.color = tint;
        veil.enabled = true;
    }

    // What drifts in the water round your head, and your bubbles.
    private void Specks(bool on, Transform head)
    {
        if (!on)
        {
            if (specks != null && specks.isEmitting) specks.Stop(true, ParticleSystemStopBehavior.StopEmitting);
            if (bubbles != null && bubbles.isEmitting) bubbles.Stop(true, ParticleSystemStopBehavior.StopEmitting);
            return;
        }
        if (specks == null)
        {
            specks = Drift("Gilla Water Specks", head, speckColour, new ParticleSystem.MinMaxCurve(3f, 6f), new ParticleSystem.MinMaxCurve(0.01f, 0.05f), new ParticleSystem.MinMaxCurve(0.004f, 0.012f), 120, 30f, 1.2f, -0.002f);
        }
        if (bubbles == null)
        {
            bubbles = Drift("Gilla Water Bubbles", head, bubbleColour, new ParticleSystem.MinMaxCurve(1f, 2f), new ParticleSystem.MinMaxCurve(0.2f, 0.4f), new ParticleSystem.MinMaxCurve(0.006f, 0.018f), 40, 6f, 0.08f, -0.08f);
        }
        if (specks != null && !specks.isEmitting) specks.Play();
        if (bubbles != null && !bubbles.isEmitting) bubbles.Play();
    }

    private ParticleSystem Drift(string name, Transform head, Color colour, ParticleSystem.MinMaxCurve life, ParticleSystem.MinMaxCurve speed, ParticleSystem.MinMaxCurve size, int most, float rate, float radius, float gravity)
    {
        if (head == null) return null;
        GameObject go = new GameObject(name);
        go.transform.SetParent(head, false);
        ParticleSystem ps = go.AddComponent<ParticleSystem>();
        ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
        ParticleSystem.MainModule main = ps.main;
        main.startLifetime = life;
        main.startSpeed = speed;
        main.startSize = size;
        main.startColor = colour;
        main.maxParticles = most;
        main.gravityModifier = gravity;
        main.simulationSpace = ParticleSystemSimulationSpace.World;
        main.playOnAwake = false;
        ParticleSystem.EmissionModule emission = ps.emission;
        emission.rateOverTime = rate;
        ParticleSystem.ShapeModule shape = ps.shape;
        shape.shapeType = ParticleSystemShapeType.Sphere;
        shape.radius = radius;
        ParticleSystemRenderer r = go.GetComponent<ParticleSystemRenderer>();
        if (r != null)
        {
            if (speckMaterial != null) r.sharedMaterial = speckMaterial;
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            r.receiveShadows = false;
        }
        return ps;
    }

    private void OnDestroy()
    {
        if (veil != null) Destroy(veil.gameObject);
        if (veilMat != null) Destroy(veilMat);
        if (specks != null) Destroy(specks.gameObject);
        if (bubbles != null) Destroy(bubbles.gameObject);
        if (splashBalls != null) Destroy(splashBalls.gameObject);
        if (splashDrops != null) Destroy(splashDrops.gameObject);
        if (splashMade != null) Destroy(splashMade);
        if (muffle != null) Destroy(muffle);
        if (Swimming) InWater = false;
        all.Remove(this);
    }

    private static Transform Head(Player gt)
    {
        NetworkBootstrap boot = NetworkBootstrap.Instance;
        if (boot != null && boot.head != null) return boot.head;
        Camera cam = Camera.main;
        if (cam != null) return cam.transform;
        return gt.headCollider != null ? gt.headCollider.transform : null;
    }

    private static Vector3 Hand(Player gt, int h)
    {
        Transform t = h == 0 ? gt.leftHandFollower : gt.rightHandFollower;
        return t != null ? t.position : gt.transform.position;
    }

    // Which way a hand's palm faces (the controller's: the left's palm to its right, the right's to its left).
    private static Vector3 Palm(Player gt, int h)
    {
        Transform t = h == 0 ? gt.leftHandTransform : gt.rightHandTransform;
        if (t == null) return Vector3.zero;
        return t.rotation * (h == 0 ? Vector3.right : Vector3.left);
    }
}
