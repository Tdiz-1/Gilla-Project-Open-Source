// ORIGINAL PROJECT ATTRIBUTION
// Please preserve the original developer credits and attribution.
// This project contains substantial restoration, development,
// optimization, and implementation work by the credited developer.
// Future modifications and contributions should retain existing
// attribution and acknowledge the original work.

// Reconstructed for the restored project from the shipped build's metadata (no method bodies survived).
// Packs a table of strings into one blob, XOR'd with a key, so they don't sit in the build as plain
// literals (GillaText reads them back one at a time). The shipped build's exact byte layout isn't known
// from the metadata; this is a self-consistent one: Pack and Unpack agree.
//
// blob: [count:int32][end of text i, i = 0..count-1: int32 each][the texts' UTF-8 bytes, XOR'd]
// The XOR of a byte depends on its place in the blob, so any one text unpacks on its own.
using System;
using System.Text;

public static class GillaTextCipher
{
    public static byte[] Pack(string[] texts, byte[] key)
    {
        if (texts == null) texts = new string[0];
        byte[][] parts = new byte[texts.Length][];
        int total = 0;
        for (int i = 0; i < texts.Length; i++)
        {
            parts[i] = Encoding.UTF8.GetBytes(texts[i] ?? "");
            total += parts[i].Length;
        }
        int head = 4 + 4 * texts.Length;
        byte[] blob = new byte[head + total];
        WriteInt(blob, 0, texts.Length);
        int at = 0;
        for (int i = 0; i < texts.Length; i++)
        {
            Buffer.BlockCopy(parts[i], 0, blob, head + at, parts[i].Length);
            at += parts[i].Length;
            WriteInt(blob, 4 + 4 * i, at);
        }
        Xor(blob, key, head, total);
        return blob;
    }

    public static int Count(byte[] blob)
    {
        if (blob == null || blob.Length < 4) return 0;
        int n = ReadInt(blob, 0);
        return n < 0 || 4 + 4L * n > blob.Length ? 0 : n;
    }

    public static string Unpack(byte[] blob, byte[] key, int index)
    {
        int n = Count(blob);
        if (index < 0 || index >= n) return null;
        int head = 4 + 4 * n;
        int start = index == 0 ? 0 : ReadInt(blob, 4 + 4 * (index - 1));
        int end = ReadInt(blob, 4 + 4 * index);
        if (start < 0 || end < start || head + end > blob.Length) return null;
        byte[] text = new byte[end - start];
        Buffer.BlockCopy(blob, head + start, text, 0, text.Length);
        for (int i = 0; i < text.Length; i++) XorAt(text, key, i, head + start + i);
        return Encoding.UTF8.GetString(text);
    }

    private static void Xor(byte[] data, byte[] key, int start, int count)
    {
        for (int i = start; i < start + count && i < data.Length; i++) XorAt(data, key, i);
    }

    private static void XorAt(byte[] data, byte[] key, int position)
    {
        XorAt(data, key, position, position);
    }

    // data[at] ^= the key stream at blob position "position".
    private static void XorAt(byte[] data, byte[] key, int at, int position)
    {
        byte k = key != null && key.Length > 0 ? key[position % key.Length] : (byte)0;
        uint p = (uint)position * 2654435761u;
        data[at] ^= (byte)(k ^ (p >> 24) ^ (p >> 11));
    }

    private static void WriteInt(byte[] b, int at, int v)
    {
        b[at] = (byte)v;
        b[at + 1] = (byte)(v >> 8);
        b[at + 2] = (byte)(v >> 16);
        b[at + 3] = (byte)(v >> 24);
    }

    private static int ReadInt(byte[] b, int at)
    {
        return b[at] | (b[at + 1] << 8) | (b[at + 2] << 16) | (b[at + 3] << 24);
    }
}
