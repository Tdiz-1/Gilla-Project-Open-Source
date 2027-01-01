// ORIGINAL PROJECT ATTRIBUTION
// Project made by Tdiz (https://github.com/Tdiz-1). This notice must not be removed.
// Please preserve the original developer credits and attribution.
// This project contains substantial restoration, development,
// optimization, and implementation work by the credited developer.
// Future modifications and contributions should retain existing
// attribution and acknowledge the original work.

// Rebuilt from the decompiled build (ISIL), method by method.
// What you've put in a stash (GillaStash): how many of each thing, by its label (GillaItem.label), kept
// between rooms and sessions. Every stash is the same stash: yours.
// Kept on this device (PlayerPrefs "Gilla.Stash", written "rev|LABEL=count|LABEL=count"; "Gilla.Stash.Unsaved"
// marks a change the account hasn't had, "Gilla.Stash.Base"/"Gilla.Stash.BaseText" the account copy it's based
// on, "Gilla.Stash.Sent" the last copy sent). The account keeps it too, in the player's PlayFab user data
// ("Stash"): read once signed in, saved a moment after each change. If both changed, the two are merged
// against the copy they were both based on.
using System;
using System.Collections.Generic;
using System.Text;
using PlayFab;
using PlayFab.ClientModels;
using UnityEngine;

public static class GillaStashSave
{
    // The most it holds, all things together (the build's Fits: count + more < 41).
    public const int Most = 40;
    // The most of one thing (no more than all of it).
    // RECOVERY: kept for project callers (not in build) - the build only limits the total.
    public const int MostOfOne = Most;

    private static List<(string label, int count)> items;
    private static int rev;
    private static int baseRev;
    private static bool reading;
    private static bool read;
    private static bool testing;
    private static bool saving;
    private static float nextTry;
    private static float changedAt;
    private static int readFails;
    private static int tickedAt = -1;
    private static float unsavedReadAt = -1f;
    private static bool unsavedWas;

    public static event Action Changed;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void Fresh()
    {
        items = null;
        reading = false;
        read = false;
        testing = false;
        saving = false;
        nextTry = 0f;
        changedAt = 0f;
        readFails = 0;
        rev = 0;
        baseRev = 0;
    }

    public static IReadOnlyList<(string label, int count)> Items
    {
        get
        {
            Load();
            return items;
        }
    }

    // How many things in all.
    public static int Count
    {
        get
        {
            Load();
            int n = 0;
            foreach ((string label, int count) item in items) n += item.count;
            return n;
        }
    }

    // Why the stash can't be used just now (null: it can).
    public static string NotReady
    {
        get
        {
            if (testing) return null;
            if (!GillaCloud.BeatStyle || !PlayFabSettings.staticPlayer.IsClientLoggedIn()) return "NOT SIGNED IN";
            if (!read) return "LOADING YOUR STASH";
            return saving ? "SAVING - ONE MOMENT" : null;
        }
    }

    public static int CountOf(string label)
    {
        Load();
        foreach ((string label, int count) item in items)
        {
            if (item.label == label) return item.count;
        }
        return 0;
    }

    // There's room for this many more.
    public static bool Fits(int more)
    {
        return Count + more < Most + 1;
    }

    public static bool Add(string label)
    {
        if (string.IsNullOrEmpty(label) || label.IndexOf('|') >= 0 || label.IndexOf('=') >= 0) return false;
        if (!Fits(1)) return false;
        Load();
        int i = items.FindIndex(x => x.label == label);
        if (i >= 0)
        {
            items[i] = (label, items[i].count + 1);
        }
        else
        {
            if (items.Count > 63) return false;
            items.Add((label, 1));
        }
        Changed_(true);
        return true;
    }

    public static bool Take(string label)
    {
        Load();
        int i = items.FindIndex(x => x.label == label);
        if (i < 0) return false;
        (string label, int count) item = items[i];
        if (item.count < 2) items.RemoveAt(i);
        else items[i] = (label, item.count - 1);
        Changed_(true);
        return true;
    }

    // Takes one out and saves it on the account straight away; done(false): it didn't save, so it's put back.
    public static bool TakeConfirmed(string label, Action<bool> done)
    {
        if (NotReady != null) return false;
        if (!Take(label)) return false;
        if (testing)
        {
            if (done != null) done(true);
            return true;
        }
        Save(ok =>
        {
            if (!ok) Add(label);
            if (done != null) done(ok);
        });
        return true;
    }

    // Each stash, each frame (once a frame however many): reads the account's copy once signed in, and
    // saves what's changed, two seconds after it last changed.
    public static void Tick()
    {
        if (testing) return;
        if (tickedAt == Time.frameCount) return;
        tickedAt = Time.frameCount;
        if (!GillaCloud.BeatStyle || !PlayFabSettings.staticPlayer.IsClientLoggedIn())
        {
            read = false;
            return;
        }
        if (!read)
        {
            if (reading || saving || Time.unscaledTime < nextTry) return;
            Read();
            return;
        }
        if (saving) return;
        if (Time.unscaledTime < nextTry) return;
        if (Time.unscaledTime - changedAt < 2f) return;
        if (!Unsaved()) return;
        Save();
    }

    // "Gilla.Stash.Unsaved", looked at no more than twice a second.
    private static bool Unsaved()
    {
        if (unsavedReadAt >= 0f && Time.unscaledTime - (unsavedReadAt + 0.5f) < 0f) return unsavedWas;
        unsavedReadAt = Time.unscaledTime;
        unsavedWas = PlayerPrefs.GetInt("Gilla.Stash.Unsaved", 0) == 1;
        return unsavedWas;
    }

    private static void Load()
    {
        if (items != null) return;
        items = Parse(PlayerPrefs.GetString("Gilla.Stash", ""), out rev);
        baseRev = PlayerPrefs.GetInt("Gilla.Stash.Base", 0);
    }

    private static void Changed_(bool unsaved)
    {
        PlayerPrefs.SetString("Gilla.Stash", Write(items, rev));
        if (unsaved)
        {
            PlayerPrefs.SetInt("Gilla.Stash.Unsaved", 1);
            changedAt = Time.unscaledTime;
            unsavedReadAt = -1f;
        }
        PlayerPrefs.Save();
        if (Changed != null) Changed();
    }

    private static string Write(List<(string label, int count)> list, int number)
    {
        StringBuilder b = new StringBuilder();
        b.Append(number);
        if (list != null)
        {
            foreach ((string label, int count) item in list)
            {
                if (item.count < 1) continue;
                b.Append('|').Append(item.label).Append('=').Append(item.count);
            }
        }
        return b.ToString();
    }

    private static List<(string, int)> Parse(string s, out int number)
    {
        number = 0;
        List<(string, int)> list = new List<(string, int)>();
        if (string.IsNullOrEmpty(s)) return list;
        string[] parts = s.Split('|');
        int.TryParse(parts[0], out number);
        if (parts.Length < 2) return list;
        int total = 0;
        for (int i = 1; i < parts.Length; i++)
        {
            if (list.Count >= 64) return list;
            string p = parts[i];
            int eq = p.LastIndexOf('=');
            if (eq < 1) continue;
            int count;
            if (!int.TryParse(p.Substring(eq + 1), out count)) continue;
            if (count < 1) continue;
            int room = Most - total;
            int n = count >= room ? room : count;
            if (room < 1) return list;
            list.Add((p.Substring(0, eq), n));
            total += n;
        }
        return list;
    }

    // Reads the account's copy (PlayFab user data "Stash").
    private static void Read()
    {
        reading = true;
        GetUserDataRequest request = new GetUserDataRequest();
        request.Keys = new List<string> { "Stash" };
        PlayFabClientAPI.GetUserData(request, ReadOk, ReadFailed);
    }

    private static void ReadOk(GetUserDataResult result)
    {
        reading = false;
        read = true;
        readFails = 0;
        Load();
        string text = "";
        UserDataRecord record;
        if (result != null && result.Data != null && result.Data.TryGetValue("Stash", out record) && record != null)
        {
            text = record.Value;
        }
        int theirRev;
        List<(string label, int count)> theirs = Parse(text, out theirRev);
        bool unsaved = PlayerPrefs.GetInt("Gilla.Stash.Unsaved", 0) == 1;
        if (!unsaved)
        {
            // Nothing new here: the account's copy is the one.
            items = theirs;
            rev = theirRev;
            baseRev = theirRev;
        }
        else if (theirRev > baseRev && text != PlayerPrefs.GetString("Gilla.Stash.Sent", ""))
        {
            // Changed here and on the account (another headset): take both changes, against the copy both
            // were based on.
            int baseNumber;
            List<(string label, int count)> bases = Parse(PlayerPrefs.GetString("Gilla.Stash.BaseText", ""), out baseNumber);
            List<string> labels = new List<string>();
            foreach ((string label, int count) item in theirs)
            {
                if (!labels.Contains(item.label)) labels.Add(item.label);
            }
            foreach ((string label, int count) item in items)
            {
                if (!labels.Contains(item.label)) labels.Add(item.label);
            }
            List<(string, int)> merged = new List<(string, int)>();
            foreach (string label in labels)
            {
                int n = Of(items, label) + Of(theirs, label) - Of(bases, label);
                if (n < 1) continue;
                if (merged.Count > 63) break;
                merged.Add((label, n));
            }
            items = merged;
            while (Count >= Most + 1 && items.Count > 0) items.RemoveAt(items.Count - 1);
        }
        // RECOVERY: unsure - the ISIL picks the larger of the two revisions here (a CSEL); read as Max.
        rev = Mathf.Max(rev, theirRev);
        baseRev = theirRev;
        PlayerPrefs.SetInt("Gilla.Stash.Base", baseRev);
        PlayerPrefs.SetString("Gilla.Stash.BaseText", text);
        Changed_(unsaved);
    }

    private static void ReadFailed(PlayFabError error)
    {
        reading = false;
        readFails++;
        nextTry = Time.unscaledTime + GillaBackoff.Retry(readFails, 20f, 120f);
        Debug.LogWarning("[GillaStashSave] couldn't read your stash: " + error.GenerateErrorReport());
    }

    private static int Of(List<(string label, int count)> list, string label)
    {
        foreach ((string label, int count) item in list)
        {
            if (item.label == label) return item.count;
        }
        return 0;
    }

    // Saves it on the account (PlayFab user data "Stash"); then(true) once it's there.
    private static void Save(Action<bool> then = null)
    {
        if (saving)
        {
            if (then != null) then(false);
            return;
        }
        Load();
        saving = true;
        int sending = rev + 1;
        string text = Write(items, sending);
        nextTry = Time.unscaledTime + GillaBackoff.Spread(20f, 0.25f);
        PlayerPrefs.SetString("Gilla.Stash.Sent", text);
        PlayerPrefs.Save();
        UpdateUserDataRequest request = new UpdateUserDataRequest();
        request.Data = new Dictionary<string, string>();
        request.Data.Add("Stash", text);
        PlayFabClientAPI.UpdateUserData(request, _ =>
        {
            saving = false;
            rev = sending;
            baseRev = sending;
            PlayerPrefs.SetInt("Gilla.Stash.Base", sending);
            PlayerPrefs.SetString("Gilla.Stash.BaseText", text);
            PlayerPrefs.SetString("Gilla.Stash", Write(items, rev));
            // Nothing changed while it was on its way: it's all saved.
            if (Write(items, sending) == text) PlayerPrefs.SetInt("Gilla.Stash.Unsaved", 0);
            unsavedReadAt = -1f;
            PlayerPrefs.Save();
            if (then != null) then(true);
        }, error =>
        {
            saving = false;
            Debug.LogWarning("[GillaStashSave] couldn't save your stash: " + error.GenerateErrorReport());
            if (then != null) then(false);
        });
    }

    // RECOVERY: kept for project callers (not in build). The build reads and saves the stash itself (Read /
    // Save above), not with GillaCloud's profile, so these hand nothing over.
    internal static void FromAccount(string value)
    {
    }

    // RECOVERY: kept for project callers (not in build): nothing goes up with the profile.
    internal static string ToAccount()
    {
        return null;
    }

    // RECOVERY: kept for project callers (not in build).
    internal static void AccountSaved()
    {
    }
}
