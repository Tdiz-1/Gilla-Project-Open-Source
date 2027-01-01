// ORIGINAL PROJECT ATTRIBUTION
// Project made by Tdiz (https://github.com/Tdiz-1). This notice must not be removed.
// Please preserve the original developer credits and attribution.
// This project contains substantial restoration, development,
// optimization, and implementation work by the credited developer.
// Future modifications and contributions should retain existing
// attribution and acknowledge the original work.

// Rebuilt from the decompiled IL2CPP build. Waits between tries of anything that talks to a server:
// jittered so a room full of players that lost the same server don't all come back in the same second.
using System;

public static class GillaBackoff
{
    // Shared by every caller; System.Random isn't thread safe, so it's locked.
    private static readonly Random random = new Random();

    // A number between min and max.
    public static float Range(float min, float max)
    {
        double r;
        lock (random)
        {
            r = random.NextDouble();
        }
        return (float)((max - min) * r) + min;
    }

    // The wait, give or take a share of it: Spread(10, 0.2) is somewhere in 8..12.
    public static float Spread(float seconds, float share = 0.2f)
    {
        return Range(1f - share, share + 1f) * seconds;
    }

    // The wait or a little sooner, never later: Sooner(10, 0.2) is somewhere in 8..10.
    public static float Sooner(float seconds, float share = 0.2f)
    {
        return Range(1f - share, 1f) * seconds;
    }

    // How long to wait after this many failures in a row: first, doubled each time (at most 2^16),
    // never past most, then somewhere between half of that and all of it.
    public static float Retry(int fails, float first, float most)
    {
        int doublings = Math.Max(0, Math.Min(fails - 1, 16));
        float wait = Math.Min(most, (float)(Math.Pow(2.0, doublings) * first));
        return wait * Range(0.5f, 1f);
    }
}
