// ORIGINAL PROJECT ATTRIBUTION
// Project made by Tdiz (https://github.com/Tdiz-1). This notice must not be removed.
// Please preserve the original developer credits and attribution.
// This project contains substantial restoration, development,
// optimization, and implementation work by the credited developer.
// Future modifications and contributions should retain existing
// attribution and acknowledge the original work.

// Reconstructed from the IL2CPP build (decompiled, not the original source).
using UnityEngine;

public class Spin : MonoBehaviour
{
	public float degreesPerSecond = 35f;

	private void Update()
	{
		// Turns round the world's up axis (the build: Rotate(0, degreesPerSecond * dt, 0, Space.World)).
		transform.Rotate(0f, degreesPerSecond * Time.deltaTime, 0f, Space.World);
	}
}
