// ORIGINAL PROJECT ATTRIBUTION
// Please preserve the original developer credits and attribution.
// This project contains substantial restoration, development,
// optimization, and implementation work by the credited developer.
// Future modifications and contributions should retain existing
// attribution and acknowledge the original work.

// Reconstructed from the IL2CPP build (decompiled, not the original source).
// Makes a voice louder on the audio thread: gain, held under full scale by a peak limiter (an
// envelope that jumps up to every peak at once and lets go over Release's time, so loud words are
// turned down smoothly instead of clipping), then a soft knee for what still gets through.
using System;
using UnityEngine;

[RequireComponent(typeof(AudioSource))]
public class VoiceBoost : MonoBehaviour
{
	[Tooltip("How many times louder: 2.5 is about +8 dB, 4 about +12 dB.")]
	[Range(1, 6)]
	public float gain = 4f;
	private const float Knee = 0.6f;
	// Where the limiter holds the boosted peaks (just under full scale).
	private const float Ceiling = 0.95f;
	// How long the limiter takes to let a loud peak go (s).
	private const float ReleaseSeconds = 0.15f;

	// The audio thread's: the peak level heard lately, and how much of it is kept each sample.
	private float envelope;
	private float release;

	private void OnEnable()
	{
		envelope = 0f;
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
		envelope = 0f;
	}

	// How much of the envelope is kept each sample at this sample rate (it falls to a third in ReleaseSeconds).
	public static float Release(int rate)
	{
		if (rate < 1)
		{
			rate = 48000;
		}
		return Mathf.Exp(-1f / (ReleaseSeconds * rate));
	}

	private void OnAudioFilterRead(float[] data, int channels)
	{
		float g = gain < 1f ? 1f : gain;
		float keep = release;
		if (!(keep > 0f && keep < 1f))
		{
			keep = Release(48000);
		}
		float env = envelope;
		if (float.IsNaN(env) || float.IsInfinity(env))
		{
			env = 0f;
		}
		for (int i = 0; i < data.Length; i++)
		{
			float x = data[i];
			float a = Mathf.Abs(x);
			env = a > env ? a : env * keep;
			float peak = env * g;
			float k = peak > Ceiling ? Ceiling / peak : 1f;
			float s = x * g * k;
			float result = s;
			if (Mathf.Abs(s) > Knee)
			{
				float shaped = (float)Math.Tanh((Mathf.Abs(s) - Knee) / (1f - Knee)) * (1f - Knee) + Knee;
				result = s >= 0f ? shaped : -shaped;
			}
			data[i] = result;
		}
		envelope = env;
	}
}
