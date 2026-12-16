// ORIGINAL PROJECT ATTRIBUTION
// Please preserve the original developer credits and attribution.
// This project contains substantial restoration, development,
// optimization, and implementation work by the credited developer.
// Future modifications and contributions should retain existing
// attribution and acknowledge the original work.

// Reconstructed from the IL2CPP build (decompiled, not the original source), brought up to the shipped
// build: blood on the floors and walls (one dynamic mesh of quads, Gilla/BloodSplat), as splashes,
// drops that fall and land (Drip) and pools that stay under what keeps them (Pool / Resize, a body
// lying there) and spread; splats on things that move (doors) ride along with them; nothing lands in
// water; raycasts are budgeted per frame. What lands on bodies goes to GillaBloodied; what lands on
// your own body is kept for everyone (NetworkApe.SplashedYou: Thrown / Landed, body-local) and thrown
// again on their copy of you (ThrowAgain).
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

public class GillaSplatter : MonoBehaviour
{
    public enum Stuff
    {
        Blood = 0,
        Yolk = 1,
        Snow = 2    // Christmas update: a snowball's hit (GillaSnowballs), white, melts away like egg
    }

    private enum Kind : byte
    {
        Splash,
        Drop,
        Pool
    }

    private const int MostSplats = 48;   // (was 96: the gore budget keeps Quest's count down)
    private const float Stays = 55;
    private const float Thins = 6;
    private const float DropStays = 40f;     // a landed drop is small: it goes sooner
    private const float PoolStays = 90f;     // a pool, once what kept it has gone
    internal const int Solid = -16133;
    public const int Tiles = 4;
    private const int RaysPerFrame = 320;    // all the splatter's raycasts in a frame
    private const float Gravity = 9.81f;
    private const float FallsFor = 3f;       // a drop that hasn't landed by then is gone
    private const float FollowEvery = 0.5f;  // check everything (not just riders) this often
    private static GillaSplatter here;
    private static GillaGoreAssets gore;
    private Mesh mesh;
    private Vector3[] verts;
    private Vector3[] normals;
    private Vector2[] uvs;
    private Color32[] colours;
    private readonly float[] born = new float[96];
    private readonly byte[] lit = new byte[96];
    // What each splat is on (null: nothing that moves or goes), whether it rides it (it moves), the
    // splat's middle and face on it (its space), and where it was when the quad was last placed.
    private readonly Collider[] onCol = new Collider[96];
    private readonly bool[] rides = new bool[96];
    private readonly Vector3[] onLocal = new Vector3[96];
    private readonly Vector3[] onFaces = new Vector3[96];
    private readonly Vector3[] onAt = new Vector3[96];
    private readonly Quaternion[] onTurn = new Quaternion[96];
    private readonly Kind[] kinds = new Kind[96];
    private readonly float[] lasts = new float[96];
    private readonly float[] sizes = new float[96];
    // Drops that have landed on a splat already (they grow it instead of taking a new one).
    private readonly int[] merged = new int[96];
    // Bumped each time a slot is taken, so an old handle (Pool) can't resize what's there now.
    private readonly int[] serials = new int[96];
    // A pool stays as long as this does (a body lying in it), then fades like the rest.
    private readonly Object[] keptBy = new Object[96];
    private readonly List<Falling> falling = new List<Falling>();
    private int next;
    private int showing;
    private float nextFade;
    private float nextFollow;
    private readonly Vector3[] dirs = new Vector3[] { Vector3.up };
    private readonly Color[] heard = new Color[1];
    public static bool OnBodies = true;
    private static int rayed;
    private static int rayedAt = -1;
    private static GillaCaveWater[] caves;
    private static float cavesAt = -100f;
    private static Vector4 lastSplashed;
    private static int lastSplashedFrame = -1;

    private struct Falling
    {
        public Vector3 at;
        public Vector3 v;
        public float size;
        public float since;
    }

    private static GillaGoreAssets Gore
    {
        get
        {
            if (gore != null)
            {
                return gore;
            }
            gore = Resources.Load<GillaGoreAssets>("GillaGore");
            return gore;
        }
    }

    private static bool CanSplat
    {
        get { return Application.isPlaying && Gore != null && Gore.splat != null; }
    }

    public static void Around(Vector3 at, float strength, Dismemberment not)
    {
        if (!CanSplat)
        {
            return;
        }
        Here();
        here.Ground(at, strength);
        if (OnBodies)
        {
            Bodies(at, strength, not);
        }
    }

    public static void Stain(int playerId, Vector3 worldPoint, float radius, GillaSplatter.Stuff stuff)
    {
        NetworkApe local = NetworkApe.Local;
        int localId;
        if (local == null)
        {
            localId = Fusion.PlayerRef.None.PlayerId;
        }
        else
        {
            localId = local.GetComponent<Fusion.NetworkObject>().InputAuthority.PlayerId /* ? */;
        }
        if (localId == playerId)
        {
            NetworkBootstrap boot = NetworkBootstrap.Instance;
            if (boot != null)
            {
                if (boot.tearing != null)
                {
                    Dismemberment[] copies = boot.tearing.copies;
                    if (copies != null && copies.Length != 0)
                    {
                        Stain(copies[0], worldPoint, radius, stuff);
                    }
                }
            }
        }
        else
        {
            foreach (NetworkApe ape in NetworkApe.All)
            {
                if (ape != null && ape != local && ape.GetComponent<Fusion.NetworkObject>().InputAuthority.PlayerId /* ? */ == playerId && ape.GetComponentInChildren<Dismemberment>() /* ? */ != null)
                {
                    Stain(ape.GetComponentInChildren<Dismemberment>() /* ? */, worldPoint, radius, stuff);
                    break;
                }
            }
        }
    }

    public static void Stain(Dismemberment copy, Vector3 worldPoint, float radius, GillaSplatter.Stuff stuff)
    {
        if (radius <= 0f || copy == null || !CanSplat)
        {
            return;
        }
        if (stuff == Stuff.Blood && !OnBodies)
        {
            return;
        }
        Here();
        GillaBloodied.On(copy).Hit(worldPoint, radius, stuff);
        if (stuff == Stuff.Blood && Yours(copy))
        {
            Splashed(Landed(copy.transform, worldPoint, radius));
        }
    }

    // Blood round a part that's just come off (the stump's ring), on that copy.
    public static void Stump(Dismemberment copy, Vector3 at, float radius)
    {
        if (copy == null || radius <= 0f || !OnBodies)
        {
            return;
        }
        Stain(copy, at, Mathf.Clamp(radius, 0.02f, 0.3f), Stuff.Blood);
    }

    // A splash thrown at a body from `from` that strong: body-local, w > 0 (for NetworkApe.SplashedYou).
    public static Vector4 Thrown(Transform body, Vector3 from, float strength)
    {
        Vector3 local = body != null ? body.InverseTransformPoint(from) : from;
        return new Vector4(local.x, local.y, local.z, Mathf.Clamp(strength, 0.01f, 4f));
    }

    // A stain of that radius landed at `at` on a body: body-local, w < 0.
    public static Vector4 Landed(Transform body, Vector3 at, float radius)
    {
        Vector3 local = body != null ? body.InverseTransformPoint(at) : at;
        return new Vector4(local.x, local.y, local.z, -Mathf.Clamp(radius, 0.005f, 0.4f));
    }

    // One of an owner's splashes (Thrown / Landed) put on our copy of them, as it landed on theirs.
    public static void ThrowAgain(Dismemberment copy, Vector4 v)
    {
        if (copy == null || !OnBodies)
        {
            return;
        }
        if (float.IsNaN(v.x) || float.IsNaN(v.y) || float.IsNaN(v.z) || float.IsNaN(v.w)
            || float.IsInfinity(v.x) || float.IsInfinity(v.y) || float.IsInfinity(v.z) || float.IsInfinity(v.w))
        {
            return;
        }
        Vector3 local = new Vector3(v.x, v.y, v.z);
        if (local.sqrMagnitude > 9f)
        {
            return;
        }
        Vector3 at = copy.transform.TransformPoint(local);
        GillaBloodied b = GillaBloodied.On(copy);
        if (b == null)
        {
            return;
        }
        if (v.w > 0f)
        {
            float strength = Mathf.Min(v.w, 4f);
            b.Splash(at, Mathf.Sqrt(strength) * 2.4f, strength);
        }
        else if (v.w < 0f)
        {
            b.Hit(at, Mathf.Min(-v.w, 0.4f), Stuff.Blood);
        }
    }

    public static void CarryOver(Renderer from, Renderer to)
    {
        if (from == null)
        {
            return;
        }
        if (to == null)
        {
            return;
        }
        MaterialPropertyBlock block = new MaterialPropertyBlock() /* ? */;
        int mapId = Shader.PropertyToID("_StainMap") /* ? */;
        to.GetPropertyBlock(block, 0);
        if (block.HasTexture(mapId))
        {
            return;
        }
        from.GetPropertyBlock(block, 0);
        if (!block.HasTexture(mapId))
        {
            return;
        }
        Texture map = block.GetTexture(mapId);
        GillaStains.Sheet sheet = GillaStains.OfMap(map);
        if (sheet == null)
        {
            return;
        }
        to.SetPropertyBlock(block, 0);
        sheet.users = sheet.users + 1;
        GillaStainKept kept = to.gameObject.AddComponent<GillaStainKept>();
        kept.sheet = sheet;
    }

    // A drop of blood falls from there (a stump, a torn piece, a wound): seen falling (Blood.Drip),
    // and where it lands it leaves a drop (or grows the one there).
    public static void Drip(Vector3 from, float size)
    {
        if (!Application.isPlaying || size <= 0f || float.IsNaN(from.x))
        {
            return;
        }
        Blood.Drip(from, size);
        if (!CanSplat)
        {
            return;
        }
        Here();
        if (here.falling.Count >= 64)
        {
            return;
        }
        Falling f;
        f.at = from;
        f.v = Vector3.down * 0.2f;
        f.size = Mathf.Clamp(size, 0.01f, 0.2f);
        f.since = Time.time;
        here.falling.Add(f);
    }

    // A pool under something (a body lying there): kept as long as keptBy is, never bigger than fits
    // there (room: how big it may grow, up to most). The handle resizes it; -1 when none fits.
    public static int Pool(Vector3 at, Vector3 normal, Collider on, float size, float most, Object keptBy, out float room)
    {
        room = 0f;
        if (!CanSplat || size <= 0f || InWater(at))
        {
            return -1;
        }
        if (normal.sqrMagnitude < 1e-6f)
        {
            normal = Vector3.up;
        }
        normal.Normalize();
        Here();
        Vector3 side = Vector3.ProjectOnPlane(Random.onUnitSphere, normal);
        if (side.sqrMagnitude < 1e-4f)
        {
            side = Vector3.ProjectOnPlane(Vector3.forward, normal);
            if (side.sqrMagnitude < 1e-4f) side = Vector3.ProjectOnPlane(Vector3.right, normal);
        }
        side.Normalize();
        Vector3 up = Vector3.Cross(normal, side);
        float fits = Mathf.Max(most, size);
        for (int i = 0; i < 4 && fits >= size * 0.5f; i++)
        {
            if (RaysNow(4) < 4)
            {
                return -1;
            }
            if (Fits(at, normal, side, up, fits))
            {
                room = fits;
                break;
            }
            fits *= 0.65f;
        }
        if (room <= 0f)
        {
            return -1;
        }
        int slot = here.Splat(at, normal, Mathf.Min(size, room), up, on, Random.Range(0, Tiles * Tiles), PoolStays, Kind.Pool, false);
        if (slot < 0)
        {
            return -1;
        }
        here.keptBy[slot] = keptBy;
        here.Push();
        return (here.serials[slot] << 8) | slot;
    }

    // A pool grows (or shrinks) as what made it bleeds on; false when it's gone (the handle's stale).
    public static bool Resize(int handle, float size)
    {
        if (here == null || handle < 0)
        {
            return false;
        }
        int slot = handle & 0xFF;
        if (slot >= MostSplats || here.serials[slot] != (handle >> 8) || here.born[slot] <= 0f)
        {
            return false;
        }
        here.Size(slot, Mathf.Max(size, 0.01f));
        here.Push();
        return true;
    }

    // That pool isn't kept any more: it fades in its own time from now.
    public static void Unkeep(int handle)
    {
        if (here == null || handle < 0)
        {
            return;
        }
        int slot = handle & 0xFF;
        if (slot >= MostSplats || here.serials[slot] != (handle >> 8) || here.born[slot] <= 0f)
        {
            return;
        }
        if (!ReferenceEquals(here.keptBy[slot], null))
        {
            here.keptBy[slot] = null;
            here.born[slot] = Time.time;
            here.lasts[slot] = PoolStays;
        }
    }

    // Under water: a cave's water (GillaCaveWater) or a splash pool (GillaSplashPool).
    private static bool InWater(Vector3 at)
    {
        List<GillaSplashPool> pools = GillaSplashPool.All;
        for (int i = 0; i < pools.Count; i++)
        {
            GillaSplashPool p = pools[i];
            if (p != null && p.In(at, 0f))
            {
                return true;
            }
        }
        if (caves == null || Time.unscaledTime - cavesAt > 10f)
        {
            cavesAt = Time.unscaledTime;
            caves = Object.FindObjectsByType<GillaCaveWater>(FindObjectsInactive.Exclude, FindObjectsSortMode.None);
        }
        for (int c = 0; c < caves.Length; c++)
        {
            // The water's boxes are in its own object's space (the newer build's cave sits under Gilla_NewBase).
            GillaCaveWater cave = caves[c];
            if (cave != null && cave.Holds(at))
            {
                return true;
            }
        }
        return false;
    }

    internal static void Here()
    {
        if (here == null)
        {
            GameObject go = new GameObject("BloodSplats");
            here = go.AddComponent<GillaSplatter>();
        }
    }

    private void Awake()
    {

        verts = new Vector3[384];
        normals = new Vector3[verts.Length];
        uvs = new Vector2[verts.Length];
        colours = new Color32[verts.Length];
        int[] tris = new int[576];
        int v = 0;
        for (int i = 0; i < 576; i += 6)
        {
            tris[i] = v;
            tris[i + 1] = v + 1;
            tris[i + 2] = v + 2;
            tris[i + 3] = v;
            tris[i + 4] = v + 2;
            tris[i + 5] = v + 3;
            v += 4;
        }
        Mesh m = new Mesh();
        m.name = "BloodSplats";
        mesh = m;
        mesh.MarkDynamic();
        mesh.vertices = verts;
        mesh.normals = normals;
        mesh.uv = uvs;
        mesh.colors32 = colours;
        mesh.triangles = tris;
        mesh.bounds = new Bounds(Vector3.zero, Vector3.one * 2000f);
        MeshFilter filter = gameObject.AddComponent<MeshFilter>();
        filter.sharedMesh = mesh;
        MeshRenderer renderer = gameObject.AddComponent<MeshRenderer>();
        renderer.sharedMaterial = Gore != null ? Gore.splat : null;
        renderer.shadowCastingMode = ShadowCastingMode.Off;
        renderer.receiveShadows = false;
        renderer.lightProbeUsage = LightProbeUsage.Off;
        renderer.reflectionProbeUsage = ReflectionProbeUsage.Off;
        renderer.allowOcclusionWhenDynamic = false;
    }

    private void OnDestroy()
    {
        if (mesh != null)
        {
            Object.Destroy(mesh);
        }
        if (here == this)
        {
            here = null;
        }
    }

    private void Update()
    {
        GillaStains.Pump();
        bool changed = false;
        if (falling.Count > 0)
        {
            Land();
        }
        bool all = nextFollow <= Time.time;
        if (all)
        {
            nextFollow = Time.time + FollowEvery;
        }
        if (Follow(all))
        {
            changed = true;
        }
        if (showing != 0 && nextFade <= Time.time)
        {
            showing = 0;
            nextFade = Time.time + 0.25f;
            float now = Time.time;
            for (int i = 0; i < MostSplats; i++)
            {
                if (born[i] <= 0f)
                {
                    continue;
                }
                if (Kept(i))
                {
                    showing++;
                    continue;
                }
                float alpha = 1f - Mathf.Clamp01((now - born[i] - lasts[i]) / Thins);
                if (alpha <= 0f)
                {
                    Drop(i);
                    changed = true;
                    continue;
                }
                showing++;
                if (1f <= alpha)
                {
                    continue;
                }
                byte a = (byte)(int)(alpha * 255f);
                for (int k = 0; k < 4; k++)
                {
                    colours[i * 4 + k].a = a;
                }
                changed = true;
            }
        }
        if (changed)
        {
            Push();
        }
    }

    // Splats on things that move go with them; those on things that have gone (or been turned off)
    // go too. all: every splat on something, not only the riders.
    private bool Follow(bool all)
    {
        bool changed = false;
        for (int i = 0; i < MostSplats; i++)
        {
            if (born[i] <= 0f || (!rides[i] && !all))
            {
                continue;
            }
            Collider col = onCol[i];
            if (ReferenceEquals(col, null))
            {
                continue;
            }
            if (col == null || !col.enabled || !col.gameObject.activeInHierarchy)
            {
                Drop(i);
                changed = true;
                continue;
            }
            if (!rides[i])
            {
                continue;
            }
            Transform t = col.transform;
            Vector3 at = t.position;
            Quaternion turn = t.rotation;
            if ((at - onAt[i]).sqrMagnitude < 1e-8f && Quaternion.Dot(turn, onTurn[i]) > 0.999999f)
            {
                continue;
            }
            Quaternion by = turn * Quaternion.Inverse(onTurn[i]);
            for (int k = 0; k < 4; k++)
            {
                int idx = i * 4 + k;
                verts[idx] = at + by * (verts[idx] - onAt[i]);
                normals[idx] = by * normals[idx];
            }
            onAt[i] = at;
            onTurn[i] = turn;
            changed = true;
        }
        return changed;
    }

    // That splat goes.
    private void Drop(int i)
    {
        born[i] = 0f;
        onCol[i] = null;
        rides[i] = false;
        keptBy[i] = null;
        merged[i] = 0;
        sizes[i] = 0f;
        for (int k = 0; k < 4; k++)
        {
            verts[i * 4 + k] = Vector3.zero;
        }
    }

    // Kept: a pool whose keeper is still there. Once it's gone the pool starts its own time.
    private bool Kept(int i)
    {
        Object by = keptBy[i];
        if (ReferenceEquals(by, null))
        {
            return false;
        }
        if (by != null)
        {
            return true;
        }
        keptBy[i] = null;
        born[i] = Time.time;
        lasts[i] = PoolStays;
        return false;
    }

    // A slot for a new splat: a free one, else the oldest that isn't kept.
    private int Take()
    {
        for (int n = 0; n < MostSplats; n++)
        {
            int i = (next + n) % MostSplats;
            if (born[i] <= 0f)
            {
                next = (i + 1) % MostSplats;
                return i;
            }
        }
        int oldest = -1;
        float when = float.MaxValue;
        for (int i = 0; i < MostSplats; i++)
        {
            if (!ReferenceEquals(keptBy[i], null) && keptBy[i] != null)
            {
                continue;
            }
            if (born[i] < when)
            {
                when = born[i];
                oldest = i;
            }
        }
        if (oldest < 0)
        {
            oldest = next;
            next = (next + 1) % MostSplats;
        }
        Drop(oldest);
        return oldest;
    }

    // The drops in the air fall; where they land (not in water) they leave a drop.
    private void Land()
    {
        float dt = Mathf.Min(Time.deltaTime, 0.05f);
        float now = Time.time;
        bool landed = false;
        for (int i = falling.Count - 1; i >= 0; i--)
        {
            Falling f = falling[i];
            if (now - f.since > FallsFor)
            {
                falling.RemoveAt(i);
                continue;
            }
            Vector3 v = f.v + Vector3.down * (Gravity * dt);
            Vector3 step = v * dt;
            float far = step.magnitude;
            if (far < 1e-5f)
            {
                f.v = v;
                falling[i] = f;
                continue;
            }
            if (RaysNow(1) < 1)
            {
                break;   // next frame
            }
            RaycastHit hit;
            if (Physics.Raycast(f.at, step / far, out hit, far + 0.01f, Solid, QueryTriggerInteraction.Ignore))
            {
                falling.RemoveAt(i);
                if (!InWater(hit.point))
                {
                    float size = f.size * Random.Range(0.8f, 1.3f);
                    if (Grow(hit.point, hit.collider, size) < 0)
                    {
                        Splat(hit.point, hit.normal, size, v, hit.collider, Random.Range(0, Tiles * Tiles), DropStays, Kind.Drop, true);
                    }
                    landed = true;
                }
                continue;
            }
            f.at += step;
            f.v = v;
            falling[i] = f;
        }
        if (landed)
        {
            Push();
        }
    }

    // A drop landing on a drop or pool already there makes that one a little bigger instead.
    private int Grow(Vector3 at, Collider on, float size)
    {
        for (int i = 0; i < MostSplats; i++)
        {
            if (born[i] <= 0f || kinds[i] == Kind.Splash || onCol[i] != on)
            {
                continue;
            }
            Vector3 middle = Middle(i);
            float r = sizes[i] * 0.4f;
            if ((middle - at).sqrMagnitude > r * r)
            {
                continue;
            }
            merged[i]++;
            if (kinds[i] == Kind.Drop && sizes[i] < size * 3f)
            {
                Size(i, sizes[i] + size * 0.25f);
            }
            born[i] = Mathf.Max(born[i], Time.time - 1f);   // freshened
            return i;
        }
        return -1;
    }

    private Vector3 Middle(int i)
    {
        int b = i * 4;
        return (verts[b] + verts[b + 1] + verts[b + 2] + verts[b + 3]) * 0.25f;
    }

    // That splat, another size about its middle (its turn kept).
    private void Size(int i, float size)
    {
        int b = i * 4;
        Vector3 middle = Middle(i);
        Vector3 fwd = verts[b + 1] - verts[b];
        Vector3 right = verts[b + 3] - verts[b];
        float was = Mathf.Max(sizes[i], 1e-4f);
        if (fwd.sqrMagnitude < 1e-10f || right.sqrMagnitude < 1e-10f)
        {
            return;
        }
        fwd = fwd.normalized;
        right = right.normalized;
        float half = size * 0.5f;
        verts[b] = middle - fwd * half - right * half;
        verts[b + 1] = middle + fwd * half - right * half;
        verts[b + 2] = middle + fwd * half + right * half;
        verts[b + 3] = middle - fwd * half + right * half;
        sizes[i] = size;
        if (size > was)
        {
            nextFade = Mathf.Min(nextFade, Time.time + 1f);
        }
    }

    // Which of the atlas's Tiles x Tiles pictures that splat shows.
    private void Tile(int i, int tile)
    {
        tile = ((tile % (Tiles * Tiles)) + Tiles * Tiles) % (Tiles * Tiles);
        float step = 1f / Tiles;
        float u = (tile % Tiles) * step;
        float v = (tile / Tiles) * step;
        int b = i * 4;
        uvs[b] = new Vector2(u, v);
        uvs[b + 1] = new Vector2(u + step, v);
        uvs[b + 2] = new Vector2(u + step, v + step);
        uvs[b + 3] = new Vector2(u, v + step);
    }

    // All four corners of a splat that size there are on something (it doesn't hang over an edge).
    private static bool Fits(Vector3 at, Vector3 normal, Vector3 side, Vector3 up, float size)
    {
        float half = size * 0.5f;
        for (int k = 0; k < 4; k++)
        {
            float u = (k == 0 || k == 3) ? -half : half;
            float v = k > 1 ? half : -half;
            Vector3 origin = at + normal * 0.03f + side * u + up * v;
            if (!Physics.Raycast(origin, -normal, 0.08f, Solid, QueryTriggerInteraction.Ignore))
            {
                return false;
            }
        }
        return true;
    }

    // Something that moves (or may): what's on it goes with it.
    private static bool Moves(Collider col)
    {
        if (col == null)
        {
            return false;
        }
        if (col.attachedRigidbody != null)
        {
            return true;
        }
        Transform t = col.transform;
        return t.GetComponentInParent<GillaDoor>() != null || t.GetComponentInParent<Animator>() != null;
    }

    private void Push()
    {
        mesh.vertices = verts;
        mesh.normals = normals;
        mesh.uv = uvs;
        mesh.colors32 = colours;
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void FreshRays()
    {
        rayed = 0;
        rayedAt = -1;
        caves = null;
        cavesAt = -100f;
        lastSplashedFrame = -1;
    }

    // How many of `want` raycasts may be cast this frame (all of them, or what's left of the budget).
    private static int RaysNow(int want)
    {
        int frame = Time.frameCount;
        if (rayedAt != frame)
        {
            rayedAt = frame;
            rayed = 0;
        }
        int may = Mathf.Clamp(RaysPerFrame - rayed, 0, want);
        rayed += may;
        return may;
    }

    private void Ground(Vector3 at, float strength)
    {
        int count = Mathf.RoundToInt(strength * 10f);
        float s = Mathf.Sqrt(strength);
        Vector3 origin = at + Vector3.up * 0.05f;
        RaycastHit hit;
        int rays = RaysNow(count + 4);
        for (int i = 0; i < rays; i++)
        {
            Vector3 d = Random.onUnitSphere;
            bool down = (i & 3) == 3;
            float lift = down ? 0f : 0.35f;
            d.y = Mathf.Abs(d.y) * (down ? -0.15f : -1.3f) - lift;
            Vector3 dir = d.normalized;
            if (Physics.Raycast(origin, dir, out hit, s * 2.6f, Solid, QueryTriggerInteraction.Ignore))
            {
                if (InWater(hit.point)) continue;
                float w = 1f - hit.distance / (s * 2.6f);
                w = Mathf.Min(w * w, 1f);
                Splat(hit.point, hit.normal, s * (w * 0.5f + 0.12f) * Random.Range(0.75f, 1.25f), dir, hit.collider, Random.Range(0, Tiles * Tiles), Stays, Kind.Splash, true);
            }
        }
        RaycastHit floor;
        if (RaysNow(1) == 1 && Physics.Raycast(origin, Vector3.down, out floor, 4f, Solid, QueryTriggerInteraction.Ignore) && !InWater(floor.point))
        {
            Splat(floor.point, floor.normal, s * 0.75f, Vector3.down, floor.collider, Random.Range(0, Tiles * Tiles), Stays, Kind.Splash, true);
        }
        Push();
    }

    private void Splat(Vector3 at, Vector3 normal, float size, Vector3 came)
    {
        Splat(at, normal, size, came, null, Random.Range(0, Tiles * Tiles), Stays, Kind.Splash, true);
    }

    // A splat: on `on` (it rides it if it moves), that tile, staying that long. fit: it's made
    // smaller (twice) till its corners are all on something, or there's none. Its slot, or -1.
    private int Splat(Vector3 at, Vector3 normal, float size, Vector3 came, Collider on, int tile, float stays, GillaSplatter.Kind kind, bool fit)
    {
        if (normal.sqrMagnitude < 1e-6f)
        {
            normal = Vector3.up;
        }
        normal.Normalize();
        came = Vector3.ProjectOnPlane(came, normal);
        if (came.sqrMagnitude < 0.01f)
        {
            came = Vector3.ProjectOnPlane(Random.onUnitSphere, normal);
            if (came.sqrMagnitude < 1e-6f) came = Vector3.ProjectOnPlane(Vector3.forward, normal);
            if (came.sqrMagnitude < 1e-6f) came = Vector3.ProjectOnPlane(Vector3.right, normal);
        }
        Quaternion rotation = Quaternion.AngleAxis(Random.Range(-25f, 25f), normal);
        Vector3 fwd = rotation * came.normalized;
        Vector3 right = Vector3.Cross(normal, fwd);
        if (fit)
        {
            int attempt = 0;
            while (true)
            {
                if (RaysNow(4) < 4)
                {
                    return -1;
                }
                if (Fits(at, normal, fwd, right, size))
                {
                    break;
                }
                if (attempt == 2)
                {
                    return -1;
                }
                attempt++;
                size *= 0.55f;
            }
        }
        float half = size * 0.5f;
        float neg = -half;
        int slot = Take();
        showing++;
        serials[slot] = (serials[slot] + 1) & 0x7FFFFF;
        born[slot] = Time.time;
        kinds[slot] = kind;
        lasts[slot] = stays;
        sizes[slot] = size;
        merged[slot] = 0;
        keptBy[slot] = null;
        nextFade = Mathf.Min(nextFade, Time.time + 1f);
        // What it's on: it rides along if that moves, goes if that goes.
        onCol[slot] = on;
        rides[slot] = Moves(on);
        if (on != null)
        {
            Transform t = on.transform;
            onLocal[slot] = t.InverseTransformPoint(at);
            onFaces[slot] = t.InverseTransformDirection(normal);
            onAt[slot] = t.position;
            onTurn[slot] = t.rotation;
        }
        float r = 1f;
        float g;
        float b;
        if (LightmapSettings.lightProbes != null)
        {
            SphericalHarmonicsL2 sh;
            LightProbes.GetInterpolatedProbe(at + normal * 0.1f, null, out sh);
            dirs[0] = normal;
            sh.Evaluate(dirs, heard);
            r = heard[0].r;
            g = heard[0].g;
            b = heard[0].b;
        }
        else
        {
            g = 1f;
            b = 1f;
        }
        Color32 tint = new Color(Mathf.Clamp01(r * 0.8f + 0.03f), Mathf.Clamp01(g * 0.8f + 0.03f), Mathf.Clamp01(b * 0.8f + 0.03f), 1f);
        lit[slot] = (byte)Mathf.Clamp(Mathf.RoundToInt((r + g + b) * 85f), 0, 255);
        int baseIndex = slot * 4;
        for (int k = 0; k < 4; k++)
        {
            bool mid = k == 1 || k == 2;
            float u = mid ? half : neg;
            float v = k < 2 ? neg : half;
            int idx = baseIndex + k;
            verts[idx] = at + normal * (kind == Kind.Pool ? 0.003f : 0.004f) + right * v + fwd * u;
            normals[idx] = normal;
            colours[idx] = tint;
        }
        Tile(slot, tile);
        return slot;
    }

    private static void Bodies(Vector3 at, float strength, Dismemberment not)
    {
        NetworkBootstrap boot = NetworkBootstrap.Instance;
        float reach = Mathf.Sqrt(strength) * 2.4f;
        if (boot != null)
        {
            if (boot.tearing != null)
            {
                if (boot.tearing.copies != null)
                {
                    if (!MonsterPlayer.IsMonster)
                    {
                        if (System.Array.IndexOf<Dismemberment>(boot.tearing.copies, not) < 0)
                        {
                            Dismemberment[] copies = boot.tearing.copies;
                            for (int i = 0; i < copies.Length; i++)
                            {
                                Dismemberment copy = copies[i];
                                if (copy != null && copy.isActiveAndEnabled)
                                {
                                    if (Body(copy, at, reach, strength, not))
                                    {
                                        // what lands on you is kept for everyone (late joiners too)
                                        Splashed(Thrown(copy.transform, at, strength));
                                    }
                                    break;
                                }
                            }
                        }
                    }
                }
            }
        }
        foreach (NetworkApe ape in NetworkApe.All)
        {
            if (ape != null && ape != NetworkApe.Local)
            {
                Dismemberment apeCopy = ape.tearing != null ? ape.tearing : ape.GetComponentInChildren<Dismemberment>() /* ? */;
                if (apeCopy != null)
                {
                    Body(apeCopy, at, reach, strength, not);
                }
            }
        }
        foreach (GillaDummy dummy in GillaDummy.All)
        {
            if (dummy != null)
            {
                Dismemberment dummyCopy = dummy.tearing != null ? dummy.tearing : dummy.GetComponentInChildren<Dismemberment>() /* ? */;
                if (dummyCopy != null)
                {
                    Body(dummyCopy, at, reach, strength, not);
                }
            }
        }
    }

    // A splash from `at` over that body, if it's near enough: true when it was splashed.
    private static bool Body(Dismemberment copy, Vector3 at, float reach, float strength, Dismemberment not)
    {
        if (copy == null)
        {
            return false;
        }
        if (copy == not)
        {
            return false;
        }
        if (!copy.isActiveAndEnabled)
        {
            return false;
        }
        Vector3 d = copy.transform.position - at;
        if (reach * reach < d.sqrMagnitude)
        {
            return false;
        }
        GillaBloodied.On(copy).Splash(at, reach, strength);
        return true;
    }

    // One of your own rig's copies.
    private static bool Yours(Dismemberment copy)
    {
        NetworkBootstrap boot = NetworkBootstrap.Instance;
        if (copy == null || boot == null || boot.tearing == null || boot.tearing.copies == null)
        {
            return false;
        }
        return System.Array.IndexOf(boot.tearing.copies, copy) >= 0;
    }

    // Kept for everyone, once (the same splash said twice in a frame is one).
    private static void Splashed(Vector4 v)
    {
        if (lastSplashedFrame == Time.frameCount && lastSplashed == v)
        {
            return;
        }
        lastSplashedFrame = Time.frameCount;
        lastSplashed = v;
        NetworkApe.SplashedYou(v);
    }
}
