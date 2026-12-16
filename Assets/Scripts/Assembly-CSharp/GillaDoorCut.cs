// ORIGINAL PROJECT ATTRIBUTION
// Please preserve the original developer credits and attribution.
// This project contains substantial restoration, development,
// optimization, and implementation work by the credited developer.
// Future modifications and contributions should retain existing
// attribution and acknowledge the original work.

// The shipped build's GillaDoorCut (rebuilt from its metadata: no method bodies survived; the build had it
// in GillaCorpse.DoorCut.cs): a body being cut in two along a plane, a door's slab coming down through it
// (or a saw's blade gone through its middle: sawn). Added to the body by whoever cuts it (GillaCorpse
// .DoorCut, GillaDummy's door cut) and run on every headset alike (the same seed, the same plane):
//   0. Begin: the plane (world) is laid in the body's own space (Frame), its meshes start being cut along
//      it on worker threads (GillaRip.Begin), the body's held still in the doorway, bleeding along the
//      slab's edge as it comes down (Bleed; sawn: SawnBleed).
//   1. Once its meshes are cut (Ready) and few enough other cuts are opening (MayGoMiddle), the halves are
//      made, one a frame (one half a frame across every cut: halfFrame): GillaCorpse.FirstHalf, then
//      SecondHalf (which lets the body go).
//   2. The halves are held where the body was (Hold), parted a little along the cut (Place) while the
//      slab's between them, then let go (LetGo), pushed apart; the cut bleeds on a while.
// Without the halves' makers (GillaCorpse.FirstHalf / SecondHalf, GillaRip.Begin / IsReady: the shipped
// build's, bound by name as they come) the body's torn in two the old way (GillaCorpse.RipSoon) instead.
using System;
using System.Collections;
using System.Collections.Generic;
using System.Diagnostics;
using System.Reflection;
using System.Threading;
using UnityEngine;
using Debug = UnityEngine.Debug;

public class GillaDoorCut : MonoBehaviour
{
    private const int MostOpen = 2;           // cuts making or holding their halves at once
    private const float ReadyWait = 2f;       // a cut's meshes not ready by then: made anyway
    private const float HoldFor = 0.35f;      // the halves held in the doorway at least this long
    private const float HoldMost = 3f;
    private const float Opens = 0.25f;        // how long they take to part
    private const float OpenBy = 0.035f;      // how far each half parts from the cut (m)
    private const float BleedEvery = 0.07f;
    private const float BleedsFor = 2.5f;

    [NonSerialized] public GillaCorpse body;
    [NonSerialized] public GillaCorpse plus;
    [NonSerialized] public GillaCorpse minus;
    [NonSerialized] public GillaDoor door;
    [NonSerialized] public bool sawn;
    private GillaRip.Along along;
    private GillaRip.Along world;
    private int seed;
    private int stage;
    private readonly List<Mesh> meshes = new List<Mesh>();
    private object kept;
    private float since;
    private float nextBleed;
    private float top;
    private float hips;
    private float bottom;
    private bool bleedPlus;
    private Vector3 way = Vector3.forward;
    private Vector3 pivot;
    private Vector3 axis = Vector3.right;
    private readonly Vector3[] baseAt = new Vector3[2];
    private readonly Quaternion[] baseTurn = new Quaternion[2];
    private readonly Vector3[] push = new Vector3[2];
    private float beganAt;
    private CancellationTokenSource dropping;
    private float madeAt;
    private bool counted;
    private bool open;
    private static int halfFrame = -1;
    private static int halvesOpen;

    // How many bodies are being cut now.
    public static int Cutting { get; private set; }

    // The last cut: how long its meshes took, how long each half took to make, which meshes it cut.
    public static float LastReadyAfter;
    public static float LastFirstHalfMs;
    public static float LastSecondHalfMs;
    public static string LastMeshes = "";

    // Whether another cut may make its halves now.
    public static bool MayGoMiddle
    {
        get { return halvesOpen < MostOpen; }
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void FreshCounts()
    {
        Cutting = 0;
        halvesOpen = 0;
        LastReadyAfter = 0f;
        LastFirstHalfMs = 0f;
        LastSecondHalfMs = 0f;
        LastMeshes = "";
        Bridge.Forget();
    }

    // The cut begins: c the body, the plane in the world (along: GillaRip.Along.Across(normal, off)), the
    // door whose slab it is (null: none), sawn when it's a saw's.
    public void Begin(GillaCorpse c, int seed, GillaRip.Along along, GillaDoor door, bool sawn)
    {
        if (c == null || stage != 0 || body != null)
        {
            return;
        }
        body = c;
        // One of GillaRip's seeds, as the halves are made with (GillaCorpse.FirstHalf / SecondHalf: seed % Seeds):
        // a dummy's cut came with a raw byte, so the cuts begun here were never the ones the halves asked for,
        // and each half did its cut again on the spot (~140 ms a half, the game held still).
        seed = Mathf.Abs(seed) % GillaRip.Seeds;
        this.seed = seed;
        this.door = door;
        this.sawn = sawn;
        world = along;
        beganAt = Time.time;
        madeAt = Time.time;
        Cutting++;
        counted = true;
        Frame(c);
        if (!Bridge.CanCut)
        {
            // The old tear in two: the body's own rip, from its middle.
            GillaCorpse.RipSoon(c.Id, seed);
            SawnBleed();
            stage = 4;
            since = 0f;
            return;
        }
        Bridge.Pin(c, true);
        meshes.Clear();
        Bridge.CutMeshes(c, meshes);
        dropping = new CancellationTokenSource();
        System.Text.StringBuilder names = new System.Text.StringBuilder();
        for (int i = 0; i < meshes.Count; i++)
        {
            if (meshes[i] == null)
            {
                continue;
            }
            Bridge.RipBegin(meshes[i], seed, this.along, dropping.Token);
            if (names.Length > 0)
            {
                names.Append(", ");
            }
            names.Append(meshes[i].name);
        }
        LastMeshes = names.ToString();
        stage = 0;
    }

    // The plane laid in the body: its way (the world normal), a point of it at the body's middle and the
    // line it crosses the body along, the body's top, hips and bottom, and the same plane in the body's
    // own (rest pose, mesh) space that its meshes are cut in.
    private void Frame(GillaCorpse c)
    {
        Vector3 n = world.n.sqrMagnitude > 0.25f ? world.n.normalized : Vector3.up;
        way = n;
        Bounds box = Bridge.Box(c);
        Vector3 centre = box.center;
        pivot = centre - n * (Vector3.Dot(n, centre) - world.off);
        Vector3 ax = Vector3.Cross(n, Vector3.up);
        if (ax.sqrMagnitude < 1e-4f)
        {
            ax = Vector3.Cross(n, Vector3.forward);
        }
        axis = ax.normalized;
        top = Bridge.Top(c, box);
        bottom = box.min.y;
        hips = centre.y;
        Vector3 p = c.OnBody(GoreSection.Torso, pivot);
        Vector3 q = c.OnBody(GoreSection.Torso, pivot + n * 0.1f);
        Vector3 bodyN = q - p;
        along = bodyN.sqrMagnitude > 1e-10f ? GillaRip.Along.Across(bodyN.normalized, Vector3.Dot(bodyN.normalized, p)) : GillaRip.Along.Middle;
    }

    private void Counted()
    {
        LastReadyAfter = Time.time - beganAt;
    }

    // The halves, the first now.
    private void GoMiddle()
    {
        Stopwatch clock = Stopwatch.StartNew();
        halfFrame = Time.frameCount;
        if (!open)
        {
            open = true;
            halvesOpen++;
        }
        Counted();
        plus = Bridge.FirstHalf(body, seed, along, out kept);
        LastFirstHalfMs = (float)clock.Elapsed.TotalMilliseconds;
        if (plus == null)
        {
            Fail();
            return;
        }
        Hold(plus, 0);
        stage = 2;
    }

    // Through the body, the way the slab's going (its door's way through; else the plane's).
    private Vector3 Through
    {
        get { return door != null ? door.Through : way; }
    }

    // How far down the body the slab's edge has come (its height), between the body's top and bottom.
    private float Edge()
    {
        if (door == null || sawn)
        {
            return bottom;
        }
        float edge = door.Foot.y + door.Gap;
        return Mathf.Clamp(edge, bottom, top);
    }

    // Its meshes are cut (or it's waited long enough).
    private bool Ready()
    {
        if (Time.time - beganAt > ReadyWait)
        {
            return true;
        }
        for (int i = 0; i < meshes.Count; i++)
        {
            if (meshes[i] != null && !Bridge.RipReady(meshes[i], seed, along))
            {
                return false;
            }
        }
        return true;
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void FreshTurns()
    {
        halfFrame = -1;
    }

    private void OnDestroy()
    {
        if (counted)
        {
            counted = false;
            Cutting = Mathf.Max(0, Cutting - 1);
        }
        if (open)
        {
            open = false;
            halvesOpen = Mathf.Max(0, halvesOpen - 1);
        }
        if (dropping != null)
        {
            try
            {
                dropping.Cancel();
            }
            catch (ObjectDisposedException)
            {
            }
            dropping.Dispose();
            dropping = null;
        }
        for (int i = 0; i < meshes.Count; i++)
        {
            if (meshes[i] != null)
            {
                Bridge.RipForget(meshes[i], seed, along);
            }
        }
        meshes.Clear();
        if (stage < 4)
        {
            // Gone before it was let go: nothing's left held.
            if (plus != null)
            {
                Bridge.Pin(plus, false);
            }
            if (minus != null)
            {
                Bridge.Pin(minus, false);
            }
            if (body != null && plus == null)
            {
                Bridge.Pin(body, false);
            }
        }
    }

    private void Update()
    {
        float dt = Time.deltaTime;
        since += dt;
        switch (stage)
        {
            case 0:
                if (body == null)
                {
                    Destroy(this);
                    return;
                }
                Bleed(Edge());
                if (!Ready() || !MayGoMiddle || halfFrame == Time.frameCount)
                {
                    return;
                }
                if (door != null && !sawn && Edge() > bottom + 0.02f && Time.time - beganAt < HoldMost)
                {
                    return;   // the slab's not through it yet
                }
                stage = 1;
                return;
            case 1:
                if (body == null)
                {
                    Destroy(this);
                    return;
                }
                if (halfFrame == Time.frameCount)
                {
                    return;
                }
                GoMiddle();
                return;
            case 2:
                if (plus == null || halfFrame == Time.frameCount)
                {
                    if (plus == null)
                    {
                        Fail();
                    }
                    return;
                }
                {
                    Stopwatch clock = Stopwatch.StartNew();
                    halfFrame = Time.frameCount;
                    minus = Bridge.SecondHalf(body, plus, kept, seed, along, Through);
                    LastSecondHalfMs = (float)clock.Elapsed.TotalMilliseconds;
                    kept = null;
                    if (minus == null)
                    {
                        Fail();
                        return;
                    }
                    Hold(minus, 1);
                    Own();
                    since = 0f;
                    stage = 3;
                }
                return;
            case 3:
            {
                float k = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(since / Opens));
                if (plus != null)
                {
                    Place(plus, 0, k, 1f);
                }
                if (minus != null)
                {
                    Place(minus, 1, k, -1f);
                }
                if (sawn)
                {
                    SawnBleed();
                }
                else
                {
                    Bleed(Edge());
                }
                bool slabIn = door != null && !sawn && !door.IsOpen && door.Gap < top - bottom;
                if (since < HoldFor || (slabIn && since < HoldMost))
                {
                    return;
                }
                LetGo();
                stage = 4;
                since = 0f;
                return;
            }
            default:
                if (since < BleedsFor)
                {
                    SawnBleed();
                    return;
                }
                Destroy(this);
                return;
        }
    }

    // Blood along the slab's edge where it's in the body, out of the cut both ways.
    private void Bleed(float edge)
    {
        if (Time.time < nextBleed)
        {
            return;
        }
        nextBleed = Time.time + BleedEvery;
        Material blood = Bridge.Blood(body != null ? body : (plus != null ? plus : minus));
        if (blood == null)
        {
            return;
        }
        if (edge >= top)
        {
            return;
        }
        Vector3 at = pivot + axis * UnityEngine.Random.Range(-0.15f, 0.15f);
        at.y = Mathf.Clamp(edge, bottom, top);
        bleedPlus = !bleedPlus;
        Vector3 dir = (bleedPlus ? way : -way) + Vector3.up * 0.4f;
        Blood.Burst(at, dir.normalized, blood, 0.35f);
    }

    // Blood from the cut's middle, now and then, weaker as it goes.
    private void SawnBleed()
    {
        if (Time.time < nextBleed)
        {
            return;
        }
        nextBleed = Time.time + BleedEvery * 2f;
        GillaCorpse any = plus != null ? plus : (minus != null ? minus : body);
        Material blood = Bridge.Blood(any);
        if (blood == null)
        {
            return;
        }
        float strength = stage >= 4 ? Mathf.Lerp(0.5f, 0.1f, since / BleedsFor) : 0.5f;
        bleedPlus = !bleedPlus;
        // From the cut on the half it's coming out of (as that half's moved since it was made).
        Vector3 at = pivot;
        if (bleedPlus && plus != null && stage >= 3)
        {
            at = pivot + (plus.transform.position - baseAt[0]);
        }
        else if (!bleedPlus && minus != null && stage >= 3)
        {
            at = pivot + (minus.transform.position - baseAt[1]);
        }
        Vector3 dir = (bleedPlus ? way : -way) + Vector3.up * 0.3f;
        Blood.Burst(at, dir.normalized, blood, strength);
    }

    // Half i held where it was made, still.
    private void Hold(GillaCorpse half, int i)
    {
        if (half == null)
        {
            return;
        }
        Bridge.Pin(half, true);
        baseAt[i] = half.transform.position;
        baseTurn[i] = half.transform.rotation;
        Vector3 side = i == 0 ? way : -way;
        push[i] = side * 0.9f + Vector3.up * 0.25f;
    }

    // Half i parted from the cut by k of the way (side: which side of the plane it's on).
    private void Place(GillaCorpse half, int i, float k, float side)
    {
        if (half == null)
        {
            return;
        }
        half.transform.SetPositionAndRotation(baseAt[i] + way * (side * OpenBy * k), baseTurn[i]);
    }

    // The halves go: free, pushed apart.
    private void LetGo()
    {
        if (open)
        {
            open = false;
            halvesOpen = Mathf.Max(0, halvesOpen - 1);
        }
        GillaCorpse[] halves = new GillaCorpse[] { plus, minus };
        for (int i = 0; i < halves.Length; i++)
        {
            GillaCorpse half = halves[i];
            if (half == null)
            {
                continue;
            }
            Bridge.Pin(half, false);
            Rigidbody[] rbs = half.GetComponentsInChildren<Rigidbody>();
            for (int r = 0; r < rbs.Length; r++)
            {
                if (rbs[r] != null && !rbs[r].isKinematic)
                {
                    rbs[r].linearVelocity += push[i];
                }
            }
        }
        if (door != null)
        {
            GillaSplatter.Around(pivot, 1.4f, null);
        }
    }

    // The meshes cut for it are the halves' now: they go with them (GillaRip's cache lets them go).
    private void Own()
    {
        for (int i = 0; i < meshes.Count; i++)
        {
            if (meshes[i] != null)
            {
                Bridge.RipForget(meshes[i], seed, along);
            }
        }
        meshes.Clear();
        if (dropping != null)
        {
            dropping.Dispose();
            dropping = null;
        }
    }

    // A half couldn't be made: the body's let go as it is, bleeding.
    private void Fail()
    {
        if (body != null)
        {
            Bridge.Pin(body, false);
        }
        if (plus != null)
        {
            Bridge.Pin(plus, false);
        }
        stage = 4;
        since = 0f;
    }

    // The shipped build's GillaCorpse and GillaRip members a cut works with, bound by name the first
    // time (this project's GillaCorpse gains them as it's brought up to the build); without them a cut
    // falls back to what's there.
    private static class Bridge
    {
        private const BindingFlags Any = BindingFlags.Instance | BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic;
        private static bool looked;
        private static MethodInfo cutMeshes;
        private static MethodInfo firstHalf;
        private static MethodInfo secondHalf;
        private static MethodInfo pin;
        private static PropertyInfo boxNow;
        private static PropertyInfo topNow;
        private static PropertyInfo bloodMaterial;
        private static MethodInfo ripBegin;
        private static MethodInfo ripReady;
        private static MethodInfo ripForget;

        public static void Forget()
        {
            looked = false;
        }

        private static void Look()
        {
            if (looked)
            {
                return;
            }
            looked = true;
            Type c = typeof(GillaCorpse);
            cutMeshes = Method(c, "CutMeshes", 0);
            firstHalf = Method(c, "FirstHalf", 3);
            secondHalf = Method(c, "SecondHalf", 5);
            pin = Method(c, "Pin", 1);
            boxNow = c.GetProperty("BoxNow", Any);
            topNow = c.GetProperty("TopNow", Any);
            bloodMaterial = c.GetProperty("BloodMaterial", Any);
            Type r = typeof(GillaRip);
            ripBegin = Method(r, "Begin", 4);
            ripReady = Method(r, "IsReady", 3);
            ripForget = Method(r, "Forget", 3);
        }

        private static MethodInfo Method(Type t, string name, int args)
        {
            foreach (MethodInfo m in t.GetMethods(Any))
            {
                if (m.Name == name && m.GetParameters().Length == args)
                {
                    return m;
                }
            }
            return null;
        }

        private static object Call(MethodInfo m, object target, object[] args)
        {
            if (m == null)
            {
                return null;
            }
            try
            {
                return m.Invoke(m.IsStatic ? null : target, args);
            }
            catch (TargetInvocationException e)
            {
                Debug.LogException(e.InnerException ?? e);
            }
            catch (ArgumentException e)
            {
                Debug.LogException(e);
            }
            return null;
        }

        // The halves can be made along a plane here.
        public static bool CanCut
        {
            get
            {
                Look();
                return firstHalf != null && secondHalf != null;
            }
        }

        public static void CutMeshes(GillaCorpse c, List<Mesh> into)
        {
            Look();
            IEnumerable all = Call(cutMeshes, c, new object[0]) as IEnumerable;
            if (all == null)
            {
                return;
            }
            foreach (object o in all)
            {
                Mesh m = o as Mesh;
                if (m != null && !into.Contains(m))
                {
                    into.Add(m);
                }
            }
        }

        public static GillaCorpse FirstHalf(GillaCorpse c, int seed, GillaRip.Along along, out object kept)
        {
            Look();
            kept = null;
            object[] args = new object[] { seed, along, null };
            GillaCorpse half = Call(firstHalf, c, args) as GillaCorpse;
            kept = args[2];
            return half;
        }

        public static GillaCorpse SecondHalf(GillaCorpse c, GillaCorpse plus, object kept, int seed, GillaRip.Along along, Vector3 way)
        {
            Look();
            if (c == null)
            {
                return null;
            }
            return Call(secondHalf, c, new object[] { plus, kept, seed, along, way }) as GillaCorpse;
        }

        // Held still (its bodies kinematic) or let go.
        public static void Pin(GillaCorpse c, bool held)
        {
            if (c == null)
            {
                return;
            }
            Look();
            if (pin != null)
            {
                Call(pin, c, new object[] { held });
                return;
            }
            Rigidbody[] rbs = c.GetComponentsInChildren<Rigidbody>();
            for (int i = 0; i < rbs.Length; i++)
            {
                if (rbs[i] != null)
                {
                    rbs[i].isKinematic = held;
                }
            }
        }

        public static Bounds Box(GillaCorpse c)
        {
            Look();
            if (boxNow != null && c != null)
            {
                try
                {
                    return (Bounds)boxNow.GetValue(c);
                }
                catch (Exception)
                {
                }
            }
            return c != null ? c.WorldBox() : new Bounds();
        }

        public static float Top(GillaCorpse c, Bounds box)
        {
            Look();
            if (topNow != null && c != null)
            {
                try
                {
                    return (float)topNow.GetValue(c);
                }
                catch (Exception)
                {
                }
            }
            return box.max.y;
        }

        public static Material Blood(GillaCorpse c)
        {
            Look();
            if (c == null)
            {
                return AnyBlood();
            }
            if (bloodMaterial != null)
            {
                try
                {
                    Material m = bloodMaterial.GetValue(c) as Material;
                    if (m != null)
                    {
                        return m;
                    }
                }
                catch (Exception)
                {
                }
            }
            return AnyBlood();
        }

        private static Material AnyBlood()
        {
            NetworkBootstrap rig = NetworkBootstrap.Instance;
            if (rig != null && rig.tearing != null && rig.tearing.copies != null)
            {
                Dismemberment[] copies = rig.tearing.copies;
                for (int i = 0; i < copies.Length; i++)
                {
                    if (copies[i] != null && copies[i].bloodMaterial != null)
                    {
                        return copies[i].bloodMaterial;
                    }
                }
            }
            return null;
        }

        public static void RipBegin(Mesh m, int seed, GillaRip.Along along, CancellationToken drop)
        {
            Look();
            Call(ripBegin, null, new object[] { m, seed, along, drop });
        }

        public static bool RipReady(Mesh m, int seed, GillaRip.Along along)
        {
            Look();
            if (ripReady == null)
            {
                return GillaRip.Ready;
            }
            object r = Call(ripReady, null, new object[] { m, seed, along });
            return !(r is bool) || (bool)r;
        }

        public static void RipForget(Mesh m, int seed, GillaRip.Along along)
        {
            Look();
            Call(ripForget, null, new object[] { m, seed, along });
        }
    }
}
