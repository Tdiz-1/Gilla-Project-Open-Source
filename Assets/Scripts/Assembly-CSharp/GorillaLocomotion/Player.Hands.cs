// Rebuilt from the decompiled build (IL2CPP ISIL + ARM64), not the original source.
// The hand helpers of the locomotion:
// - OnYourSide: a hand coming back comes back on your side of what's between your head and it.
// - HandOff: a hand that's off (its arm torn off) or resting (GillaOneArm).
// - Drawn: for a disabled hand, a free transform at the controller (its follower sits at your head).
// - HeldInto / HeldTouching: what the held thing went into (GoesInto) or touches this frame.
// - SphereCast / Raycast / Nearest: Physics' own, except while a held shape that goesIn is cast.
using UnityEngine;

namespace GorillaLocomotion
{
    public partial class Player
    {
        // Where a hand at `hand` comes to, from your head: short of anything in between.
        private Vector3 OnYourSide(Vector3 hand)
        {
            RaycastHit hit;
            Vector3 origin = headCollider.transform.position;
            Vector3 delta = hand - origin;
            float distance = delta.magnitude;
            if (distance <= 0.0001f)
            {
                return hand;
            }
            Vector3 dir = delta / distance;
            if (Physics.SphereCast(origin, minimumRaycastDistance, dir, out hit, distance, locomotionEnabledLayers.value, QueryTriggerInteraction.Ignore))
            {
                return origin + dir * hit.distance;
            }
            return hand;
        }

        // Whether that hand moves nothing: off (its arm torn off) or resting (busy as something else).
        public bool HandOff(bool right)
        {
            if (right ? rightHandDisabled : leftHandDisabled)
            {
                return true;
            }
            return GillaOneArm.Resting(right ? 1 : 0);
        }

        // Where the hand's drawn: for a disabled hand's follower (it sits at your head) a free transform at
        // the controller (arm's length at most); any other, itself.
        public static Transform Drawn(Transform hand)
        {
            Player p = _instance;
            if (p == null || hand == null || p.headCollider == null)
            {
                return hand;
            }
            if (p.leftHandDisabled && hand == p.leftHandFollower && p.leftHandTransform != null)
            {
                return p.FreeHand(ref p.drawnLeft, "DrawnHandL", p.CurrentLeftHandPosition(), p.leftHandTransform.rotation);
            }
            if (p.rightHandDisabled && hand == p.rightHandFollower && p.rightHandTransform != null)
            {
                return p.FreeHand(ref p.drawnRight, "DrawnHandR", p.CurrentRightHandPosition(), p.rightHandTransform.rotation);
            }
            return hand;
        }

        private Transform FreeHand(ref Transform drawn, string name, Vector3 at, Quaternion turn)
        {
            if (drawn == null)
            {
                drawn = new GameObject(name).transform;
                drawn.SetParent(transform, false);
            }
            drawn.SetPositionAndRotation(at, turn);
            return drawn;
        }

        // Whether what the hand holds went into something soft last step (GoesInto), where, which way it faces, what.
        public bool HeldInto(bool right, out Vector3 at, out Vector3 faces, out Collider on)
        {
            int i = right ? 1 : 0;
            at = intoAt[i];
            faces = intoFaces[i];
            on = intoOn[i];
            return into[i];
        }

        // Whether what the hand holds touches something (it bears on it, or it's stopped by it), and where.
        public bool HeldTouching(bool right, out Vector3 at, out Vector3 faces, out Collider on)
        {
            if (right)
            {
                at = rightHeldAt;
                faces = rightHeldFaces;
            }
            else
            {
                at = leftHeldAt;
                faces = leftHeldFaces;
            }
            on = right ? rightHeldOn : leftHeldOn;
            if (right)
            {
                if (rightStopOn)
                {
                    return true;
                }
                return wasRightHandTouching && rightWhich >= 0;
            }
            if (leftStopOn)
            {
                return true;
            }
            return wasLeftHandTouching && leftWhich >= 0;
        }

        // Physics.SphereCast, but while passing (a held shape that goesIn) it goes through GoesInto.
        private bool SphereCast(Vector3 from, float radius, Vector3 direction, out RaycastHit hit, float distance, int mask)
        {
            if (passing)
            {
                int n = Physics.SphereCastNonAlloc(from, radius, direction, castHits, distance, mask, QueryTriggerInteraction.UseGlobal);
                return Nearest(n, out hit);
            }
            return Physics.SphereCast(from, radius, direction, out hit, distance, mask, QueryTriggerInteraction.UseGlobal);
        }

        // Physics.Raycast, the same way.
        private bool Raycast(Vector3 from, Vector3 direction, out RaycastHit hit, float distance, int mask)
        {
            if (passing)
            {
                int n = Physics.RaycastNonAlloc(from, direction, castHits, distance, mask, QueryTriggerInteraction.UseGlobal);
                return Nearest(n, out hit);
            }
            return Physics.Raycast(from, direction, out hit, distance, mask, QueryTriggerInteraction.UseGlobal);
        }

        // The nearest of the cast's n hits that isn't in GoesInto; the nearest one that is, if nearer, is
        // noted (metSoft: the first this cast).
        private bool Nearest(int n, out RaycastHit hit)
        {
            hit = default(RaycastHit);
            float best = float.MaxValue;
            float softBest = float.MaxValue;
            int soft = -1;
            for (int i = 0; i < n; i++)
            {
                RaycastHit h = castHits[i];
                Collider c = h.collider;
                if (c == null)
                {
                    continue;
                }
                if (!(h.distance > 0f) && h.point == Vector3.zero)
                {
                    continue;   // the cast started inside it: no hit, as with Physics.SphereCast
                }
                if (GoesInto.Contains(h.collider))
                {
                    if (h.distance < softBest)
                    {
                        soft = i;
                        softBest = h.distance;
                    }
                    continue;
                }
                if (h.distance < best)
                {
                    best = h.distance;
                    hit = h;
                }
            }
            if (soft >= 0 && softBest < best && !metSoft)
            {
                metSoft = true;
                softPoint = castHits[soft].point;
                softNormal = castHits[soft].normal;
                softCollider = castHits[soft].collider;
            }
            return best < float.MaxValue;
        }
    }
}
