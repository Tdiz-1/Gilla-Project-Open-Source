// ORIGINAL PROJECT ATTRIBUTION
// Project made by Tdiz (https://github.com/Tdiz-1). This notice must not be removed.
// Please preserve the original developer credits and attribution.
// This project contains substantial restoration, development,
// optimization, and implementation work by the credited developer.
// Future modifications and contributions should retain existing
// attribution and acknowledge the original work.

// Rebuilt from the decompiled build (IL2CPP ISIL + ARM64), not the original source.
using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.XR;
using GorillaLocomotion;

public partial class GillaHands : MonoBehaviour
{
    [Tooltip("How close (m) a hand must come to a thing's surface to take it.")]
    public float reach = 0.1f;
    [Tooltip("A throw leaves at your hand's speed times this.")]
    public float throwBoost = 1.25f;
    [Tooltip("Played as you take something, and as you let it go (one at random).")]
    public AudioClip[] pickUps;
    [Tooltip("Played as you take something, and as you let it go (one at random).")]
    public AudioClip[] putDowns;
    private static GillaHands you;
    private const int Mouse = 2;
    private const int Trail = 5;
    private const float SettleRate = 28f;
    private const float GripTake = 0.7f;
    private const float GripLetGo = 0.4f;
    private readonly GillaItem[] holding = new GillaItem[3];
    private readonly Vector3[] heldAt = new Vector3[3];
    private readonly Vector3[] settling = new Vector3[3];
    private readonly Quaternion[] heldTurn = new Quaternion[3];
    private readonly HeldShape[] shapes = new HeldShape[2];
    private readonly bool[] knocking = new bool[2];
    private readonly bool[] was = new bool[2];
    private readonly bool[] testHeld = new bool[2];
    // A hand closed on snow (it made a snowball) / on a mug of cocoa: its fingers open when that's gone.
    private readonly bool[] snowFingers = new bool[2];
    private readonly bool[] cocoaFingers = new bool[2];
    private readonly Vector3[,] trailAt = new Vector3[3, 5];
    private readonly Quaternion[,] trailTurn = new Quaternion[3, 5];
    private readonly float[] trailTime = new float[5];
    private int head;
    private int frames;
    private Player gt;
    private Collider[] rig = new Collider[0];
    private HandPoser[] posers = new HandPoser[0];
    private const int MostBalls = 24;
    private const float LeastBall = 0.008f;
    private const float MostBall = 0.03f;
    // The balls round a sandbox prop's box corners and edges (Crate) and its drum (Drum).
    private const float EdgeBall = 0.012f;

    private void Awake()
    {
        you = this;
        gt = GetComponent<Player>();
        rig = GetComponentsInChildren<Collider>(true);
    }

    private void Start()
    {
        posers = UnityEngine.Object.FindObjectsByType<HandPoser>(FindObjectsSortMode.None).Where(p => !p.remote).ToArray();
    }

    private void OnDestroy()
    {
        if (you == this)
        {
            you = null;
        }
    }

    public static void IgnoreYou(Collider[] colliders)
    {
        if (you == null) return;
        for (int i = 0; i < colliders.Length; i++)
        {
            Collider[] mine = you.rig;
            Collider a = colliders[i];
            for (int j = 0; j < mine.Length; j++)
            {
                Collider b = mine[j];
                if (a != null && b != null)
                {
                    Physics.IgnoreCollision(a, b);
                }
            }
        }
    }

    public static void Drop(GillaItem item)
    {
        if (you == null) return;
        for (int i = 0; i < 3; i++)
        {
            if (you.holding[i] == item)
            {
                you.LetGo(i, false);
            }
        }
    }

    public static GillaItem Holding(int hand)
    {
        GillaItem result = null;
        if (you != null)
        {
            result = you.holding[hand];
        }
        return result;
    }

    public static Vector3 HandPoint(int hand)
    {
        if (you != null)
        {
            return you.Point(hand);
        }
        return Vector3.one * 1000000f;
    }

    public static bool Reaches(int hand)
    {
        if (you == null) return false;
        if (you.holding[hand] != null) return false;
        return you.Nearest(you.Point(hand)) != null;
    }

    public static void TakeForTest(int hand, GillaItem item)
    {
        if (you == null) return;
        you.testHeld[hand] = true;
        you.was[hand] = true;
        you.Take(hand, item);
    }

    public static void ThrowForTest(int hand, Vector3 velocity)
    {
        if (you == null) return;
        you.testHeld[hand] = false;
        GillaItem item = you.holding[hand];
        if (item == null) return;
        you.LetGo(hand, false);
        item.Release(velocity, Vector3.zero);
    }

    public static void GripForTest(int hand, bool closed)
    {
        if (you != null)
        {
            you.testHeld[hand] = closed;
        }
    }

    // Puts a thing in a hand that something else moves (it follows item.Follow; GillaPickaxe's monster pick):
    // no hold shape, no knocking, and the grip doesn't let it go. False when there's no you or no such hand.
    public static bool Bind(int hand, GillaItem item)
    {
        if (you == null || item == null || hand > 1)
        {
            return false;
        }
        GillaHands h = you;
        if (h.holding[hand] != null && h.holding[hand] != item)
        {
            h.LetGo(hand, false);
        }
        for (int i = 0; i < 3; i++)
        {
            if (i != hand && h.holding[i] == item)
            {
                h.holding[i] = null;
            }
        }
        h.holding[hand] = item;
        item.Bound = true;
        item.Take(hand);
        h.heldAt[hand] = Vector3.zero;
        h.heldTurn[hand] = Quaternion.identity;
        h.settling[hand] = Vector3.zero;
        h.shapes[hand] = null;
        if (h.gt != null)
        {
            if (hand == 0)
            {
                h.gt.leftHeld = null;
            }
            else
            {
                h.gt.rightHeld = null;
            }
        }
        h.knocking[hand] = true;
        return true;
    }

    // Takes a bound thing out of the hands (it isn't let go: what bound it puts it back).
    public static void Unbind(GillaItem item)
    {
        if (you == null || item == null)
        {
            return;
        }
        GillaHands h = you;
        for (int i = 0; i < 3; i++)
        {
            if (h.holding[i] != item)
            {
                continue;
            }
            h.holding[i] = null;
            if (i == 2)
            {
                continue;
            }
            h.shapes[i] = null;
            if (h.gt != null)
            {
                if (i == 0)
                {
                    h.gt.leftHeld = null;
                }
                else
                {
                    h.gt.rightHeld = null;
                }
            }
        }
        item.Bound = false;
    }

    private void LateUpdate()
    {
        bool act;
        bool free;
        if (KillCam.Local != null && KillCam.Local.Busy)
        {
            act = false;
            free = false;
        }
        else
        {
            act = true;
            free = !MonsterPlayer.IsMonster;
        }
        Record();
        for (int h = 0; h < 2; h++)
        {
            bool toy = GillaToys.HeldIn(h);
            bool snowball = GillaSnowballs.HeldIn(h);
            bool mug = GillaCocoa.HeldIn(h);
            if (snowFingers[h] && !snowball)
            {
                snowFingers[h] = false;
                Fingers(h, 0f, null);
            }
            if (cocoaFingers[h] && !mug)
            {
                cocoaFingers[h] = false;
                Fingers(h, 0f, null);
            }
            XRNode node = h != 0 ? XRNode.RightHand : XRNode.LeftHand;
            bool down = (Grip(node, snowball || toy || mug || holding[h] != null) || testHeld[h]) && !GillaOneArm.Resting(h);
            if (holding[h] != null && holding[h].Bound)
            {
                // something else moves it (Bind): the grip neither takes nor lets go
                was[h] = down;
                continue;
            }
            bool allowed = act && Allowed(holding[h]);
            bool empty = !toy && holding[h] == null && !snowball && !mug;
            bool armFree = !(h == 1 && GillaBanHammer.NodeChain) && !MonsterPlayer.Carrying(h);
            if (down && !was[h] && empty && act && armFree)
            {
                Reach(h, free);
            }
            else if (down && was[h] && empty && free && armFree && GillaSnowballs.TryMake(h, Point(h)))
            {
                // a fist kept closed on snow packs a snowball (Christmas)
                Fingers(h, 1f, null);
                snowFingers[h] = true;
            }
            else if ((!allowed || !down) && holding[h] != null)
            {
                LetGo(h, allowed);
            }
            else
            {
                bool keep = down && free;
                if (toy && !keep)
                {
                    Vector3 velocity;
                    Vector3 spin;
                    Throw(h, out velocity, out spin);
                    GillaToys.Release(h, free ? velocity : Vector3.zero);
                    Fingers(h, 0f, null);
                }
                else if (snowball && !keep)
                {
                    Vector3 velocity;
                    Vector3 spin;
                    Throw(h, out velocity, out spin);
                    GillaSnowballs.Release(h, free ? velocity : Vector3.zero);
                    snowFingers[h] = false;
                    Fingers(h, 0f, null);
                }
                else if (mug && !keep)
                {
                    GillaCocoa.Release(h);
                    cocoaFingers[h] = false;
                    Fingers(h, 0f, null);
                }
            }
            was[h] = down;
        }
        MouseHands(act);
        for (int i = 0; i < 3; i++)
        {
            GillaItem item = holding[i];
            if (item == null)
            {
                if ((object)item != null)
                {
                    holding[i] = null;
                    Fingers(i, 0f, null);
                }
                continue;
            }
            if (item.Gone || item.Swallowed)
            {
                holding[i] = null;
                Fingers(i, 0f, null);
                continue;
            }
            if (item.HeldByOther)
            {
                LetGo(i, false);
                continue;
            }
            if (item.Bound && item.Follow != null)
            {
                item.transform.SetPositionAndRotation(item.Follow.position, item.Follow.rotation);
                InHand(i, item);
                continue;
            }
            Quaternion turn = Turn(i);
            settling[i] = settling[i] * Mathf.Exp(Time.deltaTime * -SettleRate);
            if (i != 2)
            {
                // a gun sits by its own grip, whichever way it's turned in the hand
                GlockGrip(item, i, ref heldAt[i], ref heldTurn[i]);
            }
            Vector3 position = Point(i) + turn * heldAt[i] + settling[i];
            item.transform.SetPositionAndRotation(position, turn * heldTurn[i]);
            InHand(i, item);
        }
        Touches();
    }

    // A hand just closed on nothing: something of yours to reach for, the nearest thing, something made
    // there for it, then a toy, snow or a mug of cocoa.
    private void Reach(int h, bool free)
    {
        GillaItem it = null;
        if (Reaching != null)
        {
            it = Reaching(h, Point(h));
        }
        if (it != null && !Allowed(it))
        {
            it = null;
        }
        if (it == null)
        {
            it = Nearest(Point(h));
        }
        if (free && it == null && Dispensing != null)
        {
            it = Dispensing(h, Point(h));
        }
        if (free && it == null && GillaToys.TryTake(h, Point(h)))
        {
            Fingers(h, 1f, null);
        }
        else if (free && it == null && GillaSnowballs.TryMake(h, Point(h)))
        {
            Fingers(h, 1f, null);
            snowFingers[h] = true;
        }
        else if (free && it == null && GillaCocoa.TryTake(h, Point(h)))
        {
            Fingers(h, 1f, null);
            cocoaFingers[h] = true;
        }
        else if (it != null)
        {
            Take(h, it);
        }
    }

    private void Touches()
    {
        if (gt == null) return;
        for (int h = 0; h < 2; h++)
        {
            GillaItem item = holding[h];
            bool ok = item != null && !item.Passes && !item.Stuck && !item.Bound && !item.Gone && !item.Swallowed;
            if (h == 0)
            {
                gt.leftHeld = ok ? shapes[0] : null;
            }
            else
            {
                gt.rightHeld = ok ? shapes[1] : null;
            }
            GillaSandboxProp prop;
            if (ok && shapes[h] != null && item.TryGetComponent<GillaSandboxProp>(out prop))
            {
                // a sandbox prop only stops your hand while you're chased (it doesn't climb you away)
                shapes[h].stopsOnly = GillaSandbox.Chased;
            }
            Vector3 at;
            Vector3 faces;
            Collider hit;
            bool touching = gt.HeldTouching(h == 1, out at, out faces, out hit) || gt.HeldInto(h == 1, out at, out faces, out hit);
            bool t = ok && touching;
            if (t && !knocking[h])
            {
                Vector3 velocity;
                Vector3 spin;
                Throw(h, out velocity, out spin);
                item.HeldKnock(at, faces, velocity.magnitude / throwBoost, hit);
            }
            knocking[h] = t;
        }
    }

    private static HeldShape ShapeOf(GillaItem item, Quaternion toHand, Vector3 at, Vector3 from)
    {
        List<Vector3> balls = new List<Vector3>();
        List<float> sizes = new List<float>();
        void Ball(Vector3 world, float r)
        {
            balls.Add(at + toHand * (world - from));
            sizes.Add(r);
        }

        GillaSandboxProp prop;
        bool isProp = item.TryGetComponent<GillaSandboxProp>(out prop);
        Collider[] cols = item.Colliders;
        for (int c = 0; c < cols.Length; c++)
        {
            Collider col = cols[c];
            if (col == null) continue;
            Transform t = col.transform;
            Vector3 scale = Abs(t.lossyScale);
            if (col is CapsuleCollider capsule)
            {
                int dir = capsule.direction;
                float axisScale = Mathf.Max(scale[dir], 0.0001f);
                float radius = capsule.radius * Mathf.Max(scale[(dir + 1) % 3], scale[(dir + 2) % 3]);
                float half = Mathf.Max(axisScale * (capsule.height * 0.5f) - radius, 0f);
                Vector3 axis = Vector3.zero;
                axis[dir] = 1f / axisScale;
                int n = Mathf.Clamp((int)Math.Ceiling((half + half) / (radius * 1.5f)) + 1, 1, 12);
                for (int i = 0; i < n; i++)
                {
                    Vector3 local = capsule.center + axis * (half * Spread(i, n));
                    Ball(t.TransformPoint(local), radius);
                }
            }
            else if (col is SphereCollider sphere)
            {
                Vector3 world = t.TransformPoint(sphere.center);
                float r = sphere.radius;
                Ball(world, Mathf.Max(scale.x, Mathf.Max(scale.y, scale.z)) * r);
            }
            else if (isProp && col is BoxCollider propBox)
            {
                // a sandbox prop's box: its middle, then balls along its edges and on its corners
                Crate(t, propBox.center, Vector3.Scale(scale, propBox.size * 0.5f), scale, Ball);
            }
            else if (isProp && col is MeshCollider propMesh && propMesh.sharedMesh != null && propMesh.sharedMesh.isReadable)
            {
                // a sandbox prop's mesh: its middle and two rings of balls round it (a barrel)
                Drum(t, propMesh.sharedMesh, scale, Ball);
            }
            else if (col is BoxCollider box)
            {
                Box(t, box.center, Vector3.Scale(scale, box.size * 0.5f), scale, Ball);
            }
            else if (col is MeshCollider meshCol && meshCol.sharedMesh != null)
            {
                Mesh mesh = meshCol.sharedMesh;
                if (!mesh.isReadable)
                {
                    Box(t, mesh.bounds.center, Vector3.Scale(scale, mesh.bounds.extents), scale, Ball);
                }
                else
                {
                    Vector3 ext = mesh.bounds.extents;
                    float r = Mathf.Min(scale.x * ext.x, Mathf.Min(scale.y * ext.y, scale.z * ext.z));
                    r = Mathf.Clamp(r, LeastBall, 0.015f);
                    Vector3 centre = t.TransformPoint(mesh.bounds.center);
                    List<Vector3> far = Furthest(mesh.vertices, mesh.bounds.center, 10);
                    foreach (Vector3 p in far)
                    {
                        Vector3 w = t.TransformPoint(p);
                        Vector3 d = centre - w;
                        float dist = d.magnitude;
                        Vector3 pos = centre;
                        if (r < dist)
                        {
                            pos = w + (dist > 1e-05f ? d / dist : Vector3.zero) * r;
                        }
                        Ball(pos, r);
                    }
                }
            }
        }
        if (balls.Count > MostBalls)
        {
            List<Vector3> b2 = new List<Vector3>();
            List<float> s2 = new List<float>();
            for (int i = 0; i < MostBalls; i++)
            {
                int idx = balls.Count * i / MostBalls;
                b2.Add(balls[idx]);
                s2.Add(sizes[idx]);
            }
            balls = b2;
            sizes = s2;
        }
        return new HeldShape(balls.ToArray(), sizes.ToArray());
    }

    private static void Box(Transform t, Vector3 middle, Vector3 e, Vector3 s, Action<Vector3, float> ball)
    {
        float r = Mathf.Clamp(Mathf.Min(e.x, Mathf.Min(e.y, e.z)), LeastBall, MostBall);
        Vector3 h = Vector3.Max(e - r * Vector3.one, Vector3.zero);
        int nx = Count(h.x, r);
        int ny = Count(h.y, r);
        int nz = Count(h.z, r);
        for (int i = 0; i < nx; i++)
        {
            float fx = Spread(i, nx);
            for (int j = 0; j < ny; j++)
            {
                float fy = Spread(j, ny);
                for (int k = 0; k < nz; k++)
                {
                    // only the box's skin: an inside ball touches nothing the skin doesn't
                    if (j == 0 || i == 0 || i >= nx - 1 || j >= ny - 1 || k == 0 || k >= nz - 1)
                    {
                        Vector3 local = middle + Unscaled(new Vector3(h.x * fx, h.y * fy, h.z * Spread(k, nz)), s);
                        ball(t.TransformPoint(local), r);
                    }
                }
            }
        }
    }

    // A sandbox prop's box: Core, then a ball on every edge's middle and corner (EdgeBall big).
    private static void Crate(Transform t, Vector3 middle, Vector3 e, Vector3 s, Action<Vector3, float> ball)
    {
        Core(t, middle, e, s, ball);
        Vector3 h = Vector3.Max(e - Vector3.one * EdgeBall, Vector3.zero);
        for (int x = -1; x < 2; x++)
        {
            for (int y = -1; y < 2; y++)
            {
                for (int z = -1; z < 2; z++)
                {
                    if (Math.Abs(x) + Math.Abs(y) + Math.Abs(z) < 2)
                    {
                        continue;
                    }
                    Vector3 local = middle + Unscaled(new Vector3(h.x * x, h.y * y, h.z * z), s);
                    ball(t.TransformPoint(local), EdgeBall);
                }
            }
        }
    }

    // A sandbox prop's mesh (a barrel): Core of its bounds, then two rings of ten balls, top and bottom.
    private static void Drum(Transform t, Mesh mesh, Vector3 s, Action<Vector3, float> ball)
    {
        Vector3 middle = mesh.bounds.center;
        Vector3 e = Vector3.Scale(s, mesh.bounds.extents);
        Core(t, middle, e, s, ball);
        float ring = Mathf.Min(e.x, e.z) - EdgeBall;
        float up = e.y - EdgeBall;
        for (int i = 0; i < 10; i++)
        {
            float a = i * Mathf.PI * 2f / 10f;
            float sin = Mathf.Sin(a);
            float cos = Mathf.Cos(a);
            for (int y = -1; y < 2; y += 2)
            {
                Vector3 local = middle + Unscaled(new Vector3(ring * cos, up * y, ring * sin), s);
                ball(t.TransformPoint(local), EdgeBall);
            }
        }
    }

    // The middle of a box: one ball as big as its thinnest half, or three along its longest axis when it's
    // longer than that.
    private static void Core(Transform t, Vector3 middle, Vector3 e, Vector3 s, Action<Vector3, float> ball)
    {
        int axis;
        float longest;
        float r;
        if (e.x >= e.y && e.x >= e.z)
        {
            axis = 0;
            longest = e.x;
            r = Mathf.Min(e.y, e.z);
        }
        else
        {
            axis = e.y < e.z ? 2 : 1;
            longest = e.y < e.z ? e.z : e.y;
            r = Mathf.Min(e.x, Mathf.Min(e.y, e.z));
        }
        float len = longest - r;
        bool along = len > r * 0.1f;
        int n = along ? 3 : 1;
        for (int i = 0; i < n; i++)
        {
            float f = along ? (float)i / (n - 1f) * 2f - 1f : 0f;
            Vector3 off = Vector3.zero;
            off[axis] = len * f;
            ball(t.TransformPoint(middle + Unscaled(off, s)), r);
        }
    }

    // From the collider's scaled space back to its own (the scale never under 0.0001).
    private static Vector3 Unscaled(Vector3 v, Vector3 s)
    {
        return new Vector3(v.x / Mathf.Max(s.x, 0.0001f), v.y / Mathf.Max(s.y, 0.0001f), v.z / Mathf.Max(s.z, 0.0001f));
    }

    private static int Count(float half, float r)
    {
        if (r * 0.75f < half)
        {
            return Mathf.Clamp((int)Math.Ceiling((half + half) / (r * 1.8f)) + 1, 2, 4);
        }
        return 1;
    }

    private static float Spread(int i, int n)
    {
        float f = 0f;
        if (n != 1)
        {
            f = (float)i / ((float)n - 1f);
            f = f + f - 1f;
        }
        return f;
    }

    private static Vector3 Abs(Vector3 v)
    {
        return new Vector3(Mathf.Abs(v.x), Mathf.Abs(v.y), Mathf.Abs(v.z));
    }

    // Up to many of the points, each the furthest from those picked so far (the first: from middle).
    private static List<Vector3> Furthest(Vector3[] points, Vector3 middle, int many)
    {
        List<Vector3> result = new List<Vector3>();
        if (points.Length == 0) return result;
        float[] dist = new float[points.Length];
        int best = 0;
        for (int i = 0; i < points.Length; i++)
        {
            float d = (points[i] - middle).sqrMagnitude;
            dist[i] = d;
            if (d > dist[best]) best = i;
        }
        for (int k = 0; k < many && k < points.Length; k++)
        {
            Vector3 picked = points[best];
            result.Add(picked);
            best = -1;
            for (int i = 0; i < points.Length; i++)
            {
                float d = (points[i] - picked).sqrMagnitude;
                if (k != 0)
                {
                    d = Mathf.Min(dist[i], d);
                }
                dist[i] = d;
                if (best < 0 || dist[best] < d)
                {
                    best = i;
                }
            }
            if (dist[best] < 1e-06f) break;
        }
        return result;
    }

    private Vector3 Point(int h)
    {
        if (h != 2 && gt != null)
        {
            if (h == 0)
            {
                return gt.leftHandFollower.position;
            }
            return gt.rightHandFollower.position;
        }
        Transform t = Camera.main != null ? Camera.main.transform : transform;
        return t.position + t.forward * 0.45f + t.right * 0.1f - t.up * 0.12f;
    }

    private Quaternion Turn(int h)
    {
        Transform t;
        if (h == 2 || gt == null)
        {
            t = Camera.main != null ? Camera.main.transform : transform;
        }
        else if (h == 0)
        {
            t = gt.leftHandTransform;
        }
        else
        {
            t = gt.rightHandTransform;
        }
        return t.rotation;
    }

    private void Record()
    {
        head = (head + 1) % Trail;
        frames++;
        trailTime[head] = Time.time;
        for (int i = 0; i < 3; i++)
        {
            trailAt[i, head] = Point(i);
            trailTurn[i, head] = Turn(i);
        }
    }

    // Whether you may hold it: a monster only what's for monsters, staff things only with the tile spark
    // (ModMenuAccess), an owner's thing only if you may have it (GillaOwnerOnly).
    private static bool Allowed(GillaItem item)
    {
        if (item == null)
        {
            return true;
        }
        if (MonsterPlayer.IsMonster && !item.ForMonsters)
        {
            return false;
        }
        if (item.StaffOnly && !ModMenuAccess.TileSpark)
        {
            return false;
        }
        if (item.OwnerOnly)
        {
            return GillaOwnerOnly.MayHave;
        }
        return true;
    }
}
