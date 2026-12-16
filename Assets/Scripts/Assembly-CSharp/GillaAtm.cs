// ORIGINAL PROJECT ATTRIBUTION
// Please preserve the original developer credits and attribution.
// This project contains substantial restoration, development,
// optimization, and implementation work by the credited developer.
// Future modifications and contributions should retain existing
// attribution and acknowledge the original work.

// Reconstructed for the restored project from the shipped build's metadata (no method bodies survived).
// The shop's ATM (GillaSetup.Atm builds it): coin packs for real money, one row each on its screen with
// an orb on a track. Grab a row's orb and slide it all the way along to buy that pack: the store's
// checkout (GillaPurchases.Buy) does the rest, and the coins come from the server (Coins changes, and
// it rings them up). Nothing's given here: a pack that wasn't bought gives nothing.
// With the PlayFab economy on (GillaEconomy.Active) coins aren't sold for real money: every pack shows
// NOT FOR SALE, greyed, its orb can't be taken, and nothing is ever bought or given.
// The orbs are SlideOrbs (as the build's ATM has them: slides): dragged, ticking, springing back by
// themselves; let go at the end, that pack's bought.
using System;
using GorillaLocomotion;
using UnityEngine;
using UnityEngine.XR;

public class GillaAtm : MonoBehaviour
{
    [Serializable]
    public struct Pack
    {
        public string sku;
        public int coins;
        public string usd;
    }

    // The packs, top to bottom. (The build's SKUs didn't survive: these must match the store's.)
    public static readonly Pack[] Packs = new Pack[]
    {
        new Pack { sku = "gilla_coins_1000", coins = 1000, usd = "$0.99" },
        new Pack { sku = "gilla_coins_2500", coins = 2500, usd = "$1.99" },
        new Pack { sku = "gilla_coins_6000", coins = 6000, usd = "$4.99" },
        new Pack { sku = "gilla_coins_13000", coins = 13000, usd = "$9.99" },
    };

    [Header("Parts (GillaSetup.Atm builds them)")]
    [Tooltip("The screen: a quad, its front -Z, scaled to the screen's size.")]
    public Renderer screen;
    [Tooltip("Each pack's orb, top to bottom, and where its track starts and ends (in the track frame: the screen's, unscaled).")]
    public Transform[] orbs = new Transform[0];
    public Transform trackFrame;
    public Vector3[] trackFrom = new Vector3[0];
    public Vector3[] trackTo = new Vector3[0];
    public TextAsset titleFont;
    public TextAsset textFont;
    public AudioClip tickSound;
    public AudioClip buySound;
    public AudioClip errorSound;
    public AudioClip coinSound;
    public AudioClip sparkleSound;
    public AudioClip grabSound;

    private const int W = 160;
    private const int H = 192;
    private const float Reach = 0.08f;
    private const float AtTheEnd = 0.97f;
    private const float GoesBack = 2.5f;
    private static readonly int BaseMap = Shader.PropertyToID("_BaseMap");
    private static readonly int MainTex = Shader.PropertyToID("_MainTex");
    private static readonly Color32 Line = C(70, 60, 30);
    private static readonly Color32 Coin = C(255, 200, 60);
    private static readonly Color32 Black = C(6, 5, 2);
    private static readonly Color32 Bright = C(255, 236, 160);
    private static readonly Color32 Scan = C(12, 10, 4);
    private static readonly Color32[] Gold = { C(255, 240, 170), C(240, 180, 40) };
    private static readonly Color32[] DimGold = { C(150, 120, 50), C(110, 85, 30) };
    private static readonly Color32[] White = { C(255, 255, 250), C(215, 210, 190) };
    private static readonly Color32[] Red = { C(255, 170, 160), C(240, 70, 60) };

    private Texture2D tex;
    private Color32[] px;
    private MaterialPropertyBlock block;
    private ScreenFont title;
    private ScreenFont text;
    private float[] along = new float[0];
    private int[] held = new int[0];
    private bool[] atEnd = new bool[0];
    private float[] ticked = new float[0];
    private readonly bool[] gripWas = new bool[2];
    // This frame's grips and hands (kept, not made new every frame); both are filled in fully each frame.
    private readonly bool[] gripNow = new bool[2];
    private readonly Vector3[] handNow = new Vector3[2];
    private float message;
    private string messageText;
    private bool messageBad;
    private bool dirty = true;
    private int lastBalance = -1;
    private int paying = -1;
    private int balanceWhenPaid;
    private float paidAt = -100f;
    private string pricesShown;
    private float nextPrices;
    private SlideOrb[] slides = new SlideOrb[0];

    // Coin packs are for sale (not with the PlayFab economy: no real-money coins there).
    private static bool ForSale
    {
        get { return !GillaEconomy.Active; }
    }

    // Which pack a SKU is (-1: none of them).
    public static int PackOf(string sku)
    {
        if (string.IsNullOrEmpty(sku)) return -1;
        for (int i = 0; i < Packs.Length; i++)
        {
            if (Packs[i].sku == sku) return i;
        }
        return -1;
    }

    private static Color32 C(byte r, byte g, byte b)
    {
        return new Color32(r, g, b, 255);
    }

    private void OnEnable()
    {
        if (title == null && titleFont != null) title = new ScreenFont(titleFont.text);
        if (text == null && textFont != null) text = new ScreenFont(textFont.text);
        if (tex == null)
        {
            tex = new Texture2D(W, H, TextureFormat.RGBA32, false);
            tex.filterMode = FilterMode.Point;
            tex.wrapMode = TextureWrapMode.Clamp;
            tex.name = "GillaAtm";
            px = new Color32[W * H];
        }
        if (block == null) block = new MaterialPropertyBlock();
        int n = orbs != null ? orbs.Length : 0;
        along = new float[n];
        held = new int[n];
        atEnd = new bool[n];
        ticked = new float[n];
        for (int i = 0; i < n; i++) held[i] = -1;
        slides = new SlideOrb[n];
        if (Application.isPlaying && trackFrame != null)
        {
            for (int i = 0; i < n; i++)
            {
                if (orbs[i] == null || i >= trackFrom.Length || i >= trackTo.Length) continue;
                int with = i;
                slides[i] = SlideOrb.On(orbs[i], trackFrame, trackFrom[i], trackTo[i], grabSound, tickSound);
                if (slides[i] != null) slides[i].Dropped = (o, at) => Slid(with, o, at);
            }
        }
        lastBalance = Coins.Balance;
        Coins.Changed += OnCoins;
        GillaPurchases.FetchPrices();
        dirty = true;
        Draw();
    }

    private void OnDisable()
    {
        Coins.Changed -= OnCoins;
    }

    private void OnCoins()
    {
        int b = Coins.Balance;
        if (lastBalance >= 0 && b > lastBalance && b != int.MaxValue)
        {
            Play(coinSound, 0.8f);
            Play(sparkleSound, 0.55f);
            Say("+" + (b - lastBalance).ToString("N0") + " COINS", false, 3f);
        }
        lastBalance = b;
        dirty = true;
    }

    private void Update()
    {
        float dt = Time.deltaTime;
        if (dt <= 0f) return;
        if (Slides()) Follow();
        else Slide(dt);
        if (message > 0f)
        {
            message -= dt;
            if (message <= 0f)
            {
                messageText = null;
                dirty = true;
            }
        }
        if (paying >= 0 && !GillaPurchases.Busy && Time.time - paidAt > 30f)
        {
            paying = -1;
            dirty = true;
        }
        if (Time.time >= nextPrices)
        {
            nextPrices = Time.time + 2f;
            string p = "";
            for (int i = 0; i < Packs.Length; i++) p += PriceOf(i) + "|";
            if (p != pricesShown)
            {
                pricesShown = p;
                dirty = true;
            }
        }
        if (dirty) Draw();
    }

    private static string PriceOf(int i)
    {
        if (!ForSale) return "NOT FOR SALE";
        string p = GillaPurchases.PriceOf(Packs[i].sku);
        if (string.IsNullOrEmpty(p) || p.EndsWith("COINS", StringComparison.Ordinal)) return Packs[i].usd;
        return p;
    }

    // The orbs are SlideOrbs (made on waking).
    private bool Slides()
    {
        for (int i = 0; i < slides.Length; i++)
        {
            if (slides[i] != null && slides[i].isActiveAndEnabled) return true;
        }
        return false;
    }

    // The SlideOrbs' hands and places, for the screen; locked while coins aren't for sale.
    private void Follow()
    {
        for (int i = 0; i < slides.Length && i < along.Length; i++)
        {
            SlideOrb o = slides[i];
            if (o == null) continue;
            o.Locked = !ForSale || paying >= 0;
            if (held[i] != o.Hand)
            {
                held[i] = o.Hand;
                dirty = true;
            }
            if (Mathf.Abs(along[i] - o.Along) > 0.001f)
            {
                along[i] = o.Along;
                float step = Mathf.Floor(along[i] * 10f);
                if (step != ticked[i])
                {
                    ticked[i] = step;
                    dirty = true;
                }
            }
        }
    }

    // A pack's SlideOrb let go at `at`: at its end, that pack's checkout (it pops); refused, it shakes.
    private void Slid(int i, SlideOrb o, float at)
    {
        if (i >= 0 && i < along.Length) along[i] = at;
        dirty = true;
        if (o == null || !o.AtEnd) return;
        if (!ForSale || paying >= 0 || GillaPurchases.Busy)
        {
            Drop(i);
            o.Reject();
            return;
        }
        Drop(i);
        o.Pop();
    }

    // The orbs: gripped near, slid along their track; all the way along buys; let go, they go back.
    private void Slide(float dt)
    {
        if (orbs == null || trackFrame == null) return;
        Player gt = Player.Instance;
        bool[] grip = gripNow;
        Vector3[] hand = handNow;
        for (int h = 0; h < 2; h++)
        {
            Transform t = gt != null ? (h == 0 ? gt.leftHandFollower : gt.rightHandFollower) : null;
            hand[h] = t != null ? t.position : Vector3.positiveInfinity;
            grip[h] = t != null && Gripping(h == 0 ? XRNode.LeftHand : XRNode.RightHand);
        }
        for (int i = 0; i < orbs.Length; i++)
        {
            Transform orb = orbs[i];
            if (orb == null || i >= trackFrom.Length || i >= trackTo.Length) continue;
            Vector3 from = trackFrom[i];
            Vector3 to = trackTo[i];
            if (held[i] >= 0)
            {
                int h = held[i];
                if (!grip[h])
                {
                    held[i] = -1;
                    atEnd[i] = false;
                    dirty = true;
                }
                else
                {
                    Vector3 l = trackFrame.InverseTransformPoint(hand[h]);
                    Vector3 way = to - from;
                    float k = way.sqrMagnitude > 1e-8f ? Vector3.Dot(l - from, way) / way.sqrMagnitude : 0f;
                    along[i] = Mathf.Clamp01(k);
                    if (along[i] >= AtTheEnd && !atEnd[i])
                    {
                        atEnd[i] = true;
                        Buzz(h, 0.6f, 0.1f);
                        Drop(i);
                    }
                }
            }
            else
            {
                along[i] = Mathf.MoveTowards(along[i], 0f, dt * GoesBack);
                for (int h = 0; h < 2; h++)
                {
                    if (ForSale && grip[h] && !gripWas[h] && (orb.position - hand[h]).sqrMagnitude < Reach * Reach && !Holds(h))
                    {
                        held[i] = h;
                        Play(grabSound, 0.5f);
                        Buzz(h, 0.3f, 0.04f);
                        break;
                    }
                }
            }
            float step = Mathf.Floor(along[i] * 10f);
            if (step != ticked[i])
            {
                if (held[i] >= 0 && step > ticked[i]) Play(tickSound, 0.25f);
                ticked[i] = step;
                dirty = true;
            }
            orb.localPosition = Vector3.Lerp(from, to, along[i]);
        }
        gripWas[0] = grip[0];
        gripWas[1] = grip[1];
    }

    private bool Holds(int h)
    {
        for (int i = 0; i < held.Length; i++)
        {
            if (held[i] == h) return true;
        }
        return false;
    }

    private static bool Gripping(XRNode node)
    {
        InputDevice d = InputDevices.GetDeviceAtXRNode(node);
        if (!d.isValid) return false;
        float g;
        if (d.TryGetFeatureValue(CommonUsages.grip, out g) && g > 0.6f) return true;
        bool b;
        return d.TryGetFeatureValue(CommonUsages.gripButton, out b) && b;
    }

    private static void Buzz(int h, float strength, float seconds)
    {
        InputDevice d = InputDevices.GetDeviceAtXRNode(h == 0 ? XRNode.LeftHand : XRNode.RightHand);
        if (d.isValid) d.SendHapticImpulse(0, strength, seconds);
    }

    // A pack's orb went all the way: the store's checkout for it.
    private void Drop(int i)
    {
        if (i < 0 || i >= Packs.Length) return;
        if (!ForSale)
        {
            // the PlayFab economy's on: coins aren't sold for money here (nothing bought, nothing given)
            Say("NOT FOR SALE", true, 2.5f);
            Play(errorSound, 0.6f);
            return;
        }
        if (paying >= 0 || GillaPurchases.Busy)
        {
            Say("ONE AT A TIME", true, 2f);
            Play(errorSound, 0.7f);
            return;
        }
        Pack p = Packs[i];
        paying = i;
        balanceWhenPaid = Coins.Balance;
        paidAt = Time.time;
        Play(buySound, 0.7f);
        Say("CHECKING...", false, 30f);
        GillaPurchases.Buy(p.sku, result =>
        {
            if (this == null) return;
            paying = -1;
            switch (result)
            {
                case GillaPurchases.Result.Bought:
                    Say("THANK YOU!", false, 4f);
                    break;
                case GillaPurchases.Result.Cancelled:
                    Say("CANCELLED", true, 2.5f);
                    Play(errorSound, 0.5f);
                    break;
                default:
                    Say("THAT DIDN'T GO THROUGH", true, 3f);
                    Play(errorSound, 0.7f);
                    break;
            }
            dirty = true;
        });
    }

    private void Say(string s, bool bad, float lasts)
    {
        messageText = s;
        messageBad = bad;
        message = lasts;
        dirty = true;
    }

    private void Play(AudioClip clip, float volume)
    {
        if (clip == null) return;
        Vector3 at = screen != null ? screen.transform.position : transform.position;
        Sfx.Play(new AudioClip[] { clip }, at, volume, 0.97f, 1.03f);
    }

    public void Refresh()
    {
        dirty = true;
    }

    private void Draw()
    {
        dirty = false;
        if (px == null || tex == null) return;
        for (int y = 0; y < H; y++)
        {
            Color32 c = (y & 1) != 0 ? Scan : Black;
            for (int x = 0; x < W; x++) px[x + (H - 1 - y) * W] = c;
        }
        Outline(new RectInt(0, 0, W, H), Line);
        Text(title, W / 2, 6, "[ ATM ]", Gold, 1, true);
        string balance = Coins.Text;
        int bw = text != null ? text.Measure(balance, 2) : 40;
        int bx = (W - bw - 14) / 2;
        CoinIcon(bx, 24);
        Text(text, bx + 14, 22, balance, White, 2, false);
        Fill(new RectInt(6, 44, W - 12, 1), Line);
        if (messageText != null)
        {
            Text(text, W / 2, 48, Fit(messageText, W - 8), messageBad ? Red : Gold, 1, true);
        }
        else if (!ForSale)
        {
            Text(text, W / 2, 48, "COINS AREN'T SOLD HERE", DimGold, 1, true);
        }
        else
        {
            Text(text, W / 2, 48, "SLIDE AN ORB ALL THE WAY", DimGold, 1, true);
        }
        for (int i = 0; i < Packs.Length; i++) Row(i, RowTop(i));
        if (screen != null)
        {
            tex.SetPixels32(px);
            tex.Apply(false);
            screen.GetPropertyBlock(block);
            block.SetTexture(BaseMap, tex);
            block.SetTexture(MainTex, tex);
            screen.SetPropertyBlock(block);
        }
    }

    // A row's top, in pixels: just over its orb's track.
    private int RowTop(int i)
    {
        float y = i < trackFrom.Length ? trackFrom[i].y : 0.133f - 0.154f * i;
        float h = ScreenHeight();
        int mid = Mathf.RoundToInt((0.5f - y / h) * H);
        return mid - 16;
    }

    private float ScreenHeight()
    {
        if (screen == null) return 0.84f;
        float s = Mathf.Abs(screen.transform.lossyScale.y);
        return s > 1e-4f ? s : 0.84f;
    }

    private void Row(int i, int top)
    {
        Pack p = Packs[i];
        bool busy = paying == i;
        bool sale = ForSale;
        CoinIcon(8, top + 1);
        Text(text, 21, top, p.coins.ToString("N0"), busy ? White : (sale ? Gold : DimGold), 1, false);
        string price = PriceOf(i);
        int pw = text != null ? text.Measure(price, 1) : 24;
        Text(text, W - 8 - pw, top, price, sale ? White : DimGold, 1, false);
        int y = top + 16;
        int x0 = Column(i < trackFrom.Length ? trackFrom[i] : new Vector3(-0.273f, 0f, 0f), 18);
        int x1 = Column(i < trackTo.Length ? trackTo[i] : new Vector3(0.252f, 0f, 0f), W - 18);
        Fill(new RectInt(x0, y - 1, Mathf.Max(1, x1 - x0), 3), Line);
        float k = i < along.Length ? along[i] : 0f;
        int xk = Mathf.RoundToInt(Mathf.Lerp(x0, x1, k));
        if (xk > x0) Fill(new RectInt(x0, y - 1, xk - x0, 3), busy ? Bright : Coin);
        Circle(x1, y, 4, k >= AtTheEnd ? Bright : Line);
        if (busy) Text(text, W / 2, top + 22, "CHECKING...", DimGold, 1, true);
    }

    // A track-frame point's column on the screen.
    private int Column(Vector3 local, int otherwise)
    {
        if (screen == null) return otherwise;
        float w = Mathf.Abs(screen.transform.lossyScale.x);
        if (w < 1e-4f) return otherwise;
        return Mathf.Clamp(Mathf.RoundToInt((local.x / w + 0.5f) * W), 0, W - 1);
    }

    private void Text(ScreenFont font, int x, int y, string s, Color32[] colours, int scale, bool centred)
    {
        if (font == null || string.IsNullOrEmpty(s) || px == null) return;
        ScreenFont.Style style = new ScreenFont.Style { scale = scale, colours = colours };
        if (centred) font.DrawCentred(px, W, H, x, y, s, style);
        else font.Draw(px, W, H, x, y, s, style);
    }

    private string Fit(string s, int width)
    {
        if (string.IsNullOrEmpty(s) || text == null || text.Measure(s, 1) <= width) return s;
        string t = s;
        while (t.Length > 1 && text.Measure(t + ".", 1) > width) t = t.Substring(0, t.Length - 1);
        return t + ".";
    }

    private void CoinIcon(int x, int y)
    {
        Circle(x + 5, y + 5, 5, C(180, 120, 20));
        Circle(x + 5, y + 5, 4, Coin);
        Fill(new RectInt(x + 4, y + 2, 2, 7), C(200, 140, 30));
    }

    private void Circle(int cx, int cy, int r, Color32 c)
    {
        for (int y = -r; y <= r; y++)
        {
            for (int x = -r; x <= r; x++)
            {
                if (x * x + y * y <= r * r + r) Set(cx + x, cy + y, c);
            }
        }
    }

    private void Set(int x, int y, Color32 c)
    {
        if (x < 0 || y < 0 || x >= W || y >= H) return;
        px[x + (H - 1 - y) * W] = c;
    }

    private void Fill(RectInt r, Color32 c)
    {
        for (int y = r.yMin; y < r.yMax; y++)
        {
            for (int x = r.xMin; x < r.xMax; x++) Set(x, y, c);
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

    private void OnDestroy()
    {
        if (tex != null) Destroy(tex);
    }
}
