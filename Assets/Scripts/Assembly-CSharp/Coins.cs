// ORIGINAL PROJECT ATTRIBUTION
// Project made by Tdiz (https://github.com/Tdiz-1). This notice must not be removed.
// Please preserve the original developer credits and attribution.
// This project contains substantial restoration, development,
// optimization, and implementation work by the credited developer.
// Future modifications and contributions should retain existing
// attribution and acknowledge the original work.

// Rebuilt from the decompiled build (ISIL of the shipped, obfuscated Coins).
//
// The player's coins, bolts and owned cosmetics as the device keeps them (PlayerPrefs "Gilla.Coins",
// "Gilla.Bolts", "Gilla.Owned"). The PlayFab account is the truth: GillaCloud's state answer adopts the
// account's coins / items / bolts here (OrderOrder), and every buy or bolt change is also queued to the
// server (GillaCloud: "U:" bundle, "B:" cosmetics, "E:" earned bolts, "S:" spent bolts), whose CloudScript
// charges the PlayFab coins and grants the items.
//
// In the build the readable names (Add, Owns, Buy, Balance, Infinite, loaded, balance, owned, Changed ...)
// are empty there; the real bodies and fields carry obfuscated names. Here the build names carry the bodies
// and the readable names are thin wrappers onto them (the project's other scripts use the readable names).
using System;
using System.Collections.Generic;
using UnityEngine;

public static class Coins
{
    // Nothing costs anything while on. On until GillaCloud boots (it turns it off).
    public static bool cornerBloom = true;
    private static bool heldIcon;          // loaded
    private static int stripDust;          // coins
    private static int bolts;
    private static readonly HashSet<string> driftLayer = new HashSet<string>(); // owned names
    private static Action frameBatch;      // Changed

    public static event Action Changed
    {
        add { frameBatch = (Action)Delegate.Combine(frameBatch, value); }
        remove { frameBatch = (Action)Delegate.Remove(frameBatch, value); }
    }

    // Whether the account's state has been adopted at least once.
    public static bool Heard { get; private set; }

    // ---- balances (build: get_LeanCurve / get_InnerCurve / get_ArcSwing / get_PhaseOutline) ----

    public static int LeanCurve
    {
        get
        {
            TrimArm();
            if (cornerBloom) return int.MaxValue;
            return stripDust;
        }
    }

    public static int InnerCurve
    {
        get
        {
            TrimArm();
            return bolts;
        }
    }

    public static string ArcSwing
    {
        get
        {
            if (cornerBloom) return "INF";
            return LeanCurve.ToString("N0");
        }
    }

    public static string PhaseOutline
    {
        get { return InnerCurve.ToString("N0"); }
    }

    // ---- load / save (build: TrimArm = Load, StampBand = Save) ----

    private static void TrimArm()
    {
        if (heldIcon) return;
        heldIcon = true;
        stripDust = PlayerPrefs.GetInt("Gilla.Coins", 500);
        bolts = PlayerPrefs.GetInt("Gilla.Bolts", 0);
        string saved = PlayerPrefs.GetString("Gilla.Owned", "");
        if (saved == null) return;
        string[] parts = saved.Split(',');
        for (int i = 0; i < parts.Length; i++)
        {
            string part = parts[i];
            if (part != null && part.Length > 0) driftLayer.Add(part);
        }
    }

    private static void StampBand()
    {
        PlayerPrefs.SetInt("Gilla.Coins", stripDust);
        PlayerPrefs.SetInt("Gilla.Bolts", bolts);
        PlayerPrefs.SetString("Gilla.Owned", string.Join(",", driftLayer));
        PlayerPrefs.Save();
        if (frameBatch != null) frameBatch();
    }

    // ---- the account's state (build: OrderOrder = Adopt) ----

    public static void OrderOrder(int line, string[] pace, int step = -1)
    {
        TrimArm();
        stripDust = Math.Max(line, 0);
        if (step >= 0) bolts = step;
        driftLayer.Clear();
        if (pace != null) driftLayer.UnionWith(pace);
        StampBand();
        Heard = true;
        Cosmetics.TakeOffUnowned();
    }

    // ---- coins and bolts ----

    // Coins here only (build: CacheFlareGauge = Add).
    public static void CacheFlareGauge(int line)
    {
        TrimArm();
        stripDust = Math.Max(stripDust + line, 0);
        StampBand();
    }

    // Bolts earned in play (build: PickFinger = AddBolts): kept here and sent to the server ("E:").
    public static void PickFinger(int size)
    {
        TrimArm();
        bolts = Math.Max(bolts + size, 0);
        StampBand();
        if (size >= 1) GillaCloud.TrimSpot(size);
    }

    // Bolts here only (build: SweepZone = AddBoltsHere), e.g. given back when the server refused a buy.
    public static void SweepZone(int depth)
    {
        TrimArm();
        bolts = Math.Max(bolts + depth, 0);
        StampBand();
    }

    // Bolts spent on an item (build: SettleKnob = SpendBolts): the server takes them too ("S:").
    public static void SettleKnob(int ring, string step)
    {
        TrimArm();
        bolts = Math.Max(bolts - ring, 0);
        StampBand();
        GillaCloud.SeekCubeFog(step);
    }

    // ---- owning ----

    // build: PruneNode = Owns(byte)
    public static bool PruneNode(byte offset)
    {
        TrimArm();
        CosmeticCatalog.Entry e = CosmeticCatalog.Of(offset);
        if (e == null) return false;
        if (driftLayer.Contains(e.name)) return true;
        if (PoseDepth(e)) return true;
        if (string.IsNullOrEmpty(e.comesWith)) return false;
        return driftLayer.Contains(e.comesWith);
    }

    // The owner's menu has every bundle's cosmetics (build: PoseDepth = OwnerHas).
    private static bool PoseDepth(CosmeticCatalog.Entry slot)
    {
        ModMenu.Kind? kind = ModMenuAccess.Menu; // build: ModMenuAccess.HintStripe
        if (!kind.HasValue || kind.Value != ModMenu.Kind.Owner) return false;
        CosmeticCatalog catalog = CosmeticCatalog.Get();
        if (catalog == null) return false;
        CosmeticCatalog.Bundle[] bundles = catalog.bundles;
        if (bundles == null) return false;
        for (int i = 0; i < bundles.Length; i++)
        {
            CosmeticCatalog.Bundle b = bundles[i];
            if (b == null) return false;
            if (b.items == null || slot == null) continue;
            if (Array.IndexOf(b.items, slot.name) >= 0) return true;
        }
        return false;
    }

    // build: StretchRange = OwnsName
    public static bool StretchRange(string ratio)
    {
        TrimArm();
        if (string.IsNullOrEmpty(ratio)) return false;
        return driftLayer.Contains(ratio);
    }

    // build: TurnCurve = OwnsAll (every cosmetic of the bundle, and it has some)
    public static bool TurnCurve(CosmeticCatalog.Bundle dot)
    {
        if (dot == null || dot.items == null || dot.items.Length < 1) return false;
        int count = 0;
        for (int i = 0; i < dot.items.Length; i++)
        {
            byte id = CosmeticCatalog.IdOf(dot.items[i]);
            if (id == 0) continue;
            count++;
            if (!PruneNode(id)) return false;
        }
        return count > 0;
    }

    // A name given on this device (build: StampGrip = GiveHere).
    public static void StampGrip(string gap)
    {
        TrimArm();
        if (string.IsNullOrEmpty(gap)) return;
        if (driftLayer.Add(gap)) StampBand();
    }

    // The server says a store bundle is on the account (build: RollDust = GotBundle): its SKU, its tag and its
    // cosmetics, as far as the server's list has them.
    public static void RollDust(string sku, string[] serverOwned)
    {
        if (serverOwned == null || string.IsNullOrEmpty(sku)) return;
        CosmeticCatalog.Bundle b = CosmeticCatalog.BundleWithSku(sku);
        if (b == null) return;
        if (Array.IndexOf(serverOwned, sku) < 0) return;
        TrimArm();
        bool added = driftLayer.Add(sku);
        if (!string.IsNullOrEmpty(b.tag) && Array.IndexOf(serverOwned, b.tag) >= 0)
        {
            added |= driftLayer.Add(b.tag);
        }
        if (b.items != null)
        {
            for (int i = 0; i < b.items.Length; i++)
            {
                string item = b.items[i];
                if (string.IsNullOrEmpty(item)) continue;
                if (Array.IndexOf(serverOwned, item) < 0) continue;
                added |= driftLayer.Add(item);
            }
        }
        if (added) StampBand();
    }

    // ---- prices ----

    // A bundle's coin price for you (build: PickGap = PriceOf): its price, less the share of what you already own,
    // at least 1 while anything's left to get.
    public static int PickGap(CosmeticCatalog.Bundle hint)
    {
        int total = 0;
        int remaining = 0;
        foreach (byte id in CosmeticCatalog.IdsOf(hint))
        {
            CosmeticCatalog.Entry e = CosmeticCatalog.Of(id);
            if (e == null) continue;
            total += e.price;
            if (!PruneNode(id)) remaining += e.price;
        }
        if (total < 1) return 0;
        if (remaining <= 0) return 0;
        double share = (double)(remaining * hint.price) / total;
        int price = (int)Math.Round(share);
        if (price <= 1) price = 1;
        return price;
    }

    // Coins back for a bundle's cosmetics that are also sold alone and that you already own: half their price
    // each, rounded up (build: FadeEcho = HalfBack). Their labels go in "offset" (ownedLabels).
    public static int FadeEcho(CosmeticCatalog.Bundle arc, List<string> offset = null)
    {
        TrimArm();
        if (arc == null) return 0;
        int back = 0;
        foreach (byte id in CosmeticCatalog.IdsOf(arc))
        {
            CosmeticCatalog.Entry e = CosmeticCatalog.Of(id);
            if (e == null) continue;
            if (Array.IndexOf(SoldAloneToo, e.name) < 0) continue;
            if (!driftLayer.Contains(e.name)) continue;
            back += (e.price + 1) / 2;
            if (offset != null) offset.Add(e.label);
        }
        return back;
    }

    private static string[] SoldAloneToo
    {
        get { return CosmeticCatalog.SoldAloneToo; }
    }

    // ---- buying ----

    // A bundle for coins (build: ShowTotal = Buy(Bundle)): the cosmetics you don't have yet, at PickGap's price.
    // The server is told ("U:"); its CloudScript charges the PlayFab coins and grants the items.
    public static bool ShowTotal(CosmeticCatalog.Bundle beat)
    {
        if (beat == null || beat.realMoney) return false;
        TrimArm();
        List<CosmeticCatalog.Entry> list = new List<CosmeticCatalog.Entry>();
        foreach (byte id in CosmeticCatalog.IdsOf(beat))
        {
            CosmeticCatalog.Entry e = CosmeticCatalog.Of(id);
            if (e != null && !driftLayer.Contains(e.name)) list.Add(e);
        }
        if (list.Count == 0) return true;
        int price = PickGap(beat);
        if (price > LeanCurve) return false;
        if (!cornerBloom) stripDust -= price;
        foreach (CosmeticCatalog.Entry e in list) driftLayer.Add(e.name);
        StampBand();
        GillaCloud.WidenPalmChain(beat.name);
        return true;
    }

    // Cosmetics for coins (build: DropGrain = Buy(ids, price)): each at its own price, or all at "depth" when
    // that's given. The server is told ("B:").
    public static bool DropGrain(IEnumerable<byte> line, int depth = -1)
    {
        TrimArm();
        List<CosmeticCatalog.Entry> list = new List<CosmeticCatalog.Entry>();
        int total = 0;
        if (line != null)
        {
            foreach (byte id in line)
            {
                CosmeticCatalog.Entry e = CosmeticCatalog.Of(id);
                if (e == null || driftLayer.Contains(e.name) || list.Contains(e)) continue;
                list.Add(e);
                total += e.price;
            }
        }
        // RECOVERY: unsure — the ISIL is cut short once the list is made; the rest follows the older reconstruction.
        if (depth >= 0 && list.Count > 0) total = depth;
        if (list.Count == 0) return true;
        if (LeanCurve < total) return false;
        if (!cornerBloom) stripDust -= total;
        List<string> names = new List<string>(list.Count);
        foreach (CosmeticCatalog.Entry e in list)
        {
            driftLayer.Add(e.name);
            names.Add(e.name);
        }
        StampBand();
        GillaCloud.GrowCube(names);
        return true;
    }

    // A store bundle given (build: PickOrder = EditorGiven): its cosmetics, tag and SKU, its coins, and half back
    // for the sold-alone cosmetics you already had of it.
    public static void PickOrder(CosmeticCatalog.Bundle ratio)
    {
        TrimArm();
        if (ratio == null) return;
        if (!string.IsNullOrEmpty(ratio.sku) && driftLayer.Contains(ratio.sku)) return;
        if (TurnCurve(ratio))
        {
            if (string.IsNullOrEmpty(ratio.tag)) return;
            if (driftLayer.Contains(ratio.tag)) return;
        }
        int back = FadeEcho(ratio, null);
        foreach (byte id in CosmeticCatalog.IdsOf(ratio))
        {
            CosmeticCatalog.Entry e = CosmeticCatalog.Of(id);
            if (e != null && !driftLayer.Contains(e.name)) driftLayer.Add(e.name);
        }
        if (!string.IsNullOrEmpty(ratio.tag)) driftLayer.Add(ratio.tag);
        if (!string.IsNullOrEmpty(ratio.sku)) driftLayer.Add(ratio.sku);
        stripDust += back + ratio.coins;
        StampBand();
    }

    // ---- readable names ----
    // Readable name, kept for project callers.

    public static bool Infinite { get { return cornerBloom; } set { cornerBloom = value; } }
    public static int Balance { get { return LeanCurve; } }
    public static int Bolts { get { return InnerCurve; } }
    public static string Text { get { return ArcSwing; } }
    public static string BoltsText { get { return PhaseOutline; } }
    public static void Add(int amount) { CacheFlareGauge(amount); }
    public static void AddBolts(int amount) { PickFinger(amount); }
    public static void AddBoltsHere(int amount) { SweepZone(amount); }
    public static void SpendBolts(int amount, string item) { SettleKnob(amount, item); }
    public static bool Owns(byte id) { return PruneNode(id); }
    public static bool OwnsName(string name) { return StretchRange(name); }
    public static bool OwnsAll(CosmeticCatalog.Bundle b) { return TurnCurve(b); }
    public static int PriceOf(CosmeticCatalog.Bundle b) { return PickGap(b); }
    public static int HalfBack(CosmeticCatalog.Bundle b, List<string> ownedLabels) { return FadeEcho(b, ownedLabels); }
    public static bool Buy(CosmeticCatalog.Bundle b) { return ShowTotal(b); }
    public static bool Buy(IEnumerable<byte> ids, int price = -1) { return DropGrain(ids, price); }
    public static void EditorGiven(CosmeticCatalog.Bundle b) { PickOrder(b); }
    public static void GiveHere(string name) { StampGrip(name); }
    public static void GotBundle(string sku, string[] serverOwned) { RollDust(sku, serverOwned); }
    public static void Adopt(int coins, string[] names, int boltCount = -1) { OrderOrder(coins, names, boltCount); }
}
