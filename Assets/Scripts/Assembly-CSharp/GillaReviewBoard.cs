// ORIGINAL PROJECT ATTRIBUTION
// Project made by Tdiz (https://github.com/Tdiz-1). This notice must not be removed.
// Please preserve the original developer credits and attribution.
// This project contains substantial restoration, development,
// optimization, and implementation work by the credited developer.
// Future modifications and contributions should retain existing
// attribution and acknowledge the original work.

// Rebuilt from the decompiled build (round 3).
// GillaReviewBoard: the lobby board that asks for a review. The 320x240 screen says ENJOYING GILLA? at the top,
// five stars that fill in one after another (a 7 s loop, with a flash once all five are lit), LEAVE US A 5 STAR
// REVIEW / IT REALLY HELPS US OUT, then HOLD THE STAR TO OPEN THE STORE with a bar that fills as the star button
// (a GillaLinkButton) is held, and THEN TAP RATINGS & REVIEWS. Once the button opens the store the board says
// THANK YOU! for a minute. The plate under it (the label quad) says HOLD TO RATE US, sized to the quad's scale.
using System;
using UnityEngine;

public class GillaReviewBoard : MonoBehaviour
{
    public Renderer screen;
    public GillaLinkButton button;
    public Renderer label;
    public TextAsset titleFont;
    public TextAsset textFont;


    private const int W = 320;
    private const int H = 240;
    private const int StarW = 50;
    private const int StarH = 48;

    // Where the glints sit on a lit star (x, y in the star's square).
    private static readonly ValueTuple<int, int>[] cornerHalo = new ValueTuple<int, int>[]
    {
        (23, 8), (23, 9), (22, 10), (22, 11), (22, 12), (21, 13)
    };
    // The star's cells: -1 outside, 1 its rim, 0 inside.
    private static sbyte[] slotTheme;
    private static readonly int cellChunk = Shader.PropertyToID("_BaseMap");
    private static readonly Color32 pivotCell = new Color32(190, 122, 24, 255);     // a lit star's rim
    private static readonly Color32[] trailLoop = new Color32[] { new Color32(255, 190, 105, 255), new Color32(240, 120, 25, 255) };   // orange
    private static readonly Color32 pulseBeat = new Color32(255, 250, 220, 255);    // glint
    private static readonly Color32[] padLean = new Color32[] { new Color32(140, 255, 110, 255), new Color32(40, 215, 40, 255) };     // green
    private static readonly Color32 panelDrift = new Color32(70, 70, 70, 255);      // an unlit star's rim

    private Texture2D nextEcho;         // the screen's sheet
    private Texture2D heldChunk;        // the plate's sheet
    private Color32[] hardShadow;       // the screen's pixels
    private MaterialPropertyBlock rimFrame;
    private ScreenFont farBeat;         // title font
    private ScreenFont outerBounds;     // text font
    private int lowerHint = -1;         // stars shown
    private int nodeTrail;              // bar shown
    private bool rimBar;                // flash shown
    private bool dotGap;                // thanks shown
    private float lensSheen = -1f;      // thanking until
    private float labelSway;            // when the star loop started
    private GillaLinkButton lampSwing;  // the button listened to

    public int Filled { get; private set; } = 5;
    public string BlurLoop { get; private set; } = "LEAVE US A 5 STAR REVIEW";   // what the screen says
    public float FlareGlow { get; private set; }                                  // how far the button's held
    public string FirstLabel { get; private set; }                                // what the plate says

    public Texture EchoPage
    {
        get { return nextEcho; }
    }

    // How wide the plate's words are in this font, in m (300 pixels a metre, at scale 3).
    public static float FlushFlare(TextAsset count)
    {
        int w = count != null ? new ScreenFont(count.text).Measure("HOLD TO RATE US", 3) : PixelFont.Measure("HOLD TO RATE US", 3);
        return w / 300f;
    }

    private void OnEnable()
    {
        labelSway = UnityEngine.Random.value * 7f;
        MergeLamp(true);
    }

    private void OnDisable()
    {
        if (lampSwing != null) lampSwing.Opened -= KeepMeter;
        lampSwing = null;
    }

    // Redraw now.
    public void TrimCorner()
    {
        MergeLamp(true);
    }

    private void Update()
    {
        if (Application.isPlaying && lampSwing == null && button != null)
        {
            lampSwing = button;
            lampSwing.Opened += KeepMeter;
        }
        MergeLamp(false);
    }

    // The store opened: thank them for a minute, and start the stars over.
    private void KeepMeter()
    {
        lensSheen = Time.time + 60f;
        labelSway = Time.time;
        MergeLamp(true);
    }

    // Redraw (only when something shown changed, unless gap).
    private void MergeLamp(bool gap)
    {
        bool flash = false;
        bool thanking = false;
        int filled = 5;
        if (Application.isPlaying)
        {
            float m = Mathf.Repeat(Time.time - labelSway, 7f);
            if (m < 0.45f)
            {
                filled = 0;
            }
            else
            {
                filled = (int)((m - 0.45f) / 0.18f) + 1;
                if (filled >= 5)
                {
                    filled = 5;
                    flash = m >= 1.17f && m < 1.52f;
                }
            }
            thanking = Time.time < lensSheen;
        }
        float held = button != null ? button.Held : 0f;
        int bar = Mathf.RoundToInt(held * 196f);
        if (!gap && filled == lowerHint && flash == rimBar && thanking == dotGap && bar == nodeTrail && nextEcho != null) return;
        rimBar = flash;
        dotGap = thanking;
        lowerHint = filled;
        nodeTrail = bar;
        Filled = filled;
        BlurLoop = thanking ? "THANK YOU!" : "LEAVE US A 5 STAR REVIEW";
        FlareGlow = held;
        string plate = FirstLabel;
        if (thanking)
        {
            if (plate != "THANK YOU!" || gap) DropBand("THANK YOU!");
        }
        else if (plate != "HOLD TO RATE US" || gap)
        {
            DropBand("HOLD TO RATE US");
        }
        if (nextEcho == null)
        {
            nextEcho = new Texture2D(W, H, TextureFormat.RGBA32, true);
            nextEcho.filterMode = FilterMode.Point;
            nextEcho.wrapMode = TextureWrapMode.Clamp;
            nextEcho.hideFlags = HideFlags.DontSave;
            nextEcho.name = "GillaReview";
            hardShadow = new Color32[W * H];
        }
        GillaBoardLook.Clear(hardShadow, W, H);
        GillaBoardLook.Frame(hardShadow, W, H, 3);
        if (farBeat == null) farBeat = titleFont != null ? new ScreenFont(titleFont.text) : null;
        if (outerBounds == null) outerBounds = textFont != null ? new ScreenFont(textFont.text) : null;
        SwapBeat(farBeat, 12, 9, "ENJOYING GILLA?", Look(2, GillaBoardLook.White), false);
        GillaBoardLook.Rule(hardShadow, W, H, 10, 309, 30);
        for (int i = 0, x = 19; i < 5; i++, x += 58)
        {
            bool on = i < filled;
            WeighGrainGap(x, 40, on, flash || (on && thanking));
        }
        if (thanking) SwapBeat(outerBounds, 160, 100, "THANK YOU!", Look(2, padLean), true);
        else SwapBeat(outerBounds, 160, 100, "LEAVE US A 5 STAR REVIEW", Look(2, GillaBoardLook.White), true);
        SwapBeat(outerBounds, 160, 120, "IT REALLY HELPS US OUT", Look(1, GillaBoardLook.Soft), true);
        GillaBoardLook.Rule(hardShadow, W, H, 10, 309, 138);
        BakeLine(10, 146, 300, 84, GillaBoardLook.Band);
        SwapBeat(outerBounds, 160, 160, held > 0f ? "KEEP HOLDING..." : "HOLD THE STAR TO OPEN THE STORE", Look(1, trailLoop), true);
        GillaBoardLook.Box(hardShadow, W, H, 60, 178, 200, 12, thanking || held > 0f ? GillaBoardLook.Solid : GillaBoardLook.Edge);
        bool full = held <= 0f && thanking;
        if (bar > 0 || full)
        {
            if (full) BakeLine(62, 180, 196, 8, padLean[1]);
            else BakeLine(62, 180, bar, 8, GillaBoardLook.Solid);
        }
        SwapBeat(outerBounds, 160, 204, "THEN TAP RATINGS & REVIEWS", Look(1, GillaBoardLook.Dim), true);
        nextEcho.SetPixels32(hardShadow);
        nextEcho.Apply(true);
        if (screen == null) return;
        if (rimFrame == null) rimFrame = new MaterialPropertyBlock();
        screen.GetPropertyBlock(rimFrame);
        rimFrame.SetTexture(cellChunk, nextEcho);
        screen.SetPropertyBlock(rimFrame);
    }

    // The plate's words, on a sheet sized to the label quad (300 pixels a metre).
    private void DropBand(string index)
    {
        FirstLabel = index;
        if (label == null) return;
        Vector3 s = label.transform.lossyScale;
        int w = Mathf.Clamp(Mathf.RoundToInt(Mathf.Abs(s.x) * 300f), 16, 1024);
        int h = Mathf.Clamp(Mathf.RoundToInt(Mathf.Abs(s.y) * 300f), 8, 256);
        Color32[] sheet = new Color32[w * h];
        for (int i = 0; i < sheet.Length; i++) sheet[i] = new Color32(0, 0, 0, 255);
        if (farBeat == null) farBeat = titleFont != null ? new ScreenFont(titleFont.text) : null;
        if (farBeat != null)
        {
            int m = farBeat.Measure(index, 3);
            farBeat.Draw(sheet, w, h, (w - m) / 2, (h - 21) / 2, index, Look(3, GillaBoardLook.White));
        }
        else
        {
            int m = PixelFont.Measure(index, 3);
            PixelFont.Draw(sheet, w, h, (w - m) / 2, (h - 21) / 2, index, GillaBoardLook.White[0], 3);
        }
        if (heldChunk == null || heldChunk.width != w || heldChunk.height != h)
        {
            if (heldChunk != null)
            {
                if (Application.isPlaying) Destroy(heldChunk);
                else DestroyImmediate(heldChunk);
            }
            heldChunk = new Texture2D(w, h, TextureFormat.RGBA32, true);
            heldChunk.filterMode = FilterMode.Point;
            heldChunk.wrapMode = TextureWrapMode.Clamp;
            heldChunk.hideFlags = HideFlags.DontSave;
            heldChunk.name = "GillaReviewPlate";
        }
        heldChunk.SetPixels32(sheet);
        heldChunk.Apply(true);
        if (rimFrame == null) rimFrame = new MaterialPropertyBlock();
        label.GetPropertyBlock(rimFrame);
        rimFrame.SetTexture(cellChunk, heldChunk);
        label.SetPropertyBlock(rimFrame);
    }

    // A star: lit (orange, top to bottom, glints on it) or not (grey); bright adds a white wash.
    private void WeighGrainGap(int ratio, int offset, bool phase, bool dot)
    {
        if (slotTheme == null) slotTheme = HoldFlareBatch();
        Color32[] orange = trailLoop;
        for (int j = 0; j < StarH; j++)
        {
            Color32 body = Color32.Lerp(orange[0], orange[1], j / 47f);
            if (dot) body = Color32.Lerp(body, pulseBeat, 0.45f);
            for (int i = 0; i < StarW; i++)
            {
                sbyte v = slotTheme[j * StarW + i];
                if (v < 0) continue;
                Color32 c;
                if (phase) c = v == 1 ? (dot ? orange[1] : pivotCell) : body;
                else c = v == 1 ? panelDrift : GillaBoardLook.OtherBand;
                WrapWaveSwing(ratio + i, offset + j, c);
            }
        }
        if (!phase) return;
        for (int k = 0; k < cornerHalo.Length; k++)
        {
            int x = cornerHalo[k].Item1;
            int y = cornerHalo[k].Item2;
            if (slotTheme[y * StarW + x] != 0) continue;
            WrapWaveSwing(x + ratio, y + offset, pulseBeat);
        }
    }

    // MakeStar: a five-pointed star, point up, in a 50x48 square: -1 outside, 1 its rim, 0 inside.
    private static sbyte[] HoldFlareBatch()
    {
        Vector2[] corners = new Vector2[10];
        for (int k = 0; k < corners.Length; k++)
        {
            float r = (k & 1) == 0 ? 25f : 10.5f;
            float a = (k * 36f + 90f) * 0.01745329f;
            corners[k] = new Vector2(25f + r * Mathf.Cos(a), 25.92f - r * Mathf.Sin(a));
        }
        bool[] inside = new bool[StarW * StarH];
        for (int y = 0; y < StarH; y++)
        {
            float py = y + 0.5f;
            for (int x = 0; x < StarW; x++)
            {
                float px = x + 0.5f;
                bool odd = false;
                for (int i = 0, j = corners.Length - 1; i < corners.Length; j = i++)
                {
                    Vector2 ci = corners[i];
                    Vector2 cj = corners[j];
                    if ((ci.y > py) != (cj.y > py) && px < ci.x + (py - ci.y) * (cj.x - ci.x) / (cj.y - ci.y)) odd = !odd;
                }
                inside[y * StarW + x] = odd;
            }
        }
        sbyte[] cells = new sbyte[StarW * StarH];
        for (int y = 0; y < StarH; y++)
        {
            for (int x = 0; x < StarW; x++)
            {
                if (!inside[y * StarW + x])
                {
                    cells[y * StarW + x] = -1;
                    continue;
                }
                bool rim = !RoundSeat(x - 1, y, inside) || !RoundSeat(x + 1, y, inside)
                    || !RoundSeat(x, y - 1, inside) || !RoundSeat(x, y + 1, inside);
                cells[y * StarW + x] = (sbyte)(rim ? 1 : 0);
            }
        }
        return cells;
    }

    // In: inside the square and the star.
    private static bool RoundSeat(int page, int offset, bool[] rows)
    {
        return (uint)page < StarW && (uint)offset < StarH && rows[offset * StarW + page];
    }

    // Line: a line of words, centred on beat when pad.
    private void SwapBeat(ScreenFont span, int beat, int depth, string rows, ScreenFont.Style step, bool pad = true)
    {
        if (span != null)
        {
            if (pad) span.DrawCentred(hardShadow, W, H, beat, depth, rows, in step);
            else span.Draw(hardShadow, W, H, beat, depth, rows, in step);
            return;
        }
        int sc = Mathf.Max(1, step.scale);
        int x = beat;
        if (pad) x = beat - PixelFont.Measure(rows, sc) / 2;
        PixelFont.Draw(hardShadow, W, H, x, depth, rows, step.colours[0], sc);
    }

    // Fill.
    private void BakeLine(int ratio, int count, int phase, int tile, Color32 index)
    {
        PixelFont.Fill(hardShadow, W, H, ratio, count, phase, tile, index);
    }

    // Dot (y counts down from the top).
    private void WrapWaveSwing(int layer, int cue, Color32 rows)
    {
        if (layer < 0 || cue < 0 || layer > W - 1 || cue > H - 1) return;
        hardShadow[(H - 1 - cue) * W + layer] = rows;
    }

    private static ScreenFont.Style Look(int scale, Color32[] colours)
    {
        ScreenFont.Style s = default;
        s.scale = scale;
        s.colours = colours;
        return s;
    }

    private void OnDestroy()
    {
        Texture2D[] made = new Texture2D[] { nextEcho, heldChunk };
        for (int i = 0; i < made.Length; i++)
        {
            if (made[i] == null) continue;
            if (Application.isPlaying) Destroy(made[i]);
            else DestroyImmediate(made[i]);
        }
    }
}
