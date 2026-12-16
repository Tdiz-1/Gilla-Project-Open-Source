// ORIGINAL PROJECT ATTRIBUTION
// Please preserve the original developer credits and attribution.
// This project contains substantial restoration, development,
// optimization, and implementation work by the credited developer.
// Future modifications and contributions should retain existing
// attribution and acknowledge the original work.

// Reconstructed from the IL2CPP build (decompiled, not the original source).
using System;
using System.Text;
using UnityEngine;

[ExecuteAlways]
public class GillaQuestBoard : MonoBehaviour
{
	public Renderer screen;
	[Tooltip("The GET keys, one beside each quest, top to bottom.")]
	public PressKey[] claimKeys = new PressKey[0];
	[Tooltip("Assets/Gilla/Fonts: the title's (PixelOperatorHB8), and everything else's (GillaLCD).")]
	public TextAsset titleFont;
	[Tooltip("Assets/Gilla/Fonts: the title's (PixelOperatorHB8), and everything else's (GillaLCD).")]
	public TextAsset textFont;
	public AudioClip claimSound;
	public AudioClip nopeSound;
	public AudioClip levelUpSound;
	private const int W = 320;
	private const int H = 240;
	private static readonly int BaseMap = Shader.PropertyToID("_BaseMap");
	private static readonly Color32[] CoinGold = new Color32[] { new Color32(255, 214, 92, 255), new Color32(232, 184, 60, 255) };
	private Texture2D tex;
	private Color32[] px;
	private MaterialPropertyBlock block;
	private ScreenFont title;
	private ScreenFont text;
	private float nextRefresh;
	private float levelUpUntil;
	// What was last drawn (compared field by field, not as a key string built every half second): each
	// quest, its progress and claim, the countdown, the blink (only while something blinks), the xp, the level-up.
	private bool drawn;
	private readonly GillaQuests.Quest[] shownQuest = new GillaQuests.Quest[3];
	private readonly int[] shownProgress = new int[3];
	private readonly bool[] shownClaimed = new bool[3];
	private int shownHours;
	private int shownMinutes;
	private int shownSeconds;
	private bool shownBlink;
	private int shownXp;
	private bool shownLevelUp;
	// Past this (m), or out of sight, its half-second tick doesn't redraw it (a claim or a change still does):
	// nobody can read it then, and it catches up the moment it can be.
	private const float FarFrom = 15f;

	private void OnEnable()
	{
		// each board's half-second tick on its own beat
		nextRefresh = Time.time + (GetInstanceID() & 7) * 0.06f;
		foreach (PressKey key in claimKeys)
		{
			if (key != null)
			{
				key.Pressed += OnKey;
			}
		}
		GillaQuests.Changed += OnChanged;
		GillaLevel.Changed += OnChanged;
		Redraw(true);
	}

	private void OnDisable()
	{
		foreach (PressKey key in claimKeys)
		{
			if (key != null)
			{
				key.Pressed -= OnKey;
			}
		}
		GillaQuests.Changed -= OnChanged;
		GillaLevel.Changed -= OnChanged;
	}

	private void OnChanged()
	{
		Redraw(false);
	}

	private void Update()
	{
		if (Application.isPlaying && nextRefresh <= Time.time)
		{
			nextRefresh = Time.time + 0.5f;
			if (screen != null)
			{
				if (!screen.isVisible)
				{
					return;
				}
				Camera cam = Camera.main;
				if (cam != null && (cam.transform.position - screen.transform.position).sqrMagnitude > FarFrom * FarFrom)
				{
					return;
				}
			}
			Redraw(false);
		}
	}

	private void OnKey(PressKey key)
	{
		int index = Array.IndexOf(claimKeys, key);
		int result = GillaQuests.Claim(index);
		AudioClip clip;
		if (result < 1)
		{
			if (result < 0)
			{
				clip = nopeSound;
			}
			else
			{
				clip = claimSound;
			}
		}
		else
		{
			levelUpUntil = Time.time + 3f;
			clip = levelUpSound;
			if (!(clip != null))
			{
				clip = claimSound;
			}
		}
		if (clip != null)
		{
			Sfx.Play(new AudioClip[] { clip }, key.transform.position, result >= 0 ? 0.8f : 0.4f, 0.95f, 1.05f);
		}
		Redraw(false);
	}

	public void Refresh()
	{
		Redraw(true);
	}

	private void Redraw(bool force)
	{
		TimeSpan untilNew = GillaQuests.UntilNew;
		bool blink;
		if (Application.isPlaying)
		{
			blink = ((int)(Time.time + Time.time) & 1) == 0;
		}
		else
		{
			blink = false;
		}
		bool levelUp;
		if (Application.isPlaying)
		{
			levelUp = Time.time < levelUpUntil;
		}
		else
		{
			levelUp = false;
		}
		// the blink only shows on a finished quest not yet claimed, or the level-up line
		bool blinks = levelUp;
		bool same = drawn && tex != null;
		for (int i = 0; i < 3; i++)
		{
			GillaQuests.Quest q = GillaQuests.QuestAt(i);
			int progress = GillaQuests.ProgressAt(i);
			bool claimed = GillaQuests.ClaimedAt(i);
			if (!claimed && q.goal <= progress)
			{
				blinks = true;
			}
			if (q != shownQuest[i] || progress != shownProgress[i] || claimed != shownClaimed[i])
			{
				same = false;
			}
			shownQuest[i] = q;
			shownProgress[i] = progress;
			shownClaimed[i] = claimed;
		}
		bool blinkShown = blinks && blink;
		int xp = GillaLevel.Xp;
		if (untilNew.Hours != shownHours || untilNew.Minutes != shownMinutes || untilNew.Seconds != shownSeconds
			|| blinkShown != shownBlink || xp != shownXp || levelUp != shownLevelUp)
		{
			same = false;
		}
		shownHours = untilNew.Hours;
		shownMinutes = untilNew.Minutes;
		shownSeconds = untilNew.Seconds;
		shownBlink = blinkShown;
		shownXp = xp;
		shownLevelUp = levelUp;
		if (!force && same)
		{
			return;
		}
		drawn = true;
		if (tex == null)
		{
			Texture2D t = new Texture2D(320, 240, TextureFormat.RGBA32, false);   // no mips: building them on the CPU each redraw costs more than it gives
			t.filterMode = FilterMode.Point;
			t.wrapMode = TextureWrapMode.Clamp;
			t.hideFlags = (HideFlags)0x34;
			t.name = "GillaQuests";
			tex = t;
			px = new Color32[76800];
		}
		GillaBoardLook.Clear(px, 320, 240);
		GillaBoardLook.Frame(px, 320, 240, 3);
		if (title == null)
		{
			title = titleFont != null ? new ScreenFont(titleFont.text) : null;
		}
		if (text == null)
		{
			text = textFont != null ? new ScreenFont(textFont.text) : null;
		}
		Line(title, 12, 9, "Daily Quests", new ScreenFont.Style { scale = 2, colours = GillaBoardLook.White }, false);
		string countdown = string.Concat(new string[]
		{
			"NEW IN ",
			untilNew.Hours.ToString("00"),
			":",
			untilNew.Minutes.ToString("00"),
			":",
			untilNew.Seconds.ToString("00")
		});
		int cw = Measure(text, countdown, 1);
		Line(text, 308 - cw, 15, countdown, new ScreenFont.Style { scale = 1, colours = GillaBoardLook.Dim }, false);
		GillaBoardLook.Rule(px, 320, 240, 10, 309, 30);
		int y = 69;
		for (int i = 0; i < 3; i++)
		{
			GillaQuests.Quest q = GillaQuests.QuestAt(i);
			int progress = GillaQuests.ProgressAt(i);
			int goal = q.goal;
			bool claimed = GillaQuests.ClaimedAt(i);
			Fill(10, y - 31, 300, 48, GillaBoardLook.Band);
			ScreenFont nameFont = Measure(title, q.text, 1) > 222 ? text : title;
			Line(nameFont, 16, y - 25, q.text, new ScreenFont.Style { scale = 1, colours = claimed ? GillaBoardLook.Dim : GillaBoardLook.White }, false);
			// the XP in grey, the coins in gold (as the shipped board)
			string xpText = "+" + GillaLevel.ForYou(q.xp).ToString() + " XP   ";
			string coinText = "+" + 50.ToString() + " COINS";
			Line(text, 16, y - 12, xpText, new ScreenFont.Style { scale = 1, colours = claimed ? GillaBoardLook.Dim : GillaBoardLook.Soft }, false);
			Line(text, 16 + Measure(text, xpText, 1), y - 12, coinText, new ScreenFont.Style { scale = 1, colours = claimed ? GillaBoardLook.Dim : CoinGold }, false);
			if (claimed)
			{
				Line(text, 16, y, "CLAIMED", new ScreenFont.Style { scale = 1, colours = GillaBoardLook.Dim }, false);
			}
			else if (goal <= progress)
			{
				if (blink || !Application.isPlaying)
				{
					Line(text, 16, y, "DONE! PRESS GET >>", new ScreenFont.Style { bold = true, scale = 1, colours = GillaBoardLook.White }, false);
				}
			}
			string count;
			if (q.stat == GillaQuests.Stat.FlashlightSeconds)
			{
				count = (progress / 60).ToString() + ":" + (progress % 60).ToString("00") + "/" + (goal / 60).ToString() + ":00";
			}
			else
			{
				count = progress.ToString() + " / " + goal.ToString();
			}
			GillaBoardLook.Box(px, 320, 240, 240, y - 23, 64, 24, claimed ? GillaBoardLook.Edge : GillaBoardLook.Solid);
			string label = claimed ? "DONE" : (progress < goal ? count : "GET");
			// (its colour was lost in the build: none drew it red) white, grey once it's claimed
			Line(text, 272, y - 15, label, new ScreenFont.Style { bold = goal <= progress && !claimed, scale = 1, colours = claimed ? GillaBoardLook.Dim : GillaBoardLook.White }, true);
			y += 58;
		}
		GillaBoardLook.Rule(px, 320, 240, 10, 309, 211);
		int into = GillaLevel.IntoLevel;
		int forNext = GillaLevel.ForNext;
		string levelLine;
		if (!(blink && levelUp))
		{
			levelLine = "Level " + GillaLevel.Level.ToString() + "   " + into.ToString() + "/" + forNext.ToString() + " XP";
		}
		else
		{
			levelLine = "LEVEL UP!  Level " + GillaLevel.Level.ToString();
		}
		Line(text, 14, 219, levelLine, new ScreenFont.Style { bold = levelUp, scale = 1, colours = GillaBoardLook.White }, false);
		GillaBoardLook.Box(px, 320, 240, 186, 219, 118, 8, GillaBoardLook.Edge);
		int denom = forNext < 2 ? 1 : forNext;
		Fill(188, 221, Mathf.RoundToInt(into * 114f / denom), 4, GillaBoardLook.Solid);
		tex.SetPixels32(px);
		tex.Apply(false);   // made without mips: nothing to rebuild on the CPU
		if (screen == null)
		{
			return;
		}
		if (block == null)
		{
			block = new MaterialPropertyBlock();
		}
		screen.GetPropertyBlock(block);
		block.SetTexture(BaseMap, tex);
		screen.SetPropertyBlock(block);
	}

	private static int Measure(ScreenFont font, string s, int scale)
	{
		if (font != null)
		{
			return font.Measure(s, scale);
		}
		return PixelFont.Measure(s, scale);
	}

	private void Line(ScreenFont font, int x, int y, string line, ScreenFont.Style style, bool centred = true)
	{
		if (font == null)
		{
			int scale = style.scale;
			if (scale < 2)
			{
				scale = 1;
			}
			if (centred)
			{
				x -= PixelFont.Measure(line, scale) / 2;
			}
			PixelFont.Draw(px, 320, 240, x, y, line, style.colours[0], scale);
		}
		else if (centred)
		{
			font.DrawCentred(px, 320, 240, x, y, line, style);
		}
		else
		{
			font.Draw(px, 320, 240, x, y, line, style);
		}
	}

	private void Fill(int x, int y, int w, int h, Color32 colour)
	{
		PixelFont.Fill(px, 320, 240, x, y, w, h, colour);
	}

	private void OnDestroy()
	{
		if (tex != null)
		{
			if (Application.isPlaying)
			{
				Destroy(tex);
				return;
			}
			DestroyImmediate(tex);
		}
	}
}
