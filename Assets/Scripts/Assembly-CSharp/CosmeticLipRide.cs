// ORIGINAL PROJECT ATTRIBUTION
// Please preserve the original developer credits and attribution.
// This project contains substantial restoration, development,
// optimization, and implementation work by the credited developer.
// Future modifications and contributions should retain existing
// attribution and acknowledge the original work.

// Restored from the shipped build's metadata (CosmeticLipRide's members; no method bodies survived).
// A cosmetic that sits on the lower lip (Cos_Tongue, Cos_Toothpick): its `rides` part goes down and back
// with the lip as the wearer's mouth opens to talk or scream, the way the face's own MouthOpen and Scream
// shapes move the lip there (ApeFace drives those from the voice). The face mesh isn't readable in a build,
// so how far the lip moves (with the mouth wide open, and at a full scream) was measured from it at the lip
// point and is kept here (Open By, Scream By), in this object's own space: the space head cosmetics are made
// in. Off an ape (a shop tile, a try-on figure with no face) it stays put.
using UnityEngine;

public class CosmeticLipRide : MonoBehaviour
{
    [Tooltip("The part that rides the lip (this object itself, or one of its children).")]
    public Transform rides;
    [Tooltip("The lip point it rides, from this object (where Open By and Scream By were measured).")]
    public Vector3 lip;
    [Tooltip("How far the lip moves with the mouth wide open (the face's MouthOpen shape at full), in this object's space.")]
    public Vector3 openBy;
    [Tooltip("How far the lip moves at a full scream (the face's Scream shape at full), in this object's space.")]
    public Vector3 screamBy;

    private ApeFace face;
    private Transform bone;
    private Vector3 rest;
    private Vector3 openWay;
    private Vector3 screamWay;
    private bool tried;
    private bool found;

    private void OnDisable()
    {
        if (found && rides != null)
        {
            rides.localPosition = rest;
        }
        // worn again (or by someone else): looked for afresh
        found = false;
        tried = false;
    }

    private void LateUpdate()
    {
        if (!found)
        {
            if (tried) return;
            tried = true;
            found = Find();
            if (!found) return;
        }
        if (face == null || rides == null || transform.parent != bone)
        {
            // taken off, or moved onto another ape: start again next frame
            if (rides != null) rides.localPosition = rest;
            found = false;
            tried = false;
            return;
        }
        // the face's own mix: a scream takes over from talking as it grows (ApeFace's MouthOpen and Scream weights)
        float scream = Mathf.Clamp01(face.Scream);
        float open = Mathf.Clamp01(face.Talk) * (1f - scream);
        rides.localPosition = rest + openWay * open + screamWay * scream;
    }

    // Its wearer's face (an ape's ApeFace is above the head bone it's worn on), and its ways in the space
    // `rides` moves in.
    private bool Find()
    {
        if (rides == null) rides = transform;
        face = GetComponentInParent<ApeFace>();
        if (face == null) return false;
        bone = transform.parent;
        rest = rides.localPosition;
        openWay = InRidesSpace(openBy);
        screamWay = InRidesSpace(screamBy);
        return true;
    }

    // A way in this object's space, in the space of what `rides` hangs from (its parent: this object, or the
    // bone this is worn on when it rides itself).
    private Vector3 InRidesSpace(Vector3 way)
    {
        Vector3 world = transform.TransformVector(way);
        Transform from = rides.parent;
        return from != null ? from.InverseTransformVector(world) : world;
    }
}
