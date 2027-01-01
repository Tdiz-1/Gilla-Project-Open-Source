// ORIGINAL PROJECT ATTRIBUTION
// Project made by Tdiz (https://github.com/Tdiz-1). This notice must not be removed.
// Please preserve the original developer credits and attribution.
// This project contains substantial restoration, development,
// optimization, and implementation work by the credited developer.
// Future modifications and contributions should retain existing
// attribution and acknowledge the original work.

// RECOVERY: kept for project callers (not in build). The rebuilt build's profile reads only "Worn" and "Colour";
// its stash goes through the server queue ("K:" StashPut / "T:" StashTake). This project part stays because
// GillaStashSave and GillaCaveFuses still save through it.
// What's kept on the account besides the profile (as the shipped build kept them, in the player's PlayFab
// user data): your stash (GillaStashSave, key "Stash") and the dig site's fuses you've put in
// (GillaCaveFuses, key "CaveFuses"). They're read with the profile at sign-in (LoadProfile) and saved
// with it (SaveProfile) once the account's copy has been read; the device's own copy (PlayerPrefs) is
// what's used offline, and anything changed offline goes up the next time you're signed in.
using UnityEngine;

public partial class GillaCloud
{
    public const string StashKey = "Stash";
    public const string CaveFusesKey = "CaveFuses";

    // Something kept on the account changed here: saved with the profile in a moment (not a change to
    // what you wear: the profile's own "unsaved" mark is left as it is).
    public static void KeptChanged()
    {
        if (instance == null || instance.applying)
        {
            return;
        }
        instance.profileUnsaved = true;
        instance.nextProfile = Time.unscaledTime + ProfileEvery;
    }

    // The account's copies, as read with the profile (null: the account has none).
    private static void KeptRead(System.Collections.Generic.Dictionary<string, PlayFab.ClientModels.UserDataRecord> data)
    {
        PlayFab.ClientModels.UserDataRecord record;
        string stash = data != null && data.TryGetValue(StashKey, out record) ? record.Value : null;
        string fuses = data != null && data.TryGetValue(CaveFusesKey, out record) ? record.Value : null;
        try
        {
            GillaStashSave.FromAccount(stash);
        }
        catch (System.Exception e)
        {
            Debug.LogWarning("[GillaCloud] couldn't take your stash from the account: " + e.Message);
        }
        try
        {
            GillaCaveFuses.FromAccount(fuses);
        }
        catch (System.Exception e)
        {
            Debug.LogWarning("[GillaCloud] couldn't take your fuses from the account: " + e.Message);
        }
    }

    // Into the profile's save: what's changed of them (and only once the account's copies are known).
    private static void KeptToSave(System.Collections.Generic.Dictionary<string, string> data)
    {
        string stash = GillaStashSave.ToAccount();
        if (stash != null)
        {
            data[StashKey] = stash;
        }
        string fuses = GillaCaveFuses.ToAccount();
        if (fuses != null)
        {
            data[CaveFusesKey] = fuses;
        }
    }

    // The profile's save went through: so did they.
    private static void KeptSaved()
    {
        GillaStashSave.AccountSaved();
        GillaCaveFuses.AccountSaved();
    }
}
