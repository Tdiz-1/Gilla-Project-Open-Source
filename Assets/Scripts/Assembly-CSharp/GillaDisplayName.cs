// ORIGINAL PROJECT ATTRIBUTION
// Project made by Tdiz (https://github.com/Tdiz-1). This notice must not be removed.
// Please preserve the original developer credits and attribution.
// This project contains substantial restoration, development,
// optimization, and implementation work by the credited developer.
// Future modifications and contributions should retain existing
// attribution and acknowledge the original work.

// Rebuilt from the decompiled build (IL2CPP ISIL of GillaDisplayName).
// Keeps your PlayFab title display name the same as your name in game. GillaCloud ticks it while
// signed in: 10 s after the first tick it reads the account, and writes the name only when PlayFab's
// differs. After a failure it waits longer each time (15 s .. 5 min); a name PlayFab turns down
// (taken, profane, invalid) waits 30 min. It only runs with a Meta name (or in the editor).
using System;
using UnityEngine;
using PlayFab;
using PlayFab.ClientModels;

public static class GillaDisplayName
{
    private static readonly float[] Waits = { 15f, 30f, 60f, 120f, 300f };
    private static string done;
    private static string doneFor;
    private static bool asking;
    private static float nextAt = -1f;
    private static int misses;

    public static string Done { get { return done ?? ""; } }
    public static int Misses { get { return misses; } }

    // Your name as PlayFab will take it: trimmed, 1..2 letters padded with '~' to 3, at most 25.
    public static string ForPlayFab(string name)
    {
        string s = (name ?? "").Trim();
        if (s.Length > 0 && s.Length < 3)
        {
            s = s.PadRight(3, '~');
        }
        if (s.Length > 25)
        {
            return s.Substring(0, 25);
        }
        return s;
    }

    public static float WaitAfter(int missed)
    {
        int i = missed > 0 ? Mathf.Min(missed, Waits.Length) - 1 : 0;
        return Waits[i];
    }

    // The name itself was refused: asking again with the same name can't work.
    public static bool TurnedDown(PlayFabErrorCode code)
    {
        return code == PlayFabErrorCode.InvalidParams
            || code == PlayFabErrorCode.NameNotAvailable
            || code == PlayFabErrorCode.ProfaneDisplayName;
    }

    public static void Tick(float now)
    {
        if (!GillaName.FromMeta && !Application.isEditor)
        {
            return;
        }
        string name = ForPlayFab(GillaName.Real);
        // RECOVERY: the build reads NetworkBootstrap.EdgeIndex (not in the project); PlayerId is the same id.
        string you = NetworkBootstrap.PlayerId;
        if (asking)
        {
            return;
        }
        if (name == done && you == doneFor)
        {
            return;
        }
        if (nextAt < 0f)
        {
            nextAt = now + 10f;
            return;
        }
        if (nextAt > now)
        {
            return;
        }
        asking = true;
        PlayFabClientAPI.GetAccountInfo(new GetAccountInfoRequest(),
            result =>
            {
                string had = null;
                if (result.AccountInfo != null && result.AccountInfo.TitleInfo != null)
                {
                    had = result.AccountInfo.TitleInfo.DisplayName;
                }
                if (had == name)
                {
                    Took(name, you, false);
                    return;
                }
                UpdateUserTitleDisplayNameRequest request = new UpdateUserTitleDisplayNameRequest();
                request.DisplayName = name;
                PlayFabClientAPI.UpdateUserTitleDisplayName(request,
                    _ => Took(name, you, true),
                    error => Missed(error.Error, "couldn't set your display name to " + name + ": " + error.GenerateErrorReport()),
                    null, null);
            },
            error => Missed(error.Error, "couldn't read your account: " + error.GenerateErrorReport()),
            null, null);
    }

    public static void NotSignedIn()
    {
        nextAt = -1f;
    }

    private static void Took(string name, string you, bool written)
    {
        done = name;
        asking = false;
        doneFor = you;
        misses = 0;
        if (written)
        {
            Debug.Log("[GillaDisplayName] your display name is " + name + " now");
        }
    }

    private static void Missed(PlayFabErrorCode code, string why)
    {
        asking = false;
        misses++;
        float wait = TurnedDown(code) ? 1800f : WaitAfter(misses);
        nextAt = Time.unscaledTime + wait;
        Debug.LogWarning(string.Format("[GillaDisplayName] {0} ({1}): trying again in {2:0} s", why, code, wait));
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void Forget()
    {
        doneFor = null;
        done = null;
        asking = false;
        nextAt = -1f;
    }
}
