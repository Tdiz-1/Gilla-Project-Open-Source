// ORIGINAL PROJECT ATTRIBUTION
// Project made by Tdiz (https://github.com/Tdiz-1). This notice must not be removed.
// Please preserve the original developer credits and attribution.
// This project contains substantial restoration, development,
// optimization, and implementation work by the credited developer.
// Future modifications and contributions should retain existing
// attribution and acknowledge the original work.

// Rebuilt from the decompiled IL2CPP build (CosmeticCatalog.c.txt), not the original source.
using System;
using System.Collections.Generic;
using UnityEngine;

[CreateAssetMenu(menuName = "Gilla/Cosmetic Catalog")]
public class CosmeticCatalog : ScriptableObject
{
    [Serializable]
    public class Entry
    {
        public string name;
        [Tooltip("Its name on the shop's screens.")]
        public string label;
        public CosmeticSlot slot;
        [Tooltip("What it costs, in coins.")]
        public int price = 300;
        [Tooltip("The model (every slot but Eyes).")]
        public GameObject prefab;
        [Tooltip("Eyes: the ape's eye texture it swaps in.")]
        public Texture2D eyeTexture;
        [Tooltip("Eyes: how big the eyeballs are (1 = the ape's own).")]
        public float eyeScale = 1f;
        [Tooltip("Eyes: how far the eyeballs are turned out from straight ahead, each to its own side, in degrees (0 = as the ape's own).")]
        public float eyeTurn;
        [Tooltip("Eyes: a material of its own, in place of the ape's (the VIP's glowing yellow eyes). None: eyeTexture on the ape's own material.")]
        public Material eyeMaterial;
        [Tooltip("Owned by whoever owns this other cosmetic (by name) too. The VIP's eyes, split off its suit on 2026-11-07, come with the suit, so whoever had VIP has them.")]
        public string comesWith;
        [Tooltip("Worn with this skin (by name) and never on its own: not in the shop, the GILLA-LAB or its bundle's list (the VIP's tie, part of the suit since 2026-11-07).")]
        public string wornWith;
        [Tooltip("Not for sale: any more (its bundle was scrapped), or ever (it's given: the Discord's samurai hat). It keeps its number, and whoever has it keeps it.")]
        public bool retired;
        [Tooltip("Face: worn, the mouth doesn't move with the voice (a pacifier). The eyes carry on.")]
        public bool shutsMouth;
        [Tooltip("Head: worn, the ape's ears are tucked flat under it (a hat that comes down over them: the bucket hat; CosmeticWearer.TuckEars).")]
        public bool tucksEars;
    }

    [Serializable]
    public class Bundle
    {
        public string name;
        [Tooltip("Its name on the shop's screens.")]
        public string label;
        [Tooltip("Its cosmetics, by name.")]
        public string[] items = new string[0];
        [Tooltip("What the lot cost in coins, before every bundle was for real money (2026-11-06): kept, but nothing charges it.")]
        public int price = 5000;
        [Tooltip("Coins that come with it (the VIP bundle's 1,000), once.")]
        public int coins;
        [Tooltip("Bought with real money (Meta's in-app purchases), not coins.")]
        public bool realMoney;
        [Tooltip("Its add-on on Meta's Developer Dashboard (real money), exactly: the server's too.")]
        public string sku;
        [Tooltip("What its price says in the editor, which has no Meta. In the game it's Meta's word, in the player's own money.")]
        public string usd;
        [Tooltip("A name tag that comes with it: NameTitles' item for it (VIP's).")]
        public string tag;
        [Tooltip("For good, once its add-on's yours: every XP half as much again, halves rounded up (VIP's: the user, 2026-11-06, \"1.5x permanent xp boost\"). The server goes by the add-on's SKU in your account: GillaLevel.ForYou shows the same.")]
        public bool xpBoost;
        [Tooltip("For good, once its add-on's yours: this many daily coins in place of the usual 100 (VIP's 150). 0: the usual.")]
        public int dailyCoins;
        [Tooltip("(the Christmas build's) When it's sold: Always; Everyday (every day but Christmas: its stand gives way to a Christmas bundle's, as the Cowboy's does); or only at Christmas.")]
        public Sold sold;
    }

    // When a bundle's sold (the Christmas build's CosmeticCatalog.Sold).
    public enum Sold
    {
        Always,
        Everyday,
        Christmas
    }

    // RECOVERY: kept for project callers (not in build) - the project's list of Christmas cosmetics sold on their own.
    public static readonly string[] ChristmasAlone = new string[]
    {
        "ReindeerAntlers", "RudolphNose", "PenguinHat", "SnowGlobeHead", "TreeHat", "GiftBoxHat",
        "GingerbreadHouseHat", "IceBlockHead", "TangledLights", "LightUpSweater", "GingerbreadMan",
    };

    public Entry[] cosmetics = new Entry[0];
    public Bundle[] bundles = new Bundle[0];

    private static CosmeticCatalog loaded;
    // name -> id (index + 1), made from idsFor's cosmetics while it had idsMadeFrom of them.
    private static Dictionary<string, byte> idsByName;
    private static CosmeticCatalog idsFor;
    private static int idsMadeFrom;
    // The bundles for sale now, and the rest (out of season, plus the scrapped ones) that whoever has keeps.
    private static Bundle[] soldNow;
    private static Bundle[] keptNow;
    // Cosmetics of the bundles not sold now (and not in one that is), so not for sale on their own either.
    private static HashSet<string> offSeason;
    private static CosmeticCatalog sortedFor;
    private static Bundle[] sortedFrom;
    private static bool sortedChristmas;
    // The bundles that were scrapped (taken out of the shop): not sold, but kept by whoever has them.
    private static readonly Bundle[] retiredBundles = new Bundle[]
    {
        new Bundle
        {
            name = "OGPack",
            label = "OG PACK",
            items = new string[] { "OGBadge", "OGGlasses", "OGMonkey" },
            coins = 2500,
            realMoney = true,
            sku = "gilla_bundle_og",
            usd = "$4.99",
        },
    };
    // Cosmetics in a bundle that are sold on their own too, whatever the bundle's season.
    public static readonly string[] SoldAloneToo = new string[] { "BuckTeeth" };
    private static readonly Bundle[] none = new Bundle[0];

    public static CosmeticCatalog Get()
    {
        if (loaded == null)
        {
            loaded = Resources.Load<CosmeticCatalog>("CosmeticCatalog");
        }
        return loaded;
    }

    public static Entry Of(int id)
    {
        CosmeticCatalog c = Get();
        bool ok = c != null;
        if (id < 1 || !ok)
        {
            return null;
        }
        if (c.cosmetics.Length < id)
        {
            return null;
        }
        return c.cosmetics[id - 1];
    }

    public static byte IdOf(string name)
    {
        CosmeticCatalog c = Get();
        if (c == null)
        {
            return 0;
        }
        if (name == null)
        {
            // An entry with no name.
            for (int i = 0; i < c.cosmetics.Length; i++)
            {
                if (c.cosmetics[i].name == null)
                {
                    return (byte)(i + 1);
                }
            }
            return 0;
        }
        if (idsByName == null || idsFor != c || idsMadeFrom != c.cosmetics.Length)
        {
            MakeIds(c);
        }
        byte id;
        if (idsByName.TryGetValue(name, out id))
        {
            Entry e = c.cosmetics[id - 1];
            if (e != null && e.name == name)
            {
                return id;
            }
        }
        // Not known (or stale): in the editor the catalog may have been edited, so look again.
        if (id == 0 && Application.isPlaying)
        {
            return 0;
        }
        MakeIds(c);
        return idsByName.TryGetValue(name, out id) ? id : (byte)0;
    }

    private static void MakeIds(CosmeticCatalog c)
    {
        idsFor = c;
        idsMadeFrom = c.cosmetics.Length;
        idsByName = new Dictionary<string, byte>();
        for (int i = 0; i < c.cosmetics.Length; i++)
        {
            Entry e = c.cosmetics[i];
            if (e == null || e.name == null)
            {
                continue;
            }
            if (!idsByName.ContainsKey(e.name))
            {
                idsByName[e.name] = (byte)(i + 1);
            }
        }
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ForgetIds()
    {
        // RECOVERY: unsure — the build's attribute isn't in the dump; read as a domain-reload reset.
        idsByName = null;
        idsFor = null;
        soldNow = null;
    }

    public static int Count
    {
        get
        {
            if (Get() != null)
            {
                return Get().cosmetics.Length;
            }
            return 0;
        }
    }

    // The bundles for sale now (in their season).
    public static int BundleCount
    {
        get
        {
            SortBundles();
            return soldNow.Length;
        }
    }

    public static Bundle BundleAt(int i)
    {
        SortBundles();
        if (i < 0 || soldNow == null || i >= soldNow.Length)
        {
            return null;
        }
        return soldNow[i];
    }

    // Whether a bundle's for sale now (its season).
    public static bool SoldNow(Bundle b)
    {
        if (b == null)
        {
            return false;
        }
        Sold sold = b.sold;
        if (sold == Sold.Always)
        {
            return true;
        }
        return sold == (GillaSeason.Christmas ? Sold.Christmas : Sold.Everyday);
    }

    // Splits the catalog's bundles into the ones sold now and the ones kept (out of season, or scrapped), and
    // works out which cosmetics are off sale with them. Done again when the catalog or the season changes.
    private static void SortBundles()
    {
        CosmeticCatalog c = Get();
        Bundle[] from = c != null ? c.bundles : null;
        bool christmas = GillaSeason.Christmas;
        if (soldNow != null && sortedFor == c && sortedFrom == from && sortedChristmas == christmas)
        {
            return;
        }
        List<Bundle> sold = new List<Bundle>();
        List<Bundle> kept = new List<Bundle>(retiredBundles);
        offSeason = new HashSet<string>();
        if (from != null)
        {
            for (int i = 0; i < from.Length; i++)
            {
                Bundle b = from[i];
                if (b == null)
                {
                    continue;
                }
                bool now = b.sold == Sold.Always || b.sold == (christmas ? Sold.Christmas : Sold.Everyday);
                (now ? sold : kept).Add(b);
                if (now || b.items == null)
                {
                    continue;
                }
                for (int k = 0; k < b.items.Length; k++)
                {
                    offSeason.Add(b.items[k]);
                }
            }
            // A cosmetic in a bundle that's sold now is on sale, whatever other bundle it's also in.
            foreach (Bundle b in sold)
            {
                if (b.items == null)
                {
                    continue;
                }
                for (int k = 0; k < b.items.Length; k++)
                {
                    offSeason.Remove(b.items[k]);
                }
            }
            for (int k = 0; k < SoldAloneToo.Length; k++)
            {
                offSeason.Remove(SoldAloneToo[k]);
            }
        }
        soldNow = sold.ToArray();
        keptNow = kept.ToArray();
        sortedFor = c;
        sortedFrom = from;
        sortedChristmas = christmas;
    }

    // Not for sale now: retired, or one of an out-of-season bundle's. (Whoever has it keeps it either way.)
    public static bool OffSale(Entry e)
    {
        if (e == null || e.retired)
        {
            return true;
        }
        SortBundles();
        return offSeason.Contains(e.name);
    }

    // The bundles not sold now that whoever has keeps (out of season, and the scrapped ones).
    public static int RetiredBundleCount
    {
        get
        {
            SortBundles();
            return keptNow.Length;
        }
    }

    public static Bundle RetiredBundleAt(int i)
    {
        SortBundles();
        if (i < 0 || keptNow == null || i >= keptNow.Length)
        {
            return null;
        }
        return keptNow[i];
    }

    public static Bundle BundleNamed(string name)
    {
        Bundle[] all = All;
        if (all == null)
        {
            return null;
        }
        for (int i = 0; i < all.Length; i++)
        {
            if (all[i] != null && all[i].name == name)
            {
                return all[i];
            }
        }
        return null;
    }

    public static Bundle BundleWithSku(string sku)
    {
        Bundle[] all = All;
        if (all == null)
        {
            return null;
        }
        for (int i = 0; i < all.Length; i++)
        {
            if (all[i] != null && all[i].sku == sku)
            {
                return all[i];
            }
        }
        return null;
    }

    // Every bundle in the catalog, sold now or not.
    public static Bundle[] All
    {
        get
        {
            if (Get() != null && Get().bundles != null)
            {
                return Get().bundles;
            }
            return none;
        }
    }

    public static List<byte> IdsOf(Bundle b)
    {
        List<byte> ids = new List<byte>();
        if (b == null || b.items == null)
        {
            return ids;
        }
        for (int i = 0; i < b.items.Length; i++)
        {
            byte id = IdOf(b.items[i]);
            if (id != 0)
            {
                ids.Add(id);
            }
        }
        return ids;
    }

    public static List<Entry> WornWith(string skin)
    {
        List<Entry> list = new List<Entry>();
        CosmeticCatalog c = Get();
        if (c != null && !string.IsNullOrEmpty(skin))
        {
            Entry[] arr = c.cosmetics;
            for (int i = 0; i < arr.Length; i++)
            {
                Entry item = arr[i];
                if (item != null && item.wornWith == skin && item.prefab != null)
                {
                    list.Add(item);
                }
            }
        }
        return list;
    }

    public static GameObject Display(Entry e)
    {
        if (e == null) return null;
        if (e.prefab == null) return null;
        GameObject go = UnityEngine.Object.Instantiate<GameObject>(e.prefab);
        go.name = e.prefab.name;
        if (e.slot == CosmeticSlot.Toy)
        {
            MonoBehaviour[] behaviours = go.GetComponentsInChildren<MonoBehaviour>(true);
            for (int i = 0; i < behaviours.Length; i++)
            {
                MonoBehaviour mb = behaviours[i];
                if (!(mb is CosmeticMotion) && !(mb is CosmeticFloppy))
                {
                    mb.enabled = false;
                }
            }
        }
        else if (e.slot == CosmeticSlot.Skin)
        {
            foreach (Transform child in go.transform)
            {
                if (child.name != "Display")
                {
                    child.gameObject.SetActive(false);
                }
            }
            MonoBehaviour[] behaviours = go.GetComponentsInChildren<MonoBehaviour>(true);
            for (int i = 0; i < behaviours.Length; i++)
            {
                behaviours[i].enabled = false;
            }
        }
        ParticleSystem[] particles = go.GetComponentsInChildren<ParticleSystem>(true);
        for (int i = 0; i < particles.Length; i++)
        {
            particles[i].gameObject.SetActive(false);
        }
        TrailRenderer[] trails = go.GetComponentsInChildren<TrailRenderer>(true);
        for (int i = 0; i < trails.Length; i++)
        {
            trails[i].enabled = false;
        }
        Light[] lights = go.GetComponentsInChildren<Light>(true);
        for (int i = 0; i < lights.Length; i++)
        {
            lights[i].enabled = false;
        }
        AudioSource[] sources = go.GetComponentsInChildren<AudioSource>(true);
        for (int i = 0; i < sources.Length; i++)
        {
            sources[i].enabled = false;
        }
        return go;
    }
}
