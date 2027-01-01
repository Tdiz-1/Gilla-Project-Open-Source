// ORIGINAL PROJECT ATTRIBUTION
// Project made by Tdiz (https://github.com/Tdiz-1). This notice must not be removed.
// Please preserve the original developer credits and attribution.
// This project contains substantial restoration, development,
// optimization, and implementation work by the credited developer.
// Future modifications and contributions should retain existing
// attribution and acknowledge the original work.

// Rebuilt from the decompiled build (raw ARM64: its ISIL analysis was cut short).
// A toy cosmetic: carried on the back (or forearm) and held in a hand by its grip. How the hand holds it
// (where it sits in the palm and how it's turned) comes from ToyHold, by its kind and hold shape.
using UnityEngine;

// How a hand holds a toy (the build's global enum; ToyHold.Of reads it).
public enum HoldShape
{
    ByKind = 0,
    Hammer = 1,
    Staff = 2,
    Gingerbread = 3
}

public partial class CosmeticToy : MonoBehaviour
{
    public ToyKind kind;
    [Tooltip("How a hand holds it (ByKind: as its kind is held).")]
    public HoldShape shape;
    [Tooltip("Where a hand holds it: the middle of the hand goes here, the hand's forward along its forward, its up along its up.")]
    public Transform grip;
    [Tooltip("The bit you reach for while it's on you (none: the grip).")]
    public Transform grab;
    [Tooltip("How near (m) a hand must come to that bit to take it.")]
    public float reach = 0.2f;
    [Tooltip("What it spins about on your finger: the revolver's trigger guard.")]
    public Transform spin;
    [Tooltip("Kept on your forearm rather than your back.")]
    public bool onArm;
    public static readonly Vector3 FingersInHand = new Vector3(0f, -0.866f, 0.5f);
    public static readonly Vector3 HeadInHand = new Vector3(0f, 0.5f, 0.866f);

    // Lives in your hand, not on your body: the monkey, the revolver, the apple and the candy cane.
    public bool LivesInHand
    {
        get { return (int)kind < 7 && ((116 >> (int)kind) & 1) != 0; }
    }

    public void PoseIn(Transform hand, float palmSide = 1)
    {
        if (kind == ToyKind.Revolver && grip != null)
        {
            heldBy = hand;
            heldSide = palmSide;
        }
        if (kind != ToyKind.Monkey && Hold != null && grip != null)
        {
            PoseAt(GripAt(hand, palmSide), GripTurn(hand, palmSide));
            return;
        }
        if (kind != ToyKind.Monkey || grip == null || grab == null)
        {
            PoseAt(hand.position, hand.rotation);
            return;
        }
        // The monkey: held by its grab, hanging out of the side of the fist.
        Vector3 right = hand.right;
        float side = palmSide < 0f ? -1f : 1f;
        Vector3 scale = hand.lossyScale;
        Vector3 up = hand.rotation * HeadInHand;
        Quaternion turn = Quaternion.LookRotation(-side * right, up);
        Quaternion invGrip = Quaternion.Inverse(grip.rotation);
        Vector3 offset = invGrip * (grab.position - grip.position);
        float outward = scale.x * 0.02f + offset.magnitude * 0.22f;
        Vector3 at = side * right * outward + hand.position;
        at += scale.x * 0.025f * (hand.rotation * FingersInHand);
        PoseAt(at - turn * offset, turn);
    }

    public ToyHold Hold
    {
        get { return ToyHold.Of(kind, shape, false); }
    }

    public float HoldShare
    {
        get { return 1f; }
    }

    // How big it is next to the ape's hand (the toys were made at 1.8 times the hand).
    private float SizeInHand
    {
        get { return Mathf.Abs(transform.lossyScale.x) / 1.8f; }
    }

    // How far its grip's middle sits out of the palm.
    public float GripOut
    {
        get
        {
            ToyHold hold = Hold;
            if (hold == null)
            {
                return 0f; // RECOVERY: guard while ToyHold is a stand-in (the build has no null check)
            }
            return Mathf.Abs(hold.Offset(1f, SizeInHand).x) + Nudge.x;
        }
    }

    // Where its grip goes in this hand.
    public Vector3 GripAt(Transform hand, float palmSide)
    {
        ToyHold hold = Hold;
        if (hold == null)
        {
            return hand.position; // RECOVERY: guard while ToyHold is a stand-in (the build has no null check)
        }
        float size = SizeInHand;
        float side = palmSide < 0f ? -1f : 1f;
        Vector3 off = hold.Offset(side, size);
        Vector2 nudge = Nudge;
        Vector3 pos = hand.position;
        Quaternion rot = hand.rotation;
        Vector3 local = new Vector3(off.x + side * nudge.x, off.y, off.z) + FingersInHand * Nudge.y;
        return pos + rot * local;
    }

    public Quaternion GripTurn(Transform hand, float palmSide)
    {
        Quaternion rot = hand.rotation;
        ToyHold hold = Hold;
        if (hold == null)
        {
            return rot; // RECOVERY: guard while ToyHold is a stand-in (the build has no null check)
        }
        return rot * hold.Turn(kind, palmSide > 0f);
    }

    private Vector2 Nudge
    {
        get
        {
            if (kind == ToyKind.CandyCane && shape == HoldShape.ByKind)
            {
                return new Vector2(0f, 0f);
            }
            return Vector2.zero;
        }
    }

    // How far the fingers close round it.
    public float GripCurl
    {
        get
        {
            float curl = kind == ToyKind.Monkey ? 0.4f : 1f;
            return kind == ToyKind.Apple ? 0.45f : curl;
        }
    }

    public void Sit(Vector3 at, Vector3 behind)
    {
        PoseAt(at, Quaternion.LookRotation(behind, Vector3.up));
    }

    // Held in an ape's hand bones (another player's ape).
    public ToyHold HoldInBones(Transform hand, Transform index1, Transform pinkie1, bool left)
    {
        if (grip == null)
        {
            return null;
        }
        return ToyHold.InBones(transform, grip, kind, shape, hand, index1, pinkie1, left);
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
        t.rotation = turn * Quaternion.Inverse(grip.localRotation);
        Transform self = transform;
        self.position = self.position + (at - grip.position);
    }

    public Vector3 GrabPoint
    {
        get
        {
            Transform t = grab != null ? grab : (grip != null ? grip : transform);
            return t.position;
        }
    }

    public static float Elastic(float t)
    {
        if (t <= 0f)
        {
            return 0f;
        }
        if (t >= 1f)
        {
            return 1f;
        }
        return Mathf.Pow(2f, t * -10f) * Mathf.Sin((t - 0.075f) * 6.283185f / 0.3f) + 1f;
    }

    // RECOVERY: kept for project callers (not in build) - CosmeticWearer and GillaToys place an un-held toy
    // on the spine with it. Where an un-held toy rests on the spine (its local position, and a turn after
    // the bone's own).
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
            pos = new Vector3(0f, 0.108f, -0.086f);
            turn = Quaternion.Euler(0f, 180f, 0f);
        }
        else if (n.StartsWith("Cos_Apple"))
        {
            pos = new Vector3(0f, 0.083f, -0.286f);
        }
        else if (n.StartsWith("Cos_Revolver"))
        {
            pos = new Vector3(-0.058f, 0.035f, -0.093f);
            turn = Quaternion.Euler(0f, 90f, 0f);
        }
        else if (n.StartsWith("Cos_ElfCandyCane"))
        {
            pos = new Vector3(0.009f, 0.057f, -0.132f);
            turn = Quaternion.Euler(-90f, 0f, 0f);
        }
    }
}
