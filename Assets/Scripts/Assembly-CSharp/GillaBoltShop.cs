// ORIGINAL PROJECT ATTRIBUTION
// Please preserve the original developer credits and attribution.
// This project contains substantial restoration, development,
// optimization, and implementation work by the credited developer.
// Future modifications and contributions should retain existing
// attribution and acknowledge the original work.

// Reconstructed from the IL2CPP build (decompiled, not the original source).
// The bolt shop on the recycler's front: a touch screen in the Gilla boards' look (black, thin light outlines, white
// pixel letters). BOLT SHOP / GILLA-RECYCLE, the page ("1 OF 2") and NEXT PAGE along the top, your bolts top right;
// a 3 x 2 grid of tiles (each thing for sale as its own model, its name and price tag under it); on the right what's
// picked (its name, what it does, its price), the hold bar and the BUY button, held to buy for bolts (Coins.SpendBolts).
// What's bought drops in the tray.
using System;
using System.Collections.Generic;
using System.Linq;
using Fusion;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.Rendering;
using UnityEngine.XR;

[ExecuteAlways]
public class GillaBoltShop : MonoBehaviour
{
    public class Item
    {
        public string name;
        public string label;
        public string line1;
        public string line2;
        public int price;
        // How big its model's shown on its tile, as a share of the tile (1: as big as it fits).
        public float tileSize = 1f;
    }

    private class Tile
    {
        public GameObject root;
        public GameObject model;
        public float pop;
        public float k;
        public float kV;
        public Vector2 lean;
        public Vector2 leanV;
    }

    // What's for sale, in its tiles' order (six to a page). A thing's GillaItem pays SellBack of its price back at a
    // recycler (GillaSetup.ShopItems sets it): egg 2, bear trap 12, dynamite 18, wood pickaxe 35, metal pickaxe 140,
    // backpack 52; the pickaxe (GillaPickaxe) 15; the newer build's obsidian pickaxe 280, tactical backpack 175, tablet 21.
    public static readonly Item[] Catalog = new Item[]
    {
        new Item { name = "Egg", label = "EGG", price = 5, tileSize = 0.6f,
            line1 = "THROW IT AT SOMEONE.", line2 = "IT BREAKS ON THEM, AND THEY WEAR IT FOR A WHILE." },
        new Item { name = "BearTrap", label = "BEAR TRAP", price = 35, tileSize = 1f,
            line1 = "LAY IT FLAT AND IT SETS ITSELF.", line2 = "IT KILLS AN APE THAT STEPS IN IT, AND HOLDS A MONSTER." },
        new Item { name = "Dynamite", label = "DYNAMITE", price = 50, tileSize = 0.9f,
            line1 = "THE BUTTON ON TOP LIGHTS IT.", line2 = "5 SECONDS, THEN BOOM: DON'T BE HOLDING IT." },
        new Item { name = "WoodPickaxe", label = "WOOD PICKAXE", price = 100, tileSize = 1f,
            line1 = "SWING IT AT THE ORE IN THE MINE.", line2 = "IT BREAKS A ROCK IN 5 HITS." },
        new Item { name = "MetalPickaxe", label = "METAL PICKAXE", price = 400, tileSize = 1f,
            line1 = "SWING IT AT THE ORE IN THE MINE.", line2 = "IT BREAKS A ROCK IN 2 HITS, SPARKS FLYING." },
        new Item { name = "Backpack", label = "BACKPACK", price = 150, tileSize = 0.9f,
            line1 = "LET GO OF IT OVER YOUR SHOULDER TO WEAR IT.", line2 = "IT HOLDS 20 CRYSTALS AND NUGGETS." },
        new Item { name = "Pickaxe", label = "PICKAXE", price = 43, tileSize = 1f,
            line1 = "A SPIKE AND A CHISEL ON A HANDLE.", line2 = "IT GOES INTO APES AND MONSTERS ALIKE." },
        new Item { name = "ObsidianPickaxe", label = "OBSIDIAN PICKAXE", price = 800, tileSize = 1f,
            line1 = "SWING IT AT THE ORE IN THE MINE.", line2 = "IT BREAKS A ROCK IN 1 HIT, SPARKS FLYING." },
        new Item { name = "TacticalBackpack", label = "TACTICAL BACKPACK", price = 500, tileSize = 0.9f,
            line1 = "LET GO OF IT OVER YOUR SHOULDER TO WEAR IT.", line2 = "IT HOLDS 100 CRYSTALS AND NUGGETS." },
        new Item { name = "Tablet", label = "TABLET", price = 60, tileSize = 0.8f,
            line1 = "A MAP OF THE FLOOR ROUND YOU.", line2 = "IT SHOWS THE OTHERS, AND THE MONSTERS." },
    };

    // No longer sold, but still known: a recycler still pays SellBack for them.
    public static readonly Item[] Retired = new Item[0];

    public const float SellsBack = 0.35f;

    [Header("Parts (GillaSetup.Recycler builds them)")]
    [Tooltip("The screen: a quad, its front -Z, scaled to the screen's size.")]
    public Renderer screen;
    [Tooltip("Where what's bought drops in: the recycler's tray.")]
    public Transform tray;
    [Tooltip("The points that poke it (the first-person ape's index fingertips); if none, the old BUY key's.")]
    public Transform[] fingertips = new Transform[0];
    [Tooltip("Assets/Gilla/Fonts: the title's (PixelOperatorHB8), and everything else's (GillaLCD).")]
    public TextAsset titleFont;
    [Tooltip("Assets/Gilla/Fonts: the title's (PixelOperatorHB8), and everything else's (GillaLCD).")]
    public TextAsset textFont;
    public AudioClip buySound;
    public AudioClip denySound;
    [Tooltip("A tile poked, a finger coming over one, the button starting to fill.")]
    public AudioClip clickSound;
    [Tooltip("A tile poked, a finger coming over one, the button starting to fill.")]
    public AudioClip hoverSound;
    [Tooltip("A tile poked, a finger coming over one, the button starting to fill.")]
    public AudioClip fillSound;
    [Tooltip("It boots when your head comes this close (m) in front of it, and goes dark past WakeRange + 1.")]
    public float wakeRange = 2.6f;
    [Tooltip("Between one buy and the next (s): a held finger doesn't empty your bolts.")]
    public float buyEvery = 1.2f;
    [Header("Its first keys (hidden as it starts: the tiles and the button took over)")]
    public PressKey buyKey;
    public Renderer buyCap;
    public PressKey nextKey;
    public Renderer nextCap;
    public AudioClip nextSound;

    // The screen's pixels: 16:9, as its quad (0.72 x 0.405 m).
    private const int W = 512;
    private const int H = 288;
    private const int Cols = 3;
    private const int Rows = 2;
    private const int PerPage = Cols * Rows;
    private const int TileW = 104;
    private const int TileH = 114;
    private const int GapX = 8;
    private const int GapY = 6;
    private const int GridX = 12;
    private const int GridY = 42;
    private const int ModelH = 74;
    private const float FillSeconds = 0.9f;
    private const float PopSeconds = 1.2f;
    private const float BannerSeconds = 2.5f;
    private static readonly RectInt NextRect = new RectInt(300, 8, 84, 20);
    private static readonly RectInt WalletRect = new RectInt(404, 8, 96, 20);
    private static readonly RectInt InfoRect = new RectInt(352, 42, 148, 132);
    private static readonly RectInt BarRect = new RectInt(352, 180, 148, 6);
    private static readonly RectInt ButtonRect = new RectInt(352, 192, 148, 64);
    private static readonly RectInt BannerRect = new RectInt(352, 262, 148, 16);
    private static readonly int BaseMap = Shader.PropertyToID("_BaseMap");
    // The Gilla boards' look (GillaBoardLook): black, light lines, white letters.
    private static readonly Color32 Black = new Color32(6, 6, 6, 255);
    private static readonly Color32 Scan = new Color32(13, 13, 13, 255);
    private static readonly Color32 Line = GillaBoardLook.Solid;
    private static readonly Color32 Dim = new Color32(96, 96, 96, 255);
    private static readonly Color32 Dark = new Color32(40, 40, 40, 255);
    private static readonly Color32 Bright = new Color32(255, 255, 255, 255);
    private static readonly Color32 Warn = new Color32(220, 70, 60, 255);
    private static readonly Color32 Grey = new Color32(70, 70, 70, 255);
    private static readonly Color32[] Plain = GillaBoardLook.Soft;
    private static readonly Color32[] Picked = GillaBoardLook.White;
    private static readonly Color32[] DimText = GillaBoardLook.Dim;
    private static readonly Color32[] Warning = new Color32[] { new Color32(255, 150, 140, 255), new Color32(220, 70, 60, 255) };
    private static readonly Color32[] DarkText = new Color32[] { new Color32(70, 70, 70, 255), new Color32(70, 70, 70, 255) };
    private static readonly Color32[] BoltText = new Color32[] { new Color32(250, 252, 255, 255), new Color32(200, 210, 222, 255) };
    private static readonly Color32 BoltTag = new Color32(120, 120, 120, 255);
    private static readonly Color32 BoltTagPicked = GillaBoardLook.Solid;

    private Texture2D tex;
    private Color32[] px;
    private MaterialPropertyBlock block;
    private ScreenFont title;
    private ScreenFont text;
    private Transform tileRoot;
    private readonly List<Tile> tiles = new List<Tile>();
    private int selected;
    private int page;
    private float awake;
    private float holdFill;
    private float nextBuy;
    private float pressFlash;
    private float bannerUntil;
    private bool wanted;
    private bool mouseDown;
    private bool dirty = true;
    // Only an animation moved (waking, a tile popping, the flash, the hold bar): drawn at most
    // AnimDrawEvery apart, where dirty (a real change) draws at once. Stays set till it's drawn.
    private bool animDirty;
    private float drawnAt = -1f;
    private const float AnimDrawEvery = 0.03f;
    private Color32[] darkTitle;
    // The tile hovered (its place in Catalog, -1: none), worked out once each time hovered changes.
    private string hoverSeen;
    private int hoverTile = -1;
    private string banner = "";
    private string hovered = "";
    private string pressedThing = "";
    private bool bannerBad;
    private Vector3 overAt;
    private readonly bool[] down = new bool[2];
    private readonly string[] downOn = new string[] { "", "" };
    private int shownBolts = -1;

    // Everything it sells or has sold (what a recycler pays back for).
    public static IEnumerable<Item> Known
    {
        get { return Catalog.Concat(Retired); }
    }

    public int Selected { get { return selected; } }
    public string Banner { get { return Time.time < bannerUntil ? banner : ""; } }
    public bool IsOn { get { return awake >= 1f; } }
    // The page shown (0: the first), and how many there are.
    public int Page { get { return page; } }
    public static int Pages { get { return Mathf.Max(1, (Catalog.Length + PerPage - 1) / PerPage); } }

    // What a recycler pays back for one, in bolts (its price x SellsBack, at least 1); 0 if it isn't the shop's.
    public static int SellBack(string name)
    {
        foreach (Item item in Known)
        {
            if (item.name == name)
            {
                int v = Mathf.RoundToInt(item.price * SellsBack);
                return v > 1 ? v : 1;
            }
        }
        return 0;
    }

    // Whether the shop sells something by this label (what's lying about isn't counted as the map's scrap).
    public static bool Sells(string label)
    {
        return Array.Exists(Catalog, i => i.label == label);
    }

    // The prefab of what it sells (GillaSpawnables), by the item's name: the spawnable whose GillaItem has its label,
    // else the spawnable of that name.
    public static GameObject PrefabOf(string name)
    {
        GillaSpawnables sp = GillaSpawnables.Get();
        if (sp == null || string.IsNullOrEmpty(name))
            return null;
        string label = null;
        foreach (Item item in Known)
        {
            if (item.name == name)
            {
                label = item.label;
                break;
            }
        }
        GameObject[] all = new GameObject[] { sp.dynamite, sp.dummy, sp.egg, sp.bearTrap, sp.pickaxe, sp.woodPickaxe, sp.metalPickaxe, sp.backpack,
            sp.obsidianPickaxe, sp.tacticalBackpack, sp.tablet };
        if (label != null)
        {
            for (int i = 0; i < all.Length; i++)
            {
                GameObject p = all[i];
                GillaItem gi;
                if (p != null && p.TryGetComponent<GillaItem>(out gi) && gi.label == label)
                    return p;
            }
        }
        switch (name)
        {
            case "Dynamite": return sp.dynamite;
            case "Dummy": return sp.dummy;
            case "Egg": return sp.egg;
            case "BearTrap": return sp.bearTrap;
            case "Pickaxe": return label == null ? sp.pickaxe : null;
            case "WoodPickaxe": return label == null ? sp.woodPickaxe : null;
            case "MetalPickaxe": return label == null ? sp.metalPickaxe : null;
            case "Backpack": return label == null ? sp.backpack : null;
            case "ObsidianPickaxe": return label == null ? sp.obsidianPickaxe : null;
            case "TacticalBackpack": return label == null ? sp.tacticalBackpack : null;
            case "Tablet": return label == null ? sp.tablet : null;
        }
        return null;
    }

    private static Color32 C(byte r, byte g, byte b)
    {
        return new Color32(r, g, b, 255);
    }

    private void OnEnable()
    {
        title = titleFont != null ? new ScreenFont(titleFont.text) : null;
        text = textFont != null ? new ScreenFont(textFont.text) : null;
        dirty = true;
        if (!Application.isPlaying)
        {
            // In the editor, the screen as it looks awake (no tiles' models).
            awake = 1f;
            if (screen != null)
                Draw();
            return;
        }
        Coins.Changed += OnCoins;
    }

    private void OnDisable()
    {
        Coins.Changed -= OnCoins;
        if (Application.isPlaying && tileRoot != null)
        {
            for (int i = 0; i < tiles.Count; i++)
            {
                if (tiles[i].root != null)
                    tiles[i].root.SetActive(false);
            }
        }
    }

    private void OnDestroy()
    {
        if (tex != null)
        {
            if (Application.isPlaying)
                Destroy(tex);
            else
                DestroyImmediate(tex);
        }
    }

    private void OnCoins()
    {
        dirty = true;
    }

    private void Start()
    {
        if (!Application.isPlaying)
            return;
        // The old keys are hidden: the tiles and the button took over.
        if (buyKey != null)
            buyKey.gameObject.SetActive(false);
        if (nextKey != null)
            nextKey.gameObject.SetActive(false);
        if (buyCap != null)
            buyCap.enabled = false;
        if (nextCap != null)
            nextCap.enabled = false;
        if (screen == null)
            return;
        GameObject root = new GameObject("BoltShopTiles");
        tileRoot = root.transform;
        tileRoot.SetParent(transform, false);
        tileRoot.SetPositionAndRotation(screen.transform.position, screen.transform.rotation);
        Vector3 ls = transform.lossyScale;
        tileRoot.localScale = new Vector3(ls.x != 0f ? 1f / ls.x : 1f, ls.y != 0f ? 1f / ls.y : 1f, ls.z != 0f ? 1f / ls.z : 1f);
        root.layer = screen.gameObject.layer;
        tiles.Clear();
        for (int i = 0; i < Catalog.Length; i++)
            tiles.Add(MakeTile(i));
        string[] missing = Catalog.Where(c => PrefabOf(c.name) == null).Select(c => c.name).ToArray();
        if (missing.Length > 0)
            Debug.LogWarning("[GillaBoltShop] no prefab in GillaSpawnables for " + string.Join(", ", missing) + ": SOLD OUT");
        awake = 0f;
        Draw();
    }

    private void Update()
    {
        if (!Application.isPlaying || screen == null)
            return;
        float dt = Time.deltaTime;
        float before = awake;
        Wake(dt);
        if (awake <= 0f && before <= 0f)
        {
            ShowTiles(dt);
            return;
        }
        if (awake >= 1f)
            Touch(dt);
        if (banner.Length > 0 && bannerUntil <= Time.time)
        {
            banner = "";
            dirty = true;
        }
        if (pressFlash > 0f)
        {
            pressFlash -= dt;
            animDirty = true;
        }
        if (Coins.Bolts != shownBolts)
            dirty = true;
        ShowTiles(dt);
        if (dirty || (animDirty && Time.unscaledTime - drawnAt >= AnimDrawEvery))
            Draw();
    }

    // On as your head comes near its front; off past WakeRange + 1.
    private void Wake(float dt)
    {
        Camera cam = Camera.main;
        bool want = false;
        if (cam != null && tileRoot != null)
        {
            Vector3 local = tileRoot.InverseTransformPoint(cam.transform.position);
            float d = local.magnitude;
            bool front = local.z < 0.05f;
            want = front && d < wakeRange || wanted && d < wakeRange + 1f;
        }
        if (want != wanted)
        {
            wanted = want;
            if (want)
                PopPage();
            else
                holdFill = 0f;
        }
        float target = want ? 1f : 0f;
        float b = awake;
        awake = Mathf.MoveTowards(awake, target, dt / (want ? 0.6f : 0.3f));
        // fully on or off: drawn at once (asleep it stops drawing); on the way, as an animation
        if (awake != b)
        {
            if (awake <= 0f || awake >= 1f)
                dirty = true;
            else
                animDirty = true;
        }
    }

    private void PopPage()
    {
        for (int i = 0; i < tiles.Count; i++)
            tiles[i].pop = (i % PerPage) * -0.08f;
    }

    private Transform[] Tips()
    {
        if (fingertips != null && fingertips.Length > 0)
            return fingertips;
        if (buyKey != null && buyKey.fingertips != null)
            return buyKey.fingertips;
        return new Transform[0];
    }

    private void Touch(float dt)
    {
        string hover = "";
        bool holding = false;
        Transform[] tips = Tips();
        for (int i = 0; i < 2; i++)
        {
            bool press = false;
            string a = "";
            if (i < tips.Length && tips[i] != null)
            {
                Vector3 local = tileRoot.InverseTransformPoint(tips[i].position);
                a = Hit(ToPixel(local));
                float z = local.z;
                bool touching = z < 0.03f;
                if (touching && z > -0.08f && a.Length > 0)
                {
                    hover = a;
                    overAt = local;
                }
                press = touching && z > -0.015f && a.Length > 0;
                if (press)
                {
                    if (!down[i] || (a != downOn[i] && a != "button"))
                        Press(a, i);
                    if (a == "button")
                    {
                        Hold(dt, i);
                        holding = true;
                    }
                }
            }
            down[i] = press;
            downOn[i] = press ? a : "";
        }

        if (!XRSettings.isDeviceActive && Mouse.current != null && Camera.main != null && !GillaFreecam.On)
        {
            Camera cam = Camera.main;
            Ray ray = cam.ScreenPointToRay(Mouse.current.position.ReadValue());
            Plane plane = new Plane(-tileRoot.forward, tileRoot.position);
            bool pressed = Mouse.current.leftButton.isPressed;
            float enter;
            if (plane.Raycast(ray, out enter) && enter < 6f)
            {
                Vector3 local = tileRoot.InverseTransformPoint(ray.GetPoint(enter));
                string h = Hit(ToPixel(local));
                if (h.Length > 0)
                {
                    hover = h;
                    overAt = local;
                }
                if (pressed)
                {
                    if (!mouseDown && h.Length > 0)
                        Press(h, -1);
                    if (h == "button")
                    {
                        Hold(dt, -1);
                        holding = true;
                    }
                }
            }
            mouseDown = pressed;
        }

        if (!holding && holdFill > 0f)
        {
            holdFill = Mathf.MoveTowards(holdFill, 0f, dt * 3f);
            animDirty = true;
        }

        if (hover != hovered)
        {
            if ((hover.StartsWith("tile") && hover != "tile" + selected.ToString()) || hover == "next")
                Play(hoverSound, 0.25f);
            hovered = hover;
            dirty = true;
        }
    }

    // What's under this pixel: "tile<n>" (n: its place in Catalog), "next", "button" or nothing.
    private string Hit(Vector2Int at)
    {
        for (int s = 0; s < PerPage; s++)
        {
            int i = page * PerPage + s;
            if (i >= Catalog.Length)
                break;
            if (Inside(SlotRect(s), at))
                return "tile" + i.ToString();
        }
        if (Pages > 1 && Inside(NextRect, at))
            return "next";
        if (Inside(ButtonRect, at) || Inside(BarRect, at))
            return "button";
        return "";
    }

    private void Press(string thing, int finger)
    {
        pressedThing = thing;
        pressFlash = 0.15f;
        dirty = true;
        if (finger >= 0)
        {
            UnityEngine.XR.InputDevice device = InputDevices.GetDeviceAtXRNode(finger != 0 ? XRNode.RightHand : XRNode.LeftHand);
            device.SendHapticImpulse(0, 0.35f, 0.04f);
        }
        if (thing == "button")
            return;
        if (thing == "next")
        {
            Play(nextSound != null ? nextSound : clickSound, 0.8f);
            NextPage();
            return;
        }
        if (thing.StartsWith("tile"))
        {
            int i;
            if (int.TryParse(thing.Substring(4), out i))
            {
                Play(clickSound, 0.8f);
                Pick(i);
            }
        }
    }

    // Turns to the next page of tiles (after the last, the first).
    public void NextPage()
    {
        page = (page + 1) % Pages;
        holdFill = 0f;
        PopPage();
        dirty = true;
    }

    // Picks what the button buys (its place in Catalog); its page is shown.
    public void Pick(int i)
    {
        if (Catalog.Length == 0)
            return;
        i = Mathf.Clamp(i, 0, Catalog.Length - 1);
        if (i / PerPage != page)
        {
            page = i / PerPage;
            PopPage();
        }
        if (i != selected)
        {
            selected = i;
            holdFill = 0f;
            if (i < tiles.Count)
                tiles[i].pop = 0.6f;
        }
        dirty = true;
    }

    // The button held: it fills, and full it buys (again each BuyEvery while it's held).
    private void Hold(float dt, int finger)
    {
        if (Catalog.Length == 0)
            return;
        Item item = Catalog[Mathf.Clamp(selected, 0, Catalog.Length - 1)];
        int bolts = Coins.Bolts;
        float before = holdFill;
        if (bolts < item.price)
        {
            if (before == 0f || before >= 1f)
            {
                Say("NEED " + (item.price - bolts).ToString("N0") + " MORE BOLTS", true);
                Play(denySound, 0.7f);
            }
            holdFill = 0.001f;
            animDirty = true;
            return;
        }
        holdFill = Mathf.Min(before + dt / FillSeconds, 1f);
        if (before == 0f)
            Play(fillSound, 0.5f);
        if (finger >= 0)
        {
            UnityEngine.XR.InputDevice device = InputDevices.GetDeviceAtXRNode(finger != 0 ? XRNode.RightHand : XRNode.LeftHand);
            device.SendHapticImpulse(0, holdFill * 0.3f + 0.1f, dt * 1.5f);
        }
        animDirty = true;
        if (holdFill >= 1f && nextBuy <= Time.time)
            Buy();
    }

    // Buys what's picked, for bolts, into the tray. False (and it says why) if it can't.
    public bool Buy()
    {
        if (Catalog.Length == 0 || Time.time < nextBuy)
            return false;
        nextBuy = Time.time + buyEvery;
        Item item = Catalog[Mathf.Clamp(selected, 0, Catalog.Length - 1)];
        int bolts = Coins.Bolts;
        if (bolts < item.price)
        {
            Say("NEED " + (item.price - bolts).ToString("N0") + " MORE BOLTS", true);
            Play(denySound, 0.7f);
            return false;
        }
        string why;
        if (!Spawn(item, out why))
        {
            Say(why, true);
            Play(denySound, 0.7f);
            return false;
        }
        Coins.SpendBolts(item.price, item.name);
        Say(item.label + " IN THE TRAY", false);
        Play(buySound, 0.8f);
        if (selected < tiles.Count)
            tiles[selected].pop = 0.5f;
        dirty = true;
        return true;
    }

    private void Say(string s, bool bad)
    {
        banner = s ?? "";
        bannerBad = bad;
        bannerUntil = Time.time + BannerSeconds;
        dirty = true;
    }

    private void Play(AudioClip clip, float volume)
    {
        if (clip == null)
            return;
        Vector3 at = screen != null ? screen.transform.position : transform.position;
        Sfx.Play(new AudioClip[] { clip }, at, volume, 0.97f, 1.03f);
    }

    private bool Spawn(Item item, out string why)
    {
        why = null;
        GameObject prefab = PrefabOf(item.name);
        if (prefab == null)
        {
            why = "SOLD OUT IN THIS BUILD";
            return false;
        }
        bool upright = item.name == "BearTrap" || item.name == "Backpack" || item.name == "TacticalBackpack";
        Vector3 pos;
        Quaternion rot;
        PutClear(prefab, upright, out pos, out rot);

        NetworkBootstrap boot = NetworkBootstrap.Instance;
        NetworkRunner runner = boot != null ? boot.Runner : null;
        if (runner != null && runner.IsRunning)
        {
            if (boot.Joining)
            {
                why = "STILL JOINING - TRY AGAIN";
                return false;
            }
            NetworkObject netObj;
            if (prefab.TryGetComponent<NetworkObject>(out netObj))
            {
                NetworkObject spawned = runner.Spawn(netObj, pos, rot, null, null, (NetworkSpawnFlags)4);
                if (spawned != null)
                    return true;
            }
            why = "THAT DIDN'T WORK";
            return false;
        }
        GameObject go = UnityEngine.Object.Instantiate<GameObject>(prefab, pos, rot);
        go.name = prefab.name;
        return true;
    }

    // Where in the tray it goes, lying flat along it (or as it stands, turned along it), clear of what's there.
    private void PutClear(GameObject prefab, bool upright, out Vector3 at, out Quaternion turn)
    {
        Vector3 mid;
        Vector3 size;
        if (!ShapeOf(prefab, out mid, out size))
        {
            mid = Vector3.zero;
            size = Vector3.one * 0.15f;
        }
        Transform t = tray != null ? tray : transform;
        Vector3 along = Vector3.ProjectOnPlane(t.right, Vector3.up);
        if (along.sqrMagnitude < 1e-6f)
            along = Vector3.right;
        along.Normalize();
        Vector3 front = Vector3.Cross(along, Vector3.up).normalized;
        Quaternion lie;
        if (upright)
            lie = size.x >= size.z ? Quaternion.LookRotation(front, Vector3.up) : Quaternion.LookRotation(along, Vector3.up);
        else
            lie = Flat(size, along, front);
        Vector3 half = size * 0.5f;
        float up = Reach(Vector3.up, lie, half);
        float step = Reach(along, lie, half) * 2f + 0.02f;
        Vector3 base0 = (tray != null ? tray.position : transform.position + Vector3.up) + Vector3.up * (up + 0.01f);
        float[] offsets = new float[] { 0f, -1f, 1f, -2f, 2f };
        Vector3 centre = base0;
        bool clear = false;
        for (int i = 0; i < offsets.Length && !clear; i++)
        {
            Vector3 c = base0 + along * (offsets[i] * step);
            if (!Occupied(c, half, lie))
            {
                centre = c;
                clear = true;
            }
        }
        if (!clear)
            centre = base0 + Vector3.up * (up * 2f + 0.02f);
        turn = lie;
        at = centre - lie * mid;
    }

    // How far the box (its half sizes, turned by lie) reaches from its middle along d.
    private static float Reach(Vector3 d, Quaternion lie, Vector3 half)
    {
        return Mathf.Abs(Vector3.Dot(lie * Vector3.right, d)) * half.x
            + Mathf.Abs(Vector3.Dot(lie * Vector3.up, d)) * half.y
            + Mathf.Abs(Vector3.Dot(lie * Vector3.forward, d)) * half.z;
    }

    // Another item in the way there.
    private static bool Occupied(Vector3 centre, Vector3 half, Quaternion lie)
    {
        Collider[] hits = Physics.OverlapBox(centre, half, lie, ~0, QueryTriggerInteraction.Ignore);
        for (int i = 0; i < hits.Length; i++)
        {
            if (hits[i] != null && hits[i].GetComponentInParent<GillaItem>() != null)
                return true;
        }
        return false;
    }

    // Its renderers' box in its own (root) space: middle and size. False if it has none.
    private static bool ShapeOf(GameObject prefab, out Vector3 mid, out Vector3 size)
    {
        mid = Vector3.zero;
        size = Vector3.zero;
        if (prefab == null)
            return false;
        Transform root = prefab.transform;
        bool any = false;
        Bounds b = new Bounds();
        foreach (MeshFilter mf in prefab.GetComponentsInChildren<MeshFilter>(true))
        {
            if (mf.sharedMesh == null || mf.GetComponent<MeshRenderer>() == null || !Shown(mf.transform, root))
                continue;
            Bounds m = mf.sharedMesh.bounds;
            Box(root, mf.transform, m.center, m.extents, ref any, ref b);
        }
        foreach (SkinnedMeshRenderer smr in prefab.GetComponentsInChildren<SkinnedMeshRenderer>(true))
        {
            if (smr.sharedMesh == null || !Shown(smr.transform, root))
                continue;
            Bounds m = smr.sharedMesh.bounds;
            Box(root, smr.transform, m.center, m.extents, ref any, ref b);
        }
        if (!any)
            return false;
        mid = b.center;
        size = b.size;
        return true;
    }

    private static void Box(Transform root, Transform t, Vector3 c, Vector3 e, ref bool any, ref Bounds b)
    {
        Matrix4x4 m = root.worldToLocalMatrix * t.localToWorldMatrix;
        for (int i = 0; i < 8; i++)
        {
            Vector3 corner = c + Vector3.Scale(e, new Vector3((i & 1) == 0 ? -1f : 1f, (i & 2) == 0 ? -1f : 1f, (i & 4) == 0 ? -1f : 1f));
            Vector3 p = m.MultiplyPoint3x4(corner);
            if (!any)
            {
                b = new Bounds(p, Vector3.zero);
                any = true;
            }
            else
            {
                b.Encapsulate(p);
            }
        }
    }

    private static bool Shown(Transform t, Transform root)
    {
        while (t != null)
        {
            if (!t.gameObject.activeSelf)
                return false;
            if (t == root)
                return true;
            t = t.parent;
        }
        return true;
    }

    // A turn that lays a box of this size flat: its longest side along, its shortest up.
    private static Quaternion Flat(Vector3 size, Vector3 along, Vector3 front)
    {
        int[] order = new int[] { 0, 1, 2 };
        Array.Sort(order, (a, c) => size[c].CompareTo(size[a]));
        int longest = order[0];
        int middle = order[1];
        int shortest = order[2];
        Vector3[] world = new Vector3[3];
        world[longest] = along;
        world[shortest] = Vector3.up;
        world[middle] = front;
        // Keep it a turn (right-handed): x cross y must be z.
        if (Vector3.Dot(Vector3.Cross(world[0], world[1]), world[2]) < 0f)
            world[middle] = -front;
        return Quaternion.LookRotation(world[2], world[1]);
    }

    // What a recycler pays back for it, if it's a thing a recycler takes.
    private static int PaysBack(Item item)
    {
        GameObject prefab = PrefabOf(item.name);
        GillaItem gi = prefab != null ? prefab.GetComponent<GillaItem>() : null;
        if (gi != null && gi.recycles)
            return SellBack(item.name);
        return 0;
    }

    // ---------------------------------------------------------------- the tiles' models

    private Tile MakeTile(int i)
    {
        Tile t = new Tile();
        t.root = new GameObject("Tile" + i.ToString());
        t.root.layer = tileRoot.gameObject.layer;
        t.root.transform.SetParent(tileRoot, false);
        t.root.transform.localPosition = ModelAt(i % PerPage);
        t.pop = (i % PerPage) * -0.08f;
        Item item = Catalog[i];
        GameObject prefab = PrefabOf(item.name);
        if (prefab != null)
        {
            GameObject look = Looks(prefab);
            if (look != null)
            {
                GameObject model = new GameObject("Model");
                model.layer = t.root.layer;
                model.transform.SetParent(t.root.transform, false);
                look.transform.SetParent(model.transform, false);
                Bounds b;
                if (BoundsOf(look, out b))
                {
                    float tilePx = Mathf.Min(TileW - 16, ModelH - 6);
                    float metres = tilePx * (Size.x / W) * 0.85f * Mathf.Max(item.tileSize, 0.1f);
                    float scale = metres / Mathf.Max(b.size.x, b.size.y, b.size.z, 0.01f);
                    look.transform.localScale = Vector3.one * scale;
                    look.transform.localPosition = -b.center * scale;
                }
                SetLayer(look, t.root.layer);
                t.model = model;
                model.transform.localRotation = Quaternion.Euler(0f, i * 40f, 0f);
            }
        }
        t.root.SetActive(false);
        return t;
    }

    // A copy of how it looks: its meshes and materials only (nothing of what it does).
    private static GameObject Looks(GameObject prefab)
    {
        if (prefab == null)
            return null;
        Transform top = prefab.transform;
        GameObject look = new GameObject(prefab.name + " (look)");
        int parts = 0;
        foreach (MeshFilter mf in prefab.GetComponentsInChildren<MeshFilter>(true))
        {
            MeshRenderer mr = mf.GetComponent<MeshRenderer>();
            if (mr == null || !mr.enabled || mf.sharedMesh == null || !Shown(mf.transform, top))
                continue;
            Part(look.transform, top, mf.transform, mf.sharedMesh, mr.sharedMaterials);
            parts++;
        }
        foreach (SkinnedMeshRenderer smr in prefab.GetComponentsInChildren<SkinnedMeshRenderer>(true))
        {
            if (!smr.enabled || smr.sharedMesh == null || !Shown(smr.transform, top))
                continue;
            Part(look.transform, top, smr.transform, smr.sharedMesh, smr.sharedMaterials);
            parts++;
        }
        if (parts == 0)
        {
            UnityEngine.Object.Destroy(look);
            return null;
        }
        return look;
    }

    private static void Part(Transform look, Transform top, Transform t, Mesh mesh, Material[] materials)
    {
        GameObject part = new GameObject(t.name);
        Transform pt = part.transform;
        pt.SetParent(look, false);
        pt.localPosition = top.InverseTransformPoint(t.position);
        pt.localRotation = Quaternion.Inverse(top.rotation) * t.rotation;
        pt.localScale = Scale(t, top);
        part.AddComponent<MeshFilter>().sharedMesh = mesh;
        MeshRenderer r = part.AddComponent<MeshRenderer>();
        r.sharedMaterials = materials;
        r.shadowCastingMode = ShadowCastingMode.Off;
        r.receiveShadows = false;
        r.lightProbeUsage = LightProbeUsage.Off;
        r.reflectionProbeUsage = ReflectionProbeUsage.Off;
    }

    // Its scale in top's space: every scale from it up to top.
    private static Vector3 Scale(Transform t, Transform top)
    {
        Vector3 s = Vector3.one;
        while (t != null && t != top)
        {
            s = Vector3.Scale(s, t.localScale);
            t = t.parent;
        }
        return s;
    }

    private static bool BoundsOf(GameObject look, out Bounds b)
    {
        b = new Bounds();
        bool any = false;
        Transform root = look.transform;
        foreach (MeshFilter mf in look.GetComponentsInChildren<MeshFilter>(true))
        {
            if (mf.sharedMesh == null)
                continue;
            Bounds m = mf.sharedMesh.bounds;
            Box(root, mf.transform, m.center, m.extents, ref any, ref b);
        }
        return any;
    }

    private static void SetLayer(GameObject go, int layer)
    {
        go.layer = layer;
        foreach (Transform c in go.transform)
            SetLayer(c.gameObject, layer);
    }

    // The tile under a finger: "tile<n>" read back to n, only when hovered is a new string (not every frame).
    private int HoverTile()
    {
        if (!ReferenceEquals(hovered, hoverSeen))
        {
            hoverSeen = hovered;
            hoverTile = -1;
            for (int j = 0; j < tiles.Count; j++)
            {
                if (hovered == "tile" + j.ToString())
                {
                    hoverTile = j;
                    break;
                }
            }
        }
        return hoverTile;
    }

    private void ShowTiles(float dt)
    {
        int hovering = HoverTile();
        for (int i = 0; i < tiles.Count; i++)
        {
            Tile t = tiles[i];
            if (t.root == null)
                continue;
            bool show = awake >= 1f && t.model != null && i / PerPage == page;
            if (t.root.activeSelf != show)
                t.root.SetActive(show);
            if (!show)
                continue;
            if (t.pop < 1f)
                animDirty = true;
            t.pop = Mathf.Min(t.pop + dt / PopSeconds, 1f);
            int slot = i % PerPage;
            bool sel = i == selected;
            bool hover = i == hovering;
            Spring(ref t.k, ref t.kV, sel ? 1f : (hover ? 0.5f : 0f), 18f, 0.45f, dt);
            Vector2 lean = Vector2.zero;
            if (hover)
            {
                Vector3 c = ModelAt(slot);
                Vector2 d = new Vector2(overAt.x - c.x, overAt.y - c.y);
                float r = TileW * (Size.x / W) * 0.5f;
                lean = Vector2.ClampMagnitude(d / Mathf.Max(r, 0.001f), 1f) * 18f;
            }
            Spring2(ref t.lean, ref t.leanV, lean, 14f, 0.5f, dt);
            Transform tr = t.root.transform;
            tr.localPosition = ModelAt(slot);
            tr.localRotation = Quaternion.Euler(-t.lean.y, t.lean.x, 0f);
            tr.localScale = Vector3.one * Mathf.Max(Elastic(t.pop) * (1f + 0.15f * t.k), 0.0001f);
            t.model.transform.Rotate(0f, dt * (sel ? 70f : 35f), 0f, Space.Self);
        }
    }

    // A tile's model's place (by its place on the page): over its tile, above its name, out from the screen.
    private Vector3 ModelAt(int slot)
    {
        RectInt r = SlotRect(slot);
        Vector3 p = ToLocal(new Vector2(r.x + r.width * 0.5f, r.y + 4 + ModelH * 0.5f));
        p.z = -0.045f;
        return p;
    }

    private static void Spring(ref float p, ref float v, float target, float w, float z, float dt)
    {
        v += (-(2f * z * w) * v - w * w * (p - target)) * dt;
        p += v * dt;
    }

    private static void Spring2(ref Vector2 p, ref Vector2 v, Vector2 target, float w, float z, float dt)
    {
        v += (-(2f * z * w) * v - w * w * (p - target)) * dt;
        p += v * dt;
    }

    private static float Elastic(float k)
    {
        float r = 0f;
        if (0f < k)
        {
            r = 1f;
            if (k < 1f)
                r = Mathf.Pow(2f, k * -10f) * Mathf.Sin((k * 10f - 0.75f) * 2.0943952f) + 1f;
        }
        return r;
    }

    // ---------------------------------------------------------------- the screen

    private void Draw()
    {
        dirty = false;
        animDirty = false;
        drawnAt = Time.unscaledTime;
        shownBolts = Coins.Bolts;
        if (screen == null)
            return;
        if (tex == null)
        {
            // No mip chain: it's redrawn on the CPU, and mips were rebuilt on every Apply.
            tex = new Texture2D(W, H, TextureFormat.RGBA32, false);
            tex.filterMode = FilterMode.Point;
            tex.wrapMode = TextureWrapMode.Clamp;
            tex.hideFlags = HideFlags.DontSave;
            tex.name = "GillaBoltShop";
            px = new Color32[W * H];
        }
        GillaBoardLook.Clear(px, W, H);
        if (awake >= 1f)
        {
            DrawUi();
        }
        else
        {
            if (darkTitle == null)
                darkTitle = new Color32[] { Dark, Dark };
            Text(title, W / 2, H / 2 - 8, "BOLT SHOP", darkTitle, 3, true);
            if (awake > 0f)
            {
                int top = Mathf.RoundToInt(Mathf.SmoothStep(0f, 1f, awake) * H);
                DrawUi();
                for (int y = top; y < H; y++)
                {
                    Color32 c = (y & 1) == 0 ? Black : Scan;
                    int row = (H - 1 - y) * W;
                    for (int x = 0; x < W; x++)
                        px[row + x] = c;
                }
                FillRect(new RectInt(0, Mathf.Min(top, H - 2), W, 2), Line);
            }
        }
        tex.SetPixels32(px);
        tex.Apply(false);
        if (block == null)
            block = new MaterialPropertyBlock();
        screen.GetPropertyBlock(block);
        block.SetTexture(BaseMap, tex);
        screen.SetPropertyBlock(block);
    }

    private void DrawUi()
    {
        GillaBoardLook.Frame(px, W, H, 3);

        // The top: BOLT SHOP, GILLA-RECYCLE, the page, NEXT PAGE, and your bolts.
        Text(title, 12, 10, "BOLT SHOP", Picked, 2, false);
        int tw = title != null ? title.Measure("BOLT SHOP", 2) : PixelFont.Measure("BOLT SHOP", 2);
        int sx = 12 + tw + 10;
        Text(text, sx, 16, "GILLA-RECYCLE", DimText, 1, false);
        int pages = Pages;
        string pageWords = (page + 1).ToString() + " OF " + pages.ToString();
        int px0 = Mathf.Max(sx + Measure("GILLA-RECYCLE", 1) + 14, NextRect.x - Measure(pageWords, 1) - 12);
        Text(text, px0, 16, pageWords, Plain, 1, false);
        bool nextHot = hovered == "next";
        if (pages > 1)
        {
            if (pressFlash > 0f && pressedThing == "next")
                FillRect(NextRect, Dim);
            else if (nextHot)
                FillRect(NextRect, Dark);
            Outline(NextRect, nextHot ? Bright : Line);
        }
        else
        {
            Outline(NextRect, Grey);
        }
        Text(text, NextRect.x + NextRect.width / 2, NextRect.y + 7, "NEXT PAGE", pages > 1 ? Picked : DimText, 1, true);
        string bolts = Coins.BoltsText;
        int bw = Measure(bolts, 2);
        int bx = WalletRect.xMax - bw;
        Text(text, bx, WalletRect.y + 3, bolts, BoltText, 2, false);
        BoltIcon(bx - 18, WalletRect.y + 3, 2, false);
        GillaBoardLook.Rule(px, W, H, 10, W - 11, 34);

        // The tiles of this page.
        for (int s = 0; s < PerPage; s++)
        {
            int i = page * PerPage + s;
            if (i >= Catalog.Length)
                break;
            DrawTile(i, s);
        }

        if (Catalog.Length == 0)
        {
            Text(text, 176, 150, "NOTHING FOR SALE", DimText, 1, true);
            return;
        }

        // What's picked: its name, what it does, its price.
        Item item = Catalog[Mathf.Clamp(selected, 0, Catalog.Length - 1)];
        int have = Coins.Bolts;
        bool afford = have >= item.price;
        int ix = InfoRect.x;
        int iy = InfoRect.y + 2;
        foreach (string l in WrapAll(item.label, InfoRect.width, title, 2, 2))
        {
            Text(title, ix, iy, l, Picked, 2, false);
            iy += 18;
        }
        iy += 4;
        List<string> lines = WrapAll(item.line1, InfoRect.width, text, 1, 3);
        lines.AddRange(WrapAll(item.line2, InfoRect.width, text, 1, 3));
        int shown = 0;
        foreach (string l in lines)
        {
            if (shown >= 5 || iy > InfoRect.yMax - 30)
                break;
            Text(text, ix, iy, l, Plain, 1, false);
            iy += 10;
            shown++;
        }
        int priceY = Mathf.Max(iy + 6, InfoRect.yMax - 22);
        BoltIcon(ix, priceY + 1, 2, false);
        Text(text, ix + 20, priceY, item.price.ToString("N0"), afford ? BoltText : Warning, 2, false);

        // The hold bar, and the BUY button.
        Outline(BarRect, afford ? Dim : Dark);
        if (afford && holdFill > 0f)
            FillRect(new RectInt(BarRect.x + 1, BarRect.y + 1, Mathf.RoundToInt(holdFill * (BarRect.width - 2)), BarRect.height - 2), Bright);
        bool hot = hovered == "button";
        if (afford && hot)
            FillRect(new RectInt(ButtonRect.x + 1, ButtonRect.y + 1, ButtonRect.width - 2, ButtonRect.height - 2), Dark);
        Outline(ButtonRect, afford ? (hot ? Bright : Line) : Grey);
        Outline(new RectInt(ButtonRect.x + 2, ButtonRect.y + 2, ButtonRect.width - 4, ButtonRect.height - 4), afford ? Dim : Dark);
        int cx = ButtonRect.x + ButtonRect.width / 2;
        Text(title, cx, ButtonRect.y + 12, "BUY", afford ? Picked : DarkText, 3, true);
        if (afford)
            Text(text, cx, ButtonRect.y + 44, "HOLD", DimText, 1, true);
        else
            Text(text, cx, ButtonRect.y + 44, "NEED " + (item.price - have).ToString("N0") + " MORE", Warning, 1, true);

        // What it says.
        if (banner.Length > 0 && (Time.time < bannerUntil || !Application.isPlaying))
            Text(text, BannerRect.x + BannerRect.width / 2, BannerRect.y + 4, Fit(banner, BannerRect.width, 1), bannerBad ? Warning : Plain, 1, true);
    }

    private void DrawTile(int i, int slot)
    {
        RectInt r = SlotRect(slot);
        Item item = Catalog[i];
        bool sel = i == selected;
        bool hover = hovered == "tile" + i.ToString();
        bool afford = Coins.Bolts >= item.price;
        float k = i < tiles.Count && Application.isPlaying ? Elastic(tiles[i].pop) : 1f;
        if (pressFlash > 0f && pressedThing == "tile" + i.ToString())
            FillRect(new RectInt(r.x + 1, r.y + 1, r.width - 2, r.height - 2), Dark);
        TileOutline(r, k, sel, hover);
        int cx = r.x + r.width / 2;
        if (!Application.isPlaying || PrefabOf(item.name) == null)
        {
            if (PrefabOf(item.name) == null && Application.isPlaying)
                Text(text, cx, r.y + 4 + ModelH / 2 - 3, "SOLD OUT", DimText, 1, true);
        }
        // Its name, and its price tag.
        Text(text, cx, r.y + ModelH + 8, Fit(item.label, r.width - 6, 1), sel ? Picked : Plain, 1, true);
        string s = item.price.ToString("N0");
        int tagW = Measure(s, 1) + 18;
        RectInt tag = new RectInt(cx - tagW / 2, r.y + ModelH + 19, tagW, 13);
        Outline(tag, sel ? BoltTagPicked : BoltTag);
        BoltIcon(tag.x + 3, tag.y + 3, 1, false);
        Text(text, tag.x + 13, tag.y + 3, s, afford ? (sel ? Picked : Plain) : Warning, 1, false);
    }

    private void TileOutline(RectInt r, float k, bool sel, bool hover)
    {
        Color32 c = sel ? Bright : (hover ? Line : Dim);
        int hw = Mathf.RoundToInt(r.width * 0.5f * Mathf.Clamp01(k));
        int hh = Mathf.RoundToInt(r.height * 0.5f * Mathf.Clamp01(k));
        int bw = hw * 2;
        int bh = hh * 2;
        if (bw <= 1 || bh <= 1)
            return;
        int rx = r.x + r.width / 2 - hw;
        int ry = r.y + r.height / 2 - hh;
        RectInt box = new RectInt(rx, ry, bw, bh);
        Outline(box, c);
        if (sel)
        {
            // The picked one's outline is thicker and brighter.
            Outline(new RectInt(rx + 1, ry + 1, bw - 2, bh - 2), Bright);
            Outline(new RectInt(rx + 2, ry + 2, bw - 4, bh - 4), Line);
        }
    }

    // Word-wrapped to this width (at most this many lines; the last cut to fit).
    private List<string> WrapAll(string s, int width, ScreenFont font, int scale, int most)
    {
        List<string> lines = new List<string>();
        if (string.IsNullOrEmpty(s))
            return lines;
        string[] words = s.Split(' ');
        string cur = "";
        foreach (string w in words)
        {
            string tryLine = cur.Length == 0 ? w : cur + " " + w;
            if (cur.Length > 0 && MeasureWith(font, tryLine, scale) > width)
            {
                lines.Add(cur);
                cur = w;
            }
            else
            {
                cur = tryLine;
            }
        }
        if (cur.Length > 0)
            lines.Add(cur);
        if (lines.Count > most)
        {
            lines.RemoveRange(most, lines.Count - most);
        }
        for (int i = 0; i < lines.Count; i++)
        {
            while (lines[i].Length >= 2 && MeasureWith(font, lines[i], scale) > width)
                lines[i] = lines[i].Substring(0, lines[i].Length - 1);
        }
        return lines;
    }

    // At most two lines as wide as this.
    private string[] Wrap(string s, int width)
    {
        return WrapAll(s, width, text, 1, 2).ToArray();
    }

    private string Fit(string s, int width, int scale)
    {
        if (s == null)
            return "";
        while (s.Length >= 2 && Measure(s, scale) > width)
            s = s.Substring(0, s.Length - 1);
        return s;
    }

    private int Measure(string s, int scale)
    {
        return MeasureWith(text, s, scale);
    }

    private static int MeasureWith(ScreenFont font, string s, int scale)
    {
        if (font != null)
            return font.Measure(s, scale);
        return PixelFont.Measure(s, scale);
    }

    private void BoltIcon(int x, int y, int scale, bool onTag)
    {
        string[] rows = new string[] { "..###..", ".#####.", "##LLL##", "#LL.LL#", "##LLL##", ".#####.", "..###.." };
        Color32 edge = onTag ? C(70, 80, 92) : C(150, 160, 170);
        Color32 face = onTag ? C(120, 132, 146) : C(215, 225, 232);
        for (int row = 0; row < 7; row++)
        {
            for (int col = 0; col < 7; col++)
            {
                char ch = rows[row][col];
                if (ch == '.')
                    continue;
                FillRect(new RectInt(x + col * scale, y + row * scale, scale, scale), ch == '#' ? edge : face);
            }
        }
    }

    private void Text(ScreenFont font, int x, int y, string s, Color32[] colours, int scale, bool centred)
    {
        if (string.IsNullOrEmpty(s))
            return;
        if (font == null)
        {
            int w = PixelFont.Measure(s, scale);
            PixelFont.Draw(px, W, H, centred ? x - w / 2 : x, y, s, colours[0], scale);
            return;
        }
        ScreenFont.Style style = new ScreenFont.Style();
        style.scale = scale;
        style.colours = colours;
        if (centred)
            font.DrawCentred(px, W, H, x, y, s, style);
        else
            font.Draw(px, W, H, x, y, s, style);
    }

    private void Set(int x, int y, Color32 c)
    {
        if (x >= 0 && y >= 0 && x < W && y < H)
            px[(H - 1 - y) * W + x] = c;
    }

    private void FillRect(RectInt r, Color32 c)
    {
        for (int y = r.yMin; y < r.yMax; y++)
        {
            for (int x = r.xMin; x < r.xMax; x++)
                Set(x, y, c);
        }
    }

    private void Outline(RectInt r, Color32 c)
    {
        for (int x = r.xMin; x < r.xMax; x++)
        {
            Set(x, r.yMin, c);
            Set(x, r.yMax - 1, c);
        }
        for (int y = r.yMin; y < r.yMax; y++)
        {
            Set(r.xMin, y, c);
            Set(r.xMax - 1, y, c);
        }
    }

    // A tile's box, by its place on the page (0..5: left to right, top row first).
    private static RectInt SlotRect(int slot)
    {
        return new RectInt(GridX + (slot % Cols) * (TileW + GapX), GridY + (slot / Cols) * (TileH + GapY), TileW, TileH);
    }

    // Tile i's box (i: its place in Catalog), on its page.
    private static RectInt TileRect(int i)
    {
        return SlotRect(i % PerPage);
    }

    private static bool Inside(RectInt r, Vector2Int p)
    {
        return p.x >= r.xMin && p.x < r.xMax && p.y >= r.yMin && p.y < r.yMax;
    }

    private Vector2 Size
    {
        get
        {
            if (screen == null)
                return new Vector2(0.72f, 0.405f);
            Vector3 s = screen.transform.lossyScale;
            return new Vector2(Mathf.Abs(s.x), Mathf.Abs(s.y));
        }
    }

    private Vector2Int ToPixel(Vector3 local)
    {
        Vector2 size = Size;
        return new Vector2Int(Mathf.FloorToInt((local.x / size.x + 0.5f) * W), Mathf.FloorToInt((0.5f - local.y / size.y) * H));
    }

    private Vector3 ToLocal(Vector2 p)
    {
        Vector2 size = Size;
        return new Vector3(((p.x + 0.5f) / W - 0.5f) * size.x, (0.5f - (p.y + 0.5f) / H) * size.y, 0f);
    }

    private Vector3 ScreenPoint(Vector2 p)
    {
        Vector3 local = ToLocal(p);
        if (tileRoot != null)
            return tileRoot.TransformPoint(local);
        Transform s = screen != null ? screen.transform : transform;
        return s.position + s.rotation * local;
    }

    // Where tile i is (its place in Catalog), in the world (tests poke it); on its page, which may not be shown.
    public Vector3 TileAt(int i)
    {
        RectInt r = TileRect(i);
        return ScreenPoint(new Vector2(r.x + r.width * 0.5f, r.y + r.height * 0.5f));
    }

    // Where the BUY button is, in the world.
    public Vector3 ButtonAt
    {
        get { return ScreenPoint(new Vector2(ButtonRect.x + ButtonRect.width * 0.5f, ButtonRect.y + ButtonRect.height * 0.5f)); }
    }

    // Where NEXT PAGE is, in the world.
    public Vector3 NextAt
    {
        get { return ScreenPoint(new Vector2(NextRect.x + NextRect.width * 0.5f, NextRect.y + NextRect.height * 0.5f)); }
    }

    // Tile i's model (none before it starts, or for what has no prefab).
    public GameObject ModelOf(int i)
    {
        if (i < 0 || i >= tiles.Count)
            return null;
        return tiles[i].model;
    }
}
