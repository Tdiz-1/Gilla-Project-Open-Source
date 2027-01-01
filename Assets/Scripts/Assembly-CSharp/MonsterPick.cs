// ORIGINAL PROJECT ATTRIBUTION
// Project made by Tdiz (https://github.com/Tdiz-1). This notice must not be removed.
// Please preserve the original developer credits and attribution.
// This project contains substantial restoration, development,
// optimization, and implementation work by the credited developer.
// Future modifications and contributions should retain existing
// attribution and acknowledge the original work.

// Rebuilt from the decompiled newest build (ISIL + ARM64 disassembly of MonsterPick).
// The Pickaxe monster's own pick, as a thing in the world (Gilla_Item_MonsterPick: a GillaItem, a
// GillaPickaxe and this). While you play the Pickaxe (For), MonsterPlayer keeps one bound to its right
// hand (Keep, every frame): made on the network for you (GillaSpawnables.monsterPick), bound to hand 1
// with the hand bone to follow (GillaItem.Follow: GillaPickaxe sits itself there), and its spike, edge
// and balance put in the hand bone's own space (Fit), so the pickaxe's stabs, scratches and holes land
// where the pick the model holds is. It's fierce (Fierce). It's never seen or touched itself (Awake: no
// renderers, no colliders, kinematic): the model shows the pick. The build has no throw: the pick never
// leaves the hand. Let go of, or once you're not the Pickaxe (Disarm), it's taken out of the room; one
// left lying (not bound to a hand) goes 1.5 s after.
using Fusion;
using UnityEngine;

public class MonsterPick : MonoBehaviour
{
	// The model's pick in its hand bone's space (hand_R of Monster_Pickaxe), at a hand scale of 1.
	internal static readonly Vector3 SpikeTip = new Vector3(-0.058f, 0.389f, -0.519f);

	internal static readonly Vector3 SpikeBase = new Vector3(-0.025f, 0.455f, -0.09f);

	internal static readonly Vector3 EdgeTip = new Vector3(0.04f, 0.4f, 0.432f);

	internal static readonly Vector3 EdgeBase = new Vector3(0f, 0.46f, 0.09f);

	internal static readonly Vector3 Balance = new Vector3(0f, 0.43f, 0f);

	private GillaItem item;

	private GillaPickaxe pick;

	private float fitted;   // the hand scale it was last fitted at

	private float unheldSince = -1f;

	private static MonsterPick yours;

	private static Transform yourHand;

	private static float tryAgainAt;

	// The pick in your hand while you play the Pickaxe, or null.
	public static GillaPickaxe Yours
	{
		get { return yours != null ? yours.pick : null; }
	}

	// Whether a monster holds one: the Pickaxe.
	public static bool For(MonsterCatalog.Entry e)
	{
		return e != null && e.name == "Pickaxe";
	}

	private void Awake()
	{
		item = GetComponent<GillaItem>();
		pick = GetComponent<GillaPickaxe>();
		if (pick != null)
		{
			pick.wet = null;
			Fierce(pick);
		}
		// never seen, never touched: the model's pick is what's seen
		Renderer[] looks = GetComponentsInChildren<Renderer>(true);
		for (int i = 0; i < looks.Length; i++)
		{
			if (looks[i] != null)
			{
				looks[i].enabled = false;
			}
		}
		Collider[] solid = GetComponentsInChildren<Collider>(true);
		for (int i = 0; i < solid.Length; i++)
		{
			if (solid[i] != null)
			{
				solid[i].enabled = false;
			}
		}
		Rigidbody body = GetComponent<Rigidbody>();
		if (body != null)
		{
			body.isKinematic = true;
			body.useGravity = false;
			body.interpolation = RigidbodyInterpolation.None;
		}
		if (item != null)
		{
			item.recycles = false;
			item.enabled = false;
		}
	}

	// The monster's pick is fierce (GillaPickaxe.Fierce): it goes in easily, far and holds hard.
	private static void Fierce(GillaPickaxe p)
	{
		if (p == null)
		{
			return;
		}
		p.fierce = true;
		p.stabSpeed = 1f;
		p.inLine = 0.3f;
		p.hardSpeed = 4.5f;
		p.knockSpeed = 1.8f;
		p.reach = 0.06f;
		p.firstIn = new Vector2(0.04f, 0.22f);
		p.countsAt = 0.025f;
		p.holeRadius = 0.04f;
		p.chiselRadius = 0.045f;
		// RECOVERY: the build also sets two GillaPickaxe floats the project lacks (offsets 0x154 and 0x158,
		// defaults 0.4 and 0.3, between chiselRadius and pushRate) to 0.12 each.
		p.pushRate = 0.6f;
		p.pullRate = 3f;
		p.leverMost = 35f;
		p.bodyLeverMost = 60f;
		p.yanksAt = 0.35f;
		p.bodyYanksAt = 0.6f;
		p.monsterHarm = 70f;
		p.monsterHeadHarm = 200f;
		p.loudness = 0.85f;
	}

	// Its spike, edge and balance put where the model's are, in the hand bone's space at the hand's scale
	// (it sits on the hand bone itself, at a scale of 1). Only when the hand's scale has changed.
	private void Fit(Transform hand)
	{
		float s = 1f;
		if (hand != null)
		{
			s = hand.lossyScale.x;
			if (s <= 0f)
			{
				return;
			}
		}
		if (Mathf.Abs(fitted - s) < 0.005f)
		{
			return;
		}
		fitted = s;
		pick.spikeTip = SpikeTip * s;
		pick.spikeBase = SpikeBase * s;
		pick.edgeTip = EdgeTip * s;
		pick.edgeBase = EdgeBase * s;
		pick.balance = Balance * s;
		transform.localScale = Vector3.one;
	}

	private void Update()
	{
		if (item == null || !item.Mine)
		{
			return;
		}
		if (item.Hand >= 0 && item.Bound)
		{
			unheldSince = -1f;
			return;
		}
		// yours, but not bound to a hand: taken away once it's lain a moment
		float now = Time.time;
		if (unheldSince < 0f)
		{
			unheldSince = now;
			return;
		}
		if (now - unheldSince > 1.5f)
		{
			Remove(this);
		}
	}

	private static void Remove(MonsterPick p)
	{
		if (p == null)
		{
			return;
		}
		GillaItemNet net = p.item != null ? p.item.Net : null;
		if (net != null && net.Live)
		{
			// on the network: despawned by whoever has it (no one else's is destroyed here)
			NetworkObject o = net.Object;
			// RECOVERY: unsure — the build checks a NetworkObject flag and one more bool before despawning; read as valid and state authority.
			if (o != null && o.IsValid && o.HasStateAuthority && net.Runner != null)
			{
				net.Runner.Despawn(o);
			}
			return;
		}
		Destroy(p.gameObject);
	}

	// Kept bound to the monster's right hand: made if there's none, or if yours isn't in that hand.
	public static void Keep(Transform hand)
	{
		if (hand == null)
		{
			return;
		}
		if (yours != null && yours.item != null && !yours.item.Gone && yourHand == hand)
		{
			if (GillaHands.Holding(1) == yours.item)
			{
				yours.Fit(hand);
				return;
			}
		}
		if (Time.time < tryAgainAt)
		{
			return;
		}
		tryAgainAt = Time.time + 1f;
		Disarm();
		GillaSpawnables sp = GillaSpawnables.Get();
		GameObject prefab = sp != null ? sp.monsterPick : null;
		if (prefab == null)
		{
			return;
		}
		GameObject made = null;
		NetworkBootstrap boot = NetworkBootstrap.Instance;
		NetworkRunner runner = boot != null ? boot.Runner : null;
		if (runner != null && runner.IsRunning)
		{
			if (boot.Joining)
			{
				return;
			}
			NetworkObject net;
			if (!prefab.TryGetComponent<NetworkObject>(out net))
			{
				return;
			}
			NetworkObject o = runner.Spawn(net, hand.position, hand.rotation, null, GillaItemNet.Made(GillaItemNet.Maker.Game, null));
			if (o != null)
			{
				made = o.gameObject;
			}
		}
		else
		{
			made = Instantiate(prefab, hand.position, hand.rotation);
		}
		if (made == null)
		{
			return;
		}
		MonsterPick p = made.GetComponent<MonsterPick>();
		if (p == null)
		{
			Destroy(made);
			return;
		}
		p.Fit(hand);
		p.item.Follow = hand;
		if (GillaHands.Bind(1, p.item))
		{
			yours = p;
			yourHand = hand;
			return;
		}
		Remove(p);
	}

	// You're not the Pickaxe now: your pick's let go of and taken away.
	public static void Disarm()
	{
		if (yours == null)
		{
			return;
		}
		if (yours.item != null)
		{
			GillaHands.Unbind(yours.item);
		}
		Remove(yours);
		yours = null;
		yourHand = null;
	}

	// RECOVERY: kept for project callers (not in build) — MonsterPlayer.part2 finds the hand bone with it.
	public static Transform HandOf(MonsterAvatar worn)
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
}
