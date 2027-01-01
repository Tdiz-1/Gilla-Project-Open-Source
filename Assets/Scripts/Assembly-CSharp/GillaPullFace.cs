// ORIGINAL PROJECT ATTRIBUTION
// Project made by Tdiz (https://github.com/Tdiz-1). This notice must not be removed.
// Please preserve the original developer credits and attribution.
// This project contains substantial restoration, development,
// optimization, and implementation work by the credited developer.
// Future modifications and contributions should retain existing
// attribution and acknowledge the original work.

// Rebuilt from the decompiled IL2CPP build (GillaPullFace, ISIL + ARM64), not the original source.
// Put on a head bone by GillaPull when a head is pulled at (PoseHead). The head bone moves, but only the
// part of the face skin weighted to it goes along; the eyes and cosmetics parented to the bone ("eye...",
// "Cos_...") are moved back by the share of the move the skin under them didn't take, so they stay
// on the face. Undone each frame before the animation runs.
using System.Collections.Generic;
using UnityEngine;

[DefaultExecutionOrder(230)]
public class GillaPullFace : MonoBehaviour
{
	private readonly List<(Transform t, Vector3 local)> shifted = new List<(Transform t, Vector3 local)>();

	private readonly Dictionary<Transform, float> follows = new Dictionary<Transform, float>();

	private SkinnedMeshRenderer skin;

	private Vector3[] verts;

	private float[] onHead;

	private Matrix4x4 bind;

	private bool looked;

	private void Update()
	{
		Undo();
	}

	private void OnDisable()
	{
		Undo();
	}

	private void Undo()
	{
		foreach ((Transform t, Vector3 local) in shifted)
		{
			if (t != null)
			{
				t.localPosition = t.localPosition - local;
			}
		}
		shifted.Clear();
	}

	private void LateUpdate()
	{
		if (!GillaPull.HeadMoved(transform, out Vector3 moved))
		{
			return;
		}
		if (moved.sqrMagnitude < 1e-08f)
		{
			return;
		}
		if (!looked)
		{
			looked = true;
			Look();
		}
		if (onHead == null)
		{
			return;
		}
		foreach (Transform c in transform)
		{
			if (!Kept(c))
			{
				continue;
			}
			if (!follows.TryGetValue(c, out float f))
			{
				f = Follows(c);
				follows[c] = f;
			}
			if (f >= 0.999f)
			{
				continue;
			}
			// back by the share of the head's move the face under it didn't take
			Vector3 local = transform.InverseTransformVector(-(1f - f) * moved);
			c.localPosition = local + c.localPosition;
			shifted.Add((c, local));
		}
	}

	// What stays on the face: cosmetics and eyes.
	private static bool Kept(Transform c)
	{
		return c.name.StartsWith("Cos_") || c.name.StartsWith("eye");
	}

	// The skin with the most of its vertices weighted to this bone (looked for from up to six parents up):
	// how much of each vertex goes with the bone, and its bind pose.
	private void Look()
	{
		Transform root = transform;
		for (int i = 0; i < 6 && root.parent != null; i++)
		{
			root = root.parent;
		}
		SkinnedMeshRenderer[] skins = root.GetComponentsInChildren<SkinnedMeshRenderer>(true);
		int best = 0;
		for (int s = 0; s < skins.Length; s++)
		{
			SkinnedMeshRenderer r = skins[s];
			Mesh mesh = r.sharedMesh;
			if (mesh == null || !mesh.isReadable)
			{
				continue;
			}
			int bone = System.Array.IndexOf(r.bones, transform);
			if (bone < 0)
			{
				continue;
			}
			BoneWeight[] weights = mesh.boneWeights;
			float[] on = new float[weights.Length];
			int count = 0;
			for (int i = 0; i < weights.Length; i++)
			{
				BoneWeight w = weights[i];
				float sum = (w.boneIndex0 == bone ? w.weight0 : 0f)
					+ (w.boneIndex1 == bone ? w.weight1 : 0f)
					+ (w.boneIndex2 == bone ? w.weight2 : 0f)
					+ (w.boneIndex3 == bone ? w.weight3 : 0f);
				on[i] = sum;
				if (sum > 0f)
				{
					count++;
				}
			}
			if (count <= best)
			{
				continue;
			}
			skin = r;
			onHead = on;
			verts = mesh.vertices;
			bind = mesh.bindposes[bone];
			best = count;
		}
	}

	// How much of the head bone's move the skin under this child takes (0..1): the vertices within 8 cm
	// of it, nearer ones counting more, by how much each is weighted to the bone.
	private float Follows(Transform c)
	{
		Renderer r = c.GetComponentInChildren<Renderer>();
		Vector3 at;
		if (r != null && !(r is SkinnedMeshRenderer smr && smr.bones.Length != 0))
		{
			at = r.bounds.center;
		}
		else
		{
			at = c.position;
		}
		Matrix4x4 toMesh = bind.inverse;
		Vector3 local = transform.InverseTransformPoint(at);
		float scale = transform.lossyScale.x;
		float radius = 0.08f / Mathf.Max(scale * bind.MultiplyVector(Vector3.right).magnitude, 1e-06f);
		Vector3 q = toMesh.MultiplyPoint3x4(local);
		float near = radius * 0.125f;
		float within = radius * radius;
		float weights = 0f;
		float sum = 0f;
		for (int i = 0; i < verts.Length; i++)
		{
			float d2 = (verts[i] - q).sqrMagnitude;
			if (d2 > within)
			{
				continue;
			}
			float w = 1f / (near + Mathf.Sqrt(d2));
			weights += w;
			sum += w * onHead[i];
		}
		if (weights <= 0f)
		{
			return 1f;
		}
		return Mathf.Clamp01(sum / weights);
	}
}
