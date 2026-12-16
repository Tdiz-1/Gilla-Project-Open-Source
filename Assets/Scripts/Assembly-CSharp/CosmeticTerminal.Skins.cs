// ORIGINAL PROJECT ATTRIBUTION
// Please preserve the original developer credits and attribution.
// This project contains substantial restoration, development,
// optimization, and implementation work by the credited developer.
// Future modifications and contributions should retain existing
// attribution and acknowledge the original work.

// GILLA-LAB's M. SKINS tab (the newer build's MonsterSkinSlot / IsMonsterSkins / OwnedSkins / PickSkin / FillSkin /
// SkinTile / SkinsChanged / shownSkins / pickedSkin / skinsSeen / Tile.skin): the monster skins you own get a tab of
// their own after MONSTERS, laid out just as MONSTERS is (the user, 2026-12-15: "its literally supposed to be the same
// ui layout as monster just instead of it being the normal monster just list all the monster skins you own"). A tile
// for each skin you own, its monster turning in it, named by the skin, WORN or OWNED under it; monster by monster in
// the MONSTERS tab's order, each one's in the skin catalog's order, two rows a page with the same up/down arrows.
// Pick one and hold the button to wear it on its monster (EQUIP), or, on the one it wears, to go back to its own look
// (TAKE OFF). Nothing's sold here: skins come out of the LIMITED room's skin crate (GillaSkinCrate), are kept on
// your account and worn through GillaMonsterSkins.Equip, as before.
using System.Collections.Generic;
using UnityEngine;

public partial class CosmeticTerminal
{
    // The skins on the tab (their GillaMonsterSkins numbers, in tile order), the one picked (0: none) and the
    // GillaMonsterSkins.Version (and Known) they were read at.
    private readonly List<int> shownSkins = new List<int>();
    private int pickedSkin;
    private int skinsSeen;
    private bool skinsKnown;

    private static bool IsMonsterSkins(int c)
    {
        return c >= 0 && c < Categories.Length && Categories[c].Item2 == MonsterSkinSlot;
    }

    // The skins you own, for the monsters on the MONSTERS tab, monster by monster in its order (each one's in
    // the skin catalog's order).
    private static List<int> OwnedSkins()
    {
        List<int> list = new List<int>();
        List<int> monsters = Choosable();
        for (int i = 0; i < monsters.Count; i++)
        {
            MonsterCatalog.Entry e = MonsterCatalog.Of(monsters[i]);
            if (e == null) continue;
            foreach (GillaSkinCatalog.Skin s in GillaMonsterSkins.SkinsOf(e.name))
            {
                if (GillaMonsterSkins.Owns(s.id)) list.Add(GillaMonsterSkins.NumberOf(s.id));
            }
        }
        return list;
    }

    // The monster (its catalog number) a skin's for: 0 for none.
    private static int SkinMonster(int skin)
    {
        GillaSkinCatalog.Skin s = GillaMonsterSkins.SkinOfNumber(skin);
        return s != null ? MonsterCatalog.NumberOf(s.monster) : 0;
    }

    // Whether a skin's the one its monster wears.
    private static bool SkinWorn(int skin)
    {
        GillaSkinCatalog.Skin s = GillaMonsterSkins.SkinOfNumber(skin);
        return s != null && GillaMonsterSkins.WornOn(s.monster) == s.id;
    }

    // The tiles' skins (Refill): one for each you own. The one picked stays picked while it's still yours.
    private void RefillSkins()
    {
        shownSkins.AddRange(OwnedSkins());
        for (int k = 0; k < shownSkins.Count; k++)
        {
            shown.Add(0);
        }
        if (!shownSkins.Contains(pickedSkin))
        {
            pickedSkin = 0;
        }
    }

    private void PickSkin(int k)
    {
        if (GillaMonsterSkins.SkinOfNumber(k) == null) return;
        int prev = pickedSkin;
        ClearPick();
        if (prev != k)
        {
            pickedSkin = k;
        }
        for (int i = 0; i < tiles.Length; i++)
        {
            if (tiles[i].skin == k) tiles[i].pop = 0.6f;
        }
        UpdateTryOn();
        dirty = true;
    }

    // A skin's tile: its monster turning in it.
    private void FillSkin(Tile t)
    {
        t.id = 0;
        t.wearing = t.skin;
        BuildMonster(t, SkinMonster(t.skin), 0.13f);
        if (t.model != null)
        {
            GillaMonsterSkins.Apply(t.model, t.skin);
            NoShadows(t.model);
        }
    }

    // Owned skins (or which ones are worn) changed: the tab (and MONSTERS' models) catch up.
    private void SkinsChanged()
    {
        skinsSeen = GillaMonsterSkins.Version;
        skinsKnown = GillaMonsterSkins.Known;
        if (IsMonsterSkins(category))
        {
            Refill();
            SyncDrum();
        }
        else if (IsMonsters(category))
        {
            for (int i = 0; i < tiles.Length; i++)
            {
                Tile t = tiles[i];
                if (t == null || t.monster <= 0 || t.model == null) continue;
                int worn = WornStyle(t.monster);
                if (t.wearing == worn) continue;
                t.wearing = worn;
                GillaMonsterSkins.Apply(t.model, worn);
                NoShadows(t.model);
            }
            UpdateTryOn();
        }
        dirty = true;
    }

    // The button on M. SKINS: wear the skin picked on its monster, or take it off the one wearing it.
    private string SkinAction(out bool ok)
    {
        ok = false;
        GillaSkinCatalog.Skin s = GillaMonsterSkins.SkinOfNumber(pickedSkin);
        if (s == null || !shownSkins.Contains(pickedSkin))
        {
            return shownSkins.Count == 0 ? "NO SKINS" : "PICK ONE";
        }
        if (!GillaMonsterSkins.Owns(s.id)) return "LOCKED";
        ok = true;
        return SkinWorn(pickedSkin) ? "TAKE OFF" : "EQUIP";
    }

    private void ActSkin(string action)
    {
        GillaSkinCatalog.Skin s = GillaMonsterSkins.SkinOfNumber(pickedSkin);
        if (s == null || (action != "EQUIP" && action != "TAKE OFF")) return;
        string refused = null;
        GillaMonsterSkins.Equip(s.monster, action == "EQUIP" ? s.id : null, why => refused = why);
        if (refused != null)
        {
            Banner("CAN'T WEAR IT", true);
            Play(errorSound, 0.6f);
            return;
        }
        if (action == "EQUIP")
        {
            Banner("EQUIPPED", false);
            Play(equipSound, 0.8f);
            Play(sparkleSound, 0.5f);
            if (tube != null) tube.Flash();
        }
        else
        {
            Banner("TAKEN OFF", false);
            Play(equipSound, 0.6f);
        }
        UpdateTryOn();
        dirty = true;
    }

    // A skin's tile, as a monster's is: the skin's name, and WORN or OWNED under it.
    private void SkinTile(Tile t, RectInt r, int i)
    {
        GillaSkinCatalog.Skin s = GillaMonsterSkins.SkinOfNumber(t.skin);
        if (s == null) return;
        bool sel = IsPicked(t);
        bool worn = SkinWorn(t.skin);
        bool hover = hovered == "tile" + i.ToString();
        TileOutline(r, PopEase(t.pop) * Mathf.Clamp(t.k, 0f, 1.04f), sel, hover);
        string label = (string.IsNullOrEmpty(s.label) ? s.id : s.label).ToUpperInvariant();
        string[] lines;
        if (text != null && label.IndexOf(' ') < 0 && text.Measure(label, 1) > r.width - 4)
        {
            // one word too wide for the tile (EXECUTIONER, RUSTBUCKET): over its two lines, not cut short
            int half = (label.Length + 1) / 2;
            lines = new[] { Fit(label.Substring(0, half) + "-", r.width - 4, 1), Fit(label.Substring(half), r.width - 4, 1) };
        }
        else
        {
            lines = Wrap(label, r.width - 4);
        }
        int cx = r.x + r.width / 2;
        for (int j = 0; j < lines.Length; j++)
        {
            Text(text, cx, r.yMax - 20 - (lines.Length - 1 - j) * 9, lines[j], sel ? Picked : Plain, 1, true);
        }
        Text(text, cx, r.yMax - 10, worn ? "WORN" : "OWNED", worn ? Picked : Plain, 1, true);
    }
}
