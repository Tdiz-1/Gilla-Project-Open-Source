// ORIGINAL PROJECT ATTRIBUTION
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
		// Turns round its own up axis. (The decompiled form, rotation * rotation * step * inverse(rotation),
		// turned it twice over by its own tilt: right only for something standing upright.)
		Transform t = transform;
		Quaternion step = Quaternion.Euler(0f, degreesPerSecond * Time.deltaTime, 0f);
		t.localRotation = t.localRotation * step;
	}
}
