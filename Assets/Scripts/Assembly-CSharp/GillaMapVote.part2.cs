// ORIGINAL PROJECT ATTRIBUTION
// Please preserve the original developer credits and attribution.
// This project contains substantial restoration, development,
// optimization, and implementation work by the credited developer.
// Future modifications and contributions should retain existing
// attribution and acknowledge the original work.

// Reconstructed from the IL2CPP build (decompiled, not the original source).
using System;
using System.Collections.Generic;
using UnityEngine;
using Fusion;

public partial class GillaMapVote : MonoBehaviour
{
    // The numbers the board and the panels were last drawn from (Draw), and this pass's.
    private readonly List<int> boardKey = new List<int>(40);
    private readonly List<int> panelKey = new List<int>(24);
    private readonly List<int> boardDrawn = new List<int>(40);
    private readonly List<int> panelsDrawn = new List<int>(24);

    private static bool SameKey(List<int> a, List<int> b)
    {
        if (a.Count != b.Count)
            return false;
        for (int i = 0; i < a.Count; i++)
        {
            if (a[i] != b[i])
                return false;
        }
        return true;
    }

    private static void CopyKey(List<int> from, List<int> to)
    {
        to.Clear();
        for (int i = 0; i < from.Count; i++)
        {
            to.Add(from[i]);
        }
    }

    private void Draw(GillaModeRound round)
    {
        NetworkBootstrap bootstrap = NetworkBootstrap.Instance;
        PlayerRef me = round != null ? round.Runner.LocalPlayer : PlayerRef.None;

        byte myVote;
        if (round != null)
        {
            byte v;
            if (round.Votes.TryGet(me, out v))
                myVote = v;
            else
                myVote = 255;
        }
        else
        {
            myVote = 255;
        }

        byte myMode = 255;
        bool showModes = round != null && ShowsModes(round);
        if (round != null)
        {
            byte mv;
            if (round.ModeVotes.TryGet(me, out mv)) myMode = mv;
        }
        // What the screens show, kept as numbers (no string built every 0.2 s): the board's part (all of
        // it, its clocks too, as before) and the panels' part (the map, the votes, the modes). A clock
        // ticking redraws only the board; the four panels only when what's on them changes.
        int chance;
        if (round != null && round.Enough)
            chance = Percent(round.MonsterChance(me));
        else
            chance = -1;

        int countForKey = bootstrap != null ? bootstrap.PlayerCount : 0;
        List<int> bk = boardKey;
        List<int> pk = panelKey;
        bk.Clear();
        pk.Clear();
        // the map on each panel (-1: the MODES board): the three on offer, the same for everyone
        int[] onPanel = OnPanels(round);
        bool modesBoard = Array.IndexOf(onPanel, -1) >= 0;
        if (round == null)
        {
            bool joining = bootstrap != null ? bootstrap.Joining : false;
            bk.Add(0);
            bk.Add(joining ? 1 : 0);
            pk.Add(0);
            for (int p = 0; p < onPanel.Length; p++)
            {
                pk.Add(onPanel[p]);
            }
        }
        else
        {
            bk.Add(1);
            bk.Add(round.Phase);
            bk.Add(round.Map);
            bk.Add(myVote);
            int votesAt = bk.Count;
            for (int m = 0; m < GillaModeRound.Maps; m++)
            {
                bk.Add(round.VotesFor(m));
            }
            bk.Add((int)(round.VoteEnds - round.Now));
            bk.Add((int)(round.HuntEnds - round.Now));
            bk.Add((int)(round.OverEnds - round.Now));
            ValueTuple<int, int> apes = round.Apes();
            bk.Add(apes.Item1);
            bk.Add(apes.Item2);
            bk.Add(round.Winner);
            bk.Add(round.Monster == me ? 1 : 0);
            bk.Add(inHunt ? 1 : 0);
            bk.Add(outOfIt ? 1 : 0);
            bk.Add(round.Enough ? 1 : 0);
            bk.Add(showModes ? 1 : 0);
            bk.Add(round.Mode);
            bk.Add(round.NextMode);
            bk.Add(myMode);
            int modeVotesAt = bk.Count;
            for (int m = 0; m < 4; m++)
            {
                bk.Add(round.ModeVotesFor(m));
            }
            bk.Add((int)(round.ModeEnds > 0f ? round.ModeEnds - round.Now : modeWindowUntil - Time.unscaledTime));
            bk.Add(MonsterPlayer.IsMonster ? 1 : 0);
            bk.Add(round.HuntersIn(PlayerRef.None));

            // the panels: what they draw from (the votes and mode votes as the board's part counted them)
            pk.Add(1);
            pk.Add(showModes ? 1 : 0);
            pk.Add(round.Phase);
            pk.Add(round.Map);
            pk.Add(myVote);
            for (int p = 0; p < onPanel.Length; p++)
            {
                int m = onPanel[p];
                pk.Add(m);
                if (round.Phase == 0 && m >= 0)
                {
                    pk.Add(m < GillaModeRound.Maps ? bk[votesAt + m] : round.VotesFor(m));
                }
            }
            if (modesBoard)
            {
                // the MODES board: the mode played, and the modes the room has the players for
                pk.Add(round.Mode);
                pk.Add(PlayersIn(round));
            }
            if (showModes)
            {
                pk.Add(myMode);
                pk.Add(round.NextMode);
                pk.Add(PlayersIn(round));
                for (int m = 0; m < 4; m++)
                {
                    pk.Add(bk[modeVotesAt + m]);
                }
            }
        }
        bk.Add(countForKey);
        bk.Add(chance);

        // drawn: null when everything must be drawn again (enabled, a mode picked, infected, the mimic).
        bool boardChanged = drawn == null || !SameKey(bk, boardDrawn);
        bool panelsChanged = drawn == null || !SameKey(pk, panelsDrawn);
        if (!boardChanged && !panelsChanged)
            return;
        drawn = "";
        CopyKey(bk, boardDrawn);
        CopyKey(pk, panelsDrawn);

        for (int i = 0; panelsChanged && i < panelCanvas.Length; i++)
        {
            Canvas canvas = panelCanvas[i];
            if (canvas == null)
                continue;

            if (showModes)
            {
                canvas.Clear(Black, Scan);
                ShowCover(i < panelCovers.Length ? panelCovers[i] : null, null, 1f);
                DrawModePanel(canvas, i, round, myMode);
                canvas.Show();
                continue;
            }

            // the panel's map (one of the three on offer), or the MODES board after them
            int map = i < onPanel.Length ? onPanel[i] : -1;
            if (map < 0 || map >= maps.Length || maps[map] == null)
            {
                ShowCover(i < panelCovers.Length ? panelCovers[i] : null, null, 1f);
                DrawModesBoard(canvas, round);
                canvas.Show();
                continue;
            }

            canvas.Clear(Black, Scan);
            bool mine = round != null && round.Phase == 0 && map == myVote;
            bool playing = round != null && round.Phase != 0 && map == round.Map;
            bool bright = (round == null || round.Phase == 0) ? true : playing;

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
            float b = bright ? 1f : 0.35f;
            if (!ShowCover(quad, maps[map].cover, b))
            {
                if (map < pictures.Length)
                {
                    Color32[] pic = pictures[map];
                    if (pic != null)
                    {
                        canvas.Picture(pic, maps[map].preview.width, maps[map].preview.height, 8, 30, 2, b);
                    }
                }
            }

            if (round != null)
            {
                if (round.Phase == 0)
                {
                    int votes = round.VotesFor(map);
                    string label = votes.ToString() + (votes == 1 ? " VOTE" : " VOTES");
                    int w = text == null ? 40 : text.Measure(label, 1);
                    canvas.Text(text, 246 - w, 10, label, votes < 1 ? DimText : WhiteText, 1, false);
                    for (int k = 0; k < votes; k++)
                    {
                        canvas.Fill(new RectInt(12 + 10 * k, 166, 7, 7), Lit);
                    }
                    canvas.Text(text, 128, 186, mine ? "YOUR VOTE" : "POKE TO VOTE", mine ? PickedText : WhiteText, 2, true);
                }
                else if (playing)
                {
                    canvas.Text(text, 128, 186, round.Phase == 1 ? "PLAYING NOW" : "GAME OVER", HeadText, 2, true);
                }
            }
            canvas.Show();
        }

        Canvas board = boardCanvas;
        if (board == null || !boardChanged)
            return;

        board.Clear(Black, Scan);
        board.Outline(new RectInt(0, 0, 512, 128), Mid);
        for (int x = 8; x < 504; x += 14)
        {
            board.Fill(new RectInt(x, 2, 8, 2), Lit);
        }
        board.Text(title, 256, 8, "BE THE MONSTER", HeadText, 2, true);

        int players = bootstrap != null ? bootstrap.PlayerCount : 0;

        string head;
        string clock;
        string line;
        Color32[] clockColor;
        if (round == null)
        {
            clock = "-:--";
            head = "OFFLINE";
            if (bootstrap != null && bootstrap.Joining)
                head = "CONNECTING...";
            line = "THE VOTE NEEDS A ROOM ON THE NETWORK";
            clockColor = DimText;
        }
        else if (showModes)
        {
            head = round.ModeEnds > 0f ? "PICK A MODE. ENDS IN" : "PICK A MODE";
            int secs = Mathf.Max((int)(round.ModeEnds > 0f ? round.ModeEnds - round.Now : modeWindowUntil - Time.unscaledTime), 0);
            clock = Clock(secs);
            clockColor = round.ModeEnds > 0f ? WhiteText : DimText;
            line = ModePickWords(round, ModeLabel(round.NextMode));
        }
        else if (round.Phase == 0)
        {
            float voteEnds = round.VoteEnds;
            int secs;
            if (voteEnds <= 0f)
            {
                head = "VOTE FOR A MAP";
                if (!round.Enough)
                    head = string.Format("NEED {0} PLAYERS", GillaModeRound.LeastPlayers);
                secs = Mathf.RoundToInt(GillaModeRound.VoteSeconds) /* ? */;
            }
            else
            {
                head = "VOTING ENDS IN";
                secs = Mathf.Max((int)(round.VoteEnds - round.Now), 0);
            }
            clock = Clock(secs);
            clockColor = voteEnds <= 0f ? DimText : WhiteText;
            line = round.Enough ? (round.MonstersNext > 1 ? "POKE A MAP TO VOTE. " + round.MonstersNext + " OF YOU WILL BE MONSTERS" : "POKE A MAP TO VOTE. ONE OF YOU WILL BE THE MONSTER") : "WAITING FOR ANOTHER PLAYER. POKE A MAP TO VOTE";
            if (round.Enough && OpenModes(round) > 1)
            {
                line = ModeLabel(round.NextMode) + ". " + line;
            }
        }
        else if (round.Phase != 1)
        {
            head = round.Winner == 1 ? (round.StartMonsters > 1 || round.Mode == GillaModeRound.Infection ? "THE MONSTERS WIN!" : "THE MONSTER WINS!") : "THE APES SURVIVED!";
            clock = Clock(Mathf.Max((int)(round.OverEnds - round.Now), 0));
            line = "BACK TO THE LOBBY WHEN THE CLOCK RUNS OUT";
            clockColor = PickedText;
        }
        else
        {
            var apes = round.Apes();
            head = "THE HUNT IS ON";
            clock = Clock(Mathf.Max((int)(round.HuntEnds - round.Now), 0));
            clockColor = HeadText;
            string fmt;
            bool hunts = round.Hunting(me);
            if (hunts && round.Disguised(me) && inHunt)
                fmt = MonsterPlayer.IsMonster ? "YOU ARE THE MIMIC. " + MimicButtonName + " TO HIDE. {0} OF {1} APES LEFT" : "YOU ARE THE MIMIC. " + MimicButtonName + " TO SHOW YOURSELF. {0} OF {1} APES LEFT";
            else if (hunts && round.Monster == me && round.HuntersIn(PlayerRef.None) <= 1)
                fmt = "YOU ARE THE MONSTER. {0} OF {1} APES LEFT";
            else if (hunts)
                fmt = (infected ? "YOU'RE INFECTED: HUNT! " : "YOU ARE A MONSTER. ") + "{0} OF {1} APES LEFT";
            else if (!inHunt || outOfIt)
                fmt = "{0} OF {1} APES LEFT";
            else
                fmt = "HIDE! {0} OF {1} APES LEFT";
            line = string.Format(fmt, apes.Item2, apes.Item1);
            if (round.Mode != GillaModeRound.Classic)
            {
                line = ModeLabel(round.Mode) + ". " + line;
            }
        }

        ShownWords = line;
        Color32[] headColor = (round != null && round.Phase == 2) ? PickedText : WhiteText;
        board.Text(text, 256, 28, head, headColor, 2, true);
        board.Text(text, 256, 46, clock, clockColor, 6, true);
        board.Text(text, 256, 96, line, HeadText, 1, true);

        string count = "PLAYERS IN THE ROOM: " + players.ToString();
        string gap = "     ";
        if (chance < 0 || text == null)
        {
            board.Text(text, 256, 110, count, DimText, 1, true);
            ShownLine = count;
            board.Show();
            return;
        }

        string chanceText = (chance <= 0 && round.OthersTurn(me) ? "SOMEONE ELSE'S TURN" : ChanceText(round.MonsterChance(me)) + (round.MonstersNext > 1 ? " TO BE A MONSTER" : " TO BE THE MONSTER")) + (round.Phase != 0 ? " NEXT ROUND" : "");
        int total = text.Measure(count + gap + chanceText, 1);
        int left = (512 - total) / 2;
        board.Text(text, left, 110, count, DimText, 1, false);
        int first = text.Measure(count + gap, 1);
        board.Text(text, first + left, 110, chanceText, HeadText, 1, false);
        ShownLine = count + gap + chanceText;
        board.Show();
    }

    private static string Clock(int seconds)
    {
        return (seconds / 60).ToString() + ":" + (seconds % 60).ToString("00");
    }

    private static int Percent(float share)
    {
        if (share <= 0f)
            return 0;
        if (1f <= share)
            return 100;
        int p = (int)Math.Round((double)(share * 100f));
        if (p > 98)
            p = 99;
        if (p < 2)
            p = 1;
        return p;
    }

    internal static bool ShowCover(Renderer quad, Texture2D cover, float bright)
    {
        if (quad == null)
            return false;
        quad.enabled = cover != null;
        if (cover == null)
            return false;
        if (coverBlock == null)
            coverBlock = new MaterialPropertyBlock();
        quad.GetPropertyBlock(coverBlock);
        coverBlock.SetTexture(BaseMap, cover);
        coverBlock.SetColor(BaseColor, new Color(bright, bright, bright, 1f));
        quad.SetPropertyBlock(coverBlock);
        return true;
    }

    public GillaMapVote()
    {
        maps = new MapEntry[0];
        panels = new PressKey[0];
        panelScreens = new Renderer[0];
        panelCovers = new Renderer[0];
        monsterName = "Grinner";
        panelCanvas = new Canvas[0];
        pictures = new Color32[0][];
        seenPhase = 255;
        seenRound = -1;
        lastTick = -1;
    }

    static GillaMapVote()
    {
        BaseMap = Shader.PropertyToID("_BaseMap");
        Black = new Color32(6, 6, 6, 255);
        Scan = new Color32(13, 13, 13, 255);
        Lit = GillaBoardLook.Dots;
        Mid = new Color32(96, 96, 96, 255);
        Low = new Color32(40, 40, 40, 255);
        Picked = new Color32(255, 255, 255, 255);
        Grey = new Color32(90, 90, 90, 255);
        HeadText = GillaBoardLook.White;
        WhiteText = GillaBoardLook.Soft;
        PickedText = GillaBoardLook.White;
        DimText = GillaBoardLook.Dim;
        BaseColor = Shader.PropertyToID("_BaseColor");
    }
}
