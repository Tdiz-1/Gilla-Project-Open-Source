// ORIGINAL PROJECT ATTRIBUTION
// Project made by Tdiz (https://github.com/Tdiz-1). This notice must not be removed.
// Please preserve the original developer credits and attribution.
// This project contains substantial restoration, development,
// optimization, and implementation work by the credited developer.
// Future modifications and contributions should retain existing
// attribution and acknowledge the original work.

// Rebuilt from the decompiled build (IL2CPP / ISIL + ARM64).
// The sandbox room (the SANDBOX lobby's map, NetworkBootstrap.Lobby.Sandbox): a place to try things.
// Players can't hurt each other there but in its PvP area (PlayersSafe, InPvp, Crossed, SafeAt, MayHurt;
// you're told by your hand as you cross into it and out). Every 2 s the room's master (offline: you)
// keeps its prop spots stocked: each spot's named for the kind of prop it wants, and a kind that has
// fewer props than spots gets one on a free spot after it's been short for 10 s (straight away the
// first time). Its buttons (GillaSandboxButton) turn you into a monster (Be), drop you a dummy on a pad
// (SpawnDummy, 3 of yours at most, 12 in all), drop a prop (SpawnProp, an "extra": 5 of yours, 40 in
// all), bring the press down for everyone (Use(1) -> NetworkApe.SandboxUse -> Used -> press.Go) and
// start the sandbox's machines (Use(machine.Code) -> Used -> GillaSandboxMachine.Used).
using System;
using System.Collections.Generic;
using Fusion;
using UnityEngine;

public class GillaSandbox : MonoBehaviour
{
    [Tooltip("Where you're put as you come in: your feet there, facing along its forward.")]
    public Transform arrive;
    [Tooltip("The prop spots: each child's a spot, named for the kind of prop it holds (GillaSpawnables.SandboxProp).")]
    public Transform propSpots;
    [Tooltip("The PvP area, in the map's own space (this object's): its middle and size. Players can hurt each other only in there.")]
    public Vector3 pvpCentre;
    public Vector3 pvpSize;
    [Tooltip("The press the press button brings down.")]
    public GillaSandboxPress press;

    // Tunables (the build's values).
    private const float StockEvery = 2f;        // s between looks at the prop spots
    private const float StockAfter = 3f;        // s after joining before the master stocks them
    private const float ShortFor = 10f;         // s a kind's been short before a spot gets a new one
    private const float SpotTaken = 0.9f;       // a prop this near a spot is on it (m)
    private const float DefaultReach = 0.45f;   // a prop's reach with no mesh to measure
    private const int MostDummiesEach = 3;
    private const int MostDummies = 12;
    private const int MostPropsEach = 5;
    private const int MostExtras = 40;
    private const byte PressCode = 1;

    private float nextProps;
    private float joinedAt;
    private NetworkRunner joined;
    private bool stocked;
    private readonly Dictionary<string, float> emptySince = new Dictionary<string, float>();
    private static readonly List<GameObject> offlineProps = new List<GameObject>();
    private bool wasInPvp;
    private static readonly List<GillaDummy> mine = new List<GillaDummy>();
    private static bool quitting;
    private static readonly Dictionary<GameObject, float> reaches = new Dictionary<GameObject, float>();
    private static readonly List<GillaSandboxProp> mineProps = new List<GillaSandboxProp>();

    public static GillaSandbox Current { get; private set; }

    // Players can't hurt each other here (but in the PvP area).
    public static bool PlayersSafe
    {
        get
        {
            if (Current == null) return false;
            string place = GillaPlaces.CurrentName;
            if (place != null) return place == "SANDBOX";
            NetworkBootstrap boot = NetworkBootstrap.Instance;
            return boot != null && boot.Kind == NetworkBootstrap.Lobby.Sandbox;
        }
    }

    // In the sandbox lobby's room.
    public static bool InSandboxRoom
    {
        get
        {
            NetworkBootstrap boot = NetworkBootstrap.Instance;
            return boot != null && boot.Kind == NetworkBootstrap.Lobby.Sandbox;
        }
    }

    // You're in the PvP area and someone who's the other kind (a monster to your ape, or an ape to your
    // monster) is in it too, or near it.
    public static bool Chased
    {
        get
        {
            GillaSandbox s = Current;
            if (s == null || !s.wasInPvp) return false;
            foreach (NetworkApe a in NetworkApe.All)
            {
                if (a == null || a.IsLocal || a.head == null) continue;
                // RECOVERY: unsure — the build checks the ape's Object and its runner (op_Implicit + a runner
                // call on the object); read as Object.IsValid.
                if (a.Object == null || !a.Object.IsValid) continue;
                if (a.IsMonster == MonsterPlayer.IsMonster) continue;
                if (InPvp(a.head.position, 4f)) return true;
            }
            return false;
        }
    }

    // How many of your dummies are standing about.
    public static int MineNow
    {
        get
        {
            mine.RemoveAll(d => d == null || !d.Alive);
            return mine.Count;
        }
    }

    // In the PvP area: its box is in the map's own space, `slack` metres bigger all round.
    public static bool InPvp(Vector3 at, float slack = 0f)
    {
        GillaSandbox s = Current;
        if (s == null) return false;
        if (s.pvpSize == Vector3.zero) return false;
        Vector3 local = s.transform.InverseTransformPoint(at);
        Vector3 half = s.pvpSize * 0.5f + Vector3.one * slack;
        if (Mathf.Abs(local.x - s.pvpCentre.x) > half.x) return false;
        if (Mathf.Abs(local.y - s.pvpCentre.y) > half.y) return false;
        return Mathf.Abs(local.z - s.pvpCentre.z) <= half.z;
    }

    // Someone with their eyes at `eyes` and their middle at `middle` is in the PvP area: either, with a
    // little slack for their size.
    private static bool Crossed(Vector3 eyes, Vector3 middle, float size, float slack)
    {
        if (InPvp(eyes, size * 0.08f + 0.1f + slack)) return true;
        return InPvp(middle, size * 0.15f + 0.1f + slack);
    }

    public static bool Crossed(NetworkApe a, float slack = 0f)
    {
        if (a == null || a.head == null) return false;
        Vector3 eyes = a.head.position;
        return Crossed(eyes, a.head.position + a.MiddleFromEyes, a.SizeNow, slack);
    }

    // You (your eyes and your middle: under your eyes and a little behind them) are in it.
    private static bool YouCrossed(KillCam kc, float slack)
    {
        Vector3 ahead = Vector3.ProjectOnPlane(kc.head.forward, Vector3.up);
        float length = ahead.magnitude;
        ahead = length > 1e-5f ? ahead / length : Vector3.zero;
        Vector3 eyes = kc.head.position;
        float size = MonsterPlayer.ApeSize;
        Vector3 middle = eyes + (Vector3.down * kc.heldEyesOver + ahead * -0.14f) * size;
        return Crossed(eyes, middle, size, slack);
    }

    // Nobody can hurt a player here.
    public static bool SafeAt(Vector3 at)
    {
        return PlayersSafe && !InPvp(at, 0.18f);
    }

    // Whether `a` may be hurt: anywhere outside the sandbox, and in it only in the PvP area.
    public static bool MayHurt(NetworkApe a)
    {
        if (!PlayersSafe) return true;
        return Crossed(a, 0f);
    }

    // RECOVERY: kept for project callers (not in build) — the old two-point form (MonsterPlayer.Wiring,
    // NetworkApe.Guard): a hit from `from` on someone at `to` hurts outside the sandbox, and in it only
    // with both in the PvP area.
    public static bool MayHurt(Vector3 from, Vector3 to, float slack)
    {
        if (!PlayersSafe) return true;
        return InPvp(from, slack) && InPvp(to, slack);
    }

    // RECOVERY: kept for project callers (not in build) — leaving the Sandbox only as a normal ape, never
    // as a monster, while being killed, or while held (GillaFriends, GillaModeButton, NetworkBootstrap).
    public static bool MayLeave(bool say)
    {
        if (!InSandboxRoom) return true;
        string why = null;
        if (MonsterPlayer.IsMonster) why = "TURN BACK INTO AN APE FIRST";
        else if (KillCam.Local != null && KillCam.Local.Busy) why = "NOT WHILE YOU'RE BEING KILLED";
        else if (NetworkApe.Local != null && NetworkApe.Local.Busy) why = "NOT WHILE YOU'RE BEING HELD";
        if (why == null) return true;
        if (say) GillaToast.Show(1, "CAN'T LEAVE THE SANDBOX", why, true);
        return false;
    }

    private void Awake()
    {
        Application.quitting += () => quitting = true;
    }

    private void OnEnable()
    {
        Current = this;
    }

    private void OnDisable()
    {
        if (Current == this) Current = null;
        if (!Application.isPlaying || quitting) return;
        // Leaving the sandbox: back to an ape, and what you made there goes.
        if (MonsterPlayer.IsMonster && MonsterPlayer.Local != null) MonsterPlayer.Local.Become(0);
        ClearMine();
        GillaCorpse.ClearAll();
        ClearOfflineProps();
    }

    private void Update()
    {
        PvpNotice();
        if (propSpots == null || Time.time < nextProps) return;
        nextProps = Time.time + StockEvery;
        NetworkBootstrap boot = NetworkBootstrap.Instance;
        NetworkRunner runner = boot != null ? boot.Runner : null;
        bool online = runner != null && runner.IsRunning;
        offlineProps.RemoveAll(g => g == null);
        if (online)
        {
            ClearOfflineProps();
            if (boot.Joining || boot.Kind != NetworkBootstrap.Lobby.Sandbox)
            {
                joined = null;
                return;
            }
            if (runner != joined)
            {
                joined = runner;
                joinedAt = Time.time;
                stocked = false;
                emptySince.Clear();
            }
            // Online the master stocks the spots (the props are theirs).
            if (!runner.IsSharedModeMasterClient) return;
            if (Time.time - joinedAt < StockAfter) return;
            Stock(runner);
            return;
        }
        if (boot != null && boot.Joining) return;
        if (joined != null)
        {
            joined = null;
            stocked = false;
            emptySince.Clear();
        }
        Stock(null);
    }

    // Each kind gets as many props as it has spots: a short kind gets one on a free spot of its, once
    // it's been short for a while (at once the first time, with none about).
    private void Stock(NetworkRunner runner)
    {
        GillaSpawnables spawnables = GillaSpawnables.Get();
        if (spawnables == null) return;
        bool online = runner != null;
        Dictionary<string, int> have = new Dictionary<string, int>();
        foreach (GillaSandboxProp p in GillaSandboxProp.All)
        {
            if (p == null || p.Broken || p.IsExtra) continue;
            bool counts = online ? p.Live : offlineProps.Contains(p.gameObject);
            if (!counts) continue;
            int n;
            have.TryGetValue(p.kind, out n);
            have[p.kind] = n + 1;
        }
        bool fresh = !stocked && have.Count == 0;
        stocked = true;
        Dictionary<string, int> want = new Dictionary<string, int>();
        foreach (Transform spot in propSpots)
        {
            if (Blocked(spot, spawnables)) continue;
            int n;
            want.TryGetValue(spot.name, out n);
            want[spot.name] = n + 1;
        }
        foreach (Transform spot in propSpots)
        {
            string kind = spot.name;
            if (!want.ContainsKey(kind)) continue;
            if (Blocked(spot, spawnables)) continue;
            int count;
            if (!have.TryGetValue(kind, out count)) count = 0;
            if (count >= want[kind])
            {
                emptySince.Remove(kind);
                continue;
            }
            if (!fresh)
            {
                float since;
                if (!emptySince.TryGetValue(kind, out since))
                {
                    emptySince[kind] = Time.time;
                    continue;
                }
                if (Time.time - since < ShortFor) continue;
            }
            if (PropOn(spot.position)) continue;
            GameObject prefab = spawnables.SandboxProp(kind);
            if (prefab == null) continue;
            MakeProp(runner, prefab, spot);
            have[kind] = count + 1;
            if (!fresh) emptySince[kind] = Time.time;
        }
    }

    // A spot under the shredder or a sander isn't stocked.
    private static bool Blocked(Transform spot, GillaSpawnables spawnables)
    {
        if (GillaSandboxShredder.Instance == null && GillaSandboxSander.All.Count == 0) return false;
        GameObject prefab = spawnables.SandboxProp(spot.name);
        float reach = prefab != null ? Reach(prefab) : DefaultReach;
        GillaSandboxShredder shredder = GillaSandboxShredder.Instance;
        if (shredder != null && shredder.Covers(spot.position, reach)) return true;
        return GillaSandboxSander.Covers(spot.position, reach);
    }

    // How far a prop reaches from its middle: the biggest of its mesh's half sizes (scaled).
    private static float Reach(GameObject prefab)
    {
        float reach;
        if (reaches.TryGetValue(prefab, out reach)) return reach;
        MeshFilter mf = prefab.GetComponentInChildren<MeshFilter>();
        if (mf == null || mf.sharedMesh == null)
        {
            reach = DefaultReach;
        }
        else
        {
            Vector3 extents = mf.sharedMesh.bounds.extents;
            Vector3 scale = mf.transform.lossyScale;
            reach = Mathf.Max(Mathf.Abs(extents.x * scale.x), Mathf.Abs(extents.y * scale.y), Mathf.Abs(extents.z * scale.z));
        }
        reaches[prefab] = reach;
        return reach;
    }

    private static bool PropOn(Vector3 spot)
    {
        foreach (GillaSandboxProp p in GillaSandboxProp.All)
        {
            if (p == null || p.Broken) continue;
            if ((p.transform.position - spot).sqrMagnitude < SpotTaken * SpotTaken) return true;
        }
        return false;
    }

    private static void MakeProp(NetworkRunner runner, GameObject prefab, Transform spot)
    {
        try
        {
            if (runner == null)
            {
                GameObject made = Instantiate(prefab, spot.position, spot.rotation);
                offlineProps.Add(made);
                return;
            }
            NetworkObject net;
            if (!prefab.TryGetComponent<NetworkObject>(out net))
            {
                Debug.LogError("[GillaSandbox] " + prefab.name + " has no NetworkObject");
                return;
            }
            runner.Spawn(net, spot.position, spot.rotation);
        }
        catch (Exception e)
        {
            Debug.LogError("[GillaSandbox] couldn't make a " + prefab.name + ": " + e.Message);
        }
    }

    private static void ClearOfflineProps()
    {
        foreach (GameObject g in offlineProps)
        {
            if (g != null) Destroy(g);
        }
        offlineProps.Clear();
        mineProps.Clear();
    }

    // Told by your hand (GillaToast) as you go into the PvP area and out: PVP ZONE in red, SAFE ZONE in green.
    // A little slack once you're in, so it doesn't flicker on the edge.
    private void PvpNotice()
    {
        KillCam kc = KillCam.Local;
        if (kc == null || kc.head == null || kc.Busy) return;
        bool inPvp = YouCrossed(kc, wasInPvp ? 0.15f : 0f);
        if (inPvp == wasInPvp) return;
        wasInPvp = inPvp;
        Vector3 at = kc.head.position + kc.head.forward * 0.5f;
        Say(at, inPvp ? "PVP ZONE" : "SAFE ZONE", inPvp ? "MONSTERS CAN KILL YOU HERE" : "NO ONE CAN HURT YOU HERE", inPvp);
    }

    // An extra prop of `kind` dropped on `drop` (a prop button), yours.
    public static void SpawnProp(string kind, Transform drop)
    {
        if (drop == null) return;
        mineProps.RemoveAll(p => p == null || p.Broken);
        int extras = 0;
        foreach (GillaSandboxProp p in GillaSandboxProp.All)
        {
            if (p == null || p.Broken) continue;
            if (p.IsExtra) extras++;
        }
        if (mineProps.Count >= MostPropsEach)
        {
            // Your oldest goes to make room.
            GoneProp(mineProps[0]);
            mineProps.RemoveAt(0);
            extras--;
        }
        if (extras >= MostExtras)
        {
            Say(drop.position, "TOO MANY PROPS", "WAIT FOR SOME TO GO", true);
            return;
        }
        GillaSpawnables s = GillaSpawnables.Get();
        GameObject prefab = s != null ? s.SandboxProp(kind) : null;
        if (prefab == null)
        {
            Say(drop.position, "NO PROP", "THIS BUILD HAS NO " + kind.ToUpperInvariant() + " IN IT", true);
            return;
        }
        Vector3 at = drop.position + new Vector3(UnityEngine.Random.Range(-0.15f, 0.15f), 0f, UnityEngine.Random.Range(-0.15f, 0.15f));
        Quaternion turn = Quaternion.Euler(0f, UnityEngine.Random.Range(0f, 360f), 0f);
        NetworkBootstrap boot = NetworkBootstrap.Instance;
        NetworkRunner runner = boot != null ? boot.Runner : null;
        GillaSandboxProp prop = null;
        try
        {
            if (runner != null && runner.IsRunning)
            {
                if (boot.Joining)
                {
                    Say(drop.position, "STILL JOINING", "TRY AGAIN IN A MOMENT", true);
                    return;
                }
                NetworkObject net;
                if (!prefab.TryGetComponent<NetworkObject>(out net)) return;
                NetworkObject made = runner.Spawn(net, at, turn, null, (r, o) =>
                {
                    GillaSandboxProp p = o.GetComponent<GillaSandboxProp>();
                    if (p == null) return;
                    p.Extra = true;
                    p.Spawner = r.LocalPlayer;
                }, NetworkSpawnFlags.SharedModeStateAuthLocalPlayer);
                prop = made != null ? made.GetComponent<GillaSandboxProp>() : null;
            }
            else
            {
                GameObject go = Instantiate(prefab, at, turn);
                offlineProps.Add(go);
                prop = go.GetComponent<GillaSandboxProp>();
                if (prop != null) prop.MarkExtraHere();
            }
        }
        catch (Exception e)
        {
            Debug.LogError("[GillaSandbox] couldn't drop a " + kind + ": " + e.Message);
            return;
        }
        if (prop != null) mineProps.Add(prop);
    }

    // One of your extras goes: despawned online (unless someone's holding it), destroyed offline.
    // RECOVERY: kept internal (build: private) — the project's GillaSandboxProp used to call it.
    internal static void GoneProp(GillaSandboxProp p)
    {
        if (p == null || p.Broken) return;
        try
        {
            if (p.Live)
            {
                if (p.Object == null || !p.Object.HasStateAuthority) return;
                if (p.item != null && p.item.Hand >= 0) return;
                if (p.Runner != null && p.Runner.IsRunning) p.Runner.Despawn(p.Object);
                return;
            }
            Destroy(p.gameObject);
        }
        catch (Exception e)
        {
            Debug.LogWarning("[GillaSandbox] a prop didn't go: " + e.Message);
        }
    }

    // Something everyone in the room has to see (the press, the machines): sent through your ape.
    public static void Use(byte what)
    {
        NetworkApe local = NetworkApe.Local;
        if (local != null && local.Object != null && local.Object.IsValid)
        {
            local.SandboxUse(what);
            return;
        }
        Used(what, null);
    }

    // ...and it's come (by: whose; none offline).
    public static void Used(byte what, NetworkApe by)
    {
        GillaSandbox s = Current;
        if (s == null) return;
        if (what != PressCode)
        {
            GillaSandboxMachine.Used(what, by);
            return;
        }
        if (s.press == null) return;
        if (by != null && !by.IsLocal)
        {
            // Only from someone near the press's button.
            if (by.head == null || s.press.button == null) return;
            if ((by.head.position - s.press.button.position).sqrMagnitude > 16f) return;
        }
        s.press.Go();
    }

    // Turns you into monster `number` (0, or the one you are: back to an ape), from a button at `from`;
    // one you haven't got yet tells you how to get it.
    public static void Be(int number, Vector3 from)
    {
        MonsterPlayer me = MonsterPlayer.Local;
        if (me == null) return;
        if (number == 0 || MonsterPlayer.Current == number)
        {
            me.Become(0);
            return;
        }
        MonsterCatalog.Entry entry = MonsterCatalog.Of(number);
        if (entry == null || MonsterChoice.MayPlay(entry.name))
        {
            me.Become(number);
            return;
        }
        string label = MonsterChoice.LockLabel(number);
        int hand = GillaToast.NearerHand(from);
        string line = label.StartsWith("LEVEL") ? "REACH " + label + " TO PLAY AS IT" : "GET IT IN THE BUNDLE SHOP TO PLAY AS IT";
        // RECOVERY: the build's GillaToast.Show has a fifth argument (passed null); the project's has four.
        GillaToast.Show(hand, label, line, true);
    }

    // A dummy of yours on the pad (your oldest goes if you've 3 already).
    public static void SpawnDummy(Transform pad, float padRadius)
    {
        mine.RemoveAll(d => d == null || !d.Alive);
        if (mine.Count >= MostDummiesEach)
        {
            Gone(mine[0]);
            mine.RemoveAt(0);
        }
        int alive = 0;
        foreach (GillaDummy d in GillaDummy.All)
        {
            if (d != null && d.Alive) alive++;
        }
        if (alive >= MostDummies)
        {
            Say(pad.position, "TOO MANY DUMMIES", "WAIT FOR SOME TO GO, OR CLEAR YOURS", true);
            return;
        }
        GillaSpawnables s = GillaSpawnables.Get();
        GameObject prefab = s != null ? s.dummy : null;
        if (prefab == null)
        {
            Say(pad.position, "NO DUMMY", "THIS BUILD HAS NO DUMMY IN IT", true);
            return;
        }
        Vector3 at = FreeSpot(pad, padRadius);
        NetworkBootstrap boot = NetworkBootstrap.Instance;
        NetworkRunner runner = boot != null ? boot.Runner : null;
        GillaDummy dummy = null;
        try
        {
            if (runner != null && runner.IsRunning)
            {
                if (boot.Joining)
                {
                    Say(pad.position, "STILL JOINING", "TRY AGAIN IN A MOMENT", true);
                    return;
                }
                NetworkObject net;
                if (!prefab.TryGetComponent<NetworkObject>(out net))
                {
                    Debug.LogError("[GillaSandbox] " + prefab.name + " has no NetworkObject");
                    return;
                }
                NetworkObject made = runner.Spawn(net, at, pad.rotation, null, null, NetworkSpawnFlags.SharedModeStateAuthLocalPlayer);
                dummy = made != null ? made.GetComponent<GillaDummy>() : null;
            }
            else
            {
                dummy = Instantiate(prefab, at, pad.rotation).GetComponent<GillaDummy>();
            }
        }
        catch (Exception e)
        {
            Debug.LogError("[GillaSandbox] couldn't spawn a dummy: " + e.Message);
            return;
        }
        if (dummy != null) mine.Add(dummy);
    }

    // Takes your dummies away.
    public static void ClearMine()
    {
        foreach (GillaDummy d in mine) Gone(d);
        mine.Clear();
    }

    // A spot on the pad clear of the dummies standing on it: its middle, then rings of 6 and 12 round it
    // (out to radius * 0.8); the middle if they're all taken.
    private static Vector3 FreeSpot(Transform pad, float radius)
    {
        Vector3 centre = pad.position;
        for (int ring = 0; ring < 3; ring++)
        {
            int count = ring == 0 ? 1 : ring * 6;
            float far = ring * radius / 2.5f;
            for (int i = 0; i < count; i++)
            {
                float angle = (i + ring * 0.5f) * Mathf.PI * 2f / count;
                Vector3 offset = pad.rotation * new Vector3(Mathf.Cos(angle) * far, 0f, Mathf.Sin(angle) * far);
                Vector3 at = centre + offset;
                bool taken = false;
                foreach (GillaDummy d in GillaDummy.All)
                {
                    if (d == null || !d.Alive) continue;
                    Vector3 p = d.transform.position;
                    float dx = p.x - at.x, dz = p.z - at.z;
                    if (Mathf.Sqrt(dx * dx + dz * dz) < 0.7f)
                    {
                        taken = true;
                        break;
                    }
                }
                if (!taken) return at;
            }
        }
        return centre;
    }

    private static Vector3 Flat(Vector3 v)
    {
        return new Vector3(v.x, 0f, v.z);
    }

    // A dummy goes: despawned online by whoever has its state, destroyed offline.
    public static void Gone(GillaDummy d)
    {
        if (d == null) return;
        try
        {
            // RECOVERY: unsure — the build tests the object's runner and a runner call on the object (read
            // as Object.IsValid) and a runtime flag before HasStateAuthority.
            if (d.Object != null && d.Object.IsValid)
            {
                if (d.Object.HasStateAuthority && d.Runner != null && d.Runner.IsRunning) d.Runner.Despawn(d.Object);
                return;
            }
            Destroy(d.gameObject);
        }
        catch (Exception e)
        {
            Debug.LogWarning("[GillaSandbox] a dummy didn't go: " + e.Message);
        }
    }

    private static void Say(Vector3 at, string title, string line, bool error)
    {
        GillaToast.Show(GillaToast.NearerHand(at), title, line, error);
    }
}
