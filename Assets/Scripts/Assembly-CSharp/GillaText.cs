// ORIGINAL PROJECT ATTRIBUTION
// Please preserve the original developer credits and attribution.
// This project contains substantial restoration, development,
// optimization, and implementation work by the credited developer.
// Future modifications and contributions should retain existing
// attribution and acknowledge the original work.

// Reconstructed for the restored project from the shipped build's metadata (no method bodies survived).
// The shipped build kept some of its strings (evidently the anti-cheat's and the auth server's: the
// class came in with them) out of the plain literals: one packed, keyed blob (GillaTextCipher), read
// back with GillaText.S(index) and cached.
//
// Restored project: that table isn't recoverable (the newer build's metadata is encrypted, and no code
// in this project calls S: it uses plain literals), so the table is empty. S answers "" for any index
// and Sealed is false. Put a GillaTextCipher.Pack blob and its key (base64) in packed / packedKey to use it.
using System;

public static class GillaText
{
    private static readonly string packed = "";
    private static readonly string packedKey = "";
    private static byte[] blob;
    private static byte[] key;
    private static string[] cache;
    private static readonly object gate = new object();

    static GillaText()
    {
    }

    // Whether this build has a packed table.
    public static bool Sealed
    {
        get
        {
            lock (gate)
            {
                Boot();
                return cache.Length > 0;
            }
        }
    }

    // Text number "index" of the table ("" when there is none).
    public static string S(int index)
    {
        lock (gate)
        {
            Boot();
            if (index < 0 || index >= cache.Length) return "";
            if (cache[index] == null) cache[index] = Fill(index);
            return cache[index];
        }
    }

    private static string Fill(int index)
    {
        return GillaTextCipher.Unpack(blob, key, index) ?? "";
    }

    private static void Boot()
    {
        if (cache != null) return;
        try
        {
            blob = string.IsNullOrEmpty(packed) ? new byte[0] : Convert.FromBase64String(packed);
            key = string.IsNullOrEmpty(packedKey) ? new byte[0] : Convert.FromBase64String(packedKey);
        }
        catch (FormatException)
        {
            blob = new byte[0];
            key = new byte[0];
        }
        cache = new string[GillaTextCipher.Count(blob)];
    }
}
