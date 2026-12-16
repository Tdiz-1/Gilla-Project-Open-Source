// ORIGINAL PROJECT ATTRIBUTION
// Please preserve the original developer credits and attribution.
// This project contains substantial restoration, development,
// optimization, and implementation work by the credited developer.
// Future modifications and contributions should retain existing
// attribution and acknowledge the original work.

// Reconstructed from the IL2CPP build (decompiled, not the original source).
// A monster on the network: its state authority runs its MonsterBrain and writes what everyone else's
// copy (a puppet) shows. Updated to the shipped build: who it's after (Prey) and catches claimed by
// the caught (RPC_Caught: your own headset says when it has you, the one running it checks and kills);
// monsters spawned for a player (ForOwner, SpawnFor); a monster nobody runs any more (its runner left)
// taken over by the room's master client; and on each headset a judgement of whether the monster
// belongs in the room at all (the map's own, a fallback for a missing one, or a player's) - one that
// doesn't is refused here (RefusedHere: hidden and harmless on this headset, taken out by
// MonsterDirector should this headset ever run it). Nobody is kicked or reported for it.
using System.Collections.Generic;
using System.Reflection;
using UnityEngine;
using Fusion;

public class MonsterNet : NetworkBehaviour
{
	public MonsterBrain brain;
	private const int MostHurts = 16;
	// At most this many monsters spawned for any one player at once.
	private const int MostForOwner = 2;
	// A claim is heard at most this often (s), and sent at most this often.
	private const float ClaimEvery = 0.15f;
	private const float SendClaimEvery = 0.3f;
	private int seenKills;
	private int seenHurts;
	private int quietUpTo;
	private float nextClaim;
	private float claimedAt = -999f;
	// Every live monster on this headset, newest last.
	private static readonly List<MonsterNet> spawned = new List<MonsterNet>();
	// Counted as one of the map's monsters here (its kind's spots): not a player's, not refused.
	private bool counted;
	// For MonsterDirector's spawns of the map's own monsters: marks them so on the headset that made them.
	public static readonly NetworkRunner.OnBeforeSpawned FromGame = (runner, o) =>
	{
		MonsterNet m = o != null ? o.GetComponent<MonsterNet>() : null;
		if (m != null)
		{
			m.fromGame = true;
		}
	};
	private bool fromGame;
	private bool judgeHere;
	// Judged too soon to tell whether whoever spawned it is staff (their published titles hadn't come):
	// judged again once they have, or at this time at the latest.
	private float judgeAgainBy;
	private const float StaffWait = 15f;
	// Asking for the state authority of one nobody runs (or one spawned for us): when we last did, and
	// how long before asking again.
	private float ownerAskedAt = -999f;
	private static float OwnerWait = 3f;
	private float nextOwnerLook;
	// Told once a room: the master's monsters past what the map has room for.
	private static int overMap;
	private static string overMapRoom;
	private static bool overMapTold;

	private const BindingFlags AnyMember = BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance | BindingFlags.Static;

	[Networked]
	private float Speed { get; set; }

	[Networked]
	private float Pace { get; set; }

	[Networked]
	private Vector3 Look { get; set; }

	[Networked]
	private float LookWeight { get; set; }

	[Networked]
	private PlayerRef Victim { get; set; }

	[Networked]
	private int Kills { get; set; }

	[Networked]
	private NetworkBool Chasing { get; set; }

	[Networked]
	private NetworkBool Prying { get; set; }

	[Networked]
	private float Climb { get; set; }

	[Networked]
	private NetworkBool Dead { get; set; }

	[Networked]
	private float HealthLeft { get; set; }

	[Networked]
	private float SnareLeft { get; set; }

	[Networked]
	private int HurtsMade { get; set; }

	// The player it's after (none while it's after no one, or after a dummy).
	[Networked]
	private PlayerRef Prey { get; set; }

	[Networked]
	[Capacity(16)]
	private NetworkArray<Vector4> Hurts { get; }

	// The player it was spawned for (SpawnFor): theirs to run. None for the map's own.
	[Networked]
	public PlayerRef ForOwner { get; set; }

	// This headset won't have it: it's hidden and harmless here (see the top).
	public bool RefusedHere { get; private set; }

	[RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
	private static void ForgetSpawned()
	{
		spawned.Clear();
		overMap = 0;
		overMapRoom = null;
		overMapTold = false;
	}

	// For runner.Spawn: marks the new monster as spawned for this player.
	public static NetworkRunner.OnBeforeSpawned ForOwnerOf(PlayerRef owner)
	{
		return (runner, o) =>
		{
			MonsterNet m = o != null ? o.GetComponent<MonsterNet>() : null;
			if (m != null)
			{
				m.ForOwner = owner;
			}
		};
	}

	// Puts MonsterCatalog's monster number `index` (1 on) on its feet here, facing so, for the player
	// (theirs to run: they take it over if someone else made it). Out of a room it's made locally.
	public static void SpawnFor(NetworkRunner runner, PlayerRef owner, int index, Vector3 feet, Quaternion facing)
	{
		MonsterCatalog.Entry e = MonsterCatalog.Of(index);
		if (e == null || e.prefab == null)
		{
			Debug.LogWarning("[MonsterNet] no monster number " + index + " to spawn");
			return;
		}
		if (runner == null || !runner.IsRunning)
		{
			UnityEngine.Object.Instantiate(e.prefab, feet, facing);
			return;
		}
		NetworkObject prefab;
		if (!e.prefab.TryGetComponent<NetworkObject>(out prefab))
		{
			Debug.LogWarning("[MonsterNet] " + e.prefab.name + " has no NetworkObject, so it can't go on the network");
			return;
		}
		int theirs = 0;
		for (int i = 0; i < spawned.Count; i++)
		{
			MonsterNet m = spawned[i];
			if (m != null && m.Live && m.ForOwner == owner)
			{
				theirs++;
			}
		}
		if (theirs >= MostForOwner)
		{
			Debug.Log(string.Format("[MonsterNet] player {0} already has {1} monsters of their own: not spawning another", owner.PlayerId, theirs));
			return;
		}
		runner.Spawn(prefab, feet, facing, null, ForOwnerOf(owner), NetworkSpawnFlags.SharedModeStateAuthLocalPlayer);
	}

	// Sent by the one it has (their own headset says so: HasYouHere); the one running it checks and kills.
	[Rpc(RpcSources.All, RpcTargets.StateAuthority)]
	public void RPC_Caught(RpcInfo info = default)
	{
		if (brain == null || RefusedHere)
		{
			return;
		}
		PlayerRef who = info.Source;
		if (who.IsNone && Runner != null)
		{
			who = Runner.LocalPlayer;
		}
		if (who.IsNone)
		{
			return;
		}
		float now = Time.time;
		if (now - claimedAt < ClaimEvery)
		{
			return;
		}
		claimedAt = now;
		brain.Claimed(who);
	}

	public bool CanSay
	{
		get
		{
			if (IsAuthority)
			{
				return HurtsMade < MostHurts;
			}
			return false;
		}
	}

	public void Say(Vector4 said)
	{
		if (CanSay)
		{
			NetworkArray<Vector4> hurts = Hurts;
			hurts.Set(HurtsMade, said);
			HurtsMade = HurtsMade + 1;
			seenHurts = HurtsMade;
		}
	}

	public bool Live
	{
		get
		{
			if (Object == null)
			{
				return false;
			}
			if (!Object.Runner)
			{
				return false;
			}
			return Object.Runner.Exists(Object);
		}
	}

	public bool IsAuthority
	{
		get
		{
			if (Live && Object != null)
			{
				return Object.HasStateAuthority;
			}
			return false;
		}
	}

	public override void Spawned()
	{
		spawned.RemoveAll(m => m == null);
		if (!spawned.Contains(this))
		{
			spawned.Add(this);
		}
		seenKills = Kills;
		brain.Puppet = Object == null || !Object.HasStateAuthority;
		if (Object != null && Object.HasStateAuthority)
		{
			if (HurtsMade == 0)
			{
				HealthLeft = brain.Health;
			}
		}
		quietUpTo = HurtsMade;
		nextOwnerLook = Time.unscaledTime + 1f;
		judgeHere = JudgeHere();
		if (judgeHere)
		{
			Judge();
		}
		counted = Counted();
		if (Dead)
		{
			brain.ShowDeath();
		}
	}

	public override void Despawned(NetworkRunner runner, bool hasState)
	{
		spawned.Remove(this);
		counted = false;
	}

	// One of the map's own monsters, on this headset: not one spawned for a player, not refused here.
	private bool Counted()
	{
		spawned.RemoveAll(m => m == null || !m.Live);
		if (fromGame)
		{
			// made here by MonsterDirector for one of the map's spots
			return Live;
		}
		if (RefusedHere || !ForOwner.IsNone)
		{
			return false;
		}
		return Live;
	}

	// Whether one spawned for a player stands: they're in the room, it's theirs or the master's to run,
	// and they haven't more than their share.
	private bool ForAnOwner(PlayerRef master)
	{
		PlayerRef owner = ForOwner;
		if (owner.IsNone)
		{
			return false;
		}
		if (!InRoom(Runner, owner))
		{
			return false;
		}
		PlayerRef by = RunBy();
		if (by != owner && by != master && !by.IsNone)
		{
			return false;
		}
		return OwnedFor(owner) <= MostForOwner;
	}

	private static bool InRoom(NetworkRunner runner, PlayerRef p)
	{
		if (runner == null || p.IsNone)
		{
			return false;
		}
		foreach (PlayerRef q in runner.ActivePlayers)
		{
			if (q == p)
			{
				return true;
			}
		}
		return false;
	}

	// How many live monsters here were spawned for this player (this one too), not counting refused ones.
	private int OwnedFor(PlayerRef who)
	{
		int n = 0;
		for (int i = 0; i < spawned.Count; i++)
		{
			MonsterNet m = spawned[i];
			if (m == null || !m.Live)
			{
				continue;
			}
			if (m != this && m.RefusedHere)
			{
				continue;
			}
			if (m.ForOwner == who)
			{
				n++;
			}
		}
		return n;
	}

	// How many of the map's own of this kind are here besides this one.
	private int OthersOfKind()
	{
		string kind = MonsterDirector.KindOf(this);
		int n = 0;
		for (int i = 0; i < spawned.Count; i++)
		{
			MonsterNet m = spawned[i];
			if (m == null || m == this || !m.Live)
			{
				continue;
			}
			if (!m.counted || m.RefusedHere || !m.ForOwner.IsNone)
			{
				continue;
			}
			if (MonsterDirector.KindOf(m) == kind)
			{
				n++;
			}
		}
		return n;
	}

	// There's room for it: fewer of its kind than the map allows (lost ones and fallbacks included).
	private bool MapHasRoom()
	{
		return OthersOfKind() < MonsterDirector.MostOf(MonsterDirector.KindOf(this));
	}

	private void MasterOverMap(PlayerRef master)
	{
		string room = Runner != null && Runner.SessionInfo != null ? Runner.SessionInfo.Name : "";
		if (room != overMapRoom)
		{
			overMapRoom = room;
			overMap = 0;
			overMapTold = false;
		}
		overMap++;
		if (overMapTold)
		{
			return;
		}
		overMapTold = true;
		string kind = MonsterDirector.KindOf(this);
		Debug.LogWarning(string.Format("[MonsterNet] the master client (player {0}) runs more {1} than the map has room for ({2}) in '{3}': kept, it's the room's ({4} over so far)", master.PlayerId, kind, MonsterDirector.MostOf(kind), room, overMap));
	}

	// Whether this headset judges it: one someone else runs, in a room with the map's monster spots here.
	private bool JudgeHere()
	{
		if (!Live)
		{
			return false;
		}
		if (Object.HasStateAuthority)
		{
			return false;
		}
		return MonsterDirector.SpotsOf(null) > 0;
	}

	// The map's short of its kind: fewer here than it has spots for (a fallback spawn's allowed then).
	private bool MapShortOf()
	{
		return OthersOfKind() < MonsterDirector.SpotsOf(MonsterDirector.KindOf(this));
	}

	private void Judge()
	{
		PlayerRef master = GillaNetGuard.Master(Runner);
		PlayerRef by = RunBy();
		bool ok;
		string why = null;
		if (!ForOwner.IsNone)
		{
			ok = ForAnOwner(master);
			if (!ok)
			{
				why = string.Format("a monster for player {0}, spawned by player {1}, past what they may have", ForOwner.PlayerId, by.PlayerId);
			}
		}
		else if (by == master || master.IsNone || by.IsNone)
		{
			ok = true;
			if (!MapHasRoom() && !master.IsNone)
			{
				MasterOverMap(master);
			}
		}
		else if (MenuStaff(by) == true)
		{
			// The owner menu's spawns (an owner or dev, as the server published their account): everyone keeps them.
			ok = true;
		}
		else
		{
			ok = MapShortOf() || MapHasRoom();
			if (!ok)
			{
				bool? staff = MenuStaff(by);
				if (staff == null && judgeAgainBy == 0f)
				{
					// Not known yet whether they're staff: kept in sight for now, judged again when it is.
					judgeAgainBy = Time.unscaledTime + StaffWait;
					return;
				}
				if (staff == null)
				{
					// Still can't tell (their list couldn't be read, or was never published): kept, so an owner
					// menu's spawn isn't hidden from everyone but its spawner.
					Debug.Log(string.Format("[MonsterNet] kept player {0}'s {1}: couldn't tell whether they have the owner menu", by.PlayerId, MonsterDirector.KindOf(this)));
					return;
				}
				why = string.Format("player {0} spawned more {1} than the map has room for", by.PlayerId, MonsterDirector.KindOf(this));
			}
		}
		if (ok)
		{
			return;
		}
		RefusedHere = true;
		GillaNetGuard.Refuse(this, why);
		Hide();
	}

	// Who runs it, as a player: one the master spawned is the "master client"'s (PlayerRef.MasterClient, not a
	// player's number), which is whoever's master now. Compared as it was, a master's spawn never matched the
	// master and was judged like anyone else's (and hidden on everyone else's headset when the map had no
	// room for its kind: the owner menu's Rot or Crush).
	private PlayerRef RunBy()
	{
		PlayerRef by = Object.StateAuthority;
		return by.IsMasterClient ? GillaNetGuard.Master(Runner) : by;
	}

	// Whether a player may spawn monsters from the owner menu: their account's published list (only the server
	// writes it) holds "ModMenu", the owner's tag or a dev's tag. Admins have the owner menu too but only
	// "ModMenu", so checking the two tags alone hid an admin's spawns on everyone else's headset. Null while
	// their list hasn't come (or was never published).
	private static bool? MenuStaff(PlayerRef p)
	{
		NetworkApe ape = NetworkApe.Find(p);
		if (ape == null) return null;
		return GillaOwned.OwnerMenu(ape.AccountId);
	}

	// Refused here: out of sight and out of the game on this headset.
	private void Hide()
	{
		if (brain != null)
		{
			brain.enabled = false;
		}
		Renderer[] rs = GetComponentsInChildren<Renderer>(true);
		for (int i = 0; i < rs.Length; i++)
		{
			if (rs[i] != null)
			{
				rs[i].enabled = false;
			}
		}
		AudioSource[] ss = GetComponentsInChildren<AudioSource>(true);
		for (int i = 0; i < ss.Length; i++)
		{
			if (ss[i] != null)
			{
				ss[i].mute = true;
			}
		}
		Collider[] cs = GetComponentsInChildren<Collider>(true);
		for (int i = 0; i < cs.Length; i++)
		{
			if (cs[i] != null && !(cs[i] is CharacterController))
			{
				cs[i].enabled = false;
			}
		}
	}

	public void KillStarted(PlayerRef victim)
	{
		if (IsAuthority)
		{
			Victim = victim;
			Kills = Kills + 1;
			seenKills = Kills;
		}
	}

	public override void FixedUpdateNetwork()
	{
		brain.Puppet = Object == null || !Object.HasStateAuthority;
		if (Object == null || !Object.HasStateAuthority)
		{
			return;
		}
		Speed = brain.AnimSpeed;
		Pace = brain.AnimPace;
		Look = brain.LookPoint;
		LookWeight = brain.LookWeight;
		Prying = brain.Prying;
		Climb = brain.ClimbPitch;
		Chasing = brain.Chasing;
		Dead = brain.Dead;
		HealthLeft = brain.Health;
		SnareLeft = brain.SnareLeft;
		Prey = brain.PreyPlayer;
	}

	// Whose it is: one nobody runs (its runner left the room) is taken by the master client after a
	// moment; one spawned for a player is theirs to take; one spawned for a player who's gone is
	// taken out by whoever runs it.
	private void Owners()
	{
		if (Runner == null || !Live)
		{
			return;
		}
		float now = Time.unscaledTime;
		if (now < nextOwnerLook)
		{
			return;
		}
		nextOwnerLook = now + 1f;
		// One that came before this headset knew the map (or that it ran itself till now) is judged
		// once it's someone else's.
		if (!judgeHere && JudgeHere())
		{
			judgeHere = true;
			Judge();
		}
		else if (judgeAgainBy > 0f && !RefusedHere && !Object.HasStateAuthority &&
			(MenuStaff(RunBy()) != null || now >= judgeAgainBy))
		{
			// whoever spawned it is known now (or it's waited long enough): judged for good
			judgeAgainBy = -1f;
			Judge();
		}
		counted = Counted();
		PlayerRef me = Runner.LocalPlayer;
		PlayerRef by = RunBy();
		if (Object.HasStateAuthority)
		{
			ownerAskedAt = -999f;
			if (!ForOwner.IsNone && ForOwner != me && !InRoom(Runner, ForOwner))
			{
				if (brain != null && brain.state == MonsterBrain.State.Kill)
				{
					return;
				}
				Debug.Log(string.Format("[MonsterNet] {0} was player {1}'s, who's gone: taken out", name, ForOwner.PlayerId));
				Runner.Despawn(Object);
			}
			return;
		}
		if (RefusedHere)
		{
			return;
		}
		bool want = false;
		if (!ForOwner.IsNone && ForOwner == me)
		{
			want = true;
		}
		else if (by.IsNone || !InRoom(Runner, by))
		{
			PlayerRef master = GillaNetGuard.Master(Runner);
			want = master == me;
		}
		if (!want)
		{
			ownerAskedAt = -999f;
			return;
		}
		if (ownerAskedAt < 0f)
		{
			ownerAskedAt = now - (ForOwner == me ? OwnerWait : 0f);
		}
		if (now - ownerAskedAt < OwnerWait)
		{
			return;
		}
		ownerAskedAt = now;
		Debug.Log(by.IsNone || !InRoom(Runner, by)
			? string.Format("[MonsterNet] {0} has nobody running it: taking it over", name)
			: string.Format("[MonsterNet] {0} was spawned for us: taking it over from player {1}", name, by.PlayerId));
		Object.RequestStateAuthority();
	}

	// Your own headset's word that it has you (the one running it checks, then kills).
	private void Claim()
	{
		if (Runner == null || brain == null)
		{
			return;
		}
		if (Prey != Runner.LocalPlayer || Prey.IsNone)
		{
			return;
		}
		if (Time.time < nextClaim)
		{
			return;
		}
		if (!brain.HasYouHere())
		{
			return;
		}
		nextClaim = Time.time + SendClaimEvery;
		RPC_Caught();
	}

	private void CatchUp()
	{
		if (brain.Hurt == null)
		{
			return;
		}
		while (seenHurts < HurtsMade)
		{
			MonsterWounds wounds = brain.Hurt;
			NetworkArray<Vector4> hurts = Hurts;
			Vector4 said = hurts[seenHurts];
			typeof(MonsterWounds).GetMethod("Take", AnyMember, null, new[] { typeof(Vector4), typeof(bool) }, null)?.Invoke(wounds, new object[] { said, quietUpTo <= seenHurts }); /* ? */
			seenHurts++;
		}
	}

	public override void Render()
	{
		bool authority = Object != null && Object.HasStateAuthority;
		brain.Puppet = !authority;
		Owners();
		if (RefusedHere)
		{
			if (authority)
			{
				return;
			}
			seenKills = Kills;
			seenHurts = HurtsMade;
			return;
		}
		CatchUp();
		if (Object != null && Object.HasStateAuthority)
		{
			return;
		}
		Claim();
		if (Dead)
		{
			brain.ShowDeath();
			return;
		}
		if (HealthLeft > 0f)
		{
			brain.HeardHealth(HealthLeft);
		}
		brain.ShowSnare(SnareLeft);
		brain.ShowPuppet(Speed, Pace, Look, LookWeight);
		if (brain.Prying != (bool)Prying)
		{
			brain.ShowPry(Prying);
		}
		if (brain.ClimbPitch != Climb)
		{
			brain.ShowClimb(Climb);
		}
		if (brain.Chasing != (bool)Chasing)
		{
			brain.ShowChasing(Chasing);
		}
		if (Kills == seenKills)
		{
			return;
		}
		seenKills = Kills;
		brain.PlayKill();
		PlayerRef victim = Victim;
		if (victim == Runner.LocalPlayer)
		{
			if (KillCam.Local != null)
			{
				KillCam cam = KillCam.Local;
				MonsterBrain killer = brain;
				if (!cam.Busy)
				{
					if (cam.head != null)
					{
						typeof(KillCam).GetMethod("Freeze", AnyMember, null, System.Type.EmptyTypes, null)?.Invoke(cam, null); /* ? */
						typeof(KillCam).GetProperty("Killer", AnyMember)?.SetValue(cam, killer); /* ? */
						FieldInfo onceAtField = typeof(KillCam).GetField("onceAt", AnyMember); /* ? */
						if (onceAtField != null)
						{
							onceAtField.SetValue(cam, null);
						}
						else
						{
							typeof(KillCam).GetProperty("onceAt", AnyMember)?.SetValue(cam, null); /* ? */
						}
						typeof(KillCam).GetMethod("Buzz", AnyMember, null, new[] { typeof(float), typeof(float) }, null)?.Invoke(null, new object[] { 0.8f, 0.25f }); /* ? */
					}
				}
			}
		}
	}
}
