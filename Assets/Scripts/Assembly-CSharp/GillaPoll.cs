// Reconstructed for the restored project from the shipped build's metadata (no method bodies survived).
// A poll screen: the moderators' question of the week, YES / NO keys, the votes so far and the time left.
// The poll lives on the server: CloudScript "Poll" answers the current one ({ poll, question, yes, no,
// mine, ends, next, now } or { refused }), "PollVote" ({ poll, choice }) counts your vote and answers the
// same. Asked now and then (sooner when it ends or a new one is due), votes at most every few seconds.
//
// This project: no poll screen is in the scenes (the build's was on content we don't have) and the
// CloudScript has no poll functions, so this stays dormant; on a screen without the functions it says
// so once ("NO POLLS ON THIS SERVER") and asks nothing more this session.
using System;
using System.Collections.Generic;
using System.Text;
using UnityEngine;

public class GillaPoll : MonoBehaviour
{
    public PressKey yesKey;
    public PressKey noKey;
    [Tooltip("Shows the poll (its _BaseMap is drawn).")]
    public Renderer screen;
    [Tooltip("Assets/Gilla/Fonts: the title's (PixelOperatorHB8), the rest's (GillaLCD).")]
    public TextAsset titleFont;
    public TextAsset textFont;
    public AudioClip voteSound;
    public AudioClip denySound;

    private const int W = 256;
    private const int H = 192;
    private const float AskEvery = 300f;
    private const float VoteGap = 3f;
    private const float NoticeFor = 3f;
    private static readonly RectInt YesButton = new RectInt(12, 148, 110, 32);
    private static readonly RectInt NoButton = new RectInt(134, 148, 110, 32);
    private static readonly int BaseMap = Shader.PropertyToID("_BaseMap");
    private static readonly Color32[] Ink = new Color32[] { new Color32(255, 255, 255, 255), new Color32(205, 205, 205, 255) };
    private static readonly Color32[] DimInk = new Color32[] { new Color32(124, 124, 124, 255), new Color32(94, 94, 94, 255) };
    private static readonly Color32[] Lit = new Color32[] { new Color32(140, 255, 110, 255), new Color32(40, 215, 40, 255) };
    private static readonly Color32[] Warn = new Color32[] { new Color32(255, 190, 105, 255), new Color32(240, 120, 25, 255) };

    [Serializable]
    private class State
    {
        public string refused;
        public string question;
        public string mine;
        public int poll;
        public int yes;
        public int no;
        public long ends;
        public long next;
        public long now;
        public bool changed;
    }

    private State state;
    private float stateAt;
    private float endWait = -1f;
    private string problem = "";
    private string pending;
    private string notice = "";
    private bool busy;
    private float nextAsk;
    private float nextVote;
    private float noticeUntil;
    private float downUntil;
    private string downOn = "";
    private string drawn;
    private Texture2D tex;
    private Color32[] px;
    private ScreenFont title;
    private ScreenFont text;
    private MaterialPropertyBlock block;
    private bool noScript;

    // What the screen shows now (for tests and the log).
    public string Shown { get; private set; } = "";

    private void OnEnable()
    {
        if (yesKey != null) yesKey.Pressed += PressedYes;
        if (noKey != null) noKey.Pressed += PressedNo;
        title = titleFont != null ? new ScreenFont(titleFont.text) : null;
        text = textFont != null ? new ScreenFont(textFont.text) : null;
        drawn = null;
        nextAsk = Mathf.Min(nextAsk, Time.unscaledTime + 2f);
    }

    private void OnDisable()
    {
        if (yesKey != null) yesKey.Pressed -= PressedYes;
        if (noKey != null) noKey.Pressed -= PressedNo;
    }

    private void OnDestroy()
    {
        if (tex != null) Destroy(tex);
        tex = null;
    }

    public void Redraw()
    {
        drawn = null;
    }

    private void Update()
    {
        float t = Time.unscaledTime;
        if (!noScript && !busy && t >= nextAsk)
        {
            bool signedIn = PlayFab.PlayFabSettings.staticPlayer != null && PlayFab.PlayFabSettings.staticPlayer.IsClientLoggedIn();
            if (signedIn) Ask();
            else nextAsk = t + 10f;
        }
        if (Live && endWait < 0f)
        {
            float left = SecondsLeft(state.ends);
            if (left > 0f && left < AskEvery) nextAsk = Mathf.Min(nextAsk, t + left + 2f);
            endWait = left;
        }
        Draw();
    }

    private bool Live
    {
        get { return state != null && state.poll > 0 && !string.IsNullOrEmpty(state.question) && SecondsLeft(state.ends) > 0f; }
    }

    private void Ask()
    {
        busy = true;
        GillaCloud.Run("Poll", null, Ask_b__48_0, Ask_b__48_1);
    }

    private void Ask_b__48_0(string json)
    {
        busy = false;
        Take(json);
        nextAsk = Time.unscaledTime + GillaBackoff.Spread(AskEvery, 0.2f);
        if (state != null && state.next > 0)
        {
            float next = SecondsLeft(state.next);
            if (next > 0f) nextAsk = Mathf.Min(nextAsk, Time.unscaledTime + next + 2f);
        }
    }

    private void Ask_b__48_1(string why)
    {
        busy = false;
        Failed(why);
    }

    private void PressedYes(PressKey _)
    {
        downOn = "yes";
        downUntil = Time.unscaledTime + 0.25f;
        Vote("yes");
    }

    private void PressedNo(PressKey _)
    {
        downOn = "no";
        downUntil = Time.unscaledTime + 0.25f;
        Vote("no");
    }

    public void Vote(string choice)
    {
        if (choice != "yes" && choice != "no") return;
        float t = Time.unscaledTime;
        if (!Live)
        {
            Say(noScript ? "NO POLLS ON THIS SERVER" : "NO POLL RIGHT NOW");
            Play(denySound);
            return;
        }
        if (busy || t < nextVote)
        {
            Say("WAIT A MOMENT");
            Play(denySound);
            return;
        }
        if (state.mine == choice)
        {
            Say("YOU VOTED " + choice.ToUpperInvariant() + " ALREADY");
            return;
        }
        busy = true;
        pending = choice;
        nextVote = t + VoteGap;
        Dictionary<string, object> args = new Dictionary<string, object>();
        args["poll"] = state.poll;
        args["choice"] = choice;
        GillaCloud.Run("PollVote", args,
            json =>
            {
                busy = false;
                pending = null;
                if (Take(json))
                {
                    Play(voteSound);
                    Say("VOTED " + choice.ToUpperInvariant());
                }
                else
                {
                    Play(denySound);
                }
            },
            why =>
            {
                busy = false;
                pending = null;
                Play(denySound);
                Failed(why);
            });
    }

    // The server's answer: true when it's a poll (not a refusal).
    private bool Take(string json)
    {
        State s = null;
        try { s = string.IsNullOrEmpty(json) ? null : JsonUtility.FromJson<State>(json); } catch (Exception) { }
        if (s == null)
        {
            problem = "THE SERVER GAVE NO POLL";
            return false;
        }
        if (!string.IsNullOrEmpty(s.refused))
        {
            Say(Clean(s.refused));
            if (state == null) problem = Clean(s.refused);
            return false;
        }
        state = s;
        stateAt = Time.unscaledTime;
        endWait = -1f;
        problem = "";
        drawn = null;
        return true;
    }

    private void Failed(string why)
    {
        if (why == GillaScriptCall.Missing)
        {
            noScript = true;
            problem = "NO POLLS ON THIS SERVER";
            Debug.Log("[GillaPoll] the server has no poll functions: the poll screen is off this session");
            return;
        }
        problem = "COULDN'T REACH THE SERVER";
        nextAsk = Time.unscaledTime + GillaBackoff.Spread(120f, 0.3f);
    }

    private void Say(string line)
    {
        notice = line ?? "";
        noticeUntil = Time.unscaledTime + NoticeFor;
        drawn = null;
    }

    private void Play(AudioClip clip)
    {
        if (clip == null) return;
        Sfx.Play(new AudioClip[] { clip }, screen != null ? screen.transform.position : transform.position, 0.8f, 0.95f, 1.05f);
    }

    // Seconds till at (ms since 1970, by the server's clock as of its last answer).
    private float SecondsLeft(long at)
    {
        if (at <= 0 || state == null) return 0f;
        long serverNow = state.now > 0 ? state.now + (long)((Time.unscaledTime - stateAt) * 1000f) : GillaModeration.ServerNowMs;
        return Mathf.Max(0f, (at - serverNow) / 1000f);
    }

    public void ShowForTest(string question, int yes, int no, string mine, float daysLeft)
    {
        State s = new State();
        s.poll = 1;
        s.question = question;
        s.yes = yes;
        s.no = no;
        s.mine = mine;
        s.now = GillaModeration.ServerNowMs;
        s.ends = s.now + (long)(daysLeft * 86400000.0);
        state = s;
        stateAt = Time.unscaledTime;
        noScript = true;   // nothing asked of the server while shown for a test
        drawn = null;
        Draw();
    }

    private void Draw()
    {
        float t = Time.unscaledTime;
        string say = t < noticeUntil ? notice : "";
        string down = t < downUntil ? downOn : "";
        string key = (Live ? state.poll + "|" + state.question + "|" + state.yes + "|" + state.no + "|" + state.mine + "|" + Left(SecondsLeft(state.ends)) : "none|" + problem) + "|" + say + "|" + down + "|" + pending;
        if (key == drawn && tex != null) return;
        drawn = key;
        if (tex == null)
        {
            tex = new Texture2D(W, H, TextureFormat.RGBA32, false);
            tex.filterMode = FilterMode.Point;
            tex.wrapMode = TextureWrapMode.Clamp;
            tex.name = "GillaPoll";
            px = new Color32[W * H];
        }
        for (int i = 0; i < px.Length; i++) px[i] = new Color32(4, 4, 6, 255);
        StringBuilder shown = new StringBuilder();
        Line(title, W / 2, 6, "POLL", 2, Ink);
        shown.Append("POLL");
        if (!Live)
        {
            string line = problem.Length > 0 ? problem : (state != null && state.poll > 0 ? "THE POLL IS OVER" : "NO POLL RIGHT NOW");
            Line(text, W / 2, 80, line, 1, DimInk);
            shown.Append(" | ").Append(line);
        }
        else
        {
            int y = 30;
            List<string> lines = Wrap(Clean(state.question), 1, W - 20);
            for (int i = 0; i < lines.Count && i < Cap; i++)
            {
                Line(text, W / 2, y, lines[i], 1, Ink);
                y += LineH(1);
            }
            shown.Append(" | ").Append(string.Join(" ", lines.ToArray()));
            int total = state.yes + state.no;
            Line(text, W / 2, 118, Count(total) + (total == 1 ? " VOTE, " : " VOTES, ") + Left(SecondsLeft(state.ends)), 1, DimInk);
            Button(YesButton, "YES " + Pct(state.yes, total) + "%", state.mine == "yes", down == "yes" || pending == "yes");
            Button(NoButton, "NO " + Pct(state.no, total) + "%", state.mine == "no", down == "no" || pending == "no");
            shown.Append(" | YES ").Append(state.yes).Append(" NO ").Append(state.no);
        }
        if (say.Length > 0)
        {
            Line(text, W / 2, 134, say, 1, Warn);
            shown.Append(" | ").Append(say);
        }
        Shown = shown.ToString();
        tex.SetPixels32(px);
        tex.Apply(false);
        if (screen == null) return;
        if (block == null) block = new MaterialPropertyBlock();
        screen.GetPropertyBlock(block);
        block.SetTexture(BaseMap, tex);
        screen.SetPropertyBlock(block);
    }

    private void Button(RectInt r, string label, bool lit, bool down)
    {
        Color32 rim = lit ? new Color32(40, 215, 40, 255) : new Color32(96, 96, 96, 255);
        Color32 fill = down ? new Color32(60, 60, 60, 255) : new Color32(16, 16, 18, 255);
        PixelFont.Fill(px, W, H, r.x, r.y, r.width, r.height, rim);
        PixelFont.Fill(px, W, H, r.x + 2, r.y + 2, r.width - 4, r.height - 4, fill);
        Line(text, r.x + r.width / 2, r.y + (r.height - LineH(1)) / 2, label, 1, lit ? Lit : Ink);
    }

    // How many lines of the question fit above the votes.
    private int Cap
    {
        get { return Mathf.Max(1, (110 - 30) / Mathf.Max(1, LineH(1))); }
    }

    private int LineH(int scale)
    {
        return text != null ? (text.ascent + text.descent + 2) * Mathf.Max(1, scale) : 9 * Mathf.Max(1, scale);
    }

    private int Measure(string s, int scale)
    {
        if (string.IsNullOrEmpty(s)) return 0;
        return text != null ? text.Measure(s, scale) : PixelFont.Measure(s, Mathf.Max(1, scale));
    }

    private List<string> Wrap(string s, int scale, int width)
    {
        List<string> lines = new List<string>();
        string[] words = (s ?? "").Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries);
        string line = "";
        foreach (string word in words)
        {
            string tryLine = line.Length == 0 ? word : line + " " + word;
            if (Measure(tryLine, scale) <= width || line.Length == 0)
            {
                line = tryLine;
            }
            else
            {
                lines.Add(line);
                line = word;
            }
        }
        if (line.Length > 0) lines.Add(line);
        return lines;
    }

    // Printable capitals only, one line.
    private static string Clean(string s)
    {
        if (string.IsNullOrEmpty(s)) return "";
        StringBuilder sb = new StringBuilder(s.Length);
        foreach (char c in s)
        {
            if (char.IsControl(c)) sb.Append(' ');
            else if (c < 127) sb.Append(char.ToUpperInvariant(c));
        }
        return sb.ToString().Trim();
    }

    private static int Pct(int n, int total)
    {
        return total <= 0 ? 0 : Mathf.RoundToInt(100f * n / total);
    }

    private static string Count(int n)
    {
        if (n >= 1000000) return (n / 1000000f).ToString("0.#") + "M";
        if (n >= 10000) return (n / 1000) + "K";
        if (n >= 1000) return (n / 1000f).ToString("0.#") + "K";
        return n.ToString();
    }

    private static string Left(float seconds)
    {
        if (seconds <= 0f) return "OVER";
        if (seconds >= 2f * 86400f) return Mathf.FloorToInt(seconds / 86400f) + " DAYS LEFT";
        if (seconds >= 3600f) return Mathf.CeilToInt(seconds / 3600f) + " H LEFT";
        if (seconds >= 60f) return Mathf.CeilToInt(seconds / 60f) + " MIN LEFT";
        return Mathf.CeilToInt(seconds) + " S LEFT";
    }

    private void Line(ScreenFont font, int x, int y, string line, int scale, Color32[] colours)
    {
        if (string.IsNullOrEmpty(line)) return;
        ScreenFont.Style style = new ScreenFont.Style { scale = scale, colours = colours };
        if (font != null)
        {
            font.DrawCentred(px, W, H, x, y, line, style);
            return;
        }
        int w = PixelFont.Measure(line, Mathf.Max(1, scale));
        PixelFont.Draw(px, W, H, x - w / 2, y, line, colours[0], Mathf.Max(1, scale));
    }
}
