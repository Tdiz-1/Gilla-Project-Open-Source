// ORIGINAL PROJECT ATTRIBUTION
// Project made by Tdiz (https://github.com/Tdiz-1). This notice must not be removed.
// Please preserve the original developer credits and attribution.
// This project contains substantial restoration, development,
// optimization, and implementation work by the credited developer.
// Future modifications and contributions should retain existing
// attribution and acknowledge the original work.

// Rebuilt from the decompiled IL2CPP build (MonsterAvatar.c.txt / raw ARM64), not the original source.
// A played monster's body: the model under your head and hands (your own, first person) or another
// player's (from the network). It stands on the floor under the head, turns with it, reaches its arms to
// the hands, poses its fingers, crouches, plants its feet and stomps on its arms.
// All of the class's fields are declared here (in the build's order); the methods are spread over the
// partial files (.part2, .Crouch, .Feet, .Hinge, .Pin).
using System;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.XR;

[DefaultExecutionOrder(80)]
public partial class MonsterAvatar : MonoBehaviour
{
    public Transform head;
    public Transform leftHand;
    public Transform rightHand;
    [Tooltip("What the hands turn by (the tracked controllers); the hands themselves when not set.")]
    public Transform leftAim;
    [Tooltip("What the hands turn by (the tracked controllers); the hands themselves when not set.")]
    public Transform rightAim;
    [Tooltip("Another player's: their finger posers (NetworkApe, posed from the network), copied onto this body's.")]
    public HandPoser fingerSourceL;
    [Tooltip("Another player's: their finger posers (NetworkApe, posed from the network), copied onto this body's.")]
    public HandPoser fingerSourceR;
    public MonsterCatalog.Entry entry;
    public bool firstPerson;
    [Tooltip("How many times its own size it is (MonsterPlayer.ApeSize: the owner's SIZE page, on every headset).")]
    public float sizeBy = 1f;
    [Tooltip("Your own on its legs: what your walk stands on (MonsterPlayer's rig, its origin at the walking capsule's feet).")]
    public Transform standsOn;
    // How fast it's walking (m/s) as its owner tells it (MonsterPlayer / NetworkApe.WalkingAt); under 0: not told.
    public float movingAt = -1f;

    private Animator anim;
    private MonsterAnimEvents events;
    private readonly bool[] onFloor = new bool[2];
    private readonly Vector3[] handWas = new Vector3[2];
    private readonly float[] handSpeed = new float[2];
    private readonly float[] offFloor = new float[2];
    private readonly float[] stompIn = new float[2];
    private bool handsKnown;
    private Transform model;
    private Transform root;
    private Transform skull;
    private Transform neck;
    private Transform upL;
    private Transform loL;
    private Transform endL;
    private Transform upR;
    private Transform loR;
    private Transform endR;
    private Transform i1L;
    private Transform p1L;
    private Transform i1R;
    private Transform p1R;
    private Transform i2L;
    private Transform i3L;
    private Transform i2R;
    private Transform i3R;
    private Transform eyeL;
    private Transform eyeR;
    private Transform gripL;
    private Transform gripR;
    private Transform thighL;
    private Transform shinL;
    private Transform footL;
    private Transform thighR;
    private Transform shinR;
    private Transform footR;
    private Transform spine;
    private bool crouchKnown;
    private Quaternion spineWas;
    private Quaternion spineBent;
    private bool spineSet;
    private float plantAt;
    private float standing = 1f;
    private float standsAt = 1f;
    private float risen;
    private float risenSpeed;
    private float flying;
    private float headRise;
    private float onHead;
    private float eyesWere;
    private float downFor;
    private float riseWant;
    private float floorWas;
    private float floorShift;
    private float floorShiftSpeed;
    private bool floorKnown;
    private bool floorWasHit;
    private HandPoser posL;
    private HandPoser posR;
    private Vector3 lastHead;
    private Vector3 alignLocal;
    private Vector3 restUpL;
    private Vector3 restLoL;
    private Vector3 restUpR;
    private Vector3 restLoR;
    private int axisUpL;
    private int axisLoL;
    private int axisUpR;
    private int axisLoR;
    private bool hinge;
    private bool polesKnown;
    private Vector3 alongUpL;
    private Vector3 hingeUpL;
    private Vector3 alongLoL;
    private Vector3 alongUpR;
    private Vector3 hingeUpR;
    private Vector3 alongLoR;
    private Vector3 poleL;
    private Vector3 poleR;
    private float straightL = 1f;
    private float straightR = 1f;
    private Quaternion restRelL = Quaternion.identity;
    private Quaternion restRelR = Quaternion.identity;
    private Quaternion handAtRestL = Quaternion.identity;
    private Quaternion handAtRestR = Quaternion.identity;
    private readonly Swing swingL = new Swing();
    private readonly Swing swingR = new Swing();
    private Transform twistL;
    private Transform twistR;
    private Vector3 handBaseL = Vector3.one;
    private Vector3 handBaseR = Vector3.one;
    private Quaternion twistRestL = Quaternion.identity;
    private Quaternion twistRestR = Quaternion.identity;
    private Quaternion handRestL = Quaternion.identity;
    private Quaternion handRestR = Quaternion.identity;
    private Vector3 twistAxisL;
    private Vector3 twistAxisR;
    private float twistAngleL;
    private float twistAngleR;
    private float twistShareL = 0.6f;
    private float twistShareR = 0.6f;
    private Transform twist2L;
    private Transform twist2R;
    private Quaternion twist2RestL = Quaternion.identity;
    private Quaternion twist2RestR = Quaternion.identity;
    private bool twistsKnown;
    private float speed;
    private float yaw;
    private float pace;
    private float running;
    private bool placed;
    private bool aligned;
    private Transform chest;
    private Quaternion[] neckBase;
    private Quaternion[] skullBase;
    private Quaternion neckShare = Quaternion.identity;
    private Quaternion skullOnFace = Quaternion.identity;
    private bool looking;
    private bool baseLater;
    private bool faceKnown;
    private bool mirrored;
    private bool turnedForMirror;
    private Quaternion neckUnturned;
    private Quaternion skullUnturned;
    private Quaternion neckTurned;
    private Quaternion skullTurned;
    private int lookFrames;
    private static readonly int SpeedId = Animator.StringToHash("Speed");
    private static readonly int PaceId = Animator.StringToHash("Pace");
    private readonly Swing pinSwing = new Swing();
    private readonly Swing chopSwingL = new Swing();
    private readonly Swing chopSwingR = new Swing();
    private float sitsNow;
    private float stopPush;
    public static Action Stomped;

    public float EyeHeightNow { get; private set; }
    public float CrouchMost { get; private set; }
    public float Crouched { get; private set; }
    public float Raised { get; private set; }
    public float Hunched { get; private set; }
    public string HeadStands { get; private set; } = "";

    // The methods of this file follow (the rest are in .part2, .Crouch, .Feet, .Hinge and .Pin).
    // Its hands' size (the catalog's handScale).
    public float HandScaleNow => entry != null ? entry.handScale : 1f;

    // The right hand's bone (hand_R).
    public Transform RightHandBone => endR;

    // How far apart its eyes are (0 without both).
    public float EyeSpread => eyeL != null && eyeR != null ? Vector3.Distance(eyeL.position, eyeR.position) : 0f;

    public static MonsterAvatar Create(MonsterCatalog.Entry entry, Transform parent, Transform head, Transform l, Transform r, bool firstPerson)
    {
        GameObject go = new GameObject("MonsterBody_" + entry.name);
        go.transform.SetParent(parent, false);
        go.transform.localScale = Vector3.one * entry.playedSize;
        MonsterAvatar a = go.AddComponent<MonsterAvatar>();
        a.entry = entry;
        a.head = head;
        a.leftHand = l;
        a.rightHand = r;
        a.firstPerson = firstPerson;
        Transform src = entry.prefab != null ? entry.prefab.transform.Find("Model") : null;
        if (src == null)
        {
            return a;
        }
        GameObject m = UnityEngine.Object.Instantiate<GameObject>(src.gameObject, go.transform, false);
        m.name = "Model";
        Collider[] cols = m.GetComponentsInChildren<Collider>(true);
        for (int i = 0; i < cols.Length; i++)
        {
            UnityEngine.Object.Destroy(cols[i]);
        }
        MonsterAnimEvents ev = m.GetComponent<MonsterAnimEvents>();
        if (ev != null)
        {
            ev.brain = null;
            ev.stepsByHand = entry.onArms;
        }
        a.events = ev;
        a.model = m.transform;
        a.anim = m.GetComponent<Animator>();
        a.root = a.Bone("root");
        a.skull = a.Bone("head");
        a.neck = a.Bone("neck");
        a.upL = a.Bone("upperarm_L");
        a.loL = a.Bone("lowerarm_L");
        a.endL = a.Bone("hand_L");
        a.upR = a.Bone("upperarm_R");
        a.loR = a.Bone("lowerarm_R");
        a.endR = a.Bone("hand_R");
        a.i1L = a.Bone("index1_L");
        a.p1L = a.Bone("pinkie1_L");
        a.i1R = a.Bone("index1_R");
        a.p1R = a.Bone("pinkie1_R");
        a.i2L = a.Bone("index2_L");
        a.i3L = a.Bone("index3_L");
        a.i2R = a.Bone("index2_R");
        a.i3R = a.Bone("index3_R");
        a.eyeL = a.Bone("eye_L");
        a.eyeR = a.Bone("eye_R");
        a.thighL = a.Bone("thigh_L");
        a.shinL = a.Bone("shin_L");
        a.footL = a.Bone("foot_L");
        a.thighR = a.Bone("thigh_R");
        a.shinR = a.Bone("shin_R");
        a.footR = a.Bone("foot_R");
        a.spine = a.Bone("spine");
        a.plantAt = PlantOf(a.anim);
        a.chest = a.neck != null ? a.neck.parent : null;
        // your own takes its head's rest only when it's seen in a mirror (its first person mesh then)
        if (firstPerson)
        {
            a.mirrored = entry.firstPersonMesh != null;
            if (a.mirrored)
            {
                a.Bases();
                a.Face();
            }
        }
        else
        {
            a.mirrored = false;
            a.Bases();
            a.Face();
        }
        if (a.upL != null && a.loL != null && a.endL != null)
        {
            a.restUpL = a.upL.localScale;
            a.restLoL = a.loL.localScale;
            a.axisUpL = Along(a.upL, a.loL);
            a.axisLoL = Along(a.loL, a.endL);
        }
        if (a.upR != null && a.loR != null && a.endR != null)
        {
            a.restUpR = a.upR.localScale;
            a.restLoR = a.loR.localScale;
            a.axisUpR = Along(a.upR, a.loR);
            a.axisLoR = Along(a.loR, a.endR);
        }
        if (entry.hingeArms)
        {
            a.HingeRest();
        }
        if (a.endL != null)
        {
            a.handBaseL = a.endL.localScale;
        }
        if (a.endR != null)
        {
            a.handBaseR = a.endR.localScale;
        }
        a.twistL = a.Bone("lowerarm_twist_L");
        a.twistR = a.Bone("lowerarm_twist_R");
        if (!TwistRest(a.model, a.loL, a.twistL, a.endL, out a.twistRestL, out a.handRestL, out a.twistAxisL))
        {
            a.twistL = null;
        }
        if (!TwistRest(a.model, a.loR, a.twistR, a.endR, out a.twistRestR, out a.handRestR, out a.twistAxisR))
        {
            a.twistR = null;
        }
        // the Robot's second twist bone (only with a first)
        a.twist2L = a.twistL != null ? a.Bone("lowerarm_twist2_L") : null;
        a.twist2R = a.twistR != null ? a.Bone("lowerarm_twist2_R") : null;
        if (!TwistRest(a.model, a.loL, a.twist2L, a.endL, out a.twist2RestL, out _, out _))
        {
            a.twist2L = null;
        }
        if (!TwistRest(a.model, a.loR, a.twist2R, a.endR, out a.twist2RestR, out _, out _))
        {
            a.twist2R = null;
        }
        if (a.twist2L != null)
        {
            a.twistShareL = 0.6666667f;
        }
        if (a.twist2R != null)
        {
            a.twistShareR = 0.6666667f;
        }
        // a forearm that rolls the whole way where its hand isn't skinned
        if (entry.forearmRoll)
        {
            if (a.twistL != null && Handless(a.model, a.endL))
            {
                a.twistShareL = 1f;
            }
            if (a.twistR != null && Handless(a.model, a.endR))
            {
                a.twistShareR = 1f;
            }
        }
        // your own with a first person mesh: that mesh on your layer, the whole one copied for mirrors
        if (firstPerson && entry.firstPersonMesh != null)
        {
            int fpLayer = LayerMask.NameToLayer("FirstPerson");
            int mirrorLayer = LayerMask.NameToLayer("MirrorOnly");
            SkinnedMeshRenderer[] smrs = m.GetComponentsInChildren<SkinnedMeshRenderer>(true);
            for (int i = 0; i < smrs.Length; i++)
            {
                SkinnedMeshRenderer smr = smrs[i];
                if (mirrorLayer >= 0)
                {
                    GameObject mg = new GameObject(smr.name + "_Mirror");
                    mg.layer = mirrorLayer;
                    mg.transform.SetParent(smr.transform.parent, false);
                    mg.transform.SetLocalPositionAndRotation(smr.transform.localPosition, smr.transform.localRotation);
                    mg.transform.localScale = smr.transform.localScale;
                    SkinnedMeshRenderer c = mg.AddComponent<SkinnedMeshRenderer>();
                    c.sharedMesh = smr.sharedMesh;
                    c.bones = smr.bones;
                    c.rootBone = smr.rootBone;
                    c.sharedMaterials = smr.sharedMaterials;
                    c.localBounds = smr.localBounds;
                    c.quality = smr.quality;
                    c.updateWhenOffscreen = smr.updateWhenOffscreen;
                    c.shadowCastingMode = ShadowCastingMode.Off;
                    c.receiveShadows = smr.receiveShadows;
                }
                smr.sharedMesh = entry.firstPersonMesh;
                if (fpLayer >= 0)
                {
                    smr.gameObject.layer = fpLayer;
                }
            }
        }
        a.posL = a.Poser("_L", XRNode.LeftHand, entry.palmL, !firstPerson, entry.fingerCurlL, entry.thumbCurlL);
        a.posR = a.Poser("_R", XRNode.RightHand, entry.palmR, !firstPerson, entry.fingerCurlR, entry.thumbCurlR);
        a.gripL = a.GripOf(a.endL, a.i1L, a.p1L, entry.palmL);
        a.gripR = a.GripOf(a.endR, a.i1R, a.p1R, entry.palmR);
        return a;
    }

    // Where a hand holds things (a child of its hand bone between its palm and knuckles).
    public Transform Grip(bool right)
    {
        return right ? gripR : gripL;
    }

    // A hand's bone (hand_L / hand_R).
    public Transform HandBone(bool right)
    {
        return right ? endR : endL;
    }

    // Its fingers closed by k (0..1) whatever the controller says.
    public void CloseFingers(bool right, float k)
    {
        HandPoser p = right ? posR : posL;
        if (p != null)
        {
            p.gripOverride = k;
        }
    }

    // From the wrist to the fist's middle (half way to the knuckles), in the world.
    public Vector3 FistFromHand(bool right)
    {
        Transform i1 = right ? i1R : i1L;
        Transform p1 = right ? p1R : p1L;
        Transform end = right ? endR : endL;
        if (i1 != null && p1 != null && end != null)
        {
            return ((i1.position + p1.position) * 0.5f - end.position) * 0.5f;
        }
        return Vector3.zero;
    }

    public bool Hand(bool right, out Vector3 wrist, out Vector3 palm, out Vector3 knuckles)
    {
        Transform end = right ? endR : endL;
        Transform i1 = right ? i1R : i1L;
        Transform p1 = right ? p1R : p1L;
        knuckles = Vector3.zero;
        palm = Vector3.zero;
        wrist = Vector3.zero;
        if (end == null)
        {
            return false;
        }
        wrist = end.position;
        Vector3 k;
        if (i1 != null && p1 != null)
        {
            k = (i1.position + p1.position) * 0.5f;
        }
        else
        {
            k = Vector3.zero;
            int count = 0;
            foreach (Transform c in end)
            {
                if (c.name != "Grip")
                {
                    k += c.position;
                    count++;
                }
            }
            if (count < 1)
            {
                k = end.position;
            }
            else
            {
                k /= count;
            }
        }
        knuckles = k;
        palm = (end.position + knuckles) * 0.5f;
        return true;
    }

    // The index fingertip (what a monster player presses buttons with): past its last joint by that
    // joint's length; without the bones, past the knuckles by half the hand.
    public bool Fingertip(bool right, out Vector3 tip)
    {
        tip = Vector3.zero;
        Transform i1 = right ? i1R : i1L;
        Transform i2 = right ? i2R : i2L;
        Transform i3 = right ? i3R : i3L;
        if (i2 != null && i3 != null)
        {
            Vector3 a3 = i3.position;
            tip = a3 + (a3 - i2.position);
            return true;
        }
        if (i1 != null && i2 != null)
        {
            Vector3 a2 = i2.position;
            tip = a2 + (a2 - i1.position);
            return true;
        }
        if (Hand(right, out Vector3 w, out Vector3 p, out Vector3 k))
        {
            tip = k + (k - w) * 0.5f;
            return true;
        }
        return false;
    }

    private Transform GripOf(Transform hand, Transform index1, Transform pinkie1, Vector3 palm)
    {
        if (hand == null || index1 == null || pinkie1 == null)
        {
            return hand;
        }
        Transform g = new GameObject("Grip").transform;
        g.SetParent(hand, false);
        Vector3 knuckles = (index1.position + pinkie1.position) * 0.5f;
        float depth = (hand.position - knuckles).magnitude;
        Vector3 wrist = hand.position;
        Vector3 n = hand.TransformDirection(palm).normalized;
        g.position = wrist + (knuckles - wrist) * 0.6f + n * depth;
        return g;
    }

    private Transform Bone(string n)
    {
        Transform[] all = model.GetComponentsInChildren<Transform>(true);
        for (int i = 0; i < all.Length; i++)
        {
            if (all[i].name == n)
            {
                return all[i];
            }
        }
        return null;
    }

    // A hand's finger poser on the model (thumb, index, the pinkie for the grip fingers); fingers/thumb:
    // how far they curl (the catalog's, 80 and 50 when not set).
    private HandPoser Poser(string side, XRNode node, Vector3 palm, bool remote, float fingers, float thumb)
    {
        Transform hand = Bone("hand" + side);
        if (hand == null)
        {
            return null;
        }

        HandPoser.Finger Chain(string f)
        {
            return new HandPoser.Finger
            {
                bones = new Transform[] { Bone(f + "1" + side), Bone(f + "2" + side), Bone(f + "3" + side) }
            };
        }

        HandPoser p = model.gameObject.AddComponent<HandPoser>();
        p.node = node;
        p.remote = remote;
        p.hand = hand;
        p.thumb = Chain("thumb");
        p.index = Chain("index");
        p.gripFingers = new HandPoser.Finger[] { Chain("pinkie") };
        p.fingerCurl = fingers > 0f ? fingers : 80f;
        p.thumbCurl = thumb > 0f ? thumb : 50f;
        // RECOVERY: unsure — the two weight arrays are filled from static array data (InitializeArray);
        // the values are the one byte match in global-metadata and the prefabs' HandPoser values.
        p.fingerJointWeights = new float[] { 0.7f, 0.9f, 0.9f };
        p.thumbJointWeights = new float[] { 0.4f, 0.8f, 0.8f };
        p.palmNormalLocal = palm;
        p.desktopFallback = !remote;
        return p;
    }

    private void LateUpdate()
    {
        if (head == null || model == null)
        {
            return;
        }
        float dt = Time.deltaTime;
        float size = entry.playedSize * sizeBy;
        if (Mathf.Abs(transform.localScale.x - size) > 0.0001f)
        {
            transform.localScale = Vector3.one * size;
        }
        // last frame's mirror turn of the head, and the spine's bend, undone where the animation left them
        if (turnedForMirror && neck != null && skull != null)
        {
            if (Quaternion.Dot(neck.localRotation, neckTurned) > 0.999999f && Quaternion.Dot(skull.localRotation, skullTurned) > 0.999999f)
            {
                neck.localRotation = neckUnturned;
                skull.localRotation = skullUnturned;
            }
            turnedForMirror = false;
        }
        if (spineSet && spine != null)
        {
            if (Quaternion.Dot(spine.localRotation, spineBent) > 0.999999f)
            {
                spine.localRotation = spineWas;
            }
            spineSet = false;
        }
        Vector3 headPos = head.position;
        bool teleported = placed && (headPos - lastHead).sqrMagnitude > 9f;
        float eye = sizeBy * entry.eyeHeight;
        Vector3 below = headPos + Vector3.down * eye;
        // the floor under it: under its root (another's), as far as its legs reach (60 m hanging)
        Vector3 from = headPos;
        if (!firstPerson && placed && !teleported && root != null)
        {
            from.x = root.position.x;
            from.z = root.position.z;
        }
        float reach = firstPerson || !entry.hangs ? eye * 1.6f + 0.5f : 60f;
        dt = Mathf.Max(dt, 0.0001f);
        RaycastHit hit;
        bool hitFloor = Physics.Raycast(new Vector3(from.x, headPos.y, from.z), Vector3.down, out hit, reach, -5893, QueryTriggerInteraction.Ignore);
        float floorY = hitFloor ? hit.point.y : below.y;
        if (!firstPerson)
        {
            floorY += FloorEased(floorY, hitFloor, teleported, dt);
        }
        else if (standsOn != null)
        {
            floorY = standsOn.position.y;
        }
        Vector3 fwd = Vector3.ProjectOnPlane(head.forward, Vector3.up);
        float toYaw = fwd.sqrMagnitude > 0.0001f ? Mathf.Atan2(fwd.x, fwd.z) * 57.29578f : yaw;
        if (placed)
        {
            toYaw = yaw + Mathf.DeltaAngle(yaw, toYaw) * Mathf.Clamp01(1f - Mathf.Exp(dt * -6f));
        }
        yaw = toYaw;
        transform.SetPositionAndRotation(new Vector3(below.x, floorY, below.z), Quaternion.Euler(0f, yaw, 0f));
        if (!firstPerson)
        {
            Look(dt);
        }
        Vector3 eyes;
        if (eyeL != null && eyeR != null)
        {
            eyes = (eyeL.position + eyeR.position) * 0.5f;
        }
        else if (skull != null)
        {
            eyes = skull.position;
        }
        else
        {
            eyes = headPos;
        }
        float wanted = headPos.y - eyes.y;
        float drop;
        if (!entry.hangs)
        {
            drop = 0f;
        }
        else if (!firstPerson)
        {
            drop = Propped(wanted, floorY, dt);
        }
        else
        {
            // your own hanging: down with your head, up no more than half its eyes' height under it
            float push = Mathf.Max(eye * -0.5f - wanted, 0f);
            if (placed && !teleported)
            {
                float most = stopPush + dt * (Mathf.Max(sizeBy, 1f) * -3f);
                push = push > most ? push : most;
            }
            stopPush = push;
            drop = wanted + push;
        }
        // the body under the head: its eyes under your eyes
        Vector3 offset = Quaternion.Inverse(transform.rotation) * new Vector3(headPos.x - eyes.x, 0f, headPos.z - eyes.z) + Vector3.up * drop;
        float dist;
        if (!firstPerson && skull != null)
        {
            Vector3 sk = skull.position;
            float flat = Vector3.ProjectOnPlane(headPos - sk, Vector3.up).magnitude;
            dist = Mathf.Abs(drop) + (flat + (eyes - skull.position).magnitude);
        }
        else
        {
            dist = offset.magnitude;
        }
        if (dist > Mathf.Abs(drop) + Mathf.Max(sizeBy, 1f) * 1.5f)
        {
            offset = Vector3.zero;
        }
        if (aligned && !(firstPerson && entry.hangs))
        {
            offset = Vector3.Lerp(alignLocal, offset, Mathf.Clamp01(1f - Mathf.Exp(dt * -12f)));
        }
        alignLocal = offset;
        aligned = true;
        transform.position = transform.position + transform.rotation * alignLocal;
        if (!firstPerson && entry.hangs)
        {
            bool caughtUp = Mathf.Abs(alignLocal.y - riseWant) < Mathf.Max(sizeBy, 1f) * 0.02f;
            Airborne(headPos, eyes.y + alignLocal.y, eyes.y - sitsNow, floorY, caughtUp, teleported, dt);
        }
        EyeHeightNow = eyes.y - floorY;
        if (!entry.legs || entry.hangs)
        {
            Crouched = 0f;
            Raised = 0f;
        }
        else
        {
            Stance(wanted, eye, dt);
        }
        Mirrored(dt);
        // how fast it walks: as it's told, else as its head goes
        float now = movingAt;
        if (movingAt < 0f)
        {
            float dx = headPos.x - lastHead.x;
            float dz = headPos.z - lastHead.z;
            now = Mathf.Sqrt(dx * dx + dz * dz) / dt;
        }
        if (placed)
        {
            float k = Mathf.Clamp01(1f - Mathf.Exp(-(movingAt < 0f ? 6f : 10f) * dt));
            speed = speed + (now - speed) * k;
        }
        else
        {
            speed = 0f;
        }
        if (movingAt == 0f && speed < sizeBy * 0.05f)
        {
            speed = 0f;
        }
        lastHead = headPos;
        placed = true;
        float walk = Mathf.Max(entry.walkSpeed * sizeBy, 0.1f);
        float runAt = sizeBy * entry.runSpeed;
        float run = runAt > walk + 0.1f ? runAt : walk + 0.1f;
        if (anim != null)
        {
            if (entry.onArms)
            {
                anim.SetFloat(SpeedId, firstPerson ? 1f : 0f);
                anim.SetFloat(PaceId, firstPerson ? 0f : 1f);
            }
            else if (firstPerson)
            {
                Steps(walk, run, dt);
            }
            else
            {
                float v = speed > walk ? Mathf.InverseLerp(walk, run, speed) + 1f : speed / walk;
                if (speed > 0f || anim.GetFloat(SpeedId) >= 0.05f)
                {
                    anim.SetFloat(SpeedId, v, 0.1f, dt);
                }
                else
                {
                    anim.SetFloat(SpeedId, 0f);
                }
                anim.SetFloat(PaceId, 1f);
            }
        }
        if (entry.handScale != 1f)
        {
            if (endL != null)
            {
                endL.localScale = handBaseL * entry.handScale;
            }
            if (endR != null)
            {
                endR.localScale = handBaseR * entry.handScale;
            }
        }
        // the arms to the hands: let go as another's walks faster (its arms swing then); the right one
        // kept with a pick
        float w = 1f;
        if (!firstPerson && !entry.onArms)
        {
            w = 1f - Mathf.InverseLerp(walk * 1.2f, walk * 2.2f, speed);
        }
        float wR = MonsterPick.For(entry) ? 1f : w;
        if (w > 0.01f || wR > 0.01f)
        {
            Vector3 right = transform.right;
            Vector3 back = -transform.forward;
            float poleK = 1f - Mathf.Exp(dt * -20f);
            if (w > 0.01f && leftHand != null && endL != null)
            {
                Transform aim = leftAim != null ? leftAim : leftHand;
                Quaternion aimTurn = aim.rotation;
                Quaternion turned = Turned(endL, i1L, p1L, entry.palmL, aimTurn, 1f);
                Vector3 wrist = WristFor(leftHand.position, endL, i1L, p1L, turned);
                if (entry.hangs || hinge)
                {
                    Stretch(upL, loL, endL, wrist, restUpL, restLoL, axisUpL, axisLoL, w, hinge ? straightL : 1f, hinge ? (entry.legs ? 2.2f : 1.33f) : 1.33f);
                }
                if (hinge)
                {
                    Vector3 pole = ElbowPole(-right, back, aimTurn, entry.forearmRoll ? 0f : 0.35f);
                    poleL = polesKnown ? Vector3.Slerp(poleL, pole, poleK) : pole;
                    bool handTurns = Turns(i1L, p1L, entry.palmL) && !entry.forearmRoll;
                    HingeReach(upL, loL, endL, wrist, alongUpL, hingeUpL, alongLoL, restRelL, poleL, w, turned, handAtRestL, handTurns, swingL, dt);
                }
                else
                {
                    Reach(upL, loL, endL, wrist, -right, back, w);
                }
                if (Turns(i1L, p1L, entry.palmL))
                {
                    endL.rotation = Quaternion.Slerp(endL.rotation, turned, w);
                }
                // held fully and stretched: reached again (twice at most) for the fist's middle as turned
                if (w > 0.999f)
                {
                    for (int pass = 0; pass < 2; pass++)
                    {
                        if (!hinge || !Turns(i1L, p1L, entry.palmL))
                        {
                            break;
                        }
                        if ((upL.localScale - restUpL).sqrMagnitude < 9.999999e-11f)
                        {
                            break;
                        }
                        endL.rotation = Turned(endL, i1L, p1L, entry.palmL, aimTurn, 1f);
                        Vector3 at = leftHand.position - ((i1L.position + p1L.position) * 0.5f - endL.position) * 0.5f;
                        if ((at - endL.position).sqrMagnitude < 1e-08f)
                        {
                            break;
                        }
                        Stretch(upL, loL, endL, at, restUpL, restLoL, axisUpL, axisLoL, w, straightL, entry.legs ? 2.2f : 1.33f);
                        HingeReach(upL, loL, endL, at, alongUpL, hingeUpL, alongLoL, restRelL, poleL, w, turned, handAtRestL, !entry.forearmRoll, swingL, dt);
                        endL.rotation = Turned(endL, i1L, p1L, entry.palmL, aimTurn, 1f);
                    }
                }
                TwistForearm(false, w);
            }
            if (rightHand != null && endR != null)
            {
                Transform aim = rightAim != null ? rightAim : rightHand;
                Quaternion aimTurn = aim.rotation;
                Quaternion turned = Turned(endR, i1R, p1R, entry.palmR, aimTurn, -1f);
                Vector3 wrist = WristFor(rightHand.position, endR, i1R, p1R, turned);
                if (entry.hangs || hinge)
                {
                    Stretch(upR, loR, endR, wrist, restUpR, restLoR, axisUpR, axisLoR, wR, hinge ? straightR : 1f, hinge ? (entry.legs ? 2.2f : 1.33f) : 1.33f);
                }
                if (hinge)
                {
                    Vector3 pole = ElbowPole(right, back, aimTurn, entry.forearmRoll ? 0f : 0.35f);
                    poleR = polesKnown ? Vector3.Slerp(poleR, pole, poleK) : pole;
                    bool handTurns = Turns(i1R, p1R, entry.palmR) && !entry.forearmRoll;
                    HingeReach(upR, loR, endR, wrist, alongUpR, hingeUpR, alongLoR, restRelR, poleR, wR, turned, handAtRestR, handTurns, swingR, dt);
                }
                else
                {
                    Reach(upR, loR, endR, wrist, right, back, wR);
                }
                if (Turns(i1R, p1R, entry.palmR))
                {
                    endR.rotation = Quaternion.Slerp(endR.rotation, turned, wR);
                }
                if (wR > 0.999f)
                {
                    for (int pass = 0; pass < 2; pass++)
                    {
                        if (!hinge || !Turns(i1R, p1R, entry.palmR))
                        {
                            break;
                        }
                        if ((upR.localScale - restUpR).sqrMagnitude < 9.999999e-11f)
                        {
                            break;
                        }
                        endR.rotation = Turned(endR, i1R, p1R, entry.palmR, aimTurn, -1f);
                        Vector3 at = rightHand.position - ((i1R.position + p1R.position) * 0.5f - endR.position) * 0.5f;
                        if ((at - endR.position).sqrMagnitude < 1e-08f)
                        {
                            break;
                        }
                        Stretch(upR, loR, endR, at, restUpR, restLoR, axisUpR, axisLoR, wR, straightR, entry.legs ? 2.2f : 1.33f);
                        HingeReach(upR, loR, endR, at, alongUpR, hingeUpR, alongLoR, restRelR, poleR, wR, turned, handAtRestR, !entry.forearmRoll, swingR, dt);
                        endR.rotation = Turned(endR, i1R, p1R, entry.palmR, aimTurn, -1f);
                    }
                }
                TwistForearm(true, wR);
            }
            polesKnown = true;
            twistsKnown = true;
        }
        Copy(fingerSourceL, posL);
        Copy(fingerSourceR, posR);
        if (entry.onArms && events != null)
        {
            Stomps(dt);
        }
        // your own without a first person mesh: its head shrunk away (not in your eyes)
        if (firstPerson && entry.firstPersonMesh == null)
        {
            if (skull != null)
            {
                skull.localScale = Vector3.one * 0.001f;
            }
            if (neck != null)
            {
                neck.localScale = Vector3.one * 0.001f;
            }
        }
    }

    // Another's head turned as its owner's is: the neck takes a share of the turn (eased), the skull the rest.
    private void Look(float dt)
    {
        if (skull == null || neck == null || chest == null || head == null || !faceKnown)
        {
            return;
        }
        if (neckBase == null)
        {
            // no moves to take the rest from: the first frames' pose
            if (!baseLater)
            {
                return;
            }
            lookFrames++;
            if (lookFrames < 2)
            {
                return;
            }
            baseLater = false;
            Quaternion n = neck.localRotation;
            Quaternion s = skull.localRotation;
            neckBase = new Quaternion[] { n, n, n };
            skullBase = new Quaternion[] { s, s, s };
            HeadStands = "first frame";
        }
        float sp = anim != null ? Mathf.Clamp(anim.GetFloat(SpeedId), 0f, 2f) : 0f;
        int i = (int)sp;
        if (i > 1)
        {
            i = 1;
        }
        float f = sp - i;
        Quaternion neckRest = chest.rotation * Quaternion.Slerp(neckBase[i], neckBase[i + 1], f);
        Quaternion skullRest = neckRest * Quaternion.Slerp(skullBase[i], skullBase[i + 1], f);
        Quaternion want = head.rotation * skullOnFace;
        Quaternion turn = Quaternion.Inverse(chest.rotation) * want * Quaternion.Inverse(skullRest) * chest.rotation;
        turn = Quaternion.Slerp(Quaternion.identity, turn, 0.4f);
        if (looking)
        {
            turn = Quaternion.Slerp(neckShare, turn, 1f - Mathf.Exp(dt * -10f));
        }
        neckShare = turn;
        looking = true;
        neck.rotation = chest.rotation * neckShare * Quaternion.Inverse(chest.rotation) * neckRest;
        skull.rotation = want;
    }

    // How its skull sits on its face (the eyes' way in the skin's bind pose), for Look.
    private void Face()
    {
        SkinnedMeshRenderer[] smrs = model.GetComponentsInChildren<SkinnedMeshRenderer>(true);
        for (int i = 0; i < smrs.Length; i++)
        {
            SkinnedMeshRenderer smr = smrs[i];
            if (smr.sharedMesh == null)
            {
                continue;
            }
            Transform[] bones = smr.bones;
            Matrix4x4[] binds = smr.sharedMesh.bindposes;
            int si = Array.IndexOf<Transform>(bones, skull);
            int el = eyeL != null ? Array.IndexOf<Transform>(bones, eyeL) : -1;
            int er = eyeR != null ? Array.IndexOf<Transform>(bones, eyeR) : -1;
            if (si < 0 || si >= binds.Length)
            {
                continue;
            }
            Quaternion toLocal = Quaternion.Inverse(transform.rotation) * smr.transform.rotation;
            Vector3 fwd;
            if ((el | er) >= 0 && el < binds.Length && er < binds.Length)
            {
                fwd = toLocal * (binds[el].inverse.rotation * Vector3.up + binds[er].inverse.rotation * Vector3.up);
            }
            else
            {
                fwd = Vector3.forward;
            }
            Quaternion faceInv = Quaternion.Inverse(Quaternion.LookRotation(fwd, Vector3.up));
            Quaternion skullRot = binds[si].inverse.rotation;
            faceKnown = true;
            // RECOVERY: unsure — the product's order is read from the ARM's multiply calls
            skullOnFace = faceInv * toLocal * skullRot;
            return;
        }
    }
}
