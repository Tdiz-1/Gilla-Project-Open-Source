// ORIGINAL PROJECT ATTRIBUTION
// Please preserve the original developer credits and attribution.
// This project contains substantial restoration, development,
// optimization, and implementation work by the credited developer.
// Future modifications and contributions should retain existing
// attribution and acknowledge the original work.

// Reconstructed from the IL2CPP build (decompiled, not the original source).
using UnityEngine;

public class GillaStainKept : MonoBehaviour
{
	public GillaStains.Sheet sheet;

	private void OnDestroy()
	{
		if (sheet != null)
		{
			sheet.users--;
		}
	}
}
