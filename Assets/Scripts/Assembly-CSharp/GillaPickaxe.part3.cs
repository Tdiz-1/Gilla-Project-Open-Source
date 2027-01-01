// ORIGINAL PROJECT ATTRIBUTION
// Project made by Tdiz (https://github.com/Tdiz-1). This notice must not be removed.
// Please preserve the original developer credits and attribution.
// This project contains substantial restoration, development,
// optimization, and implementation work by the credited developer.
// Future modifications and contributions should retain existing
// attribution and acknowledge the original work.

// Rebuilt from the decompiled IL2CPP build (Cpp2IL ISIL of the newest build), not the original source.
using System.Collections.Generic;
using System.Reflection;
using Fusion;
using UnityEngine;
using UnityEngine.XR;

public partial class GillaPickaxe : NetworkBehaviour
{
    // The skin the tip's on, within reach of it (the nearest of everyone's: each one found narrows it).
    private bool OnSkin(Vector3 tip, float reach, out Skin s)
    {
        s = default(Skin);
        KillCam cam = KillCam.Local;
        int most = cam != null ? cam.punchesToKill : 3;
        bool any = false;

        foreach (NetworkApe a in NetworkApe.All)
        {
            if (a == null || a == NetworkApe.Local || a.IsMonster) continue;
            if (a.tearing == null || a.head == null) continue;
            if (a.Punches >= most) continue;
            if ((a.head.position - tip).sqrMagnitude > 9f) continue;
            GillaWounds w = GillaWounds.On(a.tearing);
            if (w.Surface(tip, reach, out GoreSection sec, out Vector3 world, out Vector3 body, out Vector3 normal, out float inside))
            {
                reach = -inside;
                Skin k = new Skin();
                k.into = Into.Player;
                // who they are as Scratch finds them again on every headset (their player's id, as a stab's
                // landing says it); their object's id never matched there, so no scratch on a player showed
                k.id = a.PlayerId;
                k.section = sec;
                k.world = world;
                k.body = body;
                k.normal = normal;
                k.inside = inside;
                k.wounds = w;
                k.corpse = null;
                s = k;
                any = true;
            }
        }

        foreach (GillaDummy d in GillaDummy.All)
        {
            if (d == null || !d.Alive) continue;
            if (d.tearing == null || d.head == null) continue;
            if ((d.head.position - tip).sqrMagnitude > 9f) continue;
            GillaWounds w = GillaWounds.On(d.tearing);
            if (w.Surface(tip, reach, out GoreSection sec, out Vector3 world, out Vector3 body, out Vector3 normal, out float inside))
            {
                reach = -inside;
                Skin k = new Skin();
                k.into = Into.Dummy;
                k.id = GillaDummy.All.IndexOf(d);
                k.thing = d.Object != null && d.Object.IsValid ? d.Object.Id : default(NetworkId);
                k.section = sec;
                k.world = world;
                k.body = body;
                k.normal = normal;
                k.inside = inside;
                k.wounds = w;
                s = k;
                any = true;
            }
        }

        foreach (GillaCorpse c in GillaCorpse.All)
        {
            if (c == null) continue;
            if (c.Woundable
                && (c.MiddleNow - tip).sqrMagnitude <= 9f
                && c.Surface(tip, reach, out GoreSection sec, out Vector3 world, out Vector3 body, out Vector3 normal, out float inside))
            {
                Skin k = new Skin();
                k.into = Into.Body;
                k.id = c.Id /* ? */;
                k.section = sec;
                k.world = world;
                k.body = body;
                k.normal = normal;
                k.inside = inside;
                k.wounds = null;
                k.corpse = c;
                reach = -inside;
                s = k;
                any = true;
            }
        }
        return any;
    }

    [Rpc(RpcSources.All, RpcTargets.All)]
    private void RPC_Scratch(byte kind, int id, NetworkId thing, byte s, Vector3 from, Vector3 to, RpcInfo info = default)
    {
        if (!info.IsInvokeLocal)
        {
            if (kind < 1 || kind > 3) return;
            if (!OnBody(s, from) || !OnBody(s, to) || (to - from).sqrMagnitude > 1f) return;
        }
        Scratch(kind, id, thing, s, from, to);
    }

    // A scratch from from to to (the body's own space, on section s): a thin line of blood drawn on their skin
    // where the point went (GillaBloodied.Scratch, the stains' own line), on this headset's copy of them.
    private void Scratch(byte kind, int id, NetworkId thing, byte s, Vector3 from, Vector3 to)
    {
        Dismemberment copy = null;

        if (kind == 1)
        {
            NetworkApe found = PlayerOf(id);
            if (found != null)
            {
                copy = found == NetworkApe.Local ? YourBody() : found.tearing;
            }
        }
        else if (kind == 2)
        {
            GillaDummy d = null;
            if (Live && Runner != null)
            {
                NetworkObject o = Runner.FindObject(thing);
                if (o != null) d = o.GetComponent<GillaDummy>();
            }
            else if (id >= 0 && id < GillaDummy.All.Count)
            {
                d = GillaDummy.All[id];
            }
            if (d != null) copy = d.tearing;
        }
        else if (kind == 3)
        {
            GillaCorpse corpse = GillaCorpse.Find(id);
            if (corpse == null || !corpse.Woundable) return;
            corpse.Scratch(corpse.WorldOn((GoreSection)s, from), corpse.WorldOn((GoreSection)s, to), ScratchWidth);
            return;
        }

        if (copy == null) return;
        GillaWounds wounds = GillaWounds.On(copy);
        if (wounds == null) return;
        Vector3 a = wounds.WorldOn((GoreSection)s, from);
        Vector3 b = wounds.WorldOn((GoreSection)s, to);
        GillaBloodied.On(copy).Scratch(a, b, ScratchWidth);
    }

    // The player whose id that is (their player's, as a stab or a scratch names them), or null.
    private static NetworkApe PlayerOf(int id)
    {
        List<NetworkApe> all = NetworkApe.All;
        for (int i = 0; i < all.Count; i++)
        {
            NetworkApe a = all[i];
            if (a != null && a.owner == id) return a;
        }
        return null;
    }

    [Rpc(RpcSources.All, RpcTargets.All)]
    private void RPC_Knock(Vector3 at, float hard, RpcInfo info = default)
    {
        if (!Fine(at) || float.IsNaN(hard) || float.IsInfinity(hard)) return;
        Knock(at, Mathf.Clamp01(hard));
    }

    private void Knock(Vector3 at, float hard)
    {
        Sfx.Play(item.knocks, at, loudness * (Mathf.Clamp01(hard) * 0.5f + 0.4f), 0.9f, 1.05f);
        Buzz(Mathf.Clamp01(hard) * 0.4f + 0.3f, 0.08f);
    }

    [Rpc(RpcSources.All, RpcTargets.All)]
    private void RPC_In(byte e, byte kind, int id, NetworkId thing, byte s, Vector3 p, Vector3 way, float first, float hard, RpcInfo info = default)
    {
        if (!info.IsInvokeLocal)
        {
            if (e > 1 || kind < 1 || kind > 4 || s >= 6) return;
            if (kind != (byte)Into.Body && !OnBody(s, p)) return;
            if (!Fine(p) || !Fine(way) || way.sqrMagnitude < 1e-6f) return;
            if (float.IsNaN(first) || float.IsInfinity(first) || float.IsNaN(hard) || float.IsInfinity(hard)) return;
            first = Mathf.Clamp(first, 0f, firstIn.y);
            hard = Mathf.Clamp01(hard);
        }
        In(e, kind, id, thing, s, p, way.normalized, first, hard);
    }

    private void In(int e, byte kind, int id, NetworkId thing, byte s, Vector3 p, Vector3 way, float first, float hard)
    {
        if (!Hold(kind, id, thing, s, p)) return;
        into = (Into)kind;
        item.Stuck = true;
        scraping[0] = false;
        scraping[1] = false;
        targetId = id;
        end = e;
        section = (GoreSection)s;
        point = p;
        stuckAt = Time.time;
        depthGoneSince = -1f;
        hiddenSince = -1f;
        harmed = false;
        through = false;
        hardIn = hard;
        Vector3 scale = on.lossyScale;
        float most;
        if (s == 0) most = Mathf.Min(Blade(e), scale.x * skullStops);
        else most = Blade(e);
        mostIn = most;
        first = Mathf.Min(first, most);
        slidWas = first;
        depth = first;
        if (Live && Object != null && Object.HasStateAuthority)
        {
            Depth = depth;
        }
        axisOn = on.InverseTransformDirection(way);
        turnOn = Quaternion.Inverse(on.rotation) * transform.rotation;
        comeFrom = transform.position;
        comeTurn = transform.rotation;
        comeFor = 0.12f;
        Vector3 at = on.TransformPoint(onLocal);
        AudioClip[] clips = s != 0 ? stabSounds : skullSounds;
        Sfx.Play(clips, at, loudness * (Mathf.Clamp01(hard) * 0.65f + 0.35f), 0.94f, 1.06f);
        Buzz(Mathf.Clamp01(hard) * 0.65f + 0.35f, 0.12f);
        WetsTo(e, depth);
        if (fierce)
        {
            GoneIn(at, hard);
        }
    }

    private bool Hold(byte kind, int id, NetworkId thing, byte s, Vector3 p)
    {
        on = null;
        pulls = null;
        ape = null;
        copy = null;
        dummy = null;
        monster = null;

        if (kind < 3)
        {
            if (kind == 1)
            {
                ape = NetworkApe.All.Find(a => a != null && a.owner == id);
                Dismemberment c = null;
                if (ape != null)
                {
                    c = ape == NetworkApe.Local ? YourBody() : ape.tearing;
                }
                copy = c;
                if (copy == null) return false;
                on = GillaWounds.On(copy).BoneAt((GoreSection)s, p, out onLocal);
                bodyId = id;
            }
            else if (kind == 2)
            {
                GillaDummy d = null;
                if (Live && Runner != null)
                {
                    NetworkObject o = Runner.FindObject(thing);
                    if (o != null) d = o.GetComponent<GillaDummy>();
                }
                else if (id < GillaDummy.All.Count)
                {
                    d = GillaDummy.All[id];
                }
                dummy = d;
                copy = dummy != null ? dummy.tearing : null;
                if (copy == null) return false;
                on = GillaWounds.On(copy).BoneAt((GoreSection)s, p, out onLocal);
                bodyId = dummy.BodyId;
            }
            return on != null;
        }

        if (kind == 3)
        {
            return OnBody(id, p);
        }

        if (kind != 4) return on != null;

        MonsterBrain m = null;
        if (Live && Runner != null)
        {
            NetworkObject o = Runner.FindObject(thing);
            if (o != null) m = o.GetComponent<MonsterBrain>();
        }
        else if (id < MonsterBrain.All.Count)
        {
            m = MonsterBrain.All[id];
        }
        monster = m;
        if (monster == null) return false;
        if (monster.Hurt == null) return false;
        MonsterWounds hurt = monster.Hurt;
        if (!hurt.Ready /* ? */) return false;
        on = hurt.Wounds /* ? */.BoneAt((GoreSection)s, p, out onLocal);
        return on != null;
    }

    private static Dismemberment YourBody()
    {
        NetworkBootstrap boot = NetworkBootstrap.Instance;
        if (boot != null && boot.tearing != null)
        {
            Dismemberment[] copies = boot.tearing.copies;
            if (copies == null || copies.Length == 0) return null;
            return copies[0];
        }
        return null;
    }

    private bool OnBody(int id, Vector3 p)
    {
        GillaCorpse corpse = GillaCorpse.Find(id);
        if (corpse == null) return false;
        Collider best = null;
        float bestSq = float.MaxValue;
        Vector3 bestPoint = p;
        for (int part = 0; part < 4; part++)
        {
            if (part != 0 && !corpse.IsOff(part)) continue;
            Transform t = corpse.PartTransform(part);
            if (t == null) continue;
            t.GetComponentsInChildren<Collider>(found);
            foreach (Collider c in found)
            {
                if (c == null || !c.enabled) continue;
                Vector3 q = c.ClosestPoint(p);
                float sq = (q - p).sqrMagnitude;
                if (sq < bestSq)
                {
                    bestPoint = q;
                    bestSq = sq;
                    best = c;
                }
            }
        }
        if (best == null) return false;
        on = best.transform;
        onLocal = on.InverseTransformPoint(bestPoint);
        pulls = best.attachedRigidbody;
        return true;
    }

    // In something, every frame: kept in the hole (slid and levered by your hand, or pinned there thrown;
    // another headset's copy follows its holder's depth), doing its harm once deep enough.
    private void InIt(float dt)
    {
        if (!StillThere())
        {
            Out(false, false);
            return;
        }
        Vector3 hole = on.TransformPoint(onLocal);
        if (item.Mine && item.Hand >= 0)
        {
            if (!Held(hole, dt))
            {
                return;
            }
        }
        else if (item.Mine || !Live)
        {
            // thrown, yours: pinned where it went in
            Quaternion rot = on.rotation * turnOn;
            transform.SetPositionAndRotation(hole - rot * HoleOn, rot);
            if (Live && Object.HasStateAuthority && Pulling)
            {
                Pulling = false;
            }
        }
        else
        {
            // someone else's: as deep as its holder says, turned as their hand has it
            // RECOVERY: the build asks GillaItemNet.TurnInHand for the holder's turn first; the project's
            // GillaItemNet has no such member, so the item's own (networked) turn is kept.
            float d = Depth;
            depth = Mathf.MoveTowards(depth, d, dt * 1.5f);
            transform.position = hole - transform.rotation * HoleOn;
            if (d > 0f)
            {
                depthGoneSince = -1f;
            }
            else
            {
                if (depthGoneSince < 0f)
                {
                    depthGoneSince = Time.time;
                }
                if (Time.time - stuckAt > 0.3f && Time.time - depthGoneSince > 0.3f)
                {
                    Out(false, true);
                    return;
                }
            }
        }
        if (item.Hand < 0)
        {
            Pin();
        }
        if (item.Mine)
        {
            if (!harmed && countsAt <= depth)
            {
                Harms();
            }
            if (!through && ThroughAt() <= depth)
            {
                GoesThrough();
            }
        }
        WetsTo(end, depth);
        Slides(dt);
    }
}
