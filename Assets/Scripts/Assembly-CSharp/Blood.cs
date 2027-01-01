// ORIGINAL PROJECT ATTRIBUTION
// Project made by Tdiz (https://github.com/Tdiz-1). This notice must not be removed.
// Please preserve the original developer credits and attribution.
// This project contains substantial restoration, development,
// optimization, and implementation work by the credited developer.
// Future modifications and contributions should retain existing
// attribution and acknowledge the original work.

// Rebuilt from the decompiled build (IL2CPP ISIL), not the original source.
// Blood's one-off bursts: a spray spurting from a wound, a burst where something was hit, an egg's yolk, a
// water balloon's splash, a punch. Each makes its own small particle object that destroys itself when its
// drops have fallen (as the build does; no pool). Everything shares one budget (Share) so a big fight thins
// the blood out instead of hitching, and ThinFor can thin it further for a while (a crusher, a shredder).
using UnityEngine;
using Unity.Profiling;

public static partial class Blood
{
    private static Mesh s_drop;
    private static GillaGoreAssets s_gore;
    private static readonly ProfilerMarker BloodMark;
    private static readonly Color Dark;
    private static readonly Color Bright;
    private static float let;
    private static float letAt;
    private static float thinBy;
    private static float thinUntil;

    // Drops land on the world, never on these layers (0x704).
    private const int IgnoreLayers = 1796;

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

    // The gore set's spray material (lit by the room) over the one given, when there is one.
    private static Material RoomLit(Material given)
    {
        if (Gore != null && Gore.spray != null)
        {
            given = Gore.spray;
        }
        return given;
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void Fresh()
    {
        let = 0f;
        letAt = 0f;
        thinUntil = -1f;
        chainBits = null;
        chainDrops = null;
    }

    // For `seconds`, every share of blood is cut to `by` (0..1) of what it would be.
    public static void ThinFor(float by, float seconds)
    {
        thinBy = Mathf.Clamp01(by);
        thinUntil = Time.unscaledTime + seconds;
    }

    // How much of `want` drops may be made now (0..1): what's been let lately fades over 1.2 s; past 3000 the
    // rest is cut (never under 0.12 of it), and at 3600 or more nothing more is made.
    public static float Share(float want)
    {
        float now = Time.unscaledTime;
        let *= Mathf.Exp(Mathf.Max(now - letAt, 0f) / -1.2f);
        letAt = now;
        float share = 1f;
        if (let + want > 3000f)
        {
            if (let >= 3600f)
            {
                share = 0f;
            }
            else
            {
                share = Mathf.Clamp((3000f - let) / Mathf.Max(want, 1f), 0.12f, 1f);
            }
        }
        if (now < thinUntil)
        {
            share *= thinBy;
        }
        let += share * want;
        return share;
    }

    private static short Some(float n)
    {
        return (short)Mathf.Max(Mathf.RoundToInt(n), 1);
    }

    // Blood spurting from `at` (and moving with it) for `seconds`, in `pulses` beats, `burst` drops at once
    // at the start; `fine` scales the drops' size and number.
    public static void Spray(Transform at, Vector3 dir, Material mat, float seconds, int burst, int pulses, float fine = 1f)
    {
        using (BloodMark.Auto())
        {
            float duration = Mathf.Max(seconds, 0.2f);
            float share = Share(Mathf.Min(duration * (fine * 140f * fine) + burst, 600f));
            if (share <= 0f)
            {
                return;
            }
            GameObject go = new GameObject("Blood");
            go.transform.SetParent(at, false);
            go.transform.rotation = Quaternion.LookRotation(dir.sqrMagnitude > 1e-6f ? dir : Vector3.up, Vector3.up);
            MirrorSurface.Loose(go);
            ParticleSystem ps = go.AddComponent<ParticleSystem>();
            ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            AnimationCurve pulse = Pulses(Mathf.Max(pulses, 1));
            // its slowest drops: the pulses at half
            AnimationCurve half = new AnimationCurve();
            Keyframe[] keys = pulse.keys;
            for (int i = 0; i < keys.Length; i++)
            {
                half.AddKey(new Keyframe(keys[i].time, keys[i].value * 0.5f));
            }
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
            emission.SetBursts(new ParticleSystem.Burst[] { new ParticleSystem.Burst(0f, Some(share * burst)) });
            ParticleSystem.ShapeModule shape = ps.shape;
            shape.shapeType = ParticleSystemShapeType.Cone;
            shape.angle = 18f;
            shape.radius = 0.025f;
            ParticleSystem.SizeOverLifetimeModule sol = ps.sizeOverLifetime;
            sol.enabled = true;
            sol.size = new ParticleSystem.MinMaxCurve(1f, new AnimationCurve(new Keyframe[] { new Keyframe(0f, 1f), new Keyframe(0.7f, 1f), new Keyframe(1f, 0f) }));
            ParticleSystem.CollisionModule collision = ps.collision;
            collision.enabled = true;
            collision.type = ParticleSystemCollisionType.World;
            collision.mode = ParticleSystemCollisionMode.Collision3D;
            collision.quality = ParticleSystemCollisionQuality.Medium;
            collision.collidesWith = ~IgnoreLayers;
            collision.enableDynamicColliders = false;
            if (share < 1f)
            {
                collision.quality = ParticleSystemCollisionQuality.Low;
            }
            collision.dampen = 0.9f;
            collision.bounce = 0.05f;
            collision.lifetimeLoss = 0f;
            collision.radiusScale = 0.5f;
            ParticleSystemRenderer renderer = go.GetComponent<ParticleSystemRenderer>();
            renderer.renderMode = ParticleSystemRenderMode.Mesh;
            renderer.alignment = ParticleSystemRenderSpace.Velocity;
            renderer.mesh = Drop();
            renderer.sharedMaterial = RoomLit(mat);
            renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            renderer.lightProbeUsage = UnityEngine.Rendering.LightProbeUsage.BlendProbes;
            renderer.enableGPUInstancing = false;
            ps.Play();
            Object.Destroy(go, duration + 2f);
        }
    }

    // A burst of blood where something was hit: drops thrown out in a wide cone (a second, smaller lot a
    // moment later), a fine mist if the budget allows, and bits of flesh and chips (GillaWounds.Chunks).
    public static void Burst(Vector3 at, Vector3 dir, Material mat, float size = 1f)
    {
        using (BloodMark.Auto())
        {
            Material m = RoomLit(mat);
            if (m == null)
            {
                return;
            }
            if (dir.sqrMagnitude < 1e-6f)
            {
                dir = Vector3.up;
            }
            float share = Share(size * 335f);
            if (share <= 0f)
            {
                return;
            }
            Transform holder = new GameObject("BloodBurst").transform;
            holder.position = at;
            Object.Destroy(holder.gameObject, 5f);
            float amount = share * size;
            ParticleSystem ps = Particles("Blood", holder, dir, m, 0.4f, Mathf.RoundToInt(amount * 240f));
            ParticleSystem.MainModule main = ps.main;
            main.startLifetime = new ParticleSystem.MinMaxCurve(0.8f, 1.5f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(1.4f, 7f);
            ParticleSystem.MinMaxCurve thick = new ParticleSystem.MinMaxCurve(0.0035f, 0.011f);
            main.startSizeY = thick;
            main.startSizeX = thick;
            main.startSizeZ = new ParticleSystem.MinMaxCurve(0.008f, 0.032f);
            main.gravityModifier = 1.2f;
            ParticleSystem.EmissionModule emission = ps.emission;
            emission.rateOverTime = 0f;
            emission.SetBursts(new ParticleSystem.Burst[]
            {
                new ParticleSystem.Burst(0f, Some(amount * 190f)),
                new ParticleSystem.Burst(0.05f, Some(amount * 45f))
            });
            ParticleSystem.ShapeModule shape = ps.shape;
            shape.shapeType = ParticleSystemShapeType.Cone;
            shape.angle = 62f;
            shape.radius = 0.06f;
            Lands(ps);
            ps.Play();
            if (share < 0.35f)
            {
                return;
            }
            ps = Particles("Blood", holder, dir, m, 0.1f, Mathf.RoundToInt(amount * 100f));
            main = ps.main;
            main.startLifetime = new ParticleSystem.MinMaxCurve(0.2f, 0.5f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(1f, 4f);
            ParticleSystem.MinMaxCurve fineSize = new ParticleSystem.MinMaxCurve(0.0014f, 0.0034f);
            main.startSizeY = fineSize;
            main.startSizeX = fineSize;
            main.startSizeZ = new ParticleSystem.MinMaxCurve(0.002f, 0.007f);
            main.gravityModifier = 0.5f;
            emission = ps.emission;
            emission.rateOverTime = 0f;
            // the build rounds this one without Some's floor of 1
            emission.SetBursts(new ParticleSystem.Burst[] { new ParticleSystem.Burst(0f, (short)Mathf.RoundToInt(amount * 100f)) });
            shape = ps.shape;
            shape.shapeType = ParticleSystemShapeType.Cone;
            shape.angle = 75f;
            shape.radius = 0.07f;
            ps.Play();
            if (Gore == null || Gore.chunk == null)
            {
                return;
            }
            GillaWounds.Chunks(at, dir, Gore.chunk, Gore.chunkMaterial, Mathf.RoundToInt(amount * 26f), 0.009f, 0.034f, 1.35f, 60f);
            if (Gore.chipMaterial == null)
            {
                return;
            }
            GillaWounds.Chunks(at, dir, Gore.chunk, Gore.chipMaterial, Mathf.RoundToInt(amount * 12f), 0.004f, 0.013f, 1.5f, 60f);
        }
    }

    // RECOVERY: kept for project callers (not in build). CrushHammer and GillaChunks still call it; the
    // build's CrushHammer makes no Blood call at all. A hard blow's dust of pale grit and dark flecks, now
    // made the build's way (its own self-destroying object, no pool).
    public static void Impact(Vector3 at, Vector3 dir, float size = 1f)
    {
        using (BloodMark.Auto())
        {
            if (dir.sqrMagnitude < 1e-6f)
            {
                dir = Vector3.up;
            }
            float share = Share(size * 90f);
            if (share < 0.13f)
            {
                return;
            }
            int n = Mathf.Max(4, Mathf.RoundToInt(share * size * 36f));
            Transform holder = new GameObject("BloodBurst").transform;
            holder.position = at;
            Object.Destroy(holder.gameObject, 5f);
            ParticleSystem ps = Particles("Blood", holder, dir, GillaParticleMaterial.Get(), 0.1f, n);
            ParticleSystem.MainModule main = ps.main;
            main.startSize3D = false;
            main.startLifetime = new ParticleSystem.MinMaxCurve(0.25f, 0.7f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(0.8f, 3.2f);
            main.startSize = new ParticleSystem.MinMaxCurve(0.004f * size, 0.012f * size);
            main.startColor = new ParticleSystem.MinMaxGradient(new Color(0.42f, 0.36f, 0.32f, 1f), new Color(0.16f, 0.05f, 0.05f, 1f));
            main.gravityModifier = 0.9f;
            ParticleSystem.EmissionModule emission = ps.emission;
            emission.rateOverTime = 0f;
            emission.SetBursts(new ParticleSystem.Burst[] { new ParticleSystem.Burst(0f, (short)n) });
            ParticleSystem.ShapeModule shape = ps.shape;
            shape.shapeType = ParticleSystemShapeType.Cone;
            shape.angle = 80f;
            shape.radius = 0.05f;
            Lands(ps);
            ps.Play();
            if (Gore != null && Gore.chunk != null && Gore.chipMaterial != null)
            {
                GillaWounds.Chunks(at, dir, Gore.chunk, Gore.chipMaterial, Mathf.RoundToInt(share * size * 8f), 0.004f, 0.012f, 1.2f, 75f);
            }
        }
    }

    // A broken egg's yolk and white.
    public static void Yolk(Vector3 at, Vector3 dir)
    {
        using (BloodMark.Auto())
        {
            Material mat = RoomLit(null);
            if (mat == null)
            {
                return;
            }
            if (dir.sqrMagnitude < 1e-6f)
            {
                dir = Vector3.up;
            }
            Transform holder = new GameObject("EggBurst").transform;
            holder.position = at;
            Object.Destroy(holder.gameObject, 3f);
            ParticleSystem ps = Particles("Yolk", holder, dir, mat, 0.2f, 40);
            ParticleSystem.MainModule main = ps.main;
            main.startColor = new ParticleSystem.MinMaxGradient(new Color(0.95f, 0.6f, 0.08f, 1f), new Color(0.98f, 0.93f, 0.72f, 1f));
            main.startLifetime = new ParticleSystem.MinMaxCurve(0.4f, 0.9f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(0.8f, 3f);
            ParticleSystem.MinMaxCurve xy = new ParticleSystem.MinMaxCurve(0.004f, 0.012f);
            main.startSizeY = xy;
            main.startSizeX = xy;
            main.startSizeZ = new ParticleSystem.MinMaxCurve(0.008f, 0.024f);
            main.gravityModifier = 1.2f;
            ParticleSystem.EmissionModule emission = ps.emission;
            emission.rateOverTime = 0f;
            emission.SetBursts(new ParticleSystem.Burst[] { new ParticleSystem.Burst(0f, 34) });
            ParticleSystem.ShapeModule shape = ps.shape;
            shape.shapeType = ParticleSystemShapeType.Cone;
            shape.angle = 60f;
            shape.radius = 0.03f;
            ps.Play();
        }
    }

    // A water balloon's splash: pale blue drops.
    public static void Water(Vector3 at, Vector3 dir)
    {
        using (BloodMark.Auto())
        {
            Material mat = RoomLit(null);
            if (mat == null)
            {
                return;
            }
            if (dir.sqrMagnitude < 1e-6f)
            {
                dir = Vector3.up;
            }
            Transform holder = new GameObject("WaterBurst").transform;
            holder.position = at;
            Object.Destroy(holder.gameObject, 3f);
            ParticleSystem ps = Particles("Water", holder, dir, mat, 0.2f, 70);
            ParticleSystem.MainModule main = ps.main;
            main.startColor = new ParticleSystem.MinMaxGradient(new Color(0.55f, 0.8f, 1f, 1f), new Color(0.85f, 0.95f, 1f, 1f));
            main.startLifetime = new ParticleSystem.MinMaxCurve(0.35f, 0.85f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(1.2f, 4.2f);
            ParticleSystem.MinMaxCurve xy = new ParticleSystem.MinMaxCurve(0.004f, 0.011f);
            main.startSizeY = xy;
            main.startSizeX = xy;
            main.startSizeZ = new ParticleSystem.MinMaxCurve(0.009f, 0.026f);
            main.gravityModifier = 1.2f;
            ParticleSystem.EmissionModule emission = ps.emission;
            emission.rateOverTime = 0f;
            emission.SetBursts(new ParticleSystem.Burst[] { new ParticleSystem.Burst(0f, 60) });
            ParticleSystem.ShapeModule shape = ps.shape;
            shape.shapeType = ParticleSystemShapeType.Cone;
            shape.angle = 70f;
            shape.radius = 0.05f;
            ps.Play();
        }
    }

    // A punch's blood, on what was punched (moving with it): a quick gush that tails off, and a fine mist.
    // The material is used as given (the build doesn't swap in the room-lit spray here).
    public static void Punch(Transform at, Vector3 dir, Material mat)
    {
        using (BloodMark.Auto())
        {
            if (dir.sqrMagnitude < 1e-6f)
            {
                dir = Vector3.up;
            }
            float share = Share(135f);
            if (share <= 0f)
            {
                return;
            }
            AnimationCurve most = new AnimationCurve(new Keyframe[] { new Keyframe(0f, 1f), new Keyframe(0.1f, 1f), new Keyframe(0.28f, 0.1f), new Keyframe(1f, 0.05f) });
            AnimationCurve least = new AnimationCurve(new Keyframe[] { new Keyframe(0f, 0.3f), new Keyframe(0.1f, 0.3f), new Keyframe(0.28f, 0.03f), new Keyframe(1f, 0.02f) });
            ParticleSystem ps = Particles("Blood", at, dir, mat, 0.7f, Some(share * 90f));
            ParticleSystem.MainModule main = ps.main;
            main.startLifetime = new ParticleSystem.MinMaxCurve(0.7f, 1.3f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(4.8f, least, most);
            ParticleSystem.MinMaxCurve xy = new ParticleSystem.MinMaxCurve(0.003f, 0.0085f);
            main.startSizeY = xy;
            main.startSizeX = xy;
            main.startSizeZ = new ParticleSystem.MinMaxCurve(0.007f, 0.024f);
            main.gravityModifier = 1.2f;
            ParticleSystem.EmissionModule emission = ps.emission;
            AnimationCurve rate = new AnimationCurve(new Keyframe[] { new Keyframe(0f, 0f), new Keyframe(0.12f, 0f), new Keyframe(0.2f, 1f), new Keyframe(1f, 0f) });
            emission.rateOverTime = new ParticleSystem.MinMaxCurve(share * 36f, rate);
            emission.SetBursts(new ParticleSystem.Burst[] { new ParticleSystem.Burst(0f, Some(share * 62f)) });
            ParticleSystem.ShapeModule shape = ps.shape;
            shape.shapeType = ParticleSystemShapeType.Cone;
            shape.angle = 66f;
            shape.radius = 0.03f;
            Lands(ps);
            ps.Play();
            if (share < 0.35f)
            {
                return;
            }
            ps = Particles("Blood", at, dir, mat, 0.1f, 45);
            main = ps.main;
            main.startLifetime = new ParticleSystem.MinMaxCurve(0.18f, 0.42f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(0.8f, 2.8f);
            ParticleSystem.MinMaxCurve fineSize = new ParticleSystem.MinMaxCurve(0.0014f, 0.0032f);
            main.startSizeY = fineSize;
            main.startSizeX = fineSize;
            main.startSizeZ = new ParticleSystem.MinMaxCurve(0.002f, 0.006f);
            main.gravityModifier = 0.5f;
            emission = ps.emission;
            emission.rateOverTime = 0f;
            emission.SetBursts(new ParticleSystem.Burst[] { new ParticleSystem.Burst(0f, Some(share * 45f)) });
            shape = ps.shape;
            shape.shapeType = ParticleSystemShapeType.Cone;
            shape.angle = 58f;
            shape.radius = 0.035f;
            ps.Play();
        }
    }

    // Drops that land on the world (low quality, not the players or triggers), with a little bounce. The
    // build writes this out in each burst; one helper here.
    private static void Lands(ParticleSystem ps)
    {
        ParticleSystem.CollisionModule collision = ps.collision;
        collision.enabled = true;
        collision.type = ParticleSystemCollisionType.World;
        collision.mode = ParticleSystemCollisionMode.Collision3D;
        collision.quality = ParticleSystemCollisionQuality.Low;
        collision.collidesWith = ~IgnoreLayers;
        collision.enableDynamicColliders = false;
        collision.dampen = 0.9f;
        collision.bounce = 0.05f;
        collision.lifetimeLoss = 0f;
        collision.radiusScale = 0.5f;
    }
}
