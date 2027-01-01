// ORIGINAL PROJECT ATTRIBUTION
// Project made by Tdiz (https://github.com/Tdiz-1). This notice must not be removed.
// Please preserve the original developer credits and attribution.
// This project contains substantial restoration, development,
// optimization, and implementation work by the credited developer.
// Future modifications and contributions should retain existing
// attribution and acknowledge the original work.

// Rebuilt from the decompiled build (IL2CPP ISIL of AmbientLoop): loops its sound from a random point.
// GillaAudioVolume puts any source with an AmbientLoop in the Ambience group.
using UnityEngine;

[RequireComponent(typeof(AudioSource))]
public class AmbientLoop : MonoBehaviour
{
	private void OnEnable()
	{
		AudioSource source = GetComponent<AudioSource>();
		if (source.clip == null)
		{
			return;
		}
		source.loop = true;
		source.time = Random.Range(0f, source.clip.length);
		source.Play();
	}
}
