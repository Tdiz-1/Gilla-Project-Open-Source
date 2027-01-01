// ORIGINAL PROJECT ATTRIBUTION
// Project made by Tdiz (https://github.com/Tdiz-1). This notice must not be removed.
// Please preserve the original developer credits and attribution.
// This project contains substantial restoration, development,
// optimization, and implementation work by the credited developer.
// Future modifications and contributions should retain existing
// attribution and acknowledge the original work.

// Rebuilt from the decompiled build (IL2CPP ISIL of the shipped Gilla build), not the original source.
// A monster on the network: its state authority runs its MonsterBrain and writes what everyone else's
// copy (a puppet) shows. Catches are claimed by the caught (RPC_Caught: your own headset says when it
// has you, the one running it checks). Monsters spawned for an owner (ForOwner, SpawnFor: the room's
// master spawns them when the server says the asker is an owner, at most 4 each).
using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using Fusion;

public class MonsterNet : NetworkBehaviour
{
	public MonsterBrain brain;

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

	// The player it's after.
	[Networked]
	private PlayerRef Prey { get; set; }

	[Networked]
	[Capacity(16)]
	private NetworkArray<Vector4> Hurts => default;

	// The player it was spawned for (SpawnFor). None for the map's own.
	[Networked]
	public PlayerRef ForOwner { get; set; }

	private int seenKills;
	private int seenHurts;
	private int quietUpTo;
	private float nextClaim;
	private float claimedAt = -100f;

	private static readonly List<MonsterNet> spawned = new List<MonsterNet>();

	// For MonsterDirector's spawns of the map's own monsters: marks them so on the headset that made them.
	public static readonly NetworkRunner.OnBeforeSpawned FromGame = (runner, o) =>
	{
		if (o == null) return;
		MonsterNet m = o.GetComponentInChildren<MonsterNet>(true);
		if (m != null) m.fromGame = true;
	};

	private bool fromGame;

	public float SpawnedAt { get; private set; }

	private string kindName;

	private float nextOwnerLook;

	public string KindName
	{
		get
		{
			if (kindName == null) kindName = name.Replace("(Clone)", "").Trim();
			return kindName;
		}
	}

	public bool MadeHere => fromGame;

	[RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
	private static void ForgetSpawned()
	{
		spawned.Clear();
	}

	// For runner.Spawn: marks the new monster as spawned for this player.
	public static NetworkRunner.OnBeforeSpawned ForOwnerOf(PlayerRef owner)
	{
		return (runner, o) =>
		{
			if (o == null) return;
			MonsterNet m = o.GetComponentInChildren<MonsterNet>(true);
			if (m == null) return;
			m.fromGame = true;
			m.ForOwner = owner;
		};
	}

	// The room's master puts MonsterCatalog's monster number `index` on its feet here, for an owner.
	public static void SpawnFor(NetworkRunner runner, PlayerRef owner, int index, Vector3 feet, Quaternion facing)
	{
		if (runner == null || !runner.IsRunning || !runner.IsSharedModeMasterClient) return;
		MonsterCatalog cat = MonsterCatalog.Get();
		if (cat == null || index < 0) return;
		MonsterCatalog.Entry[] list = cat.monsters;
		if (list == null || index >= list.Length) return;
		MonsterCatalog.Entry e = list[index];
		if (e == null || e.prefab == null) return;
		if (e.prefab.GetComponentInChildren<MonsterNet>(true) == null) return;
		if (!e.prefab.TryGetComponent<NetworkObject>(out NetworkObject prefab)) return;
		bool? says = NetworkApe.OwnerSays(owner);
		if (!(says.HasValue && says.Value))
		{
			string uid = runner.GetPlayerUserId(owner) ?? "";
			Debug.LogWarning(string.Format("[MonsterNet] player {0} ({1}) asked for a {2} from the owner's menu, and the server {3} they're an owner: not spawned", owner.PlayerId, uid, e.name, says.HasValue ? "doesn't say" : "hasn't said yet"));
			return;
		}
		int theirs = 0;
		foreach (MonsterNet m in spawned)
		{
			if (m != null && m.Live && !m.Dead && m.ForOwner == owner) theirs++;
		}
		if (theirs >= 4) return;
		try
		{
			runner.Spawn(prefab, feet, facing, null, ForOwnerOf(owner), (NetworkSpawnFlags)2);
		}
		catch (Exception ex)
		{
			Debug.LogWarning("[MonsterNet] couldn't spawn player " + owner.PlayerId.ToString() + "'s " + e.name + ": " + ex.Message);
		}
	}

	// Sent by the one it has (their own headset says so: HasYouHere); the one running it checks.
	[Rpc(RpcSources.All, RpcTargets.StateAuthority)]
	public void RPC_Caught(RpcInfo info = default)
	{
		if (brain != null) brain.Claimed(info.Source);
	}

	public bool CanSay => IsAuthority && HurtsMade < 16;

	public void Say(Vector4 said)
	{
		if (!CanSay) return;
		NetworkArray<Vector4> hurts = Hurts;
		hurts.Set(HurtsMade, said);
		HurtsMade = HurtsMade + 1;
		seenHurts = HurtsMade;
	}

	public bool Live
	{
		get
		{
			if (Object == null) return false;
			if (!Object.Runner) return false;
			return Object.Runner.Exists(Object);
		}
	}

	public bool IsAuthority => Live && Object != null && Object.HasStateAuthority;

	public override void Spawned()
	{
		spawned.RemoveAll(m => m == null);
		spawned.Add(this);
		SpawnedAt = Time.unscaledTime;
		seenKills = Kills;
		brain.Puppet = Object == null || !Object.HasStateAuthority;
		if (Object != null && Object.HasStateAuthority && HurtsMade == 0) HealthLeft = brain.Health;
		quietUpTo = HurtsMade;
		if (Dead) brain.ShowDeath();
	}

	public override void Despawned(NetworkRunner runner, bool hasState)
	{
		spawned.Remove(this);
	}

	private static bool InRoom(NetworkRunner runner, PlayerRef p)
	{
		if (runner == null) return false;
		foreach (PlayerRef q in runner.ActivePlayers)
		{
			if (q == p) return true;
		}
		return false;
	}

	public void KillStarted(PlayerRef victim)
	{
		if (!IsAuthority) return;
		Victim = victim;
		Kills = Kills + 1;
		seenKills = Kills;
	}

	public override void FixedUpdateNetwork()
	{
		brain.Puppet = Object == null || !Object.HasStateAuthority;
		if (Object == null || !Object.HasStateAuthority) return;
		if (ForOwner != PlayerRef.None && Time.unscaledTime >= nextOwnerLook)
		{
			nextOwnerLook = Time.unscaledTime + 2f;
			if (!InRoom(Runner, ForOwner))
			{
				Debug.Log(string.Format("[MonsterNet] player {0}, whose {1} this was, has left: taken out", ForOwner.PlayerId, name.Replace("(Clone)", "").Trim()));
				Runner.Despawn(Object);
				return;
			}
		}
		Speed = Said(brain.AnimSpeed, Speed, 0.02f);
		Pace = Said(brain.AnimPace, Pace, 0.02f);
		Look = Said(brain.LookPoint, Look, 0.03f);
		LookWeight = Said(brain.LookWeight, LookWeight, 0.02f);
		Prying = brain.Prying;
		Climb = Said(brain.ClimbPitch, Climb, 0.01f);
		Chasing = brain.Chasing;
		Dead = brain.Dead;
		HealthLeft = brain.Health;
		SnareLeft = Said(brain.SnareLeft, SnareLeft, 0.1f);
		Prey = brain.PreyPlayer;
	}

	// What to send: the new value once it's moved a step (or hit 0 or 1), else what was sent.
	public static float Said(float now, float was, float step)
	{
		if (now == was || float.IsNaN(now)) return was;
		if (now == 0f || now == 1f) return now;
		return Mathf.Abs(now - was) >= step ? now : was;
	}

	public static Vector3 Said(Vector3 now, Vector3 was, float step)
	{
		if (float.IsNaN(now.x + now.y + now.z)) return was;
		if (now == Vector3.zero) return now;
		return (now - was).sqrMagnitude < step * step ? was : now;
	}

	private void CatchUp()
	{
		if (brain.Hurt == null) return;
		while (seenHurts < HurtsMade)
		{
			brain.Hurt.Take(Hurts[seenHurts], seenHurts >= quietUpTo);
			seenHurts++;
		}
	}

	public override void Render()
	{
		bool mine = Object != null && Object.HasStateAuthority;
		brain.Puppet = !mine;
		CatchUp();
		if (Object != null && Object.HasStateAuthority) return;
		if (Dead)
		{
			brain.ShowDeath();
			return;
		}
		if (HealthLeft > 0f) brain.HeardHealth(HealthLeft);
		brain.ShowSnare(SnareLeft);
		brain.ShowPuppet(Speed, Pace, Look, LookWeight);
		if (brain.Prying != (bool)Prying) brain.ShowPry(Prying);
		if (brain.ClimbPitch != Climb) brain.ShowClimb(Climb);
		if (brain.Chasing != (bool)Chasing) brain.ShowChasing(Chasing);
		if (Prey == Runner.LocalPlayer && Time.unscaledTime >= nextClaim && brain.HasYouHere())
		{
			nextClaim = Time.unscaledTime + 0.25f;
			claimedAt = Time.unscaledTime;
			RPC_Caught();
		}
		if (Kills == seenKills) return;
		seenKills = Kills;
		if (Victim == Runner.LocalPlayer)
		{
			if (Time.unscaledTime - claimedAt > 2f) return;
			brain.PlayKill();
			if (KillCam.Local != null) KillCam.Local.Begin(brain);
			return;
		}
		brain.PlayKill();
	}
}
