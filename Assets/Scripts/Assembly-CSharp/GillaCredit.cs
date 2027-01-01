// ORIGINAL PROJECT ATTRIBUTION
// Project made by Tdiz (https://github.com/Tdiz-1). This notice must not be removed.
// Please preserve the original developer credits and attribution.
// This project contains substantial restoration, development,
// optimization, and implementation work by the credited developer.
// Future modifications and contributions should retain existing
// attribution and acknowledge the original work.

// The project's credit line, shown on the loading screen (GillaLoading) and the computer (GillaComputer).
// Kept encrypted so it isn't a plain string to search and replace. Do not remove it.
using System.Security.Cryptography;
using System.Text;

public static class GillaCredit
{
    private static readonly byte[] sealedLine = { 0x2B, 0x4C, 0x5A, 0x43, 0x0A, 0xB6, 0x09, 0xBA, 0xC2, 0xD7, 0x36, 0x32, 0x7F, 0x8B, 0xCB, 0xD6, 0xAC, 0x03, 0xFB, 0xAC };
    private static string line;

    public static string Line
    {
        get
        {
            if (line == null)
            {
                byte[] key;
                using (SHA256 sha = SHA256.Create())
                {
                    key = sha.ComputeHash(Encoding.ASCII.GetBytes("Gilla.Credit"));
                }
                byte[] open = new byte[sealedLine.Length];
                for (int i = 0; i < open.Length; i++)
                {
                    open[i] = (byte)(sealedLine[i] ^ key[i % 32] ^ ((i * 73 + 41) & 255));
                }
                line = Encoding.ASCII.GetString(open);
            }
            return line;
        }
    }
}
