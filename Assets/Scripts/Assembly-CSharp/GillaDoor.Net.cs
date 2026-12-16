// ORIGINAL PROJECT ATTRIBUTION
// Please preserve the original developer credits and attribution.
// This project contains substantial restoration, development,
// optimization, and implementation work by the credited developer.
// Future modifications and contributions should retain existing
// attribution and acknowledge the original work.

// The shipped build's later GillaDoor networking (rebuilt from its metadata: no method bodies
// survived). The doors' states still travel as before (every ape's NetworkApe Doors / ModeShut ...,
// the newest version wins: Offer, OfferMode), but what another player offers is looked at first
// (Offer(NetworkApe ...), OfferMode(NetworkApe ...)):
// - a version far ahead of ours isn't sane (SaneDoorVersion) unless the master client offers it;
// - a change that opens the locked room's door (keycardOnly) has to come from someone working it
//   (near it or its reader: Workers, WorkedFrom), a door pried or blown open from where a monster is,
//   a blown door back in its frame from when it's due (LeftToGo), a BE THE MONSTER door knocked off
//   its frame from a monster player (ModeFromThem); anything else (a button anywhere, a door shutting
//   itself) goes;
// - a player changing doors too often has the rest ignored a moment (Spent: GillaNetGuard);
// - should the master client's doors stay unlike ours for a while, the master's are taken
//   (masterOffSince, modeOffSince), so nobody's left out of step by a refusal.
// Nothing is kicked or reported: what fails is only ignored (GillaNetGuard.Ignore).
// Also: a byte for each door (Code, Number: NetworkApe's RPC_DoorCut) and for the doors a monster
// player's fist can knock (Punchable, PunchCode, PunchedDoor: RPC_DoorPunch).
using System.Collections.Generic;
using Fusion;
using UnityEngine;

public partial class GillaDoor
{
	private const float Resync = 3f;          // the master's doors unlike ours this long: take them
	private const int VersionsAhead = 64;     // a version this far ahead of ours isn't sane
	private const float WorkReach = 6f;       // a player this near a door, or what works it, works it (m)
	private const float MonsterReach = 7f;
	private const float DueSlack = 3f;        // a blown door may be back this long before it's due here
	private static float modeOffSince = -1f;
	private static float masterOffSince = -1f;
	private readonly List<NetworkApe> workers = new List<NetworkApe>();
	private float workersAt = -10f;
	private Transform[] controls;

	// A BE THE MONSTER door a monster player's fist can knock now (in its frame, its slab there to hit).
	public bool Punchable
	{
		get
		{
			if (!modeMap || Blown)
			{
				return false;
			}
			Collider box = SlabBox;
			return box != null && box.enabled;
		}
	}

	// What NetworkApe's RPC_DoorPunch calls this door.
	public byte PunchCode
	{
		get { return (byte)index; }
	}

	// The door a punch's code names (PunchCode), if it's one that can be punched.
	public static GillaDoor PunchedDoor(byte code)
	{
		GillaDoor d = ModeDoor(code);
		if (d == null || !d.modeMap)
		{
			return null;
		}
		return d;
	}

	// What a byte calls this door (NetworkApe's RPC_DoorCut): a BE THE MONSTER door its index (as
	// ModeDoor has it), any other its index with the top bit set.
	public byte Code
	{
		get
		{
			if (modeMap)
			{
				return (byte)(index & 0x7F);
			}
			return (byte)(0x80 | (index & 0x7F));
		}
	}

	// The door a byte calls (Code).
	public static GillaDoor Number(byte code)
	{
		if ((code & 0x80) != 0)
		{
			return BaseDoor(code & 0x7F);
		}
		return ModeDoor(code);
	}

	// What another player says the BE THE MONSTER doors are (their NetworkApe's).
	public static void OfferMode(NetworkApe from, int shut, int broken, int version, int by)
	{
		if (from == null || from.IsLocal)
		{
			OfferMode(shut, broken, version, by);
			return;
		}
		if (Owner(from))
		{
			if (shut != ModeShut || broken != ModeBroken)
			{
				if (modeOffSince < 0f)
				{
					modeOffSince = Time.time;
				}
				else if (Time.time - modeOffSince > Resync)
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
		if (shut != ModeShut || broken != ModeBroken)
		{
			if (!ModeFromThem(from, shut, broken))
			{
				GillaNetGuard.Ignore(from, "BE THE MONSTER doors", 3);
				return;
			}
			if (Spent(from))
			{
				return;
			}
		}
		TakeMode(shut, broken, version, by);
	}

	// Whether that player could have made the BE THE MONSTER doors so from ours: a door knocked off
	// its frame by a monster player near it (or the master's say).
	private static bool ModeFromThem(NetworkApe from, int shut, int broken)
	{
		if (Owner(from) || Staff(from))
		{
			return true;
		}
		int newlyBroken = broken & ~ModeBroken;
		for (int i = 0; i < 32; i++)
		{
			if (((newlyBroken >> i) & 1) == 0)
			{
				continue;
			}
			GillaDoor d = ModeDoor(i);
			if (d == null)
			{
				continue;
			}
			if (!from.IsMonster || !d.WorkedFrom(from))
			{
				return false;
			}
		}
		return true;
	}

	// Whether a BE THE MONSTER version (and by whom) is newer than ours.
	private static bool NewerMode(int version, int by)
	{
		if (ModeVersion > version)
		{
			return false;
		}
		if (ModeVersion == version && by <= ModeBy)
		{
			return false;
		}
		return true;
	}

	private static void TakeMode(int shut, int broken, int version, int by)
	{
		ModeShut = shut;
		ModeBroken = broken;
		ModeVersion = version;
		ModeBy = by;
		if (!modeHeard)
		{
			modeHeard = true;
			foreach (GillaDoor d in doors)
			{
				if (d.modeMap)
				{
					d.Snap();
				}
			}
		}
	}

	// A version's sane (have: ours): not from before the room, not far ahead of what we've heard
	// (anything goes while we've heard nothing).
	private static bool SaneDoorVersion(int version, int have)
	{
		if (version < 0)
		{
			return false;
		}
		if (have <= 0)
		{
			return true;
		}
		return version - have <= VersionsAhead;
	}

	private static void Take(int mask, int version, int by)
	{
		int oldVersion = Version;
		Mask = mask;
		Version = version;
		By = by;
		if (oldVersion == 0)
		{
			foreach (GillaDoor door in doors)
			{
				door.Snap();
			}
		}
	}

	// What another player says the doors are (their NetworkApe's).
	public static void Offer(NetworkApe from, int mask, int version, int by)
	{
		if (from == null || from.IsLocal)
		{
			Offer(mask, version, by);
			return;
		}
		bool master = Owner(from);
		if (master)
		{
			if (mask != Mask)
			{
				if (masterOffSince < 0f)
				{
					masterOffSince = Time.time;
				}
				else if (Time.time - masterOffSince > Resync && version > 0)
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
		if (Version > version || (Version == version && by <= By))
		{
			return;
		}
		if (!master && !SaneDoorVersion(version, Version))
		{
			GillaNetGuard.Ignore(from, "doors' version " + version, 3);
			return;
		}
		if (mask != Mask)
		{
			if (!FromThem(from, Mask, mask))
			{
				int one = OneDoor(Mask ^ mask);
				GillaNetGuard.Ignore(from, one >= 0 ? "door " + one : "doors", 3);
				return;
			}
			if (Spent(from))
			{
				return;
			}
		}
		Take(mask, version, by);
	}

	// Whether that player could have brought the doors from have to want.
	private static bool FromThem(NetworkApe from, int have, int want)
	{
		if (Owner(from) || Staff(from))
		{
			return true;
		}
		int changed = have ^ want;
		if (changed == 0)
		{
			return true;
		}
		for (int i = 0; i < 16; i++)
		{
			int open = 1 << i;
			int pried = i + PriedShift < 32 ? 1 << (i + PriedShift) : 0;
			int blown = i <= 7 ? 1 << (i + BlownShift) : 0;
			if ((changed & (open | pried | blown)) == 0)
			{
				continue;
			}
			GillaDoor d = BaseDoor(i);
			if (d == null)
			{
				continue;   // a door we haven't got: theirs to say
			}
			bool opens = (want & open) != 0 && (have & open) == 0;
			bool prying = pried != 0 && (want & pried) != 0 && (have & pried) == 0;
			bool blowing = blown != 0 && (want & blown) != 0 && (have & blown) == 0;
			bool backIn = blown != 0 && (want & blown) == 0 && (have & blown) != 0;
			if ((prying || blowing) && !d.MonsterNear() && !d.WorkedFrom(from))
			{
				return false;
			}
			if (backIn && d.LeftToGo > DueSlack && !d.WorkedFrom(from))
			{
				return false;
			}
			if (opens && d.keycardOnly && !prying && !blowing && !d.WorkedFrom(from))
			{
				return false;
			}
		}
		return true;
	}

	// The owner or a dev (the owner menu's OPEN / CLOSE / RESET ALL DOORS: theirs to say, wherever they are).
	private static bool Staff(NetworkApe from)
	{
		return from != null && GillaOwned.IsStaff(from.AccountId) == true;
	}

	// That player's changing doors too often (true: this one's ignored).
	private static bool Spent(NetworkApe from)
	{
		PlayerRef who = from.Owner;
		if (who.IsNone && from.Object != null)
		{
			who = from.Object.StateAuthority;
		}
		if (who.IsNone)
		{
			return false;
		}
		return !GillaNetGuard.Spend(who, GillaNetGuard.Kind.Door, 2f, 8f);
	}

	// The one door the bits are (its index), or -1 for none or several.
	private static int OneDoor(int bits)
	{
		int found = -1;
		for (int i = 0; i < 32; i++)
		{
			if (((bits >> i) & 1) == 0)
			{
				continue;
			}
			int door = i % PriedShift;
			if (i >= BlownShift)
			{
				door = i - BlownShift;
			}
			if (found >= 0 && found != door)
			{
				return -1;
			}
			found = door;
		}
		return found;
	}

	// The map's own door (not a BE THE MONSTER one) with that index.
	private static GillaDoor BaseDoor(int index)
	{
		foreach (GillaDoor d in doors)
		{
			if (d != null && !d.modeMap && d.index == index)
			{
				return d;
			}
		}
		return null;
	}

	// Whether that ape is the room's master client's.
	private static bool Owner(NetworkApe a)
	{
		if (a == null || a.Object == null || !a.Object.IsValid)
		{
			return false;
		}
		NetworkRunner runner = a.Object.Runner;
		if (runner == null)
		{
			return false;
		}
		PlayerRef p = a.Owner;
		if (p.IsNone)
		{
			p = a.Object.StateAuthority;
		}
		return GillaNetGuard.IsMaster(runner, p);
	}

	// How long till a door blown off its frame is back in it (s).
	private float LeftToGo
	{
		get
		{
			if (!Blown)
			{
				return 0f;
			}
			return Mathf.Max(0f, blownAt + blownResetSeconds - Time.time);
		}
	}

	// Whether that ape's working this door (near it, or what opens it).
	private bool WorkedFrom(NetworkApe a)
	{
		if (a == null)
		{
			return false;
		}
		if (a.head == null && a.leftHand == null && a.rightHand == null)
		{
			return true;   // no ape to look at yet: the benefit of the doubt
		}
		return Workers().Contains(a);
	}

	// The apes near this door or what works it (its buttons, its card reader, its fuse box), looked at
	// at most twice a second.
	private List<NetworkApe> Workers()
	{
		if (Time.time - workersAt < 0.5f)
		{
			return workers;
		}
		workersAt = Time.time;
		workers.Clear();
		if (controls == null)
		{
			controls = Controls();
		}
		float reach2 = WorkReach * WorkReach;
		Vector3 foot = panel != null ? Foot : transform.position;
		foreach (NetworkApe a in NetworkApe.All)
		{
			if (a == null)
			{
				continue;
			}
			float size = Mathf.Max(1f, a.transform.lossyScale.y);
			float r2 = reach2 * size * size;
			if (Near(a, foot, r2))
			{
				workers.Add(a);
				continue;
			}
			for (int i = 0; i < controls.Length; i++)
			{
				if (controls[i] != null && Near(a, controls[i].position, r2))
				{
					workers.Add(a);
					break;
				}
			}
		}
		return workers;
	}

	private static bool Near(NetworkApe a, Vector3 p, float r2)
	{
		if (a.head != null && (a.head.position - p).sqrMagnitude <= r2)
		{
			return true;
		}
		if (a.leftHand != null && (a.leftHand.position - p).sqrMagnitude <= r2)
		{
			return true;
		}
		return a.rightHand != null && (a.rightHand.position - p).sqrMagnitude <= r2;
	}

	// What works this door from elsewhere: its buttons, its card reader, its fuse box.
	private Transform[] Controls()
	{
		List<Transform> found = new List<Transform>();
		foreach (GillaDoorButton b in FindObjectsByType<GillaDoorButton>(FindObjectsInactive.Include, FindObjectsSortMode.None))
		{
			if (b != null && b.door == this)
			{
				found.Add(b.transform);
			}
		}
		foreach (GillaKeycardReader k in FindObjectsByType<GillaKeycardReader>(FindObjectsInactive.Include, FindObjectsSortMode.None))
		{
			if (k != null && k.door == this)
			{
				found.Add(k.transform);
			}
		}
		foreach (GillaFuseBox f in FindObjectsByType<GillaFuseBox>(FindObjectsInactive.Include, FindObjectsSortMode.None))
		{
			if (f != null && f.door == this)
			{
				found.Add(f.transform);
			}
		}
		return found.ToArray();
	}

	// A monster (the map's, or a monster player) near enough to have pried or blown this door.
	private bool MonsterNear()
	{
		Vector3 foot = panel != null ? Foot : transform.position;
		float r2 = MonsterReach * MonsterReach;
		foreach (MonsterBrain m in MonsterBrain.All)
		{
			if (m != null && (m.transform.position - foot).sqrMagnitude <= r2)
			{
				return true;
			}
		}
		foreach (NetworkApe a in NetworkApe.All)
		{
			if (a != null && a.IsMonster && a.head != null && (a.head.position - foot).sqrMagnitude <= r2 * 2f)
			{
				return true;
			}
		}
		return false;
	}

	// Your own body (the first-person ape's tearing copy that sheds pieces, else the first).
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

	[RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
	private static void ForgetOffers()
	{
		modeOffSince = -1f;
		masterOffSince = -1f;
	}
}
