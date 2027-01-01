// ORIGINAL PROJECT ATTRIBUTION
// Project made by Tdiz (https://github.com/Tdiz-1). This notice must not be removed.
// Please preserve the original developer credits and attribution.
// This project contains substantial restoration, development,
// optimization, and implementation work by the credited developer.
// Future modifications and contributions should retain existing
// attribution and acknowledge the original work.

// Rebuilt from the decompiled IL2CPP build (not the original source).
// A head or hand of the rig, put where the headset says it is. A hand whose controller loses tracking
// stays put for a moment (it often comes back), then rests in front of the chest (Rest, eased in from
// where it was, so it doesn't jump). A broken arm (GillaBrokenArm) hangs at your side instead (Hang).
// Where the chest and the sides are is the body's (ApeAvatarDriver's turn), else the head's facing.
using UnityEngine;
using UnityEngine.XR;

[DefaultExecutionOrder(-100)]
public class TrackedPose : MonoBehaviour
{
	public XRNode node = XRNode.Head;
	[Tooltip("Head only: cap on standing eye height, so a tall player plays the same size as everyone else (~5'8\" body). 0 = uncapped.")]
	public float maxHeadHeight;
	[Tooltip("Hands only: how much longer the ape's arms reach than yours. The hand sits this many times as far from your head as your real hand does (Gorilla Tag's 'longer arms'); 1 = where your hand is.")]
	public float armLength = 1f;
	// Where a resting hand sits from your eyes (x: out to its side, in the body's frame).
	private static readonly Vector3 RestFromEyes = new Vector3(0.08f, -0.4f, -0.05f);
	private float lostAt = -1f;
	private float parkedAt = -1f;
	private Vector3 parkFrom;
	private Quaternion parkFromTurn;
	private Transform _head;
	private ApeAvatarDriver _body;
	private bool _lookedForHead;
	private bool _lookedForBody;
	// Where a hanging (broken) arm's hand sits from your eyes (x: out to its side).
	private static readonly Vector3 HangFromEyes = new Vector3(0.2f, -0.62f, 0.03f);
	private float hungAt = -1f;
	private float hungLast;
	private Vector3 hungPos;
	private Quaternion hungTurn;

	private void Update()
	{
		Apply();
	}

	private void OnEnable()
	{
		Application.onBeforeRender += Apply;
	}

	private void OnDisable()
	{
		Application.onBeforeRender -= Apply;
	}

	private void Apply()
	{
		InputDevice device = InputDevices.GetDeviceAtXRNode(node);
		bool isHand = node == XRNode.LeftHand || node == XRNode.RightHand;
		int which = node != XRNode.LeftHand ? 1 : 0;
		// OWNER: the desktop controls (GorillaSim, WASD) move the hands when there's no headset; without this
		// the hands would be parked at the chest every frame (not in the build).
		if (isHand && GorillaSim.DesktopOn)
		{
			return;
		}
		bool lost;
		if (device.isValid)
		{
			bool tracked;
			bool got = device.TryGetFeatureValue(CommonUsages.isTracked, out tracked);
			if (tracked || !got)
			{
				lost = false;
				lostAt = -1f;
				goto Place;
			}
			if (!isHand)
			{
				return;
			}
		}
		else if (!isHand)
		{
			return;
		}
		if (lostAt < 0f)
		{
			lostAt = Time.unscaledTime;
		}
		if (!device.isValid || Time.unscaledTime - lostAt > 1.5f)
		{
			Rest(which, XRSettings.isDeviceActive);
			return;
		}
		isHand = true;
		lost = true;

	Place:
		parkedAt = -1f;
		Vector3 pos;
		if (device.TryGetFeatureValue(CommonUsages.devicePosition, out pos))
		{
			if (node == XRNode.Head && maxHeadHeight > 0f && pos.y > maxHeadHeight)
			{
				pos.y = maxHeadHeight;
			}
			Vector3 headPos = Vector3.zero;
			bool apply = true;
			if (isHand)
			{
				InputDevice headDevice = InputDevices.GetDeviceAtXRNode(XRNode.Head);
				bool gotHead = headDevice.TryGetFeatureValue(CommonUsages.devicePosition, out headPos);
				if (lost)
				{
					// a lost hand that still reports a place only counts while it's within reach of the head
					if (!gotHead || (pos - headPos).sqrMagnitude >= 1.69f)
					{
						apply = false;
					}
					gotHead = true;
				}
				if (apply && gotHead && armLength != 1f)
				{
					pos = headPos + (pos - headPos) * armLength;
				}
			}
			else if (lost)
			{
				apply = false;
			}
			if (apply)
			{
				transform.localPosition = pos;
			}
		}
		Quaternion rot;
		if (device.TryGetFeatureValue(CommonUsages.deviceRotation, out rot))
		{
			transform.localRotation = rot;
		}
		if (isHand && GillaBrokenArm.Broken(which))
		{
			Hang(which);
			return;
		}
		hungAt = -1f;
	}

	// A broken arm's hand hangs at your side, palm in, lagging a little behind where it was.
	private void Hang(int which)
	{
		GillaOneArm.Rest(which);
		Quaternion body;
		if (!BodyFrame(out body))
		{
			return;
		}
		float side = which == 0 ? -1f : 1f;
		Vector3 head = _head.localPosition;
		Vector3 from = HangFromEyes;
		from.x *= side;
		Vector3 off = body * from;
		Vector3 cur = transform.localPosition;
		Vector3 down = body * Vector3.down;
		Vector3 outward = body * new Vector3(-side, 0f, 0f);
		Quaternion look = Quaternion.LookRotation(down, Vector3.Cross(down, outward * -side));
		Quaternion pitch = Quaternion.Euler(_body != null ? -_body.handPitch : -60f, 0f, 0f);
		// RECOVERY: unsure — the build multiplies these with vector code; read as look * pitch, as in Rest.
		Quaternion turn = Quaternion.Slerp(look * pitch, transform.localRotation, 0.12f);
		float now = Time.unscaledTime;
		if (hungAt < 0f)
		{
			hungAt = now;
			hungLast = now;
			hungPos = transform.localPosition;
			hungTurn = transform.localRotation;
		}
		Vector3 target = head + off;
		target += (cur - target) * 0.12f;
		float dt = now - hungLast;
		if (dt < 0f)
		{
			dt = 0f;
		}
		float k = 1f - Mathf.Exp(dt * -3f);
		hungLast = now;
		hungPos = Vector3.Lerp(hungPos, target, k);
		hungTurn = Quaternion.Slerp(hungTurn, turn, k);
		transform.localPosition = hungPos;
		transform.localRotation = hungTurn;
	}

	// The body's frame in the rig's space: which way the body faces (flat).
	private bool BodyFrame(out Quaternion body)
	{
		body = Quaternion.identity;
		if (!_lookedForHead && transform.parent != null)
		{
			_head = transform.parent.Find("Head");
			_lookedForHead = true;
		}
		if (_head == null)
		{
			return false;
		}
		if (!_lookedForBody && transform.parent != null)
		{
			_lookedForBody = true;
			ApeAvatarDriver[] drivers = transform.parent.GetComponentsInChildren<ApeAvatarDriver>(true);
			for (int i = 0; i < drivers.Length; i++)
			{
				if (drivers[i].headTarget == _head)
				{
					_body = drivers[i];
					break;
				}
			}
		}
		if (_body != null && _body.isActiveAndEnabled)
		{
			body = Quaternion.Inverse(transform.parent.rotation) * _body.transform.rotation;
			return true;
		}
		Vector3 f = _head.localRotation * Vector3.forward;
		Vector3 flat = new Vector3(f.x, 0f, f.z);
		flat = flat.sqrMagnitude > 0.0001f ? flat.normalized : Vector3.forward;
		body = Quaternion.LookRotation(flat, Vector3.up);
		return true;
	}

	// The hand rests in front of the chest, eased in from where it was when it began to (counts: XR is
	// running, so the one-armed rules apply).
	private void Rest(int which, bool counts)
	{
		if (counts)
		{
			GillaOneArm.Rest(which);
		}
		Quaternion body;
		if (!BodyFrame(out body))
		{
			return;
		}
		if (parkedAt < 0f)
		{
			parkedAt = Time.unscaledTime;
			parkFrom = transform.localPosition;
			parkFromTurn = transform.localRotation;
		}
		float side = which == 0 ? -1f : 1f;
		Vector3 head = _head.localPosition;
		Vector3 from = RestFromEyes;
		from.x *= side;
		Vector3 target = head + body * from;
		Vector3 back = body * Vector3.back;
		Vector3 aim = body * new Vector3(side * -0.866025f, -0.5f, 0f);
		Quaternion look = Quaternion.LookRotation(aim, Vector3.Cross(aim, back * -side));
		Quaternion pitch = Quaternion.Euler(_body != null ? -_body.handPitch : -60f, 0f, 0f);
		float t = Mathf.SmoothStep(0f, 1f, (Time.unscaledTime - parkedAt) / 0.3f);
		transform.localPosition = Vector3.Lerp(parkFrom, target, t);
		transform.localRotation = Quaternion.Slerp(parkFromTurn, look * pitch, t);
	}
}
