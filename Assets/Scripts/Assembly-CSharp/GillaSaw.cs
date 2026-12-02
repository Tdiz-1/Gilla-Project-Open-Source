// GillaSaw: what a saw does to a body (the robot's chainsaw hand, RobotSaw).
//
//  * GillaSaw (static): the cuts on a body, the same on every headset: Bite opens (or deepens) a saw
//    slot, a kerf, in a body's part (GillaWounds.Kerf, in the body's rest-pose space) and bleeds it;
//    CutPart takes a part off once it's sawn through (Dismemberment's own tear). WhenCut holds work
//    back till it may run.
//  * GillaSawPump: the one per scene that runs each frame what the saws leave waiting (the kerfs
//    easing open, the work held back).
//  * GillaSawHits: on the robot you play, where its running bar meets someone: an ape, a practice
//    dummy or a body. It saws into the part it's in (deeper the longer it's held there), and through,
//    the part comes off (a head: they're dead); sawn through the middle, they die. It's the sawing
//    player's headset that judges the cut, and tells everyone with the apes', dummies' and bodies' own
//    saw RPCs (the slot as it bites, the cut when it's through: NetworkApe.RPC_SawBite / RPC_SawThrough /
//    RPC_SawCorpse, GillaDummy.SawBite / SawThrough), so offline it all just happens here.
//    Loose pieces (an arm on the floor, one in someone's hand) it slices in two (GillaSlice).
using System;
using System.Collections.Generic;
using UnityEngine;

public static class GillaSaw
{
    private static readonly List<(Func<bool> ready, Action then)> waitingCuts = new List<(Func<bool>, Action)>();

    public static int CutsWaiting
    {
        get { return waitingCuts.Count; }
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ForgetCuts()
    {
        waitingCuts.Clear();
        cutsOnTheWay.Clear();
    }

    // Runs `then` once `ready` says it may (checked each frame; at once if it already may).
    public static void WhenCut(Func<bool> ready, Action then)
    {
        if (then == null)
        {
            return;
        }
        if (ready == null || Ready(ready))
        {
            Run(then);
            return;
        }
        waitingCuts.Add((ready, then));
        GillaSawPump.Ensure();
    }

    private static bool Ready(Func<bool> ready)
    {
        try
        {
            return ready();
        }
        catch (Exception e)
        {
            Debug.LogException(e);
            return true;
        }
    }

    private static void Run(Action then)
    {
        if (then == null)
        {
            return;
        }
        try
        {
            then();
        }
        catch (Exception e)
        {
            Debug.LogException(e);
        }
    }

    internal static void PumpCuts()
    {
        for (int i = 0; i < waitingCuts.Count; i++)
        {
            var w = waitingCuts[i];
            if (!Ready(w.ready))
            {
                continue;
            }
            waitingCuts.RemoveAt(i);
            i--;
            Run(w.then);
        }
    }

    // A saw slot in this body copy's section (body space: the blade's normal, the slot's middle,
    // the way in, and its half width, depth and length); bleeding as it goes, if asked.
    public static void Bite(Dismemberment copy, GoreSection section, int slot, Vector3 normal, Vector3 middle, Vector3 way, Vector3 half, bool bleed)
    {
        if (copy == null)
        {
            return;
        }
        GillaWounds w = GillaWounds.On(copy);
        if (w == null)
        {
            return;
        }
        if (slot < 0)
        {
            slot = w.KerfOn(section, normal);
            if (slot < 0)
            {
                slot = w.FreeKerf(section);
            }
        }
        w.Kerf(slot, section, normal, middle, way, half, false);
        if (bleed)
        {
            Spurt(w, section, middle, way, half, copy.bloodMaterial);
        }
    }

    // The build's: the blade's plane as a GillaRip.Along (body space), so the slot's kerf and the cut
    // after it are on the same plane.
    public static void Bite(Dismemberment copy, GoreSection section, int slot, GillaRip.Along along, Vector3 middle, Vector3 way, Vector3 half, bool bleed)
    {
        if (copy == null)
        {
            return;
        }
        GillaWounds w = GillaWounds.On(copy);
        if (w == null)
        {
            return;
        }
        if (slot < 0 || slot >= GillaWounds.Kerfs)
        {
            slot = w.KerfOn(section, along);
            if (slot < 0)
            {
                slot = w.FreeKerf(section);
            }
        }
        w.Kerf(slot, section, along, middle, way, half, false);
        if (bleed)
        {
            Spurt(w, section, middle, way, half, copy.bloodMaterial);
        }
    }

    public static void Bite(GillaWounds w, GoreSection section, int slot, Vector3 normal, Vector3 middle, Vector3 way, Vector3 half, bool bleed)
    {
        if (w == null)
        {
            return;
        }
        if (slot < 0)
        {
            slot = w.KerfOn(section, normal);
            if (slot < 0)
            {
                slot = w.FreeKerf(section);
            }
        }
        w.Kerf(slot, section, normal, middle, way, half, false);
    }

    // Blood out of the slot's mouth, back along the way the saw went in.
    public static void Spurt(GillaWounds w, GoreSection section, Vector3 middle, Vector3 way, Vector3 half, Material blood)
    {
        if (w == null || blood == null)
        {
            return;
        }
        Vector3 bodyEntry = middle - way.normalized * half.y;
        string bone = w.SawBone(section, w.transform.position);
        Vector3 at = w.WorldPoint(bone, bodyEntry);
        Vector3 back = -w.WorldWay(bone, way);
        Vector3 dir = (back + UnityEngine.Random.insideUnitSphere * 0.45f).normalized;
        Blood.Burst(at, dir, blood, 0.12f);
    }

    // Sawn through: the part comes off along the cut (the copy's own saw: the plane through `at`,
    // square to `normal`), its slots closed. A part already sawn off is sawn again (its stump shorter).
    // With no plane given (the build's GillaRip.Along "middle"): cut at the part's joint, square to it.
    public static void CutPart(Dismemberment copy, ApePart part, Vector3 impulse)
    {
        if (copy == null)
        {
            return;
        }
        Dismemberment.Part p = copy.Find(part);
        Vector3 at = p != null && p.joint != null ? p.joint.position : copy.transform.position;
        Vector3 along = p != null && p.joint != null && p.jointOut != null ? p.jointOut.position - p.joint.position : Vector3.zero;
        CutPart(copy, part, at, along, impulse);
    }

    public static void CutPart(Dismemberment copy, ApePart part, Vector3 at, Vector3 normal, Vector3 impulse)
    {
        if (copy == null || (copy.IsTorn(part) && !copy.IsSawn(part)))
        {
            return;
        }
        // cut along the plane on a worker thread and taken off once that's done: never waited on
        GillaRip.Along along;
        if (normal.sqrMagnitude > 1e-8f && copy.AlongOf(part, at, normal.normalized, out along))
        {
            CutPart(copy, part, along, impulse);
            return;
        }
        GillaWounds w = copy.GetComponent<GillaWounds>();
        if (w != null)
        {
            GoreSection section = SectionOf(part);
            foreach (int slot in new List<int>(w.OpenKerfs()))
            {
                if (w.KerfSection(slot) == section)
                {
                    w.EndKerf(slot);
                }
            }
        }
        copy.Saw(part, at, normal, impulse);
    }

    // The build's: sawn through along the blade's plane (body space, the kerf's): once the part's skin
    // is cut along it (worker threads, GillaWounds.SawPartReady) the part comes off there
    // (Dismemberment.SawAlong), its slots closed.
    // then: run once it's off (or couldn't be), e.g. a head's owner dying only once the head's off.
    // A part with a cut already on its way isn't cut again: then waits for that one.
    public static void CutPart(Dismemberment copy, ApePart part, GillaRip.Along along, Vector3 impulse, Action then = null)
    {
        if (copy == null || (copy.IsTorn(part) && !copy.IsSawn(part)))
        {
            Run(then);
            return;
        }
        var key = (copy, part);
        Action waiting;
        if (cutsOnTheWay.TryGetValue(key, out waiting))
        {
            cutsOnTheWay[key] = waiting + then;
            return;
        }
        cutsOnTheWay[key] = then;
        GillaWounds.On(copy);   // its wounds (and so its saw cuts) ready to be begun
        WhenCut(() => copy == null || GillaWounds.SawPartReady(copy, part, along), () =>
        {
            try
            {
                if (copy == null || (copy.IsTorn(part) && !copy.IsSawn(part)))
                {
                    return;
                }
                GillaWounds w = copy.GetComponent<GillaWounds>();
                if (w != null)
                {
                    GoreSection section = SectionOf(part);
                    foreach (int slot in new List<int>(w.OpenKerfs()))
                    {
                        if (w.KerfSection(slot) == section)
                        {
                            w.EndKerf(slot);
                        }
                    }
                }
                copy.SawAlong(part, along, impulse);
            }
            finally
            {
                Action after;
                cutsOnTheWay.TryGetValue(key, out after);
                cutsOnTheWay.Remove(key);
                Run(after);
            }
        });
    }

    // The parts with a cut on its way (its halves being worked out), and what waits for each.
    private static readonly Dictionary<(Dismemberment, ApePart), Action> cutsOnTheWay = new Dictionary<(Dismemberment, ApePart), Action>();

    // Whether this part has a cut on its way (not off yet, but it will be in a frame or two).
    public static bool CutOnTheWay(Dismemberment copy, ApePart part)
    {
        return copy != null && cutsOnTheWay.ContainsKey((copy, part));
    }

    // Whether there's still this part on the copy to saw.
    public static bool Resawable(Dismemberment copy, ApePart part)
    {
        return copy != null && !copy.IsTorn(part) && copy.Find(part) != null;
    }

    // The part a section comes off as (the head and the arms; not the middle).
    public static bool PartOf(GoreSection s, out ApePart part)
    {
        switch (s)
        {
            case GoreSection.Head:
                part = ApePart.Head;
                return true;
            case GoreSection.ArmL:
                part = ApePart.ArmL;
                return true;
            case GoreSection.ArmR:
                part = ApePart.ArmR;
                return true;
            default:
                part = ApePart.Head;
                return false;
        }
    }

    public static bool ArmOf(GoreSection s, out ApePart part)
    {
        return PartOf(s, out part) && part != ApePart.Head;
    }

    private static GoreSection SectionOf(ApePart part)
    {
        return part == ApePart.Head ? GoreSection.Head : (part == ApePart.ArmL ? GoreSection.ArmL : GoreSection.ArmR);
    }
}

public class GillaSawPump : MonoBehaviour
{
    private static GillaSawPump instance;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void Forget()
    {
        instance = null;
    }

    internal static void Ensure()
    {
        if (instance != null || !Application.isPlaying)
        {
            return;
        }
        GameObject go = new GameObject("GillaSawPump");
        go.hideFlags = HideFlags.HideInHierarchy;
        DontDestroyOnLoad(go);
        instance = go.AddComponent<GillaSawPump>();
    }

    private void Update()
    {
        GillaSaw.PumpCuts();
        GillaWounds.PumpKerfs();
    }
}

public class GillaSawHits : MonoBehaviour
{
    public RobotSaw saw;

    private class Cut
    {
        public NetworkApe ape;
        public GillaDummy dummy;
        public GillaCorpse body;
        public GillaWounds wounds;
        public GoreSection section;
        public int slot;
        public Vector3 normal;   // body space
        public Vector3 entry;    // body space, on the skin
        public Vector3 way;      // body space
        public string bone;
        public float units;      // body units a metre
        public float halfLength; // body units (0: right across)
        public float through;    // how deep it has to go, m
        public float depth;      // how deep it is, m
        public float touched;
        public bool done;
        public float sentAt = -10f;
        public bool stabbed;
        public Vector3 worldNormal; // the blade's, as it went in
        public float shift;         // m the plane's moved along its normal (a body cut: through its middle)
        public Vector3 middle;      // the slot now (body space)
        public Vector3 half;

        public bool Same(NetworkApe a, GillaDummy d, GillaCorpse b, GoreSection s)
        {
            return ape == a && dummy == d && body == b && section == s;
        }
    }

    // How fast it saws (m a second into the part), and how close the bar has to be to count.
    private const float SawSpeed = 0.14f;
    // The user (2026-11-30): "as soon as where your saw hits the player cuts a piece off": the running blade
    // goes straight through whatever part it touches (a finger, a hand, an arm, the head, the body), no sawing in.
    private const bool CutOnContact = true;
    private const float Touch = 0.012f;
    private const float LetGoAfter = 0.2f;
    private const float BladeHalf = 0.004f;
    private const float Samples = 8;
    private const float Near = 2.5f;
    private const float SendEvery = 0.25f;   // the bite to everyone, this often (their mesh budget)
    private Transform sprocket;
    private Transform nose;
    private Transform[] links;
    private readonly List<Cut> cuts = new List<Cut>();
    private float sprayIn;
    private float bitsIn;
    private readonly Dictionary<GillaWounds, float> killed = new Dictionary<GillaWounds, float>();
    // Cutting on contact: one swipe mustn't take a limb off over and over in a few frames (each cut is a
    // lot of work), so a body rests PartCutGap after a part comes off, and a limb is cut at most MostCutsPerPart.
    private const float PartCutGap = 0.4f;
    private const int MostCutsPerPart = 3;
    private readonly Dictionary<GillaWounds, float> partCutAt = new Dictionary<GillaWounds, float>();
    private readonly Dictionary<GillaWounds, int[]> cutsOn = new Dictionary<GillaWounds, int[]>();

    private bool MayCut(GillaWounds w, GoreSection section)
    {
        if (partCutAt.TryGetValue(w, out float at) && Time.time - at < PartCutGap) return false;
        if (cutsOn.TryGetValue(w, out int[] n) && (int)section < n.Length && n[(int)section] >= MostCutsPerPart) return false;
        return true;
    }

    private void Counted(GillaWounds w, GoreSection section)
    {
        if (w == null) return;
        partCutAt[w] = Time.time;
        if (!cutsOn.TryGetValue(w, out int[] n)) cutsOn[w] = n = new int[6];
        if ((int)section < n.Length) n[(int)section]++;
        if (partCutAt.Count > 64)
        {
            partCutAt.Clear();   // bodies long gone: start the bookkeeping afresh
            cutsOn.Clear();
        }
    }
    private const float KilledFor = 8f;
    // The user (2026-12-01): one cut at a time, "if you cut and stuff get stuck inside ... it should never cut
    // again till you exit and cut again". After any cut (a part off, a body cut, a piece sliced) the saw's
    // spent: it cuts nothing more till the bar's been out of everything (bodies, pieces) for ClearFor.
    private bool spent;
    private float clearSince = -1f;
    private const float ClearFor = 0.12f;
    private const float OutBy = 0.02f;   // m past the touch distance it has to be, to be out
    // Never too small a piece: an arm's cut leaves at least LeastArmPiece (m, at size 1) of it past the cut
    // (touching the fingertips takes the hand), and a head's goes within HeadOffMiddle of its middle.
    private const float LeastArmPiece = 0.1f;
    private const float HeadOffMiddle = 0.025f;

    public bool Spent
    {
        get { return spent; }
    }

    // What the bar's still in while it's spent (null: nothing, or it isn't spent).
    public string StuckIn { get; private set; }
    private float stuckSince = -1f;
    private bool toldStuck;
    private const float StuckSay = 3f;

    private void Spend()
    {
        spent = true;
        clearSince = -1f;
    }
    private readonly List<GillaPieceId> touching = new List<GillaPieceId>();
    private readonly HashSet<GillaPieceId> stillIn = new HashSet<GillaPieceId>();
    private Vector3 lastBack;
    private Vector3 lastTip;
    private bool hadBar;

    // What it's in now (empty: nothing), and how far through that is (0 to 1).
    public string Sawing { get; private set; } = "";
    public float Through { get; private set; }
    public int Bites { get; private set; }
    public int Throughs { get; private set; }
    public GoreSection LastThroughSection { get; private set; }
    // The last cut through's plane (body space), as the build keeps it.
    public GillaRip.Along LastThrough { get; private set; }
    public Vector3 BiteAt { get; private set; }
    public Vector3 BiteNormal { get; private set; }
    public Vector3 BiteWay { get; private set; }
    public int Slices { get; private set; }

    private void Start()
    {
        if (saw == null)
        {
            saw = GetComponent<RobotSaw>();
        }
        foreach (Transform t in GetComponentsInChildren<Transform>(true))
        {
            if (t.name == "saw_sprocket")
            {
                sprocket = t;
            }
            else if (t.name == "saw_nose")
            {
                nose = t;
            }
        }
        List<Transform> chain = new List<Transform>();
        foreach (Transform t in GetComponentsInChildren<Transform>(true))
        {
            if (t.name.StartsWith("saw_link_"))
            {
                chain.Add(t);
            }
        }
        links = chain.ToArray();
    }

    // The bar as it is now: from the sprocket (back) to the nose (tip), the blade's normal (out of
    // the chain's loop), and the bar's half height (its middle to the chain's edge).
    public bool Bar(out Vector3 back, out Vector3 tip, out Vector3 normal, out float half)
    {
        back = tip = normal = Vector3.zero;
        half = 0.02f;
        if (sprocket == null || nose == null)
        {
            return false;
        }
        back = sprocket.position;
        tip = nose.position;
        Vector3 along = tip - back;
        float len = along.magnitude;
        if (len < 1e-4f)
        {
            return false;
        }
        along /= len;
        // The link furthest off the bar's line gives the plane of the loop and how tall it is.
        Vector3 off = Vector3.zero;
        float most = 0f;
        if (links != null)
        {
            foreach (Transform l in links)
            {
                if (l == null)
                {
                    continue;
                }
                Vector3 d = l.position - back;
                Vector3 side = d - along * Vector3.Dot(d, along);
                float m = side.sqrMagnitude;
                if (m > most)
                {
                    most = m;
                    off = side;
                }
            }
        }
        if (most < 1e-8f)
        {
            normal = sprocket.forward;
            half = 0.02f;
            return true;
        }
        normal = Vector3.Cross(along, off).normalized;
        half = Mathf.Sqrt(most);
        return true;
    }

    private void LateUpdate()
    {
        float dt = Time.deltaTime;
        bool running = saw != null && saw.MotorRunning && (saw.Now == RobotSaw.Phase.Spin || saw.Now == RobotSaw.Phase.Deploy);
        if (!running || !Bar(out Vector3 back, out Vector3 tip, out Vector3 normal, out float half))
        {
            Sawing = "";
            Through = 0f;
            Forget();
            hadBar = false;
            return;
        }
        float now = Time.time;
        // The best contact: the deepest of the bar's points inside anyone it can saw.
        Cut best = null;
        float bestIn = -1f;
        Vector3 bestAt = Vector3.zero;
        Vector3 bestBar = Vector3.zero;
        Vector3 bestSurface = Vector3.zero;
        Vector3 bestOut = Vector3.zero;
        float reach = half + Touch;
        Vector3 mid = (back + tip) * 0.5f;
        bool inAny = false;
        string inWhat = null;

        void Try(NetworkApe ape, GillaDummy dummy, GillaCorpse body, GillaWounds w)
        {
            if (w == null)
            {
                return;
            }
            // one it's killed is still something the bar's in (it isn't cut again, but it isn't out of it)
            bool dead = killed.TryGetValue(w, out float at) && Time.time - at < KilledFor;
            for (int i = 0; i <= Samples; i++)
            {
                Vector3 p = Vector3.Lerp(back, tip, i / Samples);
                bool on;
                GoreSection section;
                string bone;
                Vector3 surface, outward;
                float inside;
                try
                {
                    on = w.SawSurface(p, reach + 0.1f, out section, out bone, out surface, out outward, out inside);
                }
                catch (System.Exception e) when (e is MissingReferenceException || e is System.NullReferenceException)
                {
                    // something of that body's gone from under it: leave it be (one broken body mustn't stop the saw)
                    killed[w] = Time.time;
                    return;
                }
                if (!on)
                {
                    continue;
                }
                // The chain's edge, not the bar's middle, is what cuts.
                float deep = inside + half;
                if (deep >= -(Touch + OutBy))
                {
                    inAny = true;
                    if (inWhat == null)
                    {
                        inWhat = (ape != null ? "player " + ape.PlayerName : dummy != null ? "a dummy" : "a body") + " (" + section + (dead ? ", killed" : "") + ")";
                    }
                }
                if (dead || spent || deep < -Touch || deep <= bestIn || w.Gone(section) || !MayCut(w, section))
                {
                    continue;
                }
                Cut c = Find(ape, dummy, body, section);
                if (c == null)
                {
                    c = Begin(ape, dummy, body, w, section, bone, surface, outward, normal);
                    if (c == null)
                    {
                        continue;
                    }
                }
                best = c;
                bestIn = deep;
                bestAt = p;
                bestBar = p;
                bestSurface = surface;
                bestOut = outward;
            }
        }

        NetworkApe me = NetworkApe.Local;
        foreach (NetworkApe a in NetworkApe.All)
        {
            if (a == null || a == me || a.IsMonster || a.tearing == null || a.head == null || !a.tearing.gameObject.activeInHierarchy)
            {
                continue;
            }
            // a safe place (the sandbox outside its PvP area, the spawn room): the saw doesn't bite them
            // (they'd refuse it anyway: NetworkApe's BaseHarm)
            if (!MonsterPlayer.SandboxLets(a))
            {
                continue;
            }
            if ((a.head.position - mid).sqrMagnitude > Near * Near)
            {
                continue;
            }
            Try(a, null, null, GillaWounds.On(a.tearing));
        }
        foreach (GillaDummy d in GillaDummy.All)
        {
            if (d == null || d.tearing == null || !d.tearing.gameObject.activeInHierarchy || (d.tearing.transform.position - mid).sqrMagnitude > Near * Near * 2f)
            {
                continue;
            }
            Try(null, d, null, GillaWounds.On(d.tearing));
        }
        foreach (GillaCorpse b in GillaCorpse.All)
        {
            // a body put away (hidden, kept in the list till it's destroyed) isn't there to be in
            if (b == null || b.Hurt == null || !b.gameObject.activeInHierarchy || (b.transform.position - mid).sqrMagnitude > Near * Near * 2f)
            {
                continue;
            }
            Try(null, null, b, b.Hurt);
        }

        if (best == null)
        {
            Sawing = "";
            Through = 0f;
        }
        else
        {
            best.touched = now;
            Saw(best, dt, bestAt, bestBar, (tip - back).normalized, half);
            Spray(best, bestSurface, bestOut, dt);
        }
        // Cuts it's come out of: left as they are (a slot in them), no longer worked.
        for (int i = cuts.Count - 1; i >= 0; i--)
        {
            Cut c = cuts[i];
            if (c.done || now - c.touched > LetGoAfter || c.wounds == null)
            {
                cuts.RemoveAt(i);
            }
        }
        if (Pieces(back, tip, normal, half, dt))
        {
            inAny = true;
            if (inWhat == null && touching.Count > 0 && touching[0] != null)
            {
                inWhat = "the loose piece " + touching[0].name;
            }
        }
        // Out of everything a moment: it may cut again.
        if (spent)
        {
            if (inAny)
            {
                clearSince = -1f;
                // still in something a while: said once, so a saw that won't cut says why
                if (stuckSince < 0f)
                {
                    stuckSince = now;
                }
                else if (!toldStuck && now - stuckSince >= StuckSay)
                {
                    toldStuck = true;
                    Debug.Log("[GillaSawHits] won't cut again yet: the bar's still in " + (inWhat ?? "something") + " (out of everything a moment and it cuts again)");
                }
            }
            else
            {
                stuckSince = -1f;
                toldStuck = false;
                if (clearSince < 0f)
                {
                    clearSince = now;
                }
                else if (now - clearSince >= ClearFor)
                {
                    spent = false;
                    clearSince = -1f;
                }
            }
        }
        StuckIn = spent && inAny ? inWhat : null;
        lastBack = back;
        lastTip = tip;
        hadBar = true;
    }

    private Cut Find(NetworkApe ape, GillaDummy dummy, GillaCorpse body, GoreSection section)
    {
        foreach (Cut c in cuts)
        {
            if (!c.done && c.Same(ape, dummy, body, section))
            {
                return c;
            }
        }
        return null;
    }

    // A fresh cut: the plane it goes along (the blade's, in the body's space), where it goes in (on
    // the skin) and which way (into the part, square to the blade), and how deep the part is that
    // way.
    private Cut Begin(NetworkApe ape, GillaDummy dummy, GillaCorpse body, GillaWounds w, GoreSection section, string bone, Vector3 surface, Vector3 outward, Vector3 normal)
    {
        Vector3 inWorld = Vector3.ProjectOnPlane(-outward, normal);
        if (inWorld.sqrMagnitude < 1e-6f)
        {
            return null;
        }
        inWorld.Normalize();
        float units = w.BodyUnits(bone);
        Vector3 bodyNormal = w.BodyWay(bone, normal);
        int slot = w.KerfOn(section, bodyNormal);
        if (slot < 0)
        {
            slot = w.FreeKerf(section);
        }
        if (slot < 0)
        {
            return null;
        }
        Cut c = new Cut
        {
            ape = ape,
            dummy = dummy,
            body = body,
            wounds = w,
            section = section,
            slot = slot,
            bone = bone,
            units = units,
            normal = bodyNormal,
            worldNormal = normal,
            entry = w.BodyPoint(bone, surface),
            way = w.BodyWay(bone, inWorld),
            halfLength = section == GoreSection.Torso ? 0.09f * units : 0f,
            through = Thickness(w, section, surface, inWorld),
            touched = Time.time,
        };
        // Already part-way in (a slot left from before, along the same plane): carry on from it.
        Vector2 had = w.KerfDepth(slot);
        if (had.x > 0f && w.KerfOn(section, bodyNormal) == slot)
        {
            c.depth = Mathf.Min(had.x / Mathf.Max(units, 1e-4f), c.through * 0.95f);
        }
        cuts.Add(c);
        Bites++;
        BiteAt = surface;
        BiteNormal = normal;
        BiteWay = inWorld;
        return c;
    }

    // How far through the part it is along this way from where the saw goes in (m).
    private static float Thickness(GillaWounds w, GoreSection section, Vector3 from, Vector3 way)
    {
        const float step = 0.006f;
        float d = 0f;
        for (int i = 1; i < 80; i++)
        {
            Vector3 p = from + way * (i * step);
            if (!w.SawSurface(p, 0.3f, out GoreSection s, out string bone, out Vector3 surface, out Vector3 outward, out float inside) || s != section || inside < 0f)
            {
                break;
            }
            d = i * step;
        }
        return Mathf.Clamp(d, 0.03f, 0.45f);
    }

    private void Saw(Cut c, float dt, Vector3 at, Vector3 onBar, Vector3 barWay, float half)
    {
        c.depth = CutOnContact ? c.through : Mathf.Min(c.depth + SawSpeed * dt, c.through);
        Through = c.through > 0f ? c.depth / c.through : 1f;
        Sawing = Who(c) + " " + c.section;
        saw.Bit();
        // The slot in body space: from just outside the skin to as deep as it's sawn.
        float outside = 0.01f * c.units;
        float deep = c.depth * c.units;
        Vector3 middle = c.entry + c.way * ((deep - outside) * 0.5f);
        Vector3 halfSize = new Vector3(BladeHalf * c.units, (deep + outside) * 0.5f, c.halfLength);
        c.middle = middle;
        c.half = halfSize;
        if (CutOnContact)
        {
            // straight through: no slot sawn first (its walls and its cut begun on every headset were all
            // thrown away the same frame)
            SendThrough(c);
            return;
        }
        GillaSaw.Bite(c.wounds, c.section, c.slot, c.normal, middle, c.way, halfSize, false);
        if (Time.time - c.sentAt >= SendEvery)
        {
            c.sentAt = Time.time;
            Send(c);
        }
        if (c.depth >= c.through - 1e-4f)
        {
            SendThrough(c);
        }
    }

    // Leaves the line of the saw's cut across the blade's plane (normal) within most (m) of axis.
    internal static Vector3 Across(Vector3 normal, Vector3 axis, float most)
    {
        Vector3 a = Vector3.ProjectOnPlane(axis, normal);
        return Vector3.ClampMagnitude(a, most);
    }

    // The blade's plane in the body's own space (through where it went in), as the build sends it.
    private static GillaRip.Along BodyPlane(Cut c)
    {
        Vector3 n = c.normal.sqrMagnitude > 1e-8f ? c.normal.normalized : Vector3.up;
        return GillaRip.Along.Across(n, Vector3.Dot(n, c.entry) + c.shift * c.units);
    }

    // The blade's plane in the world: its normal, and its offset (dot(normal, a point on it)).
    private static float Off(Cut c, out Vector3 n)
    {
        n = c.worldNormal.sqrMagnitude > 1e-8f ? c.worldNormal.normalized : Vector3.up;
        Vector3 on = c.wounds != null ? c.wounds.WorldPoint(c.bone, c.entry) : Vector3.zero;
        return Vector3.Dot(n, on) + c.shift;
    }

    // Everyone sees the bite (NetworkApe.RPC_SawBite / RPC_SawCorpse: their copies get the slot);
    // a dummy, with no saw of its own on the network, gets a wound where it went in.
    private void Send(Cut c)
    {
        float off = Off(c, out Vector3 n);
        if (c.ape != null)
        {
            if (Networked(c.ape))
            {
                // The bite's all in the body's space (its copies' GillaSaw.Bite), the blade's normal too.
                c.ape.RPC_SawBite((byte)c.section, (byte)c.slot, c.normal, Vector3.Dot(c.normal, c.entry), c.middle, c.way, c.half);
            }
            return;
        }
        if (c.dummy != null)
        {
            // The dummy's own saw RPC (offline, here): the slot on every copy, in its body's space.
            c.stabbed = true;
            c.dummy.SawBite(c.section, c.slot, BodyPlane(c), c.middle, c.way, c.half);
            return;
        }
        if (c.body != null)
        {
            NetworkApe me = NetworkApe.Local;
            if (Networked(me))
            {
                me.RPC_SawCorpse(c.body.Id, (byte)c.section, (byte)c.slot, n, off, c.middle, c.way, c.half, false);
            }
            else
            {
                // offline: what everyone's copy does with RPC_SawCorpse, here
                bool bleed = Time.time - bodyBledAt >= BodyBleedEvery;
                if (bleed) bodyBledAt = Time.time;
                GillaCorpse.SawBite(c.body.Id, c.section, c.slot, c.body.SawAlong(c.section, n, off, c.middle), c.middle, c.way, c.half, bleed);
            }
        }
    }

    private const float BodyBleedEvery = 0.3f;
    private float bodyBledAt = -10f;

    // Sawn through. An ape: the part comes off for everyone, cut along the blade (RPC_SawThrough; a
    // head, or the body itself, and they're dead); offline, here. A dummy: torn off, or killed. A body:
    // everyone's told; its slot stays (a body's parts come off in hands, GillaCorpse's tear).
    private void SendThrough(Cut c)
    {
        c.done = true;
        Throughs++;
        LastThroughSection = c.section;
        Counted(c.wounds, c.section);
        Spend();
        bool isPart = GillaSaw.PartOf(c.section, out ApePart part);
        if (isPart && c.wounds != null)
        {
            NotTooSmall(c, part);
        }
        // The blade cuts on contact, so it may only have touched the side of the body: any cut there kills
        // (the user: "any part of the head of body kills them"), so the body's cut in two along the blade's
        // way through its middle, as a saw gone right through would.
        if (!isPart && c.body == null && c.wounds != null)
        {
            Vector3 middle = c.dummy != null ? c.dummy.Middle : (c.ape != null && c.ape.head != null ? c.ape.head.position + c.ape.MiddleFromEyes : Vector3.zero);
            if (middle != Vector3.zero)
            {
                Vector3 wn = c.worldNormal.sqrMagnitude > 1e-8f ? c.worldNormal.normalized : Vector3.up;
                c.shift = Vector3.Dot(wn, middle - c.wounds.WorldPoint(c.bone, c.entry));
            }
        }
        float off = Off(c, out Vector3 n);
        Vector3 at = c.wounds != null ? c.wounds.WorldPoint(c.bone, c.middle) : Vector3.zero;
        at -= n * (Vector3.Dot(n, at) - off);   // on the plane (moved, when it was)
        if (c.ape != null)
        {
            if (Networked(c.ape))
            {
                c.ape.RPC_SawThrough((byte)c.section, n, off);
            }
            else if (isPart && c.ape.tearing != null)
            {
                GillaSaw.CutPart(c.ape.tearing, part, at, n, Fling(c));
            }
            if (!isPart || part == ApePart.Head)
            {
                killed[c.wounds] = Time.time;
            }
        }
        else if (c.dummy != null)
        {
            // Through: the part comes off cut along the blade (the head: it's dead); through its
            // middle it dies cut in two (GillaDummy.SawThrough, for everyone).
            c.dummy.SawThrough(c.section, BodyPlane(c));
            if (!isPart || part == ApePart.Head)
            {
                killed[c.wounds] = Time.time;
            }
        }
        else if (c.body != null)
        {
            NetworkApe me = NetworkApe.Local;
            if (Networked(me))
            {
                me.RPC_SawCorpse(c.body.Id, (byte)c.section, (byte)c.slot, n, off, c.middle, c.way, c.half, true);
            }
            else
            {
                // offline: sawn through here (a part off along the blade, or the body cut in two)
                GillaRip.Along along = c.body.SawAlong(c.section, n, off, c.middle);
                LastThrough = along;
                GillaCorpse.SawThrough(c.body.Id, c.section, along);
            }
            c.body.Stab(c.section, c.entry, 0.04f * c.units);
        }
        if (isPart && c.wounds != null && c.body == null)
        {
            c.wounds.EndKerf(c.slot);
        }
        Sawing = "";
        Through = 1f;
    }

    // The cut's plane moved (c.shift, along the blade's normal) so what comes off isn't a sliver: an arm keeps
    // at least LeastArmPiece of it past the cut (the fingertips touched: the hand comes off), a head's cut goes
    // within HeadOffMiddle of its middle.
    private static void NotTooSmall(Cut c, ApePart part)
    {
        if (!c.wounds.PartReach(c.section, out Vector3 root, out Vector3 far, out Vector3 middle, out float size))
        {
            return;
        }
        Vector3 n = c.worldNormal.sqrMagnitude > 1e-8f ? c.worldNormal.normalized : Vector3.up;
        Vector3 on = c.wounds.WorldPoint(c.bone, c.entry);
        if (part == ApePart.Head)
        {
            float d = Vector3.Dot(n, middle - on);
            float most = HeadOffMiddle * size;
            if (Mathf.Abs(d) > most)
            {
                c.shift = d - Mathf.Sign(d) * most;
            }
            return;
        }
        float side = Vector3.Dot(n, far - root) >= 0f ? 1f : -1f;   // the fingertips' side of the plane
        float past = Vector3.Dot(n, far - on);
        float least = LeastArmPiece * size;
        if (past * side < least)
        {
            c.shift = past - side * least;
        }
    }

    private Vector3 Fling(Cut c)
    {
        Vector3 away = c.wounds != null ? c.wounds.WorldWay(c.bone, c.normal) : Vector3.up;
        return away * 1.2f + Vector3.up * 0.8f;
    }

    private static bool Networked(NetworkApe a)
    {
        return a != null && a.Object != null && a.Object.IsValid && a.Runner != null && a.Runner.IsRunning;
    }

    private static string Who(Cut c)
    {
        if (c.ape != null)
        {
            return "ape";
        }
        if (c.dummy != null)
        {
            return "dummy";
        }
        return "body";
    }

    private void Spray(Cut c, Vector3 at, Vector3 outward, float dt)
    {
        sprayIn -= dt;
        if (sprayIn > 0f)
        {
            return;
        }
        sprayIn = 0.09f;
        Material blood = null;
        if (c.ape != null && c.ape.tearing != null)
        {
            blood = c.ape.tearing.bloodMaterial;
        }
        else if (c.dummy != null && c.dummy.tearing != null)
        {
            blood = c.dummy.tearing.bloodMaterial;
        }
        if (blood == null)
        {
            return;
        }
        Vector3 dir = (outward + UnityEngine.Random.insideUnitSphere * 0.5f + Vector3.up * 0.3f).normalized;
        Blood.Burst(at, dir, blood, 0.1f);
    }

    // Loose pieces it passes through: sliced in two along the blade (GillaSlice), one at a time (none while
    // it's spent). True when any piece is in the bar (held ones too: it isn't out of them).
    private bool Pieces(Vector3 back, Vector3 tip, Vector3 normal, float half, float dt)
    {
        bitsIn -= dt;
        touching.Clear();
        GillaSlice.Touching(back, tip, half + Touch, touching, true);
        bool any = touching.Count > 0;
        stillIn.RemoveWhere(p => p == null || !touching.Contains(p));
        foreach (GillaPieceId p in touching)
        {
            if (spent || p == null || p.Held || stillIn.Contains(p))
            {
                continue;
            }
            stillIn.Add(p);
            if (!GillaSlice.Ready(p))
            {
                continue;
            }
            Vector3 point = ClosestOn(p, back, tip);
            PieceKey key = p.key;
            if (GillaSlice.Slice(p, point, normal, out byte frame, out Vector3 localPoint, out Vector3 localNormal))
            {
                Slices++;
                NetworkApe me = NetworkApe.Local;
                if (key.kind != PieceKey.Here && Networked(me))
                {
                    me.RPC_SawSlice(key.kind, key.id, key.part, key.path, frame, localPoint, localNormal);
                }
                saw.Bit();
                if (bitsIn <= 0f && p.blood != null)
                {
                    bitsIn = 0.2f;
                    Blood.Burst(point, (Vector3.up + normal * 0.3f).normalized, p.blood, 0.08f);
                }
                // its halves are in the bar now: nothing more till it's out of them
                Spend();
                break;
            }
        }
        return any;
    }

    private static Vector3 ClosestOn(GillaPieceId p, Vector3 a, Vector3 b)
    {
        Bounds box = p.Bounds;
        Vector3 c = box.center;
        Vector3 ab = b - a;
        float t = ab.sqrMagnitude > 1e-8f ? Mathf.Clamp01(Vector3.Dot(c - a, ab) / ab.sqrMagnitude) : 0f;
        return a + ab * t;
    }

    private void Forget()
    {
        cuts.Clear();
        stillIn.Clear();
    }

    private void OnDisable()
    {
        Forget();
        Sawing = "";
    }

    // The nearest points of two segments (a0-a1 and b0-b1), and how far apart they are.
    private static float Closest(Vector3 a0, Vector3 a1, Vector3 b0, Vector3 b1, out Vector3 onA, out Vector3 onB)
    {
        Vector3 d1 = a1 - a0;
        Vector3 d2 = b1 - b0;
        Vector3 r = a0 - b0;
        float a = Vector3.Dot(d1, d1);
        float e = Vector3.Dot(d2, d2);
        float f = Vector3.Dot(d2, r);
        float s;
        float t;
        if (a <= 1e-9f && e <= 1e-9f)
        {
            onA = a0;
            onB = b0;
            return (a0 - b0).magnitude;
        }
        if (a <= 1e-9f)
        {
            s = 0f;
            t = Mathf.Clamp01(f / e);
        }
        else
        {
            float c = Vector3.Dot(d1, r);
            if (e <= 1e-9f)
            {
                t = 0f;
                s = Mathf.Clamp01(-c / a);
            }
            else
            {
                float b = Vector3.Dot(d1, d2);
                float denom = a * e - b * b;
                s = denom > 1e-9f ? Mathf.Clamp01((b * f - c * e) / denom) : 0f;
                t = (b * s + f) / e;
                if (t < 0f)
                {
                    t = 0f;
                    s = Mathf.Clamp01(-c / a);
                }
                else if (t > 1f)
                {
                    t = 1f;
                    s = Mathf.Clamp01((b - c) / a);
                }
            }
        }
        onA = a0 + d1 * s;
        onB = b0 + d2 * t;
        return (onA - onB).magnitude;
    }
}
