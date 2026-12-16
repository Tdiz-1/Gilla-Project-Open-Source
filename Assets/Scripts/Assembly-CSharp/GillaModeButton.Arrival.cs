// ORIGINAL PROJECT ATTRIBUTION
// Please preserve the original developer credits and attribution.
// This project contains substantial restoration, development,
// optimization, and implementation work by the credited developer.
// Future modifications and contributions should retain existing
// attribution and acknowledge the original work.

// Restored from the shipped build's metadata (GillaModeButton.Arrival; no method bodies survived).
using UnityEngine;

public partial class GillaModeButton
{
    // Where you arrive in a kind of lobby: the arrive point of the (first) button that takes you there.
    // NetworkBootstrap uses it when a room puts you in another lobby than the one you're standing in
    // (a typed code of another mode, a rejoin). False when no button goes there (SANDBOX, or a scene
    // without the buttons). Switched-off buttons count too: the pods are in the base, which is off
    // while you're in a mode's place (the sandbox's warehouse), and a respawn there still wants their spot.
    public static bool Arrival(NetworkBootstrap.Lobby kind, out Transform at)
    {
        at = null;
        GillaModeButton[] all = Object.FindObjectsByType<GillaModeButton>(FindObjectsInactive.Include, FindObjectsSortMode.InstanceID);
        for (int i = 0; i < all.Length; i++)
        {
            GillaModeButton b = all[i];
            if (b == null || b.arrive == null) continue;
            if (NetworkBootstrap.KindOf(b.room ?? "") != kind) continue;
            at = b.arrive;
            return true;
        }
        return false;
    }
}
