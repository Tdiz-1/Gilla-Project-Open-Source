// ORIGINAL PROJECT ATTRIBUTION
// Please preserve the original developer credits and attribution.
// This project contains substantial restoration, development,
// optimization, and implementation work by the credited developer.
// Future modifications and contributions should retain existing
// attribution and acknowledge the original work.

// Reconstructed from the IL2CPP build (decompiled, not the original source).
using System;
using System.Collections.Generic;
using UnityEngine;

[ExecuteAlways]
public class GillaBundleStand : MonoBehaviour
{
    [Tooltip("The bundle, by its catalog name. Empty: a stand waiting for one (or a monster's).")]
    public string bundleName;
    [Tooltip("A monster for BE THE MONSTER, by its name in the monster catalog, in place of a bundle (MonsterChoice).")]
    public string monsterName;
    public Renderer screen;
    [Tooltip("The button, over the place on the screen where it's drawn.")]
    public PressKey buyKey;
    [Tooltip("Assets/Gilla/Fonts: the title's (PixelOperatorHB8), and everything else's (GillaLCD).")]
    public TextAsset titleFont;
    [Tooltip("Assets/Gilla/Fonts: the title's (PixelOperatorHB8), and everything else's (GillaLCD).")]
    public TextAsset textFont;
    public AudioClip buySound;
    public AudioClip denySound;
    public AudioClip wearSound;
    [Tooltip("How near (m) you come for it to open.")]
    public float reach = 2.8f;
    [Tooltip("How long (s) after paying it says CHECKING, while the server asks Meta.")]
    public float checkingFor = 20f;
    public const int W = 256;
    public const int H = 192;
    public static readonly RectInt Button = new RectInt(52, 138, 152, 40);
    private const float AskEvery = 60;
    private const float OpenFor = 0.55f;
    private const float ShutFor = 0.14f;
    private static readonly int BaseMap = Shader.PropertyToID("_BaseMap");
    private static readonly Color32[] Ink = new Color32[] { new Color32(6, 6, 6, 255), new Color32(6, 6, 6, 255) };
    private Texture2D tex;
    private Color32[] px;
    private MaterialPropertyBlock block;
    private ScreenFont title;
    private ScreenFont text;
    private string shown;
    private bool shownDown;
    private string shownPicked;
    private string levelLabel;
    private int levelLabelOf;
    private float nextAsk;
    private float checkingUntil;
    private float popT = 1f;
    private bool near;
    private Vector3 fullSize;

    private CosmeticCatalog.Bundle Bundle
    {
        get
        {
            if (string.IsNullOrEmpty(bundleName))
                return null;
            return CosmeticCatalog.BundleNamed(bundleName);
        }
    }

    public string LabelShown { get; private set; }
    public string LinesShown { get; private set; }

    private bool IsMonster
    {
        get { return string.IsNullOrEmpty(bundleName) && !string.IsNullOrEmpty(monsterName); }
    }

    private void OnEnable()
    {
        if (screen == null)
            return;
        fullSize = screen.transform.localScale;
        if (buyKey != null)
        {
            if (IsMonster)
                buyKey.Pressed += PressMonster;
            else
                buyKey.Pressed += OnPress;
        }
        shown = null;
        title = titleFont != null ? new ScreenFont(titleFont.text) : null;
        text = textFont != null ? new ScreenFont(textFont.text) : null;
        if (IsMonster)
            ShowMonster();
        else
            Show();
    }

    private void OnDisable()
    {
        if (buyKey != null)
        {
            buyKey.Pressed -= OnPress;
            buyKey.Pressed -= PressMonster;
        }
        if (screen != null)
        {
            if ((fullSize - Vector3.zero).sqrMagnitude >= 9.9999994e-11f)
            {
                screen.transform.localScale = fullSize;
                screen.enabled = true;
            }
        }
    }

    private void OnDestroy()
    {
        if (tex != null)
        {
            if (Application.isPlaying)
                Destroy(tex);
            else
                DestroyImmediate(tex);
        }
    }

    private void Update()
    {
        if (!Application.isPlaying)
            return;
        if (screen == null)
            return;
        Camera cam = Camera.main;
        bool isNear;
        if (cam != null)
            isNear = (cam.transform.position - transform.position).sqrMagnitude < reach * reach;
        else
            isNear = false;

        float t;
        bool animate;
        if (near == isNear)
        {
            t = popT;
            animate = t < 1f;
        }
        else
        {
            t = 0f;
            near = isNear;
            popT = 0f;
            animate = true;
        }
        if (animate)
        {
            float dt = Time.deltaTime;
            float s;
            if (!near)
            {
                float p = Mathf.Min(t + dt / ShutFor, 1f);
                s = 1f - p;
                popT = p;
            }
            else
            {
                float p = Mathf.Min(t + dt / OpenFor, 1f);
                popT = p;
                s = ElasticOut(p);
            }
            screen.transform.localScale = new Vector3(s * fullSize.x, s * fullSize.y, fullSize.z);
            screen.enabled = 0.01f < s;
        }
        if (IsMonster)
            ShowMonster();
        else
            Show();
    }

    private static float ElasticOut(float t)
    {
        float r = 0f;
        if (0f < t)
        {
            r = 1f;
            if (t < 1f)
            {
                float a = (t * 10f - 0.75f) * 3.1415927f;
                r = Mathf.Pow(2f, t * -10f) * Mathf.Sin((a + a) / 3f) + 1f;
            }
        }
        return r;
    }

    private void Show()
    {
        CosmeticCatalog.Bundle b = Bundle;
        string label;
        bool showKey;
        if (b == null)
        {
            label = "";
            LabelShown = "";
            showKey = false;
        }
        else
        {
            string price = GillaPurchases.PriceOf(b.sku);
            if (price == null)
            {
                if (Application.isPlaying && nextAsk <= Time.unscaledTime)
                {
                    nextAsk = Time.unscaledTime + AskEvery;
                    GillaPurchases.FetchPrices();
                }
            }
            bool owns = Coins.OwnsAll(b);
            bool checking;
            if (owns)
            {
                checking = false;
                label = "OWNED";
            }
            else if (Time.unscaledTime < checkingUntil || GillaPurchases.Arriving(b.sku))
            {
                // just paid, or bought and not on the account yet (the store's purchase, awaited)
                checking = true;
                label = "CHECKING";
            }
            else if (GillaPurchases.Busy)
            {
                checking = false;
                label = "PAYING";
            }
            else
            {
                checking = false;
                label = price != null ? price : "CLOSED";
            }
            LabelShown = label;
            showKey = owns && near;
            if (!checking && !owns && near)
                showKey = price != null && !GillaPurchases.Busy;
        }

        bool down = ShowKey(showKey);
        // What's drawn is the label and the key (compared as they are: building a text of them to compare
        // made garbage every frame). shown = null still asks for a redraw.
        if (shown != null && tex != null && shown == label && shownDown == down)
            return;
        shown = label;
        shownDown = down;
        Draw(b, label, down);
    }

    // The key's out only while it does something; returns whether it's held down.
    private bool ShowKey(bool showKey)
    {
        if (buyKey != null && Application.isPlaying)
        {
            if (showKey != buyKey.gameObject.activeSelf)
                buyKey.gameObject.SetActive(showKey);
        }
        if (buyKey != null && buyKey.gameObject.activeInHierarchy)
            return buyKey.IsDown;
        return false;
    }

    // ---------------------------------------------------------------- a monster's stand (BE THE MONSTER)

    private MonsterCatalog.Entry Monster
    {
        get
        {
            MonsterCatalog c = MonsterCatalog.Get();
            if (c == null || c.monsters == null || string.IsNullOrEmpty(monsterName))
                return null;
            for (int i = 0; i < c.monsters.Length; i++)
            {
                MonsterCatalog.Entry e = c.monsters[i];
                if (e != null && e.name == monsterName)
                    return e;
            }
            return null;
        }
    }

    private void ShowMonster()
    {
        string sku = MonsterChoice.SkuFor(monsterName);
        if (!string.IsNullOrEmpty(sku) && GillaPurchases.PriceOf(sku) == null)
        {
            if (Application.isPlaying && nextAsk <= Time.unscaledTime)
            {
                nextAsk = Time.unscaledTime + AskEvery;
                GillaPurchases.FetchPrices();
            }
        }
        string label = MonsterLabel();
        LabelShown = label;
        bool showKey = false;
        if (near && Monster != null && !MonsterChoice.ComingSoon(monsterName))
        {
            if (MonsterChoice.MayPlay(monsterName))
                showKey = true;
            else
                showKey = Time.unscaledTime >= checkingUntil && !GillaPurchases.Busy
                    && !string.IsNullOrEmpty(sku) && GillaPurchases.PriceOf(sku) != null;
        }
        bool down = ShowKey(showKey);
        string picked = MonsterChoice.Picked;
        if (shown != null && tex != null && shown == label && shownDown == down && shownPicked == picked)
            return;
        shown = label;
        shownDown = down;
        shownPicked = picked;
        DrawMonster(label, down);
    }

    private void PressMonster(PressKey key)
    {
        if (!IsMonster || Monster == null)
            return;
        string name = monsterName;
        int with = GillaToast.NearerHand(key != null ? key.transform.position : transform.position);
        MonsterCatalog.Entry e = Monster;
        string shownName = e != null && !string.IsNullOrEmpty(e.label) ? e.label : name.ToUpperInvariant();
        if (MonsterChoice.MayPlay(name))
        {
            MonsterChoice.Pick(name);
            GillaToast.Show(with, "PICKED", shownName + " - FOR BE THE MONSTER", false);
            Play(wearSound);
            shown = null;
            return;
        }
        if (MonsterChoice.ComingSoon(name) || GillaPurchases.Busy)
            return;
        string sku = MonsterChoice.SkuFor(name);
        if (string.IsNullOrEmpty(sku) || GillaPurchases.PriceOf(sku) == null)
        {
            Play(denySound);
            return;
        }
        GillaPurchases.Buy(sku, result =>
        {
            if (result == GillaPurchases.Result.Failed)
            {
                GillaToast.Show(with, "PURCHASE FAILED", "IT DID NOT GO THROUGH - TRY AGAIN", true);
                Play(denySound);
            }
            else if (result == GillaPurchases.Result.Bought)
            {
                checkingUntil = Time.unscaledTime + checkingFor;
                // Paid for here: it's yours on this headset now (the account's item follows, MonsterChoice.Adopt).
                MonsterChoice.EditorGiven(name);
                MonsterChoice.Pick(name);
                GillaToast.Show(with, "PURCHASED", shownName + " - FOR BE THE MONSTER", false);
                Play(buySound);
            }
            shown = null;
        });
    }

    private string MonsterLabel()
    {
        if (Monster == null)
            return "CLOSED";
        if (MonsterChoice.ComingSoon(monsterName))
            return "SOON";
        if (MonsterChoice.MayPlay(monsterName))
            return MonsterChoice.Picked == monsterName ? "PICKED" : "PLAY AS IT";
        string sku = MonsterChoice.SkuFor(monsterName);
        if (Time.unscaledTime < checkingUntil || GillaPurchases.Arriving(sku))
            return "CHECKING";
        if (GillaPurchases.Busy)
            return "PAYING";
        string price = string.IsNullOrEmpty(sku) ? null : GillaPurchases.PriceOf(sku);
        if (price != null)
            return price;
        int level = MonsterChoice.LevelFor(monsterName);
        if (level > 0)
        {
            // Made once per level, not every frame.
            if (levelLabel == null || levelLabelOf != level)
            {
                levelLabel = "LEVEL " + level.ToString();
                levelLabelOf = level;
            }
            return levelLabel;
        }
        return "CLOSED";
    }

    private void DrawMonster(string label, bool down)
    {
        Begin();
        MonsterCatalog.Entry e = Monster;
        string name = e == null ? "CLOSED" : (string.IsNullOrEmpty(e.label) ? e.name.ToUpperInvariant() : e.label);
        Heading(name);
        if (e == null)
        {
            Line(text, 128, 86, "A NEW MONSTER IS ON ITS WAY", new ScreenFont.Style { scale = 1, colours = GillaBoardLook.Dim });
            LinesShown = "";
            End();
            return;
        }
        Line(text, 128, 40, "BE THE MONSTER:", new ScreenFont.Style { scale = 1, colours = GillaBoardLook.Dim });
        List<string> lines = new List<string>();
        foreach (string a in MonsterChoice.AbilitiesOf(monsterName))
        {
            if (!string.IsNullOrEmpty(a))
                lines.Add(a.ToUpperInvariant());
        }
        if (lines.Count == 0)
            lines.Add("PLAY AS " + name);
        int level = MonsterChoice.LevelFor(monsterName);
        if (level > 0 && !MonsterChoice.MayPlay(monsterName))
            lines.Add("OR REACH LEVEL " + level.ToString());
        int step = lines.Count < 7 ? 12 : 11;
        int y = 54;
        foreach (string l in lines)
        {
            if (y < 126)
            {
                Line(text, 128, y, l, new ScreenFont.Style { scale = 1, colours = GillaBoardLook.White });
                y += step;
            }
        }
        LinesShown = string.Join(" | ", lines);
        Key(label, down);
        End();
    }

    // ---------------------------------------------------------------- buying a bundle

    private void OnPress(PressKey key)
    {
        CosmeticCatalog.Bundle b = Bundle;
        if (b == null)
            return;
        // out of its season: worn by whoever has it, sold to no one
        if (!CosmeticCatalog.SoldNow(b) && !Coins.OwnsAll(b))
            return;
        if (Coins.OwnsAll(b))
        {
            foreach (byte id in CosmeticCatalog.IdsOf(b))
                Cosmetics.Wear(id);
            Play(wearSound);
            return;
        }
        if (GillaPurchases.Busy)
            return;
        if (GillaPurchases.PriceOf(b.sku) == null)
            return;
        int with = GillaToast.NearerHand(key.transform.position);
        GillaPurchases.Buy(b.sku, result =>
        {
            if (result == GillaPurchases.Result.Failed)
            {
                GillaToast.Show(with, "PURCHASE FAILED", "IT DID NOT GO THROUGH - TRY AGAIN", true);
                Play(denySound);
            }
            else if (result == GillaPurchases.Result.Bought)
            {
                checkingUntil = Time.unscaledTime + checkingFor;
                GillaToast.Show(with, "PURCHASED", b.label + " - " + b.coins.ToString("N0") + " COINS ADDED", false);
                Play(buySound);
            }
            else
            {
                Play(null);
            }
        });
    }

    private void Play(AudioClip clip)
    {
        if (clip != null)
            Sfx.Play(new AudioClip[] { clip }, transform.position + Vector3.up * 0.3f, 0.8f, 1f, 1f);
    }

    // ---------------------------------------------------------------- drawing

    // A fresh screen: the board's black and its frame.
    private void Begin()
    {
        if (tex == null)
        {
            tex = new Texture2D(W, H, (TextureFormat)4, true);
            tex.filterMode = FilterMode.Point;
            tex.wrapMode = TextureWrapMode.Clamp;
            tex.hideFlags = (HideFlags)0x34;
            tex.name = "GillaBundleStand";
            px = new Color32[W * H];
        }
        GillaBoardLook.Clear(px, W, H);
        GillaBoardLook.Frame(px, W, H, 3);
    }

    private void Heading(string name)
    {
        int ty = 11;
        int tscale;
        if (title == null)
        {
            tscale = 2;
        }
        else
        {
            int w = title.Measure(name, 2);
            tscale = w < 229 ? 2 : 1;
            ty = w > 228 ? 15 : 11;
        }
        Line(title, 128, ty, name, new ScreenFont.Style { scale = tscale, colours = GillaBoardLook.White });
        GillaBoardLook.Rule(px, W, H, 10, 245, 33);
    }

    // The button, drawn where the key sits over the screen.
    private void Key(string label, bool down)
    {
        int bx = Button.x;
        int by = Button.y;
        int bw = Button.width;
        int bh = Button.height;
        Color32 colour = down ? GillaBoardLook.Dots : GillaBoardLook.Solid;
        PixelFont.Fill(px, W, H, bx + 3, by, bw - 6, bh, colour);
        PixelFont.Fill(px, W, H, bx, by + 3, bw, bh - 6, colour);
        PixelFont.Fill(px, W, H, bx + 1, by + 1, bw - 2, bh - 2, colour);
        int scale = 2;
        if (text != null && text.Measure(label, 2) > bw - 10)
            scale = 1;
        Line(text, bx + bw / 2, by + (scale == 2 ? 13 : 16), label, new ScreenFont.Style { scale = scale, colours = Ink });
    }

    // Onto the screen.
    private void End()
    {
        tex.SetPixels32(px);
        tex.Apply(true);
        if (screen == null)
            return;
        if (block == null)
            block = new MaterialPropertyBlock();
        screen.GetPropertyBlock(block);
        block.SetTexture(BaseMap, tex);
        screen.SetPropertyBlock(block);
    }

    private void Draw(CosmeticCatalog.Bundle b, string label, bool down)
    {
        Begin();
        string name;
        if (b == null)
            name = "CLOSED";
        else
            name = string.IsNullOrEmpty(b.label) ? b.name : b.label;
        Heading(name);

        if (b == null)
        {
            Line(text, 128, 86, "A NEW BUNDLE IS ON ITS WAY", new ScreenFont.Style { scale = 1, colours = GillaBoardLook.Dim });
        }
        else
        {
            Line(text, 128, 40, "Includes:", new ScreenFont.Style { scale = 1, colours = GillaBoardLook.Dim });
            List<string> lines = new List<string>();
            foreach (byte id in CosmeticCatalog.IdsOf(b))
            {
                CosmeticCatalog.Entry e = CosmeticCatalog.Of(id);
                if (e != null)
                    lines.Add(e.label);
            }
            if (0 < b.coins)
                lines.Add("+" + b.coins.ToString("N0") + " COINS");
            if (!string.IsNullOrEmpty(b.tag))
                lines.Add("ITS NAME TAG");
            if (b.xpBoost)
                lines.Add("1.5X XP FOR GOOD");
            if (b.dailyCoins >= 1)
                lines.Add(b.dailyCoins.ToString() + " COINS A DAY");
            int step = lines.Count < 7 ? 12 : 11;
            int y = 54;
            foreach (string l in lines)
            {
                if (y < 126)
                {
                    Line(text, 128, y, l, new ScreenFont.Style { scale = 1, colours = GillaBoardLook.White });
                    y += step;
                }
            }
            LinesShown = string.Join(" | ", lines);
            Key(label, down);
        }
        End();
    }

    private void Line(ScreenFont font, int x, int y, string line, ScreenFont.Style style)
    {
        if (!string.IsNullOrEmpty(line))
        {
            if (font == null)
            {
                int scale = style.scale;
                if (scale < 2)
                    scale = 1;
                int w = PixelFont.Measure(line, scale);
                PixelFont.Draw(px, W, H, x - w / 2, y, line, style.colours[0], scale);
            }
            else
            {
                font.DrawCentred(px, W, H, x, y, line, style);
            }
        }
    }
}
