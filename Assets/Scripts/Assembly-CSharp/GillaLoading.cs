// ORIGINAL PROJECT ATTRIBUTION
// Please preserve the original developer credits and attribution.
// This project contains substantial restoration, development,
// optimization, and implementation work by the credited developer.
// Future modifications and contributions should retain existing
// attribution and acknowledge the original work.

// Reconstructed from the IL2CPP build (decompiled, not the original source).
using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;

public class GillaLoading : MonoBehaviour
{
    public struct Words
    {
        public GillaIntegrity.Verdict verdict;
        public string status;
        public string latest;
        public string message;
        public string codes;
        public float progress;
        public int build;
    }

    [Tooltip("The camera (TrackedPose on the headset).")]
    public Transform head;
    [Tooltip("What's hung in front of you: the picture and the words under it.")]
    public Transform panel;
    [Tooltip("The head's picture, and the words under it (both Gilla/Dither).")]
    public Renderer picture;
    [Tooltip("The head's picture, and the words under it (both Gilla/Dither).")]
    public Renderer words;
    [Tooltip("Assets/Gilla/Fonts: the title's (PixelOperatorHB8), and everything else's (GillaLCD).")]
    public TextAsset titleFont;
    [Tooltip("Assets/Gilla/Fonts: the title's (PixelOperatorHB8), and everything else's (GillaLCD).")]
    public TextAsset textFont;
    [Tooltip("The scene to go on to: the lobby.")]
    public string next = "Main";
    [Tooltip("The intro (Assets/Audio/Gilla_LoadingIntro.mp3), played as the head comes up.")]
    public AudioSource intro;
    [Tooltip("The Christmas loading screen (the Christmas build's LoadingChristmas): the title red, the bar green, snow falling on the Snow quad, and the Christmas head and intro below. Only while the map's dressed for Christmas (GillaSeason).")]
    public bool christmas;
    [Tooltip("The quad the snow is drawn on (Gilla/Dither), just in front of the head; shown only at Christmas.")]
    public Renderer snow;
    [Tooltip("The head at Christmas (Gilla_LoadingHeadXmas), in place of the picture's own material.")]
    public Material christmasPicture;
    [Tooltip("The intro at Christmas (Gilla_LoadingIntroXmas), in place of the intro's own clip. Played once, as the head comes up, like the usual one.")]
    public AudioClip christmasIntro;

    private const float Distance = 3f;
    private const float AskEvery = 2f;
    private const int MostAsks = 3;
    private const float Settle = 0.6f;
    private const float ExitTime = 0.9f;
    private const float MinShown = 4.5f;
    // Redux: these two came out of the decompile as zeros, which drew the face as one big pixel
    // (a solid square). Values read from the original game's data.
    private static readonly float[] StepAt = new float[] { 0f, 0.5f, 0.9f, 1.3f };
    private const double Lead = 0.1;
    private const float TurnAfter = 35f;
    private static readonly int[] Steps = new int[] { 20, 40, 80, 160 };
    private const int SourceSize = 512;
    private const int W = 256;
    private const int H = 88;
    private static readonly Color32[] Blue = new Color32[] { C(170, 240, 255), C(60, 170, 255) };
    private static readonly Color32[] Milk = new Color32[] { C(255, 255, 255), C(225, 225, 235) };
    private static readonly Color32[] Gold = new Color32[] { C(255, 240, 170), C(230, 170, 50) };
    private static readonly Color32[] Red = new Color32[] { C(255, 150, 140), C(220, 40, 40) };
    private static readonly Color32[] Grey = new Color32[] { C(150, 148, 155), C(120, 118, 125) };
    private static readonly Color32 BarOff = new Color32(28, 36, 52, 255);
    private static readonly Color32 Clear = new Color32(0, 0, 0, 0);
    // Christmas: the title red, the bar and version green.
    private static readonly Color32[] XmasRed = new Color32[] { C(255, 130, 120), C(205, 25, 35) };
    private static readonly Color32[] XmasGreen = new Color32[] { C(170, 255, 170), C(35, 170, 70) };
    private static readonly Color32 XmasShadow = new Color32(70, 0, 8, 255);
    private static readonly Color32 XmasBarOff = new Color32(22, 44, 30, 255);
    // The snow: a small pixel picture of its own (point filtered, like the words), redrawn ~30 times a second.
    private const int SnowW = 192;
    private const int SnowH = 160;
    private const int Flakes = 110;
    private const float SnowEvery = 1f / 30f;
    private static readonly int CellsId = Shader.PropertyToID("_Cells");
    private static readonly int LodId = Shader.PropertyToID("_Lod");
    private static readonly int LevelsId = Shader.PropertyToID("_Levels");
    private static readonly int GainId = Shader.PropertyToID("_Gain");
    private static readonly int RevealId = Shader.PropertyToID("_Reveal");
    private static readonly int GlitchId = Shader.PropertyToID("_Glitch");
    private static readonly int BandId = Shader.PropertyToID("_GlitchBand");
    private static readonly int TintId = Shader.PropertyToID("_Tint");
    private static readonly int MainTexId = Shader.PropertyToID("_MainTex");

    private AsyncOperation load;
    private float started;
    private float exitAt = -1f;
    private float shownProgress;
    private float yaw;
    private float height;
    private bool going;
    private bool placed;
    private bool queued;
    private double introAt;
    private Material pictureMat;
    private Material wordsMat;
    private Material snowMat;
    private Texture2D tex;
    private Texture2D snowTex;
    private Color32[] px;
    private Color32[] snowPx;
    private float[] flakeX;
    private float[] flakeY;
    private float[] flakeFall;
    private float[] flakeSway;
    private byte[] flakeSize;
    private float snowDrawnAt = -1f;
    private bool xmas;
    private ScreenFont title;
    private ScreenFont text;
    private string drawn;
    private float askAgainAt = -1f;
    private int asked;
    private int lobbyFrames;
    private static GillaLoading current;
    private static int frames;
    private static float lobbyAt;

    private static Color32 C(byte r, byte g, byte b)
    {
        return new Color32(r, g, b, 255);
    }

    private IEnumerator Start()
    {
        current = this;
        started = Time.unscaledTime;
        Season();
        GillaIntegrity.Begin();
        // A couple of frames first: the head's placed and drawn before the lobby's load takes the main thread.
        for (int i = 0; i < 2; i++)
        {
            yield return null;
        }
        yield return StartCoroutine(OpenMapThenAsk());
    }

    // The head's up (its picture and words drawn once), then the lobby's asked for, in the background.
    private IEnumerator OpenMapThenAsk()
    {
        yield return null;
        AskLobby();
    }

    // Loads the lobby (Next) without letting it in yet; asked again a few times if it wouldn't start.
    private void AskLobby()
    {
        if (load != null)
        {
            return;
        }
        asked++;
        load = SceneManager.LoadSceneAsync(next);
        if (load != null)
        {
            load.allowSceneActivation = false;
            askAgainAt = -1f;
            return;
        }
        if (asked < MostAsks)
        {
            askAgainAt = Time.unscaledTime + AskEvery;
            Debug.LogWarning("[GillaLoading] the lobby '" + next + "' wouldn't load: asking again");
            return;
        }
        askAgainAt = -1f;
        Debug.LogError("[GillaLoading] there's no scene '" + next + "' in the build to go on to");
    }

    // The lobby's in: its first frames are counted (logged once it's drawing).
    private static void LobbyIn(Scene scene, LoadSceneMode mode)
    {
        SceneManager.sceneLoaded -= LobbyIn;
        Application.onBeforeRender -= LobbyFrame;
        Application.onBeforeRender += LobbyFrame;
        frames = 0;
        lobbyAt = Time.realtimeSinceStartup;
        Debug.Log("[GillaLoading] the lobby (" + scene.name + ") is in after " + Time.realtimeSinceStartup.ToString("0.0") + " s");
    }

    private static void LobbyFrame()
    {
        frames++;
        if (current != null)
        {
            current.lobbyFrames = frames;
        }
        if (frames < 3)
        {
            return;
        }
        Application.onBeforeRender -= LobbyFrame;
        Debug.Log("[GillaLoading] the lobby's drawing (" + frames + " frames in " + (Time.realtimeSinceStartup - lobbyAt).ToString("0.00") + " s)");
    }

    private void Update()
    {
        float now = Time.unscaledTime;
        if (load == null && askAgainAt >= 0f && askAgainAt <= now)
        {
            AskLobby();
        }
        float p = 0f;
        if (load != null)
        {
            p = Mathf.Clamp01(load.progress / 0.9f);
        }
        shownProgress = Mathf.MoveTowards(shownProgress, p, Time.unscaledDeltaTime * 1.5f);
        float t = now - started;

        bool ok;
        float exit;
        if (GillaIntegrity.Result == GillaIntegrity.Verdict.Cleared)
        {
            ok = true;
            exit = exitAt;
            if (ok && exit < 0f && p >= 1f && load != null && t >= MinShown && shownProgress >= 1f)
            {
                exitAt = t;
                exit = t;
            }
        }
        else if (Application.isEditor)
        {
            ok = GillaIntegrity.Cleared;
            exit = exitAt;
            if (ok && exit < 0f && p >= 1f && load != null && t >= MinShown && shownProgress >= 1f)
            {
                exitAt = t;
                exit = t;
            }
        }
        else
        {
            ok = false;
            exit = exitAt;
        }

        // No terms screen (a fan project): the lobby goes on as soon as it's loaded.
        if (exit >= 0f && !going && t - exit >= ExitTime && load != null)
        {
            going = true;
            SceneManager.sceneLoaded -= LobbyIn;
            SceneManager.sceneLoaded += LobbyIn;
            load.allowSceneActivation = true;
            if (intro != null && intro.isPlaying && intro.clip != null)
            {
                intro.transform.SetParent(null, false);
                DontDestroyOnLoad(intro.gameObject);
                GameObject go = intro.gameObject;
                float left = intro.clip.length - intro.time;
                Destroy(go, Mathf.Max(0.1f, left));
            }
        }

        if (t >= 0.5f && !queued)
        {
            if (intro != null && intro.clip != null)
            {
                queued = true;
                introAt = AudioSettings.dspTime + Lead;
                intro.PlayScheduled(introAt);
            }
        }

        float shown = t;
        if (queued)
        {
            shown = Mathf.Max((float)(AudioSettings.dspTime - introAt) + Settle, t - 0.25f);
        }

        float ex = exitAt;
        Words w = new Words();
        w.verdict = Application.isEditor ? GillaIntegrity.Verdict.Cleared : GillaIntegrity.Result;
        w.status = ok ? "LOADING" : GillaIntegrity.Status;
        w.progress = shownProgress;
        w.build = GillaIntegrity.Build != null ? GillaIntegrity.Build.code : 0;
        w.latest = GillaIntegrity.Latest;
        w.message = GillaIntegrity.Message;
        w.codes = GillaIntegrity.Codes;
        float exitArg = -1f;
        if (ex >= 0f)
        {
            exitArg = shown - (t - ex);
        }
        Show(shown, exitArg, w);
    }

    private void LateUpdate()
    {
        if (head == null || panel == null)
        {
            return;
        }
        Vector3 pos = head.position;
        Vector3 fwd = head.forward;
        float target;
        if (fwd.x * fwd.x + fwd.z * fwd.z <= 0.0001f)
        {
            target = yaw;
        }
        else
        {
            target = Mathf.Atan2(fwd.x, fwd.z) * Mathf.Rad2Deg;
        }

        if (!placed || Time.unscaledTime - started < Settle)
        {
            yaw = target;
            height = pos.y;
            placed = true;
        }
        else
        {
            float delta = Mathf.DeltaAngle(yaw, target);
            if (Mathf.Abs(delta) > TurnAfter)
            {
                yaw = yaw + delta * (1f - Mathf.Exp(Time.unscaledDeltaTime * -3f));
            }
            float k = Mathf.Clamp01(1f - Mathf.Exp(Time.unscaledDeltaTime * -2f));
            height = height + (pos.y - height) * k;
        }

        Quaternion rotation = Quaternion.Euler(0f, yaw, 0f);
        Vector3 dir = rotation * Vector3.forward;
        Vector3 position = new Vector3(pos.x + dir.x * Distance, height + dir.y * Distance, pos.z + dir.z * Distance);
        panel.SetPositionAndRotation(position, rotation);
    }

    public void Preview(float t, float exitAt, GillaLoading.Words w)
    {
        Show(t, exitAt, w);
    }

    // Christmas or not (set once, before anything's drawn or played): the Christmas head and intro in place of
    // the usual ones, and the snow quad shown only then.
    private void Season()
    {
        xmas = christmas && GillaSeason.IsChristmas(next);
        if (xmas)
        {
            if (christmasPicture != null && picture != null) picture.sharedMaterial = christmasPicture;
            if (christmasIntro != null && intro != null && !intro.isPlaying) intro.clip = christmasIntro;
        }
        if (snow != null) snow.enabled = xmas;
    }

    // The snow, falling (drawn into its own picture; its gain follows the words', so it comes and goes with them).
    private void Snow(float shown, float glitch, float bandX, float bandY)
    {
        if (!xmas || snow == null) return;
        if (snowTex == null)
        {
            snowTex = new Texture2D(SnowW, SnowH, TextureFormat.RGBA32, false);
            snowTex.filterMode = FilterMode.Point;
            snowTex.wrapMode = TextureWrapMode.Clamp;
            snowTex.hideFlags = HideFlags.DontSave;
            snowTex.name = "GillaLoadingSnow";
            snowPx = new Color32[SnowW * SnowH];
            flakeX = new float[Flakes];
            flakeY = new float[Flakes];
            flakeFall = new float[Flakes];
            flakeSway = new float[Flakes];
            flakeSize = new byte[Flakes];
            for (int i = 0; i < Flakes; i++)
            {
                flakeX[i] = Hash(i * 3.1f + 1f) * SnowW;
                flakeY[i] = Hash(i * 5.7f + 2f) * SnowH;
                flakeFall[i] = 9f + Hash(i * 7.3f + 3f) * 16f;   // pixels a second: the near ones faster
                flakeSway[i] = Hash(i * 11.9f + 4f) * 6.2832f;
                flakeSize[i] = (byte)(flakeFall[i] > 20f ? 2 : 1);
            }
        }
        float now = Time.unscaledTime;
        if (snowDrawnAt < 0f || now - snowDrawnAt >= SnowEvery)
        {
            float dt = snowDrawnAt < 0f ? 0f : Mathf.Min(now - snowDrawnAt, 0.1f);
            snowDrawnAt = now;
            for (int i = 0; i < snowPx.Length; i++) snowPx[i] = Clear;
            for (int i = 0; i < Flakes; i++)
            {
                flakeY[i] -= flakeFall[i] * dt;
                if (flakeY[i] < -2f)
                {
                    flakeY[i] += SnowH + 4f;
                    flakeX[i] = Hash(i * 3.1f + now) * SnowW;
                }
                float x = flakeX[i] + Mathf.Sin(now * 0.9f + flakeSway[i]) * 3f;
                int px0 = Mathf.RoundToInt(x);
                int py0 = Mathf.RoundToInt(flakeY[i]);
                byte a = (byte)(flakeSize[i] == 2 ? 255 : 190);
                Color32 c = new Color32(255, 255, 255, a);
                for (int dy = 0; dy < flakeSize[i]; dy++)
                {
                    for (int dx = 0; dx < flakeSize[i]; dx++)
                    {
                        int xx = ((px0 + dx) % SnowW + SnowW) % SnowW;
                        int yy = py0 + dy;
                        if (yy < 0 || yy >= SnowH) continue;
                        snowPx[yy * SnowW + xx] = c;
                    }
                }
            }
            snowTex.SetPixels32(snowPx);
            snowTex.Apply(false);
        }
        Material sm = Mat(snow, ref snowMat);
        if (sm != null)
        {
            if (sm.GetTexture(MainTexId) != snowTex) sm.SetTexture(MainTexId, snowTex);
            sm.SetVector(CellsId, new Vector4(SnowW, SnowH, 0f, 0f));
            sm.SetFloat(LodId, 0f);
            sm.SetFloat(LevelsId, 6f);
            sm.SetFloat(GainId, shown);
            sm.SetFloat(RevealId, 1.5f);
            sm.SetFloat(GlitchId, glitch * SnowW * 0.5f);
            sm.SetVector(BandId, new Vector4(bandX, bandY, 0f, 0f));
            sm.SetColor(TintId, new Color(1f, 1f, 1f, 1f));
        }
    }

    private void Show(float t, float exitAt, GillaLoading.Words w)
    {
        Draw(w);
        bool bad = w.verdict == GillaIntegrity.Verdict.Outdated || w.verdict == GillaIntegrity.Verdict.Tampered;
        float lastStep = StepAt[3];
        float s = t - Settle;
        float levels = 3f;
        int idx;
        if (s < StepAt[1]) idx = 0;
        else if (s < StepAt[2]) idx = 1;
        else if (s < StepAt[3]) idx = 2;
        else { idx = 3; levels = 6f; }

        float gain = 0f;
        float up = Mathf.Clamp01(s / 0.8f);
        float reveal = 0f;
        if (s > 0f)
        {
            float ease = Mathf.Clamp01(1f - (1f - up) * (1f - up));
            gain = ease * 0.7f + 0.3f;
            reveal = Mathf.Min(s * 3f + 0.35f, 1.5f);
        }
        if (s < lastStep)
        {
            float since = Mathf.Max(s, 0f);
            gain = gain * ((1f - since / StepAt[3]) * -0.3f * Hash((int)(t * 14f)) + 1f);
        }
        float wordsGain = Mathf.Clamp01((s - 0.9f) / 0.6f);
        if (exitAt >= 0f)
        {
            float e = Mathf.Clamp01((t - exitAt) / ExitTime);
            idx = Mathf.Min(idx, 3 - (int)(e * 3.99f));
            gain = gain * (1f - e);
            levels = 3f;
            wordsGain = wordsGain * (1f - Mathf.Clamp01(e * 1.6f));
        }

        float chance = lastStep <= s ? 0.035f : 0.3f;
        if (bad) chance = 0.14f;
        float bandY = 0f;
        float bandX = 0.5f;
        float glitch = 0f;
        if (exitAt < 0f && s > 0f)
        {
            float f = (int)(t / 0.11f);
            if (Hash(f * 1.7f + 3f) < chance)
            {
                float a = Hash(f + 11f);
                bandX = Hash(f + 23f);
                float c = Hash(f + 31f);
                glitch = (a * 2f - 1f) * 0.06f;
                levels = 3f;
                bandY = c * 0.07f + 0.02f;
            }
        }

        // Redux: the face picture itself is red now (Gilla_LoadingHead.png), so no tint by default
        float tintG = bad ? 0.42f : 1f;
        float tintB = bad ? 0.4f : 1f;
        int cells = Steps[idx];

        Material pm = Mat(picture, ref pictureMat);
        if (pm != null)
        {
            float cf = cells;
            pm.SetVector(CellsId, new Vector4(cf, cf, 0f, 0f));
            pm.SetFloat(LodId, (float)Math.Log(SourceSize / cf, 2.0));
            pm.SetFloat(LevelsId, levels);
            pm.SetFloat(GainId, gain);
            pm.SetFloat(RevealId, reveal);
            pm.SetFloat(GlitchId, glitch * cf);
            pm.SetVector(BandId, new Vector4(bandX, bandY, 0f, 0f));
            pm.SetColor(TintId, new Color(1f, tintG, tintB, 1f));
        }

        Material wm = Mat(words, ref wordsMat);
        if (wm != null)
        {
            if (wm.GetTexture(MainTexId) != tex)
            {
                wm.SetTexture(MainTexId, tex);
            }
            wm.SetVector(CellsId, new Vector4(W, H, 0f, 0f));
            wm.SetFloat(LodId, 0f);
            wm.SetFloat(LevelsId, 6f);
            wm.SetFloat(GainId, wordsGain);
            wm.SetFloat(RevealId, 1.5f);
            wm.SetFloat(GlitchId, glitch * 256f * 0.5f);
            wm.SetVector(BandId, new Vector4(bandX, bandY, 0f, 0f));
            wm.SetColor(TintId, new Color(1f, 1f, 1f, 1f));
        }
        if (Application.isPlaying) Snow(gain, glitch, bandX, bandY);   // the snow comes and goes with the head
    }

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

    private static float Hash(float n)
    {
        float v = Mathf.Sin(n * 12.9898f) * 43758.547f;
        return Mathf.Clamp01(v - (int)v);
    }

    private void Draw(GillaLoading.Words w)
    {
        GillaIntegrity.Verdict verdict = w.verdict;
        int bars = Mathf.RoundToInt(w.progress * 30f);
        string key = string.Format("{0}|{1}|{2}|{3}|{4}|{5}|{6}", w.verdict, w.status, bars, w.build, w.latest, w.message, w.codes);
        if (key == drawn && tex != null)
        {
            return;
        }
        drawn = key;
        if (tex == null)
        {
            Texture2D t2 = new Texture2D(W, H, TextureFormat.RGBA32, false);
            t2.filterMode = FilterMode.Point;
            t2.wrapMode = TextureWrapMode.Clamp;
            t2.hideFlags = HideFlags.DontSave;
            t2.name = "GillaLoadingWords";
            tex = t2;
            px = new Color32[W * H];
        }
        for (int i = 0; i < px.Length; i++)
        {
            px[i] = Clear;
        }
        if (title == null)
        {
            title = titleFont != null ? new ScreenFont(titleFont.text) : null;
        }
        if (text == null)
        {
            text = textFont != null ? new ScreenFont(textFont.text) : null;
        }

        bool bad = verdict == GillaIntegrity.Verdict.Outdated || verdict == GillaIntegrity.Verdict.Tampered;
        ScreenFont.Style ts = new ScreenFont.Style();
        ts.scale = 3;
        ts.slant = 0.25f;
        if (!bad && xmas)
        {
            ts.colours = XmasRed;
            ts.shadow = XmasShadow;
        }
        else if (!bad)
        {
            ts.colours = Blue;
            ts.shadow = new Color32(0, 40, 90, 255);
        }
        else
        {
            ts.colours = Red;
            ts.shadow = new Color32(70, 0, 0, 255);
        }
        if (title != null && title.Measure("GILLA", ts.scale) > W - 8)
        {
            ts.scale = 2;   // Redux: the longer name has to fit the screen
        }
        Line(title, 128, 2, "GILLA", ts);

        string ver = "editor";
        if (w.build > 0)
        {
            ver = "build " + w.build.ToString();
        }

        if (w.verdict == GillaIntegrity.Verdict.Tampered)
        {
            bool known;
            List<string> what = TamperedWords(w.codes, out known, null);
            Line(text, 128, 32, "THIS COPY OF GILLA WAS CHANGED", new ScreenFont.Style { scale = 1, slant = 0f, bold = true, colours = Red });
            Line(text, 128, 44, Fit(what[0]), new ScreenFont.Style { scale = 1, slant = 0f, colours = Milk });
            Line(text, 128, 54, "code " + w.codes, new ScreenFont.Style { scale = 1, slant = 0f, colours = Grey });
        }
        else if (w.verdict == GillaIntegrity.Verdict.Outdated)
        {
            Line(text, 128, 30, "UPDATE NEEDED", new ScreenFont.Style { scale = 1, slant = 0f, bold = true, colours = Gold });
            Line(text, 128, 40, "You have " + ver + ".", new ScreenFont.Style { scale = 1, slant = 0f, colours = Milk });
            string newest = "There's a newer one.";
            if (!string.IsNullOrEmpty(w.latest))
            {
                newest = "The newest is " + w.latest + ".";
            }
            Line(text, 128, 49, newest, new ScreenFont.Style { scale = 1, slant = 0f, colours = Milk });
            if (!string.IsNullOrEmpty(w.message))
            {
                Line(text, 128, 58, Fit(w.message), new ScreenFont.Style { scale = 1, slant = 0f, colours = Gold });
            }
        }
        else
        {
            string label;
            if (w.status == "LOADING")
            {
                int pct = Mathf.RoundToInt(w.progress * 100f);
                label = "LOADING " + pct.ToString() + "%";
            }
            else
            {
                label = w.status ?? "";
            }
            Line(text, 128, 34, label, new ScreenFont.Style { scale = 1, slant = 0f, colours = Milk });
            for (int i = 0; i < 30; i++)
            {
                for (int r = 47; r < 52; r++)
                {
                    for (int k = 0; k < 6; k++)
                    {
                        Color32 c;
                        if (i < bars)
                        {
                            c = ScreenFont.Gradient(xmas ? XmasGreen : Blue, (r - 47) / 4f);
                        }
                        else
                        {
                            c = xmas ? XmasBarOff : BarOff;
                        }
                        px[(H - 1 - r) * W + 23 + i * 7 + k] = c;
                    }
                }
            }
        }

        // the game's version as shown (GillaComputer.Version, 82) and the build (GillaBuildStamp: 487427)
        Line(text, 128, 66, NetworkBootstrap.MarkLine, new ScreenFont.Style { scale = 1, slant = 0f, colours = xmas ? XmasGreen : Blue });
        Line(text, 128, 78, "v" + GillaComputer.Version.ToString() + "  " + ver, new ScreenFont.Style { scale = 1, slant = 0f, colours = Grey });
        tex.SetPixels32(px);
        tex.Apply(false);
    }

    private static string Fit(string line)
    {
        if (line.Length < 43)
        {
            return line;
        }
        return line.Substring(0, 39) + "...";
    }

    // What the codes on the CHANGED screen stand for, one word each.
    public static string KeyWords()
    {
        return "S signer  I installer  C code  F frida  R root  H hooks  D debugger  A cheat app";
    }

    // The CHANGED screen's lines for these codes (and a cheat app's name, if one was found): what to do about it.
    // found: whether any of the codes is one it knows.
    public static List<string> TamperedWords(string codes, out bool found, string cheatApp)
    {
        codes = codes ?? "";
        List<string> lines = new List<string>();
        found = false;
        if (!string.IsNullOrEmpty(cheatApp))
        {
            found = true;
            lines.Add("Uninstall " + Fit(cheatApp.ToUpperInvariant()) + " to play.");
        }
        if (Has('S', codes) || Has('I', codes) || Has('C', codes))
        {
            found = true;
            lines.Add("Reinstall the game from the store to play.");
        }
        if (Has('F', codes) || Has('H', codes) || Has('D', codes))
        {
            found = true;
            lines.Add("Close what's hooked into the game to play.");
        }
        if (Has('R', codes))
        {
            found = true;
            lines.Add("A rooted headset can't play.");
        }
        if (Has('A', codes) && string.IsNullOrEmpty(cheatApp))
        {
            found = true;
            lines.Add("Uninstall the cheat app to play.");
        }
        if (!found)
        {
            lines.Add("Reinstall the game to play.");
        }
        return lines;
    }

    private static bool Has(char c, string codes)
    {
        return codes.IndexOf(c) >= 0 || codes.IndexOf(char.ToLowerInvariant(c)) >= 0;
    }

    private void Line(ScreenFont font, int x, int y, string line, ScreenFont.Style style)
    {
        if (font == null)
        {
            int scale = Mathf.Max(style.scale, 1);
            int width = PixelFont.Measure(line, scale);
            PixelFont.Draw(px, W, H, x - width / 2, y, line, style.colours[0], scale);
        }
        else
        {
            font.DrawCentred(px, W, H, x, y, line, style);
        }
    }

    private void OnDestroy()
    {
        if (current == this)
        {
            current = null;
        }
        if (tex != null)
        {
            if (Application.isPlaying)
            {
                Destroy(tex);
            }
            else
            {
                DestroyImmediate(tex);
            }
        }
        if (pictureMat != null)
        {
            Destroy(pictureMat);
        }
        if (wordsMat != null)
        {
            Destroy(wordsMat);
        }
        if (snowMat != null)
        {
            Destroy(snowMat);
        }
        if (snowTex != null)
        {
            Destroy(snowTex);
        }
    }
}
