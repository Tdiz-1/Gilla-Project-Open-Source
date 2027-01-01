// ORIGINAL PROJECT ATTRIBUTION
// Project made by Tdiz (https://github.com/Tdiz-1). This notice must not be removed.
// Please preserve the original developer credits and attribution.
// This project contains substantial restoration, development,
// optimization, and implementation work by the credited developer.
// Future modifications and contributions should retain existing
// attribution and acknowledge the original work.

// Rebuilt from the IL2CPP build (decompiled, not the original source), method by method.
// The loading screen: the head's picture, the words and bar under it, the photosensitivity warning and the
// terms board, then the lobby (Main) is let in.
// OPEN SOURCE: the build held the lobby back for its start-up integrity check (tampered / outdated builds,
// cheat tools) and showed Meta sign-in problems here; both are gone. The scene loads directly.
// Build names: SnapPulseRipple = AskLobby, PlaceBlur = LobbyIn, WrapCorner = LobbyFrame,
// TurnColumn = Show, MeasureCone = Draw, SettleDot = DrawWarning, StampCurve = DrawSnow,
// TakeLoop = Fit, FindShape = Wrap, SettlePair / PairArc = Line,
// FoldCurveOffset = Mat, CollectDrift = Hash, PickList = C.
using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;

public class GillaLoading : MonoBehaviour
{
    public struct Words
    {
        public string status;
        public float progress;
        public int build;
    }

    [Tooltip("The camera (TrackedPose on the headset).")]
    public Transform head;
    [Tooltip("What's hung in front of you: the picture and the words under it.")]
    public Transform panel;
    [Tooltip("The head's picture (Gilla/Dither).")]
    public Renderer picture;
    [Tooltip("The words under the head (Gilla/Dither).")]
    public Renderer words;
    [Tooltip("The photosensitivity warning (Gilla/Dither).")]
    public Renderer warning;
    [Tooltip("Assets/Gilla/Fonts: the title's.")]
    public TextAsset titleFont;
    [Tooltip("Assets/Gilla/Fonts: everything else's.")]
    public TextAsset textFont;
    [Tooltip("The scene to go on to: the lobby.")]
    public string next = "Main"; // "Main"
    [Tooltip("The intro, played as the head comes up.")]
    public AudioSource intro;
    [Tooltip("The terms board, shown before the lobby's let in until they're accepted.")]
    public GillaTerms terms;
    [Tooltip("The Christmas loading screen: the title red, the bar green, snow falling on the Snow quad.")]
    public bool christmas;
    [Tooltip("The quad the snow is drawn on (Gilla/Dither); drawn only at Christmas.")]
    public Renderer snow;
    // Not in the build (nothing here reads them): kept only so Editor/Xmas/GillaXmasLoading, which sets
    // them by name, still finds them.
    [HideInInspector] public Material christmasPicture;
    [HideInInspector] public AudioClip christmasIntro;

    // dialCube (field 122's data): when the head's picture steps up to its next cell size.
    private static readonly float[] stepTimes = new float[] { 0f, 0.23f, 0.42f, 2.01f };
    // reachEcho (field 65's data): the picture's cells across, step by step.
    private static readonly int[] cellSteps = new int[] { 20, 40, 80, 160 };
    // The glitch's chance per 0.11 s: while the picture's still stepping up, then after.
    private static readonly float[] glitchChance = new float[] { 0.3f, 0.035f };

    private static readonly Color32[] blue = new Color32[] { C(170, 240, 255), C(60, 170, 255) };        // beatRope
    private static readonly Color32[] milk = new Color32[] { C(255, 255, 255), C(225, 225, 235) };       // swingDial
    private static readonly Color32[] gold = new Color32[] { C(255, 240, 170), C(230, 170, 50) };        // rowStage
    private static readonly Color32[] grey = new Color32[] { C(150, 148, 155), C(120, 118, 125) };       // panelRatio
    private static readonly Color32 barOff = new Color32(28, 36, 52, 255);                               // batchDrift
    private static readonly Color32 clear = new Color32(0, 0, 0, 0);                                     // edgeMargin
    private static readonly Color32[] warnGold = new Color32[] { C(255, 204, 51) };                      // padFrame
    private static readonly Color32[] warnGrey = new Color32[] { C(204, 204, 204) };                     // iconPhase
    private static readonly Color32[] xmasRed = new Color32[] { C(255, 130, 120), C(215, 30, 40) };      // frameSpot
    private static readonly Color32[] xmasGreen = new Color32[] { C(170, 255, 160), C(40, 175, 70) };    // gapFog
    private static readonly Color32 xmasShadow = new Color32(0, 70, 30, 255);                            // leanTotal
    private static readonly Color32 xmasBarOff = new Color32(22, 48, 30, 255);                           // dustFog

    private static readonly int cellsId = Shader.PropertyToID("_Cells");          // blurArm
    private static readonly int lodId = Shader.PropertyToID("_Lod");              // iconDot
    private static readonly int levelsId = Shader.PropertyToID("_Levels");        // coolGauge
    private static readonly int gainId = Shader.PropertyToID("_Gain");            // palmArc
    private static readonly int revealId = Shader.PropertyToID("_Reveal");        // flareCurve
    private static readonly int glitchId = Shader.PropertyToID("_Glitch");        // swingLean
    private static readonly int bandId = Shader.PropertyToID("_GlitchBand");      // glowBand
    private static readonly int tintId = Shader.PropertyToID("_Tint");            // tileBand
    private static readonly int mainTexId = Shader.PropertyToID("_MainTex");      // lowerHalo

    // The two lines under a sign-in problem, by the problem (see StepsFor).
    private AsyncOperation load;        // iconPivot
    private float started;              // nextPalm
    // RECOVERY: unsure — the .ctor's FMOV V0.2S immediate prints as 0x0; -1 (not yet) is what Update needs.
    private float exitAt = -1f;         // layerCycle
    private float termsAt = -1f;        // warmRange
    private float backAt = -1f;         // reachKnob
    private float shownProgress;        // upperGrain
    private float yaw;                  // edgeDepth
    private float height;               // pivotBorder
    private bool going;
    private bool placed;                // outerChunk
    private bool queued;                // nodeEdge
    private double introAt;             // pulseHalo
    private Material pictureMat;        // flareRig
    private Material wordsMat;          // coolLean
    private Material snowMat;           // gapHandle
    private Material warningMat;        // frameBounds
    private Texture2D tex;              // echoGrid
    private Texture2D snowTex;          // waveShade
    private Texture2D warningTex;       // frameStage
    private string[] warningLines;      // dotCell
    private Color32[] px;               // phaseCone
    private Color32[] snowPx;           // beamWave
    private ScreenFont title;           // lowerChunk
    private ScreenFont text;            // fadeDepth
    private string drawn;               // hardOutline
    private float askAgainAt = -1f;     // cueTheme
    private int asked;                  // chunkBar
    private static int lobbyFrameCount; // barLayer

    // The warning's gain this frame (build: TileRope).
    public float TileRope { get; private set; }
    // The warning's picture (build: get_GridStyle) and its wrapped lines (build: get_WristTiles).
    public Texture2D GridStyle { get { return warningTex; } }
    public string[] WristTiles { get { return warningLines; } }

    private static Color32 C(byte r, byte g, byte b)
    {
        return new Color32(r, g, b, 255);
    }

    // build: <Start>d__82
    private IEnumerator Start()
    {
        started = Time.unscaledTime;
        Debug.Log(string.Format("[GillaLoading] the loading screen's up {0:0.00} s after start-up", Time.realtimeSinceStartup)); // "[GillaLoading] the loading screen's up {0:0.00} s after start-up"
        for (int frame = 0; frame < 2; frame++)
        {
            yield return null;
        }
        AskLobby();
    }

    // build: SnapPulseRipple — loads the lobby without letting it in yet; asked again in 1 s if it wouldn't start.
    private void AskLobby()
    {
        asked++;
        load = SceneManager.LoadSceneAsync(next);
        if (load != null)
        {
            load.allowSceneActivation = false;
            askAgainAt = -1f;
            return;
        }
        askAgainAt = Time.unscaledTime + 1f;
        if (asked < 4 || asked % 60 == 0)
        {
            Debug.LogError(string.Format("[GillaLoading] the lobby ('{0}') wasn't let in to load (try {1}): asking again in 1 s", next, asked)); // "[GillaLoading] the lobby ('{0}') wasn't let in to load (try {1}): asking again in 1 s"
        }
    }

    // build: PlaceBlur
    private static void LobbyIn(Scene scene, LoadSceneMode mode)
    {
        SceneManager.sceneLoaded -= LobbyIn;
        Debug.Log(string.Format("[GillaLoading] '{0}' in {1:0.00} s after start-up", scene.name, Time.realtimeSinceStartup));
        lobbyFrameCount = 0;
        Application.onBeforeRender -= LobbyFrame;
        Application.onBeforeRender += LobbyFrame;
    }

    // build: WrapCorner
    private static void LobbyFrame()
    {
        lobbyFrameCount++;
        if (lobbyFrameCount == 2 || lobbyFrameCount == 8)
        {
            Debug.Log(string.Format("[GillaLoading] the lobby's {0} drawn by {1:0.00} s after start-up", // "[GillaLoading] the lobby's {0} drawn by {1:0.00} s after start-up"
                lobbyFrameCount == 2 ? "first frame" : "first 7 frames", Time.realtimeSinceStartup)); // "first frame", S(837)
        }
        if (lobbyFrameCount >= 8)
        {
            Application.onBeforeRender -= LobbyFrame;
        }
    }

    private void Update()
    {
        if (load == null && askAgainAt >= 0f && Time.unscaledTime >= askAgainAt)
        {
            AskLobby();
        }
        float now = Time.unscaledTime;
        float p = load != null ? Mathf.Clamp01(load.progress / 0.9f) : 0f;
        shownProgress = Mathf.MoveTowards(shownProgress, p, Time.unscaledDeltaTime * 1.5f);
        float t = now - started;
        bool ready = p >= 1f && load != null && shownProgress >= 1f && t >= 4.5f;
        bool termsOn = terms != null && terms.board != null;
        if (exitAt < 0f && termsOn && termsAt < 0f && !GillaTerms.Accepted && ready)
        {
            termsAt = t;
            terms.Show(0.9f);
        }
        if (exitAt < 0f && termsAt >= 0f && ready && terms.Done)
        {
            backAt = t;
            termsAt = -1f;
        }
        if (exitAt < 0f && ready)
        {
            if (termsAt < 0f)
            {
                exitAt = t;
            }
            else if (terms.Done)
            {
                exitAt = t - 0.9f;
            }
        }
        bool accepted = termsOn ? GillaTerms.Accepted : true;
        if (exitAt >= 0f && !going && accepted && t - exitAt >= 0.9f)
        {
            going = true;
            load.allowSceneActivation = true;
            Debug.Log(string.Format("[GillaLoading] the lobby let in {0:0.00} s after start-up", Time.realtimeSinceStartup)); // "[GillaLoading] the lobby let in {0:0.00} s after start-up"
            SceneManager.sceneLoaded -= LobbyIn;
            SceneManager.sceneLoaded += LobbyIn;
            if (intro != null && intro.isPlaying && intro.clip != null)
            {
                intro.transform.SetParent(null, false);
                DontDestroyOnLoad(intro.gameObject);
                Destroy(intro.gameObject, Mathf.Max(intro.clip.length - intro.time, 0.1f));
            }
        }
        if (t >= 0f && !queued && intro != null && intro.clip != null)
        {
            queued = true;
            introAt = AudioSettings.dspTime + 0.1;
            intro.PlayScheduled(introAt);
        }
        float shown = t;
        if (queued)
        {
            shown = Mathf.Max((float)(AudioSettings.dspTime - introAt) + 0.1f, t - 0.25f);
        }
        float e = exitAt < 0f ? termsAt : exitAt;
        float exitArg;
        if (e >= 0f)
        {
            exitArg = shown - (t - e);
        }
        else if (backAt >= 0f && t - backAt < 0.9f)
        {
            exitArg = shown - 0.9f + (t - backAt);
        }
        else
        {
            exitArg = -1f;
        }
        Words w;
        w.status = "LOADING";
        w.progress = shownProgress;
        w.build = GillaPhotonVersion.BuildCode;
        Show(shown, exitArg, w);
    }

    // build: FindShape — the words, wrapped to lines no wider than width.
    private static string[] Wrap(ScreenFont font, string words, int width)
    {
        List<string> lines = new List<string>();
        string line = ""; // ""
        foreach (string word in words.Split(' '))
        {
            if (line.Length == 0)
            {
                line = word;
                continue;
            }
            string longer = line + " " + word; // " "
            if (longer.Length >= 1)
            {
                int wide = font != null ? font.Measure(longer, 1) : PixelFont.Measure(longer, 1);
                if (wide > width)
                {
                    lines.Add(line);
                    line = word;
                    continue;
                }
            }
            line = longer;
        }
        if (line.Length >= 1)
        {
            lines.Add(line);
        }
        return lines.ToArray();
    }

    // build: TurnFogRing (the decoy's readable name is Preview); kept public for the editor tools.
    public void Preview(float t, float exitAt, Words w)
    {
        Show(t, exitAt, w);
    }

    // build: TurnColumn — the head's picture stepping up from big cells, the words fading in under it,
    // the warning, the snow, and the glitch over all of them; faded out from exitAt.
    private void Show(float t, float exitAt, Words w)
    {
        Draw(w);
        float s = t - 0.1f;
        int step;
        float levels = 3f;
        if (s < stepTimes[1])
        {
            step = 0;
        }
        else if (s < stepTimes[2])
        {
            step = 1;
        }
        else if (s < stepTimes[3])
        {
            step = 2;
        }
        else
        {
            step = 3;
            levels = 6f;
        }
        float up = s / 0.8f;
        float reveal = up;
        float gain = 0f;
        if (s > 0f)
        {
            float rise = Mathf.Clamp01(up);
            gain = Mathf.Clamp01(1f - (1f - rise) * (1f - rise)) * 0.7f + 0.3f;
            reveal = Mathf.Min(s * 3f + 0.35f, 1.5f);
        }
        if (s < stepTimes[3])
        {
            float into = s < 0f ? 0f : s;
            gain *= (1f - into / stepTimes[3]) * -0.3f * Hash(Mathf.Floor(t * 14f)) + 1f;
        }
        float wordsGain = Mathf.Clamp01((s - 0.9f) / 0.6f);
        float warningGain = Mathf.Clamp01(s / 0.3f);
        if (exitAt >= 0f)
        {
            float e = Mathf.Clamp01((t - exitAt) / 0.9f);
            step = Mathf.Min(step, 3 - (int)Math.Floor(e * 3.99f));
            float early = 1f - Mathf.Clamp01(e * 1.6f);
            wordsGain *= early;
            gain *= 1f - e;
            levels = 3f;
            warningGain *= early;
        }
        float chance = glitchChance[s >= stepTimes[3] ? 1 : 0];
        float glitch = 0f;
        float bandY = 0.5f;
        float bandH = 0f;
        if (exitAt < 0f && s > 0f)
        {
            float f = Mathf.Floor(t / 0.11f);
            float roll = Hash(f * 1.7f + 3f);
            if (roll <= 1f && roll < chance)
            {
                glitch = (Hash(f + 11f) * 2f - 1f) * 0.06f;
                bandY = Hash(f + 23f);
                bandH = Hash(f + 31f) * 0.07f + 0.02f;
            }
        }
        int cells = cellSteps[step];
        float tintG = 1f;
        float tintB = 1f;

        Material m = Mat(picture, ref pictureMat);
        if (m != null)
        {
            m.SetVector(cellsId, new Vector4(cells, cells, 0f, 0f));
            m.SetFloat(lodId, (float)Math.Log(512f / cells, 2.0));
            m.SetFloat(levelsId, levels);
            m.SetFloat(gainId, gain);
            m.SetFloat(revealId, reveal);
            m.SetFloat(glitchId, glitch * cells);
            m.SetVector(bandId, new Vector4(bandY, bandH, 0f, 0f));
            m.SetColor(tintId, new Color(1f, tintG, tintB, 1f));
        }
        m = Mat(words, ref wordsMat);
        if (m != null)
        {
            if (m.GetTexture(mainTexId) != tex)
            {
                m.SetTexture(mainTexId, tex);
            }
            m.SetVector(cellsId, new Vector4(256f, 88f, 0f, 0f));
            m.SetFloat(lodId, 0f);
            m.SetFloat(levelsId, 6f);
            m.SetFloat(gainId, wordsGain);
            m.SetFloat(revealId, 1.5f);
            m.SetFloat(glitchId, glitch * 256f * 0.5f);
            m.SetVector(bandId, new Vector4(bandY, bandH, 0f, 0f));
            m.SetColor(tintId, new Color(1f, 1f, 1f, 1f));
        }
        m = Mat(warning, ref warningMat);
        TileRope = m != null ? warningGain : 0f;
        if (m != null)
        {
            DrawWarning();
            if (m.GetTexture(mainTexId) != warningTex)
            {
                m.SetTexture(mainTexId, warningTex);
            }
            m.SetVector(cellsId, new Vector4(392f, 78f, 0f, 0f));
            m.SetFloat(lodId, 0f);
            m.SetFloat(levelsId, 6f);
            m.SetFloat(gainId, warningGain);
            m.SetFloat(revealId, 1.5f);
            m.SetFloat(glitchId, 0f);
            m.SetColor(tintId, new Color(1f, 1f, 1f, 1f));
        }
        if (christmas && snow != null)
        {
            DrawSnow(t);
            m = Mat(snow, ref snowMat);
            if (m != null)
            {
                if (m.GetTexture(mainTexId) != snowTex)
                {
                    m.SetTexture(mainTexId, snowTex);
                }
                m.SetVector(cellsId, new Vector4(192f, 160f, 0f, 0f));
                m.SetFloat(lodId, 0f);
                m.SetFloat(levelsId, 6f);
                m.SetFloat(gainId, gain);
                m.SetFloat(revealId, reveal);
                m.SetFloat(glitchId, glitch * 192f);
                m.SetVector(bandId, new Vector4(bandY, bandH, 0f, 0f));
                m.SetColor(tintId, new Color(1f, tintG, tintB, 1f));
            }
        }
    }

    // build: MeasureCone — the words under the head, redrawn only when what they say changes.
    private void Draw(Words w)
    {
        int filled = (int)Math.Round(w.progress * 30f);
        string key = string.Format("{0}|{1}|{2}", w.status, filled, w.build);
        if (key == drawn && tex != null)
        {
            return;
        }
        drawn = key;
        if (tex == null)
        {
            tex = new Texture2D(256, 88, TextureFormat.RGBA32, false);
            tex.filterMode = FilterMode.Point;
            tex.wrapMode = TextureWrapMode.Clamp;
            tex.hideFlags = HideFlags.DontSave;
            tex.name = "GillaLoadingWords"; // "GillaLoadingWords"
            px = new Color32[256 * 88];
        }
        for (int i = 0; i < px.Length; i++)
        {
            px[i] = clear;
        }
        if (title == null)
        {
            title = titleFont != null ? new ScreenFont(titleFont.text) : null;
        }
        if (text == null)
        {
            text = textFont != null ? new ScreenFont(textFont.text) : null;
        }
        ScreenFont.Style head = new ScreenFont.Style { scale = 3, slant = 0.25f };
        head.colours = christmas ? xmasRed : blue;
        head.shadow = christmas ? xmasShadow : new Color32(0, 40, 90, 255);
        Line(title, 128, 2, "GILLA", head); // "GILLA"

        string buildWords = w.build > 0 ? "build " + w.build.ToString() : "editor"; // "build ", S(846)
        string status;
        if (w.status == "LOADING") // "LOADING"
        {
            status = "LOADING " + Mathf.RoundToInt(w.progress * 100f).ToString() + "%"; // "LOADING ", S(855)
        }
        else
        {
            status = w.status ?? ""; // ""
        }
        Line(text, 128, 34, status, new ScreenFont.Style { scale = 1, colours = christmas ? gold : milk });
        Color32[] on = christmas ? xmasGreen : blue;
        Color32 off = christmas ? xmasBarOff : barOff;
        // The bar: 30 cells 6 px wide (1 px apart) from x 23, rows 47 to 51.
        for (int cell = 0; cell < 30; cell++)
        {
            for (int row = 47; row < 52; row++)
            {
                int at = (87 - row) * 256 + 23 + cell * 7;
                for (int dx = 0; dx < 6; dx++)
                {
                    px[at + dx] = cell < filled ? ScreenFont.Gradient(on, (row - 47) / 4f) : off;
                }
            }
        }
        // The project's credit (GillaCredit): must not be removed.
        Line(text, 128, 62, GillaCredit.Line, new ScreenFont.Style { scale = 1, colours = grey });
        // RECOVERY: unsure — the build draws its version as a constant (95); this project's GillaComputer.Version is used.
        Line(text, 128, 78, "v" + GillaComputer.Version.ToString() + "  " + buildWords, new ScreenFont.Style { scale = 1, colours = grey }); // "v", S(857)
        tex.SetPixels32(px);
        tex.Apply(false);
    }

    // build: SettleDot — the photosensitivity warning, drawn once.
    private void DrawWarning()
    {
        if (warningTex != null)
        {
            return;
        }
        if (title == null)
        {
            title = titleFont != null ? new ScreenFont(titleFont.text) : null;
        }
        Texture2D made = new Texture2D(392, 78, TextureFormat.RGBA32, false);
        made.filterMode = FilterMode.Point;
        made.wrapMode = TextureWrapMode.Clamp;
        made.hideFlags = HideFlags.DontSave;
        made.name = "GillaLoadingWarning"; // "GillaLoadingWarning"
        warningTex = made;
        Color32[] to = new Color32[392 * 78];
        warningLines = Wrap(title, "Gilla has flashing lights and patterns. A small number of people can have a seizure from these, even if they've never had one before. If you or anyone in your family has had a seizure, talk to a doctor before playing. Stop straight away if you feel dizzy, your vision changes, or your eyes or muscles twitch.", 384); // "Gilla has flashing lights and patterns. A small number of people can have a seizure from these, even if they've never had one before. If you or anyone in your family has had a seizure, talk to a doctor before playing. Stop straight away if you feel dizzy, your vision changes, or your eyes or muscles twitch."
        Line(to, 392, 78, title, 196, 1, "PHOTOSENSITIVITY WARNING", new ScreenFont.Style { scale = 1, colours = warnGold }); // "PHOTOSENSITIVITY WARNING"
        for (int i = 0, y = 13; i < warningLines.Length; i++, y += 11)
        {
            Line(to, 392, 78, title, 196, y, warningLines[i], new ScreenFont.Style { scale = 1, colours = warnGrey });
        }
        warningTex.SetPixels32(to);
        warningTex.Apply(false);
    }

    // build: StampCurve — 110 flakes falling and swaying on a small picture of their own.
    private void DrawSnow(float t)
    {
        if (snowTex == null)
        {
            snowTex = new Texture2D(192, 160, TextureFormat.RGBA32, false);
            snowTex.filterMode = FilterMode.Point;
            snowTex.wrapMode = TextureWrapMode.Clamp;
            snowTex.hideFlags = HideFlags.DontSave;
            snowTex.name = "GillaLoadingSnow"; // "GillaLoadingSnow"
            snowPx = new Color32[192 * 160];
        }
        for (int i = 0; i < snowPx.Length; i++)
        {
            snowPx[i] = clear;
        }
        for (int i = 0; i < 110; i++)
        {
            float n = i;
            bool near = Hash(n * 7.31f + 1f) < 0.3f;
            float speed = near ? Hash(n * 3.7f + 2f) * 8f + 14f : Hash(n * 3.7f + 2f) * 6f + 5f;
            float sway = (near ? 4f : 2f) * Hash(n * 5.3f + 3f) + 1f;
            float swayRate = Hash(n * 2.9f + 4f);
            float drift = Hash(n * 4.1f + 6f) * 3f - 1.5f;
            float startX = Hash(n * 1.13f + 5f);
            float x = Mathf.Repeat(sway * Mathf.Sin((swayRate + 0.6f) * t + n) + (drift * t + startX * 192f), 192f);
            float y = Mathf.Repeat(Hash(n * 9.7f + 8f) * 160f - speed * t, 160f);
            int size = near ? 2 : 1;
            float fade = Mathf.Clamp01(Mathf.Min(Mathf.Min(x, 192f - x) / 24f, Mathf.Min(y, 160f - y) / 18f));
            int alpha = (int)(fade * 255f);
            if ((alpha & 0xFF) == 0)
            {
                continue;
            }
            Color32 flake = near ? new Color32(255, 255, 255, (byte)alpha) : new Color32(205, 225, 245, (byte)alpha);
            int x0 = Mathf.FloorToInt(x);
            int y0 = Mathf.FloorToInt(y);
            for (int dy = 0; dy < size; dy++)
            {
                for (int dx = 0; dx < size; dx++)
                {
                    if ((uint)(y0 + dy) > 159u || (uint)(x0 + dx) > 191u)
                    {
                        continue;
                    }
                    snowPx[(y0 + dy) * 192 + x0 + dx] = flake;
                }
            }
        }
        snowTex.SetPixels32(snowPx);
        snowTex.Apply(false);
    }

    // build: PairArc
    private void Line(ScreenFont font, int x, int y, string line, ScreenFont.Style style)
    {
        Line(px, 256, 88, font, x, y, line, style);
    }

    // build: SettlePair
    private static void Line(Color32[] to, int w, int h, ScreenFont font, int x, int y, string line, ScreenFont.Style style)
    {
        if (font != null)
        {
            font.DrawCentred(to, w, h, x, y, line, style);
            return;
        }
        int scale = Mathf.Max(style.scale, 1);
        int width = PixelFont.Measure(line, scale);
        PixelFont.Draw(to, w, h, x - width / 2, y, line, style.colours[0], scale);
    }

    // build: FoldCurveOffset — the renderer's own copy of its material, made once (the shared one in edit mode).
    private static Material Mat(Renderer r, ref Material own)
    {
        if (r == null)
        {
            return null;
        }
        if (!Application.isPlaying)
        {
            return r.sharedMaterial;
        }
        if (own != null)
        {
            return own;
        }
        own = r.material;
        return own;
    }

    // build: CollectDrift
    private static float Hash(float n)
    {
        float v = Mathf.Sin(n * 12.9898f) * 43758.547f;
        return Mathf.Clamp01(v - Mathf.Floor(v));
    }

    private void LateUpdate()
    {
        if (head == null || panel == null)
        {
            return;
        }
        Vector3 pos = head.position;
        Vector3 fwd = head.forward;
        float target = fwd.x * fwd.x + fwd.z * fwd.z > 0.0001f ? Mathf.Atan2(fwd.x, fwd.z) * 57.29578f : yaw;
        float dt = Time.unscaledDeltaTime;
        if (!placed || Time.unscaledTime - started < 0.3f)
        {
            yaw = target;
            height = pos.y;
            placed = true;
        }
        else
        {
            float delta = Mathf.DeltaAngle(yaw, target);
            if (Mathf.Abs(delta) > 35f)
            {
                yaw += delta * (1f - Mathf.Exp(dt * -3f));
            }
            height += (pos.y - height) * Mathf.Clamp01(1f - Mathf.Exp(dt * -2f));
        }
        Quaternion rot = Quaternion.Euler(0f, yaw, 0f);
        Vector3 dir = rot * Vector3.forward;
        panel.SetPositionAndRotation(new Vector3(pos.x + dir.x * 3f, height + dir.y * 3f, pos.z + dir.z * 3f), rot);
    }

    private void OnDestroy()
    {
        DropTexture(tex);
        DropTexture(snowTex);
        DropTexture(warningTex);
        if (pictureMat != null) Destroy(pictureMat);
        if (wordsMat != null) Destroy(wordsMat);
        if (snowMat != null) Destroy(snowMat);
        if (warningMat != null) Destroy(warningMat);
    }

    private static void DropTexture(Texture2D t)
    {
        if (t == null)
        {
            return;
        }
        if (Application.isPlaying)
        {
            Destroy(t);
        }
        else
        {
            DestroyImmediate(t);
        }
    }
}
