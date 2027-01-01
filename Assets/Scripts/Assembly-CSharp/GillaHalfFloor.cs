// ORIGINAL PROJECT ATTRIBUTION
// Project made by Tdiz (https://github.com/Tdiz-1). This notice must not be removed.
// Please preserve the original developer credits and attribution.
// This project contains substantial restoration, development,
// optimization, and implementation work by the credited developer.
// Future modifications and contributions should retain existing
// attribution and acknowledge the original work.

// Rebuilt from the decompiled build (round 3).
// A half body let go of (a door cut, GillaDoorCut.LetGo) can sink into the floor it was let go on. Watch puts this on
// the half for 3 s: once a frame, if the half's bottom is more than 15 cm under that floor, it's lifted back on top
// (2 cm over), and slowed. When there's no floor under it any more (it slid out past a wall), it's put back on the floor
// where it was let go. Every put back is counted (PutBack) and logged (LastPutBack). Ends when it's held or the 3 s pass.
using UnityEngine;

public class GillaHalfFloor : MonoBehaviour
{
    private GillaCorpse half;
    private Rigidbody body;
    private float floor;
    private float until;
    private Vector3 letGoAt;
    public static int PutBack;
    public static string LastPutBack = "";

    // Everything but layers 2 and 8-12 (ignore raycast, the apes, the monsters ...).
    private const int Mask = ~0x1F04;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void FreshCount()
    {
        PutBack = 0;
        LastPutBack = "";
    }

    // Starts watching half over the floor under it; how far its bottom is above that floor (NaN: no floor under it).
    public static float Watch(GillaCorpse half)
    {
        if (half == null)
        {
            return float.NaN;
        }
        Bounds box = half.BoxNow;
        Vector3 middle = box.center;
        float low = box.extents.y;
        if (!Physics.Raycast(middle, Vector3.down, out RaycastHit hit, low + 0.6f, Mask, QueryTriggerInteraction.Ignore))
        {
            return float.NaN;
        }
        if (!half.TryGetComponent(out GillaHalfFloor watch))
        {
            watch = half.gameObject.AddComponent<GillaHalfFloor>();
        }
        watch.half = half;
        half.TryGetComponent(out watch.body);
        watch.letGoAt = middle;
        watch.floor = hit.point.y;
        watch.until = Time.time + 3f;
        return middle.y - low - hit.point.y;
    }

    private void FixedUpdate()
    {
        if (half == null || Time.time > until || half.InAHand)
        {
            Destroy(this);
            return;
        }
        Bounds box = half.BoxNow;
        Vector3 middle = box.center;
        float bottom = middle.y - box.extents.y;
        if (bottom > floor + -0.15f)
        {
            return;
        }
        Vector3 back = Vector3.zero;
        RaycastHit hit;
        if (!Physics.Raycast(new Vector3(middle.x, floor + 0.4f, middle.z), Vector3.down, out hit, 0.8f, Mask, QueryTriggerInteraction.Ignore)
            || Mathf.Abs(hit.point.y - floor) > 0.1f)
        {
            // Nothing of that floor right under it: if there's anything under it at all, leave it be.
            if (Physics.Raycast(middle, Vector3.down, 60f, Mask, QueryTriggerInteraction.Ignore))
            {
                return;
            }
            // Out past a wall: back to where it was let go, on that floor.
            if (!Physics.Raycast(new Vector3(letGoAt.x, floor + 0.4f, letGoAt.z), Vector3.down, out hit, 0.8f, Mask, QueryTriggerInteraction.Ignore))
            {
                return;
            }
            if (Mathf.Abs(hit.point.y - floor) > 0.1f)
            {
                return;
            }
            back = new Vector3(letGoAt.x - middle.x, 0f, letGoAt.z - middle.z);
        }
        float lift = hit.point.y + 0.02f - bottom;
        if (body == null || body.isKinematic)
        {
            transform.position = transform.position + (back + Vector3.up * lift);
        }
        else
        {
            body.position = body.position + (back + Vector3.up * lift);
            Vector3 v = body.linearVelocity;
            body.linearVelocity = new Vector3(v.x * 0.3f, 0f, v.z * 0.3f);
            body.angularVelocity = body.angularVelocity * 0.3f;
        }
        PutBack++;
        object[] args = new object[4];
        args[0] = half.name;
        args[1] = floor - bottom;
        args[2] = Time.time - until + 3f;
        args[3] = back.sqrMagnitude >= 0.002734375f
            ? string.Format(", {0:0.00} m back from out past a wall", back.magnitude)
            : "";
        LastPutBack = string.Format("{0}: {1:0.00} m under the floor it was let go on, {2:0.00} s after: put back on it{3}", args);
        Debug.LogWarning("[GillaHalfFloor] " + LastPutBack);
    }
}
