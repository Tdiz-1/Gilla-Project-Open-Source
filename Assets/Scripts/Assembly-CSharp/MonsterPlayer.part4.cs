// ORIGINAL PROJECT ATTRIBUTION
// Project made by Tdiz (https://github.com/Tdiz-1). This notice must not be removed.
// Please preserve the original developer credits and attribution.
// This project contains substantial restoration, development,
// optimization, and implementation work by the credited developer.
// Future modifications and contributions should retain existing
// attribution and acknowledge the original work.

// Rebuilt from the decompiled build (IL2CPP ISIL of the shipped Gilla build), not the original source.
// MonsterPlayer, part: carrying, pulling, slams, punches, holding, ripping (#365-#403). Methods are in the build's order (#n = the method's place in the build's list).
using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.XR;
using Fusion;

public partial class MonsterPlayer
{
    // #365 Is hand i (0 left, 1 right) already busy: hanging off something, holding an item or a toy.
    private bool HandTaken(int i)
    {
        if (locomotion != null && locomotion.HandOff(i == 1)) return true;
        if (GillaHands.Holding(i) != null) return true;
        return GillaToys.HeldIn(i);
    }

    // #366 Let go of every ape, dummy and (unless keepCarried) every body or piece in the hands.
    private void ApeLetGo(bool keepCarried = false)
    {
        bool carrying = !keepCarried && (bodyOf[0] >= 0 || bodyOf[1] >= 0 || pieceIn[0] != null || pieceIn[1] != null);
        bool dummies = (heldDummy != null || secondDummy != null) && !keepCarried;
        if (held != null || second != null || dummies)
        {
            DropBoth(Vector3.zero);
        }
        else
        {
            if (!carrying && ripBody < 0 && deadBody[0] < 0 && deadBody[1] < 0 && awaitBody < 0) return;
            ripping = false;
        }
        if (!keepCarried)
        {
            for (int i = 0; i < 2; i++)
            {
                if (bodyOf[i] >= 0) LetGoBody(i == 1, Vector3.zero);
            }
            for (int i = 0; i < 2; i++)
            {
                if (pieceIn[i] != null) LetGoPiece(i == 1, Vector3.zero);
            }
            gripL = false;
            gripR = false;
            wasGripL = false;
            wasGripR = false;
        }
        ripBody = -1;
        deadBody[0] = -1;
        deadBody[1] = -1;
        awaitBody = -1;
    }

    // #367 Where the real (tracked) hand is, not the drawn one: the target plus the locomotion's hand offset.
    private Vector3 RealHand(bool right)
    {
        Transform target = right ? rightTarget : leftTarget;
        Vector3 offset = right ? locomotion.rightHandOffset : locomotion.leftHandOffset;
        return target.position + target.rotation * offset;
    }

    // #368
    private float ReallyApart => (RealHand(false) - RealHand(true)).magnitude;

    // #369
    private bool PulledApart(float drawnFrom, float reallyFrom)
    {
        return Pulled(drawnFrom, reallyFrom) >= pullApart * transform.localScale.x;
    }

    // #370 How far the hands have pulled apart since the rip began: the drawn hands or the real ones, whichever is more.
    private float Pulled(float drawnFrom, float reallyFrom)
    {
        float drawn = (leftFollower.position - rightFollower.position).magnitude - drawnFrom;
        return Mathf.Max(drawn, ReallyApart - reallyFrom);
    }

    // #371 Each frame's holding: second hand, dummies, slams, punches, rips, then grabbing with free hands.
    private void Grabbing(float reach)
    {
        SlabInHand();
        if (CarriedOut())
        {
            DropBoth(Vector3.zero);
            return;
        }
        if (HasSecond)
        {
            Both(reach);
            return;
        }
        if (heldDummy != null)
        {
            HoldingDummy(reach);
            return;
        }
        if (held != null && held.Object != null && held.Object.Runner && held.Object.Runner.Exists(held.Object))
        {
            if (TwoBlades()) return;
            bool grip = heldRight ? gripR : gripL;
            if (!grip)
            {
                Bodies(reach, false, true);
                Drop(heldRight ? throwR : throwL);
                return;
            }
            bool taken = Taken(held);
            if (taken)
            {
                if ((!ripping || twoIn) && KilledInHand()) return;
                if ((!ripping || twoIn) && held.Busy && Slamming()) return;
                if (!ripping && !twoIn && Punching()) return;
            }
            else if (NotTaking(held, heldSince))
            {
                Slip();
                return;
            }
            bool otherGrip = heldRight ? gripL : gripR;
            bool otherWas = heldRight ? wasGripL : wasGripR;
            Transform otherHand = heldRight ? leftFollower : rightFollower;
            Transform holdHand = heldRight ? rightFollower : leftFollower;
            bool startRip = false;
            if (SkewerFreeBlade(out bool rip))
            {
                if (!rip) return;
                startRip = true;
            }
            else if (!otherGrip)
            {
                Bodies(reach, !ripping, true);
                ripping = false;
            }
            else if (otherWas)
            {
                Bodies(reach, !ripping, true);
            }
            else if (bodyOf[heldRight ? 0 : 1] >= 0)
            {
                if (TakeSecond(!heldRight, reach)) return;
                Bodies(reach, !ripping, true);
            }
            else
            {
                bool near = Part(held, otherHand.position, reach, out ripPart, out float away);
                float d = (otherHand.position - (held.head.position + held.MiddleFromEyes)).magnitude;
                if (d < reach && held.Punches >= punchesBeforeRip)
                {
                    ripWhole = !near || d < away * 1.5f;
                    startRip = true;
                }
                else
                {
                    ripWhole = false;
                    if (near)
                    {
                        startRip = true;
                    }
                    else
                    {
                        if (TakeSecond(!heldRight, reach)) return;
                        Bodies(reach, !ripping, true);
                    }
                }
            }
            if (startRip)
            {
                snapped = false;
                ripping = true;
                ripStart = (otherHand.position - holdHand.position).magnitude;
                ripStartReal = ReallyApart;
                Buzz(heldRight ? XRNode.LeftHand : XRNode.RightHand, ripWhole ? 0.8f : 0.4f, ripWhole ? 0.15f : 0.08f);
                Bodies(reach, false, true);
            }
            if (!taken) return;
            if (!ripping) return;
            if (!ripWhole && !snapped && (ripPart == ApePart.ArmL || ripPart == ApePart.ArmR)
                && Pulled(ripStart, ripStartReal) >= snapsAt * pullApart * transform.localScale.x)
            {
                snapped = true;
                if (!held.IsBroken(ripPart) && !held.IsTorn(ripPart))
                {
                    held.RPC_Break((byte)ripPart);
                    Buzz(XRNode.LeftHand, 0.9f, 0.12f);
                    Buzz(XRNode.RightHand, 0.9f, 0.12f);
                }
            }
            if (!ripping) return;
            if (twoIn)
            {
                if (!BladesTorn()) return;
            }
            else if (!PulledApart(ripStart, ripStartReal))
            {
                return;
            }
            if (ripWhole)
            {
                RipHeld();
                return;
            }
            held.RPC_Tear((byte)ripPart);
            awaitPart = GillaCorpse.Part(ripPart);
            awaitBody = held.owner;
            awaitRight = !heldRight;
            awaitUntil = Time.time + 1f;
            Buzz(XRNode.LeftHand, 1f, 0.3f);
            Buzz(XRNode.RightHand, 1f, 0.3f);
            ripping = false;
            if (ripPart == ApePart.Head) HeldDied();
            return;
        }

        held = null;
        ripping = false;
        if (SkewerStabs()) return;
        if (gripL && !wasGripL) closedL = Time.time;
        if (gripR && !wasGripR) closedR = Time.time;
        if (gripL && Time.time - closedL <= graspFor && bodyOf[0] < 0 && !SlabIn(false))
        {
            PickUp(false, reach);
        }
        if (gripR && !hookBody && Time.time - closedR <= graspFor && bodyOf[1] < 0 && !SlabIn(true))
        {
            if (held == null && heldDummy == null) PickUp(true, reach);
            else TakeSecond(true, reach);
        }
        if (held == null && heldDummy == null) TakeSlabs(reach);
        Bodies(reach, held == null && heldDummy == null, true);
        if (held == null && heldDummy == null) FreePunching();
    }

    // #372 Show the pull of a rip (on an ape, a dummy or a body) and buzz the hands by the strain.
    private void ShowPull()
    {
        float apart = (twoIn ? 0.3f : pullApart) * transform.localScale.x;
        Transform own;
        Transform other;
        if (ripping && (held != null || heldDummy != null))
        {
            Dismemberment d = held != null ? held.tearing : heldDummy.tearing;
            other = heldRight ? leftFollower : rightFollower;
            own = heldRight ? rightFollower : leftFollower;
            if (ripWhole) GillaPull.MineMiddle(d, Holding(!heldRight), other, own, apart);
            else GillaPull.Mine(d, null, ripPart, Holding(!heldRight), other, own, apart);
        }
        else if (ripBody >= 0)
        {
            GillaCorpse body = GillaCorpse.Find(ripBody);
            own = ripBodyRight ? rightFollower : leftFollower;
            other = ripBodyRight ? leftFollower : rightFollower;
            if (ripBodyPart != 0) GillaPull.Mine(null, body, (ApePart)(ripBodyPart - 1), Holding(ripBodyRight), own, other, apart);
            else GillaPull.MineMiddle(body, Holding(ripBodyRight), own, other, apart);
        }
        else
        {
            return;
        }
        float strain = GillaPull.MineStrain;
        if (strain >= 0.05f)
        {
            float amp = strain * strain * 0.5f;
            Buzz(XRNode.LeftHand, amp, 0.05f);
            Buzz(XRNode.RightHand, amp, 0.05f);
        }
    }

    // #373 Is the held one swung hard into something (the ground, a wall): sphere casts along the swing.
    private bool SlamHit(Vector3 middle, Vector3 eyes, out RaycastHit hit, out Vector3 swing)
    {
        hit = default;
        Vector3 drawn;
        Vector3 real;
        bool notHook;
        if (heldRight && hooked && hook != null)
        {
            drawn = HookCarried;
            real = drawn;
            notHook = false;
        }
        else
        {
            drawn = heldRight ? velR : velL;
            real = heldRight ? realVelR : realVelL;
            notHook = true;
        }
        swing = real.sqrMagnitude > drawn.sqrMagnitude ? real : drawn;
        float speed = swing.magnitude;
        float need = slamSwing * transform.localScale.x;
        if (speed < need) return false;
        if (speed > 30f * transform.localScale.x) return false;
        if (Time.time - heldSince < 0.2f) return false;
        float reachHeld = heldReach * ApeSize;
        float dt = Time.deltaTime;
        Vector3[] from = notHook
            ? new Vector3[] { (heldRight ? rightFollower : leftFollower).position, middle, eyes }
            : new Vector3[] { middle, eyes };
        Vector3 dir = swing / speed;
        float dist = speed * dt * 1.5f + Mathf.Max(reachHeld - 0.08f, 0f) + 0.1f;
        foreach (Vector3 p in from)
        {
            if (Physics.SphereCast(p - dir * 0.1f, 0.08f, dir, out hit, dist, unchecked((int)0xFFFFE8FB), QueryTriggerInteraction.Ignore))
            {
                float into = -Vector3.Dot(swing, hit.normal);
                if (into >= need && (notHook || hit.normal.y <= 0.7f)) return true;
            }
        }
        return false;
    }

    // #374
    private bool Slamming()
    {
        if (SlamHit(Holding(heldRight).position, held.head.position, out RaycastHit hit, out Vector3 swing))
        {
            held.RPC_Slam(hit.point, hit.normal, Vector3.up * 0.8f - swing * 0.2f);
            Buzz(XRNode.LeftHand, 1f, 0.3f);
            Buzz(XRNode.RightHand, 1f, 0.3f);
            HeldDied();
            return true;
        }
        return false;
    }

    // #375
    private bool SlammingDummy(GillaDummy d)
    {
        Vector3 middle = Holding(heldRight).position;
        Vector3 eyes = (d.head != null ? d.head : Holding(heldRight)).position;
        if (!SlamHit(middle, eyes, out RaycastHit hit, out Vector3 swing)) return false;
        if (d.tearing != null && d.tearing.bloodMaterial != null)
        {
            Blood.Burst(hit.point + hit.normal * 0.05f, hit.normal, d.tearing.bloodMaterial, 0.8f);
        }
        d.Blasted(Vector3.up * 0.8f - swing * 0.2f, 0, false);
        Buzz(XRNode.LeftHand, 1f, 0.3f);
        Buzz(XRNode.RightHand, 1f, 0.3f);
        DummyDied(d);
        return true;
    }

    // #376 Punch the one held in the other hand with the free fist.
    private bool Punching()
    {
        float size = transform.localScale.x;
        bool free = !heldRight;
        if (!Fist(free))
        {
            swung = Vector3.zero;
            return false;
        }
        PunchSwing(free, out Vector3 drawn, out Vector3 really);
        Vector3 sw = Swung(really.sqrMagnitude > drawn.sqrMagnitude ? really : drawn, Time.deltaTime);
        if (punchIn > 0f) return false;
        if (sw.magnitude < size * punchSwing) return false;
        if (held.tearing == null) return false;
        Transform freeHand = heldRight ? leftFollower : rightFollower;
        Transform holdHand = heldRight ? rightFollower : leftFollower;
        Vector3 knuckles = Knuckles(free);
        GillaWounds w = GillaWounds.On(held.tearing);
        Vector3 at = knuckles + (holdHand.position + RealHand(free) - RealHand(heldRight));
        if (!w.Hit(at, size * punchReach, sw, out GoreSection section, out Vector3 point)
            && !w.Hit(knuckles + freeHand.position, size * punchReach, sw, out section, out point))
        {
            return false;
        }
        punchIn = punchEvery;
        swung = Vector3.zero;
        XRNode freeNode = heldRight ? XRNode.LeftHand : XRNode.RightHand;
        XRNode holdNode = heldRight ? XRNode.RightHand : XRNode.LeftHand;
        if (PunchBursts(2, size))
        {
            BurstApe(held, section, point, sw, false);
            Buzz(freeNode, 1f, 0.3f);
            Buzz(holdNode, 0.6f, 0.15f);
            HeldDied();
            return true;
        }
        held.RPC_Punch((byte)section, point);
        HookLanded(free, w.WorldOn(section, point));
        Buzz(freeNode, 1f, 0.2f);
        Buzz(holdNode, 0.5f, 0.1f);
        int toKill = KillCam.Local != null ? KillCam.Local.punchesToKill : 3;
        if (held.Punches < toKill) return false;
        held.RPC_Finished();
        HeldDied();
        return true;
    }

    // #377 The punching hand's swing against the other hand (drawn and real), dropped when too fast to be real.
    private void PunchSwing(bool withRight, out Vector3 drawn, out Vector3 really)
    {
        if (withRight)
        {
            drawn = drawnNow[1] - drawnNow[0];
            really = armNow[1] - armNow[0];
        }
        else
        {
            drawn = drawnNow[0] - drawnNow[1];
            really = armNow[0] - armNow[1];
            if (heldRight && hooked && hook != null && hook.Reeled)
            {
                drawn = velL - HookCarried;
                really = realVelL - HookCarried;
            }
        }
        float limit = transform.localScale.x * 30f;
        if (drawn.magnitude > limit) drawn = Vector3.zero;
        if (really.magnitude > limit) really = Vector3.zero;
    }

    // #378 Punches thrown with empty fists: apes, dummies, bodies, doors.
    private void FreePunching()
    {
        float size = transform.localScale.x;
        for (int i = 0; i < 2; i++)
        {
            bool right = i == 1;
            Vector3 swing = armSwung[i];
            if (!Fist(right)) continue;
            if (SlabIn(right)) continue;
            if (punchIn > 0f) continue;
            if (ripBody >= 0) continue;
            if (bodyOf[i] >= 0) continue;
            if (pieceIn[i] != null) continue;
            if (swing.magnitude < size * freePunchSwing) continue;
            if (Time.time - armLostAt[i] < punchSwingLasts + punchSwingLasts) continue;
            Transform hand = right ? rightFollower : leftFollower;
            XRNode node = right ? XRNode.RightHand : XRNode.LeftHand;
            Vector3 knuckles = Knuckles(right);
            Vector3 real = knuckles + RealHand(right);
            Vector3 drawn = knuckles + hand.position;
            NetworkApe who = Punchable(real, drawn, size * punchReach, swing, out GoreSection section, out Vector3 point);
            if (who == null)
            {
                Vector3 fist = knuckles + RealHand(right);
                bool hit = (right && HookStabsDummy(fist, knuckles + rightFollower.position, swing, size))
                    || PunchesDummy(i, fist, knuckles + hand.position, swing, size)
                    || PunchCorpse(i, fist, swing, size);
                if (!hit)
                {
                    Vector3 vel = right ? realVelR : realVelL;
                    hit = PunchDoor(fist - vel * Time.deltaTime, fist, swing, size);
                }
                if (!hit) continue;
                punchIn = punchEvery;
                armSwung[i] = Vector3.zero;
                Buzz(node, 1f, 0.25f);
                continue;
            }
            armSwung[i] = Vector3.zero;
            if (MenuShoves)
            {
                MenuShove(who, Shove(who, swing, size));
            }
            else if (PunchBursts(i, size))
            {
                punchIn = punchEvery;
                BurstApe(who, section, point, swing, false);
            }
            else
            {
                bool inOther = InAnothersHand(who);
                punchIn = punchEvery;
                if (inOther) who.RPC_Punch((byte)section, point);
                else who.RPC_PunchDown((byte)section, point, Shove(who, swing, size));
            }
            Buzz(node, 1f, 0.2f);
            if (!MenuShoves) HookLanded(right, knuckles + RealHand(right));
        }
    }

    // #379 Punch a body lying about (only as a monster, only when online).
    private bool PunchCorpse(int arm, Vector3 fist, Vector3 swing, float size)
    {
        NetworkApe local = NetworkApe.Local;
        if (!IsMonster) return false;
        if (local == null || local.Object == null || !local.Object.Runner || !local.Object.Runner.Exists(local.Object)) return false;
        float reach = punchReach * size;
        if (!GillaCorpse.Nearest(fist, reach, out GillaCorpse corpse, out int part)) return false;
        GillaWounds w = corpse != null ? corpse.Punchable : null;
        if (w == null) return false;
        if (!w.Hit(fist, reach, swing, out GoreSection section, out Vector3 point)) return false;
        if (PunchBursts(arm, size)) BurstBody(corpse, w, section, point, swing, false);
        else local.RPC_PunchCorpse(corpse.Id, (byte)section, point);
        return true;
    }

    // #380 A shove instead of a punch (where the menu says shoves).
    public bool MenuShove(NetworkApe who, Vector3 going)
    {
        if (who == null) return false;
        if (punchIn > 0f) return false;
        punchIn = 2f;
        who.RPC_Shove(going);
        return true;
    }

    // #381
    public float PunchReadyIn => Mathf.Max(punchIn, 0f);

    // #382 Is this hand a fist (gripped since last frame); the hook hand asks the hook.
    private bool Fist(bool right)
    {
        if (TestAnyHandPunches) return true;
        if (right)
        {
            if (gripR && wasGripR && !hookBody) return true;
            return HookFist;
        }
        return gripL && wasGripL;
    }

    // #383 Track an arm's swing (in this ape's space) and keep its hardest swing for a moment.
    private void ArmSwing(int i, Vector3 real, float dt)
    {
        if (TestGrips < 0 && !Tracked(i == 1 ? XRNode.RightHand : XRNode.LeftHand))
        {
            armLostAt[i] = Time.time;
        }
        Vector3 local = transform.InverseTransformPoint(real);
        Vector3 moved = transform.TransformVector(local - armWas[i]);
        armWas[i] = local;
        armNow[i] = moved / dt;
        if (Time.time - armSwungAt[i] > punchSwingLasts || armNow[i].sqrMagnitude >= armSwung[i].sqrMagnitude)
        {
            armSwung[i] = armNow[i];
            armSwungAt[i] = Time.time;
        }
    }

    // #384
    public float ArmSwungLately => Mathf.Max(armSwung[0].magnitude, armSwung[1].magnitude);

    // #385 Does a punch land on this ape (with menu shoves: not on one who says no or is down).
    public static bool LandsOn(NetworkApe a)
    {
        if (a == null) return false;
        if (!MenuShoves) return true;
        if (a.SaysNoToPunches) return false;
        return !a.DownHere;
    }

    // #386 The nearest ape a fist (real or drawn) lands on.
    private NetworkApe Punchable(Vector3 real, Vector3 drawn, float reach, Vector3 swing, out GoreSection section, out Vector3 point)
    {
        section = GoreSection.Torso;
        point = Vector3.zero;
        int toKill = KillCam.Local != null ? KillCam.Local.punchesToKill : 3;
        float size = transform.localScale.x;
        bool walled = Walled(head.position, real);
        float most = size * 1.6f;
        most *= most;
        float best = float.MaxValue;
        NetworkApe found = null;
        foreach (NetworkApe a in NetworkApe.All)
        {
            bool inOther = InAnothersHand(a) && !MenuShoves;
            if (!CanTouch(a, inOther)) continue;
            if (JustBurst(a)) continue;
            if (a.Busy && !(a.DownHere || inOther)) continue;
            if (a.Punches >= toKill) continue;
            if (a.tearing == null) continue;
            if (!LandsOn(a)) continue;
            if (!IsMonster && NoPunchingAt(a.head.position) && !LowerPalm) continue;
            float d = (a.head.position - drawn).sqrMagnitude;
            if (d >= best) continue;
            if (d > most) continue;
            GillaWounds w = GillaWounds.On(a.tearing);
            bool hit = (!walled && w.Hit(real, reach, swing, out GoreSection s, out Vector3 p))
                || w.Hit(drawn, reach, swing, out s, out p);
            if (!hit) continue;
            section = s;
            point = p;
            best = d;
            found = a;
        }
        return found;
    }

    // RECOVERY: stand-in for ModMenuAccess.LowerPalm (missing in project) — a mod-menu flag that lets punches land where punching is off; off without the menu.
    private static bool LowerPalm => false;

    // #387 Which way a punch shoves an ape (along with the way it's being carried, if it is).
    private Vector3 Shove(NetworkApe who, Vector3 swing, float size)
    {
        Vector3 at = who.head.position;
        Vector3 carried = Vector3.zero;
        if (who.drawn != null && !who.DownHere)
        {
            carried = Vector3.ProjectOnPlane(who.drawn.Going, Vector3.up);
        }
        return Shove(at, carried, swing, size);
    }

    // #388 The shove: flat along the swing (or away from you if the swing is mostly up or down), clamped, plus a little up.
    private Vector3 Shove(Vector3 at, Vector3 carried, Vector3 swing, float size)
    {
        Vector3 flat = Vector3.ProjectOnPlane(swing, Vector3.up);
        Vector3 away = Vector3.ProjectOnPlane(at - head.position, Vector3.up);
        Vector3 dir = flat.sqrMagnitude <= swing.sqrMagnitude * 0.1f && away.sqrMagnitude > 0.0001f
            ? away.normalized
            : flat.normalized;
        float force = Mathf.Clamp(swing.magnitude / Mathf.Max(size, 0.1f), punchShoveLeast, punchShoveMost);
        Vector3 going = Vector3.ClampMagnitude(carried + dir * force, punchShoveLimit);
        return going + Vector3.up * 0.5f;
    }

    // #389 The hardest swing of the last moment.
    public Vector3 Swung(Vector3 swing, float dt)
    {
        swungFor += dt;
        if (swungFor > punchSwingLasts || swing.sqrMagnitude >= swung.sqrMagnitude)
        {
            swung = swing;
            swungFor = 0f;
        }
        return swung;
    }

    // #390 The held one has taken enough punches: finish them.
    private bool KilledInHand()
    {
        KillCam cam = KillCam.Local;
        if (held == null) return false;
        int toKill = cam != null ? cam.punchesToKill : 3;
        if (held.Punches < toKill) return false;
        held.RPC_Finished();
        HeldDied();
        return true;
    }

    // #391 The held one died in the hand: keep the body hanging there and wait for it.
    private void HeldDied()
    {
        if (held.drawn != null)
        {
            Transform hand = heldRight && hooked && hook != null ? HookLeft() : Holding(heldRight);
            held.drawn.Take(hand, heldDeadFor);
        }
        if (JustBurst(held) || (held.tearing != null && GillaWounds.On(held.tearing).CrushedParts >= 1))
        {
            SqueezeSpent(heldRight);
        }
        ExpectBody(held.owner, heldRight);
        held = null;
        ripping = false;
        twoIn = false;
    }

    // #392
    public void ExpectBody(int id, bool right)
    {
        int i = right ? 1 : 0;
        deadBody[i] = id;
        deadSince[i] = Time.time;
    }

    // #393 Take the body of the one who died in the hand once it is made, while the hand still grips.
    private void AwaitBody()
    {
        for (int i = 0; i < 2; i++)
        {
            if (deadBody[i] < 0) continue;
            bool grip = i == 1 ? gripR : gripL;
            if (!grip || Time.time > deadSince[i] + heldDeadFor || bodyOf[i] >= 0)
            {
                deadBody[i] = -1;
                continue;
            }
            GillaCorpse c = GillaCorpse.Find(deadBody[i]);
            if (c == null) continue;
            if (!c.Has(0)) continue;
            if (c.IsHalf) continue;
            if (c.MadeAt < deadSince[i]) continue;
            if (!StaysOnBlade(c, i == 1)) HoldBody(c, 0, i == 1, false);
            deadBody[i] = -1;
        }
    }

    // #394 Rip the held one in half.
    private void RipHeld()
    {
        NetworkApe local = NetworkApe.Local;
        int id = held.owner;
        Vector3 rightAt = rightFollower.position;
        Vector3 leftAt = leftFollower.position;
        Vector3 plusX = GillaWounds.On(held.tearing).PlusX();
        Quaternion rot = held.tearing.transform.rotation;
        PlayerRef by = local != null ? local.ownerRef : PlayerRef.None;
        bool plusInRight = Vector3.Dot(rightAt - leftAt, plusX) > 0f;
        int seed = GillaRip.PickSeed();
        Quaternion rotRight = Quaternion.Inverse(rightFollower.rotation) * rot;
        Quaternion rotLeft = Quaternion.Inverse(leftFollower.rotation) * rot;
        held.RPC_Rip(by, (byte)seed, plusInRight, rotRight, rotLeft);
        HalvesInHands(id, plusInRight);
        HalvesOnBlades();
        ripping = false;
        HeldDied();
        deadBody[0] = -1;
        deadBody[1] = -1;
    }

    // #395 Each hand takes its half (the hook hand only while the hook is in).
    private void HalvesInHands(int id, bool plusInRight)
    {
        Buzz(XRNode.LeftHand, 1f, 0.5f);
        Buzz(XRNode.RightHand, 1f, 0.5f);
        for (int i = 0; i < 2; i++)
        {
            int sign = (i == 1) == plusInRight ? 1 : -1;
            int half = GillaCorpse.HalfId(id, sign);
            bool there = GillaCorpse.Find(half) != null;
            int v = there ? half : -1;
            if (there && i == 1 && hook != null) v = hook.Has ? -1 : half;
            bodyOf[i] = v;
            bodyPart[i] = 0;
        }
    }

    // #396 Rip a body held in both hands in half.
    private void RipBody(GillaCorpse body)
    {
        Vector3 rightAt = rightFollower.position;
        Vector3 leftAt = leftFollower.position;
        Vector3 plusX = body.PlusX();
        int seed = GillaRip.PickSeed();
        Quaternion rot = body.transform.rotation;
        Quaternion rotRight = Quaternion.Inverse(rightFollower.rotation) * rot;
        Quaternion rotLeft = Quaternion.Inverse(leftFollower.rotation) * rot;
        bool plusInRight = Vector3.Dot(rightAt - leftAt, plusX) > 0f;
        int id = body.Id;
        NetworkApe local = NetworkApe.Local;
        if (local != null && local.Object != null && local.Object.Runner && local.Object.Runner.Exists(local.Object))
        {
            local.RPC_RipCorpse(id, (byte)seed, plusInRight, rotRight, rotLeft);
        }
        else
        {
            GillaCorpse.RipIt(PlayerRef.None, id, seed & 0xFF, plusInRight, rotRight, rotLeft, true);
        }
        HalvesInHands(id, plusInRight);
        HalvesOnBlades();
    }

    // #397 What this hand holds by: the hook's point, a blade's point, the worn monster's grip, or the hand.
    private Transform Holding(bool right)
    {
        if (right && hooked && hook != null) return hook.Point;
        int i = right ? 1 : 0;
        if (Skewers && onBlade[i] && blades.Has(right)) return blades.Point(right, FirstOn(i));
        Transform grip = worn != null ? worn.Grip(right) : null;
        if (grip != null) return grip;
        return right ? rightFollower : leftFollower;
    }

    // #398 Grab whoever this hand touches (or a dummy).
    private void PickUp(bool right, float reach)
    {
        if (right && MonsterPick.Yours != null && MonsterPick.Yours.HoldsSomeone) return;
        HandPoints(right, touching);
        NetworkApe who = OnSomeone(touching, skinTouch * Mathf.Max(transform.localScale.x, 0.4f));
        if (who == null)
        {
            TakeDummy(right, touching, reach);
            return;
        }
        if (who == held || who == second) return;
        if (NetworkApe.Local == null) return;
        Vector3 hand = Holding(right).position;
        Vector3 eyesFromHand = who.head.position - hand;
        GillaLimp limp = who.Limp;
        if (limp != null && limp.IsDown)
        {
            Vector3 up = limp.Eyes - limp.Middle;
            if (up.sqrMagnitude > 0.0001f)
            {
                // RECOVERY: unsure — the target direction comes from an unnamed call (316B688, not in the dump); Vector3.up fits a downed ape stood upright.
                Quaternion turn = Quaternion.FromToRotation(up, Vector3.up);
                eyesFromHand = turn * (limp.Eyes - hand);
            }
        }
        who.RPC_Grab(NetworkApe.Local.ownerRef, right, eyesFromHand, who.CatchSeen());
        if (who.drawn != null) who.drawn.Take(Holding(right), eyesFromHand);
        held = who;
        heldRight = right;
        heldSince = Time.time;
        swung = Vector3.zero;
        Buzz(right ? XRNode.RightHand : XRNode.LeftHand, 0.8f, 0.15f);
    }

    // #399 Let go of the held one (and the held dummy), throwing at most hardestThrow.
    private void Drop(Vector3 velocity)
    {
        if (heldDummy != null) DropDummy(velocity);
        if (held != null && held.Object != null && held.Object.Runner && held.Object.Runner.Exists(held.Object))
        {
            velocity = Vector3.ClampMagnitude(velocity, hardestThrow);
            held.RPC_Release(held.head.position, velocity);
            if (held.drawn != null) held.drawn.LetGo(held.head.position, velocity);
            punchIn = Mathf.Max(punchIn, punchAfterThrow);
        }
        held = null;
        ripping = false;
        twoIn = false;
    }

    // #400 The held one slipped out.
    private void Slip()
    {
        NetworkApe was = held;
        Drop(Vector3.zero);
        if (was != null && was.drawn != null) was.drawn.Slip();
    }

    // #401 Has a held one been carried out of the PvP area (where players are safe)?
    private bool CarriedOut()
    {
        if (!GillaSandbox.PlayersSafe || head == null) return false;
        return Out(held) || Out(second);

        static bool Out(NetworkApe a)
        {
            return a != null && a.head != null && !GillaSandbox.Crossed(a, 0.3f);
        }
    }

    // #402
    private void DropBoth(Vector3 velocity)
    {
        Drop(velocity);
        AsSecond(() => Drop(velocity));
    }

    // #403
    private bool HasSecond => second != null || secondDummy != null;
}
