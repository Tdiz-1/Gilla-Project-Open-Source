// ORIGINAL PROJECT ATTRIBUTION
// Please preserve the original developer credits and attribution.
// This project contains substantial restoration, development,
// optimization, and implementation work by the credited developer.
// Future modifications and contributions should retain existing
// attribution and acknowledge the original work.

// Reconstructed for the restored project from the shipped build's metadata (no method bodies survived).
// ChaCha20 (RFC 8439): the stream cipher the shipped build's encrypted content was read through
// (GillaContent's map and content bundles: a MapStream XORs each read with the key stream at its file
// position). A 32-byte key, a 12-byte nonce (an 8-byte one is taken as the original ChaCha's, its
// counter's high word 0) and 64-byte blocks. Xor is symmetric: the same call encrypts and decrypts.
// This project has no encrypted content (nor GillaContent, nor the server that gave out its key), so
// nothing calls this here; it works on its own.
using System;

public static class GillaChaCha
{
    private const int BlockSize = 64;

    [ThreadStatic] private static byte[] scratch;
    [ThreadStatic] private static uint[] state;
    [ThreadStatic] private static uint[] work;

    // XORs buffer[offset .. offset + count) with the key stream from byte `position` of the stream on.
    public static void Xor(byte[] key, byte[] nonce, long position, byte[] buffer, int offset, int count)
    {
        if (count <= 0) return;
        if (buffer == null) throw new ArgumentNullException(nameof(buffer));
        if (offset < 0 || count > buffer.Length - offset) throw new ArgumentOutOfRangeException(nameof(count));
        if (position < 0) throw new ArgumentOutOfRangeException(nameof(position));
        Check(key, nonce);
        byte[] block = scratch;
        if (block == null)
        {
            block = new byte[BlockSize];
            scratch = block;
        }
        long index = position / BlockSize;
        int within = (int)(position % BlockSize);
        int done = 0;
        while (done < count)
        {
            Block(key, nonce, unchecked((uint)index), block);
            int n = Math.Min(BlockSize - within, count - done);
            int at = offset + done;
            for (int i = 0; i < n; i++)
            {
                buffer[at + i] ^= block[within + i];
            }
            done += n;
            within = 0;
            index++;
        }
    }

    private static uint Rotl(uint v, int c)
    {
        return (v << c) | (v >> (32 - c));
    }

    // One 64-byte block of key stream, for block number `counter`, into o[0..64).
    public static void Block(byte[] key, byte[] nonce, uint counter, byte[] o)
    {
        Check(key, nonce);
        if (o == null || o.Length < BlockSize) throw new ArgumentException("needs 64 bytes", nameof(o));
        uint[] s = state;
        uint[] x = work;
        if (s == null)
        {
            s = new uint[16];
            x = new uint[16];
            state = s;
            work = x;
        }
        // "expand 32-byte k"
        s[0] = 0x61707865u;
        s[1] = 0x3320646eu;
        s[2] = 0x79622d32u;
        s[3] = 0x6b206574u;
        for (int i = 0; i < 8; i++)
        {
            s[4 + i] = Le32(key, i * 4);
        }
        s[12] = counter;
        if (nonce.Length == 12)
        {
            s[13] = Le32(nonce, 0);
            s[14] = Le32(nonce, 4);
            s[15] = Le32(nonce, 8);
        }
        else
        {
            s[13] = 0u;
            s[14] = Le32(nonce, 0);
            s[15] = Le32(nonce, 4);
        }
        Array.Copy(s, x, 16);
        for (int round = 0; round < 10; round++)
        {
            Quarter(x, 0, 4, 8, 12);
            Quarter(x, 1, 5, 9, 13);
            Quarter(x, 2, 6, 10, 14);
            Quarter(x, 3, 7, 11, 15);
            Quarter(x, 0, 5, 10, 15);
            Quarter(x, 1, 6, 11, 12);
            Quarter(x, 2, 7, 8, 13);
            Quarter(x, 3, 4, 9, 14);
        }
        for (int i = 0; i < 16; i++)
        {
            uint v = unchecked(x[i] + s[i]);
            int at = i * 4;
            o[at] = (byte)v;
            o[at + 1] = (byte)(v >> 8);
            o[at + 2] = (byte)(v >> 16);
            o[at + 3] = (byte)(v >> 24);
        }
    }

    private static void Quarter(uint[] x, int a, int b, int c, int d)
    {
        unchecked
        {
            x[a] += x[b]; x[d] = Rotl(x[d] ^ x[a], 16);
            x[c] += x[d]; x[b] = Rotl(x[b] ^ x[c], 12);
            x[a] += x[b]; x[d] = Rotl(x[d] ^ x[a], 8);
            x[c] += x[d]; x[b] = Rotl(x[b] ^ x[c], 7);
        }
    }

    private static uint Le32(byte[] b, int i)
    {
        return (uint)(b[i] | (b[i + 1] << 8) | (b[i + 2] << 16) | (b[i + 3] << 24));
    }

    private static void Check(byte[] key, byte[] nonce)
    {
        if (key == null || key.Length != 32) throw new ArgumentException("a ChaCha20 key is 32 bytes", nameof(key));
        if (nonce == null || (nonce.Length != 12 && nonce.Length != 8)) throw new ArgumentException("a ChaCha20 nonce is 12 (or 8) bytes", nameof(nonce));
    }
}
