// ORIGINAL PROJECT ATTRIBUTION
// Please preserve the original developer credits and attribution.
// This project contains substantial restoration, development,
// optimization, and implementation work by the credited developer.
// Future modifications and contributions should retain existing
// attribution and acknowledge the original work.

using System;
using System.Reflection;
using UnityEngine;
using Fusion;

public partial class NetworkApe : NetworkBehaviour
{
    [Rpc(RpcSources.All, RpcTargets.All)]
    public void RPC_Shove(Vector3 going, RpcInfo info = default)
    {
        if (MonsterPlayer.ApePunchesOffHere)
        {
            return;
        }
        if (!Sane(going)) return;
        going = Vector3.ClampMagnitude(going, 12f);
        if (!info.IsInvokeLocal)
        {
            NetworkApe by = Find(info.Source);
            if (!Shoves(by) || ShoveInShop(by) || NoPunchesFrom(info.Source)) return;
            if (!Harms(info.Source, PunchReach)) return;
        }
        if (Object != null && Object.HasStateAuthority /* ? */)
        {
            KillCam cam = KillCam.Local;
            if (cam == null)
            {
                return;
            }
            if (cam.Knocked)
            {
                return;
            }
            if (!cam.KnockDown(going, cam.shoveDownSeconds))
            {
                return;
            }
        }
        else
        {
            if (DownHere)
            {
                return;
            }
            if (limp != null)
            {
                limp.Begin(going);
            }
            if (drawn != null)
            {
                drawn.NotFalling();
            }
        }
        if (Gore != null)
        {
            AudioClip[] clips = Gore.punchSounds;
            if (clips != null && clips.Length != 0 && head != null)
            {
                Vector3 at = head.position + UnityEngine.Random.insideUnitSphere * 0.3f;
                Sfx.Play(clips, at, 1f, 0.93f, 1.07f);
            }
        }
    }

    private static GillaGoreAssets Gore
    {
        get
        {
            if (gore != null)
            {
                return gore;
            }
            gore = Resources.Load<GillaGoreAssets>("GillaGore");
            return gore;
        }
    }

    public void PunchLanded(byte section, Vector3 point)
    {
        punches++;
        if (Object == null || !Object.HasStateAuthority /* ? */)
        {
            if (tearing != null)
            {
                GillaWounds wounds = GillaWounds.On(tearing);
                wounds.Add((GoreSection)section, point, -1f);
                SawWoundHere();
                typeof(GillaWounds).GetMethod("Burst", BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic)?.Invoke(wounds, new object[] { (GoreSection)section, point }); /* ? */
                if (!IsMonster && KillCam.Local != null)
                {
                    if (KillCam.Local.punchesToKill <= punches)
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
                        byte mask = tornFrom != null ? TornMask(tornFrom) : (byte)0;
                        BodyNow((byte)(Torn | mask), point /* ? */);
                        return;
                    }
                }
            }
        }
        else
        {
            NetworkBootstrap rig = NetworkBootstrap.Instance;
            if (!MonsterPlayer.IsMonster) Record((GoreSection)section, point, -1f);
            if (rig != null && rig.tearing != null)
            {
                Dismemberment[] copies = rig.tearing.copies;
                if (copies != null)
                {
                    for (int i = 0; i < copies.Length; i++)
                    {
                        GillaWounds wounds = GillaWounds.On(copies[i]);
                        if (!(wounds == null))
                        {
                            wounds.Add((GoreSection)section, point, -1f);
                            typeof(GillaWounds).GetMethod("Burst", BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic)?.Invoke(wounds, new object[] { (GoreSection)section, point }); /* ? */
                        }
                    }
                }
            }
            if (KillCam.Local != null && !MonsterPlayer.IsMonster)
            {
                KillCam cam = KillCam.Local;
                // dying check, Hits++, Buzz and Die on lethal hit are handled by the public Punched()
                cam.Punched(); /* ? */
            }
        }
    }

    [Rpc(RpcSources.All, RpcTargets.All)]
    public void RPC_Stab(byte section, Vector3 point, float radius, byte does, RpcInfo info = default)
    {
        if (!SaneWound(section, point) || !Real(radius) || does > 2) return;
        radius = Mathf.Min(radius, 0.2f);
        if (!info.IsInvokeLocal && !Harms(info.Source, 2.5f)) return;
        if (does != 0)
        {
            punches++;
        }
        if (Object == null || !Object.HasStateAuthority /* ? */)
        {
            if (tearing != null)
            {
                GillaWounds wounds = GillaWounds.On(tearing);
                wounds.Add((GoreSection)section, point, radius);
                SawWoundHere();
                if (!IsMonster && KillCam.Local != null)
                {
                    if (does != 2)
                    {
                        if (does != 1)
                        {
                            return;
                        }
                        if (punches < KillCam.Local.punchesToKill)
                        {
                            return;
                        }
                    }
                    DeadHere(point /* ? */);
                }
            }
        }
        else
        {
            NetworkBootstrap rig = NetworkBootstrap.Instance;
            if (!MonsterPlayer.IsMonster) Record((GoreSection)section, point, radius);
            if (rig != null && rig.tearing != null)
            {
                Dismemberment[] copies = rig.tearing.copies;
                if (copies != null)
                {
                    for (int i = 0; i < copies.Length; i++)
                    {
                        GillaWounds wounds = GillaWounds.On(copies[i]);
                        if (wounds != null)
                        {
                            wounds.Add((GoreSection)section, point, radius);
                        }
                    }
                }
            }
            if (!(KillCam.Local == null) && !MonsterPlayer.IsMonster)
            {
                if (does == 1)
                {
                    KillCam.Local.Punched();
                }
                else if (does == 2)
                {
                    KillCam.Local.Die(false);
                }
            }
        }
    }

    [Rpc(RpcSources.StateAuthority, RpcTargets.All)]
    public void RPC_Wound(byte section, Vector3 point, RpcInfo info = default)
    {
        if (!SaneWound(section, point) || !FromOwner(info)) return;
        if (Object != null && Object.HasStateAuthority /* ? */)
        {
            WoundHere(section, point);
            return;
        }
        if (!(tearing == null))
        {
            GillaWounds.On(tearing).AddSoon((GoreSection)section, point, true);
            SawWoundHere();
        }
    }

    private static void WoundHere(byte s, Vector3 point)
    {
        NetworkBootstrap rig = NetworkBootstrap.Instance;
        if (Local != null && !MonsterPlayer.IsMonster) Local.Record((GoreSection)s, point, -1f);
        if (!(rig == null))
        {
            if (!(rig.tearing == null))
            {
                Dismemberment[] copies = rig.tearing.copies;
                if (copies != null)
                {
                    for (int i = 0; i < copies.Length; i++)
                    {
                        GillaWounds wounds = GillaWounds.On(copies[i]);
                        if (!(wounds == null))
                        {
                            wounds.AddSoon((GoreSection)s, point, true);
                        }
                    }
                }
            }
        }
    }

    public static void WoundYou(byte s, Vector3 point)
    {
        if (Local != null && Local.Object != null && Local.Object.Runner && Local.Object.IsValid /* ? */)
        {
            Local.RPC_Wound(s, point);
            return;
        }
        WoundHere(s, point);
    }

    public static void Crushed(Vector3 at, Vector3 way)
    {
        if (Local != null && Local.Object != null && Local.Object.Runner && Local.Object.IsValid /* ? */)
        {
            Local.RPC_Crushed(at, way);
            return;
        }
        CrushGore(at, way);
    }

    [Rpc(RpcSources.All, RpcTargets.All)]
    public void RPC_Crushed(Vector3 at, Vector3 way, RpcInfo info = default)
    {
        if (!Sane(at) || !Sane(way)) return;
        if (!info.IsInvokeLocal && info.Source != Object.StateAuthority && !Near(info.Source, CrushReach)) return;
        if (!info.IsInvokeLocal && !InBudget(info.Source)) return;
        CrushGore(at, way);
    }

    [Rpc(RpcSources.StateAuthority, RpcTargets.All)]
    public void RPC_DoorPunch(byte door, byte hit, Vector3 at, Vector3 way, RpcInfo info = default)
    {
        if (!FromOwner(info, at, way)) return;
        GillaDoor d = GillaDoor.PunchedDoor(door);
        if (d != null)
        {
            d.Punched(hit, at, way);
        }
    }

    [Rpc(RpcSources.StateAuthority, RpcTargets.All)]
    public void RPC_HoldDoor(byte door, NetworkBool right, Vector3 pos, Quaternion rot, RpcInfo info = default)
    {
        if (!FromOwner(info, pos) || !Sane(rot)) return;
        GillaDoor d = GillaDoor.ModeDoor(door);
        if (d != null)
        {
            d.Hold(owner, right, pos, rot);
        }
    }

    [Rpc(RpcSources.StateAuthority, RpcTargets.All)]
    public void RPC_LetGoDoor(byte door, Vector3 at, Quaternion rot, Vector3 velocity, Vector3 spin, RpcInfo info = default)
    {
        if (!FromOwner(info, at, velocity) || !Sane(rot) || !Sane(spin)) return;
        velocity = Vector3.ClampMagnitude(velocity, 16f);
        GillaDoor d = GillaDoor.ModeDoor(door);
        if (d != null)
        {
            d.LetGo(at, rot, velocity, spin);
        }
    }

    [Rpc(RpcSources.StateAuthority, RpcTargets.All)]
    public void RPC_PlaceDoor(byte door, Vector3 at, Quaternion rot, RpcInfo info = default)
    {
        if (!FromOwner(info, at) || !Sane(rot)) return;
        GillaDoor d = GillaDoor.ModeDoor(door);
        if (d != null)
        {
            d.Rest(at, rot);
        }
    }

    [Rpc(RpcSources.All, RpcTargets.StateAuthority)]
    public void RPC_Squished(Vector3 at, Vector3 way, RpcInfo info = default)
    {
        if (!Sane(at) || !Sane(way)) return;
        if (!info.IsInvokeLocal && !Holds(info.Source) && !Harms(info.Source, CrushReach)) return;
        KillCam cam = KillCam.Local;
        if (!(cam == null))
        {
            if (!(cam.head == null))
            {
                if (!MonsterPlayer.IsMonster && 3f <= Time.time - squashedAt)
                {
                    squashedAt = Time.time;
                    Crushed(cam.head.position, way);
                    Vector3 from = cam.head.position + UnityEngine.Random.insideUnitSphere * 0.3f;
                    Vector3 dir = way * 2.5f + UnityEngine.Random.insideUnitSphere * 0.3f;
                    GillaBlast.CrushYou(from, dir);
                }
            }
        }
    }

    private static void CrushGore(Vector3 at, Vector3 way)
    {
        Dismemberment body = null;
        NetworkBootstrap rig = NetworkBootstrap.Instance;
        if (rig != null)
        {
            if (rig.tearing != null)
            {
                Dismemberment[] copies = rig.tearing.copies;
                if (copies == null || copies.Length == 0)
                {
                    body = null;
                }
                else
                {
                    body = copies[0];
                }
            }
        }
        if (body == null)
        {
            return;
        }
        Sfx.Play(body.tearSounds, at, 1f, 0.6f, 0.8f);
        Sfx.Play(body.tearSounds, at, 1f, 0.75f, 0.95f);
        Blood.Burst(at, way + Vector3.up * 0.35f, body.bloodMaterial, 1.4f);
        MethodInfo later = typeof(GillaWounds).GetMethod("Later", BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic); /* ? */
        later?.Invoke(null, new object[] { (Action)(() => CrushGore_b__293_0(at, way, body)) }); /* ? */
        later?.Invoke(null, new object[] { (Action)(() => CrushGoreLater1(at, way, body)) }); /* ? */
    }

    private static void CrushGoreLater1(Vector3 at, Vector3 way, Dismemberment body)
    {
        MethodInfo m = typeof(NetworkApe).GetMethod("CrushGore_b__293_1", BindingFlags.Static | BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic); /* ? */
        if (m == null)
        {
            return;
        }
        ParameterInfo[] ps = m.GetParameters();
        object[] args = new object[ps.Length];
        int vec = 0;
        for (int i = 0; i < ps.Length; i++)
        {
            Type t = ps[i].ParameterType;
            if (t == typeof(Vector3))
            {
                args[i] = vec++ == 0 ? at : way;
            }
            else if (typeof(Dismemberment).IsAssignableFrom(t))
            {
                args[i] = body;
            }
        }
        m.Invoke(m.IsStatic ? null : Local, args); /* ? */
    }
}
