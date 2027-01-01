// ORIGINAL PROJECT ATTRIBUTION
// Project made by Tdiz (https://github.com/Tdiz-1). This notice must not be removed.
// Please preserve the original developer credits and attribution.
// This project contains substantial restoration, development,
// optimization, and implementation work by the credited developer.
// Future modifications and contributions should retain existing
// attribution and acknowledge the original work.

// RECOVERED: rebuilt from the decompiled build (Cpp2IL ISIL of the shipped IL2CPP binary); names and signatures are the build export's.
// A trapdoor over a spike pit in the sandbox room (machine 10). Pressed, its two leaves rattle (warns), swing
// down open (opens, the floor colliders off), bounce and hold open (holds), then swing shut (closes). While it's
// open, whatever is over the pit falls in: you and your dummies are stabbed on the spikes (wounds, crushed, killed;
// a monster is shoved back up), a body's parts that come down on a spike are pinned there (a joint, till it's
// picked up or recycled), and props in the pit are smashed.
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

public class GillaSandboxTrapdoor : GillaSandboxMachine
{
	private class Pin
	{
		public GillaCorpse body;

		public int part;

		public Rigidbody rb;

		public Joint joint;
	}

	public Transform leafL;

	public Transform leafR;

	public Vector3 axisL = Vector3.forward;   // each leaf swings down about this (local) axis ...

	public Vector3 axisR = Vector3.back;

	public Collider[] leaves = new Collider[0];   // the floor over the pit (off while it's open)

	public Collider spikes;

	public float half = 1.5f;        // the pit: half its size across (local x and z) ...

	public float depth = 2.6f;       // ... how deep it is ...

	public float spikeTop = 1.84f;   // ... how far down the spike tips are ...

	public float spacing = 0.56f;    // ... and the spikes' grid: this far apart, across x across

	public int across = 5;

	public AudioClip[] warnSounds = new AudioClip[0];

	public AudioClip[] dropSounds = new AudioClip[0];

	public AudioClip[] hitSounds = new AudioClip[0];

	public AudioClip[] closeSounds = new AudioClip[0];

	public AudioClip[] shutSounds = new AudioClip[0];

	public AudioClip[] stabSounds = new AudioClip[0];

	public AudioClip[] squishSounds = new AudioClip[0];

	public float warns = 0.7f;      // seconds rattling ...

	public float opens = 0.38f;     // ... swinging open ...

	public float holds = 3.6f;      // ... open ...

	public float closes = 1.4f;     // ... swinging shut

	public float open = 90f;        // how far the leaves swing (degrees)

	private readonly List<Pin> pins = new List<Pin>();

	private readonly HashSet<Collider> passed = new HashSet<Collider>();

	private readonly List<Rigidbody> pieceBodies = new List<Rigidbody>();

	private Quaternion restL;

	private Quaternion restR;

	private bool rested;

	private bool dropped;

	private bool slammed;

	private bool closing;

	public override byte Code => 10;

	private Vector3 Middle => transform.position + Vector3.down * 0.3f;

	private void Awake()
	{
		Rest();
	}

	// How the leaves are shut (once).
	private void Rest()
	{
		if (rested) return;
		if (leafL == null) return;
		if (leafR == null) return;
		restL = leafL.localRotation;
		restR = leafR.localRotation;
		rested = true;
	}

	protected override void Begin()
	{
		Rest();
		closing = false;
		dropped = false;
		slammed = false;
		Sfx.Play(warnSounds, transform.position + Vector3.up * 0.3f, 1f, 0.95f, 1.05f);
	}

	protected override bool Run(float dt)
	{
		float t = T;
		float angle;
		if (t < warns)
		{
			// rattling, more and more
			angle = t / warns * (Mathf.Sin(t * 60f) * 1.4f);
		}
		else if (t < warns + opens)
		{
			if (!dropped)
			{
				dropped = true;
				Floor(false);
				Sfx.Play(dropSounds, transform.position, 1f, 0.88f, 0.98f);
			}
			float k = (t - warns) / opens;
			angle = k * (open * k);
		}
		else if (t < warns + opens + holds)
		{
			if (!slammed)
			{
				slammed = true;
				Sfx.Play(hitSounds, Middle + Vector3.down, 1f, 0.85f, 0.95f);
				Rumble(transform.position, 0.8f, 0.2f);
			}
			// open, bouncing off its stops
			float k = t - warns - opens;
			angle = open + Mathf.Exp(k * -7f) * -7f * Mathf.Abs(Mathf.Sin(k * 14f));
		}
		else
		{
			if (!closing)
			{
				closing = true;
				Sfx.Play(closeSounds, transform.position, 0.8f, 0.95f, 1.05f);
			}
			float k = (t - warns - opens - holds) / closes;
			if (k >= 1f)
			{
				Sfx.Play(shutSounds, transform.position, 0.8f, 1f, 1.1f);
				Rumble(transform.position, 0.5f, 0.12f);
				return false;
			}
			angle = open * (1f - Ease(k));
		}
		Place(angle);
		if (t >= warns)
		{
			Spikes();
		}
		return true;
	}

	protected override void Park()
	{
		Rest();
		Place(0f);
		Floor(true);
		passed.RemoveWhere(c => c == null);
	}

	private void Floor(bool on)
	{
		for (int i = 0; i < leaves.Length; i++)
		{
			if (leaves[i] != null) leaves[i].enabled = on;
		}
	}

	// The leaves this far down (degrees).
	private void Place(float angle)
	{
		if (!rested) return;
		leafL.localRotation = restL * Quaternion.AngleAxis(angle, axisL);
		leafR.localRotation = restR * Quaternion.AngleAxis(angle, axisR);
	}

	private Vector3 Local(Vector3 p)
	{
		return transform.InverseTransformPoint(p);
	}

	// (Local) over the pit, at least margin in from its edge.
	private bool InPit(Vector3 q, float margin)
	{
		return Mathf.Abs(q.x) < half - margin && Mathf.Abs(q.z) < half - margin;
	}

	// The (local x, z) of the spike nearest q.
	private Vector2 NearestSpike(Vector3 q)
	{
		float start = spacing * (1 - across) * 0.5f;
		int last = across - 1;
		float ix = Mathf.Clamp(Mathf.Round((q.x - start) / spacing), 0f, last);
		float iz = Mathf.Clamp(Mathf.Round((q.z - start) / spacing), 0f, last);
		return new Vector2(start + spacing * ix, start + spacing * iz);
	}

	// The tip of the spike nearest q (in the world).
	private Vector3 SpikeTip(Vector3 q)
	{
		Vector2 s = NearestSpike(q);
		return transform.TransformPoint(new Vector3(s.x, -spikeTop, s.y));
	}

	// What's fallen into the pit, down by the spikes.
	private void Spikes()
	{
		float tip = -spikeTop;
		GillaDummy[] dummies = GillaDummy.All.ToArray();
		for (int i = 0; i < dummies.Length; i++)
		{
			GillaDummy d = dummies[i];
			if (d == null || !d.Alive || d.tearing == null) continue;
			Vector3 q = Local(d.transform.position);
			if (Mathf.Abs(q.x) >= half + -0.05f) continue;
			if (Mathf.Abs(q.z) >= half + -0.05f) continue;
			if (q.y > tip + 0.35f) continue;
			if (!Again(d, 2f)) continue;
			Vector3 at = SpikeTip(q);
			Stab(at);
			if (!d.Mine) continue;
			NetworkApe.Crushed(d.Middle, Vector3.up);
			GillaBlast.TrapDummy(d, at);
		}
		KillCam kc = KillCam.Local;
		if (kc != null && kc.head != null && !kc.Busy)
		{
			Vector3 middle = YourMiddle(kc);
			Vector3 q = Local(middle);
			if (Mathf.Abs(q.x) < half && Mathf.Abs(q.z) < half && q.y < tip + 0.55f && Again(kc, 2f))
			{
				if (MonsterPlayer.IsMonster)
				{
					kc.Shoved(Vector3.up * 3f);
				}
				else
				{
					Vector3 at = SpikeTip(q);
					Stab(at);
					NetworkApe.Crushed(middle, Vector3.up);
					GillaBlast.TrapYou(at);
				}
			}
		}
		GillaCorpse[] corpses = GillaCorpse.All.ToArray();
		for (int i = 0; i < corpses.Length; i++)
		{
			GillaCorpse c = corpses[i];
			if (c == null) continue;
			for (int part = 0; part < 4; part++)
			{
				Fall(c, part, tip);
			}
		}
		ThrowProps((p, r) =>
		{
			Vector3 q = Local(p);
			return InPit(q, 0f) && q.y < tip + 0.3f;
		}, p => Vector3.zero, true, 3f);
	}

	// A body (part 0) or a part torn off it, in the pit: falls through the spikes' colliders, and its lowest piece
	// that comes down on a spike (or to the bottom) is pinned there.
	private void Fall(GillaCorpse c, int part, float tip)
	{
		if (!c.Has(part)) return;
		if (c.Recycling(part)) return;
		if (c.InHand(part)) return;
		if (part != 0 && !c.IsOff(part)) return;
		if (pins.Any(x => x.body == c && x.part == part && x.joint != null)) return;
		Transform root = part != 0 ? c.Thing(part) : c.transform;
		pieceBodies.Clear();
		Rigidbody[] bodies = root.GetComponentsInChildren<Rigidbody>();
		for (int i = 0; i < bodies.Length; i++)
		{
			if (part == 0 && OffPart(c, bodies[i].transform)) continue;   // a torn-off part: its own
			pieceBodies.Add(bodies[i]);
		}
		if (pieceBodies.Count == 0) return;
		bool any = false;
		Rigidbody best = null;
		float lowest = float.MaxValue;
		float stuck = tip + -0.08f;
		foreach (Rigidbody rb in pieceBodies)
		{
			Vector3 q = Local(rb.worldCenterOfMass);
			if (Mathf.Abs(q.x) >= half) continue;
			if (Mathf.Abs(q.z) >= half) continue;
			if (q.y > -0.6f) continue;
			any = true;
			if (rb.isKinematic) continue;
			Vector2 s = NearestSpike(q);
			float ax = q.x - s.x;
			float az = q.z - s.y;
			float off = Mathf.Sqrt(ax * ax + az * az);
			bool onSpike = (q.y < stuck && off < 0.22f) || q.y < 0.3f - depth;
			if (onSpike && q.y < lowest)
			{
				lowest = q.y;
				best = rb;
			}
		}
		if (!any) return;
		if (spikes != null)
		{
			Collider[] cols = root.GetComponentsInChildren<Collider>();
			for (int i = 0; i < cols.Length; i++)
			{
				if (cols[i] != null && passed.Add(cols[i]))
				{
					Physics.IgnoreCollision(cols[i], spikes, true);
				}
			}
		}
		if (best == null) return;
		// RECOVERY: unsure — the joint type is a generic AddComponent the dump didn't name; a FixedJoint (to the
		// world) is what "pinned on a spike" reads as.
		FixedJoint joint = best.gameObject.AddComponent<FixedJoint>();
		joint.breakForce = 6000f;
		joint.breakTorque = 6000f;
		pins.Add(new Pin { body = c, part = part, rb = best, joint = joint });
		Vector3 at = best.worldCenterOfMass;
		Blood.Burst(at, Vector3.up, null, 0.6f);
		Sfx.Play(squishSounds, at, 0.7f, 0.85f, 1f);
	}

	// Whether r is on a part torn off the body (not the body itself).
	private static bool OffPart(GillaCorpse c, Transform r)
	{
		for (int part = 1; part < 4; part++)
		{
			if (!c.IsOff(part)) continue;
			Transform t = c.Thing(part);
			if (t != null && t != c.transform && r.IsChildOf(t)) return true;
		}
		return false;
	}

	private void Stab(Vector3 at)
	{
		Sfx.Play(stabSounds, at, 1f, 0.9f, 1.05f);
		Blood.Burst(at, Vector3.up, null, 0.9f);
		Rumble(at, 0.7f, 0.15f);
	}

	// Pins let go of once their joint, piece or body is gone, or it's picked up or recycled.
	private void LateUpdate()
	{
		for (int i = pins.Count - 1; i >= 0; i--)
		{
			Pin p = pins[i];
			if (p.rb == null || p.joint == null || p.body == null || p.body.InHand(p.part) || p.body.Recycling(p.part))
			{
				if (p.joint != null) Destroy(p.joint);
				pins.RemoveAt(i);
			}
		}
	}
}
