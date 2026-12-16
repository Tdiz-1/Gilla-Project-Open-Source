// ORIGINAL PROJECT ATTRIBUTION
// Please preserve the original developer credits and attribution.
// This project contains substantial restoration, development,
// optimization, and implementation work by the credited developer.
// Future modifications and contributions should retain existing
// attribution and acknowledge the original work.

// Reconstructed from the IL2CPP build (decompiled, not the original source).
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

[DefaultExecutionOrder(-200)]
public class MonsterDread : MonoBehaviour
{
	[Tooltip("No shake past this far from the nearest monster (m).")]
	public float far = 10f;
	[Tooltip("Full shake and border this close (m).")]
	public float near = 2f;
	[Tooltip("Full shake: how far the view moves (m).")]
	public float position = 0.006f;
	[Tooltip("Full shake: how far the view turns (degrees).")]
	public float rotation = 0.6f;
	[Tooltip("How quick the shake is (Hz, roughly).")]
	public float frequency = 9f;
	[Header("Red, colour fringes and scribbles")]
	[Tooltip("They start to show at this distance (m) and are at their strongest by `near`. How red, how much the colours split, how grainy, and the scribbles' size, number and speed are on Resources/DreadPost and Resources/DreadOverlay.")]
	public float overlayFar = 12f;
	private Vector3 offPos;
	private Quaternion offRot = Quaternion.identity;
	private float dread;
	private float border;
	private Renderer overlay;
	private Material overlayMat;
	private Volume post;
	private static readonly int DensityId = Shader.PropertyToID("_Density");
	private UniversalAdditionalCameraData camData;
	private bool camLooked;

	// You're shut away from it: it's on the other side of the backrooms' switch from you, or a shut
	// door that no monster forces or tries (the locked room's keycard door, the dig site's fuse door,
	// BE THE MONSTER's map's doors) stands between you. No dread from one that can't get at you.
	public static bool ShutOut(Vector3 you, Vector3 monster)
	{
		if (!GillaBackroomsSwitch.SameSide(you, monster))
		{
			return true;
		}
		var doors = GillaDoor.All;
		if (doors == null)
		{
			return false;
		}
		for (int i = 0; i < doors.Count; i++)
		{
			GillaDoor d = doors[i];
			if (d == null || !d.isActiveAndEnabled)
			{
				continue;
			}
			if (!d.keycardOnly && !d.modeMap)
			{
				continue;
			}
			if (d.Gap > 0.25f)
			{
				continue;
			}
			if (Between(d, you, monster))
			{
				return true;
			}
		}
		return false;
	}

	// Whether the way from a to b goes through the door's frame (across its face, within its width,
	// at its height).
	private static bool Between(GillaDoor d, Vector3 a, Vector3 b)
	{
		Vector3 foot = d.Foot;
		Vector3 n = d.Through;
		n.y = 0f;
		if (n.sqrMagnitude < 1e-06f)
		{
			return false;
		}
		n.Normalize();
		Vector3 fa = a - foot;
		Vector3 fb = b - foot;
		fa.y = 0f;
		fb.y = 0f;
		float sa = Vector3.Dot(fa, n);
		float sb = Vector3.Dot(fb, n);
		if (sa == sb || sa * sb > 0f)
		{
			return false;
		}
		float t = Mathf.Clamp01(sa / (sa - sb));
		Vector3 p = Vector3.LerpUnclamped(a, b, t);
		Vector3 side = Vector3.Cross(n, Vector3.up);
		Vector3 fp = p - foot;
		float across = Mathf.Abs(Vector3.Dot(new Vector3(fp.x, 0f, fp.z), side));
		if (across > d.Width * 0.5f + 0.3f)
		{
			return false;
		}
		return p.y > foot.y - 1f && p.y < foot.y + 4f;
	}

	private void OnEnable()
	{

		Application.onBeforeRender += Shake;
	}

	private void OnDisable()
	{
		Application.onBeforeRender -= Shake;
		Undo();
	}

	private void Start()
	{
		VolumeProfile profile = Resources.Load<VolumeProfile>("DreadPost");
		if (profile != null)
		{
			GameObject go = new GameObject("DreadPost");
			go.transform.SetParent(transform, false);
			post = go.AddComponent<Volume>();
			post.isGlobal = true;
			post.sharedProfile = profile;
			post.priority = 10f;
			post.weight = 0f;
			post.enabled = false;
		}
		Material source = Resources.Load<Material>("DreadOverlay");
		if (source == null)
		{
			return;
		}
		GameObject quad = GameObject.CreatePrimitive(PrimitiveType.Sphere);
		quad.name = "DreadOverlay";
		Destroy(quad.GetComponent<Collider>());
		quad.transform.SetParent(transform, false);
		quad.transform.localScale = Vector3.one * 0.5f;
		quad.layer = gameObject.layer;
		overlay = quad.GetComponent<Renderer>();
		overlayMat = new Material(source);
		overlay.sharedMaterial = overlayMat;
		overlay.shadowCastingMode = ShadowCastingMode.Off;
		overlay.receiveShadows = false;
		overlay.enabled = false;
	}

	private void OnDestroy()
	{
		if (overlayMat != null)
		{
			Destroy(overlayMat);
		}
	}

	private void Update()
	{
		Undo();
		float nearest;
		if (MonsterPlayer.IsMonster)
		{
			nearest = float.MaxValue;
		}
		else
		{
			nearest = float.MaxValue;
			foreach (MonsterBrain brain in MonsterBrain.All)
			{
				if (brain != null && brain.isActiveAndEnabled)
				{
					float d = Vector3.Distance(brain.transform.position, transform.position);
					if (d < nearest && d < Mathf.Max(far, overlayFar)
						&& !ShutOut(transform.position, brain.transform.position))
					{
						nearest = d;
					}
				}
			}
		}
		float t = Mathf.InverseLerp(near, far, nearest);
		float target = (1f - t) * (1f - t);
		dread = Mathf.MoveTowards(dread, target, Time.deltaTime * 2f);
		float o = Mathf.Clamp01(1f - Mathf.InverseLerp(near, overlayFar, nearest));
		float smooth = Mathf.SmoothStep(0f, 1f, o);
		border = Mathf.MoveTowards(border, smooth, Time.deltaTime * 1.5f);
		if (post != null)
		{
			post.enabled = border > 0.001f;
			post.weight = border;
		}
		PostProcessing(post != null ? post.enabled : false);
		if (overlay == null)
		{
			return;
		}
		overlay.enabled = border > 0.01f;
		if (overlay.enabled)
		{
			overlayMat.SetFloat(DensityId, border);
		}
	}

	private void PostProcessing(bool on)
	{
		if (!camLooked)
		{
			camLooked = true;
			Camera cam;
			if (!TryGetComponent<Camera>(out cam))
			{
				cam = GetComponentInChildren<Camera>();
			}
			if (cam == null)
			{
				cam = Camera.main;
			}
			if (cam != null)
			{
				cam.TryGetComponent<UniversalAdditionalCameraData>(out camData);
			}
		}
		if (camData != null)
		{
			if (camData.renderPostProcessing != on)
			{
				camData.renderPostProcessing = on;
			}
		}
	}

	private void Shake()
	{
		Undo();
		if (dread < 0.001f)
		{
			return;
		}
		if (KillCam.Local != null && KillCam.Local.Busy)
		{
			return;
		}
		float t = Time.time * frequency;
		Vector3 n = new Vector3(Mathf.PerlinNoise(t, 0.1f), Mathf.PerlinNoise(0.3f, t), Mathf.PerlinNoise(t, 0.7f)) * 2f - Vector3.one;
		offPos = n * (position * dread);
		offRot = Quaternion.Euler(n.y * rotation * dread, n.z * rotation * dread, dread * rotation * n.x * 0.5f);
		transform.localPosition = transform.localPosition + offPos;
		transform.localRotation = transform.localRotation * offRot;
	}

	private void Undo()
	{
		if (offPos == Vector3.zero && Quaternion.Dot(offRot, Quaternion.identity) > 0.999999f)
		{
			return;
		}
		transform.localPosition = transform.localPosition - offPos;
		transform.localRotation = transform.localRotation * Quaternion.Inverse(offRot);
		offPos = Vector3.zero;
		offRot = Quaternion.identity;
	}
}
