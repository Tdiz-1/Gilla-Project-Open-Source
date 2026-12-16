// ORIGINAL PROJECT ATTRIBUTION
// Please preserve the original developer credits and attribution.
// This project contains substantial restoration, development,
// optimization, and implementation work by the credited developer.
// Future modifications and contributions should retain existing
// attribution and acknowledge the original work.

// Reconstructed for the restored project from the shipped build's metadata (no method bodies survived).
// Keeps your PlayFab title display name (what the leaderboards and friends lists show) the same as
// your name in game. GillaCloud ticks it while signed in: it reads the account once, writes the name
// only when PlayFab's differs, and after a failure waits longer each time (5 s .. 10 min). A name
// PlayFab turns down (taken, profane, invalid) isn't tried again until the name changes.
using System;
using UnityEngine;
using PlayFab;
using PlayFab.ClientModels;

public static class GillaDisplayName
{
    public const int Shortest = 3;   // PlayFab's limits for title display names
    public const int Longest = 25;
    private const float FirstLook = 4f;   // after signing in (GillaCloud writes the name itself then)

    private static readonly float[] Waits = { 5f, 15f, 60f, 180f, 600f };
    private static string done;
    private static string doneFor;
    private static bool asking;
    private static float nextAt = -1f;
    private static int misses;

    public static string Done { get { return done ?? ""; } }
    public static int Misses { get { return misses; } }

    // Your name as PlayFab will take it: trimmed, single spaces, 3 to 25 characters.
    public static string ForPlayFab(string name)
    {
        if (string.IsNullOrEmpty(name)) return "";
        string[] words = name.Trim().Split(new[] { ' ', '\t', '\n', '\r' }, StringSplitOptions.RemoveEmptyEntries);
        string s = string.Join(" ", words);
        if (s.Length == 0) return "";
        if (s.Length > Longest) s = s.Substring(0, Longest).TrimEnd();
        while (s.Length < Shortest) s += "_";
        return s;
    }

    public static float WaitAfter(int missed)
    {
        if (missed < 1) return 0f;
        float w = Waits[Mathf.Min(missed, Waits.Length) - 1];
        return GillaBackoff.Spread(w, 0.2f);
    }

    // The name itself was refused: asking again with the same name can't work.
    public static bool TurnedDown(PlayFabErrorCode code)
    {
        return code == PlayFabErrorCode.NameNotAvailable
            || code == PlayFabErrorCode.ProfaneDisplayName
            || code == PlayFabErrorCode.InvalidParams;
    }

    public static void Tick(float now)
    {
        if (asking) return;
        PlayFabAuthenticationContext player = PlayFabSettings.staticPlayer;
        if (player == null || !player.IsClientLoggedIn())
        {
            NotSignedIn();
            return;
        }
        string name = ForPlayFab(GillaName.Real);
        string you = player.PlayFabId;
        if (name.Length == 0) return;
        if (you == doneFor) return;     // read (and, if it had none, named) once a sign-in
        if (nextAt < 0f)
        {
            nextAt = now + FirstLook;
            return;
        }
        if (now < nextAt) return;
        asking = true;
        PlayFabClientAPI.GetAccountInfo(new GetAccountInfoRequest(),
            result =>
            {
                string had = null;
                if (result != null && result.AccountInfo != null && result.AccountInfo.TitleInfo != null)
                {
                    had = result.AccountInfo.TitleInfo.DisplayName;
                }
                // The account has a name on PlayFab: that's the one shown over your head and everywhere
                // (never written over with the made-up GILLA one).
                if (!string.IsNullOrEmpty(had))
                {
                    GillaName.SetAccount(had);
                    Took(had, you, false);
                    return;
                }
                UpdateUserTitleDisplayNameRequest request = new UpdateUserTitleDisplayNameRequest();
                request.DisplayName = name;
                PlayFabClientAPI.UpdateUserTitleDisplayName(request,
                    _ => Took(name, you, true),
                    error =>
                    {
                        if (TurnedDown(error.Error))
                        {
                            // Nothing more to do for this name: don't keep asking.
                            Debug.LogWarning("[GillaDisplayName] PlayFab won't take the name '" + name + "' (" + error.Error + ")");
                            asking = false;
                            done = name;
                            doneFor = you;
                            return;
                        }
                        Missed(error.Error, error.GenerateErrorReport());
                    },
                    null, null);
            },
            error => Missed(error.Error, error.GenerateErrorReport()),
            null, null);
    }

    // GillaCloud says it isn't signed in: whoever signs in next is checked afresh.
    public static void NotSignedIn()
    {
        doneFor = null;
        nextAt = -1f;
    }

    private static void Took(string name, string you, bool written)
    {
        asking = false;
        if (written || misses > 0)
        {
            Debug.Log("[GillaDisplayName] PlayFab knows you as '" + name + "'");
        }
        misses = 0;
        done = name;
        doneFor = you;
    }

    private static void Missed(PlayFabErrorCode code, string why)
    {
        asking = false;
        misses++;
        float wait = WaitAfter(misses);
        nextAt = Time.unscaledTime + wait;
        if (misses == 1 || misses == Waits.Length)
        {
            Debug.LogWarning(string.Format("[GillaDisplayName] couldn't save your name ({0}), trying again in {1:0} s: {2}", code, wait, why));
        }
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void Forget()
    {
        done = null;
        doneFor = null;
        asking = false;
        nextAt = -1f;
        misses = 0;
    }
}
