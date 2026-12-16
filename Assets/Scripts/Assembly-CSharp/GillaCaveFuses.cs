// ORIGINAL PROJECT ATTRIBUTION
// Please preserve the original developer credits and attribution.
// This project contains substantial restoration, development,
// optimization, and implementation work by the credited developer.
// Future modifications and contributions should retain existing
// attribution and acknowledge the original work.

// Reconstructed for the restored project from the shipped build's metadata (no method bodies survived).
// Which of the dig site's fuse box holders you've put your fuse in (GillaFuseBox), a bit each: once both
// are in, the box's button opens the dig site's door for you, for good.
// Kept on this device (PlayerPrefs "Gilla.CaveFuses"; "Gilla.CaveFuses.Unsaved" marks a change the
// account's copy hasn't had). The account keeps it too (as the build did: the player's PlayFab user data,
// "CaveFuses"), read and saved with the profile (GillaCloud.Kept): a fuse in on either copy is in (they're
// put in for good), so the two are joined at sign-in and the join goes up.
using System;
using UnityEngine;

public static class GillaCaveFuses
{
    private const string LocalKey = "Gilla.CaveFuses";
    private const string UnsavedKey = "Gilla.CaveFuses.Unsaved";
    private const string ServerKey = "CaveFuses";
    // The box's holders.
    public const int Sockets = 2;
    private const int AllBits = (1 << Sockets) - 1;
    private const float RetryEvery = 30f;

    private static int bits;
    private static bool reading;
    private static bool read;
    private static bool testing;
    private static float nextTry;
    private static int readFails;
    private static bool accountRead;
    private static int sentBits = -1;

    public static event Action Changed;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void Fresh()
    {
        bits = 0;
        reading = false;
        read = false;
        testing = false;
        nextTry = 0f;
        readFails = 0;
        accountRead = false;
        sentBits = -1;
        Changed = null;
    }

    public static int Bits
    {
        get
        {
            if (!read) Read();
            return bits;
        }
    }

    public static bool In(int socket)
    {
        if (socket < 0 || socket >= Sockets) return false;
        return ((Bits >> socket) & 1) != 0;
    }

    public static bool AllIn
    {
        get { return (Bits & AllBits) == AllBits; }
    }

    // How many are in.
    public static int Done
    {
        get
        {
            int b = Bits & AllBits;
            int n = 0;
            while (b != 0)
            {
                n += b & 1;
                b >>= 1;
            }
            return n;
        }
    }

    // Your fuse went into this holder.
    public static void Put(int socket)
    {
        if (socket < 0 || socket >= Sockets) return;
        Set(Bits | (1 << socket), true);
    }

    // Now and then (GillaFuseBox): reads it if it hasn't been, saves it if it's changed.
    public static void Tick()
    {
        if (!read) Read();
        if (testing || Time.unscaledTime < nextTry) return;
        if (PlayerPrefs.GetInt(UnsavedKey, 0) == 1)
        {
            nextTry = Time.unscaledTime + RetryEvery;
            Save();
        }
    }

    public static void ForTest(int to)
    {
        testing = true;
        read = true;
        Set(to & AllBits, false);
    }

    private static void Set(int to, bool unsaved)
    {
        to &= AllBits;
        if (to == bits && read) return;
        bits = to;
        if (!testing)
        {
            PlayerPrefs.SetInt(LocalKey, bits);
            if (unsaved) PlayerPrefs.SetInt(UnsavedKey, 1);
            PlayerPrefs.Save();
        }
        if (Changed != null) Changed();
        if (unsaved && !testing) Save();
    }

    private static void Read()
    {
        if (reading) return;
        reading = true;
        try
        {
            bits = PlayerPrefs.GetInt(LocalKey, 0) & AllBits;
            read = true;
            readFails = 0;
        }
        catch (Exception e)
        {
            readFails++;
            Debug.LogWarning("[GillaCaveFuses] couldn't read " + LocalKey + ": " + e.Message);
        }
        finally
        {
            reading = false;
        }
    }

    private static void Save()
    {
        // The device's copy now; the account's follows with the profile (GillaCloud: "CaveFuses"), and till
        // it's through this copy stays marked unsaved.
        PlayerPrefs.SetInt(LocalKey, bits & AllBits);
        PlayerPrefs.SetInt(UnsavedKey, 1);
        PlayerPrefs.Save();
        GillaCloud.KeptChanged();
    }

    // The account's copy as read at sign-in (null or empty: none): joined with this device's.
    internal static void FromAccount(string value)
    {
        if (!read) Read();
        if (testing) return;
        accountRead = true;
        int theirs = 0;
        if (!string.IsNullOrEmpty(value) && !int.TryParse(value, out theirs)) theirs = 0;
        theirs &= AllBits;
        int both = (bits | theirs) & AllBits;
        if (both != theirs)
        {
            // this device has some the account hasn't: they go up
            PlayerPrefs.SetInt(UnsavedKey, 1);
            PlayerPrefs.Save();
            GillaCloud.KeptChanged();
        }
        else
        {
            PlayerPrefs.SetInt(UnsavedKey, 0);
            PlayerPrefs.Save();
        }
        if (both != bits)
        {
            bits = both;
            PlayerPrefs.SetInt(LocalKey, bits);
            PlayerPrefs.Save();
            if (Changed != null) Changed();
        }
    }

    // What to save on the account now (null: nothing changed, or the account's copy isn't known yet).
    internal static string ToAccount()
    {
        if (!read) Read();
        if (testing || !accountRead || PlayerPrefs.GetInt(UnsavedKey, 0) != 1) return null;
        sentBits = bits & AllBits;
        return sentBits.ToString();
    }

    // The account has what was sent.
    internal static void AccountSaved()
    {
        if (sentBits < 0) return;
        if ((bits & AllBits) == sentBits)
        {
            PlayerPrefs.SetInt(UnsavedKey, 0);
            PlayerPrefs.Save();
        }
        sentBits = -1;
    }
}
