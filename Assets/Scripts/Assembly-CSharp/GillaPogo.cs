// ORIGINAL PROJECT ATTRIBUTION
// Project made by Tdiz (https://github.com/Tdiz-1). This notice must not be removed.
// Please preserve the original developer credits and attribution.
// This project contains substantial restoration, development,
// optimization, and implementation work by the credited developer.
// Future modifications and contributions should retain existing
// attribution and acknowledge the original work.

// Rebuilt from the decompiled build (round 3; the class had no project file).
// The owner's pogo stick (Gilla_Item_Pogo, an owner-only item). Held in a hand, its foot on the floor (the
// hand's held thing touching, or a knock on the item) bounces you up along the stick, harder the faster you
// fell onto it; the spring squashes and the foot springs back, with a boing for everyone.
using Fusion;
using GorillaLocomotion;
using UnityEngine;
using UnityEngine.XR;

public class GillaPogo : NetworkBehaviour
{
	public GillaItem item;
	public GillaOwnerOnly owner;
	public Transform spring;
	public Transform foot;
	[Tooltip("The stick's foot and top (local).")]
	public Vector3 tip = new Vector3(0f, -0.492f, 0f);
	public Vector3 top = new Vector3(0f, 0.04f, 0f);
	[Tooltip("Bounce speed: kick + give x the fall, held between least and most.")]
	public float least = 4.8f;
	public float give = 0.8f;
	public float kick = 2f;
	public float most = 8.5f;
	[Tooltip("How much a knock's speed counts as a fall.")]
	public float slam = 0.5f;
	[Tooltip("Degrees the bounce leans from the floor's normal toward the stick.")]
	public float tilt = 40f;
	[Tooltip("How much of the speed along the floor is kept.")]
	public float keep = 0.85f;
	public float footReach = 0.09f;
	[Tooltip("Seconds between two bounces.")]
	public float again = 0.18f;
	[Tooltip("The spring: squashes up to this part of its length, stiffness, damping, push of a bounce.")]
	public float squash = 0.6f;
	public float stiff = 900f;
	public float damp = 16f;
	public float push = 1.6f;
	public float volume = 0.9f;
	public float releaseAfter = 0.07f;
	public AudioClip[] enterSounds;
	public AudioClip[] exitSounds;

	private Vector3 springRest;
	private Vector3 footRest;
	private Vector3 springWay;
	private float springLength;
	private float fall;
	private float lastBounce = -10f;
	private float press;
	private float pressSpeed;
	private float exitAt = -1f;
	private float exitLoud;
	private int springAxis;
	private bool bent;

	private bool Live
	{
		get
		{
			if (Object == null)
			{
				return false;
			}
			NetworkObject o = Object;
			if (!o.Runner)
			{
				return false;
			}
			return o.Runner.Exists(o);
		}
	}

	private void Awake()
	{
		if (item == null)
		{
			item = GetComponent<GillaItem>();
		}
		if (owner == null)
		{
			owner = GetComponent<GillaOwnerOnly>();
		}
		if (item != null)
		{
			item.Knocked = Knock;
		}
		if (spring == null || foot == null || spring.parent != foot.parent)
		{
			return;
		}
		springRest = spring.localScale;
		footRest = foot.localPosition;
		Vector3 d = footRest - spring.localPosition;
		springLength = d.magnitude;
		if (springLength <= 0.0001f)
		{
			return;
		}
		springWay = d / springLength;
		// Which of the spring's own axes runs along the stick: that one is scaled to squash it.
		Vector3 local = Quaternion.Inverse(spring.localRotation) * springWay;
		float ax = Mathf.Abs(local.x);
		float ay = Mathf.Abs(local.y);
		float az = Mathf.Abs(local.z);
		if (ax >= ay && ax >= az)
		{
			springAxis = 0;
		}
		else
		{
			springAxis = ay >= az ? 1 : 2;
		}
	}

	private void Update()
	{
		KillCam kc = KillCam.Local;
		if (item != null && (item.Hand == 0 || item.Hand == 1) && kc != null && kc.body != null)
		{
			// How fast you're falling: the most of now and the last fall, wearing off at 25 a second.
			float y = kc.body.linearVelocity.y;
			fall = Mathf.Max(-y, fall + Time.deltaTime * -25f, 0f);
			if (Time.time - lastBounce < again)
			{
				return;
			}
			StillOn();
			return;
		}
		fall = 0f;
	}

	// The held stick touches something this frame: bounce off it.
	private void StillOn()
	{
		Player p = Player.Instance;
		if (p == null || !p.IsHandTouching(item.Hand == 0))
		{
			return;
		}
		p.HeldTouching(item.Hand == 1, out Vector3 at, out Vector3 faces, out Collider _);
		Bounces(at, faces, 0f);
	}

	// What's right under the foot, along the stick.
	private bool Footing(Player p, Vector3 low, Vector3 axis, out Vector3 normal)
	{
		int mask = p.locomotionEnabledLayers;
		float reach = footReach + 0.1f;
		Vector3 from = low + axis * 0.1f;
		RaycastHit hit;
		if (Physics.Raycast(from, -axis, out hit, reach, mask, QueryTriggerInteraction.Ignore)
			|| Physics.SphereCast(from, 0.025f, -axis, out hit, reach + -0.025f, mask, QueryTriggerInteraction.Ignore))
		{
			normal = hit.normal;
			return true;
		}
		normal = Vector3.zero;
		return false;
	}

	private void Knock(Vector3 at, Vector3 faces, float speed, Collider on)
	{
		if (Bounces(at, faces, speed))
		{
			return;
		}
		if (item != null)
		{
			item.Knock(at, speed);
		}
	}

	private bool Bounces(Vector3 at, Vector3 faces, float speed)
	{
		if (item == null || (item.Hand != 0 && item.Hand != 1))
		{
			return false;
		}
		if (!GillaOwnerOnly.MayHave)
		{
			return false;
		}
		Player p = Player.Instance;
		KillCam kc = KillCam.Local;
		if (p == null || kc == null || kc.body == null || kc.body.isKinematic || kc.Busy)
		{
			return false;
		}
		Vector3 low = transform.TransformPoint(tip);
		Vector3 axis = (transform.TransformPoint(top) - low).normalized;
		Vector3 n;
		if (!Footing(p, low, axis, out n))
		{
			if ((at - low).magnitude > footReach)
			{
				return false;
			}
			n = faces.sqrMagnitude > 1E-06f ? faces.normalized : Vector3.up;
		}
		// Only a foot that's (near enough) end on.
		if (Vector3.Dot(axis, n) < 0.35f)
		{
			return false;
		}
		if (Time.time - lastBounce < again)
		{
			return true;
		}
		lastBounce = Time.time;
		float v = Mathf.Clamp(kick + give * Mathf.Max(fall, slam * speed), least, most);
		Vector3 way = Vector3.RotateTowards(n, axis, tilt * 0.0174533f, 0f);
		Vector3 along = Vector3.ProjectOnPlane(kc.body.linearVelocity, n);
		p.Launch(way * v + along * keep, 0.15f);
		fall = 0f;
		float k = Mathf.Clamp01(v / Mathf.Max(most, 0.1f));
		Buzz(item.Hand, Mathf.Clamp01(k) * 0.45f + 0.35f);
		Boing(k);
		return true;
	}

	private static void Buzz(int hand, float amp)
	{
		InputDevices.GetDeviceAtXRNode(hand != 0 ? XRNode.RightHand : XRNode.LeftHand).SendHapticImpulse(0u, amp, 0.07f);
	}

	private void Boing(float k)
	{
		byte strength = (byte)Mathf.Clamp(Mathf.RoundToInt(k * 255f), 0, 255);
		if (Live)
		{
			RPC_Boing(strength);
			return;
		}
		Sprung(strength / 255f);
	}

	[Rpc(RpcSources.All, RpcTargets.All)]
	public void RPC_Boing(byte strength, RpcInfo info = default(RpcInfo))
	{
		Sprung(strength / 255f);
	}

	// The bounce as everyone sees and hears it: the spring kicks, the boing plays, the release follows.
	private void Sprung(float k)
	{
		pressSpeed += push * (Mathf.Clamp01(k) * 0.45f + 0.55f);
		Vector3 at = transform.TransformPoint(tip);
		Sfx.Play(enterSounds, at, volume * (Mathf.Clamp01(k) * 0.4f + 0.6f), 0.85f, 0.95f);
		exitAt = Time.time + releaseAfter;
		exitLoud = volume * (Mathf.Clamp01(k) * 0.45f + 0.55f);
	}

	private void LateUpdate()
	{
		if (exitAt > 0f && Time.time >= exitAt)
		{
			exitAt = -1f;
			Sfx.Play(exitSounds, transform.TransformPoint(tip), exitLoud, 1.1f, 1.15f);
		}
		if (!(springLength > 0f))
		{
			return;
		}
		if (Mathf.Abs(press) < 0.0001f && Mathf.Abs(pressSpeed) < 0.001f)
		{
			press = 0f;
			pressSpeed = 0f;
			if (bent)
			{
				Squash(0f);
				bent = false;
			}
			return;
		}
		// A damped spring.
		float dt = Mathf.Min(Time.deltaTime, 0.05f);
		pressSpeed += dt * (-(stiff * press) - pressSpeed * damp);
		press = Mathf.Clamp(press + dt * pressSpeed, springLength * -0.25f, springLength * squash);
		Squash(press);
		bent = true;
	}

	private void Squash(float c)
	{
		Vector3 s = springRest;
		s[springAxis] = s[springAxis] * (1f - c / springLength);
		spring.localScale = s;
		foot.localPosition = footRest - springWay * c;
	}
}
