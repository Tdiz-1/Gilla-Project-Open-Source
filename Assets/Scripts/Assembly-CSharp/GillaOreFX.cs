// ORIGINAL PROJECT ATTRIBUTION
// Please preserve the original developer credits and attribution.
// This project contains substantial restoration, development,
// optimization, and implementation work by the credited developer.
// Future modifications and contributions should retain existing
// attribution and acknowledge the original work.

// Reconstructed for the restored project from the shipped build's metadata (no method bodies survived).
// The bits a hit knocks off an ore (GillaOreVeins.chipMeshes in Gilla/OreChip: the particle's colour is
// the ore's mineral or rock colour, its alpha how fresh the chip is), a flare where it's struck, and
// sparks off the metal ores. Built once, when first needed, under the veins.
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
        if (kind == GillaOre.Kind.None || !Make()) return;
        GillaOre.Look look = GillaOre.LookOf(kind);
        Vector3 n = normal.sqrMagnitude > 1e-8f ? normal.normalized : Vector3.up;
        Chips(at, n, look, look.crystal ? 6 : 5, 0.012f, 0.03f, 0.6f, 1.3f, 0.8f, 2.6f, 0.65f);
        Flare(at + n * 0.01f, look, 0.08f, 0.09f);
        if (!look.crystal) Sparks(at, n, 8, 0.6f);
    }

    public void Break(GillaOre ore, GillaOre.Kind kind, Vector3 at, Vector3 normal)
    {
        if (kind == GillaOre.Kind.None || !Make()) return;
        GillaOre.Look look = GillaOre.LookOf(kind);
        Vector3 n = normal.sqrMagnitude > 1e-8f ? normal.normalized : Vector3.up;
        Vector3 middle = ore != null ? ore.transform.TransformPoint(Vector3.up * 0.15f) : at;
        Chips(middle, n, look, look.crystal ? 22 : 18, 0.02f, 0.06f, 0.9f, 2f, 1.2f, 3.6f, 0.95f);
        Flare(middle + n * 0.02f, look, 0.22f, 0.16f);
        if (!look.crystal) Sparks(middle, n, 18, 1f);
    }

    private void Chips(Vector3 at, Vector3 normal, GillaOre.Look look, int many, float size0, float size1, float life0, float life1, float speed0, float speed1, float spread)
    {
        if (chips == null || many <= 0) return;
        ParticleSystem.EmitParams p = default(ParticleSystem.EmitParams);
        for (int i = 0; i < many; i++)
        {
            Vector3 d = normal + Random.insideUnitSphere * spread;
            if (Vector3.Dot(d, normal) < 0.15f) d += normal * (0.15f - Vector3.Dot(d, normal) + 0.1f);
            Color c = Random.value < (look.crystal ? 0.8f : 0.55f) ? look.mineral : look.rock;
            c.a = 1f;
            p.position = at + normal * 0.01f + Random.insideUnitSphere * 0.02f;
            p.velocity = d.normalized * Random.Range(speed0, speed1);
            p.startSize = Random.Range(size0, size1);
            p.startLifetime = Random.Range(life0, life1);
            p.startColor = c;
            p.rotation3D = new Vector3(Random.Range(0f, 360f), Random.Range(0f, 360f), Random.Range(0f, 360f));
            p.angularVelocity3D = Random.insideUnitSphere * 540f;
            chips.Emit(p, 1);
        }
    }

    private void Flare(Vector3 at, GillaOre.Look look, float size, float life)
    {
        if (flares == null) return;
        ParticleSystem.EmitParams p = default(ParticleSystem.EmitParams);
        Color c = Color.Lerp(look.mineral, Color.white, 0.55f);
        c.a = 1f;
        p.position = at;
        p.velocity = Vector3.zero;
        p.startSize = size;
        p.startLifetime = life;
        p.startColor = c;
        flares.Emit(p, 1);
    }

    private void Sparks(Vector3 at, Vector3 normal, int many, float hard)
    {
        if (sparks == null) return;
        ParticleSystem.EmitParams p = default(ParticleSystem.EmitParams);
        for (int i = 0; i < many; i++)
        {
            Vector3 d = normal * 0.8f + Random.insideUnitSphere;
            float dot = Vector3.Dot(normal, d);
            if (dot < 0.1f) d += normal * (0.2f - dot);
            p.position = at + normal * 0.006f;
            p.velocity = d.normalized * Random.Range(2f, 5.5f) * (0.75f + 0.5f * Mathf.Clamp01(hard));
            p.startLifetime = Random.Range(0.12f, 0.4f);
            p.startSize = Random.Range(0.0035f, 0.007f);
            p.startColor = new Color(1f, 0.85f, 0.5f, 1f);
            sparks.Emit(p, 1);
        }
    }

    private bool Make()
    {
        if (made) return chips != null || flares != null || sparks != null;
        made = true;
        if (veins == null) return false;
        Transform root = veins.transform;

        Material chipMaterial = veins.chipMaterial;
        if (chipMaterial != null)
        {
            chips = Particles(root, "OreChips", chipMaterial, 260);
            ParticleSystem.MainModule main = chips.main;
            main.gravityModifier = 1f;
            main.startRotation3D = true;
            ParticleSystem.ColorOverLifetimeModule col = chips.colorOverLifetime;
            col.enabled = true;
            Gradient g = new Gradient();
            g.SetKeys(new GradientColorKey[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
                new GradientAlphaKey[] { new GradientAlphaKey(1f, 0f), new GradientAlphaKey(0.2f, 0.35f), new GradientAlphaKey(0f, 1f) });
            col.color = g;
            ParticleSystem.SizeOverLifetimeModule size = chips.sizeOverLifetime;
            size.enabled = true;
            size.size = new ParticleSystem.MinMaxCurve(1f, new AnimationCurve(new Keyframe(0f, 1f), new Keyframe(0.8f, 1f), new Keyframe(1f, 0f)));
            ParticleSystem.CollisionModule collision = chips.collision;
            collision.enabled = true;
            collision.type = ParticleSystemCollisionType.World;
            collision.quality = ParticleSystemCollisionQuality.Low;
            collision.bounce = 0.35f;
            collision.dampen = 0.45f;
            collision.lifetimeLoss = 0f;
            collision.collidesWith = Physics.DefaultRaycastLayers & ~LayerMask.GetMask(new string[] { "PlayerRig", "FirstPerson", "MirrorOnly", "Apes" });
            ParticleSystemRenderer r = chips.GetComponent<ParticleSystemRenderer>();
            Mesh[] meshes = veins.chipMeshes;
            int count = 0;
            if (meshes != null)
            {
                for (int i = 0; i < meshes.Length; i++) if (meshes[i] != null) count++;
            }
            if (count > 0)
            {
                Mesh[] use = new Mesh[count];
                int j = 0;
                for (int i = 0; i < meshes.Length; i++) if (meshes[i] != null) use[j++] = meshes[i];
                r.renderMode = ParticleSystemRenderMode.Mesh;
                r.SetMeshes(use);
                r.alignment = ParticleSystemRenderSpace.Local;
            }
            else
            {
                r.renderMode = ParticleSystemRenderMode.Billboard;
            }
        }

        Material sparkMaterial = veins.sparkMaterial;
        if (sparkMaterial != null)
        {
            flares = Particles(root, "OreFlares", sparkMaterial, 24);
            ParticleSystem.ColorOverLifetimeModule fc = flares.colorOverLifetime;
            fc.enabled = true;
            Gradient fg = new Gradient();
            fg.SetKeys(new GradientColorKey[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
                new GradientAlphaKey[] { new GradientAlphaKey(1f, 0f), new GradientAlphaKey(0f, 1f) });
            fc.color = fg;
            ParticleSystem.SizeOverLifetimeModule fs = flares.sizeOverLifetime;
            fs.enabled = true;
            fs.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.Linear(0f, 0.6f, 1f, 1.3f));
            flares.GetComponent<ParticleSystemRenderer>().renderMode = ParticleSystemRenderMode.Billboard;

            sparks = Particles(root, "OreSparks", sparkMaterial, 200);
            ParticleSystem.MainModule sm = sparks.main;
            sm.gravityModifier = 1.1f;
            ParticleSystem.ColorOverLifetimeModule sc = sparks.colorOverLifetime;
            sc.enabled = true;
            Gradient sg = new Gradient();
            sg.SetKeys(new GradientColorKey[] { new GradientColorKey(new Color(1f, 0.97f, 0.86f), 0f), new GradientColorKey(new Color(1f, 0.55f, 0.15f), 0.6f), new GradientColorKey(new Color(0.7f, 0.18f, 0.02f), 1f) },
                new GradientAlphaKey[] { new GradientAlphaKey(1f, 0f), new GradientAlphaKey(1f, 0.55f), new GradientAlphaKey(0f, 1f) });
            sc.color = sg;
            ParticleSystemRenderer sr = sparks.GetComponent<ParticleSystemRenderer>();
            sr.renderMode = ParticleSystemRenderMode.Stretch;
            sr.velocityScale = 0.016f;
            sr.lengthScale = 1.5f;
        }
        return chips != null || flares != null || sparks != null;
    }

    private static ParticleSystem Particles(Transform root, string name, Material material, int most)
    {
        GameObject go = new GameObject(name);
        go.transform.SetParent(root, false);
        ParticleSystem ps = go.AddComponent<ParticleSystem>();
        ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
        ParticleSystem.MainModule main = ps.main;
        main.playOnAwake = false;
        main.loop = true;   // kept playing (nothing emits on its own), so what's emitted moves
        main.simulationSpace = ParticleSystemSimulationSpace.World;
        main.startSpeed = 0f;
        main.maxParticles = most;
        main.scalingMode = ParticleSystemScalingMode.Shape;
        ParticleSystem.EmissionModule emission = ps.emission;
        emission.enabled = false;
        ParticleSystem.ShapeModule shape = ps.shape;
        shape.enabled = false;
        ParticleSystemRenderer renderer = ps.GetComponent<ParticleSystemRenderer>();
        renderer.sharedMaterial = material;
        renderer.shadowCastingMode = ShadowCastingMode.Off;
        renderer.receiveShadows = false;
        ps.Play();
        return ps;
    }
}
