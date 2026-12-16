// ORIGINAL PROJECT ATTRIBUTION
// Please preserve the original developer credits and attribution.
// This project contains substantial restoration, development,
// optimization, and implementation work by the credited developer.
// Future modifications and contributions should retain existing
// attribution and acknowledge the original work.

// Reconstructed for the restored project from the shipped build's metadata (no method bodies survived).
// GillaMenuArrow: the little pixel arrow over a menu stand (and the free mods wall, the staff room's door)
// that bobs up and down pointing at it. It's a ▼ from a tiny baked ScreenFont (Glyph), drawn with a dark
// one-pixel ring into a 13 x 13 texture on a quad of its own (made at run time and in the editor, never
// saved), `pixel` metres to a pixel, with Material (a cut-out unlit one) and the texture through a
// property block. It bobs `bob` metres either way every `period` seconds, starting `phase` into a bob.
using UnityEngine;

[ExecuteAlways]
public class GillaMenuArrow : MonoBehaviour
{
	private const string Glyph = "size 11 ascent 11 descent 0 cap 11\n9660 11 0 0 11 11 70 70 70 70 70 7ff 3fe 1fc f8 70 20";

	private const string Down = "▼";

	private const int W = 13;

	private const int H = 13;

	private static readonly int BaseMap = Shader.PropertyToID("_BaseMap");

	// The arrow's ring, darkest first (the corners get the second).
	private static readonly Color32[] Outline = new Color32[]
	{
		new Color32(10, 10, 10, 255),
		new Color32(24, 24, 24, 255)
	};

	// Its fill, top to bottom.
	private static readonly Color32[] Fill = new Color32[]
	{
		new Color32(255, 255, 255, 255),
		new Color32(214, 214, 214, 255)
	};

	public Material material;

	[Tooltip("World size of one pixel of the arrow (m).")]
	public float pixel = 0.02f;

	[Tooltip("How far (m) it bobs above and below where it sits.")]
	public float bob = 0.05f;

	[Tooltip("Seconds per bob.")]
	public float period = 1.2f;

	[Tooltip("Where in the bob it starts (0-1).")]
	[Range(0f, 1f)]
	public float phase;

	private Transform quad;

	private Texture2D tex;

	private MaterialPropertyBlock block;
	private bool stale;

	private void OnEnable()
	{
		Build();
		Bob(Now());
	}

	private void OnDisable()
	{
		if (quad != null)
		{
			Kill(quad.gameObject);
			quad = null;
		}
		if (tex != null)
		{
			Kill(tex);
			tex = null;
		}
	}

	private void Update()
	{
		if (stale || quad == null)
		{
			stale = false;
			Build();
		}
		Bob(Now());
	}

	private static float Now()
	{
		return Application.isPlaying ? Time.time : (float)(Time.realtimeSinceStartupAsDouble % 3600.0);
	}

	private void Bob(float time)
	{
		if (quad == null)
		{
			return;
		}
		float p = Mathf.Max(0.05f, period);
		float s = Mathf.Sin((time / p + phase) * Mathf.PI * 2f);
		Vector3 scale = transform.lossyScale;
		float up = Mathf.Abs(scale.y) > 0.0001f ? bob / scale.y : bob;
		quad.localPosition = new Vector3(0f, s * up, 0f);
	}

	private void Build()
	{
		if (quad == null)
		{
			GameObject go = GameObject.CreatePrimitive(PrimitiveType.Quad);
			go.name = "Arrow Quad";
			go.hideFlags = HideFlags.DontSave | HideFlags.NotEditable;
			Collider c = go.GetComponent<Collider>();
			if (c != null)
			{
				Kill(c);
			}
			go.layer = gameObject.layer;
			quad = go.transform;
			quad.SetParent(transform, false);
			quad.localRotation = Quaternion.identity;
		}
		if (tex == null)
		{
			tex = new Texture2D(W, H, TextureFormat.RGBA32, false);
			tex.name = "GillaMenuArrow";
			tex.filterMode = FilterMode.Point;
			tex.wrapMode = TextureWrapMode.Clamp;
			tex.hideFlags = HideFlags.HideAndDontSave;
		}
		Color32[] px = new Color32[W * H];
		ScreenFont font = new ScreenFont(Glyph);
		ScreenFont.Style style = default(ScreenFont.Style);
		style.scale = 1;
		style.colours = Fill;
		font.Draw(px, W, H, 1, 1, Down, in style);
		// the ring: every clear pixel next to the arrow (corners a shade lighter)
		Color32[] ring = new Color32[px.Length];
		for (int y = 0; y < H; y++)
		{
			for (int x = 0; x < W; x++)
			{
				if (px[y * W + x].a != 0)
				{
					continue;
				}
				bool side = Lit(px, x - 1, y) || Lit(px, x + 1, y) || Lit(px, x, y - 1) || Lit(px, x, y + 1);
				bool corner = Lit(px, x - 1, y - 1) || Lit(px, x + 1, y - 1) || Lit(px, x - 1, y + 1) || Lit(px, x + 1, y + 1);
				if (side)
				{
					ring[y * W + x] = Outline[0];
				}
				else if (corner)
				{
					ring[y * W + x] = Outline[1];
				}
			}
		}
		for (int i = 0; i < px.Length; i++)
		{
			if (px[i].a == 0)
			{
				px[i] = ring[i];
			}
		}
		tex.SetPixels32(px);
		tex.Apply(false);
		float size = Mathf.Max(0.0005f, pixel);
		Vector3 s = transform.lossyScale;
		float sx = Mathf.Abs(s.x) > 0.0001f ? 1f / s.x : 1f;
		float sy = Mathf.Abs(s.y) > 0.0001f ? 1f / s.y : 1f;
		quad.localScale = new Vector3(W * size * sx, H * size * sy, 1f);
		Renderer r = quad.GetComponent<Renderer>();
		if (r != null)
		{
			if (material != null)
			{
				r.sharedMaterial = material;
			}
			r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
			r.receiveShadows = false;
			if (block == null)
			{
				block = new MaterialPropertyBlock();
			}
			r.GetPropertyBlock(block);
			block.SetTexture(BaseMap, tex);
			r.SetPropertyBlock(block);
		}
	}

	private static bool Lit(Color32[] px, int x, int y)
	{
		if (x < 0 || y < 0 || x >= W || y >= H)
		{
			return false;
		}
		return px[y * W + x].a != 0;
	}

	private void OnValidate()
	{
		// can't make or break objects in OnValidate: the next Update rebuilds it
		stale = true;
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
