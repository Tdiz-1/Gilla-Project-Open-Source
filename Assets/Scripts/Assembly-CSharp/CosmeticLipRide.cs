// ORIGINAL PROJECT ATTRIBUTION
// Project made by Tdiz (https://github.com/Tdiz-1). This notice must not be removed.
// Please preserve the original developer credits and attribution.
// This project contains substantial restoration, development,
// optimization, and implementation work by the credited developer.
// Future modifications and contributions should retain existing
// attribution and acknowledge the original work.

// Rebuilt from the decompiled build (raw ARM64: its ISIL analysis was cut short).
// A cosmetic that sits on the lower lip (Cos_Tongue, Cos_Toothpick): its `rides` part goes down and back
// with the lip as the wearer's mouth opens to talk or scream. Once worn, it reads the face mesh (it must be
// readable): the six vertices nearest its lip point (within 3 cm) whose MouthOpen/Scream movement points
// down the face give the way the lip moves at a full MouthOpen and a full Scream, in the head bone's space.
// Each frame it moves by those, as far as the face shows the two shapes. Off an ape it stays put.
using System;
using UnityEngine;

public class CosmeticLipRide : MonoBehaviour
{
    [Tooltip("The part that rides the lip (this object itself, or one of its children).")]
    public Transform rides;
    [Tooltip("The lip point it rides, in the space of `rides`.")]
    public Vector3 lip;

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
    }

    private void LateUpdate()
    {
        if (rides == null)
        {
            return;
        }
        if (!tried)
        {
            tried = true;
            found = Find();
            if (!found)
            {
                return;
            }
        }
        else if (!found)
        {
            return;
        }
        if (face == null || bone == null)
        {
            return;
        }
        float open = face.MouthShown / 100f;
        float scream = face.ScreamShown / 100f;
        Vector3 way = openWay * open + screamWay * scream;
        Transform parent = rides.parent;
        rides.localPosition = rest + parent.InverseTransformVector(bone.TransformVector(way));
    }

    private bool Find()
    {
        face = GetComponentInParent<ApeFace>();
        SkinnedMeshRenderer skin = face != null ? face.face : null;
        Mesh mesh = skin != null ? skin.sharedMesh : null;
        if (mesh == null || !mesh.isReadable)
        {
            return false;
        }
        int open = mesh.GetBlendShapeIndex("MouthOpen");
        int scream = mesh.GetBlendShapeIndex("Scream");
        if (open < 0 && scream < 0)
        {
            return false;
        }
        bone = face.head;
        Transform[] bones = skin.bones;
        if (bone == null)
        {
            return false;
        }
        int b = Array.IndexOf(bones, bone);
        if (b < 0)
        {
            return false;
        }
        Matrix4x4 bind = mesh.bindposes[b];
        rest = rides.localPosition;
        Matrix4x4 toMesh = bind.inverse;
        // the lip point in the mesh's space
        Vector3 lipInBone = bone.InverseTransformPoint(rides.TransformPoint(lip));
        Vector3[] verts = mesh.vertices;
        Vector3[] openDelta = new Vector3[verts.Length];
        Vector3[] screamDelta = new Vector3[verts.Length];
        Vector3[] normals = new Vector3[verts.Length];
        Vector3[] tangents = new Vector3[verts.Length];
        if (open >= 0)
        {
            mesh.GetBlendShapeFrameVertices(open, mesh.GetBlendShapeFrameCount(open) - 1, openDelta, normals, tangents);
        }
        if (scream >= 0)
        {
            mesh.GetBlendShapeFrameVertices(scream, mesh.GetBlendShapeFrameCount(scream) - 1, screamDelta, normals, tangents);
        }
        float openFull = 1f;
        float screamFull = 1f;
        if (open >= 0)
        {
            openFull = mesh.GetBlendShapeFrameWeight(open, mesh.GetBlendShapeFrameCount(open) - 1) / 100f;
        }
        if (scream >= 0)
        {
            screamFull = mesh.GetBlendShapeFrameWeight(scream, mesh.GetBlendShapeFrameCount(scream) - 1) / 100f;
        }
        toMesh = bind.inverse;
        // down the face, in the mesh's space: the way the lip goes as the mouth opens
        Vector3 down = toMesh.MultiplyVector(bone.InverseTransformDirection(-face.transform.up));
        float downLength = down.magnitude;
        down = downLength > 1e-05f ? down / downLength : Vector3.zero;
        // 3 cm, in the mesh's units
        float unit = Mathf.Max(bind.MultiplyVector(Vector3.right).magnitude * bone.lossyScale.x, 1e-06f);
        float near = 0.03f / unit;
        Vector3 lipAt = toMesh.MultiplyPoint3x4(lipInBone);

        // the six nearest vertices that move down with the shape
        int[] nearest = new int[6];
        float[] nearestD = new float[6];
        for (int k = 0; k < 6; k++)
        {
            nearest[k] = -1;
            nearestD[k] = float.MaxValue;
        }
        for (int i = 0; i < verts.Length; i++)
        {
            Vector3 d = open >= 0 ? openDelta[i] : screamDelta[i];
            float sqr = d.sqrMagnitude;
            if (Vector3.Dot(down, d) < Mathf.Sqrt(sqr) * 0.5f || sqr < 1e-10f)
            {
                continue;
            }
            float dd = (verts[i] - lipAt).sqrMagnitude;
            int slot = -1;
            for (int k = 0; k < 6; k++)
            {
                if (dd < nearestD[k])
                {
                    slot = k;
                    break;
                }
            }
            if (slot < 0)
            {
                continue;
            }
            for (int k = 4; k >= slot; k--)
            {
                nearest[k + 1] = nearest[k];
                nearestD[k + 1] = nearestD[k];
            }
            nearest[slot] = i;
            nearestD[slot] = dd;
        }
        int count = 0;
        Vector3 openSum = Vector3.zero;
        Vector3 screamSum = Vector3.zero;
        for (int k = 0; k < 6; k++)
        {
            int v = nearest[k];
            if (v < 0 || Mathf.Sqrt(nearestD[k]) > near)
            {
                continue;
            }
            count++;
            openSum += openDelta[v] / openFull;
            screamSum += screamDelta[v] / screamFull;
        }
        if (count == 0)
        {
            return false;
        }
        openWay = bind.MultiplyVector(openSum / count);
        screamWay = bind.MultiplyVector(screamSum / count);
        return true;
    }
}
