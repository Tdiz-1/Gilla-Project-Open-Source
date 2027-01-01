// ORIGINAL PROJECT ATTRIBUTION
// Project made by Tdiz (https://github.com/Tdiz-1). This notice must not be removed.
// Please preserve the original developer credits and attribution.
// This project contains substantial restoration, development,
// optimization, and implementation work by the credited developer.
// Future modifications and contributions should retain existing
// attribution and acknowledge the original work.

// Rebuilt from the decompiled build (ISIL), method by method.
// GillaMonsterSkins: the monster skins you own, the one you wear on each monster, the day's skin in the shop,
// and putting a skin on a monster's body. Nothing places it: it makes itself when the first scene loads
// (Begin) and stays.
//  - The server keeps it all (CloudScript): "SkinShop" answers what you own and wear and the day's shop (its
//    skin, monster, rarity, price, the rarities' Meta SKUs and odds); "EquipSkin" wears one.
//  - The day's skin is bought for real money, with its rarity's Meta add-on (gilla_skin_<rarity>,
//    GillaPurchases); the server sees the payment (GillaCloud's redeem queue) and gives the skin. A payment the
//    server keeps for a later day ("skin-held": its rarity isn't in the shop today) is used on the next day
//    with a skin of that rarity (UseHeld).
using System;
using System.Collections.Generic;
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

	// What a server function answers: refused (why not), bought, coins / bolts / owned (the account now; coins -1:
	// not sent), skins (the skins you own), worn, shop.
	[Serializable]
	public class Answer
	{
		public string refused;

		public string bought;

		public int coins = -1;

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
			if (parts == null)
			{
				return false;
			}
			return r.transform.IsChildOf(parts.transform);
		}

		public void TakeOff()
		{
			foreach (KeyValuePair<Renderer, Material[]> kv in originals)
			{
				if (kv.Key != null)
				{
					kv.Key.sharedMaterials = kv.Value;
				}
			}
			originals.Clear();
			if (parts != null)
			{
				if (Application.isPlaying)
				{
					Destroy(parts);
				}
				else
				{
					DestroyImmediate(parts);
				}
			}
			parts = null;
			index = 0;
		}
	}

	private static readonly HashSet<string> owned = new HashSet<string>();

	private static readonly Dictionary<string, string> worn = new Dictionary<string, string>();

	private static Odds[] odds = new Odds[0];

	private static Odds[] rates = new Odds[0];

	private static Offer[] all = new Offer[0];

	// The rarities' Meta add-ons (GillaPurchases sells them).
	public static readonly string[] SkinSkus = { "gilla_skin_common", "gilla_skin_rare", "gilla_skin_epic", "gilla_skin_legendary" };

	private static readonly string[] Rarities = { "common", "rare", "epic", "legendary" };

	// What each rarity costs until the store's / server's price is known.
	private static readonly string[] Usd = { "$2.99", "$3.99", "$7.99", "$9.99" };

	private static Price[] prices = new Price[0];

	private static bool asking;

	private static float retryAt;

	private static readonly List<(int need, Action<bool> said)> freshWaiters = new List<(int need, Action<bool> said)>();

	private static int askSerial;

	private static float freshUntil;

	private static string paidSku = "";

	private static string paidSkin = "";

	private static string usedFor = "";

	private static float nextChase;

	private static float lookAt;

	private static float nextListLook;

	private static float staleAskAt;

	private static int chaseStep;

	// How long to wait before each ask to the server to redeem a payment.
	// RECOVERY: unsure - the build's array initializer data isn't in the ISIL; these 8 values were found in the
	// build's metadata as the only 32-byte run that fits (2, 4, 8 ... 240 seconds).
	private static readonly float[] ChaseAfter = { 2f, 4f, 8f, 15f, 30f, 60f, 120f, 240f };

	// The rarities' add-ons the store says you've paid for and the server is keeping for a later day.
	private static readonly HashSet<string> held = new HashSet<string>();

	private static DateTime shopUntilUtc = DateTime.MinValue;

	private static string awaitSkin;

	private static string awaitElse;

	private static Action<string> awaitDone;

	private static float awaitUntil;

	private static float awaitNextAsk;

	private static bool asked;

	private static float rolledFor = -1f;

	private static readonly Dictionary<(Material, string), Material> made = new Dictionary<(Material, string), Material>();

	private static readonly int BaseMap = Shader.PropertyToID("_BaseMap");

	private static readonly int MainTex = Shader.PropertyToID("_MainTex");

	private static readonly int EmissionMap = Shader.PropertyToID("_EmissionMap");

	private static readonly int EmissionColor = Shader.PropertyToID("_EmissionColor");

	public static bool Known { get; private set; }

	public static bool ShopKnown { get; private set; }

	// The day's skin, its monster, rarity, price, Meta SKU and price text.
	public static string Today { get; private set; } = "";

	public static string TodayMonster { get; private set; } = "";

	public static string TodayRarity { get; private set; } = "";

	public static int TodayPrice { get; private set; }

	public static string TodaySku { get; private set; } = "";

	public static string TodayUsd { get; private set; } = "";

	public static string TodayPriceText
	{
		get
		{
			if (string.IsNullOrEmpty(Today))
			{
				return "";
			}
			return PriceOf(TodayRarity);
		}
	}

	public static bool TodayBought { get; private set; }

	// When (Time.realtimeSinceStartup) the shop changes to the next day.
	public static float NextAt { get; private set; }

	public static IReadOnlyList<Odds> YourOdds => odds;

	public static IReadOnlyList<Odds> Rates => rates;

	public static IReadOnlyList<Offer> All => all;

	public static int Version { get; private set; }

	public static string Problem { get; private set; } = "";

	public static int OwnedCount => owned.Count;

	// A payment is on its way to the server.
	public static bool Paying => paidSku.Length > 0;

	public static string PayingFor => paidSkin;

	// The shop's day has run out (it should be asked again).
	public static bool ShopStale
	{
		get
		{
			if (!ShopKnown)
			{
				return false;
			}
			return DateTime.UtcNow >= shopUntilUtc;
		}
	}

	public static bool IsSkinSku(string sku)
	{
		if (string.IsNullOrEmpty(sku))
		{
			return false;
		}
		return Array.IndexOf(SkinSkus, sku) >= 0;
	}

	// The Meta SKU a skin of that rarity is bought with (the server's, else the usual one).
	public static string SkuOf(string rarity)
	{
		foreach (Price p in prices)
		{
			if (p != null && p.rarity == rarity && !string.IsNullOrEmpty(p.sku))
			{
				return p.sku;
			}
		}
		int i = Array.IndexOf(Rarities, rarity);
		return i >= 0 ? SkinSkus[i] : "";
	}

	private static string ServerUsd(string rarity)
	{
		foreach (Price p in prices)
		{
			if (p != null && p.rarity == rarity && !string.IsNullOrEmpty(p.usd))
			{
				return p.usd;
			}
		}
		int i = Array.IndexOf(Rarities, rarity);
		return i >= 0 ? Usd[i] : "";
	}

	// What a skin of that rarity costs: the store's price, else the server's.
	public static string PriceOf(string rarity)
	{
		string sku = SkuOf(rarity);
		if (!string.IsNullOrEmpty(sku))
		{
			string store = GillaPurchases.MergeStage(sku);
			if (!string.IsNullOrEmpty(store))
			{
				return store;
			}
		}
		return ServerUsd(rarity);
	}

	public static string UsdOfSku(string sku)
	{
		int i = Array.IndexOf(SkinSkus, sku);
		if (i < 0)
		{
			return null;
		}
		return ServerUsd(Rarities[i]);
	}

	private static string RarityOfSku(string sku)
	{
		int i = Array.IndexOf(SkinSkus, sku);
		return i >= 0 ? Rarities[i] : "";
	}

	public static bool Owns(string id)
	{
		if (string.IsNullOrEmpty(id))
		{
			return false;
		}
		return owned.Contains(id);
	}

	// The skin you wear on that monster (a MonsterCatalog name), or null for its own look.
	public static string WornOn(string monster)
	{
		if (string.IsNullOrEmpty(monster))
		{
			return null;
		}
		string skin;
		if (!worn.TryGetValue(monster, out skin))
		{
			return null;
		}
		return Owns(skin) ? skin : null;
	}

	// The number of the skin you wear on that monster (a MonsterCatalog number): what's sent.
	public static byte WornIndex(int monster)
	{
		if (monster < 1)
		{
			return 0;
		}
		MonsterCatalog.Entry e = MonsterCatalog.Of(monster);
		if (e == null)
		{
			return 0;
		}
		int i = GillaSkinCatalog.IndexOf(WornOn(e.name));
		// RECOVERY: unsure - the ISIL clamps the number to 0..255 (a CSEL at 255); read as Clamp.
		return (byte)Mathf.Clamp(i, 0, 255);
	}

	// Asks the server for what you own and wear and the day's shop ("SkinShop").
	public static void Refresh()
	{
		if (asking)
		{
			return;
		}
		asking = true;
		int serial = ++askSerial;
		int stamp = CloudStamp();
		GillaCloud.FlushBoundsRipple("SkinShop", null, json =>
		{
			asking = false;
			Answer a = Parse(json);
			Take(a, stamp);
			FreshAnswered(serial, a != null);
		}, why =>
		{
			asking = false;
			Problem = why.StartsWith("no ") ? "update" : "server";
			retryAt = Time.unscaledTime + 60f;
			Version = Version + 1;
			FreshAnswered(serial, false);
		});
	}

	// said(true) once an answer asked for after now has come (false: it didn't, within 10 seconds).
	private static void Fresh(Action<bool> said)
	{
		freshWaiters.Add((askSerial + 1, said));
		freshUntil = Time.unscaledTime + 10f;
		if (!asking)
		{
			Refresh();
		}
	}

	private static void FreshAnswered(int serial, bool ok)
	{
		int i = 0;
		while (i < freshWaiters.Count)
		{
			(int need, Action<bool> said) w = freshWaiters[i];
			if (w.need > serial)
			{
				i++;
				continue;
			}
			freshWaiters.RemoveAt(i);
			if (w.said != null)
			{
				try
				{
					w.said(ok);
				}
				catch (Exception e)
				{
					Debug.LogException(e);
				}
			}
		}
		if (freshWaiters.Count < 1)
		{
			return;
		}
		if (asking)
		{
			return;
		}
		Refresh();
	}

	private static void FreshTimedOut()
	{
		if (freshWaiters == null || freshWaiters.Count == 0)
		{
			return;
		}
		if (Time.unscaledTime < freshUntil)
		{
			return;
		}
		(int need, Action<bool> said)[] waiting = freshWaiters.ToArray();
		freshWaiters.Clear();
		foreach ((int need, Action<bool> said) w in waiting)
		{
			if (w.said == null)
			{
				continue;
			}
			try
			{
				w.said(false);
			}
			catch (Exception e)
			{
				Debug.LogException(e);
			}
		}
	}

	// Buys the day's skin: done("") once it's yours, else done(why): "failed", "paying", "busy", "server",
	// "changed" (the shop moved on), "bought" (you have it), "cancelled", or what the server said.
	public static void Buy(Action<string> done)
	{
		string skin = Today;
		string sku = TodaySku;
		if (string.IsNullOrEmpty(skin) || string.IsNullOrEmpty(sku))
		{
			if (done != null) done("failed");
			return;
		}
		if (Paying)
		{
			if (done != null) done("paying");
			return;
		}
		if (GillaPurchases.LineWrist)
		{
			if (done != null) done("busy");
			return;
		}
		// The shop as the server has it now, first.
		Fresh(answered =>
		{
			if (!answered)
			{
				if (done != null) done("server");
				return;
			}
			if (Today != skin || TodaySku != sku)
			{
				if (done != null) done("changed");
				return;
			}
			if (TodayBought || Owns(skin))
			{
				if (done != null) done("bought");
				return;
			}
			if (Paying)
			{
				if (done != null) done("paying");
				return;
			}
			// OPEN SOURCE: the day's skin is bought with coins on the server (CloudScript "BuySkin": takes the
			// rarity's SKIN_PRICES coins and gives the skin). It answers like SkinShop; refused: "changed",
			// "bought", "owned", "not-enough-coins" or "server".
			int stamp = CloudStamp();
			Dictionary<string, object> args = new Dictionary<string, object>();
			args["skin"] = skin;
			GillaCloud.FlushBoundsRipple("BuySkin", args, json =>
			{
				Answer bought = Parse(json);
				if (bought == null)
				{
					if (done != null) done("server");
					return;
				}
				Take(bought, stamp);
				string why = string.IsNullOrEmpty(bought.refused) ? "" : bought.refused;
				if (why == "owned") why = "bought";
				if (done != null) done(why);
			}, failed =>
			{
				if (done != null) done("server");
			});
		});
	}

	private static void Paid(string sku, string skin, string otherwise, Action<string> done)
	{
		StartPaying(sku, skin);
		Await(skin, 30f, otherwise, done);
	}

	// What to say of payments the server is keeping for a later day (empty: none).
	public static string[] HeldNotes()
	{
		if (held.Count == 0)
		{
			return new string[0];
		}
		string rarity = "";
		if (held.Count < 2)
		{
			foreach (string sku in held)
			{
				string r = RarityOfSku(sku);
				rarity = r != null ? r.ToUpperInvariant() : "";
				break;
			}
		}
		string[] notes = new string[2];
		if (held.Count >= 2)
		{
			notes[0] = "SKINS PAID FOR - YOU GET THEM WHEN THEIR RARITY IS IN THE SHOP";
			notes[1] = "SKINS PAID FOR - WAITING ON THEIR RARITY";
		}
		else
		{
			notes[0] = rarity + " PAID FOR - YOU GET THE NEXT " + rarity + " SKIN";
			notes[1] = rarity + " PAID FOR - NEXT " + rarity + " IS YOURS";
		}
		return notes;
	}

	private static void StartPaying(string sku, string skin)
	{
		paidSku = sku ?? "";
		paidSkin = skin ?? "";
		held.Remove(paidSku);
		chaseStep = 0;
		nextChase = Time.unscaledTime + ChaseAfter[0];
		Version = Version + 1;
	}

	private static void StopPaying(string why)
	{
		if (Paying)
		{
			Debug.Log("[GillaMonsterSkins] the payment for " + paidSkin + " (" + paidSku + "): " + why);
		}
		paidSku = "";
		paidSkin = "";
		Version = Version + 1;
	}

	// The server keeps that payment for a day with a skin of its rarity.
	private static void Hold(string sku)
	{
		if (!IsSkinSku(sku))
		{
			return;
		}
		if (held.Add(sku))
		{
			Debug.Log("[GillaMonsterSkins] " + sku + ": paid, and kept by the server for the next day with a skin of its rarity");
		}
		if (paidSku == sku)
		{
			StopPaying("kept for a later day");
		}
		Version = Version + 1;
	}

	// Each frame: asks again when the server's said something changed, and keeps asking the server to redeem a
	// payment (on the ChaseAfter steps) until the skin is yours.
	private static void Chase()
	{
		float now = Time.unscaledTime;
		if (lookAt > 0f && now >= lookAt && !asking)
		{
			lookAt = 0f;
			Refresh();
		}
		if (!Paying)
		{
			UseHeld();
			LookAtList(false);
			return;
		}
		if (Owns(paidSkin) || (TodayBought && TodaySku == paidSku))
		{
			StopPaying("it's yours");
			return;
		}
		if (now < nextChase)
		{
			return;
		}
		if (chaseStep >= ChaseAfter.Length)
		{
			string sku = paidSku;
			StopPaying("asked " + chaseStep.ToString() + " times");
			GillaPurchases.ShowShape(sku, listed =>
			{
				if (listed == true)
				{
					Hold(sku);
					lookAt = Time.unscaledTime + 0.5f;
				}
			});
			return;
		}
		AskRedeem(paidSku);
		chaseStep++;
		nextChase = now + ChaseAfter[Mathf.Min(chaseStep, ChaseAfter.Length - 1)];
	}

	// A payment kept for a later day, used on a day whose skin is of its rarity.
	private static void UseHeld()
	{
		if (!ShopKnown)
		{
			return;
		}
		if (TodayBought)
		{
			return;
		}
		if (string.IsNullOrEmpty(Today))
		{
			return;
		}
		if (string.IsNullOrEmpty(TodaySku))
		{
			return;
		}
		if (!held.Contains(TodaySku))
		{
			return;
		}
		if (usedFor == Today)
		{
			return;
		}
		usedFor = Today;
		Debug.Log("[GillaMonsterSkins] a " + TodayRarity + " payment kept for a day like this: " + Today + " asked for with it");
		StartPaying(TodaySku, Today);
	}

	// Which rarities' add-ons the store has as paid for (and not used): the payments kept for a later day.
	// Looked at every two minutes while there are some (always: now).
	private static void LookAtList(bool always)
	{
		if (!always)
		{
			if (held.Count == 0)
			{
				return;
			}
			if (Time.unscaledTime - nextListLook < 0f)
			{
				return;
			}
		}
		nextListLook = Time.unscaledTime + 120f;
		GillaPurchases.SampleRingDial(list =>
		{
			if (list == null)
			{
				return;
			}
			bool changed = false;
			foreach (string sku in SkinSkus)
			{
				if (list.Contains(sku) && sku != paidSku)
				{
					changed |= held.Add(sku);
				}
				else
				{
					changed |= held.Remove(sku);
				}
			}
			if (changed)
			{
				Version = Version + 1;
			}
		});
	}

	private static void AskRedeem(string sku)
	{
		GillaCloud.QueuePulse(sku);
	}

	// The server has dealt with a payment (GillaCloud.Redeemed).
	private static void OnRedeemed(string sku, string refused)
	{
		if (!IsSkinSku(sku))
		{
			return;
		}
		if (refused == "skin-held")
		{
			Hold(sku);
		}
		lookAt = Time.unscaledTime + 0.3f;
	}

	// done("") once that skin is yours, or done(otherwise) when the time's up; asks the server every 3 seconds.
	private static void Await(string skin, float seconds, string otherwise, Action<string> done)
	{
		awaitSkin = skin;
		awaitElse = otherwise;
		awaitDone = done;
		awaitUntil = Time.unscaledTime + seconds;
		awaitNextAsk = Time.unscaledTime + 1.5f;
		Awaiting();
	}

	private static void Awaiting()
	{
		if (awaitSkin == null)
		{
			return;
		}
		if (!Owns(awaitSkin))
		{
			if (Time.unscaledTime < awaitUntil)
			{
				if (Time.unscaledTime < awaitNextAsk)
				{
					return;
				}
				if (asking)
				{
					return;
				}
				awaitNextAsk = Time.unscaledTime + 3f;
				Refresh();
				return;
			}
		}
		Action<string> done = awaitDone;
		string result;
		if (Owns(awaitSkin))
		{
			result = "";
		}
		else
		{
			result = awaitElse;
			if (result == "paid")
			{
				retryAt = Time.unscaledTime + 30f;
			}
		}
		awaitSkin = null;
		awaitDone = null;
		if (done != null)
		{
			done(result);
		}
	}

	// Wears that skin on that monster (null or empty: its own look), on the server ("EquipSkin"). done("") when
	// it's on, else done(why).
	public static void Equip(string monster, string skin, Action<string> done = null)
	{
		int stamp = CloudStamp();
		Dictionary<string, object> args = new Dictionary<string, object>();
		args.Add("monster", monster ?? "");
		args.Add("skin", skin ?? "");
		GillaCloud.FlushBoundsRipple("EquipSkin", args, json =>
		{
			Answer a = Parse(json);
			Take(a, stamp);
			if (done != null)
			{
				done(a == null ? "server" : (a.refused ?? ""));
			}
		}, why =>
		{
			Problem = "server";
			Version = Version + 1;
			if (done != null)
			{
				done("server");
			}
		});
	}

	private static Answer Parse(string json)
	{
		try
		{
			return JsonUtility.FromJson<Answer>(json);
		}
		catch (Exception e)
		{
			// RECOVERY: unsure - the build catches here (the handler is cut short in the ISIL); logged and null.
			Debug.LogException(e);
			return null;
		}
	}

	private static void Take(Answer a)
	{
		Take(a, CloudStamp());
	}

	// Takes in what the server answered.
	private static void Take(Answer a, int stamp)
	{
		if (a == null)
		{
			Problem = "server";
			Version = Version + 1;
			return;
		}
		Problem = a.refused ?? "";
		if (a.skins != null)
		{
			owned.Clear();
			owned.UnionWith(a.skins);
			Known = true;
		}
		if (a.worn != null)
		{
			worn.Clear();
			foreach (WornRow row in a.worn)
			{
				if (row != null && !string.IsNullOrEmpty(row.monster))
				{
					worn[row.monster] = row.skin;
				}
			}
		}
		Shop s = a.shop;
		if (s != null && s.day > 0 && !string.IsNullOrEmpty(s.monster))
		{
			Today = s.skin ?? "";
			TodayMonster = s.monster ?? "";
			TodayRarity = s.rarity ?? "";
			TodayPrice = s.price;
			prices = s.prices ?? new Price[0];
			TodayUsd = s.usd ?? "";
			TodaySku = s.sku ?? "";
			TodayBought = s.bought;
			float left = s.nextMs / 1000f;
			NextAt = Time.realtimeSinceStartup + (left >= 0f ? left : 0f);
			shopUntilUtc = DateTime.UtcNow.AddMilliseconds(Math.Max(0L, s.nextMs));
			odds = s.odds ?? new Odds[0];
			rates = s.rates ?? new Odds[0];
			all = s.all ?? new Offer[0];
			ShopKnown = true;
		}
		// The account's balances as the server sent them, unless something's changed here since it was asked.
		if (a.coins >= 0 && a.owned != null && TakeRigStandIn(stamp))
		{
			Coins.OrderOrder(a.coins, a.owned, a.bolts);
		}
		Version = Version + 1;
	}

	[RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
	private static void Begin()
	{
		GillaCloud.Redeemed -= OnRedeemed;
		GillaCloud.Redeemed += OnRedeemed;
		if (FindAnyObjectByType<GillaMonsterSkins>() != null)
		{
			return;
		}
		ForgetPayments();
		GameObject go = new GameObject("GillaMonsterSkins");
		go.hideFlags = HideFlags.HideInHierarchy;
		DontDestroyOnLoad(go);
		go.AddComponent<GillaMonsterSkins>();
	}

	private void Update()
	{
		Awaiting();
		Chase();
		FreshTimedOut();
		if (!GillaCloud.BeatStyle)
		{
			// Signed out: asked again once signed in.
			asked = false;
			return;
		}
		if (asking)
		{
			return;
		}
		if (!asked)
		{
			Ask();
			return;
		}
		if (ShopKnown)
		{
			// The next day's shop (a moment after it's due), or a stale one now and then.
			if (NextAt > 0f && Time.realtimeSinceStartup >= NextAt + 2f && rolledFor != NextAt)
			{
				rolledFor = NextAt;
				Ask();
				return;
			}
			if (ShopStale && Time.unscaledTime >= staleAskAt)
			{
				staleAskAt = Time.unscaledTime + 15f;
				Ask();
			}
			return;
		}
		if (retryAt > 0f && Time.unscaledTime >= retryAt)
		{
			Ask();
		}
	}

	private static void Ask()
	{
		bool was = asked;
		asked = true;
		retryAt = 0f;
		Refresh();
		if (!was)
		{
			LookAtList(true);
		}
	}

	private void OnApplicationPause(bool paused)
	{
		if (!paused)
		{
			asked = false;
		}
	}

	private static void ForgetPayments()
	{
		paidSku = "";
		paidSkin = "";
		usedFor = "";
		nextChase = 0f;
		nextListLook = 0f;
		chaseStep = 0;
		held.Clear();
		freshWaiters.Clear();
		shopUntilUtc = DateTime.MinValue;
	}

	// Puts the skin with that number (0: none) on a monster's body: its body materials drawn with the skin's
	// textures, its extra pieces on its bones. Putting another on (or none) takes the last one off first.
	public static void Apply(GameObject body, int index)
	{
		if (body == null)
		{
			return;
		}
		SkinOn on = body.GetComponent<SkinOn>();
		if (on == null)
		{
			if (index == 0)
			{
				return;
			}
			on = body.AddComponent<SkinOn>();
		}
		else if (on.index == index)
		{
			return;
		}
		on.TakeOff();
		on.index = index;
		GillaSkinCatalog.Skin s = GillaSkinCatalog.Of(index);
		GillaSkinLook look = s != null ? s.Look() : null;
		if (look == null)
		{
			return;
		}
		Renderer[] renderers = body.GetComponentsInChildren<Renderer>(true);
		foreach (Renderer r in renderers)
		{
			if (on.IsPart(r))
			{
				continue;
			}
			Material[] mats = r.sharedMaterials;
			bool changed = false;
			for (int i = 0; i < mats.Length; i++)
			{
				Material skinned = SkinMaterial(mats[i], s.id, look);
				if (skinned == null)
				{
					continue;
				}
				if (!changed)
				{
					on.originals[r] = r.sharedMaterials;
					changed = true;
				}
				mats[i] = skinned;
			}
			if (changed)
			{
				r.sharedMaterials = mats;
			}
		}
		if (look.parts != null)
		{
			on.parts = AttachParts(body, look.parts);
		}
	}

	// A copy of a body material drawn with the skin (null: that material isn't the body's). A body material is
	// one drawn with an "..._Albedo" texture, or one named "..._Body". One copy for each material and skin.
	private static Material SkinMaterial(Material m, string id, GillaSkinLook look)
	{
		if (m == null)
		{
			return null;
		}
		if (look.albedo == null)
		{
			return null;
		}
		if (!m.HasProperty(BaseMap))
		{
			return null;
		}
		Texture tex = m.GetTexture(BaseMap);
		bool body = (tex != null && tex.name.EndsWith("_Albedo", StringComparison.OrdinalIgnoreCase)) || m.name.EndsWith("_Body", StringComparison.OrdinalIgnoreCase);
		if (!body)
		{
			return null;
		}
		(Material, string) key = (m, id);
		Material copy;
		if (made.TryGetValue(key, out copy) && copy != null)
		{
			return copy;
		}
		copy = new Material(m);
		copy.name = m.name + " (" + id + ")";
		copy.SetTexture(BaseMap, look.albedo);
		if (copy.HasProperty(MainTex))
		{
			copy.SetTexture(MainTex, look.albedo);
		}
		Color c = look.emissionColor;
		if (look.emission != null && Mathf.Max(c.r, Mathf.Max(c.g, c.b)) > 0f)
		{
			copy.EnableKeyword("_EMISSION");
			copy.globalIlluminationFlags = MaterialGlobalIlluminationFlags.None;
			copy.SetTexture(EmissionMap, look.emission);
			copy.SetColor(EmissionColor, look.emissionColor);
		}
		made[key] = copy;
		return copy;
	}

	// A skin's extra pieces on a body: the prefab put under the body, its skinned meshes moved onto the body's own
	// bones (by name). A piece with a bone the body hasn't is left off.
	private static GameObject AttachParts(GameObject body, GameObject prefab)
	{
		Dictionary<string, Transform> bones = new Dictionary<string, Transform>();
		foreach (Transform t in body.GetComponentsInChildren<Transform>(true))
		{
			if (t != null && !bones.ContainsKey(t.name))
			{
				bones[t.name] = t;
			}
		}
		GameObject parts = Instantiate(prefab, body.transform, false);
		parts.name = prefab.name + " (skin)";
		// On the layer the body's own skinned meshes draw on.
		int layer = body.layer;
		foreach (SkinnedMeshRenderer r in body.GetComponentsInChildren<SkinnedMeshRenderer>(true))
		{
			if (r.transform.IsChildOf(parts.transform))
			{
				continue;
			}
			layer = r.gameObject.layer;
			break;
		}
		foreach (Transform t in parts.GetComponentsInChildren<Transform>(true))
		{
			t.gameObject.layer = layer;
		}
		foreach (SkinnedMeshRenderer piece in parts.GetComponentsInChildren<SkinnedMeshRenderer>(true))
		{
			Transform[] from = piece.bones;
			Transform[] to = new Transform[from.Length];
			bool allFound = true;
			for (int i = 0; i < from.Length; i++)
			{
				Transform b = null;
				if (from[i] != null)
				{
					bones.TryGetValue(from[i].name, out b);
				}
				to[i] = b;
				allFound &= to[i] != null;
			}
			if (allFound)
			{
				piece.bones = to;
				Transform root;
				if (piece.rootBone != null && bones.TryGetValue(piece.rootBone.name, out root))
				{
					piece.rootBone = root;
				}
				piece.updateWhenOffscreen = false;
				continue;
			}
			Debug.LogWarning("[GillaMonsterSkins] " + prefab.name + "'s " + piece.name + " has bones " + body.name + " hasn't: left off");
			piece.enabled = false;
		}
		foreach (Animator animator in parts.GetComponentsInChildren<Animator>(true))
		{
			animator.enabled = false;
		}
		return parts;
	}

	// ---- stand-ins for GillaCloud members the project's GillaCloud doesn't have yet

	// RECOVERY: stand-in for GillaCloud.SwingGrid (the build's account-state stamp, missing in the project).
	private static int CloudStamp()
	{
		return 0;
	}

	// RECOVERY: stand-in for GillaCloud.TakeRig(stamp) (missing in the project). The build takes the server's
	// balances only when nothing changed locally since the ask; without it they're left to GillaCloud's own sync.
	private static bool TakeRigStandIn(int stamp)
	{
		return false;
	}

	// ---- kept for project callers (not in build)

	// RECOVERY: kept for project callers (not in build) - a skin's PlayFab item id (Editor catalog export).
	public static string ItemOf(string skin)
	{
		return skin;
	}

	// RECOVERY: kept for project callers (not in build) - the old coin-crate names (Editor catalog export).
	public const int DefaultCratePrice = 1000;

	// RECOVERY: kept for project callers (not in build).
	public static string CrateOf(string monster)
	{
		return string.IsNullOrEmpty(monster) ? null : "SkinCrate" + monster;
	}

	// RECOVERY: kept for project callers (not in build).
	public static string DropsOf(string monster)
	{
		return string.IsNullOrEmpty(monster) ? null : "SkinDrops" + monster;
	}

	// RECOVERY: kept for project callers (not in build) - a skin's number: its 1-based place in the catalog.
	public static int NumberOf(string skin)
	{
		return GillaSkinCatalog.IndexOf(skin);
	}

	// RECOVERY: kept for project callers (not in build).
	public static GillaSkinCatalog.Skin SkinOfNumber(int number)
	{
		return GillaSkinCatalog.Of(number);
	}

	// RECOVERY: kept for project callers (not in build) - the monsters with skins, in the catalog's order.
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

	// RECOVERY: kept for project callers (not in build) - a monster's skins, in the catalog's order.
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

	// RECOVERY: kept for project callers (not in build) - the old crate drop weight by rarity (Editor export).
	public static int WeightOf(GillaSkinCatalog.Skin skin)
	{
		if (skin == null)
		{
			return 0;
		}
		int[] weights = { 60, 26, 10, 4 };
		int r = Mathf.Clamp((int)skin.rarity, 0, weights.Length - 1);
		int count = 0;
		foreach (GillaSkinCatalog.Skin s in SkinsOf(skin.monster))
		{
			if (s.rarity == skin.rarity)
			{
				count++;
			}
		}
		return Mathf.Max(1, Mathf.RoundToInt(weights[r] / (float)Mathf.Max(count, 1)));
	}
}
