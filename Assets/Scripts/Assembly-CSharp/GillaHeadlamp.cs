// ORIGINAL PROJECT ATTRIBUTION
// Project made by Tdiz (https://github.com/Tdiz-1). This notice must not be removed.
// Please preserve the original developer credits and attribution.
// This project contains substantial restoration, development,
// optimization, and implementation work by the credited developer.
// Future modifications and contributions should retain existing
// attribution and acknowledge the original work.

// Rebuilt from the decompiled build (IL2CPP, ISIL and raw ARM64).
using UnityEngine;
using UnityEngine.XR;
using UnityEngine.InputSystem;
using InputDevice = UnityEngine.XR.InputDevice;
using CommonUsages = UnityEngine.XR.CommonUsages;

public class GillaHeadlamp : MonoBehaviour
{
	public float range = 14f;
	public float angle = 55f;
	public float intensity = 3f;
	public Color colour = new Color(1f, 0.93f, 0.8f, 1f);
	public AudioClip clickOn;
	public AudioClip clickOff;
	// Set (tests): what Pressed reports instead of the controls.
	public static bool? TestPressed;
	private static GillaHeadlamp instance;
	private Light lamp;
	private Transform head;
	private bool was;

	public static bool Lit { get; private set; }

	private void Start()
	{
		// Your head: the main camera, else the Player's head collider, else this object.
		GorillaLocomotion.Player player = GetComponent<GorillaLocomotion.Player>();
		Camera cam = Camera.main;
		Component source;
		if (cam)
		{
			source = cam;
		}
		else if (player && player.headCollider)
		{
			source = player.headCollider;
		}
		else
		{
			source = this;
		}
		head = source.transform;
		lamp = MakeLamp(head, range, angle, intensity, colour);
		Lit = false;
		instance = this;
	}

	private void OnDestroy()
	{
		GillaHeadlamp current = instance;
		Lit = false;
		if (current == this)
		{
			instance = null;
		}
	}

	public static void Set(bool on)
	{
		if (instance != null)
		{
			if (Lit != on)
			{
				if (!MonsterPlayer.IsMonster)
				{
					instance.Switch();
				}
			}
		}
	}

	public static Light MakeLamp(Transform head, float range, float angle, float intensity, Color colour)
	{
		GameObject go = new GameObject("Headlamp");
		go.transform.SetParent(head, false);
		go.transform.localPosition = new Vector3(0f, -0.06f, 0.08f);
		Light light = go.AddComponent<Light>();
		light.type = LightType.Spot;
		light.range = range;
		light.spotAngle = angle;
		light.innerSpotAngle = angle * 0.55f;
		light.intensity = intensity;
		light.color = colour;
		light.shadows = LightShadows.None;
		light.renderMode = LightRenderMode.ForcePixel;
		light.enabled = false;
		return light;
	}

	private void Update()
	{
		bool pressed = Pressed();
		if (pressed && !was)
		{
			if (!MonsterPlayer.IsMonster)
			{
				Switch();
			}
		}
		was = pressed;
		if (MonsterPlayer.IsMonster)
		{
			Lit = false;
		}
		if (!(lamp != null))
		{
			return;
		}
		bool enabled = lamp.enabled;
		bool lit = Lit;
		if (enabled == lit)
		{
			return;
		}
		lamp.enabled = lit;
	}

	private void Switch()
	{
		Lit = !Lit;
		AudioClip clip = Lit ? clickOn : clickOff;
		if (clip != null)
		{
			AudioClip[] clips = new AudioClip[1];
			clips[0] = clip;
			Sfx.Play(clips, head.position, 0.4f, 0.95f, 1.05f);
		}
		InputDevice device = InputDevices.GetDeviceAtXRNode(XRNode.RightHand);
		device.SendHapticImpulse(0, 0.2f, 0.03f);
	}

	private static bool Pressed()
	{
		if (TestPressed.HasValue)
		{
			return TestPressed.Value;
		}
		// B on the right hand is the dynamite's while it's held there.
		if (GillaDynamite.InHand(1))
		{
			return false;
		}
		if (GillaSticks.AnyController(XRNode.RightHand))
		{
			return GillaSticks.Button(XRNode.RightHand, CommonUsages.secondaryButton, "secondaryButton");
		}
		Keyboard keyboard = Keyboard.current;
		if (!XRSettings.isDeviceActive && keyboard != null)
		{
			return keyboard.lKey.isPressed;
		}
		return false;
	}

	[RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
	private static void Forget()
	{
		Lit = false;
		TestPressed = null;
	}
}
