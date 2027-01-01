// ORIGINAL PROJECT ATTRIBUTION
// Project made by Tdiz (https://github.com/Tdiz-1). This notice must not be removed.
// Please preserve the original developer credits and attribution.
// This project contains substantial restoration, development,
// optimization, and implementation work by the credited developer.
// Future modifications and contributions should retain existing
// attribution and acknowledge the original work.

// Rebuilt from the decompiled IL2CPP build (Cpp2IL ISIL + raw ARM64), not the original source.
// The coin colours: a gold and a red text pair (light, then shade), the coin icon's four tones and the
// gold band of a coin price tag (picked: lit). Coin() draws the 7x7 pixel coin, each cell `scale` px,
// its top-left at (x, y), y down.
using UnityEngine;

public static partial class GillaBoardLook
{
	public static readonly Color32[] Gold = new Color32[] { C(255, 232, 140), C(236, 168, 40) };
	public static readonly Color32[] Red = new Color32[] { C(255, 96, 80), C(214, 24, 16) };
	// RECOVERY: kept for project callers (not in build) - the build has the four coin tones private.
	public static readonly Color32 CoinLight = C(255, 238, 160);
	public static readonly Color32 CoinBody = C(244, 186, 50);
	public static readonly Color32 CoinDark = C(190, 122, 24);
	public static readonly Color32 CoinMark = C(160, 98, 16);
	public static readonly Color32 GoldTag = C(240, 182, 48);
	public static readonly Color32 GoldTagPicked = C(255, 214, 96);

	private static Color32 C(byte r, byte g, byte b)
	{
		return new Color32(r, g, b, 255);
	}

	public static void Coin(Color32[] px, int w, int h, int x, int y, int scale = 1)
	{
		// L light, d dark rim, m the slot, '.' nothing, anything else the body.
		string[] rows = new string[]
		{
			"..ddd..",
			".dLLbd.",
			"dLbmbbd",
			"dbbmbbd",
			"dbbmbbd",
			".dbbbd.",
			"..ddd..",
		};
		for (int row = 0; row < 7; row++)
		{
			for (int col = 0; col < 7; col++)
			{
				Color32 c;
				switch (rows[row][col])
				{
					case '.': continue;
					case 'L': c = CoinLight; break;
					case 'd': c = CoinDark; break;
					case 'm': c = CoinMark; break;
					default: c = CoinBody; break;
				}
				PixelFont.Fill(px, w, h, x + col * scale, y + row * scale, scale, scale, c);
			}
		}
	}
}
