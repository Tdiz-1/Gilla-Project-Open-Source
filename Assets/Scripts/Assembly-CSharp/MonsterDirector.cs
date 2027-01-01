// ORIGINAL PROJECT ATTRIBUTION
// Project made by Tdiz (https://github.com/Tdiz-1). This notice must not be removed.
// Please preserve the original developer credits and attribution.
// This project contains substantial restoration, development,
// optimization, and implementation work by the credited developer.
// Future modifications and contributions should retain existing
// attribution and acknowledge the original work.

// Reconstructed from the IL2CPP build (decompiled, not the original source).
// The map's monsters: one on each spot. In a room the master client spawns them on the network,
// takes out the lost ones (fallen under the map, out of the base, dead and never taken out) and the
// extras (more of a kind than the map has spots for); the others spawn the missing ones themselves
// only if the master hasn't for a long while (Fallback). Offline they're plain local copies.
using System;
using System.Collections.Generic;
using Fusion;
using UnityEngine;

public class MonsterDirector : MonoBehaviour
{
    [Serializable]
    public class Spawn
    {
        public GameObject prefab;
        public Vector3 position;
        public float yaw;
    }

    public MonsterDirector.Spawn[] spawns = new MonsterDirector.Spawn[0];
    [Tooltip("One killed (by dynamite: MonsterBrain.Blasted) is back on its spot this long after (s).")]
    public float backAfter = 120f;
    public static float LostAfter = 4f;
    public static float DeadTooLong = 30f;
    public static float FallbackAfter = 150f;
    public static float FallbackStagger = 10f;
    private static readonly Dictionary<string, float> deadTill = new Dictionary<string, float>();
    private readonly List<GameObject> local = new List<GameObject>();
    private readonly List<float> localBack = new List<float>();
    private readonly Dictionary<string, int> inRoom = new Dictionary<string, int>();
    private readonly Dictionary<MonsterNet, float> lostSince = new Dictionary<MonsterNet, float>();
    private readonly Dictionary<MonsterNet, float> deadSince = new Dictionary<MonsterNet, float>();
    private readonly HashSet<string> takenOut = new HashSet<string>();
    private readonly Dictionary<int, float> missingSince = new Dictionary<int, float>();
    private float offlineFor;
    private float nextCheck;
    private float joinedAt;
    private float fallbackQuietTill;
    private NetworkRunner joinedRunner;
    private bool toldNoMaster;
    private bool lookedForArea;
    private bool haveArea;
    private bool toldCrowded;
    private Bounds baseArea;
    private readonly Dictionary<string, int> extraLooks = new Dictionary<string, int>();
    private readonly Dictionary<string, int> alive = new Dictionary<string, int>();
    private readonly Dictionary<string, MonsterNet> extra = new Dictionary<string, MonsterNet>();
    private readonly List<string> settled = new List<string>();

    private void Update()
    {
        NetworkBootstrap boot = NetworkBootstrap.Instance;
        NetworkRunner runner = boot != null ? boot.Runner : null;
        if (runner != null && runner.IsRunning)
        {
            offlineFor = 0f;
            ClearLocal();
            if (boot.Joining)
            {
                return;
            }
            if (Time.unscaledTime < nextCheck)
            {
                return;
            }
            nextCheck = Time.unscaledTime + 2f;
            if (runner != joinedRunner)
            {
                joinedRunner = runner;
                joinedAt = Time.unscaledTime;
                toldCrowded = false;
                toldNoMaster = false;
                lostSince.Clear();
                deadSince.Clear();
                missingSince.Clear();
                extraLooks.Clear();
                fallbackQuietTill = 0f;
            }
            bool settling = boot.Kind != NetworkBootstrap.Lobby.Regular || Time.unscaledTime - joinedAt < 5f;
            if (runner.IsSharedModeMasterClient)
            {
                missingSince.Clear();
                if (settling)
                {
                    return;
                }
                TakeOutLost(runner);
                TakeOutExtra(runner);
                MakeMissing(runner);
                return;
            }
            if (!toldNoMaster && Time.unscaledTime - joinedAt > 8f && !AnyLive())
            {
                toldNoMaster = true;
                Debug.Log("[MonsterDirector] no monsters in the room: they're the master client's to spawn");
            }
            if (settling)
            {
                return;
            }
            Fallback(runner);
            return;
        }

        joinedRunner = null;
        toldNoMaster = false;
        if (boot != null && boot.Joining)
        {
            offlineFor = 0f;
            return;
        }
        offlineFor += Time.deltaTime;
        if (local.Count >= 1)
        {
            RemakeLocal();
            return;
        }
        if (offlineFor < (boot != null ? 2f : 0f))
        {
            return;
        }
        foreach (Spawn s in spawns)
        {
            local.Add(s.prefab != null ? MakeLocal(s) : null);
            localBack.Add(-1f);
        }
    }

    private static GameObject MakeLocal(MonsterDirector.Spawn s)
    {
        return Instantiate(s.prefab, s.position, Quaternion.Euler(0f, s.yaw, 0f));
    }

    // Offline: one killed (or gone) is back on its spot backAfter later.
    private void RemakeLocal()
    {
        if (Time.unscaledTime < nextCheck)
        {
            return;
        }
        nextCheck = Time.unscaledTime + 2f;
        for (int i = 0; i < local.Count && i < spawns.Length; i++)
        {
            if (spawns[i].prefab == null)
            {
                continue;
            }
            GameObject go = local[i];
            MonsterBrain brain;
            if (go == null || (go.TryGetComponent<MonsterBrain>(out brain) && brain.Dead))
            {
                if (localBack[i] < 0f)
                {
                    localBack[i] = Time.time + backAfter;
                    continue;
                }
                if (go != null || Time.time < localBack[i])
                {
                    continue;
                }
                local[i] = MakeLocal(spawns[i]);
            }
            localBack[i] = -1f;
        }
    }

    private static bool Master(NetworkRunner runner)
    {
        return runner.IsSharedModeMasterClient;
    }

    private void ClearLocal()
    {
        foreach (GameObject go in local)
        {
            if (go != null)
            {
                Destroy(go);
            }
        }
        local.Clear();
        localBack.Clear();
    }

    private static bool AnyLive()
    {
        foreach (MonsterNet m in FindObjectsByType<MonsterNet>(FindObjectsSortMode.None))
        {
            if (m != null && m.Live)
            {
                return true;
            }
        }
        return false;
    }

    // How many of the map's spots (every director's) are this kind's.
    public static int SpotsOf(string kind)
    {
        if (string.IsNullOrEmpty(kind))
        {
            return 0;
        }
        int n = 0;
        foreach (MonsterDirector d in FindObjectsByType<MonsterDirector>(FindObjectsSortMode.None))
        {
            foreach (Spawn s in d.spawns)
            {
                if (s != null && s.prefab != null && s.prefab.name == kind)
                {
                    n++;
                }
            }
        }
        return n;
    }

    // Whether a spot of this kind is within this far of there.
    public static bool AtSpot(string kind, Vector3 at, float within)
    {
        if (string.IsNullOrEmpty(kind))
        {
            return false;
        }
        float most = within * within;
        foreach (MonsterDirector d in FindObjectsByType<MonsterDirector>(FindObjectsSortMode.None))
        {
            foreach (Spawn s in d.spawns)
            {
                if (s != null && s.prefab != null && s.prefab.name == kind && (s.position - at).sqrMagnitude <= most)
                {
                    return true;
                }
            }
        }
        return false;
    }

    // The master: of a kind with more live than the map has spots for, takes one out (the latest) once
    // it's seen so three checks in a row.
    private void TakeOutExtra(NetworkRunner runner)
    {
        alive.Clear();
        extra.Clear();
        foreach (MonsterNet m in FindObjectsByType<MonsterNet>(FindObjectsSortMode.None))
        {
            if (!m.Live || m.ForOwner != PlayerRef.None || m.brain == null || m.brain.Dead)
            {
                continue;
            }
            string kind = Kind(m);
            if (takenOut.Contains(kind))
            {
                continue;
            }
            int n;
            alive[kind] = alive.TryGetValue(kind, out n) ? n + 1 : 1;
            NetworkObject obj = m.Object;
            if (obj == null || !obj.IsValid || !obj.HasStateAuthority || m.brain.state == MonsterBrain.State.Kill)
            {
                continue;
            }
            MonsterNet other;
            if (!extra.TryGetValue(kind, out other) || Later(m, other))
            {
                extra[kind] = m;
            }
        }
        settled.Clear();
        foreach (string k in extraLooks.Keys)
        {
            int n;
            if (!alive.TryGetValue(k, out n) || n <= SpotsOf(k))
            {
                settled.Add(k);
            }
        }
        foreach (string k in settled)
        {
            extraLooks.Remove(k);
        }
        foreach (KeyValuePair<string, MonsterNet> kv in extra)
        {
            string kind = kv.Key;
            try
            {
                int spots = SpotsOf(kind);
                if (alive[kind] <= spots)
                {
                    continue;
                }
                int seen;
                int looks = extraLooks.TryGetValue(kind, out seen) ? seen + 1 : 1;
                extraLooks[kind] = looks;
                if (looks < 3)
                {
                    continue;
                }
                extraLooks.Remove(kind);
                Debug.LogWarning(string.Format("[MonsterDirector] {0} of {1} in '{2}', the map has {3}: one taken out", alive[kind], kind, runner.SessionInfo.Name, spots));
                if (kv.Value != null)
                {
                    runner.Despawn(kv.Value.Object);
                }
            }
            catch (Exception ex)
            {
                Debug.LogError("[MonsterDirector] couldn't take the extra " + kind + " out (" + ex.Message + ")");
            }
        }
    }

    // Which of two the same kind goes first: one this headset didn't make, else the later spawned.
    private static bool Later(MonsterNet a, MonsterNet b)
    {
        if (a == null || b == null)
        {
            return false;
        }
        if (a.MadeHere != b.MadeHere)
        {
            return !a.MadeHere;
        }
        return a.SpawnedAt > b.SpawnedAt;
    }

    private static string Kind(MonsterNet m)
    {
        return m.KindName;
    }

    // Its kind: its prefab's name (Monster_Skull3 and so on).
    public static string KindOf(MonsterNet m)
    {
        return m != null ? m.KindName : "";
    }

    // The most of a kind the room may have: twice the map's spots for it.
    public static int MostOf(string kind)
    {
        return SpotsOf(kind) * 2;
    }

    // One killed: its spot stays empty backAfter.
    public static void Killed(string name)
    {
        MonsterDirector d = FindAnyObjectByType<MonsterDirector>();
        string kind = name.Replace("(Clone)", "").Trim();
        deadTill[kind] = Time.time + (d != null ? d.backAfter : 120f);
    }

    public static bool BackLater(string kind)
    {
        float till;
        return !string.IsNullOrEmpty(kind) && deadTill.TryGetValue(kind, out till) && Time.time < till;
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void Forget()
    {
        deadTill.Clear();
    }

    // The master: spawns each spot's monster the room doesn't have (and isn't killed for now, nor just taken out).
    private void MakeMissing(NetworkRunner runner)
    {
        inRoom.Clear();
        foreach (MonsterNet m in FindObjectsByType<MonsterNet>(FindObjectsSortMode.None))
        {
            if (!m.Live || m.ForOwner != PlayerRef.None)
            {
                continue;
            }
            string kind = Kind(m);
            int n;
            inRoom[kind] = inRoom.TryGetValue(kind, out n) ? n + 1 : 1;
        }
        int missing = 0;
        int spawned = 0;
        foreach (Spawn s in spawns)
        {
            if (s.prefab == null)
            {
                continue;
            }
            int have;
            if (inRoom.TryGetValue(s.prefab.name, out have) && have >= 1)
            {
                inRoom[s.prefab.name] = have - 1;
                continue;
            }
            float till;
            if (deadTill.TryGetValue(s.prefab.name, out till) && Time.time < till)
            {
                continue;
            }
            if (takenOut.Contains(s.prefab.name))
            {
                continue;
            }
            missing++;
            if (SpawnOne(runner, s))
            {
                spawned++;
            }
        }
        if (spawned < 1)
        {
            return;
        }
        // RECOVERY: unsure — the order of the two counts (spawned, missing) is read from the message.
        Debug.Log(string.Format("[MonsterDirector] spawned {0} of the {1} missing monsters on the network in '{2}', as its master client", spawned, missing, runner.SessionInfo.Name));
    }

    private bool SpawnOne(NetworkRunner runner, MonsterDirector.Spawn s)
    {
        NetworkObject prefabObj;
        if (!s.prefab.TryGetComponent<NetworkObject>(out prefabObj))
        {
            Debug.LogError("[MonsterDirector] " + s.prefab.name + " has no NetworkObject, so it can't go on the network");
            return false;
        }
        NetworkObject made = runner.Spawn(prefabObj, s.position, Quaternion.Euler(0f, s.yaw, 0f), null, MonsterNet.FromGame, NetworkSpawnFlags.SharedModeStateAuthLocalPlayer);
        if (made != null)
        {
            return true;
        }
        Debug.LogError(string.Format("[MonsterDirector] the network didn't take {0}: trying again in {1:0} s", s.prefab.name, 2f));
        return false;
    }

    // The master: takes out one lost LostAfter (20 s more mid-kill), so MakeMissing puts it back on its spot.
    private void TakeOutLost(NetworkRunner runner)
    {
        takenOut.Clear();
        float now = Time.unscaledTime;
        foreach (MonsterNet m in FindObjectsByType<MonsterNet>(FindObjectsSortMode.None))
        {
            if (!m.Live)
            {
                continue;
            }
            string why = LostWhy(m, now);
            if (why == null)
            {
                lostSince.Remove(m);
                continue;
            }
            float since;
            if (!lostSince.TryGetValue(m, out since))
            {
                lostSince[m] = now;
                continue;
            }
            bool killing = m.brain != null && m.brain.state == MonsterBrain.State.Kill;
            if (now - since < LostAfter + (killing ? 20f : 0f))
            {
                continue;
            }
            NetworkObject obj = m.Object;
            if (obj == null || !obj.IsValid || !obj.HasStateAuthority)
            {
                continue;
            }
            string kind = Kind(m);
            try
            {
                Debug.LogWarning(string.Format("[MonsterDirector] {0} was lost ({1}, at {2:F1}) in '{3}': taken out, back on its spot at the next check", kind, why, m.transform.position, runner.SessionInfo.Name));
                lostSince.Remove(m);
                deadSince.Remove(m);
                takenOut.Add(kind);
                runner.Despawn(m.Object);
            }
            catch (Exception ex)
            {
                Debug.LogError("[MonsterDirector] couldn't take the lost " + kind + " out (" + ex.Message + ")");
            }
        }
        Prune(lostSince);
        Prune(deadSince);
    }

    // Drops the ones gone (or no longer live).
    private static void Prune(Dictionary<MonsterNet, float> since)
    {
        if (since == null || since.Count == 0)
        {
            return;
        }
        List<MonsterNet> gone = null;
        foreach (MonsterNet m in since.Keys)
        {
            if (m == null || !m.Live)
            {
                if (gone == null)
                {
                    gone = new List<MonsterNet>();
                }
                gone.Add(m);
            }
        }
        if (gone == null)
        {
            return;
        }
        foreach (MonsterNet m in gone)
        {
            since.Remove(m);
        }
    }

    // Why it's lost, or null.
    private string LostWhy(MonsterNet m, float now)
    {
        Vector3 p = m.transform.position;
        if (!Finite(p.x) || !Finite(p.y) || !Finite(p.z))
        {
            return "nowhere: its position isn't a number";
        }
        Bounds area;
        if (Area(out area))
        {
            if (!area.Contains(p))
            {
                return p.y < area.min.y ? "fallen out under the map" : "out of the base";
            }
        }
        else if (p.y < LowestSpot() - 40f)
        {
            return "fallen out under the map";
        }
        if (m.brain != null && m.brain.Dead)
        {
            float since;
            if (!deadSince.TryGetValue(m, out since))
            {
                deadSince[m] = now;
                return null;
            }
            if (now - since <= DeadTooLong)
            {
                return null;
            }
            return string.Format("dead {0:0} s and never taken out", now - since);
        }
        deadSince.Remove(m);
        return null;
    }

    private static bool Finite(float f)
    {
        return !float.IsNaN(f) && !float.IsInfinity(f);
    }

    // The base's area (GillaPlaces' "the base", 10 m bigger), if every spot is in it.
    private bool Area(out Bounds area)
    {
        if (!lookedForArea)
        {
            lookedForArea = true;
            haveArea = GillaPlaces.AreaNamed("the base", out baseArea);
            if (haveArea)
            {
                baseArea.Expand(10f);
                foreach (Spawn s in spawns)
                {
                    if (s.prefab == null || baseArea.Contains(s.position))
                    {
                        continue;
                    }
                    haveArea = false;
                    Debug.LogWarning(string.Format("[MonsterDirector] {0}'s spot is outside the base's area ({1:F0}..{2:F0}): only falling under the map counts as lost here", s.prefab.name, baseArea.min, baseArea.max));
                    break;
                }
            }
        }
        area = baseArea;
        return haveArea;
    }

    private float LowestSpot()
    {
        float low = float.PositiveInfinity;
        foreach (Spawn s in spawns)
        {
            if (s.prefab != null && s.position.y < low)
            {
                low = s.position.y;
            }
        }
        return float.IsInfinity(low) ? 0f : low;
    }

    // Not the master: spawns a spot's missing monster itself once it's been missing FallbackAfter
    // (FallbackStagger more for each player before this one), not more than once a minute.
    private void Fallback(NetworkRunner runner)
    {
        float now = Time.unscaledTime;
        inRoom.Clear();
        PlayerRef master = PlayerRef.None;
        int live = 0;
        foreach (MonsterNet m in FindObjectsByType<MonsterNet>(FindObjectsSortMode.None))
        {
            if (!m.Live)
            {
                continue;
            }
            if (master == PlayerRef.None)
            {
                master = m.Object.IsValid ? m.Object.StateAuthority : PlayerRef.None;
            }
            PlayerRef owner = m.ForOwner;
            live++;
            if (owner != PlayerRef.None || LostWhy(m, now) != null)
            {
                continue;
            }
            string kind = Kind(m);
            int n;
            inRoom[kind] = inRoom.TryGetValue(kind, out n) ? n + 1 : 1;
        }
        Prune(deadSince);
        int rank = Rank(runner);
        int missing = 0;
        int spawned = 0;
        float longest = 0f;
        for (int i = 0; i < spawns.Length; i++)
        {
            Spawn s = spawns[i];
            if (s.prefab == null)
            {
                continue;
            }
            int have;
            if (inRoom.TryGetValue(s.prefab.name, out have) && have >= 1)
            {
                inRoom[s.prefab.name] = have - 1;
                missingSince.Remove(i);
                continue;
            }
            float since;
            if (!missingSince.TryGetValue(i, out since))
            {
                missingSince[i] = now;
                continue;
            }
            if (now - since < FallbackAfter + FallbackStagger * rank)
            {
                continue;
            }
            if (now < fallbackQuietTill)
            {
                continue;
            }
            if (spawned + live >= spawns.Length * 3)
            {
                if (!toldCrowded)
                {
                    toldCrowded = true;
                    Debug.LogWarning(string.Format("[MonsterDirector] the room already has {0} monsters, lost ones too: not spawning more from here", live));
                }
                continue;
            }
            missing++;
            longest = Mathf.Max(longest, now - since);
            if (SpawnOne(runner, s))
            {
                spawned++;
                missingSince.Remove(i);
            }
        }
        if (missing == 0)
        {
            return;
        }
        fallbackQuietTill = now + 60f;
        string head = string.Format("[MonsterDirector] {0} of the map's monsters missing here for {1:0} s, the master ({2}) not making them: ", missing, longest, master == PlayerRef.None ? "unknown" : "player " + master.PlayerId.ToString());
        string tail = string.Format("spawned {0} from here (player {1}) in '{2}'", spawned, runner.LocalPlayer.PlayerId, runner.SessionInfo.Name);
        Debug.LogWarning(head + tail);
    }

    // How many players in the room come before this one (by id).
    private static int Rank(NetworkRunner runner)
    {
        int me = runner.LocalPlayer.PlayerId;
        int rank = 0;
        foreach (PlayerRef p in runner.ActivePlayers)
        {
            if (p.PlayerId < me)
            {
                rank++;
            }
        }
        return rank;
    }
}
