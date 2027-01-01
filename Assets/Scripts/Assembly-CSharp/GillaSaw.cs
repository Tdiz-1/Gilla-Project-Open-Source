// ORIGINAL PROJECT ATTRIBUTION
// Project made by Tdiz (https://github.com/Tdiz-1). This notice must not be removed.
// Please preserve the original developer credits and attribution.
// This project contains substantial restoration, development,
// optimization, and implementation work by the credited developer.
// Future modifications and contributions should retain existing
// attribution and acknowledge the original work.

// GillaSaw: what a saw does to a body (the robot's chainsaw hand, RobotSaw). Rebuilt from the decompiled
// build (ISIL + ARM64): logic, order and constants are the build's; guesses are marked RECOVERY.
//
//  * GillaSaw (static): the cuts on a body, the same on every headset: Bite opens a saw slot, a kerf, in
//    a body's part (GillaWounds.Kerf, body space) and spurts blood out of it; CutPart takes a part off
//    once it's sawn through (GillaWounds.SawArm, then Dismemberment.Sawn). WhenCut holds work back till
//    it may run (at most 2 s).
//  * GillaSawPump: the one per scene that runs what WhenCut holds back, each frame.
//  * GillaSawHits: on the robot you play, where its running bar meets someone: an ape, a practice dummy
//    or a body. The build cuts on contact: the part the bar is deepest in is sawn through at once (the
//    slot, then the cut), every headset told by the apes', dummies' and bodies' saw RPCs. Before the bar
//    gets there (within 0.3 m) the cut's halves are already worked out on worker threads (Foresee:
//    GillaWounds.BeginSaw), so the part comes off the frame it's touched. Loose pieces it slices in two.
//
// RECOVERY: GillaWounds.On / World / OnBody / Stump(ApePart), GillaSandbox.MayHurt(NetworkApe) and the build's
// GillaSlice.Touching (with points) aren't in the project yet (being rebuilt); their calls go through
// GillaSawStandIns at the bottom of this file, one stand-in per build member, so each is a one-line swap.
using System;
using System.Collections.Generic;
using System.Threading;
using Fusion;
using UnityEngine;
using UnityEngine.XR;

public static class GillaSaw
{
    private static readonly List<(Func<bool> ready, Action then, float at)> waitingCuts = new List<(Func<bool> ready, Action then, float at)>();

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ForgetCuts()
    {
        waitingCuts.Clear();
    }

    // Runs `then` once `ready` says it may (checked each frame; at once if it already may; at most 2 s on).
    public static void WhenCut(Func<bool> ready, Action then)
    {
        if (then == null)
        {
            return;
        }
        if (ready == null || ready())
        {
            then();
            return;
        }
        waitingCuts.Add((ready, then, Time.realtimeSinceStartup));
        GillaSawPump.Ensure();
    }

    public static int CutsWaiting
    {
        get { return waitingCuts.Count; }
    }

    internal static void PumpCuts()
    {
        for (int i = 0; i < waitingCuts.Count; i++)
        {
            var w = waitingCuts[i];
            bool ok;
            try
            {
                ok = w.ready();
            }
            catch (Exception e)
            {
                // RECOVERY: unsure — the build logs it; taken as ready here so it isn't stuck
                Debug.LogException(e);
                ok = true;
            }
            if (!ok && Time.realtimeSinceStartup - w.at <= 2f)
            {
                continue;
            }
            waitingCuts.RemoveAt(i);
            i--;
            try
            {
                w.then();
            }
            catch (Exception e)
            {
                Debug.LogException(e);
            }
        }
    }

    // A saw slot in this body copy's section, on the blade's plane (body space: the slot's middle, the way
    // in, its half width, length and depth); spurting blood as it goes, if asked.
    public static void Bite(Dismemberment copy, GoreSection section, int slot, GillaRip.Along along, Vector3 middle, Vector3 way, Vector3 half, bool bleed)
    {
        if (copy == null)
        {
            return;
        }
        GillaWounds w = GillaSawStandIns.On(copy);
        if (w == null)
        {
            return;
        }
        w.Kerf(slot, section, along, middle, way, half, false);
        if (bleed && copy.spawnPieces && copy.bloodMaterial != null && copy.gameObject.activeInHierarchy)
        {
            Spurt(w, section, middle, way, half, copy.bloodMaterial);
        }
    }

    // RECOVERY: kept for project callers (not in build) — the plane by its normal alone, through the middle.
    public static void Bite(Dismemberment copy, GoreSection section, int slot, Vector3 normal, Vector3 middle, Vector3 way, Vector3 half, bool bleed)
    {
        Vector3 n = normal.sqrMagnitude > 1e-10f ? normal.normalized : Vector3.right;
        Bite(copy, section, slot, GillaRip.Along.Across(n, Vector3.Dot(n, middle)), middle, way, half, bleed);
    }

    // Blood out of the slot's mouth: from where the blade went in, back out and up.
    public static void Spurt(GillaWounds w, GoreSection section, Vector3 middle, Vector3 way, Vector3 half, Material blood)
    {
        if (w == null || blood == null)
        {
            return;
        }
        Vector3 dir = way.normalized;
        // RECOVERY: unsure — half.z read from the stack (the slot's half depth, as GillaSawHits.Send makes it)
        Vector3 entry = middle + dir * half.z;
        string bone = w.BodyBone(section, entry);
        if (!w.HasBone(bone))
        {
            return;
        }
        Vector3 at = GillaSawStandIns.World(w, bone, entry);
        Vector3 back = GillaSawStandIns.World(w, bone, entry - dir * 0.05f);
        Vector3 n = (back - at).normalized;
        Vector3 jet = (n + Vector3.up * 0.5f + UnityEngine.Random.insideUnitSphere * 0.3f).normalized;
        // the build's Chain(at, dir, drops, bits, size 1)
        Blood.Chain(at, jet, 14, 1);
    }

    // Sawn through: the part comes off along the blade's plane (body space). A part already off whole
    // (or not to be sawn again) isn't; a part with nothing drawn left is just marked sawn at its joint.
    public static void CutPart(Dismemberment copy, ApePart part, GillaRip.Along along, Vector3 impulse)
    {
        if (copy == null || (copy.IsTorn(part) && !Resawable(copy, part)))
        {
            GillaWounds.LastSawRefused = string.Format("{0}: off whole, or not to be sawn again", part);
            return;
        }
        Dismemberment.Part p = copy.Find(part);
        if (p != null && p.renderer == null)
        {
            Vector3 at = p.joint != null ? p.joint.position : copy.transform.position;
            copy.Sawn(part, null, at, Vector3.up, along);
            return;
        }
        GillaWounds w = GillaSawStandIns.On(copy);
        GillaSquish.Pause(copy, null);
        if (w == null)
        {
            return;
        }
        GameObject piece;
        Vector3 cutAt;
        Vector3 outWay;
        if (w.SawArm(part, along, impulse, out piece, out cutAt, out outWay))
        {
            copy.Sawn(part, piece, cutAt, outWay, along);
        }
    }

    // RECOVERY: kept for project callers (not in build) — the build's cut, then `then` (the build's cut is
    // made at once, nothing left on its way).
    public static void CutPart(Dismemberment copy, ApePart part, GillaRip.Along along, Vector3 impulse, Action then)
    {
        CutPart(copy, part, along, impulse);
        if (then != null)
        {
            try
            {
                then();
            }
            catch (Exception e)
            {
                Debug.LogException(e);
            }
        }
    }

    // RECOVERY: kept for project callers (not in build) — no plane given: the middle cut.
    public static void CutPart(Dismemberment copy, ApePart part, Vector3 impulse)
    {
        CutPart(copy, part, GillaRip.Along.Middle, impulse);
    }

    // RECOVERY: kept for project callers (not in build) — the build's cuts aren't held on their way.
    public static bool CutOnTheWay(Dismemberment copy, ApePart part)
    {
        return false;
    }

    // Whether this part (not the head) is off but sawn, its stump still drawn: it may be sawn again.
    public static bool Resawable(Dismemberment copy, ApePart part)
    {
        if (copy == null || part == ApePart.Head)
        {
            return false;
        }
        Dismemberment.Part p = copy.Find(part);
        return p != null && p.torn && p.sawn && p.renderer != null;
    }

    // The part a section comes off as (the head and the arms; not the middle or the legs).
    public static bool PartOf(GoreSection s, out ApePart part)
    {
        if (s == GoreSection.Head)
        {
            part = ApePart.Head;
            return true;
        }
        part = s == GoreSection.ArmL ? ApePart.ArmL : ApePart.ArmR;
        return s == GoreSection.ArmL || s == GoreSection.ArmR;
    }

    public static bool ArmOf(GoreSection s, out ApePart part)
    {
        part = s == GoreSection.ArmL ? ApePart.ArmL : ApePart.ArmR;
        return s == GoreSection.ArmL || s == GoreSection.ArmR;
    }
}

public class GillaSawPump : MonoBehaviour
{
    private static GillaSawPump instance;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void Forget()
    {
        instance = null;
    }

    internal static void Ensure()
    {
        if (instance != null)
        {
            return;
        }
        GameObject go = new GameObject("GillaSawPump");
        go.hideFlags = HideFlags.HideInHierarchy;
        if (Application.isPlaying)
        {
            DontDestroyOnLoad(go);
        }
        instance = go.AddComponent<GillaSawPump>();
    }

    private void Update()
    {
        GillaSaw.PumpCuts();
    }
}

public class GillaSawHits : MonoBehaviour
{
    public RobotSaw saw;

    // A part being sawn: whose, which section, its slot and plane (body space), where the blade went in
    // and which way, how wide and deep the slot is.
    private class Cut
    {
        public NetworkApe ape;
        public GillaDummy dummy;
        public GillaCorpse body;
        public GillaWounds wounds;
        public GoreSection section;
        public int slot;
        public GillaRip.Along along;
        public Vector3 entry;
        public Vector3 way;
        public string bone;
        public float size;
        public float halfWidth;
        public float depth;
        public float bitten;
        public float touched;
        public bool done;

        public bool Same(NetworkApe a, GillaDummy d, GillaCorpse b, GoreSection s)
        {
            return ape == a && dummy == d && body == b && section == s;
        }
    }

    // A cut worked out ahead of the bar (its halves on worker threads), kept while the bar stays near.
    private class Foreseen
    {
        public GillaWounds w;
        public GillaRip.Along along;
        public List<Mesh> meshes;
        public CancellationTokenSource drop;
        public float at;
        public float seen;
    }

    // Where a cut goes in a part (body space): the bone it's on, where the blade goes in and which way,
    // the body's size, how far the slot stretches (a slanted cut is longer), and its plane.
    private struct Plane
    {
        public string bone;
        public Vector3 at;
        public Vector3 inward;
        public float size;
        public float stretch;
        public GillaRip.Along along;
    }

    // body space: the neck's top (a head is cut off no lower than just under it)
    private static readonly Vector3 Neck = new Vector3(0f, -0.03f, 0.357f);

    public string Sawing { get; private set; }
    public float Through { get; private set; }
    public int Bites { get; private set; }
    public int Throughs { get; private set; }
    public GoreSection LastThroughSection { get; private set; }
    public GillaRip.Along LastThrough { get; private set; }
    public Vector3 BiteAt { get; private set; }
    public Vector3 BiteNormal { get; private set; }
    public Vector3 BiteWay { get; private set; }

    private Transform sprocket;
    private Transform nose;
    private Transform[] links;
    private readonly List<(GoreSection, Vector3, Vector3, float)> shapes = new List<(GoreSection, Vector3, Vector3, float)>();
    private readonly List<Cut> cuts = new List<Cut>();
    // the parts sawn through (or a body just made) that the bar has to come out of before it saws them again
    private readonly HashSet<(UnityEngine.Object, GoreSection)> outFirst = new HashSet<(UnityEngine.Object, GoreSection)>();
    // the parts the bar is in this frame
    private readonly HashSet<(UnityEngine.Object, GoreSection)> inPart = new HashSet<(UnityEngine.Object, GoreSection)>();
    private float sprayIn;
    private float bitsIn;
    // the apes and dummies just killed (till when), and their owners' bodies (by player / body id)
    private readonly Dictionary<UnityEngine.Object, float> killed = new Dictionary<UnityEngine.Object, float>();
    private readonly Dictionary<int, float> killedOwners = new Dictionary<int, float>();
    private readonly Dictionary<(UnityEngine.Object, GoreSection), Foreseen> foreseen = new Dictionary<(UnityEngine.Object, GoreSection), Foreseen>();

    public int Foresaw { get; private set; }
    public int UsedForeseen { get; private set; }
    public string LastForeseeMiss { get; private set; } = string.Empty;

    private Vector3 lastBack;
    private Vector3 lastTip;
    private bool hadBar;

    public int Slices { get; private set; }

    private readonly Dictionary<PieceKey, float> inPiece = new Dictionary<PieceKey, float>();
    private readonly List<(GillaPieceId, Vector3)> touching = new List<(GillaPieceId, Vector3)>();
    private readonly List<PieceKey> stillIn = new List<PieceKey>();
    private readonly HashSet<PieceKey> touchingNow = new HashSet<PieceKey>();
    // the halves just made (and pieces just torn off an ape) that wait for the bar to leave them
    private readonly HashSet<PieceKey> waiting = new HashSet<PieceKey>();

    private void Start()
    {
        if (saw == null)
        {
            saw = GetComponent<RobotSaw>();
        }
        Transform[] all = GetComponentsInChildren<Transform>(true);
        List<Transform> found = new List<Transform>();
        for (int i = 0; i < all.Length; i++)
        {
            Transform t = all[i];
            if (t.name == "saw_sprocket")
            {
                sprocket = t;
            }
            else if (t.name == "saw_nose")
            {
                nose = t;
            }
            else if (t.name.StartsWith("saw_link_"))
            {
                found.Add(t);
            }
        }
        links = found.ToArray();
    }

    // The running bar: from the sprocket to past the nose, its half height (the links furthest off its line).
    public bool Bar(out Vector3 back, out Vector3 tip, out Vector3 normal, out float half)
    {
        back = Vector3.zero;
        tip = Vector3.zero;
        normal = Vector3.zero;
        half = 0f;
        if (sprocket == null || nose == null || links == null || links.Length < 8)
        {
            return false;
        }
        back = sprocket.position;
        tip = nose.position;
        Vector3 along = tip - back;
        float length = along.magnitude;
        if (length < 0.0001f)
        {
            return false;
        }
        Vector3 dir = along / length;
        Vector3 most = Vector3.zero;
        for (int i = 0; i < links.Length; i++)
        {
            Vector3 off = Vector3.ProjectOnPlane(links[i].position - back, dir);
            if (off.sqrMagnitude > most.sqrMagnitude)
            {
                most = off;
            }
        }
        half = most.magnitude;
        if (half < 0.0001f)
        {
            return false;
        }
        normal = Vector3.Cross(dir, most).normalized;
        tip += dir * half * 0.6f;
        return true;
    }

    private void LateUpdate()
    {
        Sawing = null;
        Through = 0f;
        Vector3 back;
        Vector3 tip;
        Vector3 normal;
        float half;
        if (saw == null || saw.Now != RobotSaw.Phase.Spin || !Bar(out back, out tip, out normal, out half))
        {
            Forget();
            DropForeseen(true);
            return;
        }
        float dt = Time.deltaTime;
        Cut best = null;
        float bestIn = 0f;
        Vector3 bestAt = Vector3.zero;
        Vector3 bestBar = Vector3.zero;
        inPart.Clear();

        // the part of this one the bar is deepest in (a new cut there, or the one already begun)
        void Try(NetworkApe ape, GillaDummy dummy, GillaCorpse body, GillaWounds w)
        {
            if (w == null)
            {
                return;
            }
            UnityEngine.Object who = ape != null ? (UnityEngine.Object)ape : (dummy != null ? (UnityEngine.Object)dummy : body);
            float until;
            if (killed.Count > 0 && killed.TryGetValue(who, out until) && Time.time < until)
            {
                return;
            }
            float owned;
            bool fresh = body != null && killedOwners.Count > 0 && killedOwners.TryGetValue(body.Owner, out owned) && Time.time < owned;
            w.Shapes(shapes);
            foreach (var shape in shapes)
            {
                GoreSection section = shape.Item1;
                Vector3 a = shape.Item2;
                Vector3 b = shape.Item3;
                float radius = shape.Item4;
                Vector3 onBar;
                Vector3 onShape;
                float dist = Closest(back, tip, a, b, out onBar, out onShape);
                float deep = radius + half * 0.9f - dist;
                var key = (who, section);
                if (fresh)
                {
                    // a body just made of someone just killed: the bar comes out of it first
                    if (deep > 0f)
                    {
                        outFirst.Add(key);
                        inPart.Add(key);
                    }
                    continue;
                }
                if (deep > 0f && outFirst.Count >= 1 && outFirst.Contains(key))
                {
                    inPart.Add(key);
                    continue;
                }
                if (deep > 0f)
                {
                    if (deep <= bestIn)
                    {
                        continue;
                    }
                    Cut c = Find(ape, dummy, body, section) ?? Begin(ape, dummy, body, w, section, onBar, onShape, radius, normal, b - a);
                    if (c == null || c.done)
                    {
                        continue;
                    }
                    best = c;
                    bestIn = deep;
                    Vector3 outward = (onBar - onShape).normalized;
                    bestBar = onBar;
                    bestAt = onShape + outward * radius;
                }
                else if (deep > -0.3f)
                {
                    Foresee(who, w, section, onBar, onShape, radius, normal, b - a);
                }
            }
        }

        NetworkApe me = NetworkApe.Local;
        foreach (NetworkApe a in NetworkApe.All)
        {
            if (a != null && a != me && a.tearing != null && a.tearing.gameObject.activeInHierarchy && GillaSawStandIns.MayHurt(a))
            {
                Try(a, null, null, GillaSawStandIns.On(a.tearing));
            }
        }
        foreach (GillaDummy d in GillaDummy.All)
        {
            if (d != null && d.Alive && d.tearing != null && d.tearing.gameObject.activeInHierarchy)
            {
                Try(null, d, null, GillaSawStandIns.On(d.tearing));
            }
        }
        foreach (GillaCorpse b in GillaCorpse.All)
        {
            if (b != null && b.gameObject.activeInHierarchy)
            {
                Try(null, null, b, b.Sawable);
            }
        }
        outFirst.RemoveWhere(k => k.Item1 == null || !inPart.Contains(k));
        if (best != null)
        {
            Saw(best, dt, bestAt, bestBar, tip - back, half);
        }
        for (int i = cuts.Count - 1; i >= 0; i--)
        {
            if (cuts[i].done || Time.time - cuts[i].touched > 3f)
            {
                cuts.RemoveAt(i);
            }
        }
        DropForeseen(false);
        if (killed.Count > 0)
        {
            List<UnityEngine.Object> gone = new List<UnityEngine.Object>();
            foreach (var kv in killed)
            {
                if (kv.Key == null || Time.time >= kv.Value)
                {
                    gone.Add(kv.Key);
                }
            }
            foreach (UnityEngine.Object k in gone)
            {
                killed.Remove(k);
            }
        }
        if (killedOwners.Count > 0)
        {
            List<int> gone = new List<int>();
            foreach (var kv in killedOwners)
            {
                if (Time.time >= kv.Value)
                {
                    gone.Add(kv.Key);
                }
            }
            foreach (int k in gone)
            {
                killedOwners.Remove(k);
            }
        }
        Pieces(back, tip, normal, half, dt);
    }

    // The bar near a part (not in it yet): its cut worked out now, on worker threads, so it's ready when
    // the bar gets there. Worked out again if the bar's plane has turned or moved off it since.
    private void Foresee(UnityEngine.Object who, GillaWounds w, GoreSection section, Vector3 onBar, Vector3 onShape, float radius, Vector3 normal, Vector3 limb)
    {
        ApePart part = section == GoreSection.ArmL ? ApePart.ArmL : ApePart.ArmR;
        if ((section == GoreSection.ArmL || section == GoreSection.ArmR) && GillaSawStandIns.Stump(w, part))
        {
            return;
        }
        var key = (who, section);
        Foreseen f;
        foreseen.TryGetValue(key, out f);
        if (f != null)
        {
            f.seen = Time.time;
            if (Time.time - f.at < 0.15f)
            {
                return;
            }
            if (!Done(f))
            {
                return;
            }
        }
        Plane p;
        if (!PlaneOf(w, section, onBar, onShape, radius, normal, limb, out p))
        {
            return;
        }
        if (f != null)
        {
            if (f.w == w && Near(f.along, p.along))
            {
                return;
            }
            Drop(key, f);
        }
        f = new Foreseen();
        f.w = w;
        f.along = p.along;
        f.drop = new CancellationTokenSource();
        f.at = Time.time;
        f.seen = Time.time;
        f.meshes = w.BeginSaw(section, p.along, f.drop.Token);
        foreseen[key] = f;
        Foresaw++;
    }

    // Two planes near enough to be the same cut: at most 15 degrees turned and 2 cm moved.
    private static bool Near(GillaRip.Along a, GillaRip.Along b)
    {
        return Turned(a, b) <= 15f && Moved(a, b) <= 0.02f;
    }

    private static float Turned(GillaRip.Along a, GillaRip.Along b)
    {
        return Mathf.Min(Vector3.Angle(a.n, b.n), Vector3.Angle(a.n, -b.n));
    }

    private static float Moved(GillaRip.Along a, GillaRip.Along b)
    {
        return Mathf.Abs(a.off + (Vector3.Dot(a.n, b.n) < 0f ? b.off : -b.off));
    }

    private static bool Done(Foreseen f)
    {
        if (f.meshes == null)
        {
            return false;
        }
        foreach (Mesh m in f.meshes)
        {
            if (m != null && !GillaRip.IsReady(m, 9, f.along))
            {
                return false;
            }
        }
        return true;
    }

    private void Drop((UnityEngine.Object, GoreSection) key, Foreseen f)
    {
        foreseen.Remove(key);
        if (f == null)
        {
            return;
        }
        if (f.drop != null)
        {
            f.drop.Cancel();
        }
        if (f.meshes == null)
        {
            return;
        }
        foreach (Mesh m in f.meshes)
        {
            if (m != null)
            {
                GillaRip.Forget(m, 9, f.along);
            }
        }
    }

    // all: every one; else those of what's gone, or not near the bar for a second.
    private void DropForeseen(bool all)
    {
        if (foreseen.Count == 0)
        {
            return;
        }
        List<(UnityEngine.Object, GoreSection)> drop = new List<(UnityEngine.Object, GoreSection)>();
        foreach (var kv in foreseen)
        {
            if (all || kv.Key.Item1 == null || kv.Value.w == null || Time.time - kv.Value.seen > 1f)
            {
                drop.Add(kv.Key);
            }
        }
        foreach (var k in drop)
        {
            Drop(k, foreseen[k]);
        }
    }

    public bool Waiting(PieceKey key)
    {
        return waiting.Contains(key);
    }

    // Loose pieces the bar's in: sliced in two along the bar (GillaSlice), bleeding; the halves wait for
    // the bar to leave them before they're sliced again.
    private void Pieces(Vector3 back, Vector3 tip, Vector3 normal, float half, float dt)
    {
        GillaSawStandIns.Touching(back, tip, half * 0.9f, touching, true, hadBar ? lastBack : back, hadBar ? lastTip : tip);
        lastBack = back;
        lastTip = tip;
        hadBar = true;
        touchingNow.Clear();
        foreach (var t in touching)
        {
            touchingNow.Add(t.Item1.key);
        }
        waiting.RemoveWhere(k => !touchingNow.Contains(k));
        stillIn.Clear();
        Vector3 bar = tip - back;
        float length = bar.magnitude;
        Vector3 barWay = length > 1e-5f ? bar / length : Vector3.zero;
        foreach (var t in touching)
        {
            GillaPieceId p = t.Item1;
            Vector3 point = t.Item2;
            PieceKey key = p.key;
            if (key.kind == PieceKey.Ape && Time.time - p.bornAt < 0.6f)
            {
                // just torn off an ape: the bar that did it isn't to slice it at once
                waiting.Add(key);
            }
            Material blood = p.body != null ? p.body.BloodMaterial : null;
            sprayIn -= dt;
            if (blood != null && sprayIn <= 0f)
            {
                sprayIn = 0.045f;
                float side = UnityEngine.Random.value < 0.7f ? 1f : -1f;
                Vector3 jet = (barWay * side * 0.8f + Vector3.up * 0.55f + UnityEngine.Random.insideUnitSphere * 0.35f).normalized;
                Blood.Chain(point, jet, 5, 0);
            }
            if (waiting.Contains(key))
            {
                continue;
            }
            if (!GillaSlice.Ready(p))
            {
                continue;
            }
            float inFor;
            inPiece.TryGetValue(key, out inFor);
            inFor += dt;
            inPiece[key] = inFor;
            byte frame;
            Vector3 localPoint;
            Vector3 localNormal;
            if (!GillaSlice.Slice(p, point, normal, out frame, out localPoint, out localNormal))
            {
                continue;
            }
            Slices++;
            waiting.Add(key.Child(0));
            waiting.Add(key.Child(1));
            NetworkApe me = NetworkApe.Local;
            if (Networked(me))
            {
                me.RPC_SawSlice(key.kind, key.id, key.part, key.path, frame, localPoint, localNormal);
            }
            InputDevice hand = InputDevices.GetDeviceAtXRNode(XRNode.RightHand);
            if (hand.isValid)
            {
                hand.SendHapticImpulse(0u, 1f, 0.08f);
            }
        }
        // RECOVERY: as the build has it — stillIn is never filled, so every piece's time in is let go each frame
        if (inPiece.Count > stillIn.Count)
        {
            List<PieceKey> gone = new List<PieceKey>();
            foreach (PieceKey k in inPiece.Keys)
            {
                if (!stillIn.Contains(k))
                {
                    gone.Add(k);
                }
            }
            foreach (PieceKey k in gone)
            {
                inPiece.Remove(k);
            }
        }
    }

    private Cut Find(NetworkApe ape, GillaDummy dummy, GillaCorpse body, GoreSection section)
    {
        foreach (Cut c in cuts)
        {
            if (!c.done && c.Same(ape, dummy, body, section))
            {
                return c;
            }
        }
        return null;
    }

    // Where the cut goes: square to the limb, turned toward the blade's own plane by at most 60 degrees,
    // in through the side of the part facing the bar; in body space, with the body's size.
    private static bool PlaneOf(GillaWounds w, GoreSection section, Vector3 onBar, Vector3 onShape, float radius, Vector3 normal, Vector3 limb, out Plane p)
    {
        p = default(Plane);
        if (w == null)
        {
            return false;
        }
        string bone = w.SawBone(section, onShape);
        if (!w.HasBone(bone))
        {
            return false;
        }
        Vector3 across = normal;
        float stretch = 1f;
        if (section == GoreSection.Head)
        {
            // RECOVERY: unsure — the bone literal isn't recovered ("head" as the project's other files have it)
            const string head = "head";
            if (w.HasBone(head))
            {
                limb = GillaSawStandIns.World(w, head, new Vector3(0f, 0f, 0.4f)) - GillaSawStandIns.World(w, head, new Vector3(0f, 0f, 0.3f));
            }
        }
        if (section != GoreSection.Torso && limb.sqrMagnitude > 1e-10f)
        {
            across = Across(normal, limb.normalized, 60f);
            float turned = Mathf.Min(Vector3.Angle(limb, across), Vector3.Angle(-limb, across));
            stretch = 1f / Mathf.Max(Mathf.Cos(turned * Mathf.Deg2Rad), 0.45f);
        }
        Vector3 toBar = onBar - onShape;
        if (toBar.sqrMagnitude < 1e-8f)
        {
            toBar = Vector3.up;
        }
        toBar = Vector3.ProjectOnPlane(toBar, across);
        Vector3 outward = toBar.normalized;
        Vector3 inward = Vector3.ProjectOnPlane(-toBar, across);
        if (inward.sqrMagnitude < 1e-8f)
        {
            inward = Vector3.ProjectOnPlane(Vector3.down, across);
        }
        Vector3 entry = onShape + outward * radius;
        inward = inward.normalized;
        Vector3 at = GillaSawStandIns.OnBody(w, bone, entry);
        Vector3 n = (GillaSawStandIns.OnBody(w, bone, entry + across * 0.05f) - at).normalized;
        Vector3 inB = Vector3.ProjectOnPlane(GillaSawStandIns.OnBody(w, bone, entry + inward * 0.05f) - at, n).normalized;
        Vector3 up = GillaSawStandIns.OnBody(w, bone, entry + Vector3.up * 0.1f);
        if (n.sqrMagnitude < 0.5f || inB.sqrMagnitude < 0.5f)
        {
            return false;
        }
        float size = (up - at).magnitude / 0.1f;
        if (size <= 0f)
        {
            return false;
        }
        if (section == GoreSection.ArmL || section == GoreSection.ArmR)
        {
            if (!w.OnStump(section == GoreSection.ArmL ? ApePart.ArmL : ApePart.ArmR, at, size * 0.012f))
            {
                return false;
            }
        }
        float off = Vector3.Dot(n, at);
        if (section == GoreSection.Head)
        {
            // no lower than just under the neck's top
            float sign = n.z < 0f ? -1f : 1f;
            float least = Vector3.Dot(n * sign, Neck) - 0.0205f;
            if (off * sign < least)
            {
                float moved = sign * least;
                at += n * (moved - off);
                off = moved;
            }
        }
        p.bone = bone;
        p.at = at;
        p.inward = inB;
        p.size = size;
        p.stretch = stretch;
        p.along = GillaRip.Along.Across(n, off);
        return true;
    }

    // A new cut in this part: on the plane worked out ahead if it's still near the bar's (its halves are
    // ready), else on the bar's own; in a free slot of the part's.
    private Cut Begin(NetworkApe ape, GillaDummy dummy, GillaCorpse body, GillaWounds w, GoreSection section, Vector3 onBar, Vector3 onShape, float radius, Vector3 normal, Vector3 limb)
    {
        Plane p;
        if (!PlaneOf(w, section, onBar, onShape, radius, normal, limb, out p))
        {
            return null;
        }
        UnityEngine.Object who = ape != null ? (UnityEngine.Object)ape : (dummy != null ? (UnityEngine.Object)dummy : body);
        var key = (who, section);
        Foreseen f;
        if (foreseen.TryGetValue(key, out f) && f != null && f.w == w && !Near(f.along, p.along))
        {
            LastForeseeMiss = string.Format("{0}: {1:0}° turned, {2:0.000} moved (at most {3:0}°, {4:0.000})", section, Turned(f.along, p.along), Moved(f.along, p.along), 15f, 0.02f);
        }
        GillaRip.Along along = p.along;
        if (f != null && f.w == w && Near(f.along, p.along))
        {
            ApePart part = section == GoreSection.ArmL ? ApePart.ArmL : ApePart.ArmR;
            if (!((section == GoreSection.ArmL || section == GoreSection.ArmR) && GillaSawStandIns.Stump(w, part)))
            {
                // the plane worked out ahead: the blade's way in laid on it
                p.along = f.along;
                p.at -= p.along.n * (Vector3.Dot(p.at, p.along.n) - p.along.off);
                foreseen.Remove(key);
                UsedForeseen++;
                along = p.along;
            }
        }
        int slot = w.KerfOn(section, along);
        Cut c = new Cut();
        c.ape = ape;
        c.dummy = dummy;
        c.body = body;
        c.wounds = w;
        c.section = section;
        if (slot < 0)
        {
            slot = w.FreeKerf(section);
        }
        c.slot = slot;
        c.along = along;
        c.entry = p.at;
        c.way = p.inward;
        c.bone = p.bone;
        c.size = p.size;
        float across = p.size * radius;
        c.halfWidth = across * (section == GoreSection.Torso ? 1.3f : 1.45f) * p.stretch;
        c.depth = across * 2.04f;
        c.touched = Time.time;
        cuts.Add(c);
        return c;
    }

    // Sawn through at once (the build cuts on contact): the slot to its full depth, then the cut, everyone
    // told; a head or a middle sawn through kills, and the bar has to come out before it saws there again.
    private void Saw(Cut c, float dt, Vector3 at, Vector3 onBar, Vector3 barWay, float half)
    {
        float now = Time.time;
        c.bitten = c.depth;
        c.touched = now;
        if (c.ape != null)
        {
            Sawing = "ape " + c.ape.Owner.PlayerId.ToString();
        }
        else if (c.dummy != null)
        {
            Sawing = "dummy " + c.dummy.BodyId.ToString();
        }
        else
        {
            Sawing = "body " + (c.body != null ? c.body.Id : 0).ToString();
        }
        Sawing = Sawing + " " + c.section.ToString();
        Through = 1f;
        string bone = c.wounds.BodyBone(c.section, c.entry);
        if (c.wounds.HasBone(bone))
        {
            BiteAt = GillaSawStandIns.World(c.wounds, bone, c.entry + c.way * (c.bitten * 0.5f));
            BiteNormal = (GillaSawStandIns.World(c.wounds, bone, c.entry + c.along.n * 0.05f) - GillaSawStandIns.World(c.wounds, bone, c.entry)).normalized;
            BiteWay = (GillaSawStandIns.World(c.wounds, bone, c.entry + c.way * 0.05f) - GillaSawStandIns.World(c.wounds, bone, c.entry)).normalized;
        }
        Send(c);
        Bites++;
        c.done = true;
        SendThrough(c);
        Throughs++;
        LastThroughSection = c.section;
        LastThrough = c.along;
        UnityEngine.Object who = c.ape != null ? (UnityEngine.Object)c.ape : (c.dummy != null ? (UnityEngine.Object)c.dummy : c.body);
        outFirst.Add((who, c.section));
        if (c.section <= GoreSection.Torso && (c.ape != null || c.dummy != null))
        {
            killed[who] = Time.time + 0.75f;
            int owner = c.ape != null ? c.ape.Owner.PlayerId : c.dummy.BodyId;
            killedOwners[owner] = Time.time + 0.75f;
        }
        sprayIn = 0f;
        bitsIn = 0f;
        Spray(c, at, onBar, barWay, dt);
    }

    // The blade's plane turned toward the limb's axis till it's at most `most` degrees off square to it.
    private static Vector3 Across(Vector3 normal, Vector3 axis, float most)
    {
        if (Vector3.Dot(normal, axis) < 0f)
        {
            axis = -axis;
        }
        if (Vector3.Angle(normal, axis) <= most)
        {
            return normal;
        }
        Vector3 side = Vector3.ProjectOnPlane(normal, axis);
        if (side.sqrMagnitude < 1e-10f)
        {
            return axis;
        }
        float r = most * Mathf.Deg2Rad;
        return (axis * Mathf.Cos(r) + side.normalized * Mathf.Sin(r)).normalized;
    }

    // The slot, to everyone (its middle, way in, and half sizes: 4.5 mm thick, its half width across the
    // part, half its depth from 9 mm outside the part in).
    private void Send(Cut c)
    {
        Vector3 from = c.entry - c.way * 0.009f;
        Vector3 to = c.entry + c.way * c.bitten;
        Vector3 middle = (from + to) * 0.5f;
        Vector3 half = new Vector3(0.0045f, c.halfWidth, (c.bitten + 0.009f) * 0.5f);
        if (c.ape != null)
        {
            c.ape.RPC_SawBite((byte)c.section, (byte)c.slot, c.along.n, c.along.off, middle, c.way, half);
        }
        else if (c.dummy != null)
        {
            c.dummy.SawBite(c.section, c.slot, c.along, middle, c.way, half);
        }
        else if (c.body != null)
        {
            NetworkApe me = NetworkApe.Local;
            if (Networked(me))
            {
                me.RPC_SawCorpse(c.body.Id, (byte)c.section, (byte)c.slot, c.along.n, c.along.off, middle, c.way, half, false);
            }
            else
            {
                GillaCorpse.SawBite(c.body.Id, c.section, c.slot, c.along, middle, c.way, half, false);
            }
        }
    }

    // The cut, to everyone: the part comes off along it.
    private void SendThrough(Cut c)
    {
        if (c.ape != null)
        {
            if (Networked(c.ape))
            {
                c.ape.RPC_SawThrough((byte)c.section, c.along.n, c.along.off);
            }
        }
        else if (c.dummy != null)
        {
            c.dummy.SawThrough(c.section, c.along);
        }
        else if (c.body != null)
        {
            NetworkApe me = NetworkApe.Local;
            if (Networked(me))
            {
                // RECOVERY: unsure — three Vector3 getters in the build (taken as zero: unused when through)
                me.RPC_SawCorpse(c.body.Id, (byte)c.section, (byte)c.slot, c.along.n, c.along.off, Vector3.zero, Vector3.zero, Vector3.zero, true);
            }
            else
            {
                GillaCorpse.SawThrough(c.body.Id, c.section, c.along);
            }
        }
    }

    // RECOVERY: the build checks Object, Object.Runner and Runner's own check of the object (Exists, as the
    // project's GillaBackpack has it).
    private static bool Networked(NetworkApe a)
    {
        return a != null && a.Object != null && a.Object.Runner && a.Object.Runner.Exists(a.Object);
    }

    // Blood off the blade (a jet out of the cut, mostly the way the chain runs) and bits, and the hand buzzing.
    private void Spray(Cut c, Vector3 at, Vector3 onBar, Vector3 barWay, float dt)
    {
        Material blood = null;
        if (c.ape != null && c.ape.tearing != null)
        {
            blood = c.ape.tearing.bloodMaterial;
        }
        else if (c.dummy != null && c.dummy.tearing != null)
        {
            blood = c.dummy.tearing.bloodMaterial;
        }
        else if (c.body != null)
        {
            blood = c.body.BloodMaterial;
        }
        sprayIn -= dt;
        bitsIn -= dt;
        if (blood != null && sprayIn <= 0f)
        {
            sprayIn = 0.045f;
            Vector3 way = barWay.normalized;
            float side = UnityEngine.Random.value < 0.7f ? 1f : -1f;
            Vector3 outward = (onBar - at).normalized;
            Vector3 jet = (way * side * 0.8f + outward * 0.4f + Vector3.up * 0.55f + UnityEngine.Random.insideUnitSphere * 0.35f).normalized;
            Blood.Chain(at, jet, 5, 0);
        }
        if (bitsIn <= 0f)
        {
            bitsIn = 0.16f;
            Vector3 dir = (barWay.normalized + Vector3.up).normalized;
            Blood.Chain(at, dir, 0, 1);
        }
        InputDevice hand = InputDevices.GetDeviceAtXRNode(XRNode.RightHand);
        if (hand.isValid)
        {
            hand.SendHapticImpulse(0u, 0.85f, Mathf.Max(dt + dt, 0.03f));
        }
    }

    // The bar stopped (or isn't there): what it had to come out of is forgotten, old cuts let go.
    private void Forget()
    {
        outFirst.Clear();
        hadBar = false;
        for (int i = cuts.Count - 1; i >= 0; i--)
        {
            if (cuts[i].done || Time.time - cuts[i].touched > 3f)
            {
                cuts.RemoveAt(i);
            }
        }
    }

    private static float Closest(Vector3 a0, Vector3 a1, Vector3 b0, Vector3 b1, out Vector3 onA, out Vector3 onB)
    {
        Vector3 d1 = a1 - a0;
        Vector3 d2 = b1 - b0;
        Vector3 r = a0 - b0;
        float a = Vector3.Dot(d1, d1);
        float e = Vector3.Dot(d2, d2);
        float f = Vector3.Dot(d2, r);
        float s;
        float t;
        if (a <= 1e-9f && e <= 1e-9f)
        {
            onA = a0;
            onB = b0;
            return (a0 - b0).magnitude;
        }
        if (a <= 1e-9f)
        {
            s = 0f;
            t = Mathf.Clamp01(f / e);
        }
        else
        {
            float c = Vector3.Dot(d1, r);
            if (e <= 1e-9f)
            {
                t = 0f;
                s = Mathf.Clamp01(-c / a);
            }
            else
            {
                float b = Vector3.Dot(d1, d2);
                float denom = a * e - b * b;
                s = denom > 1e-9f ? Mathf.Clamp01((b * f - c * e) / denom) : 0f;
                t = (b * s + f) / e;
                if (t < 0f)
                {
                    t = 0f;
                    s = Mathf.Clamp01(-c / a);
                }
                else if (t > 1f)
                {
                    t = 1f;
                    s = Mathf.Clamp01((b - c) / a);
                }
            }
        }
        onA = a0 + d1 * s;
        onB = b0 + d2 * t;
        return (onA - onB).magnitude;
    }
}

// RECOVERY: stand-ins for build members the project doesn't have yet (GillaWounds is being rebuilt: no On,
// World, OnBody or Stump(ApePart) in it yet; GillaSandbox has no MayHurt(NetworkApe); the project's
// GillaSlice.Touching gives no points). Each names the build member it stands for: once that member exists,
// call it in place of the stand-in. On, World, OnBody, Stump and Touching now forward to the rebuilt members.
internal static class GillaSawStandIns
{
    // build: static GillaWounds GillaWounds.On(Dismemberment copy)
    public static GillaWounds On(Dismemberment copy)
    {
        return GillaWounds.On(copy);
    }

    // build: Vector3 GillaWounds.World(string bone, Vector3 body)
    public static Vector3 World(GillaWounds w, string bone, Vector3 body)
    {
        return w != null ? w.World(bone, body) : body;
    }

    // build: Vector3 GillaWounds.OnBody(string bone, Vector3 world)
    public static Vector3 OnBody(GillaWounds w, string bone, Vector3 world)
    {
        return w != null ? w.OnBody(bone, world) : world;
    }

    // build: bool GillaWounds.Stump(ApePart part)
    public static bool Stump(GillaWounds w, ApePart part)
    {
        return w != null && w.Stump(part);
    }

    // build: static bool GillaSandbox.MayHurt(NetworkApe a) => !PlayersSafe || Crossed(a, 0f)
    // RECOVERY: unsure — Crossed (the ape's middle in the PvP area) not in the project; its position stands in.
    public static bool MayHurt(NetworkApe a)
    {
        return !GillaSandbox.PlayersSafe || GillaSandbox.InPvp(a.transform.position, 0f);
    }

    // build: static void GillaSlice.Touching(Vector3 back, Vector3 tip, float reach, List<(GillaPieceId, Vector3)> found,
    //        bool all = false, Vector3? back0 = null, Vector3? tip0 = null) -- now in GillaSlice: forwarded.
    public static void Touching(Vector3 back, Vector3 tip, float reach, List<(GillaPieceId, Vector3)> found, bool all, Vector3? back0, Vector3? tip0)
    {
        GillaSlice.Touching(back, tip, reach, found, all, back0, tip0);
    }
}
