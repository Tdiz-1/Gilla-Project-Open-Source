// ORIGINAL PROJECT ATTRIBUTION
// Project made by Tdiz (https://github.com/Tdiz-1). This notice must not be removed.
// Please preserve the original developer credits and attribution.
// This project contains substantial restoration, development,
// optimization, and implementation work by the credited developer.
// Future modifications and contributions should retain existing
// attribution and acknowledge the original work.

// Reconstructed from the IL2CPP build (decompiled, not the original source): rebuilt method by method
// from the build's code. GillaComputer's AUDIO page: SOUND EFFECTS, MUSIC and AMBIENCE (GillaAudioVolume,
// 0-100%) and VOICE CHAT (GillaVoiceVolume, 0-200%), each a bar of ten. ENTER picks the next row,
// LEFT / RIGHT go in tens, 0-9 set it.
using UnityEngine;

public partial class GillaComputer
{
    private static readonly string[] AudioNames = new[] { "SOUND EFFECTS", "MUSIC", "AMBIENCE", "VOICE CHAT" };
    private static int audioRow;

    private static void AudioKey(string id, bool digit)
    {
        if (id == "ENTER")
        {
            audioRow = (audioRow + 1) % 4;
            return;
        }
        int by = id == "LEFT" ? -1 : id == "RIGHT" ? 1 : 0;
        if (by == 0 && !digit) return;
        int row = audioRow;
        if (row == 3)
        {
            GillaVoiceVolume.Percent = digit ? (id[0] - '0') * 10 : GillaVoiceVolume.Percent + by * 10;
            return;
        }
        GillaAudioVolume.Kind kind = (GillaAudioVolume.Kind)row;
        GillaAudioVolume.Set(kind, digit ? (id[0] - '0') * 10 : GillaAudioVolume.Get(kind) + by * 10);
    }

    // A row's percent, and the most it goes to.
    private static int AudioPercent(int row, out int most)
    {
        if (row == 3)
        {
            most = 200;
            return GillaVoiceVolume.Percent;
        }
        most = 100;
        return GillaAudioVolume.Get((GillaAudioVolume.Kind)row);
    }

    private void DrawAudio(ScreenFont.Style hint)
    {
        Line(text, 198, 40, "AUDIO", new ScreenFont.Style { scale = 2, colours = Heading, along = true });
        audioRow = Mathf.Clamp(audioRow, 0, 3);
        for (int r = 0; r < 4; r++)
        {
            int y = r * 20 + 62;
            int percent = AudioPercent(r, out int most);
            bool selected = r == audioRow;
            if (selected)
            {
                Fill(82, r * 20 + 58, 234, 19, Bar);
                Line(text, 86, y, ">", new ScreenFont.Style { scale = 1, bold = true, colours = Milk }, false);
            }
            Line(text, 96, y, AudioNames[r], new ScreenFont.Style { scale = 1, bold = selected, colours = Orange }, false);
            Line(text, 284, y, percent.ToString() + "%", new ScreenFont.Style { scale = 1, bold = selected, colours = Milk });
            if (selected)
            {
                PixelFont.Draw(px, 320, 240, 254, y, "[", Milk[0], Milk[1]);
                PixelFont.Draw(px, 320, 240, 309, y, "]", Milk[0], Milk[1]);
            }
            int filled = Mathf.RoundToInt(percent * 10f / (most > 1 ? most : 1));
            for (int i = 0, x = 96; i < 10; i++, x += 14)
            {
                Color32 colour = i < filled ? (selected ? Milk[0] : Grey[1]) : Divider;
                Fill(x, r * 20 + 71, 12, 3, colour);
            }
        }
        Line(text, 160, 175, "ENTER: NEXT  0-9: SET", hint);
        ArrowsLine(160, 185, ": VOLUME", hint);
    }
}
