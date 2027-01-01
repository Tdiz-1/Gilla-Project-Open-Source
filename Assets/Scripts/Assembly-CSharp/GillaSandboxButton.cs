// ORIGINAL PROJECT ATTRIBUTION
// Project made by Tdiz (https://github.com/Tdiz-1). This notice must not be removed.
// Please preserve the original developer credits and attribution.
// This project contains substantial restoration, development,
// optimization, and implementation work by the credited developer.
// Future modifications and contributions should retain existing
// attribution and acknowledge the original work.

// Rebuilt from the decompiled build (IL2CPP / ISIL + ARM64).
// One of the sandbox room's buttons (GillaSandbox): pushed by a hand (a monster's hands reach twice as
// far; a resting one-arm hand doesn't push) or clicked at the desk, it does what it's for: turns you into
// a monster (Be, by its number in the monster catalog), drops you a dummy on its pad (Dummy), takes your
// dummies away (Clear), drops a prop of `kind` on its pad (Prop), brings the press down (Press) or starts
// its machine (Machine: the saw, fan, cannon, train, wrecker, tank, mines, spikes...). Its lamp shows
// whether it can be pushed: busy for 0.6 s after a push, and while its machine runs.
using GorillaLocomotion;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.XR;

[RequireComponent(typeof(BoxCollider))]
public class GillaSandboxButton : MonoBehaviour
{
    public enum Does
    {
        Be = 0,
        Dummy = 1,
        Clear = 2,
        Prop = 3,
        ClearProps = 4,
        Press = 5,
        Machine = 6
    }

    public Does does;
    [Tooltip("Be: the monster you turn into, by its number in the monster catalog (0: back to an ape).")]
    public int monster;
    [Tooltip("Prop: the kind of prop it drops (GillaSpawnables.SandboxProp).")]
    public string kind = "";
    [Tooltip("Machine: the sandbox machine it starts.")]
    public GillaSandboxMachine machine;
    [Tooltip("Dummy, Prop: where it drops them, and how far round it (m).")]
    public Transform pad;
    public float padRadius = 0.9f;
    [Tooltip("The cap, which goes in (along this object's -Z) while it's pushed.")]
    public Transform cap;
    [Tooltip("A lamp by it that shows whether it can be pushed (readyColour) or was just pushed (busyColour).")]
    public Renderer lamp;
    [Tooltip("How far in front of the cap (m) a hand still pushes it.")]
    public float reach = 0.06f;
    [Tooltip("How far the cap goes in, metres.")]
    public float travel = 0.01f;
    public Color readyColour = new Color(1.8f, 1.75f, 1.6f, 1f);
    [Tooltip("For a moment after it's pushed (and while its machine runs).")]
    public Color busyColour = new Color(2.2f, 0.16f, 0.1f, 1f);
    [Tooltip("Played as it's pushed (one of them).")]
    public AudioClip[] clickSounds = new AudioClip[0];

    private const float Again = 0.6f;          // s before it can be pushed again
    private const byte PressCode = 1;          // GillaSandbox.Used: the press
    private static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");
    private BoxCollider box;
    private MaterialPropertyBlock block;
    private Vector3 capRest;
    private bool touching;
    private int shown = -1;
    private float nextPush;
    private float depth;

    private bool Busy
    {
        get { return Time.time < nextPush; }
    }

    private void Awake()
    {
        box = GetComponent<BoxCollider>();
        if (cap != null) capRest = cap.localPosition;
        // RECOVERY: not in build — Main.unity's 8 machine buttons were exported without their `machine`
        // link (the old class had no such field), so a Machine button finds the machine it sits under
        // (e.g. SandboxFit/Saw/Post/Button SAW). Remove once the links are set in the scene.
        if (does == Does.Machine && machine == null) machine = GetComponentInParent<GillaSandboxMachine>();
    }

    private void Update()
    {
        Player gt = Player.Instance;
        if (gt != null)
        {
            int hand = TouchingHand(gt);
            if (hand >= 0 && !touching && !Busy) Push(hand);
            touching = hand >= 0;
        }

        if (!XRSettings.isDeviceActive && !GillaFreecam.On)
        {
            Mouse mouse = Mouse.current;
            if (mouse != null && mouse.leftButton.wasPressedThisFrame && Camera.main != null)
            {
                Ray ray = Camera.main.ScreenPointToRay(mouse.position.ReadValue());
                RaycastHit hit;
                if (Physics.Raycast(ray, out hit, 5f, 1 << gameObject.layer, QueryTriggerInteraction.Collide) && hit.collider == box && !Busy)
                {
                    Push(-1);
                }
            }
        }

        bool busy = Busy || (machine != null && machine.Busy);
        Show(busy);
        if (cap == null) return;
        // In while touched, and for a moment after a push.
        float target = touching || Time.time < nextPush - Again + 0.2f ? travel : 0f;
        float step = Time.deltaTime * travel / 0.05f;
        depth = Mathf.Abs(target - depth) <= step ? target : depth + (target > depth ? step : -step);
        Vector3 offset = -(transform.forward * depth);
        if (cap.parent != null) offset = cap.parent.InverseTransformVector(offset);
        cap.localPosition = capRest + offset;
    }

    public void Click()
    {
        if (Busy) return;
        Push(-1);
    }

    private void Show(bool busy)
    {
        if (shown == (busy ? 1 : 0)) return;
        if (lamp == null) return;
        shown = busy ? 1 : 0;
        if (block == null) block = new MaterialPropertyBlock();
        lamp.GetPropertyBlock(block);
        block.SetColor(BaseColorId, busy ? busyColour : readyColour);
        lamp.SetPropertyBlock(block);
    }

    // Which hand (0 left, 1 right) is pushing it: in its box's face, up to `reach` in front of it.
    private int TouchingHand(Player gt)
    {
        Vector3 center = box.center;
        Vector3 size = box.size;
        float far = reach * (MonsterPlayer.IsMonster ? 2f : 1f);
        float limit = size.z * 0.5f + far / Mathf.Max(transform.lossyScale.z, 0.001f);
        for (int i = 0; i < 2; i++)
        {
            Transform follower = i == 0 ? gt.leftHandFollower : gt.rightHandFollower;
            if (follower == null) continue;
            if (GillaOneArm.Resting(i)) continue;
            Vector3 local = transform.InverseTransformPoint(follower.position);
            float dz = local.z - center.z;
            if (Mathf.Abs(local.x - center.x) > size.x * 0.5f || Mathf.Abs(local.y - center.y) > size.y * 0.5f) continue;
            if (dz < -(size.z * 0.5f) || dz > limit) continue;
            return i;
        }
        return -1;
    }

    private void Push(int hand)
    {
        nextPush = Time.time + Again;
        Sfx.Play(clickSounds, transform.position, 0.8f, 0.95f, 1.05f);
        if (hand >= 0)
        {
            UnityEngine.XR.InputDevice device = InputDevices.GetDeviceAtXRNode(hand != 0 ? XRNode.RightHand : XRNode.LeftHand);
            device.SendHapticImpulse(0, 0.5f, 0.06f);
        }
        switch (does)
        {
            case Does.Be:
                GillaSandbox.Be(monster, transform.position);
                break;
            case Does.Dummy:
                if (pad != null) GillaSandbox.SpawnDummy(pad, padRadius);
                break;
            case Does.Clear:
                GillaSandbox.ClearMine();
                break;
            case Does.Prop:
                GillaSandbox.SpawnProp(kind, pad);
                break;
            case Does.Press:
                GillaSandbox.Use(PressCode);
                break;
            case Does.Machine:
                if (machine != null) GillaSandbox.Use(machine.Code);
                break;
            // ClearProps: the build's button does nothing for it.
        }
    }
}
