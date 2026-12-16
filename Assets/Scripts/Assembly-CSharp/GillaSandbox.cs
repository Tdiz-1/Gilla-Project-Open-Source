// ORIGINAL PROJECT ATTRIBUTION
// Please preserve the original developer credits and attribution.
// This project contains substantial restoration, development,
// optimization, and implementation work by the credited developer.
// Future modifications and contributions should retain existing
// attribution and acknowledge the original work.

// Reconstructed for the restored project from the shipped build's metadata (no method bodies survived).
// The sandbox room (the SANDBOX lobby's map, NetworkBootstrap.Lobby.Sandbox): a place to try things.
// Players can't hurt each other there but in its PvP area (PlayersSafe, InPvp, SafeAt, MayHurt; you're
// told as you walk in and out of it). Its prop spots are stocked with props (GillaSandboxProp, one of
// the kind each spot's named for) by the room's master once it's joined, and a spot that's stayed
// empty a while gets a new one. Its buttons (GillaSandboxButton) turn you into a monster (Be), drop
// you a dummy on a pad (SpawnDummy, at most a few each: ClearMine takes yours away), drop a prop
// (SpawnProp: an "extra", gone when its spawner leaves) and bring the press down for everyone (Use ->
// NetworkApe.SandboxUse -> Used). Offline it does the same, locally.
// The shipped build had no MonoScript for it in its scenes: the room came with content this project
// doesn't have (no sandbox map, no prop prefabs: GillaSpawnables.sandboxProps is empty), so there's
// no sandbox here and Current stays null; everything below is safe without it.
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

    private const float StockAfter = 2f;        // s after joining before the master stocks the spots
    private const float RestockEvery = 3f;
    private const float EmptyFor = 20f;         // a spot empty this long gets a new prop
    private const float SpotReach = 0.75f;      // a prop this near a spot is on it (m)
    private const int MostDummies = 4;          // yours at once
    private const int MostProps = 6;            // your extras at once

    private float nextProps;
    private float joinedAt;
    private NetworkRunner joined;
    private bool stocked;
    private readonly Dictionary<Transform, float> emptySince = new Dictionary<Transform, float>();
    private static readonly List<GameObject> offlineProps = new List<GameObject>();
    private bool wasInPvp;
    private static readonly List<GillaDummy> mine = new List<GillaDummy>();
    private static bool quitting;
    private static readonly List<GillaSandboxProp> mineProps = new List<GillaSandboxProp>();

    public static GillaSandbox Current { get; private set; }

    // Players can't hurt each other here (but in the PvP area).
    public static bool PlayersSafe
    {
        get { return Current != null && InSandboxRoom; }
    }

    // In the PvP area (the far half of the warehouse, where the props and the press are). Its box is in the
    // map's own space: it was being compared with world positions, and the map stands 140 m from the
    // world's middle, so there was no PvP area at all.
    public static bool InPvp(Vector3 at, float slack)
    {
        GillaSandbox s = Current;
        if (s == null) return false;
        Vector3 half = s.pvpSize * 0.5f + Vector3.one * Mathf.Max(0f, slack);
        Vector3 d = s.transform.InverseTransformPoint(at) - s.pvpCentre;
        return Mathf.Abs(d.x) <= half.x && Mathf.Abs(d.y) <= half.y && Mathf.Abs(d.z) <= half.z;
    }

    // Nobody can hurt a player here.
    public static bool SafeAt(Vector3 at)
    {
        return PlayersSafe && !InPvp(at, 0f);
    }

    // Whether a hit from `from` on someone at `to` may hurt them: anywhere outside the sandbox, and in
    // it only with both in the PvP area.
    public static bool MayHurt(Vector3 from, Vector3 to, float slack)
    {
        if (!PlayersSafe) return true;
        return InPvp(from, slack) && InPvp(to, slack);
    }

    // Leaving the Sandbox: only as a normal ape, never as a monster, while being killed, or while held. Every way
    // out asks (its lobby buttons, a code typed at the computer, a friend's room); say: tell the player why not.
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

    // In the sandbox lobby's room.
    public static bool InSandboxRoom
    {
        get
        {
            NetworkBootstrap boot = NetworkBootstrap.Instance;
            return boot != null && boot.Kind == NetworkBootstrap.Lobby.Sandbox;
        }
    }

    private void Awake()
    {
        Application.quitting -= Quitting;
        Application.quitting += Quitting;
    }

    private static void Quitting()
    {
        quitting = true;
    }

    private void OnEnable()
    {
        Current = this;
    }

    private void OnDisable()
    {
        if (Current == this) Current = null;
        if (quitting) return;
        ClearOfflineProps();
        ClearMine();
    }

    private void Update()
    {
        PvpNotice();
        NetworkBootstrap boot = NetworkBootstrap.Instance;
        NetworkRunner runner = boot != null ? boot.Runner : null;
        bool online = runner != null && runner.IsRunning;
        if (online != (joined != null) || (online && runner != joined))
        {
            joined = online ? runner : null;
            joinedAt = Time.time;
            stocked = false;
            emptySince.Clear();
            if (online) ClearOfflineProps();
        }
        offlineProps.RemoveAll(g => g == null);
        if (online && (boot.Joining || !InSandboxRoom)) return;
        // Online the master stocks the spots (the props are theirs); offline you do, locally.
        bool stocks = !online || GillaNetGuard.IsMaster(runner, runner.LocalPlayer);
        if (!stocks) return;
        if (!stocked)
        {
            if (Time.time - joinedAt < StockAfter) return;
            stocked = true;
            Stock(online ? runner : null);
            nextProps = Time.time + RestockEvery;
            return;
        }
        if (Time.time < nextProps) return;
        nextProps = Time.time + RestockEvery;
        if (propSpots == null) return;
        for (int i = 0; i < propSpots.childCount; i++)
        {
            Transform spot = propSpots.GetChild(i);
            if (PropOn(spot.position))
            {
                emptySince.Remove(spot);
                continue;
            }
            float since;
            if (!emptySince.TryGetValue(spot, out since))
            {
                emptySince[spot] = Time.time;
                continue;
            }
            if (Time.time - since < EmptyFor) continue;
            emptySince.Remove(spot);
            MakeProp(online ? runner : null, PrefabFor(spot), spot);
        }
    }

    // A prop on every spot that hasn't one.
    private void Stock(NetworkRunner runner)
    {
        if (propSpots == null) return;
        for (int i = 0; i < propSpots.childCount; i++)
        {
            Transform spot = propSpots.GetChild(i);
            if (PropOn(spot.position)) continue;
            MakeProp(runner, PrefabFor(spot), spot);
        }
    }

    private static GameObject PrefabFor(Transform spot)
    {
        GillaSpawnables s = GillaSpawnables.Get();
        return s != null ? s.SandboxProp(spot.name) : null;
    }

    private static bool PropOn(Vector3 spot)
    {
        foreach (GillaSandboxProp p in GillaSandboxProp.All)
        {
            if (p == null || p.Broken) continue;
            if ((p.Middle - spot).sqrMagnitude <= SpotReach * SpotReach) return true;
        }
        return false;
    }

    private static void MakeProp(NetworkRunner runner, GameObject prefab, Transform spot)
    {
        if (prefab == null || spot == null) return;
        if (runner != null)
        {
            NetworkObject net;
            if (!prefab.TryGetComponent<NetworkObject>(out net))
            {
                Debug.LogWarning("[GillaSandbox] " + prefab.name + " has no NetworkObject");
                return;
            }
            runner.Spawn(net, spot.position, spot.rotation);
            return;
        }
        GameObject made = Instantiate(prefab, spot.position, spot.rotation);
        made.name = prefab.name;
        offlineProps.Add(made);
    }

    private static void ClearOfflineProps()
    {
        foreach (GameObject g in offlineProps)
        {
            if (g != null) Destroy(g);
        }
        offlineProps.Clear();
    }

    // Told as you go into and out of the PvP area.
    // Told by your hand (GillaToast, as the shipped game did) as you go in and out of the PvP area, and when
    // you turn into a monster or back while you're in it: PVP ZONE in red, SAFE ZONE in green.
    private bool wasMonster;

    private void PvpNotice()
    {
        Camera cam = Camera.main;
        if (cam == null || !PlayersSafe)
        {
            wasInPvp = false;
            return;
        }
        Vector3 head = cam.transform.position;
        bool inPvp = InPvp(head, 0f);
        bool monster = MonsterPlayer.IsMonster;
        if (inPvp == wasInPvp && (monster == wasMonster || !inPvp))
        {
            wasMonster = monster;
            return;
        }
        wasInPvp = inPvp;
        wasMonster = monster;
        if (inPvp) Say(head, "PVP ZONE", monster ? "YOU CAN KILL APES HERE" : "MONSTERS CAN KILL YOU HERE", true);
        else Say(head, "SAFE ZONE", monster ? "YOU CAN'T KILL APES HERE" : "NO ONE CAN HURT YOU HERE", false);
    }

    // The PvP area's edge drawn on the floor: a red line round it, so you can see where it starts.
    private GameObject border;

    private void Start()
    {
        MakeBorder();
    }

    private void MakeBorder()
    {
        if (border != null || pvpSize.x <= 0f || pvpSize.z <= 0f)
        {
            return;
        }
        Shader glow = Shader.Find("Gilla/GlowUnlit");
        if (glow == null) glow = Shader.Find("Universal Render Pipeline/Unlit");
        if (glow == null) return;
        const float Inset = 0.25f;   // in from the walls, so it shows
        const float Width = 0.14f;
        const float Lift = 0.025f;
        float x0 = pvpCentre.x - pvpSize.x * 0.5f + Inset, x1 = pvpCentre.x + pvpSize.x * 0.5f - Inset;
        float z0 = pvpCentre.z - pvpSize.z * 0.5f + Inset, z1 = pvpCentre.z + pvpSize.z * 0.5f - Inset;
        List<Vector3> v = new List<Vector3>();
        List<int> t = new List<int>();
        void Strip(Vector3 a, Vector3 b)
        {
            Vector3 side = Vector3.Cross(Vector3.up, (b - a).normalized) * (Width * 0.5f);
            int i = v.Count;
            v.Add(a - side); v.Add(a + side); v.Add(b + side); v.Add(b - side);
            t.Add(i); t.Add(i + 1); t.Add(i + 2);
            t.Add(i); t.Add(i + 2); t.Add(i + 3);
        }
        Strip(new Vector3(x0, Lift, z0), new Vector3(x1, Lift, z0));   // the edge across the warehouse: where it starts
        Strip(new Vector3(x1, Lift, z0), new Vector3(x1, Lift, z1));
        Strip(new Vector3(x1, Lift, z1), new Vector3(x0, Lift, z1));
        Strip(new Vector3(x0, Lift, z1), new Vector3(x0, Lift, z0));
        Mesh mesh = new Mesh();
        mesh.name = "SandboxPvpBorder";
        mesh.SetVertices(v);
        mesh.SetTriangles(t, 0);
        mesh.RecalculateNormals();
        mesh.RecalculateBounds();
        border = new GameObject("PvpBorder");
        border.transform.SetParent(transform, false);
        border.AddComponent<MeshFilter>().sharedMesh = mesh;
        MeshRenderer r = border.AddComponent<MeshRenderer>();
        Material m = new Material(glow);
        m.name = "SandboxPvpBorder";
        Color red = new Color(1f, 0.16f, 0.12f, 1f);
        if (m.HasProperty("_BaseColor")) m.SetColor("_BaseColor", red);
        if (m.HasProperty("_Glow")) m.SetFloat("_Glow", 2f);
        r.sharedMaterial = m;
        r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        r.receiveShadows = false;
    }

    // An extra prop of `kind` dropped on `drop` (a prop button), yours.
    public static void SpawnProp(string kind, Transform drop)
    {
        if (drop == null) return;
        GillaSpawnables s = GillaSpawnables.Get();
        GameObject prefab = s != null ? s.SandboxProp(kind) : null;
        if (prefab == null)
        {
            Say(drop.position, "NO " + (string.IsNullOrEmpty(kind) ? "PROP" : kind.ToUpperInvariant()), "THERE'S NONE OF THOSE IN THIS BUILD", true);
            return;
        }
        mineProps.RemoveAll(p => p == null || p.Broken);
        if (mineProps.Count >= MostProps)
        {
            GillaSandboxProp oldest = mineProps[0];
            mineProps.RemoveAt(0);
            if (oldest != null) oldest.Crushed();
        }
        Vector3 at = drop.position + Vector3.up * 0.3f;
        Quaternion turn = Quaternion.Euler(0f, UnityEngine.Random.Range(0f, 360f), 0f);
        NetworkBootstrap boot = NetworkBootstrap.Instance;
        NetworkRunner runner = boot != null ? boot.Runner : null;
        if (runner != null && runner.IsRunning)
        {
            if (boot.Joining)
            {
                Say(drop.position, "STILL JOINING", "TRY AGAIN IN A MOMENT", true);
                return;
            }
            NetworkObject net;
            if (!prefab.TryGetComponent<NetworkObject>(out net)) return;
            NetworkObject made = runner.Spawn(net, at, turn, runner.LocalPlayer, (r, o) =>
            {
                GillaSandboxProp p = o.GetComponent<GillaSandboxProp>();
                if (p == null) return;
                p.Extra = true;
                p.Spawner = r.LocalPlayer;
            });
            GillaSandboxProp prop = made != null ? made.GetComponent<GillaSandboxProp>() : null;
            if (prop != null) mineProps.Add(prop);
            return;
        }
        GameObject go = Instantiate(prefab, at, turn);
        go.name = prefab.name;
        offlineProps.Add(go);
        GillaSandboxProp here = go.GetComponent<GillaSandboxProp>();
        if (here != null)
        {
            here.MarkExtraHere();
            mineProps.Add(here);
        }
    }

    internal static void GoneProp(GillaSandboxProp p)
    {
        mineProps.Remove(p);
    }

    // Something everyone in the room has to see (GillaSandboxButton.Does: the press): sent through your ape.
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
        if (by != null && by != NetworkApe.Local && by.head != null && s.press != null)
        {
            // Only from someone in the room's sandbox, near the press's button.
            if ((by.head.position - s.press.transform.position).sqrMagnitude > 15f * 15f) return;
        }
        switch ((GillaSandboxButton.Does)what)
        {
            case GillaSandboxButton.Does.Press:
                if (s.press != null) s.press.Go();
                break;
            case GillaSandboxButton.Does.ClearProps:
                // Each clears the extras that are theirs.
                foreach (GillaSandboxProp p in GillaSandboxProp.All.ToArray())
                {
                    if (p != null && p.IsExtra && p.Mine) p.Crushed();
                }
                break;
        }
    }

    // Turns you into monster `number` (0: back to an ape), from a button at `from`.
    public static void Be(int number, Vector3 from)
    {
        MonsterPlayer me = MonsterPlayer.Local;
        if (me == null) return;
        if (number != 0 && MonsterCatalog.Of(number) == null)
        {
            Say(from, "NO SUCH MONSTER", "IT ISN'T IN THIS BUILD", true);
            return;
        }
        if (MonsterPlayer.Current == number) number = 0;
        me.Become(number);
    }

    // A dummy of yours on the pad.
    public static void SpawnDummy(Transform pad, float padRadius)
    {
        if (pad == null) return;
        mine.RemoveAll(d => d == null || !d.Alive);
        if (mine.Count >= MostDummies)
        {
            Say(pad.position, "TOO MANY DUMMIES", "CLEAR YOURS FIRST (" + MostDummies + " AT MOST)", true);
            return;
        }
        GillaSpawnables s = GillaSpawnables.Get();
        GameObject prefab = s != null ? s.dummy : null;
        if (prefab == null)
        {
            Say(pad.position, "NO DUMMY", "THERE'S NONE IN THIS BUILD", true);
            return;
        }
        Vector3 at = FreeSpot(pad, padRadius);
        Vector3 facing = Flat(-pad.forward);
        if (facing.sqrMagnitude < 1e-6f) facing = Vector3.forward;
        Quaternion turn = Quaternion.LookRotation(facing.normalized, Vector3.up);
        NetworkBootstrap boot = NetworkBootstrap.Instance;
        NetworkRunner runner = boot != null ? boot.Runner : null;
        GillaDummy dummy = null;
        if (runner != null && runner.IsRunning)
        {
            if (boot.Joining) return;
            NetworkObject net;
            if (!prefab.TryGetComponent<NetworkObject>(out net)) return;
            NetworkObject made = runner.Spawn(net, at, turn, runner.LocalPlayer);
            if (made != null) dummy = made.GetComponent<GillaDummy>();
        }
        else
        {
            GameObject go = Instantiate(prefab, at, turn);
            go.name = prefab.name;
            dummy = go.GetComponent<GillaDummy>();
        }
        if (dummy != null) mine.Add(dummy);
    }

    // Takes your dummies away.
    public static void ClearMine()
    {
        foreach (GillaDummy d in mine)
        {
            if (d == null) continue;
            Gone(d);
        }
        mine.Clear();
    }

    // How many of yours are standing about.
    public static int MineNow
    {
        get
        {
            int n = 0;
            foreach (GillaDummy d in mine)
            {
                if (d != null && d.Alive) n++;
            }
            return n;
        }
    }

    // A spot on the pad clear of the dummies already on it.
    private static Vector3 FreeSpot(Transform pad, float radius)
    {
        Vector3 centre = pad.position;
        Vector3 best = centre;
        float bestClear = -1f;
        for (int tries = 0; tries < 12; tries++)
        {
            Vector2 r = UnityEngine.Random.insideUnitCircle * Mathf.Max(0f, radius);
            Vector3 p = centre + new Vector3(r.x, 0f, r.y);
            float clear = float.MaxValue;
            foreach (GillaDummy d in GillaDummy.All)
            {
                if (d == null || !d.Alive) continue;
                clear = Mathf.Min(clear, Flat(d.transform.position - p).magnitude);
            }
            if (clear > 0.9f) return GillaTeleport.FloorUnder(p + Vector3.up, 3f);
            if (clear > bestClear)
            {
                bestClear = clear;
                best = p;
            }
        }
        return GillaTeleport.FloorUnder(best + Vector3.up, 3f);
    }

    private static Vector3 Flat(Vector3 v)
    {
        return new Vector3(v.x, 0f, v.z);
    }

    private static void Gone(GillaDummy d)
    {
        if (d == null) return;
        if (d.Object != null && d.Object.IsValid && d.Runner != null && d.Runner.IsRunning)
        {
            if (d.Object.HasStateAuthority) d.Runner.Despawn(d.Object);
            return;
        }
        Destroy(d.gameObject);
    }

    private static void Say(Vector3 at, string title, string line, bool error)
    {
        GillaToast.Show(GillaToast.NearerHand(at), title, line, error);
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ForgetSandbox()
    {
        Current = null;
        quitting = false;
        mine.Clear();
        mineProps.Clear();
        offlineProps.Clear();
    }
}
