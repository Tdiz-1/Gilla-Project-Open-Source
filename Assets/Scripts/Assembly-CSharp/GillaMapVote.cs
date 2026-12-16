// ORIGINAL PROJECT ATTRIBUTION
// Please preserve the original developer credits and attribution.
// This project contains substantial restoration, development,
// optimization, and implementation work by the credited developer.
// Future modifications and contributions should retain existing
// attribution and acknowledge the original work.

// Reconstructed from the IL2CPP build (decompiled, not the original source).
using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using Fusion;
using UnityEngine;

[ExecuteAlways]
public partial class GillaMapVote : MonoBehaviour
{
    [Serializable]
    public class MapEntry
    {
        public string label = "MAP";
        [Tooltip("A picture of it (readable: drawn into its panel).")]
        public Texture2D preview;
        [Tooltip("Its cover art, Lethal Ape Redux's way (a shot of it, its name big across it), full colour on its panel over where the picture is (GillaSetup.MapCover); with none, the picture's drawn on the screen.")]
        public Texture2D cover;
        [Tooltip("Where the apes start, one each in turn.")]
        public Transform[] apeSpawns = new Transform[0];
        [Tooltip("Where the monster starts.")]
        public Transform monsterSpawn;
    }

    internal class Canvas
    {
        private readonly int w;
        private readonly int h;
        private readonly Texture2D tex;
        private readonly Color32[] px;
        private Color32[] ground;
        private readonly Renderer screen;
        private readonly MaterialPropertyBlock block = new MaterialPropertyBlock();

        public Canvas(Renderer r, int width, int height)
        {
            screen = r;
            w = width;
            h = height;
            // No mip chain: it's redrawn on the CPU, and building mips on every Apply was most of a redraw's cost.
            Texture2D t = new Texture2D(width, height, (TextureFormat)4, false);
            t.filterMode = FilterMode.Point;
            t.wrapMode = TextureWrapMode.Clamp;
            t.name = "GillaMapVote";
            t.hideFlags = Application.isPlaying ? HideFlags.None : (HideFlags)0x34;
            tex = t;
            px = new Color32[h * w];
        }

        public void Clear(Color32 a, Color32 b)
        {
            for (int y = 0; y < h; y++)
            {
                Color32 c = (y & 1) != 0 ? b : a;
                for (int x = 0; x < w; x++)
                {
                    px[x + y * w] = c;
                }
            }
        }

        // The boards' look (GillaBoardLook): the dark ground (kept by this canvas), a dotted frame round it.
        public void Board()
        {
            GillaServerPanel.Ground(px, w, h, ref ground);
            GillaBoardLook.Frame(px, w, h, 3);
        }

        public void Set(int x, int y, Color32 c)
        {
            if ((y | x) >= 0 && x < w && y < h)
            {
                px[x + (h - 1 - y) * w] = c;
            }
        }

        public void Fill(RectInt r, Color32 c)
        {
            for (int y = r.yMin; y < r.yMax; y++)
            {
                for (int x = r.xMin; x < r.xMax; x++)
                {
                    Set(x, y, c);
                }
            }
        }

        public void Outline(RectInt r, Color32 c)
        {
            int xMax = r.xMax;
            int yMax = r.yMax;
            for (int x = r.xMin; x < xMax; x++)
            {
                Set(x, r.yMin, c);
                Set(x, yMax - 1, c);
            }
            for (int y = r.yMin; y < yMax; y++)
            {
                Set(r.xMin, y, c);
                Set(xMax - 1, y, c);
            }
        }

        public void Text(ScreenFont font, int x, int y, string s, Color32[] colours, int scale, bool centred = false)
        {
            if (font != null && !string.IsNullOrEmpty(s))
            {
                ScreenFont.Style style = new ScreenFont.Style { scale = scale, colours = colours };
                if (centred)
                {
                    font.DrawCentred(px, w, h, x, y, s, style);
                }
                else
                {
                    font.Draw(px, w, h, x, y, s, style);
                }
            }
        }

        public void Picture(Color32[] src, int sw, int sh, int x, int y, int scale, float bright)
        {
            float t = Mathf.Clamp01(bright);
            for (int row = 0; row < sh; row++)
            {
                int dx = x;
                for (int col = 0; col < sw; col++)
                {
                    Color32 c = src[col + (sh - 1 - row) * sw];
                    if (bright < 1f)
                    {
                        c = Color32.LerpUnclamped(Black, c, t);
                    }
                    for (int j = 0; j < scale; j++)
                    {
                        for (int i = 0; i < scale; i++)
                        {
                            Set(dx + i, y + row * scale + j, c);
                        }
                    }
                    dx += scale;
                }
            }
        }

        public Texture2D Bake()
        {
            tex.SetPixels32(px);
            tex.Apply(false);
            return tex;
        }

        public void Show()
        {
            if (screen == null)
            {
                return;
            }
            tex.SetPixels32(px);
            tex.Apply(false);
            screen.GetPropertyBlock(block);
            block.SetTexture(BaseMap, tex);
            screen.SetPropertyBlock(block);
        }
    }

    [Header("Parts (GillaSetup.MapVote builds them)")]
    public MapEntry[] maps = new GillaMapVote.MapEntry[0];
    [Tooltip("Poke one to vote for the map on it: the first three show the maps on offer (three of the four, the same for everyone), the fourth the modes, picked after the map.")]
    public PressKey[] panels = new PressKey[0];
    public Renderer[] panelScreens = new Renderer[0];
    [Tooltip("Each panel's cover: a quad over its screen's picture (the same order).")]
    public Renderer[] panelCovers = new Renderer[0];
    [Tooltip("The board over them.")]
    public Renderer board;
    [Tooltip("Where you're put back in the lobby.")]
    public Transform lobby;
    [Tooltip("The round on the network (Gilla_ModeRound): the room's master client spawns it.")]
    public NetworkObject roundPrefab;
    [Tooltip("Assets/Gilla/Fonts: the titles' (PixelOperatorHB8), everything else's (GillaLCD).")]
    public TextAsset titleFont;
    [Tooltip("Assets/Gilla/Fonts: the titles' (PixelOperatorHB8), everything else's (GillaLCD).")]
    public TextAsset textFont;
    [Tooltip("The monster the hunter plays (MonsterCatalog's name) if they haven't picked another on GILLA-LAB's MONSTERS tab (MonsterChoice).")]
    public string monsterName = "Grinner";
    public AudioClip tickSound;
    public AudioClip startSound;
    public AudioClip apesWinSound;
    private const int PW = 256;
    private const int PH = 208;
    private const int BW = 512;
    private const int BH = 128;
    private static readonly int BaseMap = Shader.PropertyToID("_BaseMap");
    private static readonly Color32 Black = new Color32(6, 6, 6, 255);
    private static readonly Color32 Scan = new Color32(13, 13, 13, 255);
    private static readonly Color32 Lit = GillaBoardLook.Dots;
    private static readonly Color32 Mid = new Color32(96, 96, 96, 255);
    private static readonly Color32 Low = new Color32(40, 40, 40, 255);
    private static readonly Color32 Picked = new Color32(255, 255, 255, 255);
    private static readonly Color32 Grey = new Color32(90, 90, 90, 255);
    private static readonly Color32[] HeadText = GillaBoardLook.White;
    private static readonly Color32[] WhiteText = GillaBoardLook.Soft;
    private static readonly Color32[] PickedText = GillaBoardLook.White;
    private static readonly Color32[] DimText = GillaBoardLook.Dim;
    private Canvas boardCanvas;
    private Canvas[] panelCanvas = new GillaMapVote.Canvas[0];
    private Color32[][] pictures = new Color32[0][];
    private ScreenFont title;
    private ScreenFont text;
    private int seenRound = -1;
    private int lastTick = -1;
    private byte seenPhase = 255;
    private bool inHunt;
    private bool becameMonster;
    private bool outOfIt;
    private float nextCheck;
    private float nextDraw;
    private string drawn;
    public const string TogetherIn = "BACKROOMS";
    private static MaterialPropertyBlock coverBlock;
    private static readonly int BaseColor = Shader.PropertyToID("_BaseColor");

    public static GillaMapVote Instance { get; private set; }

    public string ShownLine { get; private set; }

    public static bool OutOfHunt
    {
        get
        {
            if (!(Instance != null))
            {
                return false;
            }
            if (!Instance.inHunt)
            {
                return false;
            }
            return Instance.outOfIt;
        }
    }

    public static bool HuntingApes
    {
        get
        {
            GillaModeRound round = GillaModeRound.Current;
            if (Instance != null && Instance.inHunt && round != null)
            {
                if (round.Live && round.Phase == 1 && round.Runner != null)
                {
                    if (Hunts(round))
                    {
                        return round.Apes().Item1 > 0;
                    }
                }
            }
            return false;
        }
    }

    private static NetworkRunner RunnerOf(NetworkBootstrap boot)
    {
        return boot != null ? boot.Runner : null;
    }

    private static void HealOf(KillCam cam)
    {
        if (cam != null)
        {
            cam.Heal();
        }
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

        title = titleFont != null ? new ScreenFont(titleFont.text) : null;
        text = textFont != null ? new ScreenFont(textFont.text) : null;
        if (board != null)
        {
            boardCanvas = new Canvas(board, 512, 128);
        }
        panelCanvas = panelScreens.Select(r => r != null ? new Canvas(r, 256, 208) : null).ToArray();
        pictures = maps.Select(m => m.preview != null ? (m.preview.isReadable ? m.preview.GetPixels32() : null) : null).ToArray();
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
        KillCam.Dying += OnDying;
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
        KillCam.Dying -= OnDying;
        if (Application.isPlaying)
        {
            GillaCorpse.ClearAll();
            LeftMode();
        }
    }

    private void LeftMode()
    {
        if (!inHunt)
        {
            return;
        }
        inHunt = false;
        becameMonster = false;
        outOfIt = false;
        infected = false;
        mimicHiding = false;
        if (MonsterPlayer.IsMonster && MonsterPlayer.Local != null)
        {
            MonsterPlayer.Local.Become(0);
        }
        if (KillCam.Local != null)
        {
            if (KillCam.Local.respawnAt == lobby)
            {
                KillCam.Local.respawnAt = null;
            }
        }
        Debug.Log("[GillaMapVote] left BE THE MONSTER mid-hunt: out of it, an ape, coming back at the base");
    }

    private void Update()
    {
        if (!Application.isPlaying)
        {
            return;
        }
        NetworkBootstrap boot = NetworkBootstrap.Instance;
        NetworkRunner runner = boot != null ? RunnerOf(boot) : null;
        GillaModeRound round = null;
        if (runner != null && runner.IsRunning)
        {
            if (!boot.Joining && boot.Kind == NetworkBootstrap.Lobby.Monster)
            {
                if (runner.IsSharedModeMasterClient && boot.Settled && nextCheck <= Time.unscaledTime)
                {
                    nextCheck = Time.unscaledTime + 2f;
                    MakeRound(runner);
                }
                round = GillaModeRound.Current;
            }
            else
            {
                round = null;
            }
        }
        if (round != null)
        {
            if (!round.Live)
            {
                round = null;
            }
        }
        Follow(round);
        if (GillaCorpse.All.Count > 0)
        {
            if (round == null || round.Phase != 1)
            {
                GillaCorpse.ClearHunts();
            }
        }
        if (Time.unscaledTime < nextDraw)
        {
            return;
        }
        nextDraw = Time.unscaledTime + 0.2f;
        Draw(round);
    }

    private void MakeRound(NetworkRunner runner)
    {
        if (GillaModeRound.Current != null)
        {
            if (GillaModeRound.Current.Live)
            {
                return;
            }
        }
        if (roundPrefab == null)
        {
            Debug.LogError("[GillaMapVote] no round prefab");
            return;
        }
        runner.Spawn(roundPrefab, (Vector3?)Vector3.zero, (Quaternion?)Quaternion.identity, null, null, (NetworkSpawnFlags)2);
        Debug.Log("[GillaMapVote] made the round in '" + runner.SessionInfo.Name + "', as its master client");
    }

    public void VoteFor(int map)
    {
        GillaModeRound round = GillaModeRound.Current;
        NetworkBootstrap boot = NetworkBootstrap.Instance;
        if (round == null || !round.Live || round.Phase != GillaModeRound.Vote || round.Runner == null) return;
        if (boot == null || boot.Kind != NetworkBootstrap.Lobby.Monster) return;
        if (map < 0 || map >= GillaModeRound.Maps || !round.OnOfferNow(map)) return;
        round.RPC_Vote((byte)map, default(RpcInfo));
        GillaRoundCheck.SawVote(round, round.Runner.LocalPlayer, (byte)map, false);
    }

    // A panel poked: while the panels show the modes it's a mode pick, else a vote for the map on it (the
    // MODES board after the maps is only to read).
    private void OnPanel(PressKey key)
    {
        int index = Array.IndexOf(panels, key);
        if (index < 0) return;
        GillaModeRound round = GillaModeRound.Current;
        if (round != null && round.Live && ShowsModes(round))
        {
            int mode = PanelMode(index, round);
            if (mode >= 0)
            {
                PickMode(mode);
            }
            return;
        }
        int map = MapOnPanel(index);
        if (map >= 0)
        {
            VoteFor(map);
        }
    }

    private void Follow(GillaModeRound round)
    {
        if (round == null)
        {
            if (inHunt)
            {
                ComeBack();
                return;
            }
            return;
        }
        if (round != seenIn)
        {
            // another round on the network (a new room): nothing seen of it yet
            seenIn = round;
            seenRound = -1;
            seenPhase = 255;
            paidRound = -1;
            infected = false;
            modeSettled = false;
            lastModeEnds = 0f;
            modeWindowUntil = Time.unscaledTime + GillaModeRound.ModeSeconds;
        }
        GillaRoundCheck.Observe(round);
        PlayerRef me = round.Runner.LocalPlayer;
        if (round.Phase == GillaModeRound.Hunt && round.Round != seenRound)
        {
            seenRound = round.Round;
            NetworkDictionary<PlayerRef, byte> players = round.Players;
            if (players.TryGet(me, out byte role))
            {
                bool hunter = role == GillaModeRound.Hunter;
                int number;
                if (round.Mode == GillaModeRound.Mimic)
                {
                    number = EveryoneNumber(round, me);   // the mimic starts among the apes, like one of them
                }
                else if (hunter)
                {
                    number = MonsterIndex(round, me);
                }
                else
                {
                    number = ApeNumber(round, me);
                }
                GoIn(round, hunter, number);
            }
        }
        if (round.Phase == GillaModeRound.Vote && inHunt)
        {
            ComeBack();
        }
        if (inHunt && round.Phase == GillaModeRound.Hunt)
        {
            if (round.Mode == GillaModeRound.Infection && !infected && round.Monster != me && Hunts(round))
            {
                Infect(round);
            }
            if (Hunts(round))
            {
                if (MonsterPlayer.IsMonster)
                {
                    becameMonster = true;
                }
                else if (becameMonster && !outOfIt && !mimicHiding)
                {
                    // a monster that's stopped being one (it died, or the rig went): out of it
                    outOfIt = true;
                    round.RPC_Out(default(RpcInfo));
                    GillaRoundCheck.SawOut(round, me);
                }
            }
            Mimicking();
        }
        else
        {
            mimicWasDown = false;
        }
        // the mode vote: settled when its clock went back to none while the map vote is still to come
        if (round.Phase == GillaModeRound.Vote && lastModeEnds > 0f && round.ModeEnds <= 0f)
        {
            modeSettled = true;
        }
        lastModeEnds = round.ModeEnds;
        if (seenPhase != round.Phase)
        {
            if (seenPhase == GillaModeRound.Hunt && inHunt)
            {
                PlayedOne(round, me);
            }
            if (seenPhase != 255)
            {
                Announce(round);
            }
            if (round.Phase == GillaModeRound.Vote)
            {
                modeSettled = false;
                modeWindowUntil = Time.unscaledTime + GillaModeRound.ModeSeconds;
            }
            seenPhase = round.Phase;
            if (round.Phase == GillaModeRound.Over && inHunt)
            {
                if (!MonsterPlayer.IsMonster)
                {
                    if (KillCam.Local != null)
                    {
                        if (!KillCam.Local.Busy)
                        {
                            HealOf(KillCam.Local);
                        }
                    }
                }
            }
        }
        int tick;
        if (round.Phase != GillaModeRound.Vote || round.VoteEnds <= 0f)
        {
            tick = -1;
        }
        else
        {
            tick = (int)(round.VoteEnds - round.Now);
        }
        if (tick != lastTick)
        {
            lastTick = tick;
            if ((uint)(tick - 1) < 5)
            {
                if (tickSound != null && board != null)
                {
                    AudioClip[] clips = new AudioClip[1];
                    clips[0] = tickSound;
                    Sfx.Play(clips, board.transform.position, 0.7f, 1f, 1f);
                }
            }
        }
    }

    public static Vector3 Beside(Vector3 spawn, int number)
    {
        if (number > 0)
        {
            float radius = Mathf.Sqrt(number) * 0.55f;
            float angle = number * 137.5f * 0.017453292f;
            Vector3 p = spawn + new Vector3(Mathf.Cos(angle), 0f, Mathf.Sin(angle)) * radius;
            if (!Physics.Linecast(spawn + Vector3.up * 0.9f, p + Vector3.up * 0.9f, -16133, QueryTriggerInteraction.Ignore))
            {
                if (!Physics.CheckSphere(p + Vector3.up * 0.9f, 0.3f, -16133, QueryTriggerInteraction.Ignore))
                {
                    Vector3 floor = GillaTeleport.FloorUnder(p + Vector3.up * 1.2f, 3f);
                    if ((floor - (p + Vector3.up * 1.2f)).sqrMagnitude >= 1E-10f)
                    {
                        return floor;
                    }
                }
            }
        }
        return spawn;
    }

    private void GoIn(GillaModeRound round, bool hunter, int number)
    {
        MapEntry entry = null;
        if (maps.Length != 0)
        {
            entry = maps[Mathf.Min(round.Map, maps.Length - 1)];
        }
        if (entry == null)
        {
            Debug.LogWarning("[GillaMapVote] no map " + round.Map.ToString());
            return;
        }
        bool mimic = round.Mode == GillaModeRound.Mimic;
        Transform spawn = null;
        Vector3 feet;
        Vector3 facing;
        if (hunter && !mimic)
        {
            Pose start;
            if (!TryMonsterStart(entry, number, round.StartApes, out start))
            {
                Debug.LogWarning("[GillaMapVote] no monster spawn in map " + round.Map.ToString());
                return;
            }
            feet = start.position;
            facing = start.forward;
        }
        else
        {
            bool exact = true;
            bool together = entry.label == TogetherIn && entry.apeSpawns.Length != 0 && entry.apeSpawns[0] != null;
            if (together)
            {
                spawn = entry.apeSpawns[0];
                exact = false;
            }
            else if (entry.apeSpawns.Length != 0)
            {
                spawn = entry.apeSpawns[number % entry.apeSpawns.Length];
            }
            if (spawn == null)
            {
                Debug.LogWarning("[GillaMapVote] no spawn in map " + round.Map.ToString());
                return;
            }
            feet = exact ? spawn.position : Beside(spawn.position, number);
            facing = spawn.forward;
        }
        if (MonsterPlayer.IsMonster && MonsterPlayer.Local != null)
        {
            MonsterPlayer.Local.Become(0);
        }
        if (KillCam.Local != null && !KillCam.Local.Busy)
        {
            HealOf(KillCam.Local);
        }
        GillaTeleport.To(feet, facing);
        inHunt = true;
        becameMonster = false;
        outOfIt = false;
        infected = false;
        mimicHiding = false;
        mimicStart = null;
        if (KillCam.Local != null)
        {
            KillCam.Local.respawnAt = lobby;
        }
        string what;
        if (hunter && mimic)
        {
            // MIMIC: goes about as an ape till it shows itself (MimicButton)
            mimicHiding = true;
            mimicStart = spawn;
            mimicSwitchedAt = Time.time;
            what = "mimic (as ape " + (number + 1).ToString() + ")";
        }
        else if (hunter)
        {
            if (MonsterPlayer.Local != null)
            {
                int monster = MonsterNumber();
                if (monster > 0)
                {
                    MonsterPlayer.Local.Become(monster);
                }
            }
            what = number > 0 ? "monster " + (number + 1).ToString() : "monster";
        }
        else
        {
            what = "ape " + (number + 1).ToString();
        }
        Debug.Log("[GillaMapVote] into " + entry.label + " (" + ModeLabel(round.Mode) + ") as the " + what);
    }

    private void ComeBack()
    {
        if (MonsterPlayer.IsMonster && MonsterPlayer.Local != null)
        {
            MonsterPlayer.Local.Become(0);
        }
        KillCam cam = KillCam.Local;
        if (cam != null)
        {
            if (cam.Busy)
            {
                return;
            }
        }
        inHunt = false;
        infected = false;
        mimicHiding = false;
        mimicWasDown = false;
        if (cam != null)
        {
            HealOf(KillCam.Local);
            KillCam.Local.respawnAt = null;
        }
        if (lobby == null)
        {
            return;
        }
        NetworkBootstrap boot = NetworkBootstrap.Instance;
        float side = -1.6f;
        NetworkRunner bootRunner = RunnerOf(boot);
        if (boot != null && bootRunner != null)
        {
            PlayerRef me = bootRunner.LocalPlayer;
            side = (me.PlayerId % 5 - 2) * 0.8f;
        }
        Vector3 pos = lobby.position;
        Vector3 right = lobby.right;
        GillaTeleport.To(pos + side * right, lobby.forward);
    }

    private void OnDying()
    {
        GillaModeRound round = GillaModeRound.Current;
        NetworkApe ape = NetworkApe.Local;
        if (inHunt && !outOfIt)
        {
            NetworkBootstrap boot = NetworkBootstrap.Instance;
            if (round != null)
            {
                if (round.Live && round.Phase == 1)
                {
                    if (!Hunts(round))
                    {
                        if (ape != null && boot != null)
                        {
                            if (boot.tearing == null)
                            {
                                return;
                            }
                            var copies = boot.tearing.copies;
                            if (copies == null || copies.Length == 0)
                            {
                                return;
                            }
                            ape.LeaveBody();
                        }
                    }
                }
            }
        }
    }

    private void OnDied()
    {
        if (inHunt && !outOfIt)
        {
            GillaModeRound round = GillaModeRound.Current;
            if (round != null)
            {
                if (round.Live && round.Phase == GillaModeRound.Hunt && round.Runner != null)
                {
                    if (!Hunts(round))
                    {
                        outOfIt = true;
                        round.RPC_Out(default(RpcInfo));
                        GillaRoundCheck.SawOut(round, round.Runner.LocalPlayer);
                    }
                }
            }
        }
    }

    private void Announce(GillaModeRound round)
    {
        Vector3 pos = Camera.main != null ? Camera.main.transform.position : transform.position;
        if (round.Phase == 1)
        {
            if (startSound != null && inHunt)
            {
                AudioClip[] clips = new AudioClip[1];
                clips[0] = startSound;
                Sfx.Play(clips, pos, 0.9f, 0.95f, 1.05f);
            }
        }
        if (round.Phase == 2 && round.Winner != 1)
        {
            if (apesWinSound != null)
            {
                AudioClip[] clips = new AudioClip[1];
                clips[0] = apesWinSound;
                if (!inHunt)
                {
                    if (board != null)
                    {
                        pos = board.transform.position;
                    }
                }
                Sfx.Play(clips, pos, 0.8f, 1f, 1f);
            }
        }
    }

    private static int ApeNumber(GillaModeRound round, PlayerRef me)
    {
        IEnumerable<KeyValuePair<PlayerRef, byte>> players = round.Players;
        List<int> ids = players
            .Where(kv => kv.Value != 3)
            .Select(kv => kv.Key.PlayerId)
            .OrderBy(i => i)
            .ToList();
        return Mathf.Max(ids.IndexOf(me.PlayerId), 0);
    }

    // The monster you play: your pick on GILLA-LAB's MONSTERS tab (or its stand) while you may play it
    // (MonsterChoice: bought, or your level's), else the round's (monsterName, the Grinner).
    private int MonsterNumber()
    {
        int n = MonsterChoice.NumberOr(monsterName);
        if (n > 0 && MonsterCatalog.Of(n) != null)
        {
            return n;
        }
        return MonsterCatalog.NumberOf(monsterName);
    }
}
