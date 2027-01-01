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
using System.Reflection;
using Fusion;
using UnityEngine;
using UnityEngine.XR;

// The school court's basketball (a GillaItem): bounces off the floor, rim and backboard with their own
// bounce and sound, can be slapped by an open hand (dribbling, tipping), is kept on the court (pushed back
// off the doorways, put back at the court's spot if it gets out, and taken over by the room's master if it's
// left outside), sounds its bounces and catches for balls other players move, and is hidden when someone
// else's ball is off the court.
[RequireComponent(typeof(GillaItem))]
[DefaultExecutionOrder(100)]
public class GillaBasketball : MonoBehaviour
{
	public float radius = 0.12f;

	[Range(0f, 0.95f)]
	public float floorBounce;

	[Range(0f, 0.95f)]
	public float boardBounce;

	[Range(0f, 0.95f)]
	public float rimBounce;

	public float leastBounce = 0.3f;

	public float throwScale;

	public float fastest;

	public float slapLeast;

	[Range(0f, 1f)]
	public float slapBounce = 0.45f;

	public AudioClip[] bounceSounds;

	public AudioClip[] rimSounds;

	public AudioClip[] boardSounds;

	public AudioClip[] catchSounds;

	public static readonly List<GillaBasketball> All = new List<GillaBasketball>();

	private SphereCollider shape;

	private NetworkTransform net;

	private Renderer[] renderers;

	// Its velocity going into this physics step (what a bounce reflects).
	private Vector3 before;

	private Vector3 lastAt;

	private Vector3 going;

	private readonly Vector3[] handAt = new Vector3[2];

	private readonly Collider[] touching = new Collider[16];

	private float soundCool;

	private float slapCool;

	private float outFor;

	private bool struck;

	private bool wasHeld;

	private bool wasOthers;

	private bool hidden;

	private bool seenOnce;

	private int solid;

	public GillaItem Item { get; private set; }

	public bool Live => Item != null && Item.Net != null && Item.Net.Live;

	private void Awake()
	{
		Item = GetComponent<GillaItem>();
		shape = GetComponent<SphereCollider>();
		net = GetComponent<NetworkTransform>();
		renderers = GetComponentsInChildren<Renderer>();
		solid = ~LayerMask.GetMask("TransparentFX", "Ignore Raycast", "Water", "UI", "PlayerRig", "FirstPerson", "MirrorOnly", "Buttons", "Apes");
	}

	private void Start()
	{
		SetThrowing(Item, Thrown);
		Rigidbody body = Item.Body;
		body.maxDepenetrationVelocity = 2f;
		body.inertiaTensorRotation = Quaternion.identity;
		// A hollow ball: 2/3 m r^2 about every axis.
		body.inertiaTensor = Vector3.one * (body.mass * 0.6666667f * radius * radius);
	}

	private void OnEnable()
	{
		All.Add(this);
		Application.onBeforeRender += Draw;
	}

	private void OnDisable()
	{
		All.Remove(this);
		Application.onBeforeRender -= Draw;
	}

	private void FixedUpdate()
	{
		Rigidbody body = Item.Body;
		if (body.isKinematic)
		{
			before = Vector3.zero;
			return;
		}
		Vector3 v = body.linearVelocity;
		GillaBasketballCourt court = GillaBasketballCourt.Instance;
		if (court != null)
		{
			Vector3 off = OffTheDoorways(court, body.position, v);
			if ((off - v).sqrMagnitude >= 0.00273437f)
			{
				body.linearVelocity = off;
				v = off;
			}
		}
		before = v + Physics.gravity * Time.fixedDeltaTime;
	}

	// Turns back whatever part of v carries it further out of the court than the court lets it be (doorways).
	public Vector3 OffTheDoorways(GillaBasketballCourt court, Vector3 at, Vector3 v)
	{
		Vector3 d = at - court.Within(at, 0f);
		for (int i = 0; i < 3; i++)
		{
			if (d[i] * v[i] > 0f)
			{
				v[i] *= -0.6f;
			}
		}
		return v;
	}

	private void OnCollisionEnter(Collision hit)
	{
		Rigidbody body = Item.Body;
		if (!Item.Mine || body.isKinematic)
		{
			return;
		}
		int n = hit.contactCount;
		float into = 0f;
		Vector3 way = Vector3.up;
		Vector3 at = transform.position;
		// The contact it hit hardest.
		for (int i = 0; i < n; i++)
		{
			ContactPoint c = hit.GetContact(i);
			float s = -Vector3.Dot(c.normal, before);
			if (s - into >= 0f)
			{
				into = s;
				way = c.normal;
				at = c.point;
			}
		}
		if (into <= 0f)
		{
			return;
		}
		GillaBasketballCourt court = GillaBasketballCourt.Instance;
		GillaBasketballCourt.On on = court != null ? court.What(at) : GillaBasketballCourt.On.Floor;
		body.linearVelocity = Bounced(body.linearVelocity, way, into, on);
		Sound(on, at, into);
	}

	// v bounced off a surface facing way that it hit at into: what it keeps of into depends on what it hit.
	public Vector3 Bounced(Vector3 v, Vector3 way, float into, GillaBasketballCourt.On on)
	{
		if (leastBounce > into)
		{
			return v;
		}
		float bounce = on == GillaBasketballCourt.On.Rim ? rimBounce : (on == GillaBasketballCourt.On.Board ? boardBounce : floorBounce);
		return v + way * (bounce * into - Vector3.Dot(v, way));
	}

	private void Sound(GillaBasketballCourt.On on, Vector3 at, float speed)
	{
		if (speed < 0.35f || soundCool > 0f)
		{
			return;
		}
		soundCool = 0.05f;
		AudioClip[] clips = on == GillaBasketballCourt.On.Rim ? rimSounds : (on == GillaBasketballCourt.On.Board ? boardSounds : bounceSounds);
		float volume = Mathf.Clamp(speed / 7f, 0.05f, 1f);
		Sfx.Play(clips, at, volume, 0.96f, 1.05f);
	}

	// How it leaves a hand: a little faster than thrown, never past fastest (a slap's own speed is kept).
	private Vector3 Thrown(Vector3 velocity)
	{
		Clear();
		if (struck)
		{
			return velocity;
		}
		Vector3 v = velocity * throwScale;
		if (v.sqrMagnitude > fastest * fastest)
		{
			v = v.normalized * fastest;
		}
		return v;
	}

	// Moves it out of anything it's sunk into (up to four goes).
	private void Clear()
	{
		Vector3 at = transform.position;
		Rigidbody body = Item != null ? Item.Body : null;
		for (int go = 0; go < 4; go++)
		{
			int n = Physics.OverlapSphereNonAlloc(at, radius, touching, solid, QueryTriggerInteraction.Ignore);
			if (n < 1)
			{
				break;
			}
			bool moved = false;
			for (int i = 0; i < n; i++)
			{
				Collider c = touching[i];
				if (c == null || c.attachedRigidbody == body)
				{
					continue;
				}
				if (!Physics.ComputePenetration(shape, at, transform.rotation, c, c.transform.position, c.transform.rotation, out Vector3 dir, out float dist))
				{
					continue;
				}
				if (dist < 0.0001f)
				{
					continue;
				}
				at += dir * (dist + 0.002f);
				moved = true;
			}
			if (!moved)
			{
				break;
			}
		}
		transform.position = at;
	}

	private void LateUpdate()
	{
		float dt = Time.deltaTime;
		if (dt <= 0f)
		{
			return;
		}
		soundCool -= dt;
		slapCool -= dt;
		GillaBasketballCourt court = GillaBasketballCourt.Instance;
		if (court != null)
		{
			Keep(court, dt);
		}
		Hear(court, dt);
		Slap(dt);
	}

	// Keeps it on the court.
	private void Keep(GillaBasketballCourt court, float dt)
	{
		int hand = Item.Hand;
		bool mine = Item.Mine;
		Vector3 at;
		if (!mine && hand < 0)
		{
			// Someone else's loose ball: if it's left off the court, the room's master takes it over.
			Item.Pinned = false;
			at = transform.position;
			if (court.Inside(at, 1f))
			{
				outFor = 0f;
				return;
			}
			outFor += dt;
			if (outFor < 2f || !Live)
			{
				return;
			}
			if (!Item.Net.Runner.IsSharedModeMasterClient)
			{
				return;
			}
			outFor = 0f;
			Item.Net.TakeOver();
			return;
		}
		// While the court's off it stays put.
		Item.Pinned = hand < 0 && !court.isActiveAndEnabled;
		at = transform.position;
		if (court.Inside(at, hand >= 0 ? 0.3f : 0.15f))
		{
			return;
		}
		if (hand >= 0)
		{
			GillaHands.Drop(Item);
		}
		bool near = court.Inside(at, 1.5f);
		Vector3 to;
		Vector3 velocity;
		if (near)
		{
			// Just off the court: back to its edge, still moving (but not out the doorways).
			to = court.Within(at, radius + 0.02f);
			if (hand >= 0 || Item.Body.isKinematic)
			{
				velocity = to - at;
				if (velocity.sqrMagnitude > 1f)
				{
					velocity = velocity.normalized;
				}
			}
			else
			{
				velocity = OffTheDoorways(court, at, Item.Body.linearVelocity);
			}
		}
		else
		{
			// Well off it: back to the court's spot, still.
			to = court.Spot;
			velocity = Vector3.zero;
		}
		Put(to, velocity);
		if (near || !Live)
		{
			return;
		}
		NetworkObject obj = Item.Net.Object;
		if (obj == null || !obj.HasStateAuthority || net == null)
		{
			return;
		}
		net.Teleport(to, transform.rotation);
	}

	private void Put(Vector3 to, Vector3 velocity)
	{
		transform.position = to;
		Item.Body.position = to;
		lastAt = to;
		going = velocity;
		if (Item.Body.isKinematic)
		{
			return;
		}
		Item.Body.linearVelocity = velocity;
		Item.Body.angularVelocity = Vector3.zero;
	}

	// For a ball moved by someone else: works out how it moves, and sounds its bounces and catches.
	private void Hear(GillaBasketballCourt court, float dt)
	{
		Vector3 at = transform.position;
		int hand = Item.Hand;
		bool others = Item.HeldByOther;
		Vector3 v;
		if (Item.Body.isKinematic)
		{
			v = seenOnce ? (at - lastAt) / dt : Vector3.zero;
		}
		else
		{
			v = Item.Body.linearVelocity;
		}
		if ((hand >= 0 && !wasHeld) || (others && !wasOthers))
		{
			// Caught.
			float volume = Mathf.Clamp(going.magnitude * 0.125f, 0.2f, 0.9f);
			Sfx.Play(catchSounds, at, volume, 0.95f, 1.06f);
		}
		else if (hand < 0 && !Item.Mine && !wasHeld && !others && !wasOthers && going.sqrMagnitude > 0.25f)
		{
			// A sudden turn of a ball in flight is a bounce (a jump of 25 m/s or more is a teleport).
			if (v.magnitude < 25f && going.magnitude < 25f)
			{
				Vector3 dv = v - going;
				float hard = dv.magnitude;
				if (hard > 1.3f)
				{
					Vector3 way = dv / hard;
					Vector3 on = at - way * radius;
					GillaBasketballCourt.On what = court != null ? court.What(on) : GillaBasketballCourt.On.Floor;
					Sound(what, on, hard / 1.8f);
				}
			}
		}
		lastAt = at;
		going = v;
		wasHeld = hand >= 0;
		wasOthers = others;
		seenOnce = true;
	}

	// An open hand that sweeps through the ball slaps it.
	private void Slap(float dt)
	{
		GillaItem item = Item;
		bool can = item.Hand < 0 && !item.HeldByOther && !item.Pinned && !hidden && slapCool <= 0f;
		// RECOVERY: unsure — the build also tests a flag on a static object (likely a menu being open); not here.
		float reach = radius + (MonsterPlayer.IsMonster ? 0.15f : 0.05f);
		for (int i = 0; i < 2; i++)
		{
			Vector3 from = handAt[i];
			Vector3 to = GillaHands.HandPoint(i);
			handAt[i] = to;
			XRNode node = i == 0 ? XRNode.LeftHand : XRNode.RightHand;
			if (!can)
			{
				continue;
			}
			if (GillaHands.Holding(i) != null)
			{
				continue;
			}
			// A gripping hand catches rather than slaps (a monster's always slaps).
			if (!MonsterPlayer.IsMonster && GillaSticks.Grip(node) > 0.3f)
			{
				continue;
			}
			if (!Struck(from, to, dt, transform.position, going, reach, out Vector3 velocity, out float hard))
			{
				continue;
			}
			slapCool = 0.2f;
			if (!item.Mine || item.Body.isKinematic)
			{
				// Not ours (or held still): take it over and let it go with the slap.
				struck = true;
				if (item.Net != null)
				{
					item.Net.TakeOver();
				}
				item.Release(velocity, Vector3.zero);
				struck = false;
			}
			else
			{
				item.Body.linearVelocity = velocity;
				item.Body.WakeUp();
			}
			going = velocity;
			Sfx.Play(catchSounds, transform.position, Mathf.Clamp(hard / 6f, 0.25f, 1f), 0.95f, 1.06f);
			InputDevice device = InputDevices.GetDeviceAtXRNode(node);
			device.SendHapticImpulse(0u, Mathf.Clamp(hard * 0.125f, 0.2f, 0.8f), 0.05f);
			can = false;
		}
	}

	// Whether a hand going from..to in dt hits the ball (at ball, going ballGoing) within reach; if so, the
	// ball's new velocity and how hard it was hit.
	public bool Struck(Vector3 from, Vector3 to, float dt, Vector3 ball, Vector3 ballGoing, float reach, out Vector3 velocity, out float hard)
	{
		Vector3 d = to - from;
		Vector3 hv = d / dt;
		velocity = ballGoing;
		hard = 0f;
		// A hand faster than 25 m/s is a tracking jump, not a slap.
		if (hv.sqrMagnitude > 625f)
		{
			return false;
		}
		float t = 1f;
		float dd = d.sqrMagnitude;
		if (dd > 1E-08f)
		{
			t = Mathf.Clamp01(Vector3.Dot(ball - from, d) / dd);
		}
		Vector3 closest = from + d * t;
		Vector3 off = ball - closest;
		float dist2 = off.sqrMagnitude;
		if (dist2 > reach * reach)
		{
			return false;
		}
		// Pushed away from the hand; right on it, the way the hand goes.
		Vector3 way;
		float len = Mathf.Sqrt(dist2);
		if (dist2 > 0.0001f && len > 1E-05f)
		{
			way = off / len;
		}
		else
		{
			float speed = hv.magnitude;
			way = speed > 1E-05f ? hv / speed : Vector3.up;
		}
		hard = Vector3.Dot(hv - ballGoing, way);
		if (hard < slapLeast)
		{
			return false;
		}
		Vector3 v = ballGoing + way * (hard * (1f + slapBounce));
		if (v.sqrMagnitude > fastest * fastest)
		{
			v = v.normalized * fastest;
		}
		velocity = v;
		return true;
	}

	// Someone else's loose ball off the court isn't drawn.
	[BeforeRenderOrder(100)]
	private void Draw()
	{
		GillaBasketballCourt court = GillaBasketballCourt.Instance;
		bool hide = false;
		if (court != null && !Item.Mine && Item.Hand < 0)
		{
			hide = !court.Inside(transform.position, 1f);
		}
		if (hidden == hide)
		{
			return;
		}
		hidden = hide;
		for (int i = 0; i < renderers.Length; i++)
		{
			if (renderers[i] != null)
			{
				renderers[i].forceRenderingOff = hide;
			}
		}
		Item.enabled = !hide;
	}

	// RECOVERY: stand-in — the build sets GillaItem.Throwing (a Func<Vector3, Vector3> that shapes a throw). The
	// project's GillaItem may not have it yet; it's set by name so it works as soon as GillaItem gets it.
	private static void SetThrowing(GillaItem item, Func<Vector3, Vector3> shape)
	{
		if (item == null)
		{
			return;
		}
		FieldInfo f = typeof(GillaItem).GetField("Throwing", BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);
		if (f != null && f.FieldType == typeof(Func<Vector3, Vector3>))
		{
			f.SetValue(item, shape);
		}
	}
}
