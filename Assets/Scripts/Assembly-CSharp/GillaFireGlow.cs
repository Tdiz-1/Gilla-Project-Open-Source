// ORIGINAL PROJECT ATTRIBUTION
// Project made by Tdiz (https://github.com/Tdiz-1). This notice must not be removed.
// Please preserve the original developer credits and attribution.
// This project contains substantial restoration, development,
// optimization, and implementation work by the credited developer.
// Future modifications and contributions should retain existing
// attribution and acknowledge the original work.

// Rebuilt from the decompiled build (IL2CPP, ISIL).
using UnityEngine;

public class GillaFireGlow : MonoBehaviour
{
	public Light lamp;
	public Renderer embers;
	[ColorUsage(false, true)]
	public Color glow = new Color(3f, 1.1f, 0.3f, 1f);
	public float seed = 1f;
	private MaterialPropertyBlock block;
	private float baseIntensity;

	private void Start()
	{
		block = new MaterialPropertyBlock();
		if (lamp != null)
		{
			baseIntensity = lamp.intensity;
		}
	}

	private void Update()
	{
		float t = Time.time;
		float slow = Mathf.PerlinNoise(seed, t * 1.1f);
		float fast = Mathf.PerlinNoise(seed + 7.3f, t * 6.5f);
		float k = slow * 0.2f + 0.74f + fast * 0.12f;
		if (lamp != null)
		{
			lamp.intensity = k * baseIntensity;
		}
		if (embers != null)
		{
			embers.GetPropertyBlock(block);
			block.SetColor("_BaseColor", glow * k);
			embers.SetPropertyBlock(block);
		}
	}
}
