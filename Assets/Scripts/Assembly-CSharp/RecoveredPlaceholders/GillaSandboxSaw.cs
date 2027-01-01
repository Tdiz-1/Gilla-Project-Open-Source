// ORIGINAL PROJECT ATTRIBUTION
// Project made by Tdiz (https://github.com/Tdiz-1). This notice must not be removed.
// Please preserve the original developer credits and attribution.
// This project contains substantial restoration, development,
// optimization, and implementation work by the credited developer.
// Future modifications and contributions should retain existing
// attribution and acknowledge the original work.

// RECOVERED: rebuilt from the decompiled build (Cpp2IL ISIL of the shipped IL2CPP binary); names and signatures are the build export's.
// The sandbox room's dash saw (machine 2): a big spinning blade on a track from Start to End. Its button
// revs it up (Revs s: it spins up to 1500 deg/s, backing off a little and shaking), it dashes down the track
// (Dash s, faster and faster) cutting through what's in its way, bangs into the end (a clang, a rumble) and
// rests there bouncing (Rest s, winding down), then crawls back (Back s, turning backwards). Cutting, it
// saws through dummies, bodies (a part off, or the body in two) and you (killed cut along the blade, or an
// arm off), smashes props and throws bodies and parts aside; spinning fast, a hand of yours in it comes off.
using System.Collections.Generic;
using UnityEngine;

public class GillaSandboxSaw : GillaSandboxMachine
{
	public Transform blade;

	public Transform start;

	public Transform end;

	public Vector3 bladeAxis = Vector3.right;

	public float radius = 2.4f;

	public float revs = 1.6f;

	public float dash = 0.95f;

	public float rest = 0.8f;

	public float back = 3.2f;

	public AudioClip sawLoop;

	public AudioClip[] cutSounds;

	public AudioClip[] bangSounds;

	private AudioSource loop;

	private Quaternion bladeRest;

	private float turned;

	private float spin;

	private bool set;

	private bool banged;

	private readonly float[] armAt = new float[] { -9f, -9f };   // when each of your arms was last sawn off (Time.time)

	private const float Fastest = 1500f;    // deg/s
	private const float Shake = 70f;        // the blade's shake (rad/s) and how big (m)
	private const float ShakeBy = 0.012f;

	// The shapes of a body (GillaWounds.Shapes); the build's list has no bone names, this project's does.
	private static readonly List<(GoreSection section, string bone, Vector3 a, Vector3 b, float radius)> shapes = new List<(GoreSection section, string bone, Vector3 a, Vector3 b, float radius)>();

	public override byte Code => 2;

	// Along the track.
	private Vector3 Way
	{
		get
		{
			Vector3 d = end.position - start.position;
			float m = d.magnitude;
			return m > 1e-5f ? d / m : Vector3.zero;
		}
	}

	// Across the track (the blade's plane's normal).
	private Vector3 Side
	{
		get
		{
			Vector3 s = Vector3.Cross(Vector3.up, Way);
			float m = s.magnitude;
			return m > 1e-5f ? s / m : Vector3.zero;
		}
	}

	private float Near => radius + 1.2f;

	private bool Dashing => Busy && T > revs && T < revs + dash + 0.15f;

	private bool Cutting => Busy && T > revs;

	private void Set()
	{
		if (set) return;
		set = true;
		bladeRest = blade.localRotation;
		loop = Loop(sawLoop, blade, 2f, 26f);
	}

	protected override void Begin()
	{
		Set();
		banged = false;
		Ghost(true);
	}

	protected override void Park()
	{
		Ghost(false);
		if (blade == null || start == null || end == null) return;
		Set();
		Place(0f, 0f);
		spin = 0f;
	}

	// Its moving parts collide with nothing while it runs (but are there).
	private void Ghost(bool on)
	{
		if (moving == null) return;
		for (int i = 0; i < moving.Length; i++)
		{
			Collider c = moving[i];
			if (c == null) continue;
			c.excludeLayers = on ? ~0 : 0;
			c.enabled = true;
		}
	}

	// The blade `along` the track from Start, `up` over it.
	private void Place(float along, float up)
	{
		blade.position = start.position + Way * along + Vector3.up * up;
	}

	protected override bool Run(float dt)
	{
		float length = (end.position - start.position).magnitude;
		float t = T;
		Vector3 wasAt = blade.position;
		Vector3 from = start.position;
		Vector3 way = Way;
		float before = Vector3.Dot(wasAt - from, way);
		if (t < revs)
		{
			// revving: spinning up, backing off a little, shaking
			float k = t / revs;
			spin = Mathf.Min(k * k, 1f) * Fastest;
			float e = Ease(k);
			Place(e * -0.2f, Mathf.Sin(t * Shake) * ShakeBy * k);
			Rumble(blade.position, k * 0.15f, 0.03f);
		}
		else if (t < revs + dash)
		{
			// the dash, faster and faster
			spin = Fastest;
			float k = Mathf.Clamp01((t - revs) / dash);
			Place((length + 0.2f) * Mathf.Pow(k, 1.9f) + -0.2f, Mathf.Sin(t * Shake) * ShakeBy);
			Rumble(blade.position, 0.4f, 0.03f);
		}
		else if (t < revs + dash + rest)
		{
			// into the end: a bang, then it bounces there, winding down
			if (!banged)
			{
				banged = true;
				Sfx.Play(bangSounds, end.position + Vector3.up * 0.8f, 0.9f, 0.9f, 1.05f);
				Rumble(blade.position, 0.6f, 0.12f);
			}
			float k = (t - revs - dash) / rest;
			float e = Mathf.Clamp01(Ease(k));
			spin = e * -1340f + Fastest;
			// RECOVERY: unsure — the bounce reads as |sin(14k)| * e^(-5k), scaled by k * -0.14 m.
			float bounce = Mathf.Abs(Mathf.Sin(k * 14f)) * Mathf.Exp(k * -5f);
			Place(length + k * -0.14f * bounce, 0f);
		}
		else if (t < revs + dash + rest + back)
		{
			// crawling back, turning backwards
			float k = Mathf.Clamp01((t - revs - dash - rest) / back);
			spin = Mathf.Sin(k * Mathf.PI) * -160f;
			Place(length * (1f - Ease(k)), 0f);
		}
		else
		{
			return false;
		}
		turned = Mathf.Repeat(turned + spin * dt, 360f);
		blade.localRotation = bladeRest * Quaternion.AngleAxis(turned, bladeAxis);
		float fast = Mathf.Abs(spin) / Fastest;
		Hum(loop, Mathf.Clamp01(fast * 1.3f) * 0.85f, Mathf.Min(fast, 1f) * 0.53f + 0.55f);
		if (t > revs && t < revs + dash + 0.1f)
		{
			float moved = Vector3.Dot(blade.position - start.position, Way) - before;
			Cut(moved, dt);
		}
		if (Mathf.Abs(spin) > 240f) SawHands();
		return true;
	}

	// A hand of yours in the blade spinning fast comes off.
	private void SawHands()
	{
		KillCam kc = KillCam.Local;
		if (kc == null || kc.head == null || kc.Busy) return;
		if (MonsterPlayer.IsMonster) return;
		Dismemberment body = YourBody();
		if (body == null) return;
		GillaWounds w = GillaWounds.On(body);
		if (w == null) return;
		shapes.Clear();
		w.Shapes(shapes);
		float now = Time.time;
		foreach (var s in shapes)
		{
			if (s.section != GoreSection.ArmL && s.section != GoreSection.ArmR) continue;
			int i = s.section != GoreSection.ArmL ? 1 : 0;
			if (now - armAt[i] < 1f) continue;
			for (int step = 0; step < 4; step++)
			{
				Vector3 p = Vector3.Lerp(s.a, s.b, step / 3f);
				if (!InBlade(p, s.radius)) continue;
				armAt[i] = now;
				Sfx.Play(cutSounds, p, 1f, 0.94f, 1.08f);
				Rumble(p, 0.7f, 0.15f);
				NetworkApe.Crushed(p, (Way + Vector3.up * 0.6f).normalized);
				NetworkApe.TearYou(i == 0 ? ApePart.ArmL : ApePart.ArmR);
				break;
			}
		}
	}

	// In the blade's disc (slack: how big the thing is).
	private bool InBlade(Vector3 at, float slack)
	{
		Vector3 d = at - blade.position;
		float across = Vector3.Dot(d, Side);
		if (Mathf.Abs(across) - (slack + 0.05f) >= 0f) return false;
		Vector3 flat = d - Side * across;
		float r = slack * 0.5f + radius;
		return flat.sqrMagnitude < r * r;
	}

	// The blade going through what's in its way: dummies, bodies, you, props.
	private void Cut(float moved, float dt)
	{
		Vector3 way = Way;
		Vector3 side = Side;
		Vector3 hub = blade.position;
		float speed = Mathf.Clamp(moved / Mathf.Max(dt, 0.0001f), 3f, 14f);
		Vector3 push = way * speed;
		float near = Near * Near;

		foreach (GillaDummy d in GillaDummy.All.ToArray())
		{
			if (d == null || !d.Alive || d.tearing == null) continue;
			if ((d.Middle - hub).sqrMagnitude > near) continue;
			GillaWounds w = GillaWounds.On(d.tearing);
			if (w == null) continue;
			GoreSection section;
			Vector3 at;
			GillaRip.Along along;
			if (!Through(w, out section, out at, out along)) continue;
			if (!Again(d, 2f)) continue;
			Sfx.Play(cutSounds, at, 1f, 0.94f, 1.08f);
			Rumble(at, 0.7f, 0.15f);
			if (!d.Mine) continue;
			if (section == GoreSection.Torso)
			{
				// RECOVERY: unsure — the plane is given in the world here; this project's dummies may want it in their body's space.
				d.SawThrough(GoreSection.Torso, along);
				continue;
			}
			NetworkApe.Crushed(at, (way + Vector3.up * 0.6f).normalized);
			d.Tear(section == GoreSection.Head ? ApePart.Head : (section == GoreSection.ArmL ? ApePart.ArmL : ApePart.ArmR));
		}

		foreach (GillaCorpse c in GillaCorpse.All.ToArray())
		{
			if (c == null) continue;
			if ((c.MiddleNow - hub).sqrMagnitude > near) continue;
			if (c.InHand(GillaCorpse.Body)) continue;
			GillaWounds w = c.Sawable;
			if (w == null) continue;
			GoreSection section;
			Vector3 at;
			GillaRip.Along along;
			if (!Through(w, out section, out at, out along)) continue;
			if (!Again(w, 2f)) continue;
			Sfx.Play(cutSounds, at, 1f, 0.94f, 1.08f);
			if (!Says()) continue;
			// RECOVERY: the build tells the room (through NetworkApe); here the body's sawn on this headset, in its own space.
			GillaRip.Along mine = c.SawAlong(section, side, Vector3.Dot(side, hub), at);
			GillaCorpse.SawThrough(c.Id, section, mine);
		}

		ThrowProps((p, r) => InBlade(p, r + 0.12f), p => Away(p, hub, side, push), true);
		ThrowBodies((p, r) => InBlade(p, r), p => push);
		HitYou((p, r) => InBlade(p, r + 0.2f), push, you => SawYou(you, way));
	}

	// RECOVERY: unsure — the build's thrown-prop velocity (Cut's b__1) reads as away from the blade's side, at 0.6-1.1 of the push.
	private static Vector3 Away(Vector3 p, Vector3 hub, Vector3 side, Vector3 push)
	{
		float s = Vector3.Dot(p - hub, side) >= 0f ? 1f : -1f;
		return (push + side * s * 2f + Vector3.up * 2f) * Random.Range(0.6f, 1.1f);
	}

	// You in the blade: cut along it (killed), or an arm or your head off.
	private void SawYou(KillCam kc, Vector3 way)
	{
		Dismemberment body = YourBody();
		if (body == null) return;
		GillaWounds w = GillaWounds.On(body);
		if (w == null) return;
		GoreSection section;
		Vector3 at;
		GillaRip.Along along;
		if (!Through(w, out section, out at, out along)) return;
		Sfx.Play(cutSounds, at, 1f, 0.94f, 1.08f);
		Rumble(at, 0.7f, 0.15f);
		if (section == GoreSection.Torso)
		{
			if (kc != null) kc.CutByDoor(along.n, along.off, 255);
			return;
		}
		if (section == GoreSection.ArmL || section == GoreSection.ArmR)
		{
			armAt[section != GoreSection.ArmL ? 1 : 0] = Time.time;
		}
		NetworkApe.Crushed(at, (way + Vector3.up * 0.6f).normalized);
		NetworkApe.TearYou(section == GoreSection.Head ? ApePart.Head : (section == GoreSection.ArmL ? ApePart.ArmL : ApePart.ArmR));
	}

	// This headset tells the room about a body sawn (the master, or offline).
	private static bool Says()
	{
		NetworkApe local = NetworkApe.Local;
		if (local == null || local.Runner == null) return true;
		return local.Runner.IsSharedModeMasterClient;
	}

	// Where the blade goes through a body (its section, the point, the blade's plane).
	private bool Through(GillaWounds w, out GoreSection section, out Vector3 at, out GillaRip.Along along)
	{
		section = GoreSection.Torso;
		at = Vector3.zero;
		along = default;
		if (w == null) return false;
		shapes.Clear();
		w.Shapes(shapes);
		bool found = false;
		foreach (var s in shapes)
		{
			Vector3 p;
			if (!Meets(s.a, s.b, s.radius, out p)) continue;
			// RECOVERY: unsure — the build picks among several shapes met; read as the first, the middle over a limb.
			if (found && section == GoreSection.Torso) continue;
			if (found && s.section != GoreSection.Torso) continue;
			found = true;
			section = s.section;
			at = p;
		}
		if (!found) return false;
		Vector3 side = Side;
		along = GillaRip.Along.Across(side, Vector3.Dot(side, blade.position));
		return true;
	}

	// Whether the shape a-b (r thick) meets the blade's disc, and where.
	private bool Meets(Vector3 a, Vector3 b, float r, out Vector3 at)
	{
		at = a;
		Vector3 hub = blade.position;
		Vector3 side = Side;
		Vector3 ab = b - a;
		float da = Vector3.Dot(a - hub, side);
		float across = Vector3.Dot(ab, side);
		float k = Mathf.Abs(across) > 1e-6f ? Mathf.Clamp01(-da / across) : 0f;
		Vector3 p = a + ab * k;
		float off = Vector3.Dot(p - hub, side);
		if (Mathf.Abs(off) > r + 0.05f) return false;
		at = p;
		Vector3 flat = (p - hub) - side * off;
		return flat.magnitude < radius + -0.1f;
	}

	// Whether a saw that's cutting reaches body `corpse` (its blade within reach of it).
	public static bool Reaches(int corpse)
	{
		GillaCorpse c = GillaCorpse.Find(corpse);
		if (c == null) return false;
		foreach (GillaSandboxMachine m in All)
		{
			GillaSandboxSaw s = m as GillaSandboxSaw;
			if (s == null || !s.Cutting || s.blade == null) continue;
			if ((c.MiddleNow - s.blade.position).magnitude - s.Near < 0f) return true;
		}
		return false;
	}
}
