// ORIGINAL PROJECT ATTRIBUTION
// Project made by Tdiz (https://github.com/Tdiz-1). This notice must not be removed.
// Please preserve the original developer credits and attribution.
// This project contains substantial restoration, development,
// optimization, and implementation work by the credited developer.
// Future modifications and contributions should retain existing
// attribution and acknowledge the original work.

// RECOVERED: rebuilt from the decompiled build (IL2CPP ISIL of GillaBlastThrough), not the original source.
// Marks something a blast goes through (a fence, a net, glass): Shielded asks whether anything solid
// that isn't marked so stands between a blast and a body.
using UnityEngine;

public class GillaBlastThrough : MonoBehaviour
{
	private static readonly RaycastHit[] met = new RaycastHit[16];

	// Whether something solid (on the solid layers, not a GillaBlastThrough) is between from and to.
	public static bool Shielded(Vector3 from, Vector3 to, int solid)
	{
		Vector3 way = to - from;
		float far = way.magnitude;
		if (far < 0.0001f)
		{
			return false;
		}
		int n = Physics.RaycastNonAlloc(from, way / far, met, far, solid, QueryTriggerInteraction.Ignore);
		if (n < 1)
		{
			return false;
		}
		for (int i = 0; i < n; i++)
		{
			if (!met[i].collider.TryGetComponent<GillaBlastThrough>(out GillaBlastThrough _))
			{
				return true;
			}
		}
		return false;
	}
}
