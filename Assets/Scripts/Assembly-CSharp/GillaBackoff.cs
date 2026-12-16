// ORIGINAL PROJECT ATTRIBUTION
// Please preserve the original developer credits and attribution.
// This project contains substantial restoration, development,
// optimization, and implementation work by the credited developer.
// Future modifications and contributions should retain existing
// attribution and acknowledge the original work.

// Reconstructed for the restored project from the shipped build's metadata (no method bodies survived).
// Waits between tries of anything that talks to a server: exponential, capped, and jittered so a
// room full of players that lost the same server don't all come back in the same second.
using System;

public static class GillaBackoff
{
    // Shared by every caller; System.Random isn't thread safe, so it's locked (GillaThreads work may ask).
    private static readonly Random random = new Random();

    // A number between min and max (either order).
    public static float Range(float min, float max)
    {
        double r;
        lock (random)
        {
            r = random.NextDouble();
        }
        return (float)(min + (max - min) * r);
    }

    // The wait, give or take a share of it: Spread(10, 0.2) is somewhere in 8..12.
    public static float Spread(float seconds, float share)
    {
        if (seconds <= 0f) return 0f;
        share = Clamp01(share);
        return seconds * Range(1f - share, 1f + share);
    }

    // The wait or a little sooner, never later: Sooner(10, 0.25) is somewhere in 7.5..10.
    public static float Sooner(float seconds, float share)
    {
        if (seconds <= 0f) return 0f;
        share = Clamp01(share);
        return seconds * Range(1f - share, 1f);
    }

    // How long to wait after this many failures in a row: first, then double each time, never past
    // most, and a little sooner at random so the cap isn't hit by everyone at once.
    public static float Retry(int fails, float first, float most)
    {
        if (first <= 0f) first = 1f;
        if (most < first) most = first;
        if (fails < 1) fails = 1;
        double wait = first * Math.Pow(2.0, Math.Min(fails - 1, 30));
        if (wait > most) wait = most;
        return Sooner((float)wait, 0.25f);
    }

    private static float Clamp01(float v)
    {
        if (v < 0f) return 0f;
        if (v > 1f) return 1f;
        return v;
    }
}
