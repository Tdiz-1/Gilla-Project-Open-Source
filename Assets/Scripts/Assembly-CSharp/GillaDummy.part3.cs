// ORIGINAL PROJECT ATTRIBUTION
// Project made by Tdiz (https://github.com/Tdiz-1). This notice must not be removed.
// Please preserve the original developer credits and attribution.
// This project contains substantial restoration, development,
// optimization, and implementation work by the credited developer.
// Future modifications and contributions should retain existing
// attribution and acknowledge the original work.

// GillaDummy's body each frame, rebuilt from the decompiled build: stood on its paws (Stance, StepPaw,
// AirPaw), moved by its owner (Simulate: shoves and flings slide it, it falls off ledges, rides sandbox
// slides, a chop's bite holds it still), carried in a hand (Carry) or on a blade (HangOnBlade), held in a
// monster's jaws or on its pick (InJaws, OnPick, Floored), let down (PutDown).
// The decompiler lost most of the vector maths in these (ARM NEON); where the shape of a pose is guessed it
// says so.
using System.Collections.Generic;
using UnityEngine;
using Fusion;

public partial class GillaDummy : NetworkBehaviour
{
    private struct Paw
    {
        public bool set;
        public bool stepping;
        public Vector3 at;
        public Vector3 from;
        public Quaternion rot;
        public Quaternion fromRot;
        public float t;
        public float length;
        public float lift;
    }

    // Where it is along a blade it's on (the build's SkewerBlades.Ride, which the project's SkewerBlades lacks).
    private struct BladeRide
    {
        public float along;
        public float thick;
        public bool on;

        public void Begin(float along, float thick)
        {
            this.along = along;
            this.thick = thick;
            on = true;
        }

        public bool Off
        {
            get { return !on; }
        }
    }

    private const float Gravity = 9.81f;
    private const float Friction = 3.5f;       // how fast it slows on the floor (1/s)
    private const float BodyRadius = 0.216f;   // walls stop it this far from its middle
    private const float LeanMost = 0.16f;      // its head's lean when it's shoved, at most (m)

    private void LateUpdate()
    {
        if (paintPending && colour != null)
        {
            paintPending = false;
            colour.SetColor(colour.furColor);
        }
        if (mode == Mode.Gone)
        {
            if (Mine && Time.time - goneAt > GoneAfter)
            {
                if (Live)
                {
                    Runner.Despawn(Object);
                }
                else
                {
                    Destroy(gameObject);
                }
            }
            return;
        }
        if (head == null || leftHand == null || rightHand == null)
        {
            return;
        }
        if (driver != null)
        {
            driver.pinned = false;
            driver.rigid = false;
        }
        if (mode == Mode.Held)
        {
            if (Hold())
            {
                return;
            }
            PutDown(head.position, Vector3.zero);
        }
        if (mode == Mode.Eaten)
        {
            if (!InJaws())
            {
                Die(Vector3.zero, false);
            }
            return;
        }
        Stance();
    }

    // Its head and its paws laid where it stands (its owner moves it first).
    private void Stance()
    {
        float dt = Mathf.Clamp(Time.deltaTime, 0.0001f, 0.05f);
        if (Mine)
        {
            Simulate(dt);
        }
        predict *= Mathf.Exp(-5f * dt);
        Vector3 at = transform.position + predict;
        Quaternion facing = Flat(transform.rotation);
        standFacing = facing;
        // how fast it's going (smoothed): its head's left behind a little when it's shoved
        if (!shownSet)
        {
            shownWas = at;
            shownVel = Vector3.zero;
            headAt = at + Vector3.up * stanceH;
            headSmooth = headAt;
            lurch = Vector3.zero;
            lurchVel = Vector3.zero;
            shownSet = true;
        }
        Vector3 going = (at - shownWas) / dt;
        shownWas = at;
        shownVel = Vector3.Lerp(shownVel, going, 1f - Mathf.Exp(-12f * dt));
        float floor;
        bool air = !(Ground(at, out floor) && at.y <= floor + 0.12f);
        // the lean: a spring pulled back to upright, pushed by its speed changing
        Vector3 flatGoing = new Vector3(shownVel.x, 0f, shownVel.z);
        lurchVel += (-flatGoing * 0.035f - lurch) * 60f * dt;
        lurchVel *= Mathf.Exp(-11f * dt);
        lurch += lurchVel * dt;
        if (lurch.sqrMagnitude > LeanMost * LeanMost)
        {
            lurch = lurch.normalized * LeanMost;
        }
        float t = Time.time + phase;
        Quaternion lean = facing * Quaternion.Euler(14f, 0f, 0f);
        float eyes = stanceH + Mathf.Sin(t * 1.6f) * 0.01f;
        Vector3 want = at + Vector3.up * eyes + lurch;
        headAt = Vector3.SmoothDamp(headAt, want, ref floorVel, 0.05f, 30f, dt);
        // just let down: it rights itself over a quarter second
        float righting = Mathf.Clamp01((Time.time - rightedAt) * 4f);
        Quaternion sway = Quaternion.Euler(Mathf.Sin(t * 0.7f) * 2f, Mathf.Sin(t * 0.37f) * 4f, 0f);
        Quaternion headTurn = facing * sway;
        if (righting < 1f)
        {
            headTurn = Quaternion.Slerp(head.rotation, headTurn, Mathf.Clamp01(righting * 3f));
        }
        headSmooth = headAt;
        head.SetPositionAndRotation(headAt, headTurn);
        float scale = Mathf.Max(transform.lossyScale.y, 0.01f);
        Vector3 shL = headAt + lean * (shoulderL * scale);
        Vector3 shR = headAt + lean * (shoulderR * scale);
        if (!air)
        {
            bool lStepping = pawL.stepping;
            StepPaw(ref pawL, -1f, at, facing, shL, false, pawR.stepping, dt);
            StepPaw(ref pawR, 1f, at, facing, shR, false, lStepping, dt);
        }
        else
        {
            AirPaw(ref pawL, -1f, lean, headAt - shL, dt);
            AirPaw(ref pawR, 1f, lean, headAt - shR, dt);
        }
        leftHand.SetPositionAndRotation(pawL.at, pawL.rot);
        rightHand.SetPositionAndRotation(pawR.at, pawR.rot);
    }

    // Where a hand hangs when it isn't on anything, from its eyes (in its body's frame), and how it's turned.
    private void RestHand(float side, out Vector3 at, out Quaternion rot)
    {
        Vector3 shoulder = side < 0f ? shoulderL : shoulderR;
        Quaternion lean = Quaternion.Euler(14f, 0f, 0f);
        Quaternion back = Quaternion.Inverse(lean);
        // RECOVERY: unsure: hanging a little out and forward from the shoulder, rolled 18° outward
        at = shoulder + back * new Vector3(side * 0.06f, -reach * 0.8f, 0.24f * 0.5f);
        rot = Quaternion.AngleAxis(side * 18f, Vector3.forward) * lean;
    }

    // A paw in the air (no floor in reach): it swings to where a hand hangs.
    private void AirPaw(ref Paw paw, float side, Quaternion turn, Vector3 moved, float dt)
    {
        Vector3 rest;
        Quaternion restRot;
        RestHand(side, out rest, out restRot);
        Vector3 want = headAt + turn * rest;
        Quaternion wantRot = turn * restRot;
        if (!paw.set)
        {
            paw.at = want;
            paw.rot = wantRot;
            paw.set = true;
        }
        paw.stepping = false;
        float k = Mathf.Clamp01(1f - Mathf.Exp(-14f * dt));
        paw.at = Vector3.Lerp(paw.at, want, k);
        paw.rot = Quaternion.Slerp(paw.rot, wantRot, k);
    }

    // A turn stood back up: its facing, level (looking straight up or down, its top's way instead).
    private static Quaternion Upright(Quaternion q)
    {
        Vector3 f = q * Vector3.forward;
        if (Mathf.Abs(f.y) > 0.96f)
        {
            f = q * (f.y > 0f ? Vector3.down : Vector3.up);
        }
        f.y = 0f;
        if (f.sqrMagnitude < 1e-6f)
        {
            return Flat(q);
        }
        return Flat(Quaternion.LookRotation(f.normalized, Vector3.up));
    }

    // The owner's: it slides on the floor (slowing), rides sandbox slides, falls off ledges, walls stop it; a
    // chop's or drill's bite holds it still.
    private void Simulate(float dt)
    {
        predict = Vector3.zero;
        Vector3 p = transform.position;
        float yaw = transform.eulerAngles.y;
        if (Time.time < chopHeldTill)
        {
            vel = Vector3.zero;
            yawVel = 0f;
        }
        Vector3 rode = p;
        if (GillaSandboxSlide.Ride(ref rode, ref vel, dt))
        {
            slid = true;
            p = rode;
            transform.position = p;
        }
        float floor;
        bool ground = Ground(p, out floor) && p.y <= floor + 0.03f;
        if (!ground || flung)
        {
            vel.y -= Gravity * dt;
        }
        if (ground && !slid && !flung && vel.y <= 0f)
        {
            // slowing on the floor; stopped when it's barely moving
            vel.y = 0f;
            Vector3 flat = new Vector3(vel.x, 0f, vel.z) * Mathf.Exp(-Friction * dt);
            if (flat.sqrMagnitude < 0.0009f)
            {
                flat = Vector3.zero;
            }
            vel = flat;
        }
        if (new Vector3(vel.x, 0f, vel.z).sqrMagnitude <= 25f)
        {
            slid = false;
        }
        if (vel.y <= 0f && ground)
        {
            flung = false;
        }
        // across: walls stop it (its middle, as a ball)
        Vector3 step = new Vector3(vel.x, 0f, vel.z) * dt;
        float along = step.magnitude;
        if (along > 1e-5f)
        {
            Vector3 middle = p + Vector3.up * (stanceH * 0.5f + 0.02f);
            RaycastHit hit;
            if (Physics.SphereCast(middle, BodyRadius, step / along, out hit, along + 0.02f, Solid, QueryTriggerInteraction.Ignore))
            {
                float keep = Mathf.Max(0f, hit.distance - 0.02f);
                Vector3 n = new Vector3(hit.normal.x, 0f, hit.normal.z);
                if (n.sqrMagnitude > 1e-5f)
                {
                    n.Normalize();
                    float into = Vector3.Dot(vel, n);
                    if (into < 0f)
                    {
                        vel -= n * into;
                    }
                }
                step = step / along * keep;
            }
            p += step;
        }
        // up and down: its head stops on a ceiling; it lands on the floor
        float fall = vel.y * dt;
        if (fall > 0f)
        {
            Vector3 top = p + Vector3.up * (stanceH + 0.15f - 0.45f);
            RaycastHit hit;
            if (Physics.SphereCast(top, BodyRadius, Vector3.up, out hit, fall + 0.45f, Solid, QueryTriggerInteraction.Ignore) && hit.distance - 0.45f <= fall)
            {
                vel.y = 0f;
                fall = Mathf.Max(0f, hit.distance - 0.45f);
            }
        }
        p.y += fall;
        Collider on;
        if (Ground(p, out floor, out on) && p.y - floor < 0f)
        {
            // RECOVERY: a sandbox trampoline bounces it here in the build (GillaSandboxTrampoline.Dummy),
            // which the project lacks.
            if (vel.y < 0f)
            {
                vel.y = 0f;
            }
            p.y = floor;
        }
        else if (Ground(p, out floor) && p.y - floor <= 0.03f && vel.y <= 0f)
        {
            p.y = floor;
            vel.y = 0f;
        }
        yaw += yawVel * Mathf.Rad2Deg * dt;
        yawVel *= Mathf.Exp(-4f * dt);
        if (Mathf.Abs(yawVel) < 0.02f)
        {
            yawVel = 0f;
        }
        transform.SetPositionAndRotation(p, Quaternion.Euler(0f, yaw, 0f));
    }

    // A paw: planted on the floor beside it, palm down, stepping when it's left too far behind (not while the
    // other's stepping, unless it's far); no floor in reach, it hangs.
    private void StepPaw(ref Paw paw, float side, Vector3 at, Quaternion facing, Vector3 shoulder, bool air, bool otherStepping, float dt)
    {
        float scale = Mathf.Max(transform.lossyScale.y, 0.01f);
        float arm = reach * scale;
        Vector3 local = Quaternion.Inverse(facing) * (shoulder - at);
        Vector3 spot = at + facing * new Vector3(local.x + side * 0.24f * scale, 0f, local.z + 0.14f * scale);
        Quaternion down = facing * (side < 0f ? palmDownL : palmDownR);
        RaycastHit hit;
        bool reached = false;
        if (!air && Physics.Raycast(spot + Vector3.up * 0.6f, Vector3.down, out hit, 1.2f, Solid, QueryTriggerInteraction.Ignore))
        {
            spot.y = hit.point.y + palmUp;
            reached = (spot - shoulder).magnitude <= arm * 1.15f;
        }
        if (!reached)
        {
            AirPaw(ref paw, side, facing * Quaternion.Euler(14f, 0f, 0f), Vector3.zero, dt);
            return;
        }
        if (!paw.set)
        {
            paw.at = spot;
            paw.rot = down;
            paw.set = true;
            paw.stepping = false;
        }
        if (!paw.stepping)
        {
            Vector3 behind = paw.at - spot;
            behind.y = 0f;
            float far = behind.magnitude;
            bool overReach = (paw.at - shoulder).magnitude > arm * 1.15f;
            bool twisted = Quaternion.Angle(paw.rot, down) > 50f;
            if ((far > 0.22f * scale || overReach || twisted) && (!otherStepping || far > 0.35f * scale || overReach))
            {
                paw.stepping = true;
                paw.from = paw.at;
                paw.fromRot = paw.rot;
                paw.t = 0f;
                paw.length = 0.22f;
                paw.lift = Mathf.Clamp(far * 0.48f, 0.05f, 0.16f) * scale;
            }
        }
        if (paw.stepping)
        {
            paw.t += dt / Mathf.Max(paw.length, 0.05f);
            Vector3 going = new Vector3(shownVel.x, 0f, shownVel.z);
            Vector3 land = spot + Vector3.ClampMagnitude(going * paw.length, 0.24f);
            if (Physics.Raycast(land + Vector3.up * 0.6f, Vector3.down, out hit, 1.2f, Solid, QueryTriggerInteraction.Ignore))
            {
                land.y = hit.point.y + palmUp;
            }
            else
            {
                land = spot;
            }
            float k = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(paw.t));
            paw.at = Vector3.Lerp(paw.from, land, k) + Vector3.up * (Mathf.Sin(Mathf.Clamp01(paw.t) * Mathf.PI) * paw.lift);
            paw.rot = Quaternion.Slerp(paw.fromRot, down, k);
            if (paw.t >= 1f)
            {
                paw.stepping = false;
                paw.at = land;
                paw.rot = down;
            }
        }
    }

    // The floor under p (from 0.45 m over it, 3 m down at most).
    private static bool Ground(Vector3 p, out float floor)
    {
        Collider on;
        return Ground(p, out floor, out on);
    }

    private static bool Ground(Vector3 p, out float floor, out Collider on)
    {
        RaycastHit hit;
        if (Physics.Raycast(p + Vector3.up * 0.45f, Vector3.down, out hit, 3.45f, Solid, QueryTriggerInteraction.Ignore))
        {
            floor = hit.point.y;
            on = hit.collider;
            return true;
        }
        floor = p.y - 3f;
        on = null;
        return false;
    }

    // Held: on its holder's blade, hook or hand (false when the holder's gone).
    private bool Hold()
    {
        if (onBlade)
        {
            return HangOnBlade();
        }
        Transform hand = null;
        if (MonsterPlayer.Local != null && (!Live || holder == Runner.LocalPlayer))
        {
            hand = MonsterPlayer.Local.HoldPoint(holderRight);
        }
        else
        {
            NetworkApe ape = NetworkApe.Find(holder);
            if (ape != null)
            {
                hand = onHook ? HookPoint(ape) : ape.HandOf(holderRight);
            }
        }
        if (hand == null)
        {
            return false;
        }
        // the project's SkewerBlades holds a dummy in its hand while its blade's through it
        if (SkewerBlades.Riding(hand))
        {
            BladeHang(hand);
            return true;
        }
        Carry(hand.position, hand.rotation);
        return true;
    }

    // Where its holder's grapple hook holds it (else that holder's hand).
    private Transform HookPoint(NetworkApe by)
    {
        GrappleHook hook = GrappleHook.Of(by);
        if (hook != null && head != null)
        {
            Transform t = hook.Hold(this, head.position - heldEyes);
            if (t != null)
            {
                return t;
            }
        }
        return by.HandOf(holderRight);
    }

    // Carried in a hand: it keeps how it was against the hand when it was picked up; its paws let go and hang.
    private void Carry(Vector3 hand, Quaternion turn)
    {
        if (!carrySet)
        {
            Quaternion inv = Quaternion.Inverse(turn);
            Quaternion headInv = Quaternion.Inverse(head.rotation);
            carryEyes = inv * (head.position - hand);
            carryTurn = inv * head.rotation;
            carryL = headInv * (leftHand.position - head.position);
            carryR = headInv * (rightHand.position - head.position);
            carryRotL = headInv * leftHand.rotation;
            carryRotR = headInv * rightHand.rotation;
            carriedAt = Time.time;
            carrySet = true;
        }
        Vector3 eyes = hand + turn * carryEyes;
        Quaternion rot = turn * carryTurn;
        // its paws drop from where they were to hanging, over a third of a second
        float k = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01((Time.time - carriedAt) * 3f));
        Vector3 restL;
        Quaternion restRotL;
        Vector3 restR;
        Quaternion restRotR;
        RestHand(-1f, out restL, out restRotL);
        RestHand(1f, out restR, out restRotR);
        if (Mine)
        {
            transform.SetPositionAndRotation(eyes + Vector3.down * stanceH, Upright(rot));
        }
        head.SetPositionAndRotation(eyes, rot);
        leftHand.SetPositionAndRotation(eyes + rot * Vector3.Lerp(carryL, restL, k), rot * Quaternion.Slerp(carryRotL, restRotL, k));
        rightHand.SetPositionAndRotation(eyes + rot * Vector3.Lerp(carryR, restR, k), rot * Quaternion.Slerp(carryRotR, restRotR, k));
    }

    // On its holder's blade.
    // RECOVERY: the build rides the blade (SkewerBlades.Room / Root / Tip / Point / FullLength / Two, the blade's
    // Ride), none of which the project's SkewerBlades has; it hangs from its holder's blade hand instead.
    private bool HangOnBlade()
    {
        Transform hand = null;
        if (MonsterPlayer.Local != null && (!Live || holder == Runner.LocalPlayer))
        {
            hand = MonsterPlayer.Local.HoldPoint(holderRight);
        }
        else
        {
            NetworkApe ape = NetworkApe.Find(holder);
            if (ape != null)
            {
                hand = ape.HandOf(holderRight);
            }
        }
        if (hand == null)
        {
            return false;
        }
        BladeHang(hand);
        return true;
    }

    // Fixed to the blade where it went in, turned as it was then (upside down on a tipped blade); it hangs limp:
    // its head flops over and its arms dangle from its shoulders.
    private void BladeHang(Transform hold)
    {
        float dt = Mathf.Clamp(Time.deltaTime, 0.0001f, 0.05f);
        if (!dangling || hungFrame != Time.frameCount - 1 && hungFrame >= 0 && Time.frameCount - hungFrame > 2)
        {
            Quaternion inv = Quaternion.Inverse(hold.rotation);
            heldEyes2 = inv * (head.position - hold.position);
            bladeTook = inv * head.rotation;
            bodyTook = inv * (driver != null ? driver.transform.rotation : head.rotation);
            loll = head.rotation;
            dangleL = dangleLWas = leftHand.position;
            dangleR = dangleRWas = rightHand.position;
            dangling = true;
        }
        hungFrame = Time.frameCount;
        Quaternion body = hold.rotation * bodyTook;
        Vector3 eyes = hold.position + hold.rotation * heldEyes2;
        if (driver != null)
        {
            driver.pinned = true;
            driver.rigid = true;
            driver.pinnedBody = body;
        }
        Quaternion rest = hold.rotation * bladeTook;
        Vector3 up = body * Vector3.up;
        Vector3 flop = up + Vector3.down * 1.2f + body * Vector3.forward * 0.3f;
        Quaternion sag = Quaternion.identity;
        if (flop.sqrMagnitude > 1e-4f)
        {
            sag = Quaternion.RotateTowards(Quaternion.identity, Quaternion.FromToRotation(up, flop.normalized), 70f);
        }
        loll = Quaternion.Slerp(loll, sag * rest, 1f - Mathf.Exp(-7f * dt));
        head.SetPositionAndRotation(eyes, loll);
        Vector3 chest = eyes + body * Vector3.down * 0.3f;
        Vector3 belly = eyes + body * Vector3.down * 0.6f;
        Vector3 sl = eyes + body * shoulderL;
        Vector3 sr = eyes + body * shoulderR;
        Dangle(ref dangleL, ref dangleLWas, sl, chest, belly, dt);
        Dangle(ref dangleR, ref dangleRWas, sr, chest, belly, dt);
        leftHand.SetPositionAndRotation(dangleL, DangleTurn(dangleL - sl, body));
        rightHand.SetPositionAndRotation(dangleR, DangleTurn(dangleR - sr, body));
    }

    // A limp hand: a pendulum from the shoulder (gravity, a little drag), its arm's length (94% of its reach)
    // at most, kept off its body (out of its chest and belly).
    private void Dangle(ref Vector3 at, ref Vector3 was, Vector3 shoulder, Vector3 chest, Vector3 belly, float dt)
    {
        Vector3 v = (at - was) / Mathf.Max(dt, 0.0001f);
        was = at;
        v += Vector3.down * Gravity * dt;
        v *= Mathf.Exp(-2.2f * dt);
        at += v * dt;
        float most = reach * 0.94f;
        Vector3 arm = at - shoulder;
        if (arm.magnitude > most)
        {
            at = shoulder + arm.normalized * most;
        }
        Vector3[] body = { chest, belly };
        for (int i = 0; i < body.Length; i++)
        {
            Vector3 off = at - body[i];
            if (off.sqrMagnitude < 0.22f * 0.22f && off.sqrMagnitude > 0.0001f)
            {
                at = body[i] + off.normalized * 0.22f;
            }
        }
    }

    // How a dangling hand's turned: its fingers down the arm, its back to the body's front.
    private static Quaternion DangleTurn(Vector3 arm, Quaternion body)
    {
        if (arm.sqrMagnitude < 1e-6f)
        {
            return body;
        }
        Vector3 down = body * Vector3.down;
        return Quaternion.FromToRotation(down, arm.normalized) * body;
    }

    // In a monster's jaws (or on its pick): false once it's to die (its head bitten off a moment ago, or held
    // past the kill).
    private bool InJaws()
    {
        if (eater == null || eater.grabSocket == null)
        {
            return false;
        }
        if (biteAt >= 0f && Time.time - biteAt > 0.6f)
        {
            return false;
        }
        if (Time.time - eatenAt > eater.killSeconds)
        {
            return false;
        }
        Vector3 eyes = eater.grabSocket.position;
        Vector3 face = (eater.face != null ? eater.face : eater.transform).position;
        Vector3 look = face - eyes;
        Quaternion facing = look.sqrMagnitude > 0.0001f ? Quaternion.LookRotation(look, Vector3.up) : standFacing;
        MonsterPickKill pick = eater.PickKill;
        if (pick != null && pick.Ready)
        {
            float up;
            MonsterPickKill.Held held = pick.Victim(Time.time - eatenAt, out up);
            if (held == MonsterPickKill.Held.Down)
            {
                Floored(eyes, face, up, pick);
                return true;
            }
            if (held == MonsterPickKill.Held.OnPick)
            {
                floored = false;
                if (driver != null)
                {
                    driver.rigid = true;
                }
                Vector3 at;
                Quaternion rot;
                Vector3 l;
                Quaternion lRot;
                Vector3 r;
                Quaternion rRot;
                OnPick(eyes, face, pick, out at, out rot, out l, out lRot, out r, out rRot);
                head.SetPositionAndRotation(at, rot);
                leftHand.SetPositionAndRotation(l, lRot);
                rightHand.SetPositionAndRotation(r, rRot);
                return true;
            }
        }
        Hang(eyes, facing);
        return true;
    }

    private void Hang(Vector3 eyes, Quaternion facing)
    {
        floored = false;
        head.SetPositionAndRotation(eyes, facing);
        leftHand.SetPositionAndRotation(eyes + facing * new Vector3(-0.35f, -0.6f, 0.05f), facing);
        rightHand.SetPositionAndRotation(eyes + facing * new Vector3(0.35f, -0.6f, 0.05f), facing);
    }

    // Knocked down by the pick: lying on the floor at the monster's feet, its paws braced on the floor; still
    // coming off the pick (up over 0) it's between the two.
    private void Floored(Vector3 eyes, Vector3 face, float up, MonsterPickKill pick)
    {
        float dt = Mathf.Clamp(Time.deltaTime, 0.0001f, 0.05f);
        float floor;
        if (!Ground(eyes, out floor))
        {
            floor = FloorUnder(eyes).y;
        }
        float low = eyes.y - floor;
        if (low <= stanceH + 0.12f)
        {
            landed = true;
        }
        Vector3 want = new Vector3(eyes.x, floor + 0.12f, eyes.z);
        if (!floored)
        {
            floorEyes = head.position;
            floorVel = Vector3.zero;
            floored = true;
        }
        floorEyes = Vector3.SmoothDamp(floorEyes, want, ref floorVel, 0.07f, 12f, dt);
        shownVel = floorVel;
        Vector3 look = face - floorEyes;
        look.y = 0f;
        Quaternion facing = look.sqrMagnitude > 0.0001f ? Quaternion.LookRotation(look, Vector3.up) : Flat(head.rotation);
        // lying on its back, looking up
        Quaternion lying = facing * Quaternion.Euler(-80f, 0f, 0f);
        Quaternion lean = facing * Quaternion.Euler(14f, 0f, 0f);
        Vector3 at = new Vector3(floorEyes.x, floor, floorEyes.z);
        bool air = floorEyes.y - floor > stanceH + 0.15f;
        StepPaw(ref pawL, -1f, at, facing, floorEyes + lean * shoulderL, air, pawR.stepping, dt);
        StepPaw(ref pawR, 1f, at, facing, floorEyes + lean * shoulderR, air, pawL.stepping, dt);
        Vector3 headPos = floorEyes;
        Quaternion headRot = lying;
        Vector3 lPos = pawL.at;
        Quaternion lRot = pawL.rot;
        Vector3 rPos = pawR.at;
        Quaternion rRot = pawR.rot;
        if (up > 0f)
        {
            Vector3 pa;
            Quaternion pr;
            Vector3 pl;
            Quaternion plr;
            Vector3 prr;
            Quaternion prRot;
            OnPick(eyes, face, pick, out pa, out pr, out pl, out plr, out prr, out prRot);
            float k = Mathf.Clamp01(up);
            headPos = Vector3.Lerp(headPos, pa, k);
            headRot = Quaternion.Slerp(headRot, pr, k);
            lPos = Vector3.Lerp(lPos, pl, k);
            lRot = Quaternion.Slerp(lRot, plr, k);
            rPos = Vector3.Lerp(rPos, prr, k);
            rRot = Quaternion.Slerp(rRot, prRot, k);
        }
        head.SetPositionAndRotation(headPos, headRot);
        leftHand.SetPositionAndRotation(lPos, lRot);
        rightHand.SetPositionAndRotation(rPos, rRot);
    }

    // On the pick: its head 0.58 m from the spike's tip toward where it was held (not under the floor), facing
    // the monster; its hands grip the handle (left at 0.2, right at 0.31 of the way up), braced on the floor
    // as it's let go.
    private void OnPick(Vector3 eyes, Vector3 face, MonsterPickKill pick, out Vector3 at, out Quaternion rot, out Vector3 l, out Quaternion lRot, out Vector3 r, out Quaternion rRot)
    {
        float dt = Mathf.Clamp(Time.deltaTime, 0.0001f, 0.05f);
        Vector3 tip = pick.Tip;
        Vector3 off = eyes - tip;
        if (off.magnitude > 0.58f)
        {
            off = off.normalized * 0.58f;
        }
        at = tip + off;
        float floor = pick.Floor + 0.16f;
        if (at.y < floor)
        {
            at.y = floor;
        }
        Vector3 front = face - at;
        front.y = 0f;
        if (front.sqrMagnitude <= 0.0001f)
        {
            front = head.forward;
            front.y = 0f;
        }
        front = front.sqrMagnitude > 1e-5f ? front.normalized : Vector3.forward;
        if (!pickFrontSet)
        {
            pickFront = front;
            pickFrontSet = true;
        }
        pickFront = Vector3.Slerp(pickFront, front, 1f - Mathf.Exp(-12f * dt));
        Vector3 hang = tip - at;
        Vector3 bodyUp = hang.sqrMagnitude > 1e-5f ? -hang.normalized : Vector3.up;
        if (Mathf.Abs(Vector3.Dot(bodyUp, pickFront)) > 0.9f)
        {
            bodyUp = Vector3.up;
        }
        rot = Quaternion.LookRotation(pickFront, bodyUp);
        Vector3 way = pick.HandleWay;
        Vector3 sl = at + rot * shoulderL;
        Vector3 sr = at + rot * shoulderR;
        Grip(pick.Handle(0.2f), way, sl, true, out l, out lRot);
        Grip(pick.Handle(0.31f), way, sr, false, out r, out rRot);
        // RECOVERY: unsure: past the pick's LetGo (when it lets go of the victim) the hands go to braced on the
        // floor; the build's blend isn't readable, taken as over 0.4 s
        float letGo = Mathf.Clamp01((Time.time - eatenAt - pick.LetGo) / 0.4f);
        if (letGo > 0f)
        {
            Vector3 bl;
            Quaternion blr;
            Vector3 br;
            Quaternion brr;
            Brace(sl, -1f, rot, pick.Floor, out bl, out blr);
            Brace(sr, 1f, rot, pick.Floor, out br, out brr);
            l = Vector3.Lerp(l, bl, letGo);
            r = Vector3.Lerp(r, br, letGo);
            lRot = Quaternion.Slerp(lRot, blr, letGo);
            rRot = Quaternion.Slerp(rRot, brr, letGo);
        }
    }

    // A hand gripping the handle at `on`: 4 cm off it toward the shoulder's side, fingers round it.
    private static void Grip(Vector3 on, Vector3 way, Vector3 shoulder, bool left, out Vector3 at, out Quaternion rot)
    {
        Vector3 w = way.sqrMagnitude > 1e-5f ? way.normalized : Vector3.down;
        Vector3 toShoulder = Vector3.ProjectOnPlane(shoulder - on, w);
        Vector3 side = toShoulder.sqrMagnitude > 1e-5f ? toShoulder.normalized : Vector3.Cross(w, Vector3.up).normalized;
        at = on + side * 0.04f;
        Vector3 fingers = -side;
        rot = Quaternion.LookRotation(fingers, left ? w : -w);
    }

    // A hand braced on the floor below its shoulder (85% of its reach down, 15 cm out), palm down, rolled 18°.
    private void Brace(Vector3 shoulder, float side, Quaternion rot, float floor, out Vector3 at, out Quaternion handRot)
    {
        Quaternion flat = Flat(rot);
        at = shoulder + Vector3.down * (reach * 0.85f) + flat * new Vector3(side * 0.15f, 0f, 0f);
        float onFloor = floor + palmUp;
        if (at.y < onFloor)
        {
            at.y = onFloor;
        }
        handRot = Quaternion.AngleAxis(side * 18f, flat * Vector3.forward) * flat * (side < 0f ? palmDownL : palmDownR);
    }

    private static Vector3 FloorUnder(Vector3 from)
    {
        RaycastHit hit;
        if (Physics.Raycast(from + Vector3.up * 0.1f, Vector3.down, out hit, 8f, Solid, QueryTriggerInteraction.Ignore))
        {
            return hit.point;
        }
        return from;
    }

    // The standing dummy nearest `at` within reach (its head's column, or its paws), and how far.
    public static GillaDummy Nearest(Vector3 at, float reach, out float away)
    {
        away = reach;
        GillaDummy best = null;
        foreach (GillaDummy d in All)
        {
            if (d == null || d.mode != Mode.Standing || d.head == null)
            {
                continue;
            }
            Vector3 headPos = d.head.position;
            float y = Mathf.Clamp(at.y, d.transform.position.y + 0.05f, Mathf.Max(headPos.y, d.transform.position.y + 0.05f));
            float dx = at.x - headPos.x;
            float dz = at.z - headPos.z;
            float dist = Mathf.Max(0f, Mathf.Sqrt(dx * dx + dz * dz + (at.y - y) * (at.y - y)) - 0.12f);
            Transform[] hands = { d.leftHand, d.rightHand };
            for (int i = 0; i < hands.Length; i++)
            {
                if (hands[i] != null)
                {
                    dist = Mathf.Min(dist, Vector3.Distance(hands[i].position, at));
                }
            }
            if (dist < away)
            {
                away = dist;
                best = d;
            }
        }
        return best;
    }

    // Its part (head, arms) nearest the hand within reach, not torn off.
    public bool PartNear(Vector3 hand, float reach, out ApePart part, out float away)
    {
        part = ApePart.Head;
        away = reach;
        (ApePart, Transform)[] parts = { (ApePart.Head, head), (ApePart.ArmL, leftHand), (ApePart.ArmR, rightHand) };
        bool found = false;
        for (int i = 0; i < parts.Length; i++)
        {
            ApePart p = parts[i].Item1;
            Transform t = parts[i].Item2;
            if (t == null || IsTorn(p))
            {
                continue;
            }
            float d = Vector3.Distance(t.position, hand);
            if (d < away)
            {
                found = true;
                away = d;
                part = p;
            }
        }
        return found;
    }

    // ---- held -------------------------------------------------------------------------------------------
    private void Grabbed(PlayerRef by, bool right, Vector3 eyesFromHand)
    {
        if (mode != Mode.Standing)
        {
            return;
        }
        mode = Mode.Held;
        holder = by;
        holderRight = right;
        heldEyes = Vector3.ClampMagnitude(eyesFromHand, HeldEyesMost);
        carrySet = false;
        onBlade2 = false;
        onBlade = false;
        onHook = false;
        dangling = false;
    }

    private void Hooked(PlayerRef by, Vector3 eyesFromPoint)
    {
        if (mode != Mode.Standing)
        {
            return;
        }
        Grabbed(by, true, eyesFromPoint);
        onHook = true;
        GrappleHook hook = HookOf(by);
        if (hook != null && head != null)
        {
            hook.Hold(this, head.position - heldEyes);
        }
    }

    private void Skewered(PlayerRef by, bool right, Vector3 eyesFromPoint, float along, float thick, Quaternion bladeTurn, Quaternion bodyTurn)
    {
        if (mode != Mode.Standing)
        {
            return;
        }
        Grabbed(by, right, eyesFromPoint);
        bladeTook = bladeTurn;
        bodyTook = bodyTurn;
        onBlade = true;
        ride.Begin(along, thick);
        dangling = false;
        loll = head != null ? head.rotation : Quaternion.identity;
    }

    // On its holder's other blade too.
    private void Skewered2(PlayerRef by, bool right, Vector3 eyesFromPoint, float along, float thick, Quaternion bladeTurn)
    {
        if (mode != Mode.Held || holder != by || holderRight == right)
        {
            return;
        }
        heldEyes2 = eyesFromPoint;
        onBlade2 = true;
        bladeTook2 = bladeTurn;
        ride2.Begin(along, thick);
    }

    // Off one blade: off the first, it's on the second alone (that one becomes its hold).
    private void OutOf(PlayerRef by, bool right)
    {
        if (mode != Mode.Held || holder != by)
        {
            return;
        }
        if (holderRight != right)
        {
            onBlade2 = false;
            return;
        }
        holderRight = !holderRight;
        heldEyes = heldEyes2;
        bladeTook = bladeTook2;
        ride = ride2;
        onBlade2 = false;
        dangling = false;
    }

    // That player's grapple hook.
    private GrappleHook HookOf(PlayerRef by)
    {
        return GrappleHook.Of(NetworkApe.Find(by));
    }

    // That player's skewer blades (yours: SkewerBlades.Mine; the build's SkewerBlades.Of for another's, which
    // the project lacks, found on their ape instead).
    private SkewerBlades BladesOf(PlayerRef by)
    {
        if (!Live || (Runner != null && Runner.LocalPlayer == by))
        {
            return SkewerBlades.Mine;
        }
        NetworkApe ape = NetworkApe.Find(by);
        return ape != null ? ape.GetComponentInChildren<SkewerBlades>(true) : null;
    }

    // Let go of (thrown hard, it dies; else it's put down there, going on a little).
    private void Released(Vector3 at, Vector3 velocity)
    {
        if (mode != Mode.Held)
        {
            return;
        }
        GrappleHook hook = HookOf(holder);
        if (hook != null)
        {
            hook.Release(this);
        }
        onHook = false;
        onBlade2 = false;
        onBlade = false;
        ride = default(BladeRide);
        ride2 = default(BladeRide);
        if (velocity.magnitude >= ThrownDies)
        {
            Die(velocity, false);
            return;
        }
        PutDown(at, velocity);
    }

    // Stood back up where it's let down (on the floor under it), righting itself, its paws from where they were.
    private void PutDown(Vector3 at, Vector3 velocity)
    {
        mode = Mode.Standing;
        standFacing = Upright(head != null ? head.rotation : transform.rotation);
        rightedAt = Time.time;
        if (head != null)
        {
            headAt = head.position;
        }
        shownSet = false;
        carrySet = false;
        dangling = false;
        if (leftHand != null)
        {
            pawL = default(Paw);
            pawL.set = true;
            pawL.at = leftHand.position;
            pawL.rot = leftHand.rotation;
        }
        if (rightHand != null)
        {
            pawR = default(Paw);
            pawR.set = true;
            pawR.at = rightHand.position;
            pawR.rot = rightHand.rotation;
        }
        Vector3 feet = at + Vector3.down * stanceH;
        Vector3 floor = FloorUnder(at);
        if (feet.y < floor.y)
        {
            feet.y = floor.y;
        }
        if (Mine)
        {
            transform.SetPositionAndRotation(feet, standFacing);
            vel = Vector3.ClampMagnitude(velocity, 4f);
            yawVel = 0f;
            predict = Vector3.zero;
            return;
        }
        // another headset shows it there at once, until the owner's move comes in
        predict = feet - transform.position;
    }

    public GillaDummy()
    {
        eyeHeight = 1.2f;
        rightedAt = -10f;
        bladeTook = Quaternion.identity;
        bodyTook = Quaternion.identity;
        loll = Quaternion.identity;
        biteAt = -1f;
        hungFrame = -10;
        palmUp = 0.03f;
        chopHeldTill = -10f;
        lastByAt = -100f;
        standFacing = Quaternion.identity;
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ForgetAll()
    {
        All.Clear();
        offline = 0;
    }
}
