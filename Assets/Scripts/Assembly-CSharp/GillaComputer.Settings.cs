// ORIGINAL PROJECT ATTRIBUTION
// Project made by Tdiz (https://github.com/Tdiz-1). This notice must not be removed.
// Please preserve the original developer credits and attribution.
// This project contains substantial restoration, development,
// optimization, and implementation work by the credited developer.
// Future modifications and contributions should retain existing
// attribution and acknowledge the original work.

// Reconstructed from the IL2CPP build (decompiled, not the original source): rebuilt method by method
// from the build's code. GillaComputer's SETTINGS page, a row each: TURNING (GillaTurn: SNAP, SMOOTH or
// OFF), SNAP ANGLE / TURN SPEED, CAN GET PUNCHED (GillaPlayerPunching), VOICE CHAT (GillaVoiceChat),
// VOICE CHAT VOLUME (GillaVoiceVolume), PUSH TO TALK (GillaPushToTalk), SHAPESHIFT BUTTON
// (GillaShapeshiftButton), STICK DEADZONE and RESET STICKS (GillaSticks), and PUNCHING (the punch menu's
// switch, GillaMenuPunching) for those who own it. ENTER picks the next row, LEFT / RIGHT change it.
// Also the colour disguise (GillaAnonymous, GillaOutfits): a code worn in place of yours for a while.
using UnityEngine;

public partial class GillaComputer
{
    private static float sticksResetAt = -100f;
    private static int setting;
    private static int disguise = -1;
    private static readonly Color32 Bar = C(62, 62, 68);

    public static int Setting
    {
        get { return setting; }
    }

    // Your own colour code (not a disguise).
    public static int CodeNow
    {
        get { return rgb[0] * 100 + rgb[1] * 10 + rgb[2]; }
    }

    private static bool SticksJustReset
    {
        get { return Time.unscaledTime - sticksResetAt < 2f; }
    }

    // Wears another colour code on your apes (0-999), or yours again (anything else).
    public static void Disguise(int code)
    {
        disguise = (uint)code < 1000u ? code : -1;
        foreach (GillaComputer c in FindObjectsByType<GillaComputer>(FindObjectsSortMode.None))
        {
            c.Paint();
        }
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ForgetDisguise()
    {
        disguise = -1;
    }

    // The row after this one: TURN SPEED / SNAP ANGLE only while turning, PUNCHING only for its owners.
    private static int NextSetting(int from)
    {
        int next = (from + 1) % 10;
        if (next == 9) return GillaMenuPunching.Owned ? 9 : 0;
        if (next == 1) return GillaTurn.Mode == 2 ? 2 : 1;
        return next;
    }

    private static void SettingsKey(string id, bool digit)
    {
        if (id == "ENTER")
        {
            setting = NextSetting(setting);
            return;
        }
        int by = id == "LEFT" ? -1 : id == "RIGHT" ? 1 : 0;
        switch (setting)
        {
            case 0:
                if (by != 0) GillaTurn.Mode = (by + GillaTurn.Mode + 3) % 3;
                break;
            case 1:
                if (GillaTurn.Mode == 0 && by != 0) GillaTurn.SnapAngle = by > 0 ? 90 : 45;
                else if (GillaTurn.Mode == 1 && digit) GillaTurn.SmoothSpeed = id[0] - '0';
                else if (GillaTurn.Mode == 1 && by != 0) GillaTurn.SmoothSpeed = GillaTurn.SmoothSpeed + by;
                break;
            case 2:
                if (by != 0) GillaPlayerPunching.On = !GillaPlayerPunching.On;
                break;
            case 3:
                if (by != 0)
                {
                    VoiceChatSet(!GillaVoiceChat.On);
                }
                break;
            case 4:
                if (by != 0) GillaVoiceVolume.Percent += by * 10;
                break;
            case 5:
                if (by != 0) GillaPushToTalk.On = !GillaPushToTalk.On;
                break;
            case 6:
                if (by != 0) GillaShapeshiftButton.UseA = !GillaShapeshiftButton.UseA;
                break;
            case 7:
                if (digit) GillaSticks.DeadzonePercent = (id[0] - '0') * 5 + 25;   // RECOVERY: the build's id[0] * 5 - 215
                else if (by != 0) GillaSticks.DeadzonePercent += by * 5;
                break;
            case 8:
                if (by != 0 || digit)
                {
                    GillaSticks.ResetSticks();
                    sticksResetAt = Time.unscaledTime;
                }
                break;
            case 9:
                // RECOVERY: the build reads the switch through a call it doesn't name: taken as GillaMenuPunching.On.
                if (by != 0 && GillaMenuPunching.Owned) GillaMenuPunching.On = !GillaMenuPunching.On;
                break;
        }
    }

    private void DrawSettings(ScreenFont.Style hint)
    {
        Line(text, 198, 40, "SETTINGS", new ScreenFont.Style { scale = 2, colours = Heading, along = true });
        int mode = GillaTurn.Mode;
        Row(0, "TURNING", mode == 0 ? "SNAP" : mode == 1 ? "SMOOTH" : "OFF", true);
        string amount = mode == 0 ? GillaTurn.SnapAngle.ToString() : mode == 1 ? GillaTurn.SmoothSpeed.ToString() : "-";
        Row(1, mode == 1 ? "TURN SPEED" : "SNAP ANGLE", amount, mode != 2);
        Row(2, "CAN GET PUNCHED", GillaPlayerPunching.On ? "YES" : "NO", true);
        Row(3, "VOICE CHAT", VoiceChatLabel, VoiceChatCanSwitch);
        Row(4, "VOICE CHAT VOLUME", GillaVoiceVolume.Percent.ToString() + "%", true);
        Row(5, "PUSH TO TALK", GillaPushToTalk.On ? "HOLD A" : "OFF", true);
        Row(6, "SHAPESHIFT BUTTON", GillaShapeshiftButton.Name, true);
        Row(7, "STICK DEADZONE", GillaSticks.DeadzonePercent.ToString() + "%", true);
        Row(8, "RESET STICKS", SticksJustReset ? "DONE" : "PRESS", true);
        if (GillaMenuPunching.Owned) Row(9, "PUNCHING", GillaMenuPunching.On ? "YES" : "NO", true);
        else if (setting == 9) setting = 0;
        Line(text, 160, 175, "ENTER: NEXT", hint);
        ArrowsLine(160, 185, ": CHANGE", hint);
    }

    // One row: its name, its value, and the picked row's bar and arrows (dim when it can't change now).
    private void Row(int row, string name, string value, bool live)
    {
        bool owned = GillaMenuPunching.Owned;
        int top = (owned ? 9 : 10) * row;
        bool selected = setting == row;
        if (selected)
        {
            Fill(82, top + (owned ? 58 : 57), 234, owned ? 11 : 13, Bar);
            Line(text, 86, top + 60, ">", new ScreenFont.Style { scale = 1, bold = true, colours = Milk }, false);
        }
        Line(text, 96, top + 60, name, new ScreenFont.Style { scale = 1, bold = selected, colours = live ? Orange : Dim }, false);
        Line(text, 284, top + 60, value, new ScreenFont.Style { scale = 1, bold = selected, colours = live ? Milk : Dim });
        if (selected && live)
        {
            PixelFont.Draw(px, 320, 240, 254, top + 60, "[", Milk[0], Milk[1]);
            PixelFont.Draw(px, 320, 240, 309, top + 60, "]", Milk[0], Milk[1]);
        }
    }

    // The arrow keys' glyphs then what they do, centred on x.
    private void ArrowsLine(int x, int y, string label, ScreenFont.Style style)
    {
        int w = text != null ? text.Measure(label, 1) : PixelFont.Measure(label, 1);
        int left = x - (w + 18) / 2;
        Color32 top = style.colours[0];
        Color32 bottom = style.colours[style.colours.Length - 1];
        for (int i = 0; i < 2; i++)
        {
            PixelFont.Draw(px, 320, 240, left + i, y, "[", top, bottom);
            PixelFont.Draw(px, 320, 240, left + 10 + i, y, "]", top, bottom);
        }
        Line(text, left + 18, y, label, style, false);
    }

    // The build's GillaVoiceChat.Label, CanSwitch and Set(bool).
    private static string VoiceChatLabel
    {
        get { return GillaVoiceChat.Label; }
    }

    private static bool VoiceChatCanSwitch
    {
        get { return GillaVoiceChat.CanSwitch; }
    }

    private static void VoiceChatSet(bool want)
    {
        GillaVoiceChat.Set(want);
    }
}
