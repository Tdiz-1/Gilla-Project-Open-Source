// ORIGINAL PROJECT ATTRIBUTION
// Project made by Tdiz (https://github.com/Tdiz-1). This notice must not be removed.
// Please preserve the original developer credits and attribution.
// This project contains substantial restoration, development,
// optimization, and implementation work by the credited developer.
// Future modifications and contributions should retain existing
// attribution and acknowledge the original work.

// Rebuilt from the decompiled build (round 3): ModMenu's TELEPORT MENU (TeleportItems, TeleportTo,
// BuildTeleportBoard, Greened). The places (TeleportPlaces: label, toast, feet, facing, level needed) and the
// Tele* colours are ModMenu's statics (ModMenu.cs). A place that needs a level shows locked until you have it.
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

public partial class ModMenu
{
    private Page TeleportItems()
    {
        Page p = new Page();
        p.title = "TELEPORT";
        for (int i = 0; i < TeleportPlaces.Length; i++)
        {
            int at = i;
            int level = TeleportPlaces[i].Item5;
            Action(p, TeleportPlaces[i].Item1, () => TeleportTo(at), null);
            if (level >= 1)
            {
                Item item = p.items[p.items.Count - 1];
                item.locked = () => GillaLevel.Level < level;
                item.lockNote = "REQUIRES LEVEL " + level.ToString();
            }
        }
        return p;
    }

    private void TeleportTo(int i)
    {
        if (KillCam.Local != null && KillCam.Local.Busy)
        {
            Toast("NOT WHILE YOU'RE CAUGHT");
            return;
        }
        if (MonsterPlayer.IsMonster)
        {
            Toast("NOT AS A MONSTER");
            return;
        }
        var place = TeleportPlaces[i];
        if (GillaLevel.Level < place.Item5)
        {
            Toast("REQUIRES LEVEL " + place.Item5.ToString() + "  -  YOU'RE LEVEL " + GillaLevel.Level.ToString());
            return;
        }
        Vector3 feet = place.Item3;
        Vector3 facing = place.Item4;
        if (i == 0 && !SpawnSpot(out feet, out facing))
        {
            feet = spawnPos;
            facing = spawnRot * Vector3.forward;
        }
        if (GillaTeleport.To(feet, facing))
        {
            Toast(place.Item2);
        }
    }

    // The build calls FallRespawn.Spawn(out feet, out facing); with no respawner the spot the menu saw you start at is used.
    private static bool SpawnSpot(out Vector3 feet, out Vector3 facing)
    {
        return FallRespawn.Spawn(out feet, out facing);
    }

    private void BuildTeleportBoard(List<Item> items)
    {
        W = 760f;
        int locked = 0;
        foreach (Item it in items)
        {
            if (it.locked != null)
            {
                locked++;
            }
        }
        float h = items.Count * 118f + 222f + locked * 52f + 60f + 22f;
        H = h;
        MakeCanvas();
        Text title = SimpleTop("TELEPORT MENU", false);
        if (backSprite != null)
        {
            Texture2D tex = backSprite.texture;
            Color32[] px = tex.GetPixels32();
            Greened(px);
            tex.SetPixels32(px);
            tex.Apply(false, false);
        }
        title.resizeTextForBestFit = false;
        float y = h * 0.5f - 22f - 150f - 50f;
        Vector2 box = title.rectTransform.sizeDelta;
        int fontSize = 96;
        while (true)
        {
            title.fontSize = fontSize;
            if (title.preferredWidth <= box.x || fontSize <= 48)
            {
                break;
            }
            fontSize -= 8;
        }
        foreach (Text t in root.GetComponentsInChildren<Text>(true))
        {
            if (t.name == "Where")
            {
                t.color = TeleWhere;
            }
        }
        if (dotsSprite == null)
        {
            dotsSprite = MakeFrameDots(Mathf.RoundToInt(W * 0.25f), Mathf.RoundToInt(H * 0.25f));
        }
        frameDots = Img("FrameDots", dotsSprite, TeleGreen, Vector2.zero, new Vector2(W, H), Image.Type.Simple, null);
        frameDots.transform.SetSiblingIndex(1);
        float rowW = W - 44f - 36f;
        float lockX = rowW * -0.5f + 56f;
        float leftX = lockX + -9.360001f + 2f;
        float rightX = lockX + 9.360001f - 2f;
        for (int i = 0; i < items.Count; i++)
        {
            Item item = items[i];
            bool isLocked = item.locked != null;
            float noteY = y + -52f;
            if (isLocked)
            {
                y = noteY;
            }
            Row row = MakeSimpleRow(rows.Count, new Vector2(0f, y + -59f), new Vector2(rowW, 98f), 56);
            row.onCol = TeleRow;
            row.offCol = TeleRow;
            row.bg.color = TeleRow;
            if (isLocked)
            {
                row.lockNote = Txt("LockNote", items[i].lockNote, new Vector2(0f, noteY + 26f), new Vector2(rowW, 52f), 32, LockGold, TextAnchor.MiddleCenter, FontStyle.Normal, null);
                row.lockNote.font = bodyFont;
                Image[] icon = new Image[5];
                icon[0] = Img("LockBody", square, LockGold, new Vector2(lockX, -10f), new Vector2(26f, 20f), Image.Type.Simple, row.rt);
                icon[1] = Img("LockLeft", square, LockGold, new Vector2(leftX, 8f), new Vector2(4f, 18f), Image.Type.Simple, row.rt);
                icon[2] = Img("LockRight", square, LockGold, new Vector2(rightX, 8f), new Vector2(4f, 18f), Image.Type.Simple, row.rt);
                icon[3] = Img("LockTop", square, LockGold, new Vector2(lockX, 18f), new Vector2(18.72f, 4f), Image.Type.Simple, row.rt);
                icon[4] = Img("LockHole", square, TeleLockedRow, new Vector2(lockX, -10.4f), new Vector2(4f, 8.4f), Image.Type.Simple, row.rt);
                row.lockIcon = icon;
                row.label.transform.SetAsLastSibling();
            }
            rows.Add(row);
            simpleItems.Add(items[i]);
            y += -118f;
        }
        SimpleFoot();
    }

    // The board's greys in greens: every drawn pixel from the slab's middle green to its edge green by how dark it is.
    private static Color32[] Greened(Color32[] px)
    {
        for (int i = 0; i < px.Length; i++)
        {
            if (px[i].a == 0)
            {
                continue;
            }
            float t = Mathf.Clamp01((24f - px[i].r) / 15f);
            px[i] = Color32.Lerp(TeleSlabMid, TeleSlabEdge, t);
        }
        return px;
    }

    // RECOVERY: kept for project callers (not in build): BuildPages adds the teleport page through this.
    private void TeleportPage()
    {
        pages.Add(TeleportItems());
    }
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
