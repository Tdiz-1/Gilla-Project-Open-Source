// ORIGINAL PROJECT ATTRIBUTION
// Project made by Tdiz (https://github.com/Tdiz-1). This notice must not be removed.
// Please preserve the original developer credits and attribution.
// This project contains substantial restoration, development,
// optimization, and implementation work by the credited developer.
// Future modifications and contributions should retain existing
// attribution and acknowledge the original work.

// Rebuilt from the decompiled build (IL2CPP, cpp2il ISIL) -- not the original source.
// NetworkApe part: members the project's other scripts still call that the shipped build's NetworkApe does
// NOT have. They come from the project's earlier reconstruction and are kept, unchanged in behaviour, only so
// those callers keep working until they are rebuilt from the build too. Each is marked
// RECOVERY: kept for project callers (not in build). Delete them when nothing calls them.
using System.Collections.Generic;
using Fusion;
using UnityEngine;

public partial class NetworkApe
{
	// RECOVERY: kept for project callers (not in build): the old "is this ape live" test the kept members use.
	private bool CompatLive
	{
		get { return Object != null && Object.IsValid; }
	}

	// RECOVERY: kept for project callers (not in build): GillaDoor.Arms, GillaPull, MonsterPlayer pass an int.
	public bool IsTorn(int part)
	{
		return IsTorn((ApePart)part);
	}

	// RECOVERY: kept for project callers (not in build): GillaBlast passes the section as a byte.
	public static void WoundYou(byte s, Vector3 point)
	{
		WoundYou((GoreSection)s, point);
	}

	// RECOVERY: kept for project callers (not in build): how a pick's stab went (RPC_PickStab's how).
	internal const byte PickIn = 0;
	internal const byte PickThrough = 1;
	internal const byte PickTorn = 2;

	// ---- monster kills for the board (GillaMonsterKills / GillaLeaderboard): not in build ----
	// RECOVERY: kept for project callers (not in build)
	private const float KilledWithin = 5f;
	private const float MonsterGrace = 5f;

	[Networked] private int DummyKills { get; set; }
	[Networked] private int PlayerKills { get; set; }

	private PlayerRef harmedBy = PlayerRef.None;
	private float harmedAt = -100f;
	private float monsterAt = -100f;

	// RECOVERY: kept for project callers (not in build)
	public int DummiesKilled
	{
		get { return CompatLive ? DummyKills : 0; }
	}

	// RECOVERY: kept for project callers (not in build)
	public int PlayersKilled
	{
		get { return CompatLive ? PlayerKills : 0; }
	}

	// RECOVERY: kept for project callers (not in build): the owner's counts, called from CopyLocalRig.
	private void SendKills()
	{
		bool hide = GillaAnonymous.On;
		DummyKills = hide ? 0 : GillaMonsterKills.Dummies;
		PlayerKills = hide ? 0 : GillaMonsterKills.Players;
		if (MonsterPlayer.IsMonster)
		{
			monsterAt = Time.time;
		}
		if (!Holder.IsNone)
		{
			NoteHarm(Holder);
		}
	}

	// RECOVERY: kept for project callers (not in build)
	private void NoteHarm(PlayerRef from)
	{
		if (!CompatLive || from.IsNone || !Object.HasStateAuthority || from == Object.StateAuthority)
		{
			return;
		}
		harmedBy = from;
		harmedAt = Time.time;
	}

	// RECOVERY: kept for project callers (not in build): GillaMonsterKills, on KillCam.Dying.
	internal void TellKiller()
	{
		if (!CompatLive || !Object.HasStateAuthority)
		{
			return;
		}
		PlayerRef by = harmedBy;
		bool recent = Time.time - harmedAt <= KilledWithin;
		harmedBy = PlayerRef.None;
		harmedAt = -100f;
		KillCam cam = KillCam.Local;
		if (cam != null && cam.Killer != null)
		{
			return;
		}
		if (by.IsNone || !recent)
		{
			return;
		}
		NetworkApe killer = Find(by);
		if (killer == null || killer == this || !killer.CompatLive || !killer.IsMonster)
		{
			return;
		}
		killer.RPC_YouKilled();
	}

	// RECOVERY: kept for project callers (not in build)
	[Rpc(RpcSources.All, RpcTargets.StateAuthority)]
	public void RPC_YouKilled(RpcInfo info = default)
	{
		if (info.IsInvokeLocal || info.Source.IsNone)
		{
			return;
		}
		if (!CompatLive || !Object.HasStateAuthority)
		{
			return;
		}
		if (!MonsterPlayer.IsMonster && Time.time - monsterAt > MonsterGrace)
		{
			return;
		}
		NetworkApe victim = Find(info.Source);
		if (victim == null || victim == this)
		{
			return;
		}
		GillaMonsterKills.KilledPlayer();
	}

	// ---- VIP for the server panel (GillaServerPanel): not in build ----
	[Networked] private NetworkBool VipOwned { get; set; }

	// RECOVERY: kept for project callers (not in build)
	public bool SaysVip
	{
		get { return CompatLive && (bool)VipOwned; }
	}

	// RECOVERY: kept for project callers (not in build)
	public void ShowVip(bool vip)
	{
		if (!CompatLive || !Object.HasStateAuthority) return;
		if ((bool)VipOwned != vip) VipOwned = vip;
	}

	// ---- party messages (GillaParty): not in build (the build's parties use RPC_GroupGo) ----
	// RECOVERY: kept for project callers (not in build)
	[Rpc(RpcSources.StateAuthority, RpcTargets.All)]
	public void RPC_Party([RpcTarget] PlayerRef target, byte kind, string a, string b, int n, RpcInfo info = default)
	{
		if (Object == null) return;
		if ((a != null && a.Length > 256) || (b != null && b.Length > 256)) return;
		GillaParty.Got(this, kind, a ?? "", b ?? "", n);
	}

}
