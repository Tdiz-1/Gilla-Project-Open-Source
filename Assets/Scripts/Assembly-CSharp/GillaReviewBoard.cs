// ORIGINAL PROJECT ATTRIBUTION
// Please preserve the original developer credits and attribution.
// This project contains substantial restoration, development,
// optimization, and implementation work by the credited developer.
// Future modifications and contributions should retain existing
// attribution and acknowledge the original work.

// GillaReviewBoard: the lobby board that asks for a review. Its screen says LEAVE US A 5 STAR
// REVIEW over five stars that fill in one after another; the plate under it says HOLD TO RATE US,
// beside the star button (a GillaLinkButton: held, it opens Gilla's page on the store). As the
// button's held its bar fills on the screen too (its Held), and once it opens (its Opened), the
// board says THANK YOU!
using UnityEngine;

public class GillaReviewBoard : MonoBehaviour
{
    public Renderer screen;
    [Tooltip("The star button on the plate under the screen: held, it opens the store.")]
    public GillaLinkButton button;
    [Tooltip("What's written on the plate, the button after it: a sheet as wide as its words.")]
    public Renderer label;
    [Tooltip("Assets/Gilla/Fonts: the title's (PixelOperatorHB8), and everything else's (GillaLCD).")]
    public TextAsset titleFont;
    [Tooltip("Assets/Gilla/Fonts: the title's (PixelOperatorHB8), and everything else's (GillaLCD).")]
    public TextAsset textFont;

    private const int W = 256;
    private const int H = 192;
    private const int Star = 30;
    private const int PlateH = 10;
    private const string Ask = "LEAVE US A 5 STAR REVIEW";
    private const string Thanks = "THANK YOU!";
    private const string PlateWords = "HOLD TO RATE US";
    private const float ThanksFor = 8f;
    private const float StarEvery = 0.22f;
    private static readonly Color32[] Orange = new Color32[] { new Color32(255, 196, 70, 255), new Color32(255, 140, 30, 255) };
    private static readonly Color32[] Green = new Color32[] { new Color32(150, 255, 150, 255), new Color32(70, 210, 90, 255) };
    private static readonly Color32 StarRim = new Color32(255, 170, 40, 255);
    private static readonly Color32 StarGlint = new Color32(255, 250, 220, 255);
    private static readonly Color32 Hollow = new Color32(52, 44, 30, 255);
    private static readonly int BaseMap = Shader.PropertyToID("_BaseMap");
    private static bool[] starMask;
    private static readonly Color32[] Glint = new Color32[] { new Color32(255, 226, 120, 255), new Color32(255, 160, 40, 255) };
    private Texture2D tex;
    private Texture2D plateTex;
    private Color32[] px;
    private MaterialPropertyBlock block;
    private ScreenFont title;
    private ScreenFont text;
    // What was last drawn (compared as numbers: no key string built every frame); stale forces a redraw.
    private bool stale = true;
    private bool shownThanking;
    private int shownFilled = -1;
    private int shownBar = -1;
    private float thanksUntil;
    private float start;
    private GillaLinkButton heard;

    public int Filled { get; private set; }
    public string Showing { get; private set; } = "";
    public float BarShown { get; private set; }
    public string PlateShowing { get; private set; } = "";

    public Texture Drawn
    {
        get { return tex; }
    }

    // How wide the plate's sheet is for its words in this font (m, at the plate's 0.11 m height).
    public static float LabelWidth(TextAsset font)
    {
        ScreenFont f = font != null ? new ScreenFont(font.text) : null;
        int w = (f != null ? f.Measure(PlateWords, 1) : PixelFont.Measure(PlateWords, 1)) + 4;
        return 0.11f * w / PlateH;
    }

    private void OnEnable()
    {
        if (tex == null && screen != null)
        {
            tex = new Texture2D(W, H, TextureFormat.RGBA32, false);
            tex.filterMode = FilterMode.Point;
            tex.wrapMode = TextureWrapMode.Clamp;
            tex.name = "GillaReviewBoard";
            tex.hideFlags = HideFlags.HideAndDontSave;
            px = new Color32[W * H];
        }
        title = titleFont != null ? new ScreenFont(titleFont.text) : null;
        text = textFont != null ? new ScreenFont(textFont.text) : null;
        start = Time.time;
        heard = button;
        if (heard != null)
        {
            heard.Opened += Thanked;
        }
        Plate(PlateWords);
        Redraw(true);
    }

    private void OnDisable()
    {
        if (heard != null)
        {
            heard.Opened -= Thanked;
        }
        heard = null;
    }

    public void Refresh()
    {
        Plate(PlateWords);
        Redraw(true);
    }

    private void Update()
    {
        // The button's bar, as it fills (how far it's been held, 0 to 1).
        BarShown = heard != null ? Mathf.Clamp01(heard.Held) : 0f;
        // nothing to redraw while no camera sees it: it catches up the frame it's seen again
        if (screen != null && !screen.isVisible)
        {
            return;
        }
        Redraw(false);
    }

    private void Thanked()
    {
        thanksUntil = Time.time + ThanksFor;
        stale = true;
    }

    private void Redraw(bool force)
    {
        if (tex == null || screen == null)
        {
            return;
        }
        bool thanking = Time.time < thanksUntil;
        int filled = thanking ? 5 : Mathf.Clamp((int)(((Time.time - start) % (StarEvery * 9f)) / StarEvery), 0, 5);
        int barPx = Mathf.RoundToInt(BarShown * (W - 48));
        // (the old key also held a 4 Hz flip while thanking, but nothing drawn uses it: same picture, not redrawn)
        if (!force && !stale && thanking == shownThanking && filled == shownFilled && barPx == shownBar)
        {
            return;
        }
        stale = false;
        shownThanking = thanking;
        shownFilled = filled;
        shownBar = barPx;
        Filled = filled;
        GillaBoardLook.Clear(px, W, H);
        GillaBoardLook.Frame(px, W, H, 3);
        if (thanking)
        {
            Showing = Thanks;
            Line(title, W / 2, 30, Thanks, Style(Green, 3), true);
            Line(text, W / 2, 62, "FOR RATING GILLA", Style(GillaBoardLook.Soft, 1), true);
        }
        else
        {
            Showing = Ask;
            Line(title, W / 2, 20, "LEAVE US A", Style(Orange, 2), true);
            Line(title, W / 2, 42, "5 STAR REVIEW", Style(Orange, 2), true);
        }
        int gap = 10;
        int total = Star * 5 + gap * 4;
        int x0 = (W - total) / 2;
        for (int i = 0; i < 5; i++)
        {
            bool on = i < filled;
            DrawStar(x0 + i * (Star + gap), 84, on, on && (thanking || i == filled - 1));
        }
        // The hold bar, as the button's.
        int barY = 136;
        Fill(24, barY, W - 48, 8, new Color32(34, 34, 34, 255));
        Fill(24, barY, barPx, 8, thanking ? Green[1] : StarRim);
        Line(text, W / 2, barY + 16, thanking ? "IT MEANS A LOT" : "HOLD THE STAR BUTTON BELOW", Style(GillaBoardLook.Dim, 1), true);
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

    // The plate's words: a sheet as wide as they are, drawn on the label quad.
    private void Plate(string line)
    {
        if (label == null)
        {
            return;
        }
        PlateShowing = line;
        int w = Mathf.Max(Measure(title, line, 1) + 4, 8);
        if (plateTex == null || plateTex.width != w)
        {
            if (plateTex != null)
            {
                Destroy(plateTex);
            }
            plateTex = new Texture2D(w, PlateH, TextureFormat.RGBA32, false);
            plateTex.filterMode = FilterMode.Point;
            plateTex.wrapMode = TextureWrapMode.Clamp;
            plateTex.name = "GillaReviewPlate";
            plateTex.hideFlags = HideFlags.HideAndDontSave;
        }
        Color32[] sheet = new Color32[w * PlateH];
        for (int i = 0; i < sheet.Length; i++)
        {
            sheet[i] = new Color32(0, 0, 0, 0);
        }
        ScreenFont.Style s = new ScreenFont.Style { scale = 1, colours = GillaBoardLook.White };
        if (title != null)
        {
            title.Draw(sheet, w, PlateH, 2, 1, line, in s);
        }
        else
        {
            PixelFont.Draw(sheet, w, PlateH, 2, 1, line, GillaBoardLook.White[0], 1);
        }
        plateTex.SetPixels32(sheet);
        plateTex.Apply(false);
        MaterialPropertyBlock b = new MaterialPropertyBlock();
        label.GetPropertyBlock(b);
        b.SetTexture(BaseMap, plateTex);
        label.SetPropertyBlock(b);
    }

    private void DrawStar(int x, int y, bool filled, bool bright)
    {
        if (starMask == null)
        {
            starMask = MakeStar();
        }
        for (int j = 0; j < Star; j++)
        {
            for (int i = 0; i < Star; i++)
            {
                if (!starMask[j * Star + i])
                {
                    continue;
                }
                bool rim = i == 0 || j == 0 || i == Star - 1 || j == Star - 1
                    || !starMask[j * Star + i - 1] || !starMask[j * Star + i + 1]
                    || !starMask[(j - 1) * Star + i] || !starMask[(j + 1) * Star + i];
                Color32 c;
                if (rim)
                {
                    c = filled ? StarRim : new Color32(120, 96, 50, 255);
                }
                else if (!filled)
                {
                    c = Hollow;
                }
                else
                {
                    c = ScreenFont.Gradient(Glint, (float)j / Star);
                    if (bright && (i + j) % 7 == 0 && j < Star / 2)
                    {
                        c = StarGlint;
                    }
                }
                Dot(x + i, y + j, c);
            }
        }
    }

    private void Dot(int x, int y, Color32 c)
    {
        if (x < 0 || y < 0 || x >= W || y >= H)
        {
            return;
        }
        px[(H - 1 - y) * W + x] = c;
    }

    // A five-pointed star, point up, filling a Star x Star square.
    private static bool[] MakeStar()
    {
        Vector2[] corners = new Vector2[10];
        float half = Star * 0.5f;
        for (int k = 0; k < 10; k++)
        {
            float r = (k % 2 == 0 ? 0.5f : 0.21f) * Star;
            float a = Mathf.PI * 0.5f + k * Mathf.PI / 5f;
            corners[k] = new Vector2(half + Mathf.Cos(a) * r, half - Mathf.Sin(a) * r + 1.2f);
        }
        bool[] inside = new bool[Star * Star];

        bool In(int a, int b)
        {
            Vector2 p = new Vector2(a + 0.5f, b + 0.5f);
            bool odd = false;
            for (int i = 0, j = corners.Length - 1; i < corners.Length; j = i++)
            {
                Vector2 ci = corners[i];
                Vector2 cj = corners[j];
                if ((ci.y > p.y) != (cj.y > p.y) && p.x < (cj.x - ci.x) * (p.y - ci.y) / (cj.y - ci.y) + ci.x)
                {
                    odd = !odd;
                }
            }
            return odd;
        }

        for (int y = 0; y < Star; y++)
        {
            for (int x = 0; x < Star; x++)
            {
                inside[y * Star + x] = In(x, y);
            }
        }
        return inside;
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
            int sc = Mathf.Max(style.scale, 1);
            int w = PixelFont.Measure(line, sc);
            PixelFont.Draw(px, W, H, centred ? x - w / 2 : x, y, line, style.colours[0], sc);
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

    private void OnDestroy()
    {
        if (tex != null)
        {
            Destroy(tex);
        }
        if (plateTex != null)
        {
            Destroy(plateTex);
        }
    }
}
