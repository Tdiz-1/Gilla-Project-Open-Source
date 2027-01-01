// ORIGINAL PROJECT ATTRIBUTION
// Project made by Tdiz (https://github.com/Tdiz-1). This notice must not be removed.
// Please preserve the original developer credits and attribution.
// This project contains substantial restoration, development,
// optimization, and implementation work by the credited developer.
// Future modifications and contributions should retain existing
// attribution and acknowledge the original work.

// Rebuilt from the decompiled build (ISIL). This file: the nested data types and all fields; the methods live in
// the other GillaWounds.*.cs partial files.
using System;
using System.Collections;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Runtime.CompilerServices;
using System.Threading;
using System.Threading.Tasks;
using Unity.Profiling;
using UnityEngine;

public partial class GillaWounds : MonoBehaviour
{
	private sealed class CarveField
	{
		public Vector3 origin;

		public float cell;

		public float radius;

		public float taper;

		public Vector3Int at;

		public Vector3Int n;

		public Vector3Int most;

		public byte[] d;

		public Texture3D tex;

		public bool dirty;

		public bool boxed;

		public float uploadedAt;

		public float builtAt;

		public int version;

		public int builtVersion = -1;

		public byte[] builtD;

		public Vector3Int builtN;

		public Vector3 builtMin;

		public Vector3 axis;

		public Vector2 shift;

		public readonly List<(Vector3 tip, GoreSection section)> been = new List<(Vector3 tip, GoreSection section)>();

		public readonly List<(GameObject go, Mesh mesh, GoreSection section)> walls = new List<(GameObject go, Mesh mesh, GoreSection section)>();

		public Task<CarveOut> making;

		public CarveIn makingFrom;

		public int wrong;

		public int faces;

		public int iso;

		public int outside;

		public int noPart;

		public int unseen;

		public int lost;

		public CarveDepth3 depth;

		public long depthKey;

		public readonly Dictionary<Mesh, SawnSkin> sawnSkins = new Dictionary<Mesh, SawnSkin>();

		public readonly Dictionary<Mesh, Skin> closers = new Dictionary<Mesh, Skin>();

		public int closedBy;

		public CarveRing[][] rings;

		public long ringsKey;

		public int nubsAt = -1;

		public Vector3 Min => new Vector3(origin.x + at.x * cell, origin.y + at.y * cell, origin.z + at.z * cell);
	}

	private sealed class CarvePass
	{
		public bool has;

		public bool easing;

		public Vector3 tip;

		public Vector3 back;

		public Vector3 fromTip;

		public Vector3 fromBack;

		public float radius;

		public float taper;

		public float at;

		public float from;

		public int steps;

		public int done;

		public GoreSection section;
	}

	private sealed class CarveIn
	{
		public byte[] d;

		public Vector3 min;

		public Vector3 axis;

		public float cell;

		public float radius;

		public Vector3Int n;

		public Vector2 shift;

		public int version;

		public Skin[] skin;

		public int[][] points;

		public Vector3[][] normals;

		public bool[] off;

		public Skin[] closers;

		public string madeWith;

		public List<(Vector3 tip, GoreSection section)> been;

		public Transform[] boneT;

		public Matrix4x4[] boneBind;

		public BoneWeight[][] weights;

		public int[][] boneMap;

		public int[] sectionBone;

		public bool[] allowed;

		public CarveDepth3 depth;

		public long depthKey;

		public Bounds bodyBox;
	}

	private sealed class CarveOut
	{
		public readonly List<CarveMesh> meshes = new List<CarveMesh>();

		public int faces;

		public int wrong;

		public int iso;

		public int outside;

		public int noPart;

		public int unseen;

		public CarveDepth3 depth;

		public long depthKey;
	}

	private sealed class CarveMesh
	{
		public int boneA;

		public int boneB = -1;

		public GoreSection section;

		public readonly List<Vector3> verts = new List<Vector3>();

		public readonly List<Vector3> normals = new List<Vector3>();

		public readonly List<Vector3> wayOut = new List<Vector3>();

		public readonly List<Vector2> uv = new List<Vector2>();

		public readonly List<Vector2> skinDepth = new List<Vector2>();

		public readonly List<Vector4> opening = new List<Vector4>();

		public readonly List<int> faces = new List<int>();

		public List<Vector2> bends;
	}

	private sealed class SawnSkin
	{
		public Skin skin;

		public int[] points;

		public Vector3[] normals;

		public BoneWeight[] weights;
	}

	private sealed class CarveRing
	{
		public Vector3 n;

		public Vector3 mid;

		public Vector3 side;

		public Vector3 side2;

		public float[] reach;
	}

	private sealed class Squashed
	{
		public Vector3[] at;

		public Vector3[] faces;

		public Bounds box;

		public BoneShape shape;
	}

	private sealed class Blow
	{
		public bool ok;

		public Vector3 landed;

		public Vector3 into;

		public float radius;

		public SkinnedMeshRenderer chest;

		public Action opens;

		public bool[] on;

		public Vector4[] wounds;

		public Vector4[] axes;

		public Vector4[] sides;

		public List<Vector3> at;

		public List<Vector3> faces;
	}

	private class KerfCut
	{
		public GoreSection section;

		public GillaRip.Along along;

		public Vector4 c;

		public Vector4 n;

		public Vector4 d;

		public Vector4 wantC;

		public Vector4 wantD;

		public readonly List<Mesh> meshes = new List<Mesh>();

		public readonly List<(GameObject go, Material mat, SkinnedMeshRenderer skin)> walls = new List<(GameObject go, Material mat, SkinnedMeshRenderer skin)>();

		public readonly List<Mesh> made = new List<Mesh>();

		public bool walled;
	}

	public struct Through
	{
		public GoreSection inSection;

		public GoreSection outSection;

		public Vector3 inPoint;

		public Vector3 outPoint;

		public Vector3 inAt;

		public Vector3 outAt;

		public float thick;
	}

	private class Posed
	{
		public int frame = -1;

		public Matrix4x4[] posing;

		public Vector3[] at;
	}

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

		public Action then;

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

		public float thin = 1f;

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

	private static readonly int CarveFieldId = Shader.PropertyToID("_CarveField");

	private static readonly int CarveMinId = Shader.PropertyToID("_CarveMin");

	private static readonly int CarveSizeId = Shader.PropertyToID("_CarveSize");

	private static readonly int CutPlaneId = Shader.PropertyToID("_CutPlane");

	private static readonly int DownThereId = Shader.PropertyToID("_DownThere");

	private static readonly int OpenId = Shader.PropertyToID("_Open");

	private static readonly int TopUnderId = Shader.PropertyToID("_TopUnder");

	private static readonly int PushBackId = Shader.PropertyToID("_PushBack");

	private static readonly int CarveOnId = Shader.PropertyToID("_CarveOn");

	private CarveField carve;

	private readonly CarvePass[] carvePasses = new CarvePass[2] { new CarvePass(), new CarvePass() };

	private static byte[] carveLumps;

	private static readonly string[] eyeNames = new string[2] { "eye_L", "eye_R" };

	private readonly Dictionary<string, Vector4> eyeBalls = new Dictionary<string, Vector4>();

	private static readonly Vector3[] eyeLooks = EyeLooks();

	private readonly List<(SkinnedMeshRenderer skin, Mesh mesh, Mesh was)> crushedSkins = new List<(SkinnedMeshRenderer skin, Mesh mesh, Mesh was)>();

	private readonly List<Mesh> crushedInside = new List<Mesh>();

	private List<(Broken b, Task<Squashed> made)> squashing;

	private static readonly HashSet<Mesh> crushedMeshes = new HashSet<Mesh>();

	private static readonly ProfilerMarker CrushMark = new ProfilerMarker("Gilla.Crush");

	private static readonly ProfilerMarker CrushChestMark = new ProfilerMarker("Gilla.Crush.Chest");

	private static readonly ProfilerMarker CrushHolesMark = new ProfilerMarker("Gilla.Crush.Holes");

	private static readonly ProfilerMarker CrushInsideMark = new ProfilerMarker("Gilla.Crush.Inside");

	private static readonly ProfilerMarker CrushHoleMark = new ProfilerMarker("Gilla.Crush.Hole");

	private static readonly ProfilerMarker CrushPatchMark = new ProfilerMarker("Gilla.Crush.Patch");

	private static readonly ProfilerMarker CrushShowMark = new ProfilerMarker("Gilla.Crush.Show");

	private static readonly ProfilerMarker CrushSquashMark = new ProfilerMarker("Gilla.Crush.Squash");

	private static readonly ProfilerMarker CrushOutMark = new ProfilerMarker("Gilla.Crush.Out");

	private static readonly ProfilerMarker CrushStepMark = new ProfilerMarker("Gilla.Crush.Step");

	private static readonly int HolesShutId = Shader.PropertyToID("_HolesShut");

	private static readonly int[] KerfCIds = new int[2] { Shader.PropertyToID("_Kerf0C"), Shader.PropertyToID("_Kerf1C") };

	private static readonly int[] KerfNIds = new int[2] { Shader.PropertyToID("_Kerf0N"), Shader.PropertyToID("_Kerf1N") };

	private static readonly int[] KerfDIds = new int[2] { Shader.PropertyToID("_Kerf0D"), Shader.PropertyToID("_Kerf1D") };

	private static readonly int KerfOnId = Shader.PropertyToID("_KerfOn");

	private static readonly int KerfCId = Shader.PropertyToID("_KerfC");

	private static readonly int KerfNId = Shader.PropertyToID("_KerfN");

	private static readonly int KerfDId = Shader.PropertyToID("_KerfD");

	private static readonly int RipOnId = Shader.PropertyToID("_RipOn");

	private readonly KerfCut[] kerfCuts = new KerfCut[2];

	private int kerfsOn;

	private readonly List<UnityEngine.Object> sawnMade = new List<UnityEngine.Object>();

	private readonly List<(GameObject go, SkinnedMeshRenderer skin)> sawnFlesh = new List<(GameObject go, SkinnedMeshRenderer skin)>();

	private readonly List<(GillaRip.Along along, int keep)>[] sawnAt = new List<(GillaRip.Along along, int keep)>[3] { new List<(GillaRip.Along along, int keep)>(), new List<(GillaRip.Along along, int keep)>(), new List<(GillaRip.Along along, int keep)>() };

	public static float LastSawWaitMs;

	public static float WorstSawWaitMs;

	public static string LastSawRefused = "";

	private static GillaGoreAssets assets;

	private static readonly ProfilerMarker AddMark = new ProfilerMarker("Gilla.Wound");

	private static readonly ProfilerMarker BonesMark = new ProfilerMarker("Gilla.Wound.Bones");

	private static readonly ProfilerMarker CraterMark = new ProfilerMarker("Gilla.Wound.Crater");

	private static readonly ProfilerMarker BurstMark = new ProfilerMarker("Gilla.Wound.Burst");

	private static readonly ProfilerMarker PutMark = new ProfilerMarker("Gilla.Wound.Put");

	private static readonly ProfilerMarker LandMark = new ProfilerMarker("Gilla.Wound.Land");

	private static readonly ProfilerMarker PrepMark = new ProfilerMarker("Gilla.Wound.Prep");

	private static readonly ProfilerMarker MarkMark = new ProfilerMarker("Gilla.Wound.Mark");

	private static readonly int[] WoundIds = new int[6] { Shader.PropertyToID("_Wound0"), Shader.PropertyToID("_Wound1"), Shader.PropertyToID("_Wound2"), Shader.PropertyToID("_Wound3"), Shader.PropertyToID("_Wound4"), Shader.PropertyToID("_Wound5") };

	private static readonly int[] AxisIds = new int[6] { Shader.PropertyToID("_Axis0"), Shader.PropertyToID("_Axis1"), Shader.PropertyToID("_Axis2"), Shader.PropertyToID("_Axis3"), Shader.PropertyToID("_Axis4"), Shader.PropertyToID("_Axis5") };

	private static readonly int[] SideIds = new int[6] { Shader.PropertyToID("_Side0"), Shader.PropertyToID("_Side1"), Shader.PropertyToID("_Side2"), Shader.PropertyToID("_Side3"), Shader.PropertyToID("_Side4"), Shader.PropertyToID("_Side5") };

	private static readonly int[] SpotIds = Enumerable.Range(0, 18).Select((int i) => Shader.PropertyToID(string.Format("_Spot{0}{1}", i / 3, i % 3))).ToArray();

	private static readonly Dictionary<Mesh, Mesh> carrying = new Dictionary<Mesh, Mesh>();

	private static readonly Dictionary<Mesh, Vector3[]> vertices = new Dictionary<Mesh, Vector3[]>();

	private static readonly Dictionary<Mesh, Vector3[]> normals = new Dictionary<Mesh, Vector3[]>();

	private static readonly Dictionary<Mesh, BoneShape> boneShapes = new Dictionary<Mesh, BoneShape>();

	private static readonly Dictionary<Mesh, int[]> skinPoints = new Dictionary<Mesh, int[]>();

	private static readonly Dictionary<Mesh, int[]> skinTriangles = new Dictionary<Mesh, int[]>();

	private static readonly Dictionary<Mesh, BoneWeight[]> boneWeights = new Dictionary<Mesh, BoneWeight[]>();

	private static readonly Dictionary<Mesh, Bounds> boxes = new Dictionary<Mesh, Bounds>();

	private static readonly Dictionary<Mesh, Matrix4x4[]> bindsOf = new Dictionary<Mesh, Matrix4x4[]>();

	private static readonly Dictionary<SkinnedMeshRenderer, Posed> posedSkins = new Dictionary<SkinnedMeshRenderer, Posed>();

	private static readonly List<(GoreSection section, string bone)> near = new List<(GoreSection section, string bone)>();

	private static readonly int OffLId = Shader.PropertyToID("_OffL");

	private static readonly int OffRId = Shader.PropertyToID("_OffR");

	private static readonly int CapJointsId = Shader.PropertyToID("_CapJoints");

	private static readonly int CapsOpenId = Shader.PropertyToID("_CapsOpen");

	private static readonly int CapNeckId = Shader.PropertyToID("_CapNeck");

	private static readonly int CapLId = Shader.PropertyToID("_CapL");

	private static readonly int CapRId = Shader.PropertyToID("_CapR");

	private static readonly HashSet<Mesh> carriedCopies = new HashSet<Mesh>();

	private Dismemberment copy;

	private GillaCorpse corpse;

	private SkinnedMeshRenderer[] skins;

	private readonly Dictionary<string, (Transform bone, Matrix4x4 bind)> bones = new Dictionary<string, (Transform bone, Matrix4x4 bind)>();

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

	private readonly List<(GameObject go, GoreSection section)> pieces = new List<(GameObject go, GoreSection section)>();

	private readonly Dictionary<Material, Material> wounded = new Dictionary<Material, Material>();

	private readonly List<(SkinnedMeshRenderer skin, Mesh mesh, Material[] mats)> whole = new List<(SkinnedMeshRenderer skin, Mesh mesh, Material[] mats)>();

	private readonly List<(Transform eye, Vector3 was)> eyesOut = new List<(Transform eye, Vector3 was)>();

	private readonly List<Material> skinMats = new List<Material>();

	private readonly List<Mesh> wallMeshes = new List<Mesh>();

	private readonly List<Broken> breakable = new List<Broken>();

	private Material boneMat;

	private Material gutMat;

	private Material wallMat;

	private bool hurt;

	private readonly bool[] drawnOn = new bool[6];

	private readonly Vector4[] drawn = new Vector4[6];

	private readonly Vector4[] drawnAxes = new Vector4[6];

	private readonly Vector4[] drawnSides = new Vector4[6];

	private static Action opening;

	private readonly List<Soon> soons = new List<Soon>();

	private readonly HashSet<Broken> toBreak = new HashSet<Broken>();

	private List<(Broken b, int version, Task<BoneOut> made)> breaking;

	private int serials;

	private int breakingUpTo;

	private int brokenUpTo;

	private static readonly List<GillaWounds> busy = new List<GillaWounds>();

	private static readonly Queue<(Action then, int frame)> after = new Queue<(Action then, int frame)>();

	private static readonly Queue<(GillaWounds on, GoreSection section, Vector3 point, float radius, bool burst)> waiting = new Queue<(GillaWounds on, GoreSection section, Vector3 point, float radius, bool burst)>();

	private static readonly Stopwatch addFor = new Stopwatch();

	private static int addFrame = -1;

	private static bool adding;

	private readonly List<Vector4> had = new List<Vector4>();

	public static int HeavyFrame = -1;

	private static readonly Stopwatch putFor = new Stopwatch();

	private static Mesh lumpFrom;

	private static Vector3[] lumpAt;

	private static int[] lumpTris;
}
