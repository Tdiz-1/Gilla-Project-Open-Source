// ORIGINAL PROJECT ATTRIBUTION
// Please preserve the original developer credits and attribution.
// This project contains substantial restoration, development,
// optimization, and implementation work by the credited developer.
// Future modifications and contributions should retain existing
// attribution and acknowledge the original work.

// The shipped build's saw cuts on a copy (Sawn with the blade's plane: GillaRip.Along): a part sawn
// through has its skin cut along the plane (GillaWounds.SawBodyPart for the head, SawArm for an arm):
// what's past the plane is the piece, what's this side stays on, cut, its own flesh capping it (not the
// stump); a part sawn again is cut again. Where it can't be cut so (no readable mesh, the part hidden)
// it comes off whole, as before.
using UnityEngine;

public partial class Dismemberment
{
    // The part was sawn along the plane (body space); piece is what came off it (null: none thrown here),
    // at the cut's middle (world), outWay from the body out to the piece.
    public void Sawn(ApePart id, GameObject piece, Vector3 at, Vector3 outWay, GillaRip.Along along)
    {
        Part p = Find(id);
        if (p == null)
        {
            return;
        }
        GillaWounds w = GetComponent<GillaWounds>();
        bool left = w != null && w.Stump(id) && p.renderer != null && p.renderer.enabled;
        if (!left)
        {
            Sawn(id, piece, at, outWay);
            return;
        }
        // what's left isn't thrown as the part: it shows, cut, its own flesh at the cut (no stump)
        p.renderer.enabled = false;
        Sawn(id, piece, at, outWay);
        p.renderer.enabled = true;
        if (p.stump != null)
        {
            p.stump.SetActive(false);
        }
    }

    // Saws the part along a plane in the body's own space (the saw's kerf's): its skin cut there, the
    // piece thrown with impulse. Returns the piece (null when none was thrown here).
    public GameObject SawAlong(ApePart id, GillaRip.Along along, Vector3 impulse)
    {
        Part p = Find(id);
        if (p == null)
        {
            return null;
        }
        GameObject piece;
        Vector3 cutAt;
        Vector3 outWay;
        if (CutAlong(id, along, impulse, out piece, out cutAt, out outWay))
        {
            Sawn(id, piece, cutAt, outWay, along);
            return piece;
        }
        // can't be cut so: off whole at the plane, square to it
        GillaWounds w = GillaWounds.On(this);
        string bone = w.SawBone(SectionOf(id), transform.position);
        Vector3 n = w.WorldWay(bone, along.n);
        Vector3 at = w.WorldPoint(bone, along.n * along.off);
        if (p.joint != null)
        {
            at = p.joint.position - n * Vector3.Dot(n, p.joint.position - at);
        }
        return Saw(id, at, n, impulse);
    }

    private static GoreSection SectionOf(ApePart id)
    {
        return id == ApePart.Head ? GoreSection.Head : (id == ApePart.ArmL ? GoreSection.ArmL : GoreSection.ArmR);
    }

    // The plane through at (world, square to normal) as the part's cut in the body's own space, as a saw's
    // is made. False when the part can't be cut so (it comes off whole, the old way).
    public bool AlongOf(ApePart id, Vector3 at, Vector3 normal, out GillaRip.Along along)
    {
        along = GillaRip.Along.Middle;
        Part p = Find(id);
        if (p == null || p.renderer == null || !p.renderer.enabled || (p.torn && !p.sawn))
        {
            return false;
        }
        GillaWounds w = GillaWounds.On(this);
        if (w == null)
        {
            return false;
        }
        string bone = w.SawBone(SectionOf(id), at);
        if (!w.HasBone(bone))
        {
            return false;
        }
        Vector3 bn = w.BodyWay(bone, normal);
        if (bn.sqrMagnitude < 0.25f)
        {
            return false;
        }
        Vector3 bp = w.BodyPoint(bone, at);
        along = GillaRip.Along.Across(bn, Vector3.Dot(bn, bp));
        return true;
    }

    // Dismemberment.Saw's way in: the plane's in the world (through at, square to normal).
    private bool SawAlongHere(ApePart id, Vector3 at, Vector3 normal, Vector3 impulse, out GameObject piece)
    {
        piece = null;
        GillaRip.Along along;
        if (!AlongOf(id, at, normal, out along))
        {
            return false;
        }
        Vector3 cutAt;
        Vector3 outWay;
        if (!CutAlong(id, along, impulse, out piece, out cutAt, out outWay))
        {
            return false;
        }
        Sawn(id, piece, cutAt, outWay, along);
        return true;
    }

    private bool CutAlong(ApePart id, GillaRip.Along along, Vector3 impulse, out GameObject piece, out Vector3 cutAt, out Vector3 outWay)
    {
        piece = null;
        cutAt = Vector3.zero;
        outWay = Vector3.zero;
        Part p = Find(id);
        if (p == null || p.renderer == null || !p.renderer.enabled || (p.torn && !p.sawn))
        {
            return false;
        }
        GillaWounds w = GillaWounds.On(this);
        if (w == null)
        {
            return false;
        }
        if (id == ApePart.Head)
        {
            return w.SawBodyPart(id, p.renderer, along, impulse, dropSounds, transform, out piece, out cutAt, out outWay);
        }
        return w.SawArm(id, along, impulse, out piece, out cutAt, out outWay);
    }
}
