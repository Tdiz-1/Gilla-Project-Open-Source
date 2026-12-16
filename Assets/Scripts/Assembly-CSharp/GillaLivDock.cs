// ORIGINAL PROJECT ATTRIBUTION
// Please preserve the original developer credits and attribution.
// This project contains substantial restoration, development,
// optimization, and implementation work by the credited developer.
// Future modifications and contributions should retain existing
// attribution and acknowledge the original work.

// Restored for the rebuilt project from the shipped build's metadata (no method bodies survived).
// A game's own rest for the LIV camera in its lobby: Don't Splash's (SplashLobby), Be The Monster's
// (ModeLobby) and the Sandbox's (SandboxRoom). A docked camera sits in the dock of the game you're in
// (NetworkBootstrap.Kind), and in the regular game on the base desk; when you go to another game, a
// camera that's in its dock moves to that game's (one you have out stays with you: X brings it back).
// GillaLivCamera.SeatHere picks it (DockFor).
using System.Collections.Generic;
using UnityEngine;

public class GillaLivDock : MonoBehaviour
{
    [Tooltip("Where the camera rests in it, and how it's turned there (its front toward Seat Aim, its top toward Seat Up), as the base dock's.")]
    public Transform seat;
    [Tooltip("Where the camera rests in it, and how it's turned there (its front toward Seat Aim, its top toward Seat Up), as the base dock's.")]
    public Transform seatAim;
    [Tooltip("Where the camera rests in it, and how it's turned there (its front toward Seat Aim, its top toward Seat Up), as the base dock's.")]
    public Transform seatUp;
    [Tooltip("The game it's the dock for. Regular: worked out from the lobby it's in (SplashLobby: Don't Splash, ModeLobby: Be The Monster, SandboxRoom: the Sandbox).")]
    public NetworkBootstrap.Lobby game = NetworkBootstrap.Lobby.Regular;

    private static readonly List<GillaLivDock> on = new List<GillaLivDock>();
    private bool gameKnown;
    private NetworkBootstrap.Lobby gameFound;

    // The docks switched on now, oldest first.
    public static IReadOnlyList<GillaLivDock> On { get { return on; } }

    public bool Usable { get { return seat != null && isActiveAndEnabled; } }

    // The game it's the dock for (Game in its fields, else its lobby's).
    public NetworkBootstrap.Lobby Game
    {
        get
        {
            if (game != NetworkBootstrap.Lobby.Regular) return game;
            if (!gameKnown)
            {
                gameKnown = true;
                gameFound = FromLobby(transform);
            }
            return gameFound;
        }
    }

    // The usable dock for a game, or null (the regular game's camera rests on the base desk).
    public static GillaLivDock DockFor(NetworkBootstrap.Lobby kind)
    {
        if (kind == NetworkBootstrap.Lobby.Regular) return null;
        for (int i = on.Count - 1; i >= 0; i--)
        {
            GillaLivDock d = on[i];
            if (d != null && d.Usable && d.Game == kind) return d;
        }
        return null;
    }

    // The game of the lobby a dock's in, by the lobby's name.
    private static NetworkBootstrap.Lobby FromLobby(Transform t)
    {
        for (Transform p = t; p != null; p = p.parent)
        {
            string n = p.name;
            if (n.StartsWith("ModeLobby") || n.StartsWith("Mode Lobby")) return NetworkBootstrap.Lobby.Monster;
            if (n.StartsWith("SplashLobby") || n.StartsWith("Splash Lobby")) return NetworkBootstrap.Lobby.Splash;
            if (n.StartsWith("SandboxRoom") || n.StartsWith("SandboxLobby") || n.StartsWith("Sandbox Room")) return NetworkBootstrap.Lobby.Sandbox;
        }
        return NetworkBootstrap.Lobby.Regular;
    }

    private void OnEnable()
    {
        on.Remove(this);
        on.Add(this);
    }

    private void OnDisable()
    {
        on.Remove(this);
    }
}
