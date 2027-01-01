// ORIGINAL PROJECT ATTRIBUTION
// Project made by Tdiz (https://github.com/Tdiz-1). This notice must not be removed.
// Please preserve the original developer credits and attribution.
// This project contains substantial restoration, development,
// optimization, and implementation work by the credited developer.
// Future modifications and contributions should retain existing
// attribution and acknowledge the original work.

// RECOVERED: rebuilt from the decompiled build (IL2CPP / Cpp2IL ISIL). Logic follows the shipped code.
using UnityEngine;

// A face (a menu stand's screen) that shows whether your level has unlocked it: Locked below Level, Open
// from it, and each later look once you reach its later level. Kept up to date as your XP changes.
public class GillaLevelLockedFace : MonoBehaviour
{
	public int level = 20;

	public Material locked;

	public Material open;

	public int[] laterLevels = new int[0];

	public Material[] laterLooks = new Material[0];

	public Renderer[] renderers = new Renderer[0];

	private void OnEnable()
	{
		GillaLevel.Changed += Apply;
		Apply();
	}

	private void OnDisable()
	{
		GillaLevel.Changed -= Apply;
	}

	private void Apply()
	{
		// The build works the level out from GillaLevel.Xp inline; GillaLevel.Level is the same sum.
		int now = GillaLevel.Level;
		Material look = now >= level ? open : locked;
		if (laterLevels != null)
		{
			for (int i = 0; i < laterLevels.Length; i++)
			{
				if (laterLooks == null || i >= laterLooks.Length) break;
				if (now < laterLevels[i]) continue;
				if (laterLooks[i] != null) look = laterLooks[i];
			}
		}
		if (look == null || renderers == null) return;
		for (int i = 0; i < renderers.Length; i++)
		{
			Renderer r = renderers[i];
			if (r != null && r.sharedMaterial != look) r.sharedMaterial = look;
		}
	}
}
