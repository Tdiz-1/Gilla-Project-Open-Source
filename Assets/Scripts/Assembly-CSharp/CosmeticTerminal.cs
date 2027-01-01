// ORIGINAL PROJECT ATTRIBUTION
// Project made by Tdiz (https://github.com/Tdiz-1). This notice must not be removed.
// Please preserve the original developer credits and attribution.
// This project contains substantial restoration, development,
// optimization, and implementation work by the credited developer.
// Future modifications and contributions should retain existing
// attribution and acknowledge the original work.

// Rebuilt from the decompiled build (cpp2il + the raw ARM64 where the decompile failed), not the original source.
// GILLA-LAB: the screen by the try-on tube. Tabs down its left (SAVED, BUNDLES, the cosmetic slots, NAME TAG,
// MONSTERS, M. SKINS), eight tiles of what you own in the middle, YOUR STUFF / the wallet / the hold button on
// the right. It only lists what you own (buying is at the stands); holding the button wears, takes off, saves
// an outfit or picks a monster.
using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.XR;

[ExecuteAlways]
public partial class CosmeticTerminal : MonoBehaviour
{
    private class Tile
    {
        public GameObject root;
        public GameObject model;
        public byte id;
        public int title;
        public int bundle = -1;
        // A saved outfit's tile (0: the SAVE tile, k: GillaOutfits slot k - 1), -1 for none.
        public int outfit = -1;
        // A monster's number (MonsterCatalog), 0 for none.
        public int monster;
        // A monster skin's number (GillaSkinCatalog.Of, 1-based), 0 for none.
        public int skin;
        public float pop;
        public Vector2 at;
        public Vector2 to;
        public float k = 1f;
        public float kV;
        public Vector2 lean;
        public Vector2 leanV;
        public RectInt place;
    }

    [Header("Parts (GillaSetup.Shop builds them)")]
    [Tooltip("The screen: a quad, its front -Z, scaled to the screen's size.")]
    public Renderer screen;
    [Tooltip("In the screen's place and turn, unscaled: the 3D tiles go under it.")]
    public Transform tileRoot;
    public ScrollDrum drum;
    public TryOnTube tube;
    [Tooltip("Coins thrown out of the screen when something's bought (they land and shrink away).")]
    public ParticleSystem buyCoins;
    [Tooltip("The points that poke it (the first-person ape's index fingertips), left then right.")]
    public Transform[] fingertips;
    [Tooltip("Assets/Gilla/Fonts: the title's (PixelOperatorHB8), everything else's (GillaLCD).")]
    public TextAsset titleFont;
    [Tooltip("Assets/Gilla/Fonts: the title's (PixelOperatorHB8), everything else's (GillaLCD).")]
    public TextAsset textFont;
    [Tooltip("The tiles' wire boxes, and the brighter one for the one picked (unlit).")]
    public Material wire;
    [Tooltip("The tiles' wire boxes, and the brighter one for the one picked (unlit).")]
    public Material wirePicked;
    [Tooltip("It boots when your head comes this close (m) in front of it, and goes dark past WakeRange + 1.5 or behind its wall.")]
    public float wakeRange = 2.8f;
    [Header("Sounds (Assets/Audio/Shop)")]
    public AudioClip clickSound;
    public AudioClip hoverSound;
    public AudioClip bootSound;
    public AudioClip offSound;
    public AudioClip buySound;
    public AudioClip errorSound;
    public AudioClip coinSound;
    public AudioClip equipSound;
    public AudioClip sparkleSound;
    public AudioClip toggleSound;
    public AudioClip fillSound;

    private static readonly int BaseMap;
    private static readonly ValueTuple<string, CosmeticSlot>[] Categories;
    private static readonly string[] Filters;
    private static readonly RectInt ShowRect;
    private static readonly RectInt UpRect;
    private static readonly RectInt DownRect;
    private static readonly RectInt CartRect;
    private static readonly RectInt WalletRect;
    private static readonly RectInt ButtonRect;
    private static readonly Color32 Black;
    private static readonly Color32 Scan;
    private static readonly Color32 Line;
    private static readonly Color32 Dim;
    private static readonly Color32 Dark;
    private static readonly Color32 Bright;
    private static readonly Color32 White;
    private static readonly Color32 Warn;
    private static readonly Color32 Grey;
    private static readonly Color32 Coin;
    private static readonly Color32[] Plain;
    private static readonly Color32[] Picked;
    private static readonly Color32[] DimText;
    private static readonly Color32[] Warning;
    private static readonly Color32[] DarkText;

    private Texture2D tex;
    private Color32[] px;
    private MaterialPropertyBlock block;
    private ScreenFont title;
    private ScreenFont text;
    private readonly Tile[] tiles = new Tile[8];
    private readonly List<Tile> leaving = new List<Tile>();
    private Color32[] underneath;
    private int glideDir;
    private float catAt;
    private float firstAt;
    private readonly List<byte> shown = new List<byte>();
    private readonly List<int> shownBundles = new List<int>();
    private readonly List<int> shownTitles = new List<int>();
    private readonly List<int> shownOutfits = new List<int>();
    private readonly List<int> shownMonsters = new List<int>();
    private readonly List<int> shownSkins = new List<int>();
    private readonly byte[] cart = new byte[Cosmetics.Slots];
    private readonly byte[] tryOn = new byte[Cosmetics.Slots];
    private int category;
    private int filter;
    private int scroll;
    private float barAt;
    private int catFirst;
    private byte picked;
    private int pickedBundle = -1;
    private int pickedTitle;
    private int pickedOutfit = -1;
    private int pickedMonster;
    private int pickedSkin;
    // A skin's change is on its way to the server (GillaMonsterSkins.Equip): the button waits.
    private bool equipping;
    private int skinsSeen = -1;
    // The saved outfit whose X was pressed once (-1: none), and when: a second press within 3 s deletes it.
    private int deleteArmed = -1;
    private float armedAt;
    private int drumAt = -1;
    private float awake;
    private bool wanted;
    // The whole screen is in px (so booting only wipes it in, Draw).
    private bool drawn;
    private float holdFill;
    private float banner;
    private float reboot = -1f;
    private float pressFlash;
    private string bannerText = "";
    private bool bannerBad;
    private string hovered = "";
    private string pressedThing = "";
    private readonly bool[] down = new bool[2];
    private readonly string[] downOn = new string[] { "", "" };
    private bool mouseDown;
    private bool dirty = true;
    private int lastBalance = -1;
    // Where the finger (or mouse) over the screen is, in tileRoot's space.
    private Vector3 overAt;
    // Each category tab's push (pixels in, x3) and its speed, springing back after a press.
    private float[] tabPush;
    private float[] tabPushV;

    private static bool IsBundles(int c)
    {
        return Categories[c].Item2 == (CosmeticSlot)255;
    }

    private static bool IsTitles(int c)
    {
        return Categories[c].Item2 == (CosmeticSlot)254;
    }

    // Whether an item of this slot is listed under this tab: its own slot's, and the mouth's under FACE.
    private static bool InTab(CosmeticSlot tab, CosmeticSlot item)
    {
        if (tab == CosmeticSlot.Face)
        {
            return item == CosmeticSlot.Face || item == CosmeticSlot.Mouth;
        }
        return item == tab;
    }

    // The bundles on sale, then the retired ones (owned ones of those are still listed: KeptBundle).
    private static int LabBundleCount
    {
        get { return CosmeticCatalog.BundleCount + CosmeticCatalog.RetiredBundleCount; }
    }

    private static CosmeticCatalog.Bundle LabBundle(int i)
    {
        if (i < CosmeticCatalog.BundleCount)
        {
            return CosmeticCatalog.BundleAt(i);
        }
        return CosmeticCatalog.RetiredBundleAt(i - CosmeticCatalog.BundleCount);
    }

    private static bool KeptBundle(int i)
    {
        return i >= CosmeticCatalog.BundleCount;
    }

    private static Color32 C(byte r, byte g, byte b)
    {
        return new Color32(r, g, b, 255);
    }

    // In the editor (not playing): just the dark screen with its title, so the scene shows it.
    private void OnEnable()
    {
        if (Application.isPlaying) return;
        if (screen == null) return;
        tex = new Texture2D(512, 256, TextureFormat.RGBA32, true);
        tex.filterMode = FilterMode.Point;
        tex.wrapMode = TextureWrapMode.Clamp;
        tex.name = "GillaLab";
        tex.hideFlags = HideFlags.DontSave;
        px = new Color32[131072];
        title = titleFont != null ? new ScreenFont(titleFont.text) : null;
        text = textFont != null ? new ScreenFont(textFont.text) : null;
        awake = 0f;
        Draw();
    }

    private void Start()
    {
        if (!Application.isPlaying) return;
        tex = new Texture2D(512, 256, TextureFormat.RGBA32, true);
        tex.filterMode = FilterMode.Point;
        tex.wrapMode = TextureWrapMode.Clamp;
        tex.name = "GillaLab";
        px = new Color32[131072];
        title = titleFont != null ? new ScreenFont(titleFont.text) : null;
        text = textFont != null ? new ScreenFont(textFont.text) : null;
        for (int i = 0; i < tiles.Length; i++)
        {
            tiles[i] = MakeTile(i);
        }
        Coins.Changed += OnCoins;
        Refill();
        SyncDrum();
        catAt = category;
        firstAt = catFirst;
        Draw();
    }

    private void OnDestroy()
    {
        Coins.Changed -= OnCoins;
    }

    private void OnCoins()
    {
        dirty = true;
    }

    private void Update()
    {
        if (!Application.isPlaying) return;
        float dt = Time.deltaTime;

        // Awake from in front of it (its front is -Z), close and not too far off to the side; it stays awake
        // a little further back, but not from behind its wall.
        Camera cam = Camera.main;
        float dist = 99f;
        float front = -1f;
        bool want = false;
        if (cam != null)
        {
            Vector3 head = cam.transform.position;
            dist = Vector3.Distance(head, screen.transform.position);
            Vector3 d = head - transform.position;
            front = -Vector3.Dot(d, transform.forward);
            float side = Mathf.Abs(Vector3.Dot(d, transform.right));
            want = front > 0.45f && dist < wakeRange && side < front + 1.2f;
        }
        if (!want)
        {
            want = wanted && dist < wakeRange + 1.5f && front > 0f;
        }

        if (want != wanted)
        {
            wanted = want;
            Play(want ? bootSound : offSound, 0.7f);
            if (want)
            {
                for (int i = 0; i < tiles.Length; i++)
                {
                    tiles[i].pop = i * -0.1f;
                }
            }
        }

        float before = awake;
        awake = Mathf.MoveTowards(awake, want ? 1f : 0f, dt / (want ? 0.8f : 0.3f));
        if (awake != before) dirty = true;
        if (awake <= 0f && before <= 0f)
        {
            ShowTiles(0f, dt);
            return;
        }

        if (drum != null && drum.Step != drumAt)
        {
            Rolled(drum.Step);
        }
        if (awake >= 1f) Touch(dt);
        if (banner > 0f)
        {
            banner -= dt;
            if (banner <= 0f) dirty = true;
        }
        if (reboot >= 0f)
        {
            dirty = true;
            reboot += dt / 0.7f;
            if (reboot >= 1f) reboot = -1f;
        }
        if (pressFlash > 0f)
        {
            pressFlash -= dt;
            dirty = true;
        }
        Tabs(dt);
        if (Coins.LeanCurve != lastBalance)
        {
            lastBalance = Coins.LeanCurve;
            dirty = true;
        }
        if (GillaMonsterSkins.Version != skinsSeen)
        {
            skinsSeen = GillaMonsterSkins.Version;
            SkinsChanged();
        }
        GlideTabs(dt);
        ShowTiles(awake, dt);
        if (dirty) Draw();
    }

    private void Touch(float dt)
    {
        string hover = "";
        for (int i = 0; i < 2; i++)
        {
            if (fingertips == null || i >= fingertips.Length || fingertips[i] == null) continue;
            Vector3 local = tileRoot.InverseTransformPoint(fingertips[i].position);
            string a = Hit(ToPixel(local), local);
            float z = local.z;
            bool press = z > -0.015f && z < 0.03f && a.Length > 0;
            if (z > -0.08f && z < 0.03f && a.Length >= 1)
            {
                hover = a;
                overAt = local;
            }
            if (press)
            {
                if (!down[i])
                {
                    Press(a, i);
                }
                else if (a != downOn[i] && a != "button")
                {
                    Press(a, i);
                }
                if (a == "button")
                {
                    Hold(dt, i);
                }
            }
            down[i] = press;
            downOn[i] = press ? a : "";
        }

        if (!XRSettings.isDeviceActive && Mouse.current != null && Camera.main != null)
        {
            Ray ray = Camera.main.ScreenPointToRay(Mouse.current.position.ReadValue());
            Plane plane = new Plane(-tileRoot.forward, tileRoot.position);
            bool pressed = Mouse.current.leftButton.isPressed;
            float enter;
            if (plane.Raycast(ray, out enter) && enter > 0f && enter < 6f)
            {
                Vector3 local = tileRoot.InverseTransformPoint(ray.GetPoint(enter));
                string h = Hit(ToPixel(local), local);
                if (h.Length > 0)
                {
                    hover = h;
                    overAt = local;
                }
                if (pressed && !mouseDown && h.Length > 0)
                {
                    Press(h, -1);
                }
                if (pressed && h == "button")
                {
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
            if (hover.StartsWith("cat") || hover.StartsWith("tile"))
            {
                Play(hoverSound, 0.25f);
            }
            hovered = hover;
            dirty = true;
        }
    }

    // What's at this screen pixel: "cat<n>", "del<i>" (a saved outfit's X), "tile<i>", "up", "down", "button",
    // "cart", or "".
    private string Hit(Vector2Int at, Vector3 p)
    {
        for (int k = 0; k < 5; k++)
        {
            int idx = catFirst + k;
            if (idx < Categories.Length && Inside(new RectInt(12, 32 + 38 * k, 108, 32), at))
            {
                return "cat" + idx.ToString();
            }
        }
        for (int i = 0; i < tiles.Length; i++)
        {
            if (tiles[i].outfit >= 1 && Inside(DeleteRect(TileRect(i)), at))
            {
                return "del" + i.ToString();
            }
        }
        for (int i = 0; i < tiles.Length; i++)
        {
            if (Has(tiles[i]) && Inside(TileRect(i), at))
            {
                return "tile" + i.ToString();
            }
        }
        if (Inside(UpRect, at)) return "up";
        if (Inside(DownRect, at)) return "down";
        if (Inside(ButtonRect, at)) return "button";
        if (Inside(CartRect, at)) return "cart";
        return "";
    }

    private void Press(string thing, int finger)
    {
        pressedThing = thing;
        dirty = true;
        pressFlash = 0.15f;
        if (finger >= 0)
        {
            UnityEngine.XR.InputDevice device = InputDevices.GetDeviceAtXRNode(finger != 0 ? XRNode.RightHand : XRNode.LeftHand);
            device.SendHapticImpulse(0, 0.35f, 0.04f);
        }
        if (thing == "button") return;
        Play(clickSound, 0.8f);
        if (thing == "show")
        {
            scroll = 0;
            filter = (filter + 1) % Filters.Length;
            Refill();
            SyncDrum();
            Play(toggleSound, 0.5f);
            return;
        }
        if (thing.StartsWith("cat"))
        {
            int c = int.Parse(thing.Substring(3));
            PushTab(c);
            SelectCategory(c, false, 0);
            return;
        }
        if (thing == "up" || thing == "down")
        {
            if (thing == "up")
            {
                scroll = Mathf.Max(scroll - 1, 0);
                glideDir = -1;
            }
            else
            {
                int max = MaxScroll();
                scroll = max < scroll + 1 ? max : scroll + 1;
                glideDir = 1;
            }
            Refill();
            SyncDrum();
            return;
        }
        if (thing.StartsWith("del"))
        {
            int n = int.Parse(thing.Substring(3));
            DeleteOutfit(tiles[n].outfit);
            return;
        }
        if (thing.StartsWith("tile"))
        {
            Tile t = tiles[int.Parse(thing.Substring(4))];
            t.kV += 9f;
            if (t.outfit >= 0) PickOutfit(t.outfit);
            else if (t.skin >= 1) PickSkin(t.skin);
            else if (t.monster >= 1) PickMonster(t.monster);
            else if (t.title >= 1) PickTitle(t.title);
            else if (t.bundle >= 0) PickBundle(t.bundle);
            else Pick(t.id);
        }
    }

    private void SelectCategory(int c, bool fromWheel, int row = 0)
    {
        int prev = category;
        int cat = Mathf.Clamp(c, 0, Categories.Length - 1);
        category = cat;
        if (cat < catFirst)
        {
            catFirst = cat;
        }
        else if (cat >= catFirst + 5)
        {
            catFirst = cat - 4;
        }
        scroll = row;
        if (cat != prev)
        {
            ClearPick();
        }
        Refill();
        if (!fromWheel)
        {
            SyncDrum();
        }
        dirty = true;
    }

    private void ClearPick()
    {
        picked = 0;
        pickedSkin = 0;
        deleteArmed = -1;
        pickedBundle = -1;
        pickedTitle = -1;
        pickedOutfit = -1;
        pickedMonster = -1;
        Array.Clear(cart, 0, cart.Length);
    }

    // Every place the drum can stop at: each tab's rows (a page is two rows, so a tab's last row is only ever
    // a page's bottom one).
    private List<ValueTuple<int, int>> WheelPlaces()
    {
        List<ValueTuple<int, int>> places = new List<ValueTuple<int, int>>();
        for (int c = 0; c < Categories.Length; c++)
        {
            int rows = Mathf.Max((CountIn(c) + 3) / 4, 2);
            for (int r = 0; r < rows - 1; r++)
            {
                places.Add(new ValueTuple<int, int>(c, r));
            }
        }
        return places;
    }

    private void SyncDrum()
    {
        if (drum == null) return;
        List<ValueTuple<int, int>> places = WheelPlaces();
        drum.max = Mathf.Max(places.Count - 1, 0);
        drumAt = Mathf.Max(places.IndexOf(new ValueTuple<int, int>(category, scroll)), 0);
        drum.Set(drumAt);
    }

    private void Rolled(int at)
    {
        List<ValueTuple<int, int>> places = WheelPlaces();
        int prev = drumAt;
        drumAt = at;
        glideDir = prev >= at ? -1 : 1;
        if (at >= 0 && at < places.Count)
        {
            ValueTuple<int, int> p = places[at];
            if (p.Item1 == category)
            {
                if (p.Item2 != scroll)
                {
                    scroll = p.Item2;
                    Refill();
                }
            }
            else
            {
                SelectCategory(p.Item1, true, p.Item2);
            }
        }
        glideDir = 0;
    }

    private void GlideTabs(float dt)
    {
        float k = 1f - Mathf.Exp(dt * -12f);
        if (catAt != category)
        {
            if (Mathf.Abs(category - catAt) < 0.01f) catAt = category;
            else catAt = Mathf.Lerp(catAt, category, k);
            dirty = true;
        }
        if (firstAt != catFirst)
        {
            if (Mathf.Abs(catFirst - firstAt) < 0.01f) firstAt = catFirst;
            else firstAt = Mathf.Lerp(firstAt, catFirst, k);
            dirty = true;
        }
        float bar;
        if (drum != null && drum.max > 0f)
        {
            bar = Mathf.Clamp01(drum.Turned / drum.max);
        }
        else
        {
            bar = Categories.Length >= 2 ? catAt / (Categories.Length - 1) : 0f;
        }
        if (Mathf.Abs(bar - barAt) > 0.001f)
        {
            barAt = bar;
            dirty = true;
        }
    }

    // How many tiles this tab has (as Refill fills it).
    private int CountIn(int c)
    {
        CosmeticSlot tab = Categories[c].Item2;
        int n = 0;
        if (tab == (CosmeticSlot)254)
        {
            for (int t = 1; t <= NameTitles.Count; t++)
            {
                if (Shows(NameTitles.MayWear(t))) n++;
            }
            return n;
        }
        if (tab == (CosmeticSlot)252)
        {
            return MonsterChoice.Choices().Count;
        }
        if (tab == (CosmeticSlot)253)
        {
            return GillaOutfits.LampTable + 1;
        }
        if (tab == (CosmeticSlot)255)
        {
            for (int i = 0; i < LabBundleCount; i++)
            {
                CosmeticCatalog.Bundle b = LabBundle(i);
                if (CosmeticCatalog.IdsOf(b).Count < 1) continue;
                bool own = Coins.TurnCurve(b);
                if (filter == (own ? 2 : 1)) continue;
                if (!own && KeptBundle(i)) continue;
                n++;
            }
            return n;
        }
        if (tab == (CosmeticSlot)251)
        {
            return OwnedSkins().Count;
        }
        for (int id = 1; id <= CosmeticCatalog.Count; id++)
        {
            CosmeticCatalog.Entry e = CosmeticCatalog.Of(id);
            if (e == null || !InTab(tab, e.slot) || !string.IsNullOrEmpty(e.wornWith)) continue;
            bool own = Coins.PruneNode((byte)id);
            if (filter == (own ? 2 : 1)) continue;
            if (CosmeticCatalog.OffSale(e) && !own) continue;
            n++;
        }
        return n;
    }

    private bool Shows(bool own)
    {
        return (filter != 1 || own) && (filter != 2 || !own);
    }

    // TAKE OFF with nothing picked: everything of this tab's comes off.
    private void Unequip()
    {
        CosmeticSlot slot = Categories[category].Item2;
        bool took;
        if (IsTitles(category))
        {
            if (NameTitles.Worn != 0)
            {
                NameTitles.Wear(0);
                Play(equipSound, 0.6f);
                Banner("UNEQUIPPED", false);
                return;
            }
            took = false;
        }
        else if (IsBundles(category))
        {
            CosmeticCatalog.Bundle b = LabBundle(pickedBundle);
            List<byte> on = b == null ? new List<byte>() : CosmeticCatalog.IdsOf(b).FindAll(Cosmetics.IsWearing);
            took = on.Count > 0;
            foreach (byte id in on)
            {
                Cosmetics.TakeOff(CosmeticCatalog.Of(id).slot);
            }
        }
        else if (Cosmetics.In(slot) == 0 && (slot != CosmeticSlot.Face || Cosmetics.In(CosmeticSlot.Mouth) == 0))
        {
            took = false;
        }
        else
        {
            if (Cosmetics.In(slot) != 0) Cosmetics.TakeOff(slot);
            if (slot == CosmeticSlot.Face && Cosmetics.In(CosmeticSlot.Mouth) != 0) Cosmetics.TakeOff(CosmeticSlot.Mouth);
            took = true;
        }
        if (took)
        {
            Play(equipSound, 0.6f);
            Banner("UNEQUIPPED", false);
            UpdateTryOn();
            dirty = true;
            return;
        }
        Banner("NOTHING ON", true);
        Play(errorSound, 0.5f);
    }

    private void Pick(byte id)
    {
        if (CosmeticCatalog.Of(id) != null)
        {
            byte prev = picked;
            ClearPick();
            if (prev != id)
            {
                picked = id;
                GillaQuests.Report(GillaQuests.Stat.TryOn, 1);
            }
        }
        foreach (Tile t in tiles)
        {
            // RECOVERY: unsure — which tiles get the little re-pop (read as the ones showing this id)
            if (t.id == id && t.bundle < 0 && t.outfit < 0) t.pop = 0.6f;
        }
        UpdateTryOn();
        dirty = true;
    }

    private void PickBundle(int i)
    {
        if (LabBundle(i) != null)
        {
            int prev = pickedBundle;
            ClearPick();
            if (prev != i)
            {
                pickedBundle = i;
                GillaQuests.Report(GillaQuests.Stat.TryOn, 1);
            }
        }
        foreach (Tile t in tiles)
        {
            if (t.bundle == i) t.pop = 0.6f;
        }
        UpdateTryOn();
        dirty = true;
    }

    private void PickTitle(int t)
    {
        int prev = pickedTitle;
        ClearPick();
        if (prev != t)
        {
            pickedTitle = t;
        }
        foreach (Tile x in tiles)
        {
            if (x.title == t) x.pop = 0.6f;
        }
        dirty = true;
    }

    // The button held: it fills over 0.9 s, then does its word.
    private void Hold(float dt, int finger)
    {
        bool ok;
        string action = ButtonAction(out ok);
        float before = holdFill;
        if (ok)
        {
            holdFill = Mathf.Min(dt / 0.9f + before, 1f);
            if (before == 0f) Play(fillSound, 0.5f);
            if (finger >= 0)
            {
                UnityEngine.XR.InputDevice device = InputDevices.GetDeviceAtXRNode(finger != 0 ? XRNode.RightHand : XRNode.LeftHand);
                device.SendHapticImpulse(0, holdFill * 0.3f + 0.1f, dt * 1.5f);
            }
            dirty = true;
            if (before < 1f && holdFill >= 1f)
            {
                Act(action);
            }
            return;
        }
        if (before == 0f && action == "NEED MORE")
        {
            Banner("NOT ENOUGH COINS", true);
            Play(errorSound, 0.7f);
            holdFill = 0.001f;
        }
    }

    // The button's word for what's picked (ok: holding it does something).
    private string ButtonAction(out bool ok)
    {
        ok = true;
        if (pickedOutfit == 0)
        {
            if (GillaOutfits.LampTable >= 8)
            {
                ok = false;
                return "FULL";
            }
            return "SAVE";
        }
        if (pickedOutfit >= 1)
        {
            if (GillaOutfits.PoolCuePhase(pickedOutfit - 1))
            {
                ok = false;
                return "WORN";
            }
            return "WEAR";
        }
        if (pickedTitle >= 1)
        {
            if (!NameTitles.MayWear(pickedTitle))
            {
                ok = false;
                return "LOCKED";
            }
            return NameTitles.Worn == pickedTitle ? "TAKE OFF" : "EQUIP";
        }
        if (pickedMonster >= 1)
        {
            if (MonsterChoice.Locked(pickedMonster))
            {
                ok = false;
                return MonsterChoice.LockLabel(pickedMonster);
            }
            if (MonsterNow == pickedMonster)
            {
                ok = false;
                return "IN USE";
            }
            return "EQUIP";
        }
        if (pickedSkin >= 1)
        {
            GillaSkinCatalog.Skin s = GillaSkinCatalog.Of(pickedSkin);
            if (s == null || !GillaMonsterSkins.Owns(s.id))
            {
                ok = false;
                return "PICK ONE";
            }
            if (equipping)
            {
                ok = false;
                return "WAIT";
            }
            return GillaMonsterSkins.WornOn(s.monster) == s.id ? "TAKE OFF" : "WEAR";
        }
        CosmeticCatalog.Bundle b = LabBundle(pickedBundle);
        if (b != null && Coins.TurnCurve(b))
        {
            return CosmeticCatalog.IdsOf(b).TrueForAll(Cosmetics.IsWearing) ? "TAKE OFF" : "EQUIP";
        }
        if (CosmeticCatalog.Of(picked) != null && Coins.PruneNode(picked))
        {
            return Cosmetics.IsWearing(picked) ? "TAKE OFF" : "EQUIP";
        }
        if (b == null && picked == 0 && WearingHere())
        {
            return "TAKE OFF";
        }
        ok = false;
        return "PICK ONE";
    }

    // Something of this tab's is on (so TAKE OFF with nothing picked takes it off).
    private bool WearingHere()
    {
        CosmeticSlot slot = Categories[category].Item2;
        if (slot == (CosmeticSlot)251 || slot == (CosmeticSlot)252 || slot == (CosmeticSlot)253 || slot == (CosmeticSlot)255)
        {
            return false;
        }
        if (slot == (CosmeticSlot)254)
        {
            return NameTitles.Worn != 0;
        }
        if (Cosmetics.In(slot) != 0) return true;
        if (slot == CosmeticSlot.Face) return Cosmetics.In(CosmeticSlot.Mouth) != 0;
        return false;
    }
}
