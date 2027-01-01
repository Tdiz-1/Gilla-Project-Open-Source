// ORIGINAL PROJECT ATTRIBUTION
// Project made by Tdiz (https://github.com/Tdiz-1). This notice must not be removed.
// Please preserve the original developer credits and attribution.
// This project contains substantial restoration, development,
// optimization, and implementation work by the credited developer.
// Future modifications and contributions should retain existing
// attribution and acknowledge the original work.

// Reconstructed from the IL2CPP build (decompiled, not the original source): rebuilt method by method
// from the build's code. GillaComputer's drawing: the frame every page shares (GillaOS, the page list, the
// lobby / room / players lines and the version), and the CODE and COLOR pages.
using UnityEngine;

public partial class GillaComputer
{
    // The game's version as shown (the build's footer and loading screen both show 95). The network's own
    // version, which keeps different builds apart, is NetworkBootstrap.NetVersion.
    public const int Version = 93;   // v93 build 515899, as the owner set it (the shipped build showed 95)

    // Draws the screen again when anything on it changed (or always, forced).
    private void Redraw(bool force)
    {
        NetworkBootstrap boot = NetworkBootstrap.Instance;
        int players = boot != null ? boot.PlayerCount : 0;
        int total = GillaOnline.Total;
        string kind = boot != null ? boot.KindLabel : "REGULAR";
        string room = boot != null ? (boot.Joining ? "..." : boot.RoomLabel) : "OFFLINE";
        string why = boot != null ? boot.OfflineWhy : "";
        string partyPart = "";
        if (page == 3)
        {
            partyPart = string.Concat(new string[]
            {
                "|", groupView.ToString(), ",", GillaParty.Version.ToString(), ",", GillaFriends.Looks.ToString(), ",",
                partyRow.ToString(), ",", (Time.unscaledTime - leaveArmedAt < 3f).ToString(), ",", GillaParty.WithLeader.ToString(), ",",
                (Time.unscaledTime - GillaParty.SaidAt < 4f).ToString(), "|", modeRow.ToString(), ",", GillaGroupJoin.Version.ToString(), ",",
                GillaGroupJoin.Saying.ToString(), ",", GillaGroupJoin.InCode.ToString(), ",",
                (Application.isPlaying ? GillaGroupJoin.Going(this) : 1).ToString()
            });
        }
        string audioPart = "";
        if (page == 4)
        {
            audioPart = string.Concat(new string[]
            {
                "|", audioRow.ToString(), ",", GillaAudioVolume.Get(GillaAudioVolume.Kind.Sfx).ToString(), ",",
                GillaAudioVolume.Get(GillaAudioVolume.Kind.Music).ToString(), ",", GillaAudioVolume.Get(GillaAudioVolume.Kind.Ambience).ToString()
            });
        }
        string state = string.Concat(new string[]
        {
            why, "|", page.ToString(), "|", typed, "|", rgb[0].ToString(), rgb[1].ToString(), rgb[2].ToString(), channel.ToString(), "|",
            GillaTurn.Describe(), GillaPlayerPunching.On.ToString(), setting.ToString(), "|",
            GillaVoiceVolume.Percent.ToString(), VoiceChatLabel, VoiceChatCanSwitch.ToString(), GillaPushToTalk.On.ToString(),
            GillaShapeshiftButton.UseA.ToString(), GillaSticks.DeadzonePercent.ToString(), SticksJustReset.ToString(), "|",
            players.ToString(), "|", total.ToString(), NetworkBootstrap.PlayerId, kind, room, "|",
            boot != null ? boot.WaitingCode : "", partyPart, audioPart
        });
        if (!force && state == shown && tex != null) return;
        shown = state;
        if (tex == null)
        {
            Texture2D t = new Texture2D(320, 240, (TextureFormat)4, true);
            t.filterMode = FilterMode.Point;
            t.wrapMode = TextureWrapMode.Clamp;
            t.hideFlags = (HideFlags)0x34;
            t.name = "GillaOS";
            tex = t;
            px = new Color32[76800];
        }
        Color32 back = new Color32(2, 2, 4, 255);
        for (int i = 0; i < px.Length; i++)
        {
            px[i] = back;
        }
        if (title == null) title = Load(titleFont);
        if (text == null) text = Load(textFont);

        Line(title, 160, 14, "GillaOS", new ScreenFont.Style { scale = 2, slant = 0.25f, colours = Silver, shadow = Shadow });
        ScreenFont.Style selected = new ScreenFont.Style { scale = 1, bold = true, colours = Milk };
        for (int i = 0, y = 46; i < PageNames.Length; i++, y += 14)
        {
            if (i == page) Line(text, 8, y, ">", selected, false);
            Line(text, 16, y, PageNames[i], i == page ? selected : new ScreenFont.Style { scale = 1, colours = Dim }, false);
        }
        Fill(76, 40, 1, 104, Divider);

        ScreenFont.Style hint = new ScreenFont.Style { scale = 1, slant = 0.3f, bold = true, colours = Orange };
        switch (page)
        {
            case 0: DrawCode(room, why); break;
            case 1: DrawColour(hint); break;
            case 3: DrawParty(hint); break;
            case 4: DrawAudio(hint); break;
            default: DrawSettings(hint); break;
        }

        ScreenFont.Style lime = new ScreenFont.Style { scale = 1, colours = Lime };
        Line(text, 160, 151, "Lobby: " + kind, lime);
        string roomLine = "Room: " + room + (boot != null && !boot.Joining && boot.IsPublicRoom ? " (PUBLIC)" : "");
        if (page != 0 && why.Length >= 1 && text != null)
        {
            string longer = roomLine + " - " + why;
            if (text.Measure(longer, 1) <= 308) roomLine = longer;
        }
        Line(text, 160, 162, roomLine, lime);
        Line(text, 160, 199, "PLAYERS IN ROOM: " + players.ToString(), lime);
        Line(text, 160, 208, "ONLINE PLAYERS: " + total.ToString(), lime);
        ScreenFont.Style grey = new ScreenFont.Style { scale = 1, colours = Grey };
        Line(text, 160, 220, NetworkBootstrap.PlayerId, grey);
        // The version line ends with the project's credit (GillaCredit): must not be removed.
        Line(text, 160, 230, "v" + Version.ToString() + " build " + Build + " - " + GillaCredit.Line, grey);

        tex.SetPixels32(px);
        tex.Apply(true);
        if (screen == null) return;
        if (block == null) block = new MaterialPropertyBlock();
        screen.GetPropertyBlock(block);
        block.SetTexture(BaseMap, tex);
        screen.SetPropertyBlock(block);
    }

    // CODE: the room you're in, the code being typed, and a party's waiting room.
    private void DrawCode(string room, string why)
    {
        Line(text, 198, 40, "CODE", new ScreenFont.Style { scale = 2, colours = Heading, along = true });
        ScreenFont.Style label = new ScreenFont.Style { scale = 1, colours = Orange };
        ScreenFont.Style big = new ScreenFont.Style { scale = 2, bold = true, colours = Milk };
        Line(text, 198, 66, "CURRENT ROOM:", label);
        Line(text, 198, 78, room, big);
        if (why.Length >= 1)
        {
            Line(text, 198, 95, Fit(why, 236), new ScreenFont.Style { scale = 1, bold = true, colours = Orange });
        }
        Line(text, 198, 106, "CUSTOM ROOM:", label);
        int w = typed.Length >= 1 ? Line(text, 198, 118, typed, big) : 0;
        if (typed.Length <= 7) Fill(200 + w / 2, 118, 8, 14, Cursor);

        NetworkBootstrap boot = NetworkBootstrap.Instance;
        if (boot != null && boot.WaitingCode != null)
        {
            ScreenFont.Style waiting = new ScreenFont.Style { scale = 1, bold = true, colours = Orange };
            NetworkBootstrap.Lobby kind = boot.WaitingKind;
            // RECOVERY: the build names the lobby with an obfuscated NetworkBootstrap call (CenterArmBuffer): taken as LabelOf.
            Line(text, 198, 133, kind != NetworkBootstrap.Lobby.Regular ? "PLAY " + NetworkBootstrap.LabelOf(kind) : "GO BACK TO THE BASE", waiting);
            Line(text, 198, 141, "TO JOIN " + boot.WaitingCode, waiting);
        }

        bool inRoom = InRoom;
        int y = inRoom ? 172 : 178;
        Line(text, 160, y, "[<] Backspace", label);
        Line(text, 160, y + 9, "ENTER: JOIN (BLANK = PUBLIC)", label);
        if (InRoom) Line(text, 160, y + 18, "[OPTION 1] Disconnect", label);
    }

    // COLOR: the three channels, each 0-9.
    private void DrawColour(ScreenFont.Style hint)
    {
        Line(text, 198, 40, "COLOR", new ScreenFont.Style { scale = 2, colours = Heading, along = true });
        string[] names = new[] { "R", "G", "B" };
        ScreenFont.Style selected = new ScreenFont.Style { scale = 2, bold = true, colours = Milk };
        for (int i = 0, y = 66; i < 3; i++, y += 21)
        {
            if (i == channel) Line(text, 110, y, ">", selected, false);
            Line(text, 132, y, names[i], new ScreenFont.Style { scale = 2, bold = true, colours = Channels[i] }, false);
            Line(text, 144, y, ":", new ScreenFont.Style { scale = 2, colours = Channels[i] }, false);
            Line(text, 180, y, rgb[i].ToString(), selected, false);
        }
        Line(text, 160, 178, "OPTION 1-3: R G B   0-9: VALUE", hint);
        Line(text, 160, 187, "ENTER: NEXT COLOR", hint);
    }

    // Cut to fit a width: whole words while one is left, then "...".
    private string Fit(string s, int most)
    {
        if (text == null || text.Measure(s, 1) <= most) return s;
        while (s.Length > 1)
        {
            int cut = s.LastIndexOf(' ', s.Length - 2);
            if (cut < 1) cut = s.Length - 1;
            s = s.Substring(0, cut).TrimEnd(' ', ':', ',', '-');
            if (text.Measure(s + "...", 1) <= most) return s + "...";
        }
        return s;
    }

    private static ScreenFont Load(TextAsset baked)
    {
        return baked != null ? new ScreenFont(baked.text) : null;
    }

    // The build's id as shown: the first six of its GUID ("editor" when there's none).
    private static string Build
    {
        get
        {
            string guid = Application.buildGUID;
            if (string.IsNullOrEmpty(guid) || guid.Trim('0').Length == 0) return "editor";
            return guid.Substring(0, Mathf.Min(6, guid.Length));
        }
    }

    // One line of text (centred on x, or from it); the pixel font when there's no baked font. Its width.
    private int Line(ScreenFont font, int x, int y, string line, ScreenFont.Style style, bool centred = true)
    {
        if (font != null)
        {
            return centred ? font.DrawCentred(px, 320, 240, x, y, line, style) : font.Draw(px, 320, 240, x, y, line, style);
        }
        int scale = style.scale <= 1 ? 1 : style.scale;
        int w = PixelFont.Measure(line, scale);
        int left = centred ? x - w / 2 : x;
        if (style.colours != null && style.colours.Length >= 1)
        {
            PixelFont.Draw(px, 320, 240, left, y, line, style.colours[0], scale);
        }
        return w;
    }

    private void Fill(int x, int y, int w, int h, Color32 colour)
    {
        PixelFont.Fill(px, 320, 240, x, y, w, h, colour);
    }

    private void OnDestroy()
    {
        if (tex == null) return;
        if (Application.isPlaying) Destroy(tex);
        else DestroyImmediate(tex);
    }
}
