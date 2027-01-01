// ORIGINAL PROJECT ATTRIBUTION
// Project made by Tdiz (https://github.com/Tdiz-1). This notice must not be removed.
// Please preserve the original developer credits and attribution.
// This project contains substantial restoration, development,
// optimization, and implementation work by the credited developer.
// Future modifications and contributions should retain existing
// attribution and acknowledge the original work.

// Rebuilt from the decompiled shipped build (IL2CPP, Cpp2IL ISIL + ARM64).
// A sandbox prop (a crate, a drum, a gas can... a GillaItem with a NetworkObject). Its owner's headset
// (GillaItem.Mine) runs it: flying (or swung) at 2.2 m/s or more into a standing dummy it punches it
// (wounds punches where its gore says it was hit, GillaWounds.Hit) and knocks it; at 3 m/s or more it breaks
// (Breaks) or blows up (Explodes) on it. Landing hard breaks it (7.5 m/s) or sets it off (6 m/s); the press
// crushes it (Crushed), the shredder eats it (Shred) and a blast near it sets it off / breaks it a moment
// later (ChainFrom). Breaking, blowing up and shredding are shown to everyone (RPC_Broke / RPC_Blew /
// RPC_Shredded); a broken prop is recycled as an item (hidden, colliders off). An Extra (a button's prop:
// Spawner is whose) is taken away after lying still 5 minutes, or when its spawner leaves the room.
using System.Collections.Generic;
using Fusion;
using UnityEngine;
using UnityEngine.XR;

[RequireComponent(typeof(GillaItem))]
public class GillaSandboxProp : NetworkBehaviour
{
    public GillaItem item;
    [Tooltip("Its kind (its spot's name, GillaSpawnables.SandboxProp).")]
    public string kind = "Crate";
    [Tooltip("It breaks when it lands hard (or's crushed).")]
    public bool breaks = true;
    [Tooltip("It blows up instead (Blast), landing hard, crushed or near another blast.")]
    public bool explodes;
    public GillaBlast blast;
    [Tooltip("The punches it gives a dummy it flies into.")]
    public int wounds = 1;
    [Tooltip("How hard it knocks one (times its flat speed).")]
    public float shove = 0.6f;
    public AudioClip[] hitSounds;
    public AudioClip[] breakSounds;

    [Networked] public NetworkBool Extra { get; set; }
    [Networked] public PlayerRef Spawner { get; set; }

    public static readonly List<GillaSandboxProp> All = new List<GillaSandboxProp>();
    private Renderer[] renderers;
    private Vector3 middle;
    private Vector3 size;
    private float reach;
    private Vector3 lastAt;
    private Vector3 velocity;
    private bool lastSet;
    private bool broken;
    private bool extraHere;
    private float chainAt = -1f;
    private float stillSince = -1f;
    private float nextLeftCheck;
    private readonly Dictionary<GillaDummy, float> lastHit = new Dictionary<GillaDummy, float>();

    // Broken, or its item gone (recycled).
    public bool Broken
    {
        get { return broken || item == null || item.Gone; }
    }

    public bool Live
    {
        get { return Object != null && Object.IsValid; }
    }

    public bool IsExtra
    {
        get { return Live ? (bool)Extra : extraHere; }
    }

    // Its middle (its mesh's middle), in the world.
    public Vector3 Middle
    {
        get { return transform.TransformPoint(middle); }
    }

    // Half its biggest size.
    public float Reach
    {
        get { return reach; }
    }

    // RECOVERY: kept for project callers (not in build) — the build asks item.Mine everywhere.
    public bool Mine
    {
        get { return item != null && item.Mine; }
    }

    // Dropped by a button offline (no network state to say so).
    public void MarkExtraHere()
    {
        extraHere = true;
    }

    private void Awake()
    {
        if (item == null) item = GetComponent<GillaItem>();
        item.ForMonsters = true;
        renderers = GetComponentsInChildren<Renderer>();
        MeshFilter mf = GetComponentInChildren<MeshFilter>();
        if (mf != null && mf.sharedMesh != null)
        {
            Bounds b = mf.sharedMesh.bounds;
            middle = transform.InverseTransformPoint(mf.transform.TransformPoint(b.center));
            size = Vector3.Scale(b.size, mf.transform.lossyScale);
        }
        else
        {
            size = Vector3.one * 0.6f;
        }
        reach = Mathf.Max(size.x, size.y, size.z) * 0.5f;
    }

    private void OnEnable()
    {
        All.Add(this);
    }

    private void OnDisable()
    {
        All.Remove(this);
    }

    private void Update()
    {
        if (Broken) return;
        if (item.Swallowed) return;
        Vector3 at = Middle;
        float dt = Time.deltaTime;
        // its velocity: its body's while it flies free, else followed from where it's been
        if (item.Hand < 0 && !item.Body.isKinematic)
        {
            velocity = item.Body.linearVelocity;
        }
        else if (lastSet)
        {
            Vector3 v = (at - lastAt) / Mathf.Max(dt, 0.0001f);
            velocity += (v - velocity) * 0.6f;
        }
        else
        {
            velocity = Vector3.zero;
        }
        lastAt = at;
        lastSet = true;
        if (!item.Mine) return;

        // set off (or broken) by a blast near it a moment ago (ChainFrom)
        if (chainAt >= 0f && Time.time >= chainAt)
        {
            chainAt = -1f;
            if (explodes)
            {
                Blow(at);
                return;
            }
            if (breaks)
            {
                Break(at, Vector3.up * 3f);
                return;
            }
        }

        if (IsExtra)
        {
            // a button's prop lying still five minutes is taken away
            if (!item.Still)
            {
                stillSince = -1f;
            }
            else if (stillSince < 0f)
            {
                stillSince = Time.time;
            }
            else if (Time.time - stillSince > 300f)
            {
                Remove();
                return;
            }
            // and so is one whose spawner left
            if (Live && Time.time >= nextLeftCheck)
            {
                nextLeftCheck = Time.time + 1f;
                if (SpawnerLeft())
                {
                    Remove();
                    return;
                }
            }
        }

        float speed = velocity.magnitude;
        if (speed < 2.2f) return;
        foreach (GillaDummy d in GillaDummy.All)
        {
            if (d == null || !d.Alive || !d.Standing || d.head == null) continue;
            Vector3 onPole;
            if (d.FromBody(at, out onPole) > reach) continue;
            float when;
            if (lastHit.TryGetValue(d, out when) && Time.time - when < 0.5f) continue;
            lastHit[d] = Time.time;
            Hit(d, at, onPole, speed);
        }
    }

    // Into a dummy (c: where it is; onPole: the nearest point on the dummy's pole).
    private void Hit(GillaDummy d, Vector3 c, Vector3 onPole, float speed)
    {
        Vector3 flat = Vector3.ProjectOnPlane(c - onPole, Vector3.up).normalized;
        GoreSection section = GoreSection.Head;
        Vector3 point = onPole + flat * 0.2f;
        if (d.tearing != null)
        {
            GillaWounds w = GillaWounds.On(d.tearing);
            if (w == null || !w.Hit(c, reach + 0.2f, velocity, out section, out point))
            {
                // no gore to ask: its torso below the head, its head above, on its skin
                section = c.y <= d.head.position.y - 0.12f ? GoreSection.Torso : GoreSection.Head;
                point = onPole + flat * 0.2f;
            }
            for (int i = 0; i < wounds; i++)
            {
                if (!d.Alive) break;
                d.Punch(section, point);
            }
        }
        if (d.Alive)
        {
            d.Shove(new Vector3(velocity.x, 0f, velocity.z) * shove + Vector3.up * Mathf.Min(speed * 0.12f, 1.5f));
        }
        // felt in the hand swinging it
        if (item.Hand == 0 || item.Hand == 1)
        {
            InputDevices.GetDeviceAtXRNode(item.Hand == 0 ? XRNode.LeftHand : XRNode.RightHand)
                .SendHapticImpulse(0u, Mathf.Clamp01(speed / 6f), 0.12f);
        }
        if (speed >= 3f && explodes)
        {
            Blow(c);
            return;
        }
        if (speed >= 3f && breaks)
        {
            Break(point, velocity);
            return;
        }
        Sfx.Play(hitSounds, point, Mathf.Clamp(speed / 6f, 0.35f, 1f), 0.9f, 1.1f);
        // a thrown one bounces off it
        if (item.Hand < 0 && !item.Body.isKinematic)
        {
            // RECOVERY: unsure — the x/y factor's immediate didn't disassemble; z is 0.25 (taken for all three)
            item.Body.linearVelocity = Vector3.up - velocity * 0.25f;
        }
    }

    private void OnCollisionEnter(Collision hit)
    {
        if (Broken) return;
        if (item.Hand >= 0) return;
        if (!item.Mine) return;
        stillSince = -1f;
        float speed = hit.relativeVelocity.magnitude;
        if (speed >= 6f && explodes)
        {
            Blow(Middle);
            return;
        }
        if (speed < 7.5f || !breaks) return;
        Break(hit.GetContact(0).point, -hit.relativeVelocity);
    }

    // Under the press (GillaSandboxPress): blown up, or broken out flat around it.
    public void Crushed()
    {
        if (Broken) return;
        if (!item.Mine) return;
        if (item.Hand >= 0) return;
        Vector3 at = Middle;
        if (explodes)
        {
            Blow(at);
            return;
        }
        Vector3 outward = new Vector3(Random.Range(-1f, 1f), 0f, Random.Range(-1f, 1f)).normalized;
        // RECOVERY: unsure — the x/y factor's immediate didn't disassemble; z is 4 (taken for all three)
        Break(at, outward * 4f + Vector3.down);
    }

    // In the shredder's hopper (GillaSandboxShredder, on the headset it's Mine on): eaten, for everyone
    // (RPC_Shredded). An explosive one goes off in there instead.
    public void Shred()
    {
        if (Broken) return;
        if (!item.Mine) return;
        if (item.Hand >= 0) return;
        if (explodes)
        {
            Blow(Middle);
            return;
        }
        if (Live) RPC_Shredded();
        else ShreddedHere();
        Gone();
    }

    [Rpc(RpcSources.StateAuthority, RpcTargets.All)]
    private void RPC_Shredded(RpcInfo info = default)
    {
        if (!Heard(info)) return;
        if (info.IsInvokeLocal)
        {
            ShreddedHere();
            return;
        }
        ShreddedHere();
    }

    // The shredder takes a copy of it in (and its chunks out); it's hidden.
    private void ShreddedHere()
    {
        if (broken) return;
        GillaSandboxShredder s = GillaSandboxShredder.Instance;
        if (s != null)
        {
            AudioClip[] crunch = breakSounds == null || breakSounds.Length == 0 ? hitSounds : breakSounds;
            s.TakeProp(this, renderers, middle, size, crunch, hitSounds);
        }
        broken = true;
        Hide();
    }

    // A blast here: every prop of yours near it, nothing solid between, goes off (explosive, 3.2 m) or
    // breaks (1.8 m) a moment later.
    public static void ChainFrom(Vector3 at)
    {
        foreach (GillaSandboxProp p in All)
        {
            if (p == null || p.Broken) continue;
            if (p.chainAt >= 0f) continue;
            if (p.item == null || !p.item.Mine) continue;
            if (p.item.Hand >= 0) continue;
            Vector3 end = p.Middle;
            float dist = (end - at).magnitude;
            if (dist < 0.05f) continue;
            if (!(dist <= 3.2f && p.explodes) && !(dist <= 1.8f && p.breaks)) continue;
            if (Physics.Linecast(at, end, -5893, QueryTriggerInteraction.Ignore)) continue;
            p.chainAt = Time.time + dist * 0.05f + Random.Range(0.03f, 0.08f);
        }
    }

    private void Break(Vector3 at, Vector3 way)
    {
        if (broken) return;
        if (item.Hand >= 0) GillaHands.Drop(item);
        if (Live) RPC_Broke(at, way);
        else Shatter(at, way);
        Gone();
    }

    private void Blow(Vector3 at)
    {
        if (broken) return;
        if (item.Hand >= 0) GillaHands.Drop(item);
        if (Live) RPC_Blew(at);
        else BlewHere(at);
        Gone();
    }

    // Done with: its item is recycled (hidden), still and not to be touched.
    private void Gone()
    {
        item.Recycle();
        item.Body.isKinematic = true;
        Collider[] colliders = item.Colliders;
        for (int i = 0; i < colliders.Length; i++)
        {
            if (colliders[i] != null) colliders[i].enabled = false;
        }
    }

    // Its spawner's no longer in the room.
    private bool SpawnerLeft()
    {
        if (!Live || Runner == null) return false;
        PlayerRef by = Spawner;
        if (by == PlayerRef.None) return false;
        foreach (PlayerRef p in Runner.ActivePlayers)
        {
            if (p == by) return false;
        }
        return true;
    }

    private void Remove()
    {
        if (item.Hand >= 0) GillaHands.Drop(item);
        broken = true;
        if (Live)
        {
            if (Object != null && Object.HasStateAuthority && Runner != null && Runner.IsRunning) Runner.Despawn(Object);
            return;
        }
        Destroy(gameObject);
    }

    [Rpc(RpcSources.StateAuthority, RpcTargets.All)]
    private void RPC_Broke(Vector3 at, Vector3 way, RpcInfo info = default)
    {
        if (!Heard(info)) return;
        if (!Fine(at) || !Fine(way)) return;
        Shatter(at, Vector3.ClampMagnitude(way, 12f));
    }

    [Rpc(RpcSources.StateAuthority, RpcTargets.All)]
    private void RPC_Blew(Vector3 at, RpcInfo info = default)
    {
        if (!Heard(info)) return;
        if (!info.IsInvokeLocal)
        {
            if (!explodes) return;
            if (!GillaSandbox.InSandboxRoom) return;
            if (!Fine(at)) return;
        }
        BlewHere(at);
    }

    private void BlewHere(Vector3 at)
    {
        if (broken) return;
        broken = true;
        Hide();
        if (blast != null)
        {
            // GillaBlast.Go chains the props near it (ChainFrom) itself.
            GillaBlast.Go(blast, at, Middle, false);
        }
    }

    // In pieces: chunks cut from its own box fly off along way (GillaPropDebris), and it's hidden.
    private void Shatter(Vector3 at, Vector3 way)
    {
        if (broken) return;
        broken = true;
        Hide();
        Sfx.Play(breakSounds, at, 1f, 0.9f, 1.08f);
        Material look = renderers != null && renderers.Length > 0 && renderers[0] != null ? renderers[0].sharedMaterial : null;
        GillaPropDebris.Burst(transform, middle, size, look, way);
    }

    private void Hide()
    {
        for (int i = 0; i < renderers.Length; i++)
        {
            if (renderers[i] != null) renderers[i].enabled = false;
        }
        Collider[] colliders = item.Colliders;
        for (int i = 0; i < colliders.Length; i++)
        {
            if (colliders[i] != null) colliders[i].enabled = false;
        }
    }

    // The RPC gate: always from us; heard from another headset only while it's active.
    private bool Heard(RpcInfo info)
    {
        return info.IsInvokeLocal || isActiveAndEnabled;
    }

    private static bool Fine(Vector3 v)
    {
        return float.IsFinite(v.x) && float.IsFinite(v.y) && float.IsFinite(v.z);
    }
}
