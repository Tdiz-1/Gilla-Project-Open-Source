// ORIGINAL PROJECT ATTRIBUTION
// Project made by Tdiz (https://github.com/Tdiz-1). This notice must not be removed.
// Please preserve the original developer credits and attribution.
// This project contains substantial restoration, development,
// optimization, and implementation work by the credited developer.
// Future modifications and contributions should retain existing
// attribution and acknowledge the original work.

// Rebuilt from the decompiled build (raw ARM64: its ISIL analysis was cut short).
// The revolver twirled round your index finger by its trigger guard (spin): it spins up while you hold
// the trigger, and on letting go it spins on to a full turn at least 120 degrees ahead and drops back
// into your grip.
using UnityEngine;

public partial class CosmeticToy : MonoBehaviour
{
    private float twirlTotal;
    private float twirlSpeed;
    private float slide;
    private float catchAt;
    private bool finishing;
    private Transform heldBy;
    private float heldSide = 1f;
    private static readonly bool Twirls = true;
    // Where the guard sits on your index finger, in the hand's frame (at the ape's own size).
    public static readonly Vector3 GuardOnFinger = new Vector3(0f, -0.0407f, 0.0481f);

    public bool Twirling
    {
        get { return twirlSpeed > 0f; }
    }

    // In a hand, in its grip (the apple and candy cane always; the revolver while it isn't twirling).
    public bool Gripped
    {
        get
        {
            if (kind == ToyKind.Apple || kind == ToyKind.CandyCane)
            {
                return true;
            }
            if (kind == ToyKind.Revolver && twirlSpeed <= 0f)
            {
                return true;
            }
            return kind == ToyKind.Monkey;
        }
    }

    // Spins it up (on) or lets it finish its turn; true on the frame it lands back in the grip.
    public bool Twirl(bool on, float dt)
    {
        if (spin == null || !Twirls)
        {
            twirlSpeed = 0f;
            slide = 0f;
            twirlTotal = 0f;
            finishing = false;
            return false;
        }
        float speed = twirlSpeed;
        if (on)
        {
            finishing = false;
            speed = Mathf.MoveTowards(speed, 2520f, dt * 12600f);
            twirlSpeed = speed;
        }
        else if (speed > 0f)
        {
            if (!finishing)
            {
                finishing = true;
                catchAt = (Mathf.Floor(twirlTotal / 360f) + 1f) * 360f;
                if (catchAt - twirlTotal < 120f)
                {
                    catchAt += 360f;
                }
            }
            speed = Mathf.Max(speed, 1440f);
            twirlSpeed = speed;
        }
        if (speed <= 0f)
        {
            return false;
        }
        float total = speed * dt + twirlTotal;
        float s;
        if (finishing)
        {
            if (total >= catchAt)
            {
                twirlSpeed = 0f;
                slide = 0f;
                twirlTotal = 0f;
                finishing = false;
                return true;
            }
            twirlTotal = total;
            // back off the finger over the last 120 degrees
            s = Mathf.Min(slide, Mathf.Clamp01((catchAt - total) / 120f));
        }
        else
        {
            twirlTotal = Mathf.Repeat(total, 3600f);
            s = Mathf.MoveTowards(slide, 1f, dt / 0.08f);
        }
        slide = s;
        PoseTwirl(twirlTotal, slide);
        return false;
    }

    // Where the guard goes on the finger of the hand that holds it.
    public Vector3 FingerPoint
    {
        get
        {
            if (heldBy == null)
            {
                return spin != null ? spin.position : transform.position;
            }
            Vector3 pos = heldBy.position;
            Vector3 right = heldBy.right;
            float side = heldSide < 0f ? -1f : 1f;
            float guardOut = GuardOut;
            Quaternion rot = heldBy.rotation;
            Vector3 at = pos + right * side * guardOut;
            return at + rot * (GuardOnFinger * Mathf.Abs(heldBy.lossyScale.x));
        }
    }

    // How far out of the palm the guard sits on the finger.
    public float GuardOut
    {
        get { return Mathf.Abs(transform.lossyScale.x) * 0.0078f + 0.02f; }
    }

    // Turned `angle` degrees about the finger through its guard, `onFinger` of the way from the grip.
    public void PoseTwirl(float angle, float onFinger)
    {
        if (spin == null)
        {
            return;
        }
        Vector3 pivot = spin.position;
        Vector3 finger = FingerPoint;
        Vector3 target = pivot + (finger - pivot) * Mathf.Clamp01(onFinger);
        Transform t = transform;
        t.position = (target - pivot) + t.position;
        Transform axisOf = heldBy != null ? heldBy : (grip != null ? grip : transform);
        Vector3 axis = axisOf.right;
        t.RotateAround(target, axis, -(angle % 360f));
    }

    public float TwirlAngle
    {
        get { return twirlTotal % 360f; }
    }

    public float TwirlTotal
    {
        get { return twirlTotal; }
    }

    public float TwirlSlide
    {
        get { return slide; }
    }

    // RECOVERY: kept for project callers (not in build) - GillaToys calls it when a toy leaves every hand.
    internal void LetGoOfIt()
    {
        heldBy = null;
        twirlSpeed = 0f;
        slide = 0f;
        finishing = false;
        twirlTotal = 0f;
    }
}
