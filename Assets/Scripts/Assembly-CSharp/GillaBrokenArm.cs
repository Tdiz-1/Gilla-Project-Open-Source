// ORIGINAL PROJECT ATTRIBUTION
// Project made by Tdiz (https://github.com/Tdiz-1). This notice must not be removed.
// Please preserve the original developer credits and attribution.
// This project contains substantial restoration, development,
// optimization, and implementation work by the credited developer.
// Future modifications and contributions should retain existing
// attribution and acknowledge the original work.

// Rebuilt from the decompiled build (round 3).
// Your own arms that something heavy came down on without taking them off (a door's slab grazing one).
// An arm stays broken till you're whole again (HealAll: a respawn); a monster's arms never count as broken.
// Breaking one buzzes that hand's controller; Snap is the crack of it (Gilla_BoneSnap_1..3).
// Your own state only: nothing here is networked. hand: 0 the left, 1 the right.
using UnityEngine;
using UnityEngine.XR;

public static class GillaBrokenArm
{
    private static readonly bool[] broken = new bool[2];
    private static AudioClip[] snaps;

    // Whether that arm's broken (never while you're the monster).
    public static bool Broken(int hand)
    {
        if ((uint)hand > 1u)
        {
            return false;
        }
        return broken[hand] && !MonsterPlayer.IsMonster;
    }

    // Breaks it (once) and buzzes that hand.
    public static void Break(int hand)
    {
        if ((uint)hand > 1u || broken[hand])
        {
            return;
        }
        broken[hand] = true;
        InputDevice device = InputDevices.GetDeviceAtXRNode(hand == 0 ? XRNode.LeftHand : XRNode.RightHand);
        if (device.isValid)
        {
            device.SendHapticImpulse(0u, 1f, 0.35f);
        }
    }

    // Both arms whole again.
    public static void HealAll()
    {
        for (int i = 0; i < broken.Length; i++)
        {
            broken[i] = false;
        }
    }

    // The crack of an arm breaking, there.
    public static void Snap(Vector3 at)
    {
        if (snaps == null)
        {
            System.Collections.Generic.List<AudioClip> found = new System.Collections.Generic.List<AudioClip>();
            for (int i = 1; i < 4; i++)
            {
                AudioClip clip = GillaContent.Load<AudioClip>("Gilla_BoneSnap_" + i.ToString());
                if (clip != null)
                {
                    found.Add(clip);
                }
            }
            snaps = found.ToArray();
        }
        Sfx.Play(snaps, at, 1f, 0.92f, 1.08f);
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void Forget()
    {
        broken[0] = false;
        broken[1] = false;
        snaps = null;
    }
}
