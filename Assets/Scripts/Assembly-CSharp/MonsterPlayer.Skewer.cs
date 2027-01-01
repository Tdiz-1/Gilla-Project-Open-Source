// ORIGINAL PROJECT ATTRIBUTION
// Project made by Tdiz (https://github.com/Tdiz-1). This notice must not be removed.
// Please preserve the original developer credits and attribution.
// This project contains substantial restoration, development,
// optimization, and implementation work by the credited developer.
// Future modifications and contributions should retain existing
// attribution and acknowledge the original work.

// Rebuilt from the decompiled build (IL2CPP ISIL of the shipped Gilla build), not the original source.
// MonsterPlayer, part: the skewer blades (#234-#285). Methods are in the build's order (#n = the method's place in the build's list).
using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.XR;
using Fusion;

public partial class MonsterPlayer
{
    // #234: someone on both blades at once.
    public bool OnBothBlades => twoIn;

    // #235: wearing a monster with skewer blades.
    // RECOVERY: internal (private in the build) for the owner's GillaSkewerVideoTest.
    internal bool Skewers => blades != null;

    // #236
    public SkewerBlades Blades => blades;

    // #237-#240: what's on each blade.
    public bool OnBlade(bool right) { return onBlade[right ? 1 : 0]; }
    public float BladeAlong(bool right) { return bladeAlong[right ? 1 : 0]; }
    public bool DrivenIn(bool right) { return rides[right ? 1 : 0].driven; }
    public float BladeThick(bool right) { return rides[right ? 1 : 0].thick; }

    // #243-#244: how many are stacked behind the first on a blade, and how far along the k-th is.
    public int Stacked(bool right) { return stacked[right ? 1 : 0].Count; }

    public float StackedAlong(bool right, int k)
    {
        List<Skewered> on = stacked[right ? 1 : 0];
        if (k < 0 || k >= on.Count) return -1f;
        return on[k].along;
    }

    // #245: each frame: the blades of the monster you wear, your grips on them, and how each tip is going
    // (as drawn, and as your hand has it).
    private void SkewerGrips(float dt)
    {
        if (worn != bladesOf)
        {
            // a new body: whatever was on the old blades falls off
            DropStacked(0, Vector3.zero);
            DropStacked(1, Vector3.zero);
            bladesOf = worn;
            blades = SkewerBlades.On(worn);
            onBlade[0] = false;
            onBlade[1] = false;
            inHeld[0] = false;
            inHeld[1] = false;
            twoIn = false;
            tipKnown[0] = false;
            tipKnown[1] = false;
            Stabs = 0;
            chops[1] = null;
            chops[0] = null;
            freeKnown[0] = false;
            freeKnown[1] = false;
            Chops = 0;
            ChopsThrough = 0;
        }
        if (!Skewers) return;
        if (twoIn && held == null && heldDummy == null) twoIn = false;
        gripL = BladeGrip(0, gripL);
        gripR = BladeGrip(1, gripR);
        for (int i = 0; i < 2; i++)
        {
            bool right = i == 1;
            Transform hand = right ? rightTarget : leftTarget;
            if (!blades.Has(right) || !(dt > 0f))
            {
                tipKnown[i] = false;
                continue;
            }
            Vector3 tip = blades.Tip(right);
            tipGoing[i] = tipKnown[i] ? (tip - tipWas[i]) / dt : Vector3.zero;
            if (tipKnown[i] && hand != null)
            {
                Vector3 now = hand.position + hand.rotation * tipInHand[i];
                Vector3 was = handWasAt[i] + handWasTurn[i] * tipInHand[i];
                handTipGoing[i] = (now - was) / dt;
            }
            else
            {
                handTipGoing[i] = Vector3.zero;
            }
            tipWas[i] = tip;
            if (hand != null)
            {
                tipInHand[i] = Quaternion.Inverse(hand.rotation) * (tip - hand.position);
                handWasAt[i] = hand.position;
                handWasTurn[i] = hand.rotation;
            }
            tipKnown[i] = true;
        }
    }

    // #246: a hand's grip with a blade out (on both blades the other hand counts as holding): what's on it is held while the blade is; a hand holding nothing
    // grips as the blade does.
    private bool BladeGrip(int i, bool grip)
    {
        bool holds = HoldsIn(i) || (twoIn && heldRight != (i == 1));
        if (!holds && onBlade[i])
        {
            onBlade[i] = false;
            bladeLostAt[i] = Time.time;
        }
        bool right = i == 1;
        if (onBlade[i]) return blades.Held(right);
        if (!holds && grip) return !blades.Held(right);
        return holds && grip;
    }

    // #247: something in that hand (someone, a dummy, a body or a part, a piece, or someone just dead there).
    private bool HoldsIn(int i)
    {
        bool right = i == 1;
        if ((held != null || heldDummy != null) && heldRight == right) return true;
        if ((second != null || secondDummy != null) && secondRight == right) return true;
        if (bodyOf[i] >= 0) return true;
        if (pieceIn[i] != null) return true;
        return deadBody[i] >= 0;
    }

    // #248: a blade out, with nothing in its hand, that can stab now.
    private bool BladeFree(bool right)
    {
        if (!Skewers || !blades.Out(right)) return false;
        int i = right ? 1 : 0;
        if (HoldsIn(i)) return false;
        if (Time.time - bladeLostAt[i] <= 0.5f) return false;
        if (SlabIn(right) || ChoppingWith(i)) return false;
        return !JustChopped(i);
    }

    // #249: how fast a point f along the blade is going, along the blade and across it: the slower of the
    // blade as drawn and as your controller moved it.
    private void BladeGoing(bool right, float f, out float along, out float across)
    {
        along = 0f;
        across = 0f;
        int i = right ? 1 : 0;
        if (!freeKnown[i]) return;
        float u = Mathf.Clamp01(f);
        Vector3 drawn = Vector3.Lerp(drawnRootGo[i], drawnTipGo[i], u);
        Vector3 ctl = Vector3.Lerp(ctlRootGo[i], ctlTipGo[i], u);
        Vector3 way = blades.Way(right);
        Vector3 go = ctl.sqrMagnitude > drawn.sqrMagnitude ? drawn : ctl;
        along = Vector3.Dot(go, way);
        across = (go - way * along).magnitude;
    }

    // #250: how fast the blade's going point first (and how fast at all).
    private float Thrust(bool right, out float speed)
    {
        float along, across;
        BladeGoing(right, 1f, out along, out across);
        speed = Mathf.Sqrt(along * along + across * across);
        return along;
    }

    // #251: driven point first hard enough (or just shot out).
    private bool Stabbing(bool right, float f)
    {
        if (blades.OutFor(right) < 0.3f) return true;
        float along, across;
        BladeGoing(right, f, out along, out across);
        if (along < Mathf.Max(transform.localScale.x, 0.4f) * 0.8f) return false;
        return along >= across * 0.84f;
    }

    // #252
    private bool MayStab(bool right)
    {
        if (blades.OutFor(right) < 0.3f) return true;
        float along, across;
        BladeGoing(right, 1f, out along, out across);
        return along >= Mathf.Max(transform.localScale.x, 0.4f) * 0.8f;
    }

    // #253: each free blade going in point first: into someone (the first, or a second on the other blade),
    // or else a body.
    private bool SkewerStabs()
    {
        bool any = false;
        if (!Skewers) return false;
        for (int k = 0; k < 2; k++)
        {
            bool right = k == 1;
            if (!BladeFree(right) || !MayStab(right)) continue;
            if (held == null && heldDummy == null)
            {
                if (Impale(right))
                {
                    any = true;
                    continue;
                }
            }
            else
            {
                if (onBlade[right ? 0 : 1] && heldRight != right && SecondIn(right))
                {
                    any = true;
                    continue;
                }
                if (!HasSecond)
                {
                    AsSecond(() => Impale(right));
                    if (HasSecond)
                    {
                        any = true;
                        continue;
                    }
                }
            }
            any |= ImpaleBody(right);
        }
        return any;
    }

    // #254: the blade's points (tip first) in someone's (or a dummy's) wounds, not through a wall.
    private bool BladeInto(bool right, out NetworkApe who, out GillaDummy dummy, out GoreSection section, out Vector3 point, out Vector3 at, NetworkApe only, GillaDummy onlyDummy)
    {
        who = null;
        dummy = null;
        section = GoreSection.Head;
        at = Vector3.zero;
        point = Vector3.zero;
        if (!blades.Has(right)) return false;
        blades.Points(right, bladePts, 0.2f, 8);
        float scale = transform.localScale.x;
        Vector3 go = tipGoing[right ? 1 : 0];
        Vector3 root = blades.Root(right);
        if (head != null && Walled(head.position, root)) return false;
        float reach = Mathf.Max(scale, 0.4f) * 0.03f;
        if (onlyDummy == null)
        {
            foreach (NetworkApe a in NetworkApe.All)
            {
                if (a == null || a.head == null || a.tearing == null) continue;
                if ((a.head.position - bladePts[0]).sqrMagnitude > 6.25f) continue;
                if (only != null)
                {
                    if (a != only) continue;
                }
                else
                {
                    if (!CanTouch(a, false)) continue;
                    if (a.Busy && !a.LetGoHere && !a.DownHere) continue;
                    if (a == held || a == second) continue;
                    if (IsStacked(a)) continue;
                }
                GillaWounds w = GillaWounds.On(a.tearing);
                if (w == null) continue;
                for (int k = bladePts.Count - 1; k >= 0; k--)
                {
                    if (w.Hit(bladePts[k], reach, go, out section, out point) && !WalledBut(root, bladePts[k], a.transform))
                    {
                        who = a;
                        at = bladePts[k];
                        return true;
                    }
                }
            }
        }
        if (only != null) return false;
        foreach (GillaDummy d in GillaDummy.All)
        {
            if (d == null || !d.Alive || d.tearing == null || !d.tearing.gameObject.activeInHierarchy) continue;
            if ((d.Middle - bladePts[0]).sqrMagnitude > 6.25f) continue;
            if (onlyDummy != null)
            {
                if (d != onlyDummy) continue;
            }
            else
            {
                if (!d.Standing) continue;
                if (IsStacked(d)) continue;
            }
            GillaWounds w = GillaWounds.On(d.tearing);
            if (w == null) continue;
            for (int k = bladePts.Count - 1; k >= 0; k--)
            {
                if (w.Hit(bladePts[k], reach, go, out section, out point) && !WalledBut(root, bladePts[k], d.transform))
                {
                    dummy = d;
                    at = bladePts[k];
                    return true;
                }
            }
        }
        return false;
    }

    // #255: something solid between from and to that isn't part of body.
    private static bool WalledBut(Vector3 from, Vector3 to, Transform body)
    {
        Vector3 d = to - from;
        float far = d.magnitude;
        if (far < 0.0001f) return false;
        int n = Physics.RaycastNonAlloc(from, d / far, wallHits, far, -5893, QueryTriggerInteraction.Ignore);
        for (int k = 0; k < n; k++)
        {
            if (body == null) return true;
            if (!wallHits[k].transform.IsChildOf(body)) return true;
        }
        return false;
    }

    // #256: a line for the debug readout about one blade.
    public string BladeReport(bool right)
    {
        if (!Skewers || !blades.Has(right)) return "no blades";
        NetworkApe who;
        GillaDummy dummy;
        GoreSection section;
        Vector3 point, at;
        bool into = BladeInto(right, out who, out dummy, out section, out point, out at, null, null);
        float along, across;
        BladeGoing(right, 1f, out along, out across);
        object[] parts = new object[6];
        parts[0] = blades.Out(right);
        parts[1] = blades.Drawn(right);
        parts[2] = blades.OutFor(right);
        parts[3] = BladeFree(right);
        parts[4] = Mathf.Sqrt(along * along + across * across);
        parts[5] = along;
        string first = string.Format("out {0} (drawn {1:0.00}, for {2:0.0} s), free {3}, tip {4:0.00} m/s, {5:0.00} of it the way it points (stabs from ", parts);
        float stabsFrom = Mathf.Max(transform.localScale.x, 0.4f) * 0.8f;
        string whom;
        if (!into) whom = "no one";
        else whom = (who != null ? who.name : (dummy != null ? dummy.name : "?")) + " at " + at.ToString("F2");
        string second = string.Format("{0:0.00}), in {1}, ", stabsFrom, whom);
        bool walled = head != null && Walled(head.position, blades.Root(right));
        return first + second + string.Format("your eyes to the hand walled {0}", walled);
    }

    // #257: the line the blade makes through a body from where it went in; if it doesn't come out the far
    // side, a short way in from the wound.
    private GillaWounds.Through StabLine(bool right, GillaWounds w, GoreSection section, Vector3 point, Vector3 at, bool moves, out bool comesOut)
    {
        Vector3 way = blades.Way(right);
        Vector3 from = blades.At(right, 0.05f);
        if (moves) from += w.TowardMiddle(section, from, way);
        GillaWounds.Through t;
        comesOut = w.SkewerLine(from, way, blades.FullLength(right) + 0.9f, out t);
        if (!comesOut)
        {
            t = new GillaWounds.Through
            {
                inSection = section,
                outSection = section,
                inPoint = point,
                outPoint = point,
                inAt = at,
                outAt = at + way * 0.25f,
                thick = 0.25f
            };
        }
        return t;
    }

    // #258: a blade going in point first takes someone (or a dummy): onto the blade as the first one held,
    // or (stack) behind the first.
    private bool Impale(bool right, bool stack = false)
    {
        NetworkApe who;
        GillaDummy dummy;
        GoreSection section;
        Vector3 point, at;
        if (!BladeInto(right, out who, out dummy, out section, out point, out at, null, null)) return false;
        float f = blades.AlongNearest(right, at);
        if (!Stabbing(right, f)) return false;
        GillaWounds w = GillaWounds.On(who != null ? who.tearing : dummy.tearing);
        if (w == null) return false;
        if (who != null && NetworkApe.Local == null) return false;
        bool comesOut;
        GillaWounds.Through t = StabLine(right, w, section, point, at, true, out comesOut);
        Quaternion bodyTurn = who != null ? who.tearing.transform.rotation : dummy.BodyTurn;
        Vector3 eyes;
        if (who != null) eyes = who.head.position;
        else if (dummy.head != null) eyes = dummy.head.position;
        else eyes = dummy.Middle + Vector3.up * 0.36f;
        GillaLimp limp = who != null ? who.Limp : null;
        if (limp != null && limp.IsDown && who.AvatarDriver != null)
        {
            // limp: the body as its spine lies, and its eyes from that
            bodyTurn = who.AvatarDriver.BodyBySpine;
            eyes = who.AvatarDriver.EyesBySpine(bodyTurn);
        }
        float along = Mathf.Clamp(blades.AlongNearest(right, t.inAt), 0.2f, 1f);
        UnityEngine.Object key = who != null ? (UnityEngine.Object)who : dummy;
        blades.SetAlong(right, key, along, t.thick);
        Transform pt = blades.Point(right, key);
        Quaternion bladeTurn = pt.rotation;
        StabInto(who, dummy, w, t, comesOut, right);
        Vector3 eyesFromPoint = eyes - t.inAt;
        if (who != null)
        {
            who.RPC_Skewer(NetworkApe.Local.ownerRef, right, eyesFromPoint, NetworkApe.BladeByte(along), ThickByte(t.thick), bladeTurn, bodyTurn, who.CatchSeen());
            if (who.drawn != null) who.drawn.Take(pt, eyesFromPoint, bladeTurn, bodyTurn);
        }
        else
        {
            dummy.Skewer(You, right, eyesFromPoint, along, t.thick, bladeTurn, bodyTurn);
        }
        int i = right ? 1 : 0;
        if (stack)
        {
            Skewered s = new Skewered();
            s.who = who;
            s.d = dummy;
            s.along = along;
            s.stabbedAt = Time.time;
            s.ride.Begin(along, t.thick);
            stacked[i].Add(s);
        }
        else
        {
            bladeAlong[i] = along;
            rides[i].Begin(along, t.thick);
            stabbedAt[i] = Time.time;
            saidAlong[i] = -1f;
            offFor[i] = 0f;
            tookOf[i] = bladeTurn;
            eyesOf[i] = eyesFromPoint;
            if (who != null) held = who;
            else heldDummy = dummy;
            onBlade[i] = true;
            heldRight = right;
            heldSince = Time.time;
            swung = Vector3.zero;
        }
        Stabs++;
        Buzz(right ? XRNode.RightHand : XRNode.LeftHand, 1f, 0.2f);
        return true;
    }

    // #259: tell everyone where the blade went in (and out), as the wounds' own ways.
    private void StabInto(NetworkApe who, GillaDummy d, GillaWounds w, GillaWounds.Through t, bool comesOut, bool right)
    {
        Vector3 bladeWay = blades.Way(right);
        Vector3 way = w.WayOnBody(t.inSection, t.inPoint, bladeWay);
        Vector3 wide = w.WayOnBody(t.inSection, t.inPoint, blades.Wide(right));
        Vector3 outWay = w.WayOnBody(t.outSection, t.outPoint, -bladeWay);
        if (who != null)
        {
            who.RPC_SkewerStab((byte)t.inSection, t.inPoint, way, wide, comesOut ? (byte)t.outSection : (byte)255, t.outPoint, outWay, ThickByte(t.thick));
        }
        else if (d != null)
        {
            d.SkewerStab(t.inSection, t.inPoint, way, wide, comesOut, t.outSection, t.outPoint, outWay, t.thick);
        }
    }

    // #260: a free blade going point first into a body: a whole one (through its wounds), else a part
    // lying off one near the tip.
    private bool ImpaleBody(bool right)
    {
        if (!blades.Has(right) || GillaCorpse.All.Count == 0) return false;
        blades.Points(right, bladePts, 0.2f, 8);
        float scale = transform.localScale.x;
        Vector3 root = blades.Root(right);
        Vector3 go = tipGoing[right ? 1 : 0];
        if (head != null && Walled(head.position, root)) return false;
        float s = Mathf.Max(scale, 0.4f);
        float reach = s * 0.03f;
        float near = s * (s * 2.25f);
        GoreSection section;
        Vector3 point;
        foreach (GillaCorpse c in GillaCorpse.All)
        {
            if (c == null || !c.Has(0) || c.IsHalf || c.Ripped || c.InAHand) continue;
            if ((c.MiddleNow - bladePts[bladePts.Count - 1]).sqrMagnitude > near) continue;
            GillaWounds w = c.Punchable;
            if (w == null) continue;
            for (int k = bladePts.Count - 1; k >= 0; k--)
            {
                if (!w.Hit(bladePts[k], reach, go, out section, out point) || WalledBut(root, bladePts[k], c.transform)) continue;
                if (!Stabbing(right, blades.AlongNearest(right, bladePts[k]))) return false;
                bool comesOut;
                GillaWounds.Through t = StabLine(right, w, section, point, bladePts[k], true, out comesOut);
                float along = Mathf.Clamp(blades.AlongNearest(right, t.inAt), 0.2f, 1f);
                Vector3 bladeWay = blades.Way(right);
                Vector3 way = w.WayOnBody(t.inSection, t.inPoint, bladeWay);
                Vector3 wide = w.WayOnBody(t.inSection, t.inPoint, blades.Wide(right));
                Vector3 outWay = w.WayOnBody(t.outSection, t.outPoint, -bladeWay);
                NetworkApe me = NetworkApe.Local;
                if (me != null && me.Object != null && me.Object.IsValid)
                    me.RPC_StabCorpse(c.Id, (byte)t.inSection, t.inPoint, way, wide, comesOut ? (byte)t.outSection : (byte)255, t.outPoint, outWay, ThickByte(t.thick));
                else
                    GillaCorpse.SkewerStab(PlayerRef.None.PlayerId, c.Id, t.inSection, t.inPoint, way, wide, comesOut, t.outSection, t.outPoint, outWay, t.thick);
                blades.SetAlong(right, along);
                Quaternion back = Quaternion.Inverse(blades.Point(right).rotation);
                Vector3 pos = back * (c.transform.position - t.inAt);
                Quaternion rot = back * c.transform.rotation;
                BodyOnBlade(c, 0, right, pos, rot, along, t.thick, true);
                Stabs++;
                return true;
            }
        }
        // a part lying off a body, at the last few points (the tip)
        for (int k = bladePts.Count - 1; k >= bladePts.Count - 3; k--)
        {
            GillaCorpse c;
            int part;
            if (!GillaCorpse.Nearest(bladePts[k], reach, out c, out part)) continue;
            if (c.Punchable != null && !c.IsOff(part)) continue;
            if (c.InHand(part)) continue;
            if (c.Recycling(c.IsOff(part) ? part : 0)) continue;
            if (WalledBut(root, bladePts[k], c.Thing(part))) continue;
            if (!Stabbing(right, blades.AlongNearest(right, bladePts[k]))) continue;
            float along = Mathf.Clamp(blades.AlongNearest(right, bladePts[k]), 0.2f, 1f);
            blades.SetAlong(right, along);
            (Vector3 pos, Quaternion rot) = c.ThroughMiddle(part, blades.Point(right));
            BodyOnBlade(c, part, right, pos, rot, along, 0.14f, true);
            blades.StabSound(bladePts[k]);
            Stabs++;
            return true;
        }
        return false;
    }

    // #261: a body (or a part off one) onto a blade, held there in this hand, and told to everyone.
    private void BodyOnBlade(GillaCorpse c, int part, bool right, Vector3 pos, Quaternion rot, float along, float thick, bool drive)
    {
        part = c.IsOff(part) ? part : 0;
        blades.SetAlong(right, along);
        TornArm arm = c.ArmOf(part);
        int link = 0;
        if (arm != null)
        {
            // an arm: the link of it nearest the blade's point, hung by its middle
            float away;
            link = arm.Nearest(blades.Point(right).position, out away);
            Quaternion back = Quaternion.Inverse(blades.Point(right).rotation);
            rot = back * arm.Link(link).rotation;
            pos = -(rot * arm.MiddleOf(link));
        }
        int partByte = (link << 4) | part;
        NetworkApe me = NetworkApe.Local;
        NetworkObject o = me != null ? me.Object : null;
        if (me != null && o != null && o.Runner && o.Runner.Exists(o))
            me.RPC_BladeCorpse(c.Id, (byte)partByte, right, pos, rot, NetworkApe.BladeByte(along), ThickByte(thick), drive);
        else
            GillaCorpse.HoldOnBlade(PlayerRef.None, right, c.Id, partByte, pos, rot, along, thick, drive);
        int i = right ? 1 : 0;
        int j = 1 - i;
        if (bodyOf[j] == c.Id && bodyPart[j] == part) bodyOf[j] = -1;
        bodyOf[i] = c.Id;
        bodyPart[i] = part;
        onBlade[i] = true;
        bladeAlong[i] = along;
        Buzz(right ? XRNode.RightHand : XRNode.LeftHand, 1f, 0.2f);
    }

    // #262: a body held in a hand with its blade in it stays on the blade, where it is on it now.
    private bool StaysOnBlade(GillaCorpse c, bool right)
    {
        int i = right ? 1 : 0;
        if (!Skewers || !onBlade[i] || !blades.Has(right)) return false;
        blades.SetAlong(right, bladeAlong[i]);
        Transform pt = blades.Point(right);
        Quaternion back = Quaternion.Inverse(pt.rotation);
        Vector3 pos = back * (c.transform.position - pt.position);
        Quaternion rot = back * c.transform.rotation;
        float thick = rides[i].thick > 0f ? rides[i].thick : 0.25f;
        BodyOnBlade(c, 0, right, pos, rot, bladeAlong[i], thick, false);
        return true;
    }

    // #263: the hand not holding someone stabs with its blade: into the one held (in their wounds), onto the
    // other blade's second, or someone else / a body.
    private bool SkewerFreeBlade(out bool rip)
    {
        rip = false;
        bool freeRight = !heldRight;
        int j = freeRight ? 1 : 0;
        int h = heldRight ? 1 : 0;
        if (!Skewers) return false;
        if (ripping || twoIn) return false;
        if (bodyOf[j] >= 0) return false;
        GoreSection section;
        Vector3 point, at;
        if (inHeld[j] && !BladeInHeld(freeRight, out section, out point, out at)) inHeld[j] = false;
        if (!BladeFree(freeRight) || !MayStab(freeRight)) return false;
        if (heldDummy != null || Taken(held))
        {
            if (!inHeld[j] && onBlade[h] && SecondIn(freeRight))
            {
                rip = ripping;
                return true;
            }
            if (!inHeld[j] && !onBlade[h] && BladeInHeld(freeRight, out section, out point, out at) && Stabbing(freeRight, blades.AlongNearest(freeRight, at)))
            {
                GillaWounds w = GillaWounds.On(held != null ? held.tearing : heldDummy.tearing);
                if (w != null)
                {
                    bool comesOut;
                    GillaWounds.Through t = StabLine(freeRight, w, section, point, at, false, out comesOut);
                    StabInto(held, heldDummy, w, t, comesOut, freeRight);
                }
                inHeld[j] = true;
                Stabs++;
                Buzz(freeRight ? XRNode.RightHand : XRNode.LeftHand, 1f, 0.2f);
                return false;
            }
            if (inHeld[j]) return false;
        }
        if (HasSecond) return false;
        AsSecond(() => Impale(freeRight));
        if (HasSecond) return true;
        return ImpaleBody(freeRight);
    }

    // #264: the blade in the one you hold (only them).
    private bool BladeInHeld(bool right, out GoreSection section, out Vector3 point, out Vector3 at)
    {
        section = (GoreSection)0;
        at = Vector3.zero;
        point = Vector3.zero;
        NetworkApe who;
        GillaDummy dummy;
        if (held != null) return BladeInto(right, out who, out dummy, out section, out point, out at, held, null);
        if (heldDummy != null) return BladeInto(right, out who, out dummy, out section, out point, out at, null, heldDummy);
        return false;
    }

    // #265: someone on both blades was torn in two: each half stays on its blade, at the far end.
    private void HalvesOnBlades()
    {
        if (!Skewers) return;
        if (twoIn)
        {
            onBlade[0] = true;
            onBlade[1] = true;
        }
        twoIn = false;
        for (int i = 0; i < 2; i++)
        {
            bool right = i == 1;
            GillaCorpse c = onBlade[i] && bodyOf[i] >= 0 && blades.Has(right) ? GillaCorpse.Find(bodyOf[i]) : null;
            if (c == null) continue;
            float along = SkewerBlades.Farthest(0.26f, blades.FullLength(right));
            blades.SetAlong(right, along);
            (Vector3 pos, Quaternion rot) = c.ThroughMiddle(0, blades.Point(right));
            BodyOnBlade(c, 0, right, pos, rot, along, 0.16f, false);
        }
    }

    // #266: each frame: everyone on the blades slides along them (or off).
    private void SkewerPoints(float dt)
    {
        if (!Skewers)
        {
            DropStacked(0, Vector3.zero);
            DropStacked(1, Vector3.zero);
            return;
        }
        PointFor(held, heldDummy, heldRight, dt);
        if (twoIn) PointFor(held, heldDummy, !heldRight, dt, true);
        PointFor(second, secondDummy, secondRight, dt);
        StackedPoints(dt);
        StackStabs();
    }

    // #267
    private void PointFor(NetworkApe who, GillaDummy d, bool right, float dt, bool secondBlade = false)
    {
        int i = right ? 1 : 0;
        if (!onBlade[i]) return;
        if (who == null && d == null) return;
        if (!blades.Has(right)) return;
        UnityEngine.Object key = who != null ? (UnityEngine.Object)who : d;
        if (!RideOn(who, key, right, ref rides[i], ref bladeAlong[i], ref saidAlong[i], ref offFor[i], stabbedAt[i], dt, secondBlade))
            SlidOff(who, d, right);
    }

    // #268: one on a blade slides along it (as its owner says, for someone else's ape once they've had time to
    // hear); false once it's off.
    private bool RideOn(NetworkApe who, UnityEngine.Object key, bool right, ref SkewerBlades.Ride ride, ref float along, ref float saidWas, ref float offFor, float since, float dt, bool secondBlade = false)
    {
        bool wasDriven = ride.driven;
        float lo, hi;
        blades.Room(right, key, along, ride.thick, ride.Pushing, out lo, out hi);
        Vector3 root = blades.Root(right);
        Vector3 tip = blades.Tip(right);
        float f = ride.Step(root, tip, blades.FullLength(right), dt, lo, hi, twoIn);
        if (!wasDriven && ride.driven) Buzz(right ? XRNode.RightHand : XRNode.LeftHand, 0.5f, 0.05f);
        float told = -1f;
        bool ours = true;
        NetworkObject o = who != null ? who.Object : null;
        if (who != null && o != null && o.Runner && o.Runner.Exists(o) && NetworkApe.Local != null)
        {
            ours = false;
            if (Time.time - since > 0.7f)
            {
                PlayerRef me = NetworkApe.Local.ownerRef;
                told = secondBlade ? who.SkewerAlong2On(me, right) : who.SkewerAlongOn(me, right);
            }
        }
        offFor = ride.Off ? offFor + dt : 0f;
        bool off;
        if (ours) off = ride.Off;
        else off = (told < 0f && saidWas >= 0.95f) || offFor > 1f;
        if (told >= 0f) saidWas = told;
        if (off) return false;
        if (told >= 0f)
        {
            float a = along;
            f = a + (told - a) * Mathf.Clamp01(1f - Mathf.Exp(-8f * dt));
        }
        along = f;
        blades.SetAlong(right, key, f, ride.thick);
        return true;
    }

    // #269: someone slid off a blade's end: dropped (or, held on both blades, out of this one only).
    private void SlidOff(NetworkApe who, GillaDummy d, bool right)
    {
        int i = right ? 1 : 0;
        Vector3 way = blades.Way(right);
        Vector3 velocity = way * Mathf.Max(rides[i].going, 0.5f) + tipGoing[i] * 0.6f;
        blades.OffSound(blades.Tip(right), way);
        Buzz(right ? XRNode.RightHand : XRNode.LeftHand, 0.6f, 0.1f);
        if ((who != null && who == held) || (d != null && d == heldDummy))
        {
            if (!twoIn)
            {
                Drop(velocity);
                return;
            }
            if (heldRight == right) FirstOut();
            else SecondOut();
            return;
        }
        AsSecond(() => Drop(velocity));
    }

    // #270: the other blade into the one on this blade too: held on both.
    private bool SecondIn(bool right)
    {
        if (twoIn) return false;
        int i = right ? 1 : 0;
        int o = 1 - i;
        bool otherRight = o == 1;
        if (!onBlade[o] || heldRight == right) return false;
        if (held == null && heldDummy == null) return false;
        if (!blades.Has(right) || !blades.Has(otherRight)) return false;
        if (stacked[0].Count > 0 || stacked[1].Count > 0) return false;
        GoreSection section;
        Vector3 point, at;
        if (!BladeInHeld(right, out section, out point, out at)) return false;
        if (!Stabbing(right, blades.AlongNearest(right, at))) return false;
        GillaWounds w = GillaWounds.On(held != null ? held.tearing : heldDummy.tearing);
        if (w == null) return false;
        if (held != null && NetworkApe.Local == null) return false;
        bool comesOut;
        GillaWounds.Through t = StabLine(right, w, section, point, at, false, out comesOut);
        StabInto(held, heldDummy, w, t, comesOut, right);
        float along = Mathf.Clamp(blades.AlongNearest(right, t.inAt), 0.2f, 1f);
        UnityEngine.Object key = held != null ? (UnityEngine.Object)held : heldDummy;
        blades.SetAlong(right, key, along, t.thick);
        bladeAlong[i] = along;
        rides[i].Begin(along, t.thick);
        stabbedAt[i] = Time.time;
        saidAlong[i] = -1f;
        offFor[i] = 0f;
        Transform first = blades.Point(otherRight, key);
        Transform pt = blades.Point(right, key);
        // how the body has turned since the first blade went in, and where its eyes are now
        Quaternion bodyTurn = first.rotation * Quaternion.Inverse(tookOf[o]);
        Quaternion back = Quaternion.Inverse(bodyTurn);
        Vector3 eyes = first.position + bodyTurn * eyesOf[o];
        tookOf[i] = back * pt.rotation;
        eyesOf[i] = back * (eyes - pt.position);
        if (held != null)
        {
            held.RPC_Skewer2(NetworkApe.Local.ownerRef, right, eyesOf[i], NetworkApe.BladeByte(along), ThickByte(t.thick), tookOf[i]);
            if (held.drawn != null) held.drawn.TakeSecond(pt, eyesOf[i], tookOf[i]);
        }
        else
        {
            heldDummy.Skewer2(You, right, eyesOf[i], along, t.thick, tookOf[i]);
        }
        onBlade[i] = true;
        inHeld[i] = true;
        twoIn = true;
        twoInAt = Time.time;
        Stabs++;
        if (right) gripR = true;
        else gripL = true;
        Buzz(right ? XRNode.RightHand : XRNode.LeftHand, 1f, 0.2f);
        int punched = held != null ? held.Punches : heldDummy.Hits;
        if (punched < punchesBeforeRip) return true;
        // punched enough: pulling the blades apart tears them in two
        ripping = true;
        ripWhole = true;
        snapped = false;
        ripStart = (leftFollower.position - rightFollower.position).magnitude;
        ripStartReal = ReallyApart;
        return true;
    }

    // #271: held on both blades: let go of one and they come out of it; keep both and they're pulled apart.
    private bool TwoBlades()
    {
        if (!twoIn) return false;
        if (held == null && heldDummy == null)
        {
            twoIn = false;
            return false;
        }
        bool gripFirst = heldRight ? gripR : gripL;
        bool gripOther = heldRight ? gripL : gripR;
        if (!gripFirst && !gripOther)
        {
            twoIn = false;
            return false;
        }
        if (!gripFirst)
        {
            FirstOut();
            return true;
        }
        if (!gripOther)
        {
            SecondOut();
            return true;
        }
        ripStart = Mathf.Min(ripStart, (leftFollower.position - rightFollower.position).magnitude);
        ripStartReal = Mathf.Min(ripStartReal, ReallyApart);
        return false;
    }

    // #272
    private bool BladesTorn()
    {
        if (!(Time.time - twoInAt > 0.25f)) return false;
        return Pulled(ripStart, ripStartReal) >= transform.localScale.x * 0.3f;
    }

    // #273: the first blade comes out: held on the second one only (now the holding hand).
    private void FirstOut()
    {
        bool was = heldRight;
        TellOut(heldRight);
        if (held != null && held.drawn != null) held.drawn.FirstOut();
        twoIn = false;
        ripping = false;
        heldRight = !heldRight;
        inHeld[0] = false;
        inHeld[1] = false;
        int k = was ? 0 : 1;
        saidAlong[k] = -1f;
        stabbedAt[k] = Time.time;
        Buzz(heldRight ? XRNode.RightHand : XRNode.LeftHand, 0.4f, 0.06f);
    }

    // #274: the second blade comes out.
    private void SecondOut()
    {
        TellOut(!heldRight);
        if (held != null && held.drawn != null) held.drawn.SecondOut();
        twoIn = false;
        ripping = false;
        Buzz(heldRight ? XRNode.RightHand : XRNode.LeftHand, 0.4f, 0.06f);
    }

    // #275
    private void TellOut(bool right)
    {
        if (held != null)
        {
            NetworkObject o = held.Object;
            if (o != null && o.Runner && o.Runner.Exists(o)) held.RPC_SkewerOut(right);
        }
        else if (heldDummy != null)
        {
            heldDummy.SkewerOut(You, right);
        }
    }

    // #276: a body slid off a blade's end: let go of it, going as it went.
    public void BodySlidOff(bool right, float going)
    {
        int i = right ? 1 : 0;
        if (!Skewers || !onBlade[i] || bodyOf[i] < 0 || !blades.Has(right)) return;
        Buzz(right ? XRNode.RightHand : XRNode.LeftHand, 0.6f, 0.1f);
        LetGoBody(right, blades.Way(right) * Mathf.Max(going, 0.5f) + tipGoing[i] * 0.6f);
    }

    // #277: on a blade behind the first.
    private bool IsStacked(UnityEngine.Object who)
    {
        if (who == null) return false;
        for (int i = 0; i < 2; i++)
        {
            foreach (Skewered s in stacked[i])
            {
                if (s.Key == who) return true;
            }
        }
        return false;
    }

    // #278: the first one on a blade (held, or the second held).
    private UnityEngine.Object FirstOn(int i)
    {
        if (!onBlade[i]) return null;
        bool right = i == 1;
        if (heldRight == right || twoIn)
        {
            if (held != null) return held;
            if (heldDummy != null) return heldDummy;
        }
        if (secondRight != right) return null;
        if (second != null) return second;
        if (secondDummy != null) return secondDummy;
        return null;
    }

    // #279: who's stacked k-th (3 a blade, left's first).
    public PlayerRef StackedOn(int k)
    {
        if (k < 0 || k > 5) return PlayerRef.None;
        List<Skewered> on = stacked[k / 3];
        int n = k - k / 3 * 3;
        if (n >= on.Count) return PlayerRef.None;
        NetworkApe a = on[n].who;
        if (a != null)
        {
            NetworkObject o = a.Object;
            if (o != null && o.Runner && o.Runner.Exists(o)) return a.ownerRef;
        }
        return PlayerRef.None;
    }

    // #280: a blade with someone (or a body) on it goes on stabbing: more behind them, up to three.
    private void StackStabs()
    {
        if (!Skewers || twoIn || ripping) return;
        for (int i = 0; i < 2; i++)
        {
            bool right = i == 1;
            if (!onBlade[i] || stacked[i].Count > 2 || !blades.Out(right)) continue;
            if (pieceIn[i] != null || deadBody[i] >= 0) continue;
            if (SlabIn(right) || ChoppingWith(i) || JustChopped(i)) continue;
            if (FirstOn(i) == null && bodyOf[i] < 0) continue;
            if (MayStab(right)) Impale(right, true);
        }
    }

    // #281: the stacked slide along their blades too, and come off.
    private void StackedPoints(float dt)
    {
        for (int i = 0; i < 2; i++)
        {
            List<Skewered> on = stacked[i];
            if (on.Count == 0) continue;
            bool right = i == 1;
            if (!blades.Has(right) || !blades.Held(right))
            {
                DropStacked(i, right ? throwR : throwL);
                continue;
            }
            for (int k = on.Count - 1; k >= 0; k--)
            {
                Skewered s = on[k];
                if (s.who != null)
                {
                    NetworkObject o = s.who.Object;
                    if (o == null || !o.Runner || !o.Runner.Exists(o))
                    {
                        on.RemoveAt(k);
                        continue;
                    }
                }
                else if (s.d == null || (Time.time - s.stabbedAt > 0.7f && !s.d.HeldBy(You, right)))
                {
                    on.RemoveAt(k);
                    continue;
                }
                if (s.who != null && NotTaking(s.who, s.stabbedAt))
                {
                    on.RemoveAt(k);
                    LetGoStacked(s, right, Vector3.zero);
                    if (s.who.drawn != null) s.who.drawn.Slip();
                    continue;
                }
                if (s.who != null && CarriedOff(s.who))
                {
                    on.RemoveAt(k);
                    LetGoStacked(s, right, Vector3.zero);
                    continue;
                }
                if (!RideOn(s.who, s.Key, right, ref s.ride, ref s.along, ref s.saidAlong, ref s.offFor, s.stabbedAt, dt, false))
                {
                    on.RemoveAt(k);
                    StackedOff(s, right);
                }
            }
        }
    }

    // #282: in the sandbox, someone stacked is let go once either of you is out of the PvP area.
    private bool CarriedOff(NetworkApe a)
    {
        if (!GillaSandbox.PlayersSafe || head == null || a == null || a.head == null) return false;
        if (!GillaSandbox.InPvp(head.position, 0.3f)) return true;
        return !GillaSandbox.InPvp(a.head.position, 0.3f);
    }

    // #283: one stacked slid off the end.
    private void StackedOff(Skewered s, bool right)
    {
        int i = right ? 1 : 0;
        Vector3 way = blades.Way(right);
        blades.OffSound(blades.Tip(right), way);
        Buzz(right ? XRNode.RightHand : XRNode.LeftHand, 0.6f, 0.1f);
        LetGoStacked(s, right, way * Mathf.Max(s.ride.going, 0.5f) + tipGoing[i] * 0.6f);
    }

    // #284: let one stacked go, thrown no harder than the hardest throw.
    private void LetGoStacked(Skewered s, bool right, Vector3 velocity)
    {
        if (velocity.sqrMagnitude > hardestThrow * hardestThrow) velocity = velocity / velocity.magnitude * hardestThrow;
        if (s.who != null)
        {
            NetworkObject o = s.who.Object;
            if (o == null || !o.Runner || !o.Runner.Exists(o)) return;
            s.who.RPC_Release(s.who.head.position, velocity);
            if (s.who.drawn != null) s.who.drawn.LetGo(s.who.head.position, velocity);
        }
        else if (s.d != null && s.d.head != null && s.d.HeldBy(You, right))
        {
            s.d.Release(s.d.head.position, velocity);
        }
    }

    // #285: everyone stacked on a blade falls off.
    private void DropStacked(int i, Vector3 velocity)
    {
        List<Skewered> on = stacked[i];
        if (on.Count == 0) return;
        for (int k = 0; k < on.Count; k++) LetGoStacked(on[k], i == 1, velocity);
        on.Clear();
    }

    // RECOVERY: GillaDummy.ThickByte is private in the project (the build calls it from here): the same sum.
    private static byte ThickByte(float thick)
    {
        return (byte)Mathf.Clamp(Mathf.RoundToInt(thick * 200f), 1, 255);
    }
}
