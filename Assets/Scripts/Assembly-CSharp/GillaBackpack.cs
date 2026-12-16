// ORIGINAL PROJECT ATTRIBUTION
// Please preserve the original developer credits and attribution.
// This project contains substantial restoration, development,
// optimization, and implementation work by the credited developer.
// Future modifications and contributions should retain existing
// attribution and acknowledge the original work.

// Reconstructed for the restored project from the shipped build's metadata (no method bodies survived).
// A backpack (Gilla_Item_Backpack): a networked item that holds what's mined (the crystal and the metal
// nuggets, GillaBackpack.Things), up to `holds` of them, seen inside it slot by slot. Drop one into its
// mouth (or let go of one over your shoulder while it's on your back) and it goes in; turn it upside down
// and they pour out again. Let go of it over your shoulder and it's on your back (it rides there, on
// everyone's screen); grip it there and it comes off. A recycler pays for what's in it too (PaysFor),
// a stash keeps what's in it (GillaStash.Contents).
// What's in it is its state authority's (Inside, Held): someone else's things go in by RPC_PutIn, checked
// (how often, how near, that the thing was really theirs and really went), and only count once the thing
// is gone from the room.
using System;
using System.Collections.Generic;
using Fusion;
using UnityEngine;
using UnityEngine.XR;

public class GillaBackpack : NetworkBehaviour, IStateAuthorityChanged
{
    public const int Most = 32;
    private const float PourEvery = 0.22f;
    private const float PouredIgnoredFor = 1.5f;
    private const float PendingFor = 8f;
    private const int PutInFrom = 250;

    private class Pending
    {
        public GillaItem thing;
        public GillaItemNet net;
        public NetworkId id;
        public int kind;
        public PlayerRef from;
        public float since;
        public int goneTick = -1;
    }

    public GillaItem item;
    [Tooltip("The middle of its opening, its up out of it (GillaSetup: the model's Mouth).")]
    public Transform mouth;
    [Tooltip("How deep its inside goes under the mouth (m), and how far round the mouth's middle a crystal goes in (m).")]
    public float depth = 0.4f;
    [Tooltip("How deep its inside goes under the mouth (m), and how far round the mouth's middle a crystal goes in (m).")]
    public float mouthRadius = 0.12f;
    [Tooltip("How far over the mouth a crystal still goes in (m): one landing on its rim.")]
    public float overMouth = 0.08f;
    [Tooltip("The most it holds, crystals and nuggets together (no more than Most).")]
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

    [Networked]
    private byte Held { get; set; }

    [Networked, Capacity(Most)]
    private NetworkArray<byte> Inside { get; }

    // What it takes: the crystal, and the three metals' nuggets in their three sizes.
    private static readonly (string label, string prefab, int bolts)[] Things = MakeThings();
    private static readonly List<GillaBackpack> all = new List<GillaBackpack>();
    private static readonly Dictionary<string, GameObject> prefabs = new Dictionary<string, GameObject>();
    private static GillaItemDirector prefabsFrom;
    private static readonly Dictionary<int, (Mesh mesh, Material[] materials, Vector3 scale)> looks = new Dictionary<int, (Mesh, Material[], Vector3)>();
    private static readonly GillaItem[] heldWas = new GillaItem[3];
    private static readonly Vector3[] handWas = new Vector3[3];
    private static readonly Vector3[] handBefore = new Vector3[3];
    private static int hookedFrame = -1;
    private static bool toldUnknown;

    private readonly List<(GillaItem thing, float at)> poured = new List<(GillaItem, float)>();
    private bool worn;
    private bool riding;
    private readonly List<byte> inside = new List<byte>();
    private int sellsFor = -1;
    private int[] slotShows = new int[0];
    private Vector3[] slotHome = new Vector3[0];
    private Mesh crystalMesh;
    private Material[] crystalMaterials;
    private Vector3 crystalScale = Vector3.one;
    private float nextPour;
    private readonly HashSet<GillaItem> hinted = new HashSet<GillaItem>();
    private readonly List<Pending> pending = new List<Pending>();
    private readonly HashSet<NetworkId> handedIn = new HashSet<NetworkId>();
    private int shownSum = -1;
    private Vector3 baseScale = Vector3.one;
    private float nextClaim;
    private SkinnedMeshRenderer backSkin;
    private Transform backBone;
    private Transform backRoot;
    private PlayerRef backOf = PlayerRef.None;
    private bool backLocal;
    private float nextLook;

    public static int ThingCount
    {
        get { return Things.Length; }
    }

    private bool Live
    {
        get
        {
            if (Object == null) return false;
            if (!Object.Runner) return false;
            return Object.IsValid && Object.Runner.Exists(Object);
        }
    }

    // This copy decides what's in it.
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

    // There's a backpack on your back.
    public static bool WornByYou
    {
        get { return OnYourBack() != null; }
    }

    // Another backpack is on your back already.
    public bool AnotherOnYourBack
    {
        get
        {
            GillaBackpack b = OnYourBack();
            return b != null && b != this;
        }
    }

    public bool OnABack
    {
        get
        {
            if (Live) return !Wearer.IsNone;
            return worn;
        }
    }

    private bool OnYours
    {
        get
        {
            if (Live) return !Wearer.IsNone && Wearer == Runner.LocalPlayer;
            return worn;
        }
    }

    public int Count
    {
        get
        {
            if (Live) return Mathf.Min(Held, Most);
            return inside.Count;
        }
    }

    // What's in it, and what's on its way in.
    private int Filling
    {
        get { return Count + pending.Count; }
    }

    private int Limit
    {
        get { return Mathf.Clamp(holds, 0, Most); }
    }

    // Its mouth faces up enough to take things.
    private bool Open
    {
        get
        {
            if (mouth == null) return false;
            return Vector3.Dot(mouth.up, Vector3.up) > 0.25f;
        }
    }

    // Upside down enough for things to fall out.
    private bool Pouring
    {
        get
        {
            if (mouth == null) return false;
            return Vector3.Dot(mouth.up, Vector3.up) < -0.35f;
        }
    }

    private static (string label, string prefab, int bolts)[] MakeThings()
    {
        List<(string, string, int)> list = new List<(string, string, int)>();
        GillaOre.Look crystal = GillaOre.LookOf(GillaOre.Kind.Amethyst);
        list.Add(("CRYSTAL", "Gilla_Item_Crystal", crystal.bolts != null && crystal.bolts.Length > 0 ? crystal.bolts[0] : 40));
        // The newer build's cyanite and emerald ores come after (so the older things keep their numbers).
        GillaOre.Kind[] metals = new GillaOre.Kind[] { GillaOre.Kind.Copper, GillaOre.Kind.Silver, GillaOre.Kind.Gold, GillaOre.Kind.Cyanite, GillaOre.Kind.Emerald };
        string[] before = new string[] { "SMALL ", "", "BIG " };
        for (int m = 0; m < metals.Length; m++)
        {
            GillaOre.Look look = GillaOre.LookOf(metals[m]);
            for (int s = 0; s < GillaOre.Sizes.Length; s++)
            {
                int bolts = look.bolts != null && s < look.bolts.Length ? look.bolts[s] : 0;
                list.Add((before[Mathf.Min(s, before.Length - 1)] + look.name.ToUpperInvariant(), "Gilla_Item_Ore" + look.name + GillaOre.Sizes[s], bolts));
            }
        }
        return list.ToArray();
    }

    public static string ThingPrefab(int thing)
    {
        if (thing < 0 || thing >= Things.Length) return null;
        return Things[thing].prefab;
    }

    // Which of the things it takes this is (-1: not one of them).
    public static int ThingOf(GillaItem thing)
    {
        if (thing == null) return -1;
        for (int i = 0; i < Things.Length; i++)
        {
            if (thing.label == Things[i].label) return i;
        }
        string name = thing.gameObject.name;
        for (int i = 0; i < Things.Length; i++)
        {
            if (name.StartsWith(Things[i].prefab, StringComparison.Ordinal)) return i;
        }
        return -1;
    }

    public static bool Takes(GillaItem thing)
    {
        return ThingOf(thing) >= 0;
    }

    // Whether its label alone says it's one of Things (ThingOf's first, cheap, look).
    private static bool Labelled(GillaItem thing)
    {
        if (thing == null) return false;
        for (int i = 0; i < Things.Length; i++)
        {
            if (thing.label == Things[i].label) return true;
        }
        return false;
    }

    public static bool IsCrystal(GillaItem thing)
    {
        return ThingOf(thing) == 0;
    }

    public static bool WornBy(PlayerRef player)
    {
        if (player.IsNone) return false;
        for (int i = 0; i < all.Count; i++)
        {
            GillaBackpack b = all[i];
            if (b != null && b.Live && b.Wearer == player) return true;
        }
        return false;
    }

    private static GillaBackpack OnYourBack()
    {
        for (int i = 0; i < all.Count; i++)
        {
            GillaBackpack b = all[i];
            if (b != null && b.OnYours) return b;
        }
        return null;
    }

    public int ThingAt(int i)
    {
        if (i < 0 || i >= Count) return -1;
        int t = Live ? Inside.Get(i) - 1 : inside[i];
        return t >= 0 && t < Things.Length ? t : -1;
    }

    public string LabelAt(int i)
    {
        int t = ThingAt(i);
        return t >= 0 ? Things[t].label : null;
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void Forget()
    {
        all.Clear();
        prefabs.Clear();
        prefabsFrom = null;
        looks.Clear();
        for (int i = 0; i < heldWas.Length; i++) heldWas[i] = null;
        hookedFrame = -1;
        toldUnknown = false;
    }

    // Once a frame (from whichever backpack's first): what your hands let go of, and where.
    private static void Hook()
    {
        if (hookedFrame == Time.frameCount) return;
        hookedFrame = Time.frameCount;
        float dt = Mathf.Max(Time.deltaTime, 1e-4f);
        for (int h = 0; h < 3; h++)
        {
            GillaItem now = GillaHands.Holding(h);
            Vector3 p = GillaHands.HandPoint(h);
            GillaItem was = heldWas[h];
            if (was != null && was != now && was.Hand < 0 && !was.Gone && !was.Swallowed)
            {
                Vector3 velocity = (handWas[h] - handBefore[h]) / dt;
                LetGo(was, handWas[h], velocity);
            }
            heldWas[h] = now;
            handBefore[h] = handWas[h];
            handWas[h] = p;
        }
    }

    // A thing you let go of with your hand here: a backpack over your shoulder goes on your back; a thing
    // it takes, over your shoulder with one on your back, goes in it. True when it's done something.
    internal static bool LetGo(GillaItem thing, Vector3 hand, Vector3 velocity)
    {
        if (thing == null || !thing.Mine) return false;
        GillaBackpack bag = thing.GetComponent<GillaBackpack>();
        if (bag != null)
        {
            if (!bag.OnABack && !bag.AnotherOnYourBack && bag.OverYourShoulder(hand))
            {
                bag.Wear();
                return true;
            }
            return false;
        }
        if (!Takes(thing)) return false;
        GillaBackpack yours = OnYourBack();
        if (yours != null && yours.OverYourShoulder(hand))
        {
            return yours.PutIn(thing);
        }
        return false;
    }

    // Your worn backpack, if your hand's over your shoulder (where gripping takes it off).
    internal static GillaItem Reaching(int hand, Vector3 at)
    {
        GillaBackpack yours = OnYourBack();
        if (yours == null || yours.item == null) return null;
        return yours.OverYourShoulder(at) ? yours.item : null;
    }

    // Whether a hand's over your shoulder (from your eyes, at your size).
    public bool OverYourShoulder(Vector3 hand)
    {
        Camera cam = Camera.main;
        if (cam == null) return false;
        Transform eyes = cam.transform;
        float s = Size();
        Vector3 d = hand - eyes.position;
        if (d.sqrMagnitude > Sq(shoulderReach * s)) return false;
        if (-d.y > shoulderDown * s) return false;
        Vector3 ahead = Vector3.ProjectOnPlane(eyes.forward, Vector3.up);
        if (ahead.sqrMagnitude < 1e-6f) ahead = Vector3.ProjectOnPlane(eyes.up, Vector3.up);
        ahead.Normalize();
        return Vector3.Dot(d, ahead) <= shoulderAhead * s;
    }

    // A point behind you: this far under your eyes and this far behind them (m, at your size).
    public static Vector3? BackPoint(float down, float behind)
    {
        Camera cam = Camera.main;
        if (cam == null) return null;
        Transform eyes = cam.transform;
        float s = Size();
        Vector3 ahead = Vector3.ProjectOnPlane(eyes.forward, Vector3.up);
        if (ahead.sqrMagnitude < 1e-6f) ahead = Vector3.forward;
        ahead.Normalize();
        return eyes.position - Vector3.up * (down * s) - ahead * (behind * s);
    }

    private static float Size()
    {
        GorillaLocomotion.Player gt = GorillaLocomotion.Player.Instance;
        if (gt == null) return 1f;
        float s = gt.transform.lossyScale.y;
        return s > 0.05f ? s : 1f;
    }

    private static float Sq(float x)
    {
        return x * x;
    }

    private void Awake()
    {
        if (item == null) item = GetComponent<GillaItem>();
        baseScale = transform.localScale;
        if (item != null) sellsFor = item.coins;
        int n = shown != null ? shown.Length : 0;
        slotShows = new int[n];
        slotHome = new Vector3[n];
        for (int i = 0; i < n; i++)
        {
            slotShows[i] = -2;
            if (shown[i] == null) continue;
            slotHome[i] = shown[i].transform.localScale;
            if (crystalMesh == null)
            {
                MeshFilter mf = shown[i].GetComponent<MeshFilter>();
                MeshRenderer mr = shown[i].GetComponent<MeshRenderer>();
                if (mf != null) crystalMesh = mf.sharedMesh;
                if (mr != null) crystalMaterials = mr.sharedMaterials;
                crystalScale = shown[i].transform.localScale;
            }
        }
    }

    private void OnEnable()
    {
        if (!all.Contains(this)) all.Add(this);
    }

    private void OnDisable()
    {
        all.Remove(this);
    }

    public override void Spawned()
    {
        FromNetwork();
    }

    public void StateAuthorityChanged()
    {
        if (Object == null) return;
        if (!Object.HasStateAuthority)
        {
            pending.Clear();
            return;
        }
        // Ours now: a wearer who's gone from the room doesn't wear it.
        if (!Wearer.IsNone && Wearer != Runner.LocalPlayer && !InRoom(Wearer)) Wearer = PlayerRef.None;
        FromNetwork();
    }

    private bool InRoom(PlayerRef p)
    {
        if (Runner == null) return false;
        foreach (PlayerRef q in Runner.ActivePlayers)
        {
            if (q == p) return true;
        }
        return false;
    }

    private void FromNetwork()
    {
        shownSum = -1;
        Show();
    }

    public override void FixedUpdateNetwork()
    {
        if (Object == null || !Object.HasStateAuthority) return;
        ConfirmPending();
        if (!Wearer.IsNone && Wearer != Runner.LocalPlayer && !InRoom(Wearer))
        {
            Wearer = PlayerRef.None;
        }
    }

    public void Wear()
    {
        if (item == null || !item.Mine || OnABack || AnotherOnYourBack) return;
        if (Live)
        {
            if (!Object.HasStateAuthority) return;
            Wearer = Runner.LocalPlayer;
        }
        worn = true;
        item.Pinned = true;
        if (item.Body != null)
        {
            item.Body.isKinematic = true;
            item.Body.interpolation = RigidbodyInterpolation.None;
        }
        Solid(false);
        backOf = PlayerRef.None;
        backSkin = null;
        Glue();
        Sfx.Play(wearSounds, transform.position, 0.7f, 0.95f, 1.05f);
        Buzz(XRNode.LeftHand, 0.35f, 0.06f);
        Buzz(XRNode.RightHand, 0.35f, 0.06f);
    }

    // Gripped off your back.
    private void TakenOff()
    {
        worn = false;
        if (Live && Object.HasStateAuthority) Wearer = PlayerRef.None;
        if (item != null) item.Pinned = false;
        Solid(true);
        transform.localScale = baseScale;
        Sfx.Play(wearSounds, transform.position, 0.55f, 0.95f, 1.05f);
    }

    private void Solid(bool on)
    {
        if (item == null || item.Colliders == null) return;
        // Held, the hands keep its colliders off themselves.
        if (on && item.Hand >= 0) return;
        Collider[] cs = item.Colliders;
        for (int i = 0; i < cs.Length; i++)
        {
            if (cs[i] != null) cs[i].enabled = on;
        }
    }

    private void Ride()
    {
        if (!OnABack || item == null) return;
        if (item.Hand >= 0)
        {
            if (OnYours) TakenOff();
            else GillaHands.Drop(item);   // not yours to take off someone's back
            return;
        }
        if (item.Colliders != null && item.Colliders.Length > 0 && item.Colliders[0] != null && item.Colliders[0].enabled) Solid(false);
        // On a back it doesn't fall, whoever's copy has it.
        if (!item.Pinned) item.Pinned = true;
        if (OnYours)
        {
            if (Live && !Object.HasStateAuthority && nextClaim <= Time.unscaledTime)
            {
                nextClaim = Time.unscaledTime + 1f;
                Object.RequestStateAuthority();
            }
        }
        Glue();
    }

    // Where the wearer's back is (as the cosmetics worn there are: their spine, in the model's frame).
    private bool YourBack(out Vector3 at, out Quaternion turn, out float scale)
    {
        at = transform.position;
        turn = transform.rotation;
        scale = 1f;
        bool local = OnYours;
        PlayerRef who = Live ? Wearer : PlayerRef.None;
        if (local != backLocal || who != backOf || backBone == null)
        {
            if (Time.unscaledTime >= nextLook || local != backLocal || who != backOf)
            {
                nextLook = Time.unscaledTime + 1f;
                backLocal = local;
                backOf = who;
                FindBack(local, who);
            }
        }
        if (backBone != null && backSkin != null)
        {
            Quaternion frame = backBone.rotation * OnBone(backSkin, backBone);
            // The ape's own size (its rig's scale), not the bone's (an armature's may carry its import's).
            scale = backRoot != null ? Mathf.Abs(backRoot.lossyScale.y) : 1f;
            if (scale < 0.05f || scale > 20f) scale = 1f;
            at = backBone.position + frame * (onBack * scale);
            turn = frame * Quaternion.Euler(onBackTurn);
            return true;
        }
        if (local)
        {
            Vector3? p = BackPoint(0.35f, 0.16f);
            Camera cam = Camera.main;
            if (p.HasValue && cam != null)
            {
                Vector3 ahead = Vector3.ProjectOnPlane(cam.transform.forward, Vector3.up);
                if (ahead.sqrMagnitude < 1e-6f) ahead = Vector3.forward;
                scale = Size();
                at = p.Value;
                turn = Quaternion.LookRotation(-ahead.normalized, Vector3.up);
                return true;
            }
        }
        return false;
    }

    private void FindBack(bool local, PlayerRef who)
    {
        backBone = null;
        backSkin = null;
        backRoot = null;
        GameObject root = null;
        if (local)
        {
            GorillaLocomotion.Player gt = GorillaLocomotion.Player.Instance;
            if (gt != null) root = gt.gameObject;
        }
        else if (!who.IsNone)
        {
            NetworkApe ape = NetworkApe.Find(who);
            if (ape != null) root = ape.tearing != null ? ape.tearing.gameObject : (ape.ape != null ? ape.ape : ape.gameObject);
        }
        if (root == null) return;
        backRoot = local ? root.transform : (NetworkApe.Find(who) != null ? NetworkApe.Find(who).transform : root.transform);
        SkinnedMeshRenderer[] skins = root.GetComponentsInChildren<SkinnedMeshRenderer>(true);
        for (int i = 0; i < skins.Length; i++)
        {
            Transform[] bones = skins[i].bones;
            if (bones == null) continue;
            for (int b = 0; b < bones.Length; b++)
            {
                if (bones[b] != null && bones[b].name == "spine")
                {
                    backSkin = skins[i];
                    backBone = bones[b];
                    return;
                }
            }
        }
    }

    // As CosmeticWearer turns what it puts on a bone: into the model's frame.
    private static Quaternion OnBone(SkinnedMeshRenderer skin, Transform bone)
    {
        if (skin == null || skin.sharedMesh == null) return Quaternion.identity;
        int index = Array.IndexOf(skin.bones, bone);
        Matrix4x4[] binds = skin.sharedMesh.bindposes;
        if (index < 0 || binds == null || index >= binds.Length) return Quaternion.identity;
        Matrix4x4 m = binds[index].inverse;
        return Quaternion.Inverse(m.rotation) * Quaternion.Inverse(skin.transform.localRotation);
    }

    private void Glue()
    {
        Vector3 at;
        Quaternion turn;
        float scale;
        if (!YourBack(out at, out turn, out scale)) return;
        transform.SetPositionAndRotation(at, turn);
        transform.localScale = baseScale * scale;
    }

    private void LateUpdate()
    {
        Hook();
        if (item == null) return;
        if (!Live && worn && item.Hand >= 0)
        {
            TakenOff();
        }
        if (OnABack)
        {
            riding = true;
            Ride();
        }
        else if (riding || worn)
        {
            // Off a back (taken off on another copy, or the wearer's gone): a thing again.
            riding = false;
            worn = false;
            item.Pinned = false;
            Solid(true);
            transform.localScale = baseScale;
        }
        if (!item.Gone && !item.Swallowed)
        {
            if (Pouring && Yours && Count > 0 && Time.time >= nextPour) Pour();
            if (Open) TakeThings();
            Hint();
        }
        Show();
    }

    private void Wait(GillaItem thing, int kind, PlayerRef from)
    {
        Pending p = new Pending();
        p.thing = thing;
        p.net = thing != null ? thing.Net : null;
        p.id = p.net != null && p.net.Object != null ? p.net.Object.Id : default(NetworkId);
        p.kind = kind;
        p.from = from;
        p.since = Time.time;
        pending.Add(p);
        if (p.net != null) handedIn.Add(p.id);
        if (handedIn.Count > 256) handedIn.Clear();
    }

    // The owner counts a thing handed in once it's gone from the room (so it can't be had twice).
    private void ConfirmPending()
    {
        for (int i = pending.Count - 1; i >= 0; i--)
        {
            Pending p = pending[i];
            NetworkObject o;
            bool gone = p.net == null || !Runner.TryFindObject(p.id, out o) || o == null;
            if (gone)
            {
                if (p.goneTick < 0) p.goneTick = Runner.Tick;
                pending.RemoveAt(i);
                if (Count < Limit) Added(p.kind);
                else GillaNetGuard.Refuse(this, "full when a thing handed in went");
                continue;
            }
            if (Time.time - p.since > PendingFor)
            {
                pending.RemoveAt(i);
                GillaNetGuard.Ignore(this, "a thing handed in that never went", 3);
            }
        }
    }

    private int ContentsBolts()
    {
        int sum = 0;
        int n = Count;
        for (int i = 0; i < n; i++)
        {
            int t = ThingAt(i);
            if (t >= 0) sum += PaysFor(t);
        }
        return sum;
    }

    // What a recycler pays for one of these in it: its own item's bolts, as the director has it (a crystal
    // not there, crystalBolts).
    private int PaysFor(int k)
    {
        if (k < 0 || k >= Things.Length) return 0;
        GameObject prefab = PrefabOf(Things[k].prefab);
        GillaItem gi = prefab != null ? prefab.GetComponent<GillaItem>() : null;
        if (gi != null) return Mathf.Max(0, gi.coins);
        if (k == 0) return Mathf.Max(0, crystalBolts);
        return Mathf.Max(0, Things[k].bolts);
    }

    private static List<string> NotKnown()
    {
        List<string> missing = new List<string>();
        for (int i = 0; i < Things.Length; i++)
        {
            if (PrefabOf(Things[i].prefab) == null) missing.Add(Things[i].prefab);
        }
        return missing;
    }

    // A thing of yours held over its mouth: a little buzz, once.
    private void Hint()
    {
        if (mouth == null) return;
        for (int h = 0; h < 2; h++)
        {
            GillaItem held = GillaHands.Holding(h);
            if (held == null || !Takes(held))
            {
                continue;
            }
            Vector3 p = held.transform.position;
            bool over = Over(p, 0.06f) && Open && Filling < Limit;
            if (over && !hinted.Contains(held))
            {
                hinted.Add(held);
                Buzz(h == 0 ? XRNode.LeftHand : XRNode.RightHand, 0.2f, 0.04f);
            }
            else if (!over)
            {
                hinted.Remove(held);
            }
        }
        if (hinted.Count > 8) hinted.Clear();
    }

    // Over its mouth (within its radius, a little more), not far above it.
    private bool Over(Vector3 p, float more)
    {
        Vector3 l = mouth.InverseTransformPoint(p);
        float s = Mathf.Max(0.01f, transform.lossyScale.x);
        l *= s;
        float r = mouthRadius + more;
        return l.x * l.x + l.z * l.z <= r * r && l.y >= -0.02f && l.y <= overMouth + more + 0.25f;
    }

    // Things of yours landing in its mouth go in.
    private void TakeThings()
    {
        if (mouth == null) return;
        float now = Time.time;
        for (int i = poured.Count - 1; i >= 0; i--)
        {
            if (poured[i].thing == null || now - poured[i].at > PouredIgnoredFor) poured.RemoveAt(i);
        }
        for (int i = GillaItem.All.Count - 1; i >= 0; i--)
        {
            if (i >= GillaItem.All.Count) continue;
            GillaItem thing = GillaItem.All[i];
            if (thing == null || thing == item || thing.Hand >= 0 || thing.Gone || thing.Swallowed || !thing.Mine) continue;
            if (WasPoured(thing)) continue;
            // The same checks as before, in a cheaper order: a thing whose label isn't one of Things' is only
            // asked its name (made afresh each time it's asked for: every item's, every frame, was garbage)
            // once it's in the mouth.
            bool labelled = Labelled(thing);
            float reach;
            Vector3 middle = Middle(thing, out reach);
            if (!InMouth(middle, reach)) continue;
            if (!labelled && !Takes(thing)) continue;
            PutIn(thing);
        }
    }

    private bool WasPoured(GillaItem thing)
    {
        for (int i = 0; i < poured.Count; i++)
        {
            if (poured[i].thing == thing) return true;
        }
        return false;
    }

    // In its mouth or just inside: round the mouth's middle, between its depth and a little over it.
    private bool InMouth(Vector3 p, float reach)
    {
        Vector3 l = mouth.InverseTransformPoint(p);
        float s = Mathf.Max(0.01f, transform.lossyScale.x);
        l *= s;
        float r = mouthRadius + reach * 0.5f;
        if (l.x * l.x + l.z * l.z > r * r) return false;
        return l.y >= -depth && l.y <= overMouth + reach * 0.5f;
    }

    private static Vector3 Middle(GillaItem thing, out float reach)
    {
        Renderer r = thing.GetComponentInChildren<Renderer>();
        if (r != null && r.enabled)
        {
            Bounds b = r.bounds;
            reach = b.extents.magnitude * 0.5f;
            return b.center;
        }
        reach = 0.03f;
        return thing.transform.position;
    }

    // A thing of yours goes in (yours, or sent to who owns it). False when it's full or it can't.
    private bool PutIn(GillaItem thing)
    {
        if (thing == null || !thing.Mine || thing.Gone || thing.Swallowed) return false;
        int k = ThingOf(thing);
        if (k < 0) return false;
        if (Filling >= Limit)
        {
            Buzz(XRNode.LeftHand, 0.1f, 0.03f);
            return false;
        }
        bool netThing = thing.Net != null && thing.Net.Live;
        if (Live && !Object.HasStateAuthority)
        {
            // Theirs: it's told, and counts it once the thing's gone. A thing that's only here can't be shown.
            if (!netThing) return false;
            RPC_PutIn((byte)k);
            Gone(thing);
        }
        else
        {
            Added(k);
            Gone(thing);
        }
        Sfx.Play(putInSounds, mouth != null ? mouth.position : transform.position, 0.75f, 0.94f, 1.08f);
        return true;
    }

    // The thing's gone from the world (hidden now; off the network a moment later).
    private static void Gone(GillaItem thing)
    {
        if (thing.Net != null && thing.Net.Live)
        {
            thing.Swallow(PutInFrom);
            thing.Recycle();
            return;
        }
        if (thing.Hand >= 0) GillaHands.Drop(thing);
        UnityEngine.Object.Destroy(thing.gameObject);
    }

    [Rpc(RpcSources.All, RpcTargets.StateAuthority)]
    public void RPC_PutIn(byte thing, RpcInfo info = default)
    {
        PlayerRef from = info.Source;
        if (thing >= Things.Length)
        {
            GillaNetGuard.Ignore(this, "a put-in of no thing", 3);
            return;
        }
        if (!GillaNetGuard.Spend(from, GillaNetGuard.Kind.PutIn, 4f, 8f))
        {
            GillaNetGuard.Ignore(this, "too many put-ins", 3);
            return;
        }
        Vector3 at = mouth != null ? mouth.position : transform.position;
        if (!GillaNetGuard.Near(from, at, 1.6f, 1f))
        {
            GillaNetGuard.Ignore(this, "a put-in from too far", 3);
            return;
        }
        if (Filling >= Limit)
        {
            GillaNetGuard.Refuse(this, "a put-in when full");
            return;
        }
        GillaItem found;
        if (!HandedIn(from, thing, out found))
        {
            GillaNetGuard.Ignore(this, "a put-in of a thing that isn't there", 3);
            return;
        }
        Wait(found, thing, from);
    }

    // The thing the sender says went in: theirs, of that kind, by the mouth, going, not counted before.
    private bool HandedIn(PlayerRef from, int thing, out GillaItem found)
    {
        found = null;
        Vector3 at = mouth != null ? mouth.position : transform.position;
        float best = Sq(1.5f);
        for (int i = 0; i < GillaItem.All.Count; i++)
        {
            GillaItem c = GillaItem.All[i];
            if (c == null || c.Net == null || !c.Net.Live || c.Net.Object == null) continue;
            // (Its going may not have reached this copy yet: it only counts once it's gone, ConfirmPending.)
            if (c.Net.Object.StateAuthority != from) continue;
            if (ThingOf(c) != thing) continue;
            if (handedIn.Contains(c.Net.Object.Id)) continue;
            float d = (c.transform.position - at).sqrMagnitude;
            if (d <= best)
            {
                best = d;
                found = c;
            }
        }
        return found != null;
    }

    private void Added(int thing)
    {
        if (thing < 0 || thing >= Things.Length) return;
        if (Live)
        {
            if (!Object.HasStateAuthority) return;
            int n = Mathf.Min(Held, Most);
            if (n >= Mathf.Min(Limit, Most)) return;
            Inside.Set(n, (byte)(thing + 1));
            Held = (byte)(n + 1);
        }
        else
        {
            if (inside.Count >= Limit) return;
            inside.Add((byte)thing);
        }
        Show();
    }

    private bool TakeLast(out int thing)
    {
        thing = -1;
        int n = Count;
        if (n <= 0) return false;
        thing = ThingAt(n - 1);
        if (Live)
        {
            if (!Object.HasStateAuthority) return false;
            Inside.Set(n - 1, 0);
            Held = (byte)(n - 1);
        }
        else
        {
            inside.RemoveAt(n - 1);
        }
        return thing >= 0;
    }

    // Upside down: what's in it falls out, one at a time, last in first out.
    private void Pour()
    {
        nextPour = Time.time + PourEvery;
        int n = Count;
        if (n <= 0 || mouth == null) return;
        int thing = ThingAt(n - 1);
        if (thing < 0)
        {
            int dropped;
            TakeLast(out dropped);
            return;
        }
        Vector3 at = mouth.position + mouth.up * 0.06f;
        Vector3 going = mouth.up * 0.9f + UnityEngine.Random.insideUnitSphere * 0.25f;
        if (item != null && item.Body != null && !item.Body.isKinematic) going += item.Body.linearVelocity;
        // Out of it first (so it can't be had twice), back in if it couldn't be made.
        int took;
        if (!TakeLast(out took)) return;
        GillaItem made = Spawn(took, at, going);
        if (made == null)
        {
            Added(took);
            nextPour = Time.time + 2f;
            return;
        }
        poured.Add((made, Time.time));
        Sfx.Play(pourSounds, at, 0.7f, 0.92f, 1.08f);
    }

    private static GillaItem Spawn(int thing, Vector3 at, Vector3 going)
    {
        GameObject prefab = PrefabOf(ThingPrefab(thing));
        if (prefab == null)
        {
            if (!toldUnknown)
            {
                toldUnknown = true;
                Debug.LogWarning("[GillaBackpack] not among the item director's kinds: " + string.Join(", ", NotKnown()));
            }
            return null;
        }
        Quaternion turn = UnityEngine.Random.rotationUniform;
        NetworkBootstrap boot = NetworkBootstrap.Instance;
        NetworkRunner runner = boot != null ? boot.Runner : null;
        if (runner != null && runner.IsRunning)
        {
            NetworkObject net;
            if (!prefab.TryGetComponent<NetworkObject>(out net)) return null;
            NetworkObject o = null;
            try
            {
                o = runner.Spawn(net, at, turn, null, (r, s) =>
                {
                    Rigidbody b = s.GetComponent<Rigidbody>();
                    if (b != null)
                    {
                        b.isKinematic = false;
                        b.linearVelocity = going;
                    }
                });
            }
            catch (Exception e)
            {
                Debug.LogWarning("[GillaBackpack] couldn't pour: " + e.Message);
                return null;
            }
            return o != null ? o.GetComponent<GillaItem>() : null;
        }
        GameObject go = UnityEngine.Object.Instantiate(prefab, at, turn);
        go.name = prefab.name;
        Rigidbody body = go.GetComponent<Rigidbody>();
        if (body != null)
        {
            body.isKinematic = false;
            body.linearVelocity = going;
        }
        return go.GetComponent<GillaItem>();
    }

    // A thing's prefab by its name, from the item director's kinds.
    private static GameObject PrefabOf(string name)
    {
        if (string.IsNullOrEmpty(name)) return null;
        GillaItemDirector director = GillaItemDirector.Instance;
        if (director != prefabsFrom)
        {
            prefabsFrom = director;
            prefabs.Clear();
        }
        GameObject found;
        if (prefabs.TryGetValue(name, out found) && found != null) return found;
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
        if (found != null) prefabs[name] = found;
        return found;
    }

    // What's inside, seen slot by slot; and what a recycler pays for it with that in it.
    private void Show()
    {
        int n = Count;
        int sum = n * 131;
        for (int i = 0; i < n; i++) sum = sum * 31 + ThingAt(i) + 2;
        if (sum == shownSum) return;
        shownSum = sum;
        if (shown != null)
        {
            for (int i = 0; i < shown.Length; i++)
            {
                GameObject slot = shown[i];
                if (slot == null) continue;
                bool on = i < n;
                if (on) Look(slot, ThingAt(i), i);
                if (slot.activeSelf != on) slot.SetActive(on);
            }
        }
        if (item != null && sellsFor >= 0) item.coins = sellsFor + ContentsBolts();
    }

    private void Look(GameObject slot, int thing, int i)
    {
        if (i < slotShows.Length && slotShows[i] == thing) return;
        if (i < slotShows.Length) slotShows[i] = thing;
        Mesh mesh;
        Material[] materials;
        Vector3 size;
        if (!LookOf(thing, out mesh, out materials, out size))
        {
            mesh = crystalMesh;
            materials = crystalMaterials;
            size = crystalScale;
        }
        MeshFilter mf = slot.GetComponent<MeshFilter>();
        MeshRenderer mr = slot.GetComponent<MeshRenderer>();
        if (mf != null && mesh != null) mf.sharedMesh = mesh;
        if (mr != null && materials != null && materials.Length > 0) mr.sharedMaterials = materials;
        float most = float.MaxValue;
        int fit = i * Things.Length + thing;
        if (slotFit != null && thing >= 0 && fit >= 0 && fit < slotFit.Length && slotFit[fit] > 0f)
        {
            most = slotFit[fit];
        }
        else if (slotRoom != null && i < slotRoom.Length && slotRoom[i] > 0f && mesh != null)
        {
            float r = mesh.bounds.extents.magnitude;
            if (r > 1e-4f) most = slotRoom[i] / r;
        }
        float s = Mathf.Max(size.x, Mathf.Max(size.y, size.z));
        float k = s > most ? most / Mathf.Max(s, 1e-4f) : 1f;
        slot.transform.localScale = size * k;
    }

    // A thing's look, from its prefab: its mesh, its materials and its mesh's scale there.
    private static bool LookOf(int thing, out Mesh mesh, out Material[] materials, out Vector3 size)
    {
        mesh = null;
        materials = null;
        size = Vector3.one;
        if (thing < 0) return false;
        (Mesh mesh, Material[] materials, Vector3 scale) got;
        if (looks.TryGetValue(thing, out got) && got.mesh != null)
        {
            mesh = got.mesh;
            materials = got.materials;
            size = got.scale;
            return true;
        }
        GameObject prefab = PrefabOf(ThingPrefab(thing));
        if (prefab == null) return false;
        MeshFilter mf = prefab.GetComponentInChildren<MeshFilter>(true);
        if (mf == null || mf.sharedMesh == null) return false;
        MeshRenderer mr = mf.GetComponent<MeshRenderer>();
        mesh = mf.sharedMesh;
        materials = mr != null ? mr.sharedMaterials : null;
        Vector3 s = Vector3.one;
        for (Transform t = mf.transform; t != null && t != prefab.transform; t = t.parent)
        {
            s = Vector3.Scale(s, t.localScale);
        }
        size = s;
        looks[thing] = (mesh, materials, size);
        return true;
    }

    private static void Buzz(XRNode node, float strength, float seconds)
    {
        InputDevice device = InputDevices.GetDeviceAtXRNode(node);
        if (device.isValid) device.SendHapticImpulse(0, strength, seconds);
    }

    // For tests: fills it with these things (by label), or with this many crystals.
    public void FillForTest(IList<string> labels)
    {
        if (!Yours || labels == null) return;
        Clear();
        for (int i = 0; i < labels.Count; i++)
        {
            for (int t = 0; t < Things.Length; t++)
            {
                if (Things[t].label == labels[i])
                {
                    Added(t);
                    break;
                }
            }
        }
    }

    public void FillForTest(int n)
    {
        if (!Yours) return;
        Clear();
        for (int i = 0; i < n; i++) Added(0);
    }

    private void Clear()
    {
        if (Live)
        {
            if (!Object.HasStateAuthority) return;
            for (int i = 0; i < Most; i++) Inside.Set(i, 0);
            Held = 0;
        }
        else
        {
            inside.Clear();
        }
        Show();
    }
}
