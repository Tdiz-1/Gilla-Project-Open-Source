// ORIGINAL PROJECT ATTRIBUTION
// Please preserve the original developer credits and attribution.
// This project contains substantial restoration, development,
// optimization, and implementation work by the credited developer.
// Future modifications and contributions should retain existing
// attribution and acknowledge the original work.

// The SETTINGS page, as the newer build lays it out: a list of settings, one picked (setting, over a grey
// bar, its value between a left and a right arrow), each row its name (orange) and its value (white; a row
// that doesn't apply now, dimmed). ENTER picks the next one that applies (NextSetting), [<] the one before;
// LEFT / RIGHT change the picked one; 0-9 sets a number where there is one; OPTION 1-3 still pick the turn
// straight away. The rows:
//   TURNING (snap, smooth, none), SNAP ANGLE (snap: 45 / 90; smooth: TURN SPEED 0-9), CAN GET PUNCHED
//   (GillaPlayerPunching: others' punches hit you), VOICE CHAT (GillaVoiceChat: hear and be heard),
//   VOICE CHAT VOLUME (GillaVoiceVolume, 0-200% in tens: the AUDIO page's VOICE CHAT too), PUSH TO TALK
//   (GillaPushToTalk), SHAPESHIFT BUTTON (X or A: GillaShapeshiftButton), STICK DEADZONE (GillaSticks,
//   0-50%), RESET STICKS (GillaSticks.ResetSticks: what was learnt about the sticks is forgotten).
// The punch menu's own PUNCHING row is gone (the menu still has its switch: GillaMenuPunching), and so is
// LIV CAMERAS: whether others' LIV cameras show is still kept on the device and put back at the start.
// Also: a colour shown for now instead of yours (Disguise, never saved: CodeNow), and Near (a screen only
// drawn often for someone near it).
using System;
using UnityEngine;

public partial class GillaComputer
{
	private const int Rows = 9;
	private const int TurnRow = 0;
	private const int AmountRow = 1;
	private const int PunchRow = 2;
	private const int VoiceRow = 3;
	private const int VoiceVolumeRow = 4;
	private const int TalkRow = 5;
	private const int ShapeshiftRow = 6;
	private const int DeadzoneRow = 7;
	private const int ResetSticksRow = 8;
	private const int RowGap = 10;
	private const int FirstRowY = 57;
	private const int ValueRight = 296;
	private const string LivKey = "Gilla.LivOthers";
	private const float NearRange = 6f;

	private static int setting;
	// The colour code shown for now instead of yours (-1: none).
	private static int disguise = -1;
	private static bool livLoaded;
	private static float sticksResetAt = -999f;
	// Under the picked row.
	private static readonly Color32 Bar = new Color32(62, 62, 68, 255);
	// The picked row's name.
	private static readonly Color32[] Yellow = new[] { new Color32(255, 236, 140, 255), new Color32(250, 205, 50, 255) };

	// The setting picked on the SETTINGS page.
	public int Setting
	{
		get { return setting; }
	}

	// The colour code your ape shows now: a disguise while there's one, else yours.
	public static int CodeNow
	{
		get
		{
			if (disguise >= 0 && disguise <= 999) return disguise;
			return rgb[0] * 100 + rgb[1] * 10 + rgb[2];
		}
	}

	// Whether someone's near enough to read the screen.
	private bool Near
	{
		get
		{
			Camera cam = Camera.main;
			if (cam == null || screen == null) return false;
			return (cam.transform.position - screen.bounds.center).sqrMagnitude <= NearRange * NearRange;
		}
	}

	// RESET STICKS says DONE for a moment after it's pressed.
	private static bool SticksJustReset
	{
		get { return Time.unscaledTime - sticksResetAt < 2f; }
	}

	// Your ape shows code (0-999) for now instead of your colour, never saved (a negative code: back to
	// yours). Every computer paints it.
	public static void Disguise(int code)
	{
		if (code < 0 || code > 999)
		{
			if (disguise < 0) return;
			ForgetDisguise();
		}
		else
		{
			if (disguise == code) return;
			disguise = code;
		}
		GillaComputer[] all = UnityEngine.Object.FindObjectsByType<GillaComputer>(FindObjectsSortMode.None);
		for (int i = 0; i < all.Length; i++)
		{
			all[i].Paint();
		}
		Changed?.Invoke();
	}

	private static void ForgetDisguise()
	{
		disguise = -1;
	}

	private static bool Applies(int row)
	{
		switch (row)
		{
			case AmountRow: return GillaTurn.Mode != GillaTurn.Off;
			case VoiceVolumeRow: return GillaVoiceChat.On;
		}
		return true;
	}

	// The next setting after `from` that applies now (round to the first).
	private static int NextSetting(int from)
	{
		for (int i = 1; i <= Rows; i++)
		{
			int row = ((from + i) % Rows + Rows) % Rows;
			if (Applies(row)) return row;
		}
		return TurnRow;
	}

	private static int PreviousSetting(int from)
	{
		for (int i = 1; i <= Rows; i++)
		{
			int row = ((from - i) % Rows + Rows) % Rows;
			if (Applies(row)) return row;
		}
		return TurnRow;
	}

	private static void SettingsKey(string id, bool digit)
	{
		LoadLiv();
		if (setting < 0 || setting >= Rows) setting = TurnRow;
		switch (id)
		{
			case "OPTION 1": GillaTurn.Mode = GillaTurn.Snap; setting = TurnRow; return;
			case "OPTION 2": GillaTurn.Mode = GillaTurn.Smooth; setting = TurnRow; return;
			case "OPTION 3": GillaTurn.Mode = GillaTurn.Off; setting = TurnRow; return;
			case "ENTER": setting = NextSetting(setting); return;
			case "BACK": setting = PreviousSetting(setting); return;
			case "LEFT": Change(setting, -1); return;
			case "RIGHT": Change(setting, 1); return;
		}
		if (!digit) return;
		int d = id[0] - '0';
		switch (setting)
		{
			case TurnRow: if (d >= 1 && d <= 3) GillaTurn.Mode = d - 1; break;
			case AmountRow:
				if (GillaTurn.Mode == GillaTurn.Smooth) GillaTurn.SmoothSpeed = d;
				else if (GillaTurn.Mode == GillaTurn.Snap && (d == 4 || d == 9)) GillaTurn.SnapAngle = d == 4 ? 45 : 90;
				break;
			case VoiceVolumeRow: GillaVoiceVolume.Percent = d * 10; break;   // in tens (LEFT / RIGHT go on to 200%)
			case DeadzoneRow: GillaSticks.DeadzonePercent = d * 5; break;
		}
	}

	// The picked setting one step along (by: -1 / 1).
	private static void Change(int row, int by)
	{
		switch (row)
		{
			case TurnRow:
				GillaTurn.Mode = ((GillaTurn.Mode + by) % 3 + 3) % 3;
				break;
			case AmountRow:
				if (GillaTurn.Mode == GillaTurn.Smooth) GillaTurn.SmoothSpeed = Mathf.Clamp(GillaTurn.SmoothSpeed + by, 0, 9);
				else if (GillaTurn.Mode == GillaTurn.Snap) GillaTurn.SnapAngle = by < 0 ? 45 : 90;
				break;
			case PunchRow:
				GillaPlayerPunching.On = !GillaPlayerPunching.On;
				break;
			case VoiceRow:
				GillaVoiceChat.On = !GillaVoiceChat.On;
				break;
			case VoiceVolumeRow:
				GillaVoiceVolume.Percent = Mathf.Clamp((GillaVoiceVolume.Percent / 10 + by) * 10, GillaVoiceVolume.Least, GillaVoiceVolume.Most);
				break;
			case TalkRow:
				GillaPushToTalk.On = !GillaPushToTalk.On;
				break;
			case ShapeshiftRow:
				GillaShapeshiftButton.UseA = !GillaShapeshiftButton.UseA;
				break;
			case DeadzoneRow:
				GillaSticks.DeadzonePercent = Mathf.Clamp((GillaSticks.DeadzonePercent / 5 + by) * 5, 0, GillaSticks.DeadzoneMost);
				break;
			case ResetSticksRow:
				GillaSticks.ResetSticks();
				sticksResetAt = Time.unscaledTime;
				break;
		}
	}

	// Whether others' LIV cameras show is kept on the device (it was a row here; it's put back at the start).
	private static void LoadLiv()
	{
		if (livLoaded || !Application.isPlaying) return;
		livLoaded = true;
		if (PlayerPrefs.HasKey(LivKey)) GillaLivCameraRemote.ShowOthers = PlayerPrefs.GetInt(LivKey, 1) != 0;
	}

	[RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
	private static void LivAtStart()
	{
		livLoaded = false;
		LoadLiv();
	}

	// What the SETTINGS page shows, for Redraw's state.
	private static string SettingsState()
	{
		return setting.ToString() + "," + GillaVoiceChat.On.ToString() + "," + GillaVoiceVolume.Percent.ToString() + "," + GillaPushToTalk.On.ToString() + ","
			+ GillaShapeshiftButton.UseA.ToString() + "," + GillaSticks.DeadzonePercent.ToString() + "," + SticksJustReset.ToString() + ","
			+ GillaPlayerPunching.On.ToString() + "," + disguise.ToString() + "," + AudioState();
	}

	private static string NameOf(int row)
	{
		switch (row)
		{
			case TurnRow: return "TURNING";
			case AmountRow: return GillaTurn.Mode == GillaTurn.Smooth ? "TURN SPEED" : "SNAP ANGLE";
			case PunchRow: return "CAN GET PUNCHED";
			case VoiceRow: return "VOICE CHAT";
			case VoiceVolumeRow: return "VOICE CHAT VOLUME";
			case TalkRow: return "PUSH TO TALK";
			case ShapeshiftRow: return "SHAPESHIFT BUTTON";
			case DeadzoneRow: return "STICK DEADZONE";
			case ResetSticksRow: return "RESET STICKS";
		}
		return "";
	}

	private static string ValueOf(int row)
	{
		switch (row)
		{
			case TurnRow:
				switch (GillaTurn.Mode)
				{
					case GillaTurn.Snap: return "SNAP";
					case GillaTurn.Smooth: return "SMOOTH";
				}
				return "NONE";
			case AmountRow:
				if (GillaTurn.Mode == GillaTurn.Smooth) return GillaTurn.SmoothSpeed.ToString();
				if (GillaTurn.Mode == GillaTurn.Snap) return GillaTurn.SnapAngle.ToString();
				return "-";
			case PunchRow: return GillaPlayerPunching.On ? "YES" : "NO";
			case VoiceRow: return GillaVoiceChat.On ? "ON" : "OFF";
			case VoiceVolumeRow: return GillaVoiceVolume.Percent.ToString() + "%";
			case TalkRow: return GillaPushToTalk.On ? "ON" : "OFF";
			case ShapeshiftRow: return GillaShapeshiftButton.UseA ? "A" : "X";
			case DeadzoneRow: return GillaSticks.DeadzonePercent.ToString() + "%";
			case ResetSticksRow: return SticksJustReset ? "DONE" : "PRESS";
		}
		return "";
	}

	private void DrawSettings(ScreenFont.Style hint)
	{
		LoadLiv();
		if (setting < 0 || setting >= Rows || !Applies(setting)) setting = Applies(setting) ? Mathf.Clamp(setting, 0, Rows - 1) : NextSetting(setting);
		Line(text, 198, 40, "SETTINGS", new ScreenFont.Style { scale = 2, slant = 0f, colours = Heading, along = true }, true);
		for (int row = 0; row < Rows; row++)
		{
			Row(FirstRowY + row * RowGap, row == setting, NameOf(row), ValueOf(row), Applies(row));
		}
		Line(text, 160, 172, "ENTER: next setting", hint, true);
		ArrowsFirst(160, 181, ": change it", hint);
	}

	// A row: picked (over the bar, a marker, its value between arrows), and dim when it doesn't apply now.
	private void Row(int y, bool picked, string name, string value, bool live)
	{
		if (picked)
		{
			Fill(84, y - 1, 228, RowGap - 1, Bar);
			Line(text, 87, y, ">", new ScreenFont.Style { bold = true, scale = 1, slant = 0f, colours = Milk }, false);
		}
		ScreenFont.Style nameStyle = new ScreenFont.Style { bold = picked, scale = 1, slant = 0f, colours = live ? (picked ? Yellow : Orange) : Dim };
		ScreenFont.Style valueStyle = new ScreenFont.Style { bold = picked, scale = 1, slant = 0f, colours = live ? Milk : Dim };
		string v = Fit(value, 70);
		int w = Measure(v);
		Line(text, 96, y, Fit(name, ValueRight - w - 14 - 96), nameStyle, false);
		Line(text, ValueRight - w, y, v, valueStyle, false);
		if (picked && live)
		{
			Color32 c = Milk[Milk.Length - 1];
			Arrow(ValueRight - w - 8, y, false, c);
			Arrow(ValueRight + 3, y, true, c);
		}
	}

	// A small arrow (a 4 px triangle), pointing right or left, its blunt side at x.
	private void Arrow(int x, int y, bool right, Color32 c)
	{
		for (int i = 0; i < 4; i++)
		{
			if (right) Fill(x + i, y + i, 1, 7 - i * 2, c);
			else Fill(x + 3 - i, y + i, 1, 7 - i * 2, c);
		}
	}

	// "<- ->" then words, the whole line centred on cx (the LEFT / RIGHT keys' hint).
	private void ArrowsFirst(int cx, int y, string words, ScreenFont.Style style)
	{
		int w = Measure(words);
		int x0 = cx - (w + 16) / 2;
		Color32 c = style.colours != null && style.colours.Length > 0 ? style.colours[style.colours.Length - 1] : new Color32(240, 120, 25, 255);
		Arrow(x0, y, false, c);
		Arrow(x0 + 7, y, true, c);
		Line(text, x0 + 15, y, words, style, false);
	}

	// words between a left and a right arrow (the LEFT / RIGHT keys), centred on cx.
	private void ArrowsLine(int cx, int y, string words, ScreenFont.Style style)
	{
		int w = Line(text, cx, y, words, style, true);
		if (w <= 0) w = Measure(words);
		Color32 c = style.colours != null && style.colours.Length > 0 ? style.colours[style.colours.Length - 1] : new Color32(240, 120, 25, 255);
		Arrow(cx - w / 2 - 12, y, false, c);
		Arrow(cx + w / 2 + 8, y, true, c);
	}

	private int Measure(string s)
	{
		return text != null ? text.Measure(s, 1) : PixelFont.Measure(s, 1);
	}

	// line cut to fit `most` px (marked with a dot when cut).
	private string Fit(string line, int most)
	{
		if (string.IsNullOrEmpty(line)) return "";
		if (Measure(line) <= most) return line;
		string t = line;
		while (t.Length > 1 && Measure(t + ".") > most) t = t.Substring(0, t.Length - 1);
		return t + ".";
	}
}
