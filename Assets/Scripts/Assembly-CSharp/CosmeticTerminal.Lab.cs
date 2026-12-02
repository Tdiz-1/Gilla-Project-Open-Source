// The shipped build's GILLA-LAB additions (CosmeticTerminal: IsSaved / IsMonsters / LabBundleCount / LabBundle /
// KeptBundle / PickOutfit / DeleteOutfit / PickMonster / MonsterNow / FillMonster / IsPicked / PushTab / Tabs /
// Spring / Spring2 / MonsterTile / OutfitTile / DeleteRect / FurOf, fields shownOutfits, shownMonsters,
// pickedOutfit, pickedMonster, deleteArmed, armedAt, overAt, tabPush, tabPushV, Tile.outfit/monster/kV/lean/leanV).
// - SAVED: your saved outfits (GillaOutfits, six at most), each tile showing one of its pieces turning, its fur
//   colour and how many pieces it has; pick one and hold the button to wear the whole look, or with none
//   picked hold SAVE to keep what you're wearing. The X in a tile's corner deletes it on a second press.
// - MONSTERS: the monsters you can play as (MonsterCatalog.Entry.choosable: "make a new section on gilla lab
//   called monsters and show the different monster models you can play as as if they were a cosmetic"),
//   shown turning in their tiles and in the tube; hold PICK to be that one when you're the monster.
// - BUNDLES also shows the retired bundles you kept (CosmeticCatalog.retiredBundles), marked KEPT.
// - Tabs spring in when pressed; a tile swells under a finger, squashes when pressed and leans towards
//   the finger (springs).
// The monster you pick is kept under the build's key "Gilla.Monster" (by catalog name; the Grinner when
// none): MonsterChoice, which plays it, isn't written in this project yet.
using System;
using System.Collections.Generic;
using UnityEngine;

public partial class CosmeticTerminal
{
    private const string MonsterKey = "Gilla.Monster";

    private static bool IsSaved(int c)
    {
        return c >= 0 && c < Categories.Length && Categories[c].Item2 == SavedSlot;
    }

    private static bool IsMonsters(int c)
    {
        return c >= 0 && c < Categories.Length && Categories[c].Item2 == MonsterSlot;
    }

    // The bundles the Lab shows: those on sale, then the retired ones (only to whoever kept them).
    private static int LabBundleCount
    {
        get { return CosmeticCatalog.BundleCount + CosmeticCatalog.RetiredBundleCount; }
    }

    private static CosmeticCatalog.Bundle LabBundle(int i)
    {
        if (i < 0) return null;
        if (i < CosmeticCatalog.BundleCount) return CosmeticCatalog.BundleAt(i);
        return CosmeticCatalog.RetiredBundleAt(i - CosmeticCatalog.BundleCount);
    }

    // A retired bundle you kept (you have all of it).
    private static bool KeptBundle(int i)
    {
        if (i < CosmeticCatalog.BundleCount) return false;
        CosmeticCatalog.Bundle b = LabBundle(i);
        return b != null && CosmeticCatalog.IdsOf(b).Count > 0 && Coins.OwnsAll(b);
    }

    // The Lab by the mode lobby's monster corner opens on MONSTERS.
    private void OpenOn()
    {
        for (Transform t = transform; t != null; t = t.parent)
        {
            if (t.name.IndexOf("MonsterLab", StringComparison.OrdinalIgnoreCase) < 0) continue;
            for (int c = 0; c < Categories.Length; c++)
            {
                if (!IsMonsters(c)) continue;
                category = c;
                catFirst = Mathf.Max(0, c - (CatRows - 1));
                return;
            }
        }
    }

    // The monsters you can pick (their catalog numbers).
    private static List<int> Choosable()
    {
        List<int> list = new List<int>();
        MonsterCatalog cat = MonsterCatalog.Get();
        if (cat == null || cat.monsters == null) return list;
        for (int i = 0; i < cat.monsters.Length; i++)
        {
            MonsterCatalog.Entry e = cat.monsters[i];
            if (e != null && e.choosable && e.prefab != null) list.Add(i + 1);
        }
        return list;
    }

    private static int monsterNowFrame = -1;
    private static int monsterNowWas;

    // The monster you'd be now (its catalog number; 0 if there's none to pick). Looked up once a frame.
    private static int MonsterNow
    {
        get
        {
            if (monsterNowFrame == Time.frameCount) return monsterNowWas;
            monsterNowFrame = Time.frameCount;
            monsterNowWas = LookUpMonster();
            return monsterNowWas;
        }
    }

    private static int LookUpMonster()
    {
        {
            List<int> choices = Choosable();
            if (choices.Count == 0) return 0;
            string name = PlayerPrefs.GetString(MonsterKey, "");
            for (int i = 0; i < choices.Count; i++)
            {
                MonsterCatalog.Entry e = MonsterCatalog.Of(choices[i]);
                if (e != null && e.name == name) return choices[i];
            }
            for (int i = 0; i < choices.Count; i++)
            {
                MonsterCatalog.Entry e = MonsterCatalog.Of(choices[i]);
                if (e != null && e.name == "Grinner") return choices[i];
            }
            return choices[0];
        }
    }

    private static string MonsterLabel(MonsterCatalog.Entry e)
    {
        if (e == null) return "";
        return string.IsNullOrEmpty(e.label) ? e.name.ToUpperInvariant() : e.label;
    }

    // The piece of a saved outfit its tile shows turning: its skin, else its hat, else whatever it has.
    private static byte OutfitLook(int k)
    {
        GillaOutfits.Outfit o = GillaOutfits.At(k);
        if (o == null) return 0;
        List<byte> ids = GillaOutfits.IdsOf(o);
        CosmeticSlot[] order = { CosmeticSlot.Skin, CosmeticSlot.Head, CosmeticSlot.Body, CosmeticSlot.Back, CosmeticSlot.Toy, CosmeticSlot.Face, CosmeticSlot.Mouth, CosmeticSlot.Hands, CosmeticSlot.Eyes };
        for (int s = 0; s < order.Length; s++)
        {
            for (int i = 0; i < ids.Count; i++)
            {
                CosmeticCatalog.Entry e = CosmeticCatalog.Of(ids[i]);
                if (e != null && e.slot == order[s]) return ids[i];
            }
        }
        return 0;
    }

    private static bool Same(Tile t, (byte id, int bundle, int title, int outfit, int monster) w)
    {
        return t.id == w.id && t.bundle == w.bundle && t.title == w.title && t.outfit == w.outfit && t.monster == w.monster;
    }

    // Gives a tile what it's to show (and the model for it).
    private void Put(Tile t, (byte id, int bundle, int title, int outfit, int monster) w)
    {
        t.title = w.title;
        t.bundle = w.bundle;
        t.outfit = w.outfit;
        t.monster = w.monster;
        if (w.monster > 0)
        {
            FillMonster(t);
        }
        else
        {
            Fill(t, w.id);
        }
    }

    private bool IsPicked(Tile t)
    {
        if (t.outfit >= 0) return pickedOutfit == t.outfit;
        if (t.monster > 0) return pickedMonster == t.monster;
        if (t.title > 0) return pickedTitle == t.title;
        if (t.bundle >= 0) return pickedBundle == t.bundle;
        return t.id != 0 && t.id == picked;
    }

    private void PickOutfit(int k)
    {
        if (GillaOutfits.At(k) == null) return;
        int prev = pickedOutfit;
        ClearPick();
        if (prev != k)
        {
            pickedOutfit = k;
            GillaQuests.Report(GillaQuests.Stat.TryOn, 1);
        }
        for (int i = 0; i < tiles.Length; i++)
        {
            if (tiles[i].outfit == k) tiles[i].pop = 0.6f;
        }
        UpdateTryOn();
        dirty = true;
    }

    private void DeleteOutfit(int k)
    {
        if (GillaOutfits.At(k) == null) return;
        GillaOutfits.Delete(k);
        deleteArmed = -1;
        if (pickedOutfit == k) pickedOutfit = -1;
        else if (pickedOutfit > k) pickedOutfit--;
        Banner("DELETED", false);
        Play(toggleSound, 0.6f);
        Refill();
        SyncDrum();
        dirty = true;
    }

    // ---- a monster's styles (its skins: the user, 2026-12-01: "you click the monster and then it has arrows next
    // to it ... and you can select the style of the monster you want"). Its own look, then each of its skins you
    // own (they come out of the LIMITED room's skin crate, kept on your PlayFab account); the arrows in the
    // picked monster's tile step through them, the tile and the tube show it, and the button wears it. Only
    // here: the crate never puts one on.
    private int pickedStyle = -1;   // the style stepped to on the picked monster (-1: the one it wears)

    private static List<int> StylesOf(int monster)
    {
        List<int> list = new List<int> { 0 };
        MonsterCatalog.Entry e = MonsterCatalog.Of(monster);
        if (e == null) return list;
        foreach (GillaSkinCatalog.Skin s in GillaMonsterSkins.SkinsOf(e.name))
        {
            if (GillaMonsterSkins.Owns(s.id)) list.Add(GillaMonsterSkins.NumberOf(s.id));
        }
        return list;
    }

    private static int WornStyle(int monster)
    {
        MonsterCatalog.Entry e = MonsterCatalog.Of(monster);
        return e != null ? GillaMonsterSkins.NumberOf(GillaMonsterSkins.WornOn(e.name)) : 0;
    }

    // The style a monster's shown in: the one stepped to (on the picked one), else the one it wears.
    private int StyleNow(int monster)
    {
        if (monster > 0 && monster == pickedMonster && pickedStyle >= 0) return pickedStyle;
        return WornStyle(monster);
    }

    // Its arrows show: it's the picked one and it has styles to step through.
    private bool HasStyles(Tile t)
    {
        return t != null && t.monster > 0 && t.monster == pickedMonster && StylesOf(t.monster).Count > 1;
    }

    private static RectInt StyleLeftRect(RectInt tile)
    {
        return new RectInt(tile.x + 2, tile.yMax - 13, 11, 11);
    }

    private static RectInt StyleRightRect(RectInt tile)
    {
        return new RectInt(tile.xMax - 13, tile.yMax - 13, 11, 11);
    }

    private static string StyleLabel(int style)
    {
        GillaSkinCatalog.Skin s = GillaMonsterSkins.SkinOfNumber(style);
        return s != null ? s.label.ToUpperInvariant() : "OWN LOOK";
    }

    private void StepStyle(Tile t, int by)
    {
        List<int> styles = StylesOf(t.monster);
        if (styles.Count < 2) return;
        int at = Mathf.Max(0, styles.IndexOf(StyleNow(t.monster)));
        pickedStyle = styles[(at + by + styles.Count) % styles.Count];
        if (t.model != null) GillaMonsterSkins.Apply(t.model, pickedStyle);
        Play(toggleSound, 0.5f);
        UpdateTryOn();
        dirty = true;
    }

    private void PickMonster(int m)
    {
        if (MonsterCatalog.Of(m) == null) return;
        int prev = pickedMonster;
        ClearPick();
        pickedStyle = -1;
        if (prev != m)
        {
            pickedMonster = m;
        }
        for (int i = 0; i < tiles.Length; i++)
        {
            if (tiles[i].monster == m) tiles[i].pop = 0.6f;
        }
        UpdateTryOn();
        dirty = true;
    }

    // The button on the SAVED tab: wear the outfit picked, or save the look you have on.
    private string OutfitAction(out bool ok)
    {
        ok = false;
        if (pickedOutfit >= 0)
        {
            if (GillaOutfits.At(pickedOutfit) == null) return "PICK ONE";
            if (GillaOutfits.IsOn(pickedOutfit)) return "WORN";
            ok = true;
            return "EQUIP";
        }
        if (GillaOutfits.Count >= GillaOutfits.Most) return "FULL";
        for (int i = 0; i < GillaOutfits.Count; i++)
        {
            if (GillaOutfits.IsOn(i)) return "SAVED";
        }
        ok = true;
        return "SAVE";
    }

    private void ActOutfit(string action)
    {
        if (action == "EQUIP" && pickedOutfit >= 0)
        {
            GillaOutfits.Wear(pickedOutfit);
            Play(equipSound, 0.8f);
            Play(sparkleSound, 0.4f);
            Banner("EQUIPPED", false);
            if (tube != null) tube.Flash();
            UpdateTryOn();
            dirty = true;
            return;
        }
        if (action == "SAVE")
        {
            if (GillaOutfits.Save())
            {
                Banner("LOOK SAVED!", false);
                Play(equipSound, 0.8f);
                Play(sparkleSound, 0.5f);
                if (tube != null) tube.Flash();
                int last = GillaOutfits.Count - 1;
                scroll = Mathf.Max(0, last / Cols - (Rows - 1));
                Refill();
                SyncDrum();
                for (int i = 0; i < tiles.Length; i++)
                {
                    if (tiles[i].outfit == last) tiles[i].pop = 0f;
                }
            }
            else
            {
                Banner("CAN'T SAVE", true);
                Play(errorSound, 0.6f);
            }
            dirty = true;
        }
    }

    // The button on the MONSTERS tab: pick the one you'll be (in the style stepped to), or wear another style
    // on the one you've picked already.
    private string MonsterAction(out bool ok)
    {
        ok = false;
        if (pickedMonster <= 0 || MonsterCatalog.Of(pickedMonster) == null) return "PICK ONE";
        bool styleOn = StyleNow(pickedMonster) == WornStyle(pickedMonster);
        if (pickedMonster == MonsterNow && styleOn) return "PICKED";
        ok = true;
        return pickedMonster == MonsterNow ? "WEAR" : "PICK";
    }

    private void ActMonster(string action)
    {
        MonsterCatalog.Entry e = MonsterCatalog.Of(pickedMonster);
        if ((action != "PICK" && action != "WEAR") || e == null) return;
        if (action == "PICK")
        {
            PlayerPrefs.SetString(MonsterKey, e.name);
            PlayerPrefs.Save();
            monsterNowFrame = -1;
        }
        int style = StyleNow(pickedMonster);
        if (style != WornStyle(pickedMonster))
        {
            GillaSkinCatalog.Skin s = GillaMonsterSkins.SkinOfNumber(style);
            GillaMonsterSkins.Equip(e.name, s != null ? s.id : null, why =>
            {
                if (why != null) Banner(why, true);
            });
        }
        pickedStyle = -1;
        Banner(action == "PICK" ? "PICKED!" : StyleLabel(StyleNow(pickedMonster)) + " ON!", false);
        Play(equipSound, 0.8f);
        Play(sparkleSound, 0.5f);
        if (tube != null) tube.Flash();
        UpdateTryOn();
        dirty = true;
    }

    // What the grid says when a tab has nothing to show.
    private void EmptyWords(out string first, out string second)
    {
        if (IsSaved(category))
        {
            first = "NO SAVED OUTFITS";
            second = "HOLD SAVE TO KEEP THIS LOOK";
            return;
        }
        if (IsMonsters(category))
        {
            first = "NO MONSTERS TO PICK";
            second = "MORE ARE ON THE WAY";
            return;
        }
        first = "NOTHING OWNED YET";
        second = "BUY THEM ON THE STANDS";
    }

    // The side panel's heading and words on each tab (the first `plain` lines bright, the rest dim).
    private string[] PanelWords(out string head, out int plain)
    {
        if (IsSaved(category))
        {
            head = "YOUR OUTFITS";
            plain = 4;
            return new string[] { "HOLD SAVE TO", "KEEP WHAT YOU", "WEAR NOW. PICK", "ONE TO WEAR IT.", "", "PRESS X TWICE", "TO DELETE ONE." };
        }
        if (IsMonsters(category))
        {
            head = "MONSTERS";
            plain = 4;
            return new string[] { "PICK ONE THEN", "HOLD THE BUTTON", "TO BE IT WHEN", "YOU'RE THE ONE.", "", "ARROWS: ITS", "STYLES (SKINS", "FROM THE CRATE)." };
        }
        head = "YOUR STUFF";
        plain = 4;
        return new string[] { "PICK ONE YOU", "OWN, THEN", "HOLD THE BUTTON", "TO WEAR IT.", "", "BUY MORE ON", "THE STANDS." };
    }

    // A monster turning in its tile.
    private void FillMonster(Tile t)
    {
        t.id = 0;
        if (t.model != null)
        {
            UnityEngine.Object.Destroy(t.model);
        }
        t.model = null;
        MonsterCatalog.Entry e = MonsterCatalog.Of(t.monster);
        GameObject go = TryOnTube.MonsterModel(e);
        if (go == null) return;
        Vector3 offset = Vector3.zero;
        float scale = 1f;
        Renderer[] renderers = go.GetComponentsInChildren<Renderer>();
        if (renderers.Length > 0)
        {
            Bounds b = renderers[0].bounds;
            for (int i = 1; i < renderers.Length; i++)
            {
                b.Encapsulate(renderers[i].bounds);
            }
            Vector3 sz = b.size;
            scale = 0.13f / Mathf.Max(sz.x, sz.y, sz.z, 0.01f);
            offset = b.center - go.transform.position;
        }
        GameObject model = new GameObject("Model");
        Transform mt = model.transform;
        mt.SetParent(t.root.transform, false);
        go.transform.SetParent(mt, false);
        go.transform.localRotation = Quaternion.Euler(0f, 180f, 0f);
        go.transform.localScale = scale * Vector3.one;
        go.transform.localPosition = -(Quaternion.Euler(0f, 180f, 0f) * offset) * scale;
        for (int i = 0; i < renderers.Length; i++)
        {
            renderers[i].shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        }
        t.model = model;
        GillaMonsterSkins.Apply(model, StyleNow(t.monster));   // in the style it wears (or is stepped to)
    }

    // Presses a category tab in (it springs back out).
    private void PushTab(int c)
    {
        if (tabPush.Length != Categories.Length)
        {
            tabPush = new float[Categories.Length];
            tabPushV = new float[Categories.Length];
        }
        if (c < 0 || c >= tabPush.Length) return;
        tabPush[c] = 6f;
        tabPushV[c] = 0f;
        dirty = true;
    }

    private void Tabs(float dt)
    {
        for (int c = 0; c < tabPush.Length; c++)
        {
            if (Mathf.Abs(tabPush[c]) < 0.02f && Mathf.Abs(tabPushV[c]) < 0.02f)
            {
                if (tabPush[c] != 0f || tabPushV[c] != 0f)
                {
                    tabPush[c] = 0f;
                    tabPushV[c] = 0f;
                    dirty = true;
                }
                continue;
            }
            Spring(ref tabPush[c], ref tabPushV[c], 0f, 30f, 0.32f, dt);
            dirty = true;
        }
    }

    // A tile's springs: it swells a little under a finger and leans towards it; a press squashed it (kV).
    private void TileSprings(Tile t, RectInt place, float dt)
    {
        int idx = Array.IndexOf(tiles, t);
        bool over = idx >= 0 && (hovered == "tile" + idx.ToString() || hovered == "del" + idx.ToString());
        float before = t.k;
        Vector2 leanBefore = t.lean;
        Spring(ref t.k, ref t.kV, over ? 1.08f : 1f, 26f, 0.32f, dt);
        Vector2 toward = Vector2.zero;
        if (over)
        {
            Vector2Int p = ToPixel(overAt);
            toward = new Vector2((p.x - place.center.x) / (place.width * 0.5f), (p.y - place.center.y) / (place.height * 0.5f));
            toward = Vector2.ClampMagnitude(toward, 1f);
        }
        Spring2(ref t.lean, ref t.leanV, toward, 14f, 0.55f, dt);
        if (Mathf.Abs(t.k - 1f) < 0.0005f && Mathf.Abs(t.kV) < 0.001f && !over)
        {
            t.k = 1f;
            t.kV = 0f;
        }
        if (t.lean.sqrMagnitude < 1e-7f && t.leanV.sqrMagnitude < 1e-7f && !over)
        {
            t.lean = Vector2.zero;
            t.leanV = Vector2.zero;
        }
        if (Mathf.Abs(t.k - before) > 0.0001f || (t.lean - leanBefore).sqrMagnitude > 1e-8f)
        {
            dirty = true;
        }
    }

    // A damped spring, stepped implicitly (steady at any frame rate): w its stiffness (rad/s), z its damping.
    private static void Spring(ref float p, ref float v, float target, float w, float z, float dt)
    {
        if (dt <= 0f) return;
        float f = 1f + 2f * dt * z * w;
        float oo = w * w;
        float hoo = dt * oo;
        float hhoo = dt * hoo;
        float inv = 1f / (f + hhoo);
        float np = (f * p + dt * v + hhoo * target) * inv;
        float nv = (v + hoo * (target - p)) * inv;
        p = np;
        v = nv;
    }

    private static void Spring2(ref Vector2 p, ref Vector2 v, Vector2 target, float w, float z, float dt)
    {
        float px = p.x, py = p.y, vx = v.x, vy = v.y;
        Spring(ref px, ref vx, target.x, w, z, dt);
        Spring(ref py, ref vy, target.y, w, z, dt);
        p = new Vector2(px, py);
        v = new Vector2(vx, vy);
    }

    private void MonsterTile(Tile t, RectInt r, int i)
    {
        MonsterCatalog.Entry e = MonsterCatalog.Of(t.monster);
        if (e == null) return;
        bool sel = IsPicked(t);
        bool yours = MonsterNow == t.monster;
        bool hover = hovered == "tile" + i.ToString();
        TileOutline(r, PopEase(t.pop) * Mathf.Clamp(t.k, 0f, 1.04f), sel, hover);
        string[] lines = Wrap(MonsterLabel(e), r.width - 4);
        int cx = r.x + r.width / 2;
        for (int j = 0; j < lines.Length; j++)
        {
            Text(text, cx, r.yMax - 20 - (lines.Length - 1 - j) * 9, lines[j], sel ? Picked : Plain, 1, true);
        }
        if (HasStyles(t))
        {
            // < STYLE >: step through its styles
            int style = StyleNow(t.monster);
            GillaSkinCatalog.Skin s = GillaMonsterSkins.SkinOfNumber(style);
            Color32 rc = s != null ? GillaSkinCatalog.RarityColour(s.rarity) : Plain[0];
            string label = StyleLabel(style);
            while (text != null && label.Length > 1 && text.Measure(label, 1) > r.width - 28) label = label.Substring(0, label.Length - 1);
            Text(text, cx, r.yMax - 10, label, new[] { rc, rc }, 1, true);
            Arrow(StyleLeftRect(r), false, hovered == "styL" + i.ToString());
            Arrow(StyleRightRect(r), true, hovered == "styR" + i.ToString());
            return;
        }
        string under = yours ? "PICKED" : "PLAY AS";
        int worn = WornStyle(t.monster);
        if (worn > 0 && !sel) under = StyleLabel(worn);
        Text(text, cx, r.yMax - 10, under, yours ? Picked : DimText, 1, true);
    }

    // A little arrow button (pointing right, or left).
    private void Arrow(RectInt r, bool right, bool over)
    {
        if (over) FillRect(r, Dark);
        Outline(r, over ? Line : Dim);
        Color32 c = over ? Bright : Line;
        int midY = r.y + r.height / 2;
        for (int k = 0; k < 4; k++)
        {
            int x = right ? r.x + 4 + k : r.xMax - 5 - k;
            for (int y = midY - (3 - k); y <= midY + (3 - k); y++)
            {
                Set(x, y, c);
            }
        }
    }

    private void OutfitTile(Tile t, RectInt r, int i)
    {
        GillaOutfits.Outfit o = GillaOutfits.At(t.outfit);
        if (o == null) return;
        bool sel = IsPicked(t);
        bool on = GillaOutfits.IsOn(t.outfit);
        bool overDel = hovered == "del" + i.ToString();
        bool hover = hovered == "tile" + i.ToString() || overDel;
        TileOutline(r, PopEase(t.pop) * Mathf.Clamp(t.k, 0f, 1.04f), sel, hover);
        if (t.pop < 0.35f) return;

        // Its fur colour, and its name tag's colour if it has one on.
        RectInt swatch = new RectInt(r.x + 4, r.y + 4, 9, 9);
        FillRect(swatch, FurOf(o.colour));
        Outline(swatch, Dim);
        if (o.title > 0)
        {
            FillRect(new RectInt(r.x + 16, r.y + 7, 14, 3), NameTitles.Colour(o.title));
        }

        // Its X: pressed once it turns to DELETE?, pressed again within 3 s it goes.
        RectInt del = DeleteRect(r);
        bool armed = deleteArmed == t.outfit;
        if (armed) FillRect(del, Warn);
        else if (overDel) FillRect(del, Dark);
        if (pressFlash > 0f && pressedThing == "del" + i.ToString()) FillRect(del, White);
        Outline(del, armed ? Bright : (overDel ? Line : Dim));
        Color32 xc = armed ? Black : (overDel ? Bright : Line);
        for (int d = 2; d < del.width - 2; d++)
        {
            Set(del.x + d, del.y + d, xc);
            Set(del.xMax - 1 - d, del.y + d, xc);
        }

        int cx = r.x + r.width / 2;
        Text(text, cx, r.yMax - 20, "OUTFIT " + (t.outfit + 1).ToString(), sel ? Picked : Plain, 1, true);
        string status;
        Color32[] cols;
        if (armed)
        {
            status = "DELETE?";
            cols = Warning;
        }
        else if (on)
        {
            status = "WORN";
            cols = Picked;
        }
        else
        {
            int n = GillaOutfits.IdsOf(o).Count;
            status = n == 1 ? "1 PIECE" : n.ToString() + " PIECES";
            cols = DimText;
        }
        Text(text, cx, r.yMax - 10, status, cols, 1, true);
    }

    // The X in a saved outfit tile's top right corner.
    private static RectInt DeleteRect(RectInt tile)
    {
        return new RectInt(tile.xMax - 13, tile.y + 3, 10, 10);
    }

    // A colour code's fur (GillaComputer's: hundreds red, tens green, ones blue, each 0-9; -1 the usual green).
    private static Color32 FurOf(int code)
    {
        if (code < 0 || code > 999) return new Color32(76, 149, 40, 255);
        return new Color32(V(code / 100), V(code / 10 % 10), V(code % 10), 255);

        static byte V(int d)
        {
            return (byte)Mathf.RoundToInt(Mathf.Clamp(d, 0, 9) * 255f / 9f);
        }
    }
}
