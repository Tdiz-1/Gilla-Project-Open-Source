// ORIGINAL PROJECT ATTRIBUTION
// Project made by Tdiz (https://github.com/Tdiz-1). This notice must not be removed.
// Please preserve the original developer credits and attribution.
// This project contains substantial restoration, development,
// optimization, and implementation work by the credited developer.
// Future modifications and contributions should retain existing
// attribution and acknowledge the original work.

// RECOVERED: rebuilt from the decompiled shipped build (Cpp2IL ISIL + ARM64 of GillaSandboxSander); fields and signatures from the build export.
// The sandbox room's belt sander: a running belt (beltA -> beltB, beltEdge its far side) and a spinning disc
// (disc, its face discFace, its rim discRim). Ten times a second it looks for bodies touching either: your own
// (head, middle, hands), dummies, and other apes. A touch sprays blood, drips, stains and scratches the body;
// on you (only inside a PvP area) and on your own dummies it wears the part down, wounding it every so often
// and, worn through, tearing off the arm (or killing you / finishing the dummy). It hums all the time and
// grinds while something is on it; held things buzz the hand that holds them.
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.XR;

public class GillaSandboxSander : MonoBehaviour
{
	private struct Contact
	{
		public GoreSection section;

		public Vector3 world;

		public Vector3 body;

		public Vector3 way;
	}

	private class Wear
	{
		public float worn;

		public float woundAt;
	}

	public Renderer belt;

	public Transform disc;

	public Transform beltA;

	public Transform beltB;

	public Transform beltEdge;

	public Transform discFace;

	public Transform discRim;

	public float beltSpeed = 2.4f;

	public float discTurn = 1100f;

	public float bareBelow = 0.05f;

	public float reach = 0.03f;

	public float woundEvery = 0.35f;

	public float wearToKill = 5f;

	public float wearFades = 0.5f;

	public AudioClip hum;

	public AudioClip[] grind;

	[Range(0f, 1f)]
	public float humVolume = 0.4f;

	[Range(0f, 1f)]
	public float grindVolume = 0.85f;

	public float grindPitch = 1f;

	public Vector2 beltUvPerMetre;

	public static readonly List<GillaSandboxSander> All = new List<GillaSandboxSander>();

	private readonly Dictionary<GillaDummy, Wear> dummies = new Dictionary<GillaDummy, Wear>();

	private readonly List<GillaDummy> looking = new List<GillaDummy>();

	private readonly List<GillaDummy> gone = new List<GillaDummy>();

	private readonly Wear you = new Wear();

	// where a body is felt: its middle, its head, its two hands
	private readonly Vector3[] probes = new Vector3[4];

	private Material beltMat;

	private Quaternion discRest = Quaternion.identity;

	private Vector3 discAxis = Vector3.forward;

	private AudioSource humSource;

	private AudioSource grindSource;

	private float beltRun;

	private float turned;

	private float lookAt;

	private float lookedAt;

	private float sprayAt;

	private float stainAt;

	private float grindingUntil;

	private bool setUp;

	private bool footKept;

	private Bounds foot;

	private void Awake()
	{
		if (disc == null) return;
		discRest = disc.localRotation;
		if (discFace == null) return;
		// the disc turns about its own axis: from its middle out to its face
		Vector3 axis = disc.InverseTransformDirection(discFace.position - disc.position);
		if (axis.sqrMagnitude <= 1e-10f) return;
		discAxis = axis.normalized;
	}

	private void OnEnable()
	{
		if (!All.Contains(this)) All.Add(this);
		if (Application.isPlaying) Setup();
	}

	private void OnDisable()
	{
		All.Remove(this);
		if (humSource != null) humSource.Stop();
		if (grindSource != null) grindSource.Stop();
	}

	private void OnDestroy()
	{
		if (beltMat != null) Destroy(beltMat);
	}

	private void Setup()
	{
		if (setUp) return;
		setUp = true;
		lookedAt = Time.time;
		if (belt != null) beltMat = belt.material;
		humSource = Loop("Hum", hum, humVolume, 0.8f, 14f);
		grindSource = Loop("Grind", null, grindVolume, 1f, 18f);
	}

	private AudioSource Loop(string name, AudioClip clip, float volume, float near, float far)
	{
		GameObject go = new GameObject(name);
		go.transform.SetParent(transform, false);
		go.transform.position = beltA != null && beltB != null ? (beltA.position + beltB.position) * 0.5f : transform.position;
		AudioSource s = go.AddComponent<AudioSource>();
		s.clip = clip;
		GillaAudioVolume.Route(s);
		s.loop = clip != null;
		s.playOnAwake = false;
		s.volume = volume;
		s.spatialBlend = 1f;
		s.minDistance = near;
		s.maxDistance = far;
		s.rolloffMode = AudioRolloffMode.Linear;
		s.dopplerLevel = 0f;
		if (clip != null)
		{
			s.pitch = 1.12f;
			s.time = Random.value * clip.length;
			s.Play();
		}
		return s;
	}

	// Whether a point is over any sander (its footprint, flat, grown by reach).
	public static bool Covers(Vector3 world, float reach)
	{
		foreach (GillaSandboxSander s in All)
		{
			if (s == null) continue;
			Bounds b = s.Footprint();
			Vector3 l = s.transform.InverseTransformPoint(world);
			if (l.x < b.min.x - reach || l.x > b.max.x + reach) continue;
			if (l.z < b.min.z - reach || l.z > b.max.z + reach) continue;
			return true;
		}
		return false;
	}

	// The sander's meshes' bounds, in its own space (kept once playing).
	private Bounds Footprint()
	{
		if (footKept && Application.isPlaying) return foot;
		foot = default;
		bool any = false;
		MeshFilter[] filters = GetComponentsInChildren<MeshFilter>(true);
		for (int i = 0; i < filters.Length; i++)
		{
			MeshFilter mf = filters[i];
			if (mf == null || mf.sharedMesh == null) continue;
			// The build reads GillaOwnBounds.Of(mf), which this project lacks; the mesh's own bounds stand in.
			Bounds b = mf.sharedMesh.bounds;
			for (int k = 0; k < 8; k++)
			{
				Vector3 corner = b.center + Vector3.Scale(b.extents, new Vector3((k & 1) != 0 ? 1f : -1f, (k & 2) != 0 ? 1f : -1f, (k & 4) != 0 ? 1f : -1f));
				Vector3 l = transform.InverseTransformPoint(mf.transform.TransformPoint(corner));
				if (any)
				{
					foot.Encapsulate(l);
				}
				else
				{
					foot = new Bounds(l, Vector3.zero);
					any = true;
				}
			}
		}
		footKept = true;
		return foot;
	}

	private void Update()
	{
		if (!Application.isPlaying) return;
		Setup();
		Run(Time.deltaTime);
		if (Time.time >= lookAt)
		{
			float step = Mathf.Min(Time.time - lookedAt, 0.25f);
			lookedAt = Time.time;
			lookAt = Time.time + 0.1f;
			if (Look(step)) grindingUntil = Time.time + 0.3f;
		}
		Sounds();
	}

	// The belt's texture runs, the disc turns.
	private void Run(float dt)
	{
		beltRun += beltSpeed * dt;
		if (beltMat != null && beltUvPerMetre != Vector2.zero)
		{
			beltMat.mainTextureOffset = new Vector2(Mathf.Repeat(beltUvPerMetre.x * beltRun, 1f), Mathf.Repeat(beltUvPerMetre.y * beltRun, 1f));
		}
		if (disc != null)
		{
			turned = Mathf.Repeat(turned + discTurn * dt, 360f);
			// RECOVERY: unsure — the quaternion product is inlined; taken as rest then the turn about the local axis.
			disc.localRotation = discRest * Quaternion.AngleAxis(-turned, discAxis);
		}
	}

	private void Sounds()
	{
		if (grindSource == null || grind == null || grind.Length == 0) return;
		if (Time.time < grindingUntil)
		{
			if (!grindSource.isPlaying)
			{
				grindSource.clip = grind[Random.Range(0, grind.Length)];
				grindSource.loop = true;
				grindSource.pitch = grindPitch * Random.Range(0.96f, 1.04f);
				grindSource.volume = grindVolume;
				grindSource.Play();
				return;
			}
			grindSource.volume = Mathf.MoveTowards(grindSource.volume, grindVolume, Time.deltaTime * 4f);
			return;
		}
		if (!grindSource.isPlaying) return;
		grindSource.volume = Mathf.MoveTowards(grindSource.volume, 0f, Time.deltaTime * 3f);
		if (grindSource.volume <= 0.01f) grindSource.Stop();
	}

	// One look: you, the dummies, the other apes. Whether anything is being ground.
	private bool Look(float step)
	{
		bool any = You(step);
		looking.Clear();
		looking.AddRange(GillaDummy.All);
		foreach (GillaDummy d in looking)
		{
			any |= Dummy(d, step);
		}
		bool others = Others();
		gone.Clear();
		foreach (KeyValuePair<GillaDummy, Wear> kv in dummies)
		{
			if (kv.Key == null || !kv.Key.Alive) gone.Add(kv.Key);
		}
		foreach (GillaDummy d in gone)
		{
			dummies.Remove(d);
		}
		return any | others;
	}

	private bool Near(Vector3 p)
	{
		Vector3 middle = beltA != null && beltB != null ? (beltA.position + beltB.position) * 0.5f : transform.position;
		return (p - middle).sqrMagnitude < 3.61f;
	}

	private bool You(float step)
	{
		KillCam kc = KillCam.Local;
		NetworkBootstrap rig = NetworkBootstrap.Instance;
		if (kc == null || kc.head == null || MonsterPlayer.IsMonster || rig == null || !Near(kc.head.position))
		{
			Fade(you, step);
			return false;
		}
		Dismemberment body = YourBody(rig);
		if (body == null)
		{
			Fade(you, step);
			return false;
		}
		Vector3 head = kc.head.position;
		probes[0] = head + Vector3.down * kc.heldEyesOver * MonsterPlayer.ApeSize;
		probes[1] = head;
		probes[2] = rig.leftHand != null ? rig.leftHand.position : probes[0];
		probes[3] = rig.rightHand != null ? rig.rightHand.position : probes[0];
		Contact c;
		if (!Touching(GillaWounds.On(body), out c))
		{
			Fade(you, step);
			return false;
		}
		Grind(c, body);
		if (!GillaSandbox.InPvp(c.world, 0f))
		{
			// outside a PvP area it only sprays
			Fade(you, step);
			return true;
		}
		you.worn += step;
		Buzz(c.world, Mathf.Clamp01(you.worn / wearToKill) * 0.6f + 0.3f);
		if (Time.time - you.woundAt < woundEvery) return true;
		you.woundAt = Time.time;
		if (you.worn < wearToKill)
		{
			NetworkApe.WoundYou(c.section, c.body);
			return true;
		}
		you.worn = 0f;
		if (c.section == GoreSection.ArmL || c.section == GoreSection.ArmR)
		{
			NetworkApe.TearYou(c.section == GoreSection.ArmL ? ApePart.ArmL : ApePart.ArmR);
			return true;
		}
		NetworkApe.WoundYou(c.section, c.body);
		kc.Die(false);
		return true;
	}

	private bool Dummy(GillaDummy d, float step)
	{
		if (d == null || !d.Alive || d.tearing == null || d.head == null) return false;
		if (!Near(d.Middle)) return false;
		Fusion.PlayerRef who = NetworkApe.Local != null ? NetworkApe.Local.ownerRef : Fusion.PlayerRef.None;
		// only a dummy you hold, or your own one standing, is worn down here (the rest only spray)
		bool held = d.HeldBy(who, true) || d.HeldBy(who, false);
		bool yours = held || (d.Standing && d.Mine);
		probes[0] = d.Middle;
		probes[1] = d.head.position;
		probes[2] = d.leftHand != null ? d.leftHand.position : probes[0];
		probes[3] = d.rightHand != null ? d.rightHand.position : probes[0];
		Wear w;
		dummies.TryGetValue(d, out w);
		Contact c;
		if (!Touching(GillaWounds.On(d.tearing), out c))
		{
			if (w != null) Fade(w, step);
			return false;
		}
		Grind(c, d.tearing);
		if (!yours) return true;
		if (w == null)
		{
			w = new Wear();
			dummies[d] = w;
		}
		w.worn += step;
		if (held)
		{
			Buzz(c.world, Mathf.Clamp01(w.worn / wearToKill) * 0.5f + 0.2f);
		}
		if (Time.time - w.woundAt < woundEvery) return true;
		w.woundAt = Time.time;
		float k = Mathf.Clamp01(w.worn / wearToKill);
		ApePart part = c.section == GoreSection.ArmL ? ApePart.ArmL : ApePart.ArmR;
		if (w.worn >= wearToKill && (c.section == GoreSection.ArmL || c.section == GoreSection.ArmR) && !d.IsTorn(part))
		{
			w.worn = 0f;
			d.Tear(part);
			return true;
		}
		bool kill = w.worn >= wearToKill;
		byte does = (byte)((kill ? 2 : 0) | (k > 0.3f && Random.value < 0.5f ? 0x10 : 0));
		d.Stab(c.section, c.body, Mathf.Clamp01(k) * 0.033f + 0.012f, does);
		return true;
	}

	// Other apes on it: only the spray (their own game wears them).
	private bool Others()
	{
		bool any = false;
		foreach (NetworkApe a in NetworkApe.All)
		{
			if (a == null || a == NetworkApe.Local) continue;
			if (a.head == null || a.tearing == null || a.IsMonster) continue;
			if (!Near(a.head.position)) continue;
			probes[0] = a.head.position + a.MiddleFromEyes;
			probes[1] = a.head.position;
			Transform l = a.HandOf(false);
			Transform r = a.HandOf(true);
			probes[2] = l != null ? l.position : probes[0];
			probes[3] = r != null ? r.position : probes[0];
			Contact c;
			if (!Touching(GillaWounds.On(a.tearing), out c)) continue;
			Grind(c, a.tearing);
			any = true;
		}
		return any;
	}

	private void Fade(Wear w, float step)
	{
		w.worn = Mathf.Max(w.worn - wearFades * step, 0f);
	}

	// The first probe on the belt or the disc that meets the body's skin.
	private bool Touching(GillaWounds w, out Contact c)
	{
		c = default;
		if (w == null) return false;
		for (int i = 0; i < probes.Length; i++)
		{
			Vector3 at;
			Vector3 way;
			if (OnBelt(probes[i], out at, out way) && Skin(w, at, way, out c)) return true;
			if (OnDisc(probes[i], out at, out way) && Skin(w, at, way, out c)) return true;
		}
		return false;
	}

	private bool Skin(GillaWounds w, Vector3 at, Vector3 way, out Contact c)
	{
		c = default;
		if (w == null) return false;
		GoreSection section;
		Vector3 world;
		Vector3 body;
		Vector3 normal;
		float inside;
		if (!w.Surface(at, reach, out section, out world, out body, out normal, out inside)) return false;
		c.section = section;
		c.world = world;
		c.body = body;
		c.way = way;
		return true;
	}

	// Over the belt (a hand's width above it, along it, within its edge): the nearest point of it, and the way it runs.
	private bool OnBelt(Vector3 p, out Vector3 at, out Vector3 way)
	{
		at = Vector3.zero;
		way = Vector3.zero;
		if (beltA == null || beltB == null || beltEdge == null) return false;
		Vector3 a = beltA.position;
		Vector3 d = beltB.position - a;
		float length = d.magnitude;
		if (length < 0.001f) return false;
		Vector3 along = d / length;
		Vector3 up = transform.up;
		Vector3 side = Vector3.Cross(up, along);
		float sl = side.magnitude;
		side = sl > 1e-05f ? side / sl : Vector3.zero;
		float half = Mathf.Abs(Vector3.Dot(beltEdge.position - beltB.position, side));
		Vector3 rel = p - a;
		float over = Vector3.Dot(rel, up);
		if (over < -0.05f || over > 0.5f) return false;
		float run = Vector3.Dot(rel, along);
		if (run < -0.1f || run > length + 0.1f) return false;
		float across = Vector3.Dot(rel, side);
		if (Mathf.Abs(across) > half + 0.1f) return false;
		at = a + along * Mathf.Clamp(run, 0f, length) + side * Mathf.Clamp(across, -half, half);
		way = -along;
		return true;
	}

	// Against the disc's face (outside its covered bottom): the nearest point of it, and the way it's spinning there.
	private bool OnDisc(Vector3 p, out Vector3 at, out Vector3 way)
	{
		at = Vector3.zero;
		way = Vector3.zero;
		if (disc == null || discFace == null || discRim == null) return false;
		Vector3 face = discFace.position;
		Vector3 n = face - disc.position;
		if (n.sqrMagnitude < 1e-08f) return false;
		float nl = n.magnitude;
		n = nl > 1e-05f ? n / nl : Vector3.zero;
		float radius = (discRim.position - face).magnitude;
		Vector3 rel = p - face;
		float over = Vector3.Dot(rel, n);
		if (over < -0.03f || over > 0.5f) return false;
		Vector3 flat = rel - n * over;
		if (flat.magnitude > radius + 0.1f) return false;
		flat = Vector3.ClampMagnitude(flat, radius);
		if (Vector3.Dot(flat, transform.up) < -bareBelow) return false;
		at = face + flat;
		way = Quaternion.AngleAxis(-1f, n) * flat - flat;
		if (way.sqrMagnitude > 1e-12f)
		{
			way.Normalize();
		}
		else
		{
			way = -transform.up;
		}
		return true;
	}

	private void Grind(Contact c, Dismemberment copy)
	{
		if (Time.time >= sprayAt)
		{
			sprayAt = Time.time + 0.07f;
			Vector3 dir = c.way + Vector3.up * 0.35f;
			// The build passes size 1 too (Chain's fifth parameter), which this project's Blood.Chain lacks.
			Blood.Chain(c.world, dir, 4, Random.value < 0.25f ? 1 : 0);
			if (Random.value < 0.3f)
			{
				GillaSplatter.Drip(c.world + Vector3.up * 0.02f, 0.05f);
			}
		}
		if (Time.time < stainAt || copy == null) return;
		stainAt = Time.time + 0.25f;
		GillaSplatter.Stain(copy, c.world, 0.035f, GillaSplatter.Stuff.Blood);
		GillaBloodied bloodied = GillaBloodied.On(copy);
		if (bloodied != null)
		{
			Vector3 run = c.way * 0.04f;
			bloodied.Scratch(c.world - run, c.world + run, 0.008f);
		}
	}

	// A short buzz in the hand nearest the sander.
	private static void Buzz(Vector3 at, float strength)
	{
		NetworkBootstrap rig = NetworkBootstrap.Instance;
		if (rig == null || rig.leftHand == null || rig.rightHand == null) return;
		float left = (rig.leftHand.position - at).sqrMagnitude;
		float right = (rig.rightHand.position - at).sqrMagnitude;
		InputDevice hand = InputDevices.GetDeviceAtXRNode(right < left ? XRNode.RightHand : XRNode.LeftHand);
		hand.SendHapticImpulse(0u, Mathf.Clamp01(strength), 0.12f);
	}

	// Your own body copy: the first live one that tears into pieces, else the first live one.
	private static Dismemberment YourBody(NetworkBootstrap rig)
	{
		if (rig == null || rig.tearing == null) return null;
		Dismemberment[] copies = rig.tearing.copies;
		if (copies == null) return null;
		Dismemberment first = null;
		for (int i = 0; i < copies.Length; i++)
		{
			Dismemberment c = copies[i];
			if (c == null || !c.isActiveAndEnabled) continue;
			if (c.spawnPieces) return c;
			if (first == null) first = c;
		}
		return first;
	}
}
