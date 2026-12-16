// ORIGINAL PROJECT ATTRIBUTION
// Please preserve the original developer credits and attribution.
// This project contains substantial restoration, development,
// optimization, and implementation work by the credited developer.
// Future modifications and contributions should retain existing
// attribution and acknowledge the original work.

// Reconstructed for the restored project from the shipped build's metadata (no method bodies survived).
// Keeps PlayFab reachable. Watches every PlayFab call (PlayFabHttp's events); when calls keep going
// unanswered (no connection, timeouts, 5xx) it asks each known way to PlayFab (direct, and the
// relays: "worker", "pages") with a cheap GetTime, and turns all PlayFab traffic to the best way that
// answered. While on a relay it looks again now and then, with backoff, and turns back to direct as
// soon as direct answers.
//
// Restored project: no relay addresses are known (the shipped game's relays were its own servers),
// so unless TestVia is set the only way is direct. Then this just counts misses and says once that
// PlayFab isn't answering: it never changes PlayFab's settings and never spams requests.
using System;
using System.Collections.Generic;
using UnityEngine;
using PlayFab;
using PlayFab.ClientModels;
using PlayFab.Internal;
using PlayFab.SharedModels;

public static class GillaPlayFabRoute
{
    public const string Direct = "direct";
    public const string Worker = "worker";
    public const string Pages = "pages";
    private const int MissesToTurn = 3;          // unanswered calls in a row before looking for a way
    private const float AskTimeout = 12f;        // a way that hasn't answered GetTime by then didn't
    private const float FirstLookBack = 60f;     // on a relay: first look at direct again after this
    private const float MostLookBack = 1800f;
    private const float QuietAfterTurn = 20f;    // misses right after a turn don't start another

    private static int misses;
    private static float turnedAt = -999f;
    private static float nextLook;
    private static bool hooked;
    private static bool trying;
    private static float tryingSince;
    // Our own GetTime asks: their failures aren't counted as the game's misses.
    private static readonly HashSet<PlayFabRequestCommon> quiet = new HashSet<PlayFabRequestCommon>();
    private static string directBefore;
    private static bool told;

    // For tests (and anyone with a relay of their own): override the direct address, and a relay
    // address that stands for every relay way. Null = none.
    public static string TestDirect;
    public static string TestVia;

    public static string Via { get; private set; } = Direct;
    public static int Turns { get; private set; }
    public static int Tries { get; private set; }
    public static string LastWhy { get; private set; } = "";
    public static bool Trying { get { return trying; } }

    // A failure where PlayFab never really answered (as GillaCloud's report queue treats it).
    public static bool NoAnswer(PlayFabError e)
    {
        if (e == null) return false;
        if (e.Error == PlayFabErrorCode.ConnectionError || e.Error == PlayFabErrorCode.ServiceUnavailable
            || e.Error == PlayFabErrorCode.DownstreamServiceUnavailable)
        {
            return true;
        }
        return e.HttpCode == 0 || e.HttpCode > 499;
    }

    // Which way to use given which answered. Direct whenever it works; else the way sign-in came in
    // by, then the way in use, then worker before pages. Nothing answered: stay where we are.
    public static string Pick(bool direct, bool worker, bool pages, string now, string signedInVia)
    {
        if (direct) return Direct;
        if (signedInVia == Worker && worker) return Worker;
        if (signedInVia == Pages && pages) return Pages;
        if (now == Worker && worker) return Worker;
        if (now == Pages && pages) return Pages;
        if (worker) return Worker;
        if (pages) return Pages;
        return string.IsNullOrEmpty(now) ? Direct : now;
    }

    // Starts watching PlayFab's calls. Safe to call more than once.
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    public static void Begin()
    {
        if (hooked) return;
        hooked = true;
        directBefore = PlayFabSettings.staticSettings.ProductionEnvironmentUrl;
        PlayFabHttp.ApiProcessingErrorEventHandler += Failed;
        PlayFabHttp.ApiProcessingEventHandler += Answered;
    }

    // Called every frame by GillaCloud: looks again at direct while on a relay, and gives up on asks
    // that never came back.
    public static void Tick(float now)
    {
        if (!hooked) return;
        if (trying)
        {
            if (now - tryingSince > AskTimeout + 3f)
            {
                trying = false;   // the asks' own timeouts should have answered; don't stay stuck
                quiet.Clear();
            }
            return;
        }
        if (Via != Direct && now >= nextLook)
        {
            nextLook = now + GillaBackoff.Retry(Turns + 1, FirstLookBack, MostLookBack);
            TryWays("looking at direct again");
        }
    }

    public static void LookAgainNow()
    {
        nextLook = 0f;
        if (!trying && misses > 0) TryWays("asked to look again");
    }

    private static void Failed(PlayFabRequestCommon request, PlayFabError e)
    {
        if (request != null && quiet.Contains(request)) return;
        if (!NoAnswer(e)) return;
        misses++;
        LastWhy = Short(e);
        if (!told && misses >= MissesToTurn)
        {
            told = true;
            Debug.LogWarning("[GillaPlayFabRoute] PlayFab isn't answering (" + LastWhy + ")" + (Ways() > 1 ? ": looking for another way" : ": nothing to do but wait"));
        }
        if (misses >= MissesToTurn && !trying && Ways() > 1 && Time.unscaledTime - turnedAt > QuietAfterTurn)
        {
            TryWays(LastWhy);
        }
    }

    private static void Answered(ApiProcessingEventArgs a)
    {
        if (a == null || a.EventType != ApiProcessingEventType.Post) return;
        if (a.Request != null && quiet.Contains(a.Request)) return;
        if (misses > 0 && told)
        {
            Debug.Log("[GillaPlayFabRoute] PlayFab answers again (" + Via + ")");
        }
        misses = 0;
        told = false;
    }

    private static int Ways()
    {
        return string.IsNullOrEmpty(ViaUrl(Worker)) && string.IsNullOrEmpty(ViaUrl(Pages)) ? 1 : 3;
    }

    // Asks every known way at once; when all have answered (or timed out) picks one.
    private static void TryWays(string why)
    {
        if (trying) return;
        if (!PlayFabSettings.staticPlayer.IsClientLoggedIn()) return;   // GetTime needs a session
        trying = true;
        tryingSince = Time.unscaledTime;
        Tries++;
        int left = 0;
        bool[] said = new bool[3];
        bool[] asked = new bool[3];
        string[] urls = { DirectUrl(), ViaUrl(Worker), ViaUrl(Pages) };
        for (int i = 0; i < 3; i++) asked[i] = i == 0 || !string.IsNullOrEmpty(urls[i]);
        for (int i = 0; i < 3; i++) if (asked[i]) left++;
        Action done = () =>
        {
            trying = false;
            string via = Pick(said[0], said[1], said[2], Via, GillaCloudVia());
            Turn(via, why, true);
        };
        for (int i = 0; i < 3; i++)
        {
            if (!asked[i]) continue;
            int k = i;
            Ask(urls[i], ok =>
            {
                said[k] = ok;
                left--;
                if (left == 0 && trying) done();
            });
        }
    }

    // One GetTime through the given base address (empty = PlayFab's own default).
    private static void Ask(string url, Action<bool> said)
    {
        try
        {
            PlayFabApiSettings settings = new PlayFabApiSettings();
            settings.TitleId = PlayFabSettings.staticSettings.TitleId;
            settings.ProductionEnvironmentUrl = string.IsNullOrEmpty(url) ? PlayFabSettings.DefaultPlayFabApiUrl : url;
            PlayFabClientInstanceAPI api = new PlayFabClientInstanceAPI(settings, PlayFabSettings.staticPlayer);
            GetTimeRequest ask = new GetTimeRequest();
            quiet.Add(ask);
            api.GetTime(ask,
                result => { quiet.Remove(ask); said(true); },
                _ => { quiet.Remove(ask); said(false); },
                null, null);
        }
        catch (Exception e)
        {
            Debug.LogWarning("[GillaPlayFabRoute] couldn't ask " + url + ": " + e.Message);
            said(false);
        }
    }

    private static void Turn(string via, string why, bool counted)
    {
        if (string.IsNullOrEmpty(via) || via == Via) return;
        string from = Via;
        Via = via;
        if (counted) Turns++;
        turnedAt = Time.unscaledTime;
        misses = 0;
        Apply(via);
        nextLook = Time.unscaledTime + GillaBackoff.Retry(Turns, FirstLookBack, MostLookBack);
        Debug.Log("[GillaPlayFabRoute] PlayFab now goes " + via + " (was " + from + "): " + why);
    }

    // Points all PlayFab traffic at the way. Direct puts back whatever the settings had.
    private static void Apply(string via)
    {
        string url = via == Direct ? DirectUrl() : ViaUrl(via);
        if (via != Direct && string.IsNullOrEmpty(url)) return;
        if (PlayFabSettings.staticSettings.ProductionEnvironmentUrl == url) return;
        PlayFabSettings.staticSettings.ProductionEnvironmentUrl = url;
    }

    private static string DirectUrl()
    {
        if (!string.IsNullOrEmpty(TestDirect)) return TestDirect;
        return directBefore ?? "";
    }

    private static string ViaUrl(string via)
    {
        if (via == Direct) return DirectUrl();
        return string.IsNullOrEmpty(TestVia) ? null : TestVia;
    }

    // Restored GillaCloud always signs in directly.
    private static string GillaCloudVia()
    {
        return Direct;
    }

    // Back to direct (sign-out, tests).
    public static void PutBack()
    {
        if (Via != Direct)
        {
            Via = Direct;
            Apply(Direct);
        }
        misses = 0;
        trying = false;
        told = false;
        quiet.Clear();
    }

    private static string Short(PlayFabError e)
    {
        string m = e.ErrorMessage ?? e.Error.ToString();
        if (m.Length > 80) m = m.Substring(0, 80);
        return e.Error + " " + e.HttpCode + " " + m;
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void Forget()
    {
        if (hooked)
        {
            PlayFabHttp.ApiProcessingErrorEventHandler -= Failed;
            PlayFabHttp.ApiProcessingEventHandler -= Answered;
        }
        if (Via != Direct && directBefore != null)
        {
            PlayFabSettings.staticSettings.ProductionEnvironmentUrl = directBefore;
        }
        hooked = false;
        misses = 0;
        trying = false;
        told = false;
        turnedAt = -999f;
        nextLook = 0f;
        quiet.Clear();
        directBefore = null;
        Via = Direct;
        Turns = 0;
        Tries = 0;
        LastWhy = "";
    }
}
