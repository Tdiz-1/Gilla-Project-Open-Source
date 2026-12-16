// ORIGINAL PROJECT ATTRIBUTION
// Please preserve the original developer credits and attribution.
// This project contains substantial restoration, development,
// optimization, and implementation work by the credited developer.
// Future modifications and contributions should retain existing
// attribution and acknowledge the original work.

// Reconstructed for the restored project from the shipped build's metadata (no method bodies survived).
// GillaRainbowText: a pixel-font sign (the menu stands' TELEPORT / GO ANYWHERE signs, MOD MENUS, FREE MODS,
// the title statues' names, the staff room's plate). Its text is drawn from a ScreenFont bake (a TextAsset
// from Assets/Gilla/Fonts, the same fonts GillaMenuStand draws its screens with; with none, the built-in
// PixelFont) into a small texture on a quad of its own (made at run time and in the editor, never saved),
// `pixel` metres to a font pixel, with a dark ring round the letters, through a property block on Material.
// Its letters run with a rainbow that scrolls across them (`speed` cycles a second, `spread` rainbows
// across the text, at `saturation`), or with Rainbow off are a still fill from Top to Bottom.
// Chunky (big signs): finer letters (`detail` texture pixels to a font pixel) with a thick outline, a 3D
// block under them, a shine on their upper half, a glint sweeping across every `glintEvery` seconds and
// letters that bounce one after another. Smooth: Chunky's letters baked once into a soft mask (fill in red,
// outline in green) for a Gilla/RainbowSign material (Smooth Material), which does the colour on the GPU;
// with no such material it stays Chunky. Two Sided adds a second copy facing the other way.
using UnityEngine;

[ExecuteAlways]
public class GillaRainbowText : MonoBehaviour
{
	private struct Letter
	{
		public int x;

		public int[] fill;

		public int[] ring;

		public float phase;
	}

	private static readonly int BaseMap = Shader.PropertyToID("_BaseMap");

	// The ring round the letters: its edge, then its corners (the plain look), the chunky outline's middle.
	private static readonly Color32[] Outline = new Color32[]
	{
		new Color32(10, 10, 12, 255),
		new Color32(26, 26, 30, 255),
		new Color32(18, 18, 22, 255)
	};

	private const int Stops = 7;

	public string text = "TEXT";

	[Tooltip("A ScreenFont bake (Assets/Gilla/Fonts).")]
	public TextAsset font;

	public Material material;

	[Tooltip("World size of one pixel of the text (m).")]
	public float pixel = 0.013f;

	[Tooltip("Rainbow scroll speed (full cycles per second).")]
	public float speed = 0.35f;

	[Tooltip("How many rainbows fit across the text.")]
	public float spread = 1f;

	[Range(0f, 1f)]
	public float saturation = 0.85f;

	[Tooltip("Off: a still two-colour fill (top to bottom) instead of the scrolling rainbow, e.g. a name title's.")]
	public bool rainbow = true;

	public Color32 top = new Color32(255, 255, 255, 255);

	public Color32 bottom = new Color32(255, 255, 255, 255);

	[Tooltip("Readable from behind too: a second copy faces the other way (use with a one-sided material).")]
	public bool twoSided;

	[Header("Chunky look (big signs)")]
	[Tooltip("Finer letters with a thick outline, a 3D block under them, a shine and bouncing letters.")]
	public bool chunky;

	[Tooltip("Texture pixels per font pixel. The sign keeps its size; edges get finer.")]
	[Range(2f, 8f)]
	public int detail = 4;

	[Tooltip("Outline thickness (texture pixels).")]
	[Range(0f, 6f)]
	public int outline = 3;

	[Tooltip("Depth of the 3D block under the letters (texture pixels).")]
	[Range(0f, 12f)]
	public int depth = 5;

	[Tooltip("How high the letters bounce (texture pixels); 0 = still.")]
	[Range(0f, 16f)]
	public int bounce = 5;

	[Tooltip("Bounces per second.")]
	public float bounceSpeed = 0.6f;

	[Tooltip("Seconds between glints sweeping across the letters; 0 = none.")]
	public float glintEvery = 3.5f;

	[Header("Smooth (GPU shader)")]
	[Tooltip("With Chunky's letters: bake them once into a soft mask and draw with Smooth Material (Gilla/RainbowSign): anti-aliased at any distance, rainbow, shine, glint and a wave all on the GPU, no repainting each frame.")]
	public bool smooth;

	[Tooltip("A Gilla/RainbowSign material; its settings (speed, wave, shine...) are the look.")]
	public Material smoothMaterial;

	private Transform quad;

	private Transform back;

	private Texture2D tex;

	private ScreenFont screenFont;

	// What doesn't change from frame to frame (the plain look's ring and the clear round it).
	private Color32[] edge;

	private Color32[] px;

	// The rainbow's stops at this saturation (red round to red).
	private readonly Color32[] colours = new Color32[Stops];

	private bool painted;

	private int w;

	private int h;

	private Letter[] letters;

	// The text's size in font pixels.
	private int textW;

	private int textH;

	private static readonly Color32 Clear = new Color32(0, 0, 0, 0);

	private static readonly Color32 Ink = new Color32(255, 255, 255, 255);

	private static readonly int AspectId = Shader.PropertyToID("_Aspect");

	// Texture pixels round the text (outline, block, bounce, the soft mask's blur).
	private int smoothPad;

	private MaterialPropertyBlock block;
	private bool stale;
	private float coloursFor = -1f;
	// Where the letters' face sits in the texture: left, and the baseline row of the top of the text.
	private int faceX;
	private int faceY;
	private bool smoothNow;

	private bool Chunky
	{
		get { return chunky || smooth; }
	}

	private int Detail
	{
		get { return Chunky ? Mathf.Clamp(detail, 2, 8) : 1; }
	}

	private void OnEnable()
	{
		Build();
		Paint(Now());
	}

	private void OnDisable()
	{
		if (quad != null)
		{
			Kill(quad.gameObject);
			quad = null;
		}
		if (back != null)
		{
			Kill(back.gameObject);
			back = null;
		}
		if (tex != null)
		{
			Kill(tex);
			tex = null;
		}
		painted = false;
	}

	private void OnValidate()
	{
		// can't make or break objects in OnValidate: the next Update rebuilds it
		stale = true;
	}

	private void Update()
	{
		if (stale || quad == null || tex == null)
		{
			stale = false;
			Build();
			painted = false;
		}
		if (smoothNow)
		{
			return;      // the GPU does it
		}
		bool moving = rainbow && Mathf.Abs(speed) > 0.0001f;
		if (Chunky && (bounce > 0 || glintEvery > 0f))
		{
			moving = true;
		}
		if (!painted || (moving && Application.isPlaying) || (moving && !Application.isPlaying && Time.frameCount % 2 == 0))
		{
			Paint(Now());
		}
	}

	private static float Now()
	{
		return Application.isPlaying ? Time.time : (float)(Time.realtimeSinceStartupAsDouble % 3600.0);
	}

	private void Build()
	{
		screenFont = font != null ? new ScreenFont(font.text) : null;
		BuildLetters();
		int d = Detail;
		smoothNow = smooth && smoothMaterial != null;
		if (Chunky)
		{
			int o = Mathf.Clamp(outline, 0, 6);
			int dep = Mathf.Clamp(depth, 0, 12);
			int bnc = Mathf.Clamp(bounce, 0, 16);
			smoothPad = o + (smoothNow ? 3 : 1);
			w = textW * d + smoothPad * 2;
			h = textH * d + smoothPad * 2 + dep + bnc;
			faceX = smoothPad;
			faceY = smoothPad + bnc;      // room above for the bounce
		}
		else
		{
			smoothPad = 1;
			w = textW + 2;
			h = textH + 2;
			faceX = 1;
			faceY = 1;
		}
		w = Mathf.Max(w, 2);
		h = Mathf.Max(h, 2);
		if (tex == null || tex.width != w || tex.height != h)
		{
			if (tex != null)
			{
				Kill(tex);
			}
			tex = new Texture2D(w, h, TextureFormat.RGBA32, false);
			tex.name = "GillaRainbowText";
			tex.wrapMode = TextureWrapMode.Clamp;
			tex.hideFlags = HideFlags.HideAndDontSave;
		}
		tex.filterMode = smoothNow ? FilterMode.Bilinear : FilterMode.Point;
		px = new Color32[w * h];
		edge = new Color32[w * h];
		if (!Chunky)
		{
			// the plain look's ring never changes: drawn once
			for (int i = 0; i < letters.Length; i++)
			{
				int[] ring = letters[i].ring;
				for (int k = 0; k < ring.Length; k++)
				{
					int c = ring[k];
					int x = (c & 0xFFFF) - 1 + faceX;
					int y = (c >> 16) - 1 + faceY;
					int at = (h - 1 - y) * w + x;
					if (x >= 0 && y >= 0 && x < w && y < h && edge[at].a == 0)
					{
						edge[at] = Outline[0];
					}
				}
			}
		}
		MakeQuads();
		if (smoothNow)
		{
			BakeSmooth();
		}
		SetBlock();
		painted = false;
	}

	private void MakeQuads()
	{
		if (quad == null)
		{
			quad = MakeQuad("Text Quad");
		}
		if (twoSided)
		{
			if (back == null)
			{
				back = MakeQuad("Text Quad (back)");
			}
		}
		else if (back != null)
		{
			Kill(back.gameObject);
			back = null;
		}
		float size = Mathf.Max(0.0002f, pixel) / Detail;
		Vector3 s = transform.lossyScale;
		float sx = Mathf.Abs(s.x) > 0.0001f ? 1f / s.x : 1f;
		float sy = Mathf.Abs(s.y) > 0.0001f ? 1f / s.y : 1f;
		Vector3 scale = new Vector3(w * size * sx, h * size * sy, 1f);
		// the letters' face centred on this transform (the block and the bounce room hang off it)
		float faceMidRow = faceY + textH * Detail * 0.5f;
		float offsetY = (h * 0.5f - faceMidRow) * size * sy;
		Material m = smoothNow ? smoothMaterial : material;
		Transform[] both = new Transform[] { quad, back };
		for (int i = 0; i < both.Length; i++)
		{
			Transform q = both[i];
			if (q == null)
			{
				continue;
			}
			q.localScale = scale;
			q.localPosition = new Vector3(0f, offsetY, 0f);
			q.localRotation = i == 0 ? Quaternion.identity : Quaternion.Euler(0f, 180f, 0f);
			Renderer r = q.GetComponent<Renderer>();
			if (r != null)
			{
				if (m != null)
				{
					r.sharedMaterial = m;
				}
				r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
				r.receiveShadows = false;
			}
		}
	}

	private Transform MakeQuad(string name)
	{
		GameObject go = GameObject.CreatePrimitive(PrimitiveType.Quad);
		go.name = name;
		go.hideFlags = HideFlags.DontSave | HideFlags.NotEditable;
		go.layer = gameObject.layer;
		Collider c = go.GetComponent<Collider>();
		if (c != null)
		{
			Kill(c);
		}
		Transform t = go.transform;
		t.SetParent(transform, false);
		return t;
	}

	private void SetBlock()
	{
		if (block == null)
		{
			block = new MaterialPropertyBlock();
		}
		Transform[] both = new Transform[] { quad, back };
		for (int i = 0; i < both.Length; i++)
		{
			if (both[i] == null)
			{
				continue;
			}
			Renderer r = both[i].GetComponent<Renderer>();
			if (r == null)
			{
				continue;
			}
			r.GetPropertyBlock(block);
			block.SetTexture(BaseMap, tex);
			block.SetFloat(AspectId, h > 0 ? (float)w / h : 1f);
			r.SetPropertyBlock(block);
		}
	}

	private void Paint(float time)
	{
		if (tex == null || px == null || letters == null || smoothNow)
		{
			return;
		}
		if (Chunky)
		{
			PaintChunky(time);
		}
		else
		{
			System.Array.Copy(edge, px, px.Length);
			float shift = time * speed;
			float across = Mathf.Max(1, textW);
			for (int i = 0; i < letters.Length; i++)
			{
				int[] fill = letters[i].fill;
				for (int k = 0; k < fill.Length; k++)
				{
					int c = fill[k];
					int fx = c & 0xFFFF;
					int fy = c >> 16;
					Color32 col = ColourAt(fx / across, fy / (float)Mathf.Max(1, textH - 1), shift);
					Put(fx + faceX, fy + faceY, col);
				}
			}
		}
		tex.SetPixels32(px);
		tex.Apply(false);
		painted = true;
	}

	// The fill's colour at a place on the text (0-1 across, 0-1 down).
	private Color32 ColourAt(float across, float down, float shift)
	{
		if (!rainbow)
		{
			return Color32.Lerp(top, bottom, Mathf.Clamp01(down));
		}
		if (!Mathf.Approximately(coloursFor, saturation))
		{
			coloursFor = saturation;
			for (int i = 0; i < Stops; i++)
			{
				Color c = Color.HSVToRGB((float)i / (Stops - 1) % 1f, Mathf.Clamp01(saturation), 1f);
				colours[i] = c;
			}
		}
		float f = Mathf.Repeat(across * spread - shift, 1f);
		return ScreenFont.Gradient(colours, f);
	}

	// Each character's lit font pixels (text space: x right from the text's left, y down from its top) and
	// the plain look's one-pixel ring round them.
	private void BuildLetters()
	{
		string s = text ?? "";
		int lineH;
		if (screenFont != null)
		{
			textW = screenFont.Measure(s, 1);
			lineH = screenFont.ascent + screenFont.descent;
			if (lineH < 1)
			{
				lineH = screenFont.size;
			}
		}
		else
		{
			textW = PixelFont.Measure(s, 1);
			lineH = PixelFont.H;
		}
		textW = Mathf.Max(textW, 1);
		textH = Mathf.Max(lineH, 1);
		letters = new Letter[s.Length];
		int pen = 0;
		bool[] all = new bool[textW * textH];
		for (int i = 0; i < s.Length; i++)
		{
			string one = s.Substring(i, 1);
			int adv = screenFont != null ? screenFont.Measure(one, 1) : PixelFont.Measure(one, 1) + (i < s.Length - 1 ? 1 : 0);
			int bw = Mathf.Max(adv + 4, 4);
			Color32[] scratch = new Color32[bw * textH];
			if (screenFont != null)
			{
				ScreenFont.Style st = default(ScreenFont.Style);
				st.scale = 1;
				st.colours = new Color32[] { Ink };
				screenFont.Draw(scratch, bw, textH, 2, 0, one, in st);
			}
			else
			{
				PixelFont.Draw(scratch, bw, textH, 2, 0, one, Ink, 1);
			}
			System.Collections.Generic.List<int> cells = new System.Collections.Generic.List<int>();
			for (int y = 0; y < textH; y++)
			{
				for (int x = 0; x < bw; x++)
				{
					if (scratch[(textH - 1 - y) * bw + x].a == 0)
					{
						continue;
					}
					int tx = pen + x - 2;
					if (tx < 0 || tx >= textW)
					{
						continue;
					}
					cells.Add(Pack(tx, y));
					all[y * textW + tx] = true;
				}
			}
			Letter l = new Letter();
			l.x = pen;
			l.fill = cells.ToArray();
			l.phase = i * 0.55f;
			letters[i] = l;
			pen += adv;
		}
		// the ring: each letter's clear neighbours (corners too), in text space (may stick out by one)
		for (int i = 0; i < letters.Length; i++)
		{
			System.Collections.Generic.List<int> ring = new System.Collections.Generic.List<int>();
			int[] fill = letters[i].fill;
			for (int k = 0; k < fill.Length; k++)
			{
				int fx = fill[k] & 0xFFFF;
				int fy = fill[k] >> 16;
				for (int dy = -1; dy <= 1; dy++)
				{
					for (int dx = -1; dx <= 1; dx++)
					{
						int x = fx + dx;
						int y = fy + dy;
						bool inside = x >= 0 && y >= 0 && x < textW && y < textH;
						if (inside && all[y * textW + x])
						{
							continue;
						}
						if (x < -1 || y < -1)
						{
							continue;
						}
						int p = PackSigned(x, y);
						if (!ring.Contains(p))
						{
							ring.Add(p);
						}
					}
				}
			}
			Letter l = letters[i];
			l.ring = ring.ToArray();
			letters[i] = l;
		}
	}

	// Smooth: the letters at Detail, blurred soft (red) with their outline spread round them (green).
	private void BakeSmooth()
	{
		int d = Detail;
		float[] fill = new float[w * h];
		for (int i = 0; i < letters.Length; i++)
		{
			Mark(fill, letters[i].fill, faceX, faceY);
		}
		float[] ring = (float[])fill.Clone();
		for (int i = 0; i < Mathf.Clamp(outline, 0, 6); i++)
		{
			Spread(ring);
		}
		Blur(fill);
		Blur(ring);
		for (int y = 0; y < h; y++)
		{
			for (int x = 0; x < w; x++)
			{
				float f = fill[y * w + x];
				float r = Mathf.Max(f, ring[y * w + x]);
				// rows run top-down here, the texture bottom-up
				px[(h - 1 - y) * w + x] = new Color32((byte)(f * 255f), (byte)(r * 255f), (byte)(d * 16), (byte)(r * 255f));
			}
		}
		tex.SetPixels32(px);
		tex.Apply(false);
		painted = true;
	}

	// Sets a letter's cells (font pixels) at Detail into a top-down mask.
	private void Mark(float[] into, int[] cells, int ox, int oy)
	{
		int d = Detail;
		for (int k = 0; k < cells.Length; k++)
		{
			int fx = cells[k] & 0xFFFF;
			int fy = cells[k] >> 16;
			for (int sy = 0; sy < d; sy++)
			{
				for (int sx = 0; sx < d; sx++)
				{
					int x = ox + fx * d + sx;
					int y = oy + fy * d + sy;
					if (x >= 0 && y >= 0 && x < w && y < h)
					{
						into[y * w + x] = 1f;
					}
				}
			}
		}
	}

	// A 3 x 3 box blur (edges soft for the bilinear look).
	private void Blur(float[] v)
	{
		float[] o = new float[v.Length];
		for (int y = 0; y < h; y++)
		{
			for (int x = 0; x < w; x++)
			{
				float sum = 0f;
				int n = 0;
				for (int dy = -1; dy <= 1; dy++)
				{
					int yy = y + dy;
					if (yy < 0 || yy >= h)
					{
						continue;
					}
					for (int dx = -1; dx <= 1; dx++)
					{
						int xx = x + dx;
						if (xx < 0 || xx >= w)
						{
							continue;
						}
						sum += v[yy * w + xx];
						n++;
					}
				}
				o[y * w + x] = n > 0 ? sum / n : 0f;
			}
		}
		System.Array.Copy(o, v, v.Length);
	}

	// Grows a mask by one pixel (round, not square: diagonals count less).
	private void Spread(float[] v)
	{
		float[] o = (float[])v.Clone();
		for (int y = 0; y < h; y++)
		{
			for (int x = 0; x < w; x++)
			{
				float best = v[y * w + x];
				if (x > 0) best = Mathf.Max(best, v[y * w + x - 1]);
				if (x < w - 1) best = Mathf.Max(best, v[y * w + x + 1]);
				if (y > 0) best = Mathf.Max(best, v[(y - 1) * w + x]);
				if (y < h - 1) best = Mathf.Max(best, v[(y + 1) * w + x]);
				if (x > 0 && y > 0) best = Mathf.Max(best, v[(y - 1) * w + x - 1] * 0.7f);
				if (x < w - 1 && y > 0) best = Mathf.Max(best, v[(y - 1) * w + x + 1] * 0.7f);
				if (x > 0 && y < h - 1) best = Mathf.Max(best, v[(y + 1) * w + x - 1] * 0.7f);
				if (x < w - 1 && y < h - 1) best = Mathf.Max(best, v[(y + 1) * w + x + 1] * 0.7f);
				o[y * w + x] = best;
			}
		}
		System.Array.Copy(o, v, v.Length);
	}

	private static int Pack(int x, int y)
	{
		return (x & 0xFFFF) | (y << 16);
	}

	// Pack for a ring cell, which may sit one pixel off the text's top or left: stored one pixel right and
	// down (the plain look's texture has that pixel of room), so it unpacks straight to texture pixels.
	private static int PackSigned(int x, int y)
	{
		return Pack(x + 1, y + 1);
	}

	// Whether any lit cell is within r of (x, y) (round).
	private static bool Near(bool[] on, int w, int h, int x, int y, int r)
	{
		for (int dy = -r; dy <= r; dy++)
		{
			int yy = y + dy;
			if (yy < 0 || yy >= h)
			{
				continue;
			}
			for (int dx = -r; dx <= r; dx++)
			{
				int xx = x + dx;
				if (xx < 0 || xx >= w)
				{
					continue;
				}
				if (dx * dx + dy * dy > r * r + r)
				{
					continue;
				}
				if (on[yy * w + xx])
				{
					return true;
				}
			}
		}
		return false;
	}

	private void PaintChunky(float time)
	{
		for (int i = 0; i < px.Length; i++)
		{
			px[i] = Clear;
		}
		int d = Detail;
		int o = Mathf.Clamp(outline, 0, 6);
		int dep = Mathf.Clamp(depth, 0, 12);
		int bnc = Mathf.Clamp(bounce, 0, 16);
		float shift = time * speed;
		// the glint: a slanted band sweeping left to right, once every glintEvery seconds
		float glintAt = -10f;
		if (glintEvery > 0f)
		{
			float into = Mathf.Repeat(time, glintEvery) / Mathf.Min(0.9f, glintEvery);
			glintAt = into <= 1f ? into : -10f;
		}
		float wide = Mathf.Max(1f, textW * d);
		for (int i = 0; i < letters.Length; i++)
		{
			Letter l = letters[i];
			int lift = 0;
			if (bnc > 0)
			{
				// a hop, then a rest, one letter after another
				float b = Mathf.Sin((time * bounceSpeed * 2f - l.phase * 0.25f) * Mathf.PI);
				lift = Mathf.RoundToInt(Mathf.Max(0f, b) * bnc);
			}
			int ox = faceX;
			int oy = faceY - lift;
			// the outline under everything (the block's too), then the block, then the face
			Outlined(l.fill, ox, oy, o, dep);
			for (int k = dep; k >= 1; k--)
			{
				Stamp(l.fill, ox, oy + k, shift, wide, 0.38f + 0.22f * (1f - (float)k / Mathf.Max(1, dep)), false);
			}
			Stamp(l.fill, ox, oy, shift, wide, 1f, true);
			if (glintAt > -1f)
			{
				Glint(l.fill, ox, oy, glintAt);
			}
		}
	}

	// The thick outline: every pixel within `o` of the letter's face or its block.
	private void Outlined(int[] cells, int ox, int oy, int o, int dep)
	{
		if (o <= 0)
		{
			return;
		}
		int d = Detail;
		for (int k = 0; k < cells.Length; k++)
		{
			int fx = cells[k] & 0xFFFF;
			int fy = cells[k] >> 16;
			int x0 = ox + fx * d - o;
			int y0 = oy + fy * d - o;
			int x1 = ox + fx * d + d - 1 + o;
			int y1 = oy + fy * d + d - 1 + dep + o;
			for (int y = y0; y <= y1; y++)
			{
				for (int x = x0; x <= x1; x++)
				{
					// round the outer corners off
					int cx = x < ox + fx * d ? ox + fx * d - x : (x > ox + fx * d + d - 1 ? x - (ox + fx * d + d - 1) : 0);
					int cy = y < oy + fy * d ? oy + fy * d - y : (y > oy + fy * d + d - 1 + dep ? y - (oy + fy * d + d - 1 + dep) : 0);
					if (cx * cx + cy * cy > o * o + 1)
					{
						continue;
					}
					Put(x, y, cx + cy > o ? Outline[1] : Outline[2]);
				}
			}
		}
	}

	// A letter's cells at Detail, at (ox, oy), in the rainbow (or top-to-bottom fill) times shade; lit: the
	// face, with a shine over its upper part.
	private void Stamp(int[] cells, int ox, int oy, float shift, float wide, float shade, bool lit)
	{
		int d = Detail;
		float tall = Mathf.Max(1f, textH * d - 1);
		for (int k = 0; k < cells.Length; k++)
		{
			int fx = cells[k] & 0xFFFF;
			int fy = cells[k] >> 16;
			for (int sy = 0; sy < d; sy++)
			{
				int ty = fy * d + sy;
				for (int sx = 0; sx < d; sx++)
				{
					int tx = fx * d + sx;
					Color32 c = ColourAt(tx / wide, ty / tall, shift);
					float k2 = shade;
					if (lit)
					{
						// shine on the upper third, a touch of shade at the foot of each letter pixel
						float up = 1f - ty / tall;
						k2 *= 1f + Mathf.Clamp01((up - 0.62f) * 2.4f) * 0.35f;
						if (sy == d - 1 && d > 2)
						{
							k2 *= 0.9f;
						}
					}
					Put(ox + tx, oy + ty, Scale(c, k2));
				}
			}
		}
	}

	// The glint's band (where = 0-1 across the text) whitening the face it crosses.
	private void Glint(int[] cells, int ox, int oy, float where)
	{
		int d = Detail;
		float band = Mathf.Max(2f, d * 1.5f);
		float x0 = where * (textW * d + textH * d) - textH * d;
		for (int k = 0; k < cells.Length; k++)
		{
			int fx = cells[k] & 0xFFFF;
			int fy = cells[k] >> 16;
			for (int sy = 0; sy < d; sy++)
			{
				int ty = fy * d + sy;
				for (int sx = 0; sx < d; sx++)
				{
					int tx = fx * d + sx;
					// slanted: x plus the row (the band leans right)
					float off = Mathf.Abs(tx + ty * 0.6f - x0);
					if (off > band)
					{
						continue;
					}
					float a = 1f - off / band;
					int x = ox + tx;
					int y = oy + ty;
					if (x < 0 || y < 0 || x >= w || y >= h)
					{
						continue;
					}
					int at = (h - 1 - y) * w + x;
					px[at] = Color32.Lerp(px[at], Ink, a * 0.75f);
				}
			}
		}
	}

	private static Color32 Scale(Color32 c, float k)
	{
		return new Color32(
			(byte)Mathf.Clamp(c.r * k, 0f, 255f),
			(byte)Mathf.Clamp(c.g * k, 0f, 255f),
			(byte)Mathf.Clamp(c.b * k, 0f, 255f),
			c.a);
	}

	// Writes a pixel at (x, y) counted down from the texture's top.
	private void Put(int x, int y, Color32 c)
	{
		if (x < 0 || y < 0 || x >= w || y >= h)
		{
			return;
		}
		px[(h - 1 - y) * w + x] = c;
	}

	private static void Kill(Object o)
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
}
