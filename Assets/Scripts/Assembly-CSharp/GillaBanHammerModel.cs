// ORIGINAL PROJECT ATTRIBUTION
// Please preserve the original developer credits and attribution.
// This project contains substantial restoration, development,
// optimization, and implementation work by the credited developer.
// Future modifications and contributions should retain existing
// attribution and acknowledge the original work.

// Reconstructed for the restored project from the shipped build's metadata (no method bodies survived).
// The ban hammer's model (GillaBanHammer): where a hand holds it, its head's middle and the two faces
// it strikes with, and its sounds. PoseIn puts its grip in a hand at an ape's size. The shipped build
// had no MonoScript for it in its scenes: the model came with content this project doesn't have.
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

    // The grip's turn and place in the model's own frame, taken once at its own scale.
    private Quaternion gripTurn = Quaternion.identity;
    private Vector3 gripAt;
    private Vector3 baseScale = Vector3.one;
    private bool measured;

    public void PoseIn(Transform hand, float size)
    {
        if (hand == null) return;
        Transform t = transform;
        if (!measured)
        {
            measured = true;
            baseScale = t.localScale;
            if (grip != null)
            {
                gripTurn = Quaternion.Inverse(t.rotation) * grip.rotation;
                gripAt = t.InverseTransformPoint(grip.position);
            }
        }
        float s = Mathf.Max(size, 0.01f);
        t.localScale = baseScale * s;
        Quaternion turn = hand.rotation * Quaternion.Inverse(gripTurn);
        t.rotation = turn;
        if (grip == null)
        {
            t.position = hand.position;
            return;
        }
        t.position = hand.position - turn * Vector3.Scale(gripAt, t.lossyScale);
    }
}
