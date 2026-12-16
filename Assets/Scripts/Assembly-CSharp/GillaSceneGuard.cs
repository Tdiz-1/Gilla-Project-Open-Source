// ORIGINAL PROJECT ATTRIBUTION
// Please preserve the original developer credits and attribution.
// This project contains substantial restoration, development,
// optimization, and implementation work by the credited developer.
// Future modifications and contributions should retain existing
// attribution and acknowledge the original work.

// Reconstructed for the restored project from the shipped build's metadata (no method bodies survived).
// Unity's scene manager, guarded. Once the lobby (Main) is in, nothing may load another scene over
// it or take it out (that would throw you out of the game with your room still running), except
// through LoadLobby, the one way meant to. Until then (the loading screen going on to the lobby)
// every scene of the build loads as usual. Refusals are counted and logged with who asked.
using System;
using System.Collections.Generic;
using System.Diagnostics;
using UnityEngine;
using UnityEngine.SceneManagement;
using Debug = UnityEngine.Debug;

public sealed class GillaSceneGuard : SceneManagerAPI
{
    public const string Lobby = "Main";

    private static GillaSceneGuard guard;
    private static AsyncOperation lobbyLoad;
    private static bool lobbyAsking;
    private static bool takingOut;
    private static bool lobbyIn;
    private static readonly HashSet<string> let = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
    private static string lobby = Lobby;
    private static int arrived;

    public static int Refused { get; private set; }
    public static string LastRefused { get; private set; } = "";
    public static bool On { get { return guard != null && SceneManagerAPI.overrideAPI == guard; } }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void Install()
    {
        Remove();
        Refused = 0;
        LastRefused = "";
        lobbyLoad = null;
        lobbyAsking = false;
        takingOut = false;
        lobbyIn = false;
        lobby = Lobby;
        arrived = 0;
        let.Clear();
        for (int i = 0; i < SceneManager.sceneCountInBuildSettings; i++)
        {
            string path = SceneUtility.GetScenePathByBuildIndex(i);
            if (!string.IsNullOrEmpty(path)) let.Add(System.IO.Path.GetFileNameWithoutExtension(path));
        }
        if (SceneManagerAPI.overrideAPI != null)
        {
            // Someone else's (a test framework's) is in: theirs stays, no guard.
            return;
        }
        guard = new GillaSceneGuard();
        SceneManagerAPI.overrideAPI = guard;
        SceneManager.sceneLoaded += Arrived;
        Application.quitting += Remove;
    }

    private static void Remove()
    {
        SceneManager.sceneLoaded -= Arrived;
        Application.quitting -= Remove;
        if (guard != null && SceneManagerAPI.overrideAPI == guard)
        {
            SceneManagerAPI.overrideAPI = null;
        }
        guard = null;
    }

    // The way to (re)load the lobby: the guard lets this one through.
    public static AsyncOperation LoadLobby(string scene)
    {
        if (!string.IsNullOrEmpty(scene)) lobby = scene;
        lobbyAsking = true;
        takingOut = true;
        try
        {
            lobbyLoad = SceneManager.LoadSceneAsync(lobby);
        }
        finally
        {
            lobbyAsking = false;
        }
        if (lobbyLoad == null) takingOut = false;
        return lobbyLoad;
    }

    // The scene that's active now is the lobby and stays (when play began in it, not via the
    // loading screen).
    public static void Keep()
    {
        Scene active = SceneManager.GetActiveScene();
        if (active.IsValid()) lobby = active.name;
        lobbyIn = true;
        takingOut = false;
    }

    protected override AsyncOperation LoadSceneAsyncByNameOrIndex(string sceneName, int sceneBuildIndex, LoadSceneParameters parameters, bool mustCompleteNextFrame)
    {
        string name = NameOf(sceneName, sceneBuildIndex);
        if (lobbyAsking || EditorAsked() || Lets(name, parameters.loadSceneMode))
        {
            return base.LoadSceneAsyncByNameOrIndex(sceneName, sceneBuildIndex, parameters, mustCompleteNextFrame);
        }
        Refuse("loading " + Quoted(sceneName, sceneBuildIndex) + " (" + parameters.loadSceneMode + ")");
        return null;
    }

    protected override AsyncOperation UnloadSceneAsyncByNameOrIndex(string sceneName, int sceneBuildIndex, bool immediately, UnloadSceneOptions options, out bool outSuccess)
    {
        string name = NameOf(sceneName, sceneBuildIndex);
        bool isLobby = string.Equals(name, lobby, StringComparison.OrdinalIgnoreCase);
        if (!isLobby || !lobbyIn || takingOut || EditorAsked())
        {
            return base.UnloadSceneAsyncByNameOrIndex(sceneName, sceneBuildIndex, immediately, options, out outSuccess);
        }
        Refuse("taking out " + Quoted(sceneName, sceneBuildIndex));
        outSuccess = false;
        return null;
    }

    // Before the lobby's in, any scene of the build. After: only other scenes, added on top.
    private static bool Lets(string name, LoadSceneMode mode)
    {
        if (string.IsNullOrEmpty(name)) return !lobbyIn;
        bool known = let.Count == 0 || let.Contains(name);
        if (!lobbyIn) return known;
        if (mode == LoadSceneMode.Single) return false;
        return known && !string.Equals(name, lobby, StringComparison.OrdinalIgnoreCase);
    }

    // Loads the editor itself asks for (play-mode tests, editor tools) aren't the game's to refuse.
    private static bool EditorAsked()
    {
#if UNITY_EDITOR
        string trace = Environment.StackTrace;
        return trace.Contains("UnityEditor.") || trace.Contains("UnityEngine.TestTools");
#else
        return false;
#endif
    }

    private static void Refuse(string asked)
    {
        Refused++;
        string by = Caller();
        LastRefused = Cut(asked + (by.Length > 0 ? " by " + by : ""), 120);
        GillaBotReport.Tell("scene", asked, "refused", by, "");
        if (Refused <= 3 || Refused % 20 == 0)
        {
            Debug.LogWarning("[GillaSceneGuard] not " + LastRefused + ": the lobby stays" + (Refused > 1 ? " (" + Refused + " refused)" : ""));
        }
    }

    // The first method outside Unity's scene manager and this guard that asked.
    public static string Caller()
    {
        try
        {
            StackTrace trace = new StackTrace(1, false);
            for (int i = 0; i < trace.FrameCount; i++)
            {
                var m = trace.GetFrame(i).GetMethod();
                if (m == null || m.DeclaringType == null) continue;
                Type t = m.DeclaringType;
                if (t == typeof(GillaSceneGuard) || t == typeof(SceneManager) || t == typeof(SceneManagerAPI)) continue;
                string full = t.FullName ?? t.Name;
                if (full.StartsWith("UnityEngine.SceneManagement")) continue;
                return full + "." + m.Name;
            }
        }
        catch (Exception)
        {
        }
        return "";
    }

    private static void Arrived(Scene scene, LoadSceneMode mode)
    {
        arrived++;
        if (string.Equals(scene.name, lobby, StringComparison.OrdinalIgnoreCase))
        {
            lobbyIn = true;
            takingOut = false;
            lobbyLoad = null;
        }
        else if (mode == LoadSceneMode.Single)
        {
            lobbyIn = false;   // somewhere else entirely now (the loading screen, a test scene)
        }
    }

    private static string NameOf(string sceneName, int buildIndex)
    {
        if (!string.IsNullOrEmpty(sceneName)) return System.IO.Path.GetFileNameWithoutExtension(sceneName);
        if (buildIndex >= 0 && buildIndex < SceneManager.sceneCountInBuildSettings)
        {
            return System.IO.Path.GetFileNameWithoutExtension(SceneUtility.GetScenePathByBuildIndex(buildIndex));
        }
        return "";
    }

    private static string Quoted(string sceneName, int buildIndex)
    {
        string name = NameOf(sceneName, buildIndex);
        return name.Length > 0 ? "'" + name + "'" : "scene #" + buildIndex;
    }

    private static string Cut(string s, int most)
    {
        if (s == null) return "";
        return s.Length <= most ? s : s.Substring(0, most);
    }
}
