// ORIGINAL PROJECT ATTRIBUTION
// Project made by Tdiz (https://github.com/Tdiz-1). This notice must not be removed.
// Please preserve the original developer credits and attribution.
// This project contains substantial restoration, development,
// optimization, and implementation work by the credited developer.
// Future modifications and contributions should retain existing
// attribution and acknowledge the original work.

// Rebuilt from the decompiled IL2CPP build (ISIL), not the original source.
// Puts you back at the spot you started at when your head falls far under the lowest floor.
// Added to the player at load (and after each scene load). It also answers where "lost below"
// is for loose things (LostBelow) and where the spawn spot is (Spawn).
using UnityEngine;
using UnityEngine.SceneManagement;
using GorillaLocomotion;

public class FallRespawn : MonoBehaviour
{
	[Tooltip("How far under the lowest floor (m) your head may fall before you're put back.")]
	public float fallBelow = 5f;
	// Layers that aren't floors (the player, hands, triggers ...).
	private const int NotFloors = 7940;
	private Player gt;
	private Transform head;
	private float killY = float.NegativeInfinity;
	private float tall = 1f;
	private Vector3 spawnFeet;
	private Vector3 spawnFacing;

	private static FallRespawn here;
	private static Scene belowFor;
	private static float below = float.NegativeInfinity;

	// Under this height a thing is lost: the respawner's kill height if it has one, else (worked out
	// once per scene) 5 m under the lowest solid collider.
	public static float LostBelow
	{
		get
		{
			if (here != null && !float.IsInfinity(here.killY))
			{
				return here.killY;
			}
			Scene scene = SceneManager.GetActiveScene();
			if (scene.IsValid() && scene != belowFor)
			{
				belowFor = scene;
				float lowest = Lowest(null);
				below = float.IsInfinity(lowest) ? float.NegativeInfinity : lowest - 5f;
			}
			return below;
		}
	}

	// The bottom of the lowest solid, non-moving floor collider (not under besides); +inf if none.
	private static float Lowest(Transform besides)
	{
		Collider[] colliders = Object.FindObjectsByType<Collider>((FindObjectsInactive)1, (FindObjectsSortMode)0);
		float lowest = float.PositiveInfinity;
		for (int i = 0; i < colliders.Length; i++)
		{
			Collider c = colliders[i];
			if (c == null || c.isTrigger)
			{
				continue;
			}
			if (((1 << c.gameObject.layer) & NotFloors) != 0)
			{
				continue;
			}
			if (c.attachedRigidbody != null && !c.attachedRigidbody.isKinematic)
			{
				continue;
			}
			if (besides != null && c.transform.IsChildOf(besides))
			{
				continue;
			}
			Bounds b = c.bounds;
			float bottom = b.center.y - b.extents.y;
			if (bottom < lowest)
			{
				lowest = bottom;
			}
		}
		return lowest;
	}

	// The spot you started at (feet and facing); false (zero, forward) when there's no respawner yet.
	public static bool Spawn(out Vector3 feet, out Vector3 facing)
	{
		feet = here != null ? here.spawnFeet : Vector3.zero;
		facing = here != null ? here.spawnFacing : Vector3.forward;
		return here != null;
	}

	[RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
	private static void Boot()
	{
		SceneManager.sceneLoaded -= OnSceneLoaded;
		SceneManager.sceneLoaded += OnSceneLoaded;
		Attach();
	}

	private static void OnSceneLoaded(Scene scene, LoadSceneMode mode)
	{
		Attach();
	}

	private static void Attach()
	{
		Player p = Player.Instance != null ? Player.Instance : Object.FindAnyObjectByType<Player>();
		if (p == null)
		{
			return;
		}
		if (p.GetComponent<FallRespawn>() != null)
		{
			return;
		}
		p.gameObject.AddComponent<FallRespawn>();
	}

	private void Start()
	{
		gt = GetComponent<Player>();
		head = gt != null && gt.headCollider != null ? gt.headCollider.transform : transform;
		spawnFeet = transform.position;
		spawnFacing = Vector3.ProjectOnPlane(transform.forward, Vector3.up);
		here = this;
		GillaTeleport.To(spawnFeet, spawnFacing);
		float lowest = Lowest(transform);
		if (!float.IsInfinity(lowest))
		{
			killY = lowest - fallBelow;
		}
	}

	private void Update()
	{
		if (head == null)
		{
			return;
		}
		Vector3 pos = head.position;
		RaycastHit hit;
		if (Physics.Raycast(pos, Vector3.down, out hit, 4f, -7941, (QueryTriggerInteraction)1))
		{
			tall = pos.y - hit.point.y;
		}
		if (pos.y > killY)
		{
			return;
		}
		KillCam cam = KillCam.Local;
		if (cam != null && cam.Busy)
		{
			return;
		}
		if (cam != null && GillaMapVote.ShapeshifterLeftMap())
		{
			// The shapeshifter fell off the map: the kill cam fades back in where it puts them.
			cam.FadeIn();
			return;
		}
		if (!MonsterPlayer.IsMonster && KillCam.Local != null)
		{
			KillCam.Local.Fell();
			return;
		}
		Put(spawnFeet + Vector3.up * tall);
	}

	private void Put(Vector3 eyes)
	{
		Vector3 fwd = Vector3.ProjectOnPlane(head.forward, Vector3.up);
		if (gt != null && fwd.sqrMagnitude > 0.0001f && spawnFacing.sqrMagnitude > 0.0001f)
		{
			// RECOVERY: unsure — the turn's angle is a helper call (3117830) on (fwd, spawnFacing); read as SignedAngle about up.
			gt.Turn(Vector3.SignedAngle(fwd, spawnFacing, Vector3.up));
		}
		Transform t = transform;
		t.position = t.position + (eyes - head.position);
		Rigidbody rb;
		if (TryGetComponent<Rigidbody>(out rb))
		{
			rb.position = transform.position;
			if (!rb.isKinematic)
			{
				rb.linearVelocity = Vector3.zero;
				rb.angularVelocity = Vector3.zero;
			}
		}
		Physics.SyncTransforms();
		if (gt != null)
		{
			gt.InitializeValues();
		}
	}
}
