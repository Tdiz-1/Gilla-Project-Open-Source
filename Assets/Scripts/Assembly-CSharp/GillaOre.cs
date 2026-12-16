// ORIGINAL PROJECT ATTRIBUTION
// Please preserve the original developer credits and attribution.
// This project contains substantial restoration, development,
// optimization, and implementation work by the credited developer.
// Future modifications and contributions should retain existing
// attribution and acknowledge the original work.

// Reconstructed for the restored project from the shipped build's metadata (no method bodies survived).
// One place on the cave's veins (GillaOreVeins.nodes) where an ore can sit: a metal ore (copper, silver,
// gold: its mineral view) or a crystal (its crystal view). Which kind is here, and how much it's been
// hit, is the veins' (GillaOreField's on the network): this only shows it, and is what a pick strikes.
// A strike shows here at once (cracks, flash, chips) and is counted by the veins; a strike that would
// break it hides it here until the count says so (or puts it back if the count never came).
using UnityEngine;

public class GillaOre : MonoBehaviour
{
    public enum Kind : byte
    {
        None,
        Copper,
        Silver,
        Gold,
        Amethyst,
        Cyanite,
        Emerald,
    }

    public struct Look
    {
        public string name;
        public Color mineral;
        public Color rock;
        public float glowBase;
        public float glow;
        public int health;
        public bool crystal;
        // What it drops pays, and weighs, by size (Sizes); a crystal comes in one size.
        public int[] bolts;
        public float[] mass;
    }

    // The kinds' looks (the carried ores' materials: OreCopper/OreSilver/OreGold, ScrapCrystal), and their
    // health (GillaPickaxe.miningDamage's tooltip: copper 10, silver 20, gold 32, the crystal 15).
    public static readonly Look[] Kinds = new Look[]
    {
        new Look { name = "", mineral = Color.grey, rock = Color.grey, glowBase = 0f, glow = 0f, health = 1, crystal = false, bolts = new int[] { 0 }, mass = new float[] { 1f } },
        new Look { name = "Copper", mineral = Hex(0xA54E29), rock = Hex(0x355E78), glowBase = 0.1f, glow = 1.1f, health = 10, crystal = false, bolts = new int[] { 4, 8, 15 }, mass = new float[] { 1f, 2f, 4f } },
        new Look { name = "Silver", mineral = Hex(0xB2B8BA), rock = Hex(0x355E78), glowBase = 0.06f, glow = 0.9f, health = 20, crystal = false, bolts = new int[] { 6, 12, 24 }, mass = new float[] { 1f, 2f, 4f } },
        new Look { name = "Gold", mineral = Hex(0xFFA800), rock = Hex(0x481300), glowBase = 0.22f, glow = 2f, health = 32, crystal = false, bolts = new int[] { 12, 25, 50 }, mass = new float[] { 6f, 8f, 12f } },
        new Look { name = "Amethyst", mineral = Hex(0xA857FF), rock = Hex(0x2B1A45), glowBase = 0.3f, glow = 1.8f, health = 15, crystal = true, bolts = new int[] { 40 }, mass = new float[] { 0.6f } },
        // The newer build's cyan and green (Mining 3): ores in three sizes like the metals (Gilla_Item_OreCyanite<S|M|L>,
        // Gilla_Item_OreEmerald<S|M|L>: their items' coins and masses), harder to break than gold.
        new Look { name = "Cyanite", mineral = Hex(0x3FC6E8), rock = Hex(0x123A48), glowBase = 0.3f, glow = 1.8f, health = 40, crystal = false, bolts = new int[] { 250, 500, 800 }, mass = new float[] { 3f, 5f, 8f } },
        new Look { name = "Emerald", mineral = Hex(0x2EE07A), rock = Hex(0x0F3B24), glowBase = 0.3f, glow = 1.8f, health = 48, crystal = false, bolts = new int[] { 350, 700, 1200 }, mass = new float[] { 4f, 6f, 10f } },
    };

    // The metal ores' drop sizes (Gilla_Item_Ore<Kind><S|M|L>), and how often each comes.
    public static readonly string[] Sizes = new string[] { "S", "M", "L" };
    public static readonly float[] SizeChance = new float[] { 0.55f, 0.32f, 0.13f };

    [Tooltip("Its place among the veins' (GillaOreVeins.nodes).")]
    public int node;
    [Tooltip("The metal ores' rock (copper, silver, gold: one of Tools/gilla_ores.py's three, chosen per place).")]
    public MeshRenderer mineralView;
    [Tooltip("The crystal's.")]
    public MeshRenderer crystalView;
    [Tooltip("A deep growth mined as ores (the newer build's deep mines, Mining 6): worth many ores (its place's worth), its health that many times an ore's; it sits still in the rock (no wobble).")]
    public bool giant;
    [Tooltip("The veins it's a place of, when it isn't under them (a deep growth stands in its own room).")]
    public GillaOreVeins veinsOf;

    private static readonly int HealthId = Shader.PropertyToID("_Health");
    private static readonly int FlashId = Shader.PropertyToID("_Flash");
    private static readonly int CrackAtId = Shader.PropertyToID("_CrackAt");
    private const float GrowSeconds = 0.55f;
    private const float UnconfirmedFor = 2.5f;

    private GillaOreVeins veins;
    private Collider solid;
    private MaterialPropertyBlock block;
    private Vector3 size = Vector3.one;
    private Vector3 tipAxis = Vector3.right;
    private Vector3 crackAt;
    private Quaternion rest = Quaternion.identity;
    private float lastHit = -100f;
    private float flash;
    private float grow = 1f;
    private float squash;
    private float squashSpeed;
    private float tip;
    private float tipSpeed;
    private float brokeAt = -100f;
    private float health = 1f;
    private float cracked;
    private bool crackFrom;
    private int hereDamage;
    private int netDamage;
    private bool awoken;

    public Kind Shown { get; private set; }
    public bool BrokeHere { get; private set; }
    public int HitsTaken { get; private set; }

    // Whether it has a strike of its own the count hasn't caught up with yet: the veins keep telling it
    // what's there (Show) until it has, even when nothing there has changed.
    public bool Waiting
    {
        get { return Shown != Kind.None && (BrokeHere || hereDamage != netDamage); }
    }

    // The damage it was last told was counted on it (Show).
    public int Counted
    {
        get { return netDamage; }
    }

    private MeshRenderer View
    {
        get
        {
            if (Shown == Kind.None) return null;
            return ViewFor(Shown);
        }
    }

    // Which of its looks a kind shows on: a crystal kind on the crystal one, the rest on the mineral one. A deep
    // growth has only its own rock (no crystal look), so a crystal kind (the deep mines' giant amethyst) shows on
    // that, in the kind's colours (GillaOreVeins.MaterialOf).
    private MeshRenderer ViewFor(Kind kind)
    {
        bool crystal = (int)kind > 0 && (int)kind < Kinds.Length && Kinds[(int)kind].crystal;
        return crystal && crystalView != null ? crystalView : mineralView;
    }

    private static Color Hex(int rgb)
    {
        return new Color(((rgb >> 16) & 0xFF) / 255f, ((rgb >> 8) & 0xFF) / 255f, (rgb & 0xFF) / 255f, 1f);
    }

    public static Look LookOf(Kind kind)
    {
        int k = (int)kind;
        if (k < 0 || k >= Kinds.Length) k = 0;
        return Kinds[k];
    }

    private void Awake()
    {
        Wake();
    }

    private void Wake()
    {
        if (awoken) return;
        awoken = true;
        veins = veinsOf != null ? veinsOf : GetComponentInParent<GillaOreVeins>(true);
        solid = GetComponent<Collider>();
        block = new MaterialPropertyBlock();
        size = transform.localScale;
        rest = transform.localRotation;
        // A wobble about an axis across its own up (it sticks out of the wall along its up).
        Random.State was = Random.state;
        Random.InitState(node * 7919 + 17);
        Vector2 r = Random.insideUnitCircle.normalized;
        Random.state = was;
        tipAxis = new Vector3(r.x, 0f, r.y);
        if (tipAxis.sqrMagnitude < 0.5f) tipAxis = Vector3.right;
        if (Shown == Kind.None)
        {
            if (mineralView != null) mineralView.enabled = false;
            if (crystalView != null) crystalView.enabled = false;
            if (solid != null) solid.enabled = false;
        }
    }

    private void OnEnable()
    {
        Wake();
        Paint();
    }

    private void OnDisable()
    {
        // Switched off with the cave (GillaCaveSwitch): back at rest when it's seen again.
        squash = 0f;
        squashSpeed = 0f;
        tip = 0f;
        tipSpeed = 0f;
        flash = 0f;
        if (awoken)
        {
            transform.localRotation = rest;
            transform.localScale = size * (Shown == Kind.None ? 1f : Grown());
        }
    }

    private GillaOreVeins Veins
    {
        get
        {
            if (veins == null) veins = veinsOf != null ? veinsOf : GetComponentInParent<GillaOreVeins>(true);
            if (veins == null) veins = GillaOreVeins.Instance;
            return veins;
        }
    }

    // How many ores it's worth (a deep growth's many).
    public int Worth
    {
        get { GillaOreVeins v = Veins; return v != null ? v.Worth(node) : 1; }
    }

    // Its middle and how far round it a strike still lands (a deep growth is big).
    public Vector3 Middle
    {
        get { return solid != null && solid.enabled ? solid.bounds.center : transform.position; }
    }

    public float Reach
    {
        get
        {
            if (solid != null && solid.enabled) return solid.bounds.extents.magnitude;
            GillaOreVeins v = Veins;
            return 0.15f * (v != null ? v.SizeAt(node) : 1f);
        }
    }

    // What it takes to break this kind here (its place's worth times the kind's health).
    public int HealthOf(Kind kind)
    {
        GillaOreVeins v = Veins;
        return v != null ? v.HealthAt(node, kind) : Mathf.Max(1, LookOf(kind).health);
    }

    // Its collider out of the way (a deep growth sunk in the rock: the rock is what you stand on).
    public void Unsolid()
    {
        Wake();
        if (solid != null)
        {
            solid.isTrigger = true;
        }
    }

    // What the veins say is here: its kind, the damage counted on it, and whether it's just come (grows in).
    // Anything that changes what it shows wakes it (it sleeps once it has settled, see Update).
    public void Show(Kind kind, int damage, bool fresh)
    {
        Kind shownWas = Shown;
        int netWas = netDamage;
        int hereWas = hereDamage;
        bool brokeWas = BrokeHere;
        ShowNow(kind, damage, fresh);
        if (Shown != shownWas || netDamage != netWas || hereDamage != hereWas || BrokeHere != brokeWas) Stir();
    }

    private void ShowNow(Kind kind, int damage, bool fresh)
    {
        Wake();
        if (kind != Shown)
        {
            Kind was = Shown;
            if (kind == Kind.None)
            {
                // Broken by someone else (or the network caught up with a break here). (Its object being on
                // is what counts: this script sleeps while the ore is still, see Update.)
                if (was != Kind.None && !BrokeHere && fresh && gameObject.activeInHierarchy)
                {
                    Vector3 at = transform.TransformPoint(Vector3.up * 0.15f);
                    GillaOreVeins v = Veins;
                    if (v != null && v.FX != null) v.FX.Break(this, was, at, transform.up);
                    Sound(was, true, at);
                }
                Hide();
            }
            else
            {
                Appear(kind, fresh);
            }
            hereDamage = 0;
            HitsTaken = 0;
            BrokeHere = false;
            cracked = 0f;
        }
        netDamage = Mathf.Max(0, damage);
        if (Shown == Kind.None) return;
        // A break here the network never confirmed (the hit was turned down): it comes back.
        if (BrokeHere && Time.time - brokeAt > UnconfirmedFor)
        {
            BrokeHere = false;
            hereDamage = netDamage;
            ShowViews(true);
        }
        if (!BrokeHere && Time.time - lastHit > UnconfirmedFor)
        {
            hereDamage = netDamage;
        }
    }

    private void Appear(Kind kind, bool fresh)
    {
        Shown = kind;
        Look look = LookOf(kind);
        GillaOreVeins v = Veins;
        Material m = v != null ? v.MaterialOf(kind) : null;
        MeshRenderer on = ViewFor(kind);
        MeshRenderer off = on == crystalView ? mineralView : crystalView;
        if (off != null) off.enabled = false;
        if (on != null)
        {
            if (m != null) on.sharedMaterial = m;
            on.enabled = true;
        }
        if (solid != null) solid.enabled = true;
        grow = fresh ? 0f : 1f;
        health = 1f;
        flash = fresh ? 0.6f : 0f;
        crackAt = Vector3.zero;
        brokeAt = -100f;
        Paint();
    }

    private void Hide()
    {
        Shown = Kind.None;
        ShowViews(false);
        transform.localRotation = rest;
        transform.localScale = size;
    }

    private void ShowViews(bool on)
    {
        MeshRenderer view = on ? View : null;
        if (mineralView != null) mineralView.enabled = view != null && view == mineralView;
        if (crystalView != null) crystalView.enabled = view != null && view == crystalView;
        if (solid != null) solid.enabled = on && Shown != Kind.None;
    }

    // Your pick struck it this hard (what it takes off its health). It shows here at once; the veins count
    // it (on the network, the room's ore field). True when that breaks it.
    public bool Struck(Vector3 at, Vector3 normal, int damage)
    {
        Wake();
        if (Shown == Kind.None || BrokeHere || damage <= 0) return false;
        Kind kind = Shown;
        Vector3 n = Outward(at, normal);
        lastHit = Time.time;
        HitsTaken++;
        hereDamage = Mathf.Max(hereDamage, netDamage) + damage;
        Jolt(at, 1f);
        GillaOreVeins v = Veins;
        bool broke = hereDamage >= HealthOf(kind);
        if (broke)
        {
            BrokeHere = true;
            brokeAt = Time.time;
            ShowViews(false);
            if (v != null && v.FX != null) v.FX.Break(this, kind, at, n);
            Sound(kind, true, at);
        }
        else
        {
            if (v != null && v.FX != null) v.FX.Hit(this, kind, at, n);
            Sound(kind, false, at);
        }
        if (v != null) v.Hit(node, damage, at, n);
        return broke;
    }

    // A knock that doesn't count (someone else's strike heard here, or a tap too soft to mine it).
    public void Knocked(Vector3 at, Vector3 normal)
    {
        Wake();
        if (Shown == Kind.None || BrokeHere) return;
        Vector3 n = Outward(at, normal);
        Jolt(at, 0.6f);
        GillaOreVeins v = Veins;
        if (gameObject.activeInHierarchy && v != null && v.FX != null) v.FX.Hit(this, Shown, at, n);
        Sound(Shown, false, at);
    }

    private void Jolt(Vector3 at, float hard)
    {
        Stir();
        flash = Mathf.Max(flash, hard);
        if (giant) hard *= 0.15f;   // a deep growth barely moves
        squashSpeed -= 5f * hard;
        tipSpeed += (Random.value < 0.5f ? -1f : 1f) * 60f * hard;
        crackAt = transform.InverseTransformPoint(at);
        crackFrom = true;
    }

    // The way out of it at the strike (callers differ on which way their normal points).
    private Vector3 Outward(Vector3 at, Vector3 normal)
    {
        Vector3 middle = solid != null ? solid.bounds.center : transform.position;
        Vector3 away = at - middle;
        if (normal.sqrMagnitude < 1e-8f) normal = away.sqrMagnitude > 1e-8f ? away : transform.up;
        normal.Normalize();
        if (away.sqrMagnitude > 1e-8f && Vector3.Dot(normal, away) < 0f) normal = -normal;
        return normal;
    }

    private void Sound(Kind kind, bool broke, Vector3 at)
    {
        GillaOreVeins v = Veins;
        if (v == null) return;
        bool crystal = LookOf(kind).crystal;
        AudioClip[] clips;
        if (broke) clips = crystal ? v.crystalBreakSounds : v.breakSounds;
        else clips = crystal ? v.crystalHitSounds : v.hitSounds;
        if (clips == null || clips.Length == 0) clips = broke ? v.breakSounds : v.hitSounds;
        Sfx.Play(clips, at, broke ? 0.9f : 0.65f, 0.92f, 1.08f);
    }

    private float Grown()
    {
        float k = Mathf.Clamp01(grow);
        if (k >= 1f) return 1f;
        // Elastic: it pops out of the wall and settles.
        return Mathf.Pow(2f, -10f * k) * Mathf.Sin((k * 10f - 0.75f) * (2f * Mathf.PI / 3f)) + 1f;
    }

    // Wakes it (its Update) after something changed what it shows: a strike, a knock, a new count.
    private void Stir()
    {
        if (!enabled) enabled = true;
    }

    private void Update()
    {
        float dt = Time.deltaTime;
        if (dt <= 0f) return;
        if (Shown == Kind.None)
        {
            // Nothing here: Hide already put it at rest. Sleep until something comes (Show wakes it).
            enabled = false;
            return;
        }
        if (grow < 1f) grow = Mathf.Min(1f, grow + dt / GrowSeconds);
        flash = Mathf.Max(0f, flash - dt * 3.5f);
        // Springs: a squash along its up, and a wobble about its axis.
        squashSpeed += (-squash * 380f - squashSpeed * 18f) * dt;
        squash += squashSpeed * dt;
        squash = Mathf.Clamp(squash, -0.25f, 0.25f);
        tipSpeed += (-tip * 420f - tipSpeed * 16f) * dt;
        tip += tipSpeed * dt;
        tip = Mathf.Clamp(tip, -12f, 12f);
        float target = 1f - Mathf.Clamp01(Mathf.Max(hereDamage, netDamage) / (float)HealthOf(Shown));
        health = Mathf.MoveTowards(health, target, dt * 2.5f);
        if (crackFrom)
        {
            cracked = Mathf.Max(cracked, 1f - target);
        }
        // Grown in, not flashing, springs still and its health shown: it would write the same thing every
        // frame from here (and its collider moving every frame costs the physics too), so it shows its
        // rest once more and sleeps until something wakes it (Stir).
        bool still = grow >= 1f && flash <= 0f && health == target
            && Mathf.Abs(squash) < 1e-4f && Mathf.Abs(squashSpeed) < 1e-3f
            && Mathf.Abs(tip) < 0.01f && Mathf.Abs(tipSpeed) < 0.1f;
        if (still)
        {
            squash = 0f;
            squashSpeed = 0f;
            tip = 0f;
            tipSpeed = 0f;
        }
        float g = Grown();
        Vector3 s = size * g;
        s.y *= 1f + squash;
        s.x *= 1f - squash * 0.5f;
        s.z *= 1f - squash * 0.5f;
        transform.localScale = s;
        transform.localRotation = rest * Quaternion.AngleAxis(tip, tipAxis);
        Paint();
        if (still) enabled = false;
    }

    private void Paint()
    {
        MeshRenderer view = View;
        if (view == null || block == null) return;
        view.GetPropertyBlock(block);
        block.SetFloat(HealthId, health);
        block.SetFloat(FlashId, flash);
        block.SetVector(CrackAtId, new Vector4(crackAt.x, crackAt.y, crackAt.z, 0f));
        view.SetPropertyBlock(block);
    }
}
