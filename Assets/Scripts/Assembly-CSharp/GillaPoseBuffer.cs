// ORIGINAL PROJECT ATTRIBUTION
// Project made by Tdiz (https://github.com/Tdiz-1). This notice must not be removed.
// Please preserve the original developer credits and attribution.
// This project contains substantial restoration, development,
// optimization, and implementation work by the credited developer.
// Future modifications and contributions should retain existing
// attribution and acknowledge the original work.

// Rebuilt from the decompiled build (IL2CPP, cpp2il ISIL and ARM64) -- not the original source.
// The poses of someone else's head and hands (parts 0, 1, 2) as they came in, tick by tick: the last 64 of each.
// GillaPoseSmoothing feeds it the two pose-word snapshots Fusion is drawing between (Frame) and draws what it
// gives back. Without trailing, a part is drawn at Fusion's own moment between those snapshots. With trailing,
// a playhead follows the local clock minus an eased offset, runs at 0.9x..1.1x to keep a little behind the
// newest pose when poses came in late, and never runs past the newest one, so uneven packets don't twitch.
// Two poses with different teleport keys, or too far apart, are a cut: never drawn between.
using UnityEngine;

public sealed class GillaPoseBuffer
{
	private struct Snap
	{
		public int tick;
		public Vector3 pos;
		public Quaternion rot;
		public int key;
		public bool cut;
	}

	private const int Parts = 3;
	private const int Kept = 64;

	private readonly Snap[][] snaps;
	private readonly int[] count;
	private readonly int[] newest;
	// The trailing playhead (ticks; NaN until it starts).
	private float play;
	// How late the poses came in lately (ticks past the newest the clock was; eases down).
	private float late;
	// The local clock minus Fusion's moment, eased.
	private float offset;
	// Fusion's own moment between the two snapshots (ticks).
	private float moment;
	private bool offsetKnown;
	private bool trailing;

	// How far behind the clock the playhead is (ticks).
	public float Trail { get; private set; }

	public float Late
	{
		get { return late; }
	}

	public float Moment
	{
		get { return play; }
	}

	public bool Trailing
	{
		get { return trailing; }
	}

	// The moment the parts are drawn at: the playhead when trailing, else Fusion's moment.
	public float DrawnMoment
	{
		get { return trailing ? play : moment; }
	}

	public GillaPoseBuffer()
	{
		snaps = new Snap[Parts][];
		count = new int[Parts];
		newest = new int[Parts];
		moment = float.NaN;
		play = float.NaN;
		late = float.NegativeInfinity;
		for (int i = 0; i < Parts; i++)
		{
			snaps[i] = new Snap[Kept];
		}
	}

	public void Clear()
	{
		for (int i = 0; i < count.Length && i < Parts; i++)
		{
			count[i] = 0;
		}
		Trail = 0f;
		moment = float.NaN;
		offsetKnown = false;
		trailing = false;
		play = float.NaN;
		late = float.NegativeInfinity;
	}

	public bool Has(int part)
	{
		return count[part] > 0;
	}

	// The newest pose's tick (int.MinValue: none).
	public int Newest(int part)
	{
		if (count[part] < 1)
		{
			return int.MinValue;
		}
		return snaps[part][newest[part]].tick;
	}

	// A pose as it came in. key: its teleport key; a different key from the last, or a jump further than 1.5 m
	// (40 m when keyed: it came from the pose words, which carry their own key), is a cut.
	public void Add(int part, int tick, Vector3 pos, Quaternion rot, int key, bool keyed = false)
	{
		if (!Finite(pos) || !Finite(rot))
		{
			return;
		}
		rot = Unit(rot);
		Snap[] ring = snaps[part];
		bool cut;
		int at;
		if (count[part] < 1)
		{
			cut = false;
			at = 0;
		}
		else
		{
			int was = newest[part];
			Snap last = ring[was];
			if (last.tick >= tick)
			{
				return;
			}
			if (last.key != key)
			{
				cut = true;
			}
			else
			{
				cut = (pos - last.pos).sqrMagnitude > (keyed ? 1600f : 2.25f);
			}
			at = (was + 1) % Kept;
		}
		Snap s;
		s.tick = tick;
		s.pos = pos;
		s.rot = rot;
		s.key = key;
		s.cut = cut;
		ring[at] = s;
		newest[part] = at;
		if (count[part] <= Kept - 1)
		{
			count[part]++;
		}
	}

	// A frame of the trailing playhead. render: the moment the clock says to draw at; frame: this frame in ticks;
	// most: the most it keeps behind the clock when poses come in late (ticks, at most 8).
	public void Step(float render, float frame, float most = 8f)
	{
		if (count[0] == 0 || float.IsNaN(render) || float.IsInfinity(render))
		{
			return;
		}
		float top = Newest(0);
		float f = frame < 0f ? 0f : frame;
		// Late eases down 0.03 a tick, and jumps up to how far the clock is past the newest pose.
		late = Mathf.Max(render - top, late + f * -0.03f);
		float lag = 0f;
		if (late > 0f)
		{
			lag = Mathf.Min(Mathf.Clamp(most, 0f, 8f), late + 0.75f);
		}
		float next;
		if (float.IsNaN(play) || play > render + 1f || render - play > 16f)
		{
			next = Mathf.Min(top, render);
		}
		else
		{
			// Run a little fast or slow (0.9x .. 1.1x) toward lag behind the clock.
			float speed = Mathf.Clamp((render - play - lag) * 0.08f + 1f, 0.9f, 1.1f);
			next = play + f * speed;
		}
		play = Mathf.Min(next, Mathf.Min(top, render));
		Trail = render - play;
	}

	public bool Pose(int part, out Vector3 pos, out Quaternion rot)
	{
		return PoseAt(part, play, out pos, out rot);
	}

	// The part's pose at a tick: between the two poses around it (not across a cut), else the nearest one.
	public bool PoseAt(int part, float tick, out Vector3 pos, out Quaternion rot)
	{
		pos = Vector3.zero;
		rot = Quaternion.identity;
		int n = count[part];
		if (n == 0 || float.IsNaN(tick))
		{
			return false;
		}
		Snap[] ring = snaps[part];
		int at = newest[part];
		Snap later = ring[at];
		if (n == 1 || later.tick <= tick)
		{
			pos = later.pos;
			rot = later.rot;
			return true;
		}
		for (int k = 1; k < n; k++)
		{
			Snap earlier = ring[(at - k + Kept) % Kept];
			if (earlier.tick <= tick)
			{
				if (later.cut)
				{
					pos = earlier.pos;
					rot = earlier.rot;
					return true;
				}
				int span = later.tick - earlier.tick;
				float t = (tick - earlier.tick) / (span > 1 ? span : 1);
				pos = earlier.pos + (later.pos - earlier.pos) * t;
				rot = Nlerp(earlier.rot, later.rot, t);
				return true;
			}
			later = earlier;
		}
		// Older than all it kept: the oldest.
		pos = later.pos;
		rot = later.rot;
		return true;
	}

	// The two pose-word snapshots Fusion draws between this frame. clock: the local tick clock; trail: use the
	// trailing playhead (else Fusion's own moment is drawn).
	public void Frame(in GillaPoseCodec.Words from, int fromTick, in GillaPoseCodec.Words to, int toTick, float alpha, float clock, float frame, bool trail, float most = 8f)
	{
		Take(in from, fromTick);
		Take(in to, toTick);
		float m;
		if (toTick - fromTick > 0)
		{
			m = fromTick + Mathf.Clamp01(alpha) * (toTick - fromTick);
		}
		else
		{
			m = toTick;
		}
		moment = m;
		// Learn the clock's offset only mid-way between two snapshots.
		if (toTick > fromTick && alpha > 0.02f && alpha < 0.98f)
		{
			if (offsetKnown)
			{
				offset += (clock - m - offset) * 0.1f;
			}
			else
			{
				offset = clock - m;
			}
			offsetKnown = true;
		}
		if (!trail)
		{
			trailing = false;
			return;
		}
		trailing = offsetKnown;
		if (offsetKnown)
		{
			Step(clock - offset, frame, most);
		}
	}

	// A snapshot's pose words into the three parts (once per tick).
	public void Take(in GillaPoseCodec.Words words, int tick)
	{
		if (Newest(0) >= tick)
		{
			return;
		}
		GillaPoseCodec.Decode(in words, out Vector3 head, out Quaternion headTurn, out Vector3 left, out Quaternion leftTurn, out Vector3 right, out Quaternion rightTurn);
		int key = GillaPoseCodec.KeyOf(words.cell);
		Add(0, tick, head, headTurn, key, true);
		Add(1, tick, left, leftTurn, key, true);
		Add(2, tick, right, rightTurn, key, true);
	}

	// The part as it is drawn now.
	public bool Drawn(int part, out Vector3 pos, out Quaternion rot)
	{
		return PoseAt(part, trailing ? play : moment, out pos, out rot);
	}

	private static Quaternion Nlerp(Quaternion a, Quaternion b, float t)
	{
		if (a.x * b.x + a.y * b.y + a.z * b.z + a.w * b.w < 0f)
		{
			b = new Quaternion(-b.x, -b.y, -b.z, -b.w);
		}
		return Unit(new Quaternion(a.x + (b.x - a.x) * t, a.y + (b.y - a.y) * t, a.z + (b.z - a.z) * t, a.w + (b.w - a.w) * t));
	}

	private static Quaternion Unit(Quaternion q)
	{
		float m = Mathf.Sqrt(q.x * q.x + q.y * q.y + q.z * q.z + q.w * q.w);
		if (m > 1e-6f)
		{
			return new Quaternion(q.x / m, q.y / m, q.z / m, q.w / m);
		}
		return Quaternion.identity;
	}

	// Finite and within 10 km.
	private static bool Finite(Vector3 v)
	{
		float sum = v.x + v.y + v.z;
		if (float.IsNaN(sum) || float.IsInfinity(sum))
		{
			return false;
		}
		return v.x * v.x + v.y * v.y + v.z * v.z < 1e8f;
	}

	private static bool Finite(Quaternion q)
	{
		float sum = q.x + q.y + q.z + q.w;
		return !float.IsNaN(sum) && !float.IsInfinity(sum);
	}
}
