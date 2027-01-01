// ORIGINAL PROJECT ATTRIBUTION
// Project made by Tdiz (https://github.com/Tdiz-1). This notice must not be removed.
// Please preserve the original developer credits and attribution.
// This project contains substantial restoration, development,
// optimization, and implementation work by the credited developer.
// Future modifications and contributions should retain existing
// attribution and acknowledge the original work.

// Rebuilt from the decompiled IL2CPP build (Cpp2IL ISIL + raw ARM64), not the original source.
// The shared look of the pixel boards: text colour pairs, band colours, the dark vignette background
// (cached per board size), the dotted frame and rules, and the wipe used to reveal a board.
using System;
using System.Collections.Generic;
using Unity.Collections;
using UnityEngine;

public static partial class GillaBoardLook
{
	public static readonly Color32[] White = new Color32[] { new Color32(255, 255, 255, 255), new Color32(232, 232, 232, 255) };
	public static readonly Color32[] Soft = new Color32[] { new Color32(214, 214, 214, 255), new Color32(190, 190, 190, 255) };
	public static readonly Color32[] Dim = new Color32[] { new Color32(138, 138, 138, 255), new Color32(112, 112, 112, 255) };
	public static readonly Color32 Band = new Color32(8, 8, 8, 255);
	public static readonly Color32 OtherBand = new Color32(13, 13, 13, 255);
	public static readonly Color32 PickedBand = new Color32(62, 62, 62, 255);
	public static readonly Color32 Dots = new Color32(176, 176, 176, 255);
	public static readonly Color32 Edge = new Color32(58, 58, 58, 255);
	public static readonly Color32 Solid = new Color32(240, 240, 240, 255);
	// One background per (width, pixel count).
	private static readonly Dictionary<ValueTuple<int, int>, Color32[]> backs = new Dictionary<ValueTuple<int, int>, Color32[]>();

	private static Color32 G(byte v)
	{
		return new Color32(v, v, v, 255);
	}

	public static void Clear(Color32[] px, int w, int h)
	{
		Color32[] back;
		if (!backs.TryGetValue(new ValueTuple<int, int>(w, px.Length), out back))
		{
			back = new Color32[px.Length];
			backs[new ValueTuple<int, int>(w, px.Length)] = back;
			for (int y = 0; y < h; y++)
			{
				float dy = (y - h * 0.55f) / (h / 2f);
				for (int x = 0; x < w; x++)
				{
					float dx = (x - w / 2f) / (w / 2f);
					float t = Mathf.Clamp01((dy * dy + dx * dx) * 0.75f);
					back[y * w + x] = G((byte)Mathf.RoundToInt(24f - 15f * t));
				}
			}
		}
		Array.Copy(back, px, px.Length);
	}

	// Puts px on tex with its top `line` rows (y down) shown and the rest striped even/odd by row,
	// with an optional two-row edge at the line. Writes straight into the texture's pixel data.
	public static void Wipe(Texture2D tex, Color32[] px, int w, int h, int line, Color32 even, Color32 odd, Color32? edge = null)
	{
		int shown = line < 0 ? 0 : (line < h ? line : h);
		NativeArray<Color32> data = tex.GetPixelData<Color32>(0);
		int striped = (h - shown) * w;
		if (px.Length - striped > 0)
		{
			NativeArray<Color32>.Copy(px, striped, data, striped, px.Length - striped);
		}
		// Two rows of stripes, then doubled up to the line.
		int twoRows = w * 2;
		int first = striped < twoRows ? striped : twoRows;
		for (int i = 0; i < first; i++)
		{
			data[i] = ((h - 1 - i / w) & 1) == 0 ? even : odd;
		}
		for (int at = twoRows; at < striped; at *= 2)
		{
			NativeArray<Color32>.Copy(data, 0, data, at, at < striped - at ? at : striped - at);
		}
		if (edge.HasValue)
		{
			int top = h - 2;
			int m = shown < top ? shown : top;
			int from = (top - m) * w;
			int to = (h - m) * w;
			for (int i = from; i < to; i++)
			{
				data[i] = edge.Value;
			}
		}
	}

	public static void Frame(Color32[] px, int w, int h, int inset = 3)
	{
		Rule(px, w, h, inset, w - inset - 1, inset);
		Rule(px, w, h, inset, w - inset - 1, h - inset - 1);
		for (int y = inset; y < h - inset; y += 4)
		{
			PixelFont.Fill(px, w, h, inset, y, 1, 2, Dots);
			PixelFont.Fill(px, w, h, w - inset - 1, y, 1, 2, Dots);
		}
	}

	public static void Rule(Color32[] px, int w, int h, int x0, int x1, int y)
	{
		for (; x0 <= x1; x0 += 4)
		{
			PixelFont.Fill(px, w, h, x0, y, 2, 1, Dots);
		}
	}

	public static void Box(Color32[] px, int w, int h, int x, int y, int bw, int bh, Color32 colour)
	{
		PixelFont.Fill(px, w, h, x - 2, y, bw + 4, 1, colour);
		PixelFont.Fill(px, w, h, x - 2, y + bh - 1, bw + 4, 1, colour);
		PixelFont.Fill(px, w, h, x, y - 2, 1, bh + 4, colour);
		PixelFont.Fill(px, w, h, x + bw - 1, y - 2, 1, bh + 4, colour);
	}
}
