// ORIGINAL PROJECT ATTRIBUTION
// Please preserve the original developer credits and attribution.
// This project contains substantial restoration, development,
// optimization, and implementation work by the credited developer.
// Future modifications and contributions should retain existing
// attribution and acknowledge the original work.

// Reconstructed for the restored project from the newer build's metadata (no method bodies survived).
// The Pickaxe monster throws its pick. Played, the right trigger pulled (past TriggerAt) throws it the way
// your head faces (Tick, every frame from MonsterPlayer): it flies out spinning end over end (SpinDegrees a
// second) at Speed for Out s, then comes back to the monster's hand over Back s, wherever the monster has
// got to; a wall turns it back at once with a clank and sparks (Clank). Then Cooldown s before the next.
// While it's out the model holds no pick (its meshes swapped for Resources/monsterpickthrow's
// Monster_Pickaxe_NoPick / _FirstPerson_NoPick, the same vertices less the pick's triangles) and the one
// flying is Monster_Pickaxe_Pick (the pick in the hand bone's own space), a streak behind its head.
// Everyone sees it (the throw is told by the monster's pick, GillaPickaxe.RPC_Thrown, and Show plays it on
// every headset). What it passes through within HitRadius is cut along its spin's plane: a player cuts
// themselves on their own headset (NetworkApe.RPC_SawThrough, theirs: an arm or the head off; through the
// body they die cut in two), so no one far off has to be believed; a dummy is cut by the thrower's
// (GillaDummy.SawThrough). Not through walls (Clear).
// It's thrown as anything's thrown in VR too (LetGoMidSwing): the right grip let go while that arm's
// swinging (ThrowSwing or faster, at your size, as a punch measures a swing), aimed between the swing and
// where you look. The trigger was the only way before, and a grip let go mid-swing did nothing (the pick's
// kept in the monster's hand whatever the grip does), so a normal throw never threw it. Not while that hand
// had something else (someone or a body held, a slab, the pick in a wall holding you) or the pick's in
// someone; neither way throws it then.
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.XR;

[DefaultExecutionOrder(200)]
public class MonsterPickThrow : MonoBehaviour
{
	public const float Out = 0.5f;

	public const float Back = 0.5f;

	public const float Cooldown = 1f;

	public const float Speed = 24f;

	private const float HitRadius = 0.5f;

	private const float SpinDegrees = 900f;

	private const float TriggerAt = 0.7f;

	// A throw by letting go: the grip's held past GripAt, let go below GripOffAt, with the arm swinging
	// ThrowSwing (m/s at your size) or faster; aimed SwingAims of the swing's way, the rest where you look.
	private const float GripAt = 0.7f;

	private const float GripOffAt = 0.35f;

	private const float ThrowSwing = 2.5f;

	private const float SwingAims = 0.4f;

	// Where the pick spins about, in its own (the hand bone's) space: its balance.
	private static readonly Vector3 Middle = new Vector3(-0.005f, 0.335f, -0.036f);

	// Tests: the trigger, 0 to 1 (null: the real one).
	public static float? TestTrigger;

	// Tests: the right grip, 0 to 1 (null: the real one).
	public static float? TestGrip;

	private static float readyAt;

	private static bool triggerWas;

	private static bool gripWas;

	private static bool handBusyWas = true;

	private static Mesh pickMesh;

	private static readonly Dictionary<Mesh, Mesh> noPick = new Dictionary<Mesh, Mesh>();

	private static readonly Dictionary<MonsterAvatar, MonsterPickThrow> flying = new Dictionary<MonsterAvatar, MonsterPickThrow>();

	private MonsterAvatar avatar;

	private bool mine;

	private float t;

	private float scale = 1f;

	private Vector3 start;

	private Vector3 way;

	private Vector3 apex;

	private Vector3 last;

	private Transform spin;

	private float backFrom = -1f;

	private Vector3 turnedAt;

	private Transform hand;

	private Vector3 spinAxis = Vector3.right;

	private float angle;

	private static GillaPickaxe sounds;

	private static GillaGoreAssets gore;

	private const int Solid = -5893;

	private const float WallRadius = 0.25f;

	private readonly HashSet<NetworkApe> hit = new HashSet<NetworkApe>();

	private readonly HashSet<GillaDummy> hitDummies = new HashSet<GillaDummy>();

	private readonly Dictionary<SkinnedMeshRenderer, Mesh> swapped = new Dictionary<SkinnedMeshRenderer, Mesh>();

	// Yours is out (or you've only just thrown it).
	public static bool Busy
	{
		get
		{
			foreach (KeyValuePair<MonsterAvatar, MonsterPickThrow> kv in flying)
			{
				if (kv.Value != null && kv.Value.mine)
				{
					return true;
				}
			}
			return false;
		}
	}

	// Every frame you play the Pickaxe: the right trigger pulled throws it (once ready), and so does the
	// right grip let go mid-swing.
	public static void Tick(MonsterAvatar worn, Transform head)
	{
		float pull = Trigger();
		bool pressed = pull > TriggerAt && !triggerWas;
		triggerWas = pull > TriggerAt * 0.7f ? (triggerWas || pull > TriggerAt) : false;
		Vector3 flungWay;
		bool flung = LetGoMidSwing(head, out flungWay);
		if ((!pressed && !flung) || worn == null || head == null || Busy || Time.time < readyAt)
		{
			return;
		}
		GillaPickaxe pick = MonsterPick.Yours;
		if (pick != null && (pick.InSomething || pick.HoldsSomeone))
		{
			return;   // it's in someone: it's pulled out of them, not thrown
		}
		if (KillCam.Local != null && KillCam.Local.Busy)
		{
			return;
		}
		if (MonsterPlayer.Local != null && MonsterPlayer.Local.BitingNow)
		{
			return;   // the trigger's biting the head in its teeth
		}
		Transform h = HandOf(worn);
		if (h == null)
		{
			return;
		}
		Vector3 from = h.TransformPoint(Middle);
		// pulled: the way your head faces; let go mid-swing: between the swing's way and that
		Vector3 aim = flung ? flungWay : head.forward;
		if (aim.sqrMagnitude < 1e-6f)
		{
			return;
		}
		aim.Normalize();
		readyAt = Time.time + Out + Back + Cooldown;
		Show(NetworkApe.Local, worn, from, aim, true);
		if (pick != null)
		{
			pick.Thrown(from, aim);
		}
		XRNode node = XRNode.RightHand;
		InputDevice d = InputDevices.GetDeviceAtXRNode(node);
		if (d.isValid)
		{
			d.SendHapticImpulse(0, 0.7f, 0.12f);
		}
	}

	// A throw from that monster (worn: its body here), from there, that way. mine: your own.
	public static void Show(NetworkApe by, MonsterAvatar worn, Vector3 from, Vector3 way, bool mine = false)
	{
		if (worn == null || way.sqrMagnitude < 1e-6f)
		{
			return;
		}
		MonsterPickThrow was;
		if (flying.TryGetValue(worn, out was) && was != null)
		{
			was.Done();
		}
		if (pickMesh == null)
		{
			pickMesh = Resources.Load<Mesh>("monsterpickthrow/Monster_Pickaxe_Pick");
		}
		if (sounds == null)
		{
			GillaSpawnables sp = GillaSpawnables.Get();
			if (sp != null && sp.monsterPick != null) sounds = sp.monsterPick.GetComponent<GillaPickaxe>();
		}
		if (gore == null)
		{
			gore = Resources.Load<GillaGoreAssets>("GillaGore");
		}
		GameObject go = new GameObject("MonsterPickThrow");
		MonsterPickThrow p = go.AddComponent<MonsterPickThrow>();
		p.avatar = worn;
		p.mine = mine;
		p.hand = HandOf(worn);
		p.scale = p.hand != null ? Mathf.Abs(p.hand.lossyScale.x) : Mathf.Max(worn.transform.lossyScale.x, 0.1f);
		p.start = from;
		p.way = way.normalized;
		p.last = from;
		float reach = Speed * Out * Mathf.Clamp(worn.sizeBy, 0.5f, 2f);
		p.apex = from + p.way * reach;
		Vector3 right = Vector3.Cross(Vector3.up, p.way);
		p.spinAxis = right.sqrMagnitude > 1e-4f ? right.normalized : Vector3.right;
		if (by != null && by.head != null && (by.head.position - from).sqrMagnitude > 25f)
		{
			p.start = by.head.position;
		}
		flying[worn] = p;
		p.HidePick(true);
		p.Streak(p.MakeModel(worn));
		if (sounds != null)
		{
			Sfx.Play(sounds.slideSounds, from, 0.9f * sounds.loudness, 0.7f, 0.8f);
		}
	}

	// The pick that flies: its mesh with the monster's own look, spinning about its balance.
	private Transform MakeModel(MonsterAvatar worn)
	{
		GameObject m = new GameObject("Pick");
		m.transform.SetParent(transform, false);
		m.layer = worn.gameObject.layer;
		MeshFilter mf = m.AddComponent<MeshFilter>();
		mf.sharedMesh = pickMesh;
		MeshRenderer mr = m.AddComponent<MeshRenderer>();
		SkinnedMeshRenderer body = worn.GetComponentInChildren<SkinnedMeshRenderer>(true);
		if (body != null)
		{
			mr.sharedMaterials = body.sharedMaterials;
			m.layer = body.gameObject.layer;
		}
		mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
		spin = m.transform;
		spin.localScale = Vector3.one * scale;
		Place(start, 0f);
		return spin;
	}

	// A streak behind its head as it spins.
	private void Streak(Transform model)
	{
		if (model == null)
		{
			return;
		}
		GameObject s = new GameObject("Streak");
		s.transform.SetParent(model, false);
		s.transform.localPosition = new Vector3(0f, 0.43f, 0.43f);
		s.layer = model.gameObject.layer;
		TrailRenderer tr = s.AddComponent<TrailRenderer>();
		tr.time = 0.12f;
		tr.minVertexDistance = 0.03f;
		tr.startWidth = 0.05f * scale;
		tr.endWidth = 0f;
		tr.startColor = new Color(1f, 1f, 1f, 0.35f);
		tr.endColor = new Color(1f, 1f, 1f, 0f);
		tr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
		tr.receiveShadows = false;
		// the plain particle material (loaded once, never a stripped shader: never pink)
		Material m = GillaParticleMaterial.Get();
		if (m != null)
		{
			tr.sharedMaterial = m;
		}
	}

	private void Place(Vector3 at, float degrees)
	{
		if (spin == null)
		{
			return;
		}
		Quaternion face = Quaternion.LookRotation(Vector3.Cross(spinAxis, Vector3.up).sqrMagnitude > 1e-4f ? Vector3.Cross(spinAxis, Vector3.up).normalized : way, Vector3.up);
		Quaternion turn = Quaternion.AngleAxis(degrees, spinAxis) * face;
		spin.SetPositionAndRotation(at - turn * (Middle * scale), turn);
	}

	private void LateUpdate()
	{
		if (avatar == null)
		{
			Done();
			return;
		}
		float dt = Time.deltaTime;
		if (dt <= 0f)
		{
			return;
		}
		t += dt;
		angle += SpinDegrees * dt;
		Vector3 home = hand != null ? hand.TransformPoint(Middle) : avatar.transform.position + Vector3.up;
		Vector3 at;
		if (backFrom < 0f && t < Out)
		{
			// out: fast, easing as it nears its furthest
			float k = t / Out;
			float e = 1f - (1f - k) * (1f - k);
			at = Vector3.LerpUnclamped(start, apex, e);
			RaycastHit wall;
			Vector3 d = at - last;
			float len = d.magnitude;
			if (len > 1e-4f && Physics.SphereCast(last, WallRadius * Mathf.Min(scale * 1.4f, 1f), d / len, out wall, len, Solid, QueryTriggerInteraction.Ignore))
			{
				at = wall.point + wall.normal * WallRadius * 0.5f;
				Clank(wall);
				backFrom = t;
				turnedAt = at;
			}
		}
		else
		{
			if (backFrom < 0f)
			{
				backFrom = Out;
				turnedAt = last;
			}
			float k = Mathf.Clamp01((t - backFrom) / Back);
			float e = k * k * (3f - 2f * k);
			at = Vector3.Lerp(turnedAt, home, e);
			if (k >= 1f || (at - home).sqrMagnitude < 0.04f && k > 0.3f)
			{
				Hits(last, home);
				Done();
				return;
			}
		}
		Hits(last, at);
		Place(at, angle);
		last = at;
		HidePick(true);
	}

	// It's hit a wall: a clank and sparks, and back it comes.
	private void Clank(RaycastHit wall)
	{
		byte stuff = GillaPickaxe.StuffOf(wall.collider);
		if (sounds != null)
		{
			AudioClip[] clips = stuff == GillaPickaxe.Metal ? sounds.metalSounds : sounds.stoneSounds;
			Sfx.Play(clips, wall.point, 1f * sounds.loudness + 0.3f, 0.9f, 1.05f);
		}
		if (stuff != GillaPickaxe.Soft)
		{
			GillaPickaxe.Sparks(wall.point, wall.normal, 14, 1f);
		}
		if (mine)
		{
			InputDevice d = InputDevices.GetDeviceAtXRNode(XRNode.RightHand);
			if (d.isValid) d.SendHapticImpulse(0, 0.4f, 0.06f);
		}
	}

	// What it went through between from and to: you (on your own headset), and the thrower's dummies.
	private void Hits(Vector3 from, Vector3 to)
	{
		float reach = HitRadius * Mathf.Clamp(scale / 0.7f, 0.5f, 2f);
		NetworkApe me = NetworkApe.Local;
		if (!mine && me != null && !me.IsMonster && me.head != null && !hit.Contains(me) && me.tearing != null)
		{
			KillCam cam = KillCam.Local;
			if (cam == null || !cam.Busy)
			{
				GoreSection s;
				Vector3 p;
				float size = Mathf.Max(me.SizeNow, 0.3f);
				if (Struck(from, to, me.head.position, size, reach, out s, out p) && Clear(Vector3.Lerp(from, to, 0.5f), p))
				{
					hit.Add(me);
					// the part it went through, from your body's shapes when they say (else by where it passed)
					GillaWounds w = GillaWounds.On(me.tearing);
					GoreSection ws;
					Vector3 wp;
					if (w != null && Better(w, from, to, reach, out ws, out wp))
					{
						s = ws;
						p = wp;
					}
					// cut along the spin's plane, through where it went in: sent in your body's own space (what
					// RPC_SawThrough takes since the gore overhaul), so every copy of you is cut in the same place
					GillaRip.Along a = Cut(me.tearing, s, p);
					me.RPC_SawThrough((byte)s, a.n, a.off);
					Bleed(p, way);
				}
			}
		}
		if (!mine)
		{
			return;
		}
		foreach (GillaDummy d in GillaDummy.All)
		{
			if (d == null || !d.Alive || d.tearing == null || hitDummies.Contains(d)) continue;
			if (Away(from, to, d.Middle) > reach + 1.2f) continue;
			GillaWounds w = GillaWounds.On(d.tearing);
			GoreSection s;
			Vector3 p;
			if (w == null || !Better(w, from, to, reach, out s, out p) || !Clear(Vector3.Lerp(from, to, 0.5f), p)) continue;
			hitDummies.Add(d);
			GillaRip.Along along = Cut(d.tearing, s, p);
			GillaMonsterKills.Struck(d);
			d.SawThrough(s, along);
			Bleed(p, way);
		}
	}

	// The nearest of the body's parts to the pick's path, within reach of it (from the wounds' shapes).
	private static bool Better(GillaWounds w, Vector3 from, Vector3 to, float reach, out GoreSection section, out Vector3 at)
	{
		section = GoreSection.Torso;
		at = Vector3.zero;
		Vector3 seg = to - from;
		float len = seg.magnitude;
		int steps = Mathf.Clamp(Mathf.CeilToInt(len / 0.08f), 1, 64);
		float best = float.MaxValue;
		bool any = false;
		for (int i = 0; i <= steps; i++)
		{
			Vector3 p = Vector3.Lerp(from, to, (float)i / steps);
			GoreSection s;
			Vector3 world;
			Vector3 body;
			Vector3 normal;
			float inside;
			// a part that's off is still hit where its stump's left
			if (!w.Surface(p, reach, out s, out world, out body, out normal, out inside) || (w.Gone(s) && !w.StumpLeft(s)))
			{
				continue;
			}
			float d = inside > 0f ? -inside : (world - p).magnitude;
			if (d < best && d <= reach)
			{
				best = d;
				section = s;
				at = inside > 0f ? p : world;
				any = true;
			}
		}
		return any;
	}

	// Whether the pick's path came within reach of a body whose head is at headAt (size: theirs), and
	// where: the part nearest it (from their wounds' shapes), or by where on them it passed.
	private static bool Struck(Vector3 from, Vector3 to, Vector3 headAt, float size, float reach, out GoreSection section, out Vector3 at)
	{
		section = GoreSection.Torso;
		at = headAt;
		Vector3 middle = headAt + Vector3.down * 0.35f * size;
		float away = Away(from, to, middle);
		if (away > reach + 0.6f * size)
		{
			return false;
		}
		Vector3 seg = to - from;
		float t = seg.sqrMagnitude > 1e-8f ? Mathf.Clamp01(Vector3.Dot(middle - from, seg) / seg.sqrMagnitude) : 0f;
		Vector3 on = from + seg * t;
		float headAway = Away(from, to, headAt);
		if (headAway < 0.15f * size + reach * 0.5f)
		{
			section = GoreSection.Head;
			at = headAt;
			return true;
		}
		float side = Vector3.Dot(on - middle, Vector3.Cross(Vector3.up, seg.sqrMagnitude > 1e-8f ? seg.normalized : Vector3.forward));
		float below = Vector3.Dot(middle - on, Vector3.up);
		if (below > 0.2f * size)
		{
			section = side < 0f ? GoreSection.LegL : GoreSection.LegR;
		}
		else if (Mathf.Abs(side) > 0.18f * size)
		{
			section = side < 0f ? GoreSection.ArmL : GoreSection.ArmR;
		}
		else
		{
			section = GoreSection.Torso;
		}
		at = on;
		return true;
	}

	// The plane it cuts along on that body: its spin's plane, through where it went in, in the body's
	// own space (as a dummy's saw cuts are).
	private GillaRip.Along Cut(Dismemberment body, GoreSection section, Vector3 at)
	{
		Vector3 n = spinAxis;
		GillaWounds w = body != null ? GillaWounds.On(body) : null;
		if (w == null)
		{
			return GillaRip.Along.Across(n, Vector3.Dot(n, at));
		}
		string bone = w.SawBone(section, at);
		Vector3 nb = w.BodyWay(bone, n);
		if (nb.sqrMagnitude < 1e-8f)
		{
			return GillaRip.Along.Across(n, Vector3.Dot(n, at));
		}
		nb.Normalize();
		Vector3 pb = w.BodyPoint(bone, at);
		return GillaRip.Along.Across(nb, Vector3.Dot(nb, pb));
	}

	// Nothing solid between the pick and the part.
	private static bool Clear(Vector3 pick, Vector3 part)
	{
		Vector3 d = part - pick;
		float len = d.magnitude;
		if (len < 0.05f)
		{
			return true;
		}
		return !Physics.Raycast(pick, d / len, len - 0.05f, Solid, QueryTriggerInteraction.Ignore);
	}

	// How far p is from the segment a-b.
	private static float Away(Vector3 a, Vector3 b, Vector3 p)
	{
		Vector3 ab = b - a;
		float t = ab.sqrMagnitude > 1e-8f ? Mathf.Clamp01(Vector3.Dot(p - a, ab) / ab.sqrMagnitude) : 0f;
		return (a + ab * t - p).magnitude;
	}

	private void Bleed(Vector3 at, Vector3 going)
	{
		if (gore != null && gore.spray != null)
		{
			Blood.Burst(at, (going + Vector3.up * 0.3f).normalized, gore.spray, 0.12f);
		}
		if (sounds != null)
		{
			Sfx.Play(sounds.stabSounds, at, 0.9f * sounds.loudness + 0.2f, 0.85f, 1f);
		}
	}

	// The model's pick out of its hand while it flies (its meshes for the ones without), and back.
	private void HidePick(bool hide)
	{
		if (avatar == null)
		{
			return;
		}
		if (!hide)
		{
			foreach (KeyValuePair<SkinnedMeshRenderer, Mesh> kv in swapped)
			{
				if (kv.Key != null && kv.Value != null)
				{
					kv.Key.sharedMesh = kv.Value;
				}
			}
			swapped.Clear();
			return;
		}
		foreach (SkinnedMeshRenderer smr in avatar.GetComponentsInChildren<SkinnedMeshRenderer>(true))
		{
			Mesh now = smr.sharedMesh;
			if (now == null || swapped.ContainsKey(smr))
			{
				continue;
			}
			Mesh without = NoPickOf(now);
			if (without == null || without == now)
			{
				continue;
			}
			swapped[smr] = now;
			smr.sharedMesh = without;
		}
	}

	// The mesh without the pick for one with it (by its name: the first-person one or the whole), when
	// it has the same vertices.
	private static Mesh NoPickOf(Mesh with)
	{
		Mesh found;
		if (noPick.TryGetValue(with, out found))
		{
			return found;
		}
		found = null;
		string n = with.name;
		if (n.StartsWith("Monster_Pickaxe") && !n.EndsWith("_NoPick") && !n.EndsWith("_Pick"))
		{
			string path = n.Contains("FirstPerson") ? "monsterpickthrow/Monster_Pickaxe_FirstPerson_NoPick" : "monsterpickthrow/Monster_Pickaxe_NoPick";
			Mesh m = Resources.Load<Mesh>(path);
			if (m != null && m.vertexCount == with.vertexCount)
			{
				found = m;
			}
		}
		noPick[with] = found;
		return found;
	}

	// Its hand bone (hand_R) on that body.
	private static Transform HandOf(MonsterAvatar worn)
	{
		if (worn == null)
		{
			return null;
		}
		foreach (Transform t in worn.GetComponentsInChildren<Transform>(true))
		{
			if (t.name == "hand_R")
			{
				return t;
			}
		}
		return null;
	}

	private void Done()
	{
		HidePick(false);
		MonsterPickThrow now;
		if (avatar != null && flying.TryGetValue(avatar, out now) && now == this)
		{
			flying.Remove(avatar);
		}
		if (sounds != null && avatar != null && hand != null)
		{
			Sfx.Play(sounds.pullSounds, hand.position, 0.5f * sounds.loudness, 1.1f, 1.2f);
		}
		avatar = null;
		Destroy(gameObject);
	}

	private void OnDestroy()
	{
		HidePick(false);
		if (avatar != null)
		{
			MonsterPickThrow now;
			if (flying.TryGetValue(avatar, out now) && now == this)
			{
				flying.Remove(avatar);
			}
		}
	}

	// Every pick in the air gone (you've stopped being a monster, or left the room).
	public static void Forget()
	{
		List<MonsterPickThrow> all = new List<MonsterPickThrow>(flying.Values);
		flying.Clear();
		foreach (MonsterPickThrow p in all)
		{
			if (p != null)
			{
				p.HidePick(false);
				Destroy(p.gameObject);
			}
		}
		triggerWas = false;
		gripWas = false;
		handBusyWas = true;
	}

	[RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
	private static void ForgetAll()
	{
		flying.Clear();
		noPick.Clear();
		pickMesh = null;
		sounds = null;
		gore = null;
		readyAt = 0f;
		triggerWas = false;
		gripWas = false;
		handBusyWas = true;
		TestTrigger = null;
		TestGrip = null;
	}

	// The right grip just let go while the arm's swinging hard: a throw, and which way (between the
	// swing's way and where you look). Not when the pick's hand had something else this frame or the
	// last (what it held is let go of first, in MonsterPlayer's Hands: that's its throw, not the pick's).
	private static bool LetGoMidSwing(Transform head, out Vector3 way)
	{
		way = Vector3.zero;
		float g = Grip();
		bool grip = gripWas ? g > GripOffAt : g > GripAt;
		bool letGo = gripWas && !grip;
		gripWas = grip;
		MonsterPlayer m = MonsterPlayer.Local;
		bool busy = HandBusy(m);
		bool busyWas = handBusyWas;
		handBusyWas = busy;
		if (!letGo || busy || busyWas || m == null || head == null)
		{
			return false;
		}
		Vector3 swing = m.PickArmSwing;
		float least = ThrowSwing * Mathf.Max(m.transform.localScale.x, 0.3f);
		if (swing.sqrMagnitude < least * least)
		{
			return false;
		}
		Vector3 look = head.forward;
		way = swing.normalized * SwingAims + look * (1f - SwingAims);
		if (way.sqrMagnitude < 0.04f)
		{
			way = look;
		}
		return true;
	}

	// The pick's hand has more than the pick: someone, a dummy, a body or a slab held in it, a thing
	// in it, the pick in a wall holding you up; or the pick's in someone.
	private static bool HandBusy(MonsterPlayer m)
	{
		if (m == null || MonsterPlayer.Carrying(1) || m.PickOnWall)
		{
			return true;
		}
		GillaPickaxe p = MonsterPick.Yours;
		GillaItem other = GillaHands.Holding(1);
		if (other != null && (p == null || other != p.item))
		{
			return true;
		}
		return p != null && (p.InSomething || p.HoldsSomeone);
	}

	// The right grip, 0 to 1 (the test's when it's set).
	private static float Grip()
	{
		if (TestGrip.HasValue)
		{
			return TestGrip.Value;
		}
		InputDevice d = InputDevices.GetDeviceAtXRNode(XRNode.RightHand);
		float v;
		if (d.isValid && d.TryGetFeatureValue(CommonUsages.grip, out v))
		{
			return v;
		}
		return 0f;
	}

	// The right trigger, 0 to 1 (the test's when it's set).
	private static float Trigger()
	{
		if (TestTrigger.HasValue)
		{
			return TestTrigger.Value;
		}
		InputDevice d = InputDevices.GetDeviceAtXRNode(XRNode.RightHand);
		float v;
		if (d.isValid && d.TryGetFeatureValue(CommonUsages.trigger, out v))
		{
			return v;
		}
		return 0f;
	}
}
