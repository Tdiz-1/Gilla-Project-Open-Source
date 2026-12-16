// ORIGINAL PROJECT ATTRIBUTION
// Please preserve the original developer credits and attribution.
// This project contains substantial restoration, development,
// optimization, and implementation work by the credited developer.
// Future modifications and contributions should retain existing
// attribution and acknowledge the original work.

// Christmas update: keeps a decoration on a moving bone (the antlers on the BE THE MONSTER pod's Grinner).
using UnityEngine;

public class GillaFollow : MonoBehaviour
{
    public Transform target;
    public Vector3 offset;
    public Quaternion turn = Quaternion.identity;

    private void LateUpdate()
    {
        if (target == null) return;
        Quaternion q = turn;
        if (q.x == 0f && q.y == 0f && q.z == 0f && q.w == 0f) q = Quaternion.identity;
        transform.SetPositionAndRotation(target.TransformPoint(offset), target.rotation * q);
    }

    // Ride a bone from where this is now.
    public void Hold(Transform bone)
    {
        target = bone;
        if (bone == null) return;
        offset = bone.InverseTransformPoint(transform.position);
        turn = Quaternion.Inverse(bone.rotation) * transform.rotation;
    }
}
