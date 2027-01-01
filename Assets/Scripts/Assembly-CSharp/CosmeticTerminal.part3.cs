// ORIGINAL PROJECT ATTRIBUTION
// Project made by Tdiz (https://github.com/Tdiz-1). This notice must not be removed.
// Please preserve the original developer credits and attribution.
// This project contains substantial restoration, development,
// optimization, and implementation work by the credited developer.
// Future modifications and contributions should retain existing
// attribution and acknowledge the original work.

// Rebuilt from the decompiled build (cpp2il + the raw ARM64 where the decompile failed), not the original source.
using System;
using UnityEngine;

public partial class CosmeticTerminal
{
    static CosmeticTerminal()
    {
        BaseMap = Shader.PropertyToID("_BaseMap");
        Categories = new ValueTuple<string, CosmeticSlot>[]
        {
            new ValueTuple<string, CosmeticSlot>("SAVED", (CosmeticSlot)253),
            new ValueTuple<string, CosmeticSlot>("BUNDLES", (CosmeticSlot)255),
            new ValueTuple<string, CosmeticSlot>("SKINS", CosmeticSlot.Skin),
            new ValueTuple<string, CosmeticSlot>("TOYS", CosmeticSlot.Toy),
            new ValueTuple<string, CosmeticSlot>("HATS", CosmeticSlot.Head),
            new ValueTuple<string, CosmeticSlot>("FACE", CosmeticSlot.Face),
            new ValueTuple<string, CosmeticSlot>("EYES", CosmeticSlot.Eyes),
            new ValueTuple<string, CosmeticSlot>("CLOTHING", CosmeticSlot.Body),
            new ValueTuple<string, CosmeticSlot>("BACK", CosmeticSlot.Back),
            new ValueTuple<string, CosmeticSlot>("NAME TAG", (CosmeticSlot)254),
            new ValueTuple<string, CosmeticSlot>("MONSTERS", (CosmeticSlot)252),
            new ValueTuple<string, CosmeticSlot>("M. SKINS", (CosmeticSlot)251),
        };
        Filters = new string[] { "SHOW: ALL", "SHOW: OWNED", "SHOW: SHOP" };
        ShowRect = new RectInt(150, 4, 120, 18);
        UpRect = new RectInt(382, 28, 16, 46);
        DownRect = new RectInt(382, 196, 16, 46);
        CartRect = new RectInt(404, 6, 100, 104);
        WalletRect = new RectInt(404, 114, 100, 32);
        ButtonRect = new RectInt(404, 158, 100, 88);
        Black = C(6, 6, 6);
        Scan = C(13, 13, 13);
        Line = GillaBoardLook.Solid;
        Dim = C(96, 96, 96);
        Dark = C(40, 40, 40);
        Bright = C(255, 255, 255);
        White = C(255, 255, 255);
        Warn = C(150, 150, 150);
        Grey = C(70, 70, 70);
        Coin = C(232, 232, 232);
        Plain = GillaBoardLook.Soft;
        Picked = GillaBoardLook.White;
        DimText = GillaBoardLook.Dim;
        Warning = GillaBoardLook.Dim;
        DarkText = new Color32[] { Black, Black };
    }

    private void DrawUi()
    {
        bool ready;
        GillaBoardLook.Frame(px, 512, 256, 3);
        Text(title, 10, 6, "GILLA-LAB", Plain, 2, false);
        Text(text, ShowRect.x + 6, ShowRect.y + 5, "CHANGER", DimText, 1, false);

        // The tabs, and the bar beside them (where the drum's turned to).
        Clipped(new RectInt(10, 30, 116, 190), _DrawUi_b__192_0);
        int n = Mathf.Max(Categories.Length, 5);
        int thumb = Mathf.Max(920 / n, 8);
        FillRect(new RectInt(4, Mathf.RoundToInt(barAt * (184 - thumb)) + 32, 3, thumb), Line);

        // The tiles.
        Clipped(new RectInt(131, 27, 248, 216), _DrawUi_b__192_1);
        if (shown.Count == 0)
        {
            if (IsMonsterSkins(category))
            {
                if (GillaMonsterSkins.Known)
                {
                    Text(text, 256, 112, "NO MONSTER SKINS YET", Plain, 1, true);
                    Text(text, 256, 126, "BUY THEM AT THE SKIN SHOP", DimText, 1, true);
                }
                else
                {
                    Text(text, 256, 112, "CHECKING YOUR SKINS...", Plain, 1, true);
                }
            }
            else if (!IsSaved(category) && !IsMonsters(category))
            {
                Text(text, 256, 112, "NOTHING OWNED YET", Plain, 1, true);
                Text(text, 256, 126, "BUY THEM ON THE STANDS", DimText, 1, true);
            }
        }

        if (MaxScroll() >= 1)
        {
            Button(UpRect, "", "up", 1);
            Arrow(UpRect, true);
            Button(DownRect, "", "down", 1);
            Arrow(DownRect, false);
            Text(text, UpRect.x + 8, 112, (scroll + 1).ToString() ?? "", Plain, 1, true);
            Text(text, UpRect.x + 8, 122, "/", Plain, 1, true);
            Text(text, UpRect.x + 8, 132, (MaxScroll() + 1).ToString() ?? "", Plain, 1, true);
        }

        // YOUR STUFF: how this tab works.
        Outline(CartRect, Dim);
        Text(text, CartRect.x + 6, CartRect.y + 5, "YOUR STUFF", Plain, 1, false);
        string[] lines;
        if (IsSaved(category))
        {
            lines = new string[] { "PICK SAVE", "OUTFIT, HOLD", "THE BUTTON TO", "KEEP YOUR LOOK.", "PICK ONE TO", "WEAR IT. TAP X", "TWICE TO DELETE" };
        }
        else if (IsMonsters(category))
        {
            lines = new string[] { "PICK A MONSTER,", "HOLD THE BUTTON", "TO EQUIP IT.", "", "PLAY AS IT IN", "BE THE MONSTER.", "FREE." };
        }
        else if (IsMonsterSkins(category))
        {
            lines = new string[] { "PICK A SKIN,", "HOLD THE BUTTON", "TO WEAR IT ON", "ITS MONSTER.", "", "NEW ONES AT", "THE SKIN SHOP." };
        }
        else
        {
            lines = new string[] { "PICK ONE YOU", "OWN, THEN", "HOLD THE BUTTON", "TO WEAR IT.", "", "BUY MORE ON", "THE STANDS." };
        }
        int ly = 20;
        for (int i = 0; i < lines.Length; i++)
        {
            Text(text, CartRect.x + 6, CartRect.y + ly, lines[i], i < 4 ? Plain : DimText, 1, false);
            ly += 11;
        }

        // The wallet.
        Outline(WalletRect, Line);
        CoinIcon(WalletRect.x + 6, WalletRect.y + 5);
        Text(text, WalletRect.x + 17, WalletRect.y + 5, Fit(Coins.ArcSwing, WalletRect.width - 22, 1), GillaBoardLook.Gold, 1, false);
        BoltIcon(WalletRect.x + 6, WalletRect.y + 19);
        Text(text, WalletRect.x + 17, WalletRect.y + 19, Fit(Coins.PhaseOutline, WalletRect.width - 22, 1), Plain, 1, false);

        // The hold button (pushed in while it's held).
        string action = ButtonAction(out ready);
        bool held = (down[0] && downOn[0] == "button") || (down[1] && downOn[1] == "button")
            || (mouseDown && hovered == "button");
        RectInt r = held
            ? new RectInt(ButtonRect.x + 2, ButtonRect.y + 2, ButtonRect.width - 2, ButtonRect.height - 2)
            : ButtonRect;
        int fill = Mathf.RoundToInt(holdFill * r.width);
        if (ready)
        {
            if (holdFill > 0f)
            {
                FillRect(new RectInt(r.x, r.y, fill, r.height), Dim);
            }
            Outline(r, Line);
        }
        else
        {
            Outline(r, action == "NEED MORE" ? Warn : Grey);
        }
        Outline(new RectInt(r.x + 2, r.y + 2, r.width - 4, r.height - 4), ready ? Dim : Dark);
        Color32[] cols;
        if (ready) cols = Plain;
        else if (action == "NEED MORE") cols = Warning;
        else cols = new Color32[] { Grey, Grey };
        int cx = r.x + r.width / 2;
        Text(text, cx, r.y + 26, action, cols, 2, true);
        if (ready)
        {
            Text(text, cx, r.y + 56, "HOLD", Plain, 1, true);
        }

        if (banner > 0f)
        {
            FillRect(new RectInt(142, 112, 222, 24), Black);
            Outline(new RectInt(142, 112, 222, 24), bannerBad ? Warn : Line);
            Text(text, 253, 118, bannerText, bannerBad ? Warning : Plain, 2, true);
        }
    }

    // A cosmetic's (or bundle's) tile: its outline, its name, and WORN / OWNED or its price tag.
    private void DrawTile(Tile t, RectInt place, int i)
    {
        if (!Has(t)) return;
        RectInt r = new RectInt(Mathf.RoundToInt(t.at.x) + place.x, Mathf.RoundToInt(t.at.y) + place.y, place.width, place.height);
        if (t.title >= 1)
        {
            TitleTile(t, r, i);
            return;
        }
        if (t.outfit >= 0)
        {
            OutfitTile(t, r, i);
            return;
        }
        if (t.skin >= 1)
        {
            SkinTile(t, r, i);
            return;
        }
        if (t.monster >= 1)
        {
            MonsterTile(t, r, i);
            return;
        }

        CosmeticCatalog.Entry e = CosmeticCatalog.Of(t.id);
        CosmeticCatalog.Bundle b = LabBundle(t.bundle);
        bool sel;
        bool own;
        bool wearing;
        if (b != null)
        {
            sel = t.bundle == pickedBundle;
            own = Coins.TurnCurve(b);
            wearing = CosmeticCatalog.IdsOf(b).TrueForAll(Cosmetics.IsWearing);
        }
        else
        {
            sel = t.id == picked;
            own = Coins.PruneNode(t.id);
            wearing = Cosmetics.IsWearing(t.id);
        }
        TileOutline(r, Elastic(t.pop), sel, hovered == "tile" + i.ToString());
        // RECOVERY: unsure — the build reads the entry's label unguarded (no entry and no bundle would throw)
        if (b == null && e == null) return;

        string[] lines = Wrap(b != null ? b.label : e.label, r.width - 4);
        int cx = r.x + r.width / 2;
        int bottom = r.y + r.height;
        for (int j = 0; j < lines.Length; j++)
        {
            Text(text, cx, bottom - 20 - (lines.Length - 1 - j) * 9, lines[j], sel ? Picked : Plain, 1, true);
        }
        if (own)
        {
            Text(text, cx, bottom - 10, wearing ? "WORN" : "OWNED", wearing ? Picked : Plain, 1, true);
            return;
        }

        int price = b != null ? Coins.PickGap(b) : e.price;
        string s = price.ToString("N0");
        int bw = text != null ? text.Measure(s, 1) + 14 : 40;
        Color32 col;
        if (b != null)
        {
            col = sel ? GillaBoardLook.GoldTagPicked : GillaBoardLook.GoldTag;
        }
        else
        {
            col = cart[(int)e.slot] == t.id ? GillaBoardLook.GoldTagPicked : GillaBoardLook.GoldTag;
        }
        int bx = cx - bw / 2;
        FillRect(new RectInt(bx, bottom - 11, bw, 10), col);
        CoinIcon(bx + 2, bottom - 10);
        Text(text, bx + 11, bottom - 9, s, DarkText, 1, false);
    }

    // Draws, then puts back everything outside clip as it was.
    private void Clipped(RectInt clip, Action draw)
    {
        if (underneath == null || underneath.Length != px.Length)
        {
            underneath = new Color32[px.Length];
        }
        Array.Copy(px, underneath, px.Length);
        draw();
        int yMax = clip.yMax;
        int xMax = clip.xMax;
        for (int row = 0; row < 256; row++)
        {
            int start = (255 - row) * 512;
            if (row < clip.yMin || row >= yMax)
            {
                Array.Copy(underneath, start, px, start, 512);
            }
            else
            {
                Array.Copy(underneath, start, px, start, clip.xMin);
                Array.Copy(underneath, start + xMax, px, start + xMax, 512 - xMax);
            }
        }
    }

    // A tile's box, grown from its middle as it pops in, with corner brackets.
    private void TileOutline(RectInt r, float k, bool sel, bool hover)
    {
        Color32 c = sel ? Bright : (hover ? Line : Dim);
        int hw = Mathf.RoundToInt(r.width * 0.5f * Mathf.Clamp01(k));
        int hh = Mathf.RoundToInt(r.height * 0.5f * Mathf.Clamp01(k));
        int bw = hw * 2;
        if (bw - 2 < 0) return;
        int bh = hh * 2;
        if (bh - 2 < 0) return;
        int rx = r.x + r.width / 2 - hw;
        int ry = r.y + r.height / 2 - hh;
        RectInt box = new RectInt(rx, ry, bw, bh);
        Outline(box, c);
        if (sel)
        {
            Outline(new RectInt(rx + 1, ry + 1, bw - 2, bh - 2), Bright);
        }
        ValueTuple<int, int, int, int>[] corners = new ValueTuple<int, int, int, int>[]
        {
            new ValueTuple<int, int, int, int>(rx, ry, 1, 1),
            new ValueTuple<int, int, int, int>(box.xMax - 1, ry, -1, 1),
            new ValueTuple<int, int, int, int>(rx, box.yMax - 1, 1, -1),
            new ValueTuple<int, int, int, int>(box.xMax - 1, box.yMax - 1, -1, -1),
        };
        foreach (ValueTuple<int, int, int, int> corner in corners)
        {
            int ax = corner.Item1;
            int ay = corner.Item2;
            for (int s = 0; s < 5; s++)
            {
                Color32 cc = sel ? Bright : Line;
                Set(ax, corner.Item2, cc);
                Set(corner.Item1, ay, cc);
                ax += corner.Item3;
                ay += corner.Item4;
            }
        }
    }

    // A NAME TAG tile: the tag in its colours, your name under it, and EQUIP / WORN / LOCKED.
    private void TitleTile(Tile t, RectInt r, int i)
    {
        bool sel = pickedTitle == t.title;
        bool mayWear = NameTitles.MayWear(t.title);
        int worn = NameTitles.Worn;
        TileOutline(r, Elastic(t.pop), sel, hovered == "tile" + i.ToString());
        Color32 c = NameTitles.Colour(t.title);
        string[] words = NameTitles.Label(t.title).Split(' ');
        int boxH = words.Length * 10 + 16;
        int top = r.y + (r.height - words.Length * 10 - 28) / 2;
        FillRect(new RectInt(r.x + 4, top, r.width - 8, boxH), C(10, 10, 10));
        Outline(new RectInt(r.x + 4, top, r.width - 8, boxH), c);
        int cx = r.x + r.width / 2;
        int ly = top + 4;
        for (int j = 0; j < words.Length; j++)
        {
            Text(text, cx, ly, Fit(words[j], r.width - 10, 1), new Color32[] { NameTitles.Light(t.title), c }, 1, true);
            ly += 10;
        }
        int bottom = Mathf.Max(top, top + boxH);
        string name = Fit(GillaName.Current.ToUpperInvariant(), r.width - 10, 1);
        Text(text, cx, bottom - 12, name, new Color32[] { White, White }, 1, true);
        string label;
        Color32[] cols;
        if (mayWear)
        {
            if (worn == t.title)
            {
                label = "WORN";
                cols = Picked;
            }
            else
            {
                label = "EQUIP";
                cols = Plain;
            }
        }
        else
        {
            label = "LOCKED";
            cols = new Color32[] { Grey, Grey };
        }
        Text(text, cx, r.y + r.height - 10, label, cols, 1, true);
    }

    // The reboot after buying: bands of the screen slip sideways with sparks, brightest at first.
    private void Glitch(float k)
    {
        System.Random rng = new System.Random((int)(k * 40f));
        int bands = Mathf.RoundToInt(14f - Mathf.Clamp01(k) * 14f);
        for (int b = 0; b < bands; b++)
        {
            int y0 = rng.Next(256);
            int end = Mathf.Min(rng.Next(2, 9) + y0, 256);
            int shift = rng.Next(-24, 25);
            for (int y = y0; y < end; y++)
            {
                Color32[] row = new Color32[512];
                Array.Copy(px, (255 - y) * 512, row, 0, 512);
                for (int x = 0; x < 512; x++)
                {
                    int src = (x - shift) % 512;
                    if (src < 0) src += 512;
                    Color32 c = row[src];
                    if (rng.Next(5) == 0) c = Line;
                    px[(255 - y) * 512 + x] = c;
                }
            }
        }
        if (k >= 0.12f) return;
        for (int i = 0; i < px.Length; i++)
        {
            px[i] = Color32.Lerp(px[i], White, 0.6f);
        }
    }

    private void Button(RectInt r, string label, string id, int scale)
    {
        if (hovered == id)
        {
            FillRect(r, Dark);
        }
        if (pressFlash > 0f && pressedThing == id)
        {
            FillRect(r, White);
        }
        Outline(r, hovered == id ? Line : Dim);
        if (label.Length > 0)
        {
            Text(text, r.x + r.width / 2, r.y + 5, label, Plain, scale, true);
        }
    }

    private void Arrow(RectInt r, bool up)
    {
        int cy = r.y + r.height / 2;
        for (int s = 0; s < 5; s++)
        {
            int y = up ? cy + s - 2 : cy - s + 2;
            FillRect(new RectInt(r.x + r.width / 2 - s, y, 1 + 2 * s, 1), Line);
        }
    }

    private void BoltIcon(int x, int y)
    {
        string[] rows = new string[] { "..###..", ".#####.", "##LLL##", "#LL.LL#", "##LLL##", ".#####.", "..###.." };
        for (int row = 0; row < 7; row++)
        {
            for (int col = 0; col < 7; col++)
            {
                if (rows[row][col] == '#')
                {
                    Set(x + col, row + y, C(150, 150, 150));
                }
                else if (rows[row][col] == 'L')
                {
                    Set(x + col, row + y, C(215, 215, 215));
                }
            }
        }
    }

    private void CoinIcon(int x, int y)
    {
        GillaBoardLook.Coin(px, 512, 256, x, y, 1);
    }

    // At most two lines: split at the space nearest past its middle, each cut to fit.
    private string[] Wrap(string s, int width)
    {
        if (text != null && text.Measure(s, 1) > width)
        {
            int mid = Mathf.Min(s.Length / 2 + 3, s.Length - 1);
            int cut = s.LastIndexOf(' ', mid);
            if (cut > 0 || (cut = s.IndexOf(' ')) > 0)
            {
                return new string[] { Fit(s.Substring(0, cut), width, 1), Fit(s.Substring(cut + 1), width, 1) };
            }
        }
        return new string[] { Fit(s, width, 1) };
    }

    private string Fit(string s, int width, int scale)
    {
        if (text == null) return s;
        while (s.Length >= 2 && text.Measure(s, scale) > width)
        {
            s = s.Substring(0, s.Length - 1);
        }
        return s;
    }

    private void Text(ScreenFont font, int x, int y, string s, Color32[] colours, int scale, bool centred = false)
    {
        if (font == null || string.IsNullOrEmpty(s)) return;
        ScreenFont.Style style = new ScreenFont.Style();
        style.scale = scale;
        style.colours = colours;
        if (centred)
        {
            font.DrawCentred(px, 512, 256, x, y, s, style);
        }
        else
        {
            font.Draw(px, 512, 256, x, y, s, style);
        }
    }

    private void Set(int x, int y, Color32 c)
    {
        if (y < 256 && x < 512 && (y | x) >= 0)
        {
            px[(255 - y) * 512 + x] = c;
        }
    }

    private void FillRect(RectInt r, Color32 c)
    {
        for (int y = r.yMin; y < r.yMax; y++)
        {
            for (int x = r.xMin; x < r.xMax; x++)
            {
                Set(x, y, c);
            }
        }
    }

    private void Outline(RectInt r, Color32 c)
    {
        int xMax = r.xMax;
        int yMax = r.yMax;
        for (int x = r.xMin; x < xMax; x++)
        {
            Set(x, r.y, c);
            Set(x, yMax - 1, c);
        }
        for (int y = r.yMin; y < yMax; y++)
        {
            Set(r.x, y, c);
            Set(xMax - 1, y, c);
        }
    }

    private static RectInt TileRect(int i)
    {
        return new RectInt((i & 3) * 62 + 132, (i >> 2) * 108 + 28, 58, 104);
    }

    private static bool Inside(RectInt r, Vector2Int p)
    {
        return p.x >= r.xMin && p.x < r.xMax && p.y >= r.yMin && p.y < r.yMax;
    }

    private Vector2 Size
    {
        get
        {
            Vector3 s = screen.transform.lossyScale;
            return new Vector2(s.x, s.y);
        }
    }

    private Vector2Int ToPixel(Vector3 local)
    {
        Vector2 size = Size;
        return new Vector2Int(
            Mathf.FloorToInt((local.x / size.x + 0.5f) * 512f),
            Mathf.FloorToInt((0.5f - local.y / size.y) * 256f));
    }

    private Vector3 ToLocal(Vector2Int p)
    {
        Vector2 size = Size;
        return new Vector3(((p.x + 0.5f) / 512f - 0.5f) * size.x, (0.5f - (p.y + 0.5f) / 256f) * size.y, 0f);
    }

    private Vector3 ToLocal(Vector2 p)
    {
        Vector2 size = Size;
        return new Vector3(((p.x + 0.5f) / 512f - 0.5f) * size.x, (0.5f - (p.y + 0.5f) / 256f) * size.y, 0f);
    }

    private void Play(AudioClip clip, float volume)
    {
        if (clip != null)
        {
            Sfx.Play(new AudioClip[] { clip }, screen.transform.position, volume, 0.97f, 1.03f);
        }
    }
}
