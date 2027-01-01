// ORIGINAL PROJECT ATTRIBUTION
// Project made by Tdiz (https://github.com/Tdiz-1). This notice must not be removed.
// Please preserve the original developer credits and attribution.
// This project contains substantial restoration, development,
// optimization, and implementation work by the credited developer.
// Future modifications and contributions should retain existing
// attribution and acknowledge the original work.

// Rebuilt from the decompiled build (IL2CPP, cpp2il ISIL) -- not the original source.
// NetworkApe part: tears, breaks, bites, saws, chops, drills.
using System;
using System.Collections;
using System.Collections.Generic;
using Fusion;
using Photon.Voice.Fusion;
using UnityEngine;

public partial class NetworkApe
{
	// The player's ape is drawn as that monster (only its moves count as that monster's).
	private static bool KillMove(PlayerRef from, string moveMonster)
	{
		NetworkApe by = Find(from);
		return by != null && by.IsDrawnAs(moveMonster);
	}

	// A part torn off (0 head, 1/2 arms): the owner's group tears it (a head: dead); others tear their copy.
	[Rpc(RpcSources.All, RpcTargets.All)]
	public void RPC_Tear(byte part, RpcInfo info = default)
	{
		if (part > 2) return;
		PlayerRef src = info.Source;
		bool fromOwner = Object != null && Object.IsValid && src == Object.StateAuthority;
		if (!fromOwner && !Holds(src))
		{
			if (SawOwned()) return;
			if (!Harms(src)) return;
		}
		if (SawOwned())
		{
			NetworkBootstrap rig = NetworkBootstrap.Instance;
			if (part == 0)
			{
				if (KillCam.Local != null) KillCam.Local.Die(true);
				return;
			}
			if (rig == null || rig.tearing == null) return;
			ApePart p = (ApePart)part;
			GillaWounds.ThenAll(() =>
			{
				tearsComing = (byte)(tearsComing & ~TornBit(p));
				if (rig != null && rig.tearing != null) rig.tearing.Tear(p);
			});
			return;
		}
		ApePart off = (ApePart)part;
		GillaWounds.ThenAll(() =>
		{
			if (this != null) TearHere(off, false);
		});
	}

	// An arm snapped (1 left, 2 right): the crack's heard, and the owner's arm goes limp.
	[Rpc(RpcSources.All, RpcTargets.All)]
	public void RPC_Break(byte part, RpcInfo info = default)
	{
		if (part != 1 && part != 2) return;
		PlayerRef src = info.Source;
		if (!Holds(src))
		{
			if (SawOwned()) return;
			if (!Harms(src)) return;
		}
		ApePart p = (ApePart)part;
		if (IsTorn(p) || IsBroken(p)) return;
		if (!SawOwned())
		{
			brokenHere = (byte)(brokenHere | (1 << part));
			brokenHereAt = Time.time;
		}
		Transform at = part == 1 ? leftHand : rightHand;
		if (at == null) at = head != null ? head : transform;
		GillaBrokenArm.Snap(at.position);
		if (SawOwned() && KillCam.Local != null && !MonsterPlayer.IsMonster)
		{
			GillaBrokenArm.Break(part == 1 ? 0 : 1);
		}
	}

	// Bitten by the Rot: the head comes off (dropped) and the owner dies.
	[Rpc(RpcSources.All, RpcTargets.All)]
	public void RPC_Bitten(RpcInfo info = default)
	{
		PlayerRef src = info.Source;
		if (!Holds(src) && !Harms(src)) return;
		if (!KillMove(src, "Rot")) return;
		if (SawOwned())
		{
			if (KillCam.Local == null) return;
			if (MonsterPlayer.IsMonster) return;
			NetworkBootstrap rig = NetworkBootstrap.Instance;
			Vector3 at = head != null ? head.position : transform.position;
			BiteRipSound(at);
			GillaWounds.ThenAll(() =>
			{
				if (rig != null && rig.tearing != null) rig.tearing.Drop(ApePart.Head);
				if (KillCam.Local != null) KillCam.Local.Die(false);
			});
			return;
		}
		GillaWounds.ThenAll(() =>
		{
			if (this != null) TearHere(ApePart.Head, true);
		});
	}

	// A saw's bite into a section (a slot of its kerf): every copy of the body is cut there.
	[Rpc(RpcSources.All, RpcTargets.All)]
	public void RPC_SawBite(byte section, byte slot, Vector3 normal, float off, Vector3 middle, Vector3 way, Vector3 half, RpcInfo info = default)
	{
		if (section > 3 || !OnBody(section, middle)) return;
		if (slot > 1) return;
		if (!Real(normal) || normal.sqrMagnitude < 0.5f) return;
		if (!Real(off)) return;
		if (!Real(way) || way.sqrMagnitude < 0.5f) return;
		if (!Real(half)) return;
		PlayerRef src = info.Source;
		if (!Harms(src)) return;
		if (!KillMove(src, "Robot")) return;
		SawBogs(src);
		GillaRip.Along along = GillaRip.Along.Across(normal, Mathf.Clamp(off, -3f, 3f));
		half = Vector3.Min(Vector3.Max(half, Vector3.zero), new Vector3(0.02f, 0.4f, 0.4f));
		bool bleed = Runner == null || src != Runner.LocalPlayer;
		NetworkBootstrap rig = NetworkBootstrap.Instance;
		if (SawOwned() && rig != null && rig.tearing != null && rig.tearing.copies != null)
		{
			Dismemberment[] copies = rig.tearing.copies;
			for (int i = 0; i < copies.Length; i++)
			{
				GillaSaw.Bite(copies[i], (GoreSection)section, slot, along, middle, way, half, bleed);
			}
			return;
		}
		GillaSaw.Bite(tearing, (GoreSection)section, slot, along, middle, way, half, bleed);
	}

	// The saw's gone through the section along its plane.
	[Rpc(RpcSources.All, RpcTargets.All)]
	public void RPC_SawThrough(byte section, Vector3 normal, float off, RpcInfo info = default)
	{
		CutThrough(section, normal, off, info.Source, "Robot", "SAWN", Vector3.zero);
	}

	// The skewer's blade chopped through the section; the part flies the way the blade went.
	[Rpc(RpcSources.All, RpcTargets.All)]
	public void RPC_ChopThrough(byte section, Vector3 normal, float off, Vector3 going, RpcInfo info = default)
	{
		Vector3 fling = Real(going) ? ChopFling(going) : Vector3.zero;
		PlayerRef src = info.Source;
		CutThrough(section, normal, off, src, "Skewer", "CHOPPED", fling);
		if (Runner == null || src != Runner.LocalPlayer) SkewerBlades.ChopsOut(Find(src));
	}

	// How a chopped-off part flies: along the blade (at most 6), up a little, and a little random.
	public static Vector3 ChopFling(Vector3 going)
	{
		Vector3 v = Vector3.ClampMagnitude(going * 0.9f, 6f);
		v += Vector3.up * 1.1f;
		v += UnityEngine.Random.insideUnitSphere * 0.4f;
		return v;
	}

	// A section cut through along the plane (body space) by that player's monster: a part comes off
	// (every copy on the owner, theirs here); through the head or body the owner dies cut there.
	private void CutThrough(byte section, Vector3 normal, float off, PlayerRef source, string monster, string how, Vector3 fling)
	{
		// head or body: the cut kills
		bool fatal = false;
		if (section <= 3)
		{
			ApePart hit;
			fatal = !GillaSaw.PartOf((GoreSection)section, out hit) || hit == ApePart.Head;
		}
		if (section > 3) return;
		if (!Real(normal) || normal.sqrMagnitude < 0.5f) return;
		if (!Real(off)) return;
		if (!Harms(source)) return;
		if (!KillMove(source, monster)) return;
		float d = Mathf.Clamp(off, -3f, 3f);
		GillaRip.Along along = GillaRip.Along.Across(normal, d);
		ApePart part;
		if (GillaSaw.PartOf((GoreSection)section, out part))
		{
			NetworkBootstrap rig = NetworkBootstrap.Instance;
			if (SawOwned())
			{
				GillaSaw.WhenCut(
					() => rig == null || rig.tearing == null || rig.tearing.SawReady(part, along),
					() =>
					{
						if (rig != null && rig.tearing != null)
						{
							GillaWounds.ThenAll(() =>
							{
								// RECOVERY: unsure — the build's DismemberGroup.Saw also takes the fling; the project's has no fling argument.
								if (rig != null && rig.tearing != null) rig.tearing.Saw(part, along);
							});
						}
						if (part == ApePart.Head && KillCam.Local != null && !MonsterPlayer.IsMonster)
						{
							GillaWounds.ThenAll(() =>
							{
								if (KillCam.Local != null) KillCam.Local.Die(false);
							});
						}
					});
				return;
			}
			if (tearing == null) return;
			if (tearing.IsTorn(part) && !GillaSaw.Resawable(tearing, part)) return;
			Dismemberment copy = tearing;
			GillaSaw.WhenCut(
				() => copy == null || GillaWounds.SawPartReady(copy, part, along),
				() =>
				{
					if (this == null || tearing == null) return;
					if (tearing.IsTorn(part) && !GillaSaw.Resawable(tearing, part)) return;
					Vector3 flies = fling == Vector3.zero ? Fling(part) : fling;
					GillaSaw.CutPart(tearing, part, along, flies);
					if (tearing.IsTorn(part))
					{
						tornHere = (byte)(tornHere | TornBit(part));
						tornHereAt = Time.time;
					}
					if (part == ApePart.Head && !IsMonster)
					{
						GillaWounds.ThenAll(() =>
						{
							if (this != null && Object != null && Object.IsValid) DeadHere(Vector3.zero);
						});
					}
				});
			return;
		}
		// through the body
		if (SawOwned())
		{
			if (KillCam.Local != null && !MonsterPlayer.IsMonster) KillCam.Local.CutByDoor(normal, d, 255);
			return;
		}
		if (!IsMonster) SawnDeadHere(along);
	}

	// Their body here sawn in two along the plane (once in a while): it's left as a corpse, cut there.
	private void SawnDeadHere(GillaRip.Along along)
	{
		if (Time.time - rippedAt < 3f) return;
		if (Time.time - bodyHereAt < 3f) return;
		rippedAt = Time.time;
		bodyHereAt = Time.time;
		byte torn = (byte)((tornFrom != null ? TornMask(tornFrom) : 0) | Torn);
		GillaWounds.Later(() =>
		{
			if (this == null) return;
			if (Object == null || !Object.IsValid) return;
			GillaCorpse.StayPut = true;
			try
			{
				BodyHere(torn, Vector3.zero, true);
			}
			finally
			{
				GillaCorpse.StayPut = false;
			}
			GillaCorpse.DoorCut(owner, 9, along, 255);
			if (ape == null) return;
			hiddenTill = Time.time + 1.5f;
			ape.SetActive(false);
		});
	}

	// The saw that player runs bogs down in flesh.
	internal static void SawBogs(PlayerRef from)
	{
		SawBogs(Find(from));
	}

	private static void SawBogs(NetworkApe robot)
	{
		if (robot == null || robot.monsterBody == null) return;
		RobotSaw saw = robot.monsterBody.GetComponentInChildren<RobotSaw>();
		if (saw != null) saw.Bit();
	}

	// A skewer blade's bite into a section: every copy's cut, and others see the blade stuck in.
	[Rpc(RpcSources.All, RpcTargets.All)]
	public void RPC_ChopBite(byte section, byte slot, Vector3 normal, float off, Vector3 middle, Vector3 way, Vector3 half, Vector3 blade, byte stage, RpcInfo info = default)
	{
		if (section > 3 || !OnBody(section, middle)) return;
		if (slot > 1) return;
		if (!Real(normal) || normal.sqrMagnitude < 0.5f) return;
		if (!Real(off)) return;
		if (!Real(way) || way.sqrMagnitude < 0.5f) return;
		if (!Real(half)) return;
		if (!Real(blade)) return;
		PlayerRef src = info.Source;
		if (!Harms(src)) return;
		if (!KillMove(src, "Skewer")) return;
		GillaRip.Along along = GillaRip.Along.Across(normal, Mathf.Clamp(off, -3f, 3f));
		half = Vector3.Min(Vector3.Max(half, Vector3.zero), new Vector3(0.02f, 0.4f, 0.4f));
		bool local = Runner != null && src == Runner.LocalPlayer;
		NetworkBootstrap rig = NetworkBootstrap.Instance;
		GillaWounds w = null;
		if (SawOwned() && rig != null && rig.tearing != null && rig.tearing.copies != null)
		{
			Dismemberment[] copies = rig.tearing.copies;
			for (int i = 0; i < copies.Length; i++)
			{
				Dismemberment copy = copies[i];
				GillaSaw.Bite(copy, (GoreSection)section, slot, along, middle, way, half, !local);
				if (w == null && copy != null && copy.gameObject.activeInHierarchy) w = GillaWounds.On(copy);
			}
		}
		else
		{
			GillaSaw.Bite(tearing, (GoreSection)section, slot, along, middle, way, half, !local);
			if (tearing != null) w = GillaWounds.On(tearing);
		}
		if (local) return;
		SkewerBlades.ChopSeen(Find(src), w, (GoreSection)section, middle, way, half, blade, stage);
	}

	// The owner's skewer chopped a corpse (a bite, or through: the part flies).
	[Rpc(RpcSources.StateAuthority, RpcTargets.All)]
	public void RPC_ChopCorpse(int corpse, byte section, byte slot, Vector3 normal, float off, Vector3 middle, Vector3 way, Vector3 half, Vector3 blade, byte stage, Vector3 going, NetworkBool through, RpcInfo info = default)
	{
		if (section > 3) return;
		if (slot > 1) return;
		if (!Real(normal) || normal.sqrMagnitude < 0.5f) return;
		if (!Real(off)) return;
		if (!Real(half)) return;
		if (!Real(blade)) return;
		if (!Real(going)) return;
		if (!IsMonster) return;
		if (!IsDrawnAs("Skewer")) return;
		if (!FromOwner(info, middle, way)) return;
		if (!MayHandleBody()) return;
		GillaRip.Along along = GillaRip.Along.Across(normal, Mathf.Clamp(off, -3f, 3f));
		if (through)
		{
			GillaCorpse.ChopThrough(corpse, (GoreSection)section, along, ChopFling(going));
			if (!SawOwned()) SkewerBlades.ChopsOut(this);
			return;
		}
		if (!OnBody(section, middle)) return;
		if (way.sqrMagnitude < 0.5f) return;
		half = Vector3.Min(Vector3.Max(half, Vector3.zero), new Vector3(0.02f, 0.4f, 0.4f));
		GillaWounds w = GillaCorpse.ChopBite(corpse, (GoreSection)section, slot, along, middle, way, half, !SawOwned());
		if (SawOwned()) return;
		SkewerBlades blades = SkewerBlades.Of(this);
		if (blades != null) blades.Chopped(w, (GoreSection)section, middle, way, half, blade, stage);
	}

	// A drill's numbers made sane (false: not a drilling at all).
	internal static bool DrillSane(byte section, byte slot, Vector3 entry, Vector3 way, ref float radius, ref float taper, ref float thick, ref float depth)
	{
		if (slot > 1) return false;
		if (section > 3) return false;
		if (!OnBody(section, entry)) return false;
		if (!Real(way)) return false;
		float m = way.sqrMagnitude;
		if (m < 0.5f || m > 2f) return false;
		if (!Real(radius) || !Real(taper) || !Real(thick) || !Real(depth)) return false;
		radius = Mathf.Clamp(radius, 0.006f, 0.1f);
		taper = Mathf.Clamp(taper, 0.05f, 2f);
		thick = Mathf.Clamp(thick, 0.01f, 0.6f);
		depth = Mathf.Clamp(depth, 0f, thick);
		return true;
	}

	// The auger's drilling into a section: every copy's carved there, and others see the drill in.
	[Rpc(RpcSources.All, RpcTargets.All)]
	public void RPC_DrillBite(byte section, byte slot, Vector3 entry, Vector3 way, float radius, float taper, float thick, float depth, byte stage, RpcInfo info = default)
	{
		if (!DrillSane(section, slot, entry, way, ref radius, ref taper, ref thick, ref depth)) return;
		PlayerRef src = info.Source;
		if (!Harms(src)) return;
		if (!KillMove(src, "Auger")) return;
		if (Runner != null && src == Runner.LocalPlayer) return;
		bool fresh = (stage & 9) != 0;
		NetworkBootstrap rig = NetworkBootstrap.Instance;
		GillaWounds w = null;
		if (SawOwned() && rig != null && rig.tearing != null && rig.tearing.copies != null)
		{
			Dismemberment[] copies = rig.tearing.copies;
			for (int i = 0; i < copies.Length; i++)
			{
				Dismemberment copy = copies[i];
				GillaWounds got = AugerDrill.Carve(copy, (GoreSection)section, slot, entry, way, radius, taper, depth, fresh, true, false);
				if (w == null && got != null && copy != null && copy.gameObject.activeInHierarchy) w = got;
			}
		}
		else
		{
			w = AugerDrill.Carve(tearing, (GoreSection)section, slot, entry, way, radius, taper, depth, fresh, true, false);
		}
		AugerDrill.Seen(Find(src), w, (GoreSection)section, entry, way, depth, stage);
	}

	// The auger's gone through: an arm comes off (cut along the plane); the head or body, it's carved
	// through and the owner dies.
	[Rpc(RpcSources.All, RpcTargets.All)]
	public void RPC_DrillThrough(byte section, byte slot, Vector3 entry, Vector3 way, float radius, float taper, float thick, float depth, Vector3 normal, float off, Vector3 going, RpcInfo info = default)
	{
		PlayerRef src = info.Source;
		bool local = Runner != null && src == Runner.LocalPlayer;
		if (section >= 2)
		{
			if (section <= 3)
			{
				Vector3 fling = Real(going) ? ChopFling(going) : Vector3.zero;
				CutThrough(section, normal, off, src, "Auger", "DRILLED", fling);
			}
			if (!local) AugerDrill.DoneWith(Find(src));
			return;
		}
		if (!DrillSane(section, slot, entry, way, ref radius, ref taper, ref thick, ref depth)) return;
		if (!Harms(src)) return;
		if (!KillMove(src, "Auger")) return;
		if (!local) AugerDrill.DoneWith(Find(src));
		NetworkBootstrap rig = NetworkBootstrap.Instance;
		if (!local)
		{
			if (SawOwned() && rig != null && rig.tearing != null && rig.tearing.copies != null)
			{
				Dismemberment[] copies = rig.tearing.copies;
				for (int i = 0; i < copies.Length; i++)
				{
					AugerDrill.Carve(copies[i], (GoreSection)section, slot, entry, way, radius, taper, depth, false, true, false);
				}
			}
			else
			{
				AugerDrill.Carve(tearing, (GoreSection)section, slot, entry, way, radius, taper, depth, false, true, false);
			}
		}
		if (SawOwned())
		{
			if (KillCam.Local == null || MonsterPlayer.IsMonster) return;
			GillaWounds.ThenAll(() =>
			{
				if (KillCam.Local != null) KillCam.Local.Die(false);
			});
			return;
		}
		if (IsMonster) return;
		GillaWounds.ThenAll(() =>
		{
			if (this == null || Object == null || !Object.IsValid) return;
			DeadHere(Vector3.zero);
			// the body just made here stays held on the drill a moment
			GillaCorpse c = GillaCorpse.Find(owner);
			if (c != null && Time.time - c.MadeAt < 0.5f) c.DrillHold(Time.time + 1.2f);
		});
	}

	// The owner's auger drilled a corpse (a bite, or through: a part may come off).
	[Rpc(RpcSources.StateAuthority, RpcTargets.All)]
	public void RPC_DrillCorpse(int corpse, byte section, byte slot, Vector3 entry, Vector3 way, float radius, float taper, float thick, float depth, byte stage, Vector3 normal, float off, Vector3 going, NetworkBool through, RpcInfo info = default)
	{
		if (!DrillSane(section, slot, entry, way, ref radius, ref taper, ref thick, ref depth)) return;
		if (!Real(normal)) return;
		if (!Real(off)) return;
		if (!Real(going)) return;
		if (!IsMonster) return;
		if (!IsDrawnAs("Auger")) return;
		if (!FromOwner(info, entry, way)) return;
		if (!MayHandleBody()) return;
		if (through)
		{
			GoreSection severed;
			bool severs = AugerDrill.Severs(stage, out severed) && normal.sqrMagnitude > 0.5f;
			bool cutIt = section >= 2 && section <= 3 && normal.sqrMagnitude > 0.5f;
			GillaRip.Along along = GillaRip.Along.Across(normal, Mathf.Clamp(off, -3f, 3f));
			Vector3 fling = ChopFling(going);
			GoreSection? part = severs ? severed : (GoreSection)section;
			GillaCorpse.DrillThrough(corpse, (GoreSection)section, slot, entry, way, radius, taper, thick, depth, severs || cutIt, along, fling, !SawOwned(), part);
			if (SawOwned()) return;
			if (!severs || severed == (GoreSection)section || severed == GoreSection.Torso) AugerDrill.DoneWith(this);
			return;
		}
		if (SawOwned()) return;
		GillaWounds w = GillaCorpse.DrillBite(corpse, (GoreSection)section, slot, entry, way, radius, taper, thick, depth, (stage & 9) != 0, true);
		GillaCorpse.DrillHeld(corpse, stage);
		AugerDrill.Seen(this, w, (GoreSection)section, entry, way, depth, stage);
	}

	// The owner's saw cut a corpse (a bite, or through). A sandbox saw may cut a body it can reach.
	[Rpc(RpcSources.StateAuthority, RpcTargets.All)]
	public void RPC_SawCorpse(int corpse, byte section, byte slot, Vector3 normal, float off, Vector3 middle, Vector3 way, Vector3 half, NetworkBool through, RpcInfo info = default)
	{
		if (section > 3) return;
		if (slot > 1) return;
		if (!Real(normal) || normal.sqrMagnitude < 0.5f) return;
		if (!Real(off)) return;
		if (!Real(half)) return;
		if (!FromOwner(info, middle, way)) return;
		if (!MayHandleBody())
		{
			if (!through) return;
			if (!GillaSandbox.InSandboxRoom) return;
			if (!GillaSandboxSaw.Reaches(corpse)) return;
		}
		GillaRip.Along along = GillaRip.Along.Across(normal, Mathf.Clamp(off, -3f, 3f));
		if (through)
		{
			GillaCorpse.SawThrough(corpse, (GoreSection)section, along, Vector3.zero);
			return;
		}
		SawBogs(this);
		if (!OnBody(section, middle)) return;
		if (way.sqrMagnitude < 0.5f) return;
		half = Vector3.Min(Vector3.Max(half, Vector3.zero), new Vector3(0.02f, 0.4f, 0.4f));
		GillaCorpse.SawBite(corpse, (GoreSection)section, slot, along, middle, way, half, !SawOwned());
	}

	// The owner's saw sliced a loose piece (point and normal in its own space).
	[Rpc(RpcSources.StateAuthority, RpcTargets.All)]
	public void RPC_SawSlice(byte kind, int id, byte part, int path, byte frame, Vector3 point, Vector3 normal, RpcInfo info = default)
	{
		if (SawOwned()) return;
		if (!IsMonster) return;
		if (!Real(point) || point.sqrMagnitude > 25f) return;
		if (!Real(normal) || normal.sqrMagnitude < 0.25f) return;
		if (!FromOwner(info, point, normal)) return;
		if (!MayHandleBody()) return;
		PieceKey key = new PieceKey(kind, id, part, path);
		if (!key.Valid) return;
		SawBogs(this);
		Vector3 near = head != null ? head.position : transform.position;
		GillaSlice.Apply(key, frame, point, normal, near, 6f);
	}

	// The owner punched a corpse's section.
	[Rpc(RpcSources.StateAuthority, RpcTargets.All)]
	public void RPC_PunchCorpse(int corpse, byte section, Vector3 point, RpcInfo info = default)
	{
		if (section > 3) return;
		if (!IsMonster) return;
		if (!OnBody(section, point)) return;
		if (!FromOwner(info, point)) return;
		if (!MayHandleBody()) return;
		GillaCorpse.PunchBite(corpse, (GoreSection)section, point);
	}

	// This ape is ours (its state is ours to say).
	private bool SawOwned()
	{
		return Object != null && Object.HasStateAuthority;
	}
}
