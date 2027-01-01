// ORIGINAL PROJECT ATTRIBUTION
// Project made by Tdiz (https://github.com/Tdiz-1). This notice must not be removed.
// Please preserve the original developer credits and attribution.
// This project contains substantial restoration, development,
// optimization, and implementation work by the credited developer.
// Future modifications and contributions should retain existing
// attribution and acknowledge the original work.

// Rebuilt from the decompiled build (IL2CPP, cpp2il ISIL) -- not the original source.
// NetworkApe part: properties, spawn/despawn, catch checks (build ISIL order).
using System;
using System.Collections;
using System.Collections.Generic;
using Fusion;
using Photon.Voice.Fusion;
using UnityEngine;

public partial class NetworkApe
{
	public static NetworkApe Local { get; private set; }

	public bool IsLocal => GrpALive && GrpAAuth;

	public PlayerRef Owner => ownerRef;

	public bool IsMonster
	{
		get
		{
			if (!GrpALive || Monster == 0) return false;
			if (GrpAAuth || MonsterHere) return true;
			return OwnerOnServer.GetValueOrDefault();
		}
	}

	public int MonsterId => GrpALive ? Monster : 0;

	public int BuildSaid => GrpALive ? GameBuild : 0;

	// Whether this ape is the hunt's monster in the round running here.
	private bool MonsterHere
	{
		get
		{
			NetworkBootstrap boot = NetworkBootstrap.Instance;
			if (boot == null) return false;
			if (boot.Kind == NetworkBootstrap.Lobby.Sandbox) return true;
			if (boot.Kind != NetworkBootstrap.Lobby.Monster) return false;
			GillaModeRound r = GillaModeRound.Current;
			if (r == null || !r.Live) return false;
			if (r.Phase != 1 && r.Phase != 2) return false;
			return r.Players.TryGet(ownerRef, out byte b) && b == 3;
		}
	}

	private byte MonsterShown => IsMonster ? MonsterAllowed(Monster) : (byte)0;

	public MonsterAvatar MonsterBody => monsterBody;

	public CosmeticWearer Wearer => wearer;

	public bool Busy
	{
		get
		{
			if (!GrpALive || !Caught) return false;
			return true;
		}
	}

	public GillaHeldApe Drawn => drawn;

	public GillaLimp Limp => limp;

	public bool DownSaid
	{
		get
		{
			if (!GrpALive) return false;
			return Down;
		}
	}

	public bool DownHere => DownSaid || (limp != null && limp.IsDown);

	public bool LetGoHere => drawn != null && drawn.Falling;

	// Where the holder holds this ape: a blade, the grapple hook, or the holder's hand.
	public Transform HolderHand
	{
		get
		{
			if (!GrpALive || Holder == PlayerRef.None || Holder == Runner.LocalPlayer)
			{
				hookNamed = false;
				return null;
			}
			NetworkApe by = Find(Holder);
			if (by == null)
			{
				hookNamed = false;
				return null;
			}
			SkewerBlades b = HolderBlade != 0 ? SkewerBlades.Of(by) : null;
			if (b != null && b.Has(HolderRight))
			{
				float along = (HolderBlade - 1) / 254f;
				if (bladeDrawnFrame != Time.frameCount)
				{
					if (Time.frameCount - bladeDrawnFrame <= 3)
					{
						along = bladeDrawn + (along - bladeDrawn) * Mathf.Clamp01(1f - Mathf.Exp(-18f * Time.deltaTime));
					}
					bladeDrawn = along;
					bladeDrawnFrame = Time.frameCount;
				}
				b.SetAlong(HolderRight, this, bladeDrawn, HolderThick / 200f);
				return b.Point(HolderRight, this);
			}
			if (HolderHook != 0 && HolderRight && head != null)
			{
				if (OnHookByWord(by))
				{
					GrappleHook g = GrappleHook.Of(by);
					Transform p = g != null ? g.Hold(this, head.position - HolderEyes) : null;
					if (p != null)
					{
						KeepHookLeft(p);
						return p;
					}
					return by.HandOf(HolderRight);
				}
				if (hookLeftKept) return LeftOnHook();
				return by.HandOf(HolderRight);
			}
			hookNamed = false;
			return by.HandOf(HolderRight);
		}
	}

	public float HolderAlong => GrpALive && Holder != PlayerRef.None && HolderBlade != 0 ? (HolderBlade - 1) / 254f : -1f;

	public PlayerRef BladeHolder => HolderAlong >= 0f ? Holder : PlayerRef.None;

	public bool BladeHolderRight => HolderAlong >= 0f && HolderRight;

	public float HolderAlong2 => HolderAlong < 0f || HolderBlade2 == 0 ? -1f : (HolderBlade2 - 1) / 254f;

	public Vector3 EyesFromHolder => GrpALive && Real(HolderEyes) ? Vector3.ClampMagnitude(HolderEyes, 2.5f) : Vector3.up * 0.36f;

	public float VoiceLevel => GrpALive ? Mathf.Min(VoiceStep / 31f, 1f) : 0f;

	public int Punches => punches;

	public PlayerRef HolderNow => GrpALive ? Holder : PlayerRef.None;

	public bool SaysNoToPunches => GrpALive && NoPunches;

	// From the eyes down to the middle of neck and chest (where a held ape hangs from).
	public Vector3 MiddleFromEyes
	{
		get
		{
			ApeAvatarDriver d = Driver;
			Transform neck = d != null && d.headBone != null ? d.headBone.parent : null;
			Transform chest = neck != null ? neck.parent : null;
			if (chest != null && d.eyeL != null && d.eyeR != null)
			{
				return (neck.position + chest.position - d.eyeL.position - d.eyeR.position) * 0.5f;
			}
			return Vector3.down * (KillCam.Local != null ? KillCam.Local.heldEyesOver : 0.36f);
		}
	}

	private ApeAvatarDriver Driver
	{
		get
		{
			if (driver == null && ape != null)
			{
				driver = ape.GetComponentInChildren<ApeAvatarDriver>(true);
			}
			return driver;
		}
	}

	public ApeAvatarDriver AvatarDriver => Driver;

	public int PlayerId => owner;

	public string PlayerName
	{
		get
		{
			if (!GrpALive) return "";
			if (GrpAAuth) return Nick.Value;
			return nameShown ?? NameFrom(Nick.Value);
		}
	}

	public string AccountId
	{
		get
		{
			if (!GrpALive) return "";
			NetworkString<_32> id = CloudId;
			if (!id.Equals(accountIdOf))
			{
				accountIdOf = id;
				accountIdText = id.Value;
			}
			return accountIdText;
		}
	}

	public int PlayerLevel
	{
		get
		{
			if (!GrpALive) return 0;
			if (GrpAAuth || levelShown < 0) return LevelNow;
			return levelShown;
		}
	}

	public int DummiesSmashed => GrpALive ? Smashed : 0;

	public int PlayerBuild => GrpALive ? GameBuild : 0;

	public Color32 FurColour
	{
		get
		{
			int rgb = !GrpALive ? 0 : (GrpAAuth || appliedRgb < 0 ? FurRgb : appliedRgb);
			return new Color32((byte)(rgb >> 16), (byte)(rgb >> 8), (byte)rgb, 255);
		}
	}

	public AudioSource VoiceOut
	{
		get
		{
			if (voiceOut == null && head != null)
			{
				Transform t = head.Find("Voice");
				if (t != null) voiceOut = t.GetComponent<AudioSource>();
			}
			return voiceOut;
		}
	}

	public bool MutedHere => mutedHere;

	public bool MutedByModerators => mutedByUs;

	// The id a mute is kept under: the Photon user id when it looks like a PlayFab id, else the cloud account.
	private string MuteAccount
	{
		get
		{
			string u = PhotonUser;
			if (LooksLikePlayFabId(u)) return u;
			if (AccountBound) return AccountId;
			return "";
		}
	}

	public float LastCatchSeen => catchSeen;

	// The tick this ape is drawn at here (NaN for our own ape or when not known).
	public float DrawnTick
	{
		get
		{
			if (!GrpALive || GrpAAuth) return float.NaN;
			if (smoothing != null && GrpASmoothMoment(out float m)) return m;
			if (!PoseMoments(out GillaPoseCodec.Words from, out int fromTick, out GillaPoseCodec.Words to, out int toTick, out float alpha)) return float.NaN;
			if (toTick - fromTick <= 0) return toTick;
			return fromTick + Mathf.Clamp01(alpha) * (toTick - fromTick);
		}
	}

	public float SizeNow => GrpALive ? SizeAllowed(SaneSize(Size)) : 1f;

	private static bool InGameMode => NetworkBootstrap.Instance != null && NetworkBootstrap.Instance.Kind != NetworkBootstrap.Lobby.Regular;

	public static bool InMonsterLobby => NetworkBootstrap.Instance != null && NetworkBootstrap.Instance.Kind == NetworkBootstrap.Lobby.Monster;

	// Spawned and still in the runner.
	private bool GrpALive => GrpALiveOf(this);

	private static bool GrpALiveOf(NetworkApe a)
	{
		if (a == null) return false;
		NetworkObject o = a.Object;
		return o != null && o.Runner && o.Runner.Exists(o);
	}

	// This side has state authority over the ape.
	private bool GrpAAuth => Object != null && Object.HasStateAuthority;

	// The build's smoothing.Drawing / smoothing.Moment: the tick the smoothing draws this ape at.
	private bool GrpASmoothMoment(out float moment)
	{
		if (smoothing != null && smoothing.Drawing)
		{
			moment = smoothing.Moment;
			return true;
		}
		moment = float.NaN;
		return false;
	}

	// RECOVERY: unsure — GillaCloud.CollectDrift(string) is not in the project yet; stand-in does nothing.
	private static void GrpACollectDrift(string user)
	{
	}

	// Least gap between two "not held" words to the same holder (s).
	private const float GrpANotHeldEvery = 0.1f;

	public bool IsTorn(ApePart part)
	{
		return GrpALive && ((tornHere | Torn) & TornBit(part)) != 0;
	}

	public bool IsBroken(ApePart part)
	{
		return GrpALive && ((brokenHere | Broken) & (1 << (int)part)) != 0;
	}

	// Whether the holder's own word says it's this ape on its hook.
	private bool OnHookByWord(NetworkApe by)
	{
		if (by == null || by.Object == null || !GrpALiveOf(by)) return true;
		if (by.HoldsRight == ownerRef)
		{
			hookNamed = true;
			return true;
		}
		return !hookNamed;
	}

	private void KeepHookLeft(Transform point)
	{
		hookLeftAt = point.position;
		hookLeftTurn = point.rotation;
		hookLeftKept = true;
	}

	private Transform LeftOnHook()
	{
		if (hookLeft == null)
		{
			hookLeft = new GameObject("GrappleLeft").transform;
		}
		hookLeft.SetPositionAndRotation(hookLeftAt, hookLeftTurn);
		return hookLeft;
	}

	public bool OnHolderBlade(out Quaternion bladeTurn, out Quaternion bodyTurn)
	{
		bladeTurn = Quaternion.identity;
		bodyTurn = Quaternion.identity;
		if (!GrpALive || Holder == PlayerRef.None || HolderBlade == 0) return false;
		if (!Real(HolderTurn) || !Real(HolderBody)) return false;
		SkewerBlades b = SkewerBlades.Of(Find(Holder));
		if (b == null || !b.Has(HolderRight)) return false;
		bladeTurn = HolderTurn.normalized;
		bodyTurn = HolderBody.normalized;
		return true;
	}

	public float SkewerAlongOn(PlayerRef by, bool right)
	{
		if (!GrpALive || by == PlayerRef.None || Holder != by || HolderRight != right || HolderBlade == 0) return -1f;
		return (HolderBlade - 1) / 254f;
	}

	public float SkewerAlong2On(PlayerRef by, bool right)
	{
		if (!GrpALive || by == PlayerRef.None || Holder != by || HolderRight == right || HolderBlade == 0 || HolderBlade2 == 0) return -1f;
		return (HolderBlade2 - 1) / 254f;
	}

	// The second blade through this ape (the holder's other hand).
	public bool OnHolderBlade2(out Transform point, out Vector3 eyes, out Quaternion took)
	{
		point = null;
		eyes = Vector3.zero;
		took = Quaternion.identity;
		if (!GrpALive || Holder == PlayerRef.None || HolderBlade == 0 || HolderBlade2 == 0) return false;
		if (!Real(HolderEyes2) || !Real(HolderTurn2)) return false;
		SkewerBlades b = SkewerBlades.Of(Find(Holder));
		bool other = !HolderRight;
		if (b == null || !b.Has(other)) return false;
		float along = (HolderBlade2 - 1) / 254f;
		if (blade2Frame != Time.frameCount)
		{
			if (Time.frameCount - blade2Frame <= 3)
			{
				along = blade2Drawn + (along - blade2Drawn) * Mathf.Clamp01(1f - Mathf.Exp(-18f * Time.deltaTime));
			}
			blade2Drawn = along;
			blade2Frame = Time.frameCount;
		}
		if (Holder != Runner.LocalPlayer && !GrpAAuth)
		{
			b.SetAlong(other, this, blade2Drawn, HolderThick / 200f);
		}
		point = b.Point(other, this);
		eyes = Vector3.ClampMagnitude(HolderEyes2, 2.5f);
		took = HolderTurn2.normalized;
		return true;
	}

	// 0..1 along a blade as a byte: 1..255 (0 means no blade).
	public static byte BladeByte(float along)
	{
		return (byte)((int)Math.Round(Mathf.Clamp01(along) * 254f) + 1);
	}

	public Transform HandOf(bool right)
	{
		Transform t = monsterBody != null ? monsterBody.Grip(right) : null;
		if (t != null) return t;
		return right ? rightHand : leftHand;
	}

	// Our ape smashed a sandbox dummy.
	public static void SmashedOne()
	{
		NetworkApe a = Local;
		if (a == null || !GrpALiveOf(a) || !a.GrpAAuth) return;
		if (!GillaSandbox.InSandboxRoom) return;
		if (a.Smashed == ushort.MaxValue) return;
		a.Smashed = (ushort)(a.Smashed + 1);
	}

	private static bool LooksLikePlayFabId(string id)
	{
		if (string.IsNullOrEmpty(id)) return false;
		if ((uint)(id.Length - 12) > 4u) return false;
		for (int i = 0; i < id.Length; i++)
		{
			if (!Uri.IsHexDigit(id[i])) return false;
		}
		return true;
	}

	public override void Spawned()
	{
		QuietTransforms();
		poseFresh = true;
		owner = Object.StateAuthority.PlayerId;
		ownerRef = Object.StateAuthority;
		name = "NetworkApe_Player" + owner.ToString();
		NetworkApe existing = GrpAAuth ? null : Find(ownerRef);
		if (existing != null && existing != this)
		{
			// A second ape from the same player: kept hidden and ignored.
			extra = true;
			name += "_Extra";
			if (ape != null) ape.SetActive(false);
			Debug.LogWarning(string.Format("[Network] player {0} sent a second ape: ignored", owner));
			return;
		}
		All.Add(this);
		tornFrom = PartsThrownBy();
		if (tornFrom != null)
		{
			tornFrom.PartTorn += OnPartTorn;
		}
		if (tornFrom != null) tornFrom.pieceOwner = owner;
		if (tearing != null) tearing.pieceOwner = owner;
		if (GrpAAuth)
		{
			Local = this;
			ape.SetActive(false);
			GillaDoor.NewRoom();
			ComeInWhole();
			CopyLocalRig();
			NetworkBootstrap boot = NetworkBootstrap.Instance;
			if (boot != null && boot.tearing != null)
			{
				Dismemberment[] copies = boot.tearing.copies;
				if (copies != null && copies.Length > 0 && copies[0] != null)
				{
					healedFrom = copies[0];
					healedFrom.PartsReset += Healed;
				}
			}
			GrpACollectDrift(Runner.GetPlayerUserId(Runner.LocalPlayer));
			FreezesMonsters = MonsterBrain.Frozen;
			Invisible = InvisibleHere;
			return;
		}
		GillaRip.Prepare(tearing);
		face.playerId = owner + 100;
		drawn = gameObject.AddComponent<GillaHeldApe>();
		limp = gameObject.AddComponent<GillaLimp>();
		smoothing = GillaPoseSmoothing.For(this);
		RemoteHandHits hits = gameObject.AddComponent<RemoteHandHits>();
		hits.left = leftHand;
		hits.right = rightHand;
		hits.gone = right =>
		{
			ApePart part = right ? ApePart.ArmR : ApePart.ArmL;
			return IsTorn(part) && !GillaWounds.HandStillOn(tearing, part);
		};
		hits.quiet = () => monsterBody != null;
		GameObject wearOn = tearing != null ? tearing.gameObject : ape;
		wearer = wearOn.AddComponent<CosmeticWearer>();
		wearer.backHidden = () => GillaBackpack.WornBy(ownerRef);
		nameTag = MakeNameTag();
		if (nameTag != null)
		{
			nameTag.wearer = wearer;
		}
		Debug.Log(string.Format("[Network] player {0} is here", owner));
	}

	// Joining whole: if the kill cam still shows parts off from before, heal them.
	private static void ComeInWhole()
	{
		NetworkBootstrap boot = NetworkBootstrap.Instance;
		KillCam kc = KillCam.Local;
		if (boot == null || boot.tearing == null) return;
		Dismemberment[] copies = boot.tearing.copies;
		if (copies == null) return;
		if (kc == null || kc.Busy) return;
		if (MonsterPlayer.IsMonster) return;
		for (int i = 0; i < copies.Length; i++)
		{
			Dismemberment c = copies[i];
			if (c != null && c.Off >= 1)
			{
				kc.Heal();
				return;
			}
		}
	}

	public override void Despawned(NetworkRunner runner, bool hasState)
	{
		All.Remove(this);
		if (tornFrom != null)
		{
			tornFrom.PartTorn -= OnPartTorn;
		}
		if (Local == this)
		{
			Local = null;
		}
		if (healedFrom != null)
		{
			healedFrom.PartsReset -= Healed;
		}
		if (monsterBody != null)
		{
			Destroy(monsterBody.gameObject);
		}
		if (hookLeft != null)
		{
			Destroy(hookLeft.gameObject);
		}
		GillaBanHammer.Gone(this);
		GillaSnowballs.Gone(this);
		GillaCocoa.Gone(this);
		if (!GrpAAuth && !extra)
		{
			GillaLivCameraRemote.Drop(owner);
		}
		if (!GrpAAuth)
		{
			Debug.Log(string.Format("[Network] player {0} left", owner));
		}
	}

	public float CatchSeen()
	{
		catchSeen = DrawnTick;
		return catchSeen;
	}

	public bool SaidNotHeld(float since)
	{
		return notHeldAt >= since && notHeldAt >= 0f;
	}

	public void HeardNotHeld(float seen)
	{
		if (float.IsNaN(seen)) return;
		if (catchSeen == seen)
		{
			notHeldAt = Time.time;
		}
	}

	// Tell the holder its catch wasn't taken (not more often than GrpANotHeldEvery).
	private static void NotTaken(NetworkApe by, float seen)
	{
		if (by == null || by.Object == null || !GrpALiveOf(by)) return;
		if (Time.unscaledTime - by.notHeldSaidAt < GrpANotHeldEvery) return;
		by.notHeldSaidAt = Time.unscaledTime;
		by.RPC_NotHeld(seen);
	}

	private void HookRefused(PlayerRef from, float seen, string what, string why)
	{
		NetworkApe by = Find(from);
		if (by == null || Time.unscaledTime - by.notHeldSaidAt >= GrpANotHeldEvery)
		{
			Debug.Log(string.Format("[Network] {0} from player {1} NOT taken: {2}", what, from.PlayerId, why));
		}
		NotTaken(by, seen);
	}

	// Why a hit from `from` does no harm here (for the log).
	private string NoHarmWhy(PlayerRef from)
	{
		NetworkApe by = Find(from);
		if (by == null || !GrpALive) return "they're not in the room here";
		return InGameMode ? "not the hunt's monster here" : "not an owner (the base's rooms)";
	}

	[Rpc(RpcSources.All, RpcTargets.StateAuthority)]
	public void RPC_NotHeld(float seen, RpcInfo info = default)
	{
		NetworkApe by = Find(info.Source);
		if (by == null || float.IsNaN(seen)) return;
		if (by.catchSeen == seen)
		{
			by.notHeldAt = Time.time;
		}
	}

	// The size other players see: bought sizes only for owners of the size menu.
	private float SizeAllowed(float s)
	{
		if (GrpAAuth) return s;
		if (Mathf.Approximately(s, 1f)) return s;
		bool? checking = GillaOwned.Checking != null ? GillaOwned.Checking() : null;
		if (checking != true) return TrustsEveryone ? s : 1f;
		if (OwnerOnServer == true) return s;
		if (InGameMode) return 1f;
		if (!AccountBound) return 1f;
		if (!GillaOwned.HasItem(AccountId, "SizeMenu")) return 1f;
		if (s < SoldLeast) return SoldLeast;
		if (s > SoldMost) return SoldMost;
		return s;
	}

	private static float SaneSize(float s)
	{
		if (!Real(s) || s <= 0.01f) return 1f;
		if (s < 0.1f) return 0.1f;
		if (s > 2f) return 2f;
		return s;
	}

	private static bool Real(float f)
	{
		return !float.IsNaN(f) && !float.IsInfinity(f);
	}

	private static bool Real(Vector3 v)
	{
		return Real(v.x) && Real(v.y) && Real(v.z);
	}

	private static bool Real(Quaternion q)
	{
		if (!Real(q.x) || !Real(q.y) || !Real(q.z) || !Real(q.w)) return false;
		return q.x * q.x + q.y * q.y + q.z * q.z + q.w * q.w > 0.5f;
	}

	private static bool OnBody(byte section, Vector3 point)
	{
		return section <= 5 && Real(point) && point.sqrMagnitude < 100f;
	}

	private static bool IsPart(byte part)
	{
		return part < 3;
	}
}
