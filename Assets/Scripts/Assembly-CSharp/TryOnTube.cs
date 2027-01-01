// ORIGINAL PROJECT ATTRIBUTION
// Project made by Tdiz (https://github.com/Tdiz-1). This notice must not be removed.
// Please preserve the original developer credits and attribution.
// This project contains substantial restoration, development,
// optimization, and implementation work by the credited developer.
// Future modifications and contributions should retain existing
// attribution and acknowledge the original work.

// Rebuilt from the decompiled build (IL2CPP ISIL and its ARM64). TryOnTube: GILLA-LAB's try-on tube. A
// little ape in your colour floats and turns on a turntable inside it; turn it faster or the other way by
// running a fingertip round the yellow ring at its foot (a tick of haptics as it goes). A glow rises up the
// tube when something's bought (Flash). On the MONSTERS tab it shows a monster in the little ape's place
// (TryOnTube.Monster.cs).
using UnityEngine;
using UnityEngine.XR;

public partial class TryOnTube : MonoBehaviour
{
    [Tooltip("What spins: the little ape stands on it.")]
    public Transform turntable;
    [Tooltip("The little ape (a copy of the avatar): it wears what's being tried on.")]
    public CosmeticWearer ape;
    public ApeColor apeColour;
    [Tooltip("The yellow ring at the tube's foot, turned with a fingertip (about this object's up).")]
    public Transform ring;
    public float ringRadius = 0.32f;
    public Transform[] fingertips;
    [Tooltip("How fast it turns by itself (degrees a second).")]
    public float idleSpin = 18f;
    [Tooltip("A glow that rises up the tube when something's bought (Flash).")]
    public Renderer glow;
    [Tooltip("The little ape floats (user 11-04: \"make him like float, like have a little float animation\"): how high over the turntable (m), how far up and down it bobs (m), one bob every this many seconds, how far it rocks (degrees).")]
    public float hover = 0.06f;
    [Tooltip("The little ape floats (user 11-04: \"make him like float, like have a little float animation\"): how high over the turntable (m), how far up and down it bobs (m), one bob every this many seconds, how far it rocks (degrees).")]
    public float bob = 0.025f;
    [Tooltip("The little ape floats (user 11-04: \"make him like float, like have a little float animation\"): how high over the turntable (m), how far up and down it bobs (m), one bob every this many seconds, how far it rocks (degrees).")]
    public float bobTime = 2.6f;
    [Tooltip("The little ape floats (user 11-04: \"make him like float, like have a little float animation\"): how high over the turntable (m), how far up and down it bobs (m), one bob every this many seconds, how far it rocks (degrees).")]
    public float rock = 3f;
    private int finger = -1;
    private float lastAngle = float.NaN;
    private float spin;
    private float flash = -1f;
    private Vector3 apeRest;
    private Quaternion apeRestTurn;
    private static readonly int BaseColor = Shader.PropertyToID("_BaseColor");
    private MaterialPropertyBlock block;

    private void Start()
    {
        InYourColour();
        Rest();
    }

    // Where the little ape stands, taken once (before it starts floating).
    private void Rest()
    {
        if (rested || ape == null) return;
        apeRest = ape.transform.localPosition;
        apeRestTurn = ape.transform.localRotation;
        rested = true;
    }

    // The little ape in your fur colour (NetworkBootstrap's local colour).
    private void InYourColour()
    {
        NetworkBootstrap boot = NetworkBootstrap.Instance;
        if (apeColour != null && boot != null && boot.localColor != null)
        {
            if (apeColour.furColor != boot.localColor.furColor)
            {
                apeColour.SetColor(boot.localColor.furColor);
            }
        }
    }

    private void Update()
    {
        InYourColour();
        float dt = Time.deltaTime;
        bool touching;
        if (finger >= 0)
        {
            touching = Touching(0.02f) == finger;
            if (!touching) finger = -1;
        }
        else
        {
            finger = Touching(0f);
            touching = finger >= 0;
        }

        if (touching)
        {
            float angle = Angle(fingertips[finger].position);
            if (!float.IsNaN(lastAngle))
            {
                float delta = Mathf.DeltaAngle(lastAngle, angle);
                // the finger's speed, half-way there each frame
                spin += (delta / Mathf.Max(dt, 0.0001f) - spin) * 0.5f;
                Turn(delta);
                if (Mathf.Abs(delta) > 0.5f)
                {
                    InputDevice device = InputDevices.GetDeviceAtXRNode(finger != 0 ? XRNode.RightHand : XRNode.LeftHand);
                    device.SendHapticImpulse(0, 0.06f, 0.02f);
                }
            }
            lastAngle = angle;
        }
        else
        {
            lastAngle = float.NaN;
            spin += (idleSpin - spin) * Mathf.Clamp01(1f - Mathf.Exp(dt * -1.5f));
            Turn(dt * spin);
        }

        if (flash >= 0f)
        {
            Glow(dt);
        }
        Float();
    }

    // Whichever is on show (the monster, else the little ape) bobs over the turntable and rocks a little.
    private void Float()
    {
        if (ape == null) return;
        float phase = Time.time * (6.2831855f / Mathf.Max(bobTime, 0.1f));
        Vector3 lift = Vector3.up * (hover + Mathf.Sin(phase) * bob);
        Quaternion wobble = Quaternion.Euler(Mathf.Sin(phase - 1.2f) * rock, 0f, Mathf.Sin(phase * 0.5f) * (rock * 0.6f));
        if (monster != null)
        {
            monster.transform.SetLocalPositionAndRotation(monsterRest + lift, monsterRestTurn * wobble);
        }
        else
        {
            ape.transform.SetLocalPositionAndRotation(apeRest + lift, apeRestTurn * wobble);
        }
    }

    private void Turn(float degrees)
    {
        if (turntable != null)
        {
            turntable.Rotate(0f, degrees, 0f, Space.Self);
        }
        if (ring != null)
        {
            ring.Rotate(0f, degrees, 0f, Space.Self);
        }
    }

    public void TryOn(byte[] bySlot)
    {
        if (ape != null)
        {
            ape.Show(bySlot);
        }
    }

    public void Flash()
    {
        flash = 0f;
    }

    // The glow rises up the tube over 0.9 s, fading as it goes.
    private void Glow(float dt)
    {
        flash += dt / 0.9f;
        if (glow != null)
        {
            float t = Mathf.Clamp01(flash);
            glow.enabled = t < 1f;
            glow.transform.localPosition = new Vector3(0f, Mathf.Clamp01(t) * 1.4f + 0.55f, 0f);
            if (block == null)
            {
                block = new MaterialPropertyBlock();
            }
            float a = 1f - t;
            float v = a * 1.6f;
            block.SetColor(BaseColor, new Color(v, v, v, a));
            glow.SetPropertyBlock(block);
        }
        if (flash >= 1f)
        {
            flash = -1f;
        }
    }

    // Which fingertip is on the ring (within slack), or -1.
    private int Touching(float slack)
    {
        if (fingertips == null || ring == null) return -1;
        for (int i = 0; i < fingertips.Length; i++)
        {
            if (fingertips[i] == null) continue;
            Vector3 p = ring.parent.InverseTransformPoint(fingertips[i].position);
            Vector3 c = ring.localPosition;
            float dx = p.x - c.x;
            float dz = p.z - c.z;
            if (Mathf.Abs(Mathf.Sqrt(dx * dx + dz * dz) - ringRadius) < slack + 0.04f && Mathf.Abs(p.y - c.y) < slack + 0.05f)
            {
                return i;
            }
        }
        return -1;
    }

    // Round the ring (degrees, clockwise seen from above).
    private float Angle(Vector3 world)
    {
        Vector3 p = ring.parent.InverseTransformPoint(world);
        Vector3 c = ring.localPosition;
        return Mathf.Atan2(p.z - c.z, p.x - c.x) * -57.29578f;
    }
}
