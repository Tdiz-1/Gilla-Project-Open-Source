// ORIGINAL PROJECT ATTRIBUTION
// Please preserve the original developer credits and attribution.
// This project contains substantial restoration, development,
// optimization, and implementation work by the credited developer.
// Future modifications and contributions should retain existing
// attribution and acknowledge the original work.

// Shipped-build additions to GillaOwned: what the server says about other players' accounts.
// Along with what an account shows (its published items), its read-only data (which only the
// server writes) can say it is muted or banned, and which Photon user it signed in as. These are
// read with the rest, at most a few reads a second, and kept for a while.
// With no such data on the title (this project's), nobody is ever server-muted and no Photon user
// is known: the reads just come back empty.
using System;
using System.Collections.Generic;
using UnityEngine;
using PlayFab;
using PlayFab.ClientModels;

public static partial class GillaOwned
{
    public const string MutedKey = "Muted";
    public const string BannedKey = "Banned";
    public const string PhotonKey = "Photon";
    // How long (s) what the server says about a mute is trusted before it's read again.
    public static float MuteStale = 120f;
    private const float AskBurst = 8f;       // reads that may go at once
    private const float AskRate = 2f;        // and then this many a second
    private const int MostSeen = 256;        // accounts kept (the oldest reads go first)

    private static readonly HashSet<string> photonRead = new HashSet<string>();
    private static float askTokens = AskBurst;
    private static float askTokensAt;
    private static float liveAgainAt;
    private static int liveFails;

    // Reads which Photon user an account signed in as: done(user id or null), failed(why).
    public static Action<string, Action<string>, Action<string>> ReadAccount = ReadPhotonFromPlayFab;

    // The Photon user the server saw this account sign in as (null: not known yet).
    public static string PhotonOf(string account)
    {
        Seen s;
        if (string.IsNullOrEmpty(account) || !seen.TryGetValue(account, out s))
        {
            return null;
        }
        return string.IsNullOrEmpty(s.photon) ? null : s.photon;
    }

    // Whether the account's published list has this item (false while it isn't known).
    public static bool HasItem(string account, string item)
    {
        if (string.IsNullOrEmpty(account) || string.IsNullOrEmpty(item))
        {
            return false;
        }
        HashSet<string> names = Known(account);
        return names != null && names.Contains(item);
    }

    // Whether the server has published this account's list (it was read, and it was there).
    public static bool Republished(string account)
    {
        Seen s;
        if (string.IsNullOrEmpty(account) || !seen.TryGetValue(account, out s))
        {
            return false;
        }
        return s.names != null && !s.unpublished;
    }

    // Muted by the moderators, as far as is known now (never asks: cheap enough for every frame).
    public static bool ServerMutedIfKnown(string account)
    {
        Seen s;
        if (string.IsNullOrEmpty(account) || !seen.TryGetValue(account, out s))
        {
            return false;
        }
        return MutedNow(s);
    }

    private static Seen Entry(string account)
    {
        Seen s;
        if (!seen.TryGetValue(account, out s))
        {
            Trim();
            s = new Seen();
            s.spread = UnityEngine.Random.Range(0f, Stale * 0.1f);
            seen[account] = s;
        }
        return s;
    }

    // Muted by the moderators (or banned), reading it again once what's known is old.
    public static bool ServerMuted(string account)
    {
        if (string.IsNullOrEmpty(account))
        {
            return false;
        }
        Seen s = Entry(account);
        float now = Time.unscaledTime;
        if (!s.pending && GillaCloud.SignedIn && now - s.asked >= Again)
        {
            bool stale = s.names == null || now - s.at >= MuteStale + s.spread;
            if (stale)
            {
                Ask(account, s);
            }
        }
        return MutedNow(s);
    }

    private static bool MutedNow(Seen s)
    {
        return GillaModeration.Still(s.mutedUntil) || GillaModeration.Still(s.bannedUntil);
    }

    // Keeps the list from growing without end: the oldest reads go (never one on its way).
    private static void Trim()
    {
        if (seen.Count < MostSeen)
        {
            return;
        }
        List<KeyValuePair<string, Seen>> old = new List<KeyValuePair<string, Seen>>();
        foreach (KeyValuePair<string, Seen> e in seen)
        {
            if (!e.Value.pending) old.Add(e);
        }
        old.Sort((a, b) => a.Value.at.CompareTo(b.Value.at));
        int drop = seen.Count - MostSeen * 3 / 4;
        for (int i = 0; i < old.Count && i < drop; i++)
        {
            seen.Remove(old[i].Key);
            photonRead.Remove(old[i].Key);
        }
        Version = Version + 1;
    }

    private static bool TakeAsk()
    {
        float now = Time.unscaledTime;
        askTokens = Mathf.Min(AskBurst, askTokens + Mathf.Max(0f, now - askTokensAt) * AskRate);
        askTokensAt = now;
        if (askTokens < 1f)
        {
            return false;
        }
        askTokens -= 1f;
        return true;
    }

    private static void ReadPhotonFromPlayFab(string account, Action<string> done, Action<string> failed)
    {
        if (!GillaCloud.SignedIn)
        {
            if (failed != null) failed("not signed in");
            return;
        }
        GetUserDataRequest request = new GetUserDataRequest();
        request.Keys = new List<string> { PhotonKey };
        if (account != null)
        {
            request.PlayFabId = account;
        }
        PlayFabClientAPI.GetUserReadOnlyData(request,
            result =>
            {
                if (done != null) done(ValueOf(result, PhotonKey));
            },
            error =>
            {
                if (failed != null) failed(error.GenerateErrorReport());
            },
            null, null);
    }
}
