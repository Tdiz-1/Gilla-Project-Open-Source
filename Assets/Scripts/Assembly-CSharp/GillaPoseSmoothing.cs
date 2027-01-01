// ORIGINAL PROJECT ATTRIBUTION
// Project made by Tdiz (https://github.com/Tdiz-1). This notice must not be removed.
// Please preserve the original developer credits and attribution.
// This project contains substantial restoration, development,
// optimization, and implementation work by the credited developer.
// Future modifications and contributions should retain existing
// attribution and acknowledge the original work.

// Rebuilt from the decompiled build (IL2CPP, cpp2il ISIL and ARM64) -- not the original source.
// Someone else's ape, drawn smoothly: once a frame (NetworkApe.Render calls DrawNow, LateUpdate catches the
// rest) it takes the two pose-word snapshots Fusion is drawing between (NetworkApe.PoseMoments), feeds them to a
// GillaPoseBuffer and puts their head and hands where it says. With On, the buffer trails a little behind the
// newest pose on its own steady clock (at most 8 ticks, 2 while they hunt you or you hunt them) so uneven packets
// don't make them twitch. With no snapshots at all, the head and hands ease toward their newest pose words.
// Added to each remote NetworkApe (NetworkApe.Spawned: For).
using System;
using Fusion;
using UnityEngine;

[DefaultExecutionOrder(84)]
public class GillaPoseSmoothing : MonoBehaviour
{
	public struct Moments
	{
		public bool ok;
		public GillaPoseCodec.Words from;
		public GillaPoseCodec.Words to;
		public int fromTick;
		public int toTick;
		public float alpha;
		// The local clock, in ticks (the runner's remote render time).
		public float clock;
		// A tick, in seconds.
		public float tick;
	}

	// Whether the trailing playhead is used at all (else they're drawn at Fusion's own moment).
	public static bool On = true;

	// Editor tests hand in their own moments here (then only LateUpdate draws).
	public Func<Moments> TestMoments;

	private NetworkApe ape;
	private readonly Transform[] parts = new Transform[3];
	private readonly GillaPoseBuffer poses = new GillaPoseBuffer();
	private bool easedSaid;
	private float mostLate;
	private float mostTrail;
	private float nextSay;
	private bool drawing;
	private int drawnFrame = -1;
	private float noMomentsFor;

	// How far behind the clock they're drawn (ticks).
	public float Trail
	{
		get { return poses.Trail; }
	}

	// They've been drawn from their newest pose words alone at some point.
	public bool Eased
	{
		get { return easedSaid; }
	}

	// The tick they're drawn at.
	public float Moment
	{
		get { return poses.DrawnMoment; }
	}

	// They're drawn from the buffer this frame, at a known tick.
	public bool Drawing
	{
		get { return drawing && !float.IsNaN(poses.DrawnMoment); }
	}

	// One of us is the monster and the other isn't: draw them closer to now.
	private bool Hunting
	{
		get { return ape != null && (MonsterPlayer.IsMonster ^ ape.IsMonster); }
	}

	public static GillaPoseSmoothing For(NetworkApe ape)
	{
		if (ape == null || ape.head == null || ape.leftHand == null || ape.rightHand == null)
		{
			return null;
		}
		GillaPoseSmoothing s = ape.gameObject.AddComponent<GillaPoseSmoothing>();
		s.ape = ape;
		s.parts[0] = ape.head;
		s.parts[1] = ape.leftHand;
		s.parts[2] = ape.rightHand;
		s.nextSay = Time.time + 30f;
		return s;
	}

	// NetworkApe.Render: draw them now, before what follows their head and hands.
	public void DrawNow()
	{
		if (TestMoments != null)
		{
			return;
		}
		FrameOnce();
	}

	private void LateUpdate()
	{
		FrameOnce();
	}

	private void FrameOnce()
	{
		if (ape == null || drawnFrame == Time.frameCount)
		{
			return;
		}
		Moments m = default;
		if (TestMoments != null)
		{
			m = TestMoments();
		}
		else
		{
			try
			{
				NetworkObject o = ape.Object;
				if (o == null || !o.Runner || !o.Runner.Exists(o))
				{
					return;
				}
				// RECOVERY: unsure — the build calls a NetworkObject check here (skipped by a flag bit) and stops when
				// it's true; read as our own state authority (our own ape isn't smoothed).
				if (o.HasStateAuthority)
				{
					return;
				}
				NetworkRunner runner = ape.Runner;
				if (runner == null || !runner.IsRunning)
				{
					return;
				}
				float tick = runner.DeltaTime;
				if (!(tick > 0f))
				{
					return;
				}
				m.tick = tick;
				m.clock = runner.RemoteRenderTime / tick;
				m.ok = ape.PoseMoments(out m.from, out m.fromTick, out m.to, out m.toTick, out m.alpha);
			}
			catch (Exception e)
			{
				m.ok = false;
				SayEased(e.GetType().Name + ": " + e.Message);
			}
		}
		drawnFrame = Time.frameCount;
		drawing = m.ok;
		if (m.ok)
		{
			noMomentsFor = 0f;
			Draw(in m);
			return;
		}
		if (TestMoments != null)
		{
			return;
		}
		// No snapshots: ease toward their newest pose words.
		try
		{
			GillaPoseCodec.Words words = ape.PoseNow;
			Ease(in words);
		}
		catch (Exception e)
		{
			SayEased(e.GetType().Name + ": " + e.Message);
		}
		noMomentsFor += Time.unscaledDeltaTime;
		float sayAfter = 2f;
		if (noMomentsFor > sayAfter)
		{
			SayEased("none of Fusion's snapshots of them for " + sayAfter.ToString("0") + " s");
		}
	}

	private void Draw(in Moments m)
	{
		float frame = 0f;
		if (m.tick > 0f)
		{
			frame = Time.deltaTime / m.tick;
		}
		bool trail = On && m.tick > 0f;
		float most = Hunting ? 2f : 8f;
		poses.Frame(in m.from, m.fromTick, in m.to, m.toTick, m.alpha, m.clock, frame, trail, most);
		for (int i = 0; i < 3; i++)
		{
			if (parts[i] != null && poses.PoseAt(i, poses.DrawnMoment, out Vector3 pos, out Quaternion rot))
			{
				parts[i].SetPositionAndRotation(pos, rot);
			}
		}
		if (!poses.Trailing)
		{
			return;
		}
		mostLate = mostLate > poses.Late ? mostLate : poses.Late;
		mostTrail = mostTrail > poses.Trail ? mostTrail : poses.Trail;
		if (Time.time < nextSay)
		{
			return;
		}
		if (mostTrail > 0.05f)
		{
			Debug.Log(string.Format("[GillaPoseSmoothing] {0}: their data up to {1:0} ms late lately, drawn up to {2:0} ms behind to keep them smooth",
				ape.name, mostLate * m.tick * 1000f, mostTrail * m.tick * 1000f));
		}
		mostLate = 0f;
		mostTrail = 0f;
		nextSay = Time.time + 30f;
	}

	// No snapshots: the head and hands ease toward the newest pose words (18 per second).
	private void Ease(in GillaPoseCodec.Words words)
	{
		GillaPoseCodec.Decode(in words, out Vector3 head, out Quaternion headTurn, out Vector3 left, out Quaternion leftTurn, out Vector3 right, out Quaternion rightTurn);
		float t = 1f - Mathf.Exp(Mathf.Min(Time.deltaTime, 0.1f) * -18f);
		EasePart(parts[0], head, headTurn, t);
		EasePart(parts[1], left, leftTurn, t);
		EasePart(parts[2], right, rightTurn, t);
	}

	private static void EasePart(Transform part, Vector3 at, Quaternion turn, float t)
	{
		if (part == null)
		{
			return;
		}
		// Further than 1.5 m: straight there.
		if ((part.position - at).sqrMagnitude > 2.25f)
		{
			part.SetPositionAndRotation(at, turn);
			return;
		}
		Vector3 now = part.position;
		Vector3 pos = now + (at - now) * Mathf.Clamp01(t);
		part.SetPositionAndRotation(pos, Quaternion.Slerp(part.rotation, turn, t));
	}

	// Said once: they're drawn from their newest pose words alone.
	private void SayEased(string why)
	{
		if (easedSaid)
		{
			return;
		}
		easedSaid = true;
		UnityEngine.Object who = ape != null ? (UnityEngine.Object)ape : this;
		Debug.LogWarning("[GillaPoseSmoothing] " + who.name + ": drawn from their newest numbers alone (" + why + ")");
	}
}
