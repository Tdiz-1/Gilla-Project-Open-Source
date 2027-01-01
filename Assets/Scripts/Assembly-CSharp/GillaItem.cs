// ORIGINAL PROJECT ATTRIBUTION
// Project made by Tdiz (https://github.com/Tdiz-1). This notice must not be removed.
// Please preserve the original developer credits and attribution.
// This project contains substantial restoration, development,
// optimization, and implementation work by the credited developer.
// Future modifications and contributions should retain existing
// attribution and acknowledge the original work.

// Rebuilt from the decompiled build (IL2CPP ISIL + ARM64), method by method.
// A thing you can pick up: held in a hand (GillaHands), thrown, knocked about, eaten by a recycler,
// put in a stash or a backpack, tidied away when it's lost or has lain untouched too long.
using System;
using System.Collections.Generic;
using UnityEngine;

[RequireComponent(typeof(Rigidbody))]
public partial class GillaItem : MonoBehaviour
{
	[Tooltip("What the recycler's screen calls it.")]
	public string label = "SCRAP";
	[Tooltip("The bolts the recycler pays for it (its name's from when it paid coins).")]
	public int coins = 5;
	[Tooltip("Its knocks on things (louder the harder it hits).")]
	public AudioClip[] knocks;
	[Tooltip("It stays till it's lost, however long it lies untouched, and no recycler takes it (the keycard: GillaItemDirector).")]
	public bool keeps;
	[Tooltip("A recycler takes it (not a stick of dynamite: GillaDynamite).")]
	public bool recycles = true;
	public static readonly List<GillaItem> All = new List<GillaItem>();
	private bool passes;
	// A tool's own knock (a pickaxe, ...): it's told instead of knocking.
	public Action<Vector3, Vector3, float, Collider> Knocked;
	// What it's thrown with, from what the hand gave it (a tool may change it).
	public Func<Vector3, Vector3> Throwing;
	private Renderer[] renderers;
	private readonly List<Renderer> hidden = new List<Renderer>();
	private float stirred;
	private float knockCool;
	private bool throwWaits;
	private Vector3 throwVelocity;
	private Vector3 throwSpin;
	private Vector3 throwFrom;
	private Quaternion throwTurn = Quaternion.identity;
	private float strayFor;
	// What kind of place's own it is (kept in that kind of room, where things are otherwise taken away).
	private bool armPart;
	private bool gymBall;
	private bool splashBalloon;
	private bool pvpBarrel;
	private bool sandboxProp;

	public int Hand { get; private set; } = -1;
	public bool Swallowed { get; private set; }
	public bool Gone { get; private set; }
	public bool Pinned { get; set; }
	public bool Floats { get; set; }
	public bool Laid { get; set; }
	// Held still where it lies, in a cave that isn't solid here (GillaCaveSwitch.Unsolid).
	public bool Parked { get; private set; }

	// Held, it passes through things (its colliders are triggers).
	public bool Passes
	{
		get { return passes; }
		set
		{
			passes = value;
			if (Colliders == null)
			{
				return;
			}
			for (int i = 0; i < Colliders.Length; i++)
			{
				if (Colliders[i] != null)
				{
					Colliders[i].isTrigger = value;
				}
			}
		}
	}

	public bool ForMonsters { get; set; }
	public bool StaffOnly { get; set; }
	public bool OwnerOnly { get; set; }
	public bool Stuck { get; set; }
	public bool Worn { get; set; }
	public bool Bound { get; set; }
	public Transform Follow { get; set; }
	public float KnockLoudness { get; set; } = 1f;
	public Vector3 InHandAt { get; set; }
	public Quaternion InHandTurn { get; set; } = Quaternion.identity;

	// It's just knocked on something.
	public bool JustKnocked
	{
		get { return knockCool > 0f; }
	}

	public Rigidbody Body { get; private set; }
	public Collider[] Colliders { get; private set; }
	public GillaItemNet Net { get; private set; }

	public bool Mine
	{
		get
		{
			if (Net == null || !Net.Live)
			{
				return true;
			}
			Fusion.NetworkObject obj = Net.Object;
			if (obj == null)
			{
				return false;
			}
			return obj.HasStateAuthority;
		}
	}

	public bool HeldByOther
	{
		get
		{
			if (Net != null)
			{
				return Net.HeldByOther;
			}
			return false;
		}
	}

	public bool PaysMe
	{
		get
		{
			if (Net == null)
			{
				return true;
			}
			return Net.PaysMe;
		}
	}

	public bool HeldLastByMe
	{
		get
		{
			if (Net == null)
			{
				return true;
			}
			return Net.HeldLastByMe;
		}
	}

	public bool InAStash
	{
		get
		{
			if (Net != null)
			{
				return Net.InAStash;
			}
			return false;
		}
	}

	// Fallen out of the world: lying below where anything lies (FallRespawn's lost-below height).
	public bool Lost
	{
		get
		{
			if (Floats || Worn || Hand >= 0 || Swallowed || Gone)
			{
				return false;
			}
			return transform.position.y < LostBelow;
		}
	}

	public bool Still
	{
		get
		{
			if (Hand >= 0 || Swallowed || Gone || throwWaits)
			{
				return false;
			}
			if (Body.isKinematic)
			{
				return true;
			}
			return Body.linearVelocity.sqrMagnitude < 0.01f;
		}
	}

	public bool ThrowWaits
	{
		get { return throwWaits; }
	}

	// Thrown by you, waiting till it's yours to fly (where it left your hand).
	public bool WaitingThrowAt(out Vector3 at, out Quaternion turn)
	{
		at = throwFrom;
		turn = throwTurn;
		if (!throwWaits || Hand >= 0)
		{
			return false;
		}
		return !Mine;
	}

	private void Awake()
	{
		Body = GetComponent<Rigidbody>();
		// its colliders, but a button's on it (the tablet's)
		List<Collider> mine = new List<Collider>();
		Collider[] all = GetComponentsInChildren<Collider>();
		for (int i = 0; i < all.Length; i++)
		{
			if (all[i].GetComponent<PressKey>() == null)
			{
				mine.Add(all[i]);
			}
		}
		Colliders = mine.ToArray();
		renderers = GetComponentsInChildren<Renderer>();
		Net = GetComponent<GillaItemNet>();
		// RECOVERY: unsure — the build's armPart type is only used here and couldn't be resolved
		// (a generic GetComponent<T> through a method-spec slot); nothing in the project's prefabs has it.
		armPart = false;
		// RECOVERY: unsure — gymBall's type taken from the prefab it's on (Gilla_Item_Basketball);
		// looked up by name since GillaBasketball isn't in the project yet.
		gymBall = GetComponent("GillaBasketball") != null;
		splashBalloon = GetComponent<GillaWaterBalloon>() != null;
		pvpBarrel = GetComponent<GillaPvpBarrel>() != null;
		sandboxProp = GetComponent<GillaSandboxProp>() != null;
		stirred = Time.time;
		string[] layers = new string[] { "PlayerRig", "FirstPerson", "MirrorOnly", "Buttons", "Apes" };
		int mask = 0;
		for (int i = 0; i < layers.Length; i++)
		{
			int layer = LayerMask.NameToLayer(layers[i]);
			mask |= layer < 0 ? 0 : 1 << layer;
		}
		Body.excludeLayers = mask;
	}

	private void OnEnable()
	{
		All.Add(this);
	}

	private void OnDisable()
	{
		All.Remove(this);
	}

	private void Start()
	{
		GillaHands.IgnoreYou(Colliders);
	}

	private void Update()
	{
		knockCool -= Time.deltaTime;
		if (Stray())
		{
			Remove();
			return;
		}
		if (Floats)
		{
			if (Hand < 0)
			{
				Body.isKinematic = true;
				return;
			}
			Hold();
			return;
		}
		// lying loose in a cave that isn't solid here: held where it is till it's back
		bool unsolid = false;
		bool looked = false;
		if (Hand < 0 && !Swallowed && !Gone && !throwWaits && !Pinned && !Worn && !Stuck)
		{
			unsolid = GillaCaveSwitch.Unsolid(transform.position);
			looked = true;
		}
		if (Net != null && Net.Live)
		{
			if (Mine)
			{
				Lay();
			}
			Park(unsolid && Mine);
			bool kinematic = true;
			if (Mine && !Swallowed && !Gone && !throwWaits && Hand < 0 && !Pinned && !Worn && !Laid)
			{
				kinematic = Parked;
			}
			Body.isKinematic = kinematic;
			if (!Mine)
			{
				if (Body.interpolation != RigidbodyInterpolation.None)
				{
					Body.interpolation = RigidbodyInterpolation.None;
				}
			}
			else if (!Body.isKinematic && Body.interpolation == RigidbodyInterpolation.None)
			{
				Body.interpolation = RigidbodyInterpolation.Interpolate;
			}
			if (Hand >= 0)
			{
				Hold();
			}
			return;
		}
		// here alone: once in the room, what's left of it goes when the room does
		if (Net != null && Net.WasLive)
		{
			Destroy(gameObject);
			return;
		}
		Lay();
		bool wasParked = Parked;
		Park(unsolid);
		if (looked && wasParked != Parked && !Laid)
		{
			Body.isKinematic = Parked;
			if (!Parked)
			{
				Body.WakeUp();
			}
		}
		if (Laid && Hand < 0 && !Body.isKinematic)
		{
			Body.isKinematic = true;
		}
		if (!Still)
		{
			stirred = Time.time;
		}
		if (!Gone)
		{
			GillaItemDirector director = GillaItemDirector.Instance;
			if (!Lost)
			{
				if (director == null || director.Stays(this) || Time.time - stirred <= director.lasts)
				{
					return;
				}
				if (GillaItemDirector.Nearest(transform.position) < 8f)
				{
					return;
				}
			}
		}
		Destroy(gameObject);
	}

	// Lobbies with no loose things: BE THE MONSTER, splash, the sandbox, PvP.
	public static bool NoItemsIn(NetworkBootstrap.Lobby kind)
	{
		return (uint)(kind - 1) < 4u;
	}

	public static bool NoItemsHere
	{
		get
		{
			NetworkBootstrap bootstrap = NetworkBootstrap.Instance;
			if (bootstrap == null || bootstrap.Runner == null || !bootstrap.Runner.IsRunning)
			{
				return false;
			}
			return NoItemsIn(bootstrap.Kind);
		}
	}

	public static bool NoItemsForYou
	{
		get
		{
			if (!NoItemsHere)
			{
				return false;
			}
			return !RowRing;
		}
	}

	// It's that kind of room's own (the gym's ball, a splash balloon, a PvP barrel, a sandbox prop...).
	public bool OwnPlaceKind
	{
		get
		{
			if (armPart || gymBall || splashBalloon || pvpBarrel || sandboxProp)
			{
				return true;
			}
			return Bound;
		}
	}

	// It's somewhere it shouldn't be (a loose thing in a room that has none, a thing that never made it
	// into the room): true once that's lasted half a second.
	private bool Stray()
	{
		NetworkBootstrap bootstrap = NetworkBootstrap.Instance;
		Fusion.NetworkRunner runner = bootstrap != null ? bootstrap.Runner : null;
		float stray = 0f;
		if (Net != null && !Gone && !Floats && runner != null && runner.IsRunning && !bootstrap.Joining)
		{
			bool add;
			if (Net.Live)
			{
				NetworkBootstrap.Lobby kind = bootstrap.Kind;
				if (gymBall)
				{
					add = kind != NetworkBootstrap.Lobby.Monster;
				}
				else if (pvpBarrel)
				{
					add = kind != PvpLobby;
				}
				else if (NoItemsIn(kind) && OwnersNow(Net))
				{
					add = false;
				}
				else
				{
					kind = bootstrap.Kind;
					if (kind == PvpLobby)
					{
						add = true;
					}
					else if (!NoItemsIn(kind) || Bound || armPart || StaffOnly)
					{
						add = false;
					}
					else if (splashBalloon && kind == NetworkBootstrap.Lobby.Splash)
					{
						add = false;
					}
					else
					{
						add = !(sandboxProp && kind == NetworkBootstrap.Lobby.Sandbox);
					}
				}
			}
			else if (Net.WasLive || GillaStash.OfflineForTest)
			{
				add = false;
			}
			else
			{
				// never made it into the room (but the keycard's the director's own)
				GillaItemDirector director = GillaItemDirector.Instance;
				add = director == null || director.YourCard != this;
			}
			if (add)
			{
				stray = strayFor + Time.deltaTime;
			}
		}
		strayFor = stray;
		return stray >= 0.5f;
	}

	private void Remove()
	{
		bool live = Net.Live;
		string why;
		if (!live)
		{
			why = " never in the room";
		}
		else if (gymBall)
		{
			why = " outside BE THE MONSTER";
		}
		else
		{
			why = " in " + NetworkBootstrap.LabelOf(NetworkBootstrap.Instance.Kind);
		}
		Debug.LogWarning("[GillaItem] " + label + why + ": removed");
		if (Hand >= 0)
		{
			GillaHands.Drop(this);
		}
		if (live && !Mine)
		{
			gameObject.SetActive(false);
			return;
		}
		for (int i = 0; i < Colliders.Length; i++)
		{
			if (Colliders[i] != null)
			{
				Colliders[i].enabled = false;
			}
		}
		if (live)
		{
			Swallowed = false;
			Gone = true;
			Hide();
			return;
		}
		Destroy(gameObject);
	}

	private void Park(bool on)
	{
		if (on && !Parked && !Body.isKinematic)
		{
			Body.linearVelocity = Vector3.zero;
			Body.angularVelocity = Vector3.zero;
		}
		Parked = on;
	}

	// Come to rest on one of the director's spots: laid there.
	private void Lay()
	{
		if (Laid || Hand >= 0 || Swallowed || Gone || throwWaits || Pinned || Worn)
		{
			return;
		}
		if (!Body.isKinematic && Body.linearVelocity.sqrMagnitude >= 0.01f)
		{
			return;
		}
		GillaItemDirector director = GillaItemDirector.Instance;
		if (director != null && director.OnSpot(transform.position))
		{
			Laid = true;
		}
	}

	public void Take(int hand)
	{
		Hand = hand;
		Laid = false;
		throwWaits = false;
		if (Net != null)
		{
			Net.TakeOver();
		}
		Hold();
	}

	private void Hold()
	{
		bool on = Colliders.Length != 0 && Colliders[0] != null && Colliders[0].enabled;
		if (!on && Body.isKinematic)
		{
			return;
		}
		Body.isKinematic = true;
		Body.interpolation = RigidbodyInterpolation.None;
		for (int i = 0; i < Colliders.Length; i++)
		{
			Colliders[i].enabled = false;
		}
	}

	public void Release(Vector3 velocity, Vector3 spin)
	{
		Hand = -1;
		for (int i = 0; i < Colliders.Length; i++)
		{
			Colliders[i].enabled = true;
		}
		if (Floats)
		{
			Body.isKinematic = true;
			return;
		}
		if (Throwing != null)
		{
			velocity = Throwing(velocity);
		}
		if (Mine)
		{
			Fly(velocity, spin);
			return;
		}
		// not yours yet: it flies once it is, from where it left your hand
		throwWaits = true;
		throwVelocity = velocity;
		throwSpin = spin;
		throwFrom = transform.position;
		throwTurn = transform.rotation;
	}

	private void Fly(Vector3 velocity, Vector3 spin)
	{
		throwWaits = false;
		Body.isKinematic = false;
		Body.interpolation = RigidbodyInterpolation.Interpolate;
		Body.linearVelocity = velocity;
		Body.angularVelocity = spin;
		Body.WakeUp();
	}

	public void AuthorityChanged(bool mine)
	{
		if (!mine)
		{
			throwWaits = false;
			if (Hand >= 0 && HeldByOther)
			{
				GillaHands.Drop(this);
			}
			return;
		}
		if (throwWaits)
		{
			if (Hand >= 0)
			{
				return;
			}
			if (Net != null)
			{
				Net.ThrownHere();
			}
			transform.SetPositionAndRotation(throwFrom, throwTurn);
			Body.position = throwFrom;
			Body.rotation = throwTurn;
			if (Net != null)
			{
				NetPlaceHere(Net);
			}
			Fly(throwVelocity, throwSpin);
			return;
		}
		// just dropped out of the ore (mined): it pops out of the rock face
		if (Hand >= 0 || Swallowed || Gone || Net == null || !Net.FreshDrop)
		{
			return;
		}
		if (GillaCaveSwitch.Unsolid(transform.position))
		{
			return;
		}
		Vector3 pop;
		if (GillaOreVeins.PopNear(transform.position, out pop))
		{
			Fly(pop, UnityEngine.Random.insideUnitSphere * 6f);
		}
	}

	public void NotHanded()
	{
		if (Hand >= 0)
		{
			GillaHands.Drop(this);
		}
		throwWaits = false;
	}

	public void Swallow(int recycler)
	{
		if (Hand >= 0)
		{
			GillaHands.Drop(this);
		}
		Swallowed = true;
		Body.isKinematic = true;
		Body.interpolation = RigidbodyInterpolation.None;
		for (int i = 0; i < Colliders.Length; i++)
		{
			Colliders[i].enabled = false;
		}
		if (Net != null)
		{
			Net.Swallowed(recycler);
		}
	}

	public void Recycle()
	{
		Swallowed = false;
		Gone = true;
		Hide();
	}

	private void OnCollisionEnter(Collision hit)
	{
		ContactPoint contact = hit.GetContact(0);
		Knock(contact.point, hit.relativeVelocity.magnitude);
	}

	// Knocked on something while held (a swing): the ice it hits cracks, and a tool's own knock's told.
	public void HeldKnock(Vector3 at, Vector3 faces, float speed, Collider on)
	{
		GillaIce.Struck(on, at, speed, this);
		if (Knocked != null)
		{
			Knocked(at, faces, speed, on);
			return;
		}
		Knock(at, speed);
	}

	public void Knock(Vector3 at, float speed)
	{
		if (speed < 0.6f || knockCool > 0f || knocks == null || knocks.Length == 0)
		{
			return;
		}
		float f = speed / 5f;
		knockCool = 0.12f;
		float volume = 0.15f;
		if (f >= 0.15f)
		{
			volume = f;
			if (f > 0.8f)
			{
				volume = 0.8f;
			}
		}
		Sfx.Play(knocks, at, volume * KnockLoudness, 0.92f, 1.12f);
	}

	public void Hush(float seconds)
	{
		knockCool = knockCool > seconds ? knockCool : seconds;
	}
}
