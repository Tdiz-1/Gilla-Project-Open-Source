// ORIGINAL PROJECT ATTRIBUTION
// Please preserve the original developer credits and attribution.
// This project contains substantial restoration, development,
// optimization, and implementation work by the credited developer.
// Future modifications and contributions should retain existing
// attribution and acknowledge the original work.

// Reconstructed for the restored project from the shipped build's metadata (no method bodies survived).
// The cave's ore: the places on its walls where ore can sit (nodes, each on a vein, linked to the places
// beside it), the rules that grow it back (a kind, at most so many at once, so many more every so often,
// on these veins), and the GillaOre at each place. Online the room's ore field (GillaOreField, the master
// client's) owns what's where and counts the hits; offline (no runner) this does it all here.
// A broken ore drops its item (Gilla_Item_Crystal, or Gilla_Item_Ore<Kind><Size>) out of the wall.
using System;
using System.Collections.Generic;
using Fusion;
using UnityEngine;

public class GillaOreVeins : MonoBehaviour
{
    [Serializable]
    public struct Node
    {
        [Tooltip("Where it is, in this object's space: on the wall's surface.")]
        public Vector3 at;
        [Tooltip("Straight out of the wall there.")]
        public Vector3 normal;
        [Tooltip("Its vein.")]
        public int vein;
        // The newer build's (Mining 6): a deep growth's place is worth this many ores (0 or 1: an ore's),
        // and is this big (0: an ore's size). Its health is that many times an ore's; breaking it drops that many.
        public int worth;
        public float size;
    }

    [Serializable]
    public class Rule
    {
        public GillaOre.Kind kind;
        [Tooltip("At most this many at once.")]
        public int most;
        [Tooltip("This many more each time (side by side along a vein where it can).")]
        public int each;
        [Tooltip("Seconds between times.")]
        public float every;
        [Tooltip("The veins it grows on.")]
        public int[] veins;
        // Grows only on the deep growths' places (worth more than an ore), and those only grow by such rules.
        public bool giants;
    }

    // As many places as the room's ore field holds (the base cave expansion and the deep mines).
    public const int Most = GillaOreField.Most;

    public Node[] nodes = new Node[0];
    [Tooltip("Places side by side on a vein, in pairs (node, node).")]
    public int[] links = new int[0];
    public Rule[] rules = new Rule[0];
    [Tooltip("Each place's ore, in nodes' order.")]
    public GillaOre[] ores = new GillaOre[0];
    [Header("Looks")]
    [Tooltip("Gilla/Ore: each kind's made from it, its colours set (GillaOre.Kinds).")]
    public Material oreMaterial;
    [Tooltip("The bits a hit knocks off (Tools/gilla_ores.py's Chip_1..4).")]
    public Mesh[] chipMeshes = new Mesh[0];
    public Material chipMaterial;
    public Material sparkMaterial;
    [Header("Sounds")]
    public AudioClip[] hitSounds;
    public AudioClip[] breakSounds;
    public AudioClip[] crystalHitSounds;
    public AudioClip[] crystalBreakSounds;
    public AudioClip[] dropSounds;

    // Who's this near a place is "by" it: ore doesn't grow back in front of them.
    private const float NearEnough = 3.5f;
    private const float FreshFor = 1.5f;

    public static int SizeForTest = -1;

    private Material[] materials;
    private List<int>[] next;
    private byte[] kinds;
    private int[] damage;
    private float[] changed;
    private float[] ticks;
    private bool filled;
    private GillaOreField seenField;
    private bool[] seen;

    private static readonly Dictionary<string, GameObject> itemPrefabs = new Dictionary<string, GameObject>();
    private static GillaItemDirector prefabsFrom;
    private static readonly List<(Vector3 at, Vector3 pop, float time)> pops = new List<(Vector3, Vector3, float)>();

    public static GillaOreVeins Instance { get; private set; }
    public GillaOreFX FX { get; private set; }

    private GillaOreField LiveField
    {
        get
        {
            GillaOreField f = GillaOreField.Current;
            if (f != null && f.Live) return f;
            return null;
        }
    }

    // A room's running: the ore is the room's (its field), not this copy's.
    private static bool Online
    {
        get
        {
            NetworkBootstrap boot = NetworkBootstrap.Instance;
            if (boot == null) return false;
            NetworkRunner r = boot.Runner;
            return r != null && r.IsRunning;
        }
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void Forget()
    {
        Instance = null;
        SizeForTest = -1;
        itemPrefabs.Clear();
        prefabsFrom = null;
        pops.Clear();
    }

    private void OnEnable()
    {
        Instance = this;
    }

    private void OnDisable()
    {
        if (Instance == this) Instance = null;
    }

    private void Awake()
    {
        Instance = this;
        FX = new GillaOreFX(this);
        int n = nodes != null ? nodes.Length : 0;
        kinds = new byte[n];
        damage = new int[n];
        changed = new float[n];
        seen = new bool[n];
        for (int i = 0; i < n; i++) changed[i] = -100f;
        next = new List<int>[n];
        for (int i = 0; i < n; i++) next[i] = new List<int>(4);
        if (links != null)
        {
            for (int i = 0; i + 1 < links.Length; i += 2)
            {
                int a = links[i];
                int b = links[i + 1];
                if (a < 0 || b < 0 || a >= n || b >= n || a == b) continue;
                if (!next[a].Contains(b)) next[a].Add(b);
                if (!next[b].Contains(a)) next[b].Add(a);
            }
        }
        ticks = new float[rules != null ? rules.Length : 0];
        if (ores != null)
        {
            for (int i = 0; i < ores.Length; i++)
            {
                if (ores[i] != null && ores[i].node != i)
                {
                    Debug.LogWarning("[GillaOreVeins] " + ores[i].name + " says it's node " + ores[i].node + " but is " + i + " in ores");
                }
            }
        }
    }

    public Material MaterialOf(GillaOre.Kind kind)
    {
        int k = (int)kind;
        if (oreMaterial == null || k <= 0 || k >= GillaOre.Kinds.Length) return oreMaterial;
        if (materials == null) materials = new Material[GillaOre.Kinds.Length];
        if (materials[k] == null)
        {
            GillaOre.Look look = GillaOre.Kinds[k];
            Material m = new Material(oreMaterial);
            m.name = oreMaterial.name + "_" + look.name;
            if (m.HasProperty("_PrimaryColor")) m.SetColor("_PrimaryColor", look.mineral);
            if (m.HasProperty("_SecondaryColor")) m.SetColor("_SecondaryColor", look.rock);
            if (m.HasProperty("_GlowBase")) m.SetFloat("_GlowBase", look.glowBase);
            if (m.HasProperty("_Glow")) m.SetFloat("_Glow", look.glow);
            materials[k] = m;
        }
        return materials[k];
    }

    private void OnDestroy()
    {
        if (materials == null) return;
        for (int i = 0; i < materials.Length; i++)
        {
            if (materials[i] != null) Destroy(materials[i]);
        }
    }

    private void Update()
    {
        if (ores == null || nodes == null) return;
        GillaOreField field = LiveField;
        bool online = Online;
        if (field != seenField)
        {
            // A new source of truth: what's there already isn't "just grown".
            seenField = field;
            for (int i = 0; i < seen.Length; i++) seen[i] = false;
        }
        if (field == null && !online) RunHere();
        int n = Mathf.Min(ores.Length, nodes.Length);
        // The field's clock, read once for all the places (it's the same for each).
        float fieldNow = field != null ? field.Now : 0f;
        for (int i = 0; i < n; i++)
        {
            GillaOre ore = ores[i];
            if (ore == null) continue;
            GillaOre.Kind k;
            int d;
            if (field != null)
            {
                k = (GillaOre.Kind)field.KindAt(i);
                d = field.DamageAt(i);
            }
            else if (!online)
            {
                k = (GillaOre.Kind)kinds[i];
                d = damage[i];
            }
            else
            {
                // In a room whose ore field hasn't come yet: nothing's known to be there.
                k = GillaOre.Kind.None;
                d = 0;
            }
            // It already shows this, and has no strike of its own waiting on the count: telling it again
            // would change nothing, so it isn't told (this ran for every place, every frame).
            if (seen[i] && ore.Shown == k && ore.Counted == d && !ore.Waiting) continue;
            float age;
            if (field != null) age = fieldNow - field.ChangedAt(i);
            else if (!online) age = Time.time - changed[i];
            else age = 100f;
            ore.Show(k, d, seen[i] && age < FreshFor);
            seen[i] = true;
        }
    }

    // A strike on a place (GillaOre.Struck): counted by the room's ore field, or here offline.
    public void Hit(int node, int amount, Vector3 at, Vector3 normal)
    {
        if (nodes == null || node < 0 || node >= nodes.Length || amount <= 0) return;
        GillaOreField field = LiveField;
        if (field != null)
        {
            field.Hit(node, amount, at, normal);
            return;
        }
        if (Online) return;
        byte k = kinds[node];
        if (k == 0) return;
        int health = HealthAt(node, (GillaOre.Kind)k);
        damage[node] += amount;
        if (damage[node] >= health)
        {
            kinds[node] = 0;
            damage[node] = 0;
            changed[node] = Time.time;
            Drop((GillaOre.Kind)k, node);
        }
    }

    // Someone else's strike, heard here (GillaOreField.RPC_Hit).
    public void Heard(int node, Vector3 at, Vector3 normal)
    {
        if (ores == null || node < 0 || node >= ores.Length || ores[node] == null) return;
        ores[node].Knocked(at, normal);
    }

    // How many ores a place is worth (a deep growth's many; an ore's place 1).
    public int Worth(int node)
    {
        if (nodes == null || node < 0 || node >= nodes.Length) return 1;
        return Mathf.Max(1, nodes[node].worth);
    }

    // What it takes to break what's at a place: the kind's health, times the place's worth.
    public int HealthAt(int node, GillaOre.Kind kind)
    {
        return Mathf.Max(1, GillaOre.LookOf(kind).health) * Worth(node);
    }

    // How big a place's ore is, against an ore's (1).
    public float SizeAt(int node)
    {
        if (nodes == null || node < 0 || node >= nodes.Length) return 1f;
        float s = nodes[node].size;
        return s > 0f ? s : 1f;
    }

    private bool GiantPlace(int node)
    {
        return Worth(node) > 1;
    }

    // A blast (dynamite): every ore this near breaks. Only whoever owns the ore counts it; everyone
    // sees the breaks come from the field.
    public void Blast(Vector3 at, float reach)
    {
        if (nodes == null || reach <= 0f) return;
        GillaOreField field = LiveField;
        if (field == null && Online) return;
        if (field != null && !field.Mine) return;
        float r2 = reach * reach;
        for (int i = 0; i < nodes.Length; i++)
        {
            Vector3 p = transform.TransformPoint(nodes[i].at);
            if ((p - at).sqrMagnitude > r2) continue;
            byte k = field != null ? field.KindAt(i) : kinds[i];
            if (k == 0) continue;
            Vector3 n = (p - at).sqrMagnitude > 1e-6f ? (p - at).normalized : Out(i) - p;
            int all = HealthAt(i, (GillaOre.Kind)k);
            if (field != null) field.HitAsOwner(i, all, p, n);
            else Hit(i, all, p, n);
        }
    }

    // Offline: the rules run here (online the room's ore field runs them).
    private void RunHere()
    {
        if (rules == null) return;
        if (ticks == null || ticks.Length != rules.Length) ticks = new float[rules.Length];
        float now = Time.time;
        if (!filled)
        {
            filled = true;
            for (int r = 0; r < rules.Length; r++)
            {
                if (rules[r] == null) continue;
                Grow(rules[r], rules[r].most, i => kinds[i], SetHere, true);
                ticks[r] = now + Mathf.Max(1f, rules[r].every);
            }
            return;
        }
        for (int r = 0; r < rules.Length; r++)
        {
            Rule rule = rules[r];
            if (rule == null || now < ticks[r]) continue;
            ticks[r] = now + Mathf.Max(1f, rule.every);
            Grow(rule, rule.each, i => kinds[i], SetHere, false);
        }
    }

    private void SetHere(int node, byte kind)
    {
        if (node < 0 || node >= kinds.Length) return;
        kinds[node] = kind;
        damage[node] = 0;
        changed[node] = Time.time;
    }

    public void SetForTest(int node, GillaOre.Kind kind)
    {
        GillaOreField field = LiveField;
        if (field != null)
        {
            field.SetForTest(node, kind);
            return;
        }
        SetHere(node, (byte)kind);
    }

    // Grows up to count more of the rule's kind (no more than its most): beside one already there along a
    // vein where it can, else anywhere empty on its veins; not where someone's by (unless anywhere).
    // How many it grew.
    public int Grow(Rule rule, int count, Func<int, byte> kindAt, Action<int, byte> set, bool anywhere)
    {
        if (rule == null || kindAt == null || set == null || nodes == null || rule.kind == GillaOre.Kind.None) return 0;
        int n = nodes.Length;
        byte kind = (byte)rule.kind;
        int have = 0;
        for (int i = 0; i < n; i++)
        {
            if (kindAt(i) == kind) have++;
        }
        int want = Mathf.Min(count, rule.most - have);
        if (want <= 0) return 0;
        List<int> empty = new List<int>();
        for (int i = 0; i < n; i++)
        {
            if (kindAt(i) != 0) continue;
            if (ores == null || i >= ores.Length || ores[i] == null) continue;
            if (!OnVeins(rule, nodes[i].vein)) continue;
            if (GiantPlace(i) != rule.giants) continue;
            if (!anywhere && SomeoneBy(transform.TransformPoint(nodes[i].at))) continue;
            empty.Add(i);
        }
        HashSet<int> grown = new HashSet<int>();
        int made = 0;
        List<int> beside = new List<int>();
        while (made < want && empty.Count > 0)
        {
            beside.Clear();
            for (int e = 0; e < empty.Count; e++)
            {
                int i = empty[e];
                List<int> by = next[i];
                for (int b = 0; b < by.Count; b++)
                {
                    int j = by[b];
                    if (grown.Contains(j) || kindAt(j) == kind)
                    {
                        beside.Add(e);
                        break;
                    }
                }
            }
            int pick = beside.Count > 0 ? beside[UnityEngine.Random.Range(0, beside.Count)] : UnityEngine.Random.Range(0, empty.Count);
            int node = empty[pick];
            empty.RemoveAt(pick);
            set(node, kind);
            grown.Add(node);
            made++;
        }
        return made;
    }

    private static bool OnVeins(Rule rule, int vein)
    {
        if (rule.veins == null || rule.veins.Length == 0) return true;
        return Array.IndexOf(rule.veins, vein) >= 0;
    }

    // Someone (a player's head, or yours) is this near.
    public static bool SomeoneBy(Vector3 p)
    {
        float r2 = NearEnough * NearEnough;
        foreach (NetworkApe ape in NetworkApe.All)
        {
            if (ape != null && ape.head != null && (ape.head.position - p).sqrMagnitude < r2) return true;
        }
        Camera cam = Camera.main;
        if (cam != null && (cam.transform.position - p).sqrMagnitude < r2) return true;
        return false;
    }

    // A broken ore's item, out of the wall at its place (the room's, spawned by whoever owns the ore); a deep
    // growth drops as many as it's worth, spread round it.
    public void Drop(GillaOre.Kind kind, int node)
    {
        if (kind == GillaOre.Kind.None || nodes == null || node < 0 || node >= nodes.Length) return;
        int worth = Worth(node);
        for (int i = 0; i < worth; i++) DropOne(kind, node, worth > 1);
    }

    // Where a place's drops come out (past the rock it came from).
    public Vector3 DropFrom(int node)
    {
        if (nodes == null || node < 0 || node >= nodes.Length) return transform.position;
        return DropPoint(node);
    }

    private void DropOne(GillaOre.Kind kind, int node, bool spread)
    {
        GillaOre.Look look = GillaOre.LookOf(kind);
        string name = look.crystal ? "Gilla_Item_Crystal" : "Gilla_Item_Ore" + look.name + GillaOre.Sizes[RollSize()];
        GameObject prefab = ItemPrefab(name);
        if (prefab == null)
        {
            Debug.LogWarning("[GillaOreVeins] no " + name + " among the item director's kinds: nothing dropped");
            return;
        }
        Vector3 at = DropPoint(node);
        Vector3 pop = Pop(transform.TransformDirection(nodes[node].normal));
        if (spread)
        {
            // A deep growth's: out round its face, not all from one point.
            float r = 0.25f * SizeAt(node);
            Vector3 n = transform.TransformDirection(nodes[node].normal);
            if (n.sqrMagnitude < 1e-6f) n = Vector3.up;
            Vector3 side = Vector3.Cross(n.normalized, Vector3.up);
            if (side.sqrMagnitude < 1e-4f) side = Vector3.Cross(n.normalized, Vector3.right);
            Vector3 up = Vector3.Cross(side.normalized, n.normalized);
            Vector2 c = UnityEngine.Random.insideUnitCircle * r;
            at += side.normalized * c.x + up * c.y;
        }
        Quaternion turn = UnityEngine.Random.rotationUniform;
        pops.Add((at, pop, Time.time));
        if (pops.Count > 16) pops.RemoveAt(0);
        if (dropSounds != null && dropSounds.Length > 0) Sfx.Play(dropSounds, at, 0.7f, 0.94f, 1.06f);
        NetworkBootstrap boot = NetworkBootstrap.Instance;
        NetworkRunner runner = boot != null ? boot.Runner : null;
        if (runner != null && runner.IsRunning)
        {
            NetworkObject net;
            if (!prefab.TryGetComponent<NetworkObject>(out net))
            {
                Debug.LogWarning("[GillaOreVeins] " + name + " has no NetworkObject: nothing dropped");
                return;
            }
            bool wait = false;
            runner.Spawn(net, at, turn, null, (r, o) => Launch(o.gameObject, pop, wait));
            return;
        }
        GameObject go = Instantiate(prefab, at, turn);
        go.name = prefab.name;
        Launch(go, pop, false);
    }

    private Vector3 Out(int node)
    {
        Node n = nodes[node];
        Vector3 normal = transform.TransformDirection(n.normal);
        if (normal.sqrMagnitude < 1e-6f) normal = Vector3.up;
        return transform.TransformPoint(n.at) + normal.normalized * 0.05f;
    }

    private Vector3 DropPoint(int node)
    {
        Node n = nodes[node];
        Vector3 normal = transform.TransformDirection(n.normal);
        if (normal.sqrMagnitude < 1e-6f) normal = Vector3.up;
        Vector3 p = transform.TransformPoint(n.at) + normal.normalized * 0.16f;
        if (ores != null && node < ores.Length && ores[node] != null)
        {
            // Out past the rock it came from.
            p = ores[node].transform.position + normal.normalized * 0.22f;
        }
        return p;
    }

    private static Vector3 Pop(Vector3 n)
    {
        if (n.sqrMagnitude < 1e-6f) n = Vector3.up;
        n.Normalize();
        return n * UnityEngine.Random.Range(1f, 1.8f) + Vector3.up * UnityEngine.Random.Range(0.8f, 1.5f) + UnityEngine.Random.insideUnitSphere * 0.35f;
    }

    private static void Launch(GameObject drop, Vector3 pop, bool wait)
    {
        if (drop == null) return;
        Rigidbody body = drop.GetComponent<Rigidbody>();
        if (body == null) return;
        if (!wait) body.isKinematic = false;
        body.linearVelocity = pop;
        body.angularVelocity = UnityEngine.Random.insideUnitSphere * 8f;
        body.WakeUp();
    }

    // A drop popped out near here a moment ago, and how fast (for a copy that wants to see it fly).
    public static bool PopNear(Vector3 at, out Vector3 pop)
    {
        float now = Time.time;
        for (int i = pops.Count - 1; i >= 0; i--)
        {
            if (now - pops[i].time > 1f) continue;
            if ((pops[i].at - at).sqrMagnitude < 0.3f * 0.3f)
            {
                pop = pops[i].pop;
                return true;
            }
        }
        pop = Vector3.zero;
        return false;
    }

    private static int RollSize()
    {
        int n = GillaOre.Sizes.Length;
        if (SizeForTest >= 0) return Mathf.Clamp(SizeForTest, 0, n - 1);
        float total = 0f;
        for (int i = 0; i < n && i < GillaOre.SizeChance.Length; i++) total += GillaOre.SizeChance[i];
        float roll = UnityEngine.Random.value * total;
        for (int i = 0; i < n && i < GillaOre.SizeChance.Length; i++)
        {
            roll -= GillaOre.SizeChance[i];
            if (roll <= 0f) return i;
        }
        return 0;
    }

    // The item's prefab by its name, from the item director's kinds (the ores are there with no chance of
    // turning up on their own).
    private static GameObject ItemPrefab(string name)
    {
        GillaItemDirector director = GillaItemDirector.Instance;
        if (director != prefabsFrom)
        {
            prefabsFrom = director;
            itemPrefabs.Clear();
        }
        GameObject found;
        if (itemPrefabs.TryGetValue(name, out found) && found != null) return found;
        found = null;
        if (director != null && director.kinds != null)
        {
            foreach (GillaItemDirector.Kind k in director.kinds)
            {
                if (k != null && k.prefab != null && k.prefab.name == name)
                {
                    found = k.prefab;
                    break;
                }
            }
        }
        if (found != null) itemPrefabs[name] = found;
        return found;
    }
}
