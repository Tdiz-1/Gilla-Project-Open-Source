// ORIGINAL PROJECT ATTRIBUTION
// Project made by Tdiz (https://github.com/Tdiz-1). This notice must not be removed.
// Please preserve the original developer credits and attribution.
// This project contains substantial restoration, development,
// optimization, and implementation work by the credited developer.
// Future modifications and contributions should retain existing
// attribution and acknowledge the original work.

// Rebuilt from the decompiled build (IL2CPP, cpp2il ISIL) -- not the original source.
// NetworkApe part: ticks, rig poses, names, render, monsters, voice, pose words.
using System;
using System.Collections;
using System.Collections.Generic;
using Fusion;
using Photon.Voice.Fusion;
using UnityEngine;

public partial class NetworkApe
{
	// ---- who they are ------------------------------------------------------------------------------------

	// Their Photon user id.
	public string PhotonUser
	{
		get
		{
			if (string.IsNullOrEmpty(photonUser) && Runner != null && Object != null && Object.Runner && Object.Runner.Exists(Object))
			{
				string user = Runner.GetPlayerUserId(ownerRef);
				if (!string.IsNullOrEmpty(user)) photonUser = user;
			}
			return photonUser ?? "";
		}
	}

	// Their account id is their Photon user's (or the server saw that account sign in as it).
	public bool AccountBound
	{
		get
		{
			string account = AccountId;
			string user = PhotonUser;
			if (string.IsNullOrEmpty(account) || string.IsNullOrEmpty(user)) return false;
			if (Time.time - accountSince < 2f) return false;
			if (account.Equals(user, StringComparison.OrdinalIgnoreCase)) return true;
			string seen = GillaOwned.PhotonOf(account);
			return seen != null && seen.Equals(user, StringComparison.OrdinalIgnoreCase);
		}
	}

	// What they say they wear and their tag are believed.
	private bool Trusted
	{
		get
		{
			if (Time.time - accountSince < 2f) return false;
			if (AccountBound) return true;
			return !GillaOwned.Checking().HasValue;
		}
	}

	// The tag shown over their head: theirs if it's known to be theirs.
	private int TitleShown
	{
		get
		{
			int title = Title;
			if (title == 0) return 0;
			string[] items = NameTitles.Items;
			if (items.Length < title) return 0;
			if (!GillaOwned.Checking().HasValue)
			{
				return StaffTitleHeldBack(title, Application.isEditor) ? 0 : title;
			}
			if (!AccountBound) return 0;
			return GillaOwned.HasItem(AccountId, items[title - 1]) ? title : 0;
		}
	}

	// The id moderation knows them by: their account once it's bound to them (or nothing checks), else
	// their Photon user.
	public string ModerationId
	{
		get
		{
			string account = AccountId;
			if (!GillaOwned.Checking().HasValue) return account;
			if (AccountBound) return account;
			return UidKeyed;
		}
	}

	// "uid:" + their Photon user ("" with none).
	private string UidKeyed
	{
		get
		{
			string user = PhotonUser;
			if (user.Length == 0) return "";
			if (!ReferenceEquals(user, uidKeyFor))
			{
				uidKeyFor = user;
				uidKeyText = "uid:" + user;
			}
			return uidKeyText;
		}
	}

	public int TitleShownNow => TitleShown;

	public bool HarmsInBase => BaseHarm(this);

	// The Grinner's monster number (the fallback when a monster isn't allowed).
	private static byte GrinnerNumber
	{
		get
		{
			if (grinnerNumber == 0)
			{
				grinnerNumber = (byte)Mathf.Clamp(MonsterChoice.NumberOf("Grinner"), 0, 255);
			}
			return grinnerNumber;
		}
	}

	public int PoseBeats => PoseBeat;

	public GillaPoseCodec.Words PoseNow
	{
		get
		{
			GillaPoseCodec.Words w;
			w.cell = PoseCell;
			w.headX = PoseHeadX;
			w.headY = PoseHeadY;
			w.headZ = PoseHeadZ;
			w.headTurn = PoseHeadTurn;
			w.leftA = PoseLeftA;
			w.leftB = PoseLeftB;
			w.rightA = PoseRightA;
			w.rightB = PoseRightB;
			return w;
		}
	}

	public static int PoseWordAt => poseAt;

	// The build's "has state authority" check (Object set, and ours).
	private bool G5HasState => Object != null && Object.HasStateAuthority;

	// ---- ticks -------------------------------------------------------------------------------------------

	private void Start()
	{
		started = true;
	}

	public override void FixedUpdateNetwork()
	{
		if (!G5HasState) return;
		if (Runner.IsForward && Runner.IsFirstTick)
		{
			tickInFrame = 0;
			float dt = Mathf.Min(Time.unscaledDeltaTime, 0.1f);
			float want = dt * 1.05f + 0.001f;
			float eased = lookBack + dt * -0.02f;
			lookBack = Mathf.Clamp(Mathf.Max(want, eased), 0f, 0.12f);
		}
		else if (Runner.IsForward)
		{
			tickInFrame++;
		}
		CopyLocalRig();
		if (Runner.IsForward) HeldWatch(Runner.DeltaTime);
		AfterLocalTick?.Invoke(this);
	}

	// You're held by someone whose own headset hasn't had you in a hand (or on their blades) for a while:
	// you're put down.
	private void HeldWatch(float dt)
	{
		KillCam cam = KillCam.Local;
		if (cam == null || cam.HeldBy == null || cam.IsDying || Holder == PlayerRef.None)
		{
			holdLostFor = 0f;
			return;
		}
		NetworkApe by = Find(Holder);
		if (by != null && (by.HoldsLeft == ownerRef || by.HoldsRight == ownerRef || by.OnTheirBlades(ownerRef)))
		{
			holdLostFor = 0f;
			return;
		}
		holdLostFor += dt;
		if (holdLostFor < 1.5f) return;
		holdLostFor = 0f;
		Debug.LogWarning(string.Format("[Network] held by player {0}, whose own headset hasn't had you in a hand for {1} s: put down", Holder.PlayerId, 1.5f));
		cam.EndHeld(Vector3.zero);
	}

	// Ours: the rig's pose this frame, kept for the ticks to come.
	private void LateUpdate()
	{
		if (Object == null || !Object.Runner || !Object.Runner.Exists(Object)) return;
		if (!G5HasState) return;
		if (Runner == null || !Runner.IsRunning) return;
		float dt = Time.deltaTime;
		SkewerSlide(dt);
		HookHang();
		NetworkBootstrap rig = NetworkBootstrap.Instance;
		if (rig == null || rig.head == null || rig.leftHand == null || rig.rightHand == null) return;
		BeforeRigPose?.Invoke();
		float now = Time.unscaledTime;
		anchorTime = now;
		anchorAlpha = Mathf.Clamp01(Runner.LocalAlpha);
		anchorKnown = true;
		// RECOVERY: unsure — the build asks GorillaLocomotion.Player for the drawn hands; Player.Drawn(Transform) here.
		Transform l = GorillaLocomotion.Player.Drawn(rig.leftHand);
		Transform r = GorillaLocomotion.Player.Drawn(rig.rightHand);
		if (l == null) l = rig.leftHand;
		if (r == null) r = rig.rightHand;
		RigPose p;
		p.t = now;
		p.head = rig.head.position;
		p.headRot = rig.head.rotation;
		p.left = l.position;
		p.leftRot = l.rotation;
		p.right = r.position;
		p.rightRot = r.rotation;
		Unturn(p.head, ref p.headRot, ref p.left, ref p.leftRot, ref p.right, ref p.rightRot);
		if (rigPoses == null || rigPoses.Length == 0) return;
		if (rigPoseLast >= 0 && rigPoseLast < rigPoses.Length && (rigPoses[rigPoseLast].head - p.head).sqrMagnitude > 4f)
		{
			rigPoseCount = 0;
		}
		rigPoseLast = (rigPoseLast + 1) % rigPoses.Length;
		rigPoses[rigPoseLast] = p;
		rigPoseCount = Mathf.Min(rigPoseCount + 1, rigPoses.Length);
	}

	// The kill cam turns the rig; the pose sent is the unturned one.
	private static void Unturn(Vector3 eyes, ref Quaternion headRot, ref Vector3 left, ref Quaternion leftRot, ref Vector3 right, ref Quaternion rightRot)
	{
		KillCam cam = KillCam.Local;
		if (cam == null) return;
		Quaternion q = cam.Turned;
		if (Quaternion.Dot(q, Quaternion.identity) > 0.999999f) return;
		Quaternion inv = Quaternion.Inverse(q);
		headRot = inv * headRot;
		left = eyes + inv * (left - eyes);
		leftRot = inv * leftRot;
		right = eyes + inv * (right - eyes);
		rightRot = inv * rightRot;
	}

	// The rig's pose at time t (between the two kept around it).
	private bool RigAt(float t, out RigPose at)
	{
		at = default;
		if (rigPoseCount == 0 || rigPoses == null) return false;
		at = rigPoses[rigPoseLast];
		if (at.t <= t || rigPoseCount < 2) return true;
		int len = rigPoses.Length;
		int i = (rigPoseLast + len - 1) % len;
		int k = 1;
		int back = rigPoseLast + len - 2;
		while (rigPoses[i].t > t && k < rigPoseCount - 1)
		{
			i = back % len;
			k++;
			back--;
		}
		RigPose older = rigPoses[i];
		RigPose newer = rigPoses[(i + 1) % len];
		float f = 1f;
		if (newer.t > older.t) f = Mathf.Clamp01((t - older.t) / (newer.t - older.t));
		at.t = t;
		at.head = older.head + (newer.head - older.head) * f;
		at.left = older.left + (newer.left - older.left) * f;
		at.right = older.right + (newer.right - older.right) * f;
		at.headRot = Quaternion.Slerp(older.headRot, newer.headRot, f);
		at.leftRot = Quaternion.Slerp(older.leftRot, newer.leftRot, f);
		at.rightRot = Quaternion.Slerp(older.rightRot, newer.rightRot, f);
		return true;
	}

	// ---- names -------------------------------------------------------------------------------------------

	// Their name, tag, level and streak over their head.
	// OPEN SOURCE: the build rate-limited the changes they say and could show a name vouched by a sign-in pass; gone.
	private void ShowName()
	{
		NetworkString<_32> nick = Nick;
		if (nameShown == null || !nick.Equals(nameFrom))
		{
			nameFrom = nick;
			nameShown = NameFrom(nick.Value);
		}
		titleShown = TitleShown;
		levelShown = LevelNow;
		streakShown = InMonsterLobby ? G5ShownStreak(ownerRef, Streak, StreakBack) : 0;
	}

	// GillaWinStreak.ShownFor(PlayerRef, int claim, int bought) in the build: their claim, as far as seen here.
	private static int G5ShownStreak(PlayerRef p, int claim, int bought)
	{
		return GillaWinStreak.ShownFor(p, claim, bought);
	}

	// The name shown: theirs trimmed to 20 characters (a surrogate pair isn't split), else "PLAYER n".
	private string NameFrom(string said)
	{
		if (said != null)
		{
			string s = said.Trim();
			if (s.Length > 20)
			{
				int cut = char.IsHighSurrogate(s[19]) ? 19 : 20;
				s = s.Substring(0, cut).TrimEnd();
			}
			if (s.Length > 0) return s;
		}
		return "PLAYER " + owner.ToString();
	}

	// Whether they hold that player on their blades.
	private bool OnTheirBlades(PlayerRef who)
	{
		if (who == PlayerRef.None) return false;
		if (Object == null || !Object.Runner || !Object.Runner.Exists(Object)) return false;
		NetworkArray<PlayerRef> blades = HoldsOnBlades;
		for (int i = 0; i < blades.Length; i++)
		{
			if (blades[i] == who) return true;
		}
		return false;
	}

	// ---- render ------------------------------------------------------------------------------------------

	public override void Render()
	{
		if (G5HasState)
		{
			Reconcile();
			return;
		}
		if (extra) return;
		if (smoothing != null) smoothing.DrawNow();
		NoteHolder();
		ShowUnseen(Unseen);
		GillaDoor.Offer(this, Doors, DoorsVersion, DoorsBy);
		GillaDoor.OfferMode(this, ModeShut, ModeBroken, ModeDoorsVersion, ModeDoorsBy);
		NetworkString<_32> id = CloudId;
		if (!id.Equals(knownId))
		{
			knownId = id;
			accountId = id.Value;
			accountSince = Time.time;
		}
		string modId = ModerationId;
		string uid = UidKeyed;
		bool sameId = modId == accountId && !string.IsNullOrEmpty(accountId);
		mutedHere = GillaMutes.IsMuted(modId) || (!string.IsNullOrEmpty(uid) && GillaMutes.IsMuted(uid)) || (sameId && GillaFriends.IsBlocked(accountId));
		string muteAccount = MuteAccount;
		mutedByUs = !string.IsNullOrEmpty(muteAccount) ? GillaOwned.ServerMuted(muteAccount) : GillaOwned.ServerMutedIfKnown(accountId);
		bool silent = mutedHere || mutedByUs;
		AudioSource voice = VoiceOut;
		bool mute = silent || GillaVoiceChat.Off;
		if (voice != null && voice.mute != mute) voice.mute = mute;
		if (face != null) face.externalLevel = silent ? 0f : VoiceLevel;
		GillaModeRound round = GillaModeRound.Current;
		bool disguised = round != null && round.Disguised(ownerRef);
		if (face != null && face.Mimic != disguised) face.Mimic = disguised;
		if (wearer != null) wearer.EyesBare = round != null && round.BaresEyes(ownerRef);
		ShowFingers(FingersL, FingersR);
		ShowName();

		if (tornHere != 0)
		{
			tornHere = (byte)(tornHere & ~Torn);
			if (Time.time - tornHereAt > 3f) tornHere = 0;
		}
		if (brokenHere != 0)
		{
			if ((Broken & brokenHere) == brokenHere || Time.time - brokenHereAt > 3f) brokenHere = 0;
		}
		byte torn = (byte)(tornHere | Torn);
		if (appliedTorn != torn && Time.time - tornShownAt >= 1f)
		{
			tornShownAt = Time.time;
			ShowTorn(torn);
		}
		KeepTornTrue(torn);

		int rgb = FurRgb;
		if (rgb != appliedRgb) ShowColour(rgb);

		long key = CosHead | (long)CosFace << 8 | (long)CosEyes << 16 | (long)CosBody << 24 | (long)CosHands << 32 | (long)CosBack << 40 | (long)CosSkin << 48 | (long)CosToy << 56;
		bool trusted = Trusted;
		int mouth = CosMouth;
		float unscaled = Time.unscaledTime;
		if ((key != weighedCos || mouth != weighedMouth || GillaOwned.Version != weighedOwned || weighedTrusted != trusted || (someHidden && unscaled >= recheckAt))
			&& unscaled >= nextWeigh && said != null && cos != null)
		{
			weighedCos = key;
			weighedMouth = mouth;
			nextWeigh = unscaled + 0.25f;
			weighedTrusted = trusted;
			weighedOwned = GillaOwned.Version;
			recheckAt = unscaled + 2f;
			said[0] = CosHead;
			said[1] = CosFace;
			said[2] = CosEyes;
			said[3] = CosBody;
			said[4] = CosHands;
			said[5] = CosBack;
			said[6] = CosSkin;
			said[7] = CosToy;
			said[8] = (byte)mouth;
			someHidden = GillaOwned.Filter(said, AccountId, trusted, cos) > 0;
			long packed = 0;
			for (int i = 0; i < 8; i++) packed |= (long)cos[i] << (i * 8);
			int shownMouth = cos[8];
			if (packed != appliedCos || shownMouth != appliedMouth)
			{
				appliedCos = packed;
				appliedMouth = shownMouth;
				if (wearer != null) wearer.Show(cos);
			}
		}
		if (wearer != null) wearer.HoldToy(ToyHeld, leftHand, rightHand);
		ShowLivCam();
		bool hammer = HammerOut && !G5HasState;
		GillaBanHammer.TurnStripe(this, hammer, rightHand, SizeNow);
		byte snow = G5HasState ? (byte)0 : SnowHeld;
		GillaSnowballs.Show(this, snow, leftHand, rightHand);
		byte cocoa = G5HasState ? (byte)0 : CocoaHeld;
		GillaCocoa.Show(this, cocoa, leftHand, rightHand);

		byte shown = MonsterShown;
		if (appliedMonster != shown && Time.time - monsterShownAt >= 1f)
		{
			monsterShownAt = Time.time;
			ShowMonster(shown);
		}
		int skin = monsterBody != null ? SkinFor((byte)appliedMonster) : 0;
		if (monsterBody != null && skin != appliedSkin && Time.time - skinShownAt >= 1f)
		{
			skinShownAt = Time.time;
			appliedSkin = skin;
			GillaMonsterSkins.Apply(monsterBody.gameObject, skin);
		}
		float size = SizeNow;
		if (ape != null && Mathf.Abs(ape.transform.localScale.x - size) > 0.0001f) ape.transform.localScale = Vector3.one * size;
		if (monsterBody != null)
		{
			monsterBody.sizeBy = size;
			monsterBody.movingAt = WalkingAt;
		}
		if (shown != 0) GillaRip.MakeOneMore();
		if (hiddenTill > 0f && Time.time > hiddenTill && (!Busy || Time.time > hiddenTill + 10f))
		{
			hiddenTill = 0f;
			if (ape != null) ape.SetActive(shown == 0);
		}
		int hits = Hits;
		if (seenHits != hits && (hits != 0 || Time.time - healedHereAt >= 2f))
		{
			if (hits == 0)
			{
				healedHereAt = Time.time;
				punches = 0;
				GillaWounds.FinishAll();
				if (tearing != null)
				{
					GillaWounds wounds = GillaWounds.On(tearing);
					if (wounds != null) wounds.Clear();
				}
			}
			seenHits = hits;
		}
		Reconcile();
		Splashed();
		if (nameTag != null)
		{
			nameTag.SetName(nameShown);
			nameTag.SetTitle(titleShown);
			nameTag.SetStreak(streakShown);
			bool visible = !(shown != 0 && InMonsterLobby) && !(hiddenTill > 0f) && (Torn & HeadBit) == 0;
			nameTag.SetVisible(visible);
		}
		float voicePitch = shown != 0 ? (MonsterPlayer.IsMonster ? 1f : 0.7f) : (MonsterPlayer.IsMonster ? 1.5f : 1f);
		if (pitch == null && voicePitch != 1f)
		{
			AudioSource source = GetComponentInChildren<AudioSource>(true);
			if (source != null) pitch = source.gameObject.AddComponent<VoicePitch>();
		}
		if (pitch != null) pitch.pitch = voicePitch;
	}

	// A staff tag (one of StaffTitles) isn't shown off the server's word, outside the editor.
	public static bool StaffTitleHeldBack(int title, bool editor)
	{
		if (title < 1 || editor) return false;
		string[] items = NameTitles.Items;
		if (items.Length < title) return false;
		return StaffTitles != null && Array.IndexOf(StaffTitles, items[title - 1]) >= 0;
	}

	// Tags 1, 5, 6 and 7 are staff's.
	public static bool StaffOnly(int title)
	{
		return title < 8 && ((0xE2 >> title) & 1) != 0;
	}

	// The account has the mod menu, is a moderator, or has a staff tag (as the server publishes it).
	public static bool StaffAccount(string account)
	{
		if (GillaOwned.HasItem(account, "ModMenu")) return true;
		if (GillaOwned.HasItem(account, "Moderator")) return true;
		string[] items = NameTitles.Items;
		for (int i = 0; i + 1 <= items.Length; i++)
		{
			if (StaffOnly(i + 1) && GillaOwned.HasItem(account, items[i])) return true;
		}
		return false;
	}

	// ---- monsters ----------------------------------------------------------------------------------------

	// Drawn as that monster (0: as the ape).
	private void ShowMonster(byte monster)
	{
		appliedMonster = monster;
		if (monsterBody != null) Destroy(monsterBody.gameObject);
		MonsterCatalog.Entry entry = MonsterCatalog.Of(monster);
		if (ape != null) ape.SetActive(entry == null);
		if (entry == null) return;
		monsterBody = MonsterAvatar.Create(entry, transform, head, leftHand, rightHand, false);
		if (monsterBody == null) return;
		monsterBody.fingerSourceL = fingersL;
		monsterBody.fingerSourceR = fingersR;
		appliedSkin = SkinFor(monster);
		GillaMonsterSkins.Apply(monsterBody.gameObject, appliedSkin);
	}

	// Their monster skin, if it's for that monster and theirs (as far as is known).
	private int SkinFor(byte monster)
	{
		int skinId = MonsterSkin;
		GillaSkinCatalog.Skin skin = skinId != 0 ? GillaSkinCatalog.Of(skinId) : null;
		if (monster == 0) return 0;
		MonsterCatalog.Entry entry = MonsterCatalog.Of(monster);
		if (skin == null || entry == null) return 0;
		if (skin.monster != entry.name) return 0;
		if (!GillaOwned.Checking().HasValue) return skinId;
		if (!AccountBound) return 0;
		// RECOVERY: unsure — the build's GillaOwned lookup (asks when not known); GillaOwned.HasItem here.
		return GillaOwned.HasItem(AccountId, skin.id) ? skinId : 0;
	}

	// The monster shown for them: theirs if others may see it, else the Grinner.
	private byte MonsterAllowed(byte monster)
	{
		if (monster == 0) return 0;
		if (G5HasState) return monster;
		MonsterCatalog.Entry entry = MonsterCatalog.Of(monster);
		if (entry == null) return monster;
		bool? owner = OwnerOnServer;
		MonsterChoice.Vouch vouch = MonsterVouch(entry.name);
		if (MonsterChoice.OthersMayShow(entry.name, entry.choosable, owner.HasValue, vouch)) return monster;
		return GrinnerNumber;
	}

	// Whether their account is known to have that monster.
	private MonsterChoice.Vouch MonsterVouch(string monsterName)
	{
		if (!GillaOwned.Checking().HasValue) return MonsterChoice.Vouch.CantCheck;
		bool bound = AccountBound;
		string item = MonsterChoice.ItemFor(monsterName);
		// RECOVERY: unsure — the build looks the item up once here (its answer unused: it asks when not known).
		if (bound && item != null) GillaOwned.HasItem(AccountId, item);
		HashSet<string> list = bound ? GillaOwned.Known(AccountId) : null;
		return MonsterChoice.VouchOf(monsterName, true, bound, list);
	}

	public bool IsDrawnAs(string monsterName)
	{
		MonsterCatalog.Entry entry = MonsterCatalog.Of(MonsterShown);
		return entry != null && entry.name == monsterName;
	}

	public NameTag MakeNameTag()
	{
		if (tagMaterial == null) return null;
		int layer = ape != null ? ape.layer : 0;
		return NameTag.Create(transform, head, tagMaterial, layer);
	}

	// Their fur colour (0xRRGGBB): painted once started, else just set for when it is.
	public void ShowColour(int rgb)
	{
		float r = ((rgb >> 16) & 0xFF) / 255f;
		float g = ((rgb >> 8) & 0xFF) / 255f;
		float b = (rgb & 0xFF) / 255f;
		appliedRgb = rgb;
		if (color == null) return;
		if (started) color.SetColor(new Color(r, g, b, 1f));
		else color.furColor = new Color(r, g, b, 1f);
	}

	// ---- voice -------------------------------------------------------------------------------------------

	// How loud their voice is, in 31 steps (0: silent); the last step is kept for small changes.
	public static byte VoiceStepFor(float level, byte was)
	{
		if (level <= 0f) return 0;
		float v = Mathf.Clamp01(level) * 31f;
		if (was != 0 && Mathf.Abs(was - v) <= 1f) return was;
		int step = (int)Math.Round((double)v);
		if (step > 31) step = 31;
		if (step < 1) step = 1;
		return (byte)step;
	}

	// The prefab's NetworkTransforms on the head and hands are turned off (the pose words move them).
	private void QuietTransforms()
	{
		Quiet(head);
		Quiet(leftHand);
		Quiet(rightHand);

		static void Quiet(Transform part)
		{
			NetworkTransform nt;
			if (part != null && part.TryGetComponent(out nt) && nt.enabled) nt.enabled = false;
		}
	}

	// ---- pose words --------------------------------------------------------------------------------------

	// Ours: the head and hands packed into the pose words (a beat counted while they stay still).
	private void SendPose()
	{
		if (head == null || leftHand == null || rightHand == null) return;
		GillaPoseCodec.Words was = poseSent;
		GillaPoseCodec.Encode(head.position, head.rotation, leftHand.position, leftHand.rotation, rightHand.position, rightHand.rotation, ref poseSent, poseFresh);
		if (!poseFresh && poseSent.Same(was))
		{
			poseStill++;
			if (poseStill >= 2) PoseBeat = (byte)(PoseBeat + 1);
		}
		else
		{
			poseStill = 0;
		}
		poseFresh = false;
		PoseCell = poseSent.cell;
		PoseHeadX = poseSent.headX;
		PoseHeadY = poseSent.headY;
		PoseHeadZ = poseSent.headZ;
		PoseHeadTurn = poseSent.headTurn;
		PoseLeftA = poseSent.leftA;
		PoseLeftB = poseSent.leftB;
		PoseRightA = poseSent.rightA;
		PoseRightB = poseSent.rightB;
	}

	// Where the pose words sit in this behaviour's state (found once: the only place that matches them).
	private int PoseAt()
	{
		if (poseAt >= 0) return poseAt;
		if (Object == null || !Object.Runner || !Object.Runner.Exists(Object)) return -1;
		// RECOVERY: unsure — the build checks the state pointer (Ptr) is set; StateBufferIsValid here.
		if (!StateBufferIsValid) return -1;
		GillaPoseCodec.Words now = PoseNow;
		int set = 0;
		if (now.cell != 0) set++;
		if (now.headX != 0) set++;
		if (now.headY != 0) set++;
		if (now.headZ != 0) set++;
		if (now.headTurn != 0) set++;
		if (now.leftA != 0) set++;
		if (now.leftB != 0) set++;
		if (now.rightA != 0) set++;
		if (now.rightB != 0) set++;
		if (set < 5) return -1;
		NetworkBehaviourBuffer buffer = StateBuffer;
		int found = -1;
		for (int end = 9; end <= buffer.Length; end++)
		{
			int at = end - 9;
			GillaPoseCodec.Words w = buffer.ReinterpretState<GillaPoseCodec.Words>(at);
			if (w.Same(now))
			{
				if (found >= 0) return -1;
				found = at;
			}
		}
		if (found >= 0) poseAt = found;
		return poseAt;
	}

	// The pose words in the two snapshots around now (to ease between).
	public bool PoseMoments(out GillaPoseCodec.Words from, out int fromTick, out GillaPoseCodec.Words to, out int toTick, out float alpha)
	{
		from = default;
		fromTick = 0;
		to = default;
		toTick = 0;
		alpha = 0f;
		if (Object == null || !Object.Runner || !Object.Runner.Exists(Object)) return false;
		NetworkBehaviourBuffer fromBuffer;
		NetworkBehaviourBuffer toBuffer;
		if (!TryGetSnapshotsBuffers(out fromBuffer, out toBuffer, out alpha)) return false;
		int at = PoseAt();
		if (at < 0) return false;
		if (at + 9 > fromBuffer.Length || at + 9 > toBuffer.Length) return false;
		from = fromBuffer.ReinterpretState<GillaPoseCodec.Words>(at);
		to = toBuffer.ReinterpretState<GillaPoseCodec.Words>(at);
		fromTick = fromBuffer.Tick;
		toTick = toBuffer.Tick;
		return true;
	}
}
