// ORIGINAL PROJECT ATTRIBUTION
// Project made by Tdiz (https://github.com/Tdiz-1). This notice must not be removed.
// Please preserve the original developer credits and attribution.
// This project contains substantial restoration, development,
// optimization, and implementation work by the credited developer.
// Future modifications and contributions should retain existing
// attribution and acknowledge the original work.

// Rebuilt from the decompiled build (round 3).
// A head squeezed in a fist. Whoever squeezes says so every frame (Say: the ape, or the body, and how hard, 0 to 1);
// the head's bone swells and wobbles (its across / up / front axes by their own springs, Looks keyed on how hard),
// the eyes bulge and turn, the mouth opens and screams, and the fur's rim glows (Edge). A Brute's own fists do it to
// whatever they hold (Watch / Squeezes): a held ape, a held dummy or a held body; held too long or once the head
// bursts, that fist is spent until it lets go. When nobody says anything for a while the head springs back (Step)
// and is put back as it was (Back). The torso is squashed by GillaSquish at the same time (Say passes it on).
// Heads that would swell into your own view are held back from the camera for the frame (HoldBack, put back
// before anything else runs next frame by GillaSqueezeFirst).
using System;
using System.Collections.Generic;
using UnityEngine;
using Object = UnityEngine.Object;

[DefaultExecutionOrder(110)]
public class GillaSqueeze : MonoBehaviour
{
    // How a head looks at a squeeze: at (how hard, 0 to 1), how much wider, how far the eyes bulge, how open the
    // mouth, each eye's size (one, other) and turn (degrees about the gaze's up and side).
    private readonly struct Look
    {
        public readonly float at;
        public readonly float wide;
        public readonly float bulge;
        public readonly float mouth;
        public readonly float one;
        public readonly float other;
        public readonly Vector2 oneTurn;
        public readonly Vector2 otherTurn;

        public Look(float at, float wide, float bulge, float mouth, float one, float other, Vector2 oneTurn, Vector2 otherTurn)
        {
            this.at = at;
            this.wide = wide;
            this.bulge = bulge;
            this.mouth = mouth;
            this.one = one;
            this.other = other;
            this.oneTurn = oneTurn;
            this.otherTurn = otherTurn;
        }

        public static Look Between(in Look a, in Look b, float k)
        {
            k = Mathf.Clamp01(k);
            return new Look(
                a.at + (b.at - a.at) * k,
                a.wide + (b.wide - a.wide) * k,
                a.bulge + (b.bulge - a.bulge) * k,
                a.mouth + (b.mouth - a.mouth) * k,
                a.one + (b.one - a.one) * k,
                a.other + (b.other - a.other) * k,
                a.oneTurn + (b.oneTurn - a.oneTurn) * k,
                a.otherTurn + (b.otherTurn - a.otherTurn) * k);
        }
    }

    // A head being squeezed: its bone as it was, the axes its scale is shared over, its skin, eyes and mouth shapes,
    // and the springs.
    private sealed class Head
    {
        public Dismemberment ape;
        public GillaCorpse body;
        public Transform bone;
        public Vector3 rest;
        public Vector3 across;
        public Vector3 up;
        public Vector3 front;
        public Vector3 at;
        public Quaternion turn;
        public SkinnedMeshRenderer skin;
        public SkinnedMeshRenderer trunk;
        public float edge;
        public Bounds reach;
        public ApeFace face;
        public readonly List<(SkinnedMeshRenderer skin, int mouth, int scream, int bulge)> skins = new List<(SkinnedMeshRenderer, int, int, int)>();
        public Transform eyeL;
        public Transform eyeR;
        public Vector3 eyeRestL;
        public Vector3 eyeRestR;
        public Vector3 gaze;
        public Vector3 side;
        public Vector3 lift;
        public Quaternion eyeTurnL;
        public Quaternion eyeTurnR;
        public Transform ballL;
        public Transform ballR;
        public Vector3 posed;
        public Vector3 back;
        public bool heldBack;
        public bool seenBack;
        public bool flip;
        public float seed;
        public float k;
        public float down;
        public int said = -1;
        public float size = 1f;
        public float sizeV;
        public float wide;
        public float wideV;
        public float one = 1f;
        public float oneV;
        public float other = 1f;
        public float otherV;
        public float bulge;
        public float mouth;
        public float on;
        public Vector2 oneTurn;
        public Vector2 otherTurn;
    }

    // A Brute's fist: pressed (with a little give), whether it has something, spent (held too long or burst),
    // whether what it holds has no head of its own (and burst), what it holds, and for how long.
    private sealed class Hand
    {
        public bool pressed;
        public bool had;
        public bool spent;
        public bool headless;
        public bool burst;
        public Object on;
        public float held;
    }

    private static readonly Look[] Looks = new Look[4]
    {
        new Look(0f, 0f, 0f, 0f, 1f, 1f, Vector2.zero, Vector2.zero),
        new Look(0.35f, 0.05f, 0.45f, 0.15f, 1.2f, 1.05f, new Vector2(-20f, 4f), new Vector2(-20f, -4f)),
        new Look(0.7f, 0.09f, 0.85f, 0.5f, 1.15f, 1.4f, new Vector2(14f, -20f), new Vector2(28f, 20f)),
        new Look(1f, 0.13f, 0.6f, 1f, 1.35f, 0.95f, new Vector2(30f, 24f), new Vector2(10f, -26f)),
    };

    private static readonly int EdgeWidth = Shader.PropertyToID("_EdgeWidth");
    private static readonly int EdgeSide = Shader.PropertyToID("_RimSide");
    private static readonly int EdgeReach = Shader.PropertyToID("_RimReach");
    private static readonly int StainMap = Shader.PropertyToID("_StainMap");
    private static readonly Vector4 BigSide = new Vector4(1f, 1.4f, 0f, 0f);
    private static MaterialPropertyBlock block;
    private static readonly List<Head> heads = new List<Head>();
    private static readonly Dictionary<(int player, bool right), Hand> hands = new Dictionary<(int, bool), Hand>();

    // Your own squeezes go through the others' path too (to try it alone).
    public static bool TestAsOthers;

    // How many heads are being squeezed.
    public static int About => heads.Count;

    // How big a head is at a squeeze (1 to 1.6 times).
    public static float SizeAt(float k)
    {
        return Mathf.Pow(1.6f, Mathf.Clamp01(k));
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void Make()
    {
        heads.Clear();
        hands.Clear();
        TestAsOthers = false;
        GameObject go = new GameObject("GillaSqueeze");
        Object.DontDestroyOnLoad(go);
        go.AddComponent<GillaSqueeze>();
        go.AddComponent<GillaSqueezeFirst>();
    }

    // Your own squeeze (not when you're trying it as the others').
    public static void Mine(Dismemberment ape, GillaCorpse body, float k)
    {
        if (TestAsOthers) return;
        Say(ape, body, k);
    }

    // This ape's (or body's) head is squeezed this hard this frame (and its torso: GillaSquish).
    private static void Say(Dismemberment ape, GillaCorpse body, float k)
    {
        if (ape == null && body == null) return;
        GillaSquish.Say(ape, body, k);
        Head found = null;
        foreach (Head h in heads)
        {
            if (h.ape == ape && h.body == body)
            {
                found = h;
                break;
            }
        }
        if (found == null)
        {
            found = HeadOf(ape, body);
            if (found == null) return;
            heads.Add(found);
        }
        found.k = Mathf.Clamp01(k);
        found.said = Time.frameCount;
    }

    // How big this ape's head is right now (1 when it isn't squeezed).
    public static float SizeOf(Dismemberment ape)
    {
        foreach (Head h in heads)
        {
            if (h.ape == ape && ape != null) return h.size;
        }
        return 1f;
    }

    // Stop squeezing this ape (its head put back as it was); headOnly leaves the torso to GillaSquish.
    public static void Done(Dismemberment ape, bool headOnly = false)
    {
        if (!headOnly) GillaSquish.Done(ape);
        for (int i = heads.Count - 1; i >= 0; i--)
        {
            if (heads[i].ape == ape && ape != null)
            {
                Back(heads[i]);
                heads.RemoveAt(i);
            }
        }
    }

    public static void Done(GillaCorpse body, bool headOnly = false)
    {
        if (!headOnly) GillaSquish.Done(body);
        for (int i = heads.Count - 1; i >= 0; i--)
        {
            if (heads[i].body == body && body != null)
            {
                Back(heads[i]);
                heads.RemoveAt(i);
            }
        }
    }

    private static bool HeadOff(Dismemberment ape)
    {
        if (ape == null) return true;
        return ape.IsTorn(ApePart.Head);
    }

    private static bool HeadOff(GillaCorpse body)
    {
        if (body == null) return true;
        if (!body.Has(GillaCorpse.Part(ApePart.Head))) return true;
        return body.IsOff(GillaCorpse.Part(ApePart.Head));
    }

    // A head to squeeze: its skin's "head" bone, the bind pose's axes (how the bone's local axes share the
    // head's across / up / front), its fur's bounds (grown so the swelling isn't culled), its eyes, and the skins
    // with a mouth or eye shape (when there's no ApeFace to draw them).
    private static Head HeadOf(Dismemberment ape, GillaCorpse body)
    {
        Head h = new Head();
        h.ape = ape;
        h.body = body;
        h.flip = UnityEngine.Random.value < 0.5f;
        h.seed = UnityEngine.Random.value * 50f;
        if (ape != null)
        {
            Dismemberment.Part p = ape.Find(ApePart.Head);
            if (p == null || p.torn) return null;
            if (p.renderer == null) return null;
            h.skin = p.renderer;
            h.face = h.skin.GetComponentInParent<ApeFace>(true);
        }
        else
        {
            if (HeadOff(body)) return null;
            h.skin = body.HeadSkin;
        }
        if (h.skin == null) return null;
        Mesh mesh = h.skin.sharedMesh;
        if (mesh == null) return null;
        Transform[] bones = h.skin.bones;
        int i = Array.FindIndex(bones, t => t != null && t.name == "head");
        Matrix4x4[] bindposes = mesh.bindposes;
        if (i < 0 || i >= bindposes.Length) return null;
        h.bone = bones[i];
        if (h.bone == null) return null;
        h.rest = h.bone.localScale;
        h.at = h.bone.localPosition;
        h.turn = h.bone.localRotation;
        Matrix4x4 bind = bindposes[i];
        h.side = Vector3.Normalize(bind.MultiplyVector(Vector3.right));
        h.lift = Vector3.Normalize(bind.MultiplyVector(Vector3.up));
        h.gaze = Vector3.Normalize(bind.MultiplyVector(Vector3.forward));
        // How much each of the bone's local axes lies across, up and forward on the head.
        Vector3 s2 = Vector3.Scale(h.side, h.side);
        Vector3 l2 = Vector3.Scale(h.lift, h.lift);
        Vector3 g2 = Vector3.Scale(h.gaze, h.gaze);
        Vector3 sum = s2 + l2 + g2;
        sum.x = Mathf.Max(sum.x, 1e-6f);
        sum.y = Mathf.Max(sum.y, 1e-6f);
        sum.z = Mathf.Max(sum.z, 1e-6f);
        h.across = new Vector3(s2.x / sum.x, s2.y / sum.y, s2.z / sum.z);
        h.up = new Vector3(l2.x / sum.x, l2.y / sum.y, l2.z / sum.z);
        h.front = new Vector3(g2.x / sum.x, g2.y / sum.y, g2.z / sum.z);
        h.reach = h.skin.localBounds;
        h.skin.localBounds = new Bounds(h.reach.center, h.reach.size * 2.1f);
        h.ballL = Array.Find(bones, t => t != null && t.name == "eye_L");
        h.ballR = Array.Find(bones, t => t != null && t.name == "eye_R");
        GameObject owner = ape != null ? ape.gameObject : body.gameObject;
        SkinnedMeshRenderer[] all = owner.GetComponentsInChildren<SkinnedMeshRenderer>(true);
        h.trunk = Array.Find(all, s => s != null && s.name == "Gilla_Torso");
        if (h.face == null)
        {
            for (int j = 0; j < all.Length; j++)
            {
                SkinnedMeshRenderer s = all[j];
                if (s == null || s.sharedMesh == null) continue;
                int m = s.sharedMesh.GetBlendShapeIndex("MouthOpen");
                int sc = s.sharedMesh.GetBlendShapeIndex("Scream");
                int b = s.sharedMesh.GetBlendShapeIndex("EyesBulge");
                if (m >= 0 || sc >= 0 || b >= 0)
                {
                    h.skins.Add((s, m, sc, b));
                }
            }
            h.eyeL = h.ballL;
            h.eyeR = h.ballR;
            if (h.eyeL != null)
            {
                h.eyeRestL = h.eyeL.localScale;
                h.eyeTurnL = h.eyeL.localRotation;
            }
            if (h.eyeR != null)
            {
                h.eyeRestR = h.eyeR.localScale;
                h.eyeTurnR = h.eyeR.localRotation;
            }
        }
        if (body != null)
        {
            body.LimbStill(GillaCorpse.Part(ApePart.Head), true);
        }
        return h;
    }

    // Every Brute's fists (the others', and yours when trying it as theirs) squeeze what they hold.
    private static void Watch(float dt)
    {
        foreach (NetworkApe ape in NetworkApe.All)
        {
            if (ape == null) continue;
            if (ape.IsLocal && !TestAsOthers) continue;
            if (ape.fingersL != null && ape.fingersR != null && ape.IsDrawnAs("Brute"))
            {
                Squeezes(ape, false, ape.fingersL.trigger, dt);
                Squeezes(ape, true, ape.fingersR.trigger, dt);
            }
            else if (hands.Count > 0)
            {
                hands.Remove((ape.owner, false));
                hands.Remove((ape.owner, true));
            }
        }
    }

    // One Brute fist: pressed past 0.6 (let go under 0.35) it squeezes what it holds (an ape it carries, a dummy,
    // a body); held for 1.2 s it's as hard as it goes; past 1.8 s, or once the head is off or burst, it's spent
    // until the fist opens again.
    private static void Squeezes(NetworkApe by, bool right, float trigger, float dt)
    {
        if (by == null) return;
        (int, bool) key = (by.owner, right);
        if (!hands.TryGetValue(key, out Hand h))
        {
            if (trigger <= 0.6f) return;
            h = new Hand();
            hands[key] = h;
        }
        h.pressed = (h.pressed ? 0.35f : 0.6f) < trigger;
        if (!h.pressed)
        {
            h.on = null;
            h.had = false;
            h.spent = false;
            h.held = 0f;
            return;
        }
        if (h.spent) return;

        NetworkApe ape = null;
        GillaDummy dummy = null;
        GillaCorpse body = null;
        Transform hand = by.HandOf(right);
        if (hand != null)
        {
            foreach (NetworkApe other in NetworkApe.All)
            {
                if (other != null && other != by && other.HolderHand == hand)
                {
                    ape = other;
                    break;
                }
            }
        }
        if (ape == null)
        {
            foreach (GillaDummy d in GillaDummy.All)
            {
                if (d != null && d.Alive && d.HeldBy(by.ownerRef, right))
                {
                    dummy = d;
                    break;
                }
            }
        }
        if (ape == null && dummy == null)
        {
            body = GillaCorpse.BodyIn(by.owner, right);
        }
        Object target = ape != null ? (Object)ape : (dummy != null ? (Object)dummy : body);
        if (target == null)
        {
            h.on = null;
            h.held = 0f;
            return;
        }
        if (target != h.on)
        {
            if (h.had && body != null && body.Burst)
            {
                h.spent = true;
                return;
            }
            h.on = target;
            h.held = 0f;
            h.had = true;
            h.headless = body != null && HeadOff(body);
            h.burst = h.headless && body.Burst;
        }
        h.held += dt;

        bool spent;
        if (ape != null)
        {
            spent = (!ape.IsLocal && HeadOff(ape.tearing)) || (ape.IsLocal && ape.IsTorn(ApePart.Head));
        }
        else if (dummy != null)
        {
            spent = HeadOff(dummy.tearing);
        }
        else if (h.headless)
        {
            // A body with no head on it: spent once it bursts in the fist (not if it was burst already).
            spent = !h.burst && h.held > 1.2f && body.Burst;
        }
        else
        {
            spent = HeadOff(body);
        }
        if (spent || h.held > 1.8f)
        {
            h.spent = true;
            return;
        }

        float k = h.held / 1.2f;
        if (ape == null)
        {
            Say(dummy != null ? dummy.tearing : null, body, k);
            return;
        }
        if (ape.IsLocal)
        {
            // Yourself, tried as the others: every copy of your body.
            NetworkBootstrap rig = NetworkBootstrap.Instance;
            if (rig == null || rig.tearing == null || rig.tearing.copies == null) return;
            Dismemberment[] copies = rig.tearing.copies;
            for (int i = 0; i < copies.Length; i++)
            {
                if (copies[i] != null && !HeadOff(copies[i]))
                {
                    Say(copies[i], null, k);
                }
            }
            return;
        }
        Say(ape.tearing, null, k);
    }

    private void LateUpdate()
    {
        Watch(Time.deltaTime);
        for (int i = heads.Count - 1; i >= 0; i--)
        {
            Head h = heads[i];
            if (h.bone == null || h.skin == null)
            {
                Edge(h, 0f);
                heads.RemoveAt(i);
                continue;
            }
            bool off = h.ape != null ? HeadOff(h.ape) : HeadOff(h.body);
            if (!off && Step(h, Time.deltaTime))
            {
                Pose(h);
                continue;
            }
            Back(h);
            heads.RemoveAt(i);
        }
    }

    // A stiff damped spring, stepped in slices of at most 7 ms (dt capped at 0.1 s).
    internal static void Springs(ref float x, ref float v, float to, float dt)
    {
        dt = Mathf.Min(dt, 0.1f);
        int n = Mathf.Max(1, Mathf.CeilToInt(dt / 0.007f));
        float step = dt / n;
        for (int i = 0; i < n; i++)
        {
            v += step * ((to - x) * 1296f + v * -21.6f);
            x += step * v;
        }
    }

    // The look at this squeeze: between the two Looks either side of it.
    private static Look LookAt(float k)
    {
        int i = 0;
        while (i + 1 < Looks.Length - 1 && Looks[i + 1].at < k)
        {
            i++;
        }
        Look a = Looks[i];
        Look b = Looks[i + 1];
        float t = 0f;
        if (a.at != b.at)
        {
            t = Mathf.Clamp01((k - a.at) / (b.at - a.at));
        }
        return Look.Between(a, b, t);
    }

    // The springs a frame on. False once it's let go and back as it was (or nobody's said anything for 1.2 s).
    private static bool Step(Head h, float dt)
    {
        int frame = Time.frameCount;
        bool said = h.said == frame;
        float k;
        if (said)
        {
            k = h.k;
            h.down = 0f;
        }
        else
        {
            k = 0f;
            h.k = 0f;
            h.down += dt;
        }
        Look look = LookAt(k);
        Springs(ref h.size, ref h.sizeV, SizeAt(h.k), dt);
        Springs(ref h.wide, ref h.wideV, look.wide, dt);
        Springs(ref h.one, ref h.oneV, look.one, dt);
        Springs(ref h.other, ref h.otherV, look.other, dt);
        float d = Mathf.Min(dt, 0.1f);
        float a = Mathf.Clamp01(1f - Mathf.Exp(d * -26f));
        h.oneTurn += (look.oneTurn - h.oneTurn) * a;
        h.otherTurn += (look.otherTurn - h.otherTurn) * a;
        h.bulge = Mathf.MoveTowards(h.bulge, look.bulge, d * 9f);
        h.mouth = Mathf.MoveTowards(h.mouth, look.mouth, d * 9f);
        h.on = Mathf.MoveTowards(h.on, said ? 1f : 0f, d * (said ? 6f : 4f));
        if (said) return true;
        if (Mathf.Abs(h.size - 1f) < 0.005f && Mathf.Abs(h.sizeV) < 0.1f && Mathf.Abs(h.wide) < 0.005f && h.on <= 0f)
        {
            return false;
        }
        return h.down < 1.2f;
    }

    // The head as squeezed: its bone's scale (with a shiver the harder it's squeezed), the eyes, the mouth and
    // the rim.
    private static void Pose(Head h)
    {
        float k = h.k;
        float t = Time.time * 34f + h.seed;
        float n1 = Mathf.PerlinNoise(t, 3.1f);
        float n2 = Mathf.PerlinNoise(t, 17.7f);
        float shiver = k * 0.05f * k * k;
        float a = h.size * (h.wide + 1f) + (n1 * 2f - 1f) * shiver;
        float b = h.size * (1f - h.wide) + (n2 * 2f - 1f) * shiver;
        float c = h.size * (h.wide * 0.3f + 1f);
        Vector3 by = h.across * a + h.up * b + h.front * c;
        h.bone.localScale = Vector3.Scale(h.rest, by);
        if (h.body != null && !GillaPull.HeadMoved(h.bone, out Vector3 _))
        {
            h.bone.localPosition = h.at;
            h.bone.localRotation = h.turn;
        }
        float one, other;
        Vector2 oneTurn, otherTurn;
        if (h.flip)
        {
            one = h.other;
            other = h.one;
            oneTurn = h.otherTurn;
            otherTurn = h.oneTurn;
        }
        else
        {
            one = h.one;
            other = h.other;
            oneTurn = h.oneTurn;
            otherTurn = h.otherTurn;
        }
        HoldBack(h, one, other);
        float swell = Mathf.Abs(h.size - 1f) / 0.2f;
        if (swell > 1f) swell = 1f;
        float fading = h.edge + Time.deltaTime * -4f;
        Edge(h, swell > fading ? swell : fading);
        if (h.face != null)
        {
            h.face.Squeezed = new ApeFace.Squeeze { on = h.on, bulge = h.bulge, mouth = h.mouth, sizeL = one, sizeR = other, turnL = oneTurn, turnR = otherTurn };
            return;
        }
        ApeFace.Mouth(h.mouth, out float open, out float scream);
        foreach ((SkinnedMeshRenderer skin, int mouth, int screamAt, int bulge) s in h.skins)
        {
            if (s.skin == null) continue;
            if (s.mouth >= 0) s.skin.SetBlendShapeWeight(s.mouth, open * 100f);
            if (s.screamAt >= 0) s.skin.SetBlendShapeWeight(s.screamAt, scream * 100f);
            if (s.bulge >= 0) s.skin.SetBlendShapeWeight(s.bulge, h.bulge * 100f);
        }
        if (h.eyeL != null)
        {
            h.eyeL.localScale = h.eyeRestL * one;
            h.eyeL.localRotation = ApeFace.Turned(h.gaze, h.side, h.lift, oneTurn) * h.eyeTurnL;
        }
        if (h.eyeR != null)
        {
            h.eyeR.localScale = h.eyeRestR * other;
            h.eyeR.localRotation = ApeFace.Turned(h.gaze, -h.side, h.lift, otherTurn) * h.eyeTurnR;
        }
    }

    // The rim's glow on the head's fur (thinner the bigger the head) and on the torso's.
    private static void Edge(Head h, float k)
    {
        if (!(k > 0f) && !(h.edge > 0f)) return;
        h.edge = k;
        float width = 1f;
        if (k > 0f)
        {
            width = 1f / (h.size < 1f ? 1f : h.size);
        }
        Edge(h.skin, k, width, 0.64f);
        Edge(h.trunk, k, 1f, 3f);
    }

    private static void Edge(SkinnedMeshRenderer skin, float k, float width, float reach)
    {
        if (skin == null) return;
        if (block == null) block = new MaterialPropertyBlock();
        skin.GetPropertyBlock(block, 0);
        if (!(k > 0f) && !block.HasTexture(StainMap) && !block.HasColor(CosmeticSkin.FurColor))
        {
            // Nothing else is drawn through the block: let it go.
            skin.SetPropertyBlock(null, 0);
            return;
        }
        Material mat = skin.sharedMaterial;
        if (mat == null) return;
        if (!mat.HasProperty(EdgeReach)) return;
        block.SetFloat(EdgeWidth, mat.GetFloat(EdgeWidth) * width);
        Vector4 sideWas = mat.GetVector(EdgeSide);
        block.SetVector(EdgeSide, sideWas + (BigSide - sideWas) * Mathf.Clamp01(k));
        float reachWas = mat.GetFloat(EdgeReach);
        block.SetFloat(EdgeReach, reachWas + (reach - reachWas) * Mathf.Clamp01(k));
        skin.SetPropertyBlock(block, 0);
    }

    // A fur material drawn over a squeezed skin (a cosmetic's) takes the skin's rim.
    public static void EdgeToo(SkinnedMeshRenderer skin, Material fur)
    {
        if (skin == null || fur == null) return;
        if (!fur.HasProperty(EdgeReach)) return;
        foreach (Head h in heads)
        {
            if (h.skin != skin) continue;
            if (h.edge <= 0f) continue;
            skin.GetPropertyBlock(block, 0);
            if (!block.HasFloat(EdgeReach)) continue;
            fur.SetFloat(EdgeWidth, block.GetFloat(EdgeWidth));
            fur.SetVector(EdgeSide, block.GetVector(EdgeSide));
            fur.SetFloat(EdgeReach, block.GetFloat(EdgeReach));
            return;
        }
    }

    // A swollen head (or its eyes) that would come into the camera is moved back out of it for this frame.
    private static void HoldBack(Head h, float left, float right)
    {
        PutBack(h);
        h.seenBack = false;
        Camera looker = Camera.main;
        if (looker == null) return;
        if (h.size <= 1f) return;
        Vector3 eye = looker.transform.position;
        Vector3 scale = h.bone.lossyScale;
        Vector3 by = Vector3.zero;
        float clear = Mathf.Abs(looker.transform.lossyScale.x) * 0.22f;
        float camScale = Mathf.Abs(looker.transform.lossyScale.x);
        Vector3 headAt = h.bone.position;
        float big = (Mathf.Abs(scale.x) + Mathf.Abs(scale.y) + Mathf.Abs(scale.z)) / 3f;
        Vector3 middle = headAt + h.bone.TransformDirection(h.lift) * (big * 0.05f);
        float far = big + clear;
        if ((middle - eye).sqrMagnitude > far * far * 4f) return;
        float ball = big * (h.bulge * 0.0195f + 0.0222f);
        float roundL = ball * left;
        float roundR = ball * right;
        float roundMiddle = big * 0.1f;
        for (int pass = 0; pass < 3; pass++)
        {
            float most = 0f;
            Vector3 way = Vector3.zero;
            Near(middle, roundMiddle, ref by, eye, clear, looker, ref most, ref way);
            if (h.ballL != null) Near(h.ballL.position, roundL, ref by, eye, clear, looker, ref most, ref way);
            if (h.ballR != null) Near(h.ballR.position, roundR, ref by, eye, clear, looker, ref most, ref way);
            if (!(most > 0f)) break;
            by += way * most;
        }
        float mostBy = camScale * 0.35f;
        if (by.sqrMagnitude > mostBy * mostBy)
        {
            by = by.normalized * mostBy;
        }
        by *= Mathf.Clamp01((h.size - 1f) / 0.3f);
        if (by.sqrMagnitude < 1e-8f) return;
        h.posed = h.bone.localPosition;
        h.bone.position = h.bone.position + by;
        h.back = h.bone.localPosition;
        h.heldBack = true;
        h.seenBack = true;
    }

    // <HoldBack>g__Near: how far this ball (moved by what's pushed so far) is into the camera's clear round.
    private static void Near(Vector3 at, float round, ref Vector3 by, Vector3 eye, float clear, Camera looker, ref float most, ref Vector3 way)
    {
        Vector3 d = at + by - eye;
        float dist = d.magnitude;
        float push = clear + round - dist;
        if (push <= most) return;
        most = push;
        way = dist > 0.0001f ? d / dist : looker.transform.forward;
    }

    // The head's bone back where it was posed (unless something has moved it since).
    private static void PutBack(Head h)
    {
        if (h.heldBack && h.bone != null && (h.bone.localPosition - h.back).sqrMagnitude < 1e-10f)
        {
            h.bone.localPosition = h.posed;
        }
        h.heldBack = false;
    }

    public static void PutBack()
    {
        foreach (Head h in heads)
        {
            PutBack(h);
        }
    }

    // This ape's (or body's) held-back head moved back out of the camera again (it's drawn as seen this frame).
    public static void AsSeen(Dismemberment ape, GillaCorpse body)
    {
        foreach (Head h in heads)
        {
            if (h.ape != ape || h.body != body) continue;
            if (!h.seenBack || h.heldBack) continue;
            if (h.bone == null) continue;
            h.posed = h.bone.localPosition;
            h.bone.localPosition = h.back;
            h.heldBack = true;
        }
    }

    // The head as it was before the squeeze.
    private static void Back(Head h)
    {
        if (h.bone != null)
        {
            h.bone.localScale = h.rest;
        }
        PutBack(h);
        Edge(h, 0f);
        if (h.skin != null)
        {
            h.skin.localBounds = h.reach;
        }
        if (h.face != null)
        {
            h.face.Squeezed = default(ApeFace.Squeeze);
        }
        foreach ((SkinnedMeshRenderer skin, int mouth, int scream, int bulge) s in h.skins)
        {
            if (s.skin == null) continue;
            if (s.mouth >= 0) s.skin.SetBlendShapeWeight(s.mouth, 0f);
            if (s.scream >= 0) s.skin.SetBlendShapeWeight(s.scream, 0f);
            if (s.bulge >= 0) s.skin.SetBlendShapeWeight(s.bulge, 0f);
        }
        if (h.eyeL != null)
        {
            h.eyeL.localScale = h.eyeRestL;
            h.eyeL.localRotation = h.eyeTurnL;
        }
        if (h.eyeR != null)
        {
            h.eyeR.localScale = h.eyeRestR;
            h.eyeR.localRotation = h.eyeTurnR;
        }
        if (h.body != null)
        {
            h.body.LimbStill(GillaCorpse.Part(ApePart.Head), false);
        }
    }
}
