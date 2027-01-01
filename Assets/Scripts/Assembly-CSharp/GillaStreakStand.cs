// ORIGINAL PROJECT ATTRIBUTION
// Project made by Tdiz (https://github.com/Tdiz-1). This notice must not be removed.
// Please preserve the original developer credits and attribution.
// This project contains substantial restoration, development,
// optimization, and implementation work by the credited developer.
// Future modifications and contributions should retain existing
// attribution and acknowledge the original work.

// Rebuilt from the decompiled build (Cpp2IL ISIL + ARM64 of GillaStreakStand): not in the project before.
// The RECOVER STREAK stand: made at runtime from the Gilla_StreakStand prefab, by BE THE MONSTER's leaderboard
// (MonsterLeaderboard), its screen wearing the leaderboard's screen material. It tells you about your lost win
// streak and how long is left to buy it back, and its button (touched with a fingertip, or clicked with the
// mouse off the headset) is held to buy it back: GillaStreakBoard.Buy does the checking and paying.
using System;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;
using UnityEngine.XR;
using PlayFab;

public class GillaStreakStand : MonoBehaviour
{
	// Where the stand stands, in MonsterLeaderboard's space, and which way it faces.
	public static readonly Vector3 At = new Vector3(-5.67f, 0f, -9.8f);

	public static readonly Quaternion Facing = Quaternion.Euler(0f, -90f, 0f);

	// The screen on the prefab, in the stand's space: its centre, the way it faces and its up.
	public static readonly Vector3 ScreenAt = new Vector3(0f, 1.0538f, 0.1517f);

	public static readonly Vector3 ScreenNormal = new Vector3(0f, 0.4226f, 0.9063f);

	public static readonly Vector3 ScreenUp = new Vector3(0f, 0.9063f, -0.4226f);

	// The buy button, in screen pixels (from the top).
	public static readonly RectInt BuyRect = new RectInt(70, 190, 180, 42);

	public Renderer screen;

	public Transform glass;

	public TextAsset titleFont;

	public TextAsset textFont;

	public AudioClip doneSound;

	public AudioClip nopeSound;

	public AudioClip fillSound;

	private static readonly int BaseMap = Shader.PropertyToID("_BaseMap");

	private Texture2D tex;

	private Color32[] px;

	private MaterialPropertyBlock block;

	private ScreenFont title;

	private ScreenFont text;

	private string shown;

	private float holdFill;

	private float pressFlash;

	private float nextDraw;

	private bool hovering;

	private bool mouseDown;

	private readonly bool[] down = new bool[2];

	private string banner = "";

	private bool bannerBad;

	private float bannerUntil;

	public string Showing => shown ?? "";

	[RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
	private static void Hook()
	{
		SceneManager.sceneLoaded -= Loaded;
		SceneManager.sceneLoaded += Loaded;
		Make();
	}

	private static void Loaded(Scene scene, LoadSceneMode mode)
	{
		Make();
	}

	// Makes the stand by MonsterLeaderboard (once: the one there already is returned).
	public static GillaStreakStand Make()
	{
		GillaLeaderboard source = null;
		GillaLeaderboard[] all = UnityEngine.Object.FindObjectsByType<GillaLeaderboard>(FindObjectsSortMode.InstanceID);
		for (int i = 0; i < all.Length; i++)
		{
			if (all[i] != null && all[i].name == "MonsterLeaderboard")
			{
				source = all[i];
				break;
			}
		}
		if (source == null)
		{
			return null;
		}
		Transform there = source.transform.Find("StreakStand");
		if (there != null)
		{
			return there.GetComponent<GillaStreakStand>();
		}
		GameObject prefab = GillaContent.ScaleFogGroup<GameObject>("Gilla_StreakStand");
		if (prefab == null)
		{
			Debug.LogWarning("[GillaStreakStand] no Gilla_StreakStand to make the RECOVER STREAK stand from");
			return null;
		}
		Transform screenFrom = source.transform.Find("Screen");
		Renderer screenShown = screenFrom != null ? screenFrom.GetComponent<Renderer>() : null;
		Material screenMat = screenShown != null ? screenShown.sharedMaterial : null;
		if (screenMat == null)
		{
			Debug.LogWarning("[GillaStreakStand] BE THE MONSTER's leaderboard has no screen to match: no RECOVER STREAK stand");
			return null;
		}
		// Made under a switched-off holder, so nothing on it wakes before it's set up.
		GameObject making = new GameObject("StreakStand (making)");
		making.SetActive(false);
		GameObject made = UnityEngine.Object.Instantiate(prefab, making.transform, false);
		made.name = "StreakStand";
		Transform root = made.transform;
		Quaternion facing = Quaternion.LookRotation(-ScreenNormal, ScreenUp);
		GameObject quad = GameObject.CreatePrimitive(PrimitiveType.Quad);
		quad.name = "Screen";
		quad.layer = made.layer;
		Transform qt = quad.transform;
		qt.SetParent(root, false);
		qt.localPosition = ScreenAt + ScreenNormal * 0.003f;
		qt.localRotation = facing;
		qt.localScale = new Vector3(0.62f, 0.465f, 1f);
		UnityEngine.Object.Destroy(quad.GetComponent<Collider>());
		Renderer shownOn = quad.GetComponent<Renderer>();
		shownOn.sharedMaterial = screenMat;
		shownOn.shadowCastingMode = ShadowCastingMode.Off;
		// The glass: where the screen is, unscaled, so fingertips are measured in metres from it.
		GameObject glassFrame = new GameObject("GlassFrame");
		Transform gt = glassFrame.transform;
		gt.SetParent(root, false);
		gt.localPosition = qt.localPosition;
		gt.localRotation = facing;
		GillaStreakStand stand = made.GetComponent<GillaStreakStand>();
		if (stand == null)
		{
			stand = made.AddComponent<GillaStreakStand>();
		}
		stand.screen = shownOn;
		stand.glass = gt;
		stand.titleFont = source.titleFont;
		stand.textFont = source.textFont;
		stand.doneSound = source.sentSound;
		stand.nopeSound = source.nopeSound;
		stand.fillSound = source.pageSound;
		root.SetParent(source.transform, false);
		root.localPosition = At;
		root.localRotation = Facing;
		foreach (Transform t in made.GetComponentsInChildren<Transform>(true))
		{
			t.gameObject.layer = source.gameObject.layer;
		}
		UnityEngine.Object.Destroy(making);
		Debug.Log("[GillaStreakStand] the RECOVER STREAK stand, by MonsterLeaderboard at " + root.position.ToString());
		return stand;
	}

	private void OnEnable()
	{
		shown = null;
		nextDraw = 0f;
	}

	private void Update()
	{
		if (!Application.isPlaying)
		{
			return;
		}
		GillaStreakBoard.Chase();
		bool near = Near();
		float dt = Time.unscaledDeltaTime;
		if (pressFlash > 0f)
		{
			pressFlash = Mathf.Max(0f, pressFlash - dt);
		}
		if (near)
		{
			Touch(dt);
		}
		else
		{
			if (holdFill > 0f)
			{
				holdFill = 0f;
			}
			if (tex != null)
			{
				return;
			}
		}
		if (Time.unscaledTime < nextDraw)
		{
			return;
		}
		nextDraw = Time.unscaledTime + 0.1f;
		Redraw(false);
	}

	private bool Near()
	{
		Camera cam = Camera.main;
		if (screen == null)
		{
			return false;
		}
		if (cam == null)
		{
			return true;
		}
		return (cam.transform.position - screen.transform.position).sqrMagnitude < 64f;
	}

	// Fingertips on the button press it (and keep holding it); the mouse does the same off the headset.
	private void Touch(float dt)
	{
		Transform[] tips = SharedFingertips();
		bool hover = false;
		bool holding = false;
		for (int i = 0; i < 2; i++)
		{
			if (glass == null || tips == null || i >= tips.Length || tips[i] == null)
			{
				continue;
			}
			Vector3 local = glass.InverseTransformPoint(tips[i].position);
			bool inside = Inside(BuyRect, ToPixel(local));
			bool touching = false;
			if (inside && local.z > -0.015f)
			{
				if (local.z < 0.03f)
				{
					if (!down[i])
					{
						Press(i);
					}
					hover = true;
					Hold(dt, i);
					holding = true;
					touching = true;
				}
			}
			else
			{
				hover |= inside && local.z > -0.08f && local.z < 0.03f;
			}
			down[i] = touching;
		}
		if (!XRSettings.isDeviceActive && Mouse.current != null && Camera.main != null && glass != null)
		{
			Camera cam = Camera.main;
			Ray ray = cam.ScreenPointToRay(Mouse.current.position.ReadValue());
			Plane plane = new Plane(-glass.forward, glass.position);
			bool pressed = Mouse.current.leftButton.isPressed;
			if (plane.Raycast(ray, out float t) && t < 6f)
			{
				bool inside = Inside(BuyRect, ToPixel(glass.InverseTransformPoint(ray.origin + ray.direction * t)));
				hover |= inside;
				if (inside && pressed)
				{
					if (!mouseDown)
					{
						Press(-1);
					}
					Hold(dt, -1);
					mouseDown = pressed;
					holding = true;
					hovering = hover;
					return;
				}
			}
			mouseDown = pressed;
		}
		if (!holding && holdFill > 0f)
		{
			holdFill = Mathf.MoveTowards(holdFill, 0f, dt * 3f);
		}
		hovering = hover;
	}

	// RECOVERY: unsure — the build reads PressKey.Fingertips (the keys' shared fingertips: the first-person ape's
	// index fingertips), which the project's PressKey doesn't expose yet. Found here the way the keys find them.
	private static Transform[] SharedFingertips()
	{
		PressKey[] all = UnityEngine.Object.FindObjectsByType<PressKey>(FindObjectsSortMode.None);
		for (int i = 0; i < all.Length; i++)
		{
			PressKey k = all[i];
			if (k == null || k.fingertips == null)
			{
				continue;
			}
			Transform[] f = k.fingertips;
			for (int j = 0; j < f.Length; j++)
			{
				if (f[j] != null && f[j].gameObject.activeInHierarchy)
				{
					return f;
				}
			}
		}
		return null;
	}

	// finger: 0 left hand, 1 right, -1 the mouse.
	private void Press(int finger)
	{
		pressFlash = 0.15f;
		if (finger >= 0)
		{
			InputDevices.GetDeviceAtXRNode(finger == 0 ? XRNode.LeftHand : XRNode.RightHand).SendHapticImpulse(0u, 0.35f, 0.04f);
		}
		string why = GillaStreakBoard.Why();
		if (why != null && why != "NOTHING TO BUY BACK")
		{
			banner = why;
			bannerBad = true;
			bannerUntil = Time.unscaledTime + 4f;
			Play(nopeSound, 0.7f);
		}
	}

	// Held for 1.2 s it buys the streak back.
	private void Hold(float dt, int finger)
	{
		if (GillaStreakBoard.Why() != null)
		{
			return;
		}
		if (holdFill == 0f)
		{
			Play(fillSound, 0.5f);
		}
		holdFill = Mathf.Min(1f, holdFill + dt / 1.2f);
		if (finger >= 0)
		{
			InputDevices.GetDeviceAtXRNode(finger == 0 ? XRNode.LeftHand : XRNode.RightHand).SendHapticImpulse(0u, holdFill * 0.3f + 0.1f, dt);
		}
		if (holdFill < 1f)
		{
			return;
		}
		holdFill = 0f;
		banner = "OPENING THE CHECKOUT...";
		bannerBad = false;
		bannerUntil = Time.unscaledTime + 4f;
		if (!GillaStreakBoard.Buy(delegate(string line, bool bad)
		{
			if (line.Length < 1)
			{
				banner = "";
			}
			else
			{
				banner = line;
				bannerBad = bad;
				bannerUntil = Time.unscaledTime + 4f;
			}
			if (!bad && line.Length >= 1)
			{
				Play(doneSound, 0.6f);
			}
		}))
		{
			banner = "";
		}
	}

	private void Say(string s, bool bad)
	{
		banner = s;
		bannerBad = bad;
		bannerUntil = Time.unscaledTime + 4f;
	}

	private void Play(AudioClip clip, float volume)
	{
		if (clip == null || screen == null)
		{
			return;
		}
		Sfx.Play(new AudioClip[] { clip }, screen.transform.position, volume, 0.97f, 1.03f);
	}

	private static bool Inside(RectInt r, Vector2Int p)
	{
		return p.x >= r.x && p.x < r.xMax && p.y >= r.y && p.y < r.yMax;
	}

	// A point in the glass's space (m) to a screen pixel (from the top left).
	private Vector2Int ToPixel(Vector3 local)
	{
		Vector2 size = screen != null ? new Vector2(screen.transform.lossyScale.x, screen.transform.lossyScale.y) : Vector2.one;
		return new Vector2Int(Mathf.FloorToInt((local.x / size.x + 0.5f) * 320f), Mathf.FloorToInt((0.5f - local.y / size.y) * 240f));
	}

	public void Redraw(bool force)
	{
		if (screen == null)
		{
			return;
		}
		int mine = GillaWinStreak.Mine;
		int bestEver = Mathf.Max(GillaWinStreak.Best, mine);
		int lost = GillaWinStreak.Lost;
		bool canBack = GillaWinStreak.CanBuyBack;
		bool paying = GillaStreakBoard.Paying;
		bool held = GillaStreakBoard.Held;
		bool serverSaid = GillaWinStreak.ServerSaid;
		string clock = canBack ? GillaStreakBoard.Clock(GillaWinStreak.BackLeft) : "";
		string price = GillaPurchases.MergeStage(GillaWinStreak.BackSku) ?? GillaWinStreak.BackUsd;
		string why = GillaStreakBoard.Why();
		bool showBanner = banner.Length >= 1 && Time.unscaledTime < bannerUntil;
		string state = paying ? "paying" : (canBack ? "lost" : (held ? "held" : (!serverSaid ? "waiting" : "none")));
		string key = string.Concat(new string[]
		{
			state,
			" lost ", (canBack || paying ? lost : 0).ToString(),
			" left ", clock,
			" mine ", mine.ToString(),
			" best ", bestEver.ToString(),
			" price ", price,
			" why ", why,
			" fill ", Mathf.RoundToInt(holdFill * 24f).ToString(),
			" flash ", (pressFlash > 0f).ToString(),
			" hover ", hovering.ToString(),
			" banner ", showBanner ? banner : "",
			" gave ", GillaWinStreak.Gave.ToString(),
			" v", GillaStreakBoard.Version.ToString()
		});
		if (!force && key == shown && tex != null)
		{
			return;
		}
		shown = key;
		if (tex == null)
		{
			tex = new Texture2D(320, 240, TextureFormat.RGBA32, true);
			tex.filterMode = FilterMode.Point;
			tex.wrapMode = TextureWrapMode.Clamp;
			tex.hideFlags = HideFlags.HideAndDontSave;
			tex.name = "GillaStreakStand";
			px = new Color32[320 * 240];
		}
		GillaBoardLook.Clear(px, 320, 240);
		GillaBoardLook.Frame(px, 320, 240, 3);
		if (title == null)
		{
			title = titleFont != null ? new ScreenFont(titleFont.text) : null;
		}
		if (text == null)
		{
			text = textFont != null ? new ScreenFont(textFont.text) : null;
		}
		ScreenFont.Style soft = new ScreenFont.Style { scale = 1, colours = GillaBoardLook.Soft };
		ScreenFont.Style dim = new ScreenFont.Style { scale = 1, colours = GillaBoardLook.Dim };
		ScreenFont.Style white = new ScreenFont.Style { scale = 1, colours = GillaBoardLook.White };
		ScreenFont.Style red = new ScreenFont.Style { scale = 1, colours = GillaBoardLook.Red };
		Line(title, 160, 8, "Recover Streak", new ScreenFont.Style { scale = 2, colours = GillaBoardLook.White }, true);
		GillaBoardLook.Rule(px, 320, 240, 8, 311, 30);
		if (paying)
		{
			Line(text, 160, 42, "BUYING BACK YOUR STREAK OF " + Mathf.Max(0, lost), white, true);
			Big(Mathf.Max(lost, GillaWinStreak.LastGiven), 62, true);
			Line(text, 160, 104, "PAID: GETTING IT BACK...", soft, true);
			Line(text, 160, 120, "IT GOES ON TOP OF YOUR STREAK NOW (" + mine + ")", dim, true);
		}
		else if (canBack)
		{
			Line(text, 160, 40, "YOUR STREAK OF " + lost + " ENDED", red, true);
			Big(lost, 56, true);
			Line(text, 160, 96, "BUY IT BACK WITHIN", soft, true);
			Line(title, 160, 108, clock, new ScreenFont.Style { scale = 2, colours = GillaBoardLook.White }, true);
			Line(text, 160, 136, "NOW " + mine + "    WITH IT BACK " + (lost + mine), dim, true);
			Line(text, 160, 150, "IT GOES ON TOP OF THE WINS SINCE", dim, true);
		}
		else if (held)
		{
			Line(text, 160, 42, "PAID FOR A BUY-BACK", white, true);
			Line(text, 160, 58, "IT BRINGS BACK YOUR NEXT LOST STREAK", soft, true);
			Line(text, 160, 70, "OF " + 3 + " OR MORE, WITHIN 12 HOURS", dim, true);
			Line(text, 160, 96, "YOUR STREAK", dim, true);
			Big(mine, 108, mine > 0);
		}
		else if (serverSaid)
		{
			Line(text, 160, 40, "NO LOST STREAK TO BUY BACK", soft, true);
			Line(text, 160, 56, "YOUR STREAK", dim, true);
			Big(mine, 68, mine > 0);
			Line(text, 160, 108, "YOUR BEST " + bestEver, soft, true);
			Rules(130);
		}
		else
		{
			Line(text, 160, 60, PlayFabClientAPI.IsClientLoggedIn() ? "LOADING YOUR STREAK..." : "NOT SIGNED IN", soft, true);
			Rules(122);
		}
		Button(why, price, canBack || paying, held && !canBack);
		if (showBanner)
		{
			int w = Measure(text, banner, 1) + 16;
			Fill(160 - w / 2, 166, w, 18, GillaBoardLook.Band);
			Line(text, 160, 171, banner, bannerBad ? red : white, true);
		}
		tex.SetPixels32(px);
		tex.Apply(true);
		if (block == null)
		{
			block = new MaterialPropertyBlock();
		}
		screen.GetPropertyBlock(block);
		block.SetTexture(BaseMap, tex);
		screen.SetPropertyBlock(block);
	}

	private void Rules(int y)
	{
		Line(text, 160, y, "LOSE A STREAK OF " + 3 + " OR MORE?", new ScreenFont.Style { scale = 1, colours = GillaBoardLook.Soft }, true);
		Line(text, 160, y + 12, "BUY IT BACK HERE FOR 12 HOURS AFTER", new ScreenFont.Style { scale = 1, colours = GillaBoardLook.White }, true);
		Line(text, 160, y + 24, "EVEN IF YOU LEAVE AND COME BACK", new ScreenFont.Style { scale = 1, colours = GillaBoardLook.Dim }, true);
	}

	// A big number, with a flame before it when lit.
	private void Big(int n, int y, bool lit)
	{
		string s = Mathf.Max(0, n).ToString();
		int w = Measure(title, s, 3);
		int x = -((w + 21) / 2);
		if (lit)
		{
			Flame(x + 160, y + 1, 3);
		}
		Line(title, x + 181, y, s, new ScreenFont.Style { scale = 3, bold = true, colours = lit ? GillaBoardLook.Gold : GillaBoardLook.Dim }, false);
	}

	// The buy button: why it can't be bought now (why), or HOLD TO BUY IT BACK and the price, filling as it's held.
	private void Button(string why, string price, bool forSale, bool kept)
	{
		RectInt r = BuyRect;
		if (why != null)
		{
			Fill(r.x, r.y, r.width, r.height, GillaBoardLook.Band);
		}
		else
		{
			Fill(r.x, r.y, r.width, r.height, hovering ? GillaBoardLook.PickedBand : GillaBoardLook.OtherBand);
			if (holdFill > 0f)
			{
				Fill(r.x, r.y, Mathf.RoundToInt(holdFill * r.width), r.height, GillaBoardLook.Edge);
			}
			if (pressFlash > 0f)
			{
				Fill(r.x, r.y, r.width, r.height, GillaBoardLook.PickedBand);
			}
		}
		GillaBoardLook.Box(px, 320, 240, r.x, r.y, r.width, r.height, why != null ? GillaBoardLook.Edge : GillaBoardLook.Solid);
		int cx = r.x + r.width / 2;
		if (why != null)
		{
			if (kept && why == "NOTHING TO BUY BACK")
			{
				why = "PAID: KEPT FOR LATER";
			}
			Line(text, cx, r.y + 15, why, new ScreenFont.Style { scale = 1, colours = forSale ? GillaBoardLook.Soft : GillaBoardLook.Dim }, true);
			return;
		}
		Line(text, cx, r.y + 7, "HOLD TO BUY IT BACK", new ScreenFont.Style { scale = 1, colours = GillaBoardLook.White }, true);
		Line(text, cx, r.y + 22, price, new ScreenFont.Style { scale = 1, bold = true, colours = GillaBoardLook.Gold }, true);
	}

	// The board's flame, each pixel scale px.
	private void Flame(int x, int y, int scale)
	{
		byte[] rows = GillaStreakBoard.FlameRows;
		byte[] heart = GillaStreakBoard.FlameHeart;
		for (int r = 0; r < rows.Length; r++)
		{
			Color32 c = Color32.Lerp(GillaStreakBoard.FlameTip, GillaStreakBoard.FlameFoot, r / (float)(rows.Length - 1));
			int yy = y + r * scale;
			int xx = x;
			for (int b = 4; b >= 0; b--, xx += scale)
			{
				int bit = 1 << b;
				if ((rows[r] & bit) == 0)
				{
					continue;
				}
				Fill(xx, yy, scale, scale, (heart[r] & bit) != 0 ? GillaStreakBoard.FlamePale : c);
			}
		}
	}

	private static int Measure(ScreenFont font, string s, int scale = 1)
	{
		return font != null ? font.Measure(s, scale) : PixelFont.Measure(s, scale);
	}

	private void Line(ScreenFont font, int x, int y, string line, ScreenFont.Style style, bool centred)
	{
		if (string.IsNullOrEmpty(line))
		{
			return;
		}
		if (font != null)
		{
			if (centred)
			{
				font.DrawCentred(px, 320, 240, x, y, line, in style);
			}
			else
			{
				font.Draw(px, 320, 240, x, y, line, in style);
			}
			return;
		}
		int scale = Mathf.Max(1, style.scale);
		if (centred)
		{
			x -= PixelFont.Measure(line, scale) / 2;
		}
		PixelFont.Draw(px, 320, 240, x, y, line, style.colours[0], scale);
	}

	private void Fill(int x, int y, int w, int h, Color32 colour)
	{
		PixelFont.Fill(px, 320, 240, x, y, w, h, colour);
	}

	private void OnDestroy()
	{
		if (tex != null)
		{
			UnityEngine.Object.Destroy(tex);
		}
	}
}
