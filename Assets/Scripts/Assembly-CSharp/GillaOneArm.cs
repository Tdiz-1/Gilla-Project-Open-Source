// ORIGINAL PROJECT ATTRIBUTION
// Project made by Tdiz (https://github.com/Tdiz-1). This notice must not be removed.
// Please preserve the original developer credits and attribution.
// This project contains substantial restoration, development,
// optimization, and implementation work by the credited developer.
// Future modifications and contributions should retain existing
// attribution and acknowledge the original work.

// Rebuilt from the decompiled build (round 3): checked against it, unchanged.
// GillaOneArm: a hand put to rest for a frame. While a hand is busy as something other than a hand
// (the robot's right hand turned into its saw), whatever moves you by your hands leaves it out:
// call Rest(hand) every frame it's busy, and Resting(hand) says whether it was rested this frame or
// the last (so the order the scripts run in doesn't matter). 0 = left, 1 = right.
using UnityEngine;

public static class GillaOneArm
{
    private static readonly int[] restFrame = new int[] { -10, -10 };

    public static bool Resting(int hand)
    {
        if (hand < 0 || hand > 1)
        {
            return false;
        }
        return Time.frameCount - restFrame[hand] <= 1;
    }

    public static void Rest(int hand)
    {
        if (hand < 0 || hand > 1)
        {
            return;
        }
        restFrame[hand] = Time.frameCount;
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void Forget()
    {
        restFrame[0] = -10;
        restFrame[1] = -10;
    }
}
