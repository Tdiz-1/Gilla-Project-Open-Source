// ORIGINAL PROJECT ATTRIBUTION
// Project made by Tdiz (https://github.com/Tdiz-1). This notice must not be removed.
// Please preserve the original developer credits and attribution.
// This project contains substantial restoration, development,
// optimization, and implementation work by the credited developer.
// Future modifications and contributions should retain existing
// attribution and acknowledge the original work.

// Rebuilt from the decompiled build (round 3; the class had no project file).
// The owner's pistol (Gilla_Item_Glock, an owner-only item). Pull the trigger of the hand holding it: one
// shot from the muzzle along the barrel, into the world, an ape, a dummy, a body or a monster (the nearest
// one the line goes through), with a flash, smoke, a casing and sparks; the holes are sent to everyone.
using System;
using System.Collections;
using Fusion;
using GorillaLocomotion;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.XR;

public class GillaGlock : NetworkBehaviour, IPublicFacingInterface
{
	public GillaItem item;
	public Transform model;
	public Transform slide;
	public Transform trigger;
	public Light flashLight;
	public Vector3 muzzle = new Vector3(0f, 0.0688f, 0.1629f);
	public Vector3 port = new Vector3(0.012f, 0.077f, 0.104f);
	public Vector3 gripTurn = new Vector3(292f, 0f, 0f);
	public Vector3 gripAt = new Vector3(-0.039f, -0.029f, 0.028f);
	public float range = 150f;
	public float kick = 10f;
	public float kickBack = 0.014f;
	public float slideTravel = 0.026f;
	public float fastest = 0.1f;
	public float shotVolume = 1f;
	public float hearFrom = 140f;
	public float monsterHarm = 70f;
	public float monsterLimbHarm = 35f;
	public float monsterHeadHarm = 250f;
	public Material flashMaterial;
	public Material smokeMaterial;
	public Material sparkMaterial;
	public Material dustMaterial;
	public Material brassMaterial;
	public Mesh casingMesh;
	public AudioClip[] shotSounds;
	public AudioClip[] triggerSounds;
	public AudioClip[] slideSounds;
	public AudioClip[] casingSounds;
	public AudioClip[] bodyHitSounds;
	public AudioClip[] headHitSounds;

	private static ParticleSystem flashes;
	private static ParticleSystem smoke;
	private static ParticleSystem sparks;
	private static ParticleSystem dust;
	private static ParticleSystem casings;

	private Vector3 slideRest;
	private Vector3 modelRest;
	private Quaternion triggerRest = Quaternion.identity;
	private Quaternion modelTurn = Quaternion.identity;
	private float recoil;
	private float cycle;
	private float lastShot = -10f;
	private float lightOff;
	private bool pulled;
	private bool wasHeld;

	public static bool MayHave => GillaOwnerOnly.MayHave;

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

	[RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
	private static void Fresh()
	{
		flashes = null;
		smoke = null;
		sparks = null;
		dust = null;
		casings = null;
	}

	// Where and how the hand holds it (GillaHands asks).
	public void Grip(int hand, out Vector3 at, out Quaternion turn)
	{
		Grip(hand, ToyHold.Glock, out at, out turn);
	}

	public void Grip(int hand, ToyHold hold, out Vector3 at, out Quaternion turn)
	{
		// RECOVERY: unsure — gripAt is a field but the build never reads it here.
		turn = Quaternion.AngleAxis(hold.tilt, Vector3.right) * Quaternion.Inverse(Quaternion.Euler(gripTurn));
		at = hold.Offset(hand == 0 ? 1f : -1f, 1f);
	}

	private void Awake()
	{
		if (item == null)
		{
			item = GetComponent<GillaItem>();
		}
		if (item != null)
		{
			item.OwnerOnly = true;
		}
		if (slide != null)
		{
			slideRest = slide.localPosition;
		}
		if (trigger != null)
		{
			triggerRest = trigger.localRotation;
		}
		if (model != null)
		{
			modelRest = model.localPosition;
			modelTurn = model.localRotation;
		}
		if (flashLight != null)
		{
			flashLight.enabled = false;
		}
	}

	private void Update()
	{
		if (item != null && item.Hand >= 0)
		{
			Held();
			if (!wasHeld)
			{
				Sfx.Play(slideSounds, transform.position, 0.8f, 0.97f, 1.03f);
			}
			wasHeld = true;
		}
		else
		{
			wasHeld = false;
			pulled = false;
		}
		if (lightOff > 0f && Time.time >= lightOff)
		{
			lightOff = 0f;
			if (flashLight != null)
			{
				flashLight.enabled = false;
			}
		}
		Settle();
	}

	private void Held()
	{
		float p = Pull(item.Hand);
		if (trigger != null)
		{
			trigger.localRotation = triggerRest * Quaternion.Euler(Mathf.Clamp01(p) * 24f, 0f, 0f);
		}
		if (!pulled && p > 0.75f)
		{
			pulled = true;
			Fire();
		}
		else if (pulled && p < 0.35f)
		{
			pulled = false;
		}
	}

	// How far the holding hand's trigger is in (hand 2: the mouse, on a desktop).
	private static float Pull(int hand)
	{
		if (hand == 0)
		{
			return GillaSticks.Trigger(XRNode.LeftHand);
		}
		if (hand == 2)
		{
			Mouse m = Mouse.current;
			if (m == null)
			{
				return 0f;
			}
			return m.rightButton.isPressed ? 1f : 0f;
		}
		return GillaSticks.Trigger(XRNode.RightHand);
	}

	// Recoil and the slide easing back after a shot; the trigger returning once it's let go of.
	private void Settle()
	{
		recoil = Mathf.MoveTowards(recoil, 0f, Time.deltaTime / 0.16f);
		cycle = Mathf.MoveTowards(cycle, 0f, Time.deltaTime / 0.09f);
		if (model != null)
		{
			float r = recoil;
			float e = r * r * (3f - 2f * r);
			model.localRotation = modelTurn * Quaternion.Euler(-e * kick, 0f, 0f);
			model.localPosition = modelRest + modelTurn * (Vector3.back * (e * kickBack));
		}
		if (slide != null)
		{
			float s = cycle > 0f ? Mathf.Sin((1f - cycle) * (float)Math.PI) : 0f;
			slide.localPosition = slideRest + Vector3.back * (slideTravel * s);
		}
		if (trigger != null && (item == null || item.Hand < 0))
		{
			trigger.localRotation = Quaternion.RotateTowards(trigger.localRotation, triggerRest, Time.deltaTime * 400f);
		}
	}

	private static int WorldMask()
	{
		Player p = Player.Instance;
		if (p != null)
		{
			return p.locomotionEnabledLayers;
		}
		return unchecked((int)0xFFFFE8FB);
	}

	private Vector3 HandPoint(int hand)
	{
		Player p = Player.Instance;
		if (hand == 2 || p == null)
		{
			Camera c = Camera.main;
			return c != null ? c.transform.position : transform.position;
		}
		return hand == 0 ? p.leftHandFollower.position : p.rightHandFollower.position;
	}

	private void Fire()
	{
		if (Time.time - lastShot < fastest)
		{
			return;
		}
		if (Live && !(Object != null && Object.IsValid && Object.HasStateAuthority))
		{
			// Not ours to fire (yet): just the click.
			Sfx.Play(triggerSounds, transform.position, 0.6f, 0.95f, 1.05f);
			return;
		}
		lastShot = Time.time;
		int mask = WorldMask();
		Vector3 way = transform.forward;
		Vector3 from = transform.TransformPoint(muzzle);
		float far = range;
		Vector3 hand = HandPoint(item.Hand);
		Vector3 end;
		Vector3 normal;
		byte hit;
		NetworkApe beast = null;
		NetworkApe ape = null;
		GillaDummy dummy = null;
		GillaCorpse corpse = null;
		MonsterBrain brain = null;
		GillaWounds.Through through = default(GillaWounds.Through);
		Vector3 splatAt = Vector3.zero;
		bool splatHead = false;
		RaycastHit rh;
		if (Physics.Linecast(hand, from, out rh, mask, QueryTriggerInteraction.Ignore))
		{
			// The barrel's in a wall: the shot stops there.
			end = rh.point;
			normal = rh.normal;
			hit = 1;
			far = 0f;
		}
		else
		{
			if (Physics.Raycast(from, way, out rh, range, mask, QueryTriggerInteraction.Ignore))
			{
				hit = 1;
				end = rh.point;
				normal = rh.normal;
				far = rh.distance;
			}
			else
			{
				hit = 0;
				end = from + way * range;
				normal = -way;
			}
			if (far > 0f)
			{
				// Whatever the line goes through before the world: the nearest wins.
				foreach (NetworkApe a in NetworkApe.All)
				{
					if (a == null || a == NetworkApe.Local || a.head == null || !a.isActiveAndEnabled)
					{
						continue;
					}
					if (a.IsMonster)
					{
						if (Splat(a, from, way, ref far, out Vector3 at, out bool head))
						{
							ape = null;
							beast = a;
							splatAt = at;
							splatHead = head;
						}
						continue;
					}
					if (a.tearing == null)
					{
						continue;
					}
					float size = Mathf.Max(a.SizeNow, 0.5f);
					Vector3 mid = a.head.position + Vector3.down * (size * 0.55f);
					if (Skewer(a.tearing, from, way, mid, size * 1.2f, ref far, ref through))
					{
						beast = null;
						ape = a;
					}
				}
				foreach (GillaDummy d in GillaDummy.All)
				{
					if (d == null || d.tearing == null || !d.isActiveAndEnabled)
					{
						continue;
					}
					SkinnedMeshRenderer smr = d.GetComponentInChildren<SkinnedMeshRenderer>();
					if (smr == null)
					{
						continue;
					}
					Bounds b = smr.bounds;
					if (Skewer(d.tearing, from, way, b.center, Mathf.Max(b.extents.magnitude, 0.5f), ref far, ref through))
					{
						beast = null;
						ape = null;
						dummy = d;
					}
				}
				foreach (GillaCorpse c in GillaCorpse.All)
				{
					try
					{
						if (c == null || !c.isActiveAndEnabled)
						{
							continue;
						}
						GillaWounds w = c.Punchable;
						if (w == null)
						{
							continue;
						}
						if (SkewerOn(w, from, way, c.MiddleNow, 1.3f, ref far, ref through))
						{
							dummy = null;
							beast = null;
							ape = null;
							corpse = c;
						}
					}
					catch (Exception e)
					{
						Debug.LogException(e);
					}
				}
				foreach (MonsterBrain m in MonsterBrain.All)
				{
					if (m == null || !m.isActiveAndEnabled || m.Dead || m.Hurt == null || !m.Hurt.Ready)
					{
						continue;
					}
					if (Beast(m, from, way, ref far, ref through))
					{
						corpse = null;
						dummy = null;
						beast = null;
						ape = null;
						brain = m;
					}
				}
			}
		}
		if (beast != null)
		{
			hit = (byte)(splatHead ? 3 : 2);
			end = splatAt;
			normal = way;
		}
		else if (ape != null || dummy != null || corpse != null || brain != null)
		{
			hit = (byte)((through.outSection == GoreSection.Head || through.inSection == GoreSection.Head) ? 3 : 2);
			end = through.outAt;
			normal = way;
		}
		Buzz(item.Hand, 1f, 0.08f);
		Sfx.Play(triggerSounds, transform.position, 0.35f, 0.95f, 1.05f);
		if (Live)
		{
			RPC_Shot(from, way, end, hit, normal);
		}
		else
		{
			Shot(from, way, end, hit, normal);
		}
		if (ape != null && Live)
		{
			RPC_Hole(ape.Owner, (byte)through.inSection, through.inPoint, (byte)through.outSection, through.outPoint, from, way);
			return;
		}
		if (dummy != null)
		{
			// Dummies are opened here, for this player only.
			bool head = through.inSection == GoreSection.Head || through.outSection == GoreSection.Head;
			bool torso = through.inSection == GoreSection.Torso || through.outSection == GoreSection.Torso;
			dummy.Stab(through.inSection, through.inPoint, 0.02f, 32);
			if (head)
			{
				dummy.Stab(through.outSection, through.outPoint, 0.045f, 50);
				GillaWounds.Blowout(through.outAt, way, 0.7f);
			}
			else
			{
				dummy.Stab(through.outSection, through.outPoint, 0.03f, (byte)(torso ? 49 : 48));
			}
			Sfx.Play(head ? headHitSounds : bodyHitSounds, through.outAt, 1f, 0.95f, 1.05f);
			return;
		}
		if (corpse != null)
		{
			if (Live)
			{
				RPC_Body(corpse.Id, (byte)through.inSection, through.inPoint, (byte)through.outSection, through.outPoint, from, way);
				return;
			}
			Opened(corpse, through.inSection, through.inPoint, through.outSection, through.outPoint, way);
			return;
		}
		if (brain != null)
		{
			NetworkObject no = brain.GetComponentInParent<NetworkObject>();
			if (Live && no != null && no.IsValid)
			{
				RPC_Beast(no.Id, (byte)through.inSection, through.inPoint, (byte)through.outSection, through.outPoint, from, way);
				return;
			}
			if (!Live)
			{
				Struck(brain, through.inSection, through.inPoint, through.outSection, through.outPoint, way);
			}
			return;
		}
		if (beast != null && Live)
		{
			RPC_Splat(beast.Owner, splatAt, way, splatHead);
		}
	}

	private static bool Skewer(Dismemberment tear, Vector3 from, Vector3 way, Vector3 mid, float reach, ref float far, ref GillaWounds.Through through)
	{
		try
		{
			GillaWounds w = GillaWounds.On(tear);
			if (w != null)
			{
				return SkewerOn(w, from, way, mid, reach, ref far, ref through);
			}
		}
		catch (Exception e)
		{
			Debug.LogException(e);
		}
		return false;
	}

	private static bool SkewerOn(GillaWounds w, Vector3 from, Vector3 way, Vector3 mid, float reach, ref float far, ref GillaWounds.Through through)
	{
		try
		{
			float t = Vector3.Dot(way, mid - from);
			if (t < -reach || t > far + reach)
			{
				return false;
			}
			if ((mid - (from + way * t)).sqrMagnitude > reach * reach)
			{
				return false;
			}
			float start = Mathf.Max(t - reach, 0f);
			if (!w.SkewerLine(from + way * start, way, t + reach - start, out GillaWounds.Through hit))
			{
				return false;
			}
			float d = Vector3.Dot(way, hit.inAt - from);
			if (d > far)
			{
				return false;
			}
			far = d;
			through = hit;
			return true;
		}
		catch (Exception e)
		{
			Debug.LogException(e);
			return false;
		}
	}

	// A monster: step along the line through its middle, asking its wounds where it's hit.
	private static bool Beast(MonsterBrain brain, Vector3 from, Vector3 way, ref float far, ref GillaWounds.Through through)
	{
		try
		{
			MonsterWounds mw = brain.Hurt;
			if (mw == null || mw.Wounds == null)
			{
				return false;
			}
			Vector3 mid = brain.Middle;
			float s = Mathf.Max(brain.transform.lossyScale.y, 0.5f);
			float r = s * 2.5f;
			float t = Vector3.Dot(way, mid - from);
			if (t < -r || t > far + r)
			{
				return false;
			}
			if ((mid - (from + way * t)).sqrMagnitude > r * r)
			{
				return false;
			}
			float a = Mathf.Max(t - r, 0f);
			float b = Mathf.Min(far, t + r);
			if (a > b)
			{
				return false;
			}
			float first = -1f;
			float last = -1f;
			GoreSection inS = GoreSection.Torso;
			GoreSection outS = GoreSection.Torso;
			Vector3 inP = Vector3.zero;
			Vector3 outP = Vector3.zero;
			for (float d = a; d <= b; d += 0.04f)
			{
				if (mw.Hit(from + way * d, 0.03f, out GoreSection sec, out Vector3 p))
				{
					if (first < 0f)
					{
						first = d;
						inS = sec;
						inP = p;
					}
					last = d;
					outS = sec;
					outP = p;
				}
			}
			if (first < 0f || first > far)
			{
				return false;
			}
			far = first;
			through = new GillaWounds.Through
			{
				inSection = inS,
				outSection = outS,
				inPoint = inP,
				outPoint = outP,
				inAt = from + way * first,
				outAt = from + way * last,
				thick = 0f
			};
			return true;
		}
		catch (Exception e)
		{
			Debug.LogException(e);
			return false;
		}
	}

	// A player who's the monster: hit its body's bounds (shrunk a little), the head when high enough.
	private static bool Splat(NetworkApe ape, Vector3 from, Vector3 way, ref float far, out Vector3 at, out bool head)
	{
		at = Vector3.zero;
		head = false;
		MonsterAvatar mb = ape.MonsterBody;
		if (mb == null || !mb.isActiveAndEnabled)
		{
			return false;
		}
		SkinnedMeshRenderer smr = mb.GetComponentInChildren<SkinnedMeshRenderer>();
		if (smr == null || !smr.enabled)
		{
			return false;
		}
		Bounds b = smr.bounds;
		b.Expand(Mathf.Min(b.size.x, b.size.z) * -0.15f);
		if (!b.IntersectRay(new Ray(from, way), out float dist) || dist > far)
		{
			return false;
		}
		float t = Mathf.Max(dist, Vector3.Dot(way, b.center - from));
		at = from + way * t;
		far = dist;
		head = at.y > b.center.y + b.extents.y + b.size.y * -0.22f;
		return true;
	}

	private static byte Does(GoreSection a, GoreSection b)
	{
		if (a == GoreSection.Head || b == GoreSection.Head)
		{
			return 2;
		}
		return (byte)((a == GoreSection.Torso || b == GoreSection.Torso) ? 1 : 0);
	}

	private static void Buzz(int hand, float amp, float secs)
	{
		XRNode node;
		if (hand == 0)
		{
			node = XRNode.LeftHand;
		}
		else
		{
			if (hand != 1)
			{
				return;
			}
			node = XRNode.RightHand;
		}
		InputDevices.GetDeviceAtXRNode(node).SendHapticImpulse(0u, amp, secs);
	}

	[Rpc(RpcSources.All, RpcTargets.All)]
	public void RPC_Shot(Vector3 from, Vector3 way, Vector3 end, byte hit, Vector3 normal, RpcInfo info = default(RpcInfo))
	{
		if (!Fine(from) || !Fine(way) || !Fine(end) || !Fine(normal) || hit > 3)
		{
			return;
		}
		Shot(from, way.normalized, end, hit, normal.normalized);
	}

	[Rpc(RpcSources.All, RpcTargets.All)]
	public void RPC_Hole(PlayerRef who, byte inS, Vector3 inP, byte outS, Vector3 outP, Vector3 from, Vector3 way, RpcInfo info = default(RpcInfo))
	{
		if (!OnBody(inS, inP) || !OnBody(outS, outP) || !Fine(from) || !Fine(way) || way.sqrMagnitude < 1E-06f)
		{
			return;
		}
		NetworkApe ape = NetworkApe.Find(who);
		if (ape == null || ape.IsMonster || ape.head == null)
		{
			return;
		}
		way = way.normalized;
		bool head = inS == 0 || outS == 0;
		byte does = Does((GoreSection)inS, (GoreSection)outS);
		if (ape.Object != null && ape.Object.IsValid && ape.Object.HasStateAuthority)
		{
			// It's me that's shot.
			Took((GoreSection)inS, inP, (GoreSection)outS, outP, does, way);
			return;
		}
		if (Open(ape.tearing, (GoreSection)inS, inP, (GoreSection)outS, outP, head, way, true, out Vector3 at))
		{
			Sfx.Play(head ? headHitSounds : bodyHitSounds, at, 1f, 0.95f, 1.05f);
		}
	}

	[Rpc(RpcSources.All, RpcTargets.All)]
	public void RPC_Body(int id, byte inS, Vector3 inP, byte outS, Vector3 outP, Vector3 from, Vector3 way, RpcInfo info = default(RpcInfo))
	{
		if (!OnBody(inS, inP) || !OnBody(outS, outP) || !Fine(from) || !Fine(way) || way.sqrMagnitude < 1E-06f)
		{
			return;
		}
		GillaCorpse c = GillaCorpse.Find(id);
		if (c == null)
		{
			return;
		}
		way = way.normalized;
		Opened(c, (GoreSection)inS, inP, (GoreSection)outS, outP, way);
	}

	private void Opened(GillaCorpse c, GoreSection a, Vector3 inP, GoreSection b, Vector3 outP, Vector3 way)
	{
		try
		{
			if (c.Punchable == null)
			{
				return;
			}
			bool head = a == GoreSection.Head || b == GoreSection.Head;
			c.Stab(a, inP, 0.02f, true, false);
			c.Stab(b, outP, head ? 0.045f : 0.03f, true, true);
			Vector3 at = c.WorldOn(b, outP);
			if (head)
			{
				GillaWounds.Blowout(at, way, 0.7f);
			}
			Sfx.Play(head ? headHitSounds : bodyHitSounds, at, 1f, 0.95f, 1.05f);
		}
		catch (Exception e)
		{
			Debug.LogException(e);
		}
	}

	[Rpc(RpcSources.All, RpcTargets.All)]
	public void RPC_Beast(NetworkId who, byte inS, Vector3 inP, byte outS, Vector3 outP, Vector3 from, Vector3 way, RpcInfo info = default(RpcInfo))
	{
		if (!OnBody(inS, inP) || !OnBody(outS, outP) || !Fine(from) || !Fine(way) || way.sqrMagnitude < 1E-06f)
		{
			return;
		}
		NetworkObject no = Runner != null ? Runner.FindObject(who) : null;
		MonsterBrain brain = no != null ? no.GetComponentInChildren<MonsterBrain>() : null;
		if (brain == null)
		{
			return;
		}
		way = way.normalized;
		Struck(brain, (GoreSection)inS, inP, (GoreSection)outS, outP, way);
	}

	private void Struck(MonsterBrain brain, GoreSection a, Vector3 inP, GoreSection b, Vector3 outP, Vector3 way)
	{
		try
		{
			bool notHead = a != GoreSection.Head && b != GoreSection.Head;
			MonsterWounds mw = brain.Hurt;
			GillaWounds gw = mw != null ? mw.Wounds : null;
			Vector3 at = gw != null ? gw.WorldOn(b, outP) : brain.Middle;
			float harm = !notHead ? monsterHeadHarm : ((a == GoreSection.Torso || b == GoreSection.Torso) ? monsterHarm : monsterLimbHarm);
			brain.Stabbed(harm, a, inP);
			if (mw != null && (b != a || (outP - inP).sqrMagnitude > 0.01f))
			{
				mw.Stabbed(b, outP);
			}
			if (gw != null)
			{
				gw.Burst(b, outP);
			}
			GillaWounds.Blowout(at, way, notHead ? 0.3f : 0.8f);
			Sfx.Play(notHead ? bodyHitSounds : headHitSounds, at, 1f, 0.9f, 1f);
		}
		catch (Exception e)
		{
			Debug.LogException(e);
		}
	}

	[Rpc(RpcSources.All, RpcTargets.All)]
	public void RPC_Splat(PlayerRef who, Vector3 at, Vector3 way, NetworkBool head, RpcInfo info = default(RpcInfo))
	{
		if (!Fine(at) || !Fine(way) || way.sqrMagnitude < 1E-06f)
		{
			return;
		}
		NetworkApe ape = NetworkApe.Find(who);
		if (ape == null || !ape.IsMonster || ape.head == null)
		{
			return;
		}
		way = way.normalized;
		GillaWounds.Blowout(at, way, head ? 0.8f : 0.35f);
		Sfx.Play(head ? headHitSounds : bodyHitSounds, at, 1f, 0.9f, 1f);
	}

	private static bool Fine(Vector3 v)
	{
		return float.IsFinite(v.x) && float.IsFinite(v.y) && float.IsFinite(v.z);
	}

	// A wound on one of the body's sections, at a real point near it.
	private static bool OnBody(byte section, Vector3 point)
	{
		return section <= 5 && Fine(point) && point.sqrMagnitude < 100f;
	}

	// I'm shot: open my copies, buzz both hands; the body knocks me, the head kills me.
	private void Took(GoreSection a, Vector3 inP, GoreSection b, Vector3 outP, byte does, Vector3 way)
	{
		KillCam kc = KillCam.Local;
		if (MonsterPlayer.IsMonster || kc == null || kc.IsDying)
		{
			return;
		}
		NetworkBootstrap nb = NetworkBootstrap.Instance;
		DismemberGroup g = nb != null ? nb.tearing : null;
		Vector3 at = transform.position;
		bool any = false;
		if (g != null && g.copies != null)
		{
			foreach (Dismemberment copy in g.copies)
			{
				if (Open(copy, a, inP, b, outP, does == 2, way, false, out Vector3 where) && !any)
				{
					any = true;
					at = where;
				}
			}
		}
		if (any)
		{
			Sfx.Play(does == 2 ? headHitSounds : bodyHitSounds, at, 1f, 0.95f, 1.05f);
		}
		Buzz(0, 0.8f, 0.12f);
		Buzz(1, 0.8f, 0.12f);
		if (does == 1)
		{
			kc.Punched();
		}
		else if (does == 2)
		{
			kc.Die(false);
		}
	}

	private static bool Open(Dismemberment copy, GoreSection a, Vector3 inP, GoreSection b, Vector3 outP, bool head, Vector3 way, bool blowout, out Vector3 at)
	{
		at = Vector3.zero;
		try
		{
			GillaWounds w = GillaWounds.On(copy);
			if (w == null)
			{
				return false;
			}
			w.AddSoon(a, inP, 0.02f, false);
			w.AddSoon(b, outP, head ? 0.045f : 0.03f, true);
			at = w.WorldOn(b, outP);
			if (head && blowout)
			{
				GillaWounds.Blowout(at, way, 0.7f);
			}
			return true;
		}
		catch (Exception e)
		{
			Debug.LogException(e);
			return false;
		}
	}

	// The shot as everyone sees it: bang, flash, smoke, a casing out of the port, sparks and dust off the world.
	private void Shot(Vector3 from, Vector3 way, Vector3 end, byte hit, Vector3 normal)
	{
		recoil = 1f;
		cycle = 1f;
		Loud(from);
		Effects();
		float rnd = UnityEngine.Random.Range(0.85f, 1.15f);
		if (flashes != null)
		{
			ParticleSystem.EmitParams e = default(ParticleSystem.EmitParams);
			e.position = from + way * 0.03f;
			e.velocity = way * 0.4f;
			e.startLifetime = 0.05f;
			e.rotation = UnityEngine.Random.Range(0f, 360f);
			ParticleSystem.EmitParams big = e;
			big.startSize = UnityEngine.Random.Range(0.11f, 0.16f);
			flashes.Emit(big, 1);
			e.position = from + way * 0.09f;
			e.startSize = UnityEngine.Random.Range(0.06f, 0.09f);
			flashes.Emit(e, 1);
		}
		if (flashLight != null)
		{
			flashLight.enabled = true;
			lightOff = Time.time + 0.04f;
		}
		if (smoke != null)
		{
			for (int i = 0; i < 5; i++)
			{
				ParticleSystem.EmitParams e = default(ParticleSystem.EmitParams);
				e.position = from + way * UnityEngine.Random.Range(0.01f, 0.06f);
				e.velocity = way * UnityEngine.Random.Range(0.25f, 0.7f) + UnityEngine.Random.insideUnitSphere * 0.08f + Vector3.up * 0.05f;
				e.startLifetime = UnityEngine.Random.Range(0.9f, 1.5f);
				e.startSize = UnityEngine.Random.Range(0.025f, 0.05f);
				e.rotation = UnityEngine.Random.Range(0f, 360f);
				smoke.Emit(e, 1);
			}
		}
		if (casings != null)
		{
			Transform t = transform;
			ParticleSystem.EmitParams e = default(ParticleSystem.EmitParams);
			e.position = t.TransformPoint(port);
			e.velocity = (t.right * 1.7f + t.up * 1.3f + t.forward * -0.3f) * rnd + UnityEngine.Random.insideUnitSphere * 0.25f;
			e.startLifetime = 2.5f;
			e.startSize3D = new Vector3(0.009f, 0.0095f, 0.009f);
			e.rotation3D = t.rotation.eulerAngles + new Vector3(90f, 0f, 0f);
			e.angularVelocity3D = UnityEngine.Random.insideUnitSphere * 1400f;
			casings.Emit(e, 1);
			StartCoroutine(Lands(t.TransformPoint(port) + Vector3.down * 0.9f, UnityEngine.Random.Range(0.45f, 0.7f)));
		}
		if (hit != 1)
		{
			return;
		}
		Vector3 n = normal;
		if (sparks != null)
		{
			Vector3 off = way + n * (-2f * Vector3.Dot(way, n));
			Vector3 at = end + n * 0.01f;
			for (int i = 0; i < 9; i++)
			{
				ParticleSystem.EmitParams e = default(ParticleSystem.EmitParams);
				e.position = at;
				Vector3 v = off + UnityEngine.Random.insideUnitSphere * 0.7f;
				float m = v.magnitude;
				v = m > 1E-05f ? v / m : Vector3.zero;
				e.velocity = v * UnityEngine.Random.Range(1.5f, 5f);
				e.startLifetime = UnityEngine.Random.Range(0.15f, 0.4f);
				e.startSize = UnityEngine.Random.Range(0.003f, 0.006f);
				sparks.Emit(e, 1);
			}
		}
		if (dust != null)
		{
			Vector3 at = end + n * 0.02f;
			for (int i = 0; i < 6; i++)
			{
				ParticleSystem.EmitParams e = default(ParticleSystem.EmitParams);
				e.position = at;
				e.velocity = (n + UnityEngine.Random.insideUnitSphere * 0.5f) * UnityEngine.Random.Range(0.3f, 0.9f);
				e.startLifetime = UnityEngine.Random.Range(0.6f, 1.2f);
				e.startSize = UnityEngine.Random.Range(0.04f, 0.09f);
				e.rotation = UnityEngine.Random.Range(0f, 360f);
				dust.Emit(e, 1);
			}
		}
	}

	private IEnumerator Lands(Vector3 at, float after)
	{
		yield return new WaitForSeconds(after);
		Sfx.Play(casingSounds, at, 0.55f, 0.92f, 1.08f);
	}

	// The bang, on its own source: heard far (hearFrom), on this side of the backrooms only.
	private void Loud(Vector3 at)
	{
		if (shotSounds == null || shotSounds.Length == 0 || !GillaBackroomsSwitch.OnYourSide(at))
		{
			return;
		}
		AudioClip clip = shotSounds[UnityEngine.Random.Range(0, shotSounds.Length)];
		if (clip == null)
		{
			return;
		}
		GameObject go = new GameObject("GlockShot");
		go.transform.position = at;
		AudioSource src = go.AddComponent<AudioSource>();
		src.clip = clip;
		GillaAudioVolume.Route(src, GillaAudioVolume.Kind.Sfx);
		src.volume = shotVolume;
		src.pitch = UnityEngine.Random.Range(0.96f, 1.04f);
		src.spatialBlend = 1f;
		src.minDistance = 2f;
		src.maxDistance = hearFrom;
		src.rolloffMode = AudioRolloffMode.Logarithmic;
		src.dopplerLevel = 0f;
		src.Play();
		UnityEngine.Object.Destroy(go, clip.length / src.pitch + 0.1f);
	}

	// The shared particle systems, made once (first shot) from this pistol's materials.
	private void Effects()
	{
		if (flashes == null && flashMaterial != null)
		{
			flashes = Particles("GlockFlash", flashMaterial, 24);
			ParticleSystem.ColorOverLifetimeModule col = flashes.colorOverLifetime;
			col.enabled = true;
			Gradient g = new Gradient();
			g.SetKeys(new GradientColorKey[]
			{
				new GradientColorKey(new Color(1f, 0.93f, 0.75f, 1f), 0f),
				new GradientColorKey(new Color(1f, 0.55f, 0.18f, 1f), 1f)
			}, new GradientAlphaKey[]
			{
				new GradientAlphaKey(1f, 0f),
				new GradientAlphaKey(0f, 1f)
			});
			col.color = g;
		}
		if (smoke == null && smokeMaterial != null)
		{
			smoke = Particles("GlockSmoke", smokeMaterial, 80);
			ParticleSystem.ColorOverLifetimeModule col = smoke.colorOverLifetime;
			col.enabled = true;
			Gradient g = new Gradient();
			g.SetKeys(new GradientColorKey[]
			{
				new GradientColorKey(new Color(0.8f, 0.8f, 0.8f, 1f), 0f),
				new GradientColorKey(new Color(0.65f, 0.65f, 0.65f, 1f), 1f)
			}, new GradientAlphaKey[]
			{
				new GradientAlphaKey(0.35f, 0f),
				new GradientAlphaKey(0.15f, 0.4f),
				new GradientAlphaKey(0f, 1f)
			});
			col.color = g;
			ParticleSystem.SizeOverLifetimeModule size = smoke.sizeOverLifetime;
			size.enabled = true;
			size.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.Linear(0f, 1f, 1f, 3.5f));
			ParticleSystem.LimitVelocityOverLifetimeModule limit = smoke.limitVelocityOverLifetime;
			limit.enabled = true;
			limit.limit = 100f;
			limit.drag = 2.5f;
			ParticleSystem.MainModule main = smoke.main;
			main.gravityModifier = -0.02f;
		}
		if (sparks == null && sparkMaterial != null)
		{
			sparks = Particles("GlockSparks", sparkMaterial, 120);
			ParticleSystem.MainModule main = sparks.main;
			main.gravityModifier = 1.1f;
			ParticleSystem.ColorOverLifetimeModule col = sparks.colorOverLifetime;
			col.enabled = true;
			Gradient g = new Gradient();
			g.SetKeys(new GradientColorKey[]
			{
				new GradientColorKey(new Color(1f, 0.95f, 0.8f, 1f), 0f),
				new GradientColorKey(new Color(1f, 0.6f, 0.2f, 1f), 0.5f),
				new GradientColorKey(new Color(0.9f, 0.3f, 0.05f, 1f), 1f)
			}, new GradientAlphaKey[]
			{
				new GradientAlphaKey(1f, 0f),
				new GradientAlphaKey(1f, 0.6f),
				new GradientAlphaKey(0f, 1f)
			});
			col.color = g;
			ParticleSystemRenderer r = sparks.GetComponent<ParticleSystemRenderer>();
			r.renderMode = ParticleSystemRenderMode.Stretch;
			r.velocityScale = 0.016f;
			r.lengthScale = 1.5f;
		}
		if (dust == null && dustMaterial != null)
		{
			dust = Particles("GlockDust", dustMaterial, 80);
			ParticleSystem.ColorOverLifetimeModule col = dust.colorOverLifetime;
			col.enabled = true;
			Gradient g = new Gradient();
			g.SetKeys(new GradientColorKey[]
			{
				new GradientColorKey(new Color(0.72f, 0.68f, 0.62f, 1f), 0f),
				new GradientColorKey(new Color(0.6f, 0.58f, 0.55f, 1f), 1f)
			}, new GradientAlphaKey[]
			{
				new GradientAlphaKey(0.6f, 0f),
				new GradientAlphaKey(0f, 1f)
			});
			col.color = g;
			ParticleSystem.SizeOverLifetimeModule size = dust.sizeOverLifetime;
			size.enabled = true;
			size.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.Linear(0f, 1f, 1f, 2.2f));
			ParticleSystem.LimitVelocityOverLifetimeModule limit = dust.limitVelocityOverLifetime;
			limit.enabled = true;
			limit.limit = 100f;
			limit.drag = 3f;
			ParticleSystem.MainModule main = dust.main;
			main.gravityModifier = 0.05f;
		}
		if (casings == null && brassMaterial != null && casingMesh != null)
		{
			casings = Particles("GlockCasings", brassMaterial, 40);
			ParticleSystem.MainModule main = casings.main;
			main.gravityModifier = 1f;
			main.startSize3D = true;
			main.startRotation3D = true;
			ParticleSystem.CollisionModule hits = casings.collision;
			hits.enabled = true;
			hits.type = ParticleSystemCollisionType.World;
			hits.quality = ParticleSystemCollisionQuality.Low;
			hits.collidesWith = WorldMask();
			hits.bounce = 0.35f;
			hits.dampen = 0.45f;
			hits.radiusScale = 0.5f;
			ParticleSystem.LimitVelocityOverLifetimeModule limit = casings.limitVelocityOverLifetime;
			limit.enabled = true;
			limit.limit = 100f;
			limit.drag = 0.4f;
			ParticleSystemRenderer r = casings.GetComponent<ParticleSystemRenderer>();
			r.renderMode = ParticleSystemRenderMode.Mesh;
			r.mesh = casingMesh;
			r.alignment = ParticleSystemRenderSpace.World;
			r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
		}
	}

	private static ParticleSystem Particles(string name, Material material, int most)
	{
		GameObject go = new GameObject(name);
		ParticleSystem ps = go.AddComponent<ParticleSystem>();
		ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
		ParticleSystem.MainModule main = ps.main;
		main.playOnAwake = false;
		main.simulationSpace = ParticleSystemSimulationSpace.World;
		main.startSpeed = 0f;
		main.maxParticles = most;
		ParticleSystem.EmissionModule emission = ps.emission;
		emission.enabled = false;
		ParticleSystem.ShapeModule shape = ps.shape;
		shape.enabled = false;
		ParticleSystemRenderer r = go.GetComponent<ParticleSystemRenderer>();
		r.sharedMaterial = material;
		r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
		r.receiveShadows = false;
		return ps;
	}

}
