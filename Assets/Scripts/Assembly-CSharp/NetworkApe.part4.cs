// ORIGINAL PROJECT ATTRIBUTION
// Please preserve the original developer credits and attribution.
// This project contains substantial restoration, development,
// optimization, and implementation work by the credited developer.
// Future modifications and contributions should retain existing
// attribution and acknowledge the original work.

using System;
using System.Collections;
using System.Collections.Generic;
using System.Reflection;
using UnityEngine;
using Fusion;

public partial class NetworkApe : NetworkBehaviour
{
    public static void TearYou(ApePart part)
    {
        tearsComing = (byte)(tearsComing | (byte)(1 << ((int)part & 31)));
        if (Local != null && Local.Object != null)
        {
            NetworkObject obj = Local.Object;
            if (obj.Runner && obj.Runner.IsRunning /* ? */)
            {
                Local.RPC_Tear((byte)part);
                return;
            }
        }
        NetworkBootstrap rig = NetworkBootstrap.Instance;
        if (rig != null)
        {
            if (rig.tearing != null)
            {
                GillaWounds.ThenAll(() => TearYou_b__294_0(part, rig) /* ? */);
            }
        }
    }

    [Rpc(RpcSources.All, RpcTargets.StateAuthority)]
    public void RPC_Kill(RpcInfo info = default)
    {
        if (!info.IsInvokeLocal && !Holds(info.Source) && !Harms(info.Source, BiteReach)) return;
        if (KillCam.Local != null)
        {
            if (!MonsterPlayer.IsMonster)
            {
                KillCam.Local.Die(true);
            }
        }
    }

    [Rpc(RpcSources.All, RpcTargets.All)]
    public void RPC_Rip(PlayerRef by, byte seed, NetworkBool plusInRight, Quaternion rotRight, Quaternion rotLeft, RpcInfo info = default)
    {
        if (!Sane(rotRight) || !Sane(rotLeft)) return;
        if (!info.IsInvokeLocal)
        {
            if (info.Source != by && info.Source != Object.StateAuthority)
            {
                GillaNetGuard.Ignore(this, "a rip by someone else", 2);
                return;
            }
            if (info.Source == by && !Holds(by) && !Harms(by, 2.5f)) return;
        }
        rippedAt = Time.time;
        GillaCorpse corpse = GillaCorpse.Find(owner);
        if (corpse == null || !corpse.Has(0) || 2f < Time.time - corpse.MadeAt)
        {
            byte torn;
            if (tornFrom != null)
            {
                torn = TornMask(tornFrom);
            }
            else
            {
                torn = 0;
            }
            if (!HasStateAuthority)
            {
                torn = (byte)(Torn | torn);
            }
            BodyHere(torn, Vector3.zero, true);
        }
        GillaCorpse.RipIt(by, owner, seed, plusInRight, rotRight, rotLeft, true);
        if (!HasStateAuthority)
        {
            if (ape != null)
            {
                hiddenTill = Time.time + 1.5f;
                ape.SetActive(false);
            }
        }
        else
        {
            bodyLeftAt = Time.time;
            if (KillCam.Local != null)
            {
                if (!MonsterPlayer.IsMonster)
                {
                    KillCam.Local.Die(false);
                    KillCam.Local.SendMessage("HideBody", SendMessageOptions.DontRequireReceiver) /* ? */;
                }
            }
        }
    }

    [Rpc(RpcSources.All, RpcTargets.All)]
    public void RPC_Slam(Vector3 at, Vector3 normal, Vector3 going, RpcInfo info = default)
    {
        if (!Sane(at) || !Sane(normal) || !Sane(going)) return;
        if (!info.IsInvokeLocal && !Holds(info.Source) && !Harms(info.Source, CrushReach)) return;
        if (IsMonster)
        {
            return;
        }
        if (tearing != null)
        {
            Sfx.Play(tearing.tearSounds, at, 1f, 0.75f, 0.95f);
        }
        if (!HasStateAuthority)
        {
            if (tearing != null)
            {
                if (tearing.bloodMaterial != null)
                {
                    Blood.Burst(at + normal * 0.05f, normal, tearing.bloodMaterial, 0.8f);
                }
            }
            DeadHere(going);
        }
        else
        {
            if (KillCam.Local != null)
            {
                if (!MonsterPlayer.IsMonster)
                {
                    KillCam.Local.Slammed(going);
                }
            }
        }
    }

    private void DeadHere(Vector3 going)
    {
        if (Time.time - bodyHereAt < 3f || Time.time - rippedAt < 3f)
        {
            return;
        }
        GillaCorpse corpse = GillaCorpse.Find(owner);
        if (corpse != null)
        {
            if (corpse.Has(0) && Time.time - corpse.MadeAt < 2f)
            {
                return;
            }
        }
        bodyHereAt = Time.time;
        byte mask;
        if (tornFrom != null)
        {
            mask = TornMask(tornFrom);
        }
        else
        {
            mask = 0;
        }
        BodyNow((byte)(Torn | mask), going);
    }

    public void LeaveBody()
    {
        NetworkBootstrap rig = NetworkBootstrap.Instance;
        if (Time.time - bodyLeftAt < 1f)
        {
            return;
        }
        if (rig == null)
        {
            return;
        }
        if (rig.tearing == null)
        {
            return;
        }
        Dismemberment[] copies = rig.tearing.copies;
        if (copies == null)
        {
            return;
        }
        if (copies.Length == 0)
        {
            return;
        }
        bodyLeftAt = Time.time;
        Dismemberment d = rig.tearing.copies[0];
        KillCam cam = KillCam.Local;
        byte mask = TornMask(d);
        byte coming = tearsComing;
        tearsComing = 0;
        Vector3 velocity;
        if (cam != null)
        {
            velocity = cam.DeathVelocity;
        }
        else
        {
            velocity = Vector3.zero;
        }
        Vector3 cutNormal;
        float cutOff;
        byte cutBy;
        Vector3 chunkAt, chunkPush;
        if (cam != null && cam.TakeChunks(out chunkAt, out chunkPush))
        {
            RPC_Chunked((byte)(coming | mask), (byte)GillaRip.PickSeed(), chunkAt, chunkPush);
            return;
        }
        if (cam != null && cam.TakeDoorCut(out cutNormal, out cutOff, out cutBy))
        {
            RPC_DoorCut((byte)(coming | mask), (byte)GillaRip.PickSeed(), cutNormal, cutOff, cutBy);
            return;
        }
        if (cam != null && cam.BlownApart)
        {
            int seed = GillaRip.PickSeed();
            RPC_BlownApart((byte)(coming | mask), velocity, (byte)seed);
            return;
        }
        RPC_Corpse((byte)(coming | mask), velocity);
    }

    [Rpc(RpcSources.StateAuthority, RpcTargets.All)]
    public void RPC_Corpse(byte torn, Vector3 velocity, RpcInfo info = default)
    {
        if (!Sane(velocity) || !BodyNotTooSoon(info)) return;
        velocity = Vector3.ClampMagnitude(velocity, 30f);
        if (3f <= Time.time - rippedAt && 3f <= Time.time - bodyHereAt)
        {
            GillaWounds.ThenAll(() => RPC_Corpse_b__301_0(torn, velocity) /* ? */);
        }
    }

    private void BodyNow(byte torn, Vector3 velocity)
    {
        if (limp != null && limp.IsDown)
        {
            GillaCorpse corpse = BodyHere(torn, limp.Going, false);
            if (corpse != null)
            {
                object way = typeof(GillaLimp).GetField("way", BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic)?.GetValue(limp) /* ? */;
                typeof(GillaCorpse).GetMethod("FallsFlat", BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic)?.Invoke(corpse, new object[] { way }) /* ? */;
            }
            limp.End(false);
        }
        else
        {
            BodyHere(torn, velocity, false);
        }
        if (!HasStateAuthority)
        {
            if (ape == null)
            {
                return;
            }
            hiddenTill = Time.time + 1.5f;
            ape.SetActive(false);
        }
        else
        {
            if (KillCam.Local == null)
            {
                return;
            }
            KillCam.Local.SendMessage("HideBody", SendMessageOptions.DontRequireReceiver) /* ? */;
        }
    }

    [Rpc(RpcSources.StateAuthority, RpcTargets.All)]
    public void RPC_BlownApart(byte torn, Vector3 velocity, byte seed, RpcInfo info = default)
    {
        if (!Sane(velocity) || !BodyNotTooSoon(info)) return;
        velocity = Vector3.ClampMagnitude(velocity, 30f);
        if (3f <= Time.time - rippedAt)
        {
            // the body's left, thrown (and your own hidden), then torn in two
            GillaWounds.ThenAll(() => RPC_BlownApart_b__303_0(torn, velocity));
            GillaWounds.ThenAll(() => RPC_BlownApart_b__303_1(seed));
        }
    }

    private GillaCorpse BodyHere(byte torn, Vector3 velocity, bool quiet)
    {
        GillaCorpse corpse = GillaCorpse.Make(tornFrom, owner, torn, velocity, quiet);
        GillaModeRound round = GillaModeRound.Current;
        if (corpse != null)
        {
            if (round != null)
            {
                if (round.Live && round.Phase == 1)
                {
                    return corpse;
                }
            }
            corpse.GoIn(GillaCorpse.OutOfHunt);
        }
        return corpse;
    }

    public Dismemberment PartsThrownBy()
    {
        if (!HasStateAuthority)
        {
            return tearing;
        }
        NetworkBootstrap rig = NetworkBootstrap.Instance;
        if (rig != null)
        {
            if (rig.tearing != null)
            {
                Dismemberment[] copies = rig.tearing.copies;
                if (copies != null && copies.Length >= 1)
                {
                    for (int i = 0; i < copies.Length; i++)
                    {
                        Dismemberment d = copies[i];
                        if (d != null && d.spawnPieces)
                        {
                            return d;
                        }
                    }
                }
                return null;
            }
        }
        return null;
    }

    private void OnPartTorn(ApePart part, GameObject piece)
    {
        GillaCorpse.Torn(tornFrom, owner, (int)part, piece);
    }

    [Rpc(RpcSources.StateAuthority, RpcTargets.All)]
    public void RPC_PlaceCorpse(int corpse, byte part, Vector3 at, Quaternion rot, RpcInfo info = default)
    {
        if (!FromOwner(info, at) || !Sane(rot)) return;
        if (!info.IsInvokeLocal && !MayHandleBody(corpse)) return;
        GillaCorpse.Place(corpse, part, at, rot);
    }

    [Rpc(RpcSources.StateAuthority, RpcTargets.All)]
    public void RPC_HoldCorpse(int corpse, byte part, NetworkBool right, Vector3 pos, Quaternion rot, RpcInfo info = default)
    {
        if (!FromOwner(info, pos) || !Sane(rot)) return;
        if (!info.IsInvokeLocal && !MayHoldBody(corpse)) return;
        GillaCorpse.HoldIt(ownerRef, right, corpse, part, pos, rot);
    }

    [Rpc(RpcSources.StateAuthority, RpcTargets.All)]
    public void RPC_TearCorpse(int corpse, byte part, NetworkBool right, Quaternion rot, RpcInfo info = default)
    {
        if (!FromOwner(info) || !Sane(rot)) return;
        if (!info.IsInvokeLocal && !MayHoldBody(corpse)) return;
        GillaCorpse.TearOff(ownerRef, right, corpse, part, rot);
    }

    [Rpc(RpcSources.StateAuthority, RpcTargets.All)]
    public void RPC_RipCorpse(int corpse, byte seed, NetworkBool plusInRight, Quaternion rotRight, Quaternion rotLeft, RpcInfo info = default)
    {
        if (!FromOwner(info) || !Sane(rotRight) || !Sane(rotLeft)) return;
        if (!info.IsInvokeLocal && !MayHoldBody(corpse)) return;
        GillaCorpse.RipIt(ownerRef, corpse, seed, plusInRight, rotRight, rotLeft, true);
    }

    [Rpc(RpcSources.StateAuthority, RpcTargets.All)]
    public void RPC_LetGoCorpse(NetworkBool right, Vector3 at, Quaternion rot, Vector3 velocity, Vector3 spin, RpcInfo info = default)
    {
        if (!FromOwner(info, at, velocity) || !Sane(rot) || !Sane(spin)) return;
        velocity = Vector3.ClampMagnitude(velocity, 16f);
        GillaCorpse.LetGo(ownerRef, right, at, rot, velocity, spin);
    }
}
