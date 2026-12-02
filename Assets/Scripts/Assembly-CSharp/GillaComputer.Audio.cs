// The newer build's AUDIO page (its AudioPage, AudioNames, audioRow, AudioKey, AudioPercent, DrawAudio,
// VoiceAudioRow; no method bodies survived): how loud the game's sounds, music and ambience are
// (GillaAudioVolume, 0-100%) and the others' voices (GillaVoiceVolume, 0-200%), one row each, picked and
// changed as on the SETTINGS page: ENTER the next, BACK the one before, LEFT / RIGHT 10% down / up, 0-9 a
// tenth of the most each.
using UnityEngine;

public partial class GillaComputer
{
    public const int AudioPage = 4;
    private const int VoiceAudioRow = 3;
    private static readonly string[] AudioNames = { "SOUNDS", "MUSIC", "AMBIENCE", "VOICES" };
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
            case "LEFT": SetAudio(audioRow, now - 10); return;
            case "RIGHT": SetAudio(audioRow, now + 10); return;
        }
        if (digit) SetAudio(audioRow, (id[0] - '0') * most / 9);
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
        GillaAudioVolume.Set((GillaAudioVolume.Kind)row, value);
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
        int keep = setting;
        setting = audioRow;     // Row marks the picked one by `setting`
        for (int row = 0; row < AudioNames.Length; row++)
        {
            int most;
            Row(row, AudioNames[row], AudioPercent(row, out most).ToString() + "%", true);
        }
        setting = keep;
        ArrowsLine(160, 172, "QUIETER / LOUDER", hint);
        Line(text, 160, 181, "ENTER: NEXT, [<]: BACK. 0-9 SETS IT", hint, true);
        Line(text, 160, 190, "VOICES GO UP TO 200%", hint, true);
    }
}
