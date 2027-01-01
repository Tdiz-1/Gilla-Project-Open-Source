// ORIGINAL PROJECT ATTRIBUTION
// Project made by Tdiz (https://github.com/Tdiz-1). This notice must not be removed.
// Please preserve the original developer credits and attribution.
// This project contains substantial restoration, development,
// optimization, and implementation work by the credited developer.
// Future modifications and contributions should retain existing
// attribution and acknowledge the original work.

// Rebuilt from the shipped build (cpp2il ISIL / ARM64). A strike's and a break's sound and bits: chips off the
// ore (GillaOreVeins.chipMeshes, coloured the ore's mineral or rock), flares where it's struck, sparks. Built
// once, when first needed, under the veins.
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

public class GillaOreFX
{
    private readonly GillaOreVeins veins;
    private ParticleSystem chips;
    private ParticleSystem flares;
    private ParticleSystem sparks;
    private bool made;

    public GillaOreFX(GillaOreVeins veins)
    {
        this.veins = veins;
    }

    public void Hit(GillaOre ore, GillaOre.Kind kind, Vector3 at, Vector3 normal)
    {
        GillaOre.Look look = GillaOre.Kinds[(int)kind];
        Sfx.Play(look.crystal ? veins.crystalHitSounds : veins.hitSounds, at, 1f, 0.9f, 1.1f);
        if (!Make()) return;
        Vector3 from = at + normal * 0.02f;
        Chips(from, normal, look, 8, 0.04f, 0.11f, 0.65f, 1.2f, 1.8f, 3.6f, 0.06f);
        if (flares == null) return;
        Color c = look.mineral * 0.4f;
        ParticleSystem.EmitParams p = default(ParticleSystem.EmitParams);
        p.position = at + normal * 0.04f;
        p.velocity = Vector3.zero;
        p.startLifetime = Random.Range(0.12f, 0.18f);
        p.startSize = Random.Range(0.28f, 0.4f);
        p.startColor = c;
        flares.Emit(p, 1);
        for (int i = 0; i < 16; i++)
        {
            Vector3 d = normal * 0.8f + Random.insideUnitSphere;
            if (Vector3.Dot(normal, d) < 0.1f) d += normal * 0.3f;
            p.position = from;
            p.velocity = d.normalized * Random.Range(2.5f, 6f);
            p.startLifetime = Random.Range(0.12f, 0.35f);
            p.startSize = Random.Range(0.003f, 0.006f);
            p.startColor = Random.value < 0.5f ? Color.white : c;
            sparks.Emit(p, 1);
        }
    }

    public void Break(GillaOre ore, GillaOre.Kind kind, Vector3 at, Vector3 normal)
    {
        GillaOre.Look look = GillaOre.Kinds[(int)kind];
        bool giant = ore != null && ore.giant;
        float worth = giant ? Mathf.Max(ore.Worth, 1) : 1f;
        AudioClip[] clips = look.crystal ? veins.crystalBreakSounds : veins.breakSounds;
        if (!giant)
        {
            Sfx.Play(clips, at, 1f, 0.9f, 1.1f);
        }
        else
        {
            Sfx.Play(clips, at, 1f, 0.55f, 0.7f);
            Sfx.Play(veins.breakSounds, ore.Middle, 1f, 0.5f, 0.6f);
        }
        if (!Make()) return;
        if (ore != null) at = ore.Middle;
        float spread;
        float flareSpread;
        if (!giant)
        {
            Chips(at, normal, look, 64, 0.06f, 0.17f, 0.8f, 1.7f, 1.5f, 4.5f, 0.2f);
            spread = 0.2f;
            flareSpread = 0.12f;
        }
        else
        {
            float half = ore.Reach * 0.5f;
            int many = Mathf.RoundToInt(worth * 48f);
            Chips(at, normal, look, Mathf.Min(many, 320), 0.08f, 0.26f, 0.9f, 2.2f, 1.5f, 5.5f, half);
            spread = half;
            flareSpread = half;
        }
        Color c = look.mineral * 0.4f;
        ParticleSystem.EmitParams p = default(ParticleSystem.EmitParams);
        int count = 4;
        float sizeBy = 1f;
        if (giant)
        {
            int n = Mathf.RoundToInt(worth) * 2 + 4;
            count = Mathf.Min(n, 16);
            if (n <= 0) count = 0;
            sizeBy = 1.8f;
        }
        for (int i = 0; i < count; i++)
        {
            p.position = at + normal * 0.1f + Random.insideUnitSphere * flareSpread;
            p.velocity = Vector3.zero;
            p.startLifetime = Random.Range(0.18f, 0.28f);
            p.startSize = sizeBy * Random.Range(0.45f, 0.8f);
            p.startColor = c;
            flares.Emit(p, 1);
        }
        int bits = giant ? 64 : 24;
        for (int i = 0; i < bits; i++)
        {
            Vector3 d = normal * 0.7f + Random.insideUnitSphere;
            if (Vector3.Dot(normal, d) < 0.1f) d += normal * 0.3f;
            Vector3 off = giant ? Random.insideUnitSphere * spread : Vector3.zero;
            p.position = at + normal * 0.05f + off;
            p.velocity = d.normalized * Random.Range(3f, 7.5f);
            p.startLifetime = Random.Range(0.15f, 0.45f);
            p.startSize = Random.Range(0.004f, 0.008f);
            p.startColor = Random.value < 0.5f ? Color.white : c;
            sparks.Emit(p, 1);
        }
        Sfx.Play(veins.dropSounds, at, 0.8f, 0.95f, 1.05f);
    }

    private void Chips(Vector3 at, Vector3 normal, GillaOre.Look look, int many, float size0, float size1, float life0, float life1, float speed0, float speed1, float spread)
    {
        ParticleSystem.EmitParams p = default(ParticleSystem.EmitParams);
        for (int i = 0; i < many; i++)
        {
            p.position = at + Random.insideUnitSphere * spread;
            float s = Random.Range(speed0, speed1);
            Vector3 r = Random.insideUnitSphere;
            float s2 = Random.Range(speed0, speed1);
            p.velocity = normal * s + r * s2 * 0.8f + Vector3.up * Random.Range(0.5f, 2f);
            p.startLifetime = Random.Range(life0, life1);
            p.startSize = Random.Range(size0, size1);
            p.rotation3D = new Vector3(Random.Range(0f, 360f), Random.Range(0f, 360f), Random.Range(0f, 360f));
            p.angularVelocity3D = Random.insideUnitSphere * 720f;
            p.startColor = Random.value < 0.7f ? look.mineral : look.rock;
            chips.Emit(p, 1);
        }
    }

    private bool Make()
    {
        if (made) return chips != null;
        made = true;
        if (veins.chipMaterial == null || veins.chipMeshes == null || veins.chipMeshes.Length == 0)
        {
            Debug.LogWarning("[GillaOreFX] no chip material or meshes on the veins");
            return false;
        }
        Transform root = new GameObject("OreFX").transform;
        root.SetParent(veins.transform, false);
        MirrorSurface.Loose(root.gameObject);

        chips = Particles(root, "OreChips", veins.chipMaterial, 600);
        ParticleSystem.MainModule main = chips.main;
        main.gravityModifier = 1f;
        main.startRotation3D = true;
        ParticleSystem.SizeOverLifetimeModule size = chips.sizeOverLifetime;
        size.enabled = true;
        size.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.Linear(0f, 1f, 1f, 0f));
        ParticleSystem.RotationOverLifetimeModule spin = chips.rotationOverLifetime;
        spin.enabled = false;
        ParticleSystem.CollisionModule collision = chips.collision;
        collision.enabled = true;
        collision.type = ParticleSystemCollisionType.World;
        collision.quality = ParticleSystemCollisionQuality.Medium;
        collision.collidesWith = -5893;
        collision.bounce = 0.25f;
        collision.dampen = 0.35f;
        collision.radiusScale = 0.5f;
        ParticleSystemRenderer r = chips.GetComponent<ParticleSystemRenderer>();
        r.renderMode = ParticleSystemRenderMode.Mesh;
        r.SetMeshes(veins.chipMeshes);
        r.meshDistribution = ParticleSystemMeshDistribution.UniformRandom;
        r.alignment = ParticleSystemRenderSpace.Local;
        r.SetActiveVertexStreams(new List<ParticleSystemVertexStream>
        {
            ParticleSystemVertexStream.Position,
            ParticleSystemVertexStream.Normal,
            ParticleSystemVertexStream.Color,
            ParticleSystemVertexStream.UV,
            (ParticleSystemVertexStream)21,
        });

        if (veins.sparkMaterial == null) return true;
        flares = Particles(root, "OreFlares", veins.sparkMaterial, 32);
        ParticleSystem.SizeOverLifetimeModule fs = flares.sizeOverLifetime;
        fs.enabled = true;
        fs.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.Linear(0f, 0.31f, 1f, 1f));
        ParticleSystem.ColorOverLifetimeModule fc = flares.colorOverLifetime;
        fc.enabled = true;
        Gradient fg = new Gradient();
        fg.SetKeys(new GradientColorKey[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
            new GradientAlphaKey[] { new GradientAlphaKey(1f, 0f), new GradientAlphaKey(0f, 1f) });
        fc.color = fg;
        flares.GetComponent<ParticleSystemRenderer>().renderMode = ParticleSystemRenderMode.Billboard;

        sparks = Particles(root, "OreSparks", veins.sparkMaterial, 128);
        ParticleSystem.MainModule sm = sparks.main;
        sm.gravityModifier = 1.1f;
        ParticleSystem.LimitVelocityOverLifetimeModule limit = sparks.limitVelocityOverLifetime;
        limit.enabled = true;
        limit.limit = 100f;
        limit.drag = 1.6f;
        ParticleSystem.ColorOverLifetimeModule sc = sparks.colorOverLifetime;
        sc.enabled = true;
        Gradient sg = new Gradient();
        sg.SetKeys(new GradientColorKey[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
            new GradientAlphaKey[] { new GradientAlphaKey(1f, 0f), new GradientAlphaKey(1f, 0.5f), new GradientAlphaKey(0f, 1f) });
        sc.color = sg;
        ParticleSystem.CollisionModule sCollision = sparks.collision;
        sCollision.enabled = true;
        sCollision.type = ParticleSystemCollisionType.World;
        sCollision.quality = ParticleSystemCollisionQuality.Low;
        sCollision.collidesWith = -5893;
        sCollision.bounce = 0.3f;
        sCollision.dampen = 0.5f;
        sCollision.lifetimeLoss = 0.35f;
        ParticleSystemRenderer sr = sparks.GetComponent<ParticleSystemRenderer>();
        sr.renderMode = ParticleSystemRenderMode.Stretch;
        sr.velocityScale = 0.016f;
        sr.lengthScale = 1.5f;
        return true;
    }

    private static ParticleSystem Particles(Transform root, string name, Material material, int most)
    {
        GameObject go = new GameObject(name);
        go.transform.SetParent(root, false);
        go.layer = 2;
        ParticleSystem ps = go.AddComponent<ParticleSystem>();
        ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
        ParticleSystem.MainModule main = ps.main;
        main.playOnAwake = false;
        main.simulationSpace = ParticleSystemSimulationSpace.World;
        main.startSpeed = 0f;
        main.maxParticles = most;
        ParticleSystem.EmissionModule emission = ps.emission;
        emission.enabled = false;
        ParticleSystem.ShapeModule shape = ps.shape;
        shape.enabled = false;
        ParticleSystemRenderer renderer = ps.GetComponent<ParticleSystemRenderer>();
        renderer.sharedMaterial = material;
        renderer.shadowCastingMode = ShadowCastingMode.Off;
        renderer.receiveShadows = false;
        return ps;
    }
}
