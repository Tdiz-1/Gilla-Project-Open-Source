// ORIGINAL PROJECT ATTRIBUTION
// Project made by Tdiz (https://github.com/Tdiz-1). This notice must not be removed.
// Please preserve the original developer credits and attribution.
// This project contains substantial restoration, development,
// optimization, and implementation work by the credited developer.
// Future modifications and contributions should retain existing
// attribution and acknowledge the original work.

// Rebuilt from the decompiled build (IL2CPP ISIL), not the original source.
// Blood's shared pieces: the one-off particle object every burst is made on, the pulse curve a spray beats
// by, and the little drop mesh every blood particle is drawn with.
using UnityEngine;
using UnityEngine.Rendering;
using Unity.Profiling;

public static partial class Blood
{
    static Blood()
    {
        BloodMark = new ProfilerMarker("Gilla.Blood");
        Dark = new Color(0.306f, 0.02f, 0.027f, 1f);
        Bright = new Color(0.612f, 0.094f, 0.075f, 1f);
        thinBy = 1f;
    }

    // Drops for `seconds` on `at` (moving with it), set up as every blood burst's are: a new object that
    // destroys itself once its drops have fallen.
    private static ParticleSystem Particles(string name, Transform at, Vector3 dir, Material mat, float seconds, int most)
    {
        GameObject go = new GameObject(name);
        go.transform.SetParent(at, false);
        go.transform.rotation = Quaternion.LookRotation(dir, Vector3.up);
        MirrorSurface.Loose(go);
        ParticleSystem ps = go.AddComponent<ParticleSystem>();
        ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
        ParticleSystem.MainModule main = ps.main;
        main.duration = seconds;
        main.loop = false;
        main.startSize3D = true;
        main.startColor = new ParticleSystem.MinMaxGradient(Dark, Bright);
        main.simulationSpace = ParticleSystemSimulationSpace.World;
        main.maxParticles = most;
        ParticleSystem.SizeOverLifetimeModule sol = ps.sizeOverLifetime;
        sol.enabled = true;
        sol.size = new ParticleSystem.MinMaxCurve(1f, new AnimationCurve(new Keyframe[] { new Keyframe(0f, 1f), new Keyframe(0.7f, 1f), new Keyframe(1f, 0f) }));
        ParticleSystemRenderer renderer = go.GetComponent<ParticleSystemRenderer>();
        renderer.renderMode = ParticleSystemRenderMode.Mesh;
        renderer.alignment = ParticleSystemRenderSpace.Velocity;
        renderer.mesh = Drop();
        renderer.sharedMaterial = mat;
        renderer.shadowCastingMode = ShadowCastingMode.Off;
        renderer.lightProbeUsage = LightProbeUsage.BlendProbes;
        renderer.enableGPUInstancing = false;
        Object.Destroy(go, seconds + 2f);
        return ps;
    }

    // A spray's beat: `count` spurts, each a little weaker (0.78) than the last, falling to nothing at the end.
    private static AnimationCurve Pulses(int count)
    {
        AnimationCurve curve = new AnimationCurve();
        if (count >= 1)
        {
            float value = 1f;
            float step = 1f / ((float)count + 0.5f);
            for (int i = 0; i < count; i++)
            {
                float time = step * (float)i;
                curve.AddKey(new Keyframe(time, value));
                curve.AddKey(new Keyframe(step * 0.55f + time, value * 0.1f));
                value *= 0.78f;
            }
        }
        curve.AddKey(new Keyframe(1f, 0f));
        return curve;
    }

    // The drop every blood particle is drawn with: a small icosahedron (12 corners, half a unit across).
    // Public: GillaWaterBalloon draws its drops with it too.
    public static Mesh Drop()
    {
        if (s_drop != null)
        {
            return s_drop;
        }
        Vector3[] verts = new Vector3[12];
        verts[0] = new Vector3(-1f, 1.618034f, 0f);
        verts[1] = new Vector3(1f, 1.618034f, 0f);
        verts[2] = new Vector3(-1f, -1.618034f, 0f);
        verts[3] = new Vector3(1f, -1.618034f, 0f);
        verts[4] = new Vector3(0f, -1f, 1.618034f);
        verts[5] = new Vector3(0f, 1f, 1.618034f);
        verts[6] = new Vector3(0f, -1f, -1.618034f);
        verts[7] = new Vector3(0f, 1f, -1.618034f);
        verts[8] = new Vector3(1.618034f, 0f, -1f);
        verts[9] = new Vector3(1.618034f, 0f, 1f);
        verts[10] = new Vector3(-1.618034f, 0f, -1f);
        verts[11] = new Vector3(-1.618034f, 0f, 1f);
        for (int i = 0; i < verts.Length; i++)
        {
            verts[i] = verts[i].normalized * 0.5f;
        }
        // RECOVERY: unsure — the build copies its 60 indices from a static data blob; this is the standard
        // icosahedron's 20 faces over the same corners.
        int[] tris = new int[60]
        {
            0, 11, 5, 0, 5, 1, 0, 1, 7, 0, 7, 10, 0, 10, 11,
            1, 5, 9, 5, 11, 4, 11, 10, 2, 10, 7, 6, 7, 1, 8,
            3, 9, 4, 3, 4, 2, 3, 2, 6, 3, 6, 8, 3, 8, 9,
            4, 9, 5, 2, 4, 11, 6, 2, 10, 8, 6, 7, 9, 8, 1
        };
        Color32[] colors = new Color32[verts.Length];
        for (int i = 0; i < colors.Length; i++)
        {
            colors[i] = new Color32(255, 255, 255, 255);
        }
        Mesh mesh = new Mesh();
        mesh.name = "BloodDrop";
        mesh.vertices = verts;
        mesh.triangles = tris;
        mesh.colors32 = colors;
        // RECOVERY: not in build — the build's drop has no UVs, but this project's Gilla/GoreSpray shader
        // draws a round drop from them (with none, every drop would be clipped away).
        Vector2[] uvs = new Vector2[verts.Length];
        for (int i = 0; i < uvs.Length; i++)
        {
            uvs[i] = new Vector2(verts[i].x + 0.5f, verts[i].y + 0.5f);
        }
        mesh.uv = uvs;
        s_drop = mesh;
        s_drop.RecalculateNormals();
        return s_drop;
    }
}
