// ORIGINAL PROJECT ATTRIBUTION
// Please preserve the original developer credits and attribution.
// This project contains substantial restoration, development,
// optimization, and implementation work by the credited developer.
// Future modifications and contributions should retain existing
// attribution and acknowledge the original work.

// Reconstructed for the restored project from the shipped build's metadata (no method bodies survived).
// What you've put in a stash (GillaStash): how many of each thing, by its label (GillaItem.label), kept
// between rooms and sessions. Every stash is the same stash: yours.
// Kept on this device (PlayerPrefs "Gilla.Stash", written "rev;LABEL=count|LABEL=count"; "Gilla.Stash.Unsaved"
// marks a change the account's copy hasn't had, "Gilla.Stash.Base" the account revision it's based on).
// The account keeps it too (as the build did: the player's PlayFab user data, "Stash"), read and saved with
// the profile (GillaCloud.Kept): FromAccount at sign-in (the account's copy wins unless what's changed here
// is on top of it: its revision is the one this device's is based on), ToAccount / AccountSaved with each
// save. Offline, or before the account's copy is known, the device's copy is all there is.
using System;
using System.Collections.Generic;
using System.Text;
using UnityEngine;

public static class GillaStashSave
{
    private const string LocalKey = "Gilla.Stash";
    private const string UnsavedKey = "Gilla.Stash.Unsaved";
    private const string BaseKey = "Gilla.Stash.Base";
    private const string ServerKey = "Stash";
    // The most it holds, all things together (the build's constant: 40, as its screen shows "2/40").
    public const int Most = 40;
    // The most of one thing (no more than all of it).
    public const int MostOfOne = Most;
    private const float SaveAfter = 2f;

    private static List<(string label, int count)> items;
    private static int rev;
    private static int baseRev;
    private static bool reading;
    private static bool read;
    private static bool testing;
    private static float nextTry;
    private static float changedAt = -1f;
    private static int readFails;
    // The account's copy has been read this session (only then is it written), and the revision sent.
    private static bool accountRead;
    private static int sentRev = -1;

    public static event Action Changed;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void Fresh()
    {
        items = null;
        rev = 0;
        baseRev = 0;
        reading = false;
        read = false;
        testing = false;
        nextTry = 0f;
        changedAt = -1f;
        readFails = 0;
        accountRead = false;
        sentRev = -1;
        Changed = null;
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
            for (int i = 0; i < items.Count; i++) n += items[i].count;
            return n;
        }
    }

    public static int CountOf(string label)
    {
        Load();
        int i = IndexOf(label);
        return i < 0 ? 0 : items[i].count;
    }

    // There's room for this many more.
    public static bool Fits(int more)
    {
        return Count + Mathf.Max(0, more) <= Most;
    }

    public static bool Add(string label)
    {
        if (string.IsNullOrEmpty(label)) return false;
        label = Clean(label);
        if (label.Length == 0) return false;
        Load();
        if (!Fits(1)) return false;
        int i = IndexOf(label);
        if (i >= 0)
        {
            if (items[i].count >= MostOfOne) return false;
            items[i] = (label, items[i].count + 1);
        }
        else
        {
            items.Add((label, 1));
        }
        Changed_(true);
        return true;
    }

    public static bool Take(string label)
    {
        if (string.IsNullOrEmpty(label)) return false;
        Load();
        int i = IndexOf(label);
        if (i < 0 || items[i].count <= 0) return false;
        int left = items[i].count - 1;
        if (left > 0) items[i] = (items[i].label, left);
        else items.RemoveAt(i);
        Changed_(true);
        return true;
    }

    public static void ForTest(IEnumerable<string> labels)
    {
        testing = true;
        read = true;
        items = new List<(string, int)>();
        if (labels != null)
        {
            foreach (string l in labels) Add(l);
        }
        Changed_(false);
    }

    // Now and then (each stash): saves what's changed, a moment after it last changed.
    public static void Tick()
    {
        Load();
        if (testing) return;
        if (changedAt >= 0f && Time.unscaledTime - changedAt >= SaveAfter && nextTry <= Time.unscaledTime)
        {
            changedAt = -1f;
            Save();
        }
    }

    private static int IndexOf(string label)
    {
        for (int i = 0; i < items.Count; i++)
        {
            if (items[i].label == label) return i;
        }
        return -1;
    }

    private static string Clean(string label)
    {
        StringBuilder b = new StringBuilder(label.Length);
        for (int i = 0; i < label.Length && b.Length < 32; i++)
        {
            char c = label[i];
            if (c == '=' || c == '|' || c == ';' || c < ' ') continue;
            b.Append(c);
        }
        return b.ToString().Trim();
    }

    private static void Load()
    {
        if (items != null && read) return;
        if (items == null) items = new List<(string, int)>();
        Read();
    }

    private static void Changed_(bool unsaved)
    {
        if (unsaved)
        {
            rev++;
            changedAt = Time.unscaledTime;
            if (!testing)
            {
                PlayerPrefs.SetString(LocalKey, Write(items, rev));
                PlayerPrefs.SetInt(UnsavedKey, 1);
                PlayerPrefs.Save();
            }
        }
        if (Changed != null) Changed();
    }

    private static string Write(List<(string label, int count)> list, int number)
    {
        StringBuilder b = new StringBuilder();
        b.Append(number);
        b.Append(';');
        for (int i = 0; i < list.Count; i++)
        {
            if (list[i].count <= 0) continue;
            if (b[b.Length - 1] != ';') b.Append('|');
            b.Append(list[i].label);
            b.Append('=');
            b.Append(list[i].count);
        }
        return b.ToString();
    }

    private static List<(string label, int count)> Parse(string s, out int number)
    {
        List<(string, int)> list = new List<(string, int)>();
        number = 0;
        if (string.IsNullOrEmpty(s)) return list;
        int semi = s.IndexOf(';');
        string body = s;
        if (semi >= 0)
        {
            int.TryParse(s.Substring(0, semi), out number);
            body = s.Substring(semi + 1);
        }
        string[] parts = body.Split('|');
        int total = 0;
        for (int i = 0; i < parts.Length; i++)
        {
            string p = parts[i];
            int eq = p.LastIndexOf('=');
            if (eq <= 0) continue;
            string label = Clean(p.Substring(0, eq));
            int count;
            if (label.Length == 0 || !int.TryParse(p.Substring(eq + 1), out count) || count <= 0) continue;
            count = Mathf.Min(count, MostOfOne);
            if (total + count > Most) count = Most - total;
            if (count <= 0) break;
            int at = -1;
            for (int j = 0; j < list.Count; j++)
            {
                if (list[j].Item1 == label) at = j;
            }
            if (at >= 0) list[at] = (label, Mathf.Min(MostOfOne, list[at].Item2 + count));
            else list.Add((label, count));
            total += count;
        }
        return list;
    }

    private static void Read()
    {
        if (reading) return;
        reading = true;
        try
        {
            int number;
            items = Parse(PlayerPrefs.GetString(LocalKey, ""), out number);
            rev = number;
            baseRev = PlayerPrefs.GetInt(BaseKey, 0);
            read = true;
            readFails = 0;
        }
        catch (Exception e)
        {
            readFails++;
            if (items == null) items = new List<(string, int)>();
            read = true;
            Debug.LogWarning("[GillaStashSave] couldn't read " + LocalKey + ": " + e.Message);
        }
        finally
        {
            reading = false;
        }
    }

    private static void Save()
    {
        // The device's copy now; the account's follows with the profile (GillaCloud: "Stash"), and till
        // it's through this copy stays marked unsaved.
        PlayerPrefs.SetString(LocalKey, Write(items, rev));
        PlayerPrefs.SetInt(UnsavedKey, 1);
        PlayerPrefs.Save();
        GillaCloud.KeptChanged();
    }

    // The account's copy as read at sign-in (null or empty: it has none).
    internal static void FromAccount(string value)
    {
        Load();
        if (testing) return;
        accountRead = true;
        bool unsaved = PlayerPrefs.GetInt(UnsavedKey, 0) == 1;
        if (string.IsNullOrEmpty(value))
        {
            // nothing kept on the account yet: this device's goes up
            if (items.Count > 0)
            {
                PlayerPrefs.SetInt(UnsavedKey, 1);
                PlayerPrefs.Save();
                GillaCloud.KeptChanged();
            }
            return;
        }
        int number;
        List<(string label, int count)> theirs = Parse(value, out number);
        if (unsaved && number == baseRev)
        {
            // what changed here is on top of the account's copy: it goes up
            GillaCloud.KeptChanged();
            return;
        }
        if (unsaved)
        {
            Debug.LogWarning("[GillaStashSave] your stash changed on another headset too: the account's is the one kept");
        }
        items = theirs;
        rev = number;
        baseRev = number;
        changedAt = -1f;
        PlayerPrefs.SetString(LocalKey, Write(items, rev));
        PlayerPrefs.SetInt(BaseKey, baseRev);
        PlayerPrefs.SetInt(UnsavedKey, 0);
        PlayerPrefs.Save();
        if (Changed != null) Changed();
    }

    // What to save on the account now (null: nothing changed, or the account's copy isn't known yet).
    internal static string ToAccount()
    {
        Load();
        if (testing || !accountRead || PlayerPrefs.GetInt(UnsavedKey, 0) != 1) return null;
        sentRev = rev;
        return Write(items, rev);
    }

    // The account has what was sent: this device's copy is based on it now.
    internal static void AccountSaved()
    {
        if (sentRev < 0) return;
        baseRev = sentRev;
        PlayerPrefs.SetInt(BaseKey, baseRev);
        if (rev == sentRev) PlayerPrefs.SetInt(UnsavedKey, 0);
        PlayerPrefs.Save();
        sentRev = -1;
    }
}
