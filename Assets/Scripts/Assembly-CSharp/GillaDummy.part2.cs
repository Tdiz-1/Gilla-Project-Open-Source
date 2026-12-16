// ORIGINAL PROJECT ATTRIBUTION
// Please preserve the original developer credits and attribution.
// This project contains substantial restoration, development,
// optimization, and implementation work by the credited developer.
// Future modifications and contributions should retain existing
// attribution and acknowledge the original work.

using System;
using System.Collections.Generic;
using System.Reflection;
using UnityEngine;
using Fusion;

public partial class GillaDummy : NetworkBehaviour
{
    // What another player sends a dummy, at most this often (a budget that refills: GillaNetGuard).
    private const GillaNetGuard.Kind Heeds = (GillaNetGuard.Kind)41;
    private const float HeedRate = 16f;
    private const float HeedBurst = 40f;
    private static MethodInfo burstOf;

    [Rpc(RpcSources.All, RpcTargets.All)]
    public void RPC_Stab(byte section, Vector3 point, float radius, byte does, RpcInfo info = default)
    {
        if (!SaneWound(section, point) || !Real(radius) || radius > 0.5f || !Heard(info, 1))
        {
            return;
        }
        Stabbed((GoreSection)section, point, radius, does);
    }

    [Rpc(RpcSources.All, RpcTargets.All)]
    public void RPC_Tear(byte part, RpcInfo info = default)
    {
        if (part > (byte)ApePart.ArmR || !Heard(info, 1))
        {
            return;
        }
        Torn((ApePart)part);
    }

    [Rpc(RpcSources.All, RpcTargets.All)]
    public void RPC_Rip(PlayerRef by, byte seed, NetworkBool plusInRight, Quaternion rotRight, Quaternion rotLeft, RpcInfo info = default)
    {
        if (!Real(rotRight) || !Real(rotLeft) || !Heard(info, 2))
        {
            return;
        }
        Ripped(by, seed, plusInRight, rotRight, rotLeft);
    }

    [Rpc(RpcSources.All, RpcTargets.All)]
    public void RPC_Blasted(Vector3 velocity, byte torn, NetworkBool apart, byte seed, RpcInfo info = default)
    {
        if (!Real(velocity) || !Heard(info, 2))
        {
            return;
        }
        Blown(Vector3.ClampMagnitude(velocity, 40f), torn, apart, seed);
    }

    [Rpc(RpcSources.All, RpcTargets.All)]
    public void RPC_Eaten(NetworkId monster, RpcInfo info = default)
    {
        if (!Heard(info, 1))
        {
            return;
        }
        NetworkObject obj = null;
        if (Runner != null)
        {
            obj = Runner.FindObject(monster);
        }
        MonsterBrain brain = null;
        if (obj != null)
        {
            brain = obj.GetComponent<MonsterBrain>();
        }
        if (brain != null)
        {
            EatenBy(brain);
        }
    }

    // Whether what that player sent is heeded (the sender's own call always is).
    private bool Heard(RpcInfo info, int cost)
    {
        if (info.IsInvokeLocal || info.Source.IsNone)
        {
            return true;
        }
        for (int i = 0; i < cost; i++)
        {
            if (!GillaNetGuard.Spend(info.Source, Heeds, HeedRate, HeedBurst))
            {
                GillaNetGuard.Ignore(this, "too much at a dummy", 2);
                return false;
            }
        }
        return true;
    }

    private static bool Real(float f)
    {
        return !float.IsNaN(f) && !float.IsInfinity(f);
    }

    private static bool Real(Vector3 v)
    {
        return Real(v.x) && Real(v.y) && Real(v.z) && v.sqrMagnitude < 1e8f;
    }

    private static bool Real(Quaternion q)
    {
        return Real(q.x) && Real(q.y) && Real(q.z) && Real(q.w) && (q.x * q.x + q.y * q.y + q.z * q.z + q.w * q.w) > 0.25f;
    }

    // A section and a point in the body's own space (a body's a couple of metres at most).
    private static bool SaneWound(byte section, Vector3 point)
    {
        return section <= (byte)GoreSection.LegR && Real(point) && point.sqrMagnitude < 16f;
    }

    private void Grabbed(PlayerRef by, bool right, Vector3 eyesFromHand)
    {
        if (mode != Mode.Standing)
        {
            return;
        }
        mode = Mode.Held;
        holder = by;
        holderRight = right;
        heldEyes = Vector3.ClampMagnitude(eyesFromHand, 2.5f);
        vel = Vector3.zero;
        yawVel = 0f;
        predict = Vector3.zero;
    }

    private void Released(Vector3 at, Vector3 velocity)
    {
        if (mode == Mode.Held)
        {
            if (velocity.magnitude >= ThrownDies)
            {
                Die(velocity, false);
                return;
            }
            mode = Mode.Standing;
            Vector3 standAt = FloorUnder(at);
            Vector3 flat = head != null ? Vector3.ProjectOnPlane(head.forward, Vector3.up) : Vector3.zero;
            if (flat.sqrMagnitude > 0.0001f)
            {
                standFacing = Quaternion.LookRotation(flat, Vector3.up);
            }
            // Let down still going a little: it slides on.
            vel = new Vector3(velocity.x, 0f, velocity.z) * 0.5f;
            yawVel = 0f;
            predict = Vector3.zero;
            shownSet = false;
            pawL.set = false;
            pawR.set = false;
            if (Mine)
            {
                transform.SetPositionAndRotation(standAt, standFacing);
            }
        }
    }

    private void Punched(GoreSection section, Vector3 point, bool counts)
    {
        if (mode != Mode.Gone)
        {
            if (tearing == null)
            {
                return;
            }
            GillaWounds wounds = GillaWounds.On(tearing);
            if (wounds == null)
            {
                return;
            }
            if (counts)
            {
                wounds.Add(section, point, -1f);
                Burst(wounds, section, point);
                hits++;
                int toKill = KillCam.Local != null ? KillCam.Local.punchesToKill : 3;
                if (hits < toKill)
                {
                    return;
                }
                Die(Vector3.zero, false);
                return;
            }
            wounds.AddSoon(section, point, true);
        }
    }

    // A punch's spray from the wound (GillaWounds' own, which only it reaches).
    private static void Burst(GillaWounds wounds, GoreSection section, Vector3 point)
    {
        if (burstOf == null)
        {
            burstOf = typeof(GillaWounds).GetMethod("Burst", BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public, null, new Type[] { typeof(GoreSection), typeof(Vector3) }, null);
        }
        if (burstOf != null)
        {
            burstOf.Invoke(wounds, new object[] { section, point });
        }
    }

    private void Stabbed(GoreSection section, Vector3 point, float radius, byte does)
    {
        if (mode != Mode.Gone)
        {
            if (tearing == null)
            {
                return;
            }
            GillaWounds wounds = GillaWounds.On(tearing);
            if (wounds != null)
            {
                wounds.Add(section, point, radius);
            }
            if (does != 0)
            {
                hits++;
                if (does != 2)
                {
                    int toKill = KillCam.Local != null ? KillCam.Local.punchesToKill : 3;
                    if (hits < toKill)
                    {
                        return;
                    }
                }
                Die(Vector3.zero, false);
            }
        }
    }

    private void Torn(ApePart part)
    {
        if (mode != Mode.Gone && tearing != null)
        {
            if (!tearing.IsTorn(part))
            {
                tearing.Tear(part, Vector3.up * 2f + UnityEngine.Random.insideUnitSphere);
                if (part == ApePart.Head)
                {
                    Die(Vector3.zero, false);
                }
            }
        }
    }

    private void Ripped(PlayerRef by, byte seed, bool plusInRight, Quaternion rotRight, Quaternion rotLeft)
    {
        if (mode == Mode.Gone)
        {
            return;
        }
        Die(Vector3.zero, true);
        int id = BodyId;
        GillaCorpse.RipIt(by, id, seed, plusInRight, rotRight, rotLeft, true);
    }

    // Blown apart: the parts the blast took go (a moment later, with everything else's gore), then it
    // dies, and is torn in two when it went apart.
    private void Blown(Vector3 velocity, byte torn, bool apart, byte seed)
    {
        if (mode == Mode.Gone || blown || tearing == null)
        {
            return;
        }
        blown = true;
        int id = BodyId;
        GillaWounds.Later(() =>
        {
            if (this == null || mode == Mode.Gone || tearing == null)
            {
                return;
            }
            ApePart[] parts = new ApePart[] { ApePart.ArmL, ApePart.ArmR, ApePart.Head };
            for (int i = 0; i < parts.Length; i++)
            {
                ApePart part = parts[i];
                if ((NetworkApe.TornBit(part) & torn) != 0 && !tearing.IsTorn(part))
                {
                    tearing.Tear(part, velocity * 0.5f + UnityEngine.Random.insideUnitSphere * 2f);
                }
            }
        });
        GillaWounds.Later(() =>
        {
            if (this != null)
            {
                Die(velocity, false);
            }
        });
        if (apart)
        {
            GillaWounds.Later(() => GillaCorpse.RipSoon(id, seed));
        }
    }

    private void EatenBy(MonsterBrain brain)
    {
        if (mode == Mode.Standing && brain != null)
        {
            eater = brain;
            mode = Mode.Eaten;
            eatenAt = Time.time;
            biteAt = -1f;
        }
    }

    public static void BittenBy(MonsterBrain brain, bool arm)
    {
        GillaDummy[] dummies = All.ToArray();
        for (int i = 0; i < dummies.Length; i++)
        {
            GillaDummy d = dummies[i];
            if (d == null || d.mode != Mode.Eaten || d.eater != brain)
            {
                continue;
            }
            if (arm)
            {
                if (d.tearing != null && !d.tearing.IsTorn(ApePart.ArmR))
                {
                    d.tearing.Tear(ApePart.ArmR, Vector3.up * 2f);
                }
            }
            else if (d.biteAt < 0f)
            {
                d.biteAt = Time.time;
                if (d.tearing != null && !d.tearing.IsTorn(ApePart.Head))
                {
                    d.tearing.Tear(ApePart.Head, Vector3.up * 2f);
                }
            }
        }
    }

    private void Die(Vector3 velocity, bool quiet)
    {
        if (mode == Mode.Gone)
        {
            return;
        }
        mode = Mode.Gone;
        goneAt = Time.time;
        vel = Vector3.zero;
        if (tearing != null)
        {
            int id = BodyId;
            byte tornMask = NetworkApe.TornMask(tearing);
            GillaCorpse corpse = GillaCorpse.Make(tearing, id, tornMask, velocity, quiet);
            GillaModeRound round = GillaModeRound.Current;
            if (corpse != null)
            {
                if (round == null || !round.Live || round.Phase != 1)
                {
                    corpse.GoIn(GillaCorpse.OutOfHunt);
                }
            }
            tearing.gameObject.SetActive(false);
        }
        All.Remove(this);
    }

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
                if (!Live)
                {
                    Destroy(gameObject);
                    return;
                }
                Runner.Despawn(Object);
            }
            return;
        }
        Judge();
        if (refused)
        {
            return;
        }
        if (head == null || leftHand == null || rightHand == null)
        {
            return;
        }
        if (mode != Mode.Held && bladeHold != null)
        {
            bladeHold = null;
            if (Driver != null) Driver.rigid = false;
        }
        if (mode == Mode.Held)
        {
            if (!Hold())
            {
                mode = Mode.Standing;
                shownSet = false;
                pawL.set = false;
                pawR.set = false;
            }
            else
            {
                return;
            }
        }
        if (mode == Mode.Eaten)
        {
            if (!InJaws())
            {
                Die(Vector3.zero, false);
            }
            return;
        }
        if (mode == Mode.Standing)
        {
            float dt = Mathf.Min(Time.deltaTime, 0.05f);
            if (Mine)
            {
                Simulate(dt);
            }
            else
            {
                Predict(dt);
            }
            Stance();
        }
    }

    // on a SKEWER blade: the hold point it's fixed to, and where its eyes are and how it and its body are turned
    // against it; its head and paws hang limp (limpHead, paw*: as if it were dead, though it isn't)
    private Transform bladeHold;
    private Vector3 bladeEyes;
    private Quaternion bladeTurn = Quaternion.identity;
    private Quaternion bladeBody = Quaternion.identity;
    private Quaternion limpHead = Quaternion.identity;
    private readonly Vector3[] pawAt = new Vector3[2];
    private readonly Vector3[] pawGoing = new Vector3[2];
    private const float LimpArm = 0.55f;
    private const float LimpHeadMost = 70f;

    // On a SKEWER blade (the shipped game): its body's fixed to the blade where it went in, turned as it was then,
    // and turns with it (upside down on a tipped blade); it hangs limp as if it were dead (it isn't): its head
    // flops over with gravity and its arms swing from its shoulders.
    private void BladeHang(Transform hold)
    {
        ApeAvatarDriver drv = Driver;
        if (bladeHold != hold)
        {
            bladeHold = hold;
            Quaternion inv = Quaternion.Inverse(hold.rotation);
            bladeEyes = inv * (head.position - hold.position);
            bladeTurn = inv * head.rotation;
            bladeBody = inv * (drv != null ? drv.transform.rotation : head.rotation);
            limpHead = head.rotation;
            pawAt[0] = leftHand.position;
            pawAt[1] = rightHand.position;
            pawGoing[0] = pawGoing[1] = Vector3.zero;
        }
        float dt = Mathf.Clamp(Time.deltaTime, 0.0001f, 0.05f);
        Quaternion body = hold.rotation * bladeBody;
        Vector3 eyes = hold.position + hold.rotation * bladeEyes;
        if (drv != null)
        {
            drv.rigid = true;
            drv.rigidTurn = body;
        }
        // the head flops over with gravity (forward when it's upright), up to LimpHeadMost from how it went in
        Quaternion rest = hold.rotation * bladeTurn;
        Vector3 up = body * Vector3.up;
        Vector3 flop = up + Vector3.down * 1.2f + (body * Vector3.forward) * 0.3f;
        Quaternion sag = Quaternion.identity;
        if (flop.sqrMagnitude > 1e-4f)
        {
            sag = Quaternion.RotateTowards(Quaternion.identity, Quaternion.FromToRotation(up, flop.normalized), LimpHeadMost);
        }
        limpHead = Quaternion.Slerp(limpHead, sag * rest, 1f - Mathf.Exp(-7f * dt));
        head.SetPositionAndRotation(eyes, limpHead);
        // the arms: pendulums from the shoulders (swung by the blade's moves, pulled down by gravity)
        Vector3 down = body * Vector3.down;
        for (int i = 0; i < 2; i++)
        {
            Vector3 shoulder = eyes + body * new Vector3(i == 0 ? -0.22f : 0.22f, -0.32f, 0f);
            Vector3 v = pawGoing[i] + Physics.gravity * dt;
            Vector3 p = pawAt[i] + v * dt;
            Vector3 arm = p - shoulder;
            float len = arm.magnitude;
            if (len > LimpArm)
            {
                Vector3 dir = arm / len;
                p = shoulder + dir * LimpArm;
                float outward = Vector3.Dot(v, dir);
                if (outward > 0f) v -= dir * outward;
            }
            v *= Mathf.Exp(-1.2f * dt);
            pawGoing[i] = Vector3.ClampMagnitude(v, 8f);
            pawAt[i] = p;
            Vector3 hang = p - shoulder;
            Quaternion swing = hang.sqrMagnitude > 1e-6f ? Quaternion.FromToRotation(down, hang.normalized) : Quaternion.identity;
            (i == 0 ? leftHand : rightHand).SetPositionAndRotation(p, swing * body);
        }
    }
    private ApeAvatarDriver driverFound;
    private bool driverLooked;

    private ApeAvatarDriver Driver
    {
        get
        {
            if (!driverLooked)
            {
                driverLooked = true;
                driverFound = GetComponentInChildren<ApeAvatarDriver>(true);
            }
            return driverFound;
        }
    }

    private bool Hold()
    {
        Transform hand;
        Transform holderHead;
        if (MonsterPlayer.Local != null && (!Live || holder == Runner.LocalPlayer))
        {
            hand = MonsterPlayer.Local.HoldPoint(holderRight);
            holderHead = KillCam.Local != null ? KillCam.Local.head : null;
        }
        else
        {
            NetworkApe ape = NetworkApe.Find(holder);
            holderHead = null;
            hand = null;
            if (ape != null)
            {
                hand = ape.HandOf(holderRight);
                holderHead = ape.head;
            }
        }
        bool missing = hand == null;
        if (!missing && SkewerBlades.Riding(hand))
        {
            BladeHang(hand);
            return true;
        }
        bladeHold = null;
        if (Driver != null) Driver.rigid = false;
        if (!missing)
        {
            Vector3 eyes = hand.position + heldEyes;
            Vector3 flat;
            if (holderHead != null)
            {
                flat = Vector3.ProjectOnPlane(holderHead.position - eyes, Vector3.up);
            }
            else
            {
                flat = Vector3.zero;
            }
            Quaternion facing;
            if (flat.sqrMagnitude <= 0.0001f)
            {
                facing = standFacing;
            }
            else
            {
                facing = Quaternion.LookRotation(flat, Vector3.up);
            }
            Hang(eyes, facing);
        }
        return !missing;
    }

    private bool InJaws()
    {
        if (eater == null)
        {
            return false;
        }
        if (eater.grabSocket == null)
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
        Transform face = eater.face != null ? eater.face : eater.transform;
        Vector3 look = face.position - eyes;
        Quaternion facing;
        if (look.sqrMagnitude <= 0.0001f)
        {
            facing = standFacing;
        }
        else
        {
            facing = Quaternion.LookRotation(look, Vector3.up);
        }
        Hang(eyes, facing);
        return true;
    }

    private void Hang(Vector3 eyes, Quaternion facing)
    {
        head.SetPositionAndRotation(eyes, facing);
        leftHand.SetPositionAndRotation(eyes + facing * new Vector3(-0.35f, -0.6f, 0.05f), facing);
        rightHand.SetPositionAndRotation(eyes + facing * new Vector3(0.35f, -0.6f, 0.05f), facing);
    }

    private static Vector3 FloorUnder(Vector3 from)
    {
        RaycastHit hit;
        if (Physics.Raycast(from + Vector3.up * 0.1f, Vector3.down, out hit, 8f, Solid, QueryTriggerInteraction.Ignore))
        {
            return hit.point;
        }
        return from + Vector3.down * 1.2f;
    }

    public static GillaDummy Nearest(Vector3 at, float reach, out float away)
    {
        away = reach;
        GillaDummy best = null;
        foreach (GillaDummy d in All)
        {
            if (d == null || d.mode != Mode.Standing || d.head == null || d.refused)
            {
                continue;
            }
            Vector3 headPos = d.head.position;
            float y = d.transform.position.y + 0.05f;
            if (y <= at.y)
            {
                y = at.y;
                if (headPos.y < at.y)
                {
                    y = headPos.y;
                }
            }
            float dx = at.x - headPos.x;
            float dz = at.z - headPos.z;
            float dist = Mathf.Sqrt(dz * dz + dx * dx + (at.y - y) * (at.y - y)) - 0.12f;
            float best1 = 0f;
            if (dist >= 0f)
            {
                best1 = dist;
            }
            Transform[] hands = new Transform[] { d.leftHand, d.rightHand };
            for (int i = 0; i < hands.Length; i++)
            {
                if (hands[i] != null)
                {
                    float h = Vector3.Distance(hands[i].position, at);
                    if (h <= best1)
                    {
                        best1 = h;
                    }
                }
            }
            if (best1 < away)
            {
                away = best1;
                best = d;
            }
        }
        return best;
    }

    public bool PartNear(Vector3 hand, float reach, out ApePart part, out float away)
    {
        part = ApePart.Head;
        away = reach;
        (ApePart, Transform)[] parts = new (ApePart, Transform)[]
        {
            (ApePart.Head, head),
            (ApePart.ArmL, leftHand),
            (ApePart.ArmR, rightHand)
        };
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

    public GillaDummy()
    {
        eyeHeight = 1.2f;
        biteAt = -1f;
        standFacing = Quaternion.identity;
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ForgetAll()
    {
        All.Clear();
        offline = 0;
        touches.Clear();
        handWas.Clear();
        touchesFrame = -1;
        burstOf = null;
    }
}
