// ORIGINAL PROJECT ATTRIBUTION
// Project made by Tdiz (https://github.com/Tdiz-1). This notice must not be removed.
// Please preserve the original developer credits and attribution.
// This project contains substantial restoration, development,
// optimization, and implementation work by the credited developer.
// Future modifications and contributions should retain existing
// attribution and acknowledge the original work.

// Rebuilt for the restored project from the shipped build's decompiled code (Cpp2IL ISIL).
// Which of the dig site's fuse box holders you've put your fuse in (GillaFuseBox), a bit each: once both
// are in, the box's button opens the dig site's door for you, for good.
// Kept on this device (PlayerPrefs "Gilla.CaveFuses"; "Gilla.CaveFuses.Unsaved" marks a change the
// account's copy hasn't had) and on the account (the player's PlayFab user data, "CaveFuses"): Tick reads
// the account's copy once you're signed in and joins it with this device's (a fuse in on either is in),
// and saves this device's copy up while it's marked unsaved.
using System;
using System.Collections.Generic;
using PlayFab;
using PlayFab.ClientModels;
using UnityEngine;

public static class GillaCaveFuses
{
    private const string LocalKey = "Gilla.CaveFuses";
    private const string UnsavedKey = "Gilla.CaveFuses.Unsaved";
    private const string ServerKey = "CaveFuses";

    // -1: not read from this device yet.
    private static int bits = -1;
    private static bool reading;
    private static bool read;
    private static bool testing;
    private static float nextTry;
    private static int readFails;
    // The unsaved mark, as last read from PlayerPrefs (read again at most every half second; -1: read it now).
    private static float unsavedReadAt = -1f;
    private static bool unsavedWas;

    public static event Action Changed;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void Fresh()
    {
        bits = -1;
        testing = false;
        reading = false;
        read = false;
        nextTry = 0f;
        readFails = 0;
    }

    public static int Bits
    {
        get
        {
            if (bits < 0) bits = PlayerPrefs.GetInt(LocalKey, 0) & 3;
            return bits;
        }
    }

    public static bool In(int socket)
    {
        return ((Bits >> socket) & 1) != 0;
    }

    public static bool AllIn
    {
        get { return Bits == 3; }
    }

    // How many are in.
    public static int Done
    {
        get
        {
            int n = 0;
            for (int i = 0; i < 2; i++)
            {
                if (In(i)) n++;
            }
            return n;
        }
    }

    // Your fuse went into this holder.
    public static void Put(int socket)
    {
        if (socket < 0 || socket > 1) return;
        if (In(socket)) return;
        Set(Bits | (1 << socket), true);
    }

    // Every frame (GillaFuseBox): reads the account's copy once you're signed in, saves this one while it's
    // marked unsaved.
    public static void Tick()
    {
        if (testing) return;
        if (!GillaCloud.BeatStyle || !PlayFabSettings.staticPlayer.IsClientLoggedIn())
        {
            // signed out: read the account's copy again at the next sign-in
            read = false;
            return;
        }
        if (read)
        {
            if (Time.unscaledTime < nextTry) return;
            if (!Unsaved()) return;
            Save();
            return;
        }
        if (reading || Time.unscaledTime < nextTry) return;
        Read();
    }

    private static bool Unsaved()
    {
        if (unsavedReadAt >= 0f && Time.unscaledTime - (unsavedReadAt + 0.5f) < 0f) return unsavedWas;
        unsavedReadAt = Time.unscaledTime;
        unsavedWas = PlayerPrefs.GetInt(UnsavedKey, 0) == 1;
        return unsavedWas;
    }

    private static void Set(int to, bool unsaved)
    {
        to &= 3;
        int was = Bits;
        if (to == was && !unsaved) return;
        bits = to;
        PlayerPrefs.SetInt(LocalKey, to);
        if (unsaved)
        {
            PlayerPrefs.SetInt(UnsavedKey, 1);
            unsavedReadAt = -1f;
        }
        PlayerPrefs.Save();
        nextTry = 0f;
        if (to == was) return;
        if (Changed != null) Changed();
    }

    private static void Read()
    {
        reading = true;
        GetUserDataRequest request = new GetUserDataRequest();
        request.Keys = new List<string> { ServerKey };
        PlayFabClientAPI.GetUserData(request, Got, delegate(PlayFabError error)
        {
            reading = false;
            readFails++;
            nextTry = Time.unscaledTime + GillaBackoff.Retry(readFails, 20f, 120f);
            Debug.LogWarning("[GillaCaveFuses] couldn't read your fuses: " + error.GenerateErrorReport());
        });
    }

    // The account's copy came: joined with this device's (a fuse in on either is in).
    private static void Got(GetUserDataResult result)
    {
        reading = false;
        read = true;
        readFails = 0;
        int theirs = 0;
        UserDataRecord record;
        int parsed;
        if (result.Data != null && result.Data.TryGetValue(ServerKey, out record) && int.TryParse(record.Value, out parsed))
        {
            theirs = parsed & 3;
        }
        Join(theirs);
    }

    private static void Join(int theirs)
    {
        int both = theirs | Bits;
        // this device has some the account hasn't, or a change of its own is still waiting to go up
        bool unsaved = both != theirs || PlayerPrefs.GetInt(UnsavedKey, 0) == 1;
        Set(both, unsaved);
        if (both != theirs) return;
        // the account has all of them already
        PlayerPrefs.SetInt(UnsavedKey, 0);
        PlayerPrefs.Save();
        unsavedReadAt = -1f;
    }

    private static void Save()
    {
        int sending = Bits;
        nextTry = Time.unscaledTime + GillaBackoff.Spread(20f, 0.25f);
        UpdateUserDataRequest request = new UpdateUserDataRequest();
        request.Data = new Dictionary<string, string> { { ServerKey, sending.ToString() } };
        PlayFabClientAPI.UpdateUserData(request, delegate(UpdateUserDataResult _)
        {
            // still what was sent: the account has it
            if (Bits != sending) return;
            PlayerPrefs.SetInt(UnsavedKey, 0);
            PlayerPrefs.Save();
            unsavedReadAt = -1f;
        }, delegate(PlayFabError error)
        {
            Debug.LogWarning("[GillaCaveFuses] couldn't save your fuses: " + error.GenerateErrorReport());
        });
    }

    // RECOVERY: kept for project callers (not in build) — GillaCloud.Kept hands over the account's copy it
    // read with the profile; joined the way the build's own read (Got) joins it.
    internal static void FromAccount(string value)
    {
        if (testing) return;
        int theirs = 0;
        int parsed;
        if (!string.IsNullOrEmpty(value) && int.TryParse(value, out parsed)) theirs = parsed & 3;
        reading = false;
        read = true;
        readFails = 0;
        Join(theirs);
    }

    // RECOVERY: kept for project callers (not in build) — the build saves the fuses itself (Tick/Save), so
    // nothing goes with the profile's save.
    internal static string ToAccount()
    {
        return null;
    }

    // RECOVERY: kept for project callers (not in build) — nothing went with the profile's save.
    internal static void AccountSaved()
    {
    }
}
