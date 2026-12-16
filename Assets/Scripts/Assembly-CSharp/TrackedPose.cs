// ORIGINAL PROJECT ATTRIBUTION
// Please preserve the original developer credits and attribution.
// This project contains substantial restoration, development,
// optimization, and implementation work by the credited developer.
// Future modifications and contributions should retain existing
// attribution and acknowledge the original work.

// Reconstructed from the IL2CPP build (decompiled, not the original source).
// A head or hand of the rig, put where the headset says it is. A hand whose controller loses tracking
// stays put for a moment (it often comes back), then rests in front of the chest (Rest, eased in from
// where it was, so it doesn't jump), and after a long while, or once its controller is gone, hangs at
// your side (Hang: an AFK player's arms hang down instead of floating in front of them). Where the
// chest and the sides are is the body's (ApeAvatarDriver's turn), else the head's facing.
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
	private const float LostFor = 1.5f;
	private const float FurthestReach = 1.3f;
	// Lost this long (or its controller gone this long), a hand hangs at your side instead of resting.
	private const float HangAfter = 8f;
	private const float EaseSeconds = 0.35f;
	// Where a resting hand sits from your eyes (x: out to its side, in the body's frame), tipped up a little.
	private static readonly Vector3 RestFromEyes = new Vector3(0.16f, -0.38f, 0.18f);
	// Where a hanging hand sits from your eyes (x: out to its side), palm in, fingers down.
	private static readonly Vector3 HangFromEyes = new Vector3(0.24f, -0.66f, 0.02f);
	private float lostAt = -1f;
	private float parkedAt = -1f;
	private Vector3 parkFrom;
	private Quaternion parkFromTurn = Quaternion.identity;
	private Transform _head;
	private ApeAvatarDriver _body;
	private bool _lookedForHead;
	private bool _lookedForBody;
	private float hungAt = -1f;
	private float hungLast = -1f;
	private Vector3 hungPos;
	private Quaternion hungTurn = Quaternion.identity;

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
		bool tracked = false;
		Vector3 pos = Vector3.zero;
		Quaternion rot = default(Quaternion);
		bool isHand = node == XRNode.LeftHand || node == XRNode.RightHand;
		int which = node == XRNode.RightHand ? 1 : 0;
		// Its arm's off: the hand stays at the stump, whatever the controller does (GillaStumps).
		Vector3 stump;
		if (isHand && GillaStumps.Off(which) && GillaStumps.Stump(which, out stump))
		{
			transform.position = stump;
			return;
		}
		// On a SKEWER blade: your hands stay where they were when it went in, on your body (the rig carries them
		// along the blade); only your head moves.
		if (isHand && KillCam.Local != null && SkewerBlades.Riding(KillCam.Local.HeldBy))
		{
			return;
		}
		// No XR at all (desktop / editor without a headset): the desktop controls (GorillaSim) move the
		// hands, so don't park them at the chest or side (that's for a lost controller on a headset).
		if (!device.isValid && !XRSettings.isDeviceActive && !InputDevices.GetDeviceAtXRNode(XRNode.Head).isValid)
		{
			return;
		}
		bool lost;

		bool lostPath;
		if (device.isValid)
		{
			bool gotTracked = device.TryGetFeatureValue(CommonUsages.isTracked, out tracked);
			lostPath = !tracked && gotTracked;
		}
		else
		{
			lostPath = true;
		}

		if (lostPath)
		{
			if (!isHand)
			{
				return;
			}
			if (lostAt < 0f)
			{
				lostAt = Time.unscaledTime;
			}
			float lostFor = Time.unscaledTime - lostAt;
			if (!device.isValid || lostFor > LostFor)
			{
				if (lostFor > HangAfter || (!device.isValid && lostFor > LostFor))
				{
					Hang(which);
				}
				else
				{
					Rest(which, device.isValid);
				}
				return;
			}
			isHand = true;
			lost = true;
		}
		else
		{
			lost = false;
			lostAt = -1f;
			parkedAt = -1f;
			hungAt = -1f;
		}

		if (device.TryGetFeatureValue(CommonUsages.devicePosition, out pos))
		{
			if (node == XRNode.Head && maxHeadHeight > 0f && maxHeadHeight < pos.y)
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
					if (!gotHead || (pos - headPos).sqrMagnitude >= FurthestReach * FurthestReach)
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

		if (device.TryGetFeatureValue(CommonUsages.deviceRotation, out rot))
		{
			transform.localRotation = rot;
		}
	}

	// The body's frame in the rig's space: where the eyes are and which way the body faces (flat).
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
			_body = transform.parent.GetComponentInChildren<ApeAvatarDriver>(true);
			_lookedForBody = true;
		}
		Vector3 flat;
		if (_body != null && _body.isActiveAndEnabled)
		{
			Vector3 world = Quaternion.Euler(0f, _body.BodyYaw, 0f) * Vector3.forward;
			flat = transform.parent != null ? transform.parent.InverseTransformDirection(world) : world;
		}
		else
		{
			flat = _head.localRotation * Vector3.forward;
		}
		flat.y = 0f;
		if (flat.sqrMagnitude < 0.0001f)
		{
			flat = Vector3.forward;
		}
		body = Quaternion.LookRotation(flat.normalized, Vector3.up);
		return true;
	}

	// The hand rests in front of the chest, eased in from where it was when it began to (counts: its
	// controller is still there, only lost; one that's gone is let hang soon).
	private void Rest(int which, bool counts)
	{
		Quaternion body;
		if (!BodyFrame(out body))
		{
			return;
		}
		hungAt = -1f;
		if (parkedAt < 0f)
		{
			parkedAt = Time.unscaledTime;
			parkFrom = transform.localPosition;
			parkFromTurn = transform.localRotation;
		}
		if (!counts)
		{
			// gone, not lost: count it as lost since longer ago, so it hangs at the same time a lost one does
			lostAt = Mathf.Min(lostAt, Time.unscaledTime - LostFor);
		}
		float side = which == 0 ? -1f : 1f;
		Vector3 from = RestFromEyes;
		from.x *= side;
		Vector3 target = _head.localPosition + body * from;
		Quaternion turn = body * Quaternion.Euler(20f, 0f, 0f);
		Ease(target, turn, parkedAt);
	}

	// The hand hangs at your side, swaying a little behind the body as it turns.
	private void Hang(int which)
	{
		Quaternion body;
		if (!BodyFrame(out body))
		{
			return;
		}
		float now = Time.unscaledTime;
		if (hungAt < 0f || now - hungLast > 0.5f)
		{
			hungAt = now;
			parkFrom = transform.localPosition;
			parkFromTurn = transform.localRotation;
			hungPos = parkFrom;
			hungTurn = parkFromTurn;
		}
		hungLast = now;
		parkedAt = -1f;
		float side = which == 0 ? -1f : 1f;
		Vector3 from = HangFromEyes;
		from.x *= side;
		Vector3 target = _head.localPosition + body * from;
		// palm in, fingers down
		Quaternion turn = body * Quaternion.Euler(80f, 0f, -side * 90f);
		float k = 1f - Mathf.Exp(-Time.unscaledDeltaTime * 6f);
		hungPos = Vector3.Lerp(hungPos, target, k);
		hungTurn = Quaternion.Slerp(hungTurn, turn, k);
		Ease(hungPos, hungTurn, hungAt);
	}

	private void Ease(Vector3 target, Quaternion turn, float since)
	{
		float t = Mathf.Clamp01((Time.unscaledTime - since) / EaseSeconds);
		t = t * t * (3f - 2f * t);
		transform.localPosition = Vector3.Lerp(parkFrom, target, t);
		transform.localRotation = Quaternion.Slerp(parkFromTurn, turn, t);
	}
}
