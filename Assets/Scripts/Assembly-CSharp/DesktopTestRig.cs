// ORIGINAL PROJECT ATTRIBUTION
// Project made by Tdiz (https://github.com/Tdiz-1). This notice must not be removed.
// Please preserve the original developer credits and attribution.
// This project contains substantial restoration, development,
// optimization, and implementation work by the credited developer.
// Future modifications and contributions should retain existing
// attribution and acknowledge the original work.

// Rebuilt from the decompiled build (ISIL).
// Desktop controls for testing in the editor without a headset (the build's small rig): right mouse
// looks, WASD / the arrow keys slide the player along where the head faces at a fixed height (in cave
// water also up and down: Space up, C or Left Ctrl down, and at 70% speed), and the hands float in front
// of the head (Q / E reach them forward). It switches the VR locomotion off while it drives, and hands
// everything back if a headset reports in. Outside the editor it turns itself off.
// GorillaSim (the WASD sim) turns this rig off when it starts, so the two never fight.
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.XR;

public class DesktopTestRig : MonoBehaviour
{
    public Transform head;
    public Transform leftHand;
    public Transform rightHand;
    public float moveSpeed = 2.5f;
    public float lookSpeed;

    private float yaw;
    private float pitch;
    private bool active;
    private bool stoppedLocomotion;
    private static readonly Quaternion GripFromAim = Quaternion.Euler(-60f, 0f, 0f);

    private void Start()
    {
        if (!Application.isEditor)
        {
            enabled = false;
            return;
        }
        bool headset = InputDevices.GetDeviceAtXRNode(XRNode.Head).isValid;
        active = !headset;
        if (headset)
        {
            enabled = false;
            return;
        }
        GorillaLocomotion.Player vr = GetComponent<GorillaLocomotion.Player>();
        if (vr != null && vr.enabled)
        {
            vr.enabled = false;   // arm-swing locomotion would fight the keyboard
            stoppedLocomotion = true;
        }
        if (head != null)
        {
            head.localPosition = new Vector3(0f, 1.5f, 0f);
            yaw = head.localEulerAngles.y;
        }
        Debug.Log("[DesktopTestRig] no headset detected - desktop controls on (right mouse = look, WASD = move, V = fake shouting).");
    }

    private void Update()
    {
        if (!active) return;
        if (InputDevices.GetDeviceAtXRNode(XRNode.Head).isValid)
        {
            HandBack();
            return;
        }
        if (head == null || GillaFreecam.On) return;
        Keyboard kb = Keyboard.current;
        Mouse mouse = Mouse.current;

        // Look: hold the right mouse button.
        if (mouse != null && mouse.rightButton.isPressed)
        {
            Vector2 d = mouse.delta.ReadValue();
            yaw += d.x * 0.1f * lookSpeed;
            pitch = Mathf.Clamp(pitch - d.y * 0.1f * lookSpeed, -85f, 85f);
        }
        head.localRotation = Quaternion.Euler(pitch, yaw, 0f);

        // Move: along where the head faces.
        float f = 0f, r = 0f;
        if (kb != null)
        {
            if (kb.wKey.isPressed || kb.upArrowKey.isPressed) f += 1f;
            if (kb.sKey.isPressed || kb.downArrowKey.isPressed) f -= 1f;
            if (kb.dKey.isPressed || kb.rightArrowKey.isPressed) r += 1f;
            if (kb.aKey.isPressed || kb.leftArrowKey.isPressed) r -= 1f;
        }
        Vector3 forward = head.forward;
        Vector3 right = head.right;
        bool water = GillaCaveWater.InWater;
        Vector3 move = new Vector3(forward.x * f + right.x * r, 0f, forward.z * f + right.z * r);
        if (water)
        {
            // In water it swims: up and down along the head too, Space up, C or Left Ctrl down.
            move.y = forward.y * f + right.y * r;
            if (kb != null)
            {
                if (kb.spaceKey.isPressed) move.y += 1f;
                if (kb.cKey.isPressed || kb.leftCtrlKey.isPressed) move.y -= 1f;
            }
        }
        if (move.sqrMagnitude > 1f) move = move.normalized;
        float speed = water ? moveSpeed * 0.7f : moveSpeed;
        transform.position += move * speed * Time.deltaTime;

        // Hands float in front of the head; Q and E reach them forward.
        float leftReach = 0.45f, rightReach = 0.45f;
        if (kb != null)
        {
            if (kb.qKey.isPressed) leftReach = 0.75f;
            if (kb.eKey.isPressed) rightReach = 0.75f;
        }
        if (leftHand != null)
        {
            leftHand.position = head.position + head.rotation * new Vector3(-0.25f, -0.35f, leftReach);
            leftHand.rotation = head.rotation * GripFromAim;
        }
        if (rightHand == null) return;
        rightHand.position = head.position + head.rotation * new Vector3(0.25f, -0.35f, rightReach);
        rightHand.rotation = head.rotation * GripFromAim;
    }

    // A headset reported in: give the VR locomotion back and stand down.
    private void HandBack()
    {
        active = false;
        GorillaLocomotion.Player vr = GetComponent<GorillaLocomotion.Player>();
        if (vr != null && stoppedLocomotion)
        {
            vr.enabled = true;
            vr.InitializeValues();
        }
        stoppedLocomotion = false;
        enabled = false;
        Debug.Log("[DesktopTestRig] headset reported in - desktop controls off, the headset has the hands.");
    }
}
