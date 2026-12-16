// ORIGINAL PROJECT ATTRIBUTION
// Please preserve the original developer credits and attribution.
// This project contains substantial restoration, development,
// optimization, and implementation work by the credited developer.
// Future modifications and contributions should retain existing
// attribution and acknowledge the original work.

// Reconstructed for the restored project from the shipped build's metadata (no method bodies survived).
// One of the sandbox room's buttons (GillaSandbox): pushed by a hand (or clicked at the desk) like the
// mode buttons (GillaModeButton), it does what it's for: turns you into a monster (Be: Monster, by its
// number in the monster catalog), drops you a dummy on its pad (Dummy), takes your dummies away (Clear),
// drops a prop of Kind on its pad (Prop), clears the extra props (ClearProps), or brings the press down
// (Press). Its lamp shows whether it can be pushed. The shipped build had no MonoScript for it in its
// scenes: the sandbox came with content this project doesn't have.
using GorillaLocomotion;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.XR;

[RequireComponent(typeof(BoxCollider))]
public class GillaSandboxButton : MonoBehaviour
{
    public enum Does
    {
        Be,
        Dummy,
        Clear,
        Prop,
        ClearProps,
        Press,
    }

    public Does does;
    [Tooltip("Be: the monster you turn into, by its number in the monster catalog (0: back to an ape).")]
    public int monster;
    [Tooltip("Prop: the kind of prop it drops (GillaSpawnables.SandboxProp).")]
    public string kind = "";
    [Tooltip("Dummy, Prop: where it drops them, and how far round it (m).")]
    public Transform pad;
    public float padRadius = 0.8f;
    [Tooltip("The cap, which goes in (along this object's -Z) while it's pushed.")]
    public Transform cap;
    [Tooltip("A lamp by it that shows whether it can be pushed (readyColour) or was just pushed (busyColour); with none, the cap does.")]
    public Renderer lamp;
    [Tooltip("How far in front of the cap (m) a hand still pushes it.")]
    public float reach = 0.05f;
    [Tooltip("How far the cap goes in, metres.")]
    public float travel = 0.01f;
    public Color readyColour = new Color(1.8f, 1.75f, 1.6f, 1f);
    [Tooltip("For a moment after it's pushed (and while the press is going).")]
    public Color busyColour = new Color(2.2f, 0.16f, 0.1f, 1f);
    [Tooltip("Played as it's pushed (one of them).")]
    public AudioClip[] clickSounds = new AudioClip[0];

    private const float Again = 1f;
    private static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");
    private BoxCollider box;
    private Renderer shows;
    private MaterialPropertyBlock block;
    private Vector3 capRest;
    private bool touching;
    private int shown = -1;
    private float nextPush;
    private float depth;

    private void Awake()
    {
        box = GetComponent<BoxCollider>();
        shows = lamp != null ? lamp : (cap != null ? cap.GetComponent<Renderer>() : null);
        if (cap != null) capRest = cap.localPosition;
    }

    private bool Busy
    {
        get
        {
            if (Time.time < nextPush) return true;
            if (does == Does.Press)
            {
                GillaSandbox s = GillaSandbox.Current;
                return s != null && s.press != null && s.press.Busy;
            }
            return false;
        }
    }

    private void Update()
    {
        Player gt = Player.Instance;
        int hand = gt != null ? TouchingHand(gt) : -1;
        if (hand >= 0 && !touching && !Busy)
        {
            Push(hand);
        }
        touching = hand >= 0;

        if (!XRSettings.isDeviceActive && !GillaFreecam.On)
        {
            Mouse mouse = Mouse.current;
            Camera cam = Camera.main;
            if (mouse != null && mouse.leftButton.wasPressedThisFrame && cam != null)
            {
                Ray ray = cam.ScreenPointToRay(mouse.position.ReadValue());
                RaycastHit hit;
                if (Physics.Raycast(ray, out hit, 5f, 1 << gameObject.layer, QueryTriggerInteraction.Collide) && hit.collider == box)
                {
                    Click();
                }
            }
        }

        bool busy = Busy;
        Show(busy);
        if (cap == null) return;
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
        if (shows == null || shown == (busy ? 1 : 0)) return;
        shown = busy ? 1 : 0;
        if (block == null) block = new MaterialPropertyBlock();
        shows.GetPropertyBlock(block);
        block.SetColor(BaseColorId, busy ? busyColour : readyColour);
        shows.SetPropertyBlock(block);
    }

    private int TouchingHand(Player gt)
    {
        if (box == null) return -1;
        Vector3 center = box.center;
        Vector3 size = box.size;
        for (int i = 0; i < 2; i++)
        {
            Transform follower = i == 0 ? gt.leftHandFollower : gt.rightHandFollower;
            if (follower == null) continue;
            Vector3 local = transform.InverseTransformPoint(follower.position);
            float dz = local.z - center.z;
            if (size.x * 0.5f < Mathf.Abs(local.x - center.x) || size.y * 0.5f < Mathf.Abs(local.y - center.y) || dz < -(size.z * 0.5f)) continue;
            float limit = size.z * 0.5f + reach / Mathf.Max(transform.lossyScale.z, 1e-4f);
            if (dz > limit) continue;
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
        Transform drop = pad != null ? pad : transform;
        switch (does)
        {
            case Does.Be:
                GillaSandbox.Be(monster, transform.position);
                break;
            case Does.Dummy:
                GillaSandbox.SpawnDummy(drop, padRadius);
                break;
            case Does.Clear:
                GillaSandbox.ClearMine();
                break;
            case Does.Prop:
                GillaSandbox.SpawnProp(kind, drop);
                break;
            case Does.ClearProps:
                GillaSandbox.Use((byte)Does.ClearProps);
                break;
            case Does.Press:
                GillaSandbox.Use((byte)Does.Press);
                break;
        }
    }
}
