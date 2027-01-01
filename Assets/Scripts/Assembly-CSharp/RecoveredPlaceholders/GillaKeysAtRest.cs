// ORIGINAL PROJECT ATTRIBUTION
// Project made by Tdiz (https://github.com/Tdiz-1). This notice must not be removed.
// Please preserve the original developer credits and attribution.
// This project contains substantial restoration, development,
// optimization, and implementation work by the credited developer.
// Future modifications and contributions should retain existing
// attribution and acknowledge the original work.

// RECOVERED: rebuilt from the decompiled build (D:\asdasasdsad export + Cpp2IL ISIL/ARM64), not the original source.
// A computer's keyboard drawn as a few merged meshes while nobody is at it: when every key is up and no
// fingertip is near the board (half a metre to come to rest, 35 cm to wake), the keys' own renderers (parts)
// are switched off and the merged ones on, which is a lot fewer draws on Quest. The merged meshes are lit
// by baking the light probes into their vertex colours (Light), again whenever the probes change.
using System;
using UnityEngine;
using UnityEngine.Rendering;

[DisallowMultipleComponent]
public class GillaKeysAtRest : MonoBehaviour
{
	[Serializable]
	public struct LitPart
	{
		// Which of the lit pieces, and which of its vertices (start, count).
		public int piece;

		public int start;

		public int count;

		// Where its light is taken from (local to the board), and whose probes.
		public Vector3 at;

		public Renderer from;
	}

	public PressKey[] keys;

	public Renderer[] parts;

	public Renderer[] merged;

	// The board, local to this object.
	public Bounds box;

	public MeshFilter[] litPieces;

	public LitPart[] litParts;

	// Bumped whenever the scene's light probes change, so each board lights itself again.
	private static int probesChanged;

	private bool resting;

	private bool lit;

	private int litFor = -1;

	private Transform[] tips;

	private float lookAt;

	public bool Resting => resting;

	[RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
	private static void WatchProbes()
	{
		LightProbes.lightProbesUpdated -= ProbesChanged;
		LightProbes.lightProbesUpdated += ProbesChanged;
		LightProbes.tetrahedralizationCompleted -= ProbesChanged;
		LightProbes.tetrahedralizationCompleted += ProbesChanged;
	}

	private static void ProbesChanged()
	{
		probesChanged++;
	}

	private void OnEnable()
	{
		Show(false);
	}

	private void OnDisable()
	{
		Show(false);
	}

	private void LateUpdate()
	{
		bool calm = Calm();
		if (calm && litFor != probesChanged)
		{
			litFor = probesChanged;
			lit = Light(transform, litPieces, litParts);
		}
		bool rest = calm && lit;
		if (resting != rest)
		{
			Show(rest);
		}
	}

	// Every key up and switched on, and no fingertip near the board.
	private bool Calm()
	{
		if (keys == null || merged == null || merged.Length == 0)
		{
			return false;
		}
		for (int i = 0; i < keys.Length; i++)
		{
			PressKey key = keys[i];
			if (key == null)
			{
				return false;
			}
			if (!KeyResting(key))
			{
				return false;
			}
			if (!key.gameObject.activeInHierarchy)
			{
				return false;
			}
		}
		if (tips == null)
		{
			// Look for the fingertips at most once a second.
			if (Time.unscaledTime >= lookAt)
			{
				lookAt = Time.unscaledTime + 1f;
				tips = SharedFingertips();
			}
			if (tips == null)
			{
				return true;
			}
		}
		// Farther to come to rest than to wake, so it doesn't flicker at the edge.
		float margin = resting ? 0.1225f : 0.25f;
		bool any = false;
		for (int i = 0; i < tips.Length; i++)
		{
			Transform tip = tips[i];
			if (tip == null)
			{
				continue;
			}
			Vector3 local = transform.InverseTransformPoint(tip.position);
			if (box.SqrDistance(local) < margin)
			{
				return false;
			}
			any = true;
		}
		if (!any)
		{
			// They're gone (the ape remade): look again.
			tips = null;
		}
		return true;
	}

	private void Show(bool rest)
	{
		resting = rest;
		if (parts != null)
		{
			for (int i = 0; i < parts.Length; i++)
			{
				if (parts[i] != null)
				{
					parts[i].enabled = !rest;
				}
			}
		}
		if (merged != null)
		{
			for (int i = 0; i < merged.Length; i++)
			{
				if (merged[i] != null)
				{
					merged[i].enabled = rest;
				}
			}
		}
	}

	// Bakes the light probes into the vertex colours of the lit pieces: each part's vertices take the probe
	// light at its point (from its renderer's probes) in the direction of their normals. False if a piece
	// couldn't be lit (missing, or its mesh not readable).
	public static bool Light(Transform home, MeshFilter[] pieces, LitPart[] lit)
	{
		SphericalHarmonicsL2 probe = default;
		if (pieces == null)
		{
			return true;
		}
		if (lit == null)
		{
			return pieces.Length == 0;
		}
		// Normals to the world.
		Matrix4x4 toWorld = home.localToWorldMatrix;
		Matrix4x4 normalToWorld = toWorld.inverse.transpose;
		bool ok = true;
		for (int p = 0; p < pieces.Length; p++)
		{
			Mesh mesh = pieces[p] != null ? pieces[p].sharedMesh : null;
			if (mesh == null || !mesh.isReadable)
			{
				ok = false;
				continue;
			}
			Vector3[] normals = mesh.normals;
			Color[] colours = new Color[normals.Length];
			for (int j = 0; j < lit.Length; j++)
			{
				LitPart part = lit[j];
				if (part.piece != p || part.start < 0 || part.start + part.count > normals.Length)
				{
					continue;
				}
				Vector3 at = home.TransformPoint(part.at);
				LightProbes.GetInterpolatedProbe(at, part.from, out probe);
				Vector3[] dirs = new Vector3[part.count];
				for (int i = 0; i < part.count; i++)
				{
					Vector3 w = normalToWorld.MultiplyVector(normals[part.start + i]);
					float len = Mathf.Sqrt(w.x * w.x + w.y * w.y + w.z * w.z);
					dirs[i] = len > 1e-5f ? w / len : Vector3.zero;
				}
				Color[] light = new Color[part.count];
				probe.Evaluate(dirs, light);
				for (int i = 0; i < part.count; i++)
				{
					Color c = light[i];
					colours[part.start + i] = new Color(Mathf.Max(c.r, 0f), Mathf.Max(c.g, 0f), Mathf.Max(c.b, 0f), 1f);
				}
			}
			mesh.SetColors(colours);
		}
		return ok;
	}

	// PressKey.Resting: not moved down, not shown down, not touched and not held.
	private static bool KeyResting(PressKey key)
	{
		return key.Resting;
	}

	// PressKey.Fingertips: the keys' shared fingertips (the first that can press).
	private static Transform[] SharedFingertips()
	{
		return PressKey.Fingertips;
	}
}
