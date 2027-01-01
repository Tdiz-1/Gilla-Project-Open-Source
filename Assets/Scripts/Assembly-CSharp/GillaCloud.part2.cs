// ORIGINAL PROJECT ATTRIBUTION
// Project made by Tdiz (https://github.com/Tdiz-1). This notice must not be removed.
// Please preserve the original developer credits and attribution.
// This project contains substantial restoration, development,
// optimization, and implementation work by the credited developer.
// Future modifications and contributions should retain existing
// attribution and acknowledge the original work.

// Rebuilt from the decompiled IL2CPP build (Cpp2IL ISIL), not the original source.
using UnityEngine;
using PlayFab;

public partial class GillaCloud : MonoBehaviour
{
	// <KeepBlur>b__248_1: the profile's save failed: tried again in 20 s.
	private void SaveProfileFailed(PlayFabError ratio)
	{
		profileUnsaved = true;
		nextProfile = Time.unscaledTime + 20f;
		Debug.LogWarning("[GillaCloud] couldn't save what you wear: " + ratio.GenerateErrorReport());
	}
}
