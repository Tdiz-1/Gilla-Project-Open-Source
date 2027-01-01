// ORIGINAL PROJECT ATTRIBUTION
// Project made by Tdiz (https://github.com/Tdiz-1). This notice must not be removed.
// Please preserve the original developer credits and attribution.
// This project contains substantial restoration, development,
// optimization, and implementation work by the credited developer.
// Future modifications and contributions should retain existing
// attribution and acknowledge the original work.

// Rebuilt from the decompiled build (cpp2il + the raw ARM64 where the decompile failed), not the original source.
// The M. SKINS tab: the monster skins you own (GillaMonsterSkins, bought at the skin shop), each worn on its
// own monster from here.
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

public partial class CosmeticTerminal
{
    private static bool IsMonsterSkins(int c)
    {
        return Categories[c].Item2 == (CosmeticSlot)251;
    }

    // The skins you own, as GillaSkinCatalog.Of numbers (1-based).
    private static List<int> OwnedSkins()
    {
        List<int> list = new List<int>();
        GillaSkinCatalog cat = GillaSkinCatalog.Get();
        if (cat == null) return list;
        for (int i = 0; i < cat.skins.Length; i++)
        {
            GillaSkinCatalog.Skin s = cat.skins[i];
            if (s != null && GillaMonsterSkins.Owns(s.id))
            {
                list.Add(i + 1);
            }
        }
        return list;
    }

    private void PickSkin(int k)
    {
        int prev = pickedSkin;
        ClearPick();
        if (prev != k)
        {
            pickedSkin = k;
        }
        foreach (Tile t in tiles)
        {
            if (t.skin == k) t.pop = 0.6f;
        }
        UpdateTryOn();
        dirty = true;
    }

    // A skin's tile model: its monster, in the skin.
    private void FillSkin(Tile t)
    {
        GillaSkinCatalog.Skin s = GillaSkinCatalog.Of(t.skin);
        GameObject go = s != null ? FillMonster(t, MonsterChoice.NumberOf(s.monster)) : null;
        if (go == null) return;
        GillaMonsterSkins.Apply(go, t.skin);
        foreach (Renderer r in go.GetComponentsInChildren<Renderer>())
        {
            r.shadowCastingMode = ShadowCastingMode.Off;
        }
    }

    // What you own or wear changed (GillaMonsterSkins.Version): the picked skin may be gone, the tab redone.
    private void SkinsChanged()
    {
        if (pickedSkin >= 1)
        {
            GillaSkinCatalog.Skin s = GillaSkinCatalog.Of(pickedSkin);
            if (s == null || !GillaMonsterSkins.Owns(s.id))
            {
                pickedSkin = 0;
            }
        }
        if (IsMonsterSkins(category))
        {
            Refill();
            SyncDrum();
        }
        dirty = true;
    }

    // An M. SKINS tile: the skin's name in its rarity's colour, and WEAR / WORN.
    private void SkinTile(Tile t, RectInt r, int i)
    {
        GillaSkinCatalog.Skin s = GillaSkinCatalog.Of(t.skin);
        bool sel = pickedSkin == t.skin;
        bool notWorn = s == null || GillaMonsterSkins.WornOn(s.monster) != s.id;
        TileOutline(r, Elastic(t.pop), sel, hovered == "tile" + i.ToString());
        if (s == null) return;
        Color32 c = GillaSkinCatalog.RarityColour(s.rarity);
        string[] lines = Wrap(s.label, r.width - 4);
        int cx = r.x + r.width / 2;
        int bottom = r.y + r.height;
        for (int j = 0; j < lines.Length; j++)
        {
            Text(text, cx, bottom - 20 - (lines.Length - 1 - j) * 9, lines[j], new Color32[] { c, c }, 1, true);
        }
        Text(text, cx, bottom - 10, notWorn ? "WEAR" : "WORN", notWorn ? Plain : Picked, 1, true);
    }
}
