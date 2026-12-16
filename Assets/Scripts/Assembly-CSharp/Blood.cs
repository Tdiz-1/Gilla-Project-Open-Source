// ORIGINAL PROJECT ATTRIBUTION
// Please preserve the original developer credits and attribution.
// This project contains substantial restoration, development,
// optimization, and implementation work by the credited developer.
// Future modifications and contributions should retain existing
// attribution and acknowledge the original work.

// Reconstructed from the IL2CPP build (decompiled, not the original source).
// Every burst, spray and punch takes its particle systems from GillaGorePool (used again, not made and
// destroyed each hit), with its curves made once; a missing material draws the plain particle one, never pink.
using System;
using System.Collections.Generic;
using Unity.Profiling;
using UnityEngine;
using UnityEngine.Rendering;

public static partial class Blood
{
    private static Mesh s_drop;
    private static GillaGoreAssets s_gore;
    private static readonly ProfilerMarker BloodMark = new ProfilerMarker("Gilla.Blood");
    private static readonly Color Dark = new Color(0.306f, 0.02f, 0.027f, 1f);
    private static readonly Color Bright = new Color(0.612f, 0.094f, 0.075f, 1f);
    private const int IgnoreLayers = 1796;
    private const float Budget = 3000f;
    private const float Lately = 1.2f;
    private const float Least = 0.12f;
    private const float Thin = 0.35f;
    private static float let;
    private static float letAt;

    private static GillaGoreAssets Gore
    {
        get
        {
            if (s_gore != null)
            {
                return s_gore;
            }
            s_gore = Resources.Load<GillaGoreAssets>("GillaGore");
            return s_gore;
        }
    }

    private static Material RoomLit(Material given)
    {
        if (Gore != null && Gore.spray != null)
        {
            given = Gore.spray;
        }
        return given;
    }

    [RuntimeInitializeOnLoadMethod((RuntimeInitializeLoadType)4)]
    private static void Fresh()
    {
        let = 0f;
        letAt = 0f;
    }

    public static float Share(float want)
    {
        float now = Time.unscaledTime;
        let *= Mathf.Exp(Mathf.Max(now - letAt, 0f) / -Lately);
        letAt = now;
        float share = 1f;
        if (let + want > Budget)
        {
            share = Mathf.Clamp((Budget - let) / Mathf.Max(want, 1f), Least, 1f);
        }
        let += share * want;
        return share;
    }

    private static short Some(float n)
    {
        return (short)Mathf.Max(Mathf.RoundToInt(n), 1);
    }

    // Chunks of gore (GillaWounds' pooled chunk bursts: called directly, not looked up by reflection each time).
    private static void WoundChunks(Vector3 at, Vector3 dir, Mesh mesh, Material mat, int count, float minSize, float maxSize, float speed, float spread)
    {
        if (count < 1 || mesh == null)
        {
            return;
        }
        GillaWounds.Chunks(at, dir, mesh, mat, count, minSize, maxSize, speed, spread);
    }

    // The curves a spray pulses by, made once for each number of pulses (and their halves: its slowest drops).
    private static readonly Dictionary<int, AnimationCurve> pulsesMade = new Dictionary<int, AnimationCurve>();
    private static readonly Dictionary<int, AnimationCurve> halvesMade = new Dictionary<int, AnimationCurve>();

    private static AnimationCurve PulsesOnce(int count, out AnimationCurve half)
    {
        AnimationCurve pulse;
        if (!pulsesMade.TryGetValue(count, out pulse) || !halvesMade.TryGetValue(count, out half))
        {
            pulse = Pulses(count);
            half = new AnimationCurve();
            Keyframe[] keys = pulse.keys;
            for (int i = 0; i < keys.Length; i++)
            {
                half.AddKey(new Keyframe(keys[i].time, keys[i].value * 0.5f));
            }
            pulsesMade[count] = pulse;
            halvesMade[count] = half;
        }
        return pulse;
    }

    private static readonly AnimationCurve PunchMost = new AnimationCurve(new Keyframe(0f, 1f), new Keyframe(0.1f, 1f), new Keyframe(0.28f, 0.1f), new Keyframe(1f, 0.05f));
    private static readonly AnimationCurve PunchLeast = new AnimationCurve(new Keyframe(0f, 0.3f), new Keyframe(0.1f, 0.3f), new Keyframe(0.28f, 0.03f), new Keyframe(1f, 0.02f));
    private static readonly AnimationCurve PunchRate = new AnimationCurve(new Keyframe(0f, 0f), new Keyframe(0.12f, 0f), new Keyframe(0.2f, 1f), new Keyframe(1f, 0f));

    // Drops that land: the world's colliders (not the players', not triggers), a little bounce.
    private static void Lands(ParticleSystem ps, ParticleSystemCollisionQuality quality)
    {
        ParticleSystem.CollisionModule collision = ps.collision;
        collision.enabled = true;
        collision.type = ParticleSystemCollisionType.World;
        collision.mode = ParticleSystemCollisionMode.Collision3D;
        collision.quality = quality;
        collision.collidesWith = ~IgnoreLayers;
        collision.enableDynamicColliders = false;
        collision.dampen = 0.9f;
        collision.bounce = 0.05f;
        collision.lifetimeLoss = 0f;
        collision.radiusScale = 0.5f;
    }

    // A burst's bursts: one or two (the second a moment later), set on the system without a new array.
    private static void Bursts(ParticleSystem ps, short first, float secondAt, short second)
    {
        ParticleSystem.EmissionModule emission = ps.emission;
        emission.rateOverTime = 0f;
        emission.burstCount = second > 0 ? 2 : 1;
        emission.SetBurst(0, new ParticleSystem.Burst(0f, first));
        if (second > 0)
        {
            emission.SetBurst(1, new ParticleSystem.Burst(secondAt, second));
        }
    }

    public static void Spray(Transform at, Vector3 dir, Material mat, float seconds, int burst, int pulses, float fine = 1f)
    {
        using (BloodMark.Auto())
        {
            if (at == null)
            {
                return;
            }
            float duration = Mathf.Max(seconds, 0.2f);
            float want = Mathf.Min(duration * fine * 140f * fine + burst, 600f);
            float share = Share(want);
            Vector3 forward = dir.sqrMagnitude <= 1e-06f ? Vector3.up : dir;
            // on what it spurts from (it moves with it), for as long as it spurts and its drops fall
            ParticleSystem ps = GillaGorePool.Take("Blood", at, at.position, Quaternion.LookRotation(forward, Vector3.up), duration + 2f, RoomLit(mat), Drop());
            if (ps == null)
            {
                return;
            }
            if (pulses < 2)
            {
                pulses = 1;
            }
            AnimationCurve half;
            AnimationCurve pulse = PulsesOnce(pulses, out half);
            ParticleSystem.MainModule main = ps.main;
            main.duration = duration;
            main.loop = false;
            main.startLifetime = new ParticleSystem.MinMaxCurve(0.9f, 1.8f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(4.5f, half, pulse);
            main.startSize3D = true;
            main.startSizeX = new ParticleSystem.MinMaxCurve(fine * 0.006f, fine * 0.017f);
            main.startSizeY = new ParticleSystem.MinMaxCurve(fine * 0.006f, fine * 0.017f);
            main.startSizeZ = new ParticleSystem.MinMaxCurve(fine * 0.016f, fine * 0.05f);
            main.startColor = new ParticleSystem.MinMaxGradient(Dark, Bright);
            main.gravityModifier = 1.2f;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.maxParticles = Some(share * 600f);
            ParticleSystem.EmissionModule emission = ps.emission;
            emission.rateOverTime = new ParticleSystem.MinMaxCurve(fine * 280f * fine * share, pulse);
            emission.burstCount = 1;
            emission.SetBurst(0, new ParticleSystem.Burst(0f, Some(share * burst)));
            ParticleSystem.ShapeModule shape = ps.shape;
            shape.shapeType = ParticleSystemShapeType.Cone;
            shape.angle = 18f;
            shape.radius = 0.025f;
            ParticleSystem.SizeOverLifetimeModule sol = ps.sizeOverLifetime;
            sol.enabled = true;
            sol.size = GillaGorePool.ShrinkCurve;
            Lands(ps, share < 1f ? ParticleSystemCollisionQuality.Low : ParticleSystemCollisionQuality.Medium);
            ParticleSystemRenderer renderer = ps.GetComponent<ParticleSystemRenderer>();
            renderer.alignment = ParticleSystemRenderSpace.Velocity;
            ps.Play();
        }
    }

    public static void Burst(Vector3 at, Vector3 dir, Material mat, float size = 1f)
    {
        using (BloodMark.Auto())
        {
            Material m = RoomLit(mat);
            if (m == null)
            {
                return;
            }
            if (dir.sqrMagnitude < 1e-06f)
            {
                dir = Vector3.up;
            }
            float share = Share(size * 335f);
            float amount = share * size;
            ParticleSystem ps = Particles("Blood", at, null, dir, m, 0.4f, Mathf.RoundToInt(amount * 240f));
            if (ps == null)
            {
                return;
            }
            ParticleSystem.MainModule main = ps.main;
            main.startLifetime = new ParticleSystem.MinMaxCurve(0.8f, 1.5f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(1.4f, 7f);
            ParticleSystem.MinMaxCurve thick = new ParticleSystem.MinMaxCurve(0.0035f, 0.011f);
            main.startSizeY = thick;
            main.startSizeX = thick;
            main.startSizeZ = new ParticleSystem.MinMaxCurve(0.008f, 0.032f);
            main.gravityModifier = 1.2f;
            Bursts(ps, Some(amount * 190f), 0.05f, Some(amount * 45f));
            ParticleSystem.ShapeModule shape = ps.shape;
            shape.shapeType = ParticleSystemShapeType.Cone;
            shape.angle = 62f;
            shape.radius = 0.06f;
            Lands(ps, ParticleSystemCollisionQuality.Low);
            ps.Play();
            if (share < Thin)
            {
                return;
            }
            ps = Particles("Blood", at, null, dir, m, 0.1f, Mathf.RoundToInt(amount * 100f));
            if (ps == null)
            {
                return;
            }
            main = ps.main;
            main.startLifetime = new ParticleSystem.MinMaxCurve(0.2f, 0.5f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(1f, 4f);
            ParticleSystem.MinMaxCurve fineSize = new ParticleSystem.MinMaxCurve(0.0014f, 0.0034f);
            main.startSizeY = fineSize;
            main.startSizeX = fineSize;
            main.startSizeZ = new ParticleSystem.MinMaxCurve(0.002f, 0.007f);
            main.gravityModifier = 0.5f;
            Bursts(ps, Some(amount * 100f), 0f, 0);
            shape = ps.shape;
            shape.shapeType = ParticleSystemShapeType.Cone;
            shape.angle = 75f;
            shape.radius = 0.07f;
            ps.Play();
            if (Gore == null || Gore.chunk == null)
            {
                return;
            }
            WoundChunks(at, dir, Gore.chunk, Gore.chunkMaterial, Mathf.RoundToInt(amount * 26f), 0.009f, 0.034f, 1.35f, 60f); /* ? */
            if (Gore.chipMaterial == null)
            {
                return;
            }
            WoundChunks(at, dir, Gore.chunk, Gore.chipMaterial, Mathf.RoundToInt(amount * 12f), 0.004f, 0.013f, 1.5f, 60f); /* ? */
        }
    }

    // A hard blow's dust of bits (a sledge landing): pale grit and dark flecks thrown out flat from where it
    // landed, no blood of its own (Burst's is with it). size about 1.
    public static void Impact(Vector3 at, Vector3 dir, float size = 1f)
    {
        using (BloodMark.Auto())
        {
            if (dir.sqrMagnitude < 1e-06f)
            {
                dir = Vector3.up;
            }
            float share = Share(size * 90f);
            if (share < Least + 0.01f)
            {
                return;
            }
            int n = Mathf.Max(4, Mathf.RoundToInt(share * size * 36f));
            ParticleSystem ps = GillaGorePool.Take("Impact", null, at, Quaternion.LookRotation(dir, Vector3.up), 1.4f, GillaParticleMaterial.Get(), Drop());
            if (ps == null)
            {
                return;
            }
            ParticleSystem.MainModule main = ps.main;
            main.duration = 0.1f;
            main.startLifetime = new ParticleSystem.MinMaxCurve(0.25f, 0.7f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(0.8f, 3.2f);
            main.startSize = new ParticleSystem.MinMaxCurve(0.004f * size, 0.012f * size);
            main.startColor = new ParticleSystem.MinMaxGradient(new Color(0.42f, 0.36f, 0.32f, 1f), new Color(0.16f, 0.05f, 0.05f, 1f));
            main.gravityModifier = 0.9f;
            main.maxParticles = n;
            Bursts(ps, (short)n, 0f, 0);
            ParticleSystem.ShapeModule shape = ps.shape;
            shape.shapeType = ParticleSystemShapeType.Cone;
            shape.angle = 80f;
            shape.radius = 0.05f;
            ParticleSystem.SizeOverLifetimeModule sol = ps.sizeOverLifetime;
            sol.enabled = true;
            sol.size = GillaGorePool.ShrinkCurve;
            Lands(ps, ParticleSystemCollisionQuality.Low);
            ps.Play();
            if (Gore != null && Gore.chunk != null && Gore.chipMaterial != null)
            {
                WoundChunks(at, dir, Gore.chunk, Gore.chipMaterial, Mathf.RoundToInt(share * size * 8f), 0.004f, 0.012f, 1.2f, 75f);
            }
        }
    }

    public static void Yolk(Vector3 at, Vector3 dir)
    {
        using (BloodMark.Auto())
        {
            Material mat = RoomLit(null);
            if (mat != null)
            {
                if (dir.sqrMagnitude < 1e-06f)
                {
                    dir = Vector3.up;
                }
                ParticleSystem ps = Particles("Yolk", at, null, dir, mat, 0.2f, 40);
                if (ps == null)
                {
                    return;
                }
                ParticleSystem.MainModule main = ps.main;
                main.startColor = new ParticleSystem.MinMaxGradient(new Color(0.95f, 0.6f, 0.08f, 1f), new Color(0.98f, 0.93f, 0.72f, 1f));
                main.startLifetime = new ParticleSystem.MinMaxCurve(0.4f, 0.9f);
                main.startSpeed = new ParticleSystem.MinMaxCurve(0.8f, 3f);
                ParticleSystem.MinMaxCurve xy = new ParticleSystem.MinMaxCurve(0.004f, 0.012f);
                main.startSizeY = xy;
                main.startSizeX = xy;
                main.startSizeZ = new ParticleSystem.MinMaxCurve(0.008f, 0.024f);
                main.gravityModifier = 1.2f;
                Bursts(ps, 34, 0f, 0);
                ParticleSystem.ShapeModule shape = ps.shape;
                shape.shapeType = ParticleSystemShapeType.Cone;
                shape.angle = 60f;
                shape.radius = 0.03f;
                ps.Play();
            }
        }
    }

    public static void Punch(Transform at, Vector3 dir, Material mat)
    {
        using (BloodMark.Auto())
        {
            if (at == null)
            {
                return;
            }
            if (dir.sqrMagnitude < 1e-06f)
            {
                dir = Vector3.up;
            }
            float share = Share(135f);
            ParticleSystem ps = Particles("Blood", at, dir, mat, 0.7f, Some(share * 90f));
            if (ps == null)
            {
                return;
            }
            ParticleSystem.MainModule main = ps.main;
            main.startLifetime = new ParticleSystem.MinMaxCurve(0.7f, 1.3f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(4.8f, PunchLeast, PunchMost);
            ParticleSystem.MinMaxCurve xy = new ParticleSystem.MinMaxCurve(0.003f, 0.0085f);
            main.startSizeY = xy;
            main.startSizeX = xy;
            main.startSizeZ = new ParticleSystem.MinMaxCurve(0.007f, 0.024f);
            main.gravityModifier = 1.2f;
            ParticleSystem.EmissionModule emission = ps.emission;
            emission.rateOverTime = new ParticleSystem.MinMaxCurve(share * 36f, PunchRate);
            emission.burstCount = 1;
            emission.SetBurst(0, new ParticleSystem.Burst(0f, Some(share * 62f)));
            ParticleSystem.ShapeModule shape = ps.shape;
            shape.shapeType = ParticleSystemShapeType.Cone;
            shape.angle = 32f;
            shape.radius = 0.03f;
            Lands(ps, ParticleSystemCollisionQuality.Low);
            ps.Play();
            if (share >= Thin)
            {
                ps = Particles("Blood", at, dir, mat, 0.1f, 45);
                if (ps == null)
                {
                    return;
                }
                main = ps.main;
                main.startLifetime = new ParticleSystem.MinMaxCurve(0.18f, 0.42f);
                main.startSpeed = new ParticleSystem.MinMaxCurve(0.8f, 2.8f);
                ParticleSystem.MinMaxCurve fineSize = new ParticleSystem.MinMaxCurve(0.0014f, 0.0032f);
                main.startSizeY = fineSize;
                main.startSizeX = fineSize;
                main.startSizeZ = new ParticleSystem.MinMaxCurve(0.002f, 0.006f);
                main.gravityModifier = 0.5f;
                Bursts(ps, Some(share * 45f), 0f, 0);
                shape = ps.shape;
                shape.shapeType = ParticleSystemShapeType.Cone;
                shape.angle = 58f;
                shape.radius = 0.035f;
                ps.Play();
            }
        }
    }
}
