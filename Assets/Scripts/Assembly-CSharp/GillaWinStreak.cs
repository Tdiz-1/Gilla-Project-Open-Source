// ORIGINAL PROJECT ATTRIBUTION
// Project made by Tdiz (https://github.com/Tdiz-1). This notice must not be removed.
// Please preserve the original developer credits and attribution.
// This project contains substantial restoration, development,
// optimization, and implementation work by the credited developer.
// Future modifications and contributions should retain existing
// attribution and acknowledge the original work.

using System;
using System.Collections.Generic;
using System.Security.Cryptography;
using System.Text;
using Fusion;
using PlayFab;
using UnityEngine;

// Your BE THE MONSTER win streak: hunts won in a row in public rooms (5 or more in the hunt, not INFECTION).
// Kept on the headset per account, told to the server (which has the last word), and witnessed: other
// headsets in the hunt vouch for your win with a signed note the server checks. A lost streak can be bought
// back at the RECOVER STREAK stand for a while.
// OWNER: no sign-in (kept off on purpose) — every server part here (vouching keys, telling hunts) runs in the
// background only when PlayFab happens to be logged in; nothing here ever blocks play or joining.
public static class GillaWinStreak
{
	[Serializable]
	private class KeysReply
	{
		public long vouchDay;
		public long now;
		public string vouchKey;
		public string vouchNext;
		public string refused;
	}

	private sealed class Out
	{
		public PlayerRef to;
		public int number;
		public char kind;
		public long t0;
		public float due;
		public float until;
		public object round;
	}

	private sealed class Claim
	{
		public string hunt;
		public int result;
		public float due;
		public int expect;
	}

	// Your own streak and the hunt at stake.
	public sealed class Own
	{
		private object stakeIn;
		private object doneIn;
		private int stakeRound = -1;
		private int doneRound = -1;
		private byte stakeStart;
		private byte stakeLast;
		private string stakeRoom = "";
		private float goneAt = -1f;

		public int Streak { get; private set; }
		public bool AtStake => stakeIn != null;
		public string StakeRoom => stakeRoom;
		public string Why { get; private set; } = "";
		public int Settles { get; private set; }
		public int LastResult { get; private set; } = -1;
		public int LastBefore { get; private set; }
		public object LastRound { get; private set; }
		public int LastNumber { get; private set; }
		public string LastRoom { get; private set; } = "";
		public int Stakes { get; private set; }
		public int StakeNumber => stakeRound;
		public int LetGos { get; private set; }
		public string LastLetGoRoom { get; private set; } = "";
		public int LastLetGoNumber { get; private set; }

		public bool Load(int saved, bool stakeWasOpen)
		{
			doneIn = null;
			stakeIn = null;
			goneAt = -1f;
			stakeRound = -1;
			doneRound = -1;
			if (stakeWasOpen)
			{
				Streak = 0;
				Why = string.Format("a hunt was still at stake when the game last stopped, so lost: the streak of {0} is gone", saved);
			}
			else
			{
				Streak = Math.Max(0, saved);
				Why = "";
			}
			return stakeWasOpen;
		}

		public bool Step(object round, int number, byte phase, bool inIt, byte part, bool known, byte winner, string room, bool roomAvoided, bool stakeRoomAvoided, float now, bool publicRoom = true, bool counts = true, bool infection = false)
		{
			if (room == null) room = "";
			bool r = false;
			if (stakeIn != null)
			{
				r = Keep(round, number, phase, inIt, part, winner, room, stakeRoomAvoided, now);
				if (stakeIn != null || round == null) return r;
			}
			else if (round == null)
			{
				return false;
			}
			if (phase != 1) return r;
			if (doneIn == round && doneRound == number) return r;
			if (!inIt || room.Length == 0 || roomAvoided) return r;
			if (!publicRoom)
			{
				doneIn = round;
				doneRound = number;
				Why = string.Format("in hunt {0} of a private room: it doesn't count either way", number);
				return false;
			}
			if (!counts)
			{
				doneIn = round;
				doneRound = number;
				Why = string.Format("in hunt {0}, begun with fewer than {1} in it: it doesn't count either way", number, 5);
				return false;
			}
			if (infection)
			{
				doneIn = round;
				doneRound = number;
				Why = string.Format("in hunt {0}, an INFECTION hunt: it doesn't count either way", number);
				return false;
			}
			if (!known)
			{
				doneIn = round;
				doneRound = number;
				Why = string.Format("in hunt {0} as a monster, but whether you started it as one wasn't seen here (INFECTION, someone out already): it doesn't count", number);
				return true;
			}
			stakeIn = round;
			stakeRoom = room;
			stakeRound = number;
			stakeStart = part;
			stakeLast = part;
			Stakes++;
			goneAt = -1f;
			Why = string.Format("in hunt {0} as {1}: the streak at stake", number, part == 3 ? "a monster" : "a gilla");
			if (part != 3 && part != 1)
			{
				Settle(false, "out of the hunt before it was seen here");
			}
			return true;
		}

		private bool Keep(object round, int number, byte phase, bool inIt, byte part, byte winner, string room, bool stakeRoomAvoided, float now)
		{
			if (round == null || stakeIn != round)
			{
				if (room.Length == 0 || room != stakeRoom)
				{
					if (stakeRoomAvoided) LetGo("taken out of the lobby by the game's own checks");
					else Settle(false, "left the hunt before its end");
					return true;
				}
				if (round != null)
				{
					LetGo("the room's round was made again: the hunt's gone for everyone");
					return true;
				}
				if (goneAt < 0f)
				{
					goneAt = now;
					return false;
				}
				if (now - goneAt > 10f)
				{
					LetGo("the room's round went");
					return true;
				}
				return false;
			}
			goneAt = -1f;
			if (stakeRound != number)
			{
				LetGo("a hunt after yours began with yours never seen to end");
				return true;
			}
			if (inIt) stakeLast = part;
			if (phase == 2)
			{
				Settle(Won(stakeStart, stakeLast, winner), "the hunt's over");
				return true;
			}
			if (phase == 1)
			{
				if (!inIt) return false;
				if (LostAlready(stakeStart, part))
				{
					Settle(false, stakeStart == 1 ? "killed" : "out of the hunt");
					return true;
				}
				return false;
			}
			Settle(winner != 0 && Won(stakeStart, stakeLast, winner), "the hunt's over (its end not seen here)");
			return true;
		}

		public bool Left(bool stakeRoomAvoided)
		{
			object was = stakeIn;
			if (was != null)
			{
				if (stakeRoomAvoided) LetGo("taken out of the lobby by the game's own checks");
				else Settle(false, "left BE THE MONSTER before the hunt's end");
			}
			return was != null;
		}

		private void Settle(bool won, string why)
		{
			LastResult = won ? 1 : 0;
			LastBefore = Streak;
			LastRound = stakeIn;
			LastRoom = stakeRoom;
			LastNumber = stakeRound;
			Settles++;
			if (won) Streak = Streak == int.MaxValue ? Streak : Streak + 1;
			else Streak = 0;
			Done();
			Why = why + (won ? ": won" : ": lost");
		}

		public void Adopt(int streak)
		{
			Streak = Math.Max(0, streak);
			Why = "the server's word";
		}

		private void LetGo(string why)
		{
			LastLetGoRoom = stakeRoom;
			LastLetGoNumber = stakeRound;
			LetGos++;
			Done();
			Why = why + ": the hunt doesn't count";
		}

		private void Done()
		{
			doneIn = stakeIn;
			stakeIn = null;
			doneRound = stakeRound;
			goneAt = -1f;
		}
	}

	// Another player's streak as seen from here: what of their claim this headset can stand behind.
	public sealed class Seen
	{
		private bool anchorNext;
		private byte start;
		private bool settled = true;
		private int back = -1;
		private bool fromStartNow;

		public bool Anchored { get; private set; }
		public int Count { get; private set; }
		public bool StillIn => fromStartNow && !settled;

		public void Begins(byte start, bool fromStart)
		{
			this.start = start;
			settled = false;
			fromStartNow = (start == 1 || start == 3) && fromStart;
			if (start == 0)
			{
				Unsure();
				return;
			}
			if (start == 2)
			{
				Lose();
				return;
			}
			if (fromStart && !Anchored) anchorNext = true;
		}

		public void During(byte now)
		{
			if (!settled && LostAlready(start, now)) Lose();
		}

		public bool Ends(byte end, byte winner)
		{
			if (settled) return false;
			settled = true;
			if (Won(start, end, winner))
			{
				if (Anchored && Count != int.MaxValue) Count++;
				return fromStartNow;
			}
			Lose();
			return false;
		}

		public void Lose()
		{
			Count = 0;
			Anchored = true;
			anchorNext = false;
			settled = true;
		}

		public void Unsure()
		{
			Anchored = false;
			anchorNext = false;
			settled = true;
		}

		public int Shown(int claim, int bought = -1)
		{
			if (bought >= 0)
			{
				if (back >= 0 && back != bought)
				{
					// a buy-back since: what was seen no longer holds
					Anchored = false;
					anchorNext = false;
					settled = true;
				}
				back = bought;
			}
			claim = Math.Max(0, claim);
			if (anchorNext)
			{
				anchorNext = false;
				Anchored = true;
				Count = claim;
				return claim;
			}
			return Anchored ? Math.Min(claim, Count) : claim;
		}
	}

	// The room's hunts as this headset sees them: who started, who's out, who won.
	public sealed class Watcher
	{
		private readonly Dictionary<PlayerRef, Seen> seen = new Dictionary<PlayerRef, Seen>();
		private readonly List<PlayerRef> gone = new List<PlayerRef>();
		private object watchIn;
		private int watchRound = -1;
		private byte watchPhase = 255;
		private bool roundMissing;
		private bool huntCounts;
		public readonly List<PlayerRef> WonNow = new List<PlayerRef>();
		public readonly List<PlayerRef> StillInNow = new List<PlayerRef>();

		public bool EndedNow { get; private set; }
		public bool CutNow { get; private set; }
		public bool CutToNone { get; private set; }
		public object CutRound { get; private set; }
		public int EventNumber { get; private set; }
		public long EventT0 { get; private set; }
		public int EventCount { get; private set; }
		public int HuntNumber { get; private set; } = -1;
		public long HuntT0 { get; private set; }
		public int HuntCount { get; private set; }

		public Seen Of(PlayerRef p)
		{
			if (!seen.TryGetValue(p, out Seen s))
			{
				s = new Seen();
				seen[p] = s;
			}
			return s;
		}

		public void StillInHunt(List<PlayerRef> into)
		{
			if (HuntNumber < 0 || HuntNumber != watchRound || watchPhase != 1) return;
			foreach (KeyValuePair<PlayerRef, Seen> kv in seen)
			{
				if (kv.Value.StillIn) into.Add(kv.Key);
			}
		}

		public void Clear()
		{
			seen.Clear();
			watchIn = null;
			watchRound = -1;
			watchPhase = 255;
			roundMissing = false;
			huntCounts = false;
			HuntNumber = -1;
			HuntT0 = 0L;
			HuntCount = 0;
		}

		private void Cut(bool toNone)
		{
			if (HuntNumber < 0 || HuntNumber != watchRound || watchPhase != 1) return;
			CutNow = true;
			CutToNone = toNone;
			CutRound = watchIn;
			EventNumber = HuntNumber;
			EventT0 = HuntT0;
			EventCount = HuntCount;
			StillInHunt(StillInNow);
		}

		private void UnsureOfAll()
		{
			foreach (KeyValuePair<PlayerRef, Seen> kv in seen) kv.Value.Unsure();
		}

		private void Forget(Func<PlayerRef, bool> inRoom)
		{
			gone.Clear();
			foreach (KeyValuePair<PlayerRef, Seen> kv in seen)
			{
				if (!inRoom(kv.Key)) gone.Add(kv.Key);
			}
			for (int i = 0; i < gone.Count; i++) seen.Remove(gone[i]);
		}

		public void Step(object round, int number, byte phase, byte mode, PlayerRef first, int startMonsters, List<KeyValuePair<PlayerRef, byte>> players, byte winner, Func<PlayerRef, bool> inRoom, long clockMs = 0L)
		{
			EndedNow = false;
			CutNow = false;
			CutToNone = false;
			CutRound = null;
			WonNow.Clear();
			StillInNow.Clear();
			if (round == null)
			{
				if (watchIn == null || roundMissing) return;
				roundMissing = true;
				Cut(true);
				return;
			}
			if (watchIn != round)
			{
				if (!roundMissing) Cut(false);
				Clear();
				watchIn = round;
			}
			roundMissing = false;
			bool cont = watchRound == number || watchRound + 1 == number || watchRound < 0;
			if (phase == 1)
			{
				if (watchRound != number)
				{
					if (!cont || watchPhase == 1) UnsureOfAll();
					if (inRoom != null) Forget(inRoom);
					huntCounts = HuntCounts(mode, players.Count);
					bool fromStart = huntCounts && cont && (watchPhase == 0 || watchPhase == 3);
					bool noOne = mode != 1 || NoOneOutYet(players, startMonsters);
					if (huntCounts)
					{
						for (int i = 0; i < players.Count; i++)
						{
							KeyValuePair<PlayerRef, byte> kv = players[i];
							byte start = noOne ? kv.Value : StartFrom(mode, kv.Value, kv.Key == first);
							Of(kv.Key).Begins(start, fromStart);
						}
					}
					HuntNumber = fromStart ? number : -1;
					HuntT0 = fromStart ? clockMs : 0L;
					HuntCount = players.Count;
				}
				if (huntCounts)
				{
					for (int i = 0; i < players.Count; i++)
					{
						KeyValuePair<PlayerRef, byte> kv = players[i];
						if (seen.TryGetValue(kv.Key, out Seen s)) s.During(kv.Value);
					}
				}
			}
			else if (phase == 2)
			{
				if (watchRound != number)
				{
					if (watchRound >= 0) UnsureOfAll();
				}
				else if (watchPhase == 1)
				{
					if (huntCounts)
					{
						for (int i = 0; i < players.Count; i++)
						{
							KeyValuePair<PlayerRef, byte> kv = players[i];
							if (!seen.TryGetValue(kv.Key, out Seen s)) continue;
							if (inRoom != null && !inRoom(kv.Key)) s.Lose();
							else if (s.Ends(kv.Value, winner) && HuntNumber == number) WonNow.Add(kv.Key);
						}
					}
					if (HuntNumber == number)
					{
						EventNumber = number;
						EndedNow = true;
						EventT0 = HuntT0;
						EventCount = HuntCount;
					}
				}
			}
			else if (watchPhase == 1 || (watchRound >= 0 && watchRound != number))
			{
				UnsureOfAll();
			}
			watchRound = number;
			watchPhase = phase;
		}
	}

	private struct Told
	{
		public int result;
		public string hunt;
		public string vouches;
	}

	private static byte[] keyToday;
	private static byte[] keyNext;
	private static long keyDay = -1L;
	private static double clockMs;
	private static double clockAt = -1.0;
	private static float nextKeys;
	private static bool askingKeys;
	private static string keysFor;
	private static readonly List<Out> outgoing = new List<Out>();
	private static readonly List<PlayerRef> stillIn = new List<PlayerRef>();
	private static string witnessRoom = "";
	private static PlayerRef roundMaster = PlayerRef.None;
	private static PlayerRef roundMe = PlayerRef.None;
	private static readonly Dictionary<string, Dictionary<PlayerRef, string>> heard = new Dictionary<string, Dictionary<PlayerRef, string>>();
	private static readonly List<string> heardOrder = new List<string>();
	private static Claim pending;
	private static string staked = "";
	private static readonly Own own = new Own();
	private static readonly Watcher watcher = new Watcher();
	private static readonly List<KeyValuePair<PlayerRef, byte>> parts = new List<KeyValuePair<PlayerRef, byte>>();
	private static string mineFor;
	private static GillaModeRound followed;
	private static readonly Func<PlayerRef, bool> inRoomNow = InRoomNow;
	private static bool owed;
	private static string publicFor = "";
	private static bool publicIs;
	private static int pendingWon = -1;
	private static object pendingRound;
	private static int pendingNumber;
	private static int pendingAt;
	private static int follows;
	private static string pendingHunt = "";
	private static readonly List<Told> held = new List<Told>();
	private static int lossToTell;
	private static int lossToShow;
	private static int keptToShow;
	private static bool inHunt;

	public static readonly string[] BackSkus = new string[] { "gilla_streak_back_1", "gilla_streak_back_2", "gilla_streak_back_3" };
	// OPEN SOURCE: buy-backs cost coins (GillaPurchases.CoinPrice / the server's COIN_PRICES), not real money.
	public static readonly string[] BackPrices = new string[] { "1,000 COINS", "2,000 COINS", "3,000 COINS" };
	public static Func<long> BackClockMs = HeadsetMs;

	public static event Action ServerChanged;

	public static bool Vouching => keyToday != null;
	public static int VouchesSent { get; private set; }
	public static int VouchesHeard { get; private set; }
	public static int VouchesWaiting => outgoing.Count;
	public static string StakedHunt => staked;
	public static string WaitingClaim => pending != null ? (pending.result == 1 ? "won " : "let go ") + pending.hunt : "";

	public static int Mine
	{
		get
		{
			Read();
			return own.Streak;
		}
	}

	public static bool AtStake => own.AtStake;
	public static string Why => own.Why;
	public static string KeyNow => "Gilla.WinStreak." + MySlot;
	public static string StakeKeyNow => "Gilla.WinStreak.Stake." + MySlot;
	public static string OwedKeyNow => "Gilla.WinStreak.Owed." + MySlot;
	public static int PendingReport => pendingWon;
	public static string LastLossNote { get; private set; }
	public static int Lost { get; private set; }
	public static long BackTillMs { get; private set; }
	public static string BackSku { get; private set; } = "gilla_streak_back_1";
	public static string BackUsd { get; private set; } = "1,000 COINS";
	public static int Buys { get; private set; }
	public static bool ServerSaid { get; private set; }
	public static int Best { get; private set; }
	public static int Gave { get; private set; }
	public static int LastGiven { get; private set; }
	public static bool CanBuyBack => Lost >= 1 && BackClockMs() < BackTillMs;
	public static float BackLeft => CanBuyBack ? (BackTillMs - BackClockMs()) / 1000f : 0f;

	// ---- hunts and vouches ----

	public static bool HuntCounts(byte mode, int players)
	{
		return mode != 1 && players > 4;
	}

	public static string HuntKey(string room, int number)
	{
		return room + "." + number;
	}

	public static string VouchText(char kind, string hunt, string account, long t0, long day)
	{
		return "gws|1|" + kind + "|" + hunt + "|" + (account ?? "").ToUpperInvariant() + "|" + t0 + "|" + day;
	}

	public static string VouchSig(byte[] key, string text)
	{
		using (HMACSHA256 h = new HMACSHA256(key))
		{
			return Base64Url(h.ComputeHash(Encoding.UTF8.GetBytes(text)), 12);
		}
	}

	public static string VouchEntry(string witness, long t0, long day, char kind, string sig)
	{
		return (witness ?? "").ToUpperInvariant() + "~" + t0 + "~" + day + "~" + kind + "~" + sig;
	}

	public static string Base64Url(byte[] bytes, int count)
	{
		count = Math.Min(Math.Max(0, count), bytes.Length);
		return Convert.ToBase64String(bytes, 0, count).TrimEnd('=').Replace('+', '-').Replace('/', '_');
	}

	public static byte[] FromBase64Url(string s)
	{
		if (string.IsNullOrEmpty(s)) return null;
		string t = s.Replace('-', '+').Replace('_', '/');
		switch (t.Length % 4)
		{
			case 1:
				return null;
			case 2:
				t += "==";
				break;
			case 3:
				t += "=";
				break;
		}
		try
		{
			return Convert.FromBase64String(t);
		}
		catch (FormatException) // RECOVERY: unsure — the build's catch type isn't certain (FormatException is what FromBase64String throws)
		{
			return null;
		}
	}

	private static bool Hex(string s)
	{
		for (int i = 0; i < s.Length; i++)
		{
			char c = s[i];
			if (!((c >= '0' && c <= '9') || (c >= 'A' && c <= 'F') || (c >= 'a' && c <= 'f'))) return false;
		}
		return true;
	}

	private static bool UrlLetters(string s)
	{
		for (int i = 0; i < s.Length; i++)
		{
			char c = s[i];
			if (!((c >= '0' && c <= '9') || (c >= 'A' && c <= 'Z') || (c >= 'a' && c <= 'z') || c == '_' || c == '-')) return false;
		}
		return true;
	}

	public static (int, List<string>) ClaimOf(int result, List<string> won, List<string> voided)
	{
		if (result == 1) return (1, won);
		if (won.Count >= 2) return (1, won);
		return (2, voided);
	}

	public static long ClockMs()
	{
		if (GillaModeration.ClockSynced) return GillaModeration.ServerNowMs;
		if (clockAt >= 0.0) return (long)(clockMs + (Time.realtimeSinceStartupAsDouble - clockAt) * 1000.0);
		return 0L;
	}

	// The day's vouching keys from the server. OWNER: no sign-in (kept off on purpose) — only asked when PlayFab
	// is already logged in, in the background; without them this headset just doesn't vouch.
	private static void KeysNow()
	{
		string account = PlayFabSettings.staticPlayer?.PlayFabId ?? "";
		if (account != keysFor)
		{
			keyNext = null;
			keyToday = null;
			keysFor = account;
			keyDay = -1L;
			nextKeys = 0f;
		}
		if (account.Length == 0 || askingKeys || Time.unscaledTime < nextKeys || !PlayFabClientAPI.IsClientLoggedIn()) return;
		askingKeys = true;
		nextKeys = Time.unscaledTime + 60f;
		GillaCloud.FlushBoundsRipple("StreakKeys", new Dictionary<string, object>(), json => KeysCame(account, json), why =>
		{
			askingKeys = false;
			Debug.Log("[GillaWinStreak] no vouching key: " + why + " (no vouches from this headset till there is)");
		});
	}

	// <KeysNow>b__0 in the build.
	private static void KeysCame(string account, string json)
	{
		askingKeys = false;
		KeysReply r;
		try
		{
			r = JsonUtility.FromJson<KeysReply>(json);
		}
		catch (Exception) // RECOVERY: unsure — catch type guessed
		{
			r = null;
		}
		if (account != keysFor) return;
		string why;
		if (r == null)
		{
			why = "no answer";
		}
		else
		{
			byte[] today = FromBase64Url(r.vouchKey);
			byte[] next = FromBase64Url(r.vouchNext);
			if (string.IsNullOrEmpty(r.refused) && r.vouchDay >= 1 && today != null && today.Length == 32 && next != null && next.Length == 32)
			{
				byte[] old = keyToday;
				keyToday = today;
				keyNext = next;
				keyDay = r.vouchDay;
				if (r.now >= 1)
				{
					clockMs = r.now;
					clockAt = Time.realtimeSinceStartupAsDouble;
				}
				nextKeys = Time.unscaledTime + 10800f;
				if (old == null)
				{
					Debug.Log("[GillaWinStreak] vouching key for day " + keyDay + ": this headset vouches for others' wins from now");
				}
				return;
			}
			why = r.refused ?? "a broken answer";
		}
		Debug.Log("[GillaWinStreak] no vouching key: " + why + " (no vouches from this headset till there is)");
	}

	private static byte[] KeyFor(long day)
	{
		if (keyDay == day) return keyToday;
		if (keyDay + 1 == day) return keyNext;
		return null;
	}

	private static void Witnessed(object round, PlayerRef me, string room, float now)
	{
		if (!Vouching || room.Length == 0) return;
		if (me == PlayerRef.None) me = roundMe;
		if (watcher.EndedNow && watcher.EventCount >= 5)
		{
			for (int i = 0; i < watcher.WonNow.Count; i++)
			{
				PlayerRef p = watcher.WonNow[i];
				if (p == me) continue;
				outgoing.Add(new Out { to = p, number = watcher.EventNumber, kind = 'w', t0 = watcher.EventT0, due = now, until = now + 11f, round = round });
			}
		}
		if (watcher.CutNow && watcher.EventCount >= 5)
		{
			float due = watcher.CutToNone ? now + 10f : now;
			float until = due + 5f;
			for (int i = 0; i < watcher.StillInNow.Count; i++)
			{
				PlayerRef p = watcher.StillInNow[i];
				if (p == me || p == roundMaster) continue;
				outgoing.Add(new Out { to = p, number = watcher.EventNumber, kind = 'v', t0 = watcher.EventT0, due = due, until = until, round = watcher.CutRound });
			}
		}
		if (outgoing.Count > 0) witnessRoom = room;
	}

	// The room's master broke the round: vouch the hunt void for everyone still in it; how long to stay away.
	public static float Broken(GillaModeRound r)
	{
		if (r == null || r.Runner == null || !Vouching || followed != r) return 0f;
		string room = NetworkBootstrap.Instance != null ? (NetworkBootstrap.Instance.RoomName ?? "") : "";
		if (room.Length == 0 || !PublicRoom(room)) return 0f;
		float now = Time.unscaledTime;
		stillIn.Clear();
		if (watcher.HuntCount >= 5) watcher.StillInHunt(stillIn);
		PlayerRef me = r.Runner.LocalPlayer;
		PlayerRef master = GillaRoomMaster.Master(r.Runner);
		for (int i = 0; i < stillIn.Count; i++)
		{
			PlayerRef p = stillIn[i];
			if (p == me || p == master || p == roundMaster) continue;
			outgoing.Add(new Out { to = p, number = watcher.HuntNumber, kind = 'v', t0 = watcher.HuntT0, due = now + 2f, until = now + 3f, round = null });
		}
		if (outgoing.Count >= 1) witnessRoom = room;
		SendVouches(r, r, room, now);
		return own.AtStake && staked.Length >= 1 && own.StakeRoom == room ? 2f : 0f;
	}

	private static void SendVouches(GillaModeRound r, object round, string room, float now)
	{
		if (outgoing.Count == 0) return;
		if (room != witnessRoom || !Vouching)
		{
			outgoing.Clear();
			return;
		}
		for (int i = outgoing.Count - 1; i >= 0; i--)
		{
			Out o = outgoing[i];
			if (o.until < now)
			{
				outgoing.RemoveAt(i);
				continue;
			}
			int verdict;
			if (o.kind == 'v')
			{
				if (round != null && o.round != null)
				{
					if (o.round == round)
					{
						// the round came back: nothing to vouch void
						outgoing.RemoveAt(i);
						continue;
					}
					verdict = 1;
				}
				else
				{
					if (o.due > now) continue;
					verdict = 1;
				}
			}
			else
			{
				if (o.due > now) continue;
				if (o.kind == 'w')
				{
					verdict = VerdictOf(o);
					if (verdict == 0) continue;
				}
				else
				{
					verdict = 1;
				}
			}
			outgoing.RemoveAt(i);
			if (verdict >= 0) Send(o, room);
			else Debug.Log(string.Format("[GillaWinStreak] no vouch for player {0}'s win of hunt {1}: this headset's round checks have it in doubt", o.to.PlayerId, o.number));
		}
	}

	// OPEN SOURCE: the build asked its round checker (GillaRoundCheck) whether the round looked fair; that
	// checker is gone, so every witnessed round counts.
	private static int VerdictOf(Out o)
	{
		return 1;
	}

	private static void Send(Out o, string room)
	{
		long ms = ClockMs();
		long day = ms > 0 ? ms / 86400000L : keyDay;
		byte[] key = KeyFor(day);
		if (key == null)
		{
			day = keyDay;
			key = keyToday;
		}
		string hunt = HuntKey(room, o.number);
		if (key == null) return;
		NetworkApe local = NetworkApe.Local;
		NetworkApe ape = NetworkApe.Find(o.to);
		string account = ape != null ? ape.AccountId : "";
		string witness = PlayFabSettings.staticPlayer != null ? (PlayFabSettings.staticPlayer.PlayFabId ?? "").ToUpperInvariant() : "";
		// RECOVERY: unsure — the build checks the local ape's object and runner here; the exact runner test is a guess.
		if (local == null || local.Object == null || local.Object.Runner == null || !local.Object.Runner.IsRunning) return;
		if (string.IsNullOrEmpty(account) || witness.Length == 0) return;
		string sig = VouchSig(key, VouchText(o.kind, hunt, account, o.t0, day));
		local.RPC_Vouch(o.to, o.number, (byte)o.kind, o.t0, (int)day, witness, sig);
		VouchesSent++;
	}

	// Another headset's vouch for your hunt (NetworkApe.RPC_Vouch).
	public static void Vouched(PlayerRef from, int number, char kind, long t0, int day, string witness, string sig)
	{
		if (kind != 'v' && kind != 'w') return;
		if (number < 1 || t0 < 0 || day < 0) return;
		if (string.IsNullOrEmpty(witness) || string.IsNullOrEmpty(sig)) return;
		if (witness.Length < 8 || witness.Length > 16 || !Hex(witness)) return;
		if (sig.Length != 16 || !UrlLetters(sig)) return;
		string room = NetworkBootstrap.Instance != null ? (NetworkBootstrap.Instance.RoomName ?? "") : "";
		NetworkApe ape = NetworkApe.Find(from);
		if (ape == null || !string.Equals(ape.AccountId, witness, StringComparison.OrdinalIgnoreCase)) return;
		if (room.Length == 0) return;
		Keep(kind, HuntKey(room, number), from, VouchEntry(witness, t0, day, kind, sig));
	}

	private static void Keep(char kind, string hunt, PlayerRef from, string entry)
	{
		string key = kind + "|" + hunt;
		if (!heard.TryGetValue(key, out Dictionary<PlayerRef, string> d))
		{
			d = new Dictionary<PlayerRef, string>();
			heard[key] = d;
			heardOrder.Add(key);
			while (heardOrder.Count > 8)
			{
				heard.Remove(heardOrder[0]);
				heardOrder.RemoveAt(0);
			}
		}
		if (d.Count >= 24 && !d.ContainsKey(from)) return;
		d[from] = entry;
		VouchesHeard++;
	}

	private static List<string> HeardFor(char kind, string hunt)
	{
		if (heard.TryGetValue(kind + "|" + hunt, out Dictionary<PlayerRef, string> d)) return new List<string>(d.Values);
		return new List<string>();
	}

	public static int HeardCount(char kind, string hunt)
	{
		return heard.TryGetValue(kind + "|" + hunt, out Dictionary<PlayerRef, string> d) ? d.Count : 0;
	}

	private static void Staked(string room)
	{
		FlushClaim();
		staked = HuntKey(room, own.StakeNumber);
		if (ServerSaid) GillaCloud.LerpTimer(staked);
	}

	private static void ClaimWin(string hunt, int expect, float now)
	{
		FlushClaim();
		pending = new Claim { hunt = hunt, result = 1, due = now + 12f, expect = Math.Max(0, expect) };
	}

	private static void LetGone(float now)
	{
		string hunt = HuntKey(own.LastLetGoRoom, own.LastLetGoNumber);
		if (hunt != staked) return;
		FlushClaim();
		pending = new Claim { hunt = hunt, result = 2, due = now + 5f, expect = int.MaxValue };
	}

	private static void Claims(float now)
	{
		if (pending == null) return;
		if (pending.due <= now || (pending.result == 1 && HeardCount('w', pending.hunt) >= pending.expect)) ClaimNow();
	}

	private static void FlushClaim()
	{
		if (pending != null) ClaimNow();
	}

	private static void ClaimNow()
	{
		Claim c = pending;
		pending = null;
		(int res, List<string> list) = ClaimOf(c.result, HeardFor('w', c.hunt), HeardFor('v', c.hunt));
		if (list.Count >= 25) list.RemoveRange(24, list.Count - 24);
		Debug.Log(string.Format("[GillaWinStreak] hunt {0} told the server: {1}, with {2} vouch{3}", c.hunt, res == 1 ? "won" : "void", list.Count, list.Count == 1 ? "" : "es"));
		if (staked == c.hunt) staked = "";
		Report(res, c.hunt, string.Join(",", list));
	}

	private static int OthersOf(List<KeyValuePair<PlayerRef, byte>> players, PlayerRef me, Func<PlayerRef, bool> inRoom)
	{
		int n = 0;
		for (int i = 0; i < players.Count; i++)
		{
			PlayerRef p = players[i].Key;
			if (p != me && (inRoom == null || inRoom(p))) n++;
		}
		return n;
	}

	private static void FreshVouches()
	{
		keyNext = null;
		keyToday = null;
		keysFor = null;
		keyDay = -1L;
		clockAt = -1.0;
		nextKeys = 0f;
		askingKeys = false;
		outgoing.Clear();
		stillIn.Clear();
		witnessRoom = "";
		roundMe = PlayerRef.None;
		roundMaster = PlayerRef.None;
		heard.Clear();
		heardOrder.Clear();
		pending = null;
		staked = "";
		VouchesHeard = 0;
		VouchesSent = 0;
	}

	// part: 1 a gilla, 2 out, 3 a monster. winner: 1 the monsters, 2 the gillas.
	public static bool Won(byte start, byte end, byte winner)
	{
		if (start == 1) return end == 1 && winner == 2;
		if (start == 3) return end == 3 && winner == 1;
		return false;
	}

	public static bool LostAlready(byte start, byte now)
	{
		if (start == 1) return now != 1;
		if (start == 3) return now == 2;
		return false;
	}

	public static byte StartFrom(byte mode, byte now, bool first)
	{
		if (now == 1 || now == 2) return now;
		if (now == 3) return (byte)(mode != 1 || first ? 3 : 0);
		return 0;
	}

	public static bool NoOneOutYet(List<KeyValuePair<PlayerRef, byte>> players, int startMonsters)
	{
		int monsters = 0;
		for (int i = 0; i < players.Count; i++)
		{
			byte v = players[i].Value;
			if (v == 2) return false;
			if (v == 3) monsters++;
		}
		return monsters == startMonsters;
	}

	private static bool InRoomNow(PlayerRef p)
	{
		return followed != null && followed.Runner != null && System.Linq.Enumerable.Contains(followed.Runner.ActivePlayers, p);
	}

	// The streak shown over another player's name: their claim, as far as this headset saw it.
	public static int ShownFor(PlayerRef p, int claim, int bought = -1)
	{
		return watcher.Of(p).Shown(claim, bought);
	}

	// ---- saving ----

	// OPEN SOURCE: the build keyed the saved streak by the Meta account (GillaAge.Account); with no Meta sign-in
	// it is always the one local slot.
	private static string MySlot => "none";

	private static void Read()
	{
		string slot = MySlot;
		if (slot == mineFor) return;
		if (mineFor != null && own.Left(false))
		{
			Save();
			Debug.Log("[GillaWinStreak] " + own.Why + " (another account signed in)");
		}
		mineFor = slot;
		owed = PlayerPrefs.GetInt("Gilla.WinStreak.Owed." + slot, 0) != 0;
		int saved = PlayerPrefs.GetInt("Gilla.WinStreak." + slot, 0);
		if (!own.Load(saved, PlayerPrefs.GetInt("Gilla.WinStreak.Stake." + slot, 0) != 0)) return;
		if (saved > 0)
		{
			PlayerPrefs.SetInt("Gilla.WinStreak.Owed." + slot, 1);
			owed = true;
		}
		Save();
		Debug.Log("[GillaWinStreak] " + own.Why);
		OweLoss();
	}

	private static bool OweLoss()
	{
		if (!ServerSaid || !owed || mineFor == null) return false;
		owed = false;
		PlayerPrefs.DeleteKey("Gilla.WinStreak.Owed." + mineFor);
		PlayerPrefs.Save();
		Tell(0, "", "");
		Debug.Log("[GillaWinStreak] the hunt at stake when the game last stopped, told the server: lost");
		return true;
	}

	private static void Save()
	{
		if (mineFor == null) return;
		PlayerPrefs.SetInt("Gilla.WinStreak." + mineFor, own.Streak);
		PlayerPrefs.SetInt("Gilla.WinStreak.Stake." + mineFor, own.AtStake ? 1 : 0);
		PlayerPrefs.Save();
	}

	// ---- each frame (GillaMapVote) ----

	public static void Follow(GillaModeRound round)
	{
		GillaModeRound r = round != null ? round : null;
		follows++;
		if (pendingWon >= 0 && follows != pendingAt) SendPending();
		OweLoss();
		followed = r;
		parts.Clear();
		if (r != null)
		{
			foreach (KeyValuePair<PlayerRef, byte> kv in r.Players) parts.Add(new KeyValuePair<PlayerRef, byte>(kv.Key, kv.Value));
		}
		string room = NetworkBootstrap.Instance != null ? (NetworkBootstrap.Instance.RoomName ?? "") : "";
		bool pub = PublicRoom(room);
		if (pub) KeysNow();
		if (r == null)
		{
			Feed(null, 0, 255, 0, PlayerRef.None, 0, parts, 0, PlayerRef.None, room, inRoomNow, Time.unscaledTime, pub, ClockMs(), null);
		}
		else
		{
			PlayerRef me = r.Runner != null ? r.Runner.LocalPlayer : PlayerRef.None;
			Feed(r, r.Round, r.Phase, r.Mode, r.Monster, r.StartMonsters, parts, r.Winner, me, room, inRoomNow, Time.unscaledTime, pub, ClockMs(), GillaRoomMaster.Master(r.Runner));
		}
		TellLoss();
	}

	public static void Feed(object round, int number, byte phase, byte mode, PlayerRef first, int startMonsters, List<KeyValuePair<PlayerRef, byte>> players, byte winner, PlayerRef me, string room, Func<PlayerRef, bool> inRoom, float now, bool publicRoom = true, long clockMs = 0L, PlayerRef? master = null)
	{
		if (publicRoom) watcher.Step(round, number, phase, mode, first, startMonsters, players, winner, inRoom, clockMs);
		else watcher.Clear();
		Read();
		if (room == null) room = "";
		bool inIt = false;
		byte part = 0;
		if (round != null && me != PlayerRef.None)
		{
			for (int i = 0; i < players.Count; i++)
			{
				if (players[i].Key == me)
				{
					part = players[i].Value;
					inIt = true;
					break;
				}
			}
		}
		inHunt = phase == 1 && inIt;
		bool known = true;
		if (mode == 1 && part == 3 && me != first) known = NoOneOutYet(players, startMonsters);
		int prevSettles = own.Settles;
		int prevStreak = own.Streak;
		int prevStakes = own.Stakes;
		int prevLetGos = own.LetGos;
		bool roomAvoided = room.Length >= 1 && GillaModeration.PoseReach(room);
		bool stakeAvoided = own.AtStake && GillaModeration.PoseReach(own.StakeRoom);
		if (own.Step(round, number, phase, inIt, part, known, winner, room, roomAvoided, stakeAvoided, now, publicRoom, players.Count > 4, mode == 1)) Changed(prevStreak);
		if (publicRoom) Witnessed(round, me, room, now);
		if (master.HasValue && master.Value != PlayerRef.None) roundMaster = master.Value;
		if (round != null && me != PlayerRef.None) roundMe = me;
		SendVouches(round as GillaModeRound, round, room, now);
		if (own.Stakes != prevStakes) Staked(own.StakeRoom);
		if (own.Settles != prevSettles) Settled(now, OthersOf(players, me, inRoom));
		if (own.LetGos != prevLetGos) LetGone(now);
		Claims(now);
	}

	// Left BE THE MONSTER.
	public static void Left()
	{
		FlushClaim();
		int was = own.Streak;
		int prevSettles = own.Settles;
		int prevLetGos = own.LetGos;
		if (own.Left(own.AtStake && GillaModeration.PoseReach(own.StakeRoom))) Changed(was);
		if (own.Settles != prevSettles) Settled(Time.unscaledTime, 0);
		if (own.LetGos != prevLetGos) LetGone(Time.unscaledTime);
		FlushClaim();
		SendPending();
		outgoing.Clear();
		inHunt = false;
	}

	public static bool PublicRoom(string room)
	{
		if (room == null) room = "";
		if (room != publicFor)
		{
			publicFor = room;
			publicIs = room.Length >= 1 && NetworkBootstrap.IsGamesPublicRoom(room);
		}
		return publicIs;
	}

	private static void Settled(float now, int others)
	{
		SendPending();
		string hunt = HuntKey(own.LastRoom, own.LastNumber);
		if (own.LastResult == 1)
		{
			ClaimWin(hunt, others, now);
			return;
		}
		if (staked == hunt) staked = "";
		if (own.LastBefore >= 1)
		{
			pendingWon = 0;
			pendingRound = own.LastRound;
			pendingNumber = own.LastNumber;
			pendingHunt = hunt;
			pendingAt = follows;
			if (own.LastBefore >= 3) lossToTell = own.LastBefore;
		}
	}

	// A lost hunt the map vote may tell with its own report (-1 none).
	public static int TakeReport(object round, int number, out string hunt)
	{
		hunt = "";
		if (pendingWon < 0 || pendingRound != round || pendingNumber != number || !ServerSaid || held.Count > 0) return -1;
		hunt = pendingHunt;
		int r = pendingWon;
		pendingRound = null;
		pendingWon = -1;
		pendingHunt = "";
		return r;
	}

	public static int TakeReport(object round, int number)
	{
		return TakeReport(round, number, out string _);
	}

	// ---- the server ----

	// OWNER: no sign-in (kept off on purpose) — GillaCloud sends it only once PlayFab's logged in; never blocks.
	private static void Tell(int result, string hunt, string vouches)
	{
		GillaCloud.StampEcho(result, hunt, vouches);
	}

	private static void Report(int result, string hunt, string vouches)
	{
		if (!ServerSaid || held.Count > 0)
		{
			// held till the server's first word (FromServer)
			if (held.Count > 63) return;
			held.Add(new Told { result = result, hunt = hunt, vouches = vouches });
			return;
		}
		Tell(result, hunt, vouches);
	}

	private static void SendPending()
	{
		if (pendingWon < 0) return;
		Report(pendingWon, pendingHunt, "");
		pendingRound = null;
		pendingWon = -1;
		pendingHunt = "";
	}

	public static (string, string) LossNote(int lost, int older, string price)
	{
		string top = "YOUR STREAK OF " + lost.ToString() + " ENDED";
		string bottom = older > 0 ? "YOUR " + older.ToString() + " CAN STILL BE BOUGHT BACK FOR " + price : "BUY IT BACK FOR " + price;
		return (top, bottom + " AT THE RECOVER STREAK STAND");
	}

	private static void TellLoss()
	{
		if (lossToShow < 1 || inHunt) return;
		if (GillaHud.Instance == null) return;
		int lost = lossToShow;
		int older = keptToShow;
		string price = GillaPurchases.MergeStage(BackSku) ?? BackUsd;
		(string top, string bottom) = LossNote(lost, older, price);
		lossToShow = 0;
		keptToShow = 0;
		LastLossNote = top + " / " + bottom;
		if (GillaHud.Instance != null) GillaHud.Instance.Note(top, bottom, 6f);
	}

	// The server gave a lost streak back (a RECOVER STREAK buy).
	public static void BoughtBack(int back)
	{
		Gave++;
		LastGiven = back;
		lossToShow = 0;
		keptToShow = 0;
		Debug.Log("[GillaWinStreak] a lost streak of " + back.ToString() + " bought back");
		if (GillaHud.Instance != null)
		{
			GillaHud.Instance.Gift("STREAK BOUGHT BACK", "+" + back.ToString() + " ON YOUR WIN STREAK");
		}
		ServerChanged?.Invoke();
	}

	public static bool IsBackSku(string sku)
	{
		return Array.IndexOf(BackSkus, sku) >= 0;
	}

	public static string BackPriceOf(string sku)
	{
		int i = Array.IndexOf(BackSkus, sku);
		return i < 0 ? null : BackPrices[i];
	}

	// Which back sku a buyer's on: dearer every 3 buys.
	public static int TierOf(int buys)
	{
		return Math.Min(BackSkus.Length - 1, Math.Max(0, buys) / 3);
	}

	private static long HeadsetMs()
	{
		return DateTimeOffset.UtcNow.ToUnixTimeMilliseconds();
	}

	// The server's word on your streak (GillaCloud's AdoptStreak answer).
	public static void FromServer(int streak, int best, int lost, long backLeftMs, string sku, string usd, int buys)
	{
		Read();
		bool changed = !ServerSaid || Lost != lost || Buys != buys || sku != BackSku;
		ServerSaid = true;
		bool busy = OweLoss() || held.Count > 0;
		foreach (Told t in held) Tell(t.result, t.hunt, t.vouches);
		held.Clear();
		bool waiting = pendingWon >= 0 || pending != null;
		Lost = Math.Max(0, lost);
		BackTillMs = BackClockMs() + Math.Max(0L, backLeftMs);
		if (IsBackSku(sku)) BackSku = sku;
		if (!string.IsNullOrEmpty(usd)) BackUsd = usd;
		Buys = Math.Max(0, buys);
		if (Best < best)
		{
			Best = best;
			changed = true;
		}
		busy = busy || waiting;
		if (lossToTell >= 1 && !busy)
		{
			if (Lost >= 1)
			{
				float left = BackLeft;
				lossToShow = left < 43080f ? lossToTell : Lost;
				keptToShow = left < 43080f ? Lost : 0;
			}
			lossToTell = 0;
		}
		bool adopted = false;
		if (streak >= 0 && !busy && own.Streak != streak)
		{
			int was = own.Streak;
			own.Adopt(streak);
			Changed(was);
			adopted = true;
		}
		if (adopted || changed) ServerChanged?.Invoke();
		TellLoss();
	}

	private static void Changed(int was)
	{
		Save();
		Debug.Log(string.Format("[GillaWinStreak] {0} (win streak {1} -> {2})", own.Why, was, own.Streak));
	}

	public static void StartAgainForTest()
	{
		Fresh();
	}

	[RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
	private static void Fresh()
	{
		own.Load(0, false);
		watcher.Clear();
		parts.Clear();
		mineFor = null;
		followed = null;
		pendingRound = null;
		pendingWon = -1;
		pendingHunt = "";
		follows = 0;
		pendingNumber = 0;
		pendingAt = 0;
		held.Clear();
		FreshVouches();
		keptToShow = 0;
		lossToTell = 0;
		lossToShow = 0;
		LastLossNote = null;
		owed = false;
		publicFor = "";
		publicIs = false;
		inHunt = false;
		LastGiven = 0;
		Gave = 0;
		Best = 0;
		Buys = 0;
		Lost = 0;
		BackTillMs = 0L;
		BackClockMs = HeadsetMs;
		BackSku = BackSkus[0];
		BackUsd = BackPrices[0];
		ServerSaid = false;
	}
}
