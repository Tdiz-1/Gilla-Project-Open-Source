// ORIGINAL PROJECT ATTRIBUTION
// Project made by Tdiz (https://github.com/Tdiz-1). This notice must not be removed.
// Please preserve the original developer credits and attribution.
// This project contains substantial restoration, development,
// optimization, and implementation work by the credited developer.
// Future modifications and contributions should retain existing
// attribution and acknowledge the original work.

// Reconstructed from the IL2CPP build (decompiled, not the original source).
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Threading.Tasks;
using Fusion;
using Unity.Profiling;
using UnityEngine;
using Random = UnityEngine.Random;

public partial class GillaCorpse : MonoBehaviour
{
    private struct Hold
    {
        public GillaCorpse corpse;
        public int part;
        public Vector3 pos;
        public Quaternion rot;
        public bool blade;
        public SkewerBlades.Ride ride;
    }

    // A body someone took hold of before it was made here (it's held as soon as it is; GrappleHook rides).
    private struct LateHook
    {
        public PlayerRef by;
        public int part;
        public Vector3 pos;
        public Quaternion rot;
        public float until;
    }

    public const int Body = 0;
    public const int Parts = 4;
    public const int LinkShift = 4;
    private const int PartOnly = 15;
    public static readonly List<GillaCorpse> All = new List<GillaCorpse>();
    public static float OutOfHunt = 45f;
    public static float AfterHunt = 20f;
    private float goneAt = float.PositiveInfinity;
    private readonly Transform[] parts = new Transform[4];
    private readonly bool[] off = new bool[4];
    private readonly bool[] told = new bool[4];
    private readonly Vector3[] stillAt = new Vector3[4];
    private readonly Vector3[] stillEnd = new Vector3[4];
    private readonly Quaternion[] stillTurned = new Quaternion[4];
    private readonly float[] stillSince = new float[4];
    private const float StillFor = 1.5f;
    private const float StillWithin = 0.02f;
    private const float StillTurn = 3f;
    private readonly Transform[] wounds = new Transform[4];
    internal readonly GameObject[] stumps = new GameObject[4];
    private BoxCollider box;
    private Rigidbody[] weights;
    private Vector3 flatWay;
    private float flatTill = -1f;
    private const float FlatFor = 1.5f;
    private const float FlatRate = 6f;
    private const float FlatFastest = 5f;
    private readonly Dictionary<Transform, Transform> skeleton = new Dictionary<Transform, Transform>();
    private readonly Dictionary<string, Transform> bones = new Dictionary<string, Transform>();
    private readonly Dictionary<string, Matrix4x4> binds = new Dictionary<string, Matrix4x4>();
    private readonly List<Collider>[] limbs = new List<Collider>[4];
    private readonly Dictionary<Material, Material> copies = new Dictionary<Material, Material>();
    private readonly Dictionary<Texture, Texture> furs = new Dictionary<Texture, Texture>();
    private Material blood;
    private AudioClip[] tearSounds;
    private AudioClip[] dropSounds;
    private Vector4[] holes;
    private Vector4[] holeWays;
    private Vector4[] holeSides;
    private int holeCount;
    private GillaWounds hurtHere;
    private Vector3 holdSeam;
    private Vector3 outOfDoor;
    private readonly List<(Task<object> made, Transform on, Matrix4x4 bind, string name, Material material)> coming = new List<ValueTuple<Task<object>, Transform, Matrix4x4, string, Material>>();
    private bool ripping;
    private bool keptBack;
    private static readonly ProfilerMarker MakeMark = new ProfilerMarker("Gilla.Corpse.Make");
    private static readonly ProfilerMarker CopyMark = new ProfilerMarker("Gilla.Corpse.Copy");
    private static readonly ProfilerMarker RipMark = new ProfilerMarker("Gilla.Corpse.Rip");
    private static readonly ProfilerMarker HalfMark = new ProfilerMarker("Gilla.Corpse.Half");
    private static readonly ProfilerMarker InsideMark = new ProfilerMarker("Gilla.Corpse.Inside");
    private static readonly ProfilerMarker CopyBonesMark = new ProfilerMarker("Gilla.Corpse.CopyBones");
    private static readonly ProfilerMarker BoneMark = new ProfilerMarker("Gilla.Corpse.Bone");
    private static readonly Dictionary<(int, bool), Hold> holds = new Dictionary<ValueTuple<int, bool>, GillaCorpse.Hold>();
    public const float RipBias = 1.5f;
    private const int RipsAtOnce = 3;
    private const float RipWindow = 1.5f;
    private static readonly List<float> blastRips = new List<float>();
    // Build fields (rebuilt round 3).
    private Rigidbody[] drillStill;
    private float drillHeldTill = -1f;
    private readonly Vector4[] cutAcross = new Vector4[4];
    private bool headOn;
    private static readonly List<(int, bool)> onThese = new List<(int, bool)>();
    private bool live;
    private readonly List<Material> capsByJoint = new List<Material>();
    private readonly List<Material> capsMade = new List<Material>();
    public static int BroughtOut;
    public static string LastBroughtOut = "";
    private readonly float[][] armLeft = new float[4][];
    private readonly Mesh[] armLeftOf = new Mesh[4];
    private static readonly Dictionary<int, LateHook> lateHooks = new Dictionary<int, LateHook>();
    private static readonly List<int> lateGone = new List<int>();

}
