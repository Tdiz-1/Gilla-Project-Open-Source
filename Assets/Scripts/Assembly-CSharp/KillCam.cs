// ORIGINAL PROJECT ATTRIBUTION
// Project made by Tdiz (https://github.com/Tdiz-1). This notice must not be removed.
// Please preserve the original developer credits and attribution.
// This project contains substantial restoration, development,
// optimization, and implementation work by the credited developer.
// Future modifications and contributions should retain existing
// attribution and acknowledge the original work.

// Rebuilt from the decompiled IL2CPP build (ISIL), method by method: not the original source.
using System;
using System.Collections.Generic;
using GorillaLocomotion;
using UnityEngine;

[DefaultExecutionOrder(90)]
public partial class KillCam : MonoBehaviour
{
    public static KillCam Local;
    public Transform head;
    public Player locomotion;
    public Rigidbody body;
    public DismemberGroup dismember;
    [Tooltip("How quickly the rig follows the monster's hands (higher = tighter).")]
    public float follow = 18f;
    [Tooltip("After the bite: seconds before the fade to black starts.")]
    public float holdAfterBite = 0.9f;
    public float fadeSeconds = 0.45f;
    [Tooltip("Black for this long before you respawn.")]
    public float blackSeconds = 0.6f;
    [Tooltip("If the bite never comes (an interrupted clip), give up after this long.")]
    public float maxSeconds = 5f;
    [Tooltip("Turns you to face the monster for this long as it grabs you, then leaves your body's heading alone.")]
    public float faceTurnSeconds = 0.4f;
    [Tooltip("A monster player holds you by the middle of your body: your eyes this far over the grip (m).")]
    public float heldEyesOver = 0.36f;
    private Vector3 heldEyes;
    // On a blade (SKEWER): how the blade was turned when it took you, and how your body was.
    private bool onBlade;
    private Quaternion bladeTook = Quaternion.identity;
    private Quaternion bodyTook = Quaternion.identity;
    // A second blade (or a hand) holding you too.
    private Transform heldBy2;
    private Vector3 heldEyes2;
    private Quaternion bladeTook2 = Quaternion.identity;
    [Tooltip("Thrown at least this fast (m/s), you fly: no hands till you land, or you'd catch yourself on what you're thrown at.")]
    public float thrownSpeed = 4f;
    [Tooltip("Going into anything this fast (m/s, the part of your speed that's straight at it), thrown, you die.")]
    public float slamSpeed = 7f;
    [Tooltip("Thrown, you've landed by this long after at the latest (s).")]
    public float thrownSeconds = 3f;
    [Tooltip("Thrown and coming down, your hands are back this far (m) over the floor, to land on.")]
    public float handsBackOver = 0.2f;
    [Tooltip("A blast's throw: your hands catch on nothing for this long (s), so what they were on can't stop you dead; then they're yours again in the air.")]
    public float launchGrace = 0.15f;
    [Tooltip("Picked up by a monster player, how long it takes to bring you right into their hand (s).")]
    public float heldEase = 0.2f;
    [Tooltip("How many punches from a monster player kill you.")]
    public int punchesToKill = 3;
    [Tooltip("Knocked flat by a monster player's punch, you're up again this long after the last one (s), if they haven't finished you or picked you up.")]
    public float downSeconds = 3.5f;
    [Tooltip("Pushed over by a PUNCH menu's punch, you're up again this long after it (s). Getting up takes downRise on top.")]
    public float shoveDownSeconds = 1.5f;
    [Tooltip("Knocked flat, how far your view goes over the way you fall (degrees): looking down at the floor if you went on your face, at the ceiling if you went on your back.")]
    public float downTip = 75f;
    [Tooltip("How long you take to go over (s).")]
    public float downFall = 0.55f;
    [Tooltip("How long you take to get up again (s).")]
    public float downRise = 0.45f;
    public const float ThrowLimit = 16f;
    public const float NotHeldAfterBack = 3f;
    // Runtime only: where you come back to (GillaMapVote sets its lobby while you're in a hunt).
    [NonSerialized]
    public Transform respawnAt;
    private Transform onceAt;
    // This death leaves no body behind (a pit that sends you back somewhere: DieInPit(backTo)).
    private bool noBody;
    private Transform heldFace;
    private bool heldBegun;
    private bool heldFaced;
    private bool dying;
    private Vector3 spawnPos;
    private Quaternion spawnRot;
    private float t;
    private float biteAt = -1f;
    private float fadeBack;
    private float backAt = -100f;
    private float blinkTill;
    private float twistLeft;
    private float twistRate;
    private Renderer fade;
    private Material fadeMat;
    private RigidbodyInterpolation interp;
    private bool restoreInterp;
    private float flying;
    private Vector3 flew;
    private float downLeft;
    private float tipped;
    private float eyesWere;
    private Vector3 downGoing;
    private Vector3 tipAxis;
    private Vector3 lieAt;
    private bool doorCut;
    private Vector3 doorCutNormal;
    private float doorCutOff;
    private byte doorCutBy;
    private float armlessFor;
    private int hitsWere;
    private const float EyesLying = 0.2f;
    private const float DownFriction = 6f;
    private const int Solid = -5893;
    private const float GoreWait = 2.5f;
    private const float ArmlessHeals = 10f;
    private readonly List<Renderer> hiddenBody = new List<Renderer>();

    public static event Action Died;
    public static event Action Dying;

    // On a blade: how far the blade(s) have turned you since they took you (smoothed).
    public Quaternion Turned { get; private set; } = Quaternion.identity;
    public int Hits { get; private set; }
    public Vector3 DeathVelocity { get; private set; }
    public bool BlownApart { get; private set; }
    public bool Busy { get; private set; }
    public bool Knocked { get; private set; }
    public MonsterBrain Killer { get; private set; }
    public bool FellInPit { get; private set; }
    public Transform HeldBy { get; private set; }
    // Dying now: from the moment you're killed till you're back.
    public bool IsDying { get { return dying; } }

    private void Awake()
    {
        Local = this;
        spawnPos = transform.position;
        spawnRot = transform.rotation;
        BuildFade();
    }

    private void OnDestroy()
    {
        if (Local == this)
        {
            Local = null;
        }
        if (fadeMat != null)
        {
            Destroy(fadeMat);
        }
    }

    public bool Begin(MonsterBrain killer, Transform backTo = null)
    {
        if (Busy || head == null)
        {
            return false;
        }
        Freeze();
        Killer = killer;
        onceAt = backTo;
        Buzz(0.8f, 0.25f);
        return true;
    }

    // Why BeginHeld would turn you down right now (for logs).
    public string WhyNotHeld()
    {
        if (dying) return "dying";
        if (Busy && !Knocked) return "busy";
        if (head == null) return "no head";
        if (Time.time - backAt < NotHeldAfterBack)
        {
            return string.Format("back from a death {0:0.0} s ago, under {1:0} s", Time.time - backAt, NotHeldAfterBack);
        }
        return "no reason kept";
    }

    public bool BeginHeld(Transform hand, Transform face, Nullable<Vector3> eyesFromHand = null)
    {
        if ((Busy && !Knocked) || dying || head == null || hand == null || Time.time - backAt < NotHeldAfterBack)
        {
            return false;
        }
        if (Knocked)
        {
            Knocked = false;
            t = 0f;
        }
        else
        {
            Freeze();
        }
        HeldBy = hand;
        heldFace = face;
        heldBegun = true;
        heldFaced = face != null;
        heldEyes = eyesFromHand.HasValue ? eyesFromHand.Value : Vector3.up * heldEyesOver;
        Buzz(0.8f, 0.25f);
        return true;
    }

    // Taken by a blade (SKEWER): held at point, your eyes there eyesFromPoint (the blade's own frame); the blade's
    // turn and your body's turn as it took you.
    public bool BeginHeld(Transform point, Transform face, Vector3 eyesFromPoint, Quaternion bladeTurn, Quaternion bodyTurn)
    {
        bool held = BeginHeld(point, face, new Nullable<Vector3>(eyesFromPoint));
        if (held)
        {
            bladeTook = bladeTurn;
            onBlade = true;
            bodyTook = bodyTurn;
            Turned = Quaternion.identity;
        }
        return held;
    }

    private void OffBlade()
    {
        if (onBlade)
        {
            Pin(false);
        }
        heldBy2 = null;
        onBlade = false;
        Turned = Quaternion.identity;
    }

    // On a blade, a second blade takes you too.
    public void AddBlade(Transform point, Vector3 eyesFromPoint, Quaternion bladeTurn)
    {
        if (!onBlade || HeldBy == null || point == null)
        {
            return;
        }
        heldBy2 = point;
        heldEyes2 = eyesFromPoint;
        bladeTook2 = bladeTurn;
        Buzz(0.8f, 0.2f);
    }

    public void DropSecondBlade()
    {
        heldBy2 = null;
    }

    // The first blade let go: the second one holds you alone now.
    public void TakeSecondBlade()
    {
        if (heldBy2 == null)
        {
            return;
        }
        HeldBy = heldBy2;
        heldEyes = heldEyes2;
        bladeTook = bladeTook2;
        heldBy2 = null;
    }

    // Your body copies' avatar drivers hold the body as the blade turned it (on), or let go of it.
    private void Pin(bool on)
    {
        if (dismember == null) return;
        Dismemberment[] copies = dismember.copies;
        if (copies == null) return;
        for (int i = 0; i < copies.Length; i++)
        {
            Dismemberment copy = copies[i];
            if (copy == null) continue;
            ApeAvatarDriver driver = copy.GetComponentInParent<ApeAvatarDriver>();
            if (driver == null) driver = copy.GetComponentInChildren<ApeAvatarDriver>();
            if (driver == null) continue;
            driver.pinned = on;
            if (on)
            {
                driver.pinnedBody = Turned * bodyTook;
            }
        }
    }

    public void EndHeld(Vector3 velocity)
    {
        Vector3 eyes = (head != null ? head : transform).position;
        EndHeld(eyes, velocity);
    }

    // Whoever holds you moved you to another hand (or point).
    public void HeldOn(Transform by)
    {
        if (HeldBy == null || by == null)
        {
            return;
        }
        HeldBy = by;
    }

    public void EndHeld(Vector3 eyesAt, Vector3 velocity)
    {
        if (!Busy)
        {
            return;
        }
        if (HeldBy == null && heldFace == null)
        {
            return;
        }
        if (dying)
        {
            return;
        }
        Tip(0f);
        Transform from = heldFace != null ? heldFace : head;
        Vector3 eyes = Unblocked(from.position, eyesAt);
        Release(eyes + transform.position - head.position, transform.rotation, velocity);
        if (velocity.magnitude < thrownSpeed)
        {
            return;
        }
        flew = velocity;
        flying = thrownSeconds;
        if (locomotion != null)
        {
            locomotion.enabled = false;
        }
    }

    // Thrown: flying with no hands till you land; going into something fast enough kills you.
    private void FixedUpdate()
    {
        RaycastHit hit;
        if (flying <= 0f)
        {
            return;
        }
        float dt = Time.fixedDeltaTime;
        flying -= dt;
        Vector3 v = body != null ? body.linearVelocity : Vector3.zero;
        float speed2 = v.sqrMagnitude;
        float speed = Mathf.Sqrt(speed2);
        float impact = (flew + Physics.gravity * dt - v).magnitude;
        Vector3 going = speed2 > flew.sqrMagnitude * 0.25f ? v : flew;
        if (speed > 0.1f && head != null)
        {
            if (Physics.SphereCast(head.position, 0.14f, v / speed, out hit, dt * speed + dt * speed + 0.05f, Solid, QueryTriggerInteraction.Ignore))
            {
                float into = -Vector3.Dot(hit.normal, v);
                if (impact <= into)
                {
                    impact = into;
                }
            }
        }
        if (slamSpeed <= impact)
        {
            flying = 0f;
            DeathVelocity = Vector3.up * 0.8f - going * 0.2f;
            Die(false);
            return;
        }
        flew = v;
        if ((v.y < 0f && HandNearFloor(handsBackOver - (dt * v.y + dt * v.y))) || flying <= 0f || (speed <= 1.5f && flying <= thrownSeconds - 0.25f))
        {
            flying = 0f;
            if (locomotion != null && !MonsterPlayer.IsMonster)
            {
                locomotion.InitializeValues();
                locomotion.enabled = true;
            }
        }
    }

    private bool HandNearFloor(float reach)
    {
        if (locomotion == null)
        {
            return false;
        }
        bool[] hands = new bool[] { false, true };
        foreach (bool left in hands)
        {
            Vector3 p = locomotion.HandNow(left);
            if (Physics.Raycast(p + Vector3.up * 0.02f, Vector3.down, reach + 0.02f, Solid, QueryTriggerInteraction.Ignore))
            {
                return true;
            }
        }
        return false;
    }

    public void Slammed(Vector3 going)
    {
        if (dying)
        {
            return;
        }
        DeathVelocity = going;
        Die(false);
    }

    public bool KnockDown(Vector3 going, float downFor = -1f)
    {
        DeathVelocity = going;
        if (head == null || dying || (Busy && !Knocked))
        {
            return false;
        }
        if (MonsterPlayer.IsMonster || GillaMapVote.OutOfHunt || Time.time - backAt < NotHeldAfterBack)
        {
            return false;
        }
        if (Knocked)
        {
            downGoing += going * 0.5f;
        }
        else
        {
            eyesWere = EyesOverFloor(head.position);
            Vector3 flat = Vector3.ProjectOnPlane(going, Vector3.up);
            if (flat.sqrMagnitude < 0.01f)
            {
                flat = Vector3.ProjectOnPlane(head.forward, Vector3.up);
            }
            tipped = 0f;
            downGoing = going;
            // RECOVERY: unsure — the cross product is inlined; this order tips you over the way you're going.
            tipAxis = Vector3.Cross(Vector3.up, flat.normalized);
            lieAt = head.position;
            Freeze();
            Knocked = true;
        }
        downLeft = downFor >= 0f ? downFor : downSeconds;
        return true;
    }

    private float EyesOverFloor(Vector3 eyes)
    {
        RaycastHit hit;
        if (Physics.Raycast(eyes, Vector3.down, out hit, 2.5f, Solid, QueryTriggerInteraction.Ignore))
        {
            return Mathf.Clamp(hit.distance, 0.2f, 1.6f);
        }
        return 0.6f;
    }

    // Knocked flat: you slide (and fall) where the punch sent you, your view goes over, and once the time's up
    // you come up again.
    private void Lying(float dt)
    {
        RaycastHit hit;
        RaycastHit floor;
        SetFade(0f);
        downLeft -= dt;
        float left = downLeft;
        Vector3 flat = Vector3.MoveTowards(new Vector3(downGoing.x, 0f, downGoing.z), Vector3.zero, dt * DownFriction);
        downGoing = new Vector3(flat.x, downGoing.y, flat.z) + Physics.gravity * dt;
        // where your head would be (it still moves with you in your room), swept from where you lie
        Vector3 to = head.position + downGoing * dt;
        Vector3 at = to;
        Vector3 move = to - lieAt;
        float len = move.magnitude;
        if (len > 1e-05f)
        {
            Vector3 dir = move / len;
            if (Physics.SphereCast(lieAt, 0.14f, dir, out hit, len, Solid, QueryTriggerInteraction.Ignore))
            {
                at = lieAt + dir * Mathf.Max(hit.distance - 0.01f, 0f);
                downGoing = Vector3.ProjectOnPlane(downGoing, hit.normal);
            }
            else if (Physics.Raycast(lieAt, dir, out hit, len + 0.14f, Solid, QueryTriggerInteraction.Ignore))
            {
                // started inside something the sphere misses
                at = lieAt + dir * Mathf.Max(hit.distance - 0.14f - 0.01f, 0f);
                downGoing = Vector3.ProjectOnPlane(downGoing, hit.normal);
            }
        }
        float eyesOver = eyesWere;
        if (left > 0f)
        {
            eyesOver = eyesOver + (EyesLying - eyesOver) * Mathf.Clamp01(tipped / Mathf.Max(downTip, 1f));
        }
        if (Physics.Raycast(at + Vector3.up * 0.1f, Vector3.down, out floor, eyesOver + 0.1f, Solid, QueryTriggerInteraction.Ignore))
        {
            float y = eyesOver + floor.point.y;
            if (left > 0f)
            {
                at.y = Mathf.Max(at.y, y);
            }
            else
            {
                at.y = Mathf.MoveTowards(at.y, y, Mathf.Max(eyesWere - EyesLying, 0.1f) / downRise * dt);
            }
            downGoing.y = 0f;
        }
        float target;
        float rate;
        if (left > 0f)
        {
            target = downTip;
            rate = downTip * 3f * Mathf.Max(tipped / downTip, 0.15f) / Mathf.Max(downFall, 0.01f);
        }
        else
        {
            target = 0f;
            rate = downTip / Mathf.Max(downRise, 0.01f);
        }
        lieAt = at;
        Tip(Mathf.MoveTowards(tipped, target, rate * dt), at);
        if (left > 0f || tipped > 0f)
        {
            return;
        }
        Knocked = false;
        Release(transform.position, transform.rotation, Vector3.zero);
    }

    // Lying down and carried along (a moving floor): moved from was to now, turned by turn degrees round the up axis.
    public void Carried(Vector3 was, Vector3 now, float turn)
    {
        Quaternion q = Quaternion.Euler(0f, turn, 0f);
        Transform tr = transform;
        tr.SetPositionAndRotation(now + q * (tr.position - was), q * tr.rotation);
        lieAt = now + q * (lieAt - was);
        downGoing = q * downGoing;
        tipAxis = q * tipAxis;
    }

    // Knocked flat: up again now.
    public void GetUp()
    {
        if (!Knocked || dying)
        {
            return;
        }
        Tip(0f);
        Release(transform.position, transform.rotation, Vector3.zero);
    }

    private void Tip(float to)
    {
        Transform from = head != null ? head : transform;
        Tip(to, from.position);
    }

    private void Tip(float to, Vector3 eyes)
    {
        if (tipped != to)
        {
            transform.RotateAround(head.position, tipAxis, to - tipped);
            tipped = to;
        }
        if (tipped <= 0f)
        {
            if ((transform.up - Vector3.up).sqrMagnitude > 1e-06f)
            {
                Transform tr = transform;
                Vector3 pivot = head.position;
                Vector3 axis = Vector3.Cross(transform.up, Vector3.up).normalized;
                float angle = Vector3.Angle(transform.up, Vector3.up);
                tr.RotateAround(pivot, axis, angle);
            }
        }
        transform.position = transform.position + (eyes - head.position);
    }

    public void Punched()
    {
        if (dying)
        {
            return;
        }
        Hits = Hits + 1;
        Buzz(1f, 0.25f);
        if (punchesToKill <= Hits)
        {
            Die(false);
        }
    }

    // Finished off while you're down (a monster player's last punch): that's the last hit, and you die.
    public void Finished()
    {
        if (dying)
        {
            return;
        }
        Hits = Mathf.Max(Hits, punchesToKill);
        Die(false);
    }

    public void Blasted(Vector3 velocity, int hits, bool blownApart)
    {
        if (dying)
        {
            return;
        }
        Buzz(1f, 0.45f);
        Hits = Hits + hits;
        if (blownApart || punchesToKill <= Hits)
        {
            DeathVelocity = velocity;
            BlownApart = blownApart;
            Die(false);
            return;
        }
        if (Busy || body == null || body.isKinematic)
        {
            return;
        }
        flying = 0f;
        if (locomotion != null && locomotion.enabled)
        {
            locomotion.Launch(velocity, launchGrace);
            return;
        }
        body.linearVelocity = velocity;
    }

    // A door slab (GillaDoor) went through you: you die cut in two along its plane (normal, off: the plane's points
    // p have dot(normal, p) == off), by that door. Your body is cut there (TakeDoorCut, as it's made).
    public void CutByDoor(Vector3 normal, float off, byte door)
    {
        if (dying) return;
        doorCutNormal = normal;
        doorCut = true;
        doorCutOff = off;
        doorCutBy = door;
        Buzz(1f, 0.5f);
        BlownApart = false;
        DeathVelocity = Vector3.zero;
        Die(false);
    }

    // The door cut of your last death, once: false when it wasn't a door.
    public bool TakeDoorCut(out Vector3 normal, out float off, out byte door)
    {
        normal = doorCutNormal;
        off = doorCutOff;
        door = doorCutBy;
        bool was = doorCut;
        doorCut = false;
        return was;
    }

    public void Shoved(Vector3 velocity)
    {
        if (Busy || body == null || body.isKinematic)
        {
            return;
        }
        body.linearVelocity = velocity + body.linearVelocity;
    }

    public void Die(bool tearHead = true)
    {
        if (!Busy)
        {
            Freeze();
        }
        if (dying)
        {
            return;
        }
        Knocked = false;
        dying = true;
        biteAt = t;
        if (tearHead && dismember != null)
        {
            dismember.Tear(ApePart.Head);
        }
        Buzz(1f, 0.5f);
        Dying?.Invoke();
        if (NetworkApe.Local != null && !noBody)
        {
            NetworkApe.Local.LeaveBody();
        }
    }

    public void DieInPit()
    {
        FellInPit = true;
        Die(false);
    }

    // Fell in a pit and you come back at backTo (once).
    public void DieInPit(Transform backTo)
    {
        if (dying)
        {
            return;
        }
        // the build stores both bytes at once (257): FellInPit and noBody, so this death leaves no body behind
        FellInPit = true;
        noBody = true;
        Die(false);
        onceAt = backTo;
    }

    private void Freeze()
    {
        OffBlade();
        flying = 0f;
        Busy = true;
        Killer = null;
        heldFace = null;
        HeldBy = null;
        heldBegun = false;
        onceAt = null;
        blinkTill = 0f;
        twistLeft = 0f;
        dying = false;
        fadeBack = 0f;
        t = 0f;
        biteAt = -1f;
        if (locomotion != null)
        {
            locomotion.enabled = false;
        }
        if (body == null)
        {
            return;
        }
        interp = body.interpolation;
        body.interpolation = RigidbodyInterpolation.None;
        body.linearVelocity = Vector3.zero;
        body.isKinematic = true;
    }

    public void Blink(float seconds)
    {
        blinkTill = Time.time + seconds;
    }

    public void Twist(float degrees, float seconds)
    {
        twistLeft = degrees;
        twistRate = degrees / Mathf.Max(seconds, 0.01f);
    }

    public void TearArm(ApePart part)
    {
        if (!Busy || dying || biteAt >= 0f || dismember == null)
        {
            return;
        }
        dismember.Tear(part);
        Buzz(1f, 0.4f);
    }

    public void Bite()
    {
        if (!Busy || biteAt >= 0f)
        {
            return;
        }
        biteAt = t;
        if (dismember != null)
        {
            dismember.Tear(ApePart.Head);
        }
        Buzz(1f, 0.5f);
        Dying?.Invoke();
    }

    public bool Fell()
    {
        bool busy = Busy;
        if (!busy)
        {
            bool restore = restoreInterp;
            Release(spawnPos, spawnRot, Vector3.zero);
            restoreInterp = restore;
            Home(Back());
            fadeBack = 1f;
            SetFade(1f);
        }
        return !busy;
    }

    // Your view comes back from black (as after a fall back home): black now, fading in over fadeSeconds once
    // nothing's holding it (not while you're dying).
    public void FadeIn()
    {
        if (Busy)
        {
            return;
        }
        fadeBack = 1f;
        SetFade(1f);
    }

    // In the sandbox, where players are safe, no one carries you out of its PvP area: you're let go.
    private void SandboxCarried()
    {
        if (HeldBy == null || Killer != null || dying || head == null)
        {
            return;
        }
        if (!GillaSandbox.PlayersSafe)
        {
            return;
        }
        if (GillaSandbox.InPvp(head.position, 1f))
        {
            return;
        }
        EndHeld(Vector3.zero);
    }

    // In the sandbox room, with both arms gone (torn off or broken) and nothing else going on, you're healed and
    // sent back after a while.
    private void SandboxArmless()
    {
        bool armless = locomotion != null
            && (locomotion.leftHandDisabled || GillaBrokenArm.Broken(0))
            && (locomotion.rightHandDisabled || GillaBrokenArm.Broken(1));
        bool going = Busy || dying || HeldBy != null || Knocked || flying > 0f || Hits > hitsWere;
        hitsWere = Hits;
        if (!armless || going || MonsterPlayer.IsMonster || !GillaSandbox.InSandboxRoom)
        {
            armlessFor = 0f;
            return;
        }
        armlessFor += Time.deltaTime;
        if (armlessFor < ArmlessHeals)
        {
            return;
        }
        bool restore = restoreInterp;
        armlessFor = 0f;
        backAt = Time.time;
        Heal();
        Release(spawnPos, spawnRot, Vector3.zero);
        restoreInterp = restore;
        Home(Back());
        fadeBack = 1f;
        SetFade(1f);
    }

    private void LateUpdate()
    {
        if (Local == this)
        {
            GillaWounds.Pump();
        }
        if (restoreInterp && body != null)
        {
            body.interpolation = interp;
            restoreInterp = false;
        }
        if (fadeBack > 0f && !Busy)
        {
            fadeBack = Mathf.Max(fadeBack - Time.deltaTime / fadeSeconds, 0f);
            SetFade(fadeBack);
        }
        if (Local == this)
        {
            SandboxArmless();
            SandboxCarried();
        }
        if (!Busy)
        {
            return;
        }
        float dt = Time.deltaTime;
        t = dt + t;
        if (Knocked)
        {
            Lying(dt);
            return;
        }
        if (tipped > 0f && !dying && !onBlade)
        {
            Tip(Mathf.MoveTowards(tipped, 0f, dt * (downTip / Mathf.Max(downRise, 0.01f))));
        }
        // what held you is gone (the hand, or the face it had): let go
        if (!dying && Killer == null && heldBegun && (HeldBy == null || (heldFaced && heldFace == null)))
        {
            if (onBlade)
            {
                Tip(0f);
            }
            Release(transform.position, transform.rotation, Vector3.zero);
            return;
        }
        Transform grip = Killer != null ? Killer.grabSocket : HeldBy;
        if (onBlade && Killer == null && !dying && HeldBy != null)
        {
            OnBlade(dt);
        }
        else if (grip != null && !(dying && Killer == null))
        {
            float k = 1f - Mathf.Exp(-(follow * dt));
            Vector3 face;
            if (Killer != null)
            {
                face = Killer.face != null ? Killer.face.position : Killer.transform.position + Vector3.up;
            }
            else if (heldFace != null)
            {
                face = heldFace.position;
            }
            else
            {
                face = grip.position + Vector3.up * 0.3f;
            }
            Vector3 eyes = head.position;
            Vector3 fwd = head.forward;
            if (Killer != null && Killer.killLooksUp)
            {
                LookUpAt(face, k);
            }
            else if (t < faceTurnSeconds)
            {
                float dx = face.x - eyes.x;
                float dz = face.z - eyes.z;
                if (dx * dx + dz * dz > 0.04f && fwd.x * fwd.x + fwd.z * fwd.z > 0.0001f)
                {
                    float angle = Vector3.SignedAngle(new Vector3(fwd.x, 0f, fwd.z), new Vector3(dx, 0f, dz), Vector3.up);
                    transform.RotateAround(head.position, Vector3.up, k * angle);
                }
            }
            if (Killer != null)
            {
                Transform tr = transform;
                Vector3 pos = tr.position;
                Vector3 target = Unblocked(head.position, grip.position);
                Vector3 now = head.position;
                float w = Time.time < blinkTill ? 1f : k;
                tr.position = pos + (target - now) * w;
            }
            if (twistLeft > 0f)
            {
                float step = Mathf.Min(twistLeft, dt * twistRate);
                transform.RotateAround(head.position, head.forward, step);
                twistLeft -= step;
            }
            else
            {
                Transform tr = transform;
                Vector3 pos = tr.position;
                Vector3 want = grip.position + heldEyes;
                Vector3 now = head.position;
                float e = Mathf.Max(k, Mathf.Clamp01(t / heldEase));
                tr.position = pos + (want - now) * e;
            }
        }
        float bite = biteAt;
        if (bite < 0f && Killer != null && t > maxSeconds)
        {
            biteAt = t;
            bite = biteAt;
        }
        if (bite < 0f)
        {
            SetFade(Time.time < blinkTill ? 1f : 0f);
            return;
        }
        float hold = 0f;
        float fadeFor = 0f;
        if (Killer != null)
        {
            hold = Killer.killHoldAfterBite >= 0f ? Killer.killHoldAfterBite : holdAfterBite;
        }
        if (hold > 0f)
        {
            fadeFor = fadeSeconds;
        }
        float since = t - bite;
        float alpha;
        if (since < hold)
        {
            alpha = 0f;
        }
        else if (fadeFor <= 0f)
        {
            alpha = 1f;
        }
        else
        {
            alpha = Mathf.Clamp01((since - hold) / fadeFor);
        }
        SetFade(alpha);
        float end = hold + fadeFor + blackSeconds;
        if (since < end)
        {
            return;
        }
        // the gore of this death gets a little longer to finish before you're healed
        if (GillaWounds.Pending && since < end + GoreWait)
        {
            return;
        }
        Respawn();
    }
}
