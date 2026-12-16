// ORIGINAL PROJECT ATTRIBUTION
// Please preserve the original developer credits and attribution.
// This project contains substantial restoration, development,
// optimization, and implementation work by the credited developer.
// Future modifications and contributions should retain existing
// attribution and acknowledge the original work.

// Reconstructed for the restored project from the shipped build's metadata (no method bodies survived).
// A mining pick (Gilla_Item_WoodPickaxe: 5 hits to break the cave's crystal, no sparks; Gilla_Item_MetalPickaxe:
// 2 hits, sparks). Swung by its head (its two points and the head's middle) into an ore fast enough
// (strikeSpeed) it strikes it (GillaOre.Struck: the damage MiningDamage works out); into stone or steel
// fast enough (clangSpeed) it clangs (heard by everyone: RPC_Clang, checked against who holds it); else
// it's a plain knock. A knock with its handle is just a knock. Held, its colliders are off (GillaHands),
// so it's told what it touches (HeldKnock) and also looks along the way its points went each frame.
using System;
using Fusion;
using UnityEngine;
using UnityEngine.XR;

[DefaultExecutionOrder(200)]
public class GillaMinePick : NetworkBehaviour
{
    private const byte Soft = 0;
    private const byte Stone = 1;
    private const byte Metal = 2;
    private const float SwingLasts = 0.09f;
    private const float MostSpeed = 40f;
    private const float Again = 0.18f;

    public GillaItem item;
    [Tooltip("Hits it takes to break the cave's purple crystal ore (the wood pickaxe 5, the metal one 2); the metal ores take as many as their health asks of the damage that makes (MiningDamage).")]
    public int hitsPerOre = 5;
    [Tooltip("The middle of its head, and its two points, in its own coordinates (GillaSetup: from the model's Tip and Edge).")]
    public Vector3 headMiddle = new Vector3(0f, 0.385f, 0f);
    [Tooltip("The middle of its head, and its two points, in its own coordinates (GillaSetup: from the model's Tip and Edge).")]
    public Vector3 tip = new Vector3(0f, 0.338f, 0.2f);
    [Tooltip("The middle of its head, and its two points, in its own coordinates (GillaSetup: from the model's Tip and Edge).")]
    public Vector3 edge = new Vector3(0f, 0.338f, -0.2f);
    [Tooltip("Where it balances, near the head (its own coordinates).")]
    public Vector3 balance = new Vector3(0f, 0.28f, 0f);
    [Tooltip("How fast its head has to be going to count as a hit on an ore (m/s); and to clang on stone or steel rather than knock.")]
    public float strikeSpeed = 2f;
    [Tooltip("How fast its head has to be going to count as a hit on an ore (m/s); and to clang on stone or steel rather than knock.")]
    public float clangSpeed = 1.6f;
    [Tooltip("How near its head a knock has to be to be the head's (m): near the line from one point through the head's middle to the other (the arms curve down to their points), so a hit with a point counts and the handle's doesn't.")]
    public float headReach = 0.17f;
    [Tooltip("Sparks off stone and steel (the metal one's; wood doesn't spark).")]
    public bool sparks;
    [Tooltip("Its clangs on stone and on steel (the wood one's are its knocks).")]
    public AudioClip[] stoneSounds;
    [Tooltip("Its clangs on stone and on steel (the wood one's are its knocks).")]
    public AudioClip[] metalSounds;
    [Tooltip("How loud its sounds are, of as loud as they'd be: in your hand it's by your ear (the owner's pickaxe's were \"way too loud\").")]
    [Range(0f, 1f)]
    public float loudness = 0.45f;

    private Vector3 wasTip;
    private Vector3 wasEdge;
    private Vector3 swung;
    private float swungAt;
    private float clangAt;
    private bool started;
    private readonly GillaNetGuard.Holder holder = new GillaNetGuard.Holder();
    private static ParticleSystem sparkSystem;
    private static readonly RaycastHit[] hits = new RaycastHit[8];

    // What a strike takes off an ore: the crystal's health in hitsPerOre strikes.
    public int MiningDamage
    {
        get
        {
            int crystal = GillaOre.LookOf(GillaOre.Kind.Amethyst).health;
            return Mathf.Max(1, Mathf.CeilToInt(crystal / (float)Mathf.Max(1, hitsPerOre)));
        }
    }

    private bool Live
    {
        get
        {
            if (Object == null) return false;
            if (!Object.Runner) return false;
            return Object.IsValid && Object.Runner.Exists(Object);
        }
    }

    // How fast its head's going (m/s), the fastest of the last moment.
    public float Swing
    {
        get { return Time.time - swungAt <= SwingLasts * 2f ? swung.magnitude : 0f; }
    }

    private void Awake()
    {
        if (item == null) item = GetComponent<GillaItem>();
        if (item != null)
        {
            item.Knocked = new Action<Vector3, Vector3, float, Collider>(HeldKnock);
        }
        Rigidbody body = GetComponent<Rigidbody>();
        if (body != null) body.centerOfMass = balance;
    }

    private void LateUpdate()
    {
        float dt = Time.deltaTime;
        if (dt <= 0f || item == null) return;
        if (Live) holder.Watch(Object);
        Vector3 t = transform.TransformPoint(tip);
        Vector3 e = transform.TransformPoint(edge);
        if (!started)
        {
            started = true;
            wasTip = t;
            wasEdge = e;
            return;
        }
        Vector3 vt = (t - wasTip) / dt;
        Vector3 ve = (e - wasEdge) / dt;
        Vector3 v = vt.sqrMagnitude >= ve.sqrMagnitude ? vt : ve;
        if (v.sqrMagnitude > MostSpeed * MostSpeed) v = Vector3.zero;   // put somewhere, not swung
        if (Time.time - swungAt > SwingLasts || swung.sqrMagnitude <= v.sqrMagnitude)
        {
            swung = v;
            swungAt = Time.time;
        }
        bool yours = item.Hand >= 0 && item.Mine && !item.Gone && !item.Swallowed;
        if (yours && swung.magnitude >= strikeSpeed && Time.time >= clangAt)
        {
            // Too fast to touch it on the way: what its points went through this frame.
            RaycastHit hit;
            if (OreOnTheWay(wasTip, t, out hit) || OreOnTheWay(wasEdge, e, out hit))
            {
                Hit(hit.point, hit.normal, swung.magnitude, hit.collider);
            }
        }
        wasTip = t;
        wasEdge = e;
    }

    private static bool OreOnTheWay(Vector3 from, Vector3 to, out RaycastHit found)
    {
        found = default(RaycastHit);
        Vector3 d = to - from;
        float length = d.magnitude;
        if (length < 1e-4f) return false;
        int n = Physics.RaycastNonAlloc(from, d / length, hits, length, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
        float best = float.MaxValue;
        bool any = false;
        for (int i = 0; i < n; i++)
        {
            Collider c = hits[i].collider;
            if (c == null || hits[i].distance >= best) continue;
            GillaOre ore = c.GetComponentInParent<GillaOre>();
            if (ore == null || ore.Shown == GillaOre.Kind.None) continue;
            best = hits[i].distance;
            found = hits[i];
            any = true;
        }
        return any;
    }

    // Held, it touched something (GillaHands, from GorillaLocomotion.Player's held shape).
    private void HeldKnock(Vector3 at, Vector3 faces, float speed, Collider on)
    {
        if (item == null || !item.Mine) return;
        if (Time.time - swungAt <= SwingLasts * 2f) speed = Mathf.Max(speed, swung.magnitude);
        Hit(at, faces, speed, on);
    }

    public void Hit(Vector3 at, Vector3 faces, float speed, Collider on)
    {
        if (item == null) return;
        if (!OnHead(at))
        {
            item.Knock(at, speed);
            return;
        }
        GillaOre ore = on != null ? on.GetComponentInParent<GillaOre>() : null;
        if (ore != null && ore.Shown != GillaOre.Kind.None && !ore.BrokeHere)
        {
            if (speed >= strikeSpeed)
            {
                if (Time.time < clangAt) return;
                clangAt = Time.time + Again;
                bool broke = ore.Struck(at, faces, MiningDamage);
                Buzz(broke ? 0.9f : 0.6f, broke ? 0.14f : 0.07f);
                return;
            }
            if (speed >= clangSpeed * 0.5f && Time.time >= clangAt)
            {
                clangAt = Time.time + Again;
                ore.Knocked(at, faces);
                Buzz(0.3f, 0.05f);
                return;
            }
        }
        if (speed >= clangSpeed)
        {
            if (Time.time < clangAt) return;
            clangAt = Time.time + Again;
            byte stuff = on != null ? StuffOf(on) : Stone;
            float hard = Mathf.Clamp01((speed - clangSpeed) / Mathf.Max(0.1f, strikeSpeed * 2.5f - clangSpeed));
            if (Live)
            {
                RPC_Clang(at, faces, stuff, hard);
            }
            else
            {
                Clang(at, faces, stuff, hard);
            }
            return;
        }
        item.Knock(at, speed);
    }

    // Whether a point (world) is on its head: near the line from one point through the head's middle to the
    // other.
    public bool OnHead(Vector3 at)
    {
        Vector3 p = transform.InverseTransformPoint(at);
        float scale = transform.lossyScale.x;
        if (scale <= 0f) scale = 1f;
        float reach = headReach / scale;
        return Off(p, tip, headMiddle) <= reach || Off(p, headMiddle, edge) <= reach;
    }

    // How far a point is from the segment a..b.
    private static float Off(Vector3 p, Vector3 a, Vector3 b)
    {
        Vector3 ab = b - a;
        float l2 = ab.sqrMagnitude;
        if (l2 < 1e-10f) return (p - a).magnitude;
        float k = Mathf.Clamp01(Vector3.Dot(p - a, ab) / l2);
        return (p - (a + ab * k)).magnitude;
    }

    private static byte StuffOf(Collider c)
    {
        Renderer renderer = c.GetComponentInParent<Renderer>();
        string name = "";
        if (renderer != null && renderer.sharedMaterial != null)
        {
            name = renderer.sharedMaterial.name.ToLowerInvariant();
        }
        string[] metals = new string[] { "metal", "steel", "iron", "rust", "pipe", "door", "locker", "grate", "vent" };
        for (int i = 0; i < metals.Length; i++)
        {
            if (name.Contains(metals[i])) return Metal;
        }
        string[] softs = new string[] { "wood", "plank", "carpet", "fabric", "cloth", "dirt", "grass", "mud", "foam" };
        for (int i = 0; i < softs.Length; i++)
        {
            if (name.Contains(softs[i])) return Soft;
        }
        return Stone;
    }

    [Rpc(RpcSources.All, RpcTargets.All)]
    public void RPC_Clang(Vector3 at, Vector3 normal, byte stuff, float hard, RpcInfo info = default)
    {
        if (!info.IsInvokeLocal)
        {
            PlayerRef from = info.Source;
            if (!holder.Is(Object, from))
            {
                GillaNetGuard.Ignore(this, "a clang from someone not holding it", 3);
                return;
            }
            if (!GillaNetGuard.Spend(from, GillaNetGuard.Kind.Clang, 6f, 8f))
            {
                GillaNetGuard.Ignore(this, "too many clangs", 3);
                return;
            }
            if (!GillaNetGuard.Near(from, at, 2.2f, 1.5f))
            {
                GillaNetGuard.Ignore(this, "a clang from too far", 3);
                return;
            }
        }
        Clang(at, normal, stuff > Metal ? Stone : stuff, Mathf.Clamp01(hard));
    }

    private void Clang(Vector3 at, Vector3 normal, byte stuff, float hard)
    {
        AudioClip[] clips;
        if (stuff == Metal) clips = metalSounds;
        else if (stuff == Stone) clips = stoneSounds;
        else clips = item != null ? item.knocks : null;
        if (clips == null || clips.Length == 0) clips = item != null ? item.knocks : null;
        float volume = (0.4f + 0.6f * hard) * Mathf.Clamp01(loudness);
        Sfx.Play(clips, at, volume, 0.93f, 1.08f);
        Buzz(0.3f + 0.6f * hard, 0.08f);
        if (!sparks || stuff == Soft || hard <= 0.15f) return;
        Sparks(at, normal, stuff == Metal ? 30 : 14, hard);
    }

    private static void Sparks(Vector3 at, Vector3 normal, int many, float hard)
    {
        if (sparkSystem == null) MakeSparks();
        if (sparkSystem == null) return;
        if (normal.sqrMagnitude < 1e-8f) normal = Vector3.up;
        normal.Normalize();
        ParticleSystem.EmitParams p = default(ParticleSystem.EmitParams);
        float pace = 0.75f + 0.5f * Mathf.Clamp01(hard);
        for (int i = 0; i < many; i++)
        {
            Vector3 d = normal * 0.8f + UnityEngine.Random.insideUnitSphere;
            float dot = Vector3.Dot(normal, d);
            if (dot < 0.1f) d += normal * (0.2f - dot);
            p.position = at + normal * 0.006f;
            p.velocity = d.normalized * (UnityEngine.Random.Range(2.2f, 6.5f) * pace);
            p.startLifetime = UnityEngine.Random.Range(0.12f, 0.42f);
            p.startSize = UnityEngine.Random.Range(0.0035f, 0.007f);
            p.startColor = new Color(1f, 0.85f, 0.5f, 1f);
            sparkSystem.Emit(p, 1);
        }
    }

    private static void MakeSparks()
    {
        Material material = Resources.Load<Material>("Gilla_PickSpark");
        if (material == null) material = Resources.Load<Material>("Gilla_Spark");
        if (material == null) return;
        GameObject go = new GameObject("MinePickSparks");
        DontDestroyOnLoad(go);
        sparkSystem = go.AddComponent<ParticleSystem>();
        sparkSystem.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
        ParticleSystem.MainModule main = sparkSystem.main;
        main.playOnAwake = false;
        main.loop = true;
        main.simulationSpace = ParticleSystemSimulationSpace.World;
        main.startSpeed = 0f;
        main.maxParticles = 300;
        main.gravityModifier = 1.1f;
        ParticleSystem.EmissionModule emission = sparkSystem.emission;
        emission.enabled = false;
        ParticleSystem.ShapeModule shape = sparkSystem.shape;
        shape.enabled = false;
        ParticleSystem.ColorOverLifetimeModule col = sparkSystem.colorOverLifetime;
        col.enabled = true;
        Gradient g = new Gradient();
        g.SetKeys(new GradientColorKey[] { new GradientColorKey(new Color(1f, 0.97f, 0.86f), 0f), new GradientColorKey(new Color(1f, 0.5f, 0.12f), 0.6f), new GradientColorKey(new Color(0.7f, 0.18f, 0.02f), 1f) },
            new GradientAlphaKey[] { new GradientAlphaKey(1f, 0f), new GradientAlphaKey(1f, 0.55f), new GradientAlphaKey(0f, 1f) });
        col.color = g;
        ParticleSystemRenderer r = sparkSystem.GetComponent<ParticleSystemRenderer>();
        r.sharedMaterial = material;
        r.renderMode = ParticleSystemRenderMode.Stretch;
        r.velocityScale = 0.016f;
        r.lengthScale = 1.5f;
        r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        r.receiveShadows = false;
        sparkSystem.Play();
    }

    private void Buzz(float strength, float seconds)
    {
        if (item == null) return;
        XRNode node;
        if (item.Hand == 0) node = XRNode.LeftHand;
        else if (item.Hand == 1) node = XRNode.RightHand;
        else return;
        InputDevice device = InputDevices.GetDeviceAtXRNode(node);
        if (device.isValid) device.SendHapticImpulse(0, Mathf.Clamp01(strength), seconds);
    }
}
