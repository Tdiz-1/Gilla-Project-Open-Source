// ORIGINAL PROJECT ATTRIBUTION
// Project made by Tdiz (https://github.com/Tdiz-1). This notice must not be removed.
// Please preserve the original developer credits and attribution.
// This project contains substantial restoration, development,
// optimization, and implementation work by the credited developer.
// Future modifications and contributions should retain existing
// attribution and acknowledge the original work.

// Rebuilt from the decompiled build (round 3; the class had no project file).
// The owner's forklift (Gilla_Item_Forklift, an owner-only ride). The player who spawns it drives it:
// right trigger goes, left trigger brakes (and reverses), either stick steers, X honks. The player is
// carried by it (their own body moves; the forklift is drawn round them), it climbs steps, tilts on
// slopes, drifts, leaves skid marks, smashes doors, knocks apes, dummies, bodies and props over, and
// kills at speed. Everyone else sees its yaw, speed, steer and slide.
using System;
using System.Collections.Generic;
using Fusion;
using GorillaLocomotion;
using UnityEngine;
using UnityEngine.XR;
using Object = UnityEngine.Object;
using Random = UnityEngine.Random;

[DefaultExecutionOrder(500)]
public class GillaForklift : NetworkBehaviour, IPublicFacingInterface
{
	// RECOVERY: unsure — the field defaults are the prefab's values (Gilla_Item_Forklift); the build's ctor was not
	// read for them.
	public Transform model;
	public Transform steeringWheel;
	public Transform wheelFL;
	public Transform wheelFR;
	public Transform wheelRL;
	public Transform wheelRR;
	public TrailRenderer trailL;
	public TrailRenderer trailR;
	public AudioSource engine;
	public AudioSource skid;
	public AudioClip[] hornSounds;
	public AudioClip[] reverseSounds;
	public AudioClip[] crashSounds;
	public AudioClip[] hitSounds;
	public float topSpeed = 12f;
	public float reverseTop = 4f;
	public float accel = 7.5f;
	public float brake = 16f;
	public float reverseAccel = 5f;
	public float coast = 0.8f;
	public float turnSlow = 150f;
	public float turnFast = 80f;
	public float turnFull = 3f;
	public float steerRate = 5f;
	public float rearSteer = 25f;
	public float wheelTurn = 110f;
	public float grip = 10f;
	public float driftGrip = 2.2f;
	public float driftFrom = 6.5f;
	public float driftCarry = 0.35f;
	public float gripCarry = 0.92f;
	public float gravity = 12f;
	public float stepUp = 0.26f;
	public float snapDown = 0.28f;
	public float bounce = 0.25f;
	public float crashFrom = 3f;
	public float exitLaunch = 0.8f;
	public float nudgeBelow = 1.5f;
	public float flingFrom = 5.5f;
	public float killFrom = 10f;
	public float smashFrom = 6f;
	public float smashKeep = 0.7f;
	public float climbRate = 1.2f;
	public float climbPerSpeed = 1.1f;
	public float dropRate = 1.8f;
	public float dropPerSpeed = 1.3f;
	public float tiltMost = 40f;
	public float leanMost = 28f;
	public float frontRadius = 0.046f;
	public float rearRadius = 0.038f;
	public float pivotAhead = 0.08f;
	public float wornScale = 1.8f;
	public float feetDrop = 0.505f;
	public float behindEyes = 0.11f;
	public float wheelDrop = 0.084f;
	public float liftHeight = 0.262f;
	public float bodyMid = 0.032f;
	public Vector2 bodyHalf = new Vector2(0.128f, 0.212f);
	public Vector3 column = new Vector3(0f, 0.894f, -0.447f);
	public Vector3 boxCenter = new Vector3(0f, 0.08f, 0.03f);
	public Vector3 boxHalf = new Vector3(0.14f, 0.2f, 0.3f);
	public float engineVolume = 0.55f;
	public float skidVolume = 0.8f;
	public float reverseEvery = 0.9f;

	[Networked] public float Yaw { get; set; }
	[Networked] public float Speed { get; set; }
	[Networked] public float Steer { get; set; }
	[Networked] public float Slide { get; set; }
	[Networked] public byte Honks { get; set; }
	[Networked] public byte Bumps { get; set; }

	private static readonly List<ApeAvatarDriver> steeredHere = new List<ApeAvatarDriver>();
	private static readonly List<TrailRenderer> made = new List<TrailRenderer>();
	private static readonly List<GillaForklift> all = new List<GillaForklift>();
	private static readonly RaycastHit[] probeHits = new RaycastHit[8];

	private readonly Dictionary<Object, float> hitAt = new Dictionary<Object, float>();
	private MeshRenderer[] renderers;
	private Quaternion restFL = Quaternion.identity;
	private Quaternion restFR = Quaternion.identity;
	private Quaternion restRL = Quaternion.identity;
	private Quaternion restRR = Quaternion.identity;
	private Quaternion restWheel = Quaternion.identity;
	private Vector3 modelRest;
	private Vector3 axleF;
	private Vector3 axleR;
	private float trackHalf;
	private float slopePitch;
	private float slopeRoll;
	private float floorPitch;
	private float floorRoll;
	private bool axlesKnown;
	private Rigidbody rig;
	private TrailRenderer liveL;
	private TrailRenderer liveR;
	private NetworkApe driverApe;
	private ApeAvatarDriver driverAvatar;
	private Vector3 vel;
	private float yaw;
	private float steer;
	private float slide;
	private float speedNow;
	private float gasNow;
	private float vy;
	private float shownYaw;
	private float shownSpeed;
	private float shownSteer;
	private float shownSlide;
	private float lastShownSpeed;
	private float accelSmooth;
	private float drawnScale = 1.8f;
	private float spinF;
	private float spinR;
	private float pitch;
	private float pitchV;
	private float roll;
	private float rollV;
	private float bob;
	private float bobV;
	private float nextBeep;
	private byte heardHonks;
	private byte heardBumps;
	private bool driving;
	private bool grounded = true;
	private bool honkHeld;
	private bool shown = true;
	private bool gone;
	private bool rigGravity;
	private bool took;
	private bool set;

	// The forklift this player is driving, if any.
	public static GillaForklift Mine { get; private set; }

	public static bool Driving => Mine != null && Mine.driving;

	public static bool MayHave => GillaOwnerOnly.MayHave;

	[RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
	private static void Fresh()
	{
		Mine = null;
		steeredHere.Clear();
		made.Clear();
		all.Clear();
	}

	// Whether a moving forklift is within `within` of `at`; `way` is the way it's going.
	public static bool Ramming(Vector3 at, float within, out Vector3 way)
	{
		foreach (GillaForklift f in all)
		{
			if (f == null || f.gone || !f.shown || Mathf.Abs(f.shownSpeed) < 3f)
			{
				continue;
			}
			if ((f.transform.position - at).sqrMagnitude > within * within)
			{
				continue;
			}
			way = f.transform.forward * (f.shownSpeed < 0f ? -1f : 1f);
			return true;
		}
		way = Vector3.zero;
		return false;
	}

	private static bool Online
	{
		get
		{
			NetworkBootstrap nb = NetworkBootstrap.Instance;
			return nb != null && nb.Runner != null && nb.Runner.IsRunning;
		}
	}

	private bool Live
	{
		get
		{
			if (Object == null)
			{
				return false;
			}
			NetworkObject o = Object;
			if (!o.Runner)
			{
				return false;
			}
			return o.Runner.Exists(o);
		}
	}

	private bool IsMine
	{
		get
		{
			if (!Live)
			{
				return true;
			}
			return Object.IsValid && Object.HasStateAuthority;
		}
	}

	private static int FloorMask
	{
		get
		{
			Player p = Player.Instance;
			if (p != null)
			{
				return p.locomotionEnabledLayers;
			}
			return -5;
		}
	}

	// The mod menu's SPAWN FORKLIFT: spawns one at the player (and they drive it), or takes theirs away.
	public static string Want(bool on)
	{
		if (!on)
		{
			if (Mine != null)
			{
				Mine.Remove();
			}
			return null;
		}
		if (Mine != null)
		{
			return null;
		}
		if (!MayHave)
		{
			return "OWNERS ONLY";
		}
		if (MonsterPlayer.IsMonster)
		{
			return "NOT AS A MONSTER";
		}
		KillCam kc = KillCam.Local;
		if (kc != null && (kc.IsDying || kc.Busy))
		{
			return "NOT RIGHT NOW";
		}
		GillaSpawnables sp = GillaSpawnables.Get();
		GameObject prefab = sp != null ? sp.forklift : null;
		if (prefab == null)
		{
			return "NOT IN THIS BUILD";
		}
		Camera camera = Camera.main;
		Transform cam = camera != null ? camera.transform : null;
		Vector3 at = cam != null ? cam.position : Vector3.zero;
		Vector3 f = cam != null ? Vector3.ProjectOnPlane(cam.forward, Vector3.up) : Vector3.forward;
		if (f.sqrMagnitude < 0.0001f)
		{
			f = Vector3.forward;
		}
		Quaternion rot = Quaternion.LookRotation(f.normalized, Vector3.up);
		if (Online)
		{
			NetworkBootstrap nb = NetworkBootstrap.Instance;
			if (nb.Joining)
			{
				return "STILL JOINING - TRY AGAIN";
			}
			if (!prefab.TryGetComponent<NetworkObject>(out NetworkObject no))
			{
				return "NOT IN THIS BUILD";
			}
			try
			{
				NetworkObject o = nb.Runner.Spawn(no, at, rot, null, null, NetworkSpawnFlags.SharedModeStateAuthLocalPlayer);
				if (o == null)
				{
					return "THAT DIDN'T WORK";
				}
			}
			catch (Exception e)
			{
				Debug.LogException(e);
				return "THAT DIDN'T WORK";
			}
		}
		else
		{
			GameObject go = UnityEngine.Object.Instantiate(prefab, at, rot);
			go.name = prefab.name;
		}
		return "FORKLIFT: RIGHT TRIGGER GO, LEFT TRIGGER BRAKE, STICK STEERS, X HORN";
	}

	private void Awake()
	{
		renderers = GetComponentsInChildren<MeshRenderer>(true);
		foreach (MeshRenderer r in renderers)
		{
			if (r != null)
			{
				r.gameObject.layer = 2;
			}
		}
		MirrorSurface.Loose(gameObject);
		if (model != null)
		{
			modelRest = model.localPosition;
		}
		if (wheelFL != null)
		{
			restFL = wheelFL.localRotation;
		}
		if (wheelFR != null)
		{
			restFR = wheelFR.localRotation;
		}
		if (wheelRL != null)
		{
			restRL = wheelRL.localRotation;
		}
		if (wheelRR != null)
		{
			restRR = wheelRR.localRotation;
		}
		if (steeringWheel != null)
		{
			restWheel = steeringWheel.localRotation;
		}
		Axles();
		if (engine != null)
		{
			GillaAudioVolume.Route(engine, GillaAudioVolume.Kind.Sfx);
		}
		if (skid != null)
		{
			GillaAudioVolume.Route(skid, GillaAudioVolume.Kind.Sfx);
		}
		yaw = shownYaw = transform.eulerAngles.y;
	}

	private void Start()
	{
		if (engine != null && engine.clip != null)
		{
			engine.Play();
		}
		if (skid != null && skid.clip != null)
		{
			skid.volume = 0f;
			skid.Play();
		}
		if (!Online && !took && Mine == null)
		{
			Take();
		}
	}

	public override void Spawned()
	{
		if (!all.Contains(this))
		{
			all.Add(this);
		}
		if (Object.HasStateAuthority)
		{
			if (MayHave)
			{
				Take();
				Yaw = yaw;
			}
			else
			{
				Show(false);
			}
		}
		else
		{
			shownYaw = Yaw;
			heardHonks = Honks;
			heardBumps = Bumps;
		}
	}

	public override void Despawned(NetworkRunner runner, bool hasState)
	{
		all.Remove(this);
		EndSkid(ref liveL);
		EndSkid(ref liveR);
		Let();
	}

	private void OnDestroy()
	{
		all.Remove(this);
		EndSkid(ref liveL);
		EndSkid(ref liveR);
		Let();
	}

	// This player starts driving it: their body stops falling on its own (the forklift carries it).
	private void Take()
	{
		took = true;
		Mine = this;
		driving = true;
		shownYaw = yaw = transform.eulerAngles.y;
		vy = 0f;
		grounded = true;
		vel = Vector3.zero;
		Player p = Player.Instance;
		rig = p != null ? p.GetComponent<Rigidbody>() : null;
		if (rig != null)
		{
			rigGravity = rig.useGravity;
			rig.useGravity = false;
			if (!rig.isKinematic)
			{
				rig.linearVelocity = Vector3.zero;
			}
			set = true;
		}
	}

	// This player stops driving: gravity back, and they fly off it if it was going fast.
	private void Let()
	{
		Unsteer();
		if (Mine != this)
		{
			return;
		}
		Mine = null;
		driving = false;
		if (rig != null && set)
		{
			rig.useGravity = rigGravity;
			set = false;
		}
		Vector3 v = new Vector3(vel.x, Mathf.Max(vy, 0f), vel.z);
		KillCam kc = KillCam.Local;
		bool ok = kc == null || (!kc.IsDying && !kc.Busy);
		Player p = Player.Instance;
		if (ok && p != null && rig != null && !rig.isKinematic && v.magnitude > 3f)
		{
			p.Launch(v * exitLaunch + Vector3.up, 0.25f);
		}
		else if (ok && rig != null && !rig.isKinematic)
		{
			rig.linearVelocity = Vector3.zero;
		}
	}

	private void Remove()
	{
		if (gone)
		{
			return;
		}
		gone = true;
		Let();
		if (Live)
		{
			if (Object.HasStateAuthority)
			{
				try
				{
					Runner.Despawn(Object);
				}
				catch (Exception e)
				{
					Debug.LogException(e);
					gameObject.SetActive(false);
				}
			}
			else
			{
				gameObject.SetActive(false);
			}
		}
		else
		{
			UnityEngine.Object.Destroy(gameObject);
		}
	}

	private bool MustStop()
	{
		if (MonsterPlayer.IsMonster)
		{
			return true;
		}
		KillCam kc = KillCam.Local;
		return kc == null || kc.IsDying || kc.Busy;
	}

	private void Update()
	{
		float dt = Time.deltaTime;
		if (gone || dt <= 0f)
		{
			return;
		}
		if (IsMine)
		{
			if (!MayHave || MustStop())
			{
				Remove();
				return;
			}
			Drive(dt);
			shownYaw = yaw;
			shownSpeed = speedNow;
			shownSteer = steer;
			shownSlide = slide;
			if (Live)
			{
				Yaw = yaw;
				Speed = speedNow;
				Steer = steer;
				Slide = slide;
			}
		}
		else
		{
			ShowHere();
			if (gone || !shown)
			{
				return;
			}
			float k = 1f - Mathf.Exp(-18f * dt);
			shownYaw = Mathf.LerpAngle(shownYaw, Yaw, k);
			shownSpeed = Mathf.Lerp(shownSpeed, Speed, k);
			shownSteer = Mathf.Lerp(shownSteer, Steer, k);
			shownSlide = Mathf.Lerp(shownSlide, Slide, k);
			if (Honks != heardHonks)
			{
				heardHonks = Honks;
				Honk();
			}
			if (Bumps != heardBumps)
			{
				heardBumps = Bumps;
				Sfx.Play(crashSounds, transform.position, 1f, 0.9f, 1.05f);
			}
		}
		SteerAvatars();
		Sounds(dt);
	}

	private void LateUpdate()
	{
		float dt = Time.deltaTime;
		if (gone || !shown || dt <= 0f)
		{
			return;
		}
		if (!Frame(out Vector3 at, out float scale))
		{
			return;
		}
		transform.SetPositionAndRotation(at, Quaternion.Euler(0f, shownYaw, 0f));
		transform.localScale = Vector3.one * scale;
		FloorTilt(dt, scale);
		Pose(dt, scale);
		Skids(scale);
		Hits(dt, scale);
	}

	// One frame of driving: triggers, stick, horn, speed, grip and drift, turning (the player turns with it),
	// moving the player's body (sliding along walls, crashing), then up and down.
	private void Drive(float dt)
	{
		Player gt = Player.Instance;
		if (gt == null || gt.headCollider == null)
		{
			return;
		}
		if (rig != null && !rig.isKinematic)
		{
			rig.useGravity = false;
			rig.linearVelocity = Vector3.zero;
		}
		gt.HandsFree(0.15f);
		float s = Mathf.Max(gt.transform.lossyScale.y, 0.1f);
		float gas = Mathf.Clamp01(GillaSticks.Trigger(XRNode.RightHand));
		float brk = Mathf.Clamp01(GillaSticks.Trigger(XRNode.LeftHand));
		if (gas < 0.05f)
		{
			gas = 0f;
		}
		if (brk < 0.05f)
		{
			brk = 0f;
		}
		gasNow = gas;
		float l = GillaSticks.Read(XRNode.LeftHand, 0.15f, false).x;
		float r = GillaSticks.Read(XRNode.RightHand, 0.15f, false).x;
		float stick = Mathf.Clamp(Mathf.Abs(l) > Mathf.Abs(r) ? l : r, -1f, 1f);
		steer = Mathf.MoveTowards(steer, stick, steerRate * dt);
		bool horn = GillaSticks.Button(XRNode.LeftHand, CommonUsages.primaryButton, "primaryButton");
		if (horn && !honkHeld)
		{
			if (Live)
			{
				Honks = (byte)(Honks + 1);
			}
			Honk();
		}
		honkHeld = horn;

		Quaternion turn = Quaternion.Euler(0f, yaw, 0f);
		Vector3 fwd = turn * Vector3.forward;
		Vector3 right = turn * Vector3.right;
		float fs = Vector3.Dot(vel, fwd);
		float ahead;
		if (gas > 0f && fs >= -0.3f)
		{
			float k = Mathf.Clamp01(fs / topSpeed);
			ahead = fs + gas * accel * (1f - k * k) * dt;
		}
		else
		{
			ahead = fs;
			if (gas > 0f)
			{
				ahead = Mathf.MoveTowards(fs, 0f, gas * brake * dt);
			}
		}
		if (brk > 0f)
		{
			if (ahead > 0.3f)
			{
				ahead = Mathf.MoveTowards(ahead, 0f, brk * brake * dt);
			}
			else if (gas <= 0f)
			{
				ahead = Mathf.MoveTowards(ahead, -reverseTop * brk, reverseAccel * dt);
			}
		}
		if (gas <= 0f && brk <= 0f)
		{
			float drag = ahead * 0.015f * ahead + coast;
			ahead = Mathf.MoveTowards(ahead, 0f, drag * dt);
		}
		float side = Vector3.Dot(vel, right);
		float g;
		bool gripping;
		if (grounded)
		{
			if (ahead > driftFrom && (brk > 0.6f || Mathf.Abs(steer) > 0.6f))
			{
				g = driftGrip;
				gripping = false;
			}
			else
			{
				g = grip;
				gripping = true;
			}
		}
		else
		{
			// In the air nothing changes the speed ahead.
			g = 0.3f;
			gripping = true;
			ahead = fs;
		}
		vel = fwd * ahead + right * (side * Mathf.Exp(-g * dt));

		float rate = Mathf.Lerp(turnSlow, turnFast, Mathf.Clamp01(Mathf.Abs(ahead) / topSpeed));
		float t = rate * Mathf.Clamp(ahead / turnFull, -1f, 1f) * steer * dt;
		if (!grounded)
		{
			t *= 0.3f;
		}
		if (Mathf.Abs(t) > 0.0001f && TurnBlocked(gt, yaw + t))
		{
			Buzz(0.15f, 0.04f);
			t = 0f;
		}
		if (Mathf.Abs(t) > 0.0001f)
		{
			gt.Turn(t);
			yaw = Mathf.Repeat(yaw + t, 360f);
			Quaternion by = Quaternion.Euler(0f, t, 0f);
			float carry = grounded ? (gripping ? gripCarry : driftCarry) : 0f;
			vel = Quaternion.Euler(0f, t * carry, 0f) * vel;
			// Turn about a point a little ahead of the player (the front axle).
			Vector3 pivot = fwd * pivotAhead * s;
			Move(gt, pivot + by * -pivot, s, out _, out _, out _);
		}

		Quaternion now = Quaternion.Euler(0f, yaw, 0f);
		float sideNow = Mathf.Abs(Vector3.Dot(vel, now * Vector3.right));
		float slip = Mathf.Clamp01((sideNow - 0.8f) / 3f);
		float slideTo = 0f;
		if (grounded)
		{
			float braking = (ahead > 4f && brk > 0.7f) ? 0.5f : 0f;
			slideTo = Mathf.Clamp01(braking + slip);
		}
		slide = Mathf.MoveTowards(slide, slideTo, 4f * dt);

		Move(gt, new Vector3(vel.x * dt, 0f, vel.z * dt), s, out bool hit, out Vector3 normal, out Vector3 point);
		if (hit)
		{
			float d = Vector3.Dot(vel, normal);
			if (d < 0f)
			{
				float into = -d;
				float push = 1f;
				if (into > crashFrom)
				{
					Crash(point, into);
					push = bounce + 1f;
				}
				vel += normal * into * push;
			}
		}
		Vertical(gt, s, dt);
		speedNow = Vector3.Dot(vel, Quaternion.Euler(0f, yaw, 0f) * Vector3.forward);
	}

	// How far the player's feet are below their head.
	private float FeetDrop(Player gt)
	{
		CapsuleCollider cap = gt.bodyCollider;
		if (cap == null)
		{
			return gt.transform.lossyScale.y * 0.505f;
		}
		Vector3 bottom = cap.transform.TransformPoint(cap.center + Vector3.down * (cap.height * 0.5f));
		return Mathf.Max(gt.headCollider.transform.position.y - bottom.y, 0.1f);
	}

	// Whether moving the player (and the forklift round them) `distance` along `dir` hits something.
	private bool Sweep(Player gt, Vector3 offset, Vector3 dir, float distance, float s, out RaycastHit hit)
	{
		int mask = gt.locomotionEnabledLayers;
		Vector3 p = gt.headCollider.transform.position + offset;
		float r = s * 0.14f;
		float tilt = r * (Mathf.Abs(Mathf.Tan(slopePitch * Mathf.Deg2Rad)) + Mathf.Abs(Mathf.Tan(slopeRoll * Mathf.Deg2Rad)));
		float down = Mathf.Max(FeetDrop(gt) - r - stepUp * s - tilt, 0f);
		bool a = Physics.CapsuleCast(p, p + Vector3.down * down, r, dir, out hit, distance + s * 0.01f, mask, QueryTriggerInteraction.Ignore);
		Bumper(gt, offset, yaw, out Vector3 middle, out Vector3 half, out Quaternion turn);
		bool b = Physics.BoxCast(middle, half, dir, out RaycastHit h2, turn, distance + s * 0.01f, mask, QueryTriggerInteraction.Ignore);
		if (b && (!a || h2.distance < hit.distance))
		{
			hit = h2;
		}
		return a || b;
	}

	// The forklift's body box, round the player at `offset`, facing `facing`.
	private void Bumper(Player gt, Vector3 offset, float facing, out Vector3 middle, out Vector3 half, out Quaternion turn)
	{
		float s = Mathf.Max(gt.transform.lossyScale.y, 0.1f);
		turn = Quaternion.Euler(slopePitch, facing, slopeRoll);
		float ds = drawnScale;
		Vector3 p = gt.headCollider.transform.position + offset;
		float feet = p.y - FeetDrop(gt);
		float bottom = feet + s * stepUp;
		float top = Mathf.Max(feet + ds * liftHeight, bottom + s * 0.05f);
		half = new Vector3(bodyHalf.x * ds, (top - bottom) * 0.5f, bodyHalf.y * ds);
		middle = new Vector3(p.x, feet, p.z) + turn * new Vector3(0f, (bottom + top) * 0.5f - feet, ds * bodyMid - s * behindEyes);
	}

	// Whether turning to `facing` would put the body into something it isn't in already.
	private bool TurnBlocked(Player gt, float facing)
	{
		int mask = gt.locomotionEnabledLayers;
		Bumper(gt, Vector3.zero, yaw, out Vector3 middle, out Vector3 half, out Quaternion turn);
		Vector3 h = half * 0.97f;
		if (Physics.CheckBox(middle, h, turn, mask, QueryTriggerInteraction.Ignore))
		{
			return false;
		}
		Bumper(gt, Vector3.zero, facing, out Vector3 middle2, out _, out Quaternion turn2);
		return Physics.CheckBox(middle2, h, turn2, mask, QueryTriggerInteraction.Ignore);
	}

	// Moves the player by `by`, sliding along what it hits (up to 3 times), smashing doors on the way.
	private void Move(Player gt, Vector3 by, float s, out bool hit, out Vector3 normal, out Vector3 point)
	{
		// RECOVERY: unsure — the loop's bookkeeping (how much is left after a hit) is read from registers.
		hit = false;
		normal = Vector3.zero;
		point = Vector3.zero;
		Vector3 moved = Vector3.zero;
		Vector3 rest = by;
		for (int i = 0; i < 3 && rest.sqrMagnitude > 1e-10f; i++)
		{
			float d = rest.magnitude;
			Vector3 dir = rest / d;
			if (Sweep(gt, moved, dir, d, s, out RaycastHit h))
			{
				if (Smash(h, dir))
				{
					continue;
				}
				float go = Mathf.Max(h.distance - s * 0.01f, 0f);
				Vector3 n = new Vector3(h.normal.x, 0f, h.normal.z);
				if (n.sqrMagnitude < 0.0001f)
				{
					n = new Vector3(-dir.x, 0f, -dir.z);
				}
				float m = n.magnitude;
				n = m > 1e-5f ? n / m : Vector3.zero;
				hit = true;
				normal = n;
				point = h.point;
				moved += dir * go;
				rest = dir * (d - go);
				float nn = n.sqrMagnitude;
				if (nn >= Mathf.Epsilon)
				{
					rest -= n * Vector3.Dot(rest, n) / nn;
				}
			}
			else
			{
				moved += rest;
				break;
			}
		}
		if (moved.sqrMagnitude > 0f)
		{
			gt.Carry(moved);
		}
	}

	// Driving into a door fast enough smashes it (and slows the forklift).
	private bool Smash(RaycastHit h, Vector3 dir)
	{
		GillaDoor door = GillaDoor.SlabOf(h.collider);
		if (door == null)
		{
			return false;
		}
		float v;
		Vector3 n = new Vector3(h.normal.x, 0f, h.normal.z);
		if (n.sqrMagnitude > 0.0001f)
		{
			v = -Vector3.Dot(vel, n.normalized);
		}
		else
		{
			v = Vector3.Dot(dir, vel);
		}
		if (v < smashFrom)
		{
			return false;
		}
		Vector3 flat = new Vector3(vel.x, 0f, vel.z);
		if (!door.Smash(flat.sqrMagnitude < 0.0001f ? dir : flat))
		{
			return false;
		}
		Crash(h.point, v);
		vel *= smashKeep;
		return true;
	}

	// Up and down: keeps the wheels on the floor (climbing steps, rolling down slopes), falls, lands.
	private void Vertical(Player gt, float s, float dt)
	{
		if (gt == null || gt.headCollider == null)
		{
			return;
		}
		int mask = gt.locomotionEnabledLayers;
		Vector3 head = gt.headCollider.transform.position;
		float drop = FeetDrop(gt);
		float r = s * 0.12f;
		float reach = drop - r + snapDown * s + Mathf.Max(-vy * dt, 0f);
		bool down = Physics.SphereCast(head, r, Vector3.down, out RaycastHit floor, reach + Mathf.Abs(speedNow) * dt * 0.5f, mask, QueryTriggerInteraction.Ignore);
		float extra = grounded ? Mathf.Abs(speedNow) * dt * 0.5f : 0f;
		float feet = head.y - drop;
		Quaternion flat = Quaternion.Euler(0f, yaw, 0f);
		Vector3 root = head + flat * new Vector3(0f, 0f, -behindEyes * s);
		bool fits = Fit(root, flat, drawnScale, feet, s, out float atRoot, out float tiltX, out float tiltZ);
		float pitchTo;
		float rollTo = 0f;
		float k;
		if (fits)
		{
			k = Mathf.Clamp01(1f - Mathf.Exp(-(grounded ? 20f : 4f) * dt));
			pitchTo = grounded ? tiltX : 0f;
		}
		else
		{
			k = Mathf.Clamp01(1f - Mathf.Exp(-4f * dt));
			pitchTo = 0f;
		}
		slopePitch += (pitchTo - slopePitch) * k;
		if (fits && grounded)
		{
			rollTo = tiltZ;
		}
		slopeRoll += (rollTo - slopeRoll) * k;

		float move;
		bool onFloor;
		if (!down)
		{
			vy -= gravity * dt;
			move = vy * dt;
			onFloor = false;
		}
		else
		{
			float gap = r + floor.distance - drop;
			float snap = snapDown * s + extra;
			bool stick;
			if (grounded)
			{
				stick = gap <= snap;
			}
			else if (gap <= snap && vy <= 0f && gap <= Mathf.Max(-vy * dt, 0f))
			{
				if (vy < -2.5f)
				{
					Landed(-vy);
				}
				move = -gap;
				vy = 0f;
				onFloor = true;
				goto Moved;
			}
			else
			{
				stick = false;
			}
			if (stick)
			{
				float want = fits ? Mathf.Max(atRoot - feet, -gap) : -gap;
				float speed = Mathf.Abs(speedNow);
				if (want > 0f)
				{
					move = Mathf.Min(want, (climbRate + speed * climbPerSpeed) * s * dt);
				}
				else
				{
					move = Mathf.Max(want, -(dropRate + speed * dropPerSpeed) * s * dt);
				}
				vy += (move / dt - vy) * 0.5f;
				onFloor = true;
			}
			else
			{
				vy -= gravity * dt;
				move = vy * dt;
				if (gap + move > 0f)
				{
					onFloor = false;
				}
				else
				{
					if (vy < -2.5f)
					{
						Landed(-vy);
					}
					move = -gap;
					vy = 0f;
					onFloor = true;
				}
			}
		}
	Moved:
		grounded = onFloor;
		if (move > 0f && Physics.SphereCast(head, s * 0.14f, Vector3.up, out RaycastHit roof, move + s * 0.01f, mask, QueryTriggerInteraction.Ignore))
		{
			vy = Mathf.Min(vy, 0f);
			move = Mathf.Max(roof.distance - s * 0.01f, 0f);
		}
		if (Mathf.Abs(move) > 1e-6f)
		{
			gt.Carry(Vector3.up * move);
		}
	}

	// Where the axles are (in the forklift's own space), from the wheels.
	private void Axles()
	{
		axlesKnown = false;
		if (wheelFL == null || wheelFR == null || wheelRL == null || wheelRR == null)
		{
			return;
		}
		Vector3 fl = transform.InverseTransformPoint(wheelFL.position);
		Vector3 fr = transform.InverseTransformPoint(wheelFR.position);
		Vector3 rl = transform.InverseTransformPoint(wheelRL.position);
		Vector3 rr = transform.InverseTransformPoint(wheelRR.position);
		trackHalf = (Mathf.Abs(fl.x - fr.x) + Mathf.Abs(rl.x - rr.x)) * 0.25f;
		axleF = new Vector3(0f, 0f, (fl.z + fr.z) * 0.5f);
		axleR = new Vector3(0f, 0f, (rl.z + rr.z) * 0.5f);
		axlesKnown = trackHalf > 0.001f && axleF.z - axleR.z > 0.001f;
	}

	// The floor's height under `at` (the nearest upward-facing floor below `top`, not the forklift itself).
	private bool Probe(Vector3 at, float top, float depth, out float y)
	{
		y = 0f;
		int n = Physics.RaycastNonAlloc(new Vector3(at.x, top, at.z), Vector3.down, probeHits, depth, FloorMask, QueryTriggerInteraction.Ignore);
		if (n < 1)
		{
			return false;
		}
		float best = float.MaxValue;
		for (int i = 0; i < n; i++)
		{
			RaycastHit h = probeHits[i];
			if (h.collider == null || h.normal.y < 0.35f)
			{
				continue;
			}
			if (h.collider.transform.IsChildOf(transform))
			{
				continue;
			}
			if (h.distance < best)
			{
				best = h.distance;
				y = h.point.y;
			}
		}
		return best < float.MaxValue;
	}

	// Fits the four wheels to the floor: the height at the forklift's root and its pitch and roll.
	private bool Fit(Vector3 root, Quaternion flat, float k, float floorY, float s, out float atRoot, out float tiltX, out float tiltZ)
	{
		atRoot = floorY;
		tiltX = 0f;
		tiltZ = 0f;
		if (k <= 0.01f || !axlesKnown)
		{
			return false;
		}
		float top = (stepUp + 0.3f) * s + floorY;
		float depth = (stepUp + snapDown + 0.35f) * s;
		Vector3 side = flat * Vector3.right * (trackHalf * k);
		Vector3 front = root + flat * (axleF * k);
		Vector3 rear = root + flat * (axleR * k);
		bool fl = Probe(front - side, top, depth, out float yFL);
		bool fr = Probe(front + side, top, depth, out float yFR);
		bool rl = Probe(rear - side, top, depth, out float yRL);
		bool rr = Probe(rear + side, top, depth, out float yRR);
		if (!(fl || fr) || !(rl || rr))
		{
			return false;
		}
		float vFL = fl ? yFL : 0f;
		float vFR = fr ? yFR : 0f;
		float vRL = rl ? yRL : 0f;
		float vRR = rr ? yRR : 0f;
		float yf = (vFL + vFR) / ((fl ? 1 : 0) + (fr ? 1 : 0));
		float yr = (vRL + vRR) / ((rl ? 1 : 0) + (rr ? 1 : 0));
		float rise = yf - yr;
		tiltX = Mathf.Clamp(Mathf.Atan2(rise, (axleF.z - axleR.z) * k) * -57.29578f, -tiltMost, tiltMost);
		atRoot = yr - rise * (axleR.z / (axleF.z - axleR.z));
		if ((fl || rl) && (fr || rr))
		{
			float left = (vFL + vRL) / ((fl ? 1 : 0) + (rl ? 1 : 0));
			float right = (vFR + vRR) / ((fr ? 1 : 0) + (rr ? 1 : 0));
			tiltZ = Mathf.Clamp(Mathf.Atan2(right - left, trackHalf * 2f * k) * 57.29578f, -leanMost, leanMost);
		}
		return true;
	}

	// The drawn forklift's tilt to the floor under it (for everyone).
	private void FloorTilt(float dt, float scale)
	{
		float k = Mathf.Max(scale / Mathf.Max(wornScale, 0.1f), 0.1f);
		Quaternion flat = Quaternion.Euler(0f, shownYaw, 0f);
		Vector3 at = transform.position;
		float floorY = transform.position.y - wheelDrop * scale;
		bool fits = Fit(at, flat, scale, floorY, k, out _, out float tiltX, out float tiltZ);
		float t = Mathf.Clamp01(1f - Mathf.Exp(-(fits ? 12f : 3f) * dt));
		floorPitch += ((fits ? tiltX : 0f) - floorPitch) * t;
		floorRoll += ((fits ? tiltZ : 0f) - floorRoll) * t;
	}

	private void Landed(float hard)
	{
		bobV += Mathf.Min(hard, 10f) * -0.05f;
		Buzz(Mathf.Clamp01(hard / 10f), 0.12f);
		if (hard > 4f)
		{
			Sfx.Play(crashSounds, transform.position, Mathf.Clamp01(hard / 12f), 0.75f, 0.85f);
			if (Live)
			{
				Bumps = (byte)(Bumps + 1);
			}
		}
	}

	private void Crash(Vector3 at, float hard)
	{
		Sfx.Play(crashSounds, at, Mathf.Clamp01(hard / 12f + 0.4f), 0.9f, 1.05f);
		Buzz(Mathf.Clamp01(hard / 10f), 0.15f);
		pitchV += hard * -6f;
		if (Live)
		{
			Bumps = (byte)(Bumps + 1);
		}
	}

	private void Honk()
	{
		Sfx.Play(hornSounds, transform.position + Vector3.up * 0.2f, 1f, 0.98f, 1.02f);
	}

	private static void Buzz(float amp, float secs)
	{
		if (amp <= 0.01f)
		{
			return;
		}
		float a = Mathf.Clamp01(amp);
		InputDevices.GetDeviceAtXRNode(XRNode.LeftHand).SendHapticImpulse(0u, a, secs);
		InputDevices.GetDeviceAtXRNode(XRNode.RightHand).SendHapticImpulse(0u, a, secs);
	}

	private void Sounds(float dt)
	{
		float k = Mathf.Clamp01(Mathf.Abs(shownSpeed) / topSpeed);
		if (engine != null)
		{
			engine.pitch = 0.85f + k * 1.35f + (IsMine ? gasNow * 0.12f : 0f);
			engine.volume = (0.55f + k * 0.45f) * engineVolume;
		}
		if (skid != null)
		{
			skid.volume = skidVolume * Mathf.Clamp01(shownSlide);
		}
		if (shownSpeed < -0.3f && Time.time >= nextBeep)
		{
			nextBeep = Time.time + reverseEvery;
			Sfx.Play(reverseSounds, transform.position, 0.7f, 1f, 1f);
		}
	}

	// Where the forklift is drawn: round the driver's body (behind the eyes, wheels on their feet's floor),
	// at the size of their worn cosmetics' back frame.
	private bool Frame(out Vector3 at, out float scale)
	{
		at = transform.position;
		scale = 0f;
		float s;
		Vector3 head;
		float drop;
		// RECOVERY: unsure — the driver's own path is read as "this player's forklift".
		if (Mine == this)
		{
			Player gt = Player.Instance;
			if (gt == null || gt.headCollider == null)
			{
				scale = 1f;
				return false;
			}
			s = Mathf.Max(gt.transform.lossyScale.y, 0.1f);
			head = gt.headCollider.transform.position;
			drop = FeetDrop(gt);
			NetworkBootstrap nb = NetworkBootstrap.Instance;
			if (nb != null && nb.tearing != null && nb.tearing.copies != null)
			{
				foreach (Dismemberment copy in nb.tearing.copies)
				{
					if (copy != null && copy.TryGetComponent<CosmeticWearer>(out CosmeticWearer w) && w.local && !w.skinOnly && w.BackFrame(out _, out _, out scale))
					{
						break;
					}
				}
			}
		}
		else
		{
			NetworkApe ape = Driver();
			if (ape == null || ape.head == null)
			{
				scale = 1f;
				return false;
			}
			s = Mathf.Max(ape.SizeNow, 0.1f);
			head = ape.head.position;
			drop = s * feetDrop;
			CosmeticWearer w = ape.Wearer;
			if (w != null)
			{
				w.BackFrame(out _, out _, out scale);
			}
		}
		if (scale <= 0.01f)
		{
			scale = s * wornScale;
		}
		drawnScale = scale;
		at = head + Quaternion.Euler(0f, shownYaw, 0f) * new Vector3(0f, 0f, -behindEyes * s);
		at.y = head.y - drop + wheelDrop * scale;
		return true;
	}

	// The ape driving it (its state authority).
	private NetworkApe Driver()
	{
		if (!Live)
		{
			return null;
		}
		PlayerRef by = Object.StateAuthority;
		if (driverApe != null && driverApe.Object != null && driverApe.Object.IsValid && driverApe.Owner == by)
		{
			return driverApe;
		}
		driverApe = NetworkApe.Find(by);
		return driverApe;
	}

	// The driver's avatar faces the way the forklift does.
	private void SteerAvatars()
	{
		if (IsMine)
		{
			NetworkBootstrap nb = NetworkBootstrap.Instance;
			if (nb == null || nb.tearing == null || nb.tearing.copies == null)
			{
				return;
			}
			foreach (Dismemberment copy in nb.tearing.copies)
			{
				if (copy == null)
				{
					continue;
				}
				ApeAvatarDriver d = copy.GetComponentInParent<ApeAvatarDriver>();
				if (d == null)
				{
					d = copy.GetComponentInChildren<ApeAvatarDriver>();
				}
				if (d == null)
				{
					continue;
				}
				d.steered = true;
				d.steeredYaw = shownYaw;
				if (!steeredHere.Contains(d))
				{
					steeredHere.Add(d);
				}
			}
			return;
		}
		NetworkApe ape = Driver();
		ApeAvatarDriver av = ape != null ? ape.AvatarDriver : null;
		if (av != driverAvatar && driverAvatar != null)
		{
			driverAvatar.steered = false;
		}
		driverAvatar = av;
		if (av != null)
		{
			av.steered = true;
			av.steeredYaw = shownYaw;
		}
	}

	private void Unsteer()
	{
		if (driverAvatar != null)
		{
			driverAvatar.steered = false;
		}
		driverAvatar = null;
		if (Mine != this && Mine != null)
		{
			return;
		}
		foreach (ApeAvatarDriver d in steeredHere)
		{
			if (d != null)
			{
				d.steered = false;
			}
		}
		steeredHere.Clear();
	}

	// Wheels spin with the speed, the rear wheels steer, the steering wheel turns, and the body pitches,
	// rolls and bobs on springs.
	private void Pose(float dt, float scale)
	{
		float k = Mathf.Max(scale, 0.05f);
		spinF = Mathf.Repeat(spinF + shownSpeed * dt / (k * frontRadius) * 57.29578f, 360f);
		spinR = Mathf.Repeat(spinR + shownSpeed * dt / (k * rearRadius) * 57.29578f, 360f);
		Quaternion front = Quaternion.Euler(spinF, 0f, 0f);
		Quaternion steered = Quaternion.Euler(0f, -shownSteer * rearSteer, 0f);
		Quaternion rear = steered * Quaternion.Euler(spinR, 0f, 0f);
		if (wheelFL != null)
		{
			wheelFL.localRotation = restFL * front;
		}
		if (wheelFR != null)
		{
			wheelFR.localRotation = restFR * front;
		}
		if (wheelRL != null)
		{
			wheelRL.localRotation = restRL * rear;
		}
		if (wheelRR != null)
		{
			wheelRR.localRotation = restRR * rear;
		}
		if (steeringWheel != null)
		{
			steeringWheel.localRotation = Quaternion.AngleAxis(shownSteer * wheelTurn, column.normalized) * restWheel;
		}
		float sp = shownSpeed;
		float a = Mathf.Clamp((sp - lastShownSpeed) / dt, -30f, 30f);
		lastShownSpeed = sp;
		accelSmooth = Mathf.Lerp(accelSmooth, a, 1f - Mathf.Exp(-8f * dt));
		float rate = Mathf.Lerp(turnSlow, turnFast, Mathf.Clamp01(Mathf.Abs(sp) / topSpeed));
		float turning = Mathf.Clamp(shownSteer * rate * Mathf.Clamp(sp / turnFull, -1f, 1f), -200f, 200f) * Mathf.Deg2Rad;
		float pitchTo = Mathf.Clamp(accelSmooth * -0.7f, -7f, 7f);
		float rollTo = Mathf.Clamp(sp * turning * 0.6f, -8f, 8f);
		pitchV += ((pitchTo - pitch) * 90f - pitchV * 12f) * dt;
		rollV += ((rollTo - roll) * 90f - rollV * 12f) * dt;
		bobV += (bob * -220f - bobV * 14f) * dt;
		pitch += pitchV * dt;
		roll += rollV * dt;
		bob = Mathf.Clamp(bob + bobV * dt, -0.05f, 0.05f);
		if (model != null)
		{
			model.localRotation = Quaternion.Euler(pitch + floorPitch, 0f, roll + floorRoll);
			model.localPosition = modelRest + Vector3.up * bob;
		}
	}

	private void Skids(float scale)
	{
		bool on = shownSlide > 0.3f && Mathf.Abs(shownSpeed) > 1f;
		Skid(ref liveL, trailL, wheelRL, on, scale);
		Skid(ref liveR, trailR, wheelRR, on, scale);
	}

	// A skid mark behind a rear wheel while it slides on a floor (at most 16 left about).
	private void Skid(ref TrailRenderer live, TrailRenderer template, Transform wheel, bool on, float scale)
	{
		if (template == null || wheel == null)
		{
			return;
		}
		if (!on)
		{
			EndSkid(ref live);
			return;
		}
		Vector3 from = wheel.position + Vector3.up * 0.05f * scale;
		if (!Physics.Raycast(from, Vector3.down, out RaycastHit hit, scale * 0.6f, FloorMask, QueryTriggerInteraction.Ignore) || hit.normal.y <= 0.6f || hit.collider.transform.IsChildOf(transform))
		{
			EndSkid(ref live);
			return;
		}
		Vector3 at = hit.point + hit.normal * 0.006f;
		Quaternion rot = Quaternion.LookRotation(hit.normal, transform.forward);
		if (live != null && (live.transform.position - at).sqrMagnitude > 0.09f)
		{
			EndSkid(ref live);
		}
		if (live == null)
		{
			made.RemoveAll(t => t == null);
			if (made.Count > 15)
			{
				return;
			}
			live = UnityEngine.Object.Instantiate(template, at, rot);
			live.gameObject.SetActive(true);
			live.widthMultiplier = template.widthMultiplier * scale;
			live.Clear();
			live.emitting = true;
			made.Add(live);
		}
		else
		{
			live.transform.SetPositionAndRotation(at, rot);
		}
	}

	private static void EndSkid(ref TrailRenderer live)
	{
		if (live == null)
		{
			return;
		}
		live.emitting = false;
		live.autodestruct = true;
		live = null;
	}

	// Whether a ball of radius `r` at `p` touches the forklift's box.
	private bool In(Vector3 p, float r, float scale)
	{
		if ((p - transform.position).sqrMagnitude > r * r * 4f + scale * 1.2f * scale)
		{
			return false;
		}
		Vector3 local = transform.InverseTransformPoint(p);
		float k = r / Mathf.Max(scale, 0.05f);
		return Mathf.Abs(local.x - boxCenter.x) <= k + boxHalf.x
			&& Mathf.Abs(local.y - boxCenter.y) <= k + boxHalf.y
			&& Mathf.Abs(local.z - boxCenter.z) <= k + boxHalf.z;
	}

	// Once per `every` seconds per thing.
	private bool Again(Object thing, float every)
	{
		if (hitAt.TryGetValue(thing, out float t) && Time.time - t < every)
		{
			return false;
		}
		hitAt[thing] = Time.time;
		return true;
	}

	private Vector3 SideOf(Vector3 p)
	{
		Vector3 right = transform.right;
		return Vector3.Dot(p - transform.position, right) >= 0f ? right : -right;
	}

	// How fast something it hits flies: pushed aside and up when slow, flung when fast.
	private Vector3 Going(Vector3 fwd, Vector3 side, float v)
	{
		if (v < flingFrom)
		{
			return side + fwd * v * 0.9f + Vector3.up * 1.5f;
		}
		if (v < killFrom)
		{
			return side * 2f + fwd * v * 1.1f + Vector3.up * (v * 0.35f + 3f);
		}
		return side * 2f + fwd * v * 1.2f + Vector3.up * 5f;
	}

	// What the forklift runs into this frame: this player (if someone else drives), other apes (knocked,
	// on the driver's screen), dummies, bodies and props.
	private void Hits(float dt, float scale)
	{
		float v = Mathf.Abs(shownSpeed);
		if (v < 0.2f)
		{
			return;
		}
		Vector3 fwd = transform.forward * (shownSpeed < 0f ? -1f : 1f);
		bool mine = IsMine;
		if (!mine)
		{
			KillCam kc = KillCam.Local;
			if (kc != null && kc.head != null && !kc.IsDying)
			{
				Vector3 mid = kc.head.position + Vector3.down * (kc.heldEyesOver * MonsterPlayer.ApeSize);
				if (In(mid, 0.2f, scale) || In(kc.head.position, 0.12f, scale))
				{
					HitYou(kc, mid, v, fwd, dt);
				}
			}
		}
		if (v < nudgeBelow)
		{
			return;
		}
		Driver();
		bool hit = false;
		foreach (NetworkApe ape in NetworkApe.All)
		{
			if (ape == null || ape.IsLocal || ape.head == null)
			{
				continue;
			}
			if (Live && ape.Owner == Object.StateAuthority)
			{
				continue;
			}
			if (ape.Unseen || ape.IsMonster)
			{
				continue;
			}
			float s = Mathf.Max(ape.SizeNow, 0.1f);
			Vector3 mid = ape.head.position + Vector3.down * 0.36f * s;
			if (!In(mid, s * 0.2f, scale) && !In(ape.head.position, s * 0.12f, scale))
			{
				continue;
			}
			if (!Again(ape, 0.8f))
			{
				continue;
			}
			if (v < killFrom)
			{
				ape.SeenKnocked(Going(fwd, SideOf(mid), v));
			}
			Sfx.Play(hitSounds, mid, 1f, 0.9f, 1.1f);
			hit = true;
		}
		for (int i = GillaDummy.All.Count - 1; i >= 0; i--)
		{
			GillaDummy d = i < GillaDummy.All.Count ? GillaDummy.All[i] : null;
			if (d == null || !d.Alive || d.tearing == null)
			{
				continue;
			}
			Vector3 mid = d.Middle;
			if (!In(mid, 0.24f, scale) || !Again(d, 0.8f))
			{
				continue;
			}
			Sfx.Play(hitSounds, mid, 1f, 0.9f, 1.1f);
			if (d.Mine)
			{
				Vector3 go = Going(fwd, SideOf(mid), v);
				if (v < flingFrom)
				{
					d.Shove(fwd * v + SideOf(mid));
				}
				else
				{
					if (v >= killFrom)
					{
						GillaWounds w = GillaWounds.On(d.tearing);
						Wounds(w, mid, 1f, d.Wound);
						NetworkApe.Crushed(mid, fwd);
					}
					d.Blasted(go, 0, false);
				}
			}
			hit = true;
		}
		bool bodies = Bodies(fwd, v, scale);
		bool props = Props(fwd, v, scale);
		if (mine && (hit || bodies || props))
		{
			Buzz(Mathf.Clamp01(v / topSpeed + 0.3f), 0.12f);
			vel *= 0.9f;
		}
	}

	// Someone else's forklift hits this player: a monster's shoved; an ape's nudged aside when slow,
	// knocked down when fast, and killed (torn up) at full speed.
	private void HitYou(KillCam kc, Vector3 mid, float v, Vector3 fwd, float dt)
	{
		Vector3 side = SideOf(mid);
		if (MonsterPlayer.IsMonster)
		{
			if (nudgeBelow > v || !Again(kc, 0.8f))
			{
				return;
			}
			kc.Shoved(fwd * v * 0.5f + side);
			return;
		}
		if (v < nudgeBelow)
		{
			if (kc.Busy)
			{
				return;
			}
			Player gt = Player.Instance;
			if (gt == null || gt.headCollider == null)
			{
				return;
			}
			Vector3 push = Vector3.ProjectOnPlane(fwd * Mathf.Max(v, 0.6f) + side * 0.8f, Vector3.up) * dt;
			float d = push.magnitude;
			if (d < 1e-5f)
			{
				return;
			}
			if (!Physics.SphereCast(gt.headCollider.transform.position, 0.14f, push / d, out _, d + 0.02f, gt.locomotionEnabledLayers, QueryTriggerInteraction.Ignore))
			{
				gt.Carry(push);
			}
			return;
		}
		if (kc.Busy && !kc.Knocked)
		{
			return;
		}
		if (!Again(kc, 0.8f))
		{
			return;
		}
		Vector3 go = Going(fwd, side, v);
		if (v < flingFrom)
		{
			kc.KnockDown(go, kc.shoveDownSeconds + 0.5f);
		}
		else if (v < killFrom)
		{
			kc.KnockDown(go, kc.downSeconds);
		}
		else
		{
			Dismemberment body = null;
			NetworkBootstrap nb = NetworkBootstrap.Instance;
			if (nb != null && nb.tearing != null && nb.tearing.copies != null)
			{
				foreach (Dismemberment copy in nb.tearing.copies)
				{
					if (copy != null && copy.spawnPieces)
					{
						body = copy;
						break;
					}
				}
			}
			if (body != null)
			{
				Wounds(GillaWounds.On(body), mid, MonsterPlayer.ApeSize, NetworkApe.WoundYou);
			}
			NetworkApe.Crushed(mid, fwd);
			kc.Blasted(go, kc.punchesToKill, false);
		}
		Sfx.Play(hitSounds, mid, 1f, 0.9f, 1.1f);
		Buzz(Mathf.Clamp01(v / topSpeed + 0.4f), 0.25f);
	}

	// Up to 4 wounds on what it ran over, from the side the forklift came at it.
	private void Wounds(GillaWounds w, Vector3 mid, float size, Action<GoreSection, Vector3> put)
	{
		if (w == null)
		{
			return;
		}
		Vector3 toward = transform.position - mid;
		float m = toward.magnitude;
		Vector3 dir = m > 1e-5f ? toward / m : Vector3.zero;
		int hits = 0;
		for (int tries = 0; tries < 16 && hits < 4; tries++)
		{
			Vector3 ray = dir + Random.insideUnitSphere * 0.9f;
			float rm = ray.magnitude;
			ray = rm > 1e-5f ? ray / rm : Vector3.zero;
			float up = Random.Range(-0.15f, 0.3f);
			Vector3 at = mid + ray * (0.32f * size) + Vector3.up * (up * size);
			if (w.Hit(at, size * 0.45f, mid - at, out GoreSection section, out Vector3 point))
			{
				put(section, point);
				hits++;
			}
		}
	}

	// Bodies (and their torn-off parts) it runs into fly.
	private bool Bodies(Vector3 fwd, float v, float scale)
	{
		bool hit = false;
		for (int i = GillaCorpse.All.Count - 1; i >= 0; i--)
		{
			GillaCorpse c = i < GillaCorpse.All.Count ? GillaCorpse.All[i] : null;
			if (c == null)
			{
				continue;
			}
			if (Loose(c, 0) && In(c.MiddleNow, 0.16f, scale) && Again(c, 0.6f))
			{
				c.Loosen();
				Vector3 add = Going(fwd, SideOf(c.MiddleNow), v) - c.GoingNow;
				foreach (Rigidbody rb in c.GetComponentsInChildren<Rigidbody>())
				{
					if (!rb.isKinematic)
					{
						rb.linearVelocity = rb.linearVelocity + add;
					}
				}
				hit = true;
			}
			for (int part = 1; part < 4; part++)
			{
				if (!Loose(c, part))
				{
					continue;
				}
				Transform t = c.Thing(part);
				if (t == null || !In(t.position, 0.1f, scale) || !Again(t, 0.6f))
				{
					continue;
				}
				Vector3 go = Going(fwd, SideOf(t.position), v);
				foreach (Rigidbody rb in t.GetComponentsInChildren<Rigidbody>())
				{
					if (!rb.isKinematic)
					{
						rb.linearVelocity = go;
					}
				}
				hit = true;
			}
		}
		return hit;
	}

	private static bool Loose(GillaCorpse c, int part)
	{
		if (!c.Has(part) || c.Recycling(part) || c.InHand(part))
		{
			return false;
		}
		return part != 0 ? c.IsOff(part) : !c.Ripped;
	}

	// Sandbox props it runs into fly (or break, at full speed), and loose items get knocked about.
	private bool Props(Vector3 fwd, float v, float scale)
	{
		bool hit = false;
		for (int i = GillaSandboxProp.All.Count - 1; i >= 0; i--)
		{
			GillaSandboxProp p = i < GillaSandboxProp.All.Count ? GillaSandboxProp.All[i] : null;
			if (p == null || p.Broken || p.item == null || p.item.Hand >= 0)
			{
				continue;
			}
			if (!In(p.Middle, p.Reach * 0.8f, scale) || !Again(p, 0.6f))
			{
				continue;
			}
			if (p.item.Mine)
			{
				if (v >= killFrom && (p.breaks || p.explodes))
				{
					p.Crushed();
				}
				else if (p.item.Body != null)
				{
					p.item.Body.isKinematic = false;
					p.item.Body.linearVelocity = Going(fwd, SideOf(p.Middle), v);
					p.item.Body.angularVelocity = Random.insideUnitSphere * 6f;
				}
			}
			hit = true;
		}
		for (int i = GillaItem.All.Count - 1; i >= 0; i--)
		{
			GillaItem it = i < GillaItem.All.Count ? GillaItem.All[i] : null;
			if (it == null || !it.Mine || it.Hand >= 0 || it.Body == null || it.Body.isKinematic)
			{
				continue;
			}
			Vector3 c = it.Body.worldCenterOfMass;
			if (!In(c, 0.08f, scale) || it.GetComponent<GillaSandboxProp>() != null || !Again(it, 0.5f))
			{
				continue;
			}
			it.Body.linearVelocity = Going(fwd, SideOf(c), v) * 0.8f;
			it.Body.angularVelocity = Random.insideUnitSphere * 8f;
			hit = true;
		}
		return hit;
	}

	// On everyone else's screen: shown while someone has it (hidden while it's no one's).
	private void ShowHere()
	{
		if (!Live)
		{
			return;
		}
		Show(Object.StateAuthority != PlayerRef.None);
	}

	private void Show(bool on)
	{
		if (shown == on)
		{
			return;
		}
		shown = on;
		if (renderers != null)
		{
			foreach (MeshRenderer r in renderers)
			{
				if (r != null)
				{
					r.enabled = on;
				}
			}
		}
		if (engine != null)
		{
			engine.mute = !on;
		}
		if (skid != null)
		{
			skid.mute = !on;
		}
		if (!on)
		{
			EndSkid(ref liveL);
			EndSkid(ref liveR);
			Unsteer();
		}
	}

}
