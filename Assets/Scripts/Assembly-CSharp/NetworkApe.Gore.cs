// ORIGINAL PROJECT ATTRIBUTION
// Please preserve the original developer credits and attribution.
// This project contains substantial restoration, development,
// optimization, and implementation work by the credited developer.
// Future modifications and contributions should retain existing
// attribution and acknowledge the original work.

// The shipped build's gore on players, beyond the older version's punches and tears: parts that go to
// bits (Broken), a monster's bite, crushes on a section, hits on bodies, and the owner's wounds and
// splashes kept in its networked state so everyone (late joiners too) sees the same body.
using System;
using Fusion;
using UnityEngine;

public partial class NetworkApe
{
    // A punch on them reaches this far (m, before lag and size); a crush or a blast's break further.
    private const float PunchReach = 1.6f;
    private const float CrushReach = 3.5f;
    private const float BiteReach = 2.5f;
    // A wound the networked list has and this copy hasn't had by RPC for this long is put on (s).
    private const float ReconcileWait = 1f;
    private const float SplashLookEvery = 0.25f;

    // ---- the owner's wounds, in its state ------------------------------------------------------------
    // w: the section (whole part), and the radius as a fraction over a half (no fraction: the default).
    private static float WoundCode(GoreSection s, float radius)
    {
        float w = (float)(int)s;
        if (radius > 0f) w += 0.5f + Mathf.Min(radius, 0.45f);
        return w;
    }

    private static void WoundOf(Vector4 v, out byte section, out Vector3 point, out float radius)
    {
        float w = Real(v.w) ? Mathf.Max(0f, v.w) : 0f;
        int s = Mathf.FloorToInt(w);
        float f = w - s;
        section = (byte)Mathf.Clamp(s, 0, 255);
        point = new Vector3(v.x, v.y, v.z);
        radius = f < 0.25f ? -1f : f - 0.5f;
    }

    // A wound on the owner's own body, kept for everyone (the newest WoundsKept).
    private void Record(GoreSection s, Vector3 point, float radius)
    {
        if (!Live || !Object.HasStateAuthority) return;
        if (!OnBody((byte)s, point)) return;
        int made = WoundsMade;
        Wounds.Set(((made % WoundsKept) + WoundsKept) % WoundsKept, new Vector4(point.x, point.y, point.z, WoundCode(s, radius)));
        WoundsMade = made + 1;
    }

    // The owner's body is whole again (a respawn): its wounds and splashes go for everyone.
    private void Healed()
    {
        if (!Live || !Object.HasStateAuthority) return;
        healedHereAt = Time.time;
        WoundsMade = 0;
        WoundsCleared = WoundsCleared + 1;
        WashedYou();
    }

    // What's splashed on you (GillaSplatter's body splat: Thrown or Landed), kept for everyone.
    public static void SplashedYou(Vector4 v)
    {
        NetworkApe you = Local;
        if (you == null || !you.Live || !you.Object.HasStateAuthority) return;
        if (!Real(v)) return;
        int made = you.SplashesMade;
        you.Splashes.Set(((made % SplashesKept) + SplashesKept) % SplashesKept, v);
        you.SplashesMade = made + 1;
    }

    // You've been washed (a respawn): nothing splashed on you any more.
    public static void WashedYou()
    {
        NetworkApe you = Local;
        if (you == null || !you.Live || !you.Object.HasStateAuthority) return;
        if (you.SplashesMade == 0) return;
        you.SplashesMade = 0;
    }

    // Remote: the splashes the owner has that this copy doesn't (and a wash when they've gone).
    private void Splashed()
    {
        if (tearing == null) return;
        float now = Time.time;
        if (now < splashLookAt) return;
        splashLookAt = now + SplashLookEvery;
        int made = SplashesMade;
        if (made < splashesSeen)
        {
            splashesSeen = 0;
            GillaBloodied.On(tearing).Clear();
        }
        if (made <= splashesSeen) return;
        int from = Mathf.Max(splashesSeen, made - SplashesKept);
        for (int i = from; i < made; i++)
        {
            ThrowAgain(tearing, Splashes[i % SplashesKept]);
        }
        splashesSeen = made;
    }

    // One of the owner's splashes on this copy: xyz where, in the body's own space; w > 0 a splash of
    // that strength from there, w < 0 a stain of radius -w there. (GillaSplatter.ThrowAgain in the shipped
    // build, which isn't in this project yet.)
    private static void ThrowAgain(Dismemberment copy, Vector4 v)
    {
        if (copy == null || !Real(v)) return;
        Vector3 local = new Vector3(v.x, v.y, v.z);
        if (local.sqrMagnitude > 9f) return;
        Vector3 at = copy.transform.TransformPoint(local);
        GillaBloodied b = GillaBloodied.On(copy);
        if (b == null) return;
        if (v.w > 0f)
        {
            float strength = Mathf.Min(v.w, 4f);
            b.Splash(at, 0.25f + 0.2f * strength, strength);
        }
        else if (v.w < 0f)
        {
            b.Hit(at, Mathf.Min(-v.w, 0.4f), GillaSplatter.Stuff.Blood);
        }
    }

    // Remote: a heal, and the wounds the owner has that this copy didn't get by RPC (a late joiner's
    // first look, or an RPC that went missing).
    private void Reconcile()
    {
        if (tearing == null) return;
        float now = Time.time;
        int cleared = WoundsCleared;
        if (cleared != clearsSeen)
        {
            clearsSeen = cleared;
            woundsSeen = 0;
            if (now - clearedHereAt > 0.5f)
            {
                clearedHereAt = now;
                GillaWounds.On(tearing).Clear();
            }
        }
        int made = WoundsMade;
        if (made < woundsSeen)
        {
            woundsSeen = made;
        }
        if (made <= woundsSeen)
        {
            reconcileAt = 0f;
            return;
        }
        if (reconcileAt <= 0f)
        {
            reconcileAt = now + ReconcileWait;
            return;
        }
        if (now < reconcileAt) return;
        reconcileAt = 0f;
        GillaWounds w = GillaWounds.On(tearing);
        int from = Mathf.Max(woundsSeen, made - WoundsKept);
        for (int i = from; i < made; i++)
        {
            byte s;
            Vector3 point;
            float radius;
            WoundOf(Wounds[i % WoundsKept], out s, out point, out radius);
            if (!SaneWound(s, point)) continue;
            w.Add((GoreSection)s, point, radius);
        }
        woundsSeen = made;
    }

    // A wound this copy put on them from an RPC: the owner keeps the same one in its list.
    private void SawWoundHere()
    {
        woundsSeen++;
    }

    public static void WoundYou(GoreSection s, Vector3 point)
    {
        WoundYou((byte)s, point);
    }

    private static void WoundHere(GoreSection s, Vector3 point)
    {
        WoundHere((byte)s, point);
    }

    // ---- parts to bits ---------------------------------------------------------------------------------
    // The owner's parts that came off in gore (Dismemberment's burst parts), as Torn's bits.
    private static byte BrokenMask(Dismemberment d)
    {
        if (d == null || d.parts == null) return 0;
        int mask = 0;
        for (int i = 0; i < d.parts.Length; i++)
        {
            Dismemberment.Part p = d.parts[i];
            if (p != null && p.torn && p.burst) mask |= TornBit(p.id);
        }
        return (byte)mask;
    }

    // The part goes to bits: chunks of it thrown, no whole piece (a blast, a crush).
    [Rpc(RpcSources.All, RpcTargets.All)]
    public void RPC_Break(byte part, RpcInfo info = default)
    {
        if (!IsPart(part)) return;
        if (!info.IsInvokeLocal && !Harms(info.Source, CrushReach)) return;
        ApePart which = (ApePart)part;
        if (Object != null && Object.HasStateAuthority)
        {
            if (MonsterPlayer.IsMonster) return;
            NetworkBootstrap rig = NetworkBootstrap.Instance;
            if (rig == null || rig.tearing == null || rig.tearing.copies == null) return;
            GillaWounds.ThenAll(() =>
            {
                Dismemberment[] copies = rig.tearing.copies;
                if (copies == null) return;
                for (int i = 0; i < copies.Length; i++)
                {
                    BreakOn(copies[i], which, owner);
                }
                if (which == ApePart.Head && KillCam.Local != null) KillCam.Local.Die(false);
            });
            return;
        }
        brokenHere = (byte)(brokenHere | TornBit(which));
        brokenHereAt = Time.time;
        tornHere = (byte)(tornHere | TornBit(which));
        tornHereAt = Time.time;
        GillaWounds.ThenAll(() =>
        {
            if (this == null || tearing == null) return;
            BreakOn(tearing, which, owner);
        });
    }

    private void BreakOn(Dismemberment copy, ApePart part, int seedOf)
    {
        if (copy == null || copy.IsTorn(part)) return;
        Dismemberment.Part p = copy.Find(part);
        Vector3 at = p != null && p.joint != null ? p.joint.position : copy.transform.position;
        copy.Shatter(part, at - Vector3.up * 0.1f, Fling(part), seedOf * 7 + (int)part);
    }

    // ---- a monster's bite -------------------------------------------------------------------------
    // A monster has bitten their head off.
    [Rpc(RpcSources.All, RpcTargets.All)]
    public void RPC_Bitten(RpcInfo info = default)
    {
        if (!info.IsInvokeLocal)
        {
            NetworkApe by = Find(info.Source);
            if (by != null && by != this && !by.IsMonster)
            {
                GillaNetGuard.Ignore(this, "a bite from someone who's no monster", 2);
                return;
            }
            if (!Holds(info.Source) && !Harms(info.Source, BiteReach)) return;
        }
        Vector3 at = head != null ? head.position : transform.position;
        BiteRipSound(at);
        if (Object != null && Object.HasStateAuthority)
        {
            if (MonsterPlayer.IsMonster) return;
            NetworkBootstrap rig = NetworkBootstrap.Instance;
            GillaWounds.ThenAll(() =>
            {
                KillCam cam = KillCam.Local;
                if (cam == null) return;
                if (cam.Busy) cam.Bite();
                else cam.Die(true);
                if (rig != null && rig.tearing != null) rig.tearing.Tear(ApePart.Head);
            });
            return;
        }
        GillaWounds.ThenAll(() =>
        {
            if (this == null) return;
            TearHere(ApePart.Head, true);
        });
    }

    // The wet rip of a head coming off in teeth.
    public static void BiteRipSound(Vector3 at)
    {
        AudioClip[] clips = null;
        NetworkBootstrap rig = NetworkBootstrap.Instance;
        if (rig != null && rig.tearing != null && rig.tearing.copies != null)
        {
            Dismemberment[] copies = rig.tearing.copies;
            for (int i = 0; i < copies.Length && clips == null; i++)
            {
                if (copies[i] != null && copies[i].tearSounds != null && copies[i].tearSounds.Length > 0) clips = copies[i].tearSounds;
            }
        }
        if (clips != null) Sfx.Play(clips, at, 1f, 0.7f, 0.85f);
        GillaPull.WetSnap(at);
    }

    private void TearHere(ApePart part, bool dropped)
    {
        if (tearing == null) return;
        if (tearing.IsTorn(part)) return;
        tornHere = (byte)(tornHere | TornBit(part));
        tornHereAt = Time.time;
        tearing.Tear(part, dropped ? Dropped : Fling(part));
    }

    // ---- crushes ---------------------------------------------------------------------------------------
    // Smashed by Crush's fist (the user, 2026-11-30: "crush when you hit them once it should explode them like
    // the dynamite does into multiple pieces"): on their own headset they die blown apart, as a stick of
    // dynamite going off on them does (GillaBlast.CrushYou), flung the way the fist was going.
    [Rpc(RpcSources.All, RpcTargets.StateAuthority)]
    public void RPC_Smashed(Vector3 from, Vector3 velocity, RpcInfo info = default)
    {
        if (!Sane(from) || !Sane(velocity)) return;
        if (!info.IsInvokeLocal && !Harms(info.Source, CrushReach)) return;
        if (Object == null || !Object.HasStateAuthority || MonsterPlayer.IsMonster) return;
        // Crush's fist: you're broken into chunks where it landed, not blown apart and thrown
        if (KillCam.Local != null)
        {
            KillCam.Local.ChunkedBy(from, Vector3.ClampMagnitude(velocity, 14f));
            return;
        }
        GillaBlast.SmashYou(from, Vector3.ClampMagnitude(velocity, 14f));
    }

    // A crush on a section of them (a door, a slab, a monster's stamp): way is the way it was pushed.
    [Rpc(RpcSources.All, RpcTargets.All)]
    public void RPC_Crushed(byte section, Vector3 point, Vector3 way, RpcInfo info = default)
    {
        if (!SaneWound(section, point) || !Sane(way)) return;
        if (!info.IsInvokeLocal && !Harms(info.Source, CrushReach)) return;
        Crushed((GoreSection)section, point, way);
    }

    private void Crushed(GoreSection section, Vector3 point, Vector3 way)
    {
        if (Object != null && Object.HasStateAuthority)
        {
            if (MonsterPlayer.IsMonster) return;
            NetworkBootstrap rig = NetworkBootstrap.Instance;
            if (rig == null || rig.tearing == null || rig.tearing.copies == null) return;
            GillaWounds.ThenAll(() =>
            {
                Dismemberment[] copies = rig.tearing.copies;
                if (copies == null) return;
                for (int i = 0; i < copies.Length; i++)
                {
                    GillaWounds w = GillaWounds.On(copies[i]);
                    if (w != null) CrushOn(w, copies[i], section, point, way);
                }
                Record(section, point, CrushRadius(section));
            });
            return;
        }
        if (tearing == null) return;
        SawWoundHere();
        GillaWounds.ThenAll(() =>
        {
            if (this == null || tearing == null) return;
            CrushOn(GillaWounds.On(tearing), tearing, section, point, way);
        });
    }

    private static float CrushRadius(GoreSection s)
    {
        return s == GoreSection.Head ? 0.055f : 0.07f;
    }

    // A crush: the skin dented in where it landed (GillaWounds.Crush: its thud, blood and splatter on the copy
    // that shows them, a head or an arm burst when it's crushed enough), and a wide crater there. A body that
    // can't be dented (none of its skins can) gets the crater with blood pushed out the way it went.
    private static void CrushOn(GillaWounds w, Dismemberment copy, GoreSection section, Vector3 point, Vector3 way)
    {
        if (w == null) return;
        Vector3 landed = w.Crush(section, point, way);
        w.Add(section, landed, CrushRadius(section));
        if (landed != point) return;   // dented: its blood is GillaWounds.Crush's
        if (copy == null || !copy.spawnPieces || copy.bloodMaterial == null) return;
        Vector3 at = w.WorldOn(section, point);
        Vector3 dir = way.sqrMagnitude > 1e-6f ? way.normalized : Vector3.up;
        Blood.Burst(at, dir + Vector3.up * 0.35f, copy.bloodMaterial, 0.9f);
    }

    // ---- bodies --------------------------------------------------------------------------------------------
    // This ape's owner punched a body (GillaCorpse.PunchBite in the shipped build: a punch's wound on it).
    [Rpc(RpcSources.StateAuthority, RpcTargets.All)]
    public void RPC_PunchCorpse(int corpse, byte section, Vector3 point, RpcInfo info = default)
    {
        if (!FromOwner(info) || !SaneWound(section, point)) return;
        if (!info.IsInvokeLocal && (!InBudget(info.Source) || !MayHandleBody(corpse))) return;
        if (GillaCorpse.Find(corpse) == null) return;
        GillaCorpse.PunchBite(corpse, (GoreSection)section, point);
    }

    // This ape's owner crushed a body (GillaCorpse.Crush in the shipped build).
    [Rpc(RpcSources.StateAuthority, RpcTargets.All)]
    public void RPC_CrushCorpse(int corpse, byte section, Vector3 point, Vector3 way, RpcInfo info = default)
    {
        if (!FromOwner(info, way) || !SaneWound(section, point)) return;
        if (!info.IsInvokeLocal && (!InBudget(info.Source) || !MayHandleBody(corpse))) return;
        if (GillaCorpse.Find(corpse) == null) return;
        GillaCorpse.Crush(corpse, (GoreSection)section, point, way);
    }

    // The blood every ape bleeds (the rig's, or any ape's here).
    private static Material BloodLook()
    {
        NetworkBootstrap rig = NetworkBootstrap.Instance;
        if (rig != null && rig.tearing != null && rig.tearing.copies != null)
        {
            Dismemberment[] copies = rig.tearing.copies;
            for (int i = 0; i < copies.Length; i++)
            {
                if (copies[i] != null && copies[i].bloodMaterial != null) return copies[i].bloodMaterial;
            }
        }
        for (int i = 0; i < All.Count; i++)
        {
            NetworkApe a = All[i];
            if (a != null && a.tearing != null && a.tearing.bloodMaterial != null) return a.tearing.bloodMaterial;
        }
        return null;
    }
}
