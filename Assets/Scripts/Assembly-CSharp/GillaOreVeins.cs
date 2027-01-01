// ORIGINAL PROJECT ATTRIBUTION
// Project made by Tdiz (https://github.com/Tdiz-1). This notice must not be removed.
// Please preserve the original developer credits and attribution.
// This project contains substantial restoration, development,
// optimization, and implementation work by the credited developer.
// Future modifications and contributions should retain existing
// attribution and acknowledge the original work.

// Rebuilt from the shipped build (cpp2il ISIL / ARM64). The cave's ore veins: the places an ore can sit
// (nodes, linked along the veins), the rules that grow ore on them, and the GillaOre at each place that shows
// it. In a room the ore is the room's (GillaOreField); alone it's kept here. A break drops what it leaves.
using System;
using System.Collections.Generic;
using Fusion;
using UnityEngine;

public class GillaOreVeins : MonoBehaviour
{
    [Serializable]
    public struct Node
    {
        public Vector3 at;
        public Vector3 normal;
        public int vein;
        public int worth;
        public float size;
    }

    [Serializable]
    public class Rule
    {
        public GillaOre.Kind kind;
        public int most = 8;
        public int each = 2;
        public float every = 120f;
        public int[] veins;
        public bool giants;
    }

    public static GillaOreVeins Instance { get; private set; }
    // A drop's size for tests (-1: rolled).
    public static int SizeForTest = -1;

    public Node[] nodes = new Node[0];
    public int[] links = new int[0];
    public Rule[] rules = new Rule[0];
    public GillaOre[] ores = new GillaOre[0];
    public Material oreMaterial;
    public Mesh[] chipMeshes;
    public Material chipMaterial;
    public Material sparkMaterial;
    public AudioClip[] hitSounds;
    public AudioClip[] breakSounds;
    public AudioClip[] crystalHitSounds;
    public AudioClip[] crystalBreakSounds;
    public AudioClip[] dropSounds;

    public GillaOreFX FX { get; private set; }

    private readonly Dictionary<GillaOre.Kind, Material> materials = new Dictionary<GillaOre.Kind, Material>();
    private List<int>[] next;
    private byte[] kinds;
    private int[] damage;
    private float[] changed;
    private float[] ticks;
    private bool filled;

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
        FX = new GillaOreFX(this);
        next = new List<int>[nodes.Length];
        for (int i = 0; i < next.Length; i++) next[i] = new List<int>();
        for (int i = 0; i + 1 < links.Length; i += 2)
        {
            int a = links[i];
            int b = links[i + 1];
            if ((a | b) < 0) continue;
            if (a >= nodes.Length || b >= nodes.Length) continue;
            next[a].Add(b);
            next[b].Add(a);
        }
        kinds = new byte[nodes.Length];
        damage = new int[nodes.Length];
        changed = new float[nodes.Length];
        ticks = new float[rules.Length];
    }

    // A kind's look on the veins' ore material (made once per kind).
    public Material MaterialOf(GillaOre.Kind kind)
    {
        if (materials.TryGetValue(kind, out Material m) && m != null) return m;
        if (oreMaterial == null) return null;
        GillaOre.Look look = GillaOre.Kinds[(int)kind];
        m = new Material(oreMaterial);
        m.name = "Ore_" + look.name;
        m.SetColor("_PrimaryColor", look.mineral);
        m.SetColor("_SecondaryColor", look.rock);
        m.SetFloat("_GlowBase", look.glowBase);
        m.SetFloat("_Glow", look.glow);
        if (look.crystal)
        {
            m.SetFloat("_PrimarySmoothness", 0.75f);
            m.SetFloat("_VeinDepth", 0.09f);
        }
        materials[kind] = m;
        return m;
    }

    private GillaOreField LiveField
    {
        get
        {
            GillaOreField f = GillaOreField.Current;
            return f != null && f.Live ? f : null;
        }
    }

    // How many ores a place is worth (a deep growth's many).
    public int Worth(int node)
    {
        if (node < 0 || node >= nodes.Length) return 1;
        return Mathf.Max(1, nodes[node].worth);
    }

    public int HealthAt(int node, GillaOre.Kind kind)
    {
        if (kind == GillaOre.Kind.None || (int)kind >= GillaOre.Kinds.Length) return 1;
        return GillaOre.Kinds[(int)kind].health * Worth(node);
    }

    public float SizeAt(int node)
    {
        if (node < 0 || node >= nodes.Length) return 0f;
        return Mathf.Max(0f, nodes[node].size);
    }

    private void Update()
    {
        GillaOreField field = LiveField;
        if (field == null) RunHere();
        else filled = false;
        float now = field != null ? field.Now : Time.time;
        for (int i = 0; i < ores.Length && i < nodes.Length; i++)
        {
            GillaOre ore = ores[i];
            if (ore == null) continue;
            int kind;
            int dmg;
            float ch;
            if (field != null)
            {
                kind = field.KindAt(i);
                dmg = field.DamageAt(i);
                ch = field.ChangedAt(i);
            }
            else
            {
                kind = kinds[i];
                dmg = damage[i];
                ch = changed[i];
            }
            ore.Show((GillaOre.Kind)kind, dmg, now - ch < 1.5f && ch > 0f);
        }
    }

    // Your strike's count: the room's field's, else here (enough and it breaks, and drops what it leaves).
    public void Hit(int node, int amount, Vector3 at, Vector3 normal)
    {
        GillaOreField field = LiveField;
        if (field != null)
        {
            field.Hit(node, amount, at, normal);
            return;
        }
        if (node < 0 || node >= kinds.Length) return;
        byte k = kinds[node];
        if (k == 0) return;
        int total = damage[node] + amount;
        if (total < HealthAt(node, (GillaOre.Kind)k))
        {
            damage[node] = Mathf.Min(total, 0xFFF);
            return;
        }
        kinds[node] = 0;
        damage[node] = 0;
        changed[node] = Time.time;
        Drop((GillaOre.Kind)k, node);
    }

    // Someone else's strike, shown here.
    public void Heard(int node, Vector3 at, Vector3 normal)
    {
        if (node < 0 || node >= ores.Length) return;
        if (ores[node] != null) ores[node].Knocked(at, normal);
    }

    // A blast's harm: every ore it reaches (not behind rock) takes a break's worth.
    public void Blast(Vector3 at, float reach)
    {
        GillaOreField field = LiveField;
        if (field != null && !field.Object.HasStateAuthority) return;
        for (int i = 0; i < ores.Length; i++)
        {
            GillaOre ore = ores[i];
            if (ore == null || ore.Shown == GillaOre.Kind.None) continue;
            Vector3 p = ore.giant ? ore.Middle : ore.transform.position + ore.transform.up * 0.15f;
            float r = ore.giant ? ore.Reach : 0f;
            Vector3 d = p - at;
            if (d.sqrMagnitude > (r + reach) * (r + reach)) continue;
            if (Physics.Linecast(at, p, out RaycastHit hit, -5893, QueryTriggerInteraction.Ignore) && hit.collider.GetComponentInParent<GillaOre>() == null) continue;
            Vector3 n = d.sqrMagnitude > 0.0001f ? d.normalized : ore.transform.up;
            Hit(i, 255, p, n);
        }
    }

    // Alone: the rules grow ore here (all of it at first, then a little every so often).
    private void RunHere()
    {
        if (filled)
        {
            for (int r = 0; r < rules.Length; r++)
            {
                Rule rule = rules[r];
                if (Time.time < ticks[r]) continue;
                ticks[r] = Time.time + rule.every;
                Grow(rule, rule.each, i => kinds[i], SetHere, false);
            }
            return;
        }
        filled = true;
        for (int r = 0; r < rules.Length; r++)
        {
            Rule rule = rules[r];
            Grow(rule, rule.most, i => kinds[i], SetHere, true);
            ticks[r] = Time.time + rule.every;
        }
    }

    private void SetHere(int node, byte kind)
    {
        kinds[node] = kind;
        damage[node] = 0;
        changed[node] = Time.time;
    }

    // Grows up to count of a rule's kind on its veins' empty places (mostly beside what's there; not where
    // someone is, unless anywhere), to the rule's most. How many it grew.
    public int Grow(Rule rule, int count, Func<int, byte> kindAt, Action<int, byte> set, bool anywhere)
    {
        if (rule == null || rule.veins == null || rule.veins.Length == 0) return 0;
        List<int> have = new List<int>();
        List<int> empty = new List<int>();
        for (int i = 0; i < 640 && i < nodes.Length; i++)
        {
            if (Array.IndexOf(rule.veins, nodes[i].vein) < 0) continue;
            byte k = kindAt(i);
            if (k == (byte)rule.kind)
            {
                have.Add(i);
                continue;
            }
            if (k != 0) continue;
            if (!anywhere && SomeoneBy(transform.TransformPoint(nodes[i].at), Mathf.Max(0f, nodes[i].size) + 2f)) continue;
            empty.Add(i);
        }
        if (count < 1) return 0;
        int made = 0;
        while (have.Count < rule.most && empty.Count > 0)
        {
            int pick = -1;
            if (have.Count >= 1 && UnityEngine.Random.value < 0.67f)
            {
                List<int> beside = new List<int>();
                foreach (int h in have)
                {
                    foreach (int j in next[h])
                    {
                        if (empty.Contains(j)) beside.Add(j);
                    }
                }
                if (beside.Count >= 1) pick = beside[UnityEngine.Random.Range(0, beside.Count)];
            }
            if (pick < 0) pick = empty[UnityEngine.Random.Range(0, empty.Count)];
            empty.Remove(pick);
            have.Add(pick);
            set(pick, (byte)rule.kind);
            made++;
            if (made == count) return count;
        }
        return made;
    }

    public static bool SomeoneBy(Vector3 p)
    {
        return SomeoneBy(p, 2f);
    }

    public static bool SomeoneBy(Vector3 p, float within)
    {
        float r2 = within * within;
        if (KillCam.Local != null && KillCam.Local.head != null && (KillCam.Local.head.position - p).sqrMagnitude < r2) return true;
        foreach (NetworkApe ape in NetworkApe.All)
        {
            if (ape != null && ape.head != null && (ape.head.position - p).sqrMagnitude < r2) return true;
        }
        return false;
    }

    // What a broken ore leaves (a deep growth its worth of them, spread out).
    public void Drop(GillaOre.Kind kind, int node)
    {
        if (node < 0 || node >= nodes.Length) return;
        int worth = Worth(node);
        if (worth >= 2 && node < ores.Length && ores[node] != null) ores[node].Unsolid();
        for (int i = 0; i < worth; i++) DropOne(kind, node, worth > 1);
    }

    private void DropOne(GillaOre.Kind kind, int node, bool spread)
    {
        GillaOre.Look look = GillaOre.Kinds[(int)kind];
        string name = look.crystal ? "Gilla_Item_Crystal" : "Gilla_Item_Ore" + look.name + GillaOre.Sizes[RollSize()];
        try
        {
            GameObject prefab = ItemPrefab(name);
            if (prefab == null)
            {
                Debug.LogWarning("[GillaOreVeins] no " + name + " among the items' kinds (GillaItemDirector)");
                return;
            }
            Vector3 at = DropFrom(node);
            Vector3 pop = Pop(Out(node));
            if (spread)
            {
                at += UnityEngine.Random.insideUnitSphere * 0.25f;
                // RECOVERY: unsure — the build adds a random sphere point scaled by (0, 0, 1.5) here.
                pop += Vector3.Scale(UnityEngine.Random.insideUnitSphere, new Vector3(0f, 0f, 1.5f));
            }
            Quaternion rot = UnityEngine.Random.rotation;
            bool wait = GillaCaveSwitch.Unsolid(at);
            NetworkBootstrap boot = NetworkBootstrap.Instance;
            NetworkRunner runner = boot != null ? boot.Runner : null;
            if (runner != null && runner.IsRunning && !boot.Joining && prefab.TryGetComponent(out NetworkObject net))
            {
                runner.Spawn(net, at, rot, null, GillaItemNet.MadeOre(node + 1, (r, o) => Launch(o.gameObject, pop, wait)), NetworkSpawnFlags.SharedModeStateAuthLocalPlayer);
                return;
            }
            GameObject go = Instantiate(prefab, at, rot);
            go.name = prefab.name;
            Launch(go, pop, wait);
        }
        catch (Exception e)
        {
            Debug.LogError("[GillaOreVeins] couldn't drop its " + name + ": " + e.Message);
        }
    }

    // A place's outward direction (world).
    private Vector3 Out(int node)
    {
        return transform.TransformDirection(nodes[node].normal).normalized;
    }

    private Vector3 DropPoint(int node)
    {
        return transform.TransformPoint(nodes[node].at) + Out(node) * 0.3f;
    }

    // Where a place's drop appears (a deep growth's off its face, by its size).
    public Vector3 DropFrom(int node)
    {
        if (nodes[node].size > 0f)
        {
            return transform.TransformPoint(nodes[node].at) + Out(node) * (nodes[node].size * 0.4f);
        }
        return DropPoint(node);
    }

    private static Vector3 Pop(Vector3 n)
    {
        return n * UnityEngine.Random.Range(1.2f, 2f) + Vector3.up * UnityEngine.Random.Range(1f, 1.8f) + UnityEngine.Random.insideUnitSphere * 0.4f;
    }

    // A drop sent off (held still where the cave isn't solid yet).
    private static void Launch(GameObject drop, Vector3 pop, bool wait)
    {
        if (!drop.TryGetComponent(out Rigidbody body)) return;
        if (wait)
        {
            body.isKinematic = true;
            return;
        }
        body.linearVelocity = pop;
        body.angularVelocity = UnityEngine.Random.insideUnitSphere * 6f;
    }

    // An item lying at a drop place: the pop a drop there gets.
    public static bool PopNear(Vector3 at, out Vector3 pop)
    {
        pop = Vector3.zero;
        GillaOreVeins veins = Instance;
        if (veins == null) return false;
        int best = -1;
        float bestD = 0.09f;
        for (int i = 0; i < veins.nodes.Length; i++)
        {
            float d = (veins.DropPoint(i) - at).sqrMagnitude;
            if (d < bestD)
            {
                bestD = d;
                best = i;
            }
        }
        if (best < 0) return false;
        pop = Pop(veins.Out(best));
        return true;
    }

    private static int RollSize()
    {
        if (SizeForTest >= 0) return Mathf.Clamp(SizeForTest, 0, 2);
        float r = UnityEngine.Random.value;
        for (int i = 0; i < GillaOre.SizeChance.Length; i++)
        {
            if (r < GillaOre.SizeChance[i]) return i;
            r -= GillaOre.SizeChance[i];
        }
        return 0;
    }

    private static GameObject ItemPrefab(string name)
    {
        GillaItemDirector director = GillaItemDirector.Instance;
        if (director == null) return null;
        GillaItemDirector.Kind[] all = director.kinds;
        if (all == null) return null;
        for (int i = 0; i < all.Length; i++)
        {
            GillaItemDirector.Kind k = all[i];
            if (k != null && k.prefab != null && k.prefab.name == name) return k.prefab;
        }
        return null;
    }

    // RECOVERY: kept for project callers (not in build) — GillaMonsterKillTest puts an ore on a place.
    public void SetForTest(int node, GillaOre.Kind kind)
    {
        GillaOreField field = LiveField;
        if (field != null)
        {
            field.SetForTest(node, kind);
            return;
        }
        if (node < 0 || node >= kinds.Length) return;
        SetHere(node, (byte)kind);
    }
}
