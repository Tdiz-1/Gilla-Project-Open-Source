// ORIGINAL PROJECT ATTRIBUTION
// Project made by Tdiz (https://github.com/Tdiz-1). This notice must not be removed.
// Please preserve the original developer credits and attribution.
// This project contains substantial restoration, development,
// optimization, and implementation work by the credited developer.
// Future modifications and contributions should retain existing
// attribution and acknowledge the original work.

// RECOVERY: kept for project callers (not in build) — GorillaSim uses ModMenu.DeskShowing; the board code (part4) uses DeskPlaced.
// PC (desktop controls, no headset): the mod menu isn't on your hand, where the desktop camera can't see it, but
// in front of the camera, and the mouse uses it.
//  - M opens it and M (or Escape) closes it again (on a headset it's still held on the menu button).
//  - It faces the camera, sized to fill most of the view's height (its extra boards beside it, as on the hand).
//  - Left click presses what's under the mouse (ModMenu.Presses' editor click, now in PC builds too); the menu's
//    cursor dot follows the mouse over it. While it's in front of you a left click isn't a grip (GorillaSim).
using UnityEngine;
using UnityEngine.InputSystem;

public partial class ModMenu
{
    // How much of the view's height the menu fills, and the least it's ever away (m, times the rig's size).
    private const float DeskFill = 0.72f;
    private const float DeskNearest = 0.22f;

    private static bool deskOpen;
    private static int deskFrame = -1;
    private static int deskShownFrame = -10;

    /// <summary>A mod menu is open in front of the desktop camera (left click is for it, not a grip).</summary>
    public static bool DeskShowing
    {
        get { return deskShownFrame >= Time.frameCount - 1; }
    }

    // Shown in front of the camera (desktop controls on, and not a stand's menu, which stays on its stand).
    private bool DeskPlaced
    {
        get { return GorillaSim.DesktopOn && stand == null; }
    }

    // M toggles the desktop menu (once a frame, however many boards ask); Escape closes it.
    private static bool DeskOpen()
    {
        if (deskFrame != Time.frameCount)
        {
            deskFrame = Time.frameCount;
            Keyboard kb = Keyboard.current;
            if (kb != null)
            {
                if (kb.mKey.wasPressedThisFrame)
                {
                    deskOpen = !deskOpen;
                }
                else if (kb.escapeKey.wasPressedThisFrame)
                {
                    deskOpen = false;
                }
            }
        }
        return deskOpen;
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ForgetDesk()
    {
        deskOpen = false;
        deskFrame = -1;
        deskShownFrame = -10;
    }

    private static Transform DeskView(Transform fallback)
    {
        Camera cam = Camera.main;
        return cam != null ? cam.transform : fallback;
    }

    // In front of the camera, facing it (the menu's face is its -Z, as on the hand), far enough off that it
    // fills DeskFill of the view's height. Extra boards then move beside it (Place3D's RowOffset).
    private void PlaceDesk()
    {
        Transform view = DeskView(Head());
        float rig = RigScale;
        float scale = rig * sizeM * (opLook ? 1.15f : 1f) / Mathf.Max(W, H);
        Camera cam = Camera.main;
        float fov = cam != null ? cam.fieldOfView : 60f;
        float tall = scale * H;
        float viewTall = 2f * Mathf.Tan(fov * 0.5f * Mathf.Deg2Rad);
        float dist = Mathf.Max(tall / Mathf.Max(DeskFill * viewTall, 0.01f), DeskNearest * rig);
        if (cam != null)
        {
            dist = Mathf.Max(dist, cam.nearClipPlane * 2f);
        }
        Vector3 pos = view.position + view.forward * dist;
        Quaternion rot = Quaternion.LookRotation(view.forward, view.up);
        root.SetPositionAndRotation(pos, rot);
        float e = closing ? anim * anim : EaseOutBack(anim);
        root.localScale = Vector3.one * scale * Mathf.Max(e, 0.0001f);
        if (extra && host != null)
        {
            root.position = root.position + (root.rotation * Vector3.right) * RowOffset(rig);
        }
        if (shown && !closing)
        {
            deskShownFrame = Time.frameCount;
        }
    }

    // Where the mouse points on the menu (just in front of it): false when it's off the menu.
    private bool DeskPointer(out Vector3 at)
    {
        at = Vector3.zero;
        Mouse mouse = Mouse.current;
        Camera cam = Camera.main;
        if (mouse == null || cam == null || root == null)
        {
            return false;
        }
        Vector2 mp = mouse.position.ReadValue();
        Ray ray = cam.ScreenPointToRay(new Vector3(mp.x, mp.y, 0f));
        Plane plane = new Plane(-root.forward, root.position);
        float enter;
        if (!plane.Raycast(ray, out enter))
        {
            return false;
        }
        Vector3 hit = ray.origin + ray.direction * enter;
        Vector3 local = root.InverseTransformPoint(hit);
        if (Mathf.Abs(local.x) > W * 0.5f || Mathf.Abs(local.y) > H * 0.5f)
        {
            return false;
        }
        at = hit - root.forward * (0.002f * RigScale);
        return true;
    }
}
