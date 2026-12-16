// ORIGINAL PROJECT ATTRIBUTION
// Please preserve the original developer credits and attribution.
// This project contains substantial restoration, development,
// optimization, and implementation work by the credited developer.
// Future modifications and contributions should retain existing
// attribution and acknowledge the original work.

// Reconstructed for the restored project from the shipped build's metadata (no method bodies survived).
// A sandbox prop (a crate, a barrel, a gas can... a GillaItem with a NetworkObject): picked up and
// thrown like any item, it knocks the dummies it flies into (a wound or two, a knock), breaks when it
// lands hard enough (Breaks: shatters into pieces, for everyone: RPC_Broke) or blows up (Explodes: a
// GillaBlast, for everyone: RPC_Blew; a blast near it sets it off too, ChainFrom), the press
// crushes it (Crushed) and the shredder eats it (Shred, for everyone: RPC_Shredded). The sandbox stocks its spots with these; an Extra is one a player's button
// dropped (Spawner: whose), gone when they leave the room. Offline it's all local.
// The shipped build had no MonoScript for it in its scenes: its prefabs came with content this
// project doesn't have (GillaSpawnables.sandboxProps is empty and no NetworkObject prefab of one is
// registered with Fusion), so none is ever spawned here.
using System.Collections.Generic;
using Fusion;
using UnityEngine;

public class GillaSandboxProp : NetworkBehaviour
{
    public GillaItem item;
    [Tooltip("Its kind (its spot's name, GillaSpawnables.SandboxProp).")]
    public string kind = "";
    [Tooltip("It breaks when it lands hard (or's crushed).")]
    public bool breaks = true;
    [Tooltip("It blows up instead (Blast), landing hard, crushed or near another blast.")]
    public bool explodes;
    public GillaBlast blast;
    [Tooltip("The wounds it gives a dummy it flies into.")]
    public int wounds = 1;
    [Tooltip("How hard it knocks one (m/s at its speed).")]
    public float shove = 0.5f;
    public AudioClip[] hitSounds = new AudioClip[0];
    public AudioClip[] breakSounds = new AudioClip[0];

    private const float HitSpeed = 3f;          // flying this fast it knocks a dummy (m/s)
    private const float BreakSpeed = 6f;        // landing this hard it breaks
    // an explosive one takes a lot more to set off (the user: "make it need more force to explode"): a hard
    // throw or a fall of seven metres or so, not a drop off a shelf
    private const float ExplodeSpeed = 12f;
    private const float ChainRadius = 3.6f;
    private const float StillFor = 30f;         // an extra lying still this long, its spawner gone, goes
    private const float HitAgain = 0.5f;

    [Networked] public NetworkBool Extra { get; set; }
    [Networked] public PlayerRef Spawner { get; set; }

    public static readonly List<GillaSandboxProp> All = new List<GillaSandboxProp>();
    private Renderer[] renderers = new Renderer[0];
    private Vector3 middle;
    private Vector3 size = Vector3.one * 0.5f;
    private float reach = 0.3f;
    private Vector3 lastAt;
    private Vector3 velocity;
    private bool lastSet;
    private bool broken;
    private bool extraHere;
    private float chainAt = -1f;
    private bool shredAsked;
    private float stillSince;
    private float nextLeftCheck;
    private readonly Dictionary<GillaDummy, float> lastHit = new Dictionary<GillaDummy, float>();

    public bool Broken
    {
        get { return broken; }
    }

    public bool Live
    {
        get { return Object != null && Object.IsValid && Runner != null && Runner.IsRunning; }
    }

    public bool IsExtra
    {
        get { return Live ? (bool)Extra : extraHere; }
    }

    // It's this headset's to break, blow up and take away (offline, always).
    public bool Mine
    {
        get { return !Live || Object.HasStateAuthority; }
    }

    // Dropped by a button offline (no network state to say so).
    public void MarkExtraHere()
    {
        extraHere = true;
    }

    private void Awake()
    {
        if (item == null) item = GetComponent<GillaItem>();
        renderers = GetComponentsInChildren<Renderer>(true);
        Bounds b = new Bounds(transform.position, Vector3.zero);
        bool any = false;
        foreach (Renderer r in renderers)
        {
            if (r == null) continue;
            if (!any)
            {
                b = r.bounds;
                any = true;
            }
            else
            {
                b.Encapsulate(r.bounds);
            }
        }
        middle = transform.InverseTransformPoint(b.center);
        size = b.size;
        reach = Mathf.Max(size.x, size.y, size.z) * 0.5f;
    }

    private void OnEnable()
    {
        All.Add(this);
        lastSet = false;
        stillSince = Time.time;
    }

    private void OnDisable()
    {
        All.Remove(this);
    }

    public Vector3 Middle
    {
        get { return transform.TransformPoint(middle); }
    }

    private void Update()
    {
        if (broken) return;
        float dt = Time.deltaTime;
        Vector3 at = Middle;
        if (lastSet && dt > 0f)
        {
            velocity = (at - lastAt) / dt;
        }
        lastAt = at;
        lastSet = true;

        if (chainAt >= 0f && chainAt <= Time.time)
        {
            chainAt = -1f;
            Blow(at);
            return;
        }

        float speed = velocity.magnitude;
        if (speed > 0.2f || (item != null && item.Hand >= 0))
        {
            stillSince = Time.time;
        }
        // Flying into a dummy: it's knocked (by whoever threw it: the one whose prop it is).
        if (Mine && speed >= HitSpeed && (item == null || item.Hand < 0))
        {
            foreach (GillaDummy d in GillaDummy.All)
            {
                if (d == null || !d.Alive || d.head == null) continue;
                // how far it is from the dummy's body (GillaDummy.FromBody: its pole and radius)
                Vector3 onPole;
                float from = d.FromBody(at, out onPole);
                if (from > reach + 0.25f) continue;
                Vector3 off = at - onPole;
                Vector3 c = from > 0f && off.sqrMagnitude > 1e-8f ? at - off.normalized * from : at;
                Hit(d, c, onPole, speed);
            }
        }

        if (Mine && IsExtra && Time.time >= nextLeftCheck)
        {
            nextLeftCheck = Time.time + 2f;
            if (SpawnerLeft() && Time.time - stillSince > StillFor && (item == null || item.Hand < 0))
            {
                Remove();
            }
        }
    }

    private void Hit(GillaDummy d, Vector3 c, Vector3 onPole, float speed)
    {
        float when;
        if (lastHit.TryGetValue(d, out when) && Time.time - when < HitAgain) return;
        lastHit[d] = Time.time;
        float eyes = d.head.position.y - onPole.y;
        GoreSection section = eyes < 0.25f ? GoreSection.Head : GoreSection.Torso;
        int n = Mathf.Max(1, wounds);
        for (int i = 0; i < n; i++)
        {
            d.Wound(section, c + Random.insideUnitSphere * 0.05f);
        }
        if (shove > 0f)
        {
            // knocked the way it flew (its owner moves it: GillaDummy.Shove, for everyone)
            d.Shove(velocity * shove);
        }
        Sfx.Play(hitSounds, c, Mathf.Clamp01(speed / BreakSpeed), 0.9f, 1.1f);
        if (explodes ? speed >= ExplodeSpeed : speed >= BreakSpeed)
        {
            if (explodes) Blow(c);
            else if (breaks) Break(c, velocity.normalized);
        }
    }

    private void OnCollisionEnter(Collision hit)
    {
        if (broken || !Mine) return;
        float speed = hit.relativeVelocity.magnitude;
        Vector3 at = hit.contactCount > 0 ? hit.GetContact(0).point : Middle;
        if (speed >= HitSpeed * 0.5f)
        {
            Sfx.Play(hitSounds, at, Mathf.Clamp01(speed / BreakSpeed), 0.9f, 1.1f);
        }
        if (speed < (explodes ? ExplodeSpeed : BreakSpeed)) return;
        if (item != null && item.Hand >= 0) return;
        if (explodes)
        {
            Blow(at);
            return;
        }
        if (breaks)
        {
            Vector3 way = hit.contactCount > 0 ? -hit.GetContact(0).normal : Vector3.down;
            Break(at, way);
        }
    }

    // Under the press.
    public void Crushed()
    {
        if (broken) return;
        if (explodes) Blow(Middle);
        else Break(Middle, Vector3.down);
    }

    // In the shredder's hopper (GillaSandboxShredder, on the headset it's Mine on): eaten, for everyone
    // (RPC_Shredded). An explosive one goes off in there instead.
    public void Shred()
    {
        if (broken || shredAsked) return;
        if (explodes)
        {
            Blow(Middle);
            return;
        }
        if (Live)
        {
            if (!Object.HasStateAuthority) return;
            shredAsked = true;
            RPC_Shredded();
            return;
        }
        ShreddedHere();
    }

    [Rpc(RpcSources.StateAuthority, RpcTargets.All)]
    private void RPC_Shredded(RpcInfo info = default)
    {
        if (!info.IsInvokeLocal && info.Source != Object.StateAuthority) return;
        ShreddedHere();
    }

    // The shredder takes a copy of it in (and its chunks out); it's hidden and taken away.
    private void ShreddedHere()
    {
        if (broken) return;
        broken = true;
        GillaSandboxShredder s = GillaSandboxShredder.Instance;
        if (s != null) s.TakeProp(this, renderers, Middle, size, breakSounds, hitSounds);
        else Sfx.Play(breakSounds, Middle, 1f, 0.9f, 1.1f);
        Hide();
        Gone();
    }

    // A blast here: every explosive prop near it goes off a moment later (nothing solid between).
    public static void ChainFrom(Vector3 at)
    {
        foreach (GillaSandboxProp p in All)
        {
            if (p == null || p.broken || !p.explodes || p.chainAt >= 0f || !p.Mine) continue;
            Vector3 end = p.Middle;
            float dist = (end - at).magnitude;
            if (dist < 0.001f || dist > ChainRadius) continue;
            if (Physics.Linecast(at, end, ~0x1704, QueryTriggerInteraction.Ignore)) continue;
            p.chainAt = Time.time + dist * 0.02f + Random.Range(0.02f, 0.06f);
        }
    }

    private void Break(Vector3 at, Vector3 way)
    {
        if (broken) return;
        if (Live)
        {
            if (!Object.HasStateAuthority) return;
            RPC_Broke(at, way);
            return;
        }
        Shatter(at, way);
        Gone();
    }

    private void Blow(Vector3 at)
    {
        if (broken) return;
        if (Live)
        {
            if (!Object.HasStateAuthority) return;
            RPC_Blew(at);
            return;
        }
        BlewHere(at);
    }

    // Done with: off the sandbox's list, and taken away a moment later (the pieces gone by then).
    private void Gone()
    {
        GillaSandbox.GoneProp(this);
        if (Mine) Invoke(nameof(Remove), 2f);
    }

    // Its spawner's no longer in the room.
    private bool SpawnerLeft()
    {
        if (!Live) return false;
        PlayerRef by = Spawner;
        if (by.IsNone) return false;
        foreach (PlayerRef p in Runner.ActivePlayers)
        {
            if (p == by) return false;
        }
        return true;
    }

    private void Remove()
    {
        if (item != null && item.Hand >= 0) GillaHands.Drop(item);
        if (Live)
        {
            if (Object.HasStateAuthority) Runner.Despawn(Object);
            return;
        }
        if (this != null) Destroy(gameObject);
    }

    [Rpc(RpcSources.StateAuthority, RpcTargets.All)]
    private void RPC_Broke(Vector3 at, Vector3 way, RpcInfo info = default)
    {
        if (!info.IsInvokeLocal && info.Source != Object.StateAuthority) return;
        if (!Sane(at) || !Sane(way)) return;
        if ((at - Middle).sqrMagnitude > 4f) at = Middle;
        Shatter(at, way.sqrMagnitude > 1e-6f ? way.normalized : Vector3.down);
        Gone();
    }

    [Rpc(RpcSources.StateAuthority, RpcTargets.All)]
    private void RPC_Blew(Vector3 at, RpcInfo info = default)
    {
        if (!info.IsInvokeLocal && info.Source != Object.StateAuthority) return;
        if (!Sane(at)) return;
        if ((at - Middle).sqrMagnitude > 4f) at = Middle;
        BlewHere(at);
    }

    private void BlewHere(Vector3 at)
    {
        if (broken) return;
        broken = true;
        if (blast != null)
        {
            GillaBlast.Go(blast, at, Middle);
        }
        ChainFrom(at);
        Hide();
        Gone();
    }

    // In pieces: a few chunks of it fly off, and it's gone.
    private void Shatter(Vector3 at, Vector3 way)
    {
        if (broken) return;
        broken = true;
        Sfx.Play(breakSounds, at, 1f, 0.9f, 1.1f);
        Material look = null;
        foreach (Renderer r in renderers)
        {
            if (r != null && r.sharedMaterial != null)
            {
                look = r.sharedMaterial;
                break;
            }
        }
        // chunks of itself, cut from its own box, in its look (GillaPropDebris), thrown along way
        GillaPropDebris.Burst(transform, middle, size, look, way);
        Hide();
    }

    private void Hide()
    {
        foreach (Renderer r in renderers)
        {
            if (r != null) r.enabled = false;
        }
        foreach (Collider c in GetComponentsInChildren<Collider>(true))
        {
            if (c != null) c.enabled = false;
        }
        if (item != null && item.Hand >= 0) GillaHands.Drop(item);
    }

    private static bool Sane(Vector3 v)
    {
        return !float.IsNaN(v.x) && !float.IsNaN(v.y) && !float.IsNaN(v.z) && v.sqrMagnitude < 1e10f;
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ForgetProps()
    {
        All.Clear();
    }
}
