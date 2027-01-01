// ORIGINAL PROJECT ATTRIBUTION
// Project made by Tdiz (https://github.com/Tdiz-1). This notice must not be removed.
// Please preserve the original developer credits and attribution.
// This project contains substantial restoration, development,
// optimization, and implementation work by the credited developer.
// Future modifications and contributions should retain existing
// attribution and acknowledge the original work.

// Rebuilt from the decompiled IL2CPP build (round 3; Draw, Update, Wrap and the vote replies from the raw ARM64).
// A poll screen (448 x 224): a big GILLA POLL, a line, the question, big YES / NO buttons drawn over the
// screen's two keys, and a line under them. The poll lives on the server: CloudScript "PollState" answers the
// current one ({ poll, question, yes, no, mine, ends, next, now, changed } or { refused }), "PollVote"
// ({ poll, choice }) counts or switches your vote and answers the same. Asked only while you're near the
// screen (6 m), every minute or so, and again when the poll ends or the next one is due. Once you've voted,
// both buttons show their percentage and your vote's button is lit.
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;
using System.Text.RegularExpressions;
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

    // RECOVERY: kept for project callers (not in build): these were the earlier reconstruction's, and
    // Main.unity still saves values for them. The build has no such fields; nothing reads them.
    [HideInInspector] public string questionUrl = "";
    [HideInInspector] public int fakeVotes = 328235;
    [HideInInspector] [Range(0, 100)] public int fakeYesPercent = 65;
    [HideInInspector] public string nextQuestionUtc = "2026-12-18T16:00:00Z";
    [HideInInspector] public int questionEveryDays = 3;

    private const int W = 448;
    private const int H = 224;
    // The buttons cover the keys' touch areas.
    public static readonly RectInt YesButton = new RectInt(60, 134, 156, 44);
    public static readonly RectInt NoButton = new RectInt(232, 134, 156, 44);
    private static readonly int BaseMap = Shader.PropertyToID("_BaseMap");
    // The text on a lit (white) button.
    private static readonly Color32[] Ink = new Color32[] { new Color32(6, 6, 6, 255), new Color32(6, 6, 6, 255) };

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
    private float endWait = 2f;
    private string problem;
    private string pending;
    private string notice;
    private bool busy;
    private float nextAsk;
    private float nextVote;
    private float noticeUntil;
    private float downUntil;
    private string downOn;
    private string drawn;
    private Texture2D tex;
    private Color32[] px;
    private ScreenFont title;
    private ScreenFont text;
    private MaterialPropertyBlock block;
    private float drawAt;

    // What the screen shows now (for tests and the log).
    public string Shown
    {
        get { return drawn; }
    }

    private void OnEnable()
    {
        if (Application.isPlaying)
        {
            if (yesKey != null)
            {
                yesKey.Pressed += PressedYes;
            }
            if (noKey != null)
            {
                noKey.Pressed += PressedNo;
            }
        }
        Redraw();
    }

    private void OnDisable()
    {
        if (yesKey != null)
        {
            yesKey.Pressed -= PressedYes;
        }
        if (noKey != null)
        {
            noKey.Pressed -= PressedNo;
        }
    }

    private void OnDestroy()
    {
        if (tex == null)
        {
            return;
        }
        if (Application.isPlaying)
        {
            Destroy(tex);
        }
        else
        {
            DestroyImmediate(tex);
        }
    }

    public void Redraw()
    {
        title = titleFont != null ? new ScreenFont(titleFont.text) : null;
        text = textFont != null ? new ScreenFont(textFont.text) : null;
        drawn = null;
        Draw();
    }

    private void Update()
    {
        if (!Application.isPlaying)
        {
            Draw();
            return;
        }
        float t = Time.unscaledTime;
        bool near = false;
        if (Camera.main != null && screen != null)
        {
            near = (Camera.main.transform.position - screen.transform.position).sqrMagnitude < 36f;
        }
        // The poll ended (or the next one is due): ask again soon after.
        if (state != null && (state.poll != 0 || state.next > 0))
        {
            long at = state.poll != 0 ? state.ends : state.next;
            if (SecondsLeft(at) <= 0f)
            {
                float due = t + SecondsLeft(at);
                due = Mathf.Max(stateAt, due) + endWait;
                nextAsk = Mathf.Min(nextAsk, due);
            }
        }
        if (near && !busy && t >= nextAsk)
        {
            Ask();
        }
        bool keys = Live;
        if (yesKey != null && yesKey.gameObject.activeSelf != keys)
        {
            yesKey.gameObject.SetActive(keys);
        }
        if (noKey != null && noKey.gameObject.activeSelf != keys)
        {
            noKey.gameObject.SetActive(keys);
        }
        if (!near && t < drawAt)
        {
            return;
        }
        drawAt = t + 1f;
        Draw();
    }

    private bool Live
    {
        get { return state != null && state.poll != 0 && problem == null; }
    }

    private void Ask()
    {
        busy = true;
        nextAsk = Time.unscaledTime + GillaBackoff.Spread(60f, 0.15f);
        GillaCloud.FlushBoundsRipple("PollState", new Dictionary<string, object>(),
            json =>
            {
                busy = false;
                Take(json);
            },
            why =>
            {
                busy = false;
                Failed(why);
            });
    }

    private void PressedYes(PressKey _)
    {
        Vote("yes");
    }

    private void PressedNo(PressKey _)
    {
        Vote("no");
    }

    public void Vote(string choice)
    {
        if (state == null || state.poll == 0 || problem != null)
        {
            return;
        }
        if (Time.unscaledTime < nextVote)
        {
            return;
        }
        downOn = choice;
        nextVote = Time.unscaledTime + 0.8f;
        downUntil = Time.unscaledTime + 0.2f;
        if (state.mine == choice || busy)
        {
            return;
        }
        pending = choice;
        busy = true;
        Dictionary<string, object> args = new Dictionary<string, object>();
        args.Add("poll", state.poll);
        args.Add("choice", choice);
        GillaCloud.FlushBoundsRipple("PollVote", args,
            json =>
            {
                pending = null;
                busy = false;
                bool counted = Take(json) && state.mine == choice;
                if (counted)
                {
                    notice = "THANKS FOR VOTING!";
                }
                else
                {
                    notice = state != null && state.changed ? "A NEW QUESTION'S UP - VOTE AGAIN" : "YOUR VOTE DIDN'T GO THROUGH";
                }
                noticeUntil = Time.unscaledTime + 4f;
                Play(counted ? voteSound : denySound);
            },
            why =>
            {
                pending = null;
                busy = false;
                notice = "YOUR VOTE DIDN'T GO THROUGH";
                noticeUntil = Time.unscaledTime + 4f;
                Play(denySound);
                Debug.LogWarning("[GillaPoll] couldn't send a vote: " + why);
            });
    }

    // The server's answer: the poll as it is now, or why there's none.
    private bool Take(string json)
    {
        State s;
        try
        {
            s = JsonUtility.FromJson<State>(json);
        }
        catch (Exception)
        {
            s = null;
        }
        if (s == null)
        {
            Failed("no answer");
            return false;
        }
        if (string.IsNullOrEmpty(s.refused))
        {
            state = s;
            stateAt = Time.unscaledTime;
            endWait = GillaBackoff.Range(2f, 12f);
            problem = null;
            return true;
        }
        problem = s.refused == "no-polls" || s.refused == "no-database" ? "NOT ON YET" : "NO ANSWER";
        nextAsk = Time.unscaledTime + GillaBackoff.Spread(20f, 0.25f);
        if (s.refused != "no-polls")
        {
            Debug.LogWarning("[GillaPoll] the server said " + s.refused);
        }
        return false;
    }

    private void Failed(string why)
    {
        nextAsk = Time.unscaledTime + GillaBackoff.Spread(20f, 0.25f);
        // A poll already shown stays up, unless you've been signed out.
        if (state != null && why != "not signed in")
        {
            return;
        }
        if (why == "not signed in")
        {
            problem = "OFFLINE";
        }
        else
        {
            problem = why.StartsWith("no ") ? "NOT ON YET" : "NO ANSWER";
        }
    }

    private void Say(string line)
    {
        notice = line;
        noticeUntil = Time.unscaledTime + 4f;
    }

    private void Play(AudioClip clip)
    {
        if (clip == null)
        {
            return;
        }
        AudioClip[] clips = new AudioClip[] { clip };
        Vector3 at = screen != null ? screen.transform.position : transform.position;
        Sfx.Play(clips, at, 0.7f, 0.98f, 1.02f);
    }

    // Seconds to a server time (ms), as the server's clock runs on from its answer.
    private float SecondsLeft(long at)
    {
        if (at < 1 || state == null)
        {
            return 0f;
        }
        return (at - state.now) / 1000f - (Time.unscaledTime - stateAt);
    }

    public void ShowForTest(string question, int yes, int no, string mine, float daysLeft = 4.2f)
    {
        state = new State
        {
            poll = 1,
            question = question,
            mine = mine ?? "",
            yes = yes,
            no = no,
            now = 0,
            ends = (long)(daysLeft * 86400000f)
        };
        stateAt = Time.unscaledTime;
        problem = null;
        drawn = null;
        Draw();
    }

    private void Draw()
    {
        if (screen == null)
        {
            return;
        }
        float t = Time.unscaledTime;
        // In the editor, before any answer: how the board will look.
        bool preview = !Application.isPlaying && state == null;
        string question = preview ? "THIS WEEK'S QUESTION GOES HERE" : Clean(state != null ? state.question : "");
        string choice = pending != null ? pending : (state != null ? (state.mine ?? "") : "");
        bool voted = choice != "";
        int yes = 0;
        int no = 0;
        bool live;
        string sub;
        string small = "";
        if (preview)
        {
            live = true;
            sub = "VOTE TO SEE THE RESULTS";
        }
        else
        {
            live = state != null && state.poll != 0 && problem == null;
            if (state != null)
            {
                yes = state.yes;
                no = state.no;
            }
            if (problem == "OFFLINE")
            {
                question = "CONNECT TO VOTE";
                sub = "YOU'RE OFFLINE";
            }
            else if (problem == "NOT ON YET")
            {
                question = "THE POLL ISN'T ON YET";
                sub = "COME BACK SOON";
            }
            else if (problem != null)
            {
                question = "CAN'T REACH THE POLL";
                sub = "TRYING AGAIN SOON";
            }
            else if (state == null)
            {
                question = "LOADING...";
                sub = "";
            }
            else if (state.poll == 0)
            {
                question = "NO QUESTION RIGHT NOW";
                sub = state.next > 0 ? "NEXT ONE IN " + Left(SecondsLeft(state.next)) : "CHECK BACK LATER";
            }
            else
            {
                if (voted)
                {
                    int votes = yes + no;
                    sub = Count(votes) + (votes == 1 ? " VOTE" : " VOTES");
                }
                else
                {
                    sub = "VOTE TO SEE THE RESULTS";
                }
                small = "NEW QUESTION IN " + Left(SecondsLeft(state.ends));
            }
        }
        if (notice != null && t < noticeUntil && live)
        {
            sub = notice;
        }
        string yesLabel;
        string noLabel;
        if (voted)
        {
            yesLabel = "YES " + Pct(yes, yes + no).ToString() + "%";
            noLabel = "NO " + Pct(no, yes + no).ToString() + "%";
        }
        else
        {
            yesLabel = "YES";
            noLabel = "NO";
        }
        // Everything drawn, as one text: nothing changed, nothing drawn.
        string key = string.Concat(new string[]
        {
            question, "|", sub, "|", small, "|", yesLabel, noLabel, "|", choice, live.ToString(),
            t < downUntil ? downOn : ""
        });
        if (key == drawn)
        {
            return;
        }
        drawn = key;
        if (tex == null)
        {
            tex = new Texture2D(W, H, TextureFormat.RGBA32, false);
            tex.filterMode = FilterMode.Point;
            tex.wrapMode = TextureWrapMode.Clamp;
            tex.hideFlags = HideFlags.HideAndDontSave;
            tex.name = "GillaPoll";
            px = new Color32[W * H];
        }
        GillaBoardLook.Clear(px, W, H);
        GillaBoardLook.Frame(px, W, H, 3);
        int titleScale = title == null || title.Measure("GILLA POLL", 3) <= 408 ? 3 : 2;
        Line(title, 224, 10, "GILLA POLL", titleScale, GillaBoardLook.White);
        GillaBoardLook.Rule(px, W, H, 12, 435, 42);

        // The question, as big as fits over the buttons (or the whole middle without them).
        bool buttons = live && problem == null;
        int room = buttons ? 81 : 90;
        int scale = 3;
        List<string> lines;
        while (true)
        {
            lines = Wrap(question, scale, 408);
            if (LineH(scale) * lines.Count <= room)
            {
                break;
            }
            if (scale-- <= 1)
            {
                scale = 1;
                break;
            }
        }
        int lineH = LineH(scale);
        int shownLines = Mathf.Min(lines.Count, Mathf.Max(room / lineH, 1));
        int top = (buttons ? 50 : 56) + Mathf.Max((room - lineH * shownLines) / 2, 0);
        for (int i = 0; i < shownLines; i++)
        {
            Line(text, 224, top + i * lineH, lines[i], scale, buttons ? GillaBoardLook.White : GillaBoardLook.Soft);
        }

        int subY = 160;
        if (live)
        {
            bool down = t < downUntil;
            Button(YesButton, yesLabel, !voted || choice == "yes", down && downOn == "yes");
            Button(NoButton, noLabel, !voted || choice == "no", down && downOn == "no");
            subY = 187;
        }
        int subScale = Measure(sub, 2) < 409 ? 2 : 1;
        Line(text, 224, subY, sub, subScale, sub == notice ? GillaBoardLook.White : GillaBoardLook.Soft);
        if (small != "")
        {
            Line(text, 224, 207, small, 1, GillaBoardLook.Dim);
        }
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

    // A rounded button: white when lit (grey while pressed), dark grey otherwise, its label as big as fits.
    private void Button(RectInt r, string label, bool lit, bool down)
    {
        Color32 c = lit ? (down ? GillaBoardLook.Dots : GillaBoardLook.Solid) : GillaBoardLook.Edge;
        PixelFont.Fill(px, W, H, r.x + 3, r.y, r.width - 6, r.height, c);
        PixelFont.Fill(px, W, H, r.x, r.y + 3, r.width, r.height - 6, c);
        PixelFont.Fill(px, W, H, r.x + 1, r.y + 1, r.width - 2, r.height - 2, c);
        int scale = 3;
        if (Measure(label, 3) > r.width - 14)
        {
            scale = Measure(label, 2) <= r.width - 10 ? 2 : 1;
        }
        Line(text, r.x + r.width / 2, r.y + (r.height - Cap * scale) / 2, label, scale, lit ? Ink : GillaBoardLook.Soft);
    }

    private int Cap
    {
        get { return text != null ? text.cap : 7; }
    }

    private int LineH(int scale)
    {
        return (text != null ? text.cap + 2 : 9) * scale + 2;
    }

    private int Measure(string s, int scale)
    {
        return text != null ? text.Measure(s, scale) : PixelFont.Measure(s, scale);
    }

    // Words to lines no wider than width; a word too wide on its own is cut.
    private List<string> Wrap(string s, int scale, int width)
    {
        List<string> lines = new List<string>();
        string[] words = s.Split(' ');
        string cur = "";
        for (int i = 0; i < words.Length; i++)
        {
            string w = words[i];
            if (w.Length == 0)
            {
                continue;
            }
            while (Measure(w, scale) > width && w.Length >= 2)
            {
                int cut = w.Length;
                while (true)
                {
                    if (cut < 3)
                    {
                        cut = 1;
                        break;
                    }
                    cut--;
                    if (Measure(w.Substring(0, cut), scale) <= width)
                    {
                        break;
                    }
                }
                if (cur.Length >= 1)
                {
                    lines.Add(cur);
                    cur = "";
                }
                lines.Add(w.Substring(0, cut));
                w = w.Substring(cut);
            }
            string test = cur.Length == 0 ? w : cur + " " + w;
            if (Measure(test, scale) <= width)
            {
                cur = test;
            }
            else
            {
                lines.Add(cur);
                cur = w;
            }
        }
        if (cur.Length >= 1)
        {
            lines.Add(cur);
        }
        return lines;
    }

    // The paste's text as the board can show it: capitals, plain ASCII (curly quotes and dashes made
    // plain), one space between words.
    private static string Clean(string s)
    {
        if (string.IsNullOrEmpty(s))
        {
            return "";
        }
        StringBuilder sb = new StringBuilder(s.Length);
        string up = s.ToUpperInvariant();
        for (int i = 0; i < up.Length; i++)
        {
            char c = up[i];
            switch (c)
            {
                case '\u2013':
                case '\u2014':
                    sb.Append('-');
                    continue;
                case '\u2018':
                case '\u2019':
                    sb.Append('\'');
                    continue;
                case '\u201C':
                case '\u201D':
                    sb.Append('"');
                    continue;
            }
            if (char.IsWhiteSpace(c))
            {
                c = ' ';
            }
            if (c >= ' ' && c <= '~')
            {
                sb.Append(c);
            }
        }
        return Regex.Replace(sb.ToString(), " {2,}", " ").Trim();
    }

    private static int Pct(int n, int total)
    {
        if (total < 1)
        {
            return 0;
        }
        return (int)Math.Round((double)(n * 100f / total));
    }

    private static string Count(int n)
    {
        return n.ToString("N0", CultureInfo.InvariantCulture);
    }

    private static string Left(float seconds)
    {
        if (seconds < 60f)
        {
            return "UNDER A MINUTE";
        }
        int mins = (int)Math.Floor(seconds / 60f);
        int hours = mins / 60;
        int days = mins / 1440;
        if (mins > 1439)
        {
            return days.ToString() + "D " + (hours % 24).ToString() + "H";
        }
        if (mins > 59)
        {
            return hours.ToString() + "H " + (mins % 60).ToString() + "M";
        }
        return mins.ToString() + "M";
    }

    // Centred on x.
    private void Line(ScreenFont font, int x, int y, string line, int scale, Color32[] colours)
    {
        if (string.IsNullOrEmpty(line))
        {
            return;
        }
        if (font != null)
        {
            ScreenFont.Style style = new ScreenFont.Style { scale = scale, colours = colours };
            font.DrawCentred(px, W, H, x, y, line, in style);
            return;
        }
        int w = PixelFont.Measure(line, scale);
        PixelFont.Draw(px, W, H, x - w / 2, y, line, colours[0], scale);
    }
}
