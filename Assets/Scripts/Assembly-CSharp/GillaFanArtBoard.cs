// ORIGINAL PROJECT ATTRIBUTION
// Project made by Tdiz (https://github.com/Tdiz-1). This notice must not be removed.
// Please preserve the original developer credits and attribution.
// This project contains substantial restoration, development,
// optimization, and implementation work by the credited developer.
// Future modifications and contributions should retain existing
// attribution and acknowledge the original work.

// Rebuilt from the decompiled IL2CPP build (ISIL), not the original source.
using System.Collections.Generic;
using UnityEngine;

// The fan art wall: each print's art gets its picture, each credit plate the artist's name, and the
// label plate on the board's foot "JOIN THE DISCORD". Layout lays the prints out (the editor's setup
// uses it): the rows (1 to 4) that make the art the tallest.
[ExecuteAlways]
public partial class GillaFanArtBoard : MonoBehaviour
{
    public struct Print
    {
        public Rect paper;
        public Rect art;
        // The strip under the art its credit is written in (empty with no caption).
        public Rect credit;
    }

    [Tooltip("The pictures, in the order they're laid out (GillaSetup.FanArt fills it from Assets/Gilla/FanArt).")]
    public Texture2D[] pieces = new Texture2D[0];
    [Tooltip("Each print's picture, in the same order.")]
    public Renderer[] arts = new Renderer[0];
    [Tooltip("Each print's credit, written on its credit plate (CreditOf the picture's file name).")]
    public string[] names = new string[0];
    [Tooltip("Each print's credit plate, in the same order.")]
    public Renderer[] credits = new Renderer[0];
    [Tooltip("What's written on the label plate on the board's foot.")]
    public Renderer label;
    [Tooltip("Assets/Gilla/Fonts: the label plate's (PixelOperatorHB8).")]
    public TextAsset font;
    // What a credit is written in, on the plate.
    private static readonly Color32 Ink = new Color32(38, 36, 34, 255);
    public static readonly Color32 Paper = new Color32(236, 233, 224, 255);
    private static readonly int BaseMap = Shader.PropertyToID("_BaseMap");
    private readonly List<Texture2D> made = new List<Texture2D>();
    private MaterialPropertyBlock block;
    private ScreenFont words;

    private void OnEnable()
    {
        Refresh();
    }

    // How wide (m) the label's words come out on its plate.
    public static float LabelWidth(TextAsset font)
    {
        int px;
        if (font != null)
        {
            px = new ScreenFont(font.text).Measure("JOIN THE DISCORD", 3);
        }
        else
        {
            px = PixelFont.Measure("JOIN THE DISCORD", 3);
        }
        return px / 300f;
    }

    // The prints over an area (m; y down the board): split into 1 to 4 rows in their order, the split that
    // gives the art the most height (more rows only if that's over 5 mm taller), each row centred.
    // `caption` (m) is left on the paper under each art for its credit.
    public static Print[] Layout(Vector2[] sizes, Vector2 area, float caption = 0f)
    {
        int n = sizes.Length;
        Print[] prints = new Print[n];
        if (n == 0)
        {
            return prints;
        }
        float[] aspect = new float[n];
        for (int i = 0; i < n; i++)
        {
            float a = 1f;
            if (sizes[i].y > 0f)
            {
                a = sizes[i].x / sizes[i].y;
            }
            aspect[i] = a;
        }
        float areaW = area.x - 0.28f;
        float areaH = area.y - 0.24f;
        int most = n < 4 ? n : 4;

        int[] bounds = null;
        float bestH = 0f;
        for (int rows = 1; rows <= most; rows++)
        {
            // The tallest art a row of this many rows has room for.
            float roomH = (areaH + (rows - 1) * -0.12f) / rows - 0.06f - caption;
            // tallest[r, j]: the most the shortest of r rows' art can be with the first j pieces in them.
            float[,] tallest = new float[rows + 1, n + 1];
            int[,] cut = new int[rows + 1, n + 1];
            for (int r = 0; r <= rows; r++)
            {
                for (int j = 0; j <= n; j++)
                {
                    tallest[r, j] = float.MinValue;
                }
            }
            tallest[0, 0] = float.MaxValue;
            for (int r = 1; r <= rows && r <= n; r++)
            {
                for (int j = r; j <= n; j++)
                {
                    for (int i = r - 1; i < j; i++)
                    {
                        float before = tallest[r - 1, i];
                        if (before == float.MinValue)
                        {
                            continue;
                        }
                        float h = Fit(i, j, aspect, areaW);
                        float v = before - h >= 0f ? h : before;
                        if (v > tallest[r, j])
                        {
                            tallest[r, j] = v;
                            cut[r, j] = i;
                        }
                    }
                }
            }
            float got = tallest[rows, n];
            float art = roomH - got >= 0f ? got : roomH;
            if (bounds == null || art > bestH + 0.005f)
            {
                bounds = new int[rows + 1];
                bounds[rows] = n;
                int at = n;
                for (int r = rows; r > 1; r--)
                {
                    at = cut[r, at];
                    bounds[r - 1] = at;
                }
                bestH = art;
            }
        }

        int count = bounds.Length - 1;
        if (count < 1)
        {
            return prints;
        }
        float rowH = (areaH - (count - 1) * 0.12f) / count;
        float paperH = bestH + 0.06f + caption;
        float drop = (rowH - paperH) * 0.5f;
        for (int r = 0; r < count; r++)
        {
            int from = bounds[r];
            int to = bounds[r + 1];
            if (from >= to)
            {
                continue;
            }
            float width = (to - from - 1) * 0.14f;
            for (int i = from; i < to; i++)
            {
                width += bestH * aspect[i] + 0.06f;
            }
            float x = (areaW - width) * 0.5f + 0.14f;
            float y = drop + ((rowH + 0.12f) * r + 0.12f);
            float artY = y + 0.03f;
            for (int i = from; i < to; i++)
            {
                float artW = bestH * aspect[i];
                float paperW = artW + 0.06f;
                prints[i].paper = new Rect(x, y, paperW, paperH);
                prints[i].art = new Rect(x + 0.03f, artY, artW, bestH);
                prints[i].credit = new Rect(x + 0.009000001f, bestH + artY, artW + 0.042f, caption);
                x += paperW + 0.14f;
            }
        }
        return prints;
    }

    // The art's height that fills a row's width (pieces from..to-1).
    private static float Fit(int from, int to, float[] aspect, float areaW)
    {
        int count = to - from;
        float sum = 0f;
        for (int i = from; i < to; i++)
        {
            sum += aspect[i];
        }
        return (areaW + (count - 1) * -0.14f + count * -0.06f) / sum;
    }

    // The artist in a picture's file name: what follows its leading number ("07 Rand0m.png" -> "Rand0m"),
    // or "" when it doesn't start with one.
    public static string CreditOf(string fileName)
    {
        string s = System.IO.Path.GetFileNameWithoutExtension(fileName ?? "");
        int i = 0;
        while (i < s.Length && char.IsDigit(s[i]))
        {
            i++;
        }
        if (i == 0)
        {
            return "";
        }
        return s.Substring(i).Trim(' ', '_', '-', '.');
    }

    public void Refresh()
    {
        foreach (Texture2D t in made)
        {
            Gone(t);
        }
        made.Clear();
        if (words == null && font != null)
        {
            words = new ScreenFont(font.text);
        }
        if (block == null)
        {
            block = new MaterialPropertyBlock();
        }
        if (arts != null)
        {
            for (int i = 0; i < arts.Length; i++)
            {
                if (arts[i] != null && pieces != null && i < pieces.Length && pieces[i] != null)
                {
                    Show(arts[i], pieces[i]);
                }
            }
        }
        Color32[] ink = new Color32[] { Ink };
        if (credits != null)
        {
            for (int i = 0; i < credits.Length; i++)
            {
                Renderer plate = credits[i];
                if (plate == null || names == null || i >= names.Length || string.IsNullOrEmpty(names[i]))
                {
                    continue;
                }
                Vector3 size = plate.transform.lossyScale;
                int px = words != null ? words.Measure(names[i], 1) : PixelFont.Measure(names[i], 1);
                // Sharp enough that the name fits 94% of the plate, at least 250 px a metre.
                float perMetre = px / Mathf.Max(Mathf.Abs(size.x) * 0.94f, 0.01f);
                perMetre = Mathf.Max(perMetre, 249.99998f);
                Show(plate, Words(size, names[i], new Color32(255, 255, 255, 255), ink, perMetre, 1, 8));
            }
        }
        if (label != null)
        {
            Vector3 size = label.transform.lossyScale;
            Show(label, Words(size, "JOIN THE DISCORD", new Color32(0, 0, 0, 255), GillaBoardLook.White, 300f, 3, 7));
        }
    }

    private void Show(Renderer r, Texture tex)
    {
        r.GetPropertyBlock(block);
        block.SetTexture(BaseMap, tex);
        r.SetPropertyBlock(block);
    }

    // A plate's words: `size` its world size, `perMetre` texture px a metre, `scale` the font's,
    // `tall` the line's height in font px (to centre it).
    private Texture2D Words(Vector3 size, string line, Color32 ground, Color32[] colours, float perMetre = 300f, int scale = 3, int tall = 7)
    {
        int w = Mathf.Clamp(Mathf.RoundToInt(Mathf.Abs(size.x) * perMetre), 16, 1024);
        int h = Mathf.Clamp(Mathf.RoundToInt(Mathf.Abs(size.y) * perMetre), 8, 256);
        Color32[] px = new Color32[h * w];
        for (int i = 0; i < px.Length; i++)
        {
            px[i] = ground;
        }
        int measured = words != null ? words.Measure(line, scale) : PixelFont.Measure(line, scale);
        int x = (w - measured) / 2;
        int y = (h - tall * scale) / 2;
        if (words != null)
        {
            ScreenFont.Style style = default(ScreenFont.Style);
            style.scale = scale;
            style.colours = colours;
            words.Draw(px, w, h, x, y, line, style);
        }
        else
        {
            PixelFont.Draw(px, w, h, x, y, line, colours[0], scale);
        }
        Texture2D tex = new Texture2D(w, h, TextureFormat.RGBA32, true);
        tex.filterMode = FilterMode.Point;
        tex.wrapMode = TextureWrapMode.Clamp;
        tex.hideFlags = HideFlags.DontSave;
        tex.name = "GillaFanArtWords";
        tex.SetPixels32(px);
        tex.Apply(true);
        made.Add(tex);
        return tex;
    }

    private static void Gone(Object o)
    {
        if (o == null)
        {
            return;
        }
        if (Application.isPlaying)
        {
            Object.Destroy(o);
        }
        else
        {
            Object.DestroyImmediate(o);
        }
    }

    private void OnDestroy()
    {
        foreach (Texture2D t in made)
        {
            Gone(t);
        }
        made.Clear();
    }
}
