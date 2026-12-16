// ORIGINAL PROJECT ATTRIBUTION
// Please preserve the original developer credits and attribution.
// This project contains substantial restoration, development,
// optimization, and implementation work by the credited developer.
// Future modifications and contributions should retain existing
// attribution and acknowledge the original work.

// Shipped-build addition to ModMenu (its Kind.Teleport, TeleportPlaces, TeleportItems, TeleportTo,
// BuildTeleportBoard and the Tele* colours; no method bodies survived): the TELEPORT MENU.
// It's sold on the spawn yard's menu stand 3 (GillaMenuStand: sku gilla_teleport_menu, item TeleportMenu)
// and works like the SIZE / OP / PUNCH menus: an account the server says owns the TeleportMenu item
// (ModMenuAccess.Adopt) gets it, worn or not from its stand (EQUIP / UNEQUIP), held up with Y like them,
// beside the owner's menu or another menu when more than one is worn, and only in the regular game
// (ModMenuAccess.OffHere). Nobody gets it any other way.
// The board looks like the stand's picture (Gilla_TeleportMenu_Stand) and the shipped game's held menu: a
// near-square dark green board (lighter in the middle) with a bright green dotted frame, a white title, a
// pale green "only works in the regular game", and one column of places, one poke each: Spawn, Backrooms,
// Caves, then a gap, then Deep Mines (rows dark green, outlined bright green, white words). Nothing written
// along its foot while nothing's being said. Every jump goes through GillaTeleport (the
// place it lands in switched on first, the floor found under it, a clear spot next to it if it's in
// something), never while you're caught or a monster.
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

public partial class ModMenu
{
    // A place on the teleport menu: a set spot (feet, facing), or one found in the scene from an anchor
    // (`ahead` metres along the anchor's forward, facing along it).
    private struct TelePlace
    {
        public string label;
        public string toast;
        public Vector3 feet;
        public Vector3 facing;
        public string anchor;
        public float ahead;
        public bool spawn;
        public bool apart;      // a gap above it on the board (the shipped menu sets Deep Mines apart)
    }

    private static readonly TelePlace[] TeleportPlaces = new TelePlace[]
    {
        // where you started (the yard by the spawn)
        new TelePlace { label = "Spawn", toast = "BACK AT SPAWN", feet = new Vector3(-10.2f, 0.05f, 62.85f), facing = Vector3.forward, spawn = true },
        // the long hall under the base, down its length
        new TelePlace { label = "Backrooms", toast = "IN THE BACKROOMS", feet = new Vector3(-28.6f, -18f, 96.5f), facing = Vector3.left },
        // the base cave's first hollow, past the dig site's broken wall
        new TelePlace { label = "Caves", toast = "IN THE CAVES", feet = new Vector3(65f, -4.42f, 60.5f), facing = Vector3.right },
        // the deep mines, in front of the lift's bottom landing, looking out into them
        new TelePlace { label = "Deep Mines", toast = "IN THE DEEP MINES", feet = new Vector3(89.8f, -89.9f, -45.4f), facing = Vector3.forward,
            anchor = "Gilla_NewBase/DeepLift/DeepElevator", ahead = 2.2f, apart = true },
    };

    // The stand picture's colours (Gilla_TeleportMenu_Stand): bright green dots and row edges, dark green
    // rows, a dark green board lighter in the middle, white words, a pale green line under the title.
    private static readonly Color TeleGreen = new Color32(40, 229, 73, 255);
    private static readonly Color TeleBox = new Color32(40, 220, 70, 255);
    private static readonly Color TeleRow = new Color32(10, 34, 14, 255);
    private static readonly Color TeleWords = new Color32(240, 240, 240, 255);
    private static readonly Color TeleTitle = new Color32(245, 245, 245, 255);
    private static readonly Color TeleWhere = new Color32(200, 230, 200, 255);
    private static readonly Color TeleDim = new Color32(200, 230, 200, 200);
    private static readonly Color32 TeleSlabMid = new Color32(21, 60, 25, 255);
    private static readonly Color32 TeleSlabEdge = new Color32(9, 25, 11, 255);

    // GillaTeleport's floors (everything but the players' own layers and Ignore Raycast).
    private const int TeleFloors = -7941;
    private const float TeleRadius = 0.28f;

    private void TeleportPage()
    {
        pages.Add(TeleportItems());
    }

    private Page TeleportItems()
    {
        Page p = new Page();
        p.title = "TELEPORT";
        for (int i = 0; i < TeleportPlaces.Length; i++)
        {
            int index = i;
            Action(p, TeleportPlaces[i].label, () => TeleportTo(index), null);
        }
        return p;
    }

    private void TeleportTo(int i)
    {
        if (i < 0 || i >= TeleportPlaces.Length || !TeleFree())
        {
            return;
        }
        TelePlace place = TeleportPlaces[i];
        Vector3 feet = place.feet;
        Vector3 facing = place.facing;
        if (place.spawn)
        {
            if (spawnPos != Vector3.zero)
            {
                feet = spawnPos;
                facing = spawnRot * Vector3.forward;
            }
        }
        else if (!string.IsNullOrEmpty(place.anchor))
        {
            GameObject found = GameObject.Find(place.anchor);
            if (found != null)
            {
                Transform a = found.transform;
                Vector3 along = Vector3.ProjectOnPlane(a.forward, Vector3.up);
                if (along.sqrMagnitude > 0.0001f)
                {
                    along.Normalize();
                    feet = a.position + along * place.ahead;
                    feet.y = a.position.y;
                    facing = along;
                }
            }
        }
        if (TeleJump(feet, facing))
        {
            Toast(place.toast);
        }
    }

    // Not while you're caught, or a monster (as MoveBy).
    private bool TeleFree()
    {
        if (KillCam.Local != null && KillCam.Local.Busy)
        {
            Toast("NOT WHILE YOU'RE CAUGHT");
            return false;
        }
        if (MonsterPlayer.IsMonster)
        {
            Toast("NOT AS A MONSTER");
            return false;
        }
        if (gt == null)
        {
            return false;
        }
        return true;
    }

    // Switches the place on, finds a clear spot, jumps.
    private bool TeleJump(Vector3 feet, Vector3 facing)
    {
        GillaPlaces.Prepare(feet);
        GillaBackroomsSwitch.Prepare(feet);
        GillaMineZones.Prepare(feet);
        Vector3 spot = TeleSettle(feet);
        if (!GillaTeleport.To(spot, facing.sqrMagnitude > 0.0001f ? facing : Head().forward))
        {
            Toast("CAN'T TELEPORT RIGHT NOW");
            return false;
        }
        Physics.SyncTransforms();
        return true;
    }

    // The floor under a spot (within a little above and below it); if a body wouldn't fit there, the
    // nearest spot round it that has a floor and room, in sight of it. The spot itself when nothing better
    // turns up (its place may still be switching on, its floors not there yet).
    private static Vector3 TeleSettle(Vector3 feet)
    {
        Vector3 floor;
        if (TeleFloor(feet, out floor))
        {
            feet = floor;
        }
        if (TeleRoomy(feet))
        {
            return feet;
        }
        for (int ring = 1; ring <= 5; ring++)
        {
            float r = ring * 0.45f;
            for (int k = 0; k < 8; k++)
            {
                float a = (k + (ring & 1) * 0.5f) * Mathf.PI * 0.25f;
                Vector3 p = feet + new Vector3(Mathf.Sin(a), 0f, Mathf.Cos(a)) * r;
                Vector3 f;
                if (!TeleFloor(p, out f) || Mathf.Abs(f.y - feet.y) > 1f)
                {
                    continue;
                }
                if (!TeleRoomy(f))
                {
                    continue;
                }
                Vector3 eye = feet + Vector3.up * 1.2f;
                Vector3 eye2 = f + Vector3.up * 1.2f;
                if (Physics.Linecast(eye, eye2, TeleFloors, QueryTriggerInteraction.Ignore))
                {
                    continue;
                }
                return f;
            }
        }
        return feet;
    }

    private static bool TeleFloor(Vector3 at, out Vector3 floor)
    {
        RaycastHit hit;
        if (Physics.Raycast(at + Vector3.up * 1.2f, Vector3.down, out hit, 3.2f, TeleFloors, QueryTriggerInteraction.Ignore))
        {
            floor = hit.point;
            return true;
        }
        floor = at;
        return false;
    }

    private static bool TeleRoomy(Vector3 feet)
    {
        Vector3 low = feet + Vector3.up * (TeleRadius + 0.12f);
        Vector3 high = feet + Vector3.up * 1.45f;
        return !Physics.CheckCapsule(low, high, TeleRadius, TeleFloors, QueryTriggerInteraction.Ignore);
    }

    // The board, laid out as the shipped game's held menu (near square): the title and its line, then one
    // row a place, top to bottom, with a gap above a place set apart; room under the rows for what's said.
    // Sizes are the board's own units (the board is fitted to the rig by its larger side, as the other boards).
    private const float TeleW = 900f;
    private const float TeleTitleY = 152f;      // from the top: the title's middle
    private const float TeleWhereY = 205f;      //               its line's middle
    private const float TeleRowsTop = 246f;     //               the first row's top
    private const float TeleRowH = 86f;
    private const float TeleRowStep = 114f;
    private const float TeleApart = 64f;        // the gap above a place set apart
    private const float TeleRowW = 668f;
    private const float TeleUnder = 132f;       // under the last row: the foot

    private void BuildTeleportBoard(List<Item> items)
    {
        W = TeleW;
        opLook = false;     // fitted like the other boards by its larger side (not the OP board's wider fit)
        Accent = TeleGreen;     // a poked row's glow, the toast
        AccentHot = TeleGreen;
        int count = Mathf.Max(1, items.Count);
        float rowsH = TeleRowH + (count - 1) * TeleRowStep;
        for (int i = 1; i < items.Count; i++)
        {
            if (TeleApartAt(items[i])) rowsH += TeleApart;
        }
        float h = TeleRowsTop + rowsH + TeleUnder;
        H = h;
        MakeCanvas();
        TeleTop("TELEPORT MENU");
        float y = h * 0.5f - TeleRowsTop - TeleRowH * 0.5f;
        for (int i = 0; i < items.Count; i++)
        {
            if (i > 0)
            {
                y -= TeleRowStep;
                if (TeleApartAt(items[i])) y -= TeleApart;
            }
            Vector2 at = new Vector2(0f, y);
            Vector2 size = new Vector2(TeleRowW, TeleRowH);
            Row row = MakeSimpleRow(rows.Count, at, size, 72);
            row.offCol = TeleRow;
            row.onCol = TeleRow;
            row.bg.color = TeleRow;
            row.label.color = TeleWords;
            row.label.rectTransform.sizeDelta = new Vector2(size.x - 40f, size.y - 14f);
            row.glow.color = new Color(TeleGreen.r, TeleGreen.g, TeleGreen.b, 0f);
            if (row.box != null)
            {
                // plain outlined rows, square corners (not the size board's crossed corners)
                for (int k = 0; k < row.box.Length; k++)
                {
                    if (row.box[k] != null) Destroy(row.box[k].gameObject);
                }
                Lines("Box", Vector2.zero, new Vector2(size.x - 4f, size.y - 4f), 5f, 0f, TeleBox, row.rt);
                row.label.transform.SetAsLastSibling();
                row.box = null;     // left green (nothing on this board is a toggle to light them)
            }
            rows.Add(row);
            simpleItems.Add(items[i]);
        }
        SimpleFoot();
        footText.rectTransform.anchoredPosition = new Vector2(0f, h * -0.5f + TeleUnder * 0.45f);
        footText.rectTransform.sizeDelta = new Vector2(W - 120f, 40f);
        footText.resizeTextMaxSize = 30;
        footText.fontSize = 30;
        footText.color = TeleDim;
    }

    // Whether this row's place is set apart (a gap above it).
    private static bool TeleApartAt(Item item)
    {
        if (item == null) return false;
        for (int i = 0; i < TeleportPlaces.Length; i++)
        {
            if (TeleportPlaces[i].apart && item.label == TeleportPlaces[i].label) return true;
        }
        return false;
    }

    private Text TeleTop(string name)
    {
        Sprite sprite = MakeTeleBack(Mathf.RoundToInt(W * 0.25f), Mathf.RoundToInt(H * 0.25f));
        backSprite = sprite;
        Img("Frame", sprite, Color.white, Vector2.zero, new Vector2(W, H), Image.Type.Simple, null);
        Text title = Txt("Title", name, new Vector2(0f, H * 0.5f - TeleTitleY), new Vector2(W - 120f, 76f), 52, TeleTitle, TextAnchor.MiddleCenter, FontStyle.Normal, null);
        title.font = titleFont;
        Text where = Txt("Where", "only works in the regular game", new Vector2(0f, H * 0.5f - TeleWhereY), new Vector2(W - 160f, 40f), 31, TeleWhere, TextAnchor.MiddleCenter, FontStyle.Normal, null);
        where.font = bodyFont;
        return title;
    }

    private static Sprite MakeTeleBack(int w, int h)
    {
        Texture2D tex = new Texture2D(w, h, TextureFormat.RGBA32, false);
        tex.filterMode = FilterMode.Point;
        tex.wrapMode = TextureWrapMode.Clamp;
        tex.name = "ModMenu Teleport Board";
        Color32[] px = new Color32[h * w];
        GillaBoardLook.Clear(px, w, h);
        GillaBoardLook.Frame(px, w, h, 3);
        tex.SetPixels32(Greened(px));
        tex.Apply(false, false);
        return Sprite.Create(tex, new Rect(0f, 0f, w, h), new Vector2(0.5f, 0.5f), 100f, 0, SpriteMeshType.FullRect);
    }

    // The board's greys in the stand picture's greens: its slab dark green (lighter in the middle), its
    // dotted frame bright green.
    private static Color32[] Greened(Color32[] px)
    {
        Color32[] o = new Color32[px.Length];
        Color32 dots = TeleGreen;
        for (int i = 0; i < px.Length; i++)
        {
            Color32 c = px[i];
            if (c.a == 0)
            {
                o[i] = c;
                continue;
            }
            int v = c.r;
            if (v >= 100)
            {
                o[i] = dots;
                continue;
            }
            // GillaBoardLook's slab runs from 24 in the middle to 9 at the edges
            float t = Mathf.Clamp01((24f - v) / 15f);
            o[i] = Color32.Lerp(TeleSlabMid, TeleSlabEdge, t);
        }
        return o;
    }

    // The board's foot while nothing's being said: nothing (the shipped menu has no line there).
    private const string TeleFoot = "";
}

// The teleport menu's part of ModMenuAccess: the account's TeleportMenu item, as the server lists it.
public static partial class ModMenuAccess
{
    public const string TeleportItem = "TeleportMenu";

    // Whether the server says this account owns the teleport menu.
    public static bool HasTeleport { get; private set; }

    private static bool TeleportHere
    {
        get { return HasTeleport; }
    }

    public static bool OwnerHasTeleport
    {
        get
        {
            if (OwnerHere) return OwnerEquipped(TeleportItem);
            return false;
        }
    }

    private static void AdoptTeleport(string[] owned)
    {
        bool teleport = Has(owned, TeleportItem);
        if (teleport == HasTeleport)
        {
            return;
        }
        HasTeleport = teleport;
        Debug.Log("[ModMenu] the server says your account " + (teleport ? "has" : "no longer has") + " the teleport menu");
        ModMenu.AttachIfOwner();
    }
}
