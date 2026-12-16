// ORIGINAL PROJECT ATTRIBUTION
// Please preserve the original developer credits and attribution.
// This project contains substantial restoration, development,
// optimization, and implementation work by the credited developer.
// Future modifications and contributions should retain existing
// attribution and acknowledge the original work.

// How your pose goes out (the shipped build's): Fusion runs your ticks in bursts (none one frame, two the
// next), so copying the rig as it is at each tick sends the same pose twice and then a jump, and the
// others see you stutter. The rig's pose is kept every frame (LateUpdate, after everything that moves
// it), and each tick sends the pose at the tick's own time, a frame back so it's always one we have:
// evenly spaced poses, smooth on everyone else's headset (GillaPoseSmoothing plays them back there).
// PoseAtTickTime off sends the rig as it is, as the older version did.
using System;
using Fusion;
using UnityEngine;

public partial class NetworkApe
{
    private const int RigPosesKept = 12;
    // Two kept poses further apart than this are a teleport, not a move: never drawn between.
    private const float RigJump = 1.5f;
    // Held by someone who no longer says so (or who's gone) this long, you're let go (s).
    private const float HoldLostAfter = 2f;

    private struct RigPose
    {
        public float t;
        public Vector3 head;
        public Vector3 left;
        public Vector3 right;
        public Quaternion headRot;
        public Quaternion leftRot;
        public Quaternion rightRot;
    }

    private void LateUpdate()
    {
        if (!Live || !Object.HasStateAuthority) return;
        NetworkBootstrap rig = NetworkBootstrap.Instance;
        if (rig == null || rig.head == null || rig.leftHand == null || rig.rightHand == null) return;
        Action before = BeforeRigPose;
        if (before != null)
        {
            try { before(); }
            catch (Exception e) { Debug.LogException(e); }
        }
        RigPose p;
        p.t = Time.time;
        rig.head.GetPositionAndRotation(out p.head, out p.headRot);
        rig.leftHand.GetPositionAndRotation(out p.left, out p.leftRot);
        rig.rightHand.GetPositionAndRotation(out p.right, out p.rightRot);
        rigPoseLast = (rigPoseLast + 1) % RigPosesKept;
        rigPoses[rigPoseLast] = p;
        if (rigPoseCount < RigPosesKept) rigPoseCount++;
        // where this frame's ticks fall: the next tick is (1 - alpha) of a tick after now
        float dt = Time.deltaTime;
        if (dt > 0f) lookBack = Mathf.Clamp(Mathf.Lerp(lookBack, dt, 0.1f), 0.004f, 0.05f);
        anchorTime = Time.time;
        anchorAlpha = Mathf.Clamp01(Runner.LocalAlpha);
        anchorKnown = true;
        tickInFrame = 0;
    }

    // The rig's pose at time t (between the two kept around it; the nearest one past either end).
    private bool RigAt(float t, out RigPose at)
    {
        at = default(RigPose);
        if (rigPoseCount <= 0 || rigPoseLast < 0) return false;
        RigPose newer = rigPoses[rigPoseLast];
        if (t >= newer.t || rigPoseCount == 1)
        {
            at = newer;
            return true;
        }
        for (int k = 1; k < rigPoseCount; k++)
        {
            int i = ((rigPoseLast - k) % RigPosesKept + RigPosesKept) % RigPosesKept;
            RigPose older = rigPoses[i];
            if (t >= older.t)
            {
                float span = newer.t - older.t;
                if (span <= 1e-5f || (newer.head - older.head).sqrMagnitude > RigJump * RigJump)
                {
                    at = newer;
                    return true;
                }
                float f = Mathf.Clamp01((t - older.t) / span);
                at.t = t;
                at.head = Vector3.LerpUnclamped(older.head, newer.head, f);
                at.left = Vector3.LerpUnclamped(older.left, newer.left, f);
                at.right = Vector3.LerpUnclamped(older.right, newer.right, f);
                at.headRot = Quaternion.Slerp(older.headRot, newer.headRot, f);
                at.leftRot = Quaternion.Slerp(older.leftRot, newer.leftRot, f);
                at.rightRot = Quaternion.Slerp(older.rightRot, newer.rightRot, f);
                return true;
            }
            newer = older;
        }
        at = newer;   // older than all we kept
        return true;
    }

    // Where the rig goes out this tick: its pose at the tick's time, a frame back (the newest kept is the
    // last frame's), or the rig as it is.
    private void PoseThisTick(NetworkBootstrap rig)
    {
        tickInFrame++;
        RigPose p;
        if (PoseAtTickTime && anchorKnown && Runner != null)
        {
            float tickTime = anchorTime + (tickInFrame - anchorAlpha) * Runner.DeltaTime;
            if (RigAt(tickTime - lookBack, out p) && Real(p.head) && Real(p.left) && Real(p.right))
            {
                head.SetPositionAndRotation(p.head, p.headRot);
                leftHand.SetPositionAndRotation(p.left, p.leftRot);
                rightHand.SetPositionAndRotation(p.right, p.rightRot);
                return;
            }
        }
        head.SetPositionAndRotation(rig.head.position, rig.head.rotation);
        leftHand.SetPositionAndRotation(rig.leftHand.position, rig.leftHand.rotation);
        rightHand.SetPositionAndRotation(rig.rightHand.position, rig.rightHand.rotation);
    }

    // Kept poses would draw a teleport as a slide: forget them (respawn, a portal).
    public void ForgetRigPoses()
    {
        rigPoseCount = 0;
        rigPoseLast = -1;
        anchorKnown = false;
    }

    private static void TellAfterLocalTick()
    {
        Action after = AfterLocalTick;
        if (after == null) return;
        try { after(); }
        catch (Exception e) { Debug.LogException(e); }
    }

    // Yours: held by someone who's gone, or who no longer says they hold you, for a while: let go.
    private void HeldWatch(float dt)
    {
        KillCam cam = KillCam.Local;
        if (cam == null || cam.HeldBy == null || Holder == PlayerRef.None)
        {
            holdLostFor = 0f;
            return;
        }
        NetworkApe by = Find(Holder);
        bool still;
        if (by == null)
        {
            still = false;
        }
        else
        {
            PlayerRef l = by.HoldsLeft;
            PlayerRef r = by.HoldsRight;
            // nothing said either way (they don't say what they hold): they still do
            still = (l.IsNone && r.IsNone) || l == ownerRef || r == ownerRef;
        }
        if (still)
        {
            holdLostFor = 0f;
            return;
        }
        holdLostFor += dt;
        if (holdLostFor < HoldLostAfter) return;
        holdLostFor = 0f;
        Debug.Log("[Network] whoever held you isn't any more: let go");
        Holder = PlayerRef.None;
        cam.EndHeld(cam.head != null ? cam.head.position : head.position, Vector3.zero);
    }

    // Who you hold in each hand (a monster's grip), for them to know they still are held.
    private void SendHolds()
    {
        MonsterPlayer m = MonsterPlayer.Local;
        PlayerRef l = PlayerRef.None;
        PlayerRef r = PlayerRef.None;
        if (m != null && MonsterPlayer.IsMonster)
        {
            l = m.HeldIn(false);
            r = m.HeldIn(true);
        }
        if (HoldsLeft != l) HoldsLeft = l;
        if (HoldsRight != r) HoldsRight = r;
    }
}
