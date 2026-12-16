// ORIGINAL PROJECT ATTRIBUTION
// Please preserve the original developer credits and attribution.
// This project contains substantial restoration, development,
// optimization, and implementation work by the credited developer.
// Future modifications and contributions should retain existing
// attribution and acknowledge the original work.

// Restored for the rebuilt project from the shipped build's metadata (no method bodies survived).
// A monster on its legs crouching (the newer build's): with the head lower over its floor than its eyes
// stand, the body goes down with it. Its legs fold first, as far as they go (CrouchMost of its eye
// height): the knees bend the way they bend and the feet stay where its moves put them (Fold, Reach).
// Lower than that it hunches over (Hunch: the spine bent forward, the head still looking where it
// looked). Your own goes by your feet (MonsterPlayer.FeetNow: the stick's crouch lowers you over them),
// another player's by the floor under their head.
using UnityEngine;

public partial class MonsterAvatar
{
    private Transform spine;
    private Transform thighL;
    private Transform shinL;
    private Transform footL;
    private Transform thighR;
    private Transform shinR;
    private Transform footR;
    // The spine as its moves (or its rest) have it this frame, and as it was left bent last frame.
    private Quaternion spineWas = Quaternion.identity;
    private Quaternion spineBent = Quaternion.identity;
    private bool spineSet;
    private bool crouchKnown;
    // How far down its eyes are wanted (m), eased.
    private float standing;
    // From its spine up to its eyes (m, at its own size): what a hunch swings down.
    private float spineToEyes;

    // The furthest it hunches over (degrees).
    private const float HunchMost = 65f;
    // A head this little lower over the floor (of its eye height) is still standing...
    private const float CrouchFrom = 0.05f;
    // ...and it goes down no lower than this much of it.
    private const float CrouchLowest = 0.8f;
    // A crouch hunches it over this much as well, however far down it is (degrees, all the way down).
    private const float CrouchLean = 12f;

    // The most its legs fold its eyes down by (of its eye height; 0: no legs to fold).
    public float CrouchMost { get; private set; }

    // How far its legs are folded now (0 standing, 1 as far as they go).
    public float Crouched { get; private set; }

    // How far it's hunched over now (0 upright, 1 as far as it goes).
    public float Hunched { get; private set; }

    // Its legs and spine, and how far they let it crouch (from the bones, at its own size).
    private void CrouchBones()
    {
        spine = Bone("spine");
        thighL = Bone("thigh_L");
        shinL = Bone("shin_L");
        footL = Bone("foot_L");
        thighR = Bone("thigh_R");
        shinR = Bone("shin_R");
        footR = Bone("foot_R");
        float legs = 0f;
        if (thighL != null && shinL != null && footL != null)
        {
            legs = (shinL.position - thighL.position).magnitude + (footL.position - shinL.position).magnitude;
        }
        else if (thighR != null && shinR != null && footR != null)
        {
            legs = (shinR.position - thighR.position).magnitude + (footR.position - shinR.position).magnitude;
        }
        float eye = Mathf.Max(entry.eyeHeight, 0.05f);
        // a leg folded to about half its length: further and the knees are at the chin
        CrouchMost = legs > 0f ? Mathf.Clamp(0.5f * legs / eye, 0.12f, 0.55f) : 0f;
        spineToEyes = spine != null ? Mathf.Max(EyesNow().y - spine.position.y, 0.05f) : eye * 0.4f;
    }

    // Where its eyes are now (between them; else its skull, else your head).
    private Vector3 EyesNow()
    {
        if (eyeL != null && eyeR != null) return (eyeL.position + eyeR.position) * 0.5f;
        if (skull != null) return skull.position;
        return head != null ? head.position : transform.position;
    }

    // Your own on its legs: where its feet are (MonsterPlayer's, crouched or not); else where it stands.
    private static float FeetOf(Transform standsOn)
    {
        MonsterPlayer you = MonsterPlayer.Local;
        if (you != null && you.transform == standsOn) return you.FeetNow;
        return standsOn.position.y;
    }

    // How far its body goes down for a crouch (m: its legs' share), the head this high over its floor.
    private float CrouchDown(float headOver, float dt)
    {
        if (entry == null || !entry.legs || entry.hangs || entry.onArms)
        {
            standing = 0f;
            Crouched = 0f;
            return 0f;
        }
        float stand = Mathf.Max(entry.eyeHeight * sizeBy, 0.05f);
        float down = stand - headOver;
        if (down < stand * CrouchFrom) down = 0f;
        down = Mathf.Min(down, stand * CrouchLowest);
        if (!crouchKnown || !placed)
        {
            standing = down;
            crouchKnown = true;
        }
        else
        {
            // your own keeps right up with your view; another's is eased over the network's jitter
            standing += (down - standing) * Mathf.Clamp01(1f - Mathf.Exp(dt * (firstPerson ? -30f : -10f)));
        }
        float legsMost = CrouchMost * stand;
        float legs = Mathf.Min(standing, legsMost);
        Crouched = legsMost > 0.0001f ? legs / legsMost : 0f;
        return legs;
    }

    // The crouch put on the body (already lowered by legs, m): the feet back up where they were, the
    // knees bent for it, and hunched over for whatever's left.
    private void Crouching(float legs)
    {
        float rest = Mathf.Max(standing - legs, 0f);
        float reach = Mathf.Max(spineToEyes * sizeBy, 0.05f);
        float angle = rest > 0f ? Mathf.Acos(Mathf.Clamp(1f - rest / reach, -1f, 1f)) * Mathf.Rad2Deg : 0f;
        angle = Mathf.Min(angle + Crouched * CrouchLean, HunchMost);
        Hunch(angle, true);
        if (legs > 0.0005f)
        {
            if (footL != null) Fold(thighL, shinL, footL, footL.position.y + legs);
            if (footR != null) Fold(thighR, shinR, footR, footR.position.y + legs);
        }
    }

    // Its spine bent forward by angle (degrees, about its own right) on what its moves have it doing;
    // only: just the spine, its head left looking as it was. How far that brings its eyes down (m).
    private float Hunch(float angle, bool only)
    {
        if (spine == null)
        {
            Hunched = 0f;
            return 0f;
        }
        // last frame's bend still on it (its moves don't turn the spine): off it first
        if (spineSet && spine.localRotation == spineBent)
        {
            spine.localRotation = spineWas;
        }
        spineWas = spine.localRotation;
        spineSet = true;
        Hunched = Mathf.Clamp01(angle / HunchMost);
        if (angle <= 0.01f)
        {
            spineBent = spine.localRotation;
            return 0f;
        }
        Quaternion skullAt = skull != null ? skull.rotation : Quaternion.identity;
        float eyesWas = EyesNow().y;
        spine.rotation = Quaternion.AngleAxis(angle, transform.right) * spine.rotation;
        spineBent = spine.localRotation;
        if (only && skull != null)
        {
            skull.rotation = skullAt;
        }
        return Mathf.Max(eyesWas - EyesNow().y, 0f);
    }

    // The knee bent (the way it already bends; else forward) so the foot comes up to floor (world
    // height), the foot kept as it was turned. How far it came up (m).
    private float Fold(Transform thigh, Transform shin, Transform foot, float floor)
    {
        if (thigh == null || shin == null || foot == null) return 0f;
        float up = floor - foot.position.y;
        if (up <= 0.0005f) return 0f;
        Vector3 hip = thigh.position;
        Vector3 forward = Vector3.ProjectOnPlane(shin.position - hip, foot.position - hip);
        if (forward.sqrMagnitude < 1e-6f) forward = transform.forward;
        Quaternion footTurn = foot.rotation;
        Reach(thigh, shin, foot, foot.position + Vector3.up * up, forward);
        foot.rotation = footTurn;
        return up;
    }

    // A leg reaching its foot to target, the knee out toward forward (two bones: thigh and shin; as near
    // as they reach, straight short of it).
    private static void Reach(Transform thigh, Transform shin, Transform foot, Vector3 target, Vector3 forward)
    {
        if (thigh == null || shin == null || foot == null) return;
        Vector3 hip = thigh.position;
        float a = (shin.position - hip).magnitude;
        float b = (foot.position - shin.position).magnitude;
        Vector3 to = target - hip;
        float d = to.magnitude;
        if (a < 1e-4f || b < 1e-4f || d < 1e-4f) return;
        d = Mathf.Clamp(d, Mathf.Abs(a - b) + 0.001f, (a + b) * 0.999f);
        Vector3 dir = to / to.magnitude;
        Vector3 bend = Vector3.ProjectOnPlane(forward, dir);
        if (bend.sqrMagnitude < 1e-8f) return;
        bend.Normalize();
        float along = (a * a - b * b + d * d) / (2f * d);
        float h = Mathf.Sqrt(Mathf.Max(a * a - along * along, 0f));
        Vector3 knee = hip + dir * along + bend * h;
        thigh.rotation = Quaternion.FromToRotation(shin.position - hip, knee - hip) * thigh.rotation;
        shin.rotation = Quaternion.FromToRotation(foot.position - shin.position, hip + dir * d - shin.position) * shin.rotation;
    }
}
