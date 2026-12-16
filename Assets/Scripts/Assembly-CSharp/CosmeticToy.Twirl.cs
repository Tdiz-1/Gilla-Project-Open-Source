// ORIGINAL PROJECT ATTRIBUTION
// Please preserve the original developer credits and attribution.
// This project contains substantial restoration, development,
// optimization, and implementation work by the credited developer.
// Future modifications and contributions should retain existing
// attribution and acknowledge the original work.

// Reconstructed for the restored project from the shipped build's metadata (no method bodies survived).
// What the shipped build's toys added: a held toy's grip pose kept apart (PoseGrip, GripAt, GripOut),
// the revolver twirled round your index finger by its trigger guard (Twirl, PoseTwirl: it spins up
// while you hold the trigger, and on letting go it spins on to its next full turn and drops back into
// your grip), a toy held in another ape's hand bones (HoldInBones), and a toy kept on your forearm
// (onArm, GillaToys.KeepOnArm).
// This project has no revolver (nor hot dog) toy, so the twirl never runs here; the other toys pose
// exactly as before (their GripOut is 0).
using System;
using UnityEngine;

public partial class CosmeticToy : MonoBehaviour
{
    // Not serialized (this class's saved layout is kind, grip, grab, reach): found by name when unset.
    [NonSerialized]
    [Tooltip("What it spins about on your finger: the revolver's trigger guard (none: a child named Spin, else its grip).")]
    public Transform spin;
    [NonSerialized]
    [Tooltip("Kept on your forearm rather than your back (GillaToys: while your back's taken).")]
    public bool onArm;
    // Where the guard sits on your index finger, in the hand's frame (at the ape's own size): out along
    // the fingers to the first knuckle, a little towards the thumb.
    public static readonly Vector3 GuardOnFinger = new Vector3(0f, -0.051f, 0.041f);
    // Whether twirlers twirl at all.
    public static bool Twirls = true;

    private const float TwirlTop = 1080f;       // degrees a second, at full spin
    private const float SpinUp = 0.35f;         // seconds to full spin
    private const float SlideOn = 0.12f;        // seconds from the grip onto the finger, and back
    private const float CatchSpeed = 540f;      // at least this fast on to the catch
    private const float GripSkin = 0.012f;      // a thin grip's middle out of the palm (m, at size 1)

    private float twirlTotal;
    private float twirlSpeed;
    private float slide;
    private float catchAt;
    private bool finishing;
    private Transform heldBy;
    private float heldSide = 1f;

    // Lives in your hand, not on your body (the monkey).
    public bool LivesInHand
    {
        get { return kind == ToyKind.Monkey; }
    }

    // How far its grip's middle sits out of the palm (m): the thin ones' (the hot dog, the revolver).
    public float GripOut
    {
        get
        {
            if (kind != ToyKind.HotDog && kind != ToyKind.Revolver) return 0f;
            return GripSkin * Mathf.Max(MonsterPlayer.ApeSize, 0.01f);
        }
    }

    public bool Twirling
    {
        get { return twirlSpeed > 0f || slide > 0f; }
    }

    // In a hand, in its grip (not on the finger).
    public bool Gripped
    {
        get { return heldBy != null && !Twirling; }
    }

    // Where the guard goes on the finger of the hand that holds it.
    public Vector3 FingerPoint
    {
        get
        {
            if (heldBy == null) return transform.position;
            Vector3 g = GuardOnFinger;
            g.x *= heldSide >= 0f ? 1f : -1f;
            return heldBy.position + heldBy.rotation * (g * Mathf.Max(MonsterPlayer.ApeSize, 0.01f));
        }
    }

    public float TwirlAngle
    {
        get { return Mathf.Repeat(twirlTotal, 360f); }
    }

    public float TwirlTotal
    {
        get { return twirlTotal; }
    }

    public float TwirlSlide
    {
        get { return slide; }
    }

    private Transform Pivot
    {
        get
        {
            if (spin == null)
            {
                spin = transform.Find("Spin");
            }
            if (spin != null) return spin;
            return grip != null ? grip : transform;
        }
    }

    private void PoseGrip(Transform hand, float palmSide)
    {
        PoseAt(GripAt(hand, palmSide), hand.rotation);
    }

    // Where its grip goes in this hand.
    public Vector3 GripAt(Transform hand, float palmSide)
    {
        float side = palmSide >= 0f ? 1f : -1f;
        return hand.position + hand.right * (side * GripOut);
    }

    // Spins it on (on) or lets it finish its turn (off); true while it's off the grip. Call once a frame
    // while it's held, then PoseIn as ever.
    public bool Twirl(bool on, float dt)
    {
        if (kind != ToyKind.Revolver || !Twirls || heldBy == null)
        {
            on = false;
            if (!Twirling) return false;
        }
        if (on)
        {
            finishing = false;
            twirlSpeed = Mathf.MoveTowards(twirlSpeed, TwirlTop, TwirlTop * dt / SpinUp);
            slide = Mathf.MoveTowards(slide, 1f, dt / SlideOn);
        }
        else if (twirlSpeed > 0f)
        {
            if (!finishing)
            {
                finishing = true;
                // The next full turn that's still ahead of it (a quarter turn at least): it lands in the grip.
                catchAt = Mathf.Ceil((twirlTotal + 90f) / 360f) * 360f;
            }
            twirlSpeed = Mathf.Max(twirlSpeed, CatchSpeed);
            if (twirlTotal + twirlSpeed * dt >= catchAt)
            {
                twirlTotal = catchAt;
                twirlSpeed = 0f;
                finishing = false;
            }
        }
        else
        {
            slide = Mathf.MoveTowards(slide, 0f, dt / SlideOn);
        }
        twirlTotal += twirlSpeed * dt;
        if (twirlTotal > 36000f && !finishing)
        {
            twirlTotal = Mathf.Repeat(twirlTotal, 360f);
        }
        return Twirling;
    }

    // Turned `angle` degrees about the finger through its guard, `onFinger` of the way from the grip.
    public void PoseTwirl(float angle, float onFinger)
    {
        Transform hand = heldBy;
        if (hand == null) return;
        PoseGrip(hand, heldSide);
        float side = heldSide >= 0f ? 1f : -1f;
        Vector3 axis = hand.right * side;
        Transform pivot = Pivot;
        Vector3 target = Vector3.LerpUnclamped(pivot.position, FingerPoint, Mathf.Clamp01(onFinger));
        Transform t = transform;
        t.rotation = Quaternion.AngleAxis(angle, axis) * t.rotation;
        t.position += target - pivot.position;
    }

    // Held in an ape's hand bones (another player's ape): the hand bone, the index and pinkie fingers'
    // first bones; left for the left hand.
    public void HoldInBones(Transform hand, Transform index1, Transform pinkie1, bool left)
    {
        if (hand == null) return;
        float side = left ? 1f : -1f;
        if (index1 == null || pinkie1 == null)
        {
            PoseIn(hand, side);
            return;
        }
        Vector3 knuckles = Vector3.Lerp(index1.position, pinkie1.position, 0.5f);
        Vector3 across = index1.position - pinkie1.position;
        Vector3 toKnuckles = knuckles - hand.position;
        if (across.sqrMagnitude < 1e-8f || toKnuckles.sqrMagnitude < 1e-8f)
        {
            PoseIn(hand, side);
            return;
        }
        // A stick in a fist runs across the palm and out on the thumb's side; the hand's top is back
        // towards the wrist from the knuckles.
        Vector3 forward = across.normalized;
        Vector3 up = Vector3.ProjectOnPlane(-toKnuckles, forward);
        if (up.sqrMagnitude < 1e-8f) up = hand.up;
        Quaternion turn = Quaternion.LookRotation(forward, up.normalized);
        Vector3 palm = Vector3.Lerp(hand.position, knuckles, 0.5f);
        heldBy = null;
        StopTwirl();
        PoseAt(palm + turn * Vector3.right * (side * GripOut), turn);
    }

    // Out of every hand (it's gone home, or been thrown): no twirl left over.
    internal void LetGoOfIt()
    {
        heldBy = null;
        StopTwirl();
    }

    private void StopTwirl()
    {
        twirlSpeed = 0f;
        slide = 0f;
        finishing = false;
        twirlTotal = 0f;
    }
}
