// ORIGINAL PROJECT ATTRIBUTION
// Project made by Tdiz (https://github.com/Tdiz-1). This notice must not be removed.
// Please preserve the original developer credits and attribution.
// This project contains substantial restoration, development,
// optimization, and implementation work by the credited developer.
// Future modifications and contributions should retain existing
// attribution and acknowledge the original work.

// Rebuilt from the decompiled build (IL2CPP: Cpp2IL ISIL + the ARM64 of each method).
// GillaSkinCrate: the skin crate in the shop's LIMITED room (ShopFit/Decor/LimitedRoom/SkinCrate). A glass case
// with a monster turning on a turntable in it, wearing the day's skin, and a 512x312 pixel screen poked with a
// fingertip (or clicked, at a desk):
//  - the top: TODAY'S SKIN, the skin's name, whose skin it is, its rarity, its price, and every rarity's price.
//  - the odds (left): each rarity's chance (yours, once known; else the crate's rates), the day's one marked.
//  - the button (middle): held until it fills, it buys the day's skin (GillaMonsterSkins.Buy). Bought, it's
//    WEAR IT / WEARING IT (a tap puts it on or takes it off).
//  - the notices (right): the first of the server's notes (or the built-in ones) that fits.
//  - a banner over the button for a few seconds after anything happens.
// The rarity's light (dots round the turntable, the case's strip and lamp) shows the day's skin's rarity.
// It wakes (wiping on from the top) when you come near it from the front.
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.Rendering;
using UnityEngine.XR;

[ExecuteAlways]
public class GillaSkinCrate : MonoBehaviour
{
	[Tooltip("The screen (a quad; its front is its -Z side).")]
	public Renderer screen;

	[Tooltip("The turntable the monster stands on (it turns).")]
	public Transform turntable;

	[Tooltip("Where the monster stands, on the turntable (turns with it).")]
	public Transform previewSpot;

	[Tooltip("How tall (m) a monster shown on it is made.")]
	public float previewHeight = 0.7f;

	[Tooltip("The monster standing in it in the scene (the one named by Monster).")]
	public GameObject standing;

	[Tooltip("Which monster Standing is (a MonsterCatalog name).")]
	public string monster = "Grinner";

	[Tooltip("The points that poke it (the first-person ape's index fingertips), left then right. None: the keys' are borrowed.")]
	public Transform[] fingertips = new Transform[0];

	[Tooltip("Assets/Gilla/Fonts: the title's (PixelOperatorHB8), and everything else's (GillaLCD).")]
	public TextAsset titleFont;

	public TextAsset textFont;

	public AudioClip clickSound;

	public AudioClip hoverSound;

	public AudioClip fillSound;

	public AudioClip openSound;

	public AudioClip denySound;

	public AudioClip winSound;

	public AudioClip bigWinSound;

	[Tooltip("How near (m) you come for its screen to wake.")]
	public float wakeRange = 3f;

	private const int W = 512;
	private const int H = 312;

	private static readonly RectInt BuyRect = new RectInt(116, 204, 280, 84);
	private static readonly RectInt BannerRect = new RectInt(96, 180, 320, 20);
	private static readonly RectInt OddsRect = new RectInt(10, 204, 100, 84);
	private static readonly RectInt NoticeRect = new RectInt(402, 204, 100, 84);

	private static readonly string[] Notices =
	{
		"NO DUPES - ODDS GO UP AS YOU COLLECT",
		"NO DUPES - ODDS UPDATE",
		"NO DUPES",
	};

	private static readonly Color32[] Silver = GillaBoardLook.White;
	private static readonly Color32[] Soft = GillaBoardLook.Soft;
	private static readonly Color32[] Dim = GillaBoardLook.Dim;
	private static readonly Color32[] Gold = GillaBoardLook.Gold;
	private static readonly Color32[] Red = GillaBoardLook.Red;
	private static readonly Color32[] Orange = { C(255, 190, 90), C(232, 128, 30) };
	private static readonly Color32[] Green = { C(150, 255, 150), C(40, 200, 70) };
	private static readonly Color32 Line = C(150, 158, 166);
	private static readonly Color32 DimLine = C(70, 76, 82);
	private static readonly Color32 Dark = C(22, 24, 28);
	private static readonly Color32 Black = C(6, 7, 9);

	private Texture2D tex;
	private Color32[] px;
	private MaterialPropertyBlock block;
	private ScreenFont title;
	private ScreenFont text;
	private Transform glass;
	private GameObject preview;
	private readonly Dictionary<string, GameObject> previews = new Dictionary<string, GameObject>();
	private int previewSkin = -1;
	private float awake;
	private float holdFill;
	private float pressFlash;
	private float bannerUntil;
	private float boughtAt = -100f;
	private float nextBuy;
	private bool drawn;
	private bool wanted;
	private bool mouseDown;
	private bool dirty = true;
	private bool busy;
	private bool bannerBad;
	private bool hovering;
	private string banner;
	private string boughtRarity;
	private int shownCoins = -1;
	private int shownVersion = -1;
	private readonly bool[] down = new bool[2];

	private static readonly int BaseMap = Shader.PropertyToID("_BaseMap");

	private Renderer glowRing;
	private Material glowDots;
	private Material glowStrip;
	private Material glowLamp;
	private Mesh glowMesh;
	private Color stripWas;
	private Color lampWas;
	private int glowShown = -2;

	private static readonly int BaseColor = Shader.PropertyToID("_BaseColor");
	private static readonly int DotColour = Shader.PropertyToID("_Color");

	private string payingSeen = "";

	private static Color32 C(byte r, byte g, byte b)
	{
		return new Color32(r, g, b, 255);
	}

	public bool Busy => busy;

	public string Banner => Time.time < bannerUntil ? banner : null;

	public bool IsOn => awake >= 1f;

	public GameObject Preview => preview;

	public string WhyNot => Why();

	public bool Bought
	{
		get
		{
			if (!GillaMonsterSkins.ShopKnown)
			{
				return false;
			}
			string today = GillaMonsterSkins.Today;
			if (string.IsNullOrEmpty(today))
			{
				return false;
			}
			return GillaMonsterSkins.TodayBought || GillaMonsterSkins.Owns(today);
		}
	}

	public string TodayMonster => MonsterOf(GillaMonsterSkins.Today);

	public int GlowRarity => glowShown;

	public bool GlowDotsOn => glowRing != null && glowRing.enabled;

	public Color GlowDotsColour => glowDots != null ? glowDots.GetColor(DotColour) : default;

	public Color GlowStripColour => glowStrip != null ? glowStrip.GetColor(BaseColor) : default;

	public Color GlowLampColour => glowLamp != null ? glowLamp.GetColor(BaseColor) : default;

	public string OddsShown { get; private set; } = "";

	public string NoticeShown { get; private set; } = "";

	public string PricesShown { get; private set; } = "";

	public bool BannerBad => bannerBad;

	// The monster a skin is for: the skin's own, else the day's, else the one standing in it.
	private string MonsterOf(string id)
	{
		GillaSkinCatalog.Skin s = GillaSkinCatalog.Find(id);
		if (s != null && !string.IsNullOrEmpty(s.monster))
		{
			return s.monster;
		}
		if (string.IsNullOrEmpty(id))
		{
			return monster;
		}
		string today = GillaMonsterSkins.TodayMonster;
		return string.IsNullOrEmpty(today) ? monster : today;
	}

	private static GillaSkinCatalog.Rarity RarityOf(string r)
	{
		if (r == "legendary")
		{
			return GillaSkinCatalog.Rarity.Legendary;
		}
		if (r == "epic")
		{
			return GillaSkinCatalog.Rarity.Epic;
		}
		if (r == "rare")
		{
			return GillaSkinCatalog.Rarity.Rare;
		}
		return GillaSkinCatalog.Rarity.Common;
	}

	private void OnEnable()
	{
		title = titleFont != null ? new ScreenFont(titleFont.text) : null;
		text = textFont != null ? new ScreenFont(textFont.text) : null;
		if (tex != null)
		{
			return;
		}
		tex = new Texture2D(W, H, TextureFormat.RGBA32, true);
		tex.filterMode = FilterMode.Point;
		tex.wrapMode = TextureWrapMode.Clamp;
		tex.name = "GillaSkinCrate";
		tex.hideFlags = Application.isPlaying ? HideFlags.None : HideFlags.DontSave;
		px = new Color32[W * H];
		awake = 0f;
		Draw();
	}

	private void OnDisable()
	{
		if (tex != null)
		{
			if (Application.isPlaying)
			{
				Destroy(tex);
			}
			else
			{
				DestroyImmediate(tex);
			}
			tex = null;
		}
	}

	private void Start()
	{
		if (!Application.isPlaying)
		{
			return;
		}
		if (fingertips == null || fingertips.Length == 0)
		{
			foreach (PressKey key in FindObjectsByType<PressKey>(FindObjectsSortMode.None))
			{
				if (key.fingertips != null && key.fingertips.Length > 0)
				{
					fingertips = key.fingertips;
					break;
				}
			}
		}
		glass = new GameObject("GlassFrame").transform;
		if (screen != null)
		{
			glass.SetPositionAndRotation(screen.transform.position, screen.transform.rotation);
		}
		glass.SetParent(transform, true);
		if (standing != null)
		{
			previews[monster] = standing;
			SkyReflectionsOnly(standing);
		}
		preview = standing != null ? standing : PreviewOf(monster);
		MakeGlow();
		if (!GillaMonsterSkins.ShopKnown)
		{
			GillaMonsterSkins.Refresh();
		}
	}

	private void OnDestroy()
	{
		UnityEngine.Object[] made = { glowDots, glowStrip, glowLamp, glowMesh };
		foreach (UnityEngine.Object o in made)
		{
			if (o == null)
			{
				continue;
			}
			if (Application.isPlaying)
			{
				Destroy(o);
			}
			else
			{
				DestroyImmediate(o);
			}
		}
	}

	// A monster to show on the turntable (made the first time, then kept).
	private GameObject PreviewOf(string name)
	{
		if (string.IsNullOrEmpty(name))
		{
			return null;
		}
		if (previews.TryGetValue(name, out GameObject have) && have != null)
		{
			return have;
		}
		MonsterDisplay made = null;
		MonsterCatalog catalog = MonsterCatalog.Get();
		if (catalog != null)
		{
			foreach (MonsterCatalog.Entry e in catalog.monsters)
			{
				if (e != null && e.name == name)
				{
					made = MonsterDisplay.Make(e, false);
					break;
				}
			}
		}
		if (made == null)
		{
			return null;
		}
		GameObject go = made.gameObject;
		Transform parent = previewSpot != null ? previewSpot : turntable != null ? turntable : transform;
		Transform t = go.transform;
		t.SetParent(parent, false);
		t.localPosition = Vector3.zero;
		t.localRotation = Quaternion.identity;
		Bounds b = MonsterDisplay.Posed(go);
		t.localScale *= previewHeight / Mathf.Max(b.extents.y * 2f, 0.05f);
		b = MonsterDisplay.Posed(go);
		Transform spot = previewSpot != null ? previewSpot : parent;
		Vector3 foot = new Vector3(b.center.x, b.center.y - b.extents.y, b.center.z);
		t.position += spot.position - foot;
		int layer = standing != null ? FirstRendererLayer(standing, standing.layer) : gameObject.layer;
		foreach (Renderer r in go.GetComponentsInChildren<Renderer>(true))
		{
			r.shadowCastingMode = ShadowCastingMode.Off;
			r.reflectionProbeUsage = ReflectionProbeUsage.Off;
			r.gameObject.layer = layer;
		}
		previews[name] = go;
		return go;
	}

	private static int FirstRendererLayer(GameObject go, int otherwise)
	{
		SkinnedMeshRenderer r = go.GetComponentInChildren<SkinnedMeshRenderer>(true);
		return r != null ? r.gameObject.layer : otherwise;
	}

	private void Update()
	{
		if (!Application.isPlaying || screen == null || px == null)
		{
			return;
		}
		float dt = Time.deltaTime;
		Wake(dt);
		if (awake >= 1f)
		{
			Touch(dt);
		}
		if (pressFlash > 0f)
		{
			pressFlash -= dt;
			dirty = true;
		}
		if (banner != null && Time.time >= bannerUntil)
		{
			banner = null;
			dirty = true;
		}
		if (Coins.LeanCurve != shownCoins || GillaMonsterSkins.Version != shownVersion)
		{
			dirty = true;
		}
		Arrived();
		float t = Time.time - boughtAt;
		if (t < 2.6f || busy)
		{
			dirty = true;
		}
		if (turntable != null)
		{
			float speed = 24f;
			if (t < 2.4f || busy)
			{
				speed = Mathf.Clamp01(t / -2.4f + 1f) * 300f + 40f;
			}
			turntable.Rotate(Vector3.up, dt * speed, Space.Self);
		}
		ShowOnPreview();
		Glow();
		if (dirty)
		{
			Draw();
		}
	}

	public static Color GlowHue(GillaSkinCatalog.Rarity r)
	{
		switch (r)
		{
			case GillaSkinCatalog.Rarity.Rare:
				return new Color(0.04f, 0.4f, 1f, 1f);
			case GillaSkinCatalog.Rarity.Epic:
				return new Color(0.62f, 0.06f, 1f, 1f);
			case GillaSkinCatalog.Rarity.Legendary:
				return new Color(1f, 0.8f, 0.06f, 1f);
			default:
				return new Color(0.8f, 0.88f, 1f, 1f);
		}
	}

	// The rarity light: the case's strip and lamp materials are swapped for copies it can tint, and a ring of
	// glowing dots (Gilla/DotGlow) is laid round the turntable.
	private void MakeGlow()
	{
		foreach (MeshRenderer mr in GetComponentsInChildren<MeshRenderer>(true))
		{
			if (mr == screen)
			{
				continue;
			}
			if (preview != null && mr.transform.IsChildOf(preview.transform))
			{
				continue;
			}
			Material[] mats = mr.sharedMaterials;
			bool changed = false;
			for (int i = 0; i < mats.Length; i++)
			{
				Material m = mats[i];
				if (m == null)
				{
					continue;
				}
				string n = m.name;
				if (n == "ShopStrip" || n == "Shop_Strip" || n == "Shop_StripBlue")
				{
					if (glowStrip == null)
					{
						glowStrip = new Material(m);
						glowStrip.name = "ShopStrip (skin crate)";
						stripWas = glowStrip.GetColor(BaseColor);
					}
					mats[i] = glowStrip;
					changed = true;
				}
				else if (n == "ShopLamp")
				{
					if (glowLamp == null)
					{
						glowLamp = new Material(m);
						glowLamp.name = "ShopLamp (skin crate)";
						lampWas = glowLamp.GetColor(BaseColor);
					}
					mats[i] = glowLamp;
					changed = true;
				}
			}
			if (changed)
			{
				mr.sharedMaterials = mats;
			}
		}
		Shader shader = Shader.Find("Gilla/DotGlow");
		if (shader == null)
		{
			Debug.LogWarning("[GillaSkinCrate] no Gilla/DotGlow shader: the crate's glow is its line and lamp only");
			return;
		}
		glowDots = new Material(shader);
		glowDots.name = "SkinCrateGlow";
		glowDots.SetFloat("_Base", 0.85f);
		glowDots.SetFloat("_Step", 0.75f);
		glowDots.SetFloat("_Pulse", 1f);
		glowDots.SetFloat("_PulseSpeed", 0.6f);
		glowDots.SetFloat("_PulseRise", 0.09f);
		glowDots.SetFloat("_FootStays", 1f);
		glowDots.SetFloat("_DotSize", 2f);
		glowDots.SetFloat("_FadeStart", 10f);
		glowDots.SetFloat("_FadeEnd", 18f);
		float radius = 0.3f;
		if (turntable != null && turntable.TryGetComponent(out Renderer table))
		{
			float e = Mathf.Max(table.bounds.extents.x, table.bounds.extents.z);
			if (e >= 0.15f)
			{
				radius = Mathf.Min(e, 0.33f);
			}
		}
		Vector3 at;
		if (previewSpot != null)
		{
			at = previewSpot.position;
		}
		else if (turntable != null)
		{
			at = turntable.position;
		}
		else
		{
			at = transform.position + Vector3.up * 1.3f;
		}
		GameObject go = new GameObject("RarityGlow");
		go.transform.SetParent(transform, false);
		go.transform.SetPositionAndRotation(at + Vector3.up * 0.004f, Quaternion.identity);
		go.layer = gameObject.layer;
		glowMesh = StepGlow(radius + 0.015f, radius - 0.035f, 0.22f, 5, 40);
		go.AddComponent<MeshFilter>().sharedMesh = glowMesh;
		glowRing = go.AddComponent<MeshRenderer>();
		glowRing.sharedMaterial = glowDots;
		glowRing.shadowCastingMode = ShadowCastingMode.Off;
		glowRing.receiveShadows = false;
		glowRing.enabled = false;
	}

	// The light, in the day's skin's rarity (off, and the strip and lamp as they were, with none).
	private void Glow()
	{
		string today = GillaMonsterSkins.Today;
		int r;
		if (!GillaMonsterSkins.ShopKnown || string.IsNullOrEmpty(today))
		{
			r = -1;
		}
		else
		{
			GillaSkinCatalog.Skin s = GillaSkinCatalog.Find(today);
			r = s != null ? (int)s.rarity : (int)RarityOf(GillaMonsterSkins.TodayRarity);
		}
		if (r == glowShown)
		{
			return;
		}
		glowShown = r;
		if (r < 0)
		{
			if (glowRing != null)
			{
				glowRing.enabled = false;
			}
			if (glowStrip != null)
			{
				glowStrip.SetColor(BaseColor, stripWas);
			}
			if (glowLamp != null)
			{
				glowLamp.SetColor(BaseColor, lampWas);
			}
			return;
		}
		Color hue = GlowHue((GillaSkinCatalog.Rarity)r);
		if (glowDots != null)
		{
			glowDots.SetColor(DotColour, hue * 1.1f);
		}
		if (glowRing != null)
		{
			glowRing.enabled = true;
		}
		if (glowStrip != null)
		{
			glowStrip.SetColor(BaseColor, hue * 1.15f);
		}
		if (glowLamp != null)
		{
			// RECOVERY: unsure — the vector immediates of this lerp didn't disassemble cleanly; read as toward white by a quarter.
			glowLamp.SetColor(BaseColor, Color.Lerp(hue, Color.white, 0.25f) * 1.35f);
		}
	}

	// A stepped cylinder of tiers rings (r0 at the bottom to r1 at the top, h tall), seg segments round.
	private static Mesh StepGlow(float r0, float r1, float h, int tiers, int seg)
	{
		List<Vector3> verts = new List<Vector3>();
		List<Vector2> uvs = new List<Vector2>();
		List<int> tris = new List<int>();
		for (int t = 0; t < tiers; t++)
		{
			float f = tiers == 1 ? 0f : Mathf.Clamp01(t / (float)(tiers - 1));
			float y0 = t * h / tiers;
			float y1 = (t + 1) * h / tiers;
			float radius = (r1 - r0) * f + r0;
			float v = t + 0.5f;
			int first = verts.Count;
			for (int i = 0; i <= seg; i++)
			{
				float u = i / (float)seg;
				float a = i * Mathf.PI * 2f / seg;
				Vector3 ring = new Vector3(radius * Mathf.Cos(a), 0f, radius * Mathf.Sin(a));
				verts.Add(ring + Vector3.up * y0);
				uvs.Add(new Vector2(u, v));
				verts.Add(ring + Vector3.up * y1);
				uvs.Add(new Vector2(u, v));
			}
			for (int i = 0; i < seg; i++)
			{
				int b = first + i * 2;
				tris.AddRange(new[] { b, b + 2, b + 1, b + 1, b + 2, b + 3 });
			}
		}
		Mesh mesh = new Mesh();
		mesh.name = "SkinCrateGlow";
		mesh.SetVertices(verts);
		mesh.SetUVs(0, uvs);
		mesh.SetTriangles(tris, 0);
		mesh.RecalculateNormals();
		mesh.RecalculateBounds();
		return mesh;
	}

	// The turntable shows the day's skin on its monster (with none, what the standing monster wears).
	private void ShowOnPreview()
	{
		string today = GillaMonsterSkins.Today;
		string skin = string.IsNullOrEmpty(today) ? GillaMonsterSkins.WornOn(monster) : today;
		GameObject want = PreviewOf(MonsterOf(skin));
		if (want == null)
		{
			want = PreviewOf(monster);
		}
		if (want == null)
		{
			return;
		}
		if (want != preview)
		{
			foreach (GameObject g in previews.Values)
			{
				if (g != null)
				{
					g.SetActive(g == want);
				}
			}
			preview = want;
			previewSkin = -1;
		}
		int index = GillaSkinCatalog.IndexOf(skin);
		if (index == previewSkin)
		{
			return;
		}
		previewSkin = index;
		GillaMonsterSkins.Apply(preview, index);
		SkyReflectionsOnly(preview);
	}

	private static void SkyReflectionsOnly(GameObject go)
	{
		if (go == null)
		{
			return;
		}
		foreach (Renderer r in go.GetComponentsInChildren<Renderer>(true))
		{
			r.reflectionProbeUsage = ReflectionProbeUsage.Off;
		}
	}

	private void Wake(float dt)
	{
		Camera cam = Camera.main;
		Transform head = cam != null ? cam.transform : null;
		bool want = false;
		if (head != null)
		{
			Vector3 d = head.position - screen.transform.position;
			if (-Vector3.Dot(d, screen.transform.forward) > 0.15f)
			{
				float dist = d.magnitude;
				want = dist < wakeRange || (wanted && dist < wakeRange + 1f);
			}
		}
		if (want != wanted)
		{
			wanted = want;
			if (!want)
			{
				holdFill = 0f;
			}
			else if (!GillaMonsterSkins.ShopKnown)
			{
				GillaMonsterSkins.Refresh();
			}
		}
		float was = awake;
		awake = Mathf.MoveTowards(awake, want ? 1f : 0f, dt / (want ? 0.7f : 0.25f));
		if (awake != was)
		{
			dirty = true;
		}
	}

	private void Touch(float dt)
	{
		bool any = false;
		for (int i = 0; i < 2; i++)
		{
			bool pressing = false;
			Transform tip = fingertips != null && i < fingertips.Length ? fingertips[i] : null;
			if (tip != null && glass != null)
			{
				Vector3 local = glass.InverseTransformPoint(tip.position);
				float z = local.z;
				bool inside = Inside(BuyRect, ToPixel(local));
				if (inside && z > -0.015f && z < 0.03f)
				{
					if (!down[i])
					{
						Press(i);
					}
					Hold(dt, i);
					any = true;
					pressing = true;
				}
				else
				{
					any |= inside && z > -0.08f && z < 0.03f;
				}
			}
			down[i] = pressing;
		}
		Mouse mouse = Mouse.current;
		Camera cam = Camera.main;
		if (!XRSettings.isDeviceActive && mouse != null && cam != null && glass != null)
		{
			Ray ray = cam.ScreenPointToRay(mouse.position.ReadValue());
			Plane plane = new Plane(-glass.forward, glass.position);
			bool pressed = mouse.leftButton.isPressed;
			if (plane.Raycast(ray, out float enter) && enter > 0f && enter < 6f)
			{
				bool inside = Inside(BuyRect, ToPixel(glass.InverseTransformPoint(ray.GetPoint(enter))));
				any |= inside;
				if (inside && pressed)
				{
					if (!mouseDown)
					{
						Press(-1);
					}
					Hold(dt, -1);
					any = true;
				}
			}
			mouseDown = pressed;
		}
		if (!down[0] && !down[1] && !mouseDown && holdFill > 0f)
		{
			dirty = true;
			holdFill = Mathf.MoveTowards(holdFill, 0f, dt * 3f);
		}
		if (hovering != any)
		{
			if (any)
			{
				Play(hoverSound, 0.25f);
			}
			hovering = any;
			dirty = true;
		}
	}

	private void Press(int finger)
	{
		pressFlash = 0.15f;
		dirty = true;
		if (finger >= 0)
		{
			InputDevices.GetDeviceAtXRNode(finger != 0 ? XRNode.RightHand : XRNode.LeftHand).SendHapticImpulse(0u, 0.35f, 0.04f);
		}
		if (Bought)
		{
			Wear();
			return;
		}
		string why = Why();
		if (why != null)
		{
			Say(why, true);
			Play(denySound, 0.7f);
		}
	}

	// Why the button can't buy now (null: it can).
	private string Why()
	{
		if (busy)
		{
			return GillaPurchases.LineWrist ? "PAYING..." : "BUYING...";
		}
		if (!GillaMonsterSkins.ShopKnown)
		{
			string problem = GillaMonsterSkins.Problem;
			if (problem == "update")
			{
				return "NOT AVAILABLE YET";
			}
			if (problem == "server")
			{
				return "CAN'T REACH THE SERVER";
			}
			return "CHECKING...";
		}
		if (string.IsNullOrEmpty(GillaMonsterSkins.Today))
		{
			return "YOU HAVE EVERY SKIN";
		}
		if (Bought)
		{
			return "BOUGHT TODAY";
		}
		if (GillaMonsterSkins.Paying)
		{
			return "PAID: GETTING YOUR SKIN...";
		}
		if (GillaMonsterSkins.ShopStale)
		{
			return "A NEW SKIN: ONE MOMENT";
		}
		if (string.IsNullOrEmpty(GillaMonsterSkins.TodaySku))
		{
			return "NOT AVAILABLE YET";
		}
		// OPEN SOURCE: bought with coins (CloudScript BuySkin): SOON only until the server has given a coin price.
		if (GillaMonsterSkins.TodayPrice <= 0)
		{
			return "SOON";
		}
		if (Time.time < nextBuy)
		{
			return "ONE MOMENT";
		}
		return null;
	}

	private void Hold(float dt, int finger)
	{
		if (Why() != null)
		{
			return;
		}
		if (holdFill == 0f)
		{
			Play(fillSound, 0.5f);
		}
		holdFill = Mathf.Min(holdFill + dt / 1.2f, 1f);
		if (finger >= 0)
		{
			InputDevices.GetDeviceAtXRNode(finger != 0 ? XRNode.RightHand : XRNode.LeftHand).SendHapticImpulse(0u, holdFill * 0.3f + 0.1f, dt);
		}
		dirty = true;
		if (holdFill >= 1f)
		{
			holdFill = 0f;
			Buy();
		}
	}

	// Buys the day's skin (false: it can't now; WhyNot says why).
	// GillaMonsterSkins.Buy pays through Meta's store (GillaPurchases), as the build does; nothing here asks for a sign-in.
	public bool Buy()
	{
		if (Why() != null)
		{
			return false;
		}
		busy = true;
		nextBuy = Time.time + 1.6f;
		Play(openSound, 0.8f);
		string skin = GillaMonsterSkins.Today;
		string rarity = GillaMonsterSkins.TodayRarity;
		dirty = true;
		GillaMonsterSkins.Buy(why =>
		{
			dirty = true;
			busy = false;
			if (string.IsNullOrEmpty(why))
			{
				boughtAt = Time.time;
				boughtRarity = rarity;
				GillaSkinCatalog.Skin s = GillaSkinCatalog.Find(skin);
				Say("YOURS: " + (s != null ? s.label : skin), false);
				Play(rarity == "legendary" || rarity == "epic" ? bigWinSound : winSound, 0.9f);
				return;
			}
			bool ok = why == "cancelled" || why == "paid" || why == "busy" || why == "paidbefore" || why == "paying" || why == "changed";
			string said;
			switch (why)
			{
				case "bought": said = "BOUGHT TODAY"; break;
				case "paying": said = "PAID: GETTING YOUR SKIN"; break;
				case "server": said = "CAN'T REACH THE SERVER"; break;
				case "busy": said = "ONE MOMENT"; break;
				case "paid": said = "PAID: YOUR SKIN'S ON ITS WAY"; break;
				case "owned": said = "IT'S YOURS ALREADY"; break;
				case "changed": said = "A NEW SKIN TODAY: HAVE A LOOK"; break;
				case "cancelled": said = "NOT BOUGHT"; break;
				case "paidbefore": said = "PAID BEFORE: YOUR SKIN'S ON ITS WAY"; break;
				default: said = "COULDN'T BUY IT"; break;
			}
			Say(said, !ok);
			if (!ok)
			{
				Play(denySound, 0.7f);
			}
			GillaMonsterSkins.Refresh();
		});
		return true;
	}

	// A paid skin turning up later (paid for, then granted while you weren't waiting on Buy): the fanfare then.
	private void Arrived()
	{
		if (GillaMonsterSkins.Paying)
		{
			payingSeen = GillaMonsterSkins.PayingFor ?? "";
			return;
		}
		string seen = payingSeen;
		if (seen.Length == 0)
		{
			return;
		}
		payingSeen = "";
		if (busy || !GillaMonsterSkins.Owns(seen) || Time.time - boughtAt < 2.4f)
		{
			return;
		}
		GillaSkinCatalog.Skin s = GillaSkinCatalog.Find(seen);
		boughtAt = Time.time;
		if (s != null)
		{
			switch (s.rarity)
			{
				case GillaSkinCatalog.Rarity.Rare: boughtRarity = "rare"; break;
				case GillaSkinCatalog.Rarity.Epic: boughtRarity = "epic"; break;
				case GillaSkinCatalog.Rarity.Legendary: boughtRarity = "legendary"; break;
				default: boughtRarity = "common"; break;
			}
		}
		else
		{
			boughtRarity = GillaMonsterSkins.TodayRarity;
		}
		Say("YOURS: " + (s != null ? s.label : seen), false);
		Play(boughtRarity == "legendary" || boughtRarity == "epic" ? bigWinSound : winSound, 0.9f);
	}

	// Puts the day's skin on its monster (or takes it off), once it's yours.
	public void Wear()
	{
		string skin = GillaMonsterSkins.Today;
		if (string.IsNullOrEmpty(skin) || !GillaMonsterSkins.Owns(skin))
		{
			return;
		}
		string m = MonsterOf(skin);
		bool on = GillaMonsterSkins.WornOn(m) == skin;
		Play(clickSound, 0.6f);
		GillaMonsterSkins.Equip(m, on ? "" : skin, why =>
		{
			if (string.IsNullOrEmpty(why))
			{
				Say(on ? "TAKEN OFF" : "WEARING IT", false);
			}
			else
			{
				Say("COULDN'T CHANGE IT", true);
			}
		});
	}

	private void Say(string s, bool bad)
	{
		banner = s;
		bannerBad = bad;
		bannerUntil = Time.time + 3.5f;
		dirty = true;
	}

	private void Play(AudioClip clip, float volume)
	{
		if (clip != null && screen != null)
		{
			Sfx.Play(new[] { clip }, screen.transform.position, volume, 0.97f, 1.03f);
		}
	}

	private void Draw()
	{
		dirty = false;
		if (px == null || tex == null || screen == null)
		{
			return;
		}
		shownCoins = Coins.LeanCurve;
		shownVersion = GillaMonsterSkins.Version;
		bool still = awake <= 0f || awake >= 1f;
		if (still || !drawn)
		{
			GillaBoardLook.Clear(px, W, H);
			drawn = awake > 0f;
			if (awake > 0f)
			{
				DrawUi();
			}
			else
			{
				Text(title, W / 2, 144, "TODAY'S SKIN", new[] { Dark, Dark }, 3, true);
			}
		}
		if (still)
		{
			tex.SetPixels32(px);
		}
		else
		{
			float s = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(awake));
			Wipe(tex, px, W, H, (int)Math.Round(s * H), Black, Dark);
		}
		tex.Apply(true);
		if (block == null)
		{
			block = new MaterialPropertyBlock();
		}
		screen.GetPropertyBlock(block);
		block.SetTexture(BaseMap, tex);
		screen.SetPropertyBlock(block);
	}

	// Stand-in for the build's GillaBoardLook.Wipe (not in this project's GillaBoardLook): the top `line` rows
	// of px, the rest striped even/odd.
	private static void Wipe(Texture2D tex, Color32[] px, int w, int h, int line, Color32 even, Color32 odd)
	{
		line = Mathf.Clamp(line, 0, h);
		Unity.Collections.NativeArray<Color32> data = tex.GetPixelData<Color32>(0);
		int n = (h - line) * w;
		for (int i = n; i < px.Length && i < data.Length; i++)
		{
			data[i] = px[i];
		}
		for (int i = 0; i < n && i < data.Length; i++)
		{
			int r = i / w;
			data[i] = ((h - 1 - r) & 1) == 0 ? even : odd;
		}
	}

	private void DrawUi()
	{
		GillaBoardLook.Frame(px, W, H, 3);
		Text(title, 16, 10, "TODAY'S SKIN", Silver, 2, false);
		PricesShown = "";
		string today = GillaMonsterSkins.Today;
		bool known = GillaMonsterSkins.ShopKnown;
		if (!known)
		{
			Text(text, W / 2, 96, "...", Soft, 3, true);
			DrawOdds(false);
			DrawNotice(false);
		}
		else if (string.IsNullOrEmpty(today))
		{
			Text(text, W / 2, 62, "EVERY SKIN", Silver, 3, true);
			Text(text, W / 2, 104, "COLLECTED", Green, 2, true);
			DrawOdds(false);
			DrawNotice(false);
		}
		else
		{
			GillaSkinCatalog.Skin s = GillaSkinCatalog.Find(today);
			GillaSkinCatalog.Rarity r = s != null ? s.rarity : RarityOf(GillaMonsterSkins.TodayRarity);
			Color32 rc = GillaSkinCatalog.RarityColour(r);
			string name = s != null ? s.label : today.ToUpperInvariant();
			int scale = text != null ? (text.Measure(name, 3) <= 472 ? 3 : 2) : 3;
			Text(text, W / 2, 50, name, Silver, scale, true);
			Text(text, W / 2, 80, Fit(MonsterLabel(MonsterOf(today)) + " SKIN", 472), Soft, 1, true);
			Text(text, W / 2, 98, GillaSkinCatalog.RarityName(r), new[] { rc, rc }, 2, true);
			Text(title, W / 2, 128, GillaMonsterSkins.TodayPriceText, Gold, 2, true);
			foreach (string k in new[] { "common", "rare", "epic", "legendary" })
			{
				PricesShown = string.Concat(PricesShown, PricesShown.Length > 0 ? "  " : "", GillaSkinCatalog.RarityName(RarityOf(k)), " ", GillaMonsterSkins.PriceOf(k));
			}
			Text(text, W / 2, 160, Fit(PricesShown, 472), Dim, 1, true);
			DrawOdds(true);
			DrawNotice(true);
		}

		string why = Why();
		bool ok = why == null;
		bool bought = Bought;
		bool pressed = down[0] || down[1] || (mouseDown && hovering);
		RectInt b = pressed ? new RectInt(BuyRect.x + 2, BuyRect.y + 2, BuyRect.width - 2, BuyRect.height - 2) : BuyRect;
		if (ok && holdFill > 0f)
		{
			FillRect(new RectInt(b.x, b.y, (int)Math.Round(holdFill * b.width), b.height), DimLine);
		}
		if (pressFlash > 0f && bought)
		{
			FillRect(new RectInt(b.x + 1, b.y + 1, b.width - 2, b.height - 2), Dark);
		}
		Outline(b, ok || bought ? Line : DimLine);
		Outline(new RectInt(b.x + 2, b.y + 2, b.width - 4, b.height - 4), ok || bought ? DimLine : Dark);
		int cx = b.x + b.width / 2;
		if (busy)
		{
			Text(title, cx, b.y + 30, "BUYING", Orange, 2, true);
		}
		else if (ok)
		{
			Text(title, cx, b.y + 16, "BUY", Silver, 3, true);
			Text(text, cx, b.y + 60, "HOLD", Soft, 1, true);
		}
		else if (bought)
		{
			bool worn = GillaMonsterSkins.WornOn(MonsterOf(today)) == today;
			Text(title, cx, b.y + 22, worn ? "WEARING IT" : "WEAR IT", Green, 2, true);
			Text(text, cx, b.y + 58, worn ? "TAP TO TAKE IT OFF" : "TAP TO WEAR IT", Dim, 1, true);
		}
		else if (known && string.IsNullOrEmpty(today))
		{
			Text(title, cx, b.y + 22, "ALL YOURS", Green, 2, true);
			Text(text, cx, b.y + 58, "A NEW SKIN SOMEDAY", Dim, 1, true);
		}
		else
		{
			Text(text, cx, b.y + 36, Fit(why, b.width - 16), Dim, 1, true);
		}

		if (Time.time < bannerUntil && banner != null)
		{
			FillRect(BannerRect, Black);
			Outline(BannerRect, bannerBad ? new Color32(200, 60, 50, 255) : Line);
			Text(text, BannerRect.x + BannerRect.width / 2, BannerRect.y + 6, Fit(banner, BannerRect.width - 10), bannerBad ? Red : Silver, 1, true);
		}

		float t = Time.time - boughtAt;
		if (t < 2.4f && (((int)(t * 6f)) & 1) == 0)
		{
			Color32 c = GillaSkinCatalog.RarityColour(RarityOf(boughtRarity));
			Outline(new RectInt(1, 1, W - 2, H - 2), c);
			Outline(new RectInt(2, 2, W - 4, H - 4), c);
		}
	}

	private void DrawOdds(bool showing)
	{
		OddsShown = "";
		IReadOnlyList<GillaMonsterSkins.Odds> list = GillaMonsterSkins.YourOdds;
		if (list == null || list.Count == 0)
		{
			list = GillaMonsterSkins.Rates;
		}
		if (!showing || list == null || list.Count == 0 || text == null)
		{
			return;
		}
		GillaSkinCatalog.Skin today = GillaSkinCatalog.Find(GillaMonsterSkins.Today);
		GillaSkinCatalog.Rarity tr = today != null ? today.rarity : RarityOf(GillaMonsterSkins.TodayRarity);
		Outline(OddsRect, DimLine);
		Text(text, OddsRect.x + OddsRect.width / 2, OddsRect.y + 6, "ODDS", Dim, 1, true);
		StringBuilder sb = new StringBuilder();
		int y = OddsRect.y + 22;
		for (int i = 0; i < list.Count; i++)
		{
			GillaMonsterSkins.Odds o = list[i];
			if (o == null || y > OddsRect.yMax - 10)
			{
				continue;
			}
			GillaSkinCatalog.Rarity r = RarityOf(o.rarity);
			Color32 rc = GillaSkinCatalog.RarityColour(r);
			Color32[] ink = o.chance > 0f ? new[] { rc, rc } : new[] { DimLine, DimLine };
			string name = GillaSkinCatalog.RarityName(r);
			string pc = Percent(o.chance, false);
			int xr = OddsRect.xMax;
			if (OddsRect.x + text.Measure(name) + text.Measure(pc) + 13 > xr - 5)
			{
				pc = Percent(o.chance, true);
			}
			if (r == tr)
			{
				FillRect(new RectInt(OddsRect.x + 3, y - 1, 3, 9), rc);
			}
			Text(text, OddsRect.x + 9, y, name, ink, 1, false);
			Text(text, xr - 5 - text.Measure(pc), y, pc, ink, 1, false);
			sb.Append(sb.Length > 0 ? ", " : "").Append(name).Append(' ').Append(pc);
			y += 15;
		}
		OddsShown = sb.ToString();
	}

	// The first note (the server's, else the built-in ones) that fits the box, word-wrapped.
	private void DrawNotice(bool showing)
	{
		NoticeShown = "";
		if (!showing || text == null)
		{
			return;
		}
		int width = NoticeRect.width - 10;
		int maxLines = (NoticeRect.height - 8) / 11;
		string[] notes = GillaMonsterSkins.HeldNotes();
		if (notes == null || notes.Length == 0)
		{
			notes = Notices;
		}
		for (int i = 0; i < notes.Length; i++)
		{
			string note = notes[i];
			if (string.IsNullOrEmpty(note))
			{
				continue;
			}
			List<string> lines = new List<string>();
			string line = "";
			foreach (string word in note.Split(' '))
			{
				// RECOVERY: unsure — the first word of a line is read as always taken (line empty), as the build's loop seems to.
				string tried = line.Length == 0 ? word : line + " " + word;
				if (line.Length == 0 || text.Measure(tried) <= width)
				{
					line = tried;
				}
				else
				{
					lines.Add(line);
					line = word;
				}
			}
			lines.Add(line);
			bool fits = lines.Count <= maxLines;
			for (int k = 0; fits && k < lines.Count; k++)
			{
				fits = text.Measure(lines[k]) <= width;
			}
			if (!fits)
			{
				continue;
			}
			Outline(NoticeRect, DimLine);
			int y = NoticeRect.y + (NoticeRect.height - lines.Count * 11) / 2 + 2;
			foreach (string l in lines)
			{
				Text(text, NoticeRect.x + NoticeRect.width / 2, y, l, Dim, 1, true);
				y += 11;
			}
			NoticeShown = note;
			return;
		}
	}

	private static string Percent(float v, bool whole)
	{
		if (v <= 0f)
		{
			return "0%";
		}
		if (v < 10f && !whole && Mathf.Abs(v - Mathf.Round(v)) >= 0.05f)
		{
			return v.ToString("0.0", CultureInfo.InvariantCulture) + "%";
		}
		if (v < 0.5f)
		{
			return "<1%";
		}
		return ((int)Math.Round(v)) + "%";
	}

	private static string MonsterLabel(string name)
	{
		MonsterCatalog catalog = MonsterCatalog.Get();
		if (catalog != null && catalog.monsters != null)
		{
			foreach (MonsterCatalog.Entry e in catalog.monsters)
			{
				if (e != null && e.name == name)
				{
					return string.IsNullOrEmpty(e.label) ? name.ToUpperInvariant() : e.label;
				}
			}
		}
		return string.IsNullOrEmpty(name) ? "" : name.ToUpperInvariant();
	}

	private string Fit(string s, int width)
	{
		if (text == null || string.IsNullOrEmpty(s))
		{
			return s;
		}
		while (s.Length >= 2 && text.Measure(s, 1) > width)
		{
			s = s.Substring(0, s.Length - 1);
		}
		return s;
	}

	private void Text(ScreenFont font, int x, int y, string s, Color32[] colours, int scale, bool centred = false)
	{
		if (font == null || string.IsNullOrEmpty(s))
		{
			return;
		}
		ScreenFont.Style style = new ScreenFont.Style { scale = scale, colours = colours };
		if (centred)
		{
			font.DrawCentred(px, W, H, x, y, s, in style);
		}
		else
		{
			font.Draw(px, W, H, x, y, s, in style);
		}
	}

	private void Set(int x, int y, Color32 c)
	{
		if (x >= 0 && x < W && y >= 0 && y < H)
		{
			px[(H - 1 - y) * W + x] = c;
		}
	}

	private void FillRect(RectInt r, Color32 c)
	{
		for (int y = r.y; y < r.yMax; y++)
		{
			for (int x = r.x; x < r.xMax; x++)
			{
				Set(x, y, c);
			}
		}
	}

	private void Outline(RectInt r, Color32 c)
	{
		for (int x = r.x; x < r.xMax; x++)
		{
			Set(x, r.y, c);
			Set(x, r.yMax - 1, c);
		}
		for (int y = r.y; y < r.yMax; y++)
		{
			Set(r.x, y, c);
			Set(r.xMax - 1, y, c);
		}
	}

	private static bool Inside(RectInt r, Vector2Int p)
	{
		return p.x >= r.x && p.x < r.xMax && p.y >= r.y && p.y < r.yMax;
	}

	private Vector2 Size => new Vector2(screen.transform.lossyScale.x, screen.transform.lossyScale.y);

	private Vector2Int ToPixel(Vector3 local)
	{
		Vector2 size = Size;
		return new Vector2Int(Mathf.FloorToInt((local.x / size.x + 0.5f) * W), Mathf.FloorToInt((0.5f - local.y / size.y) * H));
	}
}
