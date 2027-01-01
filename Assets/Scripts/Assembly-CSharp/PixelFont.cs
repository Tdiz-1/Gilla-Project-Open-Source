// ORIGINAL PROJECT ATTRIBUTION
// Project made by Tdiz (https://github.com/Tdiz-1). This notice must not be removed.
// Please preserve the original developer credits and attribution.
// This project contains substantial restoration, development,
// optimization, and implementation work by the credited developer.
// Future modifications and contributions should retain existing
// attribution and acknowledge the original work.

// Rebuilt from the decompiled IL2CPP build (Cpp2IL ISIL + raw ARM64), not the original source.
using System.Collections.Generic;
using UnityEngine;

public static class PixelFont
{
    // RECOVERY: kept for project callers (not in build) - W/H/AtlasCell/AtlasCols; the build inlines these numbers.
    public const int W = 5;
    public const int H = 7;
    public const string AtlasChars = " 0123456789ABCDEFGHIJKLMNOPQRSTUVWXYZ:.!?-><*/#+^~'=()[]";
    public const int AtlasCell = 8;
    public const int AtlasCols = 16;
    private static readonly Dictionary<char, byte[]> glyphs;

    public static bool Lit(char c, int x, int y)
    {
        byte[] rows;
        if (glyphs.TryGetValue(char.ToUpperInvariant(c), out rows))
        {
            return ((rows[y] >> (4 - x)) & 1) != 0;
        }
        return false;
    }

    public static int Measure(string text, int scale = 1)
    {
        int result = 0;
        if (text.Length != 0)
        {
            result = (text.Length * 6 - 1) * scale;
        }
        return result;
    }

    public static void Draw(Color32[] px, int w, int h, int x, int y, string text, Color32 top, Color32 bottom)
    {
        for (int index = 0; index < text.Length; index++)
        {
            int cx = x + index * 6;
            for (int row = 0; row < 7; row++)
            {
                double t = row / 6d;
                t = t < 0d ? 0d : (t <= 1d ? t : 1d);
                for (int col = 0; col < 5; col++)
                {
                    if (Lit(text[index], col, row) && row + y < h && cx + col < w && cx + col >= 0 && row + y >= 0)
                    {
                        px[(h - 1 - (y + row)) * w + cx + col] = new Color32(
                            (byte)(int)(t * (bottom.r - top.r) + top.r),
                            (byte)(int)(t * (bottom.g - top.g) + top.g),
                            (byte)(int)(t * (bottom.b - top.b) + top.b),
                            (byte)(int)(t * (bottom.a - top.a) + top.a));
                    }
                }
            }
        }
    }

    public static void Draw(Color32[] px, int w, int h, int x, int y, string text, Color32 colour, int scale = 1)
    {
        for (int index = 0; index < text.Length; index++)
        {
            int cx = x + index * scale * 6;
            for (int row = 0; row < 7; row++)
            {
                for (int col = 0; col < 5; col++)
                {
                    bool lit = Lit(text[index], col, row);
                    if (scale > 0 && lit)
                    {
                        for (int sy = 0; sy < scale; sy++)
                        {
                            int py = y + row * scale + sy;
                            for (int sx = 0; sx < scale; sx++)
                            {
                                int pxX = cx + col * scale + sx;
                                if (py < h && pxX < w && pxX >= 0 && py >= 0)
                                {
                                    px[(h - 1 - py) * w + pxX] = colour;
                                }
                            }
                        }
                    }
                }
            }
        }
    }

    public static void Fill(Color32[] px, int w, int h, int x, int y, int rw, int rh, Color32 colour)
    {
        int y0 = Mathf.Max(y, 0);
        int y1 = Mathf.Min(y + rh, h);
        int x0 = Mathf.Max(x, 0);
        int x1 = Mathf.Min(x + rw, w);
        for (int row = y0; row < y1; row++)
        {
            for (int col = x0; col < x1; col++)
            {
                px[(h - 1 - row) * w + col] = colour;
            }
        }
    }

    public static Color32[] AtlasPixels(out int w, out int h)
    {
        w = 128;
        h = ((AtlasChars.Length + 15) / 16) * 8;
        Color32[] px = new Color32[h * w];
        for (int i = 0; i < AtlasChars.Length; i++)
        {
            Draw(px, w, h, (i % 16) * 8 + 1, (i / 16) * 8, AtlasChars[i].ToString(), new Color32(255, 255, 255, 255), 1);
        }
        return px;
    }

    public static Rect AtlasRect(char c, int atlasW, int atlasH)
    {
        int idx = Mathf.Max(AtlasChars.IndexOf(char.ToUpperInvariant(c)), 0);
        float cw = 8f / atlasW;
        float ch = 8f / atlasH;
        return new Rect(cw * (idx % 16), 1f - ch * (idx / 16 + 1), cw, ch);
    }

    // The build's glyph table, byte for byte: 58 glyphs, one byte a row, top row first, bit 4 = left column.
    // 54 come from the build's static array initialisers (<PrivateImplementationDetails> RVA data in
    // global-metadata, SHA-256 checked); '.', '-', '_' and '=' are filled in place by the build's code.
    // '^', '~', '[' and ']' are the up / down / left / right arrows.
    static PixelFont()
    {
        Dictionary<char, byte[]> d = new Dictionary<char, byte[]>();
        d.Add('$', new byte[] { 0x04, 0x0F, 0x14, 0x0E, 0x05, 0x1E, 0x04 });
        d.Add(',', new byte[] { 0x00, 0x00, 0x00, 0x00, 0x06, 0x04, 0x08 });
        d.Add('0', new byte[] { 0x0E, 0x11, 0x13, 0x15, 0x19, 0x11, 0x0E });
        d.Add('1', new byte[] { 0x04, 0x0C, 0x04, 0x04, 0x04, 0x04, 0x0E });
        d.Add('2', new byte[] { 0x0E, 0x11, 0x01, 0x02, 0x04, 0x08, 0x1F });
        d.Add('3', new byte[] { 0x1F, 0x02, 0x04, 0x02, 0x01, 0x11, 0x0E });
        d.Add('4', new byte[] { 0x02, 0x06, 0x0A, 0x12, 0x1F, 0x02, 0x02 });
        d.Add('5', new byte[] { 0x1F, 0x10, 0x1E, 0x01, 0x01, 0x11, 0x0E });
        d.Add('6', new byte[] { 0x06, 0x08, 0x10, 0x1E, 0x11, 0x11, 0x0E });
        d.Add('7', new byte[] { 0x1F, 0x01, 0x02, 0x04, 0x08, 0x08, 0x08 });
        d.Add('8', new byte[] { 0x0E, 0x11, 0x11, 0x0E, 0x11, 0x11, 0x0E });
        d.Add('9', new byte[] { 0x0E, 0x11, 0x11, 0x0F, 0x01, 0x02, 0x0C });
        d.Add('A', new byte[] { 0x0E, 0x11, 0x11, 0x11, 0x1F, 0x11, 0x11 });
        d.Add('B', new byte[] { 0x1E, 0x11, 0x11, 0x1E, 0x11, 0x11, 0x1E });
        d.Add('C', new byte[] { 0x0E, 0x11, 0x10, 0x10, 0x10, 0x11, 0x0E });
        d.Add('D', new byte[] { 0x1C, 0x12, 0x11, 0x11, 0x11, 0x12, 0x1C });
        d.Add('E', new byte[] { 0x1F, 0x10, 0x10, 0x1E, 0x10, 0x10, 0x1F });
        d.Add('F', new byte[] { 0x1F, 0x10, 0x10, 0x1E, 0x10, 0x10, 0x10 });
        d.Add('G', new byte[] { 0x0E, 0x11, 0x10, 0x17, 0x11, 0x11, 0x0F });
        d.Add('H', new byte[] { 0x11, 0x11, 0x11, 0x1F, 0x11, 0x11, 0x11 });
        d.Add('I', new byte[] { 0x0E, 0x04, 0x04, 0x04, 0x04, 0x04, 0x0E });
        d.Add('J', new byte[] { 0x07, 0x02, 0x02, 0x02, 0x02, 0x12, 0x0C });
        d.Add('K', new byte[] { 0x11, 0x12, 0x14, 0x18, 0x14, 0x12, 0x11 });
        d.Add('L', new byte[] { 0x10, 0x10, 0x10, 0x10, 0x10, 0x10, 0x1F });
        d.Add('M', new byte[] { 0x11, 0x1B, 0x15, 0x15, 0x11, 0x11, 0x11 });
        d.Add('N', new byte[] { 0x11, 0x11, 0x19, 0x15, 0x13, 0x11, 0x11 });
        d.Add('O', new byte[] { 0x0E, 0x11, 0x11, 0x11, 0x11, 0x11, 0x0E });
        d.Add('P', new byte[] { 0x1E, 0x11, 0x11, 0x1E, 0x10, 0x10, 0x10 });
        d.Add('Q', new byte[] { 0x0E, 0x11, 0x11, 0x11, 0x15, 0x12, 0x0D });
        d.Add('R', new byte[] { 0x1E, 0x11, 0x11, 0x1E, 0x14, 0x12, 0x11 });
        d.Add('S', new byte[] { 0x0F, 0x10, 0x10, 0x0E, 0x01, 0x01, 0x1E });
        d.Add('T', new byte[] { 0x1F, 0x04, 0x04, 0x04, 0x04, 0x04, 0x04 });
        d.Add('U', new byte[] { 0x11, 0x11, 0x11, 0x11, 0x11, 0x11, 0x0E });
        d.Add('V', new byte[] { 0x11, 0x11, 0x11, 0x11, 0x11, 0x0A, 0x04 });
        d.Add('W', new byte[] { 0x11, 0x11, 0x11, 0x15, 0x15, 0x15, 0x0A });
        d.Add('X', new byte[] { 0x11, 0x11, 0x0A, 0x04, 0x0A, 0x11, 0x11 });
        d.Add('Y', new byte[] { 0x11, 0x11, 0x11, 0x0A, 0x04, 0x04, 0x04 });
        d.Add('Z', new byte[] { 0x1F, 0x01, 0x02, 0x04, 0x08, 0x10, 0x1F });
        d.Add(':', new byte[] { 0x00, 0x0C, 0x0C, 0x00, 0x0C, 0x0C, 0x00 });
        d.Add('.', new byte[] { 0x00, 0x00, 0x00, 0x00, 0x00, 0x0C, 0x0C });
        d.Add('!', new byte[] { 0x04, 0x04, 0x04, 0x04, 0x00, 0x00, 0x04 });
        d.Add('?', new byte[] { 0x0E, 0x11, 0x01, 0x02, 0x04, 0x00, 0x04 });
        d.Add('-', new byte[] { 0x00, 0x00, 0x00, 0x1F, 0x00, 0x00, 0x00 });
        d.Add('>', new byte[] { 0x08, 0x04, 0x02, 0x01, 0x02, 0x04, 0x08 });
        d.Add('<', new byte[] { 0x02, 0x04, 0x08, 0x10, 0x08, 0x04, 0x02 });
        d.Add('*', new byte[] { 0x00, 0x04, 0x15, 0x0E, 0x15, 0x04, 0x00 });
        d.Add('/', new byte[] { 0x00, 0x01, 0x02, 0x04, 0x08, 0x10, 0x00 });
        d.Add('#', new byte[] { 0x0A, 0x0A, 0x1F, 0x0A, 0x1F, 0x0A, 0x0A });
        d.Add('+', new byte[] { 0x00, 0x04, 0x04, 0x1F, 0x04, 0x04, 0x00 });
        d.Add('^', new byte[] { 0x04, 0x0E, 0x15, 0x04, 0x04, 0x04, 0x04 });
        d.Add('~', new byte[] { 0x04, 0x04, 0x04, 0x04, 0x15, 0x0E, 0x04 });
        d.Add('[', new byte[] { 0x00, 0x04, 0x08, 0x1F, 0x08, 0x04, 0x00 });
        d.Add(']', new byte[] { 0x00, 0x04, 0x02, 0x1F, 0x02, 0x04, 0x00 });
        d.Add('\'', new byte[] { 0x0C, 0x04, 0x08, 0x00, 0x00, 0x00, 0x00 });
        d.Add('_', new byte[] { 0x00, 0x00, 0x00, 0x00, 0x00, 0x00, 0x1F });
        d.Add('=', new byte[] { 0x00, 0x00, 0x1F, 0x00, 0x1F, 0x00, 0x00 });
        d.Add('(', new byte[] { 0x02, 0x04, 0x08, 0x08, 0x08, 0x04, 0x02 });
        d.Add(')', new byte[] { 0x08, 0x04, 0x02, 0x02, 0x02, 0x04, 0x08 });
        glyphs = d;
    }
}
