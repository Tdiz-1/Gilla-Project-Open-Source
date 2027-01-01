// ORIGINAL PROJECT ATTRIBUTION
// Project made by Tdiz (https://github.com/Tdiz-1). This notice must not be removed.
// Please preserve the original developer credits and attribution.
// This project contains substantial restoration, development,
// optimization, and implementation work by the credited developer.
// Future modifications and contributions should retain existing
// attribution and acknowledge the original work.

// Rebuilt from the decompiled shipped build (ISIL). A mining pick (Gilla_Item_WoodPickaxe: 5 hits to break
// the cave's crystal, no sparks; Gilla_Item_MetalPickaxe: 2 hits; the Ember/Obsidian ones: 1, the Ember's
// set damage 48). Held, its colliders are off (GillaHands), so it's told what it touches (HeldKnock -> Hit).
// A touch with its head (near the line from one point through the head's middle to the other) fast enough
// (strikeSpeed) on an ore strikes it (GillaOre.Struck: MiningDamage). Any touch fast enough (clangSpeed)
// clangs (heard by everyone: RPC_Clang); slower, it's the item's plain knock.
using System;
using System.Collections.Generic;
using Fusion;
using UnityEngine;
using UnityEngine.XR;

[DefaultExecutionOrder(200)]
public class GillaMinePick : NetworkBehaviour
{
    public GillaItem item;
    [Tooltip("Hits it takes to break the cave's purple crystal ore (the wood pickaxe 5, the metal one 2); the metal ores take as many as their health asks of the damage that makes (MiningDamage).")]
    public int hitsPerOre = 5;
    [Tooltip("What a strike takes off an ore, when above 0 (the Ember pickaxe's 48); 0: the crystal's health in hitsPerOre strikes.")]
    public int damage;
    [Tooltip("The middle of its head, and its two points, in its own coordinates (GillaSetup: from the model's Tip and Edge).")]
    public Vector3 headMiddle;
    [Tooltip("The middle of its head, and its two points, in its own coordinates (GillaSetup: from the model's Tip and Edge).")]
    public Vector3 tip;
    [Tooltip("The middle of its head, and its two points, in its own coordinates (GillaSetup: from the model's Tip and Edge).")]
    public Vector3 edge;
    [Tooltip("Where it balances, near the head (its own coordinates).")]
    public Vector3 balance = new Vector3(0f, 0.3f, 0f);
    [Tooltip("How fast its head has to be going to count as a hit on an ore (m/s); and to clang on stone or steel rather than knock.")]
    public float strikeSpeed = 2f;
    [Tooltip("How fast its head has to be going to count as a hit on an ore (m/s); and to clang on stone or steel rather than knock.")]
    public float clangSpeed = 1.6f;
    [Tooltip("How near its head a knock has to be to be the head's (m): near the line from one point through the head's middle to the other (the arms curve down to their points), so a hit with a point counts and the handle's doesn't.")]
    public float headReach = 0.07f;
    [Tooltip("Sparks off stone and steel (the metal one's; wood doesn't spark).")]
    public bool sparks = true;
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

    // What a strike takes off an ore: its set damage, else the crystal's health in hitsPerOre strikes.
    public int MiningDamage
    {
        get
        {
            if (damage > 0) return damage;
            int crystal = GillaOre.Kinds[(int)GillaOre.Kind.Amethyst].health;
            return Mathf.CeilToInt(crystal / (float)(hitsPerOre > 1 ? hitsPerOre : 1));
        }
    }

    private bool Live
    {
        get
        {
            if (Object == null) return false;
            NetworkObject o = Object;
            if (!o.Runner) return false;
            return o.Runner.Exists(o);
        }
    }

    // How fast its head's going (m/s), the fastest of the last moment.
    public float Swing
    {
        get { return swung.magnitude; }
    }

    private void Awake()
    {
        if (item == null) item = GetComponent<GillaItem>();
        item.Knocked = new Action<Vector3, Vector3, float, Collider>(HeldKnock);
        item.KnockLoudness = loudness;
        Rigidbody body;
        if (TryGetComponent<Rigidbody>(out body))
        {
            body.centerOfMass = balance;
        }
    }

    private void LateUpdate()
    {
        float dt = Time.deltaTime;
        if (dt <= 0f || item == null) return;
        Vector3 t = transform.TransformPoint(tip);
        Vector3 e = transform.TransformPoint(edge);
        if (!started)
        {
            wasTip = t;
            wasEdge = e;
            started = true;
        }
        Vector3 vt = (t - wasTip) / dt;
        Vector3 ve = (e - wasEdge) / dt;
        wasTip = t;
        wasEdge = e;
        Vector3 v = vt.sqrMagnitude < ve.sqrMagnitude ? ve : vt;
        // Faster than 40 m/s it was put somewhere, not swung; and it's only swung in a hand.
        if (v.sqrMagnitude > 1600f || item.Hand < 0) v = Vector3.zero;
        if (Time.time - swungAt > 0.09f || swung.sqrMagnitude < v.sqrMagnitude)
        {
            swung = v;
            swungAt = Time.time;
        }
    }

    // Held, it touched something (GillaHands, from GorillaLocomotion.Player's held shape).
    private void HeldKnock(Vector3 at, Vector3 faces, float speed, Collider on)
    {
        Hit(at, faces, speed, on);
    }

    public void Hit(Vector3 at, Vector3 faces, float speed, Collider on)
    {
        if (!item.Mine) return;
        if (OnHead(at))
        {
            speed = Mathf.Max(speed, swung.magnitude);
            if (on != null && speed >= strikeSpeed)
            {
                GillaOre ore = on.GetComponentInParent<GillaOre>();
                if (ore != null && ore.Shown != GillaOre.Kind.None && !ore.BrokeHere)
                {
                    bool takes = Takes(ore, MiningDamage);
                    ore.Struck(at, faces, MiningDamage);
                    if (takes) Buzz(0.7f, 0.1f);
                    else Buzz(0.3f, 0.05f);
                }
            }
        }
        // A strike goes on to clang as well (the build's order).
        if (speed < clangSpeed || on == null)
        {
            item.Knock(at, speed);
            return;
        }
        if (Time.time < clangAt) return;
        clangAt = Time.time + 0.2f;
        byte stuff = GillaPickaxe.StuffOf(on);
        float hard = Mathf.InverseLerp(clangSpeed, 6f, speed);
        if (Live)
        {
            RPC_Clang(at, faces, stuff, hard);
        }
        else
        {
            Clang(at, faces, stuff, hard);
        }
    }

    // The build calls GillaOre.Takes(int) here (whether this pick's hit can mine what's showing).
    private static bool Takes(GillaOre ore, int dealt)
    {
        return ore.Takes(dealt);
    }

    // Whether a point (world) is on its head: near the line from one point through the head's middle to the
    // other.
    public bool OnHead(Vector3 at)
    {
        Vector3 p = transform.InverseTransformPoint(at);
        return Mathf.Min(Off(p, tip, headMiddle), Off(p, headMiddle, edge)) < headReach;
    }

    // How far a point is from the segment a..b.
    private static float Off(Vector3 p, Vector3 a, Vector3 b)
    {
        Vector3 ab = b - a;
        float l2 = ab.sqrMagnitude;
        if (l2 <= 1e-8f) return Vector3.Distance(p, a);
        float k = Mathf.Clamp01(Vector3.Dot(p - a, ab) / l2);
        return (p - (a + ab * k)).magnitude;
    }

    [Rpc(RpcSources.All, RpcTargets.All)]
    public void RPC_Clang(Vector3 at, Vector3 normal, byte stuff, float hard, RpcInfo info = default)
    {
        if (!info.IsInvokeLocal)
        {
            if (!float.IsFinite(at.x) || !float.IsFinite(at.y) || !float.IsFinite(at.z)) return;
            if (!float.IsFinite(normal.x) || !float.IsFinite(normal.y) || !float.IsFinite(normal.z)) return;
            if (stuff > 2) return;
            if (float.IsNaN(hard) || float.IsInfinity(hard)) return;
        }
        normal = normal.sqrMagnitude <= 1e-6f ? Vector3.up : normal.normalized;
        Clang(at, normal, stuff, Mathf.Clamp01(hard));
    }

    private void Clang(Vector3 at, Vector3 normal, byte stuff, float hard)
    {
        AudioClip[] clips = null;
        if (stuff == 2) clips = metalSounds;
        else if (stuff == 1) clips = stoneSounds;
        if (clips == null || clips.Length == 0) clips = item.knocks;
        if (!item.JustKnocked)
        {
            Sfx.Play(clips, at, loudness * (0.4f + 0.6f * Mathf.Clamp01(hard)), 0.93f, 1.08f);
        }
        item.Hush(0.2f);
        Buzz(0.3f + 0.6f * Mathf.Clamp01(hard), 0.08f);
        if (hard <= 0.15f || stuff == 0 || !sparks) return;
        GillaPickaxe.Sparks(at, normal, stuff == 2 ? 30 : 14, hard);
    }

    private void Buzz(float strength, float seconds)
    {
        if (item == null) return;
        int hand = item.Hand;
        if (hand < 0 || hand > 1) return;
        InputDevice device = InputDevices.GetDeviceAtXRNode(hand == 0 ? XRNode.LeftHand : XRNode.RightHand);
        device.SendHapticImpulse(0, strength, seconds);
    }
}
