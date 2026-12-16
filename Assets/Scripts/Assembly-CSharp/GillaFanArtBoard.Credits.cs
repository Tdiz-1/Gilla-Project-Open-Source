// ORIGINAL PROJECT ATTRIBUTION
// Please preserve the original developer credits and attribution.
// This project contains substantial restoration, development,
// optimization, and implementation work by the credited developer.
// Future modifications and contributions should retain existing
// attribution and acknowledge the original work.

// The build's fan art board also credited each picture's artist: every piece has a name (its file's)
// and a credit read off it (CreditOf: "Sunset by Koko" -> "BY KOKO"), written in ink on the print's
// paper under the art (Layout with a caption leaves that strip). The board in Main has prints without
// a credit strip and its pictures are "Fan Art 1..3" (no credit in the name), so there nothing more
// is drawn; a print with a "Credit" plate (a renderer child of the print) gets its credit on it.
using System.Collections.Generic;
using UnityEngine;

public partial class GillaFanArtBoard
{
	// The pictures' names (their files') and the credits read off them, in the pieces' order.
	[System.NonSerialized] public string[] names = new string[0];
	[System.NonSerialized] public string[] credits = new string[0];
	// What a credit is written in, on the paper.
	public static readonly Color32 Ink = new Color32(0x2A, 0x27, 0x22, 0xFF);

	private const float CreditPx = 400f;
	private const int CreditScale = 1;

	// The prints laid out as Layout(sizes, area), with `caption` (m) left under each picture's art for its
	// credit (the paper reaching down over it).
	public static Print[] Layout(Vector2[] sizes, Vector2 area, float caption)
	{
		if (caption <= 0f) return Layout(sizes, area);
		int n = sizes == null ? 0 : sizes.Length;
		Print[] prints = new Print[n];
		if (n == 0) return prints;

		float[] aspect = new float[n];
		float total = 0f;
		for (int i = 0; i < n; i++)
		{
			float a = 1f;
			if (sizes[i].y > 0f) a = sizes[i].x / sizes[i].y;
			aspect[i] = a;
			total += a;
		}
		int split = n;
		if (n > 3)
		{
			float left = 0f;
			float best = float.MaxValue;
			for (int k = 1; k < n; k++)
			{
				left += aspect[k - 1];
				float diff = Mathf.Abs(left - (total - left));
				if (diff < best)
				{
					best = diff;
					split = k;
				}
			}
		}

		int rows = split < n ? 2 : 1;
		float areaW = area.x - 2f * InsetX;
		float rowH = (area.y - 2f * InsetY - (rows - 1) * RowGap) / rows;
		for (int r = 0; r < rows; r++)
		{
			int from = r == 0 ? 0 : split;
			int to = r == 0 ? split : n;
			int count = to - from;
			float sum = 0f;
			for (int i = from; i < to; i++) sum += aspect[i];
			float gaps = (count - 1) * Gap;
			float h = Fit(from, to, aspect, areaW);
			if (h > rowH - 2f * Border - caption) h = rowH - 2f * Border - caption;
			if (h < 0.01f) h = 0.01f;

			float paperH = h + 2f * Border + caption;
			float y = (rowH + RowGap) * r + InsetY + (rowH - paperH) * 0.5f;
			float x = (areaW - (count * (2f * Border) + gaps + sum * h)) * 0.5f + InsetX;
			for (int i = from; i < to; i++)
			{
				float artW = h * aspect[i];
				float paperW = artW + 2f * Border;
				prints[i].paper = new Rect(x, y, paperW, paperH);
				// y grows down the board: the art at the top of the paper, the credit under it.
				prints[i].art = new Rect(x + Border, y + Border, artW, h);
				prints[i].credit = new Rect(x + Border, y + Border + h, artW, caption);
				x += paperW + Gap;
			}
		}
		return prints;
	}

	// The art's height that fills a row's width (pieces from..to-1).
	private static float Fit(int from, int to, float[] aspect, float areaW)
	{
		int count = to - from;
		float sum = 0f;
		for (int i = from; i < to; i++) sum += aspect[i];
		if (sum <= 0f) return 0f;
		return (areaW - (count - 1) * Gap - count * (2f * Border)) / sum;
	}

	// The artist's credit in a picture's file name ("BY NAME"), or "" for none. Read: "... by Name",
	// "... - Name", "Name's ...", "@name ..."; numbers and "fan art" alone aren't a name.
	public static string CreditOf(string fileName)
	{
		if (string.IsNullOrEmpty(fileName)) return "";
		string s = fileName;
		int slash = Mathf.Max(s.LastIndexOf('/'), s.LastIndexOf('\\'));
		if (slash >= 0) s = s.Substring(slash + 1);
		int dot = s.LastIndexOf('.');
		if (dot > 0) s = s.Substring(0, dot);
		s = s.Replace('_', ' ').Trim();

		string who = null;
		string lower = s.ToLowerInvariant();
		int by = lower.LastIndexOf(" by ");
		if (by >= 0) who = s.Substring(by + 4);
		else if (lower.StartsWith("by ")) who = s.Substring(3);
		else
		{
			int at = s.IndexOf('@');
			if (at >= 0)
			{
				int end = s.IndexOf(' ', at);
				who = end > at ? s.Substring(at + 1, end - at - 1) : s.Substring(at + 1);
			}
			else
			{
				int dash = s.LastIndexOf(" - ");
				if (dash >= 0) who = s.Substring(dash + 3);
				else
				{
					int apos = lower.IndexOf("'s ");
					if (apos > 0) who = s.Substring(0, apos);
				}
			}
		}
		if (who == null) return "";
		who = who.Trim().Trim('-', '(', ')', '[', ']').Trim();
		if (who.Length == 0) return "";
		bool letters = false;
		for (int i = 0; i < who.Length; i++)
		{
			if (char.IsLetter(who[i]))
			{
				letters = true;
				break;
			}
		}
		if (!letters || who.ToLowerInvariant() == "fan art") return "";
		if (who.Length > 24) who = who.Substring(0, 24);
		return "BY " + who.ToUpperInvariant();
	}

	// Names and credits from the pieces, and a credit on any print that has a plate for it.
	private void Credits()
	{
		int n = pieces == null ? 0 : pieces.Length;
		if (names == null || names.Length != n) names = new string[n];
		if (credits == null || credits.Length != n) credits = new string[n];
		for (int i = 0; i < n; i++)
		{
			names[i] = pieces[i] != null ? pieces[i].name : "";
			credits[i] = CreditOf(names[i]);
		}
		if (arts == null) return;
		Color32[] ink = new Color32[] { Ink, Ink };
		for (int i = 0; i < arts.Length && i < n; i++)
		{
			Renderer plate = CreditPlate(arts[i]);
			if (plate == null) continue;
			if (string.IsNullOrEmpty(credits[i]))
			{
				plate.enabled = false;
				continue;
			}
			plate.enabled = true;
			Texture tex = Words(plate.transform.lossyScale, credits[i], Paper, ink, CreditPx, CreditScale, 8);
			Show(plate, tex);
		}
	}

	private static Renderer CreditPlate(Renderer art)
	{
		if (art == null) return null;
		Transform print = art.transform.parent;
		if (print == null) return null;
		Transform t = print.Find("Credit");
		return t != null ? t.GetComponent<Renderer>() : null;
	}
}
