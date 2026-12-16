// ORIGINAL PROJECT ATTRIBUTION
// Please preserve the original developer credits and attribution.
// This project contains substantial restoration, development,
// optimization, and implementation work by the credited developer.
// Future modifications and contributions should retain existing
// attribution and acknowledge the original work.

// GillaGorePool: the gore's particle systems (blood bursts and sprays, chunks and chips) kept and used again,
// instead of a new object, particle system and curves made for every hit and destroyed seconds later.
//  * Take: a free one (or, when all MostSystems are busy, the one taken longest ago, cleared), put back to
//    plain settings first (Plain), so whoever takes it sets only what it wants, as it did on a new one.
//  * A system is busy for the seconds it's taken for (its emitting plus its drops' longest life); after that
//    it's free again where it is. One parented to something that's gone went with it: it's just dropped.
// Every material it's given goes through GillaParticleMaterial.Or, so a missing or stripped one never draws
// pink (it draws the plain particle material instead).
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

public static class GillaGorePool
{
    private class Slot
    {
        public ParticleSystem ps;
        public ParticleSystemRenderer renderer;
        public float freeAt;
        public float takenAt;
    }

    private static readonly List<Slot> slots = new List<Slot>();
    private static Transform root;

    // At most this many at once (Quest: fewer, each is a draw and a simulation).
    public static int MostSystems
    {
        get { return Application.platform == RuntimePlatform.Android ? 12 : 20; }
    }

    // How many there are now, and how many are busy (for tests and signs).
    public static int Count
    {
        get { return slots.Count; }
    }

    public static int Busy
    {
        get
        {
            int n = 0;
            float now = Time.time;
            for (int i = 0; i < slots.Count; i++)
            {
                if (slots[i].ps != null && slots[i].freeAt > now) n++;
            }
            return n;
        }
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void Forget()
    {
        slots.Clear();
        root = null;
    }

    // A particle system for `busyFor` seconds: at `at` facing `rot` (world), under `parent` if given (kept
    // where it is on it), drawing `mesh` (null: the blood drop) with `mat`. Stopped and plain: the taker
    // sets it up and plays it.
    public static ParticleSystem Take(string name, Transform parent, Vector3 at, Quaternion rot, float busyFor, Material mat, Mesh mesh)
    {
        Slot s = Free();
        if (s == null)
        {
            return null;
        }
        float now = Time.time;
        s.takenAt = now;
        s.freeAt = now + Mathf.Max(busyFor, 0.1f);
        GameObject go = s.ps.gameObject;
        go.name = name;
        Transform t = go.transform;
        t.SetParent(parent != null ? parent : Root(), false);
        t.SetPositionAndRotation(at, rot);
        t.localScale = Vector3.one;
        if (!go.activeSelf)
        {
            go.SetActive(true);
        }
        Plain(s.ps);
        ParticleSystemRenderer r = s.renderer;
        r.renderMode = ParticleSystemRenderMode.Mesh;
        r.alignment = ParticleSystemRenderSpace.View;
        r.mesh = mesh != null ? mesh : Blood.Drop();
        r.sharedMaterial = GillaParticleMaterial.Or(mat);
        r.shadowCastingMode = ShadowCastingMode.Off;
        r.receiveShadows = false;
        r.lightProbeUsage = LightProbeUsage.BlendProbes;
        r.enableGPUInstancing = false;
        return s.ps;
    }

    // A free slot: one that's done, else a new one (under the most), else the one taken longest ago.
    private static Slot Free()
    {
        float now = Time.time;
        Slot oldest = null;
        for (int i = slots.Count - 1; i >= 0; i--)
        {
            Slot s = slots[i];
            if (s.ps == null || s.renderer == null)
            {
                // went with what it was on
                slots.RemoveAt(i);
                continue;
            }
            if (s.freeAt <= now)
            {
                return s;
            }
            if (oldest == null || s.takenAt < oldest.takenAt)
            {
                oldest = s;
            }
        }
        if (slots.Count < MostSystems || oldest == null)
        {
            GameObject go = new GameObject("GorePool");
            go.transform.SetParent(Root(), false);
            ParticleSystem ps = go.AddComponent<ParticleSystem>();
            ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            ParticleSystem.MainModule main = ps.main;
            main.playOnAwake = false;
            Slot made = new Slot { ps = ps, renderer = go.GetComponent<ParticleSystemRenderer>() };
            slots.Add(made);
            return made;
        }
        return oldest;
    }

    private static Transform Root()
    {
        if (root == null)
        {
            GameObject go = new GameObject("GillaGorePool");
            go.hideFlags = HideFlags.HideInHierarchy;
            if (Application.isPlaying)
            {
                Object.DontDestroyOnLoad(go);
            }
            root = go.transform;
        }
        return root;
    }

    private static readonly AnimationCurve Shrink = new AnimationCurve(new Keyframe(0f, 1f), new Keyframe(0.7f, 1f), new Keyframe(1f, 0f));

    // The curve every gore drop shrinks by (full till 70% of its life, then gone).
    public static ParticleSystem.MinMaxCurve ShrinkCurve
    {
        get { return new ParticleSystem.MinMaxCurve(1f, Shrink); }
    }

    // Back to plain settings: stopped and cleared, emitting nothing, no collisions, no over-life modules.
    private static void Plain(ParticleSystem ps)
    {
        ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
        ParticleSystem.MainModule main = ps.main;
        main.duration = 1f;
        main.loop = false;
        main.playOnAwake = false;
        main.startDelay = 0f;
        main.startLifetime = 1f;
        main.startSpeed = 1f;
        main.startSize3D = false;
        main.startSize = 0.01f;
        main.startRotation3D = false;
        main.startRotation = 0f;
        main.startColor = Color.white;
        main.gravityModifier = 0f;
        main.simulationSpace = ParticleSystemSimulationSpace.World;
        main.maxParticles = 100;
        main.stopAction = ParticleSystemStopAction.None;
        ParticleSystem.EmissionModule emission = ps.emission;
        emission.enabled = true;
        emission.rateOverTime = 0f;
        emission.rateOverDistance = 0f;
        emission.burstCount = 0;
        ParticleSystem.ShapeModule shape = ps.shape;
        shape.enabled = true;
        shape.shapeType = ParticleSystemShapeType.Cone;
        shape.angle = 25f;
        shape.radius = 0.05f;
        ParticleSystem.CollisionModule collision = ps.collision;
        collision.enabled = false;
        collision.radiusScale = 1f;
        collision.dampen = 0f;
        collision.bounce = 1f;
        collision.lifetimeLoss = 0f;
        ParticleSystem.SizeOverLifetimeModule sol = ps.sizeOverLifetime;
        sol.enabled = false;
        ParticleSystem.RotationOverLifetimeModule rol = ps.rotationOverLifetime;
        rol.enabled = false;
        rol.separateAxes = false;
        ParticleSystem.ColorOverLifetimeModule col = ps.colorOverLifetime;
        col.enabled = false;
        ParticleSystem.VelocityOverLifetimeModule vol = ps.velocityOverLifetime;
        vol.enabled = false;
        ParticleSystem.LimitVelocityOverLifetimeModule limit = ps.limitVelocityOverLifetime;
        limit.enabled = false;
    }
}
