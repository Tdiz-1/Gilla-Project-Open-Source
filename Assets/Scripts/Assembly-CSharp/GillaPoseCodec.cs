// ORIGINAL PROJECT ATTRIBUTION
// Project made by Tdiz (https://github.com/Tdiz-1). This notice must not be removed.
// Please preserve the original developer credits and attribution.
// This project contains substantial restoration, development,
// optimization, and implementation work by the credited developer.
// Future modifications and contributions should retain existing
// attribution and acknowledge the original work.

// Rebuilt from the decompiled build (IL2CPP, cpp2il ISIL) -- not the original source.
// GillaPoseCodec: packs a head + two hands into nine ints for the pose network state.
// The head sits in a 16 m cell (cell word: x 11 bits, y 8 bits, z 11 bits, a 2-bit key on top) plus millimetres
// inside it; each hand is millimetres from the head (11 bits a side, scaled x1..x8) and a 9-bit-a-part turn.
using System;
using UnityEngine;

public static class GillaPoseCodec
{
	public struct Words
	{
		public int cell;
		public int headX;
		public int headY;
		public int headZ;
		public int headTurn;
		public int leftA;
		public int leftB;
		public int rightA;
		public int rightB;

		public bool Same(in Words o)
		{
			return cell == o.cell && headX == o.headX && headY == o.headY && headZ == o.headZ && headTurn == o.headTurn
				&& leftA == o.leftA && leftB == o.leftB && rightA == o.rightA && rightB == o.rightB;
		}
	}

	// Millimetres in a metre, and in a cell.
	private const double Milli = 1000.0;
	private const double CellMilli = 16000.0;
	// The head's millimetres inside its cell go no further than this.
	private const int HeadReach = 8191;
	// A part of a turn (the three smaller parts of a unit quaternion) is never past this.
	private const float TurnPart = 0.7272f;

	public static void Encode(Vector3 head, Quaternion headTurn, Vector3 left, Quaternion leftTurn, Vector3 right, Quaternion rightTurn, ref Words words, bool fresh)
	{
		head = Finite(head);
		left = Finite(left);
		right = Finite(right);
		int key = 0;
		bool reset = true;
		if (!fresh)
		{
			key = KeyOf(in words);
			HeadAt(in words, out double wx, out double wy, out double wz);
			double dx = head.x - wx;
			double dy = head.y - wy;
			double dz = head.z - wz;
			if (dx * dx + dy * dy + dz * dz > 2.0)
			{
				// A jump (a teleport): a new key so the far side doesn't blend from the old pose.
				key = (key + 1) & 3;
				reset = true;
			}
			else
			{
				reset = false;
			}
		}
		double mx = head.x * Milli;
		double my = head.y * Milli;
		double mz = head.z * Milli;
		bool recell = reset;
		double ox = 0.0, oy = 0.0, oz = 0.0;
		if (!recell)
		{
			CellOf(words.cell, out int cx, out int cy, out int cz);
			ox = mx - cx * CellMilli;
			oy = my - cy * CellMilli;
			oz = mz - cz * CellMilli;
			recell = Math.Abs(ox) > HeadReach || Math.Abs(oy) > HeadReach || Math.Abs(oz) > HeadReach;
		}
		if (recell)
		{
			int cx = Cell(head.x, -1024, 1023);
			int cy = Cell(head.y, -128, 127);
			int cz = Cell(head.z, -1024, 1023);
			words.cell = (cx & 0x7FF) | ((cy & 0xFF) << 11) | ((cz & 0x7FF) << 19);
			words.headX = Clamp(Stick(mx - cx * CellMilli, 0, false), -HeadReach, HeadReach);
			words.headY = Clamp(Stick(my - cy * CellMilli, 0, false), -HeadReach, HeadReach);
			words.headZ = Clamp(Stick(mz - cz * CellMilli, 0, false), -HeadReach, HeadReach);
		}
		else
		{
			words.headX = Clamp(Stick(ox, words.headX, true), -HeadReach, HeadReach);
			words.headY = Clamp(Stick(oy, words.headY, true), -HeadReach, HeadReach);
			words.headZ = Clamp(Stick(oz, words.headZ, true), -HeadReach, HeadReach);
		}
		words.cell = (words.cell & 0x3FFFFFFF) | (key << 30);
		words.headTurn = Turn(headTurn, words.headTurn, !reset, 10);
		// The hands are sent from the head as the far side will decode it.
		HeadAt(in words, out double hx, out double hy, out double hz);
		Hand(left, leftTurn, hx, hy, hz, ref words.leftA, ref words.leftB, !reset);
		Hand(right, rightTurn, hx, hy, hz, ref words.rightA, ref words.rightB, !reset);
	}

	private static void Hand(Vector3 at, Quaternion turn, double hx, double hy, double hz, ref int a, ref int b, bool keep)
	{
		double dx = (at.x - hx) * Milli;
		double dy = (at.y - hy) * Milli;
		double dz = (at.z - hz) * Milli;
		double far = Math.Max(Math.Abs(dx), Math.Max(Math.Abs(dy), Math.Abs(dz)));
		int wasA = a;
		int wasB = b;
		int wasScale = (wasB >> 1) & 3;
		int scale;
		if (far <= 1023.0)
		{
			scale = 0;
		}
		else if (far <= 2046.0)
		{
			scale = 1;
		}
		else if (far <= 4092.0)
		{
			scale = 2;
		}
		else
		{
			scale = 3;
		}
		// Coming back in: only drop to the finer scale once well inside it (85%).
		if (scale < wasScale && keep && far > (1 << (wasScale - 1)) * 869.55)
		{
			scale = wasScale;
		}
		bool same = scale == wasScale && keep;
		double step = 1 << scale;
		long wasBits = (uint)wasA | ((long)wasB << 32);
		int x = Clamp(Stick(dx / step, Signed11(wasA), same), -1023, 1023);
		int y = Clamp(Stick(dy / step, Signed11(wasA >> 11), same), -1023, 1023);
		int z = Clamp(Stick(dz / step, (int)(uint)((ulong)wasBits >> 1) >> 21, same), -1023, 1023);
		int t = Turn(turn, (int)((uint)wasB >> 3), keep, 9);
		long bits = (long)(x & 0x7FF) | ((long)(y & 0x7FF) << 11) | ((long)(z & 0x7FF) << 22) | ((long)scale << 33) | ((long)t << 35);
		a = (int)bits;
		b = (int)(bits >> 32);
	}

	public static int Turn(Quaternion q, int was, bool keep, int bits)
	{
		float x = q.x, y = q.y, z = q.z, w = q.w;
		float n = x * x + y * y + z * z + w * w;
		if (!(n > 1e-12f) || float.IsInfinity(n))
		{
			x = 0f; y = 0f; z = 0f; w = 1f; n = 1f;
		}
		float inv = 1f / (float)Math.Sqrt(n);
		x *= inv; y *= inv; z *= inv; w *= inv;
		float ax = Math.Abs(x), ay = Math.Abs(y), az = Math.Abs(z), aw = Math.Abs(w);
		int big;
		float most;
		if (ax >= aw && ax >= ay && ax >= az)
		{
			big = 0; most = ax;
		}
		else if (ay >= az && ay >= aw)
		{
			big = 1; most = ay;
		}
		else if (az >= aw)
		{
			big = 2; most = az;
		}
		else
		{
			big = 3; most = aw;
		}
		int wasBig = was & 3;
		if (keep)
		{
			// Keep the same largest part while it is still near the largest, so the word doesn't flip.
			float wasMost = wasBig == 0 ? ax : wasBig == 1 ? ay : wasBig == 2 ? az : aw;
			if (wasMost >= most - 0.02f)
			{
				big = wasBig;
			}
		}
		float bigPart, p0, p1, p2;
		switch (big)
		{
			case 0: bigPart = x; p0 = y; p1 = z; p2 = w; break;
			case 1: bigPart = y; p0 = x; p1 = z; p2 = w; break;
			case 2: bigPart = z; p0 = x; p1 = y; p2 = w; break;
			default: bigPart = w; p0 = x; p1 = y; p2 = z; break;
		}
		float sign = bigPart < 0f ? -1f : 1f;
		int mask = -1 << bits;
		int most1 = ~mask;
		bool same = big == wasBig && keep;
		int shiftB = bits + 2;
		int shiftC = (bits * 2 + 2) & 30;
		int a0 = Stick(((double)(sign * p0 / TurnPart) + 1.0) * 0.5 * most1, (was >> 2) & most1, same);
		int a1 = Stick(((double)(sign * p1 / TurnPart) + 1.0) * 0.5 * most1, (was >> shiftB) & most1, same);
		int a2 = Stick(((double)(sign * p2 / TurnPart) + 1.0) * 0.5 * most1, (was >> shiftC) & most1, same);
		a0 = a0 < 0 ? 0 : Math.Min(a0, most1);
		a1 = a1 < 0 ? 0 : Math.Min(a1, most1);
		a2 = a2 < 0 ? 0 : Math.Min(a2, most1);
		return (a0 << 2) | (a1 << shiftB) | (a2 << shiftC) | big;
	}

	private static int Part(float v, int was, bool keep, int steps)
	{
		int s = Stick(((double)(v / TurnPart) + 1.0) * 0.5 * steps, was, keep);
		s = s < steps ? s : steps;
		return s < 0 ? 0 : s;
	}

	// Rounds to a whole step, but keeps the step it had while within one of it (no flicker between two).
	private static int Stick(double v, int was, bool keep)
	{
		if (double.IsNaN(v) || double.IsInfinity(v))
		{
			return keep ? was : 0;
		}
		// RECOVERY: unsure — the disassembly shows |v - v| (a misprinted register); read as |v - was| <= 1.
		if (keep && Math.Abs(v - was) <= 1.0)
		{
			return was;
		}
		if (v > 1e9)
		{
			return 1000000000;
		}
		if (v < -1e9)
		{
			return -1000000000;
		}
		return (int)Math.Round(v);
	}

	private static float Finite(float v)
	{
		return float.IsNaN(v) || float.IsInfinity(v) ? 0f : v;
	}

	private static Vector3 Finite(Vector3 v)
	{
		return new Vector3(Finite(v.x), Finite(v.y), Finite(v.z));
	}

	private static int Cell(double metres, int lo, int hi)
	{
		double c = Math.Round(metres * 0.0625);
		if (c <= lo)
		{
			return lo;
		}
		if (c >= hi)
		{
			return hi;
		}
		return (int)c;
	}

	private static int Clamp(int v, int lo, int hi)
	{
		int m = v < hi ? v : hi;
		return v < lo ? lo : m;
	}

	private static int Signed11(int bits)
	{
		return (bits << 21) >> 21;
	}

	public static int KeyOf(int cell)
	{
		return (int)((uint)cell >> 30);
	}

	public static int KeyOf(in Words words)
	{
		return (int)((uint)words.cell >> 30);
	}

	private static void CellOf(int cell, out int cx, out int cy, out int cz)
	{
		cx = (cell << 21) >> 21;
		cy = (cell << 13) >> 24;
		cz = (cell << 2) >> 21;
	}

	private static void HeadAt(in Words words, out double x, out double y, out double z)
	{
		CellOf(words.cell, out int cx, out int cy, out int cz);
		x = cx * 16.0 + Clamp(words.headX, -HeadReach, HeadReach) * 0.001;
		y = cy * 16.0 + Clamp(words.headY, -HeadReach, HeadReach) * 0.001;
		z = cz * 16.0 + Clamp(words.headZ, -HeadReach, HeadReach) * 0.001;
	}

	public static void Decode(in Words words, out Vector3 head, out Quaternion headTurn, out Vector3 left, out Quaternion leftTurn, out Vector3 right, out Quaternion rightTurn)
	{
		HeadAt(in words, out double hx, out double hy, out double hz);
		head = new Vector3((float)hx, (float)hy, (float)hz);
		headTurn = TurnOf(words.headTurn, 10);
		HandAt(words.leftA, words.leftB, hx, hy, hz, out left, out leftTurn);
		HandAt(words.rightA, words.rightB, hx, hy, hz, out right, out rightTurn);
	}

	private static void HandAt(int a, int b, double hx, double hy, double hz, out Vector3 at, out Quaternion turn)
	{
		double step = (1 << ((b >> 1) & 3)) * 0.001;
		int x = (a << 21) >> 21;
		int y = (a << 10) >> 21;
		int z = (int)(uint)(((ulong)(uint)a | ((ulong)(uint)b << 32)) >> 1) >> 21;
		at = new Vector3((float)(hx + x * step), (float)(hy + y * step), (float)(hz + z * step));
		turn = TurnOf((int)((uint)b >> 3), 9);
	}

	public static Quaternion TurnOf(int turn, int bits)
	{
		int mask = -1 << bits;
		int most = ~mask;
		float a = (((turn >> 2) & most) / (float)most * 2f - 1f) * TurnPart;
		// RECOVERY: unsure — the second and third parts' "- 1" is a misprinted constant in the disassembly; read
		// as the first part's (which shows it).
		float b = (((turn >> ((bits + 2) & 31)) & most) / (float)most * 2f - 1f) * TurnPart;
		float c = (((turn >> ((bits * 2 + 2) & 30)) & most) / (float)most * 2f - 1f) * TurnPart;
		float rest = 1f - a * a - b * b - c * c;
		float big = rest > 0f ? (float)Math.Sqrt(rest) : 0f;
		float x, y, z, w;
		switch (turn & 3)
		{
			case 0: x = big; y = a; z = b; w = c; break;
			case 1: x = a; y = big; z = b; w = c; break;
			case 2: x = a; y = b; z = big; w = c; break;
			default: x = a; y = b; z = c; w = big; break;
		}
		float n = (float)Math.Sqrt(x * x + y * y + z * z + w * w);
		if (n > 1e-6f)
		{
			return new Quaternion(x / n, y / n, z / n, w / n);
		}
		return new Quaternion(0f, 0f, 0f, 1f);
	}

	// Bytes a changed int takes on the wire (zig-zag varint, plus its field tag).
	public static int WireBytes(int word)
	{
		uint z = (uint)((word << 1) ^ (word >> 31));
		int n = 2;
		if (z >= 0x80)
		{
			uint more;
			do
			{
				more = z >> 14;
				z >>= 7;
				n++;
			}
			while (more != 0);
		}
		return n;
	}

	public static int WireBytes(in Words was, in Words now)
	{
		int n = 0;
		if (was.cell != now.cell) n += WireBytes(now.cell);
		if (was.headX != now.headX) n += WireBytes(now.headX);
		if (was.headY != now.headY) n += WireBytes(now.headY);
		if (was.headZ != now.headZ) n += WireBytes(now.headZ);
		if (was.headTurn != now.headTurn) n += WireBytes(now.headTurn);
		if (was.leftA != now.leftA) n += WireBytes(now.leftA);
		if (was.leftB != now.leftB) n += WireBytes(now.leftB);
		if (was.rightA != now.rightA) n += WireBytes(now.rightA);
		if (was.rightB != now.rightB) n += WireBytes(now.rightB);
		return n;
	}
}
