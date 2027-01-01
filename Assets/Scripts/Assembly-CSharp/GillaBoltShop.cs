// ORIGINAL PROJECT ATTRIBUTION
// Project made by Tdiz (https://github.com/Tdiz-1). This notice must not be removed.
// Please preserve the original developer credits and attribution.
// This project contains substantial restoration, development,
// optimization, and implementation work by the credited developer.
// Future modifications and contributions should retain existing
// attribution and acknowledge the original work.

// Rebuilt from the decompiled IL2CPP build (decompiled, not the original source): every method follows the build.
// The bolt shop on the recycler's front: a touch screen in the Gilla boards' look (black, thin light outlines, white
// pixel letters). BOLT SHOP / GILLA-RECYCLE and your bolts along the top; a 3 x 2 grid of tiles (each thing for sale
// as its own model, its name and price tag under it), "1 OF 2" / NEXT PAGE; on the right what's picked (its name,
// what it does, its price), your bolts and the BUY button, held to buy for bolts (Coins). What's bought drops in the
// tray. Some things need a player level first (Item.level, GillaLevel.Level).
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
        // How big its model's shown on its tile (1: as big as it fits).
        public float tileSize = 1f;
        // The player level needed to buy it (0: none).
        public int level;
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

    // ===================================================================================================
    // OWNER: HOW TO TUNE THE SHOP
    //   price     - what it costs, in bolts (Coins.Bolts).
    //   level     - the player level (GillaLevel.Level) needed to buy it; 0 = anyone can buy it.
    //   tileSize  - how big its model shows on its tile (1 = fits the tile).
    //   label / line1 / line2 - what the screen says about it (keep them short, capitals).
    //   name      - must stay as it is: it picks the prefab (PrefabOf) and is what the server/recycler know it by.
    // Sell-back (what a recycler pays for one of these): SellBack() = price x SellsBack (just below), at least 1.
    // Six tiles a page: a 10th, 11th... item just makes a new page. Add an item: a new line here plus its prefab
    // in PrefabOf() and GillaSpawnables.
    // ===================================================================================================
    public static readonly Item[] Catalog = new Item[]
    {
        new Item { name = "Egg", label = "EGG", price = 5,
            line1 = "THROW IT AT SOMEONE", line2 = "IT BREAKS, THEY WEAR IT" },
        new Item { name = "BearTrap", label = "BEAR TRAP", price = 35,
            line1 = "SETS WHEN IT LIES FLAT", line2 = "KILLS, HOLDS MONSTERS" },
        new Item { name = "Dynamite", label = "DYNAMITE", price = 50,
            line1 = "TOP BUTTON LIGHTS IT", line2 = "5 SECONDS, THEN BOOM" },
        new Item { name = "WoodPickaxe", label = "WOOD PICKAXE", price = 100, tileSize = 1.15f,
            line1 = "MINES THE CAVE'S ORE", line2 = "5 HITS PER CRYSTAL" },
        new Item { name = "MetalPickaxe", label = "METAL PICKAXE", price = 400, tileSize = 1.15f,
            line1 = "MINES THE CAVE'S ORE", line2 = "2 HITS PER CRYSTAL" },
        new Item { name = "Backpack", label = "BACKPACK", price = 150,
            line1 = "LET GO OVER YOUR", line2 = "SHOULDER TO WEAR IT" },
        new Item { name = "ObsidianPickaxe", label = "OBSIDIAN PICKAXE", price = 800, level = 20, tileSize = 1.15f,
            line1 = "MINES THE CAVE'S ORE", line2 = "1 HIT PER CRYSTAL" },
        new Item { name = "EmberPickaxe", label = "EMBER PICKAXE", price = 5000, level = 100, tileSize = 1.15f,
            line1 = "MINES RUBY AND SUNSTONE", line2 = "2X OBSIDIAN DAMAGE" },
        new Item { name = "TacticalBackpack", label = "TACTICAL BACKPACK", price = 500, level = 20,
            line1 = "HOLDS 100 THINGS, NOT 60", line2 = "LET GO OVER YOUR SHOULDER" },
    };

    // No longer sold, but still known: a recycler still pays SellBack for them.
    public static readonly Item[] Retired = new Item[]
    {
        new Item { name = "Tablet", label = "TABLET", price = 60,
            line1 = "A MAP OF ALL AROUND YOU", line2 = "RED DOTS ARE MONSTERS" },
    };

    // OWNER: the share of the price a recycler pays back (0.35 = 35%). The build has 0.35.
    public const float SellsBack = 0.35f;

    [Header("Parts (GillaSetup.Recycler builds them)")]
    public Renderer screen;
    public Transform tray;
    public Transform[] fingertips = new Transform[0];
    public TextAsset titleFont;
    public TextAsset textFont;
    public AudioClip buySound;
    public AudioClip denySound;
    public AudioClip clickSound;
    public AudioClip hoverSound;
    public AudioClip fillSound;
    public float wakeRange = 2.6f;
    // RECOVERY: unsure — the build's constructor doesn't set buyEvery (its scene value is used); 1.2 kept from the old file.
    public float buyEvery = 1.2f;
    [Header("Its first keys (hidden as it starts: the tiles and the button took over)")]
    public PressKey buyKey;
    public Renderer buyCap;
    public PressKey nextKey;
    public Renderer nextCap;
    public AudioClip nextSound;

    private static readonly int TileW = 96;
    private static readonly RectInt InfoRect = new RectInt(318, 30, 184, 118);
    private static readonly RectInt WalletRect = new RectInt(318, 154, 184, 28);
    private static readonly RectInt ButtonRect = new RectInt(318, 188, 184, 88);
    private static readonly RectInt PageRect = new RectInt(292, 3, 74, 22);
    private static readonly int BaseMap = Shader.PropertyToID("_BaseMap");
    private static readonly Color32 Black = C(6, 6, 6);
    private static readonly Color32 Scan = C(13, 13, 13);
    private static readonly Color32 Line = GillaBoardLook.Solid;
    private static readonly Color32 Dim = C(96, 96, 96);
    private static readonly Color32 Dark = C(40, 40, 40);
    private static readonly Color32 Bright = C(255, 255, 255);
    private static readonly Color32 Warn = C(150, 150, 150);
    private static readonly Color32 Grey = C(70, 70, 70);
    private static readonly Color32[] Plain = GillaBoardLook.Soft;
    private static readonly Color32[] Picked = GillaBoardLook.White;
    private static readonly Color32[] DimText = GillaBoardLook.Dim;
    private static readonly Color32[] Warning = GillaBoardLook.Dim;
    private static readonly Color32[] DarkText = new Color32[] { Black, Black };
    private static readonly Color32[] BoltText = new Color32[] { C(240, 248, 252), C(160, 184, 205) };
    private static readonly Color32 BoltTag = C(196, 212, 222);
    private static readonly Color32 BoltTagPicked = C(236, 242, 250);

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
    private bool dirty;
    private string banner = "";
    private string hovered = "";
    private string pressedThing = "";
    private bool bannerBad;
    private Vector3 overAt;
    private readonly bool[] down = new bool[2];
    private readonly string[] downOn = new string[] { "", "" };
    private int shownBolts = -1;
    private string buying;
    private float buyingSince;

    // Everything it sells or has sold (what a recycler pays back for).
    public static IEnumerable<Item> Known => Catalog.Concat(Retired);

    public static int Pages => Mathf.Max(1, (Catalog.Length + 5) / 6);

    public int Selected => selected;

    public string Banner => Time.time - bannerUntil < 0f ? banner : null;

    public bool IsOn => awake >= 1f;

    public int Page => page;

    private static int PlayerLevel => GillaLevel.Level;

    private static bool Online
    {
        get
        {
            NetworkBootstrap boot = NetworkBootstrap.Instance;
            return boot != null && boot.Runner != null && boot.Runner.IsRunning;
        }
    }

    // What a recycler pays back for one, in bolts (its price x SellsBack, at least 1); 0 if it isn't the shop's.
    public static int SellBack(string name)
    {
        foreach (Item item in Known)
        {
            if (item.name == name)
                return Mathf.Max(1, Mathf.RoundToInt(item.price * SellsBack));
        }
        return 0;
    }

    // Whether the shop sells (or sold) something by this label.
    public static bool Sells(string label)
    {
        return Known.Any(i => i.label == label);
    }

    // The shop name of the thing with this label (null: not the shop's).
    public static string NameOf(string label)
    {
        if (string.IsNullOrEmpty(label))
            return null;
        foreach (Item item in Known)
        {
            if (item.label == label)
                return item.name;
        }
        return null;
    }

    // The tools that carry their purchase number (the server's stash and backpack keep track of them by it).
    public static readonly string[] Numbered = new string[] { "WoodPickaxe", "MetalPickaxe", "ObsidianPickaxe", "EmberPickaxe", "Backpack", "TacticalBackpack", "Dynamite", "BearTrap" };

    // The shop name of a numbered tool with this label, or null if it isn't one.
    public static string NumberedKindOf(string label)
    {
        string name = NameOf(label);
        if (name == null || System.Array.IndexOf(Numbered, name) < 0) return null;
        return name;
    }

    // The prefab of what it sells (GillaSpawnables), by the item's name.
    public static GameObject PrefabOf(string name)
    {
        GillaSpawnables sp = GillaSpawnables.Get();
        if (sp == null || name == null)
            return null;
        switch (name)
        {
            case "Egg": return sp.egg;
            case "BearTrap": return sp.bearTrap;
            case "Dynamite": return sp.dynamite;
            case "WoodPickaxe": return sp.woodPickaxe;
            case "MetalPickaxe": return sp.metalPickaxe;
            case "Backpack": return sp.backpack;
            case "ObsidianPickaxe": return sp.obsidianPickaxe;
            case "TacticalBackpack": return sp.tacticalBackpack;
            case "Tablet": return sp.tablet;
            case "EmberPickaxe": return EmberPickaxeOf(sp);
        }
        return null;
    }

    // RECOVERY: stand-in for the build's GillaSpawnables.emberPickaxe, which the project's GillaSpawnables doesn't
    // declare yet (Resources/GillaSpawnables.asset already has the value serialized): read it if the field exists,
    // else none (the tile shows SOLD OUT).
    private static GameObject EmberPickaxeOf(GillaSpawnables sp)
    {
        System.Reflection.FieldInfo f = typeof(GillaSpawnables).GetField("emberPickaxe");
        return f != null ? f.GetValue(sp) as GameObject : null;
    }

    public static int PageOf(int i)
    {
        return i / 6;
    }

    private static Color32 C(byte r, byte g, byte b)
    {
        return new Color32(r, g, b, 255);
    }

    // Whether it needs a higher player level than yours.
    public static bool Locked(Item item)
    {
        return item != null && item.level >= 1 && PlayerLevel < item.level;
    }

    private void OnEnable()
    {
        title = titleFont != null ? new ScreenFont(titleFont.text) : null;
        text = textFont != null ? new ScreenFont(textFont.text) : null;
        if (tex == null)
        {
            tex = new Texture2D(512, 288, TextureFormat.RGBA32, true);
            tex.filterMode = FilterMode.Point;
            tex.wrapMode = TextureWrapMode.Clamp;
            tex.name = "GillaBoltShop";
            tex.hideFlags = Application.isPlaying ? HideFlags.None : HideFlags.DontSave;
            px = new Color32[147456];
            awake = 0f;
            Draw();
        }
        if (Application.isPlaying)
            Coins.Changed += OnCoins;
    }

    private void OnDisable()
    {
        Coins.Changed -= OnCoins;
        if (nextKey != null)
            nextKey.Pressed -= OnNextKey;
    }

    private void OnNextKey(PressKey key)
    {
        TurnPage();
    }

    private void OnCoins()
    {
        dirty = true;
    }

    private void Start()
    {
        if (!Application.isPlaying || screen == null)
            return;
        if ((fingertips == null || fingertips.Length == 0) && buyKey != null)
            fingertips = buyKey.fingertips;
        if (fingertips == null || fingertips.Length == 0)
        {
            foreach (GillaServerPanel p in FindObjectsByType<GillaServerPanel>(FindObjectsSortMode.None))
            {
                if (p.fingertips != null && p.fingertips.Length > 0)
                {
                    fingertips = p.fingertips;
                    break;
                }
            }
        }
        if (buyKey != null)
            buyKey.gameObject.SetActive(false);
        if (nextKey != null)
        {
            nextKey.gameObject.SetActive(Pages > 1);
            nextKey.Pressed -= OnNextKey;
            if (Pages >= 2)
                nextKey.Pressed += OnNextKey;
        }
        if (clickSound == null)
            clickSound = nextSound;
        tileRoot = new GameObject("ShopTiles").transform;
        tileRoot.SetParent(transform, false);
        tileRoot.SetPositionAndRotation(screen.transform.position, screen.transform.rotation);
        Vector3 ls = transform.lossyScale;
        tileRoot.localScale = new Vector3(1f / Mathf.Max(Mathf.Abs(ls.x), 0.0001f), 1f / Mathf.Max(Mathf.Abs(ls.y), 0.0001f),
            1f / Mathf.Max(Mathf.Abs(ls.z), 0.0001f));
        for (int i = 0; i < Catalog.Length; i++)
            tiles.Add(MakeTile(i));
        Draw();
    }

    private void Update()
    {
        if (!Application.isPlaying || screen == null || px == null)
            return;
        float dt = Time.deltaTime;
        Wake(dt);
        if (awake >= 1f)
            Touch(dt);
        if (pressFlash > 0f)
        {
            pressFlash -= dt;
            dirty = true;
        }
        if (banner != null && bannerUntil < Time.time)
        {
            banner = null;
            dirty = true;
        }
        if (Coins.Bolts != shownBolts)
            dirty = true;
        ShowTiles(dt);
        if (dirty)
            Draw();
    }

    // On as your head comes near its front; off past wakeRange + 1.
    private void Wake(float dt)
    {
        bool want = false;
        Camera cam = Camera.main;
        Transform head = cam != null ? cam.transform : null;
        if (head != null)
        {
            Vector3 d = head.position - screen.transform.position;
            if (-Vector3.Dot(screen.transform.forward, d) > 0.15f)
            {
                float dist = d.magnitude;
                want = dist < wakeRange || (wanted && dist < wakeRange + 1f);
            }
        }
        if (want != wanted)
        {
            wanted = want;
            if (want)
            {
                for (int i = 0; i < tiles.Count; i++)
                    tiles[i].pop = (i % 6) * -0.12f;
            }
            else
            {
                holdFill = 0f;
            }
        }
        float before = awake;
        awake = Mathf.MoveTowards(awake, want ? 1f : 0f, dt / (want ? 0.7f : 0.25f));
        if (awake != before)
            dirty = true;
    }

    private void Touch(float dt)
    {
        string hover = "";
        for (int i = 0; i < 2; i++)
        {
            if (fingertips == null || i >= fingertips.Length || fingertips[i] == null)
                continue;
            Vector3 local = tileRoot.InverseTransformPoint(fingertips[i].position);
            string a = Hit(ToPixel(local));
            float z = local.z;
            bool press = z > -0.015f && z < 0.03f && a.Length > 0;
            if (z > -0.08f && z < 0.03f && a.Length >= 1)
            {
                hover = a;
                overAt = local;
            }
            if (press)
            {
                if (!down[i] || (a != downOn[i] && a != "buy"))
                    Press(a, i);
                if (a == "buy")
                    Hold(dt, i);
            }
            down[i] = press;
            downOn[i] = press ? a : "";
        }

        if (!XRSettings.isDeviceActive && Mouse.current != null && Camera.main != null)
        {
            Camera cam = Camera.main;
            Ray ray = cam.ScreenPointToRay(Mouse.current.position.ReadValue());
            Plane plane = new Plane(-tileRoot.forward, tileRoot.position);
            bool pressed = Mouse.current.leftButton.isPressed;
            float enter;
            if (plane.Raycast(ray, out enter) && enter > 0f && enter < 6f)
            {
                Vector3 local = tileRoot.InverseTransformPoint(ray.GetPoint(enter));
                string h = Hit(ToPixel(local));
                if (h.Length >= 1)
                {
                    hover = h;
                    overAt = local;
                }
                if (pressed)
                {
                    if (!mouseDown && h.Length >= 1)
                        Press(h, -1);
                    if (h == "buy")
                        Hold(dt, -1);
                }
            }
            mouseDown = pressed;
        }

        if (!down[0] && !down[1] && !mouseDown && holdFill > 0f)
        {
            dirty = true;
            holdFill = Mathf.MoveTowards(holdFill, 0f, dt * 3f);
        }

        if (hover != hovered)
        {
            if (hover.StartsWith("tile"))
                Play(hoverSound, 0.25f);
            hovered = hover;
            dirty = true;
        }
    }

    // What's under this pixel: "tile<n>" (n: its place in Catalog), "buy", "page" or nothing.
    private string Hit(Vector2Int at)
    {
        for (int i = 0; i < tiles.Count; i++)
        {
            if (i / 6 == page && Inside(TileRect(i), at))
                return "tile" + i.ToString();
        }
        if (Inside(ButtonRect, at))
            return "buy";
        if (Pages >= 2 && Inside(PageRect, at))
            return "page";
        return "";
    }

    private void Press(string thing, int finger)
    {
        pressedThing = thing;
        dirty = true;
        pressFlash = 0.15f;
        if (finger >= 0)
        {
            UnityEngine.XR.InputDevice device = InputDevices.GetDeviceAtXRNode(finger == 0 ? XRNode.LeftHand : XRNode.RightHand);
            device.SendHapticImpulse(0u, 0.35f, 0.04f);
        }
        if (thing == "buy")
            return;
        Play(clickSound, 0.8f);
        if (thing == "page")
            TurnPage();
        else if (thing.StartsWith("tile"))
            Pick(int.Parse(thing.Substring(4)));
    }

    // Turns to the next page of tiles (after the last, the first).
    public void TurnPage()
    {
        ShowPage((page + 1) % Pages);
    }

    // RECOVERY: kept for project callers (not in build) — the old name of TurnPage.
    public void NextPage()
    {
        TurnPage();
    }

    private void ShowPage(int p)
    {
        p = Mathf.Clamp(p, 0, Pages - 1);
        if (p == page)
            return;
        page = p;
        for (int i = 0; i < tiles.Count; i++)
        {
            if (i / 6 == page)
                tiles[i].pop = (i % 6) * -0.12f;
        }
        if (selected / 6 != page)
            selected = Mathf.Min(page * 6, Catalog.Length - 1);
        banner = null;
        holdFill = 0f;
        dirty = true;
    }

    // Picks what the button buys (its place in Catalog); its page is shown.
    public void Pick(int i)
    {
        // RECOVERY: unsure — the guard's exact form (the build may clamp rather than refuse out-of-range picks).
        if (i < 0 || i >= Catalog.Length)
            return;
        if (i / 6 != page)
            ShowPage(i / 6);
        if (i < tiles.Count)
            tiles[i].kV += 9f;
        if (selected != i)
        {
            holdFill = 0f;
            banner = null;
            selected = i;
            dirty = true;
        }
    }

    // The button held: it fills, and full it buys.
    private void Hold(float dt, int finger)
    {
        Item item = Catalog[Mathf.Clamp(selected, 0, Catalog.Length - 1)];
        if (Locked(item))
        {
            if (holdFill != 0f)
                return;
            banner = "REACH LEVEL " + item.level.ToString() + " FIRST";
        }
        else if (Coins.Bolts >= item.price && Time.time >= nextBuy)
        {
            float before = holdFill;
            holdFill = Mathf.Min(before + dt / 0.8f, 1f);
            if (before == 0f)
                Play(fillSound, 0.5f);
            if (finger >= 0)
            {
                UnityEngine.XR.InputDevice device = InputDevices.GetDeviceAtXRNode(finger != 0 ? XRNode.RightHand : XRNode.LeftHand);
                device.SendHapticImpulse(0u, holdFill * 0.3f + 0.1f, dt * 1.5f);
            }
            dirty = true;
            if (before < 1f && holdFill >= 1f)
                Buy();
            return;
        }
        else
        {
            if (holdFill != 0f || Coins.Bolts >= item.price)
                return;
            banner = "NEED " + (item.price - Coins.Bolts).ToString() + " MORE BOLTS";
        }
        bannerBad = true;
        dirty = true;
        bannerUntil = Time.time + 3f;
        Play(denySound, 0.7f);
        holdFill = 0.001f;
    }

    // Buys what's picked, for bolts, into the tray. False (and it says why) if it can't.
    public bool Buy()
    {
        if (Catalog.Length == 0 || Time.time < nextBuy)
            return false;
        if (buying != null && Time.time - buyingSince < 20f)
        {
            Say("STILL BUYING - ONE MOMENT", true);
            return false;
        }
        nextBuy = Time.time + buyEvery;
        Item item = Catalog[Mathf.Clamp(selected, 0, Catalog.Length - 1)];
        if (Locked(item))
        {
            Say("REACH LEVEL " + item.level.ToString() + " FIRST", true);
            Play(denySound, 0.7f);
            return false;
        }
        int bolts = Coins.Bolts;
        if (bolts < item.price)
        {
            Say("NEED " + (item.price - bolts).ToString() + " MORE BOLTS", true);
            Play(denySound, 0.7f);
            return false;
        }
        string why;
        if (ServerBuys)
        {
            // The server-checked buy (the build's GillaCloud path): it pays, then Paid spawns it.
            if (!CanSpawn(item, out why))
            {
                Say(why, true);
                Play(denySound, 0.7f);
                return false;
            }
            int index = selected;
            if (ServerBuy(item.name, item.price, (refused, serial) => Paid(item, index, refused, serial)))
            {
                buying = item.name;
                buyingSince = Time.time;
                Say("BUYING " + item.label + "...", false);
                return true;
            }
            Say("CAN'T REACH THE SERVER - TRY AGAIN", true);
            Play(denySound, 0.7f);
            return false;
        }
        // Owner rule: no sign-in gate here (the build said "SIGNING IN - TRY AGAIN" online until PlayFab signed in).
        if (Spawn(item, 0, out why))
        {
            Coins.SpendBolts(item.price, item.name);
            Say(item.label + " IN THE TRAY", false);
            Play(buySound, 0.8f);
            if (selected >= 0 && selected < tiles.Count)
                tiles[selected].kV += 12f;
            return true;
        }
        Say(why, true);
        Play(denySound, 0.7f);
        return false;
    }

    // RECOVERY: stand-in — the build buys through GillaCloud (a server-checked spend, then a proof serial for the
    // spawn), which isn't in this project: off, so a buy is the local one (Coins.SpendBolts, the tray).
    private static bool ServerBuys => false;

    // RECOVERY: stand-in for the build's GillaCloud server buy (not in this project): never sent.
    private static bool ServerBuy(string name, int price, Action<string, int> done)
    {
        return false;
    }

    // The server's answer to a buy: refused (why), or paid (serial: its proof) and it's spawned.
    private void Paid(Item item, int index, string refused, int serial)
    {
        buying = null;
        if (this == null)
        {
            if (string.IsNullOrEmpty(refused))
                Refund(item.price);
            return;
        }
        if (!string.IsNullOrEmpty(refused))
        {
            Say(RefusalWords(item, refused), true);
            Play(denySound, 0.7f);
            return;
        }
        string why;
        if (Spawn(item, serial, out why))
        {
            Say(item.label + " IN THE TRAY", false);
            Play(buySound, 0.8f);
            if (index >= 0 && index < tiles.Count)
                tiles[index].kV += 12f;
            return;
        }
        Refund(item.price);
        Say(why + " - BOLTS BACK", true);
        Play(denySound, 0.7f);
    }

    // RECOVERY: unsure — the build gives the bolts back through an obfuscated Coins call; AddBoltsHere is the closest.
    private static void Refund(int bolts)
    {
        Coins.AddBoltsHere(bolts);
    }

    private static string RefusalWords(Item item, string refused)
    {
        switch (refused)
        {
            case "not-enough-bolts": return "NOT ENOUGH BOLTS";
            case "level": return "REACH LEVEL " + item.level.ToString() + " FIRST";
            case "unknown-item": return "NOT FOR SALE YET";
        }
        return "FAILED - TRY AGAIN";
    }

    private bool CanSpawn(Item item, out string why)
    {
        why = null;
        GameObject prefab = PrefabOf(item.name);
        if (prefab == null)
        {
            why = "SOLD OUT";
            return false;
        }
        if (Online)
        {
            if (NetworkBootstrap.Instance.Joining)
            {
                why = "STILL JOINING - TRY AGAIN";
                return false;
            }
            if (!prefab.TryGetComponent<NetworkObject>(out _))
            {
                why = "THAT DIDN'T WORK";
                return false;
            }
        }
        return true;
    }

    private void Say(string s, bool bad)
    {
        banner = s;
        bannerBad = bad;
        dirty = true;
        bannerUntil = Time.time + 3f;
    }

    private void Play(AudioClip clip, float volume)
    {
        if (clip != null && screen != null)
            Sfx.Play(new AudioClip[] { clip }, screen.transform.position, volume, 0.97f, 1.03f);
    }

    // RECOVERY: stand-in for the build's GillaItem.NoItemsForYou(kind) check (a room kind where nothing's sold),
    // which this project doesn't have: never.
    private static bool NoItemsForYou(NetworkBootstrap boot)
    {
        return false;
    }

    // Makes what's bought in the tray (networked in a room). False (why) if it can't.
    private bool Spawn(Item item, int serial, out string why)
    {
        why = null;
        GameObject prefab = PrefabOf(item.name);
        if (prefab == null)
        {
            why = "SOLD OUT";
            return false;
        }
        Vector3 at = tray != null ? tray.position + Vector3.up * 0.06f : transform.position + Vector3.up;
        Quaternion turn = tray != null ? Quaternion.LookRotation(tray.right, Vector3.up) : Quaternion.identity;
        bool pack = item.name.EndsWith("Backpack");
        if (pack)
            turn = tray != null ? Quaternion.LookRotation(tray.forward, Vector3.up) : Quaternion.identity;
        if (tray != null)
            PutClear(prefab, pack, ref at, ref turn);
        NetworkBootstrap boot = NetworkBootstrap.Instance;
        NetworkRunner runner = boot != null ? boot.Runner : null;
        if (runner != null && runner.IsRunning)
        {
            if (boot.Joining)
            {
                why = "STILL JOINING - TRY AGAIN";
                return false;
            }
            if (NoItemsForYou(boot))
            {
                why = "NO ITEMS IN " + NetworkBootstrap.PlaceOf(boot.Kind);
                return false;
            }
            NetworkObject no;
            if (!prefab.TryGetComponent<NetworkObject>(out no))
            {
                why = "THAT DIDN'T WORK";
                return false;
            }
            // RECOVERY: unsure — with a serial the build stamps the spawn with its proof (GillaItemNet), which this
            // project doesn't have: spawned without it.
            NetworkObject spawned;
            try
            {
                spawned = runner.Spawn(no, at, turn, null, null, (NetworkSpawnFlags)4);
            }
            catch (Exception e)
            {
                Debug.LogWarning("[GillaBoltShop] couldn't spawn " + prefab.name + ": " + e.Message);
                why = "THAT DIDN'T WORK";
                return false;
            }
            if (spawned == null)
            {
                why = "THAT DIDN'T WORK";
                return false;
            }
            return true;
        }
        if (!Application.isEditor)
        {
            why = "ONLY IN A ROOM";
            return false;
        }
        UnityEngine.Object.Instantiate<GameObject>(prefab, at, turn).name = prefab.name;
        return true;
    }

    // Where in the tray it goes: if where it'd go is taken, along the tray's front, lying flat, till it's clear.
    private void PutClear(GameObject prefab, bool upright, ref Vector3 at, ref Quaternion turn)
    {
        Vector3 mid;
        Vector3 size;
        if (!ShapeOf(prefab, out mid, out size))
            return;
        Vector3 half = size * 0.5f;
        int mask = ~0x1F04;
        if (!Physics.CheckBox(at + turn * mid, half, turn, mask, QueryTriggerInteraction.Ignore))
            return;
        GillaRecycler r = GetComponent<GillaRecycler>();
        Vector3 front = r != null ? r.Front : (screen != null ? -screen.transform.forward : transform.forward);
        front = Vector3.ProjectOnPlane(front, Vector3.up);
        front = front.magnitude > 1e-5f ? front.normalized : Vector3.zero;
        Vector3 along = Vector3.Cross(Vector3.up, front);
        along = along.magnitude > 1e-5f ? along.normalized : Vector3.zero;
        if (!upright)
            turn = Flat(size, along, front);
        Quaternion lie = turn;
        float Reach(Vector3 d)
        {
            return Mathf.Abs(Vector3.Dot(lie * Vector3.right, d)) * half.x + Mathf.Abs(Vector3.Dot(lie * Vector3.up, d)) * half.y
                + Mathf.Abs(Vector3.Dot(lie * Vector3.forward, d)) * half.z;
        }
        float reachFront = Reach(front);
        float reachUp = Reach(Vector3.up);
        Vector3 fallback = at;
        Vector3 c = at;
        bool found = false;
        for (int i = 0; i < 9; i++)
        {
            Vector3 p = tray.position + front * (reachFront + 0.11f + i * 0.12f);
            RaycastHit hit;
            float y = Physics.Raycast(p + Vector3.up * 0.3f, Vector3.down, out hit, 3f, mask, QueryTriggerInteraction.Ignore)
                ? hit.point.y : transform.position.y;
            c = new Vector3(p.x, y + reachUp + 0.01f, p.z);
            if (i == 0)
                fallback = c;
            if (!Physics.CheckBox(c, half, turn, mask, QueryTriggerInteraction.Ignore))
            {
                found = true;
                break;
            }
        }
        if (!found)
            c = fallback;
        at = c - turn * mid;
    }

    // Its colliders' box, in its own space (mid: the centre, size: across).
    private static bool ShapeOf(GameObject prefab, out Vector3 mid, out Vector3 size)
    {
        mid = Vector3.zero;
        size = Vector3.zero;
        Transform root = prefab.transform;
        bool any = false;
        Bounds b = default;
        foreach (Collider c in prefab.GetComponentsInChildren<Collider>(true))
        {
            if (c == null || c.isTrigger)
                continue;
            if (c is BoxCollider box)
            {
                Box(root, c.transform, box.center, box.size * 0.5f, ref any, ref b);
            }
            else if (c is SphereCollider sphere)
            {
                Box(root, c.transform, sphere.center, Vector3.one * sphere.radius, ref any, ref b);
            }
            else if (c is CapsuleCollider cap)
            {
                Vector3 e = new Vector3(cap.radius, cap.radius, cap.radius);
                e[cap.direction] = Mathf.Max(cap.radius, cap.height * 0.5f);
                Box(root, c.transform, cap.center, e, ref any, ref b);
            }
            else if (c is MeshCollider mc && mc.sharedMesh != null)
            {
                Box(root, c.transform, mc.sharedMesh.bounds.center, mc.sharedMesh.bounds.extents, ref any, ref b);
            }
        }
        if (!any)
            return false;
        Vector3 ls = root.localScale;
        mid = Vector3.Scale(b.center, ls);
        size = Vector3.Scale(new Vector3(Mathf.Abs(ls.x), Mathf.Abs(ls.y), Mathf.Abs(ls.z)), b.extents * 2f);
        return true;
    }

    private static void Box(Transform root, Transform t, Vector3 c, Vector3 e, ref bool any, ref Bounds b)
    {
        for (int i = 0; i < 8; i++)
        {
            Vector3 corner = c + new Vector3((i & 1) != 0 ? e.x : -e.x, (i & 2) != 0 ? e.y : -e.y, i >= 4 ? e.z : -e.z);
            Vector3 p = root.InverseTransformPoint(t.TransformPoint(corner));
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

    // Lying flat: its longest side along the tray, its shortest up, the other toward the front.
    private static Quaternion Flat(Vector3 size, Vector3 along, Vector3 front)
    {
        int a = size.x >= size.y && size.x >= size.z ? 0 : (size.y >= size.z ? 1 : 2);
        int b = (a + 1) % 3;
        int c = (a + 2) % 3;
        int shortest = size[b] <= size[c] ? b : c;
        int middle = shortest == b ? c : b;
        Vector3[] axes = new Vector3[3];
        axes[a] = along;
        axes[shortest] = Vector3.up;
        axes[middle] = front;
        if (Vector3.Dot(Vector3.Cross(axes[0], axes[1]), axes[2]) < 0f)
            axes[middle] = -front;
        return Quaternion.LookRotation(axes[2], axes[1]);
    }

    // What a recycler pays back for one (its GillaItem's coins), 0 if nothing.
    private static int PaysBack(Item item)
    {
        GameObject prefab = PrefabOf(item.name);
        GillaItem gi = prefab != null ? prefab.GetComponent<GillaItem>() : null;
        return gi != null && gi.recycles && !gi.keeps ? gi.coins : 0;
    }

    // Tile i: its model (a look-alike of the prefab's meshes), hidden till it's shown.
    private Tile MakeTile(int i)
    {
        Tile t = new Tile();
        t.root = new GameObject("Tile" + i.ToString());
        t.root.transform.SetParent(tileRoot, false);
        t.root.transform.localPosition = ModelAt(i);
        t.pop = i * -0.12f;
        Item item = Catalog[i];
        GameObject prefab = PrefabOf(item.name);
        if (prefab != null)
        {
            GameObject look = Looks(prefab);
            Renderer[] rs = look.GetComponentsInChildren<Renderer>();
            float scale;
            Vector3 center;
            if (rs.Length > 0)
            {
                Bounds b = rs[0].bounds;
                for (int r = 1; r < rs.Length; r++)
                    b.Encapsulate(rs[r].bounds);
                float biggest = Mathf.Max(new float[] { b.size.x, b.size.y, b.size.z, 0.01f });
                scale = TileW * 0.088f / 96f * item.tileSize / biggest;
                center = b.center - look.transform.position;
            }
            else
            {
                scale = 1f;
                center = Vector3.zero;
            }
            GameObject spin = new GameObject("Spin");
            spin.transform.SetParent(t.root.transform, false);
            GameObject model = new GameObject("Model");
            model.transform.SetParent(spin.transform, false);
            look.transform.SetParent(model.transform, false);
            look.transform.localRotation = Quaternion.identity;
            look.transform.localScale = Vector3.one * scale;
            look.transform.localPosition = -center * scale;
            if (item.name.EndsWith("Pickaxe"))
                model.transform.localRotation = Quaternion.Euler(0f, 0f, -35f);
            t.model = spin;
        }
        t.root.SetActive(false);
        return t;
    }

    // A copy of the prefab's shown meshes only (no scripts, colliders or network parts).
    private static GameObject Looks(GameObject prefab)
    {
        if (prefab == null)
            return null;
        GameObject look = new GameObject(prefab.name + " (looks)");
        Transform top = prefab.transform;
        foreach (MeshFilter mf in prefab.GetComponentsInChildren<MeshFilter>(true))
        {
            MeshRenderer r = mf.GetComponent<MeshRenderer>();
            if (r == null || mf.sharedMesh == null || !r.enabled || !mf.gameObject.activeSelf || mf.gameObject.name == "Wet")
                continue;
            Part(look.transform, top, mf.transform, mf.sharedMesh, r.sharedMaterials);
        }
        foreach (SkinnedMeshRenderer sr in prefab.GetComponentsInChildren<SkinnedMeshRenderer>(true))
        {
            if (sr.sharedMesh == null || !sr.enabled)
                continue;
            Part(look.transform, top, sr.transform, sr.sharedMesh, sr.sharedMaterials);
        }
        return look;
    }

    private static void Part(Transform look, Transform top, Transform t, Mesh mesh, Material[] materials)
    {
        GameObject part = new GameObject(t.name);
        part.transform.SetParent(look, false);
        part.transform.localPosition = top.InverseTransformPoint(t.position);
        part.transform.localRotation = Quaternion.Inverse(top.rotation) * t.rotation;
        part.transform.localScale = Scale(t, top);
        part.AddComponent<MeshFilter>().sharedMesh = mesh;
        MeshRenderer mr = part.AddComponent<MeshRenderer>();
        mr.sharedMaterials = materials;
        mr.shadowCastingMode = ShadowCastingMode.Off;
    }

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

    // The tiles' models: shown on their page while it's awake, popping in, springing bigger when picked or under a
    // finger, leaning toward it, the picked one bobbing, all turning.
    private void ShowTiles(float dt)
    {
        float dtc = Mathf.Min(dt, 0.05f);
        for (int i = 0; i < tiles.Count; i++)
        {
            Tile t = tiles[i];
            bool show = awake >= 1f && i / 6 == page;
            if (t.root.activeSelf != show)
                t.root.SetActive(show);
            if (!show)
                continue;
            if (t.pop < 1f)
                dirty = true;
            t.pop = Mathf.Min(t.pop + dt / 1.2f, 1f);
            bool hov = hovered == "tile" + i.ToString();
            bool sel = selected == i;
            float target = sel ? 1.18f : (hov ? 1.1f : 1f);
            t.kV += (t.kV * -11.7f + (t.k - target) * -169f) * dtc;
            t.k += t.kV * dtc;
            Vector2 lean = Vector2.zero;
            if (hov)
            {
                Vector3 m = ModelAt(i);
                Vector2 size = Size;
                lean = new Vector2(Mathf.Clamp((overAt.x - m.x) / (size.x * 0.08f), -1f, 1f),
                    Mathf.Clamp((overAt.y - m.y) / (size.y * 0.15f), -1f, 1f));
            }
            Spring2(ref t.lean, ref t.leanV, lean, 11f, 0.5f, dt);
            float bob = sel ? Mathf.Sin(Time.time * 3f + i) * 0.004f : 0f;
            Vector3 at = ModelAt(i);
            t.root.transform.localPosition = new Vector3(at.x, at.y + bob, at.z);
            t.root.transform.localRotation = Quaternion.Euler(t.lean.y * 18f - 22f, 0f, t.lean.x * -18f);
            t.root.transform.localScale = Vector3.one * Elastic(t.pop) * t.k;
            if (t.model != null)
                t.model.transform.Rotate(0f, (hov ? 140f : (sel ? 80f : 40f)) * dt, 0f, Space.Self);
        }
    }

    // Where tile i's model stands, on the screen (in front of it).
    private Vector3 ModelAt(int i)
    {
        RectInt r = TileRect(i);
        Vector3 l = ToLocal(new Vector2(r.x + r.width / 2f, r.y + 44));
        return new Vector3(l.x, l.y, -0.035f);
    }

    private static void Spring(ref float p, ref float v, float target, float w, float z, float dt)
    {
        float d = Mathf.Min(dt, 0.05f);
        v += (-2f * z * w * v - w * w * (p - target)) * d;
        p += v * d;
    }

    private static void Spring2(ref Vector2 p, ref Vector2 v, Vector2 target, float w, float z, float dt)
    {
        float d = Mathf.Min(dt, 0.05f);
        v += (-2f * z * w * v - w * w * (p - target)) * d;
        p += v * d;
    }

    private static float Elastic(float k)
    {
        if (k <= 0f)
            return 0f;
        if (k >= 1f)
            return 1f;
        return Mathf.Pow(2f, -10f * k) * Mathf.Sin((k * 10f - 0.75f) * 2.094395f) + 1f;
    }

    private void Draw()
    {
        dirty = false;
        if (px == null || tex == null || screen == null)
            return;
        shownBolts = Coins.Bolts;
        GillaBoardLook.Clear(px, 512, 288);
        if (awake < 1f)
        {
            // Asleep: its name, dark; waking, the screen comes on from the top down, a line at its edge.
            Text(title, 256, 132, "BOLT SHOP", new Color32[] { Dark, Dark }, 3, true);
            if (awake > 0f)
            {
                float t = Mathf.Clamp01(awake);
                float e = t * t * (3f - 2f * t);
                int h = Mathf.RoundToInt(e * 288f);
                DrawUi();
                for (int y = h; y < 288; y++)
                {
                    Color32 c = (y & 1) != 0 ? Scan : Black;
                    int row = (287 - y) * 512;
                    for (int x = 0; x < 512; x++)
                        px[row + x] = c;
                }
                FillRect(new RectInt(0, Mathf.Min(h, 286), 512, 2), Line);
            }
        }
        else
        {
            DrawUi();
        }
        tex.SetPixels32(px);
        tex.Apply(true);
        if (block == null)
            block = new MaterialPropertyBlock();
        screen.GetPropertyBlock(block);
        block.SetTexture(BaseMap, tex);
        screen.SetPropertyBlock(block);
    }

    private void DrawUi()
    {
        GillaBoardLook.Frame(px, 512, 288, 3);
        Text(title, 10, 6, "BOLT SHOP", Plain, 2);
        int tw = title != null ? title.Measure("BOLT SHOP", 2) : 120;
        Text(text, tw + 22, 11, "GILLA-RECYCLE", DimText, 1);
        string bolts = Coins.BoltsText;
        int bw = text != null ? text.Measure(bolts, 2) : 30;
        Text(text, 502 - bw, 7, bolts, BoltText, 2);
        BoltIcon(484 - bw, 8, 2);

        for (int i = 0; i < Catalog.Length; i++)
        {
            if (i / 6 == page)
                DrawTile(i);
        }

        // The page, and NEXT PAGE.
        if (Pages >= 2)
        {
            string words = (page + 1).ToString() + " OF " + Pages.ToString();
            int ww = text != null ? text.Measure(words, 1) : 60;
            Text(text, PageRect.x - ww - 8, PageRect.y + 8, words, DimText, 1);
            bool hot = hovered == "page";
            if (pressFlash > 0f && pressedThing == "page")
                FillRect(new RectInt(PageRect.x + 1, PageRect.y + 1, PageRect.width - 2, PageRect.height - 2), Dark);
            Outline(PageRect, hot ? Bright : Line);
            Text(text, PageRect.x + PageRect.width / 2, PageRect.y + 8, "NEXT PAGE", hot ? Picked : Plain, 1, true);
        }

        // What's picked.
        Item item = Catalog[Mathf.Clamp(selected, 0, Catalog.Length - 1)];
        bool locked = Locked(item);
        Outline(InfoRect, Dim);
        Outline(new RectInt(InfoRect.x + 3, InfoRect.y + 3, InfoRect.width, InfoRect.height), Dark);
        bool fits = text == null || text.Measure(item.label, 2) <= InfoRect.width - 16;
        int ls = fits ? 2 : 1;
        Text(text, InfoRect.x + 8, InfoRect.y + (fits ? 8 : 12), Fit(item.label, InfoRect.width - 16, ls), Picked, ls);
        Text(text, InfoRect.x + 8, InfoRect.y + 34, item.line1, Plain, 1);
        Text(text, InfoRect.x + 8, InfoRect.y + 46, item.line2, Plain, 1);
        if (locked)
            Text(text, InfoRect.x + 8, InfoRect.y + 62,
                Fit("REACH LEVEL " + item.level.ToString() + " - YOU'RE " + GillaLevel.Level.ToString(), InfoRect.width - 16, 1), Warning, 1);
        else
            Text(text, InfoRect.x + 8, InfoRect.y + 62, "DROPS IN THE TRAY", DimText, 1);
        int back = PaysBack(item);
        if (back >= 1)
            Text(text, InfoRect.x + 8, InfoRect.y + 74, "RECYCLE IT: " + back.ToString() + " BACK", DimText, 1);
        string price = item.price.ToString("N0");
        BoltIcon(InfoRect.x + 8, InfoRect.y + 94, 2);
        Text(text, InfoRect.x + 28, InfoRect.y + 92, price, Coins.Bolts >= item.price ? BoltText : Warning, 2);

        // Your bolts.
        Outline(WalletRect, Line);
        BoltIcon(WalletRect.x + 6, WalletRect.y + 10, 1);
        Text(text, WalletRect.x + 18, WalletRect.y + 10, Fit("YOU HAVE " + Coins.BoltsText, WalletRect.width - 24, 1), Plain, 1);

        // The button: pressed in while it's held.
        int have = Coins.Bolts;
        bool shortOf = have < item.price;
        bool holding = (down[0] && downOn[0] == "buy") || (down[1] && downOn[1] == "buy") || (mouseDown && hovered == "buy");
        RectInt b = holding ? new RectInt(ButtonRect.x + 2, ButtonRect.y + 2, ButtonRect.width - 2, ButtonRect.height - 2) : ButtonRect;
        bool bad = shortOf || locked;
        if (bad)
        {
            if (hovered == "buy")
                FillRect(b, Dark);
            Outline(b, Warn);
        }
        else
        {
            if (holdFill > 0f)
                FillRect(new RectInt(b.x, b.y, Mathf.RoundToInt(holdFill * b.width), b.height), Dim);
            Outline(b, Line);
        }
        Outline(new RectInt(b.x + 2, b.y + 2, b.width - 4, b.height - 4), bad ? Dark : Dim);
        int cx = b.x + b.width / 2;
        string word = locked ? "LOCKED" : (shortOf ? "NEED MORE" : "BUY");
        if (bad)
        {
            Text(title, cx, b.y + 22, word, Warning, 2, true);
            string sub = locked ? "LEVEL " + item.level.ToString() + " TO BUY" : (item.price - Coins.Bolts).ToString("N0") + " MORE BOLTS";
            Text(text, cx, b.y + 54, sub, Warning, 1, true);
        }
        else
        {
            Text(title, cx, b.y + 22, word, Plain, 2, true);
            Text(text, cx, b.y + 54, "HOLD", Plain, 1, true);
        }

        // What it just said, over the tiles.
        if (banner != null)
        {
            int w = TileW * 3 - 8;
            RectInt r = new RectInt(20, 142, w, 24);
            FillRect(r, Black);
            Outline(r, bannerBad ? Warn : Line);
            Text(text, 20 + w / 2, 148, Fit(banner, TileW * 3 - 18, 1), bannerBad ? Warning : Picked, 1, true);
        }
    }

    private void DrawTile(int i)
    {
        RectInt r = TileRect(i);
        float k = 1f;
        if (i < tiles.Count && tiles[i] != null)
            k = Elastic(tiles[i].pop);
        bool sel = selected == i;
        bool hover = hovered == "tile" + i.ToString();
        if (pressFlash > 0f && pressedThing == "tile" + i.ToString())
            FillRect(new RectInt(r.x + 1, r.y + 1, r.width - 2, r.height - 2), Dark);
        TileOutline(r, k, sel, hover);
        if (k < 0.5f)
            return;
        Item item = Catalog[i];
        bool locked = Locked(item);
        string[] lines = Wrap(item.label, r.width - 6);
        int cx = r.x + r.width / 2;
        int bottom = r.y + r.height;
        for (int j = 0; j < lines.Length; j++)
            Text(text, cx, bottom - 22 - 9 * (lines.Length - 1 - j), lines[j], sel ? Picked : (locked ? DimText : Plain), 1, true);
        if (locked)
        {
            string s = "LEVEL " + item.level.ToString();
            int w = text != null ? text.Measure(s, 1) + 8 : 44;
            int x = cx - w / 2;
            FillRect(new RectInt(x, bottom - 12, w, 10), Dark);
            Text(text, x + 4, bottom - 10, s, sel ? Picked : Warning, 1);
        }
        else
        {
            string s = item.price.ToString("N0");
            int w = text != null ? text.Measure(s, 1) + 14 : 40;
            int x = cx - w / 2;
            FillRect(new RectInt(x, bottom - 12, w, 10), sel ? BoltTagPicked : BoltTag);
            BoltIcon(x + 2, bottom - 11, 1, true);
            Text(text, x + 11, bottom - 10, s, DarkText, 1);
        }
    }

    // A tile's box, growing from its middle as it pops in, bright corners.
    private void TileOutline(RectInt r, float k, bool sel, bool hover)
    {
        Color32 c = sel ? Bright : (hover ? Line : Dim);
        int hw = Mathf.RoundToInt(r.width * 0.5f * Mathf.Clamp01(k));
        int hh = Mathf.RoundToInt(r.height * 0.5f * Mathf.Clamp01(k));
        if (hw * 2 - 2 < 0 || hh * 2 - 2 < 0)
            return;
        int x0 = r.x + r.width / 2 - hw;
        int y0 = r.y + r.height / 2 - hh;
        Outline(new RectInt(x0, y0, hw * 2, hh * 2), c);
        if (sel)
            Outline(new RectInt(x0 + 1, y0 + 1, hw * 2 - 2, hh * 2 - 2), Bright);
        int x1 = Mathf.Max(x0, x0 + hw * 2) - 1;
        int y1 = Mathf.Max(y0, y0 + hh * 2) - 1;
        (int, int, int, int)[] corners = new (int, int, int, int)[] { (x0, y0, 1, 1), (x1, y0, -1, 1), (x0, y1, 1, -1), (x1, y1, -1, -1) };
        Color32 cc = sel ? Bright : Line;
        foreach ((int x, int y, int dx, int dy) in corners)
        {
            int ax = x;
            int ay = y;
            for (int j = 0; j < 5; j++)
            {
                Set(ax, y, cc);
                Set(x, ay, cc);
                ay += dy;
                ax += dx;
            }
        }
    }

    // Its words in lines no wider than this.
    private string[] Wrap(string s, int width)
    {
        if (text == null || text.Measure(s, 1) <= width)
            return new string[] { s };
        string[] words = s.Split(' ');
        List<string> lines = new List<string>();
        string cur = "";
        foreach (string w in words)
        {
            if (cur.Length == 0)
            {
                cur = w;
                continue;
            }
            string next = cur + " " + w;
            if (text.Measure(next, 1) > width)
            {
                lines.Add(cur);
                cur = w;
            }
            else
            {
                cur = next;
            }
        }
        if (cur.Length >= 1)
            lines.Add(cur);
        return lines.ToArray();
    }

    // Cut short till it fits.
    private string Fit(string s, int width, int scale)
    {
        if (text == null || string.IsNullOrEmpty(s))
            return s;
        while (s.Length >= 2 && text.Measure(s, scale) > width)
            s = s.Substring(0, s.Length - 1);
        return s;
    }

    private void BoltIcon(int x, int y, int scale, bool onTag = false)
    {
        string[] rows = new string[] { "..###..", ".#####.", "##LLL##", "#LL.LL#", "##LLL##", ".#####.", "..###.." };
        Color32 edge = onTag ? C(70, 80, 90) : C(150, 160, 170);
        Color32 face = onTag ? C(120, 132, 144) : C(215, 225, 232);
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

    private void Text(ScreenFont font, int x, int y, string s, Color32[] colours, int scale, bool centred = false)
    {
        if (font == null || string.IsNullOrEmpty(s))
            return;
        ScreenFont.Style style = new ScreenFont.Style();
        style.scale = scale;
        style.colours = colours;
        if (centred)
            font.DrawCentred(px, 512, 288, x, y, s, in style);
        else
            font.Draw(px, 512, 288, x, y, s, in style);
    }

    private void Set(int x, int y, Color32 c)
    {
        if (y > 287 || x > 511 || (x | y) < 0 || px == null)
            return;
        px[(287 - y) * 512 + x] = c;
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

    // Tile i's box (i: its place in Catalog), on its page: 3 across, 2 down.
    private static RectInt TileRect(int i)
    {
        int slot = i % 6;
        int row = slot / 3;
        int col = slot % 3;
        return new RectInt(10 + col * (TileW + 6), 30 + row * 126, TileW, 120);
    }

    private static bool Inside(RectInt r, Vector2Int p)
    {
        return p.x >= r.xMin && p.x < r.xMax && p.y >= r.yMin && p.y < r.yMax;
    }

    private Vector2 Size
    {
        get
        {
            Vector3 s = screen.transform.lossyScale;
            return new Vector2(s.x, s.y);
        }
    }

    private Vector2Int ToPixel(Vector3 local)
    {
        Vector2 size = Size;
        return new Vector2Int(Mathf.FloorToInt((local.x / size.x + 0.5f) * 512f), Mathf.FloorToInt((0.5f - local.y / size.y) * 288f));
    }

    private Vector3 ToLocal(Vector2 p)
    {
        Vector2 size = Size;
        return new Vector3(((p.x + 0.5f) / 512f - 0.5f) * size.x, (0.5f - (p.y + 0.5f) / 288f) * size.y, 0f);
    }

    // Where tile i is (its place in Catalog), in the world; on its page, which may not be shown.
    public Vector3 TileAt(int i)
    {
        RectInt r = TileRect(i);
        return tileRoot != null ? tileRoot.TransformPoint(ToLocal(r.center)) : transform.position;
    }

    // Where the BUY button is, in the world.
    public Vector3 ButtonAt => tileRoot != null ? tileRoot.TransformPoint(ToLocal(ButtonRect.center)) : transform.position;

    // RECOVERY: kept for project callers (not in build) — where NEXT PAGE is, in the world.
    public Vector3 NextAt => tileRoot != null ? tileRoot.TransformPoint(ToLocal(PageRect.center)) : transform.position;

    // Tile i's model (none before it starts, or for what has no prefab).
    public GameObject ModelOf(int i)
    {
        return i >= 0 && i < tiles.Count ? tiles[i].model : null;
    }
}
