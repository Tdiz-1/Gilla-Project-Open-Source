// ORIGINAL PROJECT ATTRIBUTION
// Please preserve the original developer credits and attribution.
// This project contains substantial restoration, development,
// optimization, and implementation work by the credited developer.
// Future modifications and contributions should retain existing
// attribution and acknowledge the original work.

// GillaWounds' helpers for the gore overhaul (the user, 2026-12):
//  * StumpLeft: a section that's come off but whose sawn stump is still on (a saw cuts it again, shorter;
//    a sledge lands on it).
//  * LimbLeft: a limb's capsule as far as it's left on the body (all of it, what's left of a sawn stump up to
//    its cut, or none), for the shapes a saw or a sledge is tested against (Shape).
//  * LegBones: a body with leg bones (thigh, shin, foot) has its legs hit too (Shape; an ape has none: its
//    lower body is its torso's).
//  * WorldPlane / BodyPlane: a cut's plane between the body's own (rest pose) space and the world, by a bone.
//  * WoundedLike: a wounded copy of a fur material, drawn by the gore asset's wound material's shader (never a
//    shader looked up by name, which can be stripped from a Quest build and draw pink).
using UnityEngine;

public partial class GillaWounds
{
    // The legs' bones, by side, as the rigs that have them name them.
    private static readonly string[][] LegsL =
    {
        new[] { "thigh_L", "shin_L", "foot_L" },
        new[] { "upperleg_L", "lowerleg_L", "foot_L" },
        new[] { "thigh_L", "calf_L", "foot_L" },
    };
    private static readonly string[][] LegsR =
    {
        new[] { "thigh_R", "shin_R", "foot_R" },
        new[] { "upperleg_R", "lowerleg_R", "foot_R" },
        new[] { "thigh_R", "calf_R", "foot_R" },
    };
    private static readonly string[] ArmUpper = { "upperarm_L", "upperarm_R" };
    private static readonly string[] ArmLower = { "lowerarm_L", "lowerarm_R" };
    private static readonly string[] ArmHand = { "hand_L", "hand_R" };
    private static readonly string[] ArmSuffix = { "_L", "_R" };
    private static readonly ApePart[] ArmParts = { ApePart.ArmL, ApePart.ArmR };
    private static readonly GoreSection[] ArmSections = { GoreSection.ArmL, GoreSection.ArmR };

    // The section's part came off, but a stump of it (sawn) is still on the body.
    internal bool StumpLeft(GoreSection s)
    {
        ApePart part;
        if (!GillaSaw.PartOf(s, out part))
        {
            return false;
        }
        return Off(part) && Stump(part);
    }

    // Where a sawn part's stump ends along root..far (world: its root to where its tip was): the point its
    // cut crosses that line. False when it isn't a stump, or the line doesn't cross its cut.
    internal bool StumpEnd(ApePart part, string bone, Vector3 root, Vector3 far, out Vector3 end)
    {
        end = far;
        GillaRip.Along cut;
        if (!sawnAt.TryGetValue(part, out cut) || bone == null || !bones.ContainsKey(bone))
        {
            return false;
        }
        float t;
        if (!Crossing(cut, OnBody(bone, root), OnBody(bone, far), out t))
        {
            return false;
        }
        end = Vector3.Lerp(root, far, t);
        return true;
    }

    // The limb's capsule from a to b (world) as far as it's still on: true with all of it while the part's on;
    // a part sawn off, what's left of its stump (up to the cut); false when none of it is.
    private bool LimbLeft(ApePart part, string bone, ref Vector3 a, ref Vector3 b)
    {
        if (!Off(part))
        {
            return true;
        }
        if (!Stump(part) || bone == null || !bones.ContainsKey(bone))
        {
            return false;
        }
        Vector3 ba = OnBody(bone, a);
        Vector3 bb = OnBody(bone, b);
        bool ina = OnStump(part, ba, 0f);
        bool inb = OnStump(part, bb, 0f);
        if (!ina && !inb)
        {
            return false;
        }
        if (ina != inb)
        {
            float t;
            if (Crossing(sawnAt[part], ba, bb, out t))
            {
                Vector3 mid = Vector3.Lerp(a, b, t);
                if (ina) b = mid; else a = mid;
            }
        }
        return true;
    }

    // A leg's bones (the first set the body has): false when it has none.
    private bool LegBones(int side, out string hip, out string knee, out string foot)
    {
        string[][] sets = side == 0 ? LegsL : LegsR;
        for (int i = 0; i < sets.Length; i++)
        {
            string[] s = sets[i];
            (Transform bone, Matrix4x4 bind) h, k;
            if (bones.TryGetValue(s[0], out h) && h.bone != null && bones.TryGetValue(s[1], out k) && k.bone != null)
            {
                hip = s[0];
                knee = s[1];
                foot = bones.TryGetValue(s[2], out var f) && f.bone != null ? s[2] : null;
                return true;
            }
        }
        hip = knee = foot = null;
        return false;
    }

    // A plane in the body's own space (along) in the world by the bone: its normal and offset (dot(n, p)).
    internal bool WorldPlane(string bone, GillaRip.Along along, out Vector3 n, out float off)
    {
        n = Vector3.up;
        off = 0f;
        Find();
        if (bone == null || !bones.ContainsKey(bone) || bones[bone].bone == null)
        {
            return false;
        }
        Vector3 wn = WorldWay(bone, along.n);
        if (wn.sqrMagnitude < 1e-8f)
        {
            return false;
        }
        n = wn.normalized;
        off = Vector3.Dot(n, WorldPoint(bone, along.n * along.off));
        return true;
    }

    // A world plane through `at` (square to `normal`) in the body's own space, by the bone the section's
    // cut there moves with: what a saw's cut is sent as, so it lands on the same place on the body on every
    // headset, wherever each one's copy of the body is.
    internal GillaRip.Along BodyPlane(GoreSection section, Vector3 at, Vector3 normal)
    {
        string bone = SawBone(section, at);
        Vector3 bn = BodyWay(bone, normal);
        if (bn.sqrMagnitude < 1e-8f)
        {
            return GillaRip.Along.Middle;
        }
        bn.Normalize();
        return GillaRip.Along.Across(bn, Vector3.Dot(bn, BodyPoint(bone, at)));
    }

    // A wounded copy of a fur material: its own properties kept, drawn by the wound shader the gore asset's
    // wound material uses (so it's in every build); a plain copy when there's none.
    internal static Material WoundedLike(Material from)
    {
        if (from == null)
        {
            return null;
        }
        Material m = new Material(from);
        GillaGoreAssets a = Assets;
        Shader wounded = a != null && a.wound != null ? a.wound.shader : null;
        if (wounded != null && wounded.isSupported)
        {
            m.shader = wounded;
        }
        return m;
    }
}
