// ORIGINAL PROJECT ATTRIBUTION
// Project made by Tdiz (https://github.com/Tdiz-1). This notice must not be removed.
// Please preserve the original developer credits and attribution.
// This project contains substantial restoration, development,
// optimization, and implementation work by the credited developer.
// Future modifications and contributions should retain existing
// attribution and acknowledge the original work.

// Rebuilt from the decompiled build (IL2CPP ISIL / ARM64 of VoiceBoost), not the original source.
// Makes a voice louder on the audio thread: gain (times the player's VOICE CHAT VOLUME, GillaVoiceVolume.Factor),
// held under 0.9 by a peak limiter. The limiter's envelope jumps up to each frame's loudest boosted sample at
// once and lets go a little every frame (Release: about 60 ms), and the frame is scaled so the envelope
// lands on 0.9.
using UnityEngine;

[RequireComponent(typeof(AudioSource))]
public class VoiceBoost : MonoBehaviour
{
	[Tooltip("How many times louder: 2.5 is about +8 dB, 4 about +12 dB.")]
	[Range(1, 6)]
	public float gain = 4f;
	// Where the limiter holds the boosted peaks.
	private const float Ceiling = 0.9f;

	// The audio thread's: the peak level heard lately, and how far it falls back each frame.
	private float envelope;
	private float release;

	private void OnEnable()
	{
		GillaVoiceVolume.Ready();
		release = Release(AudioSettings.outputSampleRate);
		AudioSettings.OnAudioConfigurationChanged += RateChanged;
	}

	private void OnDisable()
	{
		AudioSettings.OnAudioConfigurationChanged -= RateChanged;
	}

	private void RateChanged(bool deviceWasChanged)
	{
		release = Release(AudioSettings.outputSampleRate);
	}

	// How much of the way to a quieter peak the envelope goes each frame (a 60 ms time constant; rates under 8 kHz count as 8 kHz).
	public static float Release(int rate)
	{
		if (rate <= 8000)
		{
			rate = 8000;
		}
		return 1f - Mathf.Exp(-1f / (rate * 0.06f));
	}

	private void OnAudioFilterRead(float[] data, int channels)
	{
		float g = gain * GillaVoiceVolume.Factor;
		// Before OnEnable has set it: about Release(48000).
		float rel = release > 0f ? release : 0.000347137451f;
		if (data == null || data.Length < channels)
		{
			return;
		}
		for (int at = 0; at + channels <= data.Length; at += channels)
		{
			float peak = 0f;
			for (int c = 0; c < channels; c++)
			{
				float a = g * Mathf.Abs(data[at + c]);
				if (a > peak) peak = a;
			}
			float env = envelope;
			env = peak > env ? peak : env + rel * (peak - env);
			envelope = env;
			float k = g;
			if (env > Ceiling)
			{
				k = g * (Ceiling / env);
			}
			for (int c = 0; c < channels; c++)
			{
				data[at + c] = k * data[at + c];
			}
		}
	}
}
