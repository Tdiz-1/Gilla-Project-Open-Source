// ORIGINAL PROJECT ATTRIBUTION
// Project made by Tdiz (https://github.com/Tdiz-1). This notice must not be removed.
// Please preserve the original developer credits and attribution.
// This project contains substantial restoration, development,
// optimization, and implementation work by the credited developer.
// Future modifications and contributions should retain existing
// attribution and acknowledge the original work.

// RECOVERED: rebuilt from the decompiled build (Cpp2IL ISIL of the shipped IL2CPP binary); names and signatures are the build export's.
// The base of the sandbox room's machines (saw, fan, cannon, train, wrecker, tank, mines, slide, sander,
// spikes): each has a button (GillaSandbox.Used -> Used(Code)) that starts it (Go), after which it's run a
// little at a time (Tick: Run(dt) in steps of at most 0.05 s) until Run says it's done; then it's parked
// (Park) and its moving colliders are solid again (Solid). Machines tell the room about things that happened
// on one headset (Say -> NetworkApe.SandboxSay -> Heard -> Hear). It has the helpers they share: looping
// sounds (Loop/Source/Hum, their clips loaded ahead one a frame), "not again so soon" (Again), throwing you,
// the bodies and the props about (ThrowYou/HitYou, ThrowBodies, ThrowProps), haptics near it (Rumble) and
// easing curves (Ease, Spring).
using System;
using System.Collections.Generic;
using System.Reflection;
using UnityEngine;
using UnityEngine.XR;

public abstract class GillaSandboxMachine : MonoBehaviour
{
	public Transform button;

	public Collider[] moving = new Collider[0];

	public static readonly List<GillaSandboxMachine> All = new List<GillaSandboxMachine>();

	protected static readonly List<(GoreSection section, Vector3 a, Vector3 b, float radius)> Shapes = new List<(GoreSection section, Vector3 a, Vector3 b, float radius)>();

	private static readonly Queue<AudioClip> warming = new Queue<AudioClip>();

	private static readonly HashSet<AudioClip> warmed = new HashSet<AudioClip>();

	private static int warmFrame = -1;

	private readonly Dictionary<UnityEngine.Object, float> hitAt = new Dictionary<UnityEngine.Object, float>();

	private readonly List<AudioSource> loops = new List<AudioSource>();

	private float clock;

	private const float Step = 0.05f;          // Run is never given more than this (s)

	public abstract byte Code { get; }

	public bool Busy { get; private set; }

	protected float T { get; private set; }

	// In a room, through your ape.
	protected static bool Online
	{
		get
		{
			NetworkApe local = NetworkApe.Local;
			return local != null && local.Object != null && local.Object.IsValid && local.Runner;
		}
	}

	// This headset decides for the room (its master), or offline.
	protected static bool Leads
	{
		get
		{
			if (!Online) return true;
			return NetworkApe.Local.Runner.IsSharedModeMasterClient;
		}
	}

	// A clock everyone in the room shares (offline, the game's).
	protected static float NetClock
	{
		get
		{
			if (!Online) return Time.time;
			return NetworkApe.Local.Runner.SimulationTime;
		}
	}

	protected abstract void Begin();

	protected abstract bool Run(float dt);

	protected abstract void Park();

	// Tells the room (yourself too) that `id` happened at `at` on machine `code`.
	public static void Say(byte code, int id, Vector3 at)
	{
		if (Online)
		{
			// NetworkApe.SandboxSay: an RPC to everyone (you too, with by = null), which calls Heard.
			NetworkApe.Local.SandboxSay(code, id, at);
			return;
		}
		Heard(code, id, at, null);
	}

	// ...and it's come: the machine with that code hears it.
	public static void Heard(byte code, int id, Vector3 at, NetworkApe by)
	{
		foreach (GillaSandboxMachine m in All)
		{
			if (m == null || m.Code != code) continue;
			m.Hear(id, at, by);
			break;
		}
	}

	protected virtual void Hear(int id, Vector3 at, NetworkApe by)
	{
	}

	// A button (GillaSandbox.Used): the machine with that code goes, if whoever pressed it (not you) was near its button.
	public static void Used(byte what, NetworkApe by)
	{
		foreach (GillaSandboxMachine m in All)
		{
			if (m == null || m.Code != what) continue;
			if (by != null && !by.IsLocal)
			{
				if (by.head == null || m.button == null) break;
				if ((by.head.position - m.button.position).sqrMagnitude > 16f) break;   // within 4 m
			}
			m.Go();
			break;
		}
	}

	public void Go()
	{
		if (Busy) return;
		T = 0f;
		Busy = true;
		hitAt.Clear();
		Solid(false);
		Begin();
	}

	protected virtual void OnEnable()
	{
		All.Add(this);
		if (!Application.isPlaying) return;
		Stop();
		Warm();
	}

	protected virtual void OnDisable()
	{
		All.Remove(this);
		if (!Application.isPlaying) return;
		Stop();
	}

	private void Update()
	{
		WarmOne();
		Tick(Time.deltaTime);
	}

	// Its sounds (every AudioClip and AudioClip[] field it has) are loaded ahead, one a frame.
	private void Warm()
	{
		FieldInfo[] fields = GetType().GetFields(BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);
		for (int i = 0; i < fields.Length; i++)
		{
			FieldInfo f = fields[i];
			if (f.FieldType == typeof(AudioClip))
			{
				AudioClip c = f.GetValue(this) as AudioClip;
				if (c != null) Want(c);
			}
			else if (f.FieldType == typeof(AudioClip[]))
			{
				AudioClip[] cs = f.GetValue(this) as AudioClip[];
				if (cs == null) continue;
				for (int j = 0; j < cs.Length; j++) Want(cs[j]);
			}
		}
	}

	[RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
	private static void Fresh()
	{
		warming.Clear();
		warmed.Clear();
		warmFrame = -1;
	}

	private static void Want(AudioClip c)
	{
		if (c != null && warmed.Add(c)) warming.Enqueue(c);
	}

	private static void WarmOne()
	{
		if (warmFrame == Time.frameCount) return;
		if (warming.Count == 0) return;
		warmFrame = Time.frameCount;
		AudioClip c = warming.Dequeue();
		if (c != null && c.loadState == AudioDataLoadState.Unloaded) c.LoadAudioData();
	}

	internal void Tick(float dt)
	{
		clock += dt;
		if (!Busy || dt <= 0f) return;
		while (Busy)
		{
			float step = Mathf.Min(dt, Step);
			T += step;
			if (!Run(step)) Stop();
			dt -= step;
			if (dt <= 0f) break;
		}
	}

	private void Stop()
	{
		Busy = false;
		T = 0f;
		if (loops != null)
		{
			foreach (AudioSource s in loops)
			{
				if (s != null) s.Stop();
			}
		}
		Park();
		Solid(true);
	}

	protected void Solid(bool on)
	{
		if (moving == null) return;
		for (int i = 0; i < moving.Length; i++)
		{
			if (moving[i] != null) moving[i].enabled = on;
		}
	}

	// A looping sound of clip on `on` (silent till Hum'd), stopped when the machine stops.
	protected AudioSource Loop(AudioClip clip, Transform on, float near, float far)
	{
		if (clip == null) return null;
		AudioSource s = Source("Loop " + clip.name, on, near, far);
		if (s == null) return null;
		s.clip = clip;
		s.loop = true;
		loops.Add(s);
		return s;
	}

	protected AudioSource Source(string name, Transform on, float near, float far)
	{
		if (!Application.isPlaying) return null;
		GameObject go = new GameObject(name);
		go.transform.SetParent(on, false);
		AudioSource s = go.AddComponent<AudioSource>();
		s.playOnAwake = false;
		s.spatialBlend = 1f;
		s.minDistance = near;
		s.maxDistance = far;
		s.rolloffMode = AudioRolloffMode.Linear;
		s.dopplerLevel = 0f;
		s.volume = 0f;
		GillaAudioVolume.Route(s, GillaAudioVolume.Kind.Sfx);
		return s;
	}

	// A loop at this loudness and pitch: playing while it's heard at all.
	protected static void Hum(AudioSource s, float volume, float pitch)
	{
		if (s == null) return;
		s.volume = volume;
		s.pitch = pitch;
		if (volume <= 0.005f)
		{
			if (s.isPlaying) s.Stop();
		}
		else if (!s.isPlaying)
		{
			s.Play();
		}
	}

	// Whether `thing` may be hit again (not within `every` seconds of the last time); if so, it's hit now.
	protected bool Again(UnityEngine.Object thing, float every)
	{
		float at;
		if (hitAt.TryGetValue(thing, out at) && clock - at < every) return false;
		hitAt[thing] = clock;
		return true;
	}

	// Your middle (below your eyes).
	protected static Vector3 YourMiddle(KillCam kc)
	{
		return kc.head.position + Vector3.down * kc.heldEyesOver * MonsterPlayer.ApeSize;
	}

	protected bool ThrowYou(Func<Vector3, float, bool> inside, Vector3 velocity, float every = 0.8f)
	{
		return HitYou(inside, velocity, null, every);
	}

	// You (your middle or your head) inside it: a monster's shoved, an ape killed (kill, else blasted).
	protected bool HitYou(Func<Vector3, float, bool> inside, Vector3 velocity, Action<KillCam> kill, float every = 0.8f)
	{
		KillCam kc = KillCam.Local;
		if (kc == null || kc.head == null) return false;
		if (kc.Busy) return false;
		if (!inside(YourMiddle(kc), 0.2f) && !inside(kc.head.position, 0.12f)) return false;
		if (!Again(kc, every)) return false;
		if (MonsterPlayer.IsMonster)
		{
			kc.Shoved(velocity * 0.4f);
		}
		else if (kill != null)
		{
			kill(kc);
		}
		else
		{
			kc.Blasted(velocity, 0, false);
		}
		return true;
	}

	// Your own body (the first-person ape's tearing copy that sheds pieces, else the first).
	protected static Dismemberment YourBody()
	{
		NetworkBootstrap boot = NetworkBootstrap.Instance;
		if (boot == null || boot.tearing == null) return null;
		Dismemberment[] copies = boot.tearing.copies;
		if (copies == null || copies.Length == 0) return null;
		for (int i = 0; i < copies.Length; i++)
		{
			if (copies[i] != null && copies[i].spawnPieces) return copies[i];
		}
		return copies[0];
	}

	// The bodies (and the parts torn off them) inside it are thrown (velocity, by where they are).
	protected bool ThrowBodies(Func<Vector3, float, bool> inside, Func<Vector3, Vector3> velocity, float every = 0.6f)
	{
		if (GillaCorpse.All == null) return false;
		GillaCorpse[] corpses = GillaCorpse.All.ToArray();
		bool any = false;
		for (int i = 0; i < corpses.Length; i++)
		{
			GillaCorpse c = corpses[i];
			if (c == null) continue;
			if (Loose(c, GillaCorpse.Body))
			{
				if (inside(c.MiddleNow, 0.16f) && Again(c, every))
				{
					Fling(c, velocity(c.MiddleNow));
					any = true;
				}
			}
			for (int part = 1; part < GillaCorpse.Parts; part++)
			{
				if (!Loose(c, part)) continue;
				Transform t = c.Thing(part);
				if (t == null) continue;
				if (!inside(t.position, 0.1f)) continue;
				if (!Again(t, every)) continue;
				Vector3 v = velocity(t.position);
				Rigidbody[] bodies = t.GetComponentsInChildren<Rigidbody>();
				for (int b = 0; b < bodies.Length; b++)
				{
					if (bodies[b] != null && !bodies[b].isKinematic) bodies[b].linearVelocity = v;
				}
				any = true;
			}
		}
		return any;
	}

	// A body let go of and given this velocity, its parts keeping how they move about it.
	protected static void Fling(GillaCorpse c, Vector3 velocity)
	{
		c.Loosen();
		Vector3 going = c.GoingNow;
		Rigidbody[] bodies = c.GetComponentsInChildren<Rigidbody>();
		for (int i = 0; i < bodies.Length; i++)
		{
			Rigidbody rb = bodies[i];
			if (rb == null || rb.isKinematic) continue;
			rb.linearVelocity = rb.linearVelocity + (velocity - going);
		}
	}


	// A part of a body that's free to be thrown: there, not being recycled, not in a hand; the body itself while
	// it isn't ripped, a part once it's off.
	protected static bool Loose(GillaCorpse c, int part)
	{
		if (!c.Has(part)) return false;
		if (c.Recycling(part)) return false;
		if (c.InHand(part)) return false;
		if (part != GillaCorpse.Body) return c.IsOff(part);
		return !c.Ripped;
	}

	// The props inside it (not held) are thrown, spinning (smash: a breakable one's broken instead), by the
	// headset each is Mine on.
	protected bool ThrowProps(Func<Vector3, float, bool> inside, Func<Vector3, Vector3> velocity, bool smash, float every = 0.6f)
	{
		GillaSandboxProp[] props = GillaSandboxProp.All.ToArray();
		bool any = false;
		for (int i = 0; i < props.Length; i++)
		{
			GillaSandboxProp p = props[i];
			if (p == null || p.Broken) continue;
			GillaItem item = p.item;
			if (item == null) continue;
			if (item.Hand >= 0) continue;   // held
			if (!inside(p.Middle, ReachOf(p) * 0.8f)) continue;
			if (!Again(p, every)) continue;
			any = true;
			if (!item.Mine) continue;
			// RECOVERY: unsure — the build tests smash, then the prop's breaks and explodes; read as "smash a breakable one".
			if (smash && p.breaks)
			{
				p.Crushed();
				continue;
			}
			Rigidbody rb = item.Body;
			if (rb == null) continue;
			rb.isKinematic = false;
			rb.linearVelocity = velocity(p.Middle);
			rb.angularVelocity = UnityEngine.Random.insideUnitSphere * 6f;
		}
		return any;
	}

	// RECOVERY: the build reads the prop's Reach (half its biggest size); this project's GillaSandboxProp keeps it
	// private, so it's worked out the same way here, once a prop.
	private static readonly Dictionary<GillaSandboxProp, float> reaches = new Dictionary<GillaSandboxProp, float>();

	internal static float ReachOf(GillaSandboxProp p)
	{
		float r;
		if (reaches.TryGetValue(p, out r)) return r;
		Renderer[] rs = p.GetComponentsInChildren<Renderer>(true);
		Bounds b = new Bounds(p.transform.position, Vector3.zero);
		bool got = false;
		foreach (Renderer x in rs)
		{
			if (x == null) continue;
			if (!got) { b = x.bounds; got = true; }
			else b.Encapsulate(x.bounds);
		}
		r = got ? Mathf.Max(b.size.x, b.size.y, b.size.z) * 0.5f : 0.3f;
		if (reaches.Count > 256) reaches.Clear();
		reaches[p] = r;
		return r;
	}

	// Your hands buzz, the more the nearer you are (nothing past 14 m).
	protected static void Rumble(Vector3 at, float strength, float seconds)
	{
		KillCam kc = KillCam.Local;
		if (kc == null || kc.head == null) return;
		float k = (1f + (kc.head.position - at).magnitude / -14f) * strength;
		if (k <= 0.02f) return;
		float amp = Mathf.Clamp01(k);
		InputDevice left = InputDevices.GetDeviceAtXRNode(XRNode.LeftHand);
		left.SendHapticImpulse(0, amp, seconds);
		InputDevice right = InputDevices.GetDeviceAtXRNode(XRNode.RightHand);
		right.SendHapticImpulse(0, amp, seconds);
	}

	// Smoothstep of k (clamped).
	protected static float Ease(float k)
	{
		k = Mathf.Clamp01(k);
		return k * k * (3f - 2f * k);
	}

	// From 0 to 1, overshooting and settling: `turns` wobbles dying away at `decay`.
	protected static float Spring(float k, float turns = 2.5f, float decay = 5f)
	{
		return 1f - Mathf.Exp(-decay * k) * Mathf.Cos(k * turns * Mathf.PI * 2f);
	}
}
