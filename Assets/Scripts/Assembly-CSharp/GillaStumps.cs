// ORIGINAL PROJECT ATTRIBUTION
// Project made by Tdiz (https://github.com/Tdiz-1). This notice must not be removed.
// Please preserve the original developer credits and attribution.
// This project contains substantial restoration, development,
// optimization, and implementation work by the credited developer.
// Future modifications and contributions should retain existing
// attribution and acknowledge the original work.

// OWNER TOOL SUPPORT (not in the build): kept only because GorillaSim (the owner's WASD tool) calls Off/Stump.
// Nothing else uses it. It reads the rebuilt DismemberGroup, so it adds no gore of its own.
// Your arms that are off (torn, sawn, cut by a door): their hands can't be used. While an arm's off, its hand
// is pinned at the stump (the shoulder) whatever tries to move it (the headset's controller: TrackedPose; the
// desktop controls: GorillaSim), the locomotion leaves it out (Player.leftHandDisabled / rightHandDisabled,
// kept in step here once a frame by the local rig's DismemberGroup), and it grabs nothing (GillaHands).
// The arm only comes back when you're whole again (KillCam.Heal: a respawn after you die).
using UnityEngine;

public static class GillaStumps
{
    // Whether your arm on that side (hand 0 left, 1 right) is off.
    public static bool Off(int hand)
    {
        DismemberGroup group = Yours();
        return group != null && group.IsTorn(hand == 1 ? ApePart.ArmR : ApePart.ArmL);
    }

    // Where that arm's stump is (its shoulder end) in the world. False when there's no body to say.
    public static bool Stump(int hand, out Vector3 at)
    {
        at = Vector3.zero;
        DismemberGroup group = Yours();
        if (group == null || group.copies == null)
        {
            return false;
        }
        ApePart part = hand == 1 ? ApePart.ArmR : ApePart.ArmL;
        for (int i = 0; i < group.copies.Length; i++)
        {
            Dismemberment copy = group.copies[i];
            Dismemberment.Part p = copy != null ? copy.Find(part) : null;
            if (p != null && p.joint != null)
            {
                at = p.joint.position;
                return true;
            }
        }
        return false;
    }

    // Your own body's tearing (the local rig's), or null.
    private static DismemberGroup Yours()
    {
        NetworkBootstrap rig = NetworkBootstrap.Instance;
        return rig != null ? rig.tearing : null;
    }
}
