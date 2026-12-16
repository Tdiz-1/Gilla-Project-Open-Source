// ORIGINAL PROJECT ATTRIBUTION
// Please preserve the original developer credits and attribution.
// This project contains substantial restoration, development,
// optimization, and implementation work by the credited developer.
// Future modifications and contributions should retain existing
// attribution and acknowledge the original work.

// Reconstructed from the IL2CPP build (decompiled, not the original source).
// The shipped build's later GillaSticks (rebuilt from its metadata: no method bodies survived): the
// sticks, read from every controller of a hand, are gated per hand against drift and false input:
// - where a stick rests when it's left alone (its drift) is learnt, with the grip held and without
//   (squeezing the grip can push a worn stick), and taken off what it reads (Rest, RestOf, Off);
// - a stick that reads a push while the controller feels no thumb on it, or (on a controller that
//   can't feel the thumb) one that sits still off its middle for long, isn't believed (Doubt,
//   Believed) till it's touched again or moves (a hard push still gets through when trustPushes);
// - the jolt a stick gets as the grip is squeezed or let go isn't taken for a push (Hold, Squeezed);
// - a stick springing back past its middle after a hard push isn't taken for a push the other way
//   (Back: the snap turn that turns you back).
// GillaSticks.DeskOn/DeskLeft (the desktop rig's WASD) stand in for the left stick on a PC.
// Also the sticks' clicks (pressed in: Click, and just now: Clicked). A hand's controllers are listed
// once a frame, and the Input System's controls of them looked up once and kept (no per-frame searching).
using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.XR;
using UnityEngine.InputSystem.Controls;
using UnityEngine.InputSystem.XR;

public static class GillaSticks
{
	// each hand's controllers (left, right), and the frame they were listed in
	private static readonly List<InputDevice>[] controllers = { new List<InputDevice>(), new List<InputDevice>() };
	private static readonly int[] listedAt = { -1, -1 };
	// the Input System's controls of each hand's controller, looked up by type and name (null: it hasn't
	// one), and the controller they're of
	private static readonly Dictionary<(Type, string), UnityEngine.InputSystem.InputControl>[] controls =
	{
		new Dictionary<(Type, string), UnityEngine.InputSystem.InputControl>(),
		new Dictionary<(Type, string), UnityEngine.InputSystem.InputControl>()
	};
	private static readonly XRController[] controlsOf = new XRController[2];
	// each stick's click: pressed in this frame and the last, and the frame it was read in
	private static readonly bool[] clickNew = new bool[2];
	private static readonly bool[] clickWas = new bool[2];
	private static readonly int[] clickFrame = { -1, -1 };

	// Redux: the keyboard rig's WASD, standing in for the left stick on PC.
	public static bool DeskOn;
	public static Vector2 DeskLeft;

	// Tests: raw stick readings for each hand (left, right) instead of the controllers'.
	public static Vector2[] TestRaw;
	// Tests: the sticks pressed in (bit 0 the left, bit 1 the right), on top of the controllers'.
	public static int TestClicks;

	private const float Rim = 0.6f;            // nothing pushed this far out is a stick at rest
	private const float DriftMost = 0.45f;     // no stick rests further off its middle than this
	private const float Moved = 0.03f;         // a stick that moves this much in a frame isn't still
	private const float ThumbGrace = 0.3f;     // the thumb's still on it this long after it's felt
	private const float GhostPush = 0.2f;      // a push read with no thumb on the stick, beyond this, is doubted
	private const float StillDrift = 2.5f;     // a stick sitting still off its middle this long is drifting
	private const float SqueezeFor = 0.3f;     // the grip's jolt to the stick lasts this long
	private const float SqueezeJolt = 0.35f;   // ...and moves it this much at most
	private const float BackFor = 0.15f;       // a stick springs back this long after a push
	private const float HardPush = 0.7f;

	// a stick in doubt (not believed); where it was when doubt fell on it
	private static readonly bool[] doubted = new bool[2];
	private static readonly Vector2[] doubtAt = new Vector2[2];
	// where the stick's been sitting lately (smoothed), and since when it's been sitting there
	private static readonly Vector2[] middleAt = new Vector2[2];
	private static readonly float[] settledFrom = new float[2];
	// the controller feels the thumb on the stick (it's said so at least once), and when it last did
	private static readonly bool[] touchWorks = new bool[2];
	private static readonly float[] touchedAt = new float[] { -10f, -10f };
	// when the log was last told about a drifting stick
	private static readonly float[] toldAt = new float[] { -100f, -100f };
	// where each stick rests, without the grip and with it (hand * 2 + gripped), and when it was learnt
	private static readonly Vector2[] rest = new Vector2[4];
	private static readonly float[] restAt = new float[4];
	// the grip as last gated, held (with its hysteresis), and the stick where the grip closed or opened
	private static readonly bool[] gripped = new bool[2];
	private static readonly bool[] holding = new bool[2];
	private static readonly Vector2[] holdBase = new Vector2[2];
	private static readonly float[] squeezedAt = new float[] { -10f, -10f };
	private static readonly float[] letGoAt = new float[] { -10f, -10f };
	private static readonly float[] gripLow = new float[2];
	// near its middle lately (and very near)
	private static readonly float[] nearAt = new float[2];
	private static readonly float[] smallNearAt = new float[2];
	// a push out from the middle: going on, how far out, which way, when it ended, when its spring-back's over
	private static readonly bool[] pushing = new bool[2];
	private static readonly float[] pushPeak = new float[2];
	private static readonly Vector2[] pushWay = new Vector2[2];
	private static readonly float[] pushEnd = new float[] { -10f, -10f };
	private static readonly float[] pushOverAt = new float[] { -10f, -10f };

	[RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
	private static void Forget()
	{
		DeskOn = false;
		DeskLeft = Vector2.zero;
		TestRaw = null;
		TestClicks = 0;
		for (int h = 0; h < 2; h++)
		{
			controllers[h].Clear();
			listedAt[h] = -1;
			controls[h].Clear();
			controlsOf[h] = null;
			clickNew[h] = false;
			clickWas[h] = false;
			clickFrame[h] = -1;
			doubted[h] = false;
			doubtAt[h] = Vector2.zero;
			middleAt[h] = Vector2.zero;
			settledFrom[h] = 0f;
			toldAt[h] = -100f;
			gripped[h] = false;
			holding[h] = false;
			holdBase[h] = Vector2.zero;
			squeezedAt[h] = -10f;
			letGoAt[h] = -10f;
			gripLow[h] = 0f;
			nearAt[h] = 0f;
			smallNearAt[h] = 0f;
			pushing[h] = false;
			pushPeak[h] = 0f;
			pushWay[h] = Vector2.zero;
			pushEnd[h] = -10f;
			pushOverAt[h] = -10f;
		}
		for (int k = 0; k < rest.Length; k++)
		{
			rest[k] = Vector2.zero;
			restAt[k] = 0f;
		}
		ForgetTouch();
		deadzonePercent = -1;
	}

	// The computer's STICK DEADZONE (SETTINGS page): how far a stick has to go before it counts, in
	// percent, kept on the device. 15% is how the sticks were always read (MonsterPlayer's walking, and the
	// least of the smooth turn's own 20%), so nothing changes until it's changed.
	private const string DeadzoneKey = "Gilla.StickDeadzone";
	public const int DeadzoneNormal = 15;
	public const int DeadzoneMost = 50;
	private static int deadzonePercent = -1;

	public static int DeadzonePercent
	{
		get
		{
			if (deadzonePercent < 0) deadzonePercent = Mathf.Clamp(PlayerPrefs.GetInt(DeadzoneKey, DeadzoneNormal), 0, DeadzoneMost);
			return deadzonePercent;
		}
		set
		{
			int p = Mathf.Clamp(value, 0, DeadzoneMost);
			deadzonePercent = p;
			PlayerPrefs.SetInt(DeadzoneKey, p);
			PlayerPrefs.Save();
		}
	}

	public static float Deadzone { get { return DeadzonePercent / 100f; } }

	public static bool DeadzoneIsNormal { get { return DeadzonePercent == DeadzoneNormal; } }

	// The computer's RESET STICKS: forgets everything learnt about the sticks (where each rests, a stick in
	// doubt, pushes and spring-backs, whether the controllers feel the thumb) and looks the controllers up
	// again, so a stick that was taken for drifting is believed again at once.
	public static void ResetSticks()
	{
		for (int h = 0; h < 2; h++)
		{
			controllers[h].Clear();
			listedAt[h] = -1;
			controls[h].Clear();
			controlsOf[h] = null;
			doubted[h] = false;
			doubtAt[h] = Vector2.zero;
			middleAt[h] = Vector2.zero;
			settledFrom[h] = 0f;
			toldAt[h] = -100f;
			holding[h] = false;
			holdBase[h] = Vector2.zero;
			squeezedAt[h] = -10f;
			letGoAt[h] = -10f;
			nearAt[h] = 0f;
			smallNearAt[h] = 0f;
			pushing[h] = false;
			pushPeak[h] = 0f;
			pushWay[h] = Vector2.zero;
			pushEnd[h] = -10f;
			pushOverAt[h] = -10f;
		}
		for (int k = 0; k < rest.Length; k++)
		{
			rest[k] = Vector2.zero;
			restAt[k] = 0f;
		}
		ForgetTouch();
		Debug.Log("[GillaSticks] reset: what was learnt about the sticks is forgotten");
	}

	// Forgets that the controllers feel the thumb (new controllers: they'll say so again).
	public static void ForgetTouch()
	{
		for (int h = 0; h < 2; h++)
		{
			touchWorks[h] = false;
			touchedAt[h] = -10f;
		}
	}

	public static Vector2 Read(XRNode hand, float deadzone = 0.15f, bool trustPushes = false)
	{
		if (DeskOn && hand == XRNode.LeftHand)
		{
			return DeskLeft;
		}
		bool left = hand == XRNode.LeftHand;
		int h = left ? 0 : 1;
		Vector2 best;
		bool feels;
		bool touched;
		if (TestRaw != null && TestRaw.Length > h)
		{
			best = TestRaw[h];
			feels = false;
			touched = false;
		}
		else
		{
			best = Raw(hand, out touched);
			if (touched)
			{
				touchWorks[h] = true;
			}
			feels = touchWorks[h];
		}
		return Kept(left, best, feels, touched, Grip(hand), deadzone, trustPushes);
	}

	// The stick as the hand's controllers read it (the one pushed furthest), and whether any feels the thumb on it.
	private static Vector2 Raw(XRNode hand, out bool touched)
	{
		touched = false;
		Vector2 best = Vector2.zero;
		List<InputDevice> list = Controllers(hand);
		for (int i = 0; i < list.Count; i++)
		{
			InputDevice device = list[i];
			Vector2 value;
			if (device.TryGetFeatureValue(CommonUsages.primary2DAxis, out value) && value.sqrMagnitude > best.sqrMagnitude)
			{
				best = value;
			}
			bool t;
			if (device.TryGetFeatureValue(CommonUsages.primary2DAxisTouch, out t) && t)
			{
				touched = true;
			}
		}
		XRController controller = hand == XRNode.LeftHand ? XRController.leftHand : XRController.rightHand;
		if (controller != null)
		{
			int h = hand == XRNode.LeftHand ? 0 : 1;
			Vector2Control stick = Control<Vector2Control>(controller, h, "thumbstick");
			if (stick == null)
			{
				stick = Control<Vector2Control>(controller, h, "primary2DAxis");
			}
			if (stick != null)
			{
				Vector2 v = stick.ReadValue();
				if (best.sqrMagnitude < v.sqrMagnitude)
				{
					best = v;
				}
			}
			ButtonControl touch = Control<ButtonControl>(controller, h, "thumbstickTouched");
			if (touch == null)
			{
				touch = Control<ButtonControl>(controller, h, "primary2DAxisTouch");
			}
			if (touch != null && touch.isPressed)
			{
				touched = true;
			}
		}
		return best;
	}

	// How far the hand's grip is squeezed (0 to 1).
	public static float Grip(XRNode hand)
	{
		return Axis(hand, CommonUsages.grip, "grip");
	}

	// How far the hand's trigger is pulled (0 to 1).
	public static float Trigger(XRNode hand)
	{
		return Axis(hand, CommonUsages.trigger, "trigger");
	}

	// Whether a button of the hand's is down: on any of its controllers (usage), or the Input System's
	// control of that name.
	public static bool Button(XRNode hand, InputFeatureUsage<bool> usage, string control)
	{
		List<InputDevice> list = Controllers(hand);
		for (int i = 0; i < list.Count; i++)
		{
			bool on;
			if (list[i].TryGetFeatureValue(usage, out on) && on)
			{
				return true;
			}
		}
		if (string.IsNullOrEmpty(control))
		{
			return false;
		}
		XRController controller = hand == XRNode.LeftHand ? XRController.leftHand : XRController.rightHand;
		if (controller == null)
		{
			return false;
		}
		ButtonControl button = Control<ButtonControl>(controller, hand == XRNode.LeftHand ? 0 : 1, control);
		return button != null && button.isPressed;
	}

	// Whether the hand's controller is being tracked.
	public static bool Tracked(XRNode hand)
	{
		List<InputDevice> list = Controllers(hand);
		for (int i = 0; i < list.Count; i++)
		{
			bool on;
			if (list[i].TryGetFeatureValue(CommonUsages.isTracked, out on) && on)
			{
				return true;
			}
		}
		XRController controller = hand == XRNode.LeftHand ? XRController.leftHand : XRController.rightHand;
		if (controller == null)
		{
			return false;
		}
		ButtonControl tracked = Control<ButtonControl>(controller, hand == XRNode.LeftHand ? 0 : 1, "isTracked");
		return tracked != null && tracked.isPressed;
	}

	// Whether there's a controller for the hand at all.
	public static bool AnyController(XRNode hand)
	{
		if (Controllers(hand).Count > 0)
		{
			return true;
		}
		return (hand == XRNode.LeftHand ? XRController.leftHand : XRController.rightHand) != null;
	}

	// The hand's controllers (every valid device with the hand's characteristics, and the one at its
	// node), listed once a frame.
	private static List<InputDevice> Controllers(XRNode hand)
	{
		int h = hand == XRNode.LeftHand ? 0 : 1;
		List<InputDevice> list = controllers[h];
		if (listedAt[h] == Time.frameCount)
		{
			return list;
		}
		listedAt[h] = Time.frameCount;
		InputDeviceCharacteristics chars = hand == XRNode.LeftHand
			? (InputDeviceCharacteristics)0x140
			: (InputDeviceCharacteristics)0x240;
		InputDevices.GetDevicesWithCharacteristics(chars, list);
		InputDevice nodeDevice = InputDevices.GetDeviceAtXRNode(hand);
		if (nodeDevice.isValid && !list.Contains(nodeDevice))
		{
			list.Add(nodeDevice);
		}
		for (int i = list.Count - 1; i >= 0; i--)
		{
			if (!list[i].isValid)
			{
				list.RemoveAt(i);
			}
		}
		return list;
	}

	// The Input System's control of that name on the hand's controller (null: it hasn't one), looked up
	// the first time it's asked for and kept while that controller's the hand's.
	private static T Control<T>(XRController c, int h, string name) where T : UnityEngine.InputSystem.InputControl
	{
		if (c == null || string.IsNullOrEmpty(name))
		{
			return null;
		}
		Dictionary<(Type, string), UnityEngine.InputSystem.InputControl> known = controls[h];
		if (controlsOf[h] != c)
		{
			controlsOf[h] = c;
			known.Clear();
		}
		(Type, string) key = (typeof(T), name);
		UnityEngine.InputSystem.InputControl found;
		if (!known.TryGetValue(key, out found))
		{
			found = c.TryGetChildControl<T>(name);
			known[key] = found;
		}
		return found as T;
	}

	// Whether the hand's stick is pressed in now.
	public static bool Click(XRNode hand)
	{
		int h = hand == XRNode.LeftHand ? 0 : 1;
		ReadClick(hand, h);
		return clickNew[h];
	}

	// Whether the hand's stick was pressed in just now (this frame, not the last).
	public static bool Clicked(XRNode hand)
	{
		int h = hand == XRNode.LeftHand ? 0 : 1;
		ReadClick(hand, h);
		return clickNew[h] && !clickWas[h];
	}

	// The stick's click, read once a frame (so a press is new on one frame only). Not read last frame,
	// what it was then isn't known: a stick that's still held in isn't taken for a new press.
	private static void ReadClick(XRNode hand, int h)
	{
		int frame = Time.frameCount;
		if (clickFrame[h] == frame)
		{
			return;
		}
		bool now = Pressed(hand, h);
		clickWas[h] = clickFrame[h] == frame - 1 ? clickNew[h] : clickNew[h] && now;
		clickFrame[h] = frame;
		clickNew[h] = now;
	}

	private static bool Pressed(XRNode hand, int h)
	{
		if ((TestClicks & (1 << h)) != 0)
		{
			return true;
		}
		if (Button(hand, CommonUsages.primary2DAxisClick, "thumbstickClicked"))
		{
			return true;
		}
		XRController controller = hand == XRNode.LeftHand ? XRController.leftHand : XRController.rightHand;
		ButtonControl generic = Control<ButtonControl>(controller, h, "primary2DAxisClick");
		return generic != null && generic.isPressed;
	}

	// An axis of the hand's (the most any of its controllers, or the Input System's control, says).
	private static float Axis(XRNode hand, InputFeatureUsage<float> usage, string control)
	{
		float best = 0f;
		List<InputDevice> list = Controllers(hand);
		for (int i = 0; i < list.Count; i++)
		{
			float v;
			if (list[i].TryGetFeatureValue(usage, out v) && v > best)
			{
				best = v;
			}
		}
		if (!string.IsNullOrEmpty(control))
		{
			XRController controller = hand == XRNode.LeftHand ? XRController.leftHand : XRController.rightHand;
			if (controller != null)
			{
				AxisControl axis = Control<AxisControl>(controller, hand == XRNode.LeftHand ? 0 : 1, control);
				if (axis != null)
				{
					float v = axis.ReadValue();
					if (v > best)
					{
						best = v;
					}
				}
			}
		}
		return Mathf.Clamp01(best);
	}

	private static Vector2 Kept(bool left, Vector2 best, bool feels, bool touched, float grip, float deadzone, bool trustPushes)
	{
		return Taken(left ? 0 : 1, best, feels, touched, grip, Time.unscaledTime, deadzone, trustPushes);
	}

	// The stick as it's taken: gated (with the grip as it's held: bool) and out of its deadzone.
	public static Vector2 Taken(int hand, Vector2 stick, bool feels, bool touched, bool gripped, float now, float deadzone, bool trustPushes)
	{
		hand = hand != 0 ? 1 : 0;
		return Dead(Gate(hand, stick, feels, touched, now, gripped, trustPushes), deadzone);
	}

	// The same, from how far the grip's squeezed.
	public static Vector2 Taken(int hand, Vector2 stick, bool feels, bool touched, float grip, float now, float deadzone, bool trustPushes)
	{
		hand = hand != 0 ? 1 : 0;
		bool held = Hold(hand, stick, feels, touched, grip, now);
		return Taken(hand, stick, feels, touched, held, now, deadzone, trustPushes);
	}

	// The grip (with its hysteresis): squeezed, or let go, the stick where it was then.
	private static bool Hold(int hand, Vector2 stick, bool feels, bool touched, float grip, float now)
	{
		bool was = holding[hand];
		bool held = was ? grip > 0.35f : grip > 0.6f;
		if (!was && grip - gripLow[hand] > 0.5f)
		{
			held = true;   // squeezed hard and fast, before it reached the line
		}
		if (held && !was)
		{
			squeezedAt[hand] = now;
			holdBase[hand] = stick;
		}
		else if (!held && was)
		{
			letGoAt[hand] = now;
			holdBase[hand] = stick;
			gripLow[hand] = grip;
		}
		if (!held)
		{
			gripLow[hand] = Mathf.Min(gripLow[hand], grip);
			if (now - letGoAt[hand] > 1f)
			{
				gripLow[hand] = Mathf.MoveTowards(gripLow[hand], grip, 0.02f);
			}
		}
		holding[hand] = held;
		return held;
	}

	// Just as the grip closes or opens, the jolt it gives the stick (a little way from where it was) is no push.
	private static Vector2 Squeezed(int hand, Vector2 stick, Vector2 gated, float now)
	{
		float since = Mathf.Min(now - squeezedAt[hand], now - letGoAt[hand]);
		if (since < 0f || since > SqueezeFor)
		{
			return gated;
		}
		if ((stick - holdBase[hand]).magnitude > SqueezeJolt)
		{
			return gated;   // pushed further than the grip pushes it: that's the thumb
		}
		Vector2 was = Off(holdBase[hand], RestOf(hand, gripped[hand]));
		if (was.magnitude > 0.25f)
		{
			return gated;   // it was already pushed as the grip moved: keep it
		}
		return Vector2.zero;
	}

	// Pushes out from the middle (from: where the stick rests): true while the stick's springing back
	// past its middle just after a hard push (that's no push the other way).
	private static bool Back(int hand, Vector2 stick, Vector2 from, float now)
	{
		Vector2 off = stick - from;
		float m = off.magnitude;
		if (!pushing[hand])
		{
			if (m > 0.5f)
			{
				pushing[hand] = true;
				pushPeak[hand] = m;
				pushWay[hand] = off / m;
			}
		}
		else
		{
			if (m > pushPeak[hand])
			{
				pushPeak[hand] = m;
				pushWay[hand] = off / m;
			}
			if (m < 0.25f || Vector2.Dot(off, pushWay[hand]) < 0f)
			{
				pushing[hand] = false;
				pushEnd[hand] = now;
				pushOverAt[hand] = now + BackFor;
			}
		}
		if (pushing[hand] || now >= pushOverAt[hand] || pushPeak[hand] < HardPush)
		{
			return false;
		}
		return Vector2.Dot(off, pushWay[hand]) < -0.15f && m < Rim;
	}

	// Where the grip was when the hand's stick's grip last closed (it's held now), or null.
	public static Vector2? HoldOf(int hand)
	{
		hand = hand != 0 ? 1 : 0;
		if (!holding[hand])
		{
			return null;
		}
		return holdBase[hand];
	}

	// The same, from the stick's own deadzone only (no grip, no pushes trusted in doubt).
	public static Vector2 Taken(int hand, Vector2 stick, bool feels, bool touched, float now, float deadzone)
	{
		return Taken(hand, stick, feels, touched, false, now, deadzone, false);
	}

	// The stick read from where it rests (at) instead of its middle, stretched so its rim's still its rim.
	private static Vector2 Off(Vector2 stick, Vector2 at)
	{
		if (at.sqrMagnitude < 1e-6f)
		{
			return stick;
		}
		Vector2 v = stick - at;
		float m = v.magnitude;
		if (m < 1e-5f)
		{
			return Vector2.zero;
		}
		Vector2 d = v / m;
		float b = Vector2.Dot(at, d);
		float c = at.sqrMagnitude - 1f;
		float reach = -b + Mathf.Sqrt(Mathf.Max(0f, b * b - c));
		if (reach < 0.05f)
		{
			reach = 0.05f;
		}
		return Vector2.ClampMagnitude(v / reach, 1f);
	}

	// Nothing inside the deadzone; nothing past the rim.
	public static Vector2 Dead(Vector2 stick, float deadzone)
	{
		float magnitude = stick.magnitude;
		if (magnitude < deadzone)
		{
			return Vector2.zero;
		}
		if (stick.sqrMagnitude > 1f)
		{
			return stick / magnitude;
		}
		return stick;
	}

	// Learns where the stick rests: what it reads with no thumb on it, or (when the controller can't
	// feel the thumb) where it's sat still, a little off its middle, for a good while.
	private static void Rest(int hand, Vector2 stick, bool feels, bool touched, bool gripped, float now)
	{
		Vector2 m = middleAt[hand];
		if ((stick - m).magnitude > Moved)
		{
			settledFrom[hand] = now;
		}
		middleAt[hand] = m + (stick - m) * 0.25f;
		int k = hand * 2 + (gripped ? 1 : 0);
		float dt = Mathf.Clamp(now - restAt[k], 0f, 0.1f);
		restAt[k] = now;
		Vector2 off = stick - rest[k];
		if (off.magnitude < 0.2f)
		{
			nearAt[hand] = now;
			if (off.magnitude < 0.08f)
			{
				smallNearAt[hand] = now;
			}
		}
		float mag = stick.magnitude;
		if (mag > Rim)
		{
			return;
		}
		bool thumbOff = feels && !touched && now - touchedAt[hand] > ThumbGrace;
		if (thumbOff)
		{
			if (mag <= DriftMost)
			{
				rest[k] = Vector2.Lerp(rest[k], stick, 1f - Mathf.Exp(-8f * dt));
			}
			return;
		}
		if (!feels && mag < 0.2f && now - settledFrom[hand] > 3f)
		{
			rest[k] = Vector2.Lerp(rest[k], stick, 1f - Mathf.Exp(-2f * dt));
		}
		else if (now - smallNearAt[hand] > 30f && rest[k].sqrMagnitude > 0f && mag < 0.08f && now - settledFrom[hand] > 1f)
		{
			// it's come back to its true middle (a drift that's gone): forget the old rest, slowly
			rest[k] = Vector2.Lerp(rest[k], stick, 1f - Mathf.Exp(-1f * dt));
		}
	}

	// Where the hand's stick rests (with the grip held or not), as learnt so far.
	public static Vector2 RestOf(int hand, bool gripped)
	{
		hand = hand != 0 ? 1 : 0;
		return Vector2.ClampMagnitude(rest[hand * 2 + (gripped ? 1 : 0)], DriftMost);
	}

	// Whether what the hand's stick says is believed (it's not in doubt as drifting).
	public static bool Believed(int hand)
	{
		hand = hand != 0 ? 1 : 0;
		return !doubted[hand];
	}

	private static void Doubt(int hand, Vector2 stick, bool feels, bool touched, bool gripped, float now)
	{
		Vector2 off = stick - RestOf(hand, gripped);
		float m = off.magnitude;
		bool was = doubted[hand];
		bool now2;
		if (feels)
		{
			bool thumbOn = touched || now - touchedAt[hand] < ThumbGrace;
			now2 = !thumbOn && m > GhostPush;
		}
		else if (!was)
		{
			float still = now - settledFrom[hand];
			now2 = still > StillDrift && m > GhostPush && m < HardPush;
		}
		else
		{
			// in doubt till it's back at its middle, or moved well away from where it was stuck
			now2 = m >= 0.1f && (stick - doubtAt[hand]).magnitude < 0.25f;
		}
		if (now2 && !was)
		{
			doubtAt[hand] = stick;
			if (now - toldAt[hand] > 30f)
			{
				toldAt[hand] = now;
				Debug.Log("[GillaSticks] the " + (hand == 0 ? "left" : "right") + " stick reads " + stick.ToString("F2")
					+ (feels ? " with no thumb on it" : " sitting still") + ": taken for drift, not a push");
			}
		}
		doubted[hand] = now2;
	}

	// The hand's stick, gated: its rest taken off it; nothing while it's doubted (but a hard push
	// when pushes are trusted); no spring-back after a push; no jolt from the grip.
	public static Vector2 Gate(int hand, Vector2 stick, bool feels, bool touched, float now, bool gripped, bool trustPushes)
	{
		hand = hand != 0 ? 1 : 0;
		if (feels && touched)
		{
			touchedAt[hand] = now;
		}
		Rest(hand, stick, feels, touched, gripped, now);
		Doubt(hand, stick, feels, touched, gripped, now);
		GillaSticks.gripped[hand] = gripped;
		Vector2 at = RestOf(hand, gripped);
		Vector2 off = Off(stick, at);
		if (Back(hand, stick, at, now))
		{
			off = Vector2.zero;
		}
		Vector2 gated = off;
		if (doubted[hand] && !(trustPushes && off.magnitude > HardPush))
		{
			gated = Vector2.zero;
		}
		return Squeezed(hand, stick, gated, now);
	}
}
