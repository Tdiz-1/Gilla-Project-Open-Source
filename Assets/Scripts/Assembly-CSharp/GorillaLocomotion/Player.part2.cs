// Rebuilt from the decompiled build (IL2CPP ISIL + ARM64), not the original source.
using UnityEngine;

namespace GorillaLocomotion
{
    public partial class Player : MonoBehaviour
    {
        // Turns you about your head (snap/smooth turn): your speed, your hands' last places and turns,
        // and the drawn hands' stops turn with you.
        public void Turn(float degrees)
        {
            Vector3 pivot = headCollider.transform.position;
            Quaternion rotation = Quaternion.AngleAxis(degrees, transform.up);
            transform.RotateAround(pivot, transform.up, degrees);
            denormalizedVelocityAverage = Quaternion.Euler(0f, degrees, 0f) * denormalizedVelocityAverage;
            for (int i = 0; i < velocityHistory.Length; i++)
            {
                velocityHistory[i] = Quaternion.Euler(0f, degrees, 0f) * velocityHistory[i];
            }
            lastPosition = pivot + rotation * (lastPosition - pivot);
            Vector3 leftStopOff = rotation * (leftStop - lastLeftHandPosition);
            Vector3 rightStopOff = rotation * (rightStop - lastRightHandPosition);
            lastLeftHandPosition = TurnedHand(lastLeftHandPosition, pivot, rotation, HandOff(false));
            lastRightHandPosition = TurnedHand(lastRightHandPosition, pivot, rotation, HandOff(true));
            lastLeftTurn = rotation * lastLeftTurn;
            lastRightTurn = rotation * lastRightTurn;
            rightStop = lastRightHandPosition + rightStopOff;
            leftStop = lastLeftHandPosition + leftStopOff;
        }

        // Moves you and everything the locomotion remembers by `by` (a lift, a vehicle carrying you).
        public void Carry(Vector3 by)
        {
            transform.position = transform.position + by;
            lastHeadPosition += by;
            lastPosition += by;
            lastLeftHandPosition += by;
            lastRightHandPosition += by;
            leftHeldAt += by;
            rightHeldAt += by;
            leftStop += by;
            rightStop += by;
            intoAt[0] += by;
            intoAt[1] += by;
        }

        // Where the hand last came to (its resolved place, touching or not).
        public Vector3 HandAt(bool right)
        {
            return right ? lastRightHandPosition : lastLeftHandPosition;
        }

        // Moves one hand's remembered place by `by` (what it holds was moved), its follower with it.
        public void CarryHand(bool right, Vector3 by)
        {
            if (right)
            {
                lastRightHandPosition += by;
                rightStop += by;
                rightHeldAt += by;
                intoAt[1] += by;
                if (!rightHandDisabled)
                {
                    rightHandFollower.position = rightStop;
                }
                return;
            }
            lastLeftHandPosition += by;
            leftStop += by;
            leftHeldAt += by;
            intoAt[0] += by;
            if (!leftHandDisabled)
            {
                leftHandFollower.position = leftStop;
            }
        }

        private Vector3 TurnedHand(Vector3 last, Vector3 pivot, Quaternion turn, bool disabled)
        {
            Vector3 result = pivot + turn * (last - pivot);
            Vector3 hit;
            if (!disabled && IterativeCollisionSphereCast(last, minimumRaycastDistance, result - last, defaultPrecision, out hit, true))
            {
                result = hit;
            }
            return result;
        }

        private void StoreVelocities()
        {
            velocityIndex = (velocityIndex + 1) % velocityHistorySize;
            Vector3 oldestVelocity = velocityHistory[velocityIndex];
            // OWNER: stepDt is Time.deltaTime with a headset (the build's); GorillaSim's fixed step on desktop.
            currentVelocity = (transform.position - lastPosition) / stepDt;
            denormalizedVelocityAverage += (currentVelocity - oldestVelocity) / (float)velocityHistorySize;
            velocityHistory[velocityIndex] = currentVelocity;
            lastPosition = transform.position;
        }
    }
}
