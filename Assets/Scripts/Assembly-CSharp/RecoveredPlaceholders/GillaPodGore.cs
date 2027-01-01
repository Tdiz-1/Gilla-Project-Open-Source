// ORIGINAL PROJECT ATTRIBUTION
// Project made by Tdiz (https://github.com/Tdiz-1). This notice must not be removed.
// Please preserve the original developer credits and attribution.
// This project contains substantial restoration, development,
// optimization, and implementation work by the credited developer.
// Future modifications and contributions should retain existing
// attribution and acknowledge the original work.

// RECOVERED: rebuilt from the decompiled build (D:\asdasasdsad) ISIL; logic follows the shipped build.
using System;
using UnityEngine;

// Pre-gores a display body (e.g. a corpse in a pod) once when play starts: adds the listed
// wounds, throws the listed blood splashes and stamps the listed blood hits onto it.
[ExecuteAlways]
public class GillaPodGore : MonoBehaviour
{
	[Serializable]
	public struct Wound
	{
		public GoreSection section;

		public Vector3 onBody;
	}

	[Serializable]
	public struct Hit
	{
		public Vector3 at;

		public float radius;
	}

	[Serializable]
	public struct Throw
	{
		public Vector3 from;

		public float reach;

		public float strength;
	}

	public Dismemberment body;

	public Wound[] wounds = new Wound[0];

	public Throw[] throws = new Throw[0];

	public Hit[] hits = new Hit[0];

	private bool done;

	private GameObject preview;

	private double nextLook;

	private void Start()
	{
		if (Application.isPlaying)
		{
			Apply();
		}
	}

	private void OnEnable()
	{
	}

	private void OnDisable()
	{
		Unpreview();
	}

	public void Apply()
	{
		if (done)
		{
			return;
		}
		if (body == null)
		{
			return;
		}
		done = true;
		Hurt(body);
	}

	private void Hurt(Dismemberment target)
	{
		GillaWounds w = GillaWounds.On(target);
		if (wounds == null || w == null)
		{
			return;
		}
		for (int i = 0; i < wounds.Length; i++)
		{
			w.Add(wounds[i].section, wounds[i].onBody, -1f);
		}

		if (!GillaSplatter.OnBodies)
		{
			return;
		}

		GillaBloodied blood = GillaBloodied.On(target);
		if (throws == null || blood == null)
		{
			return;
		}
		for (int i = 0; i < throws.Length; i++)
		{
			Throw t = throws[i];
			blood.Splash(transform.TransformPoint(t.from), t.reach, t.strength);
		}

		if (hits == null)
		{
			return;
		}
		for (int i = 0; i < hits.Length; i++)
		{
			Hit h = hits[i];
			blood.Hit(transform.TransformPoint(h.at), h.radius, GillaSplatter.Stuff.Blood);
		}
	}

	private void Unpreview()
	{
		if (preview != null)
		{
			DestroyImmediate(preview);
			preview = null;
		}
		if (body != null)
		{
			// Edit-mode previews hide the real body; make sure it renders again.
			foreach (Renderer r in body.GetComponentsInChildren<Renderer>(true))
			{
				if (r != null)
				{
					r.forceRenderingOff = false;
				}
			}
		}
	}
}
