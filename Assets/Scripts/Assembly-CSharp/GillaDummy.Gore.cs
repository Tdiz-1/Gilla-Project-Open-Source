// ORIGINAL PROJECT ATTRIBUTION
// Please preserve the original developer credits and attribution.
// This project contains substantial restoration, development,
// optimization, and implementation work by the credited developer.
// Future modifications and contributions should retain existing
// attribution and acknowledge the original work.

// GillaDummy's later gore (the shipped build's, rebuilt from its metadata): shoves, a monster's bite, a
// saw's bites and cuts, crushes and door cuts, each for everyone by the dummy's own RPC (offline, here).
//   SawBite / SawThrough: the blade's plane (along) and the slot (middle, way, half) are in the body's own
//   space, as GillaSaw.Bite and GillaWounds.Kerf have them; SawThrough's plane is turned into the world by
//   the section's bone (GillaWounds.SawBone / WorldWay / WorldPoint) where it's cut.
//   CutByDoor: the plane's in the world (normal, off: dot(normal, p) == off); door is GillaDoor.Code (255:
//   a saw's, no door).
using UnityEngine;
using Fusion;

public partial class GillaDummy : NetworkBehaviour
{
    private const byte SawDoor = 255;
    private const float SawBleedEvery = 0.15f;
    private const float MostShove = 10f;
    private float sawBledAt = -10f;

    // ---- shoves ----------------------------------------------------------------------------------------
    // Knocked: its owner moves it so (offline, here).
    public void Shove(Vector3 velocity)
    {
        if (!Real(velocity) || mode != Mode.Standing)
        {
            return;
        }
        velocity = Vector3.ClampMagnitude(velocity, MostShove);
        if (!Live || Mine)
        {
            Shoved(velocity);
            return;
        }
        RPC_Shove(velocity);
        // Shown at once here; the owner's move takes over.
        vel += new Vector3(velocity.x, 0f, velocity.z) * 0.5f;
    }

    [Rpc(RpcSources.All, RpcTargets.StateAuthority)]
    public void RPC_Shove(Vector3 velocity, RpcInfo info = default)
    {
        if (!Real(velocity) || !Heard(info, 1))
        {
            return;
        }
        Shoved(Vector3.ClampMagnitude(velocity, MostShove));
    }

    private void Shoved(Vector3 velocity)
    {
        if (mode != Mode.Standing)
        {
            return;
        }
        vel += velocity;
        vel = Vector3.ClampMagnitude(vel, MostSpeed);
        yawVel += Random.Range(-1f, 1f) * Mathf.Min(velocity.magnitude, 4f) * 0.6f;
    }

    // ---- a monster's bite ------------------------------------------------------------------------------
    // Its head bitten off (a monster player's teeth).
    public void Bitten()
    {
        if (!Live)
        {
            BittenOff();
            return;
        }
        RPC_Bitten();
    }

    [Rpc(RpcSources.All, RpcTargets.All)]
    public void RPC_Bitten(RpcInfo info = default)
    {
        if (!Heard(info, 2))
        {
            return;
        }
        if (!info.IsInvokeLocal && !info.Source.IsNone)
        {
            NetworkApe by = NetworkApe.Find(info.Source);
            if (by != null && !by.IsMonster)
            {
                GillaNetGuard.Ignore(this, "a bite from someone who's no monster", 2);
                return;
            }
        }
        BittenOff();
    }

    private void BittenOff()
    {
        if (mode == Mode.Gone || tearing == null)
        {
            return;
        }
        Vector3 at = head != null ? head.position : Middle;
        NetworkApe.BiteRipSound(at);
        if (!tearing.IsTorn(ApePart.Head))
        {
            tearing.Tear(ApePart.Head, Vector3.down * 0.5f);
        }
        Die(Vector3.zero, false);
    }

    // ---- saws ----------------------------------------------------------------------------------------
    // The saw's blade bites into the section: a slot in it (slot: which of the saw's, -1 any free one).
    public void SawBite(GoreSection section, int slot, GillaRip.Along along, Vector3 middle, Vector3 way, Vector3 half)
    {
        if (!Live)
        {
            SawBitten(section, slot, along, middle, way, half, BleedNow());
            return;
        }
        RPC_SawBite((byte)section, (byte)(slot < 0 || slot > 254 ? 255 : slot), along.n, along.off, middle, way, half);
    }

    // Sawn through the section along the plane: the part comes off cut there (the head: it's dead);
    // through its middle, it dies cut in two.
    public void SawThrough(GoreSection section, GillaRip.Along along)
    {
        if (!Live)
        {
            SawnThrough(section, along);
            return;
        }
        RPC_SawThrough((byte)section, along.n, along.off);
    }

    [Rpc(RpcSources.All, RpcTargets.All)]
    public void RPC_SawBite(byte section, byte slot, Vector3 normal, float off, Vector3 middle, Vector3 way, Vector3 half, RpcInfo info = default)
    {
        if (!SawOk(section, normal, off) || !SaneWound(section, middle) || !Real(way) || !Real(half) || half.sqrMagnitude > 1f)
        {
            return;
        }
        if (!Heard(info, 1))
        {
            return;
        }
        if (!info.IsInvokeLocal)
        {
            NetworkApe.SawBogs(info.Source);
        }
        SawBitten((GoreSection)section, slot == 255 ? -1 : slot, GillaRip.Along.Across(normal, off), middle, way, half, BleedNow());
    }

    [Rpc(RpcSources.All, RpcTargets.All)]
    public void RPC_SawThrough(byte section, Vector3 normal, float off, RpcInfo info = default)
    {
        if (!SawOk(section, normal, off) || !Heard(info, 2))
        {
            return;
        }
        if (!info.IsInvokeLocal)
        {
            NetworkApe.SawBogs(info.Source);
        }
        SawnThrough((GoreSection)section, GillaRip.Along.Across(normal, off));
    }

    private static bool SawOk(byte section, Vector3 normal, float off)
    {
        return section <= (byte)GoreSection.LegR && Real(normal) && normal.sqrMagnitude > 1e-6f && Real(off) && Mathf.Abs(off) < 8f;
    }

    private bool BleedNow()
    {
        if (Time.time - sawBledAt < SawBleedEvery)
        {
            return false;
        }
        sawBledAt = Time.time;
        return true;
    }

    private void SawBitten(GoreSection section, int slot, GillaRip.Along along, Vector3 middle, Vector3 way, Vector3 half, bool bleed)
    {
        if (mode == Mode.Gone || tearing == null)
        {
            return;
        }
        GillaWounds w = GillaWounds.On(tearing);
        if (w == null || w.Gone(section))
        {
            return;
        }
        GillaSaw.Bite(tearing, section, slot, along.n, middle, way, half, bleed && tearing.spawnPieces);
    }

    private void SawnThrough(GoreSection section, GillaRip.Along along)
    {
        if (mode == Mode.Gone || tearing == null)
        {
            return;
        }
        GillaWounds w = GillaWounds.On(tearing);
        if (w == null)
        {
            return;
        }
        ApePart part;
        bool isPart = GillaSaw.PartOf(section, out part);
        Dismemberment.Part p = isPart ? tearing.Find(part) : null;
        Vector3 near = p != null && p.joint != null ? p.joint.position : Middle;
        string bone = w.SawBone(section, near);
        Vector3 n = w.WorldWay(bone, along.n);
        Vector3 onPlane = w.WorldPoint(bone, along.n * along.off);
        if (n.sqrMagnitude < 1e-6f)
        {
            return;
        }
        n.Normalize();
        float off = Vector3.Dot(n, onPlane);
        if (!isPart)
        {
            // Through its middle: dead, cut in two along the blade (as a door cuts: the same seed
            // everywhere, from which dummy it is).
            w.EndKerfs();
            DoorCutHere((byte)(BodyId % 251), n, off, SawDoor);
            return;
        }
        if (tearing.IsTorn(part) && !tearing.IsSawn(part))
        {
            return;
        }
        Dismemberment copy = tearing;
        Vector4 plane = new Vector4(n.x, n.y, n.z, off);
        Vector3 fling = n * 1.2f + Vector3.up * 0.8f;
        GillaSaw.WhenCut(() => copy == null || GillaRip.Ready, () =>
        {
            if (this == null || copy == null || mode == Mode.Gone)
            {
                return;
            }
            // dead (a head) once it's off: the cut lands when it's worked out, a frame or two on
            NetworkApe.PartOff(copy, part, true, plane, fling, () =>
            {
                if (part == ApePart.Head && this != null && mode != Mode.Gone)
                {
                    Die(Vector3.zero, false);
                }
            });
        });
    }

    // ---- crushes ---------------------------------------------------------------------------------------
    // Something heavy on a section (point in the body's own space, way the way it pushed).
    public void Crush(GoreSection section, Vector3 point, Vector3 way)
    {
        if (!Live)
        {
            CrushedHere(section, point, way);
            return;
        }
        RPC_Crushed((byte)section, point, way);
    }

    [Rpc(RpcSources.All, RpcTargets.All)]
    public void RPC_Crushed(byte section, Vector3 point, Vector3 way, RpcInfo info = default)
    {
        if (!SaneWound(section, point) || !Real(way) || !Heard(info, 1))
        {
            return;
        }
        CrushedHere((GoreSection)section, point, way);
    }

    private void CrushedHere(GoreSection section, Vector3 point, Vector3 way)
    {
        if (mode == Mode.Gone || tearing == null)
        {
            return;
        }
        GillaWounds w = GillaWounds.On(tearing);
        if (w == null)
        {
            return;
        }
        // Dented where it landed (its skin, bones and guts squashed: GillaWounds.Crush, its blood too).
        Vector3 dir = way.sqrMagnitude > 1e-6f ? way.normalized : Vector3.up;
        w.Crush(section, point, dir);
        hits++;
        if (mode == Mode.Standing)
        {
            Shoved(new Vector3(dir.x, 0f, dir.z) * 1.5f);
        }
        int toKill = KillCam.Local != null ? KillCam.Local.punchesToKill : 3;
        if (section == GoreSection.Head || hits >= toKill)
        {
            // Dead once the crush is on it (its gore first).
            GillaWounds.Later(() =>
            {
                if (this != null)
                {
                    Die(dir * 1.5f, false);
                }
            });
        }
    }

    // ---- chunks (Crush's fist) ------------------------------------------------------------------------------
    // It dies broken into chunks where the fist landed (GillaChunks), for everyone, not thrown.
    public void Chunked(Vector3 at, Vector3 push)
    {
        byte seed = (byte)GillaRip.PickSeed();
        if (!Live)
        {
            ChunkedHere(seed, at, push);
            return;
        }
        RPC_Chunked(seed, at, push);
    }

    [Rpc(RpcSources.All, RpcTargets.All)]
    public void RPC_Chunked(byte seed, Vector3 at, Vector3 push, RpcInfo info = default)
    {
        if (!Real(at) || !Real(push) || !Heard(info, 2))
        {
            return;
        }
        ChunkedHere(seed, at, Vector3.ClampMagnitude(push, 14f));
    }

    private void ChunkedHere(byte seed, Vector3 at, Vector3 push)
    {
        if (mode == Mode.Gone || tearing == null)
        {
            return;
        }
        int id = BodyId;
        Die(Vector3.zero, false);
        GillaCorpse c = GillaCorpse.Find(id);
        if (c != null)
        {
            GillaChunks.BreakBody(c, at, push, seed);
        }
    }

    // ---- door cuts ---------------------------------------------------------------------------------------
    // A door's slab (or a saw) has gone through it along the plane: it dies cut in two there.
    public void CutByDoor(Vector3 normal, float off, byte door)
    {
        byte seed = (byte)GillaRip.PickSeed();
        if (!Live)
        {
            DoorCutHere(seed, normal, off, door);
            return;
        }
        RPC_DoorCut(seed, normal, off, door);
    }

    [Rpc(RpcSources.All, RpcTargets.All)]
    public void RPC_DoorCut(byte seed, Vector3 normal, float off, byte door, RpcInfo info = default)
    {
        if (!Real(normal) || normal.sqrMagnitude < 1e-6f || !Real(off) || !Heard(info, 2))
        {
            return;
        }
        DoorCutHere(seed, normal, off, door);
    }

    private void DoorCutHere(byte seed, Vector3 normal, float off, byte door)
    {
        if (mode == Mode.Gone || tearing == null)
        {
            return;
        }
        Vector3 n = normal.normalized;
        GillaDoor by = door != SawDoor ? GillaDoor.Number(door) : null;
        if (by != null && Vector3.Dot(n, by.transform.position) < off)
        {
            n = -n;
            off = -off;
        }
        int id = BodyId;
        Material blood = tearing.bloodMaterial;
        Die(n * 0.5f, false);
        GillaCorpse c = GillaCorpse.Find(id);
        if (c == null)
        {
            return;
        }
        // Its body's cut in two along the plane (GillaDoorCut, as GillaCorpse.DoorCut does a player's),
        // bleeding there from the first.
        CutCorpse(c, seed, n, off, door, blood);
    }

    private static void CutCorpse(GillaCorpse c, byte seed, Vector3 n, float off, byte door, Material blood)
    {
        if (door != SawDoor && GillaDoor.Number(door) != null && !c.IsHalf)
        {
            int body = c.Id;
            GillaWounds.Later(() => GillaCorpse.RipSoon(body, seed));   // a door: torn in two, as dynamite tears a body
        }
        else if (c.GetComponent<GillaDoorCut>() == null && !c.IsHalf)
        {
            GillaDoorCut cut = c.gameObject.AddComponent<GillaDoorCut>();
            cut.Begin(c, seed, GillaRip.Along.Across(n, off), door != SawDoor ? GillaDoor.Number(door) : null, door == SawDoor);
        }
        if (blood != null)
        {
            Vector3 middle = c.MiddleNow;
            Vector3 at = middle - n * (Vector3.Dot(n, middle) - off);
            if ((at - middle).sqrMagnitude > 1f)
            {
                at = middle;
            }
            Blood.Burst(at, n, blood, 1.2f);
            Blood.Burst(at, -n, blood, 1.2f);
            GillaSplatter.Around(at, 1.4f, null);
        }
    }
}
