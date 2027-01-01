// ORIGINAL PROJECT ATTRIBUTION
// Project made by Tdiz (https://github.com/Tdiz-1). This notice must not be removed.
// Please preserve the original developer credits and attribution.
// This project contains substantial restoration, development,
// optimization, and implementation work by the credited developer.
// Future modifications and contributions should retain existing
// attribution and acknowledge the original work.

// Rebuilt from the decompiled shipped build (Cpp2IL ISIL + ARM64 disassembly of CrushHammer).
// Crush's fist (a CrushHammer on Monster_Crush's Model): its head is the "grab" bone under his hand. While
// it's the Crush you play (MonsterAvatar.firstPerson when it started), a hard enough swing crushes the first
// body it lands on (another player, a dummy, a corpse), once per body every 0.8 s:
//   - a player: NetworkApe.RPC_Crushed (section, point in the body's rest pose, the way it pushes in)
//   - a dummy: GillaDummy.Crush
//   - a corpse: NetworkApe.RPC_CrushCorpse when networked, else GillaCorpse.Crush
// The crush itself (dent, wound, blood, crunch) is done by whoever gets it; Crunch is the shared sound.
using System.Collections.Generic;
using UnityEngine;

public class CrushHammer : MonoBehaviour
{
    [Tooltip("Its head: what lands (found as the \"grab\" bone at Start).")]
    public Transform head;
    // The Crush you play (set at Start from MonsterAvatar.firstPerson): only yours crushes.
    [System.NonSerialized]
    public bool mine;

    // ---- tunables (the build's constants) ----
    private const float SwingWindow = 0.12f;   // s the fastest speed of a swing is held for
    private const float SwingSpeed = 2.2f;     // m/s its head has to be going to land
    private const float ReachPerScale = 0.075f; // reach (m) per unit of the hand's scale
    private const float Again = 0.8f;          // s before the same body's crushed again
    private const int MostMarks = 64;          // remembered bodies before the old ones are let go

    private Vector3 last;
    private Vector3 swung;
    private bool haveLast;
    private float swungFor;
    private readonly Dictionary<Object, float> crushedAt = new Dictionary<Object, float>();
    private static GillaGoreAssets gore;

    public int Crushes { get; private set; }
    public string LastCrushed { get; private set; } = "";

    public Vector3 HeadAt
    {
        get { return (head != null ? head : transform).position; }
    }

    // The fastest its head's gone this swing (m/s).
    public Vector3 Swing
    {
        get { return swung; }
    }

    public bool Watching
    {
        get { return mine && head != null; }
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics()
    {
        gore = null;
    }

    private void Start()
    {
        foreach (Transform t in GetComponentsInChildren<Transform>(true))
        {
            if (t.name == "grab")
            {
                head = t;
                break;
            }
        }
        MonsterAvatar avatar = GetComponentInParent<MonsterAvatar>();
        mine = avatar != null && avatar.firstPerson;
    }

    private void OnEnable()
    {
        haveLast = false;
        swungFor = 0f;
        swung = Vector3.zero;
    }

    private void LateUpdate()
    {
        if (!mine || head == null)
        {
            return;
        }
        float dt = Time.deltaTime;
        if (dt <= 0f)
        {
            return;
        }
        Vector3 at = head.position;
        Vector3 now = haveLast ? (at - last) / dt : Vector3.zero;
        last = at;
        haveLast = true;
        swungFor += dt;
        // The swing's speed is the fastest in the last 0.12 s (a new peak, or a fresh window).
        if (swungFor > SwingWindow || !(now.sqrMagnitude < swung.sqrMagnitude))
        {
            swung = now;
            swungFor = 0f;
        }
        if (swung.magnitude < SwingSpeed)
        {
            return;
        }
        float reach = Mathf.Abs(transform.lossyScale.x) * ReachPerScale;
        Strike(at, reach, swung);
    }

    // Lands at `at` going `swing`: crushes the first body it hits (players, then dummies, then corpses).
    public bool Strike(Vector3 at, float reach, Vector3 swing)
    {
        GoreSection section;
        Vector3 point;
        foreach (NetworkApe a in NetworkApe.All)
        {
            if (a == null || a == NetworkApe.Local || a.IsMonster)
            {
                continue;
            }
            if (a.tearing == null || !a.tearing.gameObject.activeInHierarchy)
            {
                continue;
            }
            if (Recently(a) || !MayHurt(a))
            {
                continue;
            }
            GillaWounds w = GillaWounds.On(a.tearing);
            if (w == null || !w.Hit(at, reach, swing, out section, out point))
            {
                continue;
            }
            Mark(a, a.name);
            Vector3 way = WayOn(w, section, point, swing);
            a.RPC_Crushed((byte)section, point, way);
            return true;
        }
        foreach (GillaDummy d in GillaDummy.All)
        {
            if (d == null || !d.Alive)
            {
                continue;
            }
            if (d.tearing == null || !d.tearing.gameObject.activeInHierarchy)
            {
                continue;
            }
            if (Recently(d))
            {
                continue;
            }
            GillaWounds w = GillaWounds.On(d.tearing);
            if (w == null || !w.Hit(at, reach, swing, out section, out point))
            {
                continue;
            }
            Mark(d, d.name);
            Vector3 way = WayOn(w, section, point, swing);
            d.Crush(section, point, way);
            return true;
        }
        NetworkApe me = NetworkApe.Local;
        foreach (GillaCorpse c in GillaCorpse.All)
        {
            if (c == null || !c.gameObject.activeInHierarchy)
            {
                continue;
            }
            if (Recently(c))
            {
                continue;
            }
            GillaWounds w = c.Punchable;
            if (w == null || !w.Hit(at, reach, swing, out section, out point))
            {
                continue;
            }
            Mark(c, c.name);
            Vector3 way = WayOn(w, section, point, swing);
            if (me != null && me.Object != null && me.Object.IsValid)
            {
                me.RPC_CrushCorpse(c.Id, (byte)section, point, way);
            }
            else
            {
                GillaCorpse.Crush(c.Id, section, point, way);
            }
            return true;
        }
        return false;
    }

    private bool Recently(Object who)
    {
        float when;
        return crushedAt.TryGetValue(who, out when) && Time.time - when < Again;
    }

    private void Mark(Object who, string name)
    {
        crushedAt[who] = Time.time;
        LastCrushed = name;
        Crushes++;
        if (crushedAt.Count > MostMarks)
        {
            List<Object> old = new List<Object>();
            foreach (KeyValuePair<Object, float> kv in crushedAt)
            {
                if (kv.Key == null || !(Time.time - kv.Value < Again))
                {
                    old.Add(kv.Key);
                }
            }
            foreach (Object o in old)
            {
                crushedAt.Remove(o);
            }
        }
    }

    // The bone a section's crushed on, by name (as the build: the legs fall to "upperarm_R").
    public static string BoneOf(GoreSection s)
    {
        switch (s)
        {
            case GoreSection.Head: return "head";
            case GoreSection.Torso: return "spine";
            case GoreSection.ArmL: return "upperarm_L";
        }
        return "upperarm_R";
    }

    // The way a swing pushes in at `point` (the body's rest pose), laid in that same space: the swing's
    // direction carried through the bone that point is on.
    public static Vector3 WayOn(GillaWounds w, GoreSection section, Vector3 point, Vector3 swing)
    {
        Vector3 local;
        Transform b = w.BoneAt(section, point, out local);
        string bone = b != null ? b.name : BoneOf(section);
        Vector3 world = w.World(bone, point);
        Vector3 along = w.OnBody(bone, world + swing.normalized * 0.1f) - w.OnBody(bone, world);
        return along.sqrMagnitude > 1e-12f ? along.normalized : Vector3.forward;
    }

    // The crunch of one landing.
    public static void Crunch(Vector3 at)
    {
        if (gore == null)
        {
            gore = GillaContent.Load<GillaGoreAssets>("GillaGore");
        }
        if (gore == null)
        {
            return;
        }
        Sfx.Play(gore.punchSounds, at, 1f, 0.55f, 0.68f);
        Sfx.Play(gore.ripSounds, at, 0.85f, 0.72f, 0.86f);
    }

    // RECOVERY: kept for project callers (not in build). The build's MonsterPlayer has no such check, so a
    // fist never stops MonsterPlayer's own punch with that hand.
    public static bool SmashesWith(MonsterAvatar avatar, bool right)
    {
        return false;
    }

    // RECOVERY: kept for project callers (not in build; GillaMonsterKillTest): a monster's fist (every
    // CrushHammer in the build sits on a monster's Model).
    public bool Smashes
    {
        get { return GetComponentInParent<MonsterAvatar>() != null; }
    }

    // RECOVERY: stand-in for the build's GillaSandbox.MayHurt(NetworkApe), which the project lacks:
    // players are hurt anywhere but the sandbox's safe part (its PvP area is fair game).
    private static bool MayHurt(NetworkApe a)
    {
        return !GillaSandbox.PlayersSafe || GillaSandbox.InPvp(a.transform.position, 0f);
    }
}
