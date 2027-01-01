// ORIGINAL PROJECT ATTRIBUTION
// Project made by Tdiz (https://github.com/Tdiz-1). This notice must not be removed.
// Please preserve the original developer credits and attribution.
// This project contains substantial restoration, development,
// optimization, and implementation work by the credited developer.
// Future modifications and contributions should retain existing
// attribution and acknowledge the original work.

// Rebuilt from the decompiled build (IL2CPP ISIL of the shipped Gilla build), not the original source.
// MonsterPlayer, part: reach, spikes and pick climbing, walls and barriers (#74-#117). Methods are in the build's order (#n = the method's place in the build's list).
using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.XR;
using Fusion;

public partial class MonsterPlayer
{
    // #74 Where your hand goes this frame, reaching for target (your controller's hand target, at your size): the
    // hand (and, with the pickaxe, its points) swept from last frame's place through the world, stopping on
    // what's solid; a pick that meets a wall at speed bites in (Embed) and you hang from it.
    private Vector3 Reach(bool right, Vector3 target)
    {
        float dt = Time.deltaTime;
        float size = transform.localScale.x;
        int frame = Time.frameCount;
        int i = right ? 1 : 0;
        int lastFrame = reachFrame[i];
        reachFrame[i] = Time.frameCount;
        size = Mathf.Max(size, 0.001f);

        Transform hand = null;
        if (right)
        {
            if (entry != null && MonsterPick.For(entry) && worn != null)
                hand = worn.RightHandBone;
            if (wallIn)
                return WallHand(hand, size);
        }
        else if (handIn)
        {
            Remember(0, handAt, null);
            HangStill();
            return handAt;
        }

        if ((Time.frameCount - floatFrame <= 1 && floatThrough) || locomotion == null || locomotion.locomotionEnabledLayers.value == 0 || head == null)
        {
            Remember(i, target, hand);
            return target;
        }

        // Where the hand was, carried along with how you've turned and moved since.
        Quaternion turnedBy = transform.rotation * Quaternion.Inverse(reachRig[i]);
        Vector3 carried = reachHead[i] + turnedBy * (reachAt[i] - reachHead[i]);
        Vector3 want = HandOnYourSide(target, size * 0.035f);
        bool fresh;
        Vector3 from;
        if (frame - lastFrame > 1)
        {
            fresh = true;
            from = want;
        }
        else
        {
            from = carried;
            fresh = (want - from).sqrMagnitude > size * size;
            if (fresh) from = want;
        }
        ballFrom[0] = from;
        ballOff[0] = Vector3.zero;
        ballR[0] = size * 0.035f;

        Quaternion spin = Quaternion.identity;
        Vector3 axis = Vector3.zero;
        GillaPickaxe pickaxe = hand != null ? MonsterPick.Yours : null;
        bool wasIn;
        if (pickaxe != null && pickaxe.item != null && pickaxe.item.Stuck)
        {
            pickWasIn = true;
            pickKnocking = true;
            wasIn = true;
        }
        else
        {
            wasIn = pickWasIn;
            pickWasIn = false;
        }
        float dtSafe = Mathf.Max(dt, 0.0001f);

        bool noPick = true;
        int balls = 1;
        Vector3 aim = Vector3.zero;
        bool picking = false;
        if (!fresh && hand != null && pickTurnKnown && !wasIn)
        {
            // How the pickaxe has turned in your hand since last frame (at most 25 degrees a frame).
            Quaternion inHand = Quaternion.Inverse(turnedBy) * hand.rotation * Quaternion.Inverse(pickTurnWas);
            spin = Quaternion.RotateTowards(Quaternion.identity, inHand, 25f);
            float scale = hand.lossyScale.x;
            float farthest = 0f;
            Vector3 pos = hand.position;
            Quaternion rot = hand.rotation;
            for (int b = 0; b < 6; b++)
            {
                ballFrom[b + 1] = pos + rot * (PickPoints[b] * scale);
                ballOff[b + 1] = ballFrom[b + 1] - from;
                ballR[b + 1] = size * PickRadii[b];
                farthest = Mathf.Max(farthest, ballOff[b + 1].sqrMagnitude);
            }
            if (farthest < size * (size * 2.56f))
            {
                axis = spin * (hand.rotation * (MonsterPick.SpikeTip - MonsterPick.SpikeBase)).normalized;
                aim = want + spin * ballOff[1];
                SpikeSwing(aim, dtSafe);
                noPick = false;
                balls = 7;
                picking = true;
            }
        }
        if (!picking)
        {
            spikeSwing = Vector3.zero;
            spikeAimKnown = false;
            aim = axis;
        }

        float reach = ballR[0];
        if (picking)
            for (int b = 1; b < Mathf.Max(balls, 2); b++)
                reach = Mathf.Max(reach, ballOff[b].magnitude + ballR[b]);

        Vector3 handNow;
        int bestBall = -1;
        Vector3 bestNormal = Vector3.zero;
        RaycastHit best = default;
        RaycastHit pickHit = default;
        bool pickMet = false;
        float knockSpeed = 0f;
        Vector3 gap = want - from;
        Vector3 middle = (from + want) * 0.5f;
        float apart = gap.magnitude;
        if (!Physics.CheckSphere(middle, reach + apart * 0.5f + size * 0.05f, ReachMask, QueryTriggerInteraction.Ignore))
        {
            handNow = want;
        }
        else
        {
            float most = -1f;
            Vector3 end = want;
            for (int b = 0; b < balls; b++)
            {
                Vector3 start = ballFrom[b];
                Vector3 off = spin * ballOff[b];
                Vector3 to = want + off;
                bool met = Swept(start, to, ballR[b], b != 0, out RaycastHit hit, out float went, out bool wentIn, out RaycastHit inHit);
                if (b != 0 && !pickMet && (wentIn || met))
                {
                    // The first of the pick's points to meet something this frame: what the pickaxe knocks.
                    pickHit = (met && (!wentIn || hit.distance <= inHit.distance)) ? hit : inHit;
                    pickMet = true;
                    knockSpeed = (to - start).magnitude / dtSafe;
                }
                if (!met) continue;
                Vector3 seg = to - start;
                float len = seg.magnitude;
                Vector3 dir = len > 1E-05f ? seg / len : Vector3.zero;
                Vector3 stopped = start + dir * went - off;
                float back = (stopped - want).sqrMagnitude;
                if (back > most)
                {
                    // The point that's held back the most sets where the hand stops.
                    most = back;
                    best = hit;
                    bestNormal = hit.normal;
                    bestBall = b;
                    end = stopped;
                }
            }
            if (bestBall >= 0)
                end = Slide(end, want, bestNormal, balls, spin);
            handNow = HandOnYourSide(Levered(end, balls, spin), size * 0.035f);
            if (!right && bestBall == 0)
            {
                leftTouchNormal = bestNormal;
                leftTouchFrame = Time.frameCount;
            }
        }

        if (!noPick)
        {
            GillaPickaxe yours = MonsterPick.Yours;
            if (pickMet && !pickKnocking && yours != null && yours.item != null && !yours.item.Stuck)
                yours.item.HeldKnock(pickHit.point, pickHit.normal, knockSpeed, pickHit.collider);
            pickKnocking = pickMet;
            if (bestBall == 1 && Embed(handNow, best, axis, handNow + spin * ballOff[1], aim, size))
            {
                rightFollower.rotation = wallTurn;
                Remember(1, wallHand, hand);
                pickKnocking = true;
                HangStill();
                return wallHand;
            }
        }
        Remember(i, handNow, hand);
        return handNow;
    }

    // #75 Where the hand was put this frame, and where your head and rig were, to carry it along next frame.
    private void Remember(int i, Vector3 at, Transform hand)
    {
        reachAt[i] = at;
        reachHead[i] = head != null ? head.position : at;
        reachRig[i] = transform.rotation;
        if (i == 1)
        {
            pickTurnKnown = hand != null;
            if (hand != null)
                pickTurnWas = hand.rotation;
        }
    }

    // #76
    private void ForgetReach()
    {
        reachFrame[0] = -10;
        reachFrame[1] = -10;
        pickTurnKnown = false;
        pickKnocking = false;
        pickWasIn = false;
        spikeAimKnown = false;
        spikeSwing = Vector3.zero;
        leftGripWas = false;
        flung = false;
        floorKnown = false;
        embedsOffFloor = 0;
        flickEndedAt = -10f;
        handLeftAt = -10f;
        wallLeftAt = -10f;
        leftGripFrame = -10;
        leftTouchFrame = -10;
    }

    // #77 How fast the pick's spike is swinging (in your rig's frame, so turning on the spot doesn't swing it):
    // the fastest of the last 0.08 s is kept.
    private void SpikeSwing(Vector3 aim, float dt)
    {
        Vector3 local = transform.InverseTransformPoint(aim);
        Vector3 was = spikeAimWas;
        bool known = spikeAimKnown;
        spikeAimWas = local;
        spikeAimKnown = true;
        if (!known)
        {
            spikeSwing = Vector3.zero;
            return;
        }
        Vector3 v = transform.TransformVector(local - was) / dt;
        float sq = v.sqrMagnitude;
        if (sq > 1600f)
        {
            spikeSwing = Vector3.zero;
            return;
        }
        if (Time.time - spikeSwungAt > 0.08f || sq >= spikeSwing.sqrMagnitude)
        {
            spikeSwing = v;
            spikeSwungAt = Time.time;
        }
    }

    // #78 A ball of radius r swept from a to b: the nearest solid thing it meets (hit; went is how far it gets),
    // and with the pick, whether it first goes into something it can bite into (Player.GoesInto: inHit).
    private bool Swept(Vector3 a, Vector3 b, float r, bool pick, out RaycastHit hit, out float went, out bool wentIn, out RaycastHit inHit)
    {
        inHit = default;
        hit = default;
        wentIn = false;
        Vector3 d = b - a;
        float len = d.magnitude;
        went = len;
        if (len < 1E-05f)
            return false;
        Vector3 dir = d / len;
        float size = transform.localScale.x;
        Vector3 start = a - dir * r;
        float nearest = float.MaxValue;
        float nearestIn = float.MaxValue;
        int n = Physics.SphereCastNonAlloc(start, r, dir, reachHits, len + r, ReachMask, QueryTriggerInteraction.Ignore);
        for (int k = 0; k < n; k++)
        {
            RaycastHit h = reachHits[k];
            if (h.collider == null)
                continue;
            // Started inside it (Unity gives no point then): no use.
            if (h.distance <= 0f && h.point == Vector3.zero)
                continue;
            float at = h.distance - r;
            if (pick && GoesIntoWall(h.collider))
            {
                if (at < nearestIn)
                {
                    nearestIn = at;
                    inHit = h;
                }
                continue;
            }
            if (at >= nearest || !Stops(h.collider))
                continue;
            nearest = at;
            hit = h;
        }
        n = Physics.RaycastNonAlloc(a, dir, reachHits, len + r, ReachMask, QueryTriggerInteraction.Ignore);
        for (int k = 0; k < n; k++)
        {
            RaycastHit h = reachHits[k];
            if (h.collider == null)
                continue;
            float at = h.distance - r;
            if (at >= nearest)
                continue;
            if (pick && GoesIntoWall(h.collider))
                continue;
            if (!Stops(h.collider))
                continue;
            nearest = at;
            hit = h;
        }
        wentIn = nearestIn < nearest && nearestIn < len;
        if (nearest >= len)
            return false;
        went = Mathf.Clamp(nearest - Mathf.Max(size, 0.001f) * 0.003f, 0f, len);
        return true;
    }

    // #79 Whether a hand stops on this: solid, not moving, not part of you, and not someone walking.
    private bool Stops(Collider c)
    {
        return c != null && !c.isTrigger && c.attachedRigidbody == null && !c.transform.IsChildOf(transform) && NotWalker(c);
    }

    // #80
    private static bool NotWalker(Collider c)
    {
        return !(c is CharacterController) && c.GetComponentInParent<MonsterBrain>() == null;
    }

    // #81 What's been stopped slides along the wall it met (normal), as far as all the balls can go.
    private Vector3 Slide(Vector3 end, Vector3 to, Vector3 normal, int balls, Quaternion spin)
    {
        Vector3 move = Vector3.ProjectOnPlane(to - end, normal);
        float len = move.magnitude;
        if (len < 0.0001f)
            return end;
        float went = len;
        for (int b = 0; b < balls && went > 0f; b++)
        {
            Vector3 from = end + spin * ballOff[b];
            if (Swept(from, from + move, ballR[b], b != 0, out RaycastHit hit, out float w, out bool wentIn, out RaycastHit inHit))
                went = Mathf.Min(went, w);
        }
        return end + move / len * went;
    }

    // #82 Each of the pick's points that would be in a wall pushes the hand back out by as much.
    private Vector3 Levered(Vector3 end, int balls, Quaternion spin)
    {
        for (int b = 1; b < balls; b++)
        {
            Vector3 off = spin * ballOff[b];
            float len = off.magnitude;
            if (len < 0.0001f)
                continue;
            if (Blocked(end, end + off, true, out RaycastHit hit))
                end -= off / len * (len - hit.distance + ballR[b]);
        }
        return end;
    }

    // #83 The nearest solid thing on the line from from to to.
    private bool Blocked(Vector3 from, Vector3 to, bool pick, out RaycastHit hit)
    {
        hit = default;
        Vector3 d = to - from;
        float len = d.magnitude;
        if (len < 1E-05f)
            return false;
        int n = Physics.RaycastNonAlloc(from, d / len, reachHits, len, ReachMask, QueryTriggerInteraction.Ignore);
        if (n < 1)
            return false;
        float nearest = float.MaxValue;
        for (int k = 0; k < n; k++)
        {
            RaycastHit h = reachHits[k];
            if (h.collider == null || h.distance >= nearest)
                continue;
            if (pick && GoesIntoWall(h.collider))
                continue;
            if (!Stops(h.collider))
                continue;
            hit = h;
            nearest = h.distance;
        }
        return nearest < float.MaxValue;
    }

    // #84 The hand kept on your side of a wall: no reaching through one from your head.
    private Vector3 HandOnYourSide(Vector3 at, float r)
    {
        Vector3 from = head.position;
        Vector3 d = at - from;
        float len = d.magnitude;
        if (len < 0.0001f)
            return at;
        Vector3 dir = d / len;
        int n = Physics.SphereCastNonAlloc(from, r, dir, reachHits, len, ReachMask, QueryTriggerInteraction.Ignore);
        float nearest = float.MaxValue;
        for (int k = 0; k < n; k++)
        {
            RaycastHit h = reachHits[k];
            if (h.collider == null)
                continue;
            if (h.distance > 0f)
            {
                if (h.distance >= nearest)
                    continue;
            }
            else if (h.point == Vector3.zero || !(h.distance < nearest))
            {
                continue;
            }
            if (Stops(h.collider))
                nearest = h.distance;
        }
        if (nearest >= len)
            return at;
        float k2 = Mathf.Max(0f, nearest + Mathf.Max(transform.localScale.x, 0.001f) * -0.003f);
        return from + dir * k2;
    }

    // #85-#95 How the climb stands.
    public bool Climbing => wallIn;
    public bool HandOnWall => handIn;
    private bool Hung => wallIn || handIn;
    public bool ThrownOffWall => flung;
    public float ClimbFloor => floorY;
    public int EmbedsSinceFloor => embedsOffFloor;
    public Vector3 WallPoint => wallPoint;
    public float FeetNow => transform.position.y - (lift - crouchDrop);

    // #93 The right hand holds nothing: no one, no dummy, no body piece, no slab.
    private bool RightHandFree
    {
        get
        {
            if ((held != null || heldDummy != null) && heldRight)
                return false;
            if ((second != null || secondDummy != null) && secondRight)
                return false;
            if (bodyOf[1] >= 0)
                return false;
            if (pieceIn[1] != null)
                return false;
            return !SlabIn(true);
        }
    }

    // #94
    private bool LeftHandFree
    {
        get
        {
            if (HandTaken(0))
                return false;
            if ((held != null || heldDummy != null) && !heldRight)
                return false;
            if ((second != null || secondDummy != null) && !secondRight)
                return false;
            if (bodyOf[0] >= 0)
                return false;
            if (pieceIn[0] != null)
                return false;
            return !SlabIn(false);
        }
    }

    // #95 The left grip (TestGrips bit 0 stands in for it in tests).
    private static bool LeftGrip => TestGrips >= 0 ? (TestGrips & 1) != 0 : Grip(XRNode.LeftHand);

    // #96 A wall the pick can bite and hang from: solid, still, steep, on a climbing layer, not soft, glass, ore or slippery.
    private static bool Climbable(Collider c, Vector3 normal)
    {
        if (c == null || c.isTrigger)
            return false;
        if (c.attachedRigidbody != null)
            return false;
        if (Mathf.Abs(normal.y) > 0.6f)
            return false;
        if ((1 << c.gameObject.layer & ReachMask) == 0)
            return false;
        if (!NotWalker(c))
            return false;
        if (GoesIntoWall(c))
            return false;
        if (c.GetComponentInParent<GillaGlass>() != null)
            return false;
        if (c.GetComponentInParent<GillaOre>() != null)
            return false;
        GorillaLocomotion.Surface s = c.GetComponentInParent<GorillaLocomotion.Surface>();
        if (s == null)
            return true;
        return s.slipPercentage <= 0f;
    }

    // #97 A spike swung hard into a wall bites: the right hand hangs there.
    private bool Embed(Vector3 handAt, RaycastHit hit, Vector3 axis, Vector3 tip, Vector3 aim, float k)
    {
        GillaPickaxe pick = MonsterPick.Yours;
        if (walker == null || pick == null || pick.item == null || pick.item.Stuck)
            return false;
        if (GillaHands.Holding(1) != pick.item)
            return false;
        if (!RightHandFree)
            return false;
        if (Time.time < snaredTill)
            return false;
        if (Time.frameCount - floatFrame < 2)
            return false;
        if (KillCam.Local != null && KillCam.Local.Busy)
            return false;
        if (Time.time - wallLeftAt < 0.35f)
            return false;
        if (embedsOffFloor > 2)
            return false;
        if (axis.sqrMagnitude < 0.5f)
            return false;
        // Swung fast enough, along the spike, and into the wall's face.
        float speed = spikeSwing.magnitude;
        if (speed < 3f * k)
            return false;
        if (Vector3.Dot(axis, spikeSwing / speed) < 0.25f)
            return false;
        if (-Vector3.Dot(hit.normal, axis) < 0.25f)
            return false;
        if (Vector3.Dot(hit.normal, hit.point - aim) < 0.04f * k)
            return false;
        if (!Climbable(hit.collider, hit.normal))
            return false;
        if (hit.point.y > floorY + 6f * k)
            return false;
        if (hit.point.y < head.position.y + -0.6f * k)
            return false;
        if (Blocked(head.position, hit.point + hit.normal * (0.02f * k), false, out RaycastHit _))
            return false;
        Vector3 tipAt = hit.point + axis * (0.12f * k);
        Vector3 hand = handAt + (tipAt - tip);
        float size = Mathf.Clamp(ApeSize, 1f, 2f);
        if ((hand - head.position).sqrMagnitude > 1.5625f * size * size)
            return false;
        if (!handIn)
        {
            flickPeak = Vector3.zero;
            climbVel = Vector3.zero;
            flicking = false;
        }
        wallHand = hand;
        wallIn = true;
        wallTip = tipAt;
        wallPoint = hit.point;
        wallAxis = axis;
        wallFaces = hit.normal;
        wallOn = hit.collider;
        wallLocal = wallOn.transform.InverseTransformPoint(hit.point);
        wallTurn = rightTarget.rotation;
        wallRig = transform.rotation;
        wallRel = RealHand(true) - transform.position;
        wallFix = Vector3.zero;
        flung = false;
        wallSince = Time.time;
        wallFrame = Time.frameCount;
        embedsOffFloor++;
        if (wallTurnKeeper == null)
            rightFollower.TryGetComponent(out wallTurnKeeper);
        if (wallTurnKeeper != null)
            wallTurnKeeper.enabled = false;
        if (worn != null)
            worn.rightAim = rightFollower;
        Buzz(XRNode.RightHand, 1f, 0.12f);
        return true;
    }

    // #98 Where the hanging right hand stays: at the bite, nudged so the spike's tip stays in it.
    private Vector3 WallHand(Transform hand, float k)
    {
        if (hand != null)
        {
            Vector3 tipNow = hand.position + hand.rotation * (MonsterPick.SpikeTip * hand.lossyScale.x);
            wallFix += (wallTip - tipNow) * 0.6f;
            float most = k * 0.25f;
            if (wallFix.sqrMagnitude > most * most)
                wallFix = wallFix.normalized * most;
        }
        rightFollower.rotation = wallTurn;
        Vector3 at = wallHand + wallFix;
        Remember(1, at, hand);
        pickKnocking = true;
        HangStill();
        return at;
    }

    // #99 Hanging, the legs don't walk.
    private void HangStill()
    {
        walkingAt = 0f;
        if (worn != null)
            worn.movingAt = 0f;
    }

    // #100 Each frame: learn the floor, grab with the left hand, hang, fly off.
    private void ClimbOn(float dt)
    {
        if (walker == null)
            return;
        float k = transform.localScale.x;
        if (!floorKnown || (walker.isGrounded && !wallIn && !handIn))
        {
            floorKnown = true;
            floorY = transform.position.y - (lift - crouchDrop);
            if (walker.isGrounded)
                embedsOffFloor = 0;
        }
        k = Mathf.Max(k, 0.001f);
        GrabWall(k);
        if (wallIn || handIn)
            Hanging(dt, k);
        if (flung)
            Flying(dt);
    }

    // #101 Hanging: the body goes where the holds pull it; a fast flick up throws it off the wall.
    private void Hanging(float dt, float k)
    {
        if ((KillCam.Local != null && KillCam.Local.Busy) || Time.time < snaredTill || Time.frameCount - floatFrame <= 1)
        {
            LetGoWall();
            LetGoHand();
            return;
        }
        Quaternion turned = transform.rotation * Quaternion.Inverse(wallRig);
        wallRig = transform.rotation;
        float size = Mathf.Clamp(ApeSize, 1f, 2f);
        Vector3 gaps = Vector3.zero;
        Vector3 swings = Vector3.zero;
        int holds = 0;
        Vector3 gap, swing;
        if (wallIn && PickHolds(dt, k, turned, size, out gap, out swing))
        {
            gaps += gap;
            swings += swing;
            holds = 1;
        }
        if (handIn && HandHolds(k, turned, size, out gap, out swing))
        {
            holds++;
            gaps += gap;
            swings += swing;
        }
        if (holds == 0)
            return;
        float most = Mathf.Min(k * 8f, Mathf.Max(ApeSize, 1f) * 12f);
        Vector3 turnedBy = swings / holds;
        float limit = turnedBy.magnitude + most * dt;
        Vector3 move = -gaps / holds;
        if (move.sqrMagnitude > limit * limit)
            move = move.normalized * limit;
        // Never pulled up past the wall's top reach.
        if (move.y > 0f)
        {
            float top = floorY + 6f * k;
            if (head.position.y + move.y > top)
                move.y = Mathf.Max(top - head.position.y, 0f);
        }
        move = PastBarriers(move);
        if (move.sqrMagnitude > 1E-08f)
        {
            if (GillaOutOfMap.Read(head.position + move, GillaOutOfMap.Mask(locomotion)).Out)
                move = Vector3.zero;
        }
        Vector3 was = transform.position;
        if (move.sqrMagnitude > 1E-10f)
            walker.Move(move);
        if (body != null)
            body.position = transform.position;
        planar = Vector3.zero;
        vy = 0f;
        Vector3 v = (turnedBy + (transform.position - was)) / dt;
        climbVel = Vector3.Lerp(climbVel, v, Mathf.Clamp01(1f - Mathf.Exp(dt / -0.08f)));
        if (climbVel.y >= k + k)
        {
            flicking = true;
            if (climbVel.y > flickPeak.y)
                flickPeak = climbVel;
            return;
        }
        if (!flicking || climbVel.y >= flickPeak.y * 0.6f)
            return;
        // The flick's over: from below the head, it throws you off.
        flicking = false;
        Vector3 peak = flickPeak;
        flickPeak = Vector3.zero;
        flickWas = peak;
        flickEndedAt = Time.time;
        if (!wallIn || wallHand.y >= head.position.y + -0.25f * k)
            return;
        if (handIn)
            LetGoWall(true);
        else
            Throw(peak * 1.5f, k);
    }

    // #102 The pick still holds: same frame run, still in hand, wall still there and unmoved, not pulled out, in reach.
    private bool PickHolds(float dt, float k, Quaternion turned, float size, out Vector3 gap, out Vector3 swing)
    {
        swing = Vector3.zero;
        gap = Vector3.zero;
        GillaPickaxe pick = MonsterPick.Yours;
        if (Time.frameCount - wallFrame > 1 || pick == null || pick.item == null || pick.item.Stuck
            || GillaHands.Holding(1) != pick.item || !RightHandFree)
        {
            LetGoWall();
            return false;
        }
        wallFrame = Time.frameCount;
        if (wallOn == null || !wallOn.enabled || !wallOn.gameObject.activeInHierarchy || Time.time - wallSince > 8f
            || (wallOn.transform.TransformPoint(wallLocal) - wallPoint).sqrMagnitude > 0.0004f)
        {
            LetGoWall();
            return false;
        }
        Vector3 hand = RealHand(true);
        Vector3 eyes = head.position;
        Vector3 unturned = eyes + Quaternion.Inverse(turned) * (hand - head.position);
        gap = hand - wallHand;
        swing = hand - unturned;
        Vector3 rel = hand - transform.position;
        Vector3 pulled = (rel - turned * wallRel) / dt;
        wallRel = rel;
        if (Vector3.Dot(pulled, wallFaces) > 2.5f * k
            || (wallHand + wallFix - head.position).sqrMagnitude > 1.5625f * size * size)
        {
            LetGoWall();
            return false;
        }
        if ((unturned - wallHand).sqrMagnitude <= 0.09f * k * k)
            return true;
        // Pulled off: a flick from below the head with the left hand free throws you.
        if (flicking && wallHand.y < head.position.y + -0.25f * k && !handIn)
        {
            // RECOVERY: unsure — the x/z multiplier reads as 0 in the dump (a vector FMOV immediate); 1.5 like z and like Hanging's throw.
            Throw(flickPeak * 1.5f, k);
            return false;
        }
        LetGoWall(flicking);
        return false;
    }

    // #103 The left hand still holds: still gripping, wall still there and unmoved, in reach, not pulled away.
    private bool HandHolds(float k, Quaternion turned, float size, out Vector3 gap, out Vector3 swing)
    {
        swing = Vector3.zero;
        gap = Vector3.zero;
        if (Time.frameCount - handFrame > 1 || !LeftHandFree)
        {
            LetGoHand();
            return false;
        }
        handFrame = Time.frameCount;
        if (handOn == null || !handOn.enabled || !handOn.gameObject.activeInHierarchy || Time.time - handSince > 8f
            || (handOn.transform.TransformPoint(handLocal) - handPoint).sqrMagnitude > 0.0004f)
        {
            LetGoHand();
            return false;
        }
        Vector3 hand = RealHand(false);
        Vector3 eyes = head.position;
        Vector3 unturned = eyes + Quaternion.Inverse(turned) * (hand - head.position);
        gap = hand - handAt;
        swing = hand - unturned;
        if (!LeftGrip)
        {
            LetGoHandMoving(k);
            return false;
        }
        if ((handAt - head.position).sqrMagnitude > 1.5625f * size * size
            || (unturned - handAt).sqrMagnitude > 0.1225f * k * k)
        {
            LetGoHand();
            return false;
        }
        return true;
    }

    // #104 A fresh left grip by a wall or ledge holds onto it (monsters with a pick only).
    private void GrabWall(float k)
    {
        bool grip = LeftGrip;
        if (!grip)
        {
            leftGripWas = false;
            return;
        }
        if (!leftGripWas)
        {
            leftGripAt = Time.time;
            leftGripFrame = Time.frameCount;
        }
        leftGripWas = true;
        if (handIn || Time.frameCount <= leftGripFrame || Time.time - leftGripAt > 0.6f)
            return;
        if (entry == null || !MonsterPick.For(entry))
            return;
        if (head == null || !LeftHandFree)
            return;
        if (KillCam.Local != null && KillCam.Local.Busy)
            return;
        if (Time.time < snaredTill || Time.frameCount - floatFrame < 2 || Time.time - handLeftAt < 0.35f)
            return;
        float size = Mathf.Clamp(ApeSize, 1f, 2f);
        float r = k * 0.035f;
        if (!WallUnderHand(leftFollower.position, RealHand(false), r, k, out RaycastHit hit))
            return;
        if (hit.point.y > floorY + 6f * k)
            return;
        if (Blocked(head.position, hit.point + hit.normal * (0.02f * k), false, out RaycastHit _))
            return;
        Vector3 at = hit.point + hit.normal * (r + 0.003f * k);
        if ((at - head.position).sqrMagnitude > 1.5625f * size * size)
            return;
        if (!wallIn)
        {
            wallRig = transform.rotation;
            flickPeak = Vector3.zero;
            climbVel = Vector3.zero;
            flicking = false;
        }
        flung = false;
        handIn = true;
        handAt = at;
        handPoint = hit.point;
        handOn = hit.collider;
        handLocal = handOn.transform.InverseTransformPoint(hit.point);
        handSince = Time.time;
        handFrame = Time.frameCount;
        leftFollower.position = at;
        Remember(0, at, null);
        Buzz(XRNode.LeftHand, 0.7f, 0.08f);
    }

    // #105 Something to grab between where the hand was drawn and where it really is, or just behind what it last touched.
    private bool WallUnderHand(Vector3 hand, Vector3 want, float r, float k, out RaycastHit hit)
    {
        hit = default;
        Vector3 d = want - hand;
        float len = d.magnitude;
        float at = float.MaxValue;
        if (len > 0.005f * k)
            at = NearestGrab(hand, d / len, r, len + 0.03f * k, k, ref hit);
        if (at == float.MaxValue)
        {
            if (Time.frameCount - leftTouchFrame <= 3 && leftTouchNormal.sqrMagnitude > 0.5f)
                at = NearestGrab(hand, -leftTouchNormal, r, 0.03f * k + r, k, ref hit);
            else
                at = float.MaxValue;
        }
        return at < float.MaxValue;
    }

    // #106 The nearest grabbable thing a ball of radius r meets going from along dir.
    private float NearestGrab(Vector3 from, Vector3 dir, float r, float far, float k, ref RaycastHit hit)
    {
        int n = Physics.SphereCastNonAlloc(from - dir * r, r, dir, reachHits, far + r, ReachMask, QueryTriggerInteraction.Ignore);
        float nearest = float.MaxValue;
        for (int i = 0; i < n; i++)
        {
            RaycastHit h = reachHits[i];
            if (h.collider == null)
                continue;
            if (h.distance > 0f)
            {
                if (h.distance >= nearest)
                    continue;
            }
            else if (h.point == Vector3.zero || !(h.distance < nearest))
            {
                continue;
            }
            if (!Stops(h.collider) || !Grabbable(h.collider, h.normal, h.point, k))
                continue;
            hit = h;
            nearest = h.distance;
        }
        return nearest;
    }

    // #107 A hand can hold this: a wall, or a ledge top well above your feet; not glass, slippery or a ceiling.
    private bool Grabbable(Collider c, Vector3 normal, Vector3 point, float k)
    {
        if (c == null || c.isTrigger || c.attachedRigidbody != null)
            return false;
        if ((1 << c.gameObject.layer & ReachMask) == 0)
            return false;
        if (!NotWalker(c))
            return false;
        if (c.GetComponentInParent<GillaGlass>() != null)
            return false;
        GorillaLocomotion.Surface s = c.GetComponentInParent<GorillaLocomotion.Surface>();
        if (s != null && s.slipPercentage > 0f)
            return false;
        if (normal.y < -0.6f)
            return false;
        if (normal.y <= 0.6f)
            return true;
        return point.y >= transform.position.y - (lift - crouchDrop) + k * 1.2f;
    }

    // #108 Thrown off the wall: capped, always with some lift.
    private void Throw(Vector3 v, float k)
    {
        float most = 3f * k;
        Vector3 flat = new Vector3(v.x, 0f, v.z);
        if (flat.sqrMagnitude > most * most)
            flat = flat.normalized * most;
        float up = Mathf.Min(Mathf.Max(v.y, 5f * k), Mathf.Min(8.5f * k, Mathf.Max(ApeSize, 1f) * 12f));
        LetGoWall(true);
        LetGoHand(true);
        flungPlanar = flat;
        planar = flat;
        vy = up;
        flung = true;
        flungAt = Time.time;
    }

    // #109 Flying off a wall: till it lands or hits something; never out of the map.
    private void Flying(float dt)
    {
        if ((Time.time > flungAt + 0.05f && (walker.isGrounded || (walker.collisionFlags & CollisionFlags.Sides) != 0))
            || Time.frameCount - floatFrame < 2 || Time.time < snaredTill)
        {
            flung = false;
            return;
        }
        Vector3 move = PastBarriers((flungPlanar + Vector3.up * vy) * dt);
        Vector3 v = move / dt;
        bool outOfMap = GillaOutOfMap.Read(head.position + move, GillaOutOfMap.Mask(locomotion)).Out;
        flungPlanar = outOfMap ? Vector3.zero : new Vector3(v.x, 0f, v.z);
        vy = outOfMap && v.y > 0f ? 0f : v.y;
        planar = flungPlanar;
    }

    // #110
    private void LetGoAll()
    {
        LetGoWall();
        LetGoHand();
    }

    // #111 The pick lets go of the wall (popped: pulled out with a flick).
    private void LetGoWall(bool popped = false)
    {
        if (!wallIn)
            return;
        wallIn = false;
        wallFix = Vector3.zero;
        wallOn = null;
        wallLeftAt = Time.time;
        if (wallTurnKeeper != null)
            wallTurnKeeper.enabled = true;
        if (worn != null)
            worn.rightAim = rightTarget;
        if (!handIn)
            Fall();
        Buzz(XRNode.RightHand, popped ? 0.8f : 0.4f, popped ? 0.1f : 0.06f);
    }

    // #112 The left hand lets go.
    private void LetGoHand(bool thrown = false)
    {
        if (!handIn)
            return;
        handIn = false;
        handOn = null;
        handLeftAt = Time.time;
        if (!wallIn)
            Fall();
        Buzz(XRNode.LeftHand, thrown ? 0.8f : 0.3f, thrown ? 0.1f : 0.05f);
    }

    // #113 Off the wall, the climb's speed is gone.
    private void Fall()
    {
        flicking = false;
        climbVel = Vector3.zero;
        flickPeak = Vector3.zero;
        vy = 0f;
        planar = Vector3.zero;
    }

    // #114 The left hand let go while moving: a flick up throws you, otherwise you keep the climb's speed.
    private void LetGoHandMoving(float k)
    {
        Vector3 v = flicking ? flickPeak : (Time.time - flickEndedAt < 0.2f ? flickWas : climbVel);
        if (wallIn)
        {
            LetGoHand();
            return;
        }
        if (v.y >= k + k)
        {
            Throw(v * 1.5f, k);
            return;
        }
        Vector3 keep = climbVel;
        LetGoHand();
        planar = new Vector3(keep.x, 0f, keep.z);
        vy = keep.y;
    }

    // #115 A move that stops at barriers (layer 2), sliding along the first one met.
    private Vector3 PastBarriers(Vector3 move)
    {
        if (walker == null || move.sqrMagnitude < 1E-12f)
            return move;
        float scale = Mathf.Max(transform.localScale.y, 0.0001f);
        float r = scale * walker.radius;
        float half = Mathf.Max(0f, scale * (walker.height * 0.5f) - r);
        Vector3 middle = transform.TransformPoint(walker.center);
        Vector3 top = middle + Vector3.up * half;
        Vector3 bottom = middle - Vector3.up * half;
        int n = Physics.OverlapCapsuleNonAlloc(top, bottom, r * 0.95f, barrierIn, 4, QueryTriggerInteraction.Ignore);
        for (int i = 0; i < n; i++)
        {
            // Already in one: only down.
            if (IsBarrier(barrierIn[i]))
                return new Vector3(0f, move.y > 0f ? 0f : move.y, 0f);
        }
        Vector3 got = BarrierFree(top, bottom, r, move, out bool met, out Vector3 normal);
        if (!met)
            return move;
        Vector3 rest = move - got;
        if (normal.sqrMagnitude >= Mathf.Epsilon)
            rest -= normal * (Vector3.Dot(rest, normal) / normal.sqrMagnitude);
        if (rest.sqrMagnitude < 1E-10f)
            return got;
        return got + BarrierFree(top + got, bottom + got, r, rest, out bool _, out Vector3 _);
    }

    // #116 How far the walker's capsule goes along move before a barrier (met, and its normal).
    private Vector3 BarrierFree(Vector3 top, Vector3 bottom, float r, Vector3 move, out bool met, out Vector3 normal)
    {
        met = false;
        normal = Vector3.zero;
        float skin = walker.skinWidth;
        float len = move.magnitude;
        float scale = transform.localScale.y;
        if (len < 1E-06f)
            return move;
        skin *= Mathf.Max(scale, 0.0001f);
        Vector3 dir = move / len;
        int n = Physics.CapsuleCastNonAlloc(top, bottom, r, dir, reachHits, len + skin, 4, QueryTriggerInteraction.Ignore);
        if (n < 1)
            return move;
        float nearest = float.MaxValue;
        for (int i = 0; i < n; i++)
        {
            RaycastHit h = reachHits[i];
            if (h.collider == null)
                continue;
            if (h.distance > 0f)
            {
                if (h.distance >= nearest)
                    continue;
            }
            else if (h.point == Vector3.zero || !(h.distance < nearest))
            {
                continue;
            }
            if (!IsBarrier(h.collider))
                continue;
            normal = h.normal;
            nearest = h.distance;
        }
        if (nearest == float.MaxValue)
            return move;
        met = true;
        return dir * Mathf.Clamp(nearest - skin, 0f, len);
    }

    // #117 A barrier: an enabled solid still collider on layer 2.
    private static bool IsBarrier(Collider c)
    {
        return c != null && c.enabled && !c.isTrigger && c.gameObject.layer == 2 && c.attachedRigidbody == null;
    }

    // The layers reach, climbing and grabbing test (the build's 0xFFFFE0FB).
    private const int ReachMask = unchecked((int)0xFFFFE0FB); // RECOVERY: named constant for the build's inline mask

    // Player.GoesInto (the build's HashSet<Collider>): whether a pick goes into that collider.
    private static bool GoesIntoWall(Collider c)
    {
        return GorillaLocomotion.Player.GoesInto.Contains(c);
    }
}
