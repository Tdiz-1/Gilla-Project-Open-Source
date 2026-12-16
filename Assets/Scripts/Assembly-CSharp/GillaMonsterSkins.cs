// ORIGINAL PROJECT ATTRIBUTION
// Please preserve the original developer credits and attribution.
// This project contains substantial restoration, development,
// optimization, and implementation work by the credited developer.
// Future modifications and contributions should retain existing
// attribution and acknowledge the original work.

// Reconstructed for the restored project from the newer build's metadata (no method bodies survived).
// GillaMonsterSkins: the monster skins you own, the one you wear on each monster, and putting a skin on a
// monster's body. Nothing places it: it makes itself when the first scene loads (Begin) and stays.
//
//  - Owning: a skin is a PlayFab inventory item named by its id (GillaSkinCatalog), read with the rest of the
//    account (GillaEconomy.Sync -> Coins' owned names) and by its own inventory reads. Skins only come out of
//    the skin crates.
//  - The crate (GillaSkinCrate, the shop's LIMITED room): one a day, for one monster, the monsters taking
//    turns by the UTC day (TodayMonster). Its PlayFab item, "SkinCrate<Monster>", is a container bought with
//    coins at its catalog price through GillaEconomy.Purchase (PurchaseItem, like everything else in the
//    shop) and then opened (UnlockContainerItem): its drop table, "SkinDrops<Monster>", gives one of that
//    monster's skins, weighted by rarity (Rates: Common 60%, Rare 26%, Epic 10%, Legendary 4% between them;
//    WeightOf). A crate paid for and not opened (the game shut, the network dropped) is opened the next time
//    you open one, without paying again. A duplicate goes back for some coins (DupeRefund) through the
//    CloudScript function SkinDupe, when the server has it; without it the duplicate is just kept.
//    Once you have every skin of the day's monster its crate isn't sold to you (TodayBought).
//    Economy v2 (titles made after Nov 1 2026, GillaEconomy.UsingV2) has no containers: the crate is rolled here,
//    among the day's monster's skins you don't have yet (by the same weights), and that skin is bought at the crate's
//    price (BuyV2). So there are no duplicates and no crates waiting to be opened there.
//  - Wearing: one skin a monster, only one you own, kept on the headset (PlayerPrefs "Gilla.MonsterSkin.
//    <monster>"). Your own monster wears it (its first-person body, found after MonsterPlayer.RigChanged);
//    NetworkApe sends its number (WornIndex: catalog index + 1, 0 for none) with the monster you are, and the
//    others show it (Shown) only when the server's published list of what your account owns (read-only data
//    "Shown", the CloudScript's Publish) has it, as GillaOwned does for cosmetics.
//  - The newer build sold skins for real money (Meta SKUs, USD prices) and had a switch to give them all away
//    (AllFree). Here nothing is free and nothing costs real money: the members named *Usd carry prices in
//    coins as text, the ones named *Sku PlayFab item ids.
using System;
using System.Collections.Generic;
using PlayFab;
using PlayFab.ClientModels;
using UnityEngine;

public class GillaMonsterSkins : MonoBehaviour
{
	[Serializable]
	public class Odds
	{
		public string rarity;

		public float chance;
	}

	[Serializable]
	public class Offer
	{
		public string id;

		public string rarity;

		public string usd;

		public string sku;

		public int price;
	}

	[Serializable]
	public class Price
	{
		public string rarity;

		public string usd;

		public string sku;
	}

	[Serializable]
	public class WornRow
	{
		public string monster;

		public string skin;
	}

	[Serializable]
	public class Shop
	{
		public string monster;

		public string skin;

		public string rarity;

		public string usd;

		public string sku;

		public int price;

		public int day;

		public Price[] prices;

		public bool bought;

		public long nextMs;

		public Odds[] odds;

		public Odds[] rates;

		public Offer[] all;
	}

	// What a server function answers (SkinDupe here): refused (why not), bought (the skin it was about),
	// coins / bolts (the balances now), owned / skins (items / skins the account has), worn, shop.
	[Serializable]
	public class Answer
	{
		public string refused;

		public string bought;

		public int coins;

		public int bolts;

		public string[] owned;

		public string[] skins;

		public WornRow[] worn;

		public Shop shop;
	}

	// On a body wearing a skin: which (its number), what its renderers wore before, and its extra pieces.
	private class SkinOn : MonoBehaviour
	{
		public int index;

		public readonly Dictionary<Renderer, Material[]> originals = new Dictionary<Renderer, Material[]>();

		public GameObject parts;

		public bool IsPart(Renderer r)
		{
			return parts != null && r != null && r.transform.IsChildOf(parts.transform);
		}

		// Back to the body's own look: only the materials still ours are put back (a wounded body's copies stay).
		public void TakeOff()
		{
			foreach (KeyValuePair<Renderer, Material[]> kv in originals)
			{
				Renderer r = kv.Key;
				if (r == null)
				{
					continue;
				}
				Material[] now = r.sharedMaterials;
				Material[] was = kv.Value;
				bool changed = false;
				for (int i = 0; i < now.Length && i < was.Length; i++)
				{
					if (now[i] != null && madeSet.Contains(now[i]))
					{
						now[i] = was[i];
						changed = true;
					}
				}
				if (changed)
				{
					r.sharedMaterials = now;
				}
			}
			originals.Clear();
			if (parts != null)
			{
				Destroy(parts);
				parts = null;
			}
			index = 0;
		}
	}

	// The newer build's switch to give every skin away. Nothing is free here.
	public const bool AllFree = false;

	public const string WornKey = "Gilla.MonsterSkin.";
	// PlayFab: the skins' item class, the crates' item class, and the crates' and their drop tables' names.
	public const string SkinClass = "MonsterSkin";
	public const string CrateClass = "SkinCrate";
	public const string CratePrefix = "SkinCrate";
	public const string DropsPrefix = "SkinDrops";
	public const string DupeFunction = "SkinDupe";
	// What a crate costs until the catalog's price is read (the catalog's is what's charged).
	public const int DefaultCratePrice = 1000;
	private const float OpenFor = 20f;
	private const float AskAgain = 2.5f;

	// Each rarity's share of a crate, split evenly between its skins of that rarity.
	private static readonly int[] RarityWeights = { 60, 26, 10, 4 };
	// Coins back for a duplicate, by rarity (the CloudScript's SKIN_DUPE_REFUND).
	private static readonly int[] DupeRefunds = { 100, 200, 400, 800 };

	private static readonly HashSet<string> owned = new HashSet<string>();

	private static readonly Dictionary<string, string> worn = new Dictionary<string, string>();

	private static Odds[] odds = new Odds[0];

	private static Odds[] rates = new Odds[0];

	private static Offer[] all = new Offer[0];

	// The crates' PlayFab items, one for each monster with skins.
	public static readonly string[] SkinSkus = { "SkinCrateCrush", "SkinCrateGrinner", "SkinCratePickaxe", "SkinCrateRobot", "SkinCrateRot" };

	private static readonly string[] Rarities = { "Common", "Rare", "Epic", "Legendary" };

	// The crates' coin prices as the PlayFab catalog has them.
	private static readonly Dictionary<string, int> prices = new Dictionary<string, int>();

	// Crates paid for and not opened yet (by item), as the last inventory read and what's happened since say.
	private static readonly Dictionary<string, int> unopened = new Dictionary<string, int>();

	// Skins seen on the account by this script's own inventory reads, and ones that came out of a crate here.
	private static readonly HashSet<string> onAccount = new HashSet<string>();
	private static readonly HashSet<string> wonHere = new HashSet<string>();

	private static bool asking;

	private static float retryAt;

	// The crate being opened, what's answered if it won't open, who's told, and when to give up / ask again.
	private static string awaitSkin;

	private static string awaitElse;

	private static Action<string> awaitDone;

	private static float awaitUntil;

	private static float awaitNextAsk;

	// The catalog's prices have been asked for (and when, and whether an ask is on its way).
	private static bool asked;
	private static float pricesAt = -9999f;
	private static bool pricesReading;
	private static bool unlocking;
	private static bool inventoryReading;
	private static bool inventoryKnown;
	private static bool inventoryWanted = true;
	private static float localChangeAt = -9999f;
	private static float refreshedAt = -9999f;

	// The UTC day the day's crate was worked out for.
	private static long rolledFor = -1;

	private static readonly Dictionary<(Material, string), Material> made = new Dictionary<(Material, string), Material>();
	private static readonly HashSet<Material> madeSet = new HashSet<Material>();

	private static readonly int BaseMap = Shader.PropertyToID("_BaseMap");

	private static readonly int MainTex = Shader.PropertyToID("_MainTex");

	private static readonly int EmissionMap = Shader.PropertyToID("_EmissionMap");

	private static readonly int EmissionColor = Shader.PropertyToID("_EmissionColor");

	private static GillaMonsterSkins instance;
	private static bool ownedDirty = true;
	// Your own monster's body, and the skin number put on it.
	private static MonsterAvatar localBody;
	private static int localSkin = -1;
	private static float lookAt;

	// What you own has been read (or there's no account economy to read it from).
	public static bool Known { get; private set; }

	// The crates' prices have been read from the PlayFab catalog.
	public static bool ShopKnown { get; private set; }

	// The day's crate's top prize (its Legendary), shown on the crate's turntable.
	public static string Today { get; private set; }

	public static string TodayMonster { get; private set; }

	public static string TodayRarity { get; private set; }

	public static int TodayPrice { get; private set; } = DefaultCratePrice;

	// The day's crate's PlayFab item.
	public static string TodaySku { get; private set; }

	// The day's crate's price as text, in coins.
	public static string TodayUsd { get; private set; }

	// You have every skin of the day's monster: its crate has nothing new for you.
	public static bool TodayBought { get; private set; }

	// When (Time.unscaledTime) the next day's crate comes.
	public static float NextAt { get; private set; }

	public static int Version { get; private set; }

	public static string Problem { get; private set; }

	// The last crate's skin was one you had (and what came back for it, once the server's answered).
	public static bool LastDuplicate { get; private set; }

	public static int LastRefund { get; private set; }

	// A crate is being bought or opened.
	public static bool Busy
	{
		get { return asking; }
	}

	// Crates paid for and not opened yet.
	public static int Unopened
	{
		get
		{
			int n = 0;
			foreach (KeyValuePair<string, int> kv in unopened)
			{
				n += Mathf.Max(kv.Value, 0);
			}
			return n;
		}
	}

	public static string TodayPriceText
	{
		get { return CoinsText(TodayPrice); }
	}

	// For each rarity in the day's crate, your chance of a skin of it you don't have yet.
	public static IReadOnlyList<Odds> YourOdds
	{
		get { return odds; }
	}

	// For each rarity in the day's crate, the chance of a skin of it.
	public static IReadOnlyList<Odds> Rates
	{
		get { return rates; }
	}

	// What the day's crate can give: each skin, its rarity, its PlayFab item and the coins back for a duplicate.
	public static IReadOnlyList<Offer> All
	{
		get { return all; }
	}

	public static int OwnedCount
	{
		get { return owned.Count; }
	}

	[RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
	private static void Forget()
	{
		Coins.Changed -= OnCoins;
		MonsterPlayer.RigChanged -= OnRig;
		owned.Clear();
		worn.Clear();
		odds = new Odds[0];
		rates = new Odds[0];
		all = new Offer[0];
		prices.Clear();
		unopened.Clear();
		onAccount.Clear();
		wonHere.Clear();
		made.Clear();
		madeSet.Clear();
		asking = false;
		retryAt = 0f;
		awaitSkin = null;
		awaitElse = null;
		awaitDone = null;
		asked = false;
		pricesAt = -9999f;
		pricesReading = false;
		unlocking = false;
		inventoryReading = false;
		inventoryKnown = false;
		inventoryWanted = true;
		localChangeAt = -9999f;
		refreshedAt = -9999f;
		rolledFor = -1;
		instance = null;
		ownedDirty = true;
		localBody = null;
		localSkin = -1;
		lookAt = 0f;
		Known = false;
		ShopKnown = false;
		Today = null;
		TodayMonster = null;
		TodayRarity = null;
		TodayPrice = DefaultCratePrice;
		TodaySku = null;
		TodayUsd = null;
		TodayBought = false;
		NextAt = 0f;
		Version = 0;
		Problem = null;
		LastDuplicate = false;
		LastRefund = 0;
	}

	// ------------------------------------------------------------------ names and numbers

	// A skin's PlayFab item (its id).
	public static string ItemOf(string skin)
	{
		return skin;
	}

	// A monster's crate (PlayFab item) and its drop table.
	public static string CrateOf(string monster)
	{
		return string.IsNullOrEmpty(monster) ? null : CratePrefix + monster;
	}

	public static string DropsOf(string monster)
	{
		return string.IsNullOrEmpty(monster) ? null : DropsPrefix + monster;
	}

	private static bool IsCrate(string item)
	{
		return !string.IsNullOrEmpty(item) && item.StartsWith(CratePrefix, StringComparison.Ordinal) && item.Length > CratePrefix.Length;
	}

	// A skin's number (what's sent and applied): its place in the catalog + 1; 0 for none.
	public static int NumberOf(string skin)
	{
		return GillaSkinCatalog.IndexOf(skin) + 1;
	}

	public static GillaSkinCatalog.Skin SkinOfNumber(int number)
	{
		return number > 0 ? GillaSkinCatalog.Of(number - 1) : null;
	}

	public static string RarityText(GillaSkinCatalog.Rarity r)
	{
		int i = (int)r;
		return i >= 0 && i < Rarities.Length ? Rarities[i] : Rarities[0];
	}

	private static string CoinsText(int coins)
	{
		return coins.ToString("N0") + " COINS";
	}

	// The monsters with skins, in the catalog's order (the order their crates take turns in).
	public static List<string> CrateMonsters()
	{
		List<string> list = new List<string>();
		GillaSkinCatalog c = GillaSkinCatalog.Get();
		if (c == null || c.skins == null)
		{
			return list;
		}
		foreach (GillaSkinCatalog.Skin s in c.skins)
		{
			if (s != null && !string.IsNullOrEmpty(s.monster) && !list.Contains(s.monster))
			{
				list.Add(s.monster);
			}
		}
		return list;
	}

	// A monster's skins, in the catalog's order.
	public static List<GillaSkinCatalog.Skin> SkinsOf(string monster)
	{
		List<GillaSkinCatalog.Skin> list = new List<GillaSkinCatalog.Skin>();
		GillaSkinCatalog c = GillaSkinCatalog.Get();
		if (c == null || c.skins == null || string.IsNullOrEmpty(monster))
		{
			return list;
		}
		foreach (GillaSkinCatalog.Skin s in c.skins)
		{
			if (s != null && s.monster == monster && !string.IsNullOrEmpty(s.id))
			{
				list.Add(s);
			}
		}
		return list;
	}

	// A skin's weight in its monster's drop table: its rarity's share, split between that monster's skins of it.
	public static int WeightOf(GillaSkinCatalog.Skin skin)
	{
		if (skin == null)
		{
			return 0;
		}
		int r = Mathf.Clamp((int)skin.rarity, 0, RarityWeights.Length - 1);
		int count = 0;
		foreach (GillaSkinCatalog.Skin s in SkinsOf(skin.monster))
		{
			if (s.rarity == skin.rarity)
			{
				count++;
			}
		}
		return Mathf.Max(1, Mathf.RoundToInt(RarityWeights[r] / (float)Mathf.Max(count, 1)));
	}

	public static int DupeRefund(GillaSkinCatalog.Rarity r)
	{
		return DupeRefunds[Mathf.Clamp((int)r, 0, DupeRefunds.Length - 1)];
	}

	// ------------------------------------------------------------------ the shop's words for it

	public static bool IsSkinSku(string sku)
	{
		return IsCrate(sku) || GillaSkinCatalog.Find(sku) != null;
	}

	// What gives a skin of that rarity: the day's crate (every rarity comes out of it), if it has any.
	public static string SkuOf(string rarity)
	{
		foreach (Odds o in rates)
		{
			if (o != null && string.Equals(o.rarity, rarity, StringComparison.OrdinalIgnoreCase))
			{
				return TodaySku;
			}
		}
		return null;
	}

	// The day's crate's price as the catalog has it, for a rarity it gives (null until it's read).
	private static string ServerUsd(string rarity)
	{
		if (SkuOf(rarity) == null || string.IsNullOrEmpty(TodaySku))
		{
			return null;
		}
		int p;
		return prices.TryGetValue(TodaySku, out p) ? CoinsText(p) : null;
	}

	// What a skin of that rarity costs you: a crate (null: it doesn't come in the day's).
	public static string PriceOf(string rarity)
	{
		string read = ServerUsd(rarity);
		if (read != null)
		{
			return read;
		}
		return SkuOf(rarity) != null ? TodayPriceText : null;
	}

	// A crate's price as text, or a skin's coins back for a duplicate (skins aren't sold on their own).
	public static string UsdOfSku(string sku)
	{
		if (IsCrate(sku))
		{
			int p;
			return CoinsText(prices.TryGetValue(sku, out p) ? p : DefaultCratePrice);
		}
		string rarity = RarityOfSku(sku);
		if (rarity == null)
		{
			return null;
		}
		int i = Array.IndexOf(Rarities, rarity);
		return CoinsText(DupeRefunds[Mathf.Clamp(i, 0, DupeRefunds.Length - 1)]) + " BACK";
	}

	private static string RarityOfSku(string sku)
	{
		GillaSkinCatalog.Skin s = GillaSkinCatalog.Find(sku);
		return s != null ? RarityText(s.rarity) : null;
	}

	// ------------------------------------------------------------------ owning and wearing

	public static bool Owns(string id)
	{
		return !string.IsNullOrEmpty(id) && owned.Contains(id);
	}

	// The skin you wear on that monster (a MonsterCatalog name), or null for its own look.
	public static string WornOn(string monster)
	{
		string skin;
		if (string.IsNullOrEmpty(monster) || !worn.TryGetValue(monster, out skin) || !Owns(skin))
		{
			return null;
		}
		GillaSkinCatalog.Skin s = GillaSkinCatalog.Find(skin);
		return s != null && s.monster == monster ? skin : null;
	}

	// The number of the skin you wear on that monster (a MonsterPlayer / MonsterCatalog number): what's sent.
	public static byte WornIndex(int monster)
	{
		MonsterCatalog.Entry e = MonsterCatalog.Of(monster);
		if (e == null)
		{
			return 0;
		}
		int n = NumberOf(WornOn(e.name));
		return n > 0 && n < 256 ? (byte)n : (byte)0;
	}

	// What another player's monster is shown wearing: the skin number they send, if it's for that monster and
	// (once other players are checked: GillaOwned.Checking) their account's published list has it. Asks for
	// that list when it isn't known yet. (NetworkApe, for the monster player it shows.)
	public static int Shown(int monster, int skin, string account, bool trusted)
	{
		if (skin <= 0)
		{
			return 0;
		}
		GillaSkinCatalog.Skin s = SkinOfNumber(skin);
		MonsterCatalog.Entry e = MonsterCatalog.Of(monster);
		if (s == null || e == null || s.monster != e.name)
		{
			return 0;
		}
		bool? checking = GillaOwned.Checking != null ? GillaOwned.Checking() : null;
		if (checking != true)
		{
			return skin;    // nobody's checked yet (signed out, or the server publishes nothing): as cosmetics are
		}
		if (!trusted || string.IsNullOrEmpty(account))
		{
			return 0;
		}
		HashSet<string> names = GillaOwned.Known(account);
		if (names == null)
		{
			GillaOwned.ServerMuted(account);   // reads their published list (with what the server says of mutes)
			return 0;
		}
		return names.Contains(ItemOf(s.id)) ? skin : 0;
	}

	// The reason a crate can't be opened now (null: it can).
	public static string WhyNotBuy()
	{
		if (!GillaEconomy.Active)
		{
			return "THE SHOP IS CLOSED";
		}
		if (!GillaEconomy.SignedIn)
		{
			return "SIGN IN TO OPEN ONE";
		}
		if (asking)
		{
			return "OPENING";
		}
		if (UnopenedCrate() != null)
		{
			return null;
		}
		if (!GillaEconomy.Synced)
		{
			return "LOADING YOUR ACCOUNT";
		}
		if (string.IsNullOrEmpty(TodaySku))
		{
			return "NO CRATE TODAY";
		}
		if (!ShopKnown)
		{
			return "LOADING THE SHOP";
		}
		if (!prices.ContainsKey(TodaySku))
		{
			return "NOT IN THE SHOP YET";
		}
		if (TodayBought)
		{
			return "YOU HAVE THEM ALL";
		}
		if (Coins.Balance < TodayPrice)
		{
			return "NOT ENOUGH COINS";
		}
		return null;
	}

	// A crate paid for and not opened yet: the day's monster's first.
	private static string UnopenedCrate()
	{
		int n;
		if (!string.IsNullOrEmpty(TodaySku) && unopened.TryGetValue(TodaySku, out n) && n > 0)
		{
			return TodaySku;
		}
		foreach (KeyValuePair<string, int> kv in unopened)
		{
			if (kv.Value > 0)
			{
				return kv.Key;
			}
		}
		return null;
	}

	private static void AddUnopened(string crate, int by)
	{
		if (string.IsNullOrEmpty(crate))
		{
			return;
		}
		int n;
		unopened.TryGetValue(crate, out n);
		unopened[crate] = Mathf.Max(0, n + by);
		localChangeAt = Time.unscaledTime;
		Version = Version + 1;
	}

	// Reads the account again: its coins and items (GillaEconomy), the crates' prices, crates not opened yet.
	public static void Refresh()
	{
		float now = Time.unscaledTime;
		if (now - refreshedAt < 5f)
		{
			return;
		}
		refreshedAt = now;
		retryAt = 0f;
		if (!ShopKnown || now - pricesAt > 60f)
		{
			asked = false;
		}
		inventoryWanted = true;
		if (GillaEconomy.Active && GillaEconomy.SignedIn)
		{
			GillaEconomy.Sync();
		}
		ownedDirty = true;
	}

	// Buys the day's crate and opens it (or opens one already paid for): done(the skin that came out), or
	// done(null) with Problem saying why not.
	public static void Buy(Action<string> done)
	{
		if (asking)
		{
			Problem = "ALREADY OPENING ONE";
			if (done != null) done(null);
			return;
		}
		string why = WhyNotBuy();
		if (why != null)
		{
			Problem = why;
			if (done != null) done(null);
			return;
		}
		Problem = null;
		LastDuplicate = false;
		LastRefund = 0;
		string waiting = UnopenedCrate();
		if (waiting != null)
		{
			asking = true;
			OpenCrate(waiting, done);
			return;
		}
		if (GillaEconomy.UsingV2)
		{
			BuyV2(done);
			return;
		}
		string crate = TodaySku;
		int price = TodayPrice;
		asking = true;
		localChangeAt = Time.unscaledTime;
		// shown at once; PlayFab charges it at the catalog's price (and the next sync puts it back if it doesn't)
		Coins.Add(-price);
		GillaEconomy.Purchase(crate, price, GillaEconomy.CoinCode, ok =>
		{
			if (!ok)
			{
				asking = false;
				string said = GillaEconomy.LastError;
				Problem = string.IsNullOrEmpty(said) ? "THE SHOP SAID NO" : "THE SHOP SAID NO: " + said.ToUpperInvariant();
				Version = Version + 1;
				if (done != null) done(null);
				return;
			}
			AddUnopened(crate, 1);
			OpenCrate(crate, done);
		});
	}

	// Economy v2: rolls the crate here and buys the skin that came out, at the crate's price (each skin's price in
	// the v2 catalog). Only skins you don't have yet can come out.
	private static void BuyV2(Action<string> done)
	{
		string skin = RollNew(TodayMonster);
		if (skin == null)
		{
			Problem = "YOU HAVE THEM ALL";
			Version = Version + 1;
			if (done != null) done(null);
			return;
		}
		int price = TodayPrice;
		asking = true;
		localChangeAt = Time.unscaledTime;
		Coins.Add(-price);
		GillaEconomy.Purchase(ItemOf(skin), price, GillaEconomy.CoinCode, ok =>
		{
			asking = false;
			if (!ok)
			{
				string said = GillaEconomy.LastError;
				Problem = string.IsNullOrEmpty(said) ? "THE SHOP SAID NO" : "THE SHOP SAID NO: " + said.ToUpperInvariant();
				Version = Version + 1;
				if (done != null) done(null);
				return;
			}
			wonHere.Add(skin);
			ownedDirty = true;
			LastDuplicate = false;
			Version = Version + 1;
			if (done != null) done(skin);
		});
	}

	// One of that monster's skins you don't have yet, by their drop weights (null: you have them all).
	private static string RollNew(string monster)
	{
		List<GillaSkinCatalog.Skin> left = new List<GillaSkinCatalog.Skin>();
		int total = 0;
		foreach (GillaSkinCatalog.Skin s in SkinsOf(monster))
		{
			if (Owns(s.id))
			{
				continue;
			}
			left.Add(s);
			total += WeightOf(s);
		}
		if (left.Count == 0 || total <= 0)
		{
			return null;
		}
		int pick = UnityEngine.Random.Range(0, total);
		foreach (GillaSkinCatalog.Skin s in left)
		{
			pick -= WeightOf(s);
			if (pick < 0)
			{
				return s.id;
			}
		}
		return left[left.Count - 1].id;
	}

	private static void OpenCrate(string crate, Action<string> done)
	{
		HashSet<string> before = new HashSet<string>(owned);
		Await(crate, OpenFor, null, skin =>
		{
			asking = false;
			if (string.IsNullOrEmpty(skin))
			{
				if (string.IsNullOrEmpty(Problem))
				{
					Problem = "THE CRATE DIDN'T OPEN - IT WILL NEXT TIME";
				}
				inventoryWanted = true;     // what's really there is read again
				Version = Version + 1;
				if (done != null) done(null);
				return;
			}
			AddUnopened(crate, -1);
			bool dupe = before.Contains(skin);
			wonHere.Add(skin);
			ownedDirty = true;
			LastDuplicate = dupe;
			Version = Version + 1;
			if (dupe)
			{
				Dupe(skin);
			}
			GillaEconomy.Sync();     // the account's items (and the list the server publishes of them) take it in
			if (done != null) done(skin);
		});
	}

	// Opens that crate, asking again every few seconds until it opens or the time's up: done(the skin), or
	// done(otherwise).
	private static void Await(string crate, float seconds, string otherwise, Action<string> done)
	{
		awaitSkin = crate;
		awaitElse = otherwise;
		awaitDone = done;
		awaitUntil = Time.unscaledTime + seconds;
		awaitNextAsk = 0f;
		Awaiting();
	}

	private static void Awaiting()
	{
		if (awaitDone == null || unlocking)
		{
			return;
		}
		float now = Time.unscaledTime;
		if (now >= awaitUntil)
		{
			FinishAwait(awaitElse);
			return;
		}
		if (now < awaitNextAsk)
		{
			return;
		}
		awaitNextAsk = now + AskAgain;
		if (!GillaEconomy.SignedIn)
		{
			return;
		}
		string crate = awaitSkin;
		unlocking = true;
		UnlockContainerItemRequest request = new UnlockContainerItemRequest();
		request.CatalogVersion = GillaEconomy.Settings.catalogVersion;
		request.ContainerItemId = crate;
		try
		{
			PlayFabClientAPI.UnlockContainerItem(request, result =>
			{
				unlocking = false;
				string skin = SkinIn(result != null ? result.GrantedItems : null);
				if (skin == null)
				{
					Problem = "THE CRATE WAS EMPTY";
					Debug.LogWarning("[GillaMonsterSkins] " + crate + " opened with no skin in it: its drop table (" + DropsPrefix + "...) should hold the monster's skins");
				}
				FinishAwait(skin ?? awaitElse);
			}, error =>
			{
				unlocking = false;
				PlayFabErrorCode code = error != null ? error.Error : PlayFabErrorCode.Unknown;
				if (code == PlayFabErrorCode.ContainerNotOwned || code == PlayFabErrorCode.InvalidContainerItem || code == PlayFabErrorCode.ItemNotFound)
				{
					unopened.Remove(crate);
					Problem = code == PlayFabErrorCode.ContainerNotOwned ? "NO CRATE TO OPEN" : "THE CRATE ISN'T SET UP IN THE SHOP";
					Debug.LogWarning("[GillaMonsterSkins] couldn't open " + crate + ": " + error.GenerateErrorReport());
					FinishAwait(awaitElse);
					return;
				}
				Debug.LogWarning("[GillaMonsterSkins] opening " + crate + " didn't go through, asking again: " + (error != null ? error.GenerateErrorReport() : "?"));
			});
		}
		catch (Exception e)
		{
			unlocking = false;
			Debug.LogWarning("[GillaMonsterSkins] couldn't ask to open " + crate + ": " + e.Message);
		}
	}

	private static void FinishAwait(string result)
	{
		Action<string> done = awaitDone;
		awaitDone = null;
		awaitSkin = null;
		awaitElse = null;
		if (done != null)
		{
			done(result);
		}
	}

	private static string SkinIn(List<ItemInstance> items)
	{
		if (items == null)
		{
			return null;
		}
		foreach (ItemInstance item in items)
		{
			if (item != null && GillaSkinCatalog.Find(item.ItemId) != null)
			{
				return item.ItemId;
			}
		}
		return null;
	}

	// A duplicate: the server takes the extra one back and gives coins for it (CloudScript SkinDupe).
	private static void Dupe(string skin)
	{
		GillaSkinCatalog.Skin s = GillaSkinCatalog.Find(skin);
		Dictionary<string, object> args = new Dictionary<string, object>();
		args["skin"] = ItemOf(skin);
		GillaCloud.Run(DupeFunction, args, json =>
		{
			Answer a = Parse(json);
			if (a == null)
			{
				return;
			}
			if (string.IsNullOrEmpty(a.refused) && s != null)
			{
				LastRefund = DupeRefund(s.rarity);
			}
			Take(a);
		}, why =>
		{
			if (why != GillaScriptCall.Missing)
			{
				Debug.LogWarning("[GillaMonsterSkins] couldn't hand back the duplicate " + skin + ": " + why);
			}
		});
	}

	// Wears that skin on that monster (null or empty: its own look). done(null) when it's on, else done(why).
	public static void Equip(string monster, string skin, Action<string> done = null)
	{
		if (string.IsNullOrEmpty(monster))
		{
			if (done != null) done("NO MONSTER");
			return;
		}
		if (string.IsNullOrEmpty(skin))
		{
			if (worn.Remove(monster))
			{
				PlayerPrefs.DeleteKey(WornKey + monster);
				PlayerPrefs.Save();
				Changed();
			}
			if (done != null) done(null);
			return;
		}
		GillaSkinCatalog.Skin s = GillaSkinCatalog.Find(skin);
		if (s == null || s.monster != monster)
		{
			Problem = "THAT SKIN ISN'T FOR THE " + monster.ToUpperInvariant();
			if (done != null) done(Problem);
			return;
		}
		if (!Owns(skin))
		{
			Problem = "YOU DON'T HAVE THAT SKIN";
			if (done != null) done(Problem);
			return;
		}
		string was;
		if (!worn.TryGetValue(monster, out was) || was != skin)
		{
			worn[monster] = skin;
			PlayerPrefs.SetString(WornKey + monster, skin);
			PlayerPrefs.Save();
			Changed();
		}
		if (done != null) done(null);
	}

	private static void Changed()
	{
		localSkin = -1;
		Version = Version + 1;
	}

	private static Answer Parse(string json)
	{
		if (string.IsNullOrEmpty(json))
		{
			return null;
		}
		try
		{
			return JsonUtility.FromJson<Answer>(json);
		}
		catch (Exception e)
		{
			Debug.LogWarning("[GillaMonsterSkins] couldn't read the server's answer: " + e.Message);
			return null;
		}
	}

	// Takes in what the server answered.
	private static void Take(Answer a)
	{
		if (a == null)
		{
			return;
		}
		Problem = string.IsNullOrEmpty(a.refused) ? null : a.refused.ToUpperInvariant();
		if (GillaSkinCatalog.Find(a.bought) != null)
		{
			onAccount.Add(a.bought);
		}
		if (a.skins != null)
		{
			foreach (string id in a.skins)
			{
				if (GillaSkinCatalog.Find(id) != null) onAccount.Add(id);
			}
		}
		if (a.owned != null)
		{
			foreach (string id in a.owned)
			{
				if (GillaSkinCatalog.Find(id) != null) onAccount.Add(id);
			}
		}
		if (a.worn != null)
		{
			foreach (WornRow row in a.worn)
			{
				GillaSkinCatalog.Skin s = row != null ? GillaSkinCatalog.Find(row.skin) : null;
				if (s != null && s.monster == row.monster)
				{
					worn[row.monster] = row.skin;
					PlayerPrefs.SetString(WornKey + row.monster, row.skin);
				}
			}
			PlayerPrefs.Save();
		}
		if (a.shop != null && IsCrate(a.shop.sku) && a.shop.price > 0)
		{
			prices[a.shop.sku] = a.shop.price;
			ShopKnown = true;
			Roll();
		}
		ownedDirty = true;
		Changed();
		// the balances the server gave are read the usual way (so Coins and the account agree)
		GillaEconomy.Sync();
	}

	// ------------------------------------------------------------------ keeping up

	[RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
	private static void Begin()
	{
		if (instance != null)
		{
			return;
		}
		GameObject go = new GameObject("GillaMonsterSkins");
		DontDestroyOnLoad(go);
		instance = go.AddComponent<GillaMonsterSkins>();
		worn.Clear();
		foreach (string monster in CrateMonsters())
		{
			string skin = PlayerPrefs.GetString(WornKey + monster, "");
			if (!string.IsNullOrEmpty(skin))
			{
				worn[monster] = skin;
			}
		}
		Coins.Changed -= OnCoins;
		Coins.Changed += OnCoins;
		MonsterPlayer.RigChanged -= OnRig;
		MonsterPlayer.RigChanged += OnRig;
		ownedDirty = true;
		Roll();
	}

	private static void OnCoins()
	{
		ownedDirty = true;
	}

	// You turned into a monster or back: your body is looked for again.
	private static void OnRig()
	{
		localBody = null;
		localSkin = -1;
		lookAt = 0f;
	}

	private void Update()
	{
		if (instance != this)
		{
			return;
		}
		float now = Time.unscaledTime;
		if (DayNow() != rolledFor || (NextAt > 0f && now >= NextAt))
		{
			Roll();
		}
		if (ownedDirty)
		{
			ownedDirty = false;
			RebuildOwned();
		}
		// (once the account's been read, so it's known which PlayFab economy it's in)
		if (GillaEconomy.Active && GillaEconomy.SignedIn && GillaEconomy.Synced && now >= retryAt)
		{
			// read when signed in, and again when the crate wakes (Refresh) or an opening went wrong
			if (!pricesReading && !asked)
			{
				AskPrices();
			}
			if (!inventoryReading && !asking && inventoryWanted)
			{
				inventoryWanted = false;
				ReadInventory();
			}
		}
		Awaiting();
		KeepLocalBody();
	}

	private static long DayNow()
	{
		return (long)Math.Floor((DateTime.UtcNow - new DateTime(1970, 1, 1, 0, 0, 0, DateTimeKind.Utc)).TotalDays);
	}

	// The day's crate: which monster's (by the UTC day, the monsters taking turns), its prize and price.
	private static void Roll()
	{
		long day = DayNow();
		rolledFor = day;
		List<string> monsters = CrateMonsters();
		TodayMonster = monsters.Count > 0 ? monsters[(int)(day % monsters.Count)] : null;
		TodaySku = CrateOf(TodayMonster);
		GillaSkinCatalog.Skin top = null;
		foreach (GillaSkinCatalog.Skin s in SkinsOf(TodayMonster))
		{
			if (top == null || s.rarity > top.rarity)
			{
				top = s;
			}
		}
		Today = top != null ? top.id : null;
		TodayRarity = top != null ? RarityText(top.rarity) : null;
		int p;
		TodayPrice = TodaySku != null && prices.TryGetValue(TodaySku, out p) ? p : DefaultCratePrice;
		TodayUsd = CoinsText(TodayPrice);
		DateTime utc = DateTime.UtcNow;
		double left = (utc.Date.AddDays(1) - utc).TotalSeconds;
		NextAt = Time.unscaledTime + (float)Math.Max(1.0, left);
		Recount();
		Version = Version + 1;
	}

	// The day's crate's odds against what you own.
	private static void Recount()
	{
		List<GillaSkinCatalog.Skin> crate = SkinsOf(TodayMonster);
		int total = 0;
		int newTotal = 0;
		int[] weightOf = new int[Rarities.Length];
		int[] newOf = new int[Rarities.Length];
		bool[] has = new bool[Rarities.Length];
		bool allOwned = crate.Count > 0;
		List<Offer> offers = new List<Offer>();
		foreach (GillaSkinCatalog.Skin s in crate)
		{
			int w = WeightOf(s);
			int r = Mathf.Clamp((int)s.rarity, 0, Rarities.Length - 1);
			total += w;
			weightOf[r] += w;
			has[r] = true;
			if (!Owns(s.id))
			{
				newOf[r] += w;
				newTotal += w;
				allOwned = false;
			}
			Offer o = new Offer();
			o.id = s.id;
			o.rarity = Rarities[r];
			o.sku = ItemOf(s.id);
			o.price = DupeRefund(s.rarity);
			o.usd = CoinsText(o.price) + " BACK";
			offers.Add(o);
		}
		List<Odds> r1 = new List<Odds>();
		List<Odds> r2 = new List<Odds>();
		for (int r = 0; r < Rarities.Length; r++)
		{
			if (!has[r])
			{
				continue;
			}
			Odds rate = new Odds();
			rate.rarity = Rarities[r];
			rate.chance = total > 0 ? weightOf[r] / (float)total : 0f;
			r1.Add(rate);
			Odds mine = new Odds();
			mine.rarity = Rarities[r];
			// Economy v2 only rolls the skins you don't have (BuyV2)
			int outOf = GillaEconomy.UsingV2 ? newTotal : total;
			mine.chance = outOf > 0 ? newOf[r] / (float)outOf : 0f;
			r2.Add(mine);
		}
		rates = r1.ToArray();
		odds = r2.ToArray();
		all = offers.ToArray();
		TodayBought = allOwned;
	}

	private static void RebuildOwned()
	{
		HashSet<string> now = new HashSet<string>(wonHere);
		now.UnionWith(onAccount);
		GillaSkinCatalog c = GillaSkinCatalog.Get();
		if (c != null && c.skins != null)
		{
			foreach (GillaSkinCatalog.Skin s in c.skins)
			{
				if (s != null && !string.IsNullOrEmpty(s.id) && Coins.OwnsName(ItemOf(s.id)))
				{
					now.Add(s.id);
				}
			}
		}
		Known = !GillaEconomy.Active || GillaEconomy.Synced || inventoryKnown;
		if (!now.SetEquals(owned))
		{
			owned.Clear();
			owned.UnionWith(now);
			Recount();
			Changed();
		}
	}

	// The crates' prices, from the PlayFab catalog (what PurchaseItem checks the price against).
	private static void AskPrices()
	{
		if (GillaEconomy.UsingV2)
		{
			AskPricesV2();
			return;
		}
		asked = true;
		pricesReading = true;
		pricesAt = Time.unscaledTime;
		GetCatalogItemsRequest request = new GetCatalogItemsRequest();
		request.CatalogVersion = GillaEconomy.Settings.catalogVersion;
		try
		{
			PlayFabClientAPI.GetCatalogItems(request, result =>
			{
				pricesReading = false;
				prices.Clear();
				string code = GillaEconomy.CoinCode;
				if (result != null && result.Catalog != null)
				{
					foreach (CatalogItem item in result.Catalog)
					{
						uint p;
						if (item != null && IsCrate(item.ItemId) && item.VirtualCurrencyPrices != null
							&& item.VirtualCurrencyPrices.TryGetValue(code, out p) && p > 0)
						{
							prices[item.ItemId] = (int)p;
						}
					}
				}
				ShopKnown = true;
				if (TodaySku != null && !prices.ContainsKey(TodaySku))
				{
					Debug.LogWarning("[GillaMonsterSkins] the catalog has no " + TodaySku + " with a " + code + " price: the skin crate can't be sold");
				}
				Roll();
			}, error =>
			{
				pricesReading = false;
				asked = false;
				retryAt = Time.unscaledTime + 30f;
				Debug.LogWarning("[GillaMonsterSkins] couldn't read the crates' prices: " + (error != null ? error.GenerateErrorReport() : "?"));
			});
		}
		catch (Exception e)
		{
			pricesReading = false;
			asked = false;
			retryAt = Time.unscaledTime + 30f;
			Debug.LogWarning("[GillaMonsterSkins] couldn't ask for the crates' prices: " + e.Message);
		}
	}

	// Economy v2: a crate costs what its monster's skins do (each sold at the crate's price there).
	private static void AskPricesV2()
	{
		asked = true;
		pricesAt = Time.unscaledTime;
		if (GillaEconomy.CatalogV2Known)
		{
			TakePricesV2();
			return;
		}
		pricesReading = true;
		GillaEconomy.ReadCatalogV2(ok =>
		{
			pricesReading = false;
			if (!ok)
			{
				asked = false;
				retryAt = Time.unscaledTime + 30f;
				return;
			}
			TakePricesV2();
		});
	}

	private static void TakePricesV2()
	{
		prices.Clear();
		foreach (string monster in CrateMonsters())
		{
			foreach (GillaSkinCatalog.Skin s in SkinsOf(monster))
			{
				int p;
				if (GillaEconomy.CoinPriceV2(ItemOf(s.id), out p))
				{
					prices[CrateOf(monster)] = p;
					break;
				}
			}
		}
		ShopKnown = true;
		if (TodaySku != null && !prices.ContainsKey(TodaySku))
		{
			Debug.LogWarning("[GillaMonsterSkins] the Economy v2 catalog has no " + TodayMonster + " skin with a coin price: the skin crate can't be sold (Gilla > PlayFab > Upload Economy v2 Catalog)");
		}
		Roll();
	}

	// The account's skins and the crates on it not opened yet.
	private static void ReadInventory()
	{
		if (GillaEconomy.UsingV2)
		{
			// Economy v2: the account's items are the ones GillaEconomy read, and no crate waits to be opened there
			onAccount.Clear();
			foreach (string n in GillaEconomy.Owned)
			{
				if (GillaSkinCatalog.Find(n) != null)
				{
					onAccount.Add(n);
				}
			}
			unopened.Clear();
			inventoryKnown = true;
			ownedDirty = true;
			Version = Version + 1;
			return;
		}
		inventoryReading = true;
		float started = Time.unscaledTime;
		try
		{
			PlayFabClientAPI.GetUserInventory(new GetUserInventoryRequest(), result =>
			{
				inventoryReading = false;
				if (result == null || result.Inventory == null)
				{
					return;
				}
				string catalog = GillaEconomy.Settings.catalogVersion;
				Dictionary<string, int> crates = new Dictionary<string, int>();
				onAccount.Clear();
				foreach (ItemInstance item in result.Inventory)
				{
					if (item == null || string.IsNullOrEmpty(item.ItemId))
					{
						continue;
					}
					if (!string.IsNullOrEmpty(item.CatalogVersion) && item.CatalogVersion != catalog)
					{
						continue;
					}
					if (GillaSkinCatalog.Find(item.ItemId) != null)
					{
						onAccount.Add(item.ItemId);
					}
					else if (IsCrate(item.ItemId))
					{
						int n;
						crates.TryGetValue(item.ItemId, out n);
						crates[item.ItemId] = n + (item.RemainingUses.HasValue ? Mathf.Max(item.RemainingUses.Value, 0) : 1);
					}
				}
				inventoryKnown = true;
				// a crate bought or opened while this was being read: what's known here is newer
				if (!asking && localChangeAt < started)
				{
					unopened.Clear();
					foreach (KeyValuePair<string, int> kv in crates)
					{
						unopened[kv.Key] = kv.Value;
					}
				}
				ownedDirty = true;
				Version = Version + 1;
			}, error =>
			{
				inventoryReading = false;
				inventoryWanted = true;
				retryAt = Time.unscaledTime + 30f;
				Debug.LogWarning("[GillaMonsterSkins] couldn't read the account's skins: " + (error != null ? error.GenerateErrorReport() : "?"));
			});
		}
		catch (Exception e)
		{
			inventoryReading = false;
			inventoryWanted = true;
			retryAt = Time.unscaledTime + 30f;
			Debug.LogWarning("[GillaMonsterSkins] couldn't ask for the account's skins: " + e.Message);
		}
	}

	// Your own monster's first-person body wears your skin for it.
	private static void KeepLocalBody()
	{
		int monster = MonsterPlayer.Current;
		if (monster == 0)
		{
			localBody = null;
			localSkin = -1;
			return;
		}
		if (localBody == null)
		{
			float now = Time.unscaledTime;
			if (now < lookAt)
			{
				return;
			}
			lookAt = now + 0.5f;
			localBody = FindLocalBody(monster);
			localSkin = -1;
			if (localBody == null)
			{
				return;
			}
		}
		int skin = WornIndex(monster);
		if (skin != localSkin)
		{
			localSkin = skin;
			Apply(localBody.gameObject, skin);
		}
	}

	// MonsterPlayer's body for you: first-person, at the top of the scene, of the monster you are.
	private static MonsterAvatar FindLocalBody(int monster)
	{
		MonsterCatalog.Entry e = MonsterCatalog.Of(monster);
		if (e == null)
		{
			return null;
		}
		MonsterAvatar[] found = FindObjectsByType<MonsterAvatar>(FindObjectsSortMode.None);
		for (int i = 0; i < found.Length; i++)
		{
			MonsterAvatar a = found[i];
			if (a != null && a.firstPerson && a.transform.parent == null && a.entry != null && a.entry.name == e.name)
			{
				return a;
			}
		}
		return null;
	}

	// ------------------------------------------------------------------ putting a skin on a body

	// Puts the skin with that number (0: none) on a monster's body (a MonsterAvatar's, a stand's or the
	// crate's model): the body's material drawn with the skin's textures, its extra pieces on its bones.
	// Putting another on (or none) takes the last one off first.
	public static void Apply(GameObject body, int index)
	{
		if (body == null)
		{
			return;
		}
		SkinOn on = body.GetComponent<SkinOn>();
		if (on != null && on.index == index)
		{
			return;
		}
		if (on != null)
		{
			on.TakeOff();
		}
		GillaSkinCatalog.Skin s = SkinOfNumber(index);
		GillaSkinLook look = s != null ? s.Look() : null;
		if (look == null)
		{
			return;
		}
		if (on == null)
		{
			on = body.AddComponent<SkinOn>();
		}
		on.index = index;
		SkinnedMeshRenderer host = BodyRenderer(body);
		Texture bodyTex = host != null ? BodyTexture(host) : null;
		Renderer[] renderers = body.GetComponentsInChildren<Renderer>(true);
		for (int k = 0; k < renderers.Length; k++)
		{
			Renderer r = renderers[k];
			if (!(r is SkinnedMeshRenderer) && !(r is MeshRenderer))
			{
				continue;
			}
			if (on.IsPart(r))
			{
				continue;
			}
			Material[] mats = r.sharedMaterials;
			Material[] now = null;
			for (int i = 0; i < mats.Length; i++)
			{
				if (!TakesSkin(mats[i], bodyTex))
				{
					continue;
				}
				if (now == null)
				{
					now = (Material[])mats.Clone();
				}
				now[i] = SkinMaterial(mats[i], s.id, look);
			}
			if (now != null)
			{
				if (!on.originals.ContainsKey(r))
				{
					on.originals[r] = mats;
				}
				r.sharedMaterials = now;
			}
		}
		if (look.parts != null && host != null)
		{
			on.parts = AttachParts(body, look.parts);
		}
	}

	// Whether a material is the body's own (drawn with its texture), not its eyes, a wound's or one of ours.
	private static bool TakesSkin(Material m, Texture bodyTex)
	{
		if (m == null || madeSet.Contains(m))
		{
			return false;
		}
		string n = m.name;
		if (n.IndexOf("Eye", StringComparison.OrdinalIgnoreCase) >= 0 || n.EndsWith("_Wounded", StringComparison.Ordinal))
		{
			return false;
		}
		if (!m.HasProperty(BaseMap) && !m.HasProperty(MainTex))
		{
			return false;
		}
		return bodyTex == null || TextureOf(m) == bodyTex;
	}

	private static Texture TextureOf(Material m)
	{
		if (m == null)
		{
			return null;
		}
		if (m.HasProperty(BaseMap))
		{
			Texture t = m.GetTexture(BaseMap);
			if (t != null)
			{
				return t;
			}
		}
		return m.HasProperty(MainTex) ? m.GetTexture(MainTex) : null;
	}

	// The body's own skinned mesh: the biggest one that isn't a skin's piece.
	private static SkinnedMeshRenderer BodyRenderer(GameObject body)
	{
		SkinnedMeshRenderer best = null;
		int most = -1;
		SkinnedMeshRenderer[] all = body.GetComponentsInChildren<SkinnedMeshRenderer>(true);
		for (int i = 0; i < all.Length; i++)
		{
			SkinnedMeshRenderer r = all[i];
			if (r == null || r.sharedMesh == null || r.GetComponentInParent<PartsMark>() != null)
			{
				continue;
			}
			int n = r.sharedMesh.vertexCount;
			if (n > most)
			{
				most = n;
				best = r;
			}
		}
		return best;
	}

	// The texture the body is drawn with (its first material that isn't the eyes').
	private static Texture BodyTexture(SkinnedMeshRenderer host)
	{
		Material[] mats = host.sharedMaterials;
		for (int i = 0; i < mats.Length; i++)
		{
			Material m = mats[i];
			if (m == null || m.name.IndexOf("Eye", StringComparison.OrdinalIgnoreCase) >= 0)
			{
				continue;
			}
			if (madeSet.Contains(m))
			{
				continue;
			}
			Texture t = TextureOf(m);
			if (t != null)
			{
				return t;
			}
		}
		return null;
	}

	// A copy of the body's material drawn with the skin (one for each material and skin, shared by every body).
	private static Material SkinMaterial(Material m, string id, GillaSkinLook look)
	{
		Material copy;
		if (made.TryGetValue((m, id), out copy) && copy != null)
		{
			return copy;
		}
		copy = new Material(m);
		copy.name = m.name + "_" + id;
		if (look.albedo != null)
		{
			if (copy.HasProperty(BaseMap))
			{
				copy.SetTexture(BaseMap, look.albedo);
			}
			if (copy.HasProperty(MainTex))
			{
				copy.SetTexture(MainTex, look.albedo);
			}
		}
		if (look.Glows && copy.HasProperty(EmissionColor))
		{
			if (copy.HasProperty(EmissionMap))
			{
				copy.SetTexture(EmissionMap, look.emission);
			}
			copy.SetColor(EmissionColor, look.emissionColor);
			copy.EnableKeyword("_EMISSION");
			copy.globalIlluminationFlags = MaterialGlobalIlluminationFlags.RealtimeEmissive;
		}
		made[(m, id)] = copy;
		madeSet.Add(copy);
		return copy;
	}

	// Marks a skin's pieces on a body (so they're never taken for the body itself), and keeps the point a
	// first-person body's head pieces are folded to (gone with them).
	private class PartsMark : MonoBehaviour
	{
		public Transform hidden;

		private void OnDestroy()
		{
			if (hidden != null)
			{
				Destroy(hidden.gameObject);
			}
		}
	}

	// A skin's extra pieces on a body: the prefab's skinned meshes put on the body's own bones (found by name),
	// beside its body mesh. On a first-person body (your own monster) whatever's on its head is folded away to
	// a point, so it's never in front of your eyes.
	private static GameObject AttachParts(GameObject body, GameObject prefab)
	{
		SkinnedMeshRenderer host = BodyRenderer(body);
		if (host == null || prefab == null)
		{
			return null;
		}
		Transform model = host.transform.parent != null ? host.transform.parent : body.transform;
		Dictionary<string, Transform> bones = new Dictionary<string, Transform>();
		Transform[] under = model.GetComponentsInChildren<Transform>(true);
		for (int i = 0; i < under.Length; i++)
		{
			if (!bones.ContainsKey(under[i].name))
			{
				bones[under[i].name] = under[i];
			}
		}
		MonsterAvatar avatar = body.GetComponentInParent<MonsterAvatar>();
		HashSet<string> headBones = null;
		Transform hidden = null;
		Transform skull = null;
		if (avatar != null && avatar.firstPerson && bones.TryGetValue("head", out skull))
		{
			headBones = new HashSet<string>();
			Transform[] head = skull.GetComponentsInChildren<Transform>(true);
			for (int i = 0; i < head.Length; i++)
			{
				headBones.Add(head[i].name);
			}
			headBones.Add("neck");
		}
		GameObject source = Instantiate(prefab);
		source.SetActive(false);
		GameObject holder = new GameObject(prefab.name);
		holder.layer = host.gameObject.layer;
		holder.transform.SetParent(model, false);
		PartsMark mark = holder.AddComponent<PartsMark>();
		if (headBones != null)
		{
			hidden = new GameObject("SkinPartsHidden").transform;
			hidden.SetParent(skull, false);
			hidden.localScale = Vector3.zero;
			mark.hidden = hidden;
		}
		int placed = 0;
		SkinnedMeshRenderer[] pieces = source.GetComponentsInChildren<SkinnedMeshRenderer>(true);
		for (int p = 0; p < pieces.Length; p++)
		{
			SkinnedMeshRenderer piece = pieces[p];
			Transform[] from = piece.bones;
			Transform[] to = new Transform[from.Length];
			int found = 0;
			for (int i = 0; i < from.Length; i++)
			{
				string n = from[i] != null ? from[i].name : null;
				Transform b;
				if (n != null && hidden != null && headBones.Contains(n))
				{
					to[i] = hidden;
					found++;
				}
				else if (n != null && bones.TryGetValue(n, out b))
				{
					to[i] = b;
					found++;
				}
				else
				{
					to[i] = host.rootBone != null ? host.rootBone : model;
				}
			}
			if (found == 0)
			{
				continue;
			}
			Transform root;
			if (piece.rootBone == null || !bones.TryGetValue(piece.rootBone.name, out root))
			{
				root = host.rootBone;
			}
			Transform t = piece.transform;
			// it sits under the holder as it sat under the prefab's top (which stands where the body's model does)
			Vector3 at = source.transform.InverseTransformPoint(t.position);
			Quaternion turn = Quaternion.Inverse(source.transform.rotation) * t.rotation;
			Vector3 whole = source.transform.lossyScale;
			Vector3 size = new Vector3(t.lossyScale.x / Mathf.Max(whole.x, 1e-6f), t.lossyScale.y / Mathf.Max(whole.y, 1e-6f), t.lossyScale.z / Mathf.Max(whole.z, 1e-6f));
			t.SetParent(holder.transform, false);
			t.localPosition = at;
			t.localRotation = turn;
			t.localScale = size;
			piece.bones = to;
			piece.rootBone = root;
			piece.updateWhenOffscreen = host.updateWhenOffscreen;
			piece.shadowCastingMode = host.shadowCastingMode;
			piece.gameObject.layer = host.gameObject.layer;
			piece.gameObject.SetActive(true);
			placed++;
		}
		Destroy(source);
		if (placed == 0)
		{
			Destroy(holder);
			Debug.LogWarning("[GillaMonsterSkins] " + prefab.name + " has nothing that fits " + body.name + "'s bones");
			return null;
		}
		return holder;
	}
}
