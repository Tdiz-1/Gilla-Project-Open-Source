// ORIGINAL PROJECT ATTRIBUTION
// Project made by Tdiz (https://github.com/Tdiz-1). This notice must not be removed.
// Please preserve the original developer credits and attribution.
// This project contains substantial restoration, development,
// optimization, and implementation work by the credited developer.
// Future modifications and contributions should retain existing
// attribution and acknowledge the original work.

// Rebuilt from the decompiled build (ISIL of the shipped GillaBundleStand).
// A shop stand with a pop-up 256x192 board: a bundle (by its catalog name) or, with monsterName set, a monster
// for BE THE MONSTER. It opens (elastic) when you come near, lists what's in it, and its key buys it through
// GillaPurchases.PackBatch (bundles and monsters are paid in PlayFab coins there; GillaPurchases decides).
// A bundle you have all of wears it instead.
using System;
using System.Collections.Generic;
using UnityEngine;

[ExecuteAlways]
public class GillaBundleStand : MonoBehaviour
{
    [Tooltip("The bundle, by its catalog name. Empty: a stand waiting for one.")]
    public string bundleName;
    [Tooltip("A monster for BE THE MONSTER, by its name in the monster catalog (MonsterChoice). Set: the stand is the monster's.")]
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
    [Tooltip("How long (s) after paying it says CHECKING, while the purchase arrives.")]
    public float checkingFor = 20f;

    public const int W = 256;
    public const int H = 192;
    public static readonly RectInt Button = new RectInt(52, 138, 152, 40);
    private const float AskEvery = 60f;
    private const float OpenFor = 0.55f;
    private const float ShutFor = 0.14f;
    // The coins a monster is said to come with when it's bought.
    // RECOVERY: unsure — the build has 2500 as a constant in the text; the coins themselves come from the server.
    private const int MonsterCoins = 2500;
    private static readonly int BaseMap = Shader.PropertyToID("_BaseMap");
    private static readonly Color32[] Ink = new Color32[] { new Color32(6, 6, 6, 255), new Color32(6, 6, 6, 255) };

    private Texture2D tex;
    private Color32[] px;
    private MaterialPropertyBlock block;
    private ScreenFont title;
    private ScreenFont text;
    private string shown;
    private bool shownDown;
    private int shownLevel;
    private float nextAsk;
    private float checkingUntil;
    private float popT = 1f;
    private bool near;
    private Vector3 fullSize;

    private CosmeticCatalog.Bundle Bundle
    {
        get
        {
            if (string.IsNullOrEmpty(bundleName)) return null;
            return CosmeticCatalog.BundleNamed(bundleName);
        }
    }

    public string LabelShown { get; private set; }
    public string LinesShown { get; private set; }

    private void OnEnable()
    {
        if (screen == null) return;
        fullSize = screen.transform.localScale;
        if (buyKey != null) buyKey.Pressed += OnPress;
        shown = null;
        if (titleFont != null) title = new ScreenFont(titleFont.text);
        if (textFont != null) text = new ScreenFont(textFont.text);
        Show();
    }

    private void OnDisable()
    {
        if (buyKey != null) buyKey.Pressed -= OnPress;
        if (screen == null) return;
        if ((fullSize - Vector3.zero).sqrMagnitude < 1e-10f) return;
        screen.transform.localScale = fullSize;
        screen.enabled = true;
    }

    private void OnDestroy()
    {
        if (tex == null) return;
        if (Application.isPlaying) Destroy(tex);
        else DestroyImmediate(tex);
    }

    private void Update()
    {
        if (!Application.isPlaying) return;
        if (screen == null) return;
        Camera cam = Camera.main;
        bool isNear = false;
        if (cam != null) isNear = (cam.transform.position - transform.position).sqrMagnitude < reach * reach;
        bool animate;
        if (near != isNear)
        {
            near = isNear;
            popT = 0f;
            animate = true;
        }
        else
        {
            animate = popT < 1f;
        }
        if (animate)
        {
            float dt = Time.deltaTime;
            float s;
            if (near)
            {
                popT = Mathf.Min(popT + dt / OpenFor, 1f);
                s = ElasticOut(popT);
            }
            else
            {
                popT = Mathf.Min(popT + dt / ShutFor, 1f);
                s = 1f - popT;
            }
            screen.transform.localScale = new Vector3(s * fullSize.x, s * fullSize.y, fullSize.z);
            screen.enabled = s > 0.01f;
        }
        Show();
    }

    private static float ElasticOut(float t)
    {
        if (t <= 0f) return 0f;
        if (t >= 1f) return 1f;
        float a = (t * 10f - 0.75f) * Mathf.PI;
        return Mathf.Pow(2f, -10f * t) * Mathf.Sin((a + a) / 3f) + 1f;
    }

    // ---------------------------------------------------------------- a bundle's stand

    private void Show()
    {
        if (!string.IsNullOrEmpty(monsterName))
        {
            ShowMonster();
            return;
        }
        CosmeticCatalog.Bundle b = Bundle;
        string label;
        bool showKey = false;
        if (b == null)
        {
            label = "";
            LabelShown = label;
        }
        else
        {
            string price = GillaPurchases.MergeStage(b.sku);
            bool owns = Coins.TurnCurve(b);
            bool checking = false;
            if (owns)
            {
                label = "OWNED";
            }
            else if (Time.unscaledTime < checkingUntil || GillaPurchases.AlignTempoPath(b.sku))
            {
                // just paid, or paid and not on the account yet
                checking = true;
                label = "CHECKING";
            }
            else if (GillaPurchases.LineWrist)
            {
                label = "PAYING";
            }
            else
            {
                label = price ?? "SOON";
            }
            LabelShown = label;
            if (owns || checking) showKey = owns && near;
            else if (near) showKey = price != null && !GillaPurchases.LineWrist;
        }
        bool down = ShowKey(showKey);
        if (shown != null && shown == label && shownDown == down && tex != null) return;
        shown = label;
        shownDown = down;
        Draw(b, label, down);
    }

    // The key's out only while it does something; returns whether it's held down.
    private bool ShowKey(bool showKey)
    {
        if (buyKey != null && Application.isPlaying && buyKey.gameObject.activeSelf != showKey)
        {
            buyKey.gameObject.SetActive(showKey);
        }
        return buyKey != null && buyKey.gameObject.activeInHierarchy && buyKey.IsDown;
    }

    private void OnPress(PressKey key)
    {
        if (!string.IsNullOrEmpty(monsterName))
        {
            PressMonster(key);
            return;
        }
        CosmeticCatalog.Bundle b = Bundle;
        if (b == null) return;
        if (Coins.TurnCurve(b))
        {
            // all yours: wear it
            foreach (byte id in CosmeticCatalog.IdsOf(b)) Cosmetics.Wear(id);
            Play(wearSound);
            return;
        }
        if (GillaPurchases.LineWrist) return;
        if (GillaPurchases.MergeStage(b.sku) == null) return;
        int with = GillaToast.NearerHand(key != null ? key.transform.position : transform.position);
        List<string> had = new List<string>();
        int back = Coins.FadeEcho(b, had); // what you already own of it comes back as half its price
        GillaPurchases.PackBatch(b.sku, result =>
        {
            if (result == GillaPurchases.Result.Bought || result == GillaPurchases.Result.AlreadyPaid)
            {
                if (this != null) checkingUntil = Time.unscaledTime + checkingFor;
            }
            if (result == GillaPurchases.Result.AlreadyPaid)
            {
                GillaToast.Show(with, "ALREADY PAID", b.label + " IS ON ITS WAY - CHECKING WITH META", false);
            }
            else if (result == GillaPurchases.Result.Failed)
            {
                GillaToast.Show(with, "PURCHASE FAILED", "IT DID NOT GO THROUGH - TRY AGAIN", true);
                if (this != null) Play(denySound);
            }
            else if (result == GillaPurchases.Result.Bought)
            {
                string refunded = had.Count > 0 ? " - " + string.Join(", ", had) + " OWNED - HALF REFUNDED" : "";
                GillaToast.Show(with, "PURCHASED", b.label + " - " + (b.coins + back).ToString("N0") + " COINS ADDED" + refunded, false);
                if (this != null) Play(buySound);
            }
        });
    }

    private void Draw(CosmeticCatalog.Bundle b, string label, bool down)
    {
        Begin();
        string name = b == null ? "COMING SOON" : (string.IsNullOrEmpty(b.label) ? b.name : b.label);
        Heading(name, true);
        if (b == null)
        {
            Line(text, 128, 86, "A NEW BUNDLE IS ON ITS WAY", Style(GillaBoardLook.Dim, 1));
            LinesShown = "";
            End();
            return;
        }
        Line(text, 128, 40, "INCLUDES:", Style(GillaBoardLook.Dim, 1));
        List<string> lines = new List<string>();
        List<string> had = new List<string>();
        int back = Coins.FadeEcho(b, had);
        foreach (byte id in CosmeticCatalog.IdsOf(b))
        {
            CosmeticCatalog.Entry e = CosmeticCatalog.Of(id);
            if (e == null) continue;
            lines.Add(had.Contains(e.label) ? e.label + " - OWNED" : e.label);
        }
        if (b.coins >= 1) lines.Add("+" + b.coins.ToString("N0") + " COINS");
        if (back >= 1) lines.Add("+" + back.ToString("N0") + " COINS BACK");
        if (!string.IsNullOrEmpty(b.tag)) lines.Add("NAME TAG");
        if (b.xpBoost) lines.Add("1.5X XP FOREVER");
        if (b.dailyCoins >= 1) lines.Add(b.dailyCoins.ToString() + " COINS A DAY");
        int step = lines.Count > 6 ? 11 : 12;
        int y = 54;
        foreach (string l in lines)
        {
            if (y > 125) break;
            Line(text, 128, y, l, Style(l != null && l.Contains("COINS") ? GillaBoardLook.Gold : GillaBoardLook.White, 1));
            y += step;
        }
        LinesShown = string.Join(" | ", lines);
        Key(label, down);
        End();
    }

    // ---------------------------------------------------------------- a monster's stand (BE THE MONSTER)

    private void ShowMonster()
    {
        if (MonsterChoice.ComingSoon(monsterName))
        {
            LabelShown = "COMING SOON";
            if (buyKey != null && Application.isPlaying && buyKey.gameObject.activeSelf) buyKey.gameObject.SetActive(false);
            if (shown == "soon" && tex != null) return;
            shown = "soon";
            DrawMonster("", false);
            return;
        }
        string sku = MonsterChoice.SkuFor(monsterName);
        string price = GillaPurchases.MergeStage(sku);
        bool mayPlay = MonsterChoice.MayPlay(monsterName);
        bool checking = false;
        string label;
        if (mayPlay)
        {
            label = MonsterChoice.Picked == monsterName ? "PICKED" : "PLAY AS";
        }
        else if (Time.unscaledTime < checkingUntil || GillaPurchases.AlignTempoPath(sku))
        {
            checking = true;
            label = "CHECKING";
        }
        else if (GillaPurchases.LineWrist)
        {
            label = "PAYING";
        }
        else
        {
            label = price ?? "SOON";
        }
        LabelShown = label;
        bool showKey = false;
        if (mayPlay || checking) showKey = mayPlay && near;
        else if (near) showKey = price != null && !GillaPurchases.LineWrist;
        bool down = ShowKey(showKey);
        int level = GillaLevel.Level;
        if (shown != null && shown == label && shownDown == down && shownLevel == level && tex != null) return;
        shown = label;
        shownDown = down;
        shownLevel = level;
        DrawMonster(label, down);
    }

    private void PressMonster(PressKey key)
    {
        string name = MonsterLabel();
        if (MonsterChoice.ComingSoon(monsterName)) return;
        int with = GillaToast.NearerHand(key != null ? key.transform.position : transform.position);
        if (MonsterChoice.MayPlay(monsterName))
        {
            MonsterChoice.Pick(monsterName);
            GillaToast.Show(with, name + " PICKED", "PLAY AS IT IN BE THE MONSTER", false);
            Play(wearSound);
            return;
        }
        string sku = MonsterChoice.SkuFor(monsterName);
        if (GillaPurchases.LineWrist) return;
        if (GillaPurchases.MergeStage(sku) == null) return;
        GillaPurchases.PackBatch(sku, result =>
        {
            if (result == GillaPurchases.Result.Bought || result == GillaPurchases.Result.AlreadyPaid)
            {
                if (this != null) checkingUntil = Time.unscaledTime + checkingFor;
            }
            if (result == GillaPurchases.Result.AlreadyPaid)
            {
                GillaToast.Show(with, "ALREADY PAID", name + " IS ON ITS WAY - CHECKING WITH META", false);
            }
            else if (result == GillaPurchases.Result.Failed)
            {
                GillaToast.Show(with, "PURCHASE FAILED", "IT DID NOT GO THROUGH - TRY AGAIN", true);
                if (this != null) Play(denySound);
            }
            else if (result == GillaPurchases.Result.Bought)
            {
                GillaToast.Show(with, "PURCHASED", name + " - " + MonsterCoins.ToString("N0") + " COINS ADDED", false);
                if (this != null) Play(buySound);
            }
        });
    }

    // The monster's name as shown.
    private string MonsterLabel()
    {
        MonsterCatalog.Entry e = MonsterCatalog.Of(MonsterChoice.NumberOf(monsterName));
        if (e != null && !string.IsNullOrEmpty(e.label)) return e.label;
        return monsterName != null ? monsterName.ToUpperInvariant() : "";
    }

    private void DrawMonster(string label, bool down)
    {
        Begin();
        Heading(MonsterLabel(), false);
        Line(text, 128, 40, "PLAYABLE MONSTER:", Style(GillaBoardLook.Dim, 1));
        List<string> lines = new List<string>();
        lines.Add("IN BE THE MONSTER");
        string[] abilities = MonsterChoice.AbilitiesOf(monsterName);
        if (abilities != null) lines.AddRange(abilities);
        bool soon = MonsterChoice.ComingSoon(monsterName);
        if (!soon)
        {
            lines.Add("+" + MonsterCoins.ToString("N0") + " COINS");
            int at = MonsterChoice.LevelFor(monsterName);
            if (at >= 1)
            {
                if (GillaLevel.Level >= at)
                {
                    lines.Add("YOURS AT LEVEL " + at.ToString());
                }
                else
                {
                    lines.Add("FREE AT LEVEL " + at.ToString());
                    lines.Add("YOU'RE LEVEL " + GillaLevel.Level.ToString());
                }
            }
        }
        int step = lines.Count <= 5 ? 13 : 12;
        int y = 52;
        foreach (string l in lines)
        {
            if (y > 127) break;
            if (string.IsNullOrEmpty(l)) continue;
            Color32[] colours;
            if (l.StartsWith("FREE")) colours = GillaBoardLook.Red;
            else if (l.Contains("COINS") || l.StartsWith("YOURS")) colours = GillaBoardLook.Gold;
            else if (l.StartsWith("YOU'RE")) colours = GillaBoardLook.Dim;
            else colours = GillaBoardLook.White;
            Line(text, 128, y, l, Style(colours, 1));
            y += step;
        }
        if (soon)
        {
            // RECOVERY: unsure — the build draws COMING SOON where the key would be and (as far as can be read) no key
            Line(text, 128, Button.y + 13, "COMING SOON", Style(GillaBoardLook.Dim, 2));
            LinesShown = string.Join(" | ", lines) + " | COMING SOON";
        }
        else
        {
            LinesShown = string.Join(" | ", lines);
            Key(label, down);
        }
        End();
    }

    // ---------------------------------------------------------------- sound and drawing

    private void Play(AudioClip clip)
    {
        if (clip == null) return;
        Sfx.Play(new AudioClip[] { clip }, transform.position + Vector3.up * 0.3f, 0.8f, 1f, 1f);
    }

    private static ScreenFont.Style Style(Color32[] colours, int scale)
    {
        return new ScreenFont.Style { scale = scale, colours = colours };
    }

    // A fresh screen: the board's black and its frame.
    private void Begin()
    {
        if (tex == null)
        {
            tex = new Texture2D(W, H, TextureFormat.RGBA32, true);
            tex.filterMode = FilterMode.Point;
            tex.wrapMode = TextureWrapMode.Clamp;
            tex.hideFlags = HideFlags.DontSave;
            tex.name = "GillaBundleStand";
            px = new Color32[W * H];
        }
        GillaBoardLook.Clear(px, W, H);
        GillaBoardLook.Frame(px, W, H, 3);
    }

    // The title, smaller when it's too wide, and the rule under it.
    private void Heading(string name, bool dropWhenSmall)
    {
        int scale = 2;
        int y = 11;
        if (title != null && title.Measure(name, 2) >= 229)
        {
            scale = 1;
            if (dropWhenSmall) y = 15;
        }
        Line(title, 128, y, name, Style(GillaBoardLook.White, scale));
        GillaBoardLook.Rule(px, W, H, 10, 245, 33);
    }

    // The button, drawn where the key sits over the screen.
    private void Key(string label, bool down)
    {
        RectInt b = Button;
        Color32 colour = down ? GillaBoardLook.Dots : GillaBoardLook.Solid;
        PixelFont.Fill(px, W, H, b.x + 3, b.y, b.width - 6, b.height, colour);
        PixelFont.Fill(px, W, H, b.x, b.y + 3, b.width, b.height - 6, colour);
        PixelFont.Fill(px, W, H, b.x + 1, b.y + 1, b.width - 2, b.height - 2, colour);
        Line(text, b.x + b.width / 2, b.y + 13, label, Style(Ink, 2));
    }

    // Onto the screen.
    private void End()
    {
        tex.SetPixels32(px);
        tex.Apply(true);
        if (screen == null) return;
        if (block == null) block = new MaterialPropertyBlock();
        screen.GetPropertyBlock(block);
        block.SetTexture(BaseMap, tex);
        screen.SetPropertyBlock(block);
    }

    private void Line(ScreenFont font, int x, int y, string line, ScreenFont.Style style)
    {
        if (string.IsNullOrEmpty(line)) return;
        if (font != null)
        {
            font.DrawCentred(px, W, H, x, y, line, style);
            return;
        }
        int scale = style.scale <= 1 ? 1 : style.scale;
        int w = PixelFont.Measure(line, scale);
        PixelFont.Draw(px, W, H, x - (w + 1) / 2, y, line, style.colours[0], scale);
    }
}
