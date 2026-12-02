// GillaLevelPanel: the lobby's level board. Its screen shows your level, how far into it you are,
// and one of two tabs (the keys under it): REWARDS, what each level gives (the monsters you get by
// reaching them: MonsterChoice.LevelRewards), and BUY, XP for bolts: the rest of the way to the next
// level, +10 XP or +100 XP, a key beside each row (shown only on that tab).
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

    private const int W = 128;
    private const int H = 192;
    // The BUY rows' middles (px from the top), level with the keys beside the screen.
    private static readonly int[] RowTops = new int[] { 50, 92, 134 };
    // What each BUY row gives (0: the rest of the way to the next level).
    private static readonly int[] RowXp = new int[] { 0, 10, 100 };
    private const int XpPerBolt = 2;
    // Tests: buy with no server to tell.
    public static bool NoServerForTest;
    private static readonly int BaseMap = Shader.PropertyToID("_BaseMap");
    private static readonly Color32 Bolt = new Color32(150, 205, 255, 255);
    private static readonly Color32 BoltDark = new Color32(70, 110, 160, 255);
    private static readonly Color32 Good = new Color32(120, 255, 140, 255);
    private static readonly Color32 Bad = new Color32(255, 90, 80, 255);
    private static readonly Color32 BarBack = new Color32(40, 40, 40, 255);
    private static readonly Color32 BarFill = new Color32(236, 236, 236, 255);
    private Texture2D tex;
    private Color32[] px;
    private MaterialPropertyBlock block;
    private ScreenFont title;
    private ScreenFont text;
    private string shown;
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
        string key = tab + "|" + GillaLevel.Xp + "|" + Coins.Bolts + "|" + said;
        if (!force && key == shown)
        {
            return;
        }
        shown = key;
        GillaBoardLook.Clear(px, W, H);
        GillaBoardLook.Frame(px, W, H, 3);

        // Your level, and the bar to the next.
        int level = GillaLevel.Level;
        Line(title, W / 2, 6, "LEVEL " + level, Style(GillaBoardLook.White, 1), true);
        int into = GillaLevel.IntoLevel;
        int need = Mathf.Max(GillaLevel.ForNext, 1);
        int barX = 10;
        int barW = W - 20;
        Fill(barX, 17, barW, 4, BarBack);
        Fill(barX, 17, Mathf.Clamp(Mathf.RoundToInt(barW * (float)into / need), 0, barW), 4, BarFill);
        Line(text, W / 2, 24, into + " / " + need + " XP", Style(GillaBoardLook.Dim, 1), true);
        GillaBoardLook.Rule(px, W, H, 6, W - 7, 34);

        if (tab == 0)
        {
            Rewards(level);
        }
        else
        {
            Buying();
        }

        // Your bolts, and what was just said.
        GillaBoardLook.Rule(px, W, H, 6, W - 7, H - 24);
        string bolts = Coins.BoltsText;
        int bw = Measure(text, bolts, 1);
        int bx = (W - (bw + 9)) / 2;
        BoltIcon(bx, H - 18);
        Line(text, bx + 9, H - 18, bolts, Style(new[] { Bolt, Bolt }, 1), false);
        if (said.Length > 0)
        {
            Line(text, W / 2, H - 34, said, Style(sayBad ? new[] { Bad, Bad } : new[] { Good, Good }, 1), true);
        }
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

    private void Rewards(int level)
    {
        Line(title, W / 2, 39, "REWARDS", Style(GillaBoardLook.Soft, 1), true);
        IReadOnlyList<KeyValuePair<int, string>> rewards = MonsterChoice.LevelRewards;
        int y = 54;
        if (rewards.Count == 0)
        {
            Line(text, W / 2, y, "NONE YET", Style(GillaBoardLook.Dim, 1), true);
            return;
        }
        foreach (KeyValuePair<int, string> r in rewards)
        {
            if (y > H - 50)
            {
                break;
            }
            bool got = level >= r.Key || MonsterChoice.Given(r.Value);
            Color32[] look = got ? GillaBoardLook.White : GillaBoardLook.Dim;
            Line(text, 10, y, "LV " + r.Key, Style(look, 1), false);
            Line(text, W - 10 - Measure(text, Label(r.Value), 1), y, Label(r.Value), Style(look, 1), false);
            string state = got ? "YOURS" : (r.Key - level) + " TO GO";
            Line(text, W - 10 - Measure(text, state, 1), y + 10, state, Style(got ? new[] { Good, Good } : GillaBoardLook.Dim, 1), false);
            y += 24;
        }
    }

    private void Buying()
    {
        for (int row = 0; row < RowTops.Length; row++)
        {
            int mid = RowTops[row];
            string what = RowXp[row] <= 0 ? "NEXT LEVEL" : "+" + RowXp[row] + " XP";
            int price = RowBolts(row);
            bool can = Coins.Bolts >= price;
            Line(text, 10, mid - 8, what, Style(GillaBoardLook.White, 1), false);
            if (RowXp[row] <= 0)
            {
                Line(text, 10, mid + 2, ToNextLevel + " XP", Style(GillaBoardLook.Dim, 1), false);
            }
            string p = price.ToString();
            int pw = Measure(text, p, 1);
            int x = W - 10 - pw;
            BoltIcon(x - 9, mid + 2);
            Line(text, x, mid + 2, p, Style(can ? new[] { Bolt, Bolt } : new[] { Bad, Bad }, 1), false);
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

    // A little hex bolt head, 7 px.
    private void BoltIcon(int x, int y)
    {
        Fill(x + 2, y, 3, 1, Bolt);
        Fill(x + 1, y + 1, 5, 1, Bolt);
        Fill(x, y + 2, 7, 3, Bolt);
        Fill(x + 1, y + 5, 5, 1, Bolt);
        Fill(x + 2, y + 6, 3, 1, Bolt);
        Fill(x + 3, y + 2, 1, 3, BoltDark);
        Fill(x + 2, y + 3, 3, 1, BoltDark);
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
