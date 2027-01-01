// ORIGINAL PROJECT ATTRIBUTION
// Project made by Tdiz (https://github.com/Tdiz-1). This notice must not be removed.
// Please preserve the original developer credits and attribution.
// This project contains substantial restoration, development,
// optimization, and implementation work by the credited developer.
// Future modifications and contributions should retain existing
// attribution and acknowledge the original work.

// RECOVERED: rebuilt from the decompiled build (Cpp2IL ISIL of the shipped IL2CPP binary); names and signatures are the build export's.
// The sandbox room's cannon (machine 3): its button opens the valve and the pressure fills (Fills s, the
// needle climbing, the barrel shaking more and more, the hiss rising); then what's in its bore (you, dummies,
// bodies, props) is held there while the barrel swings up on its rams to Fire Pitch (Aims s, overshooting and
// settling) and draws back (Holds s); then it fires: a boom, smoke at the muzzle, everything in it shot out
// along the bore at Speed and what's just in front knocked down. The shots are watched: whatever lands on the
// target disc makes it ring and wobble, a body splats where it lands. The barrel recoils, settles, and comes
// back down (Cools s, Lowers s).
using System.Collections.Generic;
using UnityEngine;

public class GillaSandboxCannon : GillaSandboxMachine
{
	private class Shot
	{
		public GillaCorpse body;

		public GillaSandboxProp prop;

		public Vector3 going;

		public bool landed;
	}

	private struct Inside
	{
		public Object thing;

		public Vector3 at;
	}

	public Transform barrel;

	public Transform breech;

	public Transform muzzle;

	public Transform needle;

	public Transform target;

	public Transform[] rams = new Transform[0];

	public Transform[] rods = new Transform[0];

	public Vector3 needleAxis = Vector3.forward;

	public Quaternion level = Quaternion.identity;

	public float bore = 0.78f;

	public float restPitch = -8f;

	public float firePitch = 18f;

	public float speed = 29.3f;

	public float targetRadius = 2.5f;

	public float fills = 2.4f;

	public float aims = 0.6f;

	public float holds = 0.2f;

	public float cools = 1.5f;

	public float lowers = 1.7f;

	public AudioClip hissLoop;

	public AudioClip[] valveSounds;

	public AudioClip[] aimSounds;

	public AudioClip[] boomSounds;

	public AudioClip[] landSounds;

	public AudioClip[] hitSounds;

	public MeshRenderer smoke;

	public float smokeSeconds = 2.4f;

	private static readonly int AgeId = Shader.PropertyToID("_Age");

	private static readonly int TurnId = Shader.PropertyToID("_Turn");

	private readonly List<Inside> inside = new List<Inside>();

	private readonly List<Shot> shots = new List<Shot>();

	private readonly List<int> owed = new List<int>();

	private AudioSource hiss;

	private MaterialPropertyBlock block;

	private Vector3[] lugs;

	private Vector3[] ramWays;

	private Vector3[] rodWays;

	private Vector3 barrelRest;

	private Vector3 targetRest;

	private Quaternion targetTurn;

	private Quaternion needleRest;

	private float wobbleAt = -10f;

	private float ticked;

	private bool set;

	private bool aimed;

	private bool fired;

	private bool opened;

	private const float Fastest = 9f;   // how fast what's inside is pulled along with the barrel (m/s)

	public override byte Code => 3;

	// Down the bore, breech to muzzle.
	private Vector3 Bore
	{
		get
		{
			Vector3 d = muzzle.position - breech.position;
			float m = d.magnitude;
			return m > 1e-5f ? d / m : Vector3.zero;
		}
	}

	private Transform Frame => barrel.parent;

	private void Set()
	{
		if (set) return;
		set = true;
		barrelRest = barrel.localPosition;
		if (needle != null) needleRest = needle.localRotation;
		int n = rods != null ? rods.Length : 0;
		lugs = new Vector3[n];
		ramWays = new Vector3[n];
		rodWays = new Vector3[n];
		for (int i = 0; i < n; i++)
		{
			if (rods[i] == null || rams == null || i >= rams.Length || rams[i] == null) continue;
			lugs[i] = barrel.InverseTransformPoint(rods[i].position);
			Vector3 d = rods[i].position - rams[i].position;
			float m = d.magnitude;
			Vector3 way = m > 1e-5f ? d / m : Vector3.zero;
			ramWays[i] = Quaternion.Inverse(rams[i].rotation) * way;
			rodWays[i] = Quaternion.Inverse(rods[i].rotation) * way;
		}
		if (target != null)
		{
			targetRest = target.localPosition;
			targetTurn = target.localRotation;
		}
		hiss = Loop(hissLoop, breech, 1.6f, 22f);
	}

	// The barrel pitched up `degrees` from level (drawn back `recoil` m down its bore), the rams and their rods
	// following its lugs.
	public void Pitch(float degrees, float recoil = 0f)
	{
		Set();
		Transform frame = Frame;
		Vector3 up = frame != null ? frame.InverseTransformDirection(Vector3.up) : Vector3.up;
		// the bore's way at level, in the frame
		Vector3 boreLocal = frame != null ? frame.InverseTransformDirection(Bore) : Bore;
		Vector3 flat = (level * Quaternion.Inverse(barrel.localRotation)) * boreLocal;
		flat = Vector3.ProjectOnPlane(flat, up);
		float fm = flat.magnitude;
		flat = fm > 1e-5f ? flat / fm : Vector3.zero;
		Vector3 axis = Vector3.Cross(flat, up);
		float am = axis.magnitude;
		axis = am > 1e-5f ? axis / am : Vector3.zero;
		Quaternion turn = Quaternion.AngleAxis(degrees, axis);
		// RECOVERY: unsure — the order (turn * level: about the frame's own level axis).
		barrel.localRotation = turn * level;
		barrel.localPosition = barrelRest - (turn * flat) * recoil;
		if (rods == null || lugs == null) return;
		for (int i = 0; i < rods.Length && i < lugs.Length; i++)
		{
			if (rods[i] == null || rams == null || i >= rams.Length || rams[i] == null) continue;
			Vector3 lug = barrel.TransformPoint(lugs[i]);
			Vector3 d = lug - rams[i].position;
			float m = d.magnitude;
			Vector3 way = m > 1e-5f ? d / m : Vector3.zero;
			Transform ram = rams[i];
			ram.rotation = Quaternion.FromToRotation(ram.rotation * ramWays[i], way) * ram.rotation;
			Transform rod = rods[i];
			rod.position = lug;
			rod.rotation = Quaternion.FromToRotation(rod.rotation * rodWays[i], way) * rod.rotation;
		}
	}

	// The pressure needle, k of the way round.
	private void Needle(float k)
	{
		if (needle == null) return;
		needle.localRotation = needleRest * Quaternion.AngleAxis(k * 262f, needleAxis);
	}

	protected override void Begin()
	{
		Set();
		Solid(true);
		opened = false;
		aimed = false;
		fired = false;
		inside.Clear();
		shots.Clear();
		owed.Clear();
		Sfx.Play(valveSounds, breech.position, 0.9f, 0.95f, 1.05f);
	}

	protected override void Park()
	{
		if (barrel == null || muzzle == null || breech == null) return;
		Set();
		Pitch(restPitch, 0f);
		Needle(0f);
		if (smoke != null) smoke.enabled = false;
		if (target != null)
		{
			target.localPosition = targetRest;
			target.localRotation = targetTurn;
		}
		inside.Clear();
		shots.Clear();
		owed.Clear();
	}

	protected override bool Run(float dt)
	{
		ticked += dt;
		float t = T;
		if (t < fills)
		{
			// filling: the needle up, the barrel shaking more and more near the end
			float shake = Mathf.Clamp01((t - fills + 0.9f) / 0.9f);
			float k = t / fills;
			Needle(Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(k)) + Mathf.Sin(t * 43f) * 0.02f * shake);
			Hum(hiss, k * 0.5f + 0.35f, Mathf.Clamp01(k) * 0.55f + 0.8f);
			Pitch(restPitch + Mathf.Sin(t * 60f) * 0.35f * shake, 0f);
			Rumble(barrel.position, shake * 0.2f, 0.03f);
		}
		else if (t < fills + aims + holds)
		{
			if (!aimed)
			{
				aimed = true;
				Hum(hiss, 0f, 1f);
				Swallow();
				Sfx.Play(aimSounds, barrel.position, 0.9f, 1.15f, 1.3f);
			}
			// up to Fire Pitch, overshooting and settling; then drawn back
			float k = Mathf.Clamp01((t - fills) / aims);
			Needle(Mathf.Sin(t * 43f) * 0.02f + 1f);
			float swing = 1f - Mathf.Exp(k * -5.5f) * Mathf.Cos(k * 0.9f * Mathf.PI * 2f);
			float back = Mathf.Clamp01((t - fills - aims) / holds) * 0.16f;
			Pitch(restPitch + (firePitch - restPitch) * swing, back);
			Carry(dt);
		}
		else
		{
			float u = t - (fills + aims + holds);
			if (!fired)
			{
				fired = true;
				Pitch(firePitch, 0f);
				Solid(false);
				Fire();
			}
			if (u < cools)
			{
				// the kick
				float pitch = firePitch + Mathf.Sin(u * 17f) * (Mathf.Exp(u * -4f) * 3f);
				float recoil = Mathf.Exp(u * -5f) * Mathf.Cos(u * 15f) * 0.4f;
				Pitch(pitch, recoil);
			}
			else
			{
				float e = Mathf.Clamp01(Mathf.SmoothStep(0f, 1f, Mathf.Clamp01((u - cools) / lowers)));
				Pitch(firePitch + (restPitch - firePitch) * e, 0f);
			}
			Needle(Mathf.Exp(u * -9f) * Mathf.Abs(Mathf.Cos(u * 12f)));
			if (u > 1.1f && !opened)
			{
				opened = true;
				Solid(true);
			}
			Owed();
			Watch();
			Smoke(u);
			if (u >= Mathf.Max(cools + lowers, 4f)) return false;
		}
		Wobble();
		return true;
	}

	// Whether `at` is in the bore (slack m of room).
	public bool InBore(Vector3 at, float slack)
	{
		Vector3 from = breech.position;
		Vector3 way = Bore;
		Vector3 d = at - from;
		float along = Vector3.Dot(d, way);
		if (along <= -0.35f) return false;
		if (along >= (muzzle.position - from).magnitude + 0.1f + slack) return false;
		return (d - way * along).magnitude < bore + slack * 0.5f;
	}

	// What's in the bore now: kept there (where it is in the barrel) while it aims.
	private void Swallow()
	{
		inside.Clear();
		KillCam kc = KillCam.Local;
		if (kc != null && !kc.Busy && !MonsterPlayer.IsMonster)
		{
			if (InBore(YourMiddle(kc), 0.1f) || (kc.head != null && InBore(kc.head.position, 0f)))
			{
				Keep(kc, YourMiddle(kc));
			}
		}
		foreach (GillaDummy d in GillaDummy.All)
		{
			if (d == null || !d.Alive || !d.Standing) continue;
			if (!InBore(d.Middle, 0.1f)) continue;
			Keep(d, d.transform.position);
		}
		foreach (GillaSandboxProp p in GillaSandboxProp.All)
		{
			if (p == null || p.Broken || p.item == null) continue;
			if (p.item.Hand >= 0) continue;   // held
			if (!InBore(p.Middle, 0.1f)) continue;
			Keep(p, p.Middle);
		}
		foreach (GillaCorpse c in GillaCorpse.All)
		{
			if (c == null || !Loose(c, GillaCorpse.Body)) continue;
			if (!InBore(c.MiddleNow, 0.1f)) continue;
			Keep(c, c.MiddleNow);
		}
	}

	private void Keep(Object thing, Vector3 at)
	{
		inside.Add(new Inside { thing = thing, at = barrel.InverseTransformPoint(at) });
	}

	// What's inside pulled along with the barrel as it swings up.
	private void Carry(float dt)
	{
		float h = Mathf.Max(dt, 0.008f);
		foreach (Inside it in inside)
		{
			if (it.thing == null) continue;
			Vector3 want = barrel.TransformPoint(it.at);
			if (it.thing is GillaCorpse c)
			{
				Fling(c, Vector3.ClampMagnitude((want - c.MiddleNow) / h, Fastest));
			}
			else if (it.thing is KillCam kc)
			{
				kc.Blasted(Vector3.ClampMagnitude((want - YourMiddle(kc)) / h, Fastest), 0, false);
			}
			else if (it.thing is GillaDummy d)
			{
				if (d.Mine && d.Alive) d.transform.position = want;
			}
			else if (it.thing is GillaSandboxProp p)
			{
				if (p.item == null || !p.item.Mine || p.item.Body == null || p.Broken) continue;
				Rigidbody rb = p.item.Body;
				rb.isKinematic = false;
				rb.linearVelocity = Vector3.ClampMagnitude((want - p.Middle) / h, Fastest);
			}
		}
	}

	private void Fire()
	{
		Vector3 v = Bore * speed;
		Sfx.Play(boomSounds, muzzle.position, 1f, 0.95f, 1.08f);
		Rumble(muzzle.position, 1f, 0.3f);
		if (smoke != null)
		{
			smoke.transform.position = muzzle.position + Bore * 0.35f;
			smoke.enabled = true;
			if (block == null) block = new MaterialPropertyBlock();
			float a = Random.value * Mathf.PI * 2f;
			block.SetVector(TurnId, new Vector4(Mathf.Cos(a), Mathf.Sin(a), 0f, 0f));
		}
		// everything inside shot out
		foreach (Inside it in inside)
		{
			if (it.thing == null) continue;
			if (it.thing is GillaCorpse c)
			{
				Fling(c, v);
				shots.Add(new Shot { body = c, going = v });
			}
			else if (it.thing is KillCam kc)
			{
				kc.Blasted(v, 0, false);
			}
			else if (it.thing is GillaDummy d)
			{
				owed.Add(d.BodyId);   // watched once it's a body
				if (d.Mine && d.Alive) d.Blasted(v, 0, false);
			}
			else if (it.thing is GillaSandboxProp p)
			{
				if (p.item != null && p.item.Mine && p.item.Body != null && !p.Broken)
				{
					Rigidbody rb = p.item.Body;
					rb.isKinematic = false;
					rb.linearVelocity = v;
					rb.angularVelocity = Random.insideUnitSphere * 8f;
				}
				shots.Add(new Shot { prop = p, going = v });
			}
		}
		inside.Clear();
		// right in front of the muzzle: blown away too
		HitYou((p, r) => (p - (muzzle.position + Bore * 1.2f)).magnitude < r + 1.3f, v * 0.6f, null, 0.8f);
		foreach (GillaDummy d in GillaDummy.All.ToArray())
		{
			if (d == null || !d.Alive || !d.Standing || !d.Mine) continue;
			if ((d.Middle - muzzle.position - Bore).magnitude >= 1.3f) continue;
			if (!Again(d, 1f)) continue;
			owed.Add(d.BodyId);
			d.Blasted(v * 0.7f, 0, false);
		}
	}

	// The dummies shot out are watched once they're bodies.
	private void Owed()
	{
		for (int i = owed.Count - 1; i >= 0; i--)
		{
			GillaCorpse c = GillaCorpse.Find(owed[i]);
			if (c == null || !c.Has(GillaCorpse.Body)) continue;
			shots.Add(new Shot { body = c, going = c.GoingNow });
			owed.RemoveAt(i);
		}
	}

	// The shots in flight: a sudden change of speed is a landing.
	private void Watch()
	{
		foreach (Shot s in shots)
		{
			if (s.landed) continue;
			Vector3 at;
			Vector3 now;
			if (s.body != null)
			{
				at = s.body.MiddleNow;
				now = s.body.GoingNow;
			}
			else if (s.prop != null)
			{
				if (s.prop.Broken)
				{
					// it broke on what it hit
					if (s.prop.transform != null) OnTarget(s.prop.transform.position);
					s.landed = true;
					continue;
				}
				at = s.prop.Middle;
				Rigidbody rb = s.prop.item != null ? s.prop.item.Body : null;
				if (rb == null) continue;
				now = rb.linearVelocity;
			}
			else
			{
				continue;
			}
			if ((now - s.going).magnitude > 7f)
			{
				s.landed = true;
				OnTarget(at);
				if (s.body != null)
				{
					Sfx.Play(landSounds, at, 1f, 0.8f, 1f);
					float m = s.going.magnitude;
					Vector3 way = m > 1e-5f ? s.going / m : Vector3.zero;
					Splat(at, -way);
				}
			}
			s.going = now;
		}
		// you, landing on the target
		KillCam kc = KillCam.Local;
		if (kc != null && target != null && T - fills - aims - holds > 0.5f && OnDisc(YourMiddle(kc), 0.9f) && Again(target, 3f))
		{
			OnTarget(YourMiddle(kc));
		}
	}

	private static void Splat(Vector3 at, Vector3 way)
	{
		NetworkBootstrap rig = NetworkBootstrap.Instance;
		if (rig == null || rig.tearing == null || rig.tearing.copies == null || rig.tearing.copies.Length == 0) return;
		Dismemberment body = rig.tearing.copies[0];
		if (body == null) return;
		Blood.Burst(at, way, body.bloodMaterial, 1.1f);
		GillaSplatter.Around(at, 1.6f, null);
	}

	// Whether `at` is on the target's disc (up to `off` m in front of it).
	private bool OnDisc(Vector3 at, float off)
	{
		if (target == null) return false;
		Vector3 middle = target.position;
		Vector3 face = Vector3.ProjectOnPlane(muzzle.position - middle, Vector3.up);
		float fm = face.magnitude;
		face = fm > 1e-5f ? face / fm : Vector3.zero;
		Vector3 d = at - middle;
		float along = Vector3.Dot(d, face);
		if (along <= -0.5f || along >= off) return false;
		return (d - face * along).magnitude < targetRadius + 0.3f;
	}

	// Something hit the target: it rings and wobbles.
	private void OnTarget(Vector3 at)
	{
		if (!OnDisc(at, 1.4f)) return;
		if (ticked - wobbleAt < 0.25f) return;
		wobbleAt = ticked;
		Sfx.Play(hitSounds, at, 1f, 0.95f, 1.05f);
	}

	private void Wobble()
	{
		if (target == null) return;
		float u = ticked - wobbleAt;
		float tilt = u < 1.6f ? Mathf.Exp(u * -3f) * Mathf.Sin(u * 26f) * 5f : 0f;
		Transform parent = target.parent;
		Vector3 face = muzzle.position - target.position;
		if (parent != null) face = parent.InverseTransformDirection(face);
		// RECOVERY: unsure — the axis reads as across the way to the muzzle (Cross(up, face)).
		Vector3 axis = Vector3.Cross(Vector3.up, face);
		float am = axis.magnitude;
		axis = am > 1e-5f ? axis / am : Vector3.zero;
		target.localRotation = Quaternion.AngleAxis(tilt, axis) * targetTurn;
	}

	private void Smoke(float since)
	{
		if (smoke == null || !smoke.enabled) return;
		if (since > smokeSeconds)
		{
			smoke.enabled = false;
			return;
		}
		if (block == null) block = new MaterialPropertyBlock();
		block.SetFloat(AgeId, since);
		smoke.SetPropertyBlock(block);
	}
}
