// ORIGINAL PROJECT ATTRIBUTION
// Please preserve the original developer credits and attribution.
// This project contains substantial restoration, development,
// optimization, and implementation work by the credited developer.
// Future modifications and contributions should retain existing
// attribution and acknowledge the original work.

// Reconstructed from the IL2CPP build (decompiled, not the original source).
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
        public string photon;        // the Photon user their account signed in as (null: not read, "": none)
        public float at;
        public float asked;
        public float spread;         // a little extra on Stale, so reads of a room's players don't all fall due at once
        public bool pending;
    }

    public const string Key = "Shown";
    public const string Tag = "v1:";
    public static float Again = 15f;
    public static float Stale = 600f;
    private static readonly Dictionary<string, Seen> seen = new Dictionary<string, Seen>();
    private static bool? live;
    private static bool askingLive;
    // Reads an account's read-only data: done(what it shows, muted until, banned until), failed(why).
    public static Action<string, Action<string, string, string>, Action<string>> Read = ReadFromPlayFab;
    public static Func<bool?> Checking = CheckingNow;

    public static int Version { get; private set; }

    // Your own "Shown" was just published (GillaCloud.AskAdmin): checking other players starts now (it was off
    // while yours wasn't there), and your own entry is read again.
    public static void ShownChanged()
    {
        live = null;
        liveAgainAt = 0f;
        Version = Version + 1;
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void Forget()
    {
        seen.Clear();
        photonRead.Clear();
        live = null;
        askingLive = false;
        liveAgainAt = 0f;
        liveFails = 0;
        askTokens = AskBurst;
        askTokensAt = 0f;
        Version = 0;
        Read = ReadFromPlayFab;
        ReadAccount = ReadPhotonFromPlayFab;
        Checking = CheckingNow;
    }

    public static int Filter(byte[] said, string account, bool trusted, byte[] shown)
    {
        bool? checking = Checking();
        int count = 0;
        for (int i = 0; i < said.Length; i++)
        {
            if (i >= shown.Length)
            {
                return count;
            }
            byte id = said[i];
            bool allowed = checking != true;
            if (id == 0)
            {
                allowed = true;
            }
            if (id != 0 && checking == true && trusted)
            {
                allowed = Allows(account, id);
            }
            shown[i] = allowed ? id : (byte)0;
            if (!allowed)
            {
                count++;
            }
        }
        return count;
    }

    public static bool Allows(string account, byte id)
    {
        var entry = CosmeticCatalog.Of(id);
        if (entry == null)
        {
            return false;
        }
        if (string.IsNullOrEmpty(account))
        {
            return false;
        }
        float now = Time.unscaledTime;
        Seen s;
        bool ok;
        if (seen.TryGetValue(account, out s))
        {
            if (s.names != null)
            {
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
                if (now - s.at < Stale + s.spread)
                {
                    if (ok)
                    {
                        return true;
                    }
                    if (now - s.asked < Again)
                    {
                        return false;
                    }
                }
                Ask(account, s);
                return ok;
            }
            if (s.pending)
            {
                return false;
            }
            if (now - s.asked < Again)
            {
                return false;
            }
        }
        else
        {
            s = Entry(account);
        }
        ok = false;
        Ask(account, s);
        return ok;
    }

    // Has the account's published list read if it isn't known yet (and isn't being read, or just was).
    public static void Look(string account)
    {
        if (string.IsNullOrEmpty(account)) return;
        Seen s;
        if (seen.TryGetValue(account, out s))
        {
            if (s.names != null || s.pending || Time.unscaledTime - s.asked < Again) return;
        }
        else
        {
            s = Entry(account);
        }
        Ask(account, s);
    }

    // Whether that account is the owner or a dev (its published list has their tag; the server alone puts
    // it there). Null while its list isn't known yet (it's asked for).
    public static bool? IsStaff(string account)
    {
        if (string.IsNullOrEmpty(account)) return null;
        HashSet<string> known = Known(account);
        if (known == null)
        {
            Look(account);
            return null;
        }
        return known.Contains(NameTitles.Items[NameTitles.Owner - 1]) || known.Contains(NameTitles.Items[NameTitles.Dev - 1]);
    }

    // Whether that account may use the owner menu: the server publishes "ModMenu" for every account it gives the
    // menu (owner, dev and admin; owners and devs get their tag too). Null while its list isn't known, or if it
    // has never been published (that says nothing either way).
    public static bool? OwnerMenu(string account)
    {
        if (string.IsNullOrEmpty(account)) return null;
        HashSet<string> known = Known(account);
        if (known == null)
        {
            Look(account);
            return null;
        }
        Seen s;
        if (seen.TryGetValue(account, out s) && s.unpublished) return null;
        return known.Contains(ModMenuAccess.Item) || known.Contains(NameTitles.Items[NameTitles.Owner - 1]) || known.Contains(NameTitles.Items[NameTitles.Dev - 1]);
    }

    public static HashSet<string> Known(string account)
    {
        Seen s;
        if (seen.TryGetValue(account, out s))
        {
            return s.names;
        }
        return null;
    }

    private static void Ask(string account, Seen s)
    {
        if (!TakeAsk())
        {
            return;      // a room full of new players: the rest are read as reads free up
        }
        s.asked = Time.unscaledTime;
        s.pending = true;
        Action<string, string, string> got = (value, muted, banned) =>
        {
            s.pending = false;
            s.at = Time.unscaledTime;
            s.unpublished = value == null;
            s.names = Parse(value);
            s.mutedUntil = GillaModeration.UntilOf(muted);
            s.bannedUntil = GillaModeration.UntilOf(banned);
            Version = Version + 1;
        };
        Read(account, got,
            error =>
            {
                s.pending = false;
                Debug.LogWarning("[GillaOwned] couldn't read what " + account + " owns: " + error);
            });
        if (s.photon == null && ReadAccount != null && photonRead.Add(account))
        {
            ReadAccount(account,
                value =>
                {
                    s.photon = value ?? "";
                    Version = Version + 1;
                },
                error => photonRead.Remove(account));
        }
    }

    public static HashSet<string> Parse(string value)
    {
        HashSet<string> set = new HashSet<string>();
        if (!string.IsNullOrEmpty(value))
        {
            if (value.StartsWith(Tag))
            {
                string[] parts = value.Substring(Tag.Length).Split(',', StringSplitOptions.None);
                for (int i = 0; i < parts.Length; i++)
                {
                    string part = parts[i];
                    if (part.Length > 0)
                    {
                        set.Add(part.Trim());
                    }
                }
            }
        }
        return set;
    }

    private static bool? CheckingNow()
    {
        if (!GillaCloud.SignedIn)
        {
            return new bool?(false);
        }
        if (!live.HasValue && !askingLive && liveAgainAt <= Time.unscaledTime)
        {
            askingLive = true;
            ReadFromPlayFab(null,
                (value, muted, banned) =>
                {
                    live = new bool?(value != null);
                    askingLive = false;
                    liveFails = 0;
                    Version = Version + 1;
                },
                error =>
                {
                    askingLive = false;
                    liveFails++;
                    liveAgainAt = Time.unscaledTime + Mathf.Min(300f, 10f * Mathf.Pow(2f, Mathf.Min(liveFails, 5)));
                });
        }
        return live;
    }

    // What an account shows (Key), and what the server has on it (MutedKey, BannedKey), from its
    // read-only data (only the server writes it). A null account is your own.
    private static void ReadFromPlayFab(string account, Action<string, string, string> done, Action<string> failed)
    {
        GetUserDataRequest request = new GetUserDataRequest();
        List<string> keys = new List<string>();
        keys.Add(Key);
        keys.Add(MutedKey);
        keys.Add(BannedKey);
        request.Keys = keys;
        if (account != null)
        {
            request.PlayFabId = account;
        }
        PlayFabClientAPI.GetUserReadOnlyData(request,
            result =>
            {
                done(ValueOf(result, Key), ValueOf(result, MutedKey), ValueOf(result, BannedKey));
            },
            error => failed(error.GenerateErrorReport()),
            null, null);
    }

    private static string ValueOf(GetUserDataResult result, string key)
    {
        UserDataRecord record;
        if (result != null && result.Data != null && result.Data.TryGetValue(key, out record) && record != null)
        {
            return record.Value;
        }
        return null;
    }
}
