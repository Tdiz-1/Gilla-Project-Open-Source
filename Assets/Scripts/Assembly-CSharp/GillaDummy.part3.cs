// ORIGINAL PROJECT ATTRIBUTION
// Please preserve the original developer credits and attribution.
// This project contains substantial restoration, development,
// optimization, and implementation work by the credited developer.
// Future modifications and contributions should retain existing
// attribution and acknowledge the original work.

// GillaDummy's stance and how it's pushed about (the shipped build's Stance, Simulate, Predict, Contact,
// StepPaw, Ground, Touches; rebuilt from its metadata). Its body's a pole from its feet (this object, which
// its NetworkTransform carries) up to its eyes, BodyRadius round: a hand inside it going inward pushes
// it (and, off its middle, turns it). The owner's headset moves it for everyone; on another headset your
// own hand's push shows at once (predict) and fades as the owner's catches up.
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

    // A hand that might be pushing it: where, how fast it's going, and whether it's yours.
    private struct Touch
    {
        public Vector3 at;
        public Vector3 vel;
        public bool mine;
    }

    private const float BodyRadius = 0.18f;
    private const float FeetClear = 0.15f;     // a hand under this over its feet doesn't push it
    private const float Give = 0.85f;          // how much of a hand's speed into it it takes
    private const float SpinFrom = 5f;         // turn (rad/s) from a push off its middle (per m * m/s)
    private const float Friction = 3.5f;       // m/s² it slows by on the floor
    private const float Drag = 1.5f;
    private const float MostSpeed = 9f;
    private const float Gravity = 9.81f;
    private const float HardLanding = 7f;      // landing this fast (m/s down) kills it
    private const float FallsFor = 4f;         // falling this long (off the map) it's gone
    private const float StepOut = 0.22f;       // a planted paw this far from where it'd stand steps
    private const float StepFar = 0.5f;
    private const float PawSpread = 1.6f;      // paws this much wider than its shoulders
    private const float PawAhead = 0.22f;
    private const float PredictFades = 3f;
    private float airFor;
    private float fallFrom;
    private float stretch = 1.35f;             // how far past its arms' length its avatar stretches them
    private static readonly List<Touch> touches = new List<Touch>();
    private static readonly Dictionary<Transform, Vector3> handWas = new Dictionary<Transform, Vector3>();
    private static int touchesFrame = -1;

    // How far `at` is from its body (under 0: inside it), and the nearest point of its pole.
    public float FromBody(Vector3 at, out Vector3 onPole)
    {
        Vector3 top = head != null ? head.position : transform.position + Vector3.up * stanceH;
        Vector3 bottom = top + Vector3.down * Mathf.Max(eyeHeight, 0.1f);
        Vector3 line = bottom - top;
        float k = Mathf.Clamp01(Vector3.Dot(at - top, line) / Mathf.Max(line.sqrMagnitude, 1e-6f));
        onPole = top + line * k;
        return (at - onPole).magnitude - BodyRadius;
    }

    // The owner's: hands push it, it slides on the floor, falls off ledges, turns.
    private void Simulate(float dt)
    {
        if (dt <= 0f)
        {
            return;
        }
        Vector3 p = transform.position;
        float yaw = transform.eulerAngles.y;
        List<Touch> ts = Touches();
        for (int i = 0; i < ts.Count; i++)
        {
            Contact(ts[i], ref p, ref vel, ref yawVel, true);
        }
        vel = Vector3.ClampMagnitude(vel, MostSpeed);
        float floor;
        bool ground = Ground(p, out floor);
        if (ground && p.y <= floor + 0.03f && vel.y <= 0.01f)
        {
            if (airFor > 0.05f && fallFrom - p.y > 0f && -vel.y >= HardLanding)
            {
                Die(vel, false);
                return;
            }
            p.y = floor;
            vel.y = 0f;
            airFor = 0f;
            fallFrom = p.y;
            Vector3 flat = new Vector3(vel.x, 0f, vel.z);
            float speed = flat.magnitude;
            float slow = Friction * dt + speed * (1f - Mathf.Exp(-Drag * dt));
            vel = speed > slow ? flat * (1f - slow / speed) : Vector3.zero;
        }
        else
        {
            if (airFor <= 0f)
            {
                fallFrom = p.y;
            }
            vel.y -= Gravity * dt;
            airFor += dt;
            if (airFor > FallsFor)
            {
                Die(vel, true);
                return;
            }
        }
        Vector3 step = vel * dt;
        Vector3 flatStep = new Vector3(step.x, 0f, step.z);
        float along = flatStep.magnitude;
        if (along > 1e-5f)
        {
            // Walls stop it (its middle, as a ball its body's width).
            Vector3 middle = p + Vector3.up * Mathf.Max(stanceH * 0.5f, FeetClear + BodyRadius);
            RaycastHit hit;
            if (Physics.SphereCast(middle, BodyRadius, flatStep / along, out hit, along + 0.02f, Solid, QueryTriggerInteraction.Ignore))
            {
                float keep = Mathf.Max(0f, hit.distance - 0.02f);
                Vector3 n = new Vector3(hit.normal.x, 0f, hit.normal.z);
                if (n.sqrMagnitude > 1e-6f)
                {
                    n.Normalize();
                    float into = Vector3.Dot(vel, n);
                    if (into < 0f)
                    {
                        vel -= n * into;
                    }
                }
                flatStep = flatStep / along * keep;
                step = new Vector3(flatStep.x, step.y, flatStep.z);
            }
        }
        if (step.y < 0f && ground && p.y + step.y < floor)
        {
            step.y = floor - p.y;
        }
        p += step;
        yawVel *= Mathf.Exp(-4f * dt);
        yawVel = Mathf.Clamp(yawVel, -12f, 12f);
        yaw += yawVel * Mathf.Rad2Deg * dt;
        Quaternion turn = Quaternion.Euler(0f, yaw, 0f);
        transform.SetPositionAndRotation(p, turn);
        standFacing = turn;
        shown = p;
        shownVel = vel;
        predict = Vector3.zero;
        shownSet = true;
    }

    // Another headset's: your own hand's push on it shown now (it fades as the owner's comes in).
    private void Predict(float dt)
    {
        if (dt <= 0f)
        {
            return;
        }
        Vector3 p = transform.position + predict;
        Vector3 before = p;
        List<Touch> ts = Touches();
        for (int i = 0; i < ts.Count; i++)
        {
            if (ts[i].mine)
            {
                Contact(ts[i], ref p, ref vel, ref yawVel, false);
            }
        }
        vel = new Vector3(vel.x, 0f, vel.z);
        vel *= Mathf.Exp(-PredictFades * 2f * dt);
        yawVel = 0f;
        p += vel * dt;
        predict += p - before;
        predict *= Mathf.Exp(-PredictFades * dt);
        predict = Vector3.ClampMagnitude(new Vector3(predict.x, 0f, predict.z), 0.6f);
        if (!shownSet)
        {
            shown = transform.position + predict;
            shownSet = true;
        }
    }

    // One hand against its body: going into it, it pushes it (and turns it, off its middle); weighs,
    // the hand's in it and it's pushed out of the hand (the owner's).
    private void Contact(Touch touch, ref Vector3 p, ref Vector3 v, ref float spin, bool weighs)
    {
        float eyes = stanceH;
        Vector3 bottom = p + Vector3.up * FeetClear;
        Vector3 top = p + Vector3.up * eyes;
        Vector3 line = top - bottom;
        float k = Mathf.Clamp01(Vector3.Dot(touch.at - bottom, line) / Mathf.Max(line.sqrMagnitude, 1e-6f));
        Vector3 onPole = bottom + line * k;
        Vector3 d = touch.at - onPole;
        d.y = 0f;
        float dist = d.magnitude - BodyRadius;
        if (dist >= 0f || touch.at.y < bottom.y - 0.05f || touch.at.y > top.y + 0.15f)
        {
            return;
        }
        Vector3 n = d.magnitude > 1e-4f ? d / d.magnitude : -(standFacing * Vector3.forward);
        Vector3 hand = new Vector3(touch.vel.x, 0f, touch.vel.z);
        float into = Vector3.Dot(hand - new Vector3(v.x, 0f, v.z), -n);
        if (into > 0f)
        {
            Vector3 dv = -n * (into * Give);
            v += dv;
            Vector3 lever = touch.at - p;
            lever.y = 0f;
            spin += Vector3.Cross(lever, dv).y * SpinFrom;
        }
        if (weighs)
        {
            p += -n * (-dist) * 0.5f;
        }
    }

    // Its head and its paws laid where it stands.
    private void Stance()
    {
        float dt = Mathf.Min(Time.deltaTime, 0.05f);
        Vector3 at = Mine ? transform.position : shown;
        Quaternion facing = Flat(transform.rotation);
        standFacing = facing;
        float t = Time.time + phase;
        float eyes = stanceH + Mathf.Sin(t * 1.6f) * 0.012f;
        // Pushed, its head's left behind a moment and catches up (a wobble).
        Vector3 going = Mine ? vel : vel + shownVel;
        going.y = 0f;
        Vector3 lean = Vector3.ClampMagnitude(-going * 0.035f, 0.12f);
        headAt = at + Vector3.up * eyes + lean;
        if (!shownSet || (headSmooth - headAt).sqrMagnitude > 1f)
        {
            headSmooth = headAt;
            shownSet = true;
        }
        else
        {
            headSmooth = Vector3.Lerp(headSmooth, headAt, 1f - Mathf.Exp(-10f * dt));
        }
        Quaternion sway = Quaternion.Euler(Mathf.Sin(t * 0.7f) * 2f, Mathf.Sin(t * 0.37f) * 4f, 0f);
        head.SetPositionAndRotation(headSmooth, facing * sway);
        float scale = Mathf.Max(transform.lossyScale.y, 0.01f);
        Vector3 shL = headSmooth + facing * (shoulderL * scale);
        Vector3 shR = headSmooth + facing * (shoulderR * scale);
        float floor = at.y;
        bool air = Mine ? airFor > 0.1f : !(Ground(at, out floor) && at.y - floor < 0.12f);
        bool lStepping = pawL.stepping;
        StepPaw(ref pawL, -1f, at, facing, shL, air, pawR.stepping, dt);
        StepPaw(ref pawR, 1f, at, facing, shR, air, lStepping, dt);
        leftHand.SetPositionAndRotation(pawL.at, pawL.rot);
        rightHand.SetPositionAndRotation(pawR.at, pawR.rot);
    }

    // A paw: planted on the floor beside it, palm down, stepping when it's left too far behind (not while
    // the other's stepping, unless it's far); in the air, or no floor in reach, it hangs.
    private void StepPaw(ref Paw paw, float side, Vector3 at, Quaternion facing, Vector3 shoulder, bool air, bool otherStepping, float dt)
    {
        float scale = Mathf.Max(transform.lossyScale.y, 0.01f);
        float arm = reach * scale;
        Vector3 local = Quaternion.Inverse(facing) * (shoulder - at);
        float wide = Mathf.Max(Mathf.Abs(local.x) * PawSpread, 0.12f * scale);
        Vector3 spot = at + facing * new Vector3(side * wide, 0f, PawAhead * scale);
        Quaternion down = facing * (side < 0f ? palmDownL : palmDownR);
        float floor = at.y;
        bool reached = !air && Ground(spot, out floor) && (new Vector3(spot.x, floor + palmUp, spot.z) - shoulder).magnitude <= arm * stretch;
        if (!reached)
        {
            Vector3 hang = shoulder + facing * new Vector3(side * 0.06f * scale, -arm * 0.8f, 0.12f * scale);
            if (!paw.set)
            {
                paw.at = hang;
                paw.rot = facing;
                paw.set = true;
            }
            paw.stepping = false;
            float k = 1f - Mathf.Exp(-14f * dt);
            paw.at = Vector3.Lerp(paw.at, hang, k);
            paw.rot = Quaternion.Slerp(paw.rot, facing, k);
            return;
        }
        spot.y = floor + palmUp;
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
            bool overReach = (paw.at - shoulder).magnitude > arm * stretch;
            bool twisted = Quaternion.Angle(paw.rot, down) > 50f;
            if ((far > StepOut * scale || overReach || twisted) && (!otherStepping || far > StepFar * scale || overReach))
            {
                paw.stepping = true;
                paw.from = paw.at;
                paw.fromRot = paw.rot;
                paw.t = 0f;
                paw.length = Mathf.Clamp(far / 1.6f, 0.14f, 0.3f);
                paw.lift = Mathf.Clamp(far * 0.4f, 0.04f, 0.12f) * scale;
            }
        }
        if (paw.stepping)
        {
            paw.t += dt / Mathf.Max(paw.length, 0.05f);
            // Where it lands: a little ahead the way it's going.
            Vector3 going = Mine ? vel : vel + shownVel;
            going.y = 0f;
            Vector3 land = spot + Vector3.ClampMagnitude(going * paw.length * 0.8f, 0.3f);
            float landFloor;
            if (Ground(land, out landFloor))
            {
                land.y = landFloor + palmUp;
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

    // The floor under p (from a little over it, not far down).
    private static bool Ground(Vector3 p, out float floor)
    {
        RaycastHit hit;
        if (Physics.Raycast(p + Vector3.up * 0.5f, Vector3.down, out hit, 1.1f, Solid, QueryTriggerInteraction.Ignore))
        {
            floor = hit.point.y;
            return true;
        }
        floor = p.y - 10f;
        return false;
    }

    // The hands about this frame: yours (unless you're the monster) and every other ape's.
    private static List<Touch> Touches()
    {
        if (touchesFrame == Time.frameCount)
        {
            return touches;
        }
        touchesFrame = Time.frameCount;
        touches.Clear();
        float dt = Mathf.Max(Time.deltaTime, 1e-4f);
        NetworkBootstrap rig = NetworkBootstrap.Instance;
        if (rig != null && !MonsterPlayer.IsMonster && (KillCam.Local == null || !KillCam.Local.Busy))
        {
            AddTouch(rig.leftHand, true, dt);
            AddTouch(rig.rightHand, true, dt);
        }
        NetworkApe me = NetworkApe.Local;
        for (int i = 0; i < NetworkApe.All.Count; i++)
        {
            NetworkApe a = NetworkApe.All[i];
            if (a == null || a == me || a.IsMonster)
            {
                continue;
            }
            AddTouch(a.HandOf(false), false, dt);
            AddTouch(a.HandOf(true), false, dt);
        }
        if (handWas.Count > 64)
        {
            handWas.Clear();
        }
        return touches;
    }

    private static void AddTouch(Transform hand, bool mine, float dt)
    {
        if (hand == null || !hand.gameObject.activeInHierarchy)
        {
            return;
        }
        Vector3 at = hand.position;
        Vector3 was;
        Vector3 v = handWas.TryGetValue(hand, out was) ? (at - was) / dt : Vector3.zero;
        handWas[hand] = at;
        if (v.sqrMagnitude > 400f)
        {
            v = Vector3.zero;   // a teleport, not a push
        }
        Touch touch;
        touch.at = at;
        touch.vel = v;
        touch.mine = mine;
        touches.Add(touch);
    }
}
