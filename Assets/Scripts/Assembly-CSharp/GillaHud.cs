// ORIGINAL PROJECT ATTRIBUTION
// Project made by Tdiz (https://github.com/Tdiz-1). This notice must not be removed.
// Please preserve the original developer credits and attribution.
// This project contains substantial restoration, development,
// optimization, and implementation work by the credited developer.
// Future modifications and contributions should retain existing
// attribution and acknowledge the original work.

// Rebuilt from the decompiled build (IL2CPP ISIL / ARM64 of GillaHud), not the original source.
// The head-locked card: a big line and a small one, queued, faded in and out on a quad in front of the
// camera. Drawn into a 320x80 texture with the screen fonts (PixelFont when a font is missing).
using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.Rendering;
using Fusion;

public partial class GillaHud : MonoBehaviour
{
    private class Message
    {
        public string top;
        public string bottom;
        public Color32[] topColours;
        public Color32[] bottomColours;
        // One of the hunt's (its clock, your part): let go of when you're out of the hunt.
        public bool hunt;
        // A goal line (Goal): a newer goal replaces it, EndGoals clears it.
        public bool goal;
        // How long it's up (s).
        public float lasts = ShowFor;
    }

    private struct Clock
    {
        public int key;
        public int bucket;
        public bool on;
    }

    // Which colour a goal's big line is.
    public enum Side
    {
        Runner = 0,
        Danger = 1,
        Won = 2,
        Plain = 3
    }

    public const int W = 320;
    public const int H = 80;
    public const float Ahead = 1.1f;
    public const float Below = 0.2f;
    public const float Wide = 0.6f;
    public const float ShowFor = 3f;
    public const float FadeIn = 0.2f;
    public const float FadeOut = 0.5f;
    public const float Every = 30f;

    [Tooltip("Gilla/Hud: drawn over everything, faded by _Alpha.")]
    public Material material;
    [Tooltip("Assets/Gilla/Fonts: the big line's (PixelOperatorHB8), the small one's (GillaLCD).")]
    public TextAsset titleFont;
    [Tooltip("Assets/Gilla/Fonts: the big line's (PixelOperatorHB8), the small one's (GillaLCD).")]
    public TextAsset textFont;

    private static readonly Color32[] Gold = new Color32[] { new Color32(255, 240, 170, 255), new Color32(230, 170, 50, 255) };
    private static readonly Color32[] Lime = new Color32[] { new Color32(140, 255, 110, 255), new Color32(40, 215, 40, 255) };
    private static readonly Color32[] Milk = new Color32[] { new Color32(255, 255, 255, 255), new Color32(235, 225, 230, 255) };
    private static readonly Color32[] Red = new Color32[] { new Color32(255, 130, 110, 255), new Color32(235, 50, 40, 255) };
    private static readonly Color32[] Blue = new Color32[] { new Color32(150, 210, 255, 255), new Color32(50, 130, 255, 255) };
    private static readonly Color32[] Grey = new Color32[] { new Color32(200, 198, 205, 255), new Color32(160, 158, 165, 255) };
    private static readonly int BaseMap = Shader.PropertyToID("_BaseMap");
    private static readonly int Alpha = Shader.PropertyToID("_Alpha");

    private readonly Queue<Message> waiting = new Queue<Message>();
    private Message current;
    private float shownAt;
    private Renderer picture;
    private Texture2D tex;
    private Color32[] px;
    private MaterialPropertyBlock block;
    private ScreenFont title;
    private ScreenFont text;
    private bool[] questDone;
    private float nextQuestLook;
    private Clock hunt;
    private Clock race;
    // Whether you were in the hunt last look (out of it now: its lines go).
    private bool following;
    // MIMIC: the round you were told in, the next reminder, and whether you'd turned into the monster.
    private int mimicRound = -1;
    private float mimicNext;
    private bool mimicWasMonster;

    public static GillaHud Instance { get; private set; }

    private static Color32 C(byte r, byte g, byte b)
    {
        return new Color32(r, g, b, 255);
    }

    public Renderer Picture { get { return picture; } }

    public string Showing
    {
        get
        {
            if (current != null)
            {
                return current.top + " / " + current.bottom;
            }
            return null;
        }
    }

    // The last thing queued ("top / bottom").
    public string Last { get; private set; }

    // Says what was queued ("top / bottom").
    public event Action<string> Said;

    public float Shown { get; private set; }

    private void Awake()
    {
        if (!Application.isPlaying) return;
        if (transform.parent != null)
        {
            transform.SetParent(null, true);
        }
    }

    private void OnEnable()
    {
        Instance = this;
        GillaLevel.Gained += OnGained;
        GillaQuests.Claimed += QuestClaimed;
    }

    private void OnDisable()
    {
        GillaLevel.Gained -= OnGained;
        GillaQuests.Claimed -= QuestClaimed;
        if (Instance == this)
        {
            Instance = null;
        }
    }

    private void OnDestroy()
    {
        if (picture != null)
        {
            Destroy(picture.gameObject);
        }
        if (tex != null)
        {
            Destroy(tex);
        }
    }

    private void OnGained(int amount, int levelsUp)
    {
        string top = "+" + amount.ToString() + " XP";
        string level = GillaLevel.Level.ToString();
        if (levelsUp < 1)
        {
            Show(top, "LEVEL " + level, Gold, Grey, false, 3f);
        }
        else
        {
            Show(top, "LEVEL " + level + "!", Gold, Lime, false, 3f);
        }
    }

    // A quest claimed at the board: its coins, its XP (and the level, if it made one), one card.
    public void QuestClaimed(int coins, int xp, int levelsUp)
    {
        string top = "+" + coins.ToString() + " COINS";
        if (levelsUp < 1)
        {
            Show(top, "+" + xp.ToString() + " XP   QUEST CLAIMED", Gold, Grey, false, 3f);
        }
        else
        {
            Show(top, string.Concat(new string[] { "+", xp.ToString(), " XP   LEVEL ", GillaLevel.Level.ToString(), "!" }), Gold, Lime, false, 3f);
        }
    }

    // A present (the advent calendar's door): gold, and green under it when it made a level.
    public void Gift(string top, string bottom, bool levelUp = false)
    {
        Show(top, bottom, Gold, levelUp ? Lime : Milk, false, 3f);
    }

    public void Show(string top, string bottom)
    {
        Show(top, bottom, Milk, Grey, false, 3f);
    }

    // Something that has to be seen: red over white.
    public void Alert(string top, string bottom, float lasts = 3f)
    {
        Show(top, bottom, Red, Milk, false, lasts);
    }

    // White on white, up for `lasts` s.
    public void Note(string top, string bottom, float lasts = 3f)
    {
        Show(top, bottom, Milk, Milk, false, lasts);
    }

    // A goal line: replaces the goals waiting. then: after the goals waiting (and before the rest);
    // else at the front, the line up now (if it isn't a goal) going back into the queue.
    public void Goal(string top, string bottom, Side side, float lasts = 3f, bool then = false)
    {
        Message m = new Message();
        m.top = top;
        m.bottom = bottom;
        switch (side)
        {
            case Side.Runner: m.topColours = Blue; break;
            case Side.Danger: m.topColours = Red; break;
            case Side.Won: m.topColours = Gold; break;
            default: m.topColours = Milk; break;
        }
        m.bottomColours = Milk;
        m.goal = true;
        m.lasts = lasts < 0.7f ? 0.7f : lasts;

        Message[] was = waiting.ToArray();
        waiting.Clear();
        if (then)
        {
            for (int i = 0; i < was.Length; i++)
            {
                if (was[i].goal) waiting.Enqueue(was[i]);
            }
            waiting.Enqueue(m);
        }
        else
        {
            waiting.Enqueue(m);
            if (current != null)
            {
                if (!current.goal) waiting.Enqueue(current);
                current = null;
            }
        }
        for (int i = 0; i < was.Length; i++)
        {
            if (!was[i].goal) waiting.Enqueue(was[i]);
        }

        Last = top + " / " + bottom;
        Action<string> said = Said;
        if (said != null) said(Last);
    }

    // The goals go: the waiting ones dropped, one that's up fades now.
    public void EndGoals()
    {
        Message[] was = waiting.ToArray();
        waiting.Clear();
        for (int i = 0; i < was.Length; i++)
        {
            if (!was[i].goal) waiting.Enqueue(was[i]);
        }
        if (current != null && current.goal)
        {
            float from = Time.unscaledTime - (current.lasts + Shown * -0.5f);
            shownAt = shownAt < from ? shownAt : from;
        }
    }

    private void Show(string top, string bottom, Color32[] topColours, Color32[] bottomColours, bool hunt = false, float lasts = 3f)
    {
        if (waiting.Count >= 3)
        {
            waiting.Dequeue();
        }
        Message m = new Message();
        m.top = top;
        m.bottom = bottom;
        m.topColours = topColours;
        m.bottomColours = bottomColours;
        m.hunt = hunt;
        m.lasts = lasts < 0.7f ? 0.7f : lasts;
        waiting.Enqueue(m);
        Last = top + " / " + bottom;
        Action<string> said = Said;
        if (said != null) said(Last);
    }

    public void Clear()
    {
        waiting.Clear();
        current = null;
        race = default(Clock);
        hunt = default(Clock);
        Shown = 0f;
        following = false;
        if (picture != null)
        {
            picture.enabled = false;
        }
    }

    private void Update()
    {
        if (!Application.isPlaying) return;
        if (picture == null && !Attach()) return;
        LookAtQuests();
        LookAtClocks();
        if (current == null)
        {
            if (waiting.Count > 0)
            {
                current = waiting.Dequeue();
                shownAt = Time.unscaledTime;
                Draw(current);
            }
            if (current == null)
            {
                if (picture.enabled)
                {
                    picture.enabled = false;
                }
                Shown = 0f;
                return;
            }
        }

        float t = Time.unscaledTime - shownAt;
        float lasts = current.lasts;
        if (t >= lasts)
        {
            current = null;
            Shown = 0f;
            picture.enabled = false;
            return;
        }
        Shown = Mathf.Clamp01(Mathf.Min(t / FadeIn, (lasts - t) * 2f));
        picture.enabled = true;
        picture.GetPropertyBlock(block);
        block.SetTexture(BaseMap, tex);
        block.SetFloat(Alpha, Shown);
        picture.SetPropertyBlock(block);
    }

    private bool Attach()
    {
        Camera cam = Camera.main;
        if (cam == null) return false;
        if (material == null) return false;

        GameObject go = GameObject.CreatePrimitive(PrimitiveType.Quad);
        go.name = "GillaHudPicture";
        Destroy(go.GetComponent<Collider>());
        go.transform.SetParent(cam.transform, false);
        go.transform.localPosition = new Vector3(0f, -Below, Ahead);
        go.transform.localRotation = Quaternion.LookRotation(new Vector3(0f, -Below, Ahead), Vector3.up);
        go.transform.localScale = new Vector3(Wide, 0.15f, 1f);
        picture = go.GetComponent<Renderer>();
        GillaLivCamera.Pin(picture);
        picture.sharedMaterial = material;
        picture.shadowCastingMode = ShadowCastingMode.Off;
        picture.receiveShadows = false;
        picture.enabled = false;
        block = new MaterialPropertyBlock();
        Texture2D t = new Texture2D(W, H, TextureFormat.RGBA32, false);
        t.filterMode = FilterMode.Point;
        t.wrapMode = TextureWrapMode.Clamp;
        t.name = "GillaHud";
        tex = t;
        px = new Color32[W * H];
        title = titleFont != null ? new ScreenFont(titleFont.text) : null;
        text = textFont != null ? new ScreenFont(textFont.text) : null;
        return true;
    }

    private void LookAtQuests()
    {
        if (Time.unscaledTime < nextQuestLook) return;
        nextQuestLook = Time.unscaledTime + 0.5f;
        bool[] before = questDone;
        if (before == null)
        {
            questDone = new bool[3];
        }
        for (int i = 0; i < 3; i++)
        {
            bool done = GillaQuests.DoneAt(i) && !GillaQuests.ClaimedAt(i);
            if (done && before != null && !questDone[i])
            {
                int xp = GillaLevel.ForYou(GillaQuests.QuestAt(i).xp);
                Show("QUEST DONE", string.Concat(new string[] { "+", 50.ToString(), " COINS +", xp.ToString(), " XP - CLAIM AT QUEST BOARD" }), Lime, Gold, false, 3f);
            }
            questDone[i] = done;
        }
    }

    private void LookAtClocks()
    {
        byte role = 0;
        GillaModeRound round = GillaModeRound.Current;
        if (GillaMapVote.InHunt && round != null && round.Runner != null
            && round.Players.TryGet(round.Runner.LocalPlayer, out role) && (role | 2) == 3)
        {
            following = true;
            byte mode = round.Mode;
            bool noTime = round.AnnouncerOff;
            int key = round.Round;
            float left = round.HuntEnds - round.Now;
            int part;
            if (role == GillaModeRound.Hunter)
            {
                if (mode == GillaModeRound.Mimic) part = MonsterPlayer.IsMonster ? 1 : 4;
                else part = round.StartMonsters > 1 ? 3 : 1;
            }
            else
            {
                part = mode == GillaModeRound.Mimic ? 5 : 2;
            }
            TimeLeft(false, key, left, part, noTime);
            if (mode == GillaModeRound.Mimic && role == GillaModeRound.Hunter)
            {
                Mimic(round, noTime);
            }
        }
        else
        {
            hunt.on = false;
            if (following) LetGoOfHunt();
        }

        GillaSplashGame game = GillaSplashGame.Current;
        // RECOVERY: unsure — the build checks the object with an unnamed helper (0x314F384); read as IsValid.
        if (game != null && game.Object != null && game.Object.Runner && game.Object.IsValid
            && game.Phase == 2 && game.Runner != null
            && game.Players.TryGet(game.Runner.LocalPlayer, out role) && role == 1)
        {
            TimeLeft(true, game.Starts, game.PhaseEnds - game.Now, 0, false);
            return;
        }
        race.on = false;
    }

    // Out of the hunt: its waiting lines go, and one that's up fades now.
    private void LetGoOfHunt()
    {
        following = false;
        if (waiting.Any(m => m.hunt))
        {
            Message[] keep = waiting.Where(m => !m.hunt).ToArray();
            waiting.Clear();
            for (int i = 0; i < keep.Length; i++) waiting.Enqueue(keep[i]);
        }
        if (current != null && current.hunt)
        {
            float from = Time.unscaledTime - (Shown * -0.5f + 3f);
            shownAt = shownAt < from ? shownAt : from;
        }
    }

    // The hunt's (or the race's) clock. role: 0 none (the time only), 1 the monster, 2 a survivor,
    // 3 a monster of several, 4 the shapeshifter (hidden), 5 a survivor in a shapeshifter round.
    // noTime: the server panel's ANNOUNCER OFF (no time said).
    public void TimeLeft(bool isRace, int key, float left, int role = 0, bool noTime = false)
    {
        float clamped = left < 0f ? 0f : left;
        int bucket = (int)Math.Ceiling(clamped / Every);
        string bottom = isRace ? "LEFT TO REACH THE END" : "LEFT IN THE HUNT";
        Clock clock = isRace ? race : hunt;
        if (clock.on && clock.key == key)
        {
            if (bucket >= 1 && bucket < clock.bucket && !noTime)
            {
                string at = Minutes(bucket * 30);
                Show(at, bottom, bucket == 1 ? Red : Milk, Grey, !isRace, 3f);
            }
            clock.bucket = bucket;
            Keep(isRace, clock);
            return;
        }
        clock.key = key;
        clock.bucket = bucket;
        clock.on = true;
        Keep(isRace, clock);

        if (role == 4 && !isRace)
        {
            Show("SHAPESHIFTER", MimicBottom, Red, Grey, true, 3f);
            return;
        }
        if (role != 0 && !isRace)
        {
            string top = role == 1 ? "YOU ARE THE MONSTER" : (role == 3 ? "YOU ARE A MONSTER" : "YOU ARE THE SURVIVOR");
            string first = role == 5 ? "ONE OF YOU IS THE SHAPESHIFTER. " : "";
            string rest = "";
            if (!noTime)
            {
                string time = left > 1f ? Minutes((int)Math.Ceiling(left)) + " " : "";
                rest = time + bottom;
            }
            Show(top, first + rest, role == 2 || role == 5 ? Blue : Red, Grey, !isRace, 3f);
            return;
        }
        if (left <= 1f || noTime) return;
        string m = Minutes((int)Math.Ceiling(left));
        Show(m, bottom, left <= 30f ? Red : Milk, Grey, !isRace, 3f);
    }

    // The build writes the clock in place (a ref to race or hunt).
    private void Keep(bool isRace, Clock clock)
    {
        if (isRace) race = clock;
        else hunt = clock;
    }

    private static string Minutes(int seconds)
    {
        return (seconds / 60).ToString() + ":" + (seconds % 60).ToString("00");
    }

    // MIMIC, hidden as an ape: how to turn into the monster.
    public static string MimicBottom
    {
        get { return "THAT'S YOU. PRESS " + GillaMapVote.MimicButtonName + " TO BECOME THE MONSTER"; }
    }

    // MIMIC, the monster: how to turn back.
    public static string MimicBack
    {
        get { return "PRESS " + GillaMapVote.MimicButtonName + " TO TURN BACK"; }
    }

    // MIMIC: you're the shapeshifter. Told on turning into the monster, and on hiding (and reminded
    // every 20 s while you stay hidden).
    private void Mimic(GillaModeRound round, bool noTime = false)
    {
        float now = Time.unscaledTime;
        if (mimicRound != round.Round)
        {
            mimicRound = round.Round;
            mimicWasMonster = false;
            mimicNext = now + 20f;
        }
        bool monster = MonsterPlayer.IsMonster;
        if (mimicWasMonster == monster)
        {
            if (monster || now < mimicNext) return;
        }
        else
        {
            mimicWasMonster = monster;
            if (monster)
            {
                float left = round.HuntEnds - round.Now;
                string back = MimicBack;
                string tail = !noTime && left > 1f ? ". " + Minutes((int)Math.Ceiling(left)) + " LEFT IN THE HUNT" : "";
                Show("YOU ARE THE MONSTER", back + tail, Red, Grey, true, 3f);
                return;
            }
            mimicNext = now;
        }
        mimicNext = now + 20f;
        Show("SHAPESHIFTER", MimicBottom, Red, Grey, true, 3f);
    }

    private void Draw(Message m)
    {
        for (int i = 0; i < px.Length; i++)
        {
            px[i] = default(Color32);
        }
        int full = Measure(title, m.top, 3);
        int titleScale = full < 289 ? 3 : 2;
        // The small line: up to two lines at 2x; still too long, up to three at 1x.
        int small = 2;
        bool cut;
        List<string> lines = Wrap(m.bottom, 288, 2, 2, out cut);
        if (cut)
        {
            small = 1;
            lines = Wrap(m.bottom, 296, 3, 1, out cut);
        }
        int[] ys;
        if (small == 2)
        {
            ys = lines.Count == 1 ? new int[] { 50 } : new int[] { 37, 55 };
        }
        else if (lines.Count == 1)
        {
            ys = new int[] { 53 };
        }
        else if (lines.Count == 2)
        {
            ys = new int[] { 45, 56 };
        }
        else
        {
            ys = new int[] { 40, 51, 62 };
        }
        int titleWidth = Measure(title, m.top, titleScale);
        int textWidth = lines.Max(l => Measure(text, l, small));
        int width = (titleWidth > textWidth ? titleWidth : textWidth) + 28;
        if (width >= 316) width = 316;
        PixelFont.Fill(px, W, H, (W - width) / 2, 3, width, 74, new Color32(4, 4, 8, 228));

        ScreenFont.Style topStyle = new ScreenFont.Style();
        topStyle.scale = titleScale;
        topStyle.slant = 0.25f;
        topStyle.colours = m.topColours;
        topStyle.shadow = new Color32(10, 10, 14, 255);
        Line(title, 160, full < 289 ? 7 : 13, m.top, topStyle);

        for (int i = 0; i < lines.Count; i++)
        {
            int y = ys[i];
            ScreenFont.Style style = new ScreenFont.Style();
            style.scale = small;
            style.colours = m.bottomColours;
            style.shadow = new Color32(10, 10, 14, 255);
            Line(text, 160, y, lines[i], style);
        }

        tex.SetPixels32(px);
        tex.Apply(false);
    }

    private static int Measure(ScreenFont font, string s, int scale)
    {
        if (font != null)
        {
            return font.Measure(s, scale);
        }
        return PixelFont.Measure(s, scale);
    }

    // s broken into at most `most` lines no wider than `wide` px at `scale`: at spaces and at "\n"; a word
    // too long for a line is split over lines. cut: it didn't all fit (its last line then ends in "...").
    private List<string> Wrap(string s, int wide, int most, int scale, out bool cut)
    {
        cut = false;
        List<string> lines = new List<string>();
        string line = "";
        string[] words = (s ?? "").Replace("\n", " \n ").Split(new char[] { ' ' }, StringSplitOptions.RemoveEmptyEntries);
        for (int i = 0; i < words.Length; i++)
        {
            string word = words[i];
            if (word == "\n")
            {
                if (line.Length >= 1) lines.Add(line);
                line = "";
                continue;
            }
            while (word.Length >= 1)
            {
                string tried = line.Length == 0 ? word : line + " " + word;
                if (Measure(text, tried, scale) <= wide)
                {
                    line = tried;
                    break;
                }
                if (line.Length > 0)
                {
                    lines.Add(line);
                    line = "";
                    continue;
                }
                // a word wider than a line by itself: as much as fits, the rest on the next
                int n = 1;
                while (n < word.Length && Measure(text, word.Substring(0, n + 1), scale) <= wide)
                {
                    n++;
                }
                lines.Add(word.Substring(0, n));
                word = word.Substring(n);
            }
        }
        if (line.Length >= 1) lines.Add(line);
        if (lines.Count == 0) lines.Add("");
        if (lines.Count > most)
        {
            cut = true;
            lines = lines.GetRange(0, most);
            string last = lines[most - 1];
            while (last.Length >= 1 && Measure(text, last + "...", scale) > wide)
            {
                last = last.Substring(0, last.Length - 1).TrimEnd();
            }
            lines[most - 1] = last + "...";
        }
        return lines;
    }

    private void Line(ScreenFont font, int x, int y, string line, ScreenFont.Style style)
    {
        if (font != null)
        {
            font.DrawCentred(px, W, H, x, y, line, in style);
            return;
        }
        int scale = style.scale > 1 ? style.scale : 1;
        int width = PixelFont.Measure(line, scale);
        PixelFont.Draw(px, W, H, x - width / 2, y, line, style.colours[0], scale);
    }
}
