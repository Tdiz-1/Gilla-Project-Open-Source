// ORIGINAL PROJECT ATTRIBUTION
// Please preserve the original developer credits and attribution.
// This project contains substantial restoration, development,
// optimization, and implementation work by the credited developer.
// Future modifications and contributions should retain existing
// attribution and acknowledge the original work.

// Reconstructed from the IL2CPP build (decompiled, not the original source).
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Runtime.CompilerServices;
using System.Threading.Tasks;
using Unity.Profiling;
using UnityEngine;

public partial class GillaWounds : MonoBehaviour
{
    internal class BoneShape
    {
        public Vector3[] at;
        public Vector3[] faces;
        public Vector3[] middles;
        public int[] corners;
        public int[] across;
        public int[] point;
        public int points;
        public Bounds bounds;
    }

    private class Broken
    {
        public MeshFilter filter;
        public Mesh whole;
        public Mesh left;
        public float gone;
        public float thick;
        public int version;
        public GoreSection section;
        public Vector4 cut;
    }

    private class Soon
    {
        public int at;
        public int serial;
        public GoreSection section;
        public Vector4 wound;
        public Vector4 axis;
        public Vector4 side;
        public CraterIn crater;
        public Task<CraterOut> made;
        public bool gone;
        public bool burst;
        public bool stump;
        public Vector3 point;
    }

    private struct Skin
    {
        public Vector3[] vs;
        public int[] tris;
        public Bounds box;
    }

    private class CraterIn
    {
        public int w;
        public GoreSection section;
        public Vector3 middle;
        public Vector3 axis;
        public Vector3 side;
        public Vector3 side2;
        public Vector3 openingAt;
        public float radius;
        public float length;
        public float shape;
        public float pocket;
        public Vector4 cut;
        public Skin[] skin;
        public Vector3[] lump;
        public int[] lumpTris;
        public Transform bone;
        public Transform other;
        public Matrix4x4 bind;
        public Matrix4x4 otherBind;
        public List<(Vector3 at, float share)> places;
    }

    private class CraterOut
    {
        public List<Vector3> verts;
        public List<Vector3> wayOut;
        public List<Vector2> uv;
        public List<Vector2> skinDepth;
        public List<Vector2> bends;
        public List<Vector4> opening;
        public List<int> faces;
    }

    private class BoneOut
    {
        public List<Vector3> verts;
        public List<Vector3> faces;
        public List<Vector3> wayOut;
        public List<Vector2> uv;
        public List<Vector2> depth;
        public List<Vector4> opening;
        public List<int> index;
    }

    public const int Max = 6;
    private const int Spots = 3;
    public const bool ShowsBones = true;
    public const bool ShowsSpray = true;
    public const bool ShowsBits = true;
    public const bool ShowsLumps = true;
    public const bool ShowsOrgans = true;
    private static GillaGoreAssets assets;
    private static readonly ProfilerMarker AddMark = new ProfilerMarker("Gilla.Wound");
    private static readonly ProfilerMarker BonesMark = new ProfilerMarker("Gilla.Wound.Bones");
    private static readonly ProfilerMarker CraterMark = new ProfilerMarker("Gilla.Wound.Crater");
    private static readonly ProfilerMarker BurstMark = new ProfilerMarker("Gilla.Wound.Burst");
    private static readonly ProfilerMarker PutMark = new ProfilerMarker("Gilla.Wound.Put");
    private static readonly int[] WoundIds = new[] { Shader.PropertyToID("_Wound0"), Shader.PropertyToID("_Wound1"), Shader.PropertyToID("_Wound2"), Shader.PropertyToID("_Wound3"), Shader.PropertyToID("_Wound4"), Shader.PropertyToID("_Wound5") };
    private static readonly int[] AxisIds = new[] { Shader.PropertyToID("_Axis0"), Shader.PropertyToID("_Axis1"), Shader.PropertyToID("_Axis2"), Shader.PropertyToID("_Axis3"), Shader.PropertyToID("_Axis4"), Shader.PropertyToID("_Axis5") };
    private static readonly int[] SideIds = new[] { Shader.PropertyToID("_Side0"), Shader.PropertyToID("_Side1"), Shader.PropertyToID("_Side2"), Shader.PropertyToID("_Side3"), Shader.PropertyToID("_Side4"), Shader.PropertyToID("_Side5") };
    private static readonly int[] SpotIds;
    private static readonly Dictionary<Mesh, Mesh> carrying = new Dictionary<Mesh, Mesh>();
    private static readonly Dictionary<Mesh, Vector3[]> vertices = new Dictionary<Mesh, Vector3[]>();
    private static readonly Dictionary<Mesh, Vector3[]> normals = new Dictionary<Mesh, Vector3[]>();
    private static readonly Dictionary<Mesh, BoneShape> boneShapes = new Dictionary<Mesh, GillaWounds.BoneShape>();
    private static readonly Dictionary<Mesh, int[]> skinPoints = new Dictionary<Mesh, int[]>();
    private static readonly Dictionary<Mesh, int[]> skinTriangles = new Dictionary<Mesh, int[]>();
    private static readonly Dictionary<Mesh, BoneWeight[]> boneWeights = new Dictionary<Mesh, BoneWeight[]>();
    private static readonly Dictionary<Mesh, Bounds> boxes = new Dictionary<Mesh, Bounds>();
    private static readonly int OffLId = Shader.PropertyToID("_OffL");
    private static readonly int OffRId = Shader.PropertyToID("_OffR");
    private const float FarOff = 1.5f;
    private Dismemberment copy;
    private GillaCorpse corpse;
    private SkinnedMeshRenderer[] skins;
    private readonly Dictionary<string, (Transform bone, Matrix4x4 bind)> bones = new Dictionary<string, ValueTuple<Transform, Matrix4x4>>();
    private readonly Vector4[] wounds = new Vector4[6];
    private readonly Vector4[] axes = new Vector4[6];
    private readonly Vector4[] sides = new Vector4[6];
    private readonly GameObject[] walls = new GameObject[6];
    private int count;
    private int next;
    private readonly bool[] showing = new bool[6];
    private MonsterGore fitted;
    private Mesh fittedMesh;
    private readonly bool[] armOff = new bool[6];
    private readonly Vector4[] cuts = new Vector4[6];
    private readonly GoreSection[] landedOn = new GoreSection[6];
    private readonly bool[] stumps = new bool[6];
    private readonly List<(GameObject go, GoreSection section)> pieces = new List<ValueTuple<GameObject, GoreSection>>();
    private readonly Dictionary<Material, Material> wounded = new Dictionary<Material, Material>();
    private readonly List<(SkinnedMeshRenderer skin, Mesh mesh, Material[] mats)> whole = new List<ValueTuple<SkinnedMeshRenderer, Mesh, Material[]>>();
    private readonly List<(Transform eye, Vector3 was)> eyesOut = new List<ValueTuple<Transform, Vector3>>();
    private readonly List<Material> skinMats = new List<Material>();
    private readonly List<Mesh> wallMeshes = new List<Mesh>();
    private readonly List<Broken> breakable = new List<GillaWounds.Broken>();
    private Material boneMat;
    private Material gutMat;
    private Material wallMat;
    private bool hurt;
    private readonly bool[] drawnOn = new bool[6];
    private readonly Vector4[] drawn = new Vector4[6];
    private readonly Vector4[] drawnAxes = new Vector4[6];
    private readonly Vector4[] drawnSides = new Vector4[6];
    private readonly List<Soon> soons = new List<GillaWounds.Soon>();
    private readonly HashSet<Broken> toBreak = new HashSet<GillaWounds.Broken>();
    private List<(Broken b, int version, Task<BoneOut> made)> breaking;
    private int serials;
    private int breakingUpTo;
    private int brokenUpTo;
    private static readonly List<GillaWounds> busy = new List<GillaWounds>();
    private static readonly Queue<Action> after = new Queue<Action>();
    private static readonly Queue<(GillaWounds on, GoreSection section, Vector3 point, bool burst)> waiting = new Queue<ValueTuple<GillaWounds, GoreSection, Vector3, bool>>();
    private static readonly Stopwatch addFor = new Stopwatch();
    private static int addFrame = -1;
    private static bool adding;
    private const double AddMsAFrame = 3;
    private const float Under = 0.12f;
    private static readonly Stopwatch putFor = new Stopwatch();
    private const double PutMs = 1;
    private const int Rings = 26;
    private const int Round = 56;
    private static Mesh lumpFrom;
    private static Vector3[] lumpAt;
    private static int[] lumpTris;

    private static bool AddedEnough
    {
        get
        {
            if (addFrame == Time.frameCount)
            {
                return addFor.Elapsed.TotalMilliseconds > 3.0;
            }
            return false;
        }
    }

    private static GillaGoreAssets Assets
    {
        get
        {
            if (assets != null)
            {
                return assets;
            }
            assets = Resources.Load<GillaGoreAssets>("GillaGore");
            return assets;
        }
    }

    public int Count
    {
        get { return count; }
    }

    public int EyesOut
    {
        get { return eyesOut.Count; }
    }

    private bool Headless
    {
        get
        {
            if (copy != null)
            {
                return Array.Exists(copy.parts, p => p.id == 0 && p.renderer == null);
            }
            return false;
        }
    }

    private static bool Step_b__150_0(ValueTuple<Broken, int, Task<BoneOut>> x)
    {
        return x.Item3.IsCompleted;
    }

    private static int cctor_b__203_0(int i)
    {
        return Shader.PropertyToID(string.Format("_Spot{0}{1}", i / 3, i % 3));
    }

    private static CraterOut OnItsWay_b__0(CraterIn c)
    {
        return Crater(c);
    }

    private static bool ArmTorn_b__0(ValueTuple<GameObject, GoreSection> x, GameObject wall)
    {
        return x.Item1 == wall;
    }

    private static bool ArmTorn_b__1(ValueTuple<GameObject, GoreSection> x, GameObject go)
    {
        return x.Item1 == go;
    }

    private static BoneOut Step_b__1(BoneShape shape, Vector4[] w, Vector4[] ax, Vector4[] sd, int n, float gone, float thick, Vector4 cut)
    {
        return BreakMath(shape, w, ax, sd, n, gone, thick, cut);
    }

    private static float UnderSkinAlong_b__0(Vector3 q, Vector3 from, Vector3 side, Vector3 side2, Vector3 axis, float half, float size, List<Vector2>[] grid, float pocket, float radius)
    {
        Vector3 d = q - from;
        int ix = (int)((half + Vector3.Dot(d, side2)) / size);
        if (ix > 63)
        {
            return -1f;
        }
        int iy = (int)((half + Vector3.Dot(d, side)) / size);
        if (iy > 63)
        {
            return -1f;
        }
        if ((iy | ix) < 0)
        {
            return -1f;
        }
        List<Vector2> cell = grid[iy + ix * 64];
        if (cell == null)
        {
            return -1f;
        }
        float a = Vector3.Dot(d, axis);
        float above = float.MaxValue;
        float below = float.MaxValue;
        float nearest = float.MaxValue;
        float sumBefore = 0f;
        float sumAfter = 0f;
        bool anyBefore = false;
        foreach (Vector2 v in cell)
        {
            float newAbove = above;
            if (v.y > 0f)
            {
                newAbove = Mathf.Min(above, v.x - a);
            }
            float newBelow = below;
            if (v.y < 0f)
            {
                newBelow = Mathf.Min(below, a - v.x);
            }
            if (v.x <= a)
            {
                sumBefore += v.y;
                below = newBelow;
                anyBefore = true;
            }
            else
            {
                above = newAbove;
                sumAfter -= v.y;
            }
            float gap = Mathf.Abs(v.x - a);
            if (gap <= nearest)
            {
                nearest = gap;
            }
        }
        float t;
        if (sumBefore <= 0f && (!anyBefore || sumAfter <= 0f))
        {
            if (above + below < pocket)
            {
                t = Mathf.Min(above, below) / radius;
                if (t < 0f)
                {
                    return 0f;
                }
                if (t > 1f)
                {
                    t = 1f;
                }
                return t;
            }
            nearest = -nearest;
        }
        t = nearest / radius;
        if (t < -1f)
        {
            return -1f;
        }
        if (t > 1f)
        {
            t = 1f;
        }
        return t;
    }

    private static float Crater_g__R_0(System.Random rng)
    {
        return (float)rng.NextDouble();
    }

    private static float Crater_b__1(Vector3 p, Vector4 cut, Func<Vector3, float> inSkin)
    {
        if (p.z * cut.z + p.x * cut.x + p.y * cut.y > cut.w)
        {
            return -1f;
        }
        return inSkin(p);
    }

    private static float Crater_g__Wobble_2(float round, float shape)
    {
        return WobbleOf(round, shape);
    }

    private static Vector3 Crater_g__Way_3(float down, float round, Vector3 side, Vector3 side2, Vector3 axis, float shape)
    {
        float s = Mathf.Sqrt(Mathf.Max(0f, 1f - down * down)) * Crater_g__Wobble_2(round, shape);
        float sin = Mathf.Sin(round);
        float cos = Mathf.Cos(round);
        return (side * cos + side2 * sin) * s + axis * down;
    }

    private static Vector2 Crater_g__Photo_4(Vector3 p, float turnPhoto, Vector2 shiftPhoto)
    {
        float a = (p.x + p.y * 0.7f) * 5f;
        float b = (p.z + p.y * -0.5f) * 5f;
        float sin = Mathf.Sin(turnPhoto);
        float cos = Mathf.Cos(turnPhoto);
        return new Vector2(shiftPhoto.x + (a * cos - b * sin), shiftPhoto.y + a * sin + b * cos);
    }

    private static float Crater_g__Down_5(Vector3 p, Vector3 middle, Vector3 axis, float radius, float length)
    {
        float t = (Vector3.Dot(p - middle, axis) + radius * 0.12f * length) / (radius * 1.12f * length);
        float r = 0f;
        if (t >= 0f)
        {
            r = t;
            if (t > 1f)
            {
                r = 1f;
            }
        }
        return r;
    }

    public static GillaWounds On(Dismemberment copy)
    {
        if (copy == null)
        {
            return null;
        }
        GillaWounds w = copy.GetComponent<GillaWounds>();
        if (!(w == null))
        {
            return w;
        }
        return copy.gameObject.AddComponent<GillaWounds>();
    }

    public static GillaWounds On(GameObject monster, MonsterGore gore, SkinnedMeshRenderer skin, Mesh imported)
    {
        GillaWounds x = monster.GetComponent<GillaWounds>();
        if (x == null)
        {
            x = monster.AddComponent<GillaWounds>();
        }
        x.fitted = gore;
        x.fittedMesh = imported;
        x.skins = new SkinnedMeshRenderer[] { skin };
        if (gore != null && gore.mesh != null)
        {
            Matrix4x4[] binds = gore.mesh.bindposes;
            Transform[] bs = skin.bones;
            for (int i = 0; i < bs.Length; i++)
            {
                if (i >= binds.Length)
                {
                    return x;
                }
                if (bs[i] != null)
                {
                    string key = bs[i].name;
                    Matrix4x4 bind = binds[i] * Matrix4x4.Scale(Vector3.one / gore.units);
                    x.bones[key] = new ValueTuple<Transform, Matrix4x4>(bs[i], bind);
                }
            }
            return x;
        }
        return x;
    }

    public static GillaWounds OnBody(GillaCorpse body, Vector4[] holes, Vector4[] ways, Vector4[] holeSides, int many)
    {
        GillaWounds w = body.gameObject.AddComponent<GillaWounds>();
        w.corpse = body;
        w.Find();
        if (many > 5)
        {
            many = 6;
        }
        int n = 0;
        if (holes != null)
        {
            n = many;
        }
        for (int i = 0; i < n; i++)
        {
            w.wounds[i] = holes[i];
            w.axes[i] = ways[i];
            w.sides[i] = holeSides[i];
            w.Draw(i, holes[i], ways[i], holeSides[i]);
        }
        w.count = n;
        w.next = n % 6;
        GillaGoreAssets a = Assets;
        if (a != null && a.wound != null)
        {
            SkinnedMeshRenderer[] ss = w.skins;
            for (int i = 0; i < ss.Length; i++)
            {
                Material[] mats = ss[i].sharedMaterials;
                for (int j = 0; j < mats.Length; j++)
                {
                    Material m = mats[j];
                    if (m != null && m.shader == a.wound.shader)
                    {
                        if (!w.skinMats.Contains(m))
                        {
                            w.skinMats.Add(m);
                            w.hurt = true;
                        }
                    }
                }
            }
        }
        if (w.hurt)
        {
            SkinnedMeshRenderer[] ss = w.skins;
            for (int i = 0; i < ss.Length; i++)
            {
                SkinnedMeshRenderer s = ss[i];
                w.whole.Add(new ValueTuple<SkinnedMeshRenderer, Mesh, Material[]>(s, s.sharedMesh, s.sharedMaterials));
            }
        }
        for (int i = 0; i < w.showing.Length; i++)
        {
            w.showing[i] = true;
        }
        return w;
    }

    internal static bool Knows(Mesh imported)
    {
        Mesh carried;
        if (carrying.TryGetValue(imported, out carried))
        {
            return carried != null;
        }
        return false;
    }

    internal static void Know(Mesh imported, Mesh carried, Vector3[] at, Vector3[] faces, BoneWeight[] weights, int[] points, int[] tris, Bounds box)
    {
        vertices[imported] = at;
        normals[imported] = faces;
        boneWeights[imported] = weights;
        skinPoints[imported] = points;
        skinTriangles[imported] = tris;
        boxes[imported] = box;
        carrying[imported] = carried;
    }

    private static Bounds Box(Mesh m)
    {
        Bounds b;
        if (!boxes.TryGetValue(m, out b))
        {
            b = m.bounds;
        }
        return b;
    }

    private static bool IsLimb(GoreSection s)
    {
        return (int)s > 1;
    }

    // ---- Saw kerfs (RobotSaw / GillaSaw) ---------------------------------------------------------
    // Two slots a body, each a slot the saw has bitten into it: a box in the same rest-pose (body)
    // space as the wounds, which Gilla/ApeWounded cuts out of the skin (_KerfNC/_KerfNN/_KerfND) and
    // whose flesh walls are drawn on a copy of the crater material (Gilla/GoreCrater, _KerfOn) that
    // shows only what's been sawn so far:
    //   C xyz the box's middle, w half its length along the cut (0: right across)
    //   N xyz the blade's normal, w half the slot's width (0: a blade's, 3 mm)
    //   D xyz the way the saw goes in, w half the depth sawn so far (0: the slot's unused)
    // Kerf() sets where a slot is wanted; it eases there (so a cut sent now and then opens smoothly).
    public const int Kerfs = 2;
    private static readonly int[] KerfCIds = new[] { Shader.PropertyToID("_Kerf0C"), Shader.PropertyToID("_Kerf1C") };
    private static readonly int[] KerfNIds = new[] { Shader.PropertyToID("_Kerf0N"), Shader.PropertyToID("_Kerf1N") };
    private static readonly int[] KerfDIds = new[] { Shader.PropertyToID("_Kerf0D"), Shader.PropertyToID("_Kerf1D") };
    private static readonly int KerfOnId = Shader.PropertyToID("_KerfOn");
    private static readonly int KerfCId = Shader.PropertyToID("_KerfC");
    private static readonly int KerfNId = Shader.PropertyToID("_KerfN");
    private static readonly int KerfDId = Shader.PropertyToID("_KerfD");
    private const float KerfEase = 0.12f;      // seconds to catch up with where a slot's wanted
    private const float KerfWallReach = 0.45f; // how deep (and, right across, how long) the walls are made, metres

    private class KerfCut
    {
        public bool on;
        public GoreSection section;
        public string bone;
        public Vector4 c;
        public Vector4 n;
        public Vector4 d;
        public Vector4 wantC;
        public Vector4 wantD;
        public float since;
        public GameObject walls;
        public Mesh made;
        public Material wallMat;
        public bool walled;
        // The blade's plane (body space) and the meshes begun being cut along it (GillaRip.Begin), so
        // they're ready when the saw's through.
        public GillaRip.Along along;
        public List<Mesh> meshes = new List<Mesh>();
    }

    private readonly KerfCut[] kerfCuts = new KerfCut[] { new KerfCut(), new KerfCut() };
    private int kerfsOn;
    private static readonly List<GillaWounds> kerfing = new List<GillaWounds>();

    public int KerfCount
    {
        get { return kerfsOn; }
    }

    // How deep a slot is sawn now, and how deep it's going (body units, the whole depth).
    public Vector2 KerfDepth(int slot)
    {
        if (slot < 0 || slot >= Kerfs || !kerfCuts[slot].on)
        {
            return Vector2.zero;
        }
        KerfCut k = kerfCuts[slot];
        return new Vector2(k.d.w * 2f, k.wantD.w * 2f);
    }

    // The section a slot in use is sawing.
    public GoreSection KerfSection(int slot)
    {
        return slot >= 0 && slot < Kerfs ? kerfCuts[slot].section : GoreSection.Torso;
    }

    public bool KerfWalled(int slot)
    {
        return slot >= 0 && slot < Kerfs && kerfCuts[slot].on && kerfCuts[slot].walled;
    }

    // The slot already sawing this section along (about) this blade normal (body space), or -1.
    public int KerfOn(GoreSection section, Vector3 normal)
    {
        for (int i = 0; i < Kerfs; i++)
        {
            KerfCut k = kerfCuts[i];
            if (k.on && k.section == section && Mathf.Abs(Vector3.Dot(((Vector3)k.n).normalized, normal.normalized)) > 0.9f)
            {
                return i;
            }
        }
        return -1;
    }

    // A slot to start a cut on this section in: an unused one, else the oldest on this section, else
    // the oldest (its cut closes up).
    public int FreeKerf(GoreSection section)
    {
        int oldest = -1;
        int oldestHere = -1;
        for (int i = 0; i < Kerfs; i++)
        {
            KerfCut k = kerfCuts[i];
            if (!k.on)
            {
                return i;
            }
            if (k.section == section && (oldestHere < 0 || k.since < kerfCuts[oldestHere].since))
            {
                oldestHere = i;
            }
            if (oldest < 0 || k.since < kerfCuts[oldest].since)
            {
                oldest = i;
            }
        }
        return oldestHere >= 0 ? oldestHere : oldest;
    }

    // Saws slot `slot` into this section: in body space, the blade's normal, the box's middle, the
    // way the saw goes in, and half its width, depth and length (x, y, z; z 0: right across).
    // Now: there at once, else it eases there.
    public void Kerf(int slot, GoreSection section, Vector3 normal, Vector3 middle, Vector3 way, Vector3 half, bool now)
    {
        if (slot < 0 || slot >= Kerfs)
        {
            return;
        }
        Find();
        if (skins == null || skins.Length == 0 || Gone(section))
        {
            return;
        }
        if (normal.sqrMagnitude < 1e-10f || way.sqrMagnitude < 1e-10f)
        {
            return;
        }
        Open();
        if (skinMats.Count == 0)
        {
            return;
        }
        KerfCut k = kerfCuts[slot];
        Vector3 nn = normal.normalized;
        Vector3 dd = Vector3.ProjectOnPlane(way, nn);
        if (dd.sqrMagnitude < 1e-10f)
        {
            return;
        }
        dd.Normalize();
        bool fresh = !k.on || k.section != section || Vector3.Dot(((Vector3)k.n).normalized, nn) < 0.9f;
        if (fresh)
        {
            EndKerf(slot);
            k.on = true;
            k.section = section;
            k.since = Time.time;
            k.bone = KerfBoneOf(section, middle);
            kerfsOn++;
            k.along = GillaRip.Along.Across(nn, Vector3.Dot(nn, middle));
            SawAhead(k);
        }
        k.n = new Vector4(nn.x, nn.y, nn.z, Mathf.Max(half.x, 0f));
        k.wantC = new Vector4(middle.x, middle.y, middle.z, Mathf.Max(half.z, 0f));
        k.wantD = new Vector4(dd.x, dd.y, dd.z, Mathf.Max(half.y, 0f));
        if (now || fresh)
        {
            k.c = k.wantC;
            k.d = now ? k.wantD : new Vector4(dd.x, dd.y, dd.z, 0f);
        }
        if (!k.walled)
        {
            Walls(k);
        }
        if (!kerfing.Contains(this))
        {
            kerfing.Add(this);
        }
        GillaSawPump.Ensure();
        KerfUniforms();
    }

    // The slots in use.
    internal IEnumerable<int> OpenKerfs()
    {
        for (int i = 0; i < Kerfs; i++)
        {
            if (kerfCuts[i].on)
            {
                yield return i;
            }
        }
    }

    public void EndKerf(int slot)
    {
        if (slot < 0 || slot >= Kerfs)
        {
            return;
        }
        KerfCut k = kerfCuts[slot];
        if (k.on)
        {
            kerfsOn = Mathf.Max(kerfsOn - 1, 0);
        }
        k.on = false;
        k.walled = false;
        k.meshes.Clear();
        k.c = Vector4.zero;
        k.d = new Vector4(0f, 0f, 1f, 0f);
        k.wantD = k.d;
        k.wantC = Vector4.zero;
        if (k.walls != null)
        {
            GameObject walls = k.walls;
            pieces.RemoveAll(x => x.go == walls);
            Destroy(walls);
        }
        k.walls = null;
        if (k.made != null)
        {
            Destroy(k.made);
        }
        k.made = null;
        if (k.wallMat != null)
        {
            Destroy(k.wallMat);
        }
        k.wallMat = null;
        KerfUniforms();
    }

    public void EndKerfs()
    {
        for (int i = 0; i < Kerfs; i++)
        {
            EndKerf(i);
        }
    }

    // The bone a section's saw cut moves with (its walls hang from it).
    internal string SawBone(GoreSection section, Vector3 world)
    {
        Find();
        string on;
        GoreSection s;
        Vector3 surface;
        Vector3 normal;
        float best;
        if (Shape(world, 0.5f, out s, out on, out surface, out normal, out best) && s == section && on != null)
        {
            return on;
        }
        switch (section)
        {
            case GoreSection.Head:
                return bones.ContainsKey("head") ? "head" : null;
            case GoreSection.ArmL:
                return bones.ContainsKey("lowerarm_L") ? "lowerarm_L" : null;
            case GoreSection.ArmR:
                return bones.ContainsKey("lowerarm_R") ? "lowerarm_R" : null;
            default:
                return bones.ContainsKey("spine") ? "spine" : null;
        }
    }

    // Where the saw's against the body: the nearest of its shapes to `at` within reach, the bone
    // that shape moves with, the point on it and its outward normal (world), and how far `at` is
    // inside it (m; under 0, outside).
    internal bool SawSurface(Vector3 at, float reach, out GoreSection section, out string bone, out Vector3 world, out Vector3 normal, out float inside)
    {
        Find();
        float best;
        bool ok = Shape(at, reach, out section, out bone, out world, out normal, out best);
        inside = ok ? -best : 0f;
        return ok && bone != null;
    }

    // World to body (rest pose) by this bone: a point, a way (unit), and the body units in a metre.
    internal Vector3 BodyPoint(string bone, Vector3 world)
    {
        return bone != null && bones.ContainsKey(bone) ? OnBody(bone, world) : world;
    }

    internal Vector3 BodyWay(string bone, Vector3 worldWay)
    {
        if (bone == null || !bones.ContainsKey(bone))
        {
            return worldWay.normalized;
        }
        var b = bones[bone];
        Vector3 local = b.bone.InverseTransformVector(worldWay);
        return b.bind.inverse.MultiplyVector(local).normalized;
    }

    internal float BodyUnits(string bone)
    {
        if (bone == null || !bones.ContainsKey(bone))
        {
            return 1f;
        }
        var b = bones[bone];
        Vector3 unit = b.bone.TransformVector(b.bind.MultiplyVector(Vector3.right));
        float m = unit.magnitude;
        return m > 1e-6f ? 1f / m : 1f;
    }

    // Body (rest pose) to world, by this bone.
    internal Vector3 WorldPoint(string bone, Vector3 body)
    {
        return bone != null && bones.ContainsKey(bone) ? World(bone, body) : body;
    }

    internal Vector3 WorldWay(string bone, Vector3 bodyWay)
    {
        if (bone == null || !bones.ContainsKey(bone))
        {
            return bodyWay.normalized;
        }
        var b = bones[bone];
        return b.bone.TransformVector(b.bind.MultiplyVector(bodyWay)).normalized;
    }

    private string KerfBoneOf(GoreSection section, Vector3 middle)
    {
        try
        {
            var found = BoneOf(section, middle);
            if (found.bone != null)
            {
                foreach (var kv in bones)
                {
                    if (kv.Value.bone == found.bone)
                    {
                        return kv.Key;
                    }
                }
            }
        }
        catch (KeyNotFoundException)
        {
        }
        catch (IndexOutOfRangeException)
        {
        }
        return SawBone(section, Vector3.zero);
    }

    // Each frame (GillaSawPump): every slot eased toward where it's wanted; a slot on a part that's
    // come off, or on a body whose wounds were cleared, is let go.
    internal static void PumpKerfs()
    {
        float dt = Time.deltaTime;
        for (int i = kerfing.Count - 1; i >= 0; i--)
        {
            GillaWounds w = kerfing[i];
            if (w == null)
            {
                kerfing.RemoveAt(i);
                continue;
            }
            w.KerfPump(dt);
            if (w.kerfsOn == 0)
            {
                kerfing.RemoveAt(i);
            }
        }
    }

    private void KerfPump(float dt)
    {
        bool changed = false;
        float k01 = KerfEase > 0f ? Mathf.Clamp01(dt / KerfEase) : 1f;
        for (int i = 0; i < Kerfs; i++)
        {
            KerfCut k = kerfCuts[i];
            if (!k.on)
            {
                continue;
            }
            // Cleared (the copy reset, its skin back to whole) or the part's off: the slot's gone.
            if (!hurt || skinMats.Count == 0 || Gone(k.section))
            {
                EndKerf(i);
                changed = true;
                continue;
            }
            if (k.c != k.wantC || k.d != k.wantD)
            {
                k.c = Vector4.Lerp(k.c, k.wantC, k01);
                k.d = new Vector4(k.wantD.x, k.wantD.y, k.wantD.z, Mathf.Lerp(k.d.w, k.wantD.w, k01));
                if ((k.c - k.wantC).sqrMagnitude < 1e-12f && Mathf.Abs(k.d.w - k.wantD.w) < 1e-6f)
                {
                    k.c = k.wantC;
                    k.d = k.wantD;
                }
                if (k.wallMat != null)
                {
                    KerfBox(k.wallMat, k);
                }
                changed = true;
            }
        }
        if (changed)
        {
            KerfUniforms();
        }
    }

    private void KerfUniforms()
    {
        foreach (Material mat in skinMats)
        {
            if (mat == null)
            {
                continue;
            }
            for (int i = 0; i < Kerfs; i++)
            {
                KerfCut k = kerfCuts[i];
                bool on = k.on && k.d.w > 0f;
                mat.SetVector(KerfCIds[i], on ? k.c : Vector4.zero);
                mat.SetVector(KerfNIds[i], on ? k.n : new Vector4(1f, 0f, 0f, 0f));
                mat.SetVector(KerfDIds[i], on ? k.d : new Vector4(0f, 0f, 1f, 0f));
            }
        }
    }

    // One slot's box on its walls' material: they show only where it's sawn so far.
    private static void KerfBox(Material m, KerfCut k)
    {
        m.SetFloat(KerfOnId, 1f);
        m.SetVector(KerfCId, k.c);
        m.SetVector(KerfNId, new Vector4(k.n.x, k.n.y, k.n.z, 1f));
        m.SetVector(KerfDId, k.d.w > 0f ? k.d : new Vector4(k.d.x, k.d.y, k.d.z, 1e-5f));
    }

    // The slot's flesh walls: the two faces of the cut, either side of the blade, facing in, from
    // the skin to as deep as a saw goes (the crater material's kerf shows only what's sawn).
    private void Walls(KerfCut k)
    {
        GillaGoreAssets a = Assets;
        if (a == null || a.lump == null || k.bone == null || !bones.ContainsKey(k.bone))
        {
            return;
        }
        var b = bones[k.bone];
        float units = BodyUnits(k.bone);
        Vector3 nn = ((Vector3)k.n).normalized;
        Vector3 dd = ((Vector3)k.wantD).normalized;
        Vector3 ll = Vector3.Cross(nn, dd).normalized;
        float hw = k.n.w > 0f ? k.n.w : 0.003f;
        float deep = KerfWallReach * units;
        float along = k.wantC.w > 0f ? k.wantC.w : KerfWallReach * units;
        // The entry, on the skin: the box's middle less its half depth.
        Vector3 entry = (Vector3)k.wantC - dd * k.wantD.w;
        Vector3 top = entry - dd * (0.02f * units);
        Vector3 bottom = entry + dd * deep;
        Vector3[] at = new Vector3[8];
        Vector3[] faces = new Vector3[8];
        for (int side = 0; side < 2; side++)
        {
            float s = side == 0 ? 1f : -1f;
            Vector3 off = nn * (hw * s);
            int o = side * 4;
            at[o + 0] = top + off - ll * along;
            at[o + 1] = top + off + ll * along;
            at[o + 2] = bottom + off + ll * along;
            at[o + 3] = bottom + off - ll * along;
            for (int j = 0; j < 4; j++)
            {
                // The +normal wall faces -normal, the -normal one +normal: both into the slot.
                faces[o + j] = -nn * s;
            }
        }
        // Each quad wound to face its normal (Unity's front faces are clockwise as seen).
        int[] tris = new int[12];
        for (int side = 0; side < 2; side++)
        {
            int o = side * 4;
            Vector3 n0 = Vector3.Cross(at[o + 1] - at[o + 0], at[o + 2] - at[o + 0]);
            bool keep = Vector3.Dot(n0, faces[o]) > 0f;
            int t = side * 6;
            if (keep)
            {
                tris[t + 0] = o + 0; tris[t + 1] = o + 1; tris[t + 2] = o + 2;
                tris[t + 3] = o + 0; tris[t + 4] = o + 2; tris[t + 5] = o + 3;
            }
            else
            {
                tris[t + 0] = o + 0; tris[t + 1] = o + 2; tris[t + 2] = o + 1;
                tris[t + 3] = o + 0; tris[t + 4] = o + 3; tris[t + 5] = o + 2;
            }
        }
        Mesh mesh = new Mesh();
        mesh.name = "GoreKerf_Walls";
        mesh.vertices = at;
        mesh.normals = faces;
        mesh.triangles = tris;
        mesh.RecalculateBounds();
        Material m = new Material(a.lump);
        m.name = a.lump.name + "_Kerf";
        KerfBox(m, k);
        GameObject go = new GameObject("GoreKerf_Walls");
        Component layerFrom = skins.Length != 0 ? (Component)skins[0] : this;
        go.layer = layerFrom.gameObject.layer;
        go.transform.SetParent(b.bone, false);
        go.transform.SetLocalPositionAndRotation(new Vector3(b.bind.m03, b.bind.m13, b.bind.m23), b.bind.rotation);
        go.transform.localScale = b.bind.lossyScale;
        go.AddComponent<MeshFilter>().sharedMesh = mesh;
        MeshRenderer r = go.AddComponent<MeshRenderer>();
        r.sharedMaterial = m;
        r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        k.walls = go;
        k.made = mesh;
        k.wallMat = m;
        k.walled = true;
        pieces.Add((go, k.section));
    }
}
