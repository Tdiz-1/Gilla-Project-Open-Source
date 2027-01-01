// ORIGINAL PROJECT ATTRIBUTION
// Project made by Tdiz (https://github.com/Tdiz-1). This notice must not be removed.
// Please preserve the original developer credits and attribution.
// This project contains substantial restoration, development,
// optimization, and implementation work by the credited developer.
// Future modifications and contributions should retain existing
// attribution and acknowledge the original work.

// Rebuilt from the decompiled build (IL2CPP ISIL of the shipped Gilla build), not the original source.
// MonsterPlayer, part: second hands, smashing, dummies, bodies, touching, parts (#404-#456). Methods are in the build's order (#n = the method's place in the build's list).
// Sources: the squashed ISIL, the named ISIL and the raw ARM64 of each method; constants read from the build's libil2cpp.so.
using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.XR;
using Fusion;

public partial class MonsterPlayer
{
    // ---- #404-#413: the second hand, smashing two together, what's in which hand ----

    // Who you're holding in that hand (PlayerRef.None: nobody). GillaPickaxe and the kills ask this.
    public PlayerRef HeldIn(bool right)
    {
        if (held != null && heldRight == right && held.Object != null && held.Object.IsValid)
            return held.ownerRef;
        if (second != null && secondRight == right && second.Object != null && second.Object.IsValid)
            return second.ownerRef;
        return PlayerRef.None;
    }

    // The second hand's catch becomes the first, and back.
    private void Swap()
    {
        NetworkApe a = held;
        held = second;
        second = a;
        GillaDummy d = heldDummy;
        heldDummy = secondDummy;
        secondDummy = d;
        bool r = heldRight;
        float since = heldSince;
        heldRight = secondRight;
        secondRight = r;
        heldSince = secondSince;
        secondSince = since;
    }

    // Runs act on the second hand's catch, as if it were the first.
    private void AsSecond(Action act)
    {
        Swap();
        act();
        Swap();
    }

    // The other hand takes someone too, if it's free of a body and a door.
    private bool TakeSecond(bool right, float reach)
    {
        if (HasSecond) return false;
        if (bodyOf[right ? 1 : 0] >= 0) return false;
        if (SlabIn(right)) return false;
        AsSecond(() => PickUp(right, reach));
        return HasSecond;
    }

    // Someone (or a dummy) in each hand.
    private void Both(float reach)
    {
        Bodies(reach, false, true);
        if (Smashing()) return;
        InThisHand();
        AsSecond(InThisHand);
        if (held == null && heldDummy == null) Swap();
    }

    // Your hands closing hard on each other, with someone in each: the two smash together and both die.
    private bool Smashing()
    {
        if (Time.time - heldSince < 0.2f) return false;
        float secondFor = Time.time - secondSince;
        if (secondFor < 0.2f) return false;
        if (held != null && !Taken(held)) return false;
        if (second != null && !Taken(second)) return false;
        Transform one = Holding(heldRight);
        Transform two = Holding(secondRight);
        Vector3 a = MiddleOf(held, heldDummy, one);
        Vector3 b = MiddleOf(second, secondDummy, two);
        float size = transform.localScale.x;
        Vector3 apart = b - a;
        float gap = apart.magnitude;
        if (gap > Mathf.Max(size, 0.6f) * smashMeet) return false;
        Vector3 way;
        if (apart.sqrMagnitude > 1e-06f) way = apart.normalized;
        else way = (two.position - one.position).normalized;
        // How fast the two hands close, as you see them and really: the faster counts.
        Vector3 drawn = (heldRight ? velR : velL) - (secondRight ? velR : velL);
        Vector3 really = (heldRight ? realVelR : realVelL) - (secondRight ? realVelR : realVelL);
        float closing = Mathf.Max(Vector3.Dot(drawn, way), Vector3.Dot(really, way));
        if (closing < size * smashSwing) return false;
        if (closing > size * 30f) return false;
        Vector3 at = (a + b) * 0.5f;
        SmashOne(at, -way);
        AsSecond(() => SmashOne(at, way));
        Buzz(XRNode.LeftHand, 1f, 0.35f);
        Buzz(XRNode.RightHand, 1f, 0.35f);
        return true;
    }

    // The one in your first hand is smashed at at, flung along faces.
    private void SmashOne(Vector3 at, Vector3 faces)
    {
        Vector3 fling = faces * 1.2f + Vector3.up * 0.8f;
        if (held != null && held.Object != null && held.Object.IsValid)
        {
            held.RPC_Slam(at, faces, fling);
            HeldDied();
            return;
        }
        if (heldDummy != null)
        {
            if (heldDummy.tearing != null && heldDummy.tearing.bloodMaterial != null)
                Blood.Burst(at, faces, heldDummy.tearing.bloodMaterial, 0.8f);
            heldDummy.Blasted(fling, 0, false);
            DummyDied(heldDummy);
        }
    }

    // Where someone's middle is: an ape's from its head, a dummy's own, or the hand's.
    private static Vector3 MiddleOf(NetworkApe who, GillaDummy d, Transform hand)
    {
        if (who != null && who.head != null) return who.head.position + who.MiddleFromEyes;
        if (d != null) return d.Middle;
        return hand.position;
    }

    // The one in your first hand: kept, slammed, dropped or slipped.
    private void InThisHand()
    {
        bool grip = heldRight ? gripR : gripL;
        Vector3 thrown = heldRight ? throwR : throwL;
        if (heldDummy != null)
        {
            if (!heldDummy.HeldBy(You, heldRight)) { heldDummy = null; return; }
            if (grip) SlammingDummy(heldDummy);
            else DropDummy(thrown);
            return;
        }
        if (held == null) return;
        if (held.Object == null || !held.Object.IsValid) { held = null; return; }
        if (!grip) { Drop(thrown); return; }
        if (Taken(held))
        {
            if (KilledInHand()) return;
            if (held.Busy) Slamming();
        }
        else if (NotTaking(held, heldSince))
        {
            Slip();
        }
    }

    // Where your hand holds things (the drawn hand).
    public Transform HoldPoint(bool right)
    {
        return Holding(right);
    }

    // ---- #414-#425: being held, and dummies ----

    // You, as the network knows you.
    private static PlayerRef You
    {
        get { return NetworkApe.Local != null ? NetworkApe.Local.ownerRef : PlayerRef.None; }
    }

    // They know they're held by you.
    private static bool Taken(NetworkApe who)
    {
        if (who == null) return false;
        if (who.HolderNow == PlayerRef.None) return false;
        return who.HolderNow == You;
    }

    // Someone you've gripped who isn't held by you: their word says so, or it's been too long (2 s) for any.
    public static bool NotTaking(NetworkApe who, float since)
    {
        if (who == null || Taken(who)) return false;
        if (Time.time - since > 2f) return true;
        return who.SaidNotHeld(since);
    }

    // A hand closing on a dummy's body takes it.
    private void TakeDummy(bool right, List<Vector3> touching, float reach)
    {
        Vector3 at = touching[0];
        if (Local != null && Walled(Local.head.position, at)) return;
        GillaDummy d = GillaDummy.Nearest(at, reach, out float _);
        if (d == null || d == secondDummy) return;
        Vector3 hand = Holding(right).position;
        if (!OnBody(d.tearing, null, null, touching, skinTouch * Mathf.Max(transform.localScale.x, 0.4f))) return;
        PlayerRef you = You;
        Vector3 eyesFromHand = d.head != null ? d.head.position - hand : Vector3.up * 0.36f;
        d.Grab(you, right, eyesFromHand);
        heldDummy = d;
        heldRight = right;
        heldSince = Time.time;
        swung = Vector3.zero;
        Buzz(right ? XRNode.RightHand : XRNode.LeftHand, 0.8f, 0.15f);
    }

    // A dummy in your hand: slammed, punched, torn by the other hand, or let go.
    private void HoldingDummy(float reach)
    {
        GillaDummy d = heldDummy;
        if (d == null || !d.HeldBy(You, heldRight))
        {
            heldDummy = null;
            ripping = false;
            return;
        }
        if (TwoBlades()) return;
        bool grip = heldRight ? gripR : gripL;
        if (!grip)
        {
            Bodies(reach, false, true);
            DropDummy(heldRight ? throwR : throwL);
            return;
        }
        if (!ripping || twoIn)
        {
            if (SlammingDummy(d)) return;
            if (!ripping && !twoIn && PunchingDummy(d)) return;
        }
        bool otherGrip = heldRight ? gripL : gripR;
        bool otherWas = heldRight ? wasGripL : wasGripR;
        Transform other = heldRight ? leftFollower : rightFollower;
        Transform holding = heldRight ? rightFollower : leftFollower;
        bool start = false;
        if (SkewerFreeBlade(out bool rip))
        {
            if (!rip) return;
            ripping = true;
            start = true;
        }
        else if (!otherGrip)
        {
            Bodies(reach, !ripping, true);
            ripping = false;
            return;
        }
        else if (!otherWas)
        {
            // The other hand just closed: on a part of the dummy (tear it off) or its middle (rip it in two),
            // else it may take someone else.
            bool tryTake = true;
            if (bodyOf[heldRight ? 0 : 1] < 0)
            {
                bool near = d.PartNear(other.position, reach, out ripPart, out float partAway);
                float toMiddle = (other.position - d.Middle).magnitude;
                if (toMiddle < reach && d.hits >= punchesBeforeRip)
                {
                    ripWhole = !near || toMiddle < partAway * 1.5f;
                    ripping = true;
                    start = true;
                    tryTake = false;
                }
                else
                {
                    ripWhole = false;
                    if (near) { ripping = true; start = true; tryTake = false; }
                }
            }
            if (tryTake && TakeSecond(!heldRight, reach)) return;
        }
        if (start)
        {
            ripStart = (other.position - holding.position).magnitude;
            ripStartReal = ReallyApart;
            Buzz(heldRight ? XRNode.LeftHand : XRNode.RightHand, ripWhole ? 0.8f : 0.4f, ripWhole ? 0.15f : 0.08f);
        }
        Bodies(reach, !ripping, true);
        if (!ripping) return;
        if (twoIn) { if (!BladesTorn()) return; }
        else if (!PulledApart(ripStart, ripStartReal)) return;
        if (ripWhole)
        {
            RipDummy(d);
            return;
        }
        d.Tear(ripPart);
        Buzz(XRNode.LeftHand, 1f, 0.3f);
        Buzz(XRNode.RightHand, 1f, 0.3f);
        ripping = false;
        if (!d.Alive) DummyDied(d);
    }

    // Your free fist into the dummy in your other hand.
    private bool PunchingDummy(GillaDummy d)
    {
        float size = transform.localScale.x;
        bool free = !heldRight;
        if (!Fist(free))
        {
            swung = Vector3.zero;
            return false;
        }
        PunchSwing(free, out Vector3 drawn, out Vector3 really);
        Vector3 swing = really.sqrMagnitude > drawn.sqrMagnitude ? really : drawn;
        swing = Swung(swing, Time.deltaTime);
        if (punchIn > 0f) return false;
        if (swing.magnitude < size * punchSwing) return false;
        if (d.tearing == null) return false;
        Transform freeHand = heldRight ? leftFollower : rightFollower;
        Transform holding = heldRight ? rightFollower : leftFollower;
        Vector3 knuckles = Knuckles(free);
        GillaWounds w = GillaWounds.On(d.tearing);
        // Your real fist, put where the drawn hand that holds them is.
        Vector3 fist = knuckles + (holding.position + RealHand(free) - RealHand(heldRight));
        GoreSection section;
        Vector3 point;
        if (!w.Hit(fist, size * punchReach, swing, out section, out point)
            && !w.Hit(knuckles + freeHand.position, size * punchReach, swing, out section, out point))
            return false;
        punchIn = punchEvery;
        swung = Vector3.zero;
        XRNode freeNode = heldRight ? XRNode.LeftHand : XRNode.RightHand;
        XRNode heldNode = heldRight ? XRNode.RightHand : XRNode.LeftHand;
        if (PunchBursts(2, size))
        {
            BurstDummy(d, section, point, swing, false);
            Buzz(freeNode, 1f, 0.3f);
            Buzz(heldNode, 0.6f, 0.15f);
            DummyDied(d);
            return true;
        }
        d.Punch(section, point);
        HookLanded(free, w.WorldOn(section, point));
        Buzz(freeNode, 1f, 0.2f);
        Buzz(heldNode, 0.5f, 0.1f);
        if (!d.Alive)
        {
            DummyDied(d);
            return true;
        }
        return false;
    }

    // The dummy in your first hand, and in your second.
    public GillaDummy DummyInHand
    {
        get { return heldDummy; }
    }

    public GillaDummy DummyInOtherHand
    {
        get { return secondDummy; }
    }

    // Told a dummy died (torn apart, burst): if it's in one of your hands, it's let go there.
    public void KeepsDummy(GillaDummy d)
    {
        if (d == null || d.Alive) return;
        if (d == heldDummy)
        {
            DummyDied(d);
            return;
        }
        if (d == secondDummy) AsSecond(() => DummyDied(d));
    }

    // The dummy in your first hand died: its body is expected in that hand.
    private void DummyDied(GillaDummy d)
    {
        if (d.Bursting) SqueezeSpent(heldRight);
        ExpectBody(d.BodyId, heldRight);
        heldDummy = null;
        ripping = false;
        twoIn = false;
    }

    // Both hands pull the dummy in two: each keeps its half.
    private void RipDummy(GillaDummy d)
    {
        int id = d.BodyId;
        Vector3 r = rightFollower.position;
        Vector3 l = leftFollower.position;
        Vector3 plusX = GillaWounds.On(d.tearing).PlusX();
        Quaternion rot = d.tearing.transform.rotation;
        PlayerRef you = You;
        int seed = GillaRip.PickSeed();
        // The half on the cut's +x side goes to the hand on that side.
        bool plusInRight = Vector3.Dot(r - l, plusX) > 0f;
        Quaternion rotRight = Quaternion.Inverse(rightFollower.rotation) * rot;
        Quaternion rotLeft = Quaternion.Inverse(leftFollower.rotation) * rot;
        d.Rip(you, (byte)seed, plusInRight, rotRight, rotLeft);
        HalvesInHands(id, plusInRight);
        HalvesOnBlades();
        heldDummy = null;
        ripping = false;
        deadBody[0] = -1;
        deadBody[1] = -1;
    }

    // Lets go of the dummy in your first hand, thrown at most hardestThrow.
    private void DropDummy(Vector3 velocity)
    {
        if (heldDummy != null && heldDummy.head != null)
        {
            Vector3 at = heldDummy.head.position;
            if (velocity.sqrMagnitude > hardestThrow * hardestThrow)
                velocity = velocity / velocity.magnitude * hardestThrow;
            heldDummy.Release(at, velocity);
        }
        heldDummy = null;
        ripping = false;
        twoIn = false;
    }

    // ---- #426-#441: bodies and pieces in your hands ----

    // How close a hand must be to a body to take it (bodyTouch, at your size, never less than at 1).
    private float BodyTouch
    {
        get { return bodyTouch * Mathf.Max(transform.localScale.x, 1f); }
    }

    // Each hand: lets go of a body or piece when it opens, takes one (or starts tearing a part off the one in
    // the other hand) when it closes on it; then a tear under way finishes when the hands are pulled apart.
    private void Bodies(float reach, bool grab, bool tears = true)
    {
        float touch = BodyTouch;
        for (int i = 0; i < 2; i++)
        {
            bool right = i == 1;
            bool grip = right ? gripR : gripL;
            bool was = right ? wasGripR : wasGripL;
            GillaPieceId had = pieceIn[i];
            if (had != null && (!had.isActiveAndEnabled || !had.Held)) pieceIn[i] = null;
            if (!grip && was)
            {
                Vector3 thrown = right ? throwR : throwL;
                if (bodyOf[i] >= 0) LetGoBody(right, thrown);
                if (pieceIn[i] != null) LetGoPiece(right, thrown);
                if (ripBody >= 0 && ripBodyRight == right) ripBody = -1;
            }
            if (!grab || !grip || was) continue;
            if (right && hookBody) break;
            if (bodyOf[i] >= 0) continue;
            if (pieceIn[i] != null) continue;
            if (held != null && heldRight == right) continue;
            if (heldDummy != null && heldRight == right) continue;
            if (secondDummy != null && secondRight == right) continue;
            if (SlabIn(right)) continue;
            Transform hand = right ? rightFollower : leftFollower;
            bool onBody = GillaCorpse.Nearest(hand.position, touch, out GillaCorpse corpse, out int part);
            GillaPieceId piece = GillaSlice.NearestFree(hand.position, touch, out float pieceAway);
            if (piece != null)
            {
                if (!onBody || pieceAway < corpse.HowFar(part, hand.position))
                {
                    HoldPiece(piece, right);
                    continue;
                }
            }
            else if (!onBody)
            {
                continue;
            }
            // The body the other hand holds whole: this hand starts tearing it (in two, or a part off).
            int other = 1 - i;
            if (tears && bodyOf[other] == corpse.Id && bodyPart[other] == 0)
            {
                bool whole = corpse.RipsHere(hand.position, reach);
                if (!whole && part == 0) part = corpse.NearestOn(hand.position, reach);
                if (whole || (part != 0 && !corpse.IsOff(part)))
                {
                    ripBodyRight = right;
                    ripBody = corpse.Id;
                    ripBodyPart = whole ? 0 : part;
                    ripBodyStart = (leftFollower.position - rightFollower.position).magnitude;
                    ripBodyStartReal = ReallyApart;
                    Buzz(right ? XRNode.RightHand : XRNode.LeftHand, whole ? 0.8f : 0.4f, whole ? 0.15f : 0.08f);
                    continue;
                }
            }
            HoldBody(corpse, part, right, false);
        }

        if (ripBody < 0) return;
        GillaCorpse c = GillaCorpse.Find(ripBody);
        if (c == null || bodyOf[ripBodyRight ? 0 : 1] != ripBody || !c.Has(ripBodyPart) || c.IsOff(ripBodyPart))
        {
            ripBody = -1;
            return;
        }
        if (!PulledApart(ripBodyStart, ripBodyStartReal)) return;
        if (ripBodyPart == 0)
        {
            ripBody = -1;
            RipBody(c);
            return;
        }
        Transform tearing = ripBodyRight ? rightFollower : leftFollower;
        int link = c.LinkOn(ripBodyPart, tearing.position, out Transform on);
        (Vector3, Quaternion) inHand = InHand(ripBodyRight, on, false);
        int code = ripBodyPart | (link << 4);
        NetworkApe you = NetworkApe.Local;
        // RECOVERY: unsure — the build checks you.Object with an unresolved call (0x319EA94); read as IsValid.
        if (you != null && you.Object != null && you.Object.IsValid)
            you.RPC_TearCorpse(c.Id, (byte)code, ripBodyRight, inHand.Item2);
        else
            GillaCorpse.TearOff(PlayerRef.None, ripBodyRight, c.Id, code, inHand.Item2);
        int me = ripBodyRight ? 1 : 0;
        bodyOf[me] = c.Id;
        bodyPart[me] = ripBodyPart;
        ripBody = -1;
        Buzz(XRNode.LeftHand, 1f, 0.3f);
        Buzz(XRNode.RightHand, 1f, 0.3f);
    }

    // Someone told you a part they tore off is coming to your hand: kept for a second, while that hand is closed.
    public void Await(int body, int part, bool right)
    {
        awaitBody = body;
        awaitPart = part;
        awaitRight = right;
        awaitUntil = Time.time + 1f;
    }

    // The part you await, once it's off (and your hand's still closed and free), is taken by its middle.
    private void AwaitTorn()
    {
        if (awaitBody < 0) return;
        bool grip = awaitRight ? gripR : gripL;
        if (grip && Time.time <= awaitUntil)
        {
            GillaCorpse c = GillaCorpse.PartsOf(awaitBody);
            if (c == null) return;
            if (!c.IsOff(awaitPart)) return;
            if (!c.Has(awaitPart)) return;
            if (bodyOf[awaitRight ? 1 : 0] >= 0) return;
            HoldBody(c, awaitPart, awaitRight, true);
        }
        awaitBody = -1;
    }

    // Every half second: bodies (or, mine, only those you threw) newly come to rest are told where they lie.
    private void TellAtRest(bool mine = false)
    {
        if (Time.time < nextAtRest) return;
        nextAtRest = Time.time + 0.5f;
        NetworkApe you = NetworkApe.Local;
        if (you == null || you.Object == null) return;
        if (!you.Object.Runner) return;
        // RECOVERY: unsure — the build checks you.Object with an unresolved call (0x314F384); read as IsValid.
        if (!you.Object.IsValid) return;
        int me = you.Runner != null ? you.Runner.LocalPlayer.PlayerId : int.MinValue;
        foreach (GillaCorpse c in GillaCorpse.All)
        {
            if (c == null) continue;
            for (int i = 0; i < 4; i++)
            {
                if (mine && c.ThrownBy(i) != me) continue;
                if (!c.NewlyAtRest(i, out Vector3 at, out Quaternion rot)) continue;
                you.RPC_PlaceCorpse(c.Id, (byte)i, at, rot);
                TornArm arm = c.ArmOf(i);
                if (arm == null) continue;
                for (int k = 1; k < 3; k++)
                {
                    Transform l = arm.Link(k);
                    you.RPC_PlaceCorpse(c.Id, (byte)((k << 4) | i), l.position, l.rotation);
                }
            }
        }
        if (!mine) TellSlabsAtRest(you);
    }

    // Where a thing sits in your hand (the hook's point, while it's out in your right): its place, by its middle
    // or its own origin, and its turn, both in the hand's space.
    private (Vector3, Quaternion) InHand(bool right, Transform thing, bool byMiddle = false)
    {
        Transform hand;
        if (!right)
        {
            hand = leftFollower;
        }
        else
        {
            if (hooked && hook != null && hook.Awaiting) hook.PoseNow();
            hand = hooked && hook != null ? hook.Point : rightFollower;
        }
        Quaternion inv = Quaternion.Inverse(hand.rotation);
        Vector3 offset;
        if (byMiddle)
            offset = thing.TryGetComponent<Renderer>(out Renderer r) ? thing.position - r.bounds.center : Vector3.zero;
        else
            offset = thing.position - hand.position;
        return (inv * offset, inv * thing.rotation);
    }

    // Takes a body (or its part, or the arm link nearest the hand) in a hand.
    private void HoldBody(GillaCorpse c, int part, bool right, bool byMiddle = false)
    {
        int off = c.IsOff(part) ? part : 0;
        TornArm arm = c.ArmOf(off);
        int link = 0;
        if (arm != null)
        {
            Transform hand = right ? rightFollower : leftFollower;
            link = arm.Nearest(hand.position, out float _);
        }
        Transform thing = arm != null ? arm.Link(link) : c.Thing(part);
        (Vector3, Quaternion) inHand = InHand(right, thing, byMiddle && arm == null);
        Vector3 pos = inHand.Item1;
        if (byMiddle && arm != null) pos = -(inHand.Item2 * arm.MiddleOf(link));
        int code = off | (link << 4);
        NetworkApe you = NetworkApe.Local;
        // RECOVERY: unsure — the build checks you.Object with an unresolved call (0x314F384); read as IsValid.
        if (you != null && you.Object != null && you.Object.Runner && you.Object.IsValid)
            you.RPC_HoldCorpse(c.Id, (byte)code, right, pos, inHand.Item2);
        else
            GillaCorpse.HoldIt(PlayerRef.None, right, c.Id, code, pos, inHand.Item2);
        int me = right ? 1 : 0;
        int other = me ^ 1;
        if (bodyOf[other] == c.Id && bodyPart[other] == off) bodyOf[other] = -1;
        bodyOf[me] = c.Id;
        bodyPart[me] = off;
        Buzz(right ? XRNode.RightHand : XRNode.LeftHand, 0.6f, 0.1f);
    }

    // Takes a cut piece in a hand.
    private void HoldPiece(GillaPieceId p, bool right)
    {
        (Vector3, Quaternion) inHand = InHand(right, p.transform, false);
        NetworkApe you = NetworkApe.Local;
        // RECOVERY: unsure — the build checks you.Object with an unresolved call (0x314F384); read as IsValid.
        if (you != null && you.Object != null && you.Object.Runner && you.Object.IsValid)
            you.RPC_HoldPiece(p.key.kind, p.key.id, p.key.part, p.key.path, right, inHand.Item1, inHand.Item2);
        else
            GillaSlice.HoldIt(PlayerRef.None, right, p.key, inHand.Item1, inHand.Item2);
        int other = right ? 0 : 1;
        if (pieceIn[other] == p) pieceIn[other] = null;
        pieceIn[right ? 1 : 0] = p;
        Buzz(right ? XRNode.RightHand : XRNode.LeftHand, 0.6f, 0.1f);
    }

    // Lets go of the piece in a hand, thrown at most maxBodyThrow, out of any wall it's in.
    private void LetGoPiece(bool right, Vector3 velocity)
    {
        int i = right ? 1 : 0;
        GillaPieceId p = pieceIn[i];
        pieceIn[i] = null;
        if (p == null || !p.isActiveAndEnabled) return;
        if (velocity.sqrMagnitude > maxBodyThrow * maxBodyThrow)
            velocity = velocity / velocity.magnitude * maxBodyThrow;
        Vector3 at = p.transform.position + OutOfWall(right, p.transform, null);
        NetworkApe you = NetworkApe.Local;
        // RECOVERY: unsure — the build checks you.Object with an unresolved call (0x314F384); read as IsValid.
        if (you != null && you.Object != null && you.Object.Runner && you.Object.IsValid)
            you.RPC_LetGoPiece(right, at, p.transform.rotation, velocity, Vector3.zero);
        else
            GillaSlice.LetGo(PlayerRef.None, right, at, p.transform.rotation, velocity, Vector3.zero);
    }

    // How far a thing let go of must move to be out of a wall, on your hand's side of it.
    private Vector3 OutOfWall(bool right, Transform thing, TornArm arm)
    {
        Vector3 middle;
        if (arm != null)
            middle = arm.WorldBox.center;
        else if (thing.TryGetComponent<BoxCollider>(out BoxCollider box))
            middle = thing.TransformPoint(box.center);
        else if (thing.TryGetComponent<Rigidbody>(out Rigidbody rb))
            middle = rb.worldCenterOfMass;
        else
            middle = thing.position;
        Transform hand = right ? (hooked && hook != null ? hook.Point : rightFollower) : leftFollower;
        return GillaSlice.HeadsSide(hand.position, middle, thing.gameObject.layer, thing) - middle;
    }

    public GillaPieceId PieceIn(bool right)
    {
        return pieceIn[right ? 1 : 0];
    }

    public bool FistNow(bool right)
    {
        return Fist(right);
    }

    // Lets go of the body (or part) in a hand, thrown at most maxBodyThrow, out of any wall it's in.
    private void LetGoBody(bool right, Vector3 velocity)
    {
        int i = right ? 1 : 0;
        GillaCorpse c = GillaCorpse.Find(bodyOf[i]);
        int part = bodyPart[i];
        bodyOf[i] = -1;
        if (c == null || !c.Has(part)) return;
        TornArm arm = c.ArmOf(part);
        Transform thing = arm != null ? arm.HeldLink : c.Thing(part);
        if (velocity.sqrMagnitude > maxBodyThrow * maxBodyThrow)
            velocity = velocity / velocity.magnitude * maxBodyThrow;
        Vector3 at = thing.position + OutOfWall(right, thing, arm);
        NetworkApe you = NetworkApe.Local;
        // RECOVERY: unsure — the build checks you.Object with an unresolved call (0x314F384); read as IsValid.
        if (you != null && you.Object != null && you.Object.Runner && you.Object.IsValid)
            you.RPC_LetGoCorpse(right, at, thing.rotation, velocity, Vector3.zero);
        else
            GillaCorpse.LetGo(PlayerRef.None, right, at, thing.rotation, velocity, Vector3.zero);
    }

    public bool Ripping
    {
        get { return ripping; }
    }

    public bool RippingWhole
    {
        get { return ripping && ripWhole; }
    }

    public (int, int) BodyIn(bool right)
    {
        int i = right ? 1 : 0;
        return (bodyOf[i], bodyPart[i]);
    }

    // ---- #442-#456: killing with a touch, who's in reach, touching bodies ----

    // A monster that kills with a touch: a hand closing on someone (or your head on them) kills them; a dummy
    // is burst. Once a second at most.
    private void Killing(float reach, float dt)
    {
        killCooldown -= dt;
        if (killCooldown > 0f) return;
        reach = Mathf.Max(reach, 0.3f);
        NetworkApe ape = null;
        if (gripL && !wasGripL) ape = NearestBody(leftFollower.position, reach);
        if (ape == null && gripR && !wasGripR) ape = NearestBody(rightFollower.position, reach);
        if (ape == null) ape = NearestBody(head.position, reach * 0.7f);
        if (ape == null)
        {
            GillaDummy d = GillaDummy.Nearest(head.position, reach * 0.7f, out float _);
            if (d == null && gripL && !wasGripL) d = GillaDummy.Nearest(leftFollower.position, reach, out float _);
            if (d == null && gripR && !wasGripR) d = GillaDummy.Nearest(rightFollower.position, reach, out float _);
            if (d == null) return;
            d.Blasted(Vector3.zero, 0, false);
            killCooldown = 1f;
            return;
        }
        ape.RPC_Kill();
        killCooldown = 1f;
        Buzz(XRNode.LeftHand, 1f, 0.3f);
        Buzz(XRNode.RightHand, 1f, 0.3f);
    }

    // The nearest other player (by their head) in reach that's free and may be hurt here.
    private static NetworkApe Nearest(Vector3 at, float reach)
    {
        NetworkApe best = null;
        foreach (NetworkApe a in NetworkApe.All)
        {
            if (a == null || a.IsLocal || a.IsMonster || a.Busy || a.head == null) continue;
            if (!SandboxLets(a)) continue;
            float d = (a.head.position - at).magnitude;
            if (d < reach)
            {
                reach = d;
                best = a;
            }
        }
        return best;
    }

    // Someone you may lay a hand on: another player, not a monster, hurtable here, not in someone's hand
    // (unless inAnothersHand), not out of the round, and not a body just made (3 s).
    internal static bool CanTouch(NetworkApe a, bool inAnothersHand = false)
    {
        if (a == null || a.IsLocal || a.IsMonster || a.head == null) return false;
        if (!SandboxLets(a)) return false;
        GillaModeRound round = GillaModeRound.Current;
        if (a.drawn != null && a.drawn.InHand && !inAnothersHand) return false;
        if (round != null && round.IsOut(a.ownerRef)) return false;
        GillaCorpse c = GillaCorpse.Find(a.owner);
        if (c != null && c.Has(0)) return Time.time - c.MadeAt >= 3f;
        return true;
    }

    // RECOVERY: internal (private in the build) for GillaPickaxe.Fierce.
    internal static bool SandboxLets(NetworkApe a)
    {
        return GillaSandbox.MayHurt(a);
    }

    // In the monster lobby, someone held by another player (not you).
    private static bool InAnothersHand(NetworkApe a)
    {
        if (!NetworkApe.InMonsterLobby) return false;
        if (a == null || a.drawn == null || !a.drawn.InHand) return false;
        PlayerRef holder = a.HolderNow;
        if (holder == PlayerRef.None) return false;
        return holder != You;
    }

    // Who your hand's points touch (the nearest within 2.5 m whose body they're on), not through a wall.
    private static NetworkApe OnSomeone(List<Vector3> touching, float touch)
    {
        if (touching.Count == 0) return null;
        if (Local != null && Walled(Local.head.position, touching[0])) return null;
        NetworkApe best = null;
        float bestD = float.MaxValue;
        foreach (NetworkApe a in NetworkApe.All)
        {
            if (!CanTouch(a, false)) continue;
            if (a.Busy && !a.LetGoHere && !a.DownHere) continue;
            float d = (a.head.position - touching[0]).sqrMagnitude;
            if (d > 6.25f) continue;
            if (OnBody(a.tearing, a.leftHand, a.rightHand, touching, touch) && d < bestD)
            {
                bestD = d;
                best = a;
            }
        }
        return best;
    }

    // Any of the points on a body: by its hands, its skin, or else its wounds' shapes.
    private static bool OnBody(Dismemberment body, Transform left, Transform right, List<Vector3> touching, float touch)
    {
        foreach (Vector3 p in touching)
        {
            if (left != null && (left.position - p).magnitude < touch) return true;
            if (right != null && (right.position - p).magnitude < touch) return true;
        }
        if (body == null) return false;
        float skin = GillaSkin.Nearest(body, touching);
        if (skin != float.PositiveInfinity) return skin < touch;
        GillaWounds w = GillaWounds.On(body);
        if (w == null) return false;
        foreach (Vector3 p in touching)
        {
            if (w.Hit(p, touch, Vector3.zero, out GoreSection _, out Vector3 _)) return true;
        }
        return false;
    }

    // The points a hand touches with: the worn monster's palm, wrist and knuckles, else the hand itself.
    private void HandPoints(bool right, List<Vector3> into)
    {
        into.Clear();
        if (worn != null && worn.Hand(right, out Vector3 wrist, out Vector3 palm, out Vector3 knuckles))
        {
            into.Add(palm);
            into.Add(wrist);
            into.Add(knuckles);
            return;
        }
        into.Add((right ? rightFollower : leftFollower).position);
    }

    // How far a hand's points are from a body's skin.
    public float TouchFrom(Component body, bool right)
    {
        HandPoints(right, touching);
        return GillaSkin.Nearest(body, touching);
    }

    // Whether that hand, closing now, would be on the body (not through a wall).
    public bool WouldTakeHold(Dismemberment body, Transform left, Transform right, bool rightHand)
    {
        HandPoints(rightHand, touching);
        if (Local != null && Walled(Local.head.position, touching[0])) return false;
        return OnBody(body, left, right, touching, skinTouch * Mathf.Max(transform.localScale.x, 0.4f));
    }

    // The nearest player whose body is in reach of at: their body's line from head to floor, their limp body
    // when down, or a hand; never through a wall.
    private static NetworkApe NearestBody(Vector3 at, float reach)
    {
        if (Local != null && Walled(Local.head.position, at)) return null;
        NetworkApe best = null;
        foreach (NetworkApe a in NetworkApe.All)
        {
            if (!CanTouch(a, false)) continue;
            if (a.Busy && !a.LetGoHere && !a.DownHere) continue;
            Vector3 h = a.head.position;
            float low = FloorUnder(h).y + 0.05f;
            Vector3 on = new Vector3(h.x, at.y < low ? low : (at.y <= h.y ? at.y : h.y), h.z);
            float d = Mathf.Max(0f, (at - on).magnitude - 0.12f);
            GillaLimp limp = a.Limp;
            if (limp != null && limp.IsDown)
            {
                float down = Mathf.Max(0f, (limp.Middle - at).magnitude - 0.12f);
                if (down < d)
                {
                    on = limp.Middle;
                    d = down;
                }
            }
            Transform[] hands = new Transform[] { a.leftHand, a.rightHand };
            for (int k = 0; k < hands.Length; k++)
            {
                Transform t = hands[k];
                if (t == null) continue;
                float dh = (t.position - at).magnitude;
                if (dh < d)
                {
                    on = t.position;
                    d = dh;
                }
            }
            if (d < reach && !Walled(at, on))
            {
                reach = d;
                best = a;
            }
        }
        return best;
    }

    // Something solid (not players, triggers or the ignored layers) between two points.
    private static bool Walled(Vector3 from, Vector3 to)
    {
        return Physics.Linecast(from, to, ~0x1704, QueryTriggerInteraction.Ignore);
    }

    // A monster's size against the ape's (1 for an ape): a walker's by its eyes (against 1.5 m), a hanging one's
    // by its reach, else by its eyes, against yours.
    public static float RigOf(NetworkApe who)
    {
        // RECOVERY: the build reads NetworkApe.monsterBody (private in the project); MonsterBody stands in.
        MonsterAvatar rig = who.MonsterBody;
        if (rig == null) return 1f;
        MonsterCatalog.Entry e = rig.entry;
        if (e == null) return 1f;
        float size;
        if (e.legs)
        {
            size = Mathf.Clamp(e.eyeHeight / 1.5f, 0.5f, 2f);
        }
        else
        {
            float eyes = Local != null ? Local.apeEyeHeight : 0.5f;
            float arm = Local != null ? Local.apeReach : 0.6f;
            size = e.hangs && e.reach > 0f ? e.reach / arm : e.eyeHeight / eyes;
            size = Mathf.Clamp(size, 0.2f, 3.5f);
        }
        return size * rig.sizeBy;
    }

    // The nearest of someone's head and hands (not torn off) to your hand, within reach.
    public static bool Part(NetworkApe who, Vector3 hand, float reach, out ApePart part, out float away)
    {
        part = ApePart.Head;
        away = reach;
        (ApePart, Transform)[] parts = new (ApePart, Transform)[]
        {
            (ApePart.Head, who.head),
            (ApePart.ArmL, who.leftHand),
            (ApePart.ArmR, who.rightHand),
        };
        bool found = false;
        foreach ((ApePart p, Transform t) in parts)
        {
            if (t == null || who.IsTorn(p)) continue;
            float d = (t.position - hand).magnitude;
            if (d < away)
            {
                away = d;
                part = p;
                found = true;
            }
        }
        return found;
    }

    // The floor under a point (within 8 m), else 1.5 m down.
    private static Vector3 FloorUnder(Vector3 from)
    {
        if (Physics.Raycast(from + Vector3.up * 0.1f, Vector3.down, out RaycastHit hit, 8f, ~0x1704, QueryTriggerInteraction.Ignore))
            return hit.point;
        return from + Vector3.down * 1.5f;
    }
}
