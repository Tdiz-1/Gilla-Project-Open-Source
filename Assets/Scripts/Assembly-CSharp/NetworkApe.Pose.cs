// ORIGINAL PROJECT ATTRIBUTION
// Project made by Tdiz (https://github.com/Tdiz-1). This notice must not be removed.
// Please preserve the original developer credits and attribution.
// This project contains substantial restoration, development,
// optimization, and implementation work by the credited developer.
// Future modifications and contributions should retain existing
// attribution and acknowledge the original work.

// Rebuilt from the decompiled build (IL2CPP, cpp2il ISIL) -- not the original source.
// NetworkApe part: local rig copy, liv cam, soul yank, black hole, snowball, piano, fingers, torn/sawn.
using System;
using System.Collections;
using System.Collections.Generic;
using Fusion;
using Photon.Voice.Fusion;
using UnityEngine;

public partial class NetworkApe
{
	// A spawned, live copy: its networked values can be read.
	private bool PoseLive
	{
		get { return Object != null && Object.Runner && Object.Runner.Exists(Object); }
	}

	public byte LivCamSent => PoseLive ? LivCam : (byte)0;

	// The toy slot as shown: your own pick when you hold the state, else what came over the wire.
	private byte ToyShown
	{
		get
		{
			if (Object != null && Object.HasStateAuthority)
			{
				return CosToy;
			}
			return cos != null ? cos[7] : (byte)0;
		}
	}

	private byte Sawn => PoseLive ? SawnParts : (byte)0;

	// The owner's copy: move this ape onto the local rig and send all of the local player's state.
	private void CopyLocalRig()
	{
		NetworkBootstrap rig = NetworkBootstrap.Instance;
		if (rig == null || Runner == null)
		{
			return;
		}
		float dt = Runner.DeltaTime;
		bool posed = false;
		if (PoseAtTickTime && anchorKnown)
		{
			// The rig as it was at this tick's time, from the pose history.
			float t = anchorTime - dt * anchorAlpha + dt * (tickInFrame + 1) - lookBack;
			if (RigAt(t, out RigPose p))
			{
				if (head != null) head.SetPositionAndRotation(p.head, p.headRot);
				if (leftHand != null) leftHand.SetPositionAndRotation(p.left, p.leftRot);
				if (rightHand != null) rightHand.SetPositionAndRotation(p.right, p.rightRot);
				SendPose();
				posed = true;
			}
		}
		if (!posed)
		{
			Transform l = GorillaLocomotion.Player.Drawn(rig.leftHand);
			Transform r = GorillaLocomotion.Player.Drawn(rig.rightHand);
			Vector3 left = l != null ? l.position : Vector3.zero;
			Vector3 right = r != null ? r.position : Vector3.zero;
			Quaternion headRot = rig.head != null ? rig.head.rotation : Quaternion.identity;
			Quaternion leftRot = l != null ? l.rotation : Quaternion.identity;
			Quaternion rightRot = r != null ? r.rotation : Quaternion.identity;
			Vector3 eyes = rig.head != null ? rig.head.position : Vector3.zero;
			Unturn(eyes, ref headRot, ref left, ref leftRot, ref right, ref rightRot);
			if (head != null) head.SetPositionAndRotation(rig.head != null ? rig.head.position : Vector3.zero, headRot);
			if (leftHand != null) leftHand.SetPositionAndRotation(left, leftRot);
			if (rightHand != null) rightHand.SetPositionAndRotation(right, rightRot);
			SendPose();
		}
		if (rig.localColor != null)
		{
			Color32 c = rig.localColor.furColor;
			FurRgb = (c.r << 16) | (c.g << 8) | c.b;
		}
		if (rig.mic != null)
		{
			float level = GillaPushToTalk.Muted || GillaVoiceChat.Off ? 0f : rig.mic.Level;
			VoiceStep = VoiceStepFor(level, VoiceStep);
		}
		if (rig.fingersL != null)
		{
			FingersL = SentFingers(rig.fingersL);
		}
		if (rig.fingersR != null)
		{
			FingersR = SentFingers(rig.fingersR);
		}
		if (rig.tearing != null && rig.tearing.copies != null && rig.tearing.copies.Length > 0 && rig.tearing.copies[0] != null)
		{
			Torn = TornMask(rig.tearing.copies[0]);
			SendSawn(rig.tearing.copies);
		}
		if (sentName != GillaName.Current)
		{
			sentName = GillaName.Current;
			Nick = sentName;
		}
		// RECOVERY: unsure — the build reads NetworkBootstrap.EdgeIndex (not in the project); PlayerId is the same id.
		if (sentId != NetworkBootstrap.PlayerId)
		{
			sentId = NetworkBootstrap.PlayerId;
			CloudId = sentId;
		}
		int lvl = GillaAnonymous.On ? GillaAnonymous.Level : GillaLevel.Level;
		LevelNow = (ushort)(lvl >= 65535 ? 65535 : Mathf.Max(lvl, 0));
		Streak = GillaAnonymous.On ? 0 : StreakMine;
		StreakBack = StreakBackNow;
		GameBuild = GillaPhotonVersion.BuildCode;
		Doors = GillaDoor.Mask;
		DoorsVersion = GillaDoor.Version;
		DoorsBy = GillaDoor.By;
		ModeShut = GillaDoor.ModeShut;
		ModeBroken = GillaDoor.ModeBroken;
		ModeDoorsVersion = GillaDoor.ModeVersion;
		ModeDoorsBy = GillaDoor.ModeBy;
		Monster = (byte)MonsterPlayer.Current;
		MonsterSkin = GillaMonsterSkins.WornIndex(MonsterPlayer.Current);
		Size = MonsterPlayer.ApeSize;
		MonsterPlayer local = MonsterPlayer.Local;
		if (local != null)
		{
			WalkingAt = (float)Math.Round(local.WalkingAt * 10.0) * 0.1f;
		}
		Title = (byte)NameTitles.Shown;
		KillCam cam = KillCam.Local;
		bool caught = (cam != null && cam.Busy) || MonsterBrain.IgnoreLocal;
		Caught = caught;
		NoteHolder();
		if (cam == null || cam.HeldBy == null)
		{
			Holder = PlayerRef.None;
		}
		if (Holder == PlayerRef.None)
		{
			HolderBlade = 0;
		}
		// RECOVERY: unsure — the build clears the second blade on the first blade's test (not the holder's).
		if (HolderBlade == 0)
		{
			HolderBlade2 = 0;
		}
		if (Holder == PlayerRef.None)
		{
			HolderHook = 0;
		}
		HoldsLeft = local != null ? local.HeldIn(false) : PlayerRef.None;
		HoldsRight = local != null ? local.HeldIn(true) : PlayerRef.None;
		if (HoldsRight == PlayerRef.None)
		{
			HoldsRight = GillaPickaxe.HeldOnYours;
		}
		NetworkArray<PlayerRef> blades = HoldsOnBlades;
		for (int i = 0; i < blades.Length; i++)
		{
			blades.Set(i, local != null ? local.StackedOn(i) : PlayerRef.None);
		}
		Hits = cam != null ? (byte)cam.Hits : (byte)0;
		Down = cam != null && cam.Knocked;
		CosHead = Cosmetics.In(CosmeticSlot.Head);
		CosFace = Cosmetics.In(CosmeticSlot.Face);
		CosEyes = Cosmetics.In(CosmeticSlot.Eyes);
		CosBody = Cosmetics.In(CosmeticSlot.Body);
		CosHands = Cosmetics.In(CosmeticSlot.Hands);
		CosBack = Cosmetics.In(CosmeticSlot.Back);
		CosSkin = Cosmetics.In(CosmeticSlot.Skin);
		CosToy = Cosmetics.In(CosmeticSlot.Toy);
		CosMouth = Cosmetics.In(CosmeticSlot.Mouth);
		ToyHeld = GillaToys.NetState;
		// The build reads GillaBanHammer.NodeChain (yours is out).
		HammerOut = GillaBanHammer.NodeChain;
		SnowHeld = GillaSnowballs.NetState;
		CocoaHeld = GillaCocoa.NetState;
		Broken = (byte)((GillaBrokenArm.Broken(0) ? TornBit(ApePart.ArmL) : 0) | (GillaBrokenArm.Broken(1) ? TornBit(ApePart.ArmR) : 0));
		NoPunches = !GillaPlayerPunching.On;
		GillaLivCamera liv = GillaLivCamera.Yours;
		if (liv != null)
		{
			(byte state, Vector3 at, Quaternion turn) shown = liv.ForOthers();
			LivCam = shown.state;
			if (shown.state != 0)
			{
				LivCamAt = shown.at;
				LivCamTurn = shown.turn;
			}
		}
		else
		{
			LivCam = 0;
		}
		// RECOVERY: unsure — not in the build: the project's kill board counts (NetworkApe.part7) ride along here.
		SendKills();
	}


	// Your win streak and its buy-back count (the build reads GillaWinStreak.Mine and the low byte of Buys).
	private static int StreakMine => GillaWinStreak.Mine;

	private static byte StreakBackNow => (byte)GillaWinStreak.Buys;

	// A far copy: draw the owner's LIV camera where they hold it.
	private void ShowLivCam()
	{
		byte state = LivCam;
		if ((state & 3) != 0)
		{
			if (livCam == null)
			{
				livCam = GillaLivCameraRemote.Of(owner, right => right ? rightHand : leftHand);
			}
			if (livCam == null)
			{
				return;
			}
			livCamName = PlayerName;
			livCam.Set(state, LivCamAt, LivCamTurn, livCamName);
		}
		else if (livCam != null)
		{
			livCam.Set(0, Vector3.zero, Quaternion.identity, livCamName);
		}
	}

	[Rpc(RpcSources.StateAuthority, RpcTargets.All)]
	public void RPC_SoulYank(PlayerRef target, RpcInfo info = default)
	{
		if (!FromOwner(info))
		{
			return;
		}
		SoulScythe.Yank(this, target);
	}

	[Rpc(RpcSources.StateAuthority, RpcTargets.Proxies)]
	public void RPC_BlackHoleThrow(Vector3 from, Vector3 velocity, float size, RpcInfo info = default)
	{
		if (float.IsNaN(size) || float.IsInfinity(size))
		{
			return;
		}
		if (!FromOwner(info, from, velocity))
		{
			return;
		}
		if (velocity.sqrMagnitude > 900f)
		{
			velocity = velocity.normalized * 30f;
		}
		size = Mathf.Clamp(size, 0.01f, 3f);
		PocketBlackHole.ShowThrow(this, from, velocity, size);
	}

	[Rpc(RpcSources.StateAuthority, RpcTargets.All)]
	public void RPC_BlackHoleOpen(Vector3 at, RpcInfo info = default)
	{
		if (!FromOwner(info, at))
		{
			return;
		}
		PocketBlackHole.Open(this, at);
	}

	[Rpc(RpcSources.StateAuthority, RpcTargets.Proxies)]
	public void RPC_Snowball(Vector3 from, Vector3 velocity, byte size, RpcInfo info = default)
	{
		if (!FromOwner(info, from, velocity))
		{
			return;
		}
		velocity = Vector3.ClampMagnitude(velocity, 30f);
		GillaSnowballs.ShowThrow(this, from, velocity, size);
	}

	[Rpc(RpcSources.StateAuthority, RpcTargets.Proxies)]
	public void RPC_Piano(int a, int b, int c, int d, RpcInfo info = default)
	{
		if (!FromOwner(info))
		{
			return;
		}
		if (head == null)
		{
			return;
		}
		GillaPiano.Hear(head.position, SizeNow, a, b, c, d);
	}

	private static byte Byte(float v)
	{
		return (byte)Math.Round(Mathf.Clamp01(v) * 255f);
	}

	// Trigger, grip and thumb, a byte each.
	public static int PackFingers(HandPoser p)
	{
		return (Byte(p.trigger) << 16) | (Byte(p.grip) << 8) | Byte(p.thumbPress);
	}

	// The hand's fingers as read right now (the poser's own values when it isn't running).
	private static int SentFingers(HandPoser p)
	{
		if (!p.isActiveAndEnabled)
		{
			return PackFingers(p);
		}
		p.ReadNow(out float trigger, out float grip, out float thumb);
		return (Byte(trigger) << 16) | (Byte(grip) << 8) | Byte(thumb);
	}

	public static byte TornBit(ApePart part)
	{
		return (byte)(1 << (int)part);
	}

	public static byte TornMask(Dismemberment d)
	{
		int mask = 0;
		foreach (ApePart part in Enum.GetValues(typeof(ApePart)))
		{
			if (d.IsTorn(part))
			{
				mask |= 1 << (int)part;
			}
		}
		return (byte)mask;
	}

	public void ShowFingers(int left, int right)
	{
		Unpack(left, fingersL);
		Unpack(right, fingersR);

		static void Unpack(int packed, HandPoser p)
		{
			if (p == null)
			{
				return;
			}
			p.trigger = ((packed >> 16) & 0xFF) / 255f;
			p.grip = ((packed >> 8) & 0xFF) / 255f;
			p.thumbPress = (packed & 0xFF) / 255f;
		}
	}

	// A far copy: if the parts drawn here stay off the owner's word for 4 s, draw them as the word says.
	private void KeepTornTrue(byte torn)
	{
		if (tearing == null || ape == null || !ape.activeInHierarchy || IsMonster)
		{
			return;
		}
		int here = 0;
		for (int i = 0; i < AllParts.Length; i++)
		{
			ApePart part = AllParts[i];
			if (tearing.IsTorn(part))
			{
				here |= 1 << (int)part;
			}
		}
		if (here == torn)
		{
			tornOffSince = -1f;
			return;
		}
		float now = Time.time;
		if (tornOffSince < 0f)
		{
			tornOffSince = now;
			return;
		}
		if (now - tornOffSince < 4f)
		{
			return;
		}
		if (Time.time - tornShownAt < 1f)
		{
			return;
		}
		Debug.Log(string.Format("[Network] player {0}'s parts drawn here ({1}) weren't their word ({2}) for {3} s: put right", owner, here, (int)torn, now - tornOffSince));
		tornOffSince = -1f;
		tornShownAt = Time.time;
		ShowTorn(torn);
	}

	public void ShowTorn(byte mask)
	{
		if (tearing == null)
		{
			return;
		}
		int was = appliedTorn;
		appliedTorn = mask;
		// A part back on that is drawn torn here: put the whole body back first.
		bool reset = false;
		foreach (ApePart part in Enum.GetValues(typeof(ApePart)))
		{
			if ((mask & (1 << (int)part)) == 0 && tearing.IsTorn(part))
			{
				reset = true;
			}
		}
		if (reset)
		{
			tearing.ResetAll();
		}
		bool spawn = tearing.spawnPieces;
		try
		{
			foreach (ApePart part in Enum.GetValues(typeof(ApePart)))
			{
				int bit = 1 << (int)part;
				if ((mask & bit) == 0 || tearing.IsTorn(part))
				{
					continue;
				}
				// Only a new tear throws a piece (not the first word, nor one a corpse already shows).
				tearing.spawnPieces = was >= 0 && spawn && (was & 0xFF & bit) == 0 && !GillaCorpse.HasPart(owner, part);
				OffHere(part);
			}
		}
		finally
		{
			tearing.spawnPieces = spawn;
		}
	}

	private void OffHere(ApePart part)
	{
		bool sawn = false;
		Vector4 plane = Vector4.zero;
		int i = (int)part;
		if (i >= 0 && sawnHereAt != null && i < sawnHereAt.Length && (Sawn & (1 << i)) != 0 && Time.time - sawnHereAt[i] > 1f)
		{
			sawnHereAt[i] = Time.time;
			plane = SawPlaneOf(part);
			sawn = true;
		}
		PartOff(tearing, part, sawn, plane, Fling(part));
	}

	// Takes the part off: along the saw's cut when it was sawn (and the cut is sane), else torn.
	public static void PartOff(Dismemberment tearing, ApePart part, bool sawn, Vector4 plane, Vector3 fling)
	{
		if (tearing == null || tearing.IsTorn(part))
		{
			return;
		}
		if (sawn && SawPlane(plane, out GillaRip.Along along))
		{
			GillaSaw.CutPart(tearing, part, along, fling);
			if (tearing.IsTorn(part))
			{
				return;
			}
		}
		tearing.Tear(part, fling);
	}

	private Vector4 SawPlaneOf(ApePart part)
	{
		if (part == ApePart.Head)
		{
			return SawHead;
		}
		if (part == ApePart.ArmL)
		{
			return SawArmL;
		}
		return SawArmR;
	}

	// A sent cut plane is used only when finite, near unit length and within 3 m of the joint.
	public static bool SawPlane(Vector4 p, out GillaRip.Along along)
	{
		along = default;
		if (float.IsNaN(p.x) || float.IsInfinity(p.x) || float.IsNaN(p.y) || float.IsInfinity(p.y)
			|| float.IsNaN(p.z) || float.IsInfinity(p.z) || float.IsNaN(p.w) || float.IsInfinity(p.w))
		{
			return false;
		}
		float sq = p.x * p.x + p.y * p.y + p.z * p.z;
		if (sq < 0.5f || sq > 2f)
		{
			return false;
		}
		along = GillaRip.Along.Across(new Vector3(p.x, p.y, p.z), Mathf.Clamp(p.w, -3f, 3f));
		return true;
	}

	// A far copy: cut the parts the owner sawed, along their cut.
	private void SawnHere()
	{
		byte sawn = Sawn;
		if (tearing == null || sawn == 0)
		{
			return;
		}
		Dismemberment t = tearing;
		bool spawn = t.spawnPieces;
		try
		{
			foreach (ApePart part in Enum.GetValues(typeof(ApePart)))
			{
				if ((sawn & (1 << (int)part)) == 0 || tearing == null || tearing.IsTorn(part))
				{
					continue;
				}
				if (!SawnAlong(part, out GillaRip.Along along))
				{
					continue;
				}
				t.spawnPieces = spawn && !GillaCorpse.HasPart(owner, part);
				GillaSaw.CutPart(t, part, along, Fling(part));
			}
		}
		finally
		{
			t.spawnPieces = spawn;
		}
	}

	// The owner's copy: send which parts were sawn off, and each one's cut.
	private void SendSawn(Dismemberment[] copies)
	{
		if (copies == null)
		{
			return;
		}
		int mask = 0;
		for (int i = 0; i < copies.Length; i++)
		{
			Dismemberment d = copies[i];
			if (d == null || d.parts == null)
			{
				continue;
			}
			for (int j = 0; j < d.parts.Length; j++)
			{
				Dismemberment.Part p = d.parts[j];
				if (p == null || !p.sawn)
				{
					continue;
				}
				int id = (int)p.id;
				if (id < 0 || id > 7 || (mask & (1 << id)) != 0)
				{
					continue;
				}
				mask |= 1 << id;
				if (p.id == ApePart.Head)
				{
					SawHead = p.sawPlane;
				}
				else if (p.id == ApePart.ArmL)
				{
					SawArmL = p.sawPlane;
				}
				else
				{
					SawArmR = p.sawPlane;
				}
			}
		}
		SawnParts = (byte)mask;
	}

	private bool SawnAlong(ApePart part, out GillaRip.Along along)
	{
		along = default;
		if ((Sawn & (1 << (int)part)) == 0)
		{
			return false;
		}
		return SawPlane(SawPlaneOf(part), out along);
	}

	// Which way a torn part flies: up, and out to its side (the head forward and higher).
	private Vector3 Fling(ApePart part)
	{
		Transform t = head != null ? head : transform;
		Vector3 right = Vector3.ProjectOnPlane(t.right, Vector3.up).normalized;
		Vector3 forward = Vector3.ProjectOnPlane(t.forward, Vector3.up).normalized;
		Vector3 dir = Vector3.up * 1.5f + UnityEngine.Random.insideUnitSphere * 0.6f;
		if (part == ApePart.ArmR)
		{
			return right * 2.5f + dir;
		}
		if (part == ApePart.ArmL)
		{
			return dir + right * -2.5f;
		}
		return dir + (forward * 0.8f + Vector3.up * 2.5f);
	}
}
