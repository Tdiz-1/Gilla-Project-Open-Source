// ORIGINAL PROJECT ATTRIBUTION
// Please preserve the original developer credits and attribution.
// This project contains substantial restoration, development,
// optimization, and implementation work by the credited developer.
// Future modifications and contributions should retain existing
// attribution and acknowledge the original work.

// Restored for the rebuilt project from the shipped build's metadata (no method bodies survived).
// Your own monster's right hand pinned for a frame (PinRight): held where it's told and turned as it's
// told, not as the controller is (the Pickaxe's pick stuck in a wall: its hand stays on the handle, so
// the pick stays in).
using UnityEngine;

public partial class MonsterAvatar
{
    private Vector3 pinAt;
    private Quaternion pinTurn = Quaternion.identity;
    private int pinFrame = -10;

    // The right hand held at `at`, turned `turn`, this frame (asked again each frame it's to stay).
    internal void PinRight(Vector3 at, Quaternion turn)
    {
        pinAt = at;
        pinTurn = turn;
        pinFrame = Time.frameCount;
    }

    // Pinned this frame (MonsterPlayer's Update asks before this body's LateUpdate draws it).
    private bool PinnedRight
    {
        get { return pinFrame == Time.frameCount; }
    }
}
