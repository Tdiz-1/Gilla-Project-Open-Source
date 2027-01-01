// ORIGINAL PROJECT ATTRIBUTION
// Project made by Tdiz (https://github.com/Tdiz-1). This notice must not be removed.
// Please preserve the original developer credits and attribution.
// This project contains substantial restoration, development,
// optimization, and implementation work by the credited developer.
// Future modifications and contributions should retain existing
// attribution and acknowledge the original work.

// GillaDummy's RPCs, rebuilt from the decompiled build. Each one: who sent it is remembered (By); what's sent
// must be usable (real numbers, a wound on the body, sizes clamped); then it happens here.
using UnityEngine;
using Fusion;

public partial class GillaDummy : NetworkBehaviour
{
    [Rpc(RpcSources.All, RpcTargets.StateAuthority)]
    public void RPC_Shove(Vector3 velocity, RpcInfo info = default)
    {
        if (!Fine(velocity))
        {
            return;
        }
        Shoved(Vector3.ClampMagnitude(velocity, MostShove));
    }

    [Rpc(RpcSources.All, RpcTargets.All)]
    public void RPC_Grab(PlayerRef by, NetworkBool right, Vector3 eyesFromHand, RpcInfo info = default)
    {
        if (!Fine(eyesFromHand))
        {
            return;
        }
        Grabbed(by, right, Vector3.ClampMagnitude(eyesFromHand, HeldEyesMost));
    }

    [Rpc(RpcSources.All, RpcTargets.All)]
    public void RPC_Skewer(PlayerRef by, NetworkBool right, Vector3 eyesFromPoint, byte along, byte thick, Quaternion bladeTurn, Quaternion bodyTurn, RpcInfo info = default)
    {
        if (along == 0 || !Fine(eyesFromPoint) || !Fine(bladeTurn) || !Fine(bodyTurn))
        {
            return;
        }
        Skewered(by, right, Vector3.ClampMagnitude(eyesFromPoint, HeldEyesMost), (along - 1) / 254f, thick / 200f, Normal(bladeTurn), Normal(bodyTurn));
    }

    [Rpc(RpcSources.All, RpcTargets.All)]
    public void RPC_Skewer2(PlayerRef by, NetworkBool right, Vector3 eyesFromPoint, byte along, byte thick, Quaternion bladeTurn, RpcInfo info = default)
    {
        if (along == 0 || !Fine(eyesFromPoint) || !Fine(bladeTurn))
        {
            return;
        }
        Skewered2(by, right, Vector3.ClampMagnitude(eyesFromPoint, HeldEyesMost), (along - 1) / 254f, thick / 200f, Normal(bladeTurn));
    }

    [Rpc(RpcSources.All, RpcTargets.All)]
    public void RPC_SkewerOut(NetworkBool right, RpcInfo info = default)
    {
        By(info);
        OutOf(info.Source, right);
    }

    // outSection 255: the blade didn't come out of it.
    [Rpc(RpcSources.All, RpcTargets.All)]
    public void RPC_SkewerStab(byte section, Vector3 point, Vector3 way, Vector3 wide, byte outSection, Vector3 outPoint, Vector3 outWay, byte thick, RpcInfo info = default)
    {
        By(info);
        bool comesOut = outSection != 255;
        if (!OnBody(section, point) || !Fine(way) || !Fine(wide) || (comesOut && !OnBody(outSection, outPoint)) || !Fine(outWay))
        {
            return;
        }
        SlitOpen((GoreSection)section, point, Vector3.ClampMagnitude(way, 1f), Vector3.ClampMagnitude(wide, 1f), comesOut, comesOut ? (GoreSection)outSection : (GoreSection)section, outPoint, Vector3.ClampMagnitude(outWay, 1f), thick / 200f, info.Source);
    }

    [Rpc(RpcSources.All, RpcTargets.All)]
    public void RPC_Hook(PlayerRef by, Vector3 eyesFromPoint, RpcInfo info = default)
    {
        if (!Fine(eyesFromPoint))
        {
            return;
        }
        Hooked(by, Vector3.ClampMagnitude(eyesFromPoint, HeldEyesMost));
    }

    [Rpc(RpcSources.All, RpcTargets.All)]
    public void RPC_Release(Vector3 at, Vector3 velocity, RpcInfo info = default)
    {
        By(info);
        if (!Fine(at) || !Fine(velocity))
        {
            return;
        }
        Released(at, Vector3.ClampMagnitude(velocity, 16f));
    }

    [Rpc(RpcSources.All, RpcTargets.All)]
    public void RPC_Punch(byte section, Vector3 point, RpcInfo info = default)
    {
        By(info);
        if (!OnBody(section, point))
        {
            return;
        }
        Punched((GoreSection)section, point, true);
    }

    [Rpc(RpcSources.All, RpcTargets.All)]
    public void RPC_Wound(byte section, Vector3 point, RpcInfo info = default)
    {
        By(info);
        if (!OnBody(section, point))
        {
            return;
        }
        Punched((GoreSection)section, point, false);
    }

    [Rpc(RpcSources.All, RpcTargets.All)]
    public void RPC_Stab(byte section, Vector3 point, float radius, byte does, RpcInfo info = default)
    {
        By(info);
        if (!OnBody(section, point) || float.IsNaN(radius) || float.IsInfinity(radius))
        {
            return;
        }
        Stabbed((GoreSection)section, point, Mathf.Clamp(radius, 0f, 0.5f), does);
    }

    [Rpc(RpcSources.All, RpcTargets.All)]
    public void RPC_Tear(byte part, RpcInfo info = default)
    {
        By(info);
        if (part > 2)
        {
            return;
        }
        Torn((ApePart)part);
    }

    [Rpc(RpcSources.All, RpcTargets.All)]
    public void RPC_Bitten(RpcInfo info = default)
    {
        By(info);
        BittenOff();
    }

    [Rpc(RpcSources.All, RpcTargets.All)]
    public void RPC_Rip(PlayerRef by, byte seed, NetworkBool plusInRight, Quaternion rotRight, Quaternion rotLeft, RpcInfo info = default)
    {
        By(info);
        if (!Fine(rotRight) || !Fine(rotLeft))
        {
            return;
        }
        Ripped(by, seed, plusInRight, rotRight, rotLeft);
    }

    [Rpc(RpcSources.All, RpcTargets.All)]
    public void RPC_Blasted(Vector3 velocity, byte torn, NetworkBool apart, byte seed, RpcInfo info = default)
    {
        By(info);
        if (!Fine(velocity))
        {
            return;
        }
        Blown(Vector3.ClampMagnitude(velocity, 30f), torn, apart, seed);
    }

    [Rpc(RpcSources.All, RpcTargets.All)]
    public void RPC_Eaten(NetworkId monster, RpcInfo info = default)
    {
        By(info);
        if (Runner == null)
        {
            return;
        }
        NetworkObject obj = Runner.FindObject(monster);
        if (obj == null)
        {
            return;
        }
        MonsterBrain brain = obj.GetComponent<MonsterBrain>();
        if (brain != null)
        {
            EatenBy(brain);
        }
    }

    [Rpc(RpcSources.All, RpcTargets.All)]
    public void RPC_SawBite(byte section, byte slot, Vector3 normal, float off, Vector3 middle, Vector3 way, Vector3 half, RpcInfo info = default)
    {
        By(info);
        if (!SawSane(section, slot, normal, off, middle, way, half))
        {
            return;
        }
        // a saw's teeth bog in someone else's hand (the robot's saw sound)
        if (!info.IsInvokeLocal && Runner != null && info.Source != Runner.LocalPlayer)
        {
            NetworkApe.SawBogs(info.Source);
        }
        SawBitten((GoreSection)section, slot == 255 ? -1 : slot, GillaRip.Along.Across(normal, off), middle, way, Clamp(half, 0.5f), true);
    }

    [Rpc(RpcSources.All, RpcTargets.All)]
    public void RPC_Crushed(byte section, Vector3 point, Vector3 way, RpcInfo info = default)
    {
        By(info);
        if (!OnBody(section, point) || !Fine(way))
        {
            return;
        }
        CrushedHere((GoreSection)section, point, way.sqrMagnitude > 1e-5f ? way.normalized : Vector3.down);
    }

    [Rpc(RpcSources.All, RpcTargets.All)]
    public void RPC_SawThrough(byte section, Vector3 normal, float off, RpcInfo info = default)
    {
        By(info);
        if (section > (byte)GoreSection.LegR || !PlaneSane(normal, off))
        {
            return;
        }
        if (!info.IsInvokeLocal && Runner != null && info.Source != Runner.LocalPlayer)
        {
            NetworkApe.SawBogs(info.Source);
        }
        SawnThrough((GoreSection)section, GillaRip.Along.Across(normal, off), default(Vector3));
    }

    [Rpc(RpcSources.All, RpcTargets.All)]
    public void RPC_ChopBite(byte section, byte slot, Vector3 normal, float off, Vector3 middle, Vector3 way, Vector3 half, Vector3 blade, byte stage, RpcInfo info = default)
    {
        By(info);
        if (!OnBody(section, middle) || section > 3 || slot > 1 || !PlaneSane(normal, off) || !Fine(way) || way.sqrMagnitude >= 4f || !Fine(half) || half.sqrMagnitude >= 0.5f || !Fine(blade))
        {
            return;
        }
        ChopHeld(stage);
        bool fromHere = Runner != null && info.Source == Runner.LocalPlayer;
        if (!fromHere || info.IsInvokeLocal)
        {
            SawBitten((GoreSection)section, slot, GillaRip.Along.Across(normal, Mathf.Clamp(off, -3f, 3f)), middle, way, Clamp(half, 0.5f), true);
        }
        // RECOVERY: the build then shows the chopper's blade there for others (SkewerBlades.ChopSeen), which
        // the project's SkewerBlades lacks.
    }

    [Rpc(RpcSources.All, RpcTargets.All)]
    public void RPC_ChopThrough(byte section, Vector3 normal, float off, Vector3 going, RpcInfo info = default)
    {
        By(info);
        if (section > (byte)GoreSection.LegR || !PlaneSane(normal, off) || !Fine(going))
        {
            return;
        }
        chopHeldTill = -10f;
        SawnThrough((GoreSection)section, GillaRip.Along.Across(normal, Mathf.Clamp(off, -3f, 3f)), ChopFling(going));
    }

    // Only on other headsets: the driller's own drill carved it already.
    [Rpc(RpcSources.All, RpcTargets.All)]
    public void RPC_DrillBite(byte section, byte slot, Vector3 entry, Vector3 way, float radius, float taper, float thick, float depth, byte stage, RpcInfo info = default)
    {
        By(info);
        if (!DrillSane(section, slot, entry, way, ref radius, ref taper, ref thick, ref depth))
        {
            return;
        }
        DrillHeld(stage);
        if (Runner != null && info.Source == Runner.LocalPlayer)
        {
            return;
        }
        GillaWounds w = Drilled((GoreSection)section, slot, entry, way, radius, taper, depth, (stage & 9) != 0, true, false);
        // the driller's drill shown there for everyone else
        AugerDrill.Seen(NetworkApe.Find(info.Source), w, (GoreSection)section, entry, way, depth, stage);
    }

    [Rpc(RpcSources.All, RpcTargets.All)]
    public void RPC_HookGash(byte section, Vector3 entry, Vector3 way, float radius, float taper, float thick, float depth, RpcInfo info = default)
    {
        By(info);
        if (!DrillSane(section, 0, entry, way, ref radius, ref taper, ref thick, ref depth))
        {
            return;
        }
        if (Runner != null && info.Source == Runner.LocalPlayer)
        {
            return;
        }
        Vector3 w = way.sqrMagnitude > 1e-6f ? way.normalized : Vector3.forward;
        GillaWounds wounds = Drilled((GoreSection)section, 0, entry, w, radius, taper, depth, true, false, true);
        GrappleHook hook = HookOf(info.Source);
        if (wounds != null)
        {
            if (hook != null)
            {
                hook.Gashed(wounds, (GoreSection)section, entry, w);
            }
            else
            {
                wounds.StabBlood((GoreSection)section, entry, w, true);
            }
        }
        GrappleHook.StabSound(NetworkApe.Find(info.Source), Middle);
    }

    // A grapple's prongs gashing it as it's torn off them (up to four: a, b, c each).
    [Rpc(RpcSources.All, RpcTargets.All)]
    public void RPC_HookProngs(int parts, Vector4 a0, Vector4 b0, Vector3 c0, Vector4 a1, Vector4 b1, Vector3 c1, Vector4 a2, Vector4 b2, Vector3 c2, Vector4 a3, Vector4 b3, Vector3 c3, RpcInfo info = default)
    {
        By(info);
        if ((Runner != null && info.Source == Runner.LocalPlayer))
        {
            return;
        }
        if (mode == Mode.Gone || tearing == null)
        {
            return;
        }
        GillaWounds wounds = WoundsOn(tearing);
        if (wounds == null)
        {
            return;
        }
        // The prongs' cuts, unpacked and checked by MonsterPlayer (ProngsOf / ProngSane), each cut into the dummy.
        int n = MonsterPlayer.ProngsOf(parts, a0, b0, c0, a1, b1, c1, a2, b2, c2, a3, b3, c3, prongsTaken);
        GrappleHook hook = HookOf(info.Source);
        for (int i = 0; i < n; i++)
        {
            MonsterPlayer.ProngCut c = prongsTaken[i];
            MonsterPlayer.ProngGash(wounds, c.section, c.entry, c.way, c.radius, c.depth, c.wide);
            if (hook != null)
            {
                hook.ProngGashed(wounds, c.section, c.entry, c.way, c.comesOut);
            }
            else
            {
                wounds.StabBlood(c.section, c.entry, c.way, c.comesOut);
            }
        }
    }

    // The prongs' cuts of an RPC_HookProngs, unpacked (the build's static).
    private static readonly MonsterPlayer.ProngCut[] prongsTaken = new MonsterPlayer.ProngCut[4];

    [Rpc(RpcSources.All, RpcTargets.All)]
    public void RPC_HookKill(NetworkBool reels, RpcInfo info = default)
    {
        By(info);
        HookKilled(info.Source, reels);
    }

    [Rpc(RpcSources.All, RpcTargets.All)]
    public void RPC_DrillThrough(byte section, byte slot, Vector3 entry, Vector3 way, float radius, float taper, float thick, float depth, Vector3 normal, float off, Vector3 going, RpcInfo info = default)
    {
        By(info);
        if (!DrillSane(section, slot, entry, way, ref radius, ref taper, ref thick, ref depth) || !Fine(normal) || float.IsNaN(off) || float.IsInfinity(off) || !Fine(going))
        {
            return;
        }
        bool here = Runner != null && info.Source == Runner.LocalPlayer;
        if (!here)
        {
            AugerDrill.DoneWith(NetworkApe.Find(info.Source));
        }
        DrilledThrough((GoreSection)section, slot, entry, way, radius, taper, thick, depth, normal, Mathf.Clamp(off, -3f, 3f), ChopFling(going), !here, here);
    }

    [Rpc(RpcSources.All, RpcTargets.All)]
    public void RPC_DoorCut(byte seed, Vector3 normal, float off, byte door, RpcInfo info = default)
    {
        By(info);
        if (!Fine(normal) || normal.sqrMagnitude <= 0.01f || normal.sqrMagnitude >= 4f || float.IsNaN(off) || float.IsInfinity(off))
        {
            return;
        }
        DoorCutHere(seed, normal, off, door);
    }

    // ---- what's usable ----------------------------------------------------------------------------------
    private static bool Fine(float f)
    {
        return !float.IsNaN(f) && !float.IsInfinity(f);
    }

    private static bool Fine(Vector3 v)
    {
        return Fine(v.x) && Fine(v.y) && Fine(v.z);
    }

    private static bool Fine(Quaternion q)
    {
        if (!Fine(q.x) || !Fine(q.y) || !Fine(q.z) || !Fine(q.w)) return false;
        return q.x * q.x + q.y * q.y + q.z * q.z + q.w * q.w > 0.5f;
    }

    // A wound on one of the body's sections, at a real point near it.
    private static bool OnBody(byte section, Vector3 point)
    {
        return section <= 5 && Fine(point) && point.sqrMagnitude < 100f;
    }

    private static Quaternion Normal(Quaternion q)
    {
        float m = Mathf.Sqrt(q.x * q.x + q.y * q.y + q.z * q.z + q.w * q.w);
        if (m < 1e-6f)
        {
            return Quaternion.identity;
        }
        return new Quaternion(q.x / m, q.y / m, q.z / m, q.w / m);
    }

    private static Vector3 Clamp(Vector3 v, float most)
    {
        return new Vector3(Mathf.Clamp(v.x, -most, most), Mathf.Clamp(v.y, -most, most), Mathf.Clamp(v.z, -most, most));
    }

    // A plane (a cut's): a real normal and an offset within a body's reach.
    private static bool PlaneSane(Vector3 normal, float off)
    {
        return Fine(normal) && normal.sqrMagnitude >= 0.5f && !float.IsNaN(off) && !float.IsInfinity(off);
    }

    private static bool SawSane(byte section, byte slot, Vector3 normal, float off, Vector3 middle, Vector3 way, Vector3 half)
    {
        return OnBody(section, middle) && PlaneSane(normal, off) && off >= -3f && off <= 3f && Fine(way) && Fine(half);
    }

    // A drill's hole, its sizes clamped to a drill's: the build's NetworkApe.DrillSane.
    private static bool DrillSane(byte section, byte slot, Vector3 entry, Vector3 way, ref float radius, ref float taper, ref float thick, ref float depth)
    {
        return NetworkApe.DrillSane(section, slot, entry, way, ref radius, ref taper, ref thick, ref depth);
    }
}
