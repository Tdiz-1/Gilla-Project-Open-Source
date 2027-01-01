// ORIGINAL PROJECT ATTRIBUTION
// Project made by Tdiz (https://github.com/Tdiz-1). This notice must not be removed.
// Please preserve the original developer credits and attribution.
// This project contains substantial restoration, development,
// optimization, and implementation work by the credited developer.
// Future modifications and contributions should retain existing
// attribution and acknowledge the original work.

// Rebuilt from the decompiled build (IL2CPP ISIL and its ARM64). GillaMenuStand: a mod-menu add-on's stand in
// the shop. Its screen (drawn here: GillaBoardLook's board, the menu's name, a line under it and a button)
// shows the price, PAYING, CHECKING, EQUIP / UNEQUIP once it's yours, or SOON for a stand waiting for a menu;
// pressing its key buys it (GillaPurchases: PlayFab coins for the menus) or puts it on / takes it off.
// The moderators' stand (GillaMenuStand.Moderators.cs) sells nothing: MODS ONLY unless the server made you one.
using System;
using System.Collections.Generic;
using UnityEngine;

[ExecuteAlways]
public partial class GillaMenuStand : MonoBehaviour
{
    [Tooltip("The add-on: GillaPurchases' SKU (none: a stand waiting for a menu, SOON).")]
    public string sku;
    [Tooltip("What it gives your account: ModMenuAccess' item.")]
    public string item;
    [Tooltip("Its name, at the top of its screen.")]
    public string menuName;
    public PressKey buyKey;
    [Tooltip("Its screen, drawn here (W x H pixels).")]
    public Renderer screen;
    [Tooltip("The screen's letters (ScreenFonts: Assets/Gilla/Fonts/PixelOperatorHB8.txt, GillaLCD.txt).")]
    public TextAsset titleFont;
    [Tooltip("The screen's letters (ScreenFonts: Assets/Gilla/Fonts/PixelOperatorHB8.txt, GillaLCD.txt).")]
    public TextAsset textFont;
    public AudioClip buySound;
    public AudioClip denySound;
    public AudioClip equipSound;
    [Tooltip("How long (s) after paying it says CHECKING, while the server asks Meta.")]
    public float checkingFor = 20f;
    public static readonly RectInt Button = new RectInt(52, 66, 152, 40);
    private static readonly int BaseMap = Shader.PropertyToID("_BaseMap");
    private static readonly Color32[] Ink = new Color32[]
    {
        new Color32(6, 6, 6, 255),
        new Color32(6, 6, 6, 255)
    };
    private float nextAsk;
    private float checkingUntil;
    private float downUntil;
    private string shown;
    private string drawn;
    private bool drawnLive;
    private bool drawnDown;
    private Texture2D tex;
    private Color32[] px;
    private ScreenFont title;
    private ScreenFont text;
    private MaterialPropertyBlock block;

    public string Shown { get { return shown; } }

    public bool Live { get; private set; }

    private void OnEnable()
    {
        if (buyKey != null && Application.isPlaying)
        {
            buyKey.Pressed += OnPress;
        }
        Redraw();
    }

    public void Redraw()
    {
        title = titleFont != null ? new ScreenFont(titleFont.text) : null;
        text = textFont != null ? new ScreenFont(textFont.text) : null;
        drawn = null;
        Update();
    }

    private void OnDisable()
    {
        if (buyKey != null && Application.isPlaying)
        {
            buyKey.Pressed -= OnPress;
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

    private void Update()
    {
        bool noSku = string.IsNullOrEmpty(sku);
        bool mods = ForModerators;
        string price = null;
        if (!noSku)
        {
            price = GillaPurchases.MergeStage(sku);
        }
        bool owns = false;
        bool live;
        if (noSku && !mods)
        {
            shown = "SOON";
            live = false;
        }
        else
        {
            owns = ModMenuAccess.Owns(item);
            if (mods)
            {
                // The moderators' stand: nothing to buy, the server says who's a moderator.
                shown = owns ? (ModMenuAccess.Worn(item) ? "UNEQUIP" : "EQUIP") : "MODS ONLY";
                live = owns;
            }
            else if (owns)
            {
                shown = ModMenuAccess.Worn(item) ? "UNEQUIP" : "EQUIP";
                live = true;
            }
            else
            {
                // Paid, or it's bought and the server hasn't put it on the account yet.
                bool checking = Time.unscaledTime < checkingUntil || GillaPurchases.AlignTempoPath(sku);
                bool busy = GillaPurchases.LineWrist;
                if (checking)
                {
                    shown = "CHECKING";
                    live = false;
                }
                else if (busy)
                {
                    shown = "PAYING";
                    live = false;
                }
                else
                {
                    shown = price ?? "SOON";
                    live = price != null;
                }
            }
        }
        Live = live;
        if (buyKey != null && Application.isPlaying && buyKey.gameObject.activeSelf != Live)
        {
            buyKey.gameObject.SetActive(Live);
        }
        bool down = Time.unscaledTime < downUntil;
        if (drawn != null && drawn == shown && drawnLive == Live && drawnDown == down)
        {
            return;
        }
        drawn = shown;
        drawnDown = down;
        drawnLive = Live;
        Draw(shown, Live, down);
    }

    public void Press()
    {
        OnPress(buyKey);
    }

    private void OnPress(PressKey key)
    {
        if (!Live || GillaPurchases.LineWrist) return;
        downUntil = Time.unscaledTime + 0.2f;
        Component from = key != null ? (Component)key : this;
        int with = GillaToast.NearerHand(from.transform.position);
        if (!ModMenuAccess.Owns(item))
        {
            // Bought (PlayFab coins for a menu: GillaPurchases).
            GillaPurchases.PackBatch(sku, result =>
            {
                AudioClip clip = null;
                if (result == GillaPurchases.Result.Bought)
                {
                    checkingUntil = Time.unscaledTime + checkingFor;
                    ModMenuAccess.SetEquipped(item, true);
                    GillaToast.Show(with, "PURCHASED", menuName + " - HOLD Y", false);
                    clip = buySound;
                }
                else if (result == GillaPurchases.Result.Failed)
                {
                    GillaToast.Show(with, "PURCHASE FAILED", "IT DID NOT GO THROUGH - TRY AGAIN", true);
                    clip = denySound;
                }
                else if (result == GillaPurchases.Result.AlreadyPaid)
                {
                    checkingUntil = Time.unscaledTime + checkingFor;
                    GillaToast.Show(with, "ALREADY PAID", menuName + " IS ON ITS WAY - CHECKING WITH META", false);
                }
                if (clip != null)
                {
                    Sfx.Play(new AudioClip[] { clip }, transform.position + Vector3.up, 0.8f, 1f, 1f);
                }
            });
            return;
        }
        bool worn = ModMenuAccess.Worn(item);
        ModMenuAccess.SetWorn(item, !worn);
        GillaToast.Show(with, worn ? "UNEQUIPPED" : "EQUIPPED", worn ? menuName : menuName + " - HOLD Y", false);
        if (equipSound != null)
        {
            Sfx.Play(new AudioClip[] { equipSound }, transform.position + Vector3.up, 0.8f, 1f, 1f);
        }
    }

    private void Draw(string label, bool live, bool down)
    {
        if (screen == null) return;
        if (tex == null)
        {
            Texture2D t = new Texture2D(256, 128, TextureFormat.RGBA32, false);
            t.filterMode = FilterMode.Point;
            t.wrapMode = TextureWrapMode.Clamp;
            t.hideFlags = HideFlags.DontSave;
            t.name = "GillaMenuStand";
            tex = t;
            px = new Color32[256 * 128];
        }
        GillaBoardLook.Clear(px, 256, 128);
        GillaBoardLook.Frame(px, 256, 128, 3);
        string heading = string.IsNullOrEmpty(menuName) ? "COMING SOON" : menuName;
        int headScale = 2;
        int headY = 10;
        if (title != null)
        {
            bool fits = title.Measure(heading, 2) < 229;
            headScale = fits ? 2 : 1;
            headY = fits ? 10 : 14;
        }
        Line(title, 128, headY, heading, headScale, GillaBoardLook.White);
        GillaBoardLook.Rule(px, 256, 128, 10, 245, 34);
        string sub = ForModerators ? "FOR GILLA'S MODERATORS" : string.IsNullOrEmpty(sku) ? "A NEW MENU IS ON ITS WAY" : "ONLY WORKS IN THE REGULAR GAME";
        Line(text, 128, 43, sub, 1, GillaBoardLook.Dim);
        int bx = Button.xMin;
        int by = Button.yMin;
        int bw = Button.width;
        int bh = Button.height;
        Color32 colour = live ? (down ? GillaBoardLook.Dots : GillaBoardLook.Solid) : GillaBoardLook.Edge;
        // the button, its corners cut
        PixelFont.Fill(px, 256, 128, bx + 3, by, bw - 6, bh, colour);
        PixelFont.Fill(px, 256, 128, bx, by + 3, bw, bh - 6, colour);
        PixelFont.Fill(px, 256, 128, bx + 1, by + 1, bw - 2, bh - 2, colour);
        int scale = text != null && text.Measure(label, 2) > bw - 10 ? 1 : 2;
        int cap = text != null ? text.cap : 7;
        Line(text, bx + bw / 2, by + (bh - cap * scale) / 2, label, scale, live ? Ink : GillaBoardLook.Soft);
        tex.SetPixels32(px);
        tex.Apply(false);
        if (block == null)
        {
            block = new MaterialPropertyBlock();
        }
        screen.GetPropertyBlock(block);
        block.SetTexture(BaseMap, tex);
        screen.SetPropertyBlock(block);
    }

    private void Line(ScreenFont font, int x, int y, string line, int scale, Color32[] colours)
    {
        if (string.IsNullOrEmpty(line)) return;
        if (font == null)
        {
            PixelFont.Draw(px, 256, 128, x - PixelFont.Measure(line, scale) / 2, y, line, colours[0], scale);
            return;
        }
        ScreenFont.Style style = default(ScreenFont.Style);
        style.scale = scale;
        style.colours = colours;
        font.DrawCentred(px, 256, 128, x, y, line, style);
    }
}
