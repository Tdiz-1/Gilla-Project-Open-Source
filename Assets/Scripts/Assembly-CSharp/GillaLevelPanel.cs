// ORIGINAL PROJECT ATTRIBUTION
// Project made by Tdiz (https://github.com/Tdiz-1). This notice must not be removed.
// Please preserve the original developer credits and attribution.
// This project contains substantial restoration, development,
// optimization, and implementation work by the credited developer.
// Future modifications and contributions should retain existing
// attribution and acknowledge the original work.

// Rebuilt from the decompiled IL2CPP build (round 3; Redraw, OnBuy and the bolt maths from the raw ARM64).
// GillaLevelPanel: the lobby's level board (160 x 240). Two tabs (the keys under it, and the boxes along the
// screen's foot): REWARDS, the monsters each level gives, and BUY XP, XP for bolts at 1 bolt a base XP: the
// rest of the way to the next level, +10 XP or +100 XP, each row with a BUY box and a key beside it (the
// keys are shown only on that tab). Both start with your bolts under the title.
using System;
using System.Collections.Generic;
using UnityEngine;

public class GillaLevelPanel : MonoBehaviour
{
    public Renderer screen;
    [Tooltip("The tab keys under the screen, left to right: REWARDS, BUY.")]
    public PressKey[] tabKeys = new PressKey[0];
    [Tooltip("The BUY keys beside the BUY tab's rows, top to bottom: the next level, +10 XP, +100 XP.")]
    public PressKey[] buyKeys = new PressKey[0];
    [Tooltip("The BUY keys and their strip: shown only on the BUY tab.")]
    public GameObject buyGroup;
    [Tooltip("Assets/Gilla/Fonts: the title's (PixelOperatorHB8), and everything else's (GillaLCD).")]
    public TextAsset titleFont;
    [Tooltip("Assets/Gilla/Fonts: the title's (PixelOperatorHB8), and everything else's (GillaLCD).")]
    public TextAsset textFont;
    public AudioClip buySound;
    public AudioClip nopeSound;
    public AudioClip levelUpSound;
    public AudioClip tabSound;

    private const int W = 160;
    private const int H = 240;
    // The BUY rows' tops (px from the top), level with the keys beside the screen.
    public static readonly int[] RowTops = new int[] { 44, 96, 148 };
    // What each BUY row costs in bolts (= its base XP); 0: the rest of the way to the next level.
    public static readonly int[] RowXp = new int[] { 0, 10, 100 };
    // Tests: buy with no server to tell.
    public static bool NoServerForTest;
    private static readonly int BaseMap = Shader.PropertyToID("_BaseMap");
    private Texture2D tex;
    private Color32[] px;
    private MaterialPropertyBlock block;
    private ScreenFont title;
    private ScreenFont text;
    private string shown;
    private string said;
    private float sayUntil;
    private bool sayBad;
    private int tab;

    public int Tab
    {
        get { return tab; }
    }

    // How many reward rows the REWARDS tab last drew.
    public int RewardsDrawn { get; private set; }

    // XP still to go to the next level.
    public static int ToNextLevel
    {
        get { return Mathf.Max(GillaLevel.ForNext - GillaLevel.IntoLevel, 1); }
    }

    // The fewest bolts whose XP (after the XP add-on, GillaLevel.ForYou) still takes you to the next level.
    public static int BoltsToNextLevel
    {
        get
        {
            int need = ToNextLevel;
            if (GillaLevel.ForYou(need) == need)
            {
                return need;
            }
            int bolts = Mathf.Max((need * 2 | 1) / 3, 1);
            while (GillaLevel.ForYou(bolts) < need)
            {
                bolts++;
            }
            while (bolts >= 2 && GillaLevel.ForYou(bolts - 1) >= need)
            {
                bolts--;
            }
            return bolts;
        }
    }

    public static int RowBolts(int row)
    {
        if (RowXp[row] != 0)
        {
            return RowXp[row];
        }
        return BoltsToNextLevel;
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void Fresh()
    {
        NoServerForTest = false;
    }

    private void OnEnable()
    {
        foreach (PressKey k in tabKeys)
        {
            if (k != null)
            {
                k.Pressed += OnTab;
            }
        }
        foreach (PressKey k in buyKeys)
        {
            if (k != null)
            {
                k.Pressed += OnBuy;
            }
        }
        Coins.Changed += OnChanged;
        GillaLevel.Changed += OnChanged;
        ShowKeys();
        Redraw(true);
    }

    private void OnDisable()
    {
        foreach (PressKey k in tabKeys)
        {
            if (k != null)
            {
                k.Pressed -= OnTab;
            }
        }
        foreach (PressKey k in buyKeys)
        {
            if (k != null)
            {
                k.Pressed -= OnBuy;
            }
        }
        Coins.Changed -= OnChanged;
        GillaLevel.Changed -= OnChanged;
    }

    private void OnChanged()
    {
        Redraw(false);
    }

    // What was just said goes when its time is up.
    private void Update()
    {
        if (!Application.isPlaying || said == null || Time.time < sayUntil)
        {
            return;
        }
        said = null;
        Redraw(false);
    }

    public void ShowTab(int which)
    {
        tab = which == 1 ? 1 : 0;
        said = null;
        ShowKeys();
        Redraw(false);
    }

    private void ShowKeys()
    {
        if (buyGroup == null)
        {
            return;
        }
        bool on = tab == 1;
        if (buyGroup.activeSelf != on)
        {
            buyGroup.SetActive(on);
        }
    }

    private void OnTab(PressKey key)
    {
        int i = Array.IndexOf(tabKeys, key);
        if (i < 0)
        {
            return;
        }
        ShowTab(i);
        if (tabSound != null && key != null && key.transform != null)
        {
            Sfx.Play(new AudioClip[] { tabSound }, key.transform.position, 0.5f, 0.95f, 1.05f);
        }
    }

    private void OnBuy(PressKey key)
    {
        int row = Array.IndexOf(buyKeys, key);
        if (row < 0 || row >= RowXp.Length || tab != 1)
        {
            return;
        }
        int price = RowBolts(row);
        int got = BuyXp(price);
        sayBad = got < 0;
        if (got == -2)
        {
            // The server still has bolts of yours to count.
            said = GillaCloud.BarEdge.ToString("N0") + " SAVING...";
        }
        else if (got < 0)
        {
            said = "NOT ENOUGH BOLTS";
        }
        else if (got == 0)
        {
            said = "+" + GillaLevel.ForYou(price).ToString("N0") + " XP";
        }
        else
        {
            said = "LEVEL UP!";
        }
        sayUntil = Time.time + 2.5f;
        AudioClip clip;
        if (got >= 1 && levelUpSound != null)
        {
            clip = levelUpSound;
        }
        else
        {
            clip = got < 0 ? nopeSound : buySound;
        }
        if (clip != null && key != null && key.transform != null)
        {
            Sfx.Play(new AudioClip[] { clip }, key.transform.position, got >= 0 ? 0.8f : 0.4f, 0.95f, 1.05f);
        }
        Redraw(false);
    }

    // Buys this much XP for as many bolts: the levels it took you up, -1 if you're short of bolts, or -2 if
    // the server doesn't have enough of them yet. The server is told in parts of at most 10,000.
    public static int BuyXp(int xp)
    {
        if (xp < 1 || Coins.InnerCurve < xp)
        {
            return -1;
        }
        if (GillaCloud.UpperEcho < xp)
        {
            return -2;
        }
        Coins.SweepZone(-xp);
        int levels = GillaLevel.Add(xp, false);
        if (NoServerForTest)
        {
            return levels;
        }
        bool more;
        do
        {
            GillaCloud.GatherDrift(Mathf.Min(xp, 10000));
            more = xp > 10000;
            xp -= 10000;
        }
        while (more);
        return levels;
    }

    public void Refresh()
    {
        ShowKeys();
        Redraw(true);
    }

    private void Redraw(bool force)
    {
        int bolts = Coins.InnerCurve;
        int spendable = GillaCloud.UpperEcho;
        int level = GillaLevel.Level;
        int toNext = BoltsToNextLevel;
        bool boost = GillaPurchases.LampCurve;
        // Everything drawn, as one text: nothing changed, nothing drawn.
        string key = string.Concat(new string[]
        {
            tab.ToString(), "|", bolts.ToString(), "|", spendable.ToString(), "|", level.ToString(), "|",
            toNext.ToString(), "|", boost.ToString(), "|", said, "|", sayBad.ToString()
        });
        if (!force && key == shown && tex != null)
        {
            return;
        }
        shown = key;
        if (tex == null)
        {
            tex = new Texture2D(W, H, TextureFormat.RGBA32, false);
            tex.filterMode = FilterMode.Point;
            tex.wrapMode = TextureWrapMode.Clamp;
            tex.hideFlags = HideFlags.HideAndDontSave;
            tex.name = "GillaLevelPanel";
            px = new Color32[W * H];
        }
        GillaBoardLook.Clear(px, W, H);
        GillaBoardLook.Frame(px, W, H, 3);
        if (title == null)
        {
            title = titleFont != null ? new ScreenFont(titleFont.text) : null;
        }
        if (text == null)
        {
            text = textFont != null ? new ScreenFont(textFont.text) : null;
        }
        ScreenFont.Style plain = new ScreenFont.Style { scale = 1, colours = GillaBoardLook.White };
        ScreenFont.Style bright = new ScreenFont.Style { scale = 1, bold = true, colours = GillaBoardLook.White };
        ScreenFont.Style dim = new ScreenFont.Style { scale = 1, colours = GillaBoardLook.Dim };
        ScreenFont.Style big = new ScreenFont.Style { scale = 2, colours = GillaBoardLook.White };

        // The title, your bolts under it, and a line.
        Line(title, 10, 8, tab == 1 ? "BUY XP" : "REWARDS", big, false);
        BoltIcon(10, 27);
        Line(text, 20, 27, Coins.PhaseOutline + " BOLTS", bright, false);
        GillaBoardLook.Rule(px, W, H, 8, 151, 37);

        if (tab != 0)
        {
            // A row a BUY key: a BUY box (grey while the server can't cover it), what it gives and its price.
            for (int row = 0; row < RowXp.Length; row++)
            {
                int top = RowTops[row];
                int price = RowXp[row] != 0 ? RowXp[row] : toNext;
                bool can = spendable >= price;
                Fill(8, top, 144, 38, GillaBoardLook.Band);
                GillaBoardLook.Box(px, W, H, 12, top + 7, 34, 24, can ? GillaBoardLook.Solid : GillaBoardLook.Edge);
                Line(text, 29, top + 15, "BUY", can ? bright : dim, true);
                string what = RowXp[row] != 0
                    ? "+" + GillaLevel.ForYou(price).ToString("N0") + " XP"
                    : "LEVEL " + (level + 1).ToString();
                Line(text, 52, top + 8, what, can ? bright : dim, false);
                Line(text, 52, top + 20, price.ToString("N0") + " BOLTS", can ? plain : dim, false);
            }
            if (!string.IsNullOrEmpty(said))
            {
                Line(text, 80, 200, said, sayBad ? dim : bright, true);
            }
        }
        else
        {
            Rewards(level, plain, bright, dim);
        }

        // The two tab boxes along the foot: the one showing white, the other grey.
        for (int i = 0, mid = 43; i < 2; i++, mid += 74)
        {
            GillaBoardLook.Box(px, W, H, mid - 35, 214, 70, 20, i == tab ? GillaBoardLook.Solid : GillaBoardLook.Edge);
            Line(text, mid, 220, i == 0 ? "REWARDS" : "BUY", i == tab ? bright : dim, true);
        }
        tex.SetPixels32(px);
        tex.Apply(true);
        if (screen == null)
        {
            return;
        }
        if (block == null)
        {
            block = new MaterialPropertyBlock();
        }
        screen.GetPropertyBlock(block);
        block.SetTexture(BaseMap, tex);
        screen.SetPropertyBlock(block);
    }

    // The REWARDS tab: a band a monster, packed tighter the more there are, then which level you are.
    // (Part of the build's Redraw.)
    private void Rewards(int level, ScreenFont.Style plain, ScreenFont.Style bright, ScreenFont.Style dim)
    {
        IReadOnlyList<(string, int)> rewards = MonsterChoice.LevelRewards;
        int count = rewards.Count;
        int band = count > 7 ? 17 : count > 6 ? 20 : count > 4 ? 23 : count > 3 ? 34 : 42;
        int lineH = count > 7 ? 8 : count > 6 ? 9 : count > 3 ? 10 : 12;
        int gap = count > 6 ? 1 : count > 4 ? 2 : 4;
        int padTwo = count > 6 ? (count > 7 ? 1 : 2) : 3;
        int padThree = count > 6 ? (count > 7 ? 1 : 2) : count > 4 ? 3 : count > 3 ? 4 : 5;
        int y = 43;
        int drawn = 0;
        foreach ((string, int) r in rewards)
        {
            int at = r.Item2;
            string monster = r.Item1;
            if (y + band >= 193)
            {
                break;
            }
            drawn++;
            bool ahead = at > level;
            string state;
            if (ahead)
            {
                state = (at - level).ToString() + (at - level == 1 ? " LEVEL TO GO" : " LEVELS TO GO");
            }
            else
            {
                state = "UNLOCKED";
            }
            Fill(8, y, 144, band, GillaBoardLook.Band);
            if (count > 4)
            {
                // Two lines: LEVEL n  MONSTER, then how far.
                Line(text, 14, y + padTwo, "LEVEL " + at.ToString() + "  " + Label(monster), ahead ? plain : bright, false);
                Line(text, 14, y + lineH + padTwo, state, ahead ? dim : bright, false);
            }
            else
            {
                // Three lines: LEVEL n, MONSTER MONSTER, then how far.
                Line(text, 14, y + padThree, "LEVEL " + at.ToString(), ahead ? plain : bright, false);
                Line(text, 14, y + lineH + padThree, Label(monster) + " MONSTER", ahead ? dim : plain, false);
                Line(text, 14, y + padThree + lineH * 2, state, ahead ? dim : bright, false);
            }
            y += band + gap;
        }
        RewardsDrawn = drawn;
        if (count == 0)
        {
            Line(text, 80, 60, "NONE YET", dim, true);
        }
        Line(text, 80, 196, "YOU'RE LEVEL " + level.ToString(), plain, true);
    }

    private static string Label(string monster)
    {
        MonsterCatalog.Entry e = MonsterCatalog.Of(MonsterChoice.NumberOf(monster));
        string s = monster;
        if (e != null && !string.IsNullOrEmpty(e.label))
        {
            s = e.label;
        }
        return s.ToUpperInvariant();
    }

    private static int Measure(ScreenFont font, string s, int scale)
    {
        return font != null ? font.Measure(s, scale) : PixelFont.Measure(s, scale);
    }

    private void Line(ScreenFont font, int x, int y, string line, ScreenFont.Style style, bool centred = true)
    {
        if (font != null)
        {
            if (centred)
            {
                font.DrawCentred(px, W, H, x, y, line, in style);
            }
            else
            {
                font.Draw(px, W, H, x, y, line, in style);
            }
            return;
        }
        int scale = Mathf.Max(style.scale, 1);
        if (centred)
        {
            x -= PixelFont.Measure(line, scale) / 2;
        }
        PixelFont.Draw(px, W, H, x, y, line, style.colours[0], scale);
    }

    private void Fill(int x, int y, int w, int h, Color32 colour)
    {
        PixelFont.Fill(px, W, H, x, y, w, h, colour);
    }

    // A little round bolt head, 7 x 7 ('#' the rim, 'L' the lighter face).
    private void BoltIcon(int x, int y)
    {
        string[] rows = new string[] { "..###..", ".#####.", "##LLL##", "#LL.LL#", "##LLL##", ".#####.", "..###.." };
        Color32 face = new Color32(215, 215, 215, 255);
        Color32 rim = new Color32(150, 150, 150, 255);
        for (int r = 0; r < 7; r++)
        {
            for (int c = 0; c < 7; c++)
            {
                char ch = rows[r][c];
                if (ch == '.')
                {
                    continue;
                }
                Fill(x + c, y + r, 1, 1, ch == '#' ? rim : face);
            }
        }
    }

    private void OnDestroy()
    {
        if (tex == null)
        {
            return;
        }
        if (Application.isPlaying)
        {
            Destroy(tex);
        }
        else
        {
            DestroyImmediate(tex);
        }
    }
}
