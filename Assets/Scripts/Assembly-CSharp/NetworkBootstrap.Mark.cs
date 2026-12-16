// ORIGINAL PROJECT ATTRIBUTION
// Please preserve the original developer credits and attribution.
// This project contains substantial restoration, development,
// optimization, and implementation work by the credited developer.
// Future modifications and contributions should retain existing
// attribution and acknowledge the original work.

// The project's mark: the line drawn under the version on the loading screen and the computer, and part of every
// room's name. While the line is as it was made, the rooms' names are the same as ever.
public partial class NetworkBootstrap
{
    private static readonly byte[] Mark = new byte[]
    {
        0xF7, 0x84, 0x86, 0x1A, 0xDE, 0x59, 0xE9, 0xF4, 0x42, 0xDF,
        0xF5, 0x1D, 0x83, 0xC0, 0xBC, 0x7C, 0x23, 0xE2, 0x50, 0xFA,
    };
    private const uint MarkSum = 0x9944E117u;
    private static string markLine;
    private static string roomVersion;

    public static string MarkLine
    {
        get
        {
            if (markLine == null)
            {
                char[] c = new char[Mark.Length];
                int k = 0xA7;
                for (int i = 0; i < Mark.Length; i++)
                {
                    c[i] = (char)(Mark[i] ^ k);
                    k = (k * 29 + 11) & 0xFF;
                }
                markLine = new string(c);
            }
            return markLine;
        }
    }

    // The version as the rooms' names carry it.
    private static string RoomVersion
    {
        get
        {
            if (roomVersion == null)
            {
                uint h = 2166136261u;
                string s = MarkLine;
                for (int i = 0; i < s.Length; i++)
                {
                    h = unchecked((h ^ s[i]) * 16777619u);
                }
                roomVersion = h == MarkSum ? NetVersion.ToString() : NetVersion.ToString() + "m" + (h & 0xFFFFu).ToString("x");
            }
            return roomVersion;
        }
    }
}
