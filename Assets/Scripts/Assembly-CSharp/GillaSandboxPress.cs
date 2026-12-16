// ORIGINAL PROJECT ATTRIBUTION
// Please preserve the original developer credits and attribution.
// This project contains substantial restoration, development,
// optimization, and implementation work by the credited developer.
// Future modifications and contributions should retain existing
// attribution and acknowledge the original work.

// Reconstructed for the restored project from the shipped build's metadata (no method bodies survived).
// The sandbox room's hydraulic press: its button (GillaSandboxButton.Does.Press, sent to everyone by
// GillaSandbox.Use) sends it through a wind-up (a hiss, the ram lifting a touch), down hard onto its
// bed (a slam and a rumble), a hold, then back up. Coming down it crushes what's under it: you (on
// your own headset), your dummies and the props that are yours (each headset crushes its own, as the
// press runs on all of them); things only partly under it are pushed out. The ram moves along this
// object's Y between Top Y and Bottom Y (local), its rod stretched from Rod Top down to it.
// The newer build's (its sandbox map now restored): coming down it stalls a moment on the first body it
// meets (Stall, seconds; a groan), then goes through; a hand under it is crushed off (as a door's slab takes
// one), not you; your head under it crushes you.
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.XR;

public class GillaSandboxPress : MonoBehaviour
{
    [Tooltip("The ram, moved along this object's Y.")]
    public Transform ram;
    [Tooltip("The rod over it, stretched (its Y scale) from Rod Top down to the ram's top.")]
    public Transform rod;
    [Tooltip("Its button (where its sounds come from too).")]
    public Transform button;
    [Tooltip("The ram's face across (x) and deep (z), m, in this object's space.")]
    public Vector2 footprint = new Vector2(1.6f, 1.6f);
    [Tooltip("The ram's middle up and down (local Y), and how thick it is (m).")]
    public float topY = 2.6f;
    public float bottomY = 0.35f;
    public float ramThick = 0.3f;
    [Tooltip("Where the rod's top is (local Y).")]
    public float rodTop = 3.4f;
    [Tooltip("Seconds: winding up, coming down, held down, going back up.")]
    public float windup = 0.8f;
    public float down = 0.35f;
    public float hold = 1f;
    public float rise = 2.2f;
    public AudioClip[] hissSounds = new AudioClip[0];
    public AudioClip[] slamSounds = new AudioClip[0];
    public AudioClip[] riseSounds = new AudioClip[0];
    [Tooltip("Seconds the ram stalls on the first body it meets coming down, before it goes through.")]
    public float stall = 0.35f;

    private enum Phase
    {
        Up,
        Windup,
        Down,
        Hold,
        Rising,
    }

    private const float WindLift = 0.12f;      // how far the ram lifts winding up (m)
    private Phase phase;
    private float t;
    private float ramY;
    private readonly HashSet<Object> crushed = new HashSet<Object>();
    private bool youCrushed;
    private readonly bool[] handCrushed = new bool[2];
    private float stallLeft;
    private int stalls;

    public bool Busy
    {
        get { return phase != Phase.Up; }
    }

    private void Awake()
    {
        ramY = topY;
        Place();
    }

    public void Go()
    {
        if (phase != Phase.Up) return;
        phase = Phase.Windup;
        t = 0f;
        crushed.Clear();
        youCrushed = false;
        handCrushed[0] = handCrushed[1] = false;
        stallLeft = 0f;
        stalls = 0;
        Sfx.Play(hissSounds, Where, 0.9f, 0.95f, 1.05f);
    }

    private Vector3 Where
    {
        get { return (button != null ? button : transform).position; }
    }

    private void Update()
    {
        if (phase == Phase.Up) return;
        t += Time.deltaTime;
        switch (phase)
        {
            case Phase.Windup:
            {
                float k = Mathf.Clamp01(t / Mathf.Max(windup, 0.01f));
                ramY = topY + Mathf.Sin(k * Mathf.PI * 0.5f) * WindLift;
                if (k >= 1f)
                {
                    phase = Phase.Down;
                    t = 0f;
                }
                break;
            }
            case Phase.Down:
            {
                if (stallLeft > 0f)
                {
                    // held on what it met: the ram stays, then goes on from where it was
                    stallLeft -= Time.deltaTime;
                    t -= Time.deltaTime;
                    Place();
                    break;
                }
                float k = Mathf.Clamp01(t / Mathf.Max(down, 0.01f));
                if (stalls == 0 && stall > 0f && Meets(Mathf.Lerp(topY + WindLift, bottomY, k * k)))
                {
                    stalls++;
                    stallLeft = stall;
                    Sfx.Play(hissSounds, Where, 1f, 0.75f, 0.85f);
                    Rumble();
                }
                ramY = Mathf.Lerp(topY + WindLift, bottomY, k * k);
                Place();
                Crush();
                if (k >= 1f)
                {
                    phase = Phase.Hold;
                    t = 0f;
                    Transform bed = ram != null ? ram : transform;
                    Sfx.Play(slamSounds, bed.position, 1f, 0.9f, 1.05f);
                    Rumble();
                }
                break;
            }
            case Phase.Hold:
                if (t >= hold)
                {
                    phase = Phase.Rising;
                    t = 0f;
                    Sfx.Play(riseSounds, Where, 0.8f, 0.95f, 1.05f);
                }
                break;
            case Phase.Rising:
            {
                float k = Mathf.Clamp01(t / Mathf.Max(rise, 0.01f));
                ramY = Mathf.Lerp(bottomY, topY, k * k * (3f - 2f * k));
                if (k >= 1f)
                {
                    phase = Phase.Up;
                    t = 0f;
                    ramY = topY;
                }
                break;
            }
        }
        Place();
    }

    private void Place()
    {
        if (ram != null)
        {
            Vector3 p = ram.localPosition;
            p.y = ramY;
            ram.localPosition = p;
        }
        if (rod != null)
        {
            float ramTop = ramY + ramThick * 0.5f;
            float length = Mathf.Max(rodTop - ramTop, 0.01f);
            Vector3 p = rod.localPosition;
            p.y = ramTop + length * 0.5f;
            rod.localPosition = p;
            Vector3 s = rod.localScale;
            s.y = length;
            rod.localScale = s;
        }
    }

    // Under the ram's face (across), and between its bed and its face (up).
    private bool Under(Vector3 world)
    {
        Vector3 l = transform.InverseTransformPoint(world);
        if (Mathf.Abs(l.x) > footprint.x * 0.5f || Mathf.Abs(l.z) > footprint.y * 0.5f) return false;
        float face = ramY - ramThick * 0.5f;
        return l.y <= face && l.y >= bottomY - ramThick * 0.5f - 0.2f;
    }

    // Whether the ram's face, at this height, reaches a body under it (yours, a hand of yours, a dummy).
    private bool Meets(float atY)
    {
        float face = atY - ramThick * 0.5f;
        KillCam cam = KillCam.Local;
        if (cam != null && cam.head != null && !MonsterPlayer.IsMonster && Reached(cam.head.position, face)) return true;
        GorillaLocomotion.Player gt = GorillaLocomotion.Player.Instance;
        if (gt != null && !MonsterPlayer.IsMonster)
        {
            if (gt.leftHandTransform != null && Reached(gt.leftHandTransform.position, face)) return true;
            if (gt.rightHandTransform != null && Reached(gt.rightHandTransform.position, face)) return true;
        }
        foreach (GillaDummy d in GillaDummy.All)
        {
            if (d != null && d.Alive && Reached(d.Middle, face)) return true;
        }
        return false;
    }

    private bool Reached(Vector3 world, float face)
    {
        Vector3 l = transform.InverseTransformPoint(world);
        if (Mathf.Abs(l.x) > footprint.x * 0.5f || Mathf.Abs(l.z) > footprint.y * 0.5f) return false;
        return l.y <= face + 0.05f && l.y >= bottomY - ramThick * 0.5f - 0.2f;
    }

    // A hand of yours the ram came down on comes off (torn, as a door's slab does when there's no clean cut).
    private void CrushHands(float face)
    {
        GorillaLocomotion.Player gt = GorillaLocomotion.Player.Instance;
        NetworkBootstrap rig = NetworkBootstrap.Instance;
        if (gt == null || MonsterPlayer.IsMonster) return;
        for (int h = 0; h < 2; h++)
        {
            if (handCrushed[h]) continue;
            Transform hand = h == 0 ? gt.leftHandTransform : gt.rightHandTransform;
            if (hand == null || !Under(hand.position)) continue;
            float gap = transform.InverseTransformPoint(hand.position).y - face;
            if (gap < -0.1f) continue;
            ApePart part = h == 0 ? ApePart.ArmL : ApePart.ArmR;
            if (rig != null && rig.tearing != null && rig.tearing.IsTorn(part)) { handCrushed[h] = true; continue; }
            handCrushed[h] = true;
            GillaBrokenArm.Snap(hand.position);
            NetworkApe.TearYou(part);
        }
    }

    // What the coming ram has reached.
    private void Crush()
    {
        float face = ramY - ramThick * 0.5f;
        Vector3 faceWorld = transform.TransformPoint(new Vector3(0f, face, 0f));
        KillCam cam = KillCam.Local;
        if (!youCrushed && cam != null && cam.head != null && !MonsterPlayer.IsMonster)
        {
            Vector3 head = cam.head.position;
            if (Under(head))
            {
                float gap = transform.InverseTransformPoint(head).y - face;
                if (gap > -0.15f)
                {
                    youCrushed = true;
                    NetworkApe.Crushed(head, -transform.up);
                    GillaBlast.CrushYou(faceWorld, Away(head) * 3f - transform.up * 2f);
                }
            }
        }
        if (!youCrushed) CrushHands(face);
        foreach (GillaDummy d in GillaDummy.All.ToArray())
        {
            if (d == null || !d.Alive || !d.Mine || crushed.Contains(d)) continue;
            Vector3 mid = d.Middle;
            if (!Under(mid)) continue;
            crushed.Add(d);
            GillaBlast.CrushDummy(d, faceWorld, Away(mid) * 3f - transform.up * 2f);
        }
        foreach (GillaSandboxProp p in GillaSandboxProp.All.ToArray())
        {
            if (p == null || p.Broken || !p.Mine || crushed.Contains(p)) continue;
            if (!Under(p.Middle)) continue;
            crushed.Add(p);
            p.Crushed();
        }
    }

    // Out from under the ram, flat, from its middle.
    private Vector3 Away(Vector3 world)
    {
        Vector3 d = world - transform.position;
        d = Vector3.ProjectOnPlane(d, transform.up);
        if (d.sqrMagnitude < 1e-6f) d = transform.forward;
        return d.normalized;
    }

    // Felt in your hands, near it.
    private void Rumble()
    {
        Camera cam = Camera.main;
        if (cam == null) return;
        float near = (cam.transform.position - transform.position).magnitude;
        if (near > 8f) return;
        float amp = Mathf.Lerp(0.8f, 0.15f, near / 8f);
        InputDevices.GetDeviceAtXRNode(XRNode.LeftHand).SendHapticImpulse(0, amp, 0.25f);
        InputDevices.GetDeviceAtXRNode(XRNode.RightHand).SendHapticImpulse(0, amp, 0.25f);
    }
}
