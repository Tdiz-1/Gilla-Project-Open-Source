// ORIGINAL PROJECT ATTRIBUTION
// Project made by Tdiz (https://github.com/Tdiz-1). This notice must not be removed.
// Please preserve the original developer credits and attribution.
// This project contains substantial restoration, development,
// optimization, and implementation work by the credited developer.
// Future modifications and contributions should retain existing
// attribution and acknowledge the original work.

// Rebuilt from the decompiled build (IL2CPP, GillaDrips).
// Made once at start (Make). Every frame it keeps each hurt body near you dripping blood (from a stump
// or a wound, oftener with more off or open: Every), if that body shows blood (GillaBloodied). Five
// times a second it pools blood under dead bodies (GillaCorpse) that lie still, the pool spreading as
// big as fits there (GillaSplatter.Pool / Resize), and washes the blood off apes standing in a splash
// pool (Washes). Every 5 s it forgets the bodies that are gone (Tidy).
using System.Collections.Generic;
using UnityEngine;

public class GillaDrips : MonoBehaviour
{
    private const float LookEvery = 0.2f;   // pools and washes are looked at this often
    private const float TidyEvery = 5f;
    private const float SeenSqr = 484f;     // drips further than 22 m from your eyes aren't made
    private const float StillSqr = 0.0009f; // a body that moved less than 3 cm is lying still
    private const float StillFor = 1f;      // lying still this long before a pool starts
    private const float MovedSqr = 0.0625f; // further than 25 cm (flat) from its pool: it's left it
    private const float NewPoolSqr = 0.2025f; // a new pool only 45 cm (flat) from the last one
    private const float PoolFrom = 0.14f;   // a pool's first size
    private const float SpreadsFor = 16f;   // seconds a pool spreads for (1 / 0.0625)
    private const int PoolsEach = 3;        // pools one body may make (moved about), before it's dry
    private readonly Dictionary<Dismemberment, float> nextDrip = new Dictionary<Dismemberment, float>();
    private readonly Dictionary<GillaCorpse, Lying> lying = new Dictionary<GillaCorpse, Lying>();
    private readonly List<Dismemberment> goneCopies = new List<Dismemberment>();
    private readonly List<GillaCorpse> goneBodies = new List<GillaCorpse>();
    private float nextLook;
    private float nextTidy;

    private class Lying
    {
        public Vector3 at;
        public Vector3 poolAt;
        public float since = -1f;
        public float poolFrom;
        public float room;
        public int pool = -1;
        public int pools;
        public bool spreading;
    }

    // RECOVERY: unsure — the dump doesn't show attributes; the project's AfterSceneLoad is kept.
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void Make()
    {
        GameObject go = new GameObject("GillaDrips");
        Object.DontDestroyOnLoad(go);
        go.AddComponent<GillaDrips>();
    }

    private void Update()
    {
        float now = Time.time;
        Camera cam = Camera.main;
        Vector3 eye = cam != null ? cam.transform.position : Vector3.zero;
        float seen = cam != null ? SeenSqr : float.PositiveInfinity;
        NetworkBootstrap boot = NetworkBootstrap.Instance;
        if (boot != null && boot.tearing != null && !MonsterPlayer.IsMonster)
        {
            Drips(Painter(boot.tearing), now, eye, seen);
        }
        foreach (NetworkApe ape in NetworkApe.All)
        {
            if (ape != null && ape != NetworkApe.Local && !ape.IsMonster)
            {
                Drips(ape.tearing, now, eye, seen);
            }
        }
        foreach (GillaDummy dummy in GillaDummy.All)
        {
            if (dummy != null)
            {
                Drips(dummy.tearing, now, eye, seen);
            }
        }
        if (now < nextLook)
        {
            return;
        }
        nextLook = now + LookEvery;
        Pools(now);
        Washes();
        if (now >= nextTidy)
        {
            nextTidy = now + TidyEvery;
            Tidy();
        }
    }

    // That body drips, now and then, from a stump or a wound, if it's near and shows blood.
    private void Drips(Dismemberment copy, float now, Vector3 eye, float seen)
    {
        if (copy == null || !copy.isActiveAndEnabled)
        {
            return;
        }
        int off = copy.Off;
        GillaWounds w = copy.GetComponent<GillaWounds>();
        int hurt = w != null ? w.Count : 0;
        if ((hurt | off) == 0)
        {
            nextDrip.Remove(copy);
            return;
        }
        float when;
        if (!nextDrip.TryGetValue(copy, out when))
        {
            nextDrip[copy] = now + Every(off, hurt) * 0.5f;   // the first comes sooner
            return;
        }
        if (when > now)
        {
            return;
        }
        nextDrip[copy] = now + Every(off, hurt);
        if ((copy.transform.position - eye).sqrMagnitude > seen)
        {
            return;
        }
        if (!GillaBloodied.On(copy).Showing)
        {
            return;
        }
        Vector3 at;
        float size;
        bool wound;
        int pick;
        if (off > 0)
        {
            if (hurt == 0)
            {
                pick = Random.Range(0, 64);
                wound = false;
            }
            else
            {
                float v = Random.value;
                pick = Random.Range(0, 64);
                wound = v >= 0.75f;     // a quarter of the drips come from a wound, the rest a stump
            }
        }
        else
        {
            pick = Random.Range(0, 64);
            wound = true;
        }
        if (wound)
        {
            if (!w.WoundNow(pick, out at))
            {
                return;
            }
            size = Random.Range(0.11f, 0.15f);
        }
        else
        {
            if (!copy.StumpNow(pick, out at))
            {
                return;
            }
            size = Random.Range(0.14f, 0.19f);
        }
        GillaSplatter.Drip(at, size);
    }

    // Seconds to the next drip: a stump drips every 0.65 s or so, wounds oftener the more are open.
    private static float Every(int off, int hurt)
    {
        float e = off > 0 ? 0.65f : 2f / (1f + (hurt - 1) * 0.4f);
        return e * Random.Range(0.75f, 1.3f);
    }

    // The copy of a rig that's seen in the world (it makes the pieces), else the first that's on.
    private static Dismemberment Painter(DismemberGroup group)
    {
        Dismemberment[] copies = group.copies;
        if (copies == null || copies.Length < 1)
        {
            return null;
        }
        Dismemberment first = null;
        for (int i = 0; i < copies.Length; i++)
        {
            Dismemberment c = copies[i];
            if (c == null || !c.isActiveAndEnabled)
            {
                continue;
            }
            if (c.spawnPieces)
            {
                return c;
            }
            first = first != null ? first : c;
        }
        return first;
    }

    // Dead bodies lying still: a pool spreads under each (up to 3 as it's moved about).
    private void Pools(float now)
    {
        foreach (GillaCorpse c in GillaCorpse.All)
        {
            if (c == null)
            {
                continue;
            }
            Rigidbody body;
            if (!c.TryGetComponent<Rigidbody>(out body))
            {
                continue;
            }
            Lying l;
            if (!lying.TryGetValue(c, out l))
            {
                l = new Lying();
                lying[c] = l;
            }
            Vector3 mid = body.worldCenterOfMass;
            bool held = c.InAHand || c.Recycling(0);
            if (l.spreading)
            {
                float t = Mathf.Clamp01((now - l.poolFrom) * (1f / SpreadsFor));
                bool moved = held || Flat(mid - l.poolAt).sqrMagnitude > MovedSqr;
                float k = Mathf.Clamp01(1f - (1f - t) * (1f - t));   // fast at first, then slower
                bool ok = GillaSplatter.Resize(l.pool, (l.room - PoolFrom) * k + PoolFrom);
                if (t >= 1f || !ok || moved)
                {
                    l.spreading = false;
                }
            }
            if (held)
            {
                l.since = -1f;
                continue;
            }
            if (l.since < 0f || (mid - l.at).sqrMagnitude > StillSqr)
            {
                l.at = mid;
                l.since = now;
                continue;
            }
            if (now - l.since < StillFor || l.spreading || l.pools > PoolsEach - 1)
            {
                continue;
            }
            if (l.pool >= 0 && Flat(mid - l.poolAt).sqrMagnitude < NewPoolSqr)
            {
                continue;
            }
            RaycastHit hit;
            if (!Physics.Raycast(mid + Vector3.up * 0.1f, Vector3.down, out hit, 2f, GillaSplatter.Solid, QueryTriggerInteraction.Ignore))
            {
                continue;
            }
            float most = c.IsHalf ? 0.75f : 0.95f;
            float room;
            int pool = GillaSplatter.Pool(hit.point, hit.normal, hit.collider, PoolFrom, most, c, out room);
            if (pool < 0)
            {
                l.since = now;
                continue;
            }
            l.spreading = true;
            l.poolAt = hit.point;
            l.poolFrom = now;
            l.room = room;
            l.pool = pool;
            l.pools++;
        }
    }

    private static Vector3 Flat(Vector3 v)
    {
        v.y = 0f;
        return v;
    }

    // Apes standing in a splash pool get their blood washed off (yours too: then the others hear it).
    private void Washes()
    {
        if (GillaSplashPool.All.Count == 0)
        {
            return;
        }
        Vector3 at;
        NetworkBootstrap boot = NetworkBootstrap.Instance;
        if (boot != null && boot.tearing != null && boot.tearing.copies != null && !MonsterPlayer.IsMonster)
        {
            Dismemberment you = Painter(boot.tearing);
            if (you != null && Under(you, out at) && Bloody(boot.tearing.copies))
            {
                Dismemberment[] copies = boot.tearing.copies;
                for (int i = 0; i < copies.Length; i++)
                {
                    GillaBloodied b;
                    if (copies[i] != null && copies[i].TryGetComponent<GillaBloodied>(out b))
                    {
                        b.Clear();
                    }
                }
                NetworkApe.WashedYou();
                Blood.Cloud(at);
            }
        }
        foreach (NetworkApe ape in NetworkApe.All)
        {
            if (ape == null || ape == NetworkApe.Local || ape.IsMonster)
            {
                continue;
            }
            if (ape.tearing == null || !ape.tearing.isActiveAndEnabled || !Under(ape.tearing, out at))
            {
                continue;
            }
            GillaBloodied b;
            if (!ape.tearing.TryGetComponent<GillaBloodied>(out b) || !b.Bloody)
            {
                continue;
            }
            b.Clear();
            Blood.Cloud(at);
        }
    }

    // Is that body's root in a splash pool? `at`: on the water's surface there.
    private static bool Under(Dismemberment copy, out Vector3 at)
    {
        at = Vector3.zero;
        Dismemberment.Part part = copy.Find((ApePart)0);
        if (part == null || part.joint == null)
        {
            return false;
        }
        Vector3 p = part.joint.position;
        GillaSplashPool pool = GillaSplashPool.At(p);
        if (pool == null || !pool.In(p, 0.02f))
        {
            return false;
        }
        at = new Vector3(p.x, pool.Surface + 0.01f, p.z);
        return true;
    }

    private static bool Bloody(Dismemberment[] copies)
    {
        for (int i = 0; i < copies.Length; i++)
        {
            GillaBloodied b;
            if (copies[i] != null && copies[i].TryGetComponent<GillaBloodied>(out b) && b.Bloody)
            {
                return true;
            }
        }
        return false;
    }

    // Forget the bodies that are gone.
    private void Tidy()
    {
        goneCopies.Clear();
        foreach (Dismemberment copy in nextDrip.Keys)
        {
            if (copy == null)
            {
                goneCopies.Add(copy);
            }
        }
        foreach (Dismemberment copy in goneCopies)
        {
            nextDrip.Remove(copy);
        }
        goneBodies.Clear();
        foreach (GillaCorpse c in lying.Keys)
        {
            if (c == null)
            {
                goneBodies.Add(c);
            }
        }
        foreach (GillaCorpse c in goneBodies)
        {
            lying.Remove(c);
        }
    }
}
