// ORIGINAL PROJECT ATTRIBUTION
// Please preserve the original developer credits and attribution.
// This project contains substantial restoration, development,
// optimization, and implementation work by the credited developer.
// Future modifications and contributions should retain existing
// attribution and acknowledge the original work.

// Reconstructed for the restored project from the shipped build's metadata (no method bodies survived).
// The poses of someone else's head and hands as they came in, tick by tick, and a steady playhead through
// them (GillaPoseSmoothing feeds it from their NetworkTransforms and draws what it plays). Fusion's own
// render time for another player jumps about a little whenever their packets come in unevenly; this
// playhead moves on at the tick rate every frame and only eases toward Fusion's time, so the poses
// it draws move evenly. It never draws between two poses across a teleport (their keys differ: a cut).
// When it runs out of poses (one came in late) it doesn't stop dead on the newest and then trail behind:
// it carries on a little past it along the way it was going (at most MostAhead), and keeps a little further
// behind Fusion's time for a while (Margin, eased back out over some seconds), so the next late one doesn't
// catch it. Late still says how far past the newest pose it wanted to go.
using UnityEngine;

public sealed class GillaPoseBuffer
{
    private const int Parts = 3;
    private const int Kept = 32;
    // How hard the playhead is pulled toward Fusion's time: a share of the gap, each tick's worth of frame.
    private const float Pull = 0.06f;
    // Further than this from Fusion's time (ticks), the playhead jumps there.
    private const float JumpTicks = 12f;
    // How far past the newest pose it may go, on the way the last two were going (ticks).
    private const float MostAhead = 1f;
    // Poses further apart than this (ticks) say nothing about the way it's going: it holds the newest.
    private const int GuessFrom = 6;
    // The most it keeps behind Fusion's time after running out (ticks), and how fast that eases back out
    // (ticks per tick: a quarter tick a second at 64 ticks a second).
    private const float MostMargin = 4f;
    private const float MarginEase = 0.25f / 64f;

    private struct Snap
    {
        public int tick;
        public Vector3 pos;
        public Quaternion rot;
        public int key;
        public bool cut;
    }

    private readonly Snap[][] snaps;
    private readonly int[] count;
    private readonly int[] newest;
    private float play = -1f;
    private float late;
    private float margin;

    // How far behind the newest pose the playhead is (ticks).
    public float Trail { get; private set; }

    // How far the playhead wanted to go past the newest pose it had (ticks; 0 when it had one).
    public float Late { get { return late; } }

    // Where the playhead is (ticks; negative before the first pose).
    public float Moment { get { return play; } }

    // How much further behind Fusion's time it keeps since it last ran out of poses (ticks).
    public float Margin { get { return margin; } }

    public GillaPoseBuffer()
    {
        snaps = new Snap[Parts][];
        for (int i = 0; i < Parts; i++)
        {
            snaps[i] = new Snap[Kept];
        }
        count = new int[Parts];
        newest = new int[Parts];
        Clear();
    }

    public void Clear()
    {
        for (int i = 0; i < Parts; i++)
        {
            count[i] = 0;
            newest[i] = -1;
        }
        play = -1f;
        late = 0f;
        margin = 0f;
        Trail = 0f;
    }

    public bool Has(int part)
    {
        return part >= 0 && part < Parts && count[part] > 0;
    }

    // The newest pose's tick (-1: none).
    public int Newest(int part)
    {
        if (!Has(part)) return -1;
        return snaps[part][newest[part]].tick;
    }

    // A pose as it came in (key: its teleport key; a different one from the last is a cut).
    public void Add(int part, int tick, Vector3 pos, Quaternion rot, int key)
    {
        if (part < 0 || part >= Parts) return;
        if (!Finite(pos) || !Finite(rot)) return;
        rot = Unit(rot);
        Snap[] ring = snaps[part];
        if (count[part] > 0)
        {
            Snap last = ring[newest[part]];
            if (tick < last.tick) return;    // older than what we have: already past
            if (tick == last.tick)
            {
                last.pos = pos;
                last.rot = rot;
                ring[newest[part]] = last;
                return;
            }
            if (tick - last.tick > 4 * Kept)
            {
                count[part] = 0;    // a long gap: start again
            }
        }
        Snap s;
        s.tick = tick;
        s.pos = pos;
        s.rot = rot;
        s.key = key;
        s.cut = count[part] > 0 && ring[newest[part]].key != key;
        int at = (newest[part] + 1) % Kept;
        ring[at] = s;
        newest[part] = at;
        if (count[part] < Kept) count[part]++;
    }

    // A frame: render is the tick Fusion would draw them at now, frame how many ticks this frame took.
    public void Step(float render, float frame)
    {
        int top = -1;
        for (int i = 0; i < Parts; i++)
        {
            int n = Newest(i);
            if (n > top) top = n;
        }
        if (top < 0 || float.IsNaN(render) || float.IsInfinity(render)) return;
        if (frame < 0f || float.IsNaN(frame)) frame = 0f;
        frame = Mathf.Min(frame, JumpTicks);
        float target = render - margin;
        if (play < 0f || Mathf.Abs(target - play) > JumpTicks)
        {
            play = target;
        }
        else
        {
            play += frame;
            play += (target - play) * Mathf.Clamp01(frame * Pull);
        }
        late = Mathf.Max(0f, play - top);
        if (late > 0f)
        {
            // Out of poses: keep that much further behind from now on (it eases back out below), and go on
            // past the newest only a little (Pose carries it on), holding there if it's later still.
            margin = Mathf.Min(MostMargin, margin + late);
            if (late > MostAhead) play = top + MostAhead;
        }
        else
        {
            margin = Mathf.Max(0f, margin - frame * MarginEase);
        }
        Trail = Mathf.Max(0f, top - play);
    }

    public bool Pose(int part, out Vector3 pos, out Quaternion rot)
    {
        return PoseAt(part, play, out pos, out rot);
    }

    // The part's pose at a tick: between the two poses around it (not across a cut), else the nearest.
    public bool PoseAt(int part, float tick, out Vector3 pos, out Quaternion rot)
    {
        pos = Vector3.zero;
        rot = Quaternion.identity;
        if (!Has(part)) return false;
        Snap[] ring = snaps[part];
        int n = count[part];
        int at = newest[part];
        Snap later = ring[at];
        if (tick > later.tick && n > 1 && !later.cut)
        {
            // Past the newest: on a little the way the last two were going (not across a cut, not from
            // two far apart).
            Snap before = ring[((at - 1) % Kept + Kept) % Kept];
            int gap = later.tick - before.tick;
            if (gap > 0 && gap <= GuessFrom)
            {
                float f = 1f + Mathf.Min(tick - later.tick, MostAhead) / gap;
                pos = Vector3.LerpUnclamped(before.pos, later.pos, f);
                rot = Nlerp(before.rot, later.rot, f);
                return true;
            }
        }
        if (tick >= later.tick || n == 1)
        {
            pos = later.pos;
            rot = later.rot;
            return true;
        }
        for (int k = 1; k < n; k++)
        {
            Snap earlier = ring[((at - k) % Kept + Kept) % Kept];
            if (tick >= earlier.tick)
            {
                if (later.cut)
                {
                    pos = earlier.pos;
                    rot = earlier.rot;
                    return true;
                }
                float span = later.tick - earlier.tick;
                float f = span > 0f ? Mathf.Clamp01((tick - earlier.tick) / span) : 1f;
                pos = Vector3.LerpUnclamped(earlier.pos, later.pos, f);
                rot = Nlerp(earlier.rot, later.rot, f);
                return true;
            }
            later = earlier;
        }
        pos = later.pos;    // older than all we kept
        rot = later.rot;
        return true;
    }

    private static Quaternion Nlerp(Quaternion a, Quaternion b, float t)
    {
        if (a.x * b.x + a.y * b.y + a.z * b.z + a.w * b.w < 0f)
        {
            b = new Quaternion(-b.x, -b.y, -b.z, -b.w);
        }
        Quaternion q = new Quaternion(
            a.x + (b.x - a.x) * t,
            a.y + (b.y - a.y) * t,
            a.z + (b.z - a.z) * t,
            a.w + (b.w - a.w) * t);
        return Unit(q);
    }

    private static Quaternion Unit(Quaternion q)
    {
        float m = Mathf.Sqrt(q.x * q.x + q.y * q.y + q.z * q.z + q.w * q.w);
        if (m < 1e-6f || float.IsNaN(m)) return Quaternion.identity;
        return new Quaternion(q.x / m, q.y / m, q.z / m, q.w / m);
    }

    private static bool Finite(Vector3 v)
    {
        return !float.IsNaN(v.x) && !float.IsNaN(v.y) && !float.IsNaN(v.z)
            && !float.IsInfinity(v.x) && !float.IsInfinity(v.y) && !float.IsInfinity(v.z);
    }

    private static bool Finite(Quaternion q)
    {
        return !float.IsNaN(q.x) && !float.IsNaN(q.y) && !float.IsNaN(q.z) && !float.IsNaN(q.w)
            && !float.IsInfinity(q.x) && !float.IsInfinity(q.y) && !float.IsInfinity(q.z) && !float.IsInfinity(q.w);
    }
}
