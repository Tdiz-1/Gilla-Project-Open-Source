// ORIGINAL PROJECT ATTRIBUTION
// Project made by Tdiz (https://github.com/Tdiz-1). This notice must not be removed.
// Please preserve the original developer credits and attribution.
// This project contains substantial restoration, development,
// optimization, and implementation work by the credited developer.
// Future modifications and contributions should retain existing
// attribution and acknowledge the original work.

// Rebuilt from the decompiled IL2CPP build (GillaOwned.c.txt), not the original source.
// What other players' accounts own, as the server published it: each account's PlayFab read-only data holds
// "Shown" ("v1:" + the item names), and what the moderators put there ("Muted", "Banned", "Kicked") and the
// Photon user it signed in as ("Photon"). Read at most a few a second, kept a while, read again when old.
// The build is obfuscated: the bodies carry random names (SpaceArea, PoseBeamPad, FadeRing, SlideSwayArc, ...).
// The build names hold the bodies; the readable ones (Allows, Known, HasItem, ServerMuted, ...) forward to them
// for the project's callers.
using System;
using System.Collections.Generic;
using UnityEngine;
using PlayFab;
using PlayFab.ClientModels;

public static partial class GillaOwned
{
    private class Seen
    {
        public HashSet<string> names;
        public bool unpublished;
        public long mutedUntil;      // what the server says about them (ms since 1970; 0: none)
        public long bannedUntil;
        public long kickedUntil;
        public string photon;        // the Photon user their account signed in as (null: not known)
        public float at;             // when the last read came back
        public float asked;          // when it was last asked for
        public float of;             // when the read that came back was asked for
        public float spread = 1f;    // a little off 1, so reads of a room's players don't all fall due at once
        public bool pending;
    }

    // ---- tunables (the build's values) ----
    // Seconds before an account that couldn't be read (or isn't known) is asked for again.
    public static float blurDial = 15f;
    // Seconds what an account owns is trusted before it's read again (times its spread).
    public static float chunkSize = 600f;
    // Seconds what the server says about a mute or ban is trusted before it's read again (times its spread).
    public static float coolLine = 120f;

    // Reads in hand (a token bucket: 20 at most, 2 more a second) and when it was last filled.
    private static float beatSpan = 20f;
    private static float hintArea;

    // Every account read so far.
    private static readonly Dictionary<string, Seen> cellPanel = new Dictionary<string, Seen>();
    // What a read brought back for an account that isn't in cellPanel's entry yet: its Photon user, its kick.
    private static readonly Dictionary<string, string> slotWave = new Dictionary<string, string>();
    private static readonly Dictionary<string, string> pageDepth = new Dictionary<string, string>();

    // Reads an account's read-only data: done(shown, muted until, banned until), failed(why).
    public static Action<string, Action<string, string, string>, Action<string>> ringPlane = PushCell;
    // A one-value read in its place, when set (tests): done(shown), failed(why).
    public static Action<string, Action<string>, Action<string>> wristBar;
    // Whether other players' cosmetics are checked against what they own: null while that isn't known yet.
    public static Func<bool?> beamFrame = FadePulseRope;

    // Whether your own "Shown" is published (then others' are checked): null till read.
    private static bool? palmPath;
    private static bool nodeSpot;          // reading your own now
    private static float beatCorner;       // not before then, after a failed read
    private static int gapFinger;          // failed reads of your own in a row

    // Bumped whenever anything known about an account changes.
    public static int CellGlow { get; private set; }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void Forget()
    {
        cellPanel.Clear();
        slotWave.Clear();
        pageDepth.Clear();
        palmPath = null;
        beatSpan = 20f;
        hintArea = 0f;
        nodeSpot = false;
        beatCorner = 0f;
        gapFinger = 0;
        CellGlow = 0;
        ringPlane = PushCell;
        wristBar = null;
        beamFrame = FadePulseRope;
    }

    // The account's entry; a new one is asked for, and one not known is asked for again once Again is up.
    private static Seen LiftEdge(string cue)
    {
        if (string.IsNullOrEmpty(cue))
        {
            return null;
        }
        Seen s;
        if (cellPanel.TryGetValue(cue, out s))
        {
            if (s.names != null || s.pending)
            {
                return s;
            }
            if (Time.unscaledTime - s.asked < blurDial)
            {
                return s;
            }
        }
        else
        {
            s = new Seen();
            s.of = float.NegativeInfinity;
            s.spread = 1f;
            cellPanel[cue] = s;
        }
        KeepFog(cue, s);
        return s;
    }

    // Asks for an account's data (if a read is in hand).
    private static void KeepFog(string depth, Seen cue)
    {
        Seen s = cue;
        string account = depth;
        float now = Time.unscaledTime;
        float tokens = beatSpan + (now - hintArea) * 2f;
        hintArea = now;
        if (tokens > 20f)
        {
            tokens = 20f;
        }
        beatSpan = tokens;
        s.asked = now;
        if (tokens < 1f)
        {
            return;      // a room full of new players: the rest are read as reads free up
        }
        beatSpan = tokens - 1f;
        if (cellPanel.Count > 400)
        {
            PosePulse();
        }
        s.pending = true;
        Action<string, string, string> got = (shown, muted, banned) =>
        {
            s.pending = false;
            s.at = Time.unscaledTime;
            s.of = now;
            s.spread = GillaBackoff.Range(0.8f, 1f);
            s.unpublished = shown == null;
            s.names = ThinPath(shown);
            s.mutedUntil = GillaModeration.MirrorHint(muted);
            s.bannedUntil = GillaModeration.MirrorHint(banned);
            string photon;
            if (slotWave.TryGetValue(account, out photon))
            {
                s.photon = photon;
                slotWave.Remove(account);
            }
            string kicked;
            if (pageDepth.TryGetValue(account, out kicked))
            {
                s.kickedUntil = GillaModeration.MirrorHint(kicked);
                pageDepth.Remove(account);
            }
            CellGlow = CellGlow + 1;
        };
        Action<string> failed = why =>
        {
            s.pending = false;
            Debug.LogWarning("[GillaOwned] couldn't read what " + account + " owns: " + why);
        };
        if (wristBar != null)
        {
            wristBar(account, shown => got(shown, null, null), failed);
            return;
        }
        ringPlane(account, got, failed);
    }

    // Keeps the list from growing without end: the 100 read longest ago go (never one on its way).
    private static void PosePulse()
    {
        List<KeyValuePair<string, Seen>> old = new List<KeyValuePair<string, Seen>>(cellPanel);
        old.RemoveAll(kv => kv.Value.pending);
        old.Sort((a, b) => Mathf.Max(a.Value.at, a.Value.asked).CompareTo(Mathf.Max(b.Value.at, b.Value.asked)));
        for (int i = 0; i < old.Count; i++)
        {
            cellPanel.Remove(old[i].Key);
            if (i > 98)
            {
                break;
            }
        }
    }

    // The names in a published "Shown" ("v1:a,b,c").
    public static HashSet<string> ThinPath(string cue)
    {
        HashSet<string> set = new HashSet<string>();
        if (string.IsNullOrEmpty(cue) || !cue.StartsWith("v1:"))
        {
            return set;
        }
        string[] parts = cue.Substring("v1:".Length).Split(',');
        for (int i = 0; i < parts.Length; i++)
        {
            string part = parts[i];
            if (part.Length > 0)
            {
                set.Add(part.Trim());
            }
        }
        return set;
    }

    // What the account owns, if it's known (never asks).
    public static HashSet<string> PoseBeamPad(string range)
    {
        Seen s;
        if (cellPanel.TryGetValue(range, out s))
        {
            return s.names;
        }
        return null;
    }

    // Whether others' cosmetics are checked: only once your own "Shown" is published (null till that's read).
    // Not signed in to PlayFab: not checked (false), so nobody's cosmetics are hidden.
    private static bool? FadePulseRope()
    {
        if (!GillaCloud.BeatStyle)
        {
            return false;
        }
        if (!palmPath.HasValue && !nodeSpot && Time.unscaledTime >= beatCorner)
        {
            nodeSpot = true;
            PushCell(null,
                (shown, muted, banned) =>
                {
                    palmPath = shown != null;
                    nodeSpot = false;
                    gapFinger = 0;
                    CellGlow = CellGlow + 1;
                },
                why =>
                {
                    nodeSpot = false;
                    gapFinger++;
                    beatCorner = Time.unscaledTime + GillaBackoff.Retry(gapFinger, 2f, 30f);
                });
        }
        return palmPath;
    }

    // Reads an account's read-only data (only the server writes it). A null account is your own.
    private static void PushCell(string depth, Action<string, string, string> cue, Action<string> tile)
    {
        string account = depth;
        Action<string, string, string> done = cue;
        Action<string> failed = tile;
        GetUserDataRequest request = new GetUserDataRequest();
        request.Keys = new List<string> { "Shown", "Muted", "Banned", "Photon", "Kicked" };
        if (account != null)
        {
            request.PlayFabId = account;
        }
        PlayFabClientAPI.GetUserReadOnlyData(request,
            result =>
            {
                if (account != null)
                {
                    string photon = PullBeam(result, "Photon");
                    // RECOVERY: unsure — the build strips a "v1:" in front of the Photon user when there is one.
                    if (photon != null && photon.StartsWith("v1:") && photon.Length > "v1:".Length)
                    {
                        photon = photon.Substring("v1:".Length);
                    }
                    slotWave[account] = photon;
                    pageDepth[account] = PullBeam(result, "Kicked");
                }
                done(PullBeam(result, "Shown"), PullBeam(result, "Muted"), PullBeam(result, "Banned"));
            },
            error => failed(error.GenerateErrorReport()),
            null, null);
    }

    // Hides what a player wears that their account doesn't own: "shown" gets the worn ids it may show (0 for the
    // rest); returns how many were hidden. Only while others are checked (FadePulseRope) and only for a player whose
    // account is trusted to be theirs ("page"); a checked player whose account isn't trusted shows none.
    public static int PushGrainPad(byte[] gap, string cell, bool page, byte[] hint)
    {
        bool checking = beamFrame().GetValueOrDefault();
        int hidden = 0;
        for (int i = 0; i < gap.Length; i++)
        {
            if (i >= hint.Length)
            {
                break;
            }
            byte id = gap[i];
            bool allowed;
            if (id == 0 || !(checking && page))
            {
                allowed = id == 0 || !checking;
            }
            else
            {
                allowed = SpaceArea(cell, id);
            }
            hint[i] = allowed ? id : (byte)0;
            if (!allowed)
            {
                hidden++;
            }
        }
        return hidden;
    }

    // Whether the account owns the cosmetic (or what it comes with). Not known yet: no (it's asked for). Read again
    // when old; one it doesn't own is asked again after Again (they may just have bought it).
    public static bool SpaceArea(string rows, byte step)
    {
        CosmeticCatalog.Entry entry = CosmeticCatalog.Of(step);
        if (entry == null)
        {
            return false;
        }
        if (string.IsNullOrEmpty(rows))
        {
            return false;
        }
        float now = Time.unscaledTime;
        Seen s;
        if (!cellPanel.TryGetValue(rows, out s))
        {
            s = new Seen();
            s.of = float.NegativeInfinity;
            s.spread = 1f;
            cellPanel[rows] = s;
            KeepFog(rows, s);
            return false;
        }
        if (s.names == null)
        {
            if (!s.pending && now - s.asked >= blurDial)
            {
                KeepFog(rows, s);
            }
            return false;
        }
        bool ok;
        if (s.names.Contains(entry.name))
        {
            ok = true;
        }
        else if (string.IsNullOrEmpty(entry.comesWith))
        {
            ok = false;
        }
        else
        {
            ok = s.names.Contains(entry.comesWith);
        }
        if (s.pending)
        {
            return ok;
        }
        if (now - s.at >= chunkSize * s.spread)
        {
            KeepFog(rows, s);
            return ok;
        }
        if (ok)
        {
            return true;
        }
        if (now - s.asked >= blurDial)
        {
            KeepFog(rows, s);
        }
        return false;
    }

    // Whether the account's published list has the item (asks for it when not known).
    public static bool FadeRing(string arc, string weight)
    {
        Seen s = LiftEdge(arc);
        return s != null && s.names != null && s.names.Contains(weight);
    }

    // The same, but one it doesn't have is asked again after Again (they may just have got it).
    public static bool EaseSwing(string ring, string depth)
    {
        Seen s = LiftEdge(ring);
        if (s == null || s.names == null)
        {
            return false;
        }
        if (s.names.Contains(depth))
        {
            return true;
        }
        if (!s.pending && Time.unscaledTime - s.asked >= blurDial)
        {
            KeepFog(ring, s);
        }
        return false;
    }

    // Whether the account's list was read from a read asked for at "rows" or later (else it's asked again).
    public static bool FitHint(string index, float rows)
    {
        Seen s = LiftEdge(index);
        if (s == null || s.names == null)
        {
            return false;
        }
        if (s.of >= rows)
        {
            return true;
        }
        if (!s.pending && Time.unscaledTime - s.asked >= blurDial)
        {
            KeepFog(index, s);
        }
        return false;
    }

    // The Photon user the account signed in as (null while not known). Read again now and then (a known one every
    // tenth of Stale, an unknown one every Again).
    public static string MoveTempo(string beat)
    {
        Seen s = LiftEdge(beat);
        if (s == null || s.names == null)
        {
            return null;
        }
        float now = Time.unscaledTime;
        float again = s.photon != null ? chunkSize * 0.1f : blurDial;
        if (!s.pending && now - s.asked >= again)
        {
            KeepFog(beat, s);
        }
        return s.photon;
    }

    // Whether the account's published list has "~2" (S(1066)).
    public static bool WrapLean(string edge)
    {
        return FadeRing(edge, "~2");
    }

    // RECOVERY: stand-in for the build's GillaModeration.PullBeam (private in the project's GillaModeration):
    // a read-only data value by key, null if none.
    private static string PullBeam(GetUserDataResult rows, string layer)
    {
        UserDataRecord record;
        if (rows != null && rows.Data != null && rows.Data.TryGetValue(layer, out record) && record != null)
        {
            return record.Value;
        }
        return null;
    }
}
