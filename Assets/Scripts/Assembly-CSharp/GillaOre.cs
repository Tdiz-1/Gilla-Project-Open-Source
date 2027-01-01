// ORIGINAL PROJECT ATTRIBUTION
// Project made by Tdiz (https://github.com/Tdiz-1). This notice must not be removed.
// Please preserve the original developer credits and attribution.
// This project contains substantial restoration, development,
// optimization, and implementation work by the credited developer.
// Future modifications and contributions should retain existing
// attribution and acknowledge the original work.

// Rebuilt from the shipped build (cpp2il ISIL / ARM64). One place on the cave's veins (GillaOreVeins.nodes)
// where an ore can sit: a metal ore (its mineral view) or a crystal (its crystal view). Which kind is here, and
// how much it's been hit, is the veins' (GillaOreField's on the network): this only shows it, and is what a
// pick strikes.
using UnityEngine;

public class GillaOre : MonoBehaviour
{
    public enum Kind : byte
    {
        None = 0,
        Copper = 1,
        Silver = 2,
        Gold = 3,
        Amethyst = 4,
        Cyanite = 5,
        Emerald = 6,
        Ruby = 7,
        Sunstone = 8,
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
        public int[] bolts;
        public float[] mass;
        public int minHit;
        public string pickNeeded;
    }

    // The build's table (its static constructor); entry 0 (None) is left empty.
    public static readonly Look[] Kinds = new Look[]
    {
        default(Look),
        new Look { name = "Copper", mineral = new Color(0.647059f, 0.305882f, 0.160784f, 1f), rock = new Color(0.207843f, 0.368627f, 0.470588f, 1f), glowBase = 0.32f, glow = 2.6f, health = 10, bolts = new int[] { 4, 8, 15 }, mass = new float[] { 1f, 2f, 4f } },
        new Look { name = "Silver", mineral = new Color(0.698039f, 0.721569f, 0.729412f, 1f), rock = new Color(0.207843f, 0.368627f, 0.470588f, 1f), glowBase = 0.22f, glow = 2f, health = 20, bolts = new int[] { 6, 12, 24 }, mass = new float[] { 1f, 2f, 4f } },
        new Look { name = "Gold", mineral = new Color(1f, 0.658824f, 0f, 1f), rock = new Color(0.282353f, 0.07451f, 0f, 1f), glowBase = 0.5f, glow = 3.6f, health = 32, bolts = new int[] { 30, 60, 100 }, mass = new float[] { 6f, 8f, 12f } },
        new Look { name = "Amethyst", mineral = new Color(0.85098f, 0.223529f, 1f, 1f), rock = new Color(0.207843f, 0.368627f, 0.470588f, 1f), glowBase = 0.7f, glow = 4f, health = 24, crystal = true },
        new Look { name = "Cyanite", mineral = new Color(0.121569f, 0.94902f, 1f, 1f), rock = new Color(0.070588f, 0.227451f, 0.282353f, 1f), glowBase = 0.8f, glow = 4.6f, health = 40, bolts = new int[] { 140, 280, 450 }, mass = new float[] { 3f, 5f, 8f } },
        new Look { name = "Emerald", mineral = new Color(0.211765f, 1f, 0.360784f, 1f), rock = new Color(0.078431f, 0.219608f, 0.109804f, 1f), glowBase = 0.8f, glow = 4.6f, health = 48, bolts = new int[] { 195, 390, 670 }, mass = new float[] { 4f, 6f, 10f } },
        new Look { name = "Ruby", mineral = new Color(1f, 0.101961f, 0.058824f, 1f), rock = new Color(0.227451f, 0.047059f, 0.031373f, 1f), glowBase = 0.8f, glow = 4.6f, health = 48, bolts = new int[] { 230, 470, 800 }, mass = new float[] { 4f, 7f, 11f }, minHit = 48, pickNeeded = "EMBER PICKAXE" },
        new Look { name = "Sunstone", mineral = new Color(1f, 0.301961f, 0.019608f, 1f), rock = new Color(0.239216f, 0.078431f, 0.015686f, 1f), glowBase = 0.8f, glow = 4.6f, health = 72, bolts = new int[] { 420, 850, 1450 }, mass = new float[] { 5f, 8f, 12f }, minHit = 48, pickNeeded = "EMBER PICKAXE" },
    };

    // The metal ores' drop sizes (Gilla_Item_Ore<Kind><S|M|L>), and how often each comes.
    public static readonly string[] Sizes = new string[] { "S", "M", "L" };
    public static readonly float[] SizeChance = new float[] { 0.6f, 0.3f, 0.1f };

    private static readonly int HealthId = Shader.PropertyToID("_Health");
    private static readonly int FlashId = Shader.PropertyToID("_Flash");
    private static readonly int CrackAtId = Shader.PropertyToID("_CrackAt");
    private static float refusedToldAt = -100f;

    [Tooltip("Its place among the veins' (GillaOreVeins.nodes).")]
    public int node;
    [Tooltip("The metal ores' rock.")]
    public MeshRenderer mineralView;
    [Tooltip("The crystal's.")]
    public MeshRenderer crystalView;
    [Tooltip("A deep growth mined as ores: worth many ores (its place's worth); it barely wobbles.")]
    public bool giant;
    [Tooltip("The veins it's a place of, when it isn't under them.")]
    public GillaOreVeins veinsOf;

    public Kind Shown { get; private set; }
    public bool BrokeHere { get; private set; }
    public int HitsTaken { get; private set; }

    private GillaOreVeins veins;
    private Collider solid;
    private MaterialPropertyBlock block;
    private Vector3 size = Vector3.one;
    private Vector3 tipAxis = Vector3.right;
    private Vector3 crackAt = new Vector3(0f, 0.2f, 0f);
    private Quaternion rest = Quaternion.identity;
    private float lastHit = -10f;
    private float flash;
    private float grow = 1f;
    private float squash;
    private float squashSpeed;
    private float tip;
    private float tipSpeed;
    private float brokeAt;
    private float health = 1f;
    private float cracked;
    private bool crackFrom;
    private int hereDamage;
    private Vector3 middle;
    private float reach = 0.25f;

    private void Awake()
    {
        veins = veinsOf != null ? veinsOf : GetComponentInParent<GillaOreVeins>();
        solid = GetComponent<Collider>();
        size = transform.localScale;
        rest = transform.localRotation;
        if (giant && mineralView != null)
        {
            Bounds b = mineralView.bounds;
            middle = b.center;
            reach = b.extents.magnitude;
        }
        block = new MaterialPropertyBlock();
        Hide();
    }

    private void OnEnable()
    {
        if (solid != null || TryGetComponent(out solid))
        {
            GorillaLocomotion.Player.GoesInto.Add(solid);
        }
    }

    private void OnDisable()
    {
        if (solid != null)
        {
            GorillaLocomotion.Player.GoesInto.Remove(solid);
        }
    }

    // What's at its place (the veins tell it every frame): the kind, the damage counted on it, and whether it
    // only just changed (a fresh ore grows in; a fresh break shows its burst).
    public void Show(Kind kind, int damage, bool fresh)
    {
        if (BrokeHere)
        {
            if (kind == Kind.None)
            {
                Shown = Kind.None;
                BrokeHere = false;
                return;
            }
            // A break here the count never came for: back after a while.
            if (Time.time - brokeAt > 2f) Appear(kind, false);
            return;
        }
        if (Shown == kind)
        {
            if (kind == Kind.None) return;
        }
        else if (kind != Kind.None)
        {
            Appear(kind, fresh);
        }
        else
        {
            if (fresh && veins != null)
            {
                veins.FX.Break(this, Shown, giant ? Middle : transform.position + transform.up * 0.15f, transform.up);
            }
            Hide();
            Shown = Kind.None;
            return;
        }
        if (hereDamage <= damage) hereDamage = 0;
        int shown = Mathf.Max(damage, hereDamage);
        health = 1f - Mathf.Clamp01(shown / (float)Mathf.Max(1, HealthOf(kind)));
    }

    private void Appear(Kind kind, bool fresh)
    {
        Shown = kind;
        BrokeHere = false;
        hereDamage = 0;
        health = 1f;
        bool crystal = Kinds[(int)kind].crystal;
        if (giant)
        {
            if (mineralView != null) mineralView.enabled = true;
        }
        else
        {
            if (mineralView != null) mineralView.enabled = !crystal;
            if (crystalView != null) crystalView.enabled = crystal;
        }
        MeshRenderer view = giant ? mineralView : (crystal ? crystalView : mineralView);
        if (view != null && veins != null) view.sharedMaterial = veins.MaterialOf(kind);
        if (solid != null) solid.enabled = true;
        cracked = 0f;
        flash = 0f;
        crackFrom = false;
        squash = 0f;
        squashSpeed = 0f;
        tip = 0f;
        tipSpeed = 0f;
        crackAt = new Vector3(0f, 0.2f, 0f);
        grow = fresh ? 0f : 1f;
        Paint();
    }

    private void Hide()
    {
        if (mineralView != null) mineralView.enabled = false;
        if (crystalView != null) crystalView.enabled = false;
        if (solid != null) solid.enabled = false;
        hereDamage = 0;
    }

    // A pick's strike: shown here at once, counted by the veins. Whether it broke it here.
    public bool Struck(Vector3 at, Vector3 normal, int damage)
    {
        if (Shown == Kind.None || BrokeHere || veins == null) return false;
        if (Time.time - lastHit < 0.3f) return false;
        lastHit = Time.time;
        if (!Takes(damage))
        {
            Refused();
            return false;
        }
        HitsTaken++;
        int hp = HealthOf(Shown);
        hereDamage = Mathf.Max(hereDamage, Mathf.RoundToInt((1f - health) * hp)) + damage;
        if (hereDamage >= hp)
        {
            BrokeHere = true;
            brokeAt = Time.time;
            veins.FX.Break(this, Shown, at, normal);
            Hide();
        }
        else
        {
            health = 1f - hereDamage / (float)hp;
            Knocked(at, normal);
        }
        veins.Hit(node, damage, at, normal);
        return BrokeHere;
    }

    // Whether a hit this hard can mine what's here (the deep mines' ruby and sunstone want the ember pickaxe's).
    public bool Takes(int damage)
    {
        if (Shown == Kind.None) return true;
        return Kinds[(int)Shown].minHit <= damage;
    }

    private void Refused()
    {
        squashSpeed -= giant ? 0.198f : 1.65f;
        if (Time.time < refusedToldAt) return;
        refusedToldAt = Time.time + 4f;
        Look look = Kinds[(int)Shown];
        if (GillaHud.Instance != null)
        {
            string pick = string.IsNullOrEmpty(look.pickNeeded) ? "A BETTER PICKAXE" : look.pickNeeded;
            GillaHud.Instance.Alert(pick + " NEEDED", "TO MINE " + look.name.ToUpperInvariant(), 2.5f);
        }
    }

    // The next refused strike tells again at once.
    public static void TellAgain()
    {
        refusedToldAt = -100f;
    }

    // A strike shown: a flash, a squash and a tip away from it, a crack from where it landed, chips.
    public void Knocked(Vector3 at, Vector3 normal)
    {
        if (Shown == Kind.None || BrokeHere) return;
        float hard = giant ? 0.12f : 1f;
        flash = 0.3f;
        squashSpeed += hard * -5.5f;
        Vector3 axis = Vector3.Cross(normal, transform.up);
        if (axis.sqrMagnitude < 0.0001f) axis = transform.right;
        tipAxis = transform.InverseTransformDirection(axis.normalized);
        tipSpeed += hard * 180f;
        MeshRenderer v = View;
        if (!crackFrom && v != null)
        {
            crackAt = v.transform.InverseTransformPoint(at);
            crackFrom = true;
        }
        veins.FX.Hit(this, Shown, at, normal);
    }

    private MeshRenderer View
    {
        get
        {
            if (Shown == Kind.None) return null;
            if (giant) return mineralView;
            return Kinds[(int)Shown].crystal ? crystalView : mineralView;
        }
    }

    public int Worth
    {
        get { return veins != null ? veins.Worth(node) : 1; }
    }

    public int HealthOf(Kind kind)
    {
        if (kind == Kind.None || (int)kind >= Kinds.Length) return 1;
        return Worth * Kinds[(int)kind].health;
    }

    // Its collider out of the way (what it leaves is dropped where it stood).
    public void Unsolid()
    {
        if (solid != null) solid.enabled = false;
    }

    public Vector3 Middle
    {
        get { return giant ? middle : transform.position + transform.up * 0.18f; }
    }

    public float Reach
    {
        get { return giant ? reach : 0.25f; }
    }

    private void Update()
    {
        if (Shown == Kind.None || BrokeHere) return;
        float dt = Mathf.Min(Time.deltaTime, 0.1f);
        if (grow < 1f)
        {
            grow = Mathf.Min(1f, grow + dt / (giant ? 2.5f : 0.6f));
        }
        else if (flash <= 0f && squash == 0f && squashSpeed == 0f && tip == 0f && tipSpeed == 0f && cracked == 1f - health)
        {
            return;
        }
        flash = Mathf.Max(0f, flash - dt);
        if (dt > 0f)
        {
            float t = dt;
            do
            {
                float h = Mathf.Min(t, 1f / 120f);
                t -= 1f / 120f;
                squashSpeed += h * (squash * -380f + squashSpeed * -9f);
                tipSpeed += h * (tip * -300f + tipSpeed * -10f);
                squash += h * squashSpeed;
                tip += h * tipSpeed;
            }
            while (t > 0f);
        }
        if (squash > 0.35f || squash < -0.35f)
        {
            squash = Mathf.Clamp(squash, -0.35f, 0.35f);
            if (squash * squashSpeed > 0f) squashSpeed = 0f;
        }
        if (tip > 35f || tip < -35f)
        {
            tip = Mathf.Clamp(tip, -35f, 35f);
            if (tip * tipSpeed > 0f) tipSpeed = 0f;
        }
        if (Mathf.Abs(squash) < 0.001f && Mathf.Abs(squashSpeed) < 0.02f)
        {
            squash = 0f;
            squashSpeed = 0f;
        }
        if (Mathf.Abs(tip) < 0.05f && Mathf.Abs(tipSpeed) < 1f)
        {
            tip = 0f;
            tipSpeed = 0f;
        }
        cracked = Mathf.MoveTowards(cracked, 1f - health, dt * 4f);
        Paint();
    }

    private void Paint()
    {
        float g = 1f;
        if (grow < 1f)
        {
            float t = grow - 1f;
            g = 1f + 2.6f * t * t * t + 1.6f * t * t;
        }
        transform.localScale = new Vector3(size.x * g * (1f - 0.5f * squash), size.y * g * (1f + squash), size.z * g * (1f - 0.5f * squash));
        transform.localRotation = rest * Quaternion.AngleAxis(tip, tipAxis);
        MeshRenderer v = View;
        if (v == null) return;
        v.GetPropertyBlock(block);
        block.SetFloat(HealthId, 1f - cracked);
        block.SetFloat(FlashId, Mathf.Clamp01(flash * 4f) * (giant ? 0.4f : 1f));
        block.SetVector(CrackAtId, new Vector4(crackAt.x, crackAt.y, crackAt.z, 0f));
        v.SetPropertyBlock(block);
    }
}
