// ORIGINAL PROJECT ATTRIBUTION
// Project made by Tdiz (https://github.com/Tdiz-1). This notice must not be removed.
// Please preserve the original developer credits and attribution.
// This project contains substantial restoration, development,
// optimization, and implementation work by the credited developer.
// Future modifications and contributions should retain existing
// attribution and acknowledge the original work.

// RECOVERED: rebuilt from the decompiled shipped build (Cpp2IL ISIL + ARM64 of GillaSandboxTank and its lambdas); fields and signatures from the build export.
// The sandbox room's shark tank. Its button drops the plank (a trapdoor over the water): it swings down
// (opens), wobbles (holds), swings back (closes), throwing whatever stood on it into the tank. When idle the
// plank is a diving board: it sags under whoever stands on it, carries you as it bends, and springs you up
// and out when you step off its end. Mako, the shark, cruises an oval round the tank (in step on every
// headset by the network clock); whatever is in the water splashes once and becomes prey; the leading
// headset chases the nearest, bites it (Say to everyone, id: kind | who << 3), then eats a while.
using System.Collections.Generic;
using System.Linq;
using GorillaLocomotion;
using UnityEngine;

public class GillaSandboxTank : GillaSandboxMachine
{
	public Transform plank;

	public Transform deep;

	public Transform mako;

	public Vector3 plankAxis = Vector3.forward;

	public Quaternion makoTurn = Quaternion.identity;

	public Animator makoAnim;

	public AudioClip[] dropSounds = new AudioClip[0];

	public AudioClip[] shutSounds = new AudioClip[0];

	public AudioClip[] splashSounds = new AudioClip[0];

	public AudioClip[] biteSounds = new AudioClip[0];

	public AudioClip[] growlSounds = new AudioClip[0];

	public AudioClip[] boardSounds = new AudioClip[0];

	public float opens = 0.3f;

	public float holds;

	public float closes;

	public float drops;

	public float cruise = 0.45f;

	public float lunge;

	public float biteReach;

	public float eats;

	public float springUp = 5.5f;

	public float springOn;

	public float bends;

	public float sags;

	private static readonly int SpeedId = Animator.StringToHash("Speed");

	private static readonly int PaceId = Animator.StringToHash("Pace");

	private static readonly int KillId = Animator.StringToHash("Kill");

	private Quaternion plankRest;

	private bool shut;

	private bool ready;

	private Vector3 centre;

	// the water's two flat half-axes (long and short)
	private Vector3 along;

	private Vector3 across;

	private Vector3 swimAt;

	private Vector3 facing = Vector3.forward;

	private Vector3 preyAt;

	private float top;

	private float floor;

	private float round;

	private float eatenAt = -99f;

	private float heardAt;

	private float toldAt = -99f;

	private Vector3 heardSwim;

	private Object prey;

	private HashSet<Object> wet = new HashSet<Object>();

	private HashSet<Object> wasWet = new HashSet<Object>();

	private readonly List<Rigidbody> bodies = new List<Rigidbody>();

	private readonly HashSet<Object> bitten = new HashSet<Object>();

	private readonly HashSet<int> eaten = new HashSet<int>();

	private Vector3 hinge;

	private Vector3 tipWay;

	private Vector3 sideWay;

	private float boardLong;

	private float boardTop;

	private float flex;

	private float flexSpeed;

	private float boardAlong;

	private float boardSince;

	private bool board;

	private bool onBoard;

	private Rigidbody yourBody;

	private Collider plankShape;

	// what of you holds the plank: left hand, right hand, body
	private readonly bool[] onPlank = new bool[3];

	private readonly Vector3[] plankAt = new Vector3[3];

	private readonly Vector3[] plankIn = new Vector3[3];

	private static readonly Collider[] touching = new Collider[16];

	public override byte Code => 7;

	private static int Me => Online && NetworkApe.Local != null ? NetworkApe.Local.ownerRef.PlayerId : 0;

	private void Awake()
	{
		if (plank != null)
		{
			plankRest = plank.localRotation;
			plankShape = plank.GetComponent<Collider>();
			Renderer r = plank.GetComponent<Renderer>();
			if (r != null)
			{
				// the board: from the hinge (the plank's pivot) out to its tip, twice the way to its middle
				hinge = plank.position;
				Bounds b = r.bounds;
				Vector3 out1 = Vector3.ProjectOnPlane(b.center - hinge, Vector3.up);
				float half = out1.magnitude;
				boardLong = half + half;
				if (boardLong > 0.3f)
				{
					tipWay = half > 1e-05f ? out1 / half : Vector3.zero;
					sideWay = Vector3.Cross(Vector3.up, tipWay);
					boardTop = b.center.y + b.extents.y;
					board = true;
				}
			}
		}
		if (deep == null) return;
		MeshFilter mf = deep.GetComponent<MeshFilter>();
		Renderer water = deep.GetComponent<Renderer>();
		if (mf == null || mf.sharedMesh == null || water == null) return;
		// The build reads GillaOwnBounds.Of(mf): the water's own part of its mesh. The ripped Deep uses a static-batch
		// "Combined Mesh" (hundreds of metres of the map, already in world space), so its whole bounds would make the
		// entire area water and send Mako across the map; the part of it nearest the tank is the real water.
		Vector3[] axes;
		Bounds wb;
		if (BatchedPart(mf.sharedMesh, deep.position, out wb))
		{
			axes = new[] { new Vector3(wb.extents.x, 0f, 0f), new Vector3(0f, wb.extents.y, 0f), new Vector3(0f, 0f, wb.extents.z) };
		}
		else
		{
			Bounds own = mf.sharedMesh.bounds;
			axes = new[]
			{
				deep.TransformVector(new Vector3(own.extents.x, 0f, 0f)),
				deep.TransformVector(new Vector3(0f, own.extents.y, 0f)),
				deep.TransformVector(new Vector3(0f, 0f, own.extents.z)),
			};
			wb = water.bounds;
		}
		// the two flattest axes, longest first
		Vector3[] flat = axes.OrderBy(a => Mathf.Abs(a.y)).Take(2).OrderByDescending(a => a.magnitude).ToArray();
		along = Vector3.ProjectOnPlane(flat[0], Vector3.up);
		across = Vector3.ProjectOnPlane(flat[1], Vector3.up);
		centre = wb.center;
		top = wb.center.y + wb.extents.y;
		floor = wb.center.y - wb.extents.y;
		swimAt = Path(0f);
		facing = Way(0f);
		ready = true;
	}

	// A static-batch combined mesh (vertices in world space, many parts): the bounds of its part nearest near.
	private static bool BatchedPart(Mesh mesh, Vector3 near, out Bounds part)
	{
		part = default(Bounds);
		if (mesh == null || mesh.subMeshCount < 2 || !mesh.name.StartsWith("Combined Mesh")) return false;
		float best = float.MaxValue;
		for (int i = 0; i < mesh.subMeshCount; i++)
		{
			Bounds b = mesh.GetSubMesh(i).bounds;
			float d = (b.center - near).sqrMagnitude;
			if (d < best)
			{
				best = d;
				part = b;
			}
		}
		return best < 400f;   // within 20 m of the tank
	}

	protected override void Begin()
	{
		shut = false;
		flex = 0f;
		onBoard = false;
		if (plank == null) return;
		Sfx.Play(dropSounds, plank.position, 1f, 0.95f, 1.05f);
		Renderer r = plank.GetComponent<Renderer>();
		if (r == null) return;
		// what stands on the plank (its bounds, a little wider) drops, nudged out toward the water's middle
		Bounds box = r.bounds;
		Vector3 min = box.min - new Vector3(0.25f, 0f, 0.25f);
		Vector3 max = box.max + new Vector3(0.25f, 0f, 0.25f);
		box.SetMinMax(min, max);
		Vector3 way = Vector3.ProjectOnPlane(centre - plank.position, Vector3.up);
		float wl = way.magnitude;
		way = wl > 1e-05f ? way / wl : Vector3.zero;
		foreach (GillaDummy d in GillaDummy.All.ToArray())
		{
			if (d == null || !d.Mine || !d.Alive || !d.Standing) continue;
			if (!box.Contains(d.transform.position)) continue;
			d.Blasted(way * 0.6f + Vector3.down * 1.5f, 0);
		}
		ThrowProps((at, s) => box.Contains(at), at => Vector3.down + way * 0.4f, false, 1f);
		ThrowBodies((at, s) => box.Contains(at), at => Vector3.down * 1.5f + way * 0.4f, 1f);
	}

	protected override bool Run(float dt)
	{
		float angle;
		if (T < opens)
		{
			float k = T / opens;
			angle = k * (k * drops);
		}
		else if (T < opens + holds)
		{
			float s = T - opens;
			angle = drops + Mathf.Exp(s * -6f) * Mathf.Sin(s * 20f) * 4f;
		}
		else
		{
			angle = drops * (1f - Ease((T - opens - holds) / closes));
		}
		if (plank != null)
		{
			plank.localRotation = plankRest * Quaternion.AngleAxis(angle, plankAxis);
		}
		float total = opens + holds + closes;
		if (!shut && T >= total - 0.05f)
		{
			shut = true;
			if (plank != null) Sfx.Play(shutSounds, plank.position, 0.9f, 0.95f, 1.05f);
		}
		return T < total;
	}

	protected override void Park()
	{
		shut = false;
		if (plank != null) plank.localRotation = plankRest;
	}

	private void LateUpdate()
	{
		if (!Application.isPlaying || !ready) return;
		float dt = Time.deltaTime;
		Wet(dt);
		Swim(dt);
		if (!board || Busy) return;
		Board(dt);
	}

	// Over the board (a little in from its ends and sides, within below/above its top): how far along it, 0..1.
	private bool OnBoard(Vector3 p, float below, float above, out float along)
	{
		Vector3 d = p - hinge;
		along = Vector3.Dot(d, tipWay) / boardLong;
		if (along <= 0.04f || along >= 1.06f) return false;
		if (Mathf.Abs(Vector3.Dot(d, sideWay)) >= 0.42f) return false;
		float over = p.y - boardTop;
		return over > -below && over < above;
	}

	// The diving board: it sags under whoever stands on it, carries you, and springs you off its end.
	private void Board(float dt)
	{
		Player gt = Player.Instance;
		KillCam kc = KillCam.Local;
		bool grip = Gripping(gt, kc);
		bool on = false;
		float yours = 0f;
		if (gt != null && (kc == null || !kc.Busy))
		{
			float a;
			if (!gt.leftHandDisabled && gt.leftHandFollower != null && OnBoard(gt.leftHandFollower.position, 0.15f, 0.25f, out a))
			{
				on = true;
				yours = Mathf.Max(a, 0f);
			}
			if (!gt.rightHandDisabled && gt.rightHandFollower != null && OnBoard(gt.rightHandFollower.position, 0.15f, 0.25f, out a))
			{
				on = true;
				yours = Mathf.Max(yours, a);
			}
			CapsuleCollider body = gt.bodyCollider;
			if (body != null)
			{
				Vector3 c = body.transform.TransformPoint(body.center);
				Vector3 feet = c - body.transform.up * (body.height * 0.5f * body.transform.lossyScale.y);
				if (OnBoard(feet, 0.2f, 0.3f, out a))
				{
					on = true;
					yours = Mathf.Max(yours, a);
				}
			}
		}
		float theirs = 0f;
		foreach (NetworkApe ape in NetworkApe.All)
		{
			if (ape == null || ape.IsLocal) continue;
			float a;
			if (ape.leftHand != null && OnBoard(ape.leftHand.position, 0.15f, 0.2f, out a)) theirs = Mathf.Max(theirs, a);
			if (ape.rightHand != null && OnBoard(ape.rightHand.position, 0.15f, 0.2f, out a)) theirs = Mathf.Max(theirs, a);
		}
		if (on)
		{
			boardAlong = yours;
			boardSince += dt;
		}
		else if (onBoard)
		{
			// stepping off: off the end, rising, it springs you
			if (yourBody == null && gt != null) yourBody = gt.GetComponent<Rigidbody>();
			if (yourBody != null && !yourBody.isKinematic && yourBody.linearVelocity.y > 0.8f && boardSince > 0.12f)
			{
				float k = Mathf.Clamp01(boardAlong);
				Vector3 v = yourBody.linearVelocity;
				v.y += springUp * k;
				v += tipWay * (springOn * k);
				yourBody.linearVelocity = v;
				flexSpeed += k * (bends * -14f);
				Vector3 at = hinge + tipWay * (k * boardLong);
				Sfx.Play(boardSounds, at, 0.9f, 0.8f, 0.9f);
				Rumble(at, 0.4f, 0.12f);
			}
			boardSince = 0f;
		}
		onBoard = on;
		float load = Mathf.Max(yours, theirs);
		float bend = load > 0f ? sags + load * ((bends - sags) * 0.5f) : 0f;
		flexSpeed = (flexSpeed + (bend - flex) * 160f * dt) * Mathf.Exp(dt * -7f);
		flex = Mathf.Clamp(flex + flexSpeed * dt, -bends, bends * 1.6f);
		if (plank != null)
		{
			plank.localRotation = plankRest * Quaternion.AngleAxis(flex, plankAxis);
		}
		if (grip)
		{
			Physics.SyncTransforms();
			RideBoard(gt);
		}
	}

	// Which of your hands and body are on the plank (and where, on it).
	private bool Gripping(Player gt, KillCam kc)
	{
		for (int i = 0; i < 3; i++) onPlank[i] = false;
		if (gt == null || plank == null || plankShape == null || !plankShape.enabled || gt.bodyCollider == null) return false;
		if (kc != null && kc.Busy) return false;
		bool any = false;
		for (int i = 0; i < 3; i++)
		{
			Vector3 p;
			if (i == 2)
			{
				CapsuleCollider body = gt.bodyCollider;
				Vector3 c = body.transform.TransformPoint(body.center);
				p = c + Vector3.down * (body.height * 0.5f * body.transform.lossyScale.y);
			}
			else
			{
				p = gt.HandAt(i == 1);
			}
			int n = Physics.OverlapSphereNonAlloc(p, gt.minimumRaycastDistance + 0.03f, touching, gt.locomotionEnabledLayers, QueryTriggerInteraction.Ignore);
			bool hit = false;
			for (int j = 0; j < n; j++)
			{
				if (touching[j] == plankShape)
				{
					hit = true;
					break;
				}
			}
			if (!hit) continue;
			onPlank[i] = true;
			plankAt[i] = p;
			plankIn[i] = plank.InverseTransformPoint(p);
			any = true;
		}
		return any;
	}

	// Moves you with the plank by however far the points you hold it by moved.
	private void RideBoard(Player gt)
	{
		Vector3 sum = Vector3.zero;
		int n = 0;
		for (int i = 0; i < 3; i++)
		{
			if (!onPlank[i]) continue;
			plankAt[i] = plank.TransformPoint(plankIn[i]) - plankAt[i];
			sum += plankAt[i];
			n++;
		}
		if (n == 0) return;
		Vector3 by = sum / n;
		if (by.sqrMagnitude > 1e-12f)
		{
			Carry(gt, by);
		}
		for (int i = 0; i < 2; i++)
		{
			if (!onPlank[i] || !gt.IsHandTouching(i == 0)) continue;
			Vector3 extra = plankAt[i] - by;
			gt.CarryHand(i == 1, extra);
		}
	}

	// Player.Carry(by): moves the rig and everything the locomotion remembers.
	private static void Carry(Player gt, Vector3 by)
	{
		gt.Carry(by);
	}

	// The shark's oval round the tank.
	private Vector3 Path(float a)
	{
		return centre + along * (Mathf.Cos(a) * 0.62f) + across * (Mathf.Sin(a) * 0.42f);
	}

	private Vector3 Way(float a)
	{
		Vector3 v = across * (Mathf.Cos(a) * 0.42f) - along * (Mathf.Sin(a) * 0.62f);
		if (v.sqrMagnitude <= 0.0001f) return Vector3.forward;
		return v.normalized;
	}

	// In the water (grown by r): between its floor and a little over its top, within its box.
	private bool Inside(Vector3 at, float r)
	{
		if (at.y <= floor - r) return false;
		if (at.y >= top + r * 0.5f) return false;
		Vector3 rel = at - centre;
		float al = along.magnitude;
		Vector3 an = al > 1e-05f ? along / al : Vector3.zero;
		if (Mathf.Abs(Vector3.Dot(rel, an)) >= al + r) return false;
		float cl = across.magnitude;
		Vector3 cn = cl > 1e-05f ? across / cl : Vector3.zero;
		return Mathf.Abs(Vector3.Dot(rel, cn)) < cl + r;
	}

	// A point kept within the shark's reach of the walls.
	private Vector3 Kept(Vector3 at)
	{
		Vector3 rel = Vector3.ProjectOnPlane(at - centre, Vector3.up);
		float al = along.magnitude;
		Vector3 an = al > 1e-05f ? along / al : Vector3.zero;
		float cl = across.magnitude;
		Vector3 cn = cl > 1e-05f ? across / cl : Vector3.zero;
		float a = Vector3.Dot(rel, an);
		float c = Vector3.Dot(rel, cn);
		float aLimit = Mathf.Max(al - 1.2f, 0f);
		float cLimit = Mathf.Max(cl - 0.7f, 0f);
		a = Mathf.Clamp(a, -aLimit, aLimit);
		c = Mathf.Clamp(c, -cLimit, cLimit);
		return centre + an * a + cn * c;
	}

	// Who is in the water: each splashes as it goes in; the nearest not yet eaten is the shark's prey.
	private void Wet(float dt)
	{
		HashSet<Object> was = wet;
		wet = wasWet;
		wasWet = was;
		wet.Clear();
		prey = null;
		float best = float.MaxValue;
		KillCam kc = KillCam.Local;
		if (kc != null && kc.head != null)
		{
			Vector3 mid = YourMiddle(kc);
			if (Inside(mid, 0.1f)) Note(kc, mid, 1f, ref best);
		}
		foreach (NetworkApe a in NetworkApe.All)
		{
			if (a == null || a.IsLocal || a.head == null) continue;
			Vector3 at = a.head.position + Vector3.down * 0.5f;
			if (Inside(at, 0.1f)) Note(a, at, 1f, ref best);
		}
		foreach (GillaDummy d in GillaDummy.All)
		{
			if (d == null || !d.Alive) continue;
			// RECOVERY: unsure — this reach and splash size are not resolved in the build; taken as the apes'.
			if (Inside(d.Middle, 0.1f)) Note(d, d.Middle, 1f, ref best);
		}
		foreach (GillaCorpse c in GillaCorpse.All)
		{
			if (c == null || !c.Has(0)) continue;
			Vector3 mid = c.MiddleNow;
			if (!Inside(mid, 0.1f)) continue;
			// RECOVERY: unsure — a body that falls in while the shark is still eating is never its prey.
			if (!wasWet.Contains(c) && Time.time - eatenAt < eats + 1f) bitten.Add(c);
			Note(c, mid, 1f, ref best);
			// bodies float slow in the water
			c.GetComponentsInChildren(bodies);
			foreach (Rigidbody rb in bodies)
			{
				Soak(rb, dt);
			}
		}
		foreach (GillaSandboxProp p in GillaSandboxProp.All)
		{
			if (p == null || p.Broken || p.item == null || p.item.Hand >= 0) continue;
			if (!Inside(p.Middle, 0.05f)) continue;
			Note(p, p.Middle, 0.5f, ref best);
			Soak(p.item.Body, dt);
		}
		// a dummy eaten earlier, standing again out of the water, can be eaten again
		foreach (GillaDummy d in GillaDummy.All)
		{
			if (d == null || !d.Alive || !d.Standing) continue;
			if (!eaten.Contains(d.BodyId)) continue;
			if (Inside(d.Middle, 0.5f)) continue;
			eaten.Remove(d.BodyId);
		}
	}

	private void Note(Object thing, Vector3 at, float big, ref float best)
	{
		wet.Add(thing);
		if (!wasWet.Contains(thing)) Splash(at, big);
		if (bitten.Contains(thing)) return;
		GillaDummy d = thing as GillaDummy;
		if (d != null && eaten.Contains(d.BodyId)) return;
		GillaCorpse c = thing as GillaCorpse;
		if (c != null && eaten.Contains(c.Id)) return;
		Vector3 off = at - swimAt;
		float far = off.x * off.x + off.z * off.z;
		if (far >= best) return;
		best = far;
		prey = thing;
		preyAt = at;
	}

	private void Splash(Vector3 at, float big)
	{
		at.y = top;
		Sfx.Play(splashSounds, at, big, 0.9f, 1.1f);
		GillaVoxelSplash.Emit(at, big);
		GillaWaterSim.Drop(at, big);
	}

	private static void Soak(Rigidbody rb, float dt)
	{
		if (rb == null || rb.isKinematic) return;
		rb.linearVelocity *= Mathf.Exp(dt * -2.2f);
	}

	private void Swim(float dt)
	{
		if (mako == null) return;
		bool leads = Leads;
		float slow = Mathf.Exp(dt * -6f);
		float speed = 1f;
		if (Time.time - eatenAt < eats)
		{
			// eating: it stays put
			// RECOVERY: unsure — the animator speed while eating is not resolved; kept at its cruising 1.
		}
		else if (leads && prey != null && Chase(dt, ref speed))
		{
		}
		else if (!leads && Time.time - heardAt < 0.6f)
		{
			// the leading headset's shark, as last heard
			Vector3 d = heardSwim - swimAt;
			d.y = 0f;
			float dist = d.magnitude;
			if (dist > 0.02f)
			{
				Vector3 dir = d / dist;
				swimAt += dir * Mathf.Min(lunge * dt, dist);
				facing = Vector3.Slerp(facing, dir, 1f - Mathf.Exp(dt * -10f));
				speed = 2f;
			}
		}
		else
		{
			// cruising its oval, by the network clock so every headset's shark is in the same place
			round = cruise * NetClock;
			Vector3 p = Path(round);
			Vector3 d = p - swimAt;
			d.y = 0f;
			float dist = d.magnitude;
			if (dist > 0.3f)
			{
				Vector3 dir = d / dist;
				swimAt += dir * Mathf.Min(2.2f * dt, dist);
				facing = Vector3.Slerp(facing, dir, 1f - slow);
				speed = 1.4f;
			}
			else
			{
				float k = Mathf.Clamp01(1f - slow);
				swimAt += (p - swimAt) * k;
				facing = Vector3.Slerp(facing, Way(round), k);
				speed = 1f;
			}
		}
		swimAt.y = floor;
		mako.position = swimAt;
		if (facing.sqrMagnitude > 0.01f)
		{
			mako.rotation = Quaternion.LookRotation(facing, Vector3.up) * makoTurn;
		}
		if (makoAnim != null)
		{
			float now = makoAnim.GetFloat(SpeedId);
			makoAnim.SetFloat(SpeedId, Mathf.MoveTowards(now, speed, dt * 4f));
			makoAnim.SetFloat(PaceId, 1f);
		}
	}

	// The leading headset's shark after its prey: bites it in reach, else lunges at it (and tells the others where it is).
	private bool Chase(float dt, ref float speed)
	{
		Vector3 target = Kept(preyAt);
		Vector3 d = target - swimAt;
		d.y = 0f;
		float dist = d.magnitude;
		if (dist < biteReach)
		{
			if (dist > 0.05f) facing = d / dist;
			Chomp(prey, preyAt);
			return false;
		}
		Vector3 dir = d / dist;
		swimAt += dir * Mathf.Min(lunge * dt, dist);
		facing = Vector3.Slerp(facing, dir, 1f - Mathf.Exp(dt * -10f));
		speed = 2f;
		if (Time.time - toldAt >= 0.25f)
		{
			toldAt = Time.time;
			Say(Code, 0, swimAt);
		}
		return true;
	}

	private void Chomp(Object thing, Vector3 at)
	{
		eatenAt = Time.time;
		if (thing is GillaDummy || thing is GillaCorpse)
		{
			bitten.Add(thing);
		}
		GillaDummy d = thing as GillaDummy;
		if (d != null) eaten.Add(d.BodyId);
		Say(Code, Who(thing), at);
	}

	private static int PropId(GillaSandboxProp p)
	{
		if (p.Object != null && p.Object.Runner)
		{
			return (int)p.Object.Id.Raw;
		}
		// RECOVERY: unsure — the offline id is not resolved in the build.
		return p.GetInstanceID();
	}

	// kind (low 3 bits) and who (the rest): 0 you, 1 another ape, 2 a dummy, 3 a body, 4 a prop
	private static int Who(Object thing)
	{
		if (thing is KillCam) return Me << 3;
		NetworkApe a = thing as NetworkApe;
		if (a != null) return (a.ownerRef.PlayerId << 3) | 1;
		GillaDummy d = thing as GillaDummy;
		if (d != null) return (d.BodyId << 3) | 2;
		GillaCorpse c = thing as GillaCorpse;
		if (c != null) return (c.Id << 3) | 3;
		GillaSandboxProp p = thing as GillaSandboxProp;
		if (p != null) return (PropId(p) << 3) | 4;
		return 0;
	}

	// id 0: where the leading headset's shark is; anything else: a bite.
	// Note (as in the build): offline your own bite's id is also 0, so it is taken as a swim message (and ignored, having no sender).
	protected override void Hear(int id, Vector3 at, NetworkApe by)
	{
		if (!ready || mako == null) return;
		if (!Inside(at, 1f)) return;
		if (id != 0)
		{
			Bite(id & 7, (int)((uint)id >> 3), at);
			return;
		}
		if (by == null) return;
		heardSwim = at;
		heardAt = Time.time;
	}

	private void Bite(int kind, int who, Vector3 at)
	{
		Vector3 d = at - swimAt;
		d.y = 0f;
		float dist = d.magnitude;
		if (dist > 0.05f)
		{
			facing = d / dist;
			if (dist > biteReach)
			{
				// it's there, snapping
				Vector3 to = at - facing * (biteReach * 0.8f);
				swimAt = new Vector3(to.x, swimAt.y, to.z);
			}
		}
		eatenAt = Time.time;
		heardAt = -99f;
		if (makoAnim != null) makoAnim.SetTrigger(KillId);
		Sfx.Play(biteSounds, at, 1f, 0.9f, 1.1f);
		Sfx.Play(growlSounds, mako.position, 0.6f, 0.95f, 1.05f);
		Vector3 surface = new Vector3(at.x, top, at.z);
		GillaVoxelSplash.Emit(surface, 0.8f);
		GillaWaterSim.Drop(surface, 0.9f);
		// RECOVERY: unsure — the fling's random part is not fully resolved; taken as up 3 m/s plus a random 1 m/s.
		Vector3 fling = Vector3.up * 3f + Random.insideUnitSphere;
		if (kind == 2)
		{
			foreach (GillaDummy dd in GillaDummy.All.ToArray())
			{
				if (dd == null || dd.BodyId != who || !dd.Mine || !dd.Alive) continue;
				dd.Blasted(fling, NetworkApe.TornBit(Random.value < 0.5f ? ApePart.ArmL : ApePart.ArmR));
			}
			return;
		}
		if (kind == 4)
		{
			foreach (GillaSandboxProp p in GillaSandboxProp.All.ToArray())
			{
				if (p == null || PropId(p) != who) continue;
				if (p.item == null || !p.item.Mine) continue;
				// RECOVERY: unsure — the build both crushes the prop and flings its body; which applies when is not resolved.
				if (p.breaks)
				{
					p.Crushed();
				}
				else if (p.item.Body != null)
				{
					p.item.Body.isKinematic = false;
					p.item.Body.linearVelocity = fling;
				}
			}
			return;
		}
		if (kind == 0)
		{
			if (Me != who) return;
			KillCam kc = KillCam.Local;
			if (kc == null || kc.head == null) return;
			Vector3 mid = YourMiddle(kc);
			if (!Inside(mid, 0.4f)) return;
			Vector3 off = mid - at;
			if (off.magnitude > biteReach + 1.5f) return;
			if (MonsterPlayer.IsMonster)
			{
				kc.Shoved(off.normalized * 5f);
				return;
			}
			// RECOVERY: unsure — the build passes one of KillCam's own counts as hits; 1 here.
			kc.Blasted(fling, 1, false);
			return;
		}
		if (kind == 3)
		{
			GillaCorpse c = GillaCorpse.Find(who);
			if (c == null || !Inside(c.MiddleNow, 0.6f)) return;
			Fling(c, fling);
		}
	}
}
