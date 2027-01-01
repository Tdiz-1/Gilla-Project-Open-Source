// ORIGINAL PROJECT ATTRIBUTION
// Project made by Tdiz (https://github.com/Tdiz-1). This notice must not be removed.
// Please preserve the original developer credits and attribution.
// This project contains substantial restoration, development,
// optimization, and implementation work by the credited developer.
// Future modifications and contributions should retain existing
// attribution and acknowledge the original work.

// Rebuilt from the decompiled build (IL2CPP, cpp2il ISIL) -- not the original source.
// NetworkApe part: doors, squish, kills, rips, slams, bodies/corpses, pieces, vouch, glass, ice.
//
// "HasStateAuthority" below is the build's inlined NetworkObject check (this ape is your own).
using System;
using System.Collections;
using System.Collections.Generic;
using Fusion;
using Photon.Voice.Fusion;
using UnityEngine;

public partial class NetworkApe
{
	// ---- doors (the game modes' doors, GillaDoor) ---------------------------------------------------------

	// ISIL line 23879. This ape's owner punched a door: its dents and sound on every machine.
	[Rpc(RpcSources.StateAuthority, RpcTargets.All)]
	public void RPC_DoorPunch(byte door, byte hit, Vector3 at, Vector3 way, RpcInfo info = default)
	{
		if (!FromOwner(info, at, way))
		{
			return;
		}
		GillaDoor d = GillaDoor.PunchedDoor(door);
		if (d != null)
		{
			d.Punched(hit, at, way);
		}
	}

	// ISIL line 24046. This ape's owner holds a mode's door (torn off) in a hand.
	[Rpc(RpcSources.StateAuthority, RpcTargets.All)]
	public void RPC_HoldDoor(byte door, NetworkBool right, Vector3 pos, Quaternion rot, RpcInfo info = default)
	{
		if (!Real(rot) || !FromOwner(info, pos))
		{
			return;
		}
		GillaDoor d = GillaDoor.ModeDoor(door);
		if (d != null)
		{
			d.Hold(owner, right, pos, rot);
		}
	}

	// ISIL line 24232. This ape's owner let go of (threw) a mode's door.
	[Rpc(RpcSources.StateAuthority, RpcTargets.All)]
	public void RPC_LetGoDoor(byte door, Vector3 at, Quaternion rot, Vector3 velocity, Vector3 spin, RpcInfo info = default)
	{
		if (!Real(rot) || !Real(spin) || !FromOwner(info, at, velocity))
		{
			return;
		}
		GillaDoor d = GillaDoor.ModeDoor(door);
		if (d == null)
		{
			return;
		}
		velocity = Vector3.ClampMagnitude(velocity, 30f);
		spin = Vector3.ClampMagnitude(spin, 50f);
		d.LetGo(at, rot, velocity, spin);
	}

	// ISIL line 24434. A mode's door this ape's owner threw came to rest there.
	[Rpc(RpcSources.StateAuthority, RpcTargets.All)]
	public void RPC_PlaceDoor(byte door, Vector3 at, Quaternion rot, RpcInfo info = default)
	{
		if (!Real(rot) || !FromOwner(info, at))
		{
			return;
		}
		GillaDoor d = GillaDoor.ModeDoor(door);
		if (d != null)
		{
			d.Rest(at, rot);
		}
	}

	// ---- crushes --------------------------------------------------------------------------------------------

	// ISIL line 24611. To your own ape, from a monster player that squished you: you're crushed, thrown apart
	// where your head is. Once in 3 s, never while you're a monster yourself.
	[Rpc(RpcSources.All, RpcTargets.StateAuthority)]
	public void RPC_Squished(Vector3 at, Vector3 way, RpcInfo info = default)
	{
		NetworkApe by = Find(info.Source);
		if (!Real(at) || !Real(way))
		{
			return;
		}
		if (by == null || !by.IsMonster)
		{
			return;
		}
		if (!Harms(info.Source))
		{
			return;
		}
		way = Vector3.ClampMagnitude(way, 1.5f);
		KillCam cam = KillCam.Local;
		if (cam == null || cam.head == null)
		{
			return;
		}
		if (MonsterPlayer.IsMonster)
		{
			return;
		}
		if (Time.time - squashedAt < 3f)
		{
			return;
		}
		squashedAt = Time.time;
		Crushed(cam.head.position, way);
		Vector3 from = cam.head.position + UnityEngine.Random.insideUnitSphere * 0.3f;
		Vector3 velocity = way * 2.5f + UnityEngine.Random.insideUnitSphere * 0.3f;
		GillaBlast.CrushYou(from, velocity);
	}

	// ISIL line 24882. A crush's gore at `at` (way: the way it was pushed), with your own body's sounds and
	// blood: two tears, a burst, then (later each) a second burst back the other way and the splatter around.
	private static void CrushGore(Vector3 at, Vector3 way)
	{
		Dismemberment body = null;
		NetworkBootstrap rig = NetworkBootstrap.Instance;
		if (rig != null && rig.tearing != null)
		{
			Dismemberment[] copies = rig.tearing.copies;
			if (copies != null && copies.Length != 0)
			{
				body = copies[0];
			}
		}
		if (body == null)
		{
			return;
		}
		Sfx.Play(body.tearSounds, at, 1f, 0.6f, 0.8f);
		Sfx.Play(body.tearSounds, at, 1f, 0.75f, 0.95f);
		Blood.Burst(at, way + Vector3.up * 0.35f, body.bloodMaterial, 1.4f);
		GillaWounds.Later(() =>
		{
			Blood.Burst(at, Vector3.up * 0.35f - way, body.bloodMaterial, 1.4f);
		});
		GillaWounds.Later(() =>
		{
			GillaSplatter.Around(at, 2f, null);
		});
	}

	// ---- your own body's parts and death ---------------------------------------------------------------------

	// ISIL line 25042. One of your own parts torn off: sent as RPC_Tear when you're online, torn here on your
	// own rig when you're not. Kept in tearsComing until it's off, so your body is left without it.
	public static void TearYou(ApePart part)
	{
		tearsComing = (byte)(tearsComing | TornBit(part));
		// RECOVERY: unsure -- the build's online test is an inlined Fusion check on Local.Object (read as "valid").
		if (Local != null && Local.Object != null && Local.Object.IsValid)
		{
			Local.RPC_Tear((byte)part);
			return;
		}
		NetworkBootstrap rig = NetworkBootstrap.Instance;
		if (rig != null && rig.tearing != null)
		{
			GillaWounds.ThenAll(() =>
			{
				tearsComing = (byte)(tearsComing & ~TornBit(part));
				rig.tearing.Tear(part);
			});
		}
	}

	// ISIL line 25163. To your own ape, from a monster player who finished you: you die, head torn off.
	[Rpc(RpcSources.All, RpcTargets.StateAuthority)]
	public void RPC_Kill(RpcInfo info = default)
	{
		if (!Harms(info.Source))
		{
			return;
		}
		if (KillCam.Local != null && !MonsterPlayer.IsMonster)
		{
			KillCam.Local.Die(true);
		}
	}

	// ISIL line 25332. A monster player (by) ripped this ape in two: its body's made here (if it isn't already)
	// and ripped in their hands; your own copy hidden, and if it's you, you die.
	[Rpc(RpcSources.All, RpcTargets.All)]
	public void RPC_Rip(PlayerRef by, byte seed, NetworkBool plusInRight, Quaternion rotRight, Quaternion rotLeft, RpcInfo info = default)
	{
		if (info.Source != by)
		{
			return;
		}
		if (!Real(rotRight) || !Real(rotLeft))
		{
			return;
		}
		if (Time.time - rippedAt < 2f)
		{
			return;
		}
		// RECOVERY: unsure -- read as: on your own machine they must be holding you; elsewhere near enough to harm.
		if (!Holds(by))
		{
			if (HasStateAuthority)
			{
				return;
			}
			if (!Harms(by))
			{
				return;
			}
		}
		rippedAt = Time.time;
		GillaCorpse corpse = GillaCorpse.Find(owner);
		if (corpse == null || !corpse.Has(0) || Time.time - corpse.MadeAt > 2f)
		{
			byte torn = tornFrom != null ? TornMask(tornFrom) : (byte)0;
			if (!HasStateAuthority)
			{
				torn = (byte)(Torn | torn);
			}
			BodyHere(torn, Vector3.zero, true);
		}
		GillaCorpse.RipIt(by, owner, seed, plusInRight, rotRight, rotLeft, true);
		if (HasStateAuthority)
		{
			bodyLeftAt = Time.time;
			if (KillCam.Local != null && !MonsterPlayer.IsMonster)
			{
				KillCam.Local.Die(false);
				KillCam.Local.HideBody();
			}
		}
		else if (ape != null)
		{
			hiddenTill = Time.time + 1.5f;
			ape.SetActive(false);
		}
	}

	// ISIL line 25738. A monster player (the sender) slammed this ape down: tear sound; your own camera's slam
	// if it's you, the others see blood and the body left there.
	[Rpc(RpcSources.All, RpcTargets.All)]
	public void RPC_Slam(Vector3 at, Vector3 normal, Vector3 going, RpcInfo info = default)
	{
		if (IsMonster)
		{
			return;
		}
		if (!Real(at) || !Real(normal) || !Real(going))
		{
			return;
		}
		// RECOVERY: unsure -- same reading as RPC_Rip: held on your own machine, near enough elsewhere.
		if (!Holds(info.Source))
		{
			if (HasStateAuthority)
			{
				return;
			}
			if (!Harms(info.Source))
			{
				return;
			}
		}
		going = Vector3.ClampMagnitude(going, 30f);
		normal = Vector3.ClampMagnitude(normal, 1f);
		if (tearing != null)
		{
			Sfx.Play(tearing.tearSounds, at, 1f, 0.75f, 0.95f);
		}
		if (HasStateAuthority)
		{
			if (KillCam.Local != null && !MonsterPlayer.IsMonster)
			{
				KillCam.Local.Slammed(going);
			}
			return;
		}
		if (tearing != null && tearing.bloodMaterial != null)
		{
			Blood.Burst(at + normal * 0.05f, normal, tearing.bloodMaterial, 0.8f);
		}
		DeadHere(going);
	}

	// ISIL line 26112. The others' view of this ape dying (slammed): its body made here, unless it was a moment
	// ago or it's being ripped, or its body's already here and fresh.
	private void DeadHere(Vector3 going)
	{
		if (Time.time - bodyHereAt < 3f || Time.time - rippedAt < 3f)
		{
			return;
		}
		GillaCorpse corpse = GillaCorpse.Find(owner);
		if (corpse != null && corpse.Has(0) && Time.time - corpse.MadeAt < 2f)
		{
			return;
		}
		bodyHereAt = Time.time;
		byte mask = tornFrom != null ? TornMask(tornFrom) : (byte)0;
		BodyNow((byte)(Torn | mask), going);
	}

	// ISIL line 26184. You died (KillCam): your body is left for everyone, as it went -- cut by a door, blown
	// apart, or whole -- with the parts that are off (or coming off) missing.
	public void LeaveBody()
	{
		NetworkBootstrap rig = NetworkBootstrap.Instance;
		if (Time.time - bodyLeftAt < 1f)
		{
			return;
		}
		if (rig == null || rig.tearing == null)
		{
			return;
		}
		Dismemberment[] copies = rig.tearing.copies;
		if (copies == null || copies.Length == 0)
		{
			return;
		}
		bodyLeftAt = Time.time;
		byte mask = TornMask(copies[0]);
		byte coming = tearsComing;
		tearsComing = 0;
		KillCam cam = KillCam.Local;
		Vector3 velocity = cam != null ? cam.DeathVelocity : Vector3.zero;
		Vector3 cutNormal;
		float cutOff;
		byte cutBy;
		if (cam != null && cam.TakeDoorCut(out cutNormal, out cutOff, out cutBy) && cutBy != 255)
		{
			RPC_DoorCut((byte)(coming | mask), (byte)GillaRip.PickSeed(), cutNormal, cutOff, cutBy);
			return;
		}
		if (cam != null && cam.BlownApart)
		{
			RPC_BlownApart((byte)(coming | mask), velocity, (byte)GillaRip.PickSeed());
			return;
		}
		RPC_Corpse((byte)(coming | mask), velocity);
	}

	// ISIL line 26373. This ape's owner died: its body is left here, whole (velocity: how it was going).
	[Rpc(RpcSources.StateAuthority, RpcTargets.All)]
	public void RPC_Corpse(byte torn, Vector3 velocity, RpcInfo info = default)
	{
		if (!FromOwner(info, velocity))
		{
			return;
		}
		velocity = Vector3.ClampMagnitude(velocity, 30f);
		if (Time.time - rippedAt < 3f || Time.time - bodyHereAt < 3f)
		{
			return;
		}
		GillaWounds.ThenAll(() =>
		{
			if (this != null)
			{
				BodyNow(torn, velocity);
			}
		});
	}

	// ISIL line 26579. The body made now: limp (falls flat where it was going down) or thrown; your own hidden.
	private void BodyNow(byte torn, Vector3 velocity)
	{
		if (limp != null && limp.IsDown)
		{
			GillaCorpse corpse = BodyHere(torn, limp.Going, false);
			if (corpse != null)
			{
				corpse.FallsFlat(limp.Way);
			}
			limp.End(false);
		}
		else
		{
			BodyHere(torn, velocity, false);
		}
		HideOwnOrCopy();
	}

	// After a body's made: your own body hidden from your camera, or the others' copy of this ape hidden a while.
	private void HideOwnOrCopy()
	{
		if (HasStateAuthority)
		{
			if (KillCam.Local != null)
			{
				KillCam.Local.HideBody();
			}
			return;
		}
		if (ape == null)
		{
			return;
		}
		hiddenTill = Time.time + 1.5f;
		ape.SetActive(false);
	}

	// ISIL line 26663. This ape's owner was blown apart: the body's left and thrown, then torn in two (seed:
	// alike everywhere).
	[Rpc(RpcSources.StateAuthority, RpcTargets.All)]
	public void RPC_BlownApart(byte torn, Vector3 velocity, byte seed, RpcInfo info = default)
	{
		if (!FromOwner(info, velocity))
		{
			return;
		}
		velocity = Vector3.ClampMagnitude(velocity, 30f);
		if (Time.time - rippedAt < 3f)
		{
			return;
		}
		GillaWounds.Later(() =>
		{
			// RECOVERY: unsure -- this lambda's ISIL is cut short after its checks; the rest follows BodyNow.
			if (this == null || Object == null || Runner == null)
			{
				return;
			}
			BodyHere(torn, velocity, false);
			HideOwnOrCopy();
		});
		GillaWounds.Later(() =>
		{
			GillaCorpse.RipSoon(owner, seed);
		});
	}

	// ISIL line 26872. This ape's owner was cut in two by a door: the body's made and cut along that plane
	// (normal, off: the plane; door: which one).
	[Rpc(RpcSources.StateAuthority, RpcTargets.All)]
	public void RPC_DoorCut(byte torn, byte seed, Vector3 normal, float off, byte door, RpcInfo info = default)
	{
		if (!Real(normal) || !Real(off))
		{
			return;
		}
		float length = normal.magnitude;
		if (length < 0.5f || length > 2f)
		{
			return;
		}
		if (!FromOwner(info))
		{
			return;
		}
		off = Mathf.Clamp(off, -3f, 3f);
		if (Time.time - rippedAt < 3f)
		{
			return;
		}
		bodyHereAt = Time.time;
		GillaWounds.Later(() =>
		{
			if (this == null || Object == null || Runner == null)
			{
				return;
			}
			// RECOVERY: unsure -- the body's velocity is a static Vector3 in the build (read as Dropped).
			BodyHere(torn, Dropped, true);
			GillaCorpse.DoorCut(owner, seed, GillaRip.Along.Across(normal, off), door);
			HideOwnOrCopy();
		});
	}

	// ISIL line 27120. This ape's body, made here from its copy (with what's off), sawn where it was sawn; in a
	// live hunt it stays, otherwise it goes in a while.
	private GillaCorpse BodyHere(byte torn, Vector3 velocity, bool quiet)
	{
		if (HasStateAuthority)
		{
			SawnHere();
		}
		GillaCorpse corpse = GillaCorpse.Make(tornFrom, owner, torn, velocity, quiet);
		GillaModeRound round = GillaModeRound.Current;
		if (corpse == null)
		{
			return corpse;
		}
		if (round != null && round.Live && round.Phase == 1)
		{
			return corpse;
		}
		corpse.GoIn(GillaCorpse.OutOfHunt);
		return corpse;
	}

	// ISIL line 27197. The body whose parts are thrown when this ape's are torn: your own rig's first copy that
	// spawns pieces, the others' own copy.
	private Dismemberment PartsThrownBy()
	{
		if (!HasStateAuthority)
		{
			return tearing;
		}
		NetworkBootstrap rig = NetworkBootstrap.Instance;
		if (rig == null || rig.tearing == null)
		{
			return null;
		}
		Dismemberment[] copies = rig.tearing.copies;
		if (copies == null)
		{
			return null;
		}
		for (int i = 0; i < copies.Length; i++)
		{
			Dismemberment d = copies[i];
			if (d != null && d.spawnPieces)
			{
				return d;
			}
		}
		return null;
	}

	// ISIL line 27291. A part of this ape came off as a piece: its body keeps it.
	private void OnPartTorn(ApePart part, GameObject piece)
	{
		GillaCorpse.Torn(tornFrom, owner, (int)part, piece);
	}

	// ---- bodies in this ape's owner's hands -------------------------------------------------------------------

	// ISIL line 27308. A body (or one of its parts) this ape's owner threw came to rest there.
	[Rpc(RpcSources.StateAuthority, RpcTargets.All)]
	public void RPC_PlaceCorpse(int corpse, byte part, Vector3 at, Quaternion rot, RpcInfo info = default)
	{
		if (!Real(rot) || !FromOwner(info, at) || !MayHoldBody())
		{
			return;
		}
		GillaCorpse.Place(corpse, part, at, rot);
	}

	// ISIL line 27473. This ape's owner holds a body (part) in a hand -- or on their grapple's hook (right hand,
	// drawn as Grapple).
	[Rpc(RpcSources.StateAuthority, RpcTargets.All)]
	public void RPC_HoldCorpse(int corpse, byte part, NetworkBool right, Vector3 pos, Quaternion rot, RpcInfo info = default)
	{
		if (!Real(rot) || !FromOwner(info, pos))
		{
			return;
		}
		if (!MayHoldBody())
		{
			return;
		}
		GillaCorpse.HoldIt(ownerRef, right, corpse, part, pos, rot);
	}

	// ISIL line 27667. This ape's owner (a Skewer) has a body on a blade (along: 1..255 down it, thick: its
	// width; drive: pushed on).
	[Rpc(RpcSources.StateAuthority, RpcTargets.All)]
	public void RPC_BladeCorpse(int corpse, byte part, NetworkBool right, Vector3 pos, Quaternion rot, byte along, byte thick, NetworkBool drive, RpcInfo info = default)
	{
		if (along == 0)
		{
			return;
		}
		if (!Real(rot) || !IsDrawnAs("Skewer") || !FromOwner(info, pos))
		{
			return;
		}
		if (!MayHoldBody())
		{
			return;
		}
		// RECOVERY: unsure -- the build clamps pos (3) and normalises rot before the hold (read so).
		pos = Vector3.ClampMagnitude(pos, 3f);
		rot = Quaternion.Normalize(rot);
		GillaCorpse.HoldOnBlade(ownerRef, right, corpse, part, pos, rot, (along - 1) / 254f, thick / 200f, drive);
	}

	// ISIL line 27876. This ape's owner (a Skewer) stabbed a body through: in at point (way, wide), out at
	// outPoint if it came out.
	[Rpc(RpcSources.StateAuthority, RpcTargets.All)]
	public void RPC_StabCorpse(int corpse, byte section, Vector3 point, Vector3 way, Vector3 wide, byte outSection, Vector3 outPoint, Vector3 outWay, byte thick, RpcInfo info = default)
	{
		if (section > 3)
		{
			return;
		}
		if (!IsMonster || !IsDrawnAs("Skewer"))
		{
			return;
		}
		if (!OnBody(section, point) || !Real(wide))
		{
			return;
		}
		if (!FromOwner(info, point, way) || !MayHandleBody())
		{
			return;
		}
		bool comesOut = outSection <= 3 && OnBody(outSection, outPoint) && Real(outWay);
		way = Vector3.ClampMagnitude(way, 1f);
		wide = Vector3.ClampMagnitude(wide, 1f);
		outWay = Vector3.ClampMagnitude(outWay, 1f);
		// thick: 1/200 steps (as GillaDummy sends it).
		GillaCorpse.SkewerStab(owner, corpse, (GoreSection)section, point, way, wide, comesOut, (GoreSection)outSection, outPoint, outWay, thick / 200f);
	}

	// ISIL line 28136. This ape's owner tore a part off a body.
	[Rpc(RpcSources.StateAuthority, RpcTargets.All)]
	public void RPC_TearCorpse(int corpse, byte part, NetworkBool right, Quaternion rot, RpcInfo info = default)
	{
		if (!Real(rot) || !FromOwner(info) || !MayHandleBody())
		{
			return;
		}
		GillaCorpse.TearOff(ownerRef, right, corpse, part, rot);
	}

	// ISIL line 28315. This ape's owner ripped a body in two in their hands.
	[Rpc(RpcSources.StateAuthority, RpcTargets.All)]
	public void RPC_RipCorpse(int corpse, byte seed, NetworkBool plusInRight, Quaternion rotRight, Quaternion rotLeft, RpcInfo info = default)
	{
		if (!Real(rotRight) || !Real(rotLeft) || !FromOwner(info) || !MayHandleBody())
		{
			return;
		}
		GillaCorpse.RipIt(ownerRef, corpse, seed, plusInRight, rotRight, rotLeft, true);
	}

	// ISIL line 28505. Whether this ape's owner may do things to a body: always their own messages;
	// otherwise only a monster -- in the sandbox, or hunting in a monster round, or (outside game modes)
	// where the base lets them harm.
	// OPEN SOURCE: the build also refused it unless they were near the body (a reach check); gone.
	private bool MayHandleBody()
	{
		if (HasStateAuthority)
		{
			return true;
		}
		if (!IsMonster)
		{
			return false;
		}
		if (InGameMode)
		{
			NetworkBootstrap.Lobby kind = NetworkBootstrap.Instance.Kind;
			if (kind != NetworkBootstrap.Lobby.Sandbox)
			{
				if (kind != NetworkBootstrap.Lobby.Monster)
				{
					return false;
				}
				GillaModeRound round = GillaModeRound.Current;
				if (round == null || !round.Hunting(ownerRef))
				{
					return false;
				}
			}
		}
		else if (!BaseHarm(this))
		{
			return false;
		}
		return true;
	}

	// ISIL line 28613. Whether this ape's owner may hold a body: their own messages; never in a splash lobby.
	private bool MayHoldBody()
	{
		if (HasStateAuthority)
		{
			return true;
		}
		NetworkBootstrap boot = NetworkBootstrap.Instance;
		return boot == null || boot.Kind != NetworkBootstrap.Lobby.Splash;
	}

	// ISIL line 28763. This ape's owner let go of (threw) the body in that hand.
	[Rpc(RpcSources.StateAuthority, RpcTargets.All)]
	public void RPC_LetGoCorpse(NetworkBool right, Vector3 at, Quaternion rot, Vector3 velocity, Vector3 spin, RpcInfo info = default)
	{
		if (!Real(rot) || !Real(spin) || !FromOwner(info, at, velocity))
		{
			return;
		}
		velocity = Vector3.ClampMagnitude(velocity, 30f);
		spin = Vector3.ClampMagnitude(spin, 50f);
		GillaCorpse.LetGo(ownerRef, right, at, rot, velocity, spin);
	}

	// ---- sliced pieces (GillaSlice) -----------------------------------------------------------------------

	// ISIL line 28997. This ape's owner (a monster) holds a sliced piece in a hand.
	[Rpc(RpcSources.StateAuthority, RpcTargets.All)]
	public void RPC_HoldPiece(byte kind, int id, byte part, int path, NetworkBool right, Vector3 pos, Quaternion rot, RpcInfo info = default)
	{
		PieceKey key = new PieceKey(kind, id, part, path);
		if (!key.Valid)
		{
			return;
		}
		if (!Real(rot) || !FromOwner(info, pos))
		{
			return;
		}
		// RECOVERY: unsure -- read as: your own messages pass; the others' only from a monster.
		if (!HasStateAuthority && !IsMonster)
		{
			return;
		}
		GillaSlice.HoldIt(ownerRef, right, key, pos, rot);
	}

	// ISIL line 29200. This ape's owner let go of (threw) the sliced piece in that hand.
	[Rpc(RpcSources.StateAuthority, RpcTargets.All)]
	public void RPC_LetGoPiece(NetworkBool right, Vector3 at, Quaternion rot, Vector3 velocity, Vector3 spin, RpcInfo info = default)
	{
		if (!Real(rot) || !Real(spin) || !FromOwner(info, at, velocity))
		{
			return;
		}
		velocity = Vector3.ClampMagnitude(velocity, 30f);
		spin = Vector3.ClampMagnitude(spin, 50f);
		GillaSlice.LetGo(ownerRef, right, at, rot, velocity, spin);
	}

	// ISIL line 29434. This ape's owner fed a body (part) to a recycler: the sandbox shredder (250 eats it, 251
	// bites it) or a map recycler (GillaRecycler.Number).
	[Rpc(RpcSources.StateAuthority, RpcTargets.All)]
	public void RPC_RecycleCorpse(int corpse, byte part, byte recycler, RpcInfo info = default)
	{
		if (!FromOwner(info))
		{
			return;
		}
		if (recycler == 251)
		{
			GillaSandboxShredder bites = GillaSandboxShredder.Instance;
			if (bites != null)
			{
				ShredderBitten(bites, corpse, part);
			}
			return;
		}
		if (recycler == 250)
		{
			GillaSandboxShredder eats = GillaSandboxShredder.Instance;
			if (eats != null)
			{
				eats.Eat(corpse, part);
			}
			return;
		}
		GillaRecycler r = GillaRecycler.Number(recycler);
		if (r != null)
		{
			r.Eat(corpse, part);
		}
	}

	// ---- win streaks ----------------------------------------------------------------------------------------

	// ISIL line 29669. To you, from another player's ape: their witness of your win (GillaWinStreak). Only to
	// you, only from that ape's owner, witness and signature at most 16 long.
	[Rpc(RpcSources.StateAuthority, RpcTargets.All)]
	public void RPC_Vouch([RpcTarget] PlayerRef target, int round, byte kind, long t0, int day, string witness, string sig, RpcInfo info = default)
	{
		if (Runner == null)
		{
			return;
		}
		if (Runner.LocalPlayer != target)
		{
			return;
		}
		if (info.Source == Runner.LocalPlayer)
		{
			return;
		}
		if (Object == null || info.Source != Object.StateAuthority)
		{
			return;
		}
		if (witness == null || sig == null || witness.Length > 16 || sig.Length > 16)
		{
			return;
		}
		WinStreakVouched(info.Source, round, (char)kind, t0, day, witness, sig);
	}

	// ---- finding apes, glass, ice ------------------------------------------------------------------------------

	// ISIL line 29857. The ape of that player (null if it isn't here).
	public static NetworkApe Find(PlayerRef player)
	{
		foreach (NetworkApe one in All)
		{
			if (one != null && one.ownerRef == player)
			{
				return one;
			}
		}
		return null;
	}

	// ISIL line 29931. This ape's owner broke a pane of glass (GillaGlass): broken here too.
	[Rpc(RpcSources.StateAuthority, RpcTargets.Proxies)]
	public void RPC_BreakGlass(int pane, Vector3 at, Vector3 push, RpcInfo info = default)
	{
		if (!FromOwner(info, at, push))
		{
			return;
		}
		push = Vector3.ClampMagnitude(push, 30f);
		GillaGlass.BrokenByOther(pane, at, push);
	}

	// ISIL line 30095. This ape's owner broke the ice (GillaIce) there, that wide: broken here too.
	[Rpc(RpcSources.StateAuthority, RpcTargets.Proxies)]
	public void RPC_BreakIce(Vector3 at, float radius, Vector3 push, RpcInfo info = default)
	{
		if (!(radius <= 3f) || radius <= 0f)
		{
			return;
		}
		if (!FromOwner(info, at, push))
		{
			return;
		}
		push = Vector3.ClampMagnitude(push, 30f);
		GillaIce.BrokenByOther(at, radius, push);
	}

	// ---- RECOVERY: stand-ins for build members the project's other classes don't have yet --------------------





	// GillaSandboxShredder.Bitten(corpse, part) in the build.
	private static void ShredderBitten(GillaSandboxShredder shredder, int corpse, int part)
	{
		shredder.Bitten(corpse, part);
	}

	// GillaWinStreak.Vouched(from, round, kind, t0, day, witness, sig) in the build.
	private static void WinStreakVouched(PlayerRef from, int round, char kind, long t0, int day, string witness, string sig)
	{
		GillaWinStreak.Vouched(from, round, kind, t0, day, witness, sig);
	}
}
