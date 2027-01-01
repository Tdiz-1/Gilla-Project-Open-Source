// ORIGINAL PROJECT ATTRIBUTION
// Project made by Tdiz (https://github.com/Tdiz-1). This notice must not be removed.
// Please preserve the original developer credits and attribution.
// This project contains substantial restoration, development,
// optimization, and implementation work by the credited developer.
// Future modifications and contributions should retain existing
// attribution and acknowledge the original work.

// Rebuilt from the decompiled build (IL2CPP, cpp2il ISIL and ARM64) -- not the original source.
// Someone else's hands hitting things: when a remote ape's hand comes onto a surface fast enough after being
// off everything a moment, the surface's hit sound plays there (Surfaces.Play), louder the harder it hit.
// Nothing is searched while they're further than 17 m from the camera or quiet (the monster's body draws them):
// their hands then count as resting. A hand that is gone (its arm torn off) makes no sound.
// Added to each remote NetworkApe (NetworkApe.Spawned binds gone and quiet).
using System;
using UnityEngine;

public class RemoteHandHits : MonoBehaviour
{
	public Transform left;
	public Transform right;
	// Whether that hand is gone (argument: the right hand). Set by NetworkApe.
	public Func<bool, bool> gone;
	// Whether its hands make no sound at all now. Set by NetworkApe.
	public Func<bool> quiet;
	[Tooltip("How near a surface a hand counts as on it (m). The locomotion keeps hands 0.05 m off.")]
	public float reach = 0.075f;
	[Tooltip("Slower than this (m/s) and a hand settling on something makes no sound.")]
	public float minSpeed = 0.4f;
	[Tooltip("Hand speed (m/s) for a full-volume hit.")]
	public float hardHitSpeed = 3f;
	public float volume = 0.7f;
	[Tooltip("Ignore re-touches this soon after the last one (hands sliding along a wall).")]
	public float minInterval = 0.08f;
	[Tooltip("A touch only counts if the hand was off everything at least this long first (s).")]
	public float minAirTime = 0.1f;
	private AudioSource[] sources;
	private int next;
	private bool wasL;
	private bool wasR;
	private bool started;
	private Vector3 lastL;
	private Vector3 lastR;
	private float coolL;
	private float coolR;
	private float offL;
	private float offR;
	private float speedL;
	private float speedR;

	// The layers a hand can sound on (everything but the ape's own layers).
	private const int Solid = -5893;
	// Further from the camera than this (17 m, squared): not listened for.
	private const float Earshot = 289f;

	private void Start()
	{
		sources = new AudioSource[3];
		for (int i = 0; i < sources.Length; i++)
		{
			GameObject go = new GameObject("HandHit" + i.ToString());
			go.transform.SetParent(transform, false);
			AudioSource src = go.AddComponent<AudioSource>();
			GillaAudioVolume.Route(src, GillaAudioVolume.Kind.Sfx);
			src.playOnAwake = false;
			src.spatialBlend = 1f;
			src.minDistance = 0.6f;
			src.maxDistance = 15f;
			src.rolloffMode = AudioRolloffMode.Linear;
			src.dopplerLevel = 0f;
			sources[i] = src;
		}
	}

	private void LateUpdate()
	{
		if (left == null || right == null || sources == null)
		{
			return;
		}
		float dt = Time.deltaTime;
		if (!started)
		{
			lastL = left.position;
			lastR = right.position;
			started = true;
			return;
		}
		Camera cam = Camera.main;
		if ((cam != null && (cam.transform.position - transform.position).sqrMagnitude > Earshot) || (quiet != null && quiet()))
		{
			// Out of earshot or quiet: its hands count as resting where they are.
			wasL = true;
			wasR = true;
			offL = 0f;
			offR = 0f;
			speedL = 0f;
			speedR = 0f;
			lastL = left.position;
			lastR = right.position;
			return;
		}
		dt = Mathf.Max(dt, 0.0001f);
		coolL -= dt;
		coolR -= dt;
		if (gone != null && gone(false))
		{
			wasL = false;
			lastL = left.position;
			speedL = 0f;
		}
		else
		{
			Hand(left.position, ref wasL, ref lastL, ref coolL, ref offL, ref speedL, dt);
		}
		if (gone != null && gone(true))
		{
			wasR = false;
			lastR = right.position;
			speedR = 0f;
		}
		else
		{
			Hand(right.position, ref wasR, ref lastR, ref coolR, ref offR, ref speedR, dt);
		}
	}

	private void Hand(Vector3 pos, ref bool was, ref Vector3 last, ref float cool, ref float off, ref float lastSpeed, float dt)
	{
		Vector3 delta = pos - last;
		last = pos;
		float speed = delta.magnitude / dt;
		float hitSpeed = speed > lastSpeed ? speed : lastSpeed;
		lastSpeed = speed;
		bool touching = false;
		// Faster than 30 m/s is a jump (a teleport), not a hit.
		if (speed <= 30f)
		{
			float r = reach * Mathf.Max(transform.lossyScale.y, 0.2f);
			Collider surface = Surfaces.Under(pos, r, Solid);
			touching = surface != null;
			if (touching)
			{
				if (!was && !(cool > 0f) && off >= minAirTime && hitSpeed >= minSpeed)
				{
					AudioSource src = sources[next];
					next = (next + 1) % sources.Length;
					src.transform.position = pos;
					float t = hitSpeed / hardHitSpeed;
					float k;
					if (t < 0f)
					{
						k = 0.35f;
					}
					else if (t > 1f)
					{
						k = 1f;
					}
					else
					{
						k = t * 0.65f + 0.35f;
					}
					Surfaces.Play(src, surface, volume * k, 0.92f, 1.08f);
					cool = minInterval;
				}
				off = 0f;
			}
			else
			{
				off += dt;
			}
		}
		was = touching;
	}
}
