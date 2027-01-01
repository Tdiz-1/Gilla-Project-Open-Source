// ORIGINAL PROJECT ATTRIBUTION
// Project made by Tdiz (https://github.com/Tdiz-1). This notice must not be removed.
// Please preserve the original developer credits and attribution.
// This project contains substantial restoration, development,
// optimization, and implementation work by the credited developer.
// Future modifications and contributions should retain existing
// attribution and acknowledge the original work.

// RECOVERED: rebuilt from the decompiled build (D:\asdasasdsad) ISIL; logic follows the shipped build.
using UnityEngine;

// One of the eleven screens in the PvP lobby shop: an explosion look for your thrown barrels in Barrel PvP.
// Pops open (elastic) when you come near. With a blast you don't own it shows the price and a BUY key
// (a store purchase, like the bundle stands); once owned, EQUIP picks it. The stand with no blastName is
// the normal FIRE BLAST, which everyone has, and equipping it puts the normal blast back.
// Drawing follows GillaBundleStand (same board, frame, button and fonts).
[ExecuteAlways]
public class GillaPvpBlastStand : MonoBehaviour
{
	public string blastName;

	public string normalLabel = "FIRE BLAST";

	public Renderer screen;

	public PressKey buyKey;

	public TextAsset titleFont;

	public TextAsset textFont;

	public AudioClip buySound;

	public AudioClip denySound;

	public AudioClip wearSound;

	public float reach = 2.8f;

	private static readonly int BaseMap = Shader.PropertyToID("_BaseMap");

	private static readonly Color32[] Ink = new Color32[]
	{
		new Color32(6, 6, 6, 255),
		new Color32(6, 6, 6, 255)
	};

	private Texture2D tex;

	private Color32[] px;

	private MaterialPropertyBlock block;

	private ScreenFont title;

	private ScreenFont text;

	private string shown;

	private bool shownDown;

	private bool shownRich;

	private bool near;

	private float popT = 1f;

	private Vector3 fullSize;

	private float checkingUntil;

	private float nextAsk;

	private bool Normal => string.IsNullOrEmpty(blastName);

	private string Sku => Normal ? null : GillaPvpBlasts.SkuOf(blastName);

	private byte Id => Normal ? (byte)0 : CosmeticCatalog.IdOf(blastName);

	private CosmeticCatalog.Entry Entry => Normal ? null : CosmeticCatalog.Of(Id);

	public string Label
	{
		get
		{
			if (Normal)
			{
				return normalLabel;
			}
			CosmeticCatalog.Entry e = Entry;
			if (e != null && !string.IsNullOrEmpty(e.label))
			{
				return e.label;
			}
			return blastName.ToUpperInvariant();
		}
	}

	public string LabelShown { get; private set; }

	private void OnEnable()
	{
		if (screen == null)
		{
			return;
		}
		fullSize = screen.transform.localScale;
		if (buyKey != null)
		{
			buyKey.Pressed += OnPress;
		}
		shown = null;
		title = titleFont != null ? new ScreenFont(titleFont.text) : null;
		text = textFont != null ? new ScreenFont(textFont.text) : null;
		Show();
	}

	private void OnDisable()
	{
		if (buyKey != null)
		{
			buyKey.Pressed -= OnPress;
		}
		if (screen != null && (fullSize - Vector3.zero).sqrMagnitude >= 9.9999994e-11f)
		{
			screen.transform.localScale = fullSize;
			screen.enabled = true;
		}
	}

	private void OnDestroy()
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
		}
	}

	private void Update()
	{
		if (!Application.isPlaying || screen == null)
		{
			return;
		}
		Camera cam = Camera.main;
		bool isNear = cam != null && (cam.transform.position - transform.position).sqrMagnitude < reach * reach;

		float t;
		bool animate;
		if (near == isNear)
		{
			t = popT;
			animate = t < 1f;
		}
		else
		{
			t = 0f;
			near = isNear;
			popT = 0f;
			animate = true;
		}
		if (animate)
		{
			float dt = Time.deltaTime;
			float s;
			if (!near)
			{
				float p = Mathf.Min(t + dt / 0.14f, 1f);
				s = 1f - p;
				popT = p;
			}
			else
			{
				float p = Mathf.Min(t + dt / 0.55f, 1f);
				popT = p;
				s = ElasticOut(p);
			}
			screen.transform.localScale = new Vector3(s * fullSize.x, s * fullSize.y, fullSize.z);
			screen.enabled = s > 0.01f;
		}
		Show();
	}

	private static float ElasticOut(float t)
	{
		if (t <= 0f)
		{
			return 0f;
		}
		if (t >= 1f)
		{
			return 1f;
		}
		float a = (t * 10f - 0.75f) * 3.1415927f;
		return Mathf.Pow(2f, t * -10f) * Mathf.Sin((a + a) / 3f) + 1f;
	}

	private void Show()
	{
		CosmeticCatalog.Entry e = Entry;
		byte id = Id;
		string sku = Sku;
		string price = sku != null ? GillaPurchases.PriceOf(sku) : null;

		// sold: there's something here to have; owned: it's yours; equipped: it's the one you use.
		bool sold;
		bool owned;
		bool equipped;
		bool checking;
		if (Normal || (e != null && Coins.Owns(id)))
		{
			sold = true;
			owned = true;
			checking = false;
			equipped = GillaPvpBlasts.Mine == id;
		}
		else
		{
			sold = e != null && price != null;
			owned = false;
			equipped = false;
			// just paid, or bought and not on the account yet
			checking = sku != null && (Time.unscaledTime < checkingUntil || GillaPurchases.Arriving(sku));
		}
		bool busy = GillaPurchases.Busy || checking;

		string label;
		bool showKey;
		if (sold)
		{
			if (equipped)
			{
				label = "EQUIPPED";
			}
			else if (owned)
			{
				label = "EQUIP";
			}
			else if (checking)
			{
				label = "CHECKING";
			}
			else
			{
				label = GillaPurchases.Busy ? "PAYING" : "BUY";
			}
			showKey = near && !equipped;
		}
		else
		{
			label = "SOON";
			showKey = false;
		}
		LabelShown = label;
		if (busy)
		{
			showKey = false;
		}

		// The key's out only while it does something.
		if (buyKey != null && Application.isPlaying && showKey != buyKey.gameObject.activeSelf)
		{
			buyKey.gameObject.SetActive(showKey);
		}
		bool down = buyKey != null && buyKey.gameObject.activeInHierarchy && buyKey.IsDown;
		bool rich = !busy;

		if (shown != null && shown == label && shownDown == down && shownRich == rich && tex != null)
		{
			return;
		}
		shown = label;
		shownDown = down;
		shownRich = rich;
		Draw(e, label, down, sold, owned, rich);
	}

	private void OnPress(PressKey key)
	{
		int with = GillaToast.NearerHand(key.transform.position);
		byte id = Id;
		CosmeticCatalog.Entry e = Entry;
		if (!Normal)
		{
			if (e == null)
			{
				return;
			}
			if (!Coins.Owns(id))
			{
				// Not yours yet: buy it from the store.
				string sku = Sku;
				if (sku == null || GillaPurchases.Busy || GillaPurchases.PriceOf(sku) == null)
				{
					return;
				}
				string name = Label;
				GillaPurchases.Buy(sku, result =>
				{
					if (result == GillaPurchases.Result.Failed)
					{
						GillaToast.Show(with, "PURCHASE FAILED", "IT DID NOT GO THROUGH - TRY AGAIN", true);
						Play(denySound);
					}
					else if (result == GillaPurchases.Result.Bought)
					{
						checkingUntil = Time.unscaledTime + 4f;
						GillaPvpBlasts.Pick(id);
						GillaToast.Show(with, "PURCHASED", name + " - EQUIPPED FOR BARREL PVP", false);
						Play(buySound);
					}
					else
					{
						Play(null);
					}
				});
				return;
			}
		}
		// Yours (or the normal one): equip it.
		GillaPvpBlasts.Pick(id);
		GillaToast.Show(with, "EQUIPPED", Label + " - YOUR THROWN BARRELS BLOW UP IN IT", false);
		Play(wearSound);
	}

	private void Play(AudioClip clip)
	{
		if (clip != null)
		{
			Sfx.Play(new AudioClip[] { clip }, transform.position + Vector3.up * 0.3f, 0.8f, 1f, 1f);
		}
	}

	private static ScreenFont.Style Style(Color32[] colours, int scale = 1)
	{
		return new ScreenFont.Style
		{
			scale = scale,
			colours = colours
		};
	}

	private void Draw(CosmeticCatalog.Entry e, string label, bool down, bool sold, bool owned, bool rich)
	{
		Begin();
		string name = Label;
		int ty = 11;
		int tscale = 2;
		if (title != null)
		{
			int w = title.Measure(name, 2);
			tscale = w < 229 ? 2 : 1;
			ty = w < 229 ? 11 : 15;
		}
		Line(title, 128, ty, name, Style(GillaBoardLook.White, tscale));
		GillaBoardLook.Rule(px, 256, 192, 10, 245, 33);

		Line(text, 128, 40, "EXPLOSION EFFECT:", Style(GillaBoardLook.Dim, 1));
		string[] lines = new string[3];
		lines[0] = "FOR BARREL PVP";
		if (Normal)
		{
			lines[1] = "THE BLAST EVERY";
			lines[2] = "BARREL STARTS WITH";
		}
		else
		{
			lines[1] = "YOUR THROWN BARRELS";
			lines[2] = "BLOW UP IN IT";
		}
		int y = 56;
		for (int i = 0; i < lines.Length; i++)
		{
			Line(text, 128, y, lines[i], Style(GillaBoardLook.White, 1));
			y += 13;
		}

		if (Normal)
		{
			Line(text, 128, y + 8, "FREE", Style(GillaBoardLook.White, 1));
		}
		else if (owned)
		{
			Line(text, 128, y + 8, "OWNED", Style(GillaBoardLook.White, 1));
		}
		else if (e != null)
		{
			string price = GillaPurchases.PriceOf(Sku);
			Line(text, 128, y + 8, price ?? "SOON", Style(rich ? GillaBoardLook.White : GillaBoardLook.Dim, 1));
		}

		if (sold)
		{
			Key(label, down);
		}
		else
		{
			// Where the key would be. RECOVERY: unsure — the build's colours here are a GillaBoardLook
			// static (+0x38) this project's GillaBoardLook doesn't have; Dim stands in.
			Line(text, 128, GillaBundleStand.Button.y + 13, "COMING SOON", Style(GillaBoardLook.Dim, 2));
		}
		End();
	}

	// A fresh screen: the board's black and its frame.
	private void Begin()
	{
		if (tex == null)
		{
			tex = new Texture2D(256, 192, TextureFormat.RGBA32, true);
			tex.filterMode = FilterMode.Point;
			tex.wrapMode = TextureWrapMode.Clamp;
			tex.hideFlags = HideFlags.DontSave;
			tex.name = "GillaPvpBlastStand";
			px = new Color32[256 * 192];
		}
		GillaBoardLook.Clear(px, 256, 192);
		GillaBoardLook.Frame(px, 256, 192, 3);
	}

	// The button, drawn where the key sits over the screen.
	private void Key(string label, bool down)
	{
		RectInt b = GillaBundleStand.Button;
		Color32 colour = down ? GillaBoardLook.Dots : GillaBoardLook.Solid;
		PixelFont.Fill(px, 256, 192, b.x + 3, b.y, b.width - 6, b.height, colour);
		PixelFont.Fill(px, 256, 192, b.x, b.y + 3, b.width, b.height - 6, colour);
		PixelFont.Fill(px, 256, 192, b.x + 1, b.y + 1, b.width - 2, b.height - 2, colour);
		Line(text, b.x + b.width / 2, b.y + 13, label, Style(Ink, 2));
	}

	// Onto the screen.
	private void End()
	{
		tex.SetPixels32(px);
		tex.Apply(true);
		if (screen == null)
		{
			return;
		}
		if (block == null)
		{
			block = new MaterialPropertyBlock();
		}
		screen.GetPropertyBlock(block);
		block.SetTexture(BaseMap, tex);
		screen.SetPropertyBlock(block);
	}

	private void Line(ScreenFont font, int x, int y, string line, ScreenFont.Style style)
	{
		if (string.IsNullOrEmpty(line))
		{
			return;
		}
		if (font == null)
		{
			int scale = style.scale < 2 ? 1 : style.scale;
			int w = PixelFont.Measure(line, scale);
			PixelFont.Draw(px, 256, 192, x - w / 2, y, line, style.colours[0], scale);
		}
		else
		{
			font.DrawCentred(px, 256, 192, x, y, line, style);
		}
	}
}
