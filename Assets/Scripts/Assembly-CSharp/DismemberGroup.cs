// ORIGINAL PROJECT ATTRIBUTION
// Project made by Tdiz (https://github.com/Tdiz-1). This notice must not be removed.
// Please preserve the original developer credits and attribution.
// This project contains substantial restoration, development,
// optimization, and implementation work by the credited developer.
// Future modifications and contributions should retain existing
// attribution and acknowledge the original work.

// Reconstructed from the IL2CPP build (decompiled, not the original source).
// Rebuilt from the decompiled build (round 3): every method body follows the build's code.
// All copies of one ape (first-person body, full body, mirror copies) tear together. The ape's own
// Player gets the torn arm's hand disabled here.
using System;
using UnityEngine;
using UnityEngine.XR;
using Random = UnityEngine.Random;

public partial class DismemberGroup : MonoBehaviour
{
    public Dismemberment[] copies;
    [Tooltip("How hard a torn part is flung, m/s.")]
    public float flingSpeed = 2.5f;
    [Range(0, 1)]
    public float tearHaptic = 1f;
    public float tearHapticSeconds = 0.35f;

    public bool IsTorn(ApePart part)
    {
        if (copies != null && copies.Length != 0 && copies[0] != null)
            return copies[0].IsTorn(part);
        return false;
    }

    private void Each(Action<Dismemberment> does)
    {
        for (int i = 0; i < copies.Length; i++)
        {
            if (copies[i] != null)
                does(copies[i]);
        }
    }

    public void Tear(ApePart part)
    {
        if (copies == null || copies.Length == 0 || copies[0] == null || copies[0].IsTorn(part))
            return;

        Vector3 velocity = transform.up * 1.5f + Random.insideUnitSphere * 0.6f;
        if (part == ApePart.ArmR)
            velocity += transform.right * flingSpeed;
        else if (part == ApePart.ArmL)
            velocity -= transform.right * flingSpeed;
        else
            velocity += transform.up * flingSpeed + transform.forward * 0.8f;

        Each(c => c.Tear(part, velocity));
        Torn(part);
    }

    private void Buzz(XRNode node)
    {
        InputDevice device = InputDevices.GetDeviceAtXRNode(node);
        if (device.isValid)
            device.SendHapticImpulse(0u, tearHaptic, tearHapticSeconds);
    }

    // RECOVERY: the build repeats this inline in Tear, Drop and Saw; one helper here, same calls.
    private void Torn(ApePart part)
    {
        if (part != ApePart.ArmR)
            Buzz(XRNode.LeftHand);
        if (part != ApePart.ArmL)
            Buzz(XRNode.RightHand);
        HandOff(part);
    }

    // The ape's own Player loses the torn arm's hand.
    private void HandOff(ApePart part)
    {
        GorillaLocomotion.Player player = GetComponent<GorillaLocomotion.Player>();
        if (player == null) return;
        if (part == ApePart.ArmL)
            player.leftHandDisabled = true;
        else if (part == ApePart.ArmR)
            player.rightHandDisabled = true;
    }

    public void ResetAll()
    {
        Each(c => c.ResetAll());
        GorillaLocomotion.Player player = GetComponent<GorillaLocomotion.Player>();
        if (player != null)
        {
            player.leftHandDisabled = false;
            player.rightHandDisabled = false;
        }
    }
}
