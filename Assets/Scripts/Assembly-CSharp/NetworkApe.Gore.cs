// ORIGINAL PROJECT ATTRIBUTION
// Project made by Tdiz (https://github.com/Tdiz-1). This notice must not be removed.
// Please preserve the original developer credits and attribution.
// This project contains substantial restoration, development,
// optimization, and implementation work by the credited developer.
// Future modifications and contributions should retain existing
// attribution and acknowledge the original work.

// Rebuilt from the decompiled build (IL2CPP, cpp2il ISIL) -- not the original source.
// NetworkApe part: crushes, punches, shoves, stabs, picks, bursts, wounds, splashes.
using System;
using System.Collections;
using System.Collections.Generic;
using Fusion;
using Photon.Voice.Fusion;
using UnityEngine;

public partial class NetworkApe
{
	// Most wounds / splashes kept in the networked arrays.
	private const int GoreMaxWounds = 24;
	private const int GoreMaxSplashes = 16;

	// Gore assets, loaded once by name.
	private static GillaGoreAssets Gore
	{
		get
		{
			if (gore != null)
			{
				return gore;
			}
			gore = GillaContent.ScaleFogGroup<GillaGoreAssets>("GillaGore");
			return gore;
		}
	}

	// This ape's object is ours to change.
	private bool GoreHasAuthority => Object != null && Object.HasStateAuthority;

	// The ape's object is still spawned in a running session.
	private static bool GoreLive(NetworkApe a)
	{
		if (a == null || a.Object == null) return false;
		NetworkRunner runner = a.Object.Runner;
		return runner && runner.Exists(a.Object);
	}

	// Build: GillaOwned.beamFrame (Func<bool?>) -> project's GillaOwned.Checking.
	// RECOVERY: unsure — beamFrame is mapped to Checking by its type and use; only HasValue is read.
	private static bool GoreOwnedKnown()
	{
		Func<bool?> check = GillaOwned.Checking;
		return check != null && check().HasValue;
	}

	// Someone crushed one body part of this ape.
	[Rpc(RpcSources.All, RpcTargets.All)]
	public void RPC_Crushed(byte section, Vector3 point, Vector3 way, RpcInfo info = default)
	{
		if (section > 3) return;
		if (!OnBody(section, point)) return;
		if (!Real(point) || !Real(way) || way.sqrMagnitude < 0.5f) return;
		if (!Harms(info.Source)) return;
		if (!KillMove(info.Source, "Crush")) return;
		Crushed((GoreSection)section, point, way.normalized);
	}

	// Crush one part: on our own copies we die after the gore; on others we show it.
	private void Crushed(GoreSection section, Vector3 point, Vector3 way)
	{
		if (GoreHasAuthority)
		{
			Vector3? landed = null;
			NetworkBootstrap rig = NetworkBootstrap.Instance;
			DismemberGroup group = rig != null ? rig.tearing : null;
			if (group != null && group.copies != null)
			{
				foreach (Dismemberment copy in group.copies)
				{
					GoreOn(copy, own =>
					{
						Vector3 l = own.Crush(section, point, way);
						if (!landed.HasValue)
						{
							landed = own.World(CrushHammer.BoneOf(section), l);
						}
					});
				}
			}
			if (landed.HasValue)
			{
				CrushHammer.Crunch(landed.Value);
			}
			if (KillCam.Local != null && !MonsterPlayer.IsMonster)
			{
				GillaWounds.ThenAll(() =>
				{
					if (KillCam.Local != null)
					{
						KillCam.Local.Die(false);
					}
				});
			}
			return;
		}
		if (tearing == null) return;
		if (IsMonster) return;
		GoreOn(tearing, w => CrushHammer.Crunch(w.World(CrushHammer.BoneOf(section), w.Crush(section, point, way))));
		GillaWounds.ThenAll(() =>
		{
			if (this && Object && Object.Runner && Runner.Exists(Object))
			{
				DeadHere(Vector3.zero);
			}
		});
	}

	// The monster crushed a part of a corpse.
	[Rpc(RpcSources.StateAuthority, RpcTargets.All)]
	public void RPC_CrushCorpse(int corpse, byte section, Vector3 point, Vector3 way, RpcInfo info = default)
	{
		if (section > 3) return;
		if (!IsMonster) return;
		if (!OnBody(section, point)) return;
		if (!FromOwner(info, point, way)) return;
		if (way.sqrMagnitude < 0.5f) return;
		if (!MayHandleBody()) return;
		GillaCorpse.Crush(corpse, (GoreSection)section, point, way.normalized);
	}

	// Tear one part off this ape here; a dropped part falls instead of flying.
	private void TearHere(ApePart part, bool dropped = false)
	{
		if (tearing == null || tearing.IsTorn(part)) return;
		tornHere = (byte)(tornHere | (1 << (int)part));
		tornHereAt = Time.time;
		bool keep = tearing.spawnPieces;
		tearing.spawnPieces = keep && !GillaCorpse.HasPart(owner, part);
		if (!dropped)
		{
			tearing.Tear(part, Fling(part));
		}
		else
		{
			BiteRipSound(head != null ? head.position : transform.position);
			tearing.Tear(part, Dropped, 1.5f);
		}
		tearing.spawnPieces = keep;
	}

	// Someone punched this ape.
	[Rpc(RpcSources.All, RpcTargets.All)]
	public void RPC_Punch(byte section, Vector3 point, RpcInfo info = default)
	{
		if (!OnBody(section, point)) return;
		if (!Holds(info.Source) && !Harms(info.Source)) return;
		if (NoPunchesFrom(info.Source)) return;
		// Held by someone else: only the holder may punch, except in the monster lobby.
		if (!Holds(info.Source) && Holder != PlayerRef.None && !InMonsterLobby) return;
		PunchLanded(section, point);
	}

	// The shover may shove: owns the punch or mod menu (or nobody is checked).
	private static bool Shoves(NetworkApe by)
	{
		if (by == null) return false;
		if (!GoreOwnedKnown()) return TrustsEveryone;
		if (!by.AccountBound) return false;
		if (GillaOwned.HasItem(by.AccountId, "PunchMenu")) return true;
		return GillaOwned.HasItem(by.AccountId, "ModMenu");
	}

	// With punches off, only the monster may punch.
	private bool NoPunchesFrom(PlayerRef from)
	{
		if (!NoPunches) return false;
		NetworkApe by = Find(from);
		if (by == null) return true;
		return !by.IsMonster;
	}

	// A punch that knocks this ape down.
	[Rpc(RpcSources.All, RpcTargets.All)]
	public void RPC_PunchDown(byte section, Vector3 point, Vector3 going, RpcInfo info = default)
	{
		if (!OnBody(section, point)) return;
		if (!Real(going)) return;
		if (!Harms(info.Source)) return;
		if (NoPunchesFrom(info.Source)) return;
		going = Vector3.ClampMagnitude(going, 8f);
		if (GoreHasAuthority)
		{
			KillCam cam = KillCam.Local;
			if (cam != null)
			{
				cam.KnockDown(going, -1f);
			}
		}
		else
		{
			if (limp != null)
			{
				limp.Begin(going);
			}
			if (drawn != null)
			{
				drawn.NotFalling();
			}
		}
		PunchLanded(section, point);
	}

	// Someone shoved this ape.
	[Rpc(RpcSources.All, RpcTargets.All)]
	public void RPC_Shove(Vector3 going, RpcInfo info = default)
	{
		if (MonsterPlayer.ApePunchesOffHere) return;
		if (!Real(going)) return;
		if (NoPunches) return;
		NetworkApe by = Other(info.Source);
		if (by == null) return;
		if (!Shoves(by)) return;
		if (ShoveInShop(by)) return;
		if (ShoveInSpawnRoom(by)) return;
		going = Vector3.ClampMagnitude(going, 8f);
		if (GoreHasAuthority)
		{
			KillCam cam = KillCam.Local;
			if (cam == null) return;
			if (cam.Knocked) return;
			if (!cam.KnockDown(going, cam.shoveDownSeconds)) return;
		}
		else
		{
			if (DownHere) return;
			knockedHereAt = Time.time;
			if (limp != null)
			{
				limp.Begin(going);
			}
			if (drawn != null)
			{
				drawn.NotFalling();
			}
		}
		GillaGoreAssets assets = Gore;
		if (assets == null) return;
		AudioClip[] clips = assets.punchSounds;
		if (clips == null || clips.Length == 0) return;
		if (head == null) return;
		Sfx.Play(clips, head.position + Vector3.down * 0.3f, 1f, 0.93f, 1.07f);
	}

	// No shoving in the shop, unless the shover has the mod menu.
	private bool ShoveInShop(NetworkApe by)
	{
		bool here = head != null && MonsterPlayer.InShop(head.position);
		bool there = by != null && by.head != null && MonsterPlayer.InShop(by.head.position);
		if (!here && !there) return false;
		if (by == null || !by.AccountBound) return true;
		if (!GoreOwnedKnown()) return true;
		return !GillaOwned.HasItem(by.AccountId, "ModMenu");
	}

	// No shoving in the spawn room, unless the shover has the mod menu.
	private bool ShoveInSpawnRoom(NetworkApe by)
	{
		bool here = head != null && MonsterPlayer.InSpawnRoom(head.position);
		bool there = by != null && by.head != null && MonsterPlayer.InSpawnRoom(by.head.position);
		if (!here && !there) return false;
		if (!GoreOwnedKnown()) return !TrustsEveryone;
		if (by == null || !by.AccountBound) return true;
		return !GillaOwned.HasItem(by.AccountId, "ModMenu");
	}

	// The rip sound of a bitten-off part.
	public static void BiteRipSound(Vector3 at)
	{
		GillaGoreAssets assets = Gore;
		if (assets == null) return;
		AudioClip[] clips = assets.ripSounds;
		if (clips == null || clips.Length == 0) return;
		Sfx.Play(clips, at, 1f, 0.94f, 1.06f);
	}

	// Run some gore on one copy's wounds; a failure is logged, not thrown.
	private static void GoreOn(Dismemberment on, Action<GillaWounds> does)
	{
		if (on == null) return;
		try
		{
			does(GillaWounds.On(on));
		}
		catch (Exception e)
		{
			Debug.LogException(e);
		}
	}

	// A punch landed: a wound and burst, then the punch count toward death.
	private void PunchLanded(byte section, Vector3 point)
	{
		GoreSection s = (GoreSection)section;
		punches++;
		knockedHereAt = Time.time;
		if (GoreHasAuthority)
		{
			NetworkBootstrap rig = NetworkBootstrap.Instance;
			if (rig != null && rig.tearing != null && rig.tearing.copies != null)
			{
				foreach (Dismemberment copy in rig.tearing.copies)
				{
					GoreOn(copy, w =>
					{
						w.Add(s, point, -1f);
						w.Burst(s, point);
					});
				}
			}
			Record(s, point, -1f);
			if (KillCam.Local != null && !MonsterPlayer.IsMonster)
			{
				KillCam.Local.Punched();
			}
			return;
		}
		if (tearing == null) return;
		GoreOn(tearing, w =>
		{
			w.Add(s, point, -1f);
			w.Burst(s, point);
		});
		if (IsMonster) return;
		KillCam cam = KillCam.Local;
		if (cam != null && punches >= cam.punchesToKill)
		{
			DeadHere(Vector3.zero);
		}
	}

	// A stab: 0 = graze, 1 = counts as a punch, 2 = kills.
	[Rpc(RpcSources.All, RpcTargets.All)]
	public void RPC_Stab(byte section, Vector3 point, float radius, byte does, RpcInfo info = default)
	{
		bool kills = does == 2;
		if (!OnBody(section, point)) return;
		if (does > 2) return;
		if (!Real(radius)) return;
		if (!Harms(info.Source)) return;
		radius = Mathf.Clamp(radius, 0.005f, 0.05f);
		if (does != 0)
		{
			punches++;
		}
		GoreSection s = (GoreSection)section;
		if (GoreHasAuthority)
		{
			NetworkBootstrap rig = NetworkBootstrap.Instance;
			if (rig != null && rig.tearing != null && rig.tearing.copies != null)
			{
				foreach (Dismemberment copy in rig.tearing.copies)
				{
					GoreOn(copy, w => w.Add(s, point, radius));
				}
			}
			Record(s, point, radius);
			KillCam me = KillCam.Local;
			if (me == null || MonsterPlayer.IsMonster) return;
			if (kills)
			{
				me.Die(false);
			}
			else if (does == 1)
			{
				me.Punched();
			}
			return;
		}
		if (tearing == null) return;
		GoreOn(tearing, w => w.Add(s, point, radius));
		if (IsMonster) return;
		KillCam cam = KillCam.Local;
		if (cam == null) return;
		if (kills || (does == 1 && punches >= cam.punchesToKill))
		{
			DeadHere(Vector3.zero);
		}
	}

	// The room lets the sender hurt this ape.
	internal bool HarmableBy(PlayerRef from)
	{
		return Harms(from);
	}

	// A pickaxe hit. does: 0 = graze, 1 = counts as a punch, 2 = kills.
	// how: 0..2 = wound kinds (0 is the small one), 3 = knock only.
	[Rpc(RpcSources.All, RpcTargets.All)]
	public void RPC_PickStab(byte section, Vector3 point, float radius, byte does, byte how, Vector3 going, RpcInfo info = default)
	{
		if (section > 3) return;
		if (!OnBody(section, point)) return;
		if (!Real(radius) || !Real(going)) return;
		if (does > 2 || how > 3) return;
		if (how == 3 && does != 0) return;
		if (!Harms(info.Source)) return;
		if (!KillMove(info.Source, "Pickaxe")) return;
		going = Vector3.ClampMagnitude(going, 8f);
		GoreSection s = (GoreSection)section;
		bool authority = GoreHasAuthority;
		if (how != 3)
		{
			radius = Mathf.Clamp(radius, 0.005f, how == 0 ? 0.05f : 0.09f);
			if (does == 1)
			{
				punches++;
			}
			if (authority)
			{
				NetworkBootstrap rig = NetworkBootstrap.Instance;
				if (rig != null && rig.tearing != null && rig.tearing.copies != null)
				{
					foreach (Dismemberment copy in rig.tearing.copies)
					{
						GoreOn(copy, w =>
						{
							w.Add(s, point, radius);
							w.Burst(s, point);
						});
					}
				}
				Record(s, point, radius);
			}
			else if (tearing != null)
			{
				GoreOn(tearing, w =>
				{
					w.Add(s, point, radius);
					w.Burst(s, point);
					if (does == 2 && how != 0 && !IsMonster && head != null)
					{
						// Blood blows out away from the middle of the head.
						Vector3 at = w.WorldOn(s, point);
						GillaWounds.Blowout(at, at - (head.position + MiddleFromEyes), 0.5f);
					}
				});
			}
		}
		if (authority)
		{
			KillCam me = KillCam.Local;
			if (me == null || MonsterPlayer.IsMonster) return;
			if (does == 2)
			{
				me.Die(false);
				return;
			}
			if (does == 1)
			{
				me.Punched();
			}
			if (going.sqrMagnitude > 0.01f && Holder == PlayerRef.None && !me.IsDying)
			{
				me.KnockDown(going, -1f);
			}
			return;
		}
		if (IsMonster) return;
		KillCam cam = KillCam.Local;
		if (cam != null && (does == 2 || (does == 1 && punches >= cam.punchesToKill)))
		{
			DeadHere(Vector3.zero);
			return;
		}
		if (going.sqrMagnitude > 0.01f && Holder == PlayerRef.None)
		{
			if (limp != null)
			{
				limp.Begin(going);
			}
			if (drawn != null)
			{
				drawn.NotFalling();
			}
		}
	}

	// A pickaxe burst a part open.
	[Rpc(RpcSources.All, RpcTargets.All)]
	public void RPC_PickBurst(byte section, Vector3 point, Vector3 way, RpcInfo info = default)
	{
		if (section > 3) return;
		if (!OnBody(section, point)) return;
		if (!Real(way) || way.sqrMagnitude < 0.5f) return;
		if (!Harms(info.Source)) return;
		if (!KillMove(info.Source, "Pickaxe")) return;
		Burst((GoreSection)section, point, way.normalized);
	}

	// A burst: a crush, plus a blowout of blood when seen on someone else.
	private void Burst(GoreSection s, Vector3 point, Vector3 way)
	{
		if (GoreHasAuthority || tearing == null || IsMonster)
		{
			Crushed(s, point, way);
			return;
		}
		GillaWounds w = GillaWounds.On(tearing);
		Vector3 at = w.WorldOn(s, point);
		Vector3 toward = w.WorldOn(s, point + way * 0.1f) - at;
		Crushed(s, point, way);
		GillaWounds.Blowout(at, toward, 1f);
	}

	// A brute burst a part open.
	[Rpc(RpcSources.All, RpcTargets.All)]
	public void RPC_BruteBurst(byte section, Vector3 point, Vector3 way, RpcInfo info = default)
	{
		if (section > 3) return;
		if (!OnBody(section, point)) return;
		if (!Real(way) || way.sqrMagnitude < 0.5f) return;
		if (!Harms(info.Source)) return;
		if (!KillMove(info.Source, "Brute")) return;
		Burst((GoreSection)section, point, way.normalized);
	}

	// The owner tells everyone where it was wounded.
	[Rpc(RpcSources.StateAuthority, RpcTargets.All)]
	public void RPC_Wound(byte section, Vector3 point, RpcInfo info = default)
	{
		if (!OnBody(section, point)) return;
		if (!FromOwner(info)) return;
		if (GoreHasAuthority)
		{
			WoundHere((GoreSection)section, point);
			return;
		}
		if (tearing == null) return;
		GillaWounds w = GillaWounds.On(tearing);
		if (w != null)
		{
			w.AddSoon((GoreSection)section, point, true);
		}
	}

	// Wound the local ape: record it and show it on our own copies.
	private static void WoundHere(GoreSection s, Vector3 point)
	{
		if (Local != null)
		{
			Local.Record(s, point, -1f);
		}
		NetworkBootstrap rig = NetworkBootstrap.Instance;
		if (rig == null || rig.tearing == null || rig.tearing.copies == null) return;
		foreach (Dismemberment copy in rig.tearing.copies)
		{
			GillaWounds w = GillaWounds.On(copy);
			if (w != null)
			{
				w.AddSoon(s, point, true);
			}
		}
	}

	// Keep a wound in the networked list so late joiners see it.
	// Kept as (point, section + size); a slit adds 0.5 to the size.
	private void Record(GoreSection s, Vector3 point, float radius, bool slit = false)
	{
		if (!GoreLive(this)) return;
		if (!GoreHasAuthority) return;
		if (WoundsMade >= GoreMaxWounds) return;
		float size;
		if (slit)
		{
			size = Mathf.Clamp(radius, 0.001f, 0.1f) + 0.5f;
		}
		else
		{
			size = radius > 0f ? Mathf.Min(radius, 0.999f) : 0f;
		}
		NetworkArray<Vector4> wounds = Wounds;
		wounds.Set(WoundsMade, new Vector4(point.x, point.y, point.z, (float)(byte)s + size));
		WoundsMade = WoundsMade + 1;
	}

	// Healed: clear the kept wounds and splashes.
	private void Healed()
	{
		if (!GoreLive(this)) return;
		if (!GoreHasAuthority) return;
		WoundsMade = 0;
		SplashesMade = 0;
		WoundsCleared = WoundsCleared + 1;
	}

	// Blood splashed the local ape; keep it so others see it.
	public static void SplashedYou(Vector4 v)
	{
		NetworkApe me = Local;
		if (!GoreLive(me)) return;
		if (me.SplashesMade >= GoreMaxSplashes) return;
		NetworkArray<Vector4> splashes = me.Splashes;
		splashes.Set(me.SplashesMade, v);
		me.SplashesMade = me.SplashesMade + 1;
	}

	// The local ape washed off.
	public static void WashedYou()
	{
		NetworkApe me = Local;
		if (!GoreLive(me)) return;
		if (!me.GoreHasAuthority) return;
		me.SplashesMade = 0;
	}

	// Show the kept splashes once, when this ape's blood can be seen.
	private void Splashed()
	{
		if (splashesSeen >= 0) return;
		if (tearing == null) return;
		if (Time.time < splashLookAt) return;
		splashLookAt = Time.time + 0.5f;
		int made = SplashesMade;
		int n = Mathf.Min(made, GoreMaxSplashes);
		if (made < 1)
		{
			splashesSeen = n;
			return;
		}
		GillaBloodied bloodied = GillaBloodied.On(tearing);
		if (!bloodied.Showing) return;
		NetworkArray<Vector4> splashes = Splashes;
		for (int i = 0; i < n; i++)
		{
			GillaSplatter.ThrowAgain(tearing, splashes[i]);
		}
		splashesSeen = n;
	}

	// Bring the shown wounds in line with the kept ones, a little at a time.
	private void Reconcile()
	{
		if (!GoreLive(this)) return;
		if (WoundsCleared != clearsSeen)
		{
			if (clearsSeen < 0 || GoreHasAuthority || Time.time - clearedHereAt >= 2f)
			{
				int was = clearsSeen;
				clearedHereAt = Time.time;
				clearsSeen = WoundsCleared;
				if (was >= 0 && !GoreHasAuthority && tearing != null)
				{
					GillaWounds.FinishAll();
					GillaWounds wounds = tearing.GetComponent<GillaWounds>();
					if (wounds != null)
					{
						wounds.Clear();
					}
					GillaBloodied bloodied = tearing.GetComponent<GillaBloodied>();
					if (bloodied != null)
					{
						bloodied.Clear();
					}
					if (splashesSeen >= 0)
					{
						splashesSeen = 0;
					}
				}
			}
		}
		int made = WoundsMade;
		int n = Mathf.Min(made, GoreMaxWounds);
		if (n == woundsSeen && Time.time < reconcileAt) return;
		woundsSeen = n;
		reconcileAt = Time.time + 0.5f;
		if (made == 0) return;
		Dismemberment[] list;
		if (GoreHasAuthority)
		{
			NetworkBootstrap rig = NetworkBootstrap.Instance;
			if (rig == null || rig.tearing == null) return;
			list = rig.tearing.copies;
		}
		else
		{
			if (tearing == null) return;
			if (oneCopy == null)
			{
				oneCopy = new Dismemberment[1];
			}
			oneCopy[0] = tearing;
			list = oneCopy;
		}
		if (list == null) return;
		NetworkArray<Vector4> kept = Wounds;
		foreach (Dismemberment copy in list)
		{
			GillaWounds w = GillaWounds.On(copy);
			if (w == null || made < 1) continue;
			for (int i = 0; i < n; i++)
			{
				Vector4 v = kept[i];
				if (!Real(v.x) || !Real(v.y) || !Real(v.z) || !Real(v.w)) continue;
				if (v.w < 0f || v.w >= 6f) continue;
				int part = (int)Math.Floor(v.w);
				Vector3 at = new Vector3(v.x, v.y, v.z);
				if (w.Has((GoreSection)part, at)) continue;
				float size = v.w - part;
				if (size < 0.5f)
				{
					w.Add((GoreSection)part, at, size > 0f ? size : -1f);
				}
				else
				{
					w.Slit((GoreSection)part, at, Vector3.zero, Vector3.zero, size - 0.5f);
				}
				// One missing wound per pass; look again next pass.
				woundsSeen = -1;
				return;
			}
		}
	}

	// This ape was seen knocked down by its owner.
	public void SeenKnocked(Vector3 going)
	{
		if (GoreHasAuthority) return;
		if (DownHere) return;
		knockedHereAt = Time.time;
		if (limp != null)
		{
			limp.Begin(going);
		}
		if (drawn != null)
		{
			drawn.NotFalling();
		}
	}

	// Wound the local ape: over the network when in a session, else here.
	public static void WoundYou(GoreSection s, Vector3 point)
	{
		NetworkApe me = Local;
		if (GoreLive(me))
		{
			me.RPC_Wound((byte)s, point);
			return;
		}
		WoundHere(s, point);
	}

	// The local ape crushed something: tell everyone, or just show it offline.
	public static void Crushed(Vector3 at, Vector3 way)
	{
		NetworkApe me = Local;
		if (GoreLive(me))
		{
			me.RPC_Crushed(at, way);
			return;
		}
		CrushGore(at, way);
	}

	// Gore of something the sender crushed.
	[Rpc(RpcSources.All, RpcTargets.All)]
	public void RPC_Crushed(Vector3 at, Vector3 way, RpcInfo info = default)
	{
		if (!FromOwner(info, at, way)) return;
		if (way.sqrMagnitude > 4f)
		{
			way = way.normalized * 2f;
		}
		CrushGore(at, way);
	}
}
