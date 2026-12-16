// ORIGINAL PROJECT ATTRIBUTION
// Please preserve the original developer credits and attribution.
// This project contains substantial restoration, development,
// optimization, and implementation work by the credited developer.
// Future modifications and contributions should retain existing
// attribution and acknowledge the original work.

// Reconstructed from the IL2CPP build (decompiled, not the original source), brought up to the shipped
// build's shape: Start is a coroutine that waits for each Platform SDK answer (Await, with a time limit),
// Problem / Passed say how it went, and KeepNameFresh re-reads the Meta name now and then.
//
// The shipped build also checked the store entitlement (Entitlements.IsUserEntitledToApplication) and
// handed GillaCloud an attestation for the auth server's sign-in. Neither here (this test project has
// no Meta store and no auth): with an App ID it only reads the Meta username for the name tag; without
// one (the default) it does nothing at all and names are GILLA and four digits.
using System;
using System.Collections;
using UnityEngine;
using Oculus.Platform;
using Oculus.Platform.Models;

public class GillaMeta : MonoBehaviour
{
    // Redux: the original game's Meta App ID was here. This build isn't entitled to it, so the
    // Platform SDK never initialized and threw an error every frame (lag, dropped connections).
    // Put your own Meta App ID here to turn Meta usernames on.
    public const string AppId = "";

    // How long to wait for one Platform SDK answer, seconds.
    private const float AnswerWait = 20f;
    // How often to re-read the name, seconds, and how many unanswered reads before giving up.
    private const float NameEvery = 300f;
    private const int MostUnanswered = 3;

    // Why it didn't get a Meta user (null: it did, or there was nothing to do).
    public static string Problem { get; private set; }
    // Whether the Meta side is done and nothing blocks the game. Always true here: there is no
    // entitlement check, and without an App ID there is nothing to pass.
    public static bool Passed { get; private set; }

    private class Answer
    {
        public bool done;
        public bool ok;
        public string why;
        public User user;
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void Forget()
    {
        Problem = null;
        Passed = false;
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void Boot()
    {
        Passed = true;
        if (UnityEngine.Application.isEditor)
            return;
        if (string.IsNullOrEmpty(AppId))
        {
            Debug.Log("[GillaMeta] no App ID yet: names are GILLA and four digits");
            return;
        }
        if (UnityEngine.Object.FindAnyObjectByType<GillaMeta>() != null)
            return;
        GameObject go = new GameObject("GillaMeta");
        UnityEngine.Object.DontDestroyOnLoad(go);
        go.AddComponent<GillaMeta>();
    }

    private IEnumerator Start()
    {
        Answer starting = new Answer();
        float startedAt = Time.realtimeSinceStartup;
        try
        {
            Core.AsyncInitialize(AppId, null).OnComplete(m =>
            {
                starting.ok = !m.IsError;
                starting.why = m.IsError ? Why(m) : null;
                starting.done = true;
            });
        }
        catch (Exception e)
        {
            starting.why = e.GetType().Name + ": " + e.Message;
            starting.done = true;
        }
        yield return Await(starting);
        if (!starting.ok)
        {
            string problem = starting.why ?? "no answer";
            Problem = "the Platform SDK didn't start: " + problem;
            Debug.LogWarning("[GillaMeta] " + Problem + " (" + (Time.realtimeSinceStartup - startedAt).ToString("0.0") + " s)");
            yield break;
        }

        // (No entitlement check in this build.)
        Answer user = new Answer();
        Users.GetLoggedInUser().OnComplete(m =>
        {
            user.ok = !m.IsError && m.Data != null;
            user.user = m.IsError ? null : m.Data;
            user.why = m.IsError ? Why(m) : (m.Data == null ? "no user" : null);
            user.done = true;
        });
        yield return Await(user);
        if (!user.ok)
        {
            string said = user.why ?? "no answer";
            Problem = "couldn't read the logged-in user: " + said;
            Debug.LogWarning("[GillaMeta] " + Problem);
            yield break;
        }

        Problem = null;
        string name = NameOf(user.user);
        Debug.Log("[GillaMeta] logged in as " + name);
        ModMenuAccess.MetaUserName = name;
        GillaName.SetMeta(name);
        ModMenu.AttachIfOwner();
        GillaCloud.MetaUser(user.user.ID.ToString(), done =>
        {
            Users.GetUserProof().OnComplete(proof =>
            {
                string value = null;
                if (!proof.IsError && proof.Data != null)
                    value = proof.Data.Value;
                done(value);
            });
        });
        StartCoroutine(KeepNameFresh(user.user.ID, name));
    }

    // Meta names can change while the game runs: re-read now and then and follow.
    private IEnumerator KeepNameFresh(ulong id, string had)
    {
        int unanswered = 0;
        while (unanswered < MostUnanswered)
        {
            yield return new WaitForSecondsRealtime(NameEvery);
            Answer a = new Answer();
            Users.Get(id).OnComplete(m =>
            {
                a.ok = !m.IsError && m.Data != null;
                a.user = m.IsError ? null : m.Data;
                a.why = m.IsError ? Why(m) : null;
                a.done = true;
            });
            yield return Await(a);
            if (!a.ok)
            {
                unanswered++;
                continue;
            }
            unanswered = 0;
            string name = NameOf(a.user);
            if (string.IsNullOrEmpty(name) || name == had) continue;
            Debug.Log("[GillaMeta] the Meta name is now " + name);
            had = name;
            ModMenuAccess.MetaUserName = name;
            GillaName.SetMeta(name);
        }
    }

    // Waits for an answer, or until it's been too long (then it's "no answer").
    private static IEnumerator Await(Answer a)
    {
        float until = Time.realtimeSinceStartup + AnswerWait;
        while (!a.done && Time.realtimeSinceStartup < until)
            yield return null;
        if (!a.done)
        {
            a.ok = false;
            a.why = "no answer in " + AnswerWait.ToString("0") + " s";
            a.done = true;
        }
    }

    private static string Why(Message m)
    {
        if (m == null) return "no message";
        Error e = m.GetError();
        if (e == null) return "error (no details)";
        return string.IsNullOrEmpty(e.Message) ? "error " + e.Code : e.Message;
    }

    private static string NameOf(User u)
    {
        if (u == null) return null;
        return string.IsNullOrEmpty(u.OculusID) ? u.DisplayName : u.OculusID;
    }

    private void Update()
    {
        Request.RunCallbacks(0);
    }
}
