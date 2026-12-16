// ORIGINAL PROJECT ATTRIBUTION
// Please preserve the original developer credits and attribution.
// This project contains substantial restoration, development,
// optimization, and implementation work by the credited developer.
// Future modifications and contributions should retain existing
// attribution and acknowledge the original work.

// GillaGoreBudget: how much gore there may be at once, and for how long (the user, 2026-12: "a gore budget").
//  * Loose pieces (TornPiece: torn-off parts, sawn and sliced halves, chunks): at most MostPieces lying about,
//    the oldest going first; none lies about longer than PieceLife (TornPiece.Update). One in someone's hand
//    stays till it's let go of.
//  * Shards (GillaShatter's bits: TornPieces with a GillaShard): at most MostShards, ShardLife each.
//  * Bodies (GillaCorpse): at most MostBodies (a body and its halves count as one), the oldest that nobody's
//    holding, cutting or feeding to a recycler going first (GillaCorpse.Budget). In a game's round, twice that.
//  * Physics: only the NewestFast pieces keep continuous collisions (fast and thin, they'd go through the
//    floor without); the rest are discrete, with a few solver steps (PieceSolver), so a pile of gore costs
//    little. Kinematic ones (held, being broken) are left discrete.
// It looks everything over a few times a second (Look, from GillaGoreBudgetPump), never every frame.
using System.Collections.Generic;
using UnityEngine;

public static class GillaGoreBudget
{
    public const float PieceLife = 18f;   // s a loose piece lies about at most
    public const float ShardLife = 15f;   // s a shard does
    public const int NewestFast = 6;      // the newest pieces with continuous collisions
    public const int PieceSolver = 6;     // a loose piece's solver iterations
    public const int PieceVelocitySolver = 1;
    public const int BodySolver = 10;     // a body's (a ragdoll: its joints need a few more; was 20)
    public const int BodyVelocitySolver = 3;
    private const float LookEvery = 0.25f;

    private static bool Quest
    {
        get { return Application.platform == RuntimePlatform.Android; }
    }

    public static int MostPieces
    {
        get { return Quest ? 20 : 24; }
    }

    public static int MostShards
    {
        get { return 48; }
    }

    public static int MostBodies
    {
        get { return Quest ? 4 : 6; }
    }

    // How many it's put away (for tests and signs).
    public static int PiecesCulled { get; private set; }
    public static int BodiesCulled { get; private set; }

    private static readonly List<TornPiece> pieces = new List<TornPiece>();
    private static readonly List<TornPiece> shards = new List<TornPiece>();
    private static readonly Dictionary<TornPiece, Rigidbody[]> bodiesOf = new Dictionary<TornPiece, Rigidbody[]>();
    private static readonly Dictionary<TornPiece, bool> isShard = new Dictionary<TornPiece, bool>();
    private static readonly List<TornPiece> gone = new List<TornPiece>();
    private static float lookAt;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void Forget()
    {
        pieces.Clear();
        shards.Clear();
        bodiesOf.Clear();
        isShard.Clear();
        gone.Clear();
        lookAt = 0f;
        PiecesCulled = 0;
        BodiesCulled = 0;
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void Begin()
    {
        GillaGoreBudgetPump.Ensure();
    }

    // The longest a piece may lie about (TornPiece.Update caps its life at this).
    public static float LifeOf(TornPiece p)
    {
        return IsShard(p) ? ShardLife : PieceLife;
    }

    // A piece is out (TornPiece.OnEnable): looked over soon.
    internal static void Came(TornPiece p)
    {
        GillaGoreBudgetPump.Ensure();
        if (Time.time >= lookAt)
        {
            return;
        }
        // a burst of pieces (a body broken up): looked over at once, not a quarter second on
        lookAt = Mathf.Min(lookAt, Time.time + 0.05f);
    }

    private static bool IsShard(TornPiece p)
    {
        if (p == null)
        {
            return false;
        }
        bool shard;
        if (!isShard.TryGetValue(p, out shard))
        {
            shard = p.GetComponent<GillaShard>() != null;
            isShard[p] = shard;
        }
        return shard;
    }

    private static Rigidbody[] BodiesOf(TornPiece p)
    {
        Rigidbody[] rbs;
        if (!bodiesOf.TryGetValue(p, out rbs) || rbs == null || rbs.Length == 0 || rbs[0] == null)
        {
            rbs = p.GetComponentsInChildren<Rigidbody>(true);
            bodiesOf[p] = rbs;
        }
        return rbs;
    }

    // Everything looked over: too many pieces, shards and bodies put away (the oldest first), the newest
    // pieces' physics fast, the rest cheap.
    internal static void Look()
    {
        float now = Time.time;
        if (now < lookAt)
        {
            return;
        }
        lookAt = now + LookEvery;
        pieces.Clear();
        shards.Clear();
        List<TornPiece> all = TornPiece.All;
        for (int i = 0; i < all.Count; i++)
        {
            TornPiece p = all[i];
            if (p == null || !p.isActiveAndEnabled)
            {
                continue;
            }
            (IsShard(p) ? shards : pieces).Add(p);
        }
        // oldest first
        pieces.Sort(byAge);
        shards.Sort(byAge);
        Cull(pieces, MostPieces);
        Cull(shards, MostShards);
        // the newest few fast (continuous), the rest discrete and cheap
        int fast = 0;
        for (int i = pieces.Count - 1; i >= 0; i--)
        {
            TornPiece p = pieces[i];
            if (p == null)
            {
                continue;
            }
            Quicken(p, fast < NewestFast);
            fast++;
        }
        for (int i = 0; i < shards.Count; i++)
        {
            if (shards[i] != null)
            {
                Quicken(shards[i], false);
            }
        }
        // forget what's gone (the dictionaries only ever hold what's about)
        if (bodiesOf.Count > all.Count + 32)
        {
            gone.Clear();
            foreach (KeyValuePair<TornPiece, Rigidbody[]> kv in bodiesOf)
            {
                if (kv.Key == null) gone.Add(kv.Key);
            }
            for (int i = 0; i < gone.Count; i++)
            {
                bodiesOf.Remove(gone[i]);
                isShard.Remove(gone[i]);
            }
            gone.Clear();
        }
        if (isShard.Count > all.Count + 64)
        {
            isShard.Clear();
        }
        int most = MostBodies;
        GillaModeRound round = GillaModeRound.Current;
        if (round != null && round.Live)
        {
            most *= 2;   // a game's bodies matter to it: more of them stay
        }
        if (GillaCorpse.Budget(most))
        {
            BodiesCulled++;
        }
        GillaCorpse.FreeFurs();
    }

    private static readonly System.Comparison<TornPiece> byAge = ByAge;   // made once (no delegate a look)

    private static int ByAge(TornPiece a, TornPiece b)
    {
        return a.cameAt.CompareTo(b.cameAt);
    }

    // The oldest put away till there are no more than most (not one in someone's hand, or held still
    // while it's being broken up).
    private static void Cull(List<TornPiece> list, int most)
    {
        int over = list.Count - most;
        for (int i = 0; i < list.Count && over > 0; i++)
        {
            TornPiece p = list[i];
            if (p == null || p.HeldNow || Still(p))
            {
                continue;
            }
            list[i] = null;
            Object.Destroy(p.gameObject);
            PiecesCulled++;
            over--;
        }
    }

    private static bool Still(TornPiece p)
    {
        Rigidbody[] rbs = BodiesOf(p);
        return rbs.Length > 0 && rbs[0] != null && rbs[0].isKinematic;
    }

    private static void Quicken(TornPiece p, bool fast)
    {
        Rigidbody[] rbs = BodiesOf(p);
        for (int i = 0; i < rbs.Length; i++)
        {
            Rigidbody rb = rbs[i];
            if (rb == null)
            {
                continue;
            }
            CollisionDetectionMode want = fast && !rb.isKinematic ? CollisionDetectionMode.ContinuousDynamic : CollisionDetectionMode.Discrete;
            if (rb.collisionDetectionMode != want)
            {
                rb.collisionDetectionMode = want;
            }
            if (rb.solverIterations != PieceSolver)
            {
                rb.solverIterations = PieceSolver;
                rb.solverVelocityIterations = PieceVelocitySolver;
            }
        }
    }

    // A ragdoll's (a body's, a half's) physics: sane solver steps; continuous only where it's cheap
    // (speculative: fine for a body that's mostly lying still).
    public static void BodyPhysics(Rigidbody rb)
    {
        if (rb == null)
        {
            return;
        }
        rb.solverIterations = BodySolver;
        rb.solverVelocityIterations = BodyVelocitySolver;
        rb.collisionDetectionMode = rb.isKinematic ? CollisionDetectionMode.Discrete : CollisionDetectionMode.ContinuousSpeculative;
    }
}

// The one per game that looks the gore budget over.
public class GillaGoreBudgetPump : MonoBehaviour
{
    private static GillaGoreBudgetPump instance;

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
        GameObject go = new GameObject("GillaGoreBudget");
        go.hideFlags = HideFlags.HideInHierarchy;
        DontDestroyOnLoad(go);
        instance = go.AddComponent<GillaGoreBudgetPump>();
    }

    private void Update()
    {
        try
        {
            GillaGoreBudget.Look();
        }
        catch (System.Exception e)
        {
            Debug.LogException(e);
        }
    }
}
