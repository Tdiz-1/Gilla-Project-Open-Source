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

// The GRAPPLE monster's right-arm hook (hook_R, its point hooktip_R). Pull the trigger and the hook flies out
// along where it points (bent a little toward an ape or dummy in front of it, and homing on one it locked onto),
// trailing its line from the hand. Still holding the trigger when it reaches a wall it can hold, it anchors there
// (Anchored) until you let go or swing too far from it; otherwise it comes back (Back) and seats itself in the
// hand again, ready after Cooldown. Someone caught on it (Catch / Hold, told by the network) is reeled in to the
// hand (Reeling) and carried there (Holding) until they're let go.
// Runs after the Animator and the avatar's arm posing (DefaultExecutionOrder 82).
//
// RECOVERY NOTE: the shipped game drives the catching, the monster's swing on an anchored hook, the corpse on the
// hook and the gore from MonsterPlayer / NetworkApe / GillaCorpse / GillaWounds code this project doesn't have
// yet (GillaWounds.StabBlood and ShapeOff; MonsterPlayer.Local.Hook is now used directly). Those
// calls are stood in for by the private helpers at the bottom of this file.
[DefaultExecutionOrder(82)]
[DisallowMultipleComponent]
public class GrappleHook : MonoBehaviour
{
	private enum State
	{
		Seated = 0,
		Flying = 1,
		Back = 2,
		Reeling = 3,
		Holding = 4,
		Anchored = 5,
		Awaiting = 6
	}

	// The four prongs, on the hook's own plane (x, z), as parts of its length: where each leaves the hub, its
	// point, and which way its flat faces.
	private static readonly Vector3[] ProngRoots =
	{
		new Vector3(0.171f, 0f, 0.087f),
		new Vector3(0.18f, 0f, -0.126f),
		new Vector3(-0.162f, 0f, -0.125f),
		new Vector3(-0.202f, 0f, 0.118f)
	};

	private static readonly Vector3[] ProngPoints =
	{
		new Vector3(0.626f, 0f, 0.363f),
		new Vector3(0.617f, 0f, -0.415f),
		new Vector3(-0.667f, 0f, -0.396f),
		new Vector3(-0.657f, 0f, 0.382f)
	};

	private static readonly Vector3[] ProngWides =
	{
		new Vector3(-0.42f, 0f, -0.22f),
		new Vector3(-0.41f, 0f, 0.23f),
		new Vector3(-0.19f, 0f, -0.16f),
		new Vector3(-0.14f, 0f, 0.24f)
	};

	// Everything but triggers, the player, ears and the like (as the build's casts use).
	private const int Walls = ~0x1804;

	public float flySpeed = 28f;

	public float reach;

	public float backSpeed;

	public float reelSpeed;

	public float cooldown = 0.75f;

	public float holdLength;

	public float gashOfHub;

	public float lineWidth;

	public Material lineMaterial;

	public AudioClip[] fireSounds = new AudioClip[0];

	public AudioClip[] wallSounds = new AudioClip[0];

	public AudioClip[] stabSounds = new AudioClip[0];

	public AudioClip[] seatSounds = new AudioClip[0];

	public float soundVolume = 0.75f;

	public float stabVolume = 0.9f;

	// Tests: the trigger, 0 to 1 (below 0: the real one).
	public static float TestTrigger = -1f;

	// On show (a stand): how far out the hook is, 0 to 1 (below 0: it's played).
	[NonSerialized]
	public float showOut = -1f;

	private Transform hook;

	private Transform tip;

	private Transform hand;

	private Transform point;

	private Transform line;

	private MeshRenderer lineRenderer;

	private SkinnedMeshRenderer hookSkin;

	private HandPoser poser;

	private MonsterAvatar body;

	private Vector3 restAt;

	private Vector3 restScale;

	private Vector3 handBase;

	private Vector3 along;

	private Quaternion restTurn;

	private State state;

	private bool pressed;

	private bool ready;

	private bool mine;

	private float readyAt;

	private float awaitUntil;

	private Transform anchorOn;

	private Vector3 anchorLocal;

	private Vector3 anchorFaces;

	private Vector3 at;

	private Vector3 was;

	private Vector3 aim;

	private Vector3 going;

	private Vector3 moved;

	private Vector3 carrying;

	private Quaternion flyTurn;

	private Quaternion caught = Quaternion.identity;

	private GillaWounds gashIn;

	private GoreSection gashSection;

	private Vector3 gashEntry;

	private Vector3 gashWay;

	private float bleedAt;

	private readonly GoreSection[] prongSection = new GoreSection[8];

	private readonly Vector3[] prongEntry = new Vector3[8];

	private readonly Vector3[] prongWay = new Vector3[8];

	private int prongWounds;

	private int prongNext;

	private float flown;

	private float toldAt;

	private float letGoFor;

	private float bent;

	private Collider struck;

	private NetworkApe lockApe;

	private GillaDummy lockDummy;

	private Vector3 lockOff;

	private int toldFrame;

	private bool begun;

	private bool pinned;

	private Vector3 sweptFrom;

	private Vector3 sweptTo;

	private int sweptFrame = -10;

	private UnityEngine.Object holding;

	private readonly List<SkinnedMeshRenderer> skins = new List<SkinnedMeshRenderer>();

	private readonly List<bool> skinsWere = new List<bool>();

	private static Mesh lineMesh;

	private string unlocked;

	private float homed;

	private static readonly RaycastHit[] wallHits = new RaycastHit[8];

	private float Size => body != null ? Mathf.Max(body.sizeBy, 0.01f) : 1f;

	// The hook you play: MonsterPlayer.Local's own (it finds it on the body you wear, HookGrips).
	private bool Yours => MonsterPlayer.Local != null && MonsterPlayer.Local.Hook == this;

	public string Unlocked => unlocked;

	public float Homed => homed;

	public bool Has => ready;

	public bool Holds => pressed;

	public bool Out => state != State.Seated;

	public bool Flying => state == State.Flying;

	public bool Anchored => state == State.Anchored;

	public Vector3 AnchorAt => at;

	public Vector3 AnchorFaces
	{
		get
		{
			if (anchorOn == null) return Vector3.up;
			Vector3 f = anchorOn.TransformDirection(anchorFaces);
			float m = f.magnitude;
			return m > 1e-05f ? f / m : Vector3.up;
		}
	}

	public bool Ready => state == State.Seated && Time.time >= readyAt;

	public float ReadyIn => state != State.Seated ? -1f : Mathf.Max(readyAt - Time.time, 0f);

	public bool OnIt => state == State.Reeling || state == State.Holding;

	public bool Awaiting => state == State.Awaiting;

	public bool CarriesBody => OnIt && holding is GillaCorpse;

	public bool Reeled => state == State.Holding;

	public bool LineShown => lineRenderer != null && lineRenderer.enabled;

	public Transform Point => point;

	public Quaternion Caught => caught;

	public float HubRadius => Length * 0.12f;

	public float Length
	{
		get
		{
			if (tip != null && hook != null) return (tip.position - hook.position).magnitude;
			return Size * 0.341f;
		}
	}

	public Quaternion Turn => hook != null ? hook.rotation : transform.rotation;

	public int ProngWounds => prongWounds;

	public Vector3 Along => along;

	public Vector3 Muzzle => hand != null ? hand.position : transform.position;

	public Vector3 PointAt
	{
		get
		{
			if (state != State.Seated) return at;
			return tip != null ? tip.position : at;
		}
	}

	public Vector3 Going => going;

	// RECOVERY: unsure — both getters read "while held at the hand: the carried speed"; otherwise how it went.
	public Vector3 LetGoSpeed => state == State.Holding ? carrying : going;

	public Vector3 Carried => state == State.Holding ? carrying : Vector3.zero;

	public bool Pinned => OnIt && pinned;

	public GillaWounds GashIn => gashIn;

	public Vector3 GashEntry => gashEntry;

	public Vector3 GashWay => gashWay;

	public GoreSection GashSection => gashSection;

	public float Paid => hand != null ? (PointAt - hand.position).magnitude : 0f;

	public float Scale => Size;

	public Vector3 TipAt => tip != null ? tip.position : transform.position;

	public Vector3 Pointing
	{
		get
		{
			if (tip != null && hook != null)
			{
				Vector3 d = tip.position - hook.position;
				float m = d.magnitude;
				if (m > 1e-05f) return d / m;
			}
			return transform.forward;
		}
	}

	public float FromSeat
	{
		get
		{
			if (state == State.Seated || tip == null) return 0f;
			return (at - SeatTip()).magnitude;
		}
	}

	public string StateName => state.ToString();

	public Collider Struck => struck;

	public float Bent => bent;

	[RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
	private static void ResetStatics()
	{
		TestTrigger = -1f;
	}

	// The hook on a monster's body (null: it isn't a GRAPPLE).
	public static GrappleHook On(MonsterAvatar body)
	{
		return body != null ? body.GetComponentInChildren<GrappleHook>() : null;
	}

	// The hook of a player's monster (null: they aren't playing GRAPPLE).
	public static GrappleHook Of(NetworkApe by)
	{
		if (by == null) return null;
		if (by == NetworkApe.Local && MonsterPlayer.Local != null) return MonsterPlayer.Local.Hook;
		return On(by.MonsterBody);
	}

	public static void StabSound(NetworkApe by, Vector3 at)
	{
		GrappleHook g = Of(by);
		if (g == null) return;
		g.StabSound(at);
		g.Bounce(at, false);
	}

	public void StabSound(Vector3 at)
	{
		Sfx.Play(stabSounds, at, stabVolume, 0.92f, 1.08f);
	}

	private void Awake()
	{
		Find();
	}

	private void Start()
	{
		foreach (HandPoser p in GetComponents<HandPoser>())
		{
			if (p != null && p.node == UnityEngine.XR.XRNode.RightHand) poser = p;
		}
		body = GetComponentInParent<MonsterAvatar>();
	}

	private void Find()
	{
		if (ready) return;
		foreach (Transform t in GetComponentsInChildren<Transform>(true))
		{
			if (t.name == "hook_R") hook = t;
			else if (t.name == "hooktip_R") tip = t;
		}
		if (hook == null || tip == null) return;
		if (tip.parent != hook) return;
		if (hook.parent == null) return;
		hand = hook.parent;
		restAt = hook.localPosition;
		restTurn = hook.localRotation;
		restScale = hook.localScale;
		handBase = hand.localScale;
		Vector3 t0 = tip.localPosition;
		along = t0.sqrMagnitude > 1e-10f ? t0.normalized : Vector3.up;

		// The skin the hook's drawn by (the one weighted to its bone).
		foreach (SkinnedMeshRenderer s in GetComponentsInChildren<SkinnedMeshRenderer>(true))
		{
			if (hookSkin == null && s != null && Array.IndexOf(s.bones, hook) >= 0) hookSkin = s;
		}

		GameObject p = new GameObject("GrapplePoint");
		point = p.transform;
		point.SetParent(transform, false);

		GameObject l = new GameObject("GrappleLine");
		l.transform.SetParent(transform, false);
		MeshFilter mf = l.AddComponent<MeshFilter>();
		mf.sharedMesh = LineMesh();
		lineRenderer = l.AddComponent<MeshRenderer>();
		Material m = lineMaterial;
		if (m == null && hookSkin != null) m = hookSkin.sharedMaterial;
		lineRenderer.sharedMaterial = m;
		lineRenderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
		lineRenderer.receiveShadows = false;
		lineRenderer.enabled = false;
		line = l.transform;

		ready = true;
		Rest();
		point.SetPositionAndRotation(tip.position, Quaternion.identity);
	}

	private void OnDisable()
	{
		begun = false;
		if (ready && state != State.Seated) Seat(false);
		readyAt = 0f;
	}

	private float Trigger()
	{
		if (TestTrigger >= 0f) return TestTrigger;
		if (poser != null) return poser.trigger;
		return 0f;
	}

	private void LateUpdate()
	{
		if (!ready) return;
		if (showOut >= 0f)
		{
			Show();
			return;
		}

		float dt = Time.deltaTime;
		float t = Trigger();
		bool was = pressed;
		// Pulled past 0.6 it's held; it's let go below 0.35.
		pressed = was ? t >= 0.35f : t >= 0.6f;
		if (!begun)
		{
			begun = true;
		}
		else if (pressed && !was)
		{
			if (state == State.Seated && Time.time >= readyAt) Fire();
		}
		else if (!pressed && was)
		{
			if (state == State.Anchored || state == State.Awaiting) Back();
		}

		// A body on the hook.
		Vector3 bodyAt;
		GillaCorpse corpse = GillaCorpse.OnHook(this, out bodyAt);
		if (corpse != null && (state == State.Reeling || state == State.Holding || state == State.Awaiting))
		{
			CarryBody(corpse, bodyAt);
		}

		if (state == State.Reeling || state == State.Holding)
		{
			if (mine)
			{
				// Yours to hold: let go of the trigger for half a second and it's let go.
				if (pressed) letGoFor = 0f;
				else
				{
					letGoFor += dt;
					if (letGoFor >= 0.5f) Back();
				}
			}
			else
			{
				// Someone else's catch: kept on only while the network keeps telling it.
				letGoFor = 0f;
				if (Time.time - toldAt > 0.2f && Time.frameCount - toldFrame > 2) Back();
			}
		}

		float size = Size;
		Vector3 muzzle = hand.position;
		this.was = at;
		State before = state;
		switch (state)
		{
			case State.Flying:
				Fly(dt, size, muzzle);
				break;
			case State.Back:
				Return(dt, size);
				break;
			case State.Reeling:
				Reel(dt, size, muzzle);
				break;
			case State.Holding:
				Carry(size, muzzle);
				break;
			case State.Anchored:
				Hang(size, muzzle);
				break;
			case State.Awaiting:
				if (Time.time >= awaitUntil) Back();
				break;
		}

		// How it's going (smoothed), and how what's held at the hand is carried.
		if (state != State.Seated && dt > 0f)
		{
			moved = (at - this.was) / dt;
			float k = Mathf.Clamp01(1f - Mathf.Exp(-25f * dt));
			going = going + (moved - going) * k;
			if (before == State.Holding && state == State.Holding)
			{
				carrying = carrying + (moved - carrying) * k;
			}
			else
			{
				carrying = Vector3.zero;
			}
		}
		else
		{
			moved = Vector3.zero;
			going = Vector3.zero;
			carrying = Vector3.zero;
		}

		Pose(muzzle, size);
		if (CarriesBody) GillaCorpse.PutOnHook(this);
		Bleed();
	}

	private void Bleed()
	{
		if (!OnIt || gashIn == null) return;
		if (Time.time < bleedAt) return;
		bleedAt = Time.time + 1.1f;
		StabBlood(gashIn, gashSection, gashEntry, gashWay, false);
		if (prongWounds < 1) return;
		int i = prongNext % prongWounds;
		prongNext++;
		StabBlood(gashIn, prongSection[i], prongEntry[i], prongWay[i], false);
	}

	public void Gashed(GillaWounds w, GoreSection section, Vector3 entry, Vector3 way)
	{
		if (w == null) return;
		gashIn = w;
		gashSection = section;
		gashEntry = entry;
		gashWay = way;
		prongWounds = 0;
		bleedAt = Time.time + 1.1f;
		StabBlood(w, section, entry, way, true);
	}

	public void ProngGashed(GillaWounds w, GoreSection section, Vector3 entry, Vector3 way, bool comesOut)
	{
		if (w == null) return;
		StabBlood(w, section, entry, way, comesOut);
		if (w != gashIn) return;
		if (prongWounds > 7) return;
		prongSection[prongWounds] = section;
		prongEntry[prongWounds] = entry;
		prongWay[prongWounds] = way;
		prongWounds++;
	}

	// Prong i of the hook at At turned Turn: from where it leaves the hub to its point, and its flat's way.
	public void Prong(int i, Vector3 at, Quaternion turn, out Vector3 from, out Vector3 to, out Vector3 wide)
	{
		float length = Length;
		Vector3 root = ProngRoots[i];
		Vector3 tipOf = ProngPoints[i];
		from = at + turn * (root * length);
		to = at + turn * (tipOf * length);
		Vector3 w = ProngWides[i];
		float m = new Vector2(w.x, w.z).magnitude;
		wide = turn * (m > 1e-05f ? w / m : Vector3.right);
	}

	private void Fire()
	{
		Unseat();
		Rest();
		flyTurn = hook.rotation;
		Vector3 tipAt = tip.position;
		Vector3 d = tipAt - hook.position;
		float m = d.magnitude;
		aim = m > 1e-05f ? d / m : hook.rotation * along;
		was = tipAt;
		at = tipAt;
		RaycastHit hit;
		if (Physics.Linecast(hand.position, at, out hit, Walls, QueryTriggerInteraction.Ignore))
		{
			// Its point's in a wall already: out from it.
			at = hit.point + hit.normal * (Size * 0.01f);
			was = at;
		}
		else
		{
			// Bent toward someone in front of it.
			Vector3 a = Assisted(at, aim, Size);
			float am = a.magnitude;
			if (am > 1e-05f)
			{
				float cos = Mathf.Clamp(Vector3.Dot(aim, a) / am, -1f, 1f);
				bent = Mathf.Acos(cos) * 57.29578f;
				struck = null;
				if ((a / am - aim).sqrMagnitude >= 0.0027f)
				{
					flyTurn = Quaternion.FromToRotation(aim, a / am) * flyTurn;
					aim = a / am;
				}
			}
			flown = 0f;
			homed = 0f;
			unlocked = null;
		}
		going = Vector3.zero;
		moved = Vector3.zero;
		holding = null;
		mine = false;
		state = State.Flying;
		Sfx.Play(fireSounds, hand.position, soundVolume, 0.94f, 1.06f);
	}

	private void Fly(float dt, float size, Vector3 muzzle)
	{
		HomeIn(dt, size);
		Vector3 next = at + aim * (flySpeed * size * dt);
		bool hitIt = false;
		bool anchor = false;
		Transform on = null;
		Vector3 faces = Vector3.up;
		RaycastHit hit;
		if (Physics.Linecast(at, next, out hit, Walls, QueryTriggerInteraction.Ignore))
		{
			hitIt = true;
			if (pressed && Holdable(hit))
			{
				// Still held, and somewhere it can hold: it bites in there.
				anchor = true;
				next = hit.point + hit.normal * (size * 0.01f);
				on = hit.collider.transform;
				faces = hit.normal;
			}
			else
			{
				next = hit.point - aim * (size * 0.01f);
			}
			struck = hit.collider;
			Sfx.Play(wallSounds, hit.point, soundVolume, 0.92f, 1.08f);
		}
		flown += (next - at).magnitude;
		sweptFrom = at;
		sweptTo = next;
		sweptFrame = Time.frameCount;
		at = next;
		if (anchor)
		{
			Anchor(on, next, faces);
			return;
		}
		float most = reach * size;
		if (hitIt || (at - muzzle).sqrMagnitude >= most * most || flown >= most * 1.5f)
		{
			state = State.Back;
		}
	}

	private void Anchor(Transform on, Vector3 at, Vector3 faces)
	{
		anchorOn = on;
		anchorLocal = on.InverseTransformPoint(at);
		anchorFaces = on.InverseTransformDirection(faces);
		this.at = at;
		holding = null;
		mine = false;
		state = State.Anchored;
	}

	private void Hang(float size, Vector3 muzzle)
	{
		if (anchorOn == null || !anchorOn.gameObject.activeInHierarchy)
		{
			Back();
			return;
		}
		at = anchorOn.TransformPoint(anchorLocal);
		float most = reach * size * 1.6f;
		if ((at - muzzle).sqrMagnitude > most * most) Back();
	}

	// Somewhere the hook can hold: solid, not something loose, on a layer you can climb.
	private static bool Holdable(RaycastHit hit)
	{
		Collider c = hit.collider;
		if (c == null) return false;
		Rigidbody rb = c.attachedRigidbody;
		if (rb != null && !rb.isKinematic) return false;
		GorillaLocomotion.Player gt = GorillaLocomotion.Player.Instance;
		if (gt == null) return false;
		return ((gt.locomotionEnabledLayers.value >> c.gameObject.layer) & 1) != 0;
	}

	public void Bounce(Vector3 from, bool killed = false)
	{
		if (!ready) return;
		if (pressed && !killed) return;
		if (state == State.Flying || (state == State.Anchored && killed))
		{
			anchorOn = null;
			at = from;
			state = State.Back;
		}
	}

	// Out at From, waiting Seconds for a body the network's about to put on it.
	public void AwaitBody(Vector3 from, float seconds, bool mine)
	{
		if (!ready || state == State.Seated) return;
		this.mine = mine;
		anchorOn = null;
		holding = null;
		was = from;
		at = from;
		going = Vector3.zero;
		carrying = Vector3.zero;
		pinned = false;
		letGoFor = 0f;
		toldAt = Time.time;
		toldFrame = Time.frameCount;
		state = State.Awaiting;
		awaitUntil = Time.time + seconds;
	}

	// The way to fire: bent toward the ape or dummy in front of it best in line (within 10 degrees) and leading
	// it, locking onto them; or straight on.
	private Vector3 Assisted(Vector3 from, Vector3 aim, float size)
	{
		float most = Mathf.Max(reach * size, 0.1f);
		Vector3 way = aim;
		float best = 0.9848077f;
		lockApe = null;
		lockDummy = null;
		lockOff = Vector3.zero;
		NetworkApe by = Shooter();
		if (IntoSomeone(from, aim, size, by)) return aim;

		GillaModeRound round = GillaModeRound.Current;
		foreach (NetworkApe ape in NetworkApe.All)
		{
			if (ape == null || ape == by || ape.head == null || ape.IsMonster) continue;
			GillaHeldApe drawn = ape.Drawn;
			if (drawn != null && drawn.InHand) continue;
			if (round != null && round.IsOut(ape.Owner)) continue;
			Vector3 middle = ape.head.position + ape.MiddleFromEyes;
			Vector3 moving = drawn != null ? drawn.Going : Vector3.zero;
			Toward(middle, moving, ape.transform, ape, null);
		}
		foreach (GillaDummy dummy in GillaDummy.All)
		{
			if (dummy == null || !dummy.Alive || !dummy.Standing) continue;
			Toward(dummy.Middle, Vector3.zero, dummy.transform, null, dummy);
		}
		return way;

		void Toward(Vector3 middle, Vector3 moving, Transform them, NetworkApe ape, GillaDummy dummy)
		{
			Vector3 d = middle - from;
			float dist = d.magnitude;
			if (dist < size * 0.25f || dist > most) return;
			float cos = Vector3.Dot(d / dist, aim);
			if (cos <= best) return;
			// Where they'll be when it gets there (their speed taken as 8 m/s at most).
			if (moving.sqrMagnitude > 64f) moving = moving.normalized * 8f;
			float fly = Mathf.Max(flySpeed * size, 0.01f);
			Vector3 lead = middle + moving * (dist / fly);
			if ((lead - from).sqrMagnitude > most * most) return;
			if (WalledBut(from, middle, them)) return;
			if (WalledBut(from, lead, them)) return;
			best = cos;
			way = (lead - from).normalized;
			lockApe = ape;
			lockDummy = dummy;
			lockOff = Vector3.zero;
		}
	}

	// Steers a flying hook onto whoever it's locked onto; lets go of them if they're gone or passed.
	// RECOVERY: unsure — this method's lifted code was cut short; the turning rate here is the closest reading.
	private void HomeIn(float dt, float size)
	{
		if (lockApe == null && lockDummy == null) return;
		Vector3 middle;
		if (lockApe != null)
		{
			GillaModeRound round = GillaModeRound.Current;
			if (lockApe.Object == null || !lockApe.Object.Runner)
			{
				Unlock("they're gone, a monster, in a hand or out of the hunt");
				return;
			}
			if (lockApe.head == null || lockApe.IsMonster)
			{
				Unlock("they're gone, a monster, in a hand or out of the hunt");
				return;
			}
			if (round != null && round.IsOut(lockApe.Owner))
			{
				Unlock("they're gone, a monster, in a hand or out of the hunt");
				return;
			}
			middle = lockApe.head.position + lockApe.MiddleFromEyes;
		}
		else
		{
			if (!lockDummy.Alive || !lockDummy.Standing)
			{
				Unlock("the dummy's down or gone");
				return;
			}
			middle = lockDummy.Middle;
		}
		Vector3 to = middle + lockOff - at;
		float m = to.magnitude;
		if (m < 1e-04f || Vector3.Dot(to, aim) <= 0f)
		{
			// RECOVERY: unsure — the build's words; its two values (cut from the ISIL) read as the angle off
			// the hook's way and how far to the side of it they are.
			Unlock(string.Format("they got away: {0:0} degrees off its way, {1:0.00} m off", Vector3.Angle(aim, to), Vector3.Cross(aim.normalized, to).magnitude));
			return;
		}
		Vector3 want = to / m;
		Vector3 now = Vector3.RotateTowards(aim, want, 6f * Mathf.PI * dt, 0f);
		float turned = Vector3.Angle(aim, now);
		if (turned > 0f)
		{
			flyTurn = Quaternion.FromToRotation(aim, now) * flyTurn;
			aim = now.normalized;
			homed += turned;
		}
	}

	private void Unlock(string why = null)
	{
		lockApe = null;
		lockDummy = null;
		if (why != null) unlocked = why;
	}

	// Whether the shot goes straight into an ape or dummy (then it locks onto them where it'll go in).
	// RECOVERY: unsure — the build tests the shot against their body shapes (GillaWounds.ShapeOff, not in the
	// project); here against a ball round their middle.
	private bool IntoSomeone(Vector3 from, Vector3 aim, float size, NetworkApe by)
	{
		float fly = Mathf.Max(flySpeed * size, 0.01f);
		float touch = size * 0.3f;
		float most = Mathf.Max(reach * size, 0.1f);
		bool found = false;
		GillaModeRound round = GillaModeRound.Current;
		foreach (NetworkApe ape in NetworkApe.All)
		{
			if (ape == null || ape == by || ape.head == null || ape.tearing == null || ape.IsMonster) continue;
			GillaHeldApe drawn = ape.Drawn;
			if (drawn != null && drawn.InHand) continue;
			if (round != null && round.IsOut(ape.Owner)) continue;
			GillaWounds w = GillaWounds.On(ape.tearing);
			Vector3 middle = ape.head.position + ape.MiddleFromEyes;
			Vector3 moving = drawn != null ? drawn.Going : Vector3.zero;
			if (OnThem(w, middle, moving, ape.transform))
			{
				LockOn(ape, null, middle, moving);
				found = true;
			}
		}
		foreach (GillaDummy dummy in GillaDummy.All)
		{
			if (dummy == null || !dummy.Alive || !dummy.Standing || dummy.tearing == null) continue;
			GillaWounds w = GillaWounds.On(dummy.tearing);
			if (OnThem(w, dummy.Middle, Vector3.zero, dummy.transform))
			{
				LockOn(null, dummy, dummy.Middle, Vector3.zero);
				found = true;
			}
		}
		return found;

		bool OnThem(GillaWounds w, Vector3 middle, Vector3 moving, Transform them)
		{
			if (w == null) return false;
			if (moving.sqrMagnitude > 64f) moving = moving.normalized * 8f;
			float far = Vector3.Dot(middle - from, aim);
			Vector3 lead = middle + moving * (Mathf.Max(far, 0f) / fly);
			far = Vector3.Dot(lead - from, aim);
			float r = size * 1.2f * 0.5f + touch;
			if (far < -r || far > most + r) return false;
			Vector3 closest = from + aim * far;
			if ((closest - lead).sqrMagnitude > r * r) return false;
			return !WalledBut(from, closest, them);
		}

		void LockOn(NetworkApe ape, GillaDummy dummy, Vector3 middle, Vector3 moving)
		{
			if (moving.sqrMagnitude > 64f) moving = moving.normalized * 8f;
			float far = Vector3.Dot(middle - from, aim);
			if (far < 0f || far > most) return;
			lockApe = ape;
			lockDummy = dummy;
			Vector3 lead = middle + moving * (far / fly);
			Vector3 off = from + aim * far - lead;
			float cap = size * 0.6f;
			if (off.sqrMagnitude > cap * cap) off = off.normalized * cap;
			lockOff = off;
		}
	}

	// The player who fires this hook (null: none).
	private NetworkApe Shooter()
	{
		if (MonsterPlayer.Local != null && Yours) return NetworkApe.Local;
		if (body != null)
		{
			foreach (NetworkApe ape in NetworkApe.All)
			{
				if (ape != null && ape.MonsterBody == body) return ape;
			}
		}
		return null;
	}

	private static bool WalledBut(Vector3 from, Vector3 to, Transform them)
	{
		RaycastHit by;
		return WalledBut(from, to, them, out by);
	}

	// Something solid between From and To that isn't part of Them.
	private static bool WalledBut(Vector3 from, Vector3 to, Transform them, out RaycastHit by)
	{
		by = default;
		Vector3 d = to - from;
		float m = d.magnitude;
		if (m < 0.0001f) return false;
		int n = Physics.RaycastNonAlloc(from, d / m, wallHits, m, Walls, QueryTriggerInteraction.Ignore);
		for (int i = 0; i < n; i++)
		{
			if (them != null)
			{
				Transform t = wallHits[i].transform;
				if (t == null || t.IsChildOf(them)) continue;
			}
			by = wallHits[i];
			return true;
		}
		return false;
	}

	private void Return(float dt, float size)
	{
		Rest();
		Vector3 seat = tip.position;
		Vector3 d = seat - at;
		float d2 = d.sqrMagnitude;
		if (d2 > 0f)
		{
			float step = backSpeed * size * dt;
			if (step < 0f || d2 <= step * step) at = seat;
			else at += d / Mathf.Sqrt(d2) * step;
		}
		float near = 0.015f * size;
		if ((at - seat).sqrMagnitude <= near * near) Seat(true);
	}

	private void Reel(float dt, float size, Vector3 muzzle)
	{
		Vector3 target = HoldAt(size, muzzle);
		Vector3 d = target - at;
		float d2 = d.sqrMagnitude;
		Vector3 next = at;
		if (d2 > 0f)
		{
			float step = reelSpeed * size * dt;
			if (step < 0f || d2 <= step * step) next = target;
			else next = at + d / Mathf.Sqrt(d2) * step;
		}
		pinned = false;
		RaycastHit hit;
		if (Physics.Linecast(at, next, out hit, Walls, QueryTriggerInteraction.Ignore))
		{
			// Against a wall: slides along it.
			pinned = true;
			Vector3 n = hit.normal;
			Vector3 p = hit.point + n * (size * 0.02f);
			Vector3 rest = next - p;
			float nn = n.sqrMagnitude;
			if (nn >= Mathf.Epsilon) rest -= n * (Vector3.Dot(n, rest) / nn);
			Vector3 slid = p + rest;
			RaycastHit hit2;
			if (Physics.Linecast(p, slid, out hit2, Walls, QueryTriggerInteraction.Ignore))
			{
				slid = hit2.point + hit2.normal * (size * 0.02f);
			}
			next = slid;
		}
		at = next;
		float close = size * 0.01f;
		if ((at - target).sqrMagnitude <= close * close)
		{
			state = State.Holding;
			return;
		}
		// Pinned at a wall but as near the hand as it'll come, in plain sight of it: held there.
		if (pinned && !Physics.Linecast(muzzle, at, Walls, QueryTriggerInteraction.Ignore))
		{
			float hold = size * 0.01f + holdLength * size;
			if ((at - muzzle).sqrMagnitude <= hold * hold) state = State.Holding;
		}
	}

	private void Carry(float size, Vector3 muzzle)
	{
		Vector3 target = HoldAt(size, muzzle);
		RaycastHit hit;
		pinned = Physics.Linecast(muzzle, target, out hit, Walls, QueryTriggerInteraction.Ignore);
		at = pinned ? hit.point + hit.normal * (size * 0.02f) : target;
	}

	// Where what's held hangs: Hold Length out from the hand, along the seated hook.
	private Vector3 HoldAt(float size, Vector3 muzzle)
	{
		return muzzle + hand.rotation * (restTurn * along) * (holdLength * size);
	}

	private void Back()
	{
		if (state == State.Seated || state == State.Back) return;
		holding = null;
		state = State.Back;
		mine = false;
		letGoFor = 0f;
		anchorOn = null;
	}

	private void Seat(bool sound)
	{
		state = State.Seated;
		readyAt = Time.time + cooldown;
		anchorOn = null;
		holding = null;
		mine = false;
		going = Vector3.zero;
		carrying = Vector3.zero;
		Rest();
		if (tip != null && point != null) point.SetPositionAndRotation(tip.position, Quaternion.identity);
		ShowLine(false, Vector3.zero);
		gashIn = null;
		prongWounds = 0;
		for (int i = 0; i < skins.Count; i++)
		{
			if (skins[i] != null) skins[i].updateWhenOffscreen = skinsWere[i];
		}
		skins.Clear();
		skinsWere.Clear();
		// RECOVERY: unsure — the seat sound's pitch spread isn't legible in the build; the usual 0.95 to 1.05.
		if (sound && tip != null) Sfx.Play(seatSounds, tip.position, soundVolume, 0.95f, 1.05f);
	}

	// Out of the hand: the body's skins kept drawn even when the hook takes them off screen.
	private void Unseat()
	{
		if (skins.Count > 0) return;
		if (body == null) return;
		foreach (SkinnedMeshRenderer s in body.transform.GetComponentsInChildren<SkinnedMeshRenderer>(true))
		{
			if (s == null) continue;
			skins.Add(s);
			skinsWere.Add(s.updateWhenOffscreen);
			s.updateWhenOffscreen = true;
		}
	}

	// The hook back where it sits in the hand, as big as it was whatever the hand's scale does.
	private void Rest()
	{
		hook.localPosition = restAt;
		hook.localRotation = restTurn;
		Vector3 s = hand.localScale;
		if (Mathf.Abs(s.x) <= 1e-06f || Mathf.Abs(s.y) <= 1e-06f || Mathf.Abs(s.z) <= 1e-06f)
		{
			hook.localScale = restScale;
			return;
		}
		Vector3 k = new Vector3(handBase.x / s.x, handBase.y / s.y, handBase.z / s.z);
		hook.localScale = Vector3.Scale(k, restScale);
	}

	// Places the hook (its point at At, turned along the line), its Point and its line.
	private void Pose(Vector3 muzzle, float size)
	{
		Rest();
		Vector3 tipAt = tip.position;
		if (state == State.Seated)
		{
			point.SetPositionAndRotation(tipAt, Quaternion.identity);
			ShowLine(false, muzzle);
			return;
		}
		Quaternion seated = hook.rotation;
		Quaternion turn;
		if (state == State.Flying)
		{
			turn = flyTurn;
		}
		else
		{
			Vector3 d = at - muzzle;
			Vector3 pointing = seated * along;
			turn = seated;
			if (d.sqrMagnitude > 1e-08f) turn = Quaternion.FromToRotation(pointing, d) * seated;
			if (state == State.Back)
			{
				// Coming back in: eases into how it sits as it nears the hand.
				float k = Mathf.Clamp01(d.magnitude / Mathf.Max(size * 0.3f, 1e-04f));
				turn = Quaternion.Slerp(seated, turn, k);
			}
		}
		hook.rotation = turn;
		hook.position += at - tip.position;
		point.SetPositionAndRotation(at, turn);
		ShowLine(true, muzzle);
	}

	// On a stand: the hook's skin's bounds grown to take in the hook out on its line.
	public void OnShow()
	{
		Find();
		showOut = 0f;
		if (hookSkin == null) return;
		Bounds b = hookSkin.localBounds;
		float s = Mathf.Abs(hookSkin.transform.lossyScale.x);
		if (s <= 1e-06f) return;
		// RECOVERY: unsure — the build grows them by 3 m over the skin's scale.
		b.Expand(3f / s);
		hookSkin.localBounds = b;
	}

	// On a stand: out along where it points by Show Out (all the way: one and a half lengths).
	private void Show()
	{
		Rest();
		Vector3 handAt = hand.position;
		Vector3 tipAt = tip.position;
		Vector3 hookAt = hook.position;
		Vector3 d = tipAt - hookAt;
		float m = d.magnitude;
		float scale = m / 0.341f;
		float k = Mathf.Clamp01(showOut);
		float outBy = scale * (k * 1.5f) - scale * 0.015f;
		bool shown = outBy > 0f;
		if (shown)
		{
			Vector3 dir = m > 1e-05f ? d / m : Vector3.zero;
			hook.position = hookAt + dir * outBy;
		}
		point.SetPositionAndRotation(tip.position, hook.rotation);
		ShowLine(shown, handAt);
	}

	// The line from the hand to the hook (drawn only while the hook is).
	private void ShowLine(bool show, Vector3 muzzle)
	{
		if (lineRenderer == null) return;
		Vector3 end = hook.position;
		Vector3 d = end - muzzle;
		float length = d.magnitude;
		if (length <= 0.005f) show = false;
		if (show && hookSkin != null)
		{
			show = hookSkin.enabled && !hookSkin.forceRenderingOff && hookSkin.gameObject.activeInHierarchy;
		}
		if (lineRenderer.enabled != show) lineRenderer.enabled = show;
		if (!show) return;
		float lossy = Mathf.Abs(transform.lossyScale.x);
		if (lossy <= 1e-06f) lossy = 1f;
		float width = lineWidth * Size / lossy;
		Vector3 dir = d / length;
		Vector3 up = Mathf.Abs(dir.y) >= 0.99f ? Vector3.forward : Vector3.up;
		line.SetPositionAndRotation(muzzle, Quaternion.LookRotation(dir, up));
		line.localScale = new Vector3(width, width, length / lossy);
	}

	// A six-sided tube a unit long down +z, a unit across: the line's mesh (made once).
	// RECOVERY: unsure — the tube's radius constant isn't legible; 0.5 makes Line Width its thickness.
	private static Mesh LineMesh()
	{
		if (lineMesh != null) return lineMesh;
		Vector3[] vertices = new Vector3[12];
		Vector3[] normals = new Vector3[12];
		int[] triangles = new int[36];
		for (int i = 0; i < 6; i++)
		{
			float a = i * (Mathf.PI * 2f) / 6f;
			float s = Mathf.Sin(a);
			float c = Mathf.Cos(a);
			Vector3 n = new Vector3(c, s, 0f);
			vertices[i] = n * 0.5f;
			vertices[i + 6] = n * 0.5f + Vector3.forward;
			normals[i] = n;
			normals[i + 6] = n;
		}
		for (int i = 0, k = 0; i < 6; i++, k += 6)
		{
			int j = (i + 1) % 6;
			triangles[k] = i;
			triangles[k + 1] = j;
			triangles[k + 2] = j + 6;
			triangles[k + 3] = i;
			triangles[k + 4] = j + 6;
			triangles[k + 5] = i + 6;
		}
		Mesh m = new Mesh();
		m.name = "GrappleLine";
		m.vertices = vertices;
		m.normals = normals;
		m.triangles = triangles;
		lineMesh = m;
		lineMesh.bounds = new Bounds(new Vector3(0f, 0f, 0.5f), new Vector3(1f, 1f, 1f));
		return lineMesh;
	}

	// Someone caught on the hook at At: reeled in to the hand.
	public void Catch(UnityEngine.Object who, Vector3 at, bool mine)
	{
		Find();
		if (!ready) return;
		Unseat();
		holding = who;
		this.mine = mine;
		anchorOn = null;
		toldAt = Time.time;
		letGoFor = 0f;
		toldFrame = Time.frameCount;
		was = at;
		this.at = at;
		going = Vector3.zero;
		carrying = Vector3.zero;
		pinned = false;
		state = State.Reeling;
		Pose(hand.position, Size);
		caught = point.rotation;
	}

	// The network says Who is on this hook at At: kept on it (caught first if they weren't), and where they hang.
	public Transform Hold(UnityEngine.Object who, Vector3 at)
	{
		Find();
		if (!ready) return null;
		if (!OnIt || holding != who) Catch(who, at, false);
		toldAt = Time.time;
		toldFrame = Time.frameCount;
		return point;
	}

	private void CarryBody(GillaCorpse body, Vector3 at)
	{
		if (state == State.Awaiting)
		{
			holding = body;
			letGoFor = 0f;
			caught = point.rotation;
			state = State.Reeling;
		}
		else if (OnIt)
		{
			if (holding != body) Catch(body, at, mine);
		}
		else
		{
			return;
		}
		if (gashIn == null) gashIn = body.Sawable;
		toldAt = Time.time;
		toldFrame = Time.frameCount;
	}

	public void Release(UnityEngine.Object who)
	{
		if (OnIt && holding == who) Back();
	}

	public void LetGo()
	{
		if (state == State.Reeling || state == State.Holding || state == State.Awaiting) Back();
	}

	public void PoseNow()
	{
		if (!ready || state == State.Seated) return;
		if (hand == null) return;
		Pose(hand.position, Size);
	}

	// Where the hook's point sits seated (the hook put back as it was).
	private Vector3 SeatTip()
	{
		Vector3 p = hook.position;
		Quaternion r = hook.rotation;
		Vector3 s = hook.localScale;
		Rest();
		Vector3 seat = tip.position;
		hook.localScale = s;
		hook.SetPositionAndRotation(p, r);
		return seat;
	}

	// The stretch the flying hook swept this frame (for hits), while it's fresh.
	public bool Swept(out Vector3 from, out Vector3 to)
	{
		from = sweptFrom;
		to = sweptTo;
		return Time.frameCount - sweptFrame < 2;
	}

	// A line on how it is (tests and the debug panel).
	public string Report()
	{
		string s = string.Format("{0}, trigger {1}, point {2}, {3:0.00} m of line, going {4:0.00} m/s, line {5}", state, pressed ? "held" : "let go", PointAt.ToString("F2"), Paid, going.magnitude, LineShown ? "shown" : "hidden");
		if (state == State.Reeling && hand != null)
		{
			RaycastHit hit;
			if (Physics.Linecast(hand.position, at, out hit, Walls, QueryTriggerInteraction.Ignore))
			{
				s += string.Format(", its line through {0} (layer {1}) {2:0.00} m out", hit.collider.name, hit.collider.gameObject.layer, (hit.point - hand.position).magnitude);
			}
		}
		if (OnIt && pinned) s += ", held against something";
		if (state == State.Anchored)
		{
			// RECOVERY: unsure — the build prints "nothing" when anchorOn is gone; the layer it prints then isn't clear.
			s += anchorOn != null ? string.Format(", in {0} (layer {1})", anchorOn.name, anchorOn.gameObject.layer) : string.Format(", in {0} (layer {1})", "nothing", -1);
		}
		else if (struck != null)
		{
			s += string.Format(", last went into {0} (layer {1})", struck.name, struck.gameObject.layer);
		}
		if (state == State.Seated && Time.time < readyAt)
		{
			s += string.Format(", ready in {0:0.00} s", readyAt - Time.time);
		}
		return s;
	}

	// ---- Stand-ins for build code the project doesn't have yet ----

	// RECOVERY: GillaWounds.StabBlood(section, entry, way, fresh) in the build (blood from a stab wound); not in
	// the project.
	private static void StabBlood(GillaWounds w, GoreSection section, Vector3 entry, Vector3 way, bool fresh)
	{
	}
}
