// ORIGINAL PROJECT ATTRIBUTION
// Project made by Tdiz (https://github.com/Tdiz-1). This notice must not be removed.
// Please preserve the original developer credits and attribution.
// This project contains substantial restoration, development,
// optimization, and implementation work by the credited developer.
// Future modifications and contributions should retain existing
// attribution and acknowledge the original work.

// RECOVERED: rebuilt from the decompiled build (D:\asdasasdsad export + Cpp2IL ISIL/ARM64), not the original source.
// The sound and light that go with the Gilla/RainWindow glass. Each run is a line of windows (local to this
// object) with a rain loop that slides along it to the point nearest your ears, and is switched off out of
// earshot. The lightning follows the shader's own clock (the same hash, the same _FlashEvery periods) so a
// flash seen on the glass comes with a thunder clap a little later (later the farther away it is), and,
// if there's a flash Light, a light pulse in the room.
using System;
using UnityEngine;

public class GillaRainWindows : MonoBehaviour
{
	[Serializable]
	public struct Run
	{
		public Vector3 from;

		public Vector3 to;

		public AudioSource rain;
	}

	public Run[] runs = new Run[0];

	public Material glass;

	public AudioSource thunder;

	public AudioClip[] claps = new AudioClip[0];

	public float nearestDelay = 0.4f;

	public float farthestDelay = 2f;

	public Light flash;

	public float flashMost;

	private static readonly int FlashEvery = Shader.PropertyToID("_FlashEvery");

	// The shader's lightning period this is in (-1 none yet).
	private int slot = -1;

	// When this period's flash is seen (Time.time), -1 none to come.
	// RECOVERY: unsure — the build's constructor sets strikeAt and clapAt from one vector constant the
	// disassembler didn't decode; -1 (none to come) assumed, so no clap plays on the first frame.
	private float strikeAt = -1f;

	// When its thunder is heard, -1 none to come.
	private float clapAt = -1f;

	// When the last flash was seen.
	private float struckAt = -10f;

	// How far away the last strike was, 0 near to 1 far.
	private float away;

	private void OnEnable()
	{
		slot = -1;
		strikeAt = 0f;
	}

	private void Update()
	{
		AudioListener ears = GillaEars.Listening;
		if (ears == null)
		{
			return;
		}
		float nearest = Follow(ears.transform.position);
		Strikes();
		Flash();
		if (clapAt < 0f || Time.time < clapAt)
		{
			return;
		}
		clapAt = -1f;
		if (thunder == null || claps.Length == 0)
		{
			return;
		}
		// Out of earshot of every window: no clap.
		if (nearest > thunder.maxDistance)
		{
			return;
		}
		// RECOVERY: unsure — the build rounds away * (claps - 1) with a call; read as Mathf.RoundToInt.
		AudioClip clip = claps[Mathf.RoundToInt(away * (claps.Length - 1))];
		if (clip != null)
		{
			// Farther strikes are quieter.
			thunder.PlayOneShot(clip, Mathf.Clamp01(away) * -0.3f + 1f);
		}
	}

	// Moves each run's rain to the point of it nearest the ears (switching it on within earshot, with a metre
	// of slack either way so it doesn't flicker), and the thunder to the nearest of those. Returns that distance.
	private float Follow(Vector3 ear)
	{
		float best = float.MaxValue;
		Vector3 nearest = ear;
		Run[] list = runs;
		for (int i = 0; i < list.Length; i++)
		{
			Run run = list[i];
			if (run.rain == null)
			{
				continue;
			}
			Vector3 a = transform.TransformPoint(run.from);
			Vector3 b = transform.TransformPoint(run.to);
			Vector3 at = Closest(a, b, ear);
			GameObject go = run.rain.gameObject;
			Transform t = go.transform;
			float d = (at - ear).magnitude;
			t.position = at;
			float reach = run.rain.maxDistance + (go.activeSelf ? 2f : 1f);
			bool hear = d < reach;
			if (go.activeSelf != hear)
			{
				go.SetActive(hear);
			}
			if (d < best)
			{
				best = d;
				nearest = at;
			}
		}
		if (thunder != null)
		{
			thunder.transform.position = nearest;
		}
		return best;
	}

	// The shader's lightning, worked out the same way: one chance per _FlashEvery seconds (70% flash),
	// at a moment in the period from the same hash. When it's seen, its clap is timed by how far it is.
	private void Strikes()
	{
		float period = 12f;
		if (glass != null)
		{
			period = glass.GetFloat(FlashEvery);
		}
		period = Mathf.Max(period, 2f);
		// The shader's clock wraps every hour.
		float t = Mathf.Repeat(Time.time, 3600f);
		int now = (int)Mathf.Floor(t / period);
		if (now != slot)
		{
			slot = now;
			strikeAt = -1f;
			if (Hash(now, 99) >= 0.3f)
			{
				float at = period * now + (period - 1.8f) * Hash(now, 1234);
				if (t < at + 0.1f)
				{
					strikeAt = Time.time + at - t;
				}
			}
		}
		if (strikeAt < 0f || Time.time < strikeAt)
		{
			return;
		}
		if (clapAt < 0f)
		{
			away = Hash(slot, 41);
			clapAt = strikeAt + nearestDelay + (farthestDelay - nearestDelay) * Mathf.Clamp01(away);
		}
		struckAt = strikeAt;
		strikeAt = -1f;
	}

	// The room light: a quick rise, a short decay, gone 1.8 s after the strike.
	private void Flash()
	{
		if (flash == null)
		{
			return;
		}
		float since = Time.time - struckAt;
		float bright = 0f;
		if (since < 1.8f)
		{
			float x = Mathf.Clamp01(since / 0.14f);
			float rise = x * (x * 3f) - x * (x * (x + x));
			float decay = Mathf.Exp(Mathf.Max(since + -0.14f, 0f) * -3.2f);
			float fade = Mathf.Clamp01((1.8f - since) * 4f);
			bright = decay * rise * fade;
		}
		if (flash.enabled != bright > 0f)
		{
			flash.enabled = bright > 0f;
		}
		if (bright > 0f)
		{
			flash.intensity = bright * flashMost;
		}
	}

	// The point of segment a-b nearest p.
	private static Vector3 Closest(Vector3 a, Vector3 b, Vector3 p)
	{
		Vector3 ab = b - a;
		float len2 = ab.x * ab.x + ab.y * ab.y + ab.z * ab.z;
		if (len2 < 1e-6f)
		{
			return a;
		}
		float k = Mathf.Clamp01(((p.x - a.x) * ab.x + (p.y - a.y) * ab.y + (p.z - a.z) * ab.z) / len2);
		return a + ab * k;
	}

	// The shader's RainHash01: an integer hash of a cell, 0..1.
	public static float Hash(int x, int y)
	{
		uint qx = unchecked((uint)(x + 32768) * 1597334677u);
		uint qy = unchecked((uint)(y + 32768) * 3812015801u);
		uint n = unchecked((qx ^ qy) * 1597334677u);
		n ^= n >> 16;
		n = unchecked(n * 2246822519u);
		n ^= n >> 13;
		return (float)(n * (1.0 / 4294967296.0));
	}
}
