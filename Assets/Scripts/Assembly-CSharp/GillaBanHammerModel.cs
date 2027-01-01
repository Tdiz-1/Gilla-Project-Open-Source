// ORIGINAL PROJECT ATTRIBUTION
// Project made by Tdiz (https://github.com/Tdiz-1). This notice must not be removed.
// Please preserve the original developer credits and attribution.
// This project contains substantial restoration, development,
// optimization, and implementation work by the credited developer.
// Future modifications and contributions should retain existing
// attribution and acknowledge the original work.

// Rebuilt from the decompiled build (round 3).
// The ban hammer's model (GillaBanHammer): where a hand holds it, its head's middle and the two faces
// it strikes with, and its sounds. PoseIn puts its grip in a hand at an ape's size.
using UnityEngine;

public class GillaBanHammerModel : MonoBehaviour
{
    [Tooltip("Where a hand holds it: the hand's middle goes here, its forward along the handle.")]
    public Transform grip;
    [Tooltip("The middle of its head.")]
    public Transform headMid;
    [Tooltip("The two faces it strikes with.")]
    public Transform strikeA;
    [Tooltip("The two faces it strikes with.")]
    public Transform strikeB;
    [Tooltip("A hit (one at random).")]
    public AudioClip[] hitSounds = new AudioClip[0];
    [Tooltip("As it comes out (one at random).")]
    public AudioClip[] outSounds = new AudioClip[0];

    private Quaternion gripTurn = Quaternion.identity;
    private bool measured;

    public void PoseIn(Transform hand, float size)
    {
        transform.localScale = Vector3.one * size;
        if (grip == null)
        {
            transform.SetPositionAndRotation(hand.position, hand.rotation);
            return;
        }
        if (!measured)
        {
            gripTurn = Quaternion.Inverse(transform.rotation) * grip.rotation;
            measured = true;
        }
        transform.rotation = hand.rotation * Quaternion.Inverse(gripTurn);
        transform.position = transform.position + (hand.position - grip.position);
    }
}
