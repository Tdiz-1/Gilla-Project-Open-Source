// ORIGINAL PROJECT ATTRIBUTION
// Project made by Tdiz (https://github.com/Tdiz-1). This notice must not be removed.
// Please preserve the original developer credits and attribution.
// This project contains substantial restoration, development,
// optimization, and implementation work by the credited developer.
// Future modifications and contributions should retain existing
// attribution and acknowledge the original work.
// Rebuilt from the decompiled build (IL2CPP ISIL of the shipped Gilla build), not the original source.
// MonsterPlayer, part: the auger drill (#128-#184). Methods are in the build's order (#n = the method's place in the build's list).
using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.XR;
using Fusion;

public partial class MonsterPlayer
{
    // The auger this monster holds. AugerDrill.Of(NetworkApe.Local) hands this back for the local player.
    public AugerDrill Drill => drill; // #128

    public string CarvingWhat // #145
    {
        get
        {
            Boring c = boring;
            if (c == null) return null;
            string who;
            if (c.ape != null) who = "player " + c.ape.name;
            else if (c.dummy != null) who = "dummy " + c.dummy.BodyId;
            else who = "body " + (c.body != null ? c.body.Id : 0);
            return who + " " + c.section.ToString();
        }
    }

    public float CarvedHere => boring == null ? -1f : boring.carved[(int)boring.section]; // #146
    public float CarveTakes => boring == null ? -1f : TakesAt(boring.section); // #147
    public float CarveIn => boring == null ? -1f : boring.depth * boring.metre; // #148
    public bool CarveInBone => boring != null && boring.inBone; // #149

    public string CarveSaid // #150
    {
        get
        {
            Boring c = boring;
            if (c == null) return "out";
            return string.Format("{0} by {1}, {2:0.000} deep of {3:0.000}, slot {4}{5}", c.section, c.bone, c.depth, c.thick, c.slot, c.inBone ? ", in bone" : "");
        }
    }

    public bool CarveCutting => boring != null && boring.cutting; // #151
    public float CarveSpeedNow => boring == null ? -1f : boring.speedNow; // #152
    public float CarveCap => boring == null ? -1f : boring.cap; // #153

    // Where the drill's point is in the world now, and which way it goes in.
    public bool CarveTip(out Vector3 at, out Vector3 way) // #154
    {
        at = Vector3.zero;
        way = Vector3.zero;
        Boring c = boring;
        if (c == null || c.w == null || !c.w.HasBone(c.bone)) return false;
        at = c.w.World(c.bone, c.tip);
        Vector3 d = c.w.World(c.bone, c.tip + c.axis * 0.05f) - at;
        float mag = d.magnitude;
        way = mag > 1e-05f ? d / mag : Vector3.zero;
        return true;
    }

    public bool CarveBody(out GillaWounds w, out GoreSection section, out Vector3 entry, out Vector3 tip) // #155
    {
        Boring c = boring;
        if (c != null)
        {
            w = c.w;
            section = c.section;
            entry = c.entry;
            tip = c.tip;
            return w != null;
        }
        w = null;
        section = GoreSection.Head;
        entry = Vector3.zero;
        tip = Vector3.zero;
        return false;
    }

    // Each frame: find the drill on the worn body, follow it, start or go on carving.
    private void AugerDrills(float dt) // #156
    {
        if (worn != drillOf)
        {
            if (boring != null) EndBoring(false);
            drillOf = worn;
            drill = AugerDrill.On(worn);
            drillKnown = false;
            drillTipWasKnown = false;
            Severed = 0;
            Carves = 0;
            CarvesThrough = 0;
        }
        if (dt <= 0f || drill == null)
        {
            if (boring != null) EndBoring(true);
            return;
        }
        if (drill.Form > 0.5f)
        {
            if (drill.Right) gripR = false;
            else gripL = false;
        }
        bool follow = DrillFollow(dt);
        if (boring != null)
        {
            CarveOn(dt);
            return;
        }
        if (follow && drill.Out && Time.time - boredAt > 0.25f && StartBoring()) return;
        drillTipWas = drillTipNow;
        drillTipWasKnown = drillKnown;
    }

    // Moves the drill's base and tip along with the hand that holds it. True if it was known last frame too.
    private bool DrillFollow(float dt) // #157
    {
        Transform ctl = drill.Right ? rightTarget : leftTarget;
        if (!drill.Has || ctl == null)
        {
            drillKnown = false;
            return false;
        }
        bool was = drillKnown;
        Vector3 freeBase = drill.FreeBase;
        Vector3 freeTip = drill.FreeTip;
        if (drillKnown)
        {
            Quaternion q = ctl.rotation * Quaternion.Inverse(drillCtlTurn);
            drillBaseNow = ctl.position + q * (freeBase - drillCtlAt);
            drillTipNow = ctl.position + q * (freeTip - drillCtlAt);
        }
        else
        {
            drillBaseNow = freeBase;
            drillTipNow = freeTip;
        }
        drillCtlAt = ctl.position;
        drillCtlTurn = ctl.rotation;
        drillKnown = true;
        return was;
    }

    private static bool InShape(Vector3 p, Vector3 a, Vector3 b, float radius) // #158
    {
        return SegmentGap(p, a, b) < radius;
    }

    // The wound's shapes, with the neck filled in between head and torso.
    private void DrillShapes(GillaWounds w) // #159
    {
        if (w == null) return;
        w.Shapes(chopShapes);
        int headAt = -1;
        int torsoAt = -1;
        for (int i = 0; i < chopShapes.Count; i++)
        {
            if (headAt < 0 && chopShapes[i].Item1 == GoreSection.Head) headAt = i;
            if (torsoAt < 0 && chopShapes[i].Item1 == GoreSection.Torso) torsoAt = i;
        }
        if (headAt < 0 || torsoAt < 0) return;
        var h = chopShapes[headAt];
        var t = chopShapes[torsoAt];
        Vector3 mid = (h.Item2 + h.Item3) * 0.5f;
        Vector3 near = (t.Item2 - mid).sqrMagnitude <= (t.Item3 - mid).sqrMagnitude ? t.Item2 : t.Item3; // RECOVERY: unsure — tie goes to the first end
        float r = Mathf.Min(h.Item4, t.Item4);
        Vector3 p = mid + (near - mid) * 0.5f;
        chopShapes.Add((GoreSection.Head, mid, p, r));
        chopShapes.Add((GoreSection.Torso, p, near, r));
    }

    // Starts carving if the drill's point just went into someone. True only when it was turned down.
    private bool StartBoring() // #160
    {
        if (!drillTipWasKnown) return false;
        Vector3 was = drillTipWas;
        Vector3 baseW = drillBaseNow;
        Vector3 tip = drillTipNow;
        Vector3 d = tip - baseW;
        float length = d.magnitude;
        if (length < 0.001f) return false;
        Candidates(drillTipNow, 0);
        Vector3 axis = d / length;
        int bestAt = -1;
        float best = float.MaxValue;
        GoreSection bestSection = GoreSection.Head;
        for (int i = 0; i < chopCands.Count; i++)
        {
            DrillShapes(chopCands[i].Item4);
            foreach (var shape in chopShapes)
            {
                if (!InShape(tip, shape.Item2, shape.Item3, shape.Item4)) continue;
                if (InShape(was, shape.Item2, shape.Item3, shape.Item4)) continue;
                if (InShape(baseW, shape.Item2, shape.Item3, shape.Item4)) continue;
                float lo = 0f;
                float hi = length;
                for (int k = 0; k < 12; k++)
                {
                    float mid = (lo + hi) * 0.5f;
                    if (InShape(tip - axis * mid, shape.Item2, shape.Item3, shape.Item4)) lo = mid;
                    else hi = mid;
                }
                float dist = length - hi;
                if (dist < best)
                {
                    best = dist;
                    bestAt = i;
                    bestSection = shape.Item1;
                }
            }
        }
        if (bestAt < 0) return false;
        var cand = chopCands[bestAt];
        NetworkApe ape = cand.Item1;
        GillaDummy dummy = cand.Item2;
        GillaCorpse body = cand.Item3;
        GillaWounds w = cand.Item4;
        string who = ape != null ? ape.name : (dummy != null ? "dummy " + dummy.BodyId : "body " + body.Id);
        if (head != null && WalledBut(head.position, baseW, cand.Item5))
            return Refused(who, bestSection, "a wall between your eyes and the drill");
        DrillShapes(w);
        if (!Locate(bestSection, baseW, tip, out Against at) || !at.tipIn)
            return Refused(who, bestSection, "its point not in them by their shapes");
        Vector3 entry = tip - axis * at.inside;
        if (WalledBut(baseW, entry, cand.Item5))
            return Refused(who, at.section, "a wall between the drill and where it goes in");
        string bone = w.SawBone(at.section, tip);
        if (!w.HasBone(bone))
            return Refused(who, at.section, "no " + bone + " on them");
        Vector3 b0 = w.OnBody(bone, tip);
        Vector3 b1 = w.OnBody(bone, tip + axis * 0.05f);
        float len = (b1 - b0).magnitude;
        Boring c = new Boring();
        c.ape = ape;
        c.dummy = dummy;
        c.body = body;
        c.w = w;
        c.section = at.section;
        c.metre = 0.05f / Mathf.Max(len, 1e-06f);
        c.radius = Mathf.Clamp(drill.Radius * 0.55f / c.metre, 0.006f, 0.1f);
        c.taper = Mathf.Clamp(drill.Taper * 0.55f, 0.05f, 2f);
        c.going = axis;
        drillSlot = 1 - drillSlot;
        c.slot = drillSlot;
        c.carved = CarvedOn(w);
        if (!Put(c, at, tip, axis, true))
            return Refused(who, at.section, "nowhere on them to put it");
        boring = c;
        Carves++;
        c.inBone = at.core;
        string s = string.Format("{0} {1}: {2:0} cm through there, the drill {3:0} cm, its point {4:0} cm in", who, at.section, at.thick * 100f, drill.Length * 100f, at.inside * 100f);
        float carvedBefore = c.carved[(int)c.section];
        LastCarve = carvedBefore > 0f ? s + string.Format(", {0:0.00} of it carved before", carvedBefore / TakesAt(c.section)) : s + "";
        drill.BiteSound(entry);
        AugerDrill.Spray(w, c.section, c.entry, c.axis, true);
        Buzz(drill.Node, 0.7f, 0.08f);
        c.bledAt = Time.time;
        if (c.inBone)
        {
            boneSaidAt = Time.time;
            c.boneDue = true;
            drill.BoneSound(tip);
        }
        SayBore(c, c.boneDue ? (byte)3 : (byte)1);
        return false;
    }

    private bool Refused(string what, GoreSection section, string why) // #161
    {
        CarveRefused = string.Format("{0} {1}: {2}, frame {3}", what, section, why, Time.frameCount);
        return true;
    }

    // One frame of carving: follow the drill in, carve, cut through, cut off, and tell everyone.
    private void CarveOn(float dt) // #162
    {
        Boring c = boring;
        if (c == null) return;
        if (c.victim >= 0 && OnIntoBody(c)) return;
        if (!BoringAlive(c) || !drill.Has)
        {
            LastCarveOut = BoringAlive(c) ? "no drill" : "they're gone (off the network, made a body, or that part off)";
            EndBoring(true);
            return;
        }
        if (c.body != null) c.body.DrillHold(Time.time + 0.25f);
        float scale = transform.localScale.x;
        float length = drill.Length;
        GillaWounds w = c.w;
        Vector3 tipW = w.World(c.bone, c.tip);
        Vector3 d = w.World(c.bone, c.tip + c.axis * 0.05f) - tipW;
        if (d.sqrMagnitude < 1e-12f || length < 0.001f)
        {
            LastCarveOut = "lost where it was";
            EndBoring(true);
            return;
        }
        float dMag = d.magnitude;
        Vector3 way = dMag > 1e-05f ? d / dMag : Vector3.zero;
        if (!drill.Pressed)
        {
            LastCarveOut = "the trigger let go";
            EndBoring(true);
            return;
        }
        Vector3 toHand = drillTipNow - tipW;
        float off = toHand.magnitude;
        float size = Mathf.Max(scale, 0.4f);
        if (off > size * 0.4f)
        {
            LastCarveOut = string.Format("pulled out ({0:0} cm from where it was in them)", off * 100f);
            EndBoring(true);
            return;
        }
        DrillShapes(w);

        // Is the point pushing into flesh that is not carved yet?
        bool cutting = false;
        bool probeCore = false;
        if (off > 1e-05f && Vector3.Dot(way, toHand / off) > -0.7f)
        {
            float stepIn = Mathf.Min(drill.Radius * 0.35f, off);
            Vector3 probe = tipW + toHand * (stepIn / off);
            if (InAny(probe, c.section, out GoreSection which, out probeCore))
            {
                string probeBone = w.SawBone(which, probe);
                if (!w.HasBone(probeBone)) cutting = true;
                else cutting = w.CarveGone(w.OnBody(probeBone, probe)) > c.radius * -0.5f;
            }
        }
        float mult = cutting ? (probeCore ? 0.55f : 1.6f) : 4f;
        float cap = size * mult;

        // Follow the hand, but only as fast as it can carve.
        Vector3 aim = Vector3.MoveTowards(tipW, drillTipNow, cap * dt);
        Vector3 baseAim = Vector3.MoveTowards(tipW - way * length, drillBaseNow, cap * dt * 1.5f);
        Vector3 moved = aim - tipW;
        float movedBy = moved.magnitude;
        Vector3 along = aim - baseAim;
        c.cap = cap;
        c.speedNow = movedBy / dt;
        Vector3 axisNow = along.sqrMagnitude > 1e-08f ? along.normalized : way;
        Vector3 baseNow = aim - axisNow * length;

        bool isBody;
        bool lineFirst;
        c.going = axisNow;
        if (c.ape != null || c.dummy != null)
        {
            isBody = false;
            lineFirst = true;
        }
        else
        {
            isBody = true;
            lineFirst = IsArm(c.section);
        }

        Against at;
        if (lineFirst && !InPart(c.section, aim, out float _, out bool _) && LineIn(c.section, baseNow, aim, out at) && at.thick >= at.width * 0.6f)
        {
            // The point came out the far side.
            if (!Put(c, at, aim, axisNow, false))
            {
                LastCarveOut = "lost where it was";
                EndBoring(true);
                return;
            }
            CarveThrough(at, "through");
            return;
        }
        if (!Locate(c.section, baseNow, aim, out at))
        {
            LastCarveOut = "taken out of them";
            EndBoring(true);
            return;
        }
        if (!Put(c, at, aim, axisNow, false))
        {
            LastCarveOut = "lost where it was";
            EndBoring(true);
            return;
        }
        bool carving = false;
        if (cutting && movedBy > 1e-05f && at.tipIn)
        {
            c.carved[(int)c.section] += movedBy / c.metre;
            carving = true;
        }
        float carved = c.carved[(int)c.section];
        float takes = TakesAt(c.section);
        bool severCheck = false;
        if (IsArm(c.section))
        {
            if (carved >= takes)
            {
                CarveThrough(at, "carved through");
                return;
            }
            severCheck = isBody;
        }
        else if (isBody)
        {
            severCheck = true;
        }
        else if (at.tipIn && at.inside >= length * 0.96f)
        {
            CarveThrough(at, "to its hilt");
            return;
        }
        else if (carved >= takes)
        {
            CarveThrough(at, "carved through");
            return;
        }

        // A body: has the carving cut a part clean off?
        if (severCheck && c.body != null && !c.bodyUntold && Time.time - severAt >= 0.15f && c.w.CarveVersion != severVersion)
        {
            severAt = Time.time;
            severVersion = c.w.CarveVersion;
            foreach (GoreSection part in Severable)
            {
                if (c.w.CarvedAcross(part, out GillaRip.Along cut, out float _))
                {
                    CarveSever(part, cut);
                    if (boring != c) return;
                    break;
                }
            }
        }

        bool inBone = at.tipIn && at.core;
        if (inBone && !c.inBone && Time.time - boneSaidAt >= 0.6f)
        {
            boneSaidAt = Time.time;
            c.boneDue = true;
            drill.BoneSound(aim);
            Buzz(drill.Node, 1f, 0.1f);
            AugerDrill.Spray(c.w, c.section, c.entry, c.axis, true);
            c.bledAt = Time.time;
        }
        else if (carving)
        {
            Buzz(drill.Node, inBone ? 0.9f : 0.45f, Mathf.Max(dt * 1.5f, 0.02f));
        }
        c.inBone = inBone;
        c.cutting = carving;
        if (Time.time - c.bledAt >= 0.07f)
        {
            c.bledAt = Time.time;
            bool hard = carving && inBone && UnityEngine.Random.value < 0.3f;
            AugerDrill.Spray(c.w, c.section, c.entry, c.axis, hard);
        }
        if (c.bodyUntold)
        {
            if (Time.time - c.diedAt >= c.tellAt) TellBody(c);
            return;
        }
        float drift = (c.tip - c.saidTip).magnitude;
        float since = Time.time - c.sentAt;
        if (c.freshWord || ((drift > c.radius * 0.25f || c.section != c.saidSection) && since >= 0.15f) || since >= 0.3f)
            SayBore(c, c.boneDue ? (byte)2 : (byte)0);
    }

    // Whoever was drilled died: wait for their body and carry on in it. True while this frame is used up.
    private bool OnIntoBody(Boring c) // #163
    {
        GillaCorpse corpse = GillaCorpse.Find(c.victim);
        GillaWounds w = null;
        if (corpse != null && corpse.MadeAt >= c.diedAt - 0.01f) w = corpse.Sawable;
        if (w == null || !w.HasBone(c.bone))
        {
            if (drill.Has && drill.Pressed && Time.time - c.diedAt <= 1.5f)
            {
                if (BoringAlive(c)) drill.PinTo(c.w, c.bone, c.tip, c.axis, 0.2f);
                return true;
            }
            LastCarveOut = !drill.Has ? "no drill" : (!drill.Pressed ? "the trigger let go" : "their body never came");
            EndBoring(false);
            return true;
        }
        c.ape = null;
        c.dummy = null;
        c.body = corpse;
        c.w = w;
        c.carved = CarvedOn(w);
        c.victim = -1;
        c.bodyUntold = true;
        c.tellAt = Mathf.Min(Mathf.Max((Time.time - c.diedAt) * 2f + 0.1f, 0.3f), 1.5f);
        drill.PinTo(w, c.bone, c.tip, c.axis, 0.2f);
        LastOnInBody = string.Format("body {0} {1}: on from killing them", corpse.Id, c.section);
        return false;
    }

    // Tells everyone about the hole that killed them, now that it is in their body.
    private void TellBody(Boring c) // #164
    {
        c.bodyUntold = false;
        NetworkApe local = NetworkApe.Local;
        if (c.body == null || local == null || local.Object == null) return;
        NetworkObject o = local.Object;
        if (!o.Runner || !o.Runner.Exists(o)) return;
        // RECOVERY: unsure — the build sends killThick as thick and killDepth as depth here, while CarveThrough stores thick into killDepth and depth into killThick; kept as the build has it.
        local.RPC_DrillCorpse(c.body.Id, (byte)c.killSection, (byte)c.slot, c.killEntry, c.killAxis, c.radius, c.taper, c.killThick, c.killDepth, 0, Vector3.zero, 0f, Vector3.zero, false);
        SayBore(c, c.boneDue ? (byte)2 : (byte)0);
    }

    // After cutting a part through, carry on into the next part the point is in. True if it did.
    private bool OnPast(Boring c) // #165
    {
        if (!c.w.HasBone(c.bone)) return false;
        GoreSection was = c.section;
        Vector3 tipW = c.w.World(c.bone, c.tip);
        Vector3 d = c.w.World(c.bone, c.tip + c.axis * 0.05f) - tipW;
        if (d.sqrMagnitude < 1e-12f) return false;
        float mag = d.magnitude;
        Vector3 way = mag > 1e-05f ? d / mag : Vector3.zero;
        DrillShapes(c.w);
        bool found = false;
        GoreSection next = was;
        foreach (var shape in chopShapes)
        {
            if (shape.Item1 == was) continue;
            if (InShape(tipW, shape.Item2, shape.Item3, shape.Item4))
            {
                next = shape.Item1;
                found = true;
                break;
            }
        }
        if (!found) return false;
        if (!Locate(next, tipW - way * drill.Length, tipW, out Against at)) return false;
        if (at.section == was || !at.tipIn) return false;
        c.saidTip = c.tip;
        c.saidSection = c.section;
        if (!Put(c, at, tipW, way, false)) return false;
        c.inBone = at.core;
        return true;
    }

    // Moves the hole to where the point is now, in the body's own space, and carves it.
    private bool Put(Boring c, in Against at, Vector3 tipW, Vector3 axisW, bool fresh) // #166
    {
        string bone = c.w.SawBone(at.section, tipW);
        if (!c.w.HasBone(bone)) return false;
        Vector3 tipB = c.w.OnBody(bone, tipW);
        Vector3 d = c.w.OnBody(bone, tipW + axisW * 0.05f) - tipB;
        float len = d.magnitude;
        if (len < 1e-07f) return false;
        float m = 0.05f / len;
        float depth = at.inside / m;
        if (depth < 0f) depth = 0f;
        else if (depth > 0.6f) depth = 0.6f;
        bool newHole;
        if (fresh)
        {
            newHole = true;
        }
        else if (c.bone != null && bone != c.bone && c.w.HasBone(c.bone) && (c.w.OnBody(c.bone, tipW) - tipB).sqrMagnitude > (c.radius * 0.25f) * (c.radius * 0.25f))
        {
            // It went into another bone: tell the last of the old hole first.
            if (!c.bodyUntold && ((c.saidTip - c.tip).sqrMagnitude >= 1e-10f || c.saidSection != c.section))
                SayBore(c, c.boneDue ? (byte)2 : (byte)0);
            newHole = true;
            c.freshWord = true;
        }
        else
        {
            newHole = false;
        }
        Vector3 way = d / len;
        c.bone = bone;
        c.section = at.section;
        c.tip = tipB;
        c.axis = way;
        c.entry = tipB - way * depth;
        c.depth = depth;
        c.metre = m;
        c.chord = Mathf.Max(at.thick / m, 0f);
        c.thick = Mathf.Clamp(Mathf.Max(c.chord, depth), 0.01f, 0.6f);
        c.w.Carve(c.slot, at.section, c.entry, way, c.radius, c.taper, depth, newHole, true);
        drill.PinTo(c.w, bone, tipB, way, 0.2f);
        return true;
    }

    // Where the drill's line is in a part: is the point in, how far, and how thick the part is there.
    private bool Locate(GoreSection was, Vector3 baseW, Vector3 tipW, out Against at) // #167
    {
        at = default;
        Vector3 d = tipW - baseW;
        float length = d.magnitude;
        if (length < 0.0001f) return false;
        Vector3 axis = d / length;
        float step = StepFor(length);
        GoreSection s = was;
        bool inPart = InPart(was, tipW, out float width, out bool core);
        if (!inPart)
        {
            bool found = false;
            float best = float.MaxValue;
            foreach (var shape in chopShapes)
            {
                if (shape.Item1 == was) continue;
                if (!InShape(tipW, shape.Item2, shape.Item3, shape.Item4)) continue;
                float dist = length - InBack(shape.Item1, tipW, axis, 0f, length, step);
                if (dist < best)
                {
                    found = true;
                    s = shape.Item1;
                    best = dist;
                }
            }
            if (!found) return LineIn(was, baseW, tipW, out at);
            InPart(s, tipW, out width, out core);
        }
        at.width = width;
        at.section = s;
        at.tipIn = true;
        at.core = core;
        float inside = InBack(s, tipW, axis, 0f, length, step);
        at.inside = inside;
        at.thick = inside + InFore(s, tipW, axis, ReachOf(s), step);
        return true;
    }

    // The point is past the part: where does the line go through it?
    private bool LineIn(GoreSection s, Vector3 baseW, Vector3 tipW, out Against at) // #168
    {
        at = default;
        Vector3 d = tipW - baseW;
        float length = d.magnitude;
        if (length < 0.0001f) return false;
        Vector3 axis = d / length;
        float step = StepFor(length);
        float t = step;
        while (t < length)
        {
            if (InPart(s, tipW - axis * t)) break;
            t += step;
        }
        if (t >= length) return false;
        float hi = t;
        float lo = t - step;
        for (int i = 0; i < 10; i++)
        {
            float mid = (hi + lo) * 0.5f;
            if (InPart(s, tipW - axis * mid)) hi = mid;
            else lo = mid;
        }
        at.section = s;
        float back = InBack(s, tipW, axis, hi, length, step);
        at.inside = back;
        at.thick = back - hi;
        at.width = WidthNear(s, tipW - axis * (hi + at.thick * 0.5f));
        return true;
    }

    private static float StepFor(float length) // #169
    {
        return Mathf.Max(length * 0.03125f, 0.003f);
    }

    private static bool IsArm(GoreSection s) // #170
    {
        return s == GoreSection.ArmL || s == GoreSection.ArmR;
    }

    // Is the point in the part's shapes; how wide it is there and if it is near the middle (the bone).
    private bool InPart(GoreSection s, Vector3 p, out float width, out bool core) // #171
    {
        width = 0f;
        core = false;
        bool found = false;
        float best = 0f;
        foreach (var shape in chopShapes)
        {
            if (shape.Item1 != s) continue;
            float gap = SegmentGap(p, shape.Item2, shape.Item3);
            if (gap >= shape.Item4) continue;
            float depth = shape.Item4 - gap;
            if (found && depth <= best) continue;
            found = true;
            best = depth;
            width = shape.Item4 + shape.Item4;
            core = gap < shape.Item4 * 0.42f;
        }
        return found;
    }

    private bool InPart(GoreSection s, Vector3 p) // #172
    {
        return InPart(s, p, out float _, out bool _);
    }

    private bool InAny(Vector3 p, GoreSection s, out GoreSection which, out bool core) // #173
    {
        which = s;
        if (InPart(s, p, out float _, out core)) return true;
        foreach (var shape in chopShapes)
        {
            if (shape.Item1 == s) continue;
            if (!InShape(p, shape.Item2, shape.Item3, shape.Item4)) continue;
            which = shape.Item1;
            InPart(shape.Item1, p, out float _, out core);
            return true;
        }
        core = false;
        return false;
    }

    // How far back from the tip the line stays in the part.
    private float InBack(GoreSection s, Vector3 tip, Vector3 axis, float from, float most, float step) // #174
    {
        float inside = from;
        float t = from + step;
        while (t < most && InPart(s, tip - axis * t))
        {
            inside = t;
            t += step;
        }
        if (t >= most)
        {
            if (InPart(s, tip - axis * most)) return most;
            t = most;
        }
        float hi = t;
        float lo = inside;
        for (int i = 0; i < 10; i++)
        {
            float mid = (hi + lo) * 0.5f;
            if (InPart(s, tip - axis * mid)) lo = mid;
            else hi = mid;
        }
        return hi;
    }

    // How far on past the tip the line stays in the part.
    private float InFore(GoreSection s, Vector3 tip, Vector3 axis, float most, float step) // #175
    {
        float lo = 0f;
        float t = step;
        while (t < most)
        {
            if (!InPart(s, tip + axis * t)) break;
            lo = t;
            t += step;
        }
        if (t >= most) return most;
        float hi = t;
        for (int i = 0; i < 10; i++)
        {
            float mid = (hi + lo) * 0.5f;
            if (InPart(s, tip + axis * mid)) lo = mid;
            else hi = mid;
        }
        return hi;
    }

    // The most a line could go through a part: its shapes end to end.
    private float ReachOf(GoreSection s) // #176
    {
        float reach = 0f;
        foreach (var shape in chopShapes)
        {
            if (shape.Item1 != s) continue;
            reach += (shape.Item3 - shape.Item2).magnitude + (shape.Item4 + shape.Item4);
        }
        return Mathf.Max(reach, 0.05f);
    }

    // How wide the part's nearest shape is.
    private float WidthNear(GoreSection s, Vector3 p) // #177
    {
        float width = 0.1f;
        float best = float.MaxValue;
        foreach (var shape in chopShapes)
        {
            if (shape.Item1 != s) continue;
            float gap = SegmentGap(p, shape.Item2, shape.Item3) - shape.Item4;
            if (gap < best)
            {
                best = gap;
                width = shape.Item4 + shape.Item4;
            }
        }
        return width;
    }

    // How much carving it takes to carve a part through.
    private static float TakesAt(GoreSection s) // #178
    {
        if (s == GoreSection.Head) return 0.07f;
        return s == GoreSection.Torso ? 0.15f : 0.06f;
    }

    // How much has been carved in each part of a wound, kept while its carving lasts.
    private float[] CarvedOn(GillaWounds w) // #179
    {
        if (carvedIn.Count >= 9)
        {
            List<GillaWounds> gone = null;
            foreach (GillaWounds k in carvedIn.Keys)
            {
                if (k == null || !k.Carved)
                {
                    if (gone == null) gone = new List<GillaWounds>();
                    gone.Add(k);
                }
            }
            if (gone != null)
            {
                foreach (GillaWounds k in gone) carvedIn.Remove(k);
            }
        }
        if (w.Carved && carvedIn.TryGetValue(w, out float[] had)) return had;
        float[] fresh = new float[6];
        carvedIn[w] = fresh;
        return fresh;
    }

    // The drill went right through: make the hole go through, and kill them if it was the head or torso.
    private void CarveThrough(in Against at, string why) // #180
    {
        Boring c = boring;
        if (c == null) return;
        bool cutIt = false;
        GillaRip.Along cut = default;
        Vector3 n = Vector3.zero;
        float offAt = 0f;
        if (GillaSaw.ArmOf(c.section, out ApePart _)
            && c.w.AcrossLimb(c.section, c.entry + c.axis * (Mathf.Min(c.depth, Mathf.Max(c.chord, 0.005f)) * 0.5f), out cut))
        {
            cutIt = true;
            n = cut.n;
            offAt = cut.off;
        }
        Vector3 going = c.going * 1.5f; // RECOVERY: unsure — the x/y factor is a vector immediate the disassembler printed as 0; z is 1.5, taken as 1.5 for all
        if (c.ape != null)
        {
            NetworkObject o = c.ape.Object;
            if (o != null && o.Runner && o.Runner.Exists(o))
                c.ape.RPC_DrillThrough((byte)c.section, (byte)c.slot, c.entry, c.axis, c.radius, c.taper, c.thick, c.depth, n, offAt, going);
        }
        else if (c.dummy != null)
        {
            c.dummy.DrillThrough(c.section, c.slot, c.entry, c.axis, c.radius, c.taper, c.thick, c.depth, n, offAt, going);
        }
        else if (c.body != null)
        {
            NetworkApe local = NetworkApe.Local;
            NetworkObject o = local != null ? local.Object : null;
            if (local != null && o != null && o.Runner && o.Runner.Exists(o))
                local.RPC_DrillCorpse(c.body.Id, (byte)c.section, (byte)c.slot, c.entry, c.axis, c.radius, c.taper, c.thick, c.depth, 0, n, offAt, going, true);
            else
                GillaCorpse.DrillThrough(c.body.Id, c.section, c.slot, c.entry, c.axis, c.radius, c.taper, c.thick, c.depth, cutIt, cut, NetworkApe.ChopFling(going), false);
        }
        CarvesThrough++;
        bool killed = false;
        if (c.section <= GoreSection.Torso && (c.ape != null || c.dummy != null))
        {
            chopKilled[c.Who] = Time.time + 0.75f;
            int id = c.ape != null ? c.ape.ownerRef.PlayerId : c.dummy.BodyId;
            chopKilledOwners[id] = Time.time + 0.75f;
            killed = true;
        }
        if (!at.tipIn)
        {
            // Blood out the far side.
            Vector3 p0 = c.w.World(c.bone, c.entry + c.axis * c.chord);
            Vector3 p1 = c.w.World(c.bone, c.entry + c.axis * (c.chord + 0.05f));
            Vector3 d = p1 - p0;
            float mag = d.magnitude;
            Vector3 dir = mag > 1e-05f ? d / mag : Vector3.zero;
            dir += Vector3.up * 0.3f;
            mag = dir.magnitude;
            dir = mag > 1e-05f ? dir / mag : Vector3.zero;
            Blood.Chain(p0, dir, 16, 2, 1f);
        }
        AugerDrill.Spray(c.w, c.section, c.entry, c.axis, true);
        Buzz(drill.Node, 1f, 0.15f);
        if (cutIt) c.carved[(int)c.section] = 0f;
        LastCarveOut = why;
        if (!killed)
        {
            if (cutIt && OnPast(c)) return;
            EndBoring(false);
            return;
        }
        c.victim = c.ape != null ? c.ape.ownerRef.PlayerId : c.dummy.BodyId;
        c.diedAt = Time.time;
        c.cutting = false;
        c.killSection = c.section;
        c.killEntry = c.entry;
        c.killAxis = c.axis;
        c.killDepth = c.thick; // RECOVERY: as the build has it (thick into killDepth, depth into killThick)
        c.killThick = c.depth;
    }

    // A body's part came clean off from carving.
    private void CarveSever(GoreSection part, GillaRip.Along cut) // #181
    {
        Boring c = boring;
        if (c == null) return;
        Vector3 going = c.going * 1.5f; // RECOVERY: unsure — same vector immediate as in CarveThrough
        NetworkApe local = NetworkApe.Local;
        NetworkObject o = local != null ? local.Object : null;
        if (local != null && o != null && o.Runner && o.Runner.Exists(o))
            local.RPC_DrillCorpse(c.body.Id, (byte)c.section, (byte)c.slot, c.entry, c.axis, c.radius, c.taper, c.thick, c.depth, AugerDrill.SeverWord(part), cut.n, cut.off, going, true);
        else
            GillaCorpse.DrillThrough(c.body.Id, c.section, c.slot, c.entry, c.axis, c.radius, c.taper, c.thick, c.depth, true, cut, NetworkApe.ChopFling(going), false, (GoreSection?)part);
        Severed++;
        LastSever = string.Format("body {0} {1} (in {2})", c.body.Id, part, c.section);
        AugerDrill.Spray(c.w, c.section, c.entry, c.axis, true);
        Buzz(drill.Node, 1f, 0.15f);
        if (part == GoreSection.Torso || c.section == part)
        {
            LastCarveOut = part == GoreSection.Torso ? "carved in two" : "carved its head off";
            if (part == GoreSection.Head && OnPast(c)) return;
            EndBoring(false);
        }
    }

    private void EndBoring(bool sayOut) // #182
    {
        Boring c = boring;
        boring = null;
        boredAt = Time.time;
        drillTipWasKnown = false;
        if (drill != null) drill.Unpin();
        if (c == null) return;
        if (c.body != null) c.body.DrillLetGo();
        if (sayOut && !c.bodyUntold && BoringAlive(c)) SayBore(c, 4);
    }

    // Is whoever is being drilled still there to drill?
    private static bool BoringAlive(Boring c) // #183
    {
        if (c == null || c.w == null || !c.w.isActiveAndEnabled || !c.w.HasBone(c.bone)) return false;
        if (c.ape != null)
            return c.ape.Object != null && c.ape.Object.IsValid && c.ape.tearing != null && c.ape.tearing.gameObject.activeInHierarchy;
        if (c.dummy != null)
            return c.dummy.Alive && c.dummy.tearing != null && c.dummy.tearing.gameObject.activeInHierarchy;
        if (c.body != null)
            return c.body.Sawable == c.w;
        return false;
    }

    // Sends the hole as it is now. stage bits: 1 = new hole, 2 = into bone, 4 = drill out, 8 = into a new bone.
    private void SayBore(Boring c, byte stage) // #184
    {
        c.sentAt = Time.time;
        c.saidTip = c.tip;
        c.saidSection = c.section;
        if ((stage & 2) != 0) c.boneDue = false;
        if ((stage & 4) == 0 && c.freshWord)
        {
            stage |= 8;
            c.freshWord = false;
        }
        if (c.ape != null)
        {
            NetworkObject o = c.ape.Object;
            if (o != null && o.Runner && o.Runner.Exists(o))
                c.ape.RPC_DrillBite((byte)c.section, (byte)c.slot, c.entry, c.axis, c.radius, c.taper, c.thick, c.depth, stage);
        }
        else if (c.dummy != null)
        {
            c.dummy.DrillBite(c.section, c.slot, c.entry, c.axis, c.radius, c.taper, c.thick, c.depth, stage);
        }
        else if (c.body != null)
        {
            NetworkApe local = NetworkApe.Local;
            if (local != null && local.Object != null && local.Object.IsValid)
                local.RPC_DrillCorpse(c.body.Id, (byte)c.section, (byte)c.slot, c.entry, c.axis, c.radius, c.taper, c.thick, c.depth, stage, Vector3.zero, 0f, Vector3.zero, false);
        }
    }

    // RECOVERY: stand-in for GillaSawHits.Closest (private in the project). Every call here passes one point twice,
    // so it is the gap from the point to the shape's segment.
    private static float SegmentGap(Vector3 p, Vector3 a, Vector3 b)
    {
        Vector3 ab = b - a;
        float lenSq = ab.sqrMagnitude;
        float t = lenSq > 1e-12f ? Mathf.Clamp01(Vector3.Dot(p - a, ab) / lenSq) : 0f;
        return (p - (a + ab * t)).magnitude;
    }
}
