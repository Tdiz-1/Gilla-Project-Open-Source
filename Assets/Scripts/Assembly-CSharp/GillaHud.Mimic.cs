// ORIGINAL PROJECT ATTRIBUTION
// Please preserve the original developer credits and attribution.
// This project contains substantial restoration, development,
// optimization, and implementation work by the credited developer.
// Future modifications and contributions should retain existing
// attribution and acknowledge the original work.

// The build's HUD also: said what it put up (Said), a quest's claim (its coins and XP in one card),
// alerts that stay up longer, MIMIC's lines for the mimic (who you are, the button to show yourself /
// hide again, a reminder while you're hidden) and letting go of the hunt's lines once you're out of it.
// The small line wraps (two lines, then four smaller) instead of running off the card.
using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using Fusion;

public partial class GillaHud
{
	// s between MIMIC reminders while you're hidden.
	private const float MimicEvery = 45f;
	private const float AlertLasts = 4f;

	// Whether the HUD is following a hunt's (or race's) clock.
	private bool following;
	// MIMIC: the round you were told you're the mimic in, the next reminder, and whether you'd shown yourself.
	private int mimicRound;
	private float mimicNext;
	private bool mimicWasMonster;
	// The frame OnGained queued its card (a quest claimed that frame says it all in one).
	private int gainedFrame = -1;

	// What the HUD puts up (its big line, its small one), as it comes up.
	public event Action<string, string> Said;

	// MIMIC, hidden as an ape: how to show yourself.
	public static string MimicBottom
	{
		get { return GillaMapVote.MimicButtonName + " TO SHOW YOURSELF"; }
	}

	// MIMIC, shown: how to hide again.
	public static string MimicBack
	{
		get { return GillaMapVote.MimicButtonName + " TO HIDE AS AN APE AGAIN"; }
	}

	// A quest claimed at the board: its coins and XP (and a level, if it made one), one card.
	public void QuestClaimed(int coins, int xp, int levelsUp)
	{
		if (gainedFrame == Time.frameCount) DropLast();
		string top = levelsUp > 0 ? "LEVEL " + GillaLevel.Level.ToString() + "!" : "QUEST CLAIMED";
		string bottom = "";
		if (coins > 0) bottom = "+" + coins.ToString("N0") + " COINS";
		if (xp > 0) bottom += (bottom.Length > 0 ? "  " : "") + "+" + xp.ToString("N0") + " XP";
		Show(top, bottom, levelsUp > 0 ? Lime : Gold, Gold, false, ShowFor);
	}

	// Something that has to be seen: red, ahead of what's waiting, up for `lasts` s.
	public void Alert(string top, string bottom, float lasts)
	{
		if (lasts <= 0f) lasts = AlertLasts;
		Show(top, bottom, Red, Milk, false, lasts);
		// to the front: it goes up next, and what's up now makes way
		if (waiting.Count > 1)
		{
			List<Message> all = waiting.ToList();
			Message alert = all[all.Count - 1];
			all.RemoveAt(all.Count - 1);
			all.Insert(0, alert);
			waiting.Clear();
			foreach (Message m in all) waiting.Enqueue(m);
		}
		EndCurrentSoon();
	}

	// Out of the hunt: its waiting lines go, and one that's up fades now.
	private void LetGoOfHunt()
	{
		if (waiting.Any(m => m.hunt))
		{
			List<Message> keep = waiting.Where(m => !m.hunt).ToList();
			waiting.Clear();
			foreach (Message m in keep) waiting.Enqueue(m);
		}
		if (current != null && current.hunt) EndCurrentSoon();
		mimicRound = 0;
	}

	// MIMIC: you're the mimic (a hunter going about as an ape). Told once a round (before the clock's
	// own line), told again on showing yourself / hiding, and reminded while you stay hidden.
	private void Mimic(GillaModeRound round)
	{
		if (round == null || round.Runner == null) return;
		PlayerRef me = round.Runner.LocalPlayer;
		if (!round.Disguised(me)) return;
		float now = Time.unscaledTime;
		bool monster = MonsterPlayer.IsMonster;
		if (mimicRound != round.Round)
		{
			mimicRound = round.Round;
			mimicWasMonster = monster;
			mimicNext = now + MimicEvery;
			Show("YOU ARE THE MIMIC", monster ? MimicBack : MimicBottom, Red, Grey, true, ShowFor + 1f);
			// the clock's own first line is this one
			float left = Mathf.Max(0f, round.HuntEnds - round.Now);
			hunt.key = round.Round;
			hunt.bucket = (int)Math.Floor(left / Every);
			hunt.on = true;
			return;
		}
		if (monster != mimicWasMonster)
		{
			mimicWasMonster = monster;
			mimicNext = now + MimicEvery;
			if (monster) Show("YOU SHOWED YOURSELF", MimicBack, Red, Grey, true, ShowFor);
			else Show("HIDDEN AS AN APE", MimicBottom, Blue, Grey, true, ShowFor);
			return;
		}
		if (!monster && now >= mimicNext)
		{
			mimicNext = now + MimicEvery;
			Show("YOU ARE THE MIMIC", MimicBottom, Red, Grey, true, ShowFor);
		}
	}

	// s broken into at most `most` lines no wider than `wide` px at `scale` (at spaces; a word too
	// long for a line is cut); cut: it didn't all fit.
	private string[] Wrap(string s, int wide, int most, int scale, out bool cut)
	{
		cut = false;
		List<string> lines = new List<string>();
		if (string.IsNullOrEmpty(s)) return lines.ToArray();
		if (most < 1) most = 1;
		string[] words = s.Split(' ');
		string line = "";
		for (int i = 0; i < words.Length; i++)
		{
			string word = words[i];
			if (word.Length == 0) continue;
			string tried = line.Length == 0 ? word : line + " " + word;
			if (Measure(text, tried, scale) <= wide)
			{
				line = tried;
				continue;
			}
			if (line.Length > 0)
			{
				lines.Add(line);
				line = "";
				if (lines.Count >= most)
				{
					cut = true;
					break;
				}
			}
			// a word wider than a line by itself
			while (word.Length > 1 && Measure(text, word, scale) > wide)
			{
				cut = true;
				word = word.Substring(0, word.Length - 1);
			}
			line = word;
		}
		if (!cut && line.Length > 0)
		{
			if (lines.Count < most) lines.Add(line);
			else cut = true;
		}
		if (cut && lines.Count > 0)
		{
			// what's left over: marked on the last line
			string last = lines[lines.Count - 1];
			while (last.Length > 1 && Measure(text, last + "..", scale) > wide) last = last.Substring(0, last.Length - 1);
			lines[lines.Count - 1] = last + "..";
		}
		return lines.ToArray();
	}

	private void DropLast()
	{
		if (waiting.Count == 0) return;
		List<Message> all = waiting.ToList();
		all.RemoveAt(all.Count - 1);
		waiting.Clear();
		foreach (Message m in all) waiting.Enqueue(m);
	}

	// What's up now fades out from here.
	private void EndCurrentSoon()
	{
		if (current == null) return;
		float t = Time.unscaledTime - shownAt;
		if (t < current.lasts - FadeOut) shownAt = Time.unscaledTime - (current.lasts - FadeOut);
	}
}
