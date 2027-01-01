// ORIGINAL PROJECT ATTRIBUTION
// Project made by Tdiz (https://github.com/Tdiz-1). This notice must not be removed.
// Please preserve the original developer credits and attribution.
// This project contains substantial restoration, development,
// optimization, and implementation work by the credited developer.
// Future modifications and contributions should retain existing
// attribution and acknowledge the original work.

// RECOVERED: rebuilt from the decompiled build (IL2CPP ISIL + ARM64 of GillaPvpGoals), not the original source.
// The PvP round's goal lines on your HUD (GillaHud.Goal): what to do as the fight starts, the time left
// every 30 s, the hot barrel's tags and blasts, when you're out, and who won.
using Fusion;
using UnityEngine;

public static class GillaPvpGoals
{
	// The round the lines are for, and its number.
	private static GillaPvpRound of;

	private static int number = -1;

	// The hot barrel's turn and blast count last seen.
	private static int turn;

	private static int blown;

	// The last 30 s step of the time left that was shown.
	private static int bucket;

	// You were in the fight as it started (only then are the lines shown).
	private static bool following;

	private static bool isOut;

	private static bool over;

	// "TAG SOMEONE NOW" shown for this hold.
	private static bool hurried;

	// Who held the hot barrel last time.
	private static PlayerRef holder;

	// When you got the hot barrel, when you went out (Time.unscaledTime).
	private static float gotAt;

	private static float outAt;

	// RECOVERY: the build rounds a fixed 2.0000000002 here (a fight length over 60, folded by the compiler).
	private const int KnockMinutes = 2;

	[RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
	private static void Forget()
	{
		of = null;
		number = -1;
		following = false;
	}

	public static void Tick(GillaPvpVote vote, GillaPvpRound round)
	{
		GillaHud hud = GillaHud.Instance;
		if (hud == null)
		{
			return;
		}
		if (round == null || round.Phase == 0 || round.Phase == 3)
		{
			if (following)
			{
				hud.EndGoals();
			}
			following = false;
			if (round == null)
			{
				return;
			}
			of = null;
			number = -1;
			return;
		}
		if (round != of || round.Round != number)
		{
			of = round;
			number = round.Round;
			following = vote.InFight;
			if (following)
			{
				Begin(hud, round);
			}
		}
		if (!following)
		{
			return;
		}
		PlayerRef me = round.Runner.LocalPlayer;
		if (!isOut && round.IsOut(me))
		{
			Out(hud, round, me);
		}
		if (round.Phase == 2)
		{
			if (!over)
			{
				Over(hud, round, me);
			}
			return;
		}
		if (isOut)
		{
			return;
		}
		if (round.Mode == 2)
		{
			Hot(hud, round, me);
			return;
		}
		TimeLeft(hud, round, me);
	}

	private static void Begin(GillaHud hud, GillaPvpRound round)
	{
		turn = 0;
		blown = 0;
		isOut = false;
		over = false;
		hurried = false;
		holder = PlayerRef.None;
		gotAt = -100f;
		outAt = -100f;
		bucket = Bucket(round);
		string title = GillaPvpVote.ModeTitle(round.Mode);
		if (round.Mode == 2)
		{
			hud.Goal(title, "DON'T HAVE IT\nWHEN IT BLOWS UP", GillaHud.Side.Runner, 5f, false);
			return;
		}
		string bottom = round.Mode == 1
			? string.Format("MOST KNOCK-OFFS\nIN {0} MINUTES WINS", KnockMinutes)
			: "KNOCK EVERYONE OFF.\nBE THE LAST ONE LEFT";
		hud.Goal(title, bottom, GillaHud.Side.Runner, 5f, false);
		hud.Goal("GRAB A BARREL", "THROW IT AT SOMEONE\nTO BLOW THEM OFF", GillaHud.Side.Runner, 5f, true);
	}

	// HOT BARREL: who has it, tags and blasts.
	private static void Hot(GillaHud hud, GillaPvpRound round, PlayerRef me)
	{
		if (round.BlownTurn > blown)
		{
			blown = round.BlownTurn;
			holder = PlayerRef.None;
			if (round.LastBlown != PlayerRef.None && round.LastBlown != me)
			{
				int left = round.Standing().Count;
				hud.Goal(left.ToString() + " LEFT", Name(round.LastBlown) + " BLEW UP.\nANOTHER ONE'S COMING", GillaHud.Side.Plain, 3f, false);
			}
		}
		PlayerRef has = round.FuseBurning ? round.HotHolder : PlayerRef.None;
		if (has == PlayerRef.None)
		{
			return;
		}
		int now = round.HotTurn;
		int was = turn;
		turn = now;
		if (has == me)
		{
			if (now == was && holder == me)
			{
				if (!hurried && round.FuseLeft < 10f && Time.unscaledTime - gotAt > 4f)
				{
					hurried = true;
					hud.Goal("TAG SOMEONE NOW", "IT'S ABOUT TO BLOW", GillaHud.Side.Danger, 3f, false);
				}
			}
			else
			{
				gotAt = Time.unscaledTime;
				hurried = false;
				hud.Goal("YOU HAVE THE BARREL", "TAG SOMEONE BEFORE\nTHE FUSE RUNS OUT", GillaHud.Side.Danger, 4f, false);
			}
		}
		else if (now == was)
		{
			if (holder == me)
			{
				hud.Goal("PASSED IT ON", "NOW RUN. DON'T\nGET TAGGED BACK", GillaHud.Side.Runner, 4f, false);
			}
		}
		else
		{
			hud.Goal("RUN!", Name(has) + " HAS IT.\nDON'T GET TAGGED", GillaHud.Side.Runner, 4f, false);
		}
		holder = has;
	}

	// The fight's time left in 30 s steps (rounded up).
	private static int Bucket(GillaPvpRound round)
	{
		return Mathf.CeilToInt(Mathf.Max(round.FightEnds - round.Now, 0f) / 30f);
	}

	private static void TimeLeft(GillaHud hud, GillaPvpRound round, PlayerRef me)
	{
		int b = Bucket(round);
		if (b >= 1 && b < bucket)
		{
			int seconds = b * 30;
			string top = string.Format("{0}:{1:00} LEFT", seconds / 60, seconds % 60);
			string bottom = round.Mode == 1
				? string.Format("YOUR KNOCK-OFFS: {0}\nTHE MOST WINS", round.KnocksOf(me))
				: string.Format("{0} STILL STANDING.\nKNOCK THEM ALL OFF", round.Standing().Count);
			hud.Goal(top, bottom, b == 1 ? GillaHud.Side.Danger : GillaHud.Side.Plain, 3f, false);
		}
		bucket = b;
	}

	private static void Out(GillaHud hud, GillaPvpRound round, PlayerRef me)
	{
		isOut = true;
		outAt = Time.unscaledTime;
		string bottom;
		if (round.Mode == 2 && round.LastBlown == me)
		{
			bottom = "YOU HAD THE BARREL\nWHEN IT BLEW UP";
		}
		else
		{
			bottom = round.JustYou ? "YOU FELL OFF" : "WATCH THE REST ON\nTHE SPECTATOR CAM";
		}
		hud.Goal("YOU'RE OUT", bottom, GillaHud.Side.Danger, 4f, false);
	}

	private static void Over(GillaHud hud, GillaPvpRound round, PlayerRef me)
	{
		over = true;
		float sinceOut = Time.unscaledTime - outAt;
		// just out: after the "YOU'RE OUT" line
		bool then = sinceOut < 4f;
		PlayerRef winner = round.Winner;
		if (winner == me)
		{
			string bottom;
			if (round.Mode == 1)
			{
				bottom = "MOST KNOCK-OFFS: " + round.KnocksOf(me).ToString();
			}
			else
			{
				bottom = round.Mode == 2 ? "THE LAST ONE LEFT" : "THE LAST ONE STANDING";
			}
			hud.Goal("YOU WIN!", bottom, GillaHud.Side.Won, 5f, then);
			return;
		}
		if (winner == PlayerRef.None)
		{
			string top;
			if (round.JustYou)
			{
				top = "ROUND OVER";
			}
			else
			{
				top = round.Mode == 1 ? "IT'S A TIE" : "NOBODY WINS";
			}
			hud.Goal(top, "BACK TO THE LOBBY\nFOR THE NEXT VOTE", GillaHud.Side.Plain, 4f, then);
			return;
		}
		hud.Goal(Name(winner) + " WINS", "BACK TO THE LOBBY\nFOR THE NEXT VOTE", GillaHud.Side.Plain, 4f, then);
	}

	// A player's name, cut to 12 letters.
	private static string Name(PlayerRef who)
	{
		string name = GillaPvpVote.NameOf(who);
		return name.Length < 13 ? name : name.Substring(0, 12);
	}
}
