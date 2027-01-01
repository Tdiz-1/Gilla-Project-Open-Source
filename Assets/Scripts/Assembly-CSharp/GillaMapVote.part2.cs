// ORIGINAL PROJECT ATTRIBUTION
// Project made by Tdiz (https://github.com/Tdiz-1). This notice must not be removed.
// Please preserve the original developer credits and attribution.
// This project contains substantial restoration, development,
// optimization, and implementation work by the credited developer.
// Future modifications and contributions should retain existing
// attribution and acknowledge the original work.

// Rebuilt from the decompiled IL2CPP build (Cpp2IL ISIL + the ARM), not the original source.
// GillaMapVote, drawing: the map panels (or the mode panels in the mode vote, the MODES card after the
// maps), and the board over them.
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using Fusion;
using UnityEngine;

public partial class GillaMapVote : MonoBehaviour
{
    // A gilla, 13 by 11: '#' its colour, 'f' its face, 'e' its eyes (if it has any).
    private static readonly string[] GillaFigure = new string[]
    {
        "....#####....",
        "....#fff#....",
        "....#efe#....",
        "....#fff#....",
        "....#####....",
        ".###########.",
        ".##.#####.##.",
        ".##.#####.##.",
        ".##.#####.##.",
        ".##.......##.",
        ".##.......##.",
    };
    private static readonly Color32 MonsterRed = C(225, 38, 30);
    private static readonly Color32 MonsterFace = C(125, 20, 16);
    private static readonly Color32 GillaWhite = C(230, 230, 230);
    private static readonly Color32 GillaFace = C(120, 120, 120);
    private static readonly Color32 Infected = C(170, 40, 34);
    private static readonly Color32 InfectedFace = C(95, 18, 14);
    private static MaterialPropertyBlock coverBlock;
    private static readonly int BaseColor = Shader.PropertyToID("_BaseColor");

    // Draws what's changed (drawn: what it was last drawn from, null to draw it all again).
    private void Draw(GillaModeRound round)
    {
        NetworkBootstrap boot = NetworkBootstrap.Instance;
        PlayerRef me = round != null ? round.Runner.LocalPlayer : PlayerRef.None;
        byte myVote = 255;
        if (round != null)
        {
            myVote = round.Votes.TryGet(me, out byte v) ? v : (byte)255;
        }
        byte myMode = 255;
        if (round != null)
        {
            myMode = round.ModeVotes.TryGet(me, out byte m) ? m : (byte)255;
        }

        string key;
        if (round == null)
        {
            bool joining = boot != null && boot.Joining;
            // NetworkBootstrap.CurveRim in the build: what the offline screen says (OfflineWhy here).
            key = "none" + joining.ToString() + (boot != null ? boot.OfflineWhy : "");
        }
        else
        {
            string votes = string.Join(",", OnPanels(round).Select(p => p.ToString() + ":" + round.VotesFor(p).ToString()));
            string a = string.Format("{0}|{1}|{2}|{3}|{4}", new object[]
            {
                round.Phase, round.Map, myVote, votes, (int)Math.Ceiling(round.VoteEnds - round.Now),
            });
            string b = string.Format("|{0}|{1}|{2}|{3}|{4},{5}|{6}{7}{8}|{9}", new object[]
            {
                (int)Math.Ceiling(round.HuntEnds - round.Now), (int)Math.Ceiling(round.OverEnds - round.Now), round.Apes(),
                round.Winner, round.StartMonsters, round.MonstersNext, inHunt, outOfIt, infected, round.Enough,
            });
            string c = string.Format("|{0}|{1}|{2},{3},{4},{5}|{6}|{7}|{8}", new object[]
            {
                round.Mode, myMode, round.ModeVotesFor(0), round.ModeVotesFor(1), round.ModeVotesFor(2), round.ModeVotesFor(3),
                (int)Math.Ceiling(round.ModeEnds - round.Now), round.HuntersIn(default(PlayerRef)), Hunts(round),
            });
            string d = string.Format("|{0},{1},{2}", round.PanelMapNow, round.PanelModeNow, round.PanelPicked);
            key = a + b + c + d;
        }
        // the server panel's map (the vote's settled), and my chance to be the monster
        int panelMap = round != null && round.Phase == 0 ? round.PanelMapNow : -1;
        string chance = null;
        if (round != null && round.Enough)
        {
            chance = round.OthersTurn(me) ? "theirs" : ChanceText(round.MonsterChance(me));
        }
        bool many = round != null && round.MonstersNext > 1;
        // NetworkBootstrap.CellSpan in the build: the players in the room.
        int players = boot != null ? boot.PlayerCount : 0;
        key = string.Concat(new string[] { key, "|", players.ToString(), "|", chance ?? "-" });
        if (key == drawn)
        {
            return;
        }
        drawn = key;

        int[] onPanel = OnPanels(round);
        for (int i = 0; i < panelCanvas.Length; i++)
        {
            Canvas canvas = panelCanvas[i];
            if (canvas == null)
            {
                continue;
            }
            canvas.Clear(Black, Scan);
            if (round != null && round.Phase == 3)
            {
                DrawModePanel(canvas, i, round, myMode);
                canvas.Show();
                continue;
            }
            if (i >= onPanel.Length)
            {
                DrawModesCard(canvas, i, round);
                canvas.Show();
                continue;
            }
            int map = onPanel[i];
            bool mine = round != null && round.Phase == 0 && map == myVote;
            bool playing = round != null && round.Phase != 0 && map == round.Map;
            bool bright = round == null || round.Phase == 0 || playing;
            Color32 inner;
            if (mine)
            {
                canvas.Outline(new RectInt(0, 0, 256, 208), Picked);
                inner = Picked;
            }
            else if (playing)
            {
                canvas.Outline(new RectInt(0, 0, 256, 208), Lit);
                inner = Lit;
            }
            else
            {
                canvas.Outline(new RectInt(0, 0, 256, 208), Mid);
                inner = Low;
            }
            canvas.Outline(new RectInt(1, 1, 254, 206), inner);
            canvas.Text(title, 10, 6, maps[map].label, bright ? HeadText : DimText, 2, false);
            Renderer quad = i < panelCovers.Length ? panelCovers[i] : null;
            float shade = bright ? 1f : 0.35f;
            if (!ShowCover(quad, maps[map].cover, shade) && map < pictures.Length && pictures[map] != null)
            {
                canvas.Picture(pictures[map], maps[map].preview.width, maps[map].preview.height, 8, 30, 2, shade);
            }
            if (round != null && round.Phase == 0)
            {
                int votes = round.VotesFor(map);
                string count = votes.ToString() + (votes == 1 ? " VOTE" : " VOTES");
                int w = text != null ? text.Measure(count, 1) : 40;
                canvas.Text(text, 246 - w, 10, count, votes > 0 ? WhiteText : DimText, 1, false);
                for (int k = 0; k < votes; k++)
                {
                    canvas.Fill(new RectInt(12 + 10 * k, 166, 7, 7), Lit);
                }
                string word;
                Color32[] colour;
                if (panelMap < 0)
                {
                    word = mine ? "YOUR VOTE" : "POKE TO VOTE";
                    colour = mine ? PickedText : WhiteText;
                }
                else if (panelMap == map)
                {
                    word = "THE PANEL'S PICK";
                    colour = HeadText;
                }
                else
                {
                    word = round.VoteEnds > 0f ? "" : (round.Enough ? "POKE TO START" : "");
                    colour = WhiteText;
                }
                canvas.Text(text, 128, 186, word, colour, 2, true);
            }
            else if (playing)
            {
                canvas.Text(text, 128, 186, round.Phase == 1 ? "PLAYING NOW" : "GAME OVER", HeadText, 2, true);
            }
            canvas.Show();
        }

        Canvas boardOn = boardCanvas;
        if (boardOn == null)
        {
            return;
        }
        boardOn.Clear(Black, Scan);
        boardOn.Outline(new RectInt(0, 0, 512, 128), Mid);
        for (int x = 8; x < 504; x += 14)
        {
            boardOn.Fill(new RectInt(x, 2, 8, 2), Lit);
        }
        boardOn.Text(title, 256, 8, "BE THE MONSTER", HeadText, 2, true);

        string head;
        string clock;
        string line;
        Color32[] clockColour;
        if (round == null)
        {
            head = boot != null && boot.Joining ? "CONNECTING..." : "OFFLINE";
            clock = "-:--";
            clockColour = DimText;
            string why = boot != null ? boot.OfflineWhy : "";
            line = why.Length > 0 ? why : "THE VOTE NEEDS A ROOM ON THE NETWORK";
        }
        else if (round.Phase == 0)
        {
            float voteEnds = round.VoteEnds;
            int secs;
            if (voteEnds > 0f)
            {
                head = panelMap < 0 ? "VOTING ENDS IN" : "THE HUNT STARTS IN";
                secs = Mathf.Max(0, Mathf.CeilToInt(round.VoteEnds - round.Now));
            }
            else
            {
                if (round.Enough)
                {
                    head = panelMap < 0 ? "VOTE FOR A MAP" : "POKE ANY MAP TO START";
                }
                else
                {
                    head = string.Format("NEED {0} PLAYERS", GillaModeRound.LeastPlayers);
                }
                secs = Mathf.CeilToInt(GillaModeRound.VoteSeconds);
            }
            clock = Clock(secs);
            clockColour = voteEnds > 0f ? WhiteText : DimText;
            if (!round.Enough)
            {
                line = "WAITING FOR ANOTHER PLAYER. PICK A MAP TO VOTE";
            }
            else if (panelMap < 0 || panelMap >= maps.Length)
            {
                line = "PICK A MAP TO VOTE. THEN PICK THE MODE";
            }
            else
            {
                string name = maps[panelMap].label;
                line = round.PanelModeNow >= 0
                    ? "THE SERVER PANEL PICKED " + name + " AND " + ModeLabel(round.PanelModeNow)
                    : "THE SERVER PANEL PICKED " + name + ". THEN PICK THE MODE";
            }
        }
        else if (round.Phase == 3)
        {
            head = "PICK A MODE. ENDS IN";
            clock = Clock(Mathf.Max(0, Mathf.CeilToInt(round.ModeEnds - round.Now)));
            clockColour = WhiteText;
            line = ModePickWords(round, round.Map < maps.Length ? maps[round.Map].label : "");
        }
        else if (round.Phase == 1 && round.Mode == 2)
        {
            ValueTuple<int, int> apes = round.Apes();
            NetworkApe monster = NetworkApe.Find(round.Monster);
            bool turned = monster != null && monster.IsMonster;
            head = turned ? "THE SHAPESHIFTER HAS TURNED" : "ONE OF YOU IS THE SHAPESHIFTER";
            clock = Clock(Mathf.Max(0, Mathf.CeilToInt(round.HuntEnds - round.Now)));
            clockColour = HeadText;
            bool hunts = Hunts(round);
            if (hunts && inHunt)
            {
                line = MonsterPlayer.IsMonster
                    ? string.Format("YOU ARE THE MONSTER. PRESS {0} TO TURN BACK. {1} OF {2} GILLAS LEFT", MimicButtonName, apes.Item2, apes.Item1)
                    : "YOU ARE THE SHAPESHIFTER. PRESS " + MimicButtonName + " TO TURN";
            }
            else if (!hunts && inHunt && !outOfIt)
            {
                line = (turned ? "RUN! " : "TRUST NO ONE. ") + string.Format("{0} OF {1} GILLAS LEFT", apes.Item2, apes.Item1);
            }
            else
            {
                line = string.Format("{0} OF {1} GILLAS LEFT", apes.Item2, apes.Item1);
            }
        }
        else if (round.Phase == 1 && round.Mode == 1)
        {
            ValueTuple<int, int> apes = round.Apes();
            int hunters = round.HuntersIn(default(PlayerRef));
            head = "INFECTION";
            clock = Clock(Mathf.Max(0, Mathf.CeilToInt(round.HuntEnds - round.Now)));
            clockColour = HeadText;
            string gillas = apes.Item2 == 1 ? "GILLA" : "GILLAS";
            bool hunts = Hunts(round);
            if (hunts && inHunt)
            {
                line = string.Format("YOU ARE INFECTED. CATCH THEM: {0} {1} LEFT", apes.Item2, gillas);
            }
            else if (!hunts && inHunt && !outOfIt)
            {
                line = string.Format("HIDE! {0} {1} LEFT, {2} INFECTED", apes.Item2, gillas, hunters);
            }
            else
            {
                line = string.Format("{0} {1} LEFT, {2} INFECTED", apes.Item2, gillas, hunters);
            }
        }
        else if (round.Phase == 1)
        {
            ValueTuple<int, int> apes = round.Apes();
            head = "THE HUNT IS ON";
            clock = Clock(Mathf.Max(0, Mathf.CeilToInt(round.HuntEnds - round.Now)));
            clockColour = HeadText;
            byte startMonsters = round.StartMonsters;
            int hunters = round.HuntersIn(default(PlayerRef));
            if (Hunts(round))
            {
                line = string.Format("YOU ARE {0} MONSTER. {1} OF {2} GILLAS LEFT", startMonsters >= 2 ? "A" : "THE", apes.Item2, apes.Item1);
            }
            else if (inHunt && !outOfIt)
            {
                string hide = startMonsters >= 2 && hunters > 1 ? string.Format("HIDE FROM {0} MONSTERS! ", hunters) : "HIDE! ";
                line = hide + string.Format("{0} OF {1} GILLAS LEFT", apes.Item2, apes.Item1);
            }
            else
            {
                line = string.Format("{0} OF {1} GILLAS LEFT", apes.Item2, apes.Item1)
                    + (startMonsters >= 2 && hunters > 1 ? string.Format(", {0} MONSTERS", hunters) : "");
            }
        }
        else
        {
            if (round.Winner == 1)
            {
                if (round.Mode == 1)
                {
                    head = "THE INFECTED WIN!";
                }
                else if (round.Mode == 2)
                {
                    head = "THE SHAPESHIFTER WINS!";
                }
                else
                {
                    head = round.StartMonsters >= 2 ? "THE MONSTERS WIN!" : "THE MONSTER WINS!";
                }
            }
            else
            {
                head = "THE GILLAS SURVIVED!";
            }
            clock = Clock(Mathf.Max(0, Mathf.CeilToInt(round.OverEnds - round.Now)));
            clockColour = PickedText;
            line = "BACK TO THE LOBBY WHEN THE CLOCK RUNS OUT";
        }

        ShownWords = head + " / " + line;
        boardOn.Text(text, 256, 28, head, round != null && round.Phase == 2 ? PickedText : WhiteText, 2, true);
        boardOn.Text(text, 256, 46, clock, clockColour, 6, true);
        boardOn.Text(text, 256, 96, line, HeadText, 1, true);

        string inRoom = "PLAYERS IN THE ROOM: " + players.ToString();
        if (chance == null || text == null)
        {
            boardOn.Text(text, 256, 110, inRoom, DimText, 1, true);
            ShownLine = inRoom;
            boardOn.Show();
            return;
        }
        string gap = "     ";
        string odds;
        if (chance == "theirs")
        {
            odds = many ? "WHOEVER WAITED LONGEST IS A MONSTER" : "WHOEVER WAITED LONGEST IS THE MONSTER";
        }
        else
        {
            odds = chance + (many ? "% CHANCE TO BE A MONSTER" : "% CHANCE TO BE THE MONSTER");
        }
        odds += round.Phase == 0 || round.Phase == 3 ? "" : " NEXT ROUND";
        int left = (512 - text.Measure(inRoom + gap + odds, 1)) / 2;
        boardOn.Text(text, left, 110, inRoom, DimText, 1, false);
        boardOn.Text(text, text.Measure(inRoom + gap, 1) + left, 110, odds, HeadText, 1, false);
        ShownLine = inRoom + gap + odds;
        boardOn.Show();
    }

    private static string Clock(int seconds)
    {
        return (seconds / 60).ToString() + ":" + (seconds % 60).ToString("00");
    }

    // rows (GillaFigure) at (x, y), each character scale by scale.
    private static void Figure(Canvas c, string[] rows, int x, int y, int scale, Color32 colour, Color32 face, Color32? eyes = null)
    {
        for (int r = 0; r < rows.Length; r++)
        {
            string row = rows[r];
            for (int k = 0; k < row.Length; k++)
            {
                char ch = row[k];
                if (ch == '.')
                {
                    continue;
                }
                Color32 col;
                if (ch == '#')
                {
                    col = colour;
                }
                else if (ch == 'f')
                {
                    col = face;
                }
                else if (ch == 'e' && eyes.HasValue)
                {
                    col = eyes.Value;
                }
                else
                {
                    col = Black;
                }
                c.Fill(new RectInt(x + k * scale, y + r * scale, scale, scale), col);
            }
        }
    }

    // The board's line in the mode vote: the next map and the modes there are the players for (shorter if it
    // won't fit).
    private string ModePickWords(GillaModeRound round, string next)
    {
        int players = round.Runner != null ? round.Runner.ActivePlayers.Count() : 0;
        List<string> names = PanelModes.Where(m => GillaModeRound.ModeAllowed(m, players)).Select(m => ModeLabel(m)).ToList();
        string pick;
        if (names.Count > 1)
        {
            pick = string.Join(", ", names.Take(names.Count - 1)) + " OR " + names[names.Count - 1];
        }
        else if (names.Count == 1)
        {
            pick = names[0];
        }
        else
        {
            pick = "A MODE";
        }
        string[] tries = new string[] { "NEXT MAP: " + next + ". PICK " + pick, "PICK " + pick };
        foreach (string t in tries)
        {
            if (text == null || text.Measure(t, 1) < 497)
            {
                return t;
            }
        }
        return "NEXT MAP: " + next + ". PICK A MODE";
    }

    // The panel after the maps: the modes (the one played lit), picked after the map.
    private void DrawModesCard(Canvas c, int i, GillaModeRound round)
    {
        ShowCover(i < panelCovers.Length ? panelCovers[i] : null, null, 1f);
        bool waiting = round == null || round.Phase == 0;
        c.Outline(new RectInt(0, 0, 256, 208), waiting ? Mid : Lit);
        c.Outline(new RectInt(1, 1, 254, 206), Low);
        c.Text(title, 10, 6, "MODES", waiting ? HeadText : DimText, 2, false);
        int y = 46;
        for (int k = 0; k < PanelModes.Length; k++)
        {
            bool on = !waiting && PanelModes[k] == round.Mode;
            c.Text(text, 128, y, ModeLabel(PanelModes[k]), on ? PickedText : (waiting ? WhiteText : DimText), 2, true);
            y += 30;
        }
        if (waiting)
        {
            c.Text(text, 128, 186, "PICK AFTER THE MAP", DimText, 2, true);
        }
        else
        {
            c.Text(text, 128, 186, round.Phase == 1 ? "PLAYING NOW" : "GAME OVER", HeadText, 2, true);
        }
    }

    // A panel in the mode vote: its mode, its votes, who hunts (figures), and whether there are the players for it.
    private void DrawModePanel(Canvas c, int i, GillaModeRound round, byte myMode)
    {
        int mode = ModeOf(i, panels.Length);
        ShowCover(i < panelCovers.Length ? panelCovers[i] : null, null, 1f);
        if (mode < 0)
        {
            c.Outline(new RectInt(0, 0, 256, 208), Low);
            return;
        }
        int players = round.Runner != null ? round.Runner.ActivePlayers.Count() : 0;
        bool open = GillaModeRound.ModeAllowed(mode, players);
        bool mine = open && mode == myMode;
        // a mode there aren't the players for: its figures dark
        Color32 Shade(Color32 c32)
        {
            if (open)
            {
                return c32;
            }
            return new Color32((byte)(c32.r * 0.3f), (byte)(c32.g * 0.3f), (byte)(c32.b * 0.3f), 255);
        }
        if (mine)
        {
            c.Outline(new RectInt(0, 0, 256, 208), Picked);
        }
        else
        {
            c.Outline(new RectInt(0, 0, 256, 208), open ? Mid : Low);
        }
        c.Outline(new RectInt(1, 1, 254, 206), mine ? Picked : Low);
        string label = ModeLabel(mode);
        int votes = 0;
        if (open)
        {
            c.Text(title, 10, 6, label, HeadText, 2, false);
            votes = round.ModeVotesFor(mode);
            string count = votes.ToString() + (votes == 1 ? " VOTE" : " VOTES");
            // the votes under the name when they wouldn't fit beside it
            bool under = title != null && text != null && title.Measure(label, 2) + text.Measure("20 VOTES", 1) + 16 > 246;
            int w = text != null ? text.Measure(count, 1) : 40;
            c.Text(text, 246 - w, under ? 26 : 10, count, votes > 0 ? WhiteText : DimText, 1, false);
        }
        else
        {
            c.Text(title, 10, 6, label, DimText, 2, false);
        }
        bool oneHunts;
        bool shapeshifter = false;
        bool two = mode == 3 || (mode == 1 && GillaModeRound.MonstersFor(1, players) >= 2);
        if (two)
        {
            Figure(c, GillaFigure, 9, 71, 4, Shade(MonsterRed), Shade(MonsterFace));
            Figure(c, GillaFigure, 61, 71, 4, Shade(MonsterRed), Shade(MonsterFace));
            oneHunts = false;
        }
        else if (mode == 2)
        {
            // four gillas, one of them with the monster's eyes
            for (int x = 14; x != 246; x += 58)
            {
                Color32? eyes = x == 130 ? Shade(MonsterRed) : (Color32?)null;
                Figure(c, GillaFigure, x, 71, 4, Shade(GillaWhite), Shade(GillaFace), eyes);
            }
            oneHunts = true;
            shapeshifter = true;
        }
        else
        {
            Figure(c, GillaFigure, 12, 60, 5, Shade(MonsterRed), Shade(MonsterFace));
            oneHunts = true;
        }
        if (!shapeshifter)
        {
            // the gillas they hunt (in INFECTION the first two already caught)
            for (int k = 0; k < 3; k++)
            {
                int x = oneHunts ? 92 + 52 * k : 119 + 43 * k;
                bool white = mode != 1 || k == 2;
                Figure(c, GillaFigure, x, 82, 3, Shade(white ? GillaWhite : Infected), Shade(white ? GillaFace : InfectedFace));
            }
        }
        string first;
        string second;
        if (mode == 1)
        {
            first = "EVERY GILLA KILLED";
            second = "JOINS THE HUNT";
        }
        else if (shapeshifter)
        {
            first = "ONE GILLA IS";
            second = "THE MONSTER";
        }
        else
        {
            first = oneHunts ? "ONE OF YOU HUNTS" : "TWO OF YOU HUNT";
            second = "EVERY OTHER GILLA";
        }
        Color32[] words = open ? WhiteText : DimText;
        c.Text(text, 128, 128, first, words, 1, true);
        c.Text(text, 128, 140, second, words, 1, true);
        for (int k = 0; k < votes; k++)
        {
            c.Fill(new RectInt(12 + 10 * k, 166, 7, 7), Lit);
        }
        if (!open)
        {
            int least = mode == 3 ? GillaModeRound.TwoMonstersLeast : GillaModeRound.MimicLeast;
            c.Text(text, 128, 186, string.Format("NEED {0} PLAYERS", least), DimText, 2, true);
        }
        else
        {
            c.Text(text, 128, 186, mine ? "YOUR VOTE" : "POKE TO VOTE", mine ? PickedText : WhiteText, 2, true);
        }
    }

    // A chance as the board shows it: 0, 0.1 to 9.9 (one place), 10 to 99, 100.
    public static string ChanceText(float share)
    {
        if (share <= 0f)
        {
            return "0";
        }
        if (share >= 1f)
        {
            return "100";
        }
        if (share < 0.0995f)
        {
            return Mathf.Max(Mathf.Round(share * 1000f) / 10f, 0.1f).ToString("0.0", CultureInfo.InvariantCulture);
        }
        return Mathf.Clamp(Mathf.RoundToInt(share * 100f), 10, 99).ToString(CultureInfo.InvariantCulture);
    }

    // A panel's cover quad: shown with cover (bright: its shade), hidden with none. false: nothing shown.
    internal static bool ShowCover(Renderer quad, Texture2D cover, float bright)
    {
        if (quad == null)
        {
            return false;
        }
        quad.enabled = cover != null;
        if (cover == null)
        {
            return false;
        }
        if (coverBlock == null)
        {
            coverBlock = new MaterialPropertyBlock();
        }
        quad.GetPropertyBlock(coverBlock);
        coverBlock.SetTexture(BaseMap, cover);
        coverBlock.SetColor(BaseColor, new Color(bright, bright, bright, 1f));
        quad.SetPropertyBlock(coverBlock);
        return true;
    }
}
