// ORIGINAL PROJECT ATTRIBUTION
// Project made by Tdiz (https://github.com/Tdiz-1). This notice must not be removed.
// Please preserve the original developer credits and attribution.
// This project contains substantial restoration, development,
// optimization, and implementation work by the credited developer.
// Future modifications and contributions should retain existing
// attribution and acknowledge the original work.

// Rebuilt from the decompiled build (IL2CPP, cpp2il ISIL) -- not the original source.
// NetworkApe part: who may hurt whom (the room's rules), invisibility, owner/moderation, monster ask, sandbox, grab.
// OPEN SOURCE: the build's anti-cheat here (peer passes, rate budgets, reach and jump checks, the owner-menu
// watch) is gone; what's left are the room's rules and plain safety (live objects, finite numbers).
using System;
using System.Collections;
using System.Collections.Generic;
using Fusion;
using Photon.Voice.Fusion;
using UnityEngine;

public partial class NetworkApe
{
	// ---- this part's constants (build values) ----
	private const string GuardModMenu = "ModMenu";
	private const string GuardModerator = "Moderator";
	private const float GuardHeldFor = 4f;          // Holds: a holder that let go this long ago still counts
	private const float GuardGroupEvery = 5f;       // RPC_GroupGo: one room switch at a time
	private const int GuardMostPlaces = 4;          // AskPlaces / PlacesAsked

	// In the editor everyone is trusted while ownership can't be checked.
	private static bool TrustsEveryone => Application.isEditor;

	// Someone else's ape is hidden when it says so and its owner has the menu (proven by the server).
	public bool Unseen
	{
		get
		{
			if (IsLocal) return false;
			if (!GuardLive(this)) return false;
			if (!Invisible) return false;
			return OwnerProven(this);
		}
	}

	public bool SaysInvisible => Invisible;

	public bool SaysFreeze => FreezesMonsters;

	public int TitleSaid => Title & 255;

	// Whether some other (owner-menu) ape is freezing the monsters; worked out once a frame.
	public static bool OthersFreezeMonsters
	{
		get
		{
			if (freezeFrame != Time.frameCount)
			{
				freezeFrame = Time.frameCount;
				othersFreeze = false;
				if (All != null)
				{
					foreach (NetworkApe a in All)
					{
						if (a == null || a.IsLocal) continue;
						if (!GuardLive(a)) continue;
						if (!a.FreezesMonsters) continue;
						if (!a.BaseHarm(a)) continue;
						othersFreeze = true;
						break;
					}
				}
			}
			return othersFreeze;
		}
	}

	// Whether the server says this ape's account has the owner menu. Null while that isn't known (it's asked).
	public bool? OwnerOnServer
	{
		get
		{
			if (!GuardChecking()) return TrustsEveryone ? true : (bool?)null;
			if (!AccountBound) return null;
			string account = AccountId;
			if (GuardKnown(account) != null) return GuardOwnedHas(account, GuardModMenu);
			GuardOwnedHas(account, GuardModMenu);   // asks for it
			return null;
		}
	}

	// Whether this ape may show its own name (owner, else a moderator).
	public bool? OwnNameOnServer
	{
		get
		{
			bool? owner = OwnerOnServer;
			bool moderator = false;
			if (owner.HasValue && !owner.Value) moderator = GuardOwnedHas(AccountId, GuardModerator);
			return OwnNameFrom(owner, moderator);
		}
	}

	// How many places this ape's owner asked to hold (0..4); none from an extra ape.
	public int PlacesAsked
	{
		get
		{
			if (!GuardLive(this)) return 0;
			if (extra) return 0;
			int n = PlacesHeld;
			if (n == 0) return 0;
			return Math.Min(n, GuardMostPlaces);
		}
	}

	// ISIL line 6673
	public static bool Sane(Vector3 v)
	{
		return GuardFinite(v);
	}

	// ISIL line 6703
	public static bool Sane(Quaternion q)
	{
		return Real(q);
	}

	// ISIL line 6720
	public static bool SaneWound(byte section, Vector3 point)
	{
		return OnBody(section, point);
	}

	// Whether a hit from that player may hurt this ape: allowed by the room.
	// OPEN SOURCE: the build also refused hits from too far away (a reach check against cheaters); gone.
	private bool Harms(PlayerRef from)
	{
		NetworkApe by = Other(from);
		if (by == null) return false;
		if (!InGameMode) return BaseHarm(by);
		NetworkBootstrap boot = NetworkBootstrap.Instance;
		// RECOVERY: unsure — the build reads Instance.Kind without a null check; no bootstrap reads as "not sandbox".
		if (boot != null && boot.Kind == NetworkBootstrap.Lobby.Sandbox)
		{
			if (!by.IsMonster) return false;
			if (by.head == null) return false;
			return GillaSandbox.Crossed(this, 0.75f);
		}
		if (OwnerProven(by)) return true;
		if (boot == null || boot.Kind != NetworkBootstrap.Lobby.Monster) return false;
		GillaModeRound round = GillaModeRound.Current;
		if (round == null) return false;
		return round.Hunting(from);
	}

	// Outside a game mode only the owner menu hurts (everyone in the editor while ownership can't be checked).
	// ISIL line 6862
	private bool BaseHarm(NetworkApe by)
	{
		if (by == null) return false;
		if (!GuardChecking()) return TrustsEveryone;
		if (!by.AccountBound) return false;
		return GuardOwnedHas(by.AccountId, GuardModMenu);
	}

	// ISIL line 6942
	private static bool OwnerProven(NetworkApe by)
	{
		if (by == null) return false;
		if (!GuardChecking()) return false;
		if (!by.AccountBound) return false;
		return GuardOwnedHas(by.AccountId, GuardModMenu);
	}

	// The owner menu's "invisible": said on your own ape for the others.
	// ISIL line 6995
	public static void SetInvisible(bool on)
	{
		InvisibleHere = on;
		NetworkApe local = Local;
		if (local != null && GuardLive(local) && local.Object.HasStateAuthority) local.Invisible = on;
	}

	// Hides (or shows again) this ape's own renderers.
	// ISIL line 7144
	private void ShowUnseen(bool unseen)
	{
		HashSet<Renderer> off = unseenOff;
		if (unseen)
		{
			List<Renderer> found = unseenFound;
			GetComponentsInChildren<Renderer>(true, found);
			foreach (Renderer r in found)
			{
				if (r == null) continue;
				if (r.forceRenderingOff) continue;
				if (r.GetComponentInParent<NetworkObject>(true) != Object) continue;
				r.forceRenderingOff = true;
				off.Add(r);
			}
			return;
		}
		if (off.Count == 0) return;
		foreach (Renderer r in off)
		{
			if (r != null) r.forceRenderingOff = false;
		}
		off.Clear();
	}

	// The owner menu's "freeze them": said on your own ape for the others.
	// ISIL line 7282
	public static void FreezeMonsters(bool on)
	{
		NetworkApe local = Local;
		if (local != null && GuardLive(local) && local.Object.HasStateAuthority) local.FreezesMonsters = on;
	}

	// ISIL line 7577
	public static bool? OwnNameFrom(bool? owner, bool moderator)
	{
		if (owner.HasValue && !owner.Value) return moderator;
		return owner;
	}

	// ISIL line 7600
	public static bool? OwnerSays(PlayerRef player)
	{
		if (!GuardChecking()) return TrustsEveryone ? true : (bool?)null;
		NetworkApe a = Find(player);
		return a != null ? a.OwnerOnServer : null;
	}

	// A player asks the master for a monster: only the master spawns it, where it's sane.
	// ISIL line 7662
	[Rpc(RpcSources.StateAuthority, RpcTargets.All)]
	public void RPC_AskMonster(byte monster, Vector3 feet, Quaternion facing, RpcInfo info = default)
	{
		if (info.IsInvokeLocal) return;
		if (Runner == null || !Runner.IsSharedModeMasterClient) return;
		if (!GuardFinite(feet)) return;
		if (!Real(facing)) facing = Quaternion.identity;
		MonsterNet.SpawnFor(Runner, info.Source, monster, feet, facing);
	}

	// ISIL line 7850
	public void SandboxUse(byte what)
	{
		if (!GuardLive(this)) return;
		if (!Object.HasStateAuthority) return;
		RPC_SandboxUse(what);
	}

	// ISIL line 7888
	[Rpc(RpcSources.StateAuthority, RpcTargets.All)]
	private void RPC_SandboxUse(byte what, RpcInfo info = default)
	{
		if (!info.IsInvokeLocal)
		{
			if (!GillaSandbox.InSandboxRoom) return;
			if (!FromOwner(info)) return;
		}
		GillaSandbox.Used(what, this);
	}

	// ISIL line 8051
	public void SandboxSay(byte code, int id, Vector3 at)
	{
		if (!GuardLive(this)) return;
		if (!Object.HasStateAuthority) return;
		RPC_SandboxSay(code, id, at);
	}

	// A sandbox crush on this ape, said by whoever saw it: only a sane one, on a body part, not on a monster.
	// ISIL line 8089
	public void SandboxCrushed(byte section, Vector3 point, Vector3 way)
	{
		if (!GuardLive(this)) return;
		if (section > 3 || IsMonster) return;
		if (!OnBody(section, point)) return;
		if (!GuardFinite(way)) return;
		if (way.sqrMagnitude < 0.5f) return;
		// RECOVERY: unsure — the BL here is mislabelled in the dump (as Transform.get_up); read as way.normalized.
		Crushed((GoreSection)section, point, way.normalized);
	}

	// ISIL line 8131
	[Rpc(RpcSources.StateAuthority, RpcTargets.All)]
	private void RPC_SandboxSay(byte code, int id, Vector3 at, RpcInfo info = default)
	{
		NetworkApe by = null;
		if (!info.IsInvokeLocal)
		{
			if (!GillaSandbox.InSandboxRoom) return;
			if (!FromOwner(info, at)) return;
			by = this;
		}
		GillaSandboxMachine.Heard(code, id, at, by);
	}

	// That (other) player's ape, when it's here (null for none, or this ape's own player).
	private NetworkApe Other(PlayerRef from)
	{
		if (!GuardLive(this)) return null;
		if (from == PlayerRef.None) return null;
		if (ownerRef == from) return null;
		return Find(from);
	}

	// Whether that player holds this ape (or just did): not while players are safe, unless it's in the PvP part.
	// ISIL line 8364
	private bool Holds(PlayerRef from)
	{
		if (!GuardLive(this)) return false;
		if (from == PlayerRef.None) return false;
		if (ownerRef == from) return false;
		if (GillaSandbox.PlayersSafe && !(head != null && GillaSandbox.InPvp(head.position, 1f))) return false;
		if (Holder == from || (lastHolder == from && Time.time - lastHeldAt < GuardHeldFor))
		{
			return Find(from) != null;
		}
		return false;
	}

	// ISIL line 8409
	private void NoteHolder()
	{
		if (!GuardLive(this)) return;
		if (Holder == PlayerRef.None) return;
		lastHolder = Holder;
		lastHeldAt = Time.time;
	}

	// Whether a call on this ape counts: not on an extra (second) ape, and the ape still live.
	// OPEN SOURCE: the build also checked the sender was the ape's own player, within a rate budget; gone.
	private bool FromOwner(RpcInfo info)
	{
		if (extra) return false;
		return GuardLive(this);
	}

	// ISIL line 8814
	private bool FromOwner(RpcInfo info, Vector3 a)
	{
		if (!GuardFinite(a)) return false;
		return FromOwner(info);
	}

	// ISIL line 8846
	private bool FromOwner(RpcInfo info, Vector3 a, Vector3 b)
	{
		if (!GuardFinite(a) || !GuardFinite(b)) return false;
		return FromOwner(info);
	}

	// A moderator changed something about you: look at your moderation, friends and party now.
	// ISIL line 8895
	[Rpc(RpcSources.All, RpcTargets.StateAuthority)]
	public void RPC_Moderated(RpcInfo info = default)
	{
		// RECOVERY: unsure — build calls GillaModeration.GrowBorder (zeroes the instance's two next-check times);
		// the project's nearest is CheckNow.
		GillaModeration.CheckNow();
		GillaFriends.Refresh();
		GillaParty.Refresh();
	}

	// Someone in your group says go to a room: only from a player whose ape is here, and if the join allows it.
	// ISIL line 9060
	[Rpc(RpcSources.All, RpcTargets.StateAuthority)]
	public void RPC_GroupGo(byte kind, NetworkString<_16> code, RpcInfo info = default)
	{
		if (Time.unscaledTime - groupAt < GuardGroupEvery) return;
		NetworkApe by = Find(info.Source);
		if (by == null) return;
		if (by == this) return;
		if (by.head == null) return;
		if (!GillaGroupJoin.MayGo(by.head.position, kind, code.Value)) return;
		groupAt = Time.unscaledTime;
		GillaGroupJoin.Go((NetworkBootstrap.Lobby)kind, code.Value, by.PlayerName, true);
	}

	// ISIL line 9277
	public void AskPlaces(int places)
	{
		if (!GuardLive(this)) return;
		if (!Object.HasStateAuthority) return;
		int n = Mathf.Clamp(places, 0, GuardMostPlaces);
		if (n == PlacesHeld) return;
		PlacesHeld = (byte)n;
	}

	// The owner's ban hammer hit you: noted for your moderation (only from an ape whose account may hold it).
	// ISIL line 9357
	[Rpc(RpcSources.All, RpcTargets.StateAuthority)]
	public void RPC_Hammered(RpcInfo info = default)
	{
		// Build: GillaBanHammer.RollHalo(source) = Find(source), then whether that ape's account may hold the hammer.
		if (!GillaBanHammer.RollHalo(info.Source)) return;
		GuardNoteHammered();
	}

	// Someone picked this ape up: allowed by the room, and when the kill camera takes it. Otherwise they're
	// told it wasn't taken.
	// ISIL line 9492
	[Rpc(RpcSources.All, RpcTargets.StateAuthority)]
	public void RPC_Grab(PlayerRef holder, NetworkBool rightHand, Vector3 eyesFromHand, float seen, RpcInfo info = default)
	{
		if (!GuardFinite(eyesFromHand)) return;
		if (!Harms(holder))
		{
			NotTaken(Find(holder), seen);
			return;
		}
		NetworkApe by = Find(holder);
		if (by == null) return;
		KillCam cam = KillCam.Local;
		if (cam == null || MonsterPlayer.IsMonster || GillaMapVote.OutOfHunt)
		{
			NotTaken(by, seen);
			return;
		}
		// RECOVERY: unsure — BL 0x314F0DC(eyesFromHand, 2.5) unnamed in the dump; read as Vector3.ClampMagnitude.
		Vector3 eyes = Vector3.ClampMagnitude(eyesFromHand, 2.5f);
		Transform hand = by.HandOf(rightHand);
		if (!cam.BeginHeld(hand, by.head, new Vector3?(eyes)))
		{
			NotTaken(by, seen);
			return;
		}
		Holder = holder;
		HolderRight = rightHand;
		HolderEyes = eyes;
		HolderBlade = 0;
		HolderBlade2 = 0;
		HolderHook = 0;
		NoteHolder();
	}

	// ---- private helpers of this part ----

	// The build's live check: Object, its runner, and the runner still has it.
	private static bool GuardLive(NetworkApe a)
	{
		if (a == null) return false;
		NetworkObject o = a.Object;
		if (o == null) return false;
		if (!o.Runner) return false;
		return o.Runner.Exists(o);
	}

	private static bool GuardFinite(Vector3 v)
	{
		return float.IsFinite(v.x) && float.IsFinite(v.y) && float.IsFinite(v.z);
	}

	// GillaOwned.Checking().GetValueOrDefault()
	private static bool GuardChecking()
	{
		Func<bool?> checking = GillaOwned.Checking;
		return checking != null && checking().GetValueOrDefault();
	}

	private static HashSet<string> GuardKnown(string account)
	{
		if (string.IsNullOrEmpty(account)) return null;
		return GillaOwned.Known(account);
	}

	// Stand-in for the build's GillaOwned.FadeRing(account, item): whether the account's published list has
	// that item (asked for when it isn't known yet).
	private static bool GuardOwnedHas(string account, string item)
	{
		if (string.IsNullOrEmpty(account)) return false;
		HashSet<string> known = GillaOwned.Known(account);
		if (known == null)
		{
			GillaOwned.Look(account);
			return false;
		}
		return known.Contains(item);
	}

	// Stand-in for the build's GillaModeration.NoteElbow (not in the project): it stamps one static time
	// (Time.unscaledTime) in GillaModeration; kept here until GillaModeration has it.
	private static float guardHammeredAt = -999f;

	private static void GuardNoteHammered()
	{
		guardHammeredAt = Time.unscaledTime;
		Debug.Log("[NetworkApe] the ban hammer hit you at " + guardHammeredAt);
	}
}
