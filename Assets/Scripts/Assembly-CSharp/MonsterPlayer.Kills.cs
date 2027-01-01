// ORIGINAL PROJECT ATTRIBUTION
// Project made by Tdiz (https://github.com/Tdiz-1). This notice must not be removed.
// Please preserve the original developer credits and attribution.
// This project contains substantial restoration, development,
// optimization, and implementation work by the credited developer.
// Future modifications and contributions should retain existing
// attribution and acknowledge the original work.

// Rebuilt from the decompiled build (IL2CPP ISIL of the shipped Gilla build), not the original source.
// MonsterPlayer, part: squeezing and bursting, punch bursts, skewer chops, piece cuts (#1-#73). Methods are in the build's order (#n = the method's place in the build's list).
using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.XR;
using Fusion;

public partial class MonsterPlayer
{
    // ---- squeezing (Brute) and bursting ----

    public float SqueezingFor(bool right) // #7
    {
        return squeezedFor[right ? 1 : 0];
    }

    // Whether this ape is the one you burst just now (within a second).
    private bool JustBurst(NetworkApe who) // #8
    {
        return who == burstApe && Time.time - burstApeAt < 1f;
    }

    // The Brute squeezes heads and bursts them with its punches.
    private bool Brutes // #9
    {
        get { return entry != null && entry.name == "Brute"; }
    }

    // Whether a punch from this arm is hard enough to burst what it lands on (a Brute's, off the menu).
    private bool PunchBursts(int arm, float size) // #10
    {
        if (!Brutes || MenuShoves) return false;
        return hard[arm] >= size * 6.5f;
    }

    // How hard each arm (0 left, 1 right) and the free arm against the holding one (2) has swung lately.
    private void HardSwings(float dt) // #11
    {
        float lostL = Time.time - armLostAt[0];
        float now = Time.time;
        float lostR = now - armLostAt[1];
        // A steady frame rate lets a frame's swing stand for itself; an uneven one doesn't.
        float alone = 0f;
        bool steady = dt >= 0.018f && dt <= 0.05f && hardDt >= 0.018f;
        float was = hardDt;
        hardDt = dt;
        if (steady && was <= 0.05f) alone = dt / (dt + 0.005f);
        float aloneL = lostL > 0f && swungTwo[0] >= 0f ? alone : 0f;
        float aloneR = lostR > 0f && swungTwo[1] >= 0f ? alone : 0f;
        HardSwing(0, armNow[0].magnitude, aloneL, lostL <= 0f);
        HardSwing(1, armNow[1].magnitude, aloneR, lostR <= 0f);
        HardSwing(2, (armNow[1] - armNow[0]).magnitude, aloneL < aloneR ? aloneL : aloneR, heldRight ? lostL <= 0f : lostR <= 0f);
    }

    // One swing's speed: the middle of its last three frames (or this frame's, if frames are steady),
    // kept as its hardest for punchSwingLasts.
    private void HardSwing(int i, float now, float alone, bool lost) // #12
    {
        if (lost)
        {
            swungTwo[i] = -1f;
            swungOne[i] = -1f;
            hard[i] = 0f;
            return;
        }
        float one = swungOne[i];
        float two = swungTwo[i];
        swungTwo[i] = one;
        swungOne[i] = now;
        float hi = one > two ? one : two;
        float lo = one < two ? one : two;
        float mid = Mathf.Max(lo, Mathf.Min(hi, now));
        float speed = Mathf.Max(mid, now * alone);
        if (Time.time - hardAt[i] > punchSwingLasts || speed >= hard[i])
        {
            hard[i] = speed;
            hardAt[i] = Time.time;
        }
    }

    private void ForgetHard() // #13
    {
        for (int k = 0; k < hard.Length; k++)
        {
            swungTwo[k] = -1f;
            swungOne[k] = -1f;
            hard[k] = 0f;
        }
        hardDt = 0f;
    }

    private void Squeezing(float dt) // #14
    {
        if (Time.frameCount - squeezeFrame >= 2) StopSqueezes();
        squeezeFrame = Time.frameCount;
        SqueezeHand(0, dt);
        SqueezeHand(1, dt);
    }

    private void StopSqueezes() // #15
    {
        StopSqueeze(0);
        StopSqueeze(1);
        squeezeIn[0] = false;
        squeezeIn[1] = false;
    }

    // A Brute's squeeze that's done with: the trigger must let go before it squeezes again.
    private void SqueezeSpent(bool right) // #16
    {
        if (Brutes) squeezeSpent[right ? 1 : 0] = true;
    }

    // One hand's trigger squeezing the head of whoever it holds; held long enough, it bursts.
    private void SqueezeHand(int i, float dt) // #17
    {
        bool right = i == 1;
        float trigger = SqueezeTrigger(right);
        bool on = squeezeIn[i] ? trigger > 0.35f : trigger > 0.6f;
        squeezeIn[i] = on;
        if (!on) squeezeSpent[i] = false;
        if (!squeezeIn[i] || squeezeSpent[i] || !SqueezeTarget(right, out NetworkApe who, out GillaDummy d, out int body))
        {
            StopSqueeze(i);
            return;
        }
        if (who != squeezedApe[i] || d != squeezedDummy[i] || body != squeezedBody[i])
        {
            StartSqueeze(i, who, d, body);
            return;
        }
        squeezedFor[i] += dt;
        float k = Mathf.Clamp01(squeezedFor[i] / 1.2f);
        Dismemberment ape = who != null ? who.tearing : (d != null ? d.tearing : null);
        GillaCorpse corpse = body >= 0 ? GillaCorpse.Find(body) : null;
        SqueezeMine(ape, corpse, k);
        Vector3 hand = Holding(right).position;
        if (k >= 0.5f && !squeezeSpurted[i])
        {
            squeezeSpurted[i] = true;
            SqueezeBlood(i, hand, false);
            SqueezeSound(hand, 0.62f);
        }
        if (Time.time >= squeezePulseAt[i])
        {
            squeezePulseAt[i] = Time.time + 0.1f;
            Buzz(right ? XRNode.RightHand : XRNode.LeftHand, Mathf.Clamp01(k) * 0.7f + 0.3f, 0.06f);
        }
        if (squeezedFor[i] >= 1.2f) SqueezeBurst(i);
    }

    // RECOVERY: stand-in for GillaSqueeze.Mine (GillaSqueeze is missing in the project): the build swells the
    // squeezed head by k there. Nothing is shown until GillaSqueeze is rebuilt.
    private static void SqueezeMine(Dismemberment ape, GillaCorpse body, float k)
    {
    }

    // Whom the hand squeezes: who or the dummy it holds (alive and whole), or the body it holds by the middle.
    private bool SqueezeTarget(bool right, out NetworkApe who, out GillaDummy d, out int body) // #18
    {
        who = null;
        d = null;
        body = -1;
        if (held != null && heldRight == right) who = held;
        else if (second != null && secondRight == right) who = second;
        else if (heldDummy != null && heldRight == right) d = heldDummy;
        else if (secondDummy != null && secondRight == right) d = secondDummy;
        if (who != null)
        {
            if (!Taken(who) || who.Object == null || !who.Object.IsValid) return false;
            return who.tearing != null;
        }
        if (d != null)
        {
            if (!d.Alive) return false;
            return d.tearing != null;
        }
        int r = right ? 1 : 0;
        int b = bodyOf[r];
        if (b < 0 || bodyPart[r] != 0) return false;
        GillaCorpse c = GillaCorpse.Find(b);
        if (c == null || c.Punchable == null) return false;
        body = bodyOf[r];
        return true;
    }

    private void StartSqueeze(int i, NetworkApe who, GillaDummy d, int body) // #19
    {
        squeezedApe[i] = who;
        squeezedDummy[i] = d;
        squeezedBody[i] = body;
        squeezedFor[i] = 0f;
        squeezeSpurted[i] = false;
        squeezePulseAt[i] = Time.time + 0.1f;
        bool right = i == 1;
        Vector3 hand = Holding(right).position;
        Buzz(right ? XRNode.RightHand : XRNode.LeftHand, 0.8f, 0.12f);
        SqueezeSound(hand, 0.72f);
        SqueezeBlood(i, hand, true);
    }

    private void StopSqueeze(int i) // #20
    {
        squeezedApe[i] = null;
        squeezedDummy[i] = null;
        squeezedBody[i] = -1;
        squeezedFor[i] = 0f;
    }

    // Squeezed long enough: the head bursts.
    private void SqueezeBurst(int i) // #21
    {
        NetworkApe who = squeezedApe[i];
        GillaDummy d = squeezedDummy[i];
        int body = squeezedBody[i];
        StopSqueeze(i);
        squeezeSpent[i] = true;
        punchIn = punchEvery;
        bool right = i == 1;
        Vector3 hand = Holding(right).position;
        if (who != null)
        {
            GillaWounds w = GillaWounds.On(who.tearing);
            bool headOn = !who.tearing.IsTorn(ApePart.Head);
            GoreSection section = SqueezePoint(w, headOn, hand, out Vector3 point, out Vector3 way);
            BurstApe(who, section, point, way, true);
            if (who == held) HeldDied();
            else if (who == second) AsSecond(HeldDied);
        }
        else if (d != null)
        {
            GillaWounds w = GillaWounds.On(d.tearing);
            bool headOn = !d.IsTorn(ApePart.Head);
            GoreSection section = SqueezePoint(w, headOn, hand, out Vector3 point, out Vector3 way);
            BurstDummy(d, section, point, way, true);
            if (d == heldDummy) DummyDied(d);
            else if (d == secondDummy) AsSecond(() => DummyDied(d));
        }
        else
        {
            GillaCorpse c = GillaCorpse.Find(body);
            GillaWounds w = c != null ? c.Punchable : null;
            if (w == null) return;
            GoreSection section = SqueezePoint(w, c.HeadSkin != null, hand, out Vector3 point, out Vector3 way);
            BurstBody(c, w, section, point, way, true);
        }
        Buzz(right ? XRNode.RightHand : XRNode.LeftHand, 1f, 0.35f);
        Buzz(right ? XRNode.LeftHand : XRNode.RightHand, 0.5f, 0.15f);
    }

    // Where a squeeze bursts: on the head's skin under the hand (the chest's, with no head), and the way
    // it bursts (from the chest out through the head, and on from the hand).
    private static GoreSection SqueezePoint(GillaWounds w, bool headOn, Vector3 hand, out Vector3 point, out Vector3 way) // #22
    {
        GoreSection section = headOn ? GoreSection.Head : GoreSection.Torso;
        Transform chest = w.BoneAt(GoreSection.Torso, Vector3.zero, out Vector3 _);
        Vector3 onBody = w.OnBody(CrushHammer.BoneOf(section), hand);
        point = w.NearestSkin(section, onBody);
        way = chest != null ? chest.position - hand : Vector3.zero;
        if (way.sqrMagnitude < 0.0001f) way = w.WorldOn(section, point) - hand;
        if (way.sqrMagnitude < 1e-6f) way = Vector3.down;
        if (headOn && chest != null)
        {
            Vector3 top = w.WorldOn(GoreSection.Head, w.NearestSkin(GoreSection.Head, Vector3.forward));
            way = (top - chest.position).normalized + way.normalized * 0.6f;
        }
        return section;
    }

    private static float SqueezeTrigger(bool right) // #23
    {
        float test = right ? TestSqueezeR : TestSqueezeL;
        if (test >= 0f) return test;
        return TriggerOf(right ? XRNode.RightHand : XRNode.LeftHand);
    }

    private static void SqueezeSound(Vector3 at, float pitch) // #24
    {
        GillaGoreAssets gore = GillaContent.Load<GillaGoreAssets>("GillaGore");
        if (gore != null) Sfx.Play(gore.chewSounds, at, 1f, pitch * 0.95f, pitch * 1.05f);
    }

    // Blood out of the squeezed head, from the hand away from their middle (and down).
    private void SqueezeBlood(int i, Vector3 hand, bool first) // #25
    {
        GillaGoreAssets gore = GillaContent.Load<GillaGoreAssets>("GillaGore");
        Transform h = Holding(i == 1);
        if (gore == null || gore.spray == null || h == null) return;
        Vector3 off = hand - MiddleOf(squeezedApe[i], squeezedDummy[i], h);
        Vector3 dir = off.sqrMagnitude > 1e-6f ? off.normalized : Vector3.up;
        dir = (dir + Vector3.down * (first ? 0.3f : 0.6f)).normalized;
        Blood.Punch(h, dir, gore.spray);
    }

    // An ape's head (or chest) bursts: told to everyone by their own NetworkApe.
    private void BurstApe(NetworkApe who, GoreSection section, Vector3 point, Vector3 swing, bool squeezed) // #26
    {
        GillaWounds w = GillaWounds.On(who.tearing);
        if (w == null || JustBurst(who)) return;
        burstApe = who;
        burstApeAt = Time.time;
        OnChest(w, ref section, ref point);
        Vector3 way = CrushHammer.WayOn(w, section, point, swing);
        who.RPC_BruteBurst((byte)section, point, way);
        Counted(who.name, squeezed);
    }

    private void BurstDummy(GillaDummy d, GoreSection section, Vector3 point, Vector3 swing, bool squeezed) // #27
    {
        GillaWounds w = GillaWounds.On(d.tearing);
        if (w == null || d.Bursting) return;
        OnChest(w, ref section, ref point);
        Vector3 way = CrushHammer.WayOn(w, section, point, swing);
        GillaWounds.Blowout(w.WorldOn(section, point), swing, 1f);
        d.Crush(section, point, way);
        Counted(d.name, squeezed);
    }

    private void BurstBody(GillaCorpse c, GillaWounds w, GoreSection section, Vector3 point, Vector3 swing, bool squeezed) // #28
    {
        OnChest(w, ref section, ref point);
        Vector3 way = CrushHammer.WayOn(w, section, point, swing);
        GillaWounds.Blowout(w.WorldOn(section, point), swing, 1f);
        NetworkApe me = NetworkApe.Local;
        if (me != null && me.Object != null && me.Object.IsValid)
            me.RPC_CrushCorpse(c.Id, (byte)section, point, way);
        else
            GillaCorpse.Crush(c.Id, section, point, way);
        Counted(c.name, squeezed);
    }

    // A Brute's punch at a dummy: it bursts the part it lands on, or hurts it and shoves it.
    private bool PunchesDummy(int arm, Vector3 real, Vector3 drawn, Vector3 swing, float size) // #29
    {
        if (!Brutes || MenuShoves) return false;
        bool walled = Walled(head.position, real);
        float reach = punchReach * size;
        foreach (GillaDummy d in GillaDummy.All)
        {
            if (d == null || !d.Alive || d.Bursting) continue;
            if (d.tearing == null || !d.tearing.gameObject.activeInHierarchy) continue;
            GillaWounds w = GillaWounds.On(d.tearing);
            GoreSection section;
            Vector3 point;
            if (!(!walled && w.Hit(real, reach, swing, out section, out point)) && !w.Hit(drawn, reach, swing, out section, out point)) continue;
            if (PunchBursts(arm, size))
            {
                BurstDummy(d, section, point, swing, false);
            }
            else
            {
                d.Punch(section, point);
                if (d.Alive && d.head != null) d.Shove(Shove(d.head.position, Vector3.zero, swing, size));
            }
            return true;
        }
        return false;
    }

    // A burst of a leg is the chest's.
    private static void OnChest(GillaWounds w, ref GoreSection section, ref Vector3 point) // #30
    {
        if (section >= GoreSection.LegL)
        {
            section = GoreSection.Torso;
            point = w.NearestSkin(GoreSection.Torso, point);
        }
    }

    private void Counted(string name, bool squeezed) // #31
    {
        if (squeezed) SqueezedApart = SqueezedApart + 1;
        else PunchedApart = PunchedApart + 1;
        LastBurst = name;
    }

    // ---- skewer chops ----

    // What a blade is cutting, for the chop readout.
    public string ChoppingWhat(bool right) // #42
    {
        int r = right ? 1 : 0;
        PieceCut pc = pieceCuts[r];
        if (pc != null) return "piece " + pc.key.ToString();
        Chop c = chops[r];
        if (c == null) return null;
        string what;
        if (c.ape != null) what = "player " + c.ape.name;
        else if (c.dummy != null) what = "dummy " + c.dummy.BodyId.ToString();
        else what = "body " + (c.body != null ? c.body.Id : 0).ToString();
        return what + " " + c.section.ToString();
    }

    // The chop going on, measured (cm, in the world) for the chop readout.
    public string ChopNow(bool right) // #43
    {
        int r = right ? 1 : 0;
        Chop c = chops[r];
        if (c == null || !Alive(c)) return "no chop";
        Vector3 entryW = c.w.World(c.bone, c.entry);
        Vector3 inW = c.w.World(c.bone, c.entry + c.way * 0.05f);
        Vector3 sideW = c.w.World(c.bone, c.entry + c.along.n * 0.05f);
        Vector3 dIn = inW - entryW;
        float units = dIn.magnitude / 0.05f;
        if (units < 1e-5f) return "no measure";
        Vector3 dSide = sideW - entryW;
        if (dSide.sqrMagnitude < 1e-12f) return "no measure";
        Vector3 side = dSide.magnitude > 1e-5f ? dSide / dSide.magnitude : Vector3.zero;
        Vector3 inDir = dIn / (units * 0.05f);
        Vector3 bladeAt = rootNow[r] + (tipNow[r] - rootNow[r]) * c.f;
        Vector3 rel = bladeAt - entryW;
        object[] args = new object[4];
        args[0] = Vector3.Dot(inDir, rel) * 100f;
        args[1] = units * c.metAt * 100f;
        args[2] = units * c.depth * 100f;
        args[3] = Vector3.Dot(side, rel) * 100f;
        string first = string.Format("the controller {0:0} cm in, met at {1:0}, the cut {2:0}; {3:0} cm off it sideways, ", args);
        Vector3 along = Vector3.Cross(side, inDir).normalized;
        string second = string.Format("{0:0} along it; since it went in, its skin's gone {1:0} cm the way in ",
            Vector3.Dot(along, rel) * 100f, Vector3.Dot(inDir, entryW - c.skinAt) * 100f);
        string third = string.Format("({0:0} in all), the controller's blade {1:0} ({2:0} in all)",
            (entryW - c.skinAt).magnitude * 100f, Vector3.Dot(inDir, bladeAt - c.bladeAt) * 100f, (bladeAt - c.bladeAt).magnitude * 100f);
        return first + second + third;
    }

    // How far through what it's cutting a blade is (0 to 1), or -1.
    public float ChopDepth(bool right) // #44
    {
        int r = right ? 1 : 0;
        PieceCut pc = pieceCuts[r];
        if (pc != null) return pc.thick > 0f ? pc.depth / pc.thick : -1f;
        Chop c = chops[r];
        if (c != null && c.through > 0f) return c.depth / c.through;
        return -1f;
    }

    // The skewer's blades chopping: each hand's blade, swung edge first into a part, cuts on through it.
    private void SkewerChops(float dt) // #45
    {
        if (Skewers && dt > 0f)
        {
            ForgetChopKilled();
            for (int i = 0; i < 2; i++)
            {
                bool right = i == 1;
                bool free = FollowFree(i, right, dt);
                if (pieceCuts[i] != null) CutOnPiece(i, right, dt);
                else if (chops[i] != null) CutOn(i, right, dt);
                else if (free && MayChop(i, right)) StartChop(i, right);
            }
            return;
        }
        for (int i = 0; i < 2; i++)
        {
            freeKnown[i] = false;
            if (chops[i] != null) EndChop(i, false);
            if (pieceCuts[i] != null) EndPieceCut(i);
        }
    }

    // Where the free blade (drawn, lagging) and the controller's blade (where your hand says) are this frame,
    // and how fast each goes. False the first frame (or after a jump), when there's no going yet.
    private bool FollowFree(int i, bool right, float dt) // #46
    {
        Transform hand = right ? rightTarget : leftTarget;
        if (!blades.Has(right) || hand == null)
        {
            freeKnown[i] = false;
            return false;
        }
        Vector3 root = blades.FreeRoot(right);
        Vector3 tip = blades.FreeTip(right);
        if (justSnapped || (hand.position - ctlWasAt[i]).magnitude > Mathf.Max(transform.localScale.x, 0.4f))
            freeKnown[i] = false;
        bool known = freeKnown[i];
        ctlRootWent[i] = ctlRootGo[i];
        ctlTipWent[i] = ctlTipGo[i];
        if (known)
        {
            Quaternion turn = hand.rotation * Quaternion.Inverse(ctlWasTurn[i]);
            rootNow[i] = hand.position + turn * (root - ctlWasAt[i]);
            tipNow[i] = hand.position + turn * (tip - ctlWasAt[i]);
            ctlRootGo[i] = (rootNow[i] - root) / dt;
            ctlTipGo[i] = (tipNow[i] - tip) / dt;
            drawnRootGo[i] = (root - freeRootWas[i]) / dt;
            drawnTipGo[i] = (tip - freeTipWas[i]) / dt;
        }
        else
        {
            rootNow[i] = root;
            tipNow[i] = tip;
            drawnRootGo[i] = Vector3.zero;
            drawnTipGo[i] = Vector3.zero;
            ctlRootGo[i] = Vector3.zero;
            ctlTipGo[i] = Vector3.zero;
        }
        freeRootWas[i] = root;
        freeTipWas[i] = tip;
        ctlWasAt[i] = hand.position;
        ctlWasTurn[i] = hand.rotation;
        freeKnown[i] = true;
        return known;
    }

    // A blade may start a chop: out a moment, not holding or carrying anything on it, and not just lost or just chopped.
    private bool MayChop(int i, bool right) // #47
    {
        if (!blades.Out(right) || blades.OutFor(right) < 0.3f) return false;
        if (HoldsIn(i) || onBlade[i] || stacked[i].Count != 0) return false;
        if (Time.time - bladeLostAt[i] <= 0.5f) return false;
        if (Time.time - choppedAt[i] <= 0.15f) return false;
        return !SlabIn(right);
    }

    private bool ChoppingWith(int i) // #48
    {
        return chops[i] != null || pieceCuts[i] != null;
    }

    private bool JustChopped(int i) // #49
    {
        return Time.time - choppedAt[i] <= 0.4f;
    }

    // A blade, swept edge first into a part (or a loose piece) fast enough, starts a chop into it.
    // Its sweep this frame (from last frame's blade through the drawn one now to where the controller says) is
    // checked against every candidate's shapes, a substep at a time; the first touch is where it meets.
    private void StartChop(int i, bool right) // #50
    {
        float size = Mathf.Max(transform.localScale.x, 0.4f);
        Vector3 root = blades.FreeRoot(right);
        Vector3 tip = blades.FreeTip(right);
        Vector3 rn = rootNow[i];
        Vector3 tn = tipNow[i];
        Sweep way;
        way.a = sweptA[i];
        way.t = sweptT[i];
        way.a0 = root + (tip - root) * 0.2f;
        way.t0 = tip;
        way.a1 = rn + (tn - rn) * 0.2f;
        way.t1 = tn;
        float farNow = Mathf.Max((way.a1 - way.a0).magnitude, (way.t1 - way.t0).magnitude);
        float farThen = Mathf.Max((way.a0 - way.a).magnitude, (way.t0 - way.t).magnitude);
        way.on = farThen < size * 0.6f && sweptOn[i] == Time.frameCount - 1;
        way.steps = Steps(farNow);
        way.back = way.on ? Steps(farThen) : 1;
        sweptA[i] = way.a1;
        sweptT[i] = way.t1;
        sweptOn[i] = Time.frameCount;
        List<LookEnd> ends = lookEnds[i];
        if ((farNow < 0.0001f && (farThen < 0.0001f || !way.on)) || (head != null && Walled(head.position, root)))
        {
            ends.Clear();
            return;
        }
        endsNow.Clear();
        Candidates(way.a1 + (way.t1 - way.a1) * 0.5f, i);

        float reach = size * 0.012f;
        int next = 0;
        int best = -1;
        float bestU = 2f;
        float bestIn = 0f;
        GoreSection bestSection = GoreSection.Head;
        Vector3 hit = Vector3.zero;
        Vector3 onShape = Vector3.zero;
        Vector3 limb = Vector3.zero;
        Vector3 bladeA = Vector3.zero;
        Vector3 bladeB = Vector3.zero;
        Vector3 side = Vector3.zero;
        float radius = 0f;
        for (int k = 0; k < chopCands.Count; k++)
        {
            GillaWounds w = chopCands[k].Item4;
            w.Shapes(chopShapes);
            GoreSection last = GoreSection.Head;
            int n = 0;
            foreach ((GoreSection, Vector3, Vector3, float) shape in chopShapes)
            {
                GoreSection section = shape.Item1;
                n = section == last ? n + 1 : 0;
                int key = (int)section << 8 | n;
                Vector3 sa = shape.Item2;
                Vector3 sb = shape.Item3;
                float r = shape.Item4;
                int look = LookEnd.Of(ends, ref next, w, key, out Vector3 lookSide);
                float dThen = SawClosest(way.a, way.t, sa, sb, out Vector3 thenOnBlade, out Vector3 thenOnShape);
                if (look == 0) lookSide = thenOnShape - thenOnBlade;
                float dDrawn = SawClosest(way.a0, way.t0, sa, sb, out _, out _);
                float touch = reach + r;
                for (int s = way.From(touch - dThen > 0f, touch - dDrawn > 0f, look); s <= way.steps; s++)
                {
                    float u = way.U(s);
                    if (u > bestU) break;
                    way.At(s, out Vector3 A, out Vector3 T);
                    float d = SawClosest(A, T, sa, sb, out Vector3 onBlade, out Vector3 onIt);
                    float into = touch - d;
                    if (into <= 0f) continue;
                    if (u < bestU || into > bestIn)
                    {
                        bestSection = section;
                        bestIn = into;
                        hit = onBlade;
                        bestU = u;
                        best = k;
                        onShape = onIt;
                        limb = sb - sa;
                        bladeA = A;
                        bladeB = T;
                        side = lookSide;
                        radius = r;
                    }
                    break;
                }
                float dEnd = SawClosest(way.a1, way.t1, sa, sb, out Vector3 endOnBlade, out Vector3 endOnShape);
                LookEnd end;
                end.of = w;
                end.which = key;
                end.clear = touch - dEnd <= 0f;
                end.side = endOnShape - endOnBlade;
                endsNow.Add(end);
                last = section;
            }
        }

        GillaPieceId piece = FirstPiece(in way, ends, reach, bestU, out float pieceU, out Vector3 pieceOnBlade, out Vector3 onPiece,
            out Collider col, out Vector3 pieceA, out Vector3 pieceB);
        ends.Clear();
        ends.AddRange(endsNow);
        if (piece != null)
        {
            best = -1;
            bestU = pieceU;
            hit = pieceOnBlade;
            bladeA = pieceA;
            bladeB = pieceB;
        }
        else if (best < 0)
        {
            return;
        }

        NetworkApe ape;
        GillaDummy dummy;
        GillaCorpse body;
        GillaWounds cw;
        Transform frame;
        if (piece != null)
        {
            frame = piece.transform;
            ape = null;
            dummy = null;
            body = null;
            cw = null;
        }
        else
        {
            (ape, dummy, body, cw, frame) = chopCands[best];
        }

        // Where along the blade it met (0 at the root, 1 at the tip), and how fast the blade goes there:
        // the slower of the drawn blade and the controller's (this frame's, or last frame's when it met behind).
        Vector3 bladeWay = bladeB - bladeA;
        float sq = bladeWay.sqrMagnitude;
        float f = Mathf.Clamp01(Vector3.Dot(hit - bladeA, bladeWay) / Mathf.Max(sq, 1e-8f));
        float fb = Mathf.Clamp01(f * 0.8f + 0.2f);
        Vector3 drawn = Vector3.Lerp(drawnRootGo[i], drawnTipGo[i], fb);
        Vector3 ctl = bestU > 0f ? Vector3.Lerp(ctlRootGo[i], ctlTipGo[i], fb) : Vector3.Lerp(ctlRootWent[i], ctlTipWent[i], fb);
        Vector3 v = ctl.sqrMagnitude > drawn.sqrMagnitude ? drawn : ctl;
        float len = Mathf.Sqrt(sq);
        Vector3 axis = len > 1e-5f ? bladeWay / len : Vector3.zero;
        float along = Vector3.Dot(v, axis);
        Vector3 across = v - axis * along;

        string who;
        if (piece != null) who = "piece " + piece.key.ToString();
        else if (ape != null) who = ape.name;
        else if (dummy != null) who = "dummy " + dummy.BodyId.ToString();
        else who = "body " + body.Id.ToString();

        float acrossSpeed = across.magnitude;
        float need = size * 0.4f;
        if (acrossSpeed < need || Mathf.Abs(along) >= acrossSpeed * 0.84f)
        {
            object[] args = new object[7];
            args[0] = who;
            args[1] = piece != null ? "" : " " + bestSection.ToString();
            args[2] = acrossSpeed;
            args[3] = need;
            args[4] = along;
            args[5] = acrossSpeed * 0.84f;
            args[6] = v.magnitude;
            LastNoChop = string.Format("{0}{1}: {2:0.00} m/s across it (cuts from {3:0.00}), {4:0.00} along it (a thrust from {5:0.00}), {6:0.00} all told", args);
            return;
        }
        if (bestU <= 0f && piece == null && Vector3.Dot(side, drawn) <= 0f && Vector3.Dot(side, ctl) <= 0f)
        {
            LastNoChop = string.Format("{0} {1}: going away from it", who, bestSection);
            return;
        }
        if (WalledBut(root, hit, frame))
        {
            LastNoChop = who + (piece != null ? "" : " " + bestSection.ToString()) + ": a wall between";
            return;
        }
        Vector3 normal = Vector3.Cross(axis, across);
        if (normal.sqrMagnitude < 1e-10f) return;
        if (piece != null)
        {
            StartPieceCut(i, right, piece, col, hit, onPiece, axis, across, normal.normalized, fb, v, size);
            return;
        }

        if (!SawPlaneOf(cw, bestSection, hit, onShape, radius, normal.normalized, limb, out ChopPlane plane))
        {
            LastNoChop = string.Format("{0} {1}: no cut there", who, bestSection);
            return;
        }
        bool torso = bestSection == GoreSection.Torso;
        Chop c = new Chop();
        c.ape = ape;
        c.dummy = dummy;
        c.body = body;
        c.w = cw;
        c.section = bestSection;
        c.bone = plane.bone;
        c.along = plane.along;
        c.entry = plane.entry;
        c.way = plane.way;
        c.going = v;
        c.units = plane.units;
        // RECOVERY: unsure — two instructions here didn't disassemble; read as a (2.04, 1.16) constant pair (rodata 0x119CA5C).
        c.halfLength = radius * plane.units * (torso ? 1.3f : 1.45f) * 2.04f;
        c.through = radius * plane.units * 1.16f;
        c.f = fb;
        c.movedAt = Time.time;
        c.slot = -1;

        // On in a kerf already open on this part, near enough the same plane: the chop goes on in it.
        string onIn = "";
        foreach ((int, GoreSection, GillaRip.Along, Vector3, Vector3, Vector3) kerf in cw.OpenKerfs())
        {
            if (kerf.Item2 != bestSection) continue;
            if (Turned(kerf.Item3, c.along) > 25f) continue;
            float off = Vector3.Dot(kerf.Item3.n, plane.along.n) < 0f ? plane.along.off : -plane.along.off;
            if (Mathf.Abs(kerf.Item3.off + off) > 0.02f) continue;
            Vector3 kway = kerf.Item5.normalized;
            c.slot = kerf.Item1;
            c.along = kerf.Item3;
            c.way = kway;
            c.entry = kerf.Item4 - kway * kerf.Item6.z + kway * 0.009f;
            c.depth = Mathf.Clamp(kerf.Item6.z * 2f - 0.009f, 0f, c.through * 0.98f);
            c.halfLength = Mathf.Max(c.halfLength, kerf.Item6.y);
            c.bone = cw.BodyBone(bestSection, c.entry);
            onIn = " (on in its cut)";
            break;
        }
        if (c.slot < 0)
        {
            c.slot = cw.KerfOn(bestSection, c.along);
            if (c.slot < 0) c.slot = cw.FreeKerf(bestSection);
        }

        Vector3 entryW = cw.World(c.bone, c.entry);
        Vector3 inW = cw.World(c.bone, c.entry + c.way * 0.05f);
        Vector3 dIn = inW - entryW;
        float m = dIn.magnitude / 0.05f;
        if (m > 1e-5f)
        {
            Vector3 inDir = dIn / (m * 0.05f);
            float met = Vector3.Dot(hit - entryW, inDir) / m;
            c.metAt = met > 0f ? 0f : met;
        }
        c.skinAt = entryW;
        c.bladeAt = rootNow[i] + (tipNow[i] - rootNow[i]) * c.f;
        float needs = (bestSection == GoreSection.Torso ? 3.6f : (bestSection == GoreSection.Head ? 3f : 2.4f)) * size;
        c.power = Mathf.Clamp01(across.magnitude / needs);
        c.boneSaid = c.depth >= c.through * 0.3f;
        c.blade = BodyWay(cw, c.bone, hit, axis);
        chops[i] = c;
        Chops = Chops + 1;
        object[] said = new object[7];
        said[0] = who;
        said[1] = bestSection;
        said[2] = onIn;
        said[3] = across.magnitude;
        said[4] = c.power;
        said[5] = c.depth / c.through;
        said[6] = fb;
        LastChop = string.Format("{0} {1}{2}: {3:0.00} m/s across, {4:0.00} of what it needs, from {5:0.00} of the way on through, {6:0.00} along the blade", said);

        Vector3 at = cw.World(c.bone, c.entry + c.way * c.depth);
        blades.ChopSound(at, c.power);
        Blood.Chain(at, (across.normalized * -0.6f + Vector3.up * 0.5f + UnityEngine.Random.insideUnitSphere * 0.3f).normalized, 8, 1, 1f);
        Buzz(right ? XRNode.RightHand : XRNode.LeftHand, c.power * 0.45f + 0.55f, 0.07f);
        c.bledAt = Time.time;
        Place(c, right);
        Say(c, right, true, false, false);

        // How many substeps a sweep this far takes (one per 2 cm, scaled; 1 to 12).
        int Steps(float far)
        {
            return Math.Max(1, Math.Min(12, (int)Math.Ceiling(far / (size * 0.02f))));
        }
    }

    // RECOVERY: stand-in for GillaSawHits.Closest (internal in the build, private in the project's GillaSaw.cs):
    // the nearest points of two segments, and how far apart they are. Same math as the project's.
    private static float SawClosest(Vector3 a0, Vector3 a1, Vector3 b0, Vector3 b1, out Vector3 onA, out Vector3 onB)
    {
        Vector3 d1 = a1 - a0;
        Vector3 d2 = b1 - b0;
        Vector3 r = a0 - b0;
        float a = Vector3.Dot(d1, d1);
        float e = Vector3.Dot(d2, d2);
        float f = Vector3.Dot(d2, r);
        float s;
        float t;
        if (a <= 1e-9f && e <= 1e-9f)
        {
            onA = a0;
            onB = b0;
            return (a0 - b0).magnitude;
        }
        if (a <= 1e-9f)
        {
            s = 0f;
            t = Mathf.Clamp01(f / e);
        }
        else
        {
            float c = Vector3.Dot(d1, r);
            if (e <= 1e-9f)
            {
                t = 0f;
                s = Mathf.Clamp01(-c / a);
            }
            else
            {
                float b = Vector3.Dot(d1, d2);
                float denom = a * e - b * b;
                s = denom > 1e-9f ? Mathf.Clamp01((b * f - c * e) / denom) : 0f;
                t = (b * s + f) / e;
                if (t < 0f)
                {
                    t = 0f;
                    s = Mathf.Clamp01(-c / a);
                }
                else if (t > 1f)
                {
                    t = 1f;
                    s = Mathf.Clamp01((b - c) / a);
                }
            }
        }
        onA = a0 + d1 * s;
        onB = b0 + d2 * t;
        return (onA - onB).magnitude;
    }

    // RECOVERY: stand-in for GillaSawHits.Plane (internal in the build: bone, entry, way, units, stretch, along).
    private struct ChopPlane
    {
        public string bone;
        public Vector3 entry;
        public Vector3 way;
        public float units;
        public float stretch;
        public GillaRip.Along along;
    }

    private static System.Reflection.MethodInfo sawPlaneOf;

    // RECOVERY: stand-in for GillaSawHits.PlaneOf(w, section, onBar, onShape, radius, normal, limb, out Plane)
    // (internal in the build, private in the project's GillaSaw.cs, whose Plane names its fields at/inward/size):
    // calls the project's one and reads its plane. Once GillaSaw.cs makes PlaneOf and Plane internal, call it.
    private static bool SawPlaneOf(GillaWounds w, GoreSection section, Vector3 onBar, Vector3 onShape, float radius, Vector3 normal, Vector3 limb, out ChopPlane p)
    {
        p = default;
        if (w == null) return false;
        if (sawPlaneOf == null)
            sawPlaneOf = typeof(GillaSawHits).GetMethod("PlaneOf", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Static);
        if (sawPlaneOf == null) return false;
        object[] args = { w, section, onBar, onShape, radius, normal, limb, null };
        if (!(bool)sawPlaneOf.Invoke(null, args)) return false;
        object got = args[7];
        Type t = got.GetType();
        p.bone = (string)t.GetField("bone").GetValue(got);
        p.entry = (Vector3)t.GetField("at").GetValue(got);
        p.way = (Vector3)t.GetField("inward").GetValue(got);
        p.units = (float)t.GetField("size").GetValue(got);
        p.stretch = (float)t.GetField("stretch").GetValue(got);
        p.along = (GillaRip.Along)t.GetField("along").GetValue(got);
        return true;
    }

    // What a blade near here might chop: other players (held ones, or ones you may touch that aren't busy unless
    // falling or down), standing or held dummies, and bodies, none just chopped dead; within 2.5 m.
    private void Candidates(Vector3 near, int i) // #51
    {
        chopCands.Clear();
        foreach (NetworkApe a in NetworkApe.All)
        {
            if (a == null || a == NetworkApe.Local || a.head == null || a.tearing == null) continue;
            if (!a.tearing.gameObject.activeInHierarchy) continue;
            if ((a.head.position - near).sqrMagnitude > 6.25f) continue;
            if (a != held && a != second)
            {
                if (!CanTouch(a, false)) continue;
                if (a.Busy && !a.LetGoHere && !a.DownHere) continue;
            }
            if (chopKilled.TryGetValue(a, out float until) && Time.time < until) continue;
            GillaWounds w = GillaWounds.On(a.tearing);
            if (w == null) continue;
            chopCands.Add((a, null, null, w, a.transform));
        }
        foreach (GillaDummy d in GillaDummy.All)
        {
            if (d == null || !d.Alive || d.tearing == null) continue;
            if (!d.tearing.gameObject.activeInHierarchy) continue;
            if ((d.Middle - near).sqrMagnitude > 6.25f) continue;
            if (!d.Standing && d != heldDummy && d != secondDummy) continue;
            if (chopKilled.TryGetValue(d, out float until) && Time.time < until) continue;
            GillaWounds w = GillaWounds.On(d.tearing);
            if (w == null) continue;
            chopCands.Add((null, d, null, w, d.transform));
        }
        foreach (GillaCorpse c in GillaCorpse.All)
        {
            if (c == null || !c.gameObject.activeInHierarchy) continue;
            if ((c.MiddleNow - near).sqrMagnitude > 6.25f) continue;
            if (chopKilledOwners.TryGetValue(c.Owner, out float until) && Time.time < until) continue;
            GillaWounds w = c.Sawable;
            if (w == null) continue;
            chopCands.Add((null, null, c, w, c.transform));
        }
    }

    // A chop going on: the blade works on in through the part (quick through skin and flesh, slow through bone,
    // quicker the harder it was swung), waits a moment at the far side for the cut there, then goes through.
    private void CutOn(int i, bool right, float dt) // #52
    {
        Chop c = chops[i];
        if (!Alive(c) || !blades.Held(right) || !blades.Has(right))
        {
            LastChopOut = Alive(c) ? (blades.Has(right) ? "the blade's going in" : "no blade") : "they're gone (off the network, made a body, or that part off)";
            EndChop(i, true);
            return;
        }
        Vector3 entryW = c.w.World(c.bone, c.entry);
        Vector3 inW = c.w.World(c.bone, c.entry + c.way * 0.05f);
        Vector3 dIn = inW - entryW;
        float m = dIn.magnitude / 0.05f;
        if (m < 1e-5f)
        {
            EndChop(i, true);
            return;
        }
        if (Time.time - c.movedAt > 2.5f)
        {
            LastChopOut = string.Format("stuck (the cut {0:0} cm in, {1:0.00} of the way, its cut not worked out here)", m * c.depth * 100f, c.depth / c.through);
            EndChop(i, true);
            return;
        }
        float frac = c.depth / c.through;
        bool soft = frac < 0.3f || frac >= 0.7f;
        float speed = (soft ? 1.1f : 0.3f) * (Mathf.Clamp01(c.power) * 0.8f + 1f) / m;
        float next = Mathf.MoveTowards(c.depth, c.through, speed * dt);
        float limit = c.through * 0.92f;
        if (next > limit && !c.w.SawReady(c.section, c.along))
        {
            if (c.waitFrom < 0f) c.waitFrom = Time.time;
            if (Time.time - c.waitFrom < 1.5f) next = Mathf.Max(c.depth, limit);
        }
        float was = c.depth + 1e-6f;
        if (next > was) c.movedAt = Time.time;
        bool bone = false;
        if (!c.boneSaid && next >= c.through * 0.3f)
        {
            bone = true;
            c.boneSaid = true;
        }
        XRNode node = right ? XRNode.RightHand : XRNode.LeftHand;
        c.depth = next;
        Vector3 at = c.w.World(c.bone, c.entry + c.way * next);
        bool moved = next > was;
        if (bone)
        {
            blades.BoneSound(at);
            Buzz(node, 1f, 0.09f);
        }
        else if (moved)
        {
            Buzz(node, soft ? 0.4f : 0.85f, Mathf.Max(dt * 1.5f, 0.02f));
        }
        if (moved && Time.time - c.bledAt >= 0.09f)
        {
            c.bledAt = Time.time;
            Vector3 inDir = dIn / (m * 0.05f);
            Vector3 dir = (inDir * -0.7f + Vector3.up * 0.5f + UnityEngine.Random.insideUnitSphere * 0.3f).normalized;
            Blood.Chain(entryW + (at - entryW) * 0.25f, dir, 4, 0, 1f);
        }
        if (c.depth < c.through - 1e-5f)
        {
            Place(c, right);
            if (bone || (moved && Time.time - c.sentAt >= 0.15f) || Time.time - c.sentAt >= 0.3f)
                Say(c, right, false, bone, false);
            return;
        }
        Through(i, right);
    }

    // The blade's gone right through: the part comes off (by its owner for a player, here for a dummy, for all for a
    // body), a head or chest cut kills, and the blood goes the way the blade went.
    private void Through(int i, bool right) // #53
    {
        Chop c = chops[i];
        Say(c, right, false, false, false);
        Vector3 going = c.going;
        if (c.ape != null)
        {
            if (c.ape.Object != null && c.ape.Object.IsValid)
                c.ape.RPC_ChopThrough((byte)c.section, c.along.n, c.along.off, going);
        }
        else if (c.dummy != null)
        {
            c.dummy.ChopThrough(c.section, c.along, going);
        }
        else if (c.body != null)
        {
            NetworkApe me = NetworkApe.Local;
            if (me != null && me.Object != null && me.Object.IsValid)
                me.RPC_ChopCorpse(c.body.Id, (byte)c.section, (byte)c.slot, c.along.n, c.along.off, Vector3.zero, Vector3.up, Vector3.one, c.blade, 0, going, true);
            else
                GillaCorpse.ChopThrough(c.body.Id, c.section, c.along, NetworkApe.ChopFling(going));
        }
        ChopsThrough = ChopsThrough + 1;
        if (c.section <= GoreSection.Torso && (c.ape != null || c.dummy != null))
        {
            chopKilled[c.Who] = Time.time + 0.75f;
            chopKilledOwners[c.ape != null ? c.ape.Owner.PlayerId : c.dummy.BodyId] = Time.time + 0.75f;
        }
        Vector3 at = c.w.World(c.bone, c.entry + c.way * c.through * 0.5f);
        Vector3 g = going.sqrMagnitude > 0.0001f ? going.normalized : Vector3.up;
        Blood.Chain(at, (g + Vector3.up * 0.6f).normalized, 18, 2, 1f);
        Buzz(right ? XRNode.RightHand : XRNode.LeftHand, 1f, 0.15f);
        LastChopOut = "through";
        EndChop(i, false);
    }

    private void EndChop(int i, bool sayOut) // #54
    {
        Chop c = chops[i];
        chops[i] = null;
        choppedAt[i] = Time.time;
        if (blades != null) blades.Unpin(i == 1);
        if (sayOut && Alive(c)) Say(c, i == 1, false, false, true);
    }

    // What a chop's in is still there: its body's on with that bone, and the player (still on the network),
    // dummy (alive) or body (still the same) it's on.
    private static bool Alive(Chop c) // #55
    {
        if (c.w == null || !c.w.isActiveAndEnabled || !c.w.HasBone(c.bone)) return false;
        if (c.ape != null)
        {
            if (c.ape.Object == null || !c.ape.Object.IsValid) return false;
            if (c.ape.tearing == null) return false;
            return c.ape.tearing.gameObject.activeInHierarchy;
        }
        if (c.dummy != null)
        {
            if (!c.dummy.Alive || c.dummy.tearing == null) return false;
            return c.dummy.tearing.gameObject.activeInHierarchy;
        }
        if (c.body != null) return c.body.Sawable == c.w;
        return false;
    }

    // The cut shown so far here, and the blade pinned in it.
    private void Place(Chop c, bool right) // #56
    {
        Slot(c, out Vector3 middle, out Vector3 half);
        c.w.Kerf(c.slot, c.section, c.along, middle, c.way, half, true);
        blades.PinTo(right, c.w, c.bone, c.entry + c.way * c.depth, c.blade, c.f, 0.2f);
    }

    // The cut as it is, told to the others (by the player it's on's owner, here for a dummy, for all for a body).
    private void Say(Chop c, bool right, bool goneIn, bool bone, bool outNow) // #57
    {
        c.sentAt = Time.time;
        Slot(c, out Vector3 middle, out Vector3 half);
        byte stage = SkewerBlades.ChopStage(right, c.f, goneIn, bone, outNow);
        if (c.ape != null)
        {
            if (c.ape.Object != null && c.ape.Object.IsValid)
                c.ape.RPC_ChopBite((byte)c.section, (byte)c.slot, c.along.n, c.along.off, middle, c.way, half, c.blade, stage);
        }
        else if (c.dummy != null)
        {
            c.dummy.ChopBite(c.section, c.slot, c.along, middle, c.way, half, c.blade, stage);
        }
        else if (c.body != null)
        {
            NetworkApe me = NetworkApe.Local;
            if (me != null && me.Object != null && me.Object.IsValid)
                me.RPC_ChopCorpse(c.body.Id, (byte)c.section, (byte)c.slot, c.along.n, c.along.off, middle, c.way, half, c.blade, stage, c.going, false);
            else
                GillaCorpse.SawBite(c.body.Id, c.section, c.slot, c.along, middle, c.way, half, false);
        }
    }

    // The slot a chop's cut so far: from just outside the skin in to how deep it is, the blade's thickness across.
    private static void Slot(Chop c, out Vector3 middle, out Vector3 half) // #58
    {
        middle = (c.entry + c.way * -0.009f + (c.entry + c.way * c.depth)) * 0.5f;
        half = new Vector3(0.0045f, c.halfLength, (c.depth + 0.009f) * 0.5f);
    }

    // A way in the world as a way in the body (at a point on a bone), or up when it comes to nothing.
    private static Vector3 BodyWay(GillaWounds w, string bone, Vector3 at, Vector3 way) // #59
    {
        Vector3 d = w.OnBody(bone, at + way * 0.05f) - w.OnBody(bone, at);
        return d.sqrMagnitude > 1e-12f ? d.normalized : Vector3.up;
    }

    // How far two cut planes are turned from each other (degrees, either way round).
    private static float Turned(GillaRip.Along a, GillaRip.Along b) // #60
    {
        return Mathf.Min(Vector3.Angle(a.n, b.n), Vector3.Angle(a.n, -b.n));
    }

    // How far apart two cut planes sit (along the first's normal, either way round).
    private static float Moved(GillaRip.Along a, GillaRip.Along b) // #61
    {
        return Mathf.Abs(a.off + (Vector3.Dot(a.n, b.n) < 0f ? b.off : -b.off));
    }

    // ---- piece cuts ----

    // The first loose piece the blade's sweep meets (before the part it met, if any): one not held by someone else,
    // ready to slice and not off a body just chopped dead. Each piece's ends are noted for next frame.
    private GillaPieceId FirstPiece(in Sweep way, List<LookEnd> ended, float half, float before, out float u, out Vector3 onBlade, out Vector3 onPiece, out Collider col, out Vector3 bladeA, out Vector3 bladeB) // #64
    {
        u = 2f;
        bladeB = Vector3.zero;
        bladeA = Vector3.zero;
        onPiece = Vector3.zero;
        onBlade = Vector3.zero;
        col = null;
        if (GillaPieceId.All.Count == 0) return null;
        Bounds swept = new Bounds(way.a0, Vector3.zero);
        swept.Encapsulate(way.t0);
        swept.Encapsulate(way.a1);
        swept.Encapsulate(way.t1);
        if (way.on)
        {
            swept.Encapsulate(way.a);
            swept.Encapsulate(way.t);
        }
        swept.Expand(half + half + 0.02f);
        int me = NetworkApe.Local != null ? NetworkApe.Local.owner : PlayerRef.None.PlayerId;
        int next = ended.Count >= 1 ? endsNow.Count % ended.Count : 0;
        GillaPieceId found = null;
        foreach (GillaPieceId p in GillaPieceId.All)
        {
            if (p == null) continue;
            if (p.Held && p.HeldIn.by != me) continue;
            if (!GillaSlice.Ready(p)) continue;
            if (p.body != null && chopKilledOwners.TryGetValue(p.body.Owner, out float until) && Time.time < until) continue;
            Collider[] cs = p.Colliders;
            bool near = false;
            for (int k = 0; k < cs.Length; k++)
            {
                if (Cuttable(cs[k]) && cs[k].bounds.Intersects(swept))
                {
                    near = true;
                    break;
                }
            }
            LookEnd end;
            end.of = p;
            end.which = -1;
            end.side = Vector3.zero;
            if (!near)
            {
                end.clear = true;
                endsNow.Add(end);
                continue;
            }
            bool then = way.on && PieceTouch(p, way.a, way.t, half, out _, out _, out _);
            bool now = PieceTouch(p, way.a0, way.t0, half, out _, out _, out _);
            int look = LookEnd.Of(ended, ref next, p, -1, out _);
            for (int s = way.From(then, now, look); s <= way.steps; s++)
            {
                float us = way.U(s);
                if (us > before || us >= u) break;
                way.At(s, out Vector3 A, out Vector3 T);
                if (PieceTouch(p, A, T, half, out Vector3 ob, out Vector3 op, out Collider oc))
                {
                    u = us;
                    onBlade = ob;
                    onPiece = op;
                    col = oc;
                    found = p;
                    bladeA = A;
                    bladeB = T;
                    break;
                }
            }
            end.clear = !PieceTouch(p, way.a1, way.t1, half, out _, out _, out _);
            endsNow.Add(end);
        }
        return found;
    }

    // A collider a blade can cut: on, solid, and (a mesh) convex.
    private static bool Cuttable(Collider c) // #65
    {
        if (c == null || !c.enabled || c.isTrigger || !c.gameObject.activeInHierarchy) return false;
        MeshCollider m = c as MeshCollider;
        if (m == null) return true;
        return m.convex;
    }

    // Whether a blade segment comes within half its thickness of a piece: the nearest of nine points along it.
    private static bool PieceTouch(GillaPieceId p, Vector3 a, Vector3 b, float half, out Vector3 onBlade, out Vector3 onPiece, out Collider col) // #66
    {
        onPiece = Vector3.zero;
        onBlade = Vector3.zero;
        col = null;
        Collider[] cs = p.Colliders;
        float best = half;
        for (int k = 0; k < cs.Length; k++)
        {
            Collider c = cs[k];
            if (!Cuttable(c)) continue;
            for (int s = 0; s < 9; s++)
            {
                Vector3 q = a + (b - a) * Mathf.Clamp01(s / 8f);
                Vector3 on = c.ClosestPoint(q);
                float d = (on - q).magnitude;
                if (d > best) continue;
                onBlade = q;
                onPiece = on;
                col = c;
                best = d;
            }
        }
        return col != null;
    }

    // How thick a piece is the way a blade goes in (3 cm to 70 cm): cast back at it from 1.5 m on through.
    private static float PieceThick(GillaPieceId p, Vector3 entry, Vector3 way) // #67
    {
        Vector3 back = way.magnitude > 1e-5f ? -way.normalized : Vector3.zero;
        Collider[] cs = p.Colliders;
        Vector3 from = entry + way * 1.5f;
        float thick = 0f;
        for (int k = 0; k < cs.Length; k++)
        {
            Collider c = cs[k];
            if (c == null || !c.enabled || c.isTrigger || !c.gameObject.activeInHierarchy) continue;
            if (c.Raycast(new Ray(from, back), out RaycastHit hit, 1.5f))
                thick = Mathf.Max(thick, 1.5f - hit.distance);
        }
        return Mathf.Clamp(thick, 0.03f, 0.7f);
    }

    // A blade starts cutting into a loose piece: noted in the piece's (or its collider's) own space.
    private void StartPieceCut(int i, bool right, GillaPieceId p, Collider col, Vector3 onBlade, Vector3 onPiece, Vector3 axis, Vector3 across, Vector3 normal, float f, Vector3 v, float size) // #68
    {
        float acrossSpeed = across.magnitude;
        Vector3 acrossWay = acrossSpeed > 1e-5f ? across / acrossSpeed : Vector3.zero;
        Transform frame = col != null ? col.transform : p.transform;
        PieceCut c = new PieceCut();
        c.piece = p;
        c.key = p.key;
        c.frame = frame;
        c.f = f;
        c.going = v;
        Vector3 entry = onPiece - normal * Vector3.Dot(onPiece - onBlade, normal);
        c.entry = frame.InverseTransformPoint(entry);
        c.way = frame.InverseTransformDirection(acrossWay);
        c.normal = frame.InverseTransformDirection(normal);
        c.blade = frame.InverseTransformDirection(axis);
        c.thick = PieceThick(p, entry, acrossWay);
        c.power = Mathf.Clamp01(acrossSpeed / (size * 3.6f));
        c.boneSaid = c.thick < 0.07f;
        pieceCuts[i] = c;
        Chops = Chops + 1;
        object[] args = new object[5];
        args[0] = p.key;
        args[1] = acrossSpeed;
        args[2] = c.power;
        args[3] = c.thick * 100f;
        args[4] = f;
        LastChop = string.Format("piece {0}: {1:0.00} m/s across, {2:0.00} of what it needs, {3:0} cm through it there, {4:0.00} along the blade", args);
        blades.ChopSound(entry, c.power);
        Vector3 dir = (Vector3.up * 0.5f - acrossWay * 0.6f + UnityEngine.Random.insideUnitSphere * 0.3f).normalized;
        Blood.Chain(entry, dir, 8, 1, 1f);
        Buzz(right ? XRNode.RightHand : XRNode.LeftHand, c.power * 0.45f + 0.55f, 0.07f);
        c.bledAt = Time.time;
        PinPiece(c, right);
    }

    // A cut into a piece going on, like a chop's (thin pieces and their skin and middle quick, the rest slow).
    private void CutOnPiece(int i, bool right, float dt) // #69
    {
        PieceCut c = pieceCuts[i];
        bool there = c.piece != null && c.piece.isActiveAndEnabled && c.frame != null && c.frame.gameObject.activeInHierarchy
            && GillaSlice.Find(c.key) == c.piece;
        if (!there || !blades.Held(right) || !blades.Has(right))
        {
            LastChopOut = !there ? "the piece gone" : (blades.Has(right) ? "the blade's going in" : "no blade");
            EndPieceCut(i);
            return;
        }
        float frac = c.depth / c.thick;
        bool soft = c.thick < 0.07f || frac < 0.3f || frac >= 0.7f;
        float speed = (soft ? 1.1f : 0.3f) * (Mathf.Clamp01(c.power) * 0.8f + 1f);
        float next = Mathf.MoveTowards(c.depth, c.thick, speed * dt);
        bool bone = next >= c.thick * 0.3f && !c.boneSaid;
        if (bone) c.boneSaid = true;
        XRNode node = right ? XRNode.RightHand : XRNode.LeftHand;
        c.depth = next;
        Vector3 entryW = c.frame.TransformPoint(c.entry);
        Vector3 wayW = c.frame.TransformDirection(c.way);
        Vector3 at = entryW + wayW * c.depth;
        if (bone)
        {
            blades.BoneSound(at);
            Buzz(node, 1f, 0.09f);
        }
        else
        {
            Buzz(node, soft ? 0.4f : 0.85f, Mathf.Max(dt * 1.5f, 0.02f));
        }
        if (Time.time - c.bledAt >= 0.09f)
        {
            c.bledAt = Time.time;
            Vector3 dir = (wayW * -0.7f + Vector3.up * 0.5f + UnityEngine.Random.insideUnitSphere * 0.3f).normalized;
            Blood.Chain(entryW + (at - entryW) * 0.25f, dir, 4, 0, 1f);
        }
        if (c.depth < c.thick - 1e-5f) PinPiece(c, right);
        else PieceThrough(i, right);
    }

    // Through a piece: it's sliced at the middle of the cut (and told to the others), blood the way the blade went.
    private void PieceThrough(int i, bool right) // #70
    {
        PieceCut c = pieceCuts[i];
        Vector3 entryW = c.frame.TransformPoint(c.entry);
        Vector3 normalW = c.frame.TransformDirection(c.normal);
        Vector3 wayW = c.frame.TransformDirection(c.way);
        PieceKey key = c.key;
        Vector3 mid = entryW + wayW * (c.thick * 0.5f);
        if (!GillaSlice.Slice(c.piece, mid, normalW, out byte frame, out Vector3 localPoint, out Vector3 localNormal))
        {
            LastChopOut = "the piece wouldn't cut: " + GillaSlice.LastRefused;
            EndPieceCut(i);
            return;
        }
        NetworkApe me = NetworkApe.Local;
        if (me != null && me.Object != null && me.Object.IsValid)
            me.RPC_SawSlice(key.kind, key.id, key.part, key.path, frame, localPoint, localNormal);
        ChopsThrough = ChopsThrough + 1;
        PiecesCut = PiecesCut + 1;
        Vector3 g = c.going.sqrMagnitude > 0.0001f ? c.going.normalized : Vector3.up;
        Blood.Chain(mid, (g + Vector3.up * 0.6f).normalized, 18, 2, 1f);
        Buzz(right ? XRNode.RightHand : XRNode.LeftHand, 1f, 0.15f);
        LastChopOut = "through the piece";
        EndPieceCut(i);
    }

    private void PinPiece(PieceCut c, bool right) // #71
    {
        Vector3 at = c.frame.InverseTransformPoint(c.frame.TransformPoint(c.entry) + c.frame.TransformDirection(c.way) * c.depth);
        blades.PinTo(right, c.frame, at, c.blade, c.f, 0.2f);
    }

    private void EndPieceCut(int i) // #72
    {
        pieceCuts[i] = null;
        choppedAt[i] = Time.time;
        if (blades != null) blades.Unpin(i == 1);
    }

    // Forget what was chopped dead a moment ago (and anything since gone).
    private void ForgetChopKilled() // #73
    {
        if (chopKilled.Count >= 1)
        {
            List<UnityEngine.Object> gone = null;
            foreach (KeyValuePair<UnityEngine.Object, float> kv in chopKilled)
            {
                if (kv.Key != null && Time.time < kv.Value) continue;
                if (gone == null) gone = new List<UnityEngine.Object>();
                gone.Add(kv.Key);
            }
            if (gone != null)
            {
                foreach (UnityEngine.Object o in gone) chopKilled.Remove(o);
            }
        }
        if (chopKilledOwners.Count > 0)
        {
            List<int> gone = null;
            foreach (KeyValuePair<int, float> kv in chopKilledOwners)
            {
                if (Time.time < kv.Value) continue;
                if (gone == null) gone = new List<int>();
                gone.Add(kv.Key);
            }
            if (gone != null)
            {
                foreach (int o in gone) chopKilledOwners.Remove(o);
            }
        }
    }
}
