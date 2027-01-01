// ORIGINAL PROJECT ATTRIBUTION
// Project made by Tdiz (https://github.com/Tdiz-1). This notice must not be removed.
// Please preserve the original developer credits and attribution.
// This project contains substantial restoration, development,
// optimization, and implementation work by the credited developer.
// Future modifications and contributions should retain existing
// attribution and acknowledge the original work.

// RECOVERED: rebuilt from the decompiled build (IL2CPP ISIL + ARM64 of GillaPvpDummies), not the original source.
// The PvP solo test's dummies: on the round's state authority, each dummy player in the round
// (GillaPvpRound.DummyRef 0..6) gets a sandbox dummy stood at a spot round the map's first spawn. A dummy
// that's knocked over or falls out of the map is counted out (DummyOff, crediting whoever hit it in the
// last 8 s) and stands again a second later; a dummy that's out of the round is taken away.
using System.Collections.Generic;
using Fusion;
using UnityEngine;

public static class GillaPvpDummies
{
	private class One
	{
		public PlayerRef who;

		public PlayerRef by;

		public GillaDummy body;

		public int spot;

		// When it stands (Time.time; below 0: it's standing).
		public float standAt;

		// When `by` last hit it.
		public float byAt = -100f;

		// When it's taken away once it's out (below 0: not set yet).
		public float goesAt;
	}

	// Where the dummies stand round the first spawn: x the turn from the way to the map's middle (degrees),
	// y how far out (m).
	private static readonly Vector2[] Spots = new Vector2[]
	{
		new Vector2(0f, 11f),
		new Vector2(-38f, 11f),
		new Vector2(38f, 11f),
		new Vector2(-19f, 17f),
		new Vector2(19f, 17f),
		new Vector2(-62f, 15f),
		new Vector2(62f, 15f)
	};

	// How far a spot is moved along its way to find clear floor (m).
	// RECOVERY: unsure — the build fills this from a static data blob; these are the only five floats of
	// that shape found in the metadata's field data, not tied to the field by index.
	private static readonly float[] Nudges = new float[] { 0f, -2f, 2f, -4f, 4f };

	private static readonly List<One> ones = new List<One>();

	private static GillaPvpRound ofRound;

	private static int ofNumber = -1;

	public static bool None => ones.Count == 0;

	public static bool Ready => Prefab(out NetworkObject _);

	[RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
	private static void Forget()
	{
		ones.Clear();
		ofRound = null;
		ofNumber = -1;
	}

	// The dummy body standing in for a dummy player.
	public static GillaDummy Find(PlayerRef who)
	{
		if (ones.Count == 0)
		{
			return null;
		}
		if (!GillaPvpRound.IsDummy(who))
		{
			return null;
		}
		foreach (One one in ones)
		{
			if (one.who == who)
			{
				return one.body;
			}
		}
		return null;
	}

	// A player's head: a dummy's, else their ape's.
	public static Transform HeadOf(PlayerRef who)
	{
		if (GillaPvpRound.IsDummy(who))
		{
			GillaDummy d = Find(who);
			return d != null ? d.head : null;
		}
		NetworkApe ape = NetworkApe.Find(who);
		return ape != null ? ape.head : null;
	}

	// Who hit a dummy last (credited if it goes down soon after).
	public static void Hit(GillaDummy d, PlayerRef by)
	{
		foreach (One one in ones)
		{
			if (one.body == d)
			{
				one.by = by;
				one.byAt = Time.time;
				break;
			}
		}
	}

	public static void Tick(GillaPvpVote vote, GillaPvpRound round)
	{
		// RECOVERY: unsure — the build's first test after the null check reads the round's NetworkObject
		// (valid, and ours to run): read here as IsValid and HasStateAuthority.
		if (round == null || round.Object == null || !round.Object.IsValid || !round.HasStateAuthority
			|| round.Phase == 0 || round.Phase == 3)
		{
			Clear();
			if (round == null)
			{
				return;
			}
			// your own dummies standing about that aren't the round's and have fallen out of the map
			for (int i = GillaDummy.All.Count - 1; i >= 0; i--)
			{
				GillaDummy d = GillaDummy.All[i];
				if (d == null || !d.Mine || !d.Standing || d.head == null)
				{
					continue;
				}
				if (InRound(d))
				{
					continue;
				}
				if (vote.LostAt(d.head.position))
				{
					GillaSandbox.Gone(d);
				}
			}
			return;
		}
		GillaPvpVote.MapEntry map = vote.MapOf(round.Map);
		if (round != ofRound || round.Round != ofNumber)
		{
			Begin(round);
		}
		for (int i = ones.Count - 1; i >= 0; i--)
		{
			One one = ones[i];
			if (!Step(vote, round, map, one))
			{
				Away(one);
				ones.RemoveAt(i);
			}
		}
	}

	private static bool InRound(GillaDummy d)
	{
		foreach (One one in ones)
		{
			if (one.body == d)
			{
				return true;
			}
		}
		return false;
	}

	public static void Clear()
	{
		if (ones.Count != 0)
		{
			foreach (One one in ones)
			{
				Away(one);
			}
		}
		ones.Clear();
	}

	private static void Away(One one)
	{
		if (one.body != null && one.body.Alive)
		{
			GillaSandbox.Gone(one.body);
		}
	}

	// A new round: a dummy for each dummy player in it (one after another, 0.15 s apart). Dummy players
	// still in a fight that started more than 3 s ago are taken out.
	private static void Begin(GillaPvpRound round)
	{
		Clear();
		ofRound = round;
		ofNumber = round.Round;
		float fighting = round.Now - round.FightStarted;
		for (int i = 0; i < 7; i++)
		{
			PlayerRef who = GillaPvpRound.DummyRef(i);
			if (!round.IsIn(who))
			{
				continue;
			}
			if (fighting >= 3f)
			{
				round.DummyGone(who);
				continue;
			}
			One one = new One();
			one.who = who;
			one.spot = i;
			one.standAt = Time.time + ones.Count * 0.15f;
			ones.Add(one);
		}
	}

	// One dummy's turn: false when it's to be taken away.
	private static bool Step(GillaPvpVote vote, GillaPvpRound round, GillaPvpVote.MapEntry map, One one)
	{
		if (map == null || map.spawns == null || map.spawns.Length == 0)
		{
			return false;
		}
		bool inRound = round.IsIn(one.who);
		Vector3 at;
		Quaternion facing;
		if (one.standAt >= 0f)
		{
			// waiting to stand
			if (!inRound)
			{
				return false;
			}
			if (Time.time < one.standAt)
			{
				return true;
			}
			one.standAt = -1f;
			Spot(map, one, out at, out facing);
			one.body = Make(round.Runner, at, facing);
			if (one.body != null)
			{
				return true;
			}
			round.DummyGone(one.who);
			return false;
		}
		bool up = false;
		bool down = true;
		if (one.body != null && one.body.Alive && one.body.head != null)
		{
			up = !vote.LostAt(one.body.head.position);
			down = false;
		}
		if (!inRound)
		{
			if (!up)
			{
				return false;
			}
			if (!round.IsOut(one.who))
			{
				return true;
			}
			// out of the round: it goes 2 s later
			if (one.goesAt < 0f)
			{
				one.goesAt = Time.time + 2f;
			}
			return Time.time < one.goesAt;
		}
		if (up)
		{
			return true;
		}
		// knocked over or fallen out: counted out, crediting a recent hit
		PlayerRef by = Time.time - one.byAt < 8f ? one.by : PlayerRef.None;
		round.DummyOff(one.who, by);
		one.byAt = -100f;
		if (!round.IsIn(one.who))
		{
			return false;
		}
		if (down)
		{
			one.standAt = Time.time + 1f;
			return true;
		}
		// fell out of the map standing: back to its spot
		Spot(map, one, out at, out facing);
		one.body.PutAt(at, facing);
		return true;
	}

	// A free spot for a dummy round the map's first spawn, facing back at the spawn.
	private static void Spot(GillaPvpVote.MapEntry map, One one, out Vector3 at, out Quaternion facing)
	{
		Vector3 first = map.spawns[0].position;
		Vector3 way = map.middle != null ? map.middle.position - first : map.spawns[0].forward;
		way = Vector3.ProjectOnPlane(way, Vector3.up);
		way = way.sqrMagnitude > 0.01f ? way.normalized : Vector3.forward;
		at = first;
		for (int i = 0; i < Spots.Length; i++)
		{
			Vector2 s = Spots[(i + one.spot) % Spots.Length];
			Vector3 dir = Quaternion.Euler(0f, s.x, 0f) * way;
			at = Clear(first, dir, s.y);
			if (!Taken(at, one))
			{
				break;
			}
		}
		Vector3 look = Vector3.ProjectOnPlane(first - at, Vector3.up);
		facing = Quaternion.LookRotation(look.sqrMagnitude > 0.01f ? look : way, Vector3.up);
	}

	// Floor `far` out from `from` along `way` (nudged along it) that's flat all round (eight ways 0.8 m
	// out, within 0.6 m up or down); else just the floor there.
	private static Vector3 Clear(Vector3 from, Vector3 way, float far)
	{
		for (int i = 0; i < Nudges.Length; i++)
		{
			Vector3 floor;
			if (!Floor(from + way * (Nudges[i] + far), out floor))
			{
				continue;
			}
			bool flat;
			int k = 0;
			do
			{
				Vector3 round = Quaternion.Euler(0f, k * 45f, 0f) * way;
				Vector3 near;
				flat = Floor(floor + round * 0.8f, out near) && Mathf.Abs(near.y - floor.y) < 0.6f;
				if (k > 6)
				{
					break;
				}
				k++;
			}
			while (flat);
			if (flat)
			{
				return floor;
			}
		}
		Vector3 at;
		Floor(from + way * far, out at);
		return at;
	}

	private static bool Floor(Vector3 there, out Vector3 at)
	{
		RaycastHit hit;
		bool found = Physics.Raycast(there + Vector3.up * 8f, Vector3.down, out hit, 16f, GillaBlast.Solid, QueryTriggerInteraction.Ignore);
		at = hit.point;
		return found;
	}

	// Whether you or another dummy stands within 1.6 m of at.
	private static bool Taken(Vector3 at, One by)
	{
		Transform head = KillCam.Local != null ? KillCam.Local.head : null;
		if (head != null && Near(head.position, at))
		{
			return true;
		}
		foreach (One one in ones)
		{
			if (one == by)
			{
				continue;
			}
			if (one.body != null && one.body.Alive && Near(one.body.transform.position, at))
			{
				return true;
			}
		}
		return false;
	}

	private static bool Near(Vector3 a, Vector3 b)
	{
		return (a - b).sqrMagnitude < 2.56f;
	}

	private static bool Prefab(out NetworkObject no)
	{
		no = null;
		GillaSpawnables spawnables = GillaSpawnables.Get();
		if (spawnables == null || spawnables.dummy == null)
		{
			return false;
		}
		return spawnables.dummy.TryGetComponent<NetworkObject>(out no);
	}

	private static GillaDummy Make(NetworkRunner runner, Vector3 at, Quaternion facing)
	{
		NetworkObject no;
		if (!Prefab(out no))
		{
			return null;
		}
		if (runner == null)
		{
			return null;
		}
		NetworkObject made = runner.Spawn(no, at, facing, null, GillaItemNet.Made(GillaItemNet.Maker.Game));
		return made != null ? made.GetComponent<GillaDummy>() : null;
	}
}
