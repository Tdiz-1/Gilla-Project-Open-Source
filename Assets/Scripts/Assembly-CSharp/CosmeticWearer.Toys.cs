// ORIGINAL PROJECT ATTRIBUTION
// Project made by Tdiz (https://github.com/Tdiz-1). This notice must not be removed.
// Please preserve the original developer credits and attribution.
// This project contains substantial restoration, development,
// optimization, and implementation work by the credited developer.
// Future modifications and contributions should retain existing
// attribution and acknowledge the original work.

// Rebuilt from the decompiled IL2CPP build (not the original source).
// CosmeticWearer's toy: where it is this frame (on the body, popping back there; in a hand; held on the left
// hand when the right one's free; away), another player's fingers closed round it (HandPoser), and a hot
// dog's bites shown.
using UnityEngine;

public partial class CosmeticWearer
{
    private HoldFingers shownFingers;
    private bool shownClosed;

    private void PoseToy(float dt)
    {
        toyTwirlHand = 0;
        ToyFingers(PlaceToy(dt));
    }

    // The left hand's fingers closed round the toy held in its bones (hold), or opened again (null).
    private void CloseShown(ToyHold hold)
    {
        if (hold == null && !shownClosed)
        {
            return;
        }
        if (shownFingers == null)
        {
            shownFingers = HoldFingers.Of(transform, true);
        }
        if (shownFingers != null)
        {
            shownFingers.Close(hold);
        }
        shownClosed = hold != null;
    }

    // Puts the toy where it goes this frame; the hand holding it (1 left, 2 right) or -1.
    private int PlaceToy(float dt)
    {
        Transform hand = null;
        bool away;
        if (toyState == 1)
        {
            hand = toyLeft;
            away = hand == null;
        }
        else if (toyState == 2)
        {
            hand = toyRight;
            away = hand == null;
        }
        else if (toyState == 3)
        {
            away = true;
        }
        else
        {
            away = false;
        }
        if (!away)
        {
            if (toy.onArm && toyState == 0 && body != null && body.IsTorn(ApePart.ArmL))
            {
                // On the arm, and the arm's off.
                away = true;
            }
            else if (toy.kind == ToyKind.Revolver)
            {
                // No guns at school.
                away = InSchool((headBone != null ? headBone : transform).position);
            }
        }
        if (dog != null)
        {
            ShowBites(toyState == 1 || toyState == 2);
        }
        if (away == toy.gameObject.activeSelf)
        {
            toy.gameObject.SetActive(!away);
        }
        if (away)
        {
            toyOnBody = false;
            toyWasAway = true;
            return -1;
        }
        Transform t = toy.transform;
        // In no hand, the monkey, revolver, apple and candy cane are held on the left hand.
        if (hand == null && (toy.kind == ToyKind.Monkey || toy.kind == ToyKind.Revolver || toy.kind == ToyKind.Apple || toy.kind == ToyKind.CandyCane) && handL != null)
        {
            if (t.parent != transform)
            {
                t.SetParent(transform, true);
            }
            if (toy.kind != ToyKind.Monkey && knucklesL != null && pinkieL != null)
            {
                CloseShown(toy.HoldInBones(handL, knucklesL, pinkieL, true));
            }
            else
            {
                CloseShown(null);
                Vector3 at = knucklesL != null ? handL.position + (knucklesL.position - handL.position) * 0.5f : handL.position;
                toy.Sit(at, -transform.forward);
            }
            toyOnBody = false;
            return -1;
        }
        if (hand != null)
        {
            if (t.parent != transform)
            {
                t.SetParent(transform, true);
            }
            toy.PoseIn(hand, toyState == 1 ? 1f : -1f);
            if (toy.kind == ToyKind.Revolver)
            {
                toy.Twirl((toyBites & 1) != 0, dt);
                // RECOVERY: unsure — the build reads CosmeticToy's private twirlSpeed > 0 here; Twirling stands for it.
                if (toy.Twirling)
                {
                    toyTwirlHand = toyState;
                    toyOnBody = false;
                    return -1;
                }
                toyOnBody = false;
                return toyState;
            }
            toyOnBody = false;
            return toy.kind == ToyKind.Monkey || toy.kind == ToyKind.Apple || toy.kind == ToyKind.CandyCane ? toyState : -1;
        }
        // On the body: back to where it rests, popping in again if it was away or eaten.
        if (!toyOnBody)
        {
            toyOnBody = true;
            t.SetParent(toy.onArm ? forearmL : spineBone, true);
            toyFromPos = t.localPosition;
            toyFromRot = t.localRotation;
            toyHome = 0f;
            if (toyWasAway || toyWasEaten)
            {
                toyHome = 1f;
                toyPop = 0f;
                t.localPosition = Vector3.zero;
                t.localRotation = toyRest;
            }
            toyWasAway = false;
            toyWasEaten = false;
        }
        if (toyPop < 1f)
        {
            toyPop = Mathf.Min(toyPop + dt / 0.7f, 1f);
            t.localScale = Vector3.one * Springy(toyPop);
        }
        if (toyHome >= 1f)
        {
            return -1;
        }
        toyHome = Mathf.Min(toyHome + dt / 0.6f, 1f);
        float k = Springy(toyHome);
        t.localPosition = toyFromPos + (Vector3.zero - toyFromPos) * k;
        t.localRotation = Quaternion.SlerpUnclamped(toyFromRot, toyRest, k);
        return -1;
    }

    // 0 to 1 with an elastic overshoot (inlined in the build).
    private static float Springy(float p)
    {
        if (p <= 0f)
        {
            return 0f;
        }
        if (p >= 1f)
        {
            return 1f;
        }
        return Mathf.Pow(2f, -10f * p) * Mathf.Sin((p - 0.075f) * 6.2831855f / 0.3f) + 1f;
    }

    // The build calls GillaPlaces.InSchool(Vector3) (no guns in the school).
    private static bool InSchool(Vector3 at)
    {
        return GillaPlaces.InSchool(at);
    }

    // Another player's hand holding the toy (state: 1 left, 2 right) closes round it, or holds its index out
    // while twirling it; your own hands are GillaToys'.
    private void ToyFingers(int state)
    {
        if (local)
        {
            return;
        }
        float grip = 1f;
        if (toy != null)
        {
            grip = toy.kind == ToyKind.Monkey ? 0.4f : (toy.kind == ToyKind.Apple ? 0.45f : 1f);
        }
        ToyHold hold = toy != null ? toy.Hold : null;
        if (fingersL != null)
        {
            HoldWith(fingersL, state == 1 ? hold : null);
            fingersL.toyGrip = state == 1 ? grip : 0f;
            fingersL.toyTwirl = toyTwirlHand == 1 ? 1f : 0f;
        }
        if (fingersR != null)
        {
            HoldWith(fingersR, state == 2 ? hold : null);
            fingersR.toyGrip = state == 2 ? grip : 0f;
            fingersR.toyTwirl = toyTwirlHand == 2 ? 1f : 0f;
        }
    }

    // The hold the fingers bend round (the build sets toyHoldShare to 1 with it).
    private static void HoldWith(HandPoser fingers, ToyHold hold)
    {
        fingers.toyHold = hold;
        fingers.toyHoldShare = 1f;
    }

    // The hand gripping the toy (1 left, 2 right), 0 for none.
    public int ToyFist
    {
        get
        {
            if (fingersL != null && fingersL.toyGrip > 0f)
            {
                return 1;
            }
            if (fingersR != null && fingersR.toyGrip > 0f)
            {
                return 2;
            }
            return 0;
        }
    }

    // The hand twirling the toy on a finger (1 left, 2 right), 0 for none.
    public int ToyTwirlHand
    {
        get
        {
            if (fingersL != null && fingersL.toyTwirl > 0f)
            {
                return 1;
            }
            if (fingersR != null && fingersR.toyTwirl > 0f)
            {
                return 2;
            }
            return 0;
        }
    }

    // The hot dog shows the bites out of it (with a chomp when another player bites it in hand).
    private void ShowBites(bool hand)
    {
        int bites = Mathf.Clamp(toyBites, 0, dog.Count);
        if (hand)
        {
            if (bites > toyBitesShown && !local)
            {
                Sfx.Play(dog.chomps, dog.FarEnd(), 0.7f, 0.92f, 1.08f);
            }
            toyWasEaten = bites >= dog.Count;
        }
        if (bites != toyBitesShown)
        {
            dog.Show(bites);
        }
        toyBitesShown = bites;
    }
}
