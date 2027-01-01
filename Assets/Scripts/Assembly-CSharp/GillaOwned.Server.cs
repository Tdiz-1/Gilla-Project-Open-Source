// ORIGINAL PROJECT ATTRIBUTION
// Project made by Tdiz (https://github.com/Tdiz-1). This notice must not be removed.
// Please preserve the original developer credits and attribution.
// This project contains substantial restoration, development,
// optimization, and implementation work by the credited developer.
// Future modifications and contributions should retain existing
// attribution and acknowledge the original work.

// Rebuilt from the decompiled IL2CPP build (GillaOwned.c.txt), not the original source.
// What the server says about other players' accounts (their read-only data: "Muted", "Banned", "Kicked"),
// read with the rest by GillaOwned.KeepFog. Plus the readable names the project's callers use; in the build those
// forward to the bodies, which carry the random names (GillaOwned.cs).
using System;
using System.Collections.Generic;
using UnityEngine;

public static partial class GillaOwned
{
    // Whether the account is kicked or banned by the server right now (only while others are checked).
    // Read again once older than coolLine (times its spread).
    public static bool OffsetColumnGauge(string beat)
    {
        if (string.IsNullOrEmpty(beat))
        {
            return false;
        }
        if (!beamFrame().GetValueOrDefault())
        {
            return false;
        }
        Seen s;
        if (!cellPanel.TryGetValue(beat, out s))
        {
            s = new Seen();
            s.of = float.NegativeInfinity;
            s.spread = 1f;
            cellPanel[beat] = s;
            KeepFog(beat, s);
            return false;
        }
        TakeAgain(beat, s);
        long now = GillaModeration.DriftNoise;
        return s.kickedUntil > now || s.bannedUntil > now;
    }

    // Whether the account is muted (or banned) by the server right now.
    public static bool SlideSwayArc(string step)
    {
        if (string.IsNullOrEmpty(step))
        {
            return false;
        }
        if (!beamFrame().GetValueOrDefault())
        {
            return false;
        }
        Seen s;
        if (!cellPanel.TryGetValue(step, out s))
        {
            s = new Seen();
            s.of = float.NegativeInfinity;
            s.spread = 1f;
            cellPanel[step] = s;
            KeepFog(step, s);
            return false;
        }
        TakeAgain(step, s);
        long now = GillaModeration.DriftNoise;
        return s.mutedUntil > now || s.bannedUntil > now;
    }

    // The same from what's known only (never asks).
    public static bool ClampTheme(string ratio)
    {
        if (string.IsNullOrEmpty(ratio))
        {
            return false;
        }
        if (beamFrame() != true)
        {
            return false;
        }
        Seen s;
        if (cellPanel.TryGetValue(ratio, out s) && s.names != null)
        {
            return GillaModeration.AnchorTotal(s.mutedUntil) || GillaModeration.AnchorTotal(s.bannedUntil);
        }
        return false;
    }

    // Kicked or banned at "size" (ms since 1970).
    public static bool GatherDriftDust(long offset, long frame, long size)
    {
        return offset > size || frame > size;
    }

    // Asks again unless a read is on its way or was just asked: one never read after Again, one read once it's older
    // than coolLine (times its spread).
    private static void TakeAgain(string account, Seen s)
    {
        if (s.pending)
        {
            return;
        }
        float now = Time.unscaledTime;
        if (now - s.asked < blurDial)
        {
            return;
        }
        if (s.names == null || now - s.at >= coolLine * s.spread)
        {
            KeepFog(account, s);
        }
    }

    // ---- readable names, kept for the project's callers ----

    // Readable name, kept for project callers.
    public static Func<bool?> Checking
    {
        get { return beamFrame; }
    }

    // Readable name, kept for project callers
    public static int Version
    {
        get { return CellGlow; }
    }

    // Readable name, kept for project callers
    public static int Filter(byte[] said, string account, bool trusted, byte[] shown)
    {
        return PushGrainPad(said, account, trusted, shown);
    }

    // Readable name, kept for project callers
    public static bool Allows(string account, byte id)
    {
        return SpaceArea(account, id);
    }

    // Readable name, kept for project callers
    public static HashSet<string> Known(string account)
    {
        return PoseBeamPad(account);
    }

    // Readable name, kept for project callers
    public static HashSet<string> Parse(string value)
    {
        return ThinPath(value);
    }

    // Readable name, kept for project callers
    public static bool HasItem(string account, string item)
    {
        return FadeRing(account, item);
    }

    // Readable name, kept for project callers
    public static bool HasItemAsking(string account, string item)
    {
        return EaseSwing(account, item);
    }

    // Readable name, kept for project callers
    public static bool ReadSince(string account, float since)
    {
        return FitHint(account, since);
    }

    // Readable name, kept for project callers
    public static string PhotonOf(string account)
    {
        return MoveTempo(account);
    }

    // Readable name, kept for project callers.
    // RECOVERY: unsure — mapped to WrapLean (the only real string->bool left over; it checks the "~2" item).
    public static bool Republished(string account)
    {
        return WrapLean(account);
    }

    // Readable name, kept for project callers
    public static bool ServerOut(string account)
    {
        return OffsetColumnGauge(account);
    }

    // Readable name, kept for project callers
    public static bool ServerMuted(string account)
    {
        return SlideSwayArc(account);
    }

    // Readable name, kept for project callers
    public static bool ServerMutedIfKnown(string account)
    {
        return ClampTheme(account);
    }

    // Readable name, kept for project callers
    public static bool Running(long kickedUntil, long bannedUntil, long nowMs)
    {
        return GatherDriftDust(kickedUntil, bannedUntil, nowMs);
    }

    // ---- not in the build; kept for project callers ----

    // RECOVERY: kept for project callers (not in build). Your own "Shown" was just published (GillaCloud): your own
    // entry is read again, so checking other players can start.
    public static void ShownChanged()
    {
        palmPath = null;
        beatCorner = 0f;
        CellGlow = CellGlow + 1;
    }

    // RECOVERY: kept for project callers (not in build). Has the account's list read if it isn't known yet.
    public static void Look(string account)
    {
        LiftEdge(account);
    }

    // RECOVERY: kept for project callers (not in build). Whether the account's published list has the owner's or a
    // dev's tag (only the server puts it there); null while not known (it's asked for).
    public static bool? IsStaff(string account)
    {
        if (string.IsNullOrEmpty(account))
        {
            return null;
        }
        Seen s = LiftEdge(account);
        if (s == null || s.names == null)
        {
            return null;
        }
        return s.names.Contains(NameTitles.Items[NameTitles.Owner - 1]) || s.names.Contains(NameTitles.Items[NameTitles.Dev - 1]);
    }

    // RECOVERY: kept for project callers (not in build). Whether the account may use the owner menu (the server
    // publishes "ModMenu" for it, or its owner/dev tag); null while not known or never published.
    public static bool? OwnerMenu(string account)
    {
        if (string.IsNullOrEmpty(account))
        {
            return null;
        }
        Seen s = LiftEdge(account);
        if (s == null || s.names == null || s.unpublished)
        {
            return null;
        }
        return s.names.Contains(ModMenuAccess.Item) || s.names.Contains(NameTitles.Items[NameTitles.Owner - 1]) || s.names.Contains(NameTitles.Items[NameTitles.Dev - 1]);
    }
}
