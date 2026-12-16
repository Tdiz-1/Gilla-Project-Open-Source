// ORIGINAL PROJECT ATTRIBUTION
// Please preserve the original developer credits and attribution.
// This project contains substantial restoration, development,
// optimization, and implementation work by the credited developer.
// Future modifications and contributions should retain existing
// attribution and acknowledge the original work.

// The newer build's AUDIO page (its AudioPage, AudioNames, audioRow, AudioKey, AudioPercent, DrawAudio,
// VoiceAudioRow): SOUND EFFECTS, MUSIC and AMBIENCE (GillaAudioVolume, 0-100%) and VOICE CHAT, the others'
// voices (GillaVoiceVolume, 0-200%: the SETTINGS page's VOICE CHAT VOLUME too). Each row is its name, its
// percent (the picked one between arrows) and a dashed bar under it, a dash for every 10% it can go to, lit
// up to where it is. ENTER picks the next row, [<] the one before; LEFT / RIGHT go 10% quieter / louder;
// 0-9 sets it in tens (0%-90%).
using UnityEngine;

public partial class GillaComputer
{
    public const int AudioPage = 4;
    private const int VoiceAudioRow = 3;
    private const int AudioFirstY = 58;
    private const int AudioGap = 21;
    private const int DashesFrom = 96;
    private const int DashesWidth = 150;
    private static readonly string[] AudioNames = { "SOUND EFFECTS", "MUSIC", "AMBIENCE", "VOICE CHAT" };
    private static readonly Color32 DashOn = new Color32(236, 236, 236, 255);
    private static readonly Color32 DashOff = new Color32(70, 70, 76, 255);
    private static int audioRow;

    private static void AudioKey(string id, bool digit)
    {
        int rows = AudioNames.Length;
        if (audioRow < 0 || audioRow >= rows) audioRow = 0;
        int most;
        int now = AudioPercent(audioRow, out most);
        switch (id)
        {
            case "ENTER": audioRow = (audioRow + 1) % rows; return;
            case "BACK": audioRow = (audioRow + rows - 1) % rows; return;
            case "LEFT": SetAudio(audioRow, (now / 10 - 1) * 10); return;
            case "RIGHT": SetAudio(audioRow, (now / 10 + 1) * 10); return;
        }
        if (digit) SetAudio(audioRow, (id[0] - '0') * 10);
    }

    // A row's percent now, and the most it goes to.
    private static int AudioPercent(int row, out int most)
    {
        if (row == VoiceAudioRow)
        {
            most = GillaVoiceVolume.Most;
            return GillaVoiceVolume.Percent;
        }
        most = GillaAudioVolume.Most;
        return GillaAudioVolume.Get((GillaAudioVolume.Kind)row);
    }

    private static void SetAudio(int row, int value)
    {
        if (row == VoiceAudioRow)
        {
            GillaVoiceVolume.Percent = Mathf.Clamp(value, GillaVoiceVolume.Least, GillaVoiceVolume.Most);
            return;
        }
        GillaAudioVolume.Set((GillaAudioVolume.Kind)row, Mathf.Clamp(value, 0, GillaAudioVolume.Most));
    }

    // What the AUDIO page shows, for Redraw's state.
    private static string AudioState()
    {
        int most;
        string s = audioRow.ToString();
        for (int i = 0; i < AudioNames.Length; i++) s += "," + AudioPercent(i, out most).ToString();
        return s;
    }

    private void DrawAudio(ScreenFont.Style hint)
    {
        if (audioRow < 0 || audioRow >= AudioNames.Length) audioRow = 0;
        Line(text, 198, 40, "AUDIO", new ScreenFont.Style { scale = 2, slant = 0f, colours = Heading, along = true }, true);
        for (int row = 0; row < AudioNames.Length; row++)
        {
            int most;
            int now = AudioPercent(row, out most);
            int y = AudioFirstY + row * AudioGap;
            Row(y, row == audioRow, AudioNames[row], now.ToString() + "%", true);
            Dashes(y + 11, now, most);
        }
        Line(text, 160, 172, "ENTER: next  0-9: set it in tens", hint, true);
        ArrowsFirst(160, 181, ": quieter / louder", hint);
    }

    // The dashed bar under a row: a dash for every 10% it can go to, lit up to where it is now.
    private void Dashes(int y, int now, int most)
    {
        int count = Mathf.Max(1, most / 10);
        float pitch = DashesWidth / (float)count;
        int dash = Mathf.Max(2, Mathf.RoundToInt(pitch) - 3);
        int lit = Mathf.Clamp(Mathf.RoundToInt(now / 10f), 0, count);
        for (int i = 0; i < count; i++)
        {
            Fill(DashesFrom + Mathf.RoundToInt(i * pitch), y, dash, 2, i < lit ? DashOn : DashOff);
        }
    }
}
