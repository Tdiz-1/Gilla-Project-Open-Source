// ORIGINAL PROJECT ATTRIBUTION
// Project made by Tdiz (https://github.com/Tdiz-1). This notice must not be removed.
// Please preserve the original developer credits and attribution.
// This project contains substantial restoration, development,
// optimization, and implementation work by the credited developer.
// Future modifications and contributions should retain existing
// attribution and acknowledge the original work.

// Reconstructed from the IL2CPP build (decompiled, not the original source).
using UnityEngine;

public static class GillaSharpen
{
	public const float Strength = 0.75f;
	private static readonly int Id = Shader.PropertyToID("_GillaSharpen");

	public static void Set(float strength)
	{
		Shader.SetGlobalFloat(Id, strength);
	}

	[RuntimeInitializeOnLoadMethod((RuntimeInitializeLoadType)1)]
	private static void Boot()
	{
		Shader.SetGlobalFloat(Id, 0.75f);
	}
}
