// ORIGINAL PROJECT ATTRIBUTION
// Please preserve the original developer credits and attribution.
// This project contains substantial restoration, development,
// optimization, and implementation work by the credited developer.
// Future modifications and contributions should retain existing
// attribution and acknowledge the original work.

// Reconstructed for the restored project from the shipped build's metadata (no method bodies survived).
// A poll screen: a YES / NO question, YES / NO keys, and the votes so far as percentages; your own vote is
// lit, and pressing the other key switches it. The poll lives on the server: CloudScript "Poll" answers
// the current one ({ poll, question, yes, no, mine, ends, next, now, changed } or { refused }), "PollVote"
// ({ poll, choice }) counts or switches your vote and answers the same. The question is the text of a paste
// (the CloudScript's POLL_URL): edit the paste to ask something new, and the count starts afresh. ends 0 is
// a poll with no end. Asked now and then (sooner when it ends or a new one is due), votes at most every few
// seconds.
//
// The look: a dotted outline, a big GILLA POLL, a dotted line, the question, and big grey YES / NO buttons
// drawn right over the screen's two keys (POLL YES / POLL NO); your vote's button turns white, and once you've
// voted both show their percentage. Under them: the votes, counting fakeVotes on top of the real ones
// (fakeYesPercent of them YES, the rest NO, percentages included), and "NEXT QUESTION IN 2D 7H", a countdown that only
// starts over every questionEveryDays: the question itself changes only when the paste does.
//
// The screen is in Main. On a server without the poll functions (the CloudScript not uploaded yet) it reads
// the question from questionUrl itself and shows it, saying voting isn't on yet, and asks nothing more.
using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.Text;
using UnityEngine;
using UnityEngine.Networking;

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
    [Tooltip("The question's paste, read here only when the server has no poll functions (keep it the CloudScript's POLL_URL).")]
    public string questionUrl = "https://pastebin.com/raw/5kjiCh5U";
    [Header("Shown on the board")]
    [Tooltip("Votes added to the real ones (shown only), split between YES and NO by fakeYesPercent.")]
    public int fakeVotes = 328235;
    [Tooltip("How many of fakeVotes are YES, in percent (the rest are NO).")]
    [Range(0, 100)] public int fakeYesPercent = 65;
    [Tooltip("The NEXT QUESTION IN countdown runs to this time (UTC), then starts over every questionEveryDays. Only shown: the question changes when the paste does.")]
    public string nextQuestionUtc = "2026-12-18T16:00:00Z";
    public int questionEveryDays = 3;

    private const int W = 256;
    private const int H = 192;
    private const float AskEvery = 300f;
    private const float VoteGap = 3f;
    private const float NoticeFor = 3f;
    // The buttons cover the keys' touch areas exactly (the glass is the 256x192 picture stretched over 2.3 m x 1.15 m).
    private static readonly RectInt YesButton = new RectInt(34, 115, 90, 38);
    private static readonly RectInt NoButton = new RectInt(132, 115, 90, 38);
    private const int TitleY = 12;
    private const int RuleY = 34;
    private const int QuestionTop = 40;
    private const int QuestionBottom = 111;
    private const int VotesY = 160;
    private const int SmallY = 172;
    private static readonly int BaseMap = Shader.PropertyToID("_BaseMap");
    private static readonly Color32[] Ink = new Color32[] { new Color32(255, 255, 255, 255), new Color32(205, 205, 205, 255) };
    private static readonly Color32[] DimInk = new Color32[] { new Color32(124, 124, 124, 255), new Color32(94, 94, 94, 255) };
    private static readonly Color32[] DarkInk = new Color32[] { new Color32(12, 12, 14, 255), new Color32(12, 12, 14, 255) };
    private static readonly Color32 Back = new Color32(4, 4, 6, 255);
    private static readonly Color32 DotInk = new Color32(210, 210, 210, 255);
    private static readonly Color32 ButtonGrey = new Color32(86, 86, 88, 255);
    private static readonly Color32 ButtonDown = new Color32(150, 150, 152, 255);
    private static readonly Color32 ButtonOff = new Color32(48, 48, 50, 255);
    private static readonly Color32 ButtonMine = new Color32(240, 240, 240, 255);
    private static readonly DateTime Epoch = new DateTime(1970, 1, 1, 0, 0, 0, DateTimeKind.Utc);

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
    private bool offlineAsked;
    private string offlineQuestion = "";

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
        if (noScript && !offlineAsked)
        {
            offlineAsked = true;
            StartCoroutine(ReadQuestion());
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
        get { return state != null && state.poll > 0 && !string.IsNullOrEmpty(state.question) && (state.ends <= 0 || SecondsLeft(state.ends) > 0f); }
    }

    // The server has no poll functions: the question, read straight from the paste, to show without votes.
    private IEnumerator ReadQuestion()
    {
        if (string.IsNullOrEmpty(questionUrl)) yield break;
        using (UnityWebRequest req = UnityWebRequest.Get(questionUrl))
        {
            req.timeout = 15;
            yield return req.SendWebRequest();
            if (req.result != UnityWebRequest.Result.Success)
            {
                Debug.Log("[GillaPoll] couldn't read the question from " + questionUrl + ": " + req.error);
                yield break;
            }
            string raw = req.downloadHandler.text ?? "";
            if (raw.IndexOf("<html", StringComparison.OrdinalIgnoreCase) >= 0 || raw.IndexOf("<!doctype", StringComparison.OrdinalIgnoreCase) >= 0)
            {
                yield break;
            }
            string q = Clean(raw);
            offlineQuestion = q.Length > 200 ? q.Substring(0, 200) : q;
            drawn = null;
        }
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
            Say(noScript ? (offlineQuestion.Length > 0 ? "VOTING ISN'T ON YET" : "NO POLLS ON THIS SERVER") : "NO POLL RIGHT NOW");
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
        bool switching = state.mine == "yes" || state.mine == "no";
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
                    if (state.changed)
                    {
                        Play(denySound);
                        Say("THE QUESTION CHANGED");
                        return;
                    }
                    Play(voteSound);
                    Say((switching ? "SWITCHED TO " : "VOTED ") + choice.ToUpperInvariant());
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
        offlineAsked = true;
        drawn = null;
        Draw();
    }

    private void Draw()
    {
        float t = Time.unscaledTime;
        string say = t < noticeUntil ? notice : "";
        string down = t < downUntil ? downOn : "";
        string next = NextQuestionIn();
        string key = (Live ? state.poll + "|" + state.question + "|" + state.yes + "|" + state.no + "|" + state.mine : "none|" + problem + "|" + offlineQuestion) + "|" + next + "|" + say + "|" + down + "|" + pending;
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
        for (int i = 0; i < px.Length; i++) px[i] = Back;
        StringBuilder shown = new StringBuilder();
        // the frame: a dotted outline, the big title, a dotted line under it
        DotsH(3, W - 4, 3);
        DotsH(3, W - 4, H - 4);
        DotsV(3, 3, H - 4);
        DotsV(W - 4, 3, H - 4);
        Line(title, W / 2, TitleY, "GILLA POLL", 2, Ink);
        DotsH(13, W - 14, RuleY);
        shown.Append("GILLA POLL");
        bool asking = false;
        if (Live)
        {
            asking = true;
            Question(state.question, shown);
            bool voted = state.mine == "yes" || state.mine == "no";
            int fakeYes = (int)Math.Round(fakeVotes * (double)Mathf.Clamp(fakeYesPercent, 0, 100) / 100.0);
            int yes = fakeYes + state.yes;
            int no = fakeVotes - fakeYes + state.no;
            int total = yes + no;
            int yesPct = Pct(yes, total);
            int noPct = total > 0 ? 100 - yesPct : 0;
            Button(YesButton, voted ? "YES " + yesPct + "%" : "YES", state.mine == "yes", down == "yes" || pending == "yes", true);
            Button(NoButton, voted ? "NO " + noPct + "%" : "NO", state.mine == "no", down == "no" || pending == "no", true);
            Line(text, W / 2, VotesY, Count(total) + (total == 1 ? " VOTE" : " VOTES"), 1, Ink);
            shown.Append(" | YES ").Append(state.yes).Append(" NO ").Append(state.no).Append(" (real) | ").Append(Count(total)).Append(" VOTES");
            if (voted) shown.Append(" | YES ").Append(yesPct).Append("% NO ").Append(noPct).Append("%");
        }
        else if (noScript && offlineQuestion.Length > 0)
        {
            asking = true;
            Question(offlineQuestion, shown);
            Button(YesButton, "YES", false, down == "yes", false);
            Button(NoButton, "NO", false, down == "no", false);
            Line(text, W / 2, VotesY, "VOTING ISN'T ON THIS SERVER YET", 1, DimInk);
            shown.Append(" | VOTING ISN'T ON THIS SERVER YET");
        }
        else
        {
            string line = problem.Length > 0 ? problem : (state != null && state.poll > 0 ? "THE POLL IS OVER" : "NO POLL RIGHT NOW");
            Line(text, W / 2, (QuestionTop + QuestionBottom - LineH(1)) / 2, line, 1, DimInk);
            shown.Append(" | ").Append(line);
        }
        string small = say.Length > 0 ? say : (asking && next.Length > 0 ? "NEXT QUESTION IN " + next : "");
        if (small.Length > 0)
        {
            Line(text, W / 2, SmallY, small, 1, DimInk);
            shown.Append(" | ").Append(small);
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

    // The question, wrapped and centred between the dotted line and the buttons.
    private void Question(string question, StringBuilder shown)
    {
        List<string> lines = Wrap(Clean(question), 1, W - 60);
        int n = Mathf.Min(lines.Count, Cap);
        int y = QuestionTop + Mathf.Max(0, (QuestionBottom - QuestionTop - n * LineH(1)) / 2);
        for (int i = 0; i < n; i++)
        {
            Line(text, W / 2, y, lines[i], 1, Ink);
            y += LineH(1);
        }
        shown.Append(" | ").Append(string.Join(" ", lines.ToArray()));
    }

    // A big flat button: grey, white when it's your vote, lighter while pressed, dark when voting is off.
    private void Button(RectInt r, string label, bool mine, bool down, bool on)
    {
        Color32 fill = mine ? ButtonMine : (down ? ButtonDown : (on ? ButtonGrey : ButtonOff));
        PixelFont.Fill(px, W, H, r.x, r.y, r.width, r.height, fill);
        int textH = text != null ? (text.ascent + text.descent) * 2 : 14;
        Tight(r.x + r.width / 2, r.y + (r.height - textH) / 2, label, 2, mine ? DarkInk : (on ? Ink : DimInk));
    }

    // Big letters a pixel closer together than the font has them, so "YES 100%" fits a button.
    private void Tight(int cx, int y, string s, int scale, Color32[] colours)
    {
        if (text == null)
        {
            Line(null, cx, y, s, scale, colours);
            return;
        }
        int width = Measure(s, scale) - (s.Length - 1) - scale;
        int x = cx - width / 2;
        ScreenFont.Style style = new ScreenFont.Style { scale = scale, colours = colours };
        for (int i = 0; i < s.Length; i++)
        {
            x += text.Draw(px, W, H, x, y, s[i].ToString(), style) - 1;
        }
    }

    private void DotsH(int x0, int x1, int y)
    {
        for (int x = x0; x <= x1; x++) if (((x - x0) & 3) < 2) Dot(x, y);
    }

    private void DotsV(int x, int y0, int y1)
    {
        for (int y = y0; y <= y1; y++) if (((y - y0) & 3) < 2) Dot(x, y);
    }

    private void Dot(int x, int y)
    {
        if (x >= 0 && x < W && y >= 0 && y < H) px[(H - 1 - y) * W + x] = DotInk;
    }

    // "2D 7H": till the next time in the nextQuestionUtc + questionEveryDays rota (by the server's clock).
    private string NextQuestionIn()
    {
        DateTime at;
        if (questionEveryDays <= 0 || string.IsNullOrEmpty(nextQuestionUtc)) return "";
        if (!DateTime.TryParse(nextQuestionUtc, CultureInfo.InvariantCulture, DateTimeStyles.AdjustToUniversal | DateTimeStyles.AssumeUniversal, out at)) return "";
        long every = questionEveryDays * 86400000L;
        long now = state != null && state.now > 0 ? state.now + (long)((Time.unscaledTime - stateAt) * 1000f) : GillaModeration.ServerNowMs;
        long left = ((long)(at - Epoch).TotalMilliseconds - now) % every;
        if (left <= 0) left += every;
        float seconds = left / 1000f;
        int hours = Mathf.CeilToInt(seconds / 3600f);
        if (hours >= 24) return hours / 24 + "D " + hours % 24 + "H";
        int minutes = Mathf.CeilToInt(seconds / 60f);
        if (minutes >= 60) return minutes / 60 + "H " + minutes % 60 + "M";
        return Mathf.Max(1, minutes) + "M";
    }

    // How many lines of the question fit above the votes.
    private int Cap
    {
        get { return Mathf.Max(1, (QuestionBottom - QuestionTop) / Mathf.Max(1, LineH(1))); }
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
        return n.ToString("N0", CultureInfo.InvariantCulture);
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
