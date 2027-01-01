// ORIGINAL PROJECT ATTRIBUTION
// Project made by Tdiz (https://github.com/Tdiz-1). This notice must not be removed.
// Please preserve the original developer credits and attribution.
// This project contains substantial restoration, development,
// optimization, and implementation work by the credited developer.
// Future modifications and contributions should retain existing
// attribution and acknowledge the original work.

// Rebuilt from the decompiled IL2CPP build (Cpp2IL ISIL of the newest build), not the original source.
// The pickaxe: swung, its spike and its chisel go into players, dummies, bodies and monsters (and stay in,
// slid and levered by the hand till they tear out); drawn slowly along someone's skin it scratches a line
// of blood on them (Scrapes / Scratch); off anything else it clangs (sparks) or knocks. The Pickaxe
// monster's own pick (fierce, MonsterPick) holds, pries and bursts them (GillaPickaxe.Fierce.cs).
using System;
using System.Collections.Generic;
using System.Reflection;
using Fusion;
using UnityEngine;

[DefaultExecutionOrder(200)]
public partial class GillaPickaxe : NetworkBehaviour
{
    private enum Into : byte
    {
        Nothing = 0,
        Player = 1,
        Dummy = 2,
        Body = 3,
        Monster = 4
    }

    private struct Landed
    {
        public Into into;
        public int id;
        public NetworkId thing;
        public GoreSection section;
        public Vector3 point;
    }

    private struct Skin
    {
        public Into into;
        public int id;
        public NetworkId thing;
        public GoreSection section;
        public Vector3 world;
        public Vector3 body;
        public Vector3 normal;
        public float inside;
        public GillaWounds wounds;
        public GillaCorpse corpse;
    }

    private const int Spike = 0;
    private const int Chisel = 1;
    private const byte JustHurts = 0;
    private const byte Counts = 1;
    private const byte Kills = 2;
    internal const byte Soft = 0;
    internal const byte Stone = 1;
    internal const byte Metal = 2;
    public GillaItem item;
    [Header("The model (GillaSetup: from its Tip, TipBase and Edge)")]
    public Vector3 spikeTip;
    public Vector3 spikeBase;
    public Vector3 edgeTip;
    public Vector3 edgeBase;
    [Tooltip("Where it balances, near the head (its own coordinates).")]
    public Vector3 balance = new Vector3(0f, 0.5f, 0f);
    [Tooltip("The same mesh in Gilla/PickWet, drawn over it once it's been in anything.")]
    public Renderer wet;
    [Header("Going in")]
    [Tooltip("How nearly an end has to be going the way it points to go in (the cosine: 1 dead straight).")]
    public float inLine = 0.6f;
    [Tooltip("Where how hard it lands starts from (m/s); going this fast or faster it goes as far in as it can in one go; any other way, this fast or faster and it's a knock on them.")]
    public float pushSpeed = 0.7f;
    [Tooltip("Where how hard it lands starts from (m/s); going this fast or faster it goes as far in as it can in one go; any other way, this fast or faster and it's a knock on them.")]
    public float hardSpeed = 6f;
    [Tooltip("Where how hard it lands starts from (m/s); going this fast or faster it goes as far in as it can in one go; any other way, this fast or faster and it's a knock on them.")]
    public float knockSpeed = 2f;
    [Tooltip("The slowest an end has to be going, point first, to go in at all (m/s): slower, it rests on them, and drawn along them scratches them.")]
    public float stabSpeed = 2.2f;
    [Tooltip("How hard it has to hit a pane of glass to break it (m/s); an ore too.")]
    public float glassSpeed = 2.5f;
    [Tooltip("What a hit takes off an ore's health (GillaOre.Kinds: copper 10, silver 20, gold 32, the crystal 15; Animal Company's pickaxe's 8).")]
    public int miningDamage = 8;
    [Tooltip("How close the tip has to be to them (m).")]
    public float reach = 0.025f;
    [Tooltip("How far it goes in as it lands (m): pushed, and at its hardest. The chisel's a wide edge: chiselIn of that.")]
    public Vector2 firstIn = new Vector2(0.012f, 0.13f);
    public float chiselIn = 0.45f;
    [Tooltip("How far in it has to be to do its harm (m). Short of this it's a scratch.")]
    public float countsAt = 0.03f;
    [Tooltip("How far in a skull lets it, at a player's size (m).")]
    public float skullStops = 0.09f;
    [Tooltip("The holes it leaves, in the body's coordinates: the spike's and the chisel's (a fist's is about 0.035).")]
    public float holeRadius = 0.016f;
    [Tooltip("The holes it leaves, in the body's coordinates: the spike's and the chisel's (a fist's is about 0.035).")]
    public float chiselRadius = 0.022f;
    [Header("In")]
    [Tooltip("How fast it slides in and out, however hard your hand's going (m/s).")]
    public float pushRate = 0.3f;
    [Header("In")]
    [Tooltip("How fast it slides in and out, however hard your hand's going (m/s).")]
    public float pullRate = 0.75f;
    [Tooltip("How far it can be levered off the way it went in (degrees): in someone alive, and in a body.")]
    public float leverMost = 28f;
    [Tooltip("How far it can be levered off the way it went in (degrees): in someone alive, and in a body.")]
    public float bodyLeverMost = 45f;
    [Tooltip("How far your hand can get from it before it tears out (m): out of someone alive, and out of a body.")]
    public float yanksAt = 0.24f;
    [Tooltip("How far your hand can get from it before it tears out (m): out of someone alive, and out of a body.")]
    public float bodyYanksAt = 0.55f;
    [Header("A monster")]
    [Tooltip("Its harm to a monster (their health's about 400; a stick of dynamite at its worst, 120): anywhere, and in the head.")]
    public float monsterHarm = 45f;
    [Header("A monster")]
    [Tooltip("Its harm to a monster (their health's about 400; a stick of dynamite at its worst, 120): anywhere, and in the head.")]
    public float monsterHeadHarm = 160f;
    [Tooltip("The Pickaxe monster's own pick (MonsterPick makes it so): in an ape (or a dummy) Fierce Kills At of the way it can go in, it kills them, wherever it is.")]
    public bool fierce;
    [Tooltip("How far in, of the way it can go (through a limb or the body, or to the skull), a fierce pick kills.")]
    [Range(0f, 1f)]
    public float fierceKillsAt = 0.45f;
    [Tooltip("Torn out of a body, it throws the body on with the hand's speed, times this...")]
    public float fling = 0.9f;
    [Tooltip("...at most this fast (m/s).")]
    public float flingMost = 11f;
    [Header("Sounds")]
    public AudioClip[] stabSounds;
    public AudioClip[] skullSounds;
    public AudioClip[] slideSounds;
    public AudioClip[] pullSounds;
    public AudioClip[] stoneSounds;
    public AudioClip[] metalSounds;
    [Tooltip("How loud all its sounds are, its knocks too (the user, 2026-11-11: \"pickaxe sounds are way too loud like every sound that plays from the pickaxe\"): in your hand it's right by your ear.")]
    [Range(0, 1)]
    public float loudness = 0.4f;
    private const float Stick = 0.012f;
    private const float HandSlides = 0.26f;
    private const float FollowsThrough = 0.35f;
    private const float Gives = 4f;
    private const float SwingLasts = 0.09f;
    private const float MostSpeed = 40f;
    private const float ComesBackIn = 0.12f;
    private const float SlidesFrom = 0.05f;
    private const float Slips = 0.05f;
    private const float PullStiff = 260f;
    private const float PullDamp = 22f;
    private const float PullHardest = 70f;
    private const float ScratchReach = 0.012f;
    private const float ScratchStep = 0.025f;
    private const float ScratchJump = 0.25f;
    private const float ScratchWidth = 0.0055f;
    // How close the tip has to be to skin to draw on it: to start a line, and (a bit further) to keep one
    // going (the build's two-float table at 0x119E898, read by Scrapes as scraping ? [0] : [1]).
    private static readonly float[] ScratchReaches = { 0.025f, ScratchReach };
    private static readonly int TipId = Shader.PropertyToID("_Tip");
    private static readonly int EdgeId = Shader.PropertyToID("_Edge");
    private static readonly int DryId = Shader.PropertyToID("_Dry");
    private Into into;
    private int end;
    private int targetId;
    private int bodyId;
    private GoreSection section;
    private Vector3 point;
    private Transform on;
    private Vector3 onLocal;
    private Vector3 axisOn;
    private Quaternion turnOn;
    private float depth;
    private float mostIn;
    private float stuckAt;
    private float slidWas;
    private float slideAt;
    private float hiddenSince = -1f;
    // the depth's been gone (its holder's Depth at nothing) since (-1: it hasn't)
    private float depthGoneSince = -1f;
    private bool harmed;
    private bool through;
    // how hard it went in this time (0 to 1)
    private float hardIn;
    private NetworkApe ape;
    private Dismemberment copy;
    private GillaDummy dummy;
    private MonsterBrain monster;
    private Rigidbody pulls;
    private Vector3 pullTo;
    private readonly Vector3[] was = new Vector3[2];
    private readonly Vector3[] swung = new Vector3[2];
    private readonly float[] swungAt = new float[2];
    private readonly float[] wetTo = new float[2];
    private float againAt;
    // how long after a knock, and after it's come out, before it can land again (s)
    // RECOVERY: unsure — the build sets these in its constructor (packed stores the decompile lost): the old
    // project's 0.3 (knock) and 0.4 (out) are kept.
    private float knockAgain = 0.3f;
    private float outAgain = 0.4f;
    private float clangAt;
    private float comeFor;
    private Vector3 comeFrom;
    private Quaternion comeTurn;
    private int heldWas = -1;
    private float wetAt = -1f;
    private float wetSaid = -100f;
    private bool wetChanged;
    private Vector3 tipOnMesh;
    private Vector3 edgeOnMesh;
    private float perMesh = 1f;
    private MaterialPropertyBlock props;
    // where the end that's in was last frame, and how fast it's going (smoothed): the hand's swing
    private Vector3 handWas;
    private Vector3 handGoing;
    private static GillaGoreAssets gore;
    private static ParticleSystem sparks;
    private static ParticleSystem flash;
    private static readonly List<Collider> found = new List<Collider>();
    // where each ape's head was, when, and how fast it was going (HeadGoing), and those to forget
    private static readonly Dictionary<NetworkApe, (Vector3 at, float when, Vector3 going)> heads = new Dictionary<NetworkApe, (Vector3 at, float when, Vector3 going)>();
    private static readonly List<NetworkApe> gone = new List<NetworkApe>();
    private readonly bool[] scraping = new bool[2];
    private readonly Skin[] scrapedFrom = new GillaPickaxe.Skin[2];

    [Networked]
    private float Depth { get; set; }

    [Networked]
    private Vector3 PullTo { get; set; }

    [Networked]
    private NetworkBool Pulling { get; set; }

    // The gore's sounds and looks (Resources/GillaGore).
    private static GillaGoreAssets Gore
    {
        get
        {
            if (gore == null)
            {
                gore = Resources.Load<GillaGoreAssets>("GillaGore");
            }
            return gore;
        }
    }

    // It's in something.
    public bool StuckIn
    {
        get { return into != Into.Nothing; }
    }

    private bool Live
    {
        get
        {
            NetworkObject o = Object;
            if (o == null)
            {
                return false;
            }
            return o.Runner;
        }
    }

    private static Material Spray
    {
        get
        {
            GillaGoreAssets g = Gore;
            return g != null ? g.spray : null;
        }
    }

    private Vector3 HoleOn
    {
        get
        {
            return Tip(end) - Along(end) * depth;
        }
    }

    private Vector3 Tip(int e)
    {
        return e != 0 ? edgeTip : spikeTip;
    }

    private Vector3 Base(int e)
    {
        return e != 0 ? edgeBase : spikeBase;
    }

    private Vector3 Along(int e)
    {
        Vector3 d = e != 0 ? edgeTip - edgeBase : spikeTip - spikeBase;
        return d.normalized;
    }

    private float Blade(int e)
    {
        if (e == 0)
        {
            return (spikeTip - spikeBase).magnitude;
        }
        return (edgeTip - edgeBase).magnitude;
    }

    private void Awake()
    {
        if (item == null)
        {
            item = GetComponent<GillaItem>();
        }
        // RECOVERY: unsure — the build writes 257 to the item at +47 (two flags set true at once); one is
        // taken as ForMonsters (the old project's), the other is a GillaItem flag the project lacks.
        item.ForMonsters = true;
        item.Knocked = new Action<Vector3, Vector3, float, Collider>(HeldKnock);
        item.KnockLoudness = loudness;
        Rigidbody body = GetComponent<Rigidbody>();
        body.centerOfMass = balance;
        if (wet != null)
        {
            wet.enabled = false;
            tipOnMesh = wet.transform.InverseTransformPoint(transform.TransformPoint(spikeTip));
            edgeOnMesh = wet.transform.InverseTransformPoint(transform.TransformPoint(edgeTip));
            perMesh = wet.transform.InverseTransformVector(transform.up).magnitude;
        }
        Remember();
    }

    public override void Spawned()
    {
        Remember();
    }

    private void Remember()
    {
        for (int e = 0; e < 2; e++)
        {
            was[e] = transform.TransformPoint(Tip(e));
            swung[e] = Vector3.zero;
        }
    }

    private void LateUpdate()
    {
        float dt = Time.deltaTime;
        if (dt <= 0f || item == null)
        {
            return;
        }
        // bound to something (worn, a monster's hand): drawn where it is
        if (item.Bound && item.Follow != null)
        {
            transform.SetPositionAndRotation(item.Follow.position, item.Follow.rotation);
        }
        int hand = item.Hand;
        if (hand != heldWas)
        {
            againAt = Mathf.Max(againAt, Time.time + 0.2f);
            heldWas = hand;
        }
        // how fast the end that's in (or was last) goes: the hand's swing, smoothed
        Vector3 tip = transform.TransformPoint(Tip(end));
        Vector3 v = (tip - handWas) / dt;
        handGoing = handGoing + (v - handGoing) * 0.5f;
        if (handGoing.sqrMagnitude > MostSpeed * MostSpeed)
        {
            handGoing = Vector3.zero;
        }
        handWas = tip;
        if (into != Into.Nothing)
        {
            InIt(dt);
        }
        else
        {
            if (0f < comeFor && item.Hand >= 0)
            {
                CameFrom(dt);
            }
            Swings(dt);
        }
        Wets();
        if (item.Mine && item.Hand >= 0)
        {
            GillaHands.InHand(item.Hand, item);
            PinsHand();
        }
    }

    private void Swings(float dt)
    {
        bool notMine = item == null || !item.Mine || item.Gone;
        for (int e = 0; e < 2; e++)
        {
            Vector3 from = was[e];
            Vector3 to = transform.TransformPoint(Tip(e));
            was[e] = to;
            Vector3 v = (to - from) / dt;
            float sq = v.sqrMagnitude;
            if (MostSpeed * MostSpeed < sq)
            {
                swung[e] = Vector3.zero;
                continue;
            }
            if (Time.time - swungAt[e] > SwingLasts || swung[e].sqrMagnitude < sq)
            {
                swung[e] = v;
                swungAt[e] = Time.time;
            }
            float speed = swung[e].magnitude;
            if (notMine || Time.time < againAt)
            {
                scraping[e] = false;
                continue;
            }
            // thrown: off a wall it clangs
            if (item.Hand < 0 && Clangs(from, to, speed))
            {
                continue;
            }
            if (Mathf.Min(stabSpeed, knockSpeed) <= speed)
            {
                if (Looks(e, from, to, swung[e], speed))
                {
                    return;
                }
            }
            if (item.Hand >= 0)
            {
                // pushed slowly onto them, point first: it goes in
                if (ComesOnto(e, to, swung[e]))
                {
                    return;
                }
                // or it's drawn along their skin
                Scrapes(e, to);
            }
            else
            {
                scraping[e] = false;
            }
        }
    }

    private void HeldKnock(Vector3 at, Vector3 faces, float speed, Collider on)
    {
        if (item == null || !item.Mine || into != Into.Nothing)
        {
            return;
        }
        // as hard as the end that hit was going
        for (int e = 0; e < 2; e++)
        {
            Vector3 tip = transform.TransformPoint(Tip(e));
            if ((tip - at).sqrMagnitude < 0.04f)
            {
                float s = swung[e].magnitude;
                if (speed <= s)
                {
                    speed = s;
                }
            }
        }
        // an ore struck hard enough
        if (on != null && glassSpeed <= speed)
        {
            GillaOre ore = on.GetComponentInParent<GillaOre>();
            if (ore != null && ore.Shown != GillaOre.Kind.None)
            {
                bool took = ore.Struck(at, faces, miningDamage);
                // RECOVERY: unsure — the build picks the buzz's length (0.2 or 0.1 s, at 0.7) on a branch the
                // decompile lost; taken as a longer buzz when the strike took.
                Buzz(0.7f, took ? 0.2f : 0.1f);
                return;
            }
        }
        // a pane of glass struck hard enough breaks
        if (on != null && glassSpeed <= speed)
        {
            GillaGlass glass;
            if (on.TryGetComponent<GillaGlass>(out glass) && !GlassBroken(glass))
            {
                glass.Struck(at, -(faces * speed) * 0.6f);
                Buzz(0.8f, 0.12f);
                return;
            }
        }
        if (speed < knockSpeed)
        {
            item.Knock(at, speed);
            return;
        }
        if (Time.time < clangAt)
        {
            return;
        }
        clangAt = Time.time + 0.2f;
        byte stuff = on != null ? StuffOf(on) : Stone;
        float hard = knockSpeed != hardSpeed ? Mathf.Clamp01((speed - knockSpeed) / (hardSpeed - knockSpeed)) : 0f;
        if (Live)
        {
            RPC_Clang(at, faces, stuff, hard);
        }
        else
        {
            Clang(at, faces, stuff, hard);
        }
    }

    // RECOVERY: kept for the project (GillaGlass.broken is private here; the build reads the field itself).
    private static FieldInfo glassBroken;
    private static bool GlassBroken(GillaGlass glass)
    {
        if (glassBroken == null)
        {
            glassBroken = typeof(GillaGlass).GetField("broken", BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);
        }
        return glassBroken != null && (bool)glassBroken.GetValue(glass);
    }

    private bool Clangs(Vector3 from, Vector3 to, float speed)
    {
        if (speed < knockSpeed || Time.time < clangAt)
        {
            return false;
        }
        RaycastHit hit;
        if (!Physics.Linecast(from, to, out hit, -5893, QueryTriggerInteraction.Ignore))
        {
            return false;
        }
        clangAt = Time.time + 0.2f;
        byte stuff = StuffOf(hit.collider);
        float hard = knockSpeed != hardSpeed ? Mathf.Clamp01((speed - knockSpeed) / (hardSpeed - knockSpeed)) : 0f;
        if (Live)
        {
            RPC_Clang(hit.point, hit.normal, stuff, hard);
        }
        else
        {
            Clang(hit.point, hit.normal, stuff, hard);
        }
        return true;
    }

    internal static byte StuffOf(Collider c)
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
            if (name.Contains(metals[i]))
            {
                return Metal;
            }
        }
        string[] softs = new string[] { "wood", "plank", "carpet", "fabric", "cloth", "dirt", "grass", "mud", "foam" };
        for (int i = 0; i < softs.Length; i++)
        {
            if (name.Contains(softs[i]))
            {
                return Soft;
            }
        }
        return Stone;
    }

    private static bool Fine(Vector3 v)
    {
        return float.IsFinite(v.x) && float.IsFinite(v.y) && float.IsFinite(v.z);
    }

    // A wound on one of the body's sections, at a real point near it.
    private static bool OnBody(byte section, Vector3 point)
    {
        return section <= 5 && Fine(point) && point.sqrMagnitude < 100f;
    }

    [Rpc(RpcSources.All, RpcTargets.All)]
    public void RPC_Clang(Vector3 at, Vector3 normal, byte stuff, float hard, RpcInfo info = default)
    {
        if (!Fine(at) || !Fine(normal) || stuff > 2 || float.IsNaN(hard) || float.IsInfinity(hard)) return;
        float m = normal.magnitude;
        if (m <= 1e-6f) return;
        normal = m > 1e-5f ? normal / m : Vector3.zero;
        Clang(at, normal, stuff, Mathf.Clamp01(hard));
    }

    private void Clang(Vector3 at, Vector3 normal, byte stuff, float hard)
    {
        if (!item.JustKnocked)
        {
            AudioClip[] clips;
            if (stuff == Stone)
            {
                clips = stoneSounds;
            }
            else if (stuff == Metal)
            {
                clips = metalSounds;
            }
            else
            {
                clips = item.knocks;
            }
            Sfx.Play(clips, at, loudness * (Mathf.Clamp01(hard) * 0.6f + 0.4f), 0.93f, 1.08f);
            item.Hush(0.2f);
        }
        Buzz(Mathf.Clamp01(hard) * 0.6f + 0.3f, 0.08f);
        if (stuff == Soft || hard <= 0.15f)
        {
            return;
        }
        Sparks(at, normal, stuff != Metal ? 14 : 30, hard);
    }

    internal static void Sparks(Vector3 at, Vector3 normal, int many, float hard)
    {
        if (sparks == null)
        {
            MakeSparks();
        }
        if (sparks == null)
        {
            return;
        }
        ParticleSystem.EmitParams p = default(ParticleSystem.EmitParams);
        p.position = at + normal * 0.012f;
        p.velocity = Vector3.zero;
        p.startLifetime = 0.08f;
        p.startSize = Mathf.Clamp01(hard) * 0.045f + 0.045f;
        flash.Emit(p, 1);
        if (many < 1)
        {
            return;
        }
        float pace = Mathf.Clamp01(hard) * 0.5f + 0.75f;
        for (; many > 0; many--)
        {
            Vector3 d = normal * 0.8f + UnityEngine.Random.insideUnitSphere;
            float dot = Vector3.Dot(normal, d);
            if (dot < 0.1f)
            {
                d += normal * (0.1f - dot);
            }
            p.position = at + normal * 0.006f;
            p.velocity = d.normalized * (UnityEngine.Random.Range(2.2f, 6.5f) * pace);
            p.startLifetime = UnityEngine.Random.Range(0.12f, 0.42f);
            p.startSize = UnityEngine.Random.Range(0.0035f, 0.007f);
            sparks.Emit(p, 1);
        }
    }
}
