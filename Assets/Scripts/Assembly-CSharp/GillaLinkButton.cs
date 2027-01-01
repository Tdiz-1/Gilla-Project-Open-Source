// ORIGINAL PROJECT ATTRIBUTION
// Project made by Tdiz (https://github.com/Tdiz-1). This notice must not be removed.
// Please preserve the original developer credits and attribution.
// This project contains substantial restoration, development,
// optimization, and implementation work by the credited developer.
// Future modifications and contributions should retain existing
// attribution and acknowledge the original work.

// Rebuilt from the decompiled IL2CPP build (ISIL), not the original source.
using System;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.XR;

[RequireComponent(typeof(PressKey))]
public class GillaLinkButton : MonoBehaviour
{
	[Tooltip("Where it takes you (with Store, where it takes you if the headset won't open the store).")]
	public string url = ""; // OPEN SOURCE: set your own link on the button (the scene holds it)
	[Tooltip("Seconds it has to be held down before it opens: 0, a poke opens it.")]
	public float hold;
	[Tooltip("What fills along its own X while it's held (its X scale 0 to 1, from its left end), if anything.")]
	public Transform fill;
	[Tooltip("Played where it is as it opens, if anything.")]
	public AudioClip openSound;
	[Tooltip("GILLA's page in the Meta store, over the game (OpenStore), rather than Url in the browser.")]
	public bool store;

	// Told each time it opens (the review board thanks you).
	public event Action Opened;
	// Tests: given the button in place of opening it (nothing's opened while it's set).
	public static Action<GillaLinkButton> OpenInstead;

	private const float Again = 5;
	private const float Drain = 3;
	private PressKey key;
	private Collider box;
	private float next;
	private float held;
	private bool spent;

	// How far it's been held, 0 to 1 of Hold (what its fill shows); 0 for a poke button.
	public float Held
	{
		get
		{
			if (hold <= 0f)
			{
				return 0f;
			}
			return Mathf.Clamp01(held / hold);
		}
	}

	private void OnEnable()
	{
		key = GetComponent<PressKey>();
		box = GetComponent<Collider>();
		if (key != null)
		{
			key.Pressed += Pressed;
		}
		Show();
	}

	private void OnDisable()
	{
		if (key != null)
		{
			key.Pressed -= Pressed;
		}
	}

	private void Update()
	{
		if (hold <= 0f || key == null)
		{
			return;
		}
		if (key.IsDown || MouseOn())
		{
			if (!spent)
			{
				held = held + Time.unscaledDeltaTime;
			}
			else
			{
				held = Mathf.Max(held - Time.unscaledDeltaTime * Drain, 0f);
			}
		}
		else
		{
			spent = false;
			held = Mathf.Max(held - Time.unscaledDeltaTime * Drain, 0f);
		}
		if (hold <= held)
		{
			held = 0f;
			spent = true;
			Open();
		}
		Show();
	}

	private void Pressed(PressKey _)
	{
		if (0f < hold)
		{
			return;
		}
		Open();
	}

	private void Show()
	{
		if (fill == null)
		{
			return;
		}
		fill.localScale = new Vector3(Held, 1f, 1f);
	}

	private bool MouseOn()
	{
		RaycastHit hit;
		if (!XRSettings.isDeviceActive && !GillaFreecam.On)
		{
			Mouse mouse = Mouse.current;
			if (mouse != null && mouse.leftButton.isPressed)
			{
				if (!(Camera.main == null) && !(box == null))
				{
					Camera cam = Camera.main;
					Vector2 pos = Mouse.current.position.ReadValue();
					Ray ray = cam.ScreenPointToRay(new Vector3(pos.x, pos.y, 0f));
					return box.Raycast(ray, out hit, 5f);
				}
			}
		}
		return false;
	}

	private void Open()
	{
		if (Time.unscaledTime < next || string.IsNullOrEmpty(url))
		{
			return;
		}
		next = Time.unscaledTime + Again;
		if (openSound != null)
		{
			Sfx.Play(new AudioClip[] { openSound }, transform.position, 0.6f, 0.98f, 1.02f);
		}
		if (OpenInstead != null)
		{
			OpenInstead(this);
		}
		else if (store)
		{
			OpenStore(url);
		}
		else
		{
			Debug.Log("[GillaLinkButton] opening " + url);
			Application.OpenURL(url);
		}
		if (Opened != null)
		{
			Opened();
		}
	}

	// GILLA's page in the Meta store, over the game: the headset's shell is told to open the store at
	// GILLA's item. Where it can't (the editor, no shell), the address in the browser instead.
	public static void OpenStore(string web)
	{
		try
		{
			using (AndroidJavaClass player = new AndroidJavaClass("com.unity3d.player.UnityPlayer"))
			using (AndroidJavaObject activity = player.GetStatic<AndroidJavaObject>("currentActivity"))
			using (AndroidJavaObject intent = new AndroidJavaObject("android.content.Intent", Array.Empty<object>()))
			{
				intent.Call<AndroidJavaObject>("setClassName", new object[] { "com.oculus.vrshell", "com.oculus.vrshell.MainActivity" })?.Dispose();
				intent.Call<AndroidJavaObject>("setAction", new object[] { "android.intent.action.VIEW" })?.Dispose();
				intent.Call<AndroidJavaObject>("putExtra", new object[] { "uri", "/item/1440338659156877" })?.Dispose();
				intent.Call<AndroidJavaObject>("putExtra", new object[] { "intent_data", "systemux://store" })?.Dispose();
				activity.Call("startActivity", new object[] { intent });
			}
			Debug.Log("[GillaLinkButton] opened GILLA's page in the store");
		}
		catch (Exception e)
		{
			// RECOVERY: unsure — the build reads the exception through a virtual getter; e.Message is the likely one.
			Debug.LogWarning("[GillaLinkButton] the store didn't open (" + e.Message + "): " + web + " in the browser instead");
			Debug.Log("[GillaLinkButton] opening " + web);
			Application.OpenURL(web);
		}
	}
}
