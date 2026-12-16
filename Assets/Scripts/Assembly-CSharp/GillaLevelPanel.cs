// ORIGINAL PROJECT ATTRIBUTION
// Please preserve the original developer credits and attribution.
// This project contains substantial restoration, development,
// optimization, and implementation work by the credited developer.
// Future modifications and contributions should retain existing
// attribution and acknowledge the original work.

// GillaLevelPanel: the lobby's level board, laid out as the shipped game's (160 x 240, its tab boxes along
// the foot). Its screen shows one of two tabs (the keys under it, and the boxes along the screen's foot):
// "Rewards", what each level gives (the monsters you get by reaching them: MonsterChoice.LevelRewards,
// LEVEL n / UNLOCKED), and "YOU'RE LEVEL n"; and "Buy Levels", XP for bolts: the rest of the way to the
// next level, +10 XP or +100 XP, each row a BUY box, with a key beside it (shown only on that tab).
// Both start with your bolts under the title.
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
    // The BUY rows' middles (px from the top), level with the keys beside the screen.
    private static readonly int[] RowTops = new int[] { 63, 115, 167 };
    private const int RowHeight = 44;
    // The tab boxes along the foot: REWARDS, BUY.
    private const int TabTop = 214;
    private const int TabHeight = 20;
    private const int TabLeft = 8;
    private const int TabWidth = 70;
    private const int TabGap = 4;
    // What each BUY row gives (0: the rest of the way to the next level).
    private static readonly int[] RowXp = new int[] { 0, 10, 100 };
    private const int XpPerBolt = 2;
    // Tests: buy with no server to tell.
    public static bool NoServerForTest;
    private static readonly int BaseMap = Shader.PropertyToID("_BaseMap");
    private static readonly Color32 Good = new Color32(120, 255, 140, 255);
    private static readonly Color32 Bad = new Color32(255, 90, 80, 255);
    private Texture2D tex;
    private Color32[] px;
    private MaterialPropertyBlock block;
    private ScreenFont title;
    private ScreenFont text;
    private string shown;
    private int shownTab;
    private int shownXp;
    private int shownBolts;
    private string said = "";
    private float sayUntil;
    private bool sayBad;
    private int tab;
    private static int sinceBuy = -1;

    public int Tab
    {
        get { return tab; }
    }

    // XP still to go to the next level.
    public static int ToNextLevel
    {
        get { return Mathf.Max(GillaLevel.ForNext - GillaLevel.IntoLevel, 1); }
    }

    public static int BoltsToNextLevel
    {
        get { return BoltsFor(ToNextLevel); }
    }

    private static int BoltsFor(int xp)
    {
        return Mathf.Max(1, (xp + XpPerBolt - 1) / XpPerBolt);
    }

    public static int RowBolts(int row)
    {
        if (row < 0 || row >= RowXp.Length)
        {
            return 0;
        }
        return RowXp[row] <= 0 ? BoltsToNextLevel : BoltsFor(RowXp[row]);
    }

    private static int RowGives(int row)
    {
        if (row < 0 || row >= RowXp.Length)
        {
            return 0;
        }
        return RowXp[row] <= 0 ? ToNextLevel : RowXp[row];
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void Fresh()
    {
        NoServerForTest = false;
        sinceBuy = -1;
    }

    private void OnEnable()
    {
        if (screen == null)
        {
            return;
        }
        if (tex == null)
        {
            tex = new Texture2D(W, H, TextureFormat.RGBA32, false);
            tex.filterMode = FilterMode.Point;
            tex.wrapMode = TextureWrapMode.Clamp;
            tex.name = "GillaLevelPanel";
            tex.hideFlags = HideFlags.HideAndDontSave;
            px = new Color32[W * H];
        }
        title = titleFont != null ? new ScreenFont(titleFont.text) : null;
        text = textFont != null ? new ScreenFont(textFont.text) : null;
        GillaLevel.Changed += OnChanged;
        Coins.Changed += OnChanged;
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
        ShowKeys();
        Redraw(true);
    }

    private void OnDisable()
    {
        GillaLevel.Changed -= OnChanged;
        Coins.Changed -= OnChanged;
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
    }

    private void OnChanged()
    {
        shown = null;
    }

    private void Update()
    {
        if (said.Length > 0 && sayUntil <= Time.time)
        {
            said = "";
            shown = null;
        }
        Redraw(false);
    }

    public void ShowTab(int which)
    {
        which = Mathf.Clamp(which, 0, 1);
        if (which == tab)
        {
            return;
        }
        tab = which;
        ShowKeys();
        Redraw(true);
    }

    private void ShowKeys()
    {
        if (buyGroup != null)
        {
            buyGroup.SetActive(tab == 1);
        }
    }

    private void OnTab(PressKey key)
    {
        int i = Array.IndexOf(tabKeys, key);
        if (i < 0)
        {
            return;
        }
        Play(tabSound, 0.6f);
        ShowTab(i);
    }

    private void OnBuy(PressKey key)
    {
        if (tab != 1)
        {
            return;
        }
        int row = Array.IndexOf(buyKeys, key);
        if (row < 0 || sinceBuy == Time.frameCount)
        {
            return;
        }
        sinceBuy = Time.frameCount;
        int levelBefore = GillaLevel.Level;
        int price = RowBolts(row);
        int got = BuyXp(RowGives(row));
        if (got < 0)
        {
            Say("NEED " + (price - Coins.Bolts) + " MORE BOLTS", true);
            Play(nopeSound, 0.8f);
            return;
        }
        if (GillaLevel.Level > levelBefore)
        {
            Say("LEVEL " + GillaLevel.Level + "!", false);
            Play(levelUpSound, 0.8f);
        }
        else
        {
            Say("+" + RowGives(row) + " XP", false);
        }
        Play(buySound, 0.8f);
    }

    // Buys this much XP for its bolts: the levels it took you up, or -1 if you're short of bolts.
    // (The old account server keeps XP and bolts; it's told of the bolts spent here. With the PlayFab
    // economy the bolts come off its currency and the XP is saved with your profile: GillaCloud.BoughtXp.)
    public static int BuyXp(int xp)
    {
        if (xp <= 0)
        {
            return 0;
        }
        int price = BoltsFor(xp);
        if (Coins.Bolts < price)
        {
            return -1;
        }
        int before = GillaLevel.Level;
        Coins.SpendBolts(price, "XP" + xp);
        GillaLevel.Adopt(GillaLevel.Xp + xp);
        if (GillaEconomy.Active) GillaCloud.BoughtXp(xp);
        return GillaLevel.Level - before;
    }

    public void Refresh()
    {
        Redraw(true);
    }

    private void Say(string line, bool bad)
    {
        said = line ?? "";
        sayBad = bad;
        sayUntil = Time.time + 2.5f;
        shown = null;
    }

    private void Redraw(bool force)
    {
        if (screen == null || tex == null)
        {
            return;
        }
        // What's drawn comes from these (compared as they are: building a text of them every frame to compare
        // made garbage). shown = null still asks for a redraw.
        int xp = GillaLevel.Xp;
        int boltCount = Coins.Bolts;
        if (!force && shown != null && tab == shownTab && xp == shownXp && boltCount == shownBolts && said == shown)
        {
            return;
        }
        shown = said;
        shownTab = tab;
        shownXp = xp;
        shownBolts = boltCount;
        GillaBoardLook.Clear(px, W, H);
        GillaBoardLook.Frame(px, W, H, 3);

        // The title, your bolts under it, and a line.
        int level = GillaLevel.Level;
        string heading = tab == 0 ? "Rewards" : "Buy Levels";
        // big, as the shipped board's (it runs up to the frame when it's long: "Buy Levels")
        int bigW = Measure(title, heading, 2);
        int big = bigW <= W - 10 ? 2 : 1;
        Line(title, big == 2 ? Mathf.Min(8, W - 6 - bigW) : 8, 6, heading, Style(GillaBoardLook.White, big), false);
        string bolts = Coins.BoltsText + " BOLTS";
        BoltIcon(9, 27, GillaBoardLook.Soft[0], GillaBoardLook.Dim[1]);
        Line(text, 19, 26, bolts, Style(GillaBoardLook.Soft, 1), false);
        GillaBoardLook.Rule(px, W, H, 6, W - 7, 37);

        if (tab == 0)
        {
            Rewards(level);
        }
        else
        {
            Buying();
        }

        // What was just said, over the tabs.
        if (said.Length > 0)
        {
            Line(text, W / 2, TabTop - 15, said, Style(sayBad ? new[] { Bad, Bad } : new[] { Good, Good }, 1), true);
        }
        Tabs();
        tex.SetPixels32(px);
        tex.Apply(false);
        if (block == null)
        {
            block = new MaterialPropertyBlock();
        }
        screen.GetPropertyBlock(block);
        block.SetTexture(BaseMap, tex);
        screen.SetPropertyBlock(block);
    }

    // The two tab boxes along the foot: the one showing outlined white, the other grey.
    private void Tabs()
    {
        string[] names = { "REWARDS", "BUY" };
        for (int i = 0; i < 2; i++)
        {
            bool on = i == tab;
            int x = TabLeft + i * (TabWidth + TabGap);
            GillaBoardLook.Box(px, W, H, x, TabTop, TabWidth, TabHeight, on ? GillaBoardLook.Solid : GillaBoardLook.Edge);
            Line(text, x + TabWidth / 2, TabTop + 6, names[i], Style(on ? GillaBoardLook.White : GillaBoardLook.Dim, 1), true);
        }
    }

    // LEVEL n  MONSTER / UNLOCKED, one under the other, then which level you are.
    private void Rewards(int level)
    {
        IReadOnlyList<KeyValuePair<int, string>> rewards = MonsterChoice.LevelRewards;
        int y = 45;
        if (rewards.Count == 0)
        {
            Line(text, W / 2, y, "NONE YET", Style(GillaBoardLook.Dim, 1), true);
        }
        int nameX = 10 + Measure(text, "LEVEL 000  ", 1);
        foreach (KeyValuePair<int, string> r in rewards)
        {
            if (y > TabTop - 46)
            {
                break;
            }
            bool got = level >= r.Key || MonsterChoice.Given(r.Value);
            Color32[] look = got ? GillaBoardLook.White : GillaBoardLook.Dim;
            Line(text, 10, y, "LEVEL " + r.Key, Style(look, 1), false);
            Line(text, nameX, y, Label(r.Value), Style(look, 1), false);
            Line(text, 10, y + 10, got ? "UNLOCKED" : (r.Key - level) + " TO GO", Style(got ? GillaBoardLook.Soft : GillaBoardLook.Dim, 1), false);
            y += 24;
        }
        if (said.Length == 0)
        {
            Line(text, W / 2, Mathf.Min(y + 2, TabTop - 15), "YOU'RE LEVEL " + level, Style(GillaBoardLook.Soft, 1), true);
        }
    }

    // A row a BUY key: a BUY box (grey while you're short of bolts), what it gives and its price.
    private void Buying()
    {
        for (int row = 0; row < RowTops.Length; row++)
        {
            int mid = RowTops[row];
            Fill(8, mid - RowHeight / 2 + 2, W - 16, RowHeight - 4, GillaBoardLook.Band);
            string what = RowXp[row] <= 0 ? "LEVEL " + (GillaLevel.Level + 1) : "+" + RowXp[row] + " XP";
            int price = RowBolts(row);
            bool can = Coins.Bolts >= price;
            GillaBoardLook.Box(px, W, H, 14, mid - 10, 34, 20, can ? GillaBoardLook.Solid : GillaBoardLook.Edge);
            Line(text, 31, mid - 4, "BUY", Style(can ? GillaBoardLook.White : GillaBoardLook.Dim, 1), true);
            Line(title, 56, mid - 11, what, Style(can ? GillaBoardLook.White : GillaBoardLook.Soft, 1), false);
            Line(text, 56, mid + 3, price.ToString("N0") + " BOLTS", Style(can ? GillaBoardLook.Soft : GillaBoardLook.Dim, 1), false);
        }
    }

    private static string Label(string monster)
    {
        MonsterCatalog.Entry e = MonsterCatalog.Of(MonsterChoice.NumberOf(monster));
        if (e != null && !string.IsNullOrEmpty(e.label))
        {
            return e.label;
        }
        return string.IsNullOrEmpty(monster) ? "" : monster.ToUpperInvariant();
    }

    private static int Measure(ScreenFont font, string s, int scale)
    {
        if (string.IsNullOrEmpty(s))
        {
            return 0;
        }
        return font != null ? font.Measure(s, scale) : PixelFont.Measure(s, scale);
    }

    private static ScreenFont.Style Style(Color32[] colours, int scale)
    {
        return new ScreenFont.Style { scale = scale, colours = colours, shadow = new Color32(0, 0, 0, 200) };
    }

    private void Line(ScreenFont font, int x, int y, string line, ScreenFont.Style style, bool centred)
    {
        if (string.IsNullOrEmpty(line))
        {
            return;
        }
        if (font == null)
        {
            int w = PixelFont.Measure(line, Mathf.Max(style.scale, 1));
            PixelFont.Draw(px, W, H, centred ? x - w / 2 : x, y, line, style.colours[0], Mathf.Max(style.scale, 1));
            return;
        }
        if (centred)
        {
            font.DrawCentred(px, W, H, x, y, line, in style);
        }
        else
        {
            font.Draw(px, W, H, x, y, line, in style);
        }
    }

    private void Fill(int x, int y, int w, int h, Color32 colour)
    {
        PixelFont.Fill(px, W, H, x, y, w, h, colour);
    }

    // A little round bolt head, 7 px (grey, as the shipped board's).
    private void BoltIcon(int x, int y, Color32 face, Color32 dark)
    {
        Fill(x + 2, y, 3, 1, face);
        Fill(x + 1, y + 1, 5, 1, face);
        Fill(x, y + 2, 7, 3, face);
        Fill(x + 1, y + 5, 5, 1, face);
        Fill(x + 2, y + 6, 3, 1, face);
        Fill(x + 3, y + 2, 1, 3, dark);
        Fill(x + 2, y + 3, 3, 1, dark);
    }

    private void Play(AudioClip clip, float volume)
    {
        if (clip == null)
        {
            return;
        }
        Vector3 at = screen != null ? screen.transform.position : transform.position;
        Sfx.Play(new[] { clip }, at, volume, 0.97f, 1.03f);
    }

    private void OnDestroy()
    {
        if (tex != null)
        {
            Destroy(tex);
        }
    }
}
