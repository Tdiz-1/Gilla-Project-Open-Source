// ORIGINAL PROJECT ATTRIBUTION
// Please preserve the original developer credits and attribution.
// This project contains substantial restoration, development,
// optimization, and implementation work by the credited developer.
// Future modifications and contributions should retain existing
// attribution and acknowledge the original work.

// Reconstructed for the restored project from the newer build's metadata (no method bodies survived).
// The Pickaxe monster's own pick, as a thing in the world (Gilla_Item_MonsterPick: a GillaItem, a
// GillaPickaxe and this). While you play the Pickaxe (For), MonsterPlayer keeps one in its right hand
// (Keep, every frame): made on the network for you (GillaSpawnables.monsterPick) and held, fitted to the
// pick the monster's model holds (Fit: its spike along the model's spike, SpikeTip/SpikeBase in the
// hand bone's own space, measured off the model: the pick of Monster_Pickaxe_Pick, skinned to hand_R), so
// the pickaxe's stabs, scratches and holes land where the pick you see is. It's fierce (Fierce: deep
// in an ape's head it kills them; deep anywhere else it holds them on the pick, to pry or tear out). It's never seen itself: the model shows the pick. Let go of, or once
// you're not the Pickaxe (Disarm), it's taken out of the room; one left lying (yours or another's) goes a
// moment after.
using Fusion;
using UnityEngine;

public class MonsterPick : MonoBehaviour
{
	// The model's pick in its hand bone's space (hand_R of Monster_Pickaxe; the pick mesh's own space).
	internal static readonly Vector3 SpikeTip = new Vector3(0.0448f, 0.4263f, 0.4321f);

	internal static readonly Vector3 SpikeBase = new Vector3(0f, 0.465f, 0.06f);

	private static readonly Vector3 EdgeTip = new Vector3(-0.0585f, 0.3889f, -0.5186f);

	private static readonly Vector3 EdgeBase = new Vector3(0f, 0.465f, -0.06f);

	private static readonly Vector3 Balance = new Vector3(-0.005f, 0.335f, -0.036f);

	private const float LetLieFor = 1.5f;     // s a monster pick lies loose before it's taken away
	private const float MakeAgainAfter = 2f;  // s before another is made, when one couldn't be

	private GillaItem item;

	private GillaPickaxe pick;

	private float fitted;

	private float unheldSince = -1f;

	private Renderer[] looks;

	private bool removing;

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

	[RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
	private static void ResetStatics()
	{
		yours = null;
		yourHand = null;
		tryAgainAt = 0f;
		handOn = null;
		handFound = null;
	}

	private void Awake()
	{
		item = GetComponent<GillaItem>();
		pick = GetComponent<GillaPickaxe>();
		looks = GetComponentsInChildren<Renderer>(true);
		if (item != null)
		{
			item.ForMonsters = true;
			item.recycles = false;
		}
		if (pick != null)
		{
			Fierce(pick);
		}
		Hide();
	}

	// The monster's pick is fierce: deep in an ape's head it's their end, deep elsewhere it holds them (GillaPickaxe.Fierce), and it flings bodies off it.
	private static void Fierce(GillaPickaxe p)
	{
		if (p == null)
		{
			return;
		}
		p.fierce = true;
		p.fierceKillsAt = Mathf.Clamp01(p.fierceKillsAt > 0f ? p.fierceKillsAt : 0.45f);
	}

	// Lines it up with the model's pick in the hand: its spike on the model's spike (its tip on the
	// model's tip, its handle along the model's), as big as the model's spike.
	private void Fit(Transform hand)
	{
		if (hand == null || pick == null)
		{
			return;
		}
		Vector3 tipW = hand.TransformPoint(SpikeTip);
		Vector3 baseW = hand.TransformPoint(SpikeBase);
		Vector3 spikeW = tipW - baseW;
		Vector3 upW = hand.TransformDirection(Vector3.up);
		Vector3 spikeL = pick.spikeTip - pick.spikeBase;
		if (spikeW.sqrMagnitude < 1e-8f || spikeL.sqrMagnitude < 1e-8f || upW.sqrMagnitude < 1e-8f)
		{
			return;
		}
		Quaternion model = Quaternion.LookRotation(spikeW.normalized, upW.normalized);
		Quaternion own = Quaternion.LookRotation(spikeL.normalized, Vector3.up);
		Quaternion turn = model * Quaternion.Inverse(own);
		float scale = Mathf.Clamp(spikeW.magnitude / spikeL.magnitude, 0.25f, 4f);
		Transform t = transform;
		if (Mathf.Abs(t.localScale.x - scale) > 0.001f)
		{
			t.localScale = Vector3.one * scale;
		}
		// in someone too: the pickaxe pins itself there after, where the hand is saying how it's levered
		Vector3 at = tipW - turn * (pick.spikeTip * scale);
		t.SetPositionAndRotation(at, turn);
		fitted = Time.time;
	}

	private static MonsterAvatar handOn;
	private static Transform handFound;

	// The monster's right hand bone (hand_R) on that body: where its pick is held.
	public static Transform HandOf(MonsterAvatar worn)
	{
		if (worn == null)
		{
			return null;
		}
		if (worn == handOn && handFound != null)
		{
			return handFound;
		}
		handOn = worn;
		handFound = null;
		foreach (Transform t in worn.GetComponentsInChildren<Transform>(true))
		{
			if (t.name == "hand_R")
			{
				handFound = t;
				break;
			}
		}
		return handFound;
	}

	// Where its head balances, in the world (for the throw's spin: MonsterPickThrow).
	internal static Vector3 BalanceIn(Transform hand)
	{
		return hand != null ? hand.TransformPoint(Balance) : Vector3.zero;
	}

	// The model's chisel edge, in the world.
	internal static Vector3 EdgeIn(Transform hand, out Vector3 edgeBase)
	{
		edgeBase = hand != null ? hand.TransformPoint(EdgeBase) : Vector3.zero;
		return hand != null ? hand.TransformPoint(EdgeTip) : Vector3.zero;
	}

	private void Update()
	{
		Hide();
		if (item == null)
		{
			return;
		}
		if (this == yours)
		{
			if (yourHand == null)
			{
				return;
			}
			if (item.Hand < 0 && item.Mine && !item.Gone)
			{
				item.Take(1);
			}
			if (MonsterPickThrow.Busy && pick != null)
			{
				// it's flying (the model's pick is the one thrown): nothing it lands on
				pick.Rest(0.15f);
			}
			Fit(yourHand);
			unheldSince = -1f;
			return;
		}
		// Not in the monster's hand (let go, or another player's): taken away once it's lain a moment.
		if (item.Hand >= 0 && !item.Mine)
		{
			unheldSince = -1f;
			return;
		}
		if (unheldSince < 0f)
		{
			unheldSince = Time.time;
		}
		if (item.Mine && Time.time - unheldSince > LetLieFor)
		{
			Remove(this);
		}
	}

	// Never seen: the monster's model shows its pick.
	private void Hide()
	{
		if (looks == null)
		{
			return;
		}
		for (int i = 0; i < looks.Length; i++)
		{
			Renderer r = looks[i];
			if (r != null && r.enabled)
			{
				r.enabled = false;
			}
		}
	}

	private static void Remove(MonsterPick p)
	{
		if (p == null || p.removing)
		{
			return;
		}
		if (p == yours)
		{
			yours = null;
		}
		p.transform.localScale = Vector3.one;
		GillaItem gi = p.item;
		if (gi != null && gi.Net != null && gi.Net.Live)
		{
			if (gi.Mine)
			{
				p.removing = true;
				gi.Net.RemoveFromRoom();
			}
			return;
		}
		p.removing = true;
		Destroy(p.gameObject);
	}

	// Kept in the monster's right hand: made if there's none (on the network, as yours), fitted to it.
	public static void Keep(Transform hand)
	{
		yourHand = hand;
		if (hand == null)
		{
			return;
		}
		if (yours != null && (yours.item == null || yours.item.Gone || yours.item.Swallowed))
		{
			Remove(yours);
			yours = null;
		}
		if (yours != null)
		{
			return;
		}
		if (Time.time < tryAgainAt)
		{
			return;
		}
		tryAgainAt = Time.time + MakeAgainAfter;
		GillaSpawnables sp = GillaSpawnables.Get();
		GameObject prefab = sp != null ? sp.monsterPick : null;
		if (prefab == null)
		{
			return;
		}
		Vector3 at = hand.position;
		Quaternion turn = hand.rotation;
		GameObject made = null;
		NetworkBootstrap boot = NetworkBootstrap.Instance;
		NetworkRunner runner = boot != null ? boot.Runner : null;
		NetworkObject net;
		if (runner != null && runner.IsRunning && prefab.TryGetComponent<NetworkObject>(out net))
		{
			if (boot.Joining)
			{
				return;
			}
			NetworkObject o = null;
			try
			{
				o = runner.Spawn(net, at, turn, null, (r, s) =>
				{
					Rigidbody b = s.GetComponent<Rigidbody>();
					if (b != null) b.isKinematic = true;
				});
			}
			catch (System.Exception e)
			{
				Debug.LogWarning("[MonsterPick] couldn't make the pick: " + e.Message);
			}
			made = o != null ? o.gameObject : null;
		}
		else
		{
			made = Instantiate(prefab, at, turn);
			made.name = prefab.name;
		}
		MonsterPick p = made != null ? made.GetComponent<MonsterPick>() : null;
		if (p == null)
		{
			return;
		}
		yours = p;
		Fierce(p.pick);
		if (p.item != null)
		{
			p.item.Take(1);
		}
		if (p.pick != null)
		{
			p.pick.Rest(0.3f);
		}
		p.Fit(hand);
	}

	// You're not the Pickaxe now: your pick's taken away.
	public static void Disarm()
	{
		yourHand = null;
		if (yours != null)
		{
			MonsterPick p = yours;
			yours = null;
			if (p.item != null && p.item.Hand >= 0 && p.item.Mine)
			{
				p.item.Release(Vector3.zero, Vector3.zero);
			}
			Remove(p);
		}
	}
}
