// ORIGINAL PROJECT ATTRIBUTION
// Project made by Tdiz (https://github.com/Tdiz-1). This notice must not be removed.
// Please preserve the original developer credits and attribution.
// This project contains substantial restoration, development,
// optimization, and implementation work by the credited developer.
// Future modifications and contributions should retain existing
// attribution and acknowledge the original work.

// Rebuilt from the decompiled build (cpp2il + the raw ARM64 where the decompile failed), not the original source.
// The GILLA-LAB tabs: SAVED (GillaOutfits: the SAVE tile, then up to 8 saved looks) and MONSTERS (the
// monsters you can play as), and the springs the tiles and tabs move on.
using System;
using UnityEngine;
using UnityEngine.Rendering;

public partial class CosmeticTerminal
{
    private static bool IsSaved(int c)
    {
        return Categories[c].Item2 == (CosmeticSlot)253;
    }

    private static bool IsMonsters(int c)
    {
        return Categories[c].Item2 == (CosmeticSlot)252;
    }

    // The monster you play as now (Grinner when none's picked).
    private static int MonsterNow
    {
        get { return MonsterChoice.NumberOr("Grinner"); }
    }

    private bool IsPicked(Tile t)
    {
        if (t.outfit >= 0) return t.outfit == pickedOutfit;
        if (t.skin > 0) return t.skin == pickedSkin;
        if (t.monster > 0) return t.monster == pickedMonster;
        if (t.title > 0) return t.title == pickedTitle;
        if (t.bundle >= 0) return t.bundle == pickedBundle;
        if (t.id == 0) return false;
        return t.id == picked;
    }

    private void PickOutfit(int k)
    {
        int prev = pickedOutfit;
        ClearPick();
        if (prev != k)
        {
            pickedOutfit = k;
        }
        foreach (Tile t in tiles)
        {
            if (t.outfit == k) t.pop = 0.6f;
        }
        UpdateTryOn();
        dirty = true;
    }

    // A saved outfit's X: the first press arms it, a second within 3 s deletes the outfit.
    private void DeleteOutfit(int k)
    {
        if (k < 1) return;
        if (deleteArmed == k && Time.time - armedAt <= 3f)
        {
            GillaOutfits.FillGridBeam(k - 1);
            ClearPick();
            Banner("OUTFIT DELETED", false);
            Play(equipSound, 0.6f);
            Refill();
            SyncDrum();
            return;
        }
        deleteArmed = k;
        armedAt = Time.time;
        Banner("X AGAIN TO DELETE", true);
        Play(errorSound, 0.4f);
    }

    private void PickMonster(int m)
    {
        int prev = pickedMonster;
        ClearPick();
        if (prev != m)
        {
            pickedMonster = m;
        }
        foreach (Tile t in tiles)
        {
            if (t.monster == m) t.pop = 0.6f;
        }
        UpdateTryOn();
        dirty = true;
    }

    // A monster's (posed) model on its tile, its feet a little below the middle.
    private GameObject FillMonster(Tile t, int number)
    {
        MonsterDisplay md = MonsterDisplay.Make(MonsterCatalog.Of(number), false);
        if (md == null) return null;
        GameObject go = md.gameObject;
        Bounds bounds = MonsterDisplay.Posed(go);
        Vector3 sz = bounds.size;
        float max = Mathf.Max(Mathf.Max(sz.x, sz.y), Mathf.Max(sz.z, 0.02f));
        Vector3 pos = go.transform.position;
        GameObject model = new GameObject("Model");
        model.transform.SetParent(t.root.transform, false);
        model.transform.localPosition = Vector3.down * (Size.y / 256f * 12f);
        go.transform.SetParent(model.transform, false);
        go.transform.localRotation = Quaternion.identity;
        float scale = 0.1f / max;
        go.transform.localScale = Vector3.one * scale;
        go.transform.localPosition = -(bounds.center - pos) * scale;
        foreach (Renderer r in go.GetComponentsInChildren<Renderer>())
        {
            r.shadowCastingMode = ShadowCastingMode.Off;
        }
        t.model = model;
        return go;
    }

    private void PushTab(int c)
    {
        if (tabPush == null || tabPush.Length != Categories.Length)
        {
            tabPush = new float[Categories.Length];
            tabPushV = new float[Categories.Length];
        }
        tabPush[c] = 1f;
        tabPushV[c] = 0f;
    }

    private void Tabs(float dt)
    {
        if (tabPush == null) return;
        float step = Mathf.Min(dt, 0.05f);
        for (int i = 0; i < tabPush.Length; i++)
        {
            if (tabPushV == null || i >= tabPushV.Length) return;
            if (tabPush[i] == 0f && tabPushV[i] == 0f) continue;
            tabPushV[i] += step * (tabPushV[i] * -20f + tabPush[i] * -400f);
            tabPush[i] += step * tabPushV[i];
            if (Mathf.Abs(tabPush[i]) < 0.01f && Mathf.Abs(tabPushV[i]) < 0.05f)
            {
                tabPush[i] = 0f;
                tabPushV[i] = 0f;
            }
            dirty = true;
        }
    }

    // A damped spring (w: its stiffness, z: its damping ratio), stepped at most 0.05 s.
    private static void Spring(ref float p, ref float v, float target, float w, float z, float dt)
    {
        float step = Mathf.Min(dt, 0.05f);
        v += step * (z * -2f * w * v - w * w * (p - target));
        p += step * v;
    }

    private static void Spring2(ref Vector2 p, ref Vector2 v, Vector2 target, float w, float z, float dt)
    {
        float step = Mathf.Min(dt, 0.05f);
        v += step * (v * (z * -2f * w) - (p - target) * (w * w));
        p += step * v;
    }

    // A MONSTERS tile: its name, and EQUIP / EQUIPPED (or what still locks it).
    private void MonsterTile(Tile t, RectInt r, int i)
    {
        bool sel = t.monster == pickedMonster;
        int now = MonsterNow;
        bool locked = MonsterChoice.Locked(t.monster);
        TileOutline(r, Elastic(t.pop), sel, hovered == "tile" + i.ToString());
        MonsterCatalog.Entry e = MonsterCatalog.Of(t.monster);
        string label;
        if (e == null) label = "?";
        else if (string.IsNullOrEmpty(e.label)) label = e.name.ToUpperInvariant();
        else label = e.label;
        string[] lines = Wrap(label, r.width - 4);
        int cx = r.x + r.width / 2;
        int bottom = r.y + r.height;
        for (int j = 0; j < lines.Length; j++)
        {
            Text(text, cx, bottom - 20 - (lines.Length - 1 - j) * 9, lines[j], sel ? Picked : Plain, 1, true);
        }
        string word;
        Color32[] cols;
        if (locked)
        {
            word = MonsterChoice.LockLabel(t.monster);
            cols = new Color32[] { Grey, Grey };
        }
        else if (now == t.monster)
        {
            word = "EQUIPPED";
            cols = Picked;
        }
        else
        {
            word = "EQUIP";
            cols = Plain;
        }
        Text(text, cx, bottom - 10, word, cols, 1, true);
    }

    // A SAVED tile: the SAVE tile (a plus, and how many are saved of 8), or a saved outfit with its fur
    // colour, its X, and WEAR / WORN.
    private void OutfitTile(Tile t, RectInt r, int i)
    {
        bool sel = pickedOutfit == t.outfit;
        TileOutline(r, Elastic(t.pop), sel, hovered == "tile" + i.ToString());
        if (Elastic(t.pop) < 0.5f) return;
        int cx = r.x + r.width / 2;
        int bottom = r.y + r.height;

        if (t.outfit == 0)
        {
            Color32 plus = sel ? Bright : Line;
            FillRect(new RectInt(cx - 10, r.y + 32, 20, 4), plus);
            FillRect(new RectInt(cx - 2, r.y + 24, 4, 20), plus);
            Text(text, cx, bottom - 30, "SAVE", sel ? Picked : Plain, 1, true);
            Text(text, cx, bottom - 20, "OUTFIT", sel ? Picked : Plain, 1, true);
            if (GillaOutfits.LampTable > 7)
            {
                Text(text, cx, bottom - 10, "FULL", Warning, 1, true);
            }
            else
            {
                Text(text, cx, bottom - 10, GillaOutfits.LampTable.ToString() + "/" + 8.ToString(), DimText, 1, true);
            }
            return;
        }

        GillaOutfits.Outfit o = GillaOutfits.KeepBlur(t.outfit - 1);
        if (o == null) return;
        if (o.colour >= 0)
        {
            FillRect(new RectInt(r.x + 4, r.y + 4, 9, 9), FurOf(o.colour));
            Outline(new RectInt(r.x + 3, r.y + 3, 11, 11), Dim);
        }

        RectInt del = DeleteRect(r);
        bool armed = deleteArmed == t.outfit && Time.time - armedAt <= 3f;
        Color32 xc;
        if (armed)
        {
            FillRect(del, Bright);
            Outline(del, Bright);
            xc = Black;
        }
        else
        {
            if (hovered == "del" + i.ToString())
            {
                FillRect(del, Dark);
            }
            Outline(del, Line);
            xc = Line;
        }
        int ax = del.x + 2;
        int bx = Mathf.Max(del.x, del.x + del.width) - 3;
        int ay = del.y + 2;
        for (int d = Mathf.Max(del.width - 2, 2) - 2; d != 0; d--)
        {
            Set(ax, ay, xc);
            Set(bx, ay, xc);
            ax++;
            bx--;
            ay++;
        }

        Text(text, cx, bottom - 20, "OUTFIT " + t.outfit.ToString(), sel ? Picked : Plain, 1, true);
        bool on = GillaOutfits.PoolCuePhase(t.outfit - 1);
        Text(text, cx, bottom - 10, on ? "WORN" : "WEAR", on ? Picked : Plain, 1, true);
    }

    // The X in a saved outfit tile's top right corner.
    private static RectInt DeleteRect(RectInt tile)
    {
        return new RectInt(Mathf.Max(tile.x, tile.x + tile.width) - 15, tile.y + 3, 12, 12);
    }

    // A colour code's fur (hundreds red, tens green, ones blue, each 0-9).
    private static Color32 FurOf(int code)
    {
        return new Color32(V(code / 100 % 10), V(code / 10 % 10), V(code % 10), 255);

        static byte V(int d)
        {
            return (byte)Mathf.RoundToInt(d / 9f * 255f);
        }
    }
}
