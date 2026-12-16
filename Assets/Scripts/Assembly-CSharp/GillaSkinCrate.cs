// ORIGINAL PROJECT ATTRIBUTION
// Please preserve the original developer credits and attribution.
// This project contains substantial restoration, development,
// optimization, and implementation work by the credited developer.
// Future modifications and contributions should retain existing
// attribution and acknowledge the original work.

// Reconstructed for the restored project from the newer build's metadata (no method bodies survived).
// GillaSkinCrate: the skin crate in the shop's LIMITED room (ShopFit/Decor/LimitedRoom/SkinCrate). A glass case
// with the day's monster turning on a turntable in it, showing off its skins one after another, and a pixel
// screen poked with a fingertip (or clicked, at a desk):
//  - the top: the crate's monster and the skin it's wearing now. Poke it to step through the monster's skins
//    yourself (its own look last); one of yours can then be worn (the button says WEAR IT, or TAKE OFF).
//  - the odds: each rarity's chance (Common 60%, Rare 26%, Epic 10%, Legendary 4% between them), and how many
//    of each you have; poke them for your chance of one you don't have yet.
//  - the button: held down until it fills, it buys the day's crate for its coin price (GillaMonsterSkins.Buy:
//    the PlayFab shop, like everything else) and opens it. The monster spins and flicks through its skins,
//    the case shakes, and it stops on the one you got, in that rarity's light (the dots round the turntable,
//    the case's strip and lamp), with a fanfare (a bigger one for an Epic or a Legendary). A duplicate says
//    so (coins come back for it). A crate already paid for and not opened is opened first, for nothing.
//  - the bottom: notices, one after another (what the crate is, when the next monster's comes).
// It wakes when you come near it from the front. The day's monster comes from GillaMonsterSkins.TodayMonster
// (`monster` is the one standing in it in the scene, Grinner: shown in the editor, and used as it is when
// it's the day's).
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;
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
	public Transform[] fingertips;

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

	private const int W = 288;
	private const int H = 176;
	private const float HoldFor = 0.9f;
	private const float RollAtLeast = 1.6f;
	private const float ShowWinFor = 12f;
	private const float BrowseFor = 10f;
	private const float ShowcaseEvery = 2.5f;
	private const float NoticeEvery = 5f;
	private const int Nothing = -1;
	private const int OnBuy = 0;
	private const int OnBanner = 1;
	private const int OnOdds = 2;
	private const int OnNotice = 3;

	// Laid out as the newer build's "TODAY'S SKIN" screen: the skin across the top (poke it to step through
	// them), then the odds (left), the BUY button (middle, held) and the notices (right).
	private static readonly RectInt BuyRect = new RectInt(106, 106, 76, 62);

	private static readonly RectInt BannerRect = new RectInt(8, 24, 272, 72);

	private static readonly RectInt OddsRect = new RectInt(8, 106, 92, 62);

	private static readonly RectInt NoticeRect = new RectInt(188, 106, 92, 62);

	private static readonly string[] Notices =
	{
		"A NEW MONSTER'S CRATE EVERY DAY",
		"HOLD THE BUTTON TO OPEN A CRATE",
		"POKE THE SKIN TO SEE EVERY ONE",
		"POKE THE ODDS: YOUR CHANCE OF A NEW ONE",
		"A DUPLICATE GIVES COINS BACK",
		"WEAR YOUR SKINS IN THE GILLA LAB: M. SKINS",
		"COINS ONLY - NO REAL MONEY",
	};

	private static readonly Color32[] Silver = { C(255, 255, 255), C(196, 200, 206) };

	private static readonly Color32[] Soft = { C(214, 214, 214), C(186, 186, 186) };

	private static readonly Color32[] Dim = { C(138, 138, 138), C(110, 110, 110) };

	private static readonly Color32[] Gold = { C(255, 214, 92), C(226, 160, 34) };

	private static readonly Color32[] Red = { C(255, 96, 82), C(214, 48, 40) };

	private static readonly Color32[] Orange = { C(255, 170, 72), C(232, 118, 30) };

	private static readonly Color32[] Green = { C(120, 255, 140), C(56, 200, 84) };

	private static readonly Color32 Line = C(176, 176, 176);

	private static readonly Color32 DimLine = C(58, 58, 58);

	private static readonly Color32 Dark = C(40, 40, 40);

	private static readonly Color32 Black = C(6, 6, 6);

	// Two-tone inks made once (not a new array on every redraw): the dark title, the button's, each rarity's.
	private static readonly Color32[] DarkInk = { Dark, Dark };

	private static readonly Color32[] BlackInk = { Black, Black };

	private static readonly Color32[][] RarityInks = new Color32[4][];

	private static Color32[] RarityInk(GillaSkinCatalog.Rarity r)
	{
		int i = (int)r;
		if (i < 0 || i > 3)
		{
			Color32 odd = GillaSkinCatalog.RarityColour(r);
			return new[] { odd, odd };
		}
		if (RarityInks[i] == null)
		{
			Color32 rc = GillaSkinCatalog.RarityColour(r);
			RarityInks[i] = new[] { rc, rc };
		}
		return RarityInks[i];
	}

	private Texture2D tex;

	private Color32[] px;

	private MaterialPropertyBlock block;

	private ScreenFont title;

	private ScreenFont text;

	private Transform glass;

	private GameObject preview;

	private readonly Dictionary<string, GameObject> previews = new Dictionary<string, GameObject>();

	private int previewSkin;

	private float awake;

	private float holdFill;

	private float pressFlash;

	private float bannerUntil;

	private float boughtAt = -999f;

	private float nextBuy;

	private bool wanted;

	private bool mouseDown;

	private bool dirty;

	private bool busy;

	private bool bannerBad;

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

	private int glowShown = -1;

	private static readonly int BaseColor = Shader.PropertyToID("_BaseColor");

	private static readonly int DotColour = Shader.PropertyToID("_Color");

	private static readonly int EmissionColor = Shader.PropertyToID("_EmissionColor");

	// What's being poked, the skin that came out, the roll, the browsing, the notices, the turning.
	private int hovered = Nothing;
	private string wonSkin;
	private bool revealed;
	private bool rolling;
	private float rollStarted;
	private float rollUntil;
	private float browseUntil;
	private int browsed;
	private bool oddsMine;
	private int notice;
	private float noticeAt;
	private float spin;
	private float spinSpeed = 18f;
	private Quaternion turntableRest = Quaternion.identity;
	private Quaternion spotRest = Quaternion.identity;
	private Vector3 glassRest;
	private float glowK;
	private Color stripEmissionWas;
	private Color lampEmissionWas;
	private Transform[] borrowed;
	private float nextBorrow;
	private int lastRefund;
	private bool started;
	private bool flashedLast;
	private float redrawAt;
	// While a crate's opening it's dirty every frame: redrawn no more than 25 times a second then.
	private const float OpeningDrawEvery = 0.04f;
	private float drawAt;
	// How awake it was when last drawn: going dark is always drawn to the end, even if a capped frame skipped it.
	private float drawnAwake;

	public bool Busy
	{
		get { return busy || GillaMonsterSkins.Busy; }
	}

	public string Banner
	{
		get { return Application.isPlaying && Time.unscaledTime < bannerUntil ? banner : null; }
	}

	public bool IsOn
	{
		get { return awake >= 1f; }
	}

	public GameObject Preview
	{
		get { return preview; }
	}

	public string WhyNot
	{
		get { return Why(); }
	}

	// Showing what just came out of a crate.
	public bool Bought
	{
		get { return !string.IsNullOrEmpty(wonSkin) && Time.unscaledTime - boughtAt < ShowWinFor; }
	}

	public string TodayMonster
	{
		get
		{
			if (Application.isPlaying && !string.IsNullOrEmpty(GillaMonsterSkins.TodayMonster))
			{
				return GillaMonsterSkins.TodayMonster;
			}
			return monster;
		}
	}

	// The rarity whose light is on (-1: none).
	public int GlowRarity
	{
		get { return glowK > 0.01f ? glowShown : -1; }
	}

	public bool GlowDotsOn
	{
		get { return glowRing != null && glowRing.enabled; }
	}

	public Color GlowDotsColour
	{
		get { return glowDots != null ? glowDots.GetColor(DotColour) : Color.clear; }
	}

	public Color GlowStripColour
	{
		get { return glowStrip != null && glowStrip.HasProperty(BaseColor) ? glowStrip.GetColor(BaseColor) : stripWas; }
	}

	public Color GlowLampColour
	{
		get { return glowLamp != null && glowLamp.HasProperty(BaseColor) ? glowLamp.GetColor(BaseColor) : lampWas; }
	}

	public string OddsShown { get; private set; }

	public string NoticeShown { get; private set; }

	public string PricesShown { get; private set; }

	public bool BannerBad
	{
		get { return Banner != null && bannerBad; }
	}

	private static Color32 C(byte r, byte g, byte b)
	{
		return new Color32(r, g, b, 255);
	}

	private string MonsterOf(string id)
	{
		GillaSkinCatalog.Skin s = GillaSkinCatalog.Find(id);
		return s != null ? s.monster : null;
	}

	private static GillaSkinCatalog.Rarity RarityOf(string r)
	{
		if (!string.IsNullOrEmpty(r))
		{
			string u = r.ToUpperInvariant();
			if (u == "LEGENDARY") return GillaSkinCatalog.Rarity.Legendary;
			if (u == "EPIC") return GillaSkinCatalog.Rarity.Epic;
			if (u == "RARE") return GillaSkinCatalog.Rarity.Rare;
		}
		return GillaSkinCatalog.Rarity.Common;
	}

	private void OnEnable()
	{
		if (screen == null)
		{
			return;
		}
		MakeScreen();
		if (!Application.isPlaying)
		{
			awake = 1f;
			Draw();
		}
		dirty = true;
	}

	private void OnDisable()
	{
		if (glass != null)
		{
			glass.localPosition = glassRest;
		}
		holdFill = 0f;
		down[0] = false;
		down[1] = false;
	}

	private void Start()
	{
		if (!Application.isPlaying)
		{
			return;
		}
		started = true;
		if (screen != null && tex == null)
		{
			MakeScreen();
		}
		glass = FindChild(transform, "Glass");
		if (glass != null)
		{
			glassRest = glass.localPosition;
		}
		if (turntable != null)
		{
			turntableRest = turntable.localRotation;
		}
		if (previewSpot != null)
		{
			spotRest = previewSpot.localRotation;
		}
		if (standing != null && !string.IsNullOrEmpty(monster))
		{
			previews[monster] = standing;
		}
		MakeGlow();
		Coins.Changed += OnCoins;
		noticeAt = Time.unscaledTime;
		// each crate's quarter-second redraw on its own beat, not all of them in the same frame
		redrawAt = Time.unscaledTime + (GetInstanceID() & 7) * 0.03f;
		dirty = true;
	}

	private void OnDestroy()
	{
		Coins.Changed -= OnCoins;
		foreach (KeyValuePair<string, GameObject> kv in previews)
		{
			if (kv.Value != null && kv.Value != standing)
			{
				Gone(kv.Value);
			}
		}
		previews.Clear();
		Gone(tex);
		Gone(glowMesh);
		Gone(glowDots);
		Gone(glowStrip);
		Gone(glowLamp);
	}

	private static void Gone(Object o)
	{
		if (o == null)
		{
			return;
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

	private void OnCoins()
	{
		dirty = true;
	}

	private void MakeScreen()
	{
		if (tex == null)
		{
			tex = new Texture2D(W, H, TextureFormat.RGBA32, false);   // no mips: redrawn often, and building them on the CPU each time costs more than it gives
			tex.filterMode = FilterMode.Point;
			tex.wrapMode = TextureWrapMode.Clamp;
			tex.name = "GillaSkinCrate";
			tex.hideFlags = HideFlags.DontSave;
			px = new Color32[W * H];
		}
		title = titleFont != null ? new ScreenFont(titleFont.text) : null;
		text = textFont != null ? new ScreenFont(textFont.text) : null;
	}

	private static Transform FindChild(Transform root, string name)
	{
		Transform[] all = root.GetComponentsInChildren<Transform>(true);
		for (int i = 0; i < all.Length; i++)
		{
			if (all[i].name == name)
			{
				return all[i];
			}
		}
		return null;
	}

	// A monster to stand on the turntable: the scene's own for its monster, else a copy of the monster's model
	// (as it's played, its scripts left out), made Preview Height tall, on Standing's layer, standing on the spot.
	private GameObject PreviewOf(string name)
	{
		if (string.IsNullOrEmpty(name) || previewSpot == null)
		{
			return standing;
		}
		GameObject made;
		if (previews.TryGetValue(name, out made) && made != null)
		{
			return made;
		}
		MonsterCatalog.Entry e = MonsterCatalog.Of(MonsterChoice.NumberOf(name));
		Transform src = e != null && e.prefab != null ? e.prefab.transform.Find("Model") : null;
		if (src == null)
		{
			Debug.LogWarning("[GillaSkinCrate] no model for the monster " + name + " (MonsterCatalog): its crate shows the one standing in it");
			previews[name] = standing;
			return standing;
		}
		GameObject holder = new GameObject("Preview " + name);
		holder.SetActive(false);
		holder.transform.SetParent(previewSpot, false);
		GameObject m = Instantiate(src.gameObject, holder.transform, false);
		m.name = "Model";
		foreach (Collider c in m.GetComponentsInChildren<Collider>(true))
		{
			DestroyImmediate(c);
		}
		foreach (MonoBehaviour b in m.GetComponentsInChildren<MonoBehaviour>(true))
		{
			MonsterAnimEvents ev = b as MonsterAnimEvents;
			if (ev != null)
			{
				ev.brain = null;   // its steps still sound (the animation calls it), nobody's brain behind it
				continue;
			}
			DestroyImmediate(b);
		}
		int layer = FirstRendererLayer(standing, gameObject.layer);
		foreach (Transform t in holder.GetComponentsInChildren<Transform>(true))
		{
			t.gameObject.layer = layer;
		}
		Bounds b0;
		if (MeshBounds(holder, out b0) && b0.size.y > 0.01f)
		{
			float k = previewHeight / b0.size.y;
			holder.transform.localScale = Vector3.one * k;
			Bounds b1;
			if (MeshBounds(holder, out b1))
			{
				Vector3 foot = new Vector3(b1.center.x, b1.min.y, b1.center.z);
				holder.transform.position += previewSpot.position - foot;
			}
		}
		previews[name] = holder;
		return holder;
	}

	// Where a model's meshes are, at rest (from the meshes themselves: right even while it's switched off).
	private static bool MeshBounds(GameObject go, out Bounds bounds)
	{
		bounds = new Bounds();
		bool any = false;
		foreach (SkinnedMeshRenderer r in go.GetComponentsInChildren<SkinnedMeshRenderer>(true))
		{
			if (r.sharedMesh == null)
			{
				continue;
			}
			Bounds mb = r.sharedMesh.bounds;
			for (int i = 0; i < 8; i++)
			{
				Vector3 corner = mb.center + Vector3.Scale(mb.extents, new Vector3((i & 1) == 0 ? -1 : 1, (i & 2) == 0 ? -1 : 1, (i & 4) == 0 ? -1 : 1));
				Vector3 w = r.transform.TransformPoint(corner);
				if (!any)
				{
					bounds = new Bounds(w, Vector3.zero);
					any = true;
				}
				else
				{
					bounds.Encapsulate(w);
				}
			}
		}
		return any;
	}

	private static int FirstRendererLayer(GameObject go, int otherwise)
	{
		if (go == null)
		{
			return otherwise;
		}
		Renderer r = go.GetComponentInChildren<Renderer>(true);
		return r != null ? r.gameObject.layer : otherwise;
	}

	private void Update()
	{
		if (!Application.isPlaying || screen == null)
		{
			return;
		}
		if (!started)
		{
			return;
		}
		float dt = Time.deltaTime;
		float now = Time.unscaledTime;
		float before = awake;
		Wake(dt);
		Turn(dt, now);
		ShowOnPreview();
		Glow();
		if (awake >= 1f)
		{
			Touch(dt);
		}
		if (pressFlash > 0f)
		{
			pressFlash -= dt;
			dirty = true;
		}
		if (banner != null && now >= bannerUntil)
		{
			banner = null;
			dirty = true;
		}
		if (shownVersion != GillaMonsterSkins.Version)
		{
			shownVersion = GillaMonsterSkins.Version;
			dirty = true;
		}
		if (GillaMonsterSkins.LastRefund != lastRefund && !rolling)
		{
			lastRefund = GillaMonsterSkins.LastRefund;
			if (lastRefund > 0)
			{
				Say("DUPLICATE: " + lastRefund.ToString("N0") + " COINS BACK", false);
			}
		}
		int balance = Coins.Balance;
		if (shownCoins != balance)
		{
			// counts its way there
			int step = Mathf.Max(1, Mathf.Abs(balance - shownCoins) / 8);
			shownCoins = shownCoins < 0 ? balance : (int)Mathf.MoveTowards(shownCoins, balance, step);
			dirty = true;
		}
		if (now - noticeAt >= NoticeEvery)
		{
			noticeAt = now;
			notice = (notice + 1) % (Notices.Length + 1);
			dirty = true;
		}
		bool opening = Busy || rolling;
		if (opening || now >= redrawAt)
		{
			redrawAt = now + 0.25f;
			dirty = true;
		}
		if (dirty && (awake > 0f || before > 0f || drawnAwake > 0f))
		{
			// opening: at most 25 redraws a second (it stays dirty, so what it comes to is always drawn)
			if (opening && now < drawAt)
			{
				return;
			}
			drawAt = now + OpeningDrawEvery;
			drawnAwake = awake;
			Draw();
		}
	}

	// A light for each rarity: grey, blue, purple, gold (bright enough to glow).
	public static Color GlowHue(GillaSkinCatalog.Rarity r)
	{
		switch (r)
		{
			case GillaSkinCatalog.Rarity.Rare:
				return new Color(0.25f, 0.6f, 2.2f, 1f);
			case GillaSkinCatalog.Rarity.Epic:
				return new Color(1.3f, 0.35f, 2.4f, 1f);
			case GillaSkinCatalog.Rarity.Legendary:
				return new Color(2.6f, 1.6f, 0.25f, 1f);
			default:
				return new Color(1.1f, 1.15f, 1.25f, 1f);
		}
	}

	// The rarity light: glowing dots in steps round the turntable (Gilla/DotGlow), and the case's own strip and
	// lamp (their materials made this crate's own, so they can take the colour).
	private void MakeGlow()
	{
		Shader dots = Shader.Find("Gilla/DotGlow");
		if (dots != null && turntable != null)
		{
			glowMesh = StepGlow(0.2f, 0.34f, 0.42f, 4, 48);
			GameObject g = new GameObject("RarityGlow");
			g.transform.SetParent(transform, false);
			g.transform.position = turntable.position + Vector3.down * 0.02f;
			g.transform.rotation = transform.rotation;
			g.AddComponent<MeshFilter>().sharedMesh = glowMesh;
			MeshRenderer mr = g.AddComponent<MeshRenderer>();
			glowDots = new Material(dots);
			glowDots.name = "SkinCrateGlow";
			glowDots.SetFloat("_Base", 0.85f);
			glowDots.SetFloat("_Step", 0.6f);
			glowDots.SetFloat("_FadeStart", 6f);
			glowDots.SetFloat("_FadeEnd", 12f);
			glowDots.SetFloat("_Pulse", 1f);
			glowDots.SetFloat("_PulseSpeed", 1.4f);
			glowDots.SetColor(DotColour, Color.clear);
			mr.sharedMaterial = glowDots;
			mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
			mr.receiveShadows = false;
			mr.enabled = false;
			glowRing = mr;
		}
		foreach (Renderer r in GetComponentsInChildren<Renderer>(true))
		{
			if (r == screen || r == glowRing || !(r is MeshRenderer))
			{
				continue;
			}
			Material[] mats = r.sharedMaterials;
			bool changed = false;
			for (int i = 0; i < mats.Length; i++)
			{
				Material m = mats[i];
				if (m == null)
				{
					continue;
				}
				if (glowStrip == null && m.name.Contains("ShopStrip"))
				{
					glowStrip = new Material(m);
					glowStrip.name = m.name + "_Crate";
					stripWas = ColourOf(m, BaseColor);
					stripEmissionWas = ColourOf(m, EmissionColor);
					mats[i] = glowStrip;
					changed = true;
				}
				else if (glowLamp == null && m.name.Contains("ShopLamp"))
				{
					glowLamp = new Material(m);
					glowLamp.name = m.name + "_Crate";
					lampWas = ColourOf(m, BaseColor);
					lampEmissionWas = ColourOf(m, EmissionColor);
					mats[i] = glowLamp;
					changed = true;
				}
			}
			if (changed)
			{
				r.sharedMaterials = mats;
			}
		}
	}

	private static Color ColourOf(Material m, int id)
	{
		return m != null && m.HasProperty(id) ? m.GetColor(id) : Color.white;
	}

	// The rarity's light comes up when a skin's shown off, and goes again.
	private void Glow()
	{
		bool on = glowShown >= 0 && revealed && Bought;
		float dt = Time.deltaTime;
		float was = glowK;
		glowK = Mathf.MoveTowards(glowK, on ? 1f : 0f, dt * (on ? 2.5f : 0.8f));
		bool flashing = rolling || Busy;
		bool settle = flashedLast;
		flashedLast = flashing;
		if (glowK == was && !flashing && !settle && glowK <= 0f)
		{
			if (glowRing != null && glowRing.enabled)
			{
				glowRing.enabled = false;
			}
			return;
		}
		Color hue = glowShown >= 0 ? GlowHue((GillaSkinCatalog.Rarity)glowShown) : Color.white;
		if (glowRing != null)
		{
			glowRing.enabled = glowK > 0.001f;
			Color c = hue * glowK;
			c.a = glowK;
			glowDots.SetColor(DotColour, c);
		}
		// while it rolls the strip flickers; then it takes the rarity's colour
		float flick = flashing ? 0.5f + 0.5f * Mathf.Sin(Time.unscaledTime * 22f) : 0f;
		if (glowStrip != null)
		{
			Color target = Color.Lerp(stripWas, hue, glowK);
			target = Color.Lerp(target, Color.white * 1.4f, flick * 0.5f);
			if (glowStrip.HasProperty(BaseColor)) glowStrip.SetColor(BaseColor, target);
			if (glowStrip.HasProperty(EmissionColor)) glowStrip.SetColor(EmissionColor, Color.Lerp(stripEmissionWas, hue * 2f, glowK) + Color.white * flick);
		}
		if (glowLamp != null)
		{
			Color target = Color.Lerp(lampWas, hue, glowK * 0.8f);
			if (glowLamp.HasProperty(BaseColor)) glowLamp.SetColor(BaseColor, target);
			if (glowLamp.HasProperty(EmissionColor)) glowLamp.SetColor(EmissionColor, Color.Lerp(lampEmissionWas, hue * 2.5f, glowK * 0.8f));
		}
	}

	// A glow volume in steps (the shop's glow volumes' kind, for Gilla/DotGlow): `tiers` rings, r1 across at the
	// foot narrowing to r0 at the top, h tall, each ring's wall and the ledge on top of it. UV0.y is its tier + 0.5.
	private static Mesh StepGlow(float r0, float r1, float h, int tiers, int seg)
	{
		tiers = Mathf.Max(1, tiers);
		seg = Mathf.Max(3, seg);
		List<Vector3> v = new List<Vector3>();
		List<Vector3> n = new List<Vector3>();
		List<Vector2> uv = new List<Vector2>();
		List<int> tris = new List<int>();
		float step = h / tiers;
		for (int t = 0; t < tiers; t++)
		{
			float r = tiers > 1 ? Mathf.Lerp(r1, r0, t / (float)(tiers - 1)) : r1;
			float rNext = t + 1 < tiers ? Mathf.Lerp(r1, r0, (t + 1) / (float)(tiers - 1)) : r;
			float y0 = t * step;
			float y1 = y0 + step;
			float tierUv = t + 0.5f;
			for (int s = 0; s < seg; s++)
			{
				float a0 = s * Mathf.PI * 2f / seg;
				float a1 = (s + 1) * Mathf.PI * 2f / seg;
				Vector3 d0 = new Vector3(Mathf.Cos(a0), 0f, Mathf.Sin(a0));
				Vector3 d1 = new Vector3(Mathf.Cos(a1), 0f, Mathf.Sin(a1));
				// the wall
				int b = v.Count;
				v.Add(d0 * r + Vector3.up * y0);
				v.Add(d1 * r + Vector3.up * y0);
				v.Add(d1 * r + Vector3.up * y1);
				v.Add(d0 * r + Vector3.up * y1);
				Vector3 mid = (d0 + d1).normalized;
				for (int k = 0; k < 4; k++)
				{
					n.Add(mid);
					uv.Add(new Vector2((s + (k == 1 || k == 2 ? 1 : 0)) / (float)seg, tierUv));
				}
				tris.Add(b); tris.Add(b + 2); tris.Add(b + 1);
				tris.Add(b); tris.Add(b + 3); tris.Add(b + 2);
				// the ledge on top, out to the next ring's wall
				if (rNext < r - 0.0001f)
				{
					b = v.Count;
					v.Add(d0 * r + Vector3.up * y1);
					v.Add(d1 * r + Vector3.up * y1);
					v.Add(d1 * rNext + Vector3.up * y1);
					v.Add(d0 * rNext + Vector3.up * y1);
					for (int k = 0; k < 4; k++)
					{
						n.Add(Vector3.up);
						uv.Add(new Vector2((s + (k == 1 || k == 2 ? 1 : 0)) / (float)seg, tierUv));
					}
					tris.Add(b); tris.Add(b + 2); tris.Add(b + 1);
					tris.Add(b); tris.Add(b + 3); tris.Add(b + 2);
				}
			}
		}
		Mesh mesh = new Mesh();
		mesh.name = "SkinCrateGlow";
		mesh.SetVertices(v);
		mesh.SetNormals(n);
		mesh.SetUVs(0, uv);
		mesh.SetTriangles(tris, 0);
		mesh.RecalculateBounds();
		return mesh;
	}

	// The monster on the turntable and the skin it wears: rolling through the skins while a crate's opening,
	// the one that came out after, the one picked at the top, else each of the day's monster's skins in turn.
	private void ShowOnPreview()
	{
		string shownMonster = ShownMonster();
		GameObject want = PreviewOf(shownMonster);
		if (want != preview)
		{
			if (preview != null)
			{
				preview.SetActive(false);
			}
			if (standing != null && standing != want)
			{
				standing.SetActive(false);
			}
			preview = want;
			if (preview != null)
			{
				preview.SetActive(true);
			}
		}
		int skin = SkinNow(shownMonster);
		if (skin != previewSkin)
		{
			previewSkin = skin;
			dirty = true;
		}
		if (preview != null)
		{
			GillaMonsterSkins.Apply(preview, previewSkin);
		}
	}

	// The monster on show: the one whose skin came out (while it's shown) or the one picked, else the day's.
	private string ShownMonster()
	{
		if (Bought && revealed)
		{
			string m = MonsterOf(wonSkin);
			if (!string.IsNullOrEmpty(m))
			{
				return m;
			}
		}
		return TodayMonster;
	}

	private int SkinNow(string shownMonster)
	{
		float now = Time.unscaledTime;
		List<GillaSkinCatalog.Skin> skins = GillaMonsterSkins.SkinsOf(shownMonster);
		if (skins.Count == 0)
		{
			return 0;
		}
		if (rolling)
		{
			// flicks through them, slowing as it comes to a stop
			float t = now - rollStarted;
			float left = rollUntil > 0f ? Mathf.Max(0f, rollUntil - now) : 1f;
			float rate = Mathf.Lerp(3f, 14f, Mathf.Clamp01(left / 1.2f));
			int i = Mathf.FloorToInt(t * rate) % skins.Count;
			return GillaMonsterSkins.NumberOf(skins[i].id);
		}
		if (Bought && revealed)
		{
			return GillaMonsterSkins.NumberOf(wonSkin);
		}
		if (now < browseUntil)
		{
			return browsed;
		}
		int first = Mathf.Max(0, skins.FindIndex(s => s.id == GillaMonsterSkins.Today));
		int k = (first + Mathf.FloorToInt(now / ShowcaseEvery)) % skins.Count;
		return GillaMonsterSkins.NumberOf(skins[k].id);
	}

	// The turntable turns (fast while a crate rolls), and the case shakes just before it stops.
	private void Turn(float dt, float now)
	{
		if (rolling && rollUntil > 0f && now >= rollUntil)
		{
			Reveal();
		}
		float target = rolling ? 260f : (Bought ? 40f : 18f);
		spinSpeed = Mathf.MoveTowards(spinSpeed, target, dt * (rolling ? 400f : 160f));
		spin = Mathf.Repeat(spin + spinSpeed * dt, 360f);
		Quaternion turn = Quaternion.Euler(0f, spin, 0f);
		if (turntable != null)
		{
			turntable.localRotation = turntableRest * turn;
		}
		if (previewSpot != null)
		{
			previewSpot.localRotation = spotRest * turn;
		}
		if (glass != null)
		{
			float shake = 0f;
			if (rolling)
			{
				float left = rollUntil > 0f ? rollUntil - now : 1f;
				shake = left < 0.7f ? 0.004f : 0.0015f;
			}
			glass.localPosition = glassRest + (shake > 0f ? Random.insideUnitSphere * shake : Vector3.zero);
		}
	}

	// The roll stops on the skin that came out.
	private void Reveal()
	{
		rolling = false;
		rollUntil = 0f;
		GillaSkinCatalog.Skin s = GillaSkinCatalog.Find(wonSkin);
		if (s == null)
		{
			return;
		}
		revealed = true;
		boughtAt = Time.unscaledTime;
		boughtRarity = GillaSkinCatalog.RarityName(s.rarity);
		glowShown = (int)s.rarity;
		bool big = s.rarity >= GillaSkinCatalog.Rarity.Epic;
		Play(big ? bigWinSound : winSound, big ? 1f : 0.85f);
		string what = s.label + " (" + boughtRarity + ")";
		if (GillaMonsterSkins.LastDuplicate)
		{
			Say("DUPLICATE: " + what, false);
		}
		else
		{
			Say("YOU GOT " + what + "!", false);
		}
		int hand = GillaToast.NearerHand(screen.transform.position);
		GillaToast.Show(hand, boughtRarity + " SKIN", s.label + " FOR THE " + MonsterLabel(s.monster) + (GillaMonsterSkins.LastDuplicate ? " - DUPLICATE" : " - WEAR IT IN THE GILLA LAB"), false);
		Buzz(0, big ? 0.8f : 0.5f, 0.25f);
		Buzz(1, big ? 0.8f : 0.5f, 0.25f);
		dirty = true;
	}

	// Wakes when you're near it and in front of it.
	private void Wake(float dt)
	{
		Camera cam = Camera.main;
		bool want = false;
		if (cam != null)
		{
			Vector3 head = cam.transform.position;
			float dist = Vector3.Distance(head, screen.transform.position);
			want = dist < wakeRange || (wanted && dist < wakeRange + 1.5f);
			// only from in front of it (its front is its -Z side)
			if (Vector3.Dot(head - screen.transform.position, -screen.transform.forward) < 0f)
			{
				want = false;
			}
		}
		if (wanted != want)
		{
			wanted = want;
			if (want)
			{
				Play(clickSound, 0.4f);
				GillaMonsterSkins.Refresh();
			}
			dirty = true;
		}
		float before = awake;
		awake = Mathf.MoveTowards(awake, want ? 1f : 0f, dt / (want ? 0.8f : 0.3f));
		if (awake != before)
		{
			dirty = true;
		}
	}

	// The fingertips (and the mouse at a desk) on the screen.
	private void Touch(float dt)
	{
		int hover = Nothing;
		bool holding = false;
		for (int i = 0; i < 2; i++)
		{
			Vector3 tip;
			if (!Tip(i, out tip))
			{
				down[i] = false;
				continue;
			}
			Vector3 local = screen.transform.InverseTransformPoint(tip);
			float z = local.z * Mathf.Abs(screen.transform.lossyScale.z);
			int at = Hit(ToPixel(local));
			bool near = z < 0.03f && z > -0.08f && at != Nothing;
			if (near)
			{
				hover = at;
			}
			bool press = z < 0.03f && z > -0.015f && at != Nothing;
			if (press)
			{
				if (!down[i])
				{
					Press(at, i);
				}
				if (at == OnBuy)
				{
					Hold(dt, i);
					holding = true;
				}
			}
			down[i] = press;
		}
		if (!XRSettings.isDeviceActive && Mouse.current != null && Camera.main != null)
		{
			Ray ray = Camera.main.ScreenPointToRay(Mouse.current.position.ReadValue());
			Plane plane = new Plane(-screen.transform.forward, screen.transform.position);
			bool pressed = Mouse.current.leftButton.isPressed;
			float enter;
			int at = Nothing;
			if (plane.Raycast(ray, out enter) && enter < 6f)
			{
				at = Hit(ToPixel(screen.transform.InverseTransformPoint(ray.GetPoint(enter))));
			}
			if (at != Nothing)
			{
				hover = at;
			}
			if (pressed && at != Nothing)
			{
				if (!mouseDown)
				{
					Press(at, -1);
				}
				if (at == OnBuy)
				{
					Hold(dt, -1);
					holding = true;
				}
			}
			mouseDown = pressed;
		}
		if (!holding && holdFill > 0f)
		{
			holdFill = Mathf.MoveTowards(holdFill, 0f, dt * 3f);
			dirty = true;
		}
		bool over = hover != Nothing;
		if (hover != hovered)
		{
			if (over && hover != OnNotice)
			{
				Play(hoverSound, 0.25f);
			}
			hovered = hover;
			dirty = true;
		}
	}

	// A fingertip: your monster's when you're one, else the ape's (borrowed from the keys if this has none).
	private bool Tip(int i, out Vector3 tip)
	{
		if (MonsterPlayer.IsMonster && MonsterPlayer.Fingertip(i == 1, out tip))
		{
			return true;
		}
		tip = Vector3.zero;
		Transform[] tips = Pointing(fingertips) ? fingertips : Borrowed();
		if (tips == null || i >= tips.Length || tips[i] == null || !tips[i].gameObject.activeInHierarchy)
		{
			return false;
		}
		tip = tips[i].position;
		return true;
	}

	private Transform[] Borrowed()
	{
		if (Pointing(borrowed))
		{
			return borrowed;
		}
		borrowed = null;
		if (Time.unscaledTime < nextBorrow)
		{
			return null;
		}
		nextBorrow = Time.unscaledTime + 1f;
		foreach (PressKey k in FindObjectsByType<PressKey>(FindObjectsSortMode.None))
		{
			if (k != null && Pointing(k.fingertips))
			{
				borrowed = k.fingertips;
				return borrowed;
			}
		}
		foreach (CosmeticTerminal t in FindObjectsByType<CosmeticTerminal>(FindObjectsSortMode.None))
		{
			if (t != null && Pointing(t.fingertips))
			{
				borrowed = t.fingertips;
				return borrowed;
			}
		}
		return null;
	}

	private static bool Pointing(Transform[] tips)
	{
		if (tips == null)
		{
			return false;
		}
		for (int i = 0; i < tips.Length; i++)
		{
			if (tips[i] != null && tips[i].gameObject.activeInHierarchy)
			{
				return true;
			}
		}
		return false;
	}

	private int Hit(Vector2Int p)
	{
		if (Inside(BuyRect, p)) return OnBuy;
		if (Inside(BannerRect, p)) return OnBanner;
		if (Inside(OddsRect, p)) return OnOdds;
		if (Inside(NoticeRect, p)) return OnNotice;
		return Nothing;
	}

	private void Press(int what, int finger)
	{
		pressFlash = 0.15f;
		dirty = true;
		Buzz(finger, 0.35f, 0.04f);
		if (what == OnBanner)
		{
			Play(clickSound, 0.8f);
			Browse();
			return;
		}
		if (what == OnOdds)
		{
			Play(clickSound, 0.8f);
			oddsMine = !oddsMine;
			return;
		}
		if (what == OnNotice)
		{
			Play(clickSound, 0.5f);
			notice = (notice + 1) % (Notices.Length + 1);
			noticeAt = Time.unscaledTime;
			return;
		}
		if (what != OnBuy)
		{
			return;
		}
		int kind;
		string label = ButtonAction(out kind);
		if (kind == 4)
		{
			Play(denySound, 0.7f);
			Say(label, true);
		}
	}

	// The next of the monster's skins on the turntable (its own look after the last).
	private void Browse()
	{
		string m = TodayMonster;
		List<GillaSkinCatalog.Skin> skins = GillaMonsterSkins.SkinsOf(m);
		if (skins.Count == 0)
		{
			return;
		}
		// stepping on from what came out: back to the day's monster
		wonSkin = null;
		revealed = false;
		int now = Time.unscaledTime < browseUntil ? browsed : previewSkin;
		int at = -1;
		for (int i = 0; i < skins.Count; i++)
		{
			if (GillaMonsterSkins.NumberOf(skins[i].id) == now)
			{
				at = i;
			}
		}
		browsed = at + 1 < skins.Count ? GillaMonsterSkins.NumberOf(skins[at + 1].id) : 0;
		browseUntil = Time.unscaledTime + BrowseFor;
	}

	// The skin picked on the turntable (what came out, or one stepped to at the top), if any.
	private string PickedSkin()
	{
		if (Bought && revealed)
		{
			return wonSkin;
		}
		if (Time.unscaledTime < browseUntil)
		{
			GillaSkinCatalog.Skin s = GillaMonsterSkins.SkinOfNumber(browsed);
			return s != null ? s.id : null;
		}
		return null;
	}

	private string Why()
	{
		if (!Application.isPlaying)
		{
			return "OPENS IN PLAY";
		}
		if (Busy)
		{
			return "OPENING";
		}
		if (Time.unscaledTime < nextBuy)
		{
			return "ONE MOMENT";
		}
		return GillaMonsterSkins.WhyNotBuy();
	}

	// What the button says and does: 0 nothing (busy), 1 held: buy/open, 4 refused. The crate never puts a skin
	// on (the user, 2026-12-01: "your not supposed to be able to equip it from the monster crate only the
	// wardrob"): that's the Gilla Lab's MONSTERS tab (CosmeticTerminal: its style arrows).
	private string ButtonAction(out int kind)
	{
		if (Busy || rolling)
		{
			kind = 0;
			return "OPENING...";
		}
		string why = Why();
		if (why != null)
		{
			kind = 4;
			return why;
		}
		kind = 1;
		return GillaMonsterSkins.Unopened > 0 ? "OPEN" : "BUY";
	}

	// Held on the button: it fills, and full it buys (or opens) a crate.
	private void Hold(float dt, int finger)
	{
		int kind;
		ButtonAction(out kind);
		if (kind != 1)
		{
			return;
		}
		float before = holdFill;
		holdFill = Mathf.Min(holdFill + dt / HoldFor, 1f);
		if (before <= 0f)
		{
			Play(fillSound, 0.5f);
		}
		Buzz(finger, holdFill * 0.3f + 0.1f, dt * 1.5f);
		dirty = true;
		if (before < 1f && holdFill >= 1f)
		{
			holdFill = 0f;
			Buy();
		}
	}

	// Buys the day's crate (or opens one already paid for) and rolls until it's open. False: it can't now.
	public bool Buy()
	{
		string why = Why();
		if (why != null)
		{
			Say(why, true);
			Play(denySound, 0.7f);
			return false;
		}
		busy = true;
		rolling = true;
		revealed = false;
		wonSkin = null;
		glowShown = -1;
		browseUntil = 0f;
		rollStarted = Time.unscaledTime;
		rollUntil = 0f;
		nextBuy = Time.unscaledTime + 1.5f;
		dirty = true;
		GillaMonsterSkins.Buy(won =>
		{
			busy = false;
			if (this == null)
			{
				return;
			}
			if (string.IsNullOrEmpty(won))
			{
				rolling = false;
				rollUntil = 0f;
				string problem = GillaMonsterSkins.Problem;
				Say(string.IsNullOrEmpty(problem) ? "IT DIDN'T GO THROUGH" : problem, true);
				Play(denySound, 0.8f);
				dirty = true;
				return;
			}
			wonSkin = won;
			boughtAt = Time.unscaledTime;
			Play(openSound, 0.9f);
			GillaSkinCatalog.Skin s = GillaSkinCatalog.Find(won);
			boughtRarity = s != null ? GillaSkinCatalog.RarityName(s.rarity) : null;
			rollUntil = Mathf.Max(Time.unscaledTime + 0.6f, rollStarted + RollAtLeast);
			dirty = true;
		});
		return true;
	}

	// Wears the skin picked on the turntable on its monster (one of yours).
	public void Wear()
	{
		string skin = PickedSkin();
		if (string.IsNullOrEmpty(skin))
		{
			skin = wonSkin;
		}
		string m = MonsterOf(skin);
		if (string.IsNullOrEmpty(m))
		{
			Say("PICK A SKIN AT THE TOP", true);
			return;
		}
		GillaMonsterSkins.Equip(m, skin, why =>
		{
			if (why != null)
			{
				Say(why, true);
				Play(denySound, 0.7f);
				return;
			}
			Say("YOUR " + MonsterLabel(m) + " WEARS " + GillaSkinCatalog.Find(skin).label, false);
			Play(winSound, 0.5f);
		});
		browseUntil = Mathf.Max(browseUntil, Time.unscaledTime + 3f);
		dirty = true;
	}

	// Back to the monster's own look.
	private void TakeOff()
	{
		string picked = PickedSkin();
		string m = picked != null ? MonsterOf(picked) : TodayMonster;
		GillaMonsterSkins.Equip(m, null);
		Say("YOUR " + MonsterLabel(m) + " IN ITS OWN LOOK", false);
		dirty = true;
	}

	private void Say(string s, bool bad)
	{
		banner = s;
		bannerBad = bad;
		bannerUntil = Time.unscaledTime + 3.5f;
		dirty = true;
	}

	private void Play(AudioClip clip, float volume)
	{
		if (clip != null && Application.isPlaying)
		{
			Sfx.Play(new AudioClip[] { clip }, screen != null ? screen.transform.position : transform.position, volume, 0.97f, 1.03f);
		}
	}

	private static void Buzz(int finger, float amplitude, float seconds)
	{
		if (finger < 0)
		{
			return;
		}
		UnityEngine.XR.InputDevice device = InputDevices.GetDeviceAtXRNode(finger != 0 ? XRNode.RightHand : XRNode.LeftHand);
		device.SendHapticImpulse(0, Mathf.Clamp01(amplitude), Mathf.Max(seconds, 0.01f));
	}

	// ------------------------------------------------------------------ the screen

	private void Draw()
	{
		if (tex == null || px == null)
		{
			MakeScreen();
		}
		dirty = false;
		GillaBoardLook.Clear(px, W, H);
		if (awake >= 1f)
		{
			DrawUi();
		}
		else
		{
			Text(title, W / 2, 80, "SKIN CRATE", DarkInk, 2, true);
			if (awake > 0f)
			{
				// it comes on from the top down
				int top = Mathf.RoundToInt(Mathf.SmoothStep(0f, 1f, awake) * H);
				DrawUi();
				for (int y = top; y < H; y++)
				{
					for (int x = 0; x < W; x++)
					{
						px[(H - 1 - y) * W + x] = (y & 1) == 0 ? Black : C(13, 13, 13);
					}
				}
				FillRect(new RectInt(0, Mathf.Min(top, H - 2), W, 2), Line);
			}
		}
		tex.SetPixels32(px);
		tex.Apply(false);   // made without mips: nothing to rebuild on the CPU
		if (block == null)
		{
			block = new MaterialPropertyBlock();
		}
		screen.GetPropertyBlock(block);
		block.SetTexture(BaseMap, tex);
		screen.SetPropertyBlock(block);
	}

	private void DrawUi()
	{
		GillaBoardLook.Frame(px, W, H, 3);
		// the header: TODAY'S SKIN, and your coins
		Text(title, 10, 7, "TODAY'S SKIN", Silver, 1);
		string coins = Mathf.Max(shownCoins, 0).ToString("N0") + " COINS";
		Text(text, W - 10 - Measure(text, coins), 8, coins, Dim, 1);
		GillaBoardLook.Rule(px, W, H, 8, W - 9, 20);
		if (hovered == OnBanner && !rolling)
		{
			Outline(new RectInt(BannerRect.x + 2, BannerRect.y, BannerRect.width - 4, BannerRect.height), DimLine);
		}
		string m = ShownMonster();
		bool opening = rolling || Busy;
		GillaSkinCatalog.Skin s = opening ? null : GillaMonsterSkins.SkinOfNumber(previewSkin);
		// the skin, big
		string name = opening ? "OPENING" + new string('.', 1 + Mathf.FloorToInt(Time.unscaledTime * 4f) % 3) : (s != null ? s.label.ToUpperInvariant() : "OWN LOOK");
		int ns = title == null || title.Measure(name, 2) <= W - 24 ? 2 : 1;
		Text(title, W / 2, ns == 2 ? 26 : 30, name, opening ? Orange : Silver, ns, true);
		// its monster
		Text(text, W / 2, 46, MonsterLabel(s != null ? s.monster : m) + " SKIN", Dim, 1, true);
		// its rarity (and whether it's yours)
		if (s != null)
		{
			string rarity = GillaSkinCatalog.RarityName(s.rarity);
			string mark = GillaMonsterSkins.Owns(s.id) ? "  YOURS" : "";
			int wr = Measure(text, rarity);
			int x = W / 2 - (wr + Measure(text, mark)) / 2;
			Text(text, x, 56, rarity, RarityInk(s.rarity), 1);
			if (mark.Length > 0)
			{
				Text(text, x + wr, 56, mark, Green, 1);
			}
		}
		// the price (or what's just been said)
		string said = Banner;
		int waiting = GillaMonsterSkins.Unopened;
		string price = waiting > 0 ? (waiting == 1 ? "1 CRATE TO OPEN" : waiting + " CRATES TO OPEN") : GillaMonsterSkins.TodayPriceText;
		PricesShown = price;
		if (said != null)
		{
			Text(text, W / 2, 72, Fit(said, W - 20), bannerBad ? Red : Green, 1, true);
		}
		else
		{
			int ps = title == null || title.Measure(price, 2) <= W - 24 ? 2 : 1;
			Text(title, W / 2, ps == 2 ? 67 : 71, price, Gold, ps, true);
		}
		// how many of each rarity you have
		DrawHave(88);
		GillaBoardLook.Rule(px, W, H, 8, W - 9, 100);
		DrawOdds(oddsMine);
		DrawButton();
		DrawNotice(true);
	}

	// Each rarity in the crate and how many of them you have (COMMON 4/4  RARE 2/2 ...), in its colour.
	private void DrawHave(int y)
	{
		List<GillaSkinCatalog.Skin> skins = GillaMonsterSkins.SkinsOf(ShownMonster());
		int[] have = new int[4];
		int[] count = new int[4];
		foreach (GillaSkinCatalog.Skin s in skins)
		{
			int r = Mathf.Clamp((int)s.rarity, 0, 3);
			count[r]++;
			if (GillaMonsterSkins.Owns(s.id))
			{
				have[r]++;
			}
		}
		List<string> parts = new List<string>();
		List<int> rarities = new List<int>();
		for (int r = 0; r < 4; r++)
		{
			if (count[r] == 0)
			{
				continue;
			}
			parts.Add(GillaSkinCatalog.RarityName((GillaSkinCatalog.Rarity)r) + " " + have[r] + "/" + count[r]);
			rarities.Add(r);
		}
		const string gap = "   ";
		int width = 0;
		for (int i = 0; i < parts.Count; i++)
		{
			width += Measure(text, parts[i]) + (i > 0 ? Measure(text, gap) : 0);
		}
		int x = W / 2 - width / 2;
		for (int i = 0; i < parts.Count; i++)
		{
			if (i > 0)
			{
				x += Measure(text, gap);
			}
			Text(text, x, y, parts[i], RarityInk((GillaSkinCatalog.Rarity)rarities[i]), 1);
			x += Measure(text, parts[i]);
		}
	}

	// The odds box: each rarity's chance (or yours of one you don't have yet: poke it).
	private void DrawOdds(bool showing)
	{
		string m = ShownMonster();
		List<GillaSkinCatalog.Skin> skins = GillaMonsterSkins.SkinsOf(m);
		int[] weight = new int[4];
		int[] fresh = new int[4];
		int[] count = new int[4];
		int total = 0;
		foreach (GillaSkinCatalog.Skin s in skins)
		{
			int r = Mathf.Clamp((int)s.rarity, 0, 3);
			int w = GillaMonsterSkins.WeightOf(s);
			total += w;
			weight[r] += w;
			count[r]++;
			if (!GillaMonsterSkins.Owns(s.id))
			{
				fresh[r] += w;
			}
		}
		RectInt box = OddsRect;
		Outline(box, hovered == OnOdds ? Line : DimLine);
		Text(text, box.x + box.width / 2, box.y + 4, showing ? "NEW ONE" : "ODDS", Dim, 1, true);
		List<string> said = new List<string>();
		int y = box.y + 16;
		for (int r = 0; r < 4; r++)
		{
			if (count[r] == 0)
			{
				continue;
			}
			GillaSkinCatalog.Rarity rarity = (GillaSkinCatalog.Rarity)r;
			Color32 rc = GillaSkinCatalog.RarityColour(rarity);
			FillRect(new RectInt(box.x + 4, y + 1, 5, 5), rc);
			string name = GillaSkinCatalog.RarityName(rarity);
			Text(text, box.x + 12, y, name, RarityInk(rarity), 1);
			float chance = total > 0 ? (showing ? fresh[r] : weight[r]) / (float)total : 0f;
			string pc = Percent(chance, true);
			Text(text, box.xMax - 4 - Measure(text, pc), y, pc, chance > 0f ? Soft : Dim, 1);
			said.Add(name + " " + pc);
			y += 11;
		}
		OddsShown = string.Join(" | ", said);
	}

	// The notices box: one after another (one of them when the next monster's crate comes), wrapped to fit.
	private void DrawNotice(bool showing)
	{
		RectInt box = NoticeRect;
		Outline(box, DimLine);
		if (!showing)
		{
			NoticeShown = "";
			return;
		}
		string s;
		if (notice >= Notices.Length)
		{
			float left = Mathf.Max(0f, GillaMonsterSkins.NextAt - Time.unscaledTime);
			int hours = Mathf.FloorToInt(left / 3600f);
			int minutes = Mathf.FloorToInt(left / 60f) % 60;
			s = GillaMonsterSkins.NextAt > 0f ? "NEXT MONSTER'S CRATE IN " + hours + "H " + minutes.ToString("00") + "M" : Notices[0];
		}
		else
		{
			s = Notices[notice];
		}
		NoticeShown = s;
		List<string> lines = WrapText(s, box.width - 8);
		int y = box.y + 6;
		for (int i = 0; i < lines.Count && i < 5; i++)
		{
			Text(text, box.x + box.width / 2, y, lines[i], i == 0 ? Soft : Dim, 1, true);
			y += 11;
		}
	}

	// Words onto lines no wider than width (pixels).
	private List<string> WrapText(string s, int width)
	{
		List<string> lines = new List<string>();
		string line = "";
		foreach (string word in s.Split(' '))
		{
			string tried = line.Length == 0 ? word : line + " " + word;
			if (line.Length > 0 && Measure(text, tried) > width)
			{
				lines.Add(line);
				line = word;
			}
			else
			{
				line = tried;
			}
		}
		if (line.Length > 0)
		{
			lines.Add(Fit(line, width));
		}
		return lines;
	}

	// The BUY button: held, it fills, and full it buys a crate (BUY, HOLD under it); when it can't, why not.
	private void DrawButton()
	{
		int kind;
		string label = ButtonAction(out kind);
		RectInt r = BuyRect;
		bool live = kind == 1;
		Color32 face = live ? GillaBoardLook.Solid : Dark;
		if (pressFlash > 0f && hovered == OnBuy)
		{
			face = GillaBoardLook.Dots;
		}
		FillRect(new RectInt(r.x + 3, r.y, r.width - 6, r.height), face);
		FillRect(new RectInt(r.x, r.y + 3, r.width, r.height - 6), face);
		FillRect(new RectInt(r.x + 1, r.y + 1, r.width - 2, r.height - 2), face);
		if (holdFill > 0f && live)
		{
			int h = Mathf.RoundToInt((r.height - 2) * holdFill);
			FillRect(new RectInt(r.x + 1, r.yMax - 1 - h, r.width - 2, h), Gold[1]);
		}
		if (hovered == OnBuy && live)
		{
			Outline(new RectInt(r.x - 2, r.y - 2, r.width + 4, r.height + 4), Line);
		}
		if (live)
		{
			Color32[] ink = BlackInk;
			int scale = title == null || title.Measure(label, 2) <= r.width - 8 ? 2 : 1;
			Text(title, r.x + r.width / 2, r.y + 16, label, ink, scale, true);
			Text(text, r.x + r.width / 2, r.y + 40, "HOLD", ink, 1, true);
			return;
		}
		// busy or refused: what it says, on as many lines as it takes
		List<string> lines = WrapText(label, r.width - 8);
		int y = r.y + r.height / 2 - lines.Count * 11 / 2 + 2;
		for (int i = 0; i < lines.Count && i < 4; i++)
		{
			Text(text, r.x + r.width / 2, y, lines[i], kind == 0 ? Orange : Dim, 1, true);
			y += 11;
		}
	}

	private static string Percent(float v, bool whole)
	{
		float p = Mathf.Clamp01(v) * 100f;
		if (whole || p <= 0f || p >= 10f || Mathf.Abs(p - Mathf.Round(p)) < 0.05f)
		{
			return Mathf.RoundToInt(p) + "%";
		}
		return p.ToString("0.0") + "%";
	}

	private static string MonsterLabel(string name)
	{
		if (string.IsNullOrEmpty(name))
		{
			return "MONSTER";
		}
		MonsterCatalog.Entry e = MonsterCatalog.Of(MonsterChoice.NumberOf(name));
		if (e != null && !string.IsNullOrEmpty(e.label))
		{
			return e.label.ToUpperInvariant();
		}
		return name.ToUpperInvariant();
	}

	// The text cut down (with a dot) to fit that many pixels.
	private string Fit(string s, int width)
	{
		if (string.IsNullOrEmpty(s) || Measure(text, s) <= width)
		{
			return s;
		}
		while (s.Length > 1 && Measure(text, s + ".") > width)
		{
			s = s.Substring(0, s.Length - 1);
		}
		return s.TrimEnd() + ".";
	}

	private static int Measure(ScreenFont font, string s, int scale = 1)
	{
		if (string.IsNullOrEmpty(s))
		{
			return 0;
		}
		return font != null ? font.Measure(s, scale) : PixelFont.Measure(s, scale);
	}

	private void Text(ScreenFont font, int x, int y, string s, Color32[] colours, int scale, bool centred = false)
	{
		if (string.IsNullOrEmpty(s))
		{
			return;
		}
		if (font == null)
		{
			int w = PixelFont.Measure(s, scale);
			PixelFont.Draw(px, W, H, centred ? x - w / 2 : x, y, s, colours[0], scale);
			return;
		}
		ScreenFont.Style style = new ScreenFont.Style();
		style.scale = scale;
		style.colours = colours;
		if (centred)
		{
			font.DrawCentred(px, W, H, x, y, s, style);
		}
		else
		{
			font.Draw(px, W, H, x, y, s, style);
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
		int x1 = Mathf.Min(r.xMax, W);
		int y1 = Mathf.Min(r.yMax, H);
		for (int y = Mathf.Max(r.yMin, 0); y < y1; y++)
		{
			for (int x = Mathf.Max(r.xMin, 0); x < x1; x++)
			{
				px[(H - 1 - y) * W + x] = c;
			}
		}
	}

	private void Outline(RectInt r, Color32 c)
	{
		for (int x = r.xMin; x < r.xMax; x++)
		{
			Set(x, r.yMin, c);
			Set(x, r.yMax - 1, c);
		}
		for (int y = r.yMin; y < r.yMax; y++)
		{
			Set(r.xMin, y, c);
			Set(r.xMax - 1, y, c);
		}
	}

	private static bool Inside(RectInt r, Vector2Int p)
	{
		return p.x >= r.xMin && p.x < r.xMax && p.y >= r.yMin && p.y < r.yMax;
	}

	// A point on the screen (its own space, a 1 x 1 quad) to its pixel, from the top left.
	private Vector2Int ToPixel(Vector3 local)
	{
		return new Vector2Int(Mathf.FloorToInt((local.x + 0.5f) * W), Mathf.FloorToInt((0.5f - local.y) * H));
	}
}
