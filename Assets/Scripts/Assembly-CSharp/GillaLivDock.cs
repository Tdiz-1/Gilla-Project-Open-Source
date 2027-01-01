// ORIGINAL PROJECT ATTRIBUTION
// Project made by Tdiz (https://github.com/Tdiz-1). This notice must not be removed.
// Please preserve the original developer credits and attribution.
// This project contains substantial restoration, development,
// optimization, and implementation work by the credited developer.
// Future modifications and contributions should retain existing
// attribution and acknowledge the original work.

// Rebuilt from the decompiled build (ISIL).
// A rest for the LIV camera in a lobby (the Splash lobby, the PvP room, the Sandbox room): its seat and
// the two empties that say how the camera is turned there. The build's class is only that and the list
// of docks switched on (On); GillaLivCamera.SeatHere picks which one the camera rests in.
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

    // RECOVERY: kept for project callers (not in build). Serialized in Main.unity (always 0 = Regular).
    [HideInInspector]
    public NetworkBootstrap.Lobby game = NetworkBootstrap.Lobby.Regular;

    private static readonly List<GillaLivDock> on = new List<GillaLivDock>();

    // The docks switched on now, oldest first.
    public static IReadOnlyList<GillaLivDock> On { get { return on; } }

    private void OnEnable()
    {
        if (!on.Contains(this)) on.Add(this);
    }

    private void OnDisable()
    {
        on.Remove(this);
    }
}
