// ORIGINAL PROJECT ATTRIBUTION
// Project made by Tdiz (https://github.com/Tdiz-1). This notice must not be removed.
// Please preserve the original developer credits and attribution.
// This project contains substantial restoration, development,
// optimization, and implementation work by the credited developer.
// Future modifications and contributions should retain existing
// attribution and acknowledge the original work.

// RECOVERED: rebuilt from the decompiled build (IL2CPP ISIL + ARM64 of GillaPvpRound), not the original source.
// BARREL PVP's round, run by its state authority: the map vote (Phase 0), the mode vote (Phase 3), the
// fight (Phase 1) and the result (Phase 2). In the fight players are knocked off the map (Off: a knock to
// whoever hit them, and out in modes where off means out), and in the hot barrel mode (Mode 2) a burning
// barrel is passed from player to player until its fuse runs out on someone.
// Phase: 0 map vote, 1 fight, 2 over, 3 mode vote. Players' parts: 1 in, 2 out.
// Mode (GillaPvpVote.ModeName): 0, 1 and 2 (2 = the hot barrel). Off means out in modes 0 and 2.
using System.Collections.Generic;
using System.Linq;
using System.Runtime.InteropServices;
using Fusion;
using UnityEngine;
using UnityEngine.Scripting;

public class GillaPvpRound : NetworkBehaviour
{
	// The build's solo-test dummies (GillaPvpDummies) use refs from 30000 up.
	private const int DummyBase = 30000;

	public static int SoloDummies = 3;

	private static readonly GillaRoomMaster.Single<GillaPvpRound> rounds = new GillaRoomMaster.Single<GillaPvpRound>();

	// When each player was last knocked off (s, sim time): one knock-off at most every 2 s.
	private readonly Dictionary<PlayerRef, float> offAt = new Dictionary<PlayerRef, float>();

	// When each player was first seen in the round but out of the arena.
	private readonly Dictionary<PlayerRef, float> awayFrom = new Dictionary<PlayerRef, float>();

	public static bool SoloTest => false;

	[Networked]
	public byte Phase { get; set; }

	[Networked]
	public float VoteEnds { get; set; }

	[Networked]
	[Capacity(24)]
	public NetworkDictionary<PlayerRef, byte> Votes => default;

	[Networked]
	public byte Map { get; set; }

	[Networked]
	public byte Mode { get; set; }

	[Networked]
	public float ModeEnds { get; set; }

	[Networked]
	[Capacity(24)]
	public NetworkDictionary<PlayerRef, byte> ModeVotes => default;

	[Networked]
	public int Round { get; set; }

	[Networked]
	public float FightStarted { get; set; }

	[Networked]
	public float FightEnds { get; set; }

	[Networked]
	public float OverEnds { get; set; }

	[Networked]
	[Capacity(24)]
	public NetworkDictionary<PlayerRef, byte> Players => default;

	[Networked]
	[Capacity(24)]
	public NetworkDictionary<PlayerRef, byte> Knocks => default;

	[Networked]
	public PlayerRef Winner { get; set; }

	[Networked]
	public byte StartPlayers { get; set; }

	[Networked]
	public PlayerRef HotHolder { get; set; }

	[Networked]
	public PlayerRef LastBlown { get; set; }

	[Networked]
	public int HotTurn { get; set; }

	[Networked]
	public int BlownTurn { get; set; }

	[Networked]
	public float FuseEnds { get; set; }

	[Networked]
	public float NextHot { get; set; }

	[Networked]
	public float LastPass { get; set; }

	public static GillaPvpRound Current => rounds.Current;

	public bool Live
	{
		get
		{
			if (Object == null) return false;
			NetworkObject obj = Object;
			if (!obj.Runner) return false;
			return obj.Runner.Exists(obj);
		}
	}

	public float Now => Runner != null ? Runner.SimulationTime : 0f;

	public int Least => 2;

	public bool Enough => Runner != null && Runner.ActivePlayers.Count() >= Least;

	// Only with the solo test (off in the build).
	public bool Solo => false;

	// The round began with one player (a solo round: it doesn't end when one is left).
	public bool AloneRound => StartPlayers < 2;

	// Only one real player in the round.
	public bool JustYou => Players.Count(kv => !IsDummy(kv.Key)) < 2;

	public static int MapsHere
	{
		get
		{
			GillaPvpVote vote = GillaPvpVote.Instance;
			if (vote != null && vote.maps != null && vote.maps.Length != 0)
			{
				return Mathf.Min(vote.maps.Length, 8);
			}
			return 1;
		}
	}

	public int FightersHere => Players.Count(kv => InRoom(kv.Key));

	public float FightLength
	{
		get
		{
			if (Mode == 1) return 180f;
			return Mode == 2 ? 300f : 240f;
		}
	}

	public bool OutWhenOff => Mode == 0 || Mode == 2;

	public bool Hot => Live && Phase == 1 && Mode == 2;

	public bool FuseBurning => Hot && HotTurn > BlownTurn;

	public float FuseLeft
	{
		get
		{
			if (!FuseBurning) return 0f;
			float left = FuseEnds - Now;
			return left < 0f ? 0f : left;
		}
	}

	public float FuseLength => Mathf.Clamp01(FuseLeft / 30f);

	// The mode the fight will be: the mode vote's leader (the mode now on a tie), else the mode now.
	public byte NextMode
	{
		get
		{
			if (!Live || Phase != 3) return Mode;
			int most = 0;
			for (int i = 0; i < 3; i++)
			{
				most = Mathf.Max(most, ModeVotesFor(i));
			}
			if (most == 0) return 0;
			if (Mode < 3 && ModeVotesFor(Mode) == most) return Mode;
			for (int i = 0; i < 3; i++)
			{
				if (ModeVotesFor(i) == most) return (byte)i;
			}
			return 0;
		}
	}

	public static PlayerRef DummyRef(int i)
	{
		return PlayerRef.FromIndex(DummyBase + i);
	}

	public static bool IsDummy(PlayerRef p)
	{
		return p.AsIndex >= DummyBase && p.AsIndex < DummyBase + 7;
	}

	public static int DummyNumber(PlayerRef p)
	{
		return p.AsIndex - (DummyBase - 1);
	}

	public override void Spawned()
	{
		rounds.Add(this);
	}

	public override void Despawned(NetworkRunner runner, bool hasState)
	{
		rounds.Remove(this);
	}

	public bool InRoom(PlayerRef p)
	{
		if (IsDummy(p))
		{
			return Live && Players.ContainsKey(p);
		}
		if (Runner == null) return false;
		return Runner.ActivePlayers.Contains(p);
	}

	public bool IsIn(PlayerRef p)
	{
		if (!Live || Phase != 1) return false;
		byte part;
		return Players.TryGet(p, out part) && part == 1;
	}

	public bool IsOut(PlayerRef p)
	{
		if (!Live) return false;
		byte part;
		return Players.TryGet(p, out part) && part == 2;
	}

	public int KnocksOf(PlayerRef p)
	{
		if (!Live) return 0;
		byte knocks;
		return Knocks.TryGet(p, out knocks) ? knocks : 0;
	}

	public int VotesFor(int map)
	{
		return Votes.Count(kv => kv.Value == map && InRoom(kv.Key));
	}

	public int ModeVotesFor(int mode)
	{
		return ModeVotes.Count(kv => kv.Value == mode && InRoom(kv.Key));
	}

	// Whether the player's head is in the arena of the map being played (true with no vote board here).
	public static bool InArena(PlayerRef p)
	{
		GillaPvpVote vote = GillaPvpVote.Instance;
		if (vote == null) return true;
		Transform head = GillaPvpDummies.HeadOf(p);
		if (head == null) return false;
		return vote.InArena(head.position);
	}

	// Who's still in, in the room, in player order.
	public List<PlayerRef> Standing()
	{
		return Players.Where(kv => kv.Value == 1 && InRoom(kv.Key))
			.Select(kv => kv.Key)
			.OrderBy(p => p.RawEncoded)
			.ToList();
	}

	// The one player (in the room) with the most knocks; none on a tie or with no knocks.
	public PlayerRef MostKnocked()
	{
		List<PlayerRef> best = new List<PlayerRef>();
		int most = 0;
		foreach (KeyValuePair<PlayerRef, byte> kv in Knocks)
		{
			if (!InRoom(kv.Key) || kv.Value == 0) continue;
			if (most < kv.Value)
			{
				best.Clear();
				most = kv.Value;
			}
			if (most == kv.Value)
			{
				best.Add(kv.Key);
			}
		}
		if (best.Count == 1) return best[0];
		return PlayerRef.None;
	}

	[Rpc(RpcSources.All, RpcTargets.StateAuthority)]
	public void RPC_Vote(byte map, RpcInfo info = default(RpcInfo))
	{
		if (Phase != 0) return;
		if (map >= MapsHere) return;
		Votes.Set(info.Source, map);
	}

	[Rpc(RpcSources.All, RpcTargets.StateAuthority)]
	public void RPC_ModeVote(byte mode, RpcInfo info = default(RpcInfo))
	{
		if (mode > 2 || Phase != 3) return;
		ModeVotes.Set(info.Source, mode);
	}

	// The sender fell off the map, last hit by by (none: nobody).
	[Rpc(RpcSources.All, RpcTargets.StateAuthority)]
	public void RPC_Off(PlayerRef by, RpcInfo info = default(RpcInfo))
	{
		if (Phase != 1) return;
		Off(info.Source, by);
	}

	public void DummyOff(PlayerRef who, PlayerRef by)
	{
		if (!Live || Object == null || !Object.HasStateAuthority) return;
		if (Phase != 1) return;
		if (!IsDummy(who)) return;
		Off(who, by);
	}

	public void DummyGone(PlayerRef who)
	{
		if (!Live || Object == null || !Object.HasStateAuthority) return;
		if (Phase != 1) return;
		if (!IsDummy(who)) return;
		Players.Remove(who);
	}

	private void Off(PlayerRef who, PlayerRef by)
	{
		byte part;
		if (!Players.TryGet(who, out part) || part != 1) return;
		float at;
		if (offAt.TryGetValue(who, out at) && Now - at < 2f) return;
		offAt[who] = Now;
		// a knock to whoever hit them (yourself only counts in a solo round)
		bool self = by == who && StartPlayers > 1;
		if (!self && by != PlayerRef.None && Players.ContainsKey(by) && InRoom(by))
		{
			int knocks = KnocksOf(by) + 1;
			Knocks.Set(by, (byte)(knocks >= 255 ? 255 : knocks));
		}
		if (OutWhenOff || StartPlayers <= 1)
		{
			Players.Set(who, 2);
		}
		if (HotHolder == who)
		{
			HotHolder = PlayerRef.None;
		}
	}

	// Someone claims the hot barrel (who: the one it goes to). Sent by the one taking it or the one passing it.
	[Rpc(RpcSources.All, RpcTargets.StateAuthority)]
	public void RPC_Hot(PlayerRef who, RpcInfo info = default(RpcInfo))
	{
		if (!FuseBurning) return;
		if (who == PlayerRef.None) return;
		if (HotHolder == who) return;
		if (Now - LastPass < 2f) return;
		// a dummy's barrel is passed by this copy (the state authority) itself
		bool byUs = false;
		if (IsDummy(who) || IsDummy(HotHolder))
		{
			byUs = info.Source == Runner.LocalPlayer;
		}
		if (info.Source != who && info.Source != HotHolder && !byUs) return;
		if (!IsIn(who) || !InRoom(who) || !InArena(who)) return;
		Transform to = GillaPvpDummies.HeadOf(who);
		Transform from = GillaPvpDummies.HeadOf(HotHolder);
		if (to != null && from != null && (to.position - from.position).sqrMagnitude > 36f) return;
		HotHolder = who;
		LastPass = Now;
	}

	// A new hot barrel: a fuse of 15 to 30 s, on someone picked at random.
	public void StartHot()
	{
		if (Object == null || !Object.HasStateAuthority) return;
		if (!Hot || FuseBurning) return;
		HotTurn = HotTurn + 1;
		HotHolder = PlayerRef.None;
		FuseEnds = Now + Random.Range(15f, 30f);
		HotFor();
	}

	private bool CanHave(PlayerRef p)
	{
		if (p == PlayerRef.None) return false;
		if (!IsIn(p) || !InRoom(p)) return false;
		return InArena(p);
	}

	// Who has the hot barrel; when they can't have it (gone, out, out of the arena) it goes to someone
	// standing in the arena, at random, with at least 6 s of fuse left.
	public PlayerRef HotFor()
	{
		if (Object == null || !Object.HasStateAuthority || !FuseBurning) return PlayerRef.None;
		if (CanHave(HotHolder)) return HotHolder;
		HotHolder = PlayerRef.None;
		List<PlayerRef> standing = Standing();
		standing.RemoveAll(p => !InArena(p));
		if (standing.Count == 0) return PlayerRef.None;
		HotHolder = standing[Random.Range(0, standing.Count)];
		LastPass = Now;
		FuseEnds = Mathf.Max(FuseEnds, Now + 6f);
		return HotHolder;
	}

	// The fuse ran out: whoever has it is out, and the next one comes in 3 s.
	private void HotTick()
	{
		HotFor();
		if (HotTurn <= BlownTurn) return;
		if (Now < FuseEnds) return;
		BlownTurn = HotTurn;
		LastBlown = HotHolder;
		if (HotHolder != PlayerRef.None)
		{
			Players.Set(HotHolder, 2);
		}
		HotHolder = PlayerRef.None;
		NextHot = Now + 3f;
	}

	// In modes where off means out, someone still in but out of the arena for a second is out (one a tick).
	private void OutIfAway()
	{
		if (!OutWhenOff) return;
		if (Now - FightStarted < 3f) return;
		PlayerRef gone = PlayerRef.None;
		foreach (KeyValuePair<PlayerRef, byte> kv in Players)
		{
			PlayerRef p = kv.Key;
			if (kv.Value != 1 || IsDummy(p) || !InRoom(p) || InArena(p))
			{
				awayFrom.Remove(p);
				continue;
			}
			float since;
			if (awayFrom.TryGetValue(p, out since))
			{
				if (Now - since >= 1f) gone = p;
			}
			else
			{
				awayFrom[p] = Now;
			}
		}
		if (gone == PlayerRef.None) return;
		awayFrom.Remove(gone);
		Debug.Log(string.Format("[GillaPvpRound] player {0} is in the round but not in the arena: out", gone.PlayerId));
		Off(gone, PlayerRef.None);
	}

	private void ClearHot()
	{
		HotHolder = PlayerRef.None;
		LastBlown = PlayerRef.None;
		HotTurn = 0;
		BlownTurn = 0;
		FuseEnds = 0f;
		LastPass = 0f;
	}

	public override void FixedUpdateNetwork()
	{
		if (Object == null || !Object.HasStateAuthority) return;
		switch (Phase)
		{
			case 0:
				// the map vote: 20 s from the first vote
				if (!Enough)
				{
					VoteEnds = 0f;
					return;
				}
				if (VoteEnds <= 0f)
				{
					if (Votes.Any(kv => InRoom(kv.Key)))
					{
						VoteEnds = Now + 20f;
					}
					return;
				}
				if (Now >= VoteEnds)
				{
					MapChosen();
				}
				return;

			case 1:
			{
				OutIfAway();
				if (Mode == 1)
				{
					// knocks: the time runs out (or players leave), the most knocks wins
					if (StartPlayers <= 1 && Standing().Count == 0)
					{
						End(PlayerRef.None);
						return;
					}
					if (Now >= FightEnds || FightersHere < Mathf.Min(StartPlayers, 2))
					{
						End(MostKnocked());
					}
					return;
				}
				if (Mode == 2)
				{
					HotTick();
				}
				// last one standing
				List<PlayerRef> standing = Standing();
				if (standing.Count <= (StartPlayers > 1 ? 1 : 0))
				{
					End(standing.Count == 1 ? standing[0] : PlayerRef.None);
					return;
				}
				if (OnlyDummies(standing))
				{
					End(PlayerRef.None);
					return;
				}
				if (Now >= FightEnds)
				{
					End(StartPlayers < 2 ? standing[0] : PlayerRef.None);
				}
				return;
			}

			case 2:
				if (Now < OverEnds) return;
				Phase = 0;
				Players.Clear();
				Knocks.Clear();
				Votes.Clear();
				ModeVotes.Clear();
				VoteEnds = 0f;
				Winner = PlayerRef.None;
				offAt.Clear();
				awayFrom.Clear();
				ClearHot();
				return;

			case 3:
				// the mode vote: 10 s, or once everyone's voted (after 2.5 s)
				if (!Enough)
				{
					Phase = 0;
					ModeVotes.Clear();
					ModeEnds = 0f;
					return;
				}
				if (Now >= ModeEnds)
				{
					Begin();
					return;
				}
				if (Now < ModeEnds - 10f + 2.5f) return;
				if (Runner.ActivePlayers.All(p => ModeVotes.ContainsKey(p)))
				{
					Begin();
				}
				return;
		}
	}

	private static bool OnlyDummies(List<PlayerRef> left)
	{
		foreach (PlayerRef p in left)
		{
			if (!IsDummy(p)) return false;
		}
		return true;
	}

	// The vote's over: the map with the most votes (at random on a tie), then the mode vote.
	private void MapChosen()
	{
		int maps = MapsHere;
		int[] counts = new int[maps];
		foreach (KeyValuePair<PlayerRef, byte> kv in Votes)
		{
			if (kv.Value < maps && InRoom(kv.Key))
			{
				counts[kv.Value]++;
			}
		}
		Votes.Clear();
		VoteEnds = 0f;
		int most = counts.Max();
		List<int> top = Enumerable.Range(0, maps).Where(i => counts[i] == most).ToList();
		Map = (byte)top[Random.Range(0, top.Count)];
		ModeVotes.Clear();
		ModeEnds = Now + 10f;
		Phase = 3;
	}

	// The fight begins with everyone in the room (24 at most).
	private void Begin()
	{
		List<PlayerRef> here = Runner.ActivePlayers.OrderBy(p => p.RawEncoded).ToList();
		Mode = NextMode;
		ModeVotes.Clear();
		ModeEnds = 0f;
		if (here.Count < Least)
		{
			Phase = 0;
			return;
		}
		Players.Clear();
		Knocks.Clear();
		offAt.Clear();
		awayFrom.Clear();
		foreach (PlayerRef p in here.Take(24))
		{
			Players.Set(p, 1);
		}
		StartPlayers = (byte)Mathf.Min(here.Count, 24);
		Winner = PlayerRef.None;
		FightStarted = Now;
		FightEnds = Now + FightLength;
		ClearHot();
		NextHot = Now + 4f;
		Round = Round + 1;
		Phase = 1;
	}

	private void End(PlayerRef winner)
	{
		Winner = winner;
		OverEnds = Now + 7f;
		Phase = 2;
	}

}
