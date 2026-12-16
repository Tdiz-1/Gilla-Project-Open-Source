// ORIGINAL PROJECT ATTRIBUTION
// Please preserve the original developer credits and attribution.
// This project contains substantial restoration, development,
// optimization, and implementation work by the credited developer.
// Future modifications and contributions should retain existing
// attribution and acknowledge the original work.

// Reconstructed for the restored project from the shipped build's metadata (no method bodies survived).
// Pure decisions for a sign-in that can go more than one way (several servers in a row): which way to
// start with, which comes next, when a way's answer doesn't count as an answer, and when the way that
// worked is worth remembering.
//
// Restored project: there is no sign-in server here. GillaCloud signs in to PlayFab directly with a
// custom ID (no Meta account, no proof), so nothing in the game routes a sign-in through these; they
// are kept as plain helpers with no side effects.
using System;

public static class GillaAuthRoute
{
    // How long a way that worked is tried first again (6 hours), and when it's worth saving again.
    public const long KeepMs = 6L * 60L * 60L * 1000L;

    // True when what came back isn't really the server talking: no connection, a timeout, the
    // server falling over (5xx), being told to slow down, or a page from something in between
    // (captive portals and proxies answer 200 with HTML).
    public static bool Unanswered(long code, bool finished, string text)
    {
        if (!finished) return true;
        if (code <= 0) return true;
        if (code >= 500) return true;
        if (code == 408 || code == 429) return true;
        string t = text == null ? "" : text.TrimStart();
        if (t.Length == 0) return code < 300;
        return t[0] == '<';
    }

    // The way to begin with: the one kept from last time while it's still fresh, else the first.
    public static int Start(int kept, long keptUntil, long now, int ways)
    {
        if (ways <= 0) return 0;
        if (kept >= 0 && kept < ways && now < keptUntil) return kept;
        return 0;
    }

    // The way after this one, round to the first again.
    public static int Next(int way, int ways)
    {
        if (ways <= 0) return 0;
        int next = way + 1;
        if (next >= ways || next < 0) next = 0;
        return next;
    }

    // Whether a way that just worked should be written down: a different way from the kept one, or
    // the kept one past half its keeping.
    public static bool Note(int way, int kept, long keptUntil, long now)
    {
        if (way < 0) return false;
        if (way != kept) return true;
        return keptUntil - now < KeepMs / 2;
    }
}
