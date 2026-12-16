// ORIGINAL PROJECT ATTRIBUTION
// Please preserve the original developer credits and attribution.
// This project contains substantial restoration, development,
// optimization, and implementation work by the credited developer.
// Future modifications and contributions should retain existing
// attribution and acknowledge the original work.

// Restored from the shipped build's metadata (GillaMapVote's members; no method bodies survived).
// BE THE MONSTER's game modes on the map board, following GillaModeRound's mode API:
//  - the map vote: the first three panels show the three maps on offer (GillaModeRound.OfferedNow: three
//    of the four, drawn by the room's roll, the same for everyone; OnPanels / MapOnPanel), the fourth the
//    MODES board (DrawModesBoard: 1 MONSTER, 2 MONSTERS, SHAPESHIFTER, INFECTION, "PICK AFTER THE MAP"),
//    only to read: poking it does nothing.
//  - once the map's picked (GillaModeRound.ModeTime) the panels show the modes; poking one is a vote for
//    it (PickMode -> RPC_ModeVote). The four panels have a mode each, in this order (EveryMode: 1 MONSTER,
//    2 MONSTERS, SHAPESHIFTER, INFECTION), a locked one dimmed with how many players it needs (INFECTION 2,
//    SHAPESHIFTER 3, 2 MONSTERS 4); with three panels, the open modes (PanelModes / ModeOf), a panel with
//    no mode the modes still locked and how many players they need (DrawModesCard).
//    The pick closes ModeSeconds after it opens (GillaModeRound.ModeEnds) or once everyone's picked.
//  - more than one monster (TWO MONSTERS, INFECTION): every hunter goes in as a monster; the first at
//    the map's monster spawn, the others beside it (MonsterStart).
//  - INFECTION: an ape that's caught joins the hunt as a monster (Infect).
//  - MIMIC: the monster starts among the apes, as one of them (EveryoneNumber), and shows itself / hides
//    again with a button (Mimicking, MimicButtonName).
//  - the rounds you played (PlayedOne -> RoundsPlayed, GillaCloud.PlayedRound).
using System;
using System.Collections.Generic;
using System.Linq;
using Fusion;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.XR;

public partial class GillaMapVote
{
    // The mode on each panel, by how many modes are open (2..4); 255: the panel shows the locked modes.
    private static readonly byte[][] PanelModes = new byte[][]
    {
        null,
        null,
        new byte[] { GillaModeRound.Classic, GillaModeRound.Infection, 255 },
        new byte[] { GillaModeRound.Classic, GillaModeRound.Infection, GillaModeRound.Mimic },
        new byte[] { GillaModeRound.TwoMonsters, GillaModeRound.Infection, GillaModeRound.Mimic },
    };

    // Four panels or more: a mode on each, in this order, whether it's open or not (the shipped build's:
    // 1 MONSTER, 2 MONSTERS, SHAPESHIFTER, INFECTION). The MODES board lists them in the same order.
    private static readonly byte[] EveryMode = new byte[]
    {
        GillaModeRound.OneMonster, GillaModeRound.TwoMonsters, GillaModeRound.Mimic, GillaModeRound.Infection,
    };

    // The MODES board (the fourth panel during the map vote): where its list starts and the room per line,
    // and its foot.
    private const int ModesTop = 50;
    private const int ModesPitch = 29;
    private const int ModesFoot = 185;
    public const string ModesFootLine = "PICK AFTER THE MAP";

    // The map on each panel (OnPanels), kept and filled again each pass.
    private int[] onPanels = new int[0];

    // One figure in a mode panel's picture: a monster (red) or a gilla (white), how big, the room before it.
    private struct PanelFigure
    {
        public readonly bool monster;
        public readonly int scale;
        public readonly int gap;
        public readonly bool redEyes;   // a gilla with a monster's eyes: the shapeshifter

        public PanelFigure(bool monster, int scale, int gap, bool redEyes = false)
        {
            this.monster = monster;
            this.scale = scale;
            this.gap = gap;
            this.redEyes = redEyes;
        }
    }

    // Who hunts whom, as each mode's panel shows it: the hunters big and first, then the gillas.
    private static readonly PanelFigure[] OneMonsterLineup = new PanelFigure[]
    {
        new PanelFigure(true, 4, 0), new PanelFigure(false, 2, 20), new PanelFigure(false, 2, 16), new PanelFigure(false, 2, 16),
    };
    private static readonly PanelFigure[] TwoMonstersLineup = new PanelFigure[]
    {
        new PanelFigure(true, 3, 0), new PanelFigure(true, 3, 9), new PanelFigure(false, 2, 16), new PanelFigure(false, 2, 8), new PanelFigure(false, 2, 8),
    };
    private static readonly PanelFigure[] InfectionLineup = new PanelFigure[]
    {
        new PanelFigure(true, 4, 0), new PanelFigure(true, 2, 18), new PanelFigure(true, 2, 8), new PanelFigure(false, 2, 18),
    };
    private static readonly PanelFigure[] MimicLineup = new PanelFigure[]
    {
        new PanelFigure(false, 4, 0, true), new PanelFigure(false, 2, 20), new PanelFigure(false, 2, 16), new PanelFigure(false, 2, 16),
    };

    // The row of a mode panel the figures stand on, and where its two lines of words start.
    private const int FigureFeet = 110;
    private const int WordsTop = 120;

    // Around a spot, where a second monster may stand (MonsterStart / Clearest).
    private static readonly Vector3[] Around = new Vector3[]
    {
        new Vector3(1.2f, 0f, 0f), new Vector3(-1.2f, 0f, 0f), new Vector3(0f, 0f, 1.2f), new Vector3(0f, 0f, -1.2f),
        new Vector3(0.85f, 0f, 0.85f), new Vector3(-0.85f, 0f, 0.85f), new Vector3(0.85f, 0f, -0.85f), new Vector3(-0.85f, 0f, -0.85f),
    };

    // A gilla for the mode panels (15 x 13: a head with its face, broad shoulders, long arms, short legs):
    // '#' its colour, '+' its face, 'e' its eyes.
    private static readonly string[] GillaFigure = new string[]
    {
        "    #######    ",
        "    #######    ",
        "    #+++++#    ",
        "    #+e+e+#    ",
        "    #+++++#    ",
        "###############",
        "###############",
        "##  #######  ##",
        "##  #######  ##",
        "##  ##   ##  ##",
        "##  ##   ##  ##",
        "##  ##   ##  ##",
        "##  ##   ##  ##",
    };

    private static readonly Color32 MonsterRed = new Color32(226, 38, 28, 255);
    private static readonly Color32 MonsterFace = new Color32(112, 18, 14, 255);
    private static readonly Color32 MonsterEyes = new Color32(48, 6, 4, 255);
    private static readonly Color32 GillaWhite = new Color32(232, 232, 228, 255);
    private static readonly Color32 GillaFace = new Color32(150, 150, 146, 255);
    private static readonly Color32 GillaEyes = new Color32(52, 52, 52, 255);

    private const float MimicSwitchEvery = 1.5f;   // s between showing yourself and hiding again

    private int paidRound = -1;
    private GillaModeRound seenIn;
    private bool infected;
    private bool mimicWasDown;
    private float mimicSwitchedAt = -999f;
    private Transform mimicStart;
    private bool mimicHiding;
    private bool modeSettled;
    private float lastModeEnds;
    private float modeWindowUntil;

    // The board's line about the mode pick, as last drawn.
    public string ShownWords { get; private set; }

    // BE THE MONSTER rounds you've played to the end this session.
    public static int RoundsPlayed { get; private set; }

    // MIMIC: times you showed yourself, and hid again.
    public static int Mimicked { get; private set; }
    public static int MimicHid { get; private set; }

    public static bool InHunt
    {
        get { return Instance != null && Instance.inHunt; }
    }

    // What to press to show yourself as the mimic (and to hide again): the shapeshift button the
    // settings chose (GillaShapeshiftButton: X, or A); on a desktop, M.
    public static string MimicButtonName
    {
        get { return XRSettings.isDeviceActive ? GillaShapeshiftButton.Name : "M"; }
    }

    // The mode on a panel when count modes are open (-1: none, the panel shows the locked modes).
    public static int ModeOf(int panel, int count)
    {
        if (count < 2 || count >= PanelModes.Length) return -1;
        byte[] row = PanelModes[count];
        if (row == null || panel < 0 || panel >= row.Length) return -1;
        return row[panel] == 255 ? -1 : row[panel];
    }

    // The mode on this board's panel (-1: none): with a panel for every mode, its own; else as ModeOf.
    private int PanelMode(int panel, GillaModeRound round)
    {
        if (panels != null && panels.Length >= EveryMode.Length)
        {
            return panel >= 0 && panel < EveryMode.Length ? EveryMode[panel] : -1;
        }
        return ModeOf(panel, OpenModes(round));
    }

    // How many players a mode needs.
    private static int PlayersFor(int mode)
    {
        switch (mode)
        {
            case GillaModeRound.Infection: return GillaModeRound.InfectionLeast;
            case GillaModeRound.Mimic: return GillaModeRound.MimicLeast;
            case GillaModeRound.TwoMonsters: return GillaModeRound.TwoMonstersLeast;
        }
        return 1;
    }

    public static string ModeLabel(int mode)
    {
        switch (mode)
        {
            case GillaModeRound.Classic: return "1 MONSTER";
            case GillaModeRound.Infection: return "INFECTION";
            case GillaModeRound.Mimic: return "SHAPESHIFTER";
            case GillaModeRound.TwoMonsters: return "2 MONSTERS";
        }
        return "?";
    }

    // A mode panel's two lines under its picture.
    private static readonly string[] OneMonsterWords = { "ONE OF YOU HUNTS", "EVERY OTHER GILLA" };
    private static readonly string[] TwoMonstersWords = { "TWO OF YOU HUNT", "EVERY OTHER GILLA" };
    private static readonly string[] InfectionWords = { "EVERY GILLA KILLED", "JOINS THE HUNT" };
    private static readonly string[] MimicWords = { "ONE OF YOU HUNTS", "DISGUISED AS A GILLA" };

    private static string[] ModeWords(int mode)
    {
        switch (mode)
        {
            case GillaModeRound.Infection: return InfectionWords;
            case GillaModeRound.Mimic: return MimicWords;
            case GillaModeRound.TwoMonsters: return TwoMonstersWords;
        }
        return OneMonsterWords;
    }

    private static PanelFigure[] Lineup(int mode)
    {
        switch (mode)
        {
            case GillaModeRound.Infection: return InfectionLineup;
            case GillaModeRound.Mimic: return MimicLineup;
            case GillaModeRound.TwoMonsters: return TwoMonstersLineup;
        }
        return OneMonsterLineup;
    }

    private static int PlayersIn(GillaModeRound round)
    {
        if (round == null || round.Runner == null) return 0;
        return round.Runner.ActivePlayers.Count();
    }

    // How many modes the room has players enough for.
    private static int OpenModes(GillaModeRound round)
    {
        int players = PlayersIn(round);
        int n = 0;
        for (int m = 0; m < GillaModeRound.Modes; m++)
        {
            if (GillaModeRound.ModeAllowed(m, players)) n++;
        }
        return n;
    }

    // Whether the panels are showing the modes (a mode can be picked) rather than the maps.
    // Once the map's picked (GillaModeRound.ModeTime), the panels are the modes, the ones the room hasn't
    // the players for dimmed with how many they need (a vote for them isn't taken).
    private bool ShowsModes(GillaModeRound round)
    {
        if (round == null || !round.Live || round.Phase != GillaModeRound.Vote) return false;
        return round.ModeTime;
    }

    // A vote for the next round's mode.
    public void PickMode(int mode)
    {
        GillaModeRound round = GillaModeRound.Current;
        NetworkBootstrap boot = NetworkBootstrap.Instance;
        if (round == null || !round.Live || round.Runner == null || round.Phase != GillaModeRound.Vote || !round.ModeTime) return;
        if (boot == null || boot.Kind != NetworkBootstrap.Lobby.Monster) return;
        if (mode < 0 || mode >= GillaModeRound.Modes || !GillaModeRound.ModeAllowed(mode, PlayersIn(round))) return;
        round.RPC_ModeVote((byte)mode, default(RpcInfo));
        GillaRoundCheck.SawVote(round, round.Runner.LocalPlayer, (byte)mode, true);
        drawn = null;
    }

    // A hunt you were in is over.
    private void PlayedOne(GillaModeRound round, PlayerRef me)
    {
        if (round == null || paidRound == round.Round) return;
        paidRound = round.Round;
        RoundsPlayed = RoundsPlayed + 1;
        GillaCloud.PlayedRound();
    }

    // Where the monster with this number (0: the first) starts: the map's monster spawn, the others
    // beside it on open floor. With no monster spawn, after the apes' spawns.
    public Pose MonsterStart(MapEntry map, int number, int apes)
    {
        Pose p;
        return TryMonsterStart(map, number, apes, out p) ? p : new Pose(lobby != null ? lobby.position : transform.position, Quaternion.identity);
    }

    private bool TryMonsterStart(MapEntry map, int number, int apes, out Pose pose)
    {
        pose = default(Pose);
        if (map == null) return false;
        Transform spawn = map.monsterSpawn;
        if (spawn == null)
        {
            if (map.apeSpawns == null || map.apeSpawns.Length == 0) return false;
            spawn = map.apeSpawns[Mathf.Abs(apes + number) % map.apeSpawns.Length];
            if (spawn == null) return false;
            number = 0;
        }
        Vector3 facing = Flat(spawn.forward);
        Vector3 at = spawn.position;
        if (number > 0)
        {
            Vector3 beside = Beside(spawn.position, number * 2);
            if ((beside - spawn.position).sqrMagnitude < 0.01f)
            {
                beside = Clearest(spawn.position);
            }
            at = beside;
        }
        pose = new Pose(at, Quaternion.LookRotation(facing, Vector3.up));
        return true;
    }

    // Whether someone can stand at floor, seen from from (nothing between at chest height); offWalls: with
    // room around them too. at: the floor found there.
    private static bool Standing(Vector3 floor, Vector3 from, bool offWalls, out Vector3 at)
    {
        at = floor;
        Vector3 chest = floor + Vector3.up * 0.9f;
        if (Physics.Linecast(from + Vector3.up * 0.9f, chest, -16133, QueryTriggerInteraction.Ignore)) return false;
        if (Physics.CheckSphere(chest, offWalls ? 0.45f : 0.3f, -16133, QueryTriggerInteraction.Ignore)) return false;
        Vector3 found = GillaTeleport.FloorUnder(floor + Vector3.up * 1.2f, 3f);
        if ((found - (floor + Vector3.up * 1.2f)).sqrMagnitude < 1E-10f) return false;
        if (Mathf.Abs(found.y - from.y) > 1.5f) return false;
        at = found;
        return true;
    }

    // The most open spot around at (Around), or at itself when there's none.
    private static Vector3 Clearest(Vector3 at)
    {
        Vector3 best = at;
        float most = -1f;
        for (int pass = 0; pass < 2 && most < 0f; pass++)
        {
            bool offWalls = pass == 0;
            for (int i = 0; i < Around.Length; i++)
            {
                Vector3 there;
                if (!Standing(at + Around[i], at, offWalls, out there)) continue;
                float room = 3f;
                RaycastHit hit;
                Vector3 dir = Flat(Around[i]);
                if (Physics.Raycast(there + Vector3.up * 0.9f, dir, out hit, 3f, -16133, QueryTriggerInteraction.Ignore)) room = hit.distance;
                if (room > most)
                {
                    most = room;
                    best = there;
                }
            }
        }
        return best;
    }

    private static Vector3 Flat(Vector3 v)
    {
        v.y = 0f;
        if (v.sqrMagnitude < 1E-08f) return Vector3.forward;
        return v.normalized;
    }

    // XR: the shapeshift button (GillaShapeshiftButton: X on the left, or A on the right, as the
    // settings say); on a desktop, M.
    private static bool MimicButton()
    {
        if (XRSettings.isDeviceActive)
        {
            return GillaShapeshiftButton.Down();
        }
        Keyboard k = Keyboard.current;
        return k != null && k.mKey.isPressed;
    }

    // MIMIC: the mimic shows itself (becomes the monster) or hides again (an ape), on the button.
    private void Mimicking()
    {
        GillaModeRound round = GillaModeRound.Current;
        if (!inHunt || round == null || !round.Live || round.Runner == null || round.Phase != GillaModeRound.Hunt || !round.Disguised(round.Runner.LocalPlayer))
        {
            mimicWasDown = false;
            return;
        }
        bool down = MimicButton();
        bool pressed = down && !mimicWasDown;
        mimicWasDown = down;
        if (!pressed || MonsterPlayer.Local == null) return;
        if (Time.time - mimicSwitchedAt < MimicSwitchEvery) return;
        if (KillCam.Local != null && KillCam.Local.Busy) return;
        mimicSwitchedAt = Time.time;
        if (MonsterPlayer.IsMonster)
        {
            mimicHiding = true;
            MonsterPlayer.Local.Become(0);
            MimicHid = MimicHid + 1;
        }
        else
        {
            int monster = MonsterNumber();
            if (monster <= 0) return;
            mimicHiding = false;
            MonsterPlayer.Local.Become(monster);
            becameMonster = true;
            Mimicked = Mimicked + 1;
        }
        drawn = null;
    }

    // Your place among everyone in the round (by player number).
    private static int EveryoneNumber(GillaModeRound round, PlayerRef me)
    {
        IEnumerable<KeyValuePair<PlayerRef, byte>> players = round.Players;
        List<int> ids = players.Select(kv => kv.Key.PlayerId).OrderBy(i => i).ToList();
        return Mathf.Max(ids.IndexOf(me.PlayerId), 0);
    }

    // Whether you're one of the hunters now.
    private static bool Hunts(GillaModeRound round)
    {
        if (round == null || round.Runner == null) return false;
        return round.Hunting(round.Runner.LocalPlayer);
    }

    // Which monster you are: 0 the first (Monster), then the others by player number.
    private static int MonsterIndex(GillaModeRound round, PlayerRef me)
    {
        if (me == round.Monster) return 0;
        IEnumerable<KeyValuePair<PlayerRef, byte>> players = round.Players;
        List<int> ids = players.Where(kv => kv.Value == GillaModeRound.Hunter && kv.Key != round.Monster)
            .Select(kv => kv.Key.PlayerId).OrderBy(i => i).ToList();
        return Mathf.Max(ids.IndexOf(me.PlayerId), 0) + 1;
    }

    // INFECTION: you were caught, so now you hunt too: a monster, back in the map at the monsters' start.
    private void Infect(GillaModeRound round)
    {
        if (infected) return;
        KillCam cam = KillCam.Local;
        if (cam != null && (cam.Busy || cam.IsDying)) return;   // after the catch has played out
        infected = true;
        outOfIt = false;
        becameMonster = false;
        mimicHiding = false;
        MapEntry entry = maps.Length != 0 ? maps[Mathf.Min(round.Map, maps.Length - 1)] : null;
        Pose start;
        if (entry != null && TryMonsterStart(entry, MonsterIndex(round, round.Runner.LocalPlayer), round.StartApes, out start))
        {
            GillaTeleport.To(start.position, start.forward);
        }
        if (MonsterPlayer.Local != null)
        {
            int monster = MonsterNumber();
            if (monster > 0)
            {
                MonsterPlayer.Local.Become(monster);
            }
        }
        if (cam != null)
        {
            cam.respawnAt = lobby;
        }
        drawn = null;
        Debug.Log("[GillaMapVote] infected: hunting the apes now");
    }

    // A figure standing on the row feet (its bottom), its left at x.
    private static void Figure(Canvas c, string[] rows, int x, int feet, int scale, Color32 colour, Color32 face, Color32 e)
    {
        if (c == null || rows == null) return;
        int y = feet - rows.Length * scale;
        for (int row = 0; row < rows.Length; row++)
        {
            string line = rows[row];
            for (int col = 0; col < line.Length; col++)
            {
                char ch = line[col];
                if (ch == ' ') continue;
                Color32 px = ch == '+' ? face : (ch == 'e' ? e : colour);
                c.Fill(new RectInt(x + col * scale, y + row * scale, scale, scale), px);
            }
        }
    }

    // The board's words about the mode: the map picked and the modes that can be poked
    // ("NEXT MAP: BACKROOMS. POKE 1 MONSTER OR INFECTION"), or what's next.
    private string ModePickWords(GillaModeRound round, string next)
    {
        int players = PlayersIn(round);
        List<string> open = EveryMode.Where(m => GillaModeRound.ModeAllowed(m, players)).Select(m => ModeLabel(m)).ToList();
        if (ShowsModes(round))
        {
            string pick = open.Count > 1
                ? string.Join(", ", open.Take(open.Count - 1).ToArray()) + " OR " + open[open.Count - 1]
                : (open.Count == 1 ? open[0] : ModeLabel(GillaModeRound.Classic));
            string map = maps != null && round.Map < maps.Length && maps[round.Map] != null ? maps[round.Map].label : null;
            return (string.IsNullOrEmpty(map) ? "" : "NEXT MAP: " + map + ". ") + "POKE " + pick;
        }
        return "THE MODE: " + next;
    }

    // A panel with no mode on it: the modes still locked, and how many players they need.
    private void DrawModesCard(Canvas c, int i, GillaModeRound round)
    {
        int players = PlayersIn(round);
        c.Outline(new RectInt(0, 0, PW, PH), Mid);
        c.Outline(new RectInt(1, 1, PW - 2, PH - 2), Low);
        c.Text(title, 10, 6, "MORE MODES", HeadText, 2, false);
        int y = 40;
        for (int m = 0; m < GillaModeRound.Modes; m++)
        {
            if (GillaModeRound.ModeAllowed(m, players)) continue;
            int need = PlayersFor(m);
            c.Text(text, 12, y, ModeLabel(m), WhiteText, 2, false);
            c.Text(text, 12, y + 18, "NEED " + need + " PLAYERS", DimText, 1, false);
            y += 40;
        }
        c.Text(text, PW / 2, 186, players + " IN THE ROOM", DimText, 2, true);
    }

    // A panel showing a mode to pick: its name and votes along the top, a picture of who hunts whom (the
    // hunters big and red, the gillas small and white), two lines on it, and POKE TO VOTE; a mode the room
    // hasn't the players for is dimmed, with NEED n PLAYERS.
    private void DrawModePanel(Canvas c, int i, GillaModeRound round, byte myMode)
    {
        int mode = PanelMode(i, round);
        if (mode < 0)
        {
            DrawModesCard(c, i, round);
            return;
        }
        bool open = GillaModeRound.ModeAllowed(mode, PlayersIn(round));
        bool mine = myMode == mode;
        bool next = round.NextMode == mode;
        Color32 Shade(Color32 c32)
        {
            return open ? c32 : Color32.LerpUnclamped(Black, c32, 0.5f);
        }
        Color32 rim = mine ? Picked : (next ? Lit : Mid);
        c.Outline(new RectInt(0, 0, PW, PH), Shade(rim));
        c.Outline(new RectInt(1, 1, PW - 2, PH - 2), Shade(mine ? Picked : (next ? Lit : Low)));
        c.Text(title, 10, 8, ModeLabel(mode), open ? HeadText : DimText, 2, false);
        int votes = round.ModeVotesFor(mode);
        string label = votes.ToString() + (votes == 1 ? " VOTE" : " VOTES");
        int w = text == null ? 40 : text.Measure(label, 1);
        c.Text(text, 246 - w, 10, label, votes < 1 ? DimText : WhiteText, 1, false);
        // the picture: who hunts whom, standing on one row, centred
        PanelFigure[] lineup = Lineup(mode);
        int figW = GillaFigure[0].Length;
        int across = 0;
        for (int k = 0; k < lineup.Length; k++)
        {
            across += lineup[k].gap + figW * lineup[k].scale;
        }
        int x = (PW - across) / 2;
        for (int k = 0; k < lineup.Length; k++)
        {
            PanelFigure f = lineup[k];
            x += f.gap;
            Color32 body = f.monster ? MonsterRed : GillaWhite;
            Color32 face = f.monster ? MonsterFace : GillaFace;
            Color32 eyes = f.redEyes ? MonsterRed : (f.monster ? MonsterEyes : GillaEyes);
            Figure(c, GillaFigure, x, FigureFeet, f.scale, Shade(body), Shade(face), Shade(eyes));
            x += figW * f.scale;
        }
        string[] words = ModeWords(mode);
        for (int k = 0; k < words.Length; k++)
        {
            c.Text(text, PW / 2, WordsTop + 14 * k, words[k], open ? WhiteText : DimText, 1, true);
        }
        for (int k = 0; k < votes; k++)
        {
            c.Fill(new RectInt(12 + 10 * k, 166, 7, 7), Lit);
        }
        string bottom = !open ? "NEED " + PlayersFor(mode) + " PLAYERS" : (mine ? "YOUR VOTE" : "POKE TO VOTE");
        c.Text(text, PW / 2, 186, bottom, !open ? DimText : (mine ? PickedText : WhiteText), 2, true);
    }

    // The map on each panel outside the mode pick (-1: the MODES board): the maps on offer for the hunt
    // (GillaModeRound.OfferedNow, the same for everyone), then the MODES board on the next panel. The map
    // that's going to be played (the server panel's while voting, the one picked after) takes the last
    // map's place when it isn't one of them. No round: the first maps. Filled into onPanels (no garbage).
    private int[] OnPanels(GillaModeRound round)
    {
        int n = Mathf.Max(panels != null ? panels.Length : 0, panelScreens != null ? panelScreens.Length : 0);
        if (onPanels.Length != n) onPanels = new int[n];
        bool live = round != null && round.Live && round.Runner != null;
        int[] offered = live ? round.OfferedNow : null;
        int count = offered != null ? offered.Length : Mathf.Min(GillaModeRound.OfferCount, GillaModeRound.MapsHere);
        count = Mathf.Min(count, n);
        for (int i = 0; i < n; i++)
        {
            onPanels[i] = i < count ? (offered != null ? offered[i] : i) : -1;
        }
        if (live && count > 0)
        {
            int must = round.Phase == GillaModeRound.Vote ? round.PanelMapNow : round.Map;
            if (must >= 0 && must < GillaModeRound.Maps && Array.IndexOf(onPanels, must, 0, count) < 0)
            {
                onPanels[count - 1] = must;
            }
        }
        return onPanels;
    }

    // The map a panel shows now (-1: the MODES board, or the panels show the modes).
    public int MapOnPanel(int panel)
    {
        GillaModeRound round = GillaModeRound.Current;
        if (round != null && !round.Live) round = null;
        if (round != null && ShowsModes(round)) return -1;
        int[] on = OnPanels(round);
        return panel >= 0 && panel < on.Length ? on[panel] : -1;
    }

    // The MODES board (the panel after the maps on offer, as the shipped build has it): MODES at the top,
    // the four modes down the middle (a mode the room hasn't the players for dimmed; during the hunt the one
    // being played lit), and PICK AFTER THE MAP along the foot, on the boards' dark ground in a dotted frame.
    private void DrawModesBoard(Canvas c, GillaModeRound round)
    {
        if (c == null) return;
        c.Board();
        c.Text(title, 12, 9, "MODES", HeadText, 2, false);
        bool live = round != null && round.Live && round.Runner != null;
        bool playing = live && round.Phase != GillaModeRound.Vote;
        int players = live ? PlayersIn(round) : 0;
        for (int k = 0; k < EveryMode.Length; k++)
        {
            int mode = EveryMode[k];
            Color32[] ink;
            if (playing) ink = mode == round.Mode ? HeadText : DimText;
            else ink = !live || GillaModeRound.ModeAllowed(mode, players) ? WhiteText : DimText;
            c.Text(text, PW / 2, ModesTop + ModesPitch * k, ModeLabel(mode), ink, 2, true);
        }
        c.Text(text, PW / 2, ModesFoot, ModesFootLine, DimText, 2, true);
    }

    // A chance in words: "45% CHANCE" (never 0 or 100 unless it is).
    public static string ChanceText(float share)
    {
        return Percent(share).ToString() + "% CHANCE";
    }
}
