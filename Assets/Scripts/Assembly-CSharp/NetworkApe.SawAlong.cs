// ORIGINAL PROJECT ATTRIBUTION
// Please preserve the original developer credits and attribution.
// This project contains substantial restoration, development,
// optimization, and implementation work by the credited developer.
// Future modifications and contributions should retain existing
// attribution and acknowledge the original work.

// The shipped build's saw planes as GillaRip's cut frames (rebuilt from its metadata): a plane sent as a
// Vector4 (xyz the normal, w the offset: dot(normal, p) == w) made an Along (SawPlane), the owner's cut
// of a part as one (SawnAlong), and dying here sawn through the middle (SawnDeadHere: your saw slots
// close, then you die cut in two along it, KillCam.CutByDoor, so your body's made cut there).
using UnityEngine;

public partial class NetworkApe
{
    // A plane (world, xyz its normal, w its offset) as a cut frame; false when it isn't one.
    public static bool SawPlane(Vector4 p, out GillaRip.Along along)
    {
        along = GillaRip.Along.Middle;
        Vector3 n = new Vector3(p.x, p.y, p.z);
        if (!Sane(n) || !Real(p.w) || n.sqrMagnitude < 0.25f)
        {
            return false;
        }
        float length = n.magnitude;
        along = GillaRip.Along.Across(n / length, p.w / length);
        return true;
    }

    // The cut the owner said for the part (world), as a frame; false when it wasn't sawn.
    private bool SawnAlong(ApePart part, out GillaRip.Along along)
    {
        return SawPlane(SawPlaneOf(part), out along);
    }

    // You're sawn through the middle (along: the blade's plane, world): your slots close, and you die
    // cut in two along it once the wounds are done.
    private void SawnDeadHere(GillaRip.Along along)
    {
        NetworkBootstrap rig = NetworkBootstrap.Instance;
        if (rig != null && rig.tearing != null && rig.tearing.copies != null)
        {
            Dismemberment[] copies = rig.tearing.copies;
            for (int i = 0; i < copies.Length; i++)
            {
                GillaWounds w = copies[i] != null ? copies[i].GetComponent<GillaWounds>() : null;
                if (w != null) w.EndKerfs();
            }
        }
        GillaWounds.ThenAll(() =>
        {
            KillCam cam = KillCam.Local;
            if (cam == null || MonsterPlayer.IsMonster) return;
            cam.CutByDoor(along.n, along.off, SawDoor);
        });
    }
}
