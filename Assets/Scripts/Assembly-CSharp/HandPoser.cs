// ORIGINAL PROJECT ATTRIBUTION
// Project made by Tdiz (https://github.com/Tdiz-1). This notice must not be removed.
// Please preserve the original developer credits and attribution.
// This project contains substantial restoration, development,
// optimization, and implementation work by the credited developer.
// Future modifications and contributions should retain existing
// attribution and acknowledge the original work.

// Rebuilt from the decompiled IL2CPP build (not the original source).
// A hand's fingers curled by the controller's trigger (index), grip (the rest) and face buttons (thumb), springing
// to their pose; an item or toy in the hand forces a grip, a held ToyHold bends them round its shape, and
// another player's ape is posed from what NetworkApe sets (remote).
using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.XR;
using UnityEngine.InputSystem;
using InputDevice = UnityEngine.XR.InputDevice;
using CommonUsages = UnityEngine.XR.CommonUsages;

public class HandPoser : MonoBehaviour
{
    [Serializable]
    public class Finger
    {
        [Tooltip("Knuckle first, fingertip last.")]
        public Transform[] bones;
    }

    private class Curler
    {
        public Transform[] bones;
        public Quaternion[] rest;
        public Vector3[] axis;
        public float value;
        public float vel;
    }

    public XRNode node = XRNode.RightHand;
    [Header("Bones")]
    [Tooltip("The hand/wrist these fingers hang off - used to work out which way is 'closed'.")]
    public Transform hand;
    public HandPoser.Finger thumb;
    public HandPoser.Finger index;
    [Tooltip("Every finger the grip button closes.")]
    public HandPoser.Finger[] gripFingers;
    [Header("Feel")]
    public float fingerCurl = 85f;
    public float thumbCurl = 55f;
    [Tooltip("How hard the finger is pulled to the pressed pose. Higher = faster.")]
    public float responsiveness = 17f;
    [Tooltip("How far past the pose a finger swings before settling. 0 = dead stop.")]
    [Range(0, 1)]
    public float overshoot = 0.35f;
    [Tooltip("Knuckles bend less than the joints above them, like a real hand.")]
    [Range(0, 1)]
    public float knuckleWeight = 0.75f;
    [Tooltip("Flip if this hand's fingers bend backwards. The auto-detect gets it right on most rigs but a mirrored hand can fool it.")]
    public bool invertCurl;
    [Header("Rig facts (set by the setup pass)")]
    [Tooltip("Which way the palm faces, in the hand bone's own space. When set, every finger curls TOWARD it and the thumb folds toward the middle of the palm - no guessing from knuckle positions (which picked backwards on the Blender hand: its knuckles sit right on the line the guess measured from).")]
    public Vector3 palmNormalLocal;
    [Tooltip("Share of the curl each joint of a finger takes, knuckle first (empty = the knuckle takes Knuckle Weight, the rest take all). Three-joint fingers need less per joint or they fold through the palm.")]
    public float[] fingerJointWeights;
    [Tooltip("The same for the thumb.")]
    public float[] thumbJointWeights;
    [Tooltip("Forced grip while holding an item - the fingers wrap the object no matter what the buttons say. Set by ItemGrabber.")]
    [Range(0, 1)]
    public float gripOverride;
    // A cosmetic toy in this hand (CosmeticWearer's): its grip wraps the fingers round it (0 to 1), and
    // its twirl (a revolver spun on the index finger) holds the index out, the rest loosely closed.
    [NonSerialized]
    public float toyGrip;
    // The shape a toy in this hand holds the fingers in (CosmeticWearer's), and how much of it they take.
    [NonSerialized]
    public ToyHold toyHold;
    [NonSerialized]
    public float toyHoldShare = 1f;
    // The shape of an item glued in this hand (GillaItemNet's); it wins over the toy's.
    [NonSerialized]
    public ToyHold heldHold;
    [NonSerialized]
    public float toyTwirl;
    // Fingers held closed this much round a cup (a mug), whatever the buttons say.
    [NonSerialized]
    public float cupGrip;
    [Header("Desktop testing (no headset)")]
    [Tooltip("Left mouse = trigger, right mouse = grip, space = thumb.")]
    public bool desktopFallback = true;
    [Header("Another player's ape")]
    [Tooltip("Pose from Trigger, Grip and Thumb Press as NetworkApe sets them from the network, not from this machine's controllers (which would copy your fingers onto everyone).")]
    public bool remote;
    [HideInInspector]
    public float trigger;
    [HideInInspector]
    public float grip;
    [HideInInspector]
    public float thumbPress;
    private HandPoser.Curler _thumb;
    private HandPoser.Curler _index;
    private HandPoser.Curler[] _grip;
    private ApeAvatarDriver restsWith;
    private bool restLooked;
    private Vector3 _palmCentre;
    private Vector3 _palmN;
    private Vector3 _palmFace;
    private bool _ready;
    private ToyHold _round;
    private float _held;
    private float _share = 1f;
    private Vector3 _thumbOut;
    private Vector3 _thumbRoll;

    private void Start()
    {
        Vector3 across = Vector3.zero;
        if (hand == null || (across = KnuckleAxis()).sqrMagnitude < 1e-06f)
        {
            enabled = false;
            return;
        }
        _palmCentre = PalmCentre();
        if (palmNormalLocal.sqrMagnitude <= 1e-06f)
            _palmN = Vector3.zero;
        else
            _palmN = hand.TransformDirection(palmNormalLocal).normalized;

        if (_palmN != Vector3.zero)
        {
            Vector3 knuckles = KnuckleCentre();
            float len = Vector3.Distance(hand.position, knuckles);
            Vector3 wrist = hand.position;
            _palmFace = Vector3.Lerp(wrist, knuckles, 0.55f) + _palmN * len * 0.6f;
        }

        _thumb = Build(thumb, true, across);
        _index = Build(index, false, across);
        if (gripFingers != null)
        {
            List<Curler> list = new List<Curler>();
            for (int i = 0; i < gripFingers.Length; i++)
            {
                Curler c = Build(gripFingers[i], false, across);
                if (c != null)
                    list.Add(c);
            }
            _grip = list.ToArray();
        }
        // The thumb's own axes for a held shape (ToyHold.Bend), once the palm's known.
        if (_thumb != null && _thumb.bones.Length >= 3 && _palmN != Vector3.zero)
        {
            ToyHold.ThumbAxes(_thumb.bones[0], _thumb.bones[2], _palmN, node == XRNode.LeftHand, out _thumbOut, out _thumbRoll);
        }
        _ready = true;
    }

    // Across the knuckles: the widest pair of first (then second) joints of the fingers; the hand's right if none.
    private Vector3 KnuckleAxis()
    {
        for (int joint = 0; joint < 2; joint++)
        {
            List<Vector3> pts = new List<Vector3>();
            if (index != null && index.bones != null && joint < index.bones.Length && index.bones[joint] != null)
                pts.Add(index.bones[joint].position);
            if (gripFingers != null)
            {
                for (int i = 0; i < gripFingers.Length; i++)
                {
                    Finger f = gripFingers[i];
                    if (f != null && f.bones != null && joint < f.bones.Length && f.bones[joint] != null)
                        pts.Add(f.bones[joint].position);
                }
            }
            if (pts.Count < 2)
                continue;
            Vector3 best = Vector3.zero;
            float bestDist = 0f;
            for (int i = 0; i < pts.Count; i++)
            {
                for (int j = i + 1; j < pts.Count; j++)
                {
                    Vector3 d = pts[j] - pts[i];
                    float m = d.magnitude;
                    if (m > bestDist)
                    {
                        bestDist = m;
                        best = d;
                    }
                }
            }
            if (bestDist > 0.0001f)
                return best.normalized;
        }
        return hand.right;
    }

    private Vector3 KnuckleCentre()
    {
        Vector3 sum = Vector3.zero;
        int n = 0;
        if (index != null && index.bones != null && index.bones.Length != 0 && index.bones[0] != null)
        {
            sum += index.bones[0].position;
            n = 1;
        }
        if (gripFingers != null)
        {
            for (int i = 0; i < gripFingers.Length; i++)
            {
                Finger f = gripFingers[i];
                if (f != null && f.bones != null && f.bones.Length != 0 && f.bones[0] != null)
                {
                    sum += f.bones[0].position;
                    n++;
                }
            }
        }
        if (n < 1)
            return hand.position;
        return sum / n;
    }

    private Vector3 PalmCentre()
    {
        Vector3 sum = Vector3.zero;
        int n = 0;
        void Add(Finger f)
        {
            if (f != null && f.bones != null && f.bones.Length != 0 && f.bones[0] != null)
            {
                sum += f.bones[0].position;
                n++;
            }
        }
        Add(index);
        Add(thumb);
        if (gripFingers != null)
        {
            for (int i = 0; i < gripFingers.Length; i++)
                Add(gripFingers[i]);
        }
        if (n < 1)
            return hand.position;
        return sum / n;
    }

    private HandPoser.Curler Build(HandPoser.Finger f, bool isThumb, Vector3 across)
    {
        if (f == null || f.bones == null || f.bones.Length == 0)
            return null;
        for (int i = 0; i < f.bones.Length; i++)
        {
            if (f.bones[i] == null)
                return null;
        }

        Curler c = new Curler();
        c.bones = f.bones;
        c.rest = new Quaternion[f.bones.Length];
        c.axis = new Vector3[f.bones.Length];

        int last = f.bones.Length - 1;
        Vector3 tip = f.bones[last].position;
        if (last < 1)
        {
            if (f.bones[last].childCount > 0)
                tip = f.bones[last].GetChild(0).position;
        }
        else
        {
            tip += f.bones[last].position - f.bones[last - 1].position;
        }

        for (int i = 0; i < f.bones.Length; i++)
        {
            Transform b = f.bones[i];
            c.rest[i] = b.localRotation;

            Vector3 next = tip;
            if (i + 1 < f.bones.Length)
                next = f.bones[i + 1].position;
            Vector3 dir = next - b.position;
            if (dir.sqrMagnitude < 1e-08f && b.childCount > 0)
                dir = b.GetChild(0).position - b.position;
            if (dir.sqrMagnitude < 1e-08f)
                dir = b.up;
            dir = dir.normalized;

            Vector3 side = across;
            if (isThumb)
            {
                side = Vector3.Cross(dir, across);
                if (_palmN != Vector3.zero)
                {
                    Vector3 toFace = _palmFace - b.position;
                    Vector3 cr = Vector3.Cross(dir, toFace);
                    if (cr.sqrMagnitude > 1e-08f)
                        side = cr;
                }
            }

            Vector3 axis = across;
            if (side.sqrMagnitude >= 1e-08f)
                axis = side;
            axis = Vector3.ProjectOnPlane(axis, dir);
            if (axis.sqrMagnitude < 1e-08f)
                axis = Vector3.Cross(dir, Vector3.up);
            axis = axis.normalized;

            Vector3 toTip = tip - b.position;
            bool flip = false;
            if (_palmN == Vector3.zero)
            {
                Vector3 a1 = b.position + Quaternion.AngleAxis(-55f, axis) * toTip;
                Vector3 a2 = b.position + Quaternion.AngleAxis(55f, axis) * toTip;
                if (Vector3.Distance(a1, _palmCentre) < Vector3.Distance(a2, _palmCentre))
                    flip = true;
            }
            else
            {
                Vector3 moved = Quaternion.AngleAxis(30f, axis) * toTip - toTip;
                if (isThumb)
                {
                    float dPlus = Vector3.Distance(b.position + toTip + moved, _palmFace);
                    float dMinus = Vector3.Distance(b.position + toTip - moved, _palmFace);
                    if (dMinus <= dPlus)
                        flip = true;
                }
                else if (Vector3.Dot(moved, _palmN) <= 0f)
                {
                    flip = true;
                }
            }
            if (flip)
                axis = -axis;
            if (invertCurl)
                axis = -axis;

            c.axis[i] = b.InverseTransformDirection(axis);
        }
        return c;
    }

    private void LateUpdate()
    {
        if (!_ready)
            return;
        if (remote)
        {
            // Another player's ape resting off screen (ApeAvatarDriver.Resting): its fingers aren't posed.
            if (!restLooked)
            {
                restsWith = GetComponent<ApeAvatarDriver>();
                restLooked = true;
            }
            if (restsWith != null && restsWith.Resting)
                return;
        }
        if (!remote)
            ReadInput(out trigger, out grip, out thumbPress);

        float t = trigger;
        float gr = grip;
        float th = thumbPress;
        // An item or a toy in the hand: the fingers close at least this far.
        float held = Mathf.Max(gripOverride, toyGrip);
        if (held > 0f)
        {
            gr = Mathf.Max(gr, held);
            t = Mathf.Max(t, held * 0.9f);
            th = Mathf.Max(th, held * 0.7f);
        }
        // A cup, or a toy only partly gripped: the fingers stand exactly there.
        float exact = cupGrip;
        if (!(exact > 0f) && toyGrip < 1f)
            exact = toyGrip;
        if (exact > 0f)
        {
            gr = exact;
            t = exact * 0.9f;
            th = exact * 0.7f;
        }
        // A toy twirled on the index finger.
        if (toyTwirl > 0f)
        {
            t = Mathf.Max(t, toyTwirl);
            gr = Mathf.Min(gr, 1f - toyTwirl);
            th = Mathf.Min(th, 1f - toyTwirl);
        }
        float dt = Time.deltaTime;
        Apply(_index, t, fingerCurl, dt, fingerJointWeights);
        Apply(_thumb, th, thumbCurl, dt, thumbJointWeights);
        if (_grip != null)
        {
            for (int i = 0; i < _grip.Length; i++)
                Apply(_grip[i], gr, fingerCurl, dt, fingerJointWeights);
        }
        HoldToy(dt);
    }

    // The fingers bent round a held shape: an item's (heldHold), else a gripped toy's (toyHold), eased in and out.
    private void HoldToy(float dt)
    {
        bool toy = toyHold != null && toyGrip > 0f && !(toyTwirl > 0f) && !(cupGrip > 0f);
        float target = 0f;
        if (toy || heldHold != null)
        {
            bool item = !toy;
            if (_thumbOut != Vector3.zero)
            {
                _round = item ? heldHold : toyHold;
                target = 1f;
                _share = item ? 1f : toyHoldShare;
            }
        }
        _held = Mathf.MoveTowards(_held, target, dt / 0.12f);
        if (_held > 0f && _round != null)
        {
            float w = Mathf.SmoothStep(0f, 1f, _held);
            Wrap(_index, 0, w, _share);
            Wrap(_thumb, 2, w, _share);
            if (_grip != null)
            {
                for (int i = 0; i < _grip.Length; i++)
                    Wrap(_grip[i], 1, w, _share);
            }
        }
    }

    // A finger's first three joints turned (w of the way) to the held shape's bend for them.
    private void Wrap(HandPoser.Curler c, int finger, float w, float share)
    {
        if (c == null || c.bones == null)
            return;
        for (int j = 0; j <= 2 && j < c.bones.Length; j++)
        {
            Transform b = c.bones[j];
            Quaternion now = b.localRotation;
            // RECOVERY: unsure — the build multiplies these with vector code; read as rest * bend.
            Quaternion bent = c.rest[j] * _round.Bend(finger, j, c.axis[j], _thumbOut, _thumbRoll, share);
            b.localRotation = Quaternion.Slerp(now, bent, w);
        }
    }

    private void Apply(HandPoser.Curler c, float target, float degrees, float dt, float[] weights)
    {
        if (c == null)
            return;
        float k = Mathf.Max(responsiveness, 0.01f);
        float o = Mathf.Clamp01(overshoot);
        float damp = 1f - o * 0.6f;
        // A long frame is cut to half the spring's time, so it can't blow up.
        dt = Mathf.Min(dt, 0.5f / k);
        if (float.IsNaN(c.value) || float.IsInfinity(c.value) || float.IsNaN(c.vel) || float.IsInfinity(c.vel))
        {
            c.value = 0f;
            c.vel = 0f;
        }
        c.vel += (k * k * (target - c.value) - k * (damp + damp) * c.vel) * dt;
        c.value = Mathf.Clamp(c.value + c.vel * dt, -0.25f, 1.25f);
        for (int i = 0; i < c.bones.Length; i++)
        {
            float w;
            if (weights == null || weights.Length == 0)
                w = i == 0 ? knuckleWeight : 1f;
            else
                w = weights[Mathf.Min(i, weights.Length - 1)];
            c.bones[i].localRotation = c.rest[i] * Quaternion.AngleAxis(w * degrees * c.value, c.axis[i]);
        }
    }

    // What the buttons say now (trigger, grip, thumb).
    public void ReadNow(out float trigger, out float grip, out float thumbPress)
    {
        ReadInput(out trigger, out grip, out thumbPress);
    }

    private void ReadInput(out float trigger, out float grip, out float thumbPress)
    {
        thumbPress = 0f;
        grip = 0f;
        trigger = 0f;
        if (GillaSticks.AnyController(node))
        {
            trigger = GillaSticks.Trigger(node);
            grip = GillaSticks.Grip(node);
            bool pressed = GillaSticks.Button(node, CommonUsages.primaryButton, "primaryButton") | GillaSticks.Button(node, CommonUsages.secondaryButton, "secondaryButton");
            thumbPress = pressed ? 1f : 0f;
            return;
        }
        if (!desktopFallback)
            return;
        if (GillaFreecam.On)
            return;
        Mouse mouse = Mouse.current;
        if (mouse != null)
        {
            trigger = mouse.leftButton.isPressed ? 1f : 0f;
            grip = mouse.rightButton.isPressed ? 1f : 0f;
        }
        Keyboard kb = Keyboard.current;
        if (kb == null)
            return;
        if (!kb.spaceKey.isPressed)
            return;
        thumbPress = 1f;
    }
}
