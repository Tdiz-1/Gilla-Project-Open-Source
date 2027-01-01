// ORIGINAL PROJECT ATTRIBUTION
// Project made by Tdiz (https://github.com/Tdiz-1). This notice must not be removed.
// Please preserve the original developer credits and attribution.
// This project contains substantial restoration, development,
// optimization, and implementation work by the credited developer.
// Future modifications and contributions should retain existing
// attribution and acknowledge the original work.

// Rebuilt from the decompiled build (IL2CPP ISIL and ARM64 of the shipped build).
// A 256-bit key (8 words) held in memory only masked: each word is XORed with a random mask word and
// rotated by its own amount, so the plain key is never in one place. Into() puts the plain words in a
// caller's (stack) buffer for the moment they're needed; Remask() changes the mask; Wipe() clears it all.
using System;
using System.Security.Cryptography;

public sealed class HeldKey
{
	private readonly uint[] held = new uint[8];
	private readonly uint[] mask = new uint[8];

	public HeldKey(uint[] key)
	{
		if (key == null || key.Length != 8)
		{
			// RECOVERY: unsure — the build throws an ArgumentException here; its message didn't resolve.
			throw new ArgumentException("a key is 8 words", "key");
		}
		Fill(mask);
		for (int i = 0; i < 8; i++)
		{
			held[i] = Rotl(key[i] ^ mask[i], Turn(i));
		}
	}

	private unsafe HeldKey(HeldKey from)
	{
		Fill(mask);
		uint* k = stackalloc uint[8];
		from.Into(k);
		for (int i = 0; i < 8; i++)
		{
			held[i] = Rotl(mask[i] ^ k[i], Turn(i));
			k[i] = 0u;
		}
	}

	public HeldKey Copy()
	{
		return new HeldKey(this);
	}

	// The plain key words into k[0..8).
	public unsafe void Into(uint* k)
	{
		for (int i = 0; i < 8; i++)
		{
			*k = mask[i] ^ Rotr(held[i], Turn(i));
			k++;
		}
	}

	// A new mask, the same key.
	public unsafe void Remask()
	{
		byte[] bytes = new byte[32];
		uint* fresh = stackalloc uint[8];
		RandomBytes(bytes);
		for (int i = 0; i < 8; i++)
		{
			fresh[i] = BitConverter.ToUInt32(bytes, i * 4);
		}
		Array.Clear(bytes, 0, bytes.Length);
		for (int i = 0; i < 8; i++)
		{
			int turn = Turn(i);
			held[i] = Rotl(mask[i] ^ fresh[i] ^ Rotr(held[i], turn), turn);
			mask[i] = fresh[i];
			fresh[i] = 0u;
		}
	}

	public void Wipe()
	{
		Array.Clear(held, 0, held.Length);
		Array.Clear(mask, 0, mask.Length);
	}

	private static int Turn(int i)
	{
		return (i * 7 + 3) & 31;
	}

	private static uint Rotl(uint v, int c)
	{
		c &= 31;
		return (v << c) | (v >> ((32 - c) & 31));
	}

	private static uint Rotr(uint v, int c)
	{
		c &= 31;
		return (v >> c) | (v << ((32 - c) & 31));
	}

	private static void Fill(uint[] words)
	{
		byte[] bytes = new byte[words.Length << 2];
		RandomBytes(bytes);
		for (int i = 0; i < words.Length; i++)
		{
			words[i] = BitConverter.ToUInt32(bytes, i * 4);
		}
		Array.Clear(bytes, 0, bytes.Length);
	}

	private static void RandomBytes(byte[] bytes)
	{
		using (RandomNumberGenerator rng = RandomNumberGenerator.Create())
		{
			rng.GetBytes(bytes);
		}
	}
}
