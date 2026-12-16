// ORIGINAL PROJECT ATTRIBUTION
// Please preserve the original developer credits and attribution.
// This project contains substantial restoration, development,
// optimization, and implementation work by the credited developer.
// Future modifications and contributions should retain existing
// attribution and acknowledge the original work.

// Reconstructed for the restored project from the shipped build's metadata (no method bodies survived),
// updated to the newer build's layout (its apple toy, Cos_Apple, uses it).
// An eaten toy (a CosmeticToy worn as your Toy cosmetic: the hot dog, the apple): take it, bring its bite
// end to your mouth and you take a bite (a chomp, a buzz), one every so often, its look going down a stage a
// bite (stages: one renderer shown at a time, the whole one first, the last what's left once it's eaten).
// The bite end is Bite At, moved Far End (m, along Bite At's forward) for each stage as it's eaten away.
// One that Feeds grows back by itself a little after it's eaten (it pops back to whole in your hand or on
// you); one that doesn't is gone when you let it go, and GillaToys brings a fresh one back onto you.
// Others see its bites from your toy state (GillaToys.NetState) on their copy (CosmeticWearer calls Show).
// IToyMove: GillaToys calls Live on your own copy as it's made, Taken as a hand takes it and LetGo as
// it's let go.
using UnityEngine;
using UnityEngine.XR;

public class GillaHotDog : MonoBehaviour, IToyMove
{
    [Tooltip("Its look a bite at a time: the whole one first, the last what's left when it's eaten. One is shown.")]
    public Renderer[] stages = new Renderer[0];
    [Tooltip("Stage by stage, how far (m) the bite end is from Bite At, along its forward (none: Bite At itself).")]
    public float[] farEnd = new float[0];
    [Tooltip("The end you bite (moved by Far End as it's eaten).")]
    public Transform biteAt;
    [Tooltip("A bite (one at random).")]
    public AudioClip[] chomps = new AudioClip[0];
    [Tooltip("How near (m) its bite end has to come to your mouth for a bite.")]
    public float reach = 0.11f;
    [Tooltip("Seconds between bites.")]
    public float every = 0.7f;
    [Tooltip("It grows back by itself a little after it's eaten (the apple), not gone when let go.")]
    public bool feeds;

    private const float GrowBackAfter = 4f;
    private const float PopFor = 0.35f;

    private CosmeticToy toy;
    private bool live;
    private int hand = -1;
    private float next;
    private float growAt = -1f;
    private float popped = -1f;
    private Vector3 size = Vector3.one;

    // How many looks it has.
    public int Count
    {
        get { return stages != null ? stages.Length : 0; }
    }

    public int Bites { get; private set; }

    public bool Eaten
    {
        get { return Count > 1 && Bites >= Count - 1; }
    }

    private void Awake()
    {
        toy = GetComponent<CosmeticToy>();
        size = transform.localScale;
        Show(0);
    }

    // Yours: it can be eaten.
    public void Live()
    {
        live = true;
        hand = -1;
        Bites = 0;
        growAt = -1f;
        Show(0);
    }

    public void Taken(int h)
    {
        hand = h;
        next = Time.time + 0.25f;
    }

    // True when it goes away (eaten, and it doesn't grow back), false when it goes back onto you.
    public bool LetGo(Vector3 velocity)
    {
        hand = -1;
        return live && Eaten && !feeds;
    }

    public void Show(int bites)
    {
        if (stages == null || stages.Length == 0) return;
        int shown = Mathf.Clamp(bites, 0, stages.Length - 1);
        for (int i = 0; i < stages.Length; i++)
        {
            if (stages[i] != null && stages[i].enabled != (i == shown))
            {
                stages[i].enabled = i == shown;
            }
        }
    }

    // A fresh one (GillaToys, once an eaten one's back on you).
    internal void Refill()
    {
        Bites = 0;
        growAt = -1f;
        Show(0);
    }

    // Where its bite end is now.
    public Vector3 FarEnd()
    {
        Transform at = biteAt != null ? biteAt : transform;
        float off = 0f;
        if (farEnd != null && farEnd.Length > 0)
        {
            off = farEnd[Mathf.Clamp(Bites, 0, farEnd.Length - 1)];
        }
        return at.position + at.forward * off;
    }

    // Your mouth: a little under the eyes and in front of them (at your ape's size).
    public static Vector3 Mouth(Transform head)
    {
        if (head == null) return Vector3.zero;
        float s = Mathf.Max(MonsterPlayer.ApeSize, 0.01f);
        return head.position + head.rotation * new Vector3(0f, -0.07f, 0.06f) * s;
    }

    // Whole again, with a pop.
    private void GrowBack()
    {
        Bites = 0;
        growAt = -1f;
        popped = Time.time;
        Show(0);
    }

    private void Update()
    {
        if (popped >= 0f)
        {
            float k = Mathf.Clamp01((Time.time - popped) / PopFor);
            float s = k >= 1f ? 1f : 1f + Mathf.Sin(k * Mathf.PI) * 0.25f * (1f - k) - (1f - k) * 0.6f;
            transform.localScale = size * Mathf.Max(0.05f, s);
            if (k >= 1f) popped = -1f;
        }
        if (!live) return;
        if (Eaten)
        {
            if (feeds)
            {
                if (growAt < 0f) growAt = Time.time + GrowBackAfter;
                else if (Time.time >= growAt) GrowBack();
            }
            return;
        }
        if (hand < 0 || Time.time < next) return;
        Transform head = Head();
        if (head == null) return;
        Vector3 mouth = Mouth(head);
        float r = reach * Mathf.Max(MonsterPlayer.ApeSize, 0.01f);
        if ((FarEnd() - mouth).sqrMagnitude > r * r) return;
        Bite(mouth);
    }

    private void Bite(Vector3 mouth)
    {
        next = Time.time + every;
        Bites++;
        Show(Bites);
        Sfx.Play(chomps, mouth, 0.8f, 0.92f, 1.08f);
        if (hand >= 0 && hand < 2)
        {
            InputDevice device = InputDevices.GetDeviceAtXRNode(hand != 0 ? XRNode.RightHand : XRNode.LeftHand);
            device.SendHapticImpulse(0, 0.35f, 0.08f);
        }
    }

    private static Transform Head()
    {
        NetworkBootstrap boot = NetworkBootstrap.Instance;
        if (boot != null && boot.head != null) return boot.head;
        Camera cam = Camera.main;
        return cam != null ? cam.transform : null;
    }
}
