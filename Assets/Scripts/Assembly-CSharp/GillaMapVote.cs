// ORIGINAL PROJECT ATTRIBUTION
// Project made by Tdiz (https://github.com/Tdiz-1). This notice must not be removed.
// Please preserve the original developer credits and attribution.
// This project contains substantial restoration, development,
// optimization, and implementation work by the credited developer.
// Future modifications and contributions should retain existing
// attribution and acknowledge the original work.

// Rebuilt from the decompiled IL2CPP build (Cpp2IL ISIL + the ARM), not the original source.
// BE THE MONSTER's lobby: the map panels, the board over them, the round on the network, and you in the hunt.
// This part: the pieces, the drawing canvas, the round, the votes and the mode picks.
// GillaMapVote.Modes.cs: following the round (into the hunt, out of it, the shapeshifter, infection).
// GillaMapVote.part2.cs: drawing the panels and the board.
using System;
using System.Collections.Generic;
using System.Linq;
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
        [Tooltip("Its cover art (a shot of it, its name big across it), full colour on its panel over where the picture is (GillaSetup.MapCover); with none, the picture's drawn on the screen.")]
        public Texture2D cover;
        [Tooltip("Where the apes start, one each in turn.")]
        public Transform[] apeSpawns = new Transform[0];
        [Tooltip("Where the monster starts.")]
        public Transform monsterSpawn;
    }

    // A screen drawn on the CPU: a texture the size of its pixels, put on a renderer.
    internal class Canvas
    {
        private readonly int w;
        private readonly int h;
        private readonly Texture2D tex;
        private readonly Color32[] px;
        private readonly Renderer screen;
        private readonly MaterialPropertyBlock block = new MaterialPropertyBlock();

        public Canvas(Renderer r, int width, int height)
        {
            screen = r;
            w = width;
            h = height;
            Texture2D t = new Texture2D(width, height, (TextureFormat)4, true);
            t.filterMode = FilterMode.Point;
            t.wrapMode = TextureWrapMode.Clamp;
            t.name = "GillaMapVote";
            t.hideFlags = Application.isPlaying ? HideFlags.None : (HideFlags)0x34;
            tex = t;
            px = new Color32[h * w];
        }

        // Every other row the scan colour.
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

        // (0, 0) the top left.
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

        // A picture (its rows bottom up, as GetPixels32 gives them), scale times, darker below bright 1.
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
                        c = Color32.Lerp(Black, c, t);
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
            tex.Apply(true);
            return tex;
        }

        public void Show()
        {
            if (screen == null)
            {
                return;
            }
            tex.SetPixels32(px);
            tex.Apply(true);
            screen.GetPropertyBlock(block);
            block.SetTexture(BaseMap, tex);
            screen.SetPropertyBlock(block);
        }
    }

    [Header("Parts (GillaSetup.MapVote builds them)")]
    public MapEntry[] maps = new MapEntry[0];
    [Tooltip("Poke one to vote for the map on it (the maps on offer, the same for everyone); in the mode vote, to pick the mode on it.")]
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
    [Tooltip("The monster the hunter plays (MonsterCatalog's name) if they haven't picked another (MonsterChoice).")]
    public string monsterName = "Grinner";
    public AudioClip tickSound;
    public AudioClip startSound;
    public AudioClip apesWinSound;

    private static readonly int BaseMap = Shader.PropertyToID("_BaseMap");
    private static readonly Color32 Black = C(6, 6, 6);
    private static readonly Color32 Scan = C(13, 13, 13);
    private static readonly Color32 Lit = GillaBoardLook.Dots;
    private static readonly Color32 Mid = C(96, 96, 96);
    private static readonly Color32 Low = C(40, 40, 40);
    private static readonly Color32 Picked = C(255, 255, 255);
    private static readonly Color32 Grey = C(90, 90, 90);
    private static readonly Color32[] HeadText = GillaBoardLook.White;
    private static readonly Color32[] WhiteText = GillaBoardLook.Soft;
    private static readonly Color32[] PickedText = GillaBoardLook.White;
    private static readonly Color32[] DimText = GillaBoardLook.Dim;

    private Canvas boardCanvas;
    private Canvas[] panelCanvas = new Canvas[0];
    private Color32[][] pictures = new Color32[0][];
    private ScreenFont title;
    private ScreenFont text;
    private int seenRound = -1;
    private int lastTick = -1;
    private int paidRound = -1;
    private GillaModeRound seenIn;
    private byte seenPhase = 255;
    private bool inHunt;
    private bool becameMonster;
    private bool outOfIt;
    private bool infected;
    private float nextCheck;
    private float nextDraw;
    private string drawn;

    // The modes the mode-vote panels show, in panel order (ModeOf): 1 MONSTER, 2 MONSTERS, SHAPESHIFTER, INFECTION.
    // (The build's array data, matched by its <PrivateImplementationDetails> field name, the data's SHA-256.)
    private static readonly byte[] PanelModes = new byte[] { 0, 3, 2, 1 };

    public static GillaMapVote Instance { get; private set; }

    // The board's bottom line and its words (head / line), as last drawn.
    public string ShownLine { get; private set; }

    public string ShownWords { get; private set; }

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
        pictures = maps.Select(m => m.preview != null && m.preview.isReadable ? m.preview.GetPixels32() : null).ToArray();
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
            GillaWinStreak.Left();
            LeftMode();
        }
    }

    // Gone mid-hunt (the lobby's left, the scene's going): out of it, a gilla, coming back at the base.
    private void LeftMode()
    {
        if (!inHunt)
        {
            return;
        }
        inHunt = false;
        if (MonsterPlayer.IsMonster && MonsterPlayer.Local != null)
        {
            MonsterPlayer.Local.Become(0);
        }
        KillCam cam = KillCam.Local;
        if (cam != null)
        {
            Transform at = cam.respawnAt;
            if (at == lobby || maps.Any(m => m.monsterSpawn != null && m.monsterSpawn == at))
            {
                cam.respawnAt = null;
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
        GillaModeRound round = null;
        if (boot != null && boot.Runner != null && boot.Runner.IsRunning && !boot.Joining && boot.Kind == NetworkBootstrap.Lobby.Monster)
        {
            NetworkRunner runner = boot.Runner;
            if (runner.IsSharedModeMasterClient && boot.Settled && Time.unscaledTime >= nextCheck)
            {
                nextCheck = Time.unscaledTime + 2f;
                MakeRound(runner);
            }
            round = GillaModeRound.Current;
        }
        if (round != null && !round.Live)
        {
            round = null;
        }
        GillaWinStreak.Follow(round);
        Follow(round);
        if (GillaCorpse.All.Count >= 1 && (round == null || round.Phase != 1))
        {
            GillaCorpse.ClearHunts();
        }
        if (Time.unscaledTime < nextDraw)
        {
            return;
        }
        nextDraw = Time.unscaledTime + 0.2f;
        Draw(round);
    }

    // The room's master client makes the round when there's none.
    private void MakeRound(NetworkRunner runner)
    {
        if (GillaModeRound.Current != null && GillaModeRound.Current.Live)
        {
            return;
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
        if (map < 0 || map >= maps.Length)
        {
            return;
        }
        GillaModeRound round = GillaModeRound.Current;
        if (round == null || !round.Live || round.Phase != 0)
        {
            return;
        }
        NetworkBootstrap boot = NetworkBootstrap.Instance;
        if (boot == null || boot.Kind != NetworkBootstrap.Lobby.Monster)
        {
            return;
        }
        if (!round.OnOfferNow(map))
        {
            return;
        }
        round.RPC_Vote((byte)map, default(RpcInfo));
    }

    // The maps on the panels: the round's offer, or (no round) the first three (every map for a test).
    private int[] OnPanels(GillaModeRound round)
    {
        int[] ids = round != null && round.Live
            ? round.OfferedNow
            : Enumerable.Range(0, GillaModeRound.EveryMapForTest ? maps.Length : Mathf.Min(maps.Length, 3)).ToArray();
        return ids.Where(m => maps != null && maps.Length > m).ToArray();
    }

    public int MapOnPanel(int panel)
    {
        int[] on = OnPanels(GillaModeRound.Current);
        return panel >= 0 && panel < on.Length ? on[panel] : -1;
    }

    // A panel poked: in the mode vote a mode pick, else a vote for the map on it.
    private void OnPanel(PressKey key)
    {
        int i = Array.IndexOf(panels, key);
        GillaModeRound round = GillaModeRound.Current;
        if (round != null && round.Live && round.Phase == 3)
        {
            PickMode(ModeOf(i, panels.Length));
            return;
        }
        VoteFor(MapOnPanel(i));
    }

    // The mode on panel panel of count (-1: none there).
    public static int ModeOf(int panel, int count)
    {
        if (count > 3)
        {
            switch (panel)
            {
                case 0: return 0;
                case 1: return 3;
                case 2: return 2;
                case 3: return 1;
                default: return -1;
            }
        }
        if (panel == 0)
        {
            return 0;
        }
        if (count >= 2 && panel == count - 1)
        {
            return 1;
        }
        if (count == 3 && panel == 1)
        {
            return 2;
        }
        return -1;
    }

    public static string ModeLabel(int mode)
    {
        switch (mode)
        {
            case 1: return "INFECTION";
            case 2: return "SHAPESHIFTER";
            case 3: return "2 MONSTERS";
            default: return "1 MONSTER";
        }
    }

    public void PickMode(int mode)
    {
        if (mode < 0)
        {
            return;
        }
        GillaModeRound round = GillaModeRound.Current;
        if (round == null || !round.Live || round.Phase != 3)
        {
            return;
        }
        NetworkBootstrap boot = NetworkBootstrap.Instance;
        if (boot == null || boot.Kind != NetworkBootstrap.Lobby.Monster)
        {
            return;
        }
        if (!GillaModeRound.ModeAllowed(mode, round.Runner.ActivePlayers.Count()))
        {
            return;
        }
        round.RPC_ModeVote((byte)mode, default(RpcInfo));
    }
}
