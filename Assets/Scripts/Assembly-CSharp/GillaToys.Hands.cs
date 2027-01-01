// ORIGINAL PROJECT ATTRIBUTION
// Project made by Tdiz (https://github.com/Tdiz-1). This notice must not be removed.
// Please preserve the original developer credits and attribution.
// This project contains substantial restoration, development,
// optimization, and implementation work by the credited developer.
// Future modifications and contributions should retain existing
// attribution and acknowledge the original work.

// Rebuilt from the decompiled build (IL2CPP ISIL and ARM64 of the shipped build).
// GillaToys a frame at a time: Pose makes the toy you have on (none as a monster), lets go of a held one
// while you're a monster or dead, keeps one that lives in your hand there (hidden while that hand's off,
// holds something else, or the revolver's in school), keeps a forearm toy hidden while your left hand's
// off, and poses it: in your hand (with a hop between hands and the revolver's twirl on your finger while
// its trigger's held, a buzz as it lands back in the grip), else easing home with a pop. Hands sets your
// hands' posers: a fist round the toy, its hold, the index finger out for a twirl.
using System;
using UnityEngine;
using UnityEngine.XR;

public partial class GillaToys : MonoBehaviour
{
    // Desktop testing: twirl a held revolver as if its hand's trigger were held.
    public static bool TestTwirl;

    private HandPoser[] posers = new HandPoser[0];
    private int fisted = -1;
    private int twirled = -1;
    private int twirlHand = -1;
    private ToyHold held;
    private float curled = 1f;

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

    // Where it rides on you: your left forearm for a toy kept on the arm, else your back.
    private Transform Home
    {
        get
        {
            if (toy != null && toy.onArm) return forearm;
            return spine;
        }
    }

    // Poses the toy for this frame; the hand gripping it (a fist), or -1.
    private int Pose()
    {
        byte id = MonsterPlayer.IsMonster ? (byte)0 : Cosmetics.In(CosmeticSlot.Toy);
        if (shown != id)
        {
            Make(id);
        }
        if (toy == null) return -1;

        // As a monster or while the kill cam's on, a held toy's let go (one living in your hand stays).
        bool stopped = false;
        if (MonsterPlayer.IsMonster || (KillCam.Local != null && KillCam.Local.Busy))
        {
            if (hand >= 0 && !toy.LivesInHand)
            {
                Release(hand, Vector3.zero);
            }
            stopped = true;
        }

        Transform t = toy.transform;
        if (away) return -1;
        if (toy.LivesInHand && !KeepMonkey()) return -1;
        if (toy.onArm && hand < 0 && !KeepOnArm()) return -1;

        if (hand < 0)
        {
            // at home: the pop as it comes back, and easing into place
            if (pop < 1f)
            {
                pop = Mathf.Min(pop + Time.deltaTime / 0.7f, 1f);
                t.localScale = Vector3.one * CosmeticToy.Elastic(pop);
            }
            if (home < 1f)
            {
                home = Mathf.Min(home + Time.deltaTime / 0.6f, 1f);
                float e = CosmeticToy.Elastic(home);
                t.localPosition = fromPos + (Vector3.zero - fromPos) * e;
                t.localRotation = Quaternion.SlerpUnclamped(fromRot, rest, e);
            }
            return -1;
        }

        Transform handT = HandPose(hand);
        if (handT != null)
        {
            toy.PoseIn(handT, hand == 0 ? 1f : -1f);
        }
        if (hop < 1f)
        {
            hop = Mathf.Min(hop + Time.deltaTime + Time.deltaTime, 1f);
            Vector3 to = t.position;
            t.position = hopFrom + (to - hopFrom) * CosmeticToy.Elastic(hop);
        }
        XRNode node = NodeOf(hand);
        if (toy.kind == ToyKind.Revolver)
        {
            // the twirl, after it's posed in the hand; Twirl is true on the frame it's caught in the grip
            bool want = false;
            if (!stopped && hop >= 1f)
            {
                want = GillaSticks.Trigger(node) > 0.5f || TestTwirl;
            }
            if (toy.Twirl(want, Time.deltaTime))
            {
                InputDevice device = InputDevices.GetDeviceAtXRNode(node);
                device.SendHapticImpulse(0, 0.35f, 0.04f);
            }
        }
        if (handT != null && toy.kind == ToyKind.Revolver && toy.Twirling)
        {
            twirlHand = hand;
        }
        if (handT != null && toy.Gripped)
        {
            return hand;
        }
        return -1;
    }

    // Your hands' posers: a fist on `fist` (round the toy, as it's held), the index finger out on `twirl`.
    private void Hands(int fist, int twirl)
    {
        float curl = toy != null ? toy.GripCurl : 1f;
        ToyHold hold = toy != null ? toy.Hold : null;
        if (fisted == fist && twirled == twirl && curled == curl && held == hold) return;
        held = hold;
        curled = curl;
        fisted = fist;
        twirled = twirl;
        // Only clearing both hands keeps the posers found before (unless one's gone).
        if (fist >= 0 || twirl >= 0 || posers == null || posers.Length == 0 || Array.Exists(posers, p => p == null))
        {
            posers = Array.FindAll(UnityEngine.Object.FindObjectsByType<HandPoser>(FindObjectsSortMode.None), p => !p.remote);
        }
        XRNode fistNode = NodeOf(fist);
        XRNode twirlNode = NodeOf(twirl);
        for (int i = 0; i < posers.Length; i++)
        {
            HandPoser p = posers[i];
            if (p == null) continue;
            float grip = fist >= 0 && p.node == fistNode ? curl : 0f;
            p.toyGrip = grip;
            p.toyHold = grip > 0f ? hold : null;
            p.toyHoldShare = toy != null ? toy.HoldShare : 1f;
            p.toyTwirl = twirl >= 0 && p.node == twirlNode ? 1f : 0f;
        }
    }

    private static XRNode NodeOf(int h)
    {
        return h != 0 ? XRNode.RightHand : XRNode.LeftHand;
    }

    // A toy that lives in your hand: it moves to the other hand if its hand's off, and is hidden while
    // that hand's off, holds something else (an item, the ban hammer in the right, a carried thing), or
    // it's the revolver in school (covered). True while it's shown.
    private bool KeepMonkey()
    {
        covered = false;
        if (gt == null || hand < 0) return true;
        if (Gone(hand) && !Gone(1 - hand))
        {
            hand = 1 - hand;
            hop = 1f;
        }
        bool cover;
        if (!Gone(hand) && (GillaHands.Holding(hand) != null || (hand == 1 && GillaBanHammer.NodeChain) || MonsterPlayer.Carrying(hand)))
        {
            cover = true;
        }
        else
        {
            cover = toy.kind == ToyKind.Revolver && InSchool();
        }
        covered = cover;
        bool hidden = Gone(hand) || covered;
        if (hidden == toy.gameObject.activeSelf)
        {
            toy.gameObject.SetActive(!hidden);
        }
        return !hidden;
    }

    // Your head's in the school (no revolver shown there).
    private bool InSchool()
    {
        Transform head = null;
        if (gt != null && gt.headCollider != null)
        {
            head = gt.headCollider.transform;
        }
        else if (Camera.main != null)
        {
            head = Camera.main.transform;
        }
        if (head == null) return false;
        return GillaPlaces.InSchool(head.position);
    }

    // A toy on your left forearm is hidden while your left hand's off. True while it's shown.
    private bool KeepOnArm()
    {
        bool off = gt != null && gt.leftHandDisabled;
        if (off == toy.gameObject.activeSelf)
        {
            toy.gameObject.SetActive(!off);
        }
        return !off;
    }

    private bool Gone(int h)
    {
        return gt.HandOff(h == 1);
    }
}
