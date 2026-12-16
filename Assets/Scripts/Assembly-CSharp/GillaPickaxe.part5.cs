// ORIGINAL PROJECT ATTRIBUTION
// Please preserve the original developer credits and attribution.
// This project contains substantial restoration, development,
// optimization, and implementation work by the credited developer.
// Future modifications and contributions should retain existing
// attribution and acknowledge the original work.

// Reconstructed from the IL2CPP build (decompiled, not the original source).
using System.Collections.Generic;
using Fusion;
using UnityEngine;
using UnityEngine.XR;

public partial class GillaPickaxe : NetworkBehaviour
{
    [Rpc(RpcSources.All, RpcTargets.All)]
    public void RPC_Out(NetworkBool yanked, RpcInfo info = default)
    {
        if (!FromHolder(info, false)) return;
        Out(yanked, true);
    }

    private void Out(bool yanked, bool seen)
    {
        if (into == Into.Nothing)
        {
            return;
        }
        // out of someone held on it: thrown off it the way your hand was going
        if (heldOnIt != null)
        {
            LetGoOfThem(handGoing, killed);
        }
        if (seen && on != null)
        {
            Vector3 p = on.TransformPoint(onLocal);
            Vector3 dir = transform.rotation * Along(end);
            float volume = 1f;
            if (!yanked)
            {
                volume = Mathf.Clamp01(depth / 0.1f) * 0.39999998f + 0.5f;
            }
            Sfx.Play(pullSounds, p, (volume) * loudness, 0.94f, 1.06f);
            if (harmed)
            {
                BloodAt(p, -dir, yanked ? 2.4f : 1.6f, yanked ? 34 : 16, yanked ? 3 : 2, yanked);
            }
            Buzz(yanked ? 0.9f : 0.5f, 0.1f);
            if (harmed)
            {
                Drips();
            }
        }
        into = Into.Nothing;
        item.Stuck = false;
        on = null;
        pulls = null;
        ape = null;
        copy = null;
        dummy = null;
        monster = null;
        if (Live && Object != null && Object.HasStateAuthority /* ? */)
        {
            Pulling = false;
            Depth = 0f;
        }
        item.Pinned = false;
        if (item.Hand >= 0 && item.Mine)
        {
            comeFrom = transform.position;
            comeTurn = transform.rotation;
            comeFor = 0.12f;
        }
        else if (item.Hand < 0)
        {
            Collider[] colliders = item.Colliders;
            for (int i = 0; i < colliders.Length; i++)
            {
                Collider c = colliders[i];
                if (c != null)
                {
                    c.enabled = true;
                }
            }
            if (item.Mine)
            {
                item.Body.isKinematic = false;
                item.Body.interpolation = RigidbodyInterpolation.Interpolate;
                item.Body.WakeUp();
            }
        }
        againAt = Time.time + 0.4f;
        Remember();
    }

    // ---- the newer build's fierce pick (the Pickaxe monster's) and its fling -----------------------------
    private bool fierceKilled;
    private Vector3 handWas;
    private Vector3 handGoing;
    private bool handKnown;

    // In a monster's hand: the Pickaxe monster's own pick, or any pick held by the monster you play.
    private bool byMonster
    {
        get { return monsterPick != null || (item != null && item.Mine && item.Hand >= 0 && MonsterPlayer.IsMonster); }
    }

    // Whether it's in something now (a body, a dummy, a monster).
    internal bool InSomething
    {
        get { return into != Into.Nothing; }
    }

    // It can't land on anything for this long (a fresh throw's hand-over, a monster's pick put back).
    internal void Rest(float seconds)
    {
        againAt = Mathf.Max(againAt, Time.time + Mathf.Max(seconds, 0f));
        Remember();
    }

    // How fast the hand holding it goes (its pose as the hand left it, before it's pinned in anything).
    private void TrackHand(float dt)
    {
        Vector3 at = transform.position;
        if (item.Hand < 0 || !handKnown)
        {
            handKnown = item.Hand >= 0;
            handWas = at;
            handGoing = item.Hand < 0 && item.Body != null && !item.Body.isKinematic ? item.Body.linearVelocity : Vector3.zero;
            return;
        }
        Vector3 now = (at - handWas) / dt;
        if (now.sqrMagnitude > MostSpeed * MostSpeed)
        {
            now = Vector3.ClampMagnitude(now, MostSpeed);
        }
        handGoing = Vector3.Lerp(handGoing, now, 1f - Mathf.Exp(-dt * 25f));
        handWas = at;
    }

    // How far in a fierce pick has to be to kill: Fierce Kills At of the way it can go (through a limb or
    // the body, or as far as the skull lets it).
    private float FierceDepth()
    {
        float most = mostIn;
        float through = ThroughAt();
        if (through < most)
        {
            most = through;
        }
        return Mathf.Max(countsAt, fierceKillsAt * Mathf.Max(most, 0.01f));
    }

    // A fierce pick's in deep enough: a dummy it's in dies (its own Stab's "kills"). A player's judged as
    // the stab lands instead (HarmsFierce).
    private void FierceKill()
    {
        fierceKilled = true;
        if (!byMonster)
        {
            return;   // only in a monster's hand (picked up by an ape it's a pickaxe like any other)
        }
        float radius = HoleSize();
        if (into == Into.Player)
        {
            return;   // a player: its stab's judged as it lands (HarmsFierce: the head kills, the rest holds)
        }
        if (into == Into.Dummy && dummy != null)
        {
            GillaMonsterKills.Struck(dummy);
            dummy.Stab(section, point, radius, Kills);
            Buzz(1f, 0.2f);
        }
    }

    // Torn out of a body: the body's thrown on the way the hand was going (fling of its speed, at most
    // flingMost), for everyone (RPC_Flung).
    private void FlingsBody()
    {
        if (into != Into.Body || fling <= 0f || !item.Mine || item.Hand < 0)
        {
            return;
        }
        Vector3 v = Vector3.ClampMagnitude(handGoing * fling, Mathf.Max(flingMost, 0f));
        if (v.sqrMagnitude < 0.25f)
        {
            return;
        }
        if (Live)
        {
            RPC_Flung(targetId, v);
            return;
        }
        Flung(targetId, v);
    }

    [Rpc(RpcSources.All, RpcTargets.All)]
    public void RPC_Flung(int id, Vector3 velocity, RpcInfo info = default)
    {
        if (!FromHolder(info, false)) return;
        if (float.IsNaN(velocity.x) || float.IsNaN(velocity.y) || float.IsNaN(velocity.z) || float.IsInfinity(velocity.sqrMagnitude)) return;
        velocity = Vector3.ClampMagnitude(velocity, Mathf.Clamp(flingMost, 0f, 16f));
        Flung(id, velocity);
    }

    private void Flung(int id, Vector3 velocity)
    {
        GillaCorpse corpse = GillaCorpse.Find(id);
        if (corpse == null || !corpse.gameObject.activeInHierarchy)
        {
            return;
        }
        if ((corpse.transform.position - transform.position).sqrMagnitude > 25f)
        {
            return;
        }
        corpse.Shove(velocity);
        Sfx.Play(pullSounds, corpse.transform.position, 0.7f * loudness, 0.85f, 0.95f);
    }

    // ---- the Pickaxe monster's throw (MonsterPickThrow): told by its pick, seen on every headset -----------
    // You threw the pick in your monster's hand, from there, that way (MonsterPickThrow.Tick has shown it).
    internal void Thrown(Vector3 from, Vector3 way)
    {
        if (Live && Object != null && Object.HasStateAuthority)
        {
            RPC_Thrown(from, way);
        }
    }

    [Rpc(RpcSources.StateAuthority, RpcTargets.All)]
    public void RPC_Thrown(Vector3 from, Vector3 way, RpcInfo info = default)
    {
        if (info.IsInvokeLocal) return;   // the thrower's shown it already
        if (!FromHolder(info, false)) return;
        if (float.IsNaN(from.x + from.y + from.z) || float.IsNaN(way.x + way.y + way.z) || way.sqrMagnitude < 1e-6f || way.sqrMagnitude > 4f) return;
        NetworkApe by = NetworkApe.Find(info.Source);
        MonsterAvatar worn = by != null ? by.MonsterBody : null;
        if (worn == null || !MonsterPick.For(worn.entry)) return;
        Vector3 near = by.head != null ? by.head.position : by.transform.position;
        if ((from - near).sqrMagnitude > 9f * Mathf.Max(1f, by.SizeNow * by.SizeNow)) return;
        MonsterPickThrow.Show(by, worn, from, way.normalized, false);
    }

    private void Drips()
    {
        Material mat = Spray;
        if (mat == null)
        {
            return;
        }
        GameObject go = new GameObject("PickDrip");
        Transform t = go.transform;
        t.SetParent(transform, false);
        t.localPosition = end != 0 ? edgeTip : spikeTip;
        UnityEngine.Object.Destroy(t.gameObject, 4f);
        Blood.Spray(t, Vector3.down, mat, 1.4f, 3, 3, 0.3f);
    }

    private void CameFrom(float dt)
    {
        float t = 1f - comeFor / 0.12f;
        Transform tr = transform;
        Vector3 pos = transform.position;
        Quaternion rot = Quaternion.Slerp(comeTurn, transform.rotation, t);
        tr.SetPositionAndRotation(Vector3.Lerp(comeFrom, pos, t), rot);
        comeFor -= dt;
    }

    private void WetsTo(int e, float deep)
    {
        if (wetTo[e] < deep + 0.012f)
        {
            wetTo[e] = deep + 0.012f;
            wetAt = Time.time;
            wetChanged = true;
        }
    }

    private void Wets()
    {
        if (wet == null || wetAt < 0f || (!wetChanged && Time.time - wetSaid < 0.5f))
        {
            return;
        }
        wetChanged = false;
        wetSaid = Time.time;
        if (props == null)
        {
            props = new MaterialPropertyBlock();
            GillaStains.LayNoise();
        }
        wet.enabled = true;
        props.SetVector(TipId, new Vector4(tipOnMesh.x, tipOnMesh.y, tipOnMesh.z, wetTo[0] * perMesh));
        props.SetVector(EdgeId, new Vector4(edgeOnMesh.x, edgeOnMesh.y, edgeOnMesh.z, wetTo[1] * perMesh));
        props.SetFloat(DryId, Mathf.Clamp01((Time.time - wetAt) / 45f));
        wet.SetPropertyBlock(props);
    }

    private void Buzz(float strength, float seconds)
    {
        XRNode node;
        int hand = item.Hand;
        if (hand == 0)
        {
            node = XRNode.LeftHand;
        }
        else
        {
            if (hand != 1)
            {
                return;
            }
            node = XRNode.RightHand;
        }
        InputDevice device = InputDevices.GetDeviceAtXRNode(node);
        device.SendHapticImpulse(0, strength, seconds);
    }

    public GillaPickaxe()
    {
        balance = new Vector3(0f, 0.5f, 0f);
        hardSpeed = 6f;
        knockSpeed = 2f;
        inLine = 0.6f;
        pushSpeed = 0.7f;
        stabSpeed = 2.2f;
        glassSpeed = 2.5f;
        firstIn = new Vector2(0.012f, 0.13f);
        skullStops = 0.09f;
        holeRadius = 0.016f;
        chiselIn = 0.45f;
        countsAt = 0.03f;
        reach = 0.025f;
        pullRate = 0.75f;
        leverMost = 28f;
        chiselRadius = 0.022f;
        pushRate = 0.3f;
        monsterHeadHarm = 160f;
        hiddenSince = -1f;
        bodyYanksAt = 0.55f;
        monsterHarm = 45f;
        bodyLeverMost = 45f;
        yanksAt = 0.24f;
        was = new Vector3[2];
        swung = new Vector3[2];
        swungAt = new float[2];
        wetTo = new float[2];
        heldWas = -1;
        wetAt = -1f;
        wetSaid = -100f;
        perMesh = 1f;
        scraping = new bool[2];
        scrapedFrom = new Skin[2];
    }

    static GillaPickaxe()
    {
        TipId = Shader.PropertyToID("_Tip");
        EdgeId = Shader.PropertyToID("_Edge");
        DryId = Shader.PropertyToID("_Dry");
        found = new List<Collider>();
    }
}
