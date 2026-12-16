// ORIGINAL PROJECT ATTRIBUTION
// Please preserve the original developer credits and attribution.
// This project contains substantial restoration, development,
// optimization, and implementation work by the credited developer.
// Future modifications and contributions should retain existing
// attribution and acknowledge the original work.

// Reconstructed for the restored project from the shipped build's metadata (no method bodies survived).
// The tablet (a GillaItem from the shop): its screen's a map of the floor round it, drawn as it's
// scanned. The floor is cut into cells (Cell Size), a few hundred scanned a frame by rays straight down
// (a batch of RaycastCommands run as a job, read the frame after), each cell coloured floor, wall
// (something standing Wall Height over your floor), or another floor (more than Other Floor above or
// below yours), and rescanned every Refresh After seconds. The map texture's world-anchored and wraps
// (Wrap), so walking about only scans the cells that come into range. It turns with the tablet
// (Turn: up on the screen is the way it points) and shows dots: you, the others, the monsters (Dots).
// The screen wakes while it's in your hand or your head's near it (Power).
// Its material's shader (Gilla/TabletMap, Assets/Shader/Gilla_TabletMap.shader) takes _MapTex, _Cells,
// _CellSize, _Range, _Aspect, _Power, _Centre (x, z and the floor's height), _Up, and the dots (_Dots,
// _DotCount: not properties, set here). The newer build's tablet: Gilla_Item_Tablet (GillaSpawnables.tablet),
// sold in the bolt shop.
using System.Collections.Generic;
using GorillaLocomotion;
using Unity.Collections;
using Unity.Jobs;
using UnityEngine;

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
    public float range = 14f;
    [Tooltip("The screen's width over its height.")]
    public float aspect = 1.4f;
    [Tooltip("It wakes while your head's this near it (m), or it's in your hand.")]
    public float wakeWithin = 1.2f;
    [Tooltip("Scans down from this far over your floor, to this far under it (m).")]
    public float above = 2.2f;
    public float below = 3f;
    [Tooltip("Something this high over your floor (m) is a wall.")]
    public float wallHeight = 0.6f;
    [Tooltip("Seconds before a cell's scanned again.")]
    public float refreshAfter = 6f;
    [Tooltip("Floor more than this above or below yours (m) is another floor.")]
    public float otherFloor = 1.6f;

    private const int Cells = 128;              // the map texture's side: Cells x Cells cells, wrapping
    private const int BatchMost = 384;          // rays a frame
    private const int MostDots = 16;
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
    private static readonly Color32 Unknown = new Color32(0, 0, 0, 0);
    private static readonly Color32 FloorColour = new Color32(40, 160, 120, 255);
    private static readonly Color32 WallColour = new Color32(200, 240, 220, 255);
    private static readonly Color32 OtherColour = new Color32(20, 60, 55, 255);
    private static readonly Color32 DropColour = new Color32(6, 14, 14, 255);

    private Material screen;
    private Texture2D map;
    private Color32[] pixels;
    private long[] cellOf;
    private float[] seenAt;
    private float[] floorWas;
    private bool[] filled;
    private NativeArray<RaycastCommand> commands;
    private NativeArray<RaycastHit> hits;
    private JobHandle job;
    private bool running;
    private bool dirty;
    private int[] batchTexel;
    private long[] batchCell;
    private int batchCount;
    private float batchFloor;
    private float floorY;
    private float lastUpload;
    private float power;
    private bool hasFloor;
    private Vector2 up = new Vector2(0f, 1f);
    private readonly Vector4[] dots = new Vector4[MostDots];
    private int mask;
    private readonly List<MonsterBrain> monsters = new List<MonsterBrain>();
    private float monstersFoundAt = -100f;
    private int nextRow;

    private void Awake()
    {
        if (item == null) item = GetComponent<GillaItem>();
        if (model != null && mapMaterial != null)
        {
            screen = new Material(mapMaterial);
            Material[] mats = model.sharedMaterials;
            if (screenSlot >= 0 && screenSlot < mats.Length)
            {
                mats[screenSlot] = screen;
                model.sharedMaterials = mats;
            }
        }
        map = new Texture2D(Cells, Cells, TextureFormat.RGBA32, false);
        map.name = "Gilla Tablet Map";
        map.filterMode = FilterMode.Point;
        map.wrapMode = TextureWrapMode.Repeat;
        pixels = new Color32[Cells * Cells];
        cellOf = new long[Cells * Cells];
        seenAt = new float[Cells * Cells];
        floorWas = new float[Cells * Cells];
        filled = new bool[Cells * Cells];
        for (int i = 0; i < cellOf.Length; i++)
        {
            cellOf[i] = long.MinValue;
            pixels[i] = Unknown;
        }
        map.SetPixels32(pixels);
        map.Apply(false);
        commands = new NativeArray<RaycastCommand>(BatchMost, Allocator.Persistent);
        hits = new NativeArray<RaycastHit>(BatchMost, Allocator.Persistent);
        batchTexel = new int[BatchMost];
        batchCell = new long[BatchMost];
        Player gt = Player.Instance;
        mask = gt != null ? gt.locomotionEnabledLayers.value : Physics.DefaultRaycastLayers;
        if (mask == 0) mask = Physics.DefaultRaycastLayers;
        if (screen != null)
        {
            screen.SetTexture(MapId, map);
            screen.SetFloat(CellsId, Cells);
            screen.SetFloat(CellId, cellSize);
            screen.SetFloat(RangeId, range);
            screen.SetFloat(AspectId, aspect);
            screen.SetFloat(PowerId, 0f);
        }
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
        if (map != null) Destroy(map);
        if (screen != null) Destroy(screen);
    }

    private void Update()
    {
        if (running && job.IsCompleted)
        {
            Take();
        }
        bool held = item != null && item.Hand >= 0 && item.Mine;
        bool near = false;
        Camera cam = Camera.main;
        if (!held && cam != null)
        {
            Vector3 mid = screenMid != null ? screenMid.position : transform.position;
            near = (cam.transform.position - mid).sqrMagnitude <= wakeWithin * wakeWithin;
        }
        power = Mathf.MoveTowards(power, held || near ? 1f : 0f, Time.deltaTime / 0.35f);
        if (screen != null) screen.SetFloat(PowerId, power);
        if (power <= 0f) return;

        FindFloor();
        Turn();
        if (hasFloor && !running)
        {
            Look();
        }
        Dots();
        if (dirty && Time.time - lastUpload >= 0.1f)
        {
            lastUpload = Time.time;
            dirty = false;
            map.SetPixels32(pixels);
            map.Apply(false);
        }
    }

    // Up on the screen is the way the tablet points (flat).
    private void Turn()
    {
        Transform t = screenMid != null ? screenMid : transform;
        Vector3 f = t.up;
        Vector2 flat = new Vector2(f.x, f.z);
        if (flat.sqrMagnitude < 0.01f)
        {
            f = t.forward;
            flat = new Vector2(f.x, f.z);
        }
        if (flat.sqrMagnitude > 1e-6f) up = flat.normalized;
        if (screen != null)
        {
            screen.SetVector(UpId, new Vector4(up.x, up.y, 0f, 0f));
            Vector3 c = transform.position;
            screen.SetVector(CentreId, new Vector4(c.x, c.z, floorY, 0f));
        }
    }

    // Your floor: what's under the one holding it (or under it).
    private void FindFloor()
    {
        Vector3 from = transform.position;
        Player gt = Player.Instance;
        if (item != null && item.Hand >= 0 && gt != null && gt.bodyCollider != null)
        {
            from = gt.bodyCollider.bounds.center;
        }
        RaycastHit hit;
        if (Physics.Raycast(from + Vector3.up * 0.2f, Vector3.down, out hit, 4f, mask, QueryTriggerInteraction.Ignore))
        {
            if (!hasFloor || Mathf.Abs(hit.point.y - floorY) > 0.05f)
            {
                floorY = hit.point.y;
            }
            hasFloor = true;
        }
    }

    private static int Wrap(int i)
    {
        int w = i % Cells;
        return w < 0 ? w + Cells : w;
    }

    private static long Key(int cx, int cz)
    {
        return ((long)cx << 32) ^ (uint)cz;
    }

    // Starts the next batch: the cells in range that are unknown, stale, or were scanned on another floor.
    private void Look()
    {
        float cell = Mathf.Max(cellSize, 0.05f);
        int reach = Mathf.Min(Mathf.CeilToInt(range / cell), Cells / 2 - 1);
        Vector3 c = transform.position;
        int ccx = Mathf.FloorToInt(c.x / cell);
        int ccz = Mathf.FloorToInt(c.z / cell);
        float now = Time.time;
        int n = 0;
        int rows = reach * 2 + 1;
        QueryParameters query = new QueryParameters(mask, false, QueryTriggerInteraction.Ignore, false);
        float distance = above + below;
        for (int r = 0; r < rows && n < BatchMost; r++)
        {
            int dz = (nextRow + r) % rows - reach;
            for (int dx = -reach; dx <= reach && n < BatchMost; dx++)
            {
                if (dx * dx + dz * dz > reach * reach) continue;
                int cx = ccx + dx;
                int cz = ccz + dz;
                int texel = Wrap(cx) + Wrap(cz) * Cells;
                long key = Key(cx, cz);
                bool stale = cellOf[texel] != key || !filled[texel] || now - seenAt[texel] > refreshAfter || Mathf.Abs(floorWas[texel] - floorY) > 0.3f;
                if (!stale) continue;
                Vector3 from = new Vector3((cx + 0.5f) * cell, floorY + above, (cz + 0.5f) * cell);
                commands[n] = new RaycastCommand(from, Vector3.down, query, distance);
                batchTexel[n] = texel;
                batchCell[n] = key;
                n++;
            }
            if (n >= BatchMost)
            {
                nextRow = (nextRow + r) % rows;
            }
        }
        if (n == 0) return;
        batchCount = n;
        batchFloor = floorY;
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
            RaycastHit hit = hits[k];
            Color32 colour;
            if (hit.collider == null)
            {
                colour = DropColour;
            }
            else
            {
                float y = hit.point.y - batchFloor;
                if (y > otherFloor) colour = OtherColour;
                else if (y > wallHeight) colour = WallColour;
                else if (y < -otherFloor) colour = OtherColour;
                else if (y < -wallHeight) colour = DropColour;
                else colour = FloorColour;
            }
            int texel = batchTexel[k];
            pixels[texel] = colour;
            cellOf[texel] = batchCell[k];
            seenAt[texel] = now;
            floorWas[texel] = batchFloor;
            filled[texel] = true;
        }
        batchCount = 0;
        dirty = true;
    }

    // The dots: you, the others, the monsters, in range and near your floor.
    private void Dots()
    {
        if (screen == null) return;
        int n = 0;
        Vector3 p = transform.position;
        float r = range;
        float y = floorY;
        Camera cam = Camera.main;
        if (cam != null) Add(cam.transform.position, 0, ref n, p, r, y);
        foreach (NetworkApe ape in NetworkApe.All)
        {
            if (ape == null || ape == NetworkApe.Local || ape.head == null) continue;
            Add(ape.head.position, ape.IsMonster ? 2 : 1, ref n, p, r, y);
        }
        if (Time.time - monstersFoundAt > 2f)
        {
            monstersFoundAt = Time.time;
            monsters.Clear();
            foreach (MonsterBrain m in MonsterBrain.All)
            {
                if (m != null) monsters.Add(m);
            }
        }
        foreach (MonsterBrain m in monsters)
        {
            if (m == null || !m.isActiveAndEnabled) continue;
            Add(m.Middle, 2, ref n, p, r, y);
        }
        for (int i = n; i < MostDots; i++) dots[i] = Vector4.zero;
        screen.SetVectorArray(DotsId, dots);
        screen.SetInt(DotCountId, n);
    }

    private void Add(Vector3 at, int kind, ref int n, Vector3 p, float r, float y)
    {
        if (n >= MostDots) return;
        Vector2 f = new Vector2(at.x - p.x, at.z - p.z);
        if (f.sqrMagnitude > r * r) return;
        if (Mathf.Abs(at.y - y) > otherFloor + 2f) return;
        dots[n++] = new Vector4(at.x, at.z, kind, 0f);
    }
}
