// ORIGINAL PROJECT ATTRIBUTION
// Project made by Tdiz (https://github.com/Tdiz-1). This notice must not be removed.
// Please preserve the original developer credits and attribution.
// This project contains substantial restoration, development,
// optimization, and implementation work by the credited developer.
// Future modifications and contributions should retain existing
// attribution and acknowledge the original work.

// Rebuilt from the decompiled build (round 3): GillaDoor's shared states and the BE THE MONSTER doors.
// - The map's doors share one mask (open bits 0-15, pried bits 16-31, blown bits 24-31 for doors 0-7) with a
//   version and who set it (Mask, Version, By); every ape's NetworkApe carries them and the newest version wins
//   (Offer). What another player offers (Offer(NetworkApe ...)): the master client's doors, unlike ours for
//   12 s, are taken outright; otherwise a newer version is taken when it's sane (no more than 1000 ahead of
//   ours). In BE THE MONSTER only a hunting monster player knocks a door off its frame, and no player puts
//   one back (ModeRuleKept).
// - BE THE MONSTER's doors (modeMap) have their own shut/broken bits (ModeShut, ModeBroken), versioned by round
//   (65536 a round: FollowRound opens them all as each hunt starts). A monster player's fist knocks one
//   (Punch / Punched: NetworkApe's RPC_DoorPunch), PunchesToBreak of them knock it off its frame, and the slab
//   can then be picked up (Hold, LetGo, Rest, NewlyAtRest, LateUpdate follow it in the holder's hand).
// - A byte for each door: Code / Number (NetworkApe's RPC_DoorCut), PunchCode / PunchedDoor (RPC_DoorPunch).
using System.Collections.Generic;
using Fusion;
using UnityEngine;

public partial class GillaDoor
{
	private static float modeOffSince = -1f;     // the master's BE THE MONSTER doors unlike ours since (unscaled s)
	private static float masterOffSince = -1f;   // the master's doors unlike ours since (unscaled s)

	// A door a monster player's fist can knock now: a BE THE MONSTER one, or one of the map's first eight that
	// isn't the locked room's; in its frame and standing shut.
	public bool Punchable
	{
		get
		{
			if (!modeMap && (keycardOnly || index > 7))
			{
				return false;
			}
			if (Blown || IsOpen)
			{
				return false;
			}
			return open == (IsOpen ? 1f : 0f);
		}
	}

	// What RPC_DoorPunch calls this door: a BE THE MONSTER door its index, any other its index with bit 6 set.
	public byte PunchCode
	{
		get { return (byte)(modeMap ? index : (index | 0x40)); }
	}

	// The door a punch's code names (PunchCode).
	public static GillaDoor PunchedDoor(byte code)
	{
		if ((code & 0x40) == 0)
		{
			return ModeDoor(code);
		}
		return Number((byte)(code & 0x3F));
	}

	// What a byte calls this door (RPC_DoorCut): its index, with the top bit set for a BE THE MONSTER door.
	public byte Code
	{
		get { return (byte)((index & 0x7F) | (modeMap ? 0x80 : 0)); }
	}

	// The door a byte calls (Code).
	public static GillaDoor Number(byte code)
	{
		bool mode = (code >> 7) != 0;
		int i = code & 0x7F;
		foreach (GillaDoor d in doors)
		{
			if (d != null && d.modeMap == mode && d.index == i)
			{
				return d;
			}
		}
		return null;
	}

	public static GillaDoor ModeDoor(int index)
	{
		foreach (GillaDoor d in doors)
		{
			if (d != null && d.modeMap && d.index == index)
			{
				return d;
			}
		}
		return null;
	}

	// The BE THE MONSTER doors changed here: a newer version, by you.
	private static void ModeChanged()
	{
		NetworkApe local = NetworkApe.Local;
		ModeVersion = ModeVersion + 1;
		ModeBy = local != null ? local.owner : 0;
	}

	public static void OfferMode(int shut, int broken, int version, int by)
	{
		if (NewerMode(version, by))
		{
			TakeMode(shut, broken, version, by);
		}
	}

	// What another player says the BE THE MONSTER doors are (their NetworkApe's).
	public static void OfferMode(NetworkApe from, int shut, int broken, int version, int by)
	{
		if (from == null || from.Object == null)
		{
			return;
		}
		NetworkObject o = from.Object;
		if (!o.Runner || !o.Runner.Exists(o))
		{
			return;
		}
		bool master = GillaRoomMaster.IsMaster(from.Runner, from.ownerRef);
		if (master)
		{
			bool unlike = ModeShut != shut || ModeBroken != broken;
			if (unlike && version >= 0 && (version >> 16) >= ModeVersion / RoundStep)
			{
				float now = Time.unscaledTime;
				if (modeOffSince < 0f)
				{
					modeOffSince = now;
				}
				else if (now - modeOffSince >= 12f)
				{
					modeOffSince = -1f;
					TakeMode(shut, broken, version, by);
					return;
				}
			}
			else
			{
				modeOffSince = -1f;
			}
		}
		if (!NewerMode(version, by))
		{
			return;
		}
		if (!master && !ModeRuleKept(from, broken))
		{
			return;
		}
		TakeMode(shut, broken, version, by);
	}

	// BE THE MONSTER's rule for others' doors: a door is only knocked off its frame by a monster player who's
	// hunting, and never put back by a player.
	private static bool ModeRuleKept(NetworkApe from, int broken)
	{
		int brokenChanged = ModeBroken ^ broken;
		if (brokenChanged == 0)
		{
			return true;
		}
		if ((brokenChanged & ModeBroken) != 0)
		{
			return false;
		}
		GillaModeRound round = GillaModeRound.Current;
		return round != null && round.Hunting(from.ownerRef);
	}

	// Whether a BE THE MONSTER version (and by whom) is newer than ours, and sane: not past the next round, and
	// within a round not more than 1000 ahead.
	private static bool NewerMode(int version, int by)
	{
		if (ModeVersion > version)
		{
			return false;
		}
		if (ModeVersion == version && ModeBy >= by)
		{
			return false;
		}
		GillaModeRound round = GillaModeRound.Current;
		if (version < 0)
		{
			return false;
		}
		if (round != null && round.Live && (round.Round << 16) + 0x20000 <= version)
		{
			return false;
		}
		if (ModeVersion < 1)
		{
			return true;
		}
		if ((version >> 16) != ModeVersion / RoundStep)
		{
			return true;
		}
		return version - ModeVersion < 1001;
	}

	private static void TakeMode(int shut, int broken, int version, int by)
	{
		ModeShut = shut;
		ModeBroken = broken;
		ModeVersion = version;
		ModeBy = by;
		if (modeHeard)
		{
			return;
		}
		modeHeard = true;
		foreach (GillaDoor d in doors)
		{
			if (d.modeMap)
			{
				d.Snap();
			}
		}
	}

	private static void NewModeRoom()
	{
		ModeShut = 0;
		ModeBroken = 0;
		ModeVersion = 0;
		modeHeard = false;
		modeOffSince = -1f;
		ModeBy = -1;
		modeRound = -1;
	}

	// Once a frame: a new hunt opens the BE THE MONSTER doors (a version at the round's start) and resets them.
	private static void FollowRound()
	{
		if (roundSeenAt == Time.frameCount)
		{
			return;
		}
		roundSeenAt = Time.frameCount;
		GillaModeRound round = GillaModeRound.Current;
		if (round == null || !round.Live || round.Round == modeRound)
		{
			return;
		}
		modeRound = round.Round;
		int start = modeRound << 16;
		if (ModeVersion < start)
		{
			ModeShut = 0;
			ModeBroken = 0;
			ModeVersion = start;
			ModeBy = -1;
		}
		foreach (GillaDoor d in doors)
		{
			if (d.modeMap)
			{
				d.NewRound();
			}
		}
	}

	private void NewRound()
	{
		punches = 0;
		knockWay = Vector3.zero;
		shakeFrom = -1f;
		heldBy = -1;
		Snap();
	}

	// Your monster's fist lands on it: everyone's told (RPC_DoorPunch), and the last punch knocks it off its
	// frame (a BE THE MONSTER door: broken; one of the map's: blown away from the fist).
	public void Punch(Vector3 at, Vector3 way)
	{
		if (!Punchable)
		{
			return;
		}
		int hit = punches + 1;
		NetworkApe local = NetworkApe.Local;
		NetworkObject o = local != null ? local.Object : null;
		if (local != null && o != null && o.Runner && o.Runner.Exists(o))
		{
			local.RPC_DoorPunch(PunchCode, (byte)hit, at, way);
		}
		else
		{
			Punched(hit, at, way);
		}
		if (hit < PunchesToBreak)
		{
			return;
		}
		if (modeMap)
		{
			ModeBroken = ModeBroken | (1 << index);
			ModeShut = ModeShut & ~(1 << index);
			ModeChanged();
		}
		else
		{
			Blow(way);
		}
	}

	// A punch seen (anyone's): its sound and sparks, and the slab knocked in a little and shaking; the last
	// one's way is where it's knocked off to.
	public void Punched(int hit, Vector3 at, Vector3 way)
	{
		if (Blown)
		{
			return;
		}
		Vector3 dir;
		if (way.x * way.x + way.z * way.z > 0.0001f)
		{
			dir = new Vector3(way.x, 0f, way.z).normalized;
		}
		else
		{
			dir = Through;
		}
		punches = Mathf.Max(punches, hit);
		Sfx.Play(punchSounds, at, 1f, 0.92f, 1.08f);
		HitSparks(at, dir);
		if (hit < PunchesToBreak)
		{
			knockWay = dir;
			shakeFrom = Time.time;
			Place();
			return;
		}
		blowAway = dir;
	}

	// How far the punches have knocked the slab in (in its parent's space), shaking a moment after each.
	private Vector3 Knock()
	{
		if (knockWay == Vector3.zero)
		{
			return Vector3.zero;
		}
		float shake = 0f;
		if (shakeFrom >= 0f)
		{
			float t = (Time.time - shakeFrom) / ShakeFor;
			if (t < 1f)
			{
				shake = (1f - t) * Mathf.Sin(t * 30f) * 0.03f;
			}
		}
		int i = punches < 0 ? 0 : Mathf.Min(punches, KnockIn.Length - 1);
		Vector3 v = knockWay * (shake + KnockIn[i]);
		if (panel.parent != null)
		{
			v = panel.parent.InverseTransformVector(v);
		}
		return v;
	}

	// How far the punches have tipped the slab over (in its parent's space).
	private Quaternion KnockTurn()
	{
		int i = Mathf.Min(punches, KnockOver.Length - 1);
		if (punches < 0 || i == 0 || knockWay == Vector3.zero)
		{
			return Quaternion.identity;
		}
		Vector3 axis = Vector3.Cross(Vector3.up, knockWay);
		if (panel.parent != null)
		{
			axis = panel.parent.InverseTransformDirection(axis);
		}
		return Quaternion.AngleAxis(KnockOver[i], axis);
	}

	private void Shudder()
	{
		if (Time.time - shakeFrom > ShakeFor)
		{
			shakeFrom = -1f;
		}
		Place();
	}

	// Yellow sparks off where a fist landed.
	private void HitSparks(Vector3 at, Vector3 way)
	{
		ParticleSystem.EmitParams ep = new ParticleSystem.EmitParams();
		if (prySparks == null)
		{
			prySparks = MakeSparks("PrySparks", 450,
				new Color(1f, 0.85f, 0.12f, 1f),
				new Color(1f, 0.68f, 0.03f, 1f),
				new Color(0.6f, 0.26f, 0.01f, 1f));
		}
		if (prySparks == null)
		{
			return;
		}
		Vector3 from = at - way * 0.04f;
		for (int i = 0; i < 24; i++)
		{
			ep.position = from;
			float push = Random.Range(0.6f, 2.2f);
			Vector3 jitter = Random.insideUnitSphere;
			ep.velocity = (jitter * 1.4f - way * push) + Vector3.up * Random.Range(0f, 1.2f);
			ep.startLifetime = Random.Range(0.3f, 0.8f);
			ep.startSize = Random.Range(0.015f, 0.03f);
			prySparks.Emit(ep, 1);
		}
	}

	private void LooseAtRest(bool told)
	{
		toldAtRest = told;
		stillSince = 0f;
	}

	// A knocked-off slab picked up (by: its holder's owner id; pos, rot: where in that hand).
	public void Hold(int by, bool right, Vector3 pos, Quaternion rot)
	{
		if (!modeMap || !Blown)
		{
			return;
		}
		if (flying == null)
		{
			MakeLoose();
		}
		foreach (GillaDoor d in doors)
		{
			if (d != this && d.heldBy == by && d.heldRight == right)
			{
				d.heldBy = -1;
			}
		}
		heldBy = by;
		heldRight = right;
		heldPos = pos;
		heldRot = rot;
		toldAtRest = true;
		stillSince = 0f;
		if (flying.TryGetComponent(out Rigidbody rb))
		{
			rb.isKinematic = true;
		}
	}

	public void LetGo(Vector3 at, Quaternion rot, Vector3 velocity, Vector3 spin)
	{
		heldBy = -1;
		if (flying == null)
		{
			return;
		}
		flying.transform.SetPositionAndRotation(at, rot);
		toldAtRest = false;
		stillSince = 0f;
		if (!flying.TryGetComponent(out Rigidbody rb))
		{
			return;
		}
		rb.position = at;
		rb.rotation = rot;
		rb.isKinematic = false;
		rb.linearVelocity = velocity;
		rb.angularVelocity = spin;
		rb.WakeUp();
	}

	// Where a loose slab came to rest (as its holder told).
	public void Rest(Vector3 at, Quaternion rot)
	{
		if (heldBy >= 0 || flying == null)
		{
			return;
		}
		toldAtRest = true;
		flying.transform.SetPositionAndRotation(at, rot);
		if (!flying.TryGetComponent(out Rigidbody rb))
		{
			return;
		}
		rb.position = at;
		rb.rotation = rot;
		if (rb.isKinematic)
		{
			return;
		}
		rb.linearVelocity = Vector3.zero;
		rb.angularVelocity = Vector3.zero;
		rb.Sleep();
	}

	// Whether the loose slab let go of has just come to rest (still 0.6 s: within 2 cm and 2 degrees).
	public bool NewlyAtRest(out Vector3 at, out Quaternion rot)
	{
		at = default(Vector3);
		rot = default(Quaternion);
		if (Loose == null || heldBy >= 0 || toldAtRest)
		{
			return false;
		}
		Transform t = flying.transform;
		bool moved = true;
		if (stillSince > 0f)
		{
			moved = (t.position - stillAt).sqrMagnitude > 0.0004f || Quaternion.Angle(t.rotation, stillTurned) > 2f;
		}
		if (moved)
		{
			stillSince = Time.time;
			stillAt = t.position;
			stillTurned = t.rotation;
		}
		if (Time.time - stillSince < 0.6f)
		{
			return false;
		}
		toldAtRest = true;
		at = t.position;
		rot = t.rotation;
		return true;
	}

	// A held slab follows its holder's hand (let go where it is when the hand's gone).
	private void LateUpdate()
	{
		if (heldBy < 0 || flying == null)
		{
			return;
		}
		Transform hand = Hand(heldBy, heldRight);
		if (hand == null)
		{
			LetGo(flying.transform.position, flying.transform.rotation, Vector3.zero, Vector3.zero);
			return;
		}
		Vector3 pos = hand.position + hand.rotation * heldPos;
		Quaternion rot = hand.rotation * heldRot;
		flying.transform.SetPositionAndRotation(pos, rot);
		if (flying.TryGetComponent(out Rigidbody rb))
		{
			rb.position = pos;
			rb.rotation = rot;
		}
	}

	// That player's hand (by: their owner id): your own monster's follower, else their ape's.
	private static Transform Hand(int by, bool right)
	{
		NetworkApe local = NetworkApe.Local;
		int me = local == null ? PlayerRef.None.PlayerId : local.owner;
		if (me == by && MonsterPlayer.Local != null)
		{
			return right ? MonsterPlayer.Local.rightFollower : MonsterPlayer.Local.leftFollower;
		}
		foreach (NetworkApe a in NetworkApe.All)
		{
			if (a != null && a.owner == by)
			{
				return right ? a.rightHand : a.leftHand;
			}
		}
		return null;
	}

	// A version's sane (have: ours): not negative; at most 16777216 while we've heard none, else at most 1000
	// ahead of ours.
	private static bool SaneDoorVersion(int version, int have)
	{
		if (version < 0)
		{
			return false;
		}
		if (have < 1)
		{
			return (uint)version < 0x1000001u;
		}
		return version - have < 1001;
	}

	public static void Offer(int mask, int version, int by)
	{
		if (Version > version)
		{
			return;
		}
		if (Version == version && By >= by)
		{
			return;
		}
		if (!SaneDoorVersion(version, Version))
		{
			return;
		}
		Take(mask, version, by);
	}

	private static void Take(int mask, int version, int by)
	{
		int had = Version;
		Mask = mask;
		Version = version;
		By = by;
		if (had != 0)
		{
			return;
		}
		foreach (GillaDoor d in doors)
		{
			d.Snap();
		}
	}

	// What another player says the doors are (their NetworkApe's).
	public static void Offer(NetworkApe from, int mask, int version, int by)
	{
		if (from == null || from.Object == null)
		{
			return;
		}
		NetworkObject o = from.Object;
		if (!o.Runner || !o.Runner.Exists(o))
		{
			return;
		}
		bool master = GillaRoomMaster.IsMaster(from.Runner, from.ownerRef);
		if (master)
		{
			if (version >= 0 && Mask != mask)
			{
				float now = Time.unscaledTime;
				if (masterOffSince < 0f)
				{
					masterOffSince = now;
				}
				else if (now - masterOffSince >= 12f)
				{
					masterOffSince = -1f;
					Take(mask, version, by);
					return;
				}
			}
			else
			{
				masterOffSince = -1f;
			}
		}
		if (Version > version)
		{
			return;
		}
		if (Version == version && By >= by)
		{
			return;
		}
		if (!SaneDoorVersion(version, Version))
		{
			return;
		}
		Take(mask, version, by);
	}

	public static void NewRoom()
	{
		Mask = 0;
		Version = 0;
		By = -1;
		masterOffSince = -1f;
		NewModeRoom();
		foreach (GillaDoor d in doors)
		{
			if (d.modeMap)
			{
				d.NewRound();
			}
			else
			{
				d.Snap();
			}
		}
	}

	// Your own body (the first-person ape's tearing copy that sheds pieces, else the first).
	// (DoorB's method; left here as it was.)
	private static Dismemberment YourBody()
	{
		NetworkBootstrap boot = NetworkBootstrap.Instance;
		if (boot == null || boot.tearing == null)
		{
			return null;
		}
		Dismemberment[] copies = boot.tearing.copies;
		if (copies == null || copies.Length == 0)
		{
			return null;
		}
		for (int i = 0; i < copies.Length; i++)
		{
			if (copies[i] != null && copies[i].spawnPieces)
			{
				return copies[i];
			}
		}
		return copies[0];
	}
}
