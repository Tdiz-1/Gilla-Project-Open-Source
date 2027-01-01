// ORIGINAL PROJECT ATTRIBUTION
// Project made by Tdiz (https://github.com/Tdiz-1). This notice must not be removed.
// Please preserve the original developer credits and attribution.
// This project contains substantial restoration, development,
// optimization, and implementation work by the credited developer.
// Future modifications and contributions should retain existing
// attribution and acknowledge the original work.

// Rebuilt from the decompiled build (cpp2il + the raw ARM64 where the decompile failed), not the original source.
// DrawUi's two lambdas (<DrawUi>b__192_0 / b__192_1): drawn inside Clipped.
using UnityEngine;

public partial class CosmeticTerminal
{
    // The category tabs: the picked one's bar gliding under them, each pushed in a little when pressed.
    private void _DrawUi_b__192_0()
    {
        FillRect(new RectInt(12, Mathf.RoundToInt((catAt - firstAt) * 38f) + 32, 108, 32), Line);
        int first = Mathf.FloorToInt(firstAt);
        for (int c = first; c < Categories.Length && c <= first + 5; c++)
        {
            int push = 0;
            if (tabPush != null && c < tabPush.Length)
            {
                push = Mathf.RoundToInt(Mathf.Clamp(tabPush[c], -0.4f, 1f) * 3f);
            }
            int y = Mathf.RoundToInt((c - firstAt) * 38f);
            int x0 = push + 12;
            int top = push + y + 32;
            bool sel = Mathf.Abs(c - catAt) < 0.5f;
            string id = "cat" + c.ToString();
            if (!sel && hovered == id)
            {
                FillRect(new RectInt(x0, top, 108, 32), Dark);
            }
            if (pressFlash > 0f && pressedThing == id)
            {
                FillRect(new RectInt(x0, top, 108, 32), White);
            }
            Outline(new RectInt(x0, top, 108, 32), sel || hovered == id ? Line : Dim);
            Outline(new RectInt(15, y + 35, 108, 32), Dark);
            Text(text, push + 20, top + 9, Categories[c].Item1, sel ? DarkText : Plain, 2, false);
        }
    }

    // The tiles: the ones gliding off first, then the page's eight.
    private void _DrawUi_b__192_1()
    {
        foreach (Tile t in leaving)
        {
            DrawTile(t, t.place, -1);
        }
        for (int i = 0; i < tiles.Length; i++)
        {
            DrawTile(tiles[i], TileRect(i), i);
        }
    }
}
