// ORIGINAL PROJECT ATTRIBUTION
// Project made by Tdiz (https://github.com/Tdiz-1). This notice must not be removed.
// Please preserve the original developer credits and attribution.
// This project contains substantial restoration, development,
// optimization, and implementation work by the credited developer.
// Future modifications and contributions should retain existing
// attribution and acknowledge the original work.

// Rebuilt from the decompiled build (ISIL).
using UnityEngine;

// Sits on a sawn-off piece that kept a copy of the carve field: frees that 3D texture when the piece goes.
public class GillaCarveSnapshot : MonoBehaviour
{
	public Texture3D tex;

	private void OnDestroy()
	{
		if (tex != null)
		{
			Object.Destroy(tex);
		}
	}
}
