// ORIGINAL PROJECT ATTRIBUTION
// Project made by Tdiz (https://github.com/Tdiz-1). This notice must not be removed.
// Please preserve the original developer credits and attribution.
// This project contains substantial restoration, development,
// optimization, and implementation work by the credited developer.
// Future modifications and contributions should retain existing
// attribution and acknowledge the original work.

// Desktop (no headset) controls: WASD / jump / fly / noclip simulation of gorilla arm-swing movement, ported from the
// user's LethalApe "GorillaSim" (WASDPlayer.cs). It moves the hand targets and lets the real GorillaLocomotion.Player
// move the ape, like the VR game. Gilla's own interactions are kept: clicking (Z mode) puts the nearest hand's finger on
// what you click, so Gilla's buttons/keys (PressKey, GillaDoorButton, ...) press themselves with their own click sound
// and finger animation and open doors exactly as in VR; grips pick up items / are a monster's grab.
// Runs on PC (editor, Windows/Mac/Linux) when no headset is active; on Quest it switches itself off.
//
// Keys: WASD move, Shift sprint, Space jump, Left Ctrl crouch, hold right mouse to look, F fly (WASD/Space/Ctrl,
// Shift faster), N noclip while flying, Z toggles click mode (left click presses what's under the cursor),
// mouse forward/back side buttons + scroll steer the left/right hand, left click (outside click mode) grips both hands,
// Q grips left, E grips right, R lights held dynamite (GillaDynamite), M opens the mod menu in front of you
// (ModMenu.Desk), the mouse wheel turns a shop's drum while you're at it (CosmeticTerminal.Desk).
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.XR;

public class GorillaSim : MonoBehaviour
{
    [Header("References")]
    public GorillaLocomotion.Player GorillaPlayer;
    public Transform cameraTransform;
    public List<Collider> collidersToToggle;

    [Header("Camera Settings")]
    public float mouseSensitivity = 120f;
    public float rotationSmoothTime = 0.05f;

    [Header("Hand Settings")]
    public float handMoveSpeed = 4f;
    public float handReachDistance = 1.5f;
    public float handArcHeight = 1f;
    public float pullbackForce = 1.5f;
    public float manualHandReachSpeed = 0.1f;
    public float manualHandMoveSpeed = 5f;
    public float handReturnSpeed = 12f;
    public Vector3 leftHandRestOffset = new Vector3(-0.3f, -0.5f, 0.3f);
    public Vector3 rightHandRestOffset = new Vector3(0.3f, -0.5f, 0.3f);

    [Header("Idle")]
    public float idleBreathingSpeed = 1.5f;
    public float idleBreathingAmount = 0.05f;
    [Tooltip("Standing still (and flying), the hands rest this much higher and further forward than the walking rest offsets, " +
             "so they hang in front instead of being pressed into the floor (Gilla's rig origin is at the feet). Walking still arcs them down to the ground.")]
    public Vector3 idleHandLift = new Vector3(0f, 1.25f, 0.2f);
    [Tooltip("Walking, the furthest a hand swings forward or back from its rest offset (m). Sprinting allows 25% more.")]
    public float maxStride = 0.45f;
    [Tooltip("Walking: how fast the hands step (radians a second round one step; sprint is 1.6x).")]
    public float stepSpeed = 9f;
    [Tooltip("Walking: how far a planted hand presses into the floor (the push that walks you).")]
    public float plantPress = 0.04f;

    [Header("Jumping")]
    public float jumpWindupHeight = 0.3f;
    public float jumpSlamSpeed = 15f;

    [Header("Movement")]
    public float rotationSpeed = 2f;
    public float raycastDistance = 100f;
    public float crouchHeight = 0.5f;
    public float crouchSpeed = 4f;

    [Header("Flying Settings")]
    public float flySpeed = 10f;
    public float flySprintMultiplier = 2f;
    public float flyAcceleration = 5f;

    [Header("Raycast Button Settings")]
    public GameObject cursorSpherePrefab;
    public float cursorSphereSize = 0.1f;
    public Color cursorSphereColor = Color.yellow;
    public float buttonLockDistance = 2f;

    [Header("Gilla")]
    [Tooltip("Eye height used when there's no headset tracking the camera (metres above the rig).")]
    public float desktopEyeHeight = 1.5f;
    [Tooltip("How far past the clicked point the finger goes, so Gilla's buttons register the press.")]
    public float pressDepth = 0.04f;

    private Vector2 rotationVelocity;
    private Vector2 targetRotation;
    private Rigidbody playerRigidbody;
    private Vector3 leftHandTarget, rightHandTarget;
    private Vector3 leftHandPrevTarget, rightHandPrevTarget;
    private float movementCycle = 0f;
    private float idleBreathingCycle = 0f;
    private bool isMoving = false;
    private bool isJumping = false;
    private float jumpPhase = 0f;
    private bool isControllingLeftHand = false;
    private bool isControllingRightHand = false;
    private float leftHandManualReach = 0f;
    private float rightHandManualReach = 0f;
    private bool isFlying = false;
    private bool noclip = false;
    private Vector3 currentFlyVelocity = Vector3.zero;
    private int defaultLocomotionLayers;
    private int nothingLocomotionLayers;
    private Vector3 rotationVector = Vector3.zero;
    private float currentHandMoveSpeed = 0f;
    private float defaultCameraY;
    private float targetCameraY;
    private bool raycastClickingEnabled = false;
    private GameObject cursorSphere;
    private bool active;
    private bool jumpQueued;          // Space this frame, for the next walking step
    private float scrollQueued;       // mouse wheel since the last walking step (manual hand reach)

    // The desktop controls were tuned in the editor at about 45 frames a second (Play started in Main). Run per frame
    // much faster (Play started from the Loading scene leaves the editor drawing far less: ~120), the locomotion read
    // the body's speed off 50 Hz physics on only some frames, so it flickered: the hands touched less and the ape
    // bounced, got flung or stuck; the per-frame mouse look also turned 2.6x slower. So the walking (hands and the
    // locomotion's step) runs in FixedUpdate, once per physics step, the same at any frame rate; the easing and the
    // mouse look go by time, set to match how they felt at 45 fps. No frame cap. Headsets never get here (Start).
    private const float TunedFps = 45f;

    // The share of the way to its target a hand moves this frame: what Lerp(.., Time.deltaTime * speed) gave at 45 fps,
    // the same per second at any frame rate.
    private static float Ease(float speed)
    {
        float perFrame = speed / TunedFps;
        if (perFrame >= 1f) return 1f;
        return 1f - Mathf.Pow(1f - perFrame, Time.deltaTime * TunedFps);
    }
    private bool pressing;            // a hand is held on a clicked point (Gilla's buttons press themselves)
    private bool pressLeft;
    private Vector3 pressPoint;

    private static bool OnPc
    {
        get
        {
            if (Application.isEditor) return true;
            RuntimePlatform p = Application.platform;
            return p == RuntimePlatform.WindowsPlayer || p == RuntimePlatform.LinuxPlayer || p == RuntimePlatform.OSXPlayer;
        }
    }

    private static bool Held
    {
        get { KillCam cam = KillCam.Local; return cam != null && cam.Busy; }
    }

    void Start()
    {
        // No keyboard/mouse yet is fine: Update waits for them (e.g. plugged in later), so only these switch it off.
        if (!OnPc || GorillaPlayer == null || cameraTransform == null)
        {
            enabled = false;
            return;
        }
        if (InputDevices.GetDeviceAtXRNode(XRNode.Head).isValid)
        {
            enabled = false;   // a headset is in use: leave VR movement alone
            return;
        }
        active = true;
        DesktopOn = true;
        GorillaPlayer.steppedByDesktop = true;
        // The first idle lift that was saved into the scene left the hands under the floor: use the corrected one.
        if (idleHandLift == new Vector3(0f, 0.6f, 0.15f)) idleHandLift = new Vector3(0f, 1.25f, 0.2f);
        // The old desktop rig (if present) would fight these controls.
        DesktopTestRig old = GetComponent<DesktopTestRig>();
        if (old != null) old.enabled = false;
        if (!GorillaPlayer.enabled) GorillaPlayer.enabled = true;

        playerRigidbody = GorillaPlayer.GetComponent<Rigidbody>();
        if (cameraTransform.localPosition.y < 0.2f)
        {
            // no tracking: stand the camera at eye height
            Vector3 lp = cameraTransform.localPosition;
            cameraTransform.localPosition = new Vector3(lp.x, desktopEyeHeight, lp.z);
        }
        defaultCameraY = cameraTransform.localPosition.y;
        targetCameraY = defaultCameraY;
        targetRotation.y = GorillaPlayer.transform.eulerAngles.y;
        rotationVector.y = targetRotation.y;

        leftHandTarget = GorillaPlayer.transform.position + GorillaPlayer.transform.TransformDirection(leftHandRestOffset);
        rightHandTarget = GorillaPlayer.transform.position + GorillaPlayer.transform.TransformDirection(rightHandRestOffset);
        leftHandPrevTarget = leftHandTarget;
        rightHandPrevTarget = rightHandTarget;

        defaultLocomotionLayers = GorillaPlayer.locomotionEnabledLayers;
        nothingLocomotionLayers = LayerMask.GetMask("Nothing");
        CreateCursorSphere();
        Debug.Log("[GorillaSim] no headset - desktop controls on (WASD, Space jump, Shift sprint, Ctrl crouch, RMB look, F fly, N noclip, Z click mode, mouse side buttons steer hands, LMB/Q/E grip).");
    }

    private void CreateCursorSphere()
    {
        if (cursorSpherePrefab != null)
        {
            cursorSphere = Instantiate(cursorSpherePrefab);
        }
        else
        {
            cursorSphere = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            var c = cursorSphere.GetComponent<Collider>();
            if (c != null) Destroy(c);        // never let the cursor press or block anything
        }
        cursorSphere.name = "GorillaSim Cursor";
        cursorSphere.transform.localScale = Vector3.one * cursorSphereSize;
        var renderer = cursorSphere.GetComponent<Renderer>();
        if (renderer != null && cursorSpherePrefab == null)
        {
            Shader s = Shader.Find("Universal Render Pipeline/Unlit");
            if (s != null)
            {
                renderer.material = new Material(s);
                renderer.material.SetColor("_BaseColor", cursorSphereColor);
            }
            renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        }
        cursorSphere.SetActive(false);
    }

    private static bool HasInput
    {
        get { return Keyboard.current != null && Mouse.current != null; }
    }

    /// <summary>The desktop player is flying or noclipping (GillaOutOfMap leaves them alone meanwhile).</summary>
    public static bool FlyingOrNoclip { get; private set; }

    /// <summary>Desktop controls are on (PC, no headset): the mod menu shows in front of the camera, the shop's
    /// drum turns with the mouse wheel.</summary>
    public static bool DesktopOn { get; private set; }

    void Update()
    {
        if (!active || !HasInput) return;
        if (GillaFreecam.On || Held)
        {
            // the free camera / kill camera owns the head, hands and body for now
            MonsterPlayer.TestGrips = 0;
            GillaSticks.DeskLeft = Vector2.zero;
            if (cursorSphere != null) cursorSphere.SetActive(false);
            pressing = false;
            return;
        }

        HandleToggles();
        FlyingOrNoclip = isFlying || noclip;

        if (Keyboard.current.zKey.wasPressedThisFrame)
        {
            raycastClickingEnabled = !raycastClickingEnabled;
            if (!raycastClickingEnabled) { cursorSphere.SetActive(false); pressing = false; }
            Debug.Log("[GorillaSim] click mode " + (raycastClickingEnabled ? "ENABLED" : "DISABLED"));
        }

        isControllingLeftHand = Mouse.current.forwardButton.isPressed;
        isControllingRightHand = Mouse.current.backButton.isPressed;

        if (!isFlying)
        {
            targetCameraY = Keyboard.current.leftCtrlKey.isPressed ? defaultCameraY - crouchHeight : defaultCameraY;
            cameraTransform.localPosition = Vector3.Lerp(
                cameraTransform.localPosition,
                new Vector3(cameraTransform.localPosition.x, targetCameraY, cameraTransform.localPosition.z),
                Time.deltaTime * crouchSpeed);
        }

        if (Keyboard.current.spaceKey.wasPressedThisFrame) jumpQueued = true;
        scrollQueued += Mouse.current.scroll.y.ReadValue();
        HandleClicking();
        HandleCameraRotation();
        HandleGrips();
    }

    // One walking step (in FixedUpdate): where the hands go, then the locomotion moves you by them.
    private void WalkStep()
    {
        leftHandPrevTarget = leftHandTarget;
        rightHandPrevTarget = rightHandTarget;

        if (isFlying) FreezeHandsAtRest();
        else if (isControllingLeftHand || isControllingRightHand) HandleManualHandControl();
        else HandleNormalMovement();
        jumpQueued = false;
        scrollQueued = 0f;
        // a pressing hand stays on its clicked point (click mode)
        if (pressing)
        {
            if (pressLeft) leftHandTarget = pressPoint;
            else rightHandTarget = pressPoint;
        }

        currentHandMoveSpeed = Mathf.Lerp(currentHandMoveSpeed, handMoveSpeed, Time.deltaTime * 2f);
        // Both hands ease from where they are (the left used to ease from its physics follower, which drags on the
        // floor, so it jumped between the two every frame: the left-hand glitch).
        float ease = Ease(currentHandMoveSpeed);
        GorillaPlayer.leftHandTransform.position = Vector3.Lerp(GorillaPlayer.leftHandTransform.position, leftHandTarget, ease);
        GorillaPlayer.rightHandTransform.position = Vector3.Lerp(GorillaPlayer.rightHandTransform.position, rightHandTarget, ease);
        // a hand whose arm is off stays at its stump (GillaStumps)
        Vector3 stump;
        if (GillaStumps.Off(0) && GillaStumps.Stump(0, out stump))
        {
            leftHandTarget = stump;
            GorillaPlayer.leftHandTransform.position = stump;
        }
        if (GillaStumps.Off(1) && GillaStumps.Stump(1, out stump))
        {
            rightHandTarget = stump;
            GorillaPlayer.rightHandTransform.position = stump;
        }
        // hands face where you look, like holding controllers
        Quaternion aim = cameraTransform.rotation * Quaternion.Euler(-60f, 0f, 0f);
        GorillaPlayer.leftHandTransform.rotation = aim;
        GorillaPlayer.rightHandTransform.rotation = aim;
    }

    void FixedUpdate()
    {
        if (!active) return;
        bool own = HasInput && !GillaFreecam.On && !Held;   // the free camera / kill camera own the hands meanwhile
        if (own && isFlying) HandleKinematicFlying();
        if (own) WalkStep();
        if (GorillaPlayer != null && GorillaPlayer.isActiveAndEnabled) GorillaPlayer.DesktopStep(Time.fixedDeltaTime);
    }

    // Gilla grips: pick up items and body parts, a monster's grab; WASD is also the left stick (a walking monster).
    private void HandleGrips()
    {
        // left click is for the mod menu while it's in front of you (ModMenu.DeskShowing), not a grip
        bool click = !raycastClickingEnabled && !ModMenu.DeskShowing && Mouse.current.leftButton.isPressed;
        bool gl = (click || Keyboard.current.qKey.isPressed) && !GillaStumps.Off(0);
        bool gr = (click || Keyboard.current.eKey.isPressed) && !GillaStumps.Off(1);
        MonsterPlayer.TestGrips = (gl ? 1 : 0) | (gr ? 2 : 0);
        float v = (Keyboard.current.wKey.isPressed ? 1f : 0f) - (Keyboard.current.sKey.isPressed ? 1f : 0f);
        float h = (Keyboard.current.dKey.isPressed ? 1f : 0f) - (Keyboard.current.aKey.isPressed ? 1f : 0f);
        GillaSticks.DeskOn = true;
        GillaSticks.DeskLeft = Vector2.ClampMagnitude(new Vector2(h, v), 1f);
    }

    // Click mode: the nearer hand puts its finger on the clicked point and holds it there while the button is down,
    // so whatever is there (keys, door buttons, screens) is pressed by Gilla's own touch logic, sounds and all.
    private void HandleClicking()
    {
        if (!raycastClickingEnabled) return;
        if (ModMenu.DeskShowing) { cursorSphere.SetActive(false); pressing = false; return; }
        Camera cam = Camera.main;
        if (cam == null) return;
        if (Mouse.current.leftButton.wasPressedThisFrame)
        {
            Ray ray = cam.ScreenPointToRay(Mouse.current.position.ReadValue());
            if (Physics.Raycast(ray, out RaycastHit hit, raycastDistance, ~0, QueryTriggerInteraction.Collide))
            {
                cursorSphere.SetActive(true);
                cursorSphere.transform.position = hit.point;
                if (Vector3.Distance(cameraTransform.position, hit.point) <= buttonLockDistance)
                {
                    pressing = true;
                    Vector3 local = cameraTransform.InverseTransformPoint(hit.point);
                    pressLeft = local.x < 0f;
                    pressPoint = hit.point + ray.direction * pressDepth;
                }
            }
        }
        if (Mouse.current.leftButton.wasReleasedThisFrame)
        {
            cursorSphere.SetActive(false);
            pressing = false;
        }
    }

    private void HandleToggles()
    {
        if (Keyboard.current.fKey.wasPressedThisFrame)
        {
            isFlying = !isFlying;
            if (isFlying)
            {
                playerRigidbody.linearVelocity = Vector3.zero;   // before going kinematic (no velocity on a kinematic body)
                playerRigidbody.isKinematic = true;
                playerRigidbody.useGravity = false;
                currentFlyVelocity = Vector3.zero;
                if (!noclip) { noclip = true; ToggleNoClip(true); }
                FreezeHandsAtRest();
            }
            else
            {
                playerRigidbody.isKinematic = false;
                playerRigidbody.useGravity = true;
                if (noclip) { noclip = false; ToggleNoClip(false); }
            }
        }

        if (Keyboard.current.nKey.wasPressedThisFrame)
        {
            if (isFlying || noclip)
            {
                noclip = !noclip;
                ToggleNoClip(noclip);
            }
        }
    }

    private void ToggleNoClip(bool state)
    {
        if (collidersToToggle != null)
            foreach (var col in collidersToToggle)
                if (col != null) col.enabled = !state;
        if (playerRigidbody != null) playerRigidbody.detectCollisions = !state;
        if (GorillaPlayer != null) GorillaPlayer.locomotionEnabledLayers = state ? nothingLocomotionLayers : defaultLocomotionLayers;
    }

    private void HandleKinematicFlying()
    {
        Vector3 moveDir = Vector3.zero;
        if (Keyboard.current.wKey.isPressed) moveDir += cameraTransform.forward;
        if (Keyboard.current.sKey.isPressed) moveDir -= cameraTransform.forward;
        if (Keyboard.current.aKey.isPressed) moveDir -= cameraTransform.right;
        if (Keyboard.current.dKey.isPressed) moveDir += cameraTransform.right;
        if (Keyboard.current.spaceKey.isPressed) moveDir += cameraTransform.up;
        if (Keyboard.current.leftCtrlKey.isPressed) moveDir -= cameraTransform.up;
        moveDir.Normalize();
        float speed = Keyboard.current.leftShiftKey.isPressed ? flySpeed * flySprintMultiplier : flySpeed;
        Vector3 targetVelocity = moveDir * speed;
        currentFlyVelocity = Vector3.Lerp(currentFlyVelocity, targetVelocity, Time.fixedDeltaTime * flyAcceleration);
        playerRigidbody.MovePosition(playerRigidbody.position + currentFlyVelocity * Time.fixedDeltaTime);
    }

    private void FreezeHandsAtRest()
    {
        leftHandTarget = RestPoint(leftHandRestOffset);
        rightHandTarget = RestPoint(rightHandRestOffset);
    }

    private void HandleManualHandControl()
    {
        Camera cam = Camera.main;
        float scrollDelta = scrollQueued * manualHandReachSpeed;
        if (isControllingLeftHand && cam != null)
        {
            leftHandManualReach = Mathf.Clamp(leftHandManualReach + scrollDelta, -2f, 5f);
            Ray ray = cam.ScreenPointToRay(Mouse.current.position.ReadValue());
            Vector3 targetPos = ray.origin + ray.direction * (handReachDistance + leftHandManualReach);
            leftHandTarget = Vector3.Lerp(leftHandTarget, targetPos, Ease(manualHandMoveSpeed));
        }
        else
        {
            leftHandTarget = RestPoint(leftHandRestOffset);
        }
        if (isControllingRightHand && cam != null)
        {
            rightHandManualReach = Mathf.Clamp(rightHandManualReach + scrollDelta, -2f, 5f);
            Ray ray = cam.ScreenPointToRay(Mouse.current.position.ReadValue());
            Vector3 targetPos = ray.origin + ray.direction * (handReachDistance + rightHandManualReach);
            rightHandTarget = Vector3.Lerp(rightHandTarget, targetPos, Ease(manualHandMoveSpeed));
        }
        else
        {
            rightHandTarget = RestPoint(rightHandRestOffset);
        }
    }

    private void HandleNormalMovement()
    {
        Vector3 moveDirection = Vector3.zero;
        bool hasInput = false;
        if (Keyboard.current.wKey.isPressed) { moveDirection += cameraTransform.forward; hasInput = true; }
        if (Keyboard.current.sKey.isPressed) { moveDirection -= cameraTransform.forward; hasInput = true; }
        if (Keyboard.current.aKey.isPressed) { moveDirection -= cameraTransform.right; hasInput = true; }
        if (Keyboard.current.dKey.isPressed) { moveDirection += cameraTransform.right; hasInput = true; }
        moveDirection.y = 0;
        moveDirection.Normalize();
        isMoving = hasInput && moveDirection.magnitude > 0.1f;
        bool isSprinting = Keyboard.current.leftShiftKey.isPressed;

        if (jumpQueued && !isJumping)
        {
            isJumping = true;
            jumpPhase = 0f;
        }

        if (isJumping) HandleJump();
        else if (isMoving)
        {
            float speedMultiplier = isSprinting ? 1.6f : 1f;
            movementCycle += Time.deltaTime * stepSpeed * speedMultiplier;
            leftHandTarget = StepTarget(leftHandRestOffset, moveDirection, movementCycle, isSprinting);
            rightHandTarget = StepTarget(rightHandRestOffset, moveDirection, movementCycle + Mathf.PI, isSprinting);
        }
        else
        {
            HandleIdleBreathing();
        }
    }

    private void HandleJump()
    {
        jumpPhase += Time.deltaTime * jumpSlamSpeed;
        Vector3 restPosLeft = RestPoint(leftHandRestOffset);
        Vector3 restPosRight = RestPoint(rightHandRestOffset);
        if (jumpPhase < 0.5f)
        {
            float windupCurve = Mathf.Sin(jumpPhase / 0.5f * Mathf.PI * 0.5f);
            leftHandTarget = restPosLeft + Vector3.up * (windupCurve * jumpWindupHeight);
            rightHandTarget = restPosRight + Vector3.up * (windupCurve * jumpWindupHeight);
        }
        else if (jumpPhase < 1f)
        {
            float slamProgress = (jumpPhase - 0.5f) / 0.5f;
            float slamCurve = slamProgress * slamProgress;
            Vector3 slamTarget = restPosLeft + Vector3.down * (slamCurve * jumpWindupHeight * 2f);
            leftHandTarget = Vector3.Lerp(restPosLeft + Vector3.up * jumpWindupHeight, slamTarget, slamProgress);
            slamTarget = restPosRight + Vector3.down * (slamCurve * jumpWindupHeight * 2f);
            rightHandTarget = Vector3.Lerp(restPosRight + Vector3.up * jumpWindupHeight, slamTarget, slamProgress);
        }
        else
        {
            isJumping = false;
            jumpPhase = 0f;
        }
    }

    private void HandleIdleBreathing()
    {
        idleBreathingCycle += Time.deltaTime * idleBreathingSpeed;
        Vector3 restPosLeft = RestPoint(leftHandRestOffset);
        Vector3 restPosRight = RestPoint(rightHandRestOffset);
        leftHandTarget = restPosLeft + Vector3.up * (Mathf.Sin(idleBreathingCycle) * idleBreathingAmount);
        rightHandTarget = restPosRight + Vector3.up * (Mathf.Sin(idleBreathingCycle + 0.5f) * idleBreathingAmount);
        movementCycle = 0f;
    }

    // Where a hand rests: its rest offset lifted (idleHandLift) from the rig's origin. The camera sits defaultCameraY
    // (1.5) over that origin, so the bare rest offset (y -0.45) is ~2 m under your eyes, far into the floor: walking
    // there made GorillaLocomotion push the ape up until both arms were stretched to maxArmLength.
    private Vector3 RestPoint(Vector3 restOffset)
    {
        return GorillaPlayer.transform.position + GorillaPlayer.transform.TransformDirection(restOffset + idleHandLift);
    }

    // One hand's place in a walking step (phase: radians round the step). Half the step it's planted: pressed just
    // into the floor at the rest height and swept from in front to behind, which pushes you along (the locomotion
    // moves the body by how far a touching hand slides). The other half it's lifted over and brought forward again.
    // The two hands are half a step apart, so one is always down.
    private Vector3 StepTarget(Vector3 restOffset, Vector3 moveDir, float phase, bool isSprinting)
    {
        float u = Mathf.Repeat(phase, 2f * Mathf.PI) / (2f * Mathf.PI);
        float cap = isSprinting ? maxStride * 1.25f : maxStride;
        float half = Mathf.Min(handReachDistance * (isSprinting ? 1.3f : 1f), cap);
        float lift = Mathf.Max(handArcHeight, 0.06f) * (isSprinting ? 1.25f : 1f);
        float along, up;
        if (u < 0.5f)
        {
            along = Mathf.Lerp(half, -half, u / 0.5f);
            up = -plantPress;
        }
        else
        {
            float k = (u - 0.5f) / 0.5f;
            along = Mathf.Lerp(-half, half, 0.5f - 0.5f * Mathf.Cos(k * Mathf.PI));
            up = Mathf.Sin(k * Mathf.PI) * lift;
        }
        return RestPoint(restOffset) + moveDir * along + Vector3.up * up;
    }

    private void HandleCameraRotation()
    {
        if (Mouse.current.rightButton.isPressed)
        {
            Cursor.lockState = CursorLockMode.Locked;
            Cursor.visible = false;
            // the mouse's movement this frame is already per frame: scaled as it was at 45 fps, not by this frame's time
            Vector2 mouseDelta = Mouse.current.delta.ReadValue() * mouseSensitivity * (1f / TunedFps);
            targetRotation.x -= mouseDelta.y;
            targetRotation.y += mouseDelta.x;
            targetRotation.x = Mathf.Clamp(targetRotation.x, -85f, 85f);
            rotationVector.x = Mathf.SmoothDamp(rotationVector.x, targetRotation.x, ref rotationVelocity.x, rotationSmoothTime);
            rotationVector.y = Mathf.SmoothDamp(rotationVector.y, targetRotation.y, ref rotationVelocity.y, rotationSmoothTime);
            // Turn the body through its rigidbody: writing the transform of an interpolated body every frame pushes
            // its older (interpolated) position back into physics and undoes movement (flying crawled while looking).
            Quaternion yaw = Quaternion.Euler(0f, rotationVector.y, 0f);
            if (playerRigidbody != null) playerRigidbody.rotation = yaw;
            else GorillaPlayer.transform.rotation = yaw;
            cameraTransform.localRotation = Quaternion.Euler(rotationVector.x, 0f, 0f);
        }
        else
        {
            Cursor.lockState = CursorLockMode.None;
            Cursor.visible = true;
        }
    }

    private void OnDisable()
    {
        FlyingOrNoclip = false;
        DesktopOn = false;
        if (active)
        {
            if (GorillaPlayer != null) GorillaPlayer.steppedByDesktop = false;   // the locomotion steps itself again
            Cursor.lockState = CursorLockMode.None;
            Cursor.visible = true;
            MonsterPlayer.TestGrips = 0;
        }
    }
}
