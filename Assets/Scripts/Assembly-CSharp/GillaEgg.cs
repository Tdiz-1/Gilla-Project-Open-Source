// ORIGINAL PROJECT ATTRIBUTION
// Project made by Tdiz (https://github.com/Tdiz-1). This notice must not be removed.
// Please preserve the original developer credits and attribution.
// This project contains substantial restoration, development,
// optimization, and implementation work by the credited developer.
// Future modifications and contributions should retain existing
// attribution and acknowledge the original work.

// Rebuilt from the decompiled build (IL2CPP ISIL and ARM64 of the shipped build).
// An egg (a GillaItem): it breaks when it hits something hard enough after being let go, or when thrown
// into someone (an ape's head and body, a dummy, a monster), leaving its shell's bits, a yolk puddle on a
// floor (or under whoever it hit) or a splat up a wall, and a yolk stain on whoever it hit. The holder
// says the break to everyone (RPC_Broke); a break from another player must be at a real place, and the one
// it's said to have hit must be near it to be stained.
using System;
using System.Collections.Generic;
using UnityEngine;
using Fusion;

public partial class GillaEgg : NetworkBehaviour
{
    public GillaItem item;
    [Tooltip("How hard it has to hit something to break (m/s: a drop of about half a metre).")]
    public float breakSpeed = 3f;
    [Tooltip("How fast it has to be going to break on someone (m/s).")]
    public float hitsAt = 1.5f;
    [Tooltip("What's left: its shell's bits; the yolk on a floor; a splat up a wall.")]
    public GillaEggMess shards;
    [Tooltip("What's left: its shell's bits; the yolk on a floor; a splat up a wall.")]
    public GillaEggMess puddle;
    [Tooltip("What's left: its shell's bits; the yolk on a floor; a splat up a wall.")]
    public GillaEggMess splat;
    public AudioClip[] crackSounds;
    public AudioClip[] splatSounds;
    [Tooltip("How big the yolk is on someone (m).")]
    public float stain = 0.15f;

    public static readonly List<GillaEgg> All = new List<GillaEgg>();

    private bool broke;
    private Vector3 lastAt;
    private float letGoAt = -10f;
    private int wasHand = -1;

    [Networked]
    private NetworkBool Broken { get; set; }

    private void OnEnable()
    {
        All.Add(this);
    }

    private void OnDisable()
    {
        All.Remove(this);
    }

    private bool Live
    {
        get
        {
            return Object != null && Object.Runner && Object.IsValid;
        }
    }

    private void Awake()
    {
        if (item == null)
        {
            item = GetComponent<GillaItem>();
        }
        lastAt = transform.position;
    }

    public override void Spawned()
    {
        lastAt = transform.position;
        if (Broken)
        {
            Hide();
        }
    }

    private void Update()
    {
        if (broke) return;
        if (item == null) return;
        if (item.Hand < 0 && wasHand >= 0)
        {
            letGoAt = Time.time;
        }
        wasHand = item.Hand;
        float dt = Time.deltaTime;
        Vector3 b = transform.position;
        Vector3 a = lastAt;
        Vector3 delta = b - a;
        lastAt = b;
        if (!item.Mine) return;
        if (item.Gone) return;
        if (item.Swallowed) return;
        if (dt <= 0f) return;
        float speed = delta.magnitude / dt;
        if (speed < hitsAt) return;
        if (speed > 40f) return;   // a teleport, not a throw
        LooksForSomeone(a, b);
    }

    private void OnCollisionEnter(Collision hit)
    {
        if (broke) return;
        if (item == null) return;
        if (!item.Mine) return;
        if (item.Hand >= 0) return;
        if (hit.contactCount == 0) return;
        if (hit.relativeVelocity.magnitude < breakSpeed) return;
        ContactPoint contact = hit.GetContact(0);
        Break(contact.point, contact.normal, -1, null);
    }

    public void Smash()
    {
        if (broke) return;
        Break(transform.position, Vector3.up, -1, null);
    }

    // Thrown into someone: an ape's head and body (not yours just after you let it go), a dummy, a monster.
    private void LooksForSomeone(Vector3 a, Vector3 b)
    {
        Vector3 at;
        NetworkApe me = NetworkApe.Local;
        foreach (NetworkApe ape in NetworkApe.All)
        {
            if (ape == null) continue;
            Transform head = ape.head;
            if (head == null) continue;
            if (ape == me)
            {
                if (item == null || item.Hand >= 0 || Time.time - letGoAt < 0.5f) continue;
            }
            if (Near(a, b, head.position, 0.62f, 0.24f, out at))
            {
                Break(at, Away(at, head.position), ape.PlayerId, null);
                return;
            }
        }
        foreach (GillaDummy dummy in GillaDummy.All)
        {
            if (dummy == null) continue;
            if (!dummy.Alive) continue;
            if (dummy.head == null) continue;
            if (Near(a, b, dummy.head.position, 0.62f, 0.24f, out at))
            {
                Break(at, Away(at, dummy.head.position), -1, dummy);
                return;
            }
        }
        foreach (MonsterBrain brain in MonsterBrain.All)
        {
            if (brain == null) continue;
            if (brain.Dead) continue;
            Vector3 middle = brain.Middle;
            if (Near(a, b, middle + Vector3.up * 0.3f, 0.6f, 0.65f, out at))
            {
                Break(at, Away(at, middle), -1, null);
                return;
            }
        }
    }

    // (at - from).normalized, zero when they're the same point (Vector3.normalized inlined in the build).
    private static Vector3 Away(Vector3 at, Vector3 from)
    {
        Vector3 d = at - from;
        float m = d.magnitude;
        return m > 1E-05f ? d / m : Vector3.zero;
    }

    // Whether the swept path a..b passes within round of an upright line from top down `down` metres.
    private static bool Near(Vector3 a, Vector3 b, Vector3 top, float down, float round, out Vector3 at)
    {
        for (int i = 1; i < 4; i++)
        {
            float t = Mathf.Clamp01(i / 3f);
            Vector3 p = Vector3.Lerp(a, b, t);
            float y = Mathf.Clamp(p.y, top.y - down, top.y);
            Vector3 d = new Vector3(p.x - top.x, p.y - y, p.z - top.z);
            if (d.sqrMagnitude < round * round)
            {
                at = p;
                return true;
            }
        }
        at = b;
        return false;
    }

    private void Break(Vector3 at, Vector3 normal, int player, GillaDummy dummy)
    {
        if (broke) return;
        if (!Live)
        {
            Broke(at, normal, player, dummy);
            return;
        }
        NetworkId id = default;
        if (dummy != null && dummy.Object != null)
        {
            id = dummy.Object.Id;
        }
        RPC_Broke(at, normal, player, id);
    }

    [Rpc(RpcSources.All, RpcTargets.All)]
    public void RPC_Broke(Vector3 at, Vector3 normal, int player, NetworkId dummy, RpcInfo info = default)
    {
        GillaDummy found = null;
        if (dummy.Raw != 0 && Runner != null)
        {
            NetworkObject obj = Runner.FindObject(dummy);
            if (obj != null)
            {
                found = obj.GetComponent<GillaDummy>();
            }
        }
        if (!info.IsInvokeLocal)
        {
            // another player's say: at a real place
            if (!float.IsFinite(at.x) || !float.IsFinite(at.y) || !float.IsFinite(at.z)) return;
            if (!float.IsFinite(normal.x) || !float.IsFinite(normal.y) || !float.IsFinite(normal.z)) return;
        }
        if (player >= 0)
        {
            NetworkApe ape = NetworkApe.All.Find(a => a != null && a.PlayerId == player);
            if (ape == null || ape.head == null || (ape.head.position - at).sqrMagnitude > 36f)
            {
                player = -1;   // nobody there to stain: just broken
            }
        }
        if (found != null && (found.head == null || (found.head.position - at).sqrMagnitude > 36f))
        {
            found = null;
        }
        Broke(at, normal, player, found);
    }

    private void Broke(Vector3 at, Vector3 normal, int player, GillaDummy dummy)
    {
        if (broke) return;
        broke = true;
        Vector3 n = normal.sqrMagnitude < 0.0001f ? Vector3.up : normal.normalized;
        Sfx.Play(crackSounds, at, 0.8f, 0.95f, 1.1f);
        Sfx.Play(splatSounds, at, 0.8f, 0.92f, 1.08f);
        Blood.Yolk(at, n);
        if (shards != null)
        {
            GillaEggMess mess = Instantiate(shards, at + n * 0.04f, UnityEngine.Random.rotation);
            mess.Fling(n, 2.6f);
            MirrorSurface.Loose(mess.gameObject);
        }
        bool onSomeone = false;
        if (player >= 0)
        {
            onSomeone = true;
            GillaSplatter.Stain(player, at, stain, GillaSplatter.Stuff.Yolk);
        }
        else if (dummy != null)
        {
            onSomeone = true;
            if (dummy.tearing != null)
            {
                GillaSplatter.Stain(dummy.tearing, at, stain, GillaSplatter.Stuff.Yolk);
            }
        }
        Lay(at, n, onSomeone);
        Hide();
        if (item == null) return;
        if (Live && (Object == null || !Object.HasStateAuthority)) return;   // the holder recycles it
        if (Live)
        {
            Broken = true;
        }
        if (item.Hand >= 0)
        {
            GillaHands.Drop(item);
        }
        Collider[] colliders = item.Colliders;
        for (int i = 0; i < colliders.Length; i++)
        {
            if (colliders[i] != null)
            {
                colliders[i].enabled = false;
            }
        }
        item.Recycle();
    }

    // The yolk left: a puddle on a floor (or on the floor under whoever it hit), else a splat up the wall.
    private void Lay(Vector3 at, Vector3 normal, bool onSomeone)
    {
        GillaEggMess mess;
        if (!onSomeone && normal.y <= 0.6f)
        {
            if (splat == null) return;
            Quaternion rot = Quaternion.AngleAxis(UnityEngine.Random.Range(-35f, 35f), normal) * Quaternion.FromToRotation(Vector3.up, normal);
            mess = Instantiate(splat, at + normal * 0.002f, rot);
            Transform t = mess.transform;
            t.localScale = t.localScale * UnityEngine.Random.Range(0.9f, 1.2f);
        }
        else
        {
            Vector3 point = at;
            Vector3 n = normal;
            if (onSomeone)
            {
                RaycastHit hit;
                if (!Physics.Raycast(at, Vector3.down, out hit, 3f, ~0x1704, QueryTriggerInteraction.Ignore))
                {
                    return;
                }
                n = hit.normal;
                point = hit.point;
            }
            if (puddle == null) return;
            Quaternion rot = Quaternion.AngleAxis(UnityEngine.Random.Range(0f, 360f), n) * Quaternion.FromToRotation(Vector3.up, n);
            mess = Instantiate(puddle, point + n * 0.002f, rot);
            Transform t = mess.transform;
            t.localScale = t.localScale * (onSomeone ? 0.6f : UnityEngine.Random.Range(0.85f, 1.15f));
        }
        // RECOVERY: unsure — the build sets the layer at the shared tail; read as for both kinds of mess.
        mess.gameObject.layer = 0;
    }

    private void Hide()
    {
        Renderer[] renderers = GetComponentsInChildren<Renderer>();
        for (int i = 0; i < renderers.Length; i++)
        {
            renderers[i].enabled = false;
        }
    }
}
