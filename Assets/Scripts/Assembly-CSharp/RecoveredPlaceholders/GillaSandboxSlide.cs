// ORIGINAL PROJECT ATTRIBUTION
// Project made by Tdiz (https://github.com/Tdiz-1). This notice must not be removed.
// Please preserve the original developer credits and attribution.
// This project contains substantial restoration, development,
// optimization, and implementation work by the credited developer.
// Future modifications and contributions should retain existing
// attribution and acknowledge the original work.

// RECOVERED: rebuilt from the decompiled shipped build (Cpp2IL ISIL + ARM64 of GillaSandboxSlide); fields and signatures from the build export.
// The sandbox room's slide. Its chute is described by a height profile (bed: heights along its length, in
// this object's space, z along it, y up, x across); Ride moves a falling thing (a body, a corpse) down
// it: kept inside its walls, held to the bed, sped up by the slope and slowed by drag. Near tells whether a
// head is around it. It plays a scrape (anything sliding on it) and a rush (you sliding) where the fastest
// slider is, and buzzes your hands while you go fast.
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.XR;

public class GillaSandboxSlide : MonoBehaviour
{
	public Collider chute;

	public float[] bed = new float[0];

	public float length = 10.4f;

	public float half;

	public float drag;

	public float landing;

	public AudioClip scrapeLoop;

	public AudioClip rushLoop;

	public static readonly List<GillaSandboxSlide> All = new List<GillaSandboxSlide>();

	private readonly Dictionary<Object, Vector3> was = new Dictionary<Object, Vector3>();

	private AudioSource scrape;

	private AudioSource rush;

	private Rigidbody you;

	private float loud;

	private float fast;

	private Vector3 loudAt;

	private void OnEnable()
	{
		All.Add(this);
	}

	private void OnDisable()
	{
		All.Remove(this);
		was.Clear();
		if (scrape != null) scrape.Stop();
		if (rush != null) rush.Stop();
	}

	[RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
	private static void Forget()
	{
		All.Clear();
	}

	// The bed's height (local y) this far along it (local z), between its samples.
	public float Bed(float along)
	{
		int n = bed.Length;
		if (n < 2) return 0f;
		float f = Mathf.Clamp01(along / length) * (n - 1);
		int i = (int)f;
		if (i >= n - 2) i = n - 2;
		float k = Mathf.Clamp01(f - i);
		return bed[i] + (bed[i + 1] - bed[i]) * k;
	}

	// Down the bed (local, unit), this far along it.
	public Vector3 Way(float along)
	{
		int steps = bed.Length - 1;
		float step = length / (steps > 1 ? steps : 1);
		float a = Mathf.Clamp(along - step * 0.5f, 0f, length - step);
		float drop = Bed(a + step) - Bed(a);
		Vector3 way = new Vector3(0f, drop, step);
		float m = way.magnitude;
		return m > 1e-05f ? way / m : Vector3.zero;
	}

	// Whether a head is by any slide (it, its walls, and where it lands).
	public static bool Near(Vector3 head)
	{
		foreach (GillaSandboxSlide s in All)
		{
			if (s == null) continue;
			Vector3 l = s.transform.InverseTransformPoint(head);
			if (Mathf.Abs(l.x) < s.half + 1.2f && l.z > -0.6f && l.z < s.length + s.landing && l.y > -4f && l.y < 9f)
			{
				return true;
			}
		}
		return false;
	}

	// Moves something at p (moving at vel) for dt on whichever slide it's on; false when it's on none.
	public static bool Ride(ref Vector3 p, ref Vector3 vel, float dt)
	{
		foreach (GillaSandboxSlide s in All)
		{
			if (s != null && s.Take(ref p, ref vel, dt))
			{
				return true;
			}
		}
		return false;
	}

	private bool Take(ref Vector3 p, ref Vector3 vel, float dt)
	{
		Vector3 l = transform.InverseTransformPoint(p);
		if (l.z < 0f || l.z >= length) return false;
		if (Mathf.Abs(l.x) > half) return false;
		float b = Bed(l.z);
		if (l.y < b + -0.4f || l.y > b + 1.5f) return false;
		Vector3 lv = transform.InverseTransformDirection(vel);
		float vx = lv.x;
		float vy = lv.y + dt * -9.81f;
		float vz = lv.z;
		float x = l.x + vx * dt;
		float z = l.z + vz * dt;
		// kept off its walls: a wall it reaches bounces it back a little
		float wall = half + -0.26f;
		if (Mathf.Abs(x) > wall)
		{
			x = x < 0f ? -wall : wall;
			if (vx * x > 0f) vx *= -0.25f;
		}
		float y = l.y + vy * dt;
		if (z < length && y <= Bed(z))
		{
			// on the bed: slides along it, slowed by drag
			Vector3 way = Way(z);
			float speed = vy * way.y + vz * way.z;
			float slow = drag * 9.81f * way.z * dt;
			speed = Mathf.Abs(speed) > slow ? speed + (speed > 0f ? -slow : slow) : 0f;
			speed = Mathf.Clamp(speed, -14f, 14f);
			vx *= Mathf.Exp(dt * -1.2f);
			vy = way.y * speed;
			vz = way.z * speed;
			y = Bed(z);
		}
		p = transform.TransformPoint(new Vector3(x, y, z));
		vel = transform.TransformDirection(new Vector3(vx, vy, vz));
		return true;
	}

	// On the bed (just over it, inside its walls).
	private bool On(Vector3 at)
	{
		Vector3 l = transform.InverseTransformPoint(at);
		if (l.z < 0f || l.z > length) return false;
		if (Mathf.Abs(l.x) > half + 0.1f) return false;
		float over = l.y - Bed(l.z);
		return over < 0.9f && over > -0.2f;
	}

	// Something's on the slide here now: how fast it's going (from where it was last frame) makes the scrape.
	private void Heard(Object thing, Vector3 at, float dt)
	{
		if (thing == null) return;
		if (On(at))
		{
			Vector3 before;
			if (was.TryGetValue(thing, out before))
			{
				float speed = Mathf.Min((at - before).magnitude / dt, 14f);
				if (speed > fast)
				{
					fast = speed;
					loudAt = at;
				}
			}
			was[thing] = at;
			return;
		}
		if (thing != null) was.Remove(thing);
	}

	private void Update()
	{
		float dt = Time.deltaTime;
		if (dt < 0.0001f) return;
		KillCam kc = KillCam.Local;
		if (kc == null || kc.head == null) return;
		Vector3 head = kc.head.position;
		if ((head - transform.position).sqrMagnitude > 1156f)
		{
			// far off (34 m): quiet
			if (was.Count >= 1) was.Clear();
			Play(0f, 0f, dt);
			return;
		}
		fast = 0f;
		float yours = Yours(kc);
		foreach (GillaDummy d in GillaDummy.All)
		{
			if (d != null && d.Standing) Heard(d, d.transform.position, dt);
		}
		foreach (GillaCorpse c in GillaCorpse.All)
		{
			if (c != null && c.Has(0)) Heard(c, c.MiddleNow, dt);
		}
		foreach (NetworkApe a in NetworkApe.All)
		{
			if (a == null || a.IsLocal || a.head == null) continue;
			Heard(a, a.head.position + Vector3.down * 0.35f, dt);
		}
		if (yours > fast)
		{
			fast = yours;
			loudAt = head + Vector3.down * 0.4f;
		}
		Play(fast, yours, dt);
		if (yours > 1.2f)
		{
			Buzz(0.12f + 0.45f * Mathf.Clamp01(yours / 9f));
		}
	}

	// How fast you're sliding down it (0 when you aren't on it).
	private float Yours(KillCam kc)
	{
		GorillaLocomotion.Player gt = GorillaLocomotion.Player.Instance;
		if (gt == null || kc == null || kc.Busy) return 0f;
		if (you == null) you = gt.GetComponent<Rigidbody>();
		Vector3 middle = kc.head.position + Vector3.down * (kc.heldEyesOver * MonsterPlayer.ApeSize);
		if (you == null || you.isKinematic) return 0f;
		if (!On(middle)) return 0f;
		return Mathf.Min(you.linearVelocity.magnitude, 14f);
	}

	private void Play(float speed, float yours, float dt)
	{
		float want = Mathf.Clamp01((speed + -0.8f) / 8.2f);
		loud = Mathf.MoveTowards(loud, want, dt * 5f);
		if (loud > 0.005f && scrape == null)
		{
			scrape = Make("Scrape", scrapeLoop);
			rush = Make("Rush", rushLoop);
		}
		if (scrape != null && speed > 0f && loud > 0.005f)
		{
			scrape.transform.position = loudAt;
		}
		Set(scrape, loud * 0.8f, Mathf.Clamp01(loud) * 0.45f + 0.55f);
		if (speed > 0f && rush != null)
		{
			rush.transform.position = loudAt;
		}
		Set(rush, yours > 0f ? loud * loud * 0.7f : 0f, Mathf.Clamp01(loud) * 0.5f + 0.9f);
	}

	private AudioSource Make(string name, AudioClip clip)
	{
		if (clip == null) return null;
		GameObject go = new GameObject(name);
		go.transform.SetParent(transform, false);
		AudioSource s = go.AddComponent<AudioSource>();
		s.clip = clip;
		s.loop = true;
		s.playOnAwake = false;
		s.spatialBlend = 1f;
		s.minDistance = 1.5f;
		s.maxDistance = 26f;
		s.rolloffMode = AudioRolloffMode.Linear;
		s.dopplerLevel = 0f;
		s.volume = 0f;
		GillaAudioVolume.Route(s, GillaAudioVolume.Kind.Sfx);
		return s;
	}

	private static void Set(AudioSource s, float volume, float pitch)
	{
		if (s == null) return;
		s.volume = volume;
		s.pitch = pitch;
		if (volume > 0.005f)
		{
			if (!s.isPlaying) s.Play();
		}
		else if (s.isPlaying)
		{
			s.Stop();
		}
	}

	private static void Buzz(float strength)
	{
		InputDevices.GetDeviceAtXRNode(XRNode.LeftHand).SendHapticImpulse(0, strength, 0.03f);
		InputDevices.GetDeviceAtXRNode(XRNode.RightHand).SendHapticImpulse(0, strength, 0.03f);
	}
}
