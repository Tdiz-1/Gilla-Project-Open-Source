// Rebuilt from the decompiled build (IL2CPP ISIL + ARM64), not the original source.
using System.Collections.Generic;
using UnityEngine;

namespace GorillaLocomotion
{
    public partial class Player : MonoBehaviour
    {
        private static Player _instance;
        public SphereCollider headCollider;
        public CapsuleCollider bodyCollider;
        public Transform leftHandFollower;
        public Transform rightHandFollower;
        public Transform rightHandTransform;
        public Transform leftHandTransform;
        private Vector3 lastLeftHandPosition;
        private Vector3 lastRightHandPosition;
        private Vector3 lastHeadPosition;
        private Rigidbody playerRigidBody;
        public int velocityHistorySize;
        public float maxArmLength = 1.5f;
        public float unStickDistance = 1f;
        public float velocityLimit;
        public float maxJumpSpeed;
        public float jumpMultiplier;
        public float minimumRaycastDistance = 0.05f;
        public float defaultSlideFactor = 0.03f;
        public float defaultPrecision = 0.995f;
        private Vector3[] velocityHistory;
        private int velocityIndex;
        private Vector3 currentVelocity;
        private Vector3 denormalizedVelocityAverage;
        private bool jumpHandIsLeft;
        private Vector3 lastPosition;
        public Vector3 rightHandOffset;
        public Vector3 leftHandOffset;
        public LayerMask locomotionEnabledLayers;
        public bool wasLeftHandTouching;
        public bool wasRightHandTouching;
        public bool disableMovement;
        public bool leftHandDisabled;
        public bool rightHandDisabled;
        private bool leftWasResting;
        private bool rightWasResting;
        private float hitSlip;
        private Vector3 hitNormal;
        private float leftSlip;
        private float rightSlip;
        private Vector3 leftSlipNormal;
        private Vector3 rightSlipNormal;
        private float launchedUntil = -1f;
        public HeldShape leftHeld;
        public HeldShape rightHeld;
        private Quaternion lastLeftTurn = Quaternion.identity;
        private Quaternion lastRightTurn = Quaternion.identity;
        private int leftWhich = -1;
        private int rightWhich = -1;
        private Vector3 hitPoint;
        private Vector3 leftHeldAt;
        private Vector3 rightHeldAt;
        private Vector3 leftHeldFaces;
        private Vector3 rightHeldFaces;
        private Collider hitCollider;
        private Collider leftHeldOn;
        private Collider rightHeldOn;
        // Where each drawn hand is held (its follower): the hand, or short of it where what it holds stops.
        private Vector3 leftStop;
        private Vector3 rightStop;
        private bool leftStopOn;
        private bool rightStopOn;
        // Set while a stop is being cast: every surface slides fully (IterativeCollisionSphereCast).
        private bool slides;
        // Colliders a held shape that goesIn passes through instead of stopping on (soft things).
        public static readonly HashSet<Collider> GoesInto = new HashSet<Collider>();
        private bool passing;
        private bool metSoft;
        private Vector3 softPoint;
        private Vector3 softNormal;
        private Collider softCollider;
        private readonly bool[] intoNow = new bool[2];
        private readonly bool[] into = new bool[2];
        private readonly Vector3[] intoAt = new Vector3[2];
        private readonly Vector3[] intoFaces = new Vector3[2];
        private readonly Collider[] intoOn = new Collider[2];
        private static readonly RaycastHit[] castHits = new RaycastHit[32];
        private Transform drawnLeft;
        private Transform drawnRight;

        public static Player Instance
        {
            get { return _instance; }
        }

        private void Awake()
        {
            if (_instance != null && _instance != this)
            {
                Object.Destroy(gameObject);
            }
            else
            {
                _instance = this;
            }
            InitializeValues();
        }

        public Vector3 HandNow(bool right)
        {
            if (!right)
            {
                return CurrentLeftHandPosition();
            }
            return CurrentRightHandPosition();
        }

        private void FollowerToHand(Transform follower, Vector3 hand)
        {
            follower.position = OnYourSide(hand);
        }

        public void InitializeValues()
        {
            playerRigidBody = GetComponent<Rigidbody>();
            if (leftHandFollower != null && leftHandTransform != null && headCollider != null)
            {
                FollowerToHand(leftHandFollower, CurrentLeftHandPosition());
            }
            if (rightHandFollower != null && rightHandTransform != null && headCollider != null)
            {
                FollowerToHand(rightHandFollower, CurrentRightHandPosition());
            }
            velocityHistory = new Vector3[velocityHistorySize];
            denormalizedVelocityAverage = Vector3.zero;
            wasLeftHandTouching = false;
            wasRightHandTouching = false;
            currentVelocity = Vector3.zero;
            lastLeftHandPosition = leftHandFollower.transform.position;
            lastRightHandPosition = rightHandFollower.transform.position;
            if (leftHandTransform != null)
            {
                lastLeftTurn = leftHandTransform.rotation;
            }
            if (rightHandTransform != null)
            {
                lastRightTurn = rightHandTransform.rotation;
            }
            leftStop = lastLeftHandPosition;
            rightStop = lastRightHandPosition;
            leftWhich = -1;
            rightWhich = -1;
            leftStopOn = false;
            rightStopOn = false;
            lastHeadPosition = headCollider.transform.position;
            velocityIndex = 0;
            lastPosition = transform.position;
            launchedUntil = -1f;
        }

        private Vector3 CurrentLeftHandPosition()
        {
            if ((PositionWithOffset(leftHandTransform, leftHandOffset) - headCollider.transform.position).magnitude < maxArmLength)
            {
                return PositionWithOffset(leftHandTransform, leftHandOffset);
            }
            return headCollider.transform.position + (PositionWithOffset(leftHandTransform, leftHandOffset) - headCollider.transform.position).normalized * maxArmLength;
        }

        private Vector3 CurrentRightHandPosition()
        {
            if ((PositionWithOffset(rightHandTransform, rightHandOffset) - headCollider.transform.position).magnitude < maxArmLength)
            {
                return PositionWithOffset(rightHandTransform, rightHandOffset);
            }
            return headCollider.transform.position + (PositionWithOffset(rightHandTransform, rightHandOffset) - headCollider.transform.position).normalized * maxArmLength;
        }

        private Vector3 PositionWithOffset(Transform transformToModify, Vector3 offsetVector)
        {
            return transformToModify.position + transformToModify.rotation * offsetVector;
        }

        // OWNER: GorillaSim (desktop WASD) steps the locomotion itself from FixedUpdate, in time with physics
        // (steppedByDesktop / DesktopStep). Not in the build: with a headset this stays off and Update steps
        // every frame with Time.deltaTime, exactly as the build's Update does.
        [System.NonSerialized] public bool steppedByDesktop;
        private float stepDt;

        private void Update()
        {
            if (steppedByDesktop)
            {
                return;
            }
            stepDt = Time.deltaTime;
            Step();
        }

        // One locomotion step for the desktop controls (dt: the fixed step it covers).
        public void DesktopStep(float dt)
        {
            stepDt = dt;
            Step();
        }

        // The build's Update body.
        private void Step()
        {
            RaycastHit hit;
            Vector3 end;
            int castWhich;

            bodyCollider.transform.eulerAngles = new Vector3(0f, headCollider.transform.eulerAngles.y, 0f);
            intoNow[0] = false;
            intoNow[1] = false;
            leftSlip = 0f;
            rightSlip = 0f;
            bool notLaunched = Time.time >= launchedUntil;
            Quaternion leftTurn = leftHandTransform.rotation;
            Quaternion rightTurn = rightHandTransform.rotation;

            // A hand resting (busy as something else: GillaOneArm) moves nothing; back from resting, it comes
            // back on your side of what's between it and your head, touching nothing.
            bool leftResting = GillaOneArm.Resting(0);
            bool rightResting = GillaOneArm.Resting(1);
            if (leftWasResting && !leftResting)
            {
                lastLeftHandPosition = OnYourSide(CurrentLeftHandPosition());
                wasLeftHandTouching = false;
            }
            if (rightWasResting && !rightResting)
            {
                lastRightHandPosition = OnYourSide(CurrentRightHandPosition());
                wasRightHandTouching = false;
            }
            leftWasResting = leftResting;
            rightWasResting = rightResting;

            // What each hand holds that bears your weight this frame (none while it's held short of the hand).
            HeldShape leftBears = Bears(leftHeld, leftStop, lastLeftHandPosition);
            HeldShape rightBears = Bears(rightHeld, rightStop, lastRightHandPosition);
            bool leftOff = leftHandDisabled || leftResting;
            bool rightOff = rightHandDisabled || rightResting;

            Vector3 gravity = (Vector3.down + Vector3.down) * 9.8f * stepDt * stepDt * Mathf.Min(transform.lossyScale.y, 1f);

            Vector3 leftMove = Vector3.zero;
            bool leftHit = false;
            int leftIdx = -1;
            Vector3 leftNow = CurrentLeftHandPosition();
            if (!leftOff && notLaunched)
            {
                if (HandCast(0, leftBears, lastLeftHandPosition, lastLeftTurn, gravity + (leftNow - lastLeftHandPosition), leftTurn, true, out end, out castWhich))
                {
                    Vector3 m;
                    if (wasLeftHandTouching)
                    {
                        m = StillOn(leftBears, leftWhich, lastLeftHandPosition, lastLeftTurn, CurrentLeftHandPosition(), leftTurn);
                        leftIdx = leftWhich;
                    }
                    else
                    {
                        m = end - CurrentLeftHandPosition();
                        leftIdx = castWhich;
                        if (castWhich >= 0)
                        {
                            leftHeldAt = hitPoint;
                            leftHeldFaces = hitNormal;
                            leftHeldOn = hitCollider;
                        }
                    }
                    leftMove = Touch(m, out leftSlip, out leftSlipNormal);
                    leftHit = true;
                }
            }

            Vector3 rightMove = Vector3.zero;
            bool rightHit = false;
            int rightIdx = -1;
            Vector3 rightNow = CurrentRightHandPosition();
            if (!rightOff && notLaunched)
            {
                if (HandCast(1, rightBears, lastRightHandPosition, lastRightTurn, gravity + (rightNow - lastRightHandPosition), rightTurn, true, out end, out castWhich))
                {
                    Vector3 m;
                    if (wasRightHandTouching)
                    {
                        m = StillOn(rightBears, rightWhich, lastRightHandPosition, lastRightTurn, CurrentRightHandPosition(), rightTurn);
                        rightIdx = rightWhich;
                    }
                    else
                    {
                        m = end - CurrentRightHandPosition();
                        rightIdx = castWhich;
                        if (castWhich >= 0)
                        {
                            rightHeldAt = hitPoint;
                            rightHeldFaces = hitNormal;
                            rightHeldOn = hitCollider;
                        }
                    }
                    rightMove = Touch(m, out rightSlip, out rightSlipNormal);
                    rightHit = true;
                }
            }

            Vector3 rigidBodyMovement;
            if ((leftHit || wasLeftHandTouching) && (rightHit || wasRightHandTouching))
            {
                rigidBodyMovement = (leftMove + rightMove) * 0.5f;
            }
            else
            {
                rigidBodyMovement = leftMove + rightMove;
            }

            if (IterativeCollisionSphereCast(lastHeadPosition, headCollider.radius, rigidBodyMovement + headCollider.transform.position - lastHeadPosition, defaultPrecision, out end, false))
            {
                rigidBodyMovement = end - lastHeadPosition;
                Vector3 dir = rigidBodyMovement + (headCollider.transform.position - lastHeadPosition);
                if (Physics.Raycast(lastHeadPosition, dir, out hit, dir.magnitude + headCollider.radius * defaultPrecision * 0.999f, locomotionEnabledLayers.value, QueryTriggerInteraction.UseGlobal))
                {
                    rigidBodyMovement = lastHeadPosition - headCollider.transform.position;
                }
            }

            if (rigidBodyMovement != Vector3.zero)
            {
                transform.position = transform.position + rigidBodyMovement;
            }

            lastHeadPosition = headCollider.transform.position;

            bool leftTouching = leftHit;
            Vector3 leftHand = CurrentLeftHandPosition();
            bool leftDone = false;
            if (!leftOff)
            {
                bool single = !((leftHit || wasLeftHandTouching) && (rightHit || wasRightHandTouching));
                if (HandCast(0, leftBears, lastLeftHandPosition, lastLeftTurn, leftHand - lastLeftHandPosition, leftTurn, single, out end, out castWhich))
                {
                    lastLeftHandPosition = end;
                    leftSlip = Mathf.Clamp01(hitSlip);
                    leftSlipNormal = hitNormal;
                    leftIdx = castWhich;
                    if (castWhich >= 0)
                    {
                        leftHeldAt = hitPoint;
                        leftHeldFaces = hitNormal;
                        leftHeldOn = hitCollider;
                    }
                    leftTouching = notLaunched;
                    leftDone = true;
                }
            }
            if (!leftDone)
            {
                lastLeftHandPosition = CurrentLeftHandPosition();
            }

            bool rightTouching = rightHit;
            Vector3 rightHand = CurrentRightHandPosition();
            bool rightDone = false;
            if (!rightOff)
            {
                bool single = !((leftTouching || wasLeftHandTouching) && (rightHit || wasRightHandTouching));
                if (HandCast(1, rightBears, lastRightHandPosition, lastRightTurn, rightHand - lastRightHandPosition, rightTurn, single, out end, out castWhich))
                {
                    lastRightHandPosition = end;
                    rightSlip = Mathf.Clamp01(hitSlip);
                    rightSlipNormal = hitNormal;
                    rightIdx = castWhich;
                    if (castWhich >= 0)
                    {
                        rightHeldAt = hitPoint;
                        rightHeldFaces = hitNormal;
                        rightHeldOn = hitCollider;
                    }
                    rightTouching = notLaunched;
                    rightDone = true;
                }
            }
            if (!rightDone)
            {
                lastRightHandPosition = CurrentRightHandPosition();
            }

            StoreVelocities();

            bool grip = (leftTouching && leftSlip <= 0f) || (rightTouching && rightSlip <= 0f);
            if (grip && !disableMovement)
            {
                if (denormalizedVelocityAverage.magnitude > velocityLimit)
                {
                    float faster = GillaHotBarrel.YouFaster;
                    if (denormalizedVelocityAverage.magnitude * jumpMultiplier > maxJumpSpeed)
                    {
                        playerRigidBody.linearVelocity = denormalizedVelocityAverage.normalized * (faster * maxJumpSpeed);
                    }
                    else
                    {
                        playerRigidBody.linearVelocity = (faster * jumpMultiplier) * denormalizedVelocityAverage;
                    }
                }
            }
            else if ((leftTouching || rightTouching) && !disableMovement)
            {
                if (leftTouching)
                {
                    PushOff(leftSlipNormal);
                }
                if (rightTouching)
                {
                    PushOff(rightSlipNormal);
                }
            }

            if (leftTouching && (CurrentLeftHandPosition() - lastLeftHandPosition).magnitude > unStickDistance)
            {
                Vector3 headPos = headCollider.transform.position;
                Vector3 dir = CurrentLeftHandPosition() - headCollider.transform.position;
                float dist = (CurrentLeftHandPosition() - headCollider.transform.position).magnitude - minimumRaycastDistance;
                if (!Physics.SphereCast(headPos, minimumRaycastDistance * defaultPrecision, dir, out hit, dist, locomotionEnabledLayers.value, QueryTriggerInteraction.UseGlobal))
                {
                    lastLeftHandPosition = CurrentLeftHandPosition();
                    leftTouching = false;
                }
            }

            if (rightTouching && (CurrentRightHandPosition() - lastRightHandPosition).magnitude > unStickDistance)
            {
                Vector3 headPos = headCollider.transform.position;
                Vector3 dir = CurrentRightHandPosition() - headCollider.transform.position;
                float dist = (CurrentRightHandPosition() - headCollider.transform.position).magnitude - minimumRaycastDistance;
                if (!Physics.SphereCast(headPos, minimumRaycastDistance * defaultPrecision, dir, out hit, dist, locomotionEnabledLayers.value, QueryTriggerInteraction.UseGlobal))
                {
                    lastRightHandPosition = CurrentRightHandPosition();
                    rightTouching = false;
                }
            }

            // The drawn hands: held where what they hold stops, short of the hand.
            leftStop = Stopped(0, leftOff ? null : leftHeld, leftStop, lastLeftTurn, lastLeftHandPosition, leftTurn, ref leftStopOn, ref leftHeldAt, ref leftHeldFaces, ref leftHeldOn);
            rightStop = Stopped(1, rightOff ? null : rightHeld, rightStop, lastRightTurn, lastRightHandPosition, rightTurn, ref rightStopOn, ref rightHeldAt, ref rightHeldFaces, ref rightHeldOn);
            leftHandFollower.position = leftHandDisabled ? headCollider.transform.position : leftStop;
            rightHandFollower.position = rightHandDisabled ? headCollider.transform.position : rightStop;

            wasLeftHandTouching = leftTouching;
            leftWhich = leftTouching ? leftIdx : -1;
            lastLeftTurn = leftTurn;
            wasRightHandTouching = rightTouching;
            rightWhich = rightTouching ? rightIdx : -1;
            lastRightTurn = rightTurn;
            into[0] = intoNow[0];
            into[1] = intoNow[1];
        }

        // The held shape that bears your weight now: none while it only stops the hand, or while it's
        // still held short of where the hand is (it bears again once they meet).
        private static HeldShape Bears(HeldShape held, Vector3 stop, Vector3 hand)
        {
            if (held == null)
            {
                return null;
            }
            if (held.stopsOnly)
            {
                held.stopping = true;
                return null;
            }
            if (held.stopping)
            {
                held.stopping = (stop - hand).sqrMagnitude > 0.0004f;
                return held.stopping ? null : held;
            }
            held.stopping = false;
            return held;
        }

        // Where the drawn hand is held: from its last stop toward the hand, as far as what it holds goes
        // (up to three casts, sliding fully). Too far from the hand (1.5 x its reach), it lets go: the hand.
        private Vector3 Stopped(int whose, HeldShape held, Vector3 from, Quaternion fromTurn, Vector3 hand, Quaternion turn, ref bool on, ref Vector3 at, ref Vector3 faces, ref Collider what)
        {
            on = false;
            if (held == null || !held.stopping)
            {
                return hand;
            }
            slides = true;
            Vector3 pos = hand;
            Vector3 end;
            int which;
            int left = 2;
            while (true)
            {
                if (!HandCast(whose, held, from, fromTurn, pos - from, turn, true, out end, out which))
                {
                    break;
                }
                if (which >= 0)
                {
                    on = true;
                    at = hitPoint;
                    faces = hitNormal;
                    what = hitCollider;
                }
                float moved = (end - pos).sqrMagnitude;
                pos = end;
                bool again = moved >= 1e-08f && left != 0;
                left--;
                if (!again)
                {
                    break;
                }
            }
            slides = false;
            float far = held.reach * 1.5f;
            if ((pos - hand).sqrMagnitude > far * far)
            {
                on = false;
                return hand;
            }
            return pos;
        }

        // A hand's cast (whose: 0 left, 1 right): its own sphere, then each sphere of what it holds; the one
        // stopped farthest back wins. Held spheres that goesIn pass through GoesInto, noting it (HeldInto).
        private bool HandCast(int whose, HeldShape held, Vector3 from, Quaternion fromTurn, Vector3 move, Quaternion toTurn, bool singleHand, out Vector3 end, out int which)
        {
            which = -1;
            bool hit = IterativeCollisionSphereCast(from, minimumRaycastDistance, move, defaultPrecision, out end, singleHand);
            if (held == null || held.at.Length == 0)
            {
                return hit;
            }
            Vector3 to = from + move;
            float best = -1f;
            if (hit)
            {
                best = (end - to).sqrMagnitude;
            }
            Vector3 savedNormal = hitNormal;
            float savedSlip = hitSlip;
            Vector3 savedPoint = hitPoint;
            Collider savedCollider = hitCollider;
            if (!Physics.CheckSphere(from + move * 0.5f, move.magnitude * 0.5f + held.reach + minimumRaycastDistance, locomotionEnabledLayers.value, QueryTriggerInteraction.UseGlobal))
            {
                return hit;
            }
            passing = held.goesIn && GoesInto.Count > 0;
            metSoft = false;
            for (int i = 0; i < held.at.Length; i++)
            {
                Vector3 a = from + fromTurn * held.at[i];
                Vector3 b = to + toTurn * held.at[i];
                float r = held.radius[i];
                Vector3 seg = b - a;
                if (!Physics.CheckSphere((a + b) * 0.5f, seg.magnitude * 0.5f + r + 0.002f, locomotionEnabledLayers.value, QueryTriggerInteraction.UseGlobal))
                {
                    continue;
                }
                Vector3 p;
                bool sphereHit = IterativeCollisionSphereCast(a, r, seg, defaultPrecision, out p, singleHand);
                if (metSoft && !intoNow[whose])
                {
                    intoNow[whose] = true;
                    intoAt[whose] = softPoint;
                    intoFaces[whose] = softNormal;
                    intoOn[whose] = softCollider;
                }
                if (!sphereHit)
                {
                    continue;
                }
                Vector3 c = p - toTurn * held.at[i];
                float d = (c - to).sqrMagnitude;
                if (d > best)
                {
                    end = c;
                    which = i;
                    best = d;
                    savedNormal = hitNormal;
                    savedSlip = hitSlip;
                    savedPoint = hitPoint;
                    savedCollider = hitCollider;
                    hit = true;
                }
            }
            passing = false;
            hitNormal = savedNormal;
            hitSlip = savedSlip;
            hitPoint = savedPoint;
            hitCollider = savedCollider;
            return hit;
        }

        private static Vector3 StillOn(HeldShape held, int which, Vector3 last, Quaternion lastTurn, Vector3 now, Quaternion turn)
        {
            if (held != null && which >= 0 && which < held.at.Length)
            {
                return (last + lastTurn * held.at[which]) - (now + turn * held.at[which]);
            }
            return last - now;
        }

        private bool IterativeCollisionSphereCast(Vector3 startPosition, float sphereRadius, Vector3 movementVector, float precision, out Vector3 endPosition, bool singleHand)
        {
            RaycastHit hitInfo;
            float r = sphereRadius * precision;
            if (CollisionsSphereCast(startPosition, r, movementVector, precision, out endPosition, out hitInfo))
            {
                Vector3 first = endPosition;
                Surface surface = hitInfo.collider.GetComponent<Surface>();
                float slide;
                if (slides)
                {
                    slide = 1f;
                }
                else if (surface != null)
                {
                    slide = surface.slipPercentage;
                }
                else if (singleHand)
                {
                    slide = 0.001f;
                }
                else
                {
                    slide = defaultSlideFactor;
                }
                hitSlip = surface != null ? surface.slipPercentage : 0f;
                hitNormal = hitInfo.normal;
                hitPoint = hitInfo.point;
                hitCollider = hitInfo.collider;
                Vector3 target = startPosition + movementVector;
                Vector3 slideMove = Vector3.ProjectOnPlane(target - first, hitInfo.normal) * slide;
                if (CollisionsSphereCast(endPosition, sphereRadius, slideMove, precision * precision, out endPosition, out hitInfo))
                {
                    return true;
                }
                Vector3 slid = first + slideMove;
                if (CollisionsSphereCast(slid, sphereRadius, target - slid, precision * precision * precision, out endPosition, out hitInfo))
                {
                    return true;
                }
                endPosition = first;
                return true;
            }
            if (CollisionsSphereCast(startPosition, r * 0.66f, movementVector.normalized * (r * 0.34f + movementVector.magnitude), precision * 0.66f, out endPosition, out hitInfo))
            {
                endPosition = startPosition;
                Surface surface = hitInfo.collider.GetComponent<Surface>();
                hitSlip = surface != null ? surface.slipPercentage : 0f;
                hitNormal = hitInfo.normal;
                hitPoint = hitInfo.point;
                hitCollider = hitInfo.collider;
                return true;
            }
            endPosition = Vector3.zero;
            return false;
        }

        private bool CollisionsSphereCast(Vector3 startPosition, float sphereRadius, Vector3 movementVector, float precision, out Vector3 finalPosition, out RaycastHit hitInfo)
        {
            RaycastHit inner;
            float distance = movementVector.magnitude;
            float r = sphereRadius * precision;
            if (SphereCast(startPosition, r, movementVector, out hitInfo, (1f - precision) * sphereRadius + distance, locomotionEnabledLayers.value))
            {
                finalPosition = hitInfo.point + hitInfo.normal * sphereRadius;
                Vector3 dir = finalPosition - startPosition;
                float extra = (1f - precision * precision) * sphereRadius;
                if (SphereCast(startPosition, r * precision, dir, out inner, extra + dir.magnitude, locomotionEnabledLayers.value))
                {
                    finalPosition = startPosition + dir.normalized * Mathf.Max(hitInfo.distance - extra, 0f);
                    hitInfo = inner;
                }
                else if (Raycast(startPosition, dir, out inner, r * precision * 0.999f + dir.magnitude, locomotionEnabledLayers.value))
                {
                    finalPosition = startPosition;
                    hitInfo = inner;
                }
                return true;
            }
            if (Raycast(startPosition, movementVector, out hitInfo, r * 0.999f + distance, locomotionEnabledLayers.value))
            {
                finalPosition = startPosition;
                return true;
            }
            finalPosition = Vector3.zero;
            return false;
        }

        private Vector3 Touch(Vector3 move, out float slip, out Vector3 normal)
        {
            slip = Mathf.Clamp01(hitSlip);
            normal = hitNormal;
            Rigidbody rb = playerRigidBody;
            if (slip <= 0f)
            {
                rb.linearVelocity = Vector3.zero;
                return move;
            }
            rb.linearVelocity = Vector3.ProjectOnPlane(rb.linearVelocity, normal) * slip;
            float into = Vector3.Dot(move, normal);
            float keep = into;
            if (into <= 0f)
            {
                keep = into * (1f - slip);
            }
            return normal * keep + Vector3.ProjectOnPlane(move, normal) * (1f - slip);
        }

        // Pushing off a slippery surface: the swing into it becomes speed out of it (capped like a jump).
        private void PushOff(Vector3 normal)
        {
            float push = Vector3.Dot(normal, denormalizedVelocityAverage);
            if (push <= velocityLimit)
            {
                return;
            }
            Vector3 along = Vector3.ProjectOnPlane(playerRigidBody.linearVelocity, normal);
            float speed = push * jumpMultiplier;
            if (!(speed < maxJumpSpeed))
            {
                speed = maxJumpSpeed;
            }
            speed *= GillaHotBarrel.YouFaster;
            playerRigidBody.linearVelocity = along + normal * speed;
        }

        public bool IsHandTouching(bool forLeftHand)
        {
            return forLeftHand ? wasLeftHandTouching : wasRightHandTouching;
        }

        public void Slow(float keep)
        {
            playerRigidBody.linearVelocity = playerRigidBody.linearVelocity * keep;
            denormalizedVelocityAverage = denormalizedVelocityAverage * keep;
            for (int i = 0; i < velocityHistory.Length; i++)
            {
                velocityHistory[i] = velocityHistory[i] * keep;
            }
        }

        public void Launch(Vector3 velocity, float seconds)
        {
            InitializeValues();
            playerRigidBody.linearVelocity = velocity;
            launchedUntil = Time.time + seconds;
        }

        // Hands touch nothing for that long (no reset, unlike Launch); a longer time already set stays.
        public void HandsFree(float seconds)
        {
            float until = Time.time + seconds;
            launchedUntil = launchedUntil > until ? launchedUntil : until;
        }
    }
}
