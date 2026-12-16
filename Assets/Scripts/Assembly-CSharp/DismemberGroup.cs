// ORIGINAL PROJECT ATTRIBUTION
// Please preserve the original developer credits and attribution.
// This project contains substantial restoration, development,
// optimization, and implementation work by the credited developer.
// Future modifications and contributions should retain existing
// attribution and acknowledge the original work.

// Reconstructed from the IL2CPP build (decompiled, not the original source).
using UnityEngine;
using UnityEngine.XR;

public partial class DismemberGroup : MonoBehaviour
{
    public Dismemberment[] copies;
    [Tooltip("How hard a torn part is flung, m/s.")]
    public float flingSpeed = 2.5f;
    [Range(0, 1)]
    public float tearHaptic = 1f;
    public float tearHapticSeconds = 0.35f;

    // Your own rig (NetworkBootstrap's): a hand whose arm is off is left out of the locomotion (it touches
    // and pushes nothing) until the arm's back (GillaStumps).
    private void Update()
    {
        NetworkBootstrap rig = NetworkBootstrap.Instance;
        if (rig == null || rig.tearing != this)
        {
            return;
        }
        GorillaLocomotion.Player player = GorillaLocomotion.Player.Instance;
        if (player == null)
        {
            return;
        }
        bool left = IsTorn(ApePart.ArmL);
        bool right = IsTorn(ApePart.ArmR);
        if (player.leftHandDisabled != left)
        {
            player.leftHandDisabled = left;
        }
        if (player.rightHandDisabled != right)
        {
            player.rightHandDisabled = right;
        }
    }

    // Off: torn, sawn or cut off on any copy of the body (the first copy alone missed saw cuts that landed on
    // the others first, or fell back to another way off on it), or sawn through and its cut still being worked
    // out (MarkOff: the hand's out of use the moment the saw's through, not a few frames later).
    public bool IsTorn(ApePart part)
    {
        int k = (int)part;
        if (k >= 0 && k < offNow.Length && offNow[k])
        {
            return true;
        }
        if (copies == null)
        {
            return false;
        }
        for (int i = 0; i < copies.Length; i++)
        {
            Dismemberment.Part p = copies[i] != null ? copies[i].Find(part) : null;
            if (p != null && p.torn)
            {
                return true;
            }
        }
        return false;
    }

    // This part's coming off (a saw's gone through it here; its cut lands on the copies in a frame or two).
    public void MarkOff(ApePart part)
    {
        if (part == ApePart.Head) return;   // only arms (a head off is death, its own way)
        int k = (int)part;
        if (k >= 0 && k < offNow.Length) offNow[k] = true;
    }

    private readonly bool[] offNow = new bool[3];

    public void Tear(ApePart part)
    {
        if (copies == null || copies.Length == 0)
        {
            return;
        }
        if (copies[0] == null)
        {
            return;
        }
        Dismemberment.Part p = copies[0].Find(part);
        if (p != null && p.torn)
        {
            return;
        }

        Vector3 velocity = transform.up * 1.5f + Random.insideUnitSphere * 0.6f;
        if (part == ApePart.ArmL)
        {
            velocity -= transform.right * flingSpeed;
        }
        else if (part == ApePart.ArmR)
        {
            velocity += transform.right * flingSpeed;
        }
        else
        {
            velocity += transform.up * flingSpeed + transform.forward * 0.8f;
        }

        for (int i = 0; i < copies.Length; i++)
        {
            Dismemberment copy = copies[i];
            if (copy != null)
            {
                copy.Tear(part, velocity);
            }
        }

        if (part == ApePart.ArmR)
        {
            Buzz(XRNode.RightHand);
        }
        else
        {
            Buzz(XRNode.LeftHand);
            if (part != ApePart.ArmL)
            {
                Buzz(XRNode.RightHand);
            }
        }

        // No 'Player' type exists in this project; the arm-torn flags below were a
        // reconstruction guess with no backing type. Intent kept for reference.
        /* ? */ // Player player = GetComponent<Player>();
        /* ? */ // if (part == ApePart.ArmL && player != null) player.leftArmTorn = true;
        /* ? */ // if (part == ApePart.ArmR && player != null) player.rightArmTorn = true;
    }

    private void Buzz(XRNode node)
    {
        InputDevice device = InputDevices.GetDeviceAtXRNode(node);
        if (device.isValid)
        {
            device.SendHapticImpulse(0u, tearHaptic, tearHapticSeconds);
        }
    }

    public void ResetAll()
    {
        for (int k = 0; k < offNow.Length; k++) offNow[k] = false;
        for (int i = 0; i < copies.Length; i++)
        {
            Dismemberment copy = copies[i];
            if (copy != null)
            {
                copy.ResetAll();
            }
        }
        // No 'Player' type exists in this project; reconstruction guess kept for reference.
        /* ? */ // Player player = GetComponent<Player>();
        /* ? */ // if (player != null) { player.leftArmTorn = false; player.rightArmTorn = false; }
    }
}
