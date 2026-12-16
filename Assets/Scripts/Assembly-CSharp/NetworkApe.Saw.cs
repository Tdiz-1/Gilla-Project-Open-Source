// ORIGINAL PROJECT ATTRIBUTION
// Please preserve the original developer credits and attribution.
// This project contains substantial restoration, development,
// optimization, and implementation work by the credited developer.
// Future modifications and contributions should retain existing
// attribution and acknowledge the original work.

// The shipped build's saws on players and bodies, door cuts, slices of pieces, pieces held and let go,
// and bodies fed to the recycler: the RPCs (all checked: real numbers, near enough, not too often) and,
// for the owner, which parts a saw took off and where (SawnParts, SawHead/ArmL/ArmR) so everyone shows
// the same cut, late joiners too.
//
// Not in this project yet (their RPCs are kept, checked and logged; the lead wires them when they come):
// GillaSaw.Bite / CutPart / WhenCut, GillaRip.Along, GillaCorpse.SawBite / SawThrough / DoorCut,
// GillaSlice.Apply / HoldIt / LetGo with PieceKey, GillaRecycler.Eat, RobotSaw.Bit. Without them a saw
// through a part still takes it off here (Dismemberment.Saw, along the cut), a saw through the body kills
// you cut along it (KillCam.CutByDoor, so your body comes from RPC_DoorCut), and a door cut leaves a body.
using System;
using Fusion;
using UnityEngine;

public partial class NetworkApe
{
    private const float SawReach = 4f;
    // KillCam.CutByDoor's door for a saw (no door: GillaDoor.ModeDoor finds none).
    private const byte SawDoor = 255;
    private const float SawBloodEvery = 0.15f;
    private float sawBloodAt;

    // The section's part (the head, an arm); false for the body itself (torso, legs).
    private static bool PartOfSection(GoreSection s, out ApePart part)
    {
        switch (s)
        {
            case GoreSection.Head: part = ApePart.Head; return true;
            case GoreSection.ArmL: part = ApePart.ArmL; return true;
            case GoreSection.ArmR: part = ApePart.ArmR; return true;
            default: part = ApePart.Head; return false;
        }
    }

    // A saw's cut from that player: real, not too often, from near enough.
    private bool SawOk(RpcInfo info, byte section, Vector3 normal, float off)
    {
        if (section > (byte)GoreSection.LegR || !Sane(normal) || !Real(off) || normal.sqrMagnitude < 1e-6f)
        {
            GillaNetGuard.Ignore(this, "a saw's cut that isn't one", 2);
            return false;
        }
        if (info.IsInvokeLocal) return true;
        if (GillaPeerCheck.Ignored(info)) return false;
        if (!MeshWithin(info.Source))
        {
            GillaNetGuard.Ignore(this, "saw cuts, too often", 2);
            return false;
        }
        if (info.Source == Object.StateAuthority) return true;
        return Harms(info.Source, SawReach);
    }

    // The saw's blade bites into them: a kerf on the section (slot: which of the saw's kerfs, 255 any free
    // one), the blade's normal and the kerf's box (middle and half its size, way the way the saw goes in),
    // in the body's space (GillaSaw.Bite: GillaWounds.Kerf), off the blade's offset along its normal.
    [Rpc(RpcSources.All, RpcTargets.All)]
    public void RPC_SawBite(byte section, byte slot, Vector3 normal, float off, Vector3 middle, Vector3 way, Vector3 half, RpcInfo info = default)
    {
        if (!SawOk(info, section, normal, off)) return;
        if (!SaneWound(section, middle) || !Sane(way) || !Sane(half)) return;
        if (half.sqrMagnitude > 1f) return;
        SawBogs(info.Source);
        int kerf = slot == byte.MaxValue ? -1 : slot;
        Vector3 n = normal.normalized;
        bool bleed = Time.time - sawBloodAt >= SawBloodEvery;
        if (bleed) sawBloodAt = Time.time;
        if (Object != null && Object.HasStateAuthority)
        {
            if (MonsterPlayer.IsMonster) return;
            NetworkBootstrap rig = NetworkBootstrap.Instance;
            if (rig == null || rig.tearing == null || rig.tearing.copies == null) return;
            Dismemberment[] copies = rig.tearing.copies;
            for (int i = 0; i < copies.Length; i++)
            {
                if (copies[i] == null) continue;
                GillaSaw.Bite(copies[i], (GoreSection)section, kerf, n, middle, way, half, bleed && copies[i].spawnPieces);
            }
            return;
        }
        if (tearing == null) return;
        GillaSaw.Bite(tearing, (GoreSection)section, kerf, n, middle, way, half, bleed);
    }

    // The copy of them that shows gore here: theirs, or your own rig's first.
    private Dismemberment BodyHereCopy()
    {
        if (Object == null || !Object.HasStateAuthority) return tearing;
        NetworkBootstrap rig = NetworkBootstrap.Instance;
        if (rig == null || rig.tearing == null || rig.tearing.copies == null) return null;
        Dismemberment[] copies = rig.tearing.copies;
        for (int i = 0; i < copies.Length; i++)
        {
            if (copies[i] != null && copies[i].spawnPieces) return copies[i];
        }
        return copies.Length > 0 ? copies[0] : null;
    }

    // The saw's gone through the section along its plane: the part comes off (cut there); through the
    // body, they die cut in two along it. The plane's in the body's own space (rest pose: dot(normal, p) ==
    // off, as GillaWounds.BodyPoint / BodyWay give them; gore overhaul, 2026-12): each headset cuts its copy
    // of the body where the saw met it on the saw's headset, wherever its copy of them is (a world plane
    // missed the part on a copy that lagged behind). A part sawn off before is sawn again (its stump).
    [Rpc(RpcSources.All, RpcTargets.All)]
    public void RPC_SawThrough(byte section, Vector3 normal, float off, RpcInfo info = default)
    {
        if (!SawOk(info, section, normal, off)) return;
        SawBogs(info.Source);
        Vector3 n = normal.normalized;
        float d = off / Mathf.Max(normal.magnitude, 1e-6f);
        GillaRip.Along along = GillaRip.Along.Across(n, d);
        ApePart part;
        bool isPart = PartOfSection((GoreSection)section, out part);
        if (Object != null && Object.HasStateAuthority)
        {
            if (MonsterPlayer.IsMonster) return;
            if (!isPart)
            {
                // the body's plane in the world by your own copy's middle (KillCam cuts the world's)
                Dismemberment mine = BodyHereCopy();
                GillaWounds mw = mine != null ? GillaWounds.On(mine) : null;
                Vector3 wn;
                float woff;
                if (mw == null || !mw.WorldPlane("spine", along, out wn, out woff)) return;
                SawnDeadHere(GillaRip.Along.Across(wn, woff));
                return;
            }
            NetworkBootstrap rig = NetworkBootstrap.Instance;
            if (rig == null || rig.tearing == null) return;
            sawnHereAt[(int)part] = Time.time;
            rig.tearing.MarkOff(part);   // that hand's out of use now, not once the cut's worked out
            GillaWounds.ThenAll(() =>
            {
                Dismemberment[] copies = rig.tearing.copies;
                if (copies == null) return;
                // once it's off every copy (each cut lands when it's worked out): dead (a head), and told
                int left = copies.Length + 1;
                Action one = () =>
                {
                    if (--left != 0) return;
                    if (part == ApePart.Head && KillCam.Local != null) KillCam.Local.Die(false);
                    SawnHere();
                };
                for (int i = 0; i < copies.Length; i++)
                {
                    PartOffAlong(copies[i], part, along, Fling(part), one);
                }
                one();
            });
            return;
        }
        if (!isPart) return;   // their body comes with RPC_DoorCut, from them
        sawnHereAt[(int)part] = Time.time;
        tornHere = (byte)(tornHere | TornBit(part));
        tornHereAt = Time.time;
        GillaWounds.ThenAll(() =>
        {
            if (this == null || tearing == null) return;
            PartOffAlong(tearing, part, along, Fling(part));
        });
    }

    // A part off a copy sawn along a plane in the body's own space (RPC_SawThrough's): each copy cuts it
    // where that is on it. A copy with no wounds to cut with: off at its joint, as a saw with no plane.
    // then: run once it's off (or couldn't be).
    private static void PartOffAlong(Dismemberment copy, ApePart part, GillaRip.Along along, Vector3 fling, Action then = null)
    {
        if (copy == null || GillaWounds.On(copy) == null)
        {
            PartOff(copy, part, true, Vector4.zero, fling, then);
            return;
        }
        // (a part torn off whole isn't cut; one with a cut on its way waits for it: CutPart)
        GillaSaw.CutPart(copy, part, along, fling, then);
    }

    // The saw that player runs bogs down in flesh (RobotSaw.Bit: its motor's cut sound).
    internal static void SawBogs(PlayerRef from)
    {
        if (from.IsNone) return;
        NetworkApe local = Local;
        if (local != null && local.Live && from == local.Runner.LocalPlayer)
        {
            NetworkBootstrap rig = NetworkBootstrap.Instance;
            if (rig != null) BogUnder(rig.transform);
            return;
        }
        SawBogs(Find(from));
    }

    private static void SawBogs(NetworkApe robot)
    {
        if (robot == null) return;
        BogUnder(robot.transform);
    }

    private static void BogUnder(Transform root)
    {
        if (root == null) return;
        RobotSaw saw = root.GetComponentInChildren<RobotSaw>(false);
        if (saw != null) saw.Bit();
    }

    // A part comes off a copy: sawn along the plane (world: xyz the normal, w the offset), or torn. A saw's
    // cut is worked out on a worker thread and the part comes off once it's done (a frame or two later):
    // it's never waited on here, which held the whole game still. then: run once it's off.
    public static void PartOff(Dismemberment tearing, ApePart part, bool sawn, Vector4 plane, Vector3 fling, Action then = null)
    {
        try
        {
            then = PartOffNow(tearing, part, sawn, plane, fling, then);
        }
        finally
        {
            if (then != null) then();
        }
    }

    // PartOff's work; gives back then if it's to run now (null when the cut has it, for when it lands).
    private static Action PartOffNow(Dismemberment tearing, ApePart part, bool sawn, Vector4 plane, Vector3 fling, Action then)
    {
        if (tearing == null) return then;
        Vector3 n = new Vector3(plane.x, plane.y, plane.z);
        if (sawn && n.sqrMagnitude > 0.25f && Real(plane.w))
        {
            n.Normalize();
            // the saw's slots in it close: it's through (as GillaSaw.CutPart)
            GillaWounds w = tearing.GetComponent<GillaWounds>();
            if (w != null)
            {
                foreach (int slot in new System.Collections.Generic.List<int>(w.OpenKerfs()))
                {
                    w.EndKerf(slot);
                }
            }
            Dismemberment.Part p = tearing.Find(part);
            Vector3 joint = p != null && p.joint != null ? p.joint.position : tearing.transform.position;
            Vector3 at = joint - n * (Vector3.Dot(n, joint) - plane.w);
            // the cut must cross the part: never further than an arm from its joint
            float most = 0.6f * Mathf.Max(0.2f, tearing.transform.lossyScale.y);
            if ((at - joint).sqrMagnitude > most * most) at = joint;
            GillaRip.Along along;
            if (tearing.AlongOf(part, at, n, out along))
            {
                GillaSaw.CutPart(tearing, part, along, fling, then);
                return null;
            }
            tearing.Saw(part, at, n, fling);
            return then;
        }
        if (tearing.IsTorn(part) || GillaSaw.CutOnTheWay(tearing, part)) return then;
        if (sawn)
        {
            GillaSaw.CutPart(tearing, part, fling);
            return then;
        }
        tearing.Tear(part, fling);
        return then;
    }

    // ---- the owner's sawn parts, in its state (head space, so it holds as they move) -----------------
    private void SawnHere()
    {
        if (!Live || !Object.HasStateAuthority) return;
        NetworkBootstrap rig = NetworkBootstrap.Instance;
        if (rig == null || rig.tearing == null) return;
        SendSawn(rig.tearing.copies);
    }

    private void SendSawn(Dismemberment[] copies)
    {
        if (copies == null || copies.Length == 0) return;
        Dismemberment copy = null;
        for (int i = 0; i < copies.Length && copy == null; i++)
        {
            if (copies[i] != null && copies[i].spawnPieces) copy = copies[i];
        }
        if (copy == null) copy = copies[0];
        if (copy == null) return;
        Transform from = head;
        NetworkBootstrap rig = NetworkBootstrap.Instance;
        if (rig != null && rig.head != null) from = rig.head;
        int mask = 0;
        for (int p = 0; p <= (int)ApePart.ArmR; p++)
        {
            ApePart part = (ApePart)p;
            Vector4 world;
            if (!copy.IsSawn(part) || !copy.SawPlaneOf(part, out world)) continue;
            Vector4 local = ToHead(world, from, SaneSize(MonsterPlayer.ApeSize));
            mask |= TornBit(part);
            if (part == ApePart.Head) { if (!Alike(SawHead, local)) SawHead = local; }
            else if (part == ApePart.ArmL) { if (!Alike(SawArmL, local)) SawArmL = local; }
            else if (!Alike(SawArmR, local)) SawArmR = local;
        }
        if (SawnParts != (byte)mask) SawnParts = (byte)mask;
    }

    // The cut the owner said for the part, in the world here (zero: none).
    private Vector4 SawPlaneOf(ApePart part)
    {
        if (!Live || (Sawn & TornBit(part)) == 0) return Vector4.zero;
        Vector4 local = part == ApePart.Head ? SawHead : part == ApePart.ArmL ? SawArmL : SawArmR;
        return FromHead(local, head, SizeNow);
    }

    // Near enough the same cut not to send it again (the body sways under the head a little).
    private static bool Alike(Vector4 a, Vector4 b)
    {
        Vector3 na = new Vector3(a.x, a.y, a.z);
        Vector3 nb = new Vector3(b.x, b.y, b.z);
        return Vector3.Dot(na, nb) > 0.998f && Mathf.Abs(a.w - b.w) < 0.01f;
    }

    private static Vector4 ToHead(Vector4 world, Transform h, float size)
    {
        if (h == null) return world;
        Quaternion back = Quaternion.Inverse(h.rotation);
        Vector3 n = new Vector3(world.x, world.y, world.z);
        Vector3 p = n * world.w;
        Vector3 ln = back * n;
        Vector3 lp = back * (p - h.position);
        return new Vector4(ln.x, ln.y, ln.z, Vector3.Dot(ln, lp) / Mathf.Max(size, 0.05f));
    }

    private static Vector4 FromHead(Vector4 local, Transform h, float size)
    {
        Vector3 ln = new Vector3(local.x, local.y, local.z);
        if (ln.sqrMagnitude < 0.25f || !Real(local.w)) return Vector4.zero;
        if (h == null) return local;
        ln.Normalize();
        Vector3 n = h.rotation * ln;
        Vector3 p = h.position + h.rotation * (ln * local.w * size);
        return new Vector4(n.x, n.y, n.z, Vector3.Dot(n, p));
    }

    // Remote: a part shown off as the owner says it came off: sawn along their cut, gone to bits, or torn.
    private void OffHere(ApePart part)
    {
        if (tearing == null || tearing.IsTorn(part)) return;
        if (IsBroken(part))
        {
            BreakOn(tearing, part, owner);
            return;
        }
        Vector4 plane = SawPlaneOf(part);
        bool sawn = plane != Vector4.zero;
        PartOff(tearing, part, sawn, plane, Fling(part));
    }

    // ---- bodies -------------------------------------------------------------------------------------------
    // This ape's owner sawed a body: a bite into its section, or through it.
    [Rpc(RpcSources.StateAuthority, RpcTargets.All)]
    public void RPC_SawCorpse(int corpse, byte section, byte slot, Vector3 normal, float off, Vector3 middle, Vector3 way, Vector3 half, NetworkBool through, RpcInfo info = default)
    {
        if (!FromOwner(info) || !SawOk(info, section, normal, off)) return;
        if (!SaneWound(section, middle) || !Sane(way) || !Sane(half)) return;
        if (!info.IsInvokeLocal && !MayHandleBody(corpse)) return;
        SawBogs(Owner);
        GillaCorpse c = GillaCorpse.Find(corpse);
        if (c == null) return;
        // The blade's plane (sent in the world) laid in the body's own space, as its kerfs and cuts are.
        GillaRip.Along along = c.SawAlong((GoreSection)section, normal, off, middle);
        if (through)
        {
            GillaCorpse.SawThrough(corpse, (GoreSection)section, along);
            return;
        }
        bool bleed = Time.time - sawBloodAt >= SawBloodEvery;
        if (bleed) sawBloodAt = Time.time;
        GillaCorpse.SawBite(corpse, (GoreSection)section, slot == byte.MaxValue ? -1 : slot, along, middle, way, half, bleed);
    }

    // This ape's owner sliced a piece (a part, a half; kind, id, part, path name it) on its frame's bone.
    [Rpc(RpcSources.StateAuthority, RpcTargets.All)]
    public void RPC_SawSlice(byte kind, int id, byte part, int path, byte frame, Vector3 point, Vector3 normal, RpcInfo info = default)
    {
        if (!FromOwner(info, point, normal)) return;
        if (!info.IsInvokeLocal && !MeshWithin(info.Source)) return;
        if (point.sqrMagnitude > 16f || normal.sqrMagnitude < 1e-6f) return;   // the frame's space: on the piece
        SawBogs(Owner);
        // The saw's own headset cut it already (GillaSawHits sends this once its slice is made), and RPCs are
        // invoked on the caller too: the piece cut is still about till the frame's end (Destroy), so it was found
        // by its key and cut a second time here, two of each half lying in each other on the sawing player's
        // headset, pushing each other apart.
        if (info.IsInvokeLocal) return;
        Vector3 near = HandOf(true) != null ? HandOf(true).position : (head != null ? head.position : transform.position);
        GillaSlice.Apply(new PieceKey(kind, id, part, path), frame, point, normal, near, 2.5f * Mathf.Max(1f, SizeNow));
    }

    // A piece (sliced off a body) in this ape's owner's hand.
    [Rpc(RpcSources.StateAuthority, RpcTargets.All)]
    public void RPC_HoldPiece(byte kind, int id, byte part, int path, NetworkBool right, Vector3 pos, Quaternion rot, RpcInfo info = default)
    {
        if (!FromOwner(info, pos) || !Sane(rot)) return;
        if (!info.IsInvokeLocal && !MayHoldBody(id)) return;
        if (info.IsInvokeLocal && Object != null && Object.HasStateAuthority) return;   // yours is in your hand already
        GillaSlice.HoldIt(Owner, right, new PieceKey(kind, id, part, path), pos, rot);
    }

    [Rpc(RpcSources.StateAuthority, RpcTargets.All)]
    public void RPC_LetGoPiece(NetworkBool right, Vector3 at, Quaternion rot, Vector3 velocity, Vector3 spin, RpcInfo info = default)
    {
        if (!FromOwner(info, at, velocity) || !Sane(rot) || !Sane(spin)) return;
        if (info.IsInvokeLocal && Object != null && Object.HasStateAuthority) return;   // you let go of yours already
        GillaSlice.LetGo(Owner, right, at, rot, Vector3.ClampMagnitude(velocity, 16f), spin);
    }

    // This ape's owner fed a body (or a part of one) to a recycler (GillaRecycler.Number(recycler)).
    [Rpc(RpcSources.StateAuthority, RpcTargets.All)]
    public void RPC_RecycleCorpse(int corpse, byte part, byte recycler, RpcInfo info = default)
    {
        if (!FromOwner(info)) return;
        if (recycler == GillaSandboxShredder.Code)
        {
            // the sandbox's shredder (it eats only a body that's at it here)
            if (part < GillaCorpse.Parts && GillaSandboxShredder.Instance != null) GillaSandboxShredder.Instance.Told(corpse, part);
            return;
        }
        GillaRecycler r = GillaRecycler.Number(recycler);
        if (r == null) return;
        if (!info.IsInvokeLocal && !MayHandleBody(corpse)) return;
        if (part >= GillaCorpse.Parts) return;
        r.Eat(corpse, part);   // it's taken once (a copy already eating it ignores it)
    }

    // ---- chunks (Crush's fist) --------------------------------------------------------------------------
    // The owner died broken into chunks where the fist landed (at, going push): their body's made and
    // broken there (GillaChunks), on every headset alike (seed); their own copy hidden.
    [Rpc(RpcSources.StateAuthority, RpcTargets.All)]
    public void RPC_Chunked(byte torn, byte seed, Vector3 at, Vector3 push, RpcInfo info = default)
    {
        if (!Sane(at) || !Sane(push)) return;
        if (!BodyNotTooSoon(info)) return;
        if (Time.time - rippedAt < 3f || Time.time - bodyHereAt < 3f) return;
        push = Vector3.ClampMagnitude(push, 14f);
        GillaWounds.ThenAll(() => ChunkedNow(torn, seed, at, push));
    }

    private void ChunkedNow(byte torn, byte seed, Vector3 at, Vector3 push)
    {
        if (this == null || Object == null) return;
        bodyHereAt = Time.time;
        GillaCorpse c = BodyHere(torn, Vector3.zero, false);
        // knocked down just before (a punch as the fist swung): the body's made as it lay (above), and the limp
        // let go of, as BodyNow does, so nothing's left driving the hidden copy or lying about unseen
        if (limp != null && limp.IsDown) limp.End(false);
        // burst into its parts there and then, broken into chunks as they fly (GillaChunks)
        if (c != null) GillaChunks.BreakBody(c, at, push, seed);
        if (Object.HasStateAuthority)
        {
            if (KillCam.Local != null) KillCam.Local.HideBody();
            return;
        }
        if (ape == null) return;
        hiddenTill = Time.time + 1.5f;
        ape.SetActive(false);
    }

    // This ape's owner broke a body into chunks with Crush's fist.
    [Rpc(RpcSources.StateAuthority, RpcTargets.All)]
    public void RPC_ChunkCorpse(int corpse, Vector3 at, Vector3 push, byte seed, RpcInfo info = default)
    {
        if (!FromOwner(info, at, push)) return;
        if (!info.IsInvokeLocal && !MayHandleBody(corpse)) return;
        GillaCorpse c = GillaCorpse.Find(corpse);
        if (c == null) return;
        GillaChunks.BreakBody(c, at, Vector3.ClampMagnitude(push, 14f), seed);
    }

    // This ape's owner hit a chunk (a loose piece: kind, id, part, path name it) with Crush's fist: smaller.
    [Rpc(RpcSources.StateAuthority, RpcTargets.All)]
    public void RPC_ChunkPiece(byte kind, int id, byte part, int path, Vector3 at, Vector3 push, byte seed, RpcInfo info = default)
    {
        if (!FromOwner(info, at, push)) return;
        if (!info.IsInvokeLocal && !MeshWithin(info.Source)) return;
        GillaPieceId p = GillaSlice.Find(new PieceKey(kind, id, part, path));
        if (p == null) p = GillaSlice.NearestFree(at, 0.4f);
        if (p == null) return;
        push = Vector3.ClampMagnitude(push, 14f);
        // as small as they go (or just made): knocked where it was hit instead (gore overhaul)
        if (!GillaChunks.BreakPiece(p, at, push, seed)) GillaChunks.Knock(p, at, push);
    }

    // ---- door cuts -----------------------------------------------------------------------------------------
    // The owner died cut in two along a plane (a door slab, a saw): their body is made cut there. door is the
    // door's GillaDoor.Code (GillaDoor.Number finds it; SawDoor: a saw, no door).
    [Rpc(RpcSources.StateAuthority, RpcTargets.All)]
    public void RPC_DoorCut(byte torn, byte seed, Vector3 normal, float off, byte door, RpcInfo info = default)
    {
        if (!Sane(normal) || !Real(off)) return;
        if (!BodyNotTooSoon(info)) return;
        if (Time.time - rippedAt < 3f || Time.time - bodyHereAt < 3f) return;
        GillaWounds.ThenAll(() => DoorCutNow(torn, seed, normal, off, door));
    }

    private void DoorCutNow(byte torn, byte seed, Vector3 normal, float off, byte door)
    {
        if (this == null || Object == null) return;
        Vector3 n = normal.sqrMagnitude > 1e-8f ? normal.normalized : Vector3.up;
        bodyHereAt = Time.time;
        GillaCorpse c = BodyHere(torn, n * 0.5f, false);
        // The body's cut in two along the plane (GillaDoorCut: its halves made as the slab comes down,
        // bleeding there), the plane's normal toward the door's side of it.
        GillaDoor by = door != SawDoor ? GillaDoor.Number(door) : null;
        float cutOff = off;
        if (by != null && Vector3.Dot(n, by.transform.position) < cutOff)
        {
            n = -n;
            cutOff = -cutOff;
        }
        if (c != null)
        {
            if (by != null)
            {
                int body = c.Id;
                GillaWounds.Later(() => GillaCorpse.RipSoon(body, seed));   // a door: torn in two, as dynamite tears a body
            }
            else
            {
                GillaCorpse.DoorCut(c.Id, seed, GillaRip.Along.Across(n, cutOff), door);
            }
        }
        if (Object.HasStateAuthority)
        {
            if (KillCam.Local != null) KillCam.Local.HideBody();
            return;
        }
        if (ape == null) return;
        hiddenTill = Time.time + 1.5f;
        ape.SetActive(false);
    }
}
