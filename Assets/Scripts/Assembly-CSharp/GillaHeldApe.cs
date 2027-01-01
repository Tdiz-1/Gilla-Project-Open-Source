// ORIGINAL PROJECT ATTRIBUTION
// Project made by Tdiz (https://github.com/Tdiz-1). This notice must not be removed.
// Please preserve the original developer credits and attribution.
// This project contains substantial restoration, development,
// optimization, and implementation work by the credited developer.
// Future modifications and contributions should retain existing
// attribution and acknowledge the original work.

// Rebuilt from the decompiled build (round 3).
// GillaHeldApe: another ape drawn where it's held. While someone holds it (their hand, or your own hand: Take), its
// head and hands are drawn at the holder's hand (eyes offset turned with the holder's body); on a SKEWER blade or a
// grapple hook the whole ape is turned with the blade (one point, or two: SkewerBlades.Two) and its body pinned to it.
// Let go it falls on its own (Fall: a head-sized sphere, slamming into what it hits hard enough: RPC_Slam) until
// the network catches up; down (GillaLimp) it's drawn at its ragdoll. Every change of state is eased with a seam
// that dies away (seamRate). OffTip plays the blade's slide-off sound when a body comes off a remote holder's tip.
using Fusion;
using UnityEngine;

[DefaultExecutionOrder(85)]
public class GillaHeldApe : MonoBehaviour
{
    private NetworkApe who;
    private Transform yourHand;
    private float yourHandTill;
    private Vector3 yourEyes = Vector3.up * 0.36f;
    private int state;
    private bool started;
    private bool falling;
    private bool landed;
    private bool slipping;
    private float seamRate = 25f;
    private Vector3 seam;
    private Vector3 drawn;
    private Vector3 fallAt;
    private Vector3 fallGoing;
    private Vector3 lastNet;
    private Vector3 going;
    private float fellFor;
    private float landedAfter;
    private float toldFor;
    private float tiltFollow = -1f;
    private float yawTook;
    private bool tookAgain;
    private bool yourBlade;
    private Quaternion yourBladeTook = Quaternion.identity;
    private Quaternion yourBodyTook = Quaternion.identity;
    private Quaternion turned = Quaternion.identity;
    private bool turning;
    private Quaternion rawHead;
    private Quaternion rawLeft;
    private Quaternion rawRight;
    private Vector3 rawLeftAt;
    private Vector3 rawRightAt;
    private float offAlong = 0f;
    private float offAlong2;
    private SkewerBlades offBlades;
    private bool offRight;
    private Transform yourPoint2;
    private Vector3 yourEyes2;
    private Quaternion yourTook2 = Quaternion.identity;
    private Quaternion turnSeam = Quaternion.identity;
    private bool wasTwo;
    private bool wasOnBlade;

    // States (state). RECOVERY: names only; the build uses the numbers 0-3.
    private const int Free = 0;
    private const int Held = 1;
    private const int Dropped = 2;
    private const int Down = 3;

    public bool InHand { get { return state == Held; } }
    public Quaternion Turned { get { return turned; } }
    public bool Falling { get { return falling; } }
    public Vector3 Going { get { return going; } }

    private void Awake()
    {
        who = GetComponent<NetworkApe>();
    }

    // Held in your own hand: its eyes there, from the hand.
    public void Take(Transform hand, Vector3 eyesFromHand)
    {
        yourEyes = eyesFromHand;
        yourBlade = false;
        yourPoint2 = null;
        yourHand = hand;
        tookAgain = true;
        falling = false;
        yourHandTill = Time.time + float.PositiveInfinity;
    }

    // On your blade with a second point too (both hands on it).
    public void TakeSecond(Transform point, Vector3 eyesFromPoint, Quaternion bladeTurn)
    {
        yourPoint2 = point;
        yourEyes2 = eyesFromPoint;
        yourTook2 = bladeTurn;
    }

    public void SecondOut()
    {
        yourPoint2 = null;
    }

    // The first point's gone: the second one holds it alone.
    public void FirstOut()
    {
        if (yourPoint2 == null)
        {
            return;
        }
        yourHand = yourPoint2;
        yourEyes = yourEyes2;
        yourBladeTook = yourTook2;
        yourPoint2 = null;
    }

    // On your blade: turned with it (bladeTurn: the blade's turn when it went in; bodyTurn: the body's then).
    public void Take(Transform point, Vector3 eyesFromPoint, Quaternion bladeTurn, Quaternion bodyTurn)
    {
        Take(point, eyesFromPoint);
        yourBladeTook = bladeTurn;
        yourBlade = true;
        yourBodyTook = bodyTurn;
    }

    // Drawn at that hand for a while (the holder's eyes offset).
    public void Take(Transform hand, float seconds = float.PositiveInfinity)
    {
        yourHand = hand;
        falling = false;
        yourHandTill = Time.time + seconds;
    }

    public void NotFalling()
    {
        falling = false;
    }

    // Let go: it falls on its own from there.
    public void LetGo(Vector3 eyes, Vector3 velocity)
    {
        yourHand = null;
        yourPoint2 = null;
        fallAt = eyes;
        falling = true;
        landed = false;
        fallGoing = velocity;
        landedAfter = 0f;
        toldFor = 0f;
        fellFor = 0f;
    }

    // Slipped out of your hand: back to where the network has it (eased slower when it was free).
    public void Slip()
    {
        yourHand = null;
        yourPoint2 = null;
        falling = false;
        slipping = true;
    }

    private void LateUpdate()
    {
        if (who == null || who.head == null)
        {
            return;
        }
        Vector3 pos = who.head.position;
        OffTip();
        if (!started)
        {
            lastNet = pos;
            drawn = pos;
            started = true;
        }
        float dt = Time.deltaTime;
        if (dt > 0f)
        {
            float t = Mathf.Clamp01(1f - Mathf.Exp(dt * -12f));
            going = going + ((pos - lastNet) / dt - going) * t;
            if (going.sqrMagnitude > 144f)
            {
                going = going.normalized * 12f;
            }
        }
        lastNet = pos;

        Transform hand;
        bool fromHolder;
        if (yourHand != null && Time.time < yourHandTill)
        {
            hand = yourHand;
            fromHolder = false;
        }
        else
        {
            hand = who.HolderHand;
            fromHolder = true;
        }

        GillaLimp limp = LimpOf(who);
        bool isDown = limp != null && limp.IsDown;
        bool held = hand != null;
        bool down = false;
        bool fall = false;
        float rate = 25f;
        int next;
        if (held)
        {
            next = Held;
        }
        else if (isDown)
        {
            next = Down;
            down = true;
        }
        else if (falling)
        {
            next = Dropped;
            fall = true;
        }
        else
        {
            next = Free;
            rate = 10f;
        }

        ApeAvatarDriver driver = who.AvatarDriver;
        if (driver != null)
        {
            if (tiltFollow < 0f)
            {
                tiltFollow = driver.bodyTiltFollow;
            }
            if (held)
            {
                driver.bodyTiltFollow = 0f;
                driver.turnHeld = true;
                if (state != Held || tookAgain)
                {
                    yawTook = driver.BodyYaw;
                }
            }
            else
            {
                bool busy = who.Busy;
                driver.bodyTiltFollow = busy ? 0f : tiltFollow;
                driver.turnHeld = busy;
            }
        }
        tookAgain = false;

        Vector3 eyes = fromHolder ? who.EyesFromHolder : yourEyes;
        Quaternion wasTurned = turned;
        Quaternion bladeTurn = yourBladeTook;
        Quaternion bodyTurn = yourBodyTook;
        Vector3 twoEyes = Vector3.zero;
        bool onBlade = false;
        bool two = false;
        bool reseed = false;

        bool blade;
        if (!held)
        {
            blade = false;
        }
        else if (fromHolder)
        {
            blade = who.OnHolderBlade(out bladeTurn, out bodyTurn) || who.OnHolderHook(out bladeTurn, out bodyTurn);
        }
        else
        {
            blade = yourBlade;
        }

        if (blade)
        {
            Transform point2;
            Vector3 eyes2;
            Quaternion took2;
            bool hasTwo;
            if (fromHolder)
            {
                hasTwo = who.OnHolderBlade2(out point2, out eyes2, out took2);
            }
            else
            {
                point2 = yourPoint2;
                eyes2 = yourEyes2;
                took2 = yourTook2;
                hasTwo = point2 != null;
            }
            if (hasTwo)
            {
                SkewerBlades.Two(hand, bladeTurn, eyes, point2, took2, eyes2, out turned, out twoEyes);
                two = true;
            }
            else
            {
                turned = hand.rotation * Quaternion.Inverse(bladeTurn);
            }

            // Changing between one point and two while on the blade: a seam so the turn doesn't jump.
            if (wasTwo != two && wasOnBlade)
            {
                // RECOVERY: unsure — the order of this product (inlined vector maths in the build).
                turnSeam = wasTurned * Quaternion.Inverse(turned);
            }
            turnSeam = Quaternion.Slerp(turnSeam, Quaternion.identity, 1f - Mathf.Exp(dt * -25f));
            turned = turnSeam * turned;
            reseed = wasOnBlade && wasTwo != two;
            onBlade = true;
        }
        else
        {
            turnSeam = Quaternion.identity;
            if (turning)
            {
                if (down)
                {
                    turned = Quaternion.identity;
                }
                else
                {
                    turned = Quaternion.Slerp(turned, Quaternion.identity, 1f - Mathf.Exp(dt * -10f));
                }
                if (Quaternion.Angle(turned, Quaternion.identity) < 0.5f)
                {
                    turned = Quaternion.identity;
                }
            }
        }
        wasOnBlade = onBlade;
        wasTwo = two;

        if (driver != null)
        {
            driver.pinned = onBlade;
            if (onBlade)
            {
                driver.pinnedBody = turned * bodyTurn;
            }
        }

        Vector3 target;
        if (onBlade)
        {
            target = two ? twoEyes : hand.position + turned * eyes;
        }
        else if (held)
        {
            if (driver != null)
            {
                float d = Mathf.DeltaAngle(yawTook, driver.BodyYaw);
                eyes = Quaternion.Euler(0f, d, 0f) * eyes;
            }
            target = hand.position + eyes;
        }
        else if (down)
        {
            target = limp.Eyes;
        }
        else
        {
            target = pos;
            if (fall)
            {
                target = Fall(dt);
            }
        }

        if (next != state || reseed)
        {
            seam = drawn - target;
            if (seam.sqrMagnitude > 16f)
            {
                seam = Vector3.zero;
            }
            seamRate = slipping ? rate : 25f;
            slipping = false;
            state = next;
        }
        seam = seam * Mathf.Exp(-seamRate * dt);
        drawn = target + seam;

        bool nowTurning = onBlade || (!down && Quaternion.Dot(turned, Quaternion.identity) <= 0.999999f);
        if (!nowTurning && !turning)
        {
            if (down)
            {
                DrawnDown(limp);
                return;
            }
            // Not turned: moved by how far it's drawn from where the network has it.
            Vector3 delta = drawn - pos;
            // RECOVERY: unsure — the build's least step is a float constant that wasn't resolved; 1e-8 as before.
            if (delta.sqrMagnitude < 1e-08f)
            {
                return;
            }
            who.head.position = who.head.position + delta;
            if (who.leftHand != null)
            {
                who.leftHand.position = who.leftHand.position + delta;
            }
            if (who.rightHand != null)
            {
                who.rightHand.position = who.rightHand.position + delta;
            }
            return;
        }

        // The pose the network has (head turn; hands as offsets from the head), to be turned below. Taken when it
        // starts turning, and after that only while the ape's network object is live.
        if ((nowTurning && !turning) || NetLive())
        {
            rawHead = who.head.rotation;
            if (who.leftHand != null)
            {
                rawLeft = who.leftHand.rotation;
                rawLeftAt = who.leftHand.position - pos;
            }
            if (who.rightHand != null)
            {
                rawRight = who.rightHand.rotation;
                rawRightAt = who.rightHand.position - pos;
            }
        }
        turning = nowTurning;

        if (down)
        {
            DrawnDown(limp);
            return;
        }
        who.head.SetPositionAndRotation(drawn, turned * rawHead);
        if (who.leftHand != null)
        {
            who.leftHand.SetPositionAndRotation(drawn + turned * rawLeftAt, turned * rawLeft);
        }
        if (who.rightHand != null)
        {
            who.rightHand.SetPositionAndRotation(drawn + turned * rawRightAt, turned * rawRight);
        }
    }

    // Down: the head where it's drawn, the hands at the ragdoll's.
    private void DrawnDown(GillaLimp limp)
    {
        who.head.position = drawn;
        if (who.leftHand != null)
        {
            who.leftHand.position = limp.Hand(false);
        }
        if (who.rightHand != null)
        {
            who.rightHand.position = limp.Hand(true);
        }
    }

    // The ape's network object is live in a running session.
    private bool NetLive()
    {
        NetworkObject obj = who.Object;
        return obj != null && obj.Runner && obj.Runner.Exists(obj);
    }

    // A remote holder's body coming off the tip of their blade: the slide-off sound (once, past 0.95 along).
    private void OffTip()
    {
        if (who.IsLocal || !NetLive() || NetworkApe.Local == null)
        {
            offAlong = -1f;
            return;
        }
        PlayerRef holder = who.BladeHolder;
        float along = -1f;
        float along2 = -1f;
        bool none;
        if (holder == PlayerRef.None || holder == NetworkApe.Local.ownerRef)
        {
            none = true;
        }
        else
        {
            along = who.HolderAlong;
            along2 = who.HolderAlong2;
            none = false;
        }
        bool right = who.BladeHolderRight;
        if (offAlong >= 0.95f && (along < 0f || offRight != right))
        {
            OffSound(offBlades, offRight);
        }
        else if (offAlong2 >= 0.95f && along2 < 0f && along >= 0f && offRight == right)
        {
            OffSound(offBlades, !right);
        }
        offAlong = along;
        offAlong2 = along2;
        offRight = right;
        offBlades = none ? null : SkewerBlades.Of(NetworkApe.Find(holder));
    }

    private static void OffSound(SkewerBlades b, bool right)
    {
        if (b != null && b.Has(right))
        {
            b.OffSound(b.Tip(right), b.Way(right));
        }
    }

    // Fallen into something hard enough (your own view's KillCam slam speed): a slam, told to everyone.
    private bool Slammed(Vector3 at, Vector3 normal)
    {
        KillCam cam = KillCam.Local;
        if (cam == null || !NetLive())
        {
            return false;
        }
        if (Vector3.Dot(-normal, fallGoing) < cam.slamSpeed)
        {
            return false;
        }
        who.RPC_Slam(at, normal, Vector3.up * 0.8f - fallGoing * 0.2f);
        falling = false;
        return true;
    }

    private Vector3 Fall(float dt)
    {
        fellFor += dt;
        if (!landed)
        {
            landedAfter = fellFor;
            fallGoing += Physics.gravity * dt;
            Vector3 step = fallGoing * dt;
            float dist = step.magnitude;
            if (dist > 1e-05f && Physics.SphereCast(fallAt, 0.14f, step / dist, out RaycastHit hit, dist, -5893, QueryTriggerInteraction.Ignore))
            {
                fallAt += step / dist * hit.distance;
                if (Slammed(hit.point, hit.normal))
                {
                    return fallAt;
                }
                fallGoing = Vector3.ProjectOnPlane(fallGoing, hit.normal);
            }
            else
            {
                fallAt += step;
            }
            if (fallGoing.y <= 0f && Physics.Raycast(fallAt, Vector3.down, out RaycastHit ground, 0.5f, -5893, QueryTriggerInteraction.Ignore))
            {
                if (Slammed(ground.point, ground.normal))
                {
                    return fallAt;
                }
                landed = true;
                fallAt.y = ground.point.y + 0.5f;
            }
        }
        if (!who.Busy)
        {
            toldFor += dt;
        }
        if ((landed && landedAfter + 0.25f <= toldFor) || fellFor > 4f)
        {
            falling = false;
        }
        return fallAt;
    }

    // RECOVERY: the build reads NetworkApe's private `limp` field; the component on the same object stands in.
    private static GillaLimp LimpOf(NetworkApe ape)
    {
        return ape.GetComponent<GillaLimp>();
    }
}
