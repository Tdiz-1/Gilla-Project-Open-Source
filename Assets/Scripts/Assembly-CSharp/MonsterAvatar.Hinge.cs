// ORIGINAL PROJECT ATTRIBUTION
// Please preserve the original developer credits and attribution.
// This project contains substantial restoration, development,
// optimization, and implementation work by the credited developer.
// Future modifications and contributions should retain existing
// attribution and acknowledge the original work.

// Restored for the rebuilt project from the shipped build's metadata (no method bodies survived).
// The shipped build's additions to a played monster's body:
//  - true hinge elbows (MonsterCatalog.Entry.hingeArms: the Robot, the Pickaxe): the forearm only ever
//    turns against the upper arm about the elbow's own hinge (HingeRestOf / HingeReach, also used by
//    MonsterDisplay), the elbow put the way ElbowPole says and kept from flipping round (Swing);
//  - the forearm's twist bone (the Robot's lowerarm_twist_L) taking a share of the hand's roll;
//  - the floor eased over steps (FloorEased), the body lifting off it with the head in a jump and
//    landing again (Airborne), never under it (FloorStop);
//  - in front of a mirror your own monster's head is there and turns with yours (Mirrored);
//  - its hands' size (HandScaleNow), the gap between its eyes (EyeSpread), its index fingertip
//    (Fingertip: what a monster player presses buttons with).
using System;
using UnityEngine;

public partial class MonsterAvatar
{
    // The elbow's way round the line from its shoulder to its hand, kept from one frame to the next.
    protected internal sealed class Swing
    {
        public float round;
        public bool known;
    }

    [NonSerialized]
    [Tooltip("Your own on its legs: what your walk stands on (MonsterPlayer's rig, its origin at the walking capsule's feet). Its feet go there, falling as it falls, not onto whatever's under your head.")]
    public Transform standsOn;

    private Transform i2L;
    private Transform i3L;
    private Transform i2R;
    private Transform i3R;
    private float risenSpeed;
    private float flying;
    private float headRise;
    private float onHead;
    private float eyesWere;
    private float downFor;
    private float riseWant;
    private float floorWas;
    private float floorShift;
    private float floorShiftSpeed;
    private bool floorKnown;
    private bool floorWasHit;
    private bool hinge;
    private bool polesKnown;
    private Vector3 alongUpL;
    private Vector3 hingeUpL;
    private Vector3 alongLoL;
    private Vector3 alongUpR;
    private Vector3 hingeUpR;
    private Vector3 alongLoR;
    private Vector3 poleL;
    private Vector3 poleR;
    private float straightL;
    private float straightR;
    private Quaternion restRelL = Quaternion.identity;
    private Quaternion restRelR = Quaternion.identity;
    private Quaternion handAtRestL = Quaternion.identity;
    private Quaternion handAtRestR = Quaternion.identity;
    private Swing swingL = new Swing();
    private Swing swingR = new Swing();
    private Transform twistL;
    private Transform twistR;
    private Vector3 handBaseL = Vector3.one;
    private Vector3 handBaseR = Vector3.one;
    private Quaternion twistRestL = Quaternion.identity;
    private Quaternion twistRestR = Quaternion.identity;
    private Quaternion handRestL = Quaternion.identity;
    private Quaternion handRestR = Quaternion.identity;
    private Vector3 twistAxisL = Vector3.forward;
    private Vector3 twistAxisR = Vector3.forward;
    private float twistAngleL;
    private float twistAngleR;
    private float twistShareL = 0.5f;
    private float twistShareR = 0.5f;
    private bool twistsKnown;
    private float running;
    private bool mirrored;
    private bool turnedForMirror;
    private Quaternion neckUnturned = Quaternion.identity;
    private Quaternion skullUnturned = Quaternion.identity;
    private Quaternion neckTurned = Quaternion.identity;
    private Quaternion skullTurned = Quaternion.identity;
    private float sitsNow;
    private float stopPush;

    // The whole body's meshes (its head too), put back on in front of a mirror.
    private SkinnedMeshRenderer[] wholeOn;
    private Mesh[] wholeMeshes;
    private bool handlessL;
    private bool handlessR;
    private float mirrorLookAt;
    private static MirrorSurface[] mirrors;
    private static float mirrorsAt = float.NegativeInfinity;

    // How much of the elbow's way follows the controller's roll, against where an elbow hangs.
    private const float PoleFollows = 0.45f;
    // The most the elbow swings round in a frame (degrees).
    private const float SwingMost = 25f;
    // Steps up or down the floor smaller than this (m, at its size) are eased over.
    private const float StepMost = 0.7f;
    // A head that moves this far in a frame was put there (m, at its size): nothing's eased.
    private const float TeleportFar = 2.5f;

    // Its hands' size, against the rest of it (MonsterCatalog.Entry.handScale; a tool in place of a
    // hand keeps its own).
    public float HandScaleNow
    {
        get
        {
            if (entry == null)
            {
                return 1f;
            }
            return entry.HandScale;
        }
    }

    // How far apart its eyes are (m, world); 0 without both.
    public float EyeSpread
    {
        get
        {
            if (eyeL == null || eyeR == null)
            {
                return 0f;
            }
            return Vector3.Distance(eyeL.position, eyeR.position);
        }
    }

    // The tip of its index finger: past its last joint by that joint's length. False for a tool
    // in place of a hand, or one without the bones.
    public bool Fingertip(bool right, out Vector3 tip)
    {
        tip = Vector3.zero;
        if (right ? handlessR : handlessL)
        {
            return false;
        }
        Transform a = right ? i2R : i2L;
        Transform b = right ? i3R : i3L;
        if (a != null && b != null)
        {
            Vector3 last = b.position - a.position;
            tip = b.position + last;
            return true;
        }
        Transform i1 = right ? i1R : i1L;
        Transform end = right ? endR : endL;
        if (i1 != null && end != null)
        {
            tip = i1.position + (i1.position - end.position) * 0.6f;
            return true;
        }
        return false;
    }

    // The body's lift (or drop) wanted, stopped at the lowest it may go: let up at once, let down gently.
    private float FloorStop(float wanted, float lowest, bool teleported, float dt)
    {
        float push = Mathf.Max(0f, lowest - wanted);
        if (teleported || !placed)
        {
            stopPush = push;
        }
        else if (push > stopPush)
        {
            stopPush = push;
        }
        else
        {
            stopPush = Mathf.MoveTowards(stopPush, push, dt * 2f * Mathf.Max(sizeBy, 0.1f));
        }
        return wanted + stopPush;
    }

    // Off its feet with your head: when your head's higher over the floor than its eyes stand (a jump,
    // a climb, a fall from a ledge) the body goes up with it, feet off the floor, and comes down again
    // as you land. h: your head; eyesY: its eyes now; lowest: the floor it can't go under; floorY: the
    // floor it stands on (eased); caughtUp: its eyes are where your head is.
    private void Airborne(Vector3 h, float eyesY, float lowest, float floorY, bool caughtUp, bool teleported, float dt)
    {
        float stand = Mathf.Max(entry.eyeHeight * sizeBy, 0.05f);
        float above = h.y - floorY;
        riseWant = Mathf.Max(0f, above - (stand * 1.12f + 0.05f));
        // its eyes jumped (it was put somewhere): they've some catching up to do
        if (placed && Mathf.Abs(eyesY - eyesWere) > stand)
        {
            caughtUp = false;
        }
        if (teleported || !placed)
        {
            headRise = riseWant;
            risenSpeed = 0f;
            flying = riseWant > 0.01f ? 1f : 0f;
        }
        else
        {
            float up = riseWant > 0.02f ? 1f : 0f;
            flying = Mathf.MoveTowards(flying, up, dt * (up > flying ? 8f : 3f));
            float ease = caughtUp ? 0.05f : 0.09f;
            if (riseWant < headRise)
            {
                ease *= 1.5f;
            }
            headRise = Mathf.SmoothDamp(headRise, riseWant, ref risenSpeed, ease, Mathf.Infinity, dt);
        }
        // under the floor it never goes (FloorStop keeps it up there too, the floor eased or not)
        if (headRise < 0f)
        {
            headRise = 0f;
            if (risenSpeed < 0f)
            {
                risenSpeed = 0f;
            }
        }
        onHead = Eased01(flying);
        // low (crouched) over the real floor for how long: it doesn't stand back up on every bob
        if (h.y - lowest < stand * 0.8f)
        {
            downFor += dt;
        }
        else
        {
            downFor = 0f;
        }
        // down a while, it's down too (it doesn't stride along crouched)
        sitsNow = Mathf.MoveTowards(sitsNow, downFor > 0.3f ? 1f : 0f, dt * 3f);
        eyesWere = eyesY;
    }

    private static float Eased01(float x)
    {
        x = Mathf.Clamp01(x);
        return x * x * x * (x * (x * 6f - 15f) + 10f);
    }

    // The floor it stands on, eased over steps up and down (it doesn't pop up a stair): the jump is
    // taken up at once and let go over a moment. A big drop or rise isn't a step: straight there.
    private float FloorEased(float floorY, bool hit, bool teleported, float dt)
    {
        if (!floorKnown || teleported)
        {
            floorKnown = true;
            floorWas = floorY;
            floorWasHit = hit;
            floorShift = 0f;
            floorShiftSpeed = 0f;
            return floorY;
        }
        float jump = floorY - floorWas;
        float most = StepMost * Mathf.Max(sizeBy * entry.playedSize, 0.2f);
        if (Mathf.Abs(jump) > 0.002f)
        {
            if (Mathf.Abs(jump) < most && (hit || floorWasHit))
            {
                floorShift -= jump;
            }
            else
            {
                floorShift = 0f;
                floorShiftSpeed = 0f;
            }
        }
        floorShift = Mathf.Clamp(floorShift, -most, most);
        floorShift = Mathf.SmoothDamp(floorShift, 0f, ref floorShiftSpeed, 0.1f, Mathf.Infinity, dt);
        if (Mathf.Abs(floorShift) < 0.0005f)
        {
            floorShift = 0f;
        }
        floorWas = floorY;
        floorWasHit = hit;
        return floorY + floorShift;
    }

    // Your own, in front of a mirror: its whole body's on (its head too, which you're inside of and
    // don't see) and its head turns with yours, as the others see it. Away from one, as you were.
    private void Mirrored(float dt)
    {
        bool want = false;
        if (firstPerson && head != null && Application.isPlaying)
        {
            float now = Time.unscaledTime;
            if (now - mirrorsAt > 1f)
            {
                mirrorsAt = now;
                mirrors = UnityEngine.Object.FindObjectsByType<MirrorSurface>(FindObjectsSortMode.None);
            }
            if (mirrors != null)
            {
                for (int i = 0; i < mirrors.Length; i++)
                {
                    MirrorSurface m = mirrors[i];
                    if (m == null || !m.isActiveAndEnabled)
                    {
                        continue;
                    }
                    Vector3 d = m.transform.position - head.position;
                    float far = Mathf.Max(m.maxDistance, 0.5f);
                    if (d.sqrMagnitude < far * far && Vector3.Dot(head.forward, d) > 0f)
                    {
                        want = true;
                        break;
                    }
                }
            }
        }
        if (want != mirrored)
        {
            // a moment's hold either way, so it doesn't flicker at the edge
            if (Time.unscaledTime - mirrorLookAt < 0.3f)
            {
                want = mirrored;
            }
            else
            {
                mirrorLookAt = Time.unscaledTime;
            }
        }
        if (want != mirrored)
        {
            mirrored = want;
            Whole(want);
        }
        if (!mirrored)
        {
            if (turnedForMirror)
            {
                turnedForMirror = false;
                if (neck != null)
                {
                    neck.localRotation = neckUnturned;
                }
                if (skull != null)
                {
                    skull.localRotation = skullUnturned;
                }
                looking = false;
            }
            return;
        }
        if (neck == null || skull == null)
        {
            return;
        }
        neckUnturned = neck.localRotation;
        skullUnturned = skull.localRotation;
        Look(dt);
        neckTurned = neck.localRotation;
        skullTurned = skull.localRotation;
        turnedForMirror = true;
    }

    // The whole body's meshes on (or the one without its head, for your own eyes).
    private void Whole(bool whole)
    {
        if (wholeOn != null && entry.firstPersonMesh != null)
        {
            for (int i = 0; i < wholeOn.Length; i++)
            {
                SkinnedMeshRenderer smr = wholeOn[i];
                if (smr == null)
                {
                    continue;
                }
                Mesh m = whole ? wholeMeshes[i] : entry.firstPersonMesh;
                if (m != null && smr.sharedMesh != m)
                {
                    smr.sharedMesh = m;
                }
            }
        }
        if (whole && entry.firstPersonMesh == null)
        {
            if (skull != null)
            {
                skull.localScale = Vector3.one;
            }
            if (neck != null)
            {
                neck.localScale = Vector3.one;
            }
        }
    }

    // Whether the hand can be turned by its palm (its index and pinkie knuckles and which way it faces).
    private static bool Turns(Transform index1, Transform pinkie1, Vector3 palmLocal)
    {
        if (index1 == null || pinkie1 == null)
        {
            return false;
        }
        return palmLocal.sqrMagnitude >= 1e-06f;
    }

    // The forearm's twist bone at rest: its own turn, the hand's on the forearm, and the forearm's
    // way in the twist bone's own space. False without one (or one not in this body).
    private static bool TwistRest(Transform model, Transform lo, Transform twist, Transform end, out Quaternion twistRest, out Quaternion handRest, out Vector3 axis)
    {
        twistRest = Quaternion.identity;
        handRest = Quaternion.identity;
        axis = Vector3.forward;
        if (twist == null || lo == null || end == null)
        {
            return false;
        }
        if (model != null && !twist.IsChildOf(model))
        {
            return false;
        }
        Vector3 along = end.position - lo.position;
        if (along.sqrMagnitude < 1e-08f)
        {
            return false;
        }
        twistRest = twist.localRotation;
        handRest = Quaternion.Inverse(lo.rotation) * end.rotation;
        axis = twist.InverseTransformDirection(along).normalized;
        return axis.sqrMagnitude > 0.5f;
    }

    // A tool in place of a hand (the Robot's saw, the Pickaxe's pick): a hand with no thumb.
    private static bool Handless(Transform model, Transform hand)
    {
        if (hand == null)
        {
            return true;
        }
        if (model != null && !hand.IsChildOf(model))
        {
            return true;
        }
        Transform[] all = hand.GetComponentsInChildren<Transform>(true);
        for (int i = 0; i < all.Length; i++)
        {
            if (all[i] != hand && all[i].name.StartsWith("thumb", StringComparison.OrdinalIgnoreCase))
            {
                return false;
            }
        }
        return true;
    }

    // Turns the forearm's twist bone by its share of the hand's roll about the forearm since rest.
    // angle keeps the roll from one frame to the next so it doesn't jump at a half turn.
    private static void Twist(Transform twist, Transform lo, Transform end, Quaternion twistRest, Quaternion handRest, Vector3 axis, ref float angle, bool known, float w, float share)
    {
        if (twist == null || lo == null || end == null)
        {
            return;
        }
        Vector3 along = end.position - lo.position;
        if (along.sqrMagnitude < 1e-08f)
        {
            return;
        }
        along.Normalize();
        Quaternion turn = end.rotation * Quaternion.Inverse(lo.rotation * handRest);
        if (turn.w < 0f)
        {
            turn = new Quaternion(-turn.x, -turn.y, -turn.z, -turn.w);
        }
        float proj = turn.x * along.x + turn.y * along.y + turn.z * along.z;
        float a = 2f * Mathf.Atan2(proj, turn.w) * Mathf.Rad2Deg;
        a = Mathf.DeltaAngle(0f, a);
        if (known)
        {
            a = angle + Mathf.DeltaAngle(angle, a);
        }
        a = Mathf.Clamp(a, -200f, 200f);
        angle = a;
        Quaternion want = twistRest * Quaternion.AngleAxis(a * Mathf.Clamp01(share), axis);
        twist.localRotation = Quaternion.Slerp(twist.localRotation, want, Mathf.Clamp01(w));
    }

    // Both arms' hinges at rest (for a body with true hinge elbows).
    private void HingeRest()
    {
        hinge = false;
        polesKnown = false;
        if (!entry.hingeArms)
        {
            return;
        }
        Transform body = chest != null ? chest : transform;
        bool l = HingeRestOf(model, body, upL, loL, endL, out alongUpL, out hingeUpL, out alongLoL, out restRelL, out straightL, out handAtRestL);
        bool r = HingeRestOf(model, body, upR, loR, endR, out alongUpR, out hingeUpR, out alongLoR, out restRelR, out straightR, out handAtRestR);
        hinge = l && r;
        swingL = new Swing();
        swingR = new Swing();
    }

    // An arm's elbow hinge at rest: the upper arm's way (in its own space), the hinge (in the upper
    // arm's space, square to it), the forearm's way (in its own space), how the forearm sits on the
    // upper arm, how far bent it is (degrees) and how the hand sits on the forearm. An arm straight
    // at rest bends its forearm to the body's front.
    internal static bool HingeRestOf(Transform model, Transform body, Transform up, Transform lo, Transform end, out Vector3 alongUp, out Vector3 hingeUp, out Vector3 alongLo, out Quaternion restRel, out float straight, out Quaternion handRest)
    {
        alongUp = Vector3.forward;
        hingeUp = Vector3.right;
        alongLo = Vector3.forward;
        restRel = Quaternion.identity;
        straight = 0f;
        handRest = Quaternion.identity;
        if (up == null || lo == null || end == null)
        {
            return false;
        }
        Vector3 u = lo.position - up.position;
        Vector3 l = end.position - lo.position;
        if (u.sqrMagnitude < 1e-08f || l.sqrMagnitude < 1e-08f)
        {
            return false;
        }
        alongUp = up.InverseTransformDirection(u).normalized;
        alongLo = lo.InverseTransformDirection(l).normalized;
        restRel = Quaternion.Inverse(up.rotation) * lo.rotation;
        handRest = Quaternion.Inverse(lo.rotation) * end.rotation;
        straight = Vector3.Angle(u, l);
        Vector3 n;
        if (straight > 4f)
        {
            n = Vector3.Cross(u, l);
        }
        else
        {
            Transform frame = body != null ? body : (model != null ? model : up.root);
            Vector3 front = frame.forward;
            n = Vector3.Cross(u, front);
            if (n.sqrMagnitude < 1e-06f * u.sqrMagnitude)
            {
                n = Vector3.Cross(u, frame.up);
            }
            if (n.sqrMagnitude < 1e-10f)
            {
                return false;
            }
            // the same sense as a bent arm's (upper arm across forearm), the forearm going to the front:
            // HingeReach's hinge is its upper arm across its forearm too, so it bends the same way
            n.Normalize();
        }
        Vector3 h = up.InverseTransformDirection(n.normalized);
        h = Vector3.ProjectOnPlane(h, alongUp);
        if (h.sqrMagnitude < 1e-06f)
        {
            return false;
        }
        hingeUp = h.normalized;
        return true;
    }

    // Which way an elbow goes: out to its side, back and down, as an arm hangs, and by `follows` the
    // way under the controller (roll your hand over and the elbow comes round).
    private static Vector3 ElbowPole(Vector3 side, Vector3 back, Quaternion aim, float follows)
    {
        Vector3 hang = side * 0.5f + back * 0.6f + Vector3.down * 0.6f;
        if (hang.sqrMagnitude < 1e-06f)
        {
            hang = Vector3.down;
        }
        hang.Normalize();
        Vector3 under = aim * Vector3.down + side * 0.35f;
        if (under.sqrMagnitude < 1e-06f)
        {
            return hang;
        }
        under.Normalize();
        return Vector3.Slerp(hang, under, Mathf.Clamp01(follows)).normalized;
    }

    // An arm with a true hinge elbow reaching for target: the upper arm swung so the elbow goes the
    // pole's way (round from where it was by at most SwingMost), the forearm turned about the hinge
    // alone, the hand to handTo (or as it rests on the forearm), all by w.
    internal static void HingeReach(Transform up, Transform lo, Transform end, Vector3 target, Vector3 alongUp, Vector3 hingeUp, Vector3 alongLo, Quaternion restRel, Vector3 pole, float w, Quaternion handTo, Quaternion handRest, bool handTurns, Swing swing)
    {
        if (up == null || lo == null || end == null)
        {
            return;
        }
        w = Mathf.Clamp01(w);
        if (w <= 0f)
        {
            return;
        }
        Vector3 s = up.position;
        float a = Vector3.Distance(lo.position, s);
        float b = Vector3.Distance(end.position, lo.position);
        if (a < 1e-04f || b < 1e-04f)
        {
            return;
        }
        Vector3 toT = target - s;
        float d = toT.magnitude;
        Vector3 t = d > 1e-05f ? toT / d : (up.rotation * alongUp).normalized;
        float most = (a + b) * 0.999f;
        float least = Mathf.Abs(a - b) * 1.001f + 1e-04f;
        float dd = Mathf.Clamp(d, least, most);

        Vector3 p = Vector3.ProjectOnPlane(pole, t);
        if (p.sqrMagnitude < 1e-06f)
        {
            p = Vector3.ProjectOnPlane(Vector3.down, t);
        }
        if (p.sqrMagnitude < 1e-06f)
        {
            p = Vector3.ProjectOnPlane(Vector3.forward, t);
        }
        p.Normalize();
        if (swing != null)
        {
            Vector3 r = Vector3.ProjectOnPlane(Vector3.down, t);
            if (r.sqrMagnitude < 1e-04f)
            {
                r = Vector3.ProjectOnPlane(Vector3.forward, t);
            }
            r.Normalize();
            float round = Vector3.SignedAngle(r, p, t);
            if (swing.known)
            {
                float step = Mathf.DeltaAngle(swing.round, round);
                round = swing.round + Mathf.Clamp(step, -SwingMost, SwingMost);
                round = Mathf.DeltaAngle(0f, round);
            }
            swing.round = round;
            swing.known = true;
            Vector3 q = Quaternion.AngleAxis(round, t) * r;
            if (Vector3.Dot(q, p) > -0.99f)
            {
                p = Vector3.ProjectOnPlane(q, t).normalized;
            }
        }

        float cosA = Mathf.Clamp((a * a + dd * dd - b * b) / (2f * a * dd), -1f, 1f);
        float alpha = Mathf.Acos(cosA);
        Vector3 e = (t * Mathf.Cos(alpha) + p * Mathf.Sin(alpha)).normalized;
        Vector3 elbow = s + e * a;
        Vector3 f = s + t * dd - elbow;
        if (f.sqrMagnitude < 1e-10f)
        {
            f = t;
        }
        f.Normalize();
        Vector3 n = Vector3.Cross(e, f);
        if (n.sqrMagnitude < 1e-08f)
        {
            n = Vector3.Cross(p, t);
        }
        n.Normalize();

        Quaternion rest = Quaternion.LookRotation(alongUp, hingeUp);
        Quaternion upTo = Quaternion.LookRotation(e, n) * Quaternion.Inverse(rest);
        Vector3 lRest = restRel * alongLo;
        Vector3 fLocal = Quaternion.Inverse(upTo) * f;
        float th0 = Vector3.SignedAngle(alongUp, lRest, hingeUp);
        float th1 = Vector3.SignedAngle(alongUp, fLocal, hingeUp);
        Quaternion loA = upTo * Quaternion.AngleAxis(th1 - th0, hingeUp) * restRel;
        Quaternion loB = upTo * Quaternion.AngleAxis(th0 - th1, hingeUp) * restRel;
        Quaternion loTo = Vector3.Dot(loA * alongLo, f) >= Vector3.Dot(loB * alongLo, f) ? loA : loB;

        up.rotation = Quaternion.Slerp(up.rotation, upTo, w);
        lo.rotation = Quaternion.Slerp(lo.rotation, loTo, w);
        Quaternion hand = handTurns ? handTo : lo.rotation * handRest;
        end.rotation = Quaternion.Slerp(end.rotation, hand, w);
    }

    // Its own walk on its legs: Walk at a walk, into Run as you go faster than it walks.
    private void Steps(float walk, float run, float dt)
    {
        float want = run > walk * 1.05f ? Mathf.InverseLerp(walk * 1.4f, run, speed) : 0f;
        running = Mathf.MoveTowards(running, want, dt * 3f);
        anim.SetFloat(SpeedId, 1f + running);
        float clip = Mathf.Lerp(walk, Mathf.Max(run, walk), running);
        float r = speed / Mathf.Max(clip, 0.01f);
        float target;
        if (r < 0f || (r <= 2.5f && r < 0.3f))
        {
            AnimatorStateInfo info = anim.GetCurrentAnimatorStateInfo(0);
            float tt = info.normalizedTime;
            tt = tt + (float)(int)(tt + tt) * -0.5f;
            float c = Mathf.Clamp(tt, 0f, 0.5f);
            target = (c >= 0.47f || c <= 0.03f) ? 0f : 0.6f;
        }
        else
        {
            target = r > 2.5f ? 2.5f : r;
        }
        pace = Mathf.MoveTowards(pace, target, dt * 4f);
        anim.SetFloat(PaceId, pace);
    }

    // Stretch with how straight the arm counts as reaching (a share of its length) and the most it stretches.
    private static void Stretch(Transform up, Transform lo, Transform end, Vector3 target, Vector3 restUp, Vector3 restLo, int axisUp, int axisLo, float w, float straight, float most)
    {
        if (up == null) return;
        if (lo == null) return;
        if (end == null) return;
        up.localScale = restUp;
        lo.localScale = restLo;
        float a = Vector3.Distance(lo.position, up.position);
        float b = Vector3.Distance(end.position, lo.position);
        float d = Vector3.Distance(target, up.position);
        if (a < 0.0001f) return;
        float reach = Mathf.Clamp(straight, 0.5f, 1f);
        if (d <= (a + b) * reach) return;
        float f = Mathf.Clamp((d - b) / (a * reach), 1f, Mathf.Max(most, 1f));
        f = (f - 1f) * w + 1f;
        up.localScale = ScaleAlong(restUp, axisUp, f);
        lo.localScale = ScaleAlong(restLo, axisLo, 1f / f);
    }
}
