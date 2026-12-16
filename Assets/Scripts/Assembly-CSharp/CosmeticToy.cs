// ORIGINAL PROJECT ATTRIBUTION
// Please preserve the original developer credits and attribution.
// This project contains substantial restoration, development,
// optimization, and implementation work by the credited developer.
// Future modifications and contributions should retain existing
// attribution and acknowledge the original work.

// Reconstructed from the IL2CPP build (decompiled, not the original source).
using UnityEngine;

public partial class CosmeticToy : MonoBehaviour
{
    public ToyKind kind;
    [Tooltip("Where a hand holds it: the middle of the hand goes here, the hand's forward along its forward, its up along its up.")]
    public Transform grip;
    [Tooltip("The bit you reach for while it's on you (none: the grip).")]
    public Transform grab;
    [Tooltip("How near (m) a hand must come to that bit to take it.")]
    public float reach = 0.2f;
    private const float PalmSkin = 0.02f;
    public static readonly Vector3 FingersInHand = new Vector3(0f, -0.866f, 0.5f);
    public static readonly Vector3 HeadInHand = new Vector3(0f, 0.5f, 0.866f);
    private const float IntoPalm = 0.025f;

    // Where an un-held toy rests on the spine (its local position, and a turn after the bone's own). The first toys
    // (Scythe, Black Hole, Monkey) were modelled for the spine and rest at its zero; the newer ones were modelled
    // round their own middle, so at zero they sat inside the hips (Gingerbread Man), through the belly (Revolver,
    // Candy Cane) or floating in front of it (Apple). These put them on the back, just off it, where the backpack
    // sits (GillaBackpack.onBack: 0, 0.12, -0.087 in spine space; the torso's back is at z -0.074).
    public static void RestPose(GameObject toy, out Vector3 pos, out Quaternion turn)
    {
        pos = Vector3.zero;
        turn = Quaternion.identity;
        if (toy == null)
        {
            return;
        }
        string n = toy.name;
        if (n.StartsWith("Cos_GingerbreadMan"))
        {
            pos = new Vector3(0f, 0.108f, -0.086f);       // flat on the back, facing out
            turn = Quaternion.Euler(0f, 180f, 0f);
        }
        else if (n.StartsWith("Cos_Apple"))
        {
            pos = new Vector3(0f, 0.083f, -0.286f);       // the apple's middle at (0, 0.12, -0.109)
        }
        else if (n.StartsWith("Cos_Revolver"))
        {
            pos = new Vector3(-0.058f, 0.035f, -0.093f);  // across the small of the back, barrel to the right
            turn = Quaternion.Euler(0f, 90f, 0f);
        }
        else if (n.StartsWith("Cos_ElfCandyCane"))
        {
            pos = new Vector3(0.009f, 0.057f, -0.132f);   // upright on the back
            turn = Quaternion.Euler(-90f, 0f, 0f);
        }
    }

    public Vector3 GrabPoint
    {
        get
        {
            Transform t;
            if (grab != null)
            {
                t = grab;
            }
            else if (grip != null)
            {
                t = grip;
            }
            else
            {
                t = transform;
            }
            return t.position;
        }
    }

    public void PoseIn(Transform hand, float palmSide = 1)
    {
        heldBy = hand;
        heldSide = palmSide;
        if (Twirling)
        {
            // On your finger by its guard (CosmeticToy.Twirl.cs).
            PoseTwirl(TwirlAngle, TwirlSlide);
            return;
        }
        if (kind == ToyKind.Monkey && !(grip == null) && !(grab == null))
        {
            Vector3 right = hand.right;
            float side = 0f <= palmSide ? 1f : -1f;
            Vector3 scale = hand.lossyScale;
            Vector3 up = hand.rotation * HeadInHand;
            Quaternion turn = Quaternion.LookRotation(-(side * right), up);
            Quaternion invGrip = Quaternion.Inverse(grip.rotation);
            Vector3 offset = invGrip * (grab.position - grip.position);
            Vector3 handPos = hand.position;
            float outward = scale.x * PalmSkin + offset.magnitude * 0.22f;
            Vector3 fingers = hand.rotation * FingersInHand;
            float into = scale.x * IntoPalm;
            Vector3 turned = turn * offset;
            Vector3 at = side * right * outward + handPos + into * fingers - turned;
            PoseAt(at, turn);
            return;
        }
        PoseGrip(hand, palmSide);
    }

    public void Sit(Vector3 at, Vector3 behind)
    {
        Quaternion turn = Quaternion.LookRotation(behind, Vector3.up);
        PoseAt(at, turn);
    }

    public void PoseAt(Vector3 at, Quaternion turn)
    {
        bool noGrip = grip == null;
        Transform t = transform;
        if (noGrip)
        {
            t.SetPositionAndRotation(at, turn);
            return;
        }
        Quaternion inv = Quaternion.Inverse(grip.localRotation);
        t.rotation = turn * inv;
        Transform self = transform;
        self.position = self.position + (at - grip.position);
    }

    public static float Elastic(float t)
    {
        float result = 0f;
        if (0f < t)
        {
            result = 1f;
            if (t < 1f)
            {
                result = Mathf.Pow(2f, t * -10f) * Mathf.Sin(((t - 0.075f) * 6.2831855f) / 0.3f) + 1f;
            }
        }
        return result;
    }
}
