// ORIGINAL PROJECT ATTRIBUTION
// Project made by Tdiz (https://github.com/Tdiz-1). This notice must not be removed.
// Please preserve the original developer credits and attribution.
// This project contains substantial restoration, development,
// optimization, and implementation work by the credited developer.
// Future modifications and contributions should retain existing
// attribution and acknowledge the original work.

// Rebuilt from the decompiled build (round 3; the raw ARM64 where the ISIL was cut short).
// GillaProximityDoor: a hinged door leaf (the moderators' staff room door) that swings open by itself while your
// own camera is near its doorway, and shuts again once you've gone. It's local on every headset: whether it's
// open follows only from where you are (nothing is sent).
// moderatorsOnly: from the front it opens only for a moderator (YouModerate: ModMenuAccess.TileSpark); from inside
// the room anyone opens it. A wall across the doorway (StaffOnlyWall), solid while you're not a moderator, keeps
// you out, and if you're found in the staff room (or in one of the around boxes) without being one, you're sent
// home with a "STAFF ONLY" toast (KeepOut). Shut with you outside, the room's box is what GillaPerformance culls by
// (Shut, ShutAround).
using System;
using UnityEngine;

public class GillaProximityDoor : MonoBehaviour
{
    [Tooltip("Degrees it swings open about its up, from shut.")]
    public float openAngle = 95f;
    [Tooltip("The doorway's middle, in the space of what the leaf hangs from: your camera this near it opens it.")]
    public Vector3 middle;
    [Tooltip("Metres from the doorway's middle that open it.")]
    public float reach = 1.8f;
    [Tooltip("Roughly how many seconds it takes to swing open; shutting takes about twice that.")]
    public float openTime;
    [Tooltip("Only moderators open it from the front, and only they may be in the staff room.")]
    public bool moderatorsOnly;
    [Tooltip("The side it opens towards, in its parent's space (the front): from the other side anyone opens it.")]
    public Vector3 openSide = Vector3.forward;
    [Tooltip("More places (boxes in its parent's space) only moderators may be in.")]
    public Bounds[] around;

    // Whether you're a moderator here.
    public static Func<bool> YouModerate = () => ModMenuAccess.TileSpark;

    private Quaternion shut;
    private float open;
    private float speed;
    private float nextLook;
    private bool someoneNear;
    private BoxCollider wall;
    private BoxCollider room;
    private Bounds block;
    private bool hasBlock;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void Forget()
    {
        YouModerate = () => ModMenuAccess.TileSpark;
    }

    public BoxCollider StaffOnlyWall
    {
        get { return wall; }
    }

    // Swung shut (or not open at all).
    public bool Shut
    {
        get { return open <= 0f; }
    }

    // You (at) are in the staff room with the door shut and no one near it (and not just inside the doorway): the
    // room's box in the world (world). GillaPerformance draws only what's in it then.
    public bool ShutAround(Vector3 at, out Bounds world)
    {
        world = default(Bounds);
        Transform parent = transform.parent;
        if (!hasBlock || parent == null || open > 0f || someoneNear || !isActiveAndEnabled || !InStaffRoom(at))
        {
            return false;
        }
        float clear = reach + 1.5f;
        if ((at - parent.TransformPoint(middle)).sqrMagnitude < clear * clear)
        {
            return false;
        }
        world = new Bounds(parent.TransformPoint(block.center), Vector3.zero);
        Vector3 e = block.extents;
        for (int k = 0; k < 8; k++)
        {
            Vector3 corner = new Vector3((k & 1) != 0 ? e.x : -e.x, (k & 2) != 0 ? e.y : -e.y, k < 4 ? -e.z : e.z);
            world.Encapsulate(parent.TransformPoint(block.center + corner));
        }
        return true;
    }

    private void Awake()
    {
        shut = transform.localRotation;
    }

    // moderatorsOnly: the wall across the doorway (15 cm in front of it, 1.4 x 1.6 m), solid while you're not a
    // moderator, and the staff room's box (the MonsterBarrier beside the door, shrunk 10 cm a side, reaching the
    // doorway, 1.4 m lower and 0.4 m higher).
    private void Start()
    {
        if (!moderatorsOnly)
        {
            return;
        }
        Transform parent = transform.parent;
        if (parent == null)
        {
            return;
        }
        GameObject go = new GameObject("StaffOnlyWall");
        go.layer = gameObject.layer;
        go.transform.SetParent(transform.parent, false);
        Vector3 side = openSide.normalized;
        go.transform.localPosition = middle + side * -0.15f;
        // RECOVERY: unsure — one ARM64 instruction here didn't disassemble; read as the wall facing back in (-side).
        go.transform.localRotation = Quaternion.LookRotation(-side, Vector3.up);
        wall = go.AddComponent<BoxCollider>();
        wall.size = new Vector3(1.4f, 1.6f, 0.1f);
        wall.enabled = !YouModerate();
        Transform holder = transform.parent.parent;
        Transform barrier = holder != null ? transform.parent.parent.Find("MonsterBarrier") : null;
        room = barrier != null ? barrier.GetComponent<BoxCollider>() : null;
        if (room == null)
        {
            return;
        }
        Vector3 c = transform.parent.InverseTransformPoint(room.transform.TransformPoint(room.center));
        Vector3 size = Vector3.Scale(room.size, room.transform.lossyScale);
        Vector3 half = (size + Vector3.one * -0.2f) * 0.5f;
        Vector3 doorway = middle + side * -0.3f;
        Vector3 lo = Vector3.Min(c - half, doorway);
        Vector3 hi = Vector3.Max(c + half, doorway);
        block = new Bounds((lo + hi) * 0.5f, hi - lo);
        hasBlock = true;
        block.SetMinMax(block.min + Vector3.up * -1.4f, block.max + Vector3.up * 0.4f);
    }

    private void Update()
    {
        if (Time.unscaledTime >= nextLook)
        {
            nextLook = Time.unscaledTime + 0.1f;
            someoneNear = Near();
            if (wall != null)
            {
                bool mod = YouModerate();
                if (wall.enabled == mod)
                {
                    wall.enabled = !mod;
                }
                if (!mod)
                {
                    KeepOut();
                }
            }
        }
        float want = someoneNear ? 1f : 0f;
        if (open == want && speed == 0f)
        {
            return;
        }
        // A spring: opening a touch under critical damping (it swings a little past), shutting slower and critical.
        float t = Mathf.Max(openTime, 0.05f);
        float w = (someoneNear ? 1f : 0.55f) * (4.6f / t);
        float damp = someoneNear ? 1.4f : 2f;
        float dt = Mathf.Min(Time.deltaTime, 0.05f);
        int steps = Mathf.Max(1, (int)Mathf.Ceil(dt / 0.004f));
        float h = dt / steps;
        for (int i = 0; i < steps; i++)
        {
            speed += h * (w * w * (want - open) - damp * w * speed);
            open += h * speed;
        }
        if (open < 0f)
        {
            open = 0f;
            speed = 0f;
        }
        if (Mathf.Abs(want - open) < 0.0005f && Mathf.Abs(speed) < 0.01f)
        {
            open = want;
            speed = 0f;
        }
        transform.localRotation = Quaternion.AngleAxis(openAngle * open, Vector3.up) * shut;
    }

    // Your camera's within reach of the doorway (moderatorsOnly: from inside the room, or you moderate).
    private bool Near()
    {
        Camera cam = Camera.main;
        if (cam == null)
        {
            return false;
        }
        Vector3 mid = transform.parent != null ? transform.parent.TransformPoint(middle) : middle;
        Vector3 eye = cam.transform.position;
        if ((eye - mid).sqrMagnitude >= reach * reach)
        {
            return false;
        }
        if (!moderatorsOnly || Beyond(eye))
        {
            return true;
        }
        return YouModerate();
    }

    // On the room's side of the doorway (more than 6 cm behind it, away from openSide).
    private bool Beyond(Vector3 at)
    {
        Transform parent = transform.parent;
        Vector3 local = parent != null ? transform.parent.InverseTransformPoint(at) : at;
        return Vector3.Dot(local - middle, openSide.normalized) < -0.06f;
    }

    // You're somewhere only moderators may be: sent home, told so.
    private void KeepOut()
    {
        KillCam kc = KillCam.Local;
        if (kc == null || kc.head == null || kc.Busy || GillaFreecam.On)
        {
            return;
        }
        if (!OffLimits(kc.head.position))
        {
            return;
        }
        kc.SendHome();
        GillaToast.Show(GillaToast.NearerHand(kc.head.position), "STAFF ONLY", "ONLY MODERATORS CAN GO IN THERE", true);
    }

    // In the staff room, or (moderatorsOnly) in one of the around boxes.
    public bool OffLimits(Vector3 at)
    {
        if (InStaffRoom(at))
        {
            return true;
        }
        if (!moderatorsOnly || around == null || transform.parent == null)
        {
            return false;
        }
        Vector3 local = transform.parent.InverseTransformPoint(at);
        for (int i = 0; i < around.Length; i++)
        {
            if (around[i].Contains(local))
            {
                return true;
            }
        }
        return false;
    }

    // In the room's box; else (no box, or outside it) just behind the doorway: 0.5-3.2 m in, within 0.8 m of its
    // middle across, from 0.9 m under to 1.4 m over it.
    public bool InStaffRoom(Vector3 at)
    {
        Transform parent = transform.parent;
        if (parent == null)
        {
            return false;
        }
        if (hasBlock && block.Contains(transform.parent.InverseTransformPoint(at)))
        {
            return true;
        }
        Vector3 d = transform.parent.InverseTransformPoint(at) - middle;
        Vector3 side = openSide.normalized;
        float depth = -Vector3.Dot(d, side);
        Vector3 across = Vector3.Cross(side, Vector3.up).normalized;
        if (depth <= 0.5f || depth >= 3.2f)
        {
            return false;
        }
        if (Mathf.Abs(Vector3.Dot(d, across)) >= 0.8f)
        {
            return false;
        }
        return d.y < 1.4f && d.y > -0.9f;
    }
}
