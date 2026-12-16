// ORIGINAL PROJECT ATTRIBUTION
// Please preserve the original developer credits and attribution.
// This project contains substantial restoration, development,
// optimization, and implementation work by the credited developer.
// Future modifications and contributions should retain existing
// attribution and acknowledge the original work.

// Reconstructed for the restored project from the shipped build's metadata (no method bodies survived).
// A crushing hammer's head: while yours is in your hand, a hard enough swing that lands on a body
// (another player's, a dummy's) crushes where it lands, once a moment per body, with a crunch. Crushes
// and LastCrushed count what it's done (for whoever's Watching it: a test or a sign).
// As the shipped build, the body's mesh is crushed there (GillaWounds.Crush: point in the body's rest
// pose, way the way it pushed in, the same space), sent as NetworkApe.RPC_Crushed (another player),
// GillaDummy.Crush (a dummy, its own RPC) and NetworkApe.RPC_CrushCorpse / GillaCorpse.Crush (a body;
// offline, here). The newer build's Crush (Monster_Crush's Model) has one: played, his right fist is the
// hammer's head (its "grab", else hand_R), yours when it's the body you wear (MonsterAvatar.firstPerson).
// The gore overhaul (the user, 2026-12): what it lands on is hit where it was touched (the body's part there,
// never the player's middle), once a swing (a swing's own list, not only a timer); bodies' halves and bodies
// being cut are knocked (the fist breaks them into chunks); loose pieces are broken smaller by the fist and
// knocked by a hammer; each landing throws grit and bits as well as blood (Blood.Impact).
// The user, 2026-12-15 ("crush it should gore explode instantly"): the fist's the only thing that hits with that
// hand (SmashesWith: MonsterPlayer's own punch with it landed first, a knock-down, so other players saw a ragdoll
// before the burst), and a body it breaks bursts into its parts at once, broken into chunks as they fly
// (GillaChunks.BreakBody).
using System.Collections.Generic;
using GorillaLocomotion;
using UnityEngine;
using UnityEngine.XR;

public class CrushHammer : MonoBehaviour
{
    [Tooltip("Its head: what lands (its middle).")]
    public Transform head;
    // Yours (in your hand, or put on yours by whoever made it): only yours crushes.
    [System.NonSerialized]
    public bool mine;

    private const float Reach = 0.09f;        // how near its head a body has to be (m, at size 1)
    private const float SwingSpeed = 3f;      // m/s its head has to be going
    private const float SwungFor = 0.04f;     // ...for this long
    private const float Again = 0.6f;         // s before the same body's crushed again
    private const int MostPerSwing = 6;       // things one swing lands on, at most

    private Vector3 last;
    private Vector3 swung;
    private bool haveLast;
    private float swungFor;
    private readonly Dictionary<Object, float> crushedAt = new Dictionary<Object, float>();
    // What this swing's landed on already (each once a swing), and how many: cleared when the swing ends.
    private readonly HashSet<Object> thisSwing = new HashSet<Object>();
    private readonly List<Object> oldMarks = new List<Object>();
    private GillaItem item;
    private MonsterAvatar worn;
    private static GillaGoreAssets gore;

    public int Crushes { get; private set; }
    public string LastCrushed { get; private set; } = "";

    public Vector3 HeadAt
    {
        get { return (head != null ? head : transform).position; }
    }

    // How its head is going (m/s).
    public Vector3 Swing
    {
        get { return swung; }
    }

    // Counting: it's yours and out.
    public bool Watching
    {
        get { return mine && isActiveAndEnabled; }
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics()
    {
        gore = null;
        fists.Clear();
    }

    // The monsters' fists about (Crush's right hand: a CrushHammer on a monster's body, no item).
    private static readonly List<CrushHammer> fists = new List<CrushHammer>();

    // Whether that monster's hand is a fist that smashes (Crush's right, the one you play): MonsterPlayer
    // doesn't punch with it as well. A punch with it landed first (its swing's threshold is lower): a knock-down,
    // the player limp (a ragdoll on every other headset) before they burst, or, a third punch, a plain body that
    // was never broken.
    public static bool SmashesWith(MonsterAvatar avatar, bool right)
    {
        if (avatar == null || !right)
        {
            return false;
        }
        for (int i = 0; i < fists.Count; i++)
        {
            CrushHammer f = fists[i];
            if (f != null && f.worn == avatar && f.Smashes)
            {
                return true;
            }
        }
        return false;
    }

    private void OnDisable()
    {
        fists.Remove(this);
    }

    private void Start()
    {
        item = GetComponentInParent<GillaItem>();
        worn = item == null ? GetComponentInParent<MonsterAvatar>() : null;
        if (worn != null && isActiveAndEnabled && !fists.Contains(this))
        {
            fists.Add(this);
        }
        if (head == null && item == null)
        {
            // a monster's: its right fist (Crush), found by its bones
            Transform hand = null;
            foreach (Transform t in GetComponentsInChildren<Transform>(true))
            {
                if (t.name == "grab" && t.parent != null && t.parent.name == "hand_R") head = t;
                else if (t.name == "hand_R") hand = t;
            }
            if (head == null) head = hand;
        }
        if (gore == null)
        {
            gore = Resources.Load<GillaGoreAssets>("GillaGore");
        }
    }

    private void OnEnable()
    {
        haveLast = false;
        swungFor = 0f;
        swung = Vector3.zero;
        // (a monster's fist: known from Start on, and again each time it's back)
        if (worn != null && !fists.Contains(this))
        {
            fists.Add(this);
        }
    }

    private void LateUpdate()
    {
        if (item != null)
        {
            mine = item.Hand >= 0 && item.Hand < 2 && item.Mine;
        }
        else if (worn != null)
        {
            // the Crush you play (not another player's, not the map's)
            mine = worn.firstPerson && MonsterPlayer.IsMonster;
        }
        Vector3 at = HeadAt;
        float dt = Time.deltaTime;
        if (!haveLast || dt <= 0f)
        {
            haveLast = true;
            last = at;
            return;
        }
        Vector3 now = (at - last) / dt;
        swung = Vector3.Lerp(swung, now, 1f - Mathf.Exp(-dt * 30f));
        last = at;
        if (!mine) return;
        if (swung.magnitude >= SwingSpeed)
        {
            swungFor += dt;
        }
        else
        {
            swungFor = 0f;
            thisSwing.Clear();   // the swing's over: the next one may land on them again
        }
        if (swungFor < SwungFor) return;
        // a monster's fist is bigger than a hammer's head: as big as its hand is
        float reach = item == null && head != null ? Mathf.Max(Reach, 0.12f * Mathf.Abs(head.lossyScale.x)) : Reach * Mathf.Max(MonsterPlayer.ApeSize, 0.01f);
        if (Strike(at, reach, swung))
        {
            InputDevice device = InputDevices.GetDeviceAtXRNode(item == null || item.Hand != 0 ? XRNode.RightHand : XRNode.LeftHand);
            device.SendHapticImpulse(0, 0.8f, 0.1f);
        }
    }

    // Lands at `at` going `swing`: true if it crushed something.
    // What's struck, looked over from copies of the lists: a dummy broken into chunks dies at once and takes
    // itself out of GillaDummy.All while it's being gone through.
    private static readonly List<NetworkApe> apesNow = new List<NetworkApe>();
    private static readonly List<GillaDummy> dummiesNow = new List<GillaDummy>();

    public bool Strike(Vector3 at, float reach, Vector3 swing)
    {
        bool any = false;
        apesNow.Clear();
        apesNow.AddRange(NetworkApe.All);
        dummiesNow.Clear();
        dummiesNow.AddRange(GillaDummy.All);
        foreach (NetworkApe a in apesNow)
        {
            if (thisSwing.Count >= MostPerSwing) break;
            if (a == null || a == NetworkApe.Local || a.head == null || a.tearing == null) continue;
            if (a.IsMonster) continue;
            if ((a.head.position - at).sqrMagnitude > 9f) continue;
            if (Recently(a)) continue;
            if (!MonsterPlayer.SandboxLets(a)) continue;   // a safe place (the sandbox outside its PvP area)
            GoreSection s;
            Vector3 p;
            GillaWounds w = GillaWounds.On(a.tearing);
            if (w == null || !w.Hit(at, reach, swing, out s, out p)) continue;
            if (a.Object == null || !a.Object.IsValid) continue;
            // where it landed on them: the part it touched (their body breaks there, not at their middle)
            Vector3 hitAt = w.WorldOn(s, p);
            if (Smashes)
            {
                a.RPC_Smashed(hitAt, Fling(swing));
                Mark(a, a.PlayerName + " broken into chunks");
                Landed(hitAt, swing, 1.2f);
                any = true;
                continue;
            }
            a.RPC_Crushed((byte)s, p, BodyWay(w, s, p, swing));
            Mark(a, a.PlayerName + " " + BoneOf(s));
            Landed(hitAt, swing, 0.6f);
            any = true;
        }
        foreach (GillaDummy d in dummiesNow)
        {
            if (thisSwing.Count >= MostPerSwing) break;
            if (d == null || !d.Alive || d.tearing == null) continue;
            if ((d.Middle - at).sqrMagnitude > 9f) continue;
            if (Recently(d)) continue;
            GoreSection s;
            Vector3 p;
            GillaWounds w = GillaWounds.On(d.tearing);
            if (w == null || !w.Hit(at, reach, swing, out s, out p)) continue;
            Vector3 hitAt = w.WorldOn(s, p);
            GillaMonsterKills.Struck(d);   // a monster's (Crush's fist): theirs if it dies (the sandbox's board)
            if (Smashes)
            {
                d.Chunked(hitAt, Fling(swing));
                Mark(d, "dummy broken into chunks");
                Landed(hitAt, swing, 1.2f);
                any = true;
                continue;
            }
            d.Crush(s, p, BodyWay(w, s, p, swing));
            Mark(d, "dummy " + BoneOf(s));
            Landed(hitAt, swing, 0.6f);
            any = true;
        }
        NetworkApe me = NetworkApe.Local;
        bool net = me != null && me.Object != null && me.Object.IsValid && me.Runner != null && me.Runner.IsRunning;
        for (int i = GillaCorpse.All.Count - 1; i >= 0; i--)
        {
            if (thisSwing.Count >= MostPerSwing) break;
            GillaCorpse c = i < GillaCorpse.All.Count ? GillaCorpse.All[i] : null;
            if (c == null || !c.gameObject.activeInHierarchy) continue;
            if ((c.transform.position - at).sqrMagnitude > 9f) continue;
            if (Recently(c)) continue;
            GillaWounds w = c.Punchable;
            GoreSection s;
            Vector3 p;
            Vector3 hitAt;
            if (w == null || !w.Hit(at, reach, swing, out s, out p))
            {
                // a body that can't be wounded as one (a half, one being cut): where it touches it
                if (w != null || !c.Touches(at, reach, out hitAt)) continue;
                if (Smashes)
                {
                    byte seed0 = (byte)GillaRip.PickSeed();
                    if (net) me.RPC_ChunkCorpse(c.Id, hitAt, Fling(swing), seed0);
                    else GillaChunks.BreakBody(c, hitAt, Fling(swing), seed0);
                    Mark(c, "half a body broken into chunks");
                }
                else
                {
                    c.Knock(hitAt, Fling(swing) * 0.5f);
                    Mark(c, "half a body knocked");
                }
                Landed(hitAt, swing, Smashes ? 1.2f : 0.6f);
                any = true;
                continue;
            }
            hitAt = w.WorldOn(s, p);
            if (Smashes)
            {
                // Crush's fist on a body: broken into chunks there (where it touched it)
                byte seed = (byte)GillaRip.PickSeed();
                if (net) me.RPC_ChunkCorpse(c.Id, hitAt, Fling(swing), seed);
                else GillaChunks.BreakBody(c, hitAt, Fling(swing), seed);
                Mark(c, "body broken into chunks");
                Landed(hitAt, swing, 1.2f);
                any = true;
                continue;
            }
            Vector3 way = BodyWay(w, s, p, swing);
            if (net)
            {
                me.RPC_CrushCorpse(c.Id, (byte)s, p, way);
            }
            else
            {
                GillaCorpse.Crush(c.Id, s, p, way);
            }
            Mark(c, "body " + BoneOf(s));
            Landed(hitAt, swing, 0.6f);
            any = true;
        }
        any |= Chunks(at, reach, swing);
        return any;
    }

    // Crush's fist on loose pieces (chunks, cut-off parts): each it lands on broken smaller where it landed,
    // till they're as small as they go (GillaSlice.LeastToCut), then knocked. A hammer knocks them.
    private readonly List<GillaPieceId> hitPieces = new List<GillaPieceId>();

    private bool Chunks(Vector3 at, float reach, Vector3 swing)
    {
        hitPieces.Clear();
        GillaSlice.Touching(at, at + Vector3.up * 0.01f, reach * 1.5f, hitPieces, true);
        bool any = false;
        NetworkApe me = NetworkApe.Local;
        bool net = me != null && me.Object != null && me.Object.IsValid && me.Runner != null && me.Runner.IsRunning;
        foreach (GillaPieceId piece in hitPieces)
        {
            if (thisSwing.Count >= MostPerSwing) break;
            if (piece == null || Recently(piece)) continue;
            // where it touched it: its box's nearest point to the fist
            Vector3 hitAt = piece.Bounds.ClosestPoint(at);
            Vector3 push = Fling(swing);
            if (!Smashes)
            {
                if (piece.Held) continue;
                GillaChunks.Knock(piece, hitAt, push * 0.5f);
                Mark(piece, "piece knocked");
                Landed(hitAt, swing, 0.3f);
                any = true;
                continue;
            }
            byte seed = (byte)GillaRip.PickSeed();
            PieceKey key = piece.key;
            if (net && key.kind != PieceKey.Here)
            {
                // everyone breaks theirs alike (knocked instead when it's as small as they go)
                me.RPC_ChunkPiece(key.kind, key.id, key.part, key.path, hitAt, push, seed);
            }
            else if (!GillaChunks.BreakPiece(piece, hitAt, push, seed))
            {
                GillaChunks.Knock(piece, hitAt, push);
            }
            Mark(piece, "chunk broken smaller");
            Landed(hitAt, swing, 0.5f);
            any = true;
        }
        return any;
    }

    // One landing's crunch and spray of grit and bits, where it landed (thrown back out the way it came).
    private static void Landed(Vector3 at, Vector3 swing, float size)
    {
        Crunch(at);
        Vector3 back = swing.sqrMagnitude > 1e-6f ? -swing.normalized : Vector3.up;
        Blood.Impact(at, (back + Vector3.up * 0.6f).normalized, size);
    }

    // Crush's own fist (a monster's, not a hammer in a hand): one hit blows a player or a dummy apart, as
    // dynamite does. A hammer only dents where it lands.
    public bool Smashes
    {
        get { return item == null && worn != null; }
    }

    // How the pieces fly: the way the fist was going, and up.
    private static Vector3 Fling(Vector3 swing)
    {
        Vector3 way = swing.sqrMagnitude > 1e-4f ? swing.normalized : Vector3.forward;
        return (way + Vector3.up * 0.55f).normalized * Mathf.Clamp(swing.magnitude * 1.6f, 6f, 12f);
    }

    // The way it crushes (WayOn) laid in the body's rest pose, as point is.
    private static Vector3 BodyWay(GillaWounds w, GoreSection section, Vector3 point, Vector3 swing)
    {
        Vector3 world = w.WorldOn(section, point);
        Vector3 way = WayOn(w, section, world, swing);
        string bone = w.SawBone(section, world);
        Vector3 body = w.BodyWay(bone, way);
        return body.sqrMagnitude > 1e-8f ? body : Vector3.down;
    }

    private bool Recently(Object who)
    {
        float when;
        return who != null && (thisSwing.Contains(who) || (crushedAt.TryGetValue(who, out when) && Time.time - when < Again));
    }

    private void Mark(Object who, string name)
    {
        crushedAt[who] = Time.time;
        thisSwing.Add(who);
        Crushes++;
        LastCrushed = name;
        if (crushedAt.Count > 64)
        {
            oldMarks.Clear();
            foreach (KeyValuePair<Object, float> kv in crushedAt)
            {
                if (kv.Key == null || Time.time - kv.Value > Again) oldMarks.Add(kv.Key);
            }
            foreach (Object o in oldMarks) crushedAt.Remove(o);
            oldMarks.Clear();
        }
    }

    // The bone a section's crushed on, by name.
    public static string BoneOf(GoreSection s)
    {
        switch (s)
        {
            case GoreSection.Head: return "head";
            case GoreSection.Torso: return "spine";
            case GoreSection.ArmL: return "upperarm_L";
            case GoreSection.ArmR: return "upperarm_R";
            case GoreSection.LegL: return "thigh_L";
            case GoreSection.LegR: return "thigh_R";
        }
        return "spine";
    }

    // Which way it crushes on a body there (point in the world): along the swing, into the body (off
    // its surface).
    private static Vector3 WayOn(GillaWounds w, GoreSection section, Vector3 point, Vector3 swing)
    {
        Vector3 way = swing.sqrMagnitude > 1e-6f ? swing.normalized : Vector3.down;
        if (w == null) return way;
        Vector3 local;
        Transform bone = w.BoneAt(section, w.BodyPoint(w.SawBone(section, point), point), out local);
        if (bone == null) return way;
        Vector3 inward = bone.position - point;
        if (inward.sqrMagnitude < 1e-8f) return way;
        inward.Normalize();
        // Never out of the body: at least a little of the way in.
        if (Vector3.Dot(way, inward) < 0.2f)
        {
            way = (way + inward).normalized;
        }
        return way;
    }

    // The crunch of one landing.
    public static void Crunch(Vector3 at)
    {
        if (gore == null)
        {
            gore = Resources.Load<GillaGoreAssets>("GillaGore");
        }
        if (gore == null) return;
        Sfx.Play(gore.punchSounds, at, 1f, 0.55f, 0.7f);
        Sfx.Play(gore.punchSounds, at, 0.8f, 0.8f, 0.95f);
    }
}
