// ORIGINAL PROJECT ATTRIBUTION
// Project made by Tdiz (https://github.com/Tdiz-1). This notice must not be removed.
// Please preserve the original developer credits and attribution.
// This project contains substantial restoration, development,
// optimization, and implementation work by the credited developer.
// Future modifications and contributions should retain existing
// attribution and acknowledge the original work.

// Rebuilt from the decompiled build (IL2CPP ISIL of the newest build), method by method.
using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

[ExecuteAlways]
public class ShopStand : MonoBehaviour
{
    [Tooltip("Which stand this is (each its own stock).")]
    public int index;
    [Tooltip("The big main stand: it shows the pricier pick, bigger.")]
    public bool featured;
    [Tooltip("What it sells, by its catalog name: the season's pack (the LIMITED stands). Empty: the fortnight's stock.")]
    public string sells;
    [Tooltip("Or a whole bundle, by its name (the OG pack's, the VIP's, a tube's): its price, every piece of it worn when it's bought. One for real money shows what comes with it and COMING SOON, and has no orb, till that's set up.")]
    public string bundle;
    [Header("Parts (GillaSetup.Shop builds them)")]
    [Tooltip("The screen: a quad, its front -Z, scaled to the screen's size.")]
    public Renderer screen;
    [Tooltip("The orb you drag, and where its track starts and ends (in the screen's frame, unscaled: TrackFrame).")]
    public Transform orb;
    [Tooltip("The orb you drag, and where its track starts and ends (in the screen's frame, unscaled: TrackFrame).")]
    public Transform trackFrame;
    public Vector3 trackFrom;
    public Vector3 trackTo;
    [Tooltip("Where the hologram stands, and how big it is (m).")]
    public Transform display;
    public float displaySize = 0.32f;
    [Tooltip("How far it floats up and down (m).")]
    public float bob = 0.025f;
    public Material hologram;
    public TextAsset titleFont;
    public TextAsset textFont;
    public AudioClip tickSound;
    public AudioClip buySound;
    public AudioClip errorSound;
    public AudioClip coinSound;
    public AudioClip sparkleSound;
    public AudioClip grabSound;
    [Tooltip("A glow ring that spreads out when it's bought.")]
    public Renderer burst;
    private const int W = 256;
    private const int H = 128;
    private static readonly int BaseMap = Shader.PropertyToID("_BaseMap");
    private static readonly Color32 Black = new Color32(6, 6, 6, 255);
    private static readonly Color32 Line = GillaBoardLook.Solid;
    private static readonly Color32 Dim = new Color32(96, 96, 96, 255);
    private static readonly Color32 Bright = new Color32(255, 255, 255, 255);
    private static readonly Color32 Coin = new Color32(232, 232, 232, 255);
    private static readonly Color32 White = new Color32(255, 255, 255, 255);
    private static readonly Color32[] Plain = GillaBoardLook.Soft;
    private static readonly Color32[] Picked = GillaBoardLook.White;
    private static readonly Color32[] Warning = GillaBoardLook.Dim;
    private byte id;
    private GameObject item;
    private Texture2D tex;
    private Color32[] px;
    private ScreenFont title;
    private ScreenFont text;
    private MaterialPropertyBlock block;
    // The orb's hand (0 left, 1 right, 2 the mouse, -1 none), where it is on its track (0 to 1), and whether
    // it's at the end: all copied from the SlideOrb each frame, for the screen.
    private int hand = -1;
    private float along;
    private float message;
    private float burstT = -1f;
    private bool atEnd;
    private string messageText = "";
    private bool messageBad;
    private bool dirty = true;
    private SlideOrb slide;
    private int lastBalance = -1;
    private Vector3 displayRest = new Vector3(float.NaN, 0f, 0f);
    private static readonly DateTime StockFrom = new DateTime(2026, 11, 2);

    private CosmeticCatalog.Bundle Bundle
    {
        get
        {
            if (string.IsNullOrEmpty(bundle)) return null;
            return CosmeticCatalog.BundleNamed(bundle);
        }
    }

    private static int Fortnight
    {
        get { return (int)((DateTime.UtcNow - StockFrom).TotalDays / 14.0); }
    }

    public static DateTime NextStock
    {
        get { return StockFrom.AddDays((Fortnight + 1) * 14.0); }
    }

    private static Color32 C(byte r, byte g, byte b)
    {
        return new Color32(r, g, b, 255);
    }

    private void OnEnable()
    {
        if (screen == null) return;
        tex = new Texture2D(256, 128, TextureFormat.RGBA32, true);
        tex.filterMode = FilterMode.Point;
        tex.wrapMode = TextureWrapMode.Clamp;
        tex.name = "ShopStand";
        tex.hideFlags = HideFlags.DontSave;
        px = new Color32[32768];
        title = titleFont != null ? new ScreenFont(titleFont.text) : null;
        text = textFont != null ? new ScreenFont(textFont.text) : null;
        // A bundle stand shows the bundle (id 0); a LIMITED stand its one thing; the rest the fortnight's stock.
        if (Bundle != null) id = 0;
        else if (string.IsNullOrEmpty(sells)) id = Stock(index, featured);
        else id = CosmeticCatalog.IdOf(sells);
        if (orb != null)
        {
            // No orb for a real-money bundle (it's bought at its own stand).
            orb.gameObject.SetActive(Bundle == null || !Bundle.realMoney);
        }
        if (Application.isPlaying && orb != null && trackFrame != null && slide == null)
        {
            slide = SlideOrb.On(orb, trackFrame, trackFrom, trackTo, grabSound, tickSound);
            // Let go at its end: told the hand.
            slide.Dropped = Drop;
        }
        ShowItem();
        if (Application.isPlaying)
        {
            Coins.Changed += OnCoins;
        }
        Draw();
    }

    private void OnDisable()
    {
        if (Application.isPlaying)
        {
            Coins.Changed -= OnCoins;
            return;
        }
        if (item != null) DestroyImmediate(item);
        if (tex != null) DestroyImmediate(tex);
    }

    private void OnCoins()
    {
        dirty = true;
    }

    public static byte Stock(int index, bool featured)
    {
        List<byte> list = new List<byte>();
        for (int i = 1; i <= CosmeticCatalog.Count; i++)
        {
            if (CosmeticCatalog.Of(i).prefab != null && !CosmeticCatalog.OffSale(CosmeticCatalog.Of(i)))
                list.Add((byte)i);
        }
        if (list.Count == 0) return 0;
        System.Random rng = new System.Random(Fortnight * 7919 + 17);
        int best = 0;
        if (list.Count - 1 > 0)
        {
            for (int i = list.Count - 1; i >= 1; i--)
            {
                int j = rng.Next(i + 1);
                byte a = list[j];
                byte b = list[i];
                list[i] = a;
                list[j] = b;
            }
            if (list.Count > 1)
            {
                int top = 0;
                for (int i = 1; i < Mathf.Min(list.Count, 4); i++)
                {
                    int p = CosmeticCatalog.Of(list[i]).price;
                    if (p > CosmeticCatalog.Of(list[top]).price) top = i;
                }
                best = top;
            }
        }
        if (!featured)
        {
            list.RemoveAt(best);
            best = index % list.Count;
        }
        return list[best];
    }

    private void ShowItem()
    {
        if (item != null)
        {
            if (Application.isPlaying) Destroy(item);
            else DestroyImmediate(item);
        }
        CosmeticCatalog.Entry e = CosmeticCatalog.Of(id);
        if (e == null) return;
        if (e.prefab == null) return;
        if (display == null) return;
        item = CosmeticCatalog.Display(e);
        item.transform.SetParent(display, false);
        if (!Application.isPlaying)
        {
            foreach (Transform t in item.GetComponentsInChildren<Transform>(true))
                t.gameObject.hideFlags = HideFlags.DontSave;
        }
        item.transform.localPosition = Vector3.zero;
        item.transform.localRotation = Quaternion.identity;
        item.transform.localScale = Vector3.one;
        Renderer[] renderers = item.GetComponentsInChildren<Renderer>();
        if (renderers.Length == 0) return;
        bool stock = string.IsNullOrEmpty(sells);
        foreach (Renderer r in renderers)
        {
            if (stock)
            {
                Material[] mats = new Material[r.sharedMaterials.Length];
                for (int i = 0; i < mats.Length; i++) mats[i] = hologram;
                r.sharedMaterials = mats;
            }
            r.shadowCastingMode = ShadowCastingMode.Off;
        }
        Bounds bounds = renderers[0].bounds;
        for (int i = 0; i < renderers.Length; i++)
            bounds.Encapsulate(renderers[i].bounds);
        Vector3 center = display.InverseTransformPoint(bounds.center);
        Vector3 size = display.InverseTransformVector(bounds.size);
        float sz = displaySize;
        float biggest = Mathf.Max(new float[] { Mathf.Abs(size.x), Mathf.Abs(size.y), Mathf.Abs(size.z), 0.01f });
        float scale = sz / biggest;
        item.transform.localScale = Vector3.one * scale;
        float height = stock ? Mathf.Abs(size.y) * scale : displaySize;
        item.transform.localPosition = Vector3.up * (height * 0.5f) - center * scale;
        if (!stock) return;
        MaterialPropertyBlock mpb = new MaterialPropertyBlock();
        mpb.SetFloat("_Base", display.position.y);
        mpb.SetFloat("_Height", Mathf.Abs(size.y) * scale);
        foreach (Renderer r in renderers) r.SetPropertyBlock(mpb);
        CosmeticMotion motion = item.GetComponent<CosmeticMotion>();
        if (motion != null)
        {
            // a propeller on show turns by itself (CosmeticMotion.idleSpin: "the shop's stands give theirs
            // some"); the reconstruction looked for a field "spin" that CosmeticMotion doesn't have
            motion.idleSpin = 200f;
        }
    }

    private void Update()
    {
        if (!Application.isPlaying) return;
        float dt = Time.deltaTime;
        if (display != null)
        {
            display.Rotate(0f, dt * (featured ? 25f : 35f), 0f, Space.Self);
            if (float.IsNaN(displayRest.x))
            {
                displayRest = display.localPosition;
            }
            display.localPosition = displayRest + Vector3.up * (bob * Mathf.Sin(Time.time * 1.9f + index));
        }
        if (slide != null)
        {
            // The screen follows the orb: redrawn when it moves, changes hands, or reaches (or leaves) the end.
            float a = Mathf.Clamp01(slide.Along);
            if (Mathf.Abs(a - along) > 0.002f || slide.Hand != hand || slide.AtEnd != atEnd)
            {
                dirty = true;
            }
            along = a;
            hand = slide.Hand;
            atEnd = slide.AtEnd;
        }
        if (message > 0f)
        {
            message -= dt;
            if (message <= 0f) dirty = true;
        }
        if (Coins.Balance != lastBalance)
        {
            lastBalance = Coins.Balance;
            dirty = true;
        }
        if (burstT >= 0f) Burst(dt);
        if (dirty) Draw();
    }

    // The orb was let go at the end of its track (by that hand: 0 left, 1 right, 2 the mouse): buy it, for coins.
    private void Drop(int with)
    {
        CosmeticCatalog.Bundle b = Bundle;
        string what;
        int coins;
        if (b != null)
        {
            if (Coins.OwnsAll(b))
            {
                messageText = "ALREADY YOURS";
                messageBad = false;
                dirty = true;
                message = 2f;
                WearAll(b);
                if (slide != null) slide.Pop();
                return;
            }
            coins = Coins.PriceOf(b);
            if (!Coins.Buy(b))
            {
                messageText = "NOT ENOUGH COINS";
                messageBad = true;
                dirty = true;
                message = 2f;
                NotEnough(with, coins);
                return;
            }
            WearAll(b);
            if (slide != null) slide.Pop();
            messageText = "YOURS!";
            messageBad = false;
            dirty = true;
            what = b.label;
            message = 2f;
        }
        else
        {
            CosmeticCatalog.Entry e = CosmeticCatalog.Of(id);
            if (e == null) return;
            if (Coins.Owns(id))
            {
                messageText = "ALREADY YOURS";
                messageBad = false;
                dirty = true;
                message = 2f;
                Cosmetics.Wear(id);
                if (slide != null) slide.Pop();
                return;
            }
            if (!Coins.Buy(new byte[] { id }, -1))
            {
                messageText = "NOT ENOUGH COINS";
                messageBad = true;
                dirty = true;
                message = 2f;
                NotEnough(with, e.price);
                return;
            }
            Cosmetics.Wear(id);
            if (slide != null) slide.Pop();
            messageText = "YOURS!";
            messageBad = false;
            dirty = true;
            what = e.label;
            coins = e.price;
            message = 2f;
        }
        GillaToast.Bought(with, what, coins);
        Play(buySound, 0.9f);
        Play(coinSound, 0.7f);
        Play(sparkleSound, 0.5f);
        burstT = 0f;
    }

    // The build's shared "short of coins" tail of Drop: the toast, the error sound, and the orb shakes.
    private void NotEnough(int with, int coins)
    {
        GillaToast.NotEnough(with, coins);
        Play(errorSound, 0.8f);
        if (slide != null) slide.Reject();
    }

    private static void WearAll(CosmeticCatalog.Bundle b)
    {
        foreach (byte i in CosmeticCatalog.IdsOf(b))
        {
            Cosmetics.Wear(i);
        }
    }

    private void Say(string s, bool bad)
    {
        messageText = s;
        messageBad = bad;
        message = 2f;
        dirty = true;
    }

    // The glow ring that spreads out (and fades) over 0.8 s once something's bought.
    private void Burst(float dt)
    {
        burstT += dt / 0.8f;
        if (burst != null)
        {
            float t = Mathf.Clamp01(burstT);
            burst.enabled = t < 1f;
            Transform tr = burst.transform;
            float inv = 1f - t;
            float grow = 1f - inv * inv;
            tr.localScale = Vector3.one * (grow * 1.9f + 0.3f);
            if (block == null) block = new MaterialPropertyBlock();
            block.SetColor("_BaseColor", new Color(inv * 1.8f, inv * 1.8f, inv * 1.8f, inv));
            burst.SetPropertyBlock(block);
        }
        if (burstT >= 1f) burstT = -1f;
    }

    private void Play(AudioClip clip, float volume)
    {
        if (clip == null) return;
        Sfx.Play(new AudioClip[] { clip }, orb.position, volume, 0.97f, 1.03f);
    }

    // The screen: its name (FEATURED over it on the big stand), its price or OWNED (a real-money bundle: the coins
    // that come with it and COMING SOON), the track with DROP HERE (LET GO at its end), GRAB ME, and any message.
    private void Draw()
    {
        dirty = false;
        int price = 0;
        GillaBoardLook.Clear(px, 256, 128);
        GillaBoardLook.Frame(px, 256, 128, 3);
        CosmeticCatalog.Entry e = CosmeticCatalog.Of(id);
        CosmeticCatalog.Bundle b = Bundle;
        bool real;
        string label = null;
        bool hasLabel = true;
        if (b != null)
        {
            real = b.realMoney;
            label = b.label;
        }
        else if (e != null)
        {
            real = false;
            label = e.label;
        }
        else
        {
            real = false;
            hasLabel = false;
        }
        if (hasLabel)
        {
            if (label == null)
            {
                if (real)
                {
                    Finish();
                    return;
                }
            }
            else
            {
                if (featured) Text(text, 128, 6, "FEATURED", Picked, 1, true);
                int y = 10;
                ScreenFont font;
                int scale;
                if (title != null)
                {
                    int w = title.Measure(label, 2);
                    scale = w < 245 ? 2 : 1;
                    y = w < 245 ? 10 : 15;
                    font = title;
                }
                else
                {
                    font = null;
                    scale = 2;
                }
                if (featured) y = 16;
                Text(font, 128, y, label, Plain, scale, true);
                bool owned;
                if (b != null)
                {
                    owned = Coins.OwnsAll(b);
                    price = Coins.PriceOf(b);
                    if (real)
                    {
                        if (b.coins >= 1 && !owned)
                        {
                            string s = "+" + b.coins.ToString("N0") + " COINS";
                            int x = text != null ? 128 - (text.Measure(s, 2) + 20) / 2 : 68;
                            CoinIcon(x, 44);
                            Text(text, x + 20, 42, s, GillaBoardLook.Gold, 2, false);
                        }
                        Text(text, 128, 82, owned ? "OWNED" : "COMING SOON", owned ? Picked : Plain, 2, true);
                        Finish();
                        return;
                    }
                }
                else
                {
                    owned = Coins.Owns(id);
                    price = e.price;
                }
                if (owned)
                {
                    Text(text, 128, 42, "OWNED", Picked, 2, true);
                }
                else
                {
                    string s = price.ToString("N0");
                    int w = text != null ? text.Measure(s, 2) + 20 : 56;
                    CoinIcon(128 - w / 2, 44);
                    Text(text, 148 - w / 2, 42, s, Coins.Balance < price ? Warning : GillaBoardLook.Gold, 2, false);
                }
            }
        }
        // The track: dots, filled up to the orb, and the ring at its end.
        int from = Track(trackFrom);
        int to = Track(trackTo);
        for (int x = from; x <= to; x += 4)
        {
            FillRect(new RectInt(x, 92, 2, 2), Dim);
        }
        int knob = Mathf.RoundToInt((to - from) * Mathf.Clamp01(along) + from);
        FillRect(new RectInt(from, 92, Mathf.Max(knob - from, 0), 2), Line);
        Circle(to, 93, atEnd ? 15 : 13, atEnd ? Bright : Line);
        if (atEnd) Circle(to, 93, 12, Bright);
        Text(text, to, 66, atEnd ? "LET" : "DROP", atEnd ? Picked : Plain, 1, true);
        Text(text, to, 109, atEnd ? "GO" : "HERE", atEnd ? Picked : Plain, 1, true);
        if (hand < 0 && along <= 0.01f)
        {
            Text(text, from + 4, 112, "GRAB ME", Plain, 1, true);
        }
        if (message > 0f)
        {
            FillRect(new RectInt(20, 60, 216, 18), Black);
            Outline(new RectInt(20, 60, 216, 18), messageBad ? Dim : Line);
            Text(text, 128, 65, messageText, messageBad ? Warning : Plain, 1, true);
        }
        Finish();
    }

    private void Finish()
    {
        tex.SetPixels32(px);
        tex.Apply(true);
        if (block == null) block = new MaterialPropertyBlock();
        MaterialPropertyBlock mpb = new MaterialPropertyBlock();
        screen.GetPropertyBlock(mpb);
        mpb.SetTexture(BaseMap, tex);
        screen.SetPropertyBlock(mpb);
    }

    // Where a point on the track (in trackFrame's space) is across the screen, in pixels (0 to 255).
    private int Track(Vector3 local)
    {
        Transform st = screen.transform;
        Vector3 p = st.InverseTransformPoint(trackFrame.TransformPoint(local));
        int x = Mathf.RoundToInt((p.x + 0.5f) * 256f);
        if (x >= 255) x = 255;
        return Mathf.Max(x, 0);
    }

    private void Text(ScreenFont font, int x, int y, string s, Color32[] colours, int scale, bool centred = false)
    {
        if (font == null || string.IsNullOrEmpty(s)) return;
        ScreenFont.Style style = new ScreenFont.Style();
        style.scale = scale;
        style.colours = colours;
        if (centred) font.DrawCentred(px, 256, 128, x, y, s, in style);
        else font.Draw(px, 256, 128, x, y, s, in style);
    }

    private void CoinIcon(int x, int y)
    {
        GillaBoardLook.Coin(px, 256, 128, x, y, 2);
    }

    private void Circle(int cx, int cy, int r, Color32 c)
    {
        for (int i = 0; i < 96; i++)
        {
            float a = (i * 3.1415927f + i * 3.1415927f) / 96f;
            int dx = Mathf.RoundToInt(Mathf.Cos(a) * r);
            int dy = Mathf.RoundToInt(Mathf.Sin(a) * r);
            Set(dx + cx, dy + cy, c);
        }
    }

    private void Set(int x, int y, Color32 c)
    {
        if (y > 127 || x > 255 || (y | x) < 0) return;
        px[x + (127 - y) * 256] = c;
    }

    private void FillRect(RectInt r, Color32 c)
    {
        for (int y = r.yMin; y < r.yMax; y++)
        {
            for (int x = r.xMin; x < r.xMax; x++)
            {
                Set(x, y, c);
            }
        }
    }

    private void Outline(RectInt r, Color32 c)
    {
        for (int x = r.xMin; x < r.xMax; x++)
        {
            Set(x, r.yMin, c);
            Set(x, r.yMax - 1, c);
        }
        for (int y = r.yMin; y < r.yMax; y++)
        {
            Set(r.xMin, y, c);
            Set(r.xMax - 1, y, c);
        }
    }
}
