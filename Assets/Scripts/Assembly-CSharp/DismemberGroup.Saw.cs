// ORIGINAL PROJECT ATTRIBUTION
// Project made by Tdiz (https://github.com/Tdiz-1). This notice must not be removed.
// Please preserve the original developer credits and attribution.
// This project contains substantial restoration, development,
// optimization, and implementation work by the credited developer.
// Future modifications and contributions should retain existing
// attribution and acknowledge the original work.

// Reconstructed from the IL2CPP build (decompiled, not the original source).
// Rebuilt from the decompiled build (round 3): every method body follows the build's code.
// Dropping a part (it falls off) and sawing one off (GillaSaw cuts each copy along the blade's plane).
using UnityEngine;
using UnityEngine.XR;
using Random = UnityEngine.Random;

public partial class DismemberGroup
{
    public void Drop(ApePart part)
    {
        if (copies == null || copies.Length == 0 || copies[0] == null || copies[0].IsTorn(part))
            return;
        Each(c => c.Tear(part, NetworkApe.Dropped, 1.5f));
        Torn(part);
    }

    public void Saw(ApePart part, GillaRip.Along along, Vector3 fling = default(Vector3))
    {
        if (copies == null || copies.Length == 0 || copies[0] == null)
            return;
        if (copies[0].IsTorn(part) && !GillaSaw.Resawable(copies[0], part))
            return;

        Vector3 velocity = fling;
        if (fling == Vector3.zero)
        {
            // RECOVERY: unsure — constants read from the build (1.6 / 1.2 up, 0.6 spread and side share) but the
            // exact mix of terms is approximate.
            if (part == ApePart.Head)
                velocity = transform.up * 1.6f + Random.insideUnitSphere * 0.6f;
            else
                velocity = transform.up * 1.2f + (part == ApePart.ArmL ? -transform.right : transform.right) * flingSpeed * 0.6f
                    + Random.insideUnitSphere * 0.6f;
        }

        Each(c => GillaSaw.CutPart(c, part, along, velocity));

        if (part != ApePart.ArmR)
            Buzz(XRNode.LeftHand);
        if (part != ApePart.ArmL)
            Buzz(XRNode.RightHand);

        if (copies[0].IsTorn(part))
        {
            for (int i = 0; i < copies.Length; i++)
            {
                if (copies[i] != null && GillaWounds.HandStillOn(copies[i], part))
                    return;
            }
            HandOff(part);
        }
    }

    public bool SawReady(ApePart part, GillaRip.Along along)
    {
        if (copies == null)
            return true;
        for (int i = 0; i < copies.Length; i++)
        {
            if (copies[i] != null && !GillaWounds.SawPartReady(copies[i], part, along))
                return false;
        }
        return true;
    }
}
