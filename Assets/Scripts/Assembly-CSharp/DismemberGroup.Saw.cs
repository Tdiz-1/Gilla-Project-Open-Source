// ORIGINAL PROJECT ATTRIBUTION
// Please preserve the original developer credits and attribution.
// This project contains substantial restoration, development,
// optimization, and implementation work by the credited developer.
// Future modifications and contributions should retain existing
// attribution and acknowledge the original work.

// The shipped build's group of an ape's copies, sawn and dropped (rebuilt from its metadata): a part
// sawn along the saw's plane (body space) on every copy (Dismemberment.SawAlong), once every copy's cut
// is ready (SawReady: GillaWounds.SawPartReady); a part dropped (come off with nothing flinging it).
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.XR;

public partial class DismemberGroup
{
    // The part comes off and just falls (let go of, not flung).
    public void Drop(ApePart part)
    {
        if (copies == null || copies.Length == 0 || copies[0] == null)
        {
            return;
        }
        Dismemberment.Part p = copies[0].Find(part);
        if (p == null || p.torn)
        {
            return;
        }
        Vector3 velocity = transform.up * 0.3f + Random.insideUnitSphere * 0.25f;
        for (int i = 0; i < copies.Length; i++)
        {
            if (copies[i] != null)
            {
                copies[i].Tear(part, velocity, 2f);
            }
        }
        Buzz(part == ApePart.ArmR ? XRNode.RightHand : XRNode.LeftHand);
    }

    // The part sawn off along the plane (body space) on every copy.
    public void Saw(ApePart part, GillaRip.Along along)
    {
        if (copies == null || copies.Length == 0)
        {
            return;
        }
        Vector3 velocity = transform.up * 1.2f + Random.insideUnitSphere * 0.4f;
        if (part == ApePart.ArmL)
        {
            velocity -= transform.right * flingSpeed * 0.6f;
        }
        else if (part == ApePart.ArmR)
        {
            velocity += transform.right * flingSpeed * 0.6f;
        }
        else
        {
            velocity += transform.up * flingSpeed * 0.5f + transform.forward * 0.5f;
        }
        GoreSection section = part == ApePart.Head ? GoreSection.Head : (part == ApePart.ArmL ? GoreSection.ArmL : GoreSection.ArmR);
        bool any = false;
        for (int i = 0; i < copies.Length; i++)
        {
            Dismemberment copy = copies[i];
            if (copy == null || (copy.IsTorn(part) && !copy.IsSawn(part)))
            {
                continue;
            }
            GillaWounds w = copy.GetComponent<GillaWounds>();
            if (w != null)
            {
                foreach (int slot in new List<int>(w.OpenKerfs()))
                {
                    if (w.KerfSection(slot) == section)
                    {
                        w.EndKerf(slot);
                    }
                }
            }
            copy.SawAlong(part, along, velocity);
            any = true;
        }
        if (!any)
        {
            return;
        }
        if (part == ApePart.ArmR)
        {
            Buzz(XRNode.RightHand);
        }
        else
        {
            Buzz(XRNode.LeftHand);
            if (part != ApePart.ArmL)
            {
                Buzz(XRNode.RightHand);
            }
        }
    }

    // Every copy's cut along the plane is ready (worked out on worker threads).
    public bool SawReady(ApePart part, GillaRip.Along along)
    {
        if (copies == null)
        {
            return true;
        }
        for (int i = 0; i < copies.Length; i++)
        {
            if (copies[i] != null && !GillaWounds.SawPartReady(copies[i], part, along))
            {
                return false;
            }
        }
        return true;
    }
}
