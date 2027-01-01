// ORIGINAL PROJECT ATTRIBUTION
// Project made by Tdiz (https://github.com/Tdiz-1). This notice must not be removed.
// Please preserve the original developer credits and attribution.
// This project contains substantial restoration, development,
// optimization, and implementation work by the credited developer.
// Future modifications and contributions should retain existing
// attribution and acknowledge the original work.

// Rebuilt from the decompiled build (IL2CPP ISIL and its ARM64). MonsterOnShow: a monster model on a stand
// (the shop's and BE THE MONSTER's lobby's). Its Animators always animate and fire no events; its tools are
// put in their show state (the Robot's saw isn't a demo, the Skewer's blades and the Auger's drill stay out,
// the Grapple's hook is shown). Its Animators pause while no camera is within 30 m. A monster that's coming
// soon (MonsterChoice.ComingSoon) is drawn in the coming-soon dots (GillaSoonDots, or the dots material
// found under a "Dots" object), or tinted red where there are none.
using UnityEngine;
using UnityEngine.Rendering;

public class MonsterOnShow : MonoBehaviour
{
	private static readonly Color Soon = new Color(0.5f, 0.11f, 0.1f, 1f);

	private static readonly int BaseColor = Shader.PropertyToID("_BaseColor");

	private static readonly int ColorId = Shader.PropertyToID("_Color");

	private Animator[] anims;

	private float lookAt;

	private bool paused;

	private void Awake()
	{
		foreach (Animator a in GetComponentsInChildren<Animator>(true))
		{
			a.fireEvents = false;
			a.cullingMode = AnimatorCullingMode.AlwaysAnimate;
		}
		foreach (RobotSaw saw in GetComponentsInChildren<RobotSaw>(true))
		{
			saw.demo = false;
		}
		foreach (SkewerBlades blades in GetComponentsInChildren<SkewerBlades>(true))
		{
			blades.KeepOut();
		}
		foreach (AugerDrill drill in GetComponentsInChildren<AugerDrill>(true))
		{
			drill.KeepOut();
		}
		foreach (GrappleHook hook in GetComponentsInChildren<GrappleHook>(true))
		{
			hook.OnShow();
		}
		if (MonsterChoice.ComingSoon(name))
		{
			Dotted();
		}
	}

	// About twice a second: the Animators stop while the camera is more than 30 m away.
	private void Update()
	{
		if (Time.unscaledTime < lookAt)
		{
			return;
		}
		lookAt = Time.unscaledTime + 0.45f + Random.value * 0.1f;
		Camera cam = Camera.main;
		bool far = cam != null && (cam.transform.position - transform.position).sqrMagnitude > 900f;
		if (paused == far)
		{
			return;
		}
		paused = far;
		if (anims == null)
		{
			anims = GetComponentsInChildren<Animator>(true);
		}
		for (int i = 0; i < anims.Length; i++)
		{
			Animator a = anims[i];
			if (a != null)
			{
				a.keepAnimatorStateOnDisable = true;
				a.enabled = !far;
			}
		}
	}

	private void Dotted()
	{
		Material dots = GillaContent.ScaleFogGroup<Material>("GillaSoonDots");
		if (dots == null)
		{
			dots = NearestDots();
		}
		foreach (Renderer r in GetComponentsInChildren<Renderer>(true))
		{
			if (dots == null)
			{
				Redden(r);
				continue;
			}
			Material[] mats = new Material[r.sharedMaterials.Length];
			for (int i = 0; i < mats.Length; i++)
			{
				mats[i] = dots;
			}
			r.sharedMaterials = mats;
			r.shadowCastingMode = ShadowCastingMode.Off;
		}
	}

	// The nearest "Dots" object's (an ApeIdle's) dots material.
	private Material NearestDots()
	{
		Material best = null;
		float bestD = float.MaxValue;
		foreach (ApeIdle idle in FindObjectsByType<ApeIdle>(FindObjectsSortMode.None))
		{
			if (idle.name != "Dots")
			{
				continue;
			}
			Renderer r = idle.GetComponentInChildren<Renderer>();
			if (r == null || r.sharedMaterial == null)
			{
				continue;
			}
			float d = (idle.transform.position - transform.position).sqrMagnitude;
			if (d < bestD)
			{
				bestD = d;
				best = r.sharedMaterial;
			}
		}
		return best;
	}

	// Each material's own colour, tinted by Soon.
	private static void Redden(Renderer r)
	{
		MaterialPropertyBlock block = new MaterialPropertyBlock();
		Material[] mats = r.sharedMaterials;
		for (int i = 0; i < mats.Length; i++)
		{
			Material m = mats[i];
			if (m == null)
			{
				continue;
			}
			r.GetPropertyBlock(block, i);
			if (m.HasProperty(BaseColor))
			{
				block.SetColor(BaseColor, m.GetColor(BaseColor) * Soon);
			}
			if (m.HasProperty(ColorId))
			{
				block.SetColor(ColorId, m.GetColor(ColorId) * Soon);
			}
			r.SetPropertyBlock(block, i);
		}
	}
}
