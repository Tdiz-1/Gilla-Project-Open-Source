// The build's SETTINGS page: a list of settings, one picked (setting, under a bar), each row its
// name and its value (Row; a row that doesn't apply now, dimmed). ENTER picks the next one that
// applies (NextSetting), BACK the one before; LEFT / RIGHT change the picked one (ArrowsLine says so),
// 0-9 sets a number; OPTION 1-3 still pick the turn straight away. The settings: turn (snap, smooth,
// none), snap angle, turn speed, player punching, the punch menu's punching (GillaMenuPunching, only for
// an account that owns that menu), push to talk (GillaPushToTalk), the shapeshift button (X or A:
// GillaShapeshiftButton) and whether others' LIV cameras show (GillaLivCameraRemote). How loud the
// others' voices are moved to the AUDIO page with the newer build (GillaComputer.Audio.cs).
// Also: a colour shown for now instead of yours (Disguise, never saved: CodeNow), and Near (a screen
// only drawn often for someone near it).
using System;
using UnityEngine;

public partial class GillaComputer
{
	private const int Rows = 8;
	private const int TurnRow = 0;
	private const int SnapRow = 1;
	private const int SpeedRow = 2;
	private const int PunchRow = 3;
	private const int MenuPunchRow = 4;
	private const int TalkRow = 5;
	private const int ShapeshiftRow = 6;
	private const int LivRow = 7;
	private const string LivKey = "Gilla.LivOthers";
	private const float NearRange = 6f;

	private static int setting;
	// The colour code shown for now instead of yours (-1: none).
	private static int disguise = -1;
	private static bool livLoaded;
	// Under the picked setting.
	private static readonly Color32 Bar = new Color32(40, 40, 46, 255);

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
			case SnapRow: return GillaTurn.Mode == 0;
			case SpeedRow: return GillaTurn.Mode == 1;
			case MenuPunchRow: return GillaMenuPunching.Owned;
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
			case "OPTION 1": GillaTurn.Mode = 0; setting = TurnRow; return;
			case "OPTION 2": GillaTurn.Mode = 1; setting = TurnRow; return;
			case "OPTION 3": GillaTurn.Mode = 2; setting = TurnRow; return;
			case "ENTER": setting = NextSetting(setting); return;
			case "BACK": setting = PreviousSetting(setting); return;
			case "LEFT": Change(setting, -1); return;
			case "RIGHT": Change(setting, 1); return;
		}
		if (!digit) return;
		int d = id[0] - '0';
		switch (setting)
		{
			case SpeedRow: GillaTurn.SmoothSpeed = d; break;
			case TurnRow: if (d >= 1 && d <= 3) GillaTurn.Mode = d - 1; break;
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
			case SnapRow:
				GillaTurn.SnapAngle = by < 0 ? 45 : 90;
				break;
			case SpeedRow:
				GillaTurn.SmoothSpeed = Mathf.Clamp(GillaTurn.SmoothSpeed + by, 0, 9);
				break;
			case PunchRow:
				GillaPlayerPunching.On = !GillaPlayerPunching.On;
				break;
			case MenuPunchRow:
				if (GillaMenuPunching.Owned) GillaMenuPunching.On = !GillaMenuPunching.On;
				break;
			case TalkRow:
				GillaPushToTalk.On = !GillaPushToTalk.On;
				break;
			case ShapeshiftRow:
				GillaShapeshiftButton.UseA = !GillaShapeshiftButton.UseA;
				break;
			case LivRow:
				GillaLivCameraRemote.ShowOthers = !GillaLivCameraRemote.ShowOthers;
				PlayerPrefs.SetInt(LivKey, GillaLivCameraRemote.ShowOthers ? 1 : 0);
				PlayerPrefs.Save();
				break;
		}
	}

	// Whether others' LIV cameras show is kept on the device too.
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
		return setting.ToString() + "," + GillaPushToTalk.On.ToString() + "," + GillaMenuPunching.Owned.ToString() + GillaMenuPunching.On.ToString() + ","
			+ GillaShapeshiftButton.UseA.ToString() + "," + GillaLivCameraRemote.ShowOthers.ToString() + "," + disguise.ToString() + "," + AudioState();
	}

	private static string ValueOf(int row)
	{
		switch (row)
		{
			case TurnRow:
				switch (GillaTurn.Mode)
				{
					case 0: return "SNAP";
					case 1: return "SMOOTH";
				}
				return "NONE";
			case SnapRow: return GillaTurn.SnapAngle.ToString() + " DEG";
			case SpeedRow: return GillaTurn.SmoothSpeed.ToString();
			case PunchRow: return GillaPlayerPunching.On ? "ON" : "OFF";
			case MenuPunchRow: return !GillaMenuPunching.Owned ? "NO MENU" : (GillaMenuPunching.On ? "ON" : "OFF");
			case TalkRow: return GillaPushToTalk.On ? "ON (HOLD A)" : "OFF";
			case ShapeshiftRow: return GillaShapeshiftButton.UseA ? "A (RIGHT)" : "X (LEFT)";
			case LivRow: return GillaLivCameraRemote.ShowOthers ? "SHOWN" : "HIDDEN";
		}
		return "";
	}

	private static readonly string[] RowNames = new string[] { "TURN", "SNAP ANGLE", "TURN SPEED", "PLAYER PUNCHING", "MENU PUNCHING", "PUSH TO TALK", "SHAPESHIFT", "LIV CAMERAS" };

	private void DrawSettings(ScreenFont.Style hint)
	{
		LoadLiv();
		if (setting < 0 || setting >= Rows || !Applies(setting)) setting = Applies(setting) ? Mathf.Clamp(setting, 0, Rows - 1) : NextSetting(setting);
		Line(text, 198, 40, "SETTINGS", new ScreenFont.Style { scale = 2, slant = 0f, colours = Heading, along = true }, true);
		for (int row = 0; row < Rows; row++)
		{
			Row(row, RowNames[row], ValueOf(row), Applies(row));
		}
		ArrowsLine(160, 172, "CHANGE THE PICKED ONE", hint);
		Line(text, 160, 181, "ENTER: NEXT, [<]: BACK. 0-9 SETS IT", hint, true);
		Line(text, 160, 190, "OPTION 1-3: SNAP, SMOOTH, NO TURN", hint, true);
	}

	// A setting's row: picked (over the bar, a marker), and dim when it doesn't apply now.
	private void Row(int row, string name, string value, bool live)
	{
		int y = 58 + row * 12;
		bool picked = row == setting;
		if (picked)
		{
			Fill(84, y - 2, 228, 11, Bar);
			Line(text, 87, y, ">", new ScreenFont.Style { bold = true, scale = 1, slant = 0f, colours = Milk }, false);
		}
		ScreenFont.Style nameStyle = new ScreenFont.Style { bold = picked, scale = 1, slant = 0f, colours = live ? (picked ? Milk : Grey) : Dim };
		ScreenFont.Style valueStyle = new ScreenFont.Style { bold = true, scale = 1, slant = 0f, colours = live ? (picked ? Lime : Milk) : Dim };
		Line(text, 96, y, Fit(name, 110), nameStyle, false);
		string v = Fit(value, 96);
		int w = text != null ? text.Measure(v, 1) : PixelFont.Measure(v, 1);
		Line(text, 306 - w, y, v, valueStyle, false);
	}

	// words between a left and a right arrow (the LEFT / RIGHT keys), centred on cx.
	private void ArrowsLine(int cx, int y, string words, ScreenFont.Style style)
	{
		int w = Line(text, cx, y, words, style, true);
		if (w <= 0) w = text != null ? text.Measure(words, 1) : PixelFont.Measure(words, 1);
		Color32 c = style.colours != null && style.colours.Length > 0 ? style.colours[style.colours.Length - 1] : new Color32(240, 120, 25, 255);
		int left = cx - w / 2 - 12;
		int right = cx + w / 2 + 8;
		for (int i = 0; i < 4; i++)
		{
			Fill(left + i, y + 3 - i, 1, 1 + i * 2, c);
			Fill(right + 3 - i, y + 3 - i, 1, 1 + i * 2, c);
		}
	}

	// line cut to fit `most` px (marked with a dot when cut).
	private string Fit(string line, int most)
	{
		if (string.IsNullOrEmpty(line)) return "";
		Func<string, int> width = s => text != null ? text.Measure(s, 1) : PixelFont.Measure(s, 1);
		if (width(line) <= most) return line;
		string t = line;
		while (t.Length > 1 && width(t + ".") > most) t = t.Substring(0, t.Length - 1);
		return t + ".";
	}
}
