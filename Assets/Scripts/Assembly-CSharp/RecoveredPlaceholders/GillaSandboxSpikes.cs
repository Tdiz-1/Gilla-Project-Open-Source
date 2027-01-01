// ORIGINAL PROJECT ATTRIBUTION
// Project made by Tdiz (https://github.com/Tdiz-1). This notice must not be removed.
// Please preserve the original developer credits and attribution.
// This project contains substantial restoration, development,
// optimization, and implementation work by the credited developer.
// Future modifications and contributions should retain existing
// attribution and acknowledge the original work.

// RECOVERED: rebuilt from the decompiled shipped build (Cpp2IL ISIL + ARM64 of GillaSandboxSpikes); fields and signatures from the build export.
// The sandbox room's spike walls: its button sends them through a warning (a buzz, the beacon blinking fast,
// the walls shaking), shut fast (squared ease) onto whatever is between them, a hold (a little bounce after
// the slam), then slowly open again. Shut, they crush you, your dummies, corpses and props caught between
// the spike tips (each headset does its own), and while they move they keep loose bodies and props from
// passing through the walls.
using System.Collections.Generic;
using UnityEngine;

public class GillaSandboxSpikes : GillaSandboxMachine
{
	public Transform left;

	public Transform right;

	public Vector3 leftWay = Vector3.right;

	public Renderer beacon;

	public Material beaconOn;

	public Material beaconOff;

	public AudioClip[] warnSounds = new AudioClip[0];

	public AudioClip[] moveSounds = new AudioClip[0];

	public AudioClip[] slamSounds = new AudioClip[0];

	public AudioClip[] openSounds = new AudioClip[0];

	public float travel = 1.39f;

	public float gap;

	public float spike;

	public float halfLong;

	public float low = 0.2f;

	public float tall;

	public float warns;

	public float closes;

	public float holds = 1.4f;

	public float opens;

	public float blood = 0.35f;

	private static readonly Collider[] near = new Collider[128];

	private static readonly HashSet<Rigidbody> held = new HashSet<Rigidbody>();

	private Vector3 leftRest;

	private Vector3 rightRest;

	private bool rested;

	private bool slammed;

	private bool opening;

	private float shut;

	private float crushedAt;

	private float placed;

	public override byte Code => 9;

	private void Awake()
	{
		Rest();
	}

	// Where the walls stand open (once).
	private void Rest()
	{
		if (rested) return;
		if (left == null || right == null) return;
		leftRest = left.localPosition;
		rightRest = right.localPosition;
		rested = true;
	}

	protected override void Begin()
	{
		Rest();
		slammed = false;
		// RECOVERY: unsure — the ISIL shows only slammed cleared; opening sits next to it and must be cleared
		// for the open sound to play again on the next run.
		opening = false;
		shut = 0f;
		Sfx.Play(warnSounds, Middle() + Vector3.up * 1.5f, 1f, 0.95f, 1.05f);
	}

	protected override bool Run(float dt)
	{
		float t = T;
		float moved;
		if (t < warns)
		{
			// warning: a fast shake that grows
			moved = t / warns * (Mathf.Sin(t * 70f) * 0.012f);
		}
		else if (t < warns + closes)
		{
			if (shut == 0f)
			{
				Sfx.Play(moveSounds, Middle() + Vector3.up, 1f, 1.05f, 1.15f);
			}
			float k = (t - warns) / closes;
			shut = travel * (k * k);
			Place(shut);
			Squish(shut);
			Contain(placed);
			Glow(t);
			return t < warns + closes + holds + opens;
		}
		else if (t < warns + closes + holds)
		{
			if (!slammed)
			{
				slammed = true;
				shut = travel;
				Place(travel);
				Squish(shut);
				Vector3 at = Middle() + Vector3.up;
				Sfx.Play(slamSounds, at, 1f, 0.9f, 1f);
				Rumble(at, 1f, 0.25f);
			}
			else
			{
				Squish(travel);
			}
			// a little bounce after the slam
			float since = t - warns - closes;
			moved = travel + Mathf.Exp(since * -6f) * (Mathf.Sin(since * 45f) * 0.01f);
		}
		else
		{
			if (!opening)
			{
				opening = true;
				Sfx.Play(openSounds, Middle() + Vector3.up, 0.8f, 0.95f, 1.05f);
			}
			float k = Mathf.Clamp01((t - warns - closes - holds) / opens);
			moved = travel * (1f - Ease(k));
		}
		Place(moved);
		Contain(placed);
		Glow(t);
		return t < warns + closes + holds + opens;
	}

	protected override void Park()
	{
		Rest();
		shut = 0f;
		Place(0f);
		Contain(0f);
		if (beacon != null && beaconOff != null)
		{
			beacon.sharedMaterial = beaconOff;
		}
	}

	// Both walls in from where they rest, by moved (m), along leftWay (the left one) and back along it (the right one).
	private void Place(float moved)
	{
		if (!rested) return;
		placed = moved;
		Vector3 way = left.parent != null ? left.parent.InverseTransformDirection(leftWay) : leftWay;
		Vector3 by = way * moved;
		left.localPosition = leftRest + by;
		right.localPosition = rightRest - by;
	}

	// Keeps loose bodies and props from going through the walls: anything between them is held inside the
	// spike tips, and loses the speed it had into a wall.
	private void Contain(float moved)
	{
		if (!rested) return;
		Vector3 mid = Middle();
		float len = leftWay.magnitude;
		Vector3 side = len > 1e-05f ? leftWay / len : Vector3.zero;
		Vector3 up = Vector3.up;
		Vector3 along = Vector3.Cross(up, side);
		Vector3 origin = new Vector3(mid.x, transform.position.y, mid.z);
		float halfGap = gap * 0.5f;
		float halfTall = tall * 0.5f;
		Vector3 centre = origin + up * (halfTall + 0.5f);
		Vector3 half = new Vector3(halfGap + 1.5f, halfTall + 1.5f, halfLong + 0.3f);
		int n = Physics.OverlapBoxNonAlloc(centre, half, near, Quaternion.LookRotation(along, up), -1, QueryTriggerInteraction.Ignore);
		held.Clear();
		if (n < 1) return;
		float limit = Mathf.Max(halfGap - moved - spike - 0.1f, 0.05f);
		for (int i = 0; i < n; i++)
		{
			Rigidbody rb = near[i].attachedRigidbody;
			if (rb == null || rb.isKinematic) continue;
			if (!held.Add(rb)) continue;
			if (rb.GetComponentInParent<GillaCorpse>() == null && rb.GetComponentInParent<TornPiece>() == null) continue;
			float s = Vector3.Dot(rb.position - origin, side);
			if (Mathf.Abs(s) <= limit) continue;
			float sign = s < 0f ? -1f : 1f;
			rb.position = rb.position + side * (limit * sign - s);
			Vector3 v = rb.linearVelocity;
			float into = Vector3.Dot(v, side);
			if (sign * into > 0f)
			{
				rb.linearVelocity = v - side * into;
			}
		}
	}

	// The beacon: blinking fast while it warns and shuts, slower after.
	private void Glow(float t)
	{
		if (beacon == null || beaconOn == null || beaconOff == null) return;
		float rate = warns + closes > t ? 6f : 2.5f;
		Material m = (t * rate) % 1f < 0.5f ? beaconOn : beaconOff;
		if (beacon.sharedMaterial != m)
		{
			beacon.sharedMaterial = m;
		}
	}

	private Vector3 Middle()
	{
		if (left != null && right != null)
		{
			return (left.position + right.position) * 0.5f;
		}
		return transform.position;
	}

	// A point in the walls' frame: across the gap (side, along leftWay), along the walls, and up from the floor.
	// Returns the across-the-gap direction.
	private Vector3 Across(Vector3 p, out float side, out float along, out float up)
	{
		Vector3 mid = Middle();
		float len = leftWay.magnitude;
		Vector3 way = len > 1e-05f ? leftWay / len : Vector3.zero;
		Vector3 length = Vector3.Cross(Vector3.up, way);
		Vector3 d = new Vector3(p.x - mid.x, p.y - transform.position.y, p.z - mid.z);
		side = Vector3.Dot(d, way);
		along = Vector3.Dot(d, length);
		up = d.y;
		return way;
	}

	// Between the walls (r: how big it is), with the walls in by moved.
	private bool Between(Vector3 p, float r, float moved)
	{
		Across(p, out float side, out float along, out float up);
		if (Mathf.Abs(along) >= halfLong + r * 0.5f) return false;
		if (up <= low - r) return false;
		if (up >= tall + r) return false;
		return Mathf.Abs(side) < gap * 0.5f - moved + 0.05f;
	}

	// Between them and reached by the spikes.
	private bool Met(Vector3 p, float r, float moved)
	{
		float along = 0f;
		float up = 0f;
		if (!Between(p, r, moved)) return false;
		Across(p, out float side, out along, out up);
		return Mathf.Abs(side) + r > gap * 0.5f - moved - spike;
	}

	private void Squish(float m)
	{
		bool any = false;
		foreach (GillaDummy d in GillaDummy.All.ToArray())
		{
			if (d == null || !d.Alive || d.tearing == null) continue;
			if (!Met(d.Middle, 0.24f, m)) continue;
			if (d.Mine && T - crushedAt < 0.1f) continue;
			if (!Again(d, 3f)) continue;
			ThinBlood(blood, 2.5f);
			any = true;
			if (d.Mine)
			{
				crushedAt = T;
				float up = Random.Range(1.2f, 2.2f);
				NetworkApe.Crushed(d.Middle, Vector3.up);
				GillaBlast.CrushDummy(d, d.Middle, Vector3.up * up);
			}
		}
		bool bodies = ThrowBodies((p, r) => Met(p, r, m), p => Vector3.up * Random.Range(1.5f, 3f) + Random.insideUnitSphere * 0.6f, 3f);
		bool props = ThrowProps((p, r) => Met(p, r, m), p => Vector3.up * Random.Range(1.5f, 3f), true, 3f);
		bool you = HitYou((p, r) => Met(p, r, m), Vector3.up * 2f, kc =>
		{
			ThinBlood(blood, 2.5f);
			Vector3 mid = YourMiddle(kc);
			NetworkApe.Crushed(mid, Vector3.up);
			GillaBlast.CrushYou(mid, Vector3.up * 1.5f);
		}, 3f);
		if (any || bodies || props || you)
		{
			Rumble(Middle(), 0.8f, 0.15f);
		}
	}

	// The build calls Blood.ThinFor(by, seconds) here (thins out the blood effects for a while so a crush
	// doesn't flood the screen); this project's Blood has no such method, so it does nothing for now.
	private static void ThinBlood(float by, float seconds)
	{
	}
}
