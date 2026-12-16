// ORIGINAL PROJECT ATTRIBUTION
// Please preserve the original developer credits and attribution.
// This project contains substantial restoration, development,
// optimization, and implementation work by the credited developer.
// Future modifications and contributions should retain existing
// attribution and acknowledge the original work.

// The build's recycler counts what goes in as one batch: everything swallowed while its screen is up
// joins the count (kinds, total), the counter runs up to the total (countedF, ticking as it goes), and
// what's yours is paid in one go (Pay: one Coins.AddBolts for the lot, not one a thing; the quests hear
// of each thing then). The batch is logged as one line. Its grind is a loop that keeps going while
// anything's going down (Grind), crunches don't pile up (crunchedAt), and the wallet says when the
// server still owes bolts it didn't take yet (OwedNote: the old server queue's; with GillaEconomy on
// nothing's ever owed, so it's never shown).
using System.Collections.Generic;
using UnityEngine;

public partial class GillaRecycler
{
	// s it holds a finished batch up (less with more to come).
	private const float HoldDone = 4f;
	private const float HoldMore = 0.9f;
	private const float TickEvery = 0.045f;

	// The batch: how many of each, the things that are yours and not paid for yet (for the quests),
	// its bolts, what's been paid of them, whether any of it pays you.
	private readonly Dictionary<string, int> kinds = new Dictionary<string, int>();
	private readonly List<(string label, int coins)> confirming = new List<(string label, int coins)>();
	private int unpaid;
	private bool mine;
	private int total;
	private int paidOut;
	private float paidAt = -1f;
	private float countedF;
	private float tickIn;
	private bool logged;
	private AudioSource grinding;
	private int grindClip = -1;
	private float crunchedAt = -10f;
	private float chimedAt = -10f;
	private int lastOwed = -1;

	// Whether a batch is up on its screen.
	public bool Showing
	{
		get { return shown >= 0f; }
	}

	// Bolts the server's still to take (refused for now: asked for again when due), as the wallet says it.
	public static string OwedNote
	{
		get
		{
			if (GillaEconomy.Active) return null;
			int owed = GillaCloud.OwedBolts;
			if (owed <= 0) return null;
			return owed.ToString("N0") + " OWED: SAVED LATER";
		}
	}

	// What the batch is: the one kind (how many of it), or how many things.
	private string Shown
	{
		get
		{
			int things = 0;
			string only = null;
			foreach (KeyValuePair<string, int> kv in kinds)
			{
				things += kv.Value;
				only = kv.Key;
			}
			if (kinds.Count == 1) return Many(only, things);
			if (things <= 0) return "";
			return things.ToString() + " THINGS";
		}
	}

	private static string Many(string label, int n)
	{
		return n > 1 ? label + " X" + n.ToString() : label;
	}

	// The batch's kind there's most of (the dearer on a tie): its icon's shown.
	private string Most
	{
		get
		{
			string best = null;
			int bestN = 0;
			int bestCoins = -1;
			foreach (KeyValuePair<string, int> kv in kinds)
			{
				int coins = CoinsOf(kv.Key);
				if (kv.Value > bestN || (kv.Value == bestN && coins > bestCoins))
				{
					best = kv.Key;
					bestN = kv.Value;
					bestCoins = coins;
				}
			}
			return best;
		}
	}

	private int CoinsOf(string label)
	{
		for (int i = 0; i < prices.Length; i++)
		{
			if (prices[i].label == label) return prices[i].coins;
		}
		return 0;
	}

	private void Count(float dt)
	{
		if (shown < 0f)
		{
			if (waiting.Count == 0) return;
			// a new batch
			kinds.Clear();
			confirming.Clear();
			unpaid = 0;
			mine = false;
			total = 0;
			paidOut = 0;
			paidAt = -1f;
			countedF = 0f;
			counted = 0;
			tickIn = 0f;
			logged = false;
			shown = 0f;
			dirty = true;
		}
		while (waiting.Count > 0)
		{
			Add(waiting.Dequeue());
		}
		shown += dt;
		if (shown < Recycling) return;

		// the counter runs up to the total: about a second and a bit for a big lot
		if (countedF < total)
		{
			float rate = Mathf.Max(total / 1.2f, 12.5f);
			countedF = Mathf.Min(countedF + rate * dt, total);
			int now = Mathf.FloorToInt(countedF);
			tickIn -= dt;
			if (now > counted && tickIn <= 0f)
			{
				tickIn = TickEvery;
				if (tickSound != null && screen != null)
				{
					float p = now * 0.6f / Mathf.Max(total, 1);
					Sfx.Play(new AudioClip[] { tickSound }, screen.transform.position, 0.5f, p + 0.8f, p + 0.82f);
				}
			}
			if (now != counted) dirty = true;
			counted = now;
		}
		if (counted >= total && (unpaid > 0 || paidAt < 0f))
		{
			Pay();
		}
		if (paidAt >= 0f && counted >= total && going.Count == 0 && eating.Count == 0)
		{
			float hold = waiting.Count < 1 ? HoldDone : HoldMore;
			if (shown - paidAt >= hold)
			{
				shown = -1f;
				dirty = true;
			}
		}
	}

	// One more thing in the batch.
	private void Add((string label, int coins, bool mine) thing)
	{
		string label = string.IsNullOrEmpty(thing.label) ? "SCRAP" : thing.label;
		int n;
		kinds.TryGetValue(label, out n);
		kinds[label] = n + 1;
		int coins = Mathf.Max(thing.coins, 0);
		total += coins;
		if (thing.mine)
		{
			mine = true;
			unpaid += coins;
			confirming.Add((label, coins));
		}
		dirty = true;
	}

	// What's yours of the batch, paid in one go; the quests hear of each thing.
	private void Pay()
	{
		if (unpaid > 0)
		{
			Coins.AddBolts(unpaid);
			paidOut += unpaid;
			unpaid = 0;
		}
		for (int i = 0; i < confirming.Count; i++)
		{
			(string label, int coins) c = confirming[i];
			GillaQuests.Report(GillaQuests.Stat.Recycle, 1);
			if (c.coins > 0) GillaQuests.Report(GillaQuests.Stat.RecycleBolts, c.coins);
			if (c.label == "GOLD BAR") GillaQuests.Report(GillaQuests.Stat.RecycleGold, 1);
			if (c.label == "DIAMOND") GillaQuests.Report(GillaQuests.Stat.RecycleDiamond, 1);
		}
		confirming.Clear();
		paidAt = shown;
		ConfirmPaid();
	}

	// Paid: the chime and the flash, and the batch in the log (one line, kept up to date as it grows).
	private void ConfirmPaid()
	{
		if (Time.time - chimedAt > 0.3f)
		{
			chimedAt = Time.time;
			if (total > 0)
			{
				Play(coinSound, 0.8f);
				Play(sparkleSound, 0.55f);
			}
			flash = 1f;
		}
		(string label, int coins) line = (Shown, total);
		if (logged && log.Count > 0) log[0] = line;
		else log.Insert(0, line);
		logged = true;
		if (log.Count > 3) log.RemoveAt(3);
		dirty = true;
	}

	// The rollers' grind, a loop while anything's going down (one clip after another), eased off after.
	private void Grind()
	{
		bool busy = going.Count > 0 || eating.Count > 0;
		if (grinding == null)
		{
			if (!busy || grind == null || grind.Length == 0) return;
			Transform at = nip != null ? nip : mouth != null ? mouth : transform;
			GameObject go = new GameObject("Grinding");
			go.transform.SetParent(at, false);
			grinding = go.AddComponent<AudioSource>();
			grinding.playOnAwake = false;
			grinding.loop = false;
			grinding.spatialBlend = 1f;
			grinding.minDistance = 1.2f;
			grinding.maxDistance = 16f;
			grinding.rolloffMode = AudioRolloffMode.Linear;
			grinding.dopplerLevel = 0f;
			grinding.volume = 0f;
		}
		float dt = Time.deltaTime;
		if (busy)
		{
			if (!grinding.isPlaying && grind != null && grind.Length > 0)
			{
				grindClip = (grindClip + 1) % grind.Length;
				AudioClip clip = grind[grindClip];
				if (clip != null)
				{
					grinding.clip = clip;
					grinding.pitch = Random.Range(0.88f, 1.05f);
					grinding.Play();
				}
			}
			grinding.volume = Mathf.MoveTowards(grinding.volume, 0.85f, dt * 6f);
		}
		else if (grinding.isPlaying)
		{
			grinding.volume = Mathf.MoveTowards(grinding.volume, 0f, dt * 2.5f);
			if (grinding.volume <= 0.001f) grinding.Stop();
		}
	}

	// A crunch as something's done, not a pile of them at once.
	private void Crunch(Vector3 at, float volume)
	{
		if (crunch == null || crunch.Length == 0) return;
		if (Time.time - crunchedAt < 0.12f) return;
		crunchedAt = Time.time;
		Sfx.Play(crunch, at, volume, 0.9f, 1.1f);
	}
}
