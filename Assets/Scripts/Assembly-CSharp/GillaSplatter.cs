// ORIGINAL PROJECT ATTRIBUTION
// Project made by Tdiz (https://github.com/Tdiz-1). This notice must not be removed.
// Please preserve the original developer credits and attribution.
// This project contains substantial restoration, development,
// optimization, and implementation work by the credited developer.
// Future modifications and contributions should retain existing
// attribution and acknowledge the original work.

// Rebuilt from the decompiled build (IL2CPP, GillaSplatter).
// Blood on the floors and walls: one dynamic mesh of 160 quads (Gilla/BloodSplat, from GillaGoreAssets),
// as splashes thrown out round a hit (Around / Ground), drops that fall and land a moment later (Drip,
// Fling: worked out when they're made, landed in Land; a drop landing on another grows it), and pools
// under what keeps them (Pool / Resize, a body lying there). Splats on things that move (doors) ride
// with them; nothing lands in water; raycasts are budgeted (RaysNow). What lands on bodies goes to
// GillaBloodied; what lands on your own body is sent to everyone (NetworkApe.SplashedYou: Thrown /
// Landed, body-local) and thrown again on their copy of you (ThrowAgain).
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

public class GillaSplatter : MonoBehaviour
{
    public enum Stuff
    {
        Blood,
        Yolk,
        Snow,
        Water
    }

    private enum Kind : byte
    {
        Splash,
        Drop,
        Pool
    }

    private const int MostSplats = 160;
    internal const int Solid = -16133;      // what blood lands on (and the rays hit)
    private const float Thins = 6f;         // seconds a splat takes to fade, once its time is up
    private static GillaSplatter here;
    private static GillaGoreAssets gore;
    private Mesh mesh;
    private Vector3[] verts;
    private Vector3[] normals;
    private Vector2[] uvs;
    private Color32[] colours;
    private readonly float[] born = new float[MostSplats];
    private readonly byte[] lit = new byte[MostSplats];
    private readonly Collider[] onCol = new Collider[MostSplats];
    private readonly bool[] rides = new bool[MostSplats];
    private readonly Vector3[] onLocal = new Vector3[MostSplats * 4];
    private readonly Vector3[] onFaces = new Vector3[MostSplats];
    private readonly Vector3[] onAt = new Vector3[MostSplats];
    private readonly Quaternion[] onTurn = new Quaternion[MostSplats];
    private readonly Kind[] kinds = new Kind[MostSplats];
    private readonly float[] lasts = new float[MostSplats];
    private readonly float[] sizes = new float[MostSplats];
    private readonly int[] merged = new int[MostSplats];
    private readonly int[] serials = new int[MostSplats];
    private readonly Object[] keptBy = new Object[MostSplats];
    // drops on their way down: when they land, where, the face there, what's there, how big
    private readonly List<(float when, Vector3 at, Vector3 normal, Collider on, float size)> falling = new List<(float when, Vector3 at, Vector3 normal, Collider on, float size)>();
    private int showing;
    private float nextFade;
    private readonly Vector3[] dirs = new Vector3[] { Vector3.up };
    private readonly Color[] heard = new Color[1];
    public static bool OnBodies = true;
    private static float rayed;
    private static float rayedAt;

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

    public static int DropsLanded { get; private set; }

    // A hit's blood thrown out round `at` (floors, walls), and on the bodies near.
    public static void Around(Vector3 at, float strength, Dismemberment not = null)
    {
        if (!Application.isPlaying || Gore == null || Gore.splat == null)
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

    // A stain on that player's body: yours (then everyone hears of it), or our copy of theirs.
    public static void Stain(int playerId, Vector3 worldPoint, float radius, GillaSplatter.Stuff stuff)
    {
        NetworkApe local = NetworkApe.Local;
        int localId = local == null ? Fusion.PlayerRef.None.PlayerId : local.owner;
        if (localId == playerId)
        {
            NetworkBootstrap boot = NetworkBootstrap.Instance;
            if (boot == null || boot.tearing == null)
            {
                return;
            }
            Dismemberment[] copies = boot.tearing.copies;
            if (copies == null || copies.Length == 0)
            {
                return;
            }
            Stain(copies[0], worldPoint, radius, stuff);
            if (stuff != Stuff.Blood || !OnBodies)
            {
                return;
            }
            if (copies[0] != null)
            {
                NetworkApe.SplashedYou(Landed(copies[0].transform, worldPoint, radius));
            }
            return;
        }
        foreach (NetworkApe ape in NetworkApe.All)
        {
            if (ape != null && ape != local && ape.owner == playerId && ape.tearing != null)
            {
                Stain(ape.tearing, worldPoint, radius, stuff);
                break;
            }
        }
    }

    public static void Stain(Dismemberment copy, Vector3 worldPoint, float radius, GillaSplatter.Stuff stuff)
    {
        if (copy == null || radius <= 0f)
        {
            return;
        }
        if (!Application.isPlaying || Gore == null || Gore.splat == null)
        {
            return;
        }
        if (stuff == Stuff.Blood && !OnBodies)
        {
            return;
        }
        Here();
        GillaBloodied.On(copy).Hit(worldPoint, radius, stuff);
    }

    // Blood round a part that's just come off (the stump's ring); on your own body everyone hears of it.
    public static void Stump(Dismemberment copy, Vector3 at, float radius)
    {
        Stain(copy, at, radius, Stuff.Blood);
        if (!OnBodies)
        {
            return;
        }
        NetworkBootstrap boot = NetworkBootstrap.Instance;
        if (boot == null || copy == null || boot.tearing == null || boot.tearing.copies == null)
        {
            return;
        }
        if (System.Array.IndexOf(boot.tearing.copies, copy) < 0)
        {
            return;
        }
        NetworkApe.SplashedYou(Landed(copy.transform, at, radius));
    }

    // A splash thrown at a body from `from` that strong: body-local, w > 0 (for NetworkApe.SplashedYou).
    public static Vector4 Thrown(Transform body, Vector3 from, float strength)
    {
        Vector3 local = body.InverseTransformPoint(from);
        return new Vector4(local.x, local.y, local.z, Mathf.Max(strength, 0.01f));
    }

    // A stain of that radius landed at `at` on a body: body-local, w < 0.
    public static Vector4 Landed(Transform body, Vector3 at, float radius)
    {
        Vector3 local = body.InverseTransformPoint(at);
        return new Vector4(local.x, local.y, local.z, -Mathf.Max(radius, 0.001f));
    }

    // One of an owner's splashes (Thrown / Landed) put on our copy of them, as it landed on theirs.
    public static void ThrowAgain(Dismemberment copy, Vector4 v)
    {
        if (copy == null || !OnBodies)
        {
            return;
        }
        if (!Application.isPlaying || Gore == null || Gore.splat == null)
        {
            return;
        }
        Vector3 at = copy.transform.TransformPoint(new Vector3(v.x, v.y, v.z));
        Here();
        if (v.w > 0f)
        {
            GillaBloodied.On(copy).Splash(at, Mathf.Sqrt(v.w) * 2.4f, v.w);
            return;
        }
        GillaBloodied.On(copy).Hit(at, -v.w, Stuff.Blood);
    }

    public static void CarryOver(Renderer from, Renderer to)
    {
        GillaBloodied.CarryOver(from, to);
    }

    public static void CarryOver(Renderer from, Material fur, GameObject keeper)
    {
        GillaBloodied.CarryOver(from, fur, keeper);
    }

    // A drop of blood falls from there (a stump, a torn piece, a wound): seen falling (Blood.Drip),
    // and where it lands, when it gets there, it leaves a drop (or grows the one there).
    public static void Drip(Vector3 from, float size)
    {
        if (!Application.isPlaying || Gore == null || Gore.splat == null)
        {
            return;
        }
        Blood.Drip(from, Mathf.Clamp(size * 0.13f, 0.01f, 0.017f));
        RaycastHit hit;
        if (!Physics.Raycast(from, Vector3.down, out hit, 6f, Solid, QueryTriggerInteraction.Ignore))
        {
            return;
        }
        if (InWater(hit.point))
        {
            return;
        }
        float fall = from.y - hit.point.y;
        if (fall < 0f)
        {
            fall = 0f;
        }
        Here();
        // it starts down at 0.25 m/s and falls at 1.2 g: the time it takes to get there
        float takes = (Mathf.Sqrt(fall * 23.544f + 0.0625f) - 0.25f) / 11.772f;
        here.falling.Add((Time.time + takes, hit.point, hit.normal, hit.collider, size));
    }

    // A drop thrown out from there that fast: its arc is followed (1.2 g, 0.05 s steps, 1.2 s at most)
    // to where it lands, and it lands there when it would get there.
    public static void Fling(Vector3 from, Vector3 velocity, float size)
    {
        if (!Application.isPlaying || Gore == null || Gore.splat == null)
        {
            return;
        }
        Vector3 at = from;
        Vector3 v = velocity;
        float t = 0f;
        do
        {
            Vector3 next = at + v * 0.05f + Vector3.down * 0.014715f;
            Vector3 step = next - at;
            float far = step.magnitude;
            RaycastHit hit;
            if (far > 1e-5f && Physics.Raycast(at, step / far, out hit, far, Solid, QueryTriggerInteraction.Ignore))
            {
                if (InWater(hit.point))
                {
                    return;
                }
                Here();
                here.falling.Add((Time.time + t + hit.distance * 0.05f / far, hit.point, hit.normal, hit.collider, size));
                return;
            }
            v += Vector3.down * 0.5886f;
            t += 0.05f;
            at = next;
        }
        while (t < 1.2f);
    }

    // A pool under something (a body lying there): kept as long as keptBy is, never bigger than fits
    // there (room: how big it may grow, up to most). The handle resizes it; -1 when none fits.
    public static int Pool(Vector3 at, Vector3 normal, Collider on, float size, float most, Object keptBy, out float room)
    {
        room = 0f;
        if (!Application.isPlaying || Gore == null || Gore.splat == null)
        {
            return -1;
        }
        if (InWater(at))
        {
            return -1;
        }
        Here();
        Vector3 side = Vector3.ProjectOnPlane(Random.onUnitSphere, normal).normalized;
        Vector3 up = Vector3.Cross(normal, side);
        room = most;
        if (room > size)
        {
            while (!Fits(at, normal, side, up, room))
            {
                room *= 0.8f;
                if (room <= size)
                {
                    break;
                }
            }
        }
        if (room <= size)
        {
            if (!Fits(at, normal, side, up, size))
            {
                return -1;
            }
            room = size;
        }
        int slot = here.Splat(at, normal, size, side, on, Random.Range(0, 8) + 16, 0f, Kind.Pool, false);
        if (slot < 0)
        {
            return -1;
        }
        here.keptBy[slot] = keptBy;
        here.Push();
        return here.serials[slot] * MostSplats + slot;
    }

    // A pool grows (or shrinks) as what made it bleeds on; false when it's gone (the handle's stale).
    public static bool Resize(int handle, float size)
    {
        if (handle < 0 || here == null)
        {
            return false;
        }
        int slot = handle % MostSplats;
        if (here.serials[slot] != handle / MostSplats || here.born[slot] <= 0f)
        {
            return false;
        }
        here.Size(slot, size);
        here.Push();
        return true;
    }

    // In a splash pool's water.
    private static bool InWater(Vector3 at)
    {
        if (GillaSplashPool.All.Count < 1)
        {
            return false;
        }
        GillaSplashPool pool = GillaSplashPool.At(at);
        return pool != null && pool.In(at, -0.01f);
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
        verts = new Vector3[MostSplats * 4];
        normals = new Vector3[verts.Length];
        uvs = new Vector2[verts.Length];
        colours = new Color32[verts.Length];
        int[] tris = new int[MostSplats * 6];
        int v = 0;
        for (int i = 0; i < tris.Length; i += 6)
        {
            tris[i] = v;
            tris[i + 1] = v + 1;
            tris[i + 2] = v + 2;
            tris[i + 3] = v;
            tris[i + 4] = v + 2;
            tris[i + 5] = v + 3;
            v += 4;
        }
        mesh = new Mesh();
        mesh.name = "BloodSplats";
        mesh.MarkDynamic();
        mesh.vertices = verts;
        mesh.normals = normals;
        mesh.uv = uvs;
        mesh.colors32 = colours;
        mesh.triangles = tris;
        mesh.bounds = new Bounds(Vector3.zero, Vector3.one * 2000f);
        gameObject.AddComponent<MeshFilter>().sharedMesh = mesh;
        MeshRenderer r = gameObject.AddComponent<MeshRenderer>();
        r.sharedMaterial = Gore.splat;
        r.shadowCastingMode = ShadowCastingMode.Off;
        r.receiveShadows = false;
        r.lightProbeUsage = LightProbeUsage.Off;
        r.reflectionProbeUsage = ReflectionProbeUsage.Off;
        r.allowOcclusionWhenDynamic = false;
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
        if (falling.Count >= 1)
        {
            Land();
        }
        if (showing == 0)
        {
            return;
        }
        bool changed = Follow(false);
        if (Time.time < nextFade)
        {
            if (changed)
            {
                Push();
            }
            return;
        }
        nextFade = Time.time + 0.25f;
        changed |= Follow(true);
        showing = 0;
        for (int i = 0; i < MostSplats; i++)
        {
            if (born[i] <= 0f)
            {
                continue;
            }
            if (Kept(i))
            {
                born[i] = Time.time;    // kept: its time starts again
                showing++;
                continue;
            }
            float alpha = 1f - Mathf.Clamp01((Time.time - born[i] - lasts[i]) / Thins);
            if (alpha <= 0f)
            {
                Drop(i);
                changed = true;
                continue;
            }
            showing++;
            if (alpha >= 1f)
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
            if (born[i] <= 0f)
            {
                continue;
            }
            Collider col = onCol[i];
            if (ReferenceEquals(col, null) || (!all && !rides[i]))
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
            Vector3 pos = t.position;
            Quaternion turn = t.rotation;
            if ((pos - onAt[i]).sqrMagnitude < 1e-10f && Quaternion.Dot(turn, onTurn[i]) > 0.999999f)
            {
                continue;
            }
            onAt[i] = pos;
            onTurn[i] = turn;
            Vector3 n = t.TransformDirection(onFaces[i]);
            for (int k = 0; k < 4; k++)
            {
                verts[i * 4 + k] = t.TransformPoint(onLocal[i * 4 + k]);
                normals[i * 4 + k] = n;
            }
            changed = true;
        }
        return changed;
    }

    private void Drop(int i)
    {
        born[i] = 0f;
        onCol[i] = null;
        rides[i] = false;
        keptBy[i] = null;
        for (int k = 0; k < 4; k++)
        {
            verts[i * 4 + k] = Vector3.zero;
        }
    }

    private bool Kept(int i)
    {
        Object k = keptBy[i];
        return !ReferenceEquals(k, null) && k != null;
    }

    // A free slot, else the oldest that isn't kept; -1 when every one is kept.
    private int Take()
    {
        int oldest = -1;
        for (int i = 0; i < MostSplats; i++)
        {
            if (born[i] <= 0f)
            {
                return i;
            }
            if (Kept(i))
            {
                continue;
            }
            if (oldest < 0 || born[i] < born[oldest])
            {
                oldest = i;
            }
        }
        return oldest;
    }

    // Drops that have got where they were falling land there: a new drop, or the one there grows.
    private void Land()
    {
        bool changed = false;
        for (int j = falling.Count - 1; j >= 0; j--)
        {
            (float when, Vector3 at, Vector3 normal, Collider on, float size) f = falling[j];
            if (Time.time < f.when)
            {
                continue;
            }
            falling.RemoveAt(j);
            DropsLanded++;
            int near = -1;
            for (int i = 0; i < born.Length; i++)
            {
                if (born[i] > 0f && kinds[i] == Kind.Drop
                    && ((verts[i * 4] + verts[i * 4 + 2]) * 0.5f - f.at).sqrMagnitude < 0.0036f)
                {
                    near = i;
                    break;
                }
            }
            if (near < 0)
            {
                Splat(f.at, f.normal, f.size, Vector3.zero, f.on, Random.Range(0, 8) + 24, 22f, Kind.Drop, true);
                changed = true;
                continue;
            }
            // another drop on the one there: it's fresh again, a little bigger (if that fits there)
            born[near] = Time.time;
            for (int k = 0; k < 4; k++)
            {
                colours[near * 4 + k].a = 255;
            }
            float was = sizes[near];
            Vector3 v0 = verts[near * 4];
            Vector3 v2 = verts[near * 4 + 2];
            Vector3 side = (verts[near * 4 + 1] - v0).normalized;
            Vector3 up = (verts[near * 4 + 3] - v0).normalized;
            float grow = Mathf.Min(was * 1.18f, 0.36f);
            if (grow > sizes[near] && Fits((v0 + v2) * 0.5f, normals[near * 4], side, up, grow))
            {
                Size(near, grow);
            }
            merged[near]++;
            if (merged[near] == 3)
            {
                Tile(near, Random.Range(0, 8) + 16);    // three on one: it's a small pool now
            }
            changed = true;
        }
        if (changed)
        {
            Push();
        }
    }

    // Splat i made that big, about its middle.
    private void Size(int i, float size)
    {
        Vector3 v0 = verts[i * 4];
        Vector3 v2 = verts[i * 4 + 2];
        Vector3 side = (verts[i * 4 + 1] - v0).normalized;
        Vector3 up = (verts[i * 4 + 3] - v0).normalized;
        Vector3 mid = (v0 + v2) * 0.5f;
        float h = size * 0.5f;
        verts[i * 4] = mid - side * h - up * h;
        verts[i * 4 + 1] = mid + side * h - up * h;
        verts[i * 4 + 2] = mid + side * h + up * h;
        verts[i * 4 + 3] = mid - side * h + up * h;
        sizes[i] = size;
        if (onCol[i] != null)
        {
            Transform t = onCol[i].transform;
            for (int k = 0; k < 4; k++)
            {
                onLocal[i * 4 + k] = t.InverseTransformPoint(verts[i * 4 + k]);
            }
        }
    }

    // The splat texture is 4 x 8 tiles: splashes 0-15, pools 16-23, drops 24-31.
    private void Tile(int i, int tile)
    {
        float u = (tile % 4) * 0.25f;
        float v = (tile / 4) * 0.125f;
        for (int k = 0; k < 4; k++)
        {
            uvs[i * 4 + k] = new Vector2(u + (k == 1 || k == 2 ? 0.25f : 0f), v + (k >= 2 ? 0.125f : 0f));
        }
    }

    // Is there floor (or wall) under all four corners of a splat that big there?
    private static bool Fits(Vector3 at, Vector3 normal, Vector3 side, Vector3 up, float size)
    {
        float h = size * 0.5f;
        for (int k = 0; k < 4; k++)
        {
            float a = k == 0 || k == 3 ? -h : h;
            float b = k < 2 ? -h : h;
            Vector3 from = at + normal * 0.03f + side * a + up * b;
            if (!Physics.Raycast(from, -normal, 0.08f, Solid, QueryTriggerInteraction.Ignore))
            {
                return false;
            }
        }
        return true;
    }

    // Does that move (a body, a door, something animated)? Splats on it ride along.
    private static bool Moves(Collider col)
    {
        if (col.attachedRigidbody != null)
        {
            return true;
        }
        if (col.GetComponentInParent<GillaDoor>() != null || col.GetComponentInParent<GillaProximityDoor>() != null)
        {
            return true;
        }
        return col.GetComponentInParent<Animator>() != null;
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
        rayed = 0f;
        rayedAt = 0f;
    }

    // How many of the `want` raycasts may be cast now: the rays cast lately (they're forgotten over
    // 1.5 s) stay under 90, though at least 3 are always let through.
    private static int RaysNow(int want)
    {
        float now = Time.unscaledTime;
        float since = now - rayedAt;
        if (since < 0f)
        {
            since = 0f;
        }
        // RECOVERY: unsure — the decay call is an unnamed math helper; read as exp(-since / 1.5).
        rayed *= Mathf.Exp(since / -1.5f);
        rayedAt = now;
        int n = want;
        if (rayed + want > 90f)
        {
            n = Mathf.RoundToInt(Mathf.Clamp01((90f - rayed) / want) * want);
            if (n < 3)
            {
                n = 3;
            }
        }
        rayed += n;
        return n;
    }

    // A hit's blood thrown out round it: rays out and down (every 4th near level, for the walls),
    // a splash where each lands, the nearer the bigger, and one straight down.
    private void Ground(Vector3 at, float strength)
    {
        int rays = RaysNow(Mathf.RoundToInt(strength * 10f) + 4);
        float big = Mathf.Sqrt(strength);
        Vector3 from = at + Vector3.up * 0.05f;
        float reach = big * 2.6f;
        RaycastHit hit;
        for (int k = 0; k < rays; k++)
        {
            Vector3 d = Random.onUnitSphere;
            bool wall = (k & 3) == 3;
            d.y = Mathf.Abs(d.y) * (wall ? -0.15f : -1.3f) - (wall ? 0f : 0.35f);
            d = d.normalized;
            if (!Physics.Raycast(from, d, out hit, reach, Solid, QueryTriggerInteraction.Ignore))
            {
                continue;
            }
            float near = 1f - hit.distance / reach;
            near *= near;
            if (near > 1f)
            {
                near = 1f;
            }
            float s = near * 0.5f + 0.12f;
            float r = Random.Range(0.75f, 1.25f);
            Splat(hit.point, hit.normal, big * (s * r), d, hit.collider, Random.Range(0, 16), 55f, Kind.Splash, true);
        }
        if (Physics.Raycast(from, Vector3.down, out hit, 4f, Solid, QueryTriggerInteraction.Ignore))
        {
            Splat(hit.point, hit.normal, big * 0.75f, Vector3.down, hit.collider, Random.Range(0, 16), 55f, Kind.Splash, true);
        }
        Push();
    }

    // A splat put down there (a quad on that face, turned along `came`), lit by the light probes there.
    // fit: made smaller until it fits there (up to twice), or not made. Its slot, or -1.
    private int Splat(Vector3 at, Vector3 normal, float size, Vector3 came, Collider on, int tile, float stays, GillaSplatter.Kind kind, bool fit)
    {
        Vector3 side = Vector3.ProjectOnPlane(came, normal);
        if (side.sqrMagnitude < 0.01f)
        {
            side = Vector3.ProjectOnPlane(Random.onUnitSphere, normal);
        }
        side = side.normalized;
        if (fit)
        {
            side = Quaternion.AngleAxis(Random.Range(-25f, 25f), normal) * side;
        }
        Vector3 up = Vector3.Cross(normal, side);
        if (fit)
        {
            int tries = 2;
            while (!Fits(at, normal, side, up, size))
            {
                if (tries == 0)
                {
                    return -1;
                }
                tries--;
                size *= 0.55f;
            }
        }
        int i = Take();
        if (i < 0)
        {
            return -1;
        }
        if (born[i] <= 0f)
        {
            showing++;
        }
        born[i] = Time.time;
        kinds[i] = kind;
        lasts[i] = stays;
        sizes[i] = size;
        merged[i] = 0;
        keptBy[i] = null;
        serials[i]++;
        nextFade = Mathf.Min(nextFade, Time.time + 1f);
        Color light = new Color(1f, 1f, 1f);
        LightProbes probes = LightmapSettings.lightProbes;
        if (probes != null)
        {
            SphericalHarmonicsL2 sh;
            LightProbes.GetInterpolatedProbe(at + normal * 0.1f, null, out sh);
            dirs[0] = normal;
            sh.Evaluate(dirs, heard);
            light = heard[0];
        }
        Color32 c = new Color(Mathf.Clamp01(light.r * 0.8f + 0.03f), Mathf.Clamp01(light.g * 0.8f + 0.03f), Mathf.Clamp01(light.b * 0.8f + 0.03f), 1f);
        Tile(i, tile);
        Vector3 mid = at + normal * 0.004f;    // just off the face
        float h = size * 0.5f;
        for (int k = 0; k < 4; k++)
        {
            float a = k == 0 || k == 3 ? -h : h;
            float b = k > 1 ? h : -h;
            verts[i * 4 + k] = mid + side * a + up * b;
            normals[i * 4 + k] = normal;
            colours[i * 4 + k] = c;
        }
        onCol[i] = on;
        rides[i] = on != null && Moves(on);
        if (on != null)
        {
            Transform t = on.transform;
            for (int k = 0; k < 4; k++)
            {
                onLocal[i * 4 + k] = t.InverseTransformPoint(verts[i * 4 + k]);
            }
            onFaces[i] = t.InverseTransformDirection(normal);
            onAt[i] = t.position;
            onTurn[i] = t.rotation;
        }
        return i;
    }

    // The bodies near a hit get its blood: yours (everyone hears of it), the other apes', the dummies'.
    private static void Bodies(Vector3 at, float strength, Dismemberment not)
    {
        float reach = Mathf.Sqrt(strength) * 2.4f;
        NetworkBootstrap boot = NetworkBootstrap.Instance;
        if (boot != null && boot.tearing != null && boot.tearing.copies != null && !MonsterPlayer.IsMonster
            && System.Array.IndexOf(boot.tearing.copies, not) < 0)
        {
            Dismemberment[] copies = boot.tearing.copies;
            for (int i = 0; i < copies.Length; i++)
            {
                Dismemberment c = copies[i];
                if (c == null || !c.isActiveAndEnabled)
                {
                    continue;
                }
                if (Body(c, at, reach, strength, not))
                {
                    NetworkApe.SplashedYou(Thrown(c.transform, at, strength));
                }
                break;
            }
        }
        foreach (NetworkApe ape in NetworkApe.All)
        {
            if (ape != null && ape != NetworkApe.Local && ape.tearing != null)
            {
                Body(ape.tearing, at, reach, strength, not);
            }
        }
        foreach (GillaDummy dummy in GillaDummy.All)
        {
            if (dummy != null && dummy.tearing != null)
            {
                Body(dummy.tearing, at, reach, strength, not);
            }
        }
    }

    // That body, if it's near enough, gets the splash (unless its stains are busy being worked out).
    private static bool Body(Dismemberment copy, Vector3 at, float reach, float strength, Dismemberment not)
    {
        if (copy == null || copy == not || !copy.isActiveAndEnabled)
        {
            return false;
        }
        if ((copy.transform.position - at).sqrMagnitude > reach * reach)
        {
            return false;
        }
        GillaBloodied b = GillaBloodied.On(copy);
        GillaStains.Sheet sheet = b.Sheet;
        if (sheet == null || System.Threading.Volatile.Read(ref sheet.working) <= 1)
        {
            b.Splash(at, reach, strength);
        }
        return true;
    }
}
