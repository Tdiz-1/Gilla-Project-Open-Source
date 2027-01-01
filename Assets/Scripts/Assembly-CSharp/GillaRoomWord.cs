// ORIGINAL PROJECT ATTRIBUTION
// Project made by Tdiz (https://github.com/Tdiz-1). This notice must not be removed.
// Please preserve the original developer credits and attribution.
// This project contains substantial restoration, development,
// optimization, and implementation work by the credited developer.
// Future modifications and contributions should retain existing
// attribution and acknowledge the original work.

// Rebuilt from the decompiled build (IL2CPP ISIL of GillaRoomWord), not the original source.
// Whether the room has gone quiet: no new server tick for over half a second (CutOff), and whether it came
// back after such a gap this frame (CameBack). Sure: how long it takes to be sure something sent is gone
// (the room's timeout, at least 10 s, and three more). Used by the recycler, the stash, the backpack and
// held items before they pay or drop anything.
using System;
using Fusion;
using UnityEngine;

public static class GillaRoomWord
{
    private static NetworkRunner seen;

    private static int lookedFrame = -1;

    private static int lastTick;

    private static float lastHeardAt;

    private static bool cameBack;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void Fresh()
    {
        seen = null;
        lookedFrame = -1;
        lastHeardAt = 0f;
        cameBack = false;
    }

    // Once a frame: the newest server tick, and whether it came after a gap of over half a second.
    private static void Look(NetworkRunner r)
    {
        if (r == null) return;
        if (Time.frameCount == lookedFrame) return;
        lookedFrame = Time.frameCount;
        cameBack = false;
        if (!r.IsRunning) return;
        int tick = r.LatestServerTick.Raw;
        if (r != seen)
        {
            seen = r;
        }
        else
        {
            if (tick == lastTick) return;
            if (Time.unscaledTime - lastHeardAt > 0.5f)
            {
                cameBack = true;
            }
        }
        lastTick = tick;
        lastHeardAt = Time.unscaledTime;
    }

    public static bool CameBack(NetworkRunner r)
    {
        if (r == null || !r.IsRunning) return false;
        Look(r);
        return cameBack;
    }

    public static bool CutOff(NetworkRunner r)
    {
        if (r == null || !r.IsRunning) return false;
        Look(r);
        return Time.unscaledTime - lastHeardAt > 0.5f;
    }

    // Seconds: the room's connection timeout (at least 10), and three more; 13 when it can't be read.
    public static float Sure(NetworkRunner r)
    {
        try
        {
            if (r != null && r.Config != null && r.Config.Network != null)
            {
                float t = (float)r.Config.Network.ConnectionTimeout;
                return (t < 10f ? 10f : t) + 3f;
            }
        }
        catch (Exception)
        {
        }
        return 13f;
    }
}
