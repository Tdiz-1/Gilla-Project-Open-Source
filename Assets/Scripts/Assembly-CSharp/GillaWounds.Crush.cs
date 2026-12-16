// ORIGINAL PROJECT ATTRIBUTION
// Please preserve the original developer credits and attribution.
// This project contains substantial restoration, development,
// optimization, and implementation work by the credited developer.
// Future modifications and contributions should retain existing
// attribution and acknowledge the original work.

// The shipped build's crushing (GillaWounds.Crush, reconstructed from its metadata: no bodies survived).
// A blow (a hammer, a stamp, a door) lands on a section of a body and dents it: the skinned skins under
// the blow are flattened towards a floor along the blow's way (their own copies of the meshes, so other
// bodies wearing the same mesh stay whole), the bones and guts inside are squashed the same way (off the
// main thread, then broken again from the squashed shape), and the crater walls of holes already there
// move with the dent. The skin splits (a hole) where it went in deep enough; crushed again and again
// the chest opens, and a head or an arm bursts apart. Thuds, blood and splats go with it where the body
// is shown (Here()).
// Everything is in the body's rest-pose space, the same space as the wounds (Add/Land): `point` on the
// section, `way` the way the blow goes in. Positions the skin shader reads (UV2/UV3: the rest pose) are
// left alone, so holes and kerfs stay where they were drawn on the skin.
using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using Unity.Profiling;
using UnityEngine;

public partial class GillaWounds
{
    // A squashed inside piece (a bone, guts), worked out off the main thread.
    private sealed class Squashed
    {
        public Vector3[] at;
        public Vector3[] faces;
        public Bounds box;
        public BoneShape shape;
    }

    // The blow's shape: a round stamp `radius` across that went in along `way` from where it first
    // touched the skin (tmin along way from point) down to `floor`. Everything in front of the floor
    // within the stamp is pushed to it, softly towards the stamp's edge.
    public struct CrushShape
    {
        public bool ok;
        public Vector3 point;
        public Vector3 way;
        public float radius;
        public float tmin;
        public float floor;

        // Where the blow first met the skin.
        public Vector3 Landed
        {
            get { return point + way * tmin; }
        }

        // How much of the blow a point takes: 1 under the stamp's middle, 0 at its edge or past the floor.
        private float Under(Vector3 p, out float t, out Vector3 lat, out float r)
        {
            Vector3 d = p - point;
            t = Vector3.Dot(d, way);
            lat = d - way * t;
            r = lat.magnitude;
            if (!ok || r >= radius || t >= floor)
            {
                return 0f;
            }
            float k = 1f - r / radius;
            return k * k * (3f - 2f * k);
        }

        public Vector3 Move(Vector3 p)
        {
            float t;
            Vector3 lat;
            float r;
            float f = Under(p, out t, out lat, out r);
            if (f <= 0f)
            {
                return p;
            }
            float went = (floor - t) * f;
            // squeezed flesh bulges out a little round the stamp's rim
            float bulge = (floor - tmin) * 0.22f * f * (1f - f) * 4f;
            Vector3 outward = r > 1e-6f ? lat / r : Vector3.zero;
            return p + way * went + outward * bulge;
        }

        public bool Touches(Vector3 p)
        {
            float t;
            Vector3 lat;
            float r;
            return Under(p, out t, out lat, out r) > 0f;
        }

        public bool Near(Bounds box)
        {
            if (!ok)
            {
                return false;
            }
            Bounds b = new Bounds(point + way * tmin, Vector3.zero);
            b.Encapsulate(point + way * floor);
            b.Expand(radius * 2f + 0.002f);
            return b.Intersects(box);
        }

        // A moved point's normal: turned towards the stamp's face where it's flattened (not on the far side).
        public Vector3 Facing(Vector3 p, Vector3 n)
        {
            float t;
            Vector3 lat;
            float r;
            float f = Under(p, out t, out lat, out r);
            if (f <= 0f)
            {
                return n;
            }
            Vector3 flat = -way;
            if (Vector3.Dot(n, flat) < -0.3f)
            {
                return n;
            }
            Vector3 turned = Vector3.Lerp(n, flat, f * 0.8f);
            return turned.sqrMagnitude > 1e-10f ? turned.normalized : n;
        }
    }

    // A crush that landed: where, how far in (way * depth), how wide, the chest's skin when it's the chest.
    private sealed class Blow
    {
        public bool ok;
        public Vector3 landed;
        public Vector3 into;
        public float radius;
        public SkinnedMeshRenderer chest;
        // (not in the build's metadata) the section it landed on, how much of it's crushed so far
        // (0..1 of its thickness), and other sections the stamp crushed too.
        public GoreSection section;
        public float through;
        public bool opens;   // the chest opens (ChestOpen makes its hole)
        public List<GoreSection> others = new List<GoreSection>();
    }

    private const float CrushRadius = 0.05f;      // the stamp, body units (the torso's 0.078 round)
    private const float CrushTake = 0.38f;        // of what's left of a section's thickness, a blow
    private const float MostDent = 0.045f;        // deepest a single blow goes
    private const float CrushHoleDepth = 0.016f;  // the skin splits past this
    private const float ChestOpensAt = 0.55f;     // crushed this much of the chest's thickness: it opens
    private const float HeadBurstsAt = 0.7f;
    private const float ArmBurstsAt = 0.6f;

    private readonly Dictionary<SkinnedMeshRenderer, Mesh> crushedSkins = new Dictionary<SkinnedMeshRenderer, Mesh>();
    private readonly List<Mesh> crushedInside = new List<Mesh>();
    private readonly List<(Broken b, Task<Squashed> made)> squashing = new List<(Broken b, Task<Squashed> made)>();
    private readonly float[] crushedFrom = new float[6];   // a section's thickness when first crushed
    private readonly float[] crushedBy = new float[6];     // how far it's been crushed in since
    private readonly Dictionary<Mesh, Mesh> squashedFrom = new Dictionary<Mesh, Mesh>();   // squashed -> the piece's own mesh
    private static readonly List<Mesh> crushedMeshes = new List<Mesh>();

    private static readonly ProfilerMarker CrushMark = new ProfilerMarker("Gilla.Crush");
    private static readonly ProfilerMarker CrushChestMark = new ProfilerMarker("Gilla.Crush.Chest");
    private static readonly ProfilerMarker CrushHolesMark = new ProfilerMarker("Gilla.Crush.Holes");
    private static readonly ProfilerMarker CrushInsideMark = new ProfilerMarker("Gilla.Crush.Inside");
    private static readonly ProfilerMarker CrushHoleMark = new ProfilerMarker("Gilla.Crush.Hole");
    private static readonly ProfilerMarker CrushPatchMark = new ProfilerMarker("Gilla.Crush.Patch");
    private static readonly ProfilerMarker CrushShowMark = new ProfilerMarker("Gilla.Crush.Show");
    private static readonly ProfilerMarker CrushSquashMark = new ProfilerMarker("Gilla.Crush.Squash");
    private static readonly ProfilerMarker CrushOutMark = new ProfilerMarker("Gilla.Crush.Out");
    private static readonly ProfilerMarker CrushStepMark = new ProfilerMarker("Gilla.Crush.Step");

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void CrushFresh()
    {
        crushedMeshes.Clear();
    }

    // A crush's next step, after the wounds waiting now (at once when nothing's waiting: no KillCam).
    private static void CrushLater(Action step)
    {
        if (step == null)
        {
            return;
        }
        Later(() =>
        {
            using (CrushStepMark.Auto())
            {
                try
                {
                    step();
                }
                catch (Exception e)
                {
                    Debug.LogException(e);
                }
            }
        });
    }

    // A crushed mesh (a dented skin, a squashed inside, or a copy of one): don't use what's known of the
    // whole mesh it came from (cached cuts, shapes).
    public static bool IsCrushed(Mesh m)
    {
        return m != null && crushedMeshes.Contains(m);
    }

    // A copy of a crushed mesh (a body's own copy of a dented skin) is crushed too.
    public static void CrushedToo(Mesh m)
    {
        crushedMeshes.RemoveAll(x => x == null);
        if (m != null && !crushedMeshes.Contains(m))
        {
            crushedMeshes.Add(m);
        }
    }

    // How many skins (parts) here are dented.
    public int CrushedParts
    {
        get
        {
            int n = 0;
            foreach (KeyValuePair<SkinnedMeshRenderer, Mesh> kv in crushedSkins)
            {
                if (kv.Key != null && kv.Value != null && kv.Key.sharedMesh == kv.Value)
                {
                    n++;
                }
            }
            return n;
        }
    }

    // A wounded material shown whole again: no wounds, no saw kerfs, no arm off.
    public static void Whole(Material m)
    {
        if (m == null)
        {
            return;
        }
        for (int i = 0; i < Max; i++)
        {
            m.SetVector(WoundIds[i], Vector4.zero);
            m.SetVector(AxisIds[i], new Vector4(0f, 0f, 1f, 1f));
            m.SetVector(SideIds[i], new Vector4(1f, 0f, 0f, 0f));
            for (int j = 0; j < Spots; j++)
            {
                int k = i * Spots + j;
                if (SpotIds != null && k < SpotIds.Length)
                {
                    m.SetVector(SpotIds[k], Vector4.zero);
                }
            }
        }
        for (int i = 0; i < Kerfs; i++)
        {
            m.SetVector(KerfCIds[i], Vector4.zero);
            m.SetVector(KerfNIds[i], new Vector4(1f, 0f, 0f, 0f));
            m.SetVector(KerfDIds[i], new Vector4(0f, 0f, 1f, 0f));
        }
        m.SetFloat(OffLId, 0f);
        m.SetFloat(OffRId, 0f);
    }

    // The blow on a skin (its rest-pose points): where it first touches along `way` from `point`, and
    // how far in it goes (a share of the section's thickness under it, never right through).
    public static CrushShape ShapeFor(Vector3[] at, Vector3 point, Vector3 way)
    {
        return ShapeFor(at, point, way, CrushRadius, CrushTake);
    }

    private static CrushShape ShapeFor(Vector3[] at, Vector3 point, Vector3 way, float radius, float take)
    {
        CrushShape s = default(CrushShape);
        s.point = point;
        s.radius = radius;
        s.way = Vector3.down;
        if (at == null || at.Length == 0 || !(radius > 0f) || !(way.sqrMagnitude > 1e-10f) || !CrushReal(point))
        {
            return s;
        }
        way.Normalize();
        s.way = way;
        float thick;
        float tmin;
        if (!CrushThrough(at, point, way, radius, out tmin, out thick))
        {
            return s;
        }
        float depth = Mathf.Min(Mathf.Clamp(thick * take, 0.002f, MostDent), thick * 0.9f);
        if (depth < 0.001f)
        {
            return s;
        }
        s.tmin = tmin;
        s.floor = tmin + depth;
        s.ok = true;
        return s;
    }

    // Where the skin starts along the blow (within the stamp) and how thick it is there (under the
    // stamp's middle, front to back).
    private static bool CrushThrough(Vector3[] at, Vector3 point, Vector3 way, float radius, out float tmin, out float thick)
    {
        tmin = float.MaxValue;
        float tmax = float.MinValue;
        float r2 = radius * radius;
        float core2 = r2 * 0.25f;
        bool core = false;
        for (int i = 0; i < at.Length; i++)
        {
            Vector3 d = at[i] - point;
            float t = Vector3.Dot(d, way);
            float lat2 = (d - way * t).sqrMagnitude;
            if (lat2 >= r2)
            {
                continue;
            }
            if (t < tmin)
            {
                tmin = t;
            }
            if (lat2 < core2 && t > tmax)
            {
                tmax = t;
                core = true;
            }
        }
        if (tmin == float.MaxValue)
        {
            thick = 0f;
            return false;
        }
        if (!core)
        {
            tmax = tmin + radius;   // a glancing blow on the edge of it
        }
        thick = Mathf.Max(tmax - tmin, 0f);
        return true;
    }

    private static bool CrushReal(Vector3 v)
    {
        return !(float.IsNaN(v.x) || float.IsNaN(v.y) || float.IsNaN(v.z) || float.IsInfinity(v.x) || float.IsInfinity(v.y) || float.IsInfinity(v.z));
    }

    // Crushes the section at point (rest pose) along way: returns where the blow landed on the skin
    // (point when nothing was crushed: no skin there, the part's off, or the meshes can't be read).
    public Vector3 Crush(GoreSection section, Vector3 point, Vector3 way)
    {
        using (CrushMark.Auto())
        {
            if (!CrushReal(point) || !CrushReal(way) || way.sqrMagnitude < 1e-8f)
            {
                return point;
            }
            Find();
            if (fitted != null || skins == null || skins.Length == 0)
            {
                return point;   // monsters: MonsterWounds
            }
            if ((int)section > (int)GoreSection.LegR)
            {
                return point;
            }
            if (section > GoreSection.ArmR)
            {
                section = GoreSection.Torso;   // an ape's legs are its torso's skin and bones
            }
            if (Gone(section) || (section == GoreSection.Head && Headless))
            {
                return point;
            }
            way.Normalize();
            TidyCrushed();
            SkinnedMeshRenderer main = CrushSkin(section);
            if (main == null)
            {
                return point;
            }
            Open();
            Mesh mainMesh = main.sharedMesh;
            if (mainMesh == null || !mainMesh.isReadable)
            {
                return point;
            }
            Vector3[] mainAt = Vertices(mainMesh);
            CrushShape shape = ShapeFor(mainAt, point, way, RadiusFor(section), CrushTake);
            if (!shape.ok)
            {
                return point;
            }
            float tmin;
            float thick;
            CrushThrough(mainAt, point, way, shape.radius, out tmin, out thick);
            int s = (int)section;
            if (crushedFrom[s] <= 0f)
            {
                crushedFrom[s] = Mathf.Max(thick, 0.01f);
            }
            crushedBy[s] += shape.floor - shape.tmin;

            Blow blow = new Blow();
            blow.ok = true;
            blow.section = section;
            blow.landed = shape.Landed;
            blow.into = shape.way * (shape.floor - shape.tmin);
            blow.radius = shape.radius;
            blow.through = Mathf.Clamp01(crushedBy[s] / crushedFrom[s]);
            blow.chest = section == GoreSection.Torso ? main : null;

            // the insides there first (hidden till a wound breaks them), so they're squashed with it
            ShowInside(section);
            using (CrushPatchMark.Auto())
            {
                for (int i = 0; i < skins.Length; i++)
                {
                    SkinnedMeshRenderer skin = skins[i];
                    if (!Dentable(skin))
                    {
                        continue;
                    }
                    Mesh mesh = skin.sharedMesh;
                    if (!shape.Near(mesh.bounds))
                    {
                        continue;
                    }
                    if (Dent(skin, shape))
                    {
                        GoreSection other;
                        if (SectionOfSkin(skin, out other) && other != section && !blow.others.Contains(other))
                        {
                            blow.others.Add(other);
                        }
                    }
                }
            }
            MoveHoles(HolesIn(section), section, shape);
            foreach (GoreSection other in blow.others)
            {
                ShowInside(other);
                MoveHoles(HolesIn(other), other, shape);
            }
            SquashInside(section, shape);
            // the squashed insides go in once they're worked out (after the wounds waiting now)
            CrushLater(() =>
            {
                if (this != null)
                {
                    PutSquashes(true);
                }
            });
            Vector3 swing = way;
            int seed = CrushSeed(point, section);
            bool facing;
            ChestFacing(way, out facing);
            blow.opens = blow.chest != null && facing && blow.through >= ChestOpensAt;
            if (blow.opens)
            {
                CrushLater(() =>
                {
                    if (this != null)
                    {
                        ChestOpen(blow, point, way);
                    }
                });
            }
            Afterwards(blow, swing, seed, blow.landed);
            return shape.Landed;
        }
    }

    // A body shown here (where blood and bits are wanted): not a copy that shows no pieces.
    private bool Here()
    {
        if (copy != null)
        {
            return copy.spawnPieces && copy.isActiveAndEnabled;
        }
        if (corpse != null)
        {
            return corpse.isActiveAndEnabled;
        }
        return fitted != null && isActiveAndEnabled;
    }

    // What follows a blow: a thud and blood where it landed, the skin split there if it went in deep
    // enough, and a head or an arm crushed (nearly) flat bursts apart, the blow's and any other the
    // stamp crushed with it.
    private void Afterwards(Blow blow, Vector3 swing, int seed, Vector3 at)
    {
        if (blow == null || !blow.ok)
        {
            return;
        }
        GoreSection section = blow.section;
        float depth = blow.into.magnitude;
        Vector3 HoleNow()
        {
            Vector3 world;
            Vector3 worldWay;
            CrushWorld(section, at, -swing, out world, out worldWay);
            return world;
        }
        using (CrushShowMark.Auto())
        {
            if (Here())
            {
                Vector3 world;
                Vector3 outward;
                if (CrushWorld(section, at, -swing, out world, out outward))
                {
                    float hard = Mathf.Clamp01(depth / MostDent);
                    Sfx.Play(Thuds, world, 0.7f + hard * 0.3f, 0.5f, 0.68f);
                    Material blood = BloodOf;
                    if (blood != null)
                    {
                        Blood.Burst(world, (outward + Vector3.up * 0.25f).normalized, blood, 0.35f + hard * 0.6f);
                    }
                    GillaSplatter.Around(world, 0.5f + hard * 0.7f, NotWith());
                }
            }
        }
        bool bursts = (section == GoreSection.Head && blow.through >= HeadBurstsAt)
            || ((section == GoreSection.ArmL || section == GoreSection.ArmR) && blow.through >= ArmBurstsAt);
        if (bursts)
        {
            CrushLater(() =>
            {
                if (this != null)
                {
                    BurstApart(section, at, swing, seed);
                }
            });
        }
        else if (depth >= CrushHoleDepth && !blow.opens)
        {
            // the skin splits where it went in (the chest's own opening does that when it opens)
            CrushLater(() =>
            {
                if (this == null)
                {
                    return;
                }
                PutSquashes(true);
                int slot = HoleSlot(section, at, swing, blow.radius * 0.45f);
                if (slot >= 0)
                {
                    List<int> holes = new List<int>(1) { slot };
                    CrushShape again = BlowShape(blow);
                    CrushLater(() =>
                    {
                        if (this != null)
                        {
                            MoveHoles(holes, section, again);
                        }
                    });
                }
            });
        }
        foreach (GoreSection other in blow.others)
        {
            if (other != GoreSection.ArmL && other != GoreSection.ArmR)
            {
                continue;
            }
            int o = (int)other;
            // the stamp flattened an arm lying under it too: it goes as far as the blow did
            if (crushedFrom[o] <= 0f)
            {
                crushedFrom[o] = 0.07f;
            }
            crushedBy[o] += depth;
            if (crushedBy[o] / crushedFrom[o] >= ArmBurstsAt)
            {
                Vector3 seen = HoleNow();
                CrushLater(() =>
                {
                    if (this != null && !Gone(other))
                    {
                        BurstApart(other, NearestSkin(other, at), swing, seed + o);
                    }
                    if (Here() && CrushReal(seen))
                    {
                        Blood.Cloud(seen);
                    }
                });
            }
        }
    }

    // The chest's front (rest pose) and whether the blow comes at it from the front or the back.
    private Vector3 ChestFacing(Vector3 way, out bool found)
    {
        Vector3 front = new Vector3(0f, -1f, 0f);
        (Transform bone, Matrix4x4 bind) head;
        (Transform bone, Matrix4x4 bind) eye;
        if (bones.TryGetValue("head", out head) && (bones.TryGetValue("eye_L", out eye) || bones.TryGetValue("eye_R", out eye)))
        {
            Vector3 h = head.bind.inverse.MultiplyPoint3x4(Vector3.zero);
            Vector3 e = eye.bind.inverse.MultiplyPoint3x4(Vector3.zero);
            Vector3 d = e - h;
            d.z = 0f;   // the body's up is z
            if (d.sqrMagnitude > 1e-8f)
            {
                front = d.normalized;
            }
        }
        float dot = Vector3.Dot(way.normalized, front);
        found = Mathf.Abs(dot) > 0.55f;
        // the side it hit: the front when it goes in backwards
        return dot <= 0f ? front : -front;
    }

    // The chest crushed in from the front or the back: it splits open wide and what's inside shows.
    private void ChestOpen(Blow blow, Vector3 point, Vector3 way)
    {
        using (CrushChestMark.Auto())
        {
            if (blow == null || !blow.ok || Gone(GoreSection.Torso))
            {
                return;
            }
            PutSquashes(true);
            ShowInside(GoreSection.Torso);
            int slot = HoleSlot(GoreSection.Torso, blow.landed, way, blow.radius * 0.8f);
            if (slot >= 0)
            {
                List<int> holes = new List<int>(1) { slot };
                CrushShape again = BlowShape(blow);
                CrushLater(() =>
                {
                    if (this != null)
                    {
                        MoveHoles(holes, GoreSection.Torso, again);
                    }
                });
            }
            if (!Here())
            {
                return;
            }
            Vector3 world;
            Vector3 outward;
            if (!CrushWorld(GoreSection.Torso, blow.landed, -way, out world, out outward))
            {
                return;
            }
            Material blood = BloodOf;
            if (blood != null)
            {
                Blood.Burst(world, (outward + Vector3.up * 0.3f).normalized, blood, 1.2f);
            }
            Blood.Cloud(world);
            GillaGoreAssets a = Assets;
            if (a != null && a.chunk != null && a.chunkMaterial != null)
            {
                Chunks(world, outward, a.chunk, a.chunkMaterial, 9, 0.008f, 0.024f, 1.1f, 45f);
            }
            Sfx.Play(Thuds, world, 1f, 0.42f, 0.55f);
            GillaSplatter.Around(world, 1.1f, NotWith());
        }
    }

    // The same seed on every copy for the same blow.
    private static int CrushSeed(Vector3 p, GoreSection s)
    {
        int rx = (int)Math.Round((double)(p.x * 9000f));
        int ry = (int)Math.Round((double)(p.y * 9000f));
        int rz = (int)Math.Round((double)(p.z * 9000f));
        unchecked
        {
            return rx * 397 + ry * 619 + rz * 1021 + (int)s * 7919;
        }
    }

    // Crushed flat, the section bursts: an ape's head or arm goes into bits (Dismemberment.Shatter, which
    // bleeds and splats itself); the chest, or a body's part, bursts into chunks and blood here.
    private void BurstApart(GoreSection section, Vector3 at, Vector3 swing, int seed)
    {
        using (CrushOutMark.Auto())
        {
            if (Gone(section))
            {
                return;
            }
            Vector3 world;
            Vector3 push;
            if (!CrushWorld(section, at, swing, out world, out push))
            {
                return;
            }
            ApePart part;
            bool isPart = CrushPart(section, out part);
            if (isPart && copy != null)
            {
                copy.Shatter(part, world, push * 2.5f + Vector3.up * 0.8f, seed);
                return;
            }
            if (isPart && corpse != null)
            {
                // a body's part blown to bits (its shards, its stump): every headset's the same (seed)
                corpse.Shatter(part, world, push * 2.5f + Vector3.up * 0.8f, seed);
                return;
            }
            if (!Here())
            {
                return;
            }
            Vector3 outward = -push;
            GillaGoreAssets a = Assets;
            if (a != null && a.chunk != null && a.chunkMaterial != null)
            {
                Chunks(world, outward, a.chunk, a.chunkMaterial, 16, 0.009f, 0.03f, 1.6f, 55f);
                if (a.chipMaterial != null)
                {
                    Chunks(world, outward, a.chunk, a.chipMaterial, 7, 0.004f, 0.012f, 1.8f, 55f);
                }
            }
            Material blood = BloodOf;
            if (blood != null)
            {
                Blood.Burst(world, (outward + Vector3.up * 0.3f).normalized, blood, 1.4f);
            }
            Blood.Cloud(world);
            Sfx.Play(Thuds, world, 1f, 0.45f, 0.6f);
            Sfx.Play(a != null ? a.punchSounds : null, world, 0.9f, 0.7f, 0.85f);
            GillaSplatter.Around(world, 1.3f, NotWith());
        }
    }

    private static bool CrushPart(GoreSection s, out ApePart part)
    {
        switch (s)
        {
            case GoreSection.Head: part = ApePart.Head; return true;
            case GoreSection.ArmL: part = ApePart.ArmL; return true;
            case GoreSection.ArmR: part = ApePart.ArmR; return true;
        }
        part = ApePart.Head;
        return false;
    }

    // A crush's thuds: the gore's punches (pitched down), else the body's tear sounds.
    private AudioClip[] Thuds
    {
        get
        {
            GillaGoreAssets a = Assets;
            if (a != null && a.punchSounds != null && a.punchSounds.Length > 0)
            {
                return a.punchSounds;
            }
            if (copy != null && copy.tearSounds != null && copy.tearSounds.Length > 0)
            {
                return copy.tearSounds;
            }
            if (corpse != null && corpse.DropSounds != null && corpse.DropSounds.Length > 0)
            {
                return corpse.DropSounds;
            }
            return null;
        }
    }

    // This body's blood.
    private Material BloodOf
    {
        get
        {
            if (copy != null && copy.bloodMaterial != null)
            {
                return copy.bloodMaterial;
            }
            if (corpse != null && corpse.BloodMaterial != null)
            {
                return corpse.BloodMaterial;
            }
            GillaGoreAssets a = Assets;
            return a != null ? a.spray : null;
        }
    }

    // What the splats around a blow shouldn't land on (the ape it's on).
    private Dismemberment NotWith()
    {
        return copy;
    }

    // A hole where the blow split the skin (way: the way in), made as a wound is.
    private void Hole(GoreSection section, Vector3 at, Vector3 way, float radius)
    {
        HoleSlot(section, at, way, radius);
    }

    private int HoleSlot(GoreSection section, Vector3 at, Vector3 way, float radius)
    {
        using (CrushHoleMark.Auto())
        {
            Find();
            if (skins == null || skins.Length == 0 || !CrushReal(at) || !CrushReal(way) || way.sqrMagnitude < 1e-8f)
            {
                return -1;
            }
            if ((int)section > (int)GoreSection.LegR)
            {
                return -1;
            }
            if (section > GoreSection.ArmR && fitted == null)
            {
                section = GoreSection.Torso;
            }
            if (Gone(section) || (section == GoreSection.Head && Headless))
            {
                return -1;
            }
            Open();
            Vector3 inward = way.normalized;
            radius = Mathf.Clamp(radius, 0.006f, RadiusOf(section) * 1.6f);
            float length = LengthOf(section) * 0.85f;
            if (section > GoreSection.Torso && section <= GoreSection.ArmR)
            {
                FitToBody(at, inward, ref radius, ref length);
            }
            Vector3 middle = at + inward * (radius * length * 0.12f);
            int slot = -1;
            for (int i = 0; i < count; i++)
            {
                Vector4 w = wounds[i];
                if (w.w > 0f && Vector3.Distance(new Vector3(w.x, w.y, w.z), middle) < w.w * 0.7f)
                {
                    slot = i;
                    radius = Mathf.Min(Mathf.Max(w.w * 1.2f, radius), RadiusOf(section) * 1.8f);
                    break;
                }
            }
            if (slot < 0)
            {
                if (count < Max)
                {
                    slot = count;
                    count++;
                }
                else
                {
                    slot = next;
                }
                next = (next + 1) % Max;
            }
            System.Random rng = new System.Random(CrushSeed(at, section));
            landedOn[slot] = section;
            stumps[slot] = false;
            wounds[slot] = new Vector4(middle.x, middle.y, middle.z, radius);
            axes[slot] = new Vector4(inward.x, inward.y, inward.z, length);
            Vector3 jitter = new Vector3((float)rng.NextDouble() - 0.5f, (float)rng.NextDouble() - 0.5f, (float)rng.NextDouble() - 0.5f);
            Vector3 side = Vector3.Cross(inward, jitter);
            if (side.sqrMagnitude < 1e-10f)
            {
                side = Vector3.Cross(inward, Mathf.Abs(inward.x) < 0.9f ? Vector3.right : Vector3.up);
            }
            side.Normalize();
            float turn = (float)rng.NextDouble();
            sides[slot] = new Vector4(side.x, side.y, side.z, turn * 6.2831855f);
            foreach (Soon s in soons)
            {
                if (s.at == slot)
                {
                    s.gone = true;
                }
            }
            if (KillCam.Local == null)
            {
                ShowInside(section);
                BreakBones(slot);
                Wall(slot, section);
                Draw(slot, wounds[slot], axes[slot], sides[slot]);
                Uniforms();
                KnockOutEyes(section, slot);
                return slot;
            }
            Soon soon = new Soon();
            soon.at = slot;
            soon.section = section;
            soon.point = at;
            OnItsWay(soon, radius);
            return slot;
        }
    }

    // The holes (wound slots) on a section.
    private List<int> HolesIn(GoreSection section)
    {
        List<int> found = new List<int>();
        for (int i = 0; i < count && i < Max; i++)
        {
            Vector4 w = wounds[i];
            if (w.w <= 0.001f)
            {
                continue;
            }
            GoreSection on = fitted != null || stumps[i] ? landedOn[i] : SectionAt(new Vector3(w.x, w.y, w.z));
            if (on == section || (section > GoreSection.ArmR && on == GoreSection.Torso))
            {
                found.Add(i);
            }
        }
        return found;
    }

    // The section a rest-pose point's on (nearest of the same capsules Shape uses).
    private GoreSection SectionAt(Vector3 p)
    {
        GoreSection best = GoreSection.Torso;
        Vector3 near;
        float d = ToSegment(p, new Vector3(0f, 0.004f, 0.075f), new Vector3(0f, 0.004f, 0.205f), out near) - 0.078f;
        float h = ToSegment(p, new Vector3(0f, -0.04f, 0.345f), new Vector3(0f, -0.02f, 0.37f), out near) - 0.082f;
        if (h < d)
        {
            d = h;
            best = GoreSection.Head;
        }
        string[] sfx = { "_L", "_R" };
        for (int i = 0; i < 2; i++)
        {
            (Transform bone, Matrix4x4 bind) up;
            (Transform bone, Matrix4x4 bind) lo;
            if (!bones.TryGetValue("upperarm" + sfx[i], out up) || !bones.TryGetValue("lowerarm" + sfx[i], out lo))
            {
                continue;
            }
            Vector3 a = up.bind.inverse.MultiplyPoint3x4(Vector3.zero);
            Vector3 b = lo.bind.inverse.MultiplyPoint3x4(Vector3.zero);
            Vector3 c = b + (b - a);
            (Transform bone, Matrix4x4 bind) hand;
            if (bones.TryGetValue("hand" + sfx[i], out hand))
            {
                c = hand.bind.inverse.MultiplyPoint3x4(Vector3.zero);
            }
            float da = Mathf.Min(ToSegment(p, a, b, out near) - 0.04f, ToSegment(p, b, c, out near) - 0.034f);
            if (da < d)
            {
                d = da;
                best = i == 0 ? GoreSection.ArmL : GoreSection.ArmR;
            }
        }
        return best;
    }

    // The crater walls of holes the blow came down on go down with the dent.
    private void MoveHoles(List<int> holes, GoreSection section, CrushShape shape)
    {
        using (CrushHolesMark.Auto())
        {
            if (holes == null || !shape.ok)
            {
                return;
            }
            foreach (int i in holes)
            {
                if (i < 0 || i >= walls.Length || walls[i] == null)
                {
                    continue;
                }
                MeshFilter f = walls[i].GetComponent<MeshFilter>();
                Mesh m = f != null ? f.sharedMesh : null;
                if (m == null || !wallMeshes.Contains(m) || !m.isReadable || !shape.Near(m.bounds))
                {
                    continue;
                }
                Vector3[] v = m.vertices;
                bool any = false;
                for (int j = 0; j < v.Length; j++)
                {
                    if (shape.Touches(v[j]))
                    {
                        v[j] = shape.Move(v[j]);
                        any = true;
                    }
                }
                if (any)
                {
                    m.vertices = v;
                    m.RecalculateBounds();
                }
            }
        }
    }

    // The bones and guts under the blow are squashed with it (worked out off the main thread).
    private void SquashInside(GoreSection section, CrushShape shape)
    {
        using (CrushInsideMark.Auto())
        {
            if (!shape.ok)
            {
                return;
            }
            PutSquashes(true);   // one squash on another: the last one first
            for (int i = breakable.Count - 1; i >= 0; i--)
            {
                Broken b = breakable[i];
                if (b == null || b.filter == null || b.whole == null)
                {
                    continue;
                }
                if (!shape.Near(BoneBounds(b.whole)) || !b.whole.isReadable)
                {
                    continue;
                }
                BoneShape known = ShapeOf(b.whole);
                if (known == null || known.at == null || known.corners == null)
                {
                    continue;
                }
                Vector3[] at = known.at;
                Vector3[] faces = known.faces;
                int[] corners = known.corners;
                CrushShape sh = shape;
                squashing.Add((b, Task.Run(() => Squash(at, faces, corners, known, sh))));
            }
        }
    }

    private static Squashed Squash(Vector3[] at, Vector3[] faces, int[] corners, BoneShape known, CrushShape shape)
    {
        using (CrushSquashMark.Auto())
        {
            Squashed s = new Squashed();
            int n = at.Length;
            s.at = new Vector3[n];
            s.faces = new Vector3[n];
            bool hasFaces = faces != null && faces.Length == n;
            Bounds box = new Bounds(n > 0 ? shape.Move(at[0]) : Vector3.zero, Vector3.zero);
            for (int i = 0; i < n; i++)
            {
                Vector3 p = at[i];
                Vector3 q = shape.Move(p);
                s.at[i] = q;
                s.faces[i] = hasFaces ? shape.Facing(p, faces[i]) : Vector3.up;
                box.Encapsulate(q);
            }
            s.box = box;
            if (known != null && known.point != null && known.point.Length == n && known.across != null && known.corners == corners)
            {
                // the same mesh moved: what's welded and what's next to what stays as it was
                BoneShape b = new BoneShape();
                b.at = s.at;
                b.faces = s.faces;
                b.corners = corners;
                b.bounds = box;
                b.point = known.point;
                b.points = known.points;
                b.across = known.across;
                int tris = corners.Length / 3;
                b.middles = new Vector3[tris];
                for (int t = 0; t < tris; t++)
                {
                    b.middles[t] = (s.at[corners[t * 3]] + s.at[corners[t * 3 + 1]] + s.at[corners[t * 3 + 2]]) / 3f;
                }
                s.shape = b;
            }
            else
            {
                s.shape = ShapeFrom(s.at, s.faces, corners, box);
            }
            return s;
        }
    }

    // A squashed piece goes in: its whole mesh is the squashed one from now on (broken again from it,
    // when it's showing or on its way).
    private void PutSquashed(Broken b, Squashed s)
    {
        if (b == null || b.filter == null || b.whole == null || s == null || s.shape == null)
        {
            return;
        }
        Mesh old = b.whole;
        if (s.at.Length != old.vertexCount)
        {
            return;
        }
        Mesh m = UnityEngine.Object.Instantiate<Mesh>(old);
        m.name = old.name;
        m.vertices = s.at;
        m.normals = s.faces;
        m.bounds = s.box;
        lock (boneShapes)
        {
            boneShapes[m] = s.shape;
        }
        crushedInside.Add(m);
        CrushedToo(m);
        Mesh first;
        squashedFrom[m] = squashedFrom.TryGetValue(old, out first) && first != null ? first : old;
        squashedFrom.Remove(old);
        bool wasBreaking = false;
        if (breaking != null)
        {
            foreach (var x in breaking)
            {
                wasBreaking |= x.b == b;
            }
        }
        b.whole = m;
        b.version++;
        if (old != m && crushedInside.Remove(old))
        {
            Forget(old);
            UnityEngine.Object.Destroy(old);
        }
        if (b.left != null || wasBreaking || toBreak.Contains(b))
        {
            if (KillCam.Local == null)
            {
                toBreak.Remove(b);
                Break(b);
            }
            else
            {
                toBreak.Add(b);
                if (!busy.Contains(this))
                {
                    busy.Add(this);
                }
            }
        }
    }

    // The squashes worked out so far go in (all of them, waiting: wait).
    private void PutSquashes(bool wait)
    {
        for (int i = 0; i < squashing.Count; i++)
        {
            var x = squashing[i];
            if (!x.made.IsCompleted && !wait)
            {
                continue;
            }
            squashing.RemoveAt(i);
            i--;
            try
            {
                x.made.Wait();
            }
            catch (Exception e)
            {
                Debug.LogException(e);
                continue;
            }
            if (x.made.IsFaulted || x.made.IsCanceled)
            {
                continue;
            }
            PutSquashed(x.b, x.made.Result);
        }
    }

    // The skin's own mesh to dent (made the first time, kept after; the same mesh another body shares
    // is never dented).
    private Mesh OwnCrushed(SkinnedMeshRenderer s, Mesh was)
    {
        Mesh own;
        if (crushedSkins.TryGetValue(s, out own) && own != null && own == was)
        {
            return own;
        }
        if (own != null)
        {
            // what was crushed on it before isn't drawn there any more (something else is)
            LetCrushedGo(own, s);
        }
        own = UnityEngine.Object.Instantiate<Mesh>(was);
        own.name = was.name;
        Bounds kept = s.localBounds;
        s.sharedMesh = own;
        s.localBounds = kept;
        crushedSkins[s] = own;
        CrushedToo(own);
        return own;
    }

    // Dents one skin under the blow: true when any of it moved.
    private bool Dent(SkinnedMeshRenderer skin, CrushShape shape)
    {
        Mesh mesh = skin.sharedMesh;
        Vector3[] at = Vertices(mesh);
        Vector3[] faces = Normals(mesh);
        if (at == null || at.Length == 0)
        {
            return false;
        }
        bool hasFaces = faces != null && faces.Length == at.Length;
        Vector3[] moved = null;
        Vector3[] turned = null;
        for (int i = 0; i < at.Length; i++)
        {
            if (!shape.Touches(at[i]))
            {
                continue;
            }
            if (moved == null)
            {
                moved = (Vector3[])at.Clone();
                turned = hasFaces ? (Vector3[])faces.Clone() : null;
            }
            moved[i] = shape.Move(at[i]);
            if (turned != null)
            {
                turned[i] = shape.Facing(at[i], faces[i]);
            }
        }
        if (moved == null)
        {
            return false;
        }
        Mesh own = OwnCrushed(skin, mesh);
        own.vertices = moved;
        if (turned != null)
        {
            own.normals = turned;
        }
        own.RecalculateBounds();
        vertices[own] = moved;
        if (turned != null)
        {
            normals[own] = turned;
        }
        boxes.Remove(own);
        return true;
    }

    // A skin that can be dented: shown, not torn off, its mesh readable.
    private bool Dentable(SkinnedMeshRenderer skin)
    {
        if (skin == null || skin.sharedMesh == null || !skin.sharedMesh.isReadable)
        {
            return false;
        }
        if (!skin.enabled || !skin.gameObject.activeInHierarchy || TornSkin(skin))
        {
            return false;
        }
        return skin.sharedMesh.vertexCount > 0;
    }

    // The section's own skin (the legs are the torso's).
    private SkinnedMeshRenderer CrushSkin(GoreSection section)
    {
        string name = section == GoreSection.Head ? "Head"
            : section == GoreSection.ArmL ? "ArmL"
            : section == GoreSection.ArmR ? "ArmR"
            : "Torso";
        for (int i = 0; i < skins.Length; i++)
        {
            SkinnedMeshRenderer s = skins[i];
            if (s != null && s.name.EndsWith(name) && Dentable(s))
            {
                return s;
            }
        }
        return null;
    }

    private static bool SectionOfSkin(SkinnedMeshRenderer skin, out GoreSection section)
    {
        string n = skin.name;
        section = GoreSection.Torso;
        if (n.EndsWith("Head")) { section = GoreSection.Head; return true; }
        if (n.EndsWith("Torso")) { section = GoreSection.Torso; return true; }
        if (n.EndsWith("ArmL")) { section = GoreSection.ArmL; return true; }
        if (n.EndsWith("ArmR")) { section = GoreSection.ArmR; return true; }
        return false;
    }

    private static float RadiusFor(GoreSection section)
    {
        switch (section)
        {
            case GoreSection.Head: return CrushRadius * 1.1f;
            case GoreSection.Torso: return CrushRadius * 1.2f;
            case GoreSection.ArmL:
            case GoreSection.ArmR: return CrushRadius * 0.75f;
        }
        return CrushRadius * 0.9f;
    }

    // The shape a blow left (anchored where it landed: the same dent).
    private static CrushShape BlowShape(Blow blow)
    {
        CrushShape s = default(CrushShape);
        float depth = blow.into.magnitude;
        if (depth < 1e-5f)
        {
            return s;
        }
        s.ok = true;
        s.point = blow.landed;
        s.way = blow.into / depth;
        s.radius = blow.radius;
        s.tmin = 0f;
        s.floor = depth;
        return s;
    }

    // A rest-pose point and way on the section in the world now.
    private bool CrushWorld(GoreSection section, Vector3 body, Vector3 bodyWay, out Vector3 world, out Vector3 worldWay)
    {
        world = body;
        worldWay = bodyWay;
        GoreSection s = section > GoreSection.ArmR ? GoreSection.Torso : section;
        if (fitted == null)
        {
            if (!bones.ContainsKey("spine"))
            {
                return false;
            }
            if (s == GoreSection.ArmL || s == GoreSection.ArmR)
            {
                string sfx = s == GoreSection.ArmL ? "_L" : "_R";
                if (!bones.ContainsKey("upperarm" + sfx) || !bones.ContainsKey("lowerarm" + sfx))
                {
                    s = GoreSection.Torso;
                }
            }
        }
        (Transform bone, Matrix4x4 bind) b;
        try
        {
            b = BoneOf(s, body);
        }
        catch (KeyNotFoundException)
        {
            return false;
        }
        if (b.bone == null)
        {
            return false;
        }
        world = b.bone.TransformPoint(b.bind.MultiplyPoint3x4(body));
        Vector3 w = b.bone.TransformDirection(b.bind.MultiplyVector(bodyWay));
        worldWay = w.sqrMagnitude > 1e-12f ? w.normalized : Vector3.up;
        return true;
    }

    // Skins put back whole since (a reset body): what was crushed on them goes.
    private void TidyCrushed()
    {
        if (crushedSkins.Count == 0)
        {
            return;
        }
        List<SkinnedMeshRenderer> gone = null;
        foreach (KeyValuePair<SkinnedMeshRenderer, Mesh> kv in crushedSkins)
        {
            if (kv.Key == null || kv.Value == null || kv.Key.sharedMesh != kv.Value)
            {
                if (gone == null)
                {
                    gone = new List<SkinnedMeshRenderer>();
                }
                gone.Add(kv.Key);
            }
        }
        if (gone == null)
        {
            return;
        }
        foreach (SkinnedMeshRenderer s in gone)
        {
            Mesh m = crushedSkins[s];
            crushedSkins.Remove(s);
            LetCrushedGo(m, null);
        }
        Array.Clear(crushedFrom, 0, crushedFrom.Length);
        Array.Clear(crushedBy, 0, crushedBy.Length);
    }

    // Done with a crushed mesh: destroyed, unless something else still draws it (a body or a torn arm
    // that took it).
    private static void LetCrushedGo(Mesh m, SkinnedMeshRenderer mine)
    {
        if (m == null)
        {
            return;
        }
        SkinnedMeshRenderer[] all = UnityEngine.Object.FindObjectsByType<SkinnedMeshRenderer>(FindObjectsInactive.Include, FindObjectsSortMode.None);
        for (int i = 0; i < all.Length; i++)
        {
            if (all[i] != null && all[i] != mine && all[i].sharedMesh == m)
            {
                return;   // still drawn there: it's theirs now (still crushed)
            }
        }
        Forget(m);
        UnityEngine.Object.Destroy(m);
    }

    // What's known about a mesh goes (it's going).
    private static void Forget(Mesh m)
    {
        if (m == null)
        {
            return;
        }
        vertices.Remove(m);
        normals.Remove(m);
        skinPoints.Remove(m);
        skinTriangles.Remove(m);
        boneWeights.Remove(m);
        boxes.Remove(m);
        carrying.Remove(m);
        lock (boneShapes)
        {
            boneShapes.Remove(m);
        }
        crushedMeshes.Remove(m);
    }

    // Everything crushed here goes (the body's going or put back whole). Safe to call again.
    private void ForgetCrushed()
    {
        squashing.Clear();
        foreach (KeyValuePair<SkinnedMeshRenderer, Mesh> kv in crushedSkins)
        {
            SkinnedMeshRenderer s = kv.Key;
            Mesh m = kv.Value;
            if (s != null && m != null && s.sharedMesh == m)
            {
                // back to the whole skin when it's known
                foreach (var w in whole)
                {
                    if (w.skin == s && w.mesh != null)
                    {
                        s.sharedMesh = Carrying(w.mesh);
                        break;
                    }
                }
            }
            LetCrushedGo(m, s);
        }
        crushedSkins.Clear();
        foreach (Mesh m in crushedInside)
        {
            if (m == null)
            {
                continue;
            }
            Mesh first;
            squashedFrom.TryGetValue(m, out first);
            foreach (Broken b in breakable)
            {
                if (b != null && b.whole == m)
                {
                    // whole again: the piece it was made from
                    b.whole = first;
                    b.version++;
                }
            }
            Forget(m);
            UnityEngine.Object.Destroy(m);
        }
        crushedInside.Clear();
        squashedFrom.Clear();
        breakable.RemoveAll(b => b == null || b.whole == null);
        Array.Clear(crushedFrom, 0, crushedFrom.Length);
        Array.Clear(crushedBy, 0, crushedBy.Length);
    }

    // A bone piece's box (rest pose), from its shape when it's known.
    private static Bounds BoneBounds(Mesh m)
    {
        if (m == null)
        {
            return default(Bounds);
        }
        BoneShape known;
        lock (boneShapes)
        {
            boneShapes.TryGetValue(m, out known);
        }
        if (known != null)
        {
            return known.bounds;
        }
        Bounds b;
        if (boxes.TryGetValue(m, out b))
        {
            return b;
        }
        return m.bounds;
    }

    // A bone shape from points, normals and triangles (as Shaped makes one, not kept for a mesh).
    private static BoneShape ShapeFrom(Vector3[] at, Vector3[] faces, int[] corners, Bounds bounds)
    {
        BoneShape shape = new BoneShape();
        shape.at = at;
        shape.faces = faces;
        shape.corners = corners;
        shape.bounds = bounds;
        shape.point = new int[at.Length];
        Dictionary<Vector3Int, int> weld = new Dictionary<Vector3Int, int>();
        for (int i = 0; i < at.Length; i++)
        {
            Vector3Int key = new Vector3Int((int)Math.Round(at[i].x * 50000f), (int)Math.Round(at[i].y * 50000f), (int)Math.Round(at[i].z * 50000f));
            int id;
            if (!weld.TryGetValue(key, out id))
            {
                id = weld.Count;
                weld[key] = id;
            }
            shape.point[i] = id;
        }
        shape.points = weld.Count;
        int tris = corners.Length / 3;
        shape.middles = new Vector3[tris];
        shape.across = new int[tris * 3];
        Dictionary<long, int> open = new Dictionary<long, int>();
        for (int t = 0; t < tris; t++)
        {
            shape.middles[t] = (at[corners[t * 3]] + at[corners[t * 3 + 1]] + at[corners[t * 3 + 2]]) / 3f;
            for (int e = 0; e < 3; e++)
            {
                int k = t * 3 + e;
                int p1 = shape.point[corners[k]];
                int p2 = shape.point[corners[t * 3 + (e == 2 ? 0 : e + 1)]];
                long key = ((long)Mathf.Min(p1, p2) << 32) | (uint)Mathf.Max(p1, p2);
                shape.across[k] = -1;
                int other;
                if (open.TryGetValue(key, out other))
                {
                    shape.across[k] = other / 3;
                    shape.across[other] = t;
                    open.Remove(key);
                }
                else
                {
                    open[key] = k;
                }
            }
        }
        return shape;
    }
}
