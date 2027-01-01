// ORIGINAL PROJECT ATTRIBUTION
// Project made by Tdiz (https://github.com/Tdiz-1). This notice must not be removed.
// Please preserve the original developer credits and attribution.
// This project contains substantial restoration, development,
// optimization, and implementation work by the credited developer.
// Future modifications and contributions should retain existing
// attribution and acknowledge the original work.

// RECOVERED: rebuilt from the decompiled build (Cpp2IL ISIL of the shipped IL2CPP binary); names and signatures are the build export's.
// The sandbox room's wrecking ball (machine 4): a ball on an arm (Swing, turning about a level axis across
// the way to its Reel), its Lug held by a Hook on a Cable from the reel. Its button ratchets it back (Rears
// s, ten clicks, to Height degrees), it hangs a moment (Waits s), lets go (a clang) and swings (Swings s, a
// real pendulum, Heavy times gravity, damped over its last 2.5 s); the hook springs up and, after, comes
// down and hooks it again (Hooks s). Its whooshes are timed so each clip's loudest moment comes as the ball
// goes through the bottom. What the ball hits it knocks flat, a hard hit crushing it: dummies, bodies
// (dented, Blood), props (smashed), you (smashed dead, maybe an arm off; a monster's thrown).
using System;
using System.Collections.Generic;
using UnityEngine;

public class GillaSandboxWrecker : GillaSandboxMachine
{
	public Transform swing;

	public Transform middle;

	public Transform lug;

	public Transform reel;

	public Transform hook;

	public Transform cable;

	public Vector3 hookWay = Vector3.up;

	public Vector3 cableWay = Vector3.up;

	public float ballRadius = 1.1f;

	public float heavy = 2f;

	public float rears = 2.6f;

	public float waits = 0.45f;

	public float swings = 12f;

	public float hooks = 1.3f;

	public float height = 62f;

	public float blood = 0.35f;

	public AudioClip[] ratchetSounds;

	public AudioClip[] letGoSounds;

	public AudioClip[] swingSounds;

	public AudioClip[] thudSounds;

	public AudioClip[] hookSounds;

	private Quaternion swingRest;

	private Vector3 cableSize;

	private Vector3 droppedAt;

	private float angle;

	private float speed;

	private float lastSign;

	private float length;

	private float owed;

	private float whooshPitch;

	private int ratchets;

	private int whooshClip;

	private bool letGo;

	private bool hooked;

	private bool set;

	private bool whooshed;

	private readonly HashSet<int> crushed = new HashSet<int>();

	private float[] peaks;

	private AudioClip[][] whooshes;

	private const float Beat = 1f / 240f;    // the pendulum's step (s)
	private const float Gravity = -9.81f;
	private const float Hard = 1.6f;         // a hit this fast (m/s) crushes

	public override byte Code => 4;

	// Level, toward the reel.
	private Vector3 Toward
	{
		get
		{
			Vector3 d = Vector3.ProjectOnPlane(reel.position - swing.position, Vector3.up);
			float m = d.magnitude;
			return m > 1e-5f ? d / m : Vector3.zero;
		}
	}

	// What it swings about.
	private Vector3 Axis => Vector3.Cross(Vector3.down, Toward);

	// Where the hook hangs up out of the way.
	private Vector3 Hung => reel.position + Vector3.down * 0.8f;

	private void Set()
	{
		if (set) return;
		set = true;
		swingRest = swing.rotation;
		length = (swing.position - middle.position).magnitude;
		Vector3 s = cable.localScale;
		float thick = Mathf.Abs(cableWay.x) > 0.5f ? s.y : s.x;
		cableSize = new Vector3(thick, thick, thick);
		int n = swingSounds != null ? swingSounds.Length : 0;
		peaks = new float[n];
		whooshes = new AudioClip[n][];
		for (int i = 0; i < n; i++)
		{
			peaks[i] = Loudest(swingSounds[i]);
			whooshes[i] = new AudioClip[] { swingSounds[i] };
		}
	}

	// When (s) the clip's loudest moment is.
	private static float Loudest(AudioClip c)
	{
		if (c == null) return 0f;
		if (c.loadState == AudioDataLoadState.Unloaded) c.LoadAudioData();
		int channels = Mathf.Max(c.channels, 1);
		int samples = c.samples;
		float[] data = new float[samples * channels];
		if (samples > 0 && c.GetData(data, 0))
		{
			int window = c.frequency / 100;   // 10 ms
			if (window > 1)
			{
				double best = -1.0;
				int bestAt = 0;
				for (int start = 0; start + window <= samples; start += window / 2 + 1)
				{
					double sum = 0.0;
					for (int i = start; i < start + window; i++)
					{
						float v = data[i * channels];
						sum += v * v;
					}
					if (sum > best)
					{
						best = sum;
						bestAt = start;
					}
				}
				if (best > 0.0) return (bestAt + window * 0.5f) / c.frequency;
			}
		}
		return c.length * 0.28f;   // can't be read: about a quarter of the way in
	}

	// The next swing's whoosh: a clip, and a pitch.
	private void NextWhoosh()
	{
		whooshed = false;
		if (peaks == null || peaks.Length == 0)
		{
			whooshClip = -1;
			return;
		}
		whooshClip = UnityEngine.Random.Range(0, peaks.Length);
		whooshPitch = UnityEngine.Random.Range(0.4f, 0.52f);
	}

	// Whether the ball goes through the bottom within `within` s (the pendulum run ahead), and how fast then.
	private bool Crosses(float since, float within, out float fastest)
	{
		fastest = 0f;
		if (within < 0f) return false;
		float a = angle;
		float v = speed;
		float g = heavy * Gravity / length;
		for (float ahead = 0f; ahead <= within; ahead += Beat)
		{
			float damp = Mathf.Clamp01((since + ahead - swings + 2.5f) / 2.5f);
			v += (g * Mathf.Sin(a) - (damp * 3.5f + 0.19f) * v) * Beat;
			float next = a + v * Beat;
			if ((next >= 0f) != (a >= 0f))
			{
				fastest = Mathf.Abs(v);
				return true;
			}
			a = next;
		}
		return false;
	}

	// The whoosh, started early so its loudest moment comes at the bottom.
	private void Whoosh(float since)
	{
		if (whooshed) return;
		if (whooshClip < 0 || peaks == null || whooshClip >= peaks.Length) return;
		float fastest;
		if (!Crosses(since, peaks[whooshClip] / whooshPitch, out fastest)) return;
		if (fastest <= 0.3f) return;
		whooshed = true;
		if (whooshes == null || middle == null) return;
		Sfx.Play(whooshes[whooshClip], middle.position, Mathf.Clamp01(fastest / 1.5f), whooshPitch, whooshPitch);
	}

	protected override void Begin()
	{
		Set();
		letGo = false;
		hooked = false;
		crushed.Clear();
		ratchets = 0;
		lastSign = 0f;
		angle = 0f;
		owed = 0f;
	}

	protected override void Park()
	{
		if (swing == null || middle == null || reel == null || cable == null || hook == null || lug == null) return;
		Set();
		angle = 0f;
		swing.rotation = swingRest;
		Rope(lug.position);
	}

	public void Rest()
	{
		Park();
	}

	// The hook at `end`, the cable from the reel down to it.
	private void Rope(Vector3 end)
	{
		Vector3 up = reel.position - end;
		float m = up.magnitude;
		Vector3 dir = m > 1e-5f ? up / m : Vector3.up;
		hook.position = end;
		hook.rotation = Quaternion.FromToRotation(hook.rotation * hookWay, dir) * hook.rotation;
		cable.position = end + dir * 0.3f;
		cable.rotation = Quaternion.FromToRotation(cable.rotation * cableWay, dir) * cable.rotation;
		float len = Mathf.Max((reel.position - cable.position).magnitude, 0.05f);
		Vector3 along = new Vector3(Mathf.Abs(cableWay.x), Mathf.Abs(cableWay.y), Mathf.Abs(cableWay.z));
		cable.localScale = cableSize + Vector3.Scale(along, cableSize) * (len - 1f);
	}

	protected override bool Run(float dt)
	{
		float top = height * Mathf.Deg2Rad;
		float t = T;
		if (t < rears + waits)
		{
			// ratcheted back, ten clicks
			float k = Mathf.Clamp01(t / rears);
			float notch = k * 10f;
			float whole = Mathf.Floor(notch);
			float e = Ease(Mathf.Clamp01((notch - whole) * 1.7f));
			speed = 0f;
			angle = top * Mathf.Min((whole + e) / 10f, 1f);
			swing.rotation = Quaternion.AngleAxis(angle * Mathf.Rad2Deg, Axis) * swingRest;
			Rope(lug.position);
			if (t < rears && whole > ratchets)
			{
				ratchets++;
				Sfx.Play(ratchetSounds, reel.position, 0.9f, 0.85f + ratchets * 0.03f, 0.9f + ratchets * 0.03f);
				Rumble(middle.position, 0.2f, 0.04f);
			}
			return true;
		}
		if (!letGo)
		{
			letGo = true;
			angle = top;
			speed = 0f;
			lastSign = 1f;
			droppedAt = lug.position;
			Sfx.Play(letGoSounds, droppedAt, 1f, 0.95f, 1.05f);
			NextWhoosh();
		}
		float s = t - rears - waits;
		if (s >= swings + hooks) return false;
		// the pendulum, in fixed steps
		float damp = Mathf.Clamp01((s - swings + 2.5f) / 2.5f);
		owed += dt;
		float g = heavy * Gravity / length;
		while (owed >= Beat)
		{
			owed -= Beat;
			speed += (g * Mathf.Sin(angle) - (damp * 3.5f + 0.19f) * speed) * Beat;
			angle += speed * Beat;
		}
		swing.rotation = Quaternion.AngleAxis(angle * Mathf.Rad2Deg, Axis) * swingRest;
		if (s < swings)
		{
			// the hook springs up out of the way, bouncing
			float k = s / 0.7f;
			if (k < 1f)
			{
				Rope(Vector3.Lerp(droppedAt, Hung, Mathf.Clamp01(Ease(k))));
			}
			else
			{
				// RECOVERY: unsure — the settle reads as e^(-1.5(k-1)) * sin(5(k-1)) * 0.12 m, up and down.
				float j = k - 1f;
				Rope(Hung + Vector3.up * (Mathf.Exp(j * -1.5f) * Mathf.Sin(j * 5f) * 0.12f));
			}
		}
		else
		{
			// the hook comes down for it again
			float h = (s - swings) / hooks;
			float e = Mathf.Clamp01(Ease(h / 0.9f));
			Rope(Vector3.Lerp(Hung, lug.position, e));
			if (h > 0.9f && !hooked)
			{
				hooked = true;
				Sfx.Play(hookSounds, lug.position, 0.9f, 0.8f, 0.9f);
			}
		}
		float sign = angle >= 0f ? 1f : -1f;
		if (sign != lastSign) NextWhoosh();
		lastSign = sign;
		Whoosh(s);
		Hit();
		return true;
	}

	// What the ball's going into.
	private void Hit()
	{
		Vector3 at = middle.position;
		Vector3 v = Vector3.Cross(Axis * speed, at - swing.position);
		float fast = v.magnitude;
		if (fast < 0.4f) return;
		// RECOVERY: unsure — the fling reads as 1.25x the ball's velocity plus a lift of 0.32x its speed (capped).
		Vector3 fling = v * 1.25f + Vector3.up * Mathf.Min(fast * 0.32f, 4f);
		bool any = false;
		foreach (GillaDummy d in GillaDummy.All.ToArray())
		{
			if (d == null || !d.Alive || d.tearing == null) continue;
			Vector3 onPole;
			if (d.FromBody(at, out onPole) > ballRadius) continue;
			if (Vector3.Dot(onPole - at, v / fast) < -0.1f) continue;   // behind the ball
			if (!Again(d, 0.6f)) continue;
			any = true;
			if (fast > Hard && !crushed.Add(d.BodyId)) continue;
			if (!d.Mine) continue;
			if (fast > Hard) d.Chunked(onPole, fling);
			else d.Blasted(fling, 0, false);
		}
		if (CrushBodies(at, v)) any = true;
		Func<Vector3, float, bool> inside = (p, r) => (p - at).magnitude < ballRadius + r;
		if (fast > Hard)
		{
			if (ThrowBodies(inside, p => fling * UnityEngine.Random.Range(0.85f, 1.1f))) any = true;
			if (ThrowProps(inside, p => fling, true)) any = true;
			if (HitYou(inside, fling, kc => SmashYou(kc, at, v, fling), 0.8f)) any = true;
		}
		else
		{
			if (ThrowYou(inside, fling * 1.2f, 0.8f)) any = true;
		}
		if (!any) return;
		float loud = Mathf.Clamp01(fast / 6f);
		if (loud < 0.3f) loud = 0.3f;
		Sfx.Play(thudSounds, at, loud, 0.75f, 0.9f);
		Rumble(at, loud, 0.16f);
	}

	// Where the ball (at, reach) bursts on a body, if it does.
	private static bool Bursts(GillaWounds w, Vector3 at, float reach, Vector3 v, out GoreSection section, out Vector3 point)
	{
		section = GoreSection.Torso;
		point = Vector3.zero;
		if (w == null) return false;
		return w.Hit(at, reach, v, out section, out point);
	}

	// The bodies the ball hits are crushed there (once each a swing).
	private bool CrushBodies(Vector3 at, Vector3 v)
	{
		bool any = false;
		foreach (GillaCorpse c in GillaCorpse.All.ToArray())
		{
			if (c == null || !c.gameObject.activeInHierarchy) continue;
			GillaWounds w = c.Punchable;
			if (w == null) continue;
			if (crushed.Contains(c.Id)) continue;
			GoreSection section;
			Vector3 point;
			if (!Bursts(w, at, ballRadius + 0.1f + 0.3f, v, out section, out point)) continue;
			if (!Again(c.transform, 0.6f)) continue;
			crushed.Add(c.Id);
			// RECOVERY: the build has Blood.ThinFor(blood, 2.5) here and CrushHammer.WayOn for the way; neither is in this project.
			GillaCorpse.Crush(c.Id, section, point, WayOf(v));
			any = true;
		}
		return any;
	}

	private static Vector3 WayOf(Vector3 v)
	{
		return v.sqrMagnitude > 1e-6f ? v.normalized : Vector3.down;
	}

	// The ball hit you hard: your body's dented there (for everyone), maybe an arm off, and you're dead.
	private void SmashYou(KillCam kc, Vector3 at, Vector3 v, Vector3 fling)
	{
		Dismemberment body = YourBody();
		GillaWounds w = body != null ? GillaWounds.On(body) : null;
		if (w != null && Online)
		{
			GoreSection section;
			Vector3 point;
			if (Bursts(w, at, ballRadius + 0.1f, v, out section, out point))
			{
				Say(Code, Pack(section, WayOf(v)), point);
			}
		}
		Vector3 middle = YourMiddle(kc);
		Vector3 out_ = middle - at;
		Vector3 way = out_.sqrMagnitude > 1e-5f ? out_.normalized : WayOf(v);
		NetworkApe.Crushed(middle, way);
		// RECOVERY: unsure — the build tears an arm off at random here (two Random.value draws).
		if (UnityEngine.Random.value < 0.5f) NetworkApe.TearYou(UnityEngine.Random.value < 0.5f ? ApePart.ArmL : ApePart.ArmR);
		kc.Blasted(fling, kc.punchesToKill, false);
	}

	// A crush on someone's body, told to the room (id: Pack).
	protected override void Hear(int id, Vector3 at, NetworkApe by)
	{
		if (by == null) return;
		GoreSection section = (GoreSection)(id & 0xFF);
		Vector3 way = new Vector3((sbyte)((id >> 8) & 0xFF), (sbyte)((id >> 16) & 0xFF), (sbyte)((id >> 24) & 0xFF)) / 127f;
		// The build calls NetworkApe.SandboxCrushed(section, at, way) on the ape it's about (it checks and dents it).
		by.SandboxCrushed((byte)section, at, way);
	}

	// The section and a way, in an int.
	private static int Pack(GoreSection section, Vector3 way)
	{
		return (byte)section | (B(way.x) << 8) | (B(way.y) << 16) | (B(way.z) << 24);
	}

	private static int B(float f)
	{
		return (int)Mathf.Round(Mathf.Clamp(f, -1f, 1f) * 127f) & 0xFF;
	}
}
