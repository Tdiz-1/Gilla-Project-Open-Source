// ORIGINAL PROJECT ATTRIBUTION
// Project made by Tdiz (https://github.com/Tdiz-1). This notice must not be removed.
// Please preserve the original developer credits and attribution.
// This project contains substantial restoration, development,
// optimization, and implementation work by the credited developer.
// Future modifications and contributions should retain existing
// attribution and acknowledge the original work.

// Rebuilt from the decompiled build (IL2CPP / Cpp2IL ISIL and ARM64). Logic follows the shipped code.
using System;
using System.Collections.Generic;
using UnityEngine;
using Random = System.Random;

// Lays out the DON'T SPLASH stepping platforms for one hall (pool) and round. Style 0 = NORMAL (tiles),
// 1 = SKYRISE (tiles + ducts, walked along two lanes and then bridged until the start reaches the end),
// 2 = DEEP END (furniture, rafts and presents of different heights). The layout is random but seeded, so
// every client that runs it with the same seed gets the same spots; Pack/Unpack send a spot as one int.
// The kind tables and picks are in GillaSplashLayout.part2.cs.
public static partial class GillaSplashLayout
{
	public struct Kind
	{
		public string name;

		public string model;

		public float across;

		public float along;

		public bool safe;

		// Height of the standing surface (DEEP END pieces).
		public float top;

		// A Christmas present piece.
		public bool xmas;

		public Kind(string name, string model, float across, float along, bool safe = false, float top = 0f, bool xmas = false)
		{
			this.name = name;
			this.model = model;
			this.across = across;
			this.along = along;
			this.safe = safe;
			this.top = top;
			this.xmas = xmas;
		}

		// The flat floor tiles (they are never tipped).
		public bool Tiled => model.StartsWith("Gilla_Tile");
	}

	public struct Spot
	{
		public int kind;

		public float x;

		public float z;

		public float yaw;
	}

	public struct Hall
	{
		public Rect water;

		public Vector3[] pillars;
	}

	public static Kind[] KindsOf(int style)
	{
		if (style == 1)
		{
			return SkyKinds;
		}
		if (style == 2)
		{
			return DeepKinds;
		}
		return Kinds;
	}

	// 0 at round 1, 1 from round 7 on.
	public static float Hard(int round)
	{
		float t = (float)(round - 1) / 6f;
		if (t < 0f)
		{
			return 0f;
		}
		if (t <= 1f)
		{
			return t;
		}
		return 1f;
	}

	// The (shortest, longest) jump between platforms; both grow with the round.
	public static ValueTuple<float, float> Gaps(int style, int round)
	{
		float t = Hard(round);
		float lo;
		float hi;
		if (style == 1)
		{
			lo = 2.8f;
			hi = 3.8f;
		}
		else if (style == 2)
		{
			lo = 2.6f;
			hi = 3.6f;
		}
		else
		{
			lo = 2.4f;
			hi = 3.4f;
		}
		float loTop = Mathf.Min(lo + 1.4f, 3.8f);
		return new ValueTuple<float, float>(lo + (loTop - lo) * t, hi + (4.6f - hi) * t);
	}

	// Platforms in a hall: 46 at round 1, down to 28.
	public static int HowMany(int round)
	{
		float t = (float)(round - 1) / 6f;
		float less = 0f;
		if (!(t < 0f))
		{
			less = t > 1f ? 18f : t * 18f;
		}
		return (int)Math.Round((double)(46f - less));
	}

	public static int HowMany(int style, int round)
	{
		if (style == 1)
		{
			// SKYRISE grows instead: 46 up to 62.
			float t = (float)(round - 1) / 6f;
			float n;
			if (!(t >= 0f))
			{
				n = 46f;
			}
			else if (t > 1f)
			{
				n = 62f;
			}
			else
			{
				n = t * 16f + 46f;
			}
			return (int)Math.Round((double)n);
		}
		return HowMany(round) + (style == 2 ? 12 : 0);
	}

	// How much a height difference adds to a jump.
	private static float Rise(int style)
	{
		return style == 0 ? 0f : 0.6f;
	}

	private static float TopOf(int style, Kind[] kinds, in Spot s)
	{
		if (style == 1)
		{
			return Lift(1, in s) + 0.28f;
		}
		return kinds[s.kind].top;
	}

	// Share of safe (rimmed) platforms: 0 in round 1, then 0.25 down to 0.12.
	public static float SafeShare(int round)
	{
		if (round < 2)
		{
			return 0f;
		}
		float t = (float)(round - 1) / 6f;
		float less = 0f;
		if (!(t < 0f))
		{
			less = t > 1f ? 0.13f : t * 0.13f;
		}
		return 0.25f - less;
	}

	public static List<Spot> Make(Hall[] halls, int style, int round, Random rng, Func<int, bool> laid = null)
	{
		int level = GillaSplashGame.LevelOf(round);
		if (level < halls.Length)
		{
			return MakeHall(halls[level], style, round, rng, laid);
		}
		return new List<Spot>();
	}

	// laid: which kinds of this style have a model laid out in the scene (null = all).
	public static List<Spot> MakeHall(Hall hall, int style, int round, Random rng, Func<int, bool> laid = null)
	{
		style = Mathf.Max(Mathf.Min(style, 2), 0);
		string[][] forStyle = Picks[style];
		int r = round - 1;
		int row = r < 0 ? 0 : Mathf.Min(r, forStyle.Length - 1);
		string[] picks = forStyle[row];
		if (laid != null)
		{
			Kind[] kinds = KindsOf(style);
			string[] have = Array.FindAll(picks, n => laid(KindOf(kinds, n)));
			if (have.Length != 0)
			{
				picks = have;
			}
		}
		return LayHall(hall, picks, style, round, rng);
	}

	private static int KindOf(Kind[] kinds, string name)
	{
		for (int i = 0; i < kinds.Length; i++)
		{
			if (kinds[i].name == name)
			{
				return i;
			}
		}
		return 0;
	}

	// The safe kind closest in area to kind (or kind itself if the style has none).
	private static int SafeLike(Kind[] kinds, int kind)
	{
		float area = kinds[kind].across * kinds[kind].along;
		float best = float.MaxValue;
		for (int i = 0; i < kinds.Length; i++)
		{
			if (kinds[i].safe)
			{
				float d = Mathf.Abs(kinds[i].across * kinds[i].along - area);
				if (d < best)
				{
					best = d;
					kind = i;
				}
			}
		}
		return kind;
	}

	private static List<Spot> LayHall(Hall hall, string[] picks, int style, int round, Random rng)
	{
		// The build's <>c__DisplayClass34_0..4 closures are these captured locals.
		Kind[] kinds = KindsOf(style);
		Rect w = hall.water;
		Vector3[] pillars = style == 0 ? (hall.pillars ?? new Vector3[0]) : new Vector3[0];
		float safeShare = SafeShare(round);
		int howMany = HowMany(style, round);
		ValueTuple<float, float> gaps = Gaps(style, round);
		float lo = gaps.Item1;
		float hi = gaps.Item2;
		float rise = Rise(style);
		// The ledges you start from and must reach.
		Vector2[] start = Corners(w.x + w.width * 0.5f, w.y + -5f, w.width, 10f, 0f);
		Vector2[] end = Corners(w.x + w.width * 0.5f, w.y + w.height + 5f, w.width, 10f, 0f);
		// SKYRISE and DEEP END spread their platforms evenly over bands (along) and four columns (across).
		bool even = style != 0;
		int bands = (int)Math.Round((double)(w.height * 0.125f));
		bands = bands > 1 ? bands : 1;
		int quota = Mathf.CeilToInt((float)howMany / (float)bands);
		quota = quota > 1 ? quota : 1;
		int side = Mathf.CeilToInt((float)quota / 2f);
		side = side > 1 ? side : 1;
		int lane = 0;

		List<Vector2[]> shapes = null;
		List<float> tops = null;
		int[] filled = null;
		int[] sides = null;
		List<Spot> spots = null;
		List<float> sizes = null;
		List<List<int>> next = null;
		Queue<int> open = null;
		Vector2 along = default(Vector2);

		float R(float a, float b)
		{
			return (b - a) * (float)rng.NextDouble() + a;
		}

		float Jump(Vector2[] a, float aTop, Vector2[] b, float bTop)
		{
			return Apart(a, b) + Mathf.Abs(aTop - bTop) * rise;
		}

		Vector2 Middle(int i)
		{
			return new Vector2(spots[i].x, spots[i].z);
		}

		float TopAt(int i)
		{
			if (i < 0)
			{
				return 0.6f;
			}
			return tops[i];
		}

		// -1 = start ledge, -2 = end ledge.
		Vector2[] ShapeAt(int i)
		{
			if (i == -2)
			{
				return end;
			}
			if (i == -1)
			{
				return start;
			}
			return shapes[i];
		}

		// Where i is, seen from other (the ledges: straight across from it).
		Vector2 Toward(int i, Vector2 other)
		{
			if (i == -2)
			{
				return new Vector2(other.x, w.y + w.height);
			}
			if (i == -1)
			{
				return new Vector2(other.x, w.y);
			}
			return Middle(i);
		}

		bool Far(int i, Vector2 middle, float size, float by)
		{
			Vector2 d = Middle(i) - middle;
			return Mathf.Sqrt(d.x * d.x + d.y * d.y) - sizes[i] - size > by;
		}

		float LaneX()
		{
			float t = Mathf.Clamp01(((float)rng.NextDouble() * 0.9f + 0.05f + (float)lane) * 0.5f);
			float left = w.x + 6f;
			return left + ((w.x + w.width + -6f) - left) * t;
		}

		// The extent of kind k turned by turn, measured along "along".
		float Length(int k, float turn)
		{
			Vector2[] c = Corners(0f, 0f, kinds[k].across, kinds[k].along, turn);
			if (c.Length < 1)
			{
				return float.NegativeInfinity;
			}
			float min = float.MaxValue;
			float max = float.MinValue;
			for (int i = 0; i < c.Length; i++)
			{
				float d = Vector2.Dot(c[i], along);
				min = min < d ? min : d;
				max = max > d ? max : d;
			}
			return max - min;
		}

		// Tries to put a random pick one jump away from fromAt (a spot, -1 = start, -2 = end), out along heading from at.
		bool Place(int fromAt, Vector2 at, float heading, bool capped = true)
		{
			Vector2[] from;
			float fromTop;
			if (fromAt == -2)
			{
				from = end;
				fromTop = 0.6f;
			}
			else if (fromAt < 0)
			{
				from = start;
				fromTop = 0.6f;
			}
			else
			{
				from = shapes[fromAt];
				fromTop = tops[fromAt];
			}
			int kind = KindOf(kinds, picks[rng.Next(picks.Length)]);
			if (rng.NextDouble() < (double)safeShare)
			{
				kind = SafeLike(kinds, kind);
			}
			float across = kinds[kind].across;
			float length = kinds[kind].along;
			float steps = Mathf.Round(((float)rng.NextDouble() * 360f + 0f) / 5.625f);
			float gap = R(lo, hi);
			if (style == 2)
			{
				// A higher or lower piece has to be nearer.
				float g = gap - rise * Mathf.Abs(kinds[kind].top - fromTop);
				float least = lo * 0.6f;
				gap = g > least ? g : least;
			}
			float rad = heading * 0.017453292f;
			float sin = Mathf.Sin(rad);
			float cos = Mathf.Cos(rad);
			float yaw = steps * 5.625f;
			// Push it out along the heading until it is gap away from where it jumps from.
			float near = 0f;
			float far = 34f;
			for (int i = 14; i != 0; i--)
			{
				float mid = (far + near) * 0.5f;
				Vector2[] test = Corners(at.x + sin * mid, at.y + cos * mid, across, length, yaw);
				if (Apart(from, test) < gap)
				{
					near = mid;
				}
				else
				{
					far = mid;
				}
			}
			float x = Mathf.Round((at.x + sin * far) * 4f) * 0.25f;
			float z = Mathf.Round((at.y + cos * far) * 4f) * 0.25f;
			Vector2[] corners = Corners(x, z, across, length, yaw);
			for (int i = 0; i < corners.Length; i++)
			{
				Vector2 c = corners[i];
				if (c.x < w.x + 1f || c.x > w.x + w.width + -1f || c.y < w.y + 1.5f || c.y > w.y + w.height + -1.5f)
				{
					return false;
				}
			}
			// Pillars are (x, z, radius).
			for (int i = 0; i < pillars.Length; i++)
			{
				Vector3 p = pillars[i];
				if (PointApart(new Vector2(p.x, p.y), new Vector2(x, z), across, length, yaw) < p.z + 1.2f)
				{
					return false;
				}
			}
			int band = (int)((z - w.y) / w.height * (float)bands);
			band = band < 0 ? 0 : (band < bands - 1 ? band : bands - 1);
			int col = (int)((x - w.x) / w.width * 4f);
			col = Mathf.Max(col < 3 ? col : 3, 0);
			int cell = col | (band << 2);
			if (even && capped && (filled[band] >= quota || sides[cell] >= side))
			{
				return false;
			}
			Spot spot = new Spot
			{
				kind = kind,
				x = x,
				z = z,
				yaw = yaw
			};
			float top = TopOf(style, kinds, in spot);
			float apart = style == 0 ? lo * 0.8f : lo;
			if (Jump(from, fromTop, corners, top) > hi)
			{
				return false;
			}
			foreach (Vector2[] q in shapes)
			{
				if (q != from && Apart(corners, q) < apart)
				{
					return false;
				}
			}
			spots.Add(spot);
			shapes.Add(corners);
			tops.Add(top);
			filled[band]++;
			sides[cell]++;
			return true;
		}

		// Adds spot i to the jump graph.
		void Join(int i)
		{
			next.Add(new List<int>());
			sizes.Add(SizeOf(shapes[i], Middle(i)));
			for (int j = 0; j < i; j++)
			{
				if (Far(j, Middle(i), sizes[i], hi + 0.01f))
				{
					continue;
				}
				if (Jump(shapes[i], tops[i], shapes[j], tops[j]) > hi + 0.01f)
				{
					continue;
				}
				next[i].Add(j);
				next[j].Add(i);
			}
		}

		// Everything reachable from the seeds without stepping on gone; back (if given) gets the way back.
		bool[] Reach(bool[] seeds, int gone, int[] back)
		{
			bool[] seen = new bool[seeds.Length];
			for (int i = 0; i < seeds.Length; i++)
			{
				if (i != gone && seeds[i])
				{
					seen[i] = true;
					open.Enqueue(i);
					if (back != null)
					{
						back[i] = -1;
					}
				}
			}
			while (open.Count > 0)
			{
				int at = open.Dequeue();
				foreach (int to in next[at])
				{
					if (to == gone || seen[to])
					{
						continue;
					}
					seen[to] = true;
					open.Enqueue(to);
					if (back != null)
					{
						back[to] = at;
					}
				}
			}
			return seen;
		}

		List<Spot> best = new List<Spot>();
		int attempt = 0;
		while (true)
		{
			spots = new List<Spot>();
			shapes = new List<Vector2[]>();
			tops = new List<float>();
			filled = new int[bands];
			sides = new int[bands * 4];
			if (style == 1)
			{
				// SKYRISE: walk two lanes from the start toward the end, through two random goals each.
				for (lane = 0; lane != 2; lane++)
				{
					for (int walk = 0; walk < 3; walk++)
					{
						Vector2[] goals = new Vector2[3];
						goals[0] = new Vector2(LaneX(), w.y + w.height * ((float)rng.NextDouble() * 0.15f + 0.25f));
						goals[1] = new Vector2(LaneX(), w.y + w.height * ((float)rng.NextDouble() * 0.15f + 0.6f));
						goals[2] = new Vector2(LaneX(), w.y + w.height);
						Vector2 at = new Vector2(LaneX(), w.y);
						int from = -1;
						int goal = 0;
						int steps = 0;
						int misses = 0;
						bool across = false;
						while (true)
						{
							if (from >= 0 && Jump(shapes[from], tops[from], end, 0.6f) <= hi + 0.01f)
							{
								across = true;
								break;
							}
							if (goal < goals.Length - 1 && at.y > goals[goal].y + -4f)
							{
								goal++;
							}
							float toward = Mathf.Atan2(goals[goal].x - at.x, goals[goal].y - at.y);
							float heading = toward * 57.29578f + ((float)rng.NextDouble() * 80f + -40f);
							if (Place(from, at, heading, false))
							{
								from = shapes.Count - 1;
								at = Middle(from);
								misses = 0;
							}
							else
							{
								misses++;
							}
							if (steps > 108)
							{
								break;
							}
							steps++;
							if (misses >= 24)
							{
								break;
							}
						}
						if (across)
						{
							break;
						}
					}
				}
				// Then fill up, each new one jumping from whatever is nearest.
				int fills = howMany * 40;
				for (int i = 0; i < fills; i++)
				{
					if (spots.Count >= howMany)
					{
						break;
					}
					double rx = rng.NextDouble();
					float y0 = w.y + 2f;
					float y = y0 + (w.y + w.height + -2f - y0) * (float)rng.NextDouble();
					float toStart = y - w.y;
					float toEnd = w.y + w.height - y;
					int toward;
					float nearest;
					if (toEnd < toStart)
					{
						toward = -2;
						nearest = toEnd;
					}
					else
					{
						toward = -1;
						nearest = toStart;
					}
					float x0 = w.x + 2f;
					float x = x0 + (w.x + w.width + -2f - x0) * (float)rx;
					for (int j = 0; j < spots.Count; j++)
					{
						Vector2 d = Middle(j) - new Vector2(x, y);
						float dist = Mathf.Sqrt(d.x * d.x + d.y * d.y);
						if (dist < nearest)
						{
							nearest = dist;
							toward = j;
						}
					}
					if (toward == -2)
					{
						Place(-2, new Vector2(x, w.y + w.height), (float)rng.NextDouble() * 50f + -25f + 180f, false);
					}
					else if (toward == -1)
					{
						Place(-1, new Vector2(x, w.y), (float)rng.NextDouble() * 50f + -25f, false);
					}
					else
					{
						Vector2 m = Middle(toward);
						Vector2 m2 = Middle(toward);
						float turn = Mathf.Atan2(x - m.x, y - m.y);
						Place(toward, m2, turn * 57.29578f + ((float)rng.NextDouble() * 60f + -30f), false);
					}
				}
				next = new List<List<int>>();
				sizes = new List<float>();
				for (int i = 0; i < shapes.Count; i++)
				{
					Join(i);
				}
				// Repair: while the start can't reach the end, or one platform carries the whole way, bridge it.
				open = new Queue<int>();
				string[] small = Array.FindAll(picks, name =>
				{
					Kind k = kinds[KindOf(kinds, name)];
					return k.along <= 6f && k.across <= 4f;
				});
				if (small.Length == 0)
				{
					small = picks;
				}
				HashSet<int> tried = new HashSet<int>();
				List<ValueTuple<int, int>> pairs = new List<ValueTuple<int, int>>();
				int added = 0;
				int rounds = 0;
				int chained = 0;
				while (true)
				{
					int n = shapes.Count;
					bool[] fromStart = new bool[n];
					bool[] toEnd = new bool[n];
					for (int i = 0; i < n; i++)
					{
						fromStart[i] = Jump(start, 0.6f, shapes[i], tops[i]) <= hi + 0.01f;
						toEnd[i] = Jump(shapes[i], tops[i], end, 0.6f) <= hi + 0.01f;
					}
					int[] back = new int[n];
					bool[] reached = Reach(fromStart, -1, back);
					int hit = -1;
					for (int i = 0; i < n && hit < 0; i++)
					{
						if (reached[i] && toEnd[i])
						{
							hit = i;
						}
					}
					bool[] fromReach;
					int cut;
					if (hit >= 0)
					{
						// Across already: find the platforms the way can't do without and route around one of them.
						List<int> chokes = new List<int>();
						int at = hit;
						do
						{
							if (!tried.Contains(at))
							{
								bool[] without = Reach(fromStart, at, null);
								bool still = false;
								for (int i = 0; i < n; i++)
								{
									if (without[i] && toEnd[i])
									{
										still = true;
										break;
									}
								}
								if (!still)
								{
									chokes.Add(at);
								}
							}
							at = back[at];
						}
						while (at >= 0);
						if (chokes.Count == 0)
						{
							goto grow;
						}
						cut = chokes[rng.Next(chokes.Count)];
						tried.Add(cut);
						fromReach = Reach(fromStart, cut, null);
					}
					else
					{
						fromReach = reached;
						cut = -1;
					}
					bool[] toReach = Reach(toEnd, cut, null);
					pairs.Clear();
					for (int a = -1; a != n; a++)
					{
						if (a >= 0 && !fromReach[a])
						{
							continue;
						}
						for (int b = -2; b != n; b++)
						{
							if (b == -1)
							{
								continue;
							}
							if (b >= 0)
							{
								if (!toReach[b])
								{
									continue;
								}
								if (a >= 0 && Far(a, Middle(b), sizes[b], hi + hi + 6f))
								{
									continue;
								}
							}
							float d = Apart(ShapeAt(a), ShapeAt(b));
							if (d < lo + lo + 1.3f || d > hi + hi + 6f)
							{
								continue;
							}
							pairs.Add(new ValueTuple<int, int>(a, b));
						}
					}
					// One small platform between a (start side) and b (end side).
					bool bridged = false;
					int tries = 0;
					while (pairs.Count > 0)
					{
						ValueTuple<int, int> pair = pairs[rng.Next(pairs.Count)];
						int pa = pair.Item1;
						int pb = pair.Item2;
						Vector2 mid = cut >= 0 ? Middle(cut) : Toward(pa, new Vector2(w.x + w.width * 0.5f, w.y + w.height * 0.5f));
						Vector2 aim = Toward(pb, mid);
						Vector2 pA = Toward(pa, aim);
						Vector2 pB = Toward(pb, pA);
						Vector2 dir = pB - pA;
						along = dir.normalized;
						double jitterRoll = rng.NextDouble();
						int kind = KindOf(kinds, small[rng.Next(small.Length)]);
						if (rng.NextDouble() < (double)safeShare)
						{
							kind = SafeLike(kinds, kind);
						}
						float facing = Mathf.Atan2(along.x, along.y) * 57.29578f;
						float turn;
						if (rng.NextDouble() < 0.5)
						{
							turn = (float)rng.NextDouble() * 360f + 0f;
						}
						else
						{
							turn = facing + (rng.NextDouble() < 0.5 ? 0f : 90f);
						}
						float yaw = Mathf.Round(turn / 5.625f) * 5.625f;
						float jitter = (float)jitterRoll * 4f + -2f;
						Vector2 shift = new Vector2(along.y * jitter, along.x * jitter);
						float cx = 0f;
						float cy = 0f;
						for (int pass = 0; ; pass++)
						{
							// Slide it along a..b until it is as far from a as from b.
							float tLo = 0f;
							float tHi = 1f;
							for (int i = 10; i != 0; i--)
							{
								float t = (tHi + tLo) * 0.5f;
								float tc = Mathf.Clamp01(t);
								cx = pA.x + dir.x * tc - shift.x;
								cy = shift.y + (pA.y + dir.y * tc);
								Vector2[] probe = Corners(cx, cy, kinds[kind].across, kinds[kind].along, yaw);
								float da = Apart(probe, ShapeAt(pa));
								float db = Apart(probe, ShapeAt(pb));
								if (da < db)
								{
									tLo = t;
								}
								else
								{
									tHi = t;
								}
							}
							if (pass == 1)
							{
								break;
							}
							float gapA = Apart(Corners(cx, cy, kinds[kind].across, kinds[kind].along, yaw), ShapeAt(pa));
							if (!(gapA < lo) && gapA <= hi + -0.05f)
							{
								break;
							}
							// The gap is off: swap in the small pick and turn whose length fits it best, then slide again.
							float want = Length(kind, yaw) + (gapA + (lo + hi) * -0.5f + 0.1f) * 2f;
							float bestOff = float.MaxValue;
							for (int i = 0; i < small.Length; i++)
							{
								int k2 = KindOf(kinds, small[i]);
								float quarter = 0f;
								bool again = true;
								while (true)
								{
									float yaw2 = Mathf.Round((facing + quarter) / 5.625f) * 5.625f;
									float off = Mathf.Abs(Length(k2, yaw2) - want);
									if (off < bestOff)
									{
										bestOff = off;
										yaw = yaw2;
										kind = k2;
									}
									quarter = 90f;
									if (!again)
									{
										break;
									}
									again = false;
								}
							}
						}
						float x = Mathf.Round(cx * 4f) * 0.25f;
						float z = Mathf.Round(cy * 4f) * 0.25f;
						Vector2[] corners = Corners(x, z, kinds[kind].across, kinds[kind].along, yaw);
						bool inside = true;
						for (int i = 0; i < corners.Length; i++)
						{
							Vector2 c = corners[i];
							if (c.x < w.x + 1f || c.x > w.x + w.width + -1f || c.y < w.y + 1.5f || c.y > w.y + w.height + -1.5f)
							{
								inside = false;
							}
						}
						bool fits = false;
						Spot spot = default(Spot);
						float top = 0f;
						if (inside)
						{
							spot = new Spot
							{
								kind = kind,
								x = x,
								z = z,
								yaw = yaw
							};
							top = TopOf(style, kinds, in spot);
							float size = SizeOf(corners, new Vector2(x, z));
							if (Jump(corners, top, ShapeAt(pa), TopAt(pa)) <= hi && Jump(corners, top, ShapeAt(pb), TopAt(pb)) <= hi && !(Apart(corners, ShapeAt(pa)) < lo) && !(Apart(corners, ShapeAt(pb)) < lo))
							{
								fits = true;
								for (int j = 0; j < n; j++)
								{
									if (j == pa || j == pb || Far(j, new Vector2(x, z), size, lo))
									{
										continue;
									}
									if (Apart(corners, shapes[j]) < lo)
									{
										fits = false;
										break;
									}
								}
							}
						}
						if (fits)
						{
							spots.Add(spot);
							shapes.Add(corners);
							tops.Add(top);
							Join(n);
							added++;
							bridged = true;
							break;
						}
						tries++;
						if (tries == 80)
						{
							break;
						}
					}
					if (!bridged && cut < 0)
					{
						// Nothing bridges it in one: step toward the end from the nearest pair instead.
						List<ValueTuple<float, int, int>> chain = new List<ValueTuple<float, int, int>>();
						for (int a = -1; a != n; a++)
						{
							if (a >= 0 && !fromReach[a])
							{
								continue;
							}
							for (int b = -2; b != n; b++)
							{
								if (b == -1)
								{
									continue;
								}
								if (b >= 0)
								{
									if (!toReach[b])
									{
										continue;
									}
									if (a >= 0 && Far(a, Middle(b), sizes[b], 30f))
									{
										continue;
									}
								}
								chain.Add(new ValueTuple<float, int, int>(Apart(ShapeAt(a), ShapeAt(b)), a, b));
							}
						}
						chain.Sort((p, q) => p.Item1.CompareTo(q.Item1));
						bool put = false;
						int k = 0;
						while (true)
						{
							if (chain.Count <= 0)
							{
								goto grow;
							}
							ValueTuple<float, int, int> c = chain[Mathf.Min(k >> 2, chain.Count - 1)];
							int ca = c.Item2;
							int cb = c.Item3;
							Vector2 aim = Toward(cb, new Vector2(w.x + w.width * 0.5f, w.y + w.height * 0.5f));
							Vector2 pA = Toward(ca, aim);
							Vector2 pB = Toward(cb, pA);
							float turn = Mathf.Atan2(pB.x - pA.x, pB.y - pA.y);
							put = Place(ca, pA, turn * 57.29578f + ((float)rng.NextDouble() * 50f + -25f), false);
							if (k > 30)
							{
								break;
							}
							k++;
							if (put)
							{
								break;
							}
						}
						if (!put)
						{
							goto grow;
						}
						chained++;
						if (chained > 40)
						{
							goto grow;
						}
						Join(shapes.Count - 1);
						// A chain step doesn't count as a repair round.
						rounds--;
					}
					rounds++;
					if (rounds > 53)
					{
						goto grow;
					}
					if (added >= 18)
					{
						goto grow;
					}
				}
			}
			else
			{
				// NORMAL / DEEP END: random walk, mostly off the newest few, sometimes fresh off the start.
				int fills = howMany * 30;
				for (int t = 0; t < fills; t++)
				{
					int count = spots.Count;
					if (count >= howMany)
					{
						break;
					}
					int from;
					Vector2 at;
					float least;
					float spread;
					if (count == 0 || rng.NextDouble() < 0.1)
					{
						float left = w.x + 3f;
						float x = left + (w.x + w.width + -3f - left) * (float)rng.NextDouble();
						from = -1;
						at = new Vector2(x, w.y);
						least = -60f;
						spread = 120f;
					}
					else
					{
						if (rng.NextDouble() < 0.7)
						{
							from = rng.Next(Mathf.Max(count - 6, 0), count);
						}
						else
						{
							from = rng.Next(count);
						}
						at = Middle(from);
						least = 0f;
						spread = 360f;
					}
					Place(from, at, spread * (float)rng.NextDouble() + least, true);
				}
			}
			grow:
			// Grow from the platform furthest along until there is a way across.
			for (int step = 0; step != 60; step++)
			{
				if (spots.Count >= 81)
				{
					break;
				}
				bool[] seen = new bool[shapes.Count];
				Queue<int> queue = new Queue<int>();
				for (int i = 0; i < shapes.Count; i++)
				{
					if (Jump(start, 0.6f, shapes[i], tops[i]) <= hi + 0.01f)
					{
						seen[i] = true;
						queue.Enqueue(i);
					}
				}
				int furthest = -1;
				while (queue.Count > 0)
				{
					int at = queue.Dequeue();
					if (Jump(shapes[at], tops[at], end, 0.6f) <= hi + 0.01f)
					{
						return spots;
					}
					if (furthest < 0 || spots[at].z > spots[furthest].z)
					{
						furthest = at;
					}
					for (int j = 0; j < shapes.Count; j++)
					{
						if (seen[j])
						{
							continue;
						}
						if (Jump(shapes[at], tops[at], shapes[j], tops[j]) > hi + 0.01f)
						{
							continue;
						}
						seen[j] = true;
						queue.Enqueue(j);
					}
				}
				if (spots.Count > 79)
				{
					break;
				}
				if (furthest >= 0)
				{
					Place(furthest, Middle(furthest), 100f * (float)rng.NextDouble() + -50f, false);
				}
				else
				{
					float left = w.x + 3f;
					float x = left + (w.x + w.width + -3f - left) * (float)rng.NextDouble();
					Place(-1, new Vector2(x, w.y), 80f * (float)rng.NextDouble() + -40f, false);
				}
			}
			attempt++;
			if (spots.Count > best.Count)
			{
				best = spots;
			}
			if (attempt == 30)
			{
				break;
			}
		}
		Debug.LogWarning(string.Format("[GillaSplashLayout] no way across found in round {0}: a hall has only what it got", round));
		return best;
	}

	public static Vector2[] Corners(float x, float z, float across, float along, float yaw)
	{
		float rad = yaw * 0.017453292f;
		float sin = Mathf.Sin(rad);
		float cos = Mathf.Cos(rad);
		Vector2[] c = new Vector2[4];
		float ha = across * 0.5f;
		float hl = along * 0.5f;
		float ax = ha * cos;
		float az = -(sin * ha);
		float lx = hl * sin;
		float lz = hl * cos;
		c[0] = new Vector2(x - ax - lx, z - az - lz);
		c[1] = new Vector2(ax + x - lx, az + z - lz);
		c[2] = new Vector2(lx + (ax + x), lz + (az + z));
		c[3] = new Vector2(lx + (x - ax), lz + (z - az));
		return c;
	}

	// Distance from a point to a turned rectangle (0 inside).
	private static float PointApart(Vector2 point, Vector2 middle, float across, float along, float yaw)
	{
		float dx = point.x - middle.x;
		float rad = yaw * 0.017453292f;
		float sin = Mathf.Sin(rad);
		float cos = Mathf.Cos(rad);
		float dy = point.y - middle.y;
		float a = Mathf.Abs(dx * cos - dy * sin) - across * 0.5f;
		float b = Mathf.Abs(dx * sin + dy * cos) - along * 0.5f;
		if (b <= 0f)
		{
			b = 0f;
		}
		if (a <= 0f)
		{
			a = 0f;
		}
		return Mathf.Sqrt(a * a + b * b);
	}

	// Gap between two convex quads (0 if they overlap).
	public static float Apart(Vector2[] p, Vector2[] q)
	{
		if (!Separated(p, q) && !Separated(q, p))
		{
			return 0f;
		}
		float a = Nearest(p, q);
		float b = Nearest(q, p);
		return a < b ? a : b;
	}

	private static bool Separated(Vector2[] a, Vector2[] b)
	{
		for (int i = 0; i < 2; i++)
		{
			Vector2 axis = a[i + 1] - a[i];
			float minA = float.MaxValue;
			float maxA = float.MinValue;
			for (int k = 0; k < a.Length; k++)
			{
				float d = Vector2.Dot(axis, a[k]);
				minA = minA < d ? minA : d;
				maxA = maxA > d ? maxA : d;
			}
			float minB = float.MaxValue;
			float maxB = float.MinValue;
			for (int k = 0; k < b.Length; k++)
			{
				float d = Vector2.Dot(axis, b[k]);
				minB = minB < d ? minB : d;
				maxB = maxB > d ? maxB : d;
			}
			if (maxA < minB || maxB < minA)
			{
				return true;
			}
		}
		return false;
	}

	private static float Nearest(Vector2[] points, Vector2[] edges)
	{
		float best = float.MaxValue;
		for (int i = 0; i < points.Length; i++)
		{
			Vector2 pt = points[i];
			for (int e = 0; e != 4; e++)
			{
				Vector2 a = edges[e];
				Vector2 ab = edges[(e + 1) & 3] - a;
				Vector2 ap = pt - a;
				float t = Mathf.Clamp01((ap.x * ab.x + ap.y * ab.y) / (ab.x * ab.x + ab.y * ab.y));
				Vector2 d = a + ab * t - pt;
				float dist = Mathf.Sqrt(d.x * d.x + d.y * d.y);
				best = best < dist ? best : dist;
			}
		}
		return best;
	}

	// The radius of a shape around its middle.
	private static float SizeOf(Vector2[] shape, Vector2 middle)
	{
		float most = 0f;
		for (int i = 0; i < shape.Length; i++)
		{
			float dx = shape[i].x - middle.x;
			float dz = shape[i].y - middle.y;
			float sq = dx * dx + dz * dz;
			most = most > sq ? most : sq;
		}
		return Mathf.Sqrt(most);
	}

	// A steady -1..1 value per spot and salt (the same on every client).
	private static float Scatter(in Spot s, uint salt)
	{
		uint h = (uint)Pack(in s) * 0x9E3779B1u ^ salt * 0x85EBCA77u;
		h ^= h >> 15;
		h *= 0xC2B2AE3Du;
		return (float)(h >> 16) / 65535f * 2f + -1f;
	}

	// SKYRISE platforms sit at slightly different heights.
	public static float Lift(int style, in Spot s)
	{
		if (style == 1)
		{
			return Scatter(in s, 1u) * 0.35f;
		}
		return 0f;
	}

	// The spot's yaw; DEEP END pieces that aren't tiles are also tipped a little.
	public static Quaternion Turn(int style, in Spot s)
	{
		Quaternion q = Quaternion.Euler(0f, s.yaw, 0f);
		if (style == 2)
		{
			Kind[] kinds = DeepKinds;
			int k = s.kind < 0 ? 0 : (s.kind < kinds.Length - 1 ? s.kind : kinds.Length - 1);
			if (!kinds[k].Tiled)
			{
				q *= Quaternion.Euler(Scatter(in s, 2u) * 3.5f, 0f, Scatter(in s, 3u) * 3.5f);
			}
		}
		return q;
	}

	// x: 9 bits (quarter metres from -64), z: 11 bits (quarter metres), kind: 5 bits, yaw: 6 bits (5.625 degree steps).
	public static int Pack(in Spot s)
	{
		int x = (int)Math.Round((double)((s.x + 64f) * 4f));
		int z = (int)Math.Round((double)(s.z * 4f));
		int yaw = (int)Math.Round((double)(s.yaw / 5.625f));
		return (x & 0x1FF) | ((z & 0x7FF) << 9) | ((s.kind & 0x1F) << 20) | ((yaw & 0x3F) << 25);
	}

	public static Spot Unpack(int v)
	{
		Spot s;
		s.kind = (v >> 20) & 0x1F;
		s.x = (float)(v & 0x1FF) / 4f + -64f;
		s.z = (float)((v >> 9) & 0x7FF) / 4f;
		s.yaw = (float)((v >> 25) & 0x3F) * 5.625f;
		return s;
	}
}
