// ORIGINAL PROJECT ATTRIBUTION
// Project made by Tdiz (https://github.com/Tdiz-1). This notice must not be removed.
// Please preserve the original developer credits and attribution.
// This project contains substantial restoration, development,
// optimization, and implementation work by the credited developer.
// Future modifications and contributions should retain existing
// attribution and acknowledge the original work.

// Rebuilt from the decompiled build (raw ARM64: most of its ISIL analysis was cut short). The hold values and
// the finger curls are the build's own numbers (its static constructor and its array-initialiser data).
//
// How a hand holds a toy: where the toy's grip sits in the palm (at, measured from the hand bone of a hand of
// the usual size), how far it's tilted about the hand's right (tilt), how the thumb is swung out and rolled
// (thumbOut, thumbRoll), and how far each finger joint is curled (curl: 3 joints a finger, 0..1).
using UnityEngine;

public sealed class ToyHold
{
    // Where the hand bone sits from the knuckles, for a hand of the usual size.
    private static readonly Vector3 Wrist = new Vector3(-0.0009f, 0.0376f, -0.0217f);

    public readonly Vector3 at;

    public readonly float tilt;

    public readonly float thumbOut;

    public readonly float thumbRoll;

    public readonly float[] curl;

    private static readonly ToyHold Cane = new ToyHold(new Vector3(0.049f, -0.0173f, 0.01f), 0f, 60f, -40f,
        new float[] { 0.35f, 0.45f, 0.45f, 0.45f, 0.55f, 0.55f, 0.05f, 0f, 0.45f });

    private static readonly ToyHold CaneSmall = new ToyHold(new Vector3(0.0369f, -0.0217f, 0.0125f), -10f, 60f, -40f,
        new float[] { 0.45f, 0.55f, 0.65f, 0.45f, 0.6f, 0.7f, 0.2f, 0.25f, 0.45f });

    private static readonly ToyHold Hammer = new ToyHold(new Vector3(0.0445f, -0.0217f, 0.0125f), -10f, 75f, -60f,
        new float[] { 0.35f, 0.45f, 0.5f, 0.35f, 0.5f, 0.55f, 0.1f, 0.1f, 0.45f });

    private static readonly ToyHold HammerSmall = new ToyHold(new Vector3(0.0391f, -0.026f, 0.015f), -10f, 45f, -20f,
        new float[] { 0.4f, 0.5f, 0.55f, 0.45f, 0.55f, 0.5f, 0.1f, 0.2f, 0.7f });

    private static readonly ToyHold Staff = new ToyHold(new Vector3(0.0397f, -0.0217f, 0.0125f), -10f, 60f, -20f,
        new float[] { 0.45f, 0.55f, 0.6f, 0.45f, 0.55f, 0.6f, 0.2f, 0.4f, 0.45f });

    private static readonly ToyHold StaffSmall = new ToyHold(new Vector3(0.0363f, -0.0217f, 0.0125f), -10f, 60f, -40f,
        new float[] { 0.5f, 0.65f, 0.65f, 0.5f, 0.6f, 0.6f, 0.25f, 0.4f, 0.4f });

    private static readonly ToyHold Revolver = new ToyHold(new Vector3(0.0302f, -0.0142f, 0.0255f), -10f, 15f, -20f,
        new float[] { 0.5f, 0.8f, 0.75f, 0.55f, 0.75f, 0.7f, 0f, 0f, 1.1f });

    private static readonly ToyHold RevolverSmall = new ToyHold(new Vector3(0.0253f, -0.0271f, 0.033f), -10f, 15f, -40f,
        new float[] { 0.2f, 0.9f, 0.85f, 0.45f, 0.8f, 0.85f, 0.2f, 0.25f, 0.25f });

    private static readonly ToyHold Apple = new ToyHold(new Vector3(0.0225f, -0.0285f, 0.0107f), 0f, 15f, 0f,
        new float[] { 0.35f, 0.4f, 0.4f, 0.2f, 0.3f, 0.4f, 0.2f, 0.25f, 0.3f });

    private static readonly ToyHold AppleSmall = new ToyHold(new Vector3(0.0214f, -0.021f, 0.0237f), 0f, 0f, 0f,
        new float[] { 0.3f, 0.4f, 0.35f, 0.3f, 0.4f, 0.35f, 0.2f, 0.4f, 0.35f });

    private static readonly ToyHold Gingerbread = new ToyHold(new Vector3(0.0205f, 0.0185f, 0.0471f), 10f, 110f, -80f,
        new float[] { 0.6f, 0.7f, 0.7f, 0.75f, 1f, 1f, 0.05f, 0.9f, 0.6f });

    private static readonly ToyHold GingerbreadSmall = new ToyHold(new Vector3(0.0217f, 0.0107f, 0.0285f), 0f, 65f, -60f,
        new float[] { 0.55f, 0.75f, 0.7f, 0.75f, 1f, 1f, 0.1f, 0f, 1.1f });

    private static readonly ToyHold Monkey = new ToyHold(new Vector3(0.0471f, -0.0832f, -0.0941f), 0f, 0f, 0f,
        new float[] { 0.2f, 0.5f, 0.5f, 0.2f, 0.5f, 0.5f, 0f, 0.2f, 0.4f });

    public static readonly ToyHold Mug = new ToyHold(new Vector3(0.075f, -0.0307f, -0.0331f), 0f, 40f, -20f,
        new float[] { 0.25f, 0.25f, 0.25f, 0.28f, 0.28f, 0.28f, -0.2f, 0f, 0.58f });

    public static readonly ToyHold Cookie = new ToyHold(new Vector3(0.062f, -0.043f, 0.0595f), 0f, 40f, -20f,
        new float[] { 0.1f, 0.1f, 0.35f, 1.03f, 1.03f, 1.03f, 0f, 0f, 0f });

    public static readonly ToyHold Balloon = new ToyHold(new Vector3(0.0885f, -0.0217f, 0.0125f), 0f, 30f, 0f,
        new float[] { 0.28f, 0.28f, 0.28f, 0.25f, 0.25f, 0.25f, -0.12f, 0f, 0f });

    public static readonly ToyHold Egg = new ToyHold(new Vector3(0.0655f, -0.0217f, 0.0125f), 0f, 30f, 0f,
        new float[] { 0.33f, 0.33f, 0.33f, 0.35f, 0.35f, 0.35f, -0.04f, 0f, 0f });

    public static readonly ToyHold Snowball = new ToyHold(new Vector3(0.0935f, -0.0217f, 0.0125f), 0f, 30f, 0f,
        new float[] { 0.23f, 0.23f, 0.23f, 0.23f, 0.23f, 0.23f, -0.36f, 0f, 0f });

    public static readonly ToyHold SnowballBig = new ToyHold(new Vector3(0.24f, -0.0217f, 0.0125f), 0f, 20f, 0f,
        new float[] { 0.08f, 0.08f, 0.08f, 0.1f, 0.1f, 0.1f, -0.6f, 0f, 0f });

    public static readonly ToyHold Glock = new ToyHold(new Vector3(0.051f, 0.008f, 0.0188f), 0f, 10f, 0f,
        new float[] { 0.58f, 0.58f, 0.58f, 1.03f, 1.03f, 1.03f, -0.4f, 0f, 0f });

    private ToyHold(Vector3 at, float tilt, float thumbOut, float thumbRoll, float[] curl)
    {
        this.at = at;
        this.tilt = tilt;
        this.thumbOut = thumbOut;
        this.thumbRoll = thumbRoll;
        this.curl = curl;
    }

    // Where the grip sits in the world for this hand bone (a hand of the usual size).
    public Vector3 At(Transform hand, bool left)
    {
        return hand.position + hand.rotation * Offset(left ? 1f : -1f, 1f);
    }

    // The hand bone's rotation, tilted about its right as this hold has it.
    public Quaternion Tilted(Transform hand)
    {
        return hand.rotation * Quaternion.AngleAxis(tilt, Vector3.right);
    }

    public static ToyHold Between(ToyHold a, ToyHold b, float t)
    {
        return Between(a, b, t, t);
    }

    // Partway from one hold to another: the place and tilt by t, the thumb and the finger curls by bend.
    public static ToyHold Between(ToyHold a, ToyHold b, float t, float bend)
    {
        float[] curls = new float[a.curl.Length];
        for (int i = 0; i < curls.Length; i++)
        {
            curls[i] = Mathf.Lerp(a.curl[i], b.curl[i], bend);
        }
        return new ToyHold(Vector3.Lerp(a.at, b.at, t), Mathf.Lerp(a.tilt, b.tilt, t),
            Mathf.Lerp(a.thumbOut, b.thumbOut, bend), Mathf.Lerp(a.thumbRoll, b.thumbRoll, bend), curls);
    }

    // The hold for a toy: its hold shape first, then its kind (none for the other kinds). small: the toy is
    // small in the hand.
    public static ToyHold Of(ToyKind kind, HoldShape shape, bool small)
    {
        if (shape == HoldShape.Gingerbread)
        {
            return small ? GingerbreadSmall : Gingerbread;
        }
        if (shape == HoldShape.Staff)
        {
            return small ? StaffSmall : Staff;
        }
        if (shape == HoldShape.Hammer)
        {
            return small ? HammerSmall : Hammer;
        }
        switch (kind)
        {
            case ToyKind.Monkey:
                return Monkey;
            case ToyKind.Revolver:
                return small ? RevolverSmall : Revolver;
            case ToyKind.Apple:
                return small ? AppleSmall : Apple;
            case ToyKind.CandyCane:
                return small ? CaneSmall : Cane;
        }
        return null;
    }

    // The grip's place from the hand bone, for a side (1 left, -1 right) and a hand size: the hand grows about
    // a point 0.0282 m across from the bone.
    public Vector3 Offset(float side, float size)
    {
        return new Vector3(((at.x - 0.0282f) * size + 0.0282f) * side, at.y * size, at.z * size);
    }

    // The toy's turn in the hand: tilted about the hand's right, and an apple in a left hand turned round.
    public Quaternion Turn(ToyKind kind, bool left)
    {
        Quaternion turn = Quaternion.AngleAxis(tilt, Vector3.right);
        Quaternion flip = kind == ToyKind.Apple && left ? Quaternion.AngleAxis(180f, Vector3.forward) : Quaternion.identity;
        return turn * flip;
    }

    // How far a finger's joint bends about its axis (finger 2: the thumb, which bends less and, at its root,
    // is also swung out and rolled). share: the part of the curl to use.
    public Quaternion Bend(int finger, int joint, Vector3 axis, Vector3 outAxis, Vector3 rollAxis, float share = 1f)
    {
        if (curl == null || joint > 2)
        {
            return Quaternion.identity;
        }
        int i = finger * 3 + joint;
        if (i >= curl.Length)
        {
            return Quaternion.identity;
        }
        Quaternion bend = Quaternion.AngleAxis((finger == 2 ? 50f : 80f) * (curl[i] * share), axis);
        if (finger == 2 && joint == 0)
        {
            bend = bend * (Quaternion.AngleAxis(thumbOut, outAxis) * Quaternion.AngleAxis(thumbRoll, rollAxis));
        }
        return bend;
    }

    // The thumb root's axes, in the root bone's own space: out (across the palm) and roll (along the thumb,
    // flipped for a right hand).
    public static void ThumbAxes(Transform root, Transform end, Vector3 palm, bool left, out Vector3 outAxis, out Vector3 rollAxis)
    {
        Vector3 along = (end.position - root.position).normalized;
        Vector3 across = Vector3.Cross(along, palm).normalized;
        outAxis = root.InverseTransformDirection(across);
        rollAxis = root.InverseTransformDirection(left ? along : -along);
    }

    // A toy's "Grip" child. On a cosmetic ("Cos_<name>") it's put where its catalog prefab's grip is.
    public static Transform GripOf(Transform toy)
    {
        Transform grip = toy != null ? toy.Find("Grip") : null;
        if (grip == null)
        {
            return grip;
        }
        if (!toy.name.StartsWith("Cos_"))
        {
            return grip;
        }
        CosmeticCatalog.Entry entry = CosmeticCatalog.Of(CosmeticCatalog.IdOf(toy.name.Substring(4)));
        Transform from = null;
        if (entry != null && entry.prefab != null)
        {
            from = entry.prefab.transform.Find("Grip");
        }
        if (from != null)
        {
            grip.localPosition = from.localPosition;
            grip.localRotation = from.localRotation;
        }
        return grip;
    }

    // Puts a toy in a hand's bones by its grip, sized to the hand, and gives the hold used (null: the hand is
    // too small to measure, or the toy has no hold).
    public static ToyHold InBones(Transform toy, Transform grip, ToyKind kind, HoldShape shape, Transform hand, Transform index1, Transform pinkie1, bool left)
    {
        Vector3 finger;
        Vector3 palm;
        Vector3 knuckles;
        ApeAvatarDriver.HandFrame(hand, index1, pinkie1, left, out finger, out palm, out knuckles);
        float size = Vector3.Distance(hand.position, knuckles) / 0.0867f;
        float side = left ? 1f : -1f;
        if (size < 1e-05f)
        {
            return null;
        }
        float toySize = Mathf.Abs(toy.lossyScale.x);
        ToyHold hold = Of(kind, shape, toySize / size < 1.62f);
        if (hold == null)
        {
            return null;
        }
        // The hand bone's frame, then the toy's turn in it.
        Quaternion frame = Quaternion.LookRotation(finger, palm) * Quaternion.Inverse(Quaternion.LookRotation(CosmeticToy.FingersInHand, new Vector3(side, 0f, 0f)));
        Quaternion turned = frame * hold.Turn(kind, left);
        Vector3 fromWrist = hold.at - Wrist;
        toy.rotation = turned * Quaternion.Inverse(grip.localRotation);
        Vector3 toyAt = toy.position;
        Vector3 want = hand.position + frame * (new Vector3(side * fromWrist.x, fromWrist.y, fromWrist.z) * size);
        toy.position = toyAt + (want - grip.position);
        return hold;
    }
}
