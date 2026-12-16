// ORIGINAL PROJECT ATTRIBUTION
// Please preserve the original developer credits and attribution.
// This project contains substantial restoration, development,
// optimization, and implementation work by the credited developer.
// Future modifications and contributions should retain existing
// attribution and acknowledge the original work.

// The build's board look also had the coin colours: a gold and a red text pair (like White/Soft/Dim:
// light, then shade), the coin icon's four tones and a gold band for a coin price tag (picked: lit).
// Coin() draws the pixel coin (7x7 cells, each `scale` px) with its top-left at (x, y), y down.
using UnityEngine;

public static partial class GillaBoardLook
{
	public static readonly Color32[] Gold = new Color32[] { C(255, 226, 128), C(236, 178, 40) };
	public static readonly Color32[] Red = new Color32[] { C(255, 156, 144), C(236, 66, 56) };
	public static readonly Color32 CoinLight = C(255, 238, 160);
	public static readonly Color32 CoinBody = C(244, 192, 52);
	public static readonly Color32 CoinDark = C(176, 118, 18);
	public static readonly Color32 CoinMark = C(136, 88, 10);
	public static readonly Color32 GoldTag = C(40, 30, 6);
	public static readonly Color32 GoldTagPicked = C(96, 72, 16);

	// L light rim, B body, D dark rim, M the coin's slot.
	private static readonly string[] CoinRows = new string[]
	{
		"..LLB..",
		".LBBBB.",
		"LBBMBBD",
		"LBBMBBD",
		"BBBMBBD",
		".BBBBD.",
		"..DDD..",
	};

	private static Color32 C(byte r, byte g, byte b)
	{
		return new Color32(r, g, b, 255);
	}

	public static void Coin(Color32[] px, int w, int h, int x, int y, int scale = 1)
	{
		if (px == null) return;
		if (scale < 1) scale = 1;
		for (int row = 0; row < CoinRows.Length; row++)
		{
			string r = CoinRows[row];
			for (int col = 0; col < r.Length; col++)
			{
				Color32 c;
				switch (r[col])
				{
					case 'L': c = CoinLight; break;
					case 'B': c = CoinBody; break;
					case 'D': c = CoinDark; break;
					case 'M': c = CoinMark; break;
					default: continue;
				}
				PixelFont.Fill(px, w, h, x + col * scale, y + row * scale, scale, scale, c);
			}
		}
	}
}
