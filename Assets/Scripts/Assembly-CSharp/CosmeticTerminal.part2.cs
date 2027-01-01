// ORIGINAL PROJECT ATTRIBUTION
// Project made by Tdiz (https://github.com/Tdiz-1). This notice must not be removed.
// Please preserve the original developer credits and attribution.
// This project contains substantial restoration, development,
// optimization, and implementation work by the credited developer.
// Future modifications and contributions should retain existing
// attribution and acknowledge the original work.

// Rebuilt from the decompiled build (cpp2il + the raw ARM64 where the decompile failed), not the original source.
using System;
using System.Collections.Generic;
using Unity.Collections;
using UnityEngine;
using UnityEngine.Rendering;

public partial class CosmeticTerminal
{
    // The build's <>c: the cached lambda Refill finds a bundle's skin with (its tile shows the skin).
    [Serializable]
    private sealed class __c
    {
        public static readonly __c __9 = new __c();
        public static Predicate<byte> __9__170_0;

        internal bool _Refill_b__170_0(byte id)
        {
            return CosmeticCatalog.Of(id).slot == CosmeticSlot.Skin;
        }
    }

    // The build's <>c__DisplayClass166_0: what Act's monster-skin change does when the server answers.
    private sealed class __c__DisplayClass166_0
    {
        public CosmeticTerminal __4__this;
        public bool wear;

        internal void _Act_b__0(string why)
        {
            if (__4__this == null) return;
            __4__this.equipping = false;
            if (string.IsNullOrEmpty(why))
            {
                __4__this.Banner(wear ? "WEARING IT" : "TAKEN OFF", false);
                __4__this.Play(__4__this.equipSound, wear ? 0.8f : 0.6f);
                if (wear && __4__this.tube != null)
                {
                    __4__this.tube.Flash();
                }
            }
            else
            {
                __4__this.Banner("COULDN'T CHANGE IT", true);
                __4__this.Play(__4__this.errorSound, 0.6f);
            }
            __4__this.UpdateTryOn();
            __4__this.dirty = true;
        }
    }

    // The button held full: do its word.
    private void Act(string action)
    {
        __c__DisplayClass166_0 disp = new __c__DisplayClass166_0();
        disp.__4__this = this;

        if (action == "SAVE")
        {
            if (GillaOutfits.PushRig())
            {
                ClearPick();
                Banner("OUTFIT SAVED", false);
                Play(equipSound, 0.8f);
                Play(sparkleSound, 0.4f);
                Refill();
                SyncDrum();
                return;
            }
            Banner("ALL 8 SAVED", true);
            Play(errorSound, 0.6f);
            return;
        }

        if (pickedSkin >= 1 && (action == "WEAR" || action == "TAKE OFF"))
        {
            GillaSkinCatalog.Skin s = GillaSkinCatalog.Of(pickedSkin);
            if (s == null) return;
            disp.wear = action == "WEAR";
            equipping = true;
            dirty = true;
            GillaMonsterSkins.Equip(s.monster, disp.wear ? s.id : "", disp._Act_b__0);
            return;
        }

        if (action == "WEAR" && pickedOutfit >= 1)
        {
            GillaOutfits.MeasureGrip(pickedOutfit - 1);
            Banner("WEARING IT", false);
            Play(equipSound, 0.8f);
            if (tube != null) tube.Flash();
            UpdateTryOn();
            dirty = true;
            return;
        }

        if (action == "EQUIP" && pickedMonster >= 1)
        {
            MonsterCatalog.Entry m = MonsterCatalog.Of(pickedMonster);
            if (m != null)
            {
                MonsterChoice.Pick(m.name);
            }
            Play(equipSound, 0.8f);
            Banner("EQUIPPED", false);
            if (tube != null) tube.Flash();
            UpdateTryOn();
            dirty = true;
            return;
        }

        CosmeticCatalog.Entry e = CosmeticCatalog.Of(picked);
        CosmeticCatalog.Bundle b = LabBundle(pickedBundle);

        if (pickedTitle >= 1)
        {
            bool equip = action == "EQUIP";
            NameTitles.Wear(equip ? pickedTitle : 0);
            Play(equipSound, equip ? 0.8f : 0.6f);
            Banner(equip ? "EQUIPPED" : "TAKEN OFF", false);
            return;
        }

        if (action == "TAKE OFF" && e == null && b == null)
        {
            Unequip();
            return;
        }

        if (b != null && (action == "EQUIP" || action == "TAKE OFF"))
        {
            foreach (byte id in CosmeticCatalog.IdsOf(b))
            {
                if (action == "EQUIP") Cosmetics.Wear(id);
                else Cosmetics.TakeOff(CosmeticCatalog.Of(id).slot);
            }
            Play(equipSound, action == "EQUIP" ? 0.8f : 0.6f);
            Banner(action == "EQUIP" ? "EQUIPPED" : "TAKEN OFF", false);
            UpdateTryOn();
            dirty = true;
            return;
        }

        // Buying with PlayFab coins (the build keeps this path; GILLA-LAB's button never says BUY, the stands do).
        // OWNER: no sign-in (kept off on purpose)
        if (action == "BUY")
        {
            List<byte> list = new List<byte>();
            for (int i = 0; i < cart.Length; i++)
            {
                if (cart[i] != 0) list.Add(cart[i]);
            }
            int total = CartTotal();
            int hand = GillaToast.NearerHand(transform.position);
            string name;
            bool ok;
            if (b != null)
            {
                name = b.label;
                ok = Coins.ShowTotal(b);
            }
            else
            {
                name = list.Count == 1 ? CosmeticCatalog.Of(list[0]).label : list.Count.ToString() + " COSMETICS";
                ok = Coins.DropGrain(list, -1);
            }
            if (!ok)
            {
                Banner("NOT ENOUGH COINS", true);
                GillaToast.NotEnough(hand, total);
                Play(errorSound, 0.7f);
                return;
            }
            GillaToast.Bought(hand, name, total);
            foreach (byte id in b != null ? CosmeticCatalog.IdsOf(b) : list)
            {
                Cosmetics.Wear(id);
            }
            Array.Clear(cart, 0, cart.Length);
            Banner("PURCHASED!", false);
            if (buyCoins != null) buyCoins.Emit(36);
            Play(buySound, 0.9f);
            Play(coinSound, 0.7f);
            Play(sparkleSound, 0.5f);
            reboot = 0f;
            if (tube != null) tube.Flash();
            Refill();
            UpdateTryOn();
            dirty = true;
            return;
        }

        if (action == "EQUIP" && e != null)
        {
            Cosmetics.Wear(picked);
            Play(equipSound, 0.8f);
            Banner("EQUIPPED", false);
        }
        else if (action == "TAKE OFF" && e != null)
        {
            Cosmetics.TakeOff(e.slot);
            Play(equipSound, 0.6f);
            Banner("TAKEN OFF", false);
        }
        UpdateTryOn();
        dirty = true;
    }

    private void Banner(string s, bool bad)
    {
        bannerText = s;
        bannerBad = bad;
        dirty = true;
        banner = 1.6f;
    }

    private int CartTotal()
    {
        CosmeticCatalog.Bundle b = LabBundle(pickedBundle);
        if (b != null)
        {
            return Coins.PickGap(b);
        }
        int total = 0;
        for (int i = 0; i < cart.Length; i++)
        {
            byte id = cart[i];
            if (id == 0) continue;
            CosmeticCatalog.Entry e = CosmeticCatalog.Of(id);
            if (e != null && !Coins.PruneNode(id))
            {
                total += e.price;
            }
        }
        return total;
    }

    // The try-on tube: the monster this tab's about (the little ape on the cosmetic tabs) and what's picked on.
    private void UpdateTryOn()
    {
        if (tube != null)
        {
            if (IsMonsterSkins(category))
            {
                GillaSkinCatalog.Skin s = pickedSkin >= 1 ? GillaSkinCatalog.Of(pickedSkin) : null;
                if (s != null)
                {
                    tube.ShowMonster(MonsterCatalog.Of(MonsterChoice.NumberOf(s.monster)), pickedSkin);
                }
                else
                {
                    int now = MonsterNow;
                    tube.ShowMonster(MonsterCatalog.Of(now), GillaMonsterSkins.WornIndex(now));
                }
            }
            else if (IsMonsters(category))
            {
                if (pickedMonster >= 1)
                {
                    tube.ShowMonster(MonsterCatalog.Of(pickedMonster), GillaMonsterSkins.WornIndex(pickedMonster));
                }
                else
                {
                    int now = MonsterNow;
                    tube.ShowMonster(MonsterCatalog.Of(now), now < 1 ? 0 : GillaMonsterSkins.WornIndex(now));
                }
            }
            else
            {
                tube.ShowMonster(MonsterCatalog.Of(0), 0);
            }
        }

        if (pickedOutfit >= 1)
        {
            GillaOutfits.Outfit o = GillaOutfits.KeepBlur(pickedOutfit - 1);
            if (o != null)
            {
                Array.Copy(GillaOutfits.DrawTablePad(o), tryOn, tryOn.Length);
                if (tube != null) tube.TryOn(tryOn);
                return;
            }
        }

        for (int s = 0; s < tryOn.Length; s++)
        {
            tryOn[s] = cart[s] != 0 ? cart[s] : Cosmetics.In((CosmeticSlot)s);
        }
        CosmeticCatalog.Entry e = CosmeticCatalog.Of(picked);
        if (e != null && (int)e.slot < tryOn.Length)
        {
            tryOn[(int)e.slot] = picked;
        }
        CosmeticCatalog.Bundle b = LabBundle(pickedBundle);
        if (b != null)
        {
            foreach (byte id in CosmeticCatalog.IdsOf(b))
            {
                CosmeticCatalog.Entry be = CosmeticCatalog.Of(id);
                if (be != null && (int)be.slot < tryOn.Length)
                {
                    tryOn[(int)be.slot] = id;
                }
            }
        }
        if (tube != null) tube.TryOn(tryOn);
    }

    // The lists of what this tab shows (the build always lists only what you own: filter 1, SHOW: OWNED).
    private void Refill()
    {
        filter = 1;
        shown.Clear();
        shownBundles.Clear();
        shownTitles.Clear();
        shownOutfits.Clear();
        shownMonsters.Clear();
        shownSkins.Clear();
        CosmeticSlot tab = Categories[category].Item2;
        if (tab == (CosmeticSlot)255)
        {
            for (int i = 0; i < LabBundleCount; i++)
            {
                CosmeticCatalog.Bundle b = LabBundle(i);
                List<byte> ids = CosmeticCatalog.IdsOf(b);
                if (ids.Count < 1) continue;
                bool own = Coins.TurnCurve(b);
                if (!(filter != 1 || own)) continue;
                if (own && filter == 2) continue;
                if (!own && KeptBundle(i)) continue;
                if (__c.__9__170_0 == null) __c.__9__170_0 = __c.__9._Refill_b__170_0;
                byte show = ids.Find(__c.__9__170_0);
                shown.Add(show != 0 ? show : ids[0]);
                shownBundles.Add(i);
            }
        }
        else if (tab == (CosmeticSlot)252)
        {
            foreach (int m in MonsterChoice.Choices())
            {
                shown.Add(0);
                shownMonsters.Add(m);
            }
        }
        else if (tab == (CosmeticSlot)254)
        {
            for (int t = 1; t <= NameTitles.Count; t++)
            {
                if (filter == (NameTitles.MayWear(t) ? 2 : 1)) continue;
                shown.Add(0);
                shownTitles.Add(t);
            }
        }
        else if (tab == (CosmeticSlot)253)
        {
            int n = GillaOutfits.LampTable;
            for (int k = 0; k <= n; k++)
            {
                shown.Add(k == 0 ? (byte)0 : GillaOutfits.LinkSeat(GillaOutfits.KeepBlur(k - 1)));
                shownOutfits.Add(k);
            }
        }
        else if (tab == (CosmeticSlot)251)
        {
            foreach (int s in OwnedSkins())
            {
                shown.Add(0);
                shownSkins.Add(s);
            }
        }
        else
        {
            for (int id = 1; id <= CosmeticCatalog.Count; id++)
            {
                CosmeticCatalog.Entry e = CosmeticCatalog.Of(id);
                if (e == null || !InTab(tab, e.slot) || !string.IsNullOrEmpty(e.wornWith)) continue;
                bool own = Coins.PruneNode((byte)id);
                if (filter == (own ? 2 : 1)) continue;
                if (CosmeticCatalog.OffSale(e) && !own) continue;
                shown.Add((byte)id);
            }
        }

        scroll = Mathf.Clamp(scroll, 0, MaxScroll());
        if (glideDir != 0)
        {
            GlideTiles(glideDir);
            glideDir = 0;
        }
        else
        {
            for (int i = 0; i < tiles.Length; i++)
            {
                Tile t = tiles[i];
                if (t == null) continue;
                ValueTuple<byte, int, int, int, int, int> w = Wanted(i);
                if (t.id != w.Item1 || t.bundle != w.Item2 || t.title != w.Item3 || t.outfit != w.Item4
                    || t.monster != w.Item5 || t.skin != w.Item6)
                {
                    t.bundle = w.Item2;
                    t.title = w.Item3;
                    t.outfit = w.Item4;
                    t.monster = w.Item5;
                    t.skin = w.Item6;
                    Fill(t, w.Item1);
                    t.pop = i * -0.1f;
                    t.at = Vector2.zero;
                }
            }
        }
        UpdateTryOn();
        dirty = true;
    }

    // What tile i of this page is for: (id, bundle, title, outfit, monster, skin).
    private ValueTuple<byte, int, int, int, int, int> Wanted(int i)
    {
        int k = scroll * 4 + i;
        byte id = k < shown.Count ? shown[k] : (byte)0;
        int bundle = k < shownBundles.Count ? shownBundles[k] : -1;
        int title = k < shownTitles.Count ? shownTitles[k] : 0;
        int outfit = k < shownOutfits.Count ? shownOutfits[k] : -1;
        int monster = k < shownMonsters.Count ? shownMonsters[k] : 0;
        int skin = k < shownSkins.Count ? shownSkins[k] : 0;
        return new ValueTuple<byte, int, int, int, int, int>(id, bundle, title, outfit, monster, skin);
    }

    // A page turned (dir 1: down): tiles still on the page slide to their new places, the rest slide off and
    // the new ones slide in.
    private void GlideTiles(int dir)
    {
        Tile[] old = (Tile[])tiles.Clone();
        bool[] used = new bool[old.Length];
        Array.Clear(tiles, 0, tiles.Length);
        bool moved = false;
        for (int i = 0; i < tiles.Length; i++)
        {
            ValueTuple<byte, int, int, int, int, int> w = Wanted(i);
            if (w.Item1 == 0 && w.Item3 == 0 && w.Item4 < 0 && w.Item5 == 0 && w.Item6 == 0) continue;
            for (int j = 0; j < old.Length; j++)
            {
                if (used[j]) continue;
                Tile o = old[j];
                if (o.id == w.Item1 && o.bundle == w.Item2 && o.title == w.Item3 && o.outfit == w.Item4
                    && o.monster == w.Item5 && o.skin == w.Item6)
                {
                    used[j] = true;
                    tiles[i] = o;
                    moved = true;
                    o.at += new Vector2((j % 4 - i % 4) * 62, (j / 4 - i / 4) * 108);
                    break;
                }
            }
        }

        float dist = moved ? 108f : 216f;
        List<Tile> spare = new List<Tile>();
        for (int j = 0; j < old.Length; j++)
        {
            if (used[j]) continue;
            Tile o = old[j];
            if (!Has(o))
            {
                spare.Add(o);
            }
            else
            {
                o.place = TileRect(j);
                o.to = new Vector2(0f, dist * -dir);
                leaving.Add(o);
            }
        }

        for (int i = 0; i < tiles.Length; i++)
        {
            if (tiles[i] != null) continue;
            Tile t;
            if (spare.Count < 1)
            {
                t = MakeTile(i);
            }
            else
            {
                t = spare[spare.Count - 1];
                spare.RemoveAt(spare.Count - 1);
            }
            ValueTuple<byte, int, int, int, int, int> w = Wanted(i);
            bool sameId = t.id == w.Item1;
            t.bundle = w.Item2;
            t.title = w.Item3;
            t.outfit = w.Item4;
            t.monster = w.Item5;
            t.skin = w.Item6;
            if (!sameId || t.model != null || t.monster > 0 || t.skin >= 1)
            {
                Fill(t, w.Item1);
            }
            t.pop = 1f;
            t.at = Has(t) ? new Vector2(0f, dist * dir) : Vector2.zero;
            t.to = Vector2.zero;
            tiles[i] = t;
        }

        foreach (Tile s in spare)
        {
            UnityEngine.Object.Destroy(s.root);
        }
    }

    private int MaxScroll()
    {
        return Mathf.Max((shown.Count + 3) / 4, 2) - 2;
    }

    private static bool Has(Tile t)
    {
        return t.id != 0 || t.title != 0 || t.outfit >= 0 || t.monster > 0 || t.skin > 0;
    }

    private Tile MakeTile(int i)
    {
        Tile t = new Tile();
        t.root = new GameObject("Tile" + i.ToString());
        t.root.transform.SetParent(tileRoot, false);
        Vector2 size = Size;
        float x = (i % 4) * 62 + 161;
        float y = (i / 4) * 108 + 68;
        t.root.transform.localPosition = new Vector3(((x + 0.5f) / 512f - 0.5f) * size.x, (0.5f - (y + 0.5f) / 256f) * size.y, -0.06f);
        t.root.SetActive(false);
        return t;
    }

    // The tile's 3D model: the cosmetic (an eye texture on a ball for eyes), or its monster / skinned monster.
    private void Fill(Tile t, byte id)
    {
        t.id = id;
        if (t.model != null)
        {
            UnityEngine.Object.Destroy(t.model);
        }
        t.model = null;
        if (t.skin >= 1)
        {
            FillSkin(t);
            return;
        }
        if (t.monster >= 1)
        {
            FillMonster(t, t.monster);
            return;
        }
        CosmeticCatalog.Entry e = CosmeticCatalog.Of(id);
        if (e == null) return;

        GameObject go;
        if (e.slot == CosmeticSlot.Eyes)
        {
            go = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            Collider col = go.GetComponent<Collider>();
            if (col != null) UnityEngine.Object.Destroy(col);
            MeshRenderer mr = go.GetComponent<MeshRenderer>();
            mr.sharedMaterial = wire;
            MaterialPropertyBlock mpb = new MaterialPropertyBlock();
            // RECOVERY: unsure — the build sets it unguarded; a null eye texture would throw here
            if (e.eyeTexture != null) mpb.SetTexture(BaseMap, e.eyeTexture);
            mpb.SetColor("_BaseColor", Color.white);
            mr.SetPropertyBlock(mpb);
        }
        else
        {
            if (e.prefab == null) return;
            go = CosmeticCatalog.Display(e);
            if (go == null) return;
            CosmeticMotion motion = go.GetComponent<CosmeticMotion>();
            if (motion != null)
            {
                motion.idleSpin = 240f;
            }
        }

        Renderer[] rends = go.GetComponentsInChildren<Renderer>();
        float scale = 1f;
        Vector3 center = Vector3.zero;
        if (rends.Length > 0)
        {
            Bounds bounds = rends[0].bounds;
            for (int i = 1; i < rends.Length; i++)
            {
                bounds.Encapsulate(rends[i].bounds);
            }
            Vector3 sz = bounds.size;
            float max = Mathf.Max(Mathf.Max(sz.x, sz.y), Mathf.Max(sz.z, 0.02f));
            scale = 0.12f / max;
            center = bounds.center - go.transform.position;
        }

        GameObject model = new GameObject("Model");
        model.transform.SetParent(t.root.transform, false);
        go.transform.SetParent(model.transform, false);
        if (e.slot == CosmeticSlot.Eyes)
        {
            go.transform.localRotation = Quaternion.Inverse(model.transform.rotation)
                * Quaternion.AngleAxis(e.eyeTurn, tileRoot.up)
                * Quaternion.FromToRotation(Vector3.up, -tileRoot.forward);
        }
        else
        {
            go.transform.localRotation = Quaternion.identity;
        }
        go.transform.localScale = Vector3.one * scale;
        go.transform.localPosition = -center * scale;
        foreach (Renderer r in go.GetComponentsInChildren<Renderer>())
        {
            r.shadowCastingMode = ShadowCastingMode.Off;
        }
        t.model = model;
    }

    private void ShowTiles(float on, float dt)
    {
        for (int i = 0; i < tiles.Length; i++)
        {
            ShowTile(tiles[i], TileRect(i), on, dt);
        }
        for (int i = leaving.Count - 1; i >= 0; i--)
        {
            Tile t = leaving[i];
            ShowTile(t, t.place, on, dt);
            if (on < 1f || (t.at - t.to).sqrMagnitude < 1e-10f)
            {
                UnityEngine.Object.Destroy(t.root);
                leaving.RemoveAt(i);
                dirty = true;
            }
        }
    }

    // A tile's 3D model: over its tile (gliding with it, faded at the grid's top and bottom), swelling when
    // the finger's over it or it's picked, leaning toward the finger and turning slowly.
    private void ShowTile(Tile t, RectInt place, float on, float dt)
    {
        bool show = on >= 1f && Has(t);
        if (t.root.activeSelf != show)
        {
            t.root.SetActive(show);
        }
        if (!show) return;

        if (t.pop < 1f) dirty = true;
        t.pop = Mathf.Min(dt / 1.4f + t.pop, 1f);

        float d = (t.at - t.to).sqrMagnitude;
        if (d >= 1e-10f)
        {
            if (d < 0.25f) t.at = t.to;
            else t.at = t.at + (t.to - t.at) * Mathf.Clamp01(1f - Mathf.Exp(dt * -12f));
            dirty = true;
        }

        float yy = t.at.y + (place.y + 40);
        float fade = Mathf.Clamp01(Mathf.Min(yy - 28f, 240f - yy) / 34f);
        float lx = ((t.at.x + (place.x + place.width / 2)) + 0.5f) * (1f / 512f) - 0.5f;
        float ly = (yy + 0.5f) * -(1f / 256f) + 0.5f;
        Vector2 size = Size;
        t.root.transform.localPosition = new Vector3(lx * size.x, ly * size.y, -0.06f);

        int k = Array.IndexOf(tiles, t);
        bool hover = k >= 0 && hovered == "tile" + k.ToString();
        bool sel = IsPicked(t);
        float target = sel ? 1.18f : (hover ? 1.1f : 1f);
        float step = Mathf.Min(dt, 0.05f);
        t.kV += step * (t.kV * -11.7f + (t.k - target) * -169f);
        t.k += step * t.kV;

        Vector2 leanTo;
        if (hover)
        {
            Vector2 s1 = Size;
            float px0 = lx * s1.x;
            float py0 = ly * s1.y;
            Vector2 s2 = Size;
            leanTo = new Vector2(
                Mathf.Clamp((overAt.x - px0) / (s2.x * 0.07f), -1f, 1f),
                Mathf.Clamp((overAt.y - py0) / (s2.y * 0.12f), -1f, 1f));
        }
        else
        {
            leanTo = Vector2.zero;
        }
        Spring2(ref t.lean, ref t.leanV, leanTo, 11f, 0.5f, dt);

        float bob = 0f;
        if (sel)
        {
            bob = Mathf.Sin(Time.time * 3f + k) * 0.004f;
        }
        t.root.transform.localPosition = t.root.transform.localPosition + new Vector3(0f, bob, 0f);
        t.root.transform.localRotation = Quaternion.Euler(t.lean.y * 18f, 0f, t.lean.x * -18f);
        t.root.transform.localScale = Vector3.one * Elastic(t.pop) * fade * t.k;

        CosmeticCatalog.Entry e = CosmeticCatalog.Of(t.id);
        float spin = hover ? 140f : (sel ? 80f : 40f);
        if (t.model != null && !(e != null && e.slot == CosmeticSlot.Eyes))
        {
            t.model.transform.Rotate(0f, spin * dt, 0f, Space.World);
        }
    }

    // 0 to 1 with an elastic overshoot (the tiles' pop in).
    private static float Elastic(float k)
    {
        if (k <= 0f) return 0f;
        if (k >= 1f) return 1f;
        return Mathf.Pow(2f, k * -10f) * Mathf.Sin((k * 10f - 0.75f) * 2.0943952f) + 1f;
    }

    private void Draw()
    {
        dirty = false;
        bool full = awake <= 0f || awake >= 1f;
        if (full || !drawn || reboot >= 0f)
        {
            GillaBoardLook.Clear(px, 512, 256);
            if (awake > 0f)
            {
                DrawUi();
            }
            else if (title != null)
            {
                ScreenFont.Style style = new ScreenFont.Style();
                style.scale = 3;
                style.colours = new Color32[] { Dark, Dark };
                title.DrawCentred(px, 512, 256, 256, 116, "GILLA-LAB", style);
            }
            if (reboot >= 0f)
            {
                Glitch(reboot);
            }
            drawn = awake > 0f && reboot < 0f;
        }
        if (full)
        {
            tex.SetPixels32(px);
        }
        else
        {
            // Booting or going dark: the screen wipes in (or out) from the top, a bright line at its edge.
            float s = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(awake));
            GillaBoardLook.Wipe(tex, px, 512, 256, Mathf.RoundToInt(s * 256f), Black, Scan, new Color32?(Line));
        }
        tex.Apply(true);
        if (block == null)
        {
            block = new MaterialPropertyBlock();
        }
        screen.GetPropertyBlock(block);
        block.SetTexture(BaseMap, tex);
        screen.SetPropertyBlock(block);
    }
}
