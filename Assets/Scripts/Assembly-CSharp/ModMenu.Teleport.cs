// Shipped-build addition to ModMenu (its Kind.Teleport, TeleportPlaces, TeleportItems, TeleportTo,
// BuildTeleportBoard and the Tele* colours; no method bodies survived): the TELEPORT MENU.
// It's sold on the spawn yard's menu stand 3 (GillaMenuStand: sku gilla_teleport_menu, item TeleportMenu)
// and works like the SIZE / OP / PUNCH menus: an account the server says owns the TeleportMenu item
// (ModMenuAccess.Adopt) gets it, worn or not from its stand (EQUIP / UNEQUIP), held up with Y like them,
// beside the owner's menu or another menu when more than one is worn, and only in the regular game
// (ModMenuAccess.OffHere). Nobody gets it any other way.
// The board is the stand's picture (Gilla_TeleportMenu_Stand): black, neon green, one column of four
// places, one poke each: Spawn, Backrooms, Caves, Deep Mines. Every jump goes through GillaTeleport (the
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
            anchor = "Gilla_NewBase/DeepLift/DeepElevator", ahead = 2.2f },
    };

    // Black and neon green: the frame's dots, the rows' edges and words, the title; the board and rows black.
    private static readonly Color TeleGreen = new Color(0.22f, 1f, 0.32f, 1f);
    private static readonly Color TeleDim = new Color(0.22f, 1f, 0.32f, 0.6f);
    private static readonly Color TeleRow = new Color(0.008f, 0.012f, 0.008f, 1f);
    private static readonly Color32 TeleSlabMid = new Color32(8, 12, 8, 255);
    private static readonly Color32 TeleSlabEdge = new Color32(0, 0, 0, 255);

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

    // The board, as the stand's picture: the title and its line, then one wide row a place, top to bottom.
    private void BuildTeleportBoard(List<Item> items)
    {
        W = 1080f;
        opLook = true;      // sized like the OP board (its width, its fit)
        Accent = TeleGreen;     // a poked row's glow, the toast
        AccentHot = TeleGreen;
        int count = Mathf.Max(1, items.Count);
        float h = count * 118f + 222f + 60f + 22f;
        H = h;
        MakeCanvas();
        TeleTop("TELEPORT MENU");
        float rowW = W - 44f - 120f;
        for (int i = 0; i < items.Count; i++)
        {
            Vector2 at = new Vector2(0f, h * 0.5f - 22f - 150f - 50f - 59f + i * -118f);
            Row row = MakeSimpleRow(rows.Count, at, new Vector2(rowW, 98f), 56);
            row.offCol = TeleRow;
            row.onCol = TeleRow;
            row.bg.color = TeleRow;
            row.label.color = TeleGreen;
            row.glow.color = new Color(TeleGreen.r, TeleGreen.g, TeleGreen.b, 0f);
            if (row.box != null)
            {
                for (int k = 0; k < row.box.Length; k++)
                {
                    row.box[k].color = TeleGreen;
                }
                row.box = null;     // left green (nothing on this board is a toggle to light them)
            }
            rows.Add(row);
            simpleItems.Add(items[i]);
        }
        SimpleFoot();
        footText.color = TeleDim;
    }

    private Text TeleTop(string name)
    {
        Sprite sprite = MakeTeleBack(Mathf.RoundToInt(W * 0.25f), Mathf.RoundToInt(H * 0.25f));
        backSprite = sprite;
        Img("Frame", sprite, Color.white, Vector2.zero, new Vector2(W, H), Image.Type.Simple, null);
        float y = H * 0.5f - 22f - 75f;
        Text title = Txt("Title", name, new Vector2(0f, y), new Vector2(W - 66f, 130f), 96, TeleGreen, TextAnchor.MiddleCenter, FontStyle.Normal, null);
        title.font = titleFont;
        Text where = Txt("Where", "only works in the regular game", new Vector2(0f, y - 100f), new Vector2(W - 66f, 50f), 32, TeleDim, TextAnchor.MiddleCenter, FontStyle.Normal, null);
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

    // The board's greys in black and neon green: its slab black (a touch lighter in the middle), its
    // dotted frame neon green.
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

    // The board's foot while nothing's being said.
    private const string TeleFoot = "hold Y, poke a place";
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
