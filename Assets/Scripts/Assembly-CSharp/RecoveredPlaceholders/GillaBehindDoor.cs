// ORIGINAL PROJECT ATTRIBUTION
// Project made by Tdiz (https://github.com/Tdiz-1). This notice must not be removed.
// Please preserve the original developer credits and attribution.
// This project contains substantial restoration, development,
// optimization, and implementation work by the credited developer.
// Future modifications and contributions should retain existing
// attribution and acknowledge the original work.

// RECOVERED: rebuilt from the decompiled build (IL2CPP / Cpp2IL ISIL). Logic follows the shipped code.
using UnityEngine;

// Plays an occasional knock (or, rarely, a voice) from behind a closed door when the
// local camera is close enough to hear it.
public class GillaBehindDoor : MonoBehaviour
{
	public AudioSource shots;

	public AudioClip[] knocks;

	public AudioClip[] voices;

	// RECOVERY: the build's ctor writes everyMin..voiceVolume and voiceChance/hearFrom from packed
	// constants; only everyMin=14 and voiceChance=0.2 were resolved. The rest match the scene values.
	public float everyMin = 14f;

	public float everyMax = 40f;

	public float volume = 0.22f;

	public float voiceVolume = 0.12f;

	public float voiceChance = 0.2f;

	public float hearFrom = 10f;

	private float next;

	private void OnEnable()
	{
		next = Time.time + Random.Range(everyMin, everyMax);
	}

	private void Update()
	{
		if (Time.time < next)
		{
			return;
		}
		next = Time.time + Random.Range(everyMin, everyMax);
		if (shots == null)
		{
			return;
		}
		Camera cam = Camera.main;
		if (cam == null)
		{
			return;
		}
		Vector3 d = cam.transform.position - transform.position;
		if (d.sqrMagnitude > hearFrom * hearFrom)
		{
			return;
		}
		// Knock unless there are voices and the roll lands under voiceChance.
		bool knock = true;
		AudioClip[] list = knocks;
		if (voices != null && voices.Length != 0)
		{
			knock = Random.value >= voiceChance;
			list = knock ? knocks : voices;
		}
		if (list == null || list.Length == 0)
		{
			return;
		}
		AudioClip clip = list[Random.Range(0, list.Length)];
		if (clip == null)
		{
			return;
		}
		shots.pitch = knock ? Random.Range(0.78f, 0.95f) : Random.Range(0.94f, 1f);
		shots.PlayOneShot(clip, knock ? volume : voiceVolume);
	}
}
