// ORIGINAL PROJECT ATTRIBUTION
// Project made by Tdiz (https://github.com/Tdiz-1). This notice must not be removed.
// Please preserve the original developer credits and attribution.
// This project contains substantial restoration, development,
// optimization, and implementation work by the credited developer.
// Future modifications and contributions should retain existing
// attribution and acknowledge the original work.

// Rebuilt from the decompiled build (GillaBackpack's ISIL: its methods' logic, order and constants).
// A backpack (Gilla_Item_Backpack, Gilla_Item_TacticalBackpack): a networked item that holds what's mined and
// more (GillaBackpack.Things: the crystal, the ores' nuggets in their sizes, diamonds, gold bars, scrap, eggs,
// traps, pickaxes, dynamite), up to `holds` of them, counted kind by kind (Inside) and seen inside it slot by
// slot. Drop one into its mouth (or let go of one over it) and it goes in; turn it upside down and they pour
// out again. Let go of it over your shoulder and it's on your back (it rides there, on everyone's screen);
// grip it there and it comes off. A recycler pays for what's in it too (PaysFor, ContentsBolts), a stash
// keeps what's in it. What's bought with PlayFab coins keeps its proof (Numbered: its purchase number and
// buyer) while it's in here, so it's still the buyer's when it pours out again.
// What's in it is its state authority's (Inside): someone else's things go in by RPC_PutIn (the thing must be
// live, of that kind, and not already taken in), and only count once the thing is gone from the room (Pending). What pours out while the room hasn't heard yet waits (Outgoing) until it has.
using System;
using System.Collections.Generic;
using System.Globalization;
using Fusion;
using UnityEngine;
using UnityEngine.XR;

[DefaultExecutionOrder(150)]
// RECOVERY: unsure — the build also implements IPublicFacingInterface (not in this project), left off.
public class GillaBackpack : NetworkBehaviour, IStateAuthorityChanged
{
    // A bought thing's proof while it's in the bag: its purchase number, the kind it is, and its buyer's
    // PlayFab id (hex, up to 16 digits, as two ints and its length).
    public struct Numbered
    {
        public int number;
        public int kind;
        public int length;
        public int high;
        public int low;

        public int What
        {
            get { return kind | (length << 8); }
        }

        public string Buyer
        {
            get
            {
                if (number <= 0) return "";
                ulong value = ((ulong)(uint)high << 32) | (uint)low;
                int digits = Mathf.Clamp(length, 1, 16);
                return value.ToString("X" + digits.ToString(CultureInfo.InvariantCulture), CultureInfo.InvariantCulture);
            }
        }

        public bool Same(in Numbered o)
        {
            if (number != o.number) return false;
            if (high != o.high) return false;
            if (low != o.low) return false;
            return length == o.length;
        }

        public static Numbered Of(int kind, int number, string buyer)
        {
            Numbered n = default;
            if (kind < 0 || number < 1 || string.IsNullOrEmpty(buyer) || buyer.Length > 16) return n;
            ulong value;
            if (!ulong.TryParse(buyer, NumberStyles.HexNumber, CultureInfo.InvariantCulture, out value)) return n;
            n.number = number;
            n.kind = kind;
            n.low = (int)(uint)value;
            n.high = (int)(uint)(value >> 32);
            n.length = buyer.Length;
            return n;
        }

        public static Numbered Of(int kind, GillaItem thing)
        {
            if (thing == null) return default;
            GillaItemNet net = thing.Net;
            if (net == null) return default;
            int number = net.ProofNumberNow;
            if (number <= 0) return default;
            return Of(kind, number, net.ProofBuyerNow);
        }
    }

    // Someone's thing on its way in: counted once it's gone from the room.
    private class Pending
    {
        public GillaItem thing;
        public GillaItemNet net;
        public NetworkId id;
        public int kind;
        public PlayerRef from;
        public float since;
        public int goneTick = -1;
        public float burnt;
        public Numbered own;
    }

    // One of yours put in someone else's bag: asked for again if the bag changes hands.
    private class Sent
    {
        public GillaItem thing;
        public int kind;
        public PlayerRef to;
    }

    // Poured out while the room hasn't heard yet: made once it has.
    private class Outgoing
    {
        public int kind;
        public float burnt;
        public int fromTick;
        public float wait;
        public int number;
        public Numbered own;
    }

    public GillaItem item;
    [Tooltip("The middle of its opening, its up out of it (GillaSetup: the model's Mouth).")]
    public Transform mouth;
    [Tooltip("How deep its inside goes under the mouth (m), and how far round the mouth's middle a crystal goes in (m).")]
    public float depth = 0.3f;
    [Tooltip("How deep its inside goes under the mouth (m), and how far round the mouth's middle a crystal goes in (m).")]
    public float mouthRadius = 0.12f;
    [Tooltip("How far over the mouth a crystal still goes in (m): one landing on its rim.")]
    public float overMouth = 0.08f;
    [Tooltip("The most it holds, all kinds together.")]
    public int holds = 20;
    [Tooltip("What's seen inside it: one more shown for each thing in it, each slot taking the look of what's in it (built as a crystal's).")]
    public GameObject[] shown = new GameObject[0];
    [Tooltip("How much room each of those has (m): from its middle to the bag's own surface, the nearest way out but its mouth (GillaSetup measures it, building it). What's seen there is made no bigger than fits in it.")]
    public float[] slotRoom = new float[0];
    [Tooltip("The biggest each thing can be seen in each slot (its mesh's scale): slot by slot, each of the things it takes in turn (Things); every point of it inside the bag's surface and under its mouth, turned as that slot is (GillaSetup measures it, building it). 0, or none: not measured, and slotRoom says.")]
    public float[] slotFit = new float[0];
    [Tooltip("Where it sits on your back, in the frame what's worn there is modelled in (CosmeticWearer.BackFrame): its back panel's middle (at the ape's own size, as the cosmetics there are: it moves out with a bigger ape), and its turn (degrees) from that frame.")]
    public Vector3 onBack = new Vector3(0f, 0.12f, -0.087f);
    [Tooltip("Where it sits on your back, in the frame what's worn there is modelled in (CosmeticWearer.BackFrame): its back panel's middle (at the ape's own size, as the cosmetics there are: it moves out with a bigger ape), and its turn (degrees) from that frame.")]
    public Vector3 onBackTurn = new Vector3(0f, 180f, 0f);
    [Tooltip("Over your shoulder, where letting go of it puts it on your back and gripping takes it off (OverYourShoulder), from your eyes (m, at your size): how far your hand can be from them, how far down, and how far ahead of them.")]
    public float shoulderReach = 0.6f;
    [Tooltip("Over your shoulder, where letting go of it puts it on your back and gripping takes it off (OverYourShoulder), from your eyes (m, at your size): how far your hand can be from them, how far down, and how far ahead of them.")]
    public float shoulderDown = 0.45f;
    [Tooltip("Over your shoulder, where letting go of it puts it on your back and gripping takes it off (OverYourShoulder), from your eyes (m, at your size): how far your hand can be from them, how far down, and how far ahead of them.")]
    public float shoulderAhead = 0.06f;
    [Tooltip("What a recycler pays for each crystal in it if the crystal's own item isn't among the director's kinds: it pays that item's own bolts (PaysFor). The shop's builder sets it to the crystal's (GillaSetup.ShopItems).")]
    public int crystalBolts = 30;
    public AudioClip[] wearSounds;
    public AudioClip[] putInSounds;
    public AudioClip[] pourSounds;

    [Networked]
    private PlayerRef Wearer { get; set; }

    [Networked, Capacity(48)]
    private NetworkArray<int> Inside => default;

    [Networked, Capacity(16)]
    private NetworkArray<float> Fuses => default;

    [Networked]
    private int PouredOut { get; set; }

    [Networked, Capacity(60)]
    private NetworkArray<int> NumberIs => default;

    [Networked, Capacity(60)]
    private NetworkArray<int> NumberWhat => default;

    [Networked, Capacity(60)]
    private NetworkArray<int> NumberHigh => default;

    [Networked, Capacity(60)]
    private NetworkArray<int> NumberLow => default;

    private static int nuggets;
    private static readonly (string label, string prefab, int bolts)[] Things;
    private static readonly int DynamiteKind;
    private static readonly int LitKind;
    private static readonly List<GillaBackpack> all;
    private static readonly Dictionary<GillaItem, float> poured;
    private static readonly Dictionary<string, GameObject> prefabs;
    private static readonly Dictionary<int, (Mesh, Material[], float)> looks;

    private bool worn;
    private readonly int[] inside;
    private int count;
    private readonly List<float> fuses = new List<float>();
    private readonly List<Numbered> numbers = new List<Numbered>();
    private bool numbersNew;
    private int stamp;
    private int shownStamp = -1;
    private int pourNext;
    private int pouredOut;
    private int heardFrom = -129;
    private int ownFrom;
    private float heardAt = -99f;
    private float recountAt;
    private readonly HashSet<int> counted = new HashSet<int>();
    private readonly List<GillaItem> spilled = new List<GillaItem>();
    private float pourTold = float.NaN;
    private int sellsFor;
    private int[] slotShows = new int[0];
    private Vector3[] slotHome = new Vector3[0];
    private Mesh crystalMesh;
    private Material[] crystalMaterials;
    private Vector3 crystalScale = Vector3.one; // RECOVERY: unsure — the build's .ctor copies a static Vector3 here (one, most likely)
    private float nextPour;
    private readonly bool[] hinted = new bool[2];
    private static bool[] needNumbers;
    private readonly List<Pending> pending = new List<Pending>();
    private readonly List<Sent> sent = new List<Sent>();
    private static readonly int[] paysFor;
    private readonly Dictionary<GillaItem, float> letGoIn = new Dictionary<GillaItem, float>();
    private readonly List<GillaItem> letGoDone = new List<GillaItem>();
    private readonly HashSet<GillaItem> handedIn = new HashSet<GillaItem>();
    private readonly List<Outgoing> outgoing = new List<Outgoing>();

    static GillaBackpack()
    {
        Things = MakeThings();
        DynamiteKind = Array.FindIndex(Things, t => t.label == "DYNAMITE");
        LitKind = Array.FindIndex(Things, t => t.label == "LIT DYNAMITE");
        all = new List<GillaBackpack>();
        poured = new Dictionary<GillaItem, float>();
        prefabs = new Dictionary<string, GameObject>();
        looks = new Dictionary<int, (Mesh, Material[], float)>();
        paysFor = NotKnown();
    }

    public GillaBackpack()
    {
        inside = new int[Things.Length];
    }

    // What it takes: the crystal, the ores' nuggets (each kind in its sizes), then the rest.
    private static (string label, string prefab, int bolts)[] MakeThings()
    {
        List<(string label, string prefab, int bolts)> list = new List<(string, string, int)>();
        list.Add(("CRYSTAL", "Gilla_Item_Crystal", -1));
        string[] sizeWords = new string[] { "SMALL ", "", "BIG " };
        // RECOVERY: unsure — the build walks a fixed list of 7 ore kinds (Copper, Silver, Gold, Cyanite, Emerald and two
        // newer ones this project's GillaOre.Kind lacks); here: every non-crystal kind this project's GillaOre has.
        GillaOre.Look[] kinds = GillaOre.Kinds;
        for (int k = 1; k < kinds.Length; k++)
        {
            GillaOre.Look look = kinds[k];
            if (look.crystal || string.IsNullOrEmpty(look.name) || look.bolts == null) continue;
            for (int s = 0; s < look.bolts.Length && s < GillaOre.Sizes.Length && s < sizeWords.Length; s++)
            {
                list.Add((sizeWords[s] + look.name.ToUpperInvariant(), "Gilla_Item_Ore" + look.name + GillaOre.Sizes[s], look.bolts[s]));
            }
        }
        nuggets = list.Count;
        list.Add(("DIAMOND", "Gilla_Item_Diamond", 0));
        list.Add(("GOLD BAR", "Gilla_Item_GoldBar", 0));
        list.Add(("BIG BOLT", "Gilla_Item_ScrapBolt", 0));
        list.Add(("RUSTY COG", "Gilla_Item_ScrapGear", 0));
        list.Add(("SCRAP PLATE", "Gilla_Item_ScrapPlate", 0));
        list.Add(("TABLET", "Gilla_Item_Tablet", 0));
        list.Add(("EGG", "Gilla_Item_Egg", 0));
        list.Add(("BEAR TRAP", "Gilla_Item_BearTrap", 0));
        list.Add(("WOOD PICKAXE", "Gilla_Item_WoodPickaxe", 0));
        list.Add(("METAL PICKAXE", "Gilla_Item_MetalPickaxe", 0));
        list.Add(("OBSIDIAN PICKAXE", "Gilla_Item_ObsidianPickaxe", 0));
        list.Add(("EMBER PICKAXE", "Gilla_Item_EmberPickaxe", 0));
        list.Add(("DYNAMITE", "Gilla_Item_Dynamite", 0));
        list.Add(("LIT DYNAMITE", "Gilla_Item_Dynamite", 0));
        return list.ToArray();
    }

    public static int ThingCount
    {
        get { return Things.Length; }
    }

    public static string ThingPrefab(int thing)
    {
        if (thing < 0 || thing >= Things.Length) return null;
        return Things[thing].prefab;
    }

    public static int ThingOf(GillaItem thing)
    {
        if (thing == null) return -1;
        if (thing.OwnerOnly || thing.StaffOnly || thing.Bound) return -1;
        string label = thing.label;
        if (label == "DYNAMITE")
        {
            GillaDynamite d;
            if (thing.TryGetComponent<GillaDynamite>(out d) && d != null)
            {
                if (d.IsBlown) return -1;
                if (d.IsLit) label = "LIT DYNAMITE";
            }
        }
        for (int i = 0; i < Things.Length; i++)
        {
            if (label == Things[i].label) return i;
        }
        return -1;
    }

    public static bool Takes(GillaItem thing)
    {
        return ThingOf(thing) >= 0;
    }

    public static bool IsNugget(GillaItem thing)
    {
        int k = ThingOf(thing);
        if (k < 0) return false;
        return k < nuggets;
    }

    public static bool CarriedBy(PlayerRef player)
    {
        foreach (GillaBackpack bag in all)
        {
            if (bag == null || !bag.Live) continue;
            NetworkObject o = bag.Object;
            if (o == null) continue;
            PlayerRef owner = o.StateAuthority;
            if (owner == PlayerRef.None) continue;
            if (owner == player) return true;
        }
        return false;
    }

    // Which ore kind (GillaOre.Kinds) a thing is a nugget of, or 0.
    public static int OreOf(int thing)
    {
        if (thing < 0 || thing >= Things.Length) return 0;
        string prefab = Things[thing].prefab;
        GillaOre.Look[] kinds = GillaOre.Kinds;
        for (int i = 1; i < kinds.Length; i++)
        {
            if (!kinds[i].crystal)
            {
                if (prefab != null && prefab.StartsWith("Gilla_Item_Ore" + kinds[i].name, StringComparison.Ordinal)) return i;
            }
            else if (prefab == "Gilla_Item_Crystal")
            {
                return i;
            }
        }
        return 0;
    }

    private bool Live
    {
        get { return Object != null && Object.IsValid && Runner != null && Runner.IsRunning; }
    }

    private bool Yours
    {
        get
        {
            if (!Live) return true;
            return Object.HasStateAuthority;
        }
    }

    public static IReadOnlyList<GillaBackpack> All
    {
        get { return all; }
    }

    public static bool WornByYou
    {
        get
        {
            foreach (GillaBackpack bag in all)
            {
                if (bag != null && bag.worn) return true;
            }
            return false;
        }
    }

    public bool AnotherOnYourBack
    {
        get
        {
            foreach (GillaBackpack bag in all)
            {
                if (bag != null && bag != this && bag.worn) return true;
            }
            return false;
        }
    }

    public static bool WornBy(PlayerRef player)
    {
        if (player == PlayerRef.None) return false;
        foreach (GillaBackpack bag in all)
        {
            if (bag == null || !bag.Live) continue;
            if (bag.Wearer == player) return true;
        }
        return false;
    }

    public bool OnABack
    {
        get
        {
            if (worn) return true;
            if (!Live) return false;
            return Wearer != PlayerRef.None;
        }
    }

    public int Count
    {
        get { return count; }
    }

    public int CountOf(int k)
    {
        if (k < 0 || k >= inside.Length) return 0;
        return inside[k];
    }

    // The i-th thing in it, kind by kind.
    public int ThingAt(int i)
    {
        for (int k = 0; k < inside.Length; k++)
        {
            if (i < inside[k]) return k;
            i -= inside[k];
        }
        return -1;
    }

    public string LabelAt(int i)
    {
        int k = ThingAt(i);
        if (k < 0) return null;
        return Things[k].label;
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void Hook()
    {
        GillaHands.LettingGo = LetGo;
        GillaHands.Reaching = Reaching;
        poured.Clear();
        if (paysFor != null)
        {
            for (int i = 0; i < paysFor.Length; i++) paysFor[i] = -1;
        }
    }

    private void Awake()
    {
        if (item == null) item = GetComponent<GillaItem>();
        if (item != null) sellsFor = item.coins;
        if (holds >= 999) holds = 999;
        holds = Mathf.Max(0, holds);
        // RECOVERY: unsure — the build calls Added(0) here under a test-only flag this project has no match for; left out.
        if (Things.Length >= 49)
        {
            Debug.LogError(string.Format("[GillaBackpack] it takes {0} kinds of thing and the network has room for {1} (Kinds)", Things.Length, 48));
        }
        int n = shown != null ? shown.Length : 0;
        slotShows = new int[n];
        for (int i = 0; i < slotShows.Length; i++) slotShows[i] = -1;
        slotHome = new Vector3[n];
        for (int i = 0; i < n; i++)
        {
            if (shown[i] == null) continue;
            slotHome[i] = shown[i].transform.localPosition;
            // RECOVERY: unsure — the crystal's look (what Look falls back to) is taken from the first slot here.
            if (crystalMesh == null)
            {
                MeshFilter mf;
                Renderer r;
                if (shown[i].TryGetComponent<MeshFilter>(out mf)) crystalMesh = mf.sharedMesh;
                if (shown[i].TryGetComponent<Renderer>(out r)) crystalMaterials = r.sharedMaterials;
                crystalScale = shown[i].transform.localScale;
            }
        }
    }

    private void OnEnable()
    {
        all.Add(this);
        Application.onBeforeRender += Glue;
    }

    private void OnDisable()
    {
        all.Remove(this);
        Application.onBeforeRender -= Glue;
    }

    public override void Spawned()
    {
        if (Object.HasStateAuthority && pouredOut == 0)
        {
            pouredOut = UnityEngine.Random.Range(1, 1 << 30);
        }
        FromNetwork();
    }

    public void StateAuthorityChanged()
    {
        if (Object != null && Object.HasStateAuthority)
        {
            FromNetwork();
            StartRecount();
            return;
        }
        heardFrom = int.MaxValue;
        counted.Clear();
        if (worn) TakenOff();
        HandOver();
    }

    // This headset's not the bag's any more: what it poured that the room hasn't made yet either stays in
    // the bag (the room still has it in) or tips out now (the room had it out already).
    private void HandOver()
    {
        if (outgoing.Count == 0) return;
        int[] waiting = new int[inside.Length];
        foreach (Outgoing o in outgoing)
        {
            if (o.kind >= 0 && o.kind < waiting.Length) waiting[o.kind]++;
        }
        int[] outAlready = new int[inside.Length];
        for (int k = 0; k < waiting.Length && k < 48; k++)
        {
            if (waiting[k] < 1) continue;
            int roomHas = Inside[k];
            outAlready[k] = Mathf.Clamp(inside[k] + waiting[k] - roomHas, 0, waiting[k]);
        }
        int stayed = 0;
        int tipped = 0;
        foreach (Outgoing o in outgoing)
        {
            if (o.kind < 0 || o.kind >= outAlready.Length || outAlready[o.kind] < 1 || RoomHasIn(in o.own))
            {
                stayed++;
                continue;
            }
            outAlready[o.kind]--;
            FallOut(o.kind, o.burnt, o.number, o.own);
            tipped++;
        }
        outgoing.Clear();
        if (stayed >= 1)
        {
            Debug.LogWarning(string.Format("[GillaBackpack] another player took this backpack over before the room heard {0} fell out of it: they stay in it", stayed));
        }
        if (tipped >= 1)
        {
            Debug.Log(string.Format("[GillaBackpack] {0} tipped out as it was taken over: the room had them out of it already", tipped));
        }
    }

    // What's in it, as the room has it.
    private void FromNetwork()
    {
        int total = 0;
        for (int k = 0; k < inside.Length && k < 48; k++)
        {
            int n = Inside[k];
            n = Mathf.Clamp(n, 0, Mathf.Max(0, 999 - total));
            inside[k] = n;
            total += n;
        }
        if (count != total)
        {
            count = total;
            stamp++;
        }
        fuses.Clear();
        int lit = LitKind >= 0 && LitKind < inside.Length ? inside[LitKind] : 0;
        for (int i = 0; i < 16 && i < lit; i++)
        {
            fuses.Add(Fuses[i]);
        }
        pouredOut = PouredOut;
        NumbersFromNetwork();
    }

    private Numbered NetworkNumber(int i)
    {
        int what = NumberWhat[i];
        Numbered n = default;
        n.kind = what & 255;
        n.length = (what >> 8) & 31;
        n.number = NumberIs[i];
        n.high = NumberHigh[i];
        n.low = NumberLow[i];
        return n;
    }

    private void NumbersFromNetwork()
    {
        int n = 0;
        for (int i = 0; i < 60; i++)
        {
            if (NumberIs[i] <= 0) break;
            Numbered x = NetworkNumber(i);
            if (n < numbers.Count)
            {
                if (!numbers[n].Same(in x) || numbers[n].kind != x.kind)
                {
                    numbers[n] = x;
                }
            }
            else
            {
                numbers.Add(x);
            }
            n++;
        }
        if (numbers.Count > n)
        {
            numbers.RemoveRange(n, numbers.Count - n);
        }
        numbersNew = false;
    }

    private bool RoomHasIn(in Numbered own)
    {
        if (own.number < 1) return false;
        for (int i = 0; i < 60; i++)
        {
            if (NumberIs[i] <= 0) continue;
            Numbered x = NetworkNumber(i);
            if (x.Same(in own)) return true;
        }
        return false;
    }

    private void NumbersToNetwork()
    {
        if (!numbersNew) return;
        numbersNew = false;
        for (int i = 0; i < 60; i++)
        {
            if (i < numbers.Count)
            {
                Numbered x = numbers[i];
                if (NumberIs[i] != x.number) NumberIs.Set(i, x.number);
                if (NumberWhat[i] != x.What) NumberWhat.Set(i, x.What);
                if (NumberHigh[i] != x.high) NumberHigh.Set(i, x.high);
                if (NumberLow[i] != x.low) NumberLow.Set(i, x.low);
            }
            else if (NumberIs[i] != 0)
            {
                NumberIs.Set(i, 0);
                NumberWhat.Set(i, 0);
                NumberHigh.Set(i, 0);
                NumberLow.Set(i, 0);
            }
        }
    }

    public override void Despawned(NetworkRunner runner, bool hasState)
    {
        numbers.Clear();
    }

    private Numbered TakeNumber(int kind)
    {
        for (int i = numbers.Count - 1; i >= 0; i--)
        {
            if (numbers[i].kind != kind) continue;
            Numbered x = numbers[i];
            numbers.RemoveAt(i);
            numbersNew = true;
            return x;
        }
        return default;
    }

    private void PutNumber(int kind, Numbered own)
    {
        if (own.number < 1) return;
        if (numbers.Count > 59) return;
        own.kind = kind;
        numbers.Add(own);
        numbersNew = true;
    }

    // Whether a kind is one bought with coins (its proof travels with it).
    private static bool NeedsNumber(int kind)
    {
        if (needNumbers == null)
        {
            needNumbers = new bool[Things.Length];
            for (int i = 0; i < Things.Length; i++)
            {
                needNumbers[i] = GillaBoltShop.NumberedKindOf(Things[i].label) != null;
            }
        }
        if (kind < 0 || kind >= needNumbers.Length) return false;
        return needNumbers[kind];
    }

    private bool RoomFor(GillaItem thing)
    {
        if (Filling >= holds) return false;
        if (!NeedsNumber(ThingOf(thing))) return true;
        int n = numbers.Count;
        foreach (Pending p in pending)
        {
            if (p != null && p.own.number >= 1) n++;
        }
        return n < 60;
    }

    public bool LitInside
    {
        get { return LitKind >= 0 && LitKind < inside.Length && inside[LitKind] > 0; }
    }

    // Whether every bought thing in it is the player's own (its proof says it's theirs).
    public bool NumbersAll(string player)
    {
        for (int k = 0; k < inside.Length; k++)
        {
            if (inside[k] < 1 || !NeedsNumber(k)) continue;
            int theirs = 0;
            foreach (Numbered x in numbers)
            {
                if (x.kind == k && string.Equals(x.Buyer, player, StringComparison.OrdinalIgnoreCase)) theirs++;
            }
            if (theirs < inside[k]) return false;
        }
        return true;
    }

    public void NumbersOf(string player, List<int> into)
    {
        if (into == null) return;
        foreach (Numbered x in numbers)
        {
            if (string.Equals(x.Buyer, player, StringComparison.OrdinalIgnoreCase)) into.Add(x.number);
        }
    }

    // Just taken over: what the last one poured that's lying in the room, and the room still has in it,
    // comes out of it (for a few seconds).
    private void StartRecount()
    {
        heardFrom = pouredOut;
        ownFrom = int.MaxValue;
        counted.Clear();
        heardAt = Time.unscaledTime;
        recountAt = 0f;
        RecountPoured();
    }

    private void RecountPoured()
    {
        if (heardFrom == int.MaxValue) return;
        if (!Live || !Object.HasStateAuthority) return;
        if (Time.unscaledTime - heardAt > 5f)
        {
            heardFrom = int.MaxValue;
            counted.Clear();
            return;
        }
        if (Time.unscaledTime < recountAt) return;
        recountAt = Time.unscaledTime + 0.5f;
        // RECOVERY: unsure — the build's body past here didn't decompile; rebuilt: each item lying in the room that
        // says it was poured out of this bag after the room last heard (and before this headset poured any) comes out.
        NetworkId here = Object.Id;
        int taken = 0;
        foreach (GillaItem it in GillaItem.All)
        {
            if (it == null || it.Net == null || !it.Net.Live) continue;
            int number;
            int kind;
            if (!it.Net.PouredOutOf(here, out number, out kind)) continue;
            if (number <= heardFrom || number >= ownFrom) continue;
            if (!counted.Add(number)) continue;
            if (TakeOutFor(kind, Numbered.Of(kind, it))) taken++;
        }
        if (taken >= 1)
        {
            Debug.Log(string.Format("[GillaBackpack] {0} lying in the room were poured out of it, and the room still had them in it: taken out", taken));
        }
    }

    private bool TakeOutFor(int kind, Numbered own = default)
    {
        if (kind < 0 || kind >= inside.Length || inside[kind] <= 0) return false;
        inside[kind]--;
        count--;
        stamp++;
        if (kind == LitKind) TakeFuse();
        if (own.number >= 1)
        {
            int i = numbers.FindIndex(o => o.number == own.number && o.high == own.high && o.low == own.low && o.length == own.length);
            if (i >= 0)
            {
                numbers.RemoveAt(i);
                numbersNew = true;
            }
        }
        return true;
    }

    public override void FixedUpdateNetwork()
    {
        if (!Object.HasStateAuthority) return;
        Wearer = worn ? Runner.LocalPlayer : PlayerRef.None;
        for (int k = 0; k < 48; k++)
        {
            int n = k < inside.Length ? inside[k] : 0;
            if (Inside[k] != n) Inside.Set(k, n);
        }
        for (int i = 0; i < 16; i++)
        {
            float f = i < fuses.Count ? fuses[i] : 0f;
            if (Fuses[i] != f) Fuses.Set(i, f);
        }
        if (PouredOut != pouredOut) PouredOut = pouredOut;
        NumbersToNetwork();
    }

    // Letting go of something: a bag over your shoulder goes on your back; a thing over a bag's mouth goes in.
    // RECOVERY: kept for project callers (not in build) — internal (the build's is private): GillaHands.LettingGo.
    internal static bool LetGo(GillaItem thing, Vector3 hand, Vector3 velocity)
    {
        if (thing == null || thing.Swallowed || thing.Gone) return false;
        GillaBackpack self;
        if (thing.TryGetComponent<GillaBackpack>(out self) && self != null)
        {
            if (!self.Yours || self.AnotherOnYourBack || !self.OverYourShoulder(hand)) return false;
            self.Wear();
            return true;
        }
        if (!Takes(thing)) return false;
        foreach (GillaBackpack bag in all)
        {
            if (bag == null || bag.item == null) continue;
            if (bag.Pouring) continue;
            if (!bag.RoomFor(thing)) continue;
            if (!bag.Over(hand, 0.07f)) continue;
            thing.Release(Vector3.zero, Vector3.zero);
            if (thing.Mine)
            {
                bag.PutIn(thing);
            }
            else
            {
                bag.letGoIn[thing] = Time.time;
            }
            return true;
        }
        return false;
    }

    // A hand closing on nothing over your shoulder takes the bag off your back.
    // RECOVERY: kept for project callers (not in build) — internal (the build's is private): GillaHands.Reaching's initializer.
    internal static GillaItem Reaching(int hand, Vector3 at)
    {
        foreach (GillaBackpack bag in all)
        {
            if (bag == null || !bag.worn || !bag.Yours) continue;
            if (bag.item == null || bag.item.Hand >= 0) continue;
            if (bag.OverYourShoulder(at)) return bag.item;
        }
        return null;
    }

    public bool OverYourShoulder(Vector3 hand)
    {
        Camera cam = Camera.main;
        if (cam == null) return false;
        Transform eyes = cam.transform;
        Vector3 flat = Vector3.ProjectOnPlane(eyes.forward, Vector3.up);
        if (flat.sqrMagnitude < 0.0001f) flat = Vector3.ProjectOnPlane(eyes.up, Vector3.up);
        if (flat.sqrMagnitude < 0.0001f) return false;
        flat.Normalize();
        float s = Size();
        Vector3 d = hand - eyes.position;
        if (d.sqrMagnitude >= Sq(shoulderReach * s)) return false;
        if (Vector3.Dot(flat, d) >= shoulderAhead * s) return false;
        return d.y > -shoulderDown * s;
    }

    public static bool IsCrystal(GillaItem thing)
    {
        if (thing == null) return false;
        return thing.label == "CRYSTAL";
    }

    // A point behind your head (down and behind it, at your size).
    public static Vector3? BackPoint(float down = 0.15f, float behind = 0.2f)
    {
        Camera cam = Camera.main;
        if (cam == null) return null;
        Transform eyes = cam.transform;
        Vector3 flat = Vector3.ProjectOnPlane(eyes.forward, Vector3.up);
        if (flat.sqrMagnitude < 0.0001f) flat = Vector3.ProjectOnPlane(eyes.up, Vector3.up);
        if (flat.sqrMagnitude < 0.0001f) flat = Vector3.forward;
        flat.Normalize();
        float s = Size();
        return eyes.position + Vector3.up * (-down * s) - flat * (behind * s);
    }

    private static float Size()
    {
        GorillaLocomotion.Player gt = GorillaLocomotion.Player.Instance;
        if (gt == null) return 1f;
        // RECOVERY: unsure — which axis of the player's scale, and whether out-of-range is clamped or ignored.
        return Mathf.Clamp(gt.transform.lossyScale.y, 0.05f, 20f);
    }

    private static float Sq(float x)
    {
        return x * x;
    }

    public void Wear()
    {
        if (!Yours || AnotherOnYourBack) return;
        if (item.Hand >= 0) GillaHands.Drop(item);
        item.Release(Vector3.zero, Vector3.zero);
        worn = true;
        item.Worn = true;
        if (item.Body != null) item.Body.isKinematic = true;
        Solid(false);
        Ride();
        Sfx.Play(wearSounds, transform.position, 0.6f, 0.95f, 1.05f);
        Buzz(XRNode.LeftHand, 0.4f, 0.06f);
        Buzz(XRNode.RightHand, 0.4f, 0.06f);
    }

    private void TakenOff()
    {
        worn = false;
        item.Worn = false;
        if (item.Hand >= 0) return;
        Solid(true);
        if (item.Body != null)
        {
            item.Body.isKinematic = Live && !Object.HasStateAuthority;
        }
    }

    private void Solid(bool on)
    {
        Collider[] cs = item.Colliders;
        if (cs == null) return;
        for (int i = 0; i < cs.Length; i++)
        {
            if (cs[i] != null) cs[i].enabled = on;
        }
    }

    private void Ride()
    {
        Vector3 at;
        Quaternion turn;
        float scale;
        if (!YourBack(out at, out turn, out scale)) return;
        transform.SetPositionAndRotation(at + turn * (onBack * scale), turn * Quaternion.Euler(onBackTurn));
    }

    // Where your back is: your own ape's back frame, or (none) behind your head.
    private bool YourBack(out Vector3 at, out Quaternion turn, out float scale)
    {
        NetworkBootstrap boot = NetworkBootstrap.Instance;
        if (boot != null && boot.tearing != null)
        {
            Dismemberment[] copies = boot.tearing.copies;
            if (copies != null)
            {
                for (int i = 0; i < copies.Length; i++)
                {
                    if (copies[i] == null) continue;
                    CosmeticWearer w;
                    if (!copies[i].TryGetComponent<CosmeticWearer>(out w) || w == null) continue;
                    if (!w.local || w.skinOnly) continue;
                    if (w.BackFrame(out at, out turn, out scale)) return true;
                }
            }
        }
        scale = 0f;
        Vector3? back = BackPoint(0.3f, 0.02f);
        at = back.HasValue ? back.Value : transform.position;
        Camera cam = Camera.main;
        Vector3 f = cam != null ? cam.transform.forward : transform.forward;
        Vector3 flat = Vector3.ProjectOnPlane(f, Vector3.up);
        if (flat.sqrMagnitude <= 0.0001f) flat = Vector3.ProjectOnPlane(transform.forward, Vector3.up);
        if (flat.sqrMagnitude <= 0.0001f) flat = Vector3.forward;
        turn = Quaternion.LookRotation(flat, Vector3.up);
        return true; // RECOVERY: unsure — the build's return here didn't decompile
    }

    // On someone else's back (as the room has it): it sits on their ape's back, every frame before it's drawn.
    private void Glue()
    {
        if (!Live || Object.HasStateAuthority) return;
        if (Wearer == PlayerRef.None) return;
        NetworkApe ape = NetworkApe.Find(Wearer);
        if (ape == null) return;
        CosmeticWearer w = ape.Wearer;
        if (w == null) return;
        Vector3 at;
        Quaternion turn;
        float scale;
        if (!w.BackFrame(out at, out turn, out scale)) return;
        transform.SetPositionAndRotation(at + turn * (onBack * scale), turn * Quaternion.Euler(onBackTurn));
    }

    private void LateUpdate()
    {
        if (item == null) return;
        if (item.Net != null && item.Net.WasLive && !Live) return;
        if (worn && item.Hand >= 0) TakenOff();
        if (worn) Ride();
        if (Live && !Object.HasStateAuthority)
        {
            FromNetwork();
        }
        if (Yours) Hint();
        bool back = OnABack;
        if (Live && !Object.HasStateAuthority && item.Hand < 0)
        {
            Collider[] cs = item.Colliders;
            if (cs != null && cs.Length > 0 && cs[0] != null && cs[0].enabled == back)
            {
                Solid(!back);
            }
        }
        Show();
        if (sellsFor >= 0)
        {
            item.coins = ContentsBolts() + sellsFor;
        }
        SendAgain();
        ConfirmPending();
        RecountPoured();
        TakeThings();
        SendOut();
        if (Yours) Pour();
    }

    private int Filling
    {
        get { return pending.Count + count; }
    }

    public bool Settling
    {
        get { return pending.Count > 0 || outgoing.Count > 0; }
    }

    // Someone's thing on its way in: it counts once it's gone from the room.
    private void Wait(GillaItem thing, int kind, PlayerRef from)
    {
        GillaItemNet net = thing != null ? thing.Net : null;
        if (thing == null || net == null || !net.Live)
        {
            TakeIn(kind, BurntOf(thing), Numbered.Of(kind, thing));
            return;
        }
        NetworkId id = net.Object.Id;
        foreach (Pending p in pending)
        {
            if (p != null && p.id == id) return;
        }
        Pending w = new Pending();
        w.thing = thing;
        w.net = net;
        w.id = id;
        w.kind = kind;
        w.from = from;
        w.since = Time.unscaledTime;
        w.burnt = BurntOf(thing);
        w.own = Numbered.Of(kind, thing);
        pending.Add(w);
        stamp++;
    }

    // What you put in someone else's bag: asked for again of whoever has the bag now.
    private void SendAgain()
    {
        if (sent.Count == 0) return;
        if (!Live)
        {
            sent.Clear();
            return;
        }
        PlayerRef owner = Object.StateAuthority;
        for (int i = sent.Count - 1; i >= 0; i--)
        {
            Sent s = sent[i];
            if (s.thing == null || s.thing.Net == null || !s.thing.Net.Live || !s.thing.Mine)
            {
                sent.RemoveAt(i);
                continue;
            }
            if (owner == PlayerRef.None || owner == s.to) continue;
            s.to = owner;
            if (Object.HasStateAuthority)
            {
                sent.RemoveAt(i);
                Wait(s.thing, s.kind, owner);
                continue;
            }
            RPC_PutIn((byte)s.kind, s.thing.Net.Object.Id);
        }
    }

    // Things on their way in: counted once gone from the room (and the room's sure of it), dropped if they
    // stay (someone else took them, they never left).
    private void ConfirmPending()
    {
        if (pending.Count == 0) return;
        if (!Live || !Object.HasStateAuthority || Runner == null || !Runner.IsRunning)
        {
            Debug.LogWarning(string.Format("[GillaBackpack] {0} on their way in dropped: this backpack isn't this headset's any more", pending.Count));
            pending.Clear();
            stamp++;
            return;
        }
        bool cameBack = RoomWord.CameBack(Runner);
        for (int i = pending.Count - 1; i >= 0; i--)
        {
            Pending p = pending[i];
            if (cameBack && p.goneTick >= 0)
            {
                p.goneTick = Runner.LatestServerTick.Raw;
            }
            bool gone = p.net == null || !p.net.Live || p.net.GoneInRoom;
            if (gone)
            {
                if (p.goneTick < 0)
                {
                    p.goneTick = Runner.LatestServerTick.Raw;
                    continue;
                }
                if ((Runner.LatestServerTick.Raw - p.goneTick) * Runner.DeltaTime < 1.5f) continue;
                pending.RemoveAt(i);
                stamp++;
                NetworkObject still;
                if (Runner.TryFindObject(p.id, out still) && still != null)
                {
                    Debug.LogWarning("[GillaBackpack] " + Things[p.kind].label + " not put in: it's still in the room");
                }
                else
                {
                    TakeIn(p.kind, p.burnt, p.own);
                }
                continue;
            }
            p.goneTick = -1;
            string why = null;
            PlayerRef holder = p.net.Object != null ? p.net.Object.StateAuthority : PlayerRef.None;
            if (holder != p.from)
            {
                why = "another player took it over before it was out of the room";
            }
            else if (p.net.HeldBy != PlayerRef.None)
            {
                why = "another player took it over before it was out of the room";
            }
            else if (Time.unscaledTime - p.since >= 8f)
            {
                why = "it never left the room";
            }
            if (why == null) continue;
            Debug.LogWarning("[GillaBackpack] " + Things[p.kind].label + " not put in: " + why);
            if (p.thing != null && p.from == Runner.LocalPlayer)
            {
                p.thing.Unstashed();
            }
            pending.RemoveAt(i);
            stamp++;
        }
    }

    private int ContentsBolts()
    {
        int sum = 0;
        for (int k = 0; k < inside.Length; k++)
        {
            if (inside[k] < 1) continue;
            sum += PaysFor(k) * inside[k];
        }
        return sum;
    }

    // What a recycler pays for one of a kind: its item's own coins (a recycled, unkept item), else its bolts
    // (the crystal: crystalBolts).
    private int PaysFor(int k)
    {
        if (k < 0 || k >= paysFor.Length) return 0;
        if (paysFor[k] >= 0) return paysFor[k];
        int pays;
        GameObject prefab = PrefabOf(Things[k].prefab);
        GillaItem gi;
        if (prefab != null && prefab.TryGetComponent<GillaItem>(out gi) && gi.recycles && !gi.keeps)
        {
            pays = gi.coins;
        }
        else if (Things[k].bolts < 0)
        {
            pays = crystalBolts;
        }
        else
        {
            pays = Things[k].bolts;
        }
        paysFor[k] = pays;
        return pays;
    }

    private static int[] NotKnown()
    {
        int[] a = new int[Things.Length];
        for (int i = 0; i < a.Length; i++) a[i] = -1;
        return a;
    }

    // Holding your bag over your shoulder: a buzz, once, to say letting go puts it on your back.
    private void Hint()
    {
        for (int h = 0; h < 2; h++)
        {
            bool now = false;
            if (item != null && item.Hand == h && !AnotherOnYourBack && !worn && GillaHands.Holding(h) == item)
            {
                now = OverYourShoulder(GillaHands.HandPoint(h));
            }
            if (now && !hinted[h])
            {
                Buzz(h == 0 ? XRNode.LeftHand : XRNode.RightHand, 0.2f, 0.03f);
            }
            hinted[h] = now;
        }
    }

    private bool Over(Vector3 p, float more)
    {
        if (mouth == null) return false;
        Vector3 up = mouth.up;
        Vector3 d = p - mouth.position;
        float h = Vector3.Dot(d, up);
        if (h < -depth) return false;
        if (h > overMouth + more) return false;
        Vector3 across = d - up * h;
        return across.sqrMagnitude < Sq(mouthRadius + more);
    }

    private bool Open
    {
        get
        {
            if (mouth == null) return false;
            return Vector3.Dot(mouth.up, Vector3.up) > 0.3f;
        }
    }

    private bool Pouring
    {
        get
        {
            if (mouth == null) return false;
            return Vector3.Dot(mouth.up, Vector3.up) <= -0.25f;
        }
    }

    // Things lying in its open mouth go in: yours now, someone else's asked of them (BagWants).
    private void TakeThings()
    {
        if (letGoIn.Count >= 1) TakeLetGo();
        if (!Open || Filling >= holds) return;
        if (item == null || item.Swallowed || item.Gone) return;
        int asked = 0;
        foreach (GillaItem t in GillaItem.All)
        {
            if (!Takes(t)) continue;
            if (t.Hand >= 0 || t.Gone || t.Swallowed || t.Worn) continue;
            if (t.Mine)
            {
                float at;
                if (poured.TryGetValue(t, out at) && Time.time - at < 1f) continue;
            }
            float reach;
            Vector3 middle = Middle(t, out reach);
            if (!InMouth(middle, reach)) continue;
            if (!RoomFor(t)) continue;
            if (t.Mine)
            {
                PutIn(t);
                if (Filling >= holds) return;
                continue;
            }
            // RECOVERY: unsure — the build's held/worn test here: asks only while you hold or wear it.
            if (!Yours || (item.Hand < 0 && !worn)) continue;
            if (t.ThrowWaits || t.HeldByOther || t.InAStash) continue;
            if (asked > 2) continue;
            if (Filling + asked >= holds) continue;
            if (t.Net == null) continue;
            asked++;
            t.Net.BagWants();
        }
    }

    // Someone else's things let go over it: in once they're yours (9 s at most).
    private void TakeLetGo()
    {
        letGoDone.Clear();
        foreach (KeyValuePair<GillaItem, float> kv in letGoIn)
        {
            GillaItem t = kv.Key;
            if (t == null || t.Gone || t.Swallowed || t.Hand >= 0 || Time.time - kv.Value > 9f)
            {
                letGoDone.Add(t);
                continue;
            }
            if (!t.Mine) continue;
            letGoDone.Add(t);
            if (item != null && !item.Swallowed && !item.Gone && !Pouring && RoomFor(t))
            {
                PutIn(t);
            }
        }
        foreach (GillaItem t in letGoDone)
        {
            letGoIn.Remove(t);
        }
    }

    private bool InMouth(Vector3 p, float reach)
    {
        if (mouth == null) return false;
        Vector3 up = mouth.up;
        Vector3 d = p - mouth.position;
        float h = Vector3.Dot(d, up);
        if (h < -depth) return false;
        if (h > overMouth + reach) return false;
        Vector3 across = d - up * h;
        return across.magnitude < mouthRadius + reach * 0.5f;
    }

    // A thing's middle (its enabled colliders' bounds), and how far it reaches (their smallest half-size).
    private static Vector3 Middle(GillaItem thing, out float reach)
    {
        reach = 0f;
        Collider[] cs = thing.Colliders;
        bool any = false;
        Bounds b = default;
        if (cs != null)
        {
            for (int i = 0; i < cs.Length; i++)
            {
                if (cs[i] == null || !cs[i].enabled) continue;
                if (!any)
                {
                    b = cs[i].bounds;
                    any = true;
                }
                else
                {
                    b.Encapsulate(cs[i].bounds);
                }
            }
        }
        if (!any) return thing.transform.position;
        Vector3 e = b.extents;
        reach = Mathf.Min(e.x, Mathf.Min(e.y, e.z));
        return b.center;
    }

    private void PutIn(GillaItem thing)
    {
        int k = ThingOf(thing);
        if (k < 0) return;
        thing.Recycle();
        if (thing.Body != null) thing.Body.isKinematic = true;
        Collider[] cs = thing.Colliders;
        if (cs != null)
        {
            for (int i = 0; i < cs.Length; i++)
            {
                if (cs[i] != null) cs[i].enabled = false;
            }
        }
        if (Live && Yours)
        {
            Wait(thing, k, Runner.LocalPlayer);
        }
        else if (!Live)
        {
            TakeIn(k, BurntOf(thing), Numbered.Of(k, thing));
        }
        else
        {
            Sent s = new Sent();
            s.thing = thing;
            s.kind = k;
            s.to = Object.IsValid ? Object.StateAuthority : PlayerRef.None;
            sent.Add(s);
            if (thing.Net != null && thing.Net.Object != null)
            {
                RPC_PutIn((byte)k, thing.Net.Object.Id);
            }
        }
        Sfx.Play(putInSounds, mouth != null ? mouth.position : transform.position, 0.55f, 0.95f, 1.15f);
        Buzz(XRNode.LeftHand, 0.25f, 0.04f);
        Buzz(XRNode.RightHand, 0.25f, 0.04f);
    }

    [Rpc(RpcSources.All, RpcTargets.StateAuthority)]
    public void RPC_PutIn(byte thing, NetworkId which, RpcInfo info = default)
    {
        if (thing >= Things.Length) return;
        if (info.IsInvokeLocal)
        {
            TakeIn(thing, 0f, default);
            return;
        }
        GillaItem found;
        if (HandedIn(info.Source, thing, which, out found))
        {
            Wait(found, thing, info.Source);
        }
    }

    // The live item someone put in, when it is that kind of thing and not already taken in.
    private bool HandedIn(PlayerRef from, int thing, NetworkId which, out GillaItem found)
    {
        found = null;
        if (mouth == null) return false;
        if (handedIn.Count >= 65) handedIn.RemoveWhere(c => c == null);
        NetworkObject o;
        if (!Runner.TryFindObject(which, out o) || o == null) return false;
        GillaItem gi;
        if (!o.TryGetComponent<GillaItem>(out gi) || gi == null) return false;
        if (gi.Net == null || !gi.Net.Live) return false;
        if (ThingOf(gi) != thing) return false;
        if (handedIn.Contains(gi)) return false;
        handedIn.Add(gi);
        found = gi;
        return true;
    }

    private void TakeIn(int thing, float burnt = 0f, Numbered own = default)
    {
        if (thing < 0 || thing >= inside.Length) return;
        if (thing == LitKind && fuses.Count >= 16 && DynamiteKind >= 0) thing = DynamiteKind;
        inside[thing]++;
        count++;
        stamp++;
        if (thing == LitKind) fuses.Add(burnt);
        PutNumber(thing, own);
    }

    private static float BurntOf(GillaItem thing)
    {
        GillaDynamite d;
        if (thing != null && thing.TryGetComponent<GillaDynamite>(out d) && d != null) return d.Burnt;
        return 0f;
    }

    private float TakeFuse()
    {
        if (fuses.Count == 0) return 0f;
        float f = fuses[fuses.Count - 1];
        fuses.RemoveAt(fuses.Count - 1);
        return f;
    }

    private void Added(int thing)
    {
        TakeIn(thing, 0f, default);
    }

    // How long something poured out waits for the room to hear before it's made.
    private float OutWait()
    {
        if (Runner == null) return 0.12f; // RECOVERY: unsure — the no-runner value
        double rtt = Runner.GetPlayerRtt(Runner.LocalPlayer);
        if (rtt <= 0) return 0.12f; // RECOVERY: unsure — the no-rtt value
        return (float)Math.Min(rtt, 1.0) + 0.12f; // RECOVERY: unsure — the build's cap on rtt (FMINNM's other operand)
    }

    // What's poured out, made once the room has heard it's out.
    private void SendOut()
    {
        if (outgoing.Count == 0) return;
        if (!Live || !Object.HasStateAuthority || Runner == null || !Runner.IsRunning)
        {
            Debug.LogWarning(string.Format("[GillaBackpack] {0} tipped out not made: this backpack isn't this headset's any more (they're in it as the room has it)", outgoing.Count));
            outgoing.Clear();
            return;
        }
        if (RoomWord.CameBack(Runner))
        {
            foreach (Outgoing o in outgoing) o.fromTick = Runner.LatestServerTick.Raw;
        }
        int tick = Runner.LatestServerTick.Raw;
        for (int i = 0; i < outgoing.Count; i++)
        {
            Outgoing o = outgoing[i];
            if ((tick - o.fromTick) * Runner.DeltaTime < o.wait) continue;
            outgoing.RemoveAt(i);
            i--;
            FallOut(o.kind, o.burnt, o.number, o.own);
        }
    }

    // Upside down (held or worn): one thing out at a time, round the kinds.
    private void Pour()
    {
        if (item == null || item.Swallowed || item.Gone) return;
        if (count < 1 || !Pouring || Time.time < nextPour) return;
        if (item.Hand < 0 && !worn) return;
        if (Live && RoomWord.CutOff(Runner)) return;
        spilled.RemoveAll(s => s == null || s.Gone || s.Swallowed || s.Hand >= 0 || s.HeldByOther);
        if (outgoing.Count + spilled.Count >= 40)
        {
            if (item.Hand > 1) return;
            if (Time.time - pourTold <= 8f) return;
            pourTold = Time.time;
            GillaHud hud = GillaHud.Instance;
            if (hud != null) hud.Show("TOO MANY ON THE FLOOR", "PICK SOME UP TO POUR MORE");
            return;
        }
        // RECOVERY: unsure — the two pour gaps (a static two-float table, faster when it's very full).
        nextPour = Time.time + (count > 40 ? 0.08f : 0.16f);
        int n = inside.Length;
        int k = -1;
        for (int tries = 0; tries < n; tries++)
        {
            pourNext = (pourNext + n - 1) % n;
            if (inside[pourNext] >= 1)
            {
                k = pourNext;
                break;
            }
        }
        if (k < 0) return;
        inside[k]--;
        count--;
        stamp++;
        float burnt = k == LitKind ? TakeFuse() : 0f;
        Numbered own = TakeNumber(k);
        if (Live)
        {
            int number = pouredOut + 1;
            if (ownFrom == int.MaxValue) ownFrom = number;
            pouredOut = number;
            Outgoing o = new Outgoing();
            o.kind = k;
            o.burnt = burnt;
            o.fromTick = Runner.LatestServerTick.Raw;
            o.wait = OutWait();
            o.number = pouredOut;
            o.own = own;
            outgoing.Add(o);
            return;
        }
        FallOut(k, burnt, 0, own);
    }

    private void FallOut(int kind, float burnt = 0f, int number = 0, Numbered own = default)
    {
        Vector3 at;
        Vector3 going;
        if (mouth != null)
        {
            at = mouth.position + mouth.up * 0.05f + UnityEngine.Random.insideUnitSphere * 0.03f;
            going = mouth.up * 0.7f + UnityEngine.Random.insideUnitSphere * 0.25f;
        }
        else
        {
            at = transform.position + UnityEngine.Random.insideUnitSphere * 0.03f;
            going = UnityEngine.Random.insideUnitSphere * 0.25f;
        }
        if (item != null && item.Hand >= 0 && item.Body != null && !item.Body.isKinematic)
        {
            going += item.Body.linearVelocity;
        }
        NetworkId from = Live ? Object.Id : default;
        GillaItem made = Spawn(kind, at, going, burnt, from, number, own);
        if (poured.Count >= 41)
        {
            List<GillaItem> old = new List<GillaItem>();
            foreach (KeyValuePair<GillaItem, float> kv in poured)
            {
                if (kv.Key == null || Time.time - kv.Value > 1f) old.Add(kv.Key);
            }
            foreach (GillaItem o in old) poured.Remove(o);
        }
        if (made != null)
        {
            poured[made] = Time.time;
            spilled.Add(made);
        }
        Sfx.Play(pourSounds, at, 0.5f, 0.95f, 1.15f);
        if (item != null && item.Hand >= 0 && item.Hand < 2)
        {
            Buzz(item.Hand == 0 ? XRNode.LeftHand : XRNode.RightHand, 0.2f, 0.03f); // RECOVERY: unsure — the buzz's seconds
        }
    }

    private static GillaItem Spawn(int thing, Vector3 at, Vector3 going, float burnt, NetworkId from = default, int number = 0, Numbered own = default)
    {
        if (thing < 0 || thing >= Things.Length) return null;
        string prefabName = Things[thing].prefab;
        GameObject prefab = PrefabOf(prefabName);
        if (prefab == null)
        {
            Debug.LogWarning("[GillaBackpack] no " + prefabName + " among the items' kinds (GillaItemDirector)");
            return null;
        }
        GameObject made = null;
        NetworkBootstrap boot = NetworkBootstrap.Instance;
        NetworkRunner runner = boot != null ? boot.Runner : null;
        NetworkObject net;
        if (runner != null && runner.IsRunning && prefab.TryGetComponent<NetworkObject>(out net))
        {
            NetworkRunner.OnBeforeSpawned before = (r, o) =>
            {
                Relight(o.gameObject, thing, burnt);
                GillaItemNet gin;
                if (!o.TryGetComponent<GillaItemNet>(out gin)) return;
                if (number >= 1) gin.SetPoured(from, number, thing);
                if (own.number >= 1) gin.SetProof(own.number, own.Buyer);
            };
            NetworkObject spawned = runner.Spawn(net, at, UnityEngine.Random.rotation, null, GillaItemNet.Made(GillaItemNet.Maker.Game, before));
            if (spawned != null) made = spawned.gameObject;
        }
        else
        {
            made = UnityEngine.Object.Instantiate(prefab, at, UnityEngine.Random.rotation);
            made.name = prefab.name;
            Relight(made, thing, burnt);
        }
        GillaItem gi = null;
        if (made != null && made.TryGetComponent<GillaItem>(out gi))
        {
            if (gi.Body != null && !gi.Body.isKinematic)
            {
                gi.Body.linearVelocity = going;
            }
            else
            {
                Rigidbody rb;
                if (made.TryGetComponent<Rigidbody>(out rb) && !rb.isKinematic) rb.linearVelocity = going;
            }
        }
        return gi;
    }

    private static void Relight(GameObject made, int thing, float burnt)
    {
        if (made == null || thing != LitKind) return;
        GillaDynamite d;
        if (!made.TryGetComponent<GillaDynamite>(out d)) return;
        d.Relight(burnt);
    }

    // A thing's prefab by name: among the director's kinds, else the spawnables'.
    private static GameObject PrefabOf(string name)
    {
        GameObject p;
        if (prefabs.TryGetValue(name, out p) && p != null) return p;
        GillaItemDirector director = GillaItemDirector.Instance;
        if (director != null && director.kinds != null)
        {
            for (int i = 0; i < director.kinds.Length; i++)
            {
                GillaItemDirector.Kind k = director.kinds[i];
                if (k == null || k.prefab == null) continue;
                if (k.prefab.name == name)
                {
                    prefabs[name] = k.prefab;
                    return k.prefab;
                }
            }
        }
        GillaSpawnables sp = GillaSpawnables.Get();
        if (sp != null)
        {
            GameObject[] extra = new GameObject[] { sp.dynamite, sp.egg, sp.bearTrap, sp.tablet, sp.woodPickaxe, sp.metalPickaxe, sp.obsidianPickaxe, sp.emberPickaxe };
            for (int i = 0; i < extra.Length; i++)
            {
                if (extra[i] != null && extra[i].name == name)
                {
                    prefabs[name] = extra[i];
                    return extra[i];
                }
            }
        }
        return null;
    }

    private int SlotsFor(int n)
    {
        int slots = shown != null ? shown.Length : 0;
        if (n >= slots) return slots;
        if (n >= 0) return n;
        return 0;
    }

    // What's seen inside it: a slot for each thing in it (and on its way in), each looking like what it is.
    private void Show()
    {
        if (shown == null) return;
        if (shownStamp == stamp) return;
        shownStamp = stamp;
        int n = SlotsFor(count);
        int withPending = SlotsFor(pending.Count + count);
        for (int i = 0; i < shown.Length && i < slotShows.Length; i++)
        {
            GameObject slot = shown[i];
            if (slot == null) continue;
            int what;
            if (i < n)
            {
                what = n >= count ? ThingAt(i) : ThingAt(i * count / n);
            }
            else if (i < withPending)
            {
                Pending p = pending[i - n];
                what = p != null ? p.kind : -1;
            }
            else
            {
                what = -1;
            }
            if (slotShows[i] != what)
            {
                slotShows[i] = what;
                if (what >= 0) Look(slot, what, i);
            }
            if ((what >= 0) != slot.activeSelf)
            {
                slot.SetActive(what >= 0);
            }
        }
    }

    // A slot made to look like a thing: its mesh and materials, as big as fits there, its middle on the slot's.
    private void Look(GameObject slot, int thing, int i)
    {
        if (slot == null) return;
        Mesh mesh = crystalMesh;
        Material[] materials = crystalMaterials;
        float size = 1f;
        if (thing >= 1)
        {
            Mesh m;
            Material[] mats;
            float s;
            if (LookOf(thing, out m, out mats, out s))
            {
                mesh = m;
                materials = mats;
                size = s;
            }
        }
        Vector3 scale = crystalScale * size;
        if (mesh != null)
        {
            // RECOVERY: unsure — how the fit and room cap the scale (most of the build's maths didn't decompile).
            float fit = 0f;
            if (slotFit != null && shown != null && slotFit.Length == Things.Length * shown.Length)
            {
                int at = thing + Things.Length * i;
                if (at >= 0 && at < slotFit.Length) fit = slotFit[at];
            }
            if (fit > 0f)
            {
                float most = Mathf.Max(scale.x, Mathf.Max(scale.y, scale.z));
                if (most > fit) scale *= fit / most;
            }
            else if (slotRoom != null && i < slotRoom.Length && slotRoom[i] > 0f)
            {
                Vector3 e = Vector3.Scale(mesh.bounds.size, scale);
                float half = Mathf.Sqrt(e.x * e.x + e.y * e.y + e.z * e.z) * 0.5f;
                if (half > slotRoom[i]) scale *= slotRoom[i] / half;
            }
        }
        MeshFilter mf;
        if (slot.TryGetComponent<MeshFilter>(out mf) && mesh != null) mf.sharedMesh = mesh;
        Renderer r;
        if (slot.TryGetComponent<Renderer>(out r) && materials != null) r.sharedMaterials = materials;
        Transform t = slot.transform;
        t.localScale = scale;
        if (slotHome != null && i < slotHome.Length)
        {
            Vector3 home = slotHome[i];
            if (mesh != null)
            {
                home -= t.localRotation * Vector3.Scale(mesh.bounds.center, scale);
            }
            t.localPosition = home;
        }
    }

    // A thing's look from its prefab (its first mesh, its materials, its mesh's size against the prefab's).
    private static bool LookOf(int thing, out Mesh mesh, out Material[] materials, out float size)
    {
        (Mesh, Material[], float) cached;
        if (looks.TryGetValue(thing, out cached))
        {
            mesh = cached.Item1;
            materials = cached.Item2;
            size = cached.Item3;
            return mesh != null;
        }
        mesh = null;
        materials = null;
        size = 1f;
        if (thing < 0 || thing >= Things.Length) return false;
        GameObject prefab = PrefabOf(Things[thing].prefab);
        if (prefab == null) return false;
        MeshFilter mf = prefab.GetComponentInChildren<MeshFilter>(true);
        if (mf == null) return false;
        Renderer r = mf.GetComponent<Renderer>();
        if (r == null || mf.sharedMesh == null) return false;
        mesh = mf.sharedMesh;
        materials = r.sharedMaterials;
        Vector3 a = mf.transform.lossyScale;
        Vector3 b = prefab.transform.lossyScale;
        float bm = Mathf.Max(b.x, Mathf.Max(b.y, b.z));
        size = bm > 0f ? Mathf.Max(a.x, Mathf.Max(a.y, a.z)) / bm : 1f;
        looks[thing] = (mesh, materials, size);
        return true;
    }

    private static void Buzz(XRNode node, float strength, float seconds)
    {
        InputDevice d = InputDevices.GetDeviceAtXRNode(node);
        d.SendHapticImpulse(0, strength, seconds);
    }

    // STAND-IN for the build's GillaRoomWord (not in this project): whether the room has gone quiet (no new
    // server tick for over half a second) and come back, or is quiet now.
    private static class RoomWord
    {
        private static NetworkRunner seen;
        private static int lookedFrame = -1;
        private static int lastTick;
        private static float lastHeardAt;
        private static bool cameBack;

        private static void Look(NetworkRunner r)
        {
            if (Time.frameCount == lookedFrame) return;
            lookedFrame = Time.frameCount;
            cameBack = false;
            if (r == null || !r.IsRunning) return;
            int tick = r.LatestServerTick.Raw;
            if (r != seen)
            {
                seen = r;
                lastTick = tick;
                lastHeardAt = Time.unscaledTime;
                return;
            }
            if (tick == lastTick) return;
            if (Time.unscaledTime - lastHeardAt > 0.5f) cameBack = true;
            lastTick = tick;
            lastHeardAt = Time.unscaledTime;
        }

        public static bool CameBack(NetworkRunner r)
        {
            Look(r);
            return cameBack;
        }

        public static bool CutOff(NetworkRunner r)
        {
            if (r == null || !r.IsRunning) return false;
            Look(r);
            return Time.unscaledTime - lastHeardAt > 0.5f;
        }
    }
}
