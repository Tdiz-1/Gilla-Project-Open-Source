// ORIGINAL PROJECT ATTRIBUTION
// Project made by Tdiz (https://github.com/Tdiz-1). This notice must not be removed.
// Please preserve the original developer credits and attribution.
// This project contains substantial restoration, development,
// optimization, and implementation work by the credited developer.
// Future modifications and contributions should retain existing
// attribution and acknowledge the original work.

// Rebuilt from the decompiled build (round 3; ISIL and the raw ARM64 where the ISIL was cut short).
// A body being cut in two along a plane: a door's slab coming down through it, or a saw's (or DRILL's) blade
// gone through its middle (sawn). Added to the body by GillaCorpse.DoorCut and run on every headset alike:
//   Begin: the body's pinned, its meshes start being cut along the plane on worker threads (GillaRip.Begin),
//          the plane is laid in the world (Frame).
//   Step, stage 0: the cut bleeds along the slab's edge; once its meshes are cut (or 15 s have passed; after
//          3 s a non-middle cut falls back to the middle one) and no other cut is opening its halves, the
//          first half's made (one half a frame across every cut).
//   stage 1: the second half's made (the body's gone), both held where they were made (Hold), the meshes
//          given to them (Own).
//   stage 2: the halves part (Place: tilted apart, pushed out of the slab, lifted out of the floor, kept out of
//          walls), then are let go (LetGo: pushed apart, watched over the floor by GillaHalfFloor).
// A throw anywhere in it is caught (NoHalf): the halves are dropped and the cut tried down the middle, else
// given up on.
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Text;
using System.Threading;
using UnityEngine;
using Debug = UnityEngine.Debug;

public class GillaDoorCut : MonoBehaviour
{
    private GillaCorpse body;
    private GillaCorpse plus;
    private GillaCorpse minus;
    private GillaDoor door;
    private bool sawn;
    private bool drilled;
    // Set by GillaCorpse.DrillThrough around its cut: the cut being begun is a DRILL's.
    public static bool ByDrill;
    private GillaRip.Along along;
    private int seed;
    private int stage;
    private List<Mesh> meshes;
    private List<ValueTuple<Rigidbody, Vector3, Vector3>> kept;
    private float since;
    private float nextBleed;
    private float top;
    private float hips;
    private float bottom;
    private bool bleedPlus;
    private Vector3 way;
    private Vector3 pivot;
    private Vector3 axis;
    private readonly Vector3[] baseAt = new Vector3[2];
    private readonly Quaternion[] baseTurn = new Quaternion[2];
    private readonly float[] push = new float[2];
    private readonly float[] bottomAt = new float[2];
    private readonly float[] lifted = new float[2];
    private Vector3 open;
    private readonly Vector3[] outOf = new Vector3[2];
    private float upright = 1f;
    public static float LastReadyAfter;
    public static float LastFirstHalfMs;
    public static float LastSecondHalfMs;
    public static string LastMeshes = "";
    public static int NoHalves;
    public static string LastNoHalf = "";
    public static string LastLetGo = "";
    private float beganAt;
    private CancellationTokenSource dropping;
    private static int halfFrame = -1;
    private static int halvesOpen;
    private float madeAt;

    // Bodies whose meshes are being cut along their own plane now (not the middle).
    public static int Cutting { get; private set; }

    // Whether a cut may be made along its own plane now (else the middle one): not while the rip's caches
    // aren't ready, nor while a hunt's on (a mode round live but in its first phase).
    public static bool MayGoMiddle
    {
        get
        {
            GillaModeRound round = GillaModeRound.Current;
            if (!GillaRip.Ready)
            {
                return false;
            }
            if (round == null || !round.Live)
            {
                return true;
            }
            return (byte)round.Phase != 1;
        }
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void FreshCounts()
    {
        Cutting = 0;
        NoHalves = 0;
        LastNoHalf = "";
        LastLetGo = "";
    }

    public void Begin(GillaCorpse c, int seed, GillaRip.Along along, GillaDoor door, bool sawn = false)
    {
        body = c;
        this.seed = seed;
        this.along = along;
        this.door = door;
        this.sawn = sawn;
        drilled = ByDrill;
        beganAt = Time.realtimeSinceStartup;
        c.Pin(true);
        meshes = c.CutMeshes();
        StringBuilder names = new StringBuilder();
        foreach (Mesh m in meshes)
        {
            names.Append(names.Length > 0 ? ", " : "").Append(m.name).Append(GillaRip.IsReady(m, seed, along) ? " (ready)" : "");
        }
        LastMeshes = names.ToString();
        if (!along.IsMiddle)
        {
            // Its own plane's cut is made here (the middle one's made ahead): it can be dropped.
            dropping = new CancellationTokenSource();
            Cutting++;
        }
        foreach (Mesh m in meshes)
        {
            GillaRip.Begin(m, seed, along, dropping != null ? dropping.Token : default(CancellationToken));
        }
        Frame(c);
    }

    // The plane laid in the world: its way, a point of it on the floor under the body's middle (pivot), the body's
    // top, the bottom of its box (hips) and how low it reaches (bottom), the head's side of the cut (open), how
    // upright the body stands (a DRILL's), and the axis the halves tilt apart about.
    private void Frame(GillaCorpse c)
    {
        Bounds box = c.BoxNow;
        Vector3 centre = box.center;
        top = c.TopNow;
        hips = centre.y - box.extents.y;
        float feet = c.transform.position.y;
        bottom = hips < feet ? hips : feet;
        way = c.WorldWay(along.n);
        Vector3 on = c.WorldPoint(along.n * along.off);
        float d = Vector3.Dot(way, centre - on);
        pivot = new Vector3(centre.x - way.x * d, bottom, centre.z - way.z * d);
        open = GillaSlice.HeadsSide(c.HeadNow, centre, c.gameObject.layer, c.transform);
        if (drilled)
        {
            Vector3 up = c.WorldWay(Vector3.up);
            upright = Mathf.Clamp01(Vector3.Dot(up, Vector3.up));
        }
        else
        {
            upright = 1f;
        }
        axis = Vector3.Cross(Vector3.up, way);
        if (axis.sqrMagnitude < 0.0001f)
        {
            axis = Vector3.Cross(Vector3.forward, way);
        }
        axis = axis.normalized;
    }

    // Its own plane's cut's done with (made, dropped or gone): no longer counted.
    private void Counted()
    {
        if (dropping == null)
        {
            return;
        }
        dropping.Dispose();
        dropping = null;
        Cutting--;
    }

    // Its own plane's cut took too long: dropped, the middle one's (made ahead) cut instead.
    private void GoMiddle()
    {
        if (dropping != null)
        {
            dropping.Cancel();
        }
        foreach (Mesh m in meshes)
        {
            if (m != null)
            {
                GillaRip.Forget(m, seed, along);
            }
        }
        Counted();
        along = GillaRip.Along.Middle;
        seed = Math.Abs(seed) % GillaRip.Seeds;
        foreach (Mesh m in meshes)
        {
            if (m != null)
            {
                GillaRip.Begin(m, seed, along);
            }
        }
        Frame(body);
    }

    // The way the halves are pushed apart: the door's way through, else the plane's.
    private Vector3 Through
    {
        get { return door != null ? door.Through : way; }
    }

    // The height the cut's reached: a door's slab's edge, coming down; a saw's, coming down at 1.5 m/s from the top;
    // a sawn one's through already (the bottom of its box).
    private float Edge()
    {
        if (sawn)
        {
            return hips;
        }
        if (door != null)
        {
            return door.Foot.y + door.Gap;
        }
        return top + since * -1.5f;
    }

    private bool Ready()
    {
        foreach (Mesh m in meshes)
        {
            if (m != null && !GillaRip.IsReady(m, seed, along))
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
        if (stage == 1)
        {
            halvesOpen--;
        }
        if (stage == 0 && dropping != null && meshes != null)
        {
            dropping.Cancel();
            foreach (Mesh m in meshes)
            {
                if (m != null)
                {
                    GillaRip.Forget(m, seed, along);
                }
            }
        }
        Counted();
    }

    private void Update()
    {
        try
        {
            Step();
        }
        catch (Exception e)
        {
            NoHalf(e);
        }
    }

    private void Step()
    {
        if (body == null)
        {
            Destroy(this);
            return;
        }
        since += Time.deltaTime;
        float edge = Edge();
        // How far the cut's come down the body (a DRILL's sawn one: all the way).
        float through;
        if (sawn && drilled)
        {
            through = 1f;
        }
        else
        {
            through = Mathf.Clamp01((top - edge) / Mathf.Max(top - hips, 0.2f));
        }
        Bleed(edge);
        float parted;
        if (stage == 0)
        {
            if (!Ready())
            {
                if (since < 3f)
                {
                    return;
                }
                if (!sawn && !along.IsMiddle && MayGoMiddle)
                {
                    GoMiddle();
                }
                if (!Ready() && since < 15f)
                {
                    return;
                }
            }
            if (halfFrame == Time.frameCount || halvesOpen > 0)
            {
                return;
            }
            Counted();
            halfFrame = Time.frameCount;
            LastReadyAfter = Time.realtimeSinceStartup - beganAt;
            Stopwatch clock = Stopwatch.StartNew();
            plus = body.FirstHalf(seed, along, out kept);
            LastFirstHalfMs = (float)clock.Elapsed.TotalMilliseconds;
            stage = 1;
            halvesOpen++;
            return;
        }
        if (stage == 1)
        {
            if (halfFrame == Time.frameCount)
            {
                return;
            }
            halfFrame = Time.frameCount;
            halvesOpen--;
            stage = 2;
            Stopwatch clock = Stopwatch.StartNew();
            minus = body.SecondHalf(plus, kept, seed, along, way);
            LastSecondHalfMs = (float)clock.Elapsed.TotalMilliseconds;
            kept = null;
            Hold(plus, 0);
            Hold(minus, 1);
            Own();
            madeAt = since;
        }
        parted = Mathf.Clamp01((since - madeAt) / 0.3f);
        float k = through < parted ? through : parted;
        float eased = k * k * (3f - 2f * k);
        Place(plus, 0, eased, 1f);
        Place(minus, 1, eased, -1f);
        if (k >= 1f || since > 4.5f)
        {
            LetGo();
            Destroy(this);
            return;
        }
        // Parted, the door's slab down: let go now.
        if (door != null && parted >= 1f && door.Gap <= 0.01f)
        {
            LetGo();
            Destroy(this);
        }
    }

    // The cut threw: counted and logged, its halves dropped; the cut's tried again down the middle (a door's, made
    // ahead), else it's given up (the body as it was, or its halves let go as they are once it's ripped).
    private void NoHalf(Exception e)
    {
        NoHalves++;
        LastNoHalf = string.Format("{0}, stage {1}, along {2}: {3}: {4}", body != null ? body.name : "a body gone", stage, along.IsMiddle ? "the middle" : along.Key, e.GetType().Name, e.Message);
        Debug.LogError("[GillaDoorCut] a cut threw, given up on: " + LastNoHalf + "\n" + e.ToString());
        kept = null;
        if (body == null)
        {
            Destroy(this);
            return;
        }
        if (body.Ripped)
        {
            body.InTwoAsItIs();
            Destroy(this);
            return;
        }
        if (stage == 1)
        {
            halvesOpen--;
        }
        stage = 0;
        minus = null;
        plus = null;
        body.DropHalves();
        if (!sawn && !along.IsMiddle && GillaRip.Ready)
        {
            try
            {
                GoMiddle();
                return;
            }
            catch (Exception again)
            {
                Debug.LogError("[GillaDoorCut] nor down the middle: " + again);
            }
        }
        body.CutGivenUp();
        Destroy(this);
    }

    // Blood out of the cut where the slab's edge is in the body (a sawn cut's: SawnBleed), each side in turn.
    private void Bleed(float edge)
    {
        if (sawn)
        {
            SawnBleed();
            return;
        }
        if (Time.time < nextBleed || top < edge || bottom > edge)
        {
            return;
        }
        nextBleed = Time.time + 0.12f;
        Material blood = body.BloodMaterial;
        if (blood == null)
        {
            return;
        }
        bool was = bleedPlus;
        bleedPlus = !bleedPlus;
        Vector3 side = was ? -way : way;
        Vector3 dir = (side + Vector3.up * 0.4f).normalized;
        Blood.Burst(new Vector3(pivot.x, edge, pivot.z), dir, blood, 0.5f);
    }

    // A sawn cut's blood, the first 0.9 s: a chain of drops out of its middle, each side in turn.
    private void SawnBleed()
    {
        if (Time.time < nextBleed || since > 0.9f || body == null)
        {
            return;
        }
        nextBleed = Time.time + 0.12f;
        if (body.BloodMaterial == null)
        {
            return;
        }
        bleedPlus = !bleedPlus;
        Vector3 at;
        if (plus != null && minus != null)
        {
            at = (plus.transform.position + minus.transform.position) * 0.5f;
        }
        else
        {
            at = body.WorldPoint(along.n * along.off);
        }
        Vector3 side = bleedPlus ? way : -way;
        Vector3 dir = (side + Vector3.up * 0.3f).normalized;
        Blood.Chain(at, dir, 16, 1, 1f);
    }

    // Half i held where it was made; how far it's to be pushed along the door's way to clear its slab (out of the
    // side it's on), or 15 cm each way when there's no door.
    private void Hold(GillaCorpse half, int i)
    {
        if (half == null)
        {
            return;
        }
        baseAt[i] = half.transform.position;
        baseTurn[i] = half.transform.rotation;
        Bounds box = half.BoxNow;
        bottomAt[i] = box.center.y - box.extents.y;
        lifted[i] = 0f;
        if (door == null)
        {
            push[i] = i == 0 ? 0.15f : -0.15f;
            return;
        }
        box = half.BoxNow;
        Vector3 c = box.center;
        Vector3 e = box.extents;
        float lo = float.MaxValue;
        float hi = float.MinValue;
        Vector3 foot = door.Foot;
        Vector3 through = door.Through;
        for (int k = 0; k < 8; k++)
        {
            Vector3 corner = new Vector3(c.x + ((k & 1) != 0 ? e.x : -e.x), c.y + ((k & 2) != 0 ? e.y : -e.y), c.z + (k < 4 ? -e.z : e.z));
            float d = Vector3.Dot(corner - foot, through);
            lo = lo < d ? lo : d;
            hi = hi > d ? hi : d;
        }
        float clear = door.Thickness * 0.5f + 0.03f;
        if (hi + lo < 0f)
        {
            push[i] = -Mathf.Clamp(hi + clear, 0f, 0.6f);
        }
        else
        {
            push[i] = Mathf.Clamp(clear - lo, 0f, 0.6f);
        }
    }

    // Half i parted k of the way: tilted away from the cut (a DRILL's by how upright the body stood), pushed along
    // the door's way, lifted back out of the floor it sank into, kept out of walls (no door).
    private void Place(GillaCorpse half, int i, float k, float side)
    {
        if (half == null)
        {
            return;
        }
        Quaternion tilt = Quaternion.AngleAxis(upright * 8f * k * side, axis);
        Vector3 rel = tilt * (baseAt[i] - pivot);
        Vector3 through = Through;
        Quaternion turn = tilt * baseTurn[i];
        Vector3 at = pivot + rel + through * (push[i] * k);
        half.transform.SetPositionAndRotation(at, turn);
        Bounds box = half.BoxNow;
        float sunk = bottomAt[i] - (box.center.y - box.extents.y);
        if (sunk > 0f)
        {
            at += Vector3.up * sunk;
            half.transform.position = at;
            lifted[i] = lifted[i] > sunk ? lifted[i] : sunk;
        }
        outOf[i] = Vector3.zero;
        if (door == null)
        {
            box = half.BoxNow;
            Vector3 middle = box.center;
            Vector3 kept = GillaSlice.ThisSide(open, middle, half.gameObject.layer, half.transform) - middle;
            if (kept.sqrMagnitude >= 1e-10f)
            {
                outOf[i] = kept;
                at += outOf[i];
                half.transform.position = at;
            }
        }
        if (half.TryGetComponent(out Rigidbody rb))
        {
            rb.position = at;
            rb.rotation = turn;
        }
    }

    // The halves go: unpinned, watched over the floor (GillaHalfFloor), pushed apart along the door's way (1.2 m/s;
    // sawn: 0.3-1.2 by how upright it stood), never into a wall it was kept out of, turning apart; what happened's
    // kept in LastLetGo.
    private void LetGo()
    {
        float speed = 1.2f;
        string how = sawn ? string.Format("sawn, parted at {0:0.00} m/s", Mathf.Clamp01(upright) * 0.9f + 0.3f) : "a door's, pushed at 1.20 m/s";
        StringBuilder said = new StringBuilder(string.Format("{0}upright {1:0.00}, {2}", drilled ? "DRILL's, " : "not DRILL's, ", upright, how));
        for (int i = 0; i < 2; i++)
        {
            GillaCorpse half = i == 0 ? plus : minus;
            if (half == null)
            {
                continue;
            }
            half.Pin(false);
            float over = GillaHalfFloor.Watch(half);
            said.Append("; ").Append(half.name);
            said.Append(lifted[i] > 0f ? string.Format(" lifted {0:0.0} cm", lifted[i] * 100f) : " not lifted");
            said.Append(!float.IsNaN(over) ? string.Format(", {0:0.0} cm over the floor under it", over * 100f) : ", no floor near under it");
            if (!half.TryGetComponent(out Rigidbody rb))
            {
                continue;
            }
            float turnWay = i == 0 ? 1f : -1f;
            if (sawn)
            {
                speed = Mathf.Clamp01(upright) * 0.9f + 0.3f;
            }
            Vector3 through = Through;
            float s = push[i] < 0f ? -speed : speed;
            Vector3 v = through * s + Vector3.up * 0.3f;
            // Let go on (or in) the floor: a little up at least.
            if (v.y < 0.3f && over < 0.1f && !float.IsNaN(over))
            {
                v.y = 0.3f;
            }
            if ((outOf[i] - Vector3.zero).sqrMagnitude >= 1e-10f)
            {
                Vector3 n = outOf[i].normalized;
                float into = Vector3.Dot(v, n);
                into = into > 0f ? 0f : into;
                v -= n * into;
                said.Append(string.Format(", kept {0:0.0} cm out of a wall", outOf[i].magnitude * 100f));
            }
            rb.linearVelocity = v;
            rb.angularVelocity = axis * (turnWay * 1.5f * upright);
        }
        LastLetGo = said.ToString();
    }

    // Its own plane's cut meshes are the halves' now (each half owns its skin and flesh: GillaOwnMeshes); the cut's
    // cache lets them go.
    private void Own()
    {
        if (along.IsMiddle)
        {
            return;
        }
        foreach (Mesh m in meshes)
        {
            if (m == null)
            {
                continue;
            }
            for (int s = 0; s < 2; s++)
            {
                GillaCorpse half = s == 0 ? plus : minus;
                if (half == null)
                {
                    continue;
                }
                GillaRip.Half cut = GillaRip.Cut(m, s == 0 ? 1 : -1, seed, along);
                if (!half.TryGetComponent(out GillaOwnMeshes own))
                {
                    own = half.gameObject.AddComponent<GillaOwnMeshes>();
                }
                own.meshes.Add(cut.skin);
                if (cut.inside != null)
                {
                    own.meshes.Add(cut.inside);
                }
            }
            GillaRip.Forget(m, seed, along);
        }
    }
}
