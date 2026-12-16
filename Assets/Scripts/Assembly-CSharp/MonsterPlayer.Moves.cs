// ORIGINAL PROJECT ATTRIBUTION
// Please preserve the original developer credits and attribution.
// This project contains substantial restoration, development,
// optimization, and implementation work by the credited developer.
// Future modifications and contributions should retain existing
// attribution and acknowledge the original work.

// Restored for the rebuilt project from the shipped build's metadata (no method bodies survived).
// A monster on its legs crouches and jumps (the newer build's):
//  - a click of the right stick crouches you (Crouch): your eyes go down as far as its legs fold
//    (MonsterAvatar.CrouchMost of its eye height) and the walking capsule shortens with them, so you
//    fit under what you couldn't stand under (CrouchCapsule). Another click stands you back up, once
//    there's room over you (Headroom). Held in a moment and let go, it was a hold: you stand.
//  - a click of the left stick jumps: off the floor, just after you walked off an edge, or just before
//    you land (the click's kept a moment), as high as a share of its eyes (JumpOfEyes). Crouched, you
//    stand as you go up.
// Crouching lowers the rig itself (your view with it) and raises the capsule in it as far, so the
// capsule's foot stays on the floor: FeetNow is where your feet are (MonsterAvatar stands them there).
using UnityEngine;
using UnityEngine.XR;

public partial class MonsterPlayer
{
    // The crouch: toggled on, the click that did it still held in, when it was clicked, how far down
    // you are (0 standing, 1 all the way), and how far that's lowered the rig (m, world).
    private bool crouchOn;
    private bool crouchHeldIn;
    private float crouchClickAt = -10f;
    private float crouchK;
    private float crouchDrop;
    // The capsule's height standing (its own units), as Size made it.
    private float standCapsule;
    // The jump: one's there to take (you've been on the floor since the last), when it was asked for,
    // when the next may go, and when you were last on the floor.
    private bool jumpArmed;
    private float jumpAskedAt = -10f;
    private float jumpReadyAt;
    private float groundedAt = -10f;

    // How fast you go down or come up (all the way, per second; eased at the ends).
    private const float CrouchRate = 3.5f;
    // A click held in longer than this is a hold: let go, you stand.
    private const float CrouchHold = 0.45f;
    // How far down you go when your body can't say (of your eye height).
    private const float CrouchShare = 0.42f;
    // How high a jump goes (of your eye height), and the least (m, at size 1).
    private const float JumpShare = 0.32f;
    private const float JumpLeast = 0.3f;
    // A click this long before you land still jumps; and this long after you walked off an edge (s).
    private const float JumpKept = 0.2f;
    private const float JumpLate = 0.15f;
    private const float JumpEvery = 0.3f;
    private const float Fall = 9.8f;

    // Crouched by the stick (the click turned it on).
    public bool CrouchClicked
    {
        get { return crouchOn; }
    }

    // How far down you are crouched (0 standing, 1 all the way).
    public float CrouchedNow
    {
        get { return crouchK; }
    }

    // How far the crouch has lowered you (m).
    public float CrouchDropNow
    {
        get { return crouchDrop; }
    }

    // Where your feet are (world height): the rig's origin, or over it by the crouch.
    public float FeetNow
    {
        get { return transform.position.y + crouchDrop; }
    }

    // How high a jump takes you (m).
    public float JumpOfEyes
    {
        get { return Mathf.Max(standEyes * JumpShare, JumpLeast) * ApeSize; }
    }

    // How far down a full crouch goes (m): as far as your body's legs fold.
    private float CrouchDepth
    {
        get
        {
            float most = worn != null && worn.CrouchMost > 0.01f ? worn.CrouchMost : CrouchShare;
            return standEyes * ApeSize * most;
        }
    }

    // Standing, not jumping: as you were when you became a monster on legs.
    private void ForgetMoves()
    {
        crouchOn = false;
        crouchHeldIn = false;
        crouchClickAt = -10f;
        crouchK = 0f;
        crouchDrop = 0f;
        standCapsule = 0f;
        jumpArmed = false;
        jumpAskedAt = -10f;
        jumpReadyAt = 0f;
        groundedAt = -10f;
        ForgetClimb();
    }

    // The right stick's click: a tap turns the crouch on or off; held in a while and let go, you stand.
    private bool CrouchWanted()
    {
        float now = Time.time;
        if (GillaSticks.Clicked(XRNode.RightHand))
        {
            crouchOn = !crouchOn;
            crouchHeldIn = crouchOn;
            crouchClickAt = now;
        }
        else if (crouchHeldIn && !GillaSticks.Click(XRNode.RightHand))
        {
            crouchHeldIn = false;
            if (now - crouchClickAt > CrouchHold)
            {
                crouchOn = false;
            }
        }
        return crouchOn;
    }

    // Going down, or up to standing (held: down); you don't stand up into a ceiling.
    private void Crouch(bool held, float dt)
    {
        float want = held ? 1f : 0f;
        if (want < crouchK && !Headroom())
        {
            want = crouchK;
        }
        crouchK = Mathf.MoveTowards(crouchK, want, dt * CrouchRate);
        float drop = Mathf.SmoothStep(0f, 1f, crouchK) * CrouchDepth;
        float by = drop - crouchDrop;
        if (Mathf.Abs(by) < 1e-5f)
        {
            return;
        }
        crouchDrop = drop;
        // the rig down (your view with it) and the capsule up in it as far: its foot stays on the floor
        transform.position += Vector3.down * by;
        if (body != null)
        {
            body.position = transform.position;
        }
        CrouchCapsule();
        Physics.SyncTransforms();
    }

    // The walking capsule under your head, its foot over the rig's origin by the crouch, as tall as
    // standing less the crouch.
    private void CrouchCapsule()
    {
        if (walker == null)
        {
            return;
        }
        if (standCapsule <= 0f)
        {
            standCapsule = walker.height;
        }
        float s = Mathf.Max(transform.localScale.y, 0.0001f);
        float drop = crouchDrop / s;
        float skin = walker.skinWidth;
        float h = Mathf.Max(standCapsule - drop, walker.radius * 2f + skin);
        // (set only when it's changed: each change rebuilds the controller's shape)
        if (Mathf.Abs(walker.height - h) > 1e-5f)
        {
            walker.height = h;
        }
        Vector3 c = head.localPosition;
        c.y = drop + h * 0.5f + skin;
        if ((walker.center - c).sqrMagnitude > 1e-10f)
        {
            walker.center = c;
        }
    }

    // Room over you to stand all the way up: nothing over the capsule's top as far as the crouch.
    private bool Headroom()
    {
        if (walker == null || crouchDrop <= 0.001f)
        {
            return true;
        }
        float s = transform.localScale.y;
        float r = walker.radius * s * 0.9f;
        Vector3 top = transform.TransformPoint(walker.center + Vector3.up * Mathf.Max(walker.height * 0.5f - walker.radius, 0f));
        RaycastHit hit;
        return !Physics.SphereCast(top, r, Vector3.up, out hit, crouchDrop + walker.skinWidth * s, Floor, QueryTriggerInteraction.Ignore);
    }

    // The jump: how fast you go up this frame (vy as it was, or a jump's), from the left stick's click
    // and the floor under you.
    private float Jump(float vy, bool grounded)
    {
        float now = Time.time;
        if (grounded)
        {
            groundedAt = now;
            if (now >= jumpReadyAt)
            {
                jumpArmed = true;
            }
        }
        if (GillaSticks.Clicked(XRNode.LeftHand))
        {
            jumpAskedAt = now;
        }
        if (!jumpArmed || now < jumpReadyAt || now - jumpAskedAt > JumpKept || now - groundedAt > JumpLate)
        {
            return vy;
        }
        if (snaredTill > now)
        {
            return vy;
        }
        jumpArmed = false;
        jumpAskedAt = -10f;
        jumpReadyAt = now + JumpEvery;
        // crouched, you come up as you go
        crouchOn = false;
        crouchHeldIn = false;
        return Mathf.Sqrt(2f * Fall * JumpOfEyes);
    }
}
