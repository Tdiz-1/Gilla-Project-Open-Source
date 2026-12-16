// ORIGINAL PROJECT ATTRIBUTION
// Please preserve the original developer credits and attribution.
// This project contains substantial restoration, development,
// optimization, and implementation work by the credited developer.
// Future modifications and contributions should retain existing
// attribution and acknowledge the original work.

// Reconstructed from the IL2CPP build (decompiled, not the original source).
using UnityEngine;
using PlayFab;

public partial class GillaCloud : MonoBehaviour
{
	private void SaveProfile_b__73_1(PlayFabError error)
	{
		profileUnsaved = true;
		nextProfile = Time.unscaledTime + 20f;
		Debug.LogWarning("[GillaCloud] couldn't save what you wear: " + error.GenerateErrorReport());
	}
}
