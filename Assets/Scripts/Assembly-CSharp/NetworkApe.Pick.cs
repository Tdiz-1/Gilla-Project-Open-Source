// ORIGINAL PROJECT ATTRIBUTION
// Please preserve the original developer credits and attribution.
// This project contains substantial restoration, development,
// optimization, and implementation work by the credited developer.
// Future modifications and contributions should retain existing
// attribution and acknowledge the original work.

// Restored for the rebuilt project from the shipped build's metadata (no method bodies survived).
// The Pickaxe monster's pick in a player (the newer build's GillaPickaxe, fierce): its stabs
// (RPC_PickStab: a wound where it went in, counted toward the hits that kill, or killing outright; how
// says whether it went in, went on through, or was torn out) and its burst (RPC_PickBurst: the third
// quick hit, and they're broken into chunks on their own headset, a blowout of gore seen on the rest).
// Judged here as every other hit is (HarmableBy): only from a monster, from near enough, in budget, and
// not where harm's off (the sandbox outside its PvP area, the spawn room).
using Fusion;
using UnityEngine;

public partial class NetworkApe
{
    // A monster's pick reaches this far (m, before lag and size): its arm and the pick on the end of it.
    private const float PickReach = 3f;

    // How a pick's stab went (RPC_PickStab's how): in, on through them, torn out of them.
    internal const byte PickIn = 0;
    internal const byte PickThrough = 1;
    internal const byte PickTorn = 2;

    // Whether that player may harm them now: in budget, near enough and not in a safe place (Harms);
    // pick: a monster's pick, which only a monster has.
    internal bool HarmableBy(PlayerRef from, bool pick = false)
    {
        if (!Live || from == Object.StateAuthority) return true;
        if (pick)
        {
            NetworkApe by = Find(from);
            if (by != null && by != this && !by.IsMonster)
            {
                GillaNetGuard.Ignore(this, "a monster's pick from someone who's no monster", 2);
                return false;
            }
        }
        return Harms(from, pick ? PickReach : PunchReach);
    }

    // A monster's pick stabbed them: point (the body's own, as a stab's) on section, a hole of radius;
    // does: 0 it only hurts, 1 it counts toward the hits that kill, 2 it kills; how: PickIn, PickThrough
    // or PickTorn (torn out, its hole's torn wide); going: the way the pick went in.
    [Rpc(RpcSources.All, RpcTargets.All)]
    public void RPC_PickStab(byte section, Vector3 point, float radius, byte does, byte how, Vector3 going, RpcInfo info = default)
    {
        if (!SaneWound(section, point) || !Real(radius) || does > 2 || how > PickTorn || !Sane(going)) return;
        radius = Mathf.Min(radius, how == PickTorn ? 0.12f : 0.06f);
        if (!info.IsInvokeLocal && !HarmableBy(info.Source, true)) return;
        PickWound(section, point, radius, does);
    }

    // The stab's wound, on every copy of their body, and what it does to them on their own headset.
    private void PickWound(byte section, Vector3 point, float radius, byte does)
    {
        if (does != 0)
        {
            punches++;
        }
        if (Object == null || !Object.HasStateAuthority)
        {
            if (tearing == null) return;
            GillaWounds.On(tearing).Add((GoreSection)section, point, radius);
            SawWoundHere();
            if (IsMonster || KillCam.Local == null) return;
            if (does == 2 || (does == 1 && punches >= KillCam.Local.punchesToKill))
            {
                DeadHere(point);
            }
            return;
        }
        if (MonsterPlayer.IsMonster) return;
        Record((GoreSection)section, point, radius);
        NetworkBootstrap rig = NetworkBootstrap.Instance;
        if (rig != null && rig.tearing != null && rig.tearing.copies != null)
        {
            Dismemberment[] copies = rig.tearing.copies;
            for (int i = 0; i < copies.Length; i++)
            {
                GillaWounds w = GillaWounds.On(copies[i]);
                if (w != null) w.Add((GoreSection)section, point, radius);
            }
        }
        KillCam cam = KillCam.Local;
        if (cam == null) return;
        if (does == 1) cam.Punched();
        else if (does == 2) cam.Die(false);
    }

    // A monster's pick's third quick hit on them: on their own headset they die broken into chunks there
    // (as Crush's fist breaks them: KillCam.ChunkedBy), flung the way; seen here, a blowout of gore.
    [Rpc(RpcSources.All, RpcTargets.All)]
    public void RPC_PickBurst(byte section, Vector3 point, Vector3 way, RpcInfo info = default)
    {
        if (!SaneWound(section, point) || !Sane(way)) return;
        if (!info.IsInvokeLocal && !HarmableBy(info.Source, true)) return;
        way = Vector3.ClampMagnitude(way, 14f);
        if (Object != null && Object.HasStateAuthority)
        {
            if (MonsterPlayer.IsMonster) return;
            Vector3 mine = PickPointOn(YourCopy(), (GoreSection)section, point);
            if (KillCam.Local != null)
            {
                KillCam.Local.ChunkedBy(mine, way);
                return;
            }
            GillaBlast.SmashYou(mine, way);
            return;
        }
        // their own headset breaks them up for everyone; here it's seen going
        GillaWounds.Blowout(PickPointOn(tearing, (GoreSection)section, point), way, 1f);
    }

    // The owner's first body copy (what their own headset wounds).
    private static Dismemberment YourCopy()
    {
        NetworkBootstrap rig = NetworkBootstrap.Instance;
        if (rig == null || rig.tearing == null || rig.tearing.copies == null || rig.tearing.copies.Length == 0) return null;
        return rig.tearing.copies[0];
    }

    // Where a body point on a section is in the world on that copy (else the head).
    private Vector3 PickPointOn(Dismemberment copy, GoreSection section, Vector3 point)
    {
        GillaWounds w = copy != null ? GillaWounds.On(copy) : null;
        if (w != null) return w.WorldOn(section, point);
        return head != null ? head.position : transform.position;
    }
}
