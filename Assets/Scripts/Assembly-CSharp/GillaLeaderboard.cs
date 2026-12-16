// ORIGINAL PROJECT ATTRIBUTION
// Please preserve the original developer credits and attribution.
// This project contains substantial restoration, development,
// optimization, and implementation work by the credited developer.
// Future modifications and contributions should retain existing
// attribution and acknowledge the original work.

// Reconstructed from the IL2CPP build (decompiled, not the original source), updated to the shipped build's
// layout: the board has pages now (LOBBY, FRIENDS, PENDING, BLOCKED, NOTIFS). LOBBY is the old leaderboard
// (who's in the room, by level, MUTE and REPORT beside each row); on every page the two friends keys nearest
// the screen act on their row when held (ADD / ACCEPT / JOIN on the left, BLOCK / UNBLOCK / UNADD / DECLINE /
// CANCEL on the right: the key's own "Label X" child shows which). The friends lists come from GillaFriends.
// The sandbox's board (sandbox) shows on its LOBBY page what each has killed as a monster in place of their level
// (the user, 2026-12-16): dummies and players, two columns headed DUMMIES and PLAYERS, most players killed first
// (GillaMonsterKills; sent with the level: NetworkApe.DummiesKilled / PlayersKilled).
using System;
using System.Collections.Generic;
using System.Text;
using UnityEngine;

[ExecuteAlways]
public class GillaLeaderboard : MonoBehaviour
{
    public enum Page
    {
        Lobby,
        Friends,
        Pending,
        Blocked,
        News
    }

    public struct Row
    {
        public string name;
        public string id;
        public string uid;
        public int level;
        // what they've killed as a monster (the sandbox's board shows these)
        public int dummies;
        public int players;
        public Color32 colour;
        public bool you;
    }

    private struct Entry
    {
        public string id;
        public string name;
        public string info;
        public string left;
        public string right;
        public Color32 colour;
        public int level;
        public int dummies;
        public int players;
        public bool you;
        public bool dim;
        public bool muted;
        public GillaFriends.Friend friend;
    }

    public const int Rows = 10;
    public const int W = 320;
    public const int H = 240;
    public const int RowTop = 38;
    public const int RowStep = 18;
    // The sandbox's kill columns: where their numbers (and their headings over them) end on the right.
    public const int DummiesRight = 208;
    public const int PlayersRight = 256;
    private const float HoldFor = 0.6f;
    private const float SayFor = 5f;

    public static readonly string[] Reasons = new string[] { "HATE SPEECH", "CHEATING", "TOXIC BEHAVIOUR" };
    // The page keys' words, in pageKeys' order, and each page's title.
    public static readonly string[] Keys = new string[] { "LOBBY", "FRIENDS", "PENDING", "BLOCKED", "NOTIFS" };
    public static readonly string[] Titles = new string[] { "Leaderboard", "Friends", "Pending", "Blocked", "Notifications" };
    // What the friends keys can say: each key has a "Label X" child for every word on its side.
    public static readonly string[] LeftWords = new string[] { "ADD", "ACCEPT", "JOIN" };
    public static readonly string[] RightWords = new string[] { "BLOCK", "UNBLOCK", "UNADD", "DECLINE", "CANCEL" };

    [Tooltip("The screen: a quad, its front -Z.")]
    public Renderer screen;
    [Tooltip("The friends keys, the two beside each row nearest the screen, top to bottom. Each has a label for every word it can say (children \"Label ADD\" and so on): the row's is shown.")]
    public PressKey[] leftKeys = new PressKey[0];
    [Tooltip("The friends keys, the two beside each row nearest the screen, top to bottom. Each has a label for every word it can say (children \"Label ADD\" and so on): the row's is shown.")]
    public PressKey[] rightKeys = new PressKey[0];
    [Tooltip("MUTE and REPORT, one of each level with each row on the LOBBY page, beyond the friends keys, top to bottom.")]
    public PressKey[] muteKeys = new PressKey[0];
    [Tooltip("MUTE and REPORT, one of each level with each row on the LOBBY page, beyond the friends keys, top to bottom.")]
    public PressKey[] reportKeys = new PressKey[0];
    [Tooltip("Under the screen: HATE, CHEAT, TOXIC, CANCEL.")]
    public PressKey[] reasonKeys = new PressKey[0];
    [Tooltip("The reasons' keys and what they sit on: only out once REPORT's been pressed on someone (the user, 2026-11-04: \"make sure the report options only pop up if someone has reported a player\").")]
    public GameObject reasonPanel;
    [Tooltip("Under the screen: LOBBY, FRIENDS, PENDING, BLOCKED, NOTIFS.")]
    public PressKey[] pageKeys = new PressKey[0];
    [Tooltip("Under the screen beside them: puts you offline to your friends, and back.")]
    public PressKey offlineKey;
    [Tooltip("The page keys and OFFLINE and what they sit on: put away while the report's reasons are out, where they are.")]
    public GameObject pagePanel;
    [Tooltip("The sandbox room's board (the newer build's): its LOBBY page is headed Sandbox, for who's in the sandbox with you.")]
    public bool sandbox;
    [Tooltip("Assets/Gilla/Fonts: the title's (PixelOperatorHB8), and everything else's (GillaLCD).")]
    public TextAsset titleFont;
    [Tooltip("Assets/Gilla/Fonts: the title's (PixelOperatorHB8), and everything else's (GillaLCD).")]
    public TextAsset textFont;
    public AudioClip sentSound;
    public AudioClip nopeSound;
    [Tooltip("A friends key done (ADD and so on), and a page turned.")]
    public AudioClip doneSound;
    [Tooltip("A friends key done (ADD and so on), and a page turned.")]
    public AudioClip pageSound;
    [Tooltip("The wheel beside the screen that scrolls it, a row a step (ScrollDrum). None: the first Rows rows only.")]
    public ScrollDrum drum;
    [Tooltip("How near it (m) you have to be for it to count as in front of you: your friends lists are asked for often then (GillaFriends.Watched).")]
    public float watchFrom = 6f;
    public Page page;

    // For tests and screenshots: the lobby's rows in place of the room's.
    public static List<Row> Preview;
    // For screenshots: every key out, whatever its row.
    public static bool ShotKeys;
    // A report with the reported player's voice (the last seconds of it), if this build can send one: (who, reason,
    // comment, done(ok, why)) returns whether it's being sent. GillaVoiceReports.Report: the report goes with a
    // summary of their voice (the clip stays on the headset); null (tests): reports go without the voice.
    public static Func<Row, int, string, Action<bool, string>, bool> SendVoice = GillaVoiceReports.Report;
    private static readonly int BaseMap = Shader.PropertyToID("_BaseMap");
    // The LOBBY page's order: by level; on the sandbox's board, most players killed as a monster, then dummies.
    private static readonly Comparison<Row> ByLevel = (p, q) =>
    {
        if (p.level != q.level) return q.level.CompareTo(p.level);
        return string.CompareOrdinal(p.name, q.name);
    };
    private static readonly Comparison<Row> ByKills = (p, q) =>
    {
        if (p.players != q.players) return q.players.CompareTo(p.players);
        if (p.dummies != q.dummies) return q.dummies.CompareTo(p.dummies);
        return string.CompareOrdinal(p.name, q.name);
    };
    private static readonly HashSet<string> reported = new HashSet<string>();
    private readonly List<Row> rows = new List<Row>();
    private readonly List<Entry> entries = new List<Entry>();
    private Texture2D tex;
    private Color32[] px;
    private MaterialPropertyBlock block;
    private ScreenFont title;
    private ScreenFont text;
    private string shown;
    // The change key's builder, kept (not a new one every quarter second).
    private readonly StringBuilder keyText = new StringBuilder(512);
    // Past this (m), or out of sight and past watchFrom, it isn't refreshed by itself (a key held or the
    // wheel turned still does): nobody can read it then, and it catches up the moment it can be.
    private const float FarFrom = 15f;
    private float nextRefresh;
    private float pickUntil;
    private float saidAt = -999f;
    private Row picking;
    private int chosen = -1;
    private float sendAt = -1f;
    private string said = "";
    private int top;
    // When each friends key went down (left 0..9, right 10..19), or -1; and whether its hold has been done.
    private readonly float[] heldSince = new float[Rows * 2];
    private readonly bool[] spent = new bool[Rows * 2];

    public static string LastReport { get; private set; }

    public int Top { get { return top; } }

    public IReadOnlyList<Row> Shown { get { return rows; } }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void Forget()
    {
        Preview = null;
        LastReport = null;
        ShotKeys = false;
        SendVoice = GillaVoiceReports.Report;
        reported.Clear();
    }

    public static bool Reported(string id)
    {
        if (string.IsNullOrEmpty(id))
        {
            return false;
        }
        return reported.Contains(id);
    }

    private void OnEnable()
    {
        for (int i = 0; i < heldSince.Length; i++)
        {
            heldSince[i] = -1f;
            spent[i] = false;
        }
        Hook(muteKeys, OnMute, true);
        Hook(reportKeys, OnReport, true);
        Hook(reasonKeys, OnReason, true);
        Hook(pageKeys, OnPage, true);
        if (offlineKey != null) offlineKey.Pressed += OnOffline;
        // each board's quarter-second refresh on its own beat, not all of them in the same frame
        nextRefresh = Time.time + (GetInstanceID() & 7) * 0.03f;
        Redraw(true);
    }

    private void OnDisable()
    {
        Hook(muteKeys, OnMute, false);
        Hook(reportKeys, OnReport, false);
        Hook(reasonKeys, OnReason, false);
        Hook(pageKeys, OnPage, false);
        if (offlineKey != null) offlineKey.Pressed -= OnOffline;
    }

    private static void Hook(PressKey[] keys, Action<PressKey> handler, bool on)
    {
        if (keys == null) return;
        for (int i = 0; i < keys.Length; i++)
        {
            PressKey k = keys[i];
            if (k == null) continue;
            if (on) k.Pressed += handler;
            else k.Pressed -= handler;
        }
    }

    private void Update()
    {
        if (!Application.isPlaying)
        {
            return;
        }
        bool go = false;
        if (drum != null)
        {
            int step = drum.Step;
            int max = Mathf.Max(entries.Count - Rows, 0);
            int t = step < 0 ? 0 : Mathf.Min(step, max);
            if (t != top) go = true;
        }
        if (Holds()) go = true;
        if (go || nextRefresh <= Time.time)
        {
            nextRefresh = Time.time + 0.25f;
            if (picking.id != null && pickUntil < Time.time)
            {
                picking = default(Row);
                chosen = -1;
            }
            Camera cam = Camera.main;
            float away = cam != null && screen != null
                ? (cam.transform.position - screen.transform.position).sqrMagnitude
                : 0f;
            if (cam != null && screen != null && away < watchFrom * watchFrom)
            {
                GillaFriends.Watched();
            }
            // only the quarter-second refresh is skipped: far off, or out of sight beyond arm's reach
            bool idle = !go && cam != null && screen != null && away >= watchFrom * watchFrom
                && (away > FarFrom * FarFrom || !screen.isVisible);
            if (!idle)
            {
                Redraw(false);
            }
        }
    }

    public void Refresh()
    {
        Redraw(true);
    }

    private bool Target(PressKey[] keys, PressKey key, out Row row)
    {
        int i = Array.IndexOf(keys, key);
        row = default(Row);
        if (i < 0 || page != Page.Lobby)
        {
            return false;
        }
        int index = top + i;
        if (rows.Count <= index)
        {
            return false;
        }
        if (rows[index].you)
        {
            return false;
        }
        if (string.IsNullOrEmpty(rows[index].id))
        {
            return false;
        }
        row = rows[index];
        return true;
    }

    private void Sound(AudioClip clip, PressKey key, float volume)
    {
        if (clip == null)
        {
            return;
        }
        AudioClip[] clips = new AudioClip[] { clip };
        Vector3 at = key != null ? key.transform.position : transform.position;
        Sfx.Play(clips, at, volume, 0.95f, 1.05f);
    }

    private void OnMute(PressKey key)
    {
        Row row;
        if (Target(muteKeys, key, out row))
        {
            bool muted = GillaMutes.Toggle(row.id);
            Say((muted ? "MUTED " : "YOU CAN HEAR ") + row.name);
            Redraw(false);
        }
        else
        {
            Sound(nopeSound, key, 0.4f);
        }
    }

    // Muted here, by their account or (no account) their voice's user.
    private static bool MutedRow(string id, string uid)
    {
        if (GillaMutes.IsMuted(id))
        {
            return true;
        }
        return !string.IsNullOrEmpty(uid) && GillaMutes.IsMuted(uid);
    }

    private void OnReport(PressKey key)
    {
        Row row;
        if (Target(reportKeys, key, out row))
        {
            if (!Reported(row.id))
            {
                picking = row;
                chosen = -1;
                said = "";
                pickUntil = Time.time + 20f;
                Redraw(false);
                return;
            }
        }
        Sound(nopeSound, key, 0.4f);
    }

    private void OnReason(PressKey key)
    {
        int i = Array.IndexOf(reasonKeys, key);
        if (i < 0 || picking.id == null)
        {
            Sound(nopeSound, key, 0.4f);
            return;
        }
        if (i >= Reasons.Length)
        {
            // CANCEL
            picking = default(Row);
            chosen = -1;
            Redraw(false);
            return;
        }
        chosen = i;
        sendAt = Time.time;
        SendReport(key);
    }

    private void SendReport(PressKey key)
    {
        int i = chosen;
        Row who = picking;
        picking = default(Row);
        chosen = -1;
        sendAt = -1f;
        if (who.id == null || i < 0 || i >= Reasons.Length)
        {
            Redraw(false);
            return;
        }
        reported.Add(who.id);
        NetworkBootstrap boot = NetworkBootstrap.Instance;
        string comment = string.Concat(new string[]
        {
            Reasons[i], " | ", who.name, " reported by ", GillaName.Current, " | room ",
            boot != null ? boot.RoomLabel : "?"
        });
        if (!VoiceReason(i) || !SendWithVoice(who, i, comment))
        {
            PlainReport(who, comment);
        }
        Sound(sentSound, key, 0.8f);
        Say("REPORTED " + who.name + ". THANK YOU");
        Redraw(false);
    }

    // What's said, rather than done: their voice goes with the report where it can.
    public static bool VoiceReason(int i)
    {
        return i == 0 || i == 2;
    }

    private void PlainReport(Row who, string comment)
    {
        LastReport = who.id + " " + comment;
        GillaCloud.Reported(who.id, comment);
        Debug.Log("[Leaderboard] reported " + LastReport);
    }

    private bool SendWithVoice(Row who, int i, string comment)
    {
        if (SendVoice == null)
        {
            return false;
        }
        LastReport = who.id + " " + comment + " | with voice";
        bool sending;
        try
        {
            sending = SendVoice(who, i, comment, (ok, why) =>
            {
                if (ok)
                {
                    Debug.Log("[Leaderboard] reported " + who.id + " with their voice");
                    return;
                }
                // The voice didn't go: the report still does, without it.
                PlainReport(who, comment + " | no voice: " + (why ?? "?"));
            });
        }
        catch (Exception e)
        {
            Debug.LogWarning("[Leaderboard] couldn't send the voice: " + e.Message);
            sending = false;
        }
        return sending;
    }

    private void OnPage(PressKey key)
    {
        int i = Array.IndexOf(pageKeys, key);
        if (i < 0 || i > (int)Page.News)
        {
            return;
        }
        Page to = (Page)i;
        if (page == Page.News && to != Page.News)
        {
            GillaFriends.MarkSeen();
        }
        if (to != page)
        {
            page = to;
            top = 0;
            if (drum != null) drum.Set(0f);
            for (int k = 0; k < heldSince.Length; k++)
            {
                heldSince[k] = -1f;
                spent[k] = true;
            }
        }
        picking = default(Row);
        chosen = -1;
        if (page != Page.Lobby)
        {
            GillaFriends.Watched();
        }
        Sound(pageSound, key, 0.6f);
        Redraw(false);
    }

    private void OnOffline(PressKey key)
    {
        bool off = !GillaFriends.Offline;
        GillaFriends.Offline = off;
        Say(off ? "YOU APPEAR OFFLINE TO YOUR FRIENDS" : "YOUR FRIENDS CAN SEE YOU AGAIN");
        Sound(doneSound, key, 0.7f);
        Redraw(false);
    }

    private void Say(string words)
    {
        said = words ?? "";
        saidAt = Time.unscaledTime;
    }

    // Polls the friends keys: a key held HoldFor acts on its row, once till it's let go.
    private bool Holds()
    {
        bool any = false;
        float now = Time.time;
        for (int k = 0; k < Rows * 2; k++)
        {
            bool right = k >= Rows;
            int row = right ? k - Rows : k;
            PressKey[] keys = right ? rightKeys : leftKeys;
            PressKey key = keys != null && row < keys.Length ? keys[row] : null;
            bool down = key != null && key.gameObject.activeInHierarchy && key.IsDown;
            if (!down)
            {
                if (heldSince[k] >= 0f) any = true;
                heldSince[k] = -1f;
                spent[k] = false;
                continue;
            }
            if (spent[k])
            {
                continue;
            }
            if (heldSince[k] < 0f)
            {
                heldSince[k] = now;
            }
            any = true;
            if (now - heldSince[k] >= HoldFor)
            {
                spent[k] = true;
                heldSince[k] = -1f;
                Act(row, right, key);
            }
        }
        return any;
    }

    // How far through its hold a friends key is (0..1): left keys 0..9, right 10..19.
    private float Held(int row)
    {
        if (row < 0 || row >= heldSince.Length || heldSince[row] < 0f)
        {
            return 0f;
        }
        return Mathf.Clamp01((Time.time - heldSince[row]) / HoldFor);
    }

    private void Act(int row, bool right, PressKey key)
    {
        int index = top + row;
        if (index < 0 || index >= entries.Count)
        {
            Sound(nopeSound, key, 0.4f);
            return;
        }
        Entry e = entries[index];
        string word = right ? e.right : e.left;
        if (string.IsNullOrEmpty(word) || string.IsNullOrEmpty(e.id) || e.you)
        {
            Sound(nopeSound, key, 0.4f);
            return;
        }
        if (GillaFriends.Busy && word != "BLOCK" && word != "UNBLOCK")
        {
            Say("WAIT A MOMENT");
            Sound(nopeSound, key, 0.4f);
            return;
        }
        string who = string.IsNullOrEmpty(e.name) ? "THEM" : e.name;
        switch (word)
        {
            case "ADD":
                GillaFriends.Ask(e.id, e.name);
                Say("ASKING " + who);
                break;
            case "ACCEPT":
                GillaFriends.Answer(e.id, e.name, true);
                Say("SAYING YES TO " + who);
                break;
            case "DECLINE":
                GillaFriends.Answer(e.id, e.name, false);
                Say("SAYING NO TO " + who);
                break;
            case "CANCEL":
                GillaFriends.Cancel(e.id, e.name);
                Say("TAKING BACK THE ASK TO " + who);
                break;
            case "UNADD":
                GillaFriends.Remove(e.id, e.name);
                Say("REMOVING " + who);
                break;
            case "BLOCK":
                GillaFriends.Block(e.id, e.name);
                Say("BLOCKED " + who);
                break;
            case "UNBLOCK":
                GillaFriends.Unblock(e.id, e.name);
                Say("UNBLOCKED " + who);
                break;
            case "JOIN":
                if (e.friend == null)
                {
                    Sound(nopeSound, key, 0.4f);
                    return;
                }
                GillaFriends.Join(e.friend);
                Say("GOING TO " + who);
                break;
            default:
                Sound(nopeSound, key, 0.4f);
                return;
        }
        Sound(doneSound, key, 0.7f);
        Redraw(false);
    }

    private void ShowKeys()
    {
        if (!Application.isPlaying)
        {
            return;
        }
        bool reasons = picking.id != null;
        for (int i = 0; i < Rows; i++)
        {
            int index = i + top;
            bool has = index < entries.Count;
            Entry e = has ? entries[index] : default(Entry);
            string left = has && !e.you && !string.IsNullOrEmpty(e.id) ? e.left : null;
            string right = has && !e.you && !string.IsNullOrEmpty(e.id) ? e.right : null;
            if (ShotKeys)
            {
                if (string.IsNullOrEmpty(left)) left = LeftWords[0];
                if (string.IsNullOrEmpty(right)) right = RightWords[0];
            }
            if (leftKeys != null && i < leftKeys.Length && leftKeys[i] != null)
            {
                Out(leftKeys[i], !string.IsNullOrEmpty(left));
                if (!string.IsNullOrEmpty(left)) KeyShows(leftKeys[i], left);
            }
            if (rightKeys != null && i < rightKeys.Length && rightKeys[i] != null)
            {
                Out(rightKeys[i], !string.IsNullOrEmpty(right));
                if (!string.IsNullOrEmpty(right)) KeyShows(rightKeys[i], right);
            }
            bool lobby = ShotKeys || (page == Page.Lobby && has && !e.you && !string.IsNullOrEmpty(e.id));
            if (muteKeys != null && i < muteKeys.Length && muteKeys[i] != null)
            {
                Out(muteKeys[i], lobby);
            }
            if (reportKeys != null && i < reportKeys.Length && reportKeys[i] != null)
            {
                Out(reportKeys[i], lobby);
            }
        }
        if (reasonPanel != null && reasonPanel.activeSelf != (reasons || ShotKeys))
        {
            reasonPanel.SetActive(reasons || ShotKeys);
        }
        if (pagePanel != null && pagePanel.activeSelf != (!reasons || ShotKeys))
        {
            pagePanel.SetActive(!reasons || ShotKeys);
        }
    }

    private static void Out(PressKey key, bool on)
    {
        if (key != null && key.gameObject.activeSelf != on)
        {
            key.gameObject.SetActive(on);
        }
    }

    // Shows the key's "Label <does>" child and hides its other labels.
    private static void KeyShows(PressKey key, string does)
    {
        if (key == null) return;
        Transform t = key.transform;
        string want = "Label " + does;
        for (int i = 0; i < t.childCount; i++)
        {
            Transform c = t.GetChild(i);
            if (!c.name.StartsWith("Label ", StringComparison.Ordinal)) continue;
            bool on = c.name == want;
            if (c.gameObject.activeSelf != on)
            {
                c.gameObject.SetActive(on);
            }
        }
    }

    private void Gather()
    {
        rows.Clear();
        if (Preview == null)
        {
            if (Application.isPlaying)
            {
                foreach (NetworkApe ape in NetworkApe.All)
                {
                    if (ape == null) continue;
                    if (ape.Object == null) continue;
                    Fusion.NetworkObject obj = ape.Object;
                    if (!obj.Runner) continue;
                    if (!obj.IsValid) continue;
                    Row row = new Row();
                    string playerName = ape.PlayerName;
                    row.name = playerName.Length < 1 ? "..." : playerName;
                    row.id = ape.AccountId;
                    row.uid = null;
                    try
                    {
                        row.uid = obj.Runner.GetPlayerUserId(obj.StateAuthority);
                    }
                    catch (Exception)
                    {
                    }
                    row.level = ape.PlayerLevel;
                    row.dummies = ape.DummiesKilled;
                    row.players = ape.PlayersKilled;
                    row.colour = ape.FurColour;
                    row.you = ape.IsLocal;
                    rows.Add(row);
                }
            }
        }
        else
        {
            rows.AddRange(Preview);
        }
        rows.Sort(sandbox ? ByKills : ByLevel);

        entries.Clear();
        GillaFriends.State s = GillaFriends.Now;
        switch (page)
        {
            case Page.Lobby:
                foreach (Row r in rows)
                {
                    Entry e = new Entry();
                    e.id = r.id;
                    e.name = r.name;
                    e.level = r.level;
                    e.dummies = r.dummies;
                    e.players = r.players;
                    e.colour = r.colour;
                    e.you = r.you;
                    e.muted = !r.you && MutedRow(r.id, r.uid);
                    e.dim = e.muted || (!r.you && GillaFriends.IsBlocked(r.id));
                    // the sandbox's board: their kills, in two columns (Redraw), in place of their level
                    e.info = sandbox ? "" : "LV " + r.level.ToString();
                    if (!r.you && !string.IsNullOrEmpty(r.id))
                    {
                        if (GillaFriends.IsBlocked(r.id))
                        {
                            e.left = "";
                            e.right = "UNBLOCK";
                        }
                        else if (GillaFriends.IsFriend(r.id))
                        {
                            e.left = "";
                            e.right = "UNADD";
                        }
                        else if (GillaFriends.AsksYou(r.id))
                        {
                            e.left = "ACCEPT";
                            e.right = "DECLINE";
                        }
                        else if (GillaFriends.YouAsked(r.id))
                        {
                            e.left = "";
                            e.right = "CANCEL";
                        }
                        else
                        {
                            e.left = "ADD";
                            e.right = "BLOCK";
                        }
                    }
                    entries.Add(e);
                }
                break;
            case Page.Friends:
                if (s.friends != null)
                {
                    List<GillaFriends.Friend> friends = s.friends.FindAll(f => f != null && !string.IsNullOrEmpty(f.id));
                    friends.Sort((a, b) =>
                    {
                        if (a.on != b.on) return a.on ? -1 : 1;
                        return string.Compare(a.name ?? "", b.name ?? "", StringComparison.OrdinalIgnoreCase);
                    });
                    foreach (GillaFriends.Friend f in friends)
                    {
                        Entry e = new Entry();
                        e.id = f.id;
                        e.name = NameOf(f.id, f.name);
                        e.info = GillaFriends.Where(f);
                        e.colour = f.on ? GillaBoardLook.Solid : GillaBoardLook.Edge;
                        e.dim = !f.on;
                        e.muted = GillaMutes.IsMuted(f.id);
                        e.friend = f;
                        e.left = f.on && f.known && !string.IsNullOrEmpty(f.code) ? "JOIN" : "";
                        e.right = "UNADD";
                        entries.Add(e);
                    }
                }
                break;
            case Page.Pending:
                if (s.asking != null)
                {
                    foreach (GillaFriends.Person p in s.asking)
                    {
                        if (p == null || string.IsNullOrEmpty(p.id)) continue;
                        Entry e = new Entry();
                        e.id = p.id;
                        e.name = NameOf(p.id, p.name);
                        e.info = "WANTS TO BE FRIENDS";
                        e.colour = GillaBoardLook.Solid;
                        e.left = "ACCEPT";
                        e.right = "DECLINE";
                        entries.Add(e);
                    }
                }
                if (s.asked != null)
                {
                    foreach (GillaFriends.Person p in s.asked)
                    {
                        if (p == null || string.IsNullOrEmpty(p.id)) continue;
                        Entry e = new Entry();
                        e.id = p.id;
                        e.name = NameOf(p.id, p.name);
                        e.info = "ASKED: WAITING";
                        e.colour = GillaBoardLook.Edge;
                        e.dim = true;
                        e.left = "";
                        e.right = "CANCEL";
                        entries.Add(e);
                    }
                }
                break;
            case Page.Blocked:
                {
                    HashSet<string> seen = new HashSet<string>();
                    if (s.blocked != null)
                    {
                        foreach (GillaFriends.Person p in s.blocked)
                        {
                            if (p == null || string.IsNullOrEmpty(p.id) || !seen.Add(p.id)) continue;
                            entries.Add(BlockedEntry(p.id, NameOf(p.id, p.name)));
                        }
                    }
                    // Blocked on this headset (no server to list them): the ones in the room still show.
                    foreach (Row r in rows)
                    {
                        if (r.you || string.IsNullOrEmpty(r.id) || !GillaFriends.IsBlocked(r.id) || !seen.Add(r.id)) continue;
                        entries.Add(BlockedEntry(r.id, r.name));
                    }
                }
                break;
            case Page.News:
                if (s.inbox != null)
                {
                    List<GillaFriends.News> news = s.inbox.FindAll(n => n != null);
                    news.Sort((a, b) => b.t.CompareTo(a.t));
                    long now = s.now > 0 ? s.now : DateTimeOffset.UtcNow.ToUnixTimeMilliseconds();
                    foreach (GillaFriends.News n in news)
                    {
                        Entry e = new Entry();
                        e.id = n.id;
                        e.name = GillaFriends.Line(n);
                        e.info = Ago(now - n.t);
                        e.colour = GillaBoardLook.Edge;
                        e.left = "";
                        e.right = "";
                        entries.Add(e);
                    }
                }
                break;
        }

        int max = Mathf.Max(entries.Count - Rows, 0);
        if (drum != null)
        {
            drum.max = max;
        }
        int t;
        if (drum != null)
        {
            int step = drum.Step;
            t = step < 0 ? 0 : Mathf.Min(step, max);
        }
        else
        {
            t = 0;
        }
        top = t;
    }

    private static Entry BlockedEntry(string id, string name)
    {
        Entry e = new Entry();
        e.id = id;
        e.name = name;
        e.info = "BLOCKED";
        e.colour = GillaBoardLook.Edge;
        e.dim = true;
        e.left = "";
        e.right = "UNBLOCK";
        return e;
    }

    // Their name as they're called in the room now, else as the server kept it.
    private static string NameOf(string id, string kept)
    {
        if (!string.IsNullOrEmpty(id) && Application.isPlaying)
        {
            foreach (NetworkApe ape in NetworkApe.All)
            {
                if (ape != null && ape.AccountId == id && ape.PlayerName.Length > 0)
                {
                    return ape.PlayerName;
                }
            }
        }
        return string.IsNullOrEmpty(kept) ? "..." : kept;
    }

    private static string Ago(long ms)
    {
        if (ms < 60000L) return "JUST NOW";
        long min = ms / 60000L;
        if (min < 60L) return min.ToString() + " MIN AGO";
        long h = min / 60L;
        if (h < 24L) return h.ToString() + " H AGO";
        long d = h / 24L;
        return d.ToString() + (d == 1L ? " DAY AGO" : " DAYS AGO");
    }

    private void Redraw(bool force)
    {
        Gather();
        ShowKeys();
        NetworkBootstrap boot = NetworkBootstrap.Instance;
        bool live;
        if (Application.isPlaying)
        {
            if (Preview == null)
            {
                live = boot != null && boot.Runner != null && boot.Runner.IsRunning;
            }
            else
            {
                live = true;
            }
        }
        else
        {
            live = false;
        }

        if (said.Length > 0 && Time.unscaledTime - saidAt > SayFor)
        {
            said = "";
        }
        string friendsSaid = GillaFriends.Said;
        bool friendsSays = !string.IsNullOrEmpty(friendsSaid) && Time.unscaledTime - GillaFriends.SaidAt < SayFor
            && GillaFriends.SaidAt >= saidAt;

        StringBuilder sb = keyText;
        sb.Clear();
        sb.Append((int)page).Append('#');
        foreach (Entry e in entries)
        {
            sb.Append(e.name).Append(e.info).Append(e.level).Append(',').Append(e.dummies).Append(',').Append(e.players)
              .Append(e.colour.r).Append(e.colour.g).Append(e.colour.b)
              .Append(e.you).Append(e.muted).Append(e.dim).Append(e.left).Append(e.right).Append(Reported(e.id)).Append('|');
        }
        for (int k = 0; k < heldSince.Length; k++)
        {
            sb.Append(Mathf.RoundToInt(Held(k) * 20f));
        }
        // the rest of the key on the same builder (the same text as before, without the extra copies)
        sb.Append(picking.id).Append(said).Append(friendsSays ? friendsSaid : "").Append(live ? "True" : "False")
          .Append(boot != null ? boot.RoomLabel : "").Append('@').Append(top).Append(GillaFriends.Offline ? "True" : "False")
          .Append(GillaFriends.Unseen).Append(GillaFriends.Problem).Append(GillaFriends.Heard);
        string key = sb.ToString();
        if (!force && key == shown && tex != null)
        {
            return;
        }
        shown = key;

        if (tex == null)
        {
            Texture2D t = new Texture2D(W, H, TextureFormat.RGBA32, false);   // no mips: building them on the CPU each redraw costs more than it gives
            t.filterMode = FilterMode.Point;
            t.wrapMode = TextureWrapMode.Clamp;
            t.hideFlags = HideFlags.DontSave;
            t.name = "GillaLeaderboard";
            tex = t;
            px = new Color32[W * H];
        }
        GillaBoardLook.Clear(px, W, H);
        GillaBoardLook.Frame(px, W, H, 3);

        if (title == null)
        {
            title = titleFont != null ? new ScreenFont(titleFont.text) : null;
        }
        if (text == null)
        {
            text = textFont != null ? new ScreenFont(textFont.text) : null;
        }

        string heading = Titles[Mathf.Clamp((int)page, 0, Titles.Length - 1)];
        if (sandbox && page == Page.Lobby) heading = "Sandbox";
        Line(title, 12, 8, heading, new ScreenFont.Style { scale = 2, slant = 0f, colours = GillaBoardLook.White }, false);
        int room = 308 - (12 + Measure(title, heading, 2) + 10);

        string head = null;
        int count = entries.Count;
        switch (page)
        {
            case Page.Lobby:
                if (live)
                {
                    string label = boot != null ? boot.RoomLabel : "";
                    string players = count.ToString() + (count != 1 ? " PLAYERS" : " PLAYER");
                    head = Fits(room, new string[] { "ROOM " + label + "   " + players, label + "  " + players, players });
                }
                break;
            case Page.Friends:
                {
                    int on = 0;
                    foreach (Entry e in entries) if (!e.dim) on++;
                    string online = on.ToString() + " ONLINE";
                    head = GillaFriends.Offline
                        ? Fits(room, new string[] { online + "   YOU APPEAR OFFLINE", "YOU APPEAR OFFLINE", "OFFLINE" })
                        : online;
                }
                break;
            case Page.Pending:
                head = count.ToString() + (count != 1 ? " REQUESTS" : " REQUEST");
                break;
            case Page.Blocked:
                head = count.ToString() + " BLOCKED";
                break;
            case Page.News:
                {
                    int unseen = GillaFriends.Unseen;
                    head = unseen > 0 ? unseen.ToString() + " NEW" : null;
                }
                break;
        }
        // The sandbox's LOBBY page: the room up a line, and under it the kill columns' headings, over their numbers.
        bool kills = sandbox && page == Page.Lobby;
        if (!string.IsNullOrEmpty(head))
        {
            int hw = Measure(text, head, 1);
            Line(text, 308 - hw, kills ? 7 : 14, head, new ScreenFont.Style { scale = 1, slant = 0f, colours = GillaBoardLook.Dim }, false);
        }
        if (kills)
        {
            ScreenFont.Style dim = new ScreenFont.Style { scale = 1, slant = 0f, colours = GillaBoardLook.Dim };
            Line(text, DummiesRight - Measure(text, "DUMMIES", 1), 20, "DUMMIES", dim, false);
            Line(text, PlayersRight - Measure(text, "PLAYERS", 1), 20, "PLAYERS", dim, false);
        }

        GillaBoardLook.Rule(px, W, H, 8, 311, 30);

        int w = count <= Rows ? 304 : 296;
        int y = RowTop + 4;
        for (int i = 0; i < Rows; i++, y += RowStep)
        {
            int index = i + top;
            bool inRange = index < entries.Count;
            if (inRange && picking.id != null && entries[index].id == picking.id)
            {
                Fill(8, y - 4, w, 16, GillaBoardLook.PickedBand);
            }
            else
            {
                Fill(8, y - 4, w, 16, (index & 1) == 0 ? GillaBoardLook.OtherBand : GillaBoardLook.Band);
                if (!inRange) continue;
            }
            float held = Mathf.Max(Held(i), Held(i + Rows));
            if (held > 0f)
            {
                Fill(8, y - 4, Mathf.RoundToInt(w * held), 16, GillaBoardLook.PickedBand);
            }

            Entry e = entries[index];
            if (page == Page.Lobby)
            {
                bool sent = !e.you && Reported(e.id);
                int place = index + 1;
                int nw = Measure(text, place.ToString(), 1);
                Line(text, 22 - nw, y, place.ToString(),
                    new ScreenFont.Style { scale = 1, slant = 0f, colours = index == 0 ? GillaBoardLook.White : GillaBoardLook.Dim }, false);
                Fill(26, y - 2, 12, 12, GillaBoardLook.Edge);
                Fill(27, y - 1, 10, 10, e.colour);
                Line(text, 44, y, Cut(e.name.Length > 20 ? e.name.Substring(0, 20) : e.name, 200),
                    new ScreenFont.Style
                    {
                        bold = e.you,
                        scale = 1,
                        slant = 0f,
                        colours = e.dim ? GillaBoardLook.Dim : (e.you ? GillaBoardLook.White : GillaBoardLook.Soft)
                    }, false);
                if (kills)
                {
                    // dummies and players killed as a monster, each under its heading (nothing yet: dim)
                    string dn = Count(e.dummies);
                    string pn = Count(e.players);
                    Line(text, DummiesRight - Measure(text, dn, 1), y, dn,
                        new ScreenFont.Style { scale = 1, slant = 0f, colours = e.dummies > 0 ? GillaBoardLook.Soft : GillaBoardLook.Dim }, false);
                    Line(text, PlayersRight - Measure(text, pn, 1), y, pn,
                        new ScreenFont.Style { scale = 1, slant = 0f, colours = e.players > 0 ? GillaBoardLook.Soft : GillaBoardLook.Dim }, false);
                }
                else
                {
                    int lw = Measure(text, e.info, 1);
                    Line(text, 256 - lw, y, e.info, new ScreenFont.Style { scale = 1, slant = 0f, colours = GillaBoardLook.Soft }, false);
                }
                string tag = e.you ? "YOU" : (e.muted ? "MUTED" : (sent ? "SENT" : ""));
                if (tag.Length > 0)
                {
                    Line(text, 264, y, tag,
                        new ScreenFont.Style
                        {
                            bold = e.you,
                            scale = 1,
                            slant = 0f,
                            colours = e.you ? GillaBoardLook.White : (e.muted ? GillaBoardLook.Soft : GillaBoardLook.Dim)
                        }, false);
                }
            }
            else
            {
                Fill(14, y + 1, 6, 6, e.colour);
                int iw = string.IsNullOrEmpty(e.info) ? 0 : Measure(text, e.info, 1);
                int right = 8 + w - 6;
                if (page == Page.News)
                {
                    Line(text, 26, y, Cut(e.name, right - iw - 34),
                        new ScreenFont.Style { scale = 1, slant = 0f, colours = GillaBoardLook.Soft }, false);
                }
                else
                {
                    Line(text, 26, y, Cut(e.name, 150),
                        new ScreenFont.Style { scale = 1, slant = 0f, colours = e.dim ? GillaBoardLook.Dim : GillaBoardLook.White }, false);
                }
                if (iw > 0)
                {
                    string info = page == Page.News ? e.info : Cut(e.info, right - 186);
                    int w2 = Measure(text, info, 1);
                    Line(text, right - w2, y, info, new ScreenFont.Style { scale = 1, slant = 0f, colours = GillaBoardLook.Dim }, false);
                }
            }
        }

        if (count == 0)
        {
            Line(text, 160, RowTop + 4 + RowStep * 4, Empty(), new ScreenFont.Style { scale = 1, slant = 0f, colours = GillaBoardLook.Dim }, true);
        }

        if (count > Rows)
        {
            Fill(307, 38, 5, 178, GillaBoardLook.Band);
            int n = entries.Count;
            int thumb = 0;
            if (n != 0) thumb = 1780 / n;
            int span = n - Rows;
            if (thumb < 9) thumb = 8;
            if (span < 2) span = 1;
            int offset = 0;
            if (span != 0) offset = ((178 - thumb) * top) / span;
            Fill(307, offset + 38, 5, thumb, GillaBoardLook.Dots);
        }

        string foot;
        ScreenFont.Style style;
        if (picking.id == null)
        {
            if (said.Length > 0 || friendsSays)
            {
                foot = friendsSays ? friendsSaid : said;
                style = new ScreenFont.Style { scale = 1, slant = 0f, colours = GillaBoardLook.White };
            }
            else
            {
                switch (page)
                {
                    case Page.Lobby:
                        if (!live) foot = "NOT IN A ROOM";
                        else if (count > Rows) foot = "ROLL THE WHEEL TO SEE EVERYONE";
                        else if (kills) foot = Fits(300, new string[] { "DUMMIES AND PLAYERS KILLED AS A MONSTER", "KILLED AS A MONSTER" });
                        else foot = Fits(300, new string[] { "MUTE IS JUST FOR YOU. REPORTS COME TO US", "MUTE IS JUST FOR YOU" });
                        break;
                    case Page.News:
                        foot = count > Rows ? "ROLL THE WHEEL TO SEE MORE" : "WHAT YOUR FRIENDS DID";
                        break;
                    default:
                        foot = !string.IsNullOrEmpty(GillaFriends.Problem)
                            ? GillaFriends.Problem
                            : (count > Rows ? "ROLL THE WHEEL TO SEE EVERYONE" : "HOLD A KEY BESIDE A ROW TO DO IT");
                        break;
                }
                style = new ScreenFont.Style { scale = 1, slant = 0f, colours = GillaBoardLook.Dim };
            }
        }
        else
        {
            foot = "WHY REPORT " + Cut(picking.name, 120) + "? KEYS BELOW";
            style = new ScreenFont.Style { scale = 1, slant = 0f, colours = GillaBoardLook.White };
        }
        Line(text, 160, 224, Cut(foot, 300), style, true);

        tex.SetPixels32(px);
        tex.Apply(false);   // made without mips: nothing to rebuild on the CPU
        if (screen == null)
        {
            return;
        }
        if (block == null)
        {
            block = new MaterialPropertyBlock();
        }
        screen.GetPropertyBlock(block);
        block.SetTexture(BaseMap, tex);
        screen.SetPropertyBlock(block);
    }

    // What an empty page says.
    private string Empty()
    {
        if (page == Page.Lobby)
        {
            return Application.isPlaying ? "NOBODY HERE YET" : "NOT IN A ROOM";
        }
        if (!string.IsNullOrEmpty(GillaFriends.Problem))
        {
            return GillaFriends.Problem;
        }
        if (!GillaFriends.Heard && GillaFriends.Preview == null)
        {
            return "ASKING THE SERVER...";
        }
        switch (page)
        {
            case Page.Friends: return Fits(290, new string[] { "NO FRIENDS YET: ADD THEM ON THE LOBBY PAGE", "NO FRIENDS YET" });
            case Page.Pending: return "NO FRIEND REQUESTS";
            case Page.Blocked: return "NOBODY BLOCKED";
            default: return "NOTHING NEW";
        }
    }

    // A kill count as the sandbox's board shows it: five characters at most (12345, 123K, 12M), so a column
    // never runs into the name beside it.
    private static string Count(int n)
    {
        if (n < 0) n = 0;
        if (n < 100000) return n.ToString();
        if (n < 10000000) return (n / 1000).ToString() + "K";
        return (n / 1000000).ToString() + "M";
    }

    // The first of tries that fits in width, else the last cut to fit.
    private string Fits(int width, string[] tries)
    {
        if (tries == null || tries.Length == 0) return "";
        for (int i = 0; i < tries.Length; i++)
        {
            if (Measure(text, tries[i], 1) <= width) return tries[i];
        }
        return Cut(tries[tries.Length - 1], width);
    }

    private string Cut(string s, int width)
    {
        if (string.IsNullOrEmpty(s)) return "";
        while (s.Length > 1 && Measure(text, s, 1) > width)
        {
            s = s.Substring(0, s.Length - 1);
        }
        return s;
    }

    private static int Measure(ScreenFont font, string s, int scale)
    {
        if (string.IsNullOrEmpty(s)) return 0;
        if (font != null)
        {
            return font.Measure(s, scale);
        }
        return PixelFont.Measure(s, scale);
    }

    private void Line(ScreenFont font, int x, int y, string line, ScreenFont.Style style, bool centred = true)
    {
        if (string.IsNullOrEmpty(line))
        {
            return;
        }
        if (font == null)
        {
            int scale = style.scale;
            if (scale < 2) scale = 1;
            if (centred)
            {
                x -= PixelFont.Measure(line, scale) / 2;
            }
            PixelFont.Draw(px, W, H, x, y, line, style.colours[0], scale);
        }
        else if (centred)
        {
            font.DrawCentred(px, W, H, x, y, line, style);
        }
        else
        {
            font.Draw(px, W, H, x, y, line, style);
        }
    }

    private void Fill(int x, int y, int w, int h, Color32 colour)
    {
        if (w <= 0 || h <= 0) return;
        PixelFont.Fill(px, W, H, x, y, w, h, colour);
    }

    private void OnDestroy()
    {
        if (tex != null)
        {
            if (Application.isPlaying)
            {
                Destroy(tex);
                return;
            }
            DestroyImmediate(tex);
        }
    }
}
