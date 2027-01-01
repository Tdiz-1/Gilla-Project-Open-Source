// ORIGINAL PROJECT ATTRIBUTION
// Project made by Tdiz (https://github.com/Tdiz-1). This notice must not be removed.
// Please preserve the original developer credits and attribution.
// This project contains substantial restoration, development,
// optimization, and implementation work by the credited developer.
// Future modifications and contributions should retain existing
// attribution and acknowledge the original work.

// RECOVERED: rebuilt from the decompiled build (IL2CPP / Cpp2IL ISIL). Logic follows the shipped code.
using System;
using System.Collections.Generic;
using System.IO;
using UnityEngine;
using UnityEngine.Rendering;

// The DON'T SPLASH map variants (NORMAL, SKYRISE, DEEP END): switches the variant's shell on and the
// others off, reshapes the pools for it, adds the shells' baked lightmaps and swaps in the variant's
// light probes, keeps only the nearest swim volume running, and turns occlusion culling off for
// cameras that drop under the old floor (the baked occlusion data doesn't know the shells).
public class GillaSplashModes : MonoBehaviour
{
	[Serializable]
	public class Mode
	{
		public string label = "NORMAL";

		public GameObject shell;

		public GameObject[] kinds = new GameObject[0];

		public bool stands = true;

		public bool drops;

		public bool pit;

		public float drop;

		public float depth = 0.65f;

		public float fall;

		public float sway = 1f;

		public float breath;

		public float pace = 1f;

		public GillaCaveWater[] swim = new GillaCaveWater[0];

		public TextAsset light;

		public bool Swims => swim.Length != 0;
	}

	[Serializable]
	public struct Lit
	{
		public MeshRenderer renderer;

		public int map;

		public Vector4 at;
	}

	public Mode[] modes = new Mode[0];

	public GameObject[] normalOnly = new GameObject[0];

	public Texture2D[] lightMaps = new Texture2D[0];

	public Texture2D[] dirMaps = new Texture2D[0];

	public Lit[] lit = new Lit[0];

	private static readonly Mode Plain = new Mode();

	private static GillaSplashModes found;

	private SphericalHarmonicsL2[] normalLight;

	private readonly List<Camera> opened = new List<Camera>();

	public int Now { get; private set; }

	public static Mode Current
	{
		get
		{
			if (found != null && found.modes != null && found.Now < found.modes.Length)
			{
				return found.modes[found.Now];
			}
			return Plain;
		}
	}

	public static GillaSplashModes Find()
	{
		if (found == null)
		{
			found = UnityEngine.Object.FindFirstObjectByType<GillaSplashModes>(FindObjectsInactive.Include);
		}
		return found;
	}

	public bool Has(int mode)
	{
		if (mode < 1 || modes == null || mode >= modes.Length)
		{
			return false;
		}
		Mode m = modes[mode];
		return m.shell != null && m.kinds.Length != 0;
	}

	// Switches to a variant (0 = NORMAL); true if it changed.
	public bool Show(int mode, GillaSplashPool[] pools)
	{
		if (!Has(mode))
		{
			mode = 0;
		}
		int was = Now;
		if (mode == was)
		{
			return false;
		}
		Now = mode;
		for (int i = 0; i < modes.Length; i++)
		{
			Mode m = modes[i];
			for (int w = 0; w < m.swim.Length; w++)
			{
				if (m.swim[w] != null)
				{
					m.swim[w].enabled = false;
				}
			}
			if (i != mode && m.shell != null)
			{
				m.shell.SetActive(false);
			}
		}
		for (int i = 0; i < normalOnly.Length; i++)
		{
			if (normalOnly[i] != null)
			{
				normalOnly[i].SetActive(mode == 0);
			}
		}
		if (mode >= 1)
		{
			LightShells();
			modes[mode].shell.SetActive(true);
			Unculled(modes[mode].shell);
			GameObject[] kinds = modes[mode].kinds;
			for (int i = 0; i < kinds.Length; i++)
			{
				if (kinds[i] != null)
				{
					Unculled(kinds[i]);
				}
			}
		}
		LightProbesFor(mode);
		if (pools != null)
		{
			for (int i = 0; i < pools.Length; i++)
			{
				GillaSplashPool pool = pools[i];
				if (pool == null)
				{
					continue;
				}
				float drop = Current.drop;
				float deep = mode >= 1 ? Current.depth : 0f;
				pool.Shape(drop, deep, mode > 0);
				if (pool.surface != null)
				{
					// A pit has no water surface to show.
					pool.surface.enabled = !Current.pit;
				}
			}
		}
		Physics.SyncTransforms();
		return true;
	}

	private void OnEnable()
	{
		RenderPipelineManager.beginCameraRendering += OpenUp;
	}

	private void OnDisable()
	{
		RenderPipelineManager.beginCameraRendering -= OpenUp;
		if (opened != null)
		{
			foreach (Camera cam in opened)
			{
				if (cam != null)
				{
					cam.useOcclusionCulling = true;
				}
			}
			opened.Clear();
		}
	}

	// The shells weren't in the occlusion bake: never let Unity cull them as hidden.
	public static void Unculled(GameObject go)
	{
		if (go == null)
		{
			return;
		}
		Renderer[] renderers = go.GetComponentsInChildren<Renderer>(true);
		if (renderers == null)
		{
			return;
		}
		for (int i = 0; i < renderers.Length; i++)
		{
			renderers[i].allowOcclusionWhenDynamic = false;
		}
	}

	private static bool UnderOldFloor(Vector3 at)
	{
		GillaSplashPool pool = GillaSplashPool.At(at);
		if (pool == null)
		{
			return false;
		}
		return at.y < pool.Surface + Current.drop + -0.65f;
	}

	private void OpenUp(ScriptableRenderContext context, Camera cam)
	{
		if (Now >= 1 && UnderOldFloor(cam.transform.position))
		{
			if (!cam.useOcclusionCulling)
			{
				return;
			}
			cam.useOcclusionCulling = false;
			opened.Add(cam);
			return;
		}
		if (opened.Count >= 1 && opened.Remove(cam))
		{
			cam.useOcclusionCulling = true;
		}
	}

	// Only the swim volume of the pool the camera is at runs.
	private void Update()
	{
		GillaCaveWater[] swim = Current.swim;
		if (swim.Length == 0)
		{
			return;
		}
		Camera cam = Camera.main;
		GillaSplashPool pool = null;
		if (cam != null)
		{
			pool = GillaSplashPool.Near(cam.transform.position, 12f);
		}
		int which = pool != null ? pool.index : -1;
		for (int i = 0; i < swim.Length; i++)
		{
			if (swim[i] != null && i != which && swim[i].enabled)
			{
				swim[i].enabled = false;
			}
		}
		if (which >= 0 && which < swim.Length && swim[which] != null && !swim[which].enabled)
		{
			swim[which].enabled = true;
		}
	}

	private void OnDestroy()
	{
		if (Now >= 1)
		{
			LightProbesFor(0);
		}
		if (found == this)
		{
			found = null;
		}
	}

	// Appends the shells' lightmaps to the scene's (once) and points the shell renderers at them.
	private void LightShells()
	{
		if (lightMaps == null || lightMaps.Length == 0)
		{
			return;
		}
		List<LightmapData> maps = new List<LightmapData>(LightmapSettings.lightmaps);
		int first = maps.FindIndex(m => m != null && lightMaps != null && m.lightmapColor == lightMaps[0]);
		if (first < 0)
		{
			first = maps.Count;
			for (int i = 0; i < lightMaps.Length; i++)
			{
				LightmapData d = new LightmapData();
				d.lightmapColor = lightMaps[i];
				d.lightmapDir = i < dirMaps.Length ? dirMaps[i] : null;
				maps.Add(d);
			}
			LightmapSettings.lightmaps = maps.ToArray();
		}
		for (int i = 0; i < lit.Length; i++)
		{
			Lit l = lit[i];
			if (l.renderer == null)
			{
				continue;
			}
			l.renderer.lightmapIndex = l.map + first;
			l.renderer.lightmapScaleOffset = l.at;
		}
	}

	// Puts the variant's baked probes over the scene's (mode 0 puts the scene's own back).
	private void LightProbesFor(int mode)
	{
		LightProbes probes = LightmapSettings.lightProbes;
		if (probes == null)
		{
			return;
		}
		if (normalLight == null)
		{
			normalLight = probes.bakedProbes;
		}
		if (normalLight == null || probes.count != normalLight.Length)
		{
			return;
		}
		TextAsset data = mode >= 1 ? modes[mode].light : null;
		if (data == null)
		{
			probes.bakedProbes = normalLight;
			return;
		}
		Read(data, out Vector3[] at, out SphericalHarmonicsL2[] sh);
		SphericalHarmonicsL2[] mixed = normalLight.Clone() as SphericalHarmonicsL2[];
		Dictionary<Vector3Int, int> keys = new Dictionary<Vector3Int, int>(at.Length);
		Bounds near = new Bounds(at.Length != 0 ? at[0] : Vector3.zero, Vector3.zero);
		for (int i = 0; i < at.Length; i++)
		{
			keys[Key(at[i])] = i;
			near.Encapsulate(at[i]);
		}
		near.Expand(1f);
		Vector3[] positions = probes.positions;
		for (int i = 0; i < positions.Length; i++)
		{
			Vector3 p = positions[i];
			if (!near.Contains(p))
			{
				continue;
			}
			int j;
			if (keys.TryGetValue(Key(p), out j))
			{
				if (j < 0)
				{
					continue;
				}
			}
			else
			{
				j = Nearest(at, p);
				if (j < 0)
				{
					continue;
				}
			}
			mixed[i] = sh[j];
		}
		probes.bakedProbes = mixed;
	}

	// Probe positions match to a tenth of a metre.
	private static Vector3Int Key(Vector3 p)
	{
		return Vector3Int.RoundToInt(p * 10f);
	}

	// The closest of at within 6 m of p, or -1.
	private static int Nearest(Vector3[] at, Vector3 p)
	{
		int best = -1;
		float bestSq = 36f;
		for (int i = 0; i < at.Length; i++)
		{
			Vector3 d = at[i] - p;
			float sq = d.x * d.x + d.y * d.y + d.z * d.z;
			if (sq < bestSq)
			{
				bestSq = sq;
				best = i;
			}
		}
		return best;
	}

	// The probe file: an int count, then per probe its position (3 floats) and 27 half-float SH coefficients.
	public static void Read(TextAsset data, out Vector3[] at, out SphericalHarmonicsL2[] sh)
	{
		using (BinaryReader reader = new BinaryReader(new MemoryStream(data.bytes)))
		{
			int count = reader.ReadInt32();
			at = new Vector3[count];
			sh = new SphericalHarmonicsL2[count];
			for (int i = 0; i < count; i++)
			{
				float x = reader.ReadSingle();
				float y = reader.ReadSingle();
				float z = reader.ReadSingle();
				at[i] = new Vector3(x, y, z);
				for (int c = 0; c < 3; c++)
				{
					for (int k = 0; k < 9; k++)
					{
						sh[i][c, k] = Mathf.HalfToFloat(reader.ReadUInt16());
					}
				}
			}
		}
	}
}
