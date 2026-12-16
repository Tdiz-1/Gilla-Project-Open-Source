// ORIGINAL PROJECT ATTRIBUTION
// Please preserve the original developer credits and attribution.
// This project contains substantial restoration, development,
// optimization, and implementation work by the credited developer.
// Future modifications and contributions should retain existing
// attribution and acknowledge the original work.

// Reconstructed for the restored project from the shipped build's metadata (no method bodies survived).
// In the shipped game the auth server's heartbeat could ask for a code check (ShiftAuth.CodeCheckAsk:
// a nonce, a file offset and a length in the game's code). This found where those bytes of libil2cpp
// are mapped in memory, HMAC-SHA256'd them (keyed with the nonce) a slice per frame, and ShiftAuth sent
// the answer: a patched game answered wrong.
//
// Restored project (no auth): there is no server to ask, and LocateInThisGame / ReadMemory read nothing.
// Locate and the Hasher are real (they work on the mappings and the reader they are given).
using System;
using System.Collections.Generic;
using System.Security.Cryptography;

public static class GillaCodeAnswer
{
    // A run of the asked bytes in memory.
    public struct Piece
    {
        public ulong address;
        public long length;
    }

    public delegate bool MemoryRead(ulong address, byte[] into, int count);

    public sealed class Located
    {
        public List<Piece> pieces = new List<Piece>();
        public string why;      // why they couldn't all be found (null: they were)
    }

    // Where the file bytes [off, off + len) of the game's code are mapped.
    public static List<Piece> Locate(List<GillaCodeCheck.Mapping> maps, long off, long len, out string why)
    {
        why = null;
        List<Piece> pieces = new List<Piece>();
        if (maps == null || off < 0 || len <= 0)
        {
            why = "nothing asked";
            return pieces;
        }
        List<GillaCodeCheck.Mapping> sorted = new List<GillaCodeCheck.Mapping>(maps);
        sorted.Sort((a, b) => a.offset.CompareTo(b.offset));
        long at = off;
        long end = off + len;
        for (int i = 0; i < sorted.Count && at < end; i++)
        {
            GillaCodeCheck.Mapping m = sorted[i];
            long mStart = (long)m.offset;
            long mEnd = mStart + (long)(m.end - m.start);
            if (mEnd <= at || mStart > at) continue;
            long take = Math.Min(end, mEnd) - at;
            pieces.Add(new Piece { address = m.start + (ulong)(at - mStart), length = take });
            at += take;
        }
        if (at < end) why = "bytes " + at + ".." + end + " aren't mapped";
        return pieces;
    }

    // Not looked for in this build (no maps are read).
    public static Located LocateInThisGame(long off, long len)
    {
        return new Located { why = "not checked in this build" };
    }

    // No reading of this process's memory in this build.
    public static bool ReadMemory(ulong address, byte[] into, int count)
    {
        return false;
    }

    // HMAC-SHA256 (keyed with the nonce) over the pieces, a slice at a time.
    public sealed class Hasher : IDisposable
    {
        private HMACSHA256 mac;
        private List<Piece> pieces;
        private MemoryRead read;
        private byte[] buffer;
        private int piece;
        private long done;
        private bool finished;

        public string Problem { get; private set; }

        public Hasher(byte[] nonce, List<Piece> pieces, MemoryRead read, int sliceBytes)
        {
            mac = new HMACSHA256(nonce ?? new byte[0]);
            this.pieces = pieces ?? new List<Piece>();
            this.read = read;
            buffer = new byte[Math.Max(64, sliceBytes)];
        }

        // A hasher over bytes already in hand (for tests).
        public static Hasher Over(byte[] nonce, byte[] bytes, int sliceBytes)
        {
            List<Piece> one = new List<Piece> { new Piece { address = 0, length = bytes != null ? bytes.Length : 0 } };
            return new Hasher(nonce, one, (address, into, count) =>
            {
                if (bytes == null || (long)address + count > bytes.Length) return false;
                Buffer.BlockCopy(bytes, (int)address, into, 0, count);
                return true;
            }, sliceBytes);
        }

        // Hashes the next slice. True once everything has been hashed (or it couldn't go on).
        public bool Step()
        {
            if (finished) return true;
            if (piece >= pieces.Count)
            {
                mac.TransformFinalBlock(new byte[0], 0, 0);
                finished = true;
                return true;
            }
            Piece p = pieces[piece];
            int count = (int)Math.Min(buffer.Length, p.length - done);
            if (count <= 0)
            {
                piece++;
                done = 0;
                return false;
            }
            if (read == null || !read(p.address + (ulong)done, buffer, count))
            {
                Problem = "unreadable at 0x" + (p.address + (ulong)done).ToString("x");
                mac.TransformFinalBlock(new byte[0], 0, 0);
                finished = true;
                return true;
            }
            mac.TransformBlock(buffer, 0, count, null, 0);
            done += count;
            if (done >= p.length)
            {
                piece++;
                done = 0;
            }
            return false;
        }

        public byte[] Answer()
        {
            while (!Step()) { }
            return Problem == null ? mac.Hash : null;
        }

        public void Dispose()
        {
            if (mac != null) mac.Dispose();
            mac = null;
        }
    }
}
