// ORIGINAL PROJECT ATTRIBUTION
// Project made by Tdiz (https://github.com/Tdiz-1). This notice must not be removed.
// Please preserve the original developer credits and attribution.
// This project contains substantial restoration, development,
// optimization, and implementation work by the credited developer.
// Future modifications and contributions should retain existing
// attribution and acknowledge the original work.

// RECOVERED: rebuilt from the decompiled build (Cpp2IL ISIL of the shipped IL2CPP binary); names and signatures are the build export's.
// A trampoline in the sandbox room: its mesh (made bendable on Awake) dents where things land and springs back.
// You bounce when you come down on it (feet or a hand), thrown up by how far you fell (give, kick, at most `most`);
// bodies and props that hit it (OnCollisionEnter) are thrown back up the same way; dummies are bounced by
// GillaDummy (Dummy), and other headsets' dummies just dent it (Watch).
using System.Collections.Generic;
using GorillaLocomotion;
using UnityEngine;
using UnityEngine.XR;

public class GillaSandboxTrampoline : MonoBehaviour
{
	public AudioClip[] bounceSounds = new AudioClip[0];

	public AudioClip[] thudSounds = new AudioClip[0];

	public float give = 0.9f;          // you: thrown up at fall speed * give + kick ...

	public float kick = 0.5f;

	public float least = 1.6f;         // ... once you fall faster than this (m/s) ...

	public float most = 10f;           // ... and never faster than this

	public float dummyGive = 0.78f;    // a dummy: fall speed * dummyGive

	public float bodyGive = 0.8f;      // a body or prop: fall speed * bodyGive + 0.3

	public float sag = 0.34f;          // how deep the mat dents at most (m)

	public static readonly List<GillaSandboxTrampoline> All = new List<GillaSandboxTrampoline>();

	private Mesh mesh;

	private Vector3[] rest;

	private Vector3[] now;

	private Vector2[] flat;

	private Vector3 down;

	private Vector3 origin;

	private Quaternion turn = Quaternion.identity;

	private float hx;

	private float hz;

	private float cx;

	private float cz;

	private float top;

	private float depth;

	private float speed;

	private Vector2 dent;

	private bool measured;

	private bool bent;

	private bool youOn;

	private float youFell;

	private readonly Dictionary<Object, float> hitAt = new Dictionary<Object, float>();

	private readonly Dictionary<GillaDummy, Vector2> watched = new Dictionary<GillaDummy, Vector2>();

	private void Awake()
	{
		Measure();
	}

	private void OnEnable()
	{
		All.Add(this);
	}

	private void OnDisable()
	{
		All.Remove(this);
	}

	private void OnDestroy()
	{
		if (mesh != null)
		{
			Destroy(mesh);
		}
	}

	// Its mat, in its own flat frame (level, facing its forward): the middle and half-size across, the top; and
	// (playing, the mesh readable) a copy of the mesh to bend, its vertices at rest and where each is across.
	private void Measure()
	{
		if (measured) return;
		MeshFilter filter = GetComponent<MeshFilter>();
		if (filter == null) return;
		if (filter.sharedMesh == null) return;
		measured = true;
		origin = transform.position;
		Vector3 ahead = Vector3.ProjectOnPlane(transform.forward, Vector3.up);
		if (ahead.sqrMagnitude < 0.0001f)
		{
			ahead = Vector3.ProjectOnPlane(transform.up, Vector3.up);
		}
		ahead = ahead.normalized;
		turn = Quaternion.LookRotation(ahead, Vector3.up);
		Mesh shared = filter.sharedMesh;
		Bounds b = shared.bounds;
		Vector2 least2 = new Vector2(float.MaxValue, float.MaxValue);
		Vector2 most2 = new Vector2(-float.MaxValue, -float.MaxValue);
		top = -float.MaxValue;
		for (int i = 0; i < 8; i++)
		{
			// RECOVERY: unsure — the build's corner sign masks didn't decode; any order of the 8 corners gives the same box.
			Vector3 sign = new Vector3((i & 1) != 0 ? 1f : -1f, (i & 2) != 0 ? 1f : -1f, i >= 4 ? 1f : -1f);
			Vector3 p = Flat(transform.TransformPoint(b.center + Vector3.Scale(b.extents, sign)));
			top = top > p.y ? top : p.y;
			Vector2 xz = new Vector2(p.x, p.z);
			least2 = Vector2.Min(least2, xz);
			most2 = Vector2.Max(most2, xz);
		}
		Vector2 half = (most2 - least2) * 0.5f;
		Vector2 mid = (most2 + least2) * 0.5f;
		hx = half.x;
		hz = half.y;
		cx = mid.x;
		cz = mid.y;
		if (!Application.isPlaying) return;
		if (!shared.isReadable) return;
		mesh = Instantiate(shared);
		// RECOVERY: unsure — the suffix is a string literal the dump couldn't resolve.
		mesh.name = shared.name + " (bouncy)";
		mesh.MarkDynamic();
		filter.sharedMesh = mesh;
		rest = mesh.vertices;
		now = (Vector3[])rest.Clone();
		flat = new Vector2[rest.Length];
		for (int i = 0; i < rest.Length; i++)
		{
			Vector3 p = Flat(transform.TransformPoint(rest[i]));
			flat[i] = new Vector2(p.x, p.z);
		}
		down = transform.InverseTransformDirection(Vector3.down);
	}

	// A world point in its flat frame.
	private Vector3 Flat(Vector3 world)
	{
		return Quaternion.Inverse(turn) * (world - origin);
	}

	// Whether p is over the mat (margin beyond its edge), and how high above its (dented) top it is.
	public bool Over(Vector3 p, float margin, out float above)
	{
		Measure();
		Vector3 f = Flat(p);
		above = f.y - (top - depth * Shape(f.x, f.z));
		return Mathf.Abs(f.x - cx) < hx + margin && Mathf.Abs(f.z - cz) < hz + margin;
	}

	// How much of the dent is at (x, z): a smooth bowl round the dent (1.7 m across), dying out 0.6 m from the edges.
	private float Shape(float x, float z)
	{
		float dx = x - dent.x;
		float dz = z - dent.y;
		float a = Mathf.Clamp01(Mathf.Sqrt(dx * dx + dz * dz) / -1.7f + 1f);
		float ex = Mathf.Clamp01((hx - Mathf.Abs(x - cx)) / 0.6f);
		float ez = Mathf.Clamp01((hz - Mathf.Abs(z - cz)) / 0.6f);
		return a * a * (3f - 2f * a) * ex * ez;
	}

	// Something came down at `at`, falling at `fall`: the dent moves there (most of the way, while it's dented),
	// is pushed in, and it boings (and thuds, hard).
	public void Land(Vector3 at, float fall)
	{
		Vector3 f = Flat(at);
		Vector2 where = new Vector2(f.x, f.z);
		if (depth >= 0.03f)
		{
			where = dent + (where - dent) * 0.6f;
		}
		dent = where;
		speed += Mathf.Min(fall, 12f) * 0.22f;
		float k = Mathf.Clamp01(fall * 0.125f);
		Sfx.Play(bounceSounds, at, k * 0.65f + 0.35f, 0.58f, 0.7f);
		if (k > 0.45f)
		{
			Sfx.Play(thudSounds, at, k * 0.5f, 0.55f, 0.65f);
		}
	}

	// A dummy (GillaDummy) landing on `on` at `at` with this vertical speed: how fast it's thrown up (0: not a trampoline, or too slow).
	public static float Dummy(Collider on, Vector3 at, float vy)
	{
		if (on == null) return 0f;
		GillaSandboxTrampoline t;
		if (!on.TryGetComponent<GillaSandboxTrampoline>(out t)) return 0f;
		float fall = -vy;
		if (t.least > fall) return 0f;
		t.Land(at, fall);
		return Mathf.Min(t.dummyGive * fall, t.most);
	}

	// Whether `thing` may bounce again (not within `every` seconds of the last time); if so, it's now.
	private bool Again(Object thing, float every)
	{
		float at;
		if (hitAt.TryGetValue(thing, out at) && Time.time - at < every) return false;
		hitAt[thing] = Time.time;
		return true;
	}

	private void LateUpdate()
	{
		if (!measured) return;
		You();
		Watch();
		Spring(Time.deltaTime);
	}

	// You: coming down on it (the bottom of your body, or a hand) faster than `least`, you're thrown up.
	private void You()
	{
		KillCam kc = KillCam.Local;
		Player p = Player.Instance;
		bool on = false;
		Vector3 at = Vector3.zero;
		if (kc == null || kc.body == null || kc.body.isKinematic || kc.Busy || p == null || p.bodyCollider == null)
		{
			youOn = false;
			youFell = 0f;
			return;
		}
		Bounds b = p.bodyCollider.bounds;
		Touch(b.center + Vector3.down * b.extents.y, 0.12f, ref on, ref at);
		if (!p.HandOff(false)) Touch(p.HandNow(false), 0.1f, ref on, ref at);
		if (!p.HandOff(true)) Touch(p.HandNow(true), 0.1f, ref on, ref at);
		if (on)
		{
			if (!youOn && youFell > least)
			{
				Vector3 v = kc.body.linearVelocity;
				float up = Mathf.Min(youFell * give + kick, most);
				Land(at, youFell);
				p.Launch(new Vector3(v.x, v.y > up ? v.y : up, v.z), 0.12f);
				float buzz = Mathf.Clamp01(youFell / 9f) * 0.6f;
				InputDevices.GetDeviceAtXRNode(XRNode.LeftHand).SendHapticImpulse(0, buzz, 0.08f);
				InputDevices.GetDeviceAtXRNode(XRNode.RightHand).SendHapticImpulse(0, buzz, 0.08f);
			}
			youOn = on;
			youFell = 0f;
			return;
		}
		youOn = false;
		float vy = kc.body.linearVelocity.y;
		youFell = vy > 0f ? 0f : -vy;   // how fast you're falling
	}

	// A point on (not more than r above, not 0.45 m into) the mat: you're on it, there.
	private void Touch(Vector3 point, float r, ref bool on, ref Vector3 at)
	{
		if (on) return;
		float above;
		if (!Over(point, 0f, out above)) return;
		if (above > r) return;
		if (above < -0.45f) return;
		on = true;
		at = point;
	}

	// Other headsets' standing dummies over it: one that was falling (faster than `least`) and now rises, near the
	// mat, landed on it (it dents and boings here too).
	private void Watch()
	{
		float dt = Mathf.Max(Time.deltaTime, 0.0001f);
		foreach (GillaDummy d in GillaDummy.All)
		{
			if (d == null) continue;
			if (d.Mine) continue;          // yours bounce themselves (Dummy)
			if (!d.Standing) continue;
			Vector3 pos = d.transform.position;
			float above;
			bool over = Over(pos, 0.2f, out above);
			if (over && above <= 1.5f)
			{
				float vy = 0f;
				Vector2 was;
				if (watched.TryGetValue(d, out was))
				{
					vy = (pos.y - was.x) / dt;
				}
				if (vy > 0.2f && was.y < -least && above < 0.25f)
				{
					Land(pos, -was.y);
				}
				watched[d] = new Vector2(pos.y, vy);
			}
			else
			{
				watched.Remove(d);
			}
		}
	}

	// The dent springs back (overshooting a little), bending the mesh; still again, it's put back flat.
	private void Spring(float dt)
	{
		if (mesh == null) return;
		if (Mathf.Abs(depth) < 0.0005f && Mathf.Abs(speed) < 0.005f)
		{
			depth = 0f;
			speed = 0f;
			if (bent)
			{
				Write(0f);
				bent = false;
			}
			return;
		}
		float h = Mathf.Min(dt, 0.05f);
		speed += h * (depth * -260f + speed * -9f);
		depth = Mathf.Clamp(depth + h * speed, -0.12f, sag);
		Write(depth);
		bent = true;
	}

	// The mesh, dented d down.
	private void Write(float d)
	{
		for (int i = 0; i < rest.Length; i++)
		{
			float s = Shape(flat[i].x, flat[i].y);
			now[i] = rest[i] + down * (s * d);
		}
		mesh.vertices = now;
		mesh.RecalculateNormals();
		mesh.RecalculateBounds();
	}

	// A body (thrown up, let go of) or a prop (on the headset it's Mine on) coming down on it.
	private void OnCollisionEnter(Collision c)
	{
		if (c == null) return;
		Rigidbody rb = c.rigidbody;
		if (rb == null || rb.isKinematic) return;
		KillCam kc = KillCam.Local;
		if (kc != null && rb == kc.body) return;   // you: You()
		float fall = Mathf.Abs(c.relativeVelocity.y);
		if (fall < least) return;
		float up = Mathf.Min(fall * bodyGive + 0.3f, most);
		GillaCorpse corpse = rb.GetComponentInParent<GillaCorpse>();
		if (corpse != null)
		{
			if (!Again(corpse, 0.25f)) return;
			corpse.Loosen();
			Rigidbody[] bodies = corpse.GetComponentsInChildren<Rigidbody>();
			for (int i = 0; i < bodies.Length; i++)
			{
				Rigidbody b = bodies[i];
				if (b.isKinematic) continue;
				Vector3 v = b.linearVelocity;
				b.linearVelocity = new Vector3(v.x * 0.9f, up, v.z * 0.9f);
			}
		}
		else
		{
			GillaItem item = rb.GetComponentInParent<GillaItem>();
			if (item != null && !item.Mine) return;
			if (!Again(rb, 0.2f)) return;
			Vector3 v = rb.linearVelocity;
			rb.linearVelocity = new Vector3(v.x, up, v.z);
		}
		Vector3 at = c.contactCount > 0 ? c.GetContact(0).point : rb.position;
		Land(at, fall);
	}

}
