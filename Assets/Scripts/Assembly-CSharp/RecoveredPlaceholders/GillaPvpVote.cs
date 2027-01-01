// ORIGINAL PROJECT ATTRIBUTION
// Project made by Tdiz (https://github.com/Tdiz-1). This notice must not be removed.
// Please preserve the original developer credits and attribution.
// This project contains substantial restoration, development,
// optimization, and implementation work by the credited developer.
// Future modifications and contributions should retain existing
// attribution and acknowledge the original work.

// RECOVERED: rebuilt from the decompiled build (IL2CPP ISIL of GillaPvpVote), not the original source.
// The BARREL PVP lobby: the map vote boards (three map panels, then the three mode panels), the big board
// over them, the round on the network (the master client spawns it), putting you into the arena and
// bringing you back, dropping barrels into the fight, and the "knocked off" logic.
using System;
using System.Collections.Generic;
using System.Linq;
using Fusion;
using UnityEngine;

[ExecuteAlways]
public class GillaPvpVote : MonoBehaviour
{
	[Serializable]
	public class MapEntry
	{
		public string label = "MAP";

		public Texture2D cover;

		public GameObject root;

		public Transform[] spawns = new Transform[0];

		public Transform middle;

		public float radius = 14f;

		public float dropHeight;

		public float fallDepth = 7f;

		public Bounds room;

		public float outside;
	}

	public MapEntry[] maps;

	public PressKey[] panels;

	public Renderer[] panelScreens;

	public Renderer[] panelCovers;

	public Renderer board;

	public Transform arrive;

	public NetworkObject roundPrefab;

	public NetworkObject barrelPrefab;

	public TextAsset titleFont;

	public TextAsset textFont;

	public AudioClip tickSound;

	public AudioClip startSound;

	public AudioClip winSound;

	public AudioClip offSound;

	private static readonly Color32 Black = C(6, 6, 6);

	private static readonly Color32 Scan = C(13, 13, 13);

	private static readonly Color32 Lit = GillaBoardLook.Dots;

	private static readonly Color32 Mid = C(96, 96, 96);

	private static readonly Color32 Low = C(40, 40, 40);

	private static readonly Color32 Picked = new Color32(255, 255, 255, 255);

	private static readonly Color32[] HeadText = GillaBoardLook.White;

	private static readonly Color32[] WhiteText = GillaBoardLook.Soft;

	private static readonly Color32[] DimText = GillaBoardLook.Dim;

	// RECOVERY: unsure — the build copies a GillaBoardLook colour array from the static slot after Dim's; Red by this field's name.
	private static readonly Color32[] RedText = GillaBoardLook.Red;

	private static readonly Color32 BarrelRed = C(196, 34, 26);

	private static readonly Color32 BarrelDark = C(110, 16, 12);

	private static readonly Color32 GillaWhite = C(230, 230, 230);

	private static readonly Color32 GillaFace = C(120, 120, 120);

	private static readonly Color32 Ground = C(150, 150, 150);

	private static readonly Color32 FuseLit = C(255, 190, 60);

	// '#' body, '.' nothing, 'e' eyes, anything else the face (rows as the build's .cctor stores them).
	private static readonly string[] GillaFigure = new string[11]
	{
		"....#####....",
		"....#fff#....",
		"....#efe#....",
		"....#fff#....",
		"....#####....",
		".###########.",
		".##.#####.##.",
		".##.#####.##.",
		".##.#####.##.",
		".##.......##.",
		".##.......##."
	};

	// Two dark hoops ('d'), the rest the red drum.
	private static readonly string[] BarrelFigure = new string[9]
	{
		".#######.",
		"#########",
		"ddddddddd",
		"#########",
		"#########",
		"#########",
		"ddddddddd",
		"#########",
		".#######."
	};

	private GillaMapVote.Canvas boardCanvas;

	private GillaMapVote.Canvas[] panelCanvas;

	private ScreenFont title;

	private ScreenFont text;

	private GillaPvpRound seenIn;

	private int seenRound;

	private int lastTick;

	private int spawnTurn;

	private int shownMap;

	private int wantMap;

	private byte seenPhase;

	private bool inFight;

	private float nextCheck;

	private float nextDraw;

	private float nextDrop;

	private float offCoolTill;

	private float blownAt;

	private float awayAt;

	private GillaPvpBarrel barrel;

	private string drawn;

	private static PlayerRef blastBy;

	private static float blastAt = -100f;

	// The build compares NetworkBootstrap.Kind with 4: the PvP lobby.
	private const NetworkBootstrap.Lobby PvpLobby = NetworkBootstrap.Lobby.Pvp;

	public static GillaPvpVote Instance { get; private set; }

	// In a BARREL PVP room.
	public static bool InPvpRoom
	{
		get
		{
			NetworkBootstrap boot = NetworkBootstrap.Instance;
			if (boot != null)
			{
				return boot.Kind == PvpLobby;
			}
			return false;
		}
	}

	public bool InFight => inFight;

	public GillaPvpVote()
	{
		maps = new MapEntry[0];
		panels = new PressKey[0];
		panelScreens = new Renderer[0];
		panelCovers = new Renderer[0];
		panelCanvas = new GillaMapVote.Canvas[0];
		seenRound = -1;
		lastTick = -1;
		shownMap = -1;
		seenPhase = 255;
		// RECOVERY: unsure — the build's ctor stores a float pair here that Cpp2IL printed as 0; -1 ("not set")
		// is what every other place stores into these two.
		blownAt = -1f;
		awayAt = -1f;
	}

	private static Color32 C(byte r, byte g, byte b)
	{
		return new Color32(r, g, b, 255);
	}

	private void Awake()
	{
		Instance = this;
	}

	private void OnDestroy()
	{
		if (Instance == this)
		{
			Instance = null;
		}
	}

	private void OnEnable()
	{
		Instance = this;
		title = titleFont != null ? new ScreenFont(titleFont.text) : null;
		text = textFont != null ? new ScreenFont(textFont.text) : null;
		if (board != null)
		{
			boardCanvas = new GillaMapVote.Canvas(board, 512, 128);
		}
		panelCanvas = panelScreens.Select(r => r != null ? new GillaMapVote.Canvas(r, 256, 208) : null).ToArray();
		drawn = null;
		Draw(null);
		if (!Application.isPlaying)
		{
			return;
		}
		foreach (PressKey key in panels)
		{
			if (key != null)
			{
				key.Pressed += OnPanel;
			}
		}
		KillCam.Died += OnDied;
	}

	private void OnDisable()
	{
		foreach (PressKey key in panels)
		{
			if (key != null)
			{
				key.Pressed -= OnPanel;
			}
		}
		KillCam.Died -= OnDied;
		if (!Application.isPlaying)
		{
			return;
		}
		GillaPvpDummies.Clear();
		GillaHotBarrel.Tick(null, null);
		GillaPvpGoals.Tick(this, null);
		if (inFight)
		{
			inFight = false;
			KillCam cam = KillCam.Local;
			if (cam != null && cam.respawnAt == arrive)
			{
				cam.respawnAt = null;
			}
		}
	}

	// Someone's blast hit you: if you go off the map in the next 8 seconds, they knocked you off.
	public static void Blasted(PlayerRef by)
	{
		blastBy = by;
		blastAt = Time.time;
	}

	public MapEntry MapOf(int i)
	{
		if (maps == null || maps.Length == 0)
		{
			return null;
		}
		return maps[Mathf.Clamp(i, 0, maps.Length - 1)];
	}

	// Off the map: in one of the maps' rooms, but fallen below it, or (the map being shown) too far out from its middle.
	public bool LostAt(Vector3 at)
	{
		if (maps == null)
		{
			return false;
		}
		for (int i = 0; i < maps.Length; i++)
		{
			MapEntry m = maps[i];
			if (m == null || m.middle == null)
			{
				continue;
			}
			if (!m.room.Contains(at))
			{
				continue;
			}
			Vector3 middle = m.middle.position;
			if (at.y < middle.y - m.fallDepth)
			{
				return true;
			}
			if (i == shownMap && m.outside > 0f)
			{
				float dx = at.x - middle.x;
				float dz = at.z - middle.z;
				if (dx * dx + dz * dz > m.outside * m.outside)
				{
					return true;
				}
			}
		}
		return false;
	}

	public bool InArena(Vector3 at)
	{
		if (maps == null)
		{
			return false;
		}
		for (int i = 0; i < maps.Length; i++)
		{
			MapEntry m = maps[i];
			if (m == null || m.middle == null)
			{
				continue;
			}
			if (m.room.Contains(at))
			{
				return true;
			}
		}
		return false;
	}

	private void Update()
	{
		if (!Application.isPlaying)
		{
			return;
		}
		NetworkBootstrap boot = NetworkBootstrap.Instance;
		NetworkRunner runner = null;
		GillaPvpRound round = null;
		if (boot != null)
		{
			runner = boot.Runner;
			if (runner != null && runner.IsRunning && !boot.Joining && boot.Kind == PvpLobby)
			{
				if (runner.IsSharedModeMasterClient && boot.Settled && Time.unscaledTime >= nextCheck)
				{
					nextCheck = Time.unscaledTime + 2f;
					MakeRound(runner);
				}
				round = GillaPvpRound.Current;
			}
		}
		if (round != null && !round.Live)
		{
			round = null;
		}
		// the round's map, or (no round) the one already up
		int map = round != null ? round.Map : Mathf.Max(shownMap, 0);
		// RECOVERY: unsure — the build passes (round.Phase == 1) as "now": in the fight a waiting swap happens at once.
		ShowMap(map, round != null && round.Phase == 1);
		Follow(round);
		GillaPvpDummies.Tick(this, round);
		if (round != null && round.Object != null && round.HasStateAuthority)
		{
			DropBarrels(runner, round);
		}
		if (barrel == null && barrelPrefab != null)
		{
			barrel = barrelPrefab.GetComponent<GillaPvpBarrel>();
		}
		GillaHotBarrel.Tick(barrel, round);
		GillaPvpGoals.Tick(this, round);
		if (Time.unscaledTime < nextDraw)
		{
			return;
		}
		nextDraw = Time.unscaledTime + 0.2f;
		Draw(round);
	}

	// Puts map i up: at once the first time (or with no shutter), else behind the shutter (GillaPvpShutter
	// rolls down, swaps, rolls up); "now" swaps a waiting one at once.
	private void ShowMap(int i, bool now)
	{
		if (maps == null || maps.Length == 0)
		{
			return;
		}
		i = Mathf.Clamp(i, 0, maps.Length - 1);
		GillaPvpShutter shutter = shownMap >= 0 ? GillaPvpShutter.Instance : null;
		if (shutter == null || i == shownMap)
		{
			if (shutter != null && wantMap >= 0)
			{
				shutter.Cancel();
			}
			SetMap(i);
			return;
		}
		if (wantMap != i)
		{
			wantMap = i;
			shutter.Swap(SwapToWanted);
		}
		if (now)
		{
			shutter.SwapNow();
		}
	}

	private void SwapToWanted()
	{
		if (wantMap >= 0)
		{
			SetMap(wantMap);
		}
	}

	private void SetMap(int i)
	{
		int was = shownMap;
		wantMap = -1;
		if (was == i)
		{
			return;
		}
		shownMap = i;
		if (maps == null)
		{
			return;
		}
		for (int k = 0; k < maps.Length; k++)
		{
			if (maps[k] != null && maps[k].root != null)
			{
				maps[k].root.SetActive(k == i);
			}
		}
	}

	private void MakeRound(NetworkRunner runner)
	{
		if (GillaPvpRound.Current != null && GillaPvpRound.Current.Live)
		{
			return;
		}
		if (roundPrefab == null)
		{
			Debug.LogError("[GillaPvpVote] no round prefab");
			return;
		}
		try
		{
			runner.Spawn(roundPrefab, (Vector3?)Vector3.zero, (Quaternion?)Quaternion.identity, null, null, (NetworkSpawnFlags)2);
		}
		catch (Exception e)
		{
			Debug.LogWarning("[GillaPvpVote] couldn't make the round (" + e.Message + ")");
		}
	}

	// A panel poked: while the maps are up, a vote for the map on it; while the modes are up, a mode vote.
	private void OnPanel(PressKey key)
	{
		int index = Array.IndexOf(panels, key);
		GillaPvpRound round = GillaPvpRound.Current;
		if (index < 0 || round == null || !round.Live || !InPvpRoom)
		{
			return;
		}
		if (round.Phase == 0)
		{
			if (index < Mathf.Min(maps.Length, GillaPvpRound.MapsHere))
			{
				round.RPC_Vote((byte)index, default(RpcInfo));
			}
		}
		else if (index <= 2 && round.Phase == 3)
		{
			round.RPC_ModeVote((byte)index, default(RpcInfo));
		}
	}

	private void Follow(GillaPvpRound round)
	{
		if (round == null)
		{
			if (inFight)
			{
				ComeBack();
			}
			seenRound = -1;
			return;
		}
		PlayerRef me = round.Runner.LocalPlayer;
		if (round != seenIn)
		{
			seenIn = round;
			seenRound = -1;
			seenPhase = 255;
		}
		// a new fight you're in: into the arena
		if (round.Phase == 1 && round.Round != seenRound && round.IsIn(me))
		{
			seenRound = round.Round;
			GoIn(round, me);
		}
		// RECOVERY: unsure — the ISIL's jump targets here are cut; read as: in the fight, off the map = out
		// (Off), then NotLeftBehind (in the round but not in the arena), then FollowOut every frame.
		if (round.Phase == 1)
		{
			if (inFight && round.IsIn(me) && Time.time >= offCoolTill)
			{
				KillCam cam = KillCam.Local;
				if (cam != null && cam.head != null && !cam.Busy && LostAt(cam.head.position))
				{
					Off(round);
				}
			}
			NotLeftBehind(round, me);
		}
		FollowOut(round, me);
		if (round.Phase == 0 && inFight)
		{
			ComeBack();
		}
		if (seenPhase != round.Phase)
		{
			if (seenPhase != 255)
			{
				Announce(round);
			}
			seenPhase = round.Phase;
		}
		// the round's over: end the death cam
		if (round.Phase == 2 && inFight)
		{
			KillCam cam = KillCam.Local;
			if (cam != null && cam.Busy)
			{
				cam.Heal();
			}
		}
		// the last five seconds of a vote tick
		float ends;
		if (round.Phase == 0)
		{
			if (round.VoteEnds <= 0f)
			{
				return;
			}
			ends = round.VoteEnds;
		}
		else if (round.Phase == 3)
		{
			ends = round.ModeEnds;
		}
		else
		{
			return;
		}
		int left = Mathf.CeilToInt(ends - round.Now);
		if (left == lastTick)
		{
			return;
		}
		lastTick = left;
		if (left < 1 || left > 5)
		{
			return;
		}
		if (tickSound != null && board != null)
		{
			Sfx.Play(new AudioClip[1] { tickSound }, board.transform.position, 0.7f, 1f, 1f);
		}
	}

	// In the round but not in the arena (fell through, missed the teleport) for a second: back in, or (a mode
	// where off is out, or alone) out.
	private void NotLeftBehind(GillaPvpRound round, PlayerRef me)
	{
		KillCam cam = KillCam.Local;
		if (!round.IsIn(me))
		{
			return;
		}
		if (cam == null || cam.head == null || cam.Busy || Time.time < offCoolTill)
		{
			return;
		}
		if (InArena(cam.head.position))
		{
			awayAt = -1f;
			return;
		}
		if (awayAt < 0f)
		{
			awayAt = Time.time;
		}
		if (Time.time - awayAt < 1f)
		{
			return;
		}
		awayAt = -1f;
		if (round.OutWhenOff || round.StartPlayers <= 1)
		{
			round.RPC_Off(PlayerRef.None, default(RpcInfo));
			if (inFight)
			{
				ComeBack();
			}
			return;
		}
		MapEntry map = MapOf(round.Map);
		if (map == null || map.spawns == null || map.spawns.Length == 0)
		{
			return;
		}
		inFight = true;
		cam.respawnAt = arrive;
		Put(map, spawnTurn);
	}

	// Out of the fight (blown up in a mode where that's out, or the round over and you off the map): the off
	// sound, then back to the lobby after 2 seconds.
	private void FollowOut(GillaPvpRound round, PlayerRef me)
	{
		byte phase = round.Phase;
		if (!inFight)
		{
			return;
		}
		if (phase != 2 && !round.OutWhenOff)
		{
			return;
		}
		KillCam cam = KillCam.Local;
		Vector3 at = (cam != null && cam.head != null) ? cam.head.position : transform.position;
		if (blownAt < 0f && round.OutWhenOff && round.IsOut(me))
		{
			blownAt = Time.time;
			if (offSound != null)
			{
				Sfx.Play(new AudioClip[1] { offSound }, at, 0.8f, 0.95f, 1.05f);
			}
		}
		if (blownAt >= 0f && Time.time - blownAt > 2f)
		{
			ComeBack();
			return;
		}
		if (phase == 2 && cam != null && cam.head != null && LostAt(cam.head.position))
		{
			ComeBack();
		}
	}

	private void Announce(GillaPvpRound round)
	{
		if (board == null || round == null)
		{
			return;
		}
		if (round.Phase == 1)
		{
			if (startSound != null)
			{
				Sfx.Play(new AudioClip[1] { startSound }, board.transform.position, 0.9f, 1f, 1f);
			}
		}
		else if (round.Phase == 2 && winSound != null)
		{
			Sfx.Play(new AudioClip[1] { winSound }, board.transform.position, 0.9f, 1f, 1f);
		}
	}

	// Your place among the round's players (by player index): which spawn is yours.
	private int TurnOf(GillaPvpRound round, PlayerRef me)
	{
		int turn = 0;
		if (round == null)
		{
			return 0;
		}
		foreach (PlayerRef p in round.Players.Select(kv => kv.Key).OrderBy(p => p.AsIndex))
		{
			if (p == me)
			{
				return turn;
			}
			turn++;
		}
		return 0;
	}

	private void GoIn(GillaPvpRound round, PlayerRef me)
	{
		MapEntry map = MapOf(round.Map);
		if (map == null || map.spawns == null || map.spawns.Length == 0)
		{
			Debug.LogWarning("[GillaPvpVote] no spawns in map " + round.Map.ToString());
			return;
		}
		KillCam cam = KillCam.Local;
		if (cam != null && cam.Busy)
		{
			cam.Heal();
		}
		spawnTurn = TurnOf(round, me);
		Put(map, spawnTurn);
		inFight = true;
		blastAt = -100f;
		blownAt = -1f;
		if (KillCam.Local != null)
		{
			KillCam.Local.respawnAt = arrive;
		}
		Debug.Log(string.Format("[GillaPvpVote] into {0}, {1}, spawn {2}", map.label, ModeName(round.Mode), spawnTurn));
	}

	// To spawn number "turn" of the map, facing its middle.
	private void Put(MapEntry map, int turn)
	{
		if (map == null || map.spawns == null || map.spawns.Length == 0)
		{
			return;
		}
		Transform spot = map.spawns[(turn >= 0 ? turn : -turn) % map.spawns.Length];
		if (spot == null)
		{
			return;
		}
		Vector3 at = spot.position;
		Vector3 face = map.middle != null ? Vector3.ProjectOnPlane(map.middle.position - at, Vector3.up) : Vector3.zero;
		if (face.sqrMagnitude < 0.01f)
		{
			face = Vector3.ProjectOnPlane(spot.forward, Vector3.up);
		}
		GillaTeleport.To(at, face.normalized);
		offCoolTill = Time.time + 1.2f;
	}

	// You went off the map: tell the round (who blasted you, if it was in the last 8 seconds), then out
	// (back to the lobby) or back in at another spawn.
	private void Off(GillaPvpRound round)
	{
		PlayerRef by = Time.time - blastAt - 8f < 0f ? blastBy : PlayerRef.None;
		if (round == null)
		{
			return;
		}
		round.RPC_Off(by, default(RpcInfo));
		blastAt = -100f;
		offCoolTill = Time.time + 1.2f;
		KillCam cam = KillCam.Local;
		Vector3 at = (cam != null && cam.head != null) ? cam.head.position : transform.position;
		if (offSound != null)
		{
			Sfx.Play(new AudioClip[1] { offSound }, at, 0.8f, 0.95f, 1.05f);
		}
		string line;
		if (by != PlayerRef.None && by != round.Runner.LocalPlayer)
		{
			NetworkApe ape = NetworkApe.Find(by);
			string name = ape != null ? ape.PlayerName : "";
			line = name != null && name.Length > 0 ? "BY " + name.ToUpperInvariant() : "YOU FELL";
		}
		else
		{
			line = "YOU FELL";
		}
		GillaToast.Show(GillaToast.NearerHand(at), "KNOCKED OFF", line, true);
		if (round.OutWhenOff || round.StartPlayers <= 1)
		{
			ComeBack();
			return;
		}
		MapEntry map = MapOf(round.Map);
		if (map == null || map.spawns == null || map.spawns.Length == 0)
		{
			return;
		}
		// back in at another spawn than the last
		spawnTurn = spawnTurn + UnityEngine.Random.Range(0, map.spawns.Length - 1) + 1;
		Put(map, spawnTurn);
	}

	// Killed in the fight (KillCam): that's off too.
	private void OnDied()
	{
		GillaPvpRound round = GillaPvpRound.Current;
		if (!inFight || round == null || !round.Live || round.Phase != 1)
		{
			return;
		}
		if (round.IsIn(round.Runner.LocalPlayer))
		{
			Off(round);
		}
	}

	// Back to the lobby: beside "arrive", spread out by player.
	private void ComeBack()
	{
		KillCam cam = KillCam.Local;
		if (cam != null && cam.Busy)
		{
			return;
		}
		inFight = false;
		blownAt = -1f;
		if (cam != null)
		{
			cam.Heal();
			cam.respawnAt = null;
		}
		if (arrive == null)
		{
			return;
		}
		NetworkBootstrap boot = NetworkBootstrap.Instance;
		float side = -1.6f;
		if (boot != null && boot.Runner != null)
		{
			PlayerRef me = boot.Runner.LocalPlayer;
			side = (me.PlayerId % 5 - 2) * 0.8f;
		}
		GillaTeleport.To(arrive.position + arrive.right * side, arrive.forward);
	}

	// The state authority drops barrels into the fight (faster as it goes on), or in HOT BARREL starts the
	// next hot barrel.
	private void DropBarrels(NetworkRunner runner, GillaPvpRound round)
	{
		if (round == null)
		{
			return;
		}
		if (round.Phase != 1 || barrelPrefab == null)
		{
			nextDrop = 0f;
			return;
		}
		MapEntry map = MapOf(round.Map);
		if (map == null || map.middle == null)
		{
			return;
		}
		if (round.Mode == 2)
		{
			if (!round.FuseBurning && round.Now >= round.NextHot)
			{
				round.StartHot();
			}
			return;
		}
		float since = round.Now - round.FightStarted;
		if (nextDrop <= 0f)
		{
			nextDrop = Time.time;
		}
		if (Time.time < nextDrop)
		{
			return;
		}
		int live = GillaPvpBarrel.All.Count(b => b != null && !b.Broken);
		int most = Mathf.Clamp(round.FightersHere + 4, 6, 18);
		float gap;
		if (since - 3f < 0f)
		{
			// the first rush: four quickly
			most = 4;
			gap = 0.35f;
		}
		else
		{
			gap = Mathf.Clamp01(since / 150f) * -1.5f + 2.4f;
		}
		nextDrop = Time.time + gap;
		if (live >= most)
		{
			return;
		}
		try
		{
			Vector2 c = UnityEngine.Random.insideUnitCircle * map.radius * 0.8f;
			Vector3 at = map.middle.position + new Vector3(c.x, map.dropHeight, c.y);
			Quaternion turn = Quaternion.Euler(UnityEngine.Random.Range(-20f, 20f), UnityEngine.Random.Range(0f, 360f), UnityEngine.Random.Range(-20f, 20f));
			runner.Spawn(barrelPrefab, (Vector3?)at, (Quaternion?)turn, null, GillaItemNet.Made(GillaItemNet.Maker.Game, null));
		}
		catch (Exception e)
		{
			Debug.LogWarning("[GillaPvpVote] couldn't drop a barrel: " + e.Message);
			nextDrop = Time.time + 3f;
		}
	}

	private static string Clock(int seconds)
	{
		return (seconds / 60).ToString() + ":" + (seconds % 60).ToString("00");
	}

	private static string ModeName(int mode)
	{
		if (mode == 2)
		{
			return "HOT BARREL";
		}
		if (mode == 1)
		{
			return "MOST KNOCK-OFFS";
		}
		return "LAST ONE STANDING";
	}

	public static string ModeTitle(int mode)
	{
		if (mode == 2)
		{
			return "HOT BARREL";
		}
		if (mode == 1)
		{
			return "KNOCK-OFFS";
		}
		return "LAST STANDING";
	}

	public static string NameOf(PlayerRef p)
	{
		if (GillaPvpRound.IsDummy(p))
		{
			return "DUMMY " + GillaPvpRound.DummyNumber(p).ToString();
		}
		NetworkApe ape = NetworkApe.Find(p);
		string name = ape != null ? ape.PlayerName : "";
		if (string.IsNullOrEmpty(name))
		{
			return "PLAYER " + p.PlayerId.ToString();
		}
		name = name.ToUpperInvariant();
		if (name.Length >= 15)
		{
			name = name.Substring(0, 14);
		}
		return name;
	}

	private static void Figure(GillaMapVote.Canvas c, string[] rows, int x, int y, int scale, Color32 body, Color32 face, Color32? eyes = null)
	{
		if (rows == null || c == null)
		{
			return;
		}
		for (int row = 0; row < rows.Length; row++)
		{
			string s = rows[row];
			if (s == null)
			{
				return;
			}
			int py = y + row * scale;
			int px = x;
			for (int col = 0; col < s.Length; col++, px += scale)
			{
				char ch = s[col];
				if (ch == '.')
				{
					continue;
				}
				Color32 colour = ch == '#' ? body : (ch == 'e' ? eyes.GetValueOrDefault(face) : face);
				c.Fill(new RectInt(px, py, scale, scale), colour);
			}
		}
	}

	// A gilla carrying a lit barrel on its shoulder (HOT BARREL).
	private static void CarrierFigure(GillaMapVote.Canvas c, int x, int y)
	{
		Figure(c, GillaFigure, x, y, 3, GillaWhite, GillaFace);
		Figure(c, BarrelFigure, x + 28, y - 3, 2, BarrelRed, BarrelDark);
		c.Fill(new RectInt(x + 36, y - 11, 2, 8), GillaFace);
		c.Fill(new RectInt(x + 35, y - 15, 4, 4), FuseLit);
	}

	private void Draw(GillaPvpRound round)
	{
		NetworkBootstrap boot = NetworkBootstrap.Instance;
		PlayerRef me = round != null ? round.Runner.LocalPlayer : PlayerRef.None;
		byte myVote = 255;
		byte myMode = 255;
		if (round != null)
		{
			byte v;
			if (round.Votes.TryGet(me, out v))
			{
				myVote = v;
			}
			if (round.ModeVotes.TryGet(me, out v))
			{
				myMode = v;
			}
		}
		// RECOVERY: the build calls a misnamed NetworkBootstrap getter here; PlayerCount by its use (the board's count).
		int players = boot != null ? boot.PlayerCount : 0;
		// What's on the screens, as a string: nothing's drawn again while it's the same.
		// RECOVERY: unsure — the format strings are the build's; the build's last Concat (inFight, the bootstrap's
		// string, the count) has no "|" literal and its argument order isn't clear, so the tail here is kept as it was.
		string key;
		if (round == null)
		{
			key = "none" + (boot != null && boot.Joining).ToString();
		}
		else
		{
			string state = string.Format("{0}|{1}|{2}|{3}|{4}|{5},{6},{7}|{8},{9},{10}|{11}|{12}", round.Phase, round.Map, round.Mode, myVote, myMode, round.VotesFor(0), round.VotesFor(1), round.VotesFor(2), round.ModeVotesFor(0), round.ModeVotesFor(1), round.ModeVotesFor(2), NameOf(round.HotHolder), round.FuseBurning);
			string clocks = string.Format("|{0}|{1}|{2}|{3}", Mathf.CeilToInt(round.VoteEnds - round.Now), Mathf.CeilToInt(round.ModeEnds - round.Now), Mathf.CeilToInt(round.FightEnds - round.Now), Mathf.CeilToInt(round.OverEnds - round.Now));
			string people = string.Format("|{0}|{1}|{2}|{3}|{4}", round.Standing().Count, string.Join(",", round.Knocks.Select(kv => kv.Key.PlayerId.ToString() + ":" + kv.Value.ToString())), round.Winner, round.IsOut(me), round.StartPlayers);
			key = state + clocks + people;
		}
		key = key + "|" + inFight.ToString() + "|" + (boot != null ? boot.OfflineWhy : "") + "|" + players.ToString();
		if (key == drawn)
		{
			return;
		}
		drawn = key;
		for (int i = 0; i < panelCanvas.Length; i++)
		{
			GillaMapVote.Canvas c = panelCanvas[i];
			if (c == null)
			{
				continue;
			}
			c.Clear(Black, Scan);
			Renderer cover = (panelCovers != null && i < panelCovers.Length) ? panelCovers[i] : null;
			if (round != null && i <= 2 && round.Phase == 3)
			{
				GillaMapVote.ShowCover(cover, null, 1f);
				DrawModePanel(c, i, round, myMode);
			}
			else if (round != null && round.Phase >= 1 && round.Phase <= 3)
			{
				DrawPlayingPanel(c, i, round, cover);
			}
			else
			{
				DrawMapPanel(c, i, round, myVote, cover);
			}
			c.Show();
		}
		DrawBoard(round, boot, players);
	}

	private void DrawMapPanel(GillaMapVote.Canvas c, int i, GillaPvpRound round, byte myVote, Renderer cover)
	{
		if (maps == null || c == null)
		{
			return;
		}
		if (i >= maps.Length)
		{
			GillaMapVote.ShowCover(cover, null, 1f);
			c.Outline(new RectInt(0, 0, 256, 208), Mid);
			c.Text(title, 128, 80, "NEW MAPS", DimText, 2, true);
			c.Text(text, 128, 104, "COMING SOON", DimText, 2, true);
			return;
		}
		bool mine = myVote == i;
		Color32 inner;
		if (mine)
		{
			c.Outline(new RectInt(0, 0, 256, 208), Picked);
			inner = Picked;
		}
		else
		{
			c.Outline(new RectInt(0, 0, 256, 208), Mid);
			inner = Low;
		}
		c.Outline(new RectInt(1, 1, 254, 206), inner);
		MapEntry map = maps[i];
		if (map == null)
		{
			return;
		}
		c.Text(title, 10, 6, map.label, HeadText, 2, false);
		GillaMapVote.ShowCover(cover, map.cover, 1f);
		if (round == null)
		{
			return;
		}
		int votes = round.VotesFor(i);
		string label = votes.ToString() + (votes == 1 ? " VOTE" : " VOTES");
		int w = text != null ? text.Measure(label, 1) : 40;
		c.Text(text, 246 - w, 10, label, votes > 0 ? WhiteText : DimText, 1, false);
		for (int k = 0; k < votes; k++)
		{
			c.Fill(new RectInt(12 + 10 * k, 166, 7, 7), Lit);
		}
		c.Text(text, 128, 186, mine ? "YOUR VOTE" : "POKE TO VOTE", mine ? HeadText : WhiteText, 2, true);
	}

	private void DrawModePanel(GillaMapVote.Canvas c, int mode, GillaPvpRound round, byte myMode)
	{
		bool mine = myMode == mode;
		Color32 inner;
		if (mine)
		{
			c.Outline(new RectInt(0, 0, 256, 208), Picked);
			inner = Picked;
		}
		else
		{
			c.Outline(new RectInt(0, 0, 256, 208), Mid);
			inner = Low;
		}
		c.Outline(new RectInt(1, 1, 254, 206), inner);
		c.Text(title, 10, 6, ModeTitle(mode), HeadText, 2, false);
		int votes = round.ModeVotesFor(mode);
		string label = votes.ToString() + (votes == 1 ? " VOTE" : " VOTES");
		int w = text != null ? text.Measure(label, 1) : 40;
		c.Text(text, 246 - w, 26, label, votes > 0 ? WhiteText : DimText, 1, false);
		// the ground they stand on
		c.Fill(new RectInt(20, 112, 216, 4), Ground);
		if (mode == 0)
		{
			// three gillas under a barrel
			for (int x = 30; x != 246; x += 72)
			{
				Figure(c, GillaFigure, x, 79, 3, GillaWhite, GillaFace);
			}
			Figure(c, BarrelFigure, 115, 44, 3, BarrelRed, BarrelDark);
		}
		else if (mode == 2)
		{
			CarrierFigure(c, 54, 79);
			Figure(c, GillaFigure, 163, 79, 3, GillaWhite, GillaFace);
		}
		else
		{
			// one big gilla, two small grey ones
			Figure(c, GillaFigure, 102, 57, 4, GillaWhite, GillaFace);
			Figure(c, GillaFigure, 14, 122, 2, C(90, 90, 90), C(50, 50, 50));
			Figure(c, GillaFigure, 212, 128, 2, C(90, 90, 90), C(50, 50, 50));
		}
		string first = mode == 1 ? "3 MINUTES. YOU COME BACK" : (mode == 2 ? "TAG SOMEONE TO PASS IT ON" : "FALL OFF AND YOU'RE OUT");
		string second = mode == 1 ? "MOST KNOCK-OFFS WINS" : (mode == 2 ? "HAVE IT WHEN IT BLOWS: OUT" : "LAST APE ON THE ISLAND WINS");
		c.Text(text, 128, 140, first, WhiteText, 1, true);
		c.Text(text, 128, 152, second, WhiteText, 1, true);
		for (int k = 0; k < votes; k++)
		{
			c.Fill(new RectInt(12 + 10 * k, 166, 7, 7), Lit);
		}
		c.Text(text, 128, 186, mine ? "YOUR VOTE" : "POKE TO VOTE", mine ? HeadText : WhiteText, 2, true);
	}

	// The panels during the fight: the map, the mode, the knock-offs table.
	private void DrawPlayingPanel(GillaMapVote.Canvas c, int i, GillaPvpRound round, Renderer cover)
	{
		MapEntry map = MapOf(round.Map);
		byte phase = round.Phase;
		// while the modes are being picked the panels after them count from 0
		int k = phase == 3 ? i - 3 : i;
		if (k == 0 || phase == 3)
		{
			c.Outline(new RectInt(0, 0, 256, 208), Lit);
			c.Outline(new RectInt(1, 1, 254, 206), Low);
			c.Text(title, 10, 6, map != null ? map.label : "MAP", HeadText, 2, false);
			GillaMapVote.ShowCover(cover, map != null ? map.cover : null, 1f);
			c.Text(text, 128, 186, phase == 3 ? "PLAYING NEXT" : (phase == 2 ? "GAME OVER" : "PLAYING NOW"), HeadText, 2, true);
			return;
		}
		GillaMapVote.ShowCover(cover, null, 1f);
		c.Outline(new RectInt(0, 0, 256, 208), Mid);
		c.Outline(new RectInt(1, 1, 254, 206), Low);
		if (k == 1)
		{
			int mode = round.Mode;
			c.Text(title, 10, 6, ModeTitle(mode), HeadText, 2, false);
			c.Fill(new RectInt(20, 112, 216, 4), Ground);
			string first;
			if (mode == 2)
			{
				CarrierFigure(c, 108, 79);
				first = "TAG SOMEONE TO PASS IT ON";
			}
			else
			{
				Figure(c, BarrelFigure, 115, 70, 3, BarrelRed, BarrelDark);
				first = "GRAB A BARREL. THROW IT";
			}
			c.Text(text, 128, 140, first, WhiteText, 1, true);
			// RECOVERY: unsure — the three lines are the build's; this method's ISIL is cut short, so which of
			// "KNOCK THEM OFF THE ISLAND" / "LAST APE ON THE ISLAND WINS" goes with mode 1 vs 0 is read by meaning.
			string second = mode == 2 ? "DON'T HAVE IT WHEN IT BLOWS" : (mode == 1 ? "KNOCK THEM OFF THE ISLAND" : "LAST APE ON THE ISLAND WINS");
			c.Text(text, 128, 152, second, WhiteText, 1, true);
			int standing = round.Standing().Count;
			string bottom = round.OutWhenOff ? standing.ToString() + " STILL STANDING" : round.FightersHere.ToString() + " PLAYING";
			c.Text(text, 128, 186, bottom, HeadText, 2, true);
			return;
		}
		// the top seven knock-offs of those still in the room
		c.Text(title, 10, 6, "KNOCK-OFFS", HeadText, 2, false);
		List<KeyValuePair<PlayerRef, byte>> rows = round.Knocks
			.Where(kv => kv.Value != 0 && round.InRoom(kv.Key))
			.OrderByDescending(kv => kv.Value)
			.ThenBy(kv => kv.Key.AsIndex)
			.Take(7)
			.ToList();
		if (rows.Count == 0)
		{
			c.Text(text, 128, 90, "NONE YET", DimText, 2, true);
		}
		int y = 30;
		for (int j = 0; j < rows.Count; j++, y += 20)
		{
			PlayerRef who = rows[j].Key;
			PlayerRef me = round.Runner.LocalPlayer;
			bool outNow = round.IsOut(who);
			Color32[] colour = me == who ? HeadText : (outNow ? DimText : WhiteText);
			c.Text(text, 14, y + 4, (j + 1).ToString() + ". " + NameOf(who), colour, 1, false);
			string count = rows[j].Value.ToString();
			int w = text != null ? text.Measure(count, 2) : 20;
			c.Text(text, 242 - w, y, count, colour, 2, false);
		}
	}

	private void DrawBoard(GillaPvpRound round, NetworkBootstrap boot, int players)
	{
		GillaMapVote.Canvas b = boardCanvas;
		if (b == null)
		{
			return;
		}
		b.Clear(Black, Scan);
		b.Outline(new RectInt(0, 0, 512, 128), Mid);
		for (int x = 8; x < 504; x += 14)
		{
			b.Fill(new RectInt(x, 2, 8, 2), Lit);
		}
		b.Text(title, 256, 8, "BARREL PVP", HeadText, 2, true);
		string head;
		string clock;
		string line;
		Color32[] headColour = WhiteText;
		Color32[] clockColour;
		if (round == null)
		{
			head = (boot != null && boot.Joining) ? "CONNECTING..." : "OFFLINE";
			clock = "-:--";
			clockColour = DimText;
			// RECOVERY: the build calls a misnamed NetworkBootstrap string getter; OfflineWhy by its use.
			line = boot != null ? boot.OfflineWhy : null;
			if (string.IsNullOrEmpty(line))
			{
				line = "THE VOTE NEEDS A ROOM ON THE NETWORK";
			}
		}
		else if (round.Phase == 3)
		{
			head = "PICK A MODE. ENDS IN";
			clock = Clock(Mathf.Max(Mathf.CeilToInt(round.ModeEnds - round.Now), 0));
			clockColour = WhiteText;
			MapEntry map = MapOf(round.Map);
			line = "NEXT MAP: " + (map != null ? map.label : "?") + ". LOOKING LIKE " + ModeName(round.NextMode);
		}
		else if (round.Phase == 0)
		{
			float voteEnds = round.VoteEnds;
			int secs;
			if (voteEnds > 0f)
			{
				head = "VOTING ENDS IN";
				secs = Mathf.Max(Mathf.CeilToInt(voteEnds - round.Now), 0);
			}
			else
			{
				head = round.Enough ? "VOTE FOR A MAP" : string.Format("NEED {0} PLAYERS", 2);
				secs = 20;
			}
			clock = Clock(secs);
			clockColour = voteEnds > 0f ? WhiteText : DimText;
			line = round.Enough ? "PICK A MAP TO VOTE. THEN PICK THE MODE" : "WAITING FOR ANOTHER PLAYER. PICK A MAP TO VOTE";
		}
		else if (round.Phase == 1)
		{
			head = ModeName(round.Mode);
			clock = Clock(Mathf.Max(Mathf.CeilToInt(round.FightEnds - round.Now), 0));
			clockColour = HeadText;
			PlayerRef me = round.Runner.LocalPlayer;
			int mode = round.Mode;
			if (mode == 2)
			{
				int standing = round.Standing().Count;
				PlayerRef holder = round.HotHolder;
				if (round.IsOut(me))
				{
					line = string.Format("YOU'RE OUT. {0} STILL STANDING", standing);
				}
				else if (round.FuseBurning && holder != PlayerRef.None)
				{
					line = holder == me ? "YOU HAVE THE HOT BARREL. TAG SOMEONE!" : NameOf(holder) + " HAS THE HOT BARREL";
				}
				else
				{
					line = string.Format("NEXT BARREL COMING. {0} STILL STANDING", standing);
				}
			}
			else if (mode == 0)
			{
				int standing = round.Standing().Count;
				line = round.IsOut(me) ? string.Format("YOU'RE OUT. {0} STILL STANDING", standing) : string.Format("{0} OF {1} STILL STANDING", standing, round.StartPlayers);
			}
			else
			{
				KeyValuePair<PlayerRef, byte> top = round.Knocks
					.Where(kv => round.InRoom(kv.Key) && kv.Value != 0)
					.OrderByDescending(kv => kv.Value)
					.FirstOrDefault();
				line = top.Value != 0 ? string.Format("MOST KNOCK-OFFS: {0} ({1})", NameOf(top.Key), top.Value) : "NO KNOCK-OFFS YET";
				byte inIt;
				if (round.Players.TryGet(me, out inIt))
				{
					line = line + string.Format(". YOURS: {0}", round.KnocksOf(me));
				}
			}
		}
		else
		{
			PlayerRef winner = round.Winner;
			PlayerRef me = round.Runner.LocalPlayer;
			if (winner != PlayerRef.None)
			{
				head = NameOf(winner) + " WINS!";
				headColour = winner == me ? RedText : HeadText;
			}
			else
			{
				head = round.StartPlayers < 2 ? "ROUND OVER" : (round.Mode == 1 ? "IT'S A TIE!" : "NOBODY WINS!");
				headColour = HeadText;
			}
			clock = Clock(Mathf.Max(Mathf.CeilToInt(round.OverEnds - round.Now), 0));
			clockColour = HeadText;
			line = "BACK TO THE LOBBY WHEN THE CLOCK RUNS OUT";
		}
		b.Text(text, 256, 28, head, headColour, 2, true);
		b.Text(text, 256, 46, clock, clockColour, 6, true);
		b.Text(text, 256, 96, line, HeadText, 1, true);
		b.Text(text, 256, 110, "PLAYERS IN THE ROOM: " + players.ToString(), DimText, 1, true);
		b.Show();
	}
}
