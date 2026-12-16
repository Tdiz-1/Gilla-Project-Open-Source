// ORIGINAL PROJECT ATTRIBUTION
// Please preserve the original developer credits and attribution.
// This project contains substantial restoration, development,
// optimization, and implementation work by the credited developer.
// Future modifications and contributions should retain existing
// attribution and acknowledge the original work.

// Reconstructed for the restored project from the shipped build's metadata (no method bodies survived).
// What the shipped build's GillaToys added: posing the toy a frame at a time (Pose: easing home,
// hopping between hands, the revolver's twirl while you hold its hand's trigger), your fingers round
// it (Hands: a fist round a held toy, the index finger out for a twirl; Fisted and Twirled say whose),
// and keeping it on your left forearm while your back's taken (KeepOnArm, Home).
using System;
using System.Reflection;
using UnityEngine;
using UnityEngine.XR;

public partial class GillaToys : MonoBehaviour
{
    // Desktop testing: twirl a held twirler as if its hand's trigger were held.
    public static bool TestTwirl;

    private HandPoser[] posers;
    private int fisted = -1;
    private int twirled = -1;
    private int twirlHand = -1;
    private float backCheckAt;


    // The hand making a fist round your toy (-1: none).
    public static int Fisted
    {
        get { return you != null ? you.fisted : -1; }
    }

    // The hand your toy's twirling on (-1: none).
    public static int Twirled
    {
        get { return you != null ? you.twirled : -1; }
    }

    // Where it rides on you: your left forearm while it's kept there, else your back.
    private Transform Home
    {
        get
        {
            if (toy != null && toy.onArm && forearm != null) return forearm;
            return spine;
        }
    }

    // Poses the toy for this frame; the hand it's twirling on, or -1.
    private int Pose()
    {
        Transform t = toy.transform;
        if (hand < 0)
        {
            twirlHand = -1;
            if (pop < 1f)
            {
                pop = Mathf.Min(pop + Time.deltaTime / 0.7f, 1f);
                t.localScale = Vector3.one * CosmeticToy.Elastic(pop);
            }
            if (home < 1f)
            {
                home = Mathf.Min(home + Time.deltaTime / 0.6f, 1f);
                float e = CosmeticToy.Elastic(home);
                t.localPosition = Vector3.LerpUnclamped(fromPos, restPos, e);
                t.localRotation = Quaternion.SlerpUnclamped(fromRot, rest, e);
            }
            return -1;
        }

        Transform handT = HandPose(hand);
        bool twirling = false;
        if (!toy.LivesInHand)
        {
            bool want = TwirlWanted(hand);
            twirlHand = want ? hand : -1;
            twirling = toy.Twirl(want, Time.deltaTime);
        }
        if (handT != null)
        {
            toy.PoseIn(handT, hand != 0 ? -1f : 1f);
        }
        if (hop < 1f)
        {
            float dt = Time.deltaTime;
            hop = Mathf.Min(hop + dt + dt, 1f);
            Vector3 target = t.position;
            float e = CosmeticToy.Elastic(hop);
            t.position = hopFrom + (target - hopFrom) * e;
        }
        return twirling ? hand : -1;
    }

    // The trigger of the hand that holds it (the index finger through the guard).
    private static bool TwirlWanted(int h)
    {
        if (TestTwirl) return true;
        if (!XRSettings.isDeviceActive) return false;
        InputDevice device = InputDevices.GetDeviceAtXRNode(NodeOf(h));
        float trigger;
        return device.isValid && device.TryGetFeatureValue(CommonUsages.trigger, out trigger) && trigger > 0.6f;
    }

    // Your fingers: a fist on `fist` (round the toy), the index finger out on `twirl` (-1: neither).
    private void Hands(int fist, int twirl)
    {
        if (fist == fisted && twirl == twirled) return;
        fisted = fist;
        twirled = twirl;
        if (posers == null || Array.Exists(posers, p => p == null))
        {
            posers = Array.FindAll(UnityEngine.Object.FindObjectsByType<HandPoser>(FindObjectsInactive.Include, FindObjectsSortMode.None), p => p != null && !p.remote);
        }
        for (int i = 0; i < posers.Length; i++)
        {
            HandPoser p = posers[i];
            int h = p.node == NodeOf(0) ? 0 : (p.node == NodeOf(1) ? 1 : -1);
            if (h < 0) continue;
            ToyPose(p, fist == h ? 1f : 0f, twirl == h ? 1f : 0f);
        }
    }

    private static XRNode NodeOf(int h)
    {
        return h != 0 ? XRNode.RightHand : XRNode.LeftHand;
    }

    // While your back's taken (a backpack on it) your toy rides on your left forearm, and back on your
    // back after; on the arm only while that arm's on. True while it's on the arm.
    private bool KeepOnArm()
    {
        if (backCheckAt <= Time.time)
        {
            backCheckAt = Time.time + 0.25f;
            covered = BackTaken();
        }
        bool armOn = forearm != null;
        NetworkBootstrap boot = NetworkBootstrap.Instance;
        if (armOn && boot != null && boot.tearing != null && boot.tearing.IsTorn(ApePart.ArmL))
        {
            armOn = false;
        }
        bool want = covered && armOn;
        if (toy.onArm != want)
        {
            toy.onArm = want;
            GoHome(true);
        }
        return toy.onArm;
    }

    // Your back's taken: a backpack's on it (GillaBackpack.WornByYou).
    private static bool BackTaken()
    {
        return GillaBackpack.WornByYou;
    }

    // The toy's grip and twirl on that hand's poser (HandPoser.toyGrip / toyTwirl).
    private static void ToyPose(HandPoser p, float grip, float twirl)
    {
        if (p == null) return;
        p.toyGrip = grip;
        p.toyTwirl = twirl;
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ForgetToys()
    {
        TestTwirl = false;
        you = null;
    }
}
