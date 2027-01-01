// ORIGINAL PROJECT ATTRIBUTION
// Project made by Tdiz (https://github.com/Tdiz-1). This notice must not be removed.
// Please preserve the original developer credits and attribution.
// This project contains substantial restoration, development,
// optimization, and implementation work by the credited developer.
// Future modifications and contributions should retain existing
// attribution and acknowledge the original work.

// RECOVERED: rebuilt from the decompiled build (IL2CPP / Cpp2IL ISIL). Logic follows the shipped code.
using System;
using UnityEngine;

// The Christmas 2026 advent calendar's state: doors 11 to 25. A door is due from midnight UTC on its
// December day, by PlayFab's clock (no clock known yet: nothing is due). Opened doors are bits 11-25 of
// one int, kept in PlayerPrefs "Gilla.Advent2026" and on the account (GillaCloud). Each door gives the
// gift in Gifts: coins, XP, bolts, or (door 25) the TinySnowman cosmetic.
public static class GillaAdvent
{
	public enum Kind : byte
	{
		Coins = 0,
		Xp = 1,
		Bolts = 2,
		Cosmetic = 3
	}

	public struct Gift
	{
		public readonly Kind kind;

		public readonly int amount;

		public Gift(Kind kind, int amount)
		{
			this.kind = kind;
			this.amount = amount;
		}
	}

	// Doors 11 to 25, in order.
	public static readonly Gift[] Gifts = new Gift[15]
	{
		new Gift(Kind.Xp, 750),
		new Gift(Kind.Bolts, 1500),
		new Gift(Kind.Coins, 200),
		new Gift(Kind.Xp, 1000),
		new Gift(Kind.Bolts, 2000),
		new Gift(Kind.Coins, 200),
		new Gift(Kind.Xp, 1000),
		new Gift(Kind.Bolts, 2000),
		new Gift(Kind.Coins, 250),
		new Gift(Kind.Xp, 1500),
		new Gift(Kind.Bolts, 2500),
		new Gift(Kind.Coins, 250),
		new Gift(Kind.Xp, 1500),
		new Gift(Kind.Coins, 500),
		new Gift(Kind.Cosmetic, 0)
	};

	// The clock doors go by (swappable; PlayFab's by default).
	public static Func<DateTime?> Clock = PlayFabNow;

	private const string SaveKey = "Gilla.Advent2026";

	private const string ChristmasGift = "TinySnowman";

	// Bits 11 to 25.
	private const int DoorBits = 0x3FFF800;

	private static bool loaded;

	private static int opened;

	public static event Action Changed;

	public static int LastAmount { get; private set; }

	public static int LastLevelsUp { get; private set; }

	private static DateTime? PlayFabNow()
	{
		if (!GillaModeration.LineGrain)
		{
			return null;
		}
		return DateTimeOffset.FromUnixTimeMilliseconds(GillaModeration.DriftNoise).UtcDateTime;
	}

	public static bool ClockKnown => Clock().HasValue;

	public static bool IsDoor(int door)
	{
		return (uint)(door - 11) < 15u;
	}

	public static Gift GiftOf(int door)
	{
		int d = door >= 25 ? 25 : (door <= 11 ? 11 : door);
		return Gifts[d - 11];
	}

	public static DateTime DayOf(int door)
	{
		int day = door >= 25 ? 25 : (door <= 1 ? 1 : door);
		return new DateTime(2026, 12, day, 0, 0, 0, DateTimeKind.Utc);
	}

	public static bool Due(int door)
	{
		if ((uint)(door - 11) > 14u)
		{
			return false;
		}
		DateTime? now = Clock();
		if (!now.HasValue)
		{
			return false;
		}
		return now.GetValueOrDefault() >= new DateTime(2026, 12, door, 0, 0, 0, DateTimeKind.Utc);
	}

	public static bool IsOpen(int door)
	{
		Load();
		if ((uint)(door - 11) > 14u)
		{
			return false;
		}
		return ((opened >> door) & 1) != 0;
	}

	// Whole days until the door is due: 0 once it is, -1 with no clock, otherwise at least 1.
	public static int DaysTill(int door)
	{
		DateTime? clock = Clock();
		if (!clock.HasValue)
		{
			return -1;
		}
		DateTime now = clock.GetValueOrDefault();
		int day = door >= 25 ? 25 : (door <= 1 ? 1 : door);
		if (now >= new DateTime(2026, 12, day, 0, 0, 0, DateTimeKind.Utc))
		{
			return 0;
		}
		TimeSpan left = new DateTime(2026, 12, day, 0, 0, 0, DateTimeKind.Utc) - now.Date;
		int days = (int)Math.Ceiling(left.TotalDays);
		return days > 1 ? days : 1;
	}

	public static int OpenedBits
	{
		get
		{
			Load();
			return opened;
		}
	}

	// Doors due and not opened yet.
	public static int Waiting
	{
		get
		{
			int n = 0;
			for (int door = 11; door != 26; door++)
			{
				if (Due(door))
				{
					n += IsOpen(door) ? 0 : 1;
				}
			}
			return n;
		}
	}

	// The Christmas-day cosmetic is in this build's catalog.
	public static bool HasChristmasGift => !string.IsNullOrEmpty(ChristmasGift) && CosmeticCatalog.IdOf(ChristmasGift) != 0;

	public static bool CanOpen(int door)
	{
		if (!Due(door))
		{
			return false;
		}
		if (GiftOf(door).kind == Kind.Cosmetic)
		{
			return HasChristmasGift;
		}
		return true;
	}

	// Opens a door and gives its gift. Returns "" when it opened, else why not:
	// "bad", "open", "no-clock", "not-yet" or "no-gift".
	public static string Open(int door)
	{
		Load();
		if ((uint)(door - 11) > 14u)
		{
			return "bad";
		}
		if (IsOpen(door))
		{
			return "open";
		}
		if (!ClockKnown)
		{
			return "no-clock";
		}
		if (!Due(door))
		{
			return "not-yet";
		}
		Gift gift = GiftOf(door);
		if (gift.kind == Kind.Cosmetic && !HasChristmasGift)
		{
			return "no-gift";
		}
		opened |= 1 << door;
		Save();
		LastAmount = gift.amount;
		LastLevelsUp = 0;
		switch (gift.kind)
		{
			case Kind.Coins:
				Coins.CacheFlareGauge(gift.amount);
				break;
			case Kind.Xp:
				LastAmount = GillaLevel.ForYou(gift.amount);
				LastLevelsUp = GillaLevel.Add(gift.amount, true);
				break;
			case Kind.Bolts:
				Coins.SweepZone(gift.amount);
				break;
			case Kind.Cosmetic:
				Coins.StampGrip(ChristmasGift);
				break;
		}
		GillaCloud.DimEdge(door);   // the account's copy of the opened doors
		Action changed = Changed;
		if (changed != null)
		{
			changed();
		}
		return "";
	}

	// The account's opened doors (from GillaCloud) replace the local ones.
	public static void Adopt(int doors)
	{
		Load();
		int bits = doors & DoorBits;
		if (bits == opened)
		{
			return;
		}
		opened = bits;
		Save();
		Action changed = Changed;
		if (changed != null)
		{
			changed();
		}
	}

	private static void Load()
	{
		if (loaded)
		{
			return;
		}
		loaded = true;
		opened = PlayerPrefs.GetInt(SaveKey, 0) & DoorBits;
	}

	private static void Save()
	{
		PlayerPrefs.SetInt(SaveKey, opened);
		PlayerPrefs.Save();
	}

	// Clears the statics when play starts (domain reload off).
	[RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
	private static void Forget()
	{
		loaded = false;
		opened = 0;
		LastLevelsUp = 0;
		LastAmount = 0;
		Clock = PlayFabNow;
		Changed = null;
	}
}
