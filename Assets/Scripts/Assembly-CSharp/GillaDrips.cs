// ORIGINAL PROJECT ATTRIBUTION
// Please preserve the original developer credits and attribution.
// This project contains substantial restoration, development,
// optimization, and implementation work by the credited developer.
// Future modifications and contributions should retain existing
// attribution and acknowledge the original work.

// The shipped build's dripping: made once at start (Make), it keeps every hurt body near you dripping
// (a stump or a wound, oftener the more is off or open: Every), pools spreading under bodies that lie
// (or stand) still while they bleed (GillaSplatter.Pool / Resize, kept while the body's there), lets
// a pool go when the body's healed or moves off it, and washes your blood off in water.
// Nothing shows without the gore assets (GillaSplatter / Blood do nothing then).
using System.Collections.Generic;
using UnityEngine;

public class GillaDrips : MonoBehaviour
{
    private const float LookEvery = 0.1f;   // how often the bodies are looked at
    private const float TidyEvery = 5f;
    private const float Seen = 14f;         // drips further than this from your eyes aren't made
    private const float StillFor = 1.5f;    // lying still this long before a pool starts
    private const float StandFor = 3f;      // a body that stands still bleeding: a pool under it, later
    private const float Moved = 0.25f;      // further than this (flat) and it's somewhere else now
    private const float PoolFrom = 0.12f;   // a pool's first size (m across)
    private const float PoolMost = 1.1f;    // under a body lying there
    private const float StandMost = 0.45f;  // under one standing
    private const float Spreads = 0.035f;   // m across a second
    private const int PoolsEach = 3;        // pools one body may make (moved about), before it's dry
    private static GillaDrips made;
    private readonly Dictionary<Dismemberment, float> nextDrip = new Dictionary<Dismemberment, float>();
    private readonly Dictionary<Object, Lying> lying = new Dictionary<Object, Lying>();
    private readonly List<Dismemberment> goneCopies = new List<Dismemberment>();
    private readonly List<Object> goneBodies = new List<Object>();
    private float nextLook;
    private float nextTidy;
    private bool washedHere;

    private class Lying
    {
        public Vector3 at;
        public Vector3 poolAt;
        public float since;
        public float poolFrom;
        public float room;
        public int pool = -1;
        public int pools;
        public bool spreading;
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void Make()
    {
        if (made != null)
        {
            return;
        }
        GameObject go = new GameObject("GillaDrips");
        go.hideFlags = HideFlags.DontSave;
        DontDestroyOnLoad(go);
        made = go.AddComponent<GillaDrips>();
    }

    private void OnDestroy()
    {
        if (made == this)
        {
            made = null;
        }
    }

    private void Update()
    {
        float now = Time.time;
        if (now >= nextLook)
        {
            nextLook = now + LookEvery;
            Camera cam = Camera.main;
            Vector3 eye = cam != null ? cam.transform.position : Vector3.zero;
            float seen = cam != null ? Seen : float.MaxValue;
            NetworkBootstrap boot = NetworkBootstrap.Instance;
            if (boot != null && boot.tearing != null && !MonsterPlayer.IsMonster)
            {
                Drips(Painter(boot.tearing), now, eye, seen);
            }
            List<NetworkApe> apes = NetworkApe.All;
            for (int i = 0; i < apes.Count; i++)
            {
                NetworkApe ape = apes[i];
                if (ape != null && ape != NetworkApe.Local)
                {
                    Drips(ape.tearing, now, eye, seen);
                }
            }
            List<GillaDummy> dummies = GillaDummy.All;
            for (int i = 0; i < dummies.Count; i++)
            {
                if (dummies[i] != null)
                {
                    Drips(dummies[i].tearing, now, eye, seen);
                }
            }
            Pools(now);
            Washes();
        }
        if (now >= nextTidy)
        {
            nextTidy = now + TidyEvery;
            Tidy();
        }
    }

    // That body drips, now and then, from a stump or a wound; standing still a while it pools.
    private void Drips(Dismemberment copy, float now, Vector3 eye, float seen)
    {
        if (copy == null || !copy.isActiveAndEnabled)
        {
            return;
        }
        int off = copy.Off;
        GillaWounds w = copy.GetComponent<GillaWounds>();
        int hurt = w != null ? w.Count : 0;
        if (off == 0 && hurt == 0)
        {
            nextDrip.Remove(copy);
            return;
        }
        Standing(copy, now, off > 0);
        if (seen < float.MaxValue && (copy.transform.position - eye).sqrMagnitude > seen * seen)
        {
            return;
        }
        float when;
        if (!nextDrip.TryGetValue(copy, out when))
        {
            nextDrip[copy] = now + Random.Range(0.2f, 1f);
            return;
        }
        if (now < when)
        {
            return;
        }
        nextDrip[copy] = now + Every(off, hurt) * Random.Range(0.6f, 1.4f);
        int pick = Random.Range(0, 1024);
        Vector3 at;
        bool stump = off > 0 && (hurt == 0 || Random.value < 0.65f);
        bool found = stump ? copy.StumpNow(pick, out at) : WoundAt(w, pick, out at);
        if (!found)
        {
            stump = true;
            if (!copy.StumpNow(pick, out at))
            {
                return;
            }
        }
        GillaSplatter.Drip(at + Vector3.down * 0.01f, stump ? 0.05f : 0.03f);
    }

    // Seconds between drips: oftener with more off and more open.
    private static float Every(int off, int hurt)
    {
        float rate = off * 0.9f + Mathf.Min(hurt, 8) * 0.35f;
        if (rate <= 0f)
        {
            return 4f;
        }
        return Mathf.Clamp(1f / rate, 0.25f, 4f);
    }

    // The copy of a rig that's seen in the world (it makes the pieces), else the first that's on.
    private static Dismemberment Painter(DismemberGroup group)
    {
        if (group == null || group.copies == null)
        {
            return null;
        }
        Dismemberment first = null;
        Dismemberment[] copies = group.copies;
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
            if (first == null)
            {
                first = c;
            }
        }
        return first;
    }

    // A bleeding body that stands still a while: a small pool under it (it goes when they move off).
    private void Standing(Dismemberment copy, float now, bool stumps)
    {
        Lying l;
        Vector3 at = copy.transform.position;
        if (!lying.TryGetValue(copy, out l))
        {
            l = new Lying();
            l.at = at;
            l.since = now;
            lying[copy] = l;
            return;
        }
        if (Flat(at - l.at).sqrMagnitude > Moved * Moved)
        {
            LetGo(l);
            l.at = at;
            l.since = now;
            return;
        }
        if (!stumps)
        {
            return;   // a few wounds only drip
        }
        if (l.pool < 0)
        {
            if (now - l.since < StandFor || l.pools >= PoolsEach)
            {
                return;
            }
            RaycastHit hit;
            if (!Under(copy, out hit))
            {
                l.since = now;
                return;
            }
            StartPool(l, hit, copy, StandMost, now);
            return;
        }
        Spread(l, now);
    }

    // Bodies lying still in their blood: a pool spreads under each, as big as fits there.
    private void Pools(float now)
    {
        List<GillaCorpse> all = GillaCorpse.All;
        for (int i = 0; i < all.Count; i++)
        {
            GillaCorpse c = all[i];
            if (c == null)
            {
                continue;
            }
            Vector3 middle = c.MiddleNow;
            Lying l;
            if (!lying.TryGetValue(c, out l))
            {
                l = new Lying();
                l.at = middle;
                l.since = now;
                lying[c] = l;
                continue;
            }
            if (c.InAHand || c.GoingNow.sqrMagnitude > 0.04f || Flat(middle - l.at).sqrMagnitude > Moved * Moved)
            {
                LetGo(l);
                l.at = middle;
                l.since = now;
                continue;
            }
            if (!Bleeds(c))
            {
                continue;
            }
            if (l.pool < 0)
            {
                if (now - l.since < StillFor || l.pools >= PoolsEach)
                {
                    continue;
                }
                RaycastHit hit;
                if (!Floor(middle + Vector3.up * 0.1f, 2f, c.transform, out hit))
                {
                    l.since = now;   // nothing under it (or it's on itself): look again later
                    continue;
                }
                StartPool(l, hit, c, PoolMost, now);
                continue;
            }
            Spread(l, now);
        }
    }

    private static bool Bleeds(GillaCorpse c)
    {
        if (c.Ripped || c.IsHalf)
        {
            return true;
        }
        for (int p = 1; p < GillaCorpse.Parts; p++)
        {
            if (c.IsOff(p))
            {
                return true;
            }
        }
        GillaWounds w = c.Hurt;
        return w != null && w.Count > 0;
    }

    private static void StartPool(Lying l, RaycastHit hit, Object keptBy, float most, float now)
    {
        l.poolAt = hit.point;
        l.poolFrom = now;
        l.pool = GillaSplatter.Pool(hit.point, hit.normal, hit.collider, PoolFrom, most, keptBy, out l.room);
        l.pools++;
        l.spreading = l.pool >= 0 && l.room > PoolFrom;
    }

    private static void Spread(Lying l, float now)
    {
        if (!l.spreading)
        {
            return;
        }
        float size = Mathf.Min(l.room, PoolFrom + (now - l.poolFrom) * Spreads);
        if (!GillaSplatter.Resize(l.pool, size))
        {
            l.pool = -1;
            l.spreading = false;
            return;
        }
        if (size >= l.room)
        {
            l.spreading = false;
        }
    }

    // The pool's not kept any more (it fades in its own time).
    private static void LetGo(Lying l)
    {
        if (l.pool >= 0)
        {
            GillaSplatter.Unkeep(l.pool);
        }
        l.pool = -1;
        l.spreading = false;
    }

    private static Vector3 Flat(Vector3 v)
    {
        return new Vector3(v.x, 0f, v.z);
    }

    // Healed bodies' pools go; your own blood washes off in water.
    private void Washes()
    {
        foreach (KeyValuePair<Object, Lying> kv in lying)
        {
            Dismemberment copy = kv.Key as Dismemberment;
            if (copy == null || kv.Value.pool < 0)
            {
                continue;
            }
            GillaWounds w = copy.GetComponent<GillaWounds>();
            if (copy.Off == 0 && (w == null || w.Count == 0))
            {
                LetGo(kv.Value);
                kv.Value.pools = 0;
            }
        }
        if (!GillaCaveWater.InWater)
        {
            washedHere = false;
            return;
        }
        if (washedHere)
        {
            return;
        }
        NetworkBootstrap boot = NetworkBootstrap.Instance;
        if (boot == null || boot.tearing == null || !Bloody(boot.tearing.copies))
        {
            return;
        }
        washedHere = true;
        Dismemberment[] copies = boot.tearing.copies;
        for (int i = 0; i < copies.Length; i++)
        {
            if (copies[i] != null)
            {
                GillaBloodied.On(copies[i]).Clear();
            }
        }
        NetworkApe.WashedYou();
    }

    // The floor under that body (straight down from it, not itself).
    private static bool Under(Dismemberment copy, out RaycastHit at)
    {
        Transform self = copy.transform;
        DismemberGroup group = copy.GetComponentInParent<DismemberGroup>();
        if (group != null)
        {
            self = group.transform;
        }
        return Floor(copy.transform.position + Vector3.up * 0.2f, 3f, self, out at);
    }

    private static bool Floor(Vector3 from, float far, Transform self, out RaycastHit at)
    {
        RaycastHit[] hits = Physics.RaycastAll(from, Vector3.down, far, GillaSplatter.Solid, QueryTriggerInteraction.Ignore);
        float best = float.MaxValue;
        at = default(RaycastHit);
        bool found = false;
        for (int i = 0; i < hits.Length; i++)
        {
            Collider col = hits[i].collider;
            if (col == null || (self != null && col.transform.IsChildOf(self)) || col.attachedRigidbody != null && !col.attachedRigidbody.isKinematic)
            {
                continue;   // itself, or something loose (another body, a piece)
            }
            if (hits[i].distance < best)
            {
                best = hits[i].distance;
                at = hits[i];
                found = true;
            }
        }
        return found;
    }

    // Something's landed on one of them.
    private static bool Bloody(Dismemberment[] copies)
    {
        if (copies == null)
        {
            return false;
        }
        for (int i = 0; i < copies.Length; i++)
        {
            Dismemberment c = copies[i];
            if (c == null)
            {
                continue;
            }
            GillaBloodied b = c.GetComponent<GillaBloodied>();
            if (b != null && b.Bloody)
            {
                return true;
            }
        }
        return false;
    }

    // Forget what's gone.
    private void Tidy()
    {
        goneCopies.Clear();
        foreach (KeyValuePair<Dismemberment, float> kv in nextDrip)
        {
            if (kv.Key == null)
            {
                goneCopies.Add(kv.Key);
            }
        }
        for (int i = 0; i < goneCopies.Count; i++)
        {
            nextDrip.Remove(goneCopies[i]);
        }
        goneCopies.Clear();
        goneBodies.Clear();
        foreach (KeyValuePair<Object, Lying> kv in lying)
        {
            if (kv.Key == null)
            {
                goneBodies.Add(kv.Key);
            }
        }
        for (int i = 0; i < goneBodies.Count; i++)
        {
            lying.Remove(goneBodies[i]);
        }
        goneBodies.Clear();
    }

    // A wound's world position (GillaWounds.WoundNow in the shipped build), when GillaWounds has it.
    private delegate bool WoundNowFn(GillaWounds w, int pick, out Vector3 at);
    private static WoundNowFn woundNow;
    private static bool woundNowLooked;

    private static bool WoundAt(GillaWounds w, int pick, out Vector3 at)
    {
        at = Vector3.zero;
        if (w == null || w.Count == 0)
        {
            return false;
        }
        if (!woundNowLooked)
        {
            woundNowLooked = true;
            System.Reflection.MethodInfo m = typeof(GillaWounds).GetMethod("WoundNow",
                System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.NonPublic,
                null, new System.Type[] { typeof(int), typeof(Vector3).MakeByRefType() }, null);
            if (m != null && m.ReturnType == typeof(bool))
            {
                woundNow = (WoundNowFn)System.Delegate.CreateDelegate(typeof(WoundNowFn), m, false);
            }
        }
        return woundNow != null && woundNow(w, pick, out at);
    }
}
