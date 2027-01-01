// ORIGINAL PROJECT ATTRIBUTION
// Project made by Tdiz (https://github.com/Tdiz-1). This notice must not be removed.
// Please preserve the original developer credits and attribution.
// This project contains substantial restoration, development,
// optimization, and implementation work by the credited developer.
// Future modifications and contributions should retain existing
// attribution and acknowledge the original work.

// Rebuilt from the decompiled build (IL2CPP ISIL of the shipped Gilla build), not the original source.
// MonsterPlayer, part: doors as slabs: punching, carrying, squashing (#118-#127). Methods are in the build's order (#n = the method's place in the build's list).
using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.XR;
using Fusion;

public partial class MonsterPlayer
{
    // #118 Whether that hand carries a door slab.
    private bool SlabIn(bool right)
    {
        if (slabDoor == null)
            return false;
        return slabRight == right;
    }

    // #119 A swung fist knocks a door it meets (monsters on monster doors; owner punches on the map's).
    private bool PunchDoor(Vector3 from, Vector3 fist, Vector3 swing, float size)
    {
        if (!IsMonster && !OwnerPunches)
            return false;
        // Someone by the fist takes the punch, not the door.
        if (SomeoneByFist(fist, size))
            return false;
        Vector3 d = fist - from;
        float most = size * 0.6f;
        if (d.sqrMagnitude > most * most)
        {
            // The fist jumped: test only its last stretch.
            float len = d.magnitude;
            Vector3 dir = len > 1E-05f ? d / len : Vector3.zero;
            from = fist - dir * most;
        }
        float hard = swing.magnitude * 0.3f;
        float touch = size * 0.05f;
        foreach (GillaDoor door in GillaDoor.All)
        {
            if (door == null || door.modeMap != IsMonster || !door.Punchable)
                continue;
            Collider box = door.SlabBox;
            if (box == null || !box.enabled)
                continue;
            if (!Touches(box, from, fist, swing, touch, out Vector3 on))
                continue;
            // Knocked away from you.
            Vector3 way = door.Through;
            if (Vector3.Dot(door.Foot - head.position, way) < 0f)
                way = -way;
            if (Vector3.Dot(swing, way) < hard)
                continue;
            door.Punch(on, way);
            return true;
        }
        return false;
    }

    // #120 Where the fist's path from..to (or its swing, when it hardly moved) meets the slab.
    private static bool Touches(Collider box, Vector3 from, Vector3 to, Vector3 swing, float touch, out Vector3 on)
    {
        on = Vector3.zero;
        Vector3 d = to - from;
        float len = d.magnitude;
        Vector3 dir;
        if (len > 0.0001f)
            dir = d / len;
        else if (swing.sqrMagnitude > 1E-06f)
            dir = swing.normalized;
        else
            dir = Vector3.zero;
        if (dir == Vector3.zero)
            return false;
        dir = dir.normalized;
        if (!box.Raycast(new Ray(from - dir * touch, dir), out RaycastHit hit, len + touch + touch))
            return false;
        on = hit.point;
        return true;
    }

    // #121 Someone you could hit has their head by the fist (and no wall between).
    private bool SomeoneByFist(Vector3 fist, float size)
    {
        float most = size * 1.6f;
        float most2 = most * most;
        foreach (NetworkApe a in NetworkApe.All)
        {
            if (!CanTouch(a, false))
                continue;
            if (!LandsOn(a))
                continue;
            if ((a.head.position - fist).sqrMagnitude > most2)
                continue;
            if (Walled(head.position, a.head.position))
                continue;
            return true;
        }
        return false;
    }

    // #122 A monster's fresh grip by a loose slab picks it up (unless a body's nearer to grab).
    private void TakeSlabs(float reach)
    {
        if (!IsMonster || slabDoor != null)
            return;
        for (int i = 0; i < 2; i++)
        {
            bool right = i == 1;
            // Only a grip pressed this frame.
            if (!(right ? gripR : gripL) || (right ? wasGripR : wasGripL))
                continue;
            if (bodyOf[i] >= 0)
                continue;
            if (right && hookBody)
                return;
            Transform hand = right ? rightFollower : leftFollower;
            if (GillaCorpse.Nearest(hand.position, BodyTouch, out GillaCorpse _, out int _))
                continue;
            GillaDoor door = NearestLoose(hand.position, reach);
            if (door == null)
                continue;
            Transform loose = door.Loose;
            Quaternion inv = Quaternion.Inverse(hand.rotation);
            Vector3 pos = inv * (loose.position - hand.position);
            Quaternion rot = inv * loose.rotation;
            NetworkApe me = NetworkApe.Local;
            if (me != null && me.Object != null && me.Object.IsValid)
                me.RPC_HoldDoor((byte)door.index, right, pos, rot);
            else
                door.Hold(PlayerRef.None.PlayerId, right, pos, rot);
            slabDoor = door;
            slabRight = right;
            slabWasSet = false;
            if (slabThrown == door)
                slabThrown = null;
            Buzz(right ? XRNode.RightHand : XRNode.LeftHand, 0.8f, 0.15f);
            return;
        }
    }

    // #123 The nearest loose slab no one holds within reach of at.
    private static GillaDoor NearestLoose(Vector3 at, float reach)
    {
        GillaDoor best = null;
        float nearest = reach;
        foreach (GillaDoor d in GillaDoor.All)
        {
            if (d == null || !d.modeMap || d.HeldNow)
                continue;
            Collider box = d.LooseBox;
            if (box == null)
                continue;
            float dist = (box.ClosestPoint(at) - at).magnitude;
            if (dist < nearest)
            {
                nearest = dist;
                best = d;
            }
        }
        return best;
    }

    // #124 Each frame: the carried slab squashes or, on letting go, flies; a thrown one squashes a while.
    private void SlabInHand()
    {
        if (slabDoor != null)
        {
            if (!slabDoor.HeldNow || slabDoor.Loose == null)
                slabDoor = null;
            else if (slabRight ? gripR : gripL)
                Squashing(slabDoor, true);
            else
                LetGoSlab(slabRight ? throwR : throwL);
        }
        if (slabThrown != null)
        {
            if (Time.time > slabThrownTill || slabThrown.Loose == null || slabThrown.HeldNow)
                slabThrown = null;
            else
                Squashing(slabThrown, false);
        }
    }

    // #125 The slab leaves the hand at the hand's speed (capped).
    private void LetGoSlab(Vector3 velocity)
    {
        GillaDoor d = slabDoor;
        slabDoor = null;
        if (d == null || d.Loose == null)
            return;
        Transform loose = d.Loose;
        slabThrownFrom = head.position;
        if (velocity.sqrMagnitude > maxDoorThrow * maxDoorThrow)
            velocity = velocity.normalized * maxDoorThrow;
        NetworkApe me = NetworkApe.Local;
        if (me != null && me.Object != null && me.Object.IsValid)
            me.RPC_LetGoDoor((byte)d.index, loose.position, loose.rotation, velocity, Vector3.zero);
        else
            d.LetGo(loose.position, loose.rotation, velocity, Vector3.zero);
        slabThrown = d;
        slabThrownTill = Time.time + 3f;
    }

    // #126 A moving slab that meets an ape's head or middle (or a dummy's) fast enough, on your side of any wall, squashes it.
    private void Squashing(GillaDoor d, bool inHand)
    {
        Collider box = d.LooseBox;
        Transform loose = d.Loose;
        if (box == null || loose == null)
            return;
        Vector3 from = inHand ? head.position : slabThrownFrom;
        Vector3 middle = box.bounds.center;
        float dt = Mathf.Max(Time.deltaTime, 0.0001f);
        Matrix4x4 now = loose.localToWorldMatrix;
        // Carried: where each point of the slab was last frame. Thrown: its body's own speed.
        Matrix4x4 back = inHand && slabWasSet ? slabWas * now.inverse : Matrix4x4.identity;
        Rigidbody rb = null;
        if (!inHand)
            loose.TryGetComponent(out rb);

        // The point p isn't behind a wall from you (or from the slab's middle).
        bool OnYourSide(Vector3 p)
        {
            if (!Walled(from, p))
                return true;
            if (Walled(from, middle))
                return false;
            return !Walled(middle, p);
        }

        // How fast the slab's point at on moves.
        Vector3 Going(Vector3 on)
        {
            if (inHand)
                return (on - back.MultiplyPoint3x4(on)) / dt;
            if (rb != null && !rb.isKinematic)
                return rb.GetPointVelocity(on);
            return Vector3.zero;
        }

        // The slab meets p, moving fast enough at it: way is where it's going.
        bool Meets(Vector3 p, out Vector3 way)
        {
            way = Vector3.zero;
            Vector3 c = box.ClosestPoint(p);
            float sq = (c - p).sqrMagnitude;
            if (sq > squashReach * squashReach)
                return false;
            Vector3 v = Going(c);
            float speed = v.magnitude;
            if (speed < squashSpeed)
                return false;
            if (sq > 1E-06f && Vector3.Dot(p - c, v) <= 0f)
                return false;
            if (!OnYourSide(p))
                return false;
            way = speed > 1E-05f ? v / speed : Vector3.zero;
            return true;
        }

        if (!inHand || slabWasSet)
        {
            foreach (NetworkApe a in NetworkApe.All)
            {
                if (!CanTouch(a, false))
                    continue;
                if (squashed.TryGetValue(a.owner, out float at) && Time.time - at < 3f)
                    continue;
                Vector3 h = a.head.position;
                if (!Meets(h, out Vector3 way) && !Meets(h + a.MiddleFromEyes, out way))
                    continue;
                squashed[a.owner] = Time.time;
                a.RPC_Squished(h, way);
                Buzz(XRNode.LeftHand, 1f, 0.3f);
                Buzz(XRNode.RightHand, 1f, 0.3f);
            }
            foreach (GillaDummy g in GillaDummy.All.ToArray())
            {
                if (g == null || !g.Alive || !g.Mine || g.head == null || g.tearing == null)
                    continue;
                if (!Meets(g.head.position, out Vector3 way) && !Meets(g.Middle, out way))
                    continue;
                NetworkApe.Crushed(g.head.position, way);
                GillaBlast.CrushDummy(g, g.head.position + Vector3.up * 0.3f, way * 2.5f + Vector3.up);
                Buzz(XRNode.LeftHand, 1f, 0.3f);
                Buzz(XRNode.RightHand, 1f, 0.3f);
            }
            if (!inHand)
                return;
        }
        slabWas = now;
        slabWasSet = true;
    }

    // #127 Tell you where each map slab that's come to rest lies.
    private void TellSlabsAtRest(NetworkApe you)
    {
        foreach (GillaDoor d in GillaDoor.All)
        {
            if (d == null || !d.modeMap)
                continue;
            if (d.NewlyAtRest(out Vector3 at, out Quaternion rot))
                you.RPC_PlaceDoor((byte)d.index, at, rot);
        }
    }
}
