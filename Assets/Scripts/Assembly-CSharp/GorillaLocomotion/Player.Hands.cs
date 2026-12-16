// The shipped build's later hand helpers of the locomotion (rebuilt from its metadata: no method
// bodies survived). Nothing here changes how you move unless something asks for it:
// - GoesInto: colliders a hand goes into instead of stopping on (soft things); while it's unset
//   every cast is exactly Physics' own. A hand that went into one says so (HeldInto).
// - HandOff: a hand that's off (its arm torn off: the hand sits at your head). Coming back, it comes
//   back on your side of what's between your head and it (OnYourSide), not inside a wall.
// - Drawn: where a hand's drawn (its follower, turned as the controller), as a free transform.
using System;
using UnityEngine;

namespace GorillaLocomotion
{
    public partial class Player
    {
        // Which colliders a hand goes into, not stopping on them (soft things). Unset: none.
        public static Func<Collider, bool> GoesInto;

        private bool leftWasResting;
        private bool rightWasResting;
        private bool passing;
        private bool metSoft;
        private Vector3 softPoint;
        private Vector3 softNormal;
        private Collider softCollider;
        private float softDistance;
        private readonly bool[] intoNow = new bool[2];
        private readonly Vector3[] intoAt = new Vector3[2];
        private readonly Vector3[] intoFaces = new Vector3[2];
        private readonly Collider[] intoOn = new Collider[2];
        private readonly RaycastHit[] castHits = new RaycastHit[16];
        private Transform drawnLeft;
        private Transform drawnRight;

        // Where a hand at `hand` comes to, from your head: short of anything in between.
        private Vector3 OnYourSide(Vector3 hand)
        {
            RaycastHit hit;
            Vector3 origin = headCollider.transform.position;
            Vector3 delta = hand - origin;
            float distance = delta.magnitude;
            if (distance > 0.0001f)
            {
                Vector3 dir = delta / distance;
                if (Physics.SphereCast(origin, minimumRaycastDistance, dir, out hit, distance, locomotionEnabledLayers.value, QueryTriggerInteraction.Ignore))
                {
                    hand = origin + dir * hit.distance;
                }
            }
            return hand;
        }

        // Whether that hand's off (it touches nothing: its arm's torn off).
        public bool HandOff(bool right)
        {
            return right ? rightHandDisabled : leftHandDisabled;
        }

        // Where the hand's drawn: for the locomotion's own hands (their controller transform or their
        // follower) a free transform at the follower, turned as the controller; any other, itself.
        public static Transform Drawn(Transform hand)
        {
            Player p = _instance;
            if (p == null || hand == null)
            {
                return hand;
            }
            if (hand == p.leftHandTransform || hand == p.leftHandFollower)
            {
                if (p.leftHandFollower == null || p.leftHandTransform == null)
                {
                    return hand;
                }
                return p.FreeHand(ref p.drawnLeft, "DrawnHandL", p.leftHandFollower.position, p.leftHandTransform.rotation);
            }
            if (hand == p.rightHandTransform || hand == p.rightHandFollower)
            {
                if (p.rightHandFollower == null || p.rightHandTransform == null)
                {
                    return hand;
                }
                return p.FreeHand(ref p.drawnRight, "DrawnHandR", p.rightHandFollower.position, p.rightHandTransform.rotation);
            }
            return hand;
        }

        private Transform FreeHand(ref Transform drawn, string name, Vector3 at, Quaternion turn)
        {
            if (drawn == null)
            {
                GameObject go = new GameObject(name);
                go.hideFlags = HideFlags.DontSave;
                drawn = go.transform;
            }
            drawn.SetPositionAndRotation(at, turn);
            return drawn;
        }

        // Once a frame, as Update ends: the drawn hands follow theirs.
        private void DrawHands()
        {
            if (drawnLeft != null && leftHandFollower != null && leftHandTransform != null)
            {
                drawnLeft.SetPositionAndRotation(leftHandFollower.position, leftHandTransform.rotation);
            }
            if (drawnRight != null && rightHandFollower != null && rightHandTransform != null)
            {
                drawnRight.SetPositionAndRotation(rightHandFollower.position, rightHandTransform.rotation);
            }
        }

        // Whether that hand (0 left, 1 right) is left out of moving you this frame: off (its arm torn
        // off), resting (busy as something else: GillaOneArm, the robot's saw), or its arm broken
        // (GillaBrokenArm: it hangs, it can't push you, till you're whole again).
        private bool Rests(int hand)
        {
            bool off = hand == 0 ? leftHandDisabled : rightHandDisabled;
            return off || GillaOneArm.Resting(hand) || GillaBrokenArm.Broken(hand);
        }

        // Once a frame, as Update starts: nothing gone into yet; a hand that's back on (its arm's
        // back, done resting) starts from your side of the wall, touching nothing.
        private void HandsBack()
        {
            intoNow[0] = false;
            intoNow[1] = false;
            bool leftRests = Rests(0);
            bool rightRests = Rests(1);
            if (leftWasResting && !leftRests && leftHandFollower != null)
            {
                lastLeftHandPosition = OnYourSide(CurrentLeftHandPosition());
                wasLeftHandTouching = false;
                leftWhich = -1;
            }
            if (rightWasResting && !rightRests && rightHandFollower != null)
            {
                lastRightHandPosition = OnYourSide(CurrentRightHandPosition());
                wasRightHandTouching = false;
                rightWhich = -1;
            }
            leftWasResting = leftRests;
            rightWasResting = rightRests;
        }

        // Whether the hand went into something soft this frame (GoesInto), where, which way it faces, what.
        public bool HeldInto(bool right, out Vector3 at, out Vector3 faces, out Collider on)
        {
            int i = right ? 1 : 0;
            at = intoAt[i];
            faces = intoFaces[i];
            on = intoOn[i];
            return intoNow[i];
        }

        // Physics.SphereCast, but a hand's cast passes through what it goes into. Triggers (zones, not
        // things) are never a surface: with the project's queries hitting triggers, a hand could catch on one.
        private bool SphereCast(Vector3 from, float radius, Vector3 direction, out RaycastHit hit, float distance, int mask)
        {
            if (!passing || GoesInto == null)
            {
                return Physics.SphereCast(from, radius, direction, out hit, distance, mask, QueryTriggerInteraction.Ignore);
            }
            int n = Physics.SphereCastNonAlloc(from, radius, direction, castHits, distance, mask, QueryTriggerInteraction.Ignore);
            return Nearest(n, out hit);
        }

        // Physics.Raycast, the same way.
        private bool Raycast(Vector3 from, Vector3 direction, out RaycastHit hit, float distance, int mask)
        {
            if (!passing || GoesInto == null)
            {
                return Physics.Raycast(from, direction, out hit, distance, mask, QueryTriggerInteraction.Ignore);
            }
            int n = Physics.RaycastNonAlloc(from, direction, castHits, distance, mask, QueryTriggerInteraction.Ignore);
            return Nearest(n, out hit);
        }

        // The nearest of the cast's n hits that isn't gone into (those are noted: metSoft).
        private bool Nearest(int n, out RaycastHit hit)
        {
            hit = default(RaycastHit);
            bool found = false;
            float best = float.MaxValue;
            for (int i = 0; i < n && i < castHits.Length; i++)
            {
                RaycastHit h = castHits[i];
                if (h.collider == null)
                {
                    continue;
                }
                if (h.distance <= 0f && h.point == Vector3.zero)
                {
                    continue;   // the cast started inside it: no hit, as with Physics.SphereCast
                }
                bool soft = false;
                try
                {
                    soft = GoesInto != null && GoesInto(h.collider);
                }
                catch (Exception e)
                {
                    Debug.LogException(e);
                }
                if (soft)
                {
                    if (!metSoft || h.distance < softDistance)
                    {
                        metSoft = true;
                        softDistance = h.distance;
                        softPoint = h.point;
                        softNormal = h.normal;
                        softCollider = h.collider;
                    }
                    continue;
                }
                if (h.distance < best)
                {
                    best = h.distance;
                    hit = h;
                    found = true;
                }
            }
            return found;
        }
    }
}
