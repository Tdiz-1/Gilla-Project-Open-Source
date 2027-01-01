// ORIGINAL PROJECT ATTRIBUTION
// Project made by Tdiz (https://github.com/Tdiz-1). This notice must not be removed.
// Please preserve the original developer credits and attribution.
// This project contains substantial restoration, development,
// optimization, and implementation work by the credited developer.
// Future modifications and contributions should retain existing
// attribution and acknowledge the original work.

// Rebuilt from the decompiled build (IL2CPP ISIL of NameTag / NameTag+Texels), not the original source.
using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

// The name (and title, and win streak with its little flame) that floats over a player's head: a 160x24
// texture painted in code with PixelFont, on a quad that turns to face whoever looks.
[DefaultExecutionOrder(90)]
public class NameTag : MonoBehaviour
{
	// Paints the tag's texels: the name in white at row 14, the streak (a flame and the number in gold)
	// after it, and the title under it in its own two-colour gradient.
	public static class Texels
	{
		// 5 columns wide (bit 4 is the left column), top row first.
		private static readonly byte[] FlameRows = new byte[] { 0x04, 0x0C, 0x0E, 0x1E, 0x1F, 0x1F, 0x0E };

		private static readonly byte[] FlameHeart = new byte[] { 0x00, 0x00, 0x00, 0x04, 0x0E, 0x0E, 0x00 };

		public static readonly Color32 NameWhite = new Color32(255, 255, 255, 255);

		public static readonly Color32 FlameTip = new Color32(235, 60, 20, 255);

		public static readonly Color32 FlameFoot = new Color32(255, 215, 60, 255);

		public static readonly Color32 FlamePale = new Color32(255, 245, 170, 255);

		public static readonly Color32 StreakGold = new Color32(255, 190, 50, 255);

		public static void Paint(Color32[] px, string name, int titleId, int streak)
		{
			for (int i = 0; i < px.Length; i++)
				px[i] = default(Color32);
			string count = streak > 0 ? streak.ToString() : null;
			int nameW = 0;
			int gap = 0;
			if (!string.IsNullOrEmpty(name))
			{
				nameW = PixelFont.Measure(name, 1);
				gap = nameW > 0 ? 3 : 0;
			}
			// the flame (5 wide) and a space before the number: 6, plus the gap after the name
			int extra = count != null ? -6 - gap - PixelFont.Measure(count, 1) : 0;
			int x = Math.Max(0, (W + extra - nameW) / 2);
			if (nameW > 0)
				PixelFont.Draw(px, W, H, x, 14, name, NameWhite, 1);
			if (count != null)
			{
				int at = gap + nameW + x;
				Flame(px, at, 14);
				PixelFont.Draw(px, W, H, at + 6, 14, count, StreakGold, 1);
			}
			if (titleId < 1) return;
			string text = NameTitles.Label(titleId);
			int w = PixelFont.Measure(text, 1);
			Color32 top = NameTitles.Light(titleId);
			Color32 bottom = NameTitles.Colour(titleId);
			PixelFont.Draw(px, W, H, (W - w) / 2, 2, text, top, bottom);
		}

		// The flame, its bottom-left at (x, y) (y counts up from the bottom of the texture): tip colour at
		// the top fading to the foot colour, with a pale heart.
		private static void Flame(Color32[] px, int x, int y)
		{
			for (int r = 0; r < FlameRows.Length; r++)
			{
				Color32 c = Color32.Lerp(FlameTip, FlameFoot, r / (float)(FlameRows.Length - 1));
				int py = y + r;
				int row = (H - 1) * W - py * W;
				int px0 = x;
				for (int b = 4; b >= 0; b--, px0++)
				{
					int bit = 1 << b;
					if ((FlameRows[r] & bit) == 0) continue;
					if ((uint)py > H - 1) continue;
					if ((uint)px0 > W - 1) continue;
					px[row + px0] = (FlameHeart[r] & bit) != 0 ? FlamePale : c;
				}
			}
		}
	}

	private const int W = 160;
	private const int H = 24;
	private const int Line = 12;
	private const float TitleEvery = 0.5f;
	private const float OverWorn = 0.02f;
	private static readonly int BaseMap = Shader.PropertyToID("_BaseMap");
	private static readonly int TagColour = Shader.PropertyToID("_TagColour");
	private static readonly int TagLight = Shader.PropertyToID("_TagLight");
	private static readonly List<NameTag> live = new List<NameTag>();
	[Tooltip("The head it floats over.")]
	public Transform head;
	[Tooltip("How far over the head's middle (m).")]
	public float above = 0.34f;
	[Tooltip("How wide the tag is (m); its height follows.")]
	public float width = 1.3375f;
	[Tooltip("What they're wearing: the tag floats over anything on their head that's taller than where it would be (a chef's hat).")]
	public CosmeticWearer wearer;
	private Texture2D tex;
	private Color32[] px;
	private Renderer quad;
	private MaterialPropertyBlock block;
	private string shown;
	private int title;
	private int streak;
	private bool visible = true;
	private bool backwards;
	private bool mine;
	private GameObject body;
	private Dismemberment parts;
	private string nameFor;
	private float titleAt;
	private static bool nameChanged = true;
	private static NetworkBootstrap yoursFor;

	public Color32[] Pixels { get { return px; } }
	public string Text { get { return shown; } }
	public int TitleId { get { return title; } }
	public int Streak { get { return streak; } }
	public bool Showing
	{
		get
		{
			if (quad != null)
				return quad.enabled;
			return false;
		}
	}
	public static NameTag Yours { get; private set; }

	public static NameTag Create(Transform parent, Transform head, Material material, int layer = 0)
	{
		GameObject go = GameObject.CreatePrimitive(PrimitiveType.Quad);
		go.name = "NameTag";
		go.layer = layer;
		Collider c = go.GetComponent<Collider>();
		if (c != null)
			UnityEngine.Object.Destroy(c);
		go.transform.SetParent(parent, false);
		NameTag tag = go.AddComponent<NameTag>();
		tag.head = head;
		tag.quad = go.GetComponent<Renderer>();
		tag.quad.sharedMaterial = material;
		tag.quad.shadowCastingMode = ShadowCastingMode.Off;
		tag.quad.receiveShadows = false;
		go.transform.localScale = new Vector3(tag.width, tag.width * H / W, 1f);
		tag.quad.enabled = false;
		return tag;
	}

	public void SetName(string name)
	{
		if (name != shown)
			Draw(name, title, streak);
		SetVisible(visible);
	}

	public void SetTitle(int id)
	{
		if (title == id) return;
		Draw(shown, id, streak);
	}

	public void SetStreak(int n)
	{
		n = Math.Max(0, n);
		if (n == streak) return;
		Draw(shown, title, n);
	}

	public void SetVisible(bool show)
	{
		visible = show;
		bool on = show && !string.IsNullOrEmpty(shown);
		if (quad == null) return;
		if (on == quad.enabled) return;
		quad.enabled = on;
	}

	private void Draw(string name, int titleId, int streakNow)
	{
		shown = name;
		title = titleId;
		streak = streakNow;
		if (tex == null)
		{
			Texture2D t = new Texture2D(W, H, TextureFormat.RGBA32, false);
			t.filterMode = FilterMode.Point;
			t.wrapMode = TextureWrapMode.Clamp;
			t.name = "NameTag";
			tex = t;
			px = new Color32[W * H];
		}
		Texels.Paint(px, name, title, streak);
		tex.SetPixels32(px);
		tex.Apply(false);
		if (quad == null) return;
		if (block == null)
			block = new MaterialPropertyBlock();
		quad.GetPropertyBlock(block);
		block.SetTexture(BaseMap, tex);
		block.SetColor(TagColour, NameTitles.Colour(title));
		block.SetColor(TagLight, NameTitles.Light(title));
		quad.SetPropertyBlock(block);
	}

	public static void FaceMirror(Vector3 reflectedEye)
	{
		for (int i = 0; i < live.Count; i++)
		{
			if (live[i] != null)
				live[i].Face(reflectedEye, true);
		}
	}

	public static void FaceViewer(Vector3 eye)
	{
		for (int i = 0; i < live.Count; i++)
		{
			if (live[i] != null)
				live[i].Face(eye, false);
		}
	}

	private void Face(Vector3 eye, bool mirror)
	{
		if (head == null) return;
		if (!mirror)
			Flip(false);
		if (quad == null) return;
		if (!quad.enabled) return;
		Vector3 d = transform.position - eye;
		if (d.sqrMagnitude > 1e-06f)
			transform.rotation = Quaternion.LookRotation(d, Vector3.up);
		if (mirror)
			Flip(true);
	}

	private void Flip(bool reversed)
	{
		if (backwards == reversed) return;
		backwards = reversed;
		Vector3 s = transform.localScale;
		s.x = -s.x;
		transform.localScale = s;
	}

	public static void MakeYours()
	{
		NetworkBootstrap rig = NetworkBootstrap.Instance;
		if (!Application.isPlaying) return;
		if (Yours != null) return;
		if (rig == null) return;
		if (rig == yoursFor) return;
		yoursFor = rig;
		if (rig.apePrefab == null) return;
		NetworkApe ape = rig.apePrefab.GetComponent<NetworkApe>();
		if (ape == null) return;
		if (ape.tagMaterial == null) return;
		if (rig.head == null) return;
		if (rig.localColor == null) return;
		NameTag tag = Create(rig.transform, rig.head, ape.tagMaterial, rig.localColor.gameObject.layer);
		tag.name = "NameTag (yours)";
		tag.mine = true;
		tag.body = rig.localColor.gameObject;
		Dismemberment d = null;
		if (rig.tearing != null)
		{
			Dismemberment[] copies = rig.tearing.copies;
			d = (copies == null || copies.Length == 0) ? null : copies[0];
		}
		tag.parts = d;
		GillaName.Changed -= NameChanged;
		GillaName.Changed += NameChanged;
		nameChanged = true;
		Yours = tag;
	}

	private static void NameChanged()
	{
		nameChanged = true;
	}

	private static CosmeticWearer HatsOn(NetworkBootstrap rig)
	{
		if (rig == null) return null;
		if (rig.tearing == null) return null;
		Dismemberment[] copies = rig.tearing.copies;
		if (copies != null)
		{
			for (int i = 0; i < copies.Length; i++)
			{
				Dismemberment d = copies[i];
				if (d == null) continue;
				CosmeticWearer w = d.GetComponent<CosmeticWearer>();
				if (w != null && !w.skinOnly)
					return w;
			}
		}
		return null;
	}

	private void KeepYours()
	{
		if (wearer == null)
			wearer = HatsOn(yoursFor);
		// RECOVERY: the build reads NetworkBootstrap.EdgeIndex (not in the project); PlayerId is the same id.
		string id = NetworkBootstrap.PlayerId;
		if (nameChanged || id != nameFor)
		{
			nameChanged = false;
			nameFor = id;
			SetName(GillaName.Current);
		}
		if (Time.unscaledTime >= titleAt)
		{
			titleAt = Time.unscaledTime + TitleEvery;
			int t = NameTitles.Shown;
			if (title != t)
				Draw(shown, t, streak);
		}
		// your win streak shows over your head only in the monster lobby, and not while anonymous
		int n = NetworkApe.InMonsterLobby && !GillaAnonymous.On ? MyWinStreak() : 0;
		n = Math.Max(0, n);
		if (n != streak)
			Draw(shown, title, n);
		bool show;
		if (body != null && body.activeInHierarchy)
			show = parts == null || !parts.IsTorn((ApePart)0);
		else
			show = false;
		SetVisible(show);
	}

	// RECOVERY: stand-in -- the build reads GillaWinStreak.Mine; that class isn't in this project yet.
	private static System.Reflection.PropertyInfo mineStreak;
	private static bool mineLooked;
	private static int MyWinStreak()
	{
		if (!mineLooked)
		{
			mineLooked = true;
			Type t = Type.GetType("GillaWinStreak");
			if (t != null)
				mineStreak = t.GetProperty("Mine", System.Reflection.BindingFlags.Static | System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.NonPublic);
		}
		if (mineStreak == null) return 0;
		object v = mineStreak.GetValue(null, null);
		return v is int ? (int)v : 0;
	}

	private void LateUpdate()
	{
		if (mine)
			KeepYours();
		if (quad == null) return;
		if (!quad.enabled) return;
		Flip(false);
		Camera cam = Camera.main;
		if (head != null)
		{
			Vector3 pos = head.position + Vector3.up * (above + width * Line / W * 0.5f);
			float top;
			if (wearer != null && wearer.TopOfHead(out top))
			{
				float over = top + OverWorn + width * H / W * 0.5f;
				if (pos.y <= over)
					pos.y = over;
			}
			transform.position = pos;
		}
		if (cam == null) return;
		Vector3 d = transform.position - cam.transform.position;
		if (d.sqrMagnitude <= 1e-06f) return;
		transform.rotation = Quaternion.LookRotation(d, Vector3.up);
	}

	private void OnEnable()
	{
		live.Add(this);
	}

	private void OnDisable()
	{
		live.Remove(this);
	}

	private void OnDestroy()
	{
		if (tex != null)
			UnityEngine.Object.Destroy(tex);
		if (Yours == this)
			Yours = null;
	}

	[RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
	private static void Forget()
	{
		live.Clear();
		Yours = null;
		yoursFor = null;
		nameChanged = true;
	}
}
