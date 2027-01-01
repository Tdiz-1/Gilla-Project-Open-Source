// ORIGINAL PROJECT ATTRIBUTION
// Project made by Tdiz (https://github.com/Tdiz-1). This notice must not be removed.
// Please preserve the original developer credits and attribution.
// This project contains substantial restoration, development,
// optimization, and implementation work by the credited developer.
// Future modifications and contributions should retain existing
// attribution and acknowledge the original work.

// RECOVERED: rebuilt from the decompiled build (IL2CPP / Cpp2IL ISIL). Logic follows the shipped code.
using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.XR;

// The AUGER monster's drill hand (drill_R / drilltip_R, or the left one). Pull the trigger and the hand folds
// in (the "HandIn" blend shape, 0 to 1 of Form) and the drill grows out of it (the "Drill" blend shape, Form
// past Drill From up to 2, overshooting a little), spinning up to Spin Out turns a second (Spin Boring while
// it's stuck in someone). Let go and it goes back. While it's drilling into someone (PinTo, told by the
// drilling code) the hand is held to the hole; the holes it makes bleed for a while (Spray / Bleed).
// The motor's two loops (running, boring) carry over Range and are muffled through walls.
//
// RECOVERY NOTE: the build also calls GillaWounds.Carve (MonsterPlayer.Local.Drill is now used directly),
// which this project doesn't have yet; it's stood in for by the private helper at the bottom of this file.
[DefaultExecutionOrder(83)]
[DisallowMultipleComponent]
public class AugerDrill : MonoBehaviour
{
	private sealed class Pin
	{
		public GillaWounds w;

		public string bone;

		public Vector3 at;

		public Vector3 axis;

		public Vector3 lastAt;

		public Vector3 shownAt;

		public Vector3 shownAxis;

		public Quaternion lastTurn;

		public float until;

		public float weight;

		public bool hasLast;

		public bool ease;

		public bool shown;
	}

	private sealed class Hole
	{
		public GillaWounds w;

		public GoreSection section;

		public Vector3 entry;

		public Vector3 way;

		public float until;

		public float spray;

		public float fling;

		public float drip;
	}

	// The hand's fingers (with _R / _L), set straight as the hand folds into the drill.
	private static readonly string[] Fingers =
	{
		"index1", "index2", "index3",
		"pinkie1", "pinkie2", "pinkie3",
		"thumb1", "thumb2", "thumb3"
	};

	// The casts' layers (everything but triggers, the player, ears and the like).
	private const int Walls = ~0x1804;

	public float handInSeconds = 0.28f;

	public float drillOutSeconds;

	public float drillInSeconds;

	public float handOutSeconds;

	public float drillFrom = 0.7f;

	public float overshoot;

	public float spinOut;

	public float spinBoring;

	public float spinUp = 0.35f;

	public float spinDown;

	public float drillLength;

	public float drillRadius;

	public bool demo;

	public bool keepOut;

	[NonSerialized]
	public float showTrigger = -1f;

	[NonSerialized]
	public float showRev;

	public AudioClip[] deploySounds = new AudioClip[0];

	public AudioClip[] retractSounds = new AudioClip[0];

	public AudioClip motorRun;

	public AudioClip motorBore;

	public AudioClip[] biteSounds = new AudioClip[0];

	public AudioClip[] boneSounds = new AudioClip[0];

	public float soundVolume = 0.85f;

	public float motorVolume;

	public float range = 30f;

	// Tests: the trigger, 0 to 1 (below 0: the real one).
	public static float TestTrigger = -1f;

	private SkinnedMeshRenderer[] skins;

	private Mesh[] shapedFor;

	private int[] handInAt;

	private int[] drillAt;

	private Transform drill;

	private Transform tip;

	private Vector3 spinAxis = Vector3.up;

	private Quaternion drillRest = Quaternion.identity;

	private Transform[] fingers;

	private Quaternion[] fingerRest;

	private HandPoser poser;

	private MonsterAvatar body;

	private float form;

	private float spin;

	private float turned;

	private float boringUntil = -10f;

	private bool wantOut;

	private bool ready;

	private Vector3 freeBase;

	private Vector3 freeTip;

	private bool pressed;

	private readonly Pin pin = new Pin();

	private static readonly List<Hole> holes = new List<Hole>();

	private static int bledIn = -1;

	private AudioSource run;

	private AudioSource bore;

	private AudioLowPassFilter runLow;

	private AudioLowPassFilter boreLow;

	private static AnimationCurve fall;

	private static AnimationCurve wet;

	private AudioListener ears;

	private float heard = 1f;

	private float muffle;

	private float hearAt;

	private float boreMix;

	public bool Right { get; private set; }

	public XRNode Node => Right ? XRNode.RightHand : XRNode.LeftHand;

	// Where the drill's point is now (the drill grown out from its base).
	private Vector3 TipNow
	{
		get
		{
			float d = Mathf.Clamp01((form - drillFrom) / (2f - drillFrom));
			float g = DrillGrown(d);
			Vector3 a = drill.position;
			Vector3 b = tip.position;
			return a + (b - a) * g;
		}
	}

	public bool Has => drill != null && tip != null;

	public float Form => form;

	public bool Held => wantOut;

	public bool Pressed => pressed;

	public bool Out => Has && wantOut && form >= 1.94f;

	public Vector3 Base => drill.position;

	public Vector3 Tip => tip.position;

	public Vector3 Way
	{
		get
		{
			Vector3 d = tip.position - drill.position;
			float m = d.magnitude;
			if (m > 1e-05f) return d / m;
			return drill.rotation * spinAxis;
		}
	}

	public float Length => drill != null ? drill.TransformVector(spinAxis * drillLength).magnitude : drillLength;

	public float Radius => drill != null ? drill.TransformVector(Vector3.right * drillRadius).magnitude : drillRadius;

	public float Taper => drillLength <= 1e-05f ? 0f : drillRadius / drillLength;

	public Vector3 FreeBase => freeBase;

	public Vector3 FreeTip => freeTip;

	public float Spin => spin;

	// Held in someone: pinned to a bone of theirs that's still there.
	public bool Stuck
	{
		get
		{
			if (Time.time >= pin.until) return false;
			if (pin.w == null || !pin.w.isActiveAndEnabled) return false;
			return pin.w.HasBone(pin.bone);
		}
	}

	public float Pinned => pin.weight;

	// A drilling stage byte that says a part comes off (bit 4) and which (bits 5 to 7).
	public static byte SeverWord(GoreSection part)
	{
		// RECOVERY: unsure — the build's lifted code shows only "| 16"; the part's shift into bits 5-7 is read off Severs.
		return (byte)(((int)part << 5) | 16);
	}

	public static bool Severs(byte stage, out GoreSection part)
	{
		part = default;
		if (stage < 32) return false;
		part = (GoreSection)((stage >> 5) & 7);
		return (stage & 16) != 0;
	}

	[RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
	private static void ResetStatics()
	{
		TestTrigger = -1f;
	}

	public static AugerDrill On(MonsterAvatar body)
	{
		return body != null ? body.GetComponentInChildren<AugerDrill>() : null;
	}

	// The drill of a player's monster (null: they aren't playing AUGER).
	public static AugerDrill Of(NetworkApe by)
	{
		if (by == null) return null;
		if (by == NetworkApe.Local && MonsterPlayer.Local != null) return MonsterPlayer.Local.Drill;
		return On(by.MonsterBody);
	}

	private void Awake()
	{
		Find();
	}

	private void Find()
	{
		if (ready) return;
		ready = true;
		Transform drillL = null;
		Transform tipL = null;
		foreach (Transform t in GetComponentsInChildren<Transform>(true))
		{
			if (t == null) continue;
			string n = t.name;
			if (n == "drill_R") drill = t;
			else if (n == "drilltip_R") tip = t;
			else if (n == "drill_L") drillL = t;
			else if (n == "drilltip_L") tipL = t;
		}
		Right = drill != null;
		if (!Right)
		{
			drill = drillL;
			tip = tipL;
		}
		if (drill == null || tip == null) return;
		if (tip.parent != drill)
		{
			tip = null;
			return;
		}
		Vector3 local = tip.localPosition;
		if (local.sqrMagnitude > 1.14441e-06f)
		{
			float m = local.magnitude;
			spinAxis = m > 1e-05f ? local / m : Vector3.zero;
		}
		else
		{
			spinAxis = Vector3.up;
		}
		drillRest = drill.localRotation;

		string side = Right ? "_R" : "_L";
		List<Transform> found = new List<Transform>();
		List<Quaternion> rest = new List<Quaternion>();
		Transform[] all = GetComponentsInChildren<Transform>(true);
		for (int f = 0; f < Fingers.Length; f++)
		{
			string want = Fingers[f] + side;
			for (int i = 0; i < all.Length; i++)
			{
				if (all[i] != null && all[i].name == want)
				{
					found.Add(all[i]);
					rest.Add(all[i].localRotation);
					break;
				}
			}
		}
		fingers = found.ToArray();
		fingerRest = rest.ToArray();
		Skins();
	}

	private void Skins()
	{
		skins = GetComponentsInChildren<SkinnedMeshRenderer>(true);
		shapedFor = new Mesh[skins.Length];
		handInAt = new int[skins.Length];
		drillAt = new int[skins.Length];
	}

	private void Start()
	{
		Find();
		XRNode node = Right ? XRNode.RightHand : XRNode.LeftHand;
		foreach (HandPoser p in GetComponents<HandPoser>())
		{
			if (p != null && p.node == node) poser = p;
		}
		body = GetComponentInParent<MonsterAvatar>();
		Skins();
	}

	private void OnEnable()
	{
		wantOut = keepOut;
		form = keepOut ? 2f : 0f;
		if (keepOut) spin = spinOut;
		Shape();
	}

	// Out for good (a stand showing it).
	public void KeepOut()
	{
		keepOut = true;
		wantOut = true;
		form = 2f;
		Shape();
	}

	private float Trigger()
	{
		if (TestTrigger >= 0f && poser != null && !poser.remote) return TestTrigger;
		if (keepOut) return 1f;
		if (showTrigger >= 0f) return showTrigger;
		if (demo)
		{
			// Out from 1.2 s to 4.6 s of every 6.
			float t = Mathf.Repeat(Time.time, 6f);
			return t >= 1.2f && t < 4.6f ? 1f : 0f;
		}
		return poser != null ? poser.trigger : 0f;
	}

	private void LateUpdate()
	{
		Bleed();

		float dt = Time.deltaTime;
		float t = Trigger();
		bool was = wantOut;
		pressed = t >= 0.35f;
		// Pulled past 0.6 it comes out; it stays out down to 0.35, or while it's stuck in someone.
		bool want = was ? (pressed || Stuck) : t >= 0.6f;
		if (keepOut) want = true;
		wantOut = want;

		if (drill == null) return;

		if (!keepOut)
		{
			Vector3 at = transform.position;
			if (!was && wantOut && form < 0.5f)
			{
				Sfx.Play(deploySounds, at, soundVolume, 0.95f, 1.05f);
			}
			else if (was && !wantOut && form > 1.5f)
			{
				Sfx.Play(retractSounds, at, soundVolume, 0.95f, 1.05f);
			}
		}

		// The hand folds in (0 to 1), then the drill comes out (1 to 2); and back.
		float seconds;
		if (wantOut) seconds = form < 1f ? handInSeconds : drillOutSeconds;
		else seconds = form > 1f ? drillInSeconds : handOutSeconds;
		form = Mathf.MoveTowards(form, wantOut ? 2f : 0f, dt / Mathf.Max(seconds, 0.01f));
		Shape();

		bool boring = Time.time < boringUntil && Stuck;
		float spinTo = 0f;
		if (form >= 1.5f && wantOut)
		{
			spinTo = boring ? spinBoring : spinOut + showRev * (spinBoring - spinOut);
		}
		float rate = spinTo > spin ? spinUp : spinDown;
		spin = Mathf.MoveTowards(spin, spinTo, dt * spinOut / Mathf.Max(rate, 0.01f));
		turned = Mathf.Repeat(turned + spin * 360f * dt, 360f);

		if (drill != null && tip != null)
		{
			// RECOVERY: unsure — which hand turns which way; mirrored hands spin opposite.
			float angle = Right ? turned : -turned;
			drill.localRotation = drillRest * Quaternion.AngleAxis(angle, spinAxis);
		}

		// Folding in, the fingers go straight with the hand.
		float k = Mathf.Clamp01(form / 0.3f);
		if (k > 0f && fingers != null)
		{
			for (int i = 0; i < fingers.Length; i++)
			{
				if (fingers[i] == null) continue;
				fingers[i].localRotation = Quaternion.Slerp(fingers[i].localRotation, fingerRest[i], k);
			}
		}

		if (drill != null && tip != null)
		{
			freeBase = drill.position;
			freeTip = TipNow;
		}
		Pins(dt);
		Sounds(dt, boring);
	}

	// The blend shapes: the hand in (smoothed 0 to 1 of Form), the drill out (its growth past Drill From).
	private void Shape()
	{
		if (skins == null) Find();
		if (skins == null) return;
		float h = Mathf.Clamp01(form);
		float d = Mathf.Clamp01((form - drillFrom) / (2f - drillFrom));
		float handIn = h * h * 3f - h * h * h * 2f;
		float grown = DrillGrown(d);
		for (int i = 0; i < skins.Length; i++)
		{
			SkinnedMeshRenderer s = skins[i];
			if (s == null) continue;
			Mesh mesh = s.sharedMesh;
			if (mesh == null) continue;
			if (shapedFor[i] != mesh)
			{
				shapedFor[i] = mesh;
				handInAt[i] = mesh.GetBlendShapeIndex("HandIn");
				drillAt[i] = mesh.GetBlendShapeIndex("Drill");
			}
			if (handInAt[i] >= 0) s.SetBlendShapeWeight(handInAt[i], handIn * 100f);
			if (drillAt[i] >= 0) s.SetBlendShapeWeight(drillAt[i], grown * 100f);
		}
	}

	// How far out the drill is for D (0 to 1): eases out past all the way by Overshoot (back-out easing).
	private float DrillGrown(float d)
	{
		if (d <= 0f) return 0f;
		if (d >= 1f) return 1f;
		float s = Mathf.Clamp01(overshoot / 0.1f) * 1.70158f;
		float x = d - 1f;
		return x * x * x * (s + 1f) + x * x * s + 1f;
	}

	// Held to a bone of W's for Hold seconds: the hand kept to where the drill goes in (eased there if Ease).
	public void PinTo(GillaWounds w, string bone, Vector3 at, Vector3 axis, float hold, bool ease = false)
	{
		bool snap = !ease || pin.w != w || !pin.shown || Time.time >= pin.until;
		if (snap)
		{
			pin.shownAt = at;
			pin.shownAxis = axis;
		}
		pin.w = w;
		pin.shown = true;
		pin.ease = ease;
		pin.bone = bone;
		pin.at = at;
		pin.axis = axis;
		pin.until = Time.time + hold;
		boringUntil = pin.until;
	}

	public void Unpin()
	{
		pin.until = 0f;
		boringUntil = 0f;
		pin.shown = false;
	}

	// The hand held to the hole it's drilling (blended in and out).
	private void Pins(float dt)
	{
		Pin p = pin;
		bool on = p.w != null && p.w.isActiveAndEnabled && p.w.HasBone(p.bone) && Time.time < p.until && Has;
		if (!on && p.weight <= 0f)
		{
			p.hasLast = false;
			return;
		}
		float seconds = on ? 0.04f : 0.14f;
		p.weight = Mathf.MoveTowards(p.weight, on ? 1f : 0f, dt / seconds);
		if (on)
		{
			if (p.ease)
			{
				float k = Mathf.Clamp01(1f - Mathf.Exp(dt / -0.07f));
				p.shownAt += (p.at - p.shownAt) * k;
				p.shownAxis = Vector3.Slerp(p.shownAxis, p.axis, k);
			}
			else
			{
				p.shownAt = p.at;
				p.shownAxis = p.axis;
			}
		}

		if (body == null) body = GetComponentInParent<MonsterAvatar>();
		if (body == null) return;
		Transform hand = body.HandBone(Right);
		if (hand == null || !Has) return;

		Vector3 handAt;
		Quaternion handTurn;
		if (on)
		{
			// Where it goes in, and which way, now (the bone moves).
			Vector3 a = p.w.World(p.bone, p.shownAt);
			Vector3 b = p.w.World(p.bone, p.shownAt + p.shownAxis * 0.05f);
			Vector3 into = b - a;
			Vector3 tipAt = tip.position;
			Vector3 drillWay = tipAt - drill.position;
			if (into.sqrMagnitude < 1e-08f || drillWay.sqrMagnitude < 1e-08f)
			{
				if (!p.hasLast) return;
				handAt = p.lastAt;
				handTurn = p.lastTurn;
			}
			else
			{
				Quaternion turn = Quaternion.FromToRotation(drillWay, into);
				handTurn = turn * hand.rotation;
				Vector3 tipFromHand = turn * (tipAt - hand.position);
				handAt = a - tipFromHand;
				p.lastTurn = handTurn;
				p.lastAt = handAt;
				p.hasLast = true;
			}
		}
		else
		{
			if (!p.hasLast) return;
			handAt = p.lastAt;
			handTurn = p.lastTurn;
		}
		if (p.weight < 0.999f)
		{
			float w = Mathf.Clamp01(p.weight);
			handAt = Vector3.Lerp(hand.position, handAt, w);
			handTurn = Quaternion.Slerp(hand.rotation, handTurn, w);
		}
		body.PinHand(Right, handAt, handTurn);
	}

	// Someone else's drill went into W, as their machine says: shown here the same.
	public static void Seen(NetworkApe by, GillaWounds w, GoreSection section, Vector3 entry, Vector3 way, float depth, byte stage)
	{
		if (by == null || by == NetworkApe.Local) return;
		AugerDrill d = Of(by);
		if (d != null) d.Drilled(w, section, entry, way, depth, stage);
	}

	public static void DoneWith(NetworkApe by)
	{
		if (by == null || by == NetworkApe.Local) return;
		AugerDrill d = Of(by);
		if (d != null) d.Unpin();
	}

	// The drill's in W at Entry (body space) Depth along Way: the hand's held there; bites (stage bit 0) and
	// bone (bit 1) heard; bit 2: it's out.
	public void Drilled(GillaWounds w, GoreSection section, Vector3 entry, Vector3 way, float depth, byte stage)
	{
		if ((stage & 4) != 0 || w == null || way.sqrMagnitude < 0.25f)
		{
			Unpin();
			return;
		}
		Vector3 dir = way.normalized;
		Vector3 point = entry + dir * depth;
		string bone = w.BodyBone(section, point);
		if (!w.HasBone(bone))
		{
			Unpin();
			return;
		}
		Vector3 world = w.World(bone, point);
		if ((stage & 1) != 0) BiteSound(world);
		if ((stage & 2) != 0) BoneSound(world);
		PinTo(w, bone, point, dir, 0.45f, true);
	}

	public void BiteSound(Vector3 at)
	{
		Sfx.Play(biteSounds, at, soundVolume, 0.93f, 1.07f);
	}

	public void BoneSound(Vector3 at)
	{
		Sfx.Play(boneSounds, at, soundVolume, 0.9f, 1.05f);
	}

	[RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
	private static void NoHoles()
	{
		holes.Clear();
		bledIn = -1;
	}

	// A hole the drill made in W bleeds a while (sprays now if Hard); up to six at once on one body.
	// RECOVERY: unsure — how the build matches a hole to one already bleeding, and how much a spray throws, aren't
	// legible; here one hole per section, and Hard throws twice what a soft one does.
	public static void Spray(GillaWounds w, GoreSection section, Vector3 entry, Vector3 way, bool hard)
	{
		if (w == null) return;
		if (way.sqrMagnitude < 1e-08f) return;
		Hole h = null;
		int on = 0;
		foreach (Hole o in holes)
		{
			if (o == null || o.w != w) continue;
			on++;
			if (h == null && o.section == section) h = o;
		}
		bool fresh = h == null;
		if (fresh)
		{
			if (on >= 6) return;
			h = new Hole();
			h.w = w;
			h.drip = Time.time + UnityEngine.Random.Range(0.1f, 0.25f);
			holes.Add(h);
		}
		h.section = section;
		h.entry = entry;
		h.way = way.normalized;
		h.until = Time.time + 0.45f;
		if (!fresh && !hard) return;
		if (hard) Spurt(h, 6, 2, 2);
		else Spurt(h, 3, 1, 1);
	}

	public static bool Bleeding(GillaWounds w)
	{
		foreach (Hole h in holes)
		{
			if (h != null && h.w == w && Time.time <= h.until) return true;
		}
		return false;
	}

	// The holes bleeding (once a frame, whichever drill's first).
	private static void Bleed()
	{
		if (bledIn == Time.frameCount) return;
		bledIn = Time.frameCount;
		for (int i = holes.Count - 1; i >= 0; i--)
		{
			Hole h = holes[i];
			if (h == null || h.w == null || Time.time > h.until)
			{
				holes.RemoveAt(i);
				continue;
			}
			float now = Time.time;
			bool spray = now >= h.spray;
			if (spray) h.spray = now + 0.05f;
			bool fling = now >= h.fling;
			if (fling) h.fling = now + UnityEngine.Random.Range(0.7f, 1.3f) * 0.12f;
			if (spray || fling)
			{
				// RECOVERY: unsure — the counts each kind of spurt throws.
				int bits = spray && UnityEngine.Random.value < 0.12f ? 1 : 0;
				Spurt(h, spray ? 1 : 0, bits, fling ? 1 : 0);
			}
			if (Time.time >= h.drip)
			{
				Vector3 at;
				Vector3 back;
				if (Mouth(h, out at, out back))
				{
					h.drip = Time.time + UnityEngine.Random.Range(0.6f, 1.4f) * 0.3f;
					GillaSplatter.Drip(at + back * 0.02f, UnityEngine.Random.Range(0.05f, 0.09f));
				}
			}
		}
	}

	// Where the hole's mouth is in the world now, and the way out of it.
	private static bool Mouth(Hole h, out Vector3 at, out Vector3 back)
	{
		at = Vector3.zero;
		back = Vector3.zero;
		string bone = h.w.BodyBone(h.section, h.entry);
		if (!h.w.HasBone(bone)) return false;
		at = h.w.World(bone, h.entry);
		Vector3 b = h.w.World(bone, h.entry + h.way * -0.05f);
		back = b - at;
		if (back.sqrMagnitude < 1e-08f) return false;
		float m = back.magnitude;
		back = m > 1e-05f ? back / m : Vector3.zero;
		return true;
	}

	// Blood out of the hole: Drops and Bits thrown off it, and Spots flung out to land.
	private static void Spurt(Hole h, int drops, int bits, int spots)
	{
		Vector3 at;
		Vector3 back;
		if (!Mouth(h, out at, out back)) return;
		Vector3 side = Vector3.Cross(back, UnityEngine.Random.onUnitSphere);
		if (side.sqrMagnitude < 1e-08f) side = Vector3.Cross(back, Vector3.up);
		side = side.normalized;
		Vector3 dir = (back * 0.5f + side * 0.8f + Vector3.up * 0.35f).normalized;
		if (drops > 0 || bits > 0)
		{
			// RECOVERY: the build passes a fifth argument (1.5) the project's Blood.Chain doesn't take.
			Blood.Chain(at, dir, drops, bits);
		}
		for (int i = 0; i < spots; i++)
		{
			Vector3 d = Vector3.Slerp(back, UnityEngine.Random.onUnitSphere, UnityEngine.Random.Range(0f, 0.35f));
			d = d.sqrMagnitude > 1e-08f ? d.normalized : back;
			float speed = UnityEngine.Random.Range(1.4f, 4.5f);
			float size = UnityEngine.Random.Range(0.035f, 0.075f);
			GillaSplatter.Fling(at, d * speed, size);
		}
	}

	// Carves the drill's hole into a copy's body (and sprays it, if Bleed and the copy throws gore).
	public static GillaWounds Carve(Dismemberment copy, GoreSection section, int slot, Vector3 entry, Vector3 way, float radius, float taper, float depth, bool fresh, bool bleed, bool now)
	{
		if (copy == null) return null;
		GillaWounds w = GillaWounds.On(copy);
		if (w == null) return null;
		CarveInto(w, slot, section, entry, way, radius, taper, depth, fresh, now);
		if (bleed && copy.spawnPieces && copy.gameObject.activeInHierarchy)
		{
			Spray(w, section, entry, way, now);
		}
		return w;
	}

	private void Sounds(float dt, bool boring)
	{
		if (keepOut) return;
		if (motorRun == null && motorBore == null) return;
		if (run == null && bore == null) Voices();
		if (Time.time >= hearAt)
		{
			hearAt = Time.time + 0.2f;
			Hear();
		}
		float r = Mathf.Clamp01(spin / Mathf.Max(spinOut, 0.01f));
		float boreTo = boring && motorBore != null ? 1f : 0f;
		boreMix = Mathf.MoveTowards(boreMix, boreTo, dt / 0.08f);
		float volume = r * motorVolume * heard;
		Loop(run, motorRun, volume * (1f - boreMix), 0.85f + r * 0.2f, runLow);
		float b = Mathf.Clamp01(spin / Mathf.Max(spinBoring, 0.01f));
		Loop(bore, motorBore, volume * boreMix, 0.9f + b * 0.1f, boreLow);
	}

	private void Loop(AudioSource s, AudioClip clip, float volume, float pitch, AudioLowPassFilter low)
	{
		if (s == null || clip == null) return;
		if (volume > 0.001f)
		{
			if (!s.isPlaying)
			{
				s.clip = clip;
				s.time = UnityEngine.Random.Range(0f, clip.length * 0.9f);
				s.Play();
			}
			s.volume = volume;
			s.pitch = pitch;
		}
		else if (s.isPlaying)
		{
			s.Stop();
		}
		if (low == null) return;
		low.enabled = muffle > 0.01f;
		low.cutoffFrequency = 22000f - 21100f * Mathf.Clamp01(muffle);
	}

	// The motor's two loops, on the drill.
	private void Voices()
	{
		Transform at = null;
		if (fall == null)
		{
			fall = new AnimationCurve(
				new Keyframe(0f, 1f),
				new Keyframe(0.035f, 1f),
				new Keyframe(0.18f, 0.35f),
				new Keyframe(0.45f, 0.12f),
				new Keyframe(0.78f, 0.04f),
				new Keyframe(1f, 0f));
		}
		if (wet == null)
		{
			wet = new AnimationCurve(
				new Keyframe(0f, 1f),
				new Keyframe(0.25f, 1.1f),
				new Keyframe(1f, 1.1f));
		}
		at = drill != null ? drill : transform;
		if (motorRun != null) run = Voice("Running", out runLow);
		if (motorBore != null) bore = Voice("Boring", out boreLow);

		AudioSource Voice(string name, out AudioLowPassFilter low)
		{
			GameObject go = new GameObject("AugerDrill_" + name);
			go.transform.SetParent(at, false);
			AudioSource s = go.AddComponent<AudioSource>();
			GillaAudioVolume.Route(s);
			s.playOnAwake = false;
			s.loop = true;
			s.spatialBlend = 1f;
			s.dopplerLevel = 0f;
			s.priority = 64;
			s.rolloffMode = AudioRolloffMode.Custom;
			s.SetCustomCurve(AudioSourceCurveType.CustomRolloff, fall);
			s.SetCustomCurve(AudioSourceCurveType.ReverbZoneMix, wet);
			s.maxDistance = range;
			s.volume = 0f;
			low = go.AddComponent<AudioLowPassFilter>();
			low.enabled = false;
			return s;
		}
	}

	// Whether it's heard here (not from the other side of the backrooms, a shop room or a shut door), and how
	// muffled through walls.
	// RECOVERY: unsure — how the build grades the muffling (once or both ways blocked) isn't fully legible.
	private void Hear()
	{
		if (ears == null || !ears.isActiveAndEnabled)
		{
			ears = FindAnyObjectByType<AudioListener>();
		}
		Vector3 at = drill != null ? drill.position : transform.position;
		heard = 1f;
		if (!GillaBackroomsSwitch.OnYourSide(at))
		{
			heard = 0f;
			return;
		}
		if (ears == null)
		{
			muffle = 0f;
			return;
		}
		Vector3 e = ears.transform.position;
		if (ShopRooms.Holds(at) != ShopRooms.Holds(e) || MonsterDread.ShutOut(e, at))
		{
			heard = 0f;
			return;
		}
		Transform self = transform.root;
		Vector3 from = at + Vector3.up * 0.1f;
		float to = 0f;
		if (Blocked(e, from))
		{
			to = Blocked(from, e) ? 1f : 0.5f;
		}
		muffle = to;

		bool Blocked(Vector3 a, Vector3 b)
		{
			RaycastHit hit;
			if (!Physics.Linecast(a, b, out hit, Walls, QueryTriggerInteraction.Ignore)) return false;
			return !hit.collider.transform.IsChildOf(self);
		}
	}

	// ---- Stand-ins for build code the project doesn't have yet ----

	// RECOVERY: GillaWounds.Carve(slot, section, entry, way, radius, taper, depth, fresh, now) in the build (the
	// drill's hole cut into the body's mesh); not in the project.
	private static void CarveInto(GillaWounds w, int slot, GoreSection section, Vector3 entry, Vector3 way, float radius, float taper, float depth, bool fresh, bool now)
	{
	}
}
