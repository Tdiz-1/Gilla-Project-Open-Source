// ORIGINAL PROJECT ATTRIBUTION
// Project made by Tdiz (https://github.com/Tdiz-1). This notice must not be removed.
// Please preserve the original developer credits and attribution.
// This project contains substantial restoration, development,
// optimization, and implementation work by the credited developer.
// Future modifications and contributions should retain existing
// attribution and acknowledge the original work.

// RECOVERED: rebuilt from the decompiled build (Cpp2IL ISIL of the shipped IL2CPP binary); names and signatures are the build export's.
// The sandbox room's train (machine 5): its button sets the beacons flashing and a rumble coming up the
// track (Warns s), a horn, and the gates (Gate Out ahead of it, Gate In behind) lift; then it runs From
// to To at Speed, the cars rocking, the wheels turning, clacks along the rails, and what's on the track it
// smashes (dummies and you crushed and thrown, bodies and props thrown and smashed). The gates come down
// after it, slamming, pushing you out of the way as they do, and it's put away.
using UnityEngine;

public class GillaSandboxTrain : GillaSandboxMachine
{
	public Transform train;

	public Transform nose;

	public Transform tail;

	public Transform from;

	public Transform to;

	public Transform gateOut;

	public Transform gateIn;

	public Transform[] axles = new Transform[0];

	public Transform[] cars = new Transform[0];

	public float[] wheels = new float[0];

	public Vector3[] axleWays = new Vector3[0];

	public Renderer[] beacons = new Renderer[0];

	public Vector3 into = Vector3.left;

	public float warns = 2.4f;

	public float speed = 22f;

	public float halfWide = 1.05f;

	public float tall = 2.5f;

	public float lift = 2.85f;

	public Color beaconOff = new Color(0.25f, 0.12f, 0.03f, 1f);

	public Color beaconOn = new Color(2.6f, 1.2f, 0.2f, 1f);

	public AudioClip rollLoop;

	public AudioClip[] hornSounds;

	public AudioClip[] gateSounds;

	public AudioClip[] slamSounds;

	public AudioClip[] clackSounds;

	public AudioClip[] smashSounds;

	private static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");

	private AudioSource roll;

	private AudioSource rollBack;

	private AudioSource rumble;

	private AudioSource horn;

	private MaterialPropertyBlock block;

	private Quaternion[] axleRest;

	private Vector3[] carRest;

	private Vector3 trainAhead;

	private Vector3 outRest;

	private Vector3 inRest;

	private float long_;

	private float ran;

	private float nextClack;

	private bool set;

	private bool outOpen;

	private bool outShut;

	private bool inOpen;

	private bool inShut;

	private bool honked;

	public override byte Code => 5;

	// The way it runs, From to To.
	private Vector3 Way
	{
		get
		{
			Vector3 d = to.position - from.position;
			float m = d.magnitude;
			return m > 1e-5f ? d / m : Vector3.zero;
		}
	}

	// How long the track is.
	private float Track => (from.position - to.position).magnitude;

	private void Set()
	{
		if (set) return;
		set = true;
		axleRest = new Quaternion[axles != null ? axles.Length : 0];
		for (int i = 0; axles != null && i < axles.Length; i++)
		{
			if (axles[i] != null) axleRest[i] = axles[i].localRotation;
		}
		carRest = new Vector3[cars != null ? cars.Length : 0];
		for (int i = 0; cars != null && i < cars.Length; i++)
		{
			if (cars[i] != null) carRest[i] = cars[i].localPosition;
		}
		if (gateOut != null) outRest = gateOut.position;
		if (gateIn != null) inRest = gateIn.position;
		if (nose != null && train != null)
		{
			// how far its nose is ahead of the train's middle, along the track
			trainAhead = Vector3.Project(nose.position - train.position, Way);
		}
		if (nose != null && tail != null) long_ = (nose.position - tail.position).magnitude;
		roll = Loop(rollLoop, nose, 3f, 34f);
		rollBack = Loop(rollLoop, tail, 3f, 34f);
		rumble = Loop(rollLoop, from, 2f, 30f);
		horn = Source("Horn", nose, 6f, 70f);
	}

	protected override void Begin()
	{
		Set();
		nextClack = 0f;
		outOpen = false;
		outShut = false;
		inOpen = false;
		inShut = false;
		honked = false;
		if (train == null) return;
		train.gameObject.SetActive(true);
		Put(0f);
	}

	protected override void Park()
	{
		if (train == null || nose == null || tail == null || from == null || to == null || gateOut == null || gateIn == null) return;
		Set();
		gateOut.position = outRest;
		gateIn.position = inRest;
		Put(0f);
		Light(false);
		train.gameObject.SetActive(false);
	}

	public void Rest()
	{
	}

	// The train's nose `along` m down the track, its wheels turned to match.
	private void Put(float along)
	{
		ran = along;
		train.position = from.position + Way * along - trainAhead;
		if (axles == null) return;
		for (int i = 0; i < axles.Length; i++)
		{
			if (axles[i] == null || wheels == null || i >= wheels.Length || axleRest == null || i >= axleRest.Length || axleWays == null || i >= axleWays.Length) continue;
			// RECOVERY: unsure — the order of rest and turn (rest * turn: about the axle's own axis).
			axles[i].localRotation = axleRest[i] * Quaternion.AngleAxis(along / wheels[i] * Mathf.Rad2Deg, axleWays[i]);
		}
	}

	private void Light(bool on)
	{
		if (block == null) block = new MaterialPropertyBlock();
		if (beacons == null) return;
		Color c = on ? beaconOn : beaconOff;
		for (int i = 0; i < beacons.Length; i++)
		{
			Renderer r = beacons[i];
			if (r == null) continue;
			r.GetPropertyBlock(block);
			block.SetColor(BaseColorId, c);
			r.SetPropertyBlock(block);
		}
	}

	protected override bool Run(float dt)
	{
		float t = T;
		float passesOut = warns + long_ / speed;           // the tail's past Gate Out
		float arrives = warns + Track / speed;             // the nose is at To
		float gone = arrives + (long_ + 0.6f) / speed;     // the tail's past Gate In
		Light(t < gone && Mathf.Repeat(t, 0.8f) < 0.45f);
		float opens = warns - 0.7f;
		Gate(gateOut, outRest, t - opens, passesOut + 0.15f - opens, ref outOpen, ref outShut);
		float opensIn = arrives - 0.7f;
		Gate(gateIn, inRest, t - opensIn, gone + 0.15f - opensIn, ref inOpen, ref inShut);
		if (!honked && t >= warns - 0.3f) Honk();
		if (t < warns)
		{
			// coming: the rumble up the track
			float k = t / warns;
			Hum(rumble, k * 0.85f, k * 0.25f + 0.6f);
			Rumble(from.position, k * 0.45f, 0.03f);
			return true;
		}
		if (t >= gone)
		{
			Hum(roll, 0f, 1f);
			Hum(rollBack, 0f, 1f);
			Hum(rumble, 0f, 1f);
			return t < gone + 1.2f;
		}
		Put((t - warns) * speed);
		// the cars rocking on the rails
		if (cars != null && carRest != null)
		{
			for (int i = 0; i < cars.Length && i < carRest.Length; i++)
			{
				Transform car = cars[i];
				if (car == null) continue;
				Vector3 bob = Vector3.up * (Mathf.Abs(Mathf.Sin(t * 13f + i * 1.3f)) * 0.018f);
				Transform parent = car.parent;
				car.localPosition = carRest[i] + (parent != null ? parent.InverseTransformVector(bob) : bob);
			}
		}
		Vector3 way = Way;
		Vector3 front = from.position + way * ran;
		float track = Track;
		Hum(roll, ran < track ? 1f : Mathf.Clamp01(1f - (ran - track) / long_), 1f);
		bool wasQuiet = rollBack == null || !rollBack.isPlaying;
		Hum(rollBack, Mathf.Clamp01((track + long_ - ran) / 6f), 1f);
		if (wasQuiet && rollBack != null && rollBack.isPlaying && rollBack.clip != null)
		{
			rollBack.time = rollBack.clip.length * 0.5f;   // not in step with the front's
		}
		Hum(rumble, Mathf.Clamp01(warns - t + 1f) * 0.85f, 0.85f);
		if (ran >= nextClack)
		{
			nextClack += 12f;
			float back = Mathf.Min(ran * 0.5f, long_ * 0.5f);
			Sfx.Play(clackSounds, front - way * back, 0.75f, 0.85f, 1.05f);
		}
		Rumble(front, 0.55f, 0.03f);
		Hit(front, way);
		return true;
	}

	private void Honk()
	{
		honked = true;
		if (hornSounds == null || hornSounds.Length == 0) return;
		AudioClip clip = hornSounds[Random.Range(0, hornSounds.Length)];
		if (clip == null) return;
		if (horn == null)
		{
			Sfx.Play(hornSounds, from.position + Vector3.up * 3f, 1f, 0.98f, 1.02f);
			return;
		}
		horn.pitch = Random.Range(0.98f, 1.02f);
		horn.volume = 1f;
		horn.PlayOneShot(clip);
	}

	// A gate t s after it starts to lift; down again at `shuts`, slamming, pushing you out from under it.
	private void Gate(Transform gate, Vector3 rest, float t, float shuts, ref bool open, ref bool shut)
	{
		if (gate == null || t < 0f) return;
		if (!open)
		{
			open = true;
			Sfx.Play(gateSounds, rest + Vector3.up * 2f, 1f, 1.05f, 1.15f);
		}
		if (t < shuts)
		{
			float k = Mathf.Clamp01(t / 0.55f);
			float o = 1f - k;
			gate.position = rest + Vector3.up * (lift * (1f - o * o));
			return;
		}
		float d = Mathf.Clamp01((t - shuts) / 0.35f);
		gate.position = rest + Vector3.up * (lift * (1f - d * d));
		if (d < 1f)
		{
			Vector3 room = gate == gateOut ? Way : -Way;
			Vector3 at = rest;
			Vector3 side = into;
			float high = lift;
			ThrowYou((p, r) =>
			{
				Vector3 o = p - at;
				if (Mathf.Abs(Vector3.Dot(o, room)) >= 1.2f) return false;
				if (Mathf.Abs(Vector3.Dot(o, side)) >= 1.5f) return false;
				return o.y < high;
			}, room * 5f + Vector3.up * 2f, 0.8f);
			return;
		}
		if (shut) return;
		shut = true;
		Sfx.Play(slamSounds, rest + Vector3.up, 1f, 0.9f, 1f);
		Rumble(rest, 0.8f, 0.15f);
	}

	// What the train's nose (front, going `way`) runs into.
	private void Hit(Vector3 front, Vector3 way)
	{
		float back = Mathf.Min(long_, ran);
		float end = Track - ran;
		Vector3 side = Vector3.Cross(Vector3.up, way);
		bool In(Vector3 p, float r)
		{
			Vector3 d = p - front;
			float along = Vector3.Dot(d, way);
			if (along >= r + 0.1f) return false;
			if (along <= -back) return false;
			// RECOVERY: unsure — the build also checks `along` against the track left (Track - ran) here.
			if (along >= end + r + 0.1f) return false;
			if (Mathf.Abs(Vector3.Dot(d, side)) >= halfWide + r) return false;
			if (d.y >= tall + r) return false;
			return d.y > -0.5f - r;
		}
		Vector3 Throw(Vector3 p)
		{
			return way * (speed * Random.Range(0.8f, 1.15f)) + Vector3.up * Random.Range(3.5f, 6f) + into * Random.Range(1f, 4.5f);
		}
		foreach (GillaDummy d in GillaDummy.All.ToArray())
		{
			if (d == null || !d.Alive || d.tearing == null) continue;
			if (!In(d.Middle, 0.24f)) continue;
			if (!Again(d, 1f)) continue;
			if (!d.Mine) continue;
			Vector3 f = Throw(d.Middle);
			NetworkApe.Crushed(d.Middle, way);
			GillaBlast.CrushDummy(d, d.Middle - way, f);
		}
		ThrowBodies(In, Throw, 0.6f);
		ThrowProps(In, Throw, true, 0.6f);
		Vector3 flung = way * (speed * 0.6f) + Vector3.up * 5f + into * 6f;
		bool hitYou = HitYou(In, flung, kc =>
		{
			Vector3 middle = YourMiddle(kc);
			NetworkApe.Crushed(middle, way);
			GillaBlast.CrushYou(middle - way, flung);
		}, 0.8f);
		if (!hitYou) return;
		Sfx.Play(smashSounds, front + Vector3.up, 1f, 0.95f, 1.05f);
		Rumble(front, 1f, 0.2f);
	}
}
