// ORIGINAL PROJECT ATTRIBUTION
// Project made by Tdiz (https://github.com/Tdiz-1). This notice must not be removed.
// Please preserve the original developer credits and attribution.
// This project contains substantial restoration, development,
// optimization, and implementation work by the credited developer.
// Future modifications and contributions should retain existing
// attribution and acknowledge the original work.

// RECOVERED: rebuilt from the decompiled build (IL2CPP / Cpp2IL ISIL). Logic follows the shipped code.
using Fusion;
using UnityEngine;

// The school court in BE THE MONSTER rooms: keeps exactly one networked basketball in the room
// (the shared-mode master client spawns it, extras are despawned), drops a local-only ball when
// offline, and tells the ball what it hit (floor, rim or backboard) and where the court ends.
[DefaultExecutionOrder(-50)]
public class GillaBasketballCourt : MonoBehaviour
{
	public enum On
	{
		Floor = 0,
		Rim = 1,
		Board = 2
	}

	public GameObject ball;

	public GameObject shown;

	public Bounds area;

	public Transform[] hoops = new Transform[0];

	private NetworkRunner joined;

	private float joinedAt;

	private float offlineFor;

	private float nextLook;

	private GameObject local;

	public static GillaBasketballCourt Instance { get; private set; }

	public Vector3 Spot => transform.position;

	private void Awake()
	{
		Instance = this;
		// The ball as it lies in the scene is only a stand-in for the editor.
		if (shown != null)
		{
			shown.SetActive(false);
		}
	}

	private void OnDestroy()
	{
		if (Instance == this)
		{
			Instance = null;
		}
	}

	private void OnDisable()
	{
		ClearLocal();
		offlineFor = 0f;
	}

	private void ClearLocal()
	{
		if (local != null)
		{
			Object.Destroy(local);
		}
		local = null;
	}

	public bool Inside(Vector3 at, float slack)
	{
		Bounds b = area;
		b.Expand(slack + slack);
		return b.Contains(at);
	}

	public Vector3 Within(Vector3 at, float radius)
	{
		Bounds b = area;
		b.Expand(radius * -2f);
		return b.ClosestPoint(at);
	}

	public On What(Vector3 at)
	{
		if (hoops == null)
		{
			return On.Floor;
		}
		for (int i = 0; i < hoops.Length; i++)
		{
			Transform hoop = hoops[i];
			if (hoop == null)
			{
				continue;
			}
			Vector3 p = hoop.InverseTransformPoint(at);
			if (Mathf.Abs(p.x) > 1f || p.y < 2.8f || p.y > 4.1f || p.z < 0.3f || p.z > 2f)
			{
				continue;
			}
			// Close in front of the hoop is the backboard; further out, the rim (or the board above it).
			if (p.z <= 1.24f)
			{
				return On.Board;
			}
			return p.y >= 3.2f ? On.Board : On.Rim;
		}
		return On.Floor;
	}

	private void Update()
	{
		NetworkBootstrap boot = NetworkBootstrap.Instance;
		NetworkRunner runner = boot != null ? boot.Runner : null;
		if (runner != null && runner.IsRunning)
		{
			offlineFor = 0f;
			ClearLocal();
			if (boot.Joining || boot.Kind != NetworkBootstrap.Lobby.Monster)
			{
				joined = null;
				return;
			}
			if (runner != joined)
			{
				joined = runner;
				joinedAt = Time.time;
			}
			if (Time.time < nextLook)
			{
				return;
			}
			nextLook = Time.time + 1f;
			if (KeepOne(runner))
			{
				return;
			}
			if (!runner.IsSharedModeMasterClient)
			{
				return;
			}
			// Give the room a moment to send its own ball before making one.
			if (Time.time - joinedAt < 5f)
			{
				return;
			}
			Make(runner);
			return;
		}
		joined = null;
		if (boot != null && boot.Joining)
		{
			offlineFor = 0f;
			return;
		}
		offlineFor += Time.deltaTime;
		if (local != null || ball == null)
		{
			return;
		}
		if (offlineFor >= 2f)
		{
			local = Object.Instantiate(ball, Spot, Quaternion.identity);
		}
	}

	// Keeps the live ball with the lowest network id and gets rid of the rest; true if one is kept.
	private static bool KeepOne(NetworkRunner runner)
	{
		// RECOVERY: the build walks GillaBasketball's static list of balls; here the live GillaItems that are
		// GillaBasketballs (GillaBasketball.Live) are walked instead.
		GillaItem keep = null;
		uint keepId = 0u;
		for (int i = 0; i < GillaItem.All.Count; i++)
		{
			GillaItem b = GillaItem.All[i];
			if (!IsLiveBall(b))
			{
				continue;
			}
			uint id = IdOf(b);
			if (keep == null || id < keepId)
			{
				keep = b;
				keepId = id;
			}
		}
		for (int i = GillaItem.All.Count - 1; i >= 0; i--)
		{
			if (i >= GillaItem.All.Count)
			{
				continue;
			}
			GillaItem b = GillaItem.All[i];
			if (b == keep || !IsLiveBall(b))
			{
				continue;
			}
			if (b.Hand >= 0)
			{
				GillaHands.Drop(b);
			}
			NetworkObject obj = b.Net != null ? b.Net.Object : null;
			if (obj != null && obj.HasStateAuthority)
			{
				runner.Despawn(obj);
			}
			else
			{
				b.gameObject.SetActive(false);
			}
		}
		return keep != null;
	}

	// A live ball (GillaBasketball.Live).
	private static bool IsLiveBall(GillaItem item)
	{
		return item != null && item.TryGetComponent(out GillaBasketball b) && b.Live;
	}

	private static uint IdOf(GillaItem item)
	{
		NetworkObject obj = item.Net != null ? item.Net.Object : null;
		return obj != null ? obj.Id.Raw : 0u;
	}

	private void Make(NetworkRunner runner)
	{
		if (ball == null || !ball.TryGetComponent(out NetworkObject prefab))
		{
			return;
		}
		// made by the game (GillaItemNet.Made tags who made the item before it's spawned)
		runner.Spawn(prefab, (Vector3?)Spot, (Quaternion?)Quaternion.identity, null, GillaItemNet.Made(GillaItemNet.Maker.Game));
	}
}
