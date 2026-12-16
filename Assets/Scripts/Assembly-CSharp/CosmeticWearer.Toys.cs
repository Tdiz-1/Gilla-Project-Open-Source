// ORIGINAL PROJECT ATTRIBUTION
// Please preserve the original developer credits and attribution.
// This project contains substantial restoration, development,
// optimization, and implementation work by the credited developer.
// Future modifications and contributions should retain existing
// attribution and acknowledge the original work.

// The shipped build's toy hands (CosmeticWearer.PlaceToy / ToyFingers / ShowBites / ToyFist / ToyTwirlHand,
// fields pinkieL, forearmL, toyBites, toyBitesShown, toyTwirlHand, toyWasEaten, dog, fingersL, fingersR).
// - Another player's ape holding its toy closes that hand round it (HandPoser.toyGrip: the network only
//   carries their buttons, so their fist wouldn't show otherwise), or holds the index out while twirling
//   it (HandPoser.toyTwirl); your own hands are GillaToys'.
// - The toy state an ape is told (HoldToy, GillaToys.NetState) is packed: bits 0-1 where it is (0 on the
//   body, 1 left hand, 2 right hand, 3 away), bit 2 twirling in that hand, bits 3-5 the bites out of a hot
//   dog (GillaHotDog.Show).
// - A hot dog eaten down to nothing that comes back whole pops back in on the body.
using UnityEngine;
using UnityEngine.XR;

public partial class CosmeticWearer
{
    private Transform pinkieL;
    private Transform forearmL;
    private int toyBites;
    private int toyBitesShown;
    private int toyTwirlHand = -1;
    private bool toyWasEaten;
    // The toy's hot dog, when it is one.
    private GillaHotDog dog;
    private HandPoser fingersL;
    private HandPoser fingersR;

    // Which hand holds the toy (0 left, 1 right), -1 when none does.
    public int ToyFist
    {
        get
        {
            if (toy == null) return -1;
            if (toyState == 1) return 0;
            if (toyState == 2) return 1;
            return -1;
        }
    }

    // Which hand twirls the toy on a finger, -1 when none does.
    public int ToyTwirlHand
    {
        get { return toy != null ? toyTwirlHand : -1; }
    }

    private void TakeToyState(int state)
    {
        toyState = state & 3;
        bool twirling = (state & 4) != 0;
        toyTwirlHand = twirling && (toyState == 1 || toyState == 2) ? toyState - 1 : -1;
        int bites = (state >> 3) & 7;
        if (bites < toyBites && toyBites > 0) toyWasEaten = true;
        toyBites = bites;
    }

    private void FindFingers()
    {
        HandPoser[] posers = GetComponentsInChildren<HandPoser>(true);
        for (int i = 0; i < posers.Length; i++)
        {
            HandPoser p = posers[i];
            if (p.node == XRNode.LeftHand && fingersL == null) fingersL = p;
            else if (p.node == XRNode.RightHand && fingersR == null) fingersR = p;
        }
    }

    private void PoseToy(float dt)
    {
        int hand = PlaceToy(dt);
        ToyFingers(hand);
        ShowBites(hand >= 0);
    }

    // The hand holding the toy (0 left, 1 right; -1 none) closes round it, or holds its index out while
    // twirling it; the other hand, and both once it's let go, are left to the buttons. Another player's ape
    // only: your own are GillaToys'.
    private void ToyFingers(int state)
    {
        if (local) return;
        for (int h = 0; h < 2; h++)
        {
            HandPoser p = h == 0 ? fingersL : fingersR;
            if (p == null) continue;
            bool holds = state == h;
            bool twirls = holds && toyTwirlHand == h;
            float grip = holds && !twirls ? 1f : 0f;
            float twirl = twirls ? 1f : 0f;
            if (p.toyGrip != grip) p.toyGrip = grip;
            if (p.toyTwirl != twirl) p.toyTwirl = twirl;
        }
    }

    // The hot dog shows the bites out of it.
    private void ShowBites(bool hand)
    {
        if (dog == null || toyBites == toyBitesShown) return;
        toyBitesShown = toyBites;
        dog.Show(toyBites);
    }

    // Where the monkey sits on the back of the left hand: between the hand and the middle of its knuckles.
    private Vector3 MonkeySeat()
    {
        if (handL == null) return forearmL != null ? forearmL.position : transform.position;
        if (knucklesL == null) return handL.position;
        Vector3 knuckles = pinkieL != null ? (knucklesL.position + pinkieL.position) * 0.5f : knucklesL.position;
        return Vector3.Lerp(handL.position, knuckles, 0.5f);
    }
}
