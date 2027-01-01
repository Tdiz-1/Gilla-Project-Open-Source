// ORIGINAL PROJECT ATTRIBUTION
// Project made by Tdiz (https://github.com/Tdiz-1). This notice must not be removed.
// Please preserve the original developer credits and attribution.
// This project contains substantial restoration, development,
// optimization, and implementation work by the credited developer.
// Future modifications and contributions should retain existing
// attribution and acknowledge the original work.

// Rebuilt from the decompiled build (IL2CPP ISIL of the shipped Gilla build), not the original source.
// MonsterPlayer, part: walking, hands, ape punches, rooms told (#345-#364). Methods are in the build's order (#n = the method's place in the build's list).
using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.XR;
using Fusion;

public partial class MonsterPlayer
{
    // #345
    private void WalkOn(float dt)
    {
        // Once the worn body has stood a moment, its eyes say how tall it really stands.
        wornFor += dt;
        if (!fitted && wornFor > 0.4f && worn != null && worn.StandsInIdle && worn.EyeHeightNow > ApeSize * 0.3f)
        {
            fitted = true;
            float eyes = worn.EyeHeightNow / ApeSize;
            if (Mathf.Abs(eyes - entry.eyeHeight) > 0.04f)
            {
                standEyes = eyes;
                Size(eyes);
                Lift(eyes);
            }
        }

        // Standing up taller in the room for a while: that's your height now.
        float headY = head.localPosition.y;
        if (headY > standHeadY + 0.03f)
        {
            tallerFor += dt;
            if (tallerFor >= 0.75f)
            {
                tallerFor = 0f;
                standHeadY = headY;
                if (!eyeLevel && headY > standHeight)
                    standHeight = headY;
                Size(standEyes);
                Lift(standEyes);
            }
        }
        else
        {
            tallerFor = 0f;
        }

        if (GillaSticks.Clicked(XRNode.LeftHand) && Time.time - crouchClickAt >= 0.25f && !wallIn && !handIn)
        {
            crouchClickAt = Time.time;
            crouchOn = !crouchOn;
            Buzz(XRNode.LeftHand, 0.3f, 0.05f);
        }

        Vector2 jumpStick = TestRightStick.HasValue ? TestRightStick.Value : GillaSticks.Read(XRNode.RightHand, 0f, false);
        bool flicked = jumpStick.y > 0.7f && jumpStick.y > Mathf.Abs(jumpStick.x) * 1.5f;
        bool clicked = GillaSticks.Clicked(XRNode.RightHand);
        bool jump;
        if (flicked && jumpArmed)
        {
            jumpArmed = false;
            jump = true;
        }
        else
        {
            if (jumpStick.y < 0.4f)
                jumpArmed = true;
            jump = clicked;
        }
        if (jump)
        {
            if (crouchOn)
            {
                if (Headroom())
                {
                    crouchOn = false;
                    Buzz(XRNode.LeftHand, 0.3f, 0.05f);
                }
            }
            else if (crouchK <= 0.01f)
            {
                jumpAskedAt = Time.time;
            }
        }

        if (!wallIn && !handIn)
            Crouch(crouchOn, dt);

        Vector2 stick = Time.time < snaredTill ? Vector2.zero : Stick(XRNode.LeftHand);
        Vector3 fwd = Vector3.ProjectOnPlane(head.forward, Vector3.up).normalized;
        Vector3 right = Vector3.ProjectOnPlane(head.right, Vector3.up).normalized;
        float push = Mathf.Min(stick.magnitude, 1f);
        float run = entry.runSpeed;
        float dz = GillaSticks.Deadzone;
        float t = Mathf.InverseLerp(dz, Mathf.Max(GillaSticks.Deadzone + 0.15f, 0.85f), push);
        float crouched = Mathf.Clamp01(crouchK);
        Vector3 want;
        if (push > 0.01f)
        {
            float speed = run * ApeSize * faster * t * Mathf.Lerp(1f, 0.95f, crouched);
            want = (fwd * stick.y + right * stick.x).normalized * speed;
        }
        else
        {
            want = Vector3.zero;
        }
        planar = Vector3.MoveTowards(planar, want, 20f * dt);

        int since = Time.frameCount - floatFrame;
        if (since < 2)
            vy = 0f;
        else
            vy = walker.isGrounded ? -1f : vy + dt * -9.8f;
        if (walker.isGrounded)
            groundedAt = Time.time;

        if (since >= 2 && Time.time - jumpAskedAt < 0.15f && Time.time - groundedAt < 0.12f && Time.time >= jumpReadyAt && Time.time >= snaredTill)
        {
            vy = Mathf.Sqrt(19.6f * JumpOfEyes * standEyes * ApeSize);
            groundedAt = -10f;
            jumpAskedAt = -10f;
            jumpReadyAt = Time.time + 0.35f;
        }

        FollowHead();
        PlaceFeet();
        ClimbOn(dt);

        Vector3 floated = since < 2 ? floatBy : Vector3.zero;
        Vector3 move = (planar + Vector3.up * vy + floated) * dt;
        bool through = since <= 1 && floatThrough;
        if (through)
        {
            transform.position = transform.position + move;
        }
        else
        {
            CollisionFlags flags = walker.Move(move);
            if ((flags & CollisionFlags.Above) != 0 && vy > 0f)
                vy = 0f;
        }
        if (body != null)
            body.position = transform.position;

        Walking(through ? planar : walker.velocity, dt);

        leftFollower.position = Reach(false, leftTarget.position + leftTarget.rotation * locomotion.leftHandOffset);
        rightFollower.position = Reach(true, rightTarget.position + rightTarget.rotation * locomotion.rightHandOffset);
    }

    // #346
    public float WalkingAt => walkingAt;

    // #347
    private void Walking(Vector3 moved, float dt)
    {
        if (Time.time < snaredTill)
        {
            StandStill();
            return;
        }

        // How fast you walk about the room yourself, in the rig's space, smoothed.
        Vector3 room = head.localPosition;
        Vector3 step = transform.TransformVector(new Vector3(room.x - roomWas.x, 0f, room.z - roomWas.z));
        roomWas = room;
        Vector3 roomNow = Vector3.ProjectOnPlane(step / dt, Vector3.up);
        roomVel = Vector3.Lerp(roomVel, roomNow, 1f - Mathf.Exp(-8f * dt));

        Vector3 flat = Vector3.ProjectOnPlane(moved, Vector3.up);
        Vector3 walked = flat + (roomVel.magnitude > ApeSize * 0.5f ? roomVel : Vector3.zero);
        float at = walked.magnitude;
        walkingAt = at < ApeSize * 0.1f ? 0f : at;
        if (worn != null)
            worn.movingAt = walkingAt;
    }

    // #348
    private void StandStill()
    {
        if (walker == null) return;
        walkingAt = 0f;
        roomVel = Vector3.zero;
        if (head != null)
            roomWas = head.localPosition;
        if (worn != null)
            worn.movingAt = 0f;
    }

    // #349
    private void Hands(float dt)
    {
        gripL = TestGrips >= 0 ? (TestGrips & 1) != 0 : Grip(XRNode.LeftHand);
        bool r = TestGrips >= 0 ? ((TestGrips >> 1) & 1) != 0 : Grip(XRNode.RightHand);
        gripR = !wallIn && r;
        if (handIn)
            gripL = false;

        GillaItem inL = GillaHands.Holding(0);
        GillaItem inR = GillaHands.Holding(1);
        if ((inL != null && !inL.Bound) || (gripL && !wasGripL && GillaHands.Reaches(0)))
        {
            gripL = false;
            armLostAt[0] = Time.time;
        }
        if ((inR != null && !inR.Bound) || (gripR && !wasGripR && GillaHands.Reaches(1)))
        {
            gripR = false;
            armLostAt[1] = Time.time;
        }

        SkewerGrips(dt);
        HookGrips();
        FollowHands(dt);
        SkewerChops(dt);
        AugerDrills(dt);
        HookShot();
        HookPull();

        float reach = grabRadius * Mathf.Max(transform.localScale.x, 0.4f);
        if (entry.grabs)
        {
            Grabbing(reach);
            SkewerPoints(dt);
            ShowPull();
            AwaitTorn();
            AwaitBody();
            TellAtRest(false);
        }
        else
        {
            Killing(reach, dt);
        }

        if (Brutes)
            Squeezing(dt);
        else if (squeezeIn[0] || squeezeIn[1])
            StopSqueezes();

        if (Bites)
        {
            Biting();
        }
        else if (biteHeld || bitten != null || bittenDummy != null)
        {
            biteHeld = false;
            bitten = null;
            bittenDummy = null;
        }

        wasGripL = gripL;
        wasGripR = gripR;
    }

    // #350
    private void FollowHands(float dt)
    {
        Vector3 l = leftFollower.position;
        Vector3 r = rightFollower.position;
        Vector3 realL = RealHand(false);
        Vector3 realR = RealHand(true);

        // How far the rig turned since last frame: a snap turn carries what was into the new facing.
        // RECOVERY: unsure — the order of the product is read from an inlined multiply; the rig only turns about up, where either order is the same.
        Quaternion turn = transform.rotation * Quaternion.Inverse(turnWas);
        turnWas = transform.rotation;
        justSnapped = Quaternion.Angle(turn, Quaternion.identity) > 30f;
        if (justSnapped)
        {
            lastL = Was(lastL);
            lastR = Was(lastR);
            lastRealL = Was(lastRealL);
            lastRealR = Was(lastRealR);
        }

        velL = (l - lastL) / dt;
        velR = (r - lastR) / dt;
        realVelL = (realL - lastRealL) / dt;
        realVelR = (realR - lastRealR) / dt;
        lastRealL = realL;
        lastRealR = realR;
        float k = 1f - Mathf.Exp(-25f * dt);
        throwL = Vector3.Lerp(throwL, velL, k);
        throwR = Vector3.Lerp(throwR, velR, k);

        ArmSwing(0, realL, dt);
        ArmSwing(1, realR, dt);
        DrawnSwing(0, l, dt);
        DrawnSwing(1, r, dt);
        if (Brutes)
            HardSwings(dt);

        lastL = l;
        lastR = r;
        punchIn -= dt;

        Vector3 Was(Vector3 p) => head.position + turn * (p - head.position);
    }

    // #351
    private void DrawnSwing(int i, Vector3 at, float dt)
    {
        Vector3 local = transform.InverseTransformPoint(at);
        drawnNow[i] = transform.TransformVector(local - drawnWas[i]) / dt;
        drawnWas[i] = local;
    }

    // #352
    private Vector3 HookCarried => justSnapped ? Vector3.zero : hook.Carried;

    // #353
    private void ApePunches()
    {
        float dt = Time.deltaTime;
        bool busy = KillCam.Local != null && KillCam.Local.Busy;
        dt = Mathf.Max(dt, 0.0001f);
        int gap = Time.frameCount - fistsFrame;
        fistsFrame = Time.frameCount;
        for (int i = 0; i < 2; i++)
        {
            if (gap > 1 || HandTaken(i))
                armLostAt[i] = Time.time;
        }

        if (busy)
        {
            gripL = false;
            gripR = false;
        }
        else
        {
            gripL = !HandTaken(0) && (TestGrips >= 0 ? (TestGrips & 1) != 0 : Grip(XRNode.LeftHand));
            gripR = !HandTaken(1) && (TestGrips >= 0 ? ((TestGrips >> 1) & 1) != 0 : Grip(XRNode.RightHand));
        }

        FollowHands(dt);
        GillaRip.MakeOneMore();
        Grabbing(grabRadius * Mathf.Max(transform.localScale.x, 0.4f));
        ShowPull();
        AwaitTorn();
        AwaitBody();
        TellAtRest(false);
        wasGripL = gripL;
        wasGripR = gripR;
    }

    // #354
    private void ApeHands(bool fists, bool carries)
    {
        float dt = Mathf.Max(Time.deltaTime, 0.0001f);
        if (!fists && !carries)
        {
            punchIn -= dt;
            return;
        }

        bool busy = KillCam.Local != null && KillCam.Local.Busy;
        int gap = Time.frameCount - fistsFrame;
        fistsFrame = Time.frameCount;
        for (int i = 0; i < 2; i++)
        {
            if (gap > 1 || HandTaken(i))
                armLostAt[i] = Time.time;
        }

        if (busy)
        {
            gripL = false;
            gripR = false;
        }
        else
        {
            gripL = !HandTaken(0) && (TestGrips >= 0 ? (TestGrips & 1) != 0 : Grip(XRNode.LeftHand));
            gripR = !HandTaken(1) && (TestGrips >= 0 ? ((TestGrips >> 1) & 1) != 0 : Grip(XRNode.RightHand));
        }
        if (gripL && !wasGripL && GillaHands.Reaches(0))
            gripL = false;
        if (gripR && !wasGripR && GillaHands.Reaches(1))
            gripR = false;

        FollowHands(dt);
        if (carries)
        {
            ApeDummy(grabRadius * Mathf.Max(transform.localScale.x, 0.4f));
            Bodies(grabRadius * Mathf.Max(transform.localScale.x, 0.4f), true, false);
            TellAtRest(true);
        }
        if (fists)
            FreePunching();
        wasGripL = gripL;
        wasGripR = gripR;
    }

    // #355
    private static bool Carries => NetworkBootstrap.Instance == null || NetworkBootstrap.Instance.Kind != NetworkBootstrap.Lobby.Splash;

    // #356
    public static bool Carrying(int hand)
    {
        if (Local == null) return false;
        if (Local.bodyOf[hand] >= 0) return true;
        if (Local.pieceIn[hand] != null) return true;
        if (Local.heldDummy != null && Local.heldRight == (hand == 1)) return true;
        if (Local.secondDummy != null) return Local.secondRight == (hand == 1);
        return false;
    }

    // #357
    private void ApeDummy(float reach)
    {
        if (heldDummy != null)
            ApeKeepsDummy();
        if (secondDummy != null)
            AsSecond(ApeKeepsDummy);
        if (heldDummy == null && secondDummy != null)
            Swap();

        if (gripL && !wasGripL)
            closedL = Time.time;
        if (gripR && !wasGripR)
            closedR = Time.time;

        for (int h = 0; h < 2; h++)
        {
            if (secondDummy != null) break;
            bool right = h == 1;
            if (heldDummy != null && heldRight == right) continue;
            if (!(right ? gripR : gripL)) continue;
            if (Time.time - (right ? closedR : closedL) > graspFor) continue;
            if (bodyOf[h] >= 0) continue;
            if (pieceIn[h] != null) continue;
            HandPoints(right, touching);
            if (heldDummy == null)
                TakeDummy(right, touching, reach);
            else
                AsSecond(() => TakeDummy(right, touching, reach));
        }
    }

    // #358
    private void ApeKeepsDummy()
    {
        if (!heldDummy.HeldBy(You, heldRight))
        {
            heldDummy = null;
            return;
        }
        if (heldRight ? gripR : gripL) return;
        DropDummy(heldRight ? throwR : throwL);
    }

    // #359
    private void SaySpawnRoom(bool off)
    {
        if (off && !spawnRoomTold && Time.unscaledTime - SpawnRoomToldAt > 10f)
        {
            GillaToast.Show(2, "NO PUNCHING IN SPAWN", "GO PAST THE GLASS TO PUNCH", true);
            SpawnRoomToldAt = Time.unscaledTime;
        }
        spawnRoomTold = off;
    }

    // #362
    private void SayShop(bool off)
    {
        if (off && !shopTold && Time.unscaledTime - ShopToldAt > 10f)
        {
            GillaToast.Show(2, "NO PUNCHING IN THE SHOP", "STEP OUT OF THE SHOP TO PUNCH", true);
            ShopToldAt = Time.unscaledTime;
        }
        shopTold = off;
    }
}
