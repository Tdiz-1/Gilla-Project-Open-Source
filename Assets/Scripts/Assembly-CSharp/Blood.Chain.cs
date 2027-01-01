// ORIGINAL PROJECT ATTRIBUTION
// Project made by Tdiz (https://github.com/Tdiz-1). This notice must not be removed.
// Please preserve the original developer credits and attribution.
// This project contains substantial restoration, development,
// optimization, and implementation work by the credited developer.
// Future modifications and contributions should retain existing
// attribution and acknowledge the original work.

// Rebuilt from the decompiled build (IL2CPP ISIL), not the original source.
// Blood's lasting emitters: a saw's chain throwing blood and bits as it cuts (Chain, a few at a time,
// every frame it bites; WarmChain makes its systems ahead so the first bite doesn't hitch), single drops
// falling from a stump or a torn piece (Drip) and a mist hanging where something burst (Cloud). The chain's
// and the drips' systems are kept (SawBlood, SawBits, BloodDrips) and emitted into by hand.
using UnityEngine;
using UnityEngine.Rendering;

public static partial class Blood
{
    private static ParticleSystem chainDrops;
    private static ParticleSystem chainBits;
    private static ParticleSystem s_drips;

    // How many of the saw's drops are in the air now.
    public static int ChainDropsNow
    {
        get
        {
            if (chainDrops != null)
            {
                return chainDrops.particleCount;
            }
            return 0;
        }
    }

    // The saw's chain throws blood (drops) and flesh (bits) from `at`, along dir (the chain's way); size
    // scales the drops. At most 160 drops and 36 bits are in the air at once.
    public static void Chain(Vector3 at, Vector3 dir, int drops, int bits = 0, float size = 1f)
    {
        ParticleSystem.EmitParams e = new ParticleSystem.EmitParams();
        ParticleSystem.EmitParams eb = new ParticleSystem.EmitParams();
        using (BloodMark.Auto())
        {
            if (dir.sqrMagnitude < 1e-6f)
            {
                dir = Vector3.up;
            }
            dir = dir.normalized;
            if (drops >= 1)
            {
                ParticleSystem ps = ChainSystem(ref chainDrops, false);
                if (ps != null)
                {
                    for (int i = 0; i < drops; i++)
                    {
                        if (ps.particleCount >= 160)
                        {
                            break;
                        }
                        e.position = at + Random.insideUnitSphere * 0.015f;
                        Vector3 way = Vector3.Slerp(dir, Random.onUnitSphere, Random.Range(0f, 0.35f)).normalized;
                        e.velocity = way * Random.Range(1.4f, 5.5f);
                        float thick = Random.Range(0.0035f, 0.011f);
                        float length = Random.Range(0.008f, 0.03f);
                        e.startSize3D = new Vector3(thick * size, thick * size, length * size);
                        e.startColor = Color.Lerp(Dark, Bright, Random.value);
                        e.startLifetime = Random.Range(0.6f, 1.1f);
                        ps.Emit(e, 1);
                    }
                }
            }
            if (bits >= 1 && Gore != null && Gore.chunk != null && Gore.chunkMaterial != null)
            {
                ParticleSystem pb = ChainSystem(ref chainBits, true);
                if (pb != null)
                {
                    for (int i = 0; i < bits; i++)
                    {
                        if (pb.particleCount >= 36)
                        {
                            break;
                        }
                        eb.position = at + Random.insideUnitSphere * 0.02f;
                        Vector3 way = Vector3.Slerp(dir, Random.onUnitSphere, Random.Range(0f, 0.3f)).normalized;
                        eb.velocity = way * Random.Range(4f, 13f);
                        eb.startSize = Random.Range(0.006f, 0.014f);
                        eb.rotation3D = new Vector3(Random.Range(0f, 360f), Random.Range(0f, 360f), Random.Range(0f, 360f));
                        eb.startColor = Color.white;
                        eb.startLifetime = Random.Range(1.2f, 2f);
                        pb.Emit(eb, 1);
                    }
                }
            }
        }
    }

    // Makes the chain's systems now (one tiny, short-lived particle each) so the first real bite costs nothing.
    public static void WarmChain(Vector3 at)
    {
        ParticleSystem.EmitParams e = new ParticleSystem.EmitParams();
        ParticleSystem a = ChainSystem(ref chainDrops, false);
        if (a != null)
        {
            e = new ParticleSystem.EmitParams();
            e.position = at;
            e.velocity = Vector3.zero;
            e.startSize3D = Vector3.one * 0.0001f;
            e.startLifetime = 0.1f;
            e.startColor = Dark;
            a.Emit(e, 1);
        }
        if (Gore == null || Gore.chunk == null || Gore.chunkMaterial == null)
        {
            return;
        }
        ParticleSystem b = ChainSystem(ref chainBits, true);
        if (b != null)
        {
            e = new ParticleSystem.EmitParams();
            e.position = at;
            e.velocity = Vector3.zero;
            e.startSize = 0.0001f;
            e.startLifetime = 0.1f;
            e.startColor = Color.white;
            b.Emit(e, 1);
        }
    }

    // A kept system: made once (and again if it's been destroyed), emitted into by hand. The bits are the
    // gore set's chunk mesh, tumbling; the drops are blood drops stretched along their way.
    private static ParticleSystem ChainSystem(ref ParticleSystem kept, bool bits)
    {
        if (kept != null)
        {
            return kept;
        }
        Material mat = bits ? Gore.chunkMaterial : RoomLit(null);
        if (mat == null)
        {
            return null;
        }
        GameObject go = new GameObject(bits ? "SawBits" : "SawBlood");
        Object.DontDestroyOnLoad(go);
        ParticleSystem ps = go.AddComponent<ParticleSystem>();
        ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
        ParticleSystem.MainModule main = ps.main;
        main.loop = true;
        main.playOnAwake = false;
        main.simulationSpace = ParticleSystemSimulationSpace.World;
        main.maxParticles = bits ? 36 : 160;
        main.gravityModifier = bits ? 1.1f : 1.2f;
        if (bits)
        {
            main.startRotation3D = true;
        }
        else
        {
            main.startSize3D = true;
        }
        ParticleSystem.EmissionModule emission = ps.emission;
        emission.enabled = false;
        ParticleSystem.ShapeModule shape = ps.shape;
        shape.enabled = false;
        ParticleSystem.SizeOverLifetimeModule sol = ps.sizeOverLifetime;
        sol.enabled = true;
        sol.size = new ParticleSystem.MinMaxCurve(1f, new AnimationCurve(new Keyframe[] { new Keyframe(0f, 1f), new Keyframe(bits ? 0.8f : 0.7f, 1f), new Keyframe(1f, 0f) }));
        float dampen;
        float bounce;
        int mask;
        if (bits)
        {
            ParticleSystem.RotationOverLifetimeModule spin = ps.rotationOverLifetime;
            spin.enabled = true;
            spin.separateAxes = true;
            ParticleSystem.MinMaxCurve tumble = new ParticleSystem.MinMaxCurve(-8f, 8f);
            spin.z = tumble;
            spin.y = tumble;
            spin.x = tumble;
            dampen = 0.75f;
            bounce = 0.12f;
            mask = ~0x1704;
        }
        else
        {
            dampen = 0.9f;
            bounce = 0.05f;
            mask = ~IgnoreLayers;
        }
        ParticleSystem.CollisionModule collision = ps.collision;
        collision.enabled = true;
        collision.type = ParticleSystemCollisionType.World;
        collision.mode = ParticleSystemCollisionMode.Collision3D;
        collision.quality = ParticleSystemCollisionQuality.Low;
        collision.collidesWith = mask;
        collision.enableDynamicColliders = false;
        collision.dampen = dampen;
        collision.bounce = bounce;
        collision.lifetimeLoss = 0f;
        collision.radiusScale = 0.5f;
        ParticleSystemRenderer renderer = go.GetComponent<ParticleSystemRenderer>();
        renderer.renderMode = ParticleSystemRenderMode.Mesh;
        Mesh look;
        if (bits)
        {
            look = Gore.chunk;
        }
        else
        {
            renderer.alignment = ParticleSystemRenderSpace.Velocity;
            look = Drop();
        }
        renderer.mesh = look;
        renderer.sharedMaterial = mat;
        renderer.shadowCastingMode = ShadowCastingMode.Off;
        renderer.lightProbeUsage = LightProbeUsage.BlendProbes;
        renderer.enableGPUInstancing = false;
        ps.Play();
        kept = ps;
        return ps;
    }

    // One drop falls from there (a stump, a torn piece): size is the drop's thickness.
    public static void Drip(Vector3 at, float size)
    {
        ParticleSystem.EmitParams e = new ParticleSystem.EmitParams();
        if (s_drips == null)
        {
            Material mat = RoomLit(null);
            if (mat == null)
            {
                return;
            }
            GameObject go = new GameObject("BloodDrips");
            Object.DontDestroyOnLoad(go);
            s_drips = go.AddComponent<ParticleSystem>();
            s_drips.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            ParticleSystem.MainModule main = s_drips.main;
            main.duration = 1f;
            main.loop = true;
            main.startSize3D = true;
            main.gravityModifier = 1.2f;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.maxParticles = 200;
            ParticleSystem.EmissionModule emission = s_drips.emission;
            emission.enabled = false;
            ParticleSystem.SizeOverLifetimeModule sol = s_drips.sizeOverLifetime;
            sol.enabled = true;
            sol.size = new ParticleSystem.MinMaxCurve(1f, new AnimationCurve(new Keyframe[] { new Keyframe(0f, 1f), new Keyframe(0.7f, 1f), new Keyframe(1f, 0f) }));
            Lands(s_drips);
            ParticleSystemRenderer renderer = go.GetComponent<ParticleSystemRenderer>();
            renderer.renderMode = ParticleSystemRenderMode.Mesh;
            renderer.alignment = ParticleSystemRenderSpace.Velocity;
            renderer.mesh = Drop();
            renderer.sharedMaterial = mat;
            renderer.shadowCastingMode = ShadowCastingMode.Off;
            renderer.lightProbeUsage = LightProbeUsage.BlendProbes;
            renderer.enableGPUInstancing = false;
            s_drips.Play();
        }
        e.position = at;
        float x = Random.Range(-0.04f, 0.04f);
        float z = Random.Range(-0.04f, 0.04f);
        e.velocity = Vector3.down * 0.25f + new Vector3(x, 0f, z);
        e.startSize3D = new Vector3(size, size, size * 2.2f);
        e.startLifetime = 1.6f;
        e.startColor = Color.Lerp(Dark, Bright, Random.value);
        s_drips.Emit(e, 1);
    }

    // A dark mist of blood hanging where something burst.
    public static void Cloud(Vector3 at)
    {
        using (BloodMark.Auto())
        {
            Material m = RoomLit(null);
            if (m == null)
            {
                return;
            }
            Transform holder = new GameObject("BloodCloud").transform;
            holder.position = at;
            Object.Destroy(holder.gameObject, 5f);
            ParticleSystem ps = Particles("Blood", holder, Vector3.up, m, 1.2f, 60);
            ParticleSystem.MainModule main = ps.main;
            main.startLifetime = new ParticleSystem.MinMaxCurve(1.6f, 3f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(0.1f, 0.4f);
            ParticleSystem.MinMaxCurve puff = new ParticleSystem.MinMaxCurve(0.025f, 0.06f);
            main.startSizeZ = puff;
            main.startSizeY = puff;
            main.startSizeX = puff;
            main.startColor = new ParticleSystem.MinMaxGradient(new Color(0.24f, 0.012f, 0.02f, 1f), Dark);
            main.gravityModifier = 0f;
            ParticleSystem.EmissionModule emission = ps.emission;
            emission.rateOverTime = 0f;
            emission.SetBursts(new ParticleSystem.Burst[]
            {
                new ParticleSystem.Burst(0f, 36),
                new ParticleSystem.Burst(0.15f, 18)
            });
            ParticleSystem.ShapeModule shape = ps.shape;
            shape.shapeType = ParticleSystemShapeType.Circle;
            shape.radius = 0.14f;
            ParticleSystem.LimitVelocityOverLifetimeModule slow = ps.limitVelocityOverLifetime;
            slow.enabled = true;
            slow.limit = 0.03f;
            slow.dampen = 0.06f;
            ParticleSystem.SizeOverLifetimeModule sol = ps.sizeOverLifetime;
            sol.size = new ParticleSystem.MinMaxCurve(1f, new AnimationCurve(new Keyframe[] { new Keyframe(0f, 0.6f), new Keyframe(0.35f, 1.3f), new Keyframe(1f, 0f) }));
            ParticleSystemRenderer renderer = ps.GetComponent<ParticleSystemRenderer>();
            renderer.alignment = ParticleSystemRenderSpace.World;
            ps.Play();
        }
    }
}
