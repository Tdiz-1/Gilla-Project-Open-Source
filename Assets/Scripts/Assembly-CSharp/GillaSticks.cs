// ORIGINAL PROJECT ATTRIBUTION
// Project made by Tdiz (https://github.com/Tdiz-1). This notice must not be removed.
// Please preserve the original developer credits and attribution.
// This project contains substantial restoration, development,
// optimization, and implementation work by the credited developer.
// Future modifications and contributions should retain existing
// attribution and acknowledge the original work.

// Reconstructed from the IL2CPP build (decompiled, not the original source).
// The sticks, read from every controller of a hand (and the Input System's controls of it), gated per hand:
// - where a stick rests with no thumb on it (its drift), with the grip held and without, is learnt and
//   taken off what it reads (Rest, RestOf, Off);
// - a controller whose touch sensor says "no thumb" while the stick flies from its middle to its rim
//   isn't believed about the thumb again this run (Doubt, Believed);
// - with no thumb on a stick that feels the thumb, nothing gets through but a hard push when pushes
//   are trusted (Gate);
// - with the grip held, only real pushes get through, not the jolt squeezing gives the stick, nor its
//   spring back past the middle after a push (Hold, Squeezed, Back, PastSpring).
// Also the buttons (none for a moment after the screen's own buttons were used: ScreenHasButtons), the
// sticks' clicks (Click, and just now: Clicked), the grip and the trigger.
using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.Controls;
using UnityEngine.InputSystem.XR;
using UnityEngine.XR;
using InputDevice = UnityEngine.XR.InputDevice;
using CommonUsages = UnityEngine.XR.CommonUsages;

public static class GillaSticks
{
	private static int deadzonePercent = -1;

	// the touch sensor of the hand's controller lied once (it's not believed again this run)
	private static readonly bool[] doubted = new bool[2];

	// when the stick was last near its middle
	private static readonly float[] middleAt = { -float.MaxValue, -float.MaxValue };

	// Tests: each hand's raw reading (the stick, whether it feels the thumb, whether it's touched, the grip)
	// instead of the controllers'.
	public static Func<int, (Vector2 stick, bool feels, bool touched, float grip)> TestRaw;

	// the controller feels the thumb on the stick (believed), and when it last did
	private static readonly bool[] touchWorks = new bool[2];
	private static readonly float[] touchedAt = { -float.MaxValue, -float.MaxValue };

	// when the log was last told about a stick taken for its rest
	private static readonly float[] toldAt = { -float.MaxValue, -float.MaxValue };

	// where each stick rests (hand * 2 + gripped), and when the hand's rest was last learnt
	private static readonly Vector2[] rest = new Vector2[4];
	private static readonly float[] restAt = { -float.MaxValue, -float.MaxValue };

	// the grip as it's taken (0.55 on, 0.35 off), held for the stick (0.25 on, 0.15 off)
	private static readonly bool[] gripped = new bool[2];
	private static readonly bool[] holding = new bool[2];

	// a push going on with the grip held, and where the stick's taken from while it's held
	private static readonly bool[] pushing = new bool[2];
	private static readonly Vector2[] holdBase = new Vector2[2];
	private static readonly float[] nearAt = { -float.MaxValue, -float.MaxValue };
	private static readonly float[] squeezedAt = { -float.MaxValue, -float.MaxValue };
	private static readonly float[] letGoAt = { -float.MaxValue, -float.MaxValue };
	private static readonly float[] settledFrom = { -float.MaxValue, -float.MaxValue };
	private static readonly float[] smallNearAt = { -float.MaxValue, -float.MaxValue };
	private static readonly float[] gripLow = new float[2];
	private static readonly float[] pushEnd = { 0.25f, 0.25f };
	private static readonly float[] pushPeak = new float[2];
	private static readonly Vector2[] pushWay = new Vector2[2];
	private static readonly float[] pushOverAt = { -float.MaxValue, -float.MaxValue };
	private static readonly Vector2[] pushFrom = new Vector2[2];

	// the frame the screen's own buttons were last used in
	private static int screenButtonsAt = -10;

	// Tests: the sticks pressed in (bit 0 the left, bit 1 the right); below 0, the controllers' own.
	public static int TestClicks = -1;

	// each stick's click: held, pressed just now, and the frame it was read in
	private static readonly bool[] clickWas = new bool[2];
	private static readonly bool[] clickNew = new bool[2];
	private static readonly int[] clickFrame = { -10, -10 };

	// each hand's controllers, and the frame they were listed in
	private static readonly List<InputDevice>[] controllers = { new List<InputDevice>(), new List<InputDevice>() };
	private static readonly int[] listedAt = { -1, -1 };

	// the Input System's controls of each hand's controller, by type and name, and the controller they're of
	private static readonly Dictionary<(Type, string), InputControl>[] controls =
	{
		new Dictionary<(Type, string), InputControl>(),
		new Dictionary<(Type, string), InputControl>()
	};
	private static readonly XRController[] controlsOf = new XRController[2];

	// OWNER TOOL (not in the build): GorillaSim's WASD, standing in for the left stick on a PC.
	public static bool DeskOn;
	public static Vector2 DeskLeft;

	// The computer's STICK DEADZONE (SETTINGS page), in percent (25 to 70), kept on the device.
	public static int DeadzonePercent
	{
		get
		{
			if (deadzonePercent < 0)
			{
				deadzonePercent = Mathf.Max(Mathf.Min(PlayerPrefs.GetInt("Gilla.StickDeadzone", 25), 70), 25);
			}
			return deadzonePercent;
		}
		set
		{
			deadzonePercent = Mathf.Max(Mathf.Min(value, 70), 25);
			PlayerPrefs.SetInt("Gilla.StickDeadzone", deadzonePercent);
			PlayerPrefs.Save();
		}
	}

	public static float Deadzone => DeadzonePercent / 100f;

	public static bool DeadzoneIsNormal => DeadzonePercent == 25;

	// The computer's RESET STICKS.
	public static void ResetSticks()
	{
		DeadzonePercent = 25;
		ForgetTouch();
		Debug.Log("[GillaSticks] sticks reset: deadzone back to " + 25.ToString() + "%, drift and touch sensors learned again");
	}

	[RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
	private static void Forget()
	{
		ForgetTouch();
		TestRaw = null;
		deadzonePercent = -1;
		screenButtonsAt = -10;
		TestClicks = -1;
		// OWNER TOOL (not in the build)
		DeskOn = false;
		DeskLeft = Vector2.zero;
	}

	// Forgets everything learnt about the sticks (new controllers: they'll be learnt again).
	public static void ForgetTouch()
	{
		for (int h = 0; h < 2; h++)
		{
			touchWorks[h] = false;
			touchedAt[h] = -float.MaxValue;
			toldAt[h] = -float.MaxValue;
			restAt[h] = -float.MaxValue;
			gripped[h] = false;
			doubted[h] = false;
			middleAt[h] = -float.MaxValue;
			pushing[h] = false;
			holding[h] = false;
			holdBase[h] = Vector2.zero;
			letGoAt[h] = -float.MaxValue;
			squeezedAt[h] = -float.MaxValue;
			nearAt[h] = -float.MaxValue;
			pushPeak[h] = 0f;
			pushWay[h] = Vector2.zero;
			pushOverAt[h] = -float.MaxValue;
		}
		for (int k = 0; k < rest.Length; k++)
		{
			rest[k] = Vector2.zero;
		}
	}

	public static Vector2 Read(XRNode hand, float deadzone = 0.15f, bool trustPushes = false)
	{
		// OWNER TOOL (not in the build): the desktop rig's WASD for the left stick.
		if (DeskOn && hand == XRNode.LeftHand)
		{
			return DeskLeft;
		}
		bool left = hand == XRNode.LeftHand;
		int h = left ? 0 : 1;
		if (TestRaw != null)
		{
			(Vector2 stick, bool feels, bool touched, float grip) r = TestRaw(h);
			return Kept(left, r.stick, r.feels, r.touched, r.grip, deadzone, trustPushes);
		}
		Vector2 best = Vector2.zero;
		bool feelsAny = false;
		bool touchedAny = false;
		float gripMost = 0f;
		foreach (InputDevice d in Controllers(hand))
		{
			if (!d.isValid)
			{
				continue;
			}
			if (d.TryGetFeatureValue(CommonUsages.primary2DAxis, out Vector2 v) && v.sqrMagnitude > best.sqrMagnitude)
			{
				best = v;
			}
			bool ok = d.TryGetFeatureValue(CommonUsages.primary2DAxisTouch, out bool t);
			feelsAny |= ok;
			if (ok)
			{
				touchedAny = t || touchedAny;
			}
			if (d.TryGetFeatureValue(CommonUsages.grip, out float g) && g > gripMost)
			{
				gripMost = g;
			}
		}
		XRController c = left ? XRController.leftHand : XRController.rightHand;
		if (c != null)
		{
			Vector2Control stickControl = Control<Vector2Control>(c, h, "thumbstick") ?? Control<Vector2Control>(c, h, "primary2DAxis");
			if (stickControl != null)
			{
				Vector2 v = stickControl.ReadValue();
				if (v.sqrMagnitude > best.sqrMagnitude)
				{
					best = v;
				}
			}
			ButtonControl touch = Control<ButtonControl>(c, h, "thumbstickTouched");
			if (touch != null)
			{
				feelsAny = true;
				touchedAny |= touch.isPressed;
			}
			AxisControl gripControl = Control<AxisControl>(c, h, "grip");
			if (gripControl != null)
			{
				float g = gripControl.ReadValue();
				gripMost = gripMost > g ? gripMost : g;
			}
		}
		return Kept(left, best, feelsAny, touchedAny, gripMost, deadzone, trustPushes);
	}

	// How far the hand's grip is squeezed (0 to 1).
	public static float Grip(XRNode hand)
	{
		if (TestRaw != null)
		{
			return TestRaw(hand != XRNode.LeftHand ? 1 : 0).grip;
		}
		return Axis(hand, CommonUsages.grip, "grip");
	}

	// How far the hand's trigger is pulled (0 to 1).
	public static float Trigger(XRNode hand)
	{
		return Axis(hand, CommonUsages.trigger, "trigger");
	}

	// The screen's own buttons were used this frame: the controllers' buttons don't count for a moment.
	public static void ScreenHasButtons()
	{
		screenButtonsAt = Time.frameCount;
	}

	public static bool Button(XRNode hand, InputFeatureUsage<bool> usage, string control)
	{
		if (Time.frameCount - screenButtonsAt < 2)
		{
			return false;
		}
		return Held(hand, usage, control);
	}

	// Whether a button of the hand's is down: on any of its controllers (usage), or the Input System's
	// control of that name.
	public static bool Held(XRNode hand, InputFeatureUsage<bool> usage, string control)
	{
		foreach (InputDevice d in Controllers(hand))
		{
			if (d.TryGetFeatureValue(usage, out bool on) && on)
			{
				return true;
			}
		}
		XRController c = hand == XRNode.LeftHand ? XRController.leftHand : XRController.rightHand;
		ButtonControl button = Control<ButtonControl>(c, hand != XRNode.LeftHand ? 1 : 0, control);
		return button != null && button.isPressed;
	}

	// Whether the hand's stick is pressed in.
	public static bool Click(XRNode hand)
	{
		if (TestClicks >= 0)
		{
			return (TestClicks & (hand != XRNode.LeftHand ? 2 : 1)) != 0;
		}
		if (Button(hand, CommonUsages.primary2DAxisClick, "thumbstickClicked"))
		{
			return true;
		}
		XRController c = hand == XRNode.LeftHand ? XRController.leftHand : XRController.rightHand;
		ButtonControl generic = Control<ButtonControl>(c, hand != XRNode.LeftHand ? 1 : 0, "primary2DAxisClick");
		return generic != null && generic.isPressed;
	}

	// Whether the hand's stick was pressed in just now (read once a frame; not read last frame, it's no new press).
	public static bool Clicked(XRNode hand)
	{
		int h = hand != XRNode.LeftHand ? 1 : 0;
		int frame = Time.frameCount;
		if (clickFrame[h] != frame)
		{
			bool now = Click(hand);
			clickNew[h] = now && !clickWas[h] && frame - clickFrame[h] < 2;
			clickWas[h] = now;
			clickFrame[h] = frame;
		}
		return clickNew[h];
	}

	// Whether the hand's controller is tracked (one that can't say counts as tracked).
	public static bool Tracked(XRNode hand)
	{
		foreach (InputDevice d in Controllers(hand))
		{
			if (!d.TryGetFeatureValue(CommonUsages.isTracked, out bool on) || on)
			{
				return true;
			}
		}
		return false;
	}

	public static bool AnyController(XRNode hand)
	{
		return Controllers(hand).Count > 0;
	}

	// The hand's controllers (every device with the hand's characteristics, and the one at its node), listed
	// once a frame while playing.
	private static List<InputDevice> Controllers(XRNode hand)
	{
		int frame = Time.frameCount;
		int h = hand != XRNode.LeftHand ? 1 : 0;
		List<InputDevice> list = controllers[h];
		if (Application.isPlaying && listedAt[h] == frame)
		{
			return list;
		}
		listedAt[h] = frame;
		list.Clear();
		InputDevices.GetDevicesWithCharacteristics(hand != XRNode.LeftHand
			? (InputDeviceCharacteristics)0x240
			: (InputDeviceCharacteristics)0x140, list);
		InputDevice atNode = InputDevices.GetDeviceAtXRNode(hand);
		if (atNode.isValid && !list.Contains(atNode))
		{
			list.Add(atNode);
		}
		list.RemoveAll(d => !d.isValid);
		return list;
	}

	// The Input System's control of that name on the hand's controller (null: it hasn't one), looked up once
	// and kept while that controller's the hand's (looked up every time outside play).
	private static T Control<T>(XRController c, int h, string name) where T : InputControl
	{
		// RECOVERY: unsure — the empty-name guard isn't seen in the build; TryGetChildControl throws on null.
		if (c == null || string.IsNullOrEmpty(name))
		{
			return null;
		}
		if (!Application.isPlaying)
		{
			return c.TryGetChildControl<T>(name);
		}
		Dictionary<(Type, string), InputControl> known = controls[h];
		if (controlsOf[h] != c)
		{
			controlsOf[h] = c;
			known.Clear();
		}
		(Type, string) key = (typeof(T), name);
		if (!known.TryGetValue(key, out InputControl found))
		{
			found = c.TryGetChildControl(name);
			known[key] = found;
		}
		return found as T;
	}

	// An axis of the hand's (the most any of its controllers, or the Input System's control, says), 0 to 1.
	private static float Axis(XRNode hand, InputFeatureUsage<float> usage, string control)
	{
		float best = 0f;
		foreach (InputDevice d in Controllers(hand))
		{
			if (d.TryGetFeatureValue(usage, out float v) && v > best)
			{
				best = v;
			}
		}
		XRController c = hand == XRNode.LeftHand ? XRController.leftHand : XRController.rightHand;
		if (c != null)
		{
			AxisControl axis = Control<AxisControl>(c, hand != XRNode.LeftHand ? 1 : 0, control);
			if (axis != null)
			{
				float v = axis.ReadValue();
				if (best <= v)
				{
					best = v;
				}
			}
		}
		return Mathf.Clamp01(best);
	}

	private static Vector2 Kept(bool left, Vector2 best, bool feels, bool touched, float grip, float deadzone, bool trustPushes)
	{
		int h = left ? 0 : 1;
		float now = Time.unscaledTime;
		Vector2 taken = Taken(h, best, feels, touched, grip, now, deadzone, trustPushes);
		if ((taken - Vector2.zero).sqrMagnitude < 1e-10f && best.sqrMagnitude > 0.04f && now - toldAt[h] > 10f
			&& !touched && touchWorks[h])
		{
			toldAt[h] = now;
			Vector2 r = rest[(left ? 0 : 2) | (gripped[h] ? 1 : 0)];
			Debug.Log("[GillaSticks] the " + (left ? "left" : "right") + " stick read (" + best.x.ToString("0.00") + ", "
				+ best.y.ToString("0.00") + ") with no thumb on it: let go (taken for its rest"
				+ (gripped[h] ? " gripped" : "") + ": (" + r.x.ToString("0.00") + ", " + r.y.ToString("0.00") + "))");
		}
		return taken;
	}

	public static Vector2 Taken(int hand, Vector2 stick, bool feels, bool touched, bool gripped, float now, float deadzone, bool trustPushes = false)
	{
		return Taken(hand, stick, feels, touched, gripped ? 1f : 0f, now, deadzone, trustPushes);
	}

	public static Vector2 Taken(int hand, Vector2 stick, bool feels, bool touched, float grip, float now, float deadzone, bool trustPushes = false)
	{
		if (grip > 0.55f)
		{
			gripped[hand] = true;
		}
		else if (grip < 0.35f)
		{
			gripped[hand] = false;
		}
		bool held = Hold(hand, stick, feels, touched, grip, now);
		bool gripNear = gripped[hand] || held || now - letGoAt[hand] < 0.2f;
		Doubt(hand, stick, feels, touched, gripNear, now);
		Vector2 gated = Gate(hand, stick, feels, touched, now, gripped[hand], trustPushes);
		Rest(hand, stick, feels, touched, gripped[hand], now);
		Vector2 taken;
		if (held)
		{
			taken = Squeezed(hand, stick, gated, now);
		}
		else if ((gated - Vector2.zero).sqrMagnitude < 1e-10f)
		{
			taken = gated;
		}
		else
		{
			taken = Off(gated, rest[(hand << 1) | (gripped[hand] ? 1 : 0)]);
		}
		return Dead(taken, deadzone);
	}

	// The grip as it's held for the stick (0.25 on, 0.15 off). As it closes, a stick already pushed well out
	// (with the thumb on it) is a push going on.
	private static bool Hold(int hand, Vector2 stick, bool feels, bool touched, float grip, float now)
	{
		bool was = holding[hand];
		if (grip > 0.25f)
		{
			holding[hand] = true;
		}
		else if (grip < 0.15f)
		{
			holding[hand] = false;
		}
		if (holding[hand] && !was)
		{
			bool noThumb = feels && !touched && touchWorks[hand] && now - touchedAt[hand] > 0.25f;
			pushing[hand] = !noThumb && stick.magnitude >= 0.45f;
			pushEnd[hand] = 0.25f;
			holdBase[hand] = pushing[hand] ? stick : Vector2.zero;
			pushPeak[hand] = pushing[hand] ? stick.magnitude : 0f;
			pushWay[hand] = pushing[hand] ? stick.normalized : Vector2.zero;
			pushFrom[hand] = holdBase[hand];
			pushOverAt[hand] = -float.MaxValue;
			settledFrom[hand] = now;
			squeezedAt[hand] = now;
			smallNearAt[hand] = now;
			nearAt[hand] = now;
			gripLow[hand] = grip;
		}
		else if (was && !holding[hand])
		{
			pushing[hand] = false;
			letGoAt[hand] = now;
		}
		else if (holding[hand])
		{
			if (gripLow[hand] + 0.2f < grip)
			{
				// squeezed harder: the stick gets a new jolt
				settledFrom[hand] = now;
				gripLow[hand] = grip;
			}
			else
			{
				gripLow[hand] = Mathf.Min(gripLow[hand], grip);
			}
		}
		return holding[hand];
	}

	// With the grip held: the stick taken from where the grip's put it (holdBase, which follows it slowly),
	// and only a quick push out from near there counts, till it comes back.
	private static Vector2 Squeezed(int hand, Vector2 stick, Vector2 gated, float now)
	{
		float dt = Mathf.Clamp(now - squeezedAt[hand], 0f, 0.1f);
		squeezedAt[hand] = now;
		Vector2 from = holdBase[hand];
		if ((gated - Vector2.zero).sqrMagnitude < 1e-10f && (stick - Vector2.zero).sqrMagnitude >= 1e-10f
			&& now - settledFrom[hand] < 0.5f)
		{
			// gated off just after the grip moved: that's the jolt, follow it quickly
			pushing[hand] = false;
			float k = Mathf.Clamp01(1f - Mathf.Exp(dt / -0.1f));
			holdBase[hand] = from + (stick - from) * k;
			smallNearAt[hand] = now;
			nearAt[hand] = now;
			return Vector2.zero;
		}
		Vector2 off = Off(stick, from);
		float m = off.magnitude;
		Vector2 d = stick - from;
		float dm = d.magnitude;
		if (pushing[hand])
		{
			pushPeak[hand] = pushPeak[hand] > dm ? pushPeak[hand] : dm;
			if (m < pushEnd[hand] || dm < pushPeak[hand] * 0.5f || Vector2.Dot(d, pushWay[hand]) < 0f)
			{
				// the push is over
				pushing[hand] = false;
				Vector2 at = PastSpring(hand, stick) ? pushFrom[hand] : stick;
				holdBase[hand] = at;
				pushOverAt[hand] = now;
				smallNearAt[hand] = now;
				nearAt[hand] = now;
				return Vector2.zero;
			}
			if (dm >= 0.15f)
			{
				pushWay[hand] = d / dm;
			}
			return off;
		}
		if (Back(hand, stick, from, now))
		{
			holdBase[hand] = stick;
			smallNearAt[hand] = now;
			nearAt[hand] = now;
			return Vector2.zero;
		}
		if (dm < 0.05f || m < 0.2f)
		{
			nearAt[hand] = now;
		}
		if (dm < 0.03f || m < 0.08f)
		{
			smallNearAt[hand] = now;
		}
		bool fromNear = dm >= 0.15f && m >= 0.45f && now - nearAt[hand] <= 0.3f;
		bool fromSmallNear = dm >= 0.15f && m >= 0.25f && now - smallNearAt[hand] <= 0.2f;
		if (fromSmallNear || fromNear)
		{
			pushing[hand] = true;
			pushEnd[hand] = m * 0.5f > 0.25f ? 0.25f : m * 0.5f;
			pushPeak[hand] = dm;
			pushWay[hand] = d / dm;
			pushFrom[hand] = from;
			return off;
		}
		// no push: where the grip's put it, followed slowly
		float slow = Mathf.Clamp01(1f - Mathf.Exp(dt * -2f));
		holdBase[hand] = from + d * slow;
		return Vector2.zero;
	}

	// Just after a push, the stick springing back toward (not past) where the push came from.
	private static bool Back(int hand, Vector2 stick, Vector2 from, float now)
	{
		Vector2 v = stick - from;
		if (v.sqrMagnitude < 1e-6f)
		{
			return false;
		}
		if (stick.magnitude < from.magnitude - 0.02f)
		{
			return true;
		}
		if (now - pushOverAt[hand] >= 0.25f)
		{
			return false;
		}
		if (Vector2.Dot(v, pushWay[hand]) >= 0f)
		{
			return false;
		}
		return !PastSpring(hand, stick);
	}

	// The stick's gone well past where the push came from, the other way.
	private static bool PastSpring(int hand, Vector2 stick)
	{
		return Vector2.Dot(stick - pushFrom[hand], pushWay[hand]) < -0.3f;
	}

	// Where the hand's stick is taken from while the grip's held, whether a push is going on, and whether
	// the grip's held.
	public static (Vector2, bool, bool) HoldOf(int hand)
	{
		return (holdBase[hand], pushing[hand], holding[hand]);
	}

	public static Vector2 Taken(int hand, Vector2 stick, bool feels, bool touched, float now, float deadzone)
	{
		return Taken(hand, stick, feels, touched, false, now, deadzone, false);
	}

	// The stick read from where it rests (at) instead of its middle, stretched so its rim's still its rim.
	private static Vector2 Off(Vector2 stick, Vector2 at)
	{
		float atSqr = at.x * at.x + at.y * at.y;
		Vector2 v = stick - at;
		if (atSqr < 0.0001f)
		{
			return v;
		}
		float m = v.magnitude;
		if (m < 1e-5f)
		{
			return v;
		}
		Vector2 d = v / m;
		float b = at.x * d.x + at.y * d.y;
		float disc = b * b - atSqr + 1f;
		if (disc < 0f)
		{
			disc = 0f;
		}
		float reach = Mathf.Max(Mathf.Sqrt(disc) - b, 0.2f);
		return d * (m / reach);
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

	// Learns where the stick rests: what it reads while the controller feels no thumb on it.
	private static void Rest(int hand, Vector2 stick, bool feels, bool touched, bool gripped, float now)
	{
		bool thumbOff = feels && !touched && touchWorks[hand] && now - touchedAt[hand] > 0.25f;
		float dt = Mathf.Clamp(now - restAt[hand], 0f, 0.1f);
		restAt[hand] = now;
		if (!thumbOff)
		{
			return;
		}
		if (stick.magnitude > (gripped ? 0.8f : 0.4f))
		{
			return;
		}
		int k = (hand << 1) | (gripped ? 1 : 0);
		Vector2 r = rest[k];
		rest[k] = r + (stick - r) * Mathf.Clamp01(1f - Mathf.Exp(dt / -0.4f));
	}

	public static Vector2 RestOf(int hand, bool gripped = false)
	{
		return rest[(hand << 1) | (gripped ? 1 : 0)];
	}

	// Whether the hand's controller's touch sensor is believed (it feels the thumb, and hasn't lied).
	public static bool Believed(int hand)
	{
		return touchWorks[hand];
	}

	// A stick that flies from its middle to its rim while its sensor feels no thumb: the sensor's missing the
	// thumb, so it's not believed again this run (and what was learnt of the stick's rest from it is dropped).
	private static void Doubt(int hand, Vector2 stick, bool feels, bool touched, bool gripped, float now)
	{
		float m = stick.magnitude;
		if (m < 0.3f)
		{
			middleAt[hand] = now;
		}
		if (doubted[hand] || !feels || !touchWorks[hand] || gripped || touched)
		{
			return;
		}
		if (m < 0.7f || now - touchedAt[hand] <= 0.25f)
		{
			return;
		}
		if (now - middleAt[hand] > 0.5f)
		{
			return;
		}
		doubted[hand] = true;
		touchWorks[hand] = false;
		rest[(hand << 1) | 1] = Vector2.zero;
		rest[hand << 1] = Vector2.zero;
		Debug.Log("[GillaSticks] the " + (hand == 0 ? "left" : "right") + " stick went from the middle to ("
			+ stick.x.ToString("0.00") + ", " + stick.y.ToString("0.00")
			+ ") with its sensor feeling no thumb: it's missing the thumb, not believed again this run");
	}

	// The hand's stick, gated: on a controller that feels the thumb, nothing gets through with no thumb on
	// it (but a hard push, ungripped, when pushes are trusted).
	public static Vector2 Gate(int hand, Vector2 stick, bool feels, bool touched, float now, bool gripped = false, bool trustPushes = false)
	{
		if (feels && touched)
		{
			if (!doubted[hand])
			{
				touchWorks[hand] = true;
			}
			touchedAt[hand] = now;
		}
		if (!feels || !touchWorks[hand] || touched)
		{
			return stick;
		}
		if (now - touchedAt[hand] <= 0.25f)
		{
			return stick;
		}
		if (trustPushes && !gripped && stick.magnitude >= 0.7f)
		{
			return stick;
		}
		return Vector2.zero;
	}
}
