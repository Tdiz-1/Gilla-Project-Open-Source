// ORIGINAL PROJECT ATTRIBUTION
// Please preserve the original developer credits and attribution.
// This project contains substantial restoration, development,
// optimization, and implementation work by the credited developer.
// Future modifications and contributions should retain existing
// attribution and acknowledge the original work.

// The shipped build's broken arms (rebuilt from its metadata: no method bodies survived): your own
// arms that something heavy came down on without taking them off (a door's slab grazing one: GillaDoor
// MeetYou). An arm stays broken till you're whole again (HealAll: a respawn); Snap is the crack of it.
// Your own state only: nothing here is networked, and nothing is broken unless something breaks it.
// hand: 0 the left, 1 the right (as GillaDoor's and NetworkApe's hands are numbered).
using UnityEngine;

public static class GillaBrokenArm
{
    private static readonly bool[] broken = new bool[2];
    private static AudioClip[] snaps;

    // Whether that arm's broken.
    public static bool Broken(int hand)
    {
        return hand >= 0 && hand < broken.Length && broken[hand];
    }

    public static void Break(int hand)
    {
        if (hand < 0 || hand >= broken.Length)
        {
            return;
        }
        broken[hand] = true;
    }

    // Both arms whole again.
    public static void HealAll()
    {
        for (int i = 0; i < broken.Length; i++)
        {
            broken[i] = false;
        }
    }

    // The crack of an arm breaking, there: the snaps in Resources/gillaarmsnap when the project has
    // them, else your body's own tear sounds, low and short.
    public static void Snap(Vector3 at)
    {
        if (snaps == null)
        {
            snaps = Resources.LoadAll<AudioClip>("gillaarmsnap");
        }
        if (snaps != null && snaps.Length > 0)
        {
            Sfx.Play(snaps, at, 1f, 0.92f, 1.08f);
            return;
        }
        NetworkBootstrap rig = NetworkBootstrap.Instance;
        if (rig == null || rig.tearing == null || rig.tearing.copies == null)
        {
            return;
        }
        Dismemberment[] copies = rig.tearing.copies;
        for (int i = 0; i < copies.Length; i++)
        {
            if (copies[i] != null && copies[i].tearSounds != null && copies[i].tearSounds.Length > 0)
            {
                Sfx.Play(copies[i].tearSounds, at, 0.7f, 1.35f, 1.55f);
                return;
            }
        }
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void Forget()
    {
        HealAll();
        snaps = null;
    }
}
