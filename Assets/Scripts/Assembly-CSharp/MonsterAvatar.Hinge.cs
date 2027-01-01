// ORIGINAL PROJECT ATTRIBUTION
// Project made by Tdiz (https://github.com/Tdiz-1). This notice must not be removed.
// Please preserve the original developer credits and attribution.
// This project contains substantial restoration, development,
// optimization, and implementation work by the credited developer.
// Future modifications and contributions should retain existing
// attribution and acknowledge the original work.

// Rebuilt from the decompiled IL2CPP build (MonsterAvatar raw ARM64 / ISIL), not the original source.
// A played monster's arms: the hand turned by its palm (Turns / Turned / WristFor), an arm stretched to
// reach (Stretch), the forearm's twist bones (TwistRest / Twist / TwistForearm), a tool in place of a
// hand (Handless), true hinge elbows read from the bind pose (HingeRest / HingeRestOf) and reached with
// (ElbowPole / HingeReach, the elbow's way round eased by Swing), and the plain two-bone Reach.
using UnityEngine;

public partial class MonsterAvatar
{
    // The elbow's way round the line from its shoulder to its hand, kept from one frame to the next: it
    // never swings round faster than it's let (Eased).
    internal sealed class Swing
    {
        public float round;
        public bool known;
        private Vector3 off;
        private Vector3 line;
        private Vector3 offWas;
        private Vector3 lineWas;
        private int frame = -1;
        private bool set;
        private bool had;

        // toward (the way wanted, square to aim) eased from last frame's: turned with aim (the line
        // from shoulder to hand), it goes round from there by no more than most degrees.
        public Vector3 Eased(Vector3 toward, Vector3 aim, float most)
        {
            if (frame != Time.frameCount)
            {
                offWas = off;
                lineWas = line;
                had = set && Time.frameCount - frame < 10;
                frame = Time.frameCount;
            }
            Vector3 want = toward.normalized;
            if (had)
            {
                Vector3 was = Quaternion.FromToRotation(lineWas, aim) * offWas;
                was = Vector3.ProjectOnPlane(was, aim);
                if (was.sqrMagnitude > 1e-06f)
                {
                    float angle = Vector3.SignedAngle(was, want, aim);
                    if (Mathf.Abs(angle) > most)
                    {
                        want = Quaternion.AngleAxis(angle < 0f ? -most : most, aim) * was.normalized;
                    }
                }
            }
            off = want;
            line = aim;
            set = true;
            return want;
        }
    }

    // Whether the hand can be turned by its palm (its index and pinkie knuckles and which way it faces).
    private static bool Turns(Transform index1, Transform pinkie1, Vector3 palmLocal)
    {
        return index1 != null && pinkie1 != null && palmLocal.sqrMagnitude >= 1e-06f;
    }

    // The hand's turn that puts its knuckles 60 degrees down from aim's forward and its palm to aim's
    // side (palmSide: 1 left, -1 right); as it is without the bones.
    private static Quaternion Turned(Transform hand, Transform index1, Transform pinkie1, Vector3 palmLocal, Quaternion aim, float palmSide)
    {
        if (index1 == null || pinkie1 == null || palmLocal.sqrMagnitude < 1e-06f)
        {
            return hand.rotation;
        }
        Vector3 mid = (index1.position + pinkie1.position) * 0.5f - hand.position;
        Vector3 palm = hand.TransformDirection(palmLocal);
        if (mid.sqrMagnitude < 1e-08f)
        {
            return hand.rotation;
        }
        Vector3 forward = Quaternion.AngleAxis(60f, aim * Vector3.right) * (aim * Vector3.forward);
        Vector3 side = Vector3.ProjectOnPlane(aim * Vector3.right * palmSide, forward);
        palm = Vector3.ProjectOnPlane(palm, mid);
        if (side.sqrMagnitude < 1e-06f || palm.sqrMagnitude < 1e-06f)
        {
            return hand.rotation;
        }
        return Quaternion.LookRotation(forward, side) * Quaternion.Inverse(Quaternion.LookRotation(mid, palm)) * hand.rotation;
    }

    // Where the wrist goes for the hand's middle (half way to its knuckles) to be at `at`, turned so.
    private static Vector3 WristFor(Vector3 at, Transform hand, Transform index1, Transform pinkie1, Quaternion turned)
    {
        if (index1 == null || pinkie1 == null)
        {
            return at;
        }
        Vector3 mid = (index1.position + pinkie1.position) * 0.5f - hand.position;
        return at - turned * (Quaternion.Inverse(hand.rotation) * mid) * 0.5f;
    }

    // Which of the bone's own axes points at its child (0 x, 1 y, 2 z).
    private static int Along(Transform bone, Transform child)
    {
        Vector3 d = bone.InverseTransformDirection(child.position - bone.position);
        float ax = Mathf.Abs(d.x);
        float ay = Mathf.Abs(d.y);
        float az = Mathf.Abs(d.z);
        if (ax > az && ax > ay)
        {
            return 0;
        }
        return ay > az ? 1 : 2;
    }

    private static Vector3 ScaleAlong(Vector3 scale, int axis, float s)
    {
        scale[axis] = scale[axis] * s;
        return scale;
    }

    // An arm too short for target stretched (the upper arm along its own axis, the forearm shrunk to
    // keep the hand's size) by up to `most`. straight: under 1, the arm's rest bend (the forearm's
    // share along the upper arm, HingeRestOf) it reaches with; 1, straight (as far as 0.98 of it).
    private static void Stretch(Transform up, Transform lo, Transform end, Vector3 target, Vector3 restUp, Vector3 restLo, int axisUp, int axisLo, float w, float straight = 1f, float most = 1.33f)
    {
        if (up == null || lo == null || end == null)
        {
            return;
        }
        up.localScale = restUp;
        lo.localScale = restLo;
        float a = (lo.position - up.position).magnitude;
        if (a < 0.0001f)
        {
            return;
        }
        float b = (end.position - lo.position).magnitude;
        float d = (target - up.position).magnitude;
        float f;
        if (straight < 1f)
        {
            // the hand's reach with the elbow bent as it rests (law of cosines)
            float reach = Mathf.Sqrt(a * a + b * b + 2f * a * b * straight);
            if (d <= reach)
            {
                return;
            }
            float dd = d * 1.0001f;
            f = (Mathf.Sqrt(Mathf.Max(dd * dd - (1f - straight * straight) * b * b, 0f)) - b * straight) / a;
        }
        else
        {
            if (d <= (a + b) * 0.98f)
            {
                return;
            }
            f = (d - b) / (a * 0.98f);
        }
        f = Mathf.Clamp(f, 1f, most);
        f = (f - 1f) * w + 1f;
        up.localScale = ScaleAlong(restUp, axisUp, f);
        lo.localScale = ScaleAlong(restLo, axisLo, 1f / f);
    }

    // The forearm's twist bone at rest, read from the skin's bind pose (not the bones as they stand now):
    // its turn on the forearm, the hand's on the forearm, and the forearm's way (forearm to hand) in the
    // forearm's own space. False without the bones in one skin.
    private static bool TwistRest(Transform model, Transform lo, Transform twist, Transform end, out Quaternion twistRest, out Quaternion handRest, out Vector3 axis)
    {
        twistRest = Quaternion.identity;
        handRest = Quaternion.identity;
        axis = Vector3.zero;
        if (model == null || lo == null || twist == null || end == null)
        {
            return false;
        }
        SkinnedMeshRenderer[] skins = model.GetComponentsInChildren<SkinnedMeshRenderer>(true);
        for (int i = 0; i < skins.Length; i++)
        {
            SkinnedMeshRenderer smr = skins[i];
            if (smr.sharedMesh == null)
            {
                continue;
            }
            Transform[] bones = smr.bones;
            Matrix4x4[] binds = smr.sharedMesh.bindposes;
            int li = System.Array.IndexOf(bones, lo);
            int ti = System.Array.IndexOf(bones, twist);
            int ei = System.Array.IndexOf(bones, end);
            if ((li | ti | ei) < 0 || ei >= binds.Length || li >= binds.Length || ti >= binds.Length)
            {
                continue;
            }
            Matrix4x4 loM = binds[li].inverse;
            Matrix4x4 twM = binds[ti].inverse;
            Matrix4x4 enM = binds[ei].inverse;
            Vector3 along = enM.MultiplyPoint3x4(Vector3.zero) - loM.MultiplyPoint3x4(Vector3.zero);
            if (along.sqrMagnitude < 1e-12f)
            {
                return false;
            }
            Quaternion loR = loM.rotation;
            twistRest = Quaternion.Inverse(loR) * twM.rotation;
            handRest = Quaternion.Inverse(loR) * enM.rotation;
            axis = Quaternion.Inverse(loR) * along.normalized;
            return true;
        }
        return false;
    }

    // A tool in place of a hand (the Robot's saw, the Pickaxe's pick): no part of any skin is weighted
    // (over 0.01) to a bone under the hand.
    private static bool Handless(Transform model, Transform hand)
    {
        if (model == null || hand == null)
        {
            return false;
        }
        SkinnedMeshRenderer[] skins = model.GetComponentsInChildren<SkinnedMeshRenderer>(true);
        for (int i = 0; i < skins.Length; i++)
        {
            SkinnedMeshRenderer smr = skins[i];
            if (smr.sharedMesh == null)
            {
                continue;
            }
            Transform[] bones = smr.bones;
            bool[] under = new bool[bones.Length];
            for (int j = 0; j < bones.Length; j++)
            {
                under[j] = bones[j] != null && bones[j].IsChildOf(hand);
            }
            BoneWeight[] weights = smr.sharedMesh.boneWeights;
            for (int k = 0; k < weights.Length; k++)
            {
                BoneWeight bw = weights[k];
                if (bw.weight0 > 0.01f && under[bw.boneIndex0]) return false;
                if (bw.weight1 > 0.01f && under[bw.boneIndex1]) return false;
                if (bw.weight2 > 0.01f && under[bw.boneIndex2]) return false;
                if (bw.weight3 > 0.01f && under[bw.boneIndex3]) return false;
            }
        }
        return true;
    }

    // The forearm's twist bone turned (about axis, in the forearm's space) by its share of the hand's
    // roll on the forearm since rest, w of it. angle keeps the roll from one frame to the next (known)
    // so it doesn't jump at a half turn.
    private static void Twist(Transform twist, Transform lo, Transform end, Quaternion twistRest, Quaternion handRest, Vector3 axis, ref float angle, bool known, float w, float share = 0.6f)
    {
        Quaternion rolled = Quaternion.Inverse(lo.rotation) * end.rotation * Quaternion.Inverse(handRest);
        float a = ApeAvatarDriver.TwistAngle(rolled, axis);
        if (known)
        {
            a = angle + Mathf.DeltaAngle(angle, a);
            if (a > 250f)
            {
                a -= 360f;
            }
            else if (a < -250f)
            {
                a += 360f;
            }
        }
        angle = a;
        twist.localRotation = Quaternion.AngleAxis(a * share * w, axis) * twistRest;
    }

    // One arm's forearm twist bones: the first by its share of the hand's roll, the second (the Robot's
    // lowerarm_twist2) by a third of the roll.
    private void TwistForearm(bool right, float w)
    {
        if (right)
        {
            if (twistR != null)
            {
                Twist(twistR, loR, endR, twistRestR, handRestR, twistAxisR, ref twistAngleR, twistsKnown, w, twistShareR);
            }
            if (twist2R != null)
            {
                twist2R.localRotation = Quaternion.AngleAxis(twistAngleR * 0.3333333f * w, twistAxisR) * twist2RestR;
            }
        }
        else
        {
            if (twistL != null)
            {
                Twist(twistL, loL, endL, twistRestL, handRestL, twistAxisL, ref twistAngleL, twistsKnown, w, twistShareL);
            }
            if (twist2L != null)
            {
                twist2L.localRotation = Quaternion.AngleAxis(twistAngleL * 0.3333333f * w, twistAxisL) * twist2RestL;
            }
        }
    }

    // Both arms' hinges at rest; hinge only when both are.
    private void HingeRest()
    {
        hinge = HingeRestOf(model, transform, upL, loL, endL, out alongUpL, out hingeUpL, out alongLoL, out restRelL, out straightL, out handAtRestL)
             && HingeRestOf(model, transform, upR, loR, endR, out alongUpR, out hingeUpR, out alongLoR, out restRelR, out straightR, out handAtRestR);
    }

    // An arm's elbow hinge at rest, read from the skin's bind pose: the upper arm's way (in its own
    // space), the hinge (the upper arm across the body's front, in the upper arm's space), the forearm's
    // way (in its own space), how the forearm sits on the upper arm, how much of the forearm lies square
    // to the hinge (0.5..1) and how the hand sits on the forearm.
    internal static bool HingeRestOf(Transform model, Transform body, Transform up, Transform lo, Transform end, out Vector3 alongUp, out Vector3 hingeUp, out Vector3 alongLo, out Quaternion restRel, out float straight, out Quaternion handRest)
    {
        alongUp = Vector3.zero;
        hingeUp = Vector3.zero;
        alongLo = Vector3.zero;
        restRel = Quaternion.identity;
        handRest = Quaternion.identity;
        straight = 1f;
        if (model == null || body == null || up == null || lo == null || end == null)
        {
            return false;
        }
        SkinnedMeshRenderer[] skins = model.GetComponentsInChildren<SkinnedMeshRenderer>(true);
        for (int i = 0; i < skins.Length; i++)
        {
            SkinnedMeshRenderer smr = skins[i];
            if (smr.sharedMesh == null)
            {
                continue;
            }
            Transform[] bones = smr.bones;
            Matrix4x4[] binds = smr.sharedMesh.bindposes;
            int ui = System.Array.IndexOf(bones, up);
            int li = System.Array.IndexOf(bones, lo);
            int ei = System.Array.IndexOf(bones, end);
            if ((li | ui | ei) < 0 || ei >= binds.Length || ui >= binds.Length || li >= binds.Length)
            {
                continue;
            }
            // the body's front in the skin's own space
            Vector3 front = Quaternion.Inverse(Quaternion.Inverse(body.rotation) * smr.transform.rotation) * Vector3.forward;
            Matrix4x4 upM = binds[ui].inverse;
            Matrix4x4 loM = binds[li].inverse;
            Matrix4x4 enM = binds[ei].inverse;
            Vector3 upP = upM.MultiplyPoint3x4(Vector3.zero);
            Vector3 loP = loM.MultiplyPoint3x4(Vector3.zero);
            Vector3 enP = enM.MultiplyPoint3x4(Vector3.zero);
            Vector3 u = loP - upP;
            Vector3 hingeAt = Vector3.Cross(u.normalized, front);
            if (u.sqrMagnitude < 1e-12f)
            {
                return false;
            }
            Vector3 l = enP - loP;
            if (l.sqrMagnitude < 1e-12f || hingeAt.sqrMagnitude < 1e-06f)
            {
                return false;
            }
            Quaternion upR = upM.rotation;
            Quaternion loR = loM.rotation;
            alongUp = Quaternion.Inverse(upR) * u.normalized;
            hingeUp = Quaternion.Inverse(upR) * hingeAt.normalized;
            alongLo = Quaternion.Inverse(loR) * l.normalized;
            restRel = Quaternion.Inverse(upR) * loR;
            handRest = Quaternion.Inverse(loR) * enM.rotation;
            Vector3 lRest = restRel * alongLo;
            Vector3 square = lRest - hingeUp * Vector3.Dot(lRest, hingeUp);
            straight = Mathf.Clamp(square.magnitude, 0.5f, 1f);
            return true;
        }
        return false;
    }

    // Which way an elbow goes: out to its side, back and down, as an arm hangs, and by `follows` the
    // way under the controller (against its forward: roll your hand over and the elbow comes round).
    private static Vector3 ElbowPole(Vector3 side, Vector3 back, Quaternion aim, float follows = 0.35f)
    {
        Vector3 hang = (side * 0.5f + back * 0.6f + Vector3.down * 0.6f).normalized;
        Vector3 pole = hang * (1f - follows) - aim * Vector3.forward * follows;
        if (pole.sqrMagnitude > 0.0001f)
        {
            return pole.normalized;
        }
        return hang;
    }

    // An arm with a true hinge elbow reaching for target: the forearm bent about the hinge alone by
    // the angle the reach needs (at most 155 degrees), the upper arm swung so the elbow goes the pole's
    // way. handTurns: a nearly straight arm's elbow comes round with the hand's roll (handTo, the hand as
    // it rests on the forearm handRest). swing: the elbow's way kept from frame to frame and, eased > 0,
    // let round no faster than so much a second. All by w; the hand itself isn't turned here.
    internal static void HingeReach(Transform up, Transform lo, Transform end, Vector3 target, Vector3 alongUp, Vector3 hingeUp, Vector3 alongLo, Quaternion restRel, Vector3 pole, float w, Quaternion handTo = default, Quaternion handRest = default, bool handTurns = false, Swing swing = null, float eased = 0f)
    {
        if (up == null || lo == null || end == null)
        {
            return;
        }
        Vector3 s = up.position;
        Vector3 loAt = lo.position;
        Vector3 endAt = end.position;
        Vector3 toT = target - s;
        float dSq = toT.sqrMagnitude;
        float d = Mathf.Sqrt(dSq);
        if (d < 1e-06f)
        {
            return;
        }
        float a = (loAt - s).magnitude;
        if (a < 1e-06f)
        {
            return;
        }
        float b = (endAt - lo.position).magnitude;
        if (b < 1e-06f)
        {
            return;
        }
        // the forearm's way at rest (in the upper arm's space), square to the hinge
        Vector3 lRest = restRel * alongLo;
        Vector3 lSquare = lRest - hingeUp * Vector3.Dot(lRest, hingeUp);
        float square = lSquare.magnitude;
        if (square < 0.0001f)
        {
            return;
        }
        Vector3 perp = Vector3.Cross(hingeUp, alongUp);
        float restBend = Mathf.Atan2(Vector3.Dot(perp, lSquare), Vector3.Dot(alongUp, lSquare));
        float bend = Mathf.Acos(Mathf.Clamp((dSq - a * a - b * b) / (2f * a * b * square), -1f, 1f));
        bend = Mathf.Clamp(bend, 0f, 2.70526f);
        Quaternion loLocal = Quaternion.AngleAxis((bend - restBend) * 57.29578f, hingeUp) * restRel;
        // the hand's place from the shoulder, and the elbow's way off that line, in the upper arm's space
        Vector3 reachLocal = alongUp * a + loLocal * alongLo * b;
        Vector3 bendLocal = Vector3.ProjectOnPlane(-perp, reachLocal);
        if (bendLocal.sqrMagnitude < 1e-08f)
        {
            bendLocal = Vector3.ProjectOnPlane(alongUp, reachLocal);
        }
        Vector3 t = toT / d;
        Vector3 p = Vector3.ProjectOnPlane(pole, t);
        // how clear the pole's way is (0.5..1): how fast the swing may come round
        float clear = Mathf.Clamp(p.magnitude * 2f, 0.5f, 1f);
        if (p.sqrMagnitude < 1e-06f)
        {
            p = Vector3.ProjectOnPlane(lo.position - s, t);
        }
        float follow = 0f;
        if (handTurns && p.sqrMagnitude >= 1e-10f)
        {
            // a nearly straight arm (under 10 degrees, easing out by 50) turns its elbow with the hand
            follow = 1f - Mathf.SmoothStep(0f, 1f, (bend * 57.29578f - 10f) / 40f);
            Vector3 handHinge = handTo * Quaternion.Inverse(handRest) * (Quaternion.Inverse(restRel) * hingeUp);
            Vector3 n = Vector3.ProjectOnPlane(handHinge, t);
            if (n.sqrMagnitude > 1e-06f)
            {
                n = n.normalized;
                float round = Vector3.SignedAngle(p, Vector3.Cross(t, n), t);
                if (swing != null)
                {
                    if (swing.known)
                    {
                        round = swing.round + Mathf.DeltaAngle(swing.round, round);
                    }
                    if (round > 250f)
                    {
                        round -= 360f;
                    }
                    else if (round < -250f)
                    {
                        round += 360f;
                    }
                    swing.round = round;
                    swing.known = true;
                }
                p = Quaternion.AngleAxis(follow * round, t) * p;
            }
        }
        if (p.sqrMagnitude < 1e-10f)
        {
            return;
        }
        if (reachLocal.sqrMagnitude < 1e-12f)
        {
            return;
        }
        if (swing != null && eased > 0f)
        {
            float most = clear * 720f;
            most = (most + (1500f - most) * Mathf.Clamp01(follow)) * eased;
            p = swing.Eased(p, t, most);
        }
        Quaternion upTo = Quaternion.LookRotation(t, p) * Quaternion.Inverse(Quaternion.LookRotation(reachLocal, bendLocal));
        up.rotation = Quaternion.Slerp(up.rotation, upTo, w);
        lo.rotation = Quaternion.Slerp(lo.rotation, up.rotation * loLocal, w);
        // all the way there and still a hair off (the bones not quite as their bind pose): the last of it
        Vector3 reached = end.position - s;
        if (w > 0.999f && reached.sqrMagnitude > 1e-12f && dSq > 1e-12f && Vector3.Angle(reached, toT) < 3f)
        {
            up.rotation = Quaternion.FromToRotation(reached, toT) * up.rotation;
        }
    }

    // A plain two-bone arm (or leg) reaching for target, the elbow out to side, back and down, by w.
    internal static void Reach(Transform up, Transform lo, Transform end, Vector3 target, Vector3 side, Vector3 back, float w)
    {
        if (up == null || lo == null || end == null)
        {
            return;
        }
        Vector3 upPos = up.position;
        float a = (lo.position - upPos).magnitude;
        float b = (end.position - lo.position).magnitude;
        Vector3 toTarget = target - upPos;
        float dist = toTarget.magnitude;
        float reach = 0.01f;
        if (dist >= 0.01f)
        {
            reach = Mathf.Min(dist, (a + b) * 0.999f);
        }
        Vector3 dir = toTarget.normalized;
        Vector3 bend = Vector3.ProjectOnPlane(side * 0.5f + back * 0.6f + Vector3.down * 0.6f, dir);
        bend = bend.sqrMagnitude > 1e-06f ? bend.normalized : Vector3.down;
        float along = (a * a - b * b + reach * reach) / (reach + reach);
        float h = Mathf.Sqrt(Mathf.Max(a * a - along * along, 0f));
        Quaternion upRot = up.rotation;
        Vector3 elbow = upPos + dir * along + bend * h;
        Quaternion turnUp = Quaternion.FromToRotation(lo.position - upPos, elbow - upPos);
        up.rotation = Quaternion.Slerp(upRot, turnUp * upRot, w);
        Quaternion loRot = lo.rotation;
        Vector3 endAt = end.position;
        Vector3 loAt = lo.position;
        Quaternion turnLo = Quaternion.FromToRotation(endAt - loAt, upPos + dir * reach - loAt);
        lo.rotation = Quaternion.Slerp(loRot, turnLo * loRot, w);
    }
}
