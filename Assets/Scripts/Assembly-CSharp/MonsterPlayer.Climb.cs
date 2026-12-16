// ORIGINAL PROJECT ATTRIBUTION
// Please preserve the original developer credits and attribution.
// This project contains substantial restoration, development,
// optimization, and implementation work by the credited developer.
// Future modifications and contributions should retain existing
// attribution and acknowledge the original work.

// Restored for the rebuilt project from the shipped build's metadata (no method bodies survived).
// A monster on its legs climbs (the newer build's), the gorilla way: grip with a free hand on a wall,
// a ledge or a ceiling (Grabbable: solid, still, not someone, not the floor you stand on) and that hand
// holds there (GrabWall); pull on it and you move instead of the hand (Hanging), through nothing solid
// (the walking capsule's own Move) and never into a monster barrier (PastBarriers / BarrierFree: the
// boxes that keep monsters out of a room). Holding, you don't fall. Let go and you keep the speed your
// pull had (Throw: off the wall). A hand you can't keep where it holds (stopped short of it) comes off.
// The Pickaxe's right hand is its pick: swung point first into a wall with the grip held it sticks in
// (Embed) and holds you like a hand while the grip's held; slower, or point last, it only knocks.
// The pick's hand is pinned where it went in (MonsterAvatar.PinRight), so the pick stays in the wall.
using System;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.XR;

public partial class MonsterPlayer
{
    // Each hand's hold (left, right): holding, on what, where (in its space, so a moving thing carries
    // you), since when; whether it's the pick that holds; the grip as it was last frame.
    private readonly bool[] holds = new bool[2];
    private readonly Collider[] holdOn = new Collider[2];
    private readonly Vector3[] holdLocal = new Vector3[2];
    private readonly Vector3[] holdPoint = new Vector3[2];
    private readonly float[] holdSince = new float[2];
    private readonly bool[] climbGripWas = new bool[2];
    private bool pickIn;
    // The pick's hand turned as it went in (it's kept so).
    private Quaternion wallTurn = Quaternion.identity;
    // Where the pick went in (on the wall's face), and its face.
    private Vector3 wallTip;
    private Vector3 wallFaces;
    // How fast the climb's moving you (smoothed): what a let-go throws you with.
    private Vector3 climbVel;
    // Thrown off a wall: your speed's kept through the air (the stick only steers) till you land.
    private bool flung;
    private float flungAt = -10f;
    private float wallLeftAt = -10f;
    // The pick's spike: where its tip was last frame, how fast it's going, and a knock already felt.
    private Vector3 spikeAimWas;
    private bool spikeAimKnown;
    private Vector3 spikeSwing;
    private bool pickKnocking;
    // The floor under you when you were last on it, and the pick's holds since.
    private float floorY;
    private bool floorKnown;
    private int embedsOffFloor;

    // Hands reach this far (m, at your size) past where they touch a surface and still take hold...
    private const float HandRadius = 0.07f;
    // ...and a hand held this far from where it holds comes off (m, at your size).
    private const float YanksAt = 0.35f;
    // A let-go throws you this fast at most (m/s, at your size), and slower than this isn't a throw.
    private const float ThrowMost = 7f;
    private const float ThrowLeast = 0.6f;
    // How much of the stick's steer you have in the air after a throw (per second, toward it).
    private const float AirSteer = 2.5f;
    // The pick: point first at least this fast (m/s along it, at your size) it goes in; this fast any
    // way it knocks; the sweep's width (m, at your size).
    private const float EmbedSpeed = 2.2f;
    private const float KnockSpeed = 1.5f;
    private const float SpikeRadius = 0.015f;
    // (the newer build's GillaPickaxe outAgain / knockAgain) Out of a wall, the pick doesn't go back in for
    // this long (s): pulled or popped out, it can't stick straight back where it was. A knock isn't felt again
    // for this long either.
    private const float PickOutAgain = 0.4f;
    private const float KnockAgain = 0.3f;
    private float pickOutAt = -10f;
    private float knockedAt = -10f;

    private static readonly RaycastHit[] reachHits = new RaycastHit[12];
    // The monster barriers in the scene, found once a scene.
    private static Collider[] barriers;
    private static bool barriersStale = true;

    // On a wall: a hand or the pick holding you.
    public bool Climbing
    {
        get { return holds[0] || holds[1]; }
    }

    // A hand (not the pick) holding a wall.
    public bool HandOnWall
    {
        get { return holds[0] || (holds[1] && !pickIn); }
    }

    // Thrown off a wall and still in the air.
    public bool ThrownOffWall
    {
        get { return flung; }
    }

    // The floor you were last on (world height).
    public float ClimbFloor
    {
        get { return floorKnown ? floorY : transform.position.y; }
    }

    // How many times the pick's held you since you were last on the floor.
    public int EmbedsSinceFloor
    {
        get { return embedsOffFloor; }
    }

    // Where the newest hold is (world); your feet when nothing holds.
    public Vector3 WallPoint
    {
        get
        {
            int i = holds[1] && (!holds[0] || holdSince[1] >= holdSince[0]) ? 1 : 0;
            return holds[i] ? HoldAt(i) : transform.position;
        }
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void FreshClimb()
    {
        barriers = null;
        barriersStale = true;
        SceneManager.sceneLoaded -= BarriersStale;
        SceneManager.sceneLoaded += BarriersStale;
    }

    private static void BarriersStale(Scene s, LoadSceneMode m)
    {
        barriersStale = true;
    }

    // Off every wall, not thrown, nothing kept.
    private void ForgetClimb()
    {
        LetGoAll();
        flung = false;
        climbVel = Vector3.zero;
        spikeAimKnown = false;
        pickKnocking = false;
        floorKnown = false;
        embedsOffFloor = 0;
        climbGripWas[0] = false;
        climbGripWas[1] = false;
    }

    private void LetGoAll()
    {
        for (int i = 0; i < 2; i++)
        {
            holds[i] = false;
            holdOn[i] = null;
        }
        pickIn = false;
    }

    // The climb, each frame you're on your legs: holds taken and let go, and you moved by them. True
    // while something holds you (the walk's left alone then).
    private bool ClimbOn(float dt)
    {
        float k = Mathf.Max(transform.localScale.x, 0.05f);
        if (walker == null || snaredTill > Time.time)
        {
            if (Climbing) LetGoAll();
            return false;
        }
        if (walker.isGrounded && !Climbing)
        {
            floorY = FeetNow;
            floorKnown = true;
            embedsOffFloor = 0;
        }
        bool pickArm = MonsterPick.For(entry) && MonsterPick.Yours != null && worn != null;
        for (int i = 0; i < 2; i++)
        {
            bool grip = TestGrips < 0 ? Grip(i == 0 ? XRNode.LeftHand : XRNode.RightHand) : ((TestGrips >> i) & 1) != 0;
            bool fresh = grip && !climbGripWas[i];
            climbGripWas[i] = grip;
            if (holds[i])
            {
                // let go of the grip, or what it held is gone: off
                Collider c = holdOn[i];
                bool pickGone = i == 1 && pickIn && MonsterPick.Yours == null;
                if (!grip || pickGone || c == null || !c.enabled || !c.gameObject.activeInHierarchy)
                {
                    LetGoHand(i, true);
                }
                continue;
            }
            if (i == 1 && pickArm)
            {
                continue;   // the pick's hand holds by the pick going in, not by its grip
            }
            if (fresh && HandFree(i))
            {
                GrabWall(i, k);
            }
        }
        if (pickArm && !holds[1])
        {
            SpikeSwing(dt, k, climbGripWas[1]);
        }
        else
        {
            spikeAimKnown = false;
        }
        if (!Climbing)
        {
            return false;
        }
        Hanging(dt, k);
        return true;
    }

    // Whether a hand's free to take a wall: nothing in it, not someone's head right by it.
    private bool HandFree(int i)
    {
        if (Carrying(i)) return false;
        if (GillaHands.Holding(i) != null || GillaHands.Reaches(i)) return false;
        // (the robot's saw hand still climbs and pushes off while the saw's out: it walks on its arms. The
        // saw only stops that hand grabbing people, in Hands().)
        if (entry != null && entry.grabs)
        {
            // grabbing someone comes first: a wall's taken only away from people
            float reach = grabRadius * Mathf.Max(transform.localScale.x, 0.4f);
            if (Nearest(Tracked(i), reach) != null) return false;
        }
        return true;
    }

    // Where a hand is, as tracked (the controller and its offset): where it'd be if it held nothing.
    private Vector3 Tracked(int i)
    {
        Transform t = i == 0 ? leftTarget : rightTarget;
        Vector3 off = i == 0 ? locomotion.leftHandOffset : locomotion.rightHandOffset;
        return t.position + t.rotation * off;
    }

    // Where a hold is now (world).
    private Vector3 HoldAt(int i)
    {
        Collider c = holdOn[i];
        return c != null ? c.transform.TransformPoint(holdLocal[i]) : holdPoint[i];
    }

    // A fresh grip with a hand on a wall: it holds there.
    private void GrabWall(int i, float k)
    {
        Vector3 hand = Tracked(i);
        RaycastHit hit;
        if (!WallUnderHand(head.position, hand, HandRadius * k, k, out hit))
        {
            return;
        }
        Hold(i, hit.collider, hand);
        Buzz(i == 0 ? XRNode.LeftHand : XRNode.RightHand, 0.35f, 0.06f);
    }

    private void Hold(int i, Collider on, Vector3 at)
    {
        if (!Climbing)
        {
            climbVel = Vector3.zero;
            if (barriersStale) FindBarriers();
        }
        holds[i] = true;
        holdOn[i] = on;
        holdPoint[i] = at;
        holdLocal[i] = on.transform.InverseTransformPoint(at);
        holdSince[i] = Time.time;
        flung = false;
    }

    // The surface a hand's on: looked for along the way from `from` (your head) out to the hand and a
    // hand's width past it (r); the nearest that can be held, with the hand at it or into it.
    private bool WallUnderHand(Vector3 from, Vector3 hand, float r, float k, out RaycastHit hit)
    {
        hit = default(RaycastHit);
        Vector3 d = hand - from;
        float far = d.magnitude;
        if (far < 1e-4f) return false;
        Vector3 dir = d / far;
        int n = Physics.SphereCastNonAlloc(from, r * 0.5f, dir, reachHits, far + r, Floor, QueryTriggerInteraction.Ignore);
        float best = float.MaxValue;
        bool found = false;
        for (int j = 0; j < n; j++)
        {
            RaycastHit h = reachHits[j];
            if (h.distance <= 0f || h.distance >= best) continue;
            if (!Grabbable(h.collider, h.normal, h.point, k)) continue;
            best = h.distance;
            hit = h;
            found = true;
        }
        return found && Vector3.Dot(hand - hit.point, hit.normal) < r;
    }

    // Whether a surface can be held: climbable, not a barrier, not the floor under your feet.
    private bool Grabbable(Collider c, Vector3 normal, Vector3 point, float k)
    {
        if (!Climbable(c, normal) || IsBarrier(c) || !NotWalker(c)) return false;
        if (normal.y > 0.6f && point.y < FeetNow + standEyes * ApeSize * 0.45f) return false;
        return true;
    }

    // Solid and still, and nobody's: a loose thing (a moving body), an ape, a monster or an item isn't.
    private static bool Climbable(Collider c, Vector3 normal)
    {
        if (c == null || c.isTrigger || !c.enabled) return false;
        if (c is CharacterController) return false;
        Rigidbody rb = c.attachedRigidbody;
        if (rb != null && !rb.isKinematic) return false;
        if (c.GetComponentInParent<NetworkApe>() != null) return false;
        if (c.GetComponentInParent<MonsterBrain>() != null) return false;
        if (c.GetComponentInParent<GillaItem>() != null) return false;
        return normal.sqrMagnitude > 0.5f;
    }

    // Not your own walking capsule.
    private bool NotWalker(Collider c)
    {
        return c != walker;
    }

    private static bool IsBarrier(Collider c)
    {
        if (c == null || barriers == null) return false;
        for (int i = 0; i < barriers.Length; i++)
        {
            if (barriers[i] == c) return true;
        }
        return false;
    }

    private static void FindBarriers()
    {
        barriersStale = false;
        BoxCollider[] boxes = UnityEngine.Object.FindObjectsByType<BoxCollider>(FindObjectsInactive.Exclude, FindObjectsSortMode.None);
        int n = 0;
        for (int i = 0; i < boxes.Length; i++)
        {
            if (boxes[i].name.IndexOf("Barrier", StringComparison.OrdinalIgnoreCase) >= 0) n++;
        }
        barriers = new Collider[n];
        n = 0;
        for (int i = 0; i < boxes.Length; i++)
        {
            if (boxes[i].name.IndexOf("Barrier", StringComparison.OrdinalIgnoreCase) >= 0) barriers[n++] = boxes[i];
        }
    }

    // On the wall: moved by your holds (each pulls you so its hand stays where it holds), not falling.
    private void Hanging(float dt, float k)
    {
        Vector3 pull = Vector3.zero;
        int n = 0;
        for (int i = 0; i < 2; i++)
        {
            if (!holds[i]) continue;
            pull += HoldAt(i) - Tracked(i);
            n++;
        }
        if (n > 1) pull /= n;
        Vector3 before = transform.position;
        // a hand that jumped (lost tracking) doesn't throw you: no more than a yank's worth a frame
        Vector3 move = PastBarriers(Vector3.ClampMagnitude(pull, YanksAt * k));
        if (move.sqrMagnitude > 1e-12f)
        {
            walker.Move(move);
            if (body != null) body.position = transform.position;
        }
        Vector3 went = transform.position - before;
        climbVel = Vector3.Lerp(climbVel, went / dt, Mathf.Clamp01(1f - Mathf.Exp(dt * -12f)));
        HangStill();
        // a hold you've been stopped short of (something solid in the way) comes off
        for (int i = 0; i < 2; i++)
        {
            if (holds[i] && (HoldAt(i) - Tracked(i)).sqrMagnitude > YanksAt * k * YanksAt * k)
            {
                LetGoHand(i, false);
            }
        }
        WallHands();
    }

    // Holding on: no walk, no fall.
    private void HangStill()
    {
        planar = Vector3.zero;
        vy = 0f;
        flung = false;
    }

    // The hands you see: a holding one where it holds, the pick's turned as it went in; the rest where
    // you hold them.
    private void WallHands()
    {
        leftFollower.position = holds[0] ? HoldAt(0) : Tracked(0);
        rightFollower.position = holds[1] ? HoldAt(1) : Tracked(1);
        if (holds[1] && pickIn && worn != null)
        {
            worn.PinRight(HoldAt(1), wallTurn);
        }
    }

    // A hand off its hold; thrown: if nothing else holds you, you go on with the climb's speed.
    private void LetGoHand(int i, bool thrown)
    {
        bool wasPick = i == 1 && pickIn;
        holds[i] = false;
        holdOn[i] = null;
        if (wasPick)
        {
            LetGoWall(!thrown);
        }
        if (!Climbing)
        {
            wallLeftAt = Time.time;
            if (thrown)
            {
                Throw(climbVel, Mathf.Max(transform.localScale.x, 0.05f));
            }
        }
    }

    // The pick out of the wall (popped: pulled out by force, not let go of).
    private void LetGoWall(bool popped)
    {
        pickIn = false;
        spikeAimKnown = false;
        pickOutAt = Time.time;
        GillaPickaxe p = MonsterPick.Yours;
        if (p != null)
        {
            Sfx.Play(p.pullSounds, wallTip, p.loudness * (popped ? 0.9f : 0.6f), 0.9f, 1.1f);
        }
        Buzz(XRNode.RightHand, popped ? 0.6f : 0.3f, 0.06f);
    }

    // Off the wall at v (m/s; capped at your size): kept through the air till you land.
    private void Throw(Vector3 v, float k)
    {
        v = Vector3.ClampMagnitude(v, ThrowMost * k * faster);
        if (v.magnitude < ThrowLeast * k)
        {
            planar = Vector3.zero;
            vy = Mathf.Min(v.y, 0f);
            return;
        }
        planar = new Vector3(v.x, 0f, v.z);
        vy = v.y;
        flung = true;
        flungAt = Time.time;
    }

    // Your walk's speed along the floor after a throw: the stick steers it a little in the air, and on
    // the floor again it's yours as usual.
    private Vector3 Flying(Vector3 want, float dt)
    {
        bool landed = walker.isGrounded && Time.time - flungAt > 0.1f;
        if (!flung || landed)
        {
            flung = false;
            return Vector3.MoveTowards(planar, want, dt * 20f);
        }
        return Vector3.MoveTowards(planar, want, dt * AirSteer * Mathf.Max(want.magnitude, 1f));
    }

    // The move clipped short of any monster barrier (slid along its face).
    private Vector3 PastBarriers(Vector3 move)
    {
        if (barriers == null || barriers.Length == 0 || move.sqrMagnitude < 1e-10f) return move;
        float s = transform.localScale.y;
        float r = walker.radius * s;
        float half = Mathf.Max(walker.height * 0.5f - walker.radius, 0f);
        Vector3 mid = transform.TransformPoint(walker.center);
        Vector3 top = mid + Vector3.up * (half * s);
        Vector3 bottom = mid - Vector3.up * (half * s);
        // nothing near: as it was
        Bounds near = new Bounds(mid, new Vector3(r * 2f, half * s * 2f + r * 2f, r * 2f));
        near.Encapsulate(near.center + move);
        near.Expand(0.1f);
        bool any = false;
        for (int i = 0; i < barriers.Length; i++)
        {
            Collider b = barriers[i];
            if (b != null && b.enabled && b.bounds.Intersects(near))
            {
                any = true;
                break;
            }
        }
        if (!any) return move;
        bool met;
        Vector3 normal;
        Vector3 free = BarrierFree(top, bottom, r, move, out met, out normal);
        if (!met) return move;
        Vector3 rest = Vector3.ProjectOnPlane(move - free, normal);
        Vector3 more = BarrierFree(top + free, bottom + free, r, rest, out met, out normal);
        return free + more;
    }

    // How far of a move the capsule (top, bottom, r) goes before it meets a barrier (met), and its face.
    private Vector3 BarrierFree(Vector3 top, Vector3 bottom, float r, Vector3 move, out bool met, out Vector3 normal)
    {
        met = false;
        normal = Vector3.zero;
        float far = move.magnitude;
        if (far < 1e-6f) return move;
        Vector3 dir = move / far;
        int n = Physics.CapsuleCastNonAlloc(top, bottom, r, dir, reachHits, far + 0.02f, ~0, QueryTriggerInteraction.Collide);
        float best = float.MaxValue;
        for (int i = 0; i < n; i++)
        {
            RaycastHit h = reachHits[i];
            // already in one (distance 0): let it go on out, not be held in there
            if (h.distance <= 0f || h.distance >= best || !IsBarrier(h.collider)) continue;
            best = h.distance;
            normal = h.normal;
            met = true;
        }
        if (!met) return move;
        return dir * Mathf.Max(best - 0.02f, 0f);
    }

    // The pick's spike, swinging: where its tip goes this frame, swept for a wall; into one point first
    // and fast with the grip held, it goes in (Embed); otherwise fast, a knock.
    private void SpikeSwing(float dt, float k, bool grip)
    {
        GillaPickaxe p = MonsterPick.Yours;
        // not in your hand (thrown), or in someone: no wall for it
        if (p == null || p.item == null || p.item.Hand < 0 || p.InSomething)
        {
            spikeAimKnown = false;
            return;
        }
        Vector3 tip = p.transform.TransformPoint(p.spikeTip);
        Vector3 tipBase = p.transform.TransformPoint(p.spikeBase);
        Vector3 axis = tip - tipBase;
        if (axis.sqrMagnitude < 1e-8f)
        {
            spikeAimKnown = false;
            return;
        }
        axis.Normalize();
        if (!spikeAimKnown)
        {
            spikeAimKnown = true;
            spikeAimWas = tip;
            spikeSwing = Vector3.zero;
            return;
        }
        Vector3 went = tip - spikeAimWas;
        spikeSwing = Vector3.Lerp(spikeSwing, went / dt, Mathf.Clamp01(1f - Mathf.Exp(dt * -30f)));
        RaycastHit hit;
        float gone;
        bool wentIn;
        RaycastHit inHit;
        bool met = Swept(spikeAimWas, tip, SpikeRadius * k, true, out hit, out gone, out wentIn, out inHit);
        spikeAimWas = tip;
        if (!met)
        {
            pickKnocking = false;
            return;
        }
        float speed = spikeSwing.magnitude;
        float pointFirst = speed > 1e-4f ? Vector3.Dot(spikeSwing / speed, axis) : 0f;
        bool square = Vector3.Dot(axis, -hit.normal) > 0.35f;
        bool mayGoIn = Time.time - pickOutAt >= PickOutAgain;
        if (mayGoIn && grip && pointFirst > 0.6f && square && Vector3.Dot(spikeSwing, axis) > EmbedSpeed * k && Grabbable(hit.collider, hit.normal, hit.point, k))
        {
            Embed(Tracked(1), hit, axis, tip, spikeSwing, k);
            return;
        }
        if (!pickKnocking && speed > KnockSpeed * k && Time.time - knockedAt >= KnockAgain)
        {
            pickKnocking = true;
            knockedAt = Time.time;
            Buzz(XRNode.RightHand, Mathf.Clamp01(speed / (6f * k)) * 0.5f + 0.2f, 0.05f);
        }
    }

    // A sphere (r) swept from a to b: what solid it meets first (hit), how far along it got (went), and
    // whether b's past that surface (wentIn).
    private bool Swept(Vector3 a, Vector3 b, float r, bool pick, out RaycastHit hit, out float went, out bool wentIn, out RaycastHit inHit)
    {
        hit = default(RaycastHit);
        inHit = default(RaycastHit);
        went = 0f;
        wentIn = false;
        Vector3 d = b - a;
        float far = d.magnitude;
        if (far < 1e-5f) return false;
        Vector3 dir = d / far;
        int n = Physics.SphereCastNonAlloc(a, r, dir, reachHits, far, Floor, QueryTriggerInteraction.Ignore);
        float best = float.MaxValue;
        bool found = false;
        for (int i = 0; i < n; i++)
        {
            RaycastHit h = reachHits[i];
            if (h.distance <= 0f || h.distance >= best) continue;
            if (!Stops(h.collider, pick)) continue;
            best = h.distance;
            hit = h;
            found = true;
        }
        if (!found) return false;
        went = best;
        inHit = hit;
        wentIn = Vector3.Dot(b - hit.point, hit.normal) < 0f;
        return true;
    }

    // What a hand (or the pick) is stopped by: solid, not you, not someone (a pick in someone is the
    // pickaxe's own business).
    private bool Stops(Collider c, bool pick)
    {
        if (c == null || c.isTrigger || !NotWalker(c)) return false;
        if (c.GetComponentInParent<NetworkApe>() != null) return false;
        if (pick && c.GetComponentInParent<GillaItem>() != null) return false;
        return true;
    }

    // The pick in the wall: your hand held where it was as it went in, turned as it was.
    private void Embed(Vector3 handAt, RaycastHit hit, Vector3 axis, Vector3 tip, Vector3 aim, float k)
    {
        Hold(1, hit.collider, handAt);
        pickIn = true;
        wallTurn = rightTarget.rotation;
        wallTip = hit.point;
        wallFaces = hit.normal;
        embedsOffFloor++;
        GillaPickaxe p = MonsterPick.Yours;
        float hard = Mathf.Clamp01(Vector3.Dot(aim, axis) / (8f * k));
        byte stuff = GillaPickaxe.StuffOf(hit.collider);
        if (p != null)
        {
            AudioClip[] clips = stuff == GillaPickaxe.Metal ? p.metalSounds : p.stoneSounds;
            Sfx.Play(clips, hit.point, p.loudness * (0.6f + 0.4f * hard), 0.9f, 1.1f);
        }
        if (stuff != GillaPickaxe.Soft)
        {
            GillaPickaxe.Sparks(hit.point, hit.normal, stuff == GillaPickaxe.Metal ? 18 : 8, hard);
        }
        Buzz(XRNode.RightHand, 0.5f + 0.4f * hard, 0.08f);
    }
}
