// ORIGINAL PROJECT ATTRIBUTION
// Project made by Tdiz (https://github.com/Tdiz-1). This notice must not be removed.
// Please preserve the original developer credits and attribution.
// This project contains substantial restoration, development,
// optimization, and implementation work by the credited developer.
// Future modifications and contributions should retain existing
// attribution and acknowledge the original work.

// Rebuilt from the decompiled IL2CPP build (MonsterFooting, build-only class).
// Keeps a walking monster from getting stuck: notices when it is wedged in one spot, standing in the
// lift car, or penned into a tiny patch of navmesh, and then finds a nearby open navmesh spot to hop to.
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.SceneManagement;

public class MonsterFooting
{
	private static readonly RaycastHit[] hits = new RaycastHit[16];

	private static readonly Collider[] touching = new Collider[16];

	private static NavMeshPath way;

	private static GillaLiftCar lift;

	private static Scene liftLookedIn;

	private float fullRadius;

	private float wedgeT;

	private float squeezeT;

	private float penT;

	private float liftT;

	private float restT;

	private int penned;

	private Vector3 wedgeAt;

	// Layers 2, 8, 9 and 10 are ignored by the body checks (build mask 0xFFFFF8FB).
	private const int Mask = ~((1 << 2) | (1 << 8) | (1 << 9) | (1 << 10));

	public static int OutCount { get; private set; }

	[RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
	private static void Forget()
	{
		way = null;
		lift = null;
		liftLookedIn = default;
		OutCount = 0;
	}

	public bool NeedsOut(Transform body, CharacterController cc, Vector3 home, float want, bool roaming, float dt, out Vector3 to, out float over)
	{
		to = home;
		over = 0f;
		if (!MonsterNavMesh.Ready)
			return false;
		if (cc == null || !cc.enabled)
			return false;
		Vector3 at = body.position;
		bool wedged = Wedged(at, want, dt);
		if (squeezeT > 0f)
			Unsqueeze(body, cc, dt);
		if (restT > 0f)
		{
			restT -= dt;
			return false;
		}
		bool inLift = Lift(at, dt);
		bool pen = Pen(at, cc, roaming, dt);
		if (wedged && !inLift && !pen && squeezeT <= 0f && cc.radius > 0.24f)
		{
			// First try: squeeze thinner for a while and see if it walks free.
			fullRadius = cc.radius;
			cc.radius = 0.24f;
			squeezeT = 4f;
			return false;
		}
		if (!(wedged | inLift | pen))
			return false;
		penned = 0;
		liftT = 0f;
		float radius = squeezeT > 0f ? fullRadius : cc.radius;
		float height = cc.height;
		if (WayOut(body, radius, height, home, out to, out over))
		{
			OutCount = OutCount + 1;
			return true;
		}
		restT = 3f;
		return false;
	}

	private bool Wedged(Vector3 at, float want, float dt)
	{
		if ((at - wedgeAt).sqrMagnitude > 0.16f)
		{
			wedgeAt = at;
			wedgeT = 0f;
			return false;
		}
		bool stuck = false;
		if (want > 0f)
		{
			float t = wedgeT + dt;
			if (t >= 0.6f / Mathf.Max(want, 0.2f) + 1.4f)
			{
				t = 0f;
				stuck = true;
			}
			wedgeT = t;
		}
		else
		{
			float t = wedgeT + dt * -0.5f;
			wedgeT = t < 0f ? 0f : t;
		}
		return stuck;
	}

	private void Unsqueeze(Transform body, CharacterController cc, float dt)
	{
		squeezeT -= dt;
		if (squeezeT > 0f)
			return;
		Vector3 at = body.position;
		if (Fits(body, at, fullRadius, cc.height))
		{
			cc.radius = fullRadius;
			return;
		}
		squeezeT = 0.25f;
	}

	private bool Lift(Vector3 at, float dt)
	{
		liftT = InLift(at) ? liftT + dt : 0f;
		return liftT >= 0.5f;
	}

	private bool Pen(Vector3 at, CharacterController cc, bool roaming, float dt)
	{
		penT -= dt;
		if (penT > 0f)
			return false;
		penT = 1.2f;
		if (roaming && cc.isGrounded && !Roomy(at))
			penned = penned + 1;
		else
			penned = 0;
		return penned > 1;
	}

	public static bool InLift(Vector3 p)
	{
		if (lift == null)
		{
			// Look the car up once per scene.
			Scene scene = SceneManager.GetActiveScene();
			if (scene == liftLookedIn)
				return false;
			liftLookedIn = scene;
			lift = Object.FindAnyObjectByType<GillaLiftCar>(FindObjectsInactive.Include);
			if (lift == null)
				return false;
		}
		Transform t = lift.transform;
		if (InCar(p, t.position, t.rotation))
			return true;
		int last = Mathf.Min(lift.path.Length, lift.yaw.Length) - 1;
		if (last < 0)
			return false;
		if (AtStop(p, 0))
			return true;
		return AtStop(p, last);
	}

	private static bool AtStop(Vector3 p, int i)
	{
		Transform parent = lift.transform.parent;
		Quaternion q = Quaternion.Euler(0f, lift.yaw[i], 0f);
		Vector3 floor;
		Quaternion turn;
		if (parent != null)
		{
			floor = parent.TransformPoint(lift.path[i]);
			turn = parent.rotation * q;
		}
		else
		{
			floor = lift.path[i];
			turn = q;
		}
		return InCar(p, floor, turn);
	}

	private static bool InCar(Vector3 p, Vector3 floor, Quaternion turn)
	{
		Vector3 local = Quaternion.Inverse(turn) * (p - floor);
		Vector3 c = lift.insideCentre;
		Vector3 s = lift.insideSize;
		if (Mathf.Abs(local.x - c.x) > s.x * 0.5f + 0.3f)
			return false;
		float up = local.y - c.y;
		if (Mathf.Abs(local.z - c.z) > s.z * 0.5f + 0.3f || up > s.y * 0.5f)
			return false;
		return up >= -0.6f - s.y * 0.5f;
	}

	public static bool Roomy(Vector3 p)
	{
		if (InLift(p))
			return false;
		if (!NavMesh.SamplePosition(p, out NavMeshHit from, 1.5f, -1))
			return false;
		if (way == null)
			way = new NavMeshPath();
		// Roomy = a complete path leads at least 6.5 m away, on this level or 4 m up/down.
		for (int r = 0; r < 3; r++)
		{
			float dy = r == 0 ? 0f : (r == 1 ? 4f : -4f);
			for (int k = 0; k < 12; k++)
			{
				float a = k * 5f * Mathf.PI / 6f;
				Vector3 probe = new Vector3(from.position.x + Mathf.Cos(a) * 9f, from.position.y + dy, from.position.z + Mathf.Sin(a) * 9f);
				if (!NavMesh.SamplePosition(probe, out NavMeshHit far, 2.5f, -1))
					continue;
				float dx = far.position.x - from.position.x;
				float dz = far.position.z - from.position.z;
				if (dx * dx + dz * dz < 42.25f)
					continue;
				if (!NavMesh.CalculatePath(from.position, far.position, -1, way))
					continue;
				if (way.status == NavMeshPathStatus.PathComplete)
					return true;
			}
		}
		return false;
	}

	public static bool WayOut(Transform body, float radius, float height, Vector3 home, out Vector3 to, out float over)
	{
		Vector3 at = body.position;
		bool homeBarred = MonsterNavMesh.Barred(home);
		to = home;
		over = 0f;
		float near = radius + 0.6f;
		float best = float.MaxValue;
		// Rings of 16 probes, 1 m to 12 m out, each probed level, 2.5 m down and 2.5 m up.
		float ring = 1f;
		do
		{
			for (int k = 0; k < 16; k++)
			{
				float a = (ring * 0.5f + k) * Mathf.PI * 0.125f;
				float x = at.x + ring * Mathf.Cos(a);
				float z = at.z + ring * Mathf.Sin(a);
				for (int r = 0; r < 3; r++)
				{
					float dy = r == 0 ? 0.3f : (r == 1 ? -2.5f : 2.5f);
					if (!NavMesh.SamplePosition(new Vector3(x, at.y + dy, z), out NavMeshHit hit, 1.5f, -1))
						continue;
					Vector3 p = hit.position;
					float hx = p.x - at.x;
					float hz = p.z - at.z;
					float d = Mathf.Sqrt(hx * hx + hz * hz) + Mathf.Abs(p.y - at.y) * 2f;
					if (d < near || d >= best)
						continue;
					if (GillaCaveWater.Wet(p, 0.5f))
						continue;
					if (MonsterNavMesh.Barred(p) != homeBarred)
						continue;
					if (GillaPitKill.InRoom(p))
						continue;
					if (InLift(p))
						continue;
					if (!Fits(body, p, radius, height))
						continue;
					if (!Over(body, at, p, out float climb))
						continue;
					if (!Roomy(p))
						continue;
					best = d;
					to = p;
					over = climb;
				}
			}
			ring += 1f;
		}
		while (ring <= 12f && ring - 1.5f < best);
		if (best < float.MaxValue)
			return true;
		if ((home - at).sqrMagnitude > 4f)
			return Roomy(home);
		return false;
	}

	private static bool Fits(Transform body, Vector3 at, float radius, float height)
	{
		float low = radius + 0.2f;
		float high = height - radius > low ? height - radius : low;
		int n = Physics.OverlapCapsuleNonAlloc(at + Vector3.up * low, at + Vector3.up * high, radius + 0.03f, touching, Mask, QueryTriggerInteraction.Ignore);
		for (int i = 0; i < n; i++)
		{
			if (!touching[i].transform.IsChildOf(body))
				return false;
		}
		return true;
	}

	private static bool Over(Transform body, Vector3 at, Vector3 to, out float over)
	{
		// Rise straight up from `at`, then look across to 1 m above `to`, in 0.85 m steps below 2.7 m.
		Vector3 dest = to + Vector3.up;
		Vector3 start = at + Vector3.up * 0.9f;
		over = 0.9f;
		do
		{
			Vector3 mid = at + Vector3.up * over;
			if (over > 1f && !Open(body, start, mid))
				return false;
			if (Open(body, mid, dest))
				return true;
			over += 0.85f;
		}
		while (over < 2.7f);
		return false;
	}

	private static bool Open(Transform body, Vector3 a, Vector3 b)
	{
		if (Blocked(body, a, b))
			return false;
		return !Blocked(body, b, a);
	}

	private static bool Blocked(Transform body, Vector3 a, Vector3 b)
	{
		Vector3 d = b - a;
		float len = d.magnitude;
		Vector3 dir = len > 1e-05f ? d / len : Vector3.zero;
		int n = Physics.RaycastNonAlloc(a, dir, hits, len, Mask, QueryTriggerInteraction.Ignore);
		for (int i = 0; i < n; i++)
		{
			if (!hits[i].transform.IsChildOf(body))
				return true;
		}
		return false;
	}

	private static Vector3 Flat(Vector3 v)
	{
		return new Vector3(v.x, 0f, v.z);
	}
}
