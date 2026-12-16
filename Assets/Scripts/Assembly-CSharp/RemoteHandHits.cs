// ORIGINAL PROJECT ATTRIBUTION
// Please preserve the original developer credits and attribution.
// This project contains substantial restoration, development,
// optimization, and implementation work by the credited developer.
// Future modifications and contributions should retain existing
// attribution and acknowledge the original work.

// Reconstructed from the IL2CPP build (decompiled, not the original source).
using UnityEngine;

public class RemoteHandHits : MonoBehaviour
{
	public Transform left;
	public Transform right;
	[Tooltip("How near a surface a hand counts as on it (m). The locomotion keeps hands 0.05 m off.")]
	public float reach = 0.075f;
	[Tooltip("Slower than this (m/s) and a hand settling on something makes no sound.")]
	public float minSpeed = 0.4f;
	[Tooltip("Hand speed (m/s) for a full-volume hit.")]
	public float hardHitSpeed = 3f;
	public float volume = 0.7f;
	[Tooltip("Ignore re-touches this soon after the last one (hands sliding along a wall).")]
	public float minInterval = 0.08f;
	[Tooltip("A touch only counts if the hand was off everything at least this long first (s): a hand resting on the floor jitters in and out of reach.")]
	public float minAirTime = 0.1f;
	private const int Solid = -5893;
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

	private void Start()
	{
		sources = new AudioSource[3];
		for (int i = 0; i < sources.Length; i++)
		{
			GameObject go = new GameObject("HandHit" + i.ToString());
			go.transform.SetParent(transform, false);
			AudioSource src = go.AddComponent<AudioSource>();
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
			// Each ape's looks start at a different moment, so they don't all land on the same frame.
			waited = Random.value * LookEvery;
			return;
		}
		// Looked at 30-45 times a second, not every frame: two physics searches per hand per remote ape
		// every frame was the cost, and the hands it follows only move with the network that often anyway.
		// A hand on something stays there (the locomotion holds it 0.05 m off), so a touch still shows.
		waited += dt;
		if (waited < LookEvery)
		{
			return;
		}
		dt = Mathf.Max(waited, 0.0001f);
		waited = 0f;
		coolL -= dt;
		coolR -= dt;
		Vector3 l = left.position;
		Vector3 r = right.position;
		// Out of earshot (its sounds fade out by 15 m): no searching, its hands count as off everything.
		Camera cam = Camera.main;
		if (cam != null && (cam.transform.position - l).sqrMagnitude > Earshot * Earshot && (cam.transform.position - r).sqrMagnitude > Earshot * Earshot)
		{
			Away(l, ref wasL, ref lastL, ref offL, ref speedL, dt);
			Away(r, ref wasR, ref lastR, ref offR, ref speedR, dt);
			return;
		}
		Hand(l, ref wasL, ref lastL, ref coolL, ref offL, ref speedL, dt);
		Hand(r, ref wasR, ref lastR, ref coolR, ref offR, ref speedR, dt);
	}

	private const float LookEvery = 1f / 40f;
	private const float Earshot = 20f;
	private float waited;

	// A hand too far away to be heard: kept moving and off everything, as a hand in the air would be.
	private static void Away(Vector3 pos, ref bool was, ref Vector3 last, ref float off, ref float lastSpeed, float dt)
	{
		lastSpeed = (pos - last).magnitude / dt;
		last = pos;
		off += dt;
		was = false;
	}

	private void Hand(Vector3 pos, ref bool was, ref Vector3 last, ref float cool, ref float off, ref float lastSpeed, float dt)
	{
		Vector3 delta = pos - last;
		float prevSpeed = lastSpeed;
		last = pos;
		float speed = delta.magnitude / dt;
		lastSpeed = speed;
		float hitSpeed = Mathf.Max(speed, prevSpeed);
		bool touching;
		if (speed <= 30f)
		{
			float r = reach * Mathf.Max(transform.lossyScale.y, 0.2f);
			var surface = Surfaces.Under(pos, r, Solid);
			touching = surface != null;
			if (touching)
			{
				if (!was && cool <= 0f && minAirTime <= off && minSpeed <= hitSpeed)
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
				off = off + dt;
			}
		}
		else
		{
			touching = false;
		}
		was = touching;
	}
}
