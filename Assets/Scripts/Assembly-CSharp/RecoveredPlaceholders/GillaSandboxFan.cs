// ORIGINAL PROJECT ATTRIBUTION
// Project made by Tdiz (https://github.com/Tdiz-1). This notice must not be removed.
// Please preserve the original developer credits and attribution.
// This project contains substantial restoration, development,
// optimization, and implementation work by the credited developer.
// Future modifications and contributions should retain existing
// attribution and acknowledge the original work.

// RECOVERED: rebuilt from the decompiled build (Cpp2IL ISIL of the shipped IL2CPP binary); names and signatures are the build export's.
// The sandbox room's big fan (machine 6): its button spins it up (Spins Up s, eased), it blows flat out
// (Blows s) and spins down (Spins Down s); its beacon's lit meanwhile. While it's blowing hard (power over
// 0.35) the air in front of its mouth (a cone Reach long, Radius wide at the mouth widening by Spread a
// metre) pushes what's in it along: you, bodies and the parts torn off them, and props (each toward Push
// at the mouth to Ends at the far end, with Lift near the mouth), Drift a second at most. Flat out (power
// 0.95 and over) it's a gale: a standing dummy, you, the bodies and the props in it are blown away, once.
using System;
using UnityEngine;

public class GillaSandboxFan : GillaSandboxMachine
{
	public Transform blades;

	public Transform mouth;

	public Vector3 bladeAxis = Vector3.forward;

	public Renderer beacon;

	public Material beaconOn;

	public Material beaconOff;

	public AudioClip humLoop;

	public AudioClip windLoop;

	public AudioClip[] startSounds = new AudioClip[0];

	public AudioClip[] stopSounds = new AudioClip[0];

	public float reach = 16f;

	public float radius = 1.75f;

	public float spread = 0.06f;

	public float push = 13f;

	public float ends = 2.5f;

	public float lift = 2.6f;

	public float spinsUp = 1.6f;

	public float blows = 6f;

	public float spinsDown = 2.8f;

	public float fastest = 1100f;

	public float drift = 7f;

	private Quaternion bladesRest;

	private float turned;

	private bool winding;

	private AudioSource hum;

	private AudioSource wind;

	private const float Blowing = 0.35f;     // power over this and it pushes things
	private const float Gale = 0.95f;        // power this and over and it blows them away
	private const float Once = 60f;          // blown away once (s)

	public override byte Code => 6;

	private Vector3 Way => mouth.forward;

	private void Awake()
	{
		if (blades != null) bladesRest = blades.localRotation;
	}

	protected override void Begin()
	{
		winding = false;
		Sfx.Play(startSounds, blades.position, 1f, 0.98f, 1.02f);
		if (hum == null) hum = Loop(humLoop, blades, 3f, 32f);
		if (wind == null) wind = Loop(windLoop, mouth, 3f, 28f);
		Glow(true);
	}

	protected override bool Run(float dt)
	{
		float p = Power(T);
		turned = Mathf.Repeat(turned + p * fastest * dt, 360f);   // RECOVERY: the build's fmodf(turned, 360)
		if (blades != null) blades.localRotation = bladesRest * Quaternion.AngleAxis(turned, bladeAxis);
		Hum(hum, Loud(T), 1f);
		Hum(wind, p * p * 0.95f, 0.75f + p * 0.35f);
		if (p > Blowing) Blow(p, dt);
		if (!winding && T >= spinsUp + blows)
		{
			winding = true;
			Sfx.Play(stopSounds, blades.position, 1f, 0.98f, 1.02f);
			Glow(false);
		}
		return T < spinsUp + blows + spinsDown;
	}

	protected override void Park()
	{
		winding = false;
		Glow(false);
	}

	// 0 to 1 spinning up (eased), 1 blowing, back to 0 spinning down.
	private float Power(float t)
	{
		if (t < spinsUp) return Ease(t / spinsUp);
		if (t < spinsUp + blows) return 1f;
		return 1f - Ease((t - spinsUp - blows) / spinsDown);
	}

	// Its hum: in from three quarters of the way up, out once it's winding down.
	private float Loud(float t)
	{
		float rising = Mathf.Clamp01((t - spinsUp * 0.75f) / 0.6f);
		float falling = Mathf.Clamp01((t - spinsUp - blows) / 0.6f);
		return rising * 0.9f * (1f - falling);
	}

	// In its cone of air (r: how big the thing is).
	private bool Inside(Vector3 at, float r)
	{
		Vector3 d = at - mouth.position;
		float along = Vector3.Dot(d, mouth.forward);
		if (along < -0.5f || along > reach) return false;
		float off = (d - mouth.forward * along).magnitude;
		return off < radius + spread * along + r;
	}

	// How fast it blows something at `at` away (at power p).
	private Vector3 Gust(Vector3 at, float p)
	{
		float k = Mathf.Clamp01(Vector3.Dot(at - mouth.position, mouth.forward) / reach);
		Vector3 way = mouth.forward;
		float speed = push + (ends - push) * k;
		return (way * speed + Vector3.up * lift * (1f - k)) * p;
	}

	// What it adds this step to something going `going` at `at`: toward the wind's speed there, Drift a second at most.
	private Vector3 Breeze(Vector3 going, Vector3 at, float p, float dt)
	{
		float k = Mathf.Clamp01(Vector3.Dot(at - mouth.position, mouth.forward) / reach);
		float want = (push + (ends - push) * k) * p;
		float along = Vector3.Dot(going, mouth.forward);
		if (along >= want) return Vector3.zero;
		float add = Mathf.Min((1f + k * -0.7f) * drift * p * dt, want - along);
		return mouth.forward * add;
	}

	private void Blow(float p, float dt)
	{
		BlowYou(p, dt);
		if (p >= Gale)
		{
			// a gale: standing dummies knocked flat, the bodies and props in it thrown
			foreach (GillaDummy d in GillaDummy.All.ToArray())
			{
				if (d == null || !d.Mine || !d.Alive || !d.Standing) continue;
				if (!Inside(d.Middle, 0.3f)) continue;
				if (!Again(d, Once)) continue;
				d.Blasted(Gust(d.Middle, p), 0, false);
			}
			ThrowBodies(Inside, at => Gust(at, p), Once);
			ThrowProps(Inside, at => Gust(at, p) + UnityEngine.Random.insideUnitSphere * 1.5f, false, Once);
		}
		// the breeze on the bodies (and their parts) and the props in it
		foreach (GillaCorpse c in GillaCorpse.All.ToArray())
		{
			if (c == null) continue;
			for (int part = 0; part < GillaCorpse.Parts; part++)
			{
				if (!Loose(c, part)) continue;
				Transform t = part == GillaCorpse.Body ? c.transform : c.Thing(part);
				if (t == null) continue;
				Vector3 at = part == GillaCorpse.Body ? c.MiddleNow : t.position;
				if (!Inside(at, 0.12f)) continue;
				Rigidbody[] bodies = part == GillaCorpse.Body ? c.GetComponentsInChildren<Rigidbody>() : t.GetComponentsInChildren<Rigidbody>();
				for (int i = 0; i < bodies.Length; i++)
				{
					Rigidbody rb = bodies[i];
					if (rb == null || rb.isKinematic) continue;
					rb.linearVelocity = rb.linearVelocity + Breeze(rb.linearVelocity, rb.worldCenterOfMass, p, dt);
				}
			}
		}
		foreach (GillaSandboxProp prop in GillaSandboxProp.All.ToArray())
		{
			if (prop == null || prop.Broken) continue;
			GillaItem item = prop.item;
			if (item == null || !item.Mine) continue;
			if (item.Hand >= 0) continue;   // held
			Rigidbody rb = item.Body;
			if (rb == null || rb.isKinematic) continue;
			if (!Inside(prop.Middle, ReachOf(prop) * 0.8f)) continue;
			rb.linearVelocity = rb.linearVelocity + Breeze(rb.linearVelocity, prop.Middle, p, dt);
		}
	}

	// You in it: pushed along (a monster less), and flat out, blown away (an ape dies of it).
	private void BlowYou(float p, float dt)
	{
		KillCam kc = KillCam.Local;
		if (kc == null || kc.head == null || kc.Busy || kc.body == null) return;
		if (kc.body.isKinematic) return;
		Vector3 middle = YourMiddle(kc);
		if (!Inside(middle, 0.2f) && !Inside(kc.head.position, 0.12f)) return;
		bool monster = MonsterPlayer.IsMonster;
		if (p >= Gale && Again(kc, Once))
		{
			Vector3 gust = Gust(middle, p);
			if (monster) kc.Shoved(gust * 0.4f);
			else kc.Blasted(gust, 0, false);
			return;
		}
		Vector3 add = Breeze(kc.body.linearVelocity, middle, p, dt) * (monster ? 0.4f : 1f);
		kc.Shoved(add);
	}

	private void Glow(bool on)
	{
		if (beacon == null) return;
		Material m = on ? beaconOn : beaconOff;
		if (m != null) beacon.sharedMaterial = m;
	}
}
