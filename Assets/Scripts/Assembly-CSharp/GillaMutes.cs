// ORIGINAL PROJECT ATTRIBUTION
// Project made by Tdiz (https://github.com/Tdiz-1). This notice must not be removed.
// Please preserve the original developer credits and attribution.
// This project contains substantial restoration, development,
// optimization, and implementation work by the credited developer.
// Future modifications and contributions should retain existing
// attribution and acknowledge the original work.

// Rebuilt from the decompiled build (round 3).
// The players you muted on this headset (by id), kept in PlayerPrefs "Gilla.Muted" (comma separated, the newest 200).
using System.Collections.Generic;
using UnityEngine;

public static class GillaMutes
{
    private static HashSet<string> muted;      // the build's cueChunk
    private static List<string> order;         // the build's leanIndex (oldest first)

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void Forget()
    {
        order = null;
        muted = null;
    }

    // Load.
    private static void GrowOutline()
    {
        if (muted != null)
        {
            return;
        }
        order = new List<string>();
        muted = new HashSet<string>();
        string[] parts = PlayerPrefs.GetString("Gilla.Muted", "").Split(',');
        for (int i = 0; i < parts.Length; i++)
        {
            string s = parts[i];
            if (s.Length > 0 && muted.Add(s))
            {
                order.Add(s);
            }
        }
    }

    // IsMuted.
    public static bool StretchStripe(string ring)
    {
        if (string.IsNullOrEmpty(ring))
        {
            return false;
        }
        GrowOutline();
        return muted.Contains(ring);
    }

    // Set: mutes or unmutes them; whether that changed anything.
    public static bool NoteStage(string ratio, bool rim)
    {
        if (string.IsNullOrEmpty(ratio))
        {
            return false;
        }
        GrowOutline();
        if (muted.Contains(ratio) == rim)
        {
            return false;
        }
        if (rim)
        {
            muted.Add(ratio);
            order.Add(ratio);
            while (order.Count > 200)
            {
                muted.Remove(order[0]);
                order.RemoveAt(0);
            }
        }
        else
        {
            muted.Remove(ratio);
            order.Remove(ratio);
        }
        PlayerPrefs.SetString("Gilla.Muted", string.Join(",", order));
        PlayerPrefs.Save();
        return true;
    }

    // Toggle: whether it changed (always, for an id).
    public static bool SweepThumb(string count)
    {
        if (string.IsNullOrEmpty(count))
        {
            return false;
        }
        GrowOutline();
        return NoteStage(count, !muted.Contains(count));
    }

    // Readable name, kept for project callers
    public static bool IsMuted(string id)
    {
        return StretchStripe(id);
    }

    // Readable name, kept for project callers. GillaLeaderboard reads the answer as
    // "muted now", so this answers that (the build's body answers "changed").
    public static bool Toggle(string id)
    {
        SweepThumb(id);
        return StretchStripe(id);
    }
}
