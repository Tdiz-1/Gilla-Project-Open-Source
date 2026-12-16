// ORIGINAL PROJECT ATTRIBUTION
// Please preserve the original developer credits and attribution.
// This project contains substantial restoration, development,
// optimization, and implementation work by the credited developer.
// Future modifications and contributions should retain existing
// attribution and acknowledge the original work.

// Reconstructed from the IL2CPP build (decompiled, not the original source).
using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

[DefaultExecutionOrder(90)]
public class NameTag : MonoBehaviour
{
	private const int W = 128;
	private const int H = 24;
	private const int Line = 12;
	private const float TitleEvery = 0.5f;
	private static readonly int BaseMap = Shader.PropertyToID("_BaseMap");
	private static readonly int TagColour = Shader.PropertyToID("_TagColour");
	private static readonly int TagLight = Shader.PropertyToID("_TagLight");
	private static readonly List<NameTag> live = new List<NameTag>();
	[Tooltip("The head it floats over.")]
	public Transform head;
	[Tooltip("How far over the head's middle (m).")]
	public float above = 0.34f;
	[Tooltip("How wide the tag is (m); its height follows.")]
	public float width = 1.07f;
	[Tooltip("What they're wearing: the tag floats over anything on their head that's taller than where it would be (a chef's hat).")]
	public CosmeticWearer wearer;
	private const float OverWorn = 0.02f;
	private Texture2D tex;
	private Color32[] px;
	private Renderer quad;
	private MaterialPropertyBlock block;
	private string shown;
	private int title;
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
		UnityEngine.Object.Destroy(go.GetComponent<Collider>());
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
			Draw(name, title);
		SetVisible(visible);
	}

	public void SetTitle(int id)
	{
		if (title == id) return;
		Draw(shown, id);
	}

	public void SetVisible(bool show)
	{
		visible = show;
		bool on = show && (!string.IsNullOrEmpty(shown) || title > 0);
		if (quad == null) return;
		if (on == quad.enabled) return;
		quad.enabled = on;
	}

	private void Draw(string name, int titleId)
	{
		shown = name;
		title = titleId;
		if (tex == null)
		{
			Texture2D t = new Texture2D(W, H, TextureFormat.RGBA32, false);
			t.filterMode = FilterMode.Point;
			t.wrapMode = TextureWrapMode.Clamp;
			t.name = "NameTag";
			tex = t;
			px = new Color32[W * H];
		}
		for (int i = 0; i < px.Length; i++)
			px[i] = new Color32(0, 0, 0, 0);
		if (!string.IsNullOrEmpty(name))
			Edged(name, 14, new Color32(255, 255, 255, 255), false);
		if (title > 0)
		{
			string text = NameTitles.Label(title);
			int w = PixelFont.Measure(text, 1);
			Color32 light = NameTitles.Light(title);
			Color32 bottom = NameTitles.Colour(title);
			PixelFont.Draw(px, W, H, (W - w) / 2, 2, text, light, bottom);
		}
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

	private void Edged(string s, int y, Color32 colour, bool edged = true)
	{
		int w = PixelFont.Measure(s, 1);
		int x = (W - w) / 2;
		if (edged)
		{
			for (int dx = -1; dx < 2; dx++)
			{
				for (int dy = -1; dy < 2; dy++)
				{
					if (dy != 0 || dx != 0)
						PixelFont.Draw(px, W, H, x + dx, y + dy, s, new Color32(10, 10, 14, 255), 1);
				}
			}
		}
		PixelFont.Draw(px, W, H, x, y, s, colour, 1);
	}

	public static void FaceMirror(Vector3 reflectedEye)
	{
		for (int i = 0; i < live.Count; i++)
		{
			if (live[i] != null)
				live[i].Face(reflectedEye, true);
		}
	}

	// Square to the player's own view: everyone's but yours (yours is only ever seen in a mirror or another
	// camera: it keeps facing the nearest of those, FaceOthers).
	public static void FaceViewer(Vector3 eye)
	{
		for (int i = 0; i < live.Count; i++)
		{
			if (live[i] != null && !live[i].mine)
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
		NetworkApe ape = null;
		if (rig.apePrefab != null)
			ape = rig.apePrefab.GetComponent<NetworkApe>();
		if (ape == null) return;
		Material tagMaterial = ApeTagMaterial(ape) /* ? */;
		if (tagMaterial == null) return;
		if (rig.head == null) return;
		if (rig.localColor == null) return;
		Transform parent = rig.transform;
		NameTag tag = Create(parent, rig.head, tagMaterial /* ? */, rig.localColor.gameObject.layer);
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

	// ? NetworkApe has no 'nameTagMaterial' member in this build; look up the name-tag Material field by reflection.
	private static Material ApeTagMaterial(NetworkApe ape)
	{
		if (ape == null) return null;
		var flags = System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.NonPublic;
		foreach (var f in ape.GetType().GetFields(flags))
		{
			if (f.FieldType == typeof(Material) && f.Name.IndexOf("tag", StringComparison.OrdinalIgnoreCase) >= 0)
				return f.GetValue(ape) as Material;
		}
		return null;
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
				CosmeticWearer w = null;
				if (d != null)
					w = d.GetComponent<CosmeticWearer>();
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
		string id = NetworkBootstrap.PlayerId;
		if (nameChanged || (object)id != (object)nameFor)
		{
			nameChanged = false;
			nameFor = id;
			SetName(GillaName.Current);
		}
		if (titleAt <= Time.unscaledTime)
		{
			titleAt = Time.unscaledTime + TitleEvery;
			int t = NameTitles.Shown;
			if (title != t)
				Draw(shown, t);
		}
		bool show;
		if (body != null && body.activeInHierarchy)
		{
			if (parts == null)
				show = true;
			else
				show = !parts.IsTorn(ApePart.Head) /* ? */;
		}
		else
		{
			show = false;
		}
		SetVisible(show);
	}

	private void LateUpdate()
	{
		float top = 0f;
		if (mine)
			KeepYours();
		if (quad == null) return;
		if (!quad.enabled) return;
		Flip(false);
		Camera cam = Camera.main;
		if (head != null)
		{
			Vector3 p = head.position;
			float up = above + width * Line / W * 0.5f;
			Vector3 pos = p + Vector3.up * up;
			if (wearer != null)
			{
				if (wearer.TopOfHead(out top))
				{
					float over = top + OverWorn + width * H / W * 0.5f;
					if (pos.y <= over)
						pos.y = over;
				}
			}
			transform.position = pos;
		}
		if (mine)
		{
			FaceOthers();
			return;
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

	// Every camera that draws to the screen (your eyes in VR, the desktop view) gets every name and title
	// turned square to it just before it draws them (the user: "the name plate and the name tags like dev
	// and mod ... should always rotate to face the camera"). Mirrors and other cameras drawing into a
	// texture are left to themselves (MirrorSurface faces them at its reflected eye).
	private static bool hooked;

	[RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
	private static void Hook()
	{
		if (hooked) return;
		hooked = true;
		RenderPipelineManager.beginCameraRendering += BeforeCamera;
	}

	private static void BeforeCamera(ScriptableRenderContext context, Camera cam)
	{
		if (cam == null) return;
		// the editor's Scene view too: every tag (yours as well) square to it while it draws, so you can see
		// them there (the game's own cameras turn them back before they draw)
		if (cam.cameraType == CameraType.SceneView)
		{
			for (int i = 0; i < live.Count; i++) if (live[i] != null) live[i].Face(cam.transform.position, false);
			return;
		}
		if (cam.cameraType != CameraType.Game) return;
		if (IsMirrorCamera(cam)) return;   // MirrorSurface faces them at its reflected eye (FaceMirror)
		Vector3 eye = cam.transform.position;
		bool ownView = cam.targetTexture == null;
		for (int i = 0; i < live.Count; i++)
		{
			NameTag t = live[i];
			if (t == null || (t.mine && ownView)) continue;
			t.Face(eye, false);
		}
	}

	private static bool IsMirrorCamera(Camera cam)
	{
		Transform p = cam.transform.parent;
		return p != null && p.GetComponent<MirrorSurface>() != null;
	}

	// Yours: upright, toward the nearest camera that can show it (a mirror's glass, a LIV or spectator
	// camera); with none about, facing the way you look, so it reads from in front of you.
	private static MirrorSurface[] mirrors = new MirrorSurface[0];
	private static float mirrorsAt = -10f;

	private void FaceOthers()
	{
		if (head == null) return;
		if (Time.unscaledTime - mirrorsAt > 2f)
		{
			mirrorsAt = Time.unscaledTime;
			mirrors = UnityEngine.Object.FindObjectsByType<MirrorSurface>(FindObjectsSortMode.None);
		}
		Vector3 at = transform.position;
		Camera main = Camera.main;
		float best = 30f * 30f;
		Vector3 target = Vector3.zero;
		bool found = false;
		foreach (MirrorSurface m in mirrors)
		{
			if (m == null || !m.isActiveAndEnabled) continue;
			float d = (m.transform.position - at).sqrMagnitude;
			if (d < best) { best = d; target = m.transform.position; found = true; }
		}
		foreach (Camera c in Camera.allCameras)
		{
			if (c == null || c == main || c.cameraType != CameraType.Game || IsMirrorCamera(c)) continue;
			if (c.transform.IsChildOf(head.root) && c.targetTexture == null) continue;   // your own eyes
			float d = (c.transform.position - at).sqrMagnitude;
			if (d < best) { best = d; target = c.transform.position; found = true; }
		}
		Vector3 away = found ? at - target : -head.forward;
		away.y = 0f;
		if (away.sqrMagnitude < 1e-6f) away = -head.forward;
		away.y = 0f;
		if (away.sqrMagnitude > 1e-6f)
			transform.rotation = Quaternion.LookRotation(away.normalized, Vector3.up);
	}

	[RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
	private static void Forget()
	{
		RenderPipelineManager.beginCameraRendering -= BeforeCamera;
		hooked = false;
		live.Clear();
		Yours = null;
		yoursFor = null;
		nameChanged = true;
	}
}
