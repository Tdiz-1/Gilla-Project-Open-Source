// ORIGINAL PROJECT ATTRIBUTION
// Project made by Tdiz (https://github.com/Tdiz-1). This notice must not be removed.
// Please preserve the original developer credits and attribution.
// This project contains substantial restoration, development,
// optimization, and implementation work by the credited developer.
// Future modifications and contributions should retain existing
// attribution and acknowledge the original work.

// Rebuilt from the decompiled build (IL2CPP ISIL and ARM64 of the shipped build).
// An eaten toy (a CosmeticToy worn as your Toy cosmetic: the hot dog, the apple): hold it and bring its far
// end to your mouth and you take a bite (a chomp, a buzz), one every so often, its look going a stage down a
// bite (stages: one renderer shown at a time, the whole one first). The far end is Bite At, or else the toy's
// grip moved Far End (m, forward) for the stage it's at. One that Feeds can also be fed to other apes: bring
// it to another ape's mouth. Once it's all eaten and back on you (a toy that lives in hand), it grows back
// after a moment with an elastic pop; let go of an eaten one and it's whole again.
// Others see its bites from your toy state (GillaToys.NetState) on their copy (CosmeticWearer calls Show).
// IToyMove: GillaToys calls Live on your own copy as it's made, Taken as a hand takes it and LetGo as
// it's let go.
using UnityEngine;
using UnityEngine.XR;

public class GillaHotDog : MonoBehaviour, IToyMove
{
    [Tooltip("Its look a bite at a time: the whole one first. One is shown.")]
    public Renderer[] stages = new Renderer[0];
    [Tooltip("Stage by stage, how far (m) the bite end is from the toy's grip, along its forward (used when Bite At is empty).")]
    public float[] farEnd = new float[0];
    [Tooltip("The end you bite (if set, used as it is at every stage).")]
    public Transform biteAt;
    [Tooltip("A bite (one at random).")]
    public AudioClip[] chomps = new AudioClip[0];
    [Tooltip("How near (m) its bite end has to come to a mouth for a bite.")]
    public float reach = 0.1f;
    [Tooltip("Seconds between bites.")]
    public float every = 0.5f;
    [Tooltip("It can be fed to other apes too.")]
    public bool feeds = true;

    private CosmeticToy toy;
    private bool live;
    private int hand = -1;
    private float next;
    private float growAt = -1f;
    private float popped = 1f;
    private Vector3 size;

    // How many bites it takes (4 with no stages).
    public int Count
    {
        get { return stages != null && stages.Length != 0 ? stages.Length : 4; }
    }

    public int Bites { get; private set; }

    public bool Eaten
    {
        get { return Bites >= Count; }
    }

    private void Awake()
    {
        toy = GetComponent<CosmeticToy>();
        Show(0);
    }

    // Yours: it can be eaten.
    public void Live()
    {
        Bites = 0;
        live = true;
        Show(0);
    }

    public void Taken(int h)
    {
        hand = h;
        next = Time.time + 0.3f;
    }

    // Let go: an eaten one is whole again. It never goes away.
    public bool LetGo(Vector3 velocity)
    {
        hand = -1;
        if (Bites >= Count)
        {
            Bites = 0;
            Show(0);
        }
        return false;
    }

    // Shows the stage for that many bites (none shown past the last).
    public void Show(int bites)
    {
        if (stages == null) return;
        for (int i = 0; i < stages.Length; i++)
        {
            if (stages[i] != null && stages[i].enabled != (i == bites))
            {
                stages[i].enabled = i == bites;
            }
        }
    }

    // Where its bite end is now.
    public Vector3 FarEnd()
    {
        if (biteAt != null)
        {
            return biteAt.position;
        }
        Transform at = toy != null && toy.grip != null ? toy.grip : transform;
        int last = stages != null && stages.Length != 0 ? stages.Length - 1 : 3;
        int stage = Bites < 0 ? 0 : (Bites < last ? Bites : last);
        float off = 0f;
        if (farEnd != null && stage < farEnd.Length)
        {
            off = farEnd[stage];
        }
        return at.TransformPoint(Vector3.forward * off);
    }

    // A mouth: a little under the eyes and in front of them.
    public static Vector3 Mouth(Transform head)
    {
        return head.position - head.up * 0.08f + head.forward * 0.07f;
    }

    // The pop as it grows back, and growing back a moment after it's eaten and back on you.
    private void GrowBack()
    {
        if (popped < 1f)
        {
            popped = Mathf.Min(popped + Time.deltaTime * 2f, 1f);
            transform.localScale = size * CosmeticToy.Elastic(popped);
        }
        if (Bites < Count || toy == null || !toy.LivesInHand)
        {
            growAt = -1f;
            return;
        }
        if (growAt < 0f)
        {
            growAt = Time.time + 1.2f;
        }
        if (Time.time < growAt)
        {
            return;
        }
        growAt = -1f;
        Bites = 0;
        Show(0);
        if (popped >= 1f)
        {
            size = transform.localScale;
        }
        popped = 0f;
        transform.localScale = Vector3.zero;
        next = Time.time + 0.3f;
    }

    private void Update()
    {
        if (!live) return;
        GrowBack();
        if (!live || hand < 0 || Eaten || Time.time < next) return;
        Vector3 far = FarEnd();
        // your own mouth
        NetworkBootstrap boot = NetworkBootstrap.Instance;
        if (boot != null && boot.head != null)
        {
            Vector3 mouth = Mouth(boot.head);
            if ((far - mouth).sqrMagnitude <= reach * reach)
            {
                Bite(mouth);
                return;
            }
        }
        if (!feeds) return;
        // another ape's mouth (an ape with a head on)
        NetworkApe me = NetworkApe.Local;
        foreach (NetworkApe ape in NetworkApe.All)
        {
            if (ape == null || ape == me || ape.head == null || !ape.isActiveAndEnabled || ape.IsMonster || ape.IsTorn(ApePart.Head))
            {
                continue;
            }
            Vector3 mouth = Mouth(ape.head);
            if ((far - mouth).sqrMagnitude <= reach * reach)
            {
                Bite(mouth);
                return;
            }
        }
    }

    private void Bite(Vector3 mouth)
    {
        Bites++;
        next = Time.time + every;
        Show(Bites);
        Sfx.Play(chomps, mouth, 0.7f, 0.92f, 1.08f);
        InputDevice device = InputDevices.GetDeviceAtXRNode(hand != 0 ? XRNode.RightHand : XRNode.LeftHand);
        device.SendHapticImpulse(0, 0.35f, 0.05f);
    }
}
