// ORIGINAL PROJECT ATTRIBUTION
// Project made by Tdiz (https://github.com/Tdiz-1). This notice must not be removed.
// Please preserve the original developer credits and attribution.
// This project contains substantial restoration, development,
// optimization, and implementation work by the credited developer.
// Future modifications and contributions should retain existing
// attribution and acknowledge the original work.

// RECOVERED: rebuilt from the decompiled build (D:\asdasasdsad) ISIL; logic follows the shipped build.
using GorillaLocomotion;
using UnityEngine;

// During a PvP fight, watches the local player for getting stuck: sunk into an island's ground,
// boxed in on (nearly) every side, or pinned (hands working hard but the head not moving while
// touching something). When that happens it teleports them to the nearest clear spot on the island.
public class GillaPvpUnstick : MonoBehaviour
{
	public GillaPvpVote vote;

	public Collider[] grounds = new Collider[0];

	public float every = 0.25f;

	public float stillWithin = 0.06f;

	public float stuckFor = 1f;

	public float handTravel = 0.6f;

	public float probe = 0.09f;

	public float reach = 0.4f;

	public float under = 0.12f;

	public float underDeepest = 1.3f;

	public float rimClear = 2f;

	private static readonly Vector3[] Ways = MakeWays();

	private static readonly Collider[] near = new Collider[8];

	// Everything but layers 2 (Ignore Raycast) and 8..12 (the player's own rig / hands layers).
	private const int Mask = unchecked((int)0xFFFFE0FB);

	private Vector3 anchor;

	private Vector3 handL;

	private Vector3 handR;

	private float stillSince;

	private float travelled;

	private float nextLook;

	private bool have;

	// The first ground collider that's actually live right now.
	private Collider Ground
	{
		get
		{
			for (int i = 0; i < grounds.Length; i++)
			{
				Collider g = grounds[i];
				if (g != null && g.enabled && g.gameObject.activeInHierarchy)
				{
					return g;
				}
			}
			return null;
		}
	}

	// 14 look directions: the 6 axes, then the 8 cube corners (normalised).
	private static Vector3[] MakeWays()
	{
		Vector3[] ways = new Vector3[14];
		int n = 0;
		for (int axis = 0; axis < 3; axis++)
		{
			Vector3 v = Vector3.zero;
			v[axis] = 1f;
			ways[n++] = v;
			ways[n++] = -v;
		}
		const float s = 0.57735026f;
		for (int k = 0; k < 8; k++)
		{
			// RECOVERY: unsure — the build picks the x/y signs with a vector bit-test (k&1, k&2); which
			// sign goes with a set bit is not readable, but the 8 corners come out the same either way.
			ways[n++] = new Vector3((k & 1) != 0 ? s : -s, (k & 2) != 0 ? s : -s, k < 4 ? s : -s);
		}
		return ways;
	}

	private void Update()
	{
		KillCam cam = KillCam.Local;
		Player rig = Player.Instance;
		if (vote == null || !vote.InFight || cam == null || cam.head == null || cam.Busy || rig == null || rig.headCollider == null)
		{
			have = false;
			return;
		}

		Vector3 head = rig.headCollider.transform.position;
		Vector3 left = rig.leftHandTransform != null ? rig.leftHandTransform.position : Vector3.zero;
		Vector3 right = rig.rightHandTransform != null ? rig.rightHandTransform.position : Vector3.zero;

		if (!have || (head - anchor).sqrMagnitude > stillWithin * stillWithin)
		{
			// The head moved: start watching again from here.
			anchor = head;
			have = true;
			stillSince = Time.time;
			travelled = 0f;
		}
		else
		{
			// Head still: add up how far the hands have been working.
			travelled += Vector3.Distance(left, handL) + Vector3.Distance(right, handR);
		}
		handL = left;
		handR = right;

		if (Time.time < nextLook)
		{
			return;
		}
		nextLook = Time.time + every;

		if (Buried(head, out Vector3 top))
		{
			Free(rig, top, "under the ground");
			return;
		}

		if (Time.time - stillSince < stuckFor)
		{
			return;
		}

		int closed = Closed(head);
		int need = Ways.Length - 1;
		bool pinned = travelled > handTravel
			&& Physics.OverlapSphereNonAlloc(head, probe, near, Mask, QueryTriggerInteraction.Ignore) > 0;
		if (closed < need && !pinned)
		{
			return;
		}
		Free(rig, head, closed >= need ? "shut in" : "pinned");
	}

	// How many of the look directions are blocked close to the head.
	private int Closed(Vector3 head)
	{
		int count = 0;
		for (int i = 0; i < Ways.Length; i++)
		{
			if (Physics.SphereCast(head, probe * 0.8f, Ways[i], out RaycastHit _, reach, Mask, QueryTriggerInteraction.Ignore))
			{
				count++;
			}
		}
		return count;
	}

	// Is the head sunk into the island's ground (under its top, not too deep, away from the rim)?
	public bool Buried(Vector3 head, out Vector3 top)
	{
		top = head;
		Collider g = Ground;
		if (g == null)
		{
			return false;
		}
		Bounds b = g.bounds;
		Ray down = new Ray(new Vector3(head.x, b.max.y + 1f, head.z), Vector3.down);
		if (!g.Raycast(down, out RaycastHit hit, b.size.y + 2f))
		{
			return false;
		}
		top = hit.point;
		float depth = top.y - head.y;
		if (depth <= under || depth >= underDeepest)
		{
			return false;
		}
		return Inside(top, g, rimClear);
	}

	// Is p (flat) within the ground's bounds circle, at least "clear" in from its rim?
	private static bool Inside(Vector3 p, Collider g, float clear)
	{
		Bounds b = g.bounds;
		float r = Mathf.Min(b.extents.x, b.extents.z) - clear;
		float dx = p.x - b.center.x;
		float dz = p.z - b.center.z;
		return dx * dx + dz * dz < r * r;
	}

	// Rings outwards from "from" for a spot on the ground with room to stand.
	public bool ClearSpot(Vector3 from, out Vector3 feet)
	{
		feet = from;
		Collider g = Ground;
		if (g == null)
		{
			return false;
		}
		for (float r = 0.9f; r <= 6.1f; r += 0.8f)
		{
			for (int i = 0; i < 12; i++)
			{
				float a = (r * 50f + i * 30f) * Mathf.Deg2Rad;
				Vector3 at = from + new Vector3(Mathf.Sin(a) * r, 0f, Mathf.Cos(a) * r);
				Bounds b = g.bounds;
				Ray down = new Ray(new Vector3(at.x, b.max.y + 1f, at.z), Vector3.down);
				if (!g.Raycast(down, out RaycastHit hit, b.size.y + 2f))
				{
					continue;
				}
				if (!Inside(hit.point, g, rimClear))
				{
					continue;
				}
				Vector3 p = hit.point;
				if (Physics.CheckCapsule(p + Vector3.up * 0.5f, p + Vector3.up * 1.7f, 0.42f, Mask, QueryTriggerInteraction.Ignore))
				{
					continue;
				}
				feet = p;
				return true;
			}
		}
		return false;
	}

	private void Free(Player rig, Vector3 from, string why)
	{
		have = false;
		nextLook = Time.time + 1f;
		if (!ClearSpot(from, out Vector3 feet))
		{
			return;
		}
		GillaTeleport.To(feet, rig.headCollider.transform.forward);
		Debug.Log("[GillaPvpUnstick] " + why + ": moved to " + feet.ToString("F1"));
	}
}
