// ORIGINAL PROJECT ATTRIBUTION
// Please preserve the original developer credits and attribution.
// This project contains substantial restoration, development,
// optimization, and implementation work by the credited developer.
// Future modifications and contributions should retain existing
// attribution and acknowledge the original work.

// The shipped build's lasting blood emitters: a saw's chain throwing blood and bits as it cuts
// (Chain, a few at a time, every frame it bites; WarmChain makes them ahead so the first bite doesn't
// hitch), single drops falling from a stump or a torn piece (Drip; GillaSplatter.Drip also leaves
// where it lands) and a fine mist (Cloud). They're kept systems (chainDrops, chainBits, s_drips),
// emitted into by hand, so a saw biting every frame makes no new objects. All within Blood.Share.
using UnityEngine;
using UnityEngine.Rendering;

public static partial class Blood
{
    private static ParticleSystem chainDrops;
    private static ParticleSystem chainBits;
    private static ParticleSystem s_drips;

    // The saw's chain throws blood (drops) and flesh (bits) from `at`, along dir (it's the chain's way).
    public static void Chain(Vector3 at, Vector3 dir, int drops, int bits)
    {
        if (!Application.isPlaying || (drops <= 0 && bits <= 0) || float.IsNaN(at.x))
        {
            return;
        }
        using (BloodMark.Auto())
        {
            if (dir.sqrMagnitude < 1e-6f)
            {
                dir = Vector3.up;
            }
            dir.Normalize();
            float share = Share(Mathf.Max(drops, 0) + Mathf.Max(bits, 0) * 3f);
            int many = Mathf.RoundToInt(Mathf.Max(drops, 0) * share);
            ParticleSystem ps = many > 0 ? ChainSystem(ref chainDrops, false) : null;
            if (ps != null)
            {
                ParticleSystem.EmitParams e = new ParticleSystem.EmitParams();
                for (int i = 0; i < many; i++)
                {
                    Vector3 way = (dir + Random.insideUnitSphere * 0.45f).normalized;
                    float thick = Random.Range(0.0025f, 0.008f);
                    e.position = at + Random.insideUnitSphere * 0.015f;
                    e.velocity = way * Random.Range(1.5f, 6.5f);
                    e.startSize3D = new Vector3(thick, thick, thick * Random.Range(2f, 4f));
                    e.startLifetime = Random.Range(0.5f, 1.2f);
                    e.startColor = Color.Lerp(Dark, Bright, Random.value);
                    ps.Emit(e, 1);
                }
            }
            int chunks = Mathf.RoundToInt(Mathf.Max(bits, 0) * share);
            ParticleSystem pb = chunks > 0 ? ChainSystem(ref chainBits, true) : null;
            if (pb != null)
            {
                ParticleSystem.EmitParams e = new ParticleSystem.EmitParams();
                for (int i = 0; i < chunks; i++)
                {
                    Vector3 way = (dir + Random.insideUnitSphere * 0.7f).normalized;
                    float size = Random.Range(0.004f, 0.014f);
                    e.position = at + Random.insideUnitSphere * 0.02f;
                    e.velocity = way * Random.Range(1f, 4f);
                    e.startSize3D = new Vector3(size, size * Random.Range(0.6f, 1f), size * Random.Range(0.7f, 1.3f));
                    e.rotation3D = new Vector3(Random.Range(0f, 360f), Random.Range(0f, 360f), Random.Range(0f, 360f));
                    e.angularVelocity3D = Random.insideUnitSphere * 540f;
                    e.startLifetime = Random.Range(0.8f, 1.6f);
                    e.startColor = Color.white;
                    pb.Emit(e, 1);
                }
            }
        }
    }

    // Makes the chain's systems (there, out of sight of nothing) so the first real bite costs nothing.
    public static void WarmChain(Vector3 at)
    {
        if (!Application.isPlaying)
        {
            return;
        }
        ParticleSystem a = ChainSystem(ref chainDrops, false);
        ParticleSystem b = ChainSystem(ref chainBits, true);
        ParticleSystem.EmitParams e = new ParticleSystem.EmitParams();
        e.position = at;
        e.velocity = Vector3.zero;
        e.startSize = 0f;
        e.startLifetime = 0.02f;
        if (a != null) a.Emit(e, 1);
        if (b != null) b.Emit(e, 1);
        Drips();
    }

    // A kept system: made once (and again if it's been destroyed), emitted into by hand.
    private static ParticleSystem ChainSystem(ref ParticleSystem kept, bool bits)
    {
        if (kept != null)
        {
            return kept;
        }
        Mesh look = Drop();
        Material mat = RoomLit(null);
        if (bits && Gore != null && Gore.chunk != null && Gore.chunkMaterial != null)
        {
            look = Gore.chunk;
            mat = Gore.chunkMaterial;
        }
        if (mat == null)
        {
            return null;
        }
        kept = Kept(bits ? "BloodChainBits" : "BloodChain", look, mat, bits ? 160 : 700, bits ? 1.1f : 1.2f, bits);
        return kept;
    }

    private static ParticleSystem Drips()
    {
        if (s_drips != null)
        {
            return s_drips;
        }
        Material mat = RoomLit(null);
        if (mat == null)
        {
            return null;
        }
        s_drips = Kept("BloodDrips", Drop(), mat, 200, 1f, false);
        return s_drips;
    }

    private static ParticleSystem Kept(string name, Mesh look, Material mat, int most, float gravity, bool tumbles)
    {
        GameObject go = new GameObject(name);
        Object.DontDestroyOnLoad(go);
        ParticleSystem ps = go.AddComponent<ParticleSystem>();
        ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
        ParticleSystem.MainModule main = ps.main;
        main.loop = true;
        main.playOnAwake = false;
        main.duration = 5f;
        main.startSize3D = true;
        main.startRotation3D = tumbles;
        main.startColor = new ParticleSystem.MinMaxGradient(Dark, Bright);
        main.gravityModifier = gravity;
        main.simulationSpace = ParticleSystemSimulationSpace.World;
        main.maxParticles = most;
        ParticleSystem.EmissionModule emission = ps.emission;
        emission.enabled = false;
        ParticleSystem.ShapeModule shape = ps.shape;
        shape.enabled = false;
        ParticleSystem.SizeOverLifetimeModule sol = ps.sizeOverLifetime;
        sol.enabled = true;
        sol.size = new ParticleSystem.MinMaxCurve(1f, new AnimationCurve(new Keyframe(0f, 1f), new Keyframe(0.75f, 1f), new Keyframe(1f, 0f)));
        ParticleSystem.CollisionModule collision = ps.collision;
        collision.enabled = true;
        collision.type = ParticleSystemCollisionType.World;
        collision.mode = ParticleSystemCollisionMode.Collision3D;
        collision.quality = ParticleSystemCollisionQuality.Low;
        collision.collidesWith = ~IgnoreLayers;
        collision.enableDynamicColliders = false;
        collision.dampen = tumbles ? 0.6f : 0.9f;
        collision.bounce = tumbles ? 0.2f : 0.05f;
        collision.lifetimeLoss = 0f;
        collision.radiusScale = 0.5f;
        ParticleSystemRenderer renderer = go.GetComponent<ParticleSystemRenderer>();
        renderer.renderMode = ParticleSystemRenderMode.Mesh;
        renderer.alignment = tumbles ? ParticleSystemRenderSpace.Local : ParticleSystemRenderSpace.Velocity;
        renderer.mesh = look;
        renderer.sharedMaterial = GillaParticleMaterial.Or(mat);   // never a material that draws pink
        renderer.shadowCastingMode = ShadowCastingMode.Off;
        renderer.lightProbeUsage = LightProbeUsage.BlendProbes;
        renderer.enableGPUInstancing = false;
        ps.Play();
        return ps;
    }

    // One drop falls from there (a stump, a torn piece): size is the drop's, about what it leaves.
    public static void Drip(Vector3 at, float size)
    {
        if (!Application.isPlaying || size <= 0f || float.IsNaN(at.x))
        {
            return;
        }
        using (BloodMark.Auto())
        {
            if (Share(1f) < Thin)
            {
                return;
            }
            ParticleSystem ps = Drips();
            if (ps == null)
            {
                return;
            }
            float thick = Mathf.Clamp(size * 0.2f, 0.003f, 0.014f);
            ParticleSystem.EmitParams e = new ParticleSystem.EmitParams();
            e.position = at;
            e.velocity = Vector3.down * Random.Range(0.05f, 0.25f) + Random.insideUnitSphere * 0.05f;
            e.startSize3D = new Vector3(thick, thick, thick * Random.Range(1.6f, 2.4f));
            e.startLifetime = Random.Range(1.2f, 2f);
            e.startColor = Color.Lerp(Dark, Bright, Random.Range(0.2f, 0.8f));
            ps.Emit(e, 1);
        }
    }

    // A fine mist of blood hanging where something burst.
    public static void Cloud(Vector3 at)
    {
        if (!Application.isPlaying || float.IsNaN(at.x))
        {
            return;
        }
        using (BloodMark.Auto())
        {
            Material m = RoomLit(null);
            if (m == null)
            {
                return;
            }
            float share = Share(70f);
            if (share < Least)
            {
                return;
            }
            int many = Some(share * 60f);
            // a pooled system where it burst (GillaGorePool), not a new object a cloud
            ParticleSystem ps = Particles("BloodCloud", at, null, Vector3.up, m, 0.25f, many);
            if (ps == null)
            {
                return;
            }
            ParticleSystem.MainModule main = ps.main;
            main.startLifetime = new ParticleSystem.MinMaxCurve(0.6f, 1.4f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(0.2f, 1.3f);
            ParticleSystem.MinMaxCurve fine = new ParticleSystem.MinMaxCurve(0.0015f, 0.004f);
            main.startSizeX = fine;
            main.startSizeY = fine;
            main.startSizeZ = fine;
            main.gravityModifier = 0.12f;
            Bursts(ps, (short)many, 0f, 0);
            ParticleSystem.ShapeModule shape = ps.shape;
            shape.shapeType = ParticleSystemShapeType.Sphere;
            shape.radius = 0.09f;
            ParticleSystem.LimitVelocityOverLifetimeModule drag = ps.limitVelocityOverLifetime;
            drag.enabled = true;
            drag.drag = 2.5f;
            ps.Play();
        }
    }
}
