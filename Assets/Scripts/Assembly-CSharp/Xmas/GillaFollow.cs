// ORIGINAL PROJECT ATTRIBUTION
// Project made by Tdiz (https://github.com/Tdiz-1). This notice must not be removed.
// Please preserve the original developer credits and attribution.
// This project contains substantial restoration, development,
// optimization, and implementation work by the credited developer.
// Future modifications and contributions should retain existing
// attribution and acknowledge the original work.

// Rebuilt from the decompiled IL2CPP build (Cpp2IL ISIL), not the original source.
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
        transform.SetPositionAndRotation(target.TransformPoint(offset), target.rotation * turn);
    }

    // Ride a bone from where this is now.
    public void Hold(Transform bone)
    {
        target = bone;
        offset = bone.InverseTransformPoint(transform.position);
        turn = Quaternion.Inverse(bone.rotation) * transform.rotation;
    }
}
