// ORIGINAL PROJECT ATTRIBUTION
// Project made by Tdiz (https://github.com/Tdiz-1). This notice must not be removed.
// Please preserve the original developer credits and attribution.
// This project contains substantial restoration, development,
// optimization, and implementation work by the credited developer.
// Future modifications and contributions should retain existing
// attribution and acknowledge the original work.

// Rebuilt from the decompiled build (IL2CPP ISIL / ARM64 of GillaTablet), not the original source.
// The tablet (a GillaItem from the shop): its screen's a map of the floor round it, drawn as it's scanned.
// The map is a 64x64 texture of cells (Cell Size) that wraps, anchored to the world, so walking about only
// rescans the cells that come into range. Each cell is three rays: one down from Above over your floor
// (Above + Below long), and two sideways at Wall Height (right and forward, a cell long) that find walls.
// The texel's red is how light the floor is, its alpha how high it is, green and blue the walls. Up on the
// screen turns smoothly to the way the tablet points; dots show the others and the monsters. The screen
// wakes while your head's within Wake Within of it.
// Its material's shader takes _MapTex, _Cells, _CellSize, _Range, _Aspect, _Power, _Centre, _Up, _Dots, _DotCount.
using System.Collections.Generic;
using Fusion;
using Unity.Collections;
using Unity.Jobs;
using UnityEngine;
using Allocator = Unity.Collections.Allocator;

[RequireComponent(typeof(GillaItem))]
public class GillaTablet : MonoBehaviour
{
	public GillaItem item;
	[Tooltip("The tablet's body, and which of its materials is its screen's.")]
	public Renderer model;
	public int screenSlot;
	[Tooltip("The middle of its screen (its up is the screen's up).")]
	public Transform screenMid;
	[Tooltip("What its screen's drawn with: the map's shader (a copy is made).")]
	public Material mapMaterial;
	[Tooltip("A cell of the map (m).")]
	public float cellSize = 0.5f;
	[Tooltip("How far the map reaches from the tablet (m).")]
	public float range = 12f;
	[Tooltip("The screen's width over its height.")]
	public float aspect = 0.75f;
	[Tooltip("It wakes while your head's this near it (m).")]
	public float wakeWithin = 2.5f;
	[Tooltip("Scans down from this far over your floor, to this far under it (m).")]
	public float above = 1.6f;
	public float below = 6f;
	[Tooltip("Walls are looked for this high over your floor (m).")]
	public float wallHeight = 0.9f;
	[Tooltip("Seconds before a cell's scanned again.")]
	public float refreshAfter = 5f;
	[Tooltip("A dot more than this above or below your floor (m) is drawn as on another floor.")]
	public float otherFloor = 2.6f;

	private const int Cells = 64;           // the map texture's side, wrapping
	private const int Half = 32;
	private const int BatchMost = 768;      // cells a batch (three rays each)
	private const int RaysEach = 3;
	private static readonly int MapId = Shader.PropertyToID("_MapTex");
	private static readonly int CellsId = Shader.PropertyToID("_Cells");
	private static readonly int CellId = Shader.PropertyToID("_CellSize");
	private static readonly int RangeId = Shader.PropertyToID("_Range");
	private static readonly int AspectId = Shader.PropertyToID("_Aspect");
	private static readonly int PowerId = Shader.PropertyToID("_Power");
	private static readonly int CentreId = Shader.PropertyToID("_Centre");
	private static readonly int UpId = Shader.PropertyToID("_Up");
	private static readonly int DotsId = Shader.PropertyToID("_Dots");
	private static readonly int DotCountId = Shader.PropertyToID("_DotCount");

	private Material screen;
	private Texture2D map;
	private readonly Color32[] pixels = new Color32[Cells * Cells];
	private readonly Vector2Int[] cellOf = new Vector2Int[Cells * Cells];
	private readonly float[] seenAt = new float[Cells * Cells];
	private readonly float[] floorWas = new float[Cells * Cells];
	private readonly bool[] filled = new bool[Cells * Cells];
	private NativeArray<RaycastCommand> commands;
	private NativeArray<RaycastHit> hits;
	private JobHandle job;
	private bool running;
	private bool dirty;
	private readonly int[] batchTexel = new int[BatchMost];
	private readonly Vector2Int[] batchCell = new Vector2Int[BatchMost];
	private int batchCount;
	private float batchFloor;
	private float floorY;
	private float lastUpload;
	private float power;
	private bool hasFloor;
	private Vector2 up = Vector2.up;
	private readonly Vector4[] dots = new Vector4[24];
	private int mask;
	private static readonly List<MonsterBrain> monsters = new List<MonsterBrain>();
	private static float monstersFoundAt = -10f;

	private void Awake()
	{
		if (item == null)
			item = GetComponent<GillaItem>();
		// the rays see the world, not players, hands, buttons or what only mirrors draw
		string[] skip = new string[] { "PlayerRig", "FirstPerson", "MirrorOnly", "Buttons", "Apes" };
		int skipped = 0;
		for (int i = 0; i < skip.Length; i++)
		{
			int layer = LayerMask.NameToLayer(skip[i]);
			if (layer >= 0)
				skipped |= 1 << layer;
		}
		mask = ~skipped & ~(1 << 2);   // and never Ignore Raycast
		map = new Texture2D(Cells, Cells, TextureFormat.RGBA32, false, true);
		map.name = "TabletMap";
		map.filterMode = FilterMode.Point;
		map.wrapMode = TextureWrapMode.Repeat;
		map.SetPixels32(pixels);
		map.Apply(false);
		if (model != null && mapMaterial != null)
		{
			screen = new Material(mapMaterial);
			screen.name = "TabletMap (yours)";
			Material[] mats = model.sharedMaterials;
			if (screenSlot >= 0 && screenSlot < mats.Length)
			{
				mats[screenSlot] = screen;
				model.sharedMaterials = mats;
			}
			screen.SetTexture(MapId, map);
			screen.SetFloat(CellsId, Cells);
			screen.SetFloat(CellId, cellSize);
			screen.SetFloat(RangeId, range);
			screen.SetFloat(AspectId, aspect);
			screen.SetFloat(PowerId, 0f);
			screen.SetVectorArray(DotsId, dots);
		}
		commands = new NativeArray<RaycastCommand>(BatchMost * RaysEach, Allocator.Persistent, NativeArrayOptions.ClearMemory);
		hits = new NativeArray<RaycastHit>(BatchMost * RaysEach, Allocator.Persistent, NativeArrayOptions.ClearMemory);
	}

	private void OnDestroy()
	{
		if (running)
		{
			job.Complete();
			running = false;
		}
		if (commands.IsCreated) commands.Dispose();
		if (hits.IsCreated) hits.Dispose();
		if (screen != null) Destroy(screen);
		if (map != null) Destroy(map);
	}

	private void Update()
	{
		if (screen == null) return;
		Camera cam = Camera.main;
		bool near = false;
		float want = 0f;
		float rate = 1f;
		if (cam != null)
		{
			near = (cam.transform.position - transform.position).sqrMagnitude < wakeWithin * wakeWithin;
			want = near ? 1f : 0f;
			rate = near ? 4f : 1f;
		}
		power = Mathf.MoveTowards(power, want, Time.deltaTime * rate);
		screen.SetFloat(PowerId, power);
		if (!near) return;
		if (running && job.IsCompleted)
			Take();
		Turn();
		FindFloor();
		Vector3 c = transform.position;
		screen.SetVector(UpId, new Vector4(up.x, up.y, 0f, 0f));
		screen.SetVector(CentreId, new Vector4(c.x, c.z, floorY, 0f));
		if (!running && hasFloor)
			Look();
		if (dirty && Time.unscaledTime - lastUpload > 0.08f)
		{
			dirty = false;
			lastUpload = Time.unscaledTime;
			map.SetPixels32(pixels);
			map.Apply(false);
		}
		Dots();
	}

	// Up on the screen eases round to the way the tablet points (flat): fast for a big turn, at least 900
	// degrees a second.
	private void Turn()
	{
		Transform t = screenMid != null ? screenMid : transform;
		Vector3 u = t.up;
		Vector3 f = t.forward;
		Vector2 flat = new Vector2(u.x - f.x, u.z - f.z);
		if (flat.sqrMagnitude < 0.0025f) return;
		Vector2 to = flat.normalized;
		float angle = Vector2.SignedAngle(up, to);
		float size = Mathf.Abs(angle);
		float step = Mathf.Min(size, Mathf.Max(Time.deltaTime * 900f, size * 0.35f));
		if (angle < 0f) step = -step;
		Vector3 turned = Quaternion.Euler(0f, 0f, step) * new Vector3(up.x, up.y, 0f);
		up = new Vector2(turned.x, turned.y).normalized;
	}

	// Your floor: what's under the tablet.
	private void FindFloor()
	{
		RaycastHit hit;
		if (!Physics.Raycast(transform.position + Vector3.up * 0.2f, Vector3.down, out hit, 3.5f, mask, QueryTriggerInteraction.Ignore))
			return;
		if (!hasFloor || Mathf.Abs(hit.point.y - floorY) > 0.4f)
			floorY = hit.point.y;
		hasFloor = true;
	}

	private static int Wrap(int i)
	{
		int w = i % Cells;
		return w < 0 ? w + Cells : w;
	}

	// Starts the next batch: first the cells in range that are unknown, for somewhere else, or for another
	// floor; then the ones that are old.
	private void Look()
	{
		Vector3 c = transform.position;
		int ox = Mathf.FloorToInt(c.x / cellSize) - Half;
		int oz = Mathf.FloorToInt(c.z / cellSize) - Half;
		float now = Time.time;
		batchCount = 0;
		batchFloor = floorY;
		for (int pass = 0; pass < 2; pass++)
		{
			if (batchCount >= BatchMost) break;
			for (int i = 0; i < Cells * Cells; i++)
			{
				int cx = Wrap((i & (Cells - 1)) - ox) + ox;
				int cz = Wrap((i >> 6) - oz) + oz;
				bool known = filled[i] && cellOf[i] == new Vector2Int(cx, cz) && Mathf.Abs(floorWas[i] - floorY) < 0.75f;
				bool take = pass == 0 ? !known : known && now - seenAt[i] >= refreshAfter;
				if (take)
				{
					batchTexel[batchCount] = i;
					batchCell[batchCount] = new Vector2Int(cx, cz);
					batchCount++;
				}
				if (batchCount >= BatchMost) break;
			}
		}
		if (batchCount == 0) return;
		QueryParameters query = new QueryParameters(mask, false, QueryTriggerInteraction.Ignore, false);
		for (int k = 0; k < batchCount; k++)
		{
			Vector2Int cell = batchCell[k];
			Vector3 mid = new Vector3(cellSize * (cell.x + 0.5f), floorY, cellSize * (cell.y + 0.5f));
			commands[RaysEach * k] = new RaycastCommand(mid + Vector3.up * above, Vector3.down, query, above + below);
			commands[RaysEach * k + 1] = new RaycastCommand(mid + Vector3.up * wallHeight, Vector3.right, query, cellSize);
			commands[RaysEach * k + 2] = new RaycastCommand(mid + Vector3.up * wallHeight, Vector3.forward, query, cellSize);
		}
		int n = batchCount * RaysEach;
		job = RaycastCommand.ScheduleBatch(commands.GetSubArray(0, n), hits.GetSubArray(0, n), 32, 1, default(JobHandle));
		running = true;
	}

	// Reads the batch that's done into the map.
	private void Take()
	{
		job.Complete();
		running = false;
		float now = Time.time;
		for (int k = 0; k < batchCount; k++)
		{
			int texel = batchTexel[k];
			RaycastHit down = hits[RaysEach * k];
			byte light = 0;
			byte height = 0;
			if (down.collider != null)
			{
				float h = down.point.y - batchFloor;
				float shade;
				if (h > 0.35f)
					shade = 0.85f;
				else if (h > -0.35f)
					shade = 0.6f;
				else
					shade = Mathf.Clamp01(h / below + 1f) * 0.35f + 0.1f;
				float depth = Mathf.Clamp01((h + below) / (below + above));
				height = (byte)Mathf.Clamp(Mathf.RoundToInt(depth * 255f), 2, 255);
				light = (byte)(int)(shade * 255f);
			}
			bool wallRight = hits[RaysEach * k + 1].collider != null;
			bool wallAhead = hits[RaysEach * k + 2].collider != null;
			pixels[texel] = new Color32(light, (byte)(wallRight ? 255 : 0), (byte)(wallAhead ? 255 : 0), height);
			cellOf[texel] = batchCell[k];
			seenAt[texel] = now;
			floorWas[texel] = batchFloor;
			filled[texel] = true;
		}
		batchCount = 0;
		dirty = true;
	}

	// The dots: the others (not whoever holds it), the monsters, then the tablet itself in the middle.
	private void Dots()
	{
		int n = 0;
		if (Time.time - monstersFoundAt > 1f)
		{
			monstersFoundAt = Time.time;
			monsters.Clear();
			monsters.AddRange(Object.FindObjectsByType<MonsterBrain>(FindObjectsInactive.Exclude, FindObjectsSortMode.None));
		}
		Vector3 p = transform.position;
		float y = hasFloor ? floorY + 1f : p.y;
		Vector2 f = up;
		Vector2 r = new Vector2(up.y, -up.x);
		PlayerRef holder = item != null && item.Net != null ? item.Net.HeldBy : PlayerRef.None;
		bool mine = GillaHands.Holding(0) == item || GillaHands.Holding(1) == item;

		void Add(Vector3 at, int kind)
		{
			if (n > 22) return;
			float dx = at.x - p.x;
			float dz = at.z - p.z;
			float span = range + range;
			float sx = (dx * r.x + dz * r.y) / (span * aspect) + 0.5f;
			if (sx < 0.03f || sx > 0.97f) return;
			float sy = (dx * f.x + dz * f.y) / span + 0.5f;
			if (sy < 0.03f || sy > 0.97f) return;
			int shown = Mathf.Abs(at.y - y) > otherFloor ? kind + 3 : kind;   // 3 on: another floor
			dots[n++] = new Vector4(sx, sy, shown, 0f);
		}

		foreach (NetworkApe ape in NetworkApe.All)
		{
			if (ape == null) continue;
			if (ape.head == null) continue;
			if (mine)
			{
				if (ape.IsLocal) continue;
			}
			else if (holder != PlayerRef.None && ape.Owner == holder)
			{
				continue;
			}
			bool monster = ape.IsMonster;
			Vector3 at;
			if (monster && ape.MonsterBody != null)
				at = ape.MonsterBody.transform.position + Vector3.up;
			else
				at = ape.head.position - Vector3.up * 0.6f;
			Add(at, monster ? 2 : 1);
		}
		foreach (MonsterBrain m in monsters)
		{
			if (m == null) continue;
			if (!m.isActiveAndEnabled) continue;
			Add(m.transform.position + Vector3.up, 2);
		}
		dots[n++] = new Vector4(0.5f, 0.5f, 0f, 0f);
		screen.SetVectorArray(DotsId, dots);
		screen.SetFloat(DotCountId, n);
	}
}
