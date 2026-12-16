// ORIGINAL PROJECT ATTRIBUTION
// Please preserve the original developer credits and attribution.
// This project contains substantial restoration, development,
// optimization, and implementation work by the credited developer.
// Future modifications and contributions should retain existing
// attribution and acknowledge the original work.

// Reconstructed from the IL2CPP build (decompiled, not the original source).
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
